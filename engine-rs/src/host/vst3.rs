//! VST3 플러그인 하나. vst.cs의 Vst3와 같은 차례로 부른다.
use super::com::*;
use super::sys::{self, Window};
use super::{bytes, lock, pack, still, unpack, Base, Fx, Pair, MAX};
use std::cell::{Cell, UnsafeCell};
use std::collections::{BTreeMap, HashMap};
use std::ffi::c_char;
use std::ptr::null_mut;
use std::sync::atomic::{AtomicI32, Ordering::SeqCst};
use std::sync::Mutex;

#[repr(C)]
struct Setup {
    mode: i32,
    size: i32,
    most: i32,
    rate: f64,
}
#[repr(C)]
#[derive(Clone)]
struct Bus {
    channels: i32,
    silent: u64,
    p: *mut *mut f32,
}
#[repr(C)]
struct Data {
    mode: i32,
    size: i32,
    frames: i32,
    ins: i32,
    outs: i32,
    a: *mut Bus,
    b: *mut Bus,
    give: P,
    take: P,
    events: [P; 2],
    context: *mut Context,
}
/// ProcessContext에서 쓰는 앞부분
#[repr(C)]
struct Context {
    state: u32,
    rate: f64,
    time: i64,
    system: i64,
    continuous: i64,
    beats: f64,
    bar: f64,
    cycle: [f64; 2],
    tempo: f64,
    signature: [i32; 2],
    rest: [i32; 6],
}

/// 묶음을 처리할 때만 쓰는 것
struct Run {
    data: Data,
    context: Context,
    ins: Vec<Bus>,
    outs: Vec<Bus>,
    give: *mut Obj<Changes>,
    take: *mut Obj<Changes>,
    n: [usize; 2], // 첫 버스의 채널 수
    time: i64,
}
pub struct Vst3 {
    base: Base,
    comp: P,
    proc: P,
    ctrl: P,
    joined: bool, // 소리와 화면이 한 객체다
    points: [P; 2],
    buses: [i32; 2],
    frame: Cell<P>,
    view: Cell<P>,
    active: Cell<bool>,
    rate: Cell<f64>,
    run: UnsafeCell<Run>,
    edits: Mutex<BTreeMap<u32, f64>>,
    shown: Mutex<HashMap<u32, f64>>,
    again: AtomicI32,
}
unsafe impl Send for Vst3 {}
unsafe impl Sync for Vst3 {}

fn ok(r: i32, what: &str) -> Result<(), String> {
    if r == 0 { Ok(()) } else { Err(what.into()) }
}
unsafe fn make(factory: P, class: &Id, kind: &Id) -> P {
    let mut o = null_mut();
    ask!(factory, 6, fn(*const Id, *const Id, *mut P) -> i32, class, kind, &mut o);
    o
}

impl Vst3 {
    pub fn load(base: Base, path: &str, uid: &str) -> Result<&'static Vst3, String> {
        unsafe {
            let factory = sys::factory(path)?;
            let f3 = cast(factory, &FACTORY3);
            if !f3.is_null() {
                ask!(f3, 9, fn(P) -> i32, app());
                release(f3);
            }
            let comp = make(factory, &id_from(uid).ok_or("Couldn't start")?, &COMPONENT);
            if comp.is_null() {
                return Err("Couldn't start".into());
            }
            ok(ask!(comp, 3, fn(P) -> i32, app()), "Couldn't start")?;
            let proc = cast(comp, &PROCESSOR);
            if proc.is_null() {
                return Err("Not an audio effect".into());
            }
            let mut ctrl = cast(comp, &CONTROLLER);
            let joined = !ctrl.is_null();
            let mut class: Id = [0; 16];
            if !joined && ask!(comp, 5, fn(*mut Id) -> i32, &mut class) == 0 {
                ctrl = make(factory, &class, &CONTROLLER);
                if !ctrl.is_null() && ask!(ctrl, 3, fn(P) -> i32, app()) != 0 {
                    release(ctrl);
                    ctrl = null_mut();
                }
            }
            let run = Run {
                data: std::mem::zeroed(), context: std::mem::zeroed(), ins: vec![], outs: vec![], give: Obj::new(Changes::default(), true), take: Obj::new(Changes::default(), true), n: [2; 2], time: 0,
            };
            let me = Box::leak(Box::new(Vst3 { // 플러그인이 언제든 이쪽을 부를 수 있어, 자리를 옮기거나 치우지 않는다
                base, comp, proc, ctrl, joined, points: [null_mut(); 2], buses: [0; 2], frame: Cell::new(null_mut()), view: Cell::new(null_mut()), active: Cell::new(false), rate: Cell::new(48000.0), run: UnsafeCell::new(run),
                edits: Mutex::default(), shown: Mutex::default(), again: AtomicI32::new(0),
            }));
            let hear = me as &dyn Hear as *const dyn Hear;
            me.frame.set(Obj::new(Frame(hear), true) as P);
            if !ctrl.is_null() {
                let two = Obj::new(Handler2(hear), true) as P;
                ask!(ctrl, 16, fn(P) -> i32, Obj::new(Handler { to: hear, two }, true) as P);
                if !joined {
                    me.points = [cast(comp, &POINT), cast(ctrl, &POINT)];
                    let [a, b] = me.points;
                    if !a.is_null() && !b.is_null() {
                        ask!(a, 3, fn(P) -> i32, b);
                        ask!(b, 3, fn(P) -> i32, a);
                    }
                }
                with_stream(vec![], |p, s| {
                    if ask!(comp, 13, fn(P) -> i32, p) == 0 {
                        s.back();
                        ask!(ctrl, 5, fn(P) -> i32, p);
                    }
                });
            }
            let count = |dir: i32| ask!(comp, 7, fn(i32, i32) -> i32, 0, dir);
            me.buses = [count(0), count(1)];
            if me.buses[0] < 1 || me.buses[1] < 1 {
                return Err("Not an audio effect".into());
            }
            let shapes = |dir: usize| -> Vec<u64> { // 첫 버스는 스테레오로, 나머지는 원하는 대로
                (0..me.buses[dir]).map(|i| {
                    let mut v = 3u64;
                    if i > 0 && ask!(proc, 4, fn(i32, i32, *mut u64) -> i32, dir as i32, i, &mut v) != 0 { 3 } else { v }
                }).collect()
            };
            let (mut a, mut b) = (shapes(0), shapes(1));
            ask!(proc, 3, fn(*mut u64, i32, *mut u64, i32) -> i32, a.as_mut_ptr(), me.buses[0], b.as_mut_ptr(), me.buses[1]);
            for dir in 0..2 {
                for i in 0..me.buses[dir] {
                    ask!(comp, 10, fn(i32, i32, i32, u8) -> i32, 0, dir as i32, i, (i == 0) as u8);
                }
            }
            Ok(me)
        }
    }
    /// 첫 버스만 쓰고, 나머지(사이드체인 등)에는 무음을 이어 둔다
    unsafe fn line(&self, dir: usize) -> (Vec<Bus>, usize) {
        let mut main = 2;
        let l = (0..self.buses[dir]).map(|i| {
            let mut info = [0i32; 70]; // BusInfo: 종류, 방향, 채널 수, 이름...
            let n = if ask!(self.comp, 8, fn(i32, i32, i32, *mut i32) -> i32, 0, dir as i32, i, info.as_mut_ptr()) == 0 { info[2].clamp(0, 64) } else { 2 };
            if i == 0 {
                main = n as usize;
            }
            let ch = vec![still(dir); n.max(1) as usize].leak(); // 샘플레이트가 바뀔 때만 새로 만든다
            Bus { channels: n, silent: 0, p: ch.as_mut_ptr() }
        }).collect();
        (l, main)
    }
    unsafe fn go(&self) -> Result<(), String> {
        ok(ask!(self.comp, 11, fn(u8) -> i32, 1), "Couldn't start")?;
        self.active.set(true);
        self.base.latency.store(ask!(self.proc, 6, fn() -> u32).min(1 << 24) as i32, SeqCst);
        ask!(self.proc, 8, fn(u8) -> i32, 1);
        Ok(())
    }
    unsafe fn halt(&self) {
        if self.active.replace(false) {
            ask!(self.proc, 8, fn(u8) -> i32, 0);
            ask!(self.comp, 11, fn(u8) -> i32, 0);
        }
    }
    unsafe fn state(&self, o: P, i: usize) -> Vec<u8> {
        if o.is_null() {
            return vec![];
        }
        with_stream(vec![], |p, s| if ask!(o, i, fn(P) -> i32, p) == 0 { std::mem::take(&mut s.data) } else { vec![] })
    }
    unsafe fn size(&self, view: P) -> Option<(i32, i32)> {
        let mut r = [0i32; 4];
        (ask!(view, 9, fn(*mut [i32; 4]) -> i32, &mut r) == 0).then_some((r[2] - r[0], r[3] - r[1]))
    }
    pub fn scan(path: &str, found: &mut dyn FnMut(&str, &str, &str, bool)) -> Result<(), String> {
        unsafe {
            let factory = sys::factory(path)?;
            let f2 = cast(factory, &FACTORY2);
            let mut b = [0u8; 1024];
            let maker = if ask!(factory, 3, fn(*mut u8) -> i32, b.as_mut_ptr()) == 0 { text(&b[..64]) } else { String::new() };
            for i in 0..ask!(factory, 4, fn() -> i32) {
                b.fill(0);
                let two = !f2.is_null() && ask!(f2, 7, fn(i32, *mut u8) -> i32, i, b.as_mut_ptr()) == 0;
                if !two && ask!(factory, 5, fn(i32, *mut u8) -> i32, i, b.as_mut_ptr()) != 0 || text(&b[20..52]) != "Audio Module Class" {
                    continue;
                }
                let (sub, by) = if two { (text(&b[120..248]), text(&b[248..312])) } else { Default::default() };
                found(&id_text(b[..16].try_into().unwrap()), &text(&b[52..116]), if by.is_empty() { &maker } else { &by }, sub.contains("Fx") || !sub.contains("Instrument"));
            }
            Ok(())
        }
    }
}

impl Hear for Vst3 {
    fn edited(&self, id: u32, v: f64) {
        lock(&self.edits).insert(id, v);
        self.base.still.store(true, SeqCst);
        self.touched();
    }
    fn touched(&self) {
        self.base.dirty.store(true, SeqCst);
    }
    fn restart(&self, flags: i32) {
        self.again.fetch_or(flags, SeqCst);
    }
    fn resize(&self, view: P, r: &mut [i32; 4]) -> i32 {
        let Some(w) = self.base.window.get() else { return 1 };
        w.fit(r[2] - r[0], r[3] - r[1]);
        unsafe { ask!(view, 10, fn(*mut [i32; 4]) -> i32, r) };
        0
    }
}

impl Fx for Vst3 {
    fn base(&self) -> &Base {
        &self.base
    }
    fn setup(&self, rate: f64) -> Result<(), String> {
        unsafe {
            self.halt();
            self.rate.set(rate);
            if ask!(self.proc, 5, fn(i32) -> i32, 0) != 0 {
                return Err("32-bit float audio is not supported".into());
            }
            let mut s = Setup { mode: 0, size: 0, most: MAX as i32, rate };
            ask!(self.proc, 7, fn(*mut Setup) -> i32, &mut s);
            let ((ins, a), (outs, b)) = (self.line(0), self.line(1));
            if !(1..=2).contains(&a) || !(1..=2).contains(&b) {
                return Err("Stereo is not supported".into());
            }
            self.go()?;
            let r = &mut *self.run.get();
            (r.ins, r.outs, r.n) = (ins, outs, [a, b]);
            r.context.state = 1 << 1 | 1 << 9 | 1 << 10 | 1 << 13 | 1 << 17; // 재생 중, 박자와 빠르기를 안다
            (r.context.rate, r.context.tempo, r.context.signature) = (rate, 120.0, [4, 4]);
            r.data = Data { mode: 0, size: 0, frames: 0, ins: self.buses[0], outs: self.buses[1], a: r.ins.as_mut_ptr(), b: r.outs.as_mut_ptr(), give: r.give as P, take: r.take as P, events: [null_mut(); 2], context: &mut r.context };
            Ok(())
        }
    }
    unsafe fn process(&self, a: Pair, b: Pair, n: usize) {
        let r = &mut *self.run.get();
        let (give, take) = (&mut (*r.give).d, &mut (*r.take).d);
        give.clear();
        take.clear();
        {
            let mut e = lock(&self.edits);
            for (id, v) in e.iter() {
                give.put(*id, *v);
            }
            e.clear();
            self.base.still.store(false, SeqCst);
        }
        if r.n[0] == 1 {
            for i in 0..n {
                *a[0].add(i) = (*a[0].add(i) + *a[1].add(i)) / 2.0;
            }
        }
        for c in 0..r.n[0] {
            *r.ins[0].p.add(c) = a[c];
        }
        for c in 0..r.n[1] {
            *r.outs[0].p.add(c) = b[c];
        }
        (r.ins[0].silent, r.outs[0].silent, r.data.frames) = (0, 0, n as i32);
        let (c, rate) = (&mut r.context, self.rate.get());
        (c.time, c.continuous) = (r.time, r.time);
        c.beats = r.time as f64 / rate * 2.0;
        c.bar = (r.time as f64 / rate / 2.0).floor() * 4.0;
        r.time += n as i64;
        if ask!(self.proc, 9, fn(*mut Data) -> i32, &mut r.data) != 0 {
            std::ptr::copy_nonoverlapping(a[0], b[0], n);
            std::ptr::copy_nonoverlapping(a[r.n[0] - 1], b[1], n);
        } else if r.n[1] == 1 {
            std::ptr::copy_nonoverlapping(b[0], b[1], n);
        }
        if take.all().next().is_some() {
            lock(&self.shown).extend(take.all());
        }
    }
    fn has_editor(&self) -> bool {
        !self.ctrl.is_null()
    }
    fn open(&self, w: Window) -> bool {
        unsafe {
            let view = ask!(self.ctrl, 17, fn(*const c_char) -> P, c"editor".as_ptr());
            if view.is_null() || ask!(view, 3, fn(*const c_char) -> i32, sys::VIEW.as_ptr()) != 0 {
                release(view);
                return false;
            }
            self.view.set(view);
            ask!(view, 12, fn(P) -> i32, self.frame.get());
            if let Some((x, y)) = self.size(view) {
                w.fit(x, y);
            }
            w.free(ask!(view, 13, fn() -> i32) == 0);
            self.base.window.set(Some(w));
            if ask!(view, 4, fn(P, *const c_char) -> i32, w.area(), sys::VIEW.as_ptr()) != 0 {
                self.base.window.set(None);
                ask!(view, 12, fn(P) -> i32, null_mut());
                release(self.view.replace(null_mut()));
                return false;
            }
            if let Some((x, y)) = self.size(view) {
                w.fit(x, y);
            }
            true
        }
    }
    fn shut(&self) {
        self.base.window.set(None);
        let view = self.view.replace(null_mut());
        if !view.is_null() {
            unsafe {
                ask!(view, 12, fn(P) -> i32, null_mut());
                ask!(view, 5, fn() -> i32);
                release(view);
            }
        }
    }
    fn tick(&self) {
        let shown = std::mem::take(&mut *lock(&self.shown));
        if !self.ctrl.is_null() {
            for (id, v) in shown {
                unsafe { ask!(self.ctrl, 15, fn(u32, f64) -> i32, id, v) };
            }
        }
        let a = self.again.swap(0, SeqCst);
        if a != 0 {
            self.touched();
        }
        if a & 11 != 0 { // 지연이 바뀌었다
            super::locked(|| unsafe {
                self.halt();
                let _ = self.go();
            });
        }
    }
    fn sized(&self, w: i32, h: i32) {
        if !self.view.get().is_null() {
            unsafe { ask!(self.view.get(), 10, fn(*mut [i32; 4]) -> i32, &mut [0, 0, w, h]) };
        }
    }
    fn check(&self, w: i32, h: i32) -> (i32, i32) {
        let mut r = [0, 0, w, h];
        if !self.view.get().is_null() && unsafe { ask!(self.view.get(), 14, fn(*mut [i32; 4]) -> i32, &mut r) } == 0 { (r[2] - r[0], r[3] - r[1]) } else { (w, h) }
    }
    fn save(&self) -> Option<Vec<u8>> {
        unsafe { Some(pack(3, &[&self.state(self.comp, 13), &self.state(self.ctrl, 7)])) }
    }
    fn restore(&self, b: &[u8]) {
        let Some((3, p)) = unpack(b) else { return };
        let [a, c, ..] = &p[..] else { return };
        unsafe {
            if !a.is_empty() {
                with_stream(bytes(a), |p, s| {
                    ask!(self.comp, 12, fn(P) -> i32, p);
                    s.back();
                    if !self.ctrl.is_null() {
                        ask!(self.ctrl, 5, fn(P) -> i32, p);
                    }
                });
            }
            if !c.is_empty() && !self.ctrl.is_null() {
                with_stream(bytes(c), |p, _| ask!(self.ctrl, 6, fn(P) -> i32, p));
            }
        }
    }
    fn end(&self) {
        unsafe {
            self.halt();
            let [a, b] = self.points;
            if !a.is_null() && !b.is_null() {
                ask!(a, 4, fn(P) -> i32, b);
                ask!(b, 4, fn(P) -> i32, a);
            }
            release(a);
            release(b);
            if !self.ctrl.is_null() {
                ask!(self.ctrl, 16, fn(P) -> i32, null_mut());
                if !self.joined {
                    ask!(self.ctrl, 4, fn() -> i32);
                }
                release(self.ctrl);
            }
            release(self.proc);
            ask!(self.comp, 4, fn() -> i32);
            release(self.comp);
        }
    }
}
