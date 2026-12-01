# Membuat paket aplikasi Kasir ATK untuk PC toko (OFFLINE, tanpa perlu instal .NET).
# Pakai:  powershell -ExecutionPolicy Bypass -File publish.ps1            (Windows 64-bit, paling umum)
#         powershell -ExecutionPolicy Bypass -File publish.ps1 -Arch x86  (Windows 32-bit lama)
# Hasil:  folder ..\publish\KasirATK-<arch>  -> salin seluruh folder ke PC toko, jalankan KasirATK.exe.
param([ValidateSet("x64", "x86")][string]$Arch = "x64")

$ErrorActionPreference = "Stop"
$proj = Join-Path $PSScriptRoot "KasirATK.csproj"
$out  = Join-Path $PSScriptRoot "..\publish\KasirATK-$Arch"

Write-Host "Memeriksa paket yang rentan..."
dotnet list $proj package --vulnerable --include-transitive

if (Test-Path $out) { Remove-Item $out -Recurse -Force }

# Tanpa kompresi: buka aplikasi ~0,8 dtk vs ~1,5 dtk (exe lebih besar, ~150 MB).
dotnet publish $proj -c Release -r "win-$Arch" --self-contained true `
    -p:PublishReadyToRun=true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=false `
    -o $out
if ($LASTEXITCODE -ne 0) { throw "Publish gagal." }

Write-Host ""
Write-Host "SELESAI. Salin folder ini ke PC toko lalu jalankan KasirATK.exe:" -ForegroundColor Green
Write-Host (Resolve-Path $out)
