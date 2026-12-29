// frameOC - la scritta FRAMEOC come insegna al neon: ogni lettera e' un tubo che si accende e cambia colore da solo
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FrameOC {
sealed class Letter
{
    public Canvas Lit; public Path Core, Tube; public Path[] Glows;
    public SolidColorBrush CoreBrush, GlowBrush;
}
sealed class NeonSign : Canvas
{
    // Linea centrale dei tubi, misurata sul logo originale (1568 x 348, tubo da 9)
    static readonly string[] Shapes =
    {
        "M70.5,70 H223.5 V124.5 H126.2 V157.8 H190.5 V194.8 H126.2 V277.8 H70.5 Z",
        "M250.5,70 H345 A66.7,66.7 0 0 1 376,196.5 L419.8,277.8 H356.5 L306.1,186.5 V277.8 H250.5 Z M306.7,122.2 H343.3 A14.5,14.5 0 0 1 343.3,151.2 H306.7 Z",
        "M539,70.7 L639,277.8 H575.2 L539,197.8 L502.6,277.8 H439.2 Z",
        "M657.5,70 L771.5,158 L885.5,70 V277.8 H831.8 V180 L771.5,226.8 L711.8,180 V277.8 H657.5 Z",
        "M914.5,70.3 H1071.5 V124.5 H970.5 V157.5 H1021.5 V190.5 H970.5 V223.5 H1071.5 V277.8 H914.5 Z",
        "M1096.2,174 A103.5,103.5 0 1 1 1303.2,174 A103.5,103.5 0 1 1 1096.2,174 Z M1149.2,174 A50.5,50.5 0 1 1 1250.2,174 A50.5,50.5 0 1 1 1149.2,174 Z",
        "M1497.4,97.7 A103.5,103.5 0 1 0 1497.4,250.3 L1459.2,214.6 A51.5,51.5 0 1 1 1459.2,133.4 Z",
    };
    public static readonly Color Cream = Color.FromRgb(0xFF, 0xF2, 0xE6), Orange = Color.FromRgb(0xFF, 0x96, 0x3C), Pink = Color.FromRgb(0xFF, 0x2E, 0x7B);
    public readonly List<Letter> Letters = new List<Letter>();

    static Path Tube(Geometry g, Brush stroke, double width, double blur = 0, double opacity = 1)
    {
        var p = new Path { Data = g, Stroke = stroke, StrokeThickness = width, Opacity = opacity, IsHitTestVisible = false };
        if (blur > 0) p.Effect = new BlurEffect { Radius = blur, RenderingBias = RenderingBias.Performance };
        return p;
    }
    public NeonSign(bool lit, bool simple = false)
    {
        Width = 1568; Height = 348; IsHitTestVisible = false;
        for (int i = 0; i < Shapes.Length; i++)
        {
            var g = Geometry.Parse(Shapes[i]); g.Freeze(); bool oc = i > 4;
            var l = new Letter { CoreBrush = new SolidColorBrush(oc ? Pink : Cream), GlowBrush = new SolidColorBrush(oc ? Pink : Orange), Lit = new Canvas { Opacity = lit ? 1 : 0 } };
            // Tubo spento: vetro scuro con un filo di riflesso
            l.Tube = Tube(g, new SolidColorBrush(Color.FromRgb(0x33, 0x26, 0x3C)), 9); Children.Add(l.Tube); Children.Add(Tube(g, new SolidColorBrush(Color.FromRgb(0x5E, 0x4C, 0x68)), 2, 0, .8));
            var wide = Tube(g, l.GlowBrush, 20, simple ? 40 : 62, .75); var tight = Tube(g, l.GlowBrush, 15, 18, .95);
            var haze = new Path { Data = g, Fill = l.GlowBrush, Opacity = .10 };
            l.Core = Tube(g, l.CoreBrush, 9); l.Glows = new[] { wide, tight };
            if (!simple) l.Lit.Children.Add(haze);
            l.Lit.Children.Add(wide); if (!simple) l.Lit.Children.Add(tight); l.Lit.Children.Add(l.Core);
            Children.Add(l.Lit); Letters.Add(l);
        }
    }

    // ------------------------------------------------ colori che scorrono
    static readonly Color[] Cycle = { Orange, Pink, Color.FromRgb(0xB0, 0x4D, 0xFF), Color.FromRgb(0x4D, 0x8D, 0xFF), Color.FromRgb(0x2E, 0xE6, 0xD6), Color.FromRgb(0xFF, 0xD0, 0x4D) };
    static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    static Color At(double x)
    {
        x = ((x % Cycle.Length) + Cycle.Length) % Cycle.Length; int i = (int)x; double t = x - i; t = t * t * (3 - 2 * t);
        return Mix(Cycle[i], Cycle[(i + 1) % Cycle.Length], t);
    }
    double phase;
    void Paint()
    {
        for (int i = 0; i < Letters.Count; i++)
        {
            var c = At(phase - i * .32); var l = Letters[i];
            l.GlowBrush.Color = c; l.CoreBrush.Color = Mix(c, Colors.White, i > 4 ? .12 : .78);
        }
    }
    // I colori cambiano solo mentre la finestra e' in primo piano: durante il gioco non consumano nulla
    public void Run(Window w)
    {
        phase = 1.6; Paint();
        if (!SystemParameters.ClientAreaAnimation) return;
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(66) };
        timer.Tick += delegate { if (Parent == null || !IsLoaded) { timer.Stop(); return; } phase += .024; Paint(); };
        EventHandler go = delegate { if (IsLoaded) timer.Start(); }, stop = delegate { timer.Stop(); };
        w.Activated += go; w.Deactivated += stop;
        Loaded += delegate { if (w.IsActive) timer.Start(); };
        Unloaded += delegate { timer.Stop(); w.Activated -= go; w.Deactivated -= stop; };
    }
}
}
