//! 음원 하나를 분석해 화면이 쓰는 data.z, spec.z를 만든다 (store.rs)
use crate::av::{Bad, File, Resampler, Soxr};
use crate::num::{self, argmax, geomspace, left, linspace, mirror, percentile32};
use crate::util::{both, lock, round_to, share};
use crate::worker::Asked;
use crate::{beats, store};
use realfft::num_complex::Complex;
use realfft::RealFftPlanner;
use serde_json::{json, Value};
use std::collections::HashMap;
use std::path::Path;
use std::sync::atomic::Ordering::Relaxed;
use std::sync::{Arc, Mutex, Weak};

pub const DATA_VERSION: u32 = 2; // 분석 결과의 버전. 올리면 이미 분석한 곡도 다음에 재생할 때 다시 분석한다
pub const TURNS: u32 = 6; // 변속을 따라가는 방식(turns.rs)과 마디 첫 박을 다시 고르는 방식(beats.rs의 reseat)의 번호. 다르면 재생할 때 뒤에서 박자만 다시 본다
pub const KICKS: u32 = 1; // 킥을 찾는 방식(kicks.rs)의 번호

pub const SR: usize = 44100;
const HOP: usize = 1024;
const TAU: f64 = std::f64::consts::TAU;

#[derive(Debug)]
pub enum Quit {
    Stopped, // 더 필요 없어져 도중에 그만두었다
    Error(String),
}
impl From<String> for Quit {
    fn from(e: String) -> Quit {
        Quit::Error(e)
    }
}
impl From<&str> for Quit {
    fn from(e: &str) -> Quit {
        Quit::Error(e.into())
    }
}
pub fn check(asked: &Asked) -> Result<(), Quit> {
    if asked.load(Relaxed) { Err(Quit::Stopped) } else { Ok(()) }
}

/// 음원 전체를 채널마다 푼다. most: 앞의 몇 채널만
fn unfold(path: &str, mode: i32, rate: u32, most: usize, asked: &Asked) -> Result<(Vec<Vec<f32>>, u32), Quit> {
    let mut f = File::whole(path)?;
    if !f.has_audio() {
        return Err("This file has no audio.".into());
    }
    let (mut rs, mut y, mut hz) = (Resampler::new(mode, rate), Vec::<Vec<f32>>::new(), rate);
    loop {
        check(asked)?;
        let frame = f.next()?;
        if let (0, Some(f)) = (hz, &frame) {
            hz = f.shape().rate;
        }
        let parts = rs.push(frame.as_ref()).map_err(|e| match e {
            Bad::Changed => "Frame does not match AudioResampler setup.".to_string(),
            Bad::Other(e) => e,
        })?;
        if y.is_empty() {
            let room = f.info().map_or(0.0, |i| (i.duration as f64 / 1e6 + 1.0).clamp(0.0, 1800.0)) * hz as f64; // 자라며 옮겨 담지 않게 미리 잡는다
            y = parts.iter().take(most).map(|_| Vec::with_capacity(room as usize)).collect();
        }
        for (to, p) in y.iter_mut().zip(parts) {
            to.extend_from_slice(p);
        }
        if frame.is_none() {
            return Ok((y, hz));
        }
    }
}
/// 44100Hz 좌우 두 채널
pub fn decode(path: &str, asked: &Asked) -> Result<Vec<Vec<f32>>, Quit> {
    let y = unfold(path, 2, SR as u32, 2, asked)?.0;
    if y.first().map_or(0, Vec::len) < SR * 5 {
        return Err("Audio shorter than 5 seconds can't be analyzed.".into());
    }
    Ok(y)
}
/// decode의 결과를 함께 쓴다. 새 곡을 틀면 분석과 킥 찾기가 같은 곡을 거의 동시에 풀기 때문이다. 아무도 쓰지 않으면 바로 사라진다
pub fn decoded(path: &str, asked: &Asked) -> Result<Arc<Vec<Vec<f32>>>, Quit> {
    type Slot = Arc<Mutex<Weak<Vec<Vec<f32>>>>>;
    static ALL: Mutex<Vec<(String, Slot)>> = Mutex::new(vec![]);
    let m = std::fs::metadata(path).map_err(|e| crate::util::said(&e))?;
    let key = format!("{path}|{}|{:?}", m.len(), m.modified().ok());
    let slot = {
        let mut all = lock(&ALL);
        all.retain(|(k, s)| *k == key || Arc::strong_count(s) > 1 || lock(s).strong_count() > 0);
        match all.iter().find(|s| s.0 == key) {
            Some(s) => s.1.clone(),
            None => {
                all.push((key, Slot::default()));
                all[all.len() - 1].1.clone()
            }
        }
    };
    let mut held = lock(&slot); // 다른 일이 풀고 있으면 끝나기를 기다린다
    check(asked)?;
    if let Some(y) = held.upgrade() {
        return Ok(y);
    }
    let y = Arc::new(decode(path, asked)?);
    *held = Arc::downgrade(&y);
    Ok(y)
}
pub fn mono(y: &[Vec<f32>]) -> Vec<f32> {
    y[0].iter().zip(&y[1]).map(|(a, b)| (a + b) / 2.0).collect()
}

// ---------- TP, RMS MAX ----------
/// 0.02초마다의 [true peak, 평균 제곱] (float32, 1.0 = 0dB). 원본 샘플레이트 그대로, 자르지 않은 신호를 잰다.
/// true peak은 4배로 촘촘히 이어(Blackman 창 sinc, 위상당 12탭) 좌우 가운데 큰 값. 평균 제곱은 좌우 평균, 필터 없음. 다 차지 않은 마지막 칸은 NaN
pub fn levels(path: &str, asked: &Asked) -> Result<Vec<f32>, Quit> {
    let (y, sr) = unfold(path, 0, 0, 2, asked)?;
    let size = y.first().map_or(0, Vec::len);
    if size == 0 {
        return Err("This file has no audio.".into());
    }
    let h: Vec<f64> = (0..48).map(|n| {
        let (n, x) = (n as f64, (n as f64 - 23.5) / 4.0 * std::f64::consts::PI);
        x.sin() / x * (0.42 - 0.5 * (TAU * n / 47.0).cos() + 0.08 * (2.0 * TAU * n / 47.0).cos())
    }).collect();
    let taps: Vec<Vec<f64>> = (0..4).map(|p| {
        let t: Vec<f64> = h.iter().skip(p).step_by(4).copied().collect();
        let s: f64 = t.iter().sum();
        t.iter().map(|v| v / s).collect()
    }).collect();
    let sr = sr as f64;
    let mut at: Vec<usize> = (0..(size as f64 / sr * 50.0).ceil() as usize).map(|i| (i as f64 * sr / 50.0).ceil() as usize).filter(|a| *a < size).collect();
    let n = at.len();
    at.push(size);
    let part = |i: usize| -> Result<Vec<f32>, Quit> { // 10초씩. 앞 11표본은 필터가 이어지는 부분
        check(asked)?;
        let mut out = Vec::with_capacity(1000);
        let last = (i + 500).min(n);
        let (from, to) = (at[i], at[last]);
        let lead = from.min(11);
        let mut top = vec![0.0f64; to - from];
        for ch in &y {
            let x: Vec<f64> = std::iter::repeat_n(0.0, 11 - lead).chain(ch[from - lead..to].iter().map(|v| *v as f64)).collect();
            for (t, v) in top.iter_mut().zip(&x[11..]) {
                *t = t.max(v.abs());
            }
            if sr < 176400.0 {
                for w in &taps {
                    between(&mut top, &x, w);
                }
            }
        }
        for k in i..last {
            let (a, b) = (at[k], at[k + 1]);
            let square: f64 = (a..b).map(|s| y.iter().map(|c| c[s] as f64 * c[s] as f64).sum::<f64>() / y.len() as f64).sum();
            out.push(num::max(&top[a - from..b - from]) as f32);
            out.push((square / (b - a) as f64) as f32);
        }
        Ok(out)
    };
    let all = share(3, n.div_ceil(500), |r| r.map(|k| part(k * 500)).collect::<Result<Vec<_>, _>>().map(|v| v.concat()));
    let mut out = all.into_iter().collect::<Result<Vec<_>, _>>()?.concat();
    if (size as f64) < n as f64 * sr / 50.0 {
        *out.last_mut().unwrap() = f32::NAN;
    }
    Ok(out)
}

crate::fast! {
/// 표본 사이를 필터 w로 이어 본 값이 더 크면 top에 적는다. 여덟 자리씩 함께 센다
fn between(top: &mut [f64], x: &[f64], w: &[f64]) {
    let n = top.len();
    let mut i = 0;
    while i + 8 <= n {
        let (mut s, x) = ([0.0f64; 8], &x[i..i + 19]);
        for k in 0..12 {
            for l in 0..8 {
                s[l] += w[11 - k] * x[k + l];
            }
        }
        for l in 0..8 {
            top[i + l] = top[i + l].max(s[l].abs());
        }
        i += 8;
    }
    for i in i..n {
        let mut s = 0.0;
        for k in 0..12 {
            s += w[11 - k] * x[i + k];
        }
        top[i] = top[i].max(s.abs());
    }
}
}

// ---------- 파일 정보 ----------
fn korean(b: &[u8]) -> Option<String> {
    encoding_rs::EUC_KR.decode_without_bom_handling_and_without_replacement(b).map(|s| s.into_owned())
}
/// 태그의 바이트를 글로. UTF-8이 아니면 옛 한글 태그(CP949)로 보고, CP949가 UTF-8로 한 번 더 바뀌어 있어도 되돌린다
fn fix_text(raw: &[u8]) -> String {
    let v = match std::str::from_utf8(raw) {
        Ok(s) => s.to_string(),
        Err(_) => korean(raw).unwrap_or_else(|| raw.iter().map(|b| *b as char).collect()),
    };
    let v = v.replace('\0', " ").trim().to_string();
    let bytes: Option<Vec<u8>> = v.chars().map(|c| u8::try_from(c as u32).ok()).collect();
    match bytes.and_then(|b| korean(&b)) {
        Some(k) if k.chars().any(|c| ('가'..='힣').contains(&c)) => k,
        _ => v,
    }
}

/// 첫 프레임의 Xing/LAME 정보에서 (프로필, 인코더)를 읽는다
fn mp3_header(path: &str) -> (String, String) {
    use std::io::{Read, Seek, SeekFrom};
    let read = || -> std::io::Result<Vec<u8>> {
        let (mut f, mut h, mut d) = (std::fs::File::open(path)?, [0; 10], vec![]);
        let _ = f.read(&mut h)?;
        let skip = if &h[..3] == b"ID3" { 10 + h[6..].iter().fold(0u64, |s, b| s << 7 | (b & 127) as u64) } else { 0 };
        f.seek(SeekFrom::Start(skip))?;
        f.take(8192).read_to_end(&mut d)?;
        Ok(d)
    };
    let mut d: Vec<u8> = read().unwrap_or_default();
    let find = |w: &[u8]| d.windows(4).position(|p: &[u8]| p == w);
    let Some(i) = find(b"Xing").max(find(b"Info")) else { return Default::default() };
    d.extend([0; 128]); // 정보가 읽은 부분의 끝에 걸렸다
    let int = |at: usize| u32::from_be_bytes(d[at..at + 4].try_into().unwrap());
    let flags = int(i + 4);
    let mut at = i + 8 + 4 * (flags & 1) as usize + 4 * (flags >> 1 & 1) as usize + 100 * (flags >> 2 & 1) as usize;
    let mut quality = None;
    if flags & 8 != 0 {
        quality = Some(int(at));
        at += 4;
    }
    let tag = &d[at..at + 10];
    let tool = if [b"LAME", b"Lavc", b"Lavf", b"GOGO"].contains(&tag[..4].try_into().unwrap()) { tag[..9].iter().filter(|b| b.is_ascii()).map(|b| *b as char).collect::<String>().trim_matches(['\0', ' ', '.', 'U']).to_string() } else { String::new() };
    let lame = tool.starts_with("LAME");
    let method = if lame { tag[9] & 15 } else { 0 };
    let profile = if &d[i..i + 4] == b"Info" || matches!(method, 1 | 8) { "CBR".into() } else if matches!(method, 2 | 9) { "ABR".into() } else {
        match quality { Some(q @ 1..=100) if lame => format!("VBR V{}", (100 - q) / 10), _ => "VBR".into() }
    };
    (profile, tool)
}

/// 재생목록과 METADATA 패널에 쓰는 파일 정보. 태그가 없으면 빈 문자열
pub fn probe(path: &str) -> Result<Value, String> {
    let f = File::open(path)?;
    let i = f.info().ok_or("This file has no audio.")?;
    let tags: HashMap<String, String> = [false, true].iter().flat_map(|w| f.tags(*w)).map(|(k, v)| (k.to_lowercase(), fix_text(&v))).collect();
    drop(f);
    let tag = |k: &str| tags.get(k).map_or("", String::as_str);
    let any = |l: &[&str]| l.iter().map(|k| tag(k)).find(|v| !v.is_empty()).unwrap_or("").to_string();
    let rate = if i.video && i.codec_rate != 0 { i.codec_rate } else if i.bit_rate != 0 { i.bit_rate } else { i.codec_rate };
    let (mut codec, mut profile, mut tool, mut lossless) = (i.codec.to_uppercase(), i.profile.unwrap_or_default(), String::new(), false);
    if i.codec.starts_with("mp3") {
        codec = "MP3".into();
        (profile, tool) = mp3_header(path);
    } else if i.codec.starts_with("pcm") {
        (codec, lossless, profile) = ("PCM".into(), true, String::new());
        let b = i.codec.as_bytes();
        if let Some(k) = (0..b.len() - 1).find(|k| matches!(b[*k], b's' | b'f' | b'u') && b[k + 1].is_ascii_digit()) {
            let n: String = i.codec[k + 1..].chars().take_while(char::is_ascii_digit).collect();
            profile = format!("{n}-bit{}", if b[k] == b'f' { " float" } else { "" });
        }
    } else if i.codec == "flac" || i.codec == "alac" {
        lossless = true;
        profile = format!("{}-bit", if i.bits == 32 && i.format.starts_with("s32") { 24 } else { i.bits });
    }
    if tool.is_empty() || tool.starts_with("Lav") {
        tool = any(&["encoder", "encoded_by", "software"]);
    }
    let name = Path::new(path);
    let part = |s: Option<&std::ffi::OsStr>| s.map_or(String::new(), |s| s.to_string_lossy().into_owned());
    let title = if tag("title").is_empty() { part(name.file_stem()) } else { tag("title").into() };
    Ok(json!({"title": title, "artist": tag("artist"), "album": tag("album"), "albumArtist": tag("album_artist"), "track": any(&["track", "tracknumber"]), "disc": tag("disc"),
        "ext": part(name.extension()).to_lowercase(), "codec": codec, "profile": profile, "lossless": lossless, "tool": tool,
        "dur": round_to(i.duration as f64 / 1e6, 3), "rate": i.hz, "channels": i.channels, "kbps": (rate as f64 / 1000.0).round_ties_even() as i64}))
}

// ---------- 스펙트로그램 ----------
const SPEC_BINS: usize = 160;
const SPEC_FPS: usize = 50;

crate::fast! {
fn windowed(to: &mut [f32], x: &[f32], w: &[f32]) {
    for ((a, x), w) in to.iter_mut().zip(x).zip(w) {
        *a = x * w;
    }
}
}
crate::fast! {
fn sizes(m: &mut [f32], s: &[Complex<f32>]) {
    for (m, c) in m.iter_mut().zip(s) {
        *m = (c.re * c.re + c.im * c.im).sqrt();
    }
}
}
/// hop마다 창 n짜리 소리의 주파수별 크기를 f(프레임, 크기들)에 넘긴다. 곡 전체를 한꺼번에 담지 않아 메모리를 적게 쓴다
pub fn stft(x: &[f32], n: usize, hop: usize, asked: &Asked, mut f: impl FnMut(usize, &[f32])) -> Result<(), Quit> {
    let win: Vec<f32> = (0..n).map(|i| (0.5 - 0.5 * (TAU * i as f64 / n as f64).cos()) as f32).collect();
    let go = RealFftPlanner::<f32>::new().plan_fft_forward(n);
    let (mut a, mut s, mut work, mut m) = (go.make_input_vec(), go.make_output_vec(), go.make_scratch_vec(), vec![0.0f32; n / 2 + 1]);
    for i in 0..x.len() / hop + 1 {
        if i % 256 == 0 {
            check(asked)?;
        }
        let from = (i * hop) as i64 - (n / 2) as i64;
        let (p, q) = (from.max(0) as usize, ((from + n as i64).max(0) as usize).min(x.len()));
        let skip = (p as i64 - from) as usize;
        a.fill(0.0);
        if q > p {
            windowed(&mut a[skip..], &x[p..q], &win[skip..]);
        }
        let _ = go.process_with_scratch(&mut a, &mut s, &mut work);
        sizes(&mut m, &s);
        f(i, &m);
    }
    Ok(())
}
/// 창 n의 k번째 칸의 주파수들
pub fn freqs(n: usize, sr: usize) -> Vec<f64> {
    (0..n / 2 + 1).map(|k| k as f64 / (n as f64 * (1.0 / sr as f64))).collect()
}

/// 한 채널로 합친 신호 x -> spec.z (프레임마다 20Hz~20kHz 로그 간격 160칸, 0~255 = -85~-10dB)
fn write_spectrogram(out: &Path, x: &[f32], asked: &Asked) -> Result<(), Quit> {
    let edges = geomspace(20.0, 20000.0, SPEC_BINS + 1);
    let centres: Vec<f64> = edges.windows(2).map(|e| (e[1] * e[0]).sqrt()).collect();
    let hop = SR / SPEC_FPS;
    let fill = |n: usize, lo: f64, hi: f64| -> Result<Vec<(usize, Vec<u8>)>, Quit> {
        let f = freqs(n, SR);
        let mut cells: Vec<_> = (0..SPEC_BINS).filter(|i| centres[*i] >= lo && centres[*i] < hi).map(|i| (i, left(&f, edges[i]), left(&f, edges[i + 1]), 3.0 * (centres[i] / 1000.0).log2(), Vec::with_capacity(x.len() / hop + 1))).collect();
        let k = (n / 4) as f32;
        stft(x, n, hop, asked, |_, m| {
            for (i, a, b, tilt, to) in &mut cells {
                let db = if b > a {
                    (20.0 * (m[*a..*b].iter().fold(0.0f32, |p, q| p.max(*q)) / k + 1e-7).log10()) as f64
                } else {
                    let p = centres[*i] / f[1];
                    let j = p as usize;
                    20.0 * ((m[j] / k) as f64 * (1.0 - p + j as f64) + (m[j + 1] / k) as f64 * (p - j as f64) + 1e-7).log10()
                };
                // 고음일수록 약한 음악의 특성을 옥타브당 3dB 보정
                to.push(level(db + *tilt));
            }
        })?;
        Ok(cells.into_iter().map(|c| (c.0, c.4)).collect())
    };
    // 저음은 긴 창(음높이가 또렷), 고음은 짧은 창(타격이 또렷). 먼저 보여 줄 것이라 셋을 동시에 계산한다
    let parts: Vec<_> = std::thread::scope(|s| {
        let all: Vec<_> = [(8192, 0.0, 300.0), (4096, 300.0, 1500.0), (2048, 1500.0, 1e9)].map(|(n, a, b)| s.spawn({
            let fill = &fill;
            move || {
                crate::util::set_priority(true);
                fill(n, a, b)
            }
        })).into();
        all.into_iter().map(|h| h.join().unwrap_or_else(|_| Err("Analysis failed.".into()))).collect()
    });
    let mut res = vec![0u8; (x.len() / hop + 1) * SPEC_BINS];
    for (i, col) in parts.into_iter().collect::<Result<Vec<_>, _>>()?.into_iter().flatten() {
        for (row, v) in res.chunks_exact_mut(SPEC_BINS).zip(col) {
            row[i] = v;
        }
    }
    Ok(store::write(out, "spec", &res)?)
}
fn level(db: f64) -> u8 {
    (255.0 * ((db + 85.0) / 75.0).clamp(0.0, 1.0)) as u8
}

fn b64(a: &[f32]) -> String {
    const L: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    let b: Vec<u8> = a.iter().map(|v| *v as u8).collect();
    b.chunks(3).flat_map(|c| {
        let n = (c[0] as usize) << 16 | (*c.get(1).unwrap_or(&0) as usize) << 8 | *c.get(2).unwrap_or(&0) as usize;
        (0..4).map(move |i| if i > c.len() { '=' } else { L[n >> (18 - 6 * i) & 63] as char })
    }).collect()
}

// ---------- 음량 (ITU-R BS.1770) ----------
/// K 가중 필터를 거친 신호의 hop 표본마다의 에너지 (좌우 합). 필터는 주파수 영역에서 한꺼번에 곱한다.
/// 울림이 8192표본 안에 사라지므로(1e-12 아래) 그만큼 겹쳐 가며 토막으로 계산해도 결과가 같다
fn k_power(y: &[Vec<f32>], hop: usize, asked: &Asked) -> Result<Vec<f64>, Quit> {
    let k = |f0: f64| (std::f64::consts::PI * f0 / SR as f64).tan();
    let shelf = |f0: f64, g: f64, q: f64| {
        let (k, vh) = (k(f0), 10f64.powf(g / 20.0));
        let (vb, a0) = (vh.powf(0.4996667741545416), 1.0 + k / q + k * k);
        ([(vh + vb * k / q + k * k) / a0, 2.0 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0], [1.0, 2.0 * (k * k - 1.0) / a0, (1.0 - k / q + k * k) / a0])
    };
    let highpass = |f0: f64, q: f64| {
        let k = k(f0);
        let a0 = 1.0 + k / q + k * k;
        ([1.0, -2.0, 1.0], [1.0, 2.0 * (k * k - 1.0) / a0, (1.0 - k / q + k * k) / a0])
    };
    let step = hop * 27;
    let size = 1usize << 17;
    let tail = size - step;
    let filters = [shelf(1681.974450955533, 3.999843853973347, 0.7071752369554196), highpass(38.13547087602444, 0.5003270373238773)];
    let response: Vec<Complex<f64>> = (0..size / 2 + 1).map(|i| {
        let z = Complex::from_polar(1.0, -TAU * i as f64 / size as f64);
        filters.iter().fold(Complex::new(1.0, 0.0), |r, (b, a)| r * (z * (z * b[2] + b[1]) + b[0]) / (z * (z * a[2] + a[1]) + a[0]))
    }).collect();
    let mut p = RealFftPlanner::<f64>::new();
    let (go, back) = (p.plan_fft_forward(size), p.plan_fft_inverse(size));
    let (mut a, mut s) = (go.make_input_vec(), go.make_output_vec());
    let n = y[0].len() / hop;
    let mut out = vec![0.0; n.div_ceil(27) * 27];
    for i in (0..n).step_by(27) {
        check(asked)?;
        for ch in y {
            let from = (i * hop) as i64 - tail as i64;
            let (p, q) = (from.max(0) as usize, ((from + size as i64) as usize).min(ch.len()));
            a.fill(0.0);
            for (a, x) in a[(p as i64 - from) as usize..].iter_mut().zip(&ch[p..q]) {
                *a = *x as f64;
            }
            let _ = go.process(&mut a, &mut s);
            for (s, r) in s.iter_mut().zip(&response) {
                *s = *s * r;
            }
            (s[0].im, s[size / 2].im) = (0.0, 0.0);
            let _ = back.process(&mut s, &mut a);
            for (o, c) in out[i..].iter_mut().zip(a[tail..].chunks_exact(hop)) {
                *o += c.iter().map(|v| (v / size as f64).powi(2)).sum::<f64>();
            }
        }
    }
    out.truncate(n);
    Ok(out)
}
/// (0.4초 음량들, 3초 음량들, 곡 전체 음량)
fn loudness(y: &[Vec<f32>], asked: &Asked) -> Result<(Vec<f64>, Vec<f64>, f64), Quit> {
    let hop = SR / 10;
    let mut p = vec![0.0];
    p.extend(num::cumsum(&k_power(y, hop, asked)?));
    let window = |sec: f64| -> Vec<f64> { (0..p.len()).map(|e| ((p[e] - p[e.saturating_sub((sec * 10.0).round() as usize)]) / (sec * SR as f64)).max(1e-10)).collect() };
    let lufs = |e: f64| -0.691 + 10.0 * e.log10();
    let (m, s) = (window(0.4), window(3.0));
    let gated: Vec<f64> = m.iter().skip(4).copied().filter(|b| lufs(*b) > -70.0).collect();
    let mut whole = -70.0;
    if !gated.is_empty() {
        let floor = lufs(num::mean(&gated)) - 10.0;
        whole = lufs(num::mean(&gated.into_iter().filter(|b| lufs(*b) > floor).collect::<Vec<_>>()));
    }
    let tidy = |v: Vec<f64>| v.into_iter().map(|e| num::round(lufs(e), 1)).collect();
    Ok((tidy(m), tidy(s), round_to(whole, 1)))
}

// ---------- 박자별로 묶기 ----------
/// edges 사이 구간마다 중앙값. feature는 줄마다 프레임들, times는 프레임의 시각
fn sync(feature: &[Vec<f32>], times: &[f64], edges: &[f64]) -> Vec<Vec<f32>> {
    let idx: Vec<usize> = edges.iter().map(|e| left(times, *e)).collect();
    feature.iter().map(|row| idx.windows(2).map(|w| {
        let (a, b) = (w[0], w[1].max(w[0] + 1).min(row.len()));
        if a < row.len() { num::median32(&mut row[a..b].to_vec()) } else { 0.0 }
    }).collect()).collect()
}

// ---------- 음 추출 ----------
/// 곡 전체의 조율이 A440에서 벗어난 정도 (반음 단위)
fn estimate_tuning(x: &[f32], asked: &Asked) -> Result<f64, Quit> {
    let (mut pitch, mut size) = (vec![], vec![]);
    stft(x, 2048, 512, asked, |_, m| {
        let floor = 0.1 * m.iter().fold(0.0f32, |a, b| a.max(*b));
        for k in 14..372 { // 150~4000Hz
            let (l, mid, r) = (m[k - 1], m[k], m[k + 1]);
            if mid > floor && mid > l && mid >= r {
                let (slope, curve) = ((r - l) / 2.0, (l + r) as f64 - 2.0 * mid as f64);
                let shift = if (slope as f64).abs() >= curve.abs() { 0.0 } else { (-slope as f64 / curve) as f32 };
                pitch.push(((k as f64 + shift as f64) * 22050.0 / 2048.0) as f32);
                size.push(mid + 0.5 * slope * shift);
            }
        }
    })?;
    if pitch.is_empty() {
        return Ok(0.0);
    }
    let floor = num::median32(&mut size.clone());
    let edges = linspace(-0.5, 0.5, 101);
    let mut counts = [0u32; 100];
    for (p, _) in pitch.iter().zip(&size).filter(|v| *v.1 >= floor) {
        let mut off = (12.0 * (p / 27.5).log2()).rem_euclid(1.0);
        if off >= 0.5 {
            off -= 1.0;
        }
        counts[num::right(&edges, off as f64).clamp(1, 100) - 1] += 1;
    }
    Ok(edges[argmax(counts)])
}

/// 84음(C1~B7)마다의 크기. 낮은 음은 긴 창, 높은 음은 짧은 창을 써서 옆 반음으로 새는 것을 막고, 주변 바닥값을 빼 소음(드럼)을 줄인다
fn pitch_map(x: &[f32], tuning: f64, asked: &Asked) -> Result<Vec<Vec<f32>>, Quit> {
    let part = |(lo, hi, n): (i32, i32, usize)| -> Result<Vec<Vec<f32>>, Quit> {
        let bin = |m: f64| (440.0 * 2f64.powf((m + tuning - 69.0) / 12.0) * n as f64 / 22050.0).round_ties_even() as usize;
        let spots: Vec<_> = (lo..hi).map(|p| (linspace(-0.25, 0.25, 7).iter().map(|d| bin(p as f64 + d)).collect::<Vec<_>>(), bin(p as f64 - 0.55), bin(p as f64 + 0.55))).collect();
        let mut rows = vec![Vec::with_capacity(x.len() / 512 + 1); spots.len()];
        let k = (n / 2) as f32;
        stft(x, n, 512, asked, |_, m| {
            for ((mid, a, b), row) in spots.iter().zip(&mut rows) {
                let top = mid.iter().fold(0.0f32, |t, i| t.max(m[*i] / k));
                row.push((top - (m[*a] / k + m[*b] / k) / 2.0).max(0.0));
            }
        })?;
        Ok(rows)
    };
    let ((c, b), a) = both(|| both(|| part((72, 108, 4096)), || part((54, 72, 8192))), || part((24, 54, 16384)));
    Ok([a?, b?, c?].concat())
}

// ---------- 키 ----------
/// 시간마다의 상태들. score[상태][시간]. 상태가 바뀔 때 stay만큼 감점
fn viterbi(score: &[Vec<f64>], stay: f64) -> Vec<usize> {
    let m = score[0].len();
    let mut d: Vec<f64> = score.iter().map(|s| s[0]).collect();
    let mut back = vec![];
    for i in 1..m {
        let j = argmax(d.iter().copied());
        let to = d[j] - stay;
        back.push(d.iter().enumerate().map(|(k, v)| if *v >= to { k } else { j }).collect::<Vec<_>>());
        for (v, s) in d.iter_mut().zip(score) {
            *v = v.max(to) + s[i];
        }
    }
    let mut path = vec![argmax(d.iter().copied())];
    for b in back.iter().rev() {
        path.push(b[*path.last().unwrap()]);
    }
    path.reverse();
    path
}
/// [[시작 박, 으뜸음, 단조인지]]
fn detect_keys(chroma: &[Vec<f64>]) -> Vec<(usize, usize, bool)> {
    const MAJOR: [f64; 12] = [6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88];
    const MINOR: [f64; 12] = [6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17];
    let z = |v: [f64; 12]| {
        let mean = num::mean(&v);
        let std = num::mean(&v.map(|x| (x - mean).powi(2))).sqrt() + 1e-6;
        v.map(|x| (x - mean) / std)
    };
    let n = chroma[0].len();
    let c: Vec<[f64; 12]> = (0..n as i64).map(|i| z(std::array::from_fn(|p| (i - 8..i + 8).map(|j| chroma[p][mirror(j, n)]).sum::<f64>() / 16.0))).collect(); // 16박 평균
    let like = |of: [f64; 12], k: usize| -> Vec<f64> {
        let w = z(std::array::from_fn(|i| of[(i + 12 - k) % 12]));
        c.iter().map(|v| v.iter().zip(w).map(|(a, b)| a * b).sum::<f64>() / 12.0).collect()
    };
    let maj: Vec<_> = (0..12).map(|k| like(MAJOR, k)).collect();
    let min: Vec<_> = (0..12).map(|k| like(MINOR, (k + 9) % 12)).collect();
    let best: Vec<Vec<f64>> = maj.iter().zip(&min).map(|(a, b)| a.iter().zip(b).map(|(a, b)| a.max(*b)).collect()).collect();
    let path = viterbi(&best, 5.0);
    let (mut runs, mut start) = (vec![], 0);
    for i in 1..=n {
        if i == n || path[i] != path[start] {
            let k = path[start];
            runs.push((start, k, num::mean(&min[k][start..i]) > num::mean(&maj[k][start..i])));
            start = i;
        }
    }
    runs
}

/// 박자를 찾을 때 쓰는 22050Hz
pub fn half(mono: &[f32]) -> Vec<f32> {
    let mut out = vec![];
    if let Some(mut s) = Soxr::half() {
        for part in mono.chunks(1 << 16) { // 한꺼번에 넣으면 안에서 거듭 옮겨 담느라 느리다
            s.push(part, false, &mut out);
        }
        s.push(&[], true, &mut out);
    }
    out.resize(mono.len().div_ceil(2), 0.0);
    out
}

fn numbers(v: &Value) -> Vec<f64> {
    v.as_array().into_iter().flatten().filter_map(Value::as_f64).collect()
}
fn read_old(out: &Path) -> Option<Value> {
    serde_json::from_slice(&store::read(out, "data")?).ok()
}

/// 전에 분석한 곡에서 박자만 다시 본다. 변속이나 마디 첫 박이 달라졌을 때만 고치고 true
pub fn recheck(src: &str, out: &Path, title: &str, asked: &Asked) -> Result<bool, Quit> {
    let (beats, constant, bpm, turned) = beats::track(&half(&mono(&*decoded(src, asked)?)), asked)?;
    check(asked)?;
    let Some(Value::Object(mut old)) = read_old(out) else { return Err("The analysis was removed.".into()) };
    if let Some(auto) = old.get("auto") {
        let was = auto["bpm"].as_f64().unwrap_or(0.0);
        let same = |k: f64, near: f64| (was * k / bpm - 1.0).abs() < near;
        // 2/3: 셋잇단 곡을 1.5배로 세었던 것. 전에 찾았던 변속이 아니었던 것으로 밝혀지면 그것도 되돌린다
        if (same(1.0, 0.0001) || turned && same(2.0 / 3.0, 0.005)) && (turned || constant && old["constant"] == true || old.get("turns").and_then(Value::as_f64).unwrap_or(0.0) != 0.0 && old["constant"] == false) {
            let new: Vec<f64> = beats::refit(&beats, old["dur"].as_f64().unwrap_or(0.0), (0.0, 0)).iter().map(|b| num::round(*b, 4)).collect();
            let before = numbers(&auto["beats"]);
            let fix = old.get("fix").map_or((0.0, 0), |f| (f[0].as_f64().unwrap_or(0.0), f[1].as_f64().unwrap_or(0.0) as i32));
            let head = |v: &[f64]| v[..v.len().min(32)].to_vec(); // 보정은 박 번호로 적혀 있어, 앞부분이 같아야 그대로 얹을 수 있다
            if new != before && (fix == (0.0, 0) || head(&new) == head(&before)) {
                analyze(src, out, title, &|_, _| {}, &|_| {}, fix, true, Some((beats, constant && !turned, bpm)), asked)?;
                return Ok(true);
            }
        }
    }
    let mut new = serde_json::Map::new();
    for k in ["version", "fix"] {
        if let Some(v) = old.shift_remove(k) {
            new.insert(k.into(), v);
        }
    }
    new.insert("turns".into(), TURNS.into());
    old.shift_remove("turns");
    new.extend(old);
    store::write(out, "data", Value::Object(new).to_string().as_bytes())?;
    Ok(false)
}

/// 곡 길이를 돌려준다. fix: 사용자의 박자 보정 (beats::refit). keep: 같은 버전의 결과가 있으니 스펙트로그램은 다시 만들지 않는다. auto: 이미 찾아 둔 (박들, 템포가 고정인지, BPM)
#[allow(clippy::too_many_arguments)]
pub fn analyze(src: &str, out: &Path, title: &str, progress: &dyn Fn(u32, &str), playable: &(dyn Fn(Value) + Sync), fix: (f64, i32), keep: bool, auto: Option<(Vec<f64>, bool, f64)>, asked: &Asked) -> Result<f64, Quit> {
    std::fs::create_dir_all(out).map_err(|e| crate::util::said(&e))?;
    progress(3, "Reading audio");
    let y = decoded(src, asked)?;
    let y = &*y;
    crate::util::clock("decode");
    let size = y[0].len();
    let dur = size as f64 / SR as f64;
    let mono = mono(y);
    let (lufs_m, lufs_s, lufs_i, peak) = std::thread::scope(|s| {
        let loud = s.spawn(|| -> Result<_, Quit> {
            let (m, s, i) = loudness(y, asked)?;
            let top = y.iter().flatten().fold(0.0f32, |a, b| a.max(b.abs()));
            let peak = round_to((20.0 * (top + 1e-9).log10()) as f64, 1);
            playable(json!({"lufs": i, "peak": peak})); // 음량 맞추기가 이 값을 기다렸다가 소리를 낸다
            Ok((m, s, i, peak))
        });
        if !(keep && store::has(out, "spec")) {
            write_spectrogram(out, &mono, asked)?;
        }
        loud.join().unwrap_or_else(|_| Err("Analysis failed.".into()))
    })?;
    crate::util::clock("spectrogram + loudness");
    playable(json!({"dur": round_to(dur, 3), "lufs": lufs_i, "peak": peak})); // 여기까지면 스펙트로그램을 보여 줄 수 있다. 나머지 패널은 분석이 끝나면 채워진다

    progress(12, "Building waveform");
    let mut wave = vec![];
    let mut from = 0;
    for i in 0..310 {
        let to = from + size / 310 + (i < size % 310) as usize;
        wave.push(((from..to).map(|k| (y[0][k].abs().max(y[1][k].abs()) as f64).powi(2)).sum::<f64>() / (to - from) as f64).sqrt() as f32);
        from = to;
    }
    let most = wave.iter().fold(0.0f32, |a, b| a.max(*b)) + 1e-9;
    let wave: Vec<f32> = wave.iter().map(|w| 255.0 * w / most).collect();

    let mono22 = half(&mono);
    drop(mono);
    crate::util::clock("half");
    let mut turns = TURNS;
    let old = if keep { read_old(out) } else { None }.unwrap_or(Value::Null);
    // 박자, 화음, 대역은 서로 기대지 않으므로 함께 계산한다
    let harmony = || -> Result<_, Quit> {
        let mut cqt = pitch_map(&mono22, estimate_tuning(&mono22, asked)?, asked)?;
        let frames = cqt[0].len();
        for row in &mut cqt { // 이웃한 7프레임의 가운데 값
            let was = row.clone();
            for (i, v) in row.iter_mut().enumerate() {
                let mut w: [f32; 7] = std::array::from_fn(|k| was[mirror(i as i64 + k as i64 - 3, frames)]);
                w.sort_unstable_by(f32::total_cmp);
                *v = w[3];
            }
        }
        let loud = percentile32(&mut cqt.concat(), 99.5) + 1e-9;
        let fold = |rows: std::ops::Range<usize>| {
            let mut to = vec![vec![0.0f32; frames]; 12];
            for p in rows {
                for (t, v) in to[p % 12].iter_mut().zip(&cqt[p]) {
                    *t += (v / loud).sqrt();
                }
            }
            to
        };
        Ok((fold(12..72), fold(4..24), frames)) // 저음은 E1~B2
    };
    let (f, edges) = (freqs(4096, SR), geomspace(35.0, 16000.0, 14));
    let spans: Vec<(usize, usize)> = edges.windows(2).map(|e| (left(&f, e[0]), left(&f, e[1].max(e[0] + 11.0)))).collect();
    let band = |ch: &[f32]| -> Result<Vec<Vec<f32>>, Quit> { // 13대역의 크기
        let mut rows = vec![Vec::with_capacity(size / HOP + 1); 13];
        stft(ch, 4096, HOP, asked, |_, m| {
            for ((a, b), row) in spans.iter().zip(&mut rows) {
                row.push(m[*a..*b].iter().map(|v| v * v).sum::<f32>().sqrt());
            }
        })?;
        Ok(rows)
    };
    progress(22, "Finding beats");
    let ((harmony, bands), found) = both(|| both(harmony, || y.iter().map(|c| band(c)).collect::<Result<Vec<_>, _>>()), || -> Result<_, Quit> {
        Ok(if let Some(a) = auto { a } else if old["auto"].is_object() { // 박자 보정만 바뀐 경우
            turns = old["turns"].as_f64().unwrap_or(0.0) as u32;
            (numbers(&old["auto"]["beats"]), old["constant"] == true, old["auto"]["bpm"].as_f64().unwrap_or(0.0))
        } else { // 0초 이전의 마디 첫 박부터
            let (b, c, t, _) = beats::track(&mono22, asked)?;
            (b, c, t)
        })
    });
    let ((base, constant, bpm), (chroma, low, frames), bands) = (found?, harmony?, bands?);
    let base: Vec<f64> = beats::refit(&base, dur, (0.0, 0)).iter().map(|b| num::round(*b, 4)).collect();
    let beats = beats::refit(&base, dur, fix);
    let cqt_t: Vec<f64> = (0..frames).map(|i| (i * 512) as f64 / 22050.0).collect();
    crate::util::clock("beats, harmony, bands");
    let st: Vec<f64> = (0..size / HOP + 1).map(|i| (i * HOP) as f64 / SR as f64).collect();
    let slots: Vec<f64> = (0..(beats.len() - 1) * 4 + 1).map(|i| num::at(&beats, i as f64 / 4.0)).collect();

    progress(66, "Detecting key");
    let (chroma, bass) = (sync(&chroma, &cqt_t, &beats), sync(&low, &cqt_t, &beats));
    let keys = detect_keys(&chroma.iter().zip(&bass).map(|(c, b)| c.iter().zip(b).map(|(c, b)| (c + 0.5 * b) as f64).collect()).collect::<Vec<_>>());

    crate::util::clock("keys");
    progress(86, "Preparing panels");
    let cells: Vec<Vec<Vec<f32>>> = bands.iter().map(|b| sync(b, &st, &slots)).collect();
    let tops: Vec<f32> = (0..13).map(|b| percentile32(&mut [&cells[0][b][..], &cells[1][b]].concat(), 99.0) + 1e-9).collect();
    let (mut dots, mut lr, mut lows, mut highs) = (vec![], vec![], vec![], vec![]);
    for i in 0..slots.len() - 1 {
        let add = |ch: std::ops::Range<usize>, b: std::ops::Range<usize>, square: bool| ch.map(|c| b.clone().map(|b| if square { cells[c][b][i] * cells[c][b][i] } else { cells[c][b][i] }).sum::<f32>()).sum::<f32>();
        dots.extend((0..26).map(|k| 255.0 * (1.0 + 20.0 * (cells[k / 13][k % 13][i] / tops[k % 13] + 1e-6).log10() / 30.0).clamp(0.0, 1.0)));
        let (total, amp) = (add(0..2, 0..13, true) + 1e-9, add(0..2, 0..13, false) + 1e-9);
        lr.push(100.0 * (add(0..1, 0..13, true) / total));
        lows.push(100.0 * (add(0..2, 0..4, true) / total));
        highs.push(100.0 * (add(0..2, 9..13, false) / amp));
    }
    crate::util::clock("panels");
    let data = json!({
        "version": DATA_VERSION, "fix": [fix.0, fix.1], "turns": turns, "title": title, "dur": round_to(dur, 3), "bpm": round_to(bpm * 2f64.powi(fix.1), 2), "constant": constant,
        "auto": {"beats": base, "bpm": round_to(bpm, 3)},
        "beats": beats.iter().map(|b| num::round(*b, 4)).collect::<Vec<_>>(), "lufs": {"m": lufs_m, "s": lufs_s, "i": lufs_i, "peak": peak}, "wave": b64(&wave),
        "keys": keys, "drums": [], // 1.5.0까지는 여기에 킥이 있었다. 지금은 kicks.rs가 따로 찾는다
        "dots": b64(&dots), "lr": b64(&lr), "lows": b64(&lows), "highs": b64(&highs),
    });
    check(asked)?;
    store::write(out, "data", data.to_string().as_bytes())?;
    crate::util::clock("store");
    progress(100, "Done");
    Ok(round_to(dur, 3))
}
