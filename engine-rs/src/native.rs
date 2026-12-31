//! output.dll(C#)의 소리 출력부와 이펙트 랙을 부르는 것. 저쪽의 문은 bridge.cs
use crate::util::wide;
use std::sync::OnceLock;

type H = *mut std::ffi::c_void;
extern "C" {
    fn tk_net(dll: *const u16, table: *mut H) -> i32;
}

struct Table {
    text: extern "C" fn(i32, H, *const u16, *mut u16, i32) -> i32,
    open: extern "C" fn(i32, *const u16, i32, i32, *mut u16, i32) -> H,
    num: extern "C" fn(i32, H) -> f64,
    write: extern "C" fn(H, *const f32, i32) -> i32,
    act: extern "C" fn(i32, H, f64),
}

/// 처음 소리를 낼 때 .NET을 띄우고 output.dll을 읽는다
fn table() -> Result<&'static Table, String> {
    static T: OnceLock<Result<Table, String>> = OnceLock::new();
    T.get_or_init(|| {
        let (dll, mut t) = (wide(&crate::util::here().join("output.dll").to_string_lossy()), [std::ptr::null_mut(); 5]);
        let r = unsafe { tk_net(dll.as_ptr(), t.as_mut_ptr()) };
        if r != 0 || t.iter().any(|p| p.is_null()) {
            return Err(format!("Couldn't start the sound output (0x{r:08X})."));
        }
        unsafe { Ok(Table { text: std::mem::transmute(t[0]), open: std::mem::transmute(t[1]), num: std::mem::transmute(t[2]), write: std::mem::transmute(t[3]), act: std::mem::transmute(t[4]) }) }
    })
    .as_ref()
    .map_err(|e| e.clone())
}

fn text(what: i32, h: H, a: &str) -> Result<String, String> {
    let (t, a, mut b) = (table()?, wide(a), vec![0u16; 1 << 16]);
    let n = (t.text)(what, h, a.as_ptr(), b.as_mut_ptr(), b.len() as i32);
    if n >= 0 { Ok(String::from_utf16_lossy(&b[..n as usize])) } else { Err(String::from_utf16_lossy(&b[..(-1 - n) as usize])) }
}
fn lines(s: String) -> Vec<String> {
    if s.is_empty() { vec![] } else { s.split('\n').map(String::from).collect() }
}

/// (id, 이름)들
pub fn wasapi_list() -> Result<Vec<(String, String)>, String> {
    Ok(lines(text(0, std::ptr::null_mut(), "")?).chunks_exact(2).map(|p| (p[0].clone(), p[1].clone())).collect())
}
pub fn asio_drivers() -> Result<Vec<String>, String> {
    text(1, std::ptr::null_mut(), "").map(lines)
}
pub fn asio_channels(driver: &str) -> Result<Vec<String>, String> {
    text(2, std::ptr::null_mut(), driver).map(lines)
}
pub fn default_id() -> Result<String, String> {
    text(3, std::ptr::null_mut(), "")
}

#[derive(Clone, Copy, PartialEq)]
pub enum Kind {
    Shared = 0,
    Exclusive = 1,
    Asio = 2,
}
/// 이 샘플레이트들의 곡을 틀 때 장치가 돌 샘플레이트들
pub fn pick(kind: Kind, name: &str, rates: &[u32]) -> Result<Vec<u32>, String> {
    let r: Vec<String> = rates.iter().map(u32::to_string).collect();
    Ok(text(4 + kind as i32, std::ptr::null_mut(), &format!("{name}\n{}", r.join(",")))?.split(',').filter_map(|v| v.parse().ok()).collect())
}

/// 열린 출력부 하나. close()한 뒤에는 쓰지 않는다
#[derive(Clone, Copy)]
pub struct Out {
    h: H,
    pub rate: u32, // 실제로 도는 샘플레이트. ASIO는 청한 것과 다를 수 있다
}
unsafe impl Send for Out {}
unsafe impl Sync for Out {}
impl Out {
    pub fn open(kind: Kind, name: &str, first: i32, rate: u32) -> Result<Out, String> {
        let (n, mut b) = (wide(name), [0u16; 1024]);
        let h = (table()?.open)(kind as i32, n.as_ptr(), first, rate as i32, b.as_mut_ptr(), 1024);
        if h.is_null() {
            return Err(String::from_utf16_lossy(&b[..b.iter().position(|c| *c == 0).unwrap_or(0)]));
        }
        let mut o = Out { h, rate };
        o.rate = o.num(5) as u32;
        Ok(o)
    }
    fn num(&self, what: i32) -> f64 {
        table().map_or(0.0, |t| (t.num)(what, self.h))
    }
    fn act(&self, what: i32, v: f64) {
        if let Ok(t) = table() {
            (t.act)(what, self.h, v)
        }
    }
    pub fn heard(&self) -> f64 { self.num(0) }
    pub fn written(&self) -> f64 { self.num(1) }
    pub fn taken(&self) -> f64 { self.num(2) }
    pub fn quiet(&self) -> bool { self.num(3) != 0.0 }
    pub fn error(&self) -> Option<String> {
        if self.num(4) == 0.0 { None } else { text(10, self.h, "").ok() }
    }
    pub fn took(&self) -> f64 { self.num(6) }
    pub fn format(&self) -> String { text(11, self.h, "").unwrap_or_default() }
    pub fn cuts(&self) -> String { text(12, self.h, "").unwrap_or_default() }
    pub fn shape(&self, s: &str) { let _ = text(13, self.h, s); }
    pub fn volume(&self, v: f64, now: bool) { self.act(now as i32, v) }
    pub fn play(&self, fade: bool) { self.act(2, fade as i32 as f64) }
    pub fn resume(&self) { self.act(3, 0.0) }
    pub fn pause(&self) { self.act(4, 0.0) }
    pub fn flush(&self) { self.act(5, 0.0) }
    pub fn close(&self) { self.act(6, 0.0) }
    /// 좌우가 번갈아 있는 소리. 받아 간 표본 수
    pub fn write(&self, a: &[f32]) -> usize {
        table().map_or(0, |t| (t.write)(self.h, a.as_ptr(), (a.len() / 2) as i32)).max(0) as usize
    }
}

pub mod rack {
    use super::*;
    const NONE: H = std::ptr::null_mut();
    pub fn open(name: &str) -> Result<(), String> { text(20, NONE, name).map(|_| ()) }
    pub fn lend(name: &str, c: &mut std::process::Command) { c.arg(name); }
    pub fn lent(_: u32) {}
    pub fn arm(pid: u32) { if let Ok(t) = table() { (t.act)(20, NONE, pid as f64) } }
    pub fn close() { if let Ok(t) = table() { (t.act)(21, NONE, 0.0) } }
    pub fn culprit() -> i64 { table().map_or(0, |t| (t.num)(20, NONE) as i64) }
    pub fn hung() -> bool { table().is_ok_and(|t| (t.num)(21, NONE) != 0.0) }
}
