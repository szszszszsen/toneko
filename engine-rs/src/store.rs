//! 분석 결과를 압축해 저장하고 되돌린다. 값은 하나도 달라지지 않는다.
//!
//! <이름>.z 하나가 분석 결과 하나. 1.6까지는 같은 내용을 압축하지 않은 파일(old)로 두었고, 있으면 그대로 읽는다.
use std::io::{ErrorKind, Read, Write};
use std::path::Path;
use std::time::Duration;

const BINS: usize = 160; // 스펙트로그램 한 프레임의 칸 수 (analyze::SPEC_BINS)
pub const NAMES: [&str; 3] = ["spec", "data", "levels"];

pub fn old(name: &str) -> &'static str {
    match name {
        "spec" => "spec.bin",
        "data" => "data.json",
        _ => "levels.bin",
    }
}

/// 줄과 칸을 바꾼다. 한 줄이 w바이트
fn turn(a: &[u8], w: usize) -> Vec<u8> {
    let h = a.len() / w;
    let mut out = Vec::with_capacity(a.len());
    for x in 0..w {
        out.extend((0..h).map(|y| a[y * w + x]));
    }
    out
}

fn pack(name: &str, raw: &[u8]) -> Vec<u8> {
    let a = match name {
        "spec" => { // 칸마다 바로 앞 프레임과의 차이만 적는다
            let mut a = turn(raw, BINS);
            for row in a.chunks_mut((raw.len() / BINS).max(1)) {
                let mut was = 0;
                for v in row {
                    (*v, was) = (v.wrapping_sub(was), *v);
                }
            }
            a
        }
        "levels" => turn(raw, 4), // float32의 같은 자리 바이트끼리 모은다
        _ => raw.to_vec(),
    };
    let mut z = flate2::write::ZlibEncoder::new(Vec::new(), flate2::Compression::new(6));
    let _ = z.write_all(&a);
    z.finish().unwrap_or_default()
}

fn unpack(name: &str, body: &[u8]) -> Option<Vec<u8>> {
    let mut raw = vec![];
    flate2::read::ZlibDecoder::new(body).read_to_end(&mut raw).ok()?;
    match name {
        "spec" if raw.len() % BINS == 0 => {
            let n = raw.len() / BINS;
            for row in raw.chunks_mut(n.max(1)) {
                let mut at = 0u8;
                for v in row {
                    at = at.wrapping_add(*v);
                    *v = at;
                }
            }
            Some(if n == 0 { raw } else { turn(&raw, n) })
        }
        "levels" if raw.len() % 4 == 0 => Some(if raw.is_empty() { raw } else { let n = raw.len() / 4; turn(&raw, n) }),
        "data" => Some(raw),
        _ => None,
    }
}

pub fn has(d: &Path, name: &str) -> bool {
    d.join(format!("{name}.z")).exists() || d.join(old(name)).exists()
}

/// 압축을 푼 내용. 깨졌으면 그 파일을 지운다
pub fn read(d: &Path, name: &str) -> Option<Vec<u8>> {
    let f = d.join(format!("{name}.z"));
    for _ in 0..2 { // 두 파일을 보는 사이에 옛 파일이 압축되었을 수 있다
        match std::fs::read(&f) {
            Ok(body) => {
                let got = unpack(name, &body);
                if got.is_none() {
                    let _ = std::fs::remove_file(&f); // 다음에 다시 만든다
                }
                return got;
            }
            Err(e) if e.kind() == ErrorKind::NotFound => {
                if let Ok(b) = std::fs::read(d.join(old(name))) {
                    return Some(b);
                }
            }
            Err(_) => return None,
        }
    }
    None
}

/// 분석 데이터의 앞부분만
pub fn head(d: &Path, size: usize) -> Option<String> {
    let mut b = vec![0; size];
    let mut fill = |r: &mut dyn Read| {
        let mut n = 0;
        while n < size {
            match r.read(&mut b[n..]) {
                Ok(0) => break,
                Ok(k) => n += k,
                Err(_) if n > 0 => break,
                Err(_) => return None,
            }
        }
        Some(String::from_utf8_lossy(&b[..n]).into_owned())
    };
    match std::fs::File::open(d.join("data.z")) {
        Ok(f) => fill(&mut flate2::read::ZlibDecoder::new(f.take(1024))),
        Err(e) if e.kind() == ErrorKind::NotFound => fill(&mut std::fs::File::open(d.join(old("data"))).ok()?),
        Err(_) => None,
    }
}

/// 다 쓴 파일로 바꿔치기한다
pub fn place(tmp: &Path, f: &Path) -> std::io::Result<()> {
    for _ in 0..40 { // 화면이 이전 결과를 읽는 중이면 잠깐 기다린다
        match std::fs::rename(tmp, f) {
            Err(e) if e.kind() == ErrorKind::PermissionDenied || e.raw_os_error() == Some(32) => std::thread::sleep(Duration::from_millis(50)),
            r => return r,
        }
    }
    std::fs::rename(tmp, f)
}

pub fn write(d: &Path, name: &str, raw: &[u8]) -> Result<(), String> {
    let tmp = d.join(format!("{name}.tmp"));
    std::fs::write(&tmp, pack(name, raw)).and_then(|_| place(&tmp, &d.join(format!("{name}.z")))).map_err(|e| crate::util::said(&e))?;
    let _ = std::fs::remove_file(d.join(old(name))); // 읽는 중이면 남는다. 새 파일을 먼저 보므로 남아 있어도 된다
    Ok(())
}

/// 옛 파일 하나를 압축한다. 되돌려 같은지 확인한 뒤에만 옛 파일을 지운다. swap: 바꿔치기를 잠금 안에서 하게 해 주는 것
pub fn convert(d: &Path, name: &str, swap: impl FnOnce(&mut dyn FnMut())) {
    let (from, f) = (d.join(old(name)), d.join(format!("{name}.z")));
    let go = || -> std::io::Result<()> { // 없거나, 읽는 중이거나, 반만 쓰인 파일은 다음에 켤 때 다시 본다
        let was = std::fs::metadata(&from)?;
        if !f.exists() {
            let raw = std::fs::read(&from)?;
            let w = match name { "spec" => BINS, "levels" => 4, _ => 1 };
            if raw.len() % w != 0 {
                return Ok(());
            }
            let body = pack(name, &raw);
            if unpack(name, &body).as_ref() != Some(&raw) {
                return Ok(());
            }
            let tmp = d.join(format!("{name}.part"));
            std::fs::write(&tmp, body)?;
            std::fs::File::options().write(true).open(&tmp)?.set_times(std::fs::FileTimes::new().set_accessed(was.accessed()?).set_modified(was.modified()?))?; // 언제 들은 곡인지 남긴다
            let mut r: std::io::Result<bool> = Ok(false);
            swap(&mut || {
                r = (|| {
                    if f.exists() || std::fs::metadata(&from)?.modified()? != was.modified()? { // 그 사이 새로 분석했다
                        std::fs::remove_file(&tmp)?;
                        return Ok(false);
                    }
                    std::fs::rename(&tmp, &f)?;
                    Ok(true)
                })();
            });
            if !r? {
                return Ok(());
            }
        }
        std::fs::remove_file(&from)
    };
    let _ = go();
}
