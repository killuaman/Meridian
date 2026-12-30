param([switch]$Installer)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
function Run-Dotnet { & dotnet @args; if ($LASTEXITCODE -ne 0) { throw 'dotnet command failed' } }
Run-Dotnet restore Meridian.slnx
Run-Dotnet build Meridian.slnx -c Release --no-restore
Run-Dotnet run --project tests/Meridian.Tests -c Release --no-build
Run-Dotnet run --project tests/WindowsChecks -c Release
Run-Dotnet publish src/Meridian.Desktop -c Release -r win-x64 --self-contained true -o artifacts/app '-p:PublishSingleFile=false'
Run-Dotnet publish src/Meridian.NativeHost -c Release -r win-x64 --self-contained true -o artifacts/app '-p:PublishSingleFile=false'
Copy-Item scripts/Register-NativeHost.ps1 artifacts/app/
Compress-Archive -Path extension/* -DestinationPath artifacts/Meridian-Chrome-0.4.0.zip -Force
if ($Installer) {
  $compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
  if (!(Test-Path $compiler)) { throw 'Install Inno Setup 6 first.' }
  & $compiler installer/Meridian.iss
  if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
}
