param([string]$OutputDir)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
if(!$OutputDir){$OutputDir=Join-Path $root 'build'}
$OutputDir=[IO.Path]::GetFullPath($OutputDir)
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc -PathType Leaf)){throw 'Windows .NET Framework C# compiler is required.'}
if(Test-Path -LiteralPath $OutputDir){throw 'Choose a new output directory; existing artifacts are not overwritten.'}
New-Item -ItemType Directory -Path $OutputDir|Out-Null
$files=@(Get-ChildItem -LiteralPath (Join-Path $root 'Companion') -File -Filter '*.cs'|Sort-Object Name|Select-Object -ExpandProperty FullName)
$files+=@(Get-ChildItem -LiteralPath (Join-Path $root 'Shared') -File -Filter '*.cs'|Sort-Object Name|Select-Object -ExpandProperty FullName)
$refs=@('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Management.dll','System.Security.dll','System.Web.Extensions.dll','System.Xml.dll','System.Data.dll')
$exe=Join-Path $OutputDir 'GlanceForgeManager.exe'
$icon=Join-Path $root 'Assets/GlanceForgeManager.ico'
if(!(Test-Path -LiteralPath $icon -PathType Leaf)){throw 'Original GlanceForge Manager icon missing.'}
$arguments=@('/nologo','/target:winexe','/optimize+','/langversion:5',"/out:$exe",('/win32icon:'+$icon),('/win32manifest:'+(Join-Path $root 'Companion\app.manifest')))+@($refs|ForEach-Object{"/reference:$_"})+$files
$fontNames=@('font-0-classic.png','font-1-soft-pixel.png','font-2-compact.png','font-3-serif.png')
$fontHashes=@('796113E8309B32D999B430518A42DC70981274A81BAC83B896683ED4607F0EB6','6B79F02D26A277FE08C4D9525BEAA56C12708530C7A9B3F1CDA469A692FA223F','061CCF390EAB5A11C4EC8EDE0651CE510B6F09CC641B28CB6DC67E7533DA4260','3B369AE890A35026115F7BE2139FEC3DE0EC8C7FDA5D294C8DEB2FD0E5FBF00B')
for($i=0;$i -lt 4;$i++){$img=Join-Path (Join-Path $root 'Assets/FontSamples') $fontNames[$i];if(!(Test-Path -LiteralPath $img -PathType Leaf)-or(Get-FileHash -LiteralPath $img).Hash -ne $fontHashes[$i]){throw 'Verified native font sample missing or changed.'};$arguments+=('/resource:'+$img+',gf.font.'+$i+'.png')}
& $csc @arguments
if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Build failed.'}
New-Item -ItemType Directory -Path (Join-Path $OutputDir 'Host')|Out-Null
Get-ChildItem -LiteralPath (Join-Path $root 'Host') -File -Filter '*.py'|Copy-Item -Destination (Join-Path $OutputDir 'Host')
Write-Output "Manager built at $exe. Nothing launched or installed."