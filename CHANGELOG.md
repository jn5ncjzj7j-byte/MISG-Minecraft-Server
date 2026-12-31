# Changelog

All notable changes to MISG are documented here.

## [Unreleased]

### Added
- Added automatic GitHub release checks every 60 seconds with an Update now prompt.
- Added verified package download and a staged updater that replaces application files while preserving server data folders.

### Changed
- Reworked responsive resizing to preserve anchors and leave TableLayoutPanel and FlowLayoutPanel sizing to WinForms.
- Added release-derived assembly versioning so the updater can compare installed and published versions.

### Verification
- Code committed on a feature branch; Windows update and resize behavior still require CI and hands-on verification.

### Added
- Responsive UI scaling across MISG windows, including Setup, server management, settings, add-on managers, backups, and world tools.
- Controls, spacing, and text scale with the window when users resize it.

### Verification
- Responsive layout code is committed; Windows resize behavior still requires runtime verification.

### Added
- Setup progress display with percentage and clearer installation stages.
- Release changelog to track user-facing changes between versions.

### Changed
- Setup wording now describes USB and local-folder destinations consistently.
- Successful installation now reports completion and closes Setup automatically.

### Fixed
- Desktop, Start Menu, and installation-folder shortcuts now launch `MISG.Host.exe` directly instead of opening a CMD window.
- Shortcuts now use `Assets/logo.ico` as their icon when the file is available, with the application icon as a fallback.
- Portable installation marker wording no longer describes local-folder installs as USB-only.

### Verification
- Source changes are committed to `main`.
- Windows runtime behavior and shortcut appearance still require verification on Windows.
- GitHub Actions results for these commits must pass before the next release is published.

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
