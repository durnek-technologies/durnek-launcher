# Configuration (`config/launcher.json`)

The `config` folder sits next to the launcher exe:

```
DurnekLauncher.exe
config/
  launcher.json          your settings (this page)
  launcher-theme.json    look, from the designer        -> theme-format.md
  extensions.json        extra buttons, from the designer -> theme-format.md
  durnek-license.json    commercial licence, from the designer export
  images/                background or icon images referenced by the theme
```

`launcher.json` allows `//` comments and trailing commas. Every setting is optional; a missing
file means "no updates, nothing to start". A working example: [examples/config/launcher.json](../examples/config/launcher.json).

| Setting | Default | Meaning |
| --- | --- | --- |
| `productName` | `"Durnek Launcher"` | Window title when there is no theme. |
| `manifestUrl` | `""` | Where releases come from: `https://…/manifest.json`, `http://` (testing), `file:///…` or a plain path. Empty = updates off. Falls back to `manifestUrl` in launcher-theme.json. |
| `channels` | `{}` | Name → manifest URL, e.g. `{ "stable": "…", "beta": "…" }`. Shown as a selector when the theme has `showChannelSelector: true` and there are two or more. |
| `defaultChannel` | `"stable"` | First channel used. The user's later choice is remembered. |
| `manifestPublicKey` | `""` | Base64 public key from `durnek-patch keygen`. When set, every manifest must carry a valid signature. |
| `requireSignedManifest` | `false` | Refuse updates when no key is set. The designer's `safetyConfig.verifyEd25519` switch turns this on too. |
| `installDirectory` | `""` | Install folder relative to the launcher, e.g. `"game"`. Empty = the launcher's folder. |
| `launch.path` | `""` | Program the main button starts, relative to the install folder, e.g. `"MyGame.exe"`. |
| `launch.arguments` | `""` | Command line for it. |
| `launch.workingDirectory` | `""` | Relative working folder; empty = the program's folder. |
| `launch.closeLauncherOnLaunch` | `true` | Close the launcher after starting the program. |
| `launch.passFlagsAsArguments` | `true` | Add `--durnek-flag=<name>` for each flag switched on by a toggle extension. |
| `selfUpdate` | `true` | Replace the launcher when the release contains a newer launcher exe. |
| `askBeforeDownload` | `true` | Show the size and ask before downloading. |
| `rollbackOnFailure` | `true` | Leave every file as it was when any file fails. |
| `protectedPaths` | `[]` | Paths never written or removed, e.g. `["saves/", "settings.ini"]`. Added to the theme's `safetyConfig.protectedPaths`. |
| `statusChecks` | `[]` | Status card rows (game style): `{ "label", "type": "http" \| "tcp", "target" }`. `target` is a URL, `host:port`, or `"$manifest"` for the update server. |
| `maxParallelDownloads` | `6` | 1–16. |
| `license.verify` | `true` | Confirm `durnek-license.json` online at start-up. A confirmed `commercial` licence hides the small "Powered by Durnek" badge; free exports, unconfirmed licences and no licence file show it. |
| `license.verifyUrl` | `https://launcher.mydurnek.com/api/license/verify` | Endpoint that answers `{ "valid": true \| false }`. |
| `license.offlineGraceDays` | `30` | How long a confirmed licence is trusted offline. |
| `patreon.project` | none | Durnek Hosting project name. Shows a **Log in with Patreon** button; patrons get the channels their tier unlocks. See [hosting.md](hosting.md#patreon-patrons-only-channels). |
| `patreon.site` | `https://launcher.mydurnek.com` | The site that runs the login. |

## Renaming the launcher

Rename the published `DurnekLauncher.exe` to anything (e.g. `MyGameLauncher.exe`). The self-updater
uses whatever name is running; put the exe under the same name in your release folder. To change the
built name, edit `AssemblyName` in `src/Durnek.Launcher/Durnek.Launcher.csproj`, and the icon in
`src/Durnek.Launcher/Assets/`.
