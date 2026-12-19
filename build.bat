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

echo === MANA ODYSSEY: Concordance build ===> "%LOG_FILE%"
echo Root: %ROOT_DIR%>> "%LOG_FILE%"

echo [1/5] Checking dotnet SDK...
echo [1/5] Checking dotnet SDK...>> "%LOG_FILE%"
where dotnet >nul 2>nul
if %errorlevel% neq 0 goto :no_dotnet
dotnet --version >> "%LOG_FILE%" 2>&1
if not exist "%CSPROJ%" goto :no_csproj

echo [2/5] Checking environment variables...
echo [2/5] Checking environment variables...>> "%LOG_FILE%"
if defined RIMWORLD_PATH call :strip_rw
if defined MANA_ODYSSEY_PATH call :strip_mo

echo [3/5] Searching for RimWorld...
echo [3/5] Searching for RimWorld...>> "%LOG_FILE%"
if not defined RIMWORLD_PATH call :check_rw "C:\Program Files (x86)\Steam\steamapps\common\RimWorld"
if not defined RIMWORLD_PATH call :check_rw "C:\Program Files\Steam\steamapps\common\RimWorld"
if not defined RIMWORLD_PATH call :check_rw "D:\SteamLibrary\steamapps\common\RimWorld"
if not defined RIMWORLD_PATH call :check_rw "D:\Steam\steamapps\common\RimWorld"
if not defined RIMWORLD_PATH call :check_rw "E:\SteamLibrary\steamapps\common\RimWorld"

echo [4/5] Searching for MANA ODYSSEY...
echo [4/5] Searching for MANA ODYSSEY...>> "%LOG_FILE%"
if not defined MANA_ODYSSEY_PATH call :check_mo_dir "D:\SteamLibrary\steamapps\workshop\content\294100\3846855664"
if not defined MANA_ODYSSEY_PATH call :check_mo_dir "C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\3846855664"
if not defined MANA_ODYSSEY_PATH call :check_mo_dir "C:\Program Files\Steam\steamapps\workshop\content\294100\3846855664"
if not defined MANA_ODYSSEY_PATH call :check_mo_dir "D:\Steam\steamapps\workshop\content\294100\3846855664"
if not defined MANA_ODYSSEY_PATH call :check_mo_dir "E:\SteamLibrary\steamapps\workshop\content\294100\3846855664"
if not defined MANA_ODYSSEY_PATH if defined RIMWORLD_PATH call :scan_dir "%RIMWORLD_PATH%\Mods"
if not defined MANA_ODYSSEY_PATH call :scan_dir "D:\SteamLibrary\steamapps\common\RimWorld\Mods"
if not defined MANA_ODYSSEY_PATH call :scan_dir "C:\Program Files (x86)\Steam\steamapps\common\RimWorld\Mods"
if not defined MANA_ODYSSEY_PATH call :scan_dir "%ROOT_DIR%\.."

if defined MANA_ODYSSEY_PATH goto :has_mo
if exist "%ROOT_DIR%\Libs\AManaOdyssey.dll" goto :has_libs
goto :no_mo

:has_mo
echo MANA ODYSSEY: %MANA_ODYSSEY_PATH%
echo MANA ODYSSEY: %MANA_ODYSSEY_PATH%>> "%LOG_FILE%"
if defined RIMWORLD_PATH goto :build_mo_local
goto :build_mo_nuget

:build_mo_local
echo RimWorld:     %RIMWORLD_PATH%
echo RimWorld: %RIMWORLD_PATH%>> "%LOG_FILE%"
echo [5/5] Building... please wait.
echo [5/5] dotnet build (local RimWorld + MANA ODYSSEY)>> "%LOG_FILE%"
dotnet build "%CSPROJ%" -c Release "-p:RimWorldPath=%RIMWORLD_PATH%" "-p:ManaOdysseyPath=%MANA_ODYSSEY_PATH%" >> "%LOG_FILE%" 2>&1
set "BUILD_EXIT=%errorlevel%"
goto :done

:build_mo_nuget
echo RimWorld DLLs not found locally - using Krafs.Rimworld.Ref 1.6 from NuGet...
echo RimWorld: Krafs.Rimworld.Ref 1.6 NuGet>> "%LOG_FILE%"
echo [5/5] Building... please wait.
echo [5/5] dotnet build (NuGet Rimworld.Ref + MANA ODYSSEY)>> "%LOG_FILE%"
dotnet build "%CSPROJ%" -c Release "-p:ManaOdysseyPath=%MANA_ODYSSEY_PATH%" >> "%LOG_FILE%" 2>&1
set "BUILD_EXIT=%errorlevel%"
goto :done

:has_libs
echo MANA ODYSSEY: %ROOT_DIR%\Libs\AManaOdyssey.dll
echo MANA ODYSSEY: %ROOT_DIR%\Libs\AManaOdyssey.dll>> "%LOG_FILE%"
if defined RIMWORLD_PATH goto :build_libs_local
goto :build_libs_nuget

:build_libs_local
echo RimWorld:     %RIMWORLD_PATH%
echo RimWorld: %RIMWORLD_PATH%>> "%LOG_FILE%"
echo [5/5] Building... please wait.
echo [5/5] dotnet build (local RimWorld + Libs)>> "%LOG_FILE%"
dotnet build "%CSPROJ%" -c Release "-p:RimWorldPath=%RIMWORLD_PATH%" >> "%LOG_FILE%" 2>&1
set "BUILD_EXIT=%errorlevel%"
goto :done

:build_libs_nuget
echo RimWorld DLLs not found locally - using Krafs.Rimworld.Ref 1.6 from NuGet...
echo RimWorld: Krafs.Rimworld.Ref 1.6 NuGet>> "%LOG_FILE%"
echo [5/5] Building... please wait.
echo [5/5] dotnet build (NuGet Rimworld.Ref + Libs)>> "%LOG_FILE%"
dotnet build "%CSPROJ%" -c Release >> "%LOG_FILE%" 2>&1
set "BUILD_EXIT=%errorlevel%"
goto :done

:strip_rw
if "%RIMWORLD_PATH:~-1%"=="\" set "RIMWORLD_PATH=%RIMWORLD_PATH:~0,-1%"
exit /b 0

:strip_mo
if "%MANA_ODYSSEY_PATH:~-1%"=="\" set "MANA_ODYSSEY_PATH=%MANA_ODYSSEY_PATH:~0,-1%"
exit /b 0

:check_rw
if defined RIMWORLD_PATH exit /b 0
if exist "%~1\RimWorldWin64_Data\Managed\Assembly-CSharp.dll" set "RIMWORLD_PATH=%~1"
exit /b 0

:check_mo_dir
if defined MANA_ODYSSEY_PATH exit /b 0
if exist "%~1\Assemblies\AManaOdyssey.dll" set "MANA_ODYSSEY_PATH=%~1"
exit /b 0

:scan_dir
if defined MANA_ODYSSEY_PATH exit /b 0
if not exist "%~1" exit /b 0
for /d %%D in ("%~1\*") do call :check_mo_dir "%%~fD"
exit /b 0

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
echo ERROR: dotnet SDK not found!>> "%LOG_FILE%"
echo.
pause
exit /b 1

:no_csproj
echo ERROR: Not found: %CSPROJ%
echo Put build.bat directly inside the mod folder (next to About and Source).
echo ERROR: Not found: %CSPROJ%>> "%LOG_FILE%"
echo.
pause
exit /b 1

:no_mo
echo ERROR: AManaOdyssey.dll not found. Set MANA_ODYSSEY_PATH or place AManaOdyssey.dll in %ROOT_DIR%\Libs\
echo ERROR: AManaOdyssey.dll not found.>> "%LOG_FILE%"
echo.
pause
exit /b 1

:failed
echo.
echo ERROR: dotnet build failed with exit code %BUILD_EXIT%.
echo Full log saved to: %LOG_FILE%
echo Open build_log.txt or send it to me.
echo.
pause
exit /b %BUILD_EXIT%
