// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Durnek.Launcher.Core.Configuration;

namespace Durnek.Launcher;

/// <summary>
/// Turns launcher-theme.json into the window's look: size, colors, fonts, corner radius, background,
/// header links, news and which cards are shown. Everything here only changes the UI.
/// </summary>
public partial class MainWindow
{
    private void ApplyTheme(ConfigBundle bundle)
    {
        LauncherTheme theme = bundle.Theme;
        bool business = theme.IsBusinessStyle;

        // Window size: the designer's three shell sizes, made shorter or taller by windowHeightMode.
        (double width, double height) = theme.ShellSize switch
        {
            "compact" => (860.0, 540.0),
            "widescreen" => (1120.0, 630.0),
            _ => (960.0, 600.0),
        };
        height += theme.WindowHeightMode switch { "compact" => -60, "tall" => 60, _ => 0 };
        Width = width;
        Height = height;
        Title = theme.Name;

        // Colors
        Color accent = ParseColor(theme.AccentColor, Color.FromRgb(0x4D, 0xA3, 0xFF));
        Color background = ParseColor(theme.BackgroundColor, Color.FromRgb(0x10, 0x13, 0x19));
        Color surface = ParseColor(theme.SurfaceColor, Color.FromRgb(0x18, 0x1C, 0x24));
        Color text = ParseColor(theme.TextColor, Colors.White);
        Color muted = ParseColor(theme.MutedTextColor, Colors.Gray);

        SetBrush("AccentBrush", accent);
        SetBrush("AccentSoftBrush", WithAlpha(accent, 0x33));
        SetBrush("AccentInkBrush", ContrastInk(accent));
        SetBrush("BgBrush", background);
        SetBrush("SurfaceBrush", WithAlpha(surface, (byte)(Math.Clamp(theme.SurfaceOpacity, 0.2, 1) * 255)));
        SetBrush("SurfaceSolidBrush", surface);
        SetBrush("TextBrush", text);
        SetBrush("MutedBrush", muted);
        SetBrush("ScrimBrush", WithAlpha(background, (byte)(Math.Clamp(business ? Math.Max(theme.ScrimOpacity, 0.75) : theme.ScrimOpacity, 0.1, 0.95) * 255)));

        // Shape: corner radius, window chrome and borders
        double radius = Math.Clamp(theme.BorderRadius, 0, 24);
        Resources["Radius"] = new CornerRadius(radius);
        Resources["WindowRadius"] = new CornerRadius(theme.ChromeStyle switch { "classic" => 0, "frameless" => radius + 6, _ => radius + 2 });
        RootBorder.BorderThickness = new Thickness(theme.ChromeStyle == "frameless" ? 0 : 1);
        Resources["CardBorder"] = new Thickness(theme.BorderStyle switch { "none" => 0, "beveled" => 2, _ => 1 });
        if (theme.ChromeStyle == "classic")
            Header.Background = (Brush)FindResource("SurfaceSolidBrush");

        // Fonts: Inter and Barlow Condensed are embedded; the others fall back to fonts every Windows PC has.
        Resources["HeadingFont"] = theme.FontPairing switch
        {
            "barlow" => new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Barlow Condensed"),
            "cinzel" => new FontFamily("Cinzel, Georgia, Times New Roman"),
            "manrope" => new FontFamily("Segoe UI Variable Display, Segoe UI"),
            _ => new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Inter"),
        };

        // Background: the image is optional; business themes blur it a little more by default.
        BackgroundImage.Source = LoadImage(bundle.ResolveImage(theme.BackgroundImage));
        BackgroundBlur.Radius = Math.Clamp(business ? Math.Max(theme.BackgroundBlur, 6) : theme.BackgroundBlur, 0, 16) * 2;

        // Logo: app icon image when there is one, otherwise the monogram.
        ImageSource? icon = LoadImage(bundle.ResolveImage(theme.AppIconImage));
        if (icon is not null)
        {
            LogoImage.Source = icon;
            LogoImage.Visibility = Visibility.Visible;
            MonogramText.Visibility = Visibility.Collapsed;
            LogoBadge.Background = Brushes.Transparent;
            Icon = icon;
        }
        MonogramText.Text = theme.Monogram.Length > 3 ? theme.Monogram[..3] : theme.Monogram;

        TitleText.Text = theme.Name;
        VersionText.Text = theme.VersionLabel;
        HeroTitle.Text = theme.Name;
        HeroTagline.Text = theme.Tagline;
        HeroTitle.FontSize = business ? 30 : 40;

        // Main button: label, look, and where it sits.
        PlayButton.Content = theme.PlayButtonLabel;
        PlayButton.Style = (Style)FindResource(theme.ButtonStyle switch
        {
            "outlined" => "PrimaryOutlined",
            "beveled" => "PrimaryBeveled",
            _ => "PrimarySolid",
        });
        PlacePlayButton(theme.PlayAlignment);

        BuildLinks(theme);
        BuildNews(theme);
        BuildSidebar(bundle);

        // Hub layout: moves the shared controls into its own panels (MainWindow.Hub.cs).
        if (theme.IsHubStyle)
            ApplyHubLayout(bundle);
    }

    // The button sits at the right (default) or left of the footer, or centered below the hero.
    private void PlacePlayButton(string alignment)
    {
        if (PlayButton.Parent is Panel panel)
            panel.Children.Remove(PlayButton);
        PlayButton.Visibility = Visibility.Visible;

        switch (alignment)
        {
            case "left":
                PlaySlotLeft.Content = PlayButton;
                break;
            case "center":
                PlayButton.HorizontalAlignment = HorizontalAlignment.Left;
                PlayButton.Margin = new Thickness(0, 18, 0, 0);
                Hero.Children.Add(PlayButton);
                break;
            default:
                PlaySlotRight.Content = PlayButton;
                break;
        }
    }

    private void BuildLinks(LauncherTheme theme)
    {
        NavPanel.Children.Clear();
        foreach (LauncherLinkItem link in theme.Links.Where(l => l.Hidden != true).Take(5))
        {
            bool soon = link.Soon == true || string.IsNullOrWhiteSpace(link.Url);
            Button button = new()
            {
                Style = (Style)FindResource("GhostButton"),
                Content = soon ? $"{link.Label}  ·  SOON" : link.Label,
                IsEnabled = !soon,
                ToolTip = soon ? "Coming soon" : link.Url,
            };
            string url = link.Url;
            button.Click += (_, _) => OpenLink(url);
            NavPanel.Children.Add(button);
        }

        // Header-tab extensions from extensions.json come after the links.
        foreach (Button extension in _headerExtensions)
            NavPanel.Children.Add(extension);
    }

    private void BuildNews(LauncherTheme theme)
    {
        NewsBottom.Children.Clear();
        List<LauncherNewsItem> news = theme.News.Take(3).ToList();

        Ticker.Visibility = theme.ShowPatchNotesTicker && news.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (news.Count > 0)
            TickerText.Text = $"{news[0].Date}  ·  {news[0].Title}";

        // Business layout: release notes go in the sidebar; the bottom strip stays empty.
        if (theme.NewsPlacement != "bottom" || theme.IsBusinessStyle)
        {
            NewsBottom.Visibility = Visibility.Collapsed;
            return;
        }

        NewsBottom.Visibility = news.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (LauncherNewsItem item in news)
            NewsBottom.Children.Add(MakeNewsCard(item, new Thickness(0, 0, 10, 0)));
    }

    private Border MakeNewsCard(LauncherNewsItem item, Thickness margin)
    {
        StackPanel content = new();
        content.Children.Add(new TextBlock { Text = item.Date, FontSize = 11, Foreground = (Brush)FindResource("AccentBrush"), FontWeight = FontWeights.SemiBold });
        content.Children.Add(new TextBlock { Text = item.Title, FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) });
        content.Children.Add(new TextBlock { Text = item.Summary, FontSize = 12, Foreground = (Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap, MaxHeight = 48, TextTrimming = TextTrimming.WordEllipsis });

        return new Border { Style = (Style)FindResource("Card"), Margin = margin, Child = content };
    }

    // Sidebar cards. Game style: servers, account/licence, latest notes, community links.
    // Business style: release notes and the licence line only.
    private void BuildSidebar(ConfigBundle bundle)
    {
        LauncherTheme theme = bundle.Theme;
        Sidebar.Children.Clear();
        SidebarWidgetConfig widgets = theme.SidebarWidgets ?? new SidebarWidgetConfig();
        bool business = theme.IsBusinessStyle;

        if (!business && widgets.Servers && bundle.Config.StatusChecks.Count > 0)
            Sidebar.Children.Add(MakeCard("Servers", _serverList));

        bool newsInSidebar = business ? theme.NewsPlacement != "hidden" : theme.NewsPlacement == "right";
        if (newsInSidebar)
        {
            StackPanel notes = new();
            foreach (LauncherNewsItem item in theme.News.Take(4))
                notes.Children.Add(MakeNewsCard(item, new Thickness(0, 0, 0, 8)));
            if (notes.Children.Count > 0)
                Sidebar.Children.Add(MakeCard(business ? "Release notes" : "News", notes, plain: true));
        }
        else if (!business && widgets.PatchNotes && theme.News.Count > 0)
        {
            LauncherNewsItem latest = theme.News[0];
            StackPanel latestPanel = new();
            latestPanel.Children.Add(new TextBlock { Text = latest.Title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            latestPanel.Children.Add(new TextBlock { Text = latest.Summary, FontSize = 12, Foreground = (Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            Sidebar.Children.Add(MakeCard("Latest update", latestPanel));
        }

        if (!business && widgets.Community && theme.Links.Any(l => l.Hidden != true))
        {
            WrapPanel links = new();
            foreach (LauncherLinkItem link in theme.Links.Where(l => l.Hidden != true && l.Soon != true && !string.IsNullOrWhiteSpace(l.Url)))
            {
                Button button = new() { Style = (Style)FindResource("GhostButton"), Content = link.Label, Margin = new Thickness(0, 0, 6, 6) };
                string url = link.Url;
                button.Click += (_, _) => OpenLink(url);
                links.Children.Add(button);
            }
            Sidebar.Children.Add(MakeCard("Community", links));
        }

        if (business || widgets.Account)
            Sidebar.Children.Add(MakeCard(business ? "About" : "Licence", _licenseText));

        if (_sidebarExtensions.Children.Count > 0)
            Sidebar.Children.Add(MakeCard("Tools", _sidebarExtensions));

        // Compact sidebar layout, or nothing to show: give the whole width to the main area.
        bool hideSidebar = theme.SidebarLayout == "compact" || Sidebar.Children.Count == 0;
        SideColumn.Width = hideSidebar ? new GridLength(0) : new GridLength(business ? 320 : 290);
        SideArea.Visibility = hideSidebar ? Visibility.Collapsed : Visibility.Visible;

        // Left sidebar: swap the two columns.
        if (theme.SidebarLayout == "left" && !hideSidebar)
        {
            Grid.SetColumn(SideArea, 0);
            Grid.SetColumn(MainArea, 1);
            MainColumn.Width = new GridLength(business ? 320 : 290);
            SideColumn.Width = new GridLength(1, GridUnitType.Star);
            MainArea.Margin = new Thickness(14, 0, 0, 0);
        }
    }

    private Border MakeCard(string title, UIElement content, bool plain = false)
    {
        // Content moved from an earlier build of the sidebar has to leave its old parent first.
        if (content is FrameworkElement { Parent: Panel oldPanel })
            oldPanel.Children.Remove(content);
        if (content is FrameworkElement { Parent: Decorator oldDecorator })
            oldDecorator.Child = null;

        StackPanel panel = new();
        panel.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), Style = (Style)FindResource("CardTitle") });
        panel.Children.Add(content);
        return plain
            ? new Border { Margin = new Thickness(0, 0, 0, 12), Child = panel }
            : new Border { Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 0, 12), Child = panel };
    }

    #region Helpers

    private void SetBrush(string key, Color color)
    {
        SolidColorBrush brush = new(color);
        brush.Freeze();
        Resources[key] = brush;
    }

    private static Color ParseColor(string? hex, Color fallback)
    {
        try
        {
            return ThemeValidator.IsHexColor(hex) ? (Color)ColorConverter.ConvertFromString(hex) : fallback;
        }
        catch (FormatException)
        {
            return fallback;
        }
    }

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);

    // Dark or light text on the accent color, the same rule as the website's getContrastTextColor.
    private static Color ContrastInk(Color accent)
    {
        double luminance = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255;
        return luminance > 0.55 ? Color.FromRgb(0x0E, 0x11, 0x16) : Color.FromRgb(0xF4, 0xF6, 0xFA);
    }

    /// <summary>
    /// Loads a local file, https URL or data:image URL. SVG cannot be shown by WPF and returns null,
    /// as does anything that fails to load: a missing image never stops the launcher.
    /// </summary>
    private static BitmapImage? LoadImage(string? source)
    {
        if (string.IsNullOrEmpty(source))
            return null;

        try
        {
            BitmapImage image = new();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            if (source.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            {
                if (source.StartsWith("data:image/svg", StringComparison.OrdinalIgnoreCase))
                    return null;
                int comma = source.IndexOf(',');
                if (comma < 0 || !source[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
                    return null;
                image.StreamSource = new MemoryStream(Convert.FromBase64String(source[(comma + 1)..]));
            }
            else
            {
                if (source.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                    return null;
                image.UriSource = new Uri(source, UriKind.Absolute);
            }
            image.EndInit();
            if (image.IsDownloading)
                return image;
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or FormatException or NotSupportedException or UriFormatException or ArgumentException)
        {
            return null;
        }
    }

    #endregion
}
