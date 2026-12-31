//! 화면 없이 소리만 시험해 보는 것. 맥판의 첫 시험판이 쓴다: "toneko-engine" --play 곡...
//! 곡을 차례로 틀면서 뒤에서 분석도 해 보고, 끝날 때 결과를 모아 적는다.
use crate::engine::{devices, Engine};
use crate::util::lock;
use crate::{analyze, os, store, worker};
use serde_json::Value;
use std::io::{BufRead, Write};
use std::sync::mpsc::{channel, RecvTimeoutError};
use std::sync::Mutex;
use std::time::{Duration, Instant};

static NOTES: Mutex<Vec<String>> = Mutex::new(vec![]);
fn note(s: String) {
    println!("\r{s:<78}");
    lock(&NOTES).push(s);
}
fn name(p: &str) -> &str {
    p.rsplit(std::path::MAIN_SEPARATOR).next().unwrap_or(p)
}

fn study(files: Vec<String>) {
    os::set_priority(true);
    for (i, f) in files.iter().enumerate() {
        let (t, to) = (Instant::now(), std::env::temp_dir().join(format!("toneko-try-{}-{i}", std::process::id())));
        let r = analyze::analyze(f, &to, "title", &|_, _| {}, &|_| {}, (0.0, 0), false, None, &worker::Asked::default());
        let d: Value = store::read(&to, "data").and_then(|b| serde_json::from_slice(&b).ok()).unwrap_or_default();
        let _ = std::fs::remove_dir_all(&to);
        match r {
            Ok(dur) => note(format!("Analysis: {} | {dur:.1} s song in {:.1} s | BPM {} | {} beats | {} LUFS", name(f), t.elapsed().as_secs_f64(), d["bpm"], d["beats"].as_array().map_or(0, Vec::len), d["lufs"]["i"])),
            Err(e) => note(format!("Analysis failed: {} | {e:?}", name(f))),
        }
    }
}

pub fn run(files: Vec<String>) {
    if files.is_empty() {
        return println!("Usage: --play <song> [<song> ...]");
    }
    let started = Instant::now();
    note(format!("Toneko sound test {} | {} {}", env!("CARGO_PKG_VERSION"), os::NAME, std::env::consts::ARCH));
    let list = devices().unwrap_or_else(|e| {
        note(format!("Device list failed: {e}"));
        vec![]
    });
    for (i, d) in list.iter().enumerate() {
        note(format!("Device {}: {}", i + 1, d.1));
    }
    let e = Engine::new(|p| Ok(p.into()), |_| Ok(1.0), |t| note(format!("Dropout: {t}")));
    e.set_volume(std::env::var("TONEKO_VOLUME").ok().and_then(|v| v.parse().ok()).unwrap_or(0.5));
    let (to, from) = channel();
    std::thread::spawn(move || {
        for l in std::io::stdin().lock().lines().map_while(Result::ok) {
            if to.send(l.trim().to_lowercase()).is_err() {
                return;
            }
        }
    });
    let songs = files.clone();
    let work = std::thread::spawn(move || study(songs));
    println!("\nEnter = pause/play   n = next song   f = 30 s forward   d1, d2 ... = device   v0 - v100 = volume   q = quit\n");
    let limit = std::env::var("TONEKO_TRY").ok().and_then(|v| v.parse::<f64>().ok()); // 이만큼(초) 지나면 알아서 끝낸다
    let (mut at, mut asked, mut heard) = (0, Instant::now(), false);
    let begin = |i: usize| {
        if let Err(x) = e.play(&files[i], 0.0, true) {
            note(format!("Couldn't play: {x}"));
        }
        e.follow(files.get(i + 1).map(String::as_str));
    };
    begin(0);
    let mut told = String::new();
    loop {
        let v = e.view();
        let (pos, live) = (v["pos"].as_f64().unwrap_or(0.0), v["live"] == true);
        if live && !heard {
            heard = true;
            note(format!("Playing: {} | sound after {:.2} s", name(&files[at]), asked.elapsed().as_secs_f64()));
        }
        for k in ["error", "note"] {
            if let Some(s) = v[k].as_str().filter(|s| *s != told) {
                told = s.into();
                note(format!("Message: {s}"));
            }
        }
        if at + 1 < files.len() && v["id"].as_str() == Some(&files[at + 1]) && files[at] != files[at + 1] { // 이어서 넘어갔다
            at += 1;
            note(format!("Went on to: {}", name(&files[at])));
            e.follow(files.get(at + 1).map(String::as_str));
        }
        print!("\r  {}/{}  {}:{:02}  {}  {:<44.44}", at + 1, files.len(), pos as u64 / 60, pos as u64 % 60, if v["playing"] == true { "playing" } else { "paused " }, name(&files[at]));
        let _ = std::io::stdout().flush();
        if v["ended"] == true && at + 1 == files.len() || limit.is_some_and(|l| started.elapsed().as_secs_f64() > l) {
            break;
        }
        let line = match from.recv_timeout(Duration::from_millis(if heard { 200 } else { 10 })) {
            Ok(l) => l,
            Err(RecvTimeoutError::Timeout) => continue,
            Err(_) if limit.is_some() => {
                std::thread::sleep(Duration::from_millis(50));
                continue;
            }
            Err(_) => break,
        };
        let number = |s: &str| s.trim().parse::<usize>().ok();
        match line.as_str() {
            "" if v["playing"] == true => e.pause(),
            "" => e.resume(),
            "q" => break,
            "n" => {
                at = (at + 1) % files.len();
                (asked, heard) = (Instant::now(), false);
                begin(at);
            }
            "f" => e.seek(pos + 30.0),
            l if l.starts_with('v') => {
                if let Some(n) = number(&l[1..]) {
                    e.set_volume(n as f64 / 100.0)
                }
            }
            l if l.starts_with('d') => {
                if let Some(d) = number(&l[1..]).and_then(|n| list.get(n.wrapping_sub(1))) {
                    note(format!("Changed the device to: {}", d.1));
                    e.set_device(&d.0);
                }
            }
            _ => {}
        }
    }
    let c = e.cuts();
    note(format!("Dropouts: buffer empty {}, device late {}", c[0], c[2]));
    e.shut();
    println!("\nFinishing the analysis... (Ctrl+C to skip)");
    let _ = work.join();
    println!("\n===== Please send everything below =====");
    for l in lock(&NOTES).iter() {
        println!("{l}");
    }
}

/// 옮긴 소리 처리(sound.rs)를 원래의 것(output.cs, dsp.cs)과 견주는 시험용. 파일에 적힌 차례대로 하고 나온 소리를 돌려준다
/// 첫 줄: 샘플레이트. 다음 줄들: "write 파일 시작 프레임수", "fill 프레임수", "shape 글", "volume 값 바로", "play 0|1", "pause", "resume", "flush", "took"
#[cfg(feature = "check")]
pub fn sound(script: &str) -> Vec<u8> {
    let text = std::fs::read_to_string(script).unwrap();
    let mut lines = text.lines();
    let s = crate::sound::Sound::new(lines.next().unwrap().trim().parse().unwrap());
    let (mut out, mut files) = (vec![], std::collections::HashMap::<String, Vec<f32>>::new());
    for l in lines {
        let w: Vec<&str> = l.split(' ').collect();
        let n = |i: usize| w[i].parse::<f64>().unwrap();
        match w[0] {
            "write" => {
                let a = files.entry(w[1].into()).or_insert_with(|| std::fs::read(w[1]).unwrap().chunks_exact(4).map(|b| f32::from_le_bytes(b.try_into().unwrap())).collect());
                let at = n(2) as usize * 2;
                s.write(&a[at..at + n(3) as usize * 2]);
            }
            "fill" => {
                let mut b = vec![0f32; n(1) as usize * 2];
                s.fill(&mut b);
                out.extend(b.iter().flat_map(|v| v.to_le_bytes()));
            }
            "shape" => s.shape(w[1]),
            "volume" => s.volume(n(1), n(2) != 0.0),
            "play" => s.play(n(1) != 0.0),
            "pause" => s.pause(),
            "resume" => s.resume(),
            "flush" => s.flush(),
            "took" => out.extend((s.took() as f32).to_le_bytes()),
            _ => {}
        }
    }
    out.extend(format!("|{}|{}|{}|{}", s.taken(), s.written(), s.quiet(), s.cuts()).bytes());
    out
}

/// 플러그인 프로그램 하나에 정해진 소리를 넣어 보고, 나온 소리를 돌려준다. 맥용 랙(host)을 Windows판(vst.cs)과 견주는 시험용
/// "프로그램|형식|파일|고유 번호|상태 파일|창을 열어 볼지"
#[cfg(feature = "check")]
pub fn host(what: &str) -> Vec<u8> {
    use crate::link::*;
    use std::process::{Command, Stdio};
    let w: Vec<&str> = what.split('|').collect();
    let link = Link::make(&format!("toneko-test-{}", crate::util::random(8))).unwrap();
    let mut c = Command::new(w[0]);
    link.lend(&mut c);
    let mut p = c.arg(std::process::id().to_string()).stdin(Stdio::piped()).stdout(Stdio::piped()).spawn().unwrap();
    link.lent(p.id());
    let (mut to, out) = (p.stdin.take().unwrap(), p.stdout.take().unwrap());
    let (tx, rx) = channel();
    std::thread::spawn(move || {
        for l in std::io::BufReader::new(out).split(b'\n').map_while(Result::ok) {
            if let Some(l) = l.strip_prefix(b"\x01") {
                let _ = tx.send(String::from_utf8_lossy(l).trim().replace('\t', " "));
            }
        }
    });
    let hear = |what: &[&str], sec: u64| {
        let until = Instant::now() + Duration::from_secs(sec);
        while let Ok(l) = rx.recv_timeout(until.saturating_duration_since(Instant::now())) {
            println!("  {l}");
            if what.iter().any(|w| l.starts_with(w)) {
                return true;
            }
        }
        println!("  (no {})", what[0]);
        false
    };
    let mut all: Vec<f32> = vec![];
    let mut seed = 1u32;
    let mut at = 0u32;
    let mut feed = |n: usize, times: usize, all: &mut Vec<f32>| {
        for _ in 0..times {
            for v in link.input()[..n * 2].chunks_exact_mut(2) {
                seed = seed.wrapping_mul(1664525).wrapping_add(1013904223);
                let t = at as f32 / 44100.0;
                at += 1;
                let x = 0.4 * (t * 440.0 * 6.2831855).sin() + (seed >> 16) as f32 / 65536.0 * 0.2 - 0.1;
                (v[0], v[1]) = (x, 0.5 * x + 0.3 * (t * 97.0 * 6.2831855).sin());
            }
            link.put(KIND, 1);
            link.put(FRAMES, n as i32);
            link.go();
            match link.wait(20000) {
                Got::Done => all.extend(&link.output()[..n * 2]),
                g => return println!("  sound: {g:?}"),
            }
        }
    };
    let key = 7;
    writeln!(to, "load\t{key}\t{}\t{}\t{}\tTest\t{}", w[1], w[2], w[3], w[4]).unwrap();
    if hear(&["loaded", "failed"], 60) {
        writeln!(to, "chain\t{key}").unwrap();
        link.put(RATE, 44100);
        link.put(KIND, 2);
        link.go();
        println!("  rate {:?}", link.wait(20000));
        std::thread::sleep(Duration::from_millis(150));
        while link.head(WANT) != 0 {
            link.put(KIND, 2);
            link.go();
            link.wait(20000);
        }
        println!("  latency {} active {}", link.head(LATENCY), link.head(ACTIVE));
        let t = Instant::now();
        feed(512, 100, &mut all);
        feed(137, 3, &mut all);
        feed(512, 100, &mut all);
        println!("  {} frames in {} ms", all.len() / 2, t.elapsed().as_millis());
        if w[5] == "1" {
            writeln!(to, "edit\t{key}").unwrap();
            if hear(&["opened", "note"], 30) {
                std::thread::sleep(Duration::from_millis(700));
                feed(512, 20, &mut vec![]);
                writeln!(to, "edit\t{key}").unwrap();
                hear(&["closed"], 10);
                feed(512, 20, &mut vec![]);
            }
        }
    }
    drop(to);
    let until = Instant::now() + Duration::from_secs(6);
    while matches!(p.try_wait(), Ok(None)) && Instant::now() < until {
        std::thread::sleep(Duration::from_millis(20));
    }
    println!("  exit {:?}", p.try_wait().ok().flatten());
    let _ = p.kill();
    all.iter().flat_map(|v| v.to_le_bytes()).collect()
}

/// 출력부(sound.rs)와 랙의 길(ahead.rs)을 이어 실제 속도로 돌려 본다. "프로그램|형식|파일|고유 번호". 넣은 소리와 나온 소리를 견준다
/// 0초 시작, 3초 랙을 비움, 4초 다시 넣음, 5초 감아 넘김, 7초 샘플레이트 그대로 일시정지와 다시 재생, 9초 플러그인 프로그램을 죽임, 10.5초 끝
/// 여섯째가 again이면 9초에 죽이는 대신 새 프로그램으로 바로 바꿔 끼운다. 그 뒤로도 소리가 플러그인을 지나야 한다
#[cfg(feature = "check")]
pub fn chain(what: &str) -> Vec<u8> {
    use crate::ahead;
    use std::process::{Command, Stdio};
    let w: Vec<&str> = what.split('|').collect();
    let state = std::env::temp_dir().join(format!("toneko-test-{}", crate::util::random(8)));
    let begin = || {
        let name = format!("toneko-test-{}", crate::util::random(8));
        ahead::open(&name).unwrap();
        let mut c = Command::new(w[0]);
        ahead::lend(&name, &mut c);
        let mut p = c.arg(std::process::id().to_string()).stdin(Stdio::piped()).stdout(Stdio::piped()).stderr(Stdio::null()).spawn().unwrap();
        ahead::lent(p.id());
        let (mut to, out) = (p.stdin.take().unwrap(), p.stdout.take().unwrap());
        writeln!(to, "load\t7\t{}\t{}\t{}\tTest\t{}", w[1], w[2], w[3], state.display()).unwrap();
        writeln!(to, "chain\t7").unwrap();
        let t = Instant::now();
        std::thread::spawn(move || {
            for l in std::io::BufReader::new(out).lines().map_while(Result::ok) {
                if l.contains("loaded") {
                    ahead::arm(0);
                }
                println!("  {} ({} ms)", l.replace(['\t', '\u{1}'], " "), t.elapsed().as_millis());
            }
        });
        (p, to)
    };
    let (mut p, mut to) = begin();    let rate = 44100u32;
    let song: Vec<f32> = { // host의 것과 같은 소리
        let mut seed = 1u32;
        (0..rate * 12).flat_map(|i| {
            seed = seed.wrapping_mul(1664525).wrapping_add(1013904223);
            let t = i as f32 / 44100.0;
            let x = 0.4 * (t * 440.0 * 6.2831855).sin() + (seed >> 16) as f32 / 65536.0 * 0.2 - 0.1;
            [x, 0.5 * x + 0.3 * (t * 97.0 * 6.2831855).sin()]
        }).collect()
    };
    let s = crate::sound::Sound::new(rate);
    if let Some(shape) = w.get(4) {
        s.shape(shape);
    }
    let (mut wrote, mut base, mut heard) = (0usize, 0i64, vec![]);
    let start = Instant::now();
    s.play(false);
    let (mut done, mut step, mut report, mut asked) = (0u64, 0, vec![], None);
    while done < rate as u64 * 21 / 2 {
        wrote += s.write(&song[wrote * 2..((wrote + 4096) * 2).min(song.len())]);
        let sec = done as f64 / rate as f64;
        if [3.0, 4.0, 5.0, 7.0, 7.5, 9.0].get(step).is_some_and(|t| sec >= *t) {
            let _ = match step {
                0 => writeln!(to, "chain"),
                1 => writeln!(to, "chain\t7"),
                2 => {
                    s.flush();
                    base += wrote as i64 - s.written() as i64;
                    Ok(())
                }
                3 => Ok(s.pause()),
                4 => Ok(s.resume()),
                _ if w.get(5) == Some(&"again") => {
                    let _ = p.kill();
                    ahead::close();
                    (p, to) = begin();
                    Ok(())
                }
                _ => p.kill(),
            };
            step += 1;
        }
        let at = s.taken() as i64;
        let mut b = [0f32; 480 * 2];
        s.fill(&mut b);
        if asked.is_none() && s.taken() > 0.0 {
            asked = Some(start.elapsed().as_millis());
        }
        heard.push((at, s.taken() as i64 - at, b));
        done += 480;
        if done % (rate as u64 / 2) < 480 {
            report.push(format!("{:.1}:{:.2}", done as f64 / rate as f64, s.path().1));
        }
        std::thread::sleep((start + Duration::from_secs_f64(done as f64 / rate as f64)).saturating_duration_since(Instant::now()));
    }
    let (mut worst, mut out) = (vec![0f32; 22], vec![]);
    for (j, (at, n, b)) in heard.iter().enumerate() {
        for i in 0..*n as usize {
            let k = (at + base + i as i64) as usize * 2;
            let d = (b[2 * i] - song[k]).abs().max((b[2 * i + 1] - song[k + 1]).abs());
            let q = (j * 480 * 2 / rate as usize).min(21); // 반 초마다
            worst[q] = worst[q].max(d);
            out.extend([b[2 * i], b[2 * i + 1]]);
        }
    }
    println!("  first sound {asked:?} ms, blend {}, late {}, cuts {}, played {} frames, culprit {}, hung {}", report.join(" "), s.path().0, s.cuts(), out.len() / 2, ahead::culprit(), ahead::hung());
    println!("  max difference from the song, each half second: {}", worst.iter().map(|v| format!("{v:.7}")).collect::<Vec<_>>().join(" "));
    drop(s);
    ahead::close();
    let _ = p.kill();
    let _ = p.wait();
    let _ = std::fs::remove_file(state);
    out.iter().flat_map(|v| v.to_le_bytes()).collect()
}
