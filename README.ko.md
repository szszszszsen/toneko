# Toneko, a Kawaii Music Player

[English](README.md) • **한국어** • [日本語](README.ja.md)

Toneko는 지금 듣는 소리를 눈으로 보여 주는 Windows·맥용 음악 플레이어입니다. 박자, 키, 음량, 파형, 스펙트로그램이 한 화면에서 음악과 함께 움직입니다.

**[최신 버전 내려받기](https://github.com/szszszszsen/toneko/releases/latest)** • [설명서](설명서.txt) • [버그 제보](#버그-제보)

![Toneko Pink](docs/pink.png)

## 기능

**파일을 있는 그대로 재생합니다**
- 원본 파일을 바로 재생하고, 이어지는 곡 사이가 끊기지 않습니다.
- Windows에서는 기본 장치, 장치 독점 모드, ASIO로 출력합니다. 맥에서는 기본 장치나 직접 고른 장치로 출력합니다.
- mp3, wav, flac, ogg, opus, m4a, aac, aiff, wma, ape, wv, tta, mka와 재생목록 m3u/m3u8을 엽니다.
- 없거나 깨진 파일은 재생목록에 표시하고 건너뜁니다.

**음악을 보여 줍니다**
- **비트:** 템포, 마디의 첫 박, 키를 자동으로 찾고, 곡 중간에 템포가 바뀌어도 따라갑니다. 틀리면 단추로 고칠 수 있고, 고친 값은 곡마다 기억합니다.
- **미터:** 파형, 스코프, 스펙트럼, 스테레오 벡터, VU, LUFS, true peak, RMS max
- **스펙트로그램:** 마디 번호와 가장 큰 저음의 음이름이 함께 나옵니다.
- **재생목록**에 곡마다 키와 BPM이 나옵니다.

**원할 때만 소리를 다듬습니다**
- 프리셋이 있는 7밴드 이퀄라이저, 헤드폰용 크로스피드, 스테레오 폭
- 가지고 있는 64비트 VST, VST3 이펙트를 다섯 개까지 거는 이펙트 랙. 플러그인은 따로 띄운 프로그램에서 돌아서, 하나가 죽어도 음악은 이어집니다.
- true peak도 막는 리미터, 또는 부드럽게부터 딱딱하게까지 고르는 클리퍼. 줄어든 양을 보여 주는 미터가 있습니다.
- 처음에는 모두 꺼져 있고, 꺼져 있으면 소리를 건드리지 않습니다.

**화면에 맞춥니다**
- 테마 18가지: Basic 7가지와 스페셜한 Special 11가지
- 창의 모양에 따라 배치가 바뀝니다. 섹션 사이의 틈을 끌면 크기를 바꿀 수 있습니다.
- 설정과 이펙트 랙은 플레이어 위에 떠 있어서, 열어 둔 채로 계속 쓸 수 있습니다.

템포, 키, 킥은 자동으로 추정한 값이라 틀릴 수 있습니다.

## 테마

| Mint Black | Studio Blue |
|---|---|
| ![Mint Black](docs/mint.png) | ![Studio Blue](docs/blue.png) |

Special 테마 중 세 가지:

| Respect | Unattended |
|---|---|
| ![Respect](docs/respect.jpg) | ![Unattended](docs/unattended.jpg) |

| Umbra |
|---|
| ![Umbra](docs/umbra.jpg) |

## 설치

### Windows

64비트 Windows 10 이상, 빈 공간 약 250MB가 필요합니다.

1. [최신 릴리스](https://github.com/szszszszsen/toneko/releases/latest)에서 `Toneko-Setup.exe`를 받습니다.
2. 실행하고 **Install**을 누릅니다. 관리자 권한은 필요 없습니다.
3. "Windows의 PC 보호" 창이 뜨면 **추가 정보 > 실행**을 누릅니다. 서명이 없는 프로그램이라 뜨는 안내입니다.

### 맥

macOS 12 이상이 필요합니다. 애플 실리콘과 인텔 모두 같은 파일을 씁니다.

1. [최신 릴리스](https://github.com/szszszszsen/toneko/releases/latest)에서 `Toneko-Mac.zip`을 받아 압축을 풉니다.
2. `Toneko.app`을 응용 프로그램 폴더로 옮기고 거기서 엽니다.
3. 애플에 등록된 개발자의 서명이 없어서 처음에는 macOS가 막습니다. **완료**를 누른 다음, **시스템 설정 > 개인정보 보호 및 보안**에서 Toneko 옆의 **그래도 열기**를 누릅니다.

음악 파일이나 폴더를 창에 끌어다 놓고 곡을 더블클릭하면 재생됩니다.

## 단축키

기본값은 foobar2000과 비슷하며 **Settings > Shortcuts**에서 바꿀 수 있습니다. 맥에서는 Ctrl 대신 Cmd를 누릅니다.

| 입력 | 동작 |
|---|---|
| 더블클릭, Enter | 재생 |
| Space | 재생 / 일시정지 |
| Z / X / C / V / Shift+V | 정지 / 일시정지 / 재생 / 다음 / 이전 |
| ← → | 5초 이동 |
| 숫자판 4 / 6 | 10초 이동 (Ctrl: 1분) |
| + −, 음량 막대 위에서 휠 | 음량 |
| Ctrl+F, F3 | 검색 |
| Ctrl+O | 열기 (재생목록을 새로 채움) |
| Ctrl+N / Ctrl+S | 새 재생목록 / 재생목록 저장 |
| Ctrl+Tab / Ctrl+Shift+Tab | 다음 / 이전 재생목록 |
| Ctrl+Z / Ctrl+Y | 실행 취소 / 다시 실행 |
| Delete | 재생목록에서 제거 (파일은 남음) |
| [ / ] | 마디의 첫 박을 한 박 앞 / 뒤로 (Shift: 1/16마디) |
| F11 / Alt+A | 전체 화면 / 항상 위에 |
| Ctrl+E | 이펙트 랙 |
| Ctrl+P | 설정 |

## 파일과 개인정보

- 음악 파일을 복사하거나 바꾸지 않습니다. 어디에 있는지만 기억합니다.
- 재생목록, 분석 결과, 설정은 Windows에서는 `%LOCALAPPDATA%\Programs\Toneko`, 맥에서는 `~/Library/Application Support/Toneko`에 저장합니다.
- 인터넷으로는 GitHub에 최신 버전 번호만 물어보고, 새 버전이 나오면 한 번 알려 줍니다. 스스로 내려받지 않습니다. **Settings > General > New version alerts**에서 끌 수 있습니다.

## 버그 제보

버그를 찾으면 트위터(X)로 알려 주세요: **[@senjou_sz](https://x.com/senjou_sz)**

Toneko 버전, Windows인지 맥인지, 무엇을 하다가 생겼는지를 함께 적어 주시면 큰 도움이 됩니다. 스크린샷도 좋습니다.

## 엔진 구조

Toneko는 프로그램 하나가 아니라 작은 프로그램 여러 개로 나뉘어 있습니다. 창은 그리기만 하고, 소리와 분석은 그 뒤에서 따로 돕니다. 그래서 분석이 오래 걸리거나 플러그인이 죽어도 플레이어까지 멈추지 않습니다.

```mermaid
flowchart LR
    W["창<br/>ui/ (C#)"] <-->|"HTTP, 이 컴퓨터 안에서만"| E["엔진<br/>engine-rs/ (Rust)"]
    E <-->|"한 줄에 JSON 하나씩"| A["분석 프로세스<br/>할 일이 없으면 꺼짐"]
    E <-->|"공유 메모리"| R["Toneko Rack<br/>플러그인"]
    E --> D["소리 장치"]
```

| 프로그램 | 하는 일 |
|---|---|
| **창** | 화면을 그리고 마우스, 키보드, 재생목록 조작을 맡습니다. 엔진을 띄우고, 창이 닫히면 엔진도 끝납니다. |
| **엔진** | 음악을 재생하고 곡 목록을 관리합니다. 이 컴퓨터에서만 닿는 작은 서버를 열고, 창은 그곳에 묻고 시킵니다. |
| **분석 프로세스** | 곡을 읽고 분석하려고 엔진을 하나 더 띄운 것입니다. 할 일이 없으면 꺼져서 메모리를 돌려줍니다. 깨진 파일 때문에 죽어도 재생은 이어집니다. |
| **Toneko Rack** | 플러그인을 돌립니다. 이펙트 랙이 켜져 있고 비어 있지 않을 때만 뜹니다. 플러그인 때문에 죽으면 플러그인을 거치지 않은 소리로 이어 가고, 문제가 된 플러그인만 빼고 다시 띄웁니다. |

**파일에서 스피커까지**

```
파일 → 풀기(FFmpeg) → 필요하면 샘플레이트 변환(soxr) → 약 2초 미리 쌓기
     → 이퀄라이저 → 크로스피드 → 스테레오 폭 → 이펙트 랙 → 리미터 또는 클리퍼 → 장치
```

- 한 스레드가 앞을 미리 풀고, 다른 스레드가 출력부로 넘깁니다. 다음 곡을 알고 있으면 지금 곡에 이어서 풀기 때문에 곡 사이가 끊기지 않습니다.
- 이퀄라이저, 이펙트 랙, 리미터는 모두 미리 읽어 둔 소리를 처리합니다. 그래서 켜도 화면과 소리가 어긋나지 않습니다.
- 꺼진 기능은 아예 거치지 않습니다. 음량이 100%이고 모두 꺼져 있으면 출력 단계에서 소리의 값을 바꾸지 않습니다.

**파일에서 화면까지**

1. 곡이 바로 재생되기 시작하고, 그동안 분석 프로세스가 음량, 키, 템포, 박자, 스펙트로그램을 구합니다.
2. 템포는 곡 전체로 추정하고, 이어서 박자 위치와 마디의 첫 박을 찾습니다. 템포가 뚜렷하게 바뀌는 곡만 한 번 더 고칩니다.
3. 킥 드럼은 프로그램에 들어 있는 작은 신경망 몇 개로 찾습니다.
4. 결과는 압축해 저장합니다. 다음에 그 곡을 열면 처음부터 모두 채워져 있습니다.

**Windows와 맥은 코드 대부분을 함께 씁니다**

| | Windows | 맥 |
|---|---|---|
| 화면 코드 | `ui/` | 같은 `ui/` |
| 그리기 | Direct2D, DirectWrite | Metal 위의 Skia (`mac/ui/skia.cs`) |
| 재생, 분석, 곡 목록 | `engine-rs/src/` | 같은 `engine-rs/src/` |
| 소리 출력 | WASAPI, ASIO (`output.cs`) | Core Audio (`native_mac.rs`) |
| 소리 다듬기 | `dsp.cs` | `sound.rs` (같은 계산을 Rust로 옮긴 것) |
| 이펙트 랙 프로그램 | `vst.cs` | `engine-rs/src/host/` |

<details>
<summary><code>engine-rs/src/</code>의 파일들</summary>

| 파일 | 하는 일 |
|---|---|
| `main.rs`, `server.rs`, `http.rs` | 켜기, 곡 목록과 설정, 창과 이야기하는 서버 |
| `engine.rs` | 재생: 미리 풀기, 쌓아 두기, 다음 곡으로 잇기 |
| `av.rs` | FFmpeg로 파일을 열고 풀기 |
| `worker.rs`, `analyze.rs`, `num.rs` | 분석 프로세스, 음량, 키, 스펙트로그램 |
| `beats.rs`, `turns.rs` | 템포, 박자, 첫 박 / 곡 중간의 템포 변화 |
| `kicks.rs` | 킥 드럼 |
| `store.rs` | 분석 결과를 저장하고 읽기 |
| `rack.rs`, `ahead.rs`, `link.rs` | 이펙트 랙 관리, 랙의 소리 길, 공유 메모리 |
| `native.rs`, `native_mac.rs`, `sound.rs` | 소리 출력 |

</details>

## 소스에서 빌드하기

**Windows:** [Rust](https://rustup.rs/)와 Visual Studio Build Tools(C++)가 필요합니다.

```powershell
.\build-rust.ps1
.\Toneko-rust\Toneko.exe
```

그다음 `build-setup.ps1`은 설치 파일을 만들고, `install.ps1`은 빌드한 것을 이 PC에 설치합니다.

**맥:** 애플 실리콘 맥과 Xcode Command Line Tools, Rust, .NET 10 SDK, nasm이 필요합니다.

```bash
bash mac/build.sh arm64
bash mac/build.sh x86_64
bash mac/app.sh
```

`mac/out/Toneko.app`이 만들어집니다. `.github/workflows/mac.yml`은 GitHub에서 같은 일을 하고 시험까지 돌립니다.

코드의 주석은 한국어입니다. `*.py` 파일들과 `build.ps1`은 1.7.2까지 쓰던 파이썬 엔진이며 참고용으로 남겨 두었습니다.

## 라이선스

Toneko는 [GPL-3.0](LICENSE)으로 배포합니다. 사용한 오픈소스와 각 라이선스는 [THIRD-PARTY.txt](THIRD-PARTY.txt)에 있습니다. ASIO와 VST는 Steinberg Media Technologies GmbH의 상표입니다.

Made by [senjou](https://x.com/senjou_sz)
