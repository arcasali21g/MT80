#ifndef PayloadDir
  #error PayloadDir must be passed by Construir-Instalador.ps1
#endif
#ifndef OutputDir
  #error OutputDir must be passed by Construir-Instalador.ps1
#endif
#define AppVersion "1.0.2"
[Setup]
AppId={{C8B7AF12-583E-48EA-BF1A-FD10291E80BB}
AppName=MT80 USB + Bluetooth
AppVersion={#AppVersion}
AppPublisher=Proyecto MT80 Bluetooth
DefaultDirName={autopf}\MT80 Bluetooth
DefaultGroupName=MT80 Bluetooth
PrivilegesRequired=admin
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.18363
OutputDir={#OutputDir}
OutputBaseFilename=MT80-USB-Bluetooth-Setup-{#AppVersion}-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
DisableWelcomePage=no
CloseApplications=yes
RestartApplications=no
UninstallDisplayIcon={app}\MT80-Configurar.exe
InfoBeforeFile={#PayloadDir}\LEEME.txt
[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
[Tasks]
Name: "autostart"; Description: "Iniciar el puente Bluetooth al iniciar sesión en Windows"; Flags: checkedonce
[Files]
Source: "{#PayloadDir}\MT80-Bluetooth.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\*"; Excludes: "MT80-Bluetooth.exe"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Registry]
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "MT80Bluetooth"; ValueData: """{app}\MT80-Configurar.exe"" --auto"; Flags: uninsdeletevalue; Tasks: autostart
[Icons]
Name: "{group}\Configurar MT80 Bluetooth"; Filename: "{app}\MT80-Configurar.exe"
Name: "{group}\Instrucciones MT80"; Filename: "{app}\LEEME.txt"
Name: "{group}\Desinstalar MT80 Bluetooth"; Filename: "{uninstallexe}"
[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Desinstalar-Colas.ps1"" -AppDir ""{app}"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveMT80BluetoothQueue"
[Code]
var
  BluetoothPage: TWizardPage;
  Devices: TNewComboBox;
  Search: TNewButton;
  Hint: TNewStaticText;
  Later: TNewCheckBox;
  BridgeExtracted, Connected: Boolean;

procedure ScanLine(const S: String; const Error, FirstLine: Boolean);
var I: Integer; Address: String;
begin
  if Error or (Copy(S, 13, 1) <> ' ') then exit;
  Address := Uppercase(Copy(S, 1, 12));
  for I := 1 to Length(Address) do
    if Pos(Copy(Address, I, 1), '0123456789ABCDEF') = 0 then exit;
  if Devices.Items.IndexOf(S) < 0 then Devices.Items.Add(S);
end;

procedure SearchClick(Sender: TObject);
var ExitCode: Integer;
begin
  Search.Enabled := False;
  WizardForm.NextButton.Enabled := False;
  WizardForm.BackButton.Enabled := False;
  Devices.Items.Clear;
  Hint.Caption := 'Buscando impresoras cercanas durante unos 10 segundos…';
  Hint.Update;
  try
    if not BridgeExtracted then begin
      ExtractTemporaryFile('MT80-Bluetooth.exe');
      BridgeExtracted := True;
    end;
    if not ExecAndLogOutput(ExpandConstant('{tmp}\MT80-Bluetooth.exe'), 'scan', ExpandConstant('{tmp}'),
      SW_HIDE, ewWaitUntilTerminated, ExitCode, @ScanLine) or (ExitCode <> 0) then begin
      Devices.Items.Clear;
      Hint.Caption := 'Falló la búsqueda. Comprobá que Bluetooth esté activado y volvé a buscar.';
    end
    else if Devices.Items.Count = 0 then
      Hint.Caption := 'No apareció una MT80. Acercala, desconectala del celular y volvé a buscar.'
    else begin
      if Devices.Items.Count = 1 then Devices.ItemIndex := 0;
      Hint.Caption := 'Elegí tu impresora y presioná Siguiente.';
    end;
  finally
    WizardForm.NextButton.Enabled := True;
    WizardForm.BackButton.Enabled := True;
    Search.Enabled := not Later.Checked;
  end;
end;

procedure LaterClick(Sender: TObject);
begin
  Search.Enabled := not Later.Checked;
  Devices.Enabled := not Later.Checked;
  Hint.Enabled := not Later.Checked;
end;

procedure InitializeWizard();
begin
  BluetoothPage := CreateCustomPage(wpSelectTasks, 'Conexión Bluetooth',
    'Encendé la MT80, activá Bluetooth en la PC y desconectá la impresora del celular.');
  Search := TNewButton.Create(BluetoothPage);
  Search.Parent := BluetoothPage.Surface;
  Search.Caption := 'Buscar impresoras';
  Search.SetBounds(0, 0, ScaleX(144), ScaleY(26));
  Search.OnClick := @SearchClick;
  Devices := TNewComboBox.Create(BluetoothPage);
  Devices.Parent := BluetoothPage.Surface;
  Devices.Style := csDropDownList;
  Devices.SetBounds(0, ScaleY(40), BluetoothPage.SurfaceWidth, ScaleY(25));
  Hint := TNewStaticText.Create(BluetoothPage);
  Hint.Parent := BluetoothPage.Surface;
  Hint.AutoSize := False;
  Hint.WordWrap := True;
  Hint.SetBounds(0, ScaleY(76), BluetoothPage.SurfaceWidth, ScaleY(42));
  Hint.Caption := 'Presioná Buscar impresoras para elegir la MT80 de esta PC.';
  Later := TNewCheckBox.Create(BluetoothPage);
  Later.Parent := BluetoothPage.Surface;
  Later.SetBounds(0, ScaleY(135), BluetoothPage.SurfaceWidth, ScaleY(24));
  Later.Caption := 'Elegir la impresora Bluetooth más tarde';
  Later.OnClick := @LaterClick;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = BluetoothPage.ID) and not WizardSilent and
      not Later.Checked and (Devices.ItemIndex < 0) then begin
    MsgBox('Buscá y elegí una impresora o marcá la opción de configurarla más tarde.', mbInformation, MB_OK);
    Result := False;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
var Summary: String;
begin
  if CurPageID = wpFinished then begin
    Summary := 'USB: conectá y encendé la impresora. Windows creará la cola MT80.';
    if Connected then
      Summary := Summary + #13#10#13#10 + 'Bluetooth: conexión comprobada. Elegí MT80 Bluetooth al imprimir.'
    else
      Summary := Summary + #13#10#13#10 + 'Cola MT80 Bluetooth instalada. Para elegir o cambiar la impresora, abrí Configurar MT80 Bluetooth desde Inicio.';
    WizardForm.FinishedLabel.Caption := Summary;
    WizardForm.FinishedLabel.AdjustHeight;
  end;
end;

function InitializeSetup(): Boolean;
var Release: Cardinal; Arch: String;
begin
  Result := False;
  Arch := GetEnv('PROCESSOR_ARCHITEW6432');
  if Arch = '' then Arch := GetEnv('PROCESSOR_ARCHITECTURE');
  if Uppercase(Arch) <> 'AMD64' then begin
    MsgBox('Este paquete requiere Windows de 64 bits para Intel o AMD. No admite ARM64.', mbError, MB_OK); exit;
  end;
  if not RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) or (Release < 528040) then begin
    MsgBox('Se requiere .NET Framework 4.8. Actualizá Windows antes de instalar.', mbError, MB_OK); exit;
  end;
  Result := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var ExitCode: Integer; Args, Address: String;
begin
  if CurStep = ssPostInstall then begin
    WizardForm.StatusLabel.Caption := 'Preparando el controlador USB y la cola Bluetooth…';
    Args := '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\Instalar-Colas.ps1') + '" -AppDir "' + ExpandConstant('{app}') + '"';
    if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), Args, '', SW_HIDE, ewWaitUntilTerminated, ExitCode) then
      RaiseException('No se pudo iniciar la instalación de las colas.');
    if ExitCode <> 0 then
      RaiseException('No se pudieron preparar las colas. Consultá ' + ExpandConstant('{commonappdata}\MT80 Bluetooth\instalacion.log') + '.');
    if not WizardIsTaskSelected('autostart') then
      RegDeleteValue(HKLM64, 'Software\Microsoft\Windows\CurrentVersion\Run', 'MT80Bluetooth');
    if not WizardSilent and not Later.Checked and (Devices.ItemIndex >= 0) then begin
      Address := Copy(Devices.Items[Devices.ItemIndex], 1, 12);
      WizardForm.StatusLabel.Caption := 'Comprobando la conexión con la MT80 sin imprimir…';
      repeat
        Connected := ExecAsOriginalUser(ExpandConstant('{app}\MT80-Configurar.exe'), '--conectar ' + Address,
          ExpandConstant('{app}'), SW_HIDE, ewWaitUntilTerminated, ExitCode) and (ExitCode = 0);
        if Connected then break;
      until MsgBox('No se pudo conectar el puente. Revisá que la MT80 esté encendida y desconectada del celular. Podés reintentar o cancelar este paso y configurarla desde Inicio. Los detalles están en %LOCALAPPDATA%\MT80 Bluetooth\inicio.log.', mbError, MB_RETRYCANCEL) <> IDRETRY;
    end;
  end;
end;
