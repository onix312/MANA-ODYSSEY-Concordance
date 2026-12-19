@echo off
setlocal

REM Build script for MANA ODYSSEY: Concordance (Windows)
REM Optional environment variables:
REM   RIMWORLD_PATH=C:\Program Files (x86)\Steam\steamapps\common\RimWorld
REM   MANA_ODYSSEY_PATH=C:\Program Files (x86)\Steam\steamapps\workshop\content\294100\3846855664

set "ROOT_DIR=%~dp0"
set "CSPROJ=%ROOT_DIR%Source\ManaOdysseyConcordance\ManaOdysseyConcordance.csproj"
set "ARGS=-c Release"

if not "%RIMWORLD_PATH%"=="" set "ARGS=%ARGS% -p:RimWorldPath=%RIMWORLD_PATH%"
if not "%MANA_ODYSSEY_PATH%"=="" set "ARGS=%ARGS% -p:ManaOdysseyPath=%MANA_ODYSSEY_PATH%"

echo Building ManaOdysseyConcordance.dll...
dotnet build "%CSPROJ%" %ARGS%
if errorlevel 1 (
    echo Build failed! Make sure .NET SDK is installed and MANA_ODYSSEY_PATH points to the MANA ODYSSEY folder.
    exit /b 1
)
echo Done: %ROOT_DIR%Assemblies\ManaOdysseyConcordance.dll
