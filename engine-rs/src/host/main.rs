//! VST와 VST3 플러그인을 돌리는 프로그램 (맥의 Toneko Rack). 플러그인이 멈추거나 죽어도 플레이어는 멀쩡하도록 따로 띄운다.
//!   toneko-rack <끈> <플레이어 창의 프로세스>   이펙트 랙. 명령은 표준 입력으로 한 줄씩(탭으로 나눔) 받고, 소리는 공유 메모리로 주고받는다 (link.rs)
//!   toneko-rack --scan <파일>                   파일 안의 플러그인 이름을 적고 끝난다 (rack.rs)
//! Windows판은 vst.cs이고 말과 순서가 똑같다. 운영체제에 따라 다른 것은 mac.rs에 있다. win.rs는 이 PC에서 견주어 보는 시험용이다.
#![cfg_attr(windows, windows_subsystem = "windows")]
#![allow(clippy::missing_safety_doc)]

mod com;
#[path = "../link.rs"]
mod link;
#[cfg_attr(windows, path = "win.rs")]
#[cfg_attr(target_os = "macos", path = "mac.rs")]
mod sys;
mod vst2;
mod vst3;

use link::{Link, ACTIVE, FRAMES, INAUDIO, INMAIN, KIND, LATENCY, RATE, VERSION, WANT};
use std::cell::{Cell, RefCell};
use std::collections::{BTreeMap, HashMap};
use std::io::{BufRead, Write};
use std::sync::atomic::{AtomicBool, AtomicI32, AtomicU32, AtomicU64, Ordering::SeqCst};
use std::sync::{Mutex, MutexGuard, OnceLock};
use std::time::{Duration, Instant};
use sys::Window;

pub const MAX: usize = link::BLOCK; // 한 번에 처리하는 가장 큰 묶음
pub type Pair = [*mut f32; 2];

pub fn lock<T: ?Sized>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}
pub fn born() -> &'static Instant {
    static T: OnceLock<Instant> = OnceLock::new();
    T.get_or_init(Instant::now)
}
fn ticks() -> u64 {
    born().elapsed().as_millis() as u64 + 1000
}

// ---------- 플러그인 하나 ----------
pub struct Base {
    pub key: i32,
    pub name: String,
    pub dirty: AtomicBool,       // 저장할 것이 있다
    pub still: AtomicBool,       // 멈춘 동안 바꾼 값이 아직 전달되지 않았다
    pub latency: AtomicI32,
    pub window: Cell<Option<Window>>,
}
impl Base {
    pub fn new(key: i32, name: &str) -> Base {
        Base { key, name: name.into(), dirty: AtomicBool::new(false), still: AtomicBool::new(false), latency: AtomicI32::new(0), window: Cell::new(None) }
    }
}
/// 소리를 처리하는 것(process) 말고는 모두 창 스레드에서 부른다
pub trait Fx: Send + Sync {
    fn base(&self) -> &Base;
    fn setup(&self, rate: f64) -> Result<(), String>;
    unsafe fn process(&self, a: Pair, b: Pair, n: usize);
    fn has_editor(&self) -> bool;
    fn open(&self, w: Window) -> bool;
    fn shut(&self);
    fn tick(&self);
    fn sized(&self, _: i32, _: i32) {}
    fn check(&self, w: i32, h: i32) -> (i32, i32) {
        (w, h)
    }
    fn save(&self) -> Option<Vec<u8>>;
    fn restore(&self, b: &[u8]);
    fn end(&self);
}
type One = &'static dyn Fx;

/// 쓰지 않는 채널에 이어 둘 곳: 0 무음, 1 버리는 소리
pub fn still(which: usize) -> *mut f32 {
    static A: OnceLock<[usize; 2]> = OnceLock::new();
    A.get_or_init(|| [0; 2].map(|_: i32| vec![0f32; MAX].leak().as_mut_ptr() as usize))[which] as *mut f32
}
const MARK: i32 = 0x4B54564B;
/// 저장하는 모양은 vst.cs와 같다
pub fn pack(kind: i32, parts: &[&[u8]]) -> Vec<u8> {
    let mut v = [MARK.to_le_bytes(), kind.to_le_bytes()].concat();
    for p in parts {
        v.extend((p.len() as i32).to_le_bytes());
        v.extend(*p);
    }
    v
}
pub fn unpack(b: &[u8]) -> Option<(i32, Vec<&[u8]>)> {
    let int = |at: usize| b.get(at..at + 4).map(|v| i32::from_le_bytes(v.try_into().unwrap()));
    if int(0)? != MARK {
        return None;
    }
    let (mut at, mut l) = (8, vec![]);
    while let Some(n) = int(at) {
        l.push(b.get(at + 4..at + 4 + n.max(0) as usize)?);
        at += 4 + n.max(0) as usize;
    }
    Some((int(4)?, l))
}
pub fn bytes(b: &[u8]) -> Vec<u8> {
    b.to_vec()
}

// ---------- 랙 ----------
#[derive(Default)]
struct Chain {
    now: Vec<One>,
    next: Option<Vec<One>>,
}
static GATE: Mutex<Chain> = Mutex::new(Chain { now: vec![], next: None });
static LINK: OnceLock<Link> = OnceLock::new();
static LAST: AtomicU64 = AtomicU64::new(0); // 마지막으로 소리를 처리한 때
static HZ: AtomicU32 = AtomicU32::new(48000);
static PLAYER: AtomicU32 = AtomicU32::new(0);
static TALK: Mutex<()> = Mutex::new(());
/// 창 스레드만 쓰는 것
#[derive(Default)]
struct Desk {
    all: RefCell<BTreeMap<i32, One>>,
    files: RefCell<HashMap<i32, String>>,
    trash: RefCell<Vec<One>>,
    beat: Cell<u32>,
}
thread_local! {
    static DESK: Desk = Desk::default();
    static AUDIO: Cell<bool> = const { Cell::new(false) };
}
pub fn on_audio() -> bool {
    AUDIO.get()
}
fn head() -> &'static Link {
    LINK.get().expect("no link")
}

pub fn say(words: &[&str]) {
    let _t = lock(&TALK);
    let mut o = std::io::stdout();
    let _ = o.write_all(format!("\u{1}{}\n", words.join("\t")).as_bytes()).and_then(|_| o.flush());
}
fn one(s: &str) -> String {
    s.replace(['\t', '\n', '\r'], " ").trim().into()
}
fn count(c: &Chain) {
    let l = head();
    l.put(LATENCY, c.now.iter().map(|f| f.base().latency.load(SeqCst)).sum());
    l.put(ACTIVE, c.now.len() as i32);
}
/// 소리 처리를 잠깐 세우고
pub fn locked(f: impl FnOnce()) {
    let c = lock(&GATE);
    f();
    if LINK.get().is_some() {
        count(&c);
        head().add(VERSION);
    }
}
/// 죽으면 누구를 부르던 중이었는지 남는다
pub fn doing<R>(key: i32, f: impl FnOnce() -> R) -> R {
    let Some(l) = LINK.get() else { return f() };
    let was = l.head(INMAIN);
    l.put(INMAIN, key);
    let r = f();
    l.put(INMAIN, was);
    r
}
fn swap(c: &mut Chain) {
    if let Some(n) = c.next.take() {
        c.now = n;
    }
    head().put(WANT, 0);
    count(c);
}
/// 재생 중이 아니면 바로 바꾼다
fn settle() {
    let mut c = lock(&GATE);
    if c.next.is_some() && resting() {
        swap(&mut c);
        head().add(VERSION);
    }
}
fn resting() -> bool {
    ticks() - LAST.load(SeqCst) > 200
}
fn all() -> Vec<One> {
    DESK.with(|d| d.all.borrow().values().copied().collect())
}
fn find(key: i32) -> Option<One> {
    DESK.with(|d| d.all.borrow().get(&key).copied())
}
fn of(w: Window) -> Option<One> {
    all().into_iter().find(|f| f.base().window.get() == Some(w))
}

fn main() {
    let a: Vec<String> = std::env::args().collect();
    born();
    if a.len() == 3 && a[1] == "--scan" {
        sys::begin(true);
        std::thread::spawn(|| {
            std::thread::sleep(Duration::from_secs(45));
            sys::die(1);
        });
        let mut found = |id: &str, name: &str, by: &str, fx: bool| say(&["fx", id, &one(name), &one(by), if fx { "1" } else { "0" }]);
        let r = if a[2].to_lowercase().ends_with(".vst3") { vst3::Vst3::scan(&a[2], &mut found) } else { vst2::Vst2::scan(&a[2], &mut found) };
        match r {
            Ok(()) => say(&["end"]),
            Err(e) => say(&["bad", &one(&e)]),
        }
        sys::die(0);
    }
    let link = a.get(1).and_then(|s| Link::join(s).ok());
    let (Some(link), Some(player)) = (link, a.get(2).and_then(|p| p.parse().ok())) else { std::process::exit(2) };
    PLAYER.store(player, SeqCst);
    let _ = LINK.set(link);
    sys::begin(false);
    std::thread::spawn(read);
    std::thread::spawn(audio);
    say(&["ready"]);
    sys::run(tick)
}

fn read() {
    for l in std::io::stdin().lock().split(b'\n').map_while(Result::ok) {
        let l = String::from_utf8_lossy(&l).trim_end_matches('\r').to_string();
        sys::later(Box::new(move || order(&l.split('\t').collect::<Vec<_>>())));
    }
    sys::later(Box::new(|| { // 플레이어가 끝났다
        all().into_iter().for_each(keep);
        sys::die(0);
    }));
    std::thread::sleep(Duration::from_secs(3));
    sys::die(0);
}
fn order(c: &[&str]) {
    let key = |i: usize| c.get(i).and_then(|k| k.parse::<i32>().ok()).unwrap_or(0);
    let f = find(key(1));
    match (c[0], f) {
        ("load", _) if c.len() >= 7 => load(key(1), c[2], c[3], c[4], c[5], c[6]), // 번호, 형식, 경로, 고유 번호, 이름, 상태 파일
        ("drop", Some(f)) => {
            if let Some(w) = f.base().window.get() {
                w.close();
            }
            DESK.with(|d| {
                d.all.borrow_mut().remove(&key(1));
                d.trash.borrow_mut().push(f);
            });
        }
        ("chain", _) => { // 켜진 것들을 순서대로
            lock(&GATE).next = Some((1..c.len()).filter_map(|i| find(key(i))).collect());
            head().put(WANT, 1);
            settle();
        }
        ("edit", Some(f)) => edit(f),
        _ => {}
    }
}
fn load(key: i32, kind: &str, path: &str, uid: &str, name: &str, file: &str) {
    DESK.with(|d| d.files.borrow_mut().insert(key, file.into()));
    let base = Base::new(key, name);
    let r = doing(key, || -> Result<One, String> {
        let f: One = if kind == "VST3" { vst3::Vst3::load(base, path, uid)? } else { vst2::Vst2::load(base, path, uid)? };
        if let Ok(b) = std::fs::read(file) {
            f.restore(&b);
        }
        f.setup(HZ.load(SeqCst) as f64)?;
        Ok(f)
    });
    match r {
        Ok(f) => {
            f.base().dirty.store(false, SeqCst);
            DESK.with(|d| d.all.borrow_mut().insert(key, f));
            say(&["loaded", &key.to_string(), if f.has_editor() { "1" } else { "0" }]);
        }
        Err(e) => say(&["failed", &key.to_string(), &one(&e)]),
    }
}
fn edit(f: One) {
    let b = f.base();
    if let Some(w) = b.window.get() {
        return w.front();
    }
    if f.has_editor() {
        let w = Window::new(&format!("{} – Toneko", b.name));
        if doing(b.key, || f.open(w)) {
            w.show();
            FRONT.set(None);
            return say(&["opened", &b.key.to_string()]);
        }
        b.window.set(None);
        w.close();
    }
    say(&["note", &b.key.to_string(), "No window"]);
}
fn keep(f: One) {
    let b = f.base();
    if !b.dirty.swap(false, SeqCst) {
        return;
    }
    let (Some(v), Some(to)) = (doing(b.key, || f.save()), DESK.with(|d| d.files.borrow().get(&b.key).cloned())) else { return };
    let tmp = format!("{to}.tmp");
    if let Err(e) = std::fs::write(&tmp, v).and_then(|_| std::fs::rename(&tmp, &to)) {
        eprintln!("rack: {e}");
    }
}
fn tick() {
    let beat = DESK.with(|d| {
        d.beat.set(d.beat.get().wrapping_add(1));
        d.beat.get()
    });
    settle();
    for f in all() {
        let b = f.base();
        doing(b.key, || f.tick());
        if b.still.load(SeqCst) && resting() { // 멈춘 동안 바꾼 값도 플러그인에 닿게 무음을 한 번 지나게 한다
            let _g = lock(&GATE);
            let (mut x, mut y) = ([[0f32; MAX]; 2], [[0f32; MAX]; 2]);
            doing(b.key, || unsafe { f.process([x[0].as_mut_ptr(), x[1].as_mut_ptr()], [y[0].as_mut_ptr(), y[1].as_mut_ptr()], MAX) });
        }
        if b.dirty.load(SeqCst) && beat % 33 == 0 {
            keep(f);
        }
    }
    let old: Vec<One> = DESK.with(|d| {
        let (used, free) = {
            let c = lock(&GATE);
            let in_use = |f: &One| c.now.iter().chain(c.next.iter().flatten()).any(|g| g.base().key == f.base().key && std::ptr::eq(g.base(), f.base()));
            d.trash.take().into_iter().partition(in_use)
        };
        d.trash.replace(used);
        free
    });
    for f in old {
        doing(f.base().key, || f.end());
    }
    if beat % 5 == 0 {
        float();
    }
}
thread_local!(static FRONT: Cell<Option<bool>> = const { Cell::new(None) });
/// 플레이어가 앞에 있는 동안에는 플러그인 창이 그 위에 떠 있는다
fn float() {
    let open: Vec<Window> = all().iter().filter_map(|f| f.base().window.get()).collect();
    if open.is_empty() {
        return;
    }
    let p = sys::front();
    let now = p == PLAYER.load(SeqCst) || p == std::process::id();
    if FRONT.replace(Some(now)) != Some(now) {
        open.iter().for_each(|w| w.float(now, p));
    }
}

// 창에서 온 소식
pub fn window_sized(w: Window, x: i32, y: i32) {
    if let Some(f) = of(w) {
        doing(f.base().key, || f.sized(x, y));
    }
}
pub fn window_check(w: Window, x: i32, y: i32) -> (i32, i32) {
    of(w).map_or((x, y), |f| doing(f.base().key, || f.check(x, y)))
}
pub fn window_closed(w: Window) {
    if let Some(f) = of(w) {
        doing(f.base().key, || f.shut());
        f.base().dirty.store(true, SeqCst);
        say(&["closed", &f.base().key.to_string()]);
    }
}
/// 이제부터 이 창에 온 것을 처리한다. 창의 플러그인이 하는 일이다
pub fn window_busy(w: Option<Window>) {
    if let Some(l) = LINK.get() {
        l.put(INMAIN, w.and_then(of).map_or(0, |f| f.base().key));
    }
}

fn audio() {
    AUDIO.set(true);
    sys::urgent();
    let l = head();
    let mut room = [[0f32; MAX]; 4];
    let p: [*mut f32; 4] = std::array::from_fn(|i| room[i].as_mut_ptr());
    while l.next() {
        let c = |v: f32| if v > -1e4 && v < 1e4 { v } else { 0.0 };
        if l.head(KIND) == 2 { // 새 순서를 쓰거나 샘플레이트를 바꾼다
            let r = l.head(RATE) as u32;
            if r != HZ.load(SeqCst) {
                sys::wait(Box::new(move || {
                    let _g = lock(&GATE);
                    HZ.store(r, SeqCst);
                    for f in all() {
                        let _ = doing(f.base().key, || f.setup(r as f64));
                    }
                }));
            }
            swap(&mut lock(&GATE));
        } else {
            let g = lock(&GATE);
            let n = (l.head(FRAMES).max(0) as usize).min(MAX);
            let (mut a, mut b) = ([p[0], p[1]], [p[2], p[3]]);
            unsafe {
                for (i, v) in l.input()[..n * 2].chunks_exact(2).enumerate() {
                    (*a[0].add(i), *a[1].add(i)) = (v[0], v[1]);
                }
                for f in &g.now {
                    l.put(INAUDIO, f.base().key);
                    f.process(a, b, n);
                    (a, b) = (b, a);
                }
                l.put(INAUDIO, 0);
                for (i, v) in l.output()[..n * 2].chunks_exact_mut(2).enumerate() {
                    (v[0], v[1]) = (c(*a[0].add(i)), c(*a[1].add(i)));
                }
            }
        }
        LAST.store(ticks(), SeqCst);
        l.done();
    }
}
