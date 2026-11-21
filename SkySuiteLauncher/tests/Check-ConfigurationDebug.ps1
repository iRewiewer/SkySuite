[CmdletBinding()]
param(
    [string]$SchoolRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..')),
    [ValidateSet('Cloudreach','Rainkeeper','Skyward')][string[]]$Games = @('Cloudreach','Rainkeeper','Skyward'),
    [string]$CloudreachExecutable,
    [string]$RainkeeperExecutable,
    [string]$SkywardExecutable,
    [string]$LogRoot,
    [ValidateRange(15,180)][int]$TimeoutSeconds = 45
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$SchoolRoot = [IO.Path]::GetFullPath($SchoolRoot)
if ([string]::IsNullOrWhiteSpace($LogRoot)) { $LogRoot = Join-Path $SchoolRoot 'tmp\build-logs' }
$runFolder = Join-Path ([IO.Path]::GetFullPath($LogRoot)) ('configuration-debug-' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($runFolder)
$utf8 = [Text.UTF8Encoding]::new($false)
$results = [Collections.Generic.List[object]]::new()
$executables = @{ Cloudreach = $CloudreachExecutable; Rainkeeper = $RainkeeperExecutable; Skyward = $SkywardExecutable }

foreach ($name in $Games) {
    $folder = Join-Path $runFolder $name
    [void][IO.Directory]::CreateDirectory($folder)
    $executable = $executables[$name]
    if ([string]::IsNullOrWhiteSpace($executable)) { $executable = Join-Path $SchoolRoot "$name\Builds\Windows\$name.exe" }
    $executable = [IO.Path]::GetFullPath($executable)
    $process = $null
    $entry = [ordered]@{ game = $name; passed = $false; executable = $executable; checkResult = $null; captures = @(); error = $null }
    $previousScratch = [Environment]::GetEnvironmentVariable('SKYSUITE_SCRATCH', 'Process')
    try {
        if (-not [IO.File]::Exists($executable)) { throw "Built executable is missing: $executable" }
        $configuration = @{
            durationSeconds = 73; dwellSeconds = 1.7; difficulty = 2; inputMode = 0; leftController = $true
            posture = $(if ($name -eq 'Cloudreach') { 'LyingDown' } else { 'Standing' })
            audioChoice = 4; audioVolume = 0.13; showConfigurationDebug = $true
        }
        if ($name -eq 'Skyward') { $configuration.ascentEnabled = $false }
        $configurationPath = Join-Path $folder 'launch-config.json'
        [IO.File]::WriteAllText($configurationPath, ($configuration | ConvertTo-Json), $utf8)
        $logPath = Join-Path $folder 'player.log'
        [Environment]::SetEnvironmentVariable('SKYSUITE_SCRATCH', $folder, 'Process')
        $arguments = @('--desktop','--configuration-debug-check','--skysuite-config',('"' + $configurationPath + '"'),'-batchmode','-force-d3d11','-logFile',('"' + $logPath + '"'))
        $process = Start-Process -FilePath $executable -ArgumentList $arguments -WorkingDirectory ([IO.Path]::GetDirectoryName($executable)) -WindowStyle Hidden -PassThru
        [Environment]::SetEnvironmentVariable('SKYSUITE_SCRATCH', $previousScratch, 'Process')
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) { throw "Configuration debug check timed out. See $logPath" }
        if ($process.ExitCode -ne 0) { throw "Configuration debug check exited $($process.ExitCode). See $logPath" }
        $resultPath = Join-Path $folder ($name + '-configuration-debug\result.json')
        if (-not [IO.File]::Exists($resultPath)) { throw "Focused check did not write $resultPath" }
        $check = [IO.File]::ReadAllText($resultPath) | ConvertFrom-Json
        if (-not $check.Passed) { throw "Configuration debug check failed: $($check.Failures -join '; ')" }
        if ($check.Game -cne $name -or $check.Checks -notlike 'Configuration debug:*') { throw 'Result was not produced by the focused configuration debug check.' }
        foreach ($capture in @('debug-ready.png','debug-paused.png','debug-results.png')) {
            $capturePath = Join-Path ([IO.Path]::GetDirectoryName($resultPath)) $capture
            if (-not [IO.File]::Exists($capturePath) -or ([IO.FileInfo]$capturePath).Length -lt 4096) { throw "Focused check capture is missing or empty: $capturePath" }
            $entry.captures += $capturePath
        }
        $entry.checkResult = $resultPath
        $entry.passed = $true
        Write-Output "$($name): configuration debug panel visibility, applied readout, read-only controls and between-round toggles passed."
    }
    catch {
        $entry.error = $_.Exception.Message
        Write-Warning "$name failed: $($entry.error)"
    }
    finally {
        [Environment]::SetEnvironmentVariable('SKYSUITE_SCRATCH', $previousScratch, 'Process')
        if ($null -ne $process) {
            $process.Refresh()
            # Only clean up the process started by this check.
            if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
        }
        [void]$results.Add([pscustomobject]$entry)
    }
}

$passed = @($results | Where-Object { -not $_.passed }).Count -eq 0
$resultPath = Join-Path $runFolder 'result.json'
[IO.File]::WriteAllText($resultPath, ([ordered]@{ passed = $passed; completedUtc = [DateTime]::UtcNow.ToString('o'); games = $results.ToArray() } | ConvertTo-Json -Depth 20), $utf8)
Write-Output "Results: $resultPath"
if (-not $passed) { exit 1 }
exit 0
