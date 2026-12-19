@echo off
setlocal EnableExtensions

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"
set "CSPROJ=%ROOT_DIR%\Source\ManaOdysseyConcordance\ManaOdysseyConcordance.csproj"
set "LOG_FILE=%ROOT_DIR%\build_log.txt"

echo === MANA ODYSSEY: Concordance build ===
echo Root: %ROOT_DIR%
echo Log:  %LOG_FILE%
echo.

> "%LOG_FILE%" echo === MANA ODYSSEY: Concordance build ===
>> "%LOG_FILE%" echo Root: %ROOT_DIR%

where dotnet >nul 2>nul
if %errorlevel% neq 0 goto :no_dotnet
>> "%LOG_FILE%" dotnet --version
if not exist "%CSPROJ%" goto :no_csproj

REM Strip trailing backslashes from user-supplied env vars
if defined RIMWORLD_PATH if "%RIMWORLD_PATH:~-1%"=="\" set "RIMWORLD_PATH=%RIMWORLD_PATH:~0,-1%"
if defined MANA_ODYSSEY_PATH if "%MANA_ODYSSEY_PATH:~-1%"=="\" set "MANA_ODYSSEY_PATH=%MANA_ODYSSEY_PATH:~0,-1%"

REM Auto-detect RimWorld if not passed via environment variable
if defined RIMWORLD_PATH goto :detect_mo
for %%P in (
  "C:\Program Files (x86)\Steam\steamapps\common\RimWorld"
  "C:\Program Files\Steam\steamapps\common\RimWorld"
  "D:\SteamLibrary\steamapps\common\RimWorld"
  "D:\Steam\steamapps\common\RimWorld"
  "E:\SteamLibrary\steamapps\common\RimWorld"
) do (
  if not defined RIMWORLD_PATH if exist "%%~P\RimWorldWin64_Data\Managed\Assembly-CSharp.dll" set "RIMWORLD_PATH=%%~P"
)

:detect_mo
REM Auto-detect MANA ODYSSEY (Workshop / Mods / sibling folder)
if defined MANA_ODYSSEY_PATH goto :check_mo
for %%W in (
  "C:\Program Files (x86)\Steam\steamapps\workshop\content\294100"
  "C:\Program Files\Steam\steamapps\workshop\content\294100"
  "D:\SteamLibrary\steamapps\workshop\content\294100"
  "D:\Steam\steamapps\workshop\content\294100"
  "E:\SteamLibrary\steamapps\workshop\content\294100"
) do (
  if not defined MANA_ODYSSEY_PATH if exist "%%~W\3846855664\Assemblies\AManaOdyssey.dll" set "MANA_ODYSSEY_PATH=%%~W\3846855664"
)
if defined MANA_ODYSSEY_PATH goto :check_mo
if not defined RIMWORLD_PATH goto :detect_mo_static
if exist "%RIMWORLD_PATH%\Mods" for /d %%D in ("%RIMWORLD_PATH%\Mods\*") do (
  if not defined MANA_ODYSSEY_PATH if exist "%%~fD\Assemblies\AManaOdyssey.dll" set "MANA_ODYSSEY_PATH=%%~fD"
)

:detect_mo_static
if defined MANA_ODYSSEY_PATH goto :check_mo
for %%M in (
  "D:\SteamLibrary\steamapps\common\RimWorld\Mods"
  "C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods"
) do (
  if not defined MANA_ODYSSEY_PATH if exist "%%~M" (
    for /d %%D in ("%%~M\*") do (
      if not defined MANA_ODYSSEY_PATH if exist "%%~fD\Assemblies\AManaOdyssey.dll" set "MANA_ODYSSEY_PATH=%%~fD"
    )
  )
)
if defined MANA_ODYSSEY_PATH goto :check_mo
for /d %%D in ("%ROOT_DIR%\..\*") do (
  if not defined MANA_ODYSSEY_PATH if exist "%%~fD\Assemblies\AManaOdyssey.dll" set "MANA_ODYSSEY_PATH=%%~fD"
)

:check_mo
if defined MANA_ODYSSEY_PATH goto :has_mo
if exist "%ROOT_DIR%\Libs\AManaOdyssey.dll" goto :has_libs
goto :no_mo

:has_mo
echo MANA ODYSSEY: %MANA_ODYSSEY_PATH%
>> "%LOG_FILE%" echo MANA ODYSSEY: %MANA_ODYSSEY_PATH%
if defined RIMWORLD_PATH goto :build_mo_local
goto :build_mo_nuget

:build_mo_local
echo RimWorld:     %RIMWORLD_PATH%
>> "%LOG_FILE%" echo RimWorld: %RIMWORLD_PATH%
echo Building... please wait.
dotnet build "%CSPROJ%" -c Release "-p:RimWorldPath=%RIMWORLD_PATH%" "-p:ManaOdysseyPath=%MANA_ODYSSEY_PATH%" >> "%LOG_FILE%" 2>&1
set "BUILD_EXIT=%errorlevel%"
goto :done

:build_mo_nuget
echo RimWorld DLLs not found locally - using Krafs.Rimworld.Ref 1.6 from NuGet...
>> "%LOG_FILE%" echo RimWorld: Krafs.Rimworld.Ref 1.6 (NuGet)
echo Building... please wait.
dotnet build "%CSPROJ%" -c Release "-p:ManaOdysseyPath=%MANA_ODYSSEY_PATH%" >> "%LOG_FILE%" 2>&1
set "BUILD_EXIT=%errorlevel%"
goto :done

:has_libs
echo MANA ODYSSEY: %ROOT_DIR%\Libs\AManaOdyssey.dll
>> "%LOG_FILE%" echo MANA ODYSSEY: %ROOT_DIR%\Libs\AManaOdyssey.dll
if defined RIMWORLD_PATH goto :build_libs_local
goto :build_libs_nuget

:build_libs_local
echo RimWorld:     %RIMWORLD_PATH%
>> "%LOG_FILE%" echo RimWorld: %RIMWORLD_PATH%
echo Building... please wait.
dotnet build "%CSPROJ%" -c Release "-p:RimWorldPath=%RIMWORLD_PATH%" >> "%LOG_FILE%" 2>&1
set "BUILD_EXIT=%errorlevel%"
goto :done

:build_libs_nuget
echo RimWorld DLLs not found locally - using Krafs.Rimworld.Ref 1.6 from NuGet...
>> "%LOG_FILE%" echo RimWorld: Krafs.Rimworld.Ref 1.6 (NuGet)
echo Building... please wait.
dotnet build "%CSPROJ%" -c Release >> "%LOG_FILE%" 2>&1
set "BUILD_EXIT=%errorlevel%"
goto :done

:done
echo.
type "%LOG_FILE%"
if not "%BUILD_EXIT%"=="0" goto :failed
echo.
echo OK! Built: %ROOT_DIR%\Assemblies\ManaOdysseyConcordance.dll
echo Log saved: %LOG_FILE%
echo.
pause
exit /b 0

:no_dotnet
echo ERROR: dotnet SDK not found! Install .NET 8.0 SDK from https://dotnet.microsoft.com/download/dotnet/8.0
>> "%LOG_FILE%" echo ERROR: dotnet SDK not found!
echo.
pause
exit /b 1

:no_csproj
echo ERROR: Not found: %CSPROJ%
echo Put build.bat directly inside the mod folder (next to About and Source).
>> "%LOG_FILE%" echo ERROR: Not found: %CSPROJ%
echo.
pause
exit /b 1

:no_mo
echo ERROR: AManaOdyssey.dll not found. Set MANA_ODYSSEY_PATH or place AManaOdyssey.dll in %ROOT_DIR%\Libs\
>> "%LOG_FILE%" echo ERROR: AManaOdyssey.dll not found.
echo.
pause
exit /b 1

:failed
echo.
echo ERROR: dotnet build failed (exit code %BUILD_EXIT%).
echo Full log saved to: %LOG_FILE%
echo Open build_log.txt or send it to me.
echo.
pause
exit /b %BUILD_EXIT%
