"""묶은 엔진에서 음악에 쓰지 않는 영상 인코더 dll을 빈 대체 파일로 바꾼다 (약 37MB).

slim.py <Toneko Engine 폴더> <작업 폴더>
FFmpeg의 dll은 켜질 때 이 파일들이 있어야만 열리므로 지울 수는 없다. 그래서 FFmpeg이 찾는 이름은 모두 있고,
부르면 "할 수 없음"이라고만 답하는 dll을 Visual Studio Build Tools로 만들어 그 자리에 둔다. FFmpeg 자체는 고치지 않는다.
libdav1d(AV1 디코더)는 AV1 영상이 든 음원의 첫 장면을 커버로 쓸 때 필요해 남긴다.
"""
import subprocess
import sys
from pathlib import Path

import pefile

# 이름의 앞부분 -> 대체 함수가 돌려줄 값. 0이 성공을 뜻하는 라이브러리는 오류 값을 돌려준다
DROP = {"libx265-": 0, "libx264-": 0, "libSvtAv1Enc-": -1, "libvpx-": 1, "libvmaf-": -1, "libvpl-": -3, "libwebp-": 0, "libwebpmux-": 0}
ZERO = {"vpx_codec_get_caps", "vpx_codec_version", "vpx_codec_version_str", "vpx_codec_build_config", "vpx_codec_err_to_string", "vpx_codec_error", "vpx_codec_error_detail",
        "vpx_codec_vp8_cx", "vpx_codec_vp8_dx", "vpx_codec_vp9_cx", "vpx_codec_vp9_dx", "vpx_codec_get_cx_data", "vpx_codec_get_frame", "vpx_img_wrap",
        "MFXLoad", "MFXCreateConfig", "vmaf_version"}  # 포인터나 정보를 돌려주는 것: 없음
DATA = {"x264_levels"}  # 함수가 아니라 표


def imports(f):
    p = pefile.PE(str(f), fast_load=True)
    p.parse_data_directories([1, 13])
    out = {}
    for kind in ("DIRECTORY_ENTRY_IMPORT", "DIRECTORY_ENTRY_DELAY_IMPORT"):
        for e in getattr(p, kind, []):
            out.setdefault(e.dll.decode().lower(), set()).update(i.name.decode() for i in e.imports if i.name)
    p.close()
    return out


def tools():
    where = Path(r"C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe")
    if not where.exists():
        return None
    at = subprocess.run([where, "-latest", "-products", "*", "-requires", "Microsoft.VisualStudio.Component.VC.Tools.x86.x64", "-property", "installationPath"], capture_output=True, text=True).stdout.strip()
    bat = Path(at, r"VC\Auxiliary\Build\vcvars64.bat")
    return bat if at and bat.exists() else None


def main(engine, work):
    libs = engine / "_internal" / "av.libs"
    bat = tools()
    if not bat:
        return print("slim.py: Visual Studio Build Tools not found, the video encoders are left in")
    work.mkdir(parents=True, exist_ok=True)
    before = sum(f.stat().st_size for f in libs.iterdir())
    drop = {f: v for f in libs.glob("*.dll") for k, v in DROP.items() if f.name.startswith(k)}
    if len(drop) != len(DROP):
        raise SystemExit("slim.py: the files in PyAV have changed: " + ", ".join(sorted(set(DROP) - {k for k in DROP for f in drop if f.name.startswith(k)})))
    needs = [imports(f) for f in [*engine.rglob("*.dll"), *engine.rglob("*.pyd")] if f not in drop]
    for f, value in drop.items():
        names = sorted(set().union(*(n.get(f.name.lower(), set()) for n in needs)))
        if not names:
            f.unlink()
            continue
        lines = [f"const int {n}[4096] = {{0}};" if n in DATA else f"long long {n}(void) {{ return {0 if n in ZERO else value}; }}" for n in names]
        c, d, o = work / "none.c", work / "none.def", work / f.name
        c.write_text("\n".join(lines), "ascii")
        d.write_text(f'LIBRARY "{f.name}"\nEXPORTS\n' + "\n".join(n + (" DATA" if n in DATA else "") for n in names), "ascii")
        run = f'call "{bat}" >nul && cl /nologo /O1 /GS- /c none.c && link /nologo /DLL /NOENTRY /NODEFAULTLIB /MACHINE:X64 /Brepro /DEF:none.def "/OUT:{f.name}" none.obj'
        r = subprocess.run(f'cmd /s /c "{run}"', cwd=work, capture_output=True, text=True, errors="replace")
        if r.returncode or not o.exists():
            raise SystemExit("slim.py: " + r.stdout + r.stderr)
        f.write_bytes(o.read_bytes())
    while True:  # 이제 아무도 찾지 않는 것
        used = set().union(*(imports(f) for f in [*engine.rglob("*.dll"), *engine.rglob("*.pyd")]))
        idle = [f for f in libs.glob("*.dll") if f.name.lower() not in used]
        if not idle:
            break
        for f in idle:
            print("removed", f.name)
            f.unlink()
    print(f"av.libs {before / 1048576:.1f} -> {sum(f.stat().st_size for f in libs.iterdir()) / 1048576:.1f} MB")


if __name__ == "__main__":
    main(Path(sys.argv[1]), Path(sys.argv[2]))
