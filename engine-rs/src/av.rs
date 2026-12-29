//! 음원 파일을 열고 푸는 것 (FFmpeg). 바탕은 csrc/shim.c
use std::ffi::{c_char, c_int, c_void, CStr, CString};
use std::path::Path;

type P = *mut c_void;

#[repr(C)]
struct CInfo {
    duration: i64,
    rate: i64,
    crate_: i64,
    hz: c_int,
    ch: c_int,
    bits: c_int,
    video: c_int,
    codec: *const c_char,
    fmt: *const c_char,
    profile: *const c_char,
}

extern "C" {
    fn tk_folder(w: *const u16);
    fn tk_load() -> c_int;
    fn tk_why(e: c_int, to: *mut c_char, cap: c_int);
    fn tk_open(path: *const c_char, threads: c_int, err: *mut c_int) -> P;
    fn tk_close(t: P);
    fn tk_has(t: P) -> c_int;
    fn tk_next(t: P, video: c_int, err: *mut c_int) -> P;
    fn tk_drop(f: P);
    fn tk_info(f: P, pts: *mut i64, n: *mut c_int, rate: *mut c_int, ch: *mut c_int) -> c_int;
    fn tk_base(t: P, num: *mut c_int, den: *mut c_int, start: *mut i64);
    fn tk_seek(t: P, ts: i64) -> c_int;
    fn tk_rs(mode: c_int, rate: c_int) -> P;
    fn tk_rs_free(r: P);
    fn tk_rs_push(r: P, f: P, out: *mut *mut f32, ch: *mut c_int) -> c_int;
    fn tk_probe(t: P, i: *mut CInfo) -> c_int;
    fn tk_tag(t: P, which: c_int, prev: P, k: *mut *const c_char, v: *mut *const c_char) -> P;
    fn tk_cover(path: *const c_char, art: *const c_char, most: c_int, data: *mut *mut u8) -> c_int;
    fn tk_free(p: P);
    fn tk_soxr(inn: f64, out: f64, ch: u32, vhq: c_int) -> P;
    fn tk_soxr_push(s: P, inn: *const f32, n: usize, out: *mut f32, cap: usize) -> i64;
    fn tk_soxr_delay(s: P) -> f64;
    fn tk_soxr_free(s: P);
}

fn why(e: c_int) -> String {
    let mut b = [0 as c_char; 256];
    unsafe {
        tk_why(e, b.as_mut_ptr(), 256);
        CStr::from_ptr(b.as_ptr()).to_string_lossy().into_owned()
    }
}
fn text(p: *const c_char) -> String {
    if p.is_null() { String::new() } else { unsafe { CStr::from_ptr(p).to_string_lossy().into_owned() } }
}
fn name(p: &str) -> Result<CString, String> {
    CString::new(p).map_err(|_| "Invalid file name".into())
}

/// FFmpeg의 dll을 처음 쓸 때 exe 옆 av 폴더에서 읽는다
fn ready() -> Result<(), String> {
    use std::os::windows::ffi::OsStrExt;
    static SET: std::sync::Once = std::sync::Once::new();
    SET.call_once(|| {
        let w: Vec<u16> = crate::util::here().join("av").as_os_str().encode_wide().chain([0]).collect();
        unsafe { tk_folder(w.as_ptr()) }
    });
    if unsafe { tk_load() } != 0 { Ok(()) } else { Err("The FFmpeg files are missing.".into()) }
}

pub struct Frame(P);
unsafe impl Send for Frame {}
impl Drop for Frame {
    fn drop(&mut self) {
        unsafe { tk_drop(self.0) }
    }
}
pub struct Shape {
    pub pts: Option<i64>,
    pub rate: u32,
    pub channels: u32,
}
impl Frame {
    pub fn shape(&self) -> Shape {
        let (mut pts, mut n, mut rate, mut ch) = (0i64, 0, 0, 0);
        let has = unsafe { tk_info(self.0, &mut pts, &mut n, &mut rate, &mut ch) } != 0;
        Shape { pts: has.then_some(pts), rate: rate as u32, channels: ch as u32 }
    }
}

pub struct Info {
    pub duration: i64,
    pub bit_rate: i64,
    pub codec_rate: i64,
    pub hz: i64,
    pub channels: i64,
    pub bits: i64,
    pub video: bool,
    pub codec: String,
    pub format: String,
    pub profile: Option<String>,
}

pub struct File(P);
unsafe impl Send for File {}
impl Drop for File {
    fn drop(&mut self) {
        unsafe { tk_close(self.0) }
    }
}
impl File {
    pub fn open(path: &str) -> Result<File, String> {
        File::start(path, 1)
    }
    /// 끝까지 빨리 풀 때. 여러 스레드로 푼다(그럴 수 있는 형식만). 값은 같다
    pub fn whole(path: &str) -> Result<File, String> {
        File::start(path, 4)
    }
    fn start(path: &str, threads: i32) -> Result<File, String> {
        ready()?;
        let (p, mut e) = (name(path)?, 0);
        let t = unsafe { tk_open(p.as_ptr(), threads, &mut e) };
        if t.is_null() { Err(why(e)) } else { Ok(File(t)) }
    }
    pub fn has_audio(&self) -> bool {
        unsafe { tk_has(self.0) & 1 != 0 }
    }
    /// 소리의 다음 프레임. 깨진 조각만 건너뛴다. 끝이면 None
    pub fn next(&mut self) -> Result<Option<Frame>, String> {
        let mut e = 0;
        let f = unsafe { tk_next(self.0, 0, &mut e) };
        if !f.is_null() { Ok(Some(Frame(f))) } else if e == 0 { Ok(None) } else { Err(why(e)) }
    }
    /// (시간 단위 초, 시작 시각)
    pub fn base(&self) -> ((i32, i32), i64) {
        let (mut n, mut d, mut s) = (0, 0, 0);
        unsafe { tk_base(self.0, &mut n, &mut d, &mut s) };
        ((n, d), s)
    }
    pub fn seek(&mut self, ts: i64) -> Result<(), String> {
        let r = unsafe { tk_seek(self.0, ts) };
        if r < 0 { Err(why(r)) } else { Ok(()) }
    }
    pub fn info(&self) -> Option<Info> {
        let mut i: CInfo = unsafe { std::mem::zeroed() };
        if unsafe { tk_probe(self.0, &mut i) } == 0 {
            return None;
        }
        Some(Info { duration: i.duration, bit_rate: i.rate, codec_rate: i.crate_, hz: i.hz as i64, channels: i.ch as i64, bits: i.bits as i64, video: i.video != 0, codec: text(i.codec), format: text(i.fmt), profile: (!i.profile.is_null()).then(|| text(i.profile)) })
    }
    /// 소리 흐름의 태그와 파일의 태그
    pub fn tags(&self, file: bool) -> Vec<(String, Vec<u8>)> {
        let (mut out, mut at) = (vec![], std::ptr::null_mut());
        loop {
            let (mut k, mut v) = (std::ptr::null(), std::ptr::null());
            at = unsafe { tk_tag(self.0, file as c_int, at, &mut k, &mut v) };
            if at.is_null() {
                return out;
            }
            out.push((text(k), unsafe { CStr::from_ptr(v) }.to_bytes().to_vec()));
        }
    }
}

pub enum Bad {
    Changed, // 도중에 소리의 형식이 바뀌었다
    Other(String),
}
/// 채널마다 나눈 float32로 바꾸는 것. mode 0: 채널 그대로, 1: 모노, 2: 스테레오
pub struct Resampler(P);
unsafe impl Send for Resampler {}
impl Drop for Resampler {
    fn drop(&mut self) {
        unsafe { tk_rs_free(self.0) }
    }
}
impl Resampler {
    pub fn new(mode: i32, rate: u32) -> Resampler {
        Resampler(unsafe { tk_rs(mode, rate as c_int) })
    }
    /// frame이 None이면 남은 것을 비운다. 채널마다의 소리. 다음에 부를 때까지만 쓸 수 있다
    pub fn push<'a>(&'a mut self, frame: Option<&'a Frame>) -> Result<Vec<&'a [f32]>, Bad> {
        let (mut out, mut ch) = ([std::ptr::null_mut(); 8], 0);
        let n = unsafe { tk_rs_push(self.0, frame.map_or(std::ptr::null_mut(), |f| f.0), out.as_mut_ptr(), &mut ch) };
        if n < 0 {
            return Err(if n == -1 { Bad::Changed } else { Bad::Other(why(n)) });
        }
        if n == 0 {
            return Ok(vec![]);
        }
        Ok((0..ch.min(8) as usize).map(|c| unsafe { std::slice::from_raw_parts(out[c], n as usize) }).collect())
    }
}

/// 곡 안에 든 그림(없으면 art)을 가운데 정사각형 jpg로. 그림이 없으면 비어 있다
pub fn cover(path: &str, art: Option<&Path>, most: i32) -> Result<Vec<u8>, String> {
    ready()?;
    let (p, a) = (name(path)?, art.map(|a| name(&a.to_string_lossy())).transpose()?);
    let mut d = std::ptr::null_mut();
    unsafe {
        let n = tk_cover(p.as_ptr(), a.as_ref().map_or(std::ptr::null(), |a| a.as_ptr()), most, &mut d);
        let out = if n > 0 { std::slice::from_raw_parts(d, n as usize).to_vec() } else { vec![] };
        tk_free(d as P);
        if n < 0 { Err(why(n)) } else { Ok(out) }
    }
}

/// 샘플레이트를 바꾸는 것 (soxr)
pub struct Soxr {
    s: P,
    ch: usize,
    ratio: f64,
}
unsafe impl Send for Soxr {}
impl Drop for Soxr {
    fn drop(&mut self) {
        unsafe { tk_soxr_free(self.s) }
    }
}
impl Soxr {
    /// 재생용. 좌우가 번갈아 있는 소리
    pub fn stream(from: u32, to: u32) -> Option<Soxr> {
        Soxr::make(from, to, 2, true)
    }
    /// 44100Hz 한 채널을 22050Hz로. 분석에 쓴다
    pub fn half() -> Option<Soxr> {
        Soxr::make(44100, 22050, 1, false)
    }
    fn make(from: u32, to: u32, ch: usize, best: bool) -> Option<Soxr> {
        let s = unsafe { tk_soxr(from as f64, to as f64, ch as u32, best as c_int) };
        (!s.is_null()).then_some(Soxr { s, ch, ratio: to as f64 / from as f64 })
    }
    /// 소리를 넣고 나온 만큼 out에 잇는다. last: 끝이라 남은 것까지 받는다
    pub fn push(&mut self, a: &[f32], last: bool, out: &mut Vec<f32>) {
        let round = |inn: *const f32, mut n: usize, out: &mut Vec<f32>| loop {
            let room = (unsafe { tk_soxr_delay(self.s) } + n as f64 * self.ratio) as usize + 1024;
            let at = out.len();
            out.resize(at + room * self.ch, 0.0);
            let got = unsafe { tk_soxr_push(self.s, inn, n, out.as_mut_ptr().add(at), room) }.max(0) as usize;
            n = 0;
            out.truncate(at + got * self.ch);
            if got < room {
                break;
            }
        };
        if !a.is_empty() {
            round(a.as_ptr(), a.len() / self.ch, out);
        }
        if last {
            round(std::ptr::null(), 0, out);
        }
    }
}
