# Antjam - tek seferlik git kurulumu (herkes klonladıktan sonra BİR KEZ çalıştırır)
# Kullanım:  powershell -ExecutionPolicy Bypass -File tools\setup-git.ps1
$ErrorActionPreference = "Stop"

$UnityVersion = (Get-Content "$PSScriptRoot\..\ProjectSettings\ProjectVersion.txt" |
    Select-String "m_EditorVersion:").ToString().Split(":")[1].Trim()

$candidates = @(
    "C:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor\Data\Tools\UnityYAMLMerge.exe",
    "D:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor\Data\Tools\UnityYAMLMerge.exe"
)
$merge = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $merge) {
    Write-Host "UnityYAMLMerge bulunamadi. Unity Hub'dan $UnityVersion surumunu kurun ya da yolu elle verin:" -ForegroundColor Yellow
    $merge = Read-Host "UnityYAMLMerge.exe tam yolu"
}

$mergePath = $merge -replace '\\', '/'
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'$mergePath' merge -p %O %B %A %A"
git config merge.unityyamlmerge.recursive binary

git lfs install --local
git config pull.rebase true
git config fetch.prune true
git config core.autocrlf false

Write-Host "Tamam. Unity $UnityVersion icin Smart Merge + LFS aktif." -ForegroundColor Green
