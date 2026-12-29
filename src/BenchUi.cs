// frameOC - pagina Benchmark
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace FrameOC {
sealed partial class MainUi
{
    // Riquadro ambra per gli avvisi
    NeonBorder Notice(string title, string text)
    {
        var p = new StackPanel(); if (title != null) p.Children.Add(Text(title, "H2", new Thickness(0, 0, 0, text == null ? 0 : 5)));
        if (text != null) { var t = Text(text, "Sub"); t.Foreground = Color("#F3DFC4"); p.Children.Add(t); }
        return new NeonBorder { Fill = Color("#33FF9A3C"), Stroke = Color("#FFB257"), Radius = 18, Line = 1.5, Padding = new Thickness(20, 14, 20, 14), Margin = new Thickness(0, 14, 12, 16), Child = p };
    }
    TextBlock Head(string text, double top) { var t = Text(text, "H2", new Thickness(0, top, 0, 10)); t.FontSize = 19; return t; }
    static Grid Columns(params double[] star)
    {
        var g = new Grid(); foreach (var s in star) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(s, GridUnitType.Star) }); return g;
    }
    static void Put(Grid g, FrameworkElement x, int col) { Grid.SetColumn(x, col); g.Children.Add(x); }
    static string Num(double v) { return v.ToString(Math.Abs(v) < 10 ? "0.00" : Math.Abs(v) < 100 ? "0.0" : "0", Testi.Culture); }

    bool benchNet;
    async Task ShowBench()
    {
        if (pc == null) return;
        var page = List("ListBench"); page.Children.Clear();
        var tabs = new WrapPanel { Margin = new Thickness(0, 16, 0, 6) }; page.Children.Add(tabs);
        foreach (bool net in new[] { false, true })
        {
            bool mine = net; var r = new RadioButton { Content = L(net ? "tab.net" : "tab.pc"), GroupName = "Bench", IsChecked = benchNet == net, Style = (Style)Application.Current.FindResource("Tab") };
            r.Checked += async delegate { benchNet = mine; await Busy(null, ShowBench); }; tabs.Children.Add(r);
        }
        if (benchNet) { await ShowNet("ListBench", ShowBench); return; }
        List<Gain> gains = null; List<Run> runs = null; int saved = 0;
        await Task.Run(() => { gains = Bench.Estimate(pc); runs = Bench.Load(); saved = Engine.ReadBackup().Count; });
        List<Run> before = runs.Where(r => r.Phase == "prima").ToList(), after = runs.Where(r => r.Phase == "dopo").ToList(), game = before.Where(r => r.Kind == "gioco").ToList();

        // ------------------------------------------------ stima
        page.Children.Add(Head(L("est.title"), 14)); page.Children.Add(Notice(null, L("est.note")));
        double avg = gains.Where(g => g.Auto).Sum(g => g.AvgHigh), low = gains.Where(g => g.Auto).Sum(g => g.LowHigh);
        var hero = new StackPanel(); hero.Children.Add(Text(L("est.total"), "Sub")); var big = Text(L("est.upto", Bench.Total(gains)), "H1", new Thickness(0, 4, 0, 6)); big.FontSize = 40; big.Foreground = (Brush)Application.Current.FindResource("Neon"); hero.Children.Add(big); hero.Children.Add(Text(L("est.totalnote"), "Sub"));
        if (Bench.Total(gains) > 0) page.Children.Add(Card(hero));
        var tiles = Columns(1, 1); int col = 0;
        foreach (var x in new[] { new { K = "est.avg", V = avg }, new { K = "est.low", V = low } })
        {
            var p = new StackPanel(); p.Children.Add(Text(L(x.K), "Sub")); string range = Bench.Range(x.V); var v = Text(range, "H1", new Thickness(0, 6, 0, 0)); v.FontSize = range.IndexOf('%') >= 0 ? 28 : 16; v.Foreground = (Brush)Application.Current.FindResource("Neon"); p.Children.Add(v);
            if (x.K == "est.avg" && game.Count > 0 && avg > .05) { double f = game.Average(r => r.V[0]); p.Children.Add(Text(L("est.from", Num(f), Num(f), Num(f * (1 + Math.Ceiling(avg - .05) / 100))), "Sub", new Thickness(0, 6, 0, 0))); }
            Put(tiles, Card(p), col++);
        }
        page.Children.Add(tiles);
        foreach (var g in gains)
        {
            var side = new StackPanel { MinWidth = 90 }; if (!g.NoRange) { string r = Bench.Range(Math.Max(g.AvgHigh, g.LowHigh)); var t = Text(r, r.IndexOf('%') >= 0 ? "H2" : "Sub"); t.MaxWidth = 130; t.HorizontalAlignment = HorizontalAlignment.Right; side.Children.Add(t); }
            if (g.Note != null) { var n = Text(Testi.Up(L(g.Note)), "Sub", new Thickness(0, 3, 0, 0)); n.FontSize = 11; n.FontWeight = FontWeights.SemiBold; n.Foreground = Color(g.Note == "est.optional" ? Red : g.Note == "est.manual" ? Amber : Violet); n.HorizontalAlignment = HorizontalAlignment.Right; side.Children.Add(n); }
            page.Children.Add(Row(g.Title, g.Text, side, null));
        }

        // ------------------------------------------------ misure
        page.Children.Add(Head(L("bench.title"), 22)); page.Children.Add(Card(Text(L("bench.how"), "Sub")));
        if (saved > 0 && before.Count == 0) page.Children.Add(Notice(null, L("bench.applied")));
        var pair = Columns(1, 1); page.Children.Add(pair); col = 0;
        foreach (var phase in new[] { "prima", "dopo" })
        {
            string ph = phase; var set = phase == "prima" ? before : after; string name = L(phase == "prima" ? "b.before" : "b.after");
            var p = new StackPanel(); var h = Text(name, "H1"); h.FontSize = 22; p.Children.Add(h);
            p.Children.Add(Text(set.Count == 0 ? L("b.none") : L("b.runs", set.Count(r => r.Kind == "gioco"), set.Count(r => r.Kind == "rapido")), "Sub", new Thickness(0, 6, 0, 12)));
            var w = new WrapPanel(); var a = new Button { Content = Testi.Up(L("b.game")), Style = (Style)Application.Current.FindResource("Main"), Margin = new Thickness(0, 0, 10, 8) }; var q = new Button { Content = Testi.Up(L("b.quick")), Margin = new Thickness(0, 0, 0, 8) };
            AutomationProperties.SetName(a, name + ": " + L("b.game")); AutomationProperties.SetName(q, name + ": " + L("b.quick"));
            a.Click += async delegate { await MeasureGame(ph); }; q.Click += async delegate { await MeasureQuick(ph); };
            w.Children.Add(a); w.Children.Add(q); p.Children.Add(w); Put(pair, Card(p), col++);
        }

        // ------------------------------------------------ confronto
        page.Children.Add(Head(L("r.head"), 14)); bool any = false;
        foreach (var kind in new[] { "gioco", "rapido" })
        {
            var x = before.Where(r => r.Kind == kind).ToList(); var y = after.Where(r => r.Kind == kind).ToList(); if (x.Count == 0 || y.Count == 0) continue;
            any = true; var names2 = x.Concat(y).Select(r => r.Game).Distinct().ToList();
            if (kind == "gioco" && names2.Count > 1) { page.Children.Add(Notice(null, L("b.mix"))); continue; }
            page.Children.Add(Table(kind, kind == "gioco" ? L("r.game", Ltr(names2[0])) : L("r.quick"), x, y));
            if (x.Count < 3 || y.Count < 3) page.Children.Add(Text(L("r.few"), "Sub", new Thickness(4, 0, 12, 14)));
        }
        if (!any) page.Children.Add(Card(Text(L("r.wait"), "Sub")));
        var end = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        if (runs.Count > 0) { var c = new Button { Content = Testi.Up(L("b.clear")), Margin = new Thickness(0, 0, 10, 8) }; c.Click += async delegate { if (!await Confirm(L("b.clearq"))) return; await Busy(null, async () => { Bench.Clear(); await ShowBench(); Status(L("st.ready")); }); }; end.Children.Add(c); }
        var lic = new Button { Content = Testi.Up(L("b.lic")), Margin = new Thickness(0, 0, 0, 8) }; lic.Click += async delegate { using (var s = new StreamReader(Engine.Resource("LICENZE.txt"))) await Modal(Ltr(s.ReadToEnd()), null, L("dlg.ok")); }; end.Children.Add(lic);
        page.Children.Add(end);
    }
    NeonBorder Table(string kind, string title, List<Run> x, List<Run> y)
    {
        var p = new StackPanel(); p.Children.Add(Text(title, "H2", new Thickness(0, 0, 0, 10)));
        var head = Columns(2.4, 1, 1, 2); Put(head, Text(L("b.before"), "Sub"), 1); Put(head, Text(L("b.after"), "Sub"), 2); p.Children.Add(head);
        var keys = kind == "gioco" ? Bench.GameKeys : Bench.QuickKeys;
        for (int i = 0; i < keys.Length; i++)
        {
            double a, b; int verdict; double diff = Bench.Compare(kind, i, x, y, out a, out b, out verdict); var g = Columns(2.4, 1, 1, 2); g.Margin = new Thickness(0, 8, 0, 0);
            Put(g, Text(L(keys[i]), "Sub", new Thickness(0, 0, 10, 0)), 0); bool whole = keys[i] == "m.proc"; Put(g, Text(whole ? Testi.N(a) : Num(a), "H2"), 1); Put(g, Text(whole ? Testi.N(b) : Num(b), "H2"), 2);
            var r = Text(verdict == 0 ? L("r.same") : Ltr((diff > 0 ? "+" : "") + diff.ToString("0.0", Testi.Culture) + "%") + "  " + L(verdict > 0 ? "r.better" : "r.worse"), "Sub"); r.FontWeight = FontWeights.SemiBold; r.Foreground = Color(verdict == 0 ? Grey : verdict > 0 ? Good : Red); Put(g, r, 3);
            p.Children.Add(g);
        }
        return Card(p);
    }

    // ---------------------------------------------------------------- misure
    void Progress(string text) { F<TextBlock>("MText").Text = text; }
    async Task Measure(Func<Task<bool>, CancellationToken, Task<string>> work, Func<Task> after = null)
    {
        var cancel = new CancellationTokenSource(); var closed = Modal("", null, L("b.cancel")); string text = null, error = null;
        var watch = closed.ContinueWith(t => cancel.Cancel(), TaskScheduler.Default);
        try { text = await work(closed, cancel.Token); } catch (OperationCanceledException) { } catch (Exception e) { error = e.Message; }
        bool stopped = closed.IsCompleted; Answer(false); if (!Window.IsLoaded) return;
        await (after ?? ShowBench)();
        if (error != null) Status(L("st.error", error), Red); else if (stopped) Status(L("st.cancel")); else if (text != null) Status(text, Good);
    }
    async Task MeasureGame(string phase)
    {
        if (!await Confirm(L("b.start"))) return;
#if TEST
        const int wait = 3, length = 3;
#else
        const int wait = 15, length = 60;
#endif
        await Measure(async (closed, stop) =>
        {
            for (int i = wait; i > 0; i--) { Progress(L("b.count", i)); await Task.Delay(1000, stop); }
            int pid; string game = Bench.Foreground(out pid); if (game == null) throw new InvalidOperationException(L("b.nogame"));
            SystemSounds.Asterisk.Play(); var clock = System.Diagnostics.Stopwatch.StartNew(); var job = Task.Run(() => Bench.Capture(pid, length, stop));
            do { Progress(L("b.run", Ltr(game), Math.Max(0, length - (int)clock.Elapsed.TotalSeconds))); await Task.WhenAny(job, Task.Delay(500)); } while (!job.IsCompleted);
            var v = await job; stop.ThrowIfCancellationRequested(); SystemSounds.Asterisk.Play();
            if (v == null) throw new InvalidOperationException(L("b.nodata"));
            Bench.Add(new Run { Phase = phase, Kind = "gioco", Game = game, V = v }); return L("b.done", Num(v[0]), Num(v[1]));
        });
    }
    async Task MeasureQuick(string phase)
    {
        if (!await Confirm(L("b.quickq"))) return;
        await Measure(async (closed, stop) =>
        {
            Progress(L("b.qrun", 0));
            var v = await Task.Run(() => Bench.Quick(n => Window.Dispatcher.BeginInvoke((Action)delegate { if (!closed.IsCompleted) Progress(L("b.qrun", n)); }), stop)); stop.ThrowIfCancellationRequested();
            Bench.Add(new Run { Phase = phase, Kind = "rapido", Game = "", V = v }); return L("st.ready");
        });
    }

    // ------------------------------------------- pagine da impostare a mano
    string gpuTab;
    async Task ShowPresets()
    {
        string now = null; bool saved = false; await Task.Run(() => { now = Preset.Current(pc); saved = Preset.HasSaved; });
        var list = List("ListPreset"); list.Children.Clear(); list.Children.Add(Head(L("pre.title"), 14)); list.Children.Add(Text(L("pre.sub"), "Sub", new Thickness(0, 0, 12, 14)));
        foreach (var id in Preset.Ids)
        {
            string key = id, name = Testi.Part("pre." + id, 0); FrameworkElement right;
            if (id == now) { var t = Text(Testi.Up(L("pre.active")), "Sub"); t.FontWeight = FontWeights.SemiBold; t.Foreground = Color(Good); right = t; }
            else
            {
                var b = new Button { Content = Testi.Up(L("pre.apply")), MinWidth = 110, Style = (Style)Application.Current.FindResource("Main") }; AutomationProperties.SetName(b, L("pre.apply") + ": " + name);
                b.Click += async delegate { if (await Confirm(L("pre.confirm", name))) await PresetWork(() => Preset.Apply(key, pc), L("pre.done", name)); }; right = b;
            }
            list.Children.Add(Row(name, Testi.Part("pre." + id, 1), right, null));
        }
        if (saved) { var r = new Button { Content = Testi.Up(L("pre.restore")), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) }; r.Click += async delegate { if (await Confirm(L("pre.askback"))) await PresetWork(Preset.Restore, L("pre.restored")); }; list.Children.Add(r); }
    }
    async Task PresetWork(Action work, string done)
    {
        bool ok = false; await Busy(null, async () => { try { await Task.Run(work); ok = true; } finally { await ShowPresets(); await RefreshTweaks(); } }); if (ok) Status(done, Good);
    }
    void BuildManual()
    {
        foreach (var p in new[] { "Tips", "Fort", "Gpu" }) List("Notice" + p).Children.Add(Notice(L(p == "Fort" ? "notice.fort" : "notice.title"), L(p == "Tips" ? "tips.sub" : p == "Fort" ? "fort.sub" : "gpu.sub")));
        List("NoticeVal").Children.Add(Notice(L("notice.title"), L("tips.sub")));
        foreach (var g in Engine.Data.Elements("guida"))
        {
            string id = (string)g.Attribute("id"), pageName = (string)g.Attribute("pagina"), tag = (string)g.Attribute("etichetta");
            List(pageName == "Gpu" ? "List" + tag : "List" + pageName).Children.Add(Row(Testi.Part(id, 0), Testi.Part(id, 1), null, pageName == "Gpu" ? null : tag));
        }
        foreach (var t in new[] { "NVIDIA", "AMD", "BIOS" })
        {
            string tab = t; var r = new RadioButton { Content = t, GroupName = "Gpu", Style = (Style)Application.Current.FindResource("Tab") };
            r.Checked += delegate { gpuTab = tab; GpuTab(); }; List("GpuTabs").Children.Add(r);
        }
        GpuTab();
    }
    // Si apre sulla scheda video trovata nel PC, finche' l'utente non sceglie
    void GpuTab()
    {
        string now = gpuTab ?? (pc != null && pc.Gpu != null && pc.Gpu.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0 && (pc.Gpu.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0 || pc.Gpu.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0) ? "AMD" : "NVIDIA");
        foreach (var t in new[] { "NVIDIA", "AMD", "BIOS" }) List("List" + t).Visibility = t == now ? Visibility.Visible : Visibility.Collapsed;
        if (gpuTab == null) { var r = List("GpuTabs").Children.OfType<RadioButton>().First(x => (string)x.Content == now); r.IsChecked = true; gpuTab = null; }
        else foreach (var r in List("GpuTabs").Children.OfType<RadioButton>()) if ((string)r.Content == now && r.IsChecked != true) r.IsChecked = true;
    }
}
}
