$ErrorActionPreference = 'Stop'

Write-Host 'Building ClipVault 0.1.5 Alpha for Windows x64...' -ForegroundColor Cyan
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The .NET 8 SDK is required. Install it from https://dotnet.microsoft.com/download/dotnet/8.0 and run this script again.'
}

$outputPath = Join-Path $PSScriptRoot 'Build'
New-Item -ItemType Directory -Force -Path $outputPath | Out-Null
dotnet publish "$PSScriptRoot\ClipVault.csproj" -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true -o $outputPath

Write-Host "`nFinished. Your app is here: $outputPath\ClipVault.exe" -ForegroundColor Green
Start-Process explorer.exe $outputPath
