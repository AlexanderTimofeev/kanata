[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) 'kanata-evidence'),
    [switch]$IncludeLogs,
    [string]$KbdTestPath = '',
    [string]$AdditionalLogDirectory = ''
)
$ErrorActionPreference = 'Stop'
# All reads below are observational. No driver control IOCTL, registry write,
# keyboard capture, service restart or network request is performed.
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$unique = [guid]::NewGuid().ToString('N').Substring(0, 8)
$base = [IO.Path]::GetFullPath($OutputDirectory)
$folder = Join-Path $base ("evidence-$stamp-$unique")
New-Item -ItemType Directory -Force -Path $folder | Out-Null
$state = New-Object System.Collections.Generic.List[string]
$state.Add('Kanata keyboard evidence ' + (Get-Date).ToString('o'))
$state.Add('No typing contents are captured by this script.')
$state.Add('')

try {
    $projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
    $git = Get-Command git -ErrorAction SilentlyContinue
    if ($git) {
        $revision = & git -C $projectRoot rev-parse HEAD 2>&1 | Out-String
        $state.Add('Repository HEAD: ' + $revision.Trim())
        $branch = & git -C $projectRoot branch --show-current 2>&1 | Out-String
        $state.Add('Repository branch: ' + $branch.Trim())
    }
}
catch {
    $state.Add('Git metadata unavailable: ' + $_.Exception.Message)
}
$state.Add('')
try {
    $service = Get-Service -Name 'kanata-kbdflt' -ErrorAction SilentlyContinue
    $state.Add('Driver service: ' + $(if ($service) { $service.Status } else { 'not installed/not visible' }))
    $filters = (Get-ItemProperty -LiteralPath 'Registry::HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Class\{4D36E96B-E325-11CE-BFC1-08002BE10318}' -Name UpperFilters -ErrorAction SilentlyContinue).UpperFilters
    $state.Add('Keyboard UpperFilters: ' + ($filters -join ', '))
}
catch { $state.Add('Driver status unavailable: ' + $_.Exception.Message) }

$state.Add('')
$state.Add('Potential remapper processes (name / PID, without command line):')
try {
    $regex = 'kanata|punto|autohotkey|espanso|powertoys|keymanager|keyboardmanager'
    $processes = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match $regex })
    if ($processes.Count -eq 0) { $state.Add('None matched') }
    foreach ($process in $processes) {
        $state.Add(('{0} PID={1}' -f $process.ProcessName, $process.Id))
    }
}
catch { $state.Add('Process list unavailable: ' + $_.Exception.Message) }

$state.Add('')
$state.Add('PnP keyboard device status:')
try {
    $devices = @(Get-PnpDevice -Class Keyboard -ErrorAction SilentlyContinue)
    if ($devices.Count -eq 0) { $state.Add('Not available') }
    foreach ($device in $devices) {
        $state.Add(('{0}: {1}' -f $device.Status, $device.FriendlyName))
    }
}
catch { $state.Add('PnP query unavailable: ' + $_.Exception.Message) }

if ($KbdTestPath) {
    $state.Add('')
    if (-not (Test-Path -LiteralPath $KbdTestPath -PathType Leaf)) {
        $state.Add('kbdtest missing: ' + $KbdTestPath)
    }
    else {
        $state.Add('kbdtest stats (default interface only):')
        try {
            $stats = & $KbdTestPath stats 2>&1 | Out-String
            $state.Add($stats)
        }
        catch { $state.Add('kbdtest stats failed: ' + $_.Exception.Message) }
    }
}

$statePath = Join-Path $folder 'state.txt'
[IO.File]::WriteAllLines($statePath, $state, [Text.UTF8Encoding]::new($false))
$manifest = New-Object System.Collections.Generic.List[string]
$manifest.Add('Evidence gathered: ' + (Get-Date).ToString('o'))
$manifest.Add('Keyboard data and device paths may be sensitive. Review locally before sharing.')
$manifest.Add('IncludeLogs: ' + [bool]$IncludeLogs)
$manifest.Add('')

if ($IncludeLogs) {
    $defaultRoot = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Kanata\diagnostics'
    $roots = @($defaultRoot)
    if ($AdditionalLogDirectory) { $roots += [IO.Path]::GetFullPath($AdditionalLogDirectory) }
    $copied = 0
    foreach ($root in ($roots | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $root -PathType Container)) { continue }
        $patterns = @('input-diag-*.log', 'observer-*.tsv')
        $locations = @($root, (Join-Path $root 'observer'))
        foreach ($location in $locations) {
            if (-not (Test-Path -LiteralPath $location -PathType Container)) { continue }
            foreach ($pattern in $patterns) {
                $logs = @(Get-ChildItem -LiteralPath $location -Filter $pattern -File -ErrorAction SilentlyContinue |
                    Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 5)
                foreach ($log in $logs) {
                    # Unique name avoids collisions for differently located log files.
                    $name = ('log-{0:D3}-{1}' -f $copied, $log.Name)
                    Copy-Item -LiteralPath $log.FullName -Destination (Join-Path $folder $name) -ErrorAction Stop
                    $manifest.Add(('Copied: {0} ({1} bytes)' -f $log.FullName, $log.Length))
                    $copied++
                }
            }
        }
    }
    $manifest.Add('Total log files copied: ' + $copied)
}
[IO.File]::WriteAllLines((Join-Path $folder 'manifest.txt'), $manifest, [Text.UTF8Encoding]::new($false))
$zip = "$folder.zip"
Compress-Archive -Path (Join-Path $folder '*') -DestinationPath $zip -CompressionLevel Optimal
Write-Output "Evidence ZIP: $zip"
Write-Output "Uncompressed copy: $folder"
Write-Output 'Review logs for private data before sharing. Nothing was uploaded.'
