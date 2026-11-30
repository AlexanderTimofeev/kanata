$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$kit = Join-Path $root 'tools\keyboard-diagnostics'
function Read-Required([string]$path) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Expected file is missing: $path"
    }
    return [IO.File]::ReadAllText($path)
}
function Assert-Contains([string]$source, [string]$needle) {
    if (-not $source.Contains($needle)) { throw "Required token missing: $needle" }
}
function Assert-NotContains([string]$source, [string]$needle) {
    if ($source.IndexOf($needle, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
        throw "Forbidden token found: $needle"
    }
}

$observer = Read-Required (Join-Path $kit 'KeyboardObserver.cs')
foreach ($token in @('RegisterRawInputDevices', 'GetRawInputData', 'RIDEV_INPUTSINK',
                   'WM_INPUT', 'Marshal.PtrToStructure', '0x4B', '0x44',
                   'TimeSpan.FromSeconds(30)', 'TimeSpan.FromSeconds(10)',
                   'Mark incident', 'File.WriteAllLines', 'uint copied = GetRawInputData')) {
    Assert-Contains $observer $token
}
foreach ($token in @('RIDEV_NOLEGACY', 'SetWindowsHookEx', 'SendInput(',
                     'keybd_event(', 'WriteFile(', 'IOCTL_')) {
    Assert-NotContains $observer $token
}

foreach ($script in @(
    (Join-Path $kit 'build-observer.ps1'),
    (Join-Path $root 'scripts\build-kanata-diagnostics.ps1')
)) {
    $body = Read-Required $script
    foreach ($token in @('pnputil', 'UpperFilters', 'reset-capture',
                         'bcdedit', 'Start-Service', 'Set-ItemProperty')) {
        Assert-NotContains $body $token
    }
}

$collector = Read-Required (Join-Path $kit 'collect-evidence.ps1')
foreach ($token in @('Compress-Archive', 'IncludeLogs')) {
    Assert-Contains $collector $token
}
foreach ($token in @('Invoke-RestMethod', 'Invoke-WebRequest', 'reset-capture', 'pnputil /add-driver')) {
    Assert-NotContains $collector $token
}

$runbook = Read-Required (Join-Path $root 'docs\keyboard-duplication-diagnostics.md')
foreach ($token in @('Punto', 'Kanata', 'Raw Input', 'CaptureEnabled', 'privacy', 'keyboard-diagnostics')) {
    if ($runbook.IndexOf($token, [StringComparison]::OrdinalIgnoreCase) -lt 0) {
        throw "Runbook missing: $token"
    }
}
Write-Output 'Static safety contract: PASS'
