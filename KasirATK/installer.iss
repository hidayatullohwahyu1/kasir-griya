; Installer Kasir ATK (Inno Setup 6). Dibuat otomatis oleh publish.ps1 -Installer; jangan dijalankan langsung
; kecuali dengan parameter /DAppVersion=... /DArch=x64|x86 /DSourceDir=... /DOutputDir=...
;
; Prinsip:
; - Hanya program yang dipasang (Program Files\KasirATK). DATA TOKO TIDAK PERNAH DISENTUH:
;   database & backup ada di %LOCALAPPDATA%\KasirATK dan tidak dihapus saat uninstall.
; - Pasang versi baru di atas versi lama = update. Aplikasi yang sedang berjalan ditutup dulu.
; - Database diperbarui (dan dibackup lebih dulu) oleh aplikasi sendiri saat pertama dibuka.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef Arch
  #define Arch "x64"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish\KasirATK-" + Arch
#endif
#ifndef OutputDir
  #define OutputDir "..\publish"
#endif

[Setup]
; AppId tetap (jangan diubah): Windows mengenali versi baru sebagai update aplikasi yang sama.
AppId={{6E2B7C1A-4F3D-4C8E-9A51-2D7F0B9E4A63}
AppName=Kasir Griya
AppVersion={#AppVersion}
AppVerName=Kasir Griya {#AppVersion}
AppPublisher=Griya Copy
DefaultDirName={autopf}\KasirATK
DefaultGroupName=Kasir Griya
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\KasirATK.exe
UninstallDisplayName=Kasir Griya
OutputDir={#OutputDir}
OutputBaseFilename=KasirATK-Setup-{#AppVersion}-{#Arch}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
; Hanya untuk uji otomatis (/CURRENTUSER): pemasangan biasa tetap ke Program Files.
PrivilegesRequiredOverridesAllowed=commandline
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Kasir Griya
SetupIconFile=Assets\KasirGriya.ico
; Nama grup lama ("Kasir ATK") tidak dipakai lagi: shortcut selalu "Kasir Griya".
UsePreviousGroup=no
#if Arch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

[Tasks]
Name: "desktopicon"; Description: "Buat shortcut di Desktop"; GroupDescription: "Shortcut:"

[Files]
Source: "{#SourceDir}\KasirATK.exe"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
; Shortcut nama lama dari versi sebelumnya (Kasir ATK) dihapus agar tidak dobel di pencarian Start.
Type: files; Name: "{autoprograms}\Kasir ATK\Kasir ATK.lnk"
Type: files; Name: "{autoprograms}\Kasir ATK\Uninstall Kasir ATK.lnk"
Type: dirifempty; Name: "{autoprograms}\Kasir ATK"
Type: files; Name: "{autodesktop}\Kasir ATK.lnk"

[Icons]
Name: "{group}\Kasir Griya"; Filename: "{app}\KasirATK.exe"; Comment: "Kasir ATK & Fotokopi Griya Copy"
Name: "{group}\Uninstall Kasir Griya"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Kasir Griya"; Filename: "{app}\KasirATK.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\KasirATK.exe"; Description: "Buka Kasir Griya sekarang"; Flags: nowait postinstall skipifsilent

[Messages]
FinishedLabel=Kasir Griya sudah terpasang.%n%nData toko (nota, stok, pelanggan, backup) tersimpan di folder data Windows dan tidak terpengaruh oleh pemasangan, update, maupun uninstall.

[Code]
function InitializeUninstall(): Boolean;
begin
  Result := MsgBox('Uninstall hanya menghapus PROGRAM Kasir Griya.' + #13#10 +
    'Data toko (database & backup) TIDAK dihapus dan tetap ada di folder:' + #13#10 +
    '%LOCALAPPDATA%\KasirATK' + #13#10#13#10 + 'Lanjutkan uninstall?', mbConfirmation, MB_YESNO) = IDYES;
end;
