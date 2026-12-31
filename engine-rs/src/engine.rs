//! 재생 엔진. 원본 파일을 조금씩 풀어 바로 장치로 보낸다. 임시 파일은 만들지 않는다.
//!
//! feed 스레드가 음원을 풀어(필요하면 샘플레이트를 바꿔) 2초쯤 앞서 blocks에 쌓고, play 스레드가 그것을 출력부(output.cs)로 넘긴다.
//! 다음 곡(following)을 알고 있으면 이어서 풀기 때문에 곡 사이가 끊기지 않는다. 화면은 view()로 상태를, wave()로 미터에 쓸 소리를 받는다.
use crate::av::{Bad, File, Frame, Resampler, Soxr};
use crate::native::{self, Kind, Out};
use crate::os::{self, cpu_times};
use crate::util::{lock, round_to, wait};
use serde_json::{json, Value};
use std::collections::{BTreeMap, HashMap, VecDeque};
use std::sync::atomic::{AtomicU32, AtomicU64, Ordering::Relaxed};
use std::sync::mpsc::{channel, Sender};
use std::sync::{Arc, Condvar, Mutex, MutexGuard};
use std::time::{Duration, Instant};

pub const CUTS: [&str; 3] = ["buffer empty", "device late", "effect rack late"]; // output.cs의 Cuts가 세는 순서
const AHEAD: f64 = 2.0; // 미리 풀어 두는 길이(초)
const IDLE: f64 = 5.0; // 멈춘 뒤 이만큼(초) 지나면 장치를 놓아준다
const RATES: [u32; 14] = [8000, 11025, 16000, 22050, 24000, 32000, 44100, 48000, 88200, 96000, 176400, 192000, 352800, 384000];
const PART: f64 = 0.05; // 장치로 넘기는 한 조각(초)
const PATIENT: Duration = Duration::from_secs(4); // 처음 듣는 곡의 음량을 재기를 이만큼까지 기다린다

/// [(설정 값, 이름)]. ASIO 채널 이름은 드라이버를 띄워 봐야 알 수 있어, 이 함수는 분석 프로세스에서 부른다
pub fn devices() -> Result<Vec<(String, String)>, String> {
    let pairs = native::wasapi_list()?;
    let mut out: Vec<_> = pairs.iter().map(|(i, n)| (format!("shared:{i}"), n.clone())).collect();
    if cfg!(windows) { // 맥에는 아직 독점 모드가 없다
        out.extend(pairs.iter().map(|(i, n)| (format!("exclusive:{i}"), format!("{n} [exclusive]"))));
    }
    for d in native::asio_drivers()? {
        let Ok(names) = native::asio_channels(&d) else { continue }; // 연결되지 않은 장치의 드라이버
        for (k, p) in names.chunks_exact(2).enumerate() {
            let name = if p[0] == p[1] { p[0].clone() } else { format!("{} / {}", p[0], p[1]) };
            out.push((format!("asio:{}:{d}", k * 2), format!("ASIO: {d}, {name}")));
        }
    }
    Ok(out)
}

/// 음원 하나를 pos초부터 푸는 것. 좌우가 번갈아 있는 float32 조각을 내놓는다. 원본 값은 바꾸지 않는다
pub struct Source {
    file: File,
    resampler: Resampler,
    held: Option<Frame>,
    pub rate: u32,
    skip: usize,
    over: bool,
}
impl Source {
    pub fn open(path: &str, pos: f64) -> Result<Source, String> {
        const NONE: &str = "This file has no audio.";
        let mut file = File::open(path)?;
        if !file.has_audio() {
            return Err(NONE.into());
        }
        let first = file.next()?.ok_or(NONE)?;
        let s = first.shape();
        let mut t = Source { file, resampler: Resampler::new(if s.channels == 1 { 1 } else { 2 }, s.rate), held: Some(first), rate: s.rate, skip: (pos * s.rate as f64).round_ties_even() as usize, over: false };
        if let (true, Some(start)) = (t.skip > t.rate as usize, s.pts) {
            t.jump(path, start)?;
        }
        Ok(t)
    }
    /// 앞부분을 다 풀지 않고 건너뛴다. 압축 음원은 앞 프레임에 기대므로 조금 앞에서 풀기 시작해 버린다
    fn jump(&mut self, path: &str, first: i64) -> Result<(), String> {
        let ((num, den), start) = self.file.base();
        let step = num as f64 / den as f64;
        let mut go = || -> Result<Option<(Frame, usize)>, String> {
            self.file.seek(((self.skip as f64 / self.rate as f64 - 0.5) / step) as i64 + start)?;
            self.file.next()?; // 건너뛴 직후의 첫 프레임은 값이 온전하지 않을 수 있다
            let Some(f) = self.file.next()? else { return Ok(None) };
            let Some(pts) = f.shape().pts else { return Ok(None) };
            let at = (((pts - first) as f64 * num as f64) / den as f64 * self.rate as f64).round_ties_even();
            Ok((at >= 0.0 && at <= self.skip as f64).then_some((f, at as usize)))
        };
        if let Ok(Some((f, at))) = go() {
            (self.held, self.skip) = (Some(f), self.skip - at);
        } else { // 처음부터 풀면서 버린다
            (self.file, self.held) = (File::open(path)?, None);
        }
        Ok(())
    }
    pub fn next(&mut self) -> Result<Option<Vec<f32>>, String> {
        while !self.over {
            let frame = match self.held.take() {
                Some(f) => Some(f),
                None => self.file.next()?,
            };
            self.over = frame.is_none();
            let parts = self.resampler.push(frame.as_ref()).map_err(|e| match e {
                Bad::Changed => "Frame does not match AudioResampler setup.".to_string(),
                Bad::Other(e) => e,
            })?;
            if parts.is_empty() {
                continue;
            }
            let (l, r) = (parts[0], parts[parts.len().min(2) - 1]);
            let n = self.skip.min(l.len());
            self.skip -= n;
            if n < l.len() {
                return Ok(Some(l[n..].iter().zip(&r[n..]).flat_map(|(a, b)| [*a, *b]).collect()));
            }
        }
        Ok(None)
    }
}

/// 재생 한 번. 같은 곡을 다시 틀거나 건너뛰면 새로 만든다
pub struct Track {
    key: u64,
    id: String,
    path: String,
    pos: AtomicU64, // f64의 비트
    auto: bool,
    rate: AtomicU32,
    tape: Mutex<VecDeque<(i64, Block)>>, // (첫 표본 번호, 소리). 화면의 미터가 가져간다
}
impl Track {
    fn new(id: &str, path: &str, pos: f64, auto: bool) -> Arc<Track> {
        static COUNT: AtomicU64 = AtomicU64::new(0);
        Arc::new(Track { key: COUNT.fetch_add(1, Relaxed) + 1, id: id.into(), path: path.into(), pos: AtomicU64::new(pos.to_bits()), auto, rate: AtomicU32::new(0), tape: Mutex::default() })
    }
    fn pos(&self) -> f64 {
        f64::from_bits(self.pos.load(Relaxed))
    }
    fn rate(&self) -> u32 {
        self.rate.load(Relaxed)
    }
}

/// 풀어 둔 소리 한 조각. 여럿이 같은 소리를 나눠 쓴다
#[derive(Clone)]
struct Block {
    all: Arc<Vec<f32>>,
    from: usize,
    to: usize,
}
impl Block {
    fn len(&self) -> usize {
        self.to - self.from
    }
    fn sound(&self) -> &[f32] {
        &self.all[self.from * 2..self.to * 2]
    }
}
struct Piece {
    track: Arc<Track>,
    at: i64,
    a: Block,
    rate: u32,
}

#[derive(Clone)]
enum Want {
    None,
    Next,
    This(Arc<Track>),
}
/// play 스레드에서 해야 하는 일. 장치를 다루는 일은 모두 그쪽에서 한다
enum Call {
    Pick(u32, Sender<Result<u32, String>>),
    Reopen,
    Leave(Sender<()>),
}
/// 하던 일을 그만두는 까닭
enum Stop {
    Refit, // 연 장치가 다른 샘플레이트로 돈다. 장치는 그대로 두고 다시 풀어야 한다
    Restart, // 장치의 샘플레이트가 달라져 처음부터 다시 풀어야 한다
    Bad(String),
}
impl From<String> for Stop {
    fn from(e: String) -> Stop {
        Stop::Bad(e)
    }
}

struct Core {
    device: String, // 실제로 쓰는 장치
    wanted: String, // 설정한 장치
    volume: f64,
    shape: String, // 소리 다듬기 (dsp.cs의 Parse)
    worked: Option<String>, // 잘 열렸던 장치
    stalls: u32, // 열렸지만 멈춘 횟수
    stuck: bool, // 그래서 포기했는지
    track: Option<Arc<Track>>, // 지금 들리는 것
    playing: bool,
    ended: bool,
    broken: bool,
    live: bool, // 소리가 실제로 들리고 있는지. 장치에 넘긴 뒤 들릴 때까지 조금 걸린다
    seq: u64,
    error: Option<String>,
    note: Option<String>,
    held: Option<(String, u32)>, // ASIO 장치가 샘플레이트를 바꿔 주지 않아 맞춰 주는 중인 것: (장치, 그 샘플레이트)
    stepped: bool, // 장치를 다시 여는 사이 다음 곡으로 넘어갔다. 화면에 알려야 한다
    unreadable: bool,
    out: Option<Out>,
    out_key: (String, u32),
    blocks: VecDeque<Piece>,
    ahead: f64,
    eof: bool,
    woke: f64, // 이 프레임이 지나면 다시 들리기 시작한 것
    marks: VecDeque<(f64, Arc<Track>, i64)>, // (출력부의 프레임 번호, track, 곡의 표본 번호)
    tracks: BTreeMap<u64, Arc<Track>>, // 풀고 있거나 들리는 것들
    following: Option<String>, // 다음 곡 id
    turn: u64, // 풀기를 새로 시작할 때마다 는다
    request: Want,
    calls: VecDeque<Call>,
    level: Option<(u64, f64)>, // 곡 사이 음량 맞추기의 지금 배율
    unsure: Option<(u64, Instant)>, // 음량을 재기를 기다리는 곡과 그만 기다릴 때
    quiet_at: Instant,
    cuts: [f64; 6], // 켠 뒤로 끊긴 횟수와 ms를 원인마다
}
impl Core {
    fn reset(&mut self) {
        self.blocks.clear();
        (self.ahead, self.eof, self.woke) = (0.0, true, 0.0);
        self.marks.clear();
        self.tracks.clear();
    }
    fn start(&mut self, cv: &Condvar, track: Arc<Track>, playing: bool) {
        if let Some(o) = self.out {
            o.flush();
        }
        self.reset();
        (self.track, self.playing, self.eof, self.error) = (Some(track.clone()), playing, false, None);
        self.tracks.insert(track.key, track.clone());
        self.turn += 1;
        self.request = Want::This(track);
        (self.level, self.broken, self.live, self.following) = (None, false, false, None);
        self.quiet_at = Instant::now();
        cv.notify_all();
    }
    /// (지금 들리는 Track, 곡 안의 위치 초)
    fn place(&self) -> (Option<Arc<Track>>, f64) {
        let (mut t, mut pos) = (self.track.clone(), self.track.as_ref().map_or(0.0, |t| t.pos()));
        if let (Some(o), false) = (self.out, self.marks.is_empty()) {
            let h = o.heard();
            for (at, track, n) in &self.marks {
                if *at <= h {
                    (t, pos) = (Some(track.clone()), (*n as f64 + h - at) / track.rate() as f64);
                }
            }
        }
        (t, pos)
    }
    /// 새 샘플레이트로 이어질 곡 앞에서 장치를 다시 열게 됐다. 앞 곡은 다 나갔으니 그 곡부터 시작하게 한다
    fn skip(&mut self) {
        let Some(t) = self.blocks.front().map(|b| b.track.clone()) else { return };
        self.stepped = self.track.as_ref().is_some_and(|n| n.key != t.key);
        self.marks.clear();
        self.track = Some(t);
    }
    fn view(&self) -> Value {
        let (t, pos) = self.place();
        let Some(t) = t else { return json!({"seq": self.seq, "key": 0, "command": [0, ""]}) };
        json!({"seq": self.seq, "key": t.key, "id": t.id, "pos": round_to(pos, 4), "playing": self.playing, "live": self.live, "ended": self.ended, "auto": t.auto, "error": self.error,
            "unreadable": self.error.is_some() && self.unreadable, "note": self.note, "held": self.held.as_ref().map(|h| h.1).or(self.out.filter(|_| self.parts().0 == Kind::Asio).map(|o| o.rate)), "command": [0, ""]})
    }
    fn parts(&self) -> (Kind, String) {
        let (kind, rest) = self.device.split_once(':').unwrap_or((&self.device, ""));
        match kind {
            _ if rest.is_empty() => (Kind::Shared, String::new()),
            "shared" => (Kind::Shared, rest.into()),
            "exclusive" => (Kind::Exclusive, rest.into()),
            "asio" => (Kind::Asio, rest.into()),
            _ => (Kind::Shared, String::new()),
        }
    }
}

pub struct Engine {
    core: Mutex<Core>,
    cv: Condvar,
    path_of: fn(&str) -> Result<String, String>,
    gain_of: fn(&str) -> Result<f64, f64>, // 아직 모르면 Err(그동안 쓸 값)
    on_cut: fn(&str),
}

impl Engine {
    pub fn new(path_of: fn(&str) -> Result<String, String>, gain_of: fn(&str) -> Result<f64, f64>, on_cut: fn(&str)) -> Arc<Engine> {
        let core = Core {
            device: String::new(), wanted: String::new(), volume: 0.64, shape: "0,0,0,0,0,0,0,0,0,0,1".into(), worked: None, stalls: 0, stuck: false, track: None, playing: false, ended: false, broken: false,
            live: false, seq: 0, error: None, note: None, held: None, stepped: false, unreadable: false, out: None, out_key: (String::new(), 0), blocks: VecDeque::new(), ahead: 0.0, eof: true, woke: 0.0, marks: VecDeque::new(),
            tracks: BTreeMap::new(), following: None, turn: 0, request: Want::None, calls: VecDeque::new(), level: None, unsure: None, quiet_at: Instant::now(), cuts: [0.0; 6],
        };
        let e = Arc::new(Engine { core: Mutex::new(core), cv: Condvar::new(), path_of, gain_of, on_cut });
        let (a, b) = (e.clone(), e.clone());
        std::thread::spawn(move || a.guard(|e| e.feed()));
        std::thread::spawn(move || {
            let mut own = Own { rates: HashMap::new(), counted: [0.0; 6], counted_at: Instant::now(), cpu: None, default: String::new(), default_at: Instant::now() - Duration::from_secs(1) };
            b.guard(move |e| e.run(&mut own))
        });
        e
    }
    fn guard(&self, mut f: impl FnMut(&Engine) -> Result<(), String>) {
        loop {
            let e = match std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| f(self))) {
                Ok(Ok(())) => continue,
                Ok(Err(e)) => e,
                Err(_) => "Unexpected error".into(),
            };
            eprintln!("engine: {e}");
            self.fail(self.hold(), &e, false);
        }
    }
    fn hold(&self) -> MutexGuard<'_, Core> {
        lock(&self.core)
    }
    fn changed(&self) {
        self.hold().seq += 1;
        self.cv.notify_all();
    }
    /// unreadable: 파일이 없거나 깨졌다. 화면이 다른 곡으로 넘어간다
    fn fail(&self, mut c: MutexGuard<Core>, message: &str, unreadable: bool) {
        {
            (c.playing, c.error, c.broken, c.unreadable) = (false, Some(message.into()), true, unreadable);
            if let Some(t) = &c.track {
                t.pos.store(c.place().1.to_bits(), Relaxed);
            }
            c.reset();
            c.turn += 1;
            c.request = Want::None;
            if let Some(o) = c.out {
                o.pause();
                o.flush();
            }
        }
        drop(c);
        self.changed();
    }

    // ---------- 화면에서 부르는 것 ----------
    pub fn play(&self, id: &str, pos: f64, playing: bool) -> Result<(), String> {
        let path = (self.path_of)(id)?;
        {
            let mut c = self.hold();
            (c.error, c.ended) = (None, false);
            if c.device != c.wanted && !c.stuck { // 기본 출력으로 대신하던 중이면, 설정한 장치가 돌아왔는지 다시 본다
                c.device = c.wanted.clone();
            }
            c.start(&self.cv, Track::new(id, &path, pos.max(0.0), false), playing);
        }
        self.changed();
        Ok(())
    }
    pub fn seek(&self, pos: f64) {
        {
            let mut c = self.hold();
            if let Some(t) = c.track.clone() {
                c.ended = false;
                let (was, playing) = (c.following.take(), c.playing);
                c.start(&self.cv, Track::new(&t.id, &t.path, pos.max(0.0), false), playing);
                c.following = was;
            }
        }
        self.changed();
    }
    pub fn pause(&self) {
        {
            let mut c = self.hold();
            if !c.playing {
                return;
            }
            (c.playing, c.live, c.quiet_at) = (false, false, Instant::now());
            if let Some(o) = c.out {
                o.pause();
            }
            self.cv.notify_all();
        }
        self.changed();
    }
    pub fn resume(&self) {
        {
            let mut c = self.hold();
            let Some(t) = c.track.clone().filter(|_| !c.playing) else { return };
            c.error = None;
            if c.ended || c.broken {
                let pos = if c.ended { 0.0 } else { c.place().1 };
                c.ended = false;
                c.start(&self.cv, Track::new(&t.id, &t.path, pos, false), true);
            } else {
                c.playing = true;
                c.woke = c.out.map_or(0.0, |o| o.heard() + o.rate as f64 * 0.001);
                if let Some(o) = c.out {
                    o.resume();
                }
            }
            self.cv.notify_all();
        }
        self.changed();
    }
    /// 이 곡이 끝나면 이어질 곡. 이미 다른 곡을 이어 풀고 있었다면 그 부분을 버리고 바꾼다
    pub fn follow(&self, id: Option<&str>) {
        let mut c = self.hold();
        let Some(now) = c.track.clone() else { return };
        let extra: Vec<u64> = c.tracks.range(now.key + 1..).map(|t| *t.0).collect();
        if extra.first().is_some_and(|k| Some(c.tracks[k].id.as_str()) == id) {
            return;
        }
        if c.marks.iter().any(|m| extra.contains(&m.1.key)) { // 벌써 장치로 넘어갔다. 곧 그 곡이 된다
            return;
        }
        c.following = id.map(String::from);
        if !extra.is_empty() || c.eof && !c.ended {
            for k in extra {
                c.tracks.remove(&k);
            }
            while c.blocks.back().is_some_and(|b| b.track.key != now.key) {
                c.blocks.pop_back();
            }
            c.ahead = c.blocks.iter().map(|b| b.a.len() as f64 / b.rate as f64).sum();
            c.turn += 1;
            (c.eof, c.request) = (id.is_none(), if id.is_some() { Want::Next } else { Want::None });
        }
        self.cv.notify_all();
    }
    /// 어떤 곡의 음량을 이제 알게 됐다
    pub fn measured(&self) {
        drop(self.hold());
        self.cv.notify_all();
    }
    pub fn set_volume(&self, v: f64) {
        let mut c = self.hold();
        c.volume = v.clamp(0.0, 1.0);
        if let Some(o) = c.out {
            o.volume(c.volume, false);
        }
    }
    /// 이퀄라이저를 켰는지, preamp와 밴드 일곱 개(dB), 피크 처리(0 끔, 1 리미터, 2 클리퍼), crossfeed(0 끔, 1 약하게, 2 강하게), 좌우 폭(1이 원래), 리미터가 true peak까지 막을지, 클리퍼의 단단함(0~1)
    pub fn set_dsp(&self, on: bool, pre: f64, gains: &[f64], peak: i32, cross: i32, width: f64, truth: bool, hard: f64) {
        let bands: Vec<String> = [pre].iter().chain(gains).map(|v| if on { v.to_string() } else { "0".into() }).collect();
        let shape = format!("{peak},{},{cross},{width},{},{hard}", bands.join(","), truth as i32);
        let mut c = self.hold();
        if shape != c.shape {
            if let Some(o) = c.out {
                o.shape(&shape);
            }
            c.shape = shape;
        }
    }
    /// 지난번에 물은 뒤로 리미터나 클리퍼가 가장 많이 줄인 양(dB). 묻지 않는 동안에는 재지 않는다
    pub fn took(&self) -> f64 {
        self.hold().out.map_or(0.0, |o| o.took())
    }
    pub fn set_device(&self, device: &str) {
        let mut c = self.hold();
        if device == c.wanted {
            return;
        }
        (c.device, c.wanted) = (device.into(), device.into());
        (c.note, c.held, c.stalls, c.stuck) = (None, None, 0, false);
        c.calls.push_back(Call::Reopen);
        self.cv.notify_all();
    }
    /// 지금 곡과 이어질 곡인지
    pub fn holding(&self, id: &str) -> bool {
        let c = self.hold();
        c.tracks.values().chain(&c.track).any(|t| t.id == id) || c.following.as_deref() == Some(id)
    }
    pub fn is_next(&self, id: &str) -> bool {
        self.hold().following.as_deref() == Some(id)
    }
    /// 지금 들리는 곡인지
    pub fn is_on(&self, id: &str) -> bool {
        self.hold().place().0.is_some_and(|t| t.id == id)
    }
    pub fn view(&self) -> Value {
        self.hold().view()
    }
    pub fn cuts(&self) -> [f64; 6] {
        self.hold().cuts
    }
    pub fn wait(&self, seq: i64, seconds: f64) -> Value {
        let mut c = self.hold();
        let until = Instant::now() + Duration::from_secs_f64(if c.playing { seconds } else { 25.0 });
        while c.seq as i64 == seq {
            let left = until.saturating_duration_since(Instant::now()).as_secs_f64();
            if left == 0.0 {
                break;
            }
            c = wait(&self.cv, c, left);
        }
        c.view()
    }
    /// key의 start번째 표본부터(음수면 지금 들리는 곳 조금 앞부터) 풀어 둔 소리: (샘플레이트, 첫 표본 번호, int16 좌우)
    pub fn wave(&self, key: u64, start: i64) -> (i32, i32, Vec<u8>) {
        let (got, rate, start): (Vec<_>, _, _) = {
            let c = self.hold();
            let Some(t) = c.tracks.get(&key).filter(|t| !lock(&t.tape).is_empty()) else { return (0, 0, vec![]) };
            let mut start = start;
            if start < 0 {
                let (now, pos) = c.place();
                let pos = if now.is_some_and(|n| n.key == key) { pos } else { t.pos() };
                start = (((pos - 0.2) * t.rate() as f64) as i64).max(0);
            }
            let tape = lock(&t.tape);
            (tape.iter().filter(|(n, a)| n + a.len() as i64 > start).cloned().collect(), t.rate() as i32, start)
        };
        let Some(at) = got.first().map(|g| g.0) else { return (rate, start as i32, vec![]) };
        let skip = (start - at).max(0) as usize * 2;
        let out = got.iter().flat_map(|(_, a)| a.sound()).skip(skip).flat_map(|v| ((v * 32768.0).round_ties_even().clamp(-32768.0, 32767.0) as i16).to_le_bytes()).collect();
        (rate, start.max(at) as i32, out)
    }
    /// 프로그램이 끝날 때. 장치를 놓지 않고 끝나면 드라이버가 계속 쓰는 중으로 여길 수 있다
    pub fn shut(&self) {
        self.pause();
        let (done, wait) = channel();
        {
            let mut c = self.hold();
            c.calls.clear();
            c.calls.push_back(Call::Leave(done));
            self.cv.notify_all();
        }
        let _ = wait.recv_timeout(Duration::from_secs(4));
    }

    // ---------- feed 스레드 ----------
    fn feed(&self) -> Result<(), String> {
        let (mut flow, mut mine, mut got): (Option<Flow>, u64, bool) = (None, u64::MAX, false);
        loop {
            let (fresh, request) = {
                let mut c = self.hold();
                while c.turn == mine && !(flow.is_some() && c.ahead < AHEAD) {
                    c = self.cv.wait(c).unwrap_or_else(|e| e.into_inner());
                }
                let fresh = c.turn != mine;
                mine = c.turn;
                (fresh, if fresh { c.request.clone() } else { Want::None })
            };
            if fresh {
                got = false;
                flow = match request {
                    Want::None => None,
                    todo => Some(Flow { mine, todo, src: None, stream: None, was: (0, 0), fed: 0, sent: 0, starts: VecDeque::new(), ready: VecDeque::new(), done: false }),
                };
            }
            let Some(f) = &mut flow else { continue };
            let block = f.next(self);
            let mut c = self.hold();
            if c.turn != mine {
                continue;
            }
            match block {
                Err((e, device)) => {
                    flow = None;
                    if got && !device { // 도중에 더 읽을 수 없게 됐다. 읽어 둔 데까지 틀고 곡이 끝난 것처럼 넘어간다
                        eprintln!("decode: {e}");
                        (c.eof, c.request) = (true, Want::None);
                        self.cv.notify_all();
                    } else {
                        self.fail(c, &e, !device);
                    }
                }
                Ok(None) => {
                    (flow, c.eof, c.request) = (None, true, Want::None);
                    self.cv.notify_all();
                }
                Ok(Some(b)) => {
                    got = true;
                    c.ahead += b.a.len() as f64 / b.rate as f64;
                    {
                        let mut tape = lock(&b.track.tape);
                        tape.push_back((b.at, b.a.clone()));
                        while tape.len() > 2 && tape[1].0 < b.at - 5 * b.rate as i64 {
                            tape.pop_front();
                        }
                    }
                    c.blocks.push_back(b);
                    self.cv.notify_all();
                }
            }
        }
    }

    // ---------- play 스레드 ----------
    /// 이 샘플레이트의 곡을 틀 때 장치가 돌 샘플레이트
    fn pick(&self, own: &mut Own, rate: u32) -> Result<u32, String> {
        let (device, (kind, name)) = {
            let mut c = self.hold();
            // 바꿔 주지 않던 장치는 놓을 때까지 그대로 맞춰 쓰고, 새로 열 때 원래 샘플레이트를 다시 청한다
            if c.held.as_ref().is_some_and(|h| h.0 != c.device || c.out.is_none()) {
                c.held = None;
            }
            if let Some(h) = &c.held {
                return Ok(h.1);
            }
            (c.device.clone(), c.parts())
        };
        let mut ask = || -> Result<u32, String> {
            if kind == Kind::Shared { // Windows에서 언제든 바뀔 수 있다
                return first(native::pick(kind, &name, &[rate])?);
            }
            if !own.rates.contains_key(&device) { // 장치를 쓰는 동안에는 물어볼 수 없어 한꺼번에 알아 둔다
                let name = if kind == Kind::Asio { name.split_once(':').map_or("", |p| p.1) } else { &name };
                own.rates.insert(device.clone(), RATES.into_iter().zip(native::pick(kind, name, &RATES)?).collect());
            }
            let known = &own.rates[&device];
            known.get(&rate).or(known.get(&48000)).copied().ok_or_else(|| "The device has no usable sample rate.".into())
        };
        match ask() {
            Ok(r) => Ok(r),
            Err(e) => {
                self.fall_back(e)?;
                first(native::pick(Kind::Shared, "", &[rate])?)
            }
        }
    }
    fn fall_back(&self, e: String) -> Result<(), String> {
        {
            let mut c = self.hold();
            if c.parts().1.is_empty() {
                return Err(e);
            }
            c.note = Some(format!("{e} Using the {} default output.", os::NAME));
            c.device.clear();
        }
        self.changed();
        Ok(())
    }
    /// rate로 도는 출력부를 준비한다
    fn open(&self, own: &mut Own, rate: u32) -> Result<(), Stop> {
        let patient = {
            let c = self.hold();
            if c.out_key == (c.device.clone(), rate) && c.out.is_some_and(|o| o.error().is_none()) {
                return Ok(());
            }
            Instant::now() + Duration::from_secs(if c.worked.as_ref() == Some(&c.device) { 3 } else { 0 }) // 샘플레이트를 바꾸는 동안 잠시 거절하는 드라이버가 있다
        };
        self.close(own);
        let out = loop {
            let (kind, name) = self.hold().parts();
            let got = if kind == Kind::Asio {
                let (k, driver) = name.split_once(':').unwrap_or(("0", &name));
                k.parse().map_err(|_| "Unknown device".to_string()).and_then(|k| Out::open(kind, driver, k, rate))
            } else {
                (if name.is_empty() { native::default_id().map(|d| own.default = d) } else { Ok(()) }).and_then(|_| Out::open(kind, &name, 0, rate))
            };
            match got {
                Ok(o) => break o,
                Err(_) if kind != Kind::Shared && Instant::now() < patient => std::thread::sleep(Duration::from_millis(300)),
                Err(e) => {
                    self.fall_back(e)?;
                    if first(native::pick(Kind::Shared, "", &[rate])?)? != rate {
                        self.hold().skip();
                        return Err(Stop::Restart);
                    }
                }
            }
        };
        let mut c = self.hold();
        out.volume(c.volume, true);
        out.shape(&c.shape);
        own.counted = [0.0; 6];
        (c.out, c.out_key) = (Some(out), (c.device.clone(), out.rate));
        if c.device == c.wanted {
            c.worked = Some(c.device.clone());
            if c.stalls == 0 {
                c.note = None;
            }
        }
        c.marks.clear();
        if out.rate != rate { // 장치가 샘플레이트를 바꿔 주지 않는다. 연 채로 두고 곡을 거기에 맞춰 다시 푼다
            own.rates.remove(&c.device); // 알아 둔 것이 달라졌다. 다음에 열 때 다시 묻는다
            c.held = Some((c.device.clone(), out.rate));
            c.skip();
            return Err(Stop::Refit);
        }
        Ok(())
    }
    /// 출력부가 센 끊김을 1초마다 보고, 새로 생겼으면 까닭을 짐작할 만한 것과 함께 적는다
    fn tally(&self, own: &mut Own, now: bool) {
        let Some(out) = self.hold().out else { return };
        if !now && own.counted_at.elapsed().as_secs_f64() < 1.0 {
            return;
        }
        own.counted_at = Instant::now();
        let (was, cpu) = (own.cpu, cpu_times());
        own.cpu = Some(cpu);
        let (mut got, mut new) = ([0.0; 6], [0.0; 6]);
        for (i, v) in out.cuts().split(',').enumerate().take(6) {
            got[i] = v.parse().unwrap_or(0.0);
            new[i] = got[i] - own.counted[i];
        }
        own.counted = got;
        if new.iter().all(|v| *v == 0.0) {
            return;
        }
        let ((track, pos), ahead, kind) = {
            let mut c = self.hold();
            for i in 0..6 {
                c.cuts[i] += new[i];
            }
            (c.place(), c.ahead, c.parts().0)
        };
        let total = was.map_or(0.0, |w| cpu.1 - w.1);
        let what: Vec<String> = (0..3).filter(|i| new[2 * i] != 0.0).map(|i| format!("{} x{:.0} ({:.0} ms)", CUTS[i], new[2 * i], new[2 * i + 1])).collect();
        (self.on_cut)(&[
            what.join(", "),
            format!("{} {} Hz {}", ["shared", "exclusive", "asio"][kind as usize], out.rate, out.format()),
            format!("decoded ahead {ahead:.1} s"),
            if total > 0.0 { format!("CPU {:.0}%", 100.0 - 100.0 * (cpu.0 - was.unwrap().0) / total) } else { "CPU ?".into() },
            track.map_or(String::new(), |t| format!("{}:{:02} {}", pos as i64 / 60, pos as i64 % 60, t.path.rsplit(std::path::MAIN_SEPARATOR).next().unwrap_or(""))),
        ].join("  "));
    }
    fn close(&self, own: &mut Own) {
        self.tally(own, true);
        let Some(out) = self.hold().out.take() else { return };
        let until = Instant::now() + Duration::from_millis(100);
        while !out.quiet() && out.error().is_none() && Instant::now() < until { // 줄어드는 꼬리가 장치에서 다 나갈 때까지
            std::thread::sleep(Duration::from_millis(5));
        }
        std::thread::sleep(Duration::from_millis(50));
        out.close();
    }
    /// 들리던 자리부터 다시 푼다
    fn again(&self) {
        let mut c = self.hold();
        let (track, at) = c.place();
        if let (Some(t), false) = (track, c.broken) { // 틀 수 없던 곡은 재생을 누를 때 다시 열어 본다
            let (was, playing) = (c.following.take(), c.playing);
            let stepped = std::mem::take(&mut c.stepped);
            c.start(&self.cv, Track::new(&t.id, &t.path, at, stepped), playing);
            c.following = was;
        }
    }
    /// 장치가 바뀌었거나 사라졌을 때
    fn reopen(&self, own: &mut Own) {
        self.again();
        self.close(own);
        self.changed();
    }
    fn run(&self, own: &mut Own) -> Result<(), String> {
        loop {
            let job = {
                let mut c = self.hold();
                let busy = c.playing && (!c.blocks.is_empty() || c.eof);
                if c.calls.is_empty() && !busy {
                    let t = if c.out.is_some() && !c.marks.is_empty() && c.playing { 0.05 } else { 1.0 };
                    c = wait(&self.cv, c, t);
                }
                c.calls.pop_front()
            };
            match job {
                Some(Call::Pick(rate, to)) => {
                    let _ = to.send(self.pick(own, rate));
                    continue;
                }
                Some(Call::Reopen) => {
                    self.reopen(own);
                    continue;
                }
                Some(Call::Leave(to)) => {
                    self.close(own);
                    let _ = to.send(());
                    loop {
                        std::thread::park();
                    }
                }
                None => {}
            }
            self.listen();
            self.tally(own, false);
            let (out, playing, ended, quiet_at, plain) = {
                let c = self.hold();
                (c.out, c.playing, c.ended, c.quiet_at, c.parts().1.is_empty())
            };
            if let Some(o) = out {
                if let Some(e) = o.error() {
                    eprintln!("output: {e}");
                    let give_up = {
                        let mut c = self.hold();
                        c.stalls = if o.taken() > o.rate as f64 * 2.0 { 0 } else { c.stalls + 1 };
                        let g = c.stalls > 1; // 다시 열어도 소리가 나가지 않는다
                        if g {
                            (c.stuck, c.stalls) = (true, 0);
                        }
                        g
                    };
                    if give_up {
                        self.fall_back(e)?;
                    }
                    self.reopen(own);
                    continue;
                }
                if !playing && quiet_at.elapsed().as_secs_f64() > IDLE && o.quiet() { // 오래 멈춰 있으면 장치를 놓아준다
                    if ended { self.close(own) } else { self.reopen(own) }
                    continue;
                }
                if plain && own.default_at.elapsed().as_secs_f64() > 1.0 { // Windows 기본 장치가 바뀌면 따라간다
                    own.default_at = Instant::now();
                    let now = native::default_id()?;
                    if !now.is_empty() && now != own.default {
                        self.reopen(own);
                        continue;
                    }
                }
            }
            match self.push(own) {
                Ok(()) => {}
                Err(Stop::Restart) => self.reopen(own),
                Err(Stop::Refit) => {
                    self.again();
                    self.changed();
                }
                Err(Stop::Bad(e)) => return Err(e),
            }
        }
    }
    /// 풀어 둔 소리 한 조각을 출력부에 넘긴다
    fn push(&self, own: &mut Own) -> Result<(), Stop> {
        let (track, a, rate, turn, out, same) = {
            let mut c = self.hold();
            if !c.playing {
                return Ok(());
            }
            let Some(b) = c.blocks.front() else {
                if c.eof && !c.ended && c.out.is_none_or(|o| o.heard() >= o.written() - 1.0 && o.quiet()) {
                    if let Some(t) = &c.track {
                        t.pos.store(c.place().1.to_bits(), Relaxed);
                    }
                    (c.playing, c.ended, c.quiet_at) = (false, true, Instant::now());
                    c.marks.clear();
                    if let Some(o) = c.out {
                        o.pause();
                    }
                    drop(c);
                    self.changed();
                } else {
                    drop(wait(&self.cv, c, PART));
                }
                return Ok(());
            };
            (b.track.clone(), b.a.clone(), b.rate, c.turn, c.out, c.out_key == (c.device.clone(), b.rate))
        };
        let ok = same && out.is_some_and(|o| o.error().is_none());
        if !ok {
            if let Some(o) = out { // 샘플레이트가 다른 곡으로 넘어간다. 앞 곡이 다 나간 뒤에 바꾼다
                if o.taken() < o.written() || !self.hold().marks.is_empty() && o.heard() < o.written() - 1.0 {
                    std::thread::sleep(Duration::from_millis(20));
                    return Ok(());
                }
            }
            self.open(own, rate)?;
        }
        if !self.sure(&track) {
            drop(wait(&self.cv, self.hold(), PART));
            return Ok(());
        }
        let n = a.len().min(((rate as f64 * PART).round_ties_even() as usize).max(1));
        let levelled = self.levelled(&track, &a.sound()[..n * 2], rate);
        let mut c = self.hold();
        let Some(o) = c.out else { return Ok(()) };
        let Some(front) = c.blocks.front() else { return Ok(()) };
        if c.turn != turn && front.track.key != track.key || !c.playing {
            return Ok(());
        }
        let at = front.at;
        let last = c.marks.back().map(|m| m.1.key);
        if last != Some(track.key) {
            if last.is_none() {
                o.play(track.pos() > 0.0);
            }
            c.marks.push_back((o.written(), track.clone(), at));
        }
        let n = o.write(levelled.as_deref().unwrap_or(&a.sound()[..n * 2]));
        if n > 0 {
            let b = c.blocks.front_mut().unwrap();
            b.a.from += n;
            b.at += n as i64;
            if b.a.len() == 0 {
                c.blocks.pop_front();
            }
            c.ahead -= n as f64 / rate as f64;
            self.cv.notify_all();
        } else { // 출력부에 1초치가 찼다. 들리기 시작하거나 곡이 바뀌는 순간만 촘촘히 보고, 그 밖에는 푹 쉰다
            let t = if c.live && c.marks.len() < 2 { 0.1 } else { 0.01 };
            drop(wait(&self.cv, c, t));
        }
        Ok(())
    }
    /// 곡의 첫 소리를 내보내도 되는지. 음량을 맞춰야 하는데 아직 재는 중이면 잠깐 기다린다
    fn sure(&self, track: &Track) -> bool {
        if self.hold().level.is_some_and(|l| l.0 == track.key) || (self.gain_of)(&track.id).is_ok() {
            return true;
        }
        let mut c = self.hold();
        match &c.unsure {
            Some((key, until)) if *key == track.key => Instant::now() >= *until,
            _ => {
                c.unsure = Some((track.key, Instant::now() + PATIENT));
                false
            }
        }
    }
    /// 곡 사이 음량 맞추기. 재생 중에 값이 바뀌면 0.1초에 걸쳐 따라간다. 그대로면 None
    fn levelled(&self, track: &Track, a: &[f32], rate: u32) -> Option<Vec<f32>> {
        let want = (self.gain_of)(&track.id).unwrap_or_else(|v| v);
        let (n, now, was) = {
            let mut c = self.hold();
            let was = c.level.filter(|l| l.0 == track.key).map_or(want, |l| l.1);
            let n = a.len() / 2;
            let most = n as f64 / rate as f64 * 10.0;
            let now = was + (want - was).clamp(-most, most);
            c.level = Some((track.key, now));
            (n, now, was)
        };
        if was == 1.0 && now == 1.0 {
            return None;
        }
        let step = if n > 1 { (now - was) / (n - 1) as f64 } else { 0.0 };
        Some(a.chunks_exact(2).enumerate().flat_map(|(i, v)| {
            let g = if i + 1 == n && n > 1 { now } else { i as f64 * step + was } as f32;
            [v[0] * g, v[1] * g]
        }).collect())
    }
    /// 다음 곡의 소리가 실제로 들리기 시작했는지 본다
    fn listen(&self) {
        {
            let mut c = self.hold();
            let (Some(o), Some(mark)) = (c.out, c.marks.front().map(|m| m.0)) else { return };
            let (h, Some(t)) = (o.heard(), c.place().0) else { return };
            let began = c.playing && !c.live && h > mark.max(c.woke);
            c.live |= began;
            if c.track.as_ref().is_some_and(|n| n.key == t.key) && !began {
                return;
            }
            while c.marks.len() > 1 && c.marks[0].1.key != t.key {
                c.marks.pop_front();
            }
            c.tracks.retain(|k, _| *k >= t.key);
            c.track = Some(t);
        }
        self.changed();
    }
}

fn first(v: Vec<u32>) -> Result<u32, String> {
    v.first().copied().ok_or_else(|| "The device has no usable sample rate.".into())
}

/// play 스레드만 쓰는 것
struct Own {
    rates: HashMap<String, HashMap<u32, u32>>,
    counted: [f64; 6], // 지금 출력부에서 이미 센 끊김
    counted_at: Instant,
    cpu: Option<(f64, f64)>,
    default: String,
    default_at: Instant,
}

/// 곡을 차례로 풀어 조각으로 내놓는 것. 곡이 끝나면 following으로 이어 간다
struct Flow {
    mine: u64,
    todo: Want,
    src: Option<Source>,
    stream: Option<Soxr>,
    was: (u32, u32),
    fed: usize,
    sent: i64,
    starts: VecDeque<(i64, Arc<Track>, i64)>,
    ready: VecDeque<Piece>,
    done: bool,
}
impl Flow {
    /// 오류의 둘째 값은 소리 장치를 쓸 수 없는 것인지. 파일의 문제와 달리 다른 곡으로 넘어가도 소용없다
    fn next(&mut self, e: &Engine) -> Result<Option<Piece>, (String, bool)> {
        loop {
            if let Some(b) = self.ready.pop_front() {
                return Ok(Some(b));
            }
            if self.done {
                return Ok(None);
            }
            if let Some(src) = &mut self.src {
                match src.next().map_err(|e| (e, false))? {
                    Some(a) => {
                        self.fed += a.len() / 2;
                        let a = match &mut self.stream {
                            Some(s) => {
                                let mut out = vec![];
                                s.push(&a, false, &mut out);
                                out
                            }
                            None => a,
                        };
                        self.split(a);
                    }
                    None => (self.src, self.todo) = (None, Want::Next),
                }
                continue;
            }
            let (track, src) = match std::mem::replace(&mut self.todo, Want::Next) {
                Want::This(t) => {
                    let s = Source::open(&t.path, t.pos()).map_err(|e| (e, false))?;
                    (t, s)
                }
                _ => {
                    let id = {
                        let mut c = e.hold();
                        if c.turn != self.mine {
                            self.done = true;
                            continue;
                        }
                        c.following.take()
                    };
                    // 못 여는 곡이면 지금 곡을 끝까지 튼 뒤 화면이 알아서 넘어간다
                    let Some((t, s)) = id.and_then(|id| {
                        let t = Track::new(&id, &(e.path_of)(&id).ok()?, 0.0, true);
                        let s = Source::open(&t.path, 0.0).ok()?;
                        Some((t, s))
                    }) else {
                        self.flush();
                        self.done = true;
                        continue;
                    };
                    let mut c = e.hold();
                    if c.turn != self.mine {
                        self.done = true;
                        continue;
                    }
                    c.tracks.insert(t.key, t.clone());
                    (t, s)
                }
            };
            let (to, from) = channel();
            e.hold().calls.push_back(Call::Pick(src.rate, to));
            e.cv.notify_all();
            let rate = from.recv().unwrap_or_else(|_| Err("The sound output stopped.".into())).map_err(|e| (e, true))?;
            track.rate.store(rate, Relaxed);
            if self.was != (src.rate, rate) {
                self.flush();
                (self.was, self.fed, self.sent) = ((src.rate, rate), 0, 0);
                self.starts.clear();
                self.stream = if src.rate != rate { Some(Soxr::stream(src.rate, rate).ok_or(("Couldn't convert the sample rate.".to_string(), false))?) } else { None };
            }
            let at = (self.fed as f64 * rate as f64 / src.rate as f64).round_ties_even() as i64;
            self.starts.push_back((at, track.clone(), (track.pos() * rate as f64).round_ties_even() as i64));
            self.src = Some(src);
        }
    }
    fn flush(&mut self) {
        if let Some(s) = &mut self.stream {
            let mut out = vec![];
            s.push(&[], true, &mut out);
            self.stream = None;
            self.split(out);
        }
    }
    /// 샘플레이트 변환기는 곡 끝을 다음 곡의 앞과 함께 내놓으므로, 곡이 바뀌는 자리에서 나눈다
    fn split(&mut self, a: Vec<f32>) {
        let (all, mut from) = (Arc::new(a), 0);
        let len = all.len() / 2;
        while from < len {
            while self.starts.len() > 1 && self.starts[1].0 <= self.sent {
                self.starts.pop_front();
            }
            let n = if self.starts.len() > 1 { (len - from).min((self.starts[1].0 - self.sent) as usize) } else { len - from };
            let (at, t, base) = &self.starts[0];
            self.ready.push_back(Piece { track: t.clone(), at: base + self.sent - at, a: Block { all: all.clone(), from, to: from + n }, rate: t.rate() });
            self.sent += n as i64;
            from += n;
        }
    }
}
