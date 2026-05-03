@echo off
REM Intune Packager Build Script
REM Run this from the solution directory

echo ========================================
echo  Intune Packager Build Script
echo ========================================
echo.

dotnet --version >nul 2>&1
if errorlevel 1 (
    echo ERROR: .NET SDK not found. Please install .NET 8.0 SDK.
    echo Download from: https://dotnet.microsoft.com/download/dotnet/8.0
    pause
    exit /b 1
)

echo [1/4] Restoring NuGet packages...
dotnet restore IntunePackager.sln
if errorlevel 1 (
    echo ERROR: Package restore failed.
    pause
    exit /b 1
)

echo.
echo [2/4] Building solution...
dotnet build IntunePackager.sln -c Release --no-restore
if errorlevel 1 (
    echo ERROR: Build failed.
    pause
    exit /b 1
)

echo.
echo [3/4] Running tests...
dotnet test src/IntunePackager.Tests/IntunePackager.Tests.csproj -c Release --no-build
if errorlevel 1 (
    echo ERROR: Tests failed. Aborting publish.
    pause
    exit /b 1
)

echo.
echo [4/5] Publishing application...
if not exist "publish" mkdir publish
dotnet publish src/IntunePackager.UI/IntunePackager.UI.csproj -c Release -r win-x64 --self-contained -o ./publish
if errorlevel 1 (
    echo ERROR: Publish failed.
    pause
    exit /b 1
)

echo.
echo [5/5] Creating desktop shortcut...
set "EXE_PATH=%CD%\publish\IntunePackager.exe"
if not exist "%EXE_PATH%" (
    echo WARNING: %EXE_PATH% not found. Skipping shortcut creation.
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -Command ^
        "$desktop = [Environment]::GetFolderPath('Desktop');" ^
        "$lnk = Join-Path $desktop 'Intune Packager.lnk';" ^
        "$shell = New-Object -ComObject WScript.Shell;" ^
        "$s = $shell.CreateShortcut($lnk);" ^
        "$s.TargetPath = '%EXE_PATH%';" ^
        "$s.WorkingDirectory = '%CD%\publish';" ^
        "$s.IconLocation = '%EXE_PATH%,0';" ^
        "$s.Description = 'Build Win32 packages for Microsoft Intune';" ^
        "$s.Save();" ^
        "Write-Host ('Shortcut created: ' + $lnk)"
    if errorlevel 1 (
        echo WARNING: Desktop shortcut creation failed (non-fatal^).
    )
)

echo.
echo ========================================
echo  Build completed successfully!
echo ========================================
echo.
echo Output location: %CD%\publish
echo Desktop shortcut: %USERPROFILE%\Desktop\Intune Packager.lnk
echo.
echo IntuneWinAppUtil.exe will be auto-downloaded on first launch
echo (or place manually in publish\Resources\ if you prefer).
echo.
pause
