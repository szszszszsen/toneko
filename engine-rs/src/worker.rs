//! 음원을 읽고 분석하는 일은 따로 띄운 프로세스가 맡는다. 할 일이 없으면 꺼져서 쓰던 메모리를 모두 돌려준다.
//! 음원 파일이나 드라이버 때문에 죽더라도 재생은 멈추지 않는다.
//!
//! 프로그램 쪽은 ask(), 분석 프로세스 쪽은 run(). 둘은 한 줄에 JSON 하나씩 주고받는다.
use crate::util::{lock, wait, QUIET};
use crate::{analyze, kicks, store};
use serde_json::{json, Value};
use std::collections::HashMap;
use std::io::{BufRead, BufReader, Write};
use std::os::windows::process::CommandExt;
use std::path::Path;
use std::process::{Child, ChildStdin, Command, Stdio};
use std::sync::atomic::{AtomicBool, Ordering::Relaxed};
use std::sync::mpsc::{channel, Sender};
use std::sync::{Arc, Condvar, Mutex};
use std::time::{Duration, Instant};

const IDLE: u64 = 10; // 이만큼(초) 일이 없으면 끈다
const READY: u64 = 60; // 첫 분석을 위해 미리 띄워 두었을 때

struct Job {
    owner: u64, // 맡은 프로세스
    to: Sender<Value>,
    what: String,
    song: Option<String>,
}
struct Desk {
    child: Option<(u64, ChildStdin)>,
    made: u64,
    count: u64,
    waiting: Option<HashMap<u64, Job>>,
    rest_at: Option<Instant>,
}
static DESK: Mutex<Desk> = Mutex::new(Desk { child: None, made: 0, count: 0, waiting: None, rest_at: None });
static TURN: Condvar = Condvar::new();

pub enum Failed {
    Stopped, // stop()으로 그만두게 한 일
    Error(String),
}

fn spawn() -> std::io::Result<Child> {
    Command::new(std::env::current_exe()?).arg("--worker").stdin(Stdio::piped()).stdout(Stdio::piped()).stderr(Stdio::null()).creation_flags(QUIET).spawn()
}

/// 새로 띄워 d.child에 둔다
fn start(d: &mut Desk) -> std::io::Result<()> {
    let mut p = spawn()?;
    d.made += 1;
    let (me, out) = (d.made, p.stdout.take().unwrap());
    d.child = Some((me, p.stdin.take().unwrap()));
    std::thread::spawn(move || {
        for line in BufReader::new(out).split(b'\n').map_while(Result::ok) {
            let Ok(m) = serde_json::from_slice::<Value>(&line) else { continue }; // 드라이버나 라이브러리가 제멋대로 찍은 글
            if let Some(j) = m["n"].as_u64().and_then(|n| lock(&DESK).waiting.as_ref()?.get(&n).map(|j| j.to.clone())) {
                let _ = j.send(m);
            }
        }
        { // 끝났다. 일하던 중이었다면 기다리는 쪽에 알린다
            let mut d = lock(&DESK);
            if d.child.as_ref().is_some_and(|c| c.0 == me) {
                d.child = None;
            }
            for j in d.waiting.iter().flat_map(|w| w.values()).filter(|j| j.owner == me) {
                let _ = j.to.send(json!({"error": "Analysis stopped unexpectedly."}));
            }
            TURN.notify_all();
        }
        let _ = p.wait();
    });
    std::thread::spawn(move || { // 한동안 일이 없으면 끈다
        let mut d = lock(&DESK);
        while d.child.as_ref().is_some_and(|c| c.0 == me) {
            let left = d.rest_at.map_or(3600.0, |t| t.saturating_duration_since(Instant::now()).as_secs_f64());
            if left == 0.0 {
                d.child = None;
                return;
            }
            d = wait(&TURN, d, left);
        }
    });
    Ok(())
}

/// 출력 장치 목록. 띄웠다 내려도 자원을 다 돌려주지 않는 ASIO 드라이버가 있어, 한 번 쓰고 끝나는 프로세스에 맡긴다
pub fn devices() -> Value {
    static ONE: Mutex<()> = Mutex::new(()); // 한 번에 하나씩
    let _one = lock(&ONE);
    let Ok(mut p) = spawn() else { return json!([]) };
    let (mut to, from) = (p.stdin.take().unwrap(), p.stdout.take().unwrap());
    let (done, late) = channel();
    std::thread::spawn(move || {
        let mut got = json!([]);
        if to.write_all(b"{\"n\": 0, \"do\": \"devices\"}\n").is_ok() {
            for line in BufReader::new(from).split(b'\n').map_while(Result::ok) {
                if let Ok(m) = serde_json::from_slice::<Value>(&line) {
                    if m["done"].is_array() {
                        got = m["done"].clone();
                    }
                    break;
                }
            }
        }
        let _ = done.send(got);
    });
    let got = late.recv_timeout(Duration::from_secs(40)); // 대답하지 않는 ASIO 드라이버
    if got.is_err() {
        let _ = p.kill();
    }
    for _ in 0..200 {
        if !matches!(p.try_wait(), Ok(None)) {
            return got.unwrap_or_else(|_| json!([]));
        }
        std::thread::sleep(Duration::from_millis(50));
    }
    let _ = p.kill();
    let _ = p.wait();
    got.unwrap_or_else(|_| json!([]))
}

/// unwanted(일의 종류, 곡)이 참인 일을 그만두게 한다. 맡긴 쪽의 ask()에서는 Stopped가 난다
pub fn stop(unwanted: impl Fn(&str, Option<&str>) -> bool) {
    let mut d = lock(&DESK);
    let d = &mut *d;
    for (n, j) in d.waiting.iter().flatten() {
        if unwanted(&j.what, j.song.as_deref()) {
            if let Some((me, to)) = &mut d.child {
                if *me == j.owner {
                    let _ = to.write_all(format!("{}\n", json!({"n": n, "do": "stop"})).as_bytes());
                }
            }
        }
    }
}

/// 일을 맡기고 결과를 기다린다. 중간 소식은 on(소식)으로 전한다. args는 JSON 객체
pub fn ask(what: &str, song: Option<&str>, mut args: Value, mut on: impl FnMut(&Value)) -> Result<Value, Failed> {
    let (to, from) = channel();
    let n = {
        let mut d = lock(&DESK);
        d.rest_at = None;
        d.count += 1;
        let n = d.count;
        args["n"] = n.into();
        args["do"] = what.into();
        let line = format!("{args}\n");
        for last in [false, true] {
            if d.child.is_none() {
                start(&mut d).map_err(|e| Failed::Error(crate::util::said(&e)))?;
            }
            match d.child.as_mut().unwrap().1.write_all(line.as_bytes()) {
                Ok(()) => break,
                Err(e) if last => return Err(Failed::Error(crate::util::said(&e))),
                Err(_) => d.child = None, // 그 사이 꺼졌다
            }
        }
        let owner = d.child.as_ref().unwrap().0;
        d.waiting.get_or_insert_default().insert(n, Job { owner, to, what: what.into(), song: song.map(String::from) });
        n
    };
    let r = loop {
        let Ok(m) = from.recv() else { break Err(Failed::Error("Analysis stopped unexpectedly.".into())) };
        if m.get("stopped").is_some() {
            break Err(Failed::Stopped);
        }
        if let Some(e) = m.get("error") {
            break Err(Failed::Error(e.as_str().unwrap_or("Unknown error").into()));
        }
        if let Some(v) = m.get("done") {
            break Ok(v.clone());
        }
        on(&m);
    };
    let mut d = lock(&DESK);
    let w = d.waiting.get_or_insert_default();
    w.remove(&n);
    if w.is_empty() {
        d.rest_at = Some(Instant::now() + Duration::from_secs(if what == "ready" { READY } else { IDLE }));
        TURN.notify_all();
    }
    r
}

// ---------- 분석 프로세스 ----------
/// 그만두라는 신호
pub type Asked = Arc<AtomicBool>;

fn work(m: &Value, asked: &Asked, say: &(dyn Fn(Value) + Sync)) -> Result<Value, analyze::Quit> {
    let s = |k: &str| m[k].as_str().unwrap_or("");
    let (src, to) = (s("src"), Path::new(s("to")));
    crate::util::set_priority(m["bg"] == true);
    Ok(match s("do") {
        "probe" => analyze::probe(src)?,
        "devices" => json!(crate::engine::devices()?),
        "levels" => {
            let v: Vec<u8> = analyze::levels(src, asked)?.iter().flat_map(|v| v.to_le_bytes()).collect();
            store::write(to, "levels", &v)?;
            Value::Null
        }
        "kicks" => {
            let v: Vec<u8> = kicks::find(src, asked)?.iter().flat_map(|v| v.to_le_bytes()).collect();
            std::fs::write(to, v).map_err(|e| crate::util::said(&e))?;
            Value::Null
        }
        "turns" => analyze::recheck(src, to, s("title"), asked)?.into(),
        "analyze" => {
            let fix = (m["fix"][0].as_f64().unwrap_or(0.0), m["fix"][1].as_f64().unwrap_or(0.0) as i32);
            analyze::analyze(src, to, s("title"), &|pct, msg| say(json!({"pct": pct, "msg": msg})), &|v| say(json!({"playable": v})), fix, m["keep"] == true, None, asked)?.into()
        }
        _ => Value::Null, // ready: 띄워 두기만
    })
}

pub fn run() {
    use windows_sys::Win32::System::Console::{SetStdHandle, STD_OUTPUT_HANDLE};
    use std::os::windows::io::{AsHandle, IntoRawHandle};
    let out = std::io::stdout().as_handle().try_clone_to_owned().map(std::fs::File::from);
    let Ok(out) = out else { return };
    if let Ok(nul) = std::fs::File::options().write(true).open("NUL") { // 라이브러리나 드라이버가 찍는 글이 답에 섞이지 않게
        unsafe { SetStdHandle(STD_OUTPUT_HANDLE, nul.into_raw_handle()) };
    }
    let (out, asked) = (Arc::new(Mutex::new(out)), Arc::new(Mutex::new(HashMap::<u64, Asked>::new())));
    for line in std::io::stdin().lock().split(b'\n').map_while(Result::ok) {
        let Ok(m) = serde_json::from_slice::<Value>(&line) else { continue };
        let n = m["n"].as_u64().unwrap_or(0);
        if m["do"] == "stop" {
            if let Some(a) = lock(&asked).get(&n) {
                a.store(true, Relaxed);
            }
            continue;
        }
        let sign = Asked::default();
        lock(&asked).insert(n, sign.clone());
        let (out, asked) = (out.clone(), asked.clone());
        std::thread::spawn(move || {
            let say = |mut v: Value| {
                v["n"] = n.into();
                let _ = lock(&out).write_all(format!("{v}\n").as_bytes());
            };
            let r = std::panic::catch_unwind(std::panic::AssertUnwindSafe(|| work(&m, &sign, &say)));
            lock(&asked).remove(&n);
            say(match r {
                Ok(Ok(v)) => json!({"done": v}),
                Ok(Err(analyze::Quit::Stopped)) => json!({"stopped": true}),
                Ok(Err(analyze::Quit::Error(e))) => json!({"error": e}),
                Err(p) => json!({"error": format!("Analysis failed. {}", p.downcast_ref::<String>().map(String::as_str).or(p.downcast_ref::<&str>().copied()).unwrap_or(""))}),
            });
        });
    }
    std::process::exit(0); // 프로그램이 닫혔거나 할 일이 없다
}
