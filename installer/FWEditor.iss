; FWEditör installer — Inno Setup 6 script.
;
; Inno Setup is free (open source, no licence fee, no royalties), which keeps the whole
; toolchain free as required. Build with:
;
;   iscc installer\FWEditor.iss
;
; Produces installer\Output\FWEditorSetup.exe. The installer:
;   * installs FWEditör and its Unity package
;   * registers the firewing:// protocol so "Katıl" buttons on the website work
;   * optionally installs Unity Hub if it is missing (FWEditör is a Unity extension)

#define AppName        "FWEditor"
#define AppVersion     "0.1.0"
#define AppPublisher   "FireWing"
#define AppURL         "https://firewing.pro"
#define UnityVersion   "6000.3.18f1"

[Setup]
AppId={{8F3C2A61-4B7D-4E19-9C55-FIREWING0001}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/support
DefaultDirName={autopf}\FireWing\FWEditor
DefaultGroupName=FireWing
OutputDir=Output
OutputBaseFilename=FWEditorSetup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Per-machine install needs elevation; the protocol handler is registered per-user
; either way so it works without admin rights on locked-down machines.
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\LICENSE
SetupIconFile=firewing.ico
UninstallDisplayIcon={app}\FWEditor.exe

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "protocol";    Description: "firewing:// bağlantılarını FWEditör ile aç"; GroupDescription: "Entegrasyon"
Name: "unityhub";    Description: "Unity Hub kurulu değilse indir (gerekli)"; GroupDescription: "Bağımlılıklar"

[Files]
; Payload produced by FWEditor > Build > Export FWEditor Package.
Source: "..\Build\FWEditor\FWEditor.unitypackage"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Build\FWEditor\*";                     DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\docs\FWEDITOR.md";                     DestDir: "{app}\docs"; Flags: ignoreversion
Source: "..\tools\asset-library\manifest.json";    DestDir: "{app}\assets"; Flags: ignoreversion
Source: "UnityHubSetup.exe";                       DestDir: "{tmp}"; Flags: deleteafterinstall; Tasks: unityhub; Check: not UnityHubInstalled

[Icons]
Name: "{group}\FWEditör";            Filename: "{app}\FWEditor.exe"
Name: "{group}\FireWing.pro";        Filename: "{#AppURL}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\FWEditör";      Filename: "{app}\FWEditor.exe"; Tasks: desktopicon

[Registry]
; Protocol handler for firewing://connect/<address> links from the website.
Root: HKCU; Subkey: "Software\Classes\firewing"; ValueType: string; ValueName: ""; ValueData: "URL:FireWing Protocol"; Tasks: protocol; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\firewing"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""; Tasks: protocol
Root: HKCU; Subkey: "Software\Classes\firewing\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\FWEditor.exe,0"; Tasks: protocol
Root: HKCU; Subkey: "Software\Classes\firewing\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\FWEditor.exe"" ""%1"""; Tasks: protocol

[Run]
Filename: "{tmp}\UnityHubSetup.exe"; Parameters: "/S"; StatusMsg: "Unity Hub kuruluyor…"; Tasks: unityhub; Check: not UnityHubInstalled; Flags: waituntilterminated
Filename: "{app}\FWEditor.exe"; Description: "FWEditör'ü başlat"; Flags: nowait postinstall skipifsilent

[Code]
function UnityHubInstalled(): Boolean;
begin
  Result := FileExists(ExpandConstant('{autopf}\Unity Hub\Unity Hub.exe'))
         or FileExists(ExpandConstant('{localappdata}\Programs\Unity Hub\Unity Hub.exe'));
end;

function InitializeSetup(): Boolean;
begin
  Result := True;

  if not UnityHubInstalled() then
  begin
    // Informational, not a hard stop: some users manage Unity installs themselves.
    MsgBox('Unity Hub bulunamadı.' + #13#10 + #13#10 +
           'FWEditör, Unity ' + '{#UnityVersion}' + ' üzerinde çalışan bir editör uzantısıdır. ' +
           'Kurulum sırasında "Unity Hub indir" seçeneğini işaretli bırakın veya ' +
           'https://unity.com/download adresinden elle kurun.',
           mbInformation, MB_OK);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    // Best effort: opening the .unitypackage lets Unity import FWEditör into whichever
    // project the user has open, which is the normal way to install an extension.
    ShellExec('open', ExpandConstant('{app}\docs\FWEDITOR.md'), '', '', SW_SHOWNORMAL, ewNoWait, ResultCode);
  end;
end;
