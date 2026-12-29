param([string]$OutputDir)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
if(!$OutputDir){$OutputDir=Join-Path $root 'installer-build'}
$OutputDir=[IO.Path]::GetFullPath($OutputDir)
if(Test-Path -LiteralPath $OutputDir){throw 'Choose a new output directory; existing artifacts are not overwritten.'}
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc -PathType Leaf)){throw 'Windows .NET Framework C# compiler is required.'}
New-Item -ItemType Directory -Path $OutputDir|Out-Null
$manager=Join-Path $OutputDir 'manager'
& (Join-Path $root 'Build-Manager.ps1') -OutputDir $manager
if($LASTEXITCODE -ne 0 -or !(Test-Path (Join-Path $manager 'GlanceForgeManager.exe') -PathType Leaf)){throw 'Manager build failed.'}
$files=@('GlanceForgeManager.exe','Configure-Device.ps1','README.md','THIRD_PARTY.md','sample-config.example.txt','Host/PublicExtras.py','Host/PublicLocation012.py','Host/PublicWeather.py')
foreach($name in @('Configure-Device.ps1','README.md','THIRD_PARTY.md','sample-config.example.txt')){Copy-Item -LiteralPath (Join-Path $root $name) -Destination (Join-Path $manager $name)}
$lines=@('KTouchManager.Public.Windows')
$resources=@()
foreach($file in $files){$p=Join-Path $manager $file;$item=Get-Item -LiteralPath $p;$hash=(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant();$lines+=($file+'|'+$item.Length+'|'+$hash);$resources+=('/resource:'+$p+',ktouch.setup.'+$file.Replace('/','.'))}
$manifest=Join-Path $OutputDir 'payload.manifest'
[IO.File]::WriteAllLines($manifest,$lines,(New-Object Text.UTF8Encoding($false)))
$resources+=('/resource:'+$manifest+',ktouch.setup.manifest')
$exe=Join-Path $OutputDir 'GlanceForgeManagerSetup.exe'
$refs=@('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Security.dll')
$src=@(Get-ChildItem -LiteralPath (Join-Path $root 'Installer') -File -Filter '*.cs'|Sort-Object Name|Select-Object -ExpandProperty FullName)
$src+=@(Get-ChildItem -LiteralPath (Join-Path $root 'Shared') -File -Filter '*.cs'|Sort-Object Name|Select-Object -ExpandProperty FullName)
$icon=Join-Path $root 'Assets/GlanceForgeManager.ico'
if(!(Test-Path -LiteralPath $icon -PathType Leaf)){throw 'Original GlanceForge Manager icon missing.'}
$arguments=@('/nologo','/target:winexe','/optimize+','/langversion:5',"/out:$exe",('/win32icon:'+$icon),('/win32manifest:'+(Join-Path $root 'Installer/setup.manifest')))+@($refs|ForEach-Object{"/reference:$_"})+$resources+$src
& $csc @arguments
if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Setup build failed.'}
$hash=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  GlanceForgeManagerSetup.exe" | Set-Content -LiteralPath (Join-Path $OutputDir 'GlanceForgeManagerSetup.sha256') -Encoding ASCII
# Explicit compatibility artifact for pre-rename release checkers. Same exact setup bytes.
$compat=Join-Path $OutputDir 'legacy-updater-compat'
New-Item -ItemType Directory -Path $compat|Out-Null
$alias=Join-Path $compat 'KTouchManagerSetup.exe'
Copy-Item -LiteralPath $exe -Destination $alias
if((Get-FileHash -LiteralPath $alias -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash){throw 'Legacy release alias mismatch.'}
"$hash  KTouchManagerSetup.exe" | Set-Content -LiteralPath (Join-Path $compat 'KTouchManagerSetup.sha256') -Encoding ASCII
Write-Output "Unsigned public setup built: $exe (SHA256 $hash). Nothing launched or installed."
