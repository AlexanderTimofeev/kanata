[CmdletBinding()]
param(
    [ValidateSet('Check', 'Release')]
    [string]$Mode = 'Check'
)
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitOperatingSystem) {
    throw 'Windows x64 is required.'
}
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$target = 'x86_64-pc-windows-msvc'
$feature = 'gui_kmdf_cmd'
if (-not (Get-Command cargo -ErrorAction SilentlyContinue)) {
    throw 'cargo was not found on PATH. Install the Rust MSVC toolchain on the build computer.'
}
Push-Location $root
try {
    if ($Mode -eq 'Check') {
        & cargo check --locked --features $feature --target $target
    }
    else {
        & cargo build --release --locked --features $feature --target $target
    }
    if ($LASTEXITCODE -ne 0) { throw "Cargo $Mode failed (exit $LASTEXITCODE)" }

    if ($Mode -eq 'Release') {
        $exe = Join-Path $root 'target\x86_64-pc-windows-msvc\release\kanata.exe'
        if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
            throw "Build finished but expected executable is missing: $exe"
        }
        Write-Output "Built: $exe"
        $hash = Get-FileHash -LiteralPath $exe -Algorithm SHA256
        Write-Output "SHA256: $($hash.Hash)"
    }
    else {
        Write-Output 'Static Rust compile check finished; no executable was launched.'
    }
}
finally {
    Pop-Location
}
Write-Output 'The build script never installs or updates the keyboard driver.'
