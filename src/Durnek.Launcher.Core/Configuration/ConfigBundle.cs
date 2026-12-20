// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Core.Configuration;

/// <summary>
/// Everything the launcher reads from its <c>config</c> folder, loaded in one go:
/// <list type="bullet">
/// <item><c>launcher.json</c> - owner settings (<see cref="LauncherConfig"/>)</item>
/// <item><c>launcher-theme.json</c> - the look, from the designer (<see cref="LauncherTheme"/>)</item>
/// <item><c>extensions.json</c> - extra buttons, from the designer (<see cref="ExtensionManifest"/>)</item>
/// <item><c>durnek-license.json</c> - the commercial licence file, from the designer export</item>
/// </list>
/// A missing or broken file never stops the launcher: defaults are used and the problem is
/// added to <see cref="Warnings"/>, which the UI can show.
/// </summary>
public sealed class ConfigBundle
{
    /// <summary>Settings file name.</summary>
    public const string ConfigFileName = "launcher.json";
    /// <summary>Theme file name, as exported by the designer.</summary>
    public const string ThemeFileName = "launcher-theme.json";
    /// <summary>Extensions file name, as exported by the designer.</summary>
    public const string ExtensionsFileName = "extensions.json";
    /// <summary>Licence file name, as exported by the designer.</summary>
    public const string LicenseFileName = "durnek-license.json";

    /// <summary>Folder the files were read from.</summary>
    public required string ConfigDirectory { get; init; }
    /// <summary>Owner settings.</summary>
    public required LauncherConfig Config { get; init; }
    /// <summary>The theme, or the built-in default when the file is missing or invalid.</summary>
    public required LauncherTheme Theme { get; init; }
    /// <summary>True when <see cref="Theme"/> came from launcher-theme.json.</summary>
    public bool HasCustomTheme { get; init; }
    /// <summary>Valid, enabled extensions.</summary>
    public required IReadOnlyList<LauncherExtension> Extensions { get; init; }
    /// <summary>Full path of durnek-license.json (it may not exist).</summary>
    public required string LicensePath { get; init; }
    /// <summary>Problems found while loading; shown to the owner, never fatal.</summary>
    public required IReadOnlyList<string> Warnings { get; init; }

    /// <summary>The folder the app is installed and patched in.</summary>
    public required string InstallDirectory { get; init; }

    /// <summary>Protected paths from launcher.json and the theme's safety settings combined.</summary>
    public IReadOnlyList<string> ProtectedPaths =>
        Config.ProtectedPaths.Concat(Theme.SafetyConfig?.ProtectedPaths ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Signed manifests are required by launcher.json or by the designer's safety switch.</summary>
    public bool RequireSignedManifest => Config.RequireSignedManifest || Theme.SafetyConfig?.VerifyEd25519 == true;

    /// <summary>Roll back failed updates (launcher.json and the theme both have to allow it).</summary>
    public bool RollbackOnFailure => Config.RollbackOnFailure && (Theme.SafetyConfig?.RollbackOnFailure ?? true);

    /// <summary>
    /// Manifest URL for <paramref name="channel"/>. Falls back to launcher.json's manifestUrl,
    /// then the theme's. Empty means updates are switched off.
    /// </summary>
    public string GetManifestUrl(string? channel)
    {
        if (!string.IsNullOrWhiteSpace(channel) && Config.Channels.TryGetValue(channel, out string? url) && !string.IsNullOrWhiteSpace(url))
            return url.Trim();
        if (!string.IsNullOrWhiteSpace(Config.ManifestUrl))
            return Config.ManifestUrl.Trim();
        return Theme.ManifestUrl?.Trim() ?? "";
    }

    /// <summary>
    /// Resolves an image reference from the theme to something the UI can load:
    /// a full local file path, an https URL or a data URL. Returns null when there is nothing usable.
    /// Website-style paths like "/images/bg.jpg" are looked up in the config folder.
    /// </summary>
    public string? ResolveImage(string? source)
    {
        string value = source?.Trim() ?? "";
        if (value.Length == 0)
            return null;
        if (value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            return value;

        string relative = SafePath.Normalize(value);
        if (!SafePath.IsSafeRelativePath(relative))
            return null;

        string path = SafePath.Combine(ConfigDirectory, relative);
        return File.Exists(path) ? path : null;
    }

    /// <summary>Loads the config folder. Never throws for bad content; see <see cref="Warnings"/>.</summary>
    /// <param name="configDirectory">Usually the "config" folder next to the launcher exe.</param>
    /// <param name="launcherDirectory">The launcher's folder; the install folder is relative to it.</param>
    public static ConfigBundle Load(string configDirectory, string launcherDirectory)
    {
        List<string> warnings = [];

        LauncherConfig config = ReadOrDefault(Path.Combine(configDirectory, ConfigFileName), () => new LauncherConfig(), warnings);
        config.Channels = new Dictionary<string, string>(config.Channels ?? [], StringComparer.OrdinalIgnoreCase);
        config.ProtectedPaths ??= [];
        config.StatusChecks ??= [];
        config.Launch ??= new LaunchSettings();
        config.License ??= new LicenseSettings();
        config.MaxParallelDownloads = Math.Clamp(config.MaxParallelDownloads, 1, 16);

        // Theme: used only when it passes the same checks as on the website.
        LauncherTheme theme = new();
        bool hasCustomTheme = false;
        string themePath = Path.Combine(configDirectory, ThemeFileName);
        if (File.Exists(themePath))
        {
            LauncherTheme? loaded = ReadOrDefault<LauncherTheme?>(themePath, () => null, warnings);
            if (loaded is not null)
            {
                loaded.Links ??= [];
                loaded.News ??= [];
                List<string> errors = ThemeValidator.Validate(loaded);
                if (errors.Count == 0)
                {
                    theme = loaded;
                    hasCustomTheme = true;
                }
                else
                {
                    warnings.Add($"{ThemeFileName} was not used: {string.Join(" ", errors)}");
                }
            }
        }
        else
        {
            theme.Name = config.ProductName;
        }

        // Extensions: invalid entries are dropped one by one.
        List<LauncherExtension> extensions = [];
        string extensionsPath = Path.Combine(configDirectory, ExtensionsFileName);
        if (File.Exists(extensionsPath))
        {
            ExtensionManifest? manifest = ReadOrDefault<ExtensionManifest?>(extensionsPath, () => null, warnings);
            if (manifest is not null)
                extensions = ExtensionValidator.FilterValid(manifest, warnings);
        }

        // Install folder: relative to the launcher, and never outside a sensible place.
        string installDirectory = string.IsNullOrWhiteSpace(config.InstallDirectory)
            ? launcherDirectory
            : Path.GetFullPath(Path.Combine(launcherDirectory, config.InstallDirectory));

        if (config.RequireSignedManifest && string.IsNullOrWhiteSpace(config.ManifestPublicKey))
            warnings.Add("requireSignedManifest is on but manifestPublicKey is empty, so no update can be accepted.");

        return new ConfigBundle
        {
            ConfigDirectory = configDirectory,
            Config = config,
            Theme = theme,
            HasCustomTheme = hasCustomTheme,
            Extensions = extensions,
            LicensePath = Path.Combine(configDirectory, LicenseFileName),
            Warnings = warnings,
            InstallDirectory = installDirectory,
        };
    }

    private static T ReadOrDefault<T>(string path, Func<T> fallback, List<string> warnings)
    {
        if (!File.Exists(path))
            return fallback();

        try
        {
            return Json.Deserialize<T>(File.ReadAllBytes(path)) ?? fallback();
        }
        catch (Exception ex)
        {
            warnings.Add($"{Path.GetFileName(path)} could not be read: {ex.Message}");
            return fallback();
        }
    }
}
