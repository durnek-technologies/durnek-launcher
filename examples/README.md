# Examples

| Folder | What it is |
| --- | --- |
| `config/` | A complete config folder: `launcher.json`, a game-style `launcher-theme.json`, `extensions.json` and a background image. Copied next to the exe on build. |
| `themes/business-theme.json` | The same launcher in business style. Copy it over `config/launcher-theme.json` to try it. |
| `sample-app/` | A tiny stand-in "app" folder. |
| `patch-server/` | The release `durnek-patch build` made from `sample-app` (release 1). Point `manifestUrl` at its `manifest.json` to watch the launcher install it without any web host. |

URLs under `example.com` are placeholders. Replace them with your own.
