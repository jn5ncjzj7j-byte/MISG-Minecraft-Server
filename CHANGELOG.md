# Changelog

All notable changes to MISG are documented here.

## [0.4.10-dev2] - 2027-01-02

### Added
- Add a persistent MISG system-tray icon while the Host is running.

### Changed
- Let Setup discover the newest published release, including development prereleases.
- Let the in-app updater compare stable and numbered `-dev` versions and install newer development builds.
- Publish `-dev` tags as GitHub prereleases so development releases do not replace the latest stable release.

### Verification
- Windows CI and runtime verification are pending.
- Web Only installer mode and LAN Web Host are not included in this development release.

### Added
- Add stable-first server build selection for Paper, Fabric, Forge, and NeoForge, with a clear confirmation prompt before using an unstable build.
- Add Bedrock add-on result de-duplication and a Bedrock-specific add-on browser identity and styling.
- Detect an existing Playit installation and reuse it when available.

### Fixed
- Move dashboard memory usage away from the server title and version.
- Show download progress only after an installation is started, place progress below Modrinth actions, and avoid duplicate transfer-size text.
- Fix Bedrock add-on search parsing across supported MCPEDL article layouts and normalize result titles.

### Verification
- Windows CI build is pending for this development version.
- In-app MCPEDL results, Playit discovery/tunnel address, and unstable-build confirmation still require Windows runtime verification.

## [Unreleased]

### Added
- Added Modrinth API search and version selection for Java resource packs and datapacks.
- Apply Modrinth resource-pack CDN URLs and SHA-1 hashes directly to server.properties.
- Install Modrinth datapack ZIP files into the selected world's datapacks folder.
- Added searchable server.properties settings with boolean dropdowns and numeric/text value editing.
- Default missing or blank Java white-list settings to false without overriding an explicit true setting.

### Changed
- Replaced manual URL/import-first resource-pack and datapack workflows with the Modrinth browser.

### Added
- Added separate Copy actions for the dashboard Local IP and Playit Tunnel Address.
- Added multi-select Modrinth installation with one batch install action.
- Added automatic installation of required Modrinth dependencies.
- Added dependency conflict checks for incompatible versions and explicitly incompatible projects.

### Changed
- Read Playit tunnel status and display addresses through the official Windows named-pipe IPC instead of parsing Playit log files.
- Match the displayed Playit tunnel to the selected Minecraft server port when multiple tunnels exist.
- Run network status refreshes asynchronously so a slow Playit response does not block the dashboard.
- Keep Modrinth project icons in temporary memory only, with bounded downloads and no USB image cache.

### Changed
- Added previous/next pagination to Modrinth mod, plugin, resource-pack, and datapack search results using the API offset parameter.
- Decode Modrinth project icons with WebP and other common image formats, and retrieve project icon metadata when search results omit the icon URL.
- Load Modrinth project icons only when their result rows are drawn, instead of downloading every result icon immediately.
- Keep icon images in temporary memory only; do not write icon files or an icon cache to the USB/server storage.
- Limit concurrent icon requests and skip unusually large icon responses.


### Added
- Automatic GitHub stable-release checks every 60 seconds with an Update now prompt.
- Verified release-package download using the published SHA-256 checksum.
- Automatic launch of MISG after Setup completes installation.

### Changed
- Removed custom proportional control positioning and sizing from the shared responsive layout helper.
- Combined the dashboard Start and Stop actions into one state-aware button and repurposed the former Stop button as Restart Server. WinForms now handles Anchor, Dock, TableLayoutPanel, FlowLayoutPanel, and DPI layout natively.
- Increased minimum window sizes on dialogs whose fixed-position action controls were clipped at their previous minimum sizes.
- Made the player manager a fixed-size dialog and added a minimum size to the datapack manager.
- Release builds now stamp the application version from the Git tag so the updater can compare installed and published versions.
- Setup now starts the installed MISG application before closing.

### Fixed
- Prevented the shared resize handler from overriding native WinForms layout after resize, which could move controls into overlapping positions and make buttons unreachable.
- Kept backup, automation, preset, multi-server, player-history, server-properties, world-manager, datapack, and player-management controls within their supported window sizes.
- Reworked the Minecraft server setup window so its form fields, version search, progress indicator, and install controls fit the available client area.
- Restored the Windows Host project definition so MSBuild can load and publish MISG.Host.
- Corrected stable release tag parsing so the updater recognizes standard major.minor.patch versions.

### Verification
- Source changes are committed on the feature branch.
- Windows CI is pending.
- Manual Windows runtime testing is still required, including window resizing and 100%, 125%, 150%, and 200% DPI settings.
- Automatic update, rollback, and Setup launch still require Windows runtime verification.
- The shared helper now delegates control layout to WinForms; it does not automatically convert every fixed-position screen into a scrollable layout.

## [0.4.0] - 2026-12-31

### Added
- Windows Host, Agent, and single-file Setup application.
- Java and Bedrock server profile management.
- USB and local-folder storage support.
- Server-folder import, configuration presets, scheduled backups, player history, multi-server console, and world management.
- Modrinth add-on discovery and management.
- Playit integration and server automation options.
- Resumable downloads when the source supports HTTP Range.
- GitHub Actions build, publish, package, and release workflows.

### Changed
- Improved download handling, backup creation, and storage portability.
- Updated English and Thai documentation.

### Verification
- CI build and package verification completed for earlier commits as recorded in the repository's Actions history.
- Full hands-on Windows runtime and cross-computer USB portability testing remains outstanding.
