//! 옛 VST(2.4) 플러그인 하나. vst.cs의 Vst2와 같은 차례로 부른다. 규격에 정해진 자리와 번호만 쓴다.
use super::com::{text, P};
use super::sys::{self, Window};
use super::{lock, on_audio, pack, still, unpack, Base, Fx, Pair, MAX};
use std::cell::{Cell, UnsafeCell};
use std::collections::HashMap;
use std::ffi::{c_char, CStr};
use std::ptr::null_mut;
use std::sync::atomic::{AtomicBool, AtomicI32, AtomicI64, AtomicUsize, Ordering::SeqCst};
use std::sync::Mutex;

type Master = unsafe extern "C" fn(P, i32, i32, isize, P, f32) -> isize;
type Start = unsafe extern "C" fn(Master) -> P;
type Run = unsafe extern "C" fn(P, *mut *mut f32, *mut *mut f32, i32);

/// VstTimeInfo
#[repr(C)]
struct Times {
    v: [f64; 8],
    signature: [i32; 2],
    smpte: [i32; 2],
    next: i32,
    flags: i32,
}
pub struct Vst2 {
    base: Base,
    fx: P,
    n: [usize; 2],
    lines: UnsafeCell<[Vec<*mut f32>; 2]>,
    times: UnsafeCell<Times>,
    on: Cell<bool>,
    rate: Cell<f64>,
    time: AtomicI64,
    moved: AtomicBool,
}
unsafe impl Send for Vst2 {}
unsafe impl Sync for Vst2 {}

static ALL: Mutex<Option<HashMap<usize, usize>>> = Mutex::new(None); // 플러그인의 번지 -> Vst2
static MAKING: AtomicUsize = AtomicUsize::new(0); // 여는 중인 Vst2
static SHELL: AtomicI32 = AtomicI32::new(0); // 한 파일에 여럿 들었을 때 열 것의 번호

unsafe fn at<T: Copy>(fx: P, off: usize) -> T {
    *((fx as *const u8).add(off) as *const T)
}
unsafe fn tell(fx: P, op: i32, i: i32, v: isize, p: P, f: f32) -> isize {
    at::<Master>(fx, 8)(fx, op, i, v, p, f)
}
unsafe fn put(p: P, s: &str) -> isize {
    if !p.is_null() {
        std::ptr::copy_nonoverlapping(s.as_ptr(), p as *mut u8, s.len());
        *(p as *mut u8).add(s.len()) = 0;
    }
    1
}
unsafe extern "C" fn called(e: P, op: i32, i: i32, v: isize, p: P, _: f32) -> isize {
    let k = lock(&ALL).as_ref().and_then(|a| a.get(&(e as usize)).copied()).unwrap_or(MAKING.load(SeqCst));
    let me = (k as *const Vst2).as_ref();
    match (op, me) {
        (0 | 42 | 44, Some(m)) => m.base.dirty.store(true, SeqCst),
        (1, _) => return 2400,
        (2, _) => return SHELL.load(SeqCst) as isize,
        (7, Some(m)) => {
            let (t, time, rate) = (m.times.get(), m.time.load(SeqCst) as f64, m.rate.get());
            let beats = time / rate.max(1.0) * 2.0;
            (*t).v = [time, rate, super::born().elapsed().as_nanos() as f64, beats, 120.0, (beats / 4.0).floor() * 4.0, 0.0, 0.0];
            (*t).signature = [4, 4];
            (*t).flags = 1 << 1 | 1 << 8 | 1 << 9 | 1 << 10 | 1 << 11 | 1 << 13;
            return t as isize;
        }
        (13, m) => {
            if let Some(m) = m {
                m.moved.store(true, SeqCst);
            }
            return 1;
        }
        (15, Some(m)) => {
            if let Some(w) = m.base.window.get() {
                w.fit(i, v as i32);
                return 1;
            }
        }
        (16, m) => return m.map_or(48000, |m| m.rate.get() as isize),
        (17, _) => return MAX as isize,
        (23, _) => return if on_audio() { 2 } else { 1 },
        (24 | 38, _) => return 1,
        (32, _) => return put(p, "senjou"),
        (33, _) => return put(p, "Toneko"),
        (34, _) => return 1000,
        (37, _) if !p.is_null() => return [&b"sendVstTimeInfo"[..], b"sizeWindow", b"shellCategory", b"startStopProcess", b"supplyIdle"].contains(&CStr::from_ptr(p as *const c_char).to_bytes()) as isize,
        _ => {}
    }
    0
}
unsafe fn create(path: &str, id: i32) -> Result<P, String> {
    let f: Start = std::mem::transmute(sys::entry2(path)?);
    SHELL.store(id, SeqCst);
    let e = f(called);
    if e.is_null() || at::<i32>(e, 0) != 0x56737450 { Err("Couldn't start".into()) } else { Ok(e) }
}

impl Vst2 {
    fn blank(base: Base) -> &'static mut Vst2 { // 플러그인이 언제든 이쪽을 부를 수 있어, 자리를 옮기거나 치우지 않는다
        let times = Times { v: [0.0; 8], signature: [4, 4], smpte: [0; 2], next: 0, flags: 0 };
        Box::leak(Box::new(Vst2 { base, fx: null_mut(), n: [0; 2], lines: UnsafeCell::default(), times: UnsafeCell::new(times), on: Cell::new(false), rate: Cell::new(48000.0), time: AtomicI64::new(0), moved: AtomicBool::new(false) }))
    }
    pub fn load(base: Base, path: &str, uid: &str) -> Result<&'static Vst2, String> {
        let me = Vst2::blank(base);
        MAKING.store(me as *const Vst2 as usize, SeqCst);
        let r = unsafe { me.begin(path, uid.parse().unwrap_or(0)) };
        MAKING.store(0, SeqCst);
        SHELL.store(0, SeqCst);
        r.map(|_| &*me)
    }
    unsafe fn begin(&mut self, path: &str, id: i32) -> Result<(), String> {
        let fx = create(path, id)?;
        self.fx = fx;
        lock(&ALL).get_or_insert_default().insert(fx as usize, self as *const Vst2 as usize);
        let flags = self.flags();
        if flags & 16 == 0 || at::<usize>(fx, 120) == 0 {
            return Err("This plug-in is too old".into());
        }
        self.tell(0, 0, 0, null_mut(), 0.0);
        self.n = [at::<i32>(fx, 48).max(0) as usize, at::<i32>(fx, 52).max(0) as usize];
        if flags & 256 != 0 || self.n.iter().any(|n| !(1..=128).contains(n)) {
            return Err("Not an audio effect".into());
        }
        *self.lines.get() = [vec![still(0); self.n[0].max(2)], vec![still(1); self.n[1].max(2)]];
        Ok(())
    }
    fn flags(&self) -> i32 {
        unsafe { at(self.fx, 56) }
    }
    fn tell(&self, op: i32, i: i32, v: isize, p: P, f: f32) -> isize {
        unsafe { tell(self.fx, op, i, v, p, f) }
    }
    fn go(&self) {
        self.tell(12, 0, 1, null_mut(), 0.0);
        self.tell(71, 0, 0, null_mut(), 0.0);
        self.on.set(true);
        self.base.latency.store(unsafe { at::<i32>(self.fx, 80) }.max(0), SeqCst);
    }
    fn halt(&self) {
        if self.on.replace(false) {
            self.tell(72, 0, 0, null_mut(), 0.0);
            self.tell(12, 0, 0, null_mut(), 0.0);
        }
    }
    /// 화면의 크기
    fn size(&self) -> Option<(i32, i32)> {
        let mut r: *const [i16; 4] = std::ptr::null(); // 위, 왼쪽, 아래, 오른쪽
        self.tell(13, 0, 0, &mut r as *mut _ as P, 0.0);
        unsafe { r.as_ref() }.map(|r| (r[3] as i32 - r[1] as i32, r[2] as i32 - r[0] as i32)).filter(|s| s.0 > 0 && s.1 > 0)
    }
    pub fn scan(path: &str, found: &mut dyn FnMut(&str, &str, &str, bool)) -> Result<(), String> {
        let me = Vst2::blank(Base::new(0, ""));
        MAKING.store(me as *const Vst2 as usize, SeqCst);
        me.fx = unsafe { create(path, 0)? };
        let say = |op: i32| {
            let mut b = [0u8; 1024];
            let r = me.tell(op, 0, 0, b.as_mut_ptr() as P, 0.0);
            (r, text(&b[..256]))
        };
        me.tell(0, 0, 0, null_mut(), 0.0);
        let by = say(47).1;
        if me.tell(35, 0, 0, null_mut(), 0.0) == 10 {
            loop {
                let (id, name) = say(70);
                if id as i32 == 0 {
                    break;
                }
                found(&(id as i32).to_string(), &name, &by, true);
            }
        } else {
            let file = std::path::Path::new(path).file_stem().map_or(String::new(), |s| s.to_string_lossy().into_owned());
            let name = [say(45).1, say(48).1, file].into_iter().find(|s| !s.is_empty()).unwrap_or_default();
            found("0", &name, &by, me.flags() & 256 == 0 && unsafe { at::<i32>(me.fx, 48) } > 0);
        }
        Ok(())
    }
}

impl Fx for Vst2 {
    fn base(&self) -> &Base {
        &self.base
    }
    fn setup(&self, rate: f64) -> Result<(), String> {
        self.halt();
        self.rate.set(rate);
        self.tell(10, 0, 0, null_mut(), rate as f32);
        self.tell(11, 0, MAX as isize, null_mut(), 0.0);
        self.go();
        Ok(())
    }
    unsafe fn process(&self, a: Pair, b: Pair, n: usize) {
        if self.n[0] == 1 {
            for i in 0..n {
                *a[0].add(i) = (*a[0].add(i) + *a[1].add(i)) / 2.0;
            }
        }
        let [ins, outs] = &mut *self.lines.get();
        ins[..2].copy_from_slice(&a);
        outs[..2].copy_from_slice(&b);
        at::<Run>(self.fx, 120)(self.fx, ins.as_mut_ptr(), outs.as_mut_ptr(), n as i32);
        self.time.fetch_add(n as i64, SeqCst);
        if self.n[1] == 1 {
            std::ptr::copy_nonoverlapping(b[0], b[1], n);
        }
    }
    fn has_editor(&self) -> bool {
        self.flags() & 1 != 0
    }
    fn open(&self, w: Window) -> bool {
        if let Some((x, y)) = self.size() {
            w.fit(x, y);
        }
        w.free(false);
        self.base.window.set(Some(w));
        self.tell(14, 0, 0, w.area(), 0.0);
        if let Some((x, y)) = self.size() {
            w.fit(x, y);
        }
        true
    }
    fn shut(&self) {
        if self.base.window.take().is_some() {
            self.tell(15, 0, 0, null_mut(), 0.0);
        }
    }
    fn tick(&self) {
        if self.base.window.get().is_some() {
            self.tell(19, 0, 0, null_mut(), 0.0);
        }
        if self.moved.swap(false, SeqCst) {
            self.base.dirty.store(true, SeqCst);
            super::locked(|| {
                self.halt();
                self.go();
            });
        }
    }
    fn save(&self) -> Option<Vec<u8>> {
        unsafe {
            if self.flags() & 32 != 0 {
                let mut p: *const u8 = std::ptr::null();
                let n = self.tell(23, 0, 0, &mut p as *mut _ as P, 0.0);
                return (n > 0 && !p.is_null()).then(|| pack(2, &[std::slice::from_raw_parts(p, n as usize)]));
            }
            let get: unsafe extern "C" fn(P, i32) -> f32 = at(self.fx, 32);
            let v: Vec<u8> = (0..at::<i32>(self.fx, 44)).flat_map(|i| get(self.fx, i).to_le_bytes()).collect();
            Some(pack(1, &[&v]))
        }
    }
    fn restore(&self, b: &[u8]) {
        let Some((kind, p)) = unpack(b) else { return };
        let Some(p) = p.first() else { return };
        if kind == 2 {
            self.tell(24, 0, p.len() as isize, p.as_ptr() as P, 0.0);
        } else if kind == 1 {
            unsafe {
                let set: unsafe extern "C" fn(P, i32, f32) = at(self.fx, 24);
                for (i, v) in p.chunks_exact(4).take(at::<i32>(self.fx, 44).max(0) as usize).enumerate() {
                    set(self.fx, i as i32, f32::from_le_bytes(v.try_into().unwrap()));
                }
            }
        }
    }
    fn end(&self) {
        self.halt();
        self.tell(1, 0, 0, null_mut(), 0.0);
        if let Some(a) = lock(&ALL).as_mut() {
            a.remove(&(self.fx as usize));
        }
    }
}
