#requires -Version 5.1
#requires -RunAsAdministrator
$ErrorActionPreference = 'Stop'

$queueName = 'MT80 Bluetooth'
$driverName = 'MT80'
$portName = 'MT80-BLE-Local'
Get-PrinterDriver -Name $driverName -ErrorAction Stop | Out-Null

$printer = Get-Printer -Name $queueName -ErrorAction SilentlyContinue
if ($printer -and ($printer.DriverName -ne $driverName -or $printer.PortName -ne $portName)) {
    throw "Ya existe una cola '$queueName' con otra configuracion."
}

$port = Get-PrinterPort -Name $portName -ErrorAction SilentlyContinue
if (!$port) {
    Add-PrinterPort -Name $portName -LprHostAddress '127.0.0.1' -LprQueueName 'MT80' -LprByteCounting
}
$portSettings = Get-CimInstance -ClassName Win32_TCPIPPrinterPort -Filter "Name='$portName'"
if (!$portSettings -or $portSettings.HostAddress -ne '127.0.0.1' -or
    $portSettings.PortNumber -ne 515 -or $portSettings.Protocol -ne 2 -or
    $portSettings.Queue -ne 'MT80' -or !$portSettings.ByteCount -or $portSettings.SNMPEnabled) {
    throw "El puerto '$portName' no tiene la configuracion local requerida."
}

if (!$printer) {
    Add-Printer -Name $queueName -DriverName $driverName -PortName $portName -Datatype 'RAW' -PrintProcessor 'winprint'
}
Get-Printer -Name $queueName | Select-Object Name, DriverName, PortName
