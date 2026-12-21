# Patch tool (`durnek-patch`)

Run it from the repository with `dotnet run --project src/Durnek.PatchTool -c Release -- <command>`,
or publish it once and use the exe:

```powershell
dotnet publish src/Durnek.PatchTool -c Release -o tools
.\tools\durnek-patch.exe help
```

## build

```powershell
durnek-patch build <app folder> <release folder> --version 1.2.0 --release 12 [options]
```

Reads your finished build and writes `manifest.json`, `chunks/` and `files/` into the release
folder. **Reuse the same release folder for every version** of a channel: chunks that already exist
are kept, so the tool reports exactly how much new data you need to upload.

| Option | Default | |
| --- | --- | --- |
| `--version <text>` | required | Shown to users. |
| `--release <number>` | required | Must be higher than the previous release in that folder. |
| `--channel <name>` | `stable` | Written into the manifest. |
| `--chunk-threshold <size>` | `1MiB` | Smaller files are stored whole. |
| `--chunk-avg <size>` | `1MiB` | Average chunk size; min = avg/4, max = avg×4. |
| `--exclude <pattern>` | — | Repeatable. `*` matches within a folder, `**` across folders: `"*.pdb"`, `"logs/**"`. |
| `--sign <private-key.pem>` | — | Also write `manifest.json.sig`. |

Include the launcher exe in the app folder (same name and place as on users' machines) to publish a
launcher self-update.

## Getting the smallest updates

The tool works on any game or app: it treats every file as plain bytes and never needs to
understand the format. How small an update is depends on how your build stores its data.

**Patches well**

- Loose files. An unchanged file costs nothing; a changed file costs only its changed chunks.
- Uncompressed archives and packs (for example a Godot `.pck`, Unity asset files, or a `.pak`
  built without compression). An edit changes the chunks around it; the rest are reused.
- Several smaller packs instead of one huge one (Unity Addressables or AssetBundles with stable
  names, per-level or per-DLC packs). Only the packs you touched change at all.

**Patches poorly**

- **Compressed archives** (`.zip`, `.7z`, compressed `.pak`/`.bundle`, LZ4/LZMA asset bundles).
  Compression spreads a small edit across the rest of the compressed stream, so most chunks after
  the edit are new and the update is close to a full download of that file.
- **Encrypted archives.** Encryption makes every byte look random, so a small edit changes nearly
  everything after it (and with a new key or IV, all of it).
- Files that change on every build even when nothing changed: embedded build timestamps, random
  GUIDs, or shuffled ordering. Make builds deterministic where your engine allows it.

Updates are still correct and verified in every case; they are just bigger. The tool prints how
much new data each release adds, so you can compare settings.

**Tips**

- Turn off pack compression and let the web host compress downloads instead (most CDNs, including
  Cloudflare, compress over HTTP). If you need compression on disk, compress per asset rather than
  the whole archive.
- If you must encrypt, encrypt per asset with a stable key, not the whole archive.
- Keep files that change often (scripts, configs, the main exe) apart from large, stable content
  (textures, audio, video).
- Files under the chunk threshold (1 MiB by default) are stored whole; that is fine, since they
  are small.

## keygen

```powershell
durnek-patch keygen keys
```

Writes `keys/private-key.pem` (secret — never commit or upload it; `.gitignore` already ignores
`*.pem` and `keys/`) and `keys/public-key.txt` (paste into `manifestPublicKey`). Refuses to overwrite
an existing key.

## sign

```powershell
durnek-patch sign releases/stable/manifest.json keys/private-key.pem
```

## verify

```powershell
durnek-patch verify releases/stable [keys/public-key.txt]
```

Checks the manifest, the signature (when a key is given) and the hash of every chunk and file in the
folder. Run it before uploading.

## A typical release

```powershell
durnek-patch build C:\MyGame\Build C:\MyGame\Releases\stable --version 1.3.0 --release 13 --exclude "*.pdb" --sign keys\private-key.pem
durnek-patch verify C:\MyGame\Releases\stable keys\public-key.txt
# upload (see hosting.md), manifest.json and .sig last
```
