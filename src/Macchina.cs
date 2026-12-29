// frameOC - il PC in 3D della panoramica: si gira con il mouse e ogni pezzo porta alle sue impostazioni
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FrameOC {
// Effetti animati: seguono la scelta di Windows, la scheda video e l'interruttore nella panoramica
static class Fx
{
    static readonly string Store = Path.Combine(Engine.Dir, "effetti.txt");
    static bool wanted = true;
    public static event Action Changed;
    static Fx() { try { wanted = !File.Exists(Store) || File.ReadAllText(Store).Trim() != "0"; } catch (IOException) { } catch (UnauthorizedAccessException) { } }
#if TEST
    public static bool Possible { get { return true; } }
#else
    public static bool Possible { get { return SystemParameters.ClientAreaAnimation && RenderCapability.Tier >> 16 > 0; } }
#endif
    public static bool On
    {
        get { return wanted && Possible; }
        set { wanted = value; try { Directory.CreateDirectory(Engine.Dir); File.WriteAllText(Store, value ? "1" : "0"); } catch (IOException) { } catch (UnauthorizedAccessException) { } if (Changed != null) Changed(); }
    }
}

sealed class Part
{
    public string Id, Page, Name, Info, State; public Color Tint;
    public double[][] Boxes;          // centro x,y,z e dimensioni
    public double[] Middle;           // punto usato per l'ordine e per il nome
    public double[][] Trace;          // pista sulla scheda madre
    public double Target = .35, Level = .12, Lift, Spin, Flick;
}

sealed class Machine : FrameworkElement
{
    struct P3 { public double X, Y, Z; public P3(double x, double y, double z) { X = x; Y = y; Z = z; } }
    public readonly List<Part> Parts = new List<Part>();
    public event Action<Part> Hover, Open;
    Part hot, diving; double yaw = -.52, pitch = .56, vyaw, vpitch, dive, time, idle = 9; Point last, down; bool dragging, moved, running, keys, asleep; double rest; TimeSpan stamp;
    readonly List<KeyValuePair<Point[], Part>> hits = new List<KeyValuePair<Point[], Part>>();
    static readonly Typeface Face = new Typeface(new FontFamily("Bahnschrift, Segoe UI, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public Machine()
    {
        Focusable = true; FocusVisualStyle = null; FlowDirection = FlowDirection.LeftToRight; ClipToBounds = true; Cursor = Cursors.SizeAll;
        Action<string, string, Color, double[][], double[], double[][]> add = (id, page, c, boxes, mid, trace) => Parts.Add(new Part { Id = id, Page = page, Tint = c, Boxes = boxes, Middle = mid, Trace = trace });
        Func<double, double, double, double, double, double, double[]> b = (x, y, z, w, h, d) => new[] { x, y, z, w, h, d }; Func<double, double, double[]> t = (x, z) => new[] { x, z };
        add("mon", "Look", Color.FromRgb(0xFF, 0xF2, 0xE6), new[] { b(0, .3, -5.4, 2.6, .12, 1.3), b(0, .9, -5.6, .4, 1.2, .2), b(0, 3.2, -5.4, 7.2, 3.7, .22) }, new[] { 0, 3.2, -5.3 }, new[] { t(-5, 3.3), t(-5, -3.6), t(0, -3.6), t(0, -4.6) });
        add("cpu", "Game", Color.FromRgb(0xFF, 0x96, 0x3C), new[] { b(-1.7, .15, -1.4, 2.7, .3, 2.7), b(-1.7, .85, -1.4, 2.1, 1.1, 2.1) }, new[] { -1.7, 1.4, -1.4 }, new[] { t(-5, 3.3), t(-5, -1.4), t(-3, -1.4) });
        add("ram", "Sys", Color.FromRgb(0xB0, 0x5D, 0xFF), new[] { b(.75, .7, -1.4, .2, 1.4, 2.9), b(1.25, .7, -1.4, .2, 1.4, 2.9), b(1.75, .7, -1.4, .2, 1.4, 2.9), b(2.25, .7, -1.4, .2, 1.4, 2.9) }, new[] { 1.5, 1.5, -1.4 }, new[] { t(-5, 3.3), t(-5, .55), t(1.5, .55), t(1.5, 0) });
        add("net", "Net", Color.FromRgb(0x2E, 0xE6, 0xD6), new[] { b(4.2, .35, -2.6, 1.5, .7, 1.4) }, new[] { 4.2, 1.0, -2.6 }, new[] { t(-5, 3.3), t(-5, -3.4), t(3, -3.4), t(3, -2.6), t(3.4, -2.6) });
        add("tpm", "Priv", Color.FromRgb(0x5D, 0x9B, 0xFF), new[] { b(4.1, .17, -.2, 1.3, .34, 1.3) }, new[] { 4.1, .4, -.2 }, new[] { t(-5, 3.3), t(-5, .55), t(3, .55), t(3, -.2), t(3.4, -.2) });
        add("gpu", "Gpu", Color.FromRgb(0xFF, 0x2E, 0x7B), new[] { b(-1.1, 1.0, 1.9, 6.4, 1.7, .8), b(-1.1, .1, 1.9, 4.6, .2, .3) }, new[] { -1.1, 1.9, 1.9 }, new[] { t(-5, 3.3), t(-1.1, 3.3), t(-1.1, 2.3) });
        add("ssd", "Tools", Color.FromRgb(0xFF, 0xD0, 0x4D), new[] { b(3.9, .12, 2.1, 2.2, .2, .8) }, new[] { 3.9, .3, 2.1 }, new[] { t(-5, 3.3), t(2.4, 3.3), t(2.4, 2.1), t(2.8, 2.1) });
        Loaded += delegate { Wire(true); }; Unloaded += delegate { Wire(false); }; IsVisibleChanged += delegate { Stir(); Run(); };
    }
    Window window;
    void Wire(bool on)
    {
        if (on) { window = Window.GetWindow(this); if (window != null) { window.Activated += Wake; window.Deactivated += Wake; window.PreviewMouseMove += Moved; } Fx.Changed += Run; }
        else { if (window != null) { window.Activated -= Wake; window.Deactivated -= Wake; window.PreviewMouseMove -= Moved; } Fx.Changed -= Run; window = null; }
        Run();
    }
    void Wake(object s, EventArgs e) { Stir(); Run(); }
    void Moved(object s, MouseEventArgs e) { Stir(); }
    // Dopo dieci secondi senza mouse la scena si ferma; riparte al primo movimento
    void Stir() { rest = 0; if (asleep) { asleep = false; Run(); } }
    // Si muove solo se visibile e con la finestra in primo piano: durante il gioco non consuma nulla
    void Run()
    {
        bool go = window != null && window.IsActive && IsVisible && Fx.On && !asleep; if (!Fx.On) foreach (var p in Parts) { p.Level = p.Target; p.Flick = 0; }
        if (go != running) { running = go; if (go) { stamp = TimeSpan.Zero; CompositionTarget.Rendering += Frame; } else CompositionTarget.Rendering -= Frame; } InvalidateVisual();
    }
    // Quanto sono accesi i pezzi: 0..1, in base alle impostazioni consigliate attive
    public void Power(string page, double value)
    {
        Stir();
        foreach (var p in Parts.Where(x => x.Page == page)) { double v = .3 + .7 * value; if (v > p.Target + .01 && Fx.On) p.Flick = 1; p.Target = v; if (!running) p.Level = v; } InvalidateVisual();
    }

    void Frame(object s, EventArgs e)
    {
        // Da fermo bastano 30 fotogrammi al secondo
        var now = ((RenderingEventArgs)e).RenderingTime; if (stamp == TimeSpan.Zero) { stamp = now; return; } double dt = (now - stamp).TotalSeconds; if (dt < (idle > 1.5 && hot == null && diving == null && Parts.All(x => x.Flick <= 0 && x.Lift < .02) ? .030 : .014)) return;
        stamp = now; dt = Math.Min(dt, .05); time += dt; idle += dt; rest += dt;
        if (rest > 10 && !dragging && diving == null) { asleep = true; Run(); return; }
        if (!dragging)
        {
            yaw += vyaw * dt; pitch += vpitch * dt; double f = Math.Pow(.04, dt); vyaw *= f; vpitch *= f;
            // Lasciato fermo, torna piano verso la vista migliore e dondola appena
            if (idle > 3 && diving == null) { double home = -.52 + Math.Sin(time * .35) * .16, k = 1 - Math.Pow(.35, dt); yaw += Math.IEEERemainder(home - yaw, Math.PI * 2) * k; pitch += (.56 - pitch) * k; }
        }
        pitch = Math.Max(.18, Math.Min(1.25, pitch));
        foreach (var p in Parts)
        {
            p.Lift += ((p == hot ? 1 : 0) - p.Lift) * (1 - Math.Pow(.0004, dt)); p.Level += (p.Target - p.Level) * (1 - Math.Pow(.12, dt)); p.Flick = Math.Max(0, p.Flick - dt / 1.1); p.Spin += dt * (1.2 + 9 * p.Level * p.Level + 6 * p.Lift);
        }
        if (diving != null) { dive += dt / .38; if (dive >= 1) { var p = diving; diving = null; dive = 0; if (Open != null) Open(p); return; } }
        InvalidateVisual();
    }

    // ------------------------------------------------------------------ mouse
    Part At(Point p)
    {
        for (int i = hits.Count - 1; i >= 0; i--) { var q = hits[i].Key; bool inside = false; for (int a = 0, b = q.Length - 1; a < q.Length; b = a++) if (q[a].Y > p.Y != q[b].Y > p.Y && p.X < (q[b].X - q[a].X) * (p.Y - q[a].Y) / (q[b].Y - q[a].Y) + q[a].X) inside = !inside; if (inside) return hits[i].Value; }
        return null;
    }
    void Select(Part p) { if (p == hot) return; hot = p; if (!running) foreach (var x in Parts) x.Lift = x == p ? 1 : 0; Cursor = p == null ? Cursors.SizeAll : Cursors.Hand; if (Hover != null) Hover(p); InvalidateVisual(); }
    void Go(Part p) { if (p == null || diving != null) return; if (running) { diving = p; dive = 0; } else if (Open != null) Open(p); }
    protected override HitTestResult HitTestCore(PointHitTestParameters h) { return new PointHitTestResult(this, h.HitPoint); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (dragging)
        {
            if ((p - down).Length > 5) moved = true;
            if (moved) { double dx = (p.X - last.X) * .009, dy = (p.Y - last.Y) * .007; yaw += dx; pitch = Math.Max(.18, Math.Min(1.25, pitch + dy)); vyaw = dx * 40; vpitch = dy * 40; idle = 0; InvalidateVisual(); }
        }
        else Select(At(p));
        last = p;
    }
    protected override void OnMouseLeave(MouseEventArgs e) { if (!dragging) Select(null); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { keys = false; Focus(); last = down = e.GetPosition(this); dragging = true; moved = false; vyaw = vpitch = 0; CaptureMouse(); e.Handled = true; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { bool click = dragging && !moved; dragging = false; ReleaseMouseCapture(); if (click) Go(At(e.GetPosition(this))); e.Handled = true; }
    protected override void OnLostMouseCapture(MouseEventArgs e) { dragging = false; }
    // Da tastiera: frecce per cambiare pezzo, Invio per aprirlo
    protected override void OnKeyDown(KeyEventArgs e)
    {
        Stir(); keys = true; int step = e.Key == Key.Right || e.Key == Key.Down ? 1 : e.Key == Key.Left || e.Key == Key.Up ? -1 : 0; if (step != 0) { int i = Parts.IndexOf(hot); Select(Parts[i < 0 ? 0 : (i + step + Parts.Count) % Parts.Count]); e.Handled = true; }
        else if ((e.Key == Key.Enter || e.Key == Key.Space) && hot != null) { Go(hot); e.Handled = true; }
    }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { keys = Mouse.LeftButton != MouseButtonState.Pressed; InvalidateVisual(); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { if (!IsMouseOver) Select(null); InvalidateVisual(); }
    protected override AutomationPeer OnCreateAutomationPeer() { return new FrameworkElementAutomationPeer(this); }

    // ---------------------------------------------------------------- disegno
    double sy, cy, sp, cp, scale, ox, oy, cx3, cy3, cz3;
    P3 Turn(double x, double y, double z) { x -= cx3; y -= cy3; z -= cz3; double x1 = x * cy + z * sy, z1 = -x * sy + z * cy; return new P3(x1, y * cp - z1 * sp, y * sp + z1 * cp); }
    Point Flat(P3 p) { double k = scale * 19 / Math.Max(3, 19 - p.Z); return new Point(ox + p.X * k, oy - p.Y * k); }
    Point Pt(double x, double y, double z) { return Flat(Turn(x, y, z)); }
    static Color Fade(Color c, double a) { return Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B); }
    static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    static Brush Ink(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    static Pen Line(Color c, double w) { var p = new Pen(Ink(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    static Geometry Shape(IList<Point> p, bool closed) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(p[0], closed, closed); c.PolyLineTo(p.Skip(1).ToList(), true, true); } g.Freeze(); return g; }
    // Un tubo al neon: alone largo, alone stretto, anima chiara
    static void Tube(DrawingContext dc, Geometry g, Color c, double power, double width)
    {
        if (power > .25) { dc.DrawGeometry(null, Line(Fade(c, .10 * power), width * 9), g); dc.DrawGeometry(null, Line(Fade(c, .22 * power), width * 4.2), g); }
        dc.DrawGeometry(null, Line(Fade(Mix(Color.FromRgb(0x6A, 0x50, 0x76), Mix(c, Colors.White, .25 + .35 * power), Math.Min(1, power * 1.15)), .55 + .45 * power), width), g);
    }
    Point[] Ring(double x, double y, double z, double r, bool front, int n = 28) { return Enumerable.Range(0, n).Select(i => { double a = i * Math.PI * 2 / n; return front ? Pt(x + Math.Cos(a) * r, y + Math.Sin(a) * r, z) : Pt(x + Math.Cos(a) * r, y, z + Math.Sin(a) * r); }).ToArray(); }
    void Fan(DrawingContext dc, double x, double y, double z, double r, bool front, double spin, Color c, double power)
    {
        Tube(dc, Shape(Ring(x, y, z, r, front), true), c, power, 1.5); var g = new StreamGeometry();
        using (var k = g.Open()) for (int i = 0; i < 7; i++)
        {
            double a = spin + i * Math.PI * 2 / 7; Func<double, double, Point> at = (rr, aa) => front ? Pt(x + Math.Cos(aa) * rr, y + Math.Sin(aa) * rr, z) : Pt(x + Math.Cos(aa) * rr, y, z + Math.Sin(aa) * rr);
            k.BeginFigure(at(r * .22, a), false, false); k.QuadraticBezierTo(at(r * .62, a + .12), at(r * .9, a + .55), true, false);
        }
        g.Freeze(); dc.DrawGeometry(null, Line(Fade(Mix(c, Colors.White, .2), .3 + .5 * power), 1.6), g);
    }
    static readonly int[][] Faces = { new[] { 0, 1, 2, 3 }, new[] { 7, 6, 5, 4 }, new[] { 4, 5, 1, 0 }, new[] { 3, 2, 6, 7 }, new[] { 1, 5, 6, 2 }, new[] { 4, 0, 3, 7 } };   // davanti, dietro, sotto, sopra, destra, sinistra
    static readonly double[] Shade = { .55, .25, .1, 1, .35, .3 };
    bool[] Box(DrawingContext dc, double[] b, double up, Color c, double power, Part part, double width)
    {
        var v = new Point[8]; for (int i = 0; i < 8; i++) v[i] = Pt(b[0] + (i % 4 == 1 || i % 4 == 2 ? .5 : -.5) * b[3], b[1] + up + (i % 4 > 1 ? .5 : -.5) * b[4], b[2] + (i < 4 ? .5 : -.5) * b[5]);
        var seen = new bool[6];
        for (int f = 0; f < 6; f++)
        {
            var q = Faces[f].Select(i => v[i]).ToArray(); double area = 0; for (int i = 0; i < 4; i++) area += q[i].X * q[(i + 1) % 4].Y - q[(i + 1) % 4].X * q[i].Y; if (area >= 0) continue; seen[f] = true;
            var body = Mix(Color.FromRgb(0x12, 0x0A, 0x1A), Color.FromRgb(0x3A, 0x24, 0x4A), Shade[f]); body = Mix(body, c, (.05 + .16 * power) * Shade[f]); var g = Shape(q, true);
            dc.DrawGeometry(Ink(Fade(body, .96)), null, g); Tube(dc, g, c, power, width); if (part != null) hits.Add(new KeyValuePair<Point[], Part>(q, part));
        }
        return seen;
    }
    void Lines(DrawingContext dc, Color c, double power, double width, bool closed, params double[] v) { var p = new List<Point>(); for (int i = 0; i < v.Length; i += 3) p.Add(Pt(v[i], v[i + 1], v[i + 2])); Tube(dc, Shape(p, closed), c, power, width); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 40 || h < 40) return; dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        double d = dive * dive * (3 - 2 * dive); cx3 = 0; cy3 = 1.05; cz3 = -.9; if (diving != null) { cx3 += (diving.Middle[0] - cx3) * d; cy3 += (diving.Middle[1] - cy3) * d; cz3 += (diving.Middle[2] - cz3) * d; }
        sy = Math.Sin(yaw); cy = Math.Cos(yaw); sp = Math.Sin(pitch); cp = Math.Cos(pitch); scale = Math.Min(w / 15.5, h / 12.8) * (1 + 2.6 * d); ox = w / 2; oy = h * .52; hits.Clear();
        // Luce sotto la scheda
        double all = Parts.Average(p => p.Level); var under = new RadialGradientBrush(Fade(Color.FromRgb(0xFF, 0x2E, 0x7B), .10 + .22 * all), Fade(Color.FromRgb(0xA2, 0x4D, 0xFF), 0)); under.Freeze(); dc.DrawEllipse(under, null, new Point(ox, oy + scale * 1.2), scale * 8.4, scale * 4.6);

        var order = Parts.Select(p => new { P = p, Z = Turn(p.Middle[0], 0, p.Middle[2]).Z }).OrderBy(x => x.Z).ToList(); bool boardDone = false;
        foreach (var o in order)
        {
            bool behind = o.P.Id == "mon" && Turn(0, 0, -5.4).Z < Turn(0, 0, 0).Z;
            if (!boardDone && !behind) { Board(dc); boardDone = true; }
            Draw(dc, o.P);
        }
        // Prima i nomi piu' in alto; chi si sovrappone sale
        placed.Clear(); if (diving == null) foreach (var p in Parts.OrderBy(p => p == hot ? 0 : 1).ThenBy(p => Pt(p.Middle[0], p.Middle[1], p.Middle[2]).Y)) Label(dc, p);
        if (IsKeyboardFocused && keys) dc.DrawRoundedRectangle(null, Line(Color.FromArgb(120, 255, 255, 255), 1), new Rect(1, 1, w - 2, h - 2), 18, 18);
    }
    void Board(DrawingContext dc)
    {
        var c = Color.FromRgb(0xA2, 0x6B, 0xC4); Box(dc, new[] { 0, -.17, 0, 11.2, .3, 8.0 }, 0, c, .3, null, 1.3);
        foreach (var x in new[] { -5.2, 5.2 }) foreach (var z in new[] { -3.7, 3.7 }) dc.DrawGeometry(null, Line(Fade(c, .6), 1.2), Shape(Ring(x, 0, z, .16, false, 12), true));
        foreach (var p in Parts)
        {
            double power = Power(p); var line = p.Trace.Select(q => Pt(q[0], .01, q[1])).ToArray(); Tube(dc, Shape(line, false), p.Tint, power * .55, 1.1);
            if (!Fx.On || power < .32) continue;
            // La corrente corre lungo la pista fino al pezzo
            double len = 0; for (int i = 1; i < p.Trace.Length; i++) len += Math.Abs(p.Trace[i][0] - p.Trace[i - 1][0]) + Math.Abs(p.Trace[i][1] - p.Trace[i - 1][1]);
            for (int n = 0; n < 2; n++)
            {
                double at = (time * (2.2 + 3 * p.Level) + n * len / 2 + Parts.IndexOf(p) * 1.7) % len;
                for (int i = 1; i < p.Trace.Length; i++) { double s = Math.Abs(p.Trace[i][0] - p.Trace[i - 1][0]) + Math.Abs(p.Trace[i][1] - p.Trace[i - 1][1]); if (at <= s && s > 0) { double k = at / s; var q = Pt(p.Trace[i - 1][0] + (p.Trace[i][0] - p.Trace[i - 1][0]) * k, .02, p.Trace[i - 1][1] + (p.Trace[i][1] - p.Trace[i - 1][1]) * k); dc.DrawEllipse(Ink(Fade(p.Tint, .28 * power)), null, q, 7, 7); dc.DrawEllipse(Ink(Mix(p.Tint, Colors.White, .7)), null, q, 2.2, 2.2); break; } at -= s; }
            }
        }
        // Ingresso dell'alimentazione
        Box(dc, new[] { -5, .16, 3.3, .7, .3, .7 }, 0, c, .5, null, 1.2);
    }
    // Quando un pezzo riceve corrente fa contatto come un tubo al neon
    double Power(Part p) { double f = p.Flick <= 0 ? 1 : Math.Sin(p.Flick * 47) * Math.Sin(p.Flick * 29) > .1 ? .35 : 1; return Math.Min(1, p.Level * f + .35 * p.Lift); }
    void Draw(DrawingContext dc, Part p)
    {
        double power = Power(p), up = p.Lift * .45; var c = p.Tint; bool[] top = null;
        foreach (var b in p.Boxes.OrderBy(b => b[1] > 1.5 ? 1 : 0).ThenBy(b => Turn(b[0], b[1], b[2]).Z)) { var seen = Box(dc, b, up, c, power, p, 1.5); if (top == null || b == p.Boxes[p.Boxes.Length > 2 ? 2 : p.Id == "cpu" ? 1 : 0]) top = seen; }
        if (p.Id == "cpu") { Fan(dc, -1.7, 1.42 + up, -1.4, .86, false, p.Spin, c, power); }
        else if (p.Id == "gpu" && top[0]) { Fan(dc, -2.75, 1.0 + up, 2.31, .66, true, -p.Spin, c, power); Fan(dc, -.95, 1.0 + up, 2.31, .66, true, -p.Spin, c, power); Lines(dc, c, power, 1.6, false, .35, .6 + up, 2.31, 1.7, .6 + up, 2.31); Lines(dc, c, power, 1.6, false, .35, 1.0 + up, 2.31, 1.7, 1.0 + up, 2.31); Lines(dc, c, power, 1.6, false, .35, 1.4 + up, 2.31, 1.7, 1.4 + up, 2.31); }
        else if (p.Id == "ssd") { Lines(dc, c, power * .8, 1.2, true, 3.0, .23 + up, 1.85, 3.7, .23 + up, 1.85, 3.7, .23 + up, 2.35, 3.0, .23 + up, 2.35); Lines(dc, c, power * .8, 1.2, true, 3.95, .23 + up, 1.85, 4.65, .23 + up, 1.85, 4.65, .23 + up, 2.35, 3.95, .23 + up, 2.35); }
        else if (p.Id == "tpm") Lines(dc, c, power, 1.6, true, 4.1, .35 + up, -.62, 4.48, .35 + up, -.48, 4.44, .35 + up, -.05, 4.1, .35 + up, .25, 3.76, .35 + up, -.05, 3.72, .35 + up, -.48);
        else if (p.Id == "net")
        {
            foreach (var x in new[] { 3.75, 4.65 }) Lines(dc, c, power, 2.6, false, x, .7 + up, -2.9, x, 2.5 + up, -3.05);
            for (int i = 0; i < 3; i++) { double k = Fx.On ? (time * .7 + i / 3.0) % 1 : (i + 1) / 3.5, r = .3 + 1.1 * k; dc.DrawGeometry(null, Line(Fade(c, (1 - k) * .75 * power), 1.6), Shape(Enumerable.Range(0, 13).Select(n => { double a = Math.PI * (.2 + .6 * n / 12); return Pt(4.2 + Math.Cos(a) * r, 2.0 + up + Math.Sin(a) * r, -3); }).ToArray(), false)); }
        }
        else if (p.Id == "mon" && top[0])
        {
            double z = -5.28, y = up; Lines(dc, c, power * .6, 1.2, false, -3.4, 4.55 + y, z, 3.4, 4.55 + y, z); Lines(dc, Color.FromRgb(0xFF, 0x96, 0x3C), power, 1.8, true, -3.1, 1.75 + y, z, -1.2, 1.75 + y, z, -1.2, 4.2 + y, z, -3.1, 4.2 + y, z);
            Lines(dc, Color.FromRgb(0xFF, 0x2E, 0x7B), power, 1.8, true, -.8, 3.2 + y, z, 3.1, 3.2 + y, z, 3.1, 4.2 + y, z, -.8, 4.2 + y, z); Lines(dc, Color.FromRgb(0xB0, 0x5D, 0xFF), power, 1.8, true, -.8, 1.75 + y, z, .95, 1.75 + y, z, .95, 2.8 + y, z, -.8, 2.8 + y, z); Lines(dc, Color.FromRgb(0x2E, 0xE6, 0xD6), power, 1.8, true, 1.35, 1.75 + y, z, 3.1, 1.75 + y, z, 3.1, 2.8 + y, z, 1.35, 2.8 + y, z);
        }
    }
    readonly List<Rect> placed = new List<Rect>();
    void Label(DrawingContext dc, Part p)
    {
        if (p.Name == null) return; double y = p.Id == "mon" ? 5.05 : p.Id == "net" ? 2.7 : p.Middle[1] + .15; var a = Pt(p.Middle[0], y + p.Lift * .45, p.Middle[2]);
        var text = new FormattedText(p.Name, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, 12 + 2 * p.Lift, Ink(Mix(p.Tint, Colors.White, .55)), VisualTreeHelper.GetDpi(this).PixelsPerDip); double tw = text.Width + 18, th = text.Height + 8, x = Math.Max(4, Math.Min(ActualWidth - tw - 4, a.X - tw / 2)), ty = a.Y - 16 - th;
        for (int n = 0; n < 12; n++) { var hit = placed.FirstOrDefault(q => q.Width > 0 && q.IntersectsWith(new Rect(x - 2, ty - 2, tw + 4, th + 4))); if (hit.Width <= 0) break; ty = hit.Top - th - 4; }
        ty = Math.Max(4, ty); placed.Add(new Rect(x, ty, tw, th));
        dc.DrawLine(Line(Fade(p.Tint, .35 + .5 * p.Lift), 1), a, new Point(a.X, ty + th)); dc.DrawRoundedRectangle(Ink(Color.FromArgb((byte)(175 + 60 * p.Lift), 0x12, 0x0A, 0x1A)), Line(Fade(p.Tint, .3 + .6 * p.Lift), 1), new Rect(x, ty, tw, th), th / 2, th / 2);
        dc.DrawText(text, new Point(x + 9, ty + 4)); var r = new Rect(x, ty, tw, th); hits.Add(new KeyValuePair<Point[], Part>(new[] { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft }, p));
    }
}
}
