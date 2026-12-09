@echo off
setlocal
cd /d "%~dp0"
title ClipVault 0.1.5 - Build

 echo.
echo ========================================
echo          ClipVault 0.1.5 Alpha
echo           Windows x64 Builder
echo ========================================
echo.

where dotnet >nul 2>nul
if errorlevel 1 (
    echo [ERROR] .NET SDK was not found.
    echo.
    echo Install the .NET 8 SDK, then run this file again:
    echo https://dotnet.microsoft.com/download/dotnet/8.0
    echo.
    pause
    exit /b 1
)

echo Checking installed .NET SDKs...
dotnet --list-sdks
echo.

echo Publishing ClipVault into the easy-to-find Build folder...
echo This may take a few minutes on the first build.
echo.

if not exist "%~dp0Build" mkdir "%~dp0Build"
dotnet publish "ClipVault.csproj" -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true -o "%~dp0Build"
if errorlevel 1 (
    echo.
    echo [ERROR] Build failed. Scroll up to see the compiler or restore error.
    echo.
    pause
    exit /b 1
)

set "OUTPUT=%~dp0Build\ClipVault.exe"
if not exist "%OUTPUT%" (
    echo.
    echo [ERROR] Publish finished but ClipVault.exe was not found in the Build folder.
    echo.
    pause
    exit /b 1
)

echo.
echo ========================================
echo            BUILD SUCCESSFUL!
echo ========================================
echo.
echo Your application is here:
echo %OUTPUT%
echo.
echo Opening the Build folder now...
start "" "%~dp0Build"
echo.
choice /c YN /n /m "Launch ClipVault now? [Y/N] "
if errorlevel 2 goto :done
start "" "%OUTPUT%"

:done
echo.
pause
endlocal
