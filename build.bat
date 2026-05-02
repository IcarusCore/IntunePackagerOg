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
echo [4/4] Publishing application...
if not exist "publish" mkdir publish
dotnet publish src/IntunePackager.UI/IntunePackager.UI.csproj -c Release -r win-x64 --self-contained -o ./publish
if errorlevel 1 (
    echo ERROR: Publish failed.
    pause
    exit /b 1
)

echo.
echo ========================================
echo  Build completed successfully!
echo ========================================
echo.
echo Output location: %CD%\publish
echo.
echo IntuneWinAppUtil.exe will be auto-downloaded on first launch
echo (or place manually in publish\Resources\ if you prefer).
echo.
pause
