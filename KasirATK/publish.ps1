# Membuat paket aplikasi Kasir ATK untuk PC toko (OFFLINE, tanpa perlu instal .NET).
# Pakai:  powershell -ExecutionPolicy Bypass -File publish.ps1                       (Windows 64-bit, paling umum)
#         powershell -ExecutionPolicy Bypass -File publish.ps1 -Arch x86             (Windows 32-bit lama)
#         powershell -ExecutionPolicy Bypass -File publish.ps1 -Installer            (+ installer Setup.exe, butuh Inno Setup 6)
#         ... -Version 2026.12.2                                                     (bawaan: tanggal hari ini)
# Hasil:  folder ..\publish\KasirATK-<arch>  -> salin seluruh folder ke PC toko, jalankan KasirATK.exe.
#         dengan -Installer juga ..\publish\KasirATK-Setup-<versi>-<arch>.exe -> satu file, jalankan di PC toko.
param(
    [ValidateSet("x64", "x86")][string]$Arch = "x64",
    [switch]$Installer,
    [string]$Version = (Get-Date -Format "yyyy.M.d")
)

$ErrorActionPreference = "Stop"
$proj = Join-Path $PSScriptRoot "KasirATK.csproj"
$publishRoot = Join-Path $PSScriptRoot "..\publish"
$out  = Join-Path $publishRoot "KasirATK-$Arch"

Write-Host "Memeriksa paket yang rentan..."
dotnet list $proj package --vulnerable --include-transitive

if (Test-Path $out) { Remove-Item $out -Recurse -Force }

# Tanpa kompresi: buka aplikasi ~0,8 dtk vs ~1,5 dtk (exe lebih besar, ~150 MB).
dotnet publish $proj -c Release -r "win-$Arch" --self-contained true `
    -p:PublishReadyToRun=true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=false `
    -p:Version=$Version `
    -o $out
if ($LASTEXITCODE -ne 0) { throw "Publish gagal." }

Write-Host ""
Write-Host "SELESAI. Salin folder ini ke PC toko lalu jalankan KasirATK.exe:" -ForegroundColor Green
Write-Host (Resolve-Path $out)

if ($Installer) {
    $iscc = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) { throw "Inno Setup 6 belum terpasang. Pasang dengan: winget install JRSoftware.InnoSetup" }

    $iss = Join-Path $PSScriptRoot "installer.iss"
    & $iscc /Q "/DAppVersion=$Version" "/DArch=$Arch" "/DSourceDir=$(Resolve-Path $out)" "/DOutputDir=$(Resolve-Path $publishRoot)" $iss
    if ($LASTEXITCODE -ne 0) { throw "Membuat installer gagal." }

    $setup = Join-Path (Resolve-Path $publishRoot) "KasirATK-Setup-$Version-$Arch.exe"
    Write-Host ""
    Write-Host "INSTALLER SELESAI. Salin file ini ke PC toko lalu jalankan:" -ForegroundColor Green
    Write-Host $setup
}
