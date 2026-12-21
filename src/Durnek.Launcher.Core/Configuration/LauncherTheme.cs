// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Text.RegularExpressions;

namespace Durnek.Launcher.Core.Configuration;

/// <summary>
/// The look of the launcher, as exported by the designer at launcher.mydurnek.com
/// (<c>launcher-theme.json</c>). Field names and allowed values match the website's
/// <c>src/types/launcher.ts</c> and <c>src/utils/themeSchema.ts</c>, so an exported file
/// works without changes. See docs/theme-format.md.
/// </summary>
public sealed class LauncherTheme
{
    /// <summary>Theme id from the designer.</summary>
    public string Id { get; set; } = "default";
    /// <summary>App or game name shown in the header.</summary>
    public string Name { get; set; } = "My App";
    /// <summary>One line under the name.</summary>
    public string Tagline { get; set; } = "Always up to date.";
    /// <summary>Up to three letters shown in the logo badge when there is no logo image.</summary>
    public string Monogram { get; set; } = "DL";
    /// <summary>Version text shown in the header, for example "Build 1.4.2".</summary>
    public string VersionLabel { get; set; } = "";

    /// <summary>
    /// "game" (rich layout: hero art, news, server status), "hub" (panel layout: tabbed header,
    /// framed hero card with status and facts, servers and news cards, full-width play bar) or
    /// "business" (clean layout: name, version, release notes and one button). Missing means "game".
    /// </summary>
    public string? Style { get; set; }

    /// <summary>Optional one-line notice under the hub layout (copyright, trademark or fan-project note).</summary>
    public string? FooterText { get; set; }

    /// <summary>Background image: a path relative to the config folder ("/images/bg.jpg" or "images/bg.jpg"), an https URL, or a data:image URL.</summary>
    public string BackgroundImage { get; set; } = "";

    /// <summary>Main brand color (#RRGGBB).</summary>
    public string AccentColor { get; set; } = "#4DA3FF";
    /// <summary>Window background color.</summary>
    public string BackgroundColor { get; set; } = "#101319";
    /// <summary>Card color.</summary>
    public string SurfaceColor { get; set; } = "#181C24";
    /// <summary>Main text color.</summary>
    public string TextColor { get; set; } = "#EEF1F6";
    /// <summary>Secondary text color.</summary>
    public string MutedTextColor { get; set; } = "#9AA4B2";

    /// <summary>Corner radius of cards and buttons, 0-24.</summary>
    public double BorderRadius { get; set; } = 8;
    /// <summary>Card opacity, 0.2-1.</summary>
    public double SurfaceOpacity { get; set; } = 0.86;
    /// <summary>Darkening over the background image, 0.1-0.95.</summary>
    public double ScrimOpacity { get; set; } = 0.6;
    /// <summary>Blur of the background image, 0-16.</summary>
    public double BackgroundBlur { get; set; }

    /// <summary>outfit | cinzel | barlow | manrope.</summary>
    public string FontPairing { get; set; } = "outfit";
    /// <summary>solid | outlined | beveled.</summary>
    public string ButtonStyle { get; set; } = "solid";
    /// <summary>Text of the main button.</summary>
    public string PlayButtonLabel { get; set; } = "Launch";
    /// <summary>classic | compact | widescreen.</summary>
    public string ShellSize { get; set; } = "classic";
    /// <summary>bottom | right | hidden.</summary>
    public string NewsPlacement { get; set; } = "bottom";
    /// <summary>right | left | center.</summary>
    public string PlayAlignment { get; set; } = "right";
    /// <summary>frameless | minimal | classic.</summary>
    public string ChromeStyle { get; set; } = "minimal";
    /// <summary>tactical-hub | classic-banner (optional).</summary>
    public string? LayoutStyle { get; set; }
    /// <summary>hairline | beveled | none (optional).</summary>
    public string? BorderStyle { get; set; }
    /// <summary>right | left | compact (optional). Compact hides the sidebar.</summary>
    public string? SidebarLayout { get; set; }
    /// <summary>Which sidebar cards are shown (optional).</summary>
    public SidebarWidgetConfig? SidebarWidgets { get; set; }
    /// <summary>compact | standard | tall (optional).</summary>
    public string? WindowHeightMode { get; set; }
    /// <summary>App icon (PNG/ICO path or data URL), used for the window icon and logo badge.</summary>
    public string? AppIconImage { get; set; }
    /// <summary>SVG logo from the designer. WPF cannot draw SVG, so the launcher falls back to the app icon or monogram.</summary>
    public string? LogoSvgImage { get; set; }
    /// <summary>Patch safety options from the designer (optional).</summary>
    public SafetyConfig? SafetyConfig { get; set; }
    /// <summary>Show a one-line bar with the latest news title.</summary>
    public bool ShowPatchNotesTicker { get; set; }
    /// <summary>Show the release channel selector (needs channels in launcher.json).</summary>
    public bool ShowChannelSelector { get; set; }
    /// <summary>Header links.</summary>
    public List<LauncherLinkItem> Links { get; set; } = [];
    /// <summary>News or release notes.</summary>
    public List<LauncherNewsItem> News { get; set; } = [];

    /// <summary>Optional manifest URL, used when launcher.json has none (the export README mentions it here).</summary>
    public string? ManifestUrl { get; set; }

    /// <summary>True for the clean business layout.</summary>
    public bool IsBusinessStyle => string.Equals(Style, "business", StringComparison.OrdinalIgnoreCase);

    /// <summary>True for the hub (panel) layout.</summary>
    public bool IsHubStyle => string.Equals(Style, "hub", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Header link.</summary>
public sealed class LauncherLinkItem
{
    /// <summary>Link id.</summary>
    public string Id { get; set; } = "";
    /// <summary>Button text.</summary>
    public string Label { get; set; } = "";
    /// <summary>https://, http:// or mailto: URL.</summary>
    public string Url { get; set; } = "";
    /// <summary>Shown greyed out with a SOON tag.</summary>
    public bool? Soon { get; set; }
    /// <summary>Not shown.</summary>
    public bool? Hidden { get; set; }
}

/// <summary>News or release-notes entry.</summary>
public sealed class LauncherNewsItem
{
    /// <summary>Entry id.</summary>
    public string Id { get; set; } = "";
    /// <summary>Free-text date, for example "16 Dec".</summary>
    public string Date { get; set; } = "";
    /// <summary>Headline.</summary>
    public string Title { get; set; } = "";
    /// <summary>One or two sentences.</summary>
    public string Summary { get; set; } = "";
}

/// <summary>Sidebar cards that can be switched on and off in the designer.</summary>
public sealed class SidebarWidgetConfig
{
    /// <summary>Status lights for the servers in launcher.json.</summary>
    public bool Servers { get; set; } = true;
    /// <summary>Licence / account card.</summary>
    public bool Account { get; set; } = true;
    /// <summary>Latest release notes card.</summary>
    public bool PatchNotes { get; set; } = true;
    /// <summary>Links card.</summary>
    public bool Community { get; set; } = true;
}

/// <summary>Patch safety options from the designer.</summary>
public sealed class SafetyConfig
{
    /// <summary>Paths the patcher never writes or removes. Added to launcher.json's list.</summary>
    public List<string> ProtectedPaths { get; set; } = [];

    /// <summary>
    /// "Require a signed manifest". The designer calls it Ed25519; this launcher signs and checks
    /// with ECDSA P-256 (built into .NET). See docs/patch-manifest.md.
    /// </summary>
    public bool VerifyEd25519 { get; set; }

    /// <summary>Put files back when an update fails.</summary>
    public bool RollbackOnFailure { get; set; } = true;
}

/// <summary>
/// Validation of <see cref="LauncherTheme"/>, the same rules as the website's <c>validateTheme</c>.
/// A theme with errors is not used; the launcher falls back to its built-in look.
/// </summary>
public static partial class ThemeValidator
{
    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();

    private static readonly string[] s_fontPairings = ["outfit", "cinzel", "barlow", "manrope"];
    private static readonly string[] s_buttonStyles = ["solid", "outlined", "beveled"];
    private static readonly string[] s_shellSizes = ["classic", "compact", "widescreen"];
    private static readonly string[] s_newsPlacements = ["bottom", "right", "hidden"];
    private static readonly string[] s_playAlignments = ["right", "left", "center"];
    private static readonly string[] s_chromeStyles = ["frameless", "minimal", "classic"];
    private static readonly string[] s_styles = ["game", "hub", "business"];

    /// <summary>Longest footerText accepted, the same as the website.</summary>
    public const int MaxFooterTextLength = 240;

    /// <summary>True when <paramref name="value"/> is a #RRGGBB color.</summary>
    public static bool IsHexColor(string? value) => value is not null && HexColor().IsMatch(value);

    /// <summary>Returns every problem found. An empty list means the theme can be used.</summary>
    public static List<string> Validate(LauncherTheme theme)
    {
        List<string> errors = [];

        void RequireText(string? value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
                errors.Add($"{name} must be a non-empty string.");
        }

        RequireText(theme.Id, "id");
        RequireText(theme.Name, "name");
        RequireText(theme.Tagline, "tagline");
        RequireText(theme.Monogram, "monogram");
        RequireText(theme.VersionLabel, "versionLabel");
        RequireText(theme.PlayButtonLabel, "playButtonLabel");

        foreach ((string name, string value) in new[]
        {
            ("accentColor", theme.AccentColor), ("backgroundColor", theme.BackgroundColor),
            ("surfaceColor", theme.SurfaceColor), ("textColor", theme.TextColor), ("mutedTextColor", theme.MutedTextColor),
        })
        {
            if (!IsHexColor(value))
                errors.Add($"{name} must be a 6-digit hex color (for example #E5AC4A).");
        }

        if (theme.BorderRadius is < 0 or > 24)
            errors.Add("borderRadius must be a number between 0 and 24.");
        if (theme.SurfaceOpacity is < 0.2 or > 1)
            errors.Add("surfaceOpacity must be between 0.2 and 1.");
        if (theme.ScrimOpacity is < 0.1 or > 0.95)
            errors.Add("scrimOpacity must be between 0.1 and 0.95.");
        if (theme.BackgroundBlur is < 0 or > 16)
            errors.Add("backgroundBlur must be between 0 and 16.");

        CheckOneOf(theme.FontPairing, s_fontPairings, "fontPairing", errors);
        CheckOneOf(theme.ButtonStyle, s_buttonStyles, "buttonStyle", errors);
        CheckOneOf(theme.ShellSize, s_shellSizes, "shellSize", errors);
        CheckOneOf(theme.NewsPlacement, s_newsPlacements, "newsPlacement", errors);
        CheckOneOf(theme.PlayAlignment, s_playAlignments, "playAlignment", errors);
        CheckOneOf(theme.ChromeStyle, s_chromeStyles, "chromeStyle", errors);
        if (theme.Style is not null)
            CheckOneOf(theme.Style, s_styles, "style", errors);

        if (theme.FooterText is { Length: > MaxFooterTextLength })
            errors.Add($"footerText must be at most {MaxFooterTextLength} characters.");

        if (!IsSafeImageSource(theme.BackgroundImage))
            errors.Add("backgroundImage must be a local path, https URL, or uploaded image data URL.");

        return errors;
    }

    /// <summary>Local path, https URL or data:image URL - the same sources the website allows.</summary>
    public static bool IsSafeImageSource(string? source)
    {
        string value = source?.Trim() ?? "";
        if (value.Length == 0)
            return false;
        return value.StartsWith('/')
            || value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || (!value.Contains(':') && !value.Contains(".."));
    }

    private static void CheckOneOf(string? value, string[] allowed, string name, List<string> errors)
    {
        if (value is null || !allowed.Contains(value, StringComparer.Ordinal))
            errors.Add($"{name} must be one of: {string.Join(", ", allowed)}.");
    }
}
