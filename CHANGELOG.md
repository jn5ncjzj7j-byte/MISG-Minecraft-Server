# Changelog

All notable changes to MISG are documented here.

## [Unreleased]

### Added
- Added dashboard network details showing the selected server's local IPv4 address and configured Minecraft port.
- Added Playit tunnel address detection from the official Playit service logs; the dashboard shows a waiting or disconnected state when no active tunnel address is available.

### Fixed
- Separated Device Usage metrics from the server status label so periodic metric updates no longer overwrite the running/offline status or cause the status text to flicker.
- Refreshes local and Playit network information periodically without rebuilding dashboard controls.
- Kept the Playit background service installation and startup flow in the same test build.


### Fixed
- Replaced the Playit standalone-only download with the official signed Windows MSI installer, verified by SHA-256, so MISG installs and checks the `playitd` background service before connecting.
- Added Windows service detection and startup handling; the Playit tray app is opened after the background service is confirmed running.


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
