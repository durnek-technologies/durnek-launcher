# Durnek Launcher

A branded Windows launcher that keeps your game, mod pack or app up to date — and only downloads
what changed.

![Durnek Launcher: hero art, news cards, server status, community links and a Play button](docs/images/launcher-game-style.png)

**Download:** [latest release](https://github.com/durnek-technologies/durnek-launcher/releases/latest):
`DurnekLauncher-win-x64.zip` (the launcher, no .NET install needed) and `durnek-patch-win-x64.zip`
(the release tool). Not code-signed yet: if Windows SmartScreen warns, choose More info → Run anyway.

Design the look at **[launcher.mydurnek.com](https://launcher.mydurnek.com)**, drop the exported
files into the `config` folder, point it at a folder on any web host, and ship it.

**Free to design and ship.** Free launchers show a small "Powered by Durnek" badge. A one-time
$19 export removes the badge and gives you a commercial licence.

## Features

- **Small updates.** Big files are split into *chunks* by their content. When you change part of a
  2 GB file, players download the few chunks that changed, not 2 GB. Chunks are reused from the
  old version of the file and from anywhere else in the install. Works with any file format;
  compressed or encrypted archives patch less well, see
  [How patching works](docs/how-patching-works.md).
- **Every byte is checked.** Each file and chunk is verified with SHA-256 (a fingerprint of its
  bytes) before it is used. A damaged or tampered download is never installed.
- **Safe updates.** New files are built next to the old ones and only moved into place when all of
  them are ready. If anything fails, the install is left exactly as it was (rollback).
- **Optional signing.** Sign releases with your own key (ECDSA P-256) so that even someone who
  takes over your download server cannot push files to your players.
- **Repair.** One button re-checks every file and fixes anything damaged or missing.
- **Self-update.** Put a new launcher exe in your release and every launcher replaces itself.
- **Release channels.** Stable, Beta, or anything you like, each with its own URL.
- **Protected paths.** Saves and user settings are never overwritten.
- **Extensions.** Extra buttons from the designer: open a link, clear a cache folder, toggle a
  launch flag, run an approved tool script — with the same safety rules as the website.
- **Works offline.** If the update server is down, players can still press Play.
- **Any static host.** Cloudflare R2, Amazon S3, a VPS, GitHub Pages, or a local folder for testing.
  No server code needed.
- **No third-party dependencies** beyond .NET.

## Quick start

You need Windows 10/11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/durnek-technologies/durnek-launcher.git
cd durnek-launcher
dotnet build -c Release
dotnet test
```

1. **Make a release** from the folder your game or app lives in:

   ```powershell
   dotnet run --project src/Durnek.PatchTool -c Release -- build "C:\MyGame\Build" "C:\MyGame\Releases\stable" --version 1.0.0 --release 1
   ```

2. **Upload** the whole `Releases\stable` folder to your host (see [docs/hosting.md](docs/hosting.md)).
3. **Configure** the launcher: copy `examples/config` and set `manifestUrl` and `launch.path` in
   `config/launcher.json`. Put your designer export (`launcher-theme.json`, `extensions.json`,
   `durnek-license.json`) in the same folder.
4. **Publish** the launcher:

   ```powershell
   dotnet publish src/Durnek.Launcher -c Release -p:PublishProfile=SingleFile
   ```

   Ship `DurnekLauncher.exe` with its `config` folder. Rename the exe to anything you like.

To try it without a web host, set `"manifestUrl"` to the full path of
`examples/patch-server/manifest.json` — a small sample release built from `examples/sample-app`.

### Also: a simpler style for apps and tools

Not shipping a game? Set `"style": "business"` in `launcher-theme.json` for a calmer window: name,
version, release notes and one Open button, without server status or big hero art.
[See a screenshot](docs/images/launcher-business-style.png).

Prefer framed panels? `"style": "hub"` gives a tabbed header, a framed hero card with your art and
the update status, server and news cards, and a full-width Play bar.
[See a screenshot](docs/images/launcher-hub-layout.png).

## How it pairs with launcher.mydurnek.com

| Export file | What the launcher does with it |
| --- | --- |
| `launcher-theme.json` | Colors, fonts, layout, background, links, news, game or business style. |
| `extensions.json` | Extra buttons, checked again against the same safety rules. |
| `durnek-license.json` | Confirmed online at `/api/license/verify`. Tier `free` (or no file) shows the "Powered by Durnek" badge; a confirmed `commercial` licence hides it. Never blocks the launcher. |
| `README.txt` | Instructions for you; not read by the launcher. |

Your own settings (update URL, what to start, signing key, servers) live in `config/launcher.json`,
which the website does not generate. See [docs/configuration.md](docs/configuration.md).

## Repository layout

```
src/Durnek.Launcher.Core   configuration, themes, extensions, patching, licence, status (no UI)
src/Durnek.Launcher        the WPF window
src/Durnek.PatchTool       durnek-patch: build, sign and verify releases
tests/                     xUnit tests: manifests, hashing, signatures, chunking, end-to-end updates
examples/                  config folder, business theme, sample app and its built release
docs/                      architecture, formats, building, hosting
```

## Documentation

- [How patching works](docs/how-patching-works.md) — plain-language overview, and how to get the smallest updates
- [Architecture](docs/architecture.md) — how an update works, step by step
- [Configuration](docs/configuration.md) — every `launcher.json` setting
- [Theme format](docs/theme-format.md) — `launcher-theme.json` and `extensions.json`
- [Patch manifest format](docs/patch-manifest.md) — `manifest.json`, chunks and signatures
- [Patch tool](docs/patch-tool.md) — `durnek-patch` commands
- [Building](docs/building.md) — build, test and publish
- [Hosting](docs/hosting.md) — Cloudflare R2, S3, any web server

## Licence

Durnek Launcher is dual-licensed:

- **[GNU AGPL-3.0](LICENSE)** for everyone — free, including free exports from the designer
  (these show a small "Powered by Durnek" badge), or
- **[Commercial licence](COMMERCIAL-LICENSE.md)** for buyers of the $19 Designer + Launcher Export
  at launcher.mydurnek.com: no badge, and you can ship it in closed-source products without the
  AGPL obligations.

Copyright (c) 2026 Durnek Technologies LLC. Third-party notices: [NOTICE.md](NOTICE.md).

Use the launcher for your own games, mods and content, and for servers you have the rights to run.

## Contributing and security

See [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md).
