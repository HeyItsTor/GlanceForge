# K-Touch Manager

Unofficial, local-only Windows management UI for independent Sim Lab K-Touch firmware. Reviewed Manager v015 and matching v014 firmware are the starting point. No vendor firmware images, stock graphical resources, firmware binaries, credentials, user configuration or logs are shipped. This is a source-only public-safe variant, not byte-identical to the reviewed installed Manager or firmware.

## Build on Windows
Requires Windows with .NET Framework 4.8 or newer, PowerShell and framework C# compiler. Run from this folder:

    powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-Manager.ps1

Outputs are created in a new ignored build folder. Build does not run, install or pair the app. Configure your own exact private IPv4 displayed on physical device:

    $ip = Read-Host 'Device IPv4 shown on the physical screen'
    $python = Read-Host 'Full path to your installed Python 3 executable (or blank)'
    .\Configure-Device.ps1 -DeviceIp $ip -PythonPath $python

Add -EnableRegionalFeeds only to opt into city-level weather, news, sky, earthquake and alert queries. Select the supported city in device preferences. All settings/DPAPI pairing files live in %LOCALAPPDATA%\KTouchManager, not the project. No default device IP configured. Pairing requires physical device authorization.

    .\build\KTouchManager.exe --manager

The optional --bridge mode reads local PC telemetry and sends selected data to the paired device. Never expose device HTTP interfaces to the public internet. Python 3 optional; unavailable sources labeled unavailable. The v014 city protocol has six publicly defined Central California city choices, not GPS/device location. Geographic host feeds disabled until explicitly enabled. Monitoring informational only.

## Device firmware
The manager targets the compatible independent Sim Lab firmware protocol. The optional firmware source and compiled firmware are not part of this public manager source. Obtain compatible firmware from an independently reviewed release; confirm exact hardware, partition layout, and OTA compatibility. Do not flash unreviewed software. This project does not provide a stock or custom firmware binary.

## Stock restoration and local recovery images
Stock restoration uses official public BTT releases, fetched in memory on explicit user action with reviewed model/version/fingerprint checks. Do not cache or redistribute vendor images. Stock-to-custom recovery only accepts known reviewed v009/v010/v011 images in %LOCALAPPDATA%\KTouchManager\CustomFirmware. Supply independently obtained matching KTouch-Manager-NNN-OTA.bin and KTouch-Manager-NNN-release.json pairs; known size, release marker, digest and image validation mandatory. Missing/mismatched images block transfer. Custom-to-custom updater can select local compatible application through existing release/OTA checks. Never bypass checks.

## Privacy and licensing
Use trusted LAN hardware, enter exact IPs manually, keep local settings, scoped pairing tokens, auth keys, API credentials, profile backups and logs out of commits. See THIRD_PARTY.md. Source is not yet assigned an open-source license; public visibility alone does not grant redistribution permission. Obtain project owner's selected license before external reuse or distribution of compiled releases.