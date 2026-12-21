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

Optional, part of the Durnek Creator subscription at launcher.mydurnek.com (50 GB, free downloads
for players). In the Developer Portal: create a project, then pick the release folder that
`durnek-patch build` wrote. Only chunks the project doesn't have yet are uploaded, and every piece
is checked against its SHA-256 before it is stored. Your manifest URL is then:

```
https://launcher.mydurnek.com/r/<project>/<channel>/manifest.json
```

Put it in `manifestUrl` (and `channels`) in `config/launcher.json`. Manifests are stored byte for
byte, so signed releases stay valid. Each channel only moves forward: publish a higher
`--release` number to replace a release.

### Patreon (patrons-only channels)

Connect your Patreon campaign in the portal and choose which channels each tier unlocks. Those
channels are then served only to logged-in patrons of those tiers. Add this to
`config/launcher.json` so players see a **Log in with Patreon** button:

```json
"patreon": { "project": "<project>" }
```

The player approves in their browser; the launcher keeps a session and gets a short-lived download
token on each start. Membership is re-checked with Patreon at most once an hour. If a pledge ends,
what is installed keeps working, but new builds from patrons-only channels stop.

Everything above (R2, S3, your own server) works the same without Durnek Hosting.
