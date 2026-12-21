# Patch manifest format (`durnek.manifest.v1`)

A release is a folder of static files:

```
manifest.json          the release: every file with its size and SHA-256
manifest.json.sig      optional signature
chunks/ab/ab12…ef      chunks of large files, named by their SHA-256 (first two hex digits as folder)
files/Data/readme.txt  small files, stored whole under their own path
```

`durnek-patch build` writes all of it. You never need to edit it by hand.

## `manifest.json`

```json
{
  "schema": "durnek.manifest.v1",
  "version": "1.0.1",
  "release": 2,
  "channel": "stable",
  "generatedAt": "2026-12-20T22:02:33Z",
  "files": [
    { "path": "README.txt", "sizeBytes": 110, "sha256": "…64 hex…" },
    { "path": "Data/assets.pak", "sizeBytes": 3145728, "sha256": "…",
      "chunks": [ { "sha256": "…", "sizeBytes": 1127753 }, { "sha256": "…", "sizeBytes": 905123 } ] }
  ]
}
```

| Field | Meaning |
| --- | --- |
| `schema` | Must be `durnek.manifest.v1`. |
| `version` | Text shown to users. |
| `release` | Whole number that goes up with every release. Launchers refuse a lower number from the same URL. |
| `channel` | Informational. |
| `fileBaseUrl`, `chunkBaseUrl` | Optional; where whole files and chunks live, relative to the manifest (default `files/` and `chunks/`) or absolute. |
| `files[].path` | Relative path with forward slashes. No `..`, drive letters, leading `/`, backslashes, or names ending in a dot or space; unique ignoring case; never under `.durnek/`. |
| `files[].sizeBytes`, `files[].sha256` | Size and SHA-256 (64 lowercase hex characters) of the whole file. |
| `files[].chunks` | Optional. The file's chunks in order; their sizes must add up to `sizeBytes`. Each chunk is 1 byte to 64 MiB. |

Whole files are downloaded from `{fileBaseUrl}{path}?v={first 16 hash characters}` (the query string
makes CDNs treat each version as new). Chunks are downloaded from `{chunkBaseUrl}{hash[0:2]}/{hash}`
and never change once uploaded, so they can be cached forever.

## How chunks are made

Files at or above the chunk threshold (1 MiB by default) are split with content-defined chunking
(a FastCDC-style gear hash, 256 KiB / 1 MiB / 4 MiB min/average/max). Cut points depend on the
content, so inserting or removing bytes only changes the chunks around the edit. The launcher does
not need to know the algorithm: it only follows the chunk list. You can therefore change chunk sizes
between releases; you'll just reuse fewer chunks that time.

Compressed or encrypted archives defeat chunk reuse: see
[Getting the smallest updates](patch-tool.md#getting-the-smallest-updates).

## Signatures

Optional. `manifest.json.sig` holds the base64 of a 64-byte ECDSA P-256 / SHA-256 signature
(IEEE P1363 r‖s) over the exact bytes of `manifest.json`. Create a key pair with
`durnek-patch keygen`, keep `private-key.pem` secret and offline, and put the public key in
`manifestPublicKey` in `config/launcher.json`. Once a key is set, unsigned or wrongly signed
manifests are refused.

Why bother: the hashes prove files match the manifest, and the signature proves the manifest is
yours. Without signing, someone who gains write access to your bucket could publish their own
manifest.

If you lose the private key, launchers that have the old public key can't accept new releases;
you'd have to ship a new launcher by hand. Back the key up.

## Upload order

Upload chunks and files first, then `manifest.json`, then `manifest.json.sig`. A launcher that sees
the new manifest before its signature retries for a few seconds.
