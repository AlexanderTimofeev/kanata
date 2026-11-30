[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'out')
)
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitOperatingSystem) {
    throw 'The observer is intended for Windows x64.'
}
$source = Join-Path $PSScriptRoot 'KeyboardObserver.cs'
if (-not (Test-Path -LiteralPath $source)) { throw "Missing source: $source" }
$candidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$compiler = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) {
    throw 'C# compiler csc.exe was not found. Use Visual Studio Build Tools or .NET Framework SDK.'
}
$resolved = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $resolved | Out-Null
$output = Join-Path $resolved 'keyboard-diagnostics.exe'
$args = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+',
    ('/out:' + $output),
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Core.dll',
    $source
)
& $compiler @args
if ($LASTEXITCODE -ne 0) { throw "Observer compilation failed (exit $LASTEXITCODE)" }
Write-Output "Observer built: $output"
Write-Output 'This script does not launch the program or install a driver.'
