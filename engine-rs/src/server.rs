//! 로컬 전용 서버. 재생목록(원본 경로 + 태그)을 관리하고, 재생할 곡만 분석한다.
//!
//! library/playlist.json      재생목록들
//! settings.json              설정
//! library/beats.json         사용자가 고친 박자. 곡 id -> [첫 박 위치, 템포 배율] (beats::refit)
//! library/<id>/data.z        분석 결과, spec.z 스펙트로그램, levels.z 음량 (store.rs). data.z의 수정 시각이 마지막으로 들은 때
//! library/<id>/kicks1.bin    킥이 울리는 시각과 세기
//! library/<id>/cover.id      커버 그림의 이름(그림이 없는 곡은 빈 파일)
//! library/covers/<이름>.jpg  커버 그림. 같은 그림은 하나만 둔다
//! library/<id>/audio.wav     1.1까지 쓰던 재생용 파일. 원본이 없어진 곡의 것만 남아 있다
//!
//! 잠금은 늘 kicks·levels·tidy, cover, STATE, 엔진 차례로 잡는다.
use crate::analyze::{DATA_VERSION, KICKS, TURNS};
use crate::engine::{Engine, CUTS};
use crate::http::{Reply, Request};
use crate::util::{is_id, lock, normcase, resolve, round_to, said, sha16, spread, wait, Pool, J};
use crate::worker::{self, Failed};
use crate::{av, beats, rack, store};
use indexmap::IndexMap;
use serde_json::{json, Value};
use std::collections::{HashMap, HashSet};
use std::path::{Path, PathBuf};
use std::sync::{Arc, Condvar, Mutex, MutexGuard, OnceLock};
use std::time::{Duration, Instant, SystemTime};

const AUDIO: [&str; 17] = ["mp3", "wav", "flac", "ogg", "oga", "opus", "m4a", "m4b", "aac", "aif", "aiff", "wma", "ape", "wv", "tta", "mp2", "mka"];
const COVER: i32 = 640; // 커버 그림의 한 변
const LIMIT: f64 = 500.0; // 분석 결과를 두는 용량(MB)의 기본값

struct List {
    id: String,
    name: String,
    ids: Vec<String>,
}
type Fix = (f64, i32); // 첫 박 위치, 템포 배율

struct State {
    entries: IndexMap<String, J>, // id -> 곡 정보. 이번 실행에서 목록에서 뺀 곡도 남겨 두어 실행 취소가 된다
    lists: Vec<List>,
    settings: J,
    fixes: IndexMap<String, Fix>,
    rev: u64,
    marks: u64, // 곡의 키와 BPM이 바뀐 횟수. 목록 전체(rev)를 다시 받지 않게 따로 센다
    tick: u64,
    jobs: IndexMap<String, J>, // id -> {pct, msg, playable, dur, error}
    scan: J,
    latest: Option<String>,
    kicks_for: Option<String>, // 화면이 마지막으로 킥을 물은 곡
    turning: HashSet<String>,
    packed: bool, // 옛 분석 결과를 다 압축했는지
}
static STATE: OnceLock<Mutex<State>> = OnceLock::new();
static NEWS: Condvar = Condvar::new(); // 화면이 1초마다 되묻지 않고, 바뀐 것이 생기면 바로 답을 받게 한다
static HOME: OnceLock<PathBuf> = OnceLock::new();
static PLAYER: OnceLock<Arc<Engine>> = OnceLock::new();
static ANALYZE: Pool = Pool::new(2); // 지금 고른 곡이 다음 곡 미리 분석에 막히지 않게 둘
static SCAN: Pool = Pool::new(1);
static TURN: Pool = Pool::new(1); // 전에 분석한 곡의 변속 확인
static ONE_LEVELS: Mutex<()> = Mutex::new(());
static ONE_COVER: Mutex<()> = Mutex::new(());
static ONE_KICKS: Mutex<()> = Mutex::new(());
static ONE_TIDY: Mutex<()> = Mutex::new(());

fn state() -> MutexGuard<'static, State> {
    lock(STATE.get().expect("state"))
}
fn player() -> &'static Engine {
    PLAYER.get().expect("player")
}
fn home() -> &'static Path {
    HOME.get().expect("home")
}
fn lib() -> PathBuf {
    home().join("library")
}

impl State {
    /// 작업, 목록, 검사 상태가 바뀌었음을 기다리는 화면에 알린다
    fn touch(&mut self) {
        self.tick += 1;
        NEWS.notify_all();
    }
    /// 원본 파일. 없어졌으면 None
    fn src(&self, sid: &str) -> Option<PathBuf> {
        self.entries.get(sid)?.get("path")?.as_str().map(PathBuf::from).filter(|p| p.is_file())
    }
    fn fix(&self, sid: &str) -> Fix {
        self.fixes.get(sid).copied().unwrap_or((0.0, 0))
    }
    fn job(&mut self, sid: &str, v: Value) {
        if let (Some(j), Value::Object(v)) = (self.jobs.get_mut(sid), v) {
            j.extend(v);
        }
    }
    fn songs(&self) -> Vec<&J> {
        let used: HashSet<&String> = self.lists.iter().flat_map(|l| &l.ids).collect();
        self.entries.iter().filter(|(i, _)| used.contains(i)).map(|e| e.1).collect()
    }
    fn lists(&self) -> Value {
        self.lists.iter().map(|l| json!({"id": l.id, "name": l.name, "ids": l.ids})).collect()
    }
    /// changed=false: 화면이 다시 받을 필요가 없는 변경(음량 측정값 등)
    fn save(&mut self, changed: bool) {
        self.rev += changed as u64;
        later(|w| w.list = true);
        self.touch();
    }
    /// 목록 전체를 글로. 곡 정보를 베끼지 않고 바로 적는다
    fn text(&self) -> String {
        format!("\"lists\":{},\"songs\":{}", self.lists(), serde_json::to_string(&self.songs()).unwrap_or("[]".into()))
    }
    fn new_list(&mut self, name: &str, ids: Vec<String>) -> String {
        let base: String = name.trim().chars().take(60).collect();
        let base = if base.is_empty() { "Playlist".into() } else { base };
        let name = (1..).map(|k| if k == 1 { base.clone() } else { format!("{base} {k}") }).find(|n| self.lists.iter().all(|l| l.name != *n)).unwrap();
        let id = crate::util::random(4);
        self.lists.push(List { id: id.clone(), name, ids });
        id
    }
    fn list(&mut self, id: Option<&str>) -> usize {
        self.lists.iter().position(|l| Some(l.id.as_str()) == id).unwrap_or(0)
    }
    /// 분석 결과가 있고, 지금 분석 방식으로 만든 것인지. 원본이 없어진 곡은 옛 결과라도 쓴다
    fn is_current(&self, sid: &str) -> bool {
        let d = lib().join(sid);
        store::has(&d, "data") && store::has(&d, "spec") && (made_with(&d) == Some(self.fix(sid)) || self.src(sid).is_none())
    }
}
fn touch() {
    state().touch();
}

/// 디스크에 적을 것. 디스크가 느려도 소리와 화면이 기다리지 않게 잠금 밖에서 적고, 잇따라 바뀌면 마지막 것만 적는다
struct Work {
    list: bool,
    fixes: bool,
    busy: bool,
}
static WORK: Mutex<Work> = Mutex::new(Work { list: false, fixes: false, busy: false });
static WRITE: Condvar = Condvar::new();

fn later(f: impl FnOnce(&mut Work)) {
    f(&mut lock(&WORK));
    WRITE.notify_all();
}
fn writer() {
    loop {
        let (list, fixes) = {
            let mut w = lock(&WORK);
            w.busy = false;
            WRITE.notify_all();
            while !w.list && !w.fixes {
                w = WRITE.wait(w).unwrap_or_else(|e| e.into_inner());
            }
            w.busy = true;
            (std::mem::take(&mut w.list), std::mem::take(&mut w.fixes))
        };
        let _ = std::fs::create_dir_all(lib());
        if fixes {
            let text = json!(state().fixes).to_string();
            write(&lib().join("beats.json"), &text);
        }
        if list {
            let text = format!("{{{}}}", state().text());
            write(&lib().join("playlist.json"), &text);
        }
    }
}
/// 적을 것이 남지 않을 때까지 기다린다. 프로그램이 끝날 때
fn written() {
    let until = Instant::now() + Duration::from_millis(1500);
    let mut w = lock(&WORK);
    while (w.list || w.fixes || w.busy) && Instant::now() < until {
        w = wait(&WRITE, w, until.saturating_duration_since(Instant::now()).as_secs_f64());
    }
}

/// 다 쓴 뒤에 바꿔치기한다. 도중에 전원이 꺼지거나 여럿이 한꺼번에 저장해도 파일이 반만 남지 않는다
fn write(f: &Path, text: &str) -> bool {
    use std::io::Write;
    static ONE: Mutex<()> = Mutex::new(());
    let _one = lock(&ONE);
    let tmp = f.with_extension("tmp");
    let r = std::fs::File::create(&tmp).and_then(|mut h| h.write_all(text.as_bytes()).and_then(|_| h.sync_all())).and_then(|_| store::place(&tmp, f));
    if let Err(e) = &r {
        eprintln!("{}: {e}", f.display());
    }
    r.is_ok()
}

fn get(f: &Path) -> Option<Value> {
    serde_json::from_slice(&std::fs::read(f).ok()?).ok()
}

/// 소리가 끊긴 것을 dropouts.txt에 한 줄씩 남긴다. 켤 때마다 지워지는 log.txt와 달리 이어서 적고, 너무 길어지면 옛것부터 버린다
fn on_cut(text: &str) {
    use std::io::Write;
    let f = home().join("dropouts.txt");
    if std::fs::metadata(&f).is_ok_and(|m| m.len() > 200_000) {
        let all = String::from_utf8_lossy(&std::fs::read(&f).unwrap_or_default()).into_owned();
        let lines: Vec<&str> = all.split_inclusive('\n').collect();
        write(&f, &lines[lines.len().saturating_sub(500)..].concat());
    }
    if let Err(e) = std::fs::File::options().append(true).create(true).open(&f).and_then(|mut h| h.write_all(format!("{}  {text}\r\n", crate::util::local_time()).as_bytes())) {
        eprintln!("dropouts.txt: {e}");
    }
}

// ---------- 재생목록 ----------
fn read_playlist(f: &Path) -> Option<(Vec<Value>, Vec<Value>)> {
    Some(match get(f)? {
        Value::Array(songs) => (songs, vec![]), // 재생목록이 하나뿐이던 버전
        Value::Object(mut d) => {
            let mut take = |k: &str| match d.remove(k) { Some(Value::Array(a)) => Some(a), _ => None };
            (take("songs")?, take("lists")?)
        }
        _ => return None,
    })
}

fn load_playlist(s: &mut State) {
    let (lib, mut lost) = (lib(), false);
    let (f, spare) = (lib.join("playlist.json"), lib.join("playlist.bak"));
    let (songs, lists) = if f.exists() {
        match read_playlist(&f) {
            Some(d) => {
                let _ = std::fs::copy(&f, &spare);
                d
            }
            None => { // 파일이 깨졌다. 지난번에 켰을 때의 목록으로 되돌린다. 깨진 것도 남겨 둔다
                eprintln!("Damaged playlist file");
                let _ = std::fs::copy(&f, lib.join("playlist.broken"));
                read_playlist(&spare).unwrap_or_else(|| {
                    lost = true;
                    (vec![], vec![])
                })
            }
        }
    } else { // 첫 버전: 곡마다 meta.json
        let mut items: Vec<Value> = folders(&lib).into_iter().filter_map(|(d, id)| {
            let mut v = get(&d.join("meta.json")).filter(Value::is_object)?;
            v["id"] = id.into();
            Some(v)
        }).collect();
        items.sort_by(|a, b| a["added"].as_f64().unwrap_or(0.0).total_cmp(&b["added"].as_f64().unwrap_or(0.0)));
        (items, vec![])
    };
    for v in songs {
        if let (Some(id), Value::Object(mut o)) = (v["id"].as_str().map(String::from), v) {
            // 손으로 고쳤거나 일부가 빠진 곡 정보. 다른 곳에서는 늘 있다고 본다
            let name = o.get("path").and_then(Value::as_str).map_or(String::new(), |p| Path::new(p).file_stem().map_or(String::new(), |n| n.to_string_lossy().into_owned()));
            o.entry("title").or_insert(name.into());
            o.entry("dur").or_insert(0.into());
            if !o.contains_key("peak") {
                o.shift_remove("lufs"); // 다시 읽어 채운다
            }
            if !o.contains_key("bpm") {
                o.shift_remove("key");
            }
            s.entries.insert(id, o);
        }
    }
    for l in lists {
        let ids = l["ids"].as_array().into_iter().flatten().filter_map(|i| i.as_str()).filter(|i| s.entries.contains_key(*i)).map(String::from).collect();
        s.lists.push(List { id: l["id"].as_str().unwrap_or("").into(), name: l["name"].as_str().unwrap_or("Playlist").into(), ids });
    }
    if s.lists.is_empty() {
        let ids = s.entries.keys().cloned().collect();
        s.new_list("Default", ids);
    }
    for (d, id) in folders(&lib) {
        if is_id(&id) && !s.entries.contains_key(&id) && !lost { // 지난번에 목록에서 뺀 곡의 분석 결과 정리
            let _ = std::fs::remove_dir_all(&d);
        } else if d.join("audio.wav").exists() && s.src(&id).is_some() { // 이제 쓰지 않는 임시 재생 파일. 원본이 없어진 곡은 이것으로만 들을 수 있어 남긴다
            let _ = std::fs::remove_file(d.join("audio.wav"));
        }
    }
}
fn folders(top: &Path) -> Vec<(PathBuf, String)> {
    std::fs::read_dir(top).into_iter().flatten().flatten().filter(|e| e.path().is_dir()).map(|e| (e.path(), e.file_name().to_string_lossy().into_owned())).collect()
}

#[derive(PartialEq, Eq, PartialOrd, Ord)]
enum Part {
    Number(usize, String), // 앞의 0을 뺀 자릿수와 숫자
    Text(String),
}
/// 이름 속의 숫자는 숫자로 견주는 차례
fn natural(s: &str) -> Vec<Part> {
    let mut out = vec![];
    let mut rest = s;
    while let Some(c) = rest.chars().next() {
        let digit = c.is_ascii_digit();
        let end = rest.find(|c: char| c.is_ascii_digit() != digit).unwrap_or(rest.len());
        let (a, b) = rest.split_at(end);
        out.push(if digit {
            let a = a.trim_start_matches('0');
            Part::Number(a.len(), a.into())
        } else {
            Part::Text(a.to_lowercase().replace('ß', "ss").replace('ς', "σ"))
        });
        rest = b;
    }
    out
}
fn name_of(p: &Path) -> String {
    p.file_name().map_or(String::new(), |n| n.to_string_lossy().into_owned())
}
fn ends(p: &Path, any: &[&str]) -> bool {
    p.extension().is_some_and(|e| any.contains(&e.to_string_lossy().to_lowercase().as_str()))
}

fn read_m3u(f: &Path) -> Vec<PathBuf> {
    let raw = std::fs::read(f).unwrap_or_default();
    let body = raw.strip_prefix(b"\xEF\xBB\xBF").unwrap_or(&raw);
    let text = match std::str::from_utf8(body) {
        Ok(t) => t.to_string(),
        Err(_) => encoding_rs::EUC_KR.decode_without_bom_handling_and_without_replacement(&raw).map_or_else(|| raw.iter().map(|b| *b as char).collect(), |t| t.into_owned()),
    };
    let dir = f.parent().unwrap_or(Path::new(""));
    text.lines().map(str::trim).filter(|x| !x.is_empty() && !x.starts_with('#') && !x.contains("://")).map(|x| dir.join(x)).filter(|p| p.is_file()).collect()
}

/// 폴더와 그 아래 폴더들에서 음원을 찾는다. 폴더마다 한 묶음, 폴더는 이름순
fn walk(top: &Path, seen: &mut HashSet<String>, out: &mut Vec<(Vec<PathBuf>, bool)>) {
    if !seen.insert(resolve(top).unwrap_or_else(|_| top.to_string_lossy().into_owned())) {
        return; // 서로를 가리키는 바로가기 폴더
    }
    let (mut dirs, mut files) = (vec![], vec![]);
    for p in std::fs::read_dir(top).into_iter().flatten().flatten().map(|e| e.path()) {
        if p.is_dir() { dirs.push(p) } else if ends(&p, &AUDIO) && !name_of(&p).starts_with("._") { files.push(p) }
    }
    if !files.is_empty() {
        out.push((files, true));
    }
    dirs.sort_by_cached_key(|p| natural(&name_of(p)));
    for d in dirs {
        walk(&d, seen, out);
    }
}
/// (파일 목록, 정렬 여부)를 폴더 단위로
fn groups(paths: &[String]) -> Vec<(Vec<PathBuf>, bool)> {
    let (mut out, mut loose, mut seen) = (vec![], vec![], HashSet::new());
    for p in paths.iter().map(PathBuf::from) {
        if p.is_dir() { walk(&p, &mut seen, &mut out) } else if ends(&p, &["m3u", "m3u8"]) { out.push((read_m3u(&p), false)) } else if p.is_file() { loose.push(p) }
    }
    if !loose.is_empty() {
        out.push((loose, true));
    }
    out
}

fn number(s: &J, k: &str) -> Option<u64> {
    let t = s.get(k)?.as_str()?;
    t[..t.find(|c: char| !c.is_ascii_digit()).unwrap_or(t.len())].parse().ok()
}
fn track_key(s: &J) -> (u64, u64) {
    (number(s, "disc").unwrap_or(1), number(s, "track").unwrap_or(0))
}

/// 손상됐거나 소리가 없는 파일이면 None
fn read_entry(p: &PathBuf) -> Option<J> {
    let (st, full) = (std::fs::metadata(p).ok()?, resolve(p).ok()?);
    let sid = sha16(format!("{}|{}|{}", normcase(&full), st.len(), crate::os::changed_at(&st)).as_bytes());
    if let Some(e) = state().entries.get(&sid) {
        return Some(e.clone());
    }
    let Ok(Value::Object(mut v)) = worker::ask("probe", None, json!({"src": p.to_string_lossy()}), |_| ()) else { return None };
    v.insert("id".into(), sid.into());
    v.insert("path".into(), full.into());
    Some(v)
}
fn id_of(s: &J) -> String {
    s["id"].as_str().unwrap_or("").into()
}

fn run_scan(paths: Vec<String>, mut at: Option<usize>, play: Value, lid: Option<String>, mut replace: bool) {
    let update = |v: Value| {
        let mut s = state();
        if let Value::Object(v) = v {
            s.scan.extend(v);
        }
        s.touch();
    };
    let seq = state().scan["seq"].as_u64().unwrap_or(0) + 1;
    let todo = groups(&paths);
    update(json!({"busy": true, "found": todo.iter().map(|g| g.0.len()).sum::<usize>(), "done": 0, "error": null}));
    let (mut first, mut added, mut dup, mut failed) = (Value::Null, 0, 0, 0);
    for (mut files, tidy) in todo {
        if tidy {
            files.sort_by_cached_key(|p| natural(&name_of(p)));
        }
        let all = spread(6, &files, |p| {
            let e = read_entry(p);
            let mut s = state();
            let done = s.scan["done"].as_u64().unwrap_or(0) + 1;
            s.scan.insert("done".into(), done.into());
            s.touch();
            e
        });
        let mut got: Vec<J> = all.into_iter().flatten().collect();
        failed += files.len() - got.len();
        // 한 앨범이면 트랙 번호순, 아니면 파일 이름순
        let album = |s: &J| s.get("album").and_then(Value::as_str).unwrap_or("").to_string();
        if tidy && !got.is_empty() && !album(&got[0]).is_empty() && got.iter().all(|s| album(s) == album(&got[0]) && track_key(s).1 != 0) {
            got.sort_by_key(track_key);
        }
        let mut s = state();
        let l = s.list(lid.as_deref());
        if replace && !got.is_empty() {
            s.lists[l].ids.clear();
            (at, replace) = (None, false);
        }
        let mut have: HashSet<String> = s.lists[l].ids.iter().cloned().collect();
        let mut new = vec![];
        for e in got {
            let id = id_of(&e);
            if first.is_null() {
                first = id.clone().into();
            }
            if have.insert(id.clone()) {
                s.entries.insert(id.clone(), e);
                new.push(id);
            } else {
                dup += 1;
            }
        }
        let order = &mut s.lists[l].ids;
        let from = at.map_or(order.len(), |a| a.min(order.len()));
        at = Some(from + new.len());
        added += new.len();
        let any = !new.is_empty();
        order.splice(from..from, new);
        if any {
            s.save(true);
        }
    }
    let list = {
        let mut s = state();
        let l = s.list(lid.as_deref());
        s.lists[l].id.clone()
    };
    update(json!({"busy": false, "seq": seq, "first": first, "play": play, "list": list, "added": added, "dup": dup, "failed": failed}));
    warm_up();
}

// ---------- 재생 ----------
fn sound_of(sid: &str) -> Result<String, String> {
    let s = state();
    let old = lib().join(sid).join("audio.wav");
    s.src(sid).or(old.is_file().then_some(old)).map(|p| p.to_string_lossy().into_owned()).ok_or_else(|| format!("Original file not found: {}", s.entries.get(sid).and_then(|e| e.get("path")?.as_str()).unwrap_or("")))
}

/// 곡 사이 음량 맞추기: 목표 음량까지 올리거나 내리되, 최고점이 0dB를 넘지 않는 만큼만 올린다
/// 아직 재는 중이면 Err: 끝내 기다리지 못할 때 쓸 값. 큰 곡이라고 보고 작게 잡는다
fn gain_of(sid: &str) -> Result<f64, f64> {
    static LAST: Mutex<Option<(String, f64)>> = Mutex::new(None);
    let mut last = lock(&LAST);
    let s = match STATE.get().unwrap().try_lock() { // 목록을 디스크에 적는 동안 소리가 기다리지 않게 한다
        Ok(s) => s,
        Err(_) => match &*last {
            Some((id, v)) if id == sid => return Ok(*v),
            _ => state(),
        },
    };
    if let Some(norm) = target(&s.settings) {
        if s.entries.get(sid).is_some_and(|e| !e.contains_key("lufs")) && s.jobs.get(sid).is_some_and(|j| !j.contains_key("error")) {
            return Err(10f64.powf((norm - LOUD).min(0.0) / 20.0));
        }
    }
    let go = || {
        let (e, norm) = (s.entries.get(sid)?, target(&s.settings)?);
        let (lufs, peak) = (e.get("lufs")?.as_f64().filter(|v| *v > -70.0)?, e.get("peak")?.as_f64()?);
        let up = if e.get("channels").and_then(Value::as_f64) == Some(1.0) { 3.0 } else { 0.0 }; // 모노 곡은 양쪽에서 함께 나와, 한 채널로 잰 값보다 3dB 크게 들린다
        Some(10f64.powf((norm - lufs - up).min((-peak - up).max(0.0)) / 20.0))
    };
    let v = go().unwrap_or(1.0);
    *last = Some((sid.into(), v));
    Ok(v)
}
const LOUD: f64 = -6.0; // 큰 곡의 음량(LUFS)
/// 음량 맞추기의 목표. 꺼져 있으면 None
fn target(set: &J) -> Option<f64> {
    let v = set.get("norm")?;
    v.as_f64().or_else(|| v.as_str()?.parse().ok())
}
/// 음량을 맞춰야 하는데 아직 재지 않은 곡이면, 소리를 내기 전에 분석부터 시작해 둔다
fn measure(sid: &str, background: bool) {
    let need = {
        let s = state();
        target(&s.settings).is_some() && s.entries.get(sid).is_some_and(|e| !e.contains_key("lufs"))
    };
    if need {
        prepare(sid, true, background);
    }
}

/// 설정의 DSP 값을 엔진에. 손으로 고친 설정 파일의 이상한 값은 끈 것으로 본다
fn shape(set: &J) {
    let num = |v: Option<&Value>| v.and_then(Value::as_f64).map_or(0.0, |v| v.clamp(-12.0, 12.0));
    let l = set.get("eqGains").and_then(Value::as_array);
    let gains: Vec<f64> = (0..7).map(|i| num(l.and_then(|l| l.get(i)))).collect();
    let pick = |k: &str, a: &str, b: &str| set.get(k).and_then(Value::as_str).map_or(0, |v| if v == a { 1 } else if v == b { 2 } else { 0 });
    let width = set.get("width").and_then(Value::as_f64).map_or(1.0, |v| v.clamp(0.0, 150.0) / 100.0);
    let hard = set.get("clipHard").and_then(Value::as_f64).map_or(0.0, |v| v.clamp(0.0, 100.0) / 100.0);
    player().set_dsp(set.get("eq") == Some(&Value::Bool(true)), num(set.get("eqPre")), &gains, pick("peak", "limiter", "clipper"), pick("crossfeed", "light", "strong"), width, set.get("truePeak") != Some(&Value::Bool(false)), hard);
}
fn device(set: &J) -> &str {
    set.get("device").and_then(Value::as_str).unwrap_or("")
}

fn control(b: &Value) -> Value {
    let (p, n) = (player(), |k: &str| b[k].as_f64().unwrap_or(0.0));
    match b["op"].as_str().unwrap_or("") {
        "open" => {
            measure(b["id"].as_str().unwrap_or(""), false);
            if let Err(e) = p.play(b["id"].as_str().unwrap_or(""), n("pos"), b["play"] == true) {
                let mut v = p.view();
                v["failed"] = e.into();
                return v;
            }
        }
        "seek" => p.seek(n("pos")),
        "volume" => p.set_volume(n("value")),
        "follow" => {
            measure(b["id"].as_str().unwrap_or(""), true);
            p.follow(b["id"].as_str())
        }
        "resume" => p.resume(),
        "pause" => p.pause(),
        _ => {}
    }
    p.view()
}

// ---------- 분석 ----------
/// 분석 결과를 만들 때 쓴 박자 보정. 옛 분석 방식의 결과면 None
fn made_with(d: &Path) -> Option<Fix> {
    let h = store::head(d, 80)?;
    let rest = h.strip_prefix("{\"version\":")?;
    let end = rest.find(|c: char| !c.is_ascii_digit()).unwrap_or(rest.len());
    if rest[..end].parse::<u32>().ok()? < DATA_VERSION {
        return None;
    }
    let fix = || {
        let (a, b) = rest[end..].strip_prefix(",\"fix\":[")?.split_once(']')?.0.split_once(',')?;
        Some((a.parse().ok()?, b.parse().ok()?))
    };
    Some(fix().unwrap_or((0.0, 0)))
}
fn read_data(sid: &str) -> Option<Value> {
    serde_json::from_slice(&store::read(&lib().join(sid), "data")?).ok()
}
fn numbers(v: &Value) -> Option<Vec<f64>> {
    v.as_array()?.iter().map(Value::as_f64).collect()
}

/// 박자를 한 단계 고쳐 저장하고 새 박 시각을 돌려준다. 나머지 결과는 다음 prepare 때 다시 만든다
fn correct(sid: &str, op: &str) -> Value {
    const NOT_YET: &str = "This track has not been analyzed yet.";
    let bad = |e: &str| json!({"error": e});
    let mut s = state();
    if !s.entries.contains_key(sid) || made_with(&lib().join(sid)).is_none() {
        return bad(NOT_YET);
    }
    if s.src(sid).is_none() {
        return bad("Original file not found.");
    }
    worker::stop(|what, song| what == "turns" && song == Some(sid)); // 고치는 사이에 바탕이 되는 박이 바뀌지 않게 한다
    let Some(data) = read_data(sid) else { return bad(NOT_YET) };
    let auto = if data["auto"].is_object() { &data["auto"] } else { &data }; // 보정 기능이 없던 때의 결과는 그 자체가 자동값
    let (Some(base), Some(bpm)) = (numbers(&auto["beats"]), auto["bpm"].as_f64()) else { return bad(NOT_YET) };
    let (mut first, mut power) = s.fix(sid);
    let mut shift = |beats: f64| first = (first + beats * 2f64.powi(-power)).rem_euclid(16.0); // 가장 느린 배율의 한 마디가 16박
    match op {
        "later" => shift(1.0),
        "earlier" => shift(-1.0),
        "later16" => shift(0.25), // 1/16마디
        "earlier16" => shift(-0.25),
        "double" => power += 1,
        "half" => power -= 1,
        "reset" => (first, power) = (0.0, 0),
        _ => return bad("bad request"),
    }
    if power.abs() > 2 {
        return bad("Tempo can't be changed any further.");
    }
    if power == 0 && first % 4.0 == 0.0 {
        first = 0.0;
    }
    let new = beats::refit(&base, data["dur"].as_f64().unwrap_or(0.0), (first, power));
    if new.len() < 9 {
        return bad("This track is too short for that tempo.");
    }
    if (first, power) == (0.0, 0) { s.fixes.shift_remove(sid); } else { s.fixes.insert(sid.into(), (first, power)); }
    later(|w| w.fixes = true);
    if mark(&mut s, sid, &data) {
        s.save(false);
    }
    json!({"fix": [first, power], "beats": new.iter().map(|b| round_to(*b, 4)).collect::<Vec<_>>(), "bpm": round_to(bpm * 2f64.powi(power), 2)})
}

/// 분석 결과에서 곡 전체의 키(0~11 장조, 12~23 단조)와 BPM을 뽑아 곡 정보에 적는다. 재생목록이 보여 준다. 바뀌었으면 true
fn mark(s: &mut State, sid: &str, data: &Value) -> bool {
    let go = || -> Option<(i64, f64)> {
        let (b, runs) = (numbers(&data["beats"])?, data["keys"].as_array()?);
        if b.len() < 2 {
            return None;
        }
        let at = |v: f64| {
            let i = (v as i64).clamp(0, b.len() as i64 - 2) as usize;
            b[i] + (b[i + 1] - b[i]) * (v - i as f64)
        };
        let mut total = [[0.0; 2]; 12];
        for (k, r) in runs.iter().enumerate() {
            let after = match runs.get(k + 1) { Some(n) => n[0].as_f64()?, None => b.len() as f64 - 1.0 };
            let minor = r[2].as_bool().unwrap_or(r[2].as_f64().unwrap_or(0.0) != 0.0);
            total.get_mut(r[1].as_u64()? as usize)?[minor as usize] += at(after) - at(r[0].as_f64()?);
        }
        let mut top = 0;
        for k in 1..12 {
            if total[k][0] + total[k][1] > total[top][0] + total[top][1] {
                top = k;
            }
        }
        let auto = if data["auto"].is_object() { &data["auto"] } else { data };
        Some((top as i64 + if total[top][1] > total[top][0] { 12 } else { 0 }, round_to(auto["bpm"].as_f64()? * 2f64.powi(s.fix(sid).1), 2)))
    };
    let Some((key, bpm)) = go() else { return false };
    let Some(e) = s.entries.get_mut(sid) else { return false };
    let is = |k: &str, v: f64| e.get(k).and_then(Value::as_f64) == Some(v);
    if is("key", key as f64) && is("bpm", bpm) {
        return false;
    }
    e.insert("key".into(), key.into());
    e.insert("bpm".into(), bpm.into());
    s.marks += 1;
    true
}
fn mark_now(sid: &str) -> bool {
    read_data(sid).is_some_and(|d| mark(&mut state(), sid, &d))
}

/// sid를 듣기 시작했다. 지나친 곡의 일은 그만둔다. 거의 끝난 분석은 마저 해서 남긴다
fn drop_others(s: &mut State, sid: &str) {
    for (i, j) in &mut s.jobs {
        if i != sid && !j.contains_key("error") && j["pct"].as_i64().unwrap_or(0) < 55 {
            j.insert("stop".into(), true.into());
            j.insert("again".into(), false.into());
        }
    }
    worker::stop(|what, song| song.is_some_and(|g| g != sid && (matches!(what, "kicks" | "levels" | "turns") || what == "analyze" && s.jobs.get(g).is_some_and(|j| j.get("stop") == Some(&Value::Bool(true))))));
}

fn prepare(sid: &str, start: bool, background: bool) -> Value {
    let mut guard = state();
    let s = &mut *guard;
    if !s.entries.contains_key(sid) {
        return json!({"error": "This track is not in the list."});
    }
    if start && !background && s.latest.as_deref() != Some(sid) {
        s.latest = Some(sid.into());
        drop_others(s, sid);
    }
    if let Some(job) = s.jobs.get_mut(sid) {
        if !(start && job.contains_key("error")) {
            if start && !background {
                job.insert("bg".into(), false.into());
            }
            if start && job.get("stop") == Some(&Value::Bool(true)) { // 그만두는 중인데 다시 필요해졌다
                job.insert("again".into(), true.into());
            }
            return Value::Object(job.clone());
        }
    }
    if s.is_current(sid) {
        if !s.entries[sid].contains_key("lufs") { // 음량을 따로 적어 두지 않던 버전에서 분석한 곡
            let m = read_data(sid).map(|d| d["lufs"].clone()).unwrap_or(Value::Null);
            let e = &mut s.entries[sid];
            e.insert("lufs".into(), m["i"].clone());
            e.insert("peak".into(), m["peak"].clone());
        }
        if start {
            heard(&lib().join(sid));
            look_again(s, sid);
        }
        let e = &s.entries[sid];
        return json!({"ready": true, "dur": e["dur"], "lufs": e["lufs"], "peak": e["peak"]});
    }
    if !start {
        return json!({"cancelled": true});
    }
    let job = json!({"pct": 0, "msg": "Waiting", "bg": background});
    s.jobs.insert(sid.into(), job.as_object().unwrap().clone());
    s.touch();
    let id = sid.to_string();
    ANALYZE.submit(move || run_job(&id));
    job
}

/// 전에 분석한 곡이면 뒤에서 변속과 마디 첫 박만 다시 본다. 바뀐 결과는 다음에 틀 때 보인다.
/// 손으로 고친 박자는, 변속을 따라간 결과를 고친 것일 때만 그 보정을 그대로 얹어 다시 본다
fn look_again(s: &mut State, sid: &str) {
    let d = lib().join(sid);
    let Some(h) = store::head(&d, 80) else { return };
    let turns: u32 = h.split_once("\"turns\":").map_or(0, |(_, r)| r[..r.find(|c: char| !c.is_ascii_digit()).unwrap_or(r.len())].parse().unwrap_or(0));
    let Some(src) = s.src(sid) else { return };
    if turns >= TURNS || s.fixes.contains_key(sid) && turns == 0 || !s.turning.insert(sid.into()) {
        return;
    }
    let (sid, title) = (sid.to_string(), s.entries[sid]["title"].clone());
    TURN.submit(move || {
        if state().latest.as_ref() == Some(&sid) || player().is_next(&sid) { // 기다리는 사이 지나친 곡은 다음에 본다
            match worker::ask("turns", Some(&sid), json!({"bg": true, "src": src.to_string_lossy(), "to": d.to_string_lossy(), "title": title}), |_| ()) {
                Ok(Value::Bool(true)) => {
                    if mark_now(&sid) {
                        state().save(false);
                    }
                }
                Err(Failed::Error(e)) => eprintln!("turns: {e}"),
                _ => {}
            }
        }
        state().turning.remove(&sid);
    });
}

/// 작업이 want("playable" 또는 "ready")에 이르거나 끝날 때까지 최대 10초 기다린다
fn wait_for(sid: &str, want: &str) -> Value {
    let (until, mut s) = (Instant::now() + Duration::from_secs(10), state());
    while s.jobs.get(sid).is_some_and(|j| !j.contains_key("error") && !(want == "playable" && j.get("playable") == Some(&Value::Bool(true)))) {
        let left = until.saturating_duration_since(Instant::now()).as_secs_f64();
        if left == 0.0 {
            break;
        }
        s = wait(&NEWS, s, left);
    }
    drop(s);
    prepare(sid, false, false)
}

fn run_job(sid: &str) {
    let on = |j: &J, k: &str| j.get(k) == Some(&Value::Bool(true));
    let d = lib().join(sid);
    let (src, title, fix, bg, current, keep) = {
        let mut guard = state();
        let s = &mut *guard;
        let Some(job) = s.jobs.get(sid) else { return };
        if !on(job, "again") && (on(job, "stop") || !on(job, "bg") && s.latest.as_deref() != Some(sid)) { // 기다리는 사이 다른 곡을 골랐다
            s.jobs.shift_remove(sid);
            return s.touch();
        }
        let bg = on(job, "bg");
        s.job(sid, json!({"stop": false, "again": false}));
        let Some(src) = s.src(sid) else {
            let e = format!("Original file not found: {}", s.entries[sid].get("path").and_then(Value::as_str).unwrap_or("."));
            s.job(sid, json!({"error": e}));
            return s.touch();
        };
        let keep = made_with(&d).is_some(); // 박자 보정만 바뀌었으면 스펙트로그램은 그대로 쓴다
        let e = &s.entries[sid];
        let title = e["title"].clone();
        if keep && store::has(&d, "spec") && e.contains_key("lufs") {
            let v = json!({"dur": e["dur"], "lufs": e["lufs"], "peak": e["peak"], "playable": true});
            s.job(sid, v);
            s.touch();
        }
        (src, title, s.fix(sid), bg, s.is_current(sid), keep)
    };
    let news = |m: &Value| { // 진행률, 또는 이제 스펙트로그램을 보여 줄 수 있다는 소식
        let mut guard = state();
        let s = &mut *guard;
        if let Some(Value::Object(info)) = m.get("loud") {
            s.entries[sid].extend(info.clone());
            drop(guard);
            return player().measured();
        }
        if let Some(Value::Object(info)) = m.get("playable") {
            let e = &mut s.entries[sid];
            let longer = (e["dur"].as_f64().unwrap_or(0.0) - info["dur"].as_f64().unwrap_or(0.0)).abs() > 0.5;
            e.extend(info.clone());
            s.save(longer);
            let mut info = info.clone();
            info.insert("playable".into(), true.into());
            s.job(sid, Value::Object(info));
        } else {
            s.job(sid, json!({"pct": m["pct"], "msg": m["msg"]}));
            if s.jobs.get(sid).is_some_and(|j| on(j, "stop")) { // 일을 막 맡기던 참이라 신호가 닿지 않았을 수 있다
                worker::stop(|what, song| what == "analyze" && song == Some(sid));
            }
        }
        s.touch();
    };
    let r = if current { Ok(Value::Null) } else { worker::ask("analyze", Some(sid), json!({"bg": bg, "src": src.to_string_lossy(), "to": d.to_string_lossy(), "title": title, "fix": [fix.0, fix.1], "keep": keep}), news) };
    match r {
        Ok(_) => {
            let new = mark_now(sid);
            { // 저장이 끝나길 기다리지 않고 화면을 먼저 채운다
                let mut s = state();
                s.jobs.shift_remove(sid);
                s.touch();
            }
            if new {
                state().save(false);
            }
            tidy();
        }
        Err(Failed::Stopped) => {
            let mut s = state();
            if s.jobs.get(sid).is_some_and(|j| on(j, "again")) {
                s.job(sid, json!({"pct": 0, "msg": "Waiting", "playable": false}));
                let id = sid.to_string();
                ANALYZE.submit(move || run_job(&id));
            } else {
                s.jobs.shift_remove(sid);
            }
        }
        Err(Failed::Error(e)) => {
            eprintln!("analyze: {e}");
            state().job(sid, json!({"error": e}));
        }
    }
    touch();
}

/// 0.02초마다의 true peak과 평균 제곱. 처음 물을 때 원본에서 재어 둔다
fn levels(sid: &str) -> Option<Vec<u8>> {
    let d = lib().join(sid);
    let _one = lock(&ONE_LEVELS);
    let src = state().src(sid).unwrap_or(d.join("audio.wav"));
    if !store::has(&d, "levels") && src.is_file() && player().is_on(sid) { // 기다리는 사이 다른 곡으로 넘어갔으면 재지 않는다
        let _ = std::fs::create_dir_all(&d); // 처음 듣는 곡은 분석이 폴더를 만들기 전에 물어 온다
        if let Err(Failed::Error(e)) = worker::ask("levels", Some(sid), json!({"src": src.to_string_lossy(), "to": d.to_string_lossy()}), |_| ()) {
            eprintln!("levels: {e}");
        }
    }
    store::read(&d, "levels")
}

/// 곡 커버. 처음 물을 때 만들어 둔다. 빈 파일은 곡 안에 그림이 없다는 뜻이라, 그때는 같은 폴더에 그림이 생겼는지만 본다
fn cover_file(sid: &str) -> Option<PathBuf> {
    let (d, src) = (lib().join(sid), state().src(sid));
    let _one = lock(&ONE_COVER);
    share_cover(&d);
    let picture = cover_of(&d);
    if let (Some(src), false) = (&src, picture.as_ref().is_some_and(|p| p.is_file())) {
        let art = ["cover", "folder", "front"].iter().flat_map(|n| ["jpg", "jpeg", "png"].map(|e| src.with_file_name(format!("{n}.{e}")))).find(|p| p.is_file());
        if art.is_some() || picture.is_some() || !d.join("cover.id").exists() {
            let make = || -> Result<(), String> {
                std::fs::create_dir_all(&d).map_err(|e| said(&e))?;
                let data = av::cover(&src.to_string_lossy(), art.as_deref(), COVER)?;
                let tmp = d.join("cover.cover");
                std::fs::write(&tmp, data).and_then(|_| std::fs::rename(&tmp, d.join("cover.jpg"))).map_err(|e| said(&e))
            };
            if let Err(e) = make() {
                eprintln!("cover: {e}");
            }
            share_cover(&d);
        }
    }
    cover_of(&d)
}
/// cover.id가 가리키는 그림. 그림이 없는 곡이거나 아직 모르면 None
fn cover_of(d: &Path) -> Option<PathBuf> {
    let name = std::fs::read_to_string(d.join("cover.id")).ok()?;
    is_id(&name).then(|| lib().join("covers").join(name + ".jpg"))
}
/// 곡 폴더의 cover.jpg를 covers로 옮긴다. 같은 그림이 이미 있으면 이름만 적는다. ONE_COVER를 잡고 부른다
fn share_cover(d: &Path) {
    let f = d.join("cover.jpg");
    let Ok(data) = std::fs::read(&f) else { return }; // 없거나 다른 곳에서 읽는 중. 다음에 다시 한다
    let go = || -> std::io::Result<()> {
        let mut name = String::new();
        if !data.is_empty() {
            name = sha16(&data);
            let to = lib().join("covers").join(format!("{name}.jpg"));
            if !to.exists() {
                std::fs::create_dir_all(to.parent().unwrap())?;
                let tmp = to.with_extension("tmp");
                std::fs::write(&tmp, &data)?;
                std::fs::rename(&tmp, &to)?;
            }
        }
        let tmp = d.join("cover.new");
        std::fs::write(&tmp, name)?;
        std::fs::rename(&tmp, d.join("cover.id"))?;
        std::fs::remove_file(&f)
    };
    if let Err(e) = go() {
        eprintln!("cover: {e}");
    }
}

/// 킥이 울리는 시각과 세기 (kicks.rs). 처음 물을 때 원본에서 찾아 둔다. 찾는 방식이 바뀌면 이름의 번호를 올린다.
/// ahead: 다음 곡 것을 미리 찾는다. 차례를 기다리는 사이 다른 곡으로 넘어갔으면 찾지 않는다
fn kicks_file(sid: &str, ahead: bool) -> PathBuf {
    let (d, now) = (lib().join(sid), {
        let mut s = state();
        if !ahead {
            s.kicks_for = Some(sid.into());
        }
        s.kicks_for.clone()
    });
    let f = d.join(format!("kicks{KICKS}.bin"));
    let _one = lock(&ONE_KICKS);
    let (src, same) = {
        let s = state();
        (s.src(sid).unwrap_or(d.join("audio.wav")), s.kicks_for == now)
    };
    if !f.exists() && src.is_file() && same {
        let _ = std::fs::create_dir_all(&d);
        let tmp = f.with_extension("tmp");
        match worker::ask("kicks", Some(sid), json!({"bg": !player().is_on(sid), "src": src.to_string_lossy(), "to": tmp.to_string_lossy()}), |_| ()) {
            Ok(_) => {
                let _ = std::fs::rename(&tmp, &f);
            }
            Err(Failed::Error(e)) => eprintln!("kicks: {e}"),
            Err(Failed::Stopped) => {}
        }
    }
    f
}

// ---------- 분석 결과의 용량 ----------
/// 지금 들은 곡으로 적는다. 용량을 넘으면 오래 안 들은 곡의 분석 결과부터 지운다
fn heard(d: &Path) {
    let now = SystemTime::now();
    for name in ["data.z", store::old("data")] {
        if std::fs::File::options().write(true).open(d.join(name)).and_then(|f| f.set_times(std::fs::FileTimes::new().set_accessed(now).set_modified(now))).is_ok() {
            return;
        }
    }
}

/// 1.6까지 압축하지 않고 둔 분석 결과를 조금씩 압축한다. 다 한 뒤에야 용량을 잰다
fn compress() {
    crate::util::set_priority(true);
    for (d, id) in folders(&lib()) {
        if !is_id(&id) {
            continue;
        }
        for name in store::NAMES {
            if d.join(store::old(name)).exists() {
                store::convert(&d, name, |swap| {
                    let _s = state();
                    swap()
                });
                std::thread::sleep(Duration::from_millis(20));
            }
        }
        if d.join("cover.jpg").exists() {
            let _one = lock(&ONE_COVER);
            share_cover(&d);
        }
    }
    state().packed = true;
    tidy();
}

/// 분석 결과가 정한 용량을 넘으면 오래 안 들은 곡의 것부터 지운다. 다시 만들 수 없는, 원본이 없는 곡의 것은 남긴다
fn tidy() {
    let limit = {
        let s = state();
        if !s.packed {
            return;
        }
        s.settings.get("cacheLimit").and_then(Value::as_f64).filter(|v| *v >= 0.0).unwrap_or(LIMIT) * 1048576.0 // 0은 제한 없음
    };
    let _one = lock(&ONE_TIDY);
    let (mut songs, mut covers, mut uses) = (vec![], HashMap::new(), HashMap::<PathBuf, usize>::new());
    let mut total = 0.0;
    {
        let _cover = lock(&ONE_COVER); // 커버를 막 옮기는 중이면 그 그림이 남는 것으로 보일 수 있다
        for (d, id) in folders(&lib()) {
            let files = std::fs::read_dir(&d).into_iter().flatten().flatten().filter_map(|e| Some((e.path(), e.metadata().ok()?)));
            if is_id(&id) {
                let (mut at, mut size) = (SystemTime::UNIX_EPOCH, 0.0);
                for (p, m) in files {
                    size += m.len() as f64;
                    if name_of(&p) == "data.z" || name_of(&p) == store::old("data") {
                        at = at.max(m.modified().unwrap_or(at));
                    }
                }
                let c = cover_of(&d);
                if let Some(c) = &c {
                    *uses.entry(c.clone()).or_default() += 1;
                }
                total += size;
                songs.push((at, id, size, c));
            } else if id == "covers" {
                covers = files.map(|(p, m)| (p, m.len() as f64)).collect();
            }
        }
        covers.retain(|c, _| {
            let used = uses.contains_key(c);
            if !used {
                let _ = std::fs::remove_file(c);
            }
            used
        });
        total += covers.values().sum::<f64>();
    }
    songs.sort_by_key(|s| s.0);
    for (_, id, size, c) in songs {
        if limit == 0.0 || total <= limit {
            break;
        }
        let _cover = lock(&ONE_COVER); // 커버를 만드는 동안 목록까지 붙잡지 않게 이 순서로
        let s = state();
        if s.src(&id).is_none() || s.jobs.contains_key(&id) || s.latest.as_ref() == Some(&id) || player().holding(&id) {
            continue;
        }
        let _ = std::fs::remove_dir_all(lib().join(&id));
        total -= size;
        if let Some(c) = c {
            let n = uses.entry(c.clone()).or_default();
            *n = n.saturating_sub(1);
            if *n == 0 {
                if let Some(size) = covers.remove(&c) {
                    let _ = std::fs::remove_file(&c);
                    total -= size;
                }
            }
        }
    }
}

// ---------- 요청 ----------
fn reply(v: Value) -> Reply {
    code(200, v)
}
fn code(code: u16, v: Value) -> Reply {
    Reply { code, json: true, body: v.to_string().into_bytes() }
}
fn bytes(b: Option<Vec<u8>>) -> Reply {
    match b {
        Some(body) => Reply { code: 200, json: false, body },
        None => code(404, json!({"error": "not found"})),
    }
}

fn answer(q: Request) -> Reply {
    if q.post {
        let Ok(b) = serde_json::from_slice::<Value>(if q.body.is_empty() { b"{}" } else { &q.body }) else { return code(400, json!({"error": "bad json"})) };
        return post(&q.path, b);
    }
    match q.path.as_str() {
        "/api/state" => { // 목록은 바뀌었을 때만 보낸다
            let mut s = state();
            if let Some(tick) = q.get("tick") {
                let until = Instant::now() + Duration::from_secs(25);
                while s.tick.to_string() == tick && Instant::now() < until {
                    s = wait(&NEWS, s, until.saturating_duration_since(Instant::now()).as_secs_f64());
                }
            }
            let mut out = json!({"rev": s.rev, "tick": s.tick, "marks": s.marks, "jobs": s.jobs, "scan": s.scan, "rack": rack::view()});
            if q.get("rev").unwrap_or("0") != s.rev.to_string() {
                let mut text = out.to_string();
                text.pop();
                text = format!("{text},{}}}", s.text());
                drop(s);
                return Reply { code: 200, json: true, body: text.into_bytes() };
            } else if q.get("marks").is_some_and(|m| m != s.marks.to_string()) {
                out["tags"] = Value::Object(s.entries.iter().filter(|e| e.1.contains_key("key")).map(|(i, e)| (i.clone(), json!([e["key"], e["bpm"]]))).collect());
            }
            drop(s); // 보내는 동안에는 잠그지 않는다
            reply(out)
        }
        "/api/player" => reply(player().wait(q.get("seq").and_then(|v| v.parse().ok()).unwrap_or(-1), 1.0)), // 재생 상태. 바뀌거나, 재생 중이면 1초가 지나면 답한다
        "/api/wave" => { // 미터가 쓸 소리. 앞 8바이트는 샘플레이트와 첫 표본의 번호
            let n = |k: &str| q.get(k).and_then(|v| v.parse::<i64>().ok()).unwrap_or(-1);
            let (rate, at, data) = player().wave(n("key").max(0) as u64, n("from"));
            bytes(Some([&rate.to_le_bytes()[..], &at.to_le_bytes(), &data].concat()))
        }
        "/api/dropouts" => { // 켠 뒤로 끊긴 횟수와 길이(ms)
            let c = player().cuts();
            reply(Value::Object((0..3).map(|i| (CUTS[i].to_string(), json!([c[2 * i], c[2 * i + 1]]))).collect()))
        }
        "/api/cut" => reply(json!(player().took())), // DSP 화면을 보고 있을 때만 묻는다
        "/api/devices" => reply(worker::devices()),
        "/api/plugins" => reply(rack::plugins()),
        "/api/settings" => reply(Value::Object(state().settings.clone())),
        path => {
            let Some((sid, what)) = path.strip_prefix("/library/").and_then(|p| p.split_once('/')).filter(|p| is_id(p.0)) else { return bytes(None) };
            match what {
                "data.json" => bytes(store::read(&lib().join(sid), "data")),
                "spec.bin" => bytes(store::read(&lib().join(sid), "spec")),
                "levels.bin" => bytes(levels(sid)),
                "kicks.bin" => bytes(std::fs::read(kicks_file(sid, q.query == "ahead")).ok()),
                "cover.jpg" => match cover_file(sid).and_then(|f| std::fs::read(f).ok()) {
                    Some(b) => bytes(Some(b)),
                    None => Reply { code: 204, json: false, body: vec![] }, // 커버가 없는 곡
                },
                _ => bytes(None),
            }
        }
    }
}

fn post(path: &str, b: Value) -> Reply {
    let text = |k: &str| b[k].as_str().unwrap_or("");
    let texts = |k: &str| -> Vec<String> { b[k].as_array().into_iter().flatten().filter_map(|v| v.as_str().map(String::from)).collect() };
    match path {
        "/api/prepare" => {
            return reply(if text("wait").is_empty() { prepare(text("id"), b["start"] == true, b["bg"] == true) } else { wait_for(text("id"), text("wait")) });
        }
        "/api/player" => return reply(control(&b)),
        "/api/beats" => return reply(correct(text("id"), text("op"))),
        "/api/settings" => {
            let Value::Object(set) = b else { return code(400, json!({"error": "bad json"})) };
            state().settings = set.clone();
            let mut out = vec![];
            let _ = serde::Serialize::serialize(&set, &mut serde_json::Serializer::with_formatter(&mut out, serde_json::ser::PrettyFormatter::with_indent(b" ")));
            write(&home().join("settings.json"), &String::from_utf8_lossy(&out));
            shape(&set);
            rack::sync(&set);
            player().set_device(device(&set));
            std::thread::spawn(tidy);
        }
        "/api/rack" => {
            if text("op") == "scan" {
                std::thread::spawn(rack::search);
            } else {
                rack::order(text("op"), b["key"].as_f64().unwrap_or(0.0) as i64);
            }
        }
        "/api/add" => {
            let (paths, mut lid) = (texts("paths"), b["list"].as_str().map(String::from));
            if paths.is_empty() {
                return reply(json!({"ok": true, "count": 0, "list": lid}));
            }
            let mut s = state();
            if text("kind") == "playlist" { // 불러온 재생목록은 파일 이름으로 새 목록을 만든다
                lid = Some(s.new_list(&Path::new(&paths[0]).file_stem().map_or(String::new(), |n| n.to_string_lossy().into_owned()), vec![]));
                s.save(true);
            }
            s.scan.insert("busy".into(), true.into());
            drop(s);
            let out = json!({"ok": true, "count": paths.len(), "list": lid});
            let (at, play, replace) = (b["at"].as_f64().map(|v| v as usize), if b["play"].is_null() { false.into() } else { b["play"].clone() }, text("kind") == "replace");
            SCAN.submit(move || run_scan(paths, at, play, lid, replace));
            return reply(out);
        }
        "/api/order" => { // 순서 변경, 제거, 정렬, 실행 취소는 모두 "새 목록"을 보내는 것
            let mut s = state();
            if b["rev"].as_f64() != Some(s.rev as f64) {
                return code(409, json!({"error": "stale"}));
            }
            let mut seen = HashSet::new();
            let ids = texts("ids").into_iter().filter(|i| s.entries.contains_key(i) && seen.insert(i.clone())).collect();
            let l = s.list(b["list"].as_str());
            s.lists[l].ids = ids;
            s.save(true);
            return reply(json!({"rev": s.rev}));
        }
        "/api/lists" => {
            let mut s = state();
            let (l, op) = (s.list(b["list"].as_str()), text("op"));
            let mut id = s.lists[l].id.clone();
            if op != "new" && id != text("list") { // 이미 지운 목록. 다른 목록을 대신 지우거나 고치지 않는다
                return reply(json!({"list": id}));
            }
            let name: String = text("name").trim().chars().take(60).collect();
            if op == "new" {
                let ids = texts("ids").into_iter().filter(|i| s.entries.contains_key(i)).collect();
                id = s.new_list(&name, ids);
            } else if op == "rename" && !name.is_empty() {
                s.lists[l].name = name;
            } else if op == "delete" && s.lists.len() > 1 {
                s.lists.remove(l);
                id = s.lists[0].id.clone();
            }
            s.save(true);
            return reply(json!({"list": id}));
        }
        "/api/dead" => {
            let paths: Vec<(String, PathBuf)> = {
                let mut s = state();
                let l = s.list(b["list"].as_str());
                s.lists[l].ids.iter().filter_map(|i| Some((i.clone(), s.entries.get(i)?.get("path")?.as_str().filter(|p| !p.is_empty())?.into()))).collect()
            };
            return reply(json!({"ids": paths.into_iter().filter(|p| !p.1.is_file()).map(|p| p.0).collect::<Vec<_>>()}));
        }
        _ => return code(404, json!({"error": "not found"})),
    }
    reply(json!({"ok": true}))
}

/// 분석할 곡이 있으면 분석 프로세스를 미리 띄워 첫 분석이 늦지 않게 한다
fn warm_up() {
    let ids: Vec<String> = state().entries.iter().filter(|e| e.1.get("path").is_some_and(|p| p.as_str().is_some_and(|p| !p.is_empty()))).map(|e| e.0.clone()).collect();
    if ids.iter().any(|i| !state().is_current(i)) {
        let _ = worker::ask("ready", None, json!({}), |_| ());
    }
}

pub fn serve(place: PathBuf) -> Result<(), String> {
    let port = std::env::var("TONEKO_PORT").ok().and_then(|p| p.parse().ok()).unwrap_or(8765); // 화면이 빈 번호를 골라 준다
    let go = crate::http::serve(port, answer).map_err(|e| said(&e))?;
    let _ = HOME.set(place);
    let mut s = State {
        entries: IndexMap::new(), lists: vec![], settings: J::new(), fixes: IndexMap::new(), rev: 1, marks: 1, tick: 0, jobs: IndexMap::new(),
        scan: json!({"seq": 0, "busy": false, "found": 0, "done": 0}).as_object().unwrap().clone(), latest: None, kicks_for: None, turning: HashSet::new(), packed: false,
    };
    if let Some(Value::Object(v)) = get(&home().join("settings.json")) {
        s.settings = v;
    }
    if let Some(Value::Object(v)) = get(&lib().join("beats.json")) {
        s.fixes = v.into_iter().filter_map(|(k, v)| Some((k, (v[0].as_f64()?, v[1].as_f64()? as i32)))).filter(|f| f.1 .1.abs() <= 2).collect();
    }
    load_playlist(&mut s); // 포트를 잡은 뒤에만 library를 건드린다
    let set = s.settings.clone();
    let _ = STATE.set(Mutex::new(s));
    let _ = PLAYER.set(Engine::new(sound_of, gain_of, on_cut));
    shape(&set);
    player().set_device(device(&set));
    std::thread::spawn(writer);
    go();
    std::thread::spawn(move || {
        rack::begin(lib().join("vst"), &set, touch);
        std::thread::sleep(Duration::from_secs(1));
        let old: Vec<String> = state().entries.iter().filter(|e| !e.1.contains_key("key")).map(|e| e.0.clone()).collect();
        let mut new = false;
        for i in old { // 키와 BPM을 적어 두지 않던 버전에서 분석한 곡
            if store::has(&lib().join(&i), "data") {
                new |= mark_now(&i);
                std::thread::sleep(Duration::from_millis(2)); // 재생 중인 소리를 막지 않게
            }
        }
        if new {
            state().save(false);
        }
        warm_up();
        compress();
    });
    Ok(())
}

pub fn shut() {
    written();
    player().shut();
}
