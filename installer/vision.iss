; Instalator Vision dla Windows (Inno Setup 6).
;
; Budowanie (z katalogu głównego repozytorium):
;   dotnet publish src/Vision.Desktop -c Release -r win-x64 --self-contained true -o artifacts/pc
;   iscc /DAppVersion=0.1.0 installer/vision.iss
;
; Wynik: artifacts/Vision-Setup-<wersja>.exe

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

#define AppName "Vision"
#define AppPublisher "Adam Osmański"
#define AppUrl "https://github.com/adamosmanski/Vision"
#define AppExe "Vision.exe"
#define FramesPort "5000"
#define DiscoveryPort "5001"

[Setup]
; Stały identyfikator aplikacji: po nim instalator rozpoznaje aktualizację. Nie zmieniać.
AppId={{1558DABA-E54F-4EA2-8396-BDFACDA4CD25}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\src\Vision.Desktop\Assets\appicon.ico
LicenseFile=..\LICENSE
OutputDir=..\artifacts
OutputBaseFilename=Vision-Setup-{#AppVersion}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Rejestracja kamery wirtualnej i reguły zapory wymagają uprawnień administratora
PrivilegesRequired=admin
; Zamyka uruchomione Vision przed aktualizacją
CloseApplications=yes
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\artifacts\pc\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\third_party\softcam\LICENSE"; DestDir: "{app}\licenses"; DestName: "softcam-LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Kamera wirtualna „DirectShow Softcam”
Filename: "{sys}\regsvr32.exe"; Parameters: "/s ""{app}\softcam.dll"""; \
  StatusMsg: "Rejestruję kamerę wirtualną..."; Flags: runhidden waituntilterminated

; Zapora: najpierw usuwamy stare reguły (przy aktualizacji), potem dodajemy nowe.
; Tylko sieci prywatne: w publicznych sieciach (kawiarnia, hotel) porty pozostają zamknięte.
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (obraz)"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (wykrywanie)"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; \
  Parameters: "advfirewall firewall add rule name=""Vision (obraz)"" dir=in action=allow protocol=TCP localport={#FramesPort} profile=private program=""{app}\{#AppExe}"""; \
  StatusMsg: "Konfiguruję zaporę..."; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; \
  Parameters: "advfirewall firewall add rule name=""Vision (wykrywanie)"" dir=in action=allow protocol=UDP localport={#DiscoveryPort} profile=private program=""{app}\{#AppExe}"""; \
  Flags: runhidden waituntilterminated

Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\regsvr32.exe"; Parameters: "/u /s ""{app}\softcam.dll"""; Flags: runhidden waituntilterminated; RunOnceId: "UnregisterSoftcam"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (obraz)"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveFirewallFrames"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (wykrywanie)"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveFirewallDiscovery"
