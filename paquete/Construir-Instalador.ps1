#requires -Version 5.1
[CmdletBinding()]
param([string]$IsccPath)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$IsccPath) {
    $possible = @((Join-Path $root '.tools\Inno\ISCC.exe'), (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'), (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'))
    $IsccPath = $possible | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$IsccPath -or !(Test-Path -LiteralPath $IsccPath)) { throw 'Indicá -IsccPath con la ruta al compilador ISCC.exe de Inno Setup 6.7 o posterior.' }
$payload = Join-Path $PSScriptRoot 'build\payload'
$output = Join-Path $PSScriptRoot 'salida'
# Never pack the repository recursively: it can contain real documents and logs.
New-Item -ItemType Directory -Path $payload,$output -Force | Out-Null
& (Join-Path $root 'Compilar.ps1') -OutputDirectory $payload
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar el puente.' }
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$(Join-Path $payload 'MT80-Configurar.exe')" (Join-Path $PSScriptRoot 'Configurar.cs')
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar el configurador.' }
foreach ($name in @('zlib1.dll','LICENSE.zlib')) { Copy-Item -LiteralPath (Join-Path $root $name) -Destination (Join-Path $payload $name) -Force }
foreach ($name in @('Instalar-Colas.ps1','Desinstalar-Colas.ps1','LEEME.txt')) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination (Join-Path $payload $name) -Force }
New-Item -ItemType Directory -Path (Join-Path $payload 'fabricante') -Force | Out-Null
$officialFiles = @('LuckJinglePrinterDriver.inf','LuckJinglePrinterDriver.cat','LuckJinglePrinterDriverMT80-manifest.ini','LuckJinglePrinterDriverMT80.gpd','LuckJinglePrinterDriverRenderFilter-PipelineConfig.xml','LuckJinglePrinterDriverRenderFilter.dll')
foreach ($name in $officialFiles) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot ('fabricante\'+$name)) -Destination (Join-Path $payload ('fabricante\'+$name)) -Force }
# PowerShell 5.1 needs a BOM to read Spanish text as UTF-8 consistently.
foreach ($name in @('Instalar-Colas.ps1','Desinstalar-Colas.ps1')) {
    $path = Join-Path $payload $name
    [IO.File]::WriteAllText($path, [IO.File]::ReadAllText($path), [Text.UTF8Encoding]::new($true))
}
$config = '<?xml version="1.0" encoding="utf-8"?><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup></configuration>'
foreach ($name in @('MT80-Bluetooth.exe.config','MT80-Configurar.exe.config')) { [IO.File]::WriteAllText((Join-Path $payload $name), $config, [Text.UTF8Encoding]::new($false)) }
$allowed = @('MT80-Bluetooth.exe','MT80-Configurar.exe','zlib1.dll','LICENSE.zlib','Instalar-Colas.ps1','Desinstalar-Colas.ps1','LEEME.txt','MT80-Bluetooth.exe.config','MT80-Configurar.exe.config') + @($officialFiles | ForEach-Object { 'fabricante\'+$_ })
$present = @(Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object Name -ne 'contenido.json' | ForEach-Object { $_.FullName.Substring($payload.Length+1) })
if (@(Compare-Object $allowed $present).Count -ne 0) { throw 'El directorio de empaquetado contiene archivos inesperados. Revisalo antes de construir.' }
$manifest = @{ version='1.0.3'; architecture='AMD64'; windowsMinimumBuild=18363; files=@($allowed | Sort-Object | ForEach-Object { $file=Get-Item -LiteralPath (Join-Path $payload $_); @{ name=$_; length=$file.Length; sha256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant() } }) }
[IO.File]::WriteAllText((Join-Path $payload 'contenido.json'), ($manifest | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
& "$env:windir\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File (Join-Path $payload 'Instalar-Colas.ps1') -AppDir $payload -ValidateOnly
if ($LASTEXITCODE -ne 0) { throw 'El paquete no pasó la validación previa.' }
& $IsccPath "/DPayloadDir=$payload" "/DOutputDir=$output" (Join-Path $PSScriptRoot 'MT80.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup no pudo generar el instalador.' }
$installer = Join-Path $output 'MT80-USB-Bluetooth-Setup-1.0.3-x64.exe'
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText(($installer+'.sha256'), $hash+'  '+[IO.Path]::GetFileName($installer)+[Environment]::NewLine, [Text.Encoding]::ASCII)
Write-Output ('Instalador: '+$installer)
Write-Output ('SHA-256: '+$hash)
