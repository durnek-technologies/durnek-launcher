// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Durnek.Launcher.Controls;

/// <summary>
/// A panel with two opposite corners cut at 45 degrees (the hub layout's angled cards and tabs).
/// Draws its own background and outline along the cut edges and clips its content to the shape.
/// By default the top-left and bottom-right corners are cut; <see cref="Mirror"/> cuts the other two.
/// </summary>
public sealed class ChamferBorder : Decorator
{
    public static readonly DependencyProperty CutProperty = DependencyProperty.Register(
        nameof(Cut), typeof(double), typeof(ChamferBorder),
        new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MirrorProperty = DependencyProperty.Register(
        nameof(Mirror), typeof(bool), typeof(ChamferBorder),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BackgroundProperty = DependencyProperty.Register(
        nameof(Background), typeof(Brush), typeof(ChamferBorder),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderBrushProperty = DependencyProperty.Register(
        nameof(BorderBrush), typeof(Brush), typeof(ChamferBorder),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderThicknessProperty = DependencyProperty.Register(
        nameof(BorderThickness), typeof(double), typeof(ChamferBorder),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register(
        nameof(Padding), typeof(Thickness), typeof(ChamferBorder),
        new FrameworkPropertyMetadata(default(Thickness), FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Length of the cut, in pixels.</summary>
    public double Cut { get => (double)GetValue(CutProperty); set => SetValue(CutProperty, value); }
    /// <summary>Cut the top-right and bottom-left corners instead.</summary>
    public bool Mirror { get => (bool)GetValue(MirrorProperty); set => SetValue(MirrorProperty, value); }
    /// <summary>Fill.</summary>
    public Brush? Background { get => (Brush?)GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }
    /// <summary>Outline.</summary>
    public Brush? BorderBrush { get => (Brush?)GetValue(BorderBrushProperty); set => SetValue(BorderBrushProperty, value); }
    /// <summary>Outline width.</summary>
    public double BorderThickness { get => (double)GetValue(BorderThicknessProperty); set => SetValue(BorderThicknessProperty, value); }
    /// <summary>Space between the outline and the content.</summary>
    public Thickness Padding { get => (Thickness)GetValue(PaddingProperty); set => SetValue(PaddingProperty, value); }

    protected override Size MeasureOverride(Size constraint)
    {
        Thickness p = Padding;
        double w = p.Left + p.Right, h = p.Top + p.Bottom;
        if (Child is null)
            return new Size(w, h);
        Child.Measure(new Size(Math.Max(0, constraint.Width - w), Math.Max(0, constraint.Height - h)));
        return new Size(Child.DesiredSize.Width + w, Child.DesiredSize.Height + h);
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Thickness p = Padding;
        Child?.Arrange(new Rect(p.Left, p.Top, Math.Max(0, arrangeSize.Width - p.Left - p.Right), Math.Max(0, arrangeSize.Height - p.Top - p.Bottom)));
        Clip = Shape(arrangeSize, 0);
        return arrangeSize;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        Size size = RenderSize;
        if (size.Width <= 0 || size.Height <= 0)
            return;
        if (Background is not null)
            drawingContext.DrawGeometry(Background, null, Shape(size, 0));
        if (BorderBrush is not null && BorderThickness > 0)
            drawingContext.DrawGeometry(null, new Pen(BorderBrush, BorderThickness), Shape(size, BorderThickness / 2));
    }

    // The chamfered outline, inset by `inset` so a pen stays inside the bounds.
    private StreamGeometry Shape(Size size, double inset)
    {
        double w = size.Width, h = size.Height, i = inset;
        double c = Math.Max(0, Math.Min(Cut, Math.Min(w, h) / 2));
        Point[] points = Mirror
            ? [new(i, i), new(w - c, i), new(w - i, c), new(w - i, h - i), new(c, h - i), new(i, h - c)]
            : [new(c, i), new(w - i, i), new(w - i, h - c), new(w - c, h - i), new(i, h - i), new(i, c)];

        StreamGeometry geometry = new();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(points[0], true, true);
            for (int k = 1; k < points.Length; k++)
                ctx.LineTo(points[k], true, false);
        }
        geometry.Freeze();
        return geometry;
    }
}
