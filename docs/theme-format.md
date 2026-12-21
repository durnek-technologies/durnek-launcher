# Theme and extensions format

Both files are written by the designer at [launcher.mydurnek.com](https://launcher.mydurnek.com).
The launcher checks them with the same rules as the website (`src/utils/themeSchema.ts` and
`src/utils/extensionsSchema.ts`). A theme that fails the checks is not used (the built-in look is
shown instead); an extension that fails is skipped on its own.

## `launcher-theme.json`

Examples: [examples/config/launcher-theme.json](../examples/config/launcher-theme.json) (game),
[examples/themes/hub-theme.json](../examples/themes/hub-theme.json) (hub) and
[examples/themes/business-theme.json](../examples/themes/business-theme.json) (business).

| Field | Required | Values | Used for |
| --- | --- | --- | --- |
| `id`, `name`, `tagline`, `monogram`, `versionLabel`, `playButtonLabel` | yes | non-empty text | Header, hero, logo badge, main button. |
| `style` | no | `game` (default) \| `hub` \| `business` | Game: hero art, news cards, server status, community card. Hub: tabbed header, a framed hero card with the background art, status and three facts (version, channel, latest news), servers and latest-news cards, a full-width Play bar and a notice line ([screenshot](images/launcher-hub-layout.png)). Business: calmer background, release notes on the side, About card, no server status. |
| `footerText` | no | text, up to 240 characters | Hub layout: the notice line at the bottom (copyright, trademark or community note). |
| `backgroundImage` | yes | `/images/x.jpg` (looked up in the config folder), `https://…`, `data:image/png;base64,…` | Window background. SVG is not supported by WPF and is skipped. |
| `accentColor`, `backgroundColor`, `surfaceColor`, `textColor`, `mutedTextColor` | yes | `#RRGGBB` | Colors. Button text is dark or light automatically for contrast. |
| `borderRadius` | yes | 0–24 | Corners of cards and buttons. |
| `surfaceOpacity` | yes | 0.2–1 | Card opacity. |
| `scrimOpacity` | yes | 0.1–0.95 | Darkening over the background. |
| `backgroundBlur` | yes | 0–16 | Background blur. |
| `fontPairing` | yes | `outfit`, `cinzel`, `barlow`, `manrope` | Heading font. Inter and Barlow Condensed are embedded; Cinzel falls back to Georgia, Outfit/Manrope to Inter/Segoe UI. |
| `buttonStyle` | yes | `solid`, `outlined`, `beveled` | Main button look. |
| `shellSize` | yes | `classic` 960×600, `compact` 860×540, `widescreen` 1120×630 | Window size. |
| `windowHeightMode` | no | `compact` (−60), `standard`, `tall` (+60) | Window height. |
| `newsPlacement` | yes | `bottom`, `right`, `hidden` | News cards. |
| `playAlignment` | yes | `right`, `left`, `center` | Main button position. |
| `chromeStyle` | yes | `frameless`, `minimal`, `classic` | Window corners and border. |
| `borderStyle` | no | `hairline`, `beveled`, `none` | Card borders. |
| `sidebarLayout` | no | `right`, `left`, `compact` (hidden) | Sidebar position. |
| `sidebarWidgets` | no | `{ servers, account, patchNotes, community }` booleans | Sidebar cards (game style). |
| `appIconImage` | no | PNG/ICO path or data URL | Logo badge and window icon. |
| `logoSvgImage` | no | — | Not shown (WPF has no SVG); the icon or monogram is used. |
| `safetyConfig` | no | `{ protectedPaths, verifyEd25519, rollbackOnFailure }` | Merged with launcher.json. `verifyEd25519: true` means "require a signed manifest"; this launcher signs with ECDSA P-256. |
| `showPatchNotesTicker` | yes | bool | One-line bar with the latest news title. |
| `showChannelSelector` | yes | bool | Channel selector (needs `channels` in launcher.json). |
| `links` | yes | `[{ id, label, url, soon?, hidden? }]` | Header buttons (first five). `soon` shows a disabled SOON tag. Only `https`, `http` and `mailto` links open. |
| `news` | yes | `[{ id, date, title, summary }]` | News / release notes. |
| `manifestUrl` | no | URL | Used when launcher.json has none. |
| `layoutStyle` | no | `tactical-hub`, `classic-banner` | Accepted for compatibility; the desktop layout is the same for both. |

Unknown fields are ignored, so newer exports keep working with older launchers.

## `extensions.json`

```json
{
  "schemaVersion": "1.0.0",
  "extensions": [
    { "id": "ext-clear-cache", "label": "Clear Cache", "description": "…", "placement": "dock_button", "enabled": true,
      "action": { "type": "clear_folder", "target": "cache/", "confirmPrompt": "Clear the cache?" } }
  ]
}
```

| Field | Rules |
| --- | --- |
| `id` | 2–48 letters, digits, `-` or `_`; unique. |
| `label` | 1–28 characters. `description` up to 160 (tooltip). |
| `placement` | `header_tab` (after the header links), `dock_button` (footer), `sidebar_widget` (Tools card). |
| `action.type` | `open_url` (http/https only), `launch_exe` (an .exe inside the install folder), `clear_folder` (only `cache`, `shadercache`, `logs`, `temp`, `tmp`, `crashdumps`), `toggle_flag` (flag name; passed to the app as `--durnek-flag=name`), `run_script` (.bat/.cmd/.ps1/.exe under `mods`, `scripts`, `hooks` or `tools`). |
| `action.args` | Up to 8 arguments without shell characters. |
| `action.confirmPrompt` | Asked before the action runs. |

Paths must be relative and stay inside the install folder; `..`, drive letters, UNC paths, shell
characters and protected names (`saves`, `profiles`, `userdata`, `config`, `.durnek`, `.git`,
`windows`, `system32`, …) are refused. At most 16 extensions are used. PowerShell scripts run under
the user's normal execution policy.
