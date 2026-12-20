# Architecture

## Projects

| Project | What it holds |
| --- | --- |
| `Durnek.Launcher.Core` | Everything that is not UI. Plain .NET 10 class library, no third-party packages. |
| `Durnek.Launcher` | The WPF window: applies the theme, shows progress, wires buttons to Core. |
| `Durnek.PatchTool` | `durnek-patch`, the command-line tool that builds and signs releases. |
| `Durnek.Launcher.Tests` | xUnit tests, including full install/update runs against a local folder. |

### Core, by folder

| Folder | Classes | Job |
| --- | --- | --- |
| `Configuration/` | `LauncherConfig`, `LauncherTheme` + `ThemeValidator`, `ExtensionManifest` + `ExtensionValidator`, `ConfigBundle` | Read the `config` folder. Theme and extension rules mirror the website's `themeSchema.ts` and `extensionsSchema.ts`. |
| `Patching/` | `PatchManifest` + `ManifestParser`, `ManifestSignature`, `Hashing`, `Chunker`, `PatchSource`, `PatchState`, `PatchEngine`, `SelfUpdater`, `ReleaseBuilder` | Releases: build, sign, download, verify, install. |
| `Licensing/` | `LicenseVerifier` | Confirms `durnek-license.json` (tier `free` or `commercial`) with launcher.mydurnek.com; decides whether the "Powered by Durnek" badge shows. |
| `Status/` | `StatusChecker` | HTTP/TCP checks for the server status card. |
| `Extensions/` | `ExtensionRunner` | Runs extension buttons safely. |
| `Util/` | `Json`, `SafePath`, `ByteFormat` | Shared helpers. |

## Start-up

1. `App` removes a `.old` exe left by a previous self-update.
2. `MainWindow` loads `ConfigBundle` from `config/` next to the exe. Missing or broken files fall
   back to defaults and are listed in `ConfigBundle.Warnings` — they never stop the launcher.
3. The theme is applied (size, colors, fonts, background, links, news, cards; game or business style).
4. Licence and server checks start in the background.
5. The update runs (below). Afterwards the main button is unlocked — even if the update failed or
   was postponed — so an unreachable update server never locks users out.

## An update, step by step (`PatchEngine`)

1. **Fetch.** Download `manifest.json` without caching. When a public key is configured, also
   download `manifest.json.sig` and check the signature; a mismatch is retried twice (the two files
   may be mid-upload), then refused. Parse and validate: known schema, safe and unique paths, valid
   hashes, chunk sizes that add up. A release number lower than the installed one (from the same
   URL) is refused, so a stale CDN copy can't downgrade anyone.
2. **Plan.** For every file:
   - Protected paths are skipped. The running launcher's own entry is handed to `SelfUpdater`.
   - A file whose size, write time and expected hash match what was verified last time is trusted
     (fast start). Otherwise it is hashed. Repair hashes everything.
   - A changed **chunked** file only needs the chunks that cannot be found locally. Local chunks come
     from the installed version of any file (`.durnek/state.json` remembers every file's chunk
     list) and from the file's current bytes at the same positions. A chunk needed twice is counted once.
   - A changed **whole** file is downloaded whole.
   - Files the previous release installed that are gone from this one are marked for removal.
3. **Download.** Missing chunks are fetched in parallel (6 by default) into `.durnek/cache/`, each
   checked against its SHA-256 and size, with three tries.
4. **Build.** Each new file is written next to the old one as `name.durnek-tmp`: local chunks are
   read and re-hashed, missing ones come from the cache (or are downloaded on the spot if a local
   chunk turned out to have changed). The finished file's SHA-256 must match the manifest.
5. **Commit.** If any file failed and rollback is on, every temp file is removed and nothing has
   changed. Otherwise old files are moved to `.durnek/rollback/` and new ones moved into place. If a
   move fails (a file is in use), every moved file is put back.
6. **Clean up.** Removed files are deleted, the release number is saved, rollback copies and the
   chunk cache are deleted.

Nothing is ever moved into place without passing its hash check.

## Self-update (`SelfUpdater`)

A running exe cannot be overwritten but can be renamed. When the manifest's entry for the launcher
exe differs from the running file, the new exe is built and verified as `DurnekLauncher.exe.new`,
the running exe is renamed to `.old`, the new one takes its name and is started, and the old process
exits. The new launcher deletes `.old` on start. Any failure renames the old exe back. This replaces
the separate "renamer" helper program older launchers needed.

## Files the launcher writes

All inside the install folder, in `.durnek/` (never touched by manifests):

| File | Purpose |
| --- | --- |
| `state.json` | Installed release and verified files (safe to delete; costs one full check). |
| `cache/` | Downloaded chunks during an update. |
| `rollback/` | Old files during an update. |
| `license-check.json` | Last licence confirmation, for offline use. |
| `flags.json` | Flags switched on by toggle extensions. |
| `user.json` | The release channel the user picked. |
