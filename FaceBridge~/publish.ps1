# Builds dist/BoxchatFaceBridge.exe: one file, the .NET runtime inside, nothing to install.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish src/BoxchatFaceBridge -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:PublishTrimmed=true -p:DebugType=none -o dist
Get-Item dist/BoxchatFaceBridge.exe | Select-Object Name, Length
