// frameOC - schermate iniziali: lingua, avviso, insegna al neon
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FrameOC {
sealed class Intro
{
    public readonly Window Window = Program.Load("intro.xaml");
    Window names;
    readonly DispatcherFrame frame = new DispatcherFrame();
    bool completed;
    T F<T>(string name) where T : class { return (T)names.FindName(name); }

    public Intro()
    {
        names = Window;
        // Finestra normale, grande come quella principale: si puo' ridimensionare, spostare o ingrandire
        Program.Fit(Window);
        Window.SourceInitialized += delegate { Native.DarkTitle(new System.Windows.Interop.WindowInteropHelper(Window).Handle); };
        Window.Closed += delegate { frame.Continue = false; };
        Torch.Attach(Window); Torch.Wall((Panel)Window.Content); Languages();
    }
    // Restituisce true quando l'utente ha accettato e l'insegna e' accesa; la finestra resta aperta finche' non appare quella principale
    public bool Run() { Window.Show(); Window.Activate(); Dispatcher.PushFrame(frame); return completed; }

    void Languages()
    {
        var page = F<ScrollViewer>("PLang"); var go = F<Button>("BtnLang");
        Action texts = delegate
        {
            page.FlowDirection = Program.Flow;
            F<TextBlock>("LTitle").Text = Testi.T("lang.title"); F<TextBlock>("LSub").Text = Testi.T("lang.sub"); go.Content = Testi.Up(Testi.T("lang.go"));
        };
        Program.LanguageCards(F<Panel>("LangGrid"), texts); texts();
        go.Click += delegate { Testi.Save(); Disclaimer(); };
        Window.ContentRendered += delegate { go.Focus(); };
    }
    void Disclaimer()
    {
        // Ricarica i testi nella lingua appena scelta, dentro la stessa finestra
        names = Program.Load("intro.xaml"); var content = names.Content; names.Content = null; Window.Content = content; Torch.Wall((Panel)content);
        F<ScrollViewer>("PLang").Visibility = Visibility.Collapsed;
        var page = F<ScrollViewer>("PDisc"); page.FlowDirection = Program.Flow; page.Visibility = Visibility.Visible;
        using (var s = Engine.Resource("logo.png")) F<Image>("Logo").Source = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        F<Image>("Logo").FlowDirection = FlowDirection.LeftToRight;
        var ok = F<CheckBox>("Accept"); var go = F<Button>("BtnGo");
        ok.Click += delegate { go.IsEnabled = ok.IsChecked == true; };
        F<TextBlock>("AcceptText").MouseLeftButtonUp += delegate { ok.IsChecked = ok.IsChecked != true; go.IsEnabled = ok.IsChecked == true; };
        F<Button>("BtnExit").Click += delegate { Window.Close(); };
        go.Click += delegate { page.Visibility = Visibility.Collapsed; Splash(); };
    }

    // ------------------------------------------------------------ insegna al neon
    // Coppie tempo, valore: salti netti, come un tubo che fa contatto
    static void Steps(UIElement target, double scale, params double[] v)
    {
        var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        for (int i = 0; i < v.Length; i += 2) a.KeyFrames.Add(new DiscreteDoubleKeyFrame(v[i + 1] * scale, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(v[i]))));
        target.BeginAnimation(UIElement.OpacityProperty, a);
    }
    // Come sopra, ma con passaggi graduali
    static void Ramp(UIElement target, params double[] v)
    {
        var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.HoldEnd };
        for (int i = 0; i < v.Length; i += 2) a.KeyFrames.Add(new LinearDoubleKeyFrame(v[i + 1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(v[i]))));
        target.BeginAnimation(UIElement.OpacityProperty, a);
    }
    static void Move(IAnimatable target, DependencyProperty p, double from, double to, double start, double length, IEasingFunction ease = null)
    {
        target.BeginAnimation(p, new DoubleAnimation(from, to, TimeSpan.FromSeconds(length)) { BeginTime = TimeSpan.FromSeconds(start), EasingFunction = ease, FillBehavior = FillBehavior.HoldEnd });
    }
    static Brush Radial(Color c, double x, double y, double rx, double ry)
    {
        var b = new RadialGradientBrush { Center = new Point(x, y), GradientOrigin = new Point(x, y), RadiusX = rx, RadiusY = ry };
        b.GradientStops.Add(new GradientStop(c, 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(c.A * .35), c.R, c.G, c.B), .5)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1)); b.Freeze(); return b;
    }
    // Muro di mattoni visibile solo dove arriva la luce del neon
    static Rectangle Wall(Color c, double x)
    {
        var g = Geometry.Parse("M0,0 H128 M0,32 H128 M32,0 V32 M96,32 V64"); g.Freeze();
        var tile = new DrawingBrush(new GeometryDrawing(null, new Pen(new SolidColorBrush(c), 2), g)) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 128, 64), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 128, 64), ViewboxUnits = BrushMappingMode.Absolute }; tile.Freeze();
        return new Rectangle { Fill = tile, OpacityMask = Radial(Color.FromArgb(120, 255, 255, 255), x, .42, .42, .5), Opacity = 0, IsHitTestVisible = false };
    }
    static Rectangle Light(Color c, double x) { return new Rectangle { Fill = Radial(Color.FromArgb(105, c.R, c.G, c.B), x, .42, .45, .55), Opacity = 0, IsHitTestVisible = false }; }

    void Splash()
    {
        var page = F<Grid>("PSplash"); page.Visibility = Visibility.Visible; page.Focusable = true; page.FocusVisualStyle = null; page.Focus();
        double end = 6.1;
        var warm = NeonSign.Orange; var pink = NeonSign.Pink;
        var wallA = Wall(warm, .40); var wallB = Wall(pink, .76); var lightA = Light(warm, .40); var lightB = Light(pink, .76);
        var scene = new Grid { RenderTransformOrigin = new Point(.5, .5) }; page.Children.Add(scene);
        foreach (var x in new[] { lightA, lightB, wallA, wallB }) scene.Children.Add(x);

        // Insegna, cavi e riflesso sul pavimento bagnato
        var board = new Canvas { Width = 1568, Height = 348 }; var sign = new NeonSign(false); var mirror = new NeonSign(false, true);
        foreach (var x in new[] { 98.0, 462, 993, 1430 }) { var top = x == 1430 ? 72 : 68; board.Children.Add(new Line { X1 = x, X2 = x, Y1 = -900, Y2 = top, Stroke = new SolidColorBrush(Color.FromRgb(0x24, 0x19, 0x2B)), StrokeThickness = 4 }); }
        var glass = new Canvas(); Canvas.SetTop(glass, 0); board.Children.Add(glass);
        var floor = new Grid { Width = 1568, Height = 348, Opacity = .30, OpacityMask = new LinearGradientBrush(Colors.White, Colors.Transparent, new Point(0, .15), new Point(0, .68)) };
        mirror.RenderTransformOrigin = new Point(.5, .5); mirror.RenderTransform = new ScaleTransform(1, -1); floor.Children.Add(mirror); Canvas.SetTop(floor, 262); board.Children.Add(floor);
        board.Children.Add(sign);
        var tag = Slogan(Testi.T("app.tagline"));
        var row = new Grid { Width = 1568 }; row.Children.Add(tag); Canvas.SetTop(row, 520); board.Children.Add(row);
        // L'insegna segue la dimensione della finestra anche durante l'animazione
        var view = new Viewbox { Child = board, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; scene.Children.Add(view);
        Action size = delegate { double w = page.ActualWidth, h = page.ActualHeight; if (w < 1 || h < 1) return; view.Width = Math.Min(w * .74, h * 2.2); view.Margin = new Thickness(0, 0, 0, h * .1); };
        page.SizeChanged += delegate { size(); }; page.UpdateLayout(); size();

        var timer = new DispatcherTimer();
        bool done = false;
        Action finish = delegate { if (done) return; done = true; timer.Stop(); completed = true; frame.Continue = false; };
        if (!SystemParameters.ClientAreaAnimation)
        {
            // Animazioni spente in Windows: insegna gia' accesa e ferma
            foreach (var l in sign.Letters.Concat(mirror.Letters)) l.Lit.Opacity = 1;
            foreach (var x in new UIElement[] { wallA, wallB, lightA, lightB, tag }) x.Opacity = 1;
            end = 1.8;
        }
        else Ignite(scene, board, sign, mirror, wallA, lightA, wallB, lightB, tag, end);
        timer.Interval = TimeSpan.FromSeconds(end); timer.Tick += delegate { finish(); }; timer.Start();
        page.MouseLeftButtonUp += delegate { finish(); };
        Window.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape || e.Key == Key.Enter || e.Key == Key.Space) { e.Handled = true; finish(); } };
    }
    // Slogan in caratteri squadrati gia' trasformati in forme; se la lingua non li prevede usa il testo normale
    static FrameworkElement Slogan(string text)
    {
        var metal = new LinearGradientBrush(Colors.White, Color.FromRgb(0xC9, 0xBF, 0xCF), 90); metal.Freeze();
        using (var r = new System.IO.StreamReader(Engine.Resource("slogan.txt")))
            for (string l; (l = r.ReadLine()) != null;)
                if (l.StartsWith(text + "=", StringComparison.Ordinal))
                {
                    var p = new Path { Data = Geometry.Parse(l.Substring(text.Length + 1)), Fill = metal, Opacity = 0, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
                    System.Windows.Automation.AutomationProperties.SetName(p, text); return p;
                }
        return new TextBlock { Text = text, FontFamily = (FontFamily)Application.Current.FindResource("Head"), FontSize = 50, FontWeight = FontWeights.Bold, Foreground = metal, Opacity = 0, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = Program.Flow };
    }
    void Ignite(Grid scene, Canvas board, NeonSign sign, NeonSign mirror, Rectangle wallA, Rectangle lightA, Rectangle wallB, Rectangle lightB, FrameworkElement tag, double end)
    {
        const double drain = 3.0, bang = 3.75;
        // I bagliori restano in memoria come immagini: cambia solo la loro intensita', quindi l'animazione e' leggera
        foreach (var l in sign.Letters.Take(5).Concat(mirror.Letters.Take(5))) l.Lit.CacheMode = new BitmapCache();
        // Buio, poi i tubi spenti emergono appena; la camera si avvicina piano
        Ramp(scene, 0, 0, .7, 1, end - .45, 1, end - .02, 0);
        var zoom = new ScaleTransform(.94, .94); scene.RenderTransform = zoom;
        foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
        {
            var a = new DoubleAnimationUsingKeyFrames();
            a.KeyFrames.Add(new LinearDoubleKeyFrame(.94, KeyTime.FromTimeSpan(TimeSpan.Zero))); a.KeyFrames.Add(new LinearDoubleKeyFrame(.985, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(bang))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(1.03, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(bang + .09)), new CubicEase { EasingMode = EasingMode.EaseOut }));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(bang + .75)), new CubicEase { EasingMode = EasingMode.EaseOut }));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(1.012, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(end))));
            zoom.BeginAnimation(p, a);
        }
        // FRAME: ogni lettera fa contatto per conto suo, la E e' il tubo difettoso; poi la corrente cala quando parte OC
        double[][] contact =
        {
            new[] { 1.00, .5, 1.05, 0, 1.60, .9, 1.66, .2, 1.72, 1 },
            new[] { .90, .3, .95, 0, 1.02, .7, 1.07, 0, 1.85, 1, 1.90, .4, 1.97, 1 },
            new[] { 1.30, .5, 1.36, 0, 2.05, 1, 2.10, 0, 2.16, 1 },
            new[] { .72, .6, .78, 0, 1.24, .8, 1.29, 0, 1.38, 1, 1.44, .3, 1.50, 1 },
            new[] { 1.50, .4, 1.55, 0, 1.95, .5, 2.00, 0, 2.28, .9, 2.34, .1, 2.42, .9, 2.47, 0, 2.66, 1 }
        };
        double[] dip = { drain, .55, drain + .08, .30, drain + .20, .42, drain + .34, .22, drain + .55, .34, bang, 1 };
        foreach (var s in new[] { sign, mirror })
            for (int i = 0; i < 5; i++) Steps(s.Letters[i].Lit, 1, contact[i].Concat(dip).ToArray());
        // OC: il gas si accende e corre lungo il tubo, poi esplode alla massima luce
        foreach (var s in new[] { sign, mirror })
            for (int i = 5; i < 7; i++)
            {
                var l = s.Letters[i]; double t = drain + .06 + (i - 5) * .16;
                Steps(l.Lit, 1, t, .55, t + .10, .85, t + .16, .6, t + .30, .9, t + .36, .7, bang, 1);
                foreach (var p in l.Glows.Concat(new[] { l.Core }))
                {
                    double run = 840 / p.StrokeThickness; p.StrokeDashArray = new DoubleCollection { run, run }; p.StrokeDashOffset = run;
                    Move(p, Shape.StrokeDashOffsetProperty, run, 0, t, bang - t, new QuadraticEase { EasingMode = EasingMode.EaseIn });
                }
            }
        // La luce sul muro segue i tubi accesi
        double[] warm = { .72, .15, .78, 0, .90, .1, .95, 0, 1.24, .2, 1.29, 0, 1.38, .25, 1.72, .42, 1.97, .58, 2.16, .74, 2.28, .84, 2.34, .74, 2.66, .92, drain, .5, drain + .08, .28, drain + .34, .22, drain + .55, .32, bang, 1 };
        Steps(wallA, 1, warm); Steps(lightA, 1, warm);
        foreach (var x in new UIElement[] { wallB, lightB }) Ramp(x, 0, 0, drain + .05, 0, bang - .02, .45, bang + .05, 1, bang + .5, .85, end, .85);

        // Sovraccarico: lampo bianco, onda di luce e scintille
        var flash = new NeonSign(true, true); foreach (var l in flash.Letters) { l.CoreBrush.Color = Colors.White; l.GlowBrush.Color = Colors.White; l.Tube.Opacity = 0; }
        flash.Opacity = 0; flash.CacheMode = new BitmapCache(); board.Children.Add(flash); Ramp(flash, 0, 0, bang - .01, 0, bang + .03, .95, bang + .5, 0);
        var soft = new CubicEase { EasingMode = EasingMode.EaseOut };
        for (int i = 0; i < 2; i++)
        {
            var grow = new ScaleTransform(.1, .1); var ring = new Ellipse { Width = 1500, Height = 1500, Stroke = new SolidColorBrush(i == 0 ? NeonSign.Pink : NeonSign.Orange), StrokeThickness = 10 - 4 * i, Opacity = 0, RenderTransformOrigin = new Point(.5, .5), RenderTransform = grow, IsHitTestVisible = false };
            Canvas.SetLeft(ring, 1310 - 750); Canvas.SetTop(ring, 174 - 750); board.Children.Insert(0, ring); double s = bang + .12 * i;
            Ramp(ring, 0, 0, s, 0, s + .03, .55 - .2 * i, s + .85, 0);
            Move(grow, ScaleTransform.ScaleXProperty, .12, 1.7, s, .9, soft); Move(grow, ScaleTransform.ScaleYProperty, .12, 1.7, s, .9, soft);
        }
        var rnd = new Random(7);
        for (int i = 0; i < 34; i++)
        {
            bool early = i < 8; double s = early ? 2.28 + .02 * i : bang + rnd.NextDouble() * .06, life = .55 + rnd.NextDouble() * .75, x = early ? 1074 : 1312, y = early ? 126 : 174;
            double angle = rnd.NextDouble() * Math.PI * 2, force = early ? 40 + rnd.NextDouble() * 70 : 130 + rnd.NextDouble() * 330, size = 3 + rnd.NextDouble() * 5;
            var move = new TranslateTransform(); var spark = new Ellipse { Width = size, Height = size, Fill = new SolidColorBrush(i % 3 == 0 ? Colors.White : early || i % 2 == 0 ? Color.FromRgb(0xFF, 0xC0, 0x80) : NeonSign.Pink), Opacity = 0, RenderTransform = move, IsHitTestVisible = false };
            Canvas.SetLeft(spark, x); Canvas.SetTop(spark, y); board.Children.Add(spark);
            Ramp(spark, 0, 0, s, 0, s + .02, 1, s + life * .6, .9, s + life, 0);
            Move(move, TranslateTransform.XProperty, 0, Math.Cos(angle) * force, s, life, soft);
            Move(move, TranslateTransform.YProperty, 0, Math.Sin(angle) * force * .5 + 260 * life * life, s, life, new QuadraticEase { EasingMode = EasingMode.EaseIn });
        }
        Ramp(tag, 0, 0, bang + .45, 0, bang + .95, 1);
    }
}
}
