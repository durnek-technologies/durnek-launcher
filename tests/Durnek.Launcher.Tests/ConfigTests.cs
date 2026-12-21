// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial

using System.Net;
using System.Text;
using Durnek.Launcher.Core.Configuration;
using Durnek.Launcher.Core.Licensing;
using Durnek.Launcher.Core.Util;

namespace Durnek.Launcher.Tests;

/// <summary>Theme, extensions, config loading, licence checks and path safety.</summary>
public sealed class ConfigTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "durnek-config-" + Guid.NewGuid().ToString("N"));

    public ConfigTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private static string RepoFile(string relative)
    {
        string? folder = AppContext.BaseDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "DurnekLauncher.sln")))
            folder = Path.GetDirectoryName(folder);
        return Path.Combine(folder ?? throw new InvalidOperationException("repo root not found"), relative);
    }

    [Fact]
    public void ExampleConfig_LoadsWithoutWarnings()
    {
        string config = RepoFile("examples/config");
        ConfigBundle bundle = ConfigBundle.Load(config, _root);

        Assert.Empty(bundle.Warnings);
        Assert.True(bundle.HasCustomTheme);
        Assert.NotEmpty(bundle.Extensions);
        Assert.False(string.IsNullOrEmpty(bundle.GetManifestUrl(null)));
    }

    [Fact]
    public void Theme_FromTheWebsiteFormat_Validates()
    {
        // Shape of a launcher.mydurnek.com export, including fields the launcher only passes through.
        string json = """
            {
              "id": "ironpeak-citadel", "name": "Ironpeak Citadel", "tagline": "Carve the deep halls.",
              "monogram": "IC", "versionLabel": "Build 1.4.2", "style": "game",
              "backgroundImage": "/images/ironpeak.jpg",
              "accentColor": "#E5AC4A", "backgroundColor": "#101319", "surfaceColor": "#181C24",
              "textColor": "#EEF1F6", "mutedTextColor": "#9AA4B2",
              "borderRadius": 8, "surfaceOpacity": 0.86, "scrimOpacity": 0.62, "backgroundBlur": 0,
              "fontPairing": "cinzel", "buttonStyle": "beveled", "playButtonLabel": "Play Game",
              "shellSize": "classic", "newsPlacement": "bottom", "playAlignment": "right", "chromeStyle": "minimal",
              "layoutStyle": "tactical-hub", "showPatchNotesTicker": true, "showChannelSelector": true,
              "sidebarWidgets": { "servers": true, "account": true, "patchNotes": true, "community": false },
              "safetyConfig": { "protectedPaths": ["saves/"], "verifyEd25519": true, "rollbackOnFailure": true },
              "links": [ { "id": "l1", "label": "Patch Notes", "url": "https://example.com/notes" } ],
              "news": [ { "id": "n1", "date": "16 Dec", "title": "Update", "summary": "Small fixes." } ],
              "somethingNew": 42
            }
            """;
        LauncherTheme theme = Json.Deserialize<LauncherTheme>(json)!;

        Assert.Empty(ThemeValidator.Validate(theme));
        Assert.False(theme.IsBusinessStyle);
        Assert.True(theme.SafetyConfig!.VerifyEd25519);
    }

    [Theory]
    [InlineData("game", false, false)]
    [InlineData("hub", true, false)]
    [InlineData("HUB", true, false)]
    [InlineData("business", false, true)]
    [InlineData(null, false, false)]
    public void Theme_Style_PicksTheLayout(string? style, bool hub, bool business)
    {
        LauncherTheme theme = Json.Deserialize<LauncherTheme>(MinimalTheme(style is null ? "" : $"\"style\": \"{style.ToLowerInvariant()}\",", ""))!;
        theme.Style = style;

        Assert.Equal(hub, theme.IsHubStyle);
        Assert.Equal(business, theme.IsBusinessStyle);
        if (style is null || string.Equals(style, style.ToLowerInvariant(), StringComparison.Ordinal))
            Assert.Empty(ThemeValidator.Validate(theme));
    }

    [Theory]
    [InlineData("examples/themes/hub-theme.json", "hub")]
    [InlineData("examples/themes/business-theme.json", "business")]
    [InlineData("examples/config/launcher-theme.json", "game")]
    public void ExampleThemes_Validate(string path, string style)
    {
        LauncherTheme theme = Json.Deserialize<LauncherTheme>(File.ReadAllText(RepoFile(path)))!;

        Assert.Empty(ThemeValidator.Validate(theme));
        Assert.Equal(style, theme.Style);
    }

    [Fact]
    public void Theme_HubWithFooterText_Validates_AndLongFooterIsRejected()
    {
        LauncherTheme theme = Json.Deserialize<LauncherTheme>(MinimalTheme("\"style\": \"hub\",", "\"footerText\": \"My Studio. All rights reserved.\","))!;
        Assert.True(theme.IsHubStyle);
        Assert.Equal("My Studio. All rights reserved.", theme.FooterText);
        Assert.Empty(ThemeValidator.Validate(theme));

        theme.FooterText = new string('x', ThemeValidator.MaxFooterTextLength + 1);
        Assert.Contains(ThemeValidator.Validate(theme), e => e.StartsWith("footerText", StringComparison.Ordinal));
    }

    private static string MinimalTheme(string style, string extra) => $$"""
        {
          "id": "t", "name": "Test", "tagline": "Hi.", "monogram": "T", "versionLabel": "Build 1",
          {{style}} {{extra}}
          "backgroundImage": "/images/bg.jpg",
          "accentColor": "#A06BFF", "backgroundColor": "#14161C", "surfaceColor": "#1C2029",
          "textColor": "#EEF1F6", "mutedTextColor": "#9AA4B2",
          "borderRadius": 6, "surfaceOpacity": 0.9, "scrimOpacity": 0.5, "backgroundBlur": 0,
          "fontPairing": "barlow", "buttonStyle": "solid", "playButtonLabel": "Play",
          "shellSize": "classic", "newsPlacement": "bottom", "playAlignment": "right", "chromeStyle": "minimal",
          "links": [], "news": []
        }
        """;

    [Fact]
    public void Theme_WithBadValues_IsRejected()
    {
        LauncherTheme theme = new() { VersionLabel = "1", AccentColor = "orange", BorderRadius = 99, FontPairing = "comic", Style = "retro", BackgroundImage = "javascript:alert(1)" };
        List<string> errors = ThemeValidator.Validate(theme);

        Assert.Contains(errors, e => e.StartsWith("accentColor", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.StartsWith("borderRadius", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.StartsWith("fontPairing", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.StartsWith("style", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.StartsWith("backgroundImage", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("open_url", "https://example.com", true)]
    [InlineData("open_url", "file:///c:/windows", false)]
    [InlineData("clear_folder", "ShaderCache/", true)]
    [InlineData("clear_folder", "saves/", false)]
    [InlineData("clear_folder", "../cache", false)]
    [InlineData("run_script", "mods/manager.bat", true)]
    [InlineData("run_script", "bin/tool.bat", false)]
    [InlineData("launch_exe", "C:/Windows/system32/cmd.exe", false)]
    [InlineData("launch_exe", "tools/config.exe", false)]
    [InlineData("launch_exe", "tools/editor.exe", true)]
    [InlineData("toggle_flag", "safe_mode", true)]
    [InlineData("toggle_flag", "rm -rf", false)]
    [InlineData("run_script", "mods/a.bat & calc", false)]
    public void Extensions_FollowTheWebsiteSafetyRules(string type, string target, bool valid)
    {
        LauncherExtension extension = new()
        {
            Id = "ext-test",
            Label = "Test",
            Placement = "dock_button",
            Action = new ExtensionAction { Type = type, Target = target },
        };
        Assert.Equal(valid, ExtensionValidator.Validate(extension).Count == 0);
    }

    [Fact]
    public void SafePath_KeepsPathsInsideTheInstallFolder()
    {
        Assert.Throws<InvalidOperationException>(() => SafePath.Combine(_root, "../outside.txt"));
        Assert.StartsWith(_root, SafePath.Combine(_root, "Data/file.bin"), StringComparison.OrdinalIgnoreCase);
        Assert.True(SafePath.IsProtected("Saves/slot.dat", ["saves"]));
        Assert.True(SafePath.IsProtected(".durnek/state.json", []));
        Assert.False(SafePath.IsProtected("savestate.dll", ["saves"]));
    }

    [Fact]
    public async Task License_ValidOnline_ThenTrustedOffline()
    {
        string licensePath = WriteLicense();
        string cache = Path.Combine(_root, "license-check.json");

        LicenseVerifier online = new(new HttpClient(new FakeHandler(HttpStatusCode.OK, """{"valid":true}""")), "https://example.test/verify", cache, 30);
        Assert.Equal(LicenseState.Valid, (await online.CheckAsync(licensePath, true)).State);

        LicenseVerifier offline = new(new HttpClient(new FakeHandler(null, "")), "https://example.test/verify", cache, 30);
        LicenseStatus status = await offline.CheckAsync(licensePath, true);
        Assert.Equal(LicenseState.ValidOffline, status.State);
        Assert.True(status.IsCommercial);
    }

    [Fact]
    public async Task License_Missing_Invalid_AndNeverConfirmedOffline()
    {
        string cache = Path.Combine(_root, "license-check.json");
        LicenseVerifier offline = new(new HttpClient(new FakeHandler(null, "")), "https://example.test/verify", cache, 30);
        Assert.Equal(LicenseState.Unlicensed, (await offline.CheckAsync(Path.Combine(_root, "none.json"), true)).State);
        Assert.Equal(LicenseState.Unverified, (await offline.CheckAsync(WriteLicense(), true)).State);

        LicenseVerifier rejecting = new(new HttpClient(new FakeHandler(HttpStatusCode.OK, """{"valid":false}""")), "https://example.test/verify", cache, 30);
        Assert.Equal(LicenseState.Invalid, (await rejecting.CheckAsync(WriteLicense(), true)).State);
    }

    [Fact]
    public async Task License_Tier_DecidesThePoweredByBadge()
    {
        string cache = Path.Combine(_root, "license-check.json");

        // Free export: valid, but the badge stays.
        LicenseVerifier free = new(new HttpClient(new FakeHandler(HttpStatusCode.OK, """{"valid":true,"tier":"free"}""")), "https://example.test/verify", cache, 30);
        LicenseStatus freeStatus = await free.CheckAsync(WriteLicense("free"), true);
        Assert.Equal(LicenseState.Valid, freeStatus.State);
        Assert.False(freeStatus.IsCommercial);
        Assert.True(freeStatus.ShowPoweredByBadge);

        // Commercial export: no badge, also offline within the grace period.
        LicenseVerifier paid = new(new HttpClient(new FakeHandler(HttpStatusCode.OK, """{"valid":true,"tier":"commercial"}""")), "https://example.test/verify", cache, 30);
        string commercialPath = WriteLicense("commercial");
        Assert.False((await paid.CheckAsync(commercialPath, true)).ShowPoweredByBadge);
        LicenseVerifier offline = new(new HttpClient(new FakeHandler(null, "")), "https://example.test/verify", cache, 30);
        Assert.False((await offline.CheckAsync(commercialPath, true)).ShowPoweredByBadge);

        // No licence file, or never confirmed: badge.
        Assert.True((await offline.CheckAsync(Path.Combine(_root, "missing.json"), true)).ShowPoweredByBadge);
        File.Delete(cache);
        Assert.True((await offline.CheckAsync(commercialPath, true)).ShowPoweredByBadge);
    }

    private string WriteLicense(string? tier = null)
    {
        string path = Path.Combine(_root, "durnek-license.json");
        File.WriteAllText(path, $$"""
            { "licenseId": "lic_123", "product": "Durnek Launcher Designer + Launcher Export", "licensee": "dev@example.com",
              "issuedAt": "2026-12-20T00:00:00.000Z", "terms": "https://launcher.mydurnek.com/terms", "signature": "abc123"{{(tier is null ? "" : $", \"tier\": \"{tier}\"")}} }
            """);
        return path;
    }

    // Answers every request with a fixed response, or fails like a missing network when status is null.
    private sealed class FakeHandler(HttpStatusCode? status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (status is null)
                throw new HttpRequestException("offline");
            return Task.FromResult(new HttpResponseMessage(status.Value) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
