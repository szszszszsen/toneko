//! 플러그인에게 건네는 객체들과, 플러그인이 만든 객체의 함수표에서 함수를 꺼내 부르는 것.
//! 개발 키트는 쓰지 않는다. 규격에 정해진 함수표의 순서와 구조체의 자리만 여기에 적어 두고 부른다. vst.cs와 같다.
use super::lock;
use std::collections::HashMap;
use std::ffi::{c_char, c_void, CStr, CString};
use std::ptr::null_mut;
use std::sync::atomic::{AtomicI32, Ordering::SeqCst};
use std::sync::Mutex;

pub type P = *mut c_void;
pub type Id = [u8; 16];

/// 규격에 적힌 번호를 메모리에 놓이는 차례로. Windows만 앞의 여덟 바이트가 뒤집힌다
pub const fn id(v: u128) -> Id {
    let b = v.to_be_bytes();
    if cfg!(windows) { [b[3], b[2], b[1], b[0], b[5], b[4], b[7], b[6], b[8], b[9], b[10], b[11], b[12], b[13], b[14], b[15]] } else { b }
}
pub fn id_text(i: &Id) -> String {
    id(u128::from_be_bytes(*i)).iter().map(|b| format!("{b:02x}")).collect()
}
pub fn id_from(s: &str) -> Option<Id> {
    u128::from_str_radix(s, 16).ok().filter(|_| s.len() == 32).map(id)
}
pub const UNKNOWN: Id = id(0x00000000_0000_0000_C000_000000000046);
pub const FACTORY2: Id = id(0x0007B650F24B4C0BA464EDB9F00B2ABB);
pub const FACTORY3: Id = id(0x4555A2ABC1234E579B12291036878931);
pub const COMPONENT: Id = id(0xE831FF31F2D54301928EBBEE25697802);
pub const PROCESSOR: Id = id(0x42043F99B7DA453CA569E79D9AAEC33D);
pub const CONTROLLER: Id = id(0xDCD7BBE37742448DA874AACC979C759E);
pub const POINT: Id = id(0x70A4156F6E6E4026989148BFAA60D8D1);
const FRAME: Id = id(0x367FAF01AFA946938D4DA2A0ED0882A3);
const HANDLER: Id = id(0x93A0BEA30BD045DB8E890B0CC1E46AC6);
const HANDLER2: Id = id(0xF040B4B3A36045ECABCDC045B4D5A2CC);
const APP: Id = id(0x58E595CCDB2D49698B6AAF8C36A664E5);
const STREAM: Id = id(0xC3BF6EA2309947529B6BF9901EE33E9B);
const ATTRIBUTES: Id = id(0x1E5F0AEBCC7F4533A254401138AD5EE4);
const MESSAGE: Id = id(0x936F033BC6C047DBBB0882F813C1E613);
const CHANGES: Id = id(0xA47796630BB64A56B44384A8466FEB9D);
const QUEUE: Id = id(0x01263A18ED074F6F98C9D3564686F9BA);
const NO_INTERFACE: i32 = if cfg!(windows) { 0x80004002u32 as i32 } else { -1 };

/// 객체 o의 i번째 함수를 부른다: ask!(o, 3, fn(i32) -> i32, 1)
macro_rules! ask {
    ($o:expr, $i:expr, fn($($t:ty),*) -> $r:ty $(, $a:expr)*) => {{
        let o: $crate::com::P = $o;
        let f: unsafe extern "C" fn($crate::com::P $(, $t)*) -> $r = std::mem::transmute(*(*(o as *const *const *const ())).add($i));
        f(o $(, $a)*)
    }};
}
pub(crate) use ask;

pub unsafe fn cast(o: P, to: &Id) -> P {
    let mut r = null_mut();
    if o.is_null() || ask!(o, 0, fn(*const Id, *mut P) -> i32, to, &mut r) != 0 { null_mut() } else { r }
}
pub unsafe fn release(o: P) {
    if !o.is_null() {
        ask!(o, 2, fn() -> u32);
    }
}
/// 끝에 0이 오는 글. 최대 max바이트
pub fn text(b: &[u8]) -> String {
    String::from_utf8_lossy(&b[..b.iter().position(|c| *c == 0).unwrap_or(b.len())]).trim().to_string()
}

// ---------- 이쪽에서 만드는 객체 ----------
#[repr(transparent)]
pub struct Table<const N: usize>([*const (); N]);
unsafe impl<const N: usize> Sync for Table<N> {}
#[repr(C)]
pub struct Obj<T> {
    table: *const (),
    refs: AtomicI32,
    keep: bool, // 아무도 안 써도 지우지 않는다
    pub d: T,
}
pub trait Kind: Sized + 'static {
    const ID: Id;
    fn table() -> *const ();
    fn other(&self, _: &Id) -> P {
        null_mut()
    }
}
impl<T: Kind> Obj<T> {
    pub fn new(d: T, keep: bool) -> *mut Obj<T> {
        Box::into_raw(Box::new(Obj { table: T::table(), refs: AtomicI32::new(1), keep, d }))
    }
}
unsafe fn of<'a, T>(me: P) -> &'a mut T {
    &mut (*(me as *mut Obj<T>)).d
}
unsafe extern "C" fn qi<T: Kind>(me: P, what: *const Id, to: *mut P) -> i32 {
    if to.is_null() {
        return NO_INTERFACE;
    }
    let p = if *what == UNKNOWN || *what == T::ID { me } else { of::<T>(me).other(&*what) };
    *to = p;
    if p.is_null() {
        return NO_INTERFACE;
    }
    ask!(p, 1, fn() -> u32);
    0
}
unsafe extern "C" fn add<T: Kind>(me: P) -> u32 {
    (*(me as *mut Obj<T>)).refs.fetch_add(1, SeqCst) as u32 + 1
}
unsafe extern "C" fn drop_<T: Kind>(me: P) -> u32 {
    let o = me as *mut Obj<T>;
    let n = (*o).refs.fetch_sub(1, SeqCst) - 1;
    if n == 0 && !(*o).keep {
        drop(Box::from_raw(o));
    }
    n.max(0) as u32
}
macro_rules! table {
    ($t:ty, $($f:expr),*) => {
        fn table() -> *const () {
            static T: &Table<{ 3 + [$(stringify!($f)),*].len() }> = &Table([qi::<$t> as *const (), add::<$t> as *const (), drop_::<$t> as *const () $(, $f as *const ())*]);
            T as *const _ as *const ()
        }
    };
}

/// 상태를 담는 통
pub struct Stream {
    pub data: Vec<u8>,
    at: usize,
}
impl Kind for Stream {
    const ID: Id = STREAM;
    table!(Stream, s_read, s_write, s_seek, s_tell);
}
unsafe extern "C" fn s_read(me: P, to: *mut u8, n: i32, did: *mut i32) -> i32 {
    let s = of::<Stream>(me);
    let n = (n.max(0) as usize).min(s.data.len() - s.at);
    std::ptr::copy_nonoverlapping(s.data.as_ptr().add(s.at), to, n);
    s.at += n;
    if !did.is_null() {
        *did = n as i32;
    }
    0
}
unsafe extern "C" fn s_write(me: P, from: *const u8, n: i32, did: *mut i32) -> i32 {
    let s = of::<Stream>(me);
    if n < 0 {
        return 1;
    }
    let n = n as usize;
    if s.at + n > s.data.len() {
        s.data.resize(s.at + n, 0);
    }
    std::ptr::copy_nonoverlapping(from, s.data.as_mut_ptr().add(s.at), n);
    s.at += n;
    if !did.is_null() {
        *did = n as i32;
    }
    0
}
unsafe extern "C" fn s_seek(me: P, to: i64, how: i32, now: *mut i64) -> i32 {
    let s = of::<Stream>(me);
    let v = match how {
        0 => to,
        1 => s.at as i64 + to,
        _ => s.data.len() as i64 + to,
    };
    s.at = v.clamp(0, s.data.len() as i64) as usize;
    if !now.is_null() {
        *now = s.at as i64;
    }
    0
}
unsafe extern "C" fn s_tell(me: P, now: *mut i64) -> i32 {
    *now = of::<Stream>(me).at as i64;
    0
}
/// 통을 하나 빌려 주고 돌려받는다
pub unsafe fn with_stream<R>(data: Vec<u8>, f: impl FnOnce(P, &mut Stream) -> R) -> R {
    let s = Obj::new(Stream { data, at: 0 }, false);
    let r = f(s as P, &mut (*s).d);
    release(s as P);
    r
}
impl Stream {
    pub fn back(&mut self) {
        self.at = 0;
    }
}

enum Attr {
    Int(i64),
    Float(f64),
    Text(Vec<u16>),
    Bytes(Box<[u8]>),
}
#[derive(Default)]
struct Attrs(HashMap<Vec<u8>, Attr>);
impl Kind for Attrs {
    const ID: Id = ATTRIBUTES;
    table!(Attrs, a_set_int, a_int, a_set_float, a_float, a_set_text, a_text, a_set_bytes, a_bytes);
}
unsafe fn put(me: P, k: *const c_char, v: Attr) -> i32 {
    of::<Attrs>(me).0.insert(CStr::from_ptr(k).to_bytes().into(), v);
    0
}
unsafe fn attr<'a>(me: P, k: *const c_char) -> Option<&'a Attr> {
    of::<Attrs>(me).0.get(CStr::from_ptr(k).to_bytes())
}
unsafe extern "C" fn a_set_int(me: P, k: *const c_char, v: i64) -> i32 { put(me, k, Attr::Int(v)) }
unsafe extern "C" fn a_int(me: P, k: *const c_char, to: *mut i64) -> i32 {
    let Some(Attr::Int(v)) = attr(me, k) else { return 1 };
    *to = *v;
    0
}
unsafe extern "C" fn a_set_float(me: P, k: *const c_char, v: f64) -> i32 { put(me, k, Attr::Float(v)) }
unsafe extern "C" fn a_float(me: P, k: *const c_char, to: *mut f64) -> i32 {
    let Some(Attr::Float(v)) = attr(me, k) else { return 1 };
    *to = *v;
    0
}
unsafe extern "C" fn a_set_text(me: P, k: *const c_char, v: *const u16) -> i32 {
    let n = (0..).take_while(|i| *v.add(*i) != 0).count();
    put(me, k, Attr::Text(std::slice::from_raw_parts(v, n).into()))
}
unsafe extern "C" fn a_text(me: P, k: *const c_char, to: *mut u16, bytes: u32) -> i32 {
    let Some(Attr::Text(v)) = attr(me, k) else { return 1 };
    if bytes < 2 {
        return 1;
    }
    let n = v.len().min(bytes as usize / 2 - 1);
    std::ptr::copy_nonoverlapping(v.as_ptr(), to, n);
    *to.add(n) = 0;
    0
}
unsafe extern "C" fn a_set_bytes(me: P, k: *const c_char, v: *const u8, n: u32) -> i32 {
    put(me, k, Attr::Bytes(if n == 0 { [].into() } else { std::slice::from_raw_parts(v, n as usize).into() }))
}
unsafe extern "C" fn a_bytes(me: P, k: *const c_char, to: *mut *const u8, n: *mut u32) -> i32 {
    let Some(Attr::Bytes(v)) = attr(me, k) else { return 1 };
    (*to, *n) = (v.as_ptr(), v.len() as u32);
    0
}

struct Message {
    name: CString,
    attrs: *mut Obj<Attrs>,
}
impl Kind for Message {
    const ID: Id = MESSAGE;
    table!(Message, m_name, m_set_name, m_attrs);
}
impl Drop for Message {
    fn drop(&mut self) {
        unsafe { release(self.attrs as P) }
    }
}
unsafe extern "C" fn m_name(me: P) -> *const c_char { of::<Message>(me).name.as_ptr() }
unsafe extern "C" fn m_set_name(me: P, s: *const c_char) {
    of::<Message>(me).name = if s.is_null() { CString::default() } else { CStr::from_ptr(s).into() };
}
unsafe extern "C" fn m_attrs(me: P) -> P { of::<Message>(me).attrs as P }

struct App;
impl Kind for App {
    const ID: Id = APP;
    table!(App, h_name, h_make);
}
unsafe extern "C" fn h_name(_: P, to: *mut u16) -> i32 {
    for (i, c) in "Toneko\0".encode_utf16().enumerate() {
        *to.add(i) = c;
    }
    0
}
unsafe extern "C" fn h_make(_: P, class: *const Id, _: *const Id, to: *mut P) -> i32 {
    let attrs = || Obj::new(Attrs::default(), false);
    *to = match *class {
        MESSAGE => Obj::new(Message { name: CString::default(), attrs: attrs() }, false) as P,
        ATTRIBUTES => attrs() as P,
        _ => null_mut(),
    };
    (*to).is_null() as i32
}
/// 플러그인이 보는 이 프로그램
pub fn app() -> P {
    static ONE: Mutex<usize> = Mutex::new(0);
    let mut o = lock(&ONE);
    if *o == 0 {
        *o = Obj::new(App, true) as usize;
    }
    *o as P
}

/// 조절한 값 하나
pub struct Queue {
    pub id: u32,
    pub v: Option<f64>,
}
impl Kind for Queue {
    const ID: Id = QUEUE;
    table!(Queue, q_id, q_count, q_get, q_add);
}
unsafe extern "C" fn q_id(me: P) -> u32 { of::<Queue>(me).id }
unsafe extern "C" fn q_count(me: P) -> i32 { of::<Queue>(me).v.is_some() as i32 }
unsafe extern "C" fn q_get(me: P, i: i32, at: *mut i32, v: *mut f64) -> i32 {
    let (0, Some(x)) = (i, of::<Queue>(me).v) else { return 1 };
    (*at, *v) = (0, x);
    0
}
unsafe extern "C" fn q_add(me: P, _: i32, v: f64, i: *mut i32) -> i32 {
    of::<Queue>(me).v = Some(v);
    if !i.is_null() {
        *i = 0;
    }
    0
}
/// 조절한 값들. 한 묶음에 값마다 마지막 것 하나만
#[derive(Default)]
pub struct Changes {
    q: Vec<*mut Obj<Queue>>,
    n: usize,
}
impl Kind for Changes {
    const ID: Id = CHANGES;
    table!(Changes, c_count, c_at, c_add);
}
impl Changes {
    pub fn clear(&mut self) {
        self.n = 0;
    }
    fn slot(&mut self, id: u32) -> usize {
        unsafe {
            if let Some(i) = self.q[..self.n].iter().position(|q| (**q).d.id == id) {
                return i;
            }
            if self.n == self.q.len() {
                self.q.push(Obj::new(Queue { id, v: None }, true));
            }
            (*self.q[self.n]).d = Queue { id, v: None };
        }
        self.n += 1;
        self.n - 1
    }
    pub fn put(&mut self, id: u32, v: f64) {
        let i = self.slot(id);
        unsafe { (*self.q[i]).d.v = Some(v) }
    }
    pub fn all(&self) -> impl Iterator<Item = (u32, f64)> + '_ {
        self.q[..self.n].iter().filter_map(|q| unsafe { (**q).d.v.map(|v| ((**q).d.id, v)) })
    }
}
unsafe extern "C" fn c_count(me: P) -> i32 { of::<Changes>(me).n as i32 }
unsafe extern "C" fn c_at(me: P, i: i32) -> P {
    let c = of::<Changes>(me);
    if i >= 0 && (i as usize) < c.n { c.q[i as usize] as P } else { null_mut() }
}
unsafe extern "C" fn c_add(me: P, id: *const u32, i: *mut i32) -> P {
    let c = of::<Changes>(me);
    let k = c.slot(*id);
    if !i.is_null() {
        *i = k as i32;
    }
    c.q[k] as P
}

/// 플러그인 화면에서 온 소식을 듣는 쪽
pub trait Hear {
    fn edited(&self, id: u32, v: f64);
    fn touched(&self);
    fn restart(&self, flags: i32);
    fn resize(&self, view: P, r: &mut [i32; 4]) -> i32;
}
pub struct Handler {
    pub to: *const dyn Hear,
    pub two: P,
}
impl Kind for Handler {
    const ID: Id = HANDLER;
    table!(Handler, e_begin, e_perform, e_end, e_restart);
    fn other(&self, i: &Id) -> P {
        if *i == HANDLER2 { self.two } else { null_mut() }
    }
}
pub struct Handler2(pub *const dyn Hear);
impl Kind for Handler2 {
    const ID: Id = HANDLER2;
    table!(Handler2, e_dirty, e_open, e_group, e_group);
}
unsafe extern "C" fn e_begin(_: P, _: u32) -> i32 { 0 }
unsafe extern "C" fn e_perform(me: P, id: u32, v: f64) -> i32 {
    (*of::<Handler>(me).to).edited(id, v);
    0
}
unsafe extern "C" fn e_end(me: P, _: u32) -> i32 {
    (*of::<Handler>(me).to).touched();
    0
}
unsafe extern "C" fn e_restart(me: P, flags: i32) -> i32 {
    (*of::<Handler>(me).to).restart(flags);
    0
}
unsafe extern "C" fn e_dirty(me: P, _: u8) -> i32 {
    (*of::<Handler2>(me).0).touched();
    0
}
unsafe extern "C" fn e_open(_: P, _: *const c_char) -> i32 { 1 }
unsafe extern "C" fn e_group(_: P) -> i32 { 0 }

pub struct Frame(pub *const dyn Hear);
impl Kind for Frame {
    const ID: Id = FRAME;
    table!(Frame, f_size);
}
unsafe extern "C" fn f_size(me: P, view: P, r: *mut [i32; 4]) -> i32 {
    if r.is_null() { 1 } else { (*of::<Frame>(me).0).resize(view, &mut *r) }
}
