//! 운영체제마다 다른 것들: Windows. 맥의 것은 os_mac.rs에 같은 이름으로 있다
use std::fs::{File, Metadata};
use std::os::windows::fs::MetadataExt;
use std::os::windows::io::{AsHandle, IntoRawHandle};
use std::os::windows::process::CommandExt;
use std::path::Path;
use std::process::Command;
use windows_sys::Win32::Foundation::FILETIME;
use windows_sys::Win32::Globalization::{LCMapStringEx, LCMAP_LOWERCASE};
use windows_sys::Win32::System::Console::{SetStdHandle, STD_ERROR_HANDLE, STD_OUTPUT_HANDLE};
use windows_sys::Win32::System::SystemInformation::GetLocalTime;
use windows_sys::Win32::System::Threading::{GetCurrentThread, GetSystemTimes, SetThreadPriority};

pub const NAME: &str = "Windows";

/// 부모의 입출력을 물려받지 않게 하고 창 없이 띄운다
const QUIET: u32 = 0x0800_0000;
pub fn quiet(c: &mut Command) -> &mut Command {
    c.creation_flags(QUIET)
}
/// 위와 같고, 다른 일에 양보하게 띄운다
pub fn humble(c: &mut Command) -> &mut Command {
    c.creation_flags(QUIET | 0x4000)
}

/// 이 스레드가 재생과 화면에 양보하게 한다
pub fn set_priority(low: bool) {
    unsafe { SetThreadPriority(GetCurrentThread(), if low { -1 } else { 0 }) };
}

/// 대소문자가 달라도 같은 이름이 되게 소문자로
pub fn normcase(s: &str) -> String {
    let from: Vec<u16> = s.replace('/', "\\").encode_utf16().collect();
    if from.is_empty() {
        return String::new();
    }
    let mut to = vec![0u16; from.len() + 8];
    let n = unsafe { LCMapStringEx([0u16].as_ptr(), LCMAP_LOWERCASE, from.as_ptr(), from.len() as i32, to.as_mut_ptr(), to.len() as i32, std::ptr::null(), std::ptr::null(), 0) };
    if n <= 0 { s.to_lowercase() } else { String::from_utf16_lossy(&to[..n as usize]) }
}

/// 이 스레드가 소리를 다루므로 먼저 돌게 한다
#[cfg(feature = "check")]
pub fn urgent() {
    unsafe { SetThreadPriority(GetCurrentThread(), 2) };
}

/// 이 엔진을 띄운 화면 프로그램
pub fn parent() -> u32 {
    use windows_sys::Win32::{Foundation::CloseHandle, System::Diagnostics::ToolHelp::*};
    unsafe {
        let (me, h) = (std::process::id(), CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0));
        let mut e: PROCESSENTRY32W = std::mem::zeroed();
        e.dwSize = std::mem::size_of::<PROCESSENTRY32W>() as u32;
        let (mut more, mut out) = (Process32FirstW(h, &mut e), 0);
        while more != 0 {
            if e.th32ProcessID == me {
                out = e.th32ParentProcessID;
                break;
            }
            more = Process32NextW(h, &mut e);
        }
        CloseHandle(h);
        out
    }
}

pub fn local_time() -> String {
    let mut t = unsafe { std::mem::zeroed() };
    unsafe { GetLocalTime(&mut t) };
    format!("{:04}-{:02}-{:02} {:02}:{:02}:{:02}", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond)
}

/// 컴퓨터 전체의 (쉰 시간, 모든 시간)
pub fn cpu_times() -> (f64, f64) {
    let mut v = [FILETIME { dwLowDateTime: 0, dwHighDateTime: 0 }; 3];
    let p = v.as_mut_ptr();
    unsafe { GetSystemTimes(p, p.add(1), p.add(2)) };
    let n = |f: FILETIME| ((f.dwHighDateTime as u64) << 32 | f.dwLowDateTime as u64) as f64;
    (n(v[0]), n(v[1]) + n(v[2]))
}

/// 고친 시각 (1970년부터의 나노초)
pub fn changed_at(m: &Metadata) -> i128 {
    (m.last_write_time() as i128 - 116_444_736_000_000_000) * 100
}

/// 이제부터 찍는 글이 모두 이 파일로 가게 한다
pub fn log_to(f: File) {
    let h = f.into_raw_handle();
    unsafe {
        SetStdHandle(STD_ERROR_HANDLE, h);
        SetStdHandle(STD_OUTPUT_HANDLE, h);
    }
}
/// 원래의 표준 출력을 돌려주고, 이제부터 찍는 글은 버린다
pub fn take_stdout() -> Option<File> {
    let out = std::io::stdout().as_handle().try_clone_to_owned().map(File::from).ok()?;
    if let Ok(nul) = File::options().write(true).open("NUL") {
        unsafe { SetStdHandle(STD_OUTPUT_HANDLE, nul.into_raw_handle()) };
    }
    Some(out)
}

/// FFmpeg이 든 폴더를 알려 준다
pub fn av_folder(p: &Path) {
    use std::os::windows::ffi::OsStrExt;
    extern "C" {
        fn tk_folder(w: *const u16);
    }
    let w: Vec<u16> = p.as_os_str().encode_wide().chain([0]).collect();
    unsafe { tk_folder(w.as_ptr()) }
}
