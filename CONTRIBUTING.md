# Contributing

Thanks for helping improve Durnek Launcher.

## Before you start

- For anything bigger than a small fix, open an issue first so we can agree on the approach.
- Security problems: please follow [SECURITY.md](SECURITY.md) instead of opening a public issue.

## Development

```powershell
dotnet build DurnekLauncher.sln -c Release   # must finish with 0 warnings
dotnet test DurnekLauncher.sln -c Release    # must pass
```

See [docs/building.md](docs/building.md) and [docs/architecture.md](docs/architecture.md).

## Guidelines

- Keep logic in `Durnek.Launcher.Core` and add tests for it; the WPF project should only show things.
- Anything read from a manifest, theme, extension file or the network is untrusted: validate it, keep
  paths inside the install folder, and never use a file that failed its hash check.
- The theme and extension rules mirror launcher.mydurnek.com (`themeSchema.ts`, `extensionsSchema.ts`).
  If you change one side, change the other.
- Keep the manifest format backwards compatible. A breaking change needs a new `schema` value.
- Comment the *why*. Write user-facing messages in plain language.
- Every source file starts with the licence header used in the existing files.
- No new third-party dependencies in the launcher without discussion.

## Licensing of contributions

Durnek Launcher is offered under the AGPL-3.0 and under a commercial licence (see
[COMMERCIAL-LICENSE.md](COMMERCIAL-LICENSE.md)). To keep that possible, we ask contributors to agree
that Durnek Technologies LLC may distribute their contribution under both licences. By opening a pull
request you confirm that you wrote the contribution (or have the right to submit it) and agree to this.
