# 다른 컴퓨터용 설치 파일 Toneko-Setup.exe 만들기. 먼저 build-rust.ps1을 실행해 둔다
# 이 컴퓨터의 곡 목록, 분석 결과, 설정은 넣지 않는다
$ErrorActionPreference = "Stop"
$from = "$PSScriptRoot\Toneko-rust"; $work = Join-Path $env:TEMP "toneko-setup"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory "$work\files" | Out-Null
foreach ($d in "engine", "files") {
    robocopy "$from\$d" "$work\files\$d" /E /XD __pycache__ /XF *.lib /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "copy failed" }
}
Copy-Item "$from\Toneko.exe", "$PSScriptRoot\uninstall.ps1" "$work\files"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory("$work\files", "$work\payload.zip", "Optimal", $false)
# 화면 배율이 높은 모니터에서도 또렷하게, 관리자 권한은 요구하지 않게
@'
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v3"><security><requestedPrivileges><requestedExecutionLevel level="asInvoker" uiAccess="false"/></requestedPrivileges></security></trustInfo>
  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1"><application><supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/></application></compatibility>
  <application xmlns="urn:schemas-microsoft-com:asm.v3"><windowsSettings><dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true</dpiAware></windowsSettings></application>
</assembly>
'@ | Set-Content "$work\setup.manifest" -Encoding utf8
& $csc /nologo /target:winexe /platform:x64 /optimize+ /utf8output "/out:$PSScriptRoot\Toneko-Setup.exe" "/win32icon:$PSScriptRoot\icon.ico" "/win32manifest:$work\setup.manifest" `
  "/resource:$work\payload.zip,payload.zip" "/resource:$PSScriptRoot\icon.ico,icon.ico" /r:System.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "$PSScriptRoot\setup.cs"
if ($LASTEXITCODE) { throw "compile failed" }
Remove-Item $work -Recurse -Force
Write-Output "OK: $PSScriptRoot\Toneko-Setup.exe ($([math]::Round((Get-Item "$PSScriptRoot\Toneko-Setup.exe").Length / 1MB)) MB)"
exit 0
