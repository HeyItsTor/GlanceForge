# GlanceForge Manager

<img src="Assets/GlanceForgeManager.png" alt="Original cartoon GlanceForge Manager icon" width="100">

An unofficial local-only Windows companion for compatible independent GlanceForge OS firmware (formerly Sim Lab) on the 5-inch BIGTREETECH K-Touch and Panda Touch. Manage the dashboard, reorder or enable apps, configure local feeds, inspect storage and firmware, and use guarded recovery tools. It is not a printer controller and does not connect directly to ChatGPT.

This is the public-safe GlanceForge Manager v019 source variant. It is deliberately separate from private device configurations, vendor assets, compiled custom firmware and existing installations. No stock or custom firmware images, passwords, pairing tokens or personal logs are included. The display name and canonical executable filenames are GlanceForge Manager. The official project is HeyItsTor/GlanceForge, with its original immutable repository identity; the legacy installer identity and local data paths remain intentionally compatible. Existing profiles and Windows-protected pairing are retained. Optional GlanceForge Manager Start Menu shortcut replaces only a verified legacy shortcut pointing at this same installation. GlanceForge OS retains the legacy ANTARIUM_KT release markers for protocol compatibility; reviewed 016, 017, 018 and 019 are recognized without changing stock recovery allowlists.

## Quick start

### 1. Install the Windows manager

Use **[Releases](https://github.com/HeyItsTor/GlanceForge/releases)** to get GlanceForgeManagerSetup.exe and its matching GlanceForgeManagerSetup.sha256 when a release is available. If no binary is published yet, use the source build below.

1. On Windows 10/11 x64, ensure .NET Framework 4.8 or newer is available.
2. Verify the SHA-256 before running the file. In PowerShell, from the download folder:

       Get-FileHash .\GlanceForgeManagerSetup.exe -Algorithm SHA256
       Get-Content .\GlanceForgeManagerSetup.sha256

   The values must match exactly. A checksum verifies file identity, not publisher identity.
3. Run the unsigned setup only from a source you trust. Windows may display a SmartScreen warning. Do not bypass a security warning for an unexpected or mismatched download.
4. Choose a dedicated writable folder (default: %LOCALAPPDATA%\Programs\KTouch Manager). Optionally create a Start Menu shortcut. No administrator account, automatic startup, network access, pairing or firmware update is required.
5. Launch from the optional Start Menu shortcut, or open PowerShell in the installed folder and use:

       .\GlanceForgeManager.exe --manager

Upgrades verify the existing installer-owned and unmodified files first, retain a uniquely named sibling backup, and refuse unrelated/modified content. Close the Manager and bridge before upgrading. Uninstall through Windows Installed Apps, the cached GlanceForgeManagerSetup.exe (select Uninstall), or the downloaded setup with the same folder selected. Program files and exact matching shortcuts are removed; separate local preferences and paired credentials remain. Older backups remain until you explicitly remove them. Setup will not adopt an unrelated/private installation. On upgrade from an older verified public install, the old executable name `KTouchManager.exe` is kept as a byte-identical compatibility alias for existing shortcuts/bridge startup only; fresh installs have only `GlanceForgeManager.exe`. The canonical Setup is `GlanceForgeManagerSetup.exe`; a byte-identical `KTouchManagerSetup.exe` release asset may be supplied so older updaters can find the new version. Prefer the canonical filename. Previously published assets are unchanged. The legacy install folder and data folder names are retained to prevent losing local settings or Windows-protected pairing.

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
| Apps | Open App Setup for guided per-app settings, location, enable/order/refresh drafts and explicit Apply; direct catalog editing remains available. |
| Firmware | Actual storage and OTA partition measurements; compatible local app release dropdown and explicit validated import. |
| Network | Physical Wi-Fi guidance and separate Manager/Bridge pairing. |
| Restore / Flash | Guarded stock restoration or approved stock-to-custom recovery; never automatic. |
| Tools | Exact IP diagnostics, profile export/import drafts, release notes, recovery guide and explicit bridge controls. |
| Monitor | Optional local monitoring and per-source notifications; compatible firmware required for expanded pages. |

Choose among six desktop themes; existing theme choices are retained. Profiles contain local catalog configuration only, not credentials. Imported catalogs are drafts and must be explicitly applied. On compatible schema4 firmware the 19-app catalog includes three declarative widget slots in addition to Home Assistant, Printer Monitor and Weather Alerts, plus optional app rotation. New monitoring pages are disabled by default on the firmware. Physical brightness range 5–100% requires compatible firmware; zero is scheduled screen-off only. Older firmware presents its supported range instead.

For Home Assistant, enter your exact trusted local IPv4 origin, scoped access token and selected entity IDs. Read-only states can represent aquarium sensors, temperature, lights and similar data. For Klipper, configure existing Moonraker's local origin and optional API key. Printer Monitor is status-only; Bambu values require an already configured Home Assistant Bambu integration and selected entity IDs, not a standalone Bambu broker. Tokens stay in local encrypted storage. Never paste credentials into issues or profile exports. Weather alerts are informational, not an emergency warning service.

The local dashboard bridge is optional. It can be manually launched using the following command only after pairing and configuration:

    .\GlanceForgeManager.exe --bridge

Use existing bridge status/refresh controls; do not create duplicate workers. If you intentionally enabled bridge startup, disable it and close the bridge before updating/uninstalling. Missing or stale observations are labeled; no fake quotas, sensor readings or printer statuses are generated.

## Guided App Setup

From **Overview > App Setup** (or **Apps > Open App Setup**):

1. Choose **Read device / apps** to get verified accepted device capability and current app order. This is a read, not an update. A draft does not change the screen until you confirm Apply.
2. Select any available app in the left list. The right panel displays its actual requirements, setup status and only applicable options. Enable/disable, move up/down and edit refresh intervals locally. Air Traffic has supported range and radar refresh; GitHub has an optional `owner/repository` field. Custom widget slots use the declarative template builder when compatible firmware and bridge are available.
3. For location-based apps, **Read location** first. Choose the shared city from the supported list, then Apply; changes are shared by compatible weather, radar, earthquakes, sky, news and alerts feeds, not every app independently. Regional public feeds must be explicitly enabled. Air Traffic uses device-side Wi-Fi and center/range; ISS and GitHub do not require GPS. Sacramento official city news is currently marked unavailable.
4. Configure applicable Home Assistant / printer sources via **Configure local sources**. Keys remain masked, blank preserves the saved key only at the same origin, and no new connection occurs simply by saving. A deliberate **Test selected source** is read-only and never pushes dashboard data; for configured HA/printer sources it uses the existing scoped credential only at the previously configured exact LAN origin. Reports distinguish saved-but-untested, unavailable, stale and actual local test result. A test on this PC does not prove a bridge on another PC is running.
5. **Confirm & Apply** sends only the chosen catalog draft and/or changed shared city after confirmation. These are two separate device operations; the status explicitly reports partial acknowledgements and requires a reload before retry. It never flashes firmware or pairs a device.

Storage uses decimal MB (1 MB = 1,000,000 bytes). Exact bytes are displayed alongside sizes in technical details, and checks continue to use byte counts and SHA-256.

## Illustrated flashing guides

The following screenshots are real Manager controls rendered using an isolated synthetic profile. The arrows identify controls; sample health, versions, dates and values are not the reader's device. Safety buttons stay blocked in preview. No keys, real device IP or account details are shown. The screenshots are available in this repository; setup installs the text guide and program, not the documentation images.

### A. Normal custom firmware update (GlanceForge OS → GlanceForge OS)

![Normal OTA update steps 1–4](Docs/Images/custom-ota.png)

1. **Firmware**: choose the desired release from the newest three locally validated custom releases. If the release is missing, use step 2. The selected release is not uploaded automatically.
2. **Import manifest**: locate the trusted custom release JSON and its matching app-only BIN beside it. The importer checks exact board, release, length, digest and ESP32-S3 image checksum/hash, then stores both in the local custom catalog. Check the selected version, MB/exact bytes, SHA-256, measured inactive slot, and remaining headroom. Reload revalidates the catalog. Do not use a full-flash or vendor stock image here.
3. On the physical screen open Settings > Network / Wi-Fi / OTA, enable OTA, and enter the freshly displayed five-digit OTA PIN (older supported firmware may use its legacy key). Refresh device status so the Manager sees the currently armed window. This is not the pairing code or permanent AP password.
4. **Verify & install**: confirm the exact release. Keep the screen powered. Wait for reboot; inspect display, touch and Wi-Fi. If the device presents a trial screen, physically tap **KEEP** within the displayed window. Refresh device to verify the expected accepted release and `trial=false`. An HTTP upload acknowledgement alone is not successful boot or accepted firmware. Do not retry an ambiguous attempt blindly.

### B. Stock → custom (first installation / recovery)

![Stock to custom steps 1–4](Docs/Images/stock-to-custom.png)

1. Obtain the matching independently reviewed local **recovery** JSON/BIN pair for v011, v010 or v009; newer normal firmware is not automatically substituted. In the current Manager profile's `CustomFirmware` folder place the exact files `KTouch-Manager-NNN-release.json` and `KTouch-Manager-NNN-OTA.bin`. The default public folder is `%LOCALAPPDATA%\KTouchManager\CustomFirmware`; named profiles have independent folders under `Profiles`. No custom binary is bundled. Open **Flash > Open stock to custom flasher** and select the reviewed release.
2. Select the exact supported official stock model/release (K-Touch v1.1.0 or Panda Touch v1.0.8.1), enter the exact IP on the physical stock screen, and confirm the genuine compatible hardware, reviewed original factory OTA partition layout, and physical stock Update FW page. **Verify stock device** checks the exact updater identity, byte-pinned static vendor main template (only strictly validated bounded Wi-Fi rows may vary), model-specific full graphics digest, and reviewed local image. Other versions/layouts/fingerprints fail closed. Do not bypass them. The stock updater does not itself measure physical partition layout; verify the hardware and original configuration before proceeding.
3. **Confirm and flash custom** only while verified and physically present. Stock OTA uses the reviewed vendor LAN route; do not expose it to the Internet. Keep power connected during update. An upload acknowledgement is not acceptance. Do not retry after an uncertain result; use the actual screen and official recovery guide.
4. Inspect the screen on reboot, reconnect Wi-Fi if needed, enter the exact displayed IP, and tap **KEEP** if shown within the trial window after verifying display and touch. **Check custom health** verifies the selected release, measured layout, accepted trial state and Wi-Fi; report success only when these and your physical check are confirmed. Once accepted, use the normal custom Firmware tab for subsequent reviewed updates.

### C. Restore official stock (custom → vendor firmware)

Use **Restore > Open stock restore wizard** only when intentionally returning to stock. Select the exact supported hardware and language, fetch the official matching BIN and IMG from verified pinned official GitHub release assets into RAM, and follow the displayed two-stage physical confirmation. No stock firmware/graphics files are retained on disk by this workflow. A stock restore removes GlanceForge apps and may reset device settings. Verify the stock firmware after reboot, reconnect Wi-Fi if required, then upload the exact matching graphics through the verified stock updater; verify both stages. The official K-Touch/Panda recovery instructions remain authoritative for unsupported layouts or USB recovery.

## Connect ChatGPT Usage and Working Now

These are separate displays fed by an explicitly authorized local publisher. GlanceForge does not log in to ChatGPT, read your conversation history or infer account limits. Neither `--bridge` nor simply enabling the page automatically installs an account usage or activity publisher.

![Separate physical pairing windows and Manager input](Docs/Images/pairing.png)

1. First pair the Manager for dashboard configuration. Open the matching **Pair Manager** window on the physical GlanceForge OS screen, type its displayed five-character pair code on reviewed v017/v018/v019 (legacy firmware uses the 12-character access key) in **Network**, then click **Pair manager**. The temporary code is scoped to this physical operation, not OTA or the permanent AP key.
2. For a local publisher, open the separate **Pair Local Bridge** window on screen. Enter that window's own code/key and explicitly click **Pair local bridge** on the PC that will supply data. Do not overwrite an existing working usage bridge merely to gain Manager access. Keep scoped credentials protected on their owning local account; do not post them in issues, logs or profile backups. The Manager does not expose the stored token.
3. **App Setup**: enable **ChatGPT Usage** and/or **Working Now**, then Confirm & Apply. A paired bridge and enabled app are prerequisites, not proof that current data exists. Usage freshness is reported by the device; Working Now publisher freshness is not inferred from the health capability alone.

![Enable ChatGPT Usage and Working Now from App Setup](Docs/Images/usage-and-working-now.png)

### ChatGPT Usage: manual entry or an independently authorized publisher

![Local dashboard manual verified-value entry](Docs/Images/manual-usage.png)

- To enter values manually, run `GlanceForgeManager.exe` without `--manager` to open Local Dashboard. On the official ChatGPT **Settings > Usage** page, read the actual Work/Codex 5-hour remaining and weekly remaining values and their local reset times. Uncheck **Unknown** only for a value you actually know, select the actual plan and press **Send actual usage**. The numbers in the illustration are synthetic unknowns. This is manual input, not an independently authenticated account quota reading.
- The paired local publisher may supply the same bounded snapshot through the exact scoped `/usage` endpoint, but obtaining real ChatGPT Usage values must use a separately authorized legitimate account-data workflow. The public Manager includes no direct account login or automatic account scraping. Ordinary ChatGPT message limits and separate Dot daily limits are not inferred from Work/Codex values.
- A usage snapshot has fields `version: 1`, `observed` (Unix UTC seconds), `p5` and `p7` (remaining 0–100 or -1 for unknown), `r5` and `r7` (actual matching Unix reset timestamps or 0 when unknown), and `plan`. Missing values must stay unknown; never invent quota usage or reset dates.

### Working Now: authorized local activity publisher

- Use compatible firmware advertising `activity_api: 1` and the separately paired local usage bridge. An owner-approved external host publisher must obtain only the task summaries the owner wants displayed, then send a bounded JSON activity snapshot to the device's exact `/activity` endpoint. The public repository documents the interface; it does **not** bundle or activate a ChatGPT/Dot activity connector or private scheduled publisher.
- The activity payload has `version: 1`, `observed` (real Unix UTC observation time), and a `tasks` array of up to six items, each with `title` (short printable title, up to 44 characters), `status` (`working`, `testing`, `waiting`, `planned`, `complete`) and `progress` (0–100 or null when unknown). An empty list is legitimate; stale/unavailable data must remain labeled. The firmware's scoped `/activity/status` read can verify the publisher's observed state.
- Both publisher requests use the existing scoped usage credential only on the exact paired device's trusted LAN origin. They do not use a ChatGPT account password or the OTA PIN. Do not extract Windows DPAPI credentials or send them to another host or unconfigured origin; configure and pair the publisher through its supported owner-authorized workflow. No automatic publisher, external connection or firmware flash is created by App Setup.

### Ask your own ChatGPT Work or Dot to help set up a local publisher

The public installer does not include an automatic ChatGPT Usage or Working Now publisher. If your own compatible ChatGPT Work or Dot can use an authorized local PC, you can ask it to build and configure a local publisher for these documented endpoints. Availability of account usage and activity data varies by account, product, permissions and computer access. If your assistant cannot access the data legitimately, use manual entry or leave unavailable values unknown.

Copy this prompt into your own compatible assistant after pairing your local bridge:

> Help me set up a local GlanceForge publisher on my authorized PC using the documented /usage and /activity interfaces. Use only actual Work/Codex usage and reset times that my account makes available to me, and short summaries of the projects I explicitly choose to display. Ask me which projects and refresh interval I want. Keep unavailable values unknown; do not infer ChatGPT message limits. Build a bounded local publisher that uses the existing scoped, locally protected bridge credential only for my exact paired LAN device. Do not scrape account pages automatically, extract passwords or DPAPI secrets, upload private chats, publish tokens, or send credentials to another host. Show me the proposed setup and ask before installing, scheduling, pairing or changing anything. After approval, verify the local feed is fresh on my screen using the device status and observation timestamps; report anything you cannot verify.

This is a setup request, not a login or an automatic connection. Pairing and the local publisher must be authorized on your own computer. If you already have a working bridge, retain it and avoid replacing its scoped credential. First verify a single fresh snapshot; enable any periodic refresh only after you have reviewed the local publisher and approved its schedule.


### Screen font style

With reviewed GlanceForge OS v019, open **Overview > Display 5-100% > Screen font style** (or **Tools > Display & location**). Read the paired device first, then choose Classic, Soft Pixel, Compact or Serif. Confirm & Apply sends the current font revision and reads the saved choice back; an outdated draft needs a reload. This changes the physical screen lettering, not the Windows theme. Older firmware remains unchanged. A firmware update is never performed by this control.

## Firmware and safety

> **Disclaimer: Flash at your own risk.** I take no responsibility for device damage, failed flashes, data loss, or any other issues resulting from the use of GlanceForge software or firmware. Power loss, incompatible hardware, or other conditions may cause a flash to fail.
>
> All releases have been tested on actual hardware, but your experience and results may vary. Hardware testing does not guarantee a successful flash on every device or configuration.

**The public manager does not ship firmware binaries.** Obtain compatible independent images only from a trusted, independently reviewed release. The 5-inch K-Touch and Panda Touch manuals specify the same ESP32-S3R8 class, 16MB flash, 8MB PSRAM and 800×480 display; the official K-Touch manual documents conversion to Panda Touch firmware. That is not proof that every board revision or partition layout is compatible. Inspect exact hardware and factory 4.5 MiB OTA layout before updating. Never use a generic ESP32 image, cross-device guess or unexplained partition erase.

- **Custom to custom:** select matching release JSON and app-only BIN. The manager checks manifest, board, size, release marker, digest and measured inactive-slot capacity. Physically enable OTA and use its one-time code. Confirm exact image and do not remove power. Verify actual new release and tap KEEP on the screen if trial is correct. HTTP acknowledgment alone is not proof of boot or acceptance.
- **Stock to custom:** the wizard accepts only reviewed stock K-Touch v1.1.0 or Panda Touch v1.0.8.1 web/model fingerprints and original compatible factory OTA layout. Three previously approved custom recovery releases: v011, v010 and v009. Supply matching independently obtained KTouch-Manager-NNN-OTA.bin and KTouch-Manager-NNN-release.json pairs in %LOCALAPPDATA%\KTouchManager\CustomFirmware. Known exact size, digest, image integrity and release marker are checked. Missing/mismatched images refuse upload. New optional device candidates are not bundled or automatically selected.
- **Restore stock:** choose the exact model and language. The wizard resolves official GitHub release assets and verifies matching app BIN and graphics IMG in memory, using the reviewed model-specific sequence; it never caches firmware images on disk. Physical confirmation is required. Updating may reset stock settings, remove custom features and require manual Wi-Fi reconnection before the reviewed graphics step. Do not retry ambiguous uploads blindly.

Read official recovery documentation for your model: [K-Touch](https://github.com/bigtreetech/docs/blob/master/docs/Klipper%20Touch.md) and [Panda Touch](https://github.com/bigtreetech/docs/blob/master/docs/Panda%20Touch.md). Physical flashing/support on every hardware revision and actual optional private sources are not verified by the public installer QA.

## Temporary pairing codes

On accepted reviewed GlanceForge OS v017, v018 or v019 advertising pairing-code API 1 and 5 characters, physically open Pair Manager or Pair Bridge. Enter the corresponding displayed 5-character code in the Network tab. The code is valid only for that matching pairing operation and expires after 120 seconds; the firmware enforces single use and failed-attempt limits. Older firmware uses the existing 12-character admin key. The permanent Web/AP key and 5-digit OTA PIN are separate and are not replaced by the pairing code.

## Normal custom firmware selection

The Firmware tab lists the latest three validated local custom releases in the current profile. Import an explicitly reviewed release manifest and its adjacent application binary; the Manager verifies the exact board, release marker, image length, SHA-256 and ESP32-S3 image checksum before storing the pair in the profile FirmwareCatalog directory. Reload revalidates the catalog. Selecting a release never downloads or flashes it; operation still requires a physically open OTA window, measured slot fit, the one-time PIN/key and explicit confirmation. No custom or stock binary is bundled with this public Manager. The separate stock-to-custom recovery workflow retains its reviewed 009–011 selector.

## Manager features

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

Release maintainers should publish the canonical GlanceForgeManagerSetup.exe and its generated GlanceForgeManagerSetup.sha256 together. For older installed release checkers also publish the exact same Setup bytes as KTouchManagerSetup.exe and its filename-matched SHA-256; never publish discordant alias bytes. New builds resolve the original immutable public GitHub repository ID and exact owner before accepting the old HeyItsTor/KTouch-Manager or renamed HeyItsTor/GlanceForge path; release metadata and asset URLs must match that verified active path. Older already-installed versions may require one manual update from the new Releases page after the repository rename because their original endpoint/asset verification is fixed. Never bypass a mismatch or hash check. Public-safe source is not byte-identical to any private installed manager/device firmware. It is unsigned unless a reviewed code-signing process is added.

## Privacy and licensing

Do not expose device HTTP ports to the internet. Keep paired tokens, LAN configuration, home automation credentials, profile backups, caches, logs and hardware identifiers out of commits or support posts. Working Now is a bounded independently supplied snapshot API, not a ChatGPT API connection. Optional firmware and automatic private activity publisher are not included here.

See [THIRD_PARTY.md](THIRD_PARTY.md) for upstream services and dependencies. This independent project is not affiliated with BIGTREETECH, Home Assistant or printer manufacturers. Public source visibility is not a blanket open-source license; obtain the project owner's chosen license before third-party redistribution or reuse.

## Support

If you find GlanceForge Manager useful, consider supporting Tor on [Buy Me a Coffee](https://buymeacoffee.com/heyitstor). Support is voluntary.
