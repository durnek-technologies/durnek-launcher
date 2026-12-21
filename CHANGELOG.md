# Changelog

All notable changes to this project are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.1.0] - 2026-12-21

Downloads: `DurnekLauncher-win-x64.zip` (self-contained, no .NET install needed) and
`durnek-patch-win-x64.zip`. Not code-signed yet: if Windows SmartScreen warns, choose More info →
Run anyway.

### Added
- Durnek Hosting support: releases uploaded at launcher.mydurnek.com are served from
  `https://launcher.mydurnek.com/r/<project>/<channel>/manifest.json`; put that in `manifestUrl`.
  See `docs/hosting.md`.
- Patreon login (`"patreon": { "project": "…" }` in `launcher.json`): a **Log in with Patreon**
  button; patrons get patrons-only channels on Durnek Hosting. The download token is only sent to
  the hosting site over HTTPS. Players whose pledge ended keep what is installed.

## [1.0.0] - 2026-12-21

First public release. Downloads: `DurnekLauncher-win-x64.zip` (self-contained, no .NET install
needed) and `durnek-patch-win-x64.zip`. The exe is not code-signed yet, so Windows SmartScreen may
warn on first run (More info → Run anyway). Rewritten as a standalone, theme-driven launcher from an
earlier single-game launcher.

### Added
- Hub layout (`"style": "hub"`): tabbed header, a framed hero card with the background art, the
  update status and three facts, server and latest-news cards, a full-width Play bar and a notice
  line (new optional theme field `footerText`). Example: `examples/themes/hub-theme.json`.
- How patching works: `docs/how-patching-works.md`, with tips for the smallest updates.
- Free tier: launchers without a confirmed commercial licence show a small "Powered by Durnek"
  badge (links to launcher.mydurnek.com, never blocks anything). The licence file and the verify
  endpoint now carry a signed `tier` (`free` or `commercial`); older files without a tier count as
  commercial.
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

### Fixed
- The release channel picker is dark to match the window (it was the default white Windows box).

### Changed
- Targets .NET 10 (LTS). No third-party runtime dependencies.
- All settings come from `config/launcher.json` instead of being compiled in.

### Removed
- Everything specific to the earlier game: its archive format, file names, server addresses,
  artwork, characters, mini-game and branding.
- The separate C++ renamer program.
