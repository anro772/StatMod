@echo off
echo ========================================
echo StatMod - Build and Install Script
echo ========================================
echo.

REM Build the DLL
echo [1/2] Building StatMod.dll...
cd /d "%~dp0"
dotnet build --configuration Release
if errorlevel 1 (
    echo ERROR: Build failed!
    pause
    exit /b 1
)
echo Build successful!
echo.

REM Install to game folder
echo [2/2] Installing to game BepInEx plugins folder...
copy /Y "bin\Release\net6.0\StatMod.dll" "D:\SteamLibrary\steamapps\common\Megabonk\BepInEx\plugins\StatMod.dll"
echo Installed!
echo.

echo ========================================
echo DONE!
echo ========================================
echo.
echo StatMod has been built and installed.
echo Launch Megabonk and press F4 to open the stat modifier menu!
echo.
pause
