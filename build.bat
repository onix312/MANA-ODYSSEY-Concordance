@echo off
setlocal EnableExtensions

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"
set "CSPROJ=%ROOT_DIR%\Source\ManaOdysseyConcordance\ManaOdysseyConcordance.csproj"

echo === MANA ODYSSEY: Concordance build ===
echo Root: %ROOT_DIR%
echo.

where dotnet >nul 2>nul
if %errorlevel% neq 0 goto :no_dotnet
if not exist "%CSPROJ%" goto :no_csproj

REM Auto-detect RimWorld if not passed via environment variable
if not defined RIMWORLD_PATH (
  for %%P in (
    "C:\Program Files (x86)\Steam\steamapps\common\RimWorld"
    "C:\Program Files\Steam\steamapps\common\RimWorld"
    "D:\SteamLibrary\steamapps\common\RimWorld"
    "D:\Steam\steamapps\common\RimWorld"
    "E:\SteamLibrary\steamapps\common\RimWorld"
  ) do (
    if not defined RIMWORLD_PATH if exist "%%~P\RimWorldWin64_Data\Managed\Assembly-CSharp.dll" set "RIMWORLD_PATH=%%~P"
  )
)

REM Auto-detect MANA ODYSSEY (Mods / Workshop / sibling folder)
if not defined MANA_ODYSSEY_PATH (
  for %%W in (
    "C:\Program Files (x86)\Steam\steamapps\workshop\content\294100"
    "C:\Program Files\Steam\steamapps\workshop\content\294100"
    "D:\SteamLibrary\steamapps\workshop\content\294100"
    "D:\Steam\steamapps\workshop\content\294100"
    "E:\SteamLibrary\steamapps\workshop\content\294100"
  ) do (
    if not defined MANA_ODYSSEY_PATH if exist "%%~W\3846855664\Assemblies\AManaOdyssey.dll" set "MANA_ODYSSEY_PATH=%%~W\3846855664"
  )
)
if not defined MANA_ODYSSEY_PATH (
  for %%M in (
    "%RIMWORLD_PATH%\Mods"
    "D:\SteamLibrary\steamapps\common\RimWorld\Mods"
    "%ROOT_DIR%\.."
  ) do (
    if not defined MANA_ODYSSEY_PATH if exist "%%~M" (
      for /d %%D in ("%%~M\*") do (
        if not defined MANA_ODYSSEY_PATH if exist "%%~fD\Assemblies\AManaOdyssey.dll" set "MANA_ODYSSEY_PATH=%%~fD"
      )
    )
  )
)

if defined MANA_ODYSSEY_PATH goto :has_mo
if exist "%ROOT_DIR%\Libs\AManaOdyssey.dll" goto :has_libs
goto :no_mo

:has_mo
echo MANA ODYSSEY: %MANA_ODYSSEY_PATH%
if defined RIMWORLD_PATH (
  echo RimWorld:     %RIMWORLD_PATH%
  dotnet build "%CSPROJ%" -c Release -p:RimWorldPath="%RIMWORLD_PATH%" -p:ManaOdysseyPath="%MANA_ODYSSEY_PATH%"
) else (
  echo RimWorld DLLs not found locally - using Krafs.Rimworld.Ref 1.6 from NuGet...
  dotnet build "%CSPROJ%" -c Release -p:ManaOdysseyPath="%MANA_ODYSSEY_PATH%"
)
goto :done

:has_libs
echo MANA ODYSSEY: %ROOT_DIR%\Libs\AManaOdyssey.dll
if defined RIMWORLD_PATH (
  echo RimWorld:     %RIMWORLD_PATH%
  dotnet build "%CSPROJ%" -c Release -p:RimWorldPath="%RIMWORLD_PATH%"
) else (
  echo RimWorld DLLs not found locally - using Krafs.Rimworld.Ref 1.6 from NuGet...
  dotnet build "%CSPROJ%" -c Release
)
goto :done

:done
if %errorlevel% neq 0 goto :failed
echo.
echo OK! Built: %ROOT_DIR%\Assemblies\ManaOdysseyConcordance.dll
echo.
pause
exit /b 0

:no_dotnet
echo ERROR: dotnet SDK not found! Install .NET 8.0 SDK from https://dotnet.microsoft.com/download/dotnet/8.0
echo.
pause
exit /b 1

:no_csproj
echo ERROR: Not found: %CSPROJ%
echo Put build.bat directly inside the mod folder (next to About and Source).
echo.
pause
exit /b 1

:no_mo
echo ERROR: AManaOdyssey.dll not found. Set MANA_ODYSSEY_PATH or place AManaOdyssey.dll in %ROOT_DIR%\Libs\
echo.
pause
exit /b 1

:failed
echo.
echo ERROR: dotnet build failed. Copy the text above and send it to me.
echo.
pause
exit /b 1
