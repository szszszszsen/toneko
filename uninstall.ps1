# 설치된 Toneko를 제거한다. 설정 > 앱에서 실행되며, 음악 원본 파일은 건드리지 않는다
# -Quiet: 묻지 않고 곡 목록과 설정을 남긴다
param([string]$Name = "Toneko", [switch]$Quiet)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms
$box = [System.Windows.Forms.MessageBox]
$here = $PSScriptRoot
if (-not (Test-Path "$here\Toneko.exe")) { exit 1 }
if (Get-Process Toneko, "Toneko Engine" -ErrorAction SilentlyContinue | Where-Object { $_.Path -in "$here\Toneko.exe", "$here\engine\Toneko Engine.exe" }) {
    if (-not $Quiet) { [void]$box::Show("Please close Toneko first, then try again.", $Name) }
    exit 1
}
$keep = $true
if (-not $Quiet) {
    $answer = $box::Show("Remove Toneko.`n`nKeep your playlists, beat corrections and settings for next time?`nYour music files are not touched either way.", $Name, "YesNoCancel", "Question")
    if ($answer -eq "Cancel") { exit 0 }
    $keep = $answer -eq "Yes"
}
Set-Location $env:TEMP
$items = @("engine", "files", "_internal", "cache", "log.txt", "dropouts.txt")
if (-not $keep) { $items += "library", "settings.json", "ui.txt" }
$items += "Toneko.exe", "uninstall.ps1"
# 설치한 것만 이름으로 지운다. 폴더는 비었을 때만 없앤다
foreach ($i in $items) { if (Test-Path "$here\$i") { Remove-Item "$here\$i" -Recurse -Force } }
if (-not (Get-ChildItem $here -Force)) { Remove-Item $here -Force }
foreach ($folder in [Environment]::GetFolderPath("Programs"), [Environment]::GetFolderPath("Desktop")) {
    if (Test-Path "$folder\$Name.lnk") { Remove-Item "$folder\$Name.lnk" -Force }
}
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$Name" -Recurse -Force -ErrorAction SilentlyContinue
if (-not $Quiet) { [void]$box::Show("Toneko was removed.", $Name) }
exit 0
