# Toneko.exe 다시 만들기 (library 폴더의 곡은 유지됨)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$env:PYTHONUTF8 = "1"
$work = Join-Path $env:TEMP "toneko-build"
# 아이콘만 바뀌면 예전 exe를 다시 쓰므로, exe는 항상 새로 만들게 한다
Remove-Item "$work\work\Toneko\EXE-00.toc" -Force -ErrorAction SilentlyContinue
# 소리를 내보내는 부분(output.cs)과 미디어 키(controls.cs). Windows에 들어 있는 C# 컴파일러로 만든다
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $meta = "$env:WINDIR\System32\WinMetadata"
& "$net\csc.exe" /nologo /target:library /optimize+ /unsafe /platform:x64 /out:output.dll "/r:$meta\Windows.Foundation.winmd" "/r:$meta\Windows.Media.winmd" `
  "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" "/r:$net\System.Runtime.WindowsRuntime.dll" output.cs controls.cs
if ($LASTEXITCODE) { throw "output.dll build failed" }
uv run pyinstaller app.py --name Toneko --icon "$PSScriptRoot\icon.ico" --noconfirm --windowed --log-level WARN `
  --workpath "$work\work" --specpath $work --distpath "$work\dist" `
  --add-data "$PSScriptRoot\web;web" --add-data "$PSScriptRoot\icon.ico;." --add-data "$PSScriptRoot\output.dll;." --hidden-import analyze --exclude-module tkinter
if ($LASTEXITCODE) { throw "build failed" }
New-Item -ItemType Directory -Force "$PSScriptRoot\Toneko" | Out-Null
robocopy "$work\dist\Toneko\_internal" "$PSScriptRoot\Toneko\_internal" /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "copy failed (is Toneko still running?)" }
Copy-Item "$work\dist\Toneko\Toneko.exe" "$PSScriptRoot\Toneko\" -Force
Write-Output "OK: $PSScriptRoot\Toneko\Toneko.exe"
exit 0