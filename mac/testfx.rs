//! 랙을 시험하려고 만든 작은 VST3 플러그인. 배포에는 넣지 않는다. rustc 하나로 만든다 (try-rack.sh)
//! 소리를 0.5배로 줄이고 100표본 늦춘다(지연도 100이라고 알린다). 창을 열면 스스로 배율을 0.25로 바꾸고, 창 크기를 320x200으로 바꿔 달라고 한다.
//! 처리한 묶음 수와 창의 일들을 TONEKO_TESTFX에 적힌 파일에 남긴다. 상태의 둘째 값이 1이면 소리를 처리하다가 죽는다.
#![allow(clippy::missing_safety_doc)]
use std::ffi::{c_char, c_void};
use std::io::Write;
use std::ptr::null_mut;

type P = *mut c_void;
type Id = [u8; 16];
const LATE: usize = 100;
const fn id(v: u128) -> Id {
    let b = v.to_be_bytes();
    if cfg!(windows) { [b[3], b[2], b[1], b[0], b[5], b[4], b[7], b[6], b[8], b[9], b[10], b[11], b[12], b[13], b[14], b[15]] } else { b }
}
const UNKNOWN: Id = id(0x00000000_0000_0000_C000_000000000046);
const FACTORY: Id = id(0x7A4D811C52114A1FAED9D2EE0B43BF9F);
const BASE: Id = id(0x22888DDB156E45AE8358B34808190625);
const COMPONENT: Id = id(0xE831FF31F2D54301928EBBEE25697802);
const PROCESSOR: Id = id(0x42043F99B7DA453CA569E79D9AAEC33D);
const CONTROLLER: Id = id(0xDCD7BBE37742448DA874AACC979C759E);
const VIEW: Id = id(0x5BC32507D06049EAA6151B522B755B29);
const ME: Id = id(0x544F4E454B4F544553544658_00000001);

fn note(s: &str) {
    if let Some(f) = std::env::var_os("TONEKO_TESTFX") {
        if let Ok(mut f) = std::fs::File::options().append(true).create(true).open(f) {
            let _ = f.write_all(format!("{s}\n").as_bytes()); // 두 스레드의 줄이 섞이지 않게 한 번에
        }
    }
}
macro_rules! ask {
    ($o:expr, $i:expr, fn($($t:ty),*) -> $r:ty $(, $a:expr)*) => {{
        let o: P = $o;
        let f: unsafe extern "C" fn(P $(, $t)*) -> $r = std::mem::transmute(*(*(o as *const *const *const ())).add($i));
        f(o $(, $a)*)
    }};
}
#[repr(transparent)]
struct Table<const N: usize>([*const (); N]);
unsafe impl<const N: usize> Sync for Table<N> {}

/// 소리와 화면이 한 객체다. 앞의 네 자리가 네 인터페이스
#[repr(C)]
struct Fx {
    faces: [*const (); 4],
    gain: f64,
    crash: bool,
    past: [[f32; LATE]; 2],
    at: usize,
    blocks: u32,
    handler: P,
    frame: P,
    child: P,
}
unsafe fn fx<'a>(me: P, face: usize) -> &'a mut Fx {
    &mut *((me as *mut *const ()).sub(face) as *mut Fx)
}
unsafe extern "C" fn one(_: P) -> u32 { 1 }
unsafe extern "C" fn zero(_: P) -> i32 { 0 }
unsafe extern "C" fn arg(_: P, _: P) -> i32 { 0 }
unsafe extern "C" fn no(_: P, _: P) -> i32 { 1 }
unsafe fn face(f: &mut Fx, what: &Id, to: *mut P) -> i32 {
    let i = match *what {
        UNKNOWN | BASE | COMPONENT => 0,
        PROCESSOR => 1,
        CONTROLLER => 2,
        VIEW => 3,
        _ => {
            *to = null_mut();
            return if cfg!(windows) { 0x80004002u32 as i32 } else { -1 };
        }
    };
    *to = &mut f.faces[i] as *mut _ as P;
    0
}
unsafe extern "C" fn qi<const N: usize>(me: P, what: *const Id, to: *mut P) -> i32 { face(fx(me, N), &*what, to) }

// 소리 (IComponent)
static T0: Table<14> = Table([qi::<0> as *const (), one as *const (), one as *const (), arg as *const (), zero as *const (), no as *const (), mode as *const (), buses as *const (), bus as *const (), no as *const (), on as *const (), active as *const (), set_state as *const (), get_state as *const ()]);
unsafe extern "C" fn mode(_: P, _: i32) -> i32 { 0 }
unsafe extern "C" fn buses(_: P, kind: i32, _: i32) -> i32 { (kind == 0) as i32 }
unsafe extern "C" fn bus(_: P, _: i32, _: i32, _: i32, to: *mut i32) -> i32 {
    *to.add(2) = 2;
    0
}
unsafe extern "C" fn on(_: P, _: i32, _: i32, _: i32, _: u8) -> i32 { 0 }
unsafe extern "C" fn active(_: P, _: u8) -> i32 { 0 }
unsafe extern "C" fn set_state(me: P, s: P) -> i32 {
    let (f, mut v) = (fx(me, 0), [0f64; 2]);
    let mut n = 0i32;
    ask!(s, 3, fn(P, i32, *mut i32) -> i32, v.as_mut_ptr() as P, 16, &mut n);
    if n == 16 {
        (f.gain, f.crash) = (v[0], v[1] == 1.0);
        note(&format!("state {} {}", v[0], v[1]));
    }
    0
}
unsafe extern "C" fn get_state(me: P, s: P) -> i32 {
    let f = fx(me, 0);
    let mut v = [f.gain, f.crash as i32 as f64];
    ask!(s, 4, fn(P, i32, *mut i32) -> i32, v.as_mut_ptr() as P, 16, null_mut())
}

// 처리 (IAudioProcessor)
static T1: Table<11> = Table([qi::<1> as *const (), one as *const (), one as *const (), arrange as *const (), arranged as *const (), size as *const (), late as *const (), arg as *const (), active as *const (), process as *const (), zero as *const ()]);
unsafe extern "C" fn arrange(_: P, _: P, _: i32, _: P, _: i32) -> i32 { 0 }
unsafe extern "C" fn arranged(_: P, _: i32, _: i32, to: *mut u64) -> i32 {
    *to = 3;
    0
}
unsafe extern "C" fn size(_: P, s: i32) -> i32 { (s != 0) as i32 }
unsafe extern "C" fn late(_: P) -> u32 { LATE as u32 }
#[repr(C)]
struct Bus {
    n: i32,
    silent: u64,
    p: *const *mut f32,
}
#[repr(C)]
struct Data {
    head: [i32; 5],
    a: *const Bus,
    b: *const Bus,
    give: P,
}
unsafe extern "C" fn process(me: P, d: *const Data) -> i32 {
    let (f, d) = (fx(me, 1), &*d);
    if f.crash {
        std::ptr::write_volatile(std::hint::black_box(8) as *mut i32, 1);
    }
    if !d.give.is_null() {
        for i in 0..ask!(d.give, 3, fn() -> i32) {
            let q = ask!(d.give, 4, fn(i32) -> P, i);
            let (mut at, mut v) = (0, 0f64);
            if ask!(q, 3, fn() -> u32) == 0 && ask!(q, 5, fn(i32, *mut i32, *mut f64) -> i32, ask!(q, 4, fn() -> i32) - 1, &mut at, &mut v) == 0 {
                f.gain = v;
                note(&format!("gain {v}"));
            }
        }
    }
    for i in 0..d.head[2] as usize {
        for c in 0..2 {
            let x = *(*(*d.a).p.add(c)).add(i);
            *(*(*d.b).p.add(c)).add(i) = std::mem::replace(&mut f.past[c][f.at], x) * f.gain as f32;
        }
        f.at = (f.at + 1) % LATE;
    }
    f.blocks += 1;
    if f.blocks % 50 == 0 {
        note(&format!("blocks {}", f.blocks));
    }
    0
}

// 화면 쪽 (IEditController)
static T2: Table<18> = Table([qi::<2> as *const (), one as *const (), one as *const (), arg as *const (), zero as *const (), arg as *const (), arg as *const (), arg as *const (), one as *const (), no as *const (), no as *const (), no as *const (), plain as *const (), plain as *const (), get as *const (), put as *const (), handler as *const (), view as *const ()]);
unsafe extern "C" fn plain(_: P, _: u32, v: f64) -> f64 { v }
unsafe extern "C" fn get(me: P, _: u32) -> f64 { fx(me, 2).gain }
unsafe extern "C" fn put(_: P, _: u32, _: f64) -> i32 { 0 }
unsafe extern "C" fn handler(me: P, h: P) -> i32 {
    fx(me, 2).handler = h;
    0
}
unsafe extern "C" fn view(me: P, _: *const c_char) -> P { &mut fx(me, 2).faces[3] as *mut _ as P }

// 창 (IPlugView)
static T3: Table<15> = Table([qi::<3> as *const (), one as *const (), one as *const (), kind as *const (), attached as *const (), removed as *const (), no as *const (), no as *const (), no as *const (), view_size as *const (), sized as *const (), arg as *const (), frame as *const (), zero as *const (), check as *const ()]);
unsafe extern "C" fn kind(_: P, k: *const c_char) -> i32 { (std::ffi::CStr::from_ptr(k).to_bytes() != if cfg!(windows) { &b"HWND"[..] } else { b"NSView" }) as i32 }
unsafe extern "C" fn attached(me: P, up: P, _: *const c_char) -> i32 {
    let f = fx(me, 3);
    f.child = child::make(up);
    note("attached");
    if !f.handler.is_null() {
        ask!(f.handler, 3, fn(u32) -> i32, 0);
        ask!(f.handler, 4, fn(u32, f64) -> i32, 0, 0.25);
        ask!(f.handler, 5, fn(u32) -> i32, 0);
    }
    if !f.frame.is_null() {
        ask!(f.frame, 3, fn(P, *mut [i32; 4]) -> i32, me, &mut [0, 0, 320, 200]);
    }
    0
}
unsafe extern "C" fn removed(me: P) -> i32 {
    child::end(fx(me, 3).child);
    note("removed");
    0
}
unsafe extern "C" fn view_size(me: P, r: *mut [i32; 4]) -> i32 {
    *r = if fx(me, 3).child.is_null() { [0, 0, 300, 150] } else { [0, 0, 320, 200] };
    0
}
unsafe extern "C" fn sized(me: P, r: *const [i32; 4]) -> i32 {
    note(&format!("size {} x {}", (*r)[2] - (*r)[0], (*r)[3] - (*r)[1]));
    child::size(fx(me, 3).child, (*r)[2] - (*r)[0], (*r)[3] - (*r)[1]);
    0
}
unsafe extern "C" fn frame(me: P, f: P) -> i32 {
    fx(me, 3).frame = f;
    0
}
unsafe extern "C" fn check(_: P, r: *mut [i32; 4]) -> i32 { // 폭은 200에서 600까지
    let w = ((*r)[2] - (*r)[0]).clamp(200, 600);
    (*r)[2] = (*r)[0] + w;
    0
}

// 공장
static FT: Table<7> = Table([f_qi as *const (), one as *const (), one as *const (), f_info as *const (), one as *const (), f_class as *const (), f_make as *const ()]);
struct Shared(*const Table<7>);
unsafe impl Sync for Shared {}
static MAKER: Shared = Shared(&FT);
unsafe extern "C" fn f_qi(me: P, what: *const Id, to: *mut P) -> i32 {
    let ok = matches!(*what, UNKNOWN | BASE | FACTORY);
    *to = if ok { me } else { null_mut() };
    if ok { 0 } else { -1 }
}
unsafe fn text(to: *mut u8, s: &str) {
    std::ptr::copy_nonoverlapping(s.as_ptr(), to, s.len());
}
unsafe extern "C" fn f_info(_: P, to: *mut u8) -> i32 {
    text(to, "senjou");
    0
}
unsafe extern "C" fn f_class(_: P, _: i32, to: *mut u8) -> i32 {
    std::ptr::copy_nonoverlapping(ME.as_ptr(), to, 16);
    *(to.add(16) as *mut i32) = i32::MAX;
    text(to.add(20), "Audio Module Class");
    text(to.add(52), "Toneko Test");
    0
}
unsafe extern "C" fn f_make(_: P, class: *const Id, what: *const Id, to: *mut P) -> i32 {
    if *class != ME {
        return 1;
    }
    let f = Box::leak(Box::new(Fx { faces: [&T0 as *const _ as *const (), &T1 as *const _ as *const (), &T2 as *const _ as *const (), &T3 as *const _ as *const ()], gain: 0.5, crash: false, past: [[0.0; LATE]; 2], at: 0, blocks: 0, handler: null_mut(), frame: null_mut(), child: null_mut() }));
    face(f, &*what, to)
}
#[no_mangle]
pub extern "C" fn GetPluginFactory() -> P { &MAKER as *const Shared as P }
#[no_mangle]
pub extern "C" fn bundleEntry(b: P) -> u8 {
    note(if b.is_null() { "no bundle" } else { "entered" });
    1
}
#[no_mangle]
pub extern "C" fn bundleExit() -> u8 { 1 }

/// 창 안에 넣는 빨간 네모
#[cfg(target_os = "macos")]
mod child {
    use super::*;
    #[repr(C)]
    #[derive(Clone, Copy)]
    struct Rect([f64; 4]);
    #[link(name = "AppKit", kind = "framework")]
    #[link(name = "CoreGraphics", kind = "framework")]
    #[link(name = "objc")]
    extern "C" {
        fn objc_msgSend();
        fn objc_getClass(n: *const c_char) -> P;
        fn sel_registerName(n: *const c_char) -> P;
        fn CGColorCreateGenericRGB(r: f64, g: f64, b: f64, a: f64) -> P;
    }
    macro_rules! m {
        ($o:expr, $s:expr, fn($($t:ty),*) -> $r:ty $(, $a:expr)*) => {{
            let f: unsafe extern "C" fn(P, P $(, $t)*) -> $r = std::mem::transmute(objc_msgSend as *const c_void);
            f($o, sel_registerName($s.as_ptr()) $(, $a)*)
        }};
    }
    pub unsafe fn make(up: P) -> P {
        let v = m!(m!(objc_getClass(c"NSView".as_ptr()), c"alloc", fn() -> P), c"initWithFrame:", fn(Rect) -> P, Rect([0.0, 0.0, 300.0, 150.0]));
        m!(v, c"setWantsLayer:", fn(u8) -> P, 1);
        m!(m!(v, c"layer", fn() -> P), c"setBackgroundColor:", fn(P) -> P, CGColorCreateGenericRGB(1.0, 0.0, 0.0, 1.0));
        m!(up, c"addSubview:", fn(P) -> P, v);
        v
    }
    pub unsafe fn size(v: P, w: i32, h: i32) {
        m!(v, c"setFrame:", fn(Rect) -> P, Rect([0.0, 0.0, w as f64, h as f64]));
    }
    pub unsafe fn end(v: P) {
        m!(v, c"removeFromSuperview", fn() -> P);
    }
}
#[cfg(not(target_os = "macos"))]
mod child {
    use super::P;
    pub unsafe fn make(up: P) -> P { up }
    pub unsafe fn size(_: P, _: i32, _: i32) {}
    pub unsafe fn end(_: P) {}
}
