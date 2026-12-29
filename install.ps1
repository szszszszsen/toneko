# Toneko를 이 컴퓨터에 설치하거나, 이미 설치된 것을 새 버전으로 바꾼다 (관리자 권한 필요 없음)
# 처음 설치할 때만 곡 목록, 분석 결과, 설정을 옮긴다. 다시 설치하면 설치된 쪽의 것을 그대로 둔다
param([string]$Target = "$env:LOCALAPPDATA\Programs\Toneko", [string]$Name = "Toneko")
$ErrorActionPreference = "Stop"
$from = Join-Path $PSScriptRoot "Toneko-rust"
if (-not (Test-Path "$from\Toneko.exe")) { throw "Toneko.exe not found. Run build-rust.ps1 first." }
if (Get-Process Toneko, "Toneko Engine" -ErrorAction SilentlyContinue | Where-Object { $_.Path -in "$from\Toneko.exe", "$Target\Toneko.exe", "$Target\engine\Toneko Engine.exe" }) { throw "Toneko is running. Close it and try again." }

function Copy-Tree($a, $b, [string[]]$more = @()) {
    robocopy $a $b /E /NFL /NDL /NJH /NJS /NP /R:2 /W:1 @more | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copy failed: $a" }
}

New-Item -ItemType Directory -Force $Target | Out-Null
Copy-Tree "$from\engine" "$Target\engine" @("/PURGE")
Copy-Tree "$from\files" "$Target\files" @("/PURGE")
Copy-Item "$from\Toneko.exe" $Target -Force
foreach ($old in "_internal", "cache\numba") { if (Test-Path "$Target\$old") { Remove-Item "$Target\$old" -Recurse -Force } }  # 1.3까지 쓰던 프로그램 파일
Copy-Item "$PSScriptRoot\uninstall.ps1" $Target -Force
if (-not (Test-Path "$Target\library")) {
    foreach ($f in "settings.json", "ui.txt") { if (Test-Path "$from\$f") { Copy-Item "$from\$f" $Target -Force } }  # ui.txt: 음량, 마지막 곡과 위치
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
$size = [int]((Get-ChildItem "$Target\engine", "$Target\files", "$Target\Toneko.exe" -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
$run = "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$Target\uninstall.ps1`" -Name `"$Name`""
$values = @{ DisplayName = $Name; DisplayVersion = "1.8.0"; Publisher = "Toneko"; DisplayIcon = "$Target\Toneko.exe"; InstallLocation = $Target; UninstallString = $run; QuietUninstallString = "$run -Quiet" }
foreach ($k in $values.Keys) { Set-ItemProperty $key $k $values[$k] }
foreach ($k in "NoModify", "NoRepair") { Set-ItemProperty $key $k 1 -Type DWord }
Set-ItemProperty $key EstimatedSize $size -Type DWord
Write-Output "OK: $Target\Toneko.exe"
exit 0
