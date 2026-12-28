param([Parameter(Mandatory=$true)][string]$DeviceIp,[string]$PythonPath,[switch]$EnableRegionalFeeds)
$ErrorActionPreference='Stop'
$a=$null
if(![Net.IPAddress]::TryParse($DeviceIp,[ref]$a) -or $a.AddressFamily-ne[Net.Sockets.AddressFamily]::InterNetwork -or $a.ToString()-cne$DeviceIp){throw 'Enter the exact private IPv4 shown on the device.'}
$b=$a.GetAddressBytes()
if(!(($b[0]-eq10)-or($b[0]-eq192-and$b[1]-eq168)-or($b[0]-eq172-and$b[1]-ge16-and$b[1]-le31))-or$b[3]-in 0,255){throw 'Use a private unicast IPv4, not an internet or broadcast address.'}
if($PythonPath -and !(Test-Path -LiteralPath $PythonPath -PathType Leaf)){throw 'Python executable not found.'}
$p=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'KTouchManager'
# Do not send an existing scoped pairing credential to a different address.
$old=Join-Path $p 'device-ip.txt'
$hasPairing=(Test-Path -LiteralPath (Join-Path $p 'paired-manager.dpapi')) -or (Test-Path -LiteralPath (Join-Path $p 'paired-usage.dpapi'))
if($hasPairing -and (!(Test-Path -LiteralPath $old) -or (Get-Content -LiteralPath $old -Raw).Trim() -cne $DeviceIp)){throw 'Existing pairing belongs to the configured address. Use a fresh local profile and physical re-pairing before changing it; existing files are untouched.'}
New-Item -ItemType Directory -Path $p -Force|Out-Null
$DeviceIp|Set-Content -LiteralPath (Join-Path $p 'device-ip.txt') -Encoding ASCII
if($PythonPath){(Resolve-Path -LiteralPath $PythonPath).Path|Set-Content -LiteralPath (Join-Path $p 'python-path.txt') -Encoding UTF8}
$(if($EnableRegionalFeeds){'enabled'}else{'disabled'})|Set-Content -LiteralPath (Join-Path $p 'regional-feeds.txt') -Encoding ASCII
Write-Output 'Local options saved outside the repository. Restart Manager. No device contacted or pairing changed.'