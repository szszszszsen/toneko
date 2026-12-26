# Toneko.exe 다시 만들기 (library 폴더의 곡은 유지됨)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$env:PYTHONUTF8 = "1"
$work = Join-Path $env:TEMP "toneko-build"
# 아이콘만 바뀌면 예전 exe를 다시 쓰므로, exe는 항상 새로 만들게 한다
Remove-Item "$work\work\Toneko Engine\EXE-00.toc" -Force -ErrorAction SilentlyContinue
# 소리를 내보내는 부분(output.cs, dsp.cs)과 미디어 키(controls.cs). Windows에 들어 있는 C# 컴파일러로 만든다
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $meta = "$env:WINDIR\System32\WinMetadata"
& "$net\csc.exe" /nologo /target:library /optimize+ /unsafe /platform:x64 /out:output.dll "/r:$meta\Windows.Foundation.winmd" "/r:$meta\Windows.Media.winmd" `
  "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" "/r:$net\System.Runtime.WindowsRuntime.dll" output.cs dsp.cs rack.cs controls.cs
if ($LASTEXITCODE) { throw "output.dll build failed" }
# VST 플러그인을 돌리는 프로그램
& "$net\csc.exe" /nologo /target:winexe /optimize+ /unsafe /platform:x64 /utf8output "/nowarn:0649,0169,0414" "/out:Toneko Rack.exe" /win32icon:icon.ico /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll vst.cs
if ($LASTEXITCODE) { throw "Toneko Rack.exe build failed" }
# 창과 화면
New-Item -ItemType Directory -Force "$PSScriptRoot\Toneko\files" | Out-Null
& "$net\csc.exe" /nologo /target:winexe /optimize+ /unsafe /platform:x64 /utf8output "/nowarn:0108,0162,0649,0169,0414" /out:Toneko\Toneko.exe /win32icon:icon.ico "/resource:icon.ico,icon.ico" `
  /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "/r:$meta\Windows.Foundation.winmd" "/r:$meta\Windows.Media.winmd" `
  "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" "/r:$net\System.Runtime.WindowsRuntime.dll" controls.cs dsp.cs "ui\*.cs"
if ($LASTEXITCODE) { throw "Toneko.exe build failed (is Toneko still running?)" }
Copy-Item "$PSScriptRoot\web\*.ttf", "$PSScriptRoot\web\LICENSE_*" "$PSScriptRoot\Toneko\files" -Force
# 소리와 분석을 맡는 엔진
uv run pyinstaller host.py --name "Toneko Engine" --icon "$PSScriptRoot\icon.ico" --noconfirm --windowed --log-level WARN `
  --workpath "$work\work" --specpath $work --distpath "$work\dist" `
  --add-data "$PSScriptRoot\output.dll;." --add-data "$PSScriptRoot\Toneko Rack.exe;." --hidden-import analyze --exclude-module tkinter --exclude-module webview --exclude-module _ssl --exclude-module _hashlib
if ($LASTEXITCODE) { throw "build failed" }
# 음악에 쓰지 않는 영상 인코더 빼기 (Visual Studio Build Tools가 없으면 그대로 둔다)
uv run python slim.py "$work\dist\Toneko Engine" "$work\stubs"
if ($LASTEXITCODE) { throw "slim failed" }
robocopy "$work\dist\Toneko Engine" "$PSScriptRoot\Toneko\engine" /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "copy failed (is Toneko still running?)" }
Write-Output "OK: $PSScriptRoot\Toneko\Toneko.exe"
exit 0