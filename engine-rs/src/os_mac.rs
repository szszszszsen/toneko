//! 운영체제마다 다른 것들: 맥. Windows의 것은 os_win.rs에 같은 이름으로 있다
use std::ffi::{c_char, c_int, c_long};
use std::fs::{File, Metadata};
use std::os::fd::{AsFd, AsRawFd};
use std::os::unix::fs::MetadataExt;
use std::path::Path;
use std::process::Command;
use std::sync::OnceLock;

#[repr(C)]
struct Tm {
    sec: c_int,
    min: c_int,
    hour: c_int,
    day: c_int,
    month: c_int,
    year: c_int,
    weekday: c_int,
    yearday: c_int,
    summer: c_int,
    offset: c_long,
    zone: *const c_char,
}
extern "C" {
    fn time(t: *mut i64) -> i64;
    fn localtime_r(t: *const i64, to: *mut Tm) -> *mut Tm;
    fn dup2(from: c_int, to: c_int) -> c_int;
    fn pthread_set_qos_class_self_np(class: u32, relative: c_int) -> c_int;
    fn setpriority(which: c_int, who: u32, value: c_int) -> c_int;
    fn mach_host_self() -> u32;
    fn host_statistics(host: u32, what: c_int, to: *mut u32, count: *mut u32) -> c_int;
}

pub const NAME: &str = "Mac";

pub fn quiet(c: &mut Command) -> &mut Command {
    c
}
/// 다른 일에 양보하게 띄운다
pub fn humble(c: &mut Command) -> &mut Command {
    use std::os::unix::process::CommandExt;
    unsafe {
        c.pre_exec(|| {
            setpriority(0, 0, 10);
            Ok(())
        })
    }
}
/// 이 스레드가 소리를 다루므로 먼저 돌게 한다
pub fn urgent() {
    unsafe { pthread_set_qos_class_self_np(0x21, 0) };
}
/// 이 엔진을 띄운 화면 프로그램
pub fn parent() -> u32 {
    std::os::unix::process::parent_id()
}

/// 이 스레드가 재생과 화면에 양보하게 한다
pub fn set_priority(low: bool) {
    unsafe { pthread_set_qos_class_self_np(if low { 0x15 } else { 0x19 }, 0) };
}

/// resolve()가 디스크에 적힌 이름을 그대로 돌려주므로 바꿀 것이 없다
pub fn normcase(s: &str) -> String {
    s.into()
}

pub fn local_time() -> String {
    unsafe {
        let (now, mut t) = (time(std::ptr::null_mut()), std::mem::zeroed::<Tm>());
        localtime_r(&now, &mut t);
        format!("{:04}-{:02}-{:02} {:02}:{:02}:{:02}", t.year + 1900, t.month + 1, t.day, t.hour, t.min, t.sec)
    }
}

/// 컴퓨터 전체의 (쉰 시간, 모든 시간)
pub fn cpu_times() -> (f64, f64) {
    static HOST: OnceLock<u32> = OnceLock::new();
    let (mut v, mut n) = ([0u32; 4], 4); // 사용자, 시스템, 쉼, nice
    unsafe { host_statistics(*HOST.get_or_init(|| mach_host_self()), 3, v.as_mut_ptr(), &mut n) };
    (v[2] as f64, v.iter().map(|v| *v as f64).sum())
}

/// 고친 시각 (1970년부터의 나노초)
pub fn changed_at(m: &Metadata) -> i128 {
    m.mtime() as i128 * 1_000_000_000 + m.mtime_nsec() as i128
}

/// 이제부터 찍는 글이 모두 이 파일로 가게 한다
pub fn log_to(f: File) {
    unsafe {
        dup2(f.as_raw_fd(), 1);
        dup2(f.as_raw_fd(), 2);
    }
}
/// 원래의 표준 출력을 돌려주고, 이제부터 찍는 글은 버린다
pub fn take_stdout() -> Option<File> {
    let out = std::io::stdout().as_fd().try_clone_to_owned().map(File::from).ok()?;
    if let Ok(nul) = File::options().write(true).open("/dev/null") {
        unsafe { dup2(nul.as_raw_fd(), 1) };
    }
    Some(out)
}

/// 맥에서는 FFmpeg이 엔진 안에 들어 있다
pub fn av_folder(_: &Path) {}
