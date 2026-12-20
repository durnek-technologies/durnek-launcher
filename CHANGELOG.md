# Changelog

All notable changes to this project are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- Free tier: launchers without a confirmed commercial licence show a small "Powered by Durnek"
  badge (links to launcher.mydurnek.com, never blocks anything). The licence file and the verify
  endpoint now carry a signed `tier` (`free` or `commercial`); older files without a tier count as
  commercial.

## [1.0.0] - 2026-12-20

First standalone release as Durnek Launcher, rewritten from an earlier single-game launcher.

### Added
- Theme-driven WPF launcher that reads `launcher-theme.json`, `extensions.json` and
  `durnek-license.json` exported by launcher.mydurnek.com.
- Game and business styles (`"style": "game" | "business"`).
- `durnek.manifest.v1` release format with content-defined chunks and SHA-256 verification.
- Chunk reuse from any installed file and from unchanged positions in the old file.
- All-or-nothing commits with rollback, protected paths, removal of files that left the release.
- Optional ECDSA P-256 manifest signatures; downgrade protection.
- Release channels with a selector.
- Self-update by renaming the running exe (no separate helper program).
- Online licence confirmation with offline grace period; never blocks the launcher.
- Server status card (HTTP and TCP checks).
- Safe extension runner: open_url, launch_exe, clear_folder, toggle_flag, run_script.
- `durnek-patch` tool: build, keygen, sign, verify.
- xUnit tests, documentation, examples.

### Changed
- Targets .NET 10 (LTS). No third-party runtime dependencies.
- All settings come from `config/launcher.json` instead of being compiled in.

### Removed
- Everything specific to the earlier game: its archive format, file names, server addresses,
  artwork, characters, mini-game and branding.
- The separate C++ renamer program.
