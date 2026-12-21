// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Durnek.Launcher.Core.Configuration;
using Durnek.Launcher.Core.Patching;
using Durnek.Launcher.Core.Patreon;

namespace Durnek.Launcher;

/// <summary>
/// "Log in with Patreon" (launcher.json "patreon": { "project": "…" }): a header button that logs
/// the player in through the Durnek site, and a download source that sends the Patreon token with
/// requests to the Durnek Hosting site. Players whose pledge ended keep what is installed and can
/// still press Play; they just get no new builds from patrons-only channels.
/// </summary>
public partial class MainWindow
{
    private PatreonClient? _patreon;
    private Button? _patreonButton;
    private string _patronName = "";

    private bool PatreonEnabled => _bundle.Config.Patreon is { Project.Length: > 0 };

    /// <summary>Adds the header button (before the theme builds the header, so both layouts show it).</summary>
    private void SetUpPatreon()
    {
        if (!PatreonEnabled)
            return;
        _patreon = new PatreonClient(_bundle.Config.Patreon!, s_http);
        _patreonButton = new Button { Style = (Style)FindResource("GhostButton"), ToolTip = "Patrons get the builds for their tier" };
        _patreonButton.Click += async (_, _) => await PatreonButtonClickAsync();
        UpdatePatreonButton();
        _headerExtensions.Insert(0, _patreonButton);
    }

    private void UpdatePatreonButton()
    {
        if (_patreonButton is null)
            return;
        string? session = ReadUserSettings().PatreonSession;
        _patreonButton.Content = session is null ? "Log in with Patreon"
            : _patronName.Length > 0 ? $"Patreon: {_patronName}" : "Patreon: logged in";
    }

    private async Task PatreonButtonClickAsync()
    {
        if (_patreon is null || _busy)
            return;
        UserSettings settings = ReadUserSettings();
        if (settings.PatreonSession is not null)
        {
            if (MessageBox.Show(this, "Log out of Patreon on this computer?", Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
            settings.PatreonSession = null;
            TryWriteUserSettings(settings);
            _patronName = "";
            UpdatePatreonButton();
            return;
        }

        SetStatus("Finish logging in with Patreon in your browser...", 0);
        string? session = await _patreon.LoginAsync(CancellationToken.None);
        if (session is null)
        {
            SetStatus("Patreon login was not finished.", 0);
            return;
        }
        settings.PatreonSession = session;
        TryWriteUserSettings(settings);
        UpdatePatreonButton();
        await RunUpdateAsync(fullCheck: false);
    }

    /// <summary>The download source for this update: with the Patreon token when the player is logged in.</summary>
    private async Task<IPatchSource> DownloadSourceAsync(string manifestUrl)
    {
        if (_patreon is null || !Uri.TryCreate(manifestUrl, UriKind.Absolute, out Uri? manifestUri))
            return new PatchSource();
        UserSettings settings = ReadUserSettings();
        if (settings.PatreonSession is null)
            return new PatchSource();

        (PatreonTokenState state, PatreonAccess? access, string? message) = await _patreon.GetAccessAsync(settings.PatreonSession, CancellationToken.None);
        switch (state)
        {
            case PatreonTokenState.Ok:
                _patronName = access!.Patron;
                UpdatePatreonButton();
                HttpClient client = new(new BearerForHostHandler(manifestUri.Host, access.Token)) { Timeout = TimeSpan.FromMinutes(30) };
                client.DefaultRequestHeaders.UserAgent.ParseAdd("DurnekLauncher/1.1");
                return new PatchSource(client);
            case PatreonTokenState.Ended:
                settings.PatreonSession = null;
                TryWriteUserSettings(settings);
                _patronName = "";
                UpdatePatreonButton();
                MessageBox.Show(this, (message ?? "Your Patreon login ended.") + "\n\nWhat you have installed keeps working.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
                return new PatchSource();
            default:
                return new PatchSource();
        }
    }
}
