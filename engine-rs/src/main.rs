//! 소리와 분석을 맡는 엔진. 창은 Toneko.exe(ui\*.cs)가 띄우고, 이쪽은 창 없이 그 뒤에서 돈다.
//!
//! "Toneko Engine.exe" <프로그램 폴더>    목록, 설정, 분석 결과를 그 폴더에 둔다
//! "Toneko Engine.exe" --worker          분석 프로세스 (worker.rs)
//! 표준 입력이 닫히면(창이 닫히거나 꺼지면) 끝난다.
#![windows_subsystem = "windows"]

#[cfg(any(target_os = "macos", feature = "check"))]
mod ahead;
mod analyze;
mod av;
mod beats;
mod engine;
mod http;
mod kicks;
#[cfg(any(target_os = "macos", feature = "check"))]
mod link;
#[cfg_attr(target_os = "macos", path = "native_mac.rs")]
mod native;
mod num;
#[cfg_attr(windows, path = "os_win.rs")]
#[cfg_attr(target_os = "macos", path = "os_mac.rs")]
mod os;
mod rack;
mod server;
#[cfg(any(target_os = "macos", feature = "check"))]
mod sound;
mod store;
#[cfg(any(target_os = "macos", feature = "check"))]
mod try_it;
mod turns;
mod util;
mod worker;

use std::io::Read;

fn main() {
    let mut args = std::env::args_os().skip(1);
    let first = args.next().unwrap_or_default();
    match first.to_str().unwrap_or("?") {
        "" => return,
        "--worker" => return worker::run(),
        #[cfg(any(target_os = "macos", feature = "check"))]
        "--play" => return try_it::run(args.map(|a| a.to_string_lossy().into_owned()).collect()),
        #[cfg(feature = "check")]
        "--test" => return tests(args.map(|a| a.to_string_lossy().into_owned()).collect()),
        _ => {}
    }
    let home = std::path::PathBuf::from(first);
    if let Ok(f) = std::fs::File::create(home.join("log.txt")) { // 여기와 output.dll이 찍는 글이 모두 이 파일로 간다
        os::log_to(f);
    }
    if let Err(e) = server::serve(home) {
        eprintln!("{e}");
        std::process::exit(1);
    }
    let mut b = [0; 1024];
    while matches!(std::io::stdin().lock().read(&mut b), Ok(n) if n > 0) {}
    server::shut();
    std::process::exit(0); // 분석 중에 창을 닫아도 프로세스가 남지 않게 한다
}

/// 파이썬판과 결과를 견주는 시험용. 무엇을, 음원, 결과를 쓸 파일, 그 밖의 값
#[cfg(feature = "check")]
fn tests(a: Vec<String>) {
    let (what, src, to) = (a[0].as_str(), a[1].as_str(), a[2].as_str());
    let (no, f32s) = (worker::Asked::default(), |v: &[f32]| v.iter().flat_map(|v| v.to_le_bytes()).collect::<Vec<u8>>());
    util::clock("");
    let r: Result<Vec<u8>, analyze::Quit> = (|| Ok(match what {
        "source" => { // 재생할 때 푸는 소리. 넷째: 시작 위치, 다섯째: 바꿀 샘플레이트
            let (mut s, mut out) = (engine::Source::open(src, a[3].parse().unwrap())?, vec![]);
            let to: u32 = a[4].parse().unwrap();
            let mut c = if to > 0 && to != s.rate { av::Soxr::stream(s.rate, to) } else { None };
            while let Some(b) = s.next()? {
                match &mut c {
                    Some(c) => c.push(&b, false, &mut out),
                    None => out.extend(b),
                }
            }
            if let Some(c) = &mut c {
                c.push(&[], true, &mut out);
            }
            f32s(&out)
        }
        "cover" => av::cover(src, None, 640)?,
        "probe" => analyze::probe(src)?.to_string().into_bytes(),
        "sound" => try_it::sound(src),
        "host" => try_it::host(src),
        "chain" => try_it::chain(src),
        "levels" => f32s(&analyze::levels(src, &no)?),
        "kicks" => f32s(&kicks::find(src, &no)?),
        "decode" => f32s(&analyze::decode(src, &no)?.concat()),
        "half" => f32s(&analyze::half(&analyze::mono(&analyze::decode(src, &no)?))),
        "track" => {
            let (b, same, bpm, turned) = beats::track(&analyze::half(&analyze::mono(&analyze::decode(src, &no)?)), &no)?;
            serde_json::json!({"beats": b, "constant": same, "bpm": bpm, "turned": turned}).to_string().into_bytes()
        }
        "analyze" => {
            analyze::analyze(src, to.as_ref(), "title", &|_, _| {}, &|_| {}, (0.0, 0), false, None, &no)?;
            return Ok(vec![]);
        }
        _ => vec![],
    }))();
    match r {
        Ok(b) if what == "analyze" => drop(b),
        Ok(b) => std::fs::write(to, b).unwrap(),
        Err(e) => std::fs::write(format!("{to}.error"), format!("{e:?}")).unwrap(),
    }
}
