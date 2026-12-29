# Rust 엔진을 쓰는 Toneko를 Toneko-rust 폴더에 만든다. 파이썬판(build.ps1 -> Toneko 폴더)과 따로 둔다
param([switch]$check) # -check: 파이썬판과 견주는 시험 기능(--test)을 넣는다. 배포에는 쓰지 않는다
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$to = "$PSScriptRoot\Toneko-rust"; $env:CARGO_TARGET_DIR = Join-Path $env:TEMP "toneko-build\rust"
New-Item -ItemType Directory -Force "$to\files", "$to\engine\av" | Out-Null
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $meta = "$env:WINDIR\System32\WinMetadata"
# 소리를 내보내는 부분(output.cs, dsp.cs, rack.cs)과 엔진이 부르는 곳(bridge.cs). Windows에 들어 있는 C# 컴파일러로 만든다
& "$net\csc.exe" /nologo /target:library /optimize+ /unsafe /platform:x64 "/out:$to\engine\output.dll" output.cs dsp.cs rack.cs bridge.cs
if ($LASTEXITCODE) { throw "output.dll build failed" }
# VST 플러그인을 돌리는 프로그램
& "$net\csc.exe" /nologo /target:winexe /optimize+ /unsafe /platform:x64 /utf8output "/nowarn:0649,0169,0414" "/out:$to\engine\Toneko Rack.exe" /win32icon:icon.ico /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll vst.cs
if ($LASTEXITCODE) { throw "Toneko Rack.exe build failed" }
# 창과 화면
& "$net\csc.exe" /nologo /target:winexe /optimize+ /unsafe /platform:x64 /utf8output "/nowarn:0108,0162,0649,0169,0414" "/out:$to\Toneko.exe" /win32icon:icon.ico "/resource:icon.ico,icon.ico" `
  /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/r:$meta\Windows.Foundation.winmd" "/r:$meta\Windows.Media.winmd" `
  "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" "/r:$net\System.Runtime.WindowsRuntime.dll" controls.cs dsp.cs "ui\*.cs"
if ($LASTEXITCODE) { throw "Toneko.exe build failed (is Toneko still running?)" }
Copy-Item "$PSScriptRoot\web\*.ttf", "$PSScriptRoot\web\LICENSE_*" "$to\files" -Force
# 소리와 분석을 맡는 엔진. engine-rs\av는 PyAV 18.1.1에 들어 있던 FFmpeg 8.1.3에서 음악에 쓰지 않는 영상 인코더를 뺀 것(slim.py)
$cargo = "$env:USERPROFILE\.cargo\bin\cargo.exe"; $more = if ($check) { @("--features", "check") } else { @() }
$env:RUSTFLAGS = $null; $env:CARGO_ENCODED_RUSTFLAGS = @("-C", "target-feature=+crt-static", "--remap-path-prefix=$PSScriptRoot=toneko", "--remap-path-prefix=$env:USERPROFILE=~") -join [char]0x1f  # Visual C++ 런타임(VCRUNTIME140.dll)이 없는 컴퓨터에서도 켜지게 안에 넣고, 이 컴퓨터의 폴더 이름은 뺀다
$ErrorActionPreference = "Continue"
& $cargo build --release --quiet --manifest-path engine-rs\Cargo.toml @more
if ($LASTEXITCODE) { throw "engine build failed" }
$ErrorActionPreference = "Stop"
if ([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$env:CARGO_TARGET_DIR\release\toneko-engine.exe")) -match "(?i)VCRUNTIME\d+\.dll|MSVCP\d+\.dll") { throw "the engine still needs the Visual C++ runtime" }
if ([Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes("$env:CARGO_TARGET_DIR\release\toneko-engine.exe")).IndexOf("\Users\$env:USERNAME", [StringComparison]::OrdinalIgnoreCase) -ge 0) { throw "the engine contains the name of this user folder" }
Copy-Item "$env:CARGO_TARGET_DIR\release\toneko-engine.exe" "$to\engine\Toneko Engine.exe" -Force
Copy-Item "$PSScriptRoot\engine-rs\av\*.dll" "$to\engine\av" -Force
# 가져다 쓴 라이브러리들의 저작권 글을 한 파일로
$all = New-Object Text.StringBuilder
$add = { param($name, $files) [void]$all.Append("===== $name =====`r`n`r`n"); foreach ($f in $files) { [void]$all.Append([IO.File]::ReadAllText($f)).Append("`r`n`r`n") } }
& $add "soxr 1.2.0 (LGPL-2.1-or-later)" (Get-ChildItem engine-rs\csrc\soxr -File | Where-Object Name -match '^(LICEN|COPY)').FullName
& $add "FFmpeg 8.1.3 and its libraries, built for PyAV 18.1.1 (LGPL-3.0-or-later)" (Get-ChildItem engine-rs\av -File | Where-Object Name -match '^(LICEN|COPY)').FullName
foreach ($v in @("dav1d 1.5.4 (BSD-2-Clause)", "dav1d"), @("Opus 1.6.1 (BSD-3-Clause)", "opus"), @("zlib 1.3.2 (Zlib)", "zlib"), @("winpthreads (MIT and BSD-3-Clause)", "winpthreads")) { & $add $v[0] @("$PSScriptRoot\engine-rs\av\licenses\$($v[1]).txt") }
$json = (& $cargo metadata --format-version 1 --offline --filter-platform x86_64-pc-windows-msvc --manifest-path engine-rs\Cargo.toml) -join "`n" | ConvertFrom-Json
foreach ($p in $json.packages | Where-Object { $_.name -ne "toneko-engine" }) {
  & $add "$($p.name) $($p.version) ($($p.license))" @((Get-ChildItem (Split-Path $p.manifest_path) -File | Where-Object Name -match '^(LICEN|COPY|UNLICENSE)').FullName | Where-Object { $_ })
}
[IO.File]::WriteAllText("$to\files\LICENSE_ENGINE", $all.ToString())
Write-Output "OK: $to\Toneko.exe"
