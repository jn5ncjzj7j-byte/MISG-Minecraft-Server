# MISG Minecraft Server Manager

## Overall project progress

**Overall project progress: 78% (39 of 50 milestones complete).**

This single percentage covers the existing Windows application, the separate Web Only host, installer/package work, automated build validation, and real Windows verification. Individual checklist items do not use percentages. CI success does not count as real-device verification.

<details>
<summary>Implemented scope</summary>

- [x] Windows Desktop Host, USB Agent, and Bootstrap Setup.
- [x] Minecraft Java and Bedrock profile management, server process control, and portable storage.
- [x] Java runtime management, server software setup, crossplay configuration, backups, and server utilities.
- [x] Separate `MISG.WebHost.exe` project that does not launch the full `MainForm`.
- [x] Minimal WebHost window showing dashboard URL, port, and PIN with copy controls.
- [x] Single-instance activation so a second launch brings the existing WebHost window forward.
- [x] Fresh PIN per WebHost session and a dynamically selected port that differs from the previous session.
- [x] Browser dashboard server listing, start/stop, and console command endpoints.
- [x] Separate Web Only package containing the standalone WebHost executable.

</details>

<details>
<summary>Remaining verification and release work</summary>

- [x] Confirm the new WebHost and Setup projects publish successfully in GitHub Actions.
- [ ] Verify Web Only package contents and SHA-256 validation.
- [ ] Test repeated launch and activation of the first WebHost window on Windows.
- [ ] Test that closing all WebHost instances allows a new PIN and port on the next launch.
- [ ] Test LAN access and PIN login from another device, and confirm public IP requests are blocked.
- [ ] Test server list, start, stop, and console commands through the browser.
- [ ] Test fresh Web Only installation on USB and confirm no Desktop Host files are installed.
- [ ] Regression-test the unchanged Desktop App installation path.
- [ ] Complete Windows runtime and removable-drive verification.
- [ ] Publish a development release after the build and package checks pass.

</details>

> **Development target:** `v0.4.10-dev4`. The code changes are not considered tested and working until the automated build and hands-on Windows checks pass.

See [CHANGELOG.md](CHANGELOG.md) for release changes and version history.

> **Language:** [English](README.md) · [ภาษาไทย](README.th.md)
A Windows application for creating and managing Minecraft Java Edition, Bedrock Edition, or crossplay servers. Choose where server files and data are stored: a folder on your PC, an external drive, or a USB drive.

<details>
<summary>Current status</summary>

The current Windows source includes the Desktop Host app, USB automation Agent, single-file Setup app, and a separate `MISG.WebHost.exe` project for Web Only installations. The Setup app downloads the published package, checks its SHA-256 checksum, and installs it to a selected USB drive or any writable local folder. MISG can also use an existing folder as its data location, so a USB drive is optional. Copy, repair/update, and shortcuts for local-folder and removable-drive installs are implemented in the source.

Server features currently present in the source:

- Java server setup for Vanilla, Paper, Fabric, Purpur, Forge, NeoForge, and Spigot BuildTools, with portable Java runtime setup.
- Official Windows Bedrock Dedicated Server download and import support.
- Both-editions setup using Java Paper or Fabric with Geyser and Floodgate.
- Explicit Minecraft EULA acceptance before creating a Java server.
- Server profile management, console commands, start/stop, and software switching.
- Modrinth project search, mod/plugin installation, and update checks for tracked add-ons, with previous/next result pages and support for WebP project icons.
- Modrinth resource-pack and datapack browsers include previous/next result pages.
- Bedrock add-on and resource-pack browser with MCPEDL search, multi-file selection, `.mcaddon`/`.mcpack` archive installation, manifest/dependency activation, and safe archive extraction.
- Modrinth API browsers for resource packs and datapacks; resource packs apply their CDN URL and SHA-1 to `server.properties`, while datapacks install into the selected world's `datapacks` folder.
- Searchable `server.properties` editor with true/false dropdowns, numeric/text editing, and `white-list=false` as the default when unset.
- Manual world backup, restore, ZIP import/export, and backup retention.
- Bedrock World Manager supports importing `.mcworld` and `.mctemplate` files and exporting worlds as either format; imported worlds can be selected as the active world for the next server start. Java worlds continue to use ZIP import/export.
- World download browser in World Manager: Java worlds from the CurseForge Worlds API (user-provided API key, session-only) and Bedrock worlds from MCPEDL; downloaded archives are validated and installed into the correct edition's world folder.
- API catalogue icons and right-click description-page links across mod, plugin, resource-pack, datapack, Bedrock add-on, and world browsers.
- Server properties, player, datapack, resource-pack, and Java memory settings managers.
- Runtime metrics, USB health checks, port availability checks, crash recovery, and scheduled restarts.
- Import existing Java/Bedrock server folders into MISG storage, duplicate server profiles, and save/apply per-server `server.properties` presets.
- Optional scheduled world backups with per-server intervals and automatic retention; automatic backups run only while the server is stopped.
- Player join/leave history, a live console monitor for multiple running servers, and a world manager for importing/exporting ZIP worlds and switching the active world.
- Playit setup and optional automation for USB detection, Windows sign-in startup, and automatic server startup.
- Download retries, Mojang SHA-1 verification for Vanilla server JARs, and uninstall error logging.

These are source-code implementation claims, not a claim that every feature has passed Windows runtime testing. Bedrock downloads currently calculate and record a SHA-256 value; they do not verify it against a separately published trusted checksum. The source now supports resumable HTTPS downloads for Java and Bedrock server packages when the publisher supports HTTP Range requests. These download paths still require hands-on Windows verification. Geyser/Floodgate crossplay setup currently supports Paper and Fabric.

**Build status:** GitHub Actions run #410 passed for the current WebHost changes. Host, WebHost, Agent, and Setup publishing, output verification, full and Web Only package creation, SHA-256 generation, and artifact upload all passed. This confirms CI build/package success only; real Windows runtime behavior remains unverified.

**Runtime verification:** Windows installation, server creation/startup, software installers, Bedrock download, backup restore, Playit, automatic restart, USB removal/reconnection, and uninstall still need hands-on Windows testing. No Windows runtime test is claimed as completed.

**Release status:** The workflow is configured to publish a GitHub Release when a version tag is pushed. A successful PR build is not itself a published release.

</details>

<details>
<summary>Platform scope and repository architecture</summary>

MISG is maintained in one repository. The current release target is **Windows only**. All Windows application source projects are grouped under `Windows/`: `MISG.Host`, `MISG.WebHost`, `MISG.Agent`, and `MISG.Setup`. The build workflow and documentation remain at the repository root.

Linux is a possible future target. When Linux support is started, it should be added inside this repository as a separate platform implementation. Shared server-management logic should be extracted or reused where it is genuinely platform-independent, while installers, process management, file-system integration, and desktop integration remain platform-specific. Do not add placeholder Linux binaries or claim Linux support before they are implemented and tested.

macOS is not currently planned. iOS and iPadOS are separate app platforms and are not part of the current Windows USB application.

</details>

<details>
<summary>Requirements</summary>

<details>
<summary>Storage space (PC, external, or USB drive)</summary>

| Available space | Recommendation |
|---|---|
| 2 GB free space | Minimum starting point for the app and a small, fresh server. Larger worlds or extra software may need more. |
| 8 GB free space or more | Recommended for normal use with a server and some world data. |
| 16 GB free space or more | Best choice for Java and Bedrock, multiple profiles, larger worlds, plugins, mods, or backups. |

The installer displays this requirement before installation. These are free-space guidelines, not a guarantee that every server configuration will fit.

Use a USB 3.0 or faster drive. A portable SSD is preferable for large worlds and frequent writes.

</details>

<details>
<summary>Host PC specifications</summary>

| Component | Minimum | Recommended |
|---|---|---|
| Operating system | Windows 10/11, 64-bit | Windows 11, 64-bit |
| CPU | Modern 2-core CPU | Modern 4-core CPU or better |
| RAM | 4 GB | 8–16 GB |
| Storage | Local SSD or external drive | SSD or USB 3.0+ drive |
| Network | Stable internet or local network | Wired Ethernet |

</details>

</details>

<details>
<summary>Download and install</summary>

1. Download only `MISG.Setup.exe` from the latest GitHub Actions build artifact or versioned GitHub Release.
2. Run `MISG.Setup.exe` on a Windows x64 PC.
3. Choose a USB drive or a folder on your PC and press **Download and Install**.
4. The setup downloads and verifies the application package automatically. It uses a temporary folder on the PC and removes it after installation.
5. Open MISG from the USB or use the shortcut you selected.

Setup offers two installation types: Desktop App downloads the full package, while Web Only downloads `MISG-WebOnly-Windows-x64.zip`, which contains only the standalone `MISG.WebHost.exe`. The WebHost uses the selected MISG folder and its existing server data. A versioned GitHub Release must be published for the bootstrap installer to find the latest package. The installer requires an internet connection for the initial download. It does not need administrator access for a normal user-writable folder or USB drive.

</details>

<details>
<summary>Server storage layout</summary>

The application and its data are stored in the location you choose. This can be a folder on the PC, an external drive, or a USB drive:

```
MISG/
  MISG.Host.exe (Desktop App installation)
  MISG.WebHost.exe (Web Only installation)
  MISG-PORTABLE.ID
  data/
    profiles/
    runtimes/
    backups/
    logs/
    config/
```

If you use a removable drive, stop the server and wait for it to exit before safely ejecting the drive.

</details>

<details>
<summary>Server software</summary>

- Java: downloads supported Vanilla, Paper, or Fabric server files and a matching USB-local Java runtime.
- Bedrock: imports an extracted official Bedrock Dedicated Server folder.
- Both: creates a Java Paper or Fabric profile and installs Geyser and Floodgate for Bedrock crossplay.

MISG does not bundle Minecraft server binaries. Obtain server software from its official publisher and comply with its terms.

</details>

<details>
<summary>Networking and Playit</summary>

A server may be reachable by other devices on the local network. Router port forwarding is not configured automatically. The optional Playit onboarding explains how to use the third-party service; users still need to sign in and configure their own tunnel. Windows Firewall may ask for permission when a server starts.

**Web Only mode:** the Windows host PC runs the separate `MISG.WebHost.exe` process; it does not launch the Desktop Host window. The small WebHost window displays the local-network URL, selected port, and session PIN with copy controls. A second launch signals and activates the first window instead of starting another listener. Each new session creates a new PIN and selects a port different from the previous session. Devices on the same trusted LAN can use the browser dashboard to list servers, start/stop them, and send console commands. The dashboard currently uses HTTP and is intended for a trusted LAN only; do not expose it to the public internet. The new implementation is awaiting automated build and hands-on Windows/LAN verification.

</details>

<details>
<summary>Build</summary>

Run these commands from the repository root in PowerShell:

```powershell
dotnet publish Windows/MISG.Host/MISG.Host.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.WebHost/MISG.WebHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.Agent/MISG.Agent.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
dotnet publish Windows/MISG.Setup/MISG.Setup.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o setup-publish
```

</details>

<details>
<summary>Roadmap</summary>

**Implementation roadmap**

The checkboxes below describe implementation and verification status. The single overall project percentage is shown at the top of this README; individual sections do not have separate percentages.

- [x] Windows Host, automation Agent, and Setup application structure
- [x] Portable USB data layout and server profile management
- [x] Single-file bootstrap installer with package SHA-256 verification
- [x] USB-to-USB copy, repair/update, and removable-drive-aware shortcuts
- [x] Java Vanilla, Paper, and Fabric setup with portable Java runtimes
- [x] Purpur, Forge, NeoForge, and Spigot installer paths
- [x] Official Windows Bedrock Dedicated Server download/import path
- [x] Both-editions setup with Geyser and Floodgate for Paper/Fabric
- [x] Explicit EULA acceptance for Java server creation
- [x] Server start/stop, console, profile rename/duplicate/delete, and software manager
- [x] Import existing Java/Bedrock server folders into portable MISG storage
- [x] Save, list, apply, and delete per-server server.properties configuration presets
- [x] Optional scheduled world backups with per-server interval tracking and retention
- [x] Player join/leave history and multi-server live console monitoring
- [x] World manager for world ZIP import/export, active-world switching, and Java/Bedrock world downloads
- [x] API result icons and right-click description-page links across content browsers
- [x] Modrinth search, add-on installation, and tracked add-on update checks
- [x] Manual world backup, restore, ZIP import/export, and retention
- [x] Server properties editor
- [x] Player manager and Java datapack/resource-pack managers
- [x] Java memory settings and runtime metrics display
- [x] Crash recovery and scheduled server restart options
- [x] Playit setup and optional auto-connect
- [x] USB detection and Windows sign-in automation
- [x] USB health and server port availability checks
- [x] Download retries and Mojang SHA-1 verification for Vanilla server JARs
- [x] Uninstall failure logging
- [x] Windows CI build, publish, artifact packaging, and tag-triggered release workflow
- [x] Separate English and Thai documentation with collapsible sections
- [x] Resume interrupted server/package downloads where the source supports HTTP range requests
- [x] Bedrock MCPEDL add-on/resource-pack browser, multi-select downloads, safe pack installation, and world activation
- [x] Separate WebHost executable, minimal control window, single-instance activation, session PIN, and fresh dynamic port
- [x] Web dashboard server list, start/stop, and console command API
- [x] Web Only-specific installer package and Setup selection
**Release verification and remaining work:**

- [ ] Complete hands-on Windows tests for install, server creation, startup, software switching, backups, Playit, and automation
- [ ] Complete USB portability tests across different PCs, drive letters, reconnects, and uninstall scenarios
- [ ] Verify Bedrock and third-party server downloads against trusted publisher-provided checksums/signatures where available
- [ ] Verify Web Only installation, single-instance behavior, session PIN/port changes, and browser access from another LAN device

</details>

<details>
<summary>Disclaimer</summary>

MISG Minecraft Server Manager is an independent community project and is not affiliated with or endorsed by Mojang or Microsoft. Minecraft is a trademark of Microsoft.

</details>

