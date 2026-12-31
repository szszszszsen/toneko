//! 엔진과 이펙트 랙 프로그램(host)을 잇는 끈: 소리를 주고받는 공유 메모리와, 서로를 깨우는 신호. 두 프로그램이 이 파일을 함께 쓴다.
//! 맥에서는 이름 없는 공유 메모리와 소켓 한 쌍을 띄울 때 물려준다. 랙이 죽으면 소켓이 닫혀 바로 안다.
//! Windows의 것은 시험용이다. rack.cs, vst.cs와 같은 이름과 자리를 쓰므로 어느 쪽과도 이어진다.
#![allow(dead_code)]
use std::ffi::c_void;
use std::sync::atomic::{AtomicI32, Ordering::SeqCst};

pub const BLOCK: usize = 512; // 한 번에 주고받는 가장 큰 묶음 (프레임)
// 공유 메모리 머리의 자리
pub const KIND: usize = 0; // 1 소리, 2 새 순서를 쓰거나 샘플레이트를 바꾼다
pub const FRAMES: usize = 1;
pub const RATE: usize = 2;
pub const LATENCY: usize = 3;
pub const VERSION: usize = 4;
pub const WANT: usize = 5;
pub const ACTIVE: usize = 6;
pub const INAUDIO: usize = 7;
pub const INMAIN: usize = 8;
const HEAD: usize = 4096;
const SIZE: usize = HEAD + BLOCK * 16;

#[derive(PartialEq, Clone, Copy, Debug)]
pub enum Got {
    Done,
    Late,
    Dead,
}
pub struct Link {
    p: *mut u8,
    ends: ends::Ends,
}
unsafe impl Send for Link {}
unsafe impl Sync for Link {}
impl Link {
    pub fn head(&self, i: usize) -> i32 {
        unsafe { (*(self.p as *const AtomicI32).add(i)).load(SeqCst) }
    }
    pub fn put(&self, i: usize, v: i32) {
        unsafe { (*(self.p as *const AtomicI32).add(i)).store(v, SeqCst) }
    }
    pub fn add(&self, i: usize) {
        unsafe { (*(self.p as *const AtomicI32).add(i)).fetch_add(1, SeqCst) };
    }
    /// 플러그인에 들어갈 소리 (좌우 번갈아 BLOCK 프레임). 신호를 받은 쪽만 만진다
    #[allow(clippy::mut_from_ref)]
    pub fn input(&self) -> &mut [f32] {
        unsafe { std::slice::from_raw_parts_mut(self.p.add(HEAD) as *mut f32, BLOCK * 2) }
    }
    /// 플러그인에서 나온 소리
    #[allow(clippy::mut_from_ref)]
    pub fn output(&self) -> &mut [f32] {
        unsafe { std::slice::from_raw_parts_mut(self.p.add(HEAD + BLOCK * 8) as *mut f32, BLOCK * 2) }
    }
    // 엔진 쪽
    pub fn make(name: &str) -> Result<Link, String> {
        let (p, ends) = ends::make(name)?;
        Ok(Link { p, ends })
    }
    /// 띄울 프로그램에 이 끈을 물려준다. 첫 인자가 된다
    pub fn lend(&self, c: &mut std::process::Command) { self.ends.lend(c) }
    /// 띄운 뒤에
    pub fn lent(&self, pid: u32) { self.ends.lent(pid) }
    pub fn go(&self) { self.ends.go() }
    pub fn wait(&self, ms: i32) -> Got { self.ends.wait(ms) }
    // 랙 쪽
    pub fn join(arg: &str) -> Result<Link, String> {
        let (p, ends) = ends::join(arg)?;
        Ok(Link { p, ends })
    }
    /// 할 일이 올 때까지 기다린다. 엔진이 끝났으면 false
    pub fn next(&self) -> bool { self.ends.next() }
    pub fn done(&self) { self.ends.done() }
}
impl Drop for Link {
    fn drop(&mut self) {
        self.ends.close(self.p as *mut c_void);
    }
}

#[cfg(unix)]
mod ends {
    use super::*;
    use std::ffi::{c_char, c_int};
    use std::sync::Mutex;
    #[repr(C)]
    struct Poll {
        fd: c_int,
        want: i16,
        got: i16,
    }
    extern "C" {
        fn shm_open(name: *const c_char, how: c_int, ...) -> c_int;
        fn shm_unlink(name: *const c_char) -> c_int;
        fn ftruncate(fd: c_int, size: i64) -> c_int;
        fn mmap(at: *mut c_void, size: usize, prot: c_int, flags: c_int, fd: c_int, off: i64) -> *mut c_void;
        fn munmap(at: *mut c_void, size: usize) -> c_int;
        fn socketpair(domain: c_int, kind: c_int, protocol: c_int, to: *mut c_int) -> c_int;
        fn fcntl(fd: c_int, what: c_int, ...) -> c_int;
        fn poll(p: *mut Poll, n: u32, ms: c_int) -> c_int;
        fn read(fd: c_int, to: *mut c_void, n: usize) -> isize;
        fn write(fd: c_int, from: *const c_void, n: usize) -> isize;
        fn close(fd: c_int) -> c_int;
    }
    pub struct Ends {
        fd: c_int,
        give: Mutex<Option<[c_int; 2]>>, // 물려줄 공유 메모리와 소켓
    }
    fn map(fd: c_int) -> Result<*mut u8, String> {
        let p = unsafe { mmap(std::ptr::null_mut(), SIZE, 1 | 2, 1, fd, 0) };
        if p as isize == -1 { Err("Couldn't share memory".into()) } else { Ok(p as *mut u8) }
    }
    pub fn make(_: &str) -> Result<(*mut u8, Ends), String> {
        use std::hash::{BuildHasher, Hasher};
        let n = std::collections::hash_map::RandomState::new().build_hasher().finish();
        let name = format!("/toneko-{n:016x}\0"); // 맥은 이름이 31자를 넘으면 안 된다
        unsafe {
            let m = shm_open(name.as_ptr() as *const c_char, 2 | 0x200 | 0x800, 0o600 as c_int); // 읽고 쓰기, 새로 만들기
            if m < 0 {
                return Err("Couldn't share memory".into());
            }
            shm_unlink(name.as_ptr() as *const c_char);
            let mut s = [-1; 2];
            let p = if ftruncate(m, SIZE as i64) == 0 { map(m) } else { Err("Couldn't share memory".into()) };
            let (Ok(p), 0) = (p, socketpair(1, 1, 0, s.as_mut_ptr())) else {
                close(m);
                return Err("Couldn't share memory".into());
            };
            for f in [m, s[0], s[1]] { // 다른 프로그램을 띄울 때 딸려 가지 않게. 물려줄 것은 lend에서 푼다
                fcntl(f, 2, 1 as c_int);
            }
            Ok((p, Ends { fd: s[0], give: Mutex::new(Some([m, s[1]])) }))
        }
    }
    pub fn join(arg: &str) -> Result<(*mut u8, Ends), String> {
        let f: Vec<c_int> = arg.split(',').filter_map(|v| v.parse().ok()).collect();
        let [m, s] = f[..] else { return Err("bad argument".into()) };
        let p = map(m)?;
        unsafe {
            close(m);
            fcntl(s, 2, 1 as c_int);
        }
        Ok((p, Ends { fd: s, give: Mutex::new(None) }))
    }
    impl Ends {
        pub fn lend(&self, c: &mut std::process::Command) {
            use std::os::unix::process::CommandExt;
            let Some([m, s]) = *self.give.lock().unwrap() else { return };
            c.arg(format!("{m},{s}"));
            unsafe {
                c.pre_exec(move || {
                    fcntl(m, 2, 0 as c_int);
                    fcntl(s, 2, 0 as c_int);
                    Ok(())
                });
            }
        }
        pub fn lent(&self, _: u32) {
            if let Some(f) = self.give.lock().unwrap().take() { // 이쪽에도 열려 있으면 랙이 죽어도 소켓이 닫히지 않는다
                f.iter().for_each(|f| unsafe { close(*f); });
            }
        }
        fn send(&self) {
            unsafe { write(self.fd, b"." as *const u8 as *const c_void, 1) };
        }
        fn take(&self) -> bool {
            let mut b = 0u8;
            loop {
                let n = unsafe { read(self.fd, &mut b as *mut u8 as *mut c_void, 1) };
                if n >= 0 || std::io::Error::last_os_error().kind() != std::io::ErrorKind::Interrupted {
                    return n == 1;
                }
            }
        }
        pub fn go(&self) { self.send() }
        pub fn wait(&self, ms: i32) -> Got {
            let mut p = Poll { fd: self.fd, want: 1, got: 0 };
            if unsafe { poll(&mut p, 1, ms) } <= 0 {
                return Got::Late;
            }
            if self.take() { Got::Done } else { Got::Dead }
        }
        pub fn next(&self) -> bool { self.take() }
        pub fn done(&self) { self.send() }
        pub fn close(&self, p: *mut c_void) {
            self.lent(0);
            unsafe {
                close(self.fd);
                munmap(p, SIZE);
            }
        }
    }
}

#[cfg(windows)]
mod ends {
    use super::*;
    use std::sync::atomic::AtomicIsize;
    type H = *mut c_void;
    extern "system" {
        fn CreateFileMappingW(f: H, a: H, prot: u32, hi: u32, lo: u32, name: *const u16) -> H;
        fn OpenFileMappingW(how: u32, inherit: i32, name: *const u16) -> H;
        fn MapViewOfFile(m: H, how: u32, hi: u32, lo: u32, n: usize) -> H;
        fn UnmapViewOfFile(p: H) -> i32;
        fn CreateEventW(a: H, manual: i32, set: i32, name: *const u16) -> H;
        fn OpenEventW(how: u32, inherit: i32, name: *const u16) -> H;
        fn SetEvent(e: H) -> i32;
        fn OpenProcess(how: u32, inherit: i32, pid: u32) -> H;
        fn WaitForMultipleObjects(n: u32, h: *const H, all: i32, ms: u32) -> u32;
        fn CloseHandle(h: H) -> i32;
    }
    pub struct Ends {
        name: String,
        map: H,
        go: H,
        done: H,
        host: AtomicIsize,
    }
    fn wide(s: &str) -> Vec<u16> {
        s.encode_utf16().chain([0]).collect()
    }
    fn all(name: &str, map: H, go: H, done: H) -> Result<(*mut u8, Ends), String> {
        let p = unsafe { MapViewOfFile(map, 6, 0, 0, SIZE) } as *mut u8;
        if p.is_null() || go.is_null() || done.is_null() {
            return Err("Couldn't share memory".into());
        }
        Ok((p, Ends { name: name.into(), map, go, done, host: AtomicIsize::new(0) }))
    }
    pub fn make(name: &str) -> Result<(*mut u8, Ends), String> {
        let no = std::ptr::null_mut();
        unsafe { all(name, CreateFileMappingW(-1isize as H, no, 4, 0, SIZE as u32, wide(name).as_ptr()), CreateEventW(no, 0, 0, wide(&format!("{name}-go")).as_ptr()), CreateEventW(no, 0, 0, wide(&format!("{name}-done")).as_ptr())) }
    }
    pub fn join(name: &str) -> Result<(*mut u8, Ends), String> {
        unsafe { all(name, OpenFileMappingW(6, 0, wide(name).as_ptr()), OpenEventW(0x100002, 0, wide(&format!("{name}-go")).as_ptr()), OpenEventW(0x100002, 0, wide(&format!("{name}-done")).as_ptr())) }
    }
    impl Ends {
        pub fn lend(&self, c: &mut std::process::Command) {
            c.arg(&self.name);
        }
        pub fn lent(&self, pid: u32) {
            self.host.store(unsafe { OpenProcess(0x100000, 0, pid) } as isize, SeqCst);
        }
        pub fn go(&self) {
            unsafe { SetEvent(self.go) };
        }
        pub fn wait(&self, ms: i32) -> Got {
            let h = [self.done, self.host.load(SeqCst) as H];
            match unsafe { WaitForMultipleObjects(if h[1].is_null() { 1 } else { 2 }, h.as_ptr(), 0, ms as u32) } {
                0 => Got::Done,
                1 => Got::Dead,
                _ => Got::Late,
            }
        }
        pub fn next(&self) -> bool {
            unsafe { WaitForMultipleObjects(1, &self.go, 0, u32::MAX) == 0 }
        }
        pub fn done(&self) {
            unsafe { SetEvent(self.done) };
        }
        pub fn close(&self, p: *mut c_void) {
            unsafe {
                UnmapViewOfFile(p);
                for h in [self.map, self.go, self.done, self.host.load(SeqCst) as H] {
                    if !h.is_null() {
                        CloseHandle(h);
                    }
                }
            }
        }
    }
}
