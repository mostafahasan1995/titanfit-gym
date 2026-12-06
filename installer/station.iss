; TitanFit Station setup (reception and cafeteria PCs): the Reception and/or Cafeteria app (and the Admin app if wanted),
; shortcuts, and %ProgramData%\TitanFit\station.json with the server address. Built in CI by installer/build-installers.ps1.
; Silent: TitanFit-Station-Setup-x.y.z.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /COMPONENTS="reception,cafeteria"
;         /SERVERURL=http://SERVER-PC:5080 [/LOG=file]
; Exit code 1 = invalid /SERVERURL, 7 = no app chosen, 21 = station.json could not be written,
; 22 = the Visual C++ runtime for the Reception camera could not be installed (the apps are installed).
; With the Reception app it installs the bundled Visual C++ v14 x64 runtime (vc_redist.x64.exe /install /quiet /norestart)
; when it is missing or older, for OpenCV (the camera). The setup log says what it did ("VC++ runtime x64: ...").
; Uninstall: the dialog (common.iss) offers "Also delete all gym data", unchecked. Silent: unins00N.exe /VERYSILENT
;   [/WIPEDATA]: without /WIPEDATA the station data is kept; with it station-wipe.ps1 deletes local\ and the station's log
;   (station.json is kept).

#ifndef AppVersion
  #define AppVersion "0.0.0-dev"
#endif
#ifndef FileVersion
  #define FileVersion "0.0.0.0"
#endif
#ifndef PayloadDir
  #error Define PayloadDir: the folder with Gym.Reception.exe, Gym.Cafeteria.exe and Gym.Admin.exe
#endif
#ifndef BrandDir
  #error Define BrandDir: the folder with the wizard images and titanfit.ico
#endif
#ifndef VCRedistVersion
  #error Define VCRedistVersion: the file version of PayloadDir\vc_redist.x64.exe, e.g. 14.44.35211.0
#endif

[Setup]
AppId={{5891D355-E549-4044-8A8D-82BD75ADCEEA}
AppName=TitanFit Station
AppVersion={#AppVersion}
AppVerName=TitanFit Station {#AppVersion}
AppPublisher=TITANFIT
AppCopyright=Copyright (C) TITANFIT
VersionInfoVersion={#FileVersion}
VersionInfoProductName=TitanFit Gym
VersionInfoProductTextVersion={#AppVersion}
VersionInfoDescription=TitanFit Station Setup
DefaultDirName={autopf}\TitanFit
DisableDirPage=yes
DefaultGroupName=TitanFit
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputBaseFilename=TitanFit-Station-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern dark
WizardImageFile={#BrandDir}\wizard-202x386.png,{#BrandDir}\wizard-269x515.png,{#BrandDir}\wizard-336x643.png,{#BrandDir}\wizard-430x824.png
WizardSmallImageFile={#BrandDir}\small-58.png,{#BrandDir}\small-77.png,{#BrandDir}\small-97.png,{#BrandDir}\small-124.png,{#BrandDir}\small-159.png
SetupIconFile={#BrandDir}\titanfit.ico
UninstallDisplayIcon={app}\Setup\titanfit.ico
UninstallDisplayName=TitanFit Station
SetupLogging=yes
ShowLanguageDialog=yes
; Never let Restart Manager close programs: it closes every program that has one of our files open, also one that only
; reads it (an antivirus, a backup or management agent; in CI the runner's own agent). close-apps.ps1 closes our own
; apps before the files are replaced (PrepareToInstall) or removed (the uninstall) and waits for such readers.
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ar"; MessagesFile: "compiler:Languages\Arabic.isl"

[CustomMessages]
; The uninstall dialog and its last message (common.iss; they replace Inno Setup's own question and message).
; %1 = the data folder (C:\ProgramData\TitanFit), %2 = an error code or reason.
en.UninstallTitle=Uninstall TitanFit Station
ar.UninstallTitle=إزالة TitanFit Station
en.UninstallIntro=Remove TitanFit Station from this PC?%n%nThe apps and their shortcuts are removed. The station's data stays on this PC for the next install: its copy of the gym data, with any changes not sent to the server yet (%1\local), and the station settings (%1\station.json).
ar.UninstallIntro=هل تريد إزالة TitanFit Station من هذا الجهاز؟%n%nستُزال التطبيقات واختصاراتها. بيانات المحطة تبقى على هذا الجهاز للتثبيت القادم: نسختها من بيانات النادي مع أي تغييرات لم تُرسل إلى الخادم بعد (%1\local)، وإعدادات المحطة (%1\station.json).
en.WipeOption=Also delete all gym data
ar.WipeOption=حذف كل بيانات النادي أيضًا
en.WipeNote=This PC's copy of the gym data, its offline logins, the changes not sent to the server yet, and its logs. The station settings (server address, camera, printer, language, theme) are kept.
ar.WipeNote=نسخة هذا الجهاز من بيانات النادي، وحسابات الدخول دون اتصال، والتغييرات التي لم تُرسل إلى الخادم بعد، وسجلاته. إعدادات المحطة (عنوان الخادم والكاميرا والطابعة واللغة والمظهر) تبقى.
en.WipeWarning=Delete the gym data on this PC?%n%nThis deletes, on this PC only:%n• its encrypted copy of the gym data and its key%n• the offline logins%n• the changes not sent to the server yet: work done offline that is still waiting is lost%n• the station logs%n%nKept: the station settings (server address, camera, printer, language, theme). The server's data is not touched: after a new Station setup, this PC loads everything from the server again.%n%nThis cannot be undone. Delete the gym data on this PC and uninstall?
ar.WipeWarning=هل تريد حذف بيانات النادي على هذا الجهاز؟%n%nسيُحذف، على هذا الجهاز فقط:%n• نسخته المشفّرة من بيانات النادي ومفتاحها%n• حسابات الدخول دون اتصال%n• التغييرات التي لم تُرسل إلى الخادم بعد: العمل الذي تم دون اتصال وما زال ينتظر سيضيع%n• سجلات المحطة%n%nيبقى: إعدادات المحطة (عنوان الخادم والكاميرا والطابعة واللغة والمظهر). بيانات الخادم لا تُمس: بعد إعداد محطة جديد يحمّل هذا الجهاز كل شيء من الخادم مرة أخرى.%n%nلا يمكن التراجع عن هذا. هل تريد حذف بيانات النادي على هذا الجهاز والإزالة؟
en.UninstallButton=Uninstall
ar.UninstallButton=إزالة
en.UninstallCancel=Cancel
ar.UninstallCancel=إلغاء
en.UninstallKept=TitanFit Station was removed. The station's data and settings were kept in %1.
ar.UninstallKept=تمت إزالة TitanFit Station. بيانات المحطة وإعداداتها بقيت محفوظة في %1.
en.UninstallWiped=TitanFit Station was removed and the gym data on this PC was deleted. The station settings were kept in %1\station.json.
ar.UninstallWiped=تمت إزالة TitanFit Station وحُذفت بيانات النادي على هذا الجهاز. إعدادات المحطة بقيت في %1\station.json.
en.UninstallWipeFailed=TitanFit Station was removed, but not all of the gym data on this PC could be deleted (error %2).%n%nDelete the folder %1\local by hand.
ar.UninstallWipeFailed=تمت إزالة TitanFit Station، لكن تعذر حذف كل بيانات النادي على هذا الجهاز (الخطأ %2).%n%nاحذف المجلد %1\local يدويًا.
en.UninstallRestartFailed=The uninstall could not be started: %2%n%nNothing was removed.
ar.UninstallRestartFailed=تعذر بدء الإزالة: %2%n%nلم يُحذف أي شيء.
en.TypeCustom=Choose the apps for this PC
ar.TypeCustom=اختر التطبيقات لهذا الجهاز
en.CompReception=Reception (members, photos, check-in)
ar.CompReception=الاستقبال (الأعضاء والصور وتسجيل الدخول)
en.CompCafeteria=Cafeteria (cashier and stock)
ar.CompCafeteria=الكافتيريا (الكاشير والمخزون)
en.CompAdmin=Admin app
ar.CompAdmin=تطبيق الإدارة
en.NoComponent=Choose at least one app: Reception, Cafeteria or Admin.
ar.NoComponent=اختر تطبيقًا واحدًا على الأقل: الاستقبال أو الكافتيريا أو الإدارة.
en.ServerTitle=Server address
ar.ServerTitle=عنوان الخادم
en.ServerDescription=Where is the TitanFit Server?
ar.ServerDescription=أين يوجد خادم TitanFit؟
en.ServerIntro=Enter the address shown at the end of the Server setup on the admin PC: http:// + the admin PC's name or IP address + :5080.
ar.ServerIntro=أدخل العنوان الظاهر في نهاية إعداد الخادم على جهاز الإدارة: http:// ثم اسم جهاز الإدارة أو عنوان IP الخاص به ثم :5080.
en.ServerLabel=Server address (for example http://SERVER-PC:5080):
ar.ServerLabel=عنوان الخادم (مثل http://SERVER-PC:5080):
en.InvalidServerUrl=The server address "%1" is not valid.%n%nUse the form http://SERVER-PC:5080: http or https, the PC name or IP address, an optional port, no path.
ar.InvalidServerUrl=عنوان الخادم "%1" غير صالح.%n%nاستخدم الشكل http://SERVER-PC:5080: http أو https، ثم اسم الجهاز أو عنوان IP، ثم منفذ اختياري، بدون مسار.
en.ServerUnreachable=The server %1 does not answer right now.%n%nInstall anyway? The apps connect as soon as the server runs and this PC can reach it.
ar.ServerUnreachable=الخادم %1 لا يستجيب الآن.%n%nهل تريد التثبيت على أي حال؟ تتصل التطبيقات عندما يعمل الخادم ويستطيع هذا الجهاز الوصول إليه.
en.ConfigFailed=The station settings %1 could not be written (error %2).
ar.ConfigFailed=تعذرت كتابة إعدادات المحطة %1 (الخطأ %2).
en.StatusVCRuntime=Installing the Microsoft Visual C++ runtime for the camera...
ar.StatusVCRuntime=جارٍ تثبيت مكتبة Microsoft Visual C++ اللازمة للكاميرا...
en.VCRuntimeFailed=The Microsoft Visual C++ runtime could not be installed (error %1). The apps are installed, but the camera of the Reception app may show "Camera not available" until it is installed.%n%nRun this setup again, or install vc_redist.x64.exe from Microsoft. Details: %2
ar.VCRuntimeFailed=تعذر تثبيت مكتبة Microsoft Visual C++ (الخطأ %1). تم تثبيت التطبيقات، لكن كاميرا تطبيق الاستقبال قد تُظهر "الكاميرا غير متاحة" حتى يتم تثبيتها.%n%nشغّل هذا الإعداد مرة أخرى، أو ثبّت vc_redist.x64.exe من Microsoft. التفاصيل: %2
en.LaunchReception=Open Reception
ar.LaunchReception=فتح الاستقبال
en.LaunchCafeteria=Open Cafeteria
ar.LaunchCafeteria=فتح الكافتيريا
en.LaunchAdmin=Open the Admin app
ar.LaunchAdmin=فتح تطبيق الإدارة

[Types]
Name: "custom"; Description: "{cm:TypeCustom}"; Flags: iscustom

[Components]
Name: "reception"; Description: "{cm:CompReception}"
Name: "cafeteria"; Description: "{cm:CompCafeteria}"
Name: "admin"; Description: "{cm:CompAdmin}"

[Dirs]
; station.json and local\ live here; never removed by the uninstaller ("Also delete all gym data" or /WIPEDATA deletes
; local\ and the station's log with station-wipe.ps1; station.json is always kept).
Name: "{commonappdata}\TitanFit"; Flags: uninsneveruninstall

[Files]
Source: "{#PayloadDir}\Gym.Reception.exe"; DestDir: "{app}\Reception"; Components: reception; Flags: ignoreversion
Source: "{#PayloadDir}\Gym.Cafeteria.exe"; DestDir: "{app}\Cafeteria"; Components: cafeteria; Flags: ignoreversion
Source: "{#PayloadDir}\Gym.Admin.exe"; DestDir: "{app}\Admin"; Components: admin; Flags: ignoreversion sharedfile uninsnosharedfileprompt
Source: "scripts\station-config.ps1"; DestDir: "{app}\Setup"; Flags: ignoreversion sharedfile uninsnosharedfileprompt
Source: "scripts\station-wipe.ps1"; DestDir: "{app}\Setup"; Flags: ignoreversion
Source: "scripts\close-apps.ps1"; DestDir: "{app}\Setup"; Flags: ignoreversion sharedfile uninsnosharedfileprompt
Source: "{#BrandDir}\titanfit.ico"; DestDir: "{app}\Setup"; Flags: ignoreversion sharedfile uninsnosharedfileprompt
; Microsoft Visual C++ v14 x64 runtime installer (signature checked in CI): only unpacked when it must run.
Source: "{#PayloadDir}\vc_redist.x64.exe"; DestDir: "{tmp}"; Flags: dontcopy

[Icons]
Name: "{group}\TitanFit Reception"; Filename: "{app}\Reception\Gym.Reception.exe"; IconFilename: "{app}\Setup\titanfit.ico"; Components: reception
Name: "{autodesktop}\TitanFit Reception"; Filename: "{app}\Reception\Gym.Reception.exe"; IconFilename: "{app}\Setup\titanfit.ico"; Components: reception
Name: "{group}\TitanFit Cafeteria"; Filename: "{app}\Cafeteria\Gym.Cafeteria.exe"; IconFilename: "{app}\Setup\titanfit.ico"; Components: cafeteria
Name: "{autodesktop}\TitanFit Cafeteria"; Filename: "{app}\Cafeteria\Gym.Cafeteria.exe"; IconFilename: "{app}\Setup\titanfit.ico"; Components: cafeteria
Name: "{group}\TitanFit Admin"; Filename: "{app}\Admin\Gym.Admin.exe"; IconFilename: "{app}\Setup\titanfit.ico"; Components: admin
Name: "{autodesktop}\TitanFit Admin"; Filename: "{app}\Admin\Gym.Admin.exe"; IconFilename: "{app}\Setup\titanfit.ico"; Components: admin

[Run]
Filename: "{app}\Reception\Gym.Reception.exe"; Description: "{cm:LaunchReception}"; Components: reception; Flags: postinstall nowait skipifsilent runasoriginaluser
Filename: "{app}\Cafeteria\Gym.Cafeteria.exe"; Description: "{cm:LaunchCafeteria}"; Components: cafeteria; Flags: postinstall nowait skipifsilent runasoriginaluser unchecked
Filename: "{app}\Admin\Gym.Admin.exe"; Description: "{cm:LaunchAdmin}"; Components: admin; Flags: postinstall nowait skipifsilent runasoriginaluser unchecked

[Code]
#include "common.iss"

const
  DefaultServerUrl = 'http://SERVER-PC:5080';
  VCRuntimeKey = 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';
  VCRedistVersion = '{#VCRedistVersion}';

var
  ServerPage: TInputQueryWizardPage;
  ConfigureRan: Boolean;
  ConfigOk: Boolean;
  VCRuntimeFailed: Boolean;
  VCRuntimeRestart: Boolean;

function StationConfigPath: String;
begin
  Result := ExpandConstant('{commonappdata}\TitanFit\station.json');
end;

{ Trimmed, without trailing slashes. }
function NormalizeServerUrl(const Value: String): String;
begin
  Result := Trim(Value);
  while Length(Result) > 0 do
  begin
    if Result[Length(Result)] <> '/' then
      break;
    Result := Copy(Result, 1, Length(Result) - 1);
  end;
end;

function IsHostChar(C: Char): Boolean;
begin
  Result := ((C >= 'a') and (C <= 'z')) or ((C >= 'A') and (C <= 'Z')) or ((C >= '0') and (C <= '9')) or
    (C = '-') or (C = '.');
end;

{ http(s)://host[:port] with a PC name, a DNS name or an IPv4 address; no path, query or user info. }
function IsValidServerUrl(const Value: String): Boolean;
var
  Url, Rest, Host, Port: String;
  P, I, PortNumber: Integer;
begin
  Result := False;
  Url := NormalizeServerUrl(Value);
  if Pos('http://', Lowercase(Url)) = 1 then
    Rest := Copy(Url, 8, Length(Url))
  else if Pos('https://', Lowercase(Url)) = 1 then
    Rest := Copy(Url, 9, Length(Url))
  else
    exit;

  P := Pos(':', Rest);
  if P > 0 then
  begin
    Host := Copy(Rest, 1, P - 1);
    Port := Copy(Rest, P + 1, Length(Rest));
    if (Length(Port) < 1) or (Length(Port) > 5) then
      exit;
    for I := 1 to Length(Port) do
      if (Port[I] < '0') or (Port[I] > '9') then
        exit;
    PortNumber := StrToIntDef(Port, 0);
    if (PortNumber < 1) or (PortNumber > 65535) then
      exit;
  end
  else
    Host := Rest;

  if Length(Host) = 0 then
    exit;
  if (Host[1] = '.') or (Host[1] = '-') then
    exit;
  if (Host[Length(Host)] = '.') or (Host[Length(Host)] = '-') then
    exit;
  for I := 1 to Length(Host) do
    if not IsHostChar(Host[I]) then
      exit;
  Result := True;
end;

{ The "serverUrl" of an existing station.json, or ''. }
function ExistingServerUrl: String;
var
  Raw: AnsiString;
  Text: String;
  P: Integer;
begin
  Result := '';
  if not LoadStringFromFile(StationConfigPath, Raw) then
    exit;
  Text := String(Raw);
  P := Pos('"serverurl"', Lowercase(Text));
  if P = 0 then
    exit;
  Text := Copy(Text, P + 11, Length(Text));
  P := Pos('"', Text);
  if P = 0 then
    exit;
  Text := Copy(Text, P + 1, Length(Text));
  P := Pos('"', Text);
  if P > 0 then
    Result := Copy(Text, 1, P - 1);
end;

function InitialServerUrl: String;
begin
  Result := NormalizeServerUrl(ExpandConstant('{param:SERVERURL|}'));
  if Result = '' then
    Result := ExistingServerUrl;
  if Result = '' then
    Result := DefaultServerUrl;
end;

function InitializeSetup: Boolean;
var
  Url: String;
begin
  Result := True;
  Url := NormalizeServerUrl(ExpandConstant('{param:SERVERURL|}'));
  if (Url <> '') and not IsValidServerUrl(Url) then
  begin
    Log('Invalid /SERVERURL: ' + Url);
    SuppressibleMsgBox(FmtMessage(CustomMessage('InvalidServerUrl'), [Url]), mbError, MB_OK, IDOK);
    Result := False;
  end;
end;

procedure InitializeWizard;
begin
  ServerPage := CreateInputQueryPage(wpSelectComponents, CustomMessage('ServerTitle'), CustomMessage('ServerDescription'),
    CustomMessage('ServerIntro'));
  ServerPage.Add(CustomMessage('ServerLabel'), False);
  ServerPage.Values[0] := InitialServerUrl;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Url, Response: String;
  Status: Integer;
begin
  Result := True;
  if WizardSilent then
    exit;   { silent installs are checked in InitializeSetup and PrepareToInstall }

  if CurPageID = wpSelectComponents then
  begin
    if WizardSelectedComponents(False) = '' then
    begin
      MsgBox(CustomMessage('NoComponent'), mbError, MB_OK);
      Result := False;
    end;
  end
  else if CurPageID = ServerPage.ID then
  begin
    Url := NormalizeServerUrl(ServerPage.Values[0]);
    if not IsValidServerUrl(Url) then
    begin
      MsgBox(FmtMessage(CustomMessage('InvalidServerUrl'), [Url]), mbError, MB_OK);
      Result := False;
      exit;
    end;
    ServerPage.Values[0] := Url;
    if HttpRequest('GET', Url + '/health', '', Status, Response) then
      if Status = 200 then
        exit;
    Result := MsgBox(FmtMessage(CustomMessage('ServerUnreachable'), [Url]), mbConfirmation, MB_YESNO) = IDYES;
  end;
end;

{ Upgrade: close the running apps this setup replaces (only ours, see close-apps.ps1). }
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Files: String;
begin
  Result := '';
  if WizardSelectedComponents(False) = '' then
  begin
    Result := CustomMessage('NoComponent');
    exit;
  end;
  Files := '';
  if WizardIsComponentSelected('admin') then
    Files := Files + ',Admin\Gym.Admin.exe';
  if WizardIsComponentSelected('reception') then
    Files := Files + ',Reception\Gym.Reception.exe';
  if WizardIsComponentSelected('cafeteria') then
    Files := Files + ',Cafeteria\Gym.Cafeteria.exe';
  ExtractTemporaryFile('close-apps.ps1');
  CloseOwnApps(Files);
end;

{ The Visual C++ v14 x64 runtime in one registry view: Installed = 1 and the version from Major, Minor, Bld and Rbld
  (or the Version text, "v14.44.35211.00"). }
function ReadVCRuntime(RootKey: Integer; var Version: Int64; var Text: String): Boolean;
var
  Installed, Major, Minor, Bld, Rbld: Cardinal;
  VersionText: String;
begin
  Result := False;
  if not RegQueryDWordValue(RootKey, VCRuntimeKey, 'Installed', Installed) then
    exit;
  if Installed <> 1 then
    exit;
  if RegQueryDWordValue(RootKey, VCRuntimeKey, 'Major', Major) and RegQueryDWordValue(RootKey, VCRuntimeKey, 'Minor', Minor) and
    RegQueryDWordValue(RootKey, VCRuntimeKey, 'Bld', Bld) then
  begin
    if not RegQueryDWordValue(RootKey, VCRuntimeKey, 'Rbld', Rbld) then
      Rbld := 0;
    Text := IntToStr(Major) + '.' + IntToStr(Minor) + '.' + IntToStr(Bld) + '.' + IntToStr(Rbld);
  end
  else if RegQueryStringValue(RootKey, VCRuntimeKey, 'Version', VersionText) then
  begin
    Text := Trim(VersionText);
    if (Length(Text) > 0) and ((Text[1] = 'v') or (Text[1] = 'V')) then
      Text := Copy(Text, 2, Length(Text));
  end
  else
    exit;
  Result := StrToVersion(Text, Version);
end;

{ The installed runtime: the redistributable registers it in the 32-bit registry view (WOW6432Node); the 64-bit view
  is read too, and the newer of the two counts. }
function InstalledVCRuntime(var Version: Int64; var Text: String): Boolean;
var
  Version32, Version64: Int64;
  Text32, Text64: String;
  Has32, Has64: Boolean;
begin
  Has32 := ReadVCRuntime(HKLM32, Version32, Text32);
  Has64 := ReadVCRuntime(HKLM64, Version64, Text64);
  Result := Has32 or Has64;
  if Has32 then
  begin
    Version := Version32;
    Text := Text32;
  end;
  if Has64 then
    if (not Has32) or (ComparePackedVersion(Version64, Version32) > 0) then
    begin
      Version := Version64;
      Text := Text64;
    end;
end;

{ For the Reception camera: OpenCV builds of OpenCvSharp have needed the Visual C++ v14 x64 runtime (2015-2022 and later;
  the current one links it statically, CI lists its imports), so the setup makes sure it is there. Runs the bundled
  vc_redist.x64.exe when the runtime is missing or older than it. Exit codes 0, 1638 (a newer one is installed) and
  3010 (Windows must restart) are success. The uninstaller never removes it (other programs share it). }
procedure InstallVCRuntime;
var
  Installed, Bundled: Int64;
  InstalledText, LogDir, LogFile: String;
  Code: Integer;
begin
  if not WizardIsComponentSelected('reception') then
  begin
    Log('VC++ runtime x64: not needed (the Reception app is not chosen), step skipped.');
    exit;
  end;
  if not StrToVersion(VCRedistVersion, Bundled) then
    Bundled := 0;
  if InstalledVCRuntime(Installed, InstalledText) then
  begin
    if ComparePackedVersion(Installed, Bundled) >= 0 then
    begin
      Log('VC++ runtime x64: installed ' + InstalledText + ', bundled ' + VCRedistVersion + ': up to date, step skipped.');
      exit;
    end;
  end
  else
    InstalledText := 'none';

  Log('VC++ runtime x64: installed ' + InstalledText + ', bundled ' + VCRedistVersion +
    ': running vc_redist.x64.exe /install /quiet /norestart');
  WizardForm.StatusLabel.Caption := CustomMessage('StatusVCRuntime');
  WizardForm.FilenameLabel.Caption := '';
  ExtractTemporaryFile('vc_redist.x64.exe');
  LogDir := ExpandConstant('{commonappdata}\TitanFit\logs');
  ForceDirectories(LogDir);
  LogFile := LogDir + '\vc_redist-x64.log';
  if not Exec(ExpandConstant('{tmp}\vc_redist.x64.exe'), '/install /quiet /norestart /log "' + LogFile + '"', '',
    SW_HIDE, ewWaitUntilTerminated, Code) then
  begin
    Log('VC++ runtime x64: vc_redist.x64.exe did not start: ' + SysErrorMessage(Code));
    VCRuntimeFailed := True;
  end
  else if Code = 0 then
    Log('VC++ runtime x64: vc_redist.x64.exe exit code 0: installed.')
  else if Code = 1638 then
    Log('VC++ runtime x64: vc_redist.x64.exe exit code 1638: a newer version is already installed.')
  else if Code = 3010 then
  begin
    Log('VC++ runtime x64: vc_redist.x64.exe exit code 3010: installed; Windows must restart before the camera works.');
    VCRuntimeRestart := True;
  end
  else
  begin
    Log('VC++ runtime x64: vc_redist.x64.exe exit code ' + IntToStr(Code) + ': FAILED (log ' + LogFile + ').');
    VCRuntimeFailed := True;
  end;
  if VCRuntimeFailed then
    SuppressibleMsgBox(FmtMessage(CustomMessage('VCRuntimeFailed'), [IntToStr(Code), LogFile]), mbError, MB_OK, IDOK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
  Params: String;
begin
  if CurStep <> ssPostInstall then
    exit;
  InstallVCRuntime;
  { The Reception and Cafeteria apps keep their encrypted database in %ProgramData%\TitanFit\local (locked folder). }
  Params := '-ServerUrl "' + NormalizeServerUrl(ServerPage.Values[0]) + '"';
  if WizardIsComponentSelected('reception') or WizardIsComponentSelected('cafeteria') then
    Params := Params + ' -LocalFolder';
  Code := RunPowerShellScript(ExpandConstant('{app}\Setup\station-config.ps1'), Params);
  ConfigureRan := True;
  ConfigOk := (Code = 0);
  if not ConfigOk then
    SuppressibleMsgBox(FmtMessage(CustomMessage('ConfigFailed'), [StationConfigPath, IntToStr(Code)]), mbError, MB_OK, IDOK);
end;

{ vc_redist.x64.exe answered 3010: the finished page asks to restart Windows (a silent /NORESTART install does not). }
function NeedRestart: Boolean;
begin
  Result := VCRuntimeRestart;
  if Result then
    Log('A restart of Windows is needed for the Visual C++ runtime.');
end;

function GetCustomSetupExitCode: Integer;
begin
  Result := 0;
  if ConfigureRan and not ConfigOk then
    Result := 21
  else if VCRuntimeFailed then
    Result := 22;
end;

{ Uninstall: the dialog with "Also delete all gym data" (unchecked), or the silent switches (common.iss). }
function InitializeUninstall: Boolean;
begin
  Result := StartUninstall;
end;

{ Uninstall: first our running apps whose files are removed are closed (close-apps.ps1; the Admin app only when no other
  setup on this PC keeps it). With the data: station-wipe.ps1 then deletes local\ and the station's log before the apps
  are removed. station.json and the Server setup's files are kept. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    if UninstallRemovesAdminApp('{F9725C28-3C15-4C8C-99BA-B5D5F7DE8F2C}') then
      CloseOwnApps('Reception\Gym.Reception.exe,Cafeteria\Gym.Cafeteria.exe,Admin\Gym.Admin.exe')
    else
      CloseOwnApps('Reception\Gym.Reception.exe,Cafeteria\Gym.Cafeteria.exe');
    if UninstallWipeData then
      UninstallWipeCode := RunPowerShellScript(ExpandConstant('{app}\Setup\station-wipe.ps1'), '');
  end
  else if CurUninstallStep = usDone then
    ShowUninstallResult;
end;
