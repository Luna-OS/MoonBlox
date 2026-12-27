using System;
using System.Windows;
using System.Windows.Media;

namespace Voidstrap.UI.Elements.Controls;

public sealed class MoonSky : FrameworkElement
{
    private const double StarSpacing = 86;

    private const int MaximumStars = 260;

    private const int Seed = 20;

    private static readonly Brush[] StarBrushes = [CreateBrush(0xFF, 0xFF, 0xFF, 0.85), CreateBrush(0xE2, 0xDC, 0xFF, 0.6), CreateBrush(0xB8, 0xAB, 0xFF, 0.45)];

    private static readonly Brush MoonBrush = CreateMoonBrush();

    private static readonly Brush HaloBrush = CreateHaloBrush();

    public static readonly DependencyProperty ShowMoonProperty = DependencyProperty.Register(
        nameof(ShowMoon),
        typeof(bool),
        typeof(MoonSky),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender)
    );

    static MoonSky()
    {
        IsHitTestVisibleProperty.OverrideMetadata(typeof(MoonSky), new UIPropertyMetadata(false));
        FlowDirectionProperty.OverrideMetadata(typeof(MoonSky), new FrameworkPropertyMetadata(FlowDirection.LeftToRight));
        ClipToBoundsProperty.OverrideMetadata(typeof(MoonSky), new UIPropertyMetadata(true));
    }

    public MoonSky()
    {
        SetResourceReference(VisibilityProperty, "MoonSkyVisibility");
    }

    public bool ShowMoon
    {
        get => (bool)GetValue(ShowMoonProperty);
        set => SetValue(ShowMoonProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 1 || height < 1)
            return;
        Random random = new(Seed);
        int count = Math.Min(MaximumStars, (int)(width * height / (StarSpacing * StarSpacing)));
        for (int index = 0; index < count; index++)
        {
            double depth = random.NextDouble();
            Point center = new(random.NextDouble() * width, Math.Pow(random.NextDouble(), 1.25) * height);
            double radius = 0.5 + (depth * depth * 1.1);
            drawingContext.DrawEllipse(StarBrushes[random.Next(StarBrushes.Length)], null, center, radius, radius);
        }
        if (ShowMoon)
            DrawMoon(drawingContext, width, height);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        InvalidateVisual();
    }

    private static void DrawMoon(DrawingContext drawingContext, double width, double height)
    {
        double radius = Math.Clamp(Math.Min(width, height) * 0.13, 26, 92);
        Point center = new(width - (radius * 2.1), radius * 2.3);
        drawingContext.DrawEllipse(HaloBrush, null, center, radius * 2.6, radius * 2.6);
        EllipseGeometry disc = new(center, radius, radius);
        EllipseGeometry shadow = new(new Point(center.X + (radius * 0.52), center.Y - (radius * 0.44)), radius * 0.9, radius * 0.9);
        CombinedGeometry crescent = new(GeometryCombineMode.Exclude, disc, shadow);
        crescent.Freeze();
        drawingContext.DrawGeometry(MoonBrush, null, crescent);
    }

    private static SolidColorBrush CreateBrush(byte red, byte green, byte blue, double opacity)
    {
        SolidColorBrush brush = new(Color.FromRgb(red, green, blue)) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush CreateMoonBrush()
    {
        LinearGradientBrush brush = new(Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0x9A, 0x88, 0xFF), new Point(0.15, 0.1), new Point(0.75, 1)) { Opacity = 0.15 };
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush CreateHaloBrush()
    {
        RadialGradientBrush brush = new(Color.FromArgb(0x26, 0xB8, 0xAB, 0xFF), Color.FromArgb(0x00, 0xB8, 0xAB, 0xFF));
        brush.Freeze();
        return brush;
    }
}
