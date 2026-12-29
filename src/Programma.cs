// frameOC 10 - programma e finestra principale
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

[assembly: AssemblyTitle("frameOC")]
[assembly: AssemblyProduct("frameOC")]
[assembly: AssemblyDescription("Impostazioni di Windows per i giochi, con ripristino")]
[assembly: AssemblyCompany("frameOC")]
[assembly: AssemblyCopyright("frameOC 2026")]
[assembly: AssemblyVersion("10.1.0.0")]
[assembly: AssemblyFileVersion("10.1.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace FrameOC {
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        try
        {
            Testi.Start();
#if TEST
            if (args.Length > 0) { Fake.SelfTest(); return; }
#endif
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (s, e) => { MessageBox.Show(Testi.T("err.generic", e.Exception.Message), "frameOC", MessageBoxButton.OK, MessageBoxImage.Error); e.Handled = true; };
            using (var s = Engine.Resource("stile.xaml")) app.Resources = (ResourceDictionary)XamlReader.Load(s);
            var intro = new Intro();
            if (intro.Run())
            {
                var main = new MainUi().Window; Follow(intro.Window, main); main.ContentRendered += delegate { intro.Window.Close(); };
                main.ShowDialog();
            }
            app.Shutdown();
        }
        catch (Exception e) { MessageBox.Show(Testi.T("err.start", e.Message), "frameOC", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    public static void Fit(Window w)
    {
        w.Width = Math.Max(w.MinWidth, Math.Min(w.Width, SystemParameters.WorkArea.Width - 20)); w.Height = Math.Max(w.MinHeight, Math.Min(w.Height, SystemParameters.WorkArea.Height - 20));
    }
    // La finestra principale si apre dove l'utente ha lasciato quella iniziale, con la stessa dimensione
    static void Follow(Window from, Window to)
    {
        var r = from.WindowState == WindowState.Normal ? new Rect(from.Left, from.Top, from.ActualWidth, from.ActualHeight) : from.RestoreBounds; if (r.IsEmpty || r.Width < 1) return;
        to.WindowStartupLocation = WindowStartupLocation.Manual; to.Left = r.Left; to.Top = r.Top; to.Width = Math.Max(to.MinWidth, r.Width); to.Height = Math.Max(to.MinHeight, r.Height);
        if (from.WindowState == WindowState.Maximized) to.WindowState = WindowState.Maximized;
    }
    public static FlowDirection Flow { get { return Testi.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; } }
    // Carica una finestra mettendo i testi nella lingua scelta: {{chiave}} normale, {{^chiave}} in maiuscolo
    public static Window Load(string name)
    {
        string xaml; using (var r = new StreamReader(Engine.Resource(name))) xaml = r.ReadToEnd();
        xaml = Regex.Replace(xaml, @"\{\{(\^?)([\w.]+)\}\}", m =>
        {
            string t = Testi.T(m.Groups[2].Value); if (m.Groups[1].Length > 0) t = Testi.Up(t);
            return t.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        });
        var w = (Window)XamlReader.Parse(xaml);
        using (var s = Engine.Resource("icona.ico")) w.Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        return w;
    }
    public static void LanguageCards(Panel grid, Action changed)
    {
        foreach (var l in Testi.Lingue)
        {
            string code = l[0];
            var r = new RadioButton { Content = l[1], Tag = code.ToUpperInvariant(), GroupName = "Lingua", IsChecked = code == Testi.Code, Style = (Style)Application.Current.FindResource("Lingua") };
            AutomationProperties.SetName(r, l[1]);
            r.Checked += delegate { Testi.Use(code); changed(); };
            grid.Children.Add(r);
        }
    }
}

sealed partial class MainUi
{
    const string Good = "#7FE8C3", Red = "#FF7A6B", Amber = "#FFC46B", Grey = "#C4B2C8", Violet = "#D3A6FF";
    static readonly string[] TweakPages = { "Game", "Val", "Sys", "Net", "Priv", "Look" };
    static readonly string[] Pages = { "Home", "Bench", "Game", "Tips", "Fort", "Val", "Gpu", "Sys", "Net", "Priv", "Look", "Apps", "Tools", "Back", "Lang" };
    public readonly Window Window = Program.Load("finestra.xaml");
    Window names;              // finestra da cui arrivano gli elementi: cambia quando si cambia lingua
    TaskCompletionSource<bool> answer;
    PcInfo pc;
    readonly List<CheckBox> boxes = new List<CheckBox>(), apps = new List<CheckBox>();
    string page = "Home";

    T F<T>(string name) where T : class { return (T)names.FindName(name); }
    Panel List(string name) { return F<Panel>(name); }
    Button B(string name) { return F<Button>(name); }
    static Brush Color(string c) { return (Brush)new BrushConverter().ConvertFromString(c); }
    void Status(string text, string color = Grey) { var t = F<TextBlock>("Status"); t.Text = text; t.Foreground = Color(color); }
    static string L(string key, params object[] args) { return args.Length == 0 ? Testi.T(key) : Testi.T(key, args); }
    static string Title(Tweak t) { return Testi.Part(t.Id, 0); }
    static string Bullets(IEnumerable<string> list) { return "\u2022 " + string.Join("\n\u2022 ", list); }
    // Percorsi e misure restano da sinistra a destra anche in arabo
    static string Ltr(string text) { return Testi.RightToLeft ? "\u202A" + text + "\u202C" : text; }
    // Domanda dentro la finestra, con i pulsanti nella lingua scelta
    Task<bool> Confirm(string text) { return Modal(text, L("dlg.yes"), L("dlg.no")); }
    Task<bool> Modal(string text, string yes, string no)
    {
        answer = new TaskCompletionSource<bool>();
        F<TextBlock>("MText").Text = text; B("MYes").Visibility = yes == null ? Visibility.Collapsed : Visibility.Visible; if (yes != null) B("MYes").Content = Testi.Up(yes); B("MNo").Content = Testi.Up(no);
        F<Grid>("Root").IsEnabled = false; F<Grid>("Modal").Visibility = Visibility.Visible; B("MNo").Focus();
        return answer.Task;
    }
    void Answer(bool yes)
    {
        var a = answer; if (a == null) return;
        answer = null; F<Grid>("Modal").Visibility = Visibility.Collapsed; F<Grid>("Root").IsEnabled = true; a.SetResult(yes);
    }
    // Blocca la finestra durante il lavoro e mostra gli errori in basso
    async Task Busy(string text, Func<Task> work)
    {
        var root = F<Grid>("Root"); root.IsEnabled = false; if (text != null) Status(text);
        try { await work(); } catch (Exception e) { Status(L("st.error", e.Message), Red); } finally { root.IsEnabled = true; }
    }
    static void Open(string file, string args = "") { Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true }); }

    // ---------------------------------------------------------------- elementi
    TextBlock Text(string text, string style, Thickness margin = default(Thickness))
    {
        return new TextBlock { Text = text, Style = (Style)Application.Current.FindResource(style), Margin = margin };
    }
    NeonBorder Card(UIElement child) { return new NeonBorder { Style = (Style)Application.Current.FindResource("Card"), Child = child }; }
    NeonBorder Row(string title, string desc, FrameworkElement right, string tag)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var head = new WrapPanel(); head.Children.Add(Text(title, "H2", new Thickness(0, 0, 10, 0)));
        if (!string.IsNullOrEmpty(tag))
        {
            string label = Testi.T("tag." + tag); if (label.StartsWith("tag.", StringComparison.Ordinal)) label = tag;
            var t = Text(Testi.Up(label), "Sub"); t.FontSize = 11; t.FontWeight = FontWeights.SemiBold; t.VerticalAlignment = VerticalAlignment.Center;
            t.Foreground = Color(tag == "test" ? Amber : tag == "risk" ? Red : Violet); head.Children.Add(t);
        }
        var left = new StackPanel { Margin = new Thickness(0, 0, 20, 0) };
        left.Children.Add(head); left.Children.Add(Text(desc, "Sub", new Thickness(0, 5, 0, 0))); grid.Children.Add(left);
        if (right != null) { Grid.SetColumn(right, 1); right.VerticalAlignment = VerticalAlignment.Center; grid.Children.Add(right); }
        var card = Card(grid);
        // Didascalia per le voci dall'effetto variabile
        if (tag == "test")
        {
            card.ToolTip = new ToolTip { Content = Testi.T("tip.test"), FlowDirection = Program.Flow }; AutomationProperties.SetHelpText(card, Testi.T("tip.test"));
            ToolTipService.SetInitialShowDelay(card, 250); ToolTipService.SetShowDuration(card, 30000);
        }
        return card;
    }

    public MainUi()
    {
        names = Window;
        Program.Fit(Window);
        Window.SourceInitialized += delegate { Native.DarkTitle(new WindowInteropHelper(Window).Handle); };
        Window.PreviewKeyDown += (s, e) => { if (answer != null && e.Key == Key.Escape) { e.Handled = true; Answer(false); } };
        Window.Closed += delegate { Answer(false); };
        Torch.Attach(Window); Build(); F<RadioButton>("NavHome").IsChecked = true;
        Window.ContentRendered += async delegate { await Busy(L("st.analyze"), async () => { pc = await Task.Run(() => PcInfo.Read()); ShowHome(); GpuTab(); await RefreshTweaks(); Status(L("st.ready")); await CheckUser(); }); };
    }
    // Ricrea il contenuto nella nuova lingua senza chiudere la finestra; le voci selezionate restano selezionate
    async void ChangeLanguage()
    {
        Testi.Save(); names = Program.Load("finestra.xaml");
        var content = names.Content; names.Content = null; Window.Content = content; Build(); F<RadioButton>("NavLang").IsChecked = true;
        await Busy(L("st.analyze"), async () => { ShowHome(); await RefreshTweaks(); Status(L("st.ready")); });
    }
    void Build()
    {
        Window.FlowDirection = Program.Flow;
        foreach (var p in Pages)
        {
            string name = p;
            F<RadioButton>("Nav" + p).Checked += delegate { Show(name); };
        }
        var sign = new NeonSign(true); F<Grid>("Header").Children.Add(new Viewbox { Child = sign, Height = 66, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); sign.Run(Window);
        AutomationProperties.SetName(F<Grid>("Header"), "frameOC");
        B("MYes").Click += delegate { Answer(true); }; B("MNo").Click += delegate { Answer(false); };
        Torch.Wall(F<Grid>("WallHost")); Program.LanguageCards(F<Panel>("LangGrid"), ChangeLanguage);
        BuildManual();
        BuildTools();
        B("BtnGraphics").Click += delegate { Open("ms-settings:display-advancedgraphics"); };
        B("BtnDisplay").Click += delegate { Open("ms-settings:display-advanced"); };
        B("BtnApply").Click += async delegate { if (page == "Apps") await RemoveApps(); else await ApplyAll(PageBoxes().Where(x => x.IsChecked == true).Select(x => (Tweak)x.Tag).ToList()); };
        B("BtnAllRec").Click += async delegate { await ApplyAll(boxes.Select(x => (Tweak)x.Tag).Where(Recommended).ToList()); };
        B("BtnRec").Click += delegate { foreach (var x in PageBoxes()) x.IsChecked = Recommended((Tweak)x.Tag); UpdateBar(); };
        B("BtnNone").Click += delegate { foreach (var x in PageBoxes()) x.IsChecked = false; UpdateBar(); };
        B("BtnPoint").Click += delegate { Open(Path.Combine(Environment.SystemDirectory, "SystemPropertiesProtection.exe")); };
        B("BtnReg").Click += async delegate { await ExportRegistry(); };
        B("BtnRestore").Click += async delegate
        {
            if (!await Confirm(L("dlg.restore"))) return;
            await Busy(L("st.restoring"), async () =>
            {
                try { await Task.Run(() => { Engine.UndoAll(); Preset.Restore(); }); Status(L("st.restored") + " " + L("st.reboot"), Good); }
                finally { await RefreshTweaks(); }
            });
        };
    }

    async void Show(string name)
    {
        page = name;
        foreach (var p in Pages) F<StackPanel>("Page" + p).Visibility = p == name ? Visibility.Visible : Visibility.Collapsed;
        F<ScrollViewer>("Scroll").ScrollToTop();
        UpdateBar();
        if (name == "Bench") await Busy(L("st.analyze"), async () => { await ShowBench(); Status(L("st.ready")); });
        if (name == "Net") await Busy(null, ShowNet);
        if (name == "Fort") await Busy(null, ShowPresets);
        if (name == "Apps") await Busy(L("st.apps"), async () => { await RefreshApps(); Status(L("st.ready")); });
    }

    // -------------------------------------------------------------- panoramica
    void ShowHome()
    {
        if (pc == null) return;
        string none = L("v.none"); var stats = new List<string[]>(); var tips = new List<string>();
        stats.Add(new[] { L("home.cpu"), pc.Cpu ?? none }); stats.Add(new[] { L("home.gpu"), pc.Gpu ?? none });
        stats.Add(new[] { L("home.ram"), pc.Ram <= 0 ? none : L("home.ramv", Testi.N(pc.Ram), Testi.N(pc.RamUsed)) });
        stats.Add(new[] { L("home.disk", Ltr(pc.Drive)), pc.Free < 0 ? none : L("home.diskv", Testi.N(pc.Free), Testi.N(pc.FreePercent)) });
        var m = pc.Monitor; stats.Add(new[] { L("home.mon"), m == null ? none : Ltr(m[0] + " x " + m[1] + (m[2] > 1 ? ", " + m[2] + " Hz" : "")) });
        stats.Add(new[] { L("home.hvci"), pc.Hvci == null ? none : L(pc.Hvci.Value ? "v.on" : "v.off") });
        if (m != null && m[2] > 1 && m[3] - m[2] > 2) tips.Add(L("adv.hz", m[2], m[3]));
        if (pc.Ram > 0 && pc.RamUsed >= 85) tips.Add(L("adv.ram"));
        if (pc.Days > 7) tips.Add(L("adv.uptime"));
        if (pc.Free >= 0 && pc.FreePercent < 15) tips.Add(L("adv.space"));
        if (pc.Hvci == true) tips.Add(L("adv.hvci"));
        if (pc.Startup > 8) tips.Add(L("adv.startup", pc.Startup));
        if (pc.Laptop) tips.Add(L("adv.laptop"));
        if (tips.Count == 0) tips.Add(L("adv.ok"));
        F<TextBlock>("OsText").Text = pc.Os; BuildHero();
        var grid = F<Panel>("Stats"); grid.Children.Clear();
        foreach (var s in stats)
        {
            var p = new StackPanel(); p.Children.Add(Text(s[0], "Sub")); p.Children.Add(Text(s[1], "H2", new Thickness(0, 4, 0, 0))); grid.Children.Add(Card(p));
        }
        var advice = List("Advice"); advice.Children.Clear();
        foreach (var t in tips) { var x = Text(t, "H2"); x.FontWeight = FontWeights.Normal; x.FontSize = 14; advice.Children.Add(Card(x)); }
    }
    // Con un altro account amministratore le modifiche utente finirebbero sul profilo sbagliato
    async Task CheckUser()
    {
        string owner = await Task.Run(() =>
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT * FROM Win32_Process WHERE Name='explorer.exe'")) foreach (ManagementObject p in s.Get())
                { var a = new object[2]; if (Convert.ToInt32(p.InvokeMethod("GetOwner", a)) == 0) return Convert.ToString(a[0]); }
            }
            catch { }
            return null;
        });
        if (!string.IsNullOrEmpty(owner) && !owner.Equals(Environment.UserName, StringComparison.OrdinalIgnoreCase))
            Status(L("st.user", Environment.UserName, owner), Amber);
    }

    // ------------------------------------------------------------ impostazioni
    bool Recommended(Tweak t) { return t.Recommended && !(t.Id == "power" && pc != null && pc.Laptop); }
    IEnumerable<CheckBox> PageBoxes() { return page == "Apps" ? apps : boxes.Where(x => ((Tweak)x.Tag).Page == page); }
    void UpdateBar()
    {
        int n = PageBoxes().Count(x => x.IsChecked == true);
        B("BtnApply").Content = Testi.Up(L(page == "Apps" ? "bar.remove" : "bar.apply", n)); B("BtnApply").IsEnabled = n > 0;
        B("BtnRec").Visibility = page == "Apps" ? Visibility.Collapsed : Visibility.Visible;
        F<Border>("Bar").Visibility = page == "Apps" || TweakPages.Contains(page) ? Visibility.Visible : Visibility.Collapsed;
    }
    async Task RefreshTweaks()
    {
        Backup b = null; var state = new Dictionary<string, int>();   // 0 non disponibile, 1 spenta, 2 attiva, 3 attiva e annullabile
        await Task.Run(() =>
        {
            b = Engine.ReadBackup();
            foreach (var t in Engine.Tweaks) state[t.Id] = !Engine.Available(t) ? 0 : !Engine.Active(t, b) ? 1 : Engine.Saved(t, b) ? 3 : 2;
        });
        Energize(state);
        var keep = boxes.ToDictionary(x => ((Tweak)x.Tag).Id, x => x.IsChecked == true);
        boxes.Clear(); foreach (var p in TweakPages) List("List" + p).Children.Clear();
        foreach (var t in Engine.Tweaks)
        {
            FrameworkElement right; Tweak tweak = t;
            if (state[t.Id] == 0) right = Text(L("st.na"), "Sub");
            else if (state[t.Id] == 2) right = Text(L("st.active"), "Sub");
            else if (state[t.Id] == 3)
            {
                var u = new Button { Content = Testi.Up(L("btn.undo")) }; AutomationProperties.SetName(u, L("btn.undo") + ": " + Title(t));
                u.Click += async delegate
                {
                    bool done = false;
                    await Busy(L("st.undoing", Title(tweak)), async () => { try { await Task.Run(() => Engine.Undo(tweak)); done = true; } finally { await RefreshTweaks(); } });
                    if (done) await Complete(new List<Tweak> { tweak }, L("st.undone", Title(tweak)));
                };
                right = u;
            }
            else
            {
                bool old; var c = new CheckBox { Tag = t, IsChecked = keep.TryGetValue(t.Id, out old) && old };
                AutomationProperties.SetName(c, Title(t)); c.Click += delegate { UpdateBar(); }; boxes.Add(c); right = c;
            }
            List("List" + t.Page).Children.Add(Row(Title(t), Testi.Part(t.Id, 1), right, t.Tag));
        }
        F<TextBlock>("BackText").Text = b.Count == 0 && !Preset.HasSaved ? L("back.none") : L("back.n", b.Count + (Preset.HasSaved ? 1 : 0));
        B("BtnRestore").IsEnabled = b.Count > 0 || Preset.HasSaved;
        UpdateBar();
    }
    async Task Complete(List<Tweak> list, string text)
    {
        if (list.Any(t => t.After == "pc")) { Status(text + " " + L("st.reboot"), Good); return; }
        Status(text, Good);
        if (list.Any(t => t.After == "explorer") && await Confirm(L("dlg.explorer")))
            foreach (var p in Process.GetProcessesByName("explorer")) try { p.Kill(); } catch { }
    }
    async Task ApplyAll(List<Tweak> sel)
    {
        if (sel.Count == 0) { Status(L("st.allon")); return; }
        // Due piani energetici insieme non hanno senso: vince Prestazioni eccellenti
        if (sel.Any(t => t.Id == "ultimate")) sel.RemoveAll(t => t.Id == "power");
        if (!await Confirm(L("dlg.apply", sel.Count, Bullets(sel.Select(Title))))) return;
        // Le voci che abbassano la sicurezza chiedono una conferma in piu'
        foreach (var kind in new[] { "hvci", "mitig" })
            if (sel.Any(t => t.Kind == kind) && !await Confirm(L("dlg." + kind)))
            {
                sel.RemoveAll(t => t.Kind == kind);
                if (sel.Count == 0) { Status(L("st.nochange")); return; }
            }
        var done = new List<Tweak>(); var errors = new List<string>();
        await Busy(L("st.applying"), async () =>
        {
            await Task.Run(() => { foreach (var t in sel) try { Engine.Apply(t); done.Add(t); } catch (Exception e) { errors.Add(Title(t) + ": " + e.Message); } });
            await RefreshTweaks();
        });
        if (done.Count > 0) await Complete(done, L("st.applied", done.Count));
        if (errors.Count > 0) Status(L("st.applied", done.Count) + " " + L("st.failed", string.Join(" | ", errors)), Red);
    }

    // ------------------------------------------------------- app preinstallate
    async Task RefreshApps()
    {
        apps.Clear(); List("ListApps").Children.Clear(); UpdateBar();
        var found = await Task.Run(() => Sys.Packages());
        foreach (var e in Engine.Data.Elements("app"))
        {
            string label = (string)e.Attribute("testo"); var a = new KeyValuePair<string, string>((string)e.Attribute("nome"), label.StartsWith("=", StringComparison.Ordinal) ? label.Substring(1) : L("app." + label));
            string full; if (!found.TryGetValue(a.Key, out full) || !Regex.IsMatch(full, @"^[\w.\-~]+$")) continue;
            var c = new CheckBox { Tag = new[] { a.Value, full } };
            AutomationProperties.SetName(c, a.Value); c.Click += delegate { UpdateBar(); }; apps.Add(c);
            List("ListApps").Children.Add(Row(a.Value, a.Key, c, null));
        }
        if (apps.Count == 0) List("ListApps").Children.Add(Text(L("apps.none"), "Sub"));
        UpdateBar();
    }
    async Task RemoveApps()
    {
        var sel = apps.Where(x => x.IsChecked == true).Select(x => (string[])x.Tag).ToList();
        if (!await Confirm(L("dlg.apps", Bullets(sel.Select(a => a[0]))))) return;
        var errors = new List<string>();
        await Busy(null, async () =>
        {
            foreach (var a in sel)
            {
                Status(L("st.removing", a[0]));
                try { if (!await Task.Run(() => Sys.RemovePackage(a[1]))) errors.Add(a[0]); } catch { errors.Add(a[0]); }
            }
            await RefreshApps();
            if (errors.Count > 0) Status(L("st.notremoved", string.Join(", ", errors)), Red); else Status(L("st.removed", sel.Count), Good);
        });
    }

    // ------------------------------------------------------------ manutenzione
    void Tool(string key, Func<Task> action, string list = "ListTools")
    {
        string title = Testi.Part(key, 0), button = Testi.Part(key, 2);
        var b = new Button { Content = Testi.Up(button), MinWidth = 100 }; AutomationProperties.SetName(b, button + ": " + title);
        b.Click += async delegate { try { await action(); } catch (Exception e) { Status(L("st.error", e.Message), Red); } };
        List(list).Children.Add(Row(title, Testi.Part(key, 1), b, null));
    }
    void BuildTools()
    {
        Tool("tool.temp", ClearTemp);
        Tool("tool.start", () => { Open("taskmgr.exe", "/0 /startup"); return Task.FromResult(0); });
        Tool("tool.disk", () => Long("defrag.exe", Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\') + " /O", L("dlg.disk"), L("st.disk"), L("st.diskok")));
        Tool("tool.repair", Repair);
        Tool("tool.net", RepairNet, "NetTools");
    }
    async Task Long(string exe, string args, string question, string text, string ok)
    {
        if (!await Confirm(question)) return;
        await Busy(text, async () =>
        {
            int code = 0; await Task.Run(() => Engine.Run(exe, args, out code));
            if (code == 0) Status(ok, Good); else Status(L("st.opfail", code), Red);
        });
    }
    async Task Repair()
    {
        if (!await Confirm(L("dlg.repair"))) return;
        await Busy(L("st.rep1"), async () =>
        {
            int dism = 0, sfc = 0;
            await Task.Run(() => Engine.Run("dism.exe", "/Online /Cleanup-Image /RestoreHealth", out dism));
            Status(L("st.rep2"));
            await Task.Run(() => Engine.Run("sfc.exe", "/scannow", out sfc));
            if ((dism == 0 || dism == 3010) && sfc == 0) Status(L("st.repok") + " " + L("st.reboot"), Good);
            else Status(L("st.reperr", dism, sfc), Amber);
        });
    }
    static void Scan(string dir, DateTime limit, List<FileInfo> files)
    {
        try
        {
            var d = new DirectoryInfo(dir);
            foreach (var f in d.GetFiles()) try { if (f.LastWriteTime < limit && f.CreationTime < limit) files.Add(f); } catch { }
            foreach (var s in d.GetDirectories()) if ((s.Attributes & FileAttributes.ReparsePoint) == 0) Scan(s.FullName, limit, files);
        }
        catch { }
    }
    async Task ClearTemp()
    {
        var dirs = new[] { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") };
        var files = new List<FileInfo>();
        await Busy(L("st.temp"), () => Task.Run(() => { foreach (var d in dirs) Scan(d, DateTime.Now.AddDays(-2), files); }));
        if (files.Count == 0) { Status(L("st.tempnone")); return; }
        if (!await Confirm(L("dlg.temp", Testi.N(files.Count), Testi.N(files.Sum(f => f.Length) / 1048576.0), string.Join("\n", dirs.Select(Ltr))))) { Status(L("st.cancel")); return; }
        long freed = 0;
        await Busy(L("st.tempdel"), () => Task.Run(() => { foreach (var f in files) try { long n = f.Length; f.Delete(); freed += n; } catch { } }));
        Status(L("st.tempok", Testi.N(freed / 1048576.0)), Good);
    }
    async Task ExportRegistry()
    {
        string dir = Path.Combine(Engine.Dir, "Registry " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture));
        await Busy(L("st.reg"), async () =>
        {
            await Task.Run(() =>
            {
                Directory.CreateDirectory(dir);
                foreach (var k in new[] { "HKCU", @"HKLM\SOFTWARE", @"HKLM\SYSTEM" })
                { int code; Engine.Run("reg.exe", "export " + k + " \"" + Path.Combine(dir, k.Replace('\\', '-') + ".reg") + "\" /y", out code); if (code != 0) throw new InvalidOperationException(L("err.regexp", k)); }
            });
            Status(L("st.regok", Ltr(dir)), Good); Open("explorer.exe", "\"" + dir + "\"");
        });
    }
}
}
