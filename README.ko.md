# Toneko

음악을 재생하면서 박자, 키, 음량, 스펙트로그램을 한 화면에 보여 주는 Windows용 음악 플레이어.

[English](README.md) • [다운로드](https://github.com/szszszszsen/toneko/releases/latest) • [설명서](설명서.txt)

![Toneko Pink](docs/pink.png)

## 설치

1. [최신 릴리스](https://github.com/szszszszsen/toneko/releases/latest)에서 `Toneko-Setup.exe`를 받습니다.
2. 실행하고 **Install**을 누릅니다. 관리자 권한은 필요 없습니다.
3. 음악 파일이나 폴더를 창에 끌어다 놓고, 곡을 더블클릭합니다.

"Windows의 PC 보호" 창이 뜨면 **추가 정보 > 실행**을 누르세요. 서명이 없는 프로그램이라 뜨는 안내입니다.

필요한 환경: 64비트 Windows 10 이상, 빈 공간 약 250MB.

## 기능

- **재생:** 원본 파일을 바로 재생하고, 이어지는 곡 사이가 끊기지 않습니다. 출력은 Windows 기본 장치, 장치 독점(exclusive), ASIO에서 고릅니다. ASIO는 장치가 지금 도는 샘플레이트를 따라갑니다.
- **지원 형식:** mp3, wav, flac, ogg, opus, m4a, aac, aiff, wma, ape, wv, tta, mka, m3u/m3u8 목록
- **METER:** 파형, 스코프, 스펙트럼, 스테레오 벡터, VU, LUFS, true peak, RMS MAX
- **SPECTROGRAM:** 마디 번호가 붙은 스펙트로그램과 지금 가장 큰 저음의 음이름
- **BEAT:** 템포, 마디 첫 박, 키를 자동으로 찾고, 곡 중간에 템포가 바뀌면 따라갑니다. 틀리면 손으로 고칠 수 있고 곡마다 저장됩니다.
- **DSP:** 7밴드 이퀄라이저와 프리셋, crossfeed, 좌우 폭, 설치해 둔 64비트 VST·VST3 이펙트를 거는 다섯 칸짜리 랙, 리미터(true peak까지 막기 선택) 또는 클리퍼(Soft~Hard)와 줄어든 양을 보여 주는 미터. 처음에는 모두 꺼져 있고, 꺼져 있으면 소리를 바꾸지 않습니다.
- **재생목록:** 여러 개를 만들고, 끌어서 순서를 바꾸고, 창 밖으로 끌어 원본 파일을 복사합니다.
- **테마:** Basic 10가지와 스페셜한 Special 테마 11가지. 창 비율에 따라 배치가 바뀌고, 섹션 사이의 틈을 끌어 크기를 바꿀 수 있습니다.

박자와 키는 추정값이라 틀릴 수 있습니다.

새 버전이 나오면 프로그램 화면에 한 번 알려 줍니다. GitHub에 마지막 버전 번호만 물어보고, 자동으로 받지는 않습니다. **Settings > General > New version alerts**에서 끌 수 있습니다.

| Mint Black | Teal Night |
|---|---|
| ![Mint Black](docs/mint.png) | ![Teal Night](docs/teal.png) |

## 조작

| 조작 | 동작 |
|---|---|
| 더블클릭, Enter | 재생 |
| Space | 재생·일시정지 |
| Z / X / C / V / Shift+V | 정지 / 일시정지 / 재생 / 다음 / 이전 |
| ← → | 5초 이동 |
| 숫자판 4 / 6 | 10초 이동 (Ctrl을 누르면 1분) |
| + −, 음량 막대 위에서 휠 | 음량 |
| Ctrl+F, F3 | 검색 |
| Ctrl+O | 열기 (목록을 새로 채우고 재생) |
| Ctrl+N / Ctrl+S | 새 재생목록 / m3u8로 저장 |
| Ctrl+Tab / Ctrl+Shift+Tab | 다음 / 이전 재생목록 |
| Ctrl+Z / Ctrl+Y | 실행 취소 / 다시 실행 |
| Delete | 목록에서 제거 (원본 파일은 유지) |
| [ / ] | 마디 첫 박을 한 박 앞으로 / 뒤로 (Shift를 누르면 1/16마디) |
| F11 / Alt+A | 전체 화면 / 항상 위에 표시 |
| Ctrl+P | 설정 |

단축키는 **Settings > Shortcuts**에서 바꿀 수 있습니다. 나머지는 [설명서](설명서.txt)에 있습니다.

원본 파일은 복사하거나 바꾸지 않고 위치만 기억합니다. 곡 목록, 분석 결과, 설정은 `%LOCALAPPDATA%\Programs\Toneko`에 저장됩니다.

## 소스에서 실행하고 빌드하기

[Rust](https://rustup.rs/)와 Visual Studio Build Tools(C++)가 필요합니다.

```powershell
.\build-rust.ps1
.\Toneko-rust\Toneko.exe
```

- `build-rust.ps1`: 창과 엔진을 `Toneko-rust\`에 만들기
- `build-setup.ps1`: 설치 파일 `Toneko-Setup.exe` 만들기 (`build-rust.ps1` 다음에)
- `install.ps1`: 빌드한 것을 이 컴퓨터에 설치하기

맥 버전은 베타입니다([릴리스](https://github.com/szszszszsen/toneko/releases)). 빌드하려면 애플 실리콘 맥에 Xcode Command Line Tools, Rust, .NET 10 SDK, nasm이 필요합니다.

```bash
bash mac/build.sh arm64
bash mac/build.sh x86_64
bash mac/app.sh
```

애플 실리콘과 인텔에서 모두 되는 `mac/out/Toneko.app`이 만들어집니다. `.github/workflows/mac.yml`은 GitHub에서 똑같이 빌드하고 시험까지 합니다.
| 파일 | 하는 일 |
|---|---|
| `ui/` | 프로그램 창과 화면 그리기 (Direct2D) |
| `engine-rs/src/` | 엔진: `server.rs`(창과 통신하는 내부 서버, 이 PC 안에서만 열림), `engine.rs`(재생), `av.rs`(파일과 태그 읽기), `analyze.rs`(음량, 키), `beats.rs`, `turns.rs`(템포, 첫 박, 템포 변화), `kicks.rs`(킥), `store.rs`, `rack.rs` |
| `engine-rs/csrc/` | 엔진과 FFmpeg, .NET을 잇는 C 코드와 soxr 소스 |
| `engine-rs/av/` | 음악 파일을 읽는 FFmpeg. 영상 인코더는 뺐음 (`slim.py`) |
| `bridge.cs`, `output.cs`, `controls.cs` | 엔진이 부르는 곳, WASAPI·ASIO 출력, 미디어 키 |
| `dsp.cs` | 이퀄라이저, crossfeed, 좌우 폭, 리미터와 클리퍼 |
| `rack.cs`, `vst.cs` | 이펙트 랙: 소리 전달, 플러그인을 돌리는 별도 프로그램 |
| `mac/` | 맥 버전: 창과 화면 그리기(`ui/`, Skia), 빌드와 시험 스크립트 |
| `web/` | 글꼴 |
| `*.py`, `build.ps1` | 1.7.2까지 쓰던 파이썬 엔진. 참고용으로 남겨 둠 |

## 라이선스

Toneko는 [GPL-3.0](LICENSE)입니다. 함께 쓰는 오픈소스와 각각의 라이선스는 [THIRD-PARTY.txt](THIRD-PARTY.txt)에 있습니다. ASIO와 VST는 Steinberg Media Technologies GmbH의 상표입니다.

만든 사람: [senjou](https://x.com/senjou_sz)
