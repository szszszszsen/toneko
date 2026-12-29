//! 여기저기서 쓰는 작은 것들
use serde_json::{Map, Value};
use std::path::{Path, PathBuf};
use std::sync::{Arc, Condvar, Mutex, MutexGuard};
use std::time::Duration;

pub type J = Map<String, Value>;

/// 한 스레드가 도중에 죽어도 나머지는 계속 쓴다
pub fn lock<T>(m: &Mutex<T>) -> MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}
pub fn wait<'a, T>(cv: &Condvar, g: MutexGuard<'a, T>, seconds: f64) -> MutexGuard<'a, T> {
    cv.wait_timeout(g, Duration::from_secs_f64(seconds)).unwrap_or_else(|e| e.into_inner()).0
}

/// exe가 있는 폴더. output.dll과 Toneko Rack.exe, av 폴더가 옆에 있다
pub fn here() -> PathBuf {
    std::env::current_exe().ok().and_then(|p| p.parent().map(Path::to_path_buf)).unwrap_or_default()
}

/// 소수 n자리로. 딱 가운데면 짝수 쪽
pub fn round_to(x: f64, n: usize) -> f64 {
    format!("{x:.n$}").parse::<f64>().map_or(x, |v| if v == 0.0 { 0.0 } else { v })
}

pub fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain([0]).collect()
}

/// 파일의 진짜 이름. 짧은 이름과 바로가기 폴더를 풀고, 대소문자를 디스크에 적힌 대로 한다
pub fn resolve(p: &Path) -> std::io::Result<String> {
    let s = p.canonicalize()?.to_string_lossy().into_owned();
    Ok(if let Some(r) = s.strip_prefix(r"\\?\UNC\") { format!(r"\\{r}") } else { s.strip_prefix(r"\\?\").unwrap_or(&s).to_string() })
}
/// 대소문자가 달라도 같은 이름이 되게 소문자로
pub fn normcase(s: &str) -> String {
    use windows_sys::Win32::Globalization::{LCMapStringEx, LCMAP_LOWERCASE};
    let from: Vec<u16> = s.replace('/', "\\").encode_utf16().collect();
    if from.is_empty() {
        return String::new();
    }
    let mut to = vec![0u16; from.len() + 8];
    let n = unsafe { LCMapStringEx([0u16].as_ptr(), LCMAP_LOWERCASE, from.as_ptr(), from.len() as i32, to.as_mut_ptr(), to.len() as i32, std::ptr::null(), std::ptr::null(), 0) };
    if n <= 0 { s.to_lowercase() } else { String::from_utf16_lossy(&to[..n as usize]) }
}

pub fn hex(b: &[u8]) -> String {
    b.iter().map(|b| format!("{b:02x}")).collect()
}
pub fn sha16(b: &[u8]) -> String {
    use sha2::Digest;
    hex(&sha2::Sha256::digest(b)[..8])
}
/// n바이트의 아무 값
pub fn random(n: usize) -> String {
    use std::hash::{BuildHasher, Hasher};
    let mut out = vec![];
    while out.len() < n {
        out.extend(std::collections::hash_map::RandomState::new().build_hasher().finish().to_le_bytes());
    }
    hex(&out[..n])
}
/// 곡의 id인지 (16진수 열여섯 자리)
pub fn is_id(s: &str) -> bool {
    s.len() == 16 && s.bytes().all(|c| matches!(c, b'0'..=b'9' | b'a'..=b'f'))
}

/// 사람이 읽을 오류의 말만. Windows의 말 뒤에 붙는 "(os error 3)"은 뺀다
pub fn said(e: &std::io::Error) -> String {
    let s = e.to_string();
    s.split(" (os error").next().unwrap_or(&s).to_string()
}

/// 계산이 많은 함수를 두 벌 만든다. AVX2가 있는 CPU에서는 넓은 명령을 쓴 쪽을 부른다. 곱셈과 덧셈의 차례는 같아서 결과도 한 비트까지 같다
#[macro_export]
macro_rules! fast {
    ($(#[$m:meta])* $v:vis fn $name:ident($($a:ident: $t:ty),* $(,)?) $(-> $r:ty)? $b:block) => {
        $(#[$m])*
        $v fn $name($($a: $t),*) $(-> $r)? {
            #[inline(always)]
            fn plain($($a: $t),*) $(-> $r)? $b
            #[target_feature(enable = "avx2")]
            fn wide($($a: $t),*) $(-> $r)? { plain($($a),*) }
            if $crate::util::wide_cpu() { unsafe { wide($($a),*) } } else { plain($($a),*) }
        }
    };
}
#[inline]
pub fn wide_cpu() -> bool {
    #[cfg(feature = "check")]
    {
        static PLAIN: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
        if *PLAIN.get_or_init(|| std::env::var_os("TONEKO_PLAIN").is_some()) {
            return false;
        }
    }
    std::arch::is_x86_feature_detected!("avx2")
}

/// 두 일을 함께 한다. a를 맡는 새 스레드는 재생과 화면에 양보한다
pub fn both<A: Send, B>(a: impl FnOnce() -> A + Send, b: impl FnOnce() -> B) -> (A, B) {
    std::thread::scope(|s| {
        let a = s.spawn(|| {
            set_priority(true);
            a()
        });
        let b = b();
        (a.join().unwrap_or_else(|e| std::panic::resume_unwind(e)), b)
    })
}
/// 0부터 n 앞까지를 이어진 토막 몇 개로 나눠 함께 하고, 차례대로 모은다
pub fn share<R: Send>(threads: usize, n: usize, f: impl Fn(std::ops::Range<usize>) -> R + Sync) -> Vec<R> {
    let k = threads.min(n).max(1);
    std::thread::scope(|s| {
        let all: Vec<_> = (0..k).map(|i| {
            let f = &f;
            s.spawn(move || {
                set_priority(true);
                f(i * n / k..(i + 1) * n / k)
            })
        }).collect();
        all.into_iter().map(|h| h.join().unwrap_or_else(|e| std::panic::resume_unwind(e))).collect()
    })
}

/// 이 스레드가 재생과 화면에 양보하게 한다
pub fn set_priority(low: bool) {
    use windows_sys::Win32::System::Threading::{GetCurrentThread, SetThreadPriority};
    unsafe { SetThreadPriority(GetCurrentThread(), if low { -1 } else { 0 }) };
}

/// 일을 차례로 맡는 스레드 n개. 처음 맡길 때 띄운다
pub struct Pool {
    n: usize,
    q: Mutex<Option<std::sync::mpsc::Sender<Job>>>,
}
type Job = Box<dyn FnOnce() + Send>;
impl Pool {
    pub const fn new(n: usize) -> Pool {
        Pool { n, q: Mutex::new(None) }
    }
    pub fn submit(&self, f: impl FnOnce() + Send + 'static) {
        let mut q = lock(&self.q);
        let to = q.get_or_insert_with(|| {
            let (to, from) = std::sync::mpsc::channel::<Job>();
            let from = Arc::new(Mutex::new(from));
            for _ in 0..self.n {
                let from = from.clone();
                std::thread::spawn(move || loop {
                    let got = lock(&from).recv();
                    let Ok(job) = got else { return };
                    let _ = std::panic::catch_unwind(std::panic::AssertUnwindSafe(job));
                });
            }
            to
        });
        let _ = to.send(Box::new(f));
    }
}

/// 여러 스레드로 f를 하고 결과를 차례대로 모은다
pub fn spread<T: Sync, R: Send>(threads: usize, items: &[T], f: impl Fn(&T) -> R + Sync) -> Vec<R> {
    let (next, out) = (std::sync::atomic::AtomicUsize::new(0), Mutex::new(items.iter().map(|_| None).collect::<Vec<Option<R>>>()));
    std::thread::scope(|s| {
        for _ in 0..threads.min(items.len()) {
            s.spawn(|| loop {
                let i = next.fetch_add(1, std::sync::atomic::Ordering::Relaxed);
                if i >= items.len() {
                    return;
                }
                let r = f(&items[i]);
                lock(&out)[i] = Some(r);
            });
        }
    });
    out.into_inner().unwrap_or_else(|e| e.into_inner()).into_iter().flatten().collect()
}

/// 부모의 입출력을 물려받지 않게 하고 창 없이 띄운다
pub const QUIET: u32 = 0x0800_0000;

/// 시험 빌드에서만: 앞선 단계가 얼마나 걸렸는지 적는다
#[cfg(feature = "check")]
pub fn clock(what: &str) {
    static LAST: Mutex<Option<std::time::Instant>> = Mutex::new(None);
    let (mut l, now) = (lock(&LAST), std::time::Instant::now());
    if let Some(t) = *l {
        println!("{:7.1} ms  {what}", (now - t).as_secs_f64() * 1000.0);
    }
    *l = Some(now);
}
#[cfg(not(feature = "check"))]
pub fn clock(_: &str) {}

pub fn local_time() -> String {
    let mut t = unsafe { std::mem::zeroed() };
    unsafe { windows_sys::Win32::System::SystemInformation::GetLocalTime(&mut t) };
    format!("{:04}-{:02}-{:02} {:02}:{:02}:{:02}", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond)
}
