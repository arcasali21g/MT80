#requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$AppDir)
$ErrorActionPreference = 'Stop'
$env:PSModulePath = (Join-Path $PSHOME 'Modules') + [IO.Path]::PathSeparator + $env:PSModulePath
$exe = Join-Path ([IO.Path]::GetFullPath($AppDir)) 'MT80-Bluetooth.exe'
Get-CimInstance Win32_Process -Filter "Name='MT80-Bluetooth.exe' OR Name='MT80-Configurar.exe'" | ForEach-Object {
    if ($_.ExecutablePath -and (Split-Path -Parent $_.ExecutablePath) -eq (Split-Path -Parent $exe)) { Stop-Process -Id $_.ProcessId -ErrorAction SilentlyContinue }
}
$queue = Get-Printer -Name 'MT80 Bluetooth' -ErrorAction SilentlyContinue
if ($queue -and $queue.DriverName -eq 'MT80' -and $queue.PortName -eq 'MT80-BLE-Local') { Remove-Printer -Name $queue.Name }
if (!(Get-Printer | Where-Object PortName -eq 'MT80-BLE-Local')) { Remove-PrinterPort -Name 'MT80-BLE-Local' -ErrorAction SilentlyContinue }
# The official driver and USB queue remain usable. Local job files and logs
# belong to the user and are intentionally retained when the bridge is removed.
