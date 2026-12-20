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
