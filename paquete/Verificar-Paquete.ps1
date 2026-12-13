#requires -Version 5.1
[CmdletBinding()]
param([string]$Payload = (Join-Path $PSScriptRoot 'build\payload'))
$ErrorActionPreference = 'Stop'
$shell = Join-Path $env:windir 'System32\WindowsPowerShell\v1.0\powershell.exe'
& $shell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Payload 'Instalar-Colas.ps1') -AppDir $Payload -ValidateOnly
if ($LASTEXITCODE -ne 0) { throw 'Falló la validación del paquete completo.' }
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $Payload 'MT80-Bluetooth.exe'))
$flags = [Reflection.BindingFlags]'NonPublic,Static'
if ($assembly.GetType('BlePrinter').GetField('RasterPacketLimit',$flags).GetRawConstantValue() -ne 20) { throw 'Regresión: el paquete no conserva escrituras BLE de 20 bytes.' }
if ($assembly.GetType('BlePrinter').GetField('RasterPacketDelayMs',$flags).GetRawConstantValue() -ne 25) { throw 'Regresión: cambió la pausa confirmada.' }
$gui = Join-Path $Payload 'MT80-Configurar.exe'
foreach ($case in @(@('20:22:33:06:A2:E1',0),@('20223306A2E1',0),@('XYZ',2),@('000000000000',2))) {
    $process = Start-Process -FilePath $gui -ArgumentList '--validar-direccion',$case[0] -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne $case[1]) { throw "Validación incorrecta de dirección: $($case[0])" }
}
foreach ($invalid in @('XYZ','000000000000')) {
    $process = Start-Process -FilePath $gui -ArgumentList '--conectar',$invalid -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 2) { throw 'El asistente aceptó una dirección Bluetooth inválida.' }
}
$test = Join-Path $PSScriptRoot ('build\verificacion-'+[Guid]::NewGuid().ToString('N'))
Copy-Item -LiteralPath $Payload -Destination $test -Recurse
$image = Join-Path $test 'fabricante\LuckJinglePrinterDriverMT80.gpd'
[IO.File]::AppendAllText($image, 'TEST: paquete incompleto')
$stdout = Join-Path $test 'verificacion.stdout.txt'
$stderr = Join-Path $test 'verificacion.stderr.txt'
$arguments = '-NoProfile -ExecutionPolicy Bypass -File "'+(Join-Path $test 'Instalar-Colas.ps1')+'" -AppDir "'+$test+'" -ValidateOnly'
$process = Start-Process -FilePath $shell -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
if ($process.ExitCode -ne 1 -or (Get-Content -LiteralPath $stderr -Raw) -notmatch 'modificado') { throw 'El paquete alterado no fue rechazado como se esperaba.' }
Write-Output 'Verificado: paquete íntegro, firmas, parámetros BLE, direcciones y rechazo de archivo modificado. No se instalaron colas ni se imprimió.'
