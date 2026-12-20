# Building

## Requirements

- Windows 10 1809 or later (the launcher is a WPF app; Core and the patch tool also build on Linux/macOS).
- [.NET 10 SDK](https://dotnet.microsoft.com/download). `global.json` accepts 10.0.100 or newer.
- Optional: Visual Studio 2026 / Rider. Open `DurnekLauncher.sln`.

## Build and test

```powershell
dotnet build DurnekLauncher.sln -c Release
dotnet test DurnekLauncher.sln -c Release
```

The build is expected to finish with 0 warnings. Tests include end-to-end installs and updates
against temporary folders (nothing outside your temp folder is touched).

## Run locally

```powershell
dotnet run --project src/Durnek.Launcher -c Release
```

The example `config` folder is copied next to the exe. To see updates work without a web host, edit
`src/Durnek.Launcher/bin/Release/<tfm>/config/launcher.json` and set `manifestUrl` to the full path
of `examples/patch-server/manifest.json` and `installDirectory` to `"game"`.

## Publish

```powershell
dotnet publish src/Durnek.Launcher -c Release -p:PublishProfile=SingleFile
```

Output: `publish/launcher/DurnekLauncher.exe` plus `config/`. It is framework-dependent: users need
the .NET 10 Desktop Runtime (Windows offers the download on first start if it is missing). For an
exe that needs nothing installed, set `SelfContained` to `true` in
`src/Durnek.Launcher/Properties/PublishProfiles/SingleFile.pubxml` (bigger file).

Before shipping, replace the example config with your own and the icon in
`src/Durnek.Launcher/Assets/durnek.ico`.

## Code signing

Windows SmartScreen warns about unsigned executables. Signing the launcher with an Authenticode
certificate (`signtool sign /fd SHA256 /tr <timestamp-url> /td SHA256 DurnekLauncher.exe`) removes
most warnings. This is separate from manifest signing.
