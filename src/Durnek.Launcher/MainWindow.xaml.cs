// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Durnek.Launcher.Core.Configuration;
using Durnek.Launcher.Core.Extensions;
using Durnek.Launcher.Core.Licensing;
using Durnek.Launcher.Core.Patching;
using Durnek.Launcher.Core.Status;
using Durnek.Launcher.Core.Util;
using Path = System.IO.Path;

namespace Durnek.Launcher;

/// <summary>
/// The launcher window and its start-up flow:
/// <list type="number">
/// <item>Load the config folder (settings, theme, extensions, licence) and apply the theme.</item>
/// <item>Check the licence and the servers in the background.</item>
/// <item>Fetch the manifest, update the launcher itself if a newer one is published, then check and
/// update the app's files (asking first, unless switched off).</item>
/// <item>Unlock the main button. It always starts the app, even when an update failed or was declined,
/// so an offline update server never locks users out.</item>
/// </list>
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "The update CancellationTokenSource is disposed when each update ends.")]
public partial class MainWindow : Window, IExtensionHost
{
    private static readonly HttpClient s_http = new() { Timeout = TimeSpan.FromSeconds(15) };

    private readonly StackPanel _serverList = new();
    private readonly TextBlock _licenseText = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly WrapPanel _sidebarExtensions = new();
    private readonly List<Button> _headerExtensions = [];
    private readonly List<(StatusCheck Check, Ellipse Light, TextBlock State)> _serverRows = [];

    private ConfigBundle _bundle = null!;
    private ExtensionRunner _extensions = null!;
    private PatchEngine? _engine;
    private CancellationTokenSource? _updateCancel;
    private DispatcherTimer? _statusTimer;
    private string _channel = "";
    private bool _busy;
    private bool _loadingChannels;

    private static string LauncherDirectory => AppContext.BaseDirectory;
    private string UserSettingsPath => Path.Combine(_bundle.InstallDirectory, SafePath.DataFolderName, "user.json");

    /// <summary>Creates the window.</summary>
    public MainWindow()
    {
        InitializeComponent();
    }

    #region Start-up

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _bundle = ConfigBundle.Load(Path.Combine(LauncherDirectory, "config"), LauncherDirectory);
        Directory.CreateDirectory(_bundle.InstallDirectory);
        _extensions = new ExtensionRunner(_bundle.InstallDirectory, this);

        BuildExtensionButtons();
        SetUpPatreon();
        BuildServerRows();
        ApplyTheme(_bundle);
        LoadChannels();

        if (_bundle.Warnings.Count > 0)
            Debug.WriteLine(string.Join(Environment.NewLine, _bundle.Warnings));

        StartStatusChecks();
        _ = CheckLicenseAsync();
        await RunUpdateAsync(fullCheck: false);
    }

    // The channel the user picked last time, or the default one.
    private void LoadChannels()
    {
        UserSettings settings = ReadUserSettings();
        Dictionary<string, string> channels = _bundle.Config.Channels;
        _channel = settings.Channel is not null && channels.ContainsKey(settings.Channel) ? settings.Channel : _bundle.Config.DefaultChannel;

        if (!_bundle.Theme.ShowChannelSelector || channels.Count < 2)
            return;

        _loadingChannels = true;
        foreach (string name in channels.Keys)
            ChannelBox.Items.Add(name);
        ChannelBox.SelectedItem = channels.Keys.FirstOrDefault(k => k.Equals(_channel, StringComparison.OrdinalIgnoreCase));
        ChannelBox.Visibility = Visibility.Visible;
        _loadingChannels = false;
    }

    #endregion

    #region Updating

    /// <summary>
    /// Checks for updates and installs them. <paramref name="fullCheck"/> (Repair) hashes every file.
    /// </summary>
    private async Task RunUpdateAsync(bool fullCheck)
    {
        string manifestUrl = _bundle.GetManifestUrl(_channel);
        if (string.IsNullOrWhiteSpace(manifestUrl))
        {
            SetStatus("Ready.", 1);
            HeroEyebrow.Text = "";
            SetBusy(false);
            return;
        }

        SetBusy(true);
        _updateCancel = new CancellationTokenSource();
        CancellationToken token = _updateCancel.Token;
        HeroEyebrow.Text = fullCheck ? "REPAIRING" : "CHECKING FOR UPDATES";

        try
        {
            _engine = new PatchEngine(new PatchEngineOptions
            {
                InstallDirectory = _bundle.InstallDirectory,
                ManifestUrl = manifestUrl,
                PublicKey = _bundle.Config.ManifestPublicKey,
                RequireSignature = _bundle.RequireSignedManifest,
                ProtectedPaths = _bundle.ProtectedPaths,
                RollbackOnFailure = _bundle.RollbackOnFailure,
                MaxParallelDownloads = _bundle.Config.MaxParallelDownloads,
                Source = await DownloadSourceAsync(manifestUrl),
            });
            _engine.Progress += OnProgress;

            PatchManifest manifest = await _engine.LoadManifestAsync(token);
            PatchPlan plan = await _engine.PlanAsync(fullCheck, token);

            // 1. The launcher itself, when a newer one is published.
            if (plan.SelfUpdate is not null && _bundle.Config.SelfUpdate)
            {
                SetStatus("Updating the launcher...", 0);
                if (await SelfUpdater.UpdateAndRestartAsync(_engine, plan.SelfUpdate, [], token))
                {
                    Application.Current.Shutdown();
                    return;
                }
                SetStatus("The launcher could not update itself. It will try again next time.", 0);
            }

            // 2. The app's files.
            if (plan.IsUpToDate)
            {
                SetStatus("You are up to date.", 1);
                HeroEyebrow.Text = string.IsNullOrEmpty(manifest.Version) ? "UP TO DATE" : $"VERSION {manifest.Version}";
                return;
            }

            string files = plan.Files.Count == 1 ? "1 file" : $"{plan.Files.Count} files";
            if (_bundle.Config.AskBeforeDownload && plan.DownloadBytes > 0)
            {
                MessageBoxResult answer = MessageBox.Show(this,
                    $"An update is available{(string.IsNullOrEmpty(manifest.Version) ? "" : $" (version {manifest.Version})")}.\n\n" +
                    $"{files} will be updated, downloading {ByteFormat.Size(plan.DownloadBytes)}.\n\nDownload it now?",
                    "Update available", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (answer != MessageBoxResult.Yes)
                {
                    SetStatus("Update postponed. Press Repair when you want to download it.", 0);
                    HeroEyebrow.Text = "UPDATE AVAILABLE";
                    return;
                }
            }

            HeroEyebrow.Text = "UPDATING";
            PatchResult result = await _engine.ApplyAsync(plan, token);
            SetStatus(result.Message, result.Success ? 1 : 0);
            HeroEyebrow.Text = result.Success ? $"VERSION {manifest.Version}".TrimEnd() : "UPDATE FAILED";
        }
        catch (PatchException ex)
        {
            SetStatus(ex.Message, 0);
            HeroEyebrow.Text = "";
        }
        catch (OperationCanceledException)
        {
            SetStatus("Cancelled. Nothing was changed.", 0);
            HeroEyebrow.Text = "";
        }
        finally
        {
            if (_engine is not null)
                _engine.Progress -= OnProgress;
            _updateCancel?.Dispose();
            _updateCancel = null;
            EtaText.Text = "";
            SetBusy(false);
        }
    }

    // Progress comes from worker threads; the UI is updated on its own thread.
    private void OnProgress(PatchProgress progress)
    {
        Dispatcher.BeginInvoke(() =>
        {
            // A report that arrives after the update finished must not overwrite the final status.
            if (!_busy)
                return;
            StatusText.Text = progress.Message;
            Progress.Value = progress.Fraction;
            EtaText.Text = progress.Remaining is { } left ? $"{ByteFormat.Duration(left)} left" : "";
        });
    }

    private void SetStatus(string text, double progress)
    {
        StatusText.Text = text;
        Progress.Value = progress;
    }

    // While busy, the main button is locked and Repair turns into Cancel.
    private void SetBusy(bool busy)
    {
        _busy = busy;
        PlayButton.IsEnabled = !busy;
        RepairButton.Content = busy ? "Cancel" : "Repair";
        ChannelBox.IsEnabled = !busy;
        UpdateHubStatus();
    }

    #endregion

    #region Buttons

    private void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        LaunchSettings launch = _bundle.Config.Launch;
        if (string.IsNullOrWhiteSpace(launch.Path))
        {
            MessageBox.Show(this, "No program is set up to start. Set \"launch.path\" in config/launcher.json.", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            string exe = SafePath.Combine(_bundle.InstallDirectory, SafePath.Normalize(launch.Path));
            string workingDirectory = string.IsNullOrWhiteSpace(launch.WorkingDirectory)
                ? Path.GetDirectoryName(exe)!
                : SafePath.Combine(_bundle.InstallDirectory, SafePath.Normalize(launch.WorkingDirectory));

            string arguments = launch.Arguments;
            if (launch.PassFlagsAsArguments)
            {
                foreach (string flag in _extensions.GetEnabledFlags())
                    arguments += $" --durnek-flag={flag}";
            }

            Process.Start(new ProcessStartInfo(exe, arguments.Trim()) { WorkingDirectory = workingDirectory, UseShellExecute = false });
            if (launch.CloseLauncherOnLaunch)
                Close();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or IOException)
        {
            MessageBox.Show(this, $"Could not start the program.\n\n{ex.Message}\n\nPress Repair to check your files.", Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void RepairButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            _updateCancel?.Cancel();
            return;
        }
        await RunUpdateAsync(fullCheck: true);
    }

    private async void ChannelBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingChannels || _busy || ChannelBox.SelectedItem is not string channel || channel == _channel)
            return;

        _channel = channel;
        UserSettings settings = ReadUserSettings();
        settings.Channel = channel;
        TryWriteUserSettings(settings);
        await RunUpdateAsync(fullCheck: false);
    }

    private void PoweredByBadge_Click(object sender, MouseButtonEventArgs e) => OpenLink("https://launcher.mydurnek.com");

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _updateCancel?.Cancel();
        _statusTimer?.Stop();
    }

    private void OpenLink(string url)
    {
        bool allowed = Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Scheme is "https" or "http" or "mailto";
        if (!allowed)
            return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            MessageBox.Show(this, $"The link could not be opened.\n\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    #endregion

    #region Extensions

    private void BuildExtensionButtons()
    {
        foreach (LauncherExtension extension in _bundle.Extensions)
        {
            Button button = new()
            {
                Style = (Style)FindResource("GhostButton"),
                Content = extension.Label,
                ToolTip = extension.Description,
            };
            LauncherExtension captured = extension;
            button.Click += (_, _) => _extensions.Run(captured);

            switch (extension.Placement)
            {
                case "header_tab":
                    // Shown after the theme's links; BuildLinks adds them.
                    _headerExtensions.Add(button);
                    break;
                case "sidebar_widget":
                    button.Margin = new Thickness(0, 0, 6, 6);
                    _sidebarExtensions.Children.Add(button);
                    break;
                default:
                    DockPanelExtensions.Children.Add(button);
                    DockPanelExtensions.Visibility = Visibility.Visible;
                    break;
            }
        }
    }

    /// <inheritdoc />
    public bool Confirm(string title, string question)
        => MessageBox.Show(this, question, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    /// <inheritdoc />
    public void Notify(string title, string message)
        => MessageBox.Show(this, message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    #endregion

    #region Status and licence

    private void BuildServerRows()
    {
        foreach (StatusCheck check in _bundle.Config.StatusChecks.Take(6))
        {
            Ellipse light = new() { Width = 8, Height = 8, Fill = Brushes.Gray, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            TextBlock state = new() { Text = "…", FontSize = 12, Foreground = (Brush)FindResource("MutedBrush") };
            DockPanel row = new() { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(state, Dock.Right);
            row.Children.Add(state);
            row.Children.Add(light);
            row.Children.Add(new TextBlock { Text = check.Label, FontSize = 12.5 });
            _serverList.Children.Add(row);
            _serverRows.Add((check, light, state));
        }
    }

    // Checks every server now and then once a minute.
    private void StartStatusChecks()
    {
        if (_serverRows.Count == 0)
            return;

        _ = RefreshStatusAsync();
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _statusTimer.Tick += async (_, _) => await RefreshStatusAsync();
        _statusTimer.Start();
    }

    private async Task RefreshStatusAsync()
    {
        StatusChecker checker = new(s_http);
        string manifestUrl = _bundle.GetManifestUrl(_channel);
        bool[] results = await Task.WhenAll(_serverRows.Select(row => checker.CheckAsync(row.Check, manifestUrl)));

        for (int i = 0; i < results.Length; i++)
        {
            (_, Ellipse light, TextBlock state) = _serverRows[i];
            light.Fill = (Brush)FindResource(results[i] ? "OkBrush" : "BadBrush");
            state.Text = results[i] ? "Online" : "Offline";
            if (_hub)
            {
                state.Text = state.Text.ToUpperInvariant();
                state.Foreground = light.Fill;
            }
        }
    }

    private async Task CheckLicenseAsync()
    {
        LicenseSettings settings = _bundle.Config.License;
        LicenseVerifier verifier = new(s_http, settings.VerifyUrl,
            Path.Combine(_bundle.InstallDirectory, SafePath.DataFolderName, "license-check.json"), settings.OfflineGraceDays);

        LicenseStatus status = await verifier.CheckAsync(_bundle.LicensePath, settings.Verify);
        PoweredByBadge.Visibility = status.ShowPoweredByBadge ? Visibility.Visible : Visibility.Collapsed;
        _licenseText.Text = _bundle.Theme.IsBusinessStyle
            ? $"{_bundle.Theme.Name} {_bundle.Theme.VersionLabel}\n{status.Describe()}"
            : status.Describe();
    }

    #endregion

    #region User settings

    private UserSettings ReadUserSettings()
    {
        try
        {
            return Json.ReadFile<UserSettings>(UserSettingsPath) ?? new UserSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return new UserSettings();
        }
    }

    private void TryWriteUserSettings(UserSettings settings)
    {
        try
        {
            Json.WriteFileAtomic(UserSettingsPath, settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not save user settings: {ex.Message}");
        }
    }

    /// <summary>Choices the user made in the launcher, kept in .durnek/user.json.</summary>
    private sealed class UserSettings
    {
        public string? Channel { get; set; }

        /// <summary>Patreon login session id (revocable on the site; it is not a password).</summary>
        public string? PatreonSession { get; set; }
    }

    #endregion
}
