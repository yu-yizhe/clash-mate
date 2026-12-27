param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\dist'),
    [switch]$Package
)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.8 or later is required.' }

$output = New-Item -Type Directory -Path $OutputDirectory -Force
$exe = Join-Path $output.FullName 'ClashMate.exe'
$references = @(
    'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.CSharp.dll',
    'System.Runtime.Serialization.dll', 'System.Xml.dll', 'WPF\UIAutomationClient.dll',
    'WPF\UIAutomationTypes.dll', 'WPF\WindowsBase.dll'
) | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | ForEach-Object FullName
$icon = Join-Path $PSScriptRoot 'Guard.ico'
$logo = Join-Path $PSScriptRoot 'Guard.png'
& $compiler /nologo /noconfig /codepage:65001 /target:winexe /platform:x64 /optimize+ /warnaserror+ "/out:$exe" "/win32icon:$icon" "/resource:$logo,ClashMate.Brand" $references $sources
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }
Write-Output $exe

if ($Package) {
    $version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString(3)
    $zip = Join-Path $output.FullName "ClashMate-Windows-x64-v$version.zip"
    $project = Split-Path -Parent $PSScriptRoot
    $files = @($exe, (Join-Path $project 'README.md'), (Join-Path $project 'LICENSE'), (Join-Path $project 'NOTICE'))
    Compress-Archive -LiteralPath $files -DestinationPath $zip -Force
    Write-Output $zip
}
