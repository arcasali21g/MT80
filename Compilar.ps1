#requires -Version 5.1
param([string]$OutputDirectory = $PSScriptRoot)
$ErrorActionPreference = 'Stop'

$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$gac = Join-Path $env:windir 'Microsoft.NET\assembly\GAC_MSIL'
$sdkMetadata = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata'
$metadata = Get-ChildItem -LiteralPath $sdkMetadata -Directory |
    Where-Object { $_.Name -as [version] } |
    Sort-Object { [version]$_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'Windows.winmd' } |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1

if (!$metadata) { throw 'No se encontro Windows.winmd. Instala el Windows SDK para compilar.' }
if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'zlib1.dll'))) {
    throw 'Falta zlib1.dll en la carpeta del puente MT80.'
}

$references = @(
    $metadata
    (Join-Path $framework 'System.Runtime.WindowsRuntime.dll')
    (Join-Path $gac 'System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll')
    (Join-Path $gac 'System.Runtime.InteropServices.WindowsRuntime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.InteropServices.WindowsRuntime.dll')
) | ForEach-Object { "/reference:$_" }
$sources = (Join-Path $PSScriptRoot 'BlePrinter.cs'), (Join-Path $PSScriptRoot 'RasterEncoder.cs'), (Join-Path $PSScriptRoot 'ZlibNative.cs'), (Join-Path $PSScriptRoot 'Bridge.cs')
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$output = Join-Path $OutputDirectory 'MT80-Bluetooth.exe'

& (Join-Path $framework 'csc.exe') /nologo /target:exe /platform:x64 /optimize+ "/out:$output" $references $sources
if ($LASTEXITCODE -ne 0) { throw "El compilador devolvio $LASTEXITCODE." }
