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
    [switch]$RunGameplayChecks,
    [switch]$RunCrashRecoveryCheck,
    [switch]$AllowGracefulQuitTimeout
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
            Assert-Check (($actual -is [string]) -and ($actual -ceq $entry.Value)) "Wrong $($entry.Key): expected $($entry.Value), got $actual."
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

function Assert-MasterControl([object]$State, [bool]$Enabled) {
    Assert-Check ($State.masterControlEnabled -is [bool] -and $State.masterControlEnabled -eq $Enabled) "Expected Master control enabled to be $Enabled."
}

function Wait-PlayingPastDuration([object]$Context, [double]$DurationSeconds) {
    $deadline = [DateTime]::UtcNow.AddSeconds($DurationSeconds + 15)
    do {
        $state = Get-GameState $Context
        Assert-State $state 'Playing' $false $false $true
        if ([double]$state.elapsedSeconds -gt $DurationSeconds) {
            return
        }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "The untimed round's elapsed time did not pass its stored $DurationSeconds-second duration."
}

function Read-JournalRecords([string]$Text, [string]$SessionId) {
    $rows = @($Text -split '\r?\n' | Where-Object { $_.Length -gt 0 })
    $previous = @{ ActiveSeconds = 0.0; WallSeconds = 0.0; WorldSeconds = 0.0 }
    for ($index = 0; $index -lt $rows.Count; $index++) {
        $record = ConvertFrom-Json -InputObject $rows[$index]
        Assert-Check ($record.JournalVersion -eq 1 -and $record.SessionId -ceq $SessionId -and $record.Sequence -eq ($index + 1)) "Wrong journal envelope at line $($index + 1)."
        Assert-Check ($record.Kind -cin @('round_start','event','tracking','opportunity_open','opportunity_close','selection','pose','round_end')) "Unknown journal record kind $($record.Kind)."
        Assert-Check ($null -ne $record.Data) "Missing journal data at line $($index + 1)."
        foreach ($clock in @('ActiveSeconds','WallSeconds','WorldSeconds')) {
            $value = $record.$clock
            Assert-Check (($value -is [ValueType]) -and ($value -isnot [bool]) -and [double]::IsFinite([double]$value) -and
                [double]$value -ge $previous[$clock]) "Invalid or reversed $clock at journal line $($index + 1)."
            $previous[$clock] = [double]$value
        }
        $record
    }
}

function Assert-RoundJournal([object]$Report, [string]$JsonPath, [bool]$CapturePoses, [string]$ParticipantCode) {
    $folder = [IO.Path]::GetDirectoryName($JsonPath)
    $journalPath = Join-Path $folder 'round.jsonl'
    Assert-Check ([IO.File]::Exists($journalPath)) "Round journal was not written alongside $JsonPath."
    $records = @(Read-JournalRecords ([IO.File]::ReadAllText($journalPath)) $Report.SessionId)
    Assert-Check ($records.Count -gt 2) 'Round journal is missing active records.'
    Assert-Check ($records[0].Kind -ceq 'round_start' -and $records[-1].Kind -ceq 'round_end' -and
        @($records | Where-Object Kind -CEQ 'round_start').Count -eq 1 -and
        @($records | Where-Object Kind -CEQ 'round_end').Count -eq 1) 'Expected exactly one round header and a final footer.'
    Assert-Check ($Report.Journal.File -ceq 'round.jsonl' -and $Report.Journal.Complete -is [bool] -and
        $Report.Journal.Complete -and $Report.Journal.EndRecordWritten -and $Report.Journal.DroppedRecords -eq 0 -and
        $Report.Journal.WrittenRecords -eq $records.Count) 'Incorrect journal metadata in the final report.'
    $html = [IO.File]::ReadAllText((Join-Path $folder 'report.html'))
    Assert-Check ($html -match 'href\s*=\s*["'']round\.jsonl["'']') 'HTML report is missing its journal link.'

    $header = $records[0].Data
    $footer = $records[-1].Data
    Assert-Check ($header.Game -ceq $Report.Game -and $header.CapturePoses -is [bool] -and
        $header.CapturePoses -eq $CapturePoses -and $header.Settings.CapturePoses -eq $CapturePoses) 'Round header game or pose mode does not match the report.'
    Assert-Check (($header.ParticipantCode -is [string]) -and ($Report.ParticipantCode -is [string]) -and
        ($header.ParticipantCode -ceq $ParticipantCode) -and ($Report.ParticipantCode -ceq $ParticipantCode)) 'Round header or report participant code differs from the configured code.'
    Assert-Check ($footer.DroppedRecords -eq 0 -and $footer.Summary.EndReason -ceq $Report.EndReason -and
        $footer.Summary.Score -eq $Report.Score -and $footer.Summary.SuccessfulSelections -eq $Report.SuccessfulSelections -and
        [Math]::Abs([double]$footer.Summary.ElapsedSeconds - [double]$Report.ElapsedSeconds) -lt 0.0001) 'Round footer does not match the final report.'
    Assert-Check (@($records | Where-Object { $_.Kind -ceq 'tracking' -and $_.ActiveSeconds -gt 0 }).Count -gt 0) 'No active tracking samples in the round journal.'
    Assert-Check (@($records | Where-Object Kind -CEQ 'event').Count -gt 0) 'No events in the round journal.'
    $opened = @($records | Where-Object Kind -CEQ 'opportunity_open' | ForEach-Object { $_.Data.OpportunityId } | Sort-Object)
    $closed = @($records | Where-Object Kind -CEQ 'opportunity_close' | ForEach-Object { $_.Data.OpportunityId } | Sort-Object)
    Assert-Check ($opened.Count -gt 0 -and ($opened -join ',') -ceq ($closed -join ',') -and
        @($opened | Select-Object -Unique).Count -eq $opened.Count) 'Round opportunities are missing or do not close exactly once.'
    $selections = @($records | Where-Object Kind -CEQ 'selection')
    Assert-Check ($selections.Count -eq $Report.SuccessfulSelections) 'Journal selection count differs from the final report.'
    foreach ($selection in $selections) {
        $opportunityId = $selection.Data.OpportunityId
        $targetId = $selection.Data.TargetId
        $openedForSelection = @($records | Where-Object { $_.Kind -ceq 'opportunity_open' -and
            $_.Data.OpportunityId -eq $opportunityId -and $_.Data.TargetId -ceq $targetId -and $_.Sequence -lt $selection.Sequence })
        $closedForSelection = @($records | Where-Object { $_.Kind -ceq 'opportunity_close' -and
            $_.Data.OpportunityId -eq $opportunityId -and $_.Data.TargetId -ceq $targetId -and
            $_.Data.EndReason -ceq 'Selected' -and $_.Sequence -gt $selection.Sequence })
        Assert-Check ($openedForSelection.Count -eq 1 -and $closedForSelection.Count -eq 1 -and
            $null -ne $selection.Data.TimeFromOpportunitySeconds -and
            [double]$selection.Data.TimeFromOpportunitySeconds -ge 0) 'A selection is missing its linked opportunity and latency.'
        if ($selection.Data.Method -ceq 'HeadDwell') {
            $started = @($records | Where-Object { $_.Kind -ceq 'event' -and $_.Data.Type -ceq 'HeadDwellStarted' -and
                $_.Data.Data.OpportunityId -eq $opportunityId -and $_.Data.Data.TargetId -ceq $targetId -and $_.Sequence -lt $selection.Sequence })
            $ended = @($records | Where-Object { $_.Kind -ceq 'event' -and $_.Data.Type -ceq 'HeadDwellEnded' -and
                $_.Data.Data.OpportunityId -eq $opportunityId -and $_.Data.Data.TargetId -ceq $targetId -and
                $_.Data.Data.EndReason -ceq 'Selected' -and $_.Sequence -gt $selection.Sequence })
            Assert-Check ($started.Count -gt 0 -and $ended.Count -eq 1) 'A dwell selection is missing its linked start or successful end event.'
        }
        elseif ($selection.Data.Method -ceq 'ControllerTrigger') {
            $attempts = @($records | Where-Object { $_.Kind -ceq 'event' -and $_.Data.Type -ceq 'ControllerTriggerAttempt' -and
                $_.Data.Data.OpportunityId -eq $opportunityId -and $_.Data.Data.TargetId -ceq $targetId -and
                $_.Data.Data.Outcome -ceq 'Selected' -and $_.Sequence -gt $selection.Sequence })
            Assert-Check ($attempts.Count -eq 1) 'A trigger selection is missing its linked successful attempt.'
        }
    }

    $poses = @($records | Where-Object Kind -CEQ 'pose')
    Assert-Check ($poses.Count -eq @($Report.Poses).Count) 'Journal and final report disagree on the pose sample count.'
    if ($CapturePoses) {
        Assert-Check ($poses.Count -gt 0 -and $null -ne $poses[0].Data.HeadPosition) 'Recording enabled without head pose samples.'
    }
    else {
        Assert-Check ($poses.Count -eq 0 -and $null -eq $header.Calibration.HeadPosition -and
            $null -eq $header.Calibration.HeadRotation -and $null -eq $Report.Calibration.HeadPosition -and
            $null -eq $Report.Calibration.HeadRotation) 'Recording disabled but raw poses were written.'
    }
    return [pscustomobject]@{ path = $journalPath; records = $records.Count; opportunities = $opened.Count; selections = $selections.Count; poses = $poses.Count }
}

function Wait-Report([object]$Context, [string]$EndReason, [hashtable]$ExpectedSettings, [double]$ExpectedTimerElapsed) {
    $configuredDuration = [double]$ExpectedSettings.durationSeconds
    $remainingPlayTime = if ($EndReason -ceq 'TimerElapsed') { $ExpectedTimerElapsed } else { 0 }
    $deadline = [DateTime]::UtcNow.AddSeconds($remainingPlayTime + $ExportTimeoutSeconds)
    do {
        $state = Get-GameState $Context
        if ($EndReason -ceq 'TimerElapsed' -and $state.state -ceq 'Playing') {
            Start-Sleep -Milliseconds 100
            continue
        }
        Assert-Check ($state.state -ceq 'Results') 'Export left the Results state.'
        $reportSaved = -not $state.finalizing -and -not [string]::IsNullOrWhiteSpace($state.reportPath) -and [IO.File]::Exists($state.reportPath)
        if ($reportSaved -and $state.canConfigure -and $state.canStart) {
            $jsonPath = if ([IO.Path]::GetExtension($state.reportPath) -ieq '.json') { $state.reportPath } else { Join-Path ([IO.Path]::GetDirectoryName($state.reportPath)) 'session.json' }
            Assert-Check ([IO.File]::Exists($jsonPath)) "Session JSON was not written alongside the report: $jsonPath"
            $record = [IO.File]::ReadAllText($jsonPath) | ConvertFrom-Json
            Assert-Check ($record.Game -ceq $Context.Name) 'Export contains the wrong game.'
            Assert-Check (-not [string]::IsNullOrWhiteSpace($record.SessionId)) 'Export is missing its session ID.'
            Assert-Check ([double]$record.ElapsedSeconds -gt 0) 'Export has no active session time.'
            Assert-Check ($record.EndReason -ceq $EndReason) "Expected export end reason $EndReason, got $($record.EndReason)."
            Assert-Check ($null -ne $record.Settings) 'Export is missing its settings snapshot.'
            Assert-Check (($record.Settings.RoundTimerEnabled -is [bool]) -and
                ($record.Settings.RoundTimerEnabled -eq $ExpectedSettings.roundTimerEnabled)) 'Export did not record the round timer setting.'
            Assert-Check (($record.Settings.CapturePoses -is [bool]) -and
                ($record.Settings.CapturePoses -eq $ExpectedSettings.capturePoses)) 'Export did not record the pose recording setting.'
            Assert-Check ([Math]::Abs([double]$record.Settings.SessionDuration - $configuredDuration) -lt 0.0001) 'Export did not record the configured duration.'
            if ($EndReason -ceq 'TimerElapsed') {
                Assert-Check ([Math]::Abs([double]$record.ElapsedSeconds - $ExpectedTimerElapsed) -lt 0.05) 'The timed round ended away from the applied duration.'
            }
            else {
                Assert-Check ([double]$record.ElapsedSeconds -gt $configuredDuration) 'The untimed report clipped elapsed time to the configured duration.'
            }
            Assert-State $state 'Results' $true $true $false
            $journal = Assert-RoundJournal $record $jsonPath $ExpectedSettings.capturePoses $ExpectedSettings.participantCode
            return [pscustomobject]@{ State = $state; Record = $record; JsonPath = $jsonPath; Journal = $journal }
        }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Waiting for the $EndReason report and Results controls timed out. See $($Context.LogPath)"
}

function Assert-ConfigureRejected([object]$Context, [hashtable]$Expected, [hashtable]$Fields) {
    $request = @{ command = 'configure' }
    foreach ($entry in $Fields.GetEnumerator()) { $request[$entry.Key] = $entry.Value }
    $response = Invoke-GameRequest $Context $request
    Assert-Check (-not $response.ok) 'A locked or invalid configure request unexpectedly succeeded.'
    Assert-Settings (Get-GameState $Context) $Expected
}

function Test-LiveSettings([object]$Context, [hashtable]$Original) {
    $before = Get-GameState $Context
    Assert-State $before 'Playing' $false $false $true
    Assert-MasterControl $before $false
    foreach ($invalid in @(
        @{ command = 'masterControl' }
        @{ command = 'masterControl'; enabled = 'true' }
        @{ command = 'masterControl'; enabled = $null }
    )) {
        $result = Invoke-GameRequest $Context $invalid
        Assert-Check (-not $result.ok) 'Master control accepted a missing or non-Boolean enabled value.'
        Assert-MasterControl (Get-GameState $Context) $false
    }

    $enabled = Invoke-GameRequest $Context @{ command = 'masterControl'; enabled = $true }
    Assert-State $enabled 'Playing' $true $false $true
    Assert-MasterControl $enabled $true
    $changed = @{ durationSeconds = 30; roundTimerEnabled = $true; dwellSeconds = 2; audioVolume = 0.19 }
    switch ($Context.Name) {
        'Cloudreach' {
            $changed.staggeredCloudArrivals = $false
            $changed.cloudSpeed = 0.27
            $changed.cloudTint = '#B4CBDC'
        }
        'Rainkeeper' { $changed.rainCloudSpeed = 1.75 }
        'Skyward' { $changed.platformSpeedMultiplier = 1.25 }
    }
    $restore = @{}
    $request = @{ command = 'configure' }
    foreach ($key in $changed.Keys) {
        $restore[$key] = $Original[$key]
        $request[$key] = $changed[$key]
    }
    $after = Invoke-GameRequest $Context $request
    Assert-State $after 'Playing' $true $false $true
    Assert-MasterControl $after $true
    Assert-Settings $after $changed
    Assert-Check ($after.score -eq $before.score -and [double]$after.elapsedSeconds -ge [double]$before.elapsedSeconds) 'Applying live settings reset the score or elapsed time.'
    $expected = $Original.Clone()
    foreach ($key in $changed.Keys) { $expected[$key] = $changed[$key] }
    Assert-ConfigureRejected $Context $expected @{ audioVolume = 0.31; durationSeconds = -1 }
    Assert-ConfigureRejected $Context $expected @{ audioVolume = 0.31; participantCode = 'QA_Unexpected' }
    Assert-ConfigureRejected $Context $expected @{ audioVolume = 0.31; capturePoses = $true }
    if ($Context.Name -cne 'Cloudreach') {
        Assert-ConfigureRejected $Context $expected @{ audioVolume = 0.31; posture = 'Seated' }
    }
    $result = Invoke-GameRequest $Context @{ command = 'calibrate' }
    Assert-Check (-not $result.ok) 'Master control unlocked calibration during the round.'

    $paused = Invoke-GameRequest $Context @{ command = 'pause' }
    Assert-State $paused 'Paused' $true $false $true
    $request = @{ command = 'configure' }
    foreach ($key in $restore.Keys) { $request[$key] = $restore[$key] }
    $restored = Invoke-GameRequest $Context $request
    Assert-State $restored 'Paused' $true $false $true
    Assert-Settings $restored $Original
    Assert-Check ($restored.score -eq $paused.score -and [double]$restored.elapsedSeconds -eq [double]$paused.elapsedSeconds) 'Applying settings while paused changed the score or elapsed time.'
    $disabled = Invoke-GameRequest $Context @{ command = 'masterControl'; enabled = $false }
    Assert-State $disabled 'Paused' $false $false $true
    Assert-MasterControl $disabled $false
    Assert-ConfigureRejected $Context $Original @{ audioVolume = 0.31 }
    $resumed = Invoke-GameRequest $Context @{ command = 'resume' }
    Assert-State $resumed 'Playing' $false $false $true
    Assert-ConfigureRejected $Context $Original @{ audioVolume = 0.31 }
    Assert-Check ($resumed.score -eq $before.score -and [double]$resumed.elapsedSeconds -ge [double]$restored.elapsedSeconds) 'Resuming after Master control changed the score or reset elapsed time.'
    return [pscustomobject]@{ Previous = $restore; Applied = $changed }
}

function Assert-LiveSettingsJournal([object]$Round, [object]$Settings) {
    $records = @(Read-JournalRecords ([IO.File]::ReadAllText($Round.Journal.path)) $Round.Record.SessionId)
    $controls = @($records | Where-Object { $_.Kind -ceq 'event' -and $_.Data.Type -ceq 'MasterControlChanged' })
    $changes = @($records | Where-Object { $_.Kind -ceq 'event' -and $_.Data.Type -ceq 'SettingsChanged' })
    Assert-Check ($controls.Count -eq 2 -and $controls[0].Data.Data.Enabled -is [bool] -and $controls[0].Data.Data.Enabled -and
        $controls[1].Data.Data.Enabled -is [bool] -and -not $controls[1].Data.Data.Enabled) 'The round journal is missing the Master control enable or disable event.'
    Assert-Check ($changes.Count -eq 2 -and $controls[0].Sequence -lt $changes[0].Sequence -and
        $changes[0].Sequence -lt $changes[1].Sequence -and $changes[1].Sequence -lt $controls[1].Sequence) 'Live settings changes are missing or out of order in the round journal.'
    Assert-Settings ([pscustomobject]@{ settings = $changes[0].Data.Data.Previous }) $Settings.Previous
    Assert-Settings ([pscustomobject]@{ settings = $changes[0].Data.Data.Applied }) $Settings.Applied
    Assert-Settings ([pscustomobject]@{ settings = $changes[1].Data.Data.Previous }) $Settings.Applied
    Assert-Settings ([pscustomobject]@{ settings = $changes[1].Data.Data.Applied }) $Settings.Previous
}

function Start-GameCheck([string]$Name, [string]$Executable, [string]$Folder, [hashtable]$Config) {
    [void][IO.Directory]::CreateDirectory($Folder)
    $configPath = Join-Path $Folder 'launch-config.json'
    Save-Json $configPath $Config
    $pipeName = 'SkySuite-' + [Guid]::NewGuid().ToString('N')
    $logPath = Join-Path $Folder 'player.log'
    $arguments = @('--desktop','--skysuite-pipe',$pipeName,'--skysuite-config',('"' + $configPath + '"'),'-force-d3d11','-logFile',('"' + $logPath + '"'))
    $process = Start-Process -FilePath $Executable -ArgumentList $arguments -WorkingDirectory ([IO.Path]::GetDirectoryName($Executable)) -WindowStyle Hidden -PassThru
    return [pscustomobject]@{ Name = $Name; Pipe = $pipeName; Process = $process; LogPath = $logPath; Transcript = [Collections.Generic.List[object]]::new() }
}

function Read-CompleteJournalPrefix([string]$Path) {
    # Read the last flushed prefix while the writer still owns its file handle.
    $stream = [IO.File]::Open($Path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
    try {
        $reader = [IO.StreamReader]::new($stream, $utf8, $true, 4096, $true)
        try { $text = $reader.ReadToEnd() }
        finally { $reader.Dispose() }
    }
    finally { $stream.Dispose() }
    return $text.Substring(0, $text.LastIndexOf("`n") + 1)
}

function Run-CrashRecoveryCheck([string]$Name, [string]$Executable, [string]$Folder, [hashtable]$Config) {
    $launchConfig = $Config.Clone()
    $launchConfig.masterControlEnabled = $true
    $context = Start-GameCheck $Name $Executable $Folder $launchConfig
    try {
        $state = Wait-GameReady $context
        Assert-State $state 'Ready' $true $true $false
        Assert-MasterControl $state $true
        Assert-Settings $state $Config
        $state = Invoke-GameRequest $context @{ command = 'start' }
        Assert-State $state 'Playing' $true $false $true
        Assert-MasterControl $state $true

        $appData = [IO.Path]::GetDirectoryName([Environment]::GetFolderPath('LocalApplicationData'))
        $sessionsRoot = Join-Path $appData "LocalLow\TRAVEE Prototypes\$Name\Sessions"
        $startPattern = '^SKYSUITE_SESSION_STARTED ' + [regex]::Escape($Name) + ' ([a-f0-9]{32})$'
        $deadline = [DateTime]::UtcNow.AddSeconds(15)
        $before = $null
        do {
            Assert-State (Get-GameState $context) 'Playing' $true $false $true
            $starts = @(Select-String -LiteralPath $context.LogPath -Pattern $startPattern)
            Assert-Check ($starts.Count -le 1) 'The crash check started more than one round.'
            if ($starts.Count -eq 1 -and (Test-Path -LiteralPath $sessionsRoot -PathType Container)) {
                $sessionId = $starts[0].Matches[0].Groups[1].Value
                $sessionDirs = @(Get-ChildItem -LiteralPath $sessionsRoot -Directory -Filter "*_$sessionId")
                Assert-Check ($sessionDirs.Count -le 1) 'More than one folder matched the crash check session ID.'
                if ($sessionDirs.Count -eq 1) {
                    $journalPath = Join-Path $sessionDirs[0].FullName 'round.jsonl'
                    if ([IO.File]::Exists($journalPath)) {
                        $prefix = Read-CompleteJournalPrefix $journalPath
                        $records = @(Read-JournalRecords $prefix $sessionId)
                        if (@($records | Where-Object Kind -CEQ 'tracking').Count -ge 2) {
                            $before = $prefix
                            break
                        }
                    }
                }
            }
            Start-Sleep -Milliseconds 150
        } while ([DateTime]::UtcNow -lt $deadline)
        Assert-Check ($null -ne $before) 'Timed out waiting for a flushed active journal before testing interruption.'
        Assert-Check ($records[0].Kind -ceq 'round_start' -and $records[0].Data.Game -ceq $Name) 'The interrupted journal is not the round started by this check.'
        Assert-Check (($records[0].Data.ParticipantCode -is [string]) -and
            ($records[0].Data.ParticipantCode -ceq $Config.participantCode)) 'The interrupted journal lost its participant code.'
        Save-Json (Join-Path $Folder 'owned-session.json') @{ sessionId = $sessionId; journalPath = $journalPath }

        Stop-Process -InputObject $context.Process -Force
        Assert-Check ($context.Process.WaitForExit(5000)) 'The test-owned game process did not stop.'
        $after = Read-CompleteJournalPrefix $journalPath
        Assert-Check ($after.StartsWith($before, [StringComparison]::Ordinal)) 'The already flushed journal prefix was lost after interruption.'
        $persisted = @(Read-JournalRecords $after $sessionId)
        Assert-Check (@($persisted | Where-Object Kind -CEQ 'round_end').Count -eq 0) 'An interrupted round wrote a misleading completion footer.'
        $sessionFolder = [IO.Path]::GetDirectoryName($journalPath)
        Assert-Check (-not [IO.File]::Exists((Join-Path $sessionFolder 'session.json')) -and
            -not [IO.File]::Exists((Join-Path $sessionFolder 'report.html'))) 'An interrupted round wrote a misleading final report.'
        return [pscustomobject]@{ sessionId = $sessionId; journalPath = $journalPath; flushedRecords = $records.Count; recoveredRecords = $persisted.Count }
    }
    finally {
        Save-Json (Join-Path $Folder 'pipe-transcript.json') $context.Transcript.ToArray()
        if (-not $context.Process.HasExited) { Stop-Process -InputObject $context.Process -Force -ErrorAction SilentlyContinue }
    }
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
        $exports = @(Select-String -LiteralPath $log -Pattern '^SKYSUITE_REPORT (.+[/\\]report\.html)$')
        Assert-Check ($exports.Count -eq 1) 'The gameplay check did not export exactly one round.'
        $reportPath = $exports[0].Matches[0].Groups[1].Value
        $jsonPath = Join-Path ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($reportPath))) 'session.json'
        $record = [IO.File]::ReadAllText($jsonPath) | ConvertFrom-Json
        Assert-Check ($record.Game -ceq $Name -and $record.EndReason -ceq 'BasicCheckComplete' -and
            $record.SuccessfulSelections -gt 0) 'The gameplay check export has no successful selections.'
        $journal = Assert-RoundJournal $record $jsonPath $record.Settings.CapturePoses ''
        return [pscustomobject]@{ ResultPath = $resultPath; JsonPath = $jsonPath; Journal = $journal }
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
    $entry = [ordered]@{ game = $name; passed = $false; executable = $executable; reports = @(); journals = @(); roundTimerPassed = $false; masterControlPassed = $false; quitStatus = 'Not checked'; gameplayCheck = $null; crashRecovery = $null; error = $null }
    try {
        Assert-Check ([IO.File]::Exists($executable)) "Built executable is missing: $executable"
        $config = @{
            durationSeconds = 10; roundTimerEnabled = $false; capturePoses = $false; dwellSeconds = 1.7; inputMode = 0; leftController = $true
            participantCode = 'QA_First'
            difficulty = $(if ($name -eq 'Cloudreach') { 0 } else { 2 })
            posture = $(if ($name -eq 'Cloudreach') { 'LyingDown' } else { 'Standing' })
            audioChoice = 4; audioVolume = 0.13
        }
        if ($name -eq 'Skyward') {
            $config.ascentEnabled = $false
            $config.platformSpeedMultiplier = 1.65
        }
        if ($name -eq 'Rainkeeper') {
            # Give both ten-second test rounds multiple garden timing windows.
            $config.rainCloudSpeed = 2
            $config.rainGardenCloudSpacing = 8
            $config.rainUseZoneCloudSpeed = $false
        }
        $context = Start-GameCheck $name $executable $folder $config
        $process = $context.Process
        $state = Wait-GameReady $context
        Assert-State $state 'Ready' $true $true $false
        Assert-MasterControl $state $false
        if ($name -ceq 'Cloudreach') {
            Assert-Settings $state @{ staggeredCloudArrivals = $true; cloudSpeed = 0.12; cloudTint = '#F5F6E8' }
            $config.staggeredCloudArrivals = $true
            $config.cloudSpeed = 0.12
            $config.cloudTint = '#F5F6E8'
            Assert-ConfigureRejected $context $config @{ audioVolume = 0.31; staggeredCloudArrivals = 'false' }
        }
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
        $state = Invoke-GameRequest $context @{ command = 'configure'; audioVolume = $config.audioVolume }
        Assert-State $state 'Ready' $true $true $false
        Assert-Settings $state $config

        $state = Invoke-GameRequest $context @{ command = 'start' }
        Assert-State $state 'Playing' $false $false $true
        Assert-Settings $state $config
        Start-Sleep -Milliseconds 300
        $playing = Get-GameState $context
        Assert-Check ([double]$playing.elapsedSeconds -gt 0) 'Playing did not advance the active timer.'
        Assert-ConfigureRejected $context $config @{ difficulty = 0; durationSeconds = 30; roundTimerEnabled = $true; capturePoses = $true }
        Assert-ConfigureRejected $context $config @{ participantCode = 'QA_WhilePlaying' }
        $state = Invoke-GameRequest $context @{ command = 'pause' }
        Assert-State $state 'Paused' $false $false $true
        $pausedAt = [double]$state.elapsedSeconds
        Assert-ConfigureRejected $context $config @{ participantCode = 'QA_WhilePaused' }
        Start-Sleep -Milliseconds 350
        $state = Get-GameState $context
        Assert-Check ([Math]::Abs([double]$state.elapsedSeconds - $pausedAt) -lt 0.002) 'Pause did not freeze active session time.'
        $state = Invoke-GameRequest $context @{ command = 'resume' }
        Assert-State $state 'Playing' $false $false $true
        Start-Sleep -Milliseconds 300
        Assert-Check ([double](Get-GameState $context).elapsedSeconds -gt $pausedAt) 'Resume did not advance the same session timer.'
        $liveSettings = Test-LiveSettings $context $config
        Wait-PlayingPastDuration $context $config.durationSeconds
        $state = Invoke-GameRequest $context @{ command = 'end' }
        Assert-Check ($state.ok -and $state.state -ceq 'Results') 'End did not enter Results.'
        $firstReport = Wait-Report $context 'OperatorEnded' $config
        Assert-LiveSettingsJournal $firstReport $liveSettings
        if ($name -ceq 'Cloudreach') {
            Assert-Check ($firstReport.Record.Settings.Additional.StaggeredCloudArrivals -is [bool] -and
                $firstReport.Record.Settings.Additional.StaggeredCloudArrivals) 'The round-start report omitted the enabled Cloudreach pacing mode.'
        }
        $entry.masterControlPassed = $true
        $entry.reports += $firstReport.JsonPath
        $entry.journals += $firstReport.Journal

        # A valid field preceding an invalid field must not partially mutate settings.
        Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; durationSeconds = -1 }
        Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; roundTimerEnabled = 'false' }
        Assert-ConfigureRejected $context $config @{ roundTimerEnabled = 0 }
        Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; capturePoses = 'true' }
        Assert-ConfigureRejected $context $config @{ capturePoses = 1 }
        Assert-ConfigureRejected $context $config @{ capturePoses = $null }
        Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; participantCode = 12 }
        Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; participantCode = $null }
        Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; participantCode = 'QA First' }
        Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; participantCode = ('A' * 33) }
        if ($name -eq 'Skyward') {
            Assert-ConfigureRejected $context $config @{ dwellSeconds = 2; platformSpeedMultiplier = '1.25' }
            Assert-ConfigureRejected $context $config @{ platformSpeedMultiplier = 0.49 }
            Assert-ConfigureRejected $context $config @{ platformSpeedMultiplier = 16777217 }
        }
        $next = @{
            durationSeconds = 10; roundTimerEnabled = $true; capturePoses = $true; dwellSeconds = 1.2; difficulty = 0; inputMode = 1; leftController = $false
            participantCode = ''
            posture = $(if ($name -eq 'Cloudreach') { 'LyingDown' } else { 'Seated' })
            audioChoice = 2; audioVolume = 0.27
        }
        if ($name -eq 'Skyward') {
            $next.ascentEnabled = $true
            $next.platformSpeedMultiplier = 0.5
        }
        $request = @{ command = 'configure' }
        foreach ($item in $next.GetEnumerator()) { $request[$item.Key] = $item.Value }
        $state = Invoke-GameRequest $context $request
        Assert-State $state 'Results' $true $true $false
        Assert-Settings $state $next
        $state = Invoke-GameRequest $context @{ command = 'start' }
        Assert-State $state 'Playing' $false $false $true
        Assert-Settings $state $next
        Assert-Check ([string]::IsNullOrWhiteSpace($state.reportPath)) 'Replay retained the previous report path.'
        $state = Invoke-GameRequest $context @{ command = 'masterControl'; enabled = $true }
        Assert-State $state 'Playing' $true $false $true
        $extendedDuration = 11
        $state = Invoke-GameRequest $context @{ command = 'configure'; durationSeconds = $extendedDuration }
        Assert-State $state 'Playing' $true $false $true
        Assert-Settings $state @{ durationSeconds = $extendedDuration }
        $secondReport = Wait-Report $context 'TimerElapsed' $next $extendedDuration
        Assert-Check ($secondReport.Record.SessionId -cne $firstReport.Record.SessionId) 'Replay reused the previous session ID.'
        Assert-Check ($secondReport.JsonPath -cne $firstReport.JsonPath) 'Replay overwrote the previous report.'
        $entry.reports += $secondReport.JsonPath
        $entry.journals += $secondReport.Journal
        $entry.roundTimerPassed = $true
        $response = Invoke-GameRequest $context @{ command = 'quit' }
        Assert-Check ([bool]$response.ok) 'Quit request was rejected.'
        if ($process.WaitForExit(15000)) {
            Assert-Check ($process.ExitCode -eq 0) "Game exited with code $($process.ExitCode)."
            $entry.quitStatus = 'Passed'
        }
        else {
            $entry.quitStatus = 'Acknowledged but timed out'
            Assert-Check ($AllowGracefulQuitTimeout.IsPresent) 'Game did not exit after a graceful quit request.'
            Write-Warning "$name acknowledged quit but did not exit within 15 seconds."
            Stop-Process -InputObject $process -Force -ErrorAction SilentlyContinue
            Assert-Check ($process.WaitForExit(5000)) 'The test-owned game process could not be stopped.'
        }
        if ($RunGameplayChecks) {
            $gameplay = Run-GameplayCheck $name $executable $folder
            $entry.gameplayCheck = $gameplay.ResultPath
            $entry.reports += $gameplay.JsonPath
            $entry.journals += $gameplay.Journal
        }
        if ($RunCrashRecoveryCheck) {
            $entry.crashRecovery = Run-CrashRecoveryCheck $name $executable (Join-Path $folder 'crash-recovery') $config
        }
        $entry.passed = $true
        Write-Output "$($name): passed launch configuration, Master control, timed and untimed rounds, journal and report export, and replay. Graceful exit: $($entry.quitStatus)."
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
