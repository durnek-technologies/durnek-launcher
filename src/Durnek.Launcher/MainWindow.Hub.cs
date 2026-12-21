// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Durnek.Launcher.Controls;
using Durnek.Launcher.Core.Configuration;

namespace Durnek.Launcher;

/// <summary>
/// The hub layout (theme "style": "hub"): a tabbed header, a framed hero card with the background art,
/// the update status and three facts, servers and news cards on the right, a full-width play bar and a
/// notice line. It reuses the same live controls as the game layout (header, status text, progress,
/// Repair, Play, the badge) by moving them into the hub's slots, so the update logic is shared.
/// The website's preview (LauncherFrame.tsx, HubFrame) draws the same layout; keep the two in step.
/// </summary>
public partial class MainWindow
{
    private bool _hub;
    private string _hubVersion = "";
    private readonly TextBlock[] _hubFactValues = new TextBlock[3];

    private void ApplyHubLayout(ConfigBundle bundle)
    {
        LauncherTheme theme = bundle.Theme;
        _hub = true;
        _hubVersion = StripBuild(theme.VersionLabel);

        GameLayout.Visibility = Visibility.Collapsed;
        HubLayout.Visibility = Visibility.Visible;
        BackgroundImage.Visibility = Visibility.Collapsed;
        Scrim.Visibility = Visibility.Collapsed;

        Color accent = ((SolidColorBrush)Resources["AccentBrush"]).Color;
        Color accent2 = SecondAccent(accent);
        Color surface = ((SolidColorBrush)Resources["SurfaceSolidBrush"]).Color;
        Color background = ((SolidColorBrush)Resources["BgBrush"]).Color;
        Color text = ((SolidColorBrush)Resources["TextBrush"]).Color;
        Brush gradient = Frozen(new LinearGradientBrush(accent, accent2, new Point(0, 0), new Point(1, 1)));
        Brush lineGradient = Frozen(new LinearGradientBrush(accent, accent2, 0));
        Resources["HubAccentBrush"] = Frozen(new SolidColorBrush(accent));
        Resources["HubGradientBrush"] = gradient;

        // Window: angled top-right and bottom-left corners, like the cards.
        RootBorder.CornerRadius = new CornerRadius(0);
        RootBorder.SizeChanged += (_, e) => RootBorder.Clip = ChamferGeometry(e.NewSize, 18, mirror: true);
        RootBorder.Clip = ChamferGeometry(new Size(Width, Height), 18, mirror: true);
        HubCornerLine.Fill = lineGradient;

        // Bars
        Brush bar = Frozen(new LinearGradientBrush(Lighten(surface, 0.04), surface, 90));
        HubHeaderBar.Background = bar;
        HubDock.Background = Frozen(new LinearGradientBrush(surface, Lighten(surface, 0.04), 90));
        HubNoticeBar.Background = Frozen(new SolidColorBrush(Mix(background, surface, 0.5)));

        BuildHubHeader(theme, accent);
        BuildHubHero(theme, bundle, accent, accent2, surface, text, gradient, lineGradient);
        BuildHubSide(theme, accent, accent2, surface, gradient);
        BuildHubDock(theme, accent, gradient);

        HubNoticeText.Text = theme.FooterText ?? "";

        DependencyPropertyDescriptor textProperty = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
        textProperty.AddValueChanged(HeroEyebrow, (_, _) => UpdateHubStatus());
        textProperty.AddValueChanged(StatusText, (_, _) => UpdateHubStatus());
        UpdateHubStatus();
    }

    private void BuildHubHeader(LauncherTheme theme, Color accent)
    {
        Detach(Header);
        Header.Height = double.NaN;
        HubHeaderBar.Child = Header;

        // Brand: small game name in the accent color above a large "LAUNCHER".
        if (TitleText.Parent is StackPanel brand)
        {
            brand.Children.Remove(VersionText);
            brand.Children.Insert(0, VersionText);
        }
        VersionText.Text = theme.Name.ToUpperInvariant();
        VersionText.FontSize = 10.5;
        VersionText.FontWeight = FontWeights.SemiBold;
        VersionText.Foreground = Frozen(new SolidColorBrush(accent));
        TitleText.Text = "LAUNCHER";
        TitleText.FontSize = 19;
        TitleText.Margin = new Thickness(0, -1, 0, 0);
        LogoBadge.Width = LogoBadge.Height = 40;

        // Tabs: an active "Home" tab, then the links and header extensions.
        NavPanel.Visibility = Visibility.Collapsed;
        UniformGrid tabs = new() { Rows = 1 };
        ChamferBorder home = new() { Cut = 7, Background = (Brush)Resources["HubGradientBrush"], Margin = new Thickness(0, 0, 3, 0) };
        home.Child = new TextBlock
        {
            Text = "HOME", FontFamily = (FontFamily)Resources["HeadingFont"], FontWeight = FontWeights.Bold, FontSize = 13,
            Foreground = Frozen(new SolidColorBrush(ContrastInk(accent))), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        tabs.Children.Add(home);

        foreach (LauncherLinkItem link in theme.Links.Where(l => l.Hidden != true).Take(4))
        {
            bool soon = link.Soon == true || string.IsNullOrWhiteSpace(link.Url);
            StackPanel content = new() { Orientation = Orientation.Horizontal };
            content.Children.Add(new TextBlock { Text = link.Label.ToUpperInvariant(), VerticalAlignment = VerticalAlignment.Center });
            if (soon)
                content.Children.Add(SoonChip());
            else
                content.Children.Add(ExternalArrow());

            Button tab = new() { Style = (Style)FindResource("HubTab"), Content = content, IsEnabled = !soon, Margin = new Thickness(0, 0, 3, 0), ToolTip = soon ? "Coming soon" : link.Url };
            string url = link.Url;
            tab.Click += (_, _) => OpenLink(url);
            tabs.Children.Add(tab);
        }
        foreach (Button extension in _headerExtensions)
        {
            Detach(extension);
            extension.Style = (Style)FindResource("HubTab");
            extension.Content = extension.Content is string label ? label.ToUpperInvariant() : extension.Content;
            extension.Margin = new Thickness(0, 0, 3, 0);
            tabs.Children.Add(extension);
        }

        ChamferBorder nav = new()
        {
            Cut = 9, Height = 38, Padding = new Thickness(3), Margin = new Thickness(6, 0, 18, 0),
            Background = (Brush)FindResource("HubFillBrush"), BorderBrush = (Brush)FindResource("LineBrush"), VerticalAlignment = VerticalAlignment.Center,
            Child = tabs,
        };
        Grid.SetColumn(nav, 1);
        Header.Children.Add(nav);
    }

    private void BuildHubHero(LauncherTheme theme, ConfigBundle bundle, Color accent, Color accent2, Color surface, Color text, Brush gradient, Brush lineGradient)
    {
        HubHero.Background = Frozen(new LinearGradientBrush(Lighten(surface, 0.06), Mix(surface, accent, 0.08), new Point(0, 0), new Point(0.35, 1)));
        HubHeroImage.Source = BackgroundImage.Source;

        // Readable text on the left, art on the right; a soft fade at the bottom.
        double scrim = Math.Clamp(theme.ScrimOpacity, 0.1, 0.95);
        HubHeroShade.Fill = Frozen(new LinearGradientBrush(
            [
                new GradientStop(WithAlpha(surface, (byte)(Math.Min(1, scrim + 0.35) * 255)), 0),
                new GradientStop(WithAlpha(surface, (byte)(Math.Min(1, scrim + 0.05) * 255)), 0.38),
                new GradientStop(WithAlpha(surface, 0), 0.7),
            ],
            new Point(0, 0.5), new Point(1, 0.5)));
        HubHeroFade.Fill = Frozen(new LinearGradientBrush(
            [new GradientStop(WithAlpha(surface, 0), 0.45), new GradientStop(WithAlpha(surface, 0xB0), 1)],
            new Point(0.5, 0), new Point(0.5, 1)));
        HubHeroStripes.Fill = Stripes(WithAlpha(accent, 0x22));

        HubTitle.Text = theme.Name.ToUpperInvariant();
        HubTitle.Foreground = Frozen(new LinearGradientBrush(
            [new GradientStop(text, 0), new GradientStop(Mix(text, accent, 0.6), 0.55), new GradientStop(accent2, 1)],
            new Point(0, 0), new Point(1, 1)));
        HubTitleBar.Fill = lineGradient;

        // Small button under the title: the first link that works.
        LauncherLinkItem? first = theme.Links.FirstOrDefault(l => l.Hidden != true && l.Soon != true && !string.IsNullOrWhiteSpace(l.Url));
        if (first is not null)
        {
            StackPanel content = new() { Orientation = Orientation.Horizontal };
            content.Children.Add(new Path { Data = Geometry.Parse("M 0,0 L 8,5 L 0,10 Z"), Fill = (Brush)Resources["TextBrush"], Width = 8, Height = 10, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            content.Children.Add(new TextBlock { Text = first.Label.ToUpperInvariant(), VerticalAlignment = VerticalAlignment.Center });
            Button button = new() { Style = (Style)FindResource("HubFillButton"), Content = content, FontSize = 13, Padding = new Thickness(14, 0, 16, 0), Height = 30 };
            string url = first.Url;
            button.Click += (_, _) => OpenLink(url);
            HubHeroButtonSlot.Child = new ChamferBorder { Cut = 8, Background = Frozen(new SolidColorBrush(WithAlpha(surface, 0xE0))), BorderBrush = (Brush)FindResource("LineBrush"), Child = button };
        }

        HubEyebrow.Foreground = Frozen(new SolidColorBrush(accent2));

        string[] labels = ["VERSION", "CHANNEL", "LATEST NEWS"];
        for (int i = 0; i < 3; i++)
        {
            TextBlock value = new() { Text = "…", FontFamily = (FontFamily)Resources["HeadingFont"], FontWeight = FontWeights.Bold, FontSize = 19, TextTrimming = TextTrimming.CharacterEllipsis };
            _hubFactValues[i] = value;
            StackPanel stack = new();
            stack.Children.Add(new TextBlock { Text = labels[i], FontFamily = (FontFamily)Resources["HeadingFont"], FontWeight = FontWeights.Bold, FontSize = 11.5, Foreground = (Brush)Resources["MutedBrush"] });
            stack.Children.Add(value);
            Grid tile = new();
            tile.Children.Add(new Rectangle { Width = 3, Fill = Frozen(new SolidColorBrush(accent)), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-13, -10, 0, -10) });
            tile.Children.Add(stack);
            Border box = new()
            {
                Background = Frozen(new SolidColorBrush(WithAlpha(surface, 0xE0))), BorderBrush = (Brush)FindResource("LineBrush"), BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 2 ? 0 : 4, 0), Child = tile, ClipToBounds = true,
            };
            Grid.SetColumn(box, i);
            HubFacts.Children.Add(box);
        }
        _ = bundle;
    }

    private void BuildHubSide(LauncherTheme theme, Color accent, Color accent2, Color surface, Brush gradient)
    {
        HubSide.Children.Clear();
        HubSide.RowDefinitions.Clear();
        // Cards stack top to bottom; the news card takes what is left and clips its summary, so the
        // column never runs past the hero card however many cards there are.
        List<(Border Card, bool Flexible)> cards = [];
        bool hasTools = _sidebarExtensions.Children.Count > 0;
        SidebarWidgetConfig widgets = theme.SidebarWidgets ?? new SidebarWidgetConfig();
        Brush cardBg = Frozen(new SolidColorBrush(WithAlpha(surface, (byte)(Math.Clamp(theme.SurfaceOpacity, 0.6, 1) * 255))));

        Border Card(UIElement child, Brush? background = null) => new()
        {
            Background = background ?? cardBg, BorderBrush = (Brush)FindResource("LineBrush"), BorderThickness = new Thickness(1),
            Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 14), Child = child,
        };
        TextBlock Title(string t) => new() { Text = t, FontFamily = (FontFamily)Resources["HeadingFont"], FontWeight = FontWeights.Bold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center };

        // Servers, with a refresh button.
        if (widgets.Servers && _serverRows.Count > 0)
        {
            StackPanel panel = new();
            Grid head = new() { Margin = new Thickness(0, 0, 0, 4) };
            head.Children.Add(Title("SERVERS"));
            Button refresh = new()
            {
                Style = (Style)FindResource("WindowButton"), Width = 26, Height = 26, HorizontalAlignment = HorizontalAlignment.Right, ToolTip = "Refresh server status",
                Content = new Path { Data = Geometry.Parse("M 12,6 A 5.5,5.5 0 1 1 10.4,2.1 M 12,0.5 L 12,4 L 8.5,4"), Stroke = (Brush)Resources["MutedBrush"], StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round },
            };
            refresh.Click += async (_, _) => await RefreshStatusAsync();
            head.Children.Add(new Border { BorderBrush = (Brush)FindResource("LineBrush"), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right, Child = refresh });
            panel.Children.Add(head);

            foreach (UIElement row in _serverList.Children.Cast<UIElement>().ToList())
            {
                _serverList.Children.Remove(row);
                if (row is FrameworkElement fe)
                    fe.Margin = new Thickness(0);
                panel.Children.Add(new Border
                {
                    Background = (Brush)FindResource("HubFillBrush"), BorderBrush = (Brush)FindResource("LineBrush"), BorderThickness = new Thickness(1),
                    Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 6, 0, 0), Child = row,
                });
            }
            foreach ((_, _, TextBlock state) in _serverRows)
            {
                state.FontFamily = (FontFamily)Resources["HeadingFont"];
                state.FontWeight = FontWeights.Bold;
                state.FontSize = 13;
                state.Text = "CHECKING";
            }
            cards.Add((Card(panel), false));
        }

        // Latest news, with a link button (the second working link, or the first).
        if (theme.News.Count > 0)
        {
            LauncherNewsItem latest = theme.News[0];
            DockPanel panel = new();
            TextBlock title = Title("LATEST NEWS");
            title.Margin = new Thickness(0, 0, 0, 6);
            DockPanel.SetDock(title, Dock.Top);
            panel.Children.Add(title);

            List<LauncherLinkItem> usable = theme.Links.Where(l => l.Hidden != true && l.Soon != true && !string.IsNullOrWhiteSpace(l.Url)).ToList();
            LauncherLinkItem? cta = usable.Count > 1 ? usable[1] : usable.FirstOrDefault();
            if (cta is not null)
            {
                Grid content = new();
                content.Children.Add(new TextBlock { Text = cta.Label.ToUpperInvariant(), VerticalAlignment = VerticalAlignment.Center });
                Path arrow = ExternalArrow();
                arrow.HorizontalAlignment = HorizontalAlignment.Right;
                content.Children.Add(arrow);
                Button button = new()
                {
                    Style = (Style)FindResource("HubFillButton"), Content = content, Height = 36, Padding = new Thickness(14, 0, 12, 0),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch, Foreground = Frozen(new SolidColorBrush(ContrastInk(accent))),
                };
                string url = cta.Url;
                button.Click += (_, _) => OpenLink(url);
                ChamferBorder frame = new() { Cut = 8, Background = Frozen(new LinearGradientBrush(accent, accent2, 0)), Margin = new Thickness(0, 12, 0, 0), Child = button };
                DockPanel.SetDock(frame, Dock.Bottom);
                panel.Children.Add(frame);
            }

            StackPanel body = new();
            body.Children.Add(new TextBlock { Text = latest.Title, FontWeight = FontWeights.SemiBold, FontSize = 12.5, TextWrapping = TextWrapping.Wrap });
            // With a Tools card below there is no room for the summary: the title and button stay.
            if (!hasTools)
                body.Children.Add(new TextBlock { Text = latest.Summary, FontSize = 12, LineHeight = 17, Foreground = (Brush)Resources["MutedBrush"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), MaxHeight = 51, TextTrimming = TextTrimming.WordEllipsis });
            panel.Children.Add(body);

            RadialGradientBrush glow = new() { Center = new Point(0.5, 0), GradientOrigin = new Point(0.5, 0), RadiusX = 0.9, RadiusY = 0.75 };
            glow.GradientStops.Add(new GradientStop(WithAlpha(accent2, 0x30), 0));
            glow.GradientStops.Add(new GradientStop(WithAlpha(surface, (byte)(Math.Clamp(theme.SurfaceOpacity, 0.6, 1) * 255)), 1));
            Border newsCard = Card(panel, Frozen(glow));
            newsCard.VerticalAlignment = VerticalAlignment.Top;
            newsCard.ClipToBounds = true;
            cards.Add((newsCard, true));
        }

        // Sidebar extensions.
        if (_sidebarExtensions.Children.Count > 0)
        {
            Detach(_sidebarExtensions);
            StackPanel panel = new();
            TextBlock title = Title("TOOLS");
            title.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(title);
            panel.Children.Add(_sidebarExtensions);
            cards.Add((Card(panel), false));
        }

        for (int i = 0; i < cards.Count; i++)
        {
            (Border card, bool flexible) = cards[i];
            HubSide.RowDefinitions.Add(new RowDefinition { Height = flexible ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            if (i == cards.Count - 1)
                card.Margin = new Thickness(0);
            Grid.SetRow(card, i);
            HubSide.Children.Add(card);
        }
        if (!cards.Any(c => c.Flexible))
            HubSide.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        if (theme.SidebarLayout == "compact" || HubSide.Children.Count == 0)
        {
            HubSideColumn.Width = new GridLength(0);
            HubHero.Margin = new Thickness(0);
        }
        _ = gradient;
    }

    private void BuildHubDock(LauncherTheme theme, Color accent, Brush gradient)
    {
        Detach(StatusStack);
        HubStatusSlot.Child = StatusStack;
        StatusText.FontWeight = FontWeights.SemiBold;
        StatusText.FontSize = 12;
        Progress.Height = 7;

        Detach(RepairButton);
        RepairButton.Style = (Style)FindResource("HubFillButton");
        RepairButton.Background = (Brush)FindResource("HubFillBrush");
        RepairButton.Margin = new Thickness(0);
        RepairButton.Height = double.NaN;
        RepairButton.VerticalAlignment = VerticalAlignment.Stretch;
        RepairButton.FontSize = 15;
        RepairButton.Content = "REPAIR";
        HubRepairFrame.Background = Frozen(new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)));
        HubRepairFrame.Child = RepairButton;

        Detach(PlayButton);
        PlayButton.Visibility = Visibility.Visible;
        PlayButton.Style = (Style)FindResource("HubFillButton");
        PlayButton.Background = gradient;
        PlayButton.Foreground = Frozen(new SolidColorBrush(ContrastInk(accent)));
        PlayButton.FontSize = 20;
        PlayButton.Content = theme.PlayButtonLabel.ToUpperInvariant();
        PlayButton.Margin = new Thickness(0);
        PlayButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        PlayButton.MinWidth = 0;
        PlayButton.Height = double.NaN;
        PlayButton.VerticalAlignment = VerticalAlignment.Stretch;
        HubPlayFrame.Child = PlayButton;

        // The free-tier badge sits at the right end of the notice line.
        Detach(PoweredByBadge);
        PoweredByBadge.Margin = new Thickness(0, 0, -30, 0);
        PoweredByBadge.HorizontalAlignment = HorizontalAlignment.Right;
        PoweredByBadge.VerticalAlignment = VerticalAlignment.Center;
        HubNoticeGrid.Children.Add(PoweredByBadge);
    }

    /// <summary>Hero status: eyebrow, headline, text and facts, from what the update flow shows.</summary>
    private void UpdateHubStatus()
    {
        if (!_hub)
            return;

        string state = HeroEyebrow.Text ?? "";
        if (state.StartsWith("VERSION ", StringComparison.Ordinal))
            _hubVersion = state["VERSION ".Length..].Trim();

        (string eyebrow, string headline, string text) = state switch
        {
            "CHECKING FOR UPDATES" => ("PLEASE WAIT", "CHECKING FOR UPDATES", "Comparing your files with the latest release."),
            "UPDATING" => ("PLEASE WAIT", "UPDATING", "Downloading only the parts that changed."),
            "REPAIRING" => ("PLEASE WAIT", "REPAIRING", "Checking every file and fixing anything damaged or missing."),
            "UPDATE AVAILABLE" => ("READY", "UPDATE AVAILABLE", StatusText.Text),
            "UPDATE FAILED" => ("SOMETHING WENT WRONG", "UPDATE FAILED", StatusText.Text),
            _ when _busy => ("PLEASE WAIT", "CHECKING FOR UPDATES", "Comparing your files with the latest release."),
            _ when state.Length == 0 && StatusText.Text is { Length: > 0 } msg && msg != "Ready." && msg != "Starting..." => ("READY", "READY TO PLAY", msg),
            _ => ("UP TO DATE", "READY TO PLAY", _bundle.Theme.Tagline),
        };

        HubEyebrow.Text = eyebrow;
        HubHeadline.Text = headline;
        HubText.Text = text;
        _hubFactValues[0].Text = string.IsNullOrEmpty(_hubVersion) ? "…" : _hubVersion;
        _hubFactValues[1].Text = string.IsNullOrEmpty(_channel) ? "stable" : _channel;
        _hubFactValues[2].Text = _bundle.Theme.News.FirstOrDefault()?.Date is { Length: > 0 } date ? date : "—";
        RepairButton.Content = _busy ? "CANCEL" : "REPAIR";
    }

    #region Hub helpers

    private static string StripBuild(string label) =>
        label.StartsWith("Build ", StringComparison.OrdinalIgnoreCase) ? label[6..].Trim() : label.Trim();

    private static void Detach(UIElement element)
    {
        switch (LogicalTreeHelper.GetParent(element) ?? VisualTreeHelper.GetParent(element))
        {
            case Panel panel:
                panel.Children.Remove(element);
                break;
            case Decorator decorator:
                decorator.Child = null;
                break;
            case ContentControl control:
                control.Content = null;
                break;
        }
    }

    private static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }

    private TextBlock SoonChip() => new()
    {
        Text = "SOON", FontSize = 9, FontWeight = FontWeights.SemiBold, Margin = new Thickness(7, 0, 0, 0), Padding = new Thickness(4, 1, 4, 1),
        Background = (Brush)FindResource("HubFillBrush"), Foreground = (Brush)Resources["MutedBrush"], VerticalAlignment = VerticalAlignment.Center,
    };

    private Path ExternalArrow() => new()
    {
        Data = (Geometry)FindResource("ExternalIcon"), Stroke = (Brush)Resources["MutedBrush"], StrokeThickness = 1.6,
        Width = 12, Height = 12, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8,
    };

    private static DrawingBrush Stripes(Color color)
    {
        GeometryDrawing line = new() { Pen = new Pen(new SolidColorBrush(color), 1.2), Geometry = new LineGeometry(new Point(0, 22), new Point(13, 0)) };
        return Frozen(new DrawingBrush(line)
        {
            TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 13, 22), ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 13, 22), ViewboxUnits = BrushMappingMode.Absolute,
        });
    }

    internal static Geometry ChamferGeometry(Size size, double cut, bool mirror)
    {
        double w = size.Width, h = size.Height, c = Math.Min(cut, Math.Min(w, h) / 2);
        Point[] p = mirror
            ? [new(0, 0), new(w - c, 0), new(w, c), new(w, h), new(c, h), new(0, h - c)]
            : [new(c, 0), new(w, 0), new(w, h - c), new(w - c, h), new(0, h), new(0, c)];
        StreamGeometry g = new();
        using (StreamGeometryContext ctx = g.Open())
        {
            ctx.BeginFigure(p[0], true, true);
            for (int i = 1; i < p.Length; i++)
                ctx.LineTo(p[i], false, false);
        }
        g.Freeze();
        return g;
    }

    private static Color Mix(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static Color Lighten(Color c, double t) => Mix(c, Colors.White, t);

    /// <summary>
    /// The second gradient color: the accent's hue turned 35 degrees (toward pink for purples and blues,
    /// toward red for ambers, avoiding muddy greens). The website uses the same rule (hubSecondAccent).
    /// </summary>
    internal static Color SecondAccent(Color accent)
    {
        (double h, double s, double l) = ToHsl(accent);
        double turned = (h + 35) % 360;
        if (turned is >= 60 and <= 170)
            turned = (h - 35 + 360) % 360;
        return FromHsl(turned, s, l);
    }

    private static (double H, double S, double L) ToHsl(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min;
        if (d == 0)
            return (0, 0, l);
        double s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        double h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h * 60, s, l);
    }

    private static Color FromHsl(double h, double s, double l)
    {
        double C(double t)
        {
            double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
            t = (t % 1 + 1) % 1;
            return t < 1 / 6.0 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p;
        }
        double hn = h / 360;
        return Color.FromRgb((byte)Math.Round(C(hn + 1 / 3.0) * 255), (byte)Math.Round(C(hn) * 255), (byte)Math.Round(C(hn - 1 / 3.0) * 255));
    }

    #endregion
}
