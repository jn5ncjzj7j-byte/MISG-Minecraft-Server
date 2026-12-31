# Changelog

All notable changes to MISG are documented here.

## [Unreleased]

### Fixed
- Reworked the Minecraft server setup window so its form fields, version search, progress indicator, and install controls fit the available client area.
- Added automatic scrolling as a fallback when other MISG windows contain controls outside the visible area, keeping clipped actions reachable.


### Added
- Automatic GitHub stable-release checks every 60 seconds with an Update now prompt.
- Verified release-package download using the published SHA-256 checksum.
- Automatic launch of MISG after Setup completes installation.

### Changed
- Reworked responsive resizing to preserve control anchors and let TableLayoutPanel and FlowLayoutPanel manage their own child layout.
- Release builds now stamp the application version from the Git tag so the updater can compare installed and published versions.
- Setup now starts the installed MISG application before closing.

### Fixed
- Restored the Windows Host project definition so MSBuild can load and publish MISG.Host.
- Corrected stable release tag parsing so the updater recognizes standard major.minor.patch versions.

### Verification
- Source changes are committed on the feature branch.
- CI must pass before merging.
- Automatic update, rollback, Setup launch, and responsive resizing still require Windows runtime verification.
- Responsive layout adjusts control geometry; text font sizes are not currently scaled with the window.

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
