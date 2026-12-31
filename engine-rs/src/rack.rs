//! 이펙트 랙 관리. 플러그인은 따로 띄운 Toneko Rack(Windows는 vst.cs, 맥은 host)이 돌리고, 여기서는 띄우고, 시키고, 죽으면 되살린다.
//!
//! settings["rack"]        다섯 칸. [{key, kind, path, uid, name, vendor, on} 또는 null]
//! settings["rackOn"]      랙을 켰는지
//! settings["vstFolders"]  플러그인을 찾을 폴더들. 없으면 흔히 쓰는 폴더
//! library/vst/<key>.state 플러그인마다의 설정값, plugins.json 찾아 둔 플러그인 목록
//! 랙이 꺼져 있거나 비어 있으면 프로그램을 띄우지 않는다.
use crate::native::rack as native;
use crate::os;
use crate::util::{lock, normcase, random, spread, J};
use indexmap::IndexMap;
use serde_json::{json, Value};
use std::collections::{HashMap, HashSet};
use std::io::{BufRead, BufReader, Read, Write};
use std::path::{Path, PathBuf};
use std::process::{Child, ChildStdin, Command, Stdio};
use std::sync::atomic::{AtomicBool, Ordering::Relaxed};
use std::sync::{Arc, Mutex, OnceLock};
use std::time::{Duration, Instant};

const SLOTS: usize = 5;

#[derive(Clone, PartialEq)]
struct Slot {
    key: i64,
    kind: String,
    path: String,
    uid: String,
    name: String,
    on: bool,
}
struct Host {
    pid: u32,
    child: Arc<Mutex<Child>>,
    to: ChildStdin,
}
#[derive(Default)]
struct Rack {
    want: Vec<Slot>, // 지금 있어야 할 칸들 (빈 칸은 빼고, 순서대로)
    running: bool,
    host: Option<Host>,             // 떠 있는 프로세스
    loaded: IndexMap<i64, Slot>,    // 지금 host에 맡긴 것
    waiting: HashSet<i64>,          // 여는 중인 key
    sent: Option<Vec<i64>>,         // 마지막으로 보낸 순서
    status: IndexMap<i64, J>,       // {state, why}
    deaths: Vec<Instant>,           // 까닭을 모르게 죽은 시각들
    found: J,                       // 파일 -> {sig, items, bad}
    folders: Vec<String>,
    since: Option<Instant>,         // 마지막으로 플러그인을 열라고 시킨 시각
    old: Vec<Arc<Mutex<Child>>>,    // 끝나는 중인 프로세스. 다시 띄우기 전에 기다려야 저장한 값을 읽는다
}
static RACK: OnceLock<Mutex<Rack>> = OnceLock::new();
static FOLDER: OnceLock<PathBuf> = OnceLock::new(); // library/vst
static TOLD: OnceLock<fn()> = OnceLock::new();
static SCANNING: AtomicBool = AtomicBool::new(false);
/// 화면에 보일 상태의 사본: (busy, done, total), pid, 칸들. 서버는 자기 잠금을 쥔 채 view를 부르므로, 거기서 랙의 잠금을 기다리지 않게 한다
static SEEN: Mutex<((bool, usize, usize), u32, Value)> = Mutex::new(((false, 0, 0), 0, Value::Null));

fn all() -> &'static Mutex<Rack> {
    RACK.get_or_init(Mutex::default)
}
fn folder() -> &'static Path {
    FOLDER.get().map_or(Path::new("."), |p| p)
}
fn told() {
    if let Some(f) = TOLD.get() {
        f()
    }
}
fn exe() -> PathBuf {
    #[cfg(feature = "check")]
    if let Some(p) = std::env::var_os("TONEKO_RACK") {
        return p.into();
    }
    if cfg!(windows) { crate::util::here().join("Toneko Rack.exe") } else { crate::util::here().join("../Helpers/Toneko Rack.app/Contents/MacOS/Toneko Rack") }
}
fn scan(f: impl FnOnce(&mut (bool, usize, usize))) {
    f(&mut lock(&SEEN).0);
    told();
}
fn say(state: &str, why: Option<&str>) -> J {
    let mut j = J::new();
    j.insert("state".into(), state.into());
    if let Some(w) = why {
        j.insert("why".into(), w.into());
    }
    j
}
fn gone(state: Option<&J>) -> bool {
    state.is_some_and(|s| s["state"] == "dead" || s["state"] == "failed")
}

// ---------- 설정 ----------
/// 설정의 칸들 중 쓸 수 있는 것. 손으로 고친 이상한 값은 버린다
fn slots(settings: &J) -> Vec<Slot> {
    let mut out: Vec<Slot> = vec![];
    for s in settings.get("rack").and_then(Value::as_array).into_iter().flatten().take(SLOTS) {
        let text = |k: &str| s[k].as_str().filter(|v| !v.contains(['\t', '\r', '\n'])).map(String::from);
        let (Some(key), Some(kind), Some(path), Some(uid), Some(name)) = (s["key"].as_f64(), s["kind"].as_str().filter(|k| *k == "VST" || *k == "VST3"), text("path"), text("uid"), text("name")) else { continue };
        let key = key as i64;
        if key > 0 && key < 1 << 31 && out.iter().all(|o| o.key != key) {
            out.push(Slot { key, kind: kind.into(), path, uid, name, on: s["on"] != false });
        }
    }
    out
}

/// 플러그인이 흔히 설치되는 폴더 중 있는 것
#[cfg(windows)]
fn usual() -> Vec<String> {
    let env = |k: &str, or: &str| PathBuf::from(std::env::var(k).unwrap_or(or.into()));
    let (a, b) = (env("CommonProgramFiles", r"C:\Program Files\Common Files"), env("ProgramFiles", r"C:\Program Files"));
    [a.join("VST3"), a.join("VST2"), b.join("VstPlugins"), b.join("Steinberg").join("VstPlugins")].iter().filter(|p| p.is_dir()).map(|p| p.to_string_lossy().into_owned()).collect()
}

#[cfg(not(windows))]
fn usual() -> Vec<String> {
    let home = std::env::var("HOME").unwrap_or_default();
    ["VST3", "VST"].iter().flat_map(|k| [format!("/Library/Audio/Plug-Ins/{k}"), format!("{home}/Library/Audio/Plug-Ins/{k}")]).filter(|p| Path::new(p).is_dir()).collect()
}

/// 설정대로 맞춘다. 설정이 바뀔 때마다 불리므로 달라진 것만 시킨다
pub fn sync(settings: &J) {
    let mut r = lock(all());
    r.folders = settings.get("vstFolders").and_then(Value::as_array).map_or_else(usual, |l| l.iter().filter_map(|f| f.as_str().map(String::from)).collect());
    (r.want, r.running) = (slots(settings), settings.get("rackOn") == Some(&Value::Bool(true)));
    let keep: HashSet<i64> = r.want.iter().map(|s| s.key).collect();
    r.status.retain(|k, _| keep.contains(k));
    r.arrange();
}

impl Rack {
    fn changed(&self) {
        {
            let mut s = lock(&SEEN);
            s.1 = self.host.as_ref().map_or(0, |h| h.pid);
            s.2 = Value::Object(self.status.iter().map(|(k, v)| (k.to_string(), Value::Object(v.clone()))).collect());
        }
        told();
    }
    fn arrange(&mut self) {
        if !self.running || self.want.is_empty() {
            return self.stop();
        }
        if self.host.is_none() && (self.want.iter().all(|s| gone(self.status.get(&s.key))) || !self.start()) {
            return;
        }
        let keep: HashMap<i64, Slot> = self.want.iter().map(|s| (s.key, s.clone())).collect();
        if self.waiting.iter().any(|k| !keep.contains_key(k)) && self.since.is_none_or(|t| t.elapsed().as_secs() > 10) { // 여는 중에 멈춘 플러그인을 뺐다. 그 프로그램은 더 듣지 못하므로 새로 띄운다
            if let Some(h) = self.host.take() {
                let _ = lock(&h.child).kill();
            }
            native::close();
            if !self.start() {
                return;
            }
        }
        let drop: Vec<i64> = self.loaded.iter().filter(|(k, s)| keep.get(*k).is_none_or(|n| n.path != s.path || n.uid != s.uid)).map(|(k, _)| *k).collect();
        for k in drop {
            self.tell(&["drop".into(), k.to_string()]);
            self.loaded.shift_remove(&k);
            self.waiting.remove(&k);
        }
        for s in self.want.clone() {
            if !self.loaded.contains_key(&s.key) && !gone(self.status.get(&s.key)) {
                self.waiting.insert(s.key);
                self.status.insert(s.key, say("loading", None));
                self.tell(&["load".into(), s.key.to_string(), s.kind.clone(), s.path.clone(), s.uid.clone(), s.name.clone(), folder().join(format!("{}.state", s.key)).to_string_lossy().into_owned()]);
                self.loaded.insert(s.key, s);
                (self.sent, self.since) = (None, Some(Instant::now()));
            }
        }
        let order: Vec<i64> = self.want.iter().filter(|s| s.on && self.loaded.contains_key(&s.key)).map(|s| s.key).collect();
        if self.sent.as_ref() != Some(&order) {
            let mut w = vec!["chain".to_string()];
            w.extend(order.iter().map(i64::to_string));
            self.sent = Some(order);
            self.tell(&w);
        }
        self.changed();
    }

    // ---------- 플러그인 프로그램 ----------
    fn tell(&mut self, words: &[String]) {
        if let Some(h) = &mut self.host { // 방금 죽었으면 hear가 알아서 한다
            let _ = h.to.write_all(format!("{}\n", words.join("\t")).as_bytes());
        }
    }
    fn start(&mut self) -> bool {
        for p in self.old.drain(..) {
            let until = Instant::now() + Duration::from_secs(4);
            while matches!(lock(&p).try_wait(), Ok(None)) {
                if Instant::now() > until {
                    let _ = lock(&p).kill();
                    break;
                }
                std::thread::sleep(Duration::from_millis(20));
            }
        }
        let name = format!("toneko-rack-{}", random(8));
        let made = std::fs::create_dir_all(folder()).map_err(|e| crate::util::said(&e)).and_then(|_| native::open(&name)).and_then(|_| {
            let err = if std::env::var_os("TONEKO_PORT").is_some() { Stdio::inherit() } else { Stdio::null() };
            let mut c = Command::new(exe());
            native::lend(&name, &mut c);
            let p = os::quiet(&mut c).arg(os::parent().to_string()).stdin(Stdio::piped()).stdout(Stdio::piped()).stderr(err).spawn().map_err(|e| crate::util::said(&e))?;
            native::lent(p.id());
            Ok(p)
        });
        let mut p = match made {
            Ok(p) => p,
            Err(e) => {
                eprintln!("rack: {e}");
                native::close();
                for s in &self.want {
                    self.status.insert(s.key, say("failed", Some(if e.is_empty() { "Couldn't start" } else { &e })));
                }
                self.changed();
                return false;
            }
        };
        let (pid, out, to) = (p.id(), p.stdout.take().unwrap(), p.stdin.take().unwrap());
        let child = Arc::new(Mutex::new(p));
        self.host = Some(Host { pid, child: child.clone(), to });
        self.sent = None;
        self.loaded.clear();
        self.waiting.clear();
        let c = child.clone();
        std::thread::spawn(move || hear(pid, out, c));
        std::thread::spawn(move || watch(pid, child));
        true
    }
    /// 랙을 껐다. 표준 입력을 닫으면 설정값을 저장하고 스스로 끝난다
    fn stop(&mut self) {
        let Some(h) = self.host.take() else { return };
        self.sent = None;
        native::close();
        self.loaded.clear();
        self.waiting.clear();
        self.status.retain(|_, v| gone(Some(v)));
        self.old.push(h.child);
        drop(h.to);
        self.changed();
    }
    /// 플러그인 프로그램이 죽었다. 그때 부르던 플러그인만 멈춘 것으로 두고 나머지는 다시 띄운다
    fn died(&mut self) {
        let k = native::culprit();
        self.host = None;
        native::close();
        self.loaded.clear();
        self.waiting.clear();
        if let Some(s) = self.status.get_mut(&k) {
            *s = say("dead", Some("Stopped working"));
        } else {
            self.deaths.retain(|t| t.elapsed().as_secs() < 60);
            self.deaths.push(Instant::now());
            if self.deaths.len() > 2 { // 누구 탓인지 모른 채 자꾸 죽는다
                for v in self.status.values_mut() {
                    v.extend(say("dead", Some("Stopped working")));
                }
            }
        }
        self.arrange();
        self.changed();
    }
    fn is(&self, pid: u32) -> bool {
        self.host.as_ref().is_some_and(|h| h.pid == pid)
    }
}

fn hear(pid: u32, out: impl Read, child: Arc<Mutex<Child>>) {
    let mut armed = false;
    for line in BufReader::new(out).split(b'\n').map_while(Result::ok) {
        let Some(rest) = line.strip_prefix(b"\x01") else { continue }; // 플러그인이 제멋대로 찍은 글
        let text = String::from_utf8_lossy(rest);
        let w: Vec<&str> = text.trim_end_matches(['\r', '\n']).split('\t').collect();
        let mut r = lock(all());
        if !r.is(pid) {
            continue;
        }
        let (k, last) = (w.get(1).and_then(|v| v.parse::<i64>().ok()).unwrap_or(0), w.get(2).copied().unwrap_or(""));
        if (w[0] == "loaded" || w[0] == "failed") && r.waiting.remove(&k) {
            if w[0] == "loaded" {
                let mut s = say("ok", None);
                s.insert("window".into(), (last == "1").into());
                r.status.insert(k, s);
            } else {
                r.status.insert(k, say("failed", Some(last)));
                r.loaded.shift_remove(&k);
            }
            if !armed && r.waiting.is_empty() {
                armed = true;
                native::arm(pid);
            }
        } else if w[0] == "note" {
            if let Some(s) = r.status.get_mut(&k) {
                s.insert("why".into(), last.into());
            }
        }
        r.changed();
    }
    while matches!(lock(&child).try_wait(), Ok(None)) {
        std::thread::sleep(Duration::from_millis(20));
    }
    let mut r = lock(all());
    if r.is(pid) {
        r.died();
    }
}

/// 플러그인 하나가 소리를 붙들고 놓지 않으면 끝낸다
fn watch(pid: u32, child: Arc<Mutex<Child>>) {
    loop {
        std::thread::sleep(Duration::from_secs(1));
        if !lock(all()).is(pid) {
            return;
        }
        if native::hung() {
            let _ = lock(&child).kill();
        }
    }
}

pub fn order(op: &str, key: i64) {
    let mut r = lock(all());
    if op == "edit" {
        r.tell(&["edit".into(), key.to_string()]);
    } else if op == "reload" && r.status.shift_remove(&key).is_some() {
        r.deaths.clear();
        r.arrange();
    }
}

// ---------- 플러그인 찾기 ----------
/// 이 컴퓨터에서 열 수 있는 파일인지. 32비트는 열어 볼 것도 없다
#[cfg(windows)]
fn fits(f: &Path) -> bool {
    use std::io::{Seek, SeekFrom};
    let go = || -> std::io::Result<bool> {
        let (mut h, mut a, mut b, mut c) = (std::fs::File::open(f)?, [0; 2], [0; 4], [0; 6]);
        h.read_exact(&mut a)?;
        h.seek(SeekFrom::Start(60))?;
        h.read_exact(&mut b)?;
        h.seek(SeekFrom::Start(u32::from_le_bytes(b) as u64))?;
        h.read_exact(&mut c)?;
        Ok(&a == b"MZ" && &c == b"PE\0\0\x64\x86")
    };
    go().unwrap_or(false)
}
/// 맥: 이 맥의 CPU로 된 것이 들어 있는지 (한 파일에 여러 CPU의 것이 들어 있기도 하다)
#[cfg(any(not(windows), feature = "check"))]
#[cfg_attr(windows, allow(dead_code))]
fn mach(b: &[u8], cpu: u32) -> bool {
    let int = |at: usize| b.get(at..at + 4).map(|v| u32::from_be_bytes(v.try_into().unwrap()));
    match int(0) {
        Some(0xCFFA_EDFE) => int(4).map(u32::swap_bytes) == Some(cpu),
        Some(m @ (0xCAFE_BABE | 0xCAFE_BABF)) => (0..int(4).unwrap_or(0).min(16) as usize).any(|i| int(8 + i * if m & 1 == 0 { 20 } else { 32 }) == Some(cpu)),
        _ => false,
    }
}
#[cfg(not(windows))]
fn fits(f: &Path) -> bool {
    let mut b = vec![];
    let _ = std::fs::File::open(f).and_then(|h| h.take(4096).read_to_end(&mut b));
    mach(&b, if cfg!(target_arch = "aarch64") { 0x0100_000C } else { 0x0100_0007 })
}
/// 폴더 모양의 플러그인이면 그 안의 실제 파일
fn inner(f: &Path) -> Option<PathBuf> {
    let mut l = std::fs::read_dir(f.join("Contents").join(if cfg!(windows) { "x86_64-win" } else { "MacOS" })).ok()?.flatten().map(|e| e.path());
    if cfg!(windows) { l.find(|p| p.extension().is_some_and(|e| e.eq_ignore_ascii_case("vst3"))) } else { l.find(|p| fits(p)) }
}
/// 폴더 모양의 플러그인인지
fn bundle(name: &str) -> bool {
    name.ends_with(".vst3") || cfg!(not(windows)) && name.ends_with(".vst")
}
fn files(top: &Path, out: &mut Vec<PathBuf>) {
    let (mut dirs, mut names) = (vec![], vec![]);
    for e in std::fs::read_dir(top).into_iter().flatten().flatten() {
        let (p, n) = (e.path(), e.file_name().to_string_lossy().to_lowercase());
        if n.starts_with("fl studio") { // FL Studio의 내장 플러그인은 FL Studio 밖에서 쓸 수 없고, 열면 안내 창을 띄운다
            continue;
        }
        if p.is_dir() { if e.file_type().is_ok_and(|t| !t.is_symlink()) || bundle(&n) { dirs.push((p, n)) } } else { names.push((p, n)) }
    }
    dirs.retain(|(p, n)| { // 폴더 모양의 플러그인. 안쪽은 뒤지지 않는다
        if bundle(n) && inner(p).is_some() {
            out.push(p.clone());
        }
        !bundle(n)
    });
    if cfg!(windows) {
        out.extend(names.into_iter().filter(|(p, n)| (n.ends_with(".vst3") || n.ends_with(".dll")) && fits(p)).map(|n| n.0));
    }
    for (d, _) in dirs {
        files(&d, out);
    }
}
fn sig(f: &Path) -> Option<Value> {
    let s = std::fs::metadata(if f.is_dir() { inner(f)? } else { f.into() }).ok()?;
    Some(json!([s.len(), s.modified().ok()?.duration_since(std::time::UNIX_EPOCH).ok()?.as_secs()]))
}

/// 파일 하나를 따로 띄운 프로세스에서 열어 이름을 묻는다. 여기서 죽거나 멈춰도 그 파일만 빠진다
fn look(f: &str) -> (Vec<Value>, Option<String>) {
    let Ok(mut p) = os::humble(&mut Command::new(exe())).args(["--scan", f]).stdin(Stdio::null()).stdout(Stdio::piped()).stderr(Stdio::null()).spawn() else { return (vec![], Some("Stopped working".into())) };
    let mut out = p.stdout.take().unwrap();
    let (to, from) = std::sync::mpsc::channel();
    std::thread::spawn(move || {
        let mut b = vec![];
        let _ = out.read_to_end(&mut b);
        let _ = to.send(b);
    });
    let got = from.recv_timeout(Duration::from_secs(40));
    let Ok(got) = got else {
        let _ = p.kill();
        let _ = p.wait();
        return (vec![], Some("Took too long".into()));
    };
    let _ = p.wait();
    let (mut items, mut bad, mut done) = (vec![], None, false);
    for line in String::from_utf8_lossy(&got).lines() {
        let w: Vec<&str> = line.strip_prefix('\u{1}').unwrap_or("").split('\t').collect();
        match w[0] {
            "fx" if w.len() > 4 && w[4] == "1" && !w[2].is_empty() => items.push(json!({"uid": w[1], "name": w[2], "vendor": w[3]})),
            "bad" => (bad, done) = (w.get(1).map(|s| s.to_string()), true),
            "end" => done = true,
            _ => {}
        }
    }
    (items, if done { bad } else { Some("Stopped working".into()) })
}

/// 폴더들을 뒤져 새로 생기거나 바뀐 파일만 열어 본다
pub fn search() {
    if SCANNING.swap(true, Relaxed) {
        return;
    }
    if std::panic::catch_unwind(find).is_err() {
        eprintln!("rack: the search stopped");
    }
    SCANNING.store(false, Relaxed);
    scan(|s| s.0 = false);
}
fn find() {
    scan(|s| *s = (true, 0, 0));
    let tops = lock(all()).folders.clone();
    let mut now: IndexMap<String, Value> = IndexMap::new();
    for t in &tops {
        let mut l = vec![];
        files(Path::new(t), &mut l);
        now.extend(l.iter().filter_map(|f| Some((f.to_string_lossy().into_owned(), sig(f)?))));
    }
    let todo: Vec<String> = {
        let mut r = lock(all());
        r.found.retain(|f, _| now.contains_key(f) || !tops.iter().any(|t| inside(f, t)));
        now.iter().filter(|(f, s)| r.found.get(*f).is_none_or(|v| v["sig"] != **s || v["bad"] == "Took too long")).map(|(f, _)| f.clone()).collect() // 못 연 파일은 바뀌기 전까지 다시 열지 않는다. 열 때마다 창을 띄우는 것도 있다
    };
    scan(|s| s.2 = todo.len());
    spread(3, &todo, |f| {
        let (items, bad) = look(f);
        lock(all()).found.insert(f.clone(), json!({"items": items, "bad": bad, "sig": now[f]}));
        scan(|s| s.1 += 1);
    });
    let text = Value::Object(lock(all()).found.clone()).to_string();
    let tmp = folder().join("plugins.tmp");
    if let Err(e) = std::fs::create_dir_all(folder()).and_then(|_| std::fs::write(&tmp, text)).and_then(|_| std::fs::rename(&tmp, folder().join("plugins.json"))) {
        eprintln!("rack: {e}");
    }
}

fn inside(f: &str, top: &str) -> bool {
    let cut = std::path::MAIN_SEPARATOR;
    normcase(f).starts_with(&format!("{}{cut}", normcase(top).trim_end_matches(cut)))
}

const FIT: [&str; 3] = ["Stereo", "Mono/Stereo", "Mono"];
/// 이름 끝의 채널 배치: (그 앞의 이름, 배치)
fn layout(name: &str) -> Option<(&str, &str)> {
    let (base, last) = name.rsplit_once(' ')?;
    let one = |s: &str| {
        let b = s.as_bytes();
        let digit = |i: usize| b.get(i).is_some_and(u8::is_ascii_digit);
        let dot = |i: usize| b.get(i) == Some(&b'.');
        ["Mono", "Stereo", "Quad", "LCR", "LCRS"].contains(&s) || digit(0) && dot(1) && digit(2) && (b.len() == 3 || b.len() == 5 && dot(3) && digit(4))
    };
    let ok = match last.split_once('/') {
        Some((a, b)) => one(a) && one(b),
        None => one(last),
    };
    ok.then_some((base, last))
}
/// Waves는 한 플러그인을 채널 배치마다 따로 내놓는다(700개가 넘는다). 스테레오에 가장 맞는 것 하나씩만 남긴다
fn fitting(items: &[Value]) -> Vec<&Value> {
    let split = |i: &Value| -> Option<(String, Option<usize>)> {
        let (base, l) = layout(i["name"].as_str().filter(|_| i["vendor"] == "Waves")?)?;
        Some((base.to_string(), FIT.iter().position(|f| *f == l)))
    };
    let mut best: HashMap<String, usize> = HashMap::new();
    for (base, fit) in items.iter().filter_map(split) {
        if let Some(f) = fit {
            let b = best.entry(base).or_insert(9);
            *b = f.min(*b);
        }
    }
    items.iter().filter(|i| split(i).is_none_or(|(base, fit)| fit.is_some() && fit == best.get(&base).copied())).collect()
}

/// 화면에 보일 목록. 여러 폴더에 똑같이 들어 있는 것은 하나만
pub fn plugins() -> Value {
    let r = lock(all());
    let (mut out, mut seen, mut count) = (vec![], HashSet::new(), IndexMap::<&String, usize>::new());
    for t in &r.folders {
        count.insert(t, 0);
    }
    for (f, v) in &r.found {
        let tops: Vec<&String> = r.folders.iter().filter(|t| inside(f, t)).collect();
        let kind = if f.to_lowercase().ends_with(".vst3") { "VST3" } else { "VST" };
        let items = if tops.is_empty() { vec![] } else { v["items"].as_array().map_or(vec![], |l| fitting(l)) };
        for t in tops {
            count[t] += items.len();
        }
        for i in items {
            let s = |k: &str| i[k].as_str().unwrap_or("").to_string();
            if seen.insert((kind, s("uid"), s("name"), s("vendor"))) {
                out.push(((s("name").to_lowercase(), kind, f), json!({"uid": i["uid"], "name": i["name"], "vendor": i["vendor"], "kind": kind, "path": f})));
            }
        }
    }
    out.sort_by(|a, b| a.0.cmp(&b.0));
    json!({"items": out.into_iter().map(|o| o.1).collect::<Vec<_>>(), "folders": count.iter().map(|(t, c)| json!({"path": t, "count": c, "there": Path::new(t).is_dir()})).collect::<Vec<_>>()})
}

pub fn view() -> Value {
    let s = lock(&SEEN);
    let ((busy, done, total), pid, slots) = &*s;
    json!({"busy": busy, "done": done, "total": total, "pid": pid, "slots": if slots.is_null() { json!({}) } else { slots.clone() }})
}

/// 서버가 켜질 때 한 번
pub fn begin(place: PathBuf, settings: &J, tick: fn()) {
    let _ = (FOLDER.set(place), TOLD.set(tick));
    if let Some(Value::Object(f)) = std::fs::read(folder().join("plugins.json")).ok().and_then(|b| serde_json::from_slice(&b).ok()) {
        lock(all()).found = f;
    }
    let kept: Vec<i64> = slots(settings).iter().map(|s| s.key).collect();
    for f in std::fs::read_dir(folder()).into_iter().flatten().flatten().map(|e| e.path()) { // 지난번에 랙에서 뺀 플러그인의 설정값
        let key = f.file_stem().and_then(|s| s.to_str()).filter(|s| !s.is_empty() && s.bytes().all(|c| c.is_ascii_digit()));
        if f.extension().is_some_and(|e| e == "state") && key.is_some_and(|k| k.parse().map_or(true, |k| !kept.contains(&k))) {
            let _ = std::fs::remove_file(&f);
        }
    }
    sync(settings);
}
