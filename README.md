# K-Touch Manager

<img src="Assets/KTouchManager.png" alt="Original cartoon K-Touch Manager icon" width="100">

An unofficial local-only Windows companion for compatible independent Sim Lab firmware on the 5-inch BIGTREETECH K-Touch and Panda Touch. Manage the dashboard, reorder or enable apps, configure local feeds, inspect storage and firmware, and use guarded recovery tools. It is not a printer controller and does not connect directly to ChatGPT.

This is the public-safe Manager v016 source variant. It is deliberately separate from private device configurations, vendor assets, compiled custom firmware and existing installations. No stock or custom firmware images, passwords, pairing tokens or personal logs are included.

## Quick start

### 1. Install the Windows manager

Use **[Releases](https://github.com/HeyItsTor/KTouch-Manager/releases)** to get KTouchManagerSetup.exe and its matching KTouchManagerSetup.sha256 when a release is available. If no binary is published yet, use the source build below.

1. On Windows 10/11 x64, ensure .NET Framework 4.8 or newer is available.
2. Verify the SHA-256 before running the file. In PowerShell, from the download folder:

       Get-FileHash .\KTouchManagerSetup.exe -Algorithm SHA256
       Get-Content .\KTouchManagerSetup.sha256

   The values must match exactly. A checksum verifies file identity, not publisher identity.
3. Run the unsigned setup only from a source you trust. Windows may display a SmartScreen warning. Do not bypass a security warning for an unexpected or mismatched download.
4. Choose a dedicated writable folder (default: %LOCALAPPDATA%\Programs\KTouch Manager). Optionally create a Start Menu shortcut. No administrator account, automatic startup, network access, pairing or firmware update is required.
5. Launch from the optional Start Menu shortcut, or open PowerShell in the installed folder and use:

       .\KTouchManager.exe --manager

Upgrades verify the existing installer-owned and unmodified files first, retain a uniquely named sibling backup, and refuse unrelated/modified content. Close the Manager and bridge before upgrading. Uninstall through Windows Installed Apps, the cached KTouchManagerSetup.exe (select Uninstall), or the downloaded setup with the same folder selected. Program files and exact matching shortcuts are removed; separate local preferences and paired credentials remain. Older backups remain until you explicitly remove them. Setup will not adopt an unrelated/private installation.

### 2. Configure the exact device

Compatible custom firmware must already be installed to use dashboard and pairing features. The app does not configure stock dashboards. Read the exact private IPv4 address on the physical screen. PC and screen must share a trusted LAN.

Configure from the installed folder (or repository root when building from source):

    $ip = Read-Host 'Private IPv4 displayed on the device'
    $python = Read-Host 'Full path to an installed Python 3 executable, or blank'
    powershell -NoProfile -File .\Configure-Device.ps1 -DeviceIp $ip -PythonPath $python

If your PowerShell policy blocks the script, inspect the source and follow your organization's policy; do not disable protections globally. Add -EnableRegionalFeeds only if you explicitly want public regional weather, radar, earthquakes, sky, city news and alert queries. Six city-level Central California choices are included by the supported firmware; no GPS is collected. Python 3 is optional for selected public feeds and is not installed by setup. The adapters use the standard library. Unavailable data is labeled.

All config is kept under %LOCALAPPDATA%\KTouchManager, outside the app and repository. The default profile preserves previous settings; named device profiles have separate configuration, cache and Windows-protected pairing credentials. Use the Profiles button (or --profiles) to choose or create one. First-run setup can configure an exact device address, with no automatic pairing or firmware upload. Existing pairing is scoped to the saved IP; the config helper refuses to send that credential to a different device. Do not manually edit pairing files. Use a separate fresh local profile and physical re-pairing before changing device identity.

### 3. Connect and pair

1. Open Manager and select **Refresh device** to inspect health. Unavailable firmware or trial states will not be treated as accepted.
2. Open physical device **Settings > Network / Wi-Fi / OTA / Pairing**.
3. On the physical screen, open **Pair Manager**, then use **Network > Pair manager** in Windows with the displayed one-time access key. Manager pairing is used for dashboard configuration.
4. If you want the independent local data bridge, open the physical **Pair Local Bridge** window and pair separately through the app. Do not replace an existing bridge merely to refresh the manager.
5. Keep scoped tokens on the same Windows user account. Windows DPAPI protects stored tokens. Trusted-LAN HTTP transport is not encrypted; never port-forward these device interfaces to the internet.

### 4. Configure the dashboard and data sources

| Page | Function |
| --- | --- |
| Overview | Tech Command health and measurement summary, local draft tile preview, approved recovery selector and read-before-apply brightness slider. |
| Apps | Load paired catalog; enable/disable, drag/reorder or move rows, set supported refresh intervals and press Apply. |
| Firmware | Actual storage and OTA partition measurements; compatible local app manifest validation. |
| Network | Physical Wi-Fi guidance and separate Manager/Bridge pairing. |
| Restore / Flash | Guarded stock restoration or approved stock-to-custom recovery; never automatic. |
| Tools | Exact IP diagnostics, profile export/import drafts, release notes, recovery guide and explicit bridge controls. |
| Monitor | Optional local monitoring and per-source notifications; compatible firmware required for expanded pages. |

Choose among six desktop themes; existing theme choices are retained. Profiles contain local catalog configuration only, not credentials. Imported catalogs are drafts and must be explicitly applied. On compatible firmware the 16-page catalog includes Home Assistant, Printer Monitor and Weather Alerts, plus optional app rotation. New monitoring pages are disabled by default on the firmware. Physical brightness range 5–100% requires compatible firmware; zero is scheduled screen-off only. Older firmware presents its supported range instead.

For Home Assistant, enter your exact trusted local IPv4 origin, scoped access token and selected entity IDs. Read-only states can represent aquarium sensors, temperature, lights and similar data. For Klipper, configure existing Moonraker's local origin and optional API key. Printer Monitor is status-only; Bambu values require an already configured Home Assistant Bambu integration and selected entity IDs, not a standalone Bambu broker. Tokens stay in local encrypted storage. Never paste credentials into issues or profile exports. Weather alerts are informational, not an emergency warning service.

The local dashboard bridge is optional. It can be manually launched using the following command only after pairing and configuration:

    .\KTouchManager.exe --bridge

Use existing bridge status/refresh controls; do not create duplicate workers. If you intentionally enabled bridge startup, disable it and close the bridge before updating/uninstalling. Missing or stale observations are labeled; no fake quotas, sensor readings or printer statuses are generated.

## Firmware and safety

**The public manager does not ship firmware binaries.** Obtain compatible independent images only from a trusted, independently reviewed release. The 5-inch K-Touch and Panda Touch manuals specify the same ESP32-S3R8 class, 16MB flash, 8MB PSRAM and 800×480 display; the official K-Touch manual documents conversion to Panda Touch firmware. That is not proof that every board revision or partition layout is compatible. Inspect exact hardware and factory 4.5 MiB OTA layout before updating. Never use a generic ESP32 image, cross-device guess or unexplained partition erase.

- **Custom to custom:** select matching release JSON and app-only BIN. The manager checks manifest, board, size, release marker, digest and measured inactive-slot capacity. Physically enable OTA and use its one-time code. Confirm exact image and do not remove power. Verify actual new release and tap KEEP on the screen if trial is correct. HTTP acknowledgment alone is not proof of boot or acceptance.
- **Stock to custom:** the wizard accepts only reviewed stock K-Touch v1.1.0 or Panda Touch v1.0.8.1 web/model fingerprints and original compatible factory OTA layout. Three previously approved custom recovery releases: v011, v010 and v009. Supply matching independently obtained KTouch-Manager-NNN-OTA.bin and KTouch-Manager-NNN-release.json pairs in %LOCALAPPDATA%\KTouchManager\CustomFirmware. Known exact size, digest, image integrity and release marker are checked. Missing/mismatched images refuse upload. New optional device candidates are not bundled or automatically selected.
- **Restore stock:** choose the exact model and language. The wizard resolves official GitHub release assets and verifies matching app BIN and graphics IMG in memory, using the reviewed model-specific sequence; it never caches firmware images on disk. Physical confirmation is required. Updating may reset stock settings, remove custom features and require manual Wi-Fi reconnection before the reviewed graphics step. Do not retry ambiguous uploads blindly.

Read official recovery documentation for your model: [K-Touch](https://github.com/bigtreetech/docs/blob/master/docs/Klipper%20Touch.md) and [Panda Touch](https://github.com/bigtreetech/docs/blob/master/docs/Panda%20Touch.md). Physical flashing/support on every hardware revision and actual optional private sources are not verified by the public installer QA.

## Manager v016 features

- **Profiles:** separate local device identities and settings, with a first-run setup wizard. An already-paired profile cannot silently change its address. Use a new profile and pair it yourself at the physical screen.
- **Custom widgets:** edit up to three declarative app slots, each with five bounded text/data rows. On compatible firmware advertising catalog API 4 and widget API 1, the configured local dashboard can render these widgets without another firmware build. Existing older firmware remains usable but cannot display these new slots. No arbitrary code, downloaded plugins or arbitrary data-source URLs are supported; Home Assistant and Klipper rows reference only existing explicitly configured sources. The matching optional renderer firmware is not included in this public repository or installer.
- **Desktop release updates:** choose Stable or Beta, check explicitly, or opt into periodic checks in Release Updates. Both recurring checks and automatic installation are off initially. The Manager validates exact release metadata, asset size and SHA-256, and saves a reviewed setup only when requested. An unsigned release is manual-only; automatic execution requires an explicitly approved publisher certificate and valid Authenticode signature. No publisher certificate is currently pinned in this public source, so automatic installation is blocked. No screen firmware is updated by the desktop release checker.
- **Tray:** opt in to minimize-to-tray monitoring; no new automatic startup setting is enabled by default. Use the tray menu to restore or exit.
- **Diagnostics:** export redacted status only, without pairing tokens, passwords, local addresses, personal logs or file paths. Review any file before sharing it.
- **Recovery:** the stock-to-custom wizard displays why upload is blocked, expires stale checks, and requires newly verified stock identity, the exact supported official static web template (only its narrowly validated dynamic Wi-Fi list may vary), the full model-specific graphics fingerprint, exact local reviewed custom image, and explicit confirmation. Truncated or mismatched responses are refused. A device with an unknown fingerprint remains blocked even if its hardware is similar. Do not substitute a guessed release or bypass the checks.

## Build from source

Requires Windows x64, .NET Framework 4.8 or newer, existing framework C# compiler and PowerShell. No additional installer SDK is downloaded.

Clone or download this repository, inspect the source, then from the repository root:

    powershell -NoProfile -File .\Build-Manager.ps1
    powershell -NoProfile -File .\Build-Installer.ps1

Fresh outputs are written to ignored build/ and installer-build/ directories; scripts refuse to overwrite existing output. Use -OutputDir for a different new local folder. Setup embeds only the compiled public Manager, three public Python adapters, local setup helper, sample configuration and documentation, with exact payload integrity manifest. It does not embed code-signing secrets, device firmware, vendor graphics, Python runtime or .NET runtime. No build script starts or installs the program. The build recipe is repeatable; framework compiler timestamps may prevent bit-identical hashes on different build machines.

Release maintainers should publish the setup EXE and its generated SHA-256 together. Public-safe source is not byte-identical to any private installed manager/device firmware. It is unsigned unless a reviewed code-signing process is added.

## Privacy and licensing

Do not expose device HTTP ports to the internet. Keep paired tokens, LAN configuration, home automation credentials, profile backups, caches, logs and hardware identifiers out of commits or support posts. Working Now is a bounded independently supplied snapshot API, not a ChatGPT API connection. Optional firmware and automatic private activity publisher are not included here.

See [THIRD_PARTY.md](THIRD_PARTY.md) for upstream services and dependencies. This independent project is not affiliated with BIGTREETECH, Home Assistant or printer manufacturers. Public source visibility is not a blanket open-source license; obtain the project owner's chosen license before third-party redistribution or reuse.

## Support

If you find K-Touch Manager useful, consider supporting Tor on [Buy Me a Coffee](https://buymeacoffee.com/heyitstor). Support is voluntary.
