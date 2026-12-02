@echo off
rem Uploads Hollow Siege to Steam.
rem Lives in ContentBuilder\ (next to the "builder", "content", "scripts" folders).
rem
rem steamcmd refuses to run from a folder whose path has non-Latin letters
rem (a Cyrillic Windows user name, for example). Keep the SDK somewhere like
rem C:\SteamSDK\ instead of inside Downloads or Desktop.
cd /d "%~dp0"

powershell -NoProfile -Command "if ($PWD.Path -match '[^\x20-\x7E]') { exit 1 } else { exit 0 }"
if errorlevel 1 (
    echo.
    echo  This folder path contains non-Latin characters:
    echo    %CD%
    echo  steamcmd cannot run from here. Move the whole "sdk" folder to e.g. C:\SteamSDK\ and run this file again.
    echo.
    pause
    exit /b 1
)

set /p STEAMUSER=Steam login (the account that owns the Steamworks partner access): 
builder\steamcmd.exe +login %STEAMUSER% +run_app_build "%~dp0scripts\app_build_5795680.vdf" +quit
echo.
echo  If the lines above end with "Successfully finished AppID 5795680 build", the upload worked:
echo  open Steamworks - SteamPipe - Builds. Otherwise read the error above.
pause
