# Hosting releases

A release folder is plain static files, so any host that serves files over HTTPS works. A *CDN*
(content delivery network) is simply a host with servers around the world, so downloads are fast
everywhere.

Recommended layout — one folder per channel:

```
https://cdn.example.com/my-game/stable/manifest.json
https://cdn.example.com/my-game/beta/manifest.json
```

## Cloudflare R2

R2 has no download (egress) fees, which suits launchers well.

1. Create a bucket (Cloudflare dashboard → R2 → Create bucket), e.g. `my-game-releases`.
2. Make it public: either connect a custom domain (Settings → Custom Domains, e.g.
   `cdn.example.com`), or enable the `r2.dev` public URL for testing.
3. Upload the release folder. With the `cf` CLI or Wrangler:

   ```powershell
   # chunks and files first …
   wrangler r2 object put my-game-releases/my-game/stable/chunks/ab/<hash> --file releases/stable/chunks/ab/<hash>
   # … then the manifest and signature last
   wrangler r2 object put my-game-releases/my-game/stable/manifest.json --file releases/stable/manifest.json --cache-control "no-cache"
   wrangler r2 object put my-game-releases/my-game/stable/manifest.json.sig --file releases/stable/manifest.json.sig --cache-control "no-cache"
   ```

   For many files, `rclone` with an R2 remote is easier:

   ```powershell
   rclone copy releases/stable r2:my-game-releases/my-game/stable --exclude "manifest.json*"
   rclone copy releases/stable r2:my-game-releases/my-game/stable --include "manifest.json*"
   ```

4. Set `manifestUrl` to `https://cdn.example.com/my-game/stable/manifest.json`.

## Amazon S3, Backblaze B2, DigitalOcean Spaces, …

Same idea: public-read bucket (or a CDN in front), upload everything, manifest last.

```powershell
aws s3 sync releases/stable s3://my-bucket/my-game/stable --exclude "manifest.json*"
aws s3 cp releases/stable/manifest.json s3://my-bucket/my-game/stable/ --cache-control no-cache
aws s3 cp releases/stable/manifest.json.sig s3://my-bucket/my-game/stable/ --cache-control no-cache
```

## Any web server (nginx, Apache, IIS, a VPS)

Copy the folder under the web root. Recommended headers:

- `manifest.json`, `manifest.json.sig`: `Cache-Control: no-cache`
- `chunks/*`: `Cache-Control: public, max-age=31536000, immutable` (chunks never change)
- `files/*`: normal caching (the launcher adds `?v=<hash>` to each request)

## Testing without a host

Set `manifestUrl` to a local path (`C:/MyGame/Releases/stable/manifest.json`) or `file:///…` URL.

## Durnek Hosting

launcher.mydurnek.com lists an optional hosted plan on R2; anything above works the same without it.
