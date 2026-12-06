// Shared [Code] helpers for server.iss and station.iss (included inside their [Code] section).

function PowerShellPath: String;
begin
  Result := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
end;

{ Runs one of the setup's PowerShell scripts hidden and returns its exit code (-1 if it did not start).
  Its output (never a secret) is copied into the setup log. }
function RunPowerShellScript(const Script, Arguments: String): Integer;
var
  Params, OutputFile: String;
  Lines: TArrayOfString;
  I, ResultCode: Integer;
begin
  OutputFile := ExpandConstant('{tmp}\powershell-output.txt');
  Params := '/S /C ""' + PowerShellPath + '" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' +
    Script + '" ' + Arguments + ' > "' + OutputFile + '" 2>&1"';
  Log('Running ' + Script + ' ' + Arguments);
  if Exec(ExpandConstant('{cmd}'), Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Result := ResultCode
  else
  begin
    Log('PowerShell did not start: ' + SysErrorMessage(ResultCode));
    Result := -1;
  end;
  if LoadStringsFromFile(OutputFile, Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do
      Log('  | ' + Lines[I]);
  DeleteFile(OutputFile);
  Log(Format('PowerShell exit code: %d', [Result]));
end;

{ Before the files are replaced (PrepareToInstall) or removed (the uninstall): closes our own apps that run from these
  files and waits until other programs that only read them (e.g. an antivirus scan) let go (close-apps.ps1: Setup
  extracts it to the temporary folder first, the uninstaller runs the installed copy in Setup\). Files: comma-separated,
  relative to the install folder. Restart Manager is never used (CloseApplications=no): it would close those other
  programs too. A file still in use after 60 s is reported by Setup when it replaces it. }
procedure CloseOwnApps(const Files: String);
var
  Script: String;
begin
  if IsUninstaller then
    Script := ExpandConstant('{app}\Setup\close-apps.ps1')
  else
    Script := ExpandConstant('{tmp}\close-apps.ps1');
  if RunPowerShellScript(Script, '-AppDir "' + ExpandConstant('{app}') + '" -Files "' + Files + '"') <> 0 then
    Log('Some program files are still in use by another program.');
end;

{ Uninstall: True unless the other TitanFit setup on this PC also installed the Admin app (Gym.Admin.exe is a shared file
  of both setups: it stays, and so may its kiosk and reminder). OtherAppId: that setup's AppId. }
function UninstallRemovesAdminApp(const OtherAppId: String): Boolean;
var
  Components: String;
begin
  if not RegQueryStringValue(HKLM64, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\' + OtherAppId + '_is1',
    'Inno Setup: Selected Components', Components) then
    Components := '';
  Result := Pos(',admin,', ',' + Lowercase(Components) + ',') = 0;
  Log(Format('The other TitanFit setup''s components on this PC: "%s"; the Admin app is closed: %d', [Components, Ord(Result)]));
end;

{ A JSON string literal. Everything outside printable ASCII is sent as \uXXXX, so the body is plain ASCII. }
function JsonString(const Value: String): String;
var
  I, Code: Integer;
  C: Char;
begin
  Result := '"';
  for I := 1 to Length(Value) do
  begin
    C := Value[I];
    Code := Ord(C);
    if C = '"' then
      Result := Result + '\"'
    else if C = '\' then
      Result := Result + '\\'
    else if (Code < 32) or (Code > 126) then
      Result := Result + '\u' + Format('%.4x', [Code])
    else
      Result := Result + C;
  end;
  Result := Result + '"';
end;

{ The text of a simple "name":"value" field in a JSON response (no unescaping), or ''. }
function JsonTextField(const Json, Name: String): String;
var
  P: Integer;
  Rest: String;
begin
  Result := '';
  P := Pos('"' + Name + '":"', Json);
  if P = 0 then
    exit;
  Rest := Copy(Json, P + Length(Name) + 4, Length(Json));
  P := Pos('"', Rest);
  if P > 0 then
    Result := Copy(Rest, 1, P - 1);
end;

{ Synchronous HTTP request with short timeouts. False when the server could not be reached at all. }
function HttpRequest(const Method, Url, Body: String; var Status: Integer; var Response: String): Boolean;
var
  Request: Variant;
begin
  Result := False;
  Status := 0;
  Response := '';
  try
    Request := CreateOleObject('WinHttp.WinHttpRequest.5.1');
    Request.SetTimeouts(5000, 5000, 15000, 30000);
    Request.Open(Method, Url, False);
    if Body <> '' then
      Request.SetRequestHeader('Content-Type', 'application/json; charset=utf-8');
    Request.Send(Body);
    Status := Request.Status;
    Response := Request.ResponseText;
    Result := True;
    Log(Format('%s %s: HTTP %d', [Method, Url, Status]));
  except
    Log(Method + ' ' + Url + ' failed: ' + GetExceptionMessage);
  end;
end;

{ ---------------------------------------------------------------------------------------------------------------
  Uninstall: "Also delete all gym data" (owner 2026-12-02). Unchecked by default: keeping the data stays the default.

  Interactive: one dialog replaces Inno Setup's own question: what is removed, the unchecked option, Uninstall /
  Cancel. With the option ticked, Uninstall asks once (the warning; No goes back to the dialog). Inno Setup has no
  uninstall pages and always asks its own question after InitializeUninstall, so the choice then starts the
  uninstaller again silently (/SILENT: only the progress window; /WIPEDATA when ticked; /SHOWRESULT for the last
  message) and this run ends without removing anything.
  Silent (/SILENT, /VERYSILENT): no dialog; /WIPEDATA deletes the data, without it the data is kept.

  Each setup defines these custom messages (%1 = the data folder, %ProgramData%\TitanFit): UninstallTitle,
  UninstallIntro, WipeOption, WipeNote, WipeWarning, UninstallButton, UninstallCancel, UninstallKept, UninstallWiped,
  UninstallWipeFailed (%2 = the error code), UninstallRestartFailed (%2 = the reason). }

var
  UninstallWipeData: Boolean;     { delete this setup's data after removing the program }
  UninstallShowResult: Boolean;   { started again by the dialog: show the result at the end }
  UninstallWipeCode: Integer;     { exit code of the wipe script (0 = everything deleted) }
  UninstallDialogForm: TSetupForm;
  UninstallDialogOption: TNewCheckBox;
  UninstallDialogChoice: Integer; { 0 = cancel, 1 = uninstall and keep the data, 2 = uninstall and delete it }

function DataFolder: String;
begin
  Result := ExpandConstant('{commonappdata}\TitanFit');
end;

function UninstallText(const Name: String): String;
begin
  Result := FmtMessage(CustomMessage(Name), [DataFolder]);
end;

{ True when the command line has this switch (e.g. /WIPEDATA), in any case. }
function HasCommandLineSwitch(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Name) = 0 then
    begin
      Result := True;
      exit;
    end;
end;

{ The value of a /NAME=value parameter (Prefix = '/NAME='), or ''. }
function CommandLineValue(const Prefix: String): String;
var
  I: Integer;
begin
  Result := '';
  for I := 1 to ParamCount do
    if CompareText(Copy(ParamStr(I), 1, Length(Prefix)), Prefix) = 0 then
      Result := Copy(ParamStr(I), Length(Prefix) + 1, Length(ParamStr(I)));
end;

procedure UninstallDialogUninstallClick(Sender: TObject);
begin
  if UninstallDialogOption.Checked then
  begin
    { The one confirmation, only when the option is ticked. No (the default button) goes back to the dialog. }
    if MsgBox(UninstallText('WipeWarning'), mbError, MB_YESNO or MB_DEFBUTTON2) <> IDYES then
      exit;
    UninstallDialogChoice := 2;
  end
  else
    UninstallDialogChoice := 1;
  UninstallDialogForm.Close;
end;

{ The uninstall dialog. Returns 0 = cancelled, 1 = uninstall and keep the data, 2 = uninstall and delete it. }
function ShowUninstallDialog: Integer;
var
  IntroText, NoteText: TNewStaticText;
  UninstallButton, CancelButton: TNewButton;
  Margin, TextWidth, Indent, Top, ButtonWidth: Integer;
begin
  UninstallDialogChoice := 0;
  UninstallDialogForm := CreateCustomForm(ScaleX(500), ScaleY(300), True, True);
  try
    UninstallDialogForm.Caption := CustomMessage('UninstallTitle');
    Margin := ScaleX(16);
    TextWidth := UninstallDialogForm.ClientWidth - 2 * Margin;

    IntroText := TNewStaticText.Create(UninstallDialogForm);
    IntroText.Parent := UninstallDialogForm;
    IntroText.AutoSize := False;
    IntroText.WordWrap := True;
    IntroText.SetBounds(Margin, ScaleY(16), TextWidth, ScaleY(16));
    IntroText.Caption := UninstallText('UninstallIntro');
    IntroText.AdjustHeight;

    Top := IntroText.Top + IntroText.Height + ScaleY(18);
    UninstallDialogOption := TNewCheckBox.Create(UninstallDialogForm);
    UninstallDialogOption.Parent := UninstallDialogForm;
    UninstallDialogOption.SetBounds(Margin, Top, TextWidth, ScaleY(17));
    UninstallDialogOption.Caption := CustomMessage('WipeOption');
    UninstallDialogOption.Checked := False;

    Indent := ScaleX(18);
    NoteText := TNewStaticText.Create(UninstallDialogForm);
    NoteText.Parent := UninstallDialogForm;
    NoteText.AutoSize := False;
    NoteText.WordWrap := True;
    NoteText.SetBounds(Margin + Indent, Top + UninstallDialogOption.Height + ScaleY(4), TextWidth - Indent, ScaleY(16));
    NoteText.Caption := UninstallText('WipeNote');
    NoteText.AdjustHeight;

    Top := NoteText.Top + NoteText.Height + ScaleY(22);
    UninstallButton := TNewButton.Create(UninstallDialogForm);
    UninstallButton.Parent := UninstallDialogForm;
    UninstallButton.Caption := CustomMessage('UninstallButton');
    UninstallButton.Default := True;
    UninstallButton.OnClick := @UninstallDialogUninstallClick;
    CancelButton := TNewButton.Create(UninstallDialogForm);
    CancelButton.Parent := UninstallDialogForm;
    CancelButton.Caption := CustomMessage('UninstallCancel');
    CancelButton.ModalResult := mrCancel;
    CancelButton.Cancel := True;
    ButtonWidth := UninstallDialogForm.CalculateButtonWidth([UninstallButton.Caption, CancelButton.Caption]);
    CancelButton.SetBounds(UninstallDialogForm.ClientWidth - Margin - ButtonWidth, Top, ButtonWidth, ScaleY(23));
    UninstallButton.SetBounds(CancelButton.Left - ScaleX(6) - ButtonWidth, Top, ButtonWidth, ScaleY(23));
    UninstallDialogForm.ClientHeight := Top + ScaleY(23) + ScaleY(16);

    UninstallDialogForm.ActiveControl := UninstallButton;
    UninstallDialogForm.ShowModal;
    Result := UninstallDialogChoice;
  finally
    UninstallDialogForm.Free;
  end;
end;

{ Called by InitializeUninstall. True = go on with this run (silent); False = this run ends: cancelled in the dialog,
  or the uninstaller was started again with the choice. }
function StartUninstall: Boolean;
var
  Choice, ResultCode: Integer;
  Params, LogFile: String;
begin
  UninstallWipeData := HasCommandLineSwitch('/WIPEDATA');
  UninstallShowResult := HasCommandLineSwitch('/SHOWRESULT');
  UninstallWipeCode := 0;
  if UninstallSilent then
  begin
    if UninstallWipeData then
      Log('/WIPEDATA: the data of this setup is deleted too.')
    else
      Log('The data is kept (no /WIPEDATA).');
    Result := True;
    exit;
  end;

  Result := False;
  Choice := ShowUninstallDialog;
  if Choice = 0 then
  begin
    Log('Uninstall cancelled in the dialog: nothing was removed.');
    exit;
  end;
  Params := '/SILENT /SHOWRESULT';
  if Choice = 2 then
    Params := Params + ' /WIPEDATA';
  if HasCommandLineSwitch('/NORESTART') then
    Params := Params + ' /NORESTART';
  LogFile := CommandLineValue('/LOG=');
  if LogFile <> '' then
    Params := Params + ' /LOG="' + ChangeFileExt(LogFile, '.run.log') + '"';
  Log('Chosen in the dialog: ' + IntToStr(Choice) + ' (1 = keep the data, 2 = delete it). Starting the uninstaller again: ' +
    ExpandConstant('{uninstallexe}') + ' ' + Params);
  if not Exec(ExpandConstant('{uninstallexe}'), Params, '', SW_SHOW, ewNoWait, ResultCode) then
    MsgBox(FmtMessage(CustomMessage('UninstallRestartFailed'), [DataFolder, SysErrorMessage(ResultCode)]), mbCriticalError, MB_OK);
end;

{ The last message of an uninstall started from the dialog (a silent run shows nothing). }
procedure ShowUninstallResult;
begin
  if not UninstallShowResult then
    exit;
  if not UninstallWipeData then
    MsgBox(UninstallText('UninstallKept'), mbInformation, MB_OK)
  else if UninstallWipeCode = 0 then
    MsgBox(UninstallText('UninstallWiped'), mbInformation, MB_OK)
  else
    MsgBox(FmtMessage(CustomMessage('UninstallWipeFailed'), [DataFolder, IntToStr(UninstallWipeCode)]), mbError, MB_OK);
end;
