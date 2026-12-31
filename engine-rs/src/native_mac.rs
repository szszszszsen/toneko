//! 맥의 소리 출력. native.rs(Windows)와 같은 이름의 함수들을 내놓는다. 장치는 Core Audio(AUHAL)로 다루고, 소리는 sound.rs가 채운다.
//! 장치는 맥이 도는 샘플레이트 그대로 쓰고, 다른 곡은 엔진이 거기에 맞춰 바꾼다.
#![allow(non_upper_case_globals)]
use crate::sound::Sound;
use crate::util::lock;
use std::ffi::{c_char, c_void};
use std::ptr::{null, null_mut};
use std::sync::atomic::{AtomicU64, Ordering::Relaxed};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};

type P = *mut c_void;
#[repr(C)]
struct Address {
    selector: u32,
    scope: u32,
    element: u32,
}
#[repr(C)]
struct Component {
    kind: u32,
    sub: u32,
    maker: u32,
    flags: u32,
    mask: u32,
}
#[repr(C)]
struct Format {
    rate: f64,
    id: u32,
    flags: u32,
    packet: u32,
    frames: u32,
    frame: u32,
    channels: u32,
    bits: u32,
    reserved: u32,
}
#[repr(C)]
struct Stamp {
    sample: f64,
    host: u64,
    scalar: f64,
    word: u64,
    smpte: [u32; 6],
    flags: u32,
    reserved: u32,
}
#[repr(C)]
struct Buffer {
    channels: u32,
    size: u32,
    data: P,
}
#[repr(C)]
struct Buffers {
    count: u32,
    first: Buffer,
}
type Render = extern "C" fn(P, *mut u32, *const Stamp, u32, u32, *mut Buffers) -> i32;
#[repr(C)]
struct Callback {
    f: Render,
    me: P,
}
#[link(name = "CoreAudio", kind = "framework")]
extern "C" {
    fn AudioObjectGetPropertyDataSize(o: u32, a: *const Address, qn: u32, q: *const c_void, size: *mut u32) -> i32;
    fn AudioObjectGetPropertyData(o: u32, a: *const Address, qn: u32, q: *const c_void, size: *mut u32, data: P) -> i32;
}
#[link(name = "AudioToolbox", kind = "framework")]
extern "C" {
    fn AudioComponentFindNext(c: P, d: *const Component) -> P;
    fn AudioComponentInstanceNew(c: P, out: *mut P) -> i32;
    fn AudioComponentInstanceDispose(u: P) -> i32;
    fn AudioUnitSetProperty(u: P, id: u32, scope: u32, element: u32, data: *const c_void, size: u32) -> i32;
    fn AudioUnitInitialize(u: P) -> i32;
    fn AudioUnitUninitialize(u: P) -> i32;
    fn AudioOutputUnitStart(u: P) -> i32;
    fn AudioOutputUnitStop(u: P) -> i32;
}
#[link(name = "CoreFoundation", kind = "framework")]
extern "C" {
    fn CFStringGetCString(s: P, to: *mut c_char, cap: isize, encoding: u32) -> u8;
    fn CFRelease(o: P);
}
extern "C" {
    fn mach_absolute_time() -> u64;
    fn mach_timebase_info(i: *mut [u32; 2]) -> i32;
}

const fn code(s: &[u8; 4]) -> u32 {
    u32::from_be_bytes(*s)
}
const SYSTEM: u32 = 1;
const ANY: u32 = code(b"glob");
const OUT: u32 = code(b"outp");

/// 장치의 값들. 없으면 빈 목록
fn read<T: Copy + Default>(o: u32, selector: &[u8; 4], scope: u32) -> Vec<T> {
    let a = Address { selector: code(selector), scope, element: 0 };
    let mut size = 0;
    unsafe {
        if AudioObjectGetPropertyDataSize(o, &a, 0, null(), &mut size) != 0 {
            return vec![];
        }
        let mut v = vec![T::default(); size as usize / size_of::<T>()];
        if v.is_empty() || AudioObjectGetPropertyData(o, &a, 0, null(), &mut size, v.as_mut_ptr() as P) != 0 {
            return vec![];
        }
        v.truncate(size as usize / size_of::<T>());
        v
    }
}
fn text(o: u32, selector: &[u8; 4]) -> String {
    let Some(s) = read::<usize>(o, selector, ANY).first().map(|p| *p as P).filter(|p| !p.is_null()) else { return String::new() };
    let mut b = [0u8; 1024];
    unsafe {
        let ok = CFStringGetCString(s, b.as_mut_ptr() as *mut c_char, b.len() as isize, 0x0800_0100) != 0;
        CFRelease(s);
        if !ok {
            return String::new();
        }
    }
    String::from_utf8_lossy(&b[..b.iter().position(|c| *c == 0).unwrap_or(0)]).into_owned()
}
fn outputs() -> Vec<u32> {
    read::<u32>(SYSTEM, b"dev#", ANY).into_iter().filter(|d| !read::<u32>(*d, b"stm#", OUT).is_empty()).collect()
}
/// id가 비었으면 맥의 기본 출력
fn find(id: &str) -> Result<u32, String> {
    let d = if id.is_empty() { read::<u32>(SYSTEM, b"dOut", ANY).first().copied().filter(|d| *d != 0) } else { outputs().into_iter().find(|d| text(*d, b"uid ") == id) };
    d.ok_or_else(|| "No output device was found.".into())
}
fn rate_of(d: u32) -> u32 {
    read::<f64>(d, b"nsrt", ANY).first().map_or(0, |r| r.round() as u32)
}
/// 장치에 넘긴 소리가 들리기까지 더 걸리는 프레임 수
fn latency(d: u32) -> u32 {
    let n = |o: u32, k: &[u8; 4], scope: u32| read::<u32>(o, k, scope).first().copied().unwrap_or(0);
    n(d, b"ltnc", OUT) + n(d, b"saft", OUT) + read::<u32>(d, b"stm#", OUT).first().map_or(0, |s| n(*s, b"ltnc", ANY))
}
fn check(what: &str, r: i32) -> Result<(), String> {
    if r == 0 { Ok(()) } else { Err(format!("Audio device error {r} ({what}).")) }
}

/// (id, 이름)들
pub fn wasapi_list() -> Result<Vec<(String, String)>, String> {
    Ok(outputs().into_iter().map(|d| (text(d, b"uid "), text(d, b"lnam"))).filter(|p| !p.0.is_empty()).collect())
}
pub fn asio_drivers() -> Result<Vec<String>, String> {
    Ok(vec![])
}
pub fn asio_channels(_: &str) -> Result<Vec<String>, String> {
    Ok(vec![])
}
pub fn default_id() -> Result<String, String> {
    Ok(find("").map(|d| text(d, b"uid ")).unwrap_or_default())
}

#[derive(Clone, Copy, PartialEq)]
#[allow(dead_code)]
pub enum Kind {
    Shared = 0,
    Exclusive = 1,
    Asio = 2,
}
/// 이 샘플레이트들의 곡을 틀 때 장치가 돌 샘플레이트들
pub fn pick(_: Kind, name: &str, rates: &[u32]) -> Result<Vec<u32>, String> {
    match rate_of(find(name)?) {
        0 => Err("The device has no usable sample rate.".into()),
        r => Ok(vec![r; rates.len()]),
    }
}

/// 소리를 가져가는 스레드와 함께 쓰는 것
struct Shared {
    sound: Sound,
    late: f64,             // 장치에 넘긴 소리가 들리기까지 더 걸리는 시간(초)
    tick: f64,             // 맥 시계 한 눈금의 길이(초)
    called: AtomicU64,     // 마지막으로 소리를 가져간 때(f64 초의 비트)
}
struct Open {
    unit: P,
    device: u32,
    all: Arc<Shared>,
    raw: *const Shared,
    bad: Mutex<(Instant, Option<String>)>,
}
extern "C" fn render(me: P, _: *mut u32, at: *const Stamp, _: u32, frames: u32, to: *mut Buffers) -> i32 {
    let _ = std::panic::catch_unwind(|| unsafe {
        let (s, b) = (&*(me as *const Shared), &(*to).first);
        let n = (frames as usize).min(b.size as usize / 8);
        if b.data.is_null() || n == 0 {
            return;
        }
        let out = std::slice::from_raw_parts_mut(b.data as *mut f32, n * 2);
        let (now, sent) = (s.sound.now(), s.sound.sent());
        s.called.store(now.to_bits(), Relaxed);
        s.sound.asked(n);
        s.sound.fill(out);
        out.iter_mut().filter(|v| !v.is_finite()).for_each(|v| *v = 0.0); // 깨진 음원의 값을 장치에 주지 않는다
        let wait = if (*at).flags & 2 != 0 { (*at).host.wrapping_sub(mach_absolute_time()) as i64 as f64 * s.tick } else { 0.0 }; // 이 소리의 첫 프레임이 나갈 때까지
        s.sound.snap(sent as f64, now + wait.clamp(0.0, 1.0) + s.late);
    });
    0
}
impl Drop for Open {
    fn drop(&mut self) {
        unsafe {
            if !self.unit.is_null() {
                AudioOutputUnitStop(self.unit);
                AudioUnitUninitialize(self.unit);
                AudioComponentInstanceDispose(self.unit);
            }
            drop(Arc::from_raw(self.raw)); // 이제 소리를 가져가는 스레드가 없다
        }
    }
}
impl Open {
    fn start(&mut self) -> Result<(), String> {
        unsafe {
            let what = Component { kind: code(b"auou"), sub: code(b"ahal"), maker: code(b"appl"), flags: 0, mask: 0 };
            let c = AudioComponentFindNext(null_mut(), &what);
            if c.is_null() {
                return Err("The Mac sound output is missing.".into());
            }
            let mut u = null_mut();
            check("new", AudioComponentInstanceNew(c, &mut u))?;
            self.unit = u;
        }
        let set = |id: u32, scope: u32, data: *const c_void, size: usize| unsafe { AudioUnitSetProperty(self.unit, id, scope, 0, data, size as u32) };
        let f = Format { rate: self.all.sound.rate as f64, id: code(b"lpcm"), flags: 1 | 8, packet: 8, frames: 1, frame: 8, channels: 2, bits: 32, reserved: 0 };
        let call = Callback { f: render, me: self.raw as P };
        check("device", set(2000, 0, &self.device as *const u32 as *const c_void, 4))?;
        check("format", set(8, 1, &f as *const Format as *const c_void, size_of::<Format>()))?;
        check("callback", set(23, 1, &call as *const Callback as *const c_void, size_of::<Callback>()))?;
        unsafe {
            check("initialize", AudioUnitInitialize(self.unit))?;
            check("start", AudioOutputUnitStart(self.unit))
        }
    }
    /// 장치가 사라졌거나, 멈췄거나, 샘플레이트가 바뀌었는지
    fn look(&self) -> Option<String> {
        let mut b = lock(&self.bad);
        if b.1.is_none() && b.0.elapsed() > Duration::from_millis(500) {
            b.0 = Instant::now();
            let quiet = self.all.sound.now() - f64::from_bits(self.all.called.load(Relaxed));
            b.1 = if read::<u32>(self.device, b"livn", ANY).first() != Some(&1) {
                Some("The device was disconnected.".into())
            } else if rate_of(self.device) != self.all.sound.rate {
                Some("The sample rate of the device was changed.".into())
            } else if quiet > 5.0 {
                Some("The device stopped responding.".into())
            } else {
                None
            };
        }
        b.1.clone()
    }
}

/// 열린 출력부 하나. close()한 뒤에는 쓰지 않는다
#[derive(Clone, Copy)]
pub struct Out {
    h: *const Open,
    pub rate: u32,
}
unsafe impl Send for Out {}
unsafe impl Sync for Out {}
impl Out {
    pub fn open(_: Kind, name: &str, _: i32, rate: u32) -> Result<Out, String> {
        let device = find(name)?;
        let mut base = [0u32; 2];
        unsafe { mach_timebase_info(&mut base) };
        let all = Arc::new(Shared { sound: Sound::new(rate), late: latency(device) as f64 / rate as f64, tick: base[0] as f64 / base[1].max(1) as f64 / 1e9, called: AtomicU64::new(0) });
        let raw = Arc::into_raw(all.clone());
        let mut o = Box::new(Open { unit: null_mut(), device, all, raw, bad: Mutex::new((Instant::now(), None)) });
        o.start()?;
        Ok(Out { h: Box::into_raw(o), rate })
    }
    fn at(&self) -> &Open {
        unsafe { &*self.h }
    }
    fn s(&self) -> &Sound {
        &self.at().all.sound
    }
    pub fn heard(&self) -> f64 { self.s().heard() }
    pub fn written(&self) -> f64 { self.s().written() }
    pub fn taken(&self) -> f64 { self.s().taken() }
    pub fn quiet(&self) -> bool { self.s().quiet() }
    pub fn error(&self) -> Option<String> { self.at().look() }
    pub fn took(&self) -> f64 { self.s().took() }
    pub fn format(&self) -> String { "float".into() }
    pub fn cuts(&self) -> String { self.s().cuts() }
    pub fn shape(&self, s: &str) { self.s().shape(s) }
    pub fn volume(&self, v: f64, now: bool) { self.s().volume(v, now) }
    pub fn play(&self, fade: bool) { self.s().play(fade) }
    pub fn resume(&self) { self.s().resume() }
    pub fn pause(&self) { self.s().pause() }
    pub fn flush(&self) { self.s().flush() }
    pub fn close(&self) { drop(unsafe { Box::from_raw(self.h as *mut Open) }) }
    pub fn write(&self, a: &[f32]) -> usize { self.s().write(a) }
}

pub mod rack {
    pub use crate::ahead::{arm, close, culprit, hung, lend, lent, open};
}
