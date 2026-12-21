# How patching works

A plain-language overview. The exact formats are in [patch-manifest.md](patch-manifest.md) and the
commands in [patch-tool.md](patch-tool.md).

## It works with any game

The patcher never needs to understand your files. It treats every file as plain bytes, whether it
is a Unity asset, a Godot `.pck`, a mod, a video or an exe. No plugin, SDK or engine change is
needed: you point the release tool at your finished build folder.

## Chunks, not byte diffs

1. **Cut big files into chunks.** The release tool splits every file of 1 MiB or more into chunks
   of about 1 MiB (never smaller than 256 KiB, except the last one, and never larger than 4 MiB).
   Smaller files are stored whole.
2. **The content picks the cut points.** Cut points are chosen from the bytes themselves with a
   rolling hash (content-defined chunking, FastCDC-style), not every fixed number of bytes. If you
   insert or remove data near the start of a file, the later cut points land in the same places, so
   those chunks stay identical.
3. **Fingerprint everything.** Each chunk and each file gets a SHA-256 fingerprint. The release's
   `manifest.json` lists every file, its fingerprint and its chunks. Chunks are uploaded as plain
   files named after their fingerprint.
4. **The launcher downloads only what it is missing.** It compares the manifest with what is
   installed, reuses every chunk it already has (from the old version of the file, or from any other
   file in the install) and downloads only the new chunks.
5. **Verify, then replace.** Every downloaded chunk is checked against its fingerprint. New files
   are built next to the old ones and only moved into place when all of them are ready. If anything
   fails, the install is rolled back to exactly how it was.

### Why not byte diffs?

A byte diff (a patch from version A to version B) only works between those two exact versions. You
would need a separate patch for every pair of versions, and a player who skipped five updates would
need five patches in a row. Chunks work from **any** old version to the newest one with a single set
of files on your host: a player who skipped five updates downloads just the chunks they are missing.

## Setting up a release

1. Build a release from your game folder:

   ```powershell
   durnek-patch build "C:\MyGame\Build" "C:\MyGame\Releases\stable" --version 1.0.1 --release 2
   ```

   Reuse the same release folder for every version of a channel; chunks that already exist are kept.
2. Upload the release folder to any static web host (Cloudflare R2, Amazon S3, a VPS, GitHub Pages).
   Upload `manifest.json` last. See [hosting.md](hosting.md).
3. Done. The launcher checks the manifest on start and does the rest.

**Optional signing:** create a key once with `durnek-patch keygen keys`, then add
`--sign keys/private-key.pem` to `build` and put the public key in `config/launcher.json`. The
launcher then refuses any release that is not signed with your key, even if someone takes over your
download server.

## Best results: watch out for compressed and encrypted archives

How small an update is depends on how your build stores its data.

- **Patches well:** loose files, uncompressed packs, and several smaller packs instead of one huge
  one. Unity Addressables or AssetBundles with stable names, and a Godot `.pck` exported as a
  separate file, do well.
- **Patches poorly:** compressed archives (`.zip`, `.7z`, compressed `.pak`/`.bundle`, LZ4/LZMA
  bundles) and encrypted archives. A small edit inside them changes most of the bytes after it, so
  the update is close to a full download of that file.

Updates are still correct and verified either way; they are just bigger. Turn off pack compression
and let your web host compress downloads instead, encrypt per asset if you must encrypt, and keep
often-changed files (scripts, configs, the exe) apart from large stable content. More detail:
[Getting the smallest updates](patch-tool.md#getting-the-smallest-updates).

The code is in [`src/Durnek.Launcher.Core/Patching`](../src/Durnek.Launcher.Core/Patching):
`Chunker.cs` makes the chunks and `PatchEngine.cs` plans, downloads, verifies and applies updates.
