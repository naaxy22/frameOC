// frameOC - cornici, tasti e interruttori usati da tutta l'interfaccia
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace FrameOC {
// Cornice arrotondata. Con Depth diventa un tasto con uno spessore vero, che scende quando lo premi
public class NeonBorder : Decorator
{
    static DependencyProperty P(string name, Type type, object value, bool layout = false, PropertyChangedCallback changed = null)
    {
        return DependencyProperty.Register(name, type, typeof(NeonBorder), new FrameworkPropertyMetadata(value,
            FrameworkPropertyMetadataOptions.AffectsRender | (layout ? FrameworkPropertyMetadataOptions.AffectsMeasure : FrameworkPropertyMetadataOptions.None), changed));
    }
    public static readonly DependencyProperty FillProperty = P("Fill", typeof(Brush), null), StrokeProperty = P("Stroke", typeof(Brush), null),
        RadiusProperty = P("Radius", typeof(double), 16.0), LineProperty = P("Line", typeof(double), 1.0), PaddingProperty = P("Padding", typeof(Thickness), new Thickness(0), true),
        DepthProperty = P("Depth", typeof(double), 0.0, true), DownProperty = P("Down", typeof(double), 0.0, false, (o, e) => ((NeonBorder)o).Press((double)e.NewValue)), TravelProperty = P("Travel", typeof(double), 0.0, false, (o, e) => ((NeonBorder)o).InvalidateArrange()),
        SpotProperty = P("Spot", typeof(bool), false);
    public Brush Fill { get { return (Brush)GetValue(FillProperty); } set { SetValue(FillProperty, value); } }
    public Brush Stroke { get { return (Brush)GetValue(StrokeProperty); } set { SetValue(StrokeProperty, value); } }
    public double Radius { get { return (double)GetValue(RadiusProperty); } set { SetValue(RadiusProperty, value); } }
    public double Line { get { return (double)GetValue(LineProperty); } set { SetValue(LineProperty, value); } }
    public Thickness Padding { get { return (Thickness)GetValue(PaddingProperty); } set { SetValue(PaddingProperty, value); } }
    public double Depth { get { return (double)GetValue(DepthProperty); } set { SetValue(DepthProperty, value); } }
    public double Down { get { return (double)GetValue(DownProperty); } set { SetValue(DownProperty, value); } }
    public double Travel { get { return (double)GetValue(TravelProperty); } set { SetValue(TravelProperty, value); } }
    public bool Spot { get { return (bool)GetValue(SpotProperty); } set { SetValue(SpotProperty, value); } }

    public NeonBorder() { Loaded += delegate { if (Spot) Torch.Add(this); }; Unloaded += delegate { Torch.Remove(this); near = 0; }; }
    void Press(double to)
    {
        if (!Fx.On || !IsLoaded) { BeginAnimation(TravelProperty, null); Travel = to; return; }
        BeginAnimation(TravelProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(to > Travel ? 60 : 240)) { EasingFunction = to > Travel ? new QuadraticEase { EasingMode = EasingMode.EaseOut } : (IEasingFunction)new BackEase { Amplitude = .9, EasingMode = EasingMode.EaseOut } });
    }
    protected override Size MeasureOverride(Size s)
    {
        var p = Padding; double w = p.Left + p.Right, h = p.Top + p.Bottom + Depth;
        if (Child == null) return new Size(w, h);
        Child.Measure(new Size(Math.Max(0, s.Width - w), Math.Max(0, s.Height - h)));
        return new Size(Child.DesiredSize.Width + w, Child.DesiredSize.Height + h);
    }
    protected override Size ArrangeOverride(Size s)
    {
        var p = Padding;
        if (Child != null) Child.Arrange(new Rect(p.Left, p.Top + Depth * Travel, Math.Max(0, s.Width - p.Left - p.Right), Math.Max(0, s.Height - p.Top - p.Bottom - Depth)));
        return s;
    }
    // Luce del mouse: posizione nella cornice e intensita'
    Point light; double near;
    internal void Shine(Point p, double power) { if (power <= 0 && near <= 0) return; light = p; near = power; InvalidateVisual(); }
    static readonly Brush Side = Freeze(new LinearGradientBrush(Color.FromRgb(0x6A, 0x2C, 0x5A), Color.FromRgb(0x24, 0x0E, 0x2C), 90)), Gloss = Freeze(new LinearGradientBrush(Color.FromArgb(120, 255, 235, 245), Color.FromArgb(0, 255, 235, 245), 90));
    static Brush Freeze(Brush b) { b.Freeze(); return b; }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, d = Depth, h = ActualHeight - d, o = Line / 2, r = Math.Min(Radius, Math.Min(w, h) / 2), y = d * Travel;
        if (w <= Line || h <= Line) return;
        var pen = Stroke == null || Line <= 0 ? null : new Pen(Stroke, Line);
        if (d > 0) { dc.DrawRoundedRectangle(Side, new Pen(Side, 1), new Rect(.5, d, w - 1, h - .5), r, r); }
        var cap = new Rect(o, o + y, w - Line, h - Line); dc.DrawRoundedRectangle(Fill, pen, cap, r, r);
        if (d > 0) dc.DrawRoundedRectangle(null, new Pen(Gloss, 1), new Rect(1.5 + o, 1.5 + o + y, Math.Max(0, w - 3 - Line), Math.Max(0, h - 3 - Line)), Math.Max(0, r - 1.5), Math.Max(0, r - 1.5));
        if (near > 0)
        {
            var c = new GradientStopCollection { new GradientStop(Color.FromArgb((byte)(255 * near), 0xFF, 0xC0, 0x8A), 0), new GradientStop(Color.FromArgb((byte)(200 * near), 0xFF, 0x2E, 0x7B), .35), new GradientStop(Color.FromArgb((byte)(80 * near), 0xA2, 0x4D, 0xFF), .7), new GradientStop(Color.FromArgb(0, 0xA2, 0x4D, 0xFF), 1) };
            var edge = new RadialGradientBrush(c) { MappingMode = BrushMappingMode.Absolute, Center = light, GradientOrigin = light, RadiusX = Torch.Reach, RadiusY = Torch.Reach }; edge.Freeze();
            var glow = new RadialGradientBrush(Color.FromArgb((byte)(26 * near), 0xFF, 0x5A, 0x8A), Color.FromArgb(0, 0xFF, 0x5A, 0x8A)) { MappingMode = BrushMappingMode.Absolute, Center = light, GradientOrigin = light, RadiusX = Torch.Reach, RadiusY = Torch.Reach }; glow.Freeze();
            dc.DrawRoundedRectangle(glow, new Pen(edge, Math.Max(1.6, Line)), cap, r, r);
        }
    }
}

// La luce che segue il mouse: accende i bordi vicini e i mattoni dietro
static class Torch
{
    public const double Reach = 190;
    static readonly List<NeonBorder> all = new List<NeonBorder>(); static Window window; static FrameworkElement wall; static RadialGradientBrush mask; static int tick;
    public static void Add(NeonBorder b) { if (!all.Contains(b)) all.Add(b); }
    public static void Remove(NeonBorder b) { all.Remove(b); }
    public static void Attach(Window w)
    {
        window = w; w.PreviewMouseMove += (s, e) => Move(e.GetPosition(w)); w.MouseLeave += delegate { Dark(); }; w.Deactivated += delegate { Dark(); }; Fx.Changed += delegate { Dark(); };
    }
    public static void Wall(Panel host)
    {
        var g = Geometry.Parse("M0,0 H128 M0,32 H128 M32,0 V32 M96,32 V64"); g.Freeze();
        var tile = new DrawingBrush(new GeometryDrawing(null, new Pen(new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x5C)), 1.6), g)) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 128, 64), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 128, 64), ViewboxUnits = BrushMappingMode.Absolute }; tile.Freeze();
        mask = new RadialGradientBrush(Color.FromArgb(105, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)) { MappingMode = BrushMappingMode.Absolute, RadiusX = 300, RadiusY = 300 };
        wall = new Rectangle { Fill = tile, OpacityMask = mask, IsHitTestVisible = false, Opacity = 0 }; host.Children.Insert(0, wall);
    }
    static void Dark() { foreach (var b in all) b.Shine(new Point(), 0); if (wall != null) wall.Opacity = 0; }
    static void Move(Point p)
    {
        if (!Fx.On) return; int now = Environment.TickCount; if (now - tick >= 0 && now - tick < 15) return; tick = now;
        if (wall != null && wall.IsLoaded) { var q = window.TranslatePoint(p, wall); mask.Center = q; mask.GradientOrigin = q; wall.Opacity = 1; }
        foreach (var b in all)
        {
            if (!b.IsVisible) continue; var q = window.TranslatePoint(p, b); double dx = Math.Max(0, Math.Max(-q.X, q.X - b.ActualWidth)), dy = Math.Max(0, Math.Max(-q.Y, q.Y - b.ActualHeight)), far = Math.Sqrt(dx * dx + dy * dy);
            b.Shine(q, far >= Reach ? 0 : Math.Min(1, 1.15 - far / Reach));
        }
    }
}

// Interruttore: un tubo di vetro che si riempie di gas acceso, con una sfera che scorre
public sealed class Switch : FrameworkElement
{
    public static readonly DependencyProperty OnProperty = DependencyProperty.Register("On", typeof(bool), typeof(Switch), new FrameworkPropertyMetadata(false, (o, e) => ((Switch)o).Flip((bool)e.NewValue))),
        AtProperty = DependencyProperty.Register("At", typeof(double), typeof(Switch), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)),
        GasProperty = DependencyProperty.Register("Gas", typeof(double), typeof(Switch), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)),
        HotProperty = DependencyProperty.Register("Hot", typeof(bool), typeof(Switch), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender)),
        FocusedProperty = DependencyProperty.Register("Focused", typeof(bool), typeof(Switch), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public bool On { get { return (bool)GetValue(OnProperty); } set { SetValue(OnProperty, value); } }
    public double At { get { return (double)GetValue(AtProperty); } set { SetValue(AtProperty, value); } }
    public double Gas { get { return (double)GetValue(GasProperty); } set { SetValue(GasProperty, value); } }
    public bool Hot { get { return (bool)GetValue(HotProperty); } set { SetValue(HotProperty, value); } }
    public bool Focused { get { return (bool)GetValue(FocusedProperty); } set { SetValue(FocusedProperty, value); } }
    public Switch() { Width = 58; Height = 30; FlowDirection = FlowDirection.LeftToRight; }
    void Flip(bool on)
    {
        double to = on ? 1 : 0; if (!Fx.On || !IsLoaded) { BeginAnimation(AtProperty, null); BeginAnimation(GasProperty, null); At = to; Gas = to; return; }
        BeginAnimation(AtProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut } });
        if (!on) { BeginAnimation(GasProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(180))); return; }
        // Il tubo fa contatto due volte prima di restare acceso
        var g = new DoubleAnimationUsingKeyFrames(); foreach (var k in new[] { new[] { .10, .8 }, new[] { .15, .15 }, new[] { .25, .9 }, new[] { .30, .4 }, new[] { .38, 1 } }) g.KeyFrames.Add(new DiscreteDoubleKeyFrame(k[1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(k[0])))); BeginAnimation(GasProperty, g);
    }
    static Color C(double a, byte r, byte g, byte b) { return Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), r, g, b); }
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); var tube = new Rect(4, 5, 50, 20); double g = Gas, x = 14 + 30 * At;
        dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x0C, 0x06, 0x13), Color.FromRgb(0x34, 0x22, 0x40), 90), new Pen(new SolidColorBrush(Focused ? Colors.White : Hot ? Color.FromRgb(0xFF, 0x2E, 0x7B) : Color.FromRgb(0x5E, 0x46, 0x68)), Focused ? 2 : 1.2), tube, 10, 10);
        if (g > .01)
        {
            for (int i = 3; i > 0; i--) dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(C(.13 * g, 0xFF, 0x2E, 0x7B)), i * 3.2), tube, 10, 10);
            var fill = new Rect(7, 8, Math.Max(8, x - 1), 14); dc.DrawRoundedRectangle(new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(g, 0xFF, 0x9A, 0x3C), 0), new GradientStop(C(g, 0xFF, 0x2E, 0x7B), .55), new GradientStop(C(g, 0xB0, 0x5D, 0xFF), 1) }, 0), null, fill, 7, 7); dc.DrawRoundedRectangle(new SolidColorBrush(C(.55 * g, 255, 244, 236)), null, new Rect(11, 13.5, Math.Max(2, x - 14), 3), 1.5, 1.5);
        }
        var ball = new RadialGradientBrush(new GradientStopCollection { new GradientStop(Colors.White, 0), new GradientStop(On ? Color.FromRgb(0xFF, 0xE2, 0xD6) : Color.FromRgb(0xC9, 0xB8, 0xCE), .35), new GradientStop(On ? Color.FromRgb(0xC2, 0x3A, 0x6E) : Color.FromRgb(0x55, 0x40, 0x60), 1) }) { GradientOrigin = new Point(.35, .28), Center = new Point(.45, .42), RadiusX = .62, RadiusY = .62 };
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), null, new Point(x, 17), 11.5, 11.5); dc.DrawEllipse(ball, null, new Point(x, 15), 11, 11);
    }
}
}
