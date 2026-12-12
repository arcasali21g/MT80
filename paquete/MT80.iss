#ifndef PayloadDir
  #error PayloadDir must be passed by Construir-Instalador.ps1
#endif
#ifndef OutputDir
  #error OutputDir must be passed by Construir-Instalador.ps1
#endif
#define AppVersion "0.2.0"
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
MinVersion=10.0.19041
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
Source: "{#PayloadDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Registry]
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "MT80Bluetooth"; ValueData: """{app}\MT80-Configurar.exe"" --auto"; Flags: uninsdeletevalue; Tasks: autostart
[Icons]
Name: "{group}\Configurar MT80 Bluetooth"; Filename: "{app}\MT80-Configurar.exe"
Name: "{group}\Instrucciones MT80"; Filename: "{app}\LEEME.txt"
Name: "{group}\Desinstalar MT80 Bluetooth"; Filename: "{uninstallexe}"
[Run]
Filename: "{app}\MT80-Configurar.exe"; Description: "Elegir y conectar la impresora Bluetooth"; Flags: postinstall nowait runasoriginaluser skipifsilent
[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Desinstalar-Colas.ps1"" -AppDir ""{app}"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveMT80BluetoothQueue"
[Code]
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
var ExitCode: Integer; Args: String;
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
  end;
end;
