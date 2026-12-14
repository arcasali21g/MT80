#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$AppDir = $PSScriptRoot,
    [switch]$ValidateOnly,
    [string]$LogPath = (Join-Path $env:ProgramData 'MT80 Bluetooth\instalacion.log')
)
$ErrorActionPreference = 'Stop'
# A launcher started from PowerShell 7 may inherit its module search path.
# Prefer the modules shipped with the PowerShell process actually running us.
$env:PSModulePath = (Join-Path $PSHOME 'Modules') + [IO.Path]::PathSeparator + $env:PSModulePath
$queueName = 'MT80 Bluetooth'
$portName = 'MT80-BLE-Local'
$inf = Join-Path $AppDir 'fabricante\LuckJinglePrinterDriver.inf'
$createdQueue = $false
$createdPort = $false
function Write-InstallLog([string]$Text) {
    Write-Output $Text
    if (!$ValidateOnly) { Add-Content -LiteralPath $LogPath -Value ((Get-Date -Format s) + ' ' + $Text) -Encoding UTF8 }
}
try {
    if (![Environment]::Is64BitOperatingSystem -or $env:PROCESSOR_ARCHITECTURE -eq 'ARM64' -or $env:PROCESSOR_ARCHITEW6432 -eq 'ARM64') {
        throw 'Este paquete requiere Windows para procesadores Intel o AMD de 64 bits.'
    }
    $build = [int](Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuildNumber
    if ($build -lt 18363) { throw 'Se requiere Windows 10 versión 1909 o posterior, o Windows 11.' }
    $release = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -Name Release).Release
    if ($release -lt 528040) { throw 'Se requiere .NET Framework 4.8. Actualizá Windows antes de instalar.' }
    foreach ($file in @('MT80-Bluetooth.exe','MT80-Configurar.exe','zlib1.dll','fabricante\LuckJinglePrinterDriver.inf','fabricante\LuckJinglePrinterDriver.cat','fabricante\LuckJinglePrinterDriverMT80.gpd','fabricante\LuckJinglePrinterDriverMT80-manifest.ini','fabricante\LuckJinglePrinterDriverRenderFilter.dll','fabricante\LuckJinglePrinterDriverRenderFilter-PipelineConfig.xml')) {
        if (!(Test-Path -LiteralPath (Join-Path $AppDir $file))) { throw "Falta un archivo del paquete: $file" }
    }
    $manifestPath = Join-Path $AppDir 'contenido.json'
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($manifest.version -ne '1.0.3' -or $manifest.architecture -ne 'AMD64') { throw 'El manifiesto del paquete no es compatible.' }
    foreach ($entry in $manifest.files) {
        $root = [IO.Path]::GetFullPath($AppDir).TrimEnd('\') + '\'
        $file = [IO.Path]::GetFullPath((Join-Path $root $entry.name))
        if (!$file.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) { throw 'Ruta no válida en el manifiesto.' }
        if (!(Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $entry.sha256) { throw "Archivo incompleto o modificado: $($entry.name)" }
    }
    foreach ($file in @('fabricante\LuckJinglePrinterDriver.cat','fabricante\LuckJinglePrinterDriverRenderFilter.dll')) {
        $sig = Get-AuthenticodeSignature -LiteralPath (Join-Path $AppDir $file)
        if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'Xiamen Lujiang') { throw "No se pudo validar la firma del fabricante: $file" }
    }
    Import-Module PrintManagement -ErrorAction Stop
    if ($ValidateOnly) { Write-Output 'Paquete válido: archivos, firmas, arquitectura, Windows, .NET y módulo de impresión.'; exit 0 }
    if (!([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'El instalador necesita permisos de administrador para añadir el controlador de impresión.' }
    New-Item -ItemType Directory -Path (Split-Path -Parent $LogPath) -Force | Out-Null
    Write-InstallLog 'Preparando controlador MT80 para USB y Bluetooth.'
    if ((Get-Service Spooler).Status -ne 'Running') { Start-Service Spooler }
    $result = & "$env:windir\System32\pnputil.exe" /add-driver $inf /install 2>&1
    $driverExitCode = $LASTEXITCODE
    $result | ForEach-Object { Write-InstallLog ([string]$_) }
    # PnPUtil returns 259 when the INF is staged but no connected USB device needs updating.
    if ($driverExitCode -notin @(0,259,3010)) { throw "Windows no pudo preparar el controlador del fabricante (código $driverExitCode)." }
    $expectedHash = (Get-FileHash -LiteralPath $inf -Algorithm SHA256).Hash
    $storeInf = Get-ChildItem -Path "$env:windir\System32\DriverStore\FileRepository\luckjingleprinterdriver.inf_amd64_*\LuckJinglePrinterDriver.inf" -File |
        Where-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash -eq $expectedHash } | Select-Object -First 1
    if (!$storeInf) { throw 'El paquete MT80 no aparece en el almacén de controladores de Windows.' }
    if (!(Get-PrinterDriver -Name 'MT80' -ErrorAction SilentlyContinue)) {
        Add-PrinterDriver -Name 'MT80' -InfPath $storeInf.FullName
    }
    $printer = Get-Printer -Name $queueName -ErrorAction SilentlyContinue
    if ($printer -and ($printer.DriverName -ne 'MT80' -or $printer.PortName -ne $portName)) { throw "Ya existe '$queueName' con otra configuración." }
    if (!(Get-PrinterPort -Name $portName -ErrorAction SilentlyContinue)) {
        Add-PrinterPort -Name $portName -LprHostAddress '127.0.0.1' -LprQueueName 'MT80' -LprByteCounting
        $createdPort = $true
    }
    $port = Get-CimInstance Win32_TCPIPPrinterPort -Filter "Name='$portName'"
    if (!$port -or $port.HostAddress -ne '127.0.0.1' -or $port.PortNumber -ne 515 -or $port.Protocol -ne 2 -or $port.Queue -ne 'MT80' -or !$port.ByteCount -or $port.SNMPEnabled) { throw "El puerto '$portName' existe pero no es el puerto local esperado." }
    if (!$printer) {
        Add-Printer -Name $queueName -DriverName 'MT80' -PortName $portName -Datatype RAW -PrintProcessor winprint
        $createdQueue = $true
    }
    $usb = @(Get-Printer | Where-Object { $_.DriverName -eq 'MT80' -and $_.PortName -like 'USB*' })
    if ($usb.Count) { Write-InstallLog ('USB disponible en: ' + (($usb | Select-Object -ExpandProperty Name) -join ', ')) }
    else { Write-InstallLog 'Controlador USB listo. Windows creará la cola MT80 cuando se conecte y encienda la impresora por USB.' }
    Write-InstallLog 'Cola MT80 Bluetooth preparada. Falta seleccionar la impresora con Configurar MT80 Bluetooth.'
    exit 0
} catch {
    $failure = $_.Exception.Message
    if (!$ValidateOnly) {
        if ($createdQueue) { Remove-Printer -Name $queueName -ErrorAction SilentlyContinue }
        if ($createdPort) { Remove-PrinterPort -Name $portName -ErrorAction SilentlyContinue }
        try { Write-InstallLog ('ERROR: ' + $failure) } catch { }
    }
    Write-Error $failure -ErrorAction Continue
    exit 1
}
