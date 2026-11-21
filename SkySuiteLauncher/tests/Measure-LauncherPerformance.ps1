param([string]$ExecutablePath,[string]$OutputPath)
$ErrorActionPreference='Stop'
$taskRoot=Split-Path $PSScriptRoot -Parent
if(-not $ExecutablePath){$ExecutablePath=Join-Path $taskRoot 'dist\SkySuite Launcher.exe'}
if(-not $OutputPath){$OutputPath=Join-Path $taskRoot 'performance-latest.json'}
$taskExecutable=[IO.Path]::GetFullPath($ExecutablePath)
$taskOutput=[IO.Path]::GetFullPath($OutputPath)
$taskStarted=Get-Date
$taskWatch=[Diagnostics.Stopwatch]::StartNew()
$taskProbe=Start-Process -FilePath $taskExecutable -ArgumentList @('--profile-ui',('"'+$taskOutput+'"')) -WorkingDirectory $taskRoot -WindowStyle Hidden -PassThru -Wait
if($taskProbe.ExitCode -ne 0 -or -not(Test-Path -LiteralPath $taskOutput)){
    throw 'Launcher performance probe failed.'
}
if((Get-Item -LiteralPath $taskOutput).LastWriteTime -lt $taskStarted){throw 'The performance report was not refreshed.'}
$taskData=Get-Content -LiteralPath $taskOutput -Raw | ConvertFrom-Json
$taskPaint=$taskData.marks | Where-Object name -eq 'firstPaintCompleted'
[pscustomobject]@{
    ManagedFirstPaintMs=[math]::Round($taskPaint.milliseconds,1)
    PreManagedStartupMs=[math]::Round($taskData.preManagedStartupMs,1)
    MaximumReconciliationMs=[math]::Round($taskData.operations.reconcileGroupHeights.maxMs,1)
    TotalReconciliationMs=[math]::Round($taskData.operations.reconcileGroupHeights.totalMs,1)
    MaximumGameSwitchMs=if($taskData.gameSwitches){[math]::Round(($taskData.gameSwitches.synchronousMs | Measure-Object -Maximum).Maximum,1)}else{$null}
    GameSwitchLayoutErrors=@($taskData.gameSwitches | Where-Object {$_.layoutError}).Count
    ProbeWallMs=[math]::Round($taskWatch.Elapsed.TotalMilliseconds,1)
    Report=$taskOutput
}
