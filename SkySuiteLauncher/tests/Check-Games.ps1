[CmdletBinding()]
param(
    [string]$SchoolRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..')),
    [ValidateSet('Cloudreach','Rainkeeper','Skyward')][string[]]$Games = @('Cloudreach','Rainkeeper','Skyward'),
    [string]$CloudreachExecutable,
    [string]$RainkeeperExecutable,
    [string]$SkywardExecutable,
    [string]$LogRoot,
    [ValidateRange(10,300)][int]$StartupTimeoutSeconds = 90,
    [ValidateRange(1,60)][int]$RequestTimeoutSeconds = 8,
    [ValidateRange(5,120)][int]$ExportTimeoutSeconds = 30,
    [switch]$RunGameplayChecks
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$SchoolRoot = [IO.Path]::GetFullPath($SchoolRoot)
if ([string]::IsNullOrWhiteSpace($LogRoot)) { $LogRoot = Join-Path $SchoolRoot 'tmp\build-logs' }
$LogRoot = [IO.Path]::GetFullPath($LogRoot)
$runFolder = Join-Path $LogRoot ('launcher-smoke-' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($runFolder)
$utf8 = [Text.UTF8Encoding]::new($false)
$results = [Collections.Generic.List[object]]::new()

function Assert-Check([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function Save-Json([string]$Path, [object]$Value) {
    [IO.File]::WriteAllText($Path, ($Value | ConvertTo-Json -Depth 40), $utf8)
}

function Invoke-GameRequest {
    [OutputType([pscustomobject])]
    param([object]$Context, [hashtable]$Request, [int]$ConnectTimeoutMs = 1000)
    $Context.Process.Refresh()
    if ($Context.Process.HasExited) { throw "$($Context.Name) exited with code $($Context.Process.ExitCode). See $($Context.LogPath)" }
    $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', $Context.Pipe, [IO.Pipes.PipeDirection]::InOut, [IO.Pipes.PipeOptions]::Asynchronous)
    $reader = $null
    $writer = $null
    $pendingIo = $false
    try {
        $pipe.Connect($ConnectTimeoutMs)
        $reader = [IO.StreamReader]::new($pipe, $utf8, $false, 4096, $true)
        $writer = [IO.StreamWriter]::new($pipe, $utf8, 4096, $true)
        $writer.NewLine = "`n"
        $writer.AutoFlush = $true
        $write = $writer.WriteLineAsync(($Request | ConvertTo-Json -Depth 20 -Compress))
        $pendingIo = $true
        if (-not $write.Wait($RequestTimeoutSeconds * 1000)) { throw 'Timed out writing a pipe request.' }
        [void]$write.GetAwaiter().GetResult()
        $pendingIo = $false
        $read = $reader.ReadLineAsync()
        $pendingIo = $true
        if (-not $read.Wait($RequestTimeoutSeconds * 1000)) { throw 'Timed out reading a pipe response.' }
        $line = $read.GetAwaiter().GetResult()
        $pendingIo = $false
        if ([string]::IsNullOrWhiteSpace($line)) { throw 'Game closed the pipe without a JSON response.' }
        $response = $line | ConvertFrom-Json
        Assert-Check ($response -is [pscustomobject]) 'Response must be one JSON object.'
        Assert-Check ($null -ne $response.PSObject.Properties['ok']) 'Response has no ok flag.'
        [void]$Context.Transcript.Add([pscustomobject]@{ utc = [DateTime]::UtcNow.ToString('o'); request = $Request; response = $response })
        return [pscustomobject]$response
    }
    finally {
        # A timed-out operation needs its underlying stream closed to release it.
        # Successful requests dispose the writer while its flush can still use the pipe.
        # Cleanup must never replace a response or the original request error.
        if ($pendingIo) { try { $pipe.Dispose() } catch { } }
        if ($null -ne $writer) { try { $writer.Dispose() } catch { } }
        if ($null -ne $reader) { try { $reader.Dispose() } catch { } }
        try { $pipe.Dispose() } catch { }
    }
}

function Get-GameState([object]$Context) {
    $state = Invoke-GameRequest $Context @{ command = 'state' }
    Assert-Check ([bool]$state.ok) 'State request failed.'
    return $state
}

function Wait-GameReady([object]$Context) {
    $deadline = [DateTime]::UtcNow.AddSeconds($StartupTimeoutSeconds)
    $lastError = 'No response yet.'
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $state = Get-GameState $Context
            if ($state.worldReady) { return $state }
            $lastError = 'World is not ready yet.'
        }
        catch {
            $lastError = $_.Exception.Message
            $Context.Process.Refresh()
            if ($Context.Process.HasExited) { throw }
        }
        Start-Sleep -Milliseconds 200
    }
    throw "Startup timed out: $lastError Log: $($Context.LogPath)"
}

function Assert-Settings([object]$State, [hashtable]$Expected) {
    Assert-Check ($null -ne $State.settings) 'State has no settings object.'
    foreach ($entry in $Expected.GetEnumerator()) {
        $property = $State.settings.PSObject.Properties[$entry.Key]
        Assert-Check ($null -ne $property) "Settings are missing $($entry.Key)."
        $actual = $property.Value
        if ($entry.Value -is [bool]) {
            Assert-Check (($actual -is [bool]) -and ($actual -eq $entry.Value)) "Wrong $($entry.Key): expected $($entry.Value), got $actual."
        }
        elseif ($entry.Value -is [string]) {
            Assert-Check ($actual -ceq $entry.Value) "Wrong $($entry.Key): expected $($entry.Value), got $actual."
        }
        else {
            Assert-Check ([Math]::Abs([double]$actual - [double]$entry.Value) -lt 0.0001) "Wrong $($entry.Key): expected $($entry.Value), got $actual."
        }
    }
}

function Assert-State([object]$State, [string]$Name, [bool]$CanConfigure, [bool]$CanStart, [bool]$CanStop) {
    Assert-Check ([bool]$State.ok) "Command failed while expecting $Name."
    Assert-Check ($State.state -ceq $Name) "Expected $Name, got $($State.state)."
    Assert-Check ([bool]$State.worldReady) 'World is not ready.'
    Assert-Check ([bool]$State.canConfigure -eq $CanConfigure) "Wrong canConfigure in $Name."
    Assert-Check ([bool]$State.canStart -eq $CanStart) "Wrong canStart in $Name."
    Assert-Check ([bool]$State.canStop -eq $CanStop) "Wrong canStop in $Name."
}

function Wait-Report([object]$Context) {
    $deadline = [DateTime]::UtcNow.AddSeconds($ExportTimeoutSeconds)
    do {
        $state = Get-GameState $Context
        Assert-Check ($state.state -ceq 'Results') 'Export left the Results state.'
        if (-not $state.finalizing -and -not [string]::IsNullOrWhiteSpace($state.reportPath) -and [IO.File]::Exists($state.reportPath)) {
            $jsonPath = if ([IO.Path]::GetExtension($state.reportPath) -ieq '.json') { $state.reportPath } else { Join-Path ([IO.Path]::GetDirectoryName($state.reportPath)) 'session.json' }
            Assert-Check ([IO.File]::Exists($jsonPath)) "Session JSON was not written alongside the report: $jsonPath"
            $record = [IO.File]::ReadAllText($jsonPath) | ConvertFrom-Json
            Assert-Check ($record.Game -ceq $Context.Name) 'Export contains the wrong game.'
            Assert-Check (-not [string]::IsNullOrWhiteSpace($record.SessionId)) 'Export is missing its session ID.'
            Assert-Check ([double]$record.ElapsedSeconds -gt 0) 'Export has no active session time.'
            Assert-Check ($record.EndReason -ceq 'OperatorEnded') 'Export lost the operator end reason.'
            Assert-Check ($null -ne $record.Settings) 'Export is missing its settings snapshot.'
            Assert-State $state 'Results' $true $true $false
            return [pscustomobject]@{ State = $state; Record = $record; JsonPath = $jsonPath }
        }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Report export did not complete within $ExportTimeoutSeconds seconds. See $($Context.LogPath)"
}

function Assert-ConfigureRejected([object]$Context, [hashtable]$Expected, [hashtable]$Fields) {
    $request = @{ command = 'configure' }
    foreach ($entry in $Fields.GetEnumerator()) { $request[$entry.Key] = $entry.Value }
    $response = Invoke-GameRequest $Context $request
    Assert-Check (-not $response.ok) 'A locked or invalid configure request unexpectedly succeeded.'
    Assert-Settings (Get-GameState $Context) $Expected
}

function Run-GameplayCheck([string]$Name, [string]$Executable, [string]$Folder) {
    $log = Join-Path $Folder 'gameplay.log'
    $previousScratch = [Environment]::GetEnvironmentVariable('SKYSUITE_SCRATCH', 'Process')
    $process = $null
    try {
        [Environment]::SetEnvironmentVariable('SKYSUITE_SCRATCH', $Folder, 'Process')
        $process = Start-Process -FilePath $Executable -ArgumentList @('--desktop','--basic-check','-batchmode','-force-d3d11','-logFile',('"' + $log + '"')) -WorkingDirectory ([IO.Path]::GetDirectoryName($Executable)) -WindowStyle Hidden -PassThru
        Assert-Check ($process.WaitForExit([Math]::Max(60,$StartupTimeoutSeconds) * 1000)) "$Name gameplay check timed out."
        Assert-Check ($process.ExitCode -eq 0) "$Name gameplay check exited $($process.ExitCode). See $log"
        $resultPath = Join-Path $Folder ($Name + '-basic\result.json')
        Assert-Check ([IO.File]::Exists($resultPath)) "Gameplay check did not write $resultPath"
        $result = [IO.File]::ReadAllText($resultPath) | ConvertFrom-Json
        Assert-Check ([bool]$result.Passed) "$Name gameplay/minimal-menu check failed. See $resultPath"
        return $resultPath
    }
    finally {
        [Environment]::SetEnvironmentVariable('SKYSUITE_SCRATCH', $previousScratch, 'Process')
        if ($null -ne $process) { $process.Refresh(); if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue } }
    }
}

$overrides = @{ Cloudreach = $CloudreachExecutable; Rainkeeper = $RainkeeperExecutable; Skyward = $SkywardExecutable }
foreach ($name in $Games) {
    $folder = Join-Path $runFolder $name
    [void][IO.Directory]::CreateDirectory($folder)
    $executable = $overrides[$name]
    if ([string]::IsNullOrWhiteSpace($executable)) { $executable = Join-Path $SchoolRoot "$name\Builds\Windows\$name.exe" }
    $executable = [IO.Path]::GetFullPath($executable)
    $context = $null
    $entry = [ordered]@{ game = $name; passed = $false; executable = $executable; reports = @(); gameplayCheck = $null; error = $null }
    try {
        Assert-Check ([IO.File]::Exists($executable)) "Built executable is missing: $executable"
        $config = @{
            durationSeconds = 120; dwellSeconds = 1.7; inputMode = 0; leftController = $true
            difficulty = $(if ($name -eq 'Cloudreach') { 0 } else { 2 })
            posture = $(if ($name -eq 'Cloudreach') { 'LyingDown' } else { 'Standing' })
            audioChoice = 4; audioVolume = 0.13
        }
        if ($name -eq 'Skyward') { $config.ascentEnabled = $false }
        $configPath = Join-Path $folder 'launch-config.json'
        Save-Json $configPath $config
        $pipeName = 'SkySuite-' + [Guid]::NewGuid().ToString('N')
        $logPath = Join-Path $folder 'player.log'
        $arguments = @('--desktop','--skysuite-pipe',$pipeName,'--skysuite-config',('"' + $configPath + '"'),'-force-d3d11','-logFile',('"' + $logPath + '"'))
        $process = Start-Process -FilePath $executable -ArgumentList $arguments -WorkingDirectory ([IO.Path]::GetDirectoryName($executable)) -WindowStyle Hidden -PassThru
        $context = [pscustomobject]@{ Name = $name; Pipe = $pipeName; Process = $process; LogPath = $logPath; Transcript = [Collections.Generic.List[object]]::new() }
        $state = Wait-GameReady $context
        Assert-State $state 'Ready' $true $true $false
        Assert-Check ($state.game -ceq $name) 'Pipe answered for the wrong game.'
        Assert-Check (-not $state.isXR -and $state.headTracked) 'Desktop smoke requires a valid simulated head and no active XR.'
        Assert-Settings $state $config
        Start-Sleep -Milliseconds 300
        $state = Get-GameState $context
        Assert-State $state 'Ready' $true $true $false
        Assert-Check ([double]$state.elapsedSeconds -eq 0) 'Game started without an explicit command.'
        $state = Invoke-GameRequest $context @{ command = 'calibrate' }
        Assert-State $state 'Ready' $true $true $false
        Assert-Settings $state $config

        $state = Invoke-GameRequest $context @{ command = 'start' }
        Assert-State $state 'Playing' $false $false $true
        Assert-Settings $state $config
        Start-Sleep -Milliseconds 300
        $playing = Get-GameState $context
        Assert-Check ([double]$playing.elapsedSeconds -gt 0) 'Playing did not advance the active timer.'
        Assert-ConfigureRejected $context $config @{ difficulty = 0; durationSeconds = 30 }
        $state = Invoke-GameRequest $context @{ command = 'pause' }
        Assert-State $state 'Paused' $false $false $true
        $pausedAt = [double]$state.elapsedSeconds
        Assert-ConfigureRejected $context $config @{ difficulty = 1 }
        Start-Sleep -Milliseconds 350
        $state = Get-GameState $context
        Assert-Check ([Math]::Abs([double]$state.elapsedSeconds - $pausedAt) -lt 0.002) 'Pause did not freeze active session time.'
        $state = Invoke-GameRequest $context @{ command = 'resume' }
        Assert-State $state 'Playing' $false $false $true
        Start-Sleep -Milliseconds 300
        Assert-Check ([double](Get-GameState $context).elapsedSeconds -gt $pausedAt) 'Resume did not advance the same session timer.'
        $state = Invoke-GameRequest $context @{ command = 'end' }
        Assert-Check ($state.ok -and $state.state -ceq 'Results') 'End did not enter Results.'
        $firstReport = Wait-Report $context
        $entry.reports += $firstReport.JsonPath

        # A valid field preceding an invalid field must not partially mutate settings.
        Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; durationSeconds = -1 }
        $next = @{
            durationSeconds = 75; dwellSeconds = 1.2; difficulty = 0; inputMode = 1; leftController = $false
            posture = $(if ($name -eq 'Cloudreach') { 'LyingDown' } else { 'Seated' })
            audioChoice = 2; audioVolume = 0.27
        }
        if ($name -eq 'Skyward') { $next.ascentEnabled = $true }
        $request = @{ command = 'configure' }
        foreach ($item in $next.GetEnumerator()) { $request[$item.Key] = $item.Value }
        $state = Invoke-GameRequest $context $request
        Assert-State $state 'Results' $true $true $false
        Assert-Settings $state $next
        $state = Invoke-GameRequest $context @{ command = 'start' }
        Assert-State $state 'Playing' $false $false $true
        Assert-Settings $state $next
        Assert-Check ([string]::IsNullOrWhiteSpace($state.reportPath)) 'Replay retained the previous report path.'
        Start-Sleep -Milliseconds 200
        $null = Invoke-GameRequest $context @{ command = 'end' }
        $secondReport = Wait-Report $context
        Assert-Check ($secondReport.Record.SessionId -cne $firstReport.Record.SessionId) 'Replay reused the previous session ID.'
        Assert-Check ($secondReport.JsonPath -cne $firstReport.JsonPath) 'Replay overwrote the previous report.'
        $entry.reports += $secondReport.JsonPath
        $response = Invoke-GameRequest $context @{ command = 'quit' }
        Assert-Check ([bool]$response.ok) 'Quit request was rejected.'
        Assert-Check ($process.WaitForExit(15000)) 'Game did not exit after a graceful quit request.'
        Assert-Check ($process.ExitCode -eq 0) "Game exited with code $($process.ExitCode)."
        if ($RunGameplayChecks) { $entry.gameplayCheck = Run-GameplayCheck $name $executable $folder }
        $entry.passed = $true
        Write-Output "$($name): passed launch configuration, state transitions, locking, report export, replay and graceful exit."
    }
    catch {
        $entry.error = $_.Exception.Message
        Write-Warning "$name failed: $($entry.error)"
    }
    finally {
        if ($null -ne $context) {
            Save-Json (Join-Path $folder 'pipe-transcript.json') $context.Transcript.ToArray()
            $context.Process.Refresh()
            # Never stop another game instance or kill by process name.
            if (-not $context.Process.HasExited) { Stop-Process -Id $context.Process.Id -Force -ErrorAction SilentlyContinue }
        }
        $results.Add([pscustomobject]$entry)
    }
}

$passed = @($results | Where-Object { -not $_.passed }).Count -eq 0
$resultPath = Join-Path $runFolder 'result.json'
Save-Json $resultPath ([ordered]@{ passed = $passed; completedUtc = [DateTime]::UtcNow.ToString('o'); games = $results.ToArray() })
Write-Output "Results: $resultPath"
if (-not $passed) { exit 1 }
exit 0
