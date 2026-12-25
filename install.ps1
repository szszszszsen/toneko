# Toneko를 이 컴퓨터에 설치하거나, 이미 설치된 것을 새 버전으로 바꾼다 (관리자 권한 필요 없음)
# 처음 설치할 때만 곡 목록, 분석 결과, 설정을 옮긴다. 다시 설치하면 설치된 쪽의 것을 그대로 둔다
param([string]$Target = "$env:LOCALAPPDATA\Programs\Toneko", [string]$Name = "Toneko")
$ErrorActionPreference = "Stop"
$from = Join-Path $PSScriptRoot "Toneko"
if (-not (Test-Path "$from\Toneko.exe")) { throw "Toneko.exe not found. Run build.ps1 first." }
if (Get-Process Toneko -ErrorAction SilentlyContinue | Where-Object { $_.Path -in "$from\Toneko.exe", "$Target\Toneko.exe" }) { throw "Toneko is running. Close it and try again." }

function Copy-Tree($a, $b, [string[]]$more = @()) {
    robocopy $a $b /E /NFL /NDL /NJH /NJS /NP /R:2 /W:1 @more | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copy failed: $a" }
}

New-Item -ItemType Directory -Force $Target | Out-Null
Copy-Tree "$from\_internal" "$Target\_internal" @("/PURGE")
Copy-Item "$from\Toneko.exe" $Target -Force
if (Test-Path "$Target\cache\numba") { Remove-Item "$Target\cache\numba" -Recurse -Force }  # 예전 버전의 분석 라이브러리가 만들던 임시 파일
Copy-Item "$PSScriptRoot\uninstall.ps1" $Target -Force
if (-not (Test-Path "$Target\library")) {
    if (Test-Path "$from\cache\webview") { Copy-Tree "$from\cache\webview" "$Target\cache\webview" }  # 음량, 마지막 곡과 위치
    if (Test-Path "$from\settings.json") { Copy-Item "$from\settings.json" $Target -Force }
    if (Test-Path "$from\library") { Copy-Tree "$from\library" "$Target\library.part"; Rename-Item "$Target\library.part" "library" }  # 중간에 끊기면 다음에 다시 옮긴다
}

# 시작 메뉴와 바탕 화면
$shell = New-Object -ComObject WScript.Shell
foreach ($folder in [Environment]::GetFolderPath("Programs"), [Environment]::GetFolderPath("Desktop")) {
    $link = $shell.CreateShortcut("$folder\$Name.lnk")
    $link.TargetPath = "$Target\Toneko.exe"
    $link.WorkingDirectory = $Target
    $link.Description = "Music player"
    $link.Save()
}

# 설정 > 앱 > 설치된 앱
$key = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$Name"
New-Item $key -Force | Out-Null
$size = [int]((Get-ChildItem "$Target\_internal" -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
$run = "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$Target\uninstall.ps1`" -Name `"$Name`""
$values = @{ DisplayName = $Name; DisplayVersion = "1.3.1"; Publisher = "Toneko"; DisplayIcon = "$Target\Toneko.exe"; InstallLocation = $Target; UninstallString = $run; QuietUninstallString = "$run -Quiet" }
foreach ($k in $values.Keys) { Set-ItemProperty $key $k $values[$k] }
foreach ($k in "NoModify", "NoRepair") { Set-ItemProperty $key $k 1 -Type DWord }
Set-ItemProperty $key EstimatedSize $size -Type DWord
Write-Output "OK: $Target\Toneko.exe"
exit 0
