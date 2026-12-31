//! 이 PC에서 맥용 랙을 Windows판 랙(vst.cs)과 견주어 보는 시험용. 배포에는 쓰지 않는다. 플러그인 창은 화면 밖에 만든다.
use super::com::P;
use super::lock;
use std::collections::HashMap;
use std::ffi::{c_void, CStr, CString};
use std::ptr::null_mut;
use std::sync::atomic::{AtomicU32, Ordering::SeqCst};
use std::sync::mpsc::channel;
use std::sync::Mutex;

type H = *mut c_void;
type Job = Box<dyn FnOnce() + Send>;
#[repr(C)]
struct Msg {
    w: H,
    what: u32,
    a: usize,
    b: isize,
    time: u32,
    at: [i32; 2],
    more: u32,
}
#[link(name = "user32")]
#[link(name = "ole32")]
extern "system" {
    fn LoadLibraryExW(p: *const u16, no: H, how: u32) -> H;
    fn GetProcAddress(m: H, n: *const i8) -> H;
    fn SetErrorMode(m: u32) -> u32;
    fn GetCurrentThreadId() -> u32;
    fn GetCurrentProcess() -> H;
    fn TerminateProcess(p: H, code: u32) -> i32;
    fn OleInitialize(no: H) -> i32;
    fn SetProcessDPIAware() -> i32;
    fn SetTimer(w: H, id: usize, ms: u32, f: H) -> usize;
    fn PostThreadMessageW(t: u32, what: u32, a: usize, b: isize) -> i32;
    fn PeekMessageW(m: *mut Msg, w: H, lo: u32, hi: u32, how: u32) -> i32;
    fn GetMessageW(m: *mut Msg, w: H, lo: u32, hi: u32) -> i32;
    fn TranslateMessage(m: *const Msg) -> i32;
    fn DispatchMessageW(m: *const Msg) -> isize;
    fn CreateWindowExW(ex: u32, class: *const u16, name: *const u16, style: u32, x: i32, y: i32, w: i32, h: i32, up: H, menu: H, inst: H, p: H) -> H;
    fn DestroyWindow(w: H) -> i32;
    fn ShowWindow(w: H, how: i32) -> i32;
    fn SetWindowPos(w: H, after: H, x: i32, y: i32, cx: i32, cy: i32, f: u32) -> i32;
}
extern "C" {
    fn _controlfp(v: u32, mask: u32) -> u32;
}
fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain([0]).collect()
}
pub const VIEW: &CStr = c"HWND";
static MAIN: AtomicU32 = AtomicU32::new(0);
static JOBS: Mutex<Vec<Job>> = Mutex::new(vec![]);

pub fn begin(_: bool) {
    unsafe {
        SetErrorMode(0x8003);
        SetProcessDPIAware();
        OleInitialize(null_mut());
        PeekMessageW(&mut std::mem::zeroed(), null_mut(), 0, 0, 0); // 이 스레드의 소식 통을 만든다
        MAIN.store(GetCurrentThreadId(), SeqCst);
    }
}
pub fn run(tick: fn()) -> ! {
    unsafe {
        SetTimer(null_mut(), 0, 30, null_mut());
        let mut m: Msg = std::mem::zeroed();
        loop {
            for j in std::mem::take(&mut *lock(&JOBS)) {
                j();
            }
            GetMessageW(&mut m, null_mut(), 0, 0);
            if m.w.is_null() && m.what == 0x113 {
                tick();
            } else {
                TranslateMessage(&m);
                DispatchMessageW(&m);
            }
        }
    }
}
/// 창 스레드에서 하게 한다
pub fn later(f: Job) {
    lock(&JOBS).push(f);
    unsafe { PostThreadMessageW(MAIN.load(SeqCst), 0x400, 0, 0) };
}
/// 창 스레드에서 하고, 끝날 때까지 기다린다
pub fn wait(f: Job) {
    let (to, from) = channel();
    later(Box::new(move || {
        f();
        let _ = to.send(());
    }));
    let _ = from.recv();
}
pub fn urgent() {
    unsafe { _controlfp(0x01000000, 0x03000000) }; // 아주 작은 값은 0으로 본다. 그러지 않으면 계산이 느려진다
}
/// 플러그인의 뒷정리를 기다리지 않는다. 끝낼 때 죽는 것이 많다
pub fn die(code: i32) -> ! {
    unsafe { TerminateProcess(GetCurrentProcess(), code as u32) };
    std::process::exit(code)
}
pub fn front() -> u32 {
    0
}

fn open(path: &str) -> Result<H, String> {
    static LIBS: Mutex<Option<HashMap<String, usize>>> = Mutex::new(None);
    let mut real = path.to_string();
    if std::path::Path::new(path).is_dir() {
        real = std::fs::read_dir(format!("{path}\\Contents\\x86_64-win")).map_err(|_| "No 64-bit version")?.flatten().map(|e| e.path().to_string_lossy().into_owned()).find(|p| p.to_lowercase().ends_with(".vst3")).ok_or("No 64-bit version")?;
    }
    if let Some(h) = lock(&LIBS).get_or_insert_default().get(&real) {
        return Ok(*h as H);
    }
    let h = unsafe { LoadLibraryExW(wide(&real).as_ptr(), null_mut(), 8) };
    if h.is_null() {
        return Err(format!("Couldn't load ({})", std::io::Error::last_os_error()));
    }
    lock(&LIBS).get_or_insert_default().insert(real, h as usize);
    Ok(h)
}
fn sym(h: H, name: &str) -> P {
    unsafe { GetProcAddress(h, CString::new(name).unwrap().as_ptr()) }
}
/// VST3 파일의 공장. 한 파일은 한 번만 연다
pub fn factory(path: &str) -> Result<P, String> {
    static ALL: Mutex<Option<HashMap<String, usize>>> = Mutex::new(None);
    if let Some(p) = lock(&ALL).get_or_insert_default().get(path) {
        return Ok(*p as P);
    }
    let h = open(path)?;
    unsafe {
        let init = sym(h, "InitDll");
        if !init.is_null() && std::mem::transmute::<P, extern "C" fn() -> u8>(init)() == 0 {
            return Err("Couldn't start".into());
        }
        let get = sym(h, "GetPluginFactory");
        if get.is_null() {
            return Err("Not a VST3 plug-in".into());
        }
        let p = std::mem::transmute::<P, extern "C" fn() -> P>(get)();
        if p.is_null() {
            return Err("Couldn't start".into());
        }
        lock(&ALL).get_or_insert_default().insert(path.into(), p as usize);
        Ok(p)
    }
}
pub fn entry2(path: &str) -> Result<P, String> {
    let h = open(path)?;
    ["VSTPluginMain", "main"].iter().map(|n| sym(h, n)).find(|p| !p.is_null()).ok_or("Not a VST plug-in".into())
}

#[derive(Clone, Copy, PartialEq)]
pub struct Window(H);
impl Window {
    pub fn new(title: &str) -> Window {
        let style = 0x80000000 | 0x02000000; // POPUP | CLIPCHILDREN
        Window(unsafe { CreateWindowExW(0x08000080, wide("Static").as_ptr(), wide(title).as_ptr(), style, -20000, -20000, 400, 300, null_mut(), null_mut(), null_mut(), null_mut()) })
    }
    pub fn area(&self) -> P {
        self.0
    }
    pub fn fit(&self, w: i32, h: i32) {
        eprintln!("window {w} x {h}");
        unsafe { SetWindowPos(self.0, null_mut(), 0, 0, w, h, 2 | 4 | 0x10) };
    }
    pub fn free(&self, can: bool) {
        eprintln!("window free {can}");
    }
    pub fn show(&self) {
        unsafe { ShowWindow(self.0, 8) };
    }
    pub fn front(&self) { // 시험: 열려 있는 창을 다시 열면 크기를 바꿔 보고 닫는다
        let (w, h) = super::window_check(*self, 700, 500);
        self.fit(w, h);
        super::window_sized(*self, w, h);
        self.close();
    }
    pub fn close(&self) {
        super::window_closed(*self);
        unsafe { DestroyWindow(self.0) };
    }
    pub fn float(&self, _: bool, _: u32) {}
}
#[allow(dead_code)]
fn _unused() {
    super::window_busy(None);
}
