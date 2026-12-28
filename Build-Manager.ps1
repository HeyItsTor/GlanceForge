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
$exe=Join-Path $OutputDir 'KTouchManager.exe'
$icon=Join-Path $root 'Assets/KTouchManager.ico'
if(!(Test-Path -LiteralPath $icon -PathType Leaf)){throw 'Original GlanceForge Manager icon missing.'}
$arguments=@('/nologo','/target:winexe','/optimize+','/langversion:5',"/out:$exe",('/win32icon:'+$icon),('/win32manifest:'+(Join-Path $root 'Companion\app.manifest')))+@($refs|ForEach-Object{"/reference:$_"})+$files
& $csc @arguments
if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Build failed.'}
New-Item -ItemType Directory -Path (Join-Path $OutputDir 'Host')|Out-Null
Get-ChildItem -LiteralPath (Join-Path $root 'Host') -File -Filter '*.py'|Copy-Item -Destination (Join-Path $OutputDir 'Host')
Write-Output "Manager built at $exe. Nothing launched or installed."