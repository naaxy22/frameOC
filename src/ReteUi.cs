// frameOC - pagina Rete
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace FrameOC {
sealed partial class MainUi
{
    static string PingText(PingStat s) { return s == null ? L("net.na") : L("net.fmt", Testi.N(Math.Round(s.Avg)), s.Jitter.ToString("0.0", Testi.Culture), Testi.N(Math.Round(s.Loss))); }
    static string Speed(double v) { return v <= 0 ? L("net.na") : Ltr(Num(v) + " Mbps"); }
    Task ShowNet() { return ShowNet("NetTest", null); }
    // Lo stesso test compare nella pagina Rete e nel Benchmark
    async Task ShowNet(string panel, Func<Task> after)
    {
        var runs = await Task.Run(() => Rete.LoadRuns()); var list = List(panel); if (after == null) list.Children.Clear();
        var go = new Button { Content = Testi.Up(L("net.go")), Style = (Style)Application.Current.FindResource("Main") }; AutomationProperties.SetName(go, L("net.go")); go.Click += async delegate { await MeasureNet(after ?? ShowNet); };
        list.Children.Add(Row(L("net.test"), L("net.desc"), go, null)); if (runs.Count == 0) return;
        NetRun now = runs[runs.Count - 1], old = runs.Count > 1 ? runs[0] : null;
        foreach (var v in Rete.Verdict(now))
        {
            var n = Notice(Testi.Part(v, 0), Testi.Part(v, 1)); if (v == "net.v.ok") { n.Fill = Color("#267FE8C3"); n.Stroke = Color(Good); } n.Margin = new Thickness(0, 0, 12, 12); list.Children.Add(n);
        }
        var p = new StackPanel(); Func<Grid> line = () => old == null ? Columns(1.5, 1.6) : Columns(1.35, 1.8, 1.65);
        var head = line(); Put(head, Text(L("net.now") + " (" + L(now.Wifi ? "net.wifi" : "net.cable") + ")", "Sub"), 1); if (old != null) Put(head, Text(L("net.prev") + " (" + L(old.Wifi ? "net.wifi" : "net.cable") + ")", "Sub"), 2); p.Children.Add(head);
        Action<string, Func<NetRun, string>> add = (key, get) =>
        {
            var g = line(); g.Margin = new Thickness(0, 9, 0, 0); Put(g, Text(L(key), "Sub", new Thickness(0, 0, 10, 0)), 0); var a = Text(get(now), "H2", new Thickness(0, 0, 10, 0)); a.FontSize = 14; Put(g, a, 1); if (old != null) { var b = Text(get(old), "Sub"); Put(g, b, 2); } p.Children.Add(g);
        };
        add("net.router", r => PingText(r.Router)); add("net.inet", r => PingText(r.Idle)); add("net.down", r => PingText(r.Down)); add("net.up", r => PingText(r.Up)); add("net.sdown", r => Speed(r.DownSpeed)); add("net.sup", r => Speed(r.UpSpeed));
        list.Children.Add(Card(p));
        var q = new StackPanel(); q.Children.Add(Text(L("net.reg"), "H2")); q.Children.Add(Text(L("net.regnote"), "Sub", new Thickness(0, 5, 0, 6))); bool first = true;
        foreach (var x in now.Regions)
        {
            var g = Columns(1.5, 1.6); g.Margin = new Thickness(0, 7, 0, 0); Put(g, Text(L(x.Key), "Sub"), 0); var t = Text(x.Value < 0 ? L("net.none") : Ltr(Testi.N(Math.Round(x.Value)) + " ms"), x.Value < 0 ? "Sub" : "H2"); if (x.Value >= 0) { t.FontSize = 14; if (first) t.Foreground = Color(Good); first = false; } Put(g, t, 1); q.Children.Add(g);
        }
        list.Children.Add(Card(q));
    }
    async Task MeasureNet(Func<Task> after)
    {
        if (!await Confirm(L("net.ask"))) return;
        await Measure(async (closed, stop) =>
        {
            var r = await Task.Run(() => Rete.Test(n => Window.Dispatcher.BeginInvoke((Action)delegate { if (!closed.IsCompleted) Progress(L("net.run" + n)); }), stop)); stop.ThrowIfCancellationRequested();
            Rete.Save(r); return L("net.done");
        }, after);
    }
    async Task RepairNet()
    {
        if (!await Confirm(L("dlg.net"))) return;
        await Busy(L("st.applying"), async () =>
        {
            int a = 0, b = 0; await Task.Run(() => { Engine.Run("netsh.exe", "int tcp set global autotuninglevel=normal rss=enabled", out a); Engine.Run("ipconfig.exe", "/flushdns", out b); });
            if (a == 0 && b == 0) Status(L("st.net"), Good); else Status(L("st.opfail", a != 0 ? a : b), Red);
        });
    }
}
}
