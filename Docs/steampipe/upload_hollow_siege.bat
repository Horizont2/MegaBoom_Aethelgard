@echo off
rem Uploads Hollow Siege to Steam.
rem Lives in ContentBuilder\ (next to the "builder", "content", "scripts" folders).
cd /d "%~dp0"
set /p STEAMUSER=Steam login (the account that owns the Steamworks partner access): 
builder\steamcmd.exe +login %STEAMUSER% +run_app_build "%~dp0scripts\app_build_5795680.vdf" +quit
echo.
echo Done. Check the result on the Steamworks site: SteamPipe ^> Builds.
pause
