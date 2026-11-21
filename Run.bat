@echo off
setlocal DisableDelayedExpansion
set "launcherDir=%~dp0SkySuiteLauncher\dist"
set "launcherExe=%launcherDir%\SkySuite Launcher.exe"

if not exist "%launcherExe%" (
    echo Missing launcher executable at "%launcherExe%".
    echo Run "%~dp0SkySuiteLauncher\Build-Launcher.ps1" in PowerShell first.
    pause
    exit /b 1
)

start "" /D "%launcherDir%" "%launcherExe%" %*
