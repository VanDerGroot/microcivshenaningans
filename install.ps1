param(
    [string]$InstallDir = "$env:LOCALAPPDATA\Programs\mcivs"
)

$ErrorActionPreference = 'Stop'
$AppDir = $PSScriptRoot

& dotnet publish (Join-Path $AppDir 'MicroCivShenanigans.csproj') -c Release -o $InstallDir --nologo -p:AssemblyName=mcivs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Installed to $InstallDir"
Write-Host "Add that folder to PATH, then run mcivs"
