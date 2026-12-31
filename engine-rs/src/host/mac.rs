//! 랙에서 맥에만 있는 것: 플러그인 꾸러미(번들) 열기, 창, 소식 돌리기. AppKit은 objc_msgSend로 바로 부른다.
#![allow(non_upper_case_globals)]
use super::com::P;
use super::lock;
use std::collections::HashMap;
use std::ffi::{c_char, c_int, c_void, CStr, CString};
use std::ptr::{null, null_mut};
use std::sync::atomic::{AtomicBool, Ordering::SeqCst};
use std::sync::mpsc::channel;
use std::sync::Mutex;

type Job = Box<dyn FnOnce() + Send>;
#[repr(C)]
#[derive(Clone, Copy)]
pub struct Point {
    x: f64,
    y: f64,
}
#[repr(C)]
#[derive(Clone, Copy)]
pub struct Rect {
    x: f64,
    y: f64,
    w: f64,
    h: f64,
}
#[cfg_attr(target_os = "macos", link(name = "AppKit", kind = "framework"))]
#[cfg_attr(target_os = "macos", link(name = "Foundation", kind = "framework"))]
#[cfg_attr(target_os = "macos", link(name = "CoreFoundation", kind = "framework"))]
#[cfg_attr(target_os = "macos", link(name = "CoreGraphics", kind = "framework"))]
#[cfg_attr(target_os = "macos", link(name = "objc"))]
extern "C" {
    static kCFRunLoopCommonModes: P;
    static NSDefaultRunLoopMode: P;
    static kCGWindowOwnerPID: P;
    static kCGWindowLayer: P;
    static kCGWindowNumber: P;
    static _dispatch_main_q: u8;
    fn dispatch_async_f(q: *const u8, me: P, f: extern "C" fn(P));
    fn objc_msgSend();
    #[cfg(target_arch = "x86_64")]
    fn objc_msgSend_stret();
    fn objc_getClass(n: *const c_char) -> P;
    fn sel_registerName(n: *const c_char) -> P;
    fn objc_allocateClassPair(up: P, n: *const c_char, extra: usize) -> P;
    fn objc_registerClassPair(c: P);
    fn class_addMethod(c: P, s: P, f: *const c_void, kind: *const c_char) -> u8;
    fn objc_autoreleasePoolPush() -> P;
    fn objc_autoreleasePoolPop(p: P);
    fn CFURLCreateFromFileSystemRepresentation(a: P, b: *const u8, n: isize, folder: u8) -> P;
    fn CFBundleCreate(a: P, url: P) -> P;
    fn CFBundleLoadExecutableAndReturnError(b: P, e: *mut P) -> u8;
    fn CFBundleGetFunctionPointerForName(b: P, n: P) -> P;
    fn CFErrorGetCode(e: P) -> isize;
    fn CFStringCreateWithCString(a: P, s: *const c_char, encoding: u32) -> P;
    fn CFRelease(o: P);
    fn CFAbsoluteTimeGetCurrent() -> f64;
    fn CFRunLoopGetMain() -> P;
    fn CFRunLoopTimerCreate(a: P, at: f64, every: f64, flags: usize, order: isize, f: extern "C" fn(P, P), c: *const c_void) -> P;
    fn CFRunLoopAddTimer(r: P, t: P, mode: P);
    fn CGWindowListCopyWindowInfo(how: u32, to: u32) -> P;
    fn signal(n: c_int, f: usize) -> usize;
    fn _exit(code: c_int) -> !;
    fn pthread_set_qos_class_self_np(class: u32, relative: c_int) -> c_int;
}

// ---------- objc ----------
/// 객체에 말을 건다: m!(o, "show:", fn(P) -> P, x)
macro_rules! m {
    ($o:expr, $s:expr) => { m!($o, $s, fn() -> P) };
    ($o:expr, $s:expr, fn($($t:ty),*) -> $r:ty $(, $a:expr)*) => {{
        let f: unsafe extern "C" fn(P, P $(, $t)*) -> $r = std::mem::transmute(objc_msgSend as *const c_void);
        f($o, sel($s) $(, $a)*)
    }};
}
fn sel(s: &str) -> P {
    static ALL: Mutex<Option<HashMap<String, usize>>> = Mutex::new(None);
    *lock(&ALL).get_or_insert_default().entry(s.into()).or_insert_with(|| unsafe { sel_registerName(CString::new(s).unwrap().as_ptr()) as usize }) as P
}
unsafe fn class(n: &CStr) -> P {
    objc_getClass(n.as_ptr())
}
unsafe fn text(s: &str) -> P {
    let s = CString::new(s.replace('\0', "")).unwrap();
    m!(class(c"NSString"), "stringWithUTF8String:", fn(*const c_char) -> P, s.as_ptr())
}
/// 네모를 돌려주는 말. 인텔은 부르는 문이 다르다
unsafe fn rect(o: P, s: &str) -> Rect {
    #[cfg(target_arch = "x86_64")]
    let f = objc_msgSend_stret as *const c_void;
    #[cfg(not(target_arch = "x86_64"))]
    let f = objc_msgSend as *const c_void;
    std::mem::transmute::<*const c_void, unsafe extern "C" fn(P, P) -> Rect>(f)(o, sel(s))
}
unsafe fn app() -> P {
    m!(class(c"NSApplication"), "sharedApplication")
}
/// 그때그때 생기는 객체들을 끝나면 치운다
fn pool<R>(f: impl FnOnce() -> R) -> R {
    unsafe {
        let p = objc_autoreleasePoolPush();
        let r = f();
        objc_autoreleasePoolPop(p);
        r
    }
}

// ---------- 프로그램 ----------
pub const VIEW: &CStr = c"NSView";
extern "C" fn fell(_: c_int) {
    unsafe { _exit(3) } // 맥이 "예기치 않게 종료" 창을 띄우지 않게. 엔진이 알아채고 되살린다
}
pub fn begin(scan: bool) {
    unsafe {
        for s in [4, 5, 6, 8, 10, 11, 12] { // ILL TRAP ABRT FPE BUS SEGV SYS
            signal(s, fell as *const c_void as usize);
        }
        pool(|| {
            let a = app();
            m!(a, "setActivationPolicy:", fn(isize) -> u8, if scan { 2 } else { 1 }); // 찾는 동안에는 창을 띄우지 못하게 하고, 랙은 독에 보이지 않게
            if scan {
                return;
            }
            menu(a);
            m!(a, "finishLaunching");
            // 창이 없을 때도 맥이 늦추지 않게. 잠자기는 막지 않는다
            let p = m!(m!(class(c"NSProcessInfo"), "processInfo"), "beginActivityWithOptions:reason:", fn(u64, P) -> P, 0xFF_00EF_FFFF, text("Audio"));
            m!(p, "retain");
        });
    }
}
/// 플러그인 창에서 복사와 붙여넣기, 창 닫기 단축키가 듣게 한다
unsafe fn menu(a: P) {
    let make = |name: &str| m!(m!(m!(class(c"NSMenu"), "alloc"), "initWithTitle:", fn(P) -> P, text(name)), "autorelease");
    let add = |to: P, name: &str, act: &str, key: &str| m!(to, "addItemWithTitle:action:keyEquivalent:", fn(P, P, P) -> P, text(name), if act.is_empty() { null_mut() } else { sel(act) }, text(key));
    let bar = make("");
    for (name, items) in [("Toneko Rack", &[][..]), ("Edit", &[("Undo", "undo:", "z"), ("Redo", "redo:", "Z"), ("Cut", "cut:", "x"), ("Copy", "copy:", "c"), ("Paste", "paste:", "v"), ("Select All", "selectAll:", "a")]), ("Window", &[("Minimize", "performMiniaturize:", "m"), ("Close", "performClose:", "w")])] {
        let sub = make(name);
        for (n, act, key) in items {
            add(sub, n, act, key);
        }
        m!(add(bar, name, "", ""), "setSubmenu:", fn(P) -> P, sub);
    }
    m!(a, "setMainMenu:", fn(P) -> P, bar);
}
pub fn run(tick: fn()) -> ! {
    static TICK: std::sync::OnceLock<fn()> = std::sync::OnceLock::new();
    extern "C" fn beat(_: P, _: P) {
        if let Some(f) = TICK.get() {
            pool(f)
        }
    }
    let _ = TICK.set(tick);
    unsafe {
        CFRunLoopAddTimer(CFRunLoopGetMain(), CFRunLoopTimerCreate(null_mut(), CFAbsoluteTimeGetCurrent(), 0.03, 0, 0, beat, null()), kCFRunLoopCommonModes);
        loop {
            pool(|| {
                let far = m!(class(c"NSDate"), "distantFuture");
                let e = m!(app(), "nextEventMatchingMask:untilDate:inMode:dequeue:", fn(u64, P, P, u8) -> P, u64::MAX, far, NSDefaultRunLoopMode, 1);
                if !e.is_null() {
                    super::window_busy(Some(Window(m!(e, "window")))); // 창에 온 소식은 그 창의 플러그인이 처리한다
                    m!(app(), "sendEvent:", fn(P) -> P, e);
                    super::window_busy(None);
                }
            });
        }
    }
}
/// 창 스레드에서 하게 한다
pub fn later(f: Job) {
    extern "C" fn go(me: P) {
        let f = unsafe { Box::from_raw(me as *mut Job) };
        pool(f)
    }
    unsafe { dispatch_async_f(&_dispatch_main_q, Box::into_raw(Box::new(f)) as P, go) }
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
/// 소리를 맡은 스레드: 먼저 돌게 하고, 아주 작은 값은 0으로 본다. 그러지 않으면 계산이 느려진다
pub fn urgent() {
    unsafe {
        pthread_set_qos_class_self_np(0x21, 0);
        #[cfg(target_arch = "aarch64")]
        {
            let mut v: u64;
            std::arch::asm!("mrs {}, fpcr", out(reg) v);
            v |= 1 << 24;
            std::arch::asm!("msr fpcr, {}", in(reg) v);
        }
        #[cfg(target_arch = "x86_64")]
        {
            let mut v = 0u32;
            std::arch::asm!("stmxcsr [{}]", in(reg) &mut v);
            v |= 0x8040;
            std::arch::asm!("ldmxcsr [{}]", in(reg) &v);
        }
    }
}
/// 플러그인의 뒷정리를 기다리지 않는다. 끝낼 때 죽는 것이 많다
pub fn die(code: i32) -> ! {
    unsafe { _exit(code) }
}
/// 맨 앞에 있는 프로그램
pub fn front() -> u32 {
    pool(|| unsafe {
        let a = m!(m!(class(c"NSWorkspace"), "sharedWorkspace"), "frontmostApplication");
        if a.is_null() { 0 } else { m!(a, "processIdentifier", fn() -> i32) as u32 }
    })
}
/// 그 프로그램의 맨 앞 창
unsafe fn first_window(pid: u32) -> Option<isize> {
    let l = CGWindowListCopyWindowInfo(1 | 16, 0); // 화면에 있는 것만, 바탕 화면은 빼고
    if l.is_null() {
        return None;
    }
    let int = |d: P, k: P| {
        let v = m!(d, "objectForKey:", fn(P) -> P, k);
        if v.is_null() { -1 } else { m!(v, "longValue", fn() -> isize) }
    };
    let n = m!(l, "count", fn() -> usize);
    let r = (0..n).map(|i| m!(l, "objectAtIndex:", fn(usize) -> P, i)).find(|d| int(*d, kCGWindowOwnerPID) == pid as isize && int(*d, kCGWindowLayer) == 0).map(|d| int(d, kCGWindowNumber));
    CFRelease(l);
    r
}

// ---------- 플러그인 파일 ----------
unsafe fn open(path: &str) -> Result<P, String> {
    static ALL: Mutex<Option<HashMap<String, usize>>> = Mutex::new(None);
    if let Some(b) = lock(&ALL).get_or_insert_default().get(path) {
        return Ok(*b as P);
    }
    if !std::path::Path::new(path).exists() {
        return Err("File not found".into());
    }
    let url = CFURLCreateFromFileSystemRepresentation(null_mut(), path.as_ptr(), path.len() as isize, 1);
    let b = if url.is_null() { null_mut() } else { CFBundleCreate(null_mut(), url) };
    if b.is_null() {
        return Err("Not a plug-in".into());
    }
    let mut e = null_mut();
    if CFBundleLoadExecutableAndReturnError(b, &mut e) == 0 {
        let code = if e.is_null() { 0 } else { CFErrorGetCode(e) };
        return Err(match code {
            3585 if cfg!(target_arch = "aarch64") => "This plug-in is for Intel Macs only".into(),
            3585 => "This plug-in is not for Intel Macs".into(),
            _ => format!("Couldn't load (error {code})"),
        });
    }
    lock(&ALL).get_or_insert_default().insert(path.into(), b as usize);
    Ok(b)
}
unsafe fn sym(b: P, name: &CStr) -> P {
    let n = CFStringCreateWithCString(null_mut(), name.as_ptr(), 0x0800_0100);
    let f = CFBundleGetFunctionPointerForName(b, n);
    CFRelease(n);
    f
}
/// VST3 꾸러미의 공장. 한 꾸러미는 한 번만 연다
pub fn factory(path: &str) -> Result<P, String> {
    static ALL: Mutex<Option<HashMap<String, usize>>> = Mutex::new(None);
    if let Some(p) = lock(&ALL).get_or_insert_default().get(path) {
        return Ok(*p as P);
    }
    unsafe {
        let b = open(path)?;
        let (enter, get) = (sym(b, c"bundleEntry"), sym(b, c"GetPluginFactory"));
        if get.is_null() {
            return Err("Not a VST3 plug-in".into());
        }
        if !enter.is_null() && std::mem::transmute::<P, extern "C" fn(P) -> u8>(enter)(b) == 0 {
            return Err("Couldn't start".into());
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
    unsafe {
        let b = open(path)?;
        [c"VSTPluginMain", c"main_macho"].iter().map(|n| sym(b, n)).find(|p| !p.is_null()).ok_or("Not a VST plug-in".into())
    }
}

// ---------- 플러그인 화면을 담는 창 ----------
#[derive(Clone, Copy, PartialEq)]
pub struct Window(P);
static FITTING: AtomicBool = AtomicBool::new(false);
extern "C" fn will_resize(_: P, _: P, w: P, to: Point) -> Point { // 바라는 바깥 크기를 플러그인이 할 수 있는 크기로
    let me = Window(w);
    unsafe {
        let (f, c) = (rect(w, "frame"), me.content());
        let (dx, dy) = (f.w - c.0, f.h - c.1);
        let (x, y) = super::window_check(me, (to.x - dx).round() as i32, (to.y - dy).round() as i32);
        Point { x: x as f64 + dx, y: y as f64 + dy }
    }
}
extern "C" fn did_resize(_: P, _: P, note: P) {
    unsafe {
        let w = Window(m!(note, "object"));
        if !FITTING.load(SeqCst) { // 이쪽에서 맞춘 크기는 플러그인이 이미 안다
            let c = w.content();
            super::window_sized(w, c.0.round() as i32, c.1.round() as i32);
        }
    }
}
extern "C" fn will_close(_: P, _: P, note: P) {
    unsafe { super::window_closed(Window(m!(note, "object"))) }
}
/// 창의 소식을 듣는 것
unsafe fn ear() -> P {
    static ONE: Mutex<usize> = Mutex::new(0);
    let mut o = lock(&ONE);
    if *o == 0 {
        let c = objc_allocateClassPair(class(c"NSObject"), c"TonekoRackEar".as_ptr(), 0);
        class_addMethod(c, sel("windowWillResize:toSize:"), will_resize as *const c_void, c"{CGSize=dd}@:@{CGSize=dd}".as_ptr());
        class_addMethod(c, sel("windowDidResize:"), did_resize as *const c_void, c"v@:@".as_ptr());
        class_addMethod(c, sel("windowWillClose:"), will_close as *const c_void, c"v@:@".as_ptr());
        objc_registerClassPair(c);
        *o = m!(m!(c, "alloc"), "init") as usize;
    }
    *o as P
}
impl Window {
    pub fn new(title: &str) -> Window {
        unsafe {
            let r = Rect { x: 0.0, y: 0.0, w: 400.0, h: 300.0 };
            let w = m!(m!(class(c"NSWindow"), "alloc"), "initWithContentRect:styleMask:backing:defer:", fn(Rect, usize, usize, u8) -> P, r, 1 | 2 | 4, 2, 0);
            m!(w, "setReleasedWhenClosed:", fn(u8) -> P, 0);
            m!(w, "setTitle:", fn(P) -> P, text(title));
            m!(w, "setCollectionBehavior:", fn(usize) -> P, 1 << 1 | 1 << 8); // 지금 보는 데스크탑에, 전체 화면 위에도
            m!(w, "setDelegate:", fn(P) -> P, ear());
            Window(w)
        }
    }
    unsafe fn content(&self) -> (f64, f64) {
        let r = rect(m!(self.0, "contentView"), "frame");
        (r.w, r.h)
    }
    /// 플러그인이 화면을 넣을 곳
    pub fn area(&self) -> P {
        unsafe { m!(self.0, "contentView") }
    }
    /// 안쪽을 이 크기로. 왼쪽 위 모서리는 그대로 둔다
    pub fn fit(&self, w: i32, h: i32) {
        unsafe {
            let (f, c) = (rect(self.0, "frame"), self.content());
            let (w, h) = (w as f64, h as f64);
            if w < 1.0 || h < 1.0 || c == (w, h) {
                return;
            }
            let (nw, nh) = (w + f.w - c.0, h + f.h - c.1);
            let was = FITTING.swap(true, SeqCst);
            m!(self.0, "setFrame:display:", fn(Rect, u8) -> P, Rect { x: f.x, y: f.y + f.h - nh, w: nw, h: nh }, 1);
            FITTING.store(was, SeqCst);
            if m!(self.0, "isVisible", fn() -> u8) == 0 {
                m!(self.0, "center");
            }
        }
    }
    /// 끌어서 크기를 바꿀 수 있는지
    pub fn free(&self, can: bool) {
        unsafe { m!(self.0, "setStyleMask:", fn(usize) -> P, 1 | 2 | 4 | if can { 8 } else { 0 }) };
    }
    pub fn show(&self) {
        unsafe { m!(self.0, "center") };
        self.front();
    }
    pub fn front(&self) {
        unsafe {
            if m!(self.0, "isMiniaturized", fn() -> u8) != 0 {
                m!(self.0, "deminiaturize:", fn(P) -> P, null_mut());
            }
            m!(app(), "activateIgnoringOtherApps:", fn(u8) -> P, 1);
            m!(self.0, "makeKeyAndOrderFront:", fn(P) -> P, null_mut());
        }
    }
    pub fn close(&self) {
        unsafe {
            m!(self.0, "close"); // will_close가 불린다
            m!(self.0, "setDelegate:", fn(P) -> P, null_mut());
        }
    }
    /// 플레이어가 앞이면 그 위에 띄우고, 아니면 앞에 있는 프로그램(pid)의 창 바로 뒤로 보낸다
    pub fn float(&self, on: bool, pid: u32) {
        unsafe {
            m!(self.0, "setLevel:", fn(isize) -> P, if on { 3 } else { 0 });
            if let (false, Some(n)) = (on, first_window(pid)) {
                m!(self.0, "orderWindow:relativeTo:", fn(isize, isize) -> P, -1, n);
            }
        }
    }
}
