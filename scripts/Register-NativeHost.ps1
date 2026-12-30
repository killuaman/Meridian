param(
  [Parameter(Mandatory=$true)][ValidatePattern('^[a-p]{32}$')][string]$ExtensionId,
  [string]$InstallDirectory = "$env:LOCALAPPDATA\Programs\Meridian"
)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $InstallDirectory 'Meridian.NativeHost.exe'
if (!(Test-Path $exe)) { throw "Native host not found in $InstallDirectory. Build or install Meridian first." }
$manifest = Join-Path $InstallDirectory 'native-host.json'
@{ name='org.meridian.downloads'; description='Meridian download bridge'; path=$exe; type='stdio'; allowed_origins=@("chrome-extension://$ExtensionId/") } | ConvertTo-Json | Set-Content -Encoding UTF8 $manifest
$key = 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\org.meridian.downloads'
New-Item -Path $key -Force | Out-Null
Set-Item -Path $key -Value $manifest
Write-Host 'Chrome native messaging registered for this Windows user.'
