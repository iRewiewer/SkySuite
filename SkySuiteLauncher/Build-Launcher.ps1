param([switch]$CaptureUi,[switch]$FontStress,[string]$OutputDirectory)
$ErrorActionPreference='Stop'
$taskRoot=$PSScriptRoot
$taskDist=if($OutputDirectory){[IO.Path]::GetFullPath((Join-Path $taskRoot $OutputDirectory))}else{Join-Path $taskRoot 'dist'}
$taskRunning=@(Get-Process -Name 'SkySuite Launcher' -ErrorAction SilentlyContinue)
function Test-LauncherOutputLocked([string]$TaskDirectory){
    $taskFile=Join-Path $TaskDirectory 'SkySuite Launcher.exe'
    if(-not(Test-Path -LiteralPath $taskFile)){return $false}
    try{
        # Check exclusive write access without changing any file bytes. A restricted
        # process inventory may not reveal a launcher's existing normal-user process.
        $taskProbe=[IO.File]::Open($taskFile,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::Read)
        $taskProbe.Dispose()
        return $false
    }catch [IO.IOException]{return $true}catch [UnauthorizedAccessException]{return $true}
}
if(((-not $OutputDirectory) -and $taskRunning.Count -gt 0) -or (Test-LauncherOutputLocked $taskDist)){
    # Never replace or close a launcher that the user is currently operating.
    $taskDist=Join-Path $taskRoot 'dist-next'
    $taskNextExecutable=Join-Path $taskDist 'SkySuite Launcher.exe'
    if((Test-LauncherOutputLocked $taskDist) -or ($taskRunning | Where-Object {-not $_.Path -or $_.Path -ieq $taskNextExecutable})){
        $taskDist=Join-Path $taskRoot ('dist-next-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
    }
    Write-Output "A launcher is running or its output is locked. Publishing separately to $taskDist"
}
& dotnet publish (Join-Path $taskRoot 'SkySuiteLauncher.csproj') -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=10.0.12 -p:NuGetAudit=false --ignore-failed-sources -o $taskDist
if($LASTEXITCODE -ne 0){throw 'Launcher publish failed.'}
$taskExecutable=Join-Path $taskDist 'SkySuite Launcher.exe'
$taskTest=Start-Process -FilePath $taskExecutable -ArgumentList '--self-test' -WorkingDirectory $taskRoot -WindowStyle Hidden -PassThru -Wait
if($taskTest.ExitCode -ne 0){throw "Launcher self-tests failed. See $taskDist\self-test-results.json"}
$taskUiTest=Start-Process -FilePath $taskExecutable -ArgumentList '--self-test-ui' -WorkingDirectory $taskRoot -WindowStyle Hidden -PassThru -Wait
if($taskUiTest.ExitCode -ne 0){throw "Launcher UI tests failed. See $taskDist\ui-test-results.json"}
if($CaptureUi){
    $taskCapture=Join-Path $taskRoot 'launcher-preview.png'
    $taskPreview=Start-Process -FilePath $taskExecutable -ArgumentList @('--capture-ui',('"'+$taskCapture+'"'),'--capture-game','Cloudreach') -WorkingDirectory $taskRoot -WindowStyle Hidden -PassThru -Wait
    if($taskPreview.ExitCode -ne 0 -or -not(Test-Path -LiteralPath $taskCapture)){throw 'Launcher preview capture failed.'}
    $taskSkywardCapture=Join-Path $taskRoot 'launcher-preview-skyward.png'
    $taskSkywardPreview=Start-Process -FilePath $taskExecutable -ArgumentList @('--capture-ui',('"'+$taskSkywardCapture+'"'),'--capture-game','Skyward') -WorkingDirectory $taskRoot -WindowStyle Hidden -PassThru -Wait
    if($taskSkywardPreview.ExitCode -ne 0 -or -not(Test-Path -LiteralPath $taskSkywardCapture)){throw 'Skyward launcher preview capture failed.'}
}
if($FontStress){
    foreach($taskScale in @('1.25','1.5','2')){
        $taskScaleName=([double]::Parse($taskScale,[Globalization.CultureInfo]::InvariantCulture)*100).ToString('0')
        $taskStressCapture=Join-Path $taskRoot ('launcher-font'+$taskScaleName+'-final.png')
        $taskStressProbe=Start-Process -FilePath $taskExecutable -ArgumentList @('--capture-ui',('"'+$taskStressCapture+'"'),'--capture-game','Cloudreach','--capture-font-scale',$taskScale) -WorkingDirectory $taskRoot -WindowStyle Hidden -PassThru -Wait
        if($taskStressProbe.ExitCode -ne 0){throw "Font stress layout check failed: $taskStressCapture.json"}
    }
    $taskMinimumCapture=Join-Path $taskRoot 'launcher-minimum-final.png'
    $taskMinimumProbe=Start-Process -FilePath $taskExecutable -ArgumentList @('--capture-ui',('"'+$taskMinimumCapture+'"'),'--capture-game','Cloudreach','--capture-minimum') -WorkingDirectory $taskRoot -WindowStyle Hidden -PassThru -Wait
    if($taskMinimumProbe.ExitCode -ne 0){throw "Minimum window layout check failed: $taskMinimumCapture.json"}
}
Write-Output "Launcher ready: $taskExecutable"
