param(
    [ValidateSet('Author','Build','Check')][string]$Task='Build',
    [string]$UnityEditor='G:\Unity Editors\Editor\6000.3.5f2\Editor\Unity.exe'
)
$ErrorActionPreference='Stop'
$taskRoot=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$taskName=Split-Path -Leaf $taskRoot
$taskScratch=[IO.Path]::GetFullPath((Join-Path $taskRoot '../tmp'))
$taskLogs=Join-Path $taskScratch 'build-logs'
New-Item -ItemType Directory -Path $taskLogs -Force | Out-Null
$env:SKYSUITE_SCRATCH=$taskLogs
$taskLog=Join-Path $taskLogs ($taskName+'-'+$Task.ToLowerInvariant()+'.log')
if($Task -eq 'Check') {
    $taskExecutable=Join-Path $taskRoot ('Builds/Windows/'+$taskName+'.exe')
    $taskArguments=@('--desktop','--basic-check','-batchmode','-force-d3d11','-logFile',('"'+$taskLog+'"'))
} else {
    $taskExecutable=$UnityEditor
    $taskClass=if($taskName -eq 'Cloudreach'){'Cloudreach.Experience.Editor.CloudreachExperienceBuild'}else{$taskName+'.Editor.'+$taskName+'Build'}
    $taskMethod=if($Task -eq 'Author'){'CreateScene'}else{'BuildWindows'}
    $taskArguments=@('-batchmode','-nographics','-projectPath',('"'+$taskRoot+'"'),'-executeMethod',($taskClass+'.'+$taskMethod),'-quit','-logFile',('"'+$taskLog+'"'))
}
$taskProcess=Start-Process -FilePath $taskExecutable -ArgumentList $taskArguments -WorkingDirectory $taskRoot -WindowStyle Hidden -PassThru
$taskProcess.WaitForExit()
Write-Output "$taskName $Task exited $($taskProcess.ExitCode). Log: $taskLog"
exit $taskProcess.ExitCode
