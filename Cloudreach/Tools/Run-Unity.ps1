param(
    [ValidateSet('Tests', 'Scene', 'Smoke', 'Build', 'UpgradeStream')]
    [string]$Task = 'Tests',
    [string]$UnityEditor = 'G:\Unity Editors\Editor\6000.3.5f2\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'
$taskProject = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not (Test-Path -LiteralPath $UnityEditor -PathType Leaf)) {
    throw "Unity Editor not found. Supply -UnityEditor with the path to Unity 6000.3.5f2."
}
$taskLogDirectory = Join-Path $taskProject 'Logs'
$taskResultDirectory = Join-Path $taskProject 'TestResults'
New-Item -ItemType Directory -Path $taskLogDirectory, $taskResultDirectory -Force | Out-Null
$taskLog = Join-Path $taskLogDirectory (('command-' + $Task.ToLowerInvariant()) + '.log')
$taskArguments = @('-batchmode', '-projectPath', ('"' + $taskProject + '"'), '-logFile', ('"' + $taskLog + '"'))
switch ($Task) {
    'Tests' {
        $taskArguments += @('-nographics', '-runTests', '-testPlatform', 'EditMode', '-testFilter', 'Cloudreach.Tests', '-testResults', ('"' + (Join-Path $taskResultDirectory 'editmode.xml') + '"'))
    }
    'Scene' { $taskArguments += @('-nographics', '-executeMethod', 'Cloudreach.Editor.CloudreachVerification.RebuildAndInspect', '-quit') }
    'UpgradeStream' { $taskArguments += @('-nographics', '-executeMethod', 'Cloudreach.Editor.CloudreachVerification.UpgradeCloudStream', '-quit') }
    'Build' { $taskArguments += @('-nographics', '-executeMethod', 'Cloudreach.Editor.CloudreachBuild.BuildWindows', '-quit') }
    'Smoke' { $taskArguments += @('-force-d3d11', '-executeMethod', 'Cloudreach.Editor.CloudreachVerification.RunSmoke', '--desktop', '--cloudreach-smoke') }
}

$taskProcess = Start-Process -FilePath $UnityEditor -ArgumentList $taskArguments -WorkingDirectory $taskProject -WindowStyle Hidden -PassThru
$taskProcess.WaitForExit()
Write-Output "Unity $Task finished with exit code $($taskProcess.ExitCode). Log: $taskLog"
exit $taskProcess.ExitCode
