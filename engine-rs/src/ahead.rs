//! 이펙트 랙의 소리 길. 이퀄라이저와 좌우 처리까지 지난 소리를 플러그인 프로그램(host)에 보내고, 돌아온 소리를 피크 처리에 넘긴다.
//! 출력부가 필요로 하기 전에 앞을 미리 처리해 두므로, 플러그인에 지연이 있어도 화면과 소리가 어긋나지 않는다.
//! 플러그인 프로그램이 늦거나 죽으면 플러그인을 거치지 않은 소리로 이어 간다. 랙을 쓰지 않으면 이 파일의 것은 아무것도 돌지 않는다.
//! Windows판의 rack.cs를 옮긴 것이다. 한쪽을 고치면 다른 쪽도 고친다.
use crate::link::{Got, Link, ACTIVE, BLOCK, FRAMES, INAUDIO, INMAIN, KIND, LATENCY, RATE, VERSION, WANT};
use crate::sound::{Core, Dsp, Line, Ring};
use crate::util::lock;
use std::sync::atomic::{AtomicBool, AtomicU32, Ordering::SeqCst};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};

/// 플러그인 프로그램 하나와 잇는 끈
pub struct Rack {
    link: Link,
    ready: AtomicBool,
    dead: AtomicBool,
    owed: Mutex<Option<Instant>>, // 아직 오지 않은 답을 언제부터 기다리는지
    rate: AtomicU32,
}
static NOW: Mutex<Option<Arc<Rack>>> = Mutex::new(None);
pub fn now() -> Option<Arc<Rack>> {
    lock(&NOW).clone()
}
// 아래 여섯은 rack.rs가 부른다
pub fn open(name: &str) -> Result<(), String> {
    let link = Link::make(name)?;
    *lock(&NOW) = Some(Arc::new(Rack { link, ready: AtomicBool::new(false), dead: AtomicBool::new(false), owed: Mutex::new(None), rate: AtomicU32::new(0) }));
    Ok(())
}
pub fn lend(_: &str, c: &mut std::process::Command) {
    if let Some(r) = now() {
        r.link.lend(c);
    }
}
pub fn lent(pid: u32) {
    if let Some(r) = now() {
        r.link.lent(pid);
    }
}
pub fn arm(_: u32) {
    if let Some(r) = now() {
        r.ready.store(true, SeqCst);
    }
}
pub fn close() {
    lock(&NOW).take();
}
/// 죽을 때 부르던 플러그인
pub fn culprit() -> i64 {
    now().map_or(0, |r| if r.link.head(INMAIN) != 0 { r.link.head(INMAIN) } else { r.link.head(INAUDIO) }) as i64
}
/// 플러그인 하나가 소리를 붙들고 놓지 않는다. 다른 플러그인을 여느라 바쁜 동안에는 더 기다린다
pub fn hung() -> bool {
    let Some(r) = now() else { return false };
    if r.free() || r.dead.load(SeqCst) {
        return false;
    }
    let most = if r.link.head(INAUDIO) == 0 && r.link.head(INMAIN) != 0 { 40 } else { 6 };
    let owed = *lock(&r.owed);
    owed.is_some_and(|t| t.elapsed().as_secs() >= most)
}
impl Rack {
    /// 답을 기다린다. 늦으면 false이고, 늦게 온 답은 free에서 치운다
    fn send(&self, kind: i32, n: i64, ms: i64) -> bool {
        self.link.put(KIND, kind);
        self.link.put(FRAMES, n as i32);
        self.link.go();
        match self.link.wait(ms as i32) {
            Got::Done => return true,
            Got::Dead => self.dead.store(true, SeqCst),
            Got::Late => *lock(&self.owed) = Some(Instant::now()),
        }
        false
    }
    fn free(&self) -> bool {
        if self.dead.load(SeqCst) {
            return false;
        }
        let mut owed = lock(&self.owed);
        if owed.is_some() {
            match self.link.wait(0) {
                Got::Done => *owed = None,
                Got::Dead => self.dead.store(true, SeqCst),
                Got::Late => {}
            }
        }
        owed.is_none()
    }
    fn apply(&self, rate: u32, ms: i64) -> bool {
        self.link.put(RATE, rate as i32);
        self.rate.store(rate, SeqCst);
        self.send(2, 0, ms)
    }
    /// pre의 at부터 n프레임을 플러그인에 지나게 한다
    fn process(&self, pre: &[f32], at: i64, n: i64, ms: i64) -> bool {
        let (size, to) = (pre.len() as i64 / 2, self.link.input());
        for i in 0..n as usize {
            let j = ((at + i as i64) % size) as usize * 2;
            (to[2 * i], to[2 * i + 1]) = (pre[j], pre[j + 1]);
        }
        self.send(1, n, ms)
    }
}

/// 랙이 켜졌으면 앞서 처리하는 스레드를 띄운다. 소리를 넣을 때마다 불린다
pub fn join(core: &Arc<Core>) {
    if now().is_none() {
        return;
    }
    let from = {
        let mut s = lock(&core.s);
        if s.line.is_some() || s.quit {
            return;
        }
        let at = s.rd;
        s.line = Some(Line::new(core.rate, at, s.look.as_ref()));
        at
    };
    let c = core.clone();
    std::thread::spawn(move || {
        if std::panic::catch_unwind(|| run(&c, from)).is_err() {
            eprintln!("rack: the sound path stopped");
        }
        let mut s = lock(&c.s);
        (s.line, s.blend) = (None, 0.0);
    });
}

fn run(core: &Core, from: i64) {
    crate::os::urgent();
    const N: i64 = BLOCK as i64;
    const NONE: i64 = i64::MIN;
    let ms = |v: u64| Duration::from_millis(v);
    let (rate, size, lead) = (core.rate as i64, 2 * core.rate as i64, core.rate as i64 * 6 / 100);
    let mut dsp = Dsp::new(core.rate);
    let (mut ring, mut have, mut pre) = (vec![0f32; rate as usize * 2], from, vec![0f32; size as usize * 2]); // ring: 통의 사본. have 앞까지 베꼈다
    let (mut gone, mut look, mut version, mut late) = (-1, -1, 0, 0);
    // p: 다 된 자리, a: pre를 채운 자리, f: 플러그인에 넣은 자리, o: 플러그인이 내놓은 자리(지연을 뺀 것), thin: 소리가 모자라 무음을 넣기 시작한 자리
    let (mut p, mut a, mut first, mut f, mut o, mut thin, mut was) = (0i64, 0i64, 0i64, NONE, NONE, -1i64, -1i64);
    let (mut grew, mut began, mut joined, mut mix) = (Instant::now(), Instant::now(), false, 0f64);
    let mut link: Option<Arc<Rack>> = None;
    loop {
        let (got, now) = (self::now(), Instant::now());
        let (r, w, live, rest);
        {
            let s = &mut *lock(&core.s);
            let Some(line) = &mut s.line else { return };
            line.on = got.is_some();
            if s.quit || !line.on && (s.blend == 0.0 || s.paused && s.fade <= 0.0) {
                return;
            }
            if look != s.look_at {
                look = s.look_at;
                if let Some(l) = &s.look {
                    dsp.set(&l.only(false));
                }
                if !s.began {
                    dsp.snap();
                }
            }
            (r, w, live, rest) = (s.rd, s.wr, s.began, s.paused);
            have = have.max(w - s.cap);
            while have < w {
                let k = (have % s.cap) as usize;
                let n = (w - have).min(s.cap - k as i64);
                ring[k * 2..(k + n as usize) * 2].copy_from_slice(&s.ring[k * 2..(k + n as usize) * 2]);
                have += n;
            }
            if gone != s.turn || thin >= 0 && w > thin || p < r {
                gone = s.turn;
                (p, a, first, thin, joined, mix, began, f, o) = (r, r, r, -1, false, 0.0, now, NONE, NONE);
                line.to = r;
                line.from = if live { r + rate / 20 } else { r };
                dsp.snap();
            }
        }
        if let Some(g) = &got {
            if link.as_ref().is_none_or(|l| !Arc::ptr_eq(l, g)) {
                (link, joined, f, began) = (got.clone(), false, NONE, now);
            }
        }
        let Some(k) = &link else {
            core.nudge.wait(5);
            continue;
        };
        if w != was {
            (was, grew) = (w, now);
        }
        let ring = Ring { a: &ring, cap: rate, wr: w };
        let mut up = got.is_some() && k.ready.load(SeqCst) && k.free();
        let spare = if live { ((p - r) * 1000 / rate - 12).max(4) } else { 1500 }; // 이만큼(ms)까지는 기다려도 소리가 끊기지 않는다
        if up && (k.rate.load(SeqCst) != core.rate || k.link.head(WANT) != 0) && mix == 0.0 {
            up = k.apply(core.rate, spare);
            (joined, f) = (false, NONE);
        }
        let fx = up && k.link.head(ACTIVE) > 0 && k.rate.load(SeqCst) == core.rate;
        let wait = if fx { (k.link.head(LATENCY) as i64).min(rate * 7 / 10) } else { 0 };
        if !fx { // 여기서부터는 플러그인을 거치지 않은 소리다. mix가 남아 있으면 곧바로 다시 뜬 랙을 쓰지 못한다
            (joined, mix) = (false, 0.0);
        }
        if fx && f == NONE {
            version = k.link.head(VERSION);
            f = first.max(p - rate / 10);
            o = f - wait;
        }
        // 이퀄라이저와 좌우 처리
        let mut need = if fx { p.max(f) } else { p } + N;
        if fx && !joined {
            need = need.max(p + wait);
        }
        let ahead = dsp.ahead as i64;
        let mut to = (r + lead + wait + 3 * N).min(w - ahead);
        if to < need && now - grew > ms(if live { 10 } else { 60 }) {
            to = need;
            if to > w - ahead && thin < 0 {
                thin = w;
            }
        }
        while a < to {
            let (x, y) = if dsp.on { dsp.next(&ring, a) } else if a < w { ring.get(a) } else { (0.0, 0.0) };
            let j = (a % size) as usize * 2;
            (pre[j], pre[j + 1]) = (x, y);
            a += 1;
        }

        let hold = !live && !fx && got.is_some() && !(up && k.link.head(ACTIVE) == 0 && k.link.head(WANT) == 0) && now - began < ms(2500); // 아직 소리가 나기 전이면, 플러그인이 준비되기를 잠깐 기다린다
        let room = p < r + lead && !(p >= w && thin >= 0);
        let mut n = N;
        if fx && !joined { // 지나간 소리를 먼저 흘려 넣어 지금 자리까지 따라붙는다
            if o == p {
                joined = true;
                continue;
            }
            if o < p && !(live && room && p - r < lead / 2) {
                n = N.min(p - o);
                if a >= f + n {
                    if k.process(&pre, f, n, spare) {
                        f += n;
                        o += n;
                    } else {
                        f = NONE;
                        late += 1;
                    }
                    continue;
                }
            }
            if o > p {
                n = N.min(o - p);
            }
            if !live && o < p {
                core.nudge.wait(2);
                continue;
            }
        }
        if !room || hold {
            if !(fx && !joined && o < p && a >= f + N.min(p - o)) {
                core.nudge.wait(if rest { 20 } else { 5 });
            }
            continue;
        }
        let mut done = [0f32; BLOCK * 2];
        if a < if joined { f } else { p } + n {
            core.nudge.wait(2);
            continue;
        }
        for i in 0..n as usize {
            let j = ((p + i as i64) % size) as usize * 2;
            (done[2 * i], done[2 * i + 1]) = (pre[j], pre[j + 1]);
        }
        if joined {
            if !k.process(&pre, f, n, spare) {
                (joined, f, mix) = (false, NONE, 0.0);
                late += 1;
                if live && !rest {
                    lock(&core.s).cut(2, n as f64 * 1000.0 / rate as f64);
                }
                continue;
            }
            let off = k.link.head(WANT) != 0 || k.link.head(VERSION) != version || got.is_none();
            let start = !live && p == first;
            let m0 = if start { 1.0 } else { mix };
            let m1 = if off { 0.0 } else if start { 1.0 } else { (mix + 0.5).min(1.0) };
            let wet = k.link.output();
            for i in 0..n as usize {
                let m = m0 + (m1 - m0) * (i + 1) as f64 / n as f64;
                for c in 2 * i..2 * i + 2 {
                    done[c] = if m == 1.0 { wet[c] } else { (done[c] as f64 + (wet[c] - done[c]) as f64 * m) as f32 };
                }
            }
            mix = m1;
            f += n;
            o += n;
            if off {
                (joined, f) = (false, NONE);
            }
        }
        let s = &mut *lock(&core.s);
        if let (Some(line), true) = (&mut s.line, gone == s.turn) {
            line.put(p, &done[..n as usize * 2]);
            line.to = p + n;
            line.seen = late;
        }
        p += n;
    }
}
