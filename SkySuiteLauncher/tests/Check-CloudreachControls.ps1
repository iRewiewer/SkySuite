[CmdletBinding()]
param(
    [string]$SchoolRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..')),
    [string]$Executable,
    [string]$LogRoot,
    [ValidateRange(20,180)][int]$TimeoutSeconds = 60
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$SchoolRoot = [IO.Path]::GetFullPath($SchoolRoot)
if ([string]::IsNullOrWhiteSpace($Executable)) { $Executable = Join-Path $SchoolRoot 'Cloudreach\Builds\Windows\Cloudreach.exe' }
$Executable = [IO.Path]::GetFullPath($Executable)
if ([string]::IsNullOrWhiteSpace($LogRoot)) { $LogRoot = Join-Path $SchoolRoot 'tmp\build-logs' }
$folder = Join-Path ([IO.Path]::GetFullPath($LogRoot)) ('cloudreach-controls-' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($folder)
$utf8 = [Text.UTF8Encoding]::new($false)
$process = $null
$previousScratch = [Environment]::GetEnvironmentVariable('SKYSUITE_SCRATCH', 'Process')
$result = [ordered]@{ passed = $false; executable = $Executable; checkResult = $null; captures = @(); error = $null }
try {
    if (-not [IO.File]::Exists($Executable)) { throw "Built executable is missing: $Executable" }
    $configuration = @{
        durationSeconds = 120; dwellSeconds = 2.6; difficulty = 2; inputMode = 1; leftController = $false
        posture = 'LyingDown'; audioChoice = 4; audioVolume = 0.13; showConfigurationDebug = $false
        cloudSpeed = 0.24; cloudSize = 1.3; cloudCount = 8; cloudTint = '#88AACC'; cloudDirection = 'FromLeft'; showPlayerScore = $true
    }
    $configurationPath = Join-Path $folder 'launch-config.json'
    [IO.File]::WriteAllText($configurationPath, ($configuration | ConvertTo-Json), $utf8)
    $logPath = Join-Path $folder 'player.log'
    [Environment]::SetEnvironmentVariable('SKYSUITE_SCRATCH', $folder, 'Process')
    $arguments = @('--desktop','--cloudreach-controls-check','--skysuite-config',('"' + $configurationPath + '"'),'-batchmode','-force-d3d11','-logFile',('"' + $logPath + '"'))
    $process = Start-Process -FilePath $Executable -ArgumentList $arguments -WorkingDirectory ([IO.Path]::GetDirectoryName($Executable)) -WindowStyle Hidden -PassThru
    [Environment]::SetEnvironmentVariable('SKYSUITE_SCRATCH', $previousScratch, 'Process')
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) { throw "Cloudreach controls check timed out. See $logPath" }
    if ($process.ExitCode -ne 0) { throw "Cloudreach controls check exited $($process.ExitCode). See $logPath" }
    $checkPath = Join-Path $folder 'Cloudreach-cloud-controls\result.json'
    if (-not [IO.File]::Exists($checkPath)) { throw "Focused check did not write $checkPath" }
    $check = [IO.File]::ReadAllText($checkPath) | ConvertFrom-Json
    if (-not $check.Passed) { throw "Cloudreach controls check failed: $($check.Failures -join '; ')" }
    if ($check.Game -cne 'Cloudreach' -or $check.Checks -notlike 'Cloudreach controls:*') { throw 'Result was not produced by the focused Cloudreach controls check.' }
    if (-not $check.CloudreachHeadDwell -or -not $check.CloudreachControllerTrigger) { throw 'Focused check did not verify both head dwell and immediate controller-trigger marking.' }
    foreach ($capture in @('cloud-controls-ready.png','cloud-controls-playing.png','cloud-controls-results.png')) {
        $capturePath = Join-Path ([IO.Path]::GetDirectoryName($checkPath)) $capture
        if (-not [IO.File]::Exists($capturePath) -or ([IO.FileInfo]$capturePath).Length -lt 4096) { throw "Focused check capture is missing or empty: $capturePath" }
        $result.captures += $capturePath
    }
    $result.checkResult = $checkPath
    $result.passed = $true
    Write-Output 'Cloudreach controls: applied settings, real cloud geometry/tint/motion, round preservation, score visibility and independent input methods passed.'
}
catch {
    $result.error = $_.Exception.Message
    Write-Warning $result.error
}
finally {
    [Environment]::SetEnvironmentVariable('SKYSUITE_SCRATCH', $previousScratch, 'Process')
    if ($null -ne $process) {
        $process.Refresh()
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    }
    $result.completedUtc = [DateTime]::UtcNow.ToString('o')
    $resultPath = Join-Path $folder 'result.json'
    [IO.File]::WriteAllText($resultPath, ($result | ConvertTo-Json -Depth 20), $utf8)
    Write-Output "Results: $resultPath"
}
if (-not $result.passed) { exit 1 }
exit 0
