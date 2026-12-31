// csrc의 C 코드(FFmpeg, .NET과 잇는 shim.c와 soxr)를 함께 빌드하고, exe에 아이콘을 넣는다
use std::path::{Path, PathBuf};
use std::process::Command;

fn main() {
    println!("cargo:rerun-if-changed=csrc");
    println!("cargo:rerun-if-changed=../icon.ico");
    println!("cargo:rerun-if-changed=build.rs");
    let get = |k: &str| std::env::var(k).unwrap_or_default();
    let (win, x86) = (get("CARGO_CFG_TARGET_OS") == "windows", get("CARGO_CFG_TARGET_ARCH") == "x86_64");

    let mut shim = cc::Build::new();
    if win {
        shim.flag("/utf-8");
    }
    shim.file("csrc/shim.c").include("csrc/include").include("csrc/soxr").define("_CRT_SECURE_NO_WARNINGS", None).warnings(false).compile("shim");

    // 파이썬의 soxr 패키지와 같은 구성
    let soxr = |files: &[&str], fast: bool, name: &str| {
        let mut b = cc::Build::new();
        b.include("csrc/soxr").define("SOXR_LIB", None).define("_USE_MATH_DEFINES", None).define("_CRT_SECURE_NO_WARNINGS", None).define("NDEBUG", None).warnings(false).opt_level(2);
        if fast && win {
            b.flag("/fp:fast").define("__SSE__", None);
        }
        if name == "soxrs64" && !win {
            b.flag("-mavx");
        }
        for f in files {
            b.file(format!("csrc/soxr/{f}.c"));
        }
        b.compile(name);
    };
    soxr(&["soxr", "data-io", "dbesi0", "filter", "fft4g64", "cr", "cr32", "fft4g32", "cr64", "vr32"], false, "soxr");
    soxr(&["cr32s", "pffft32s", "util32s"], true, "soxrs32");
    if x86 {
        soxr(&["cr64s", "pffft64s", "util64s"], true, "soxrs64");
    }
    if !win { // 맥: mac/build.sh가 만들어 둔 FFmpeg을 엔진 안에 넣는다
        println!("cargo:rerun-if-env-changed=TONEKO_FFMPEG");
        println!("cargo:rustc-link-search=native={}/lib", get("TONEKO_FFMPEG"));
        for l in ["avformat", "avcodec", "swresample", "swscale", "avutil"] {
            println!("cargo:rustc-link-lib=static={l}");
        }
        println!("cargo:rustc-link-lib=z");
        return;
    }

    for l in ["ole32", "advapi32", "user32"] {
        println!("cargo:rustc-link-lib={l}");
    }
    icon();
}

/// Windows SDK의 rc.exe로 아이콘 자원을 만든다. 없으면 아이콘 없이 빌드한다
fn icon() {
    let out = PathBuf::from(std::env::var("OUT_DIR").unwrap());
    let ico = Path::new("../icon.ico").canonicalize();
    let root = Path::new(r"C:\Program Files (x86)\Windows Kits\10\bin");
    let mut rcs: Vec<PathBuf> = std::fs::read_dir(root).into_iter().flatten().flatten().map(|d| d.path().join(r"x64\rc.exe")).filter(|p| p.exists()).collect();
    rcs.sort();
    let (Ok(ico), Some(rc)) = (ico, rcs.pop()) else { return };
    let v: Vec<String> = std::env::var("CARGO_PKG_VERSION").unwrap().split('.').map(String::from).collect();
    let (nums, text) = (format!("{},{},{},0", v[0], v[1], v[2]), v.join("."));
    // rc.exe는 한글 경로를 못 읽을 수 있어 옆에 복사해 둔다
    std::fs::copy(ico, out.join("icon.ico")).unwrap();
    std::fs::write(out.join("app.rc"), format!("1 ICON \"icon.ico\"\r\n1 VERSIONINFO FILEVERSION {nums} PRODUCTVERSION {nums}\r\nBEGIN\r\n BLOCK \"StringFileInfo\" BEGIN BLOCK \"040904B0\" BEGIN\r\n VALUE \"FileDescription\", \"Toneko Engine\"\r\n VALUE \"ProductName\", \"Toneko\"\r\n VALUE \"FileVersion\", \"{text}\"\r\n VALUE \"ProductVersion\", \"{text}\"\r\n END END\r\n BLOCK \"VarFileInfo\" BEGIN VALUE \"Translation\", 0x409, 1200 END\r\nEND\r\n")).unwrap();
    if Command::new(rc).current_dir(&out).args(["/nologo", "/fo", "app.res", "app.rc"]).status().map(|s| s.success()).unwrap_or(false) {
        println!("cargo:rustc-link-arg-bins={}", out.join("app.res").display());
    }
}
