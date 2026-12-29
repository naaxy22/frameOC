// frameOC - misure prima e dopo, stima dell'incremento
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Xml.Linq;

namespace FrameOC {
sealed class Run { public string Phase, Kind, Game; public double[] V; }
sealed class Gain { public string Title, Text, Note; public double AvgHigh, LowHigh; public bool Auto, Extra, NoRange; }

static class Bench
{
    // Gioco: FPS medi, 1% piu' basso, scatti al minuto. Rapido: timer, pausa CPU, calcolo, processi, memoria
    public static readonly string[] GameKeys = { "m.avg", "m.low", "m.stut" }, QuickKeys = { "m.timer", "m.gap", "m.cpu", "m.proc", "m.mem" };
    static readonly double[] GameNoise = { .03, .05, .25 }, QuickNoise = { .25, .40, .04, .03, .08 };
    // Differenze assolute sotto cui il cambiamento non conta comunque
    static readonly double[] GameFloor = { 0, 0, 2 }, QuickFloor = { .15, .15, 0, 3, .3 };
    static readonly string FilePath = Path.Combine(Engine.Dir, "benchmark.xml");
    const string Tool = "PresentMon-2.3.1-x64.exe", ToolHash = "364E5D98D4D134BD54DD25C22ED2CA2F4883F8BC3ED6502BEE0C151E3436D30C", Session = "frameOC";

    // ---------------------------------------------------------------- archivio
    public static List<Run> Load()
    {
        var list = new List<Run>(); if (!File.Exists(FilePath)) return list;
        try
        {
            foreach (var e in XDocument.Load(FilePath).Root.Elements("misura"))
            {
                var r = new Run { Phase = (string)e.Attribute("fase"), Kind = (string)e.Attribute("tipo"), Game = (string)e.Attribute("gioco") ?? "" };
                r.V = ((string)e.Attribute("valori") ?? "").Split(';').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                if ((r.Phase == "prima" || r.Phase == "dopo") && r.V.Length == (r.Kind == "gioco" ? GameKeys : QuickKeys).Length && r.V.All(x => !double.IsNaN(x) && !double.IsInfinity(x))) list.Add(r);
            }
        }
        catch (System.Xml.XmlException) { } catch (FormatException) { }
        return list;
    }
    public static void Add(Run r)
    {
        var list = Load(); list.Add(r); Directory.CreateDirectory(Engine.Dir);
        new XDocument(new XElement("benchmark", list.Select(x => new XElement("misura", new XAttribute("fase", x.Phase), new XAttribute("tipo", x.Kind), new XAttribute("gioco", x.Game ?? ""),
            new XAttribute("valori", string.Join(";", x.V.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))))))).Save(FilePath);
    }
    public static void Clear() { if (File.Exists(FilePath)) File.Delete(FilePath); }

    // --------------------------------------------------------------- confronto
    // Differenza percentuale e giudizio: 0 non misurabile, 1 meglio, -1 peggio
    public static double Compare(string kind, int i, List<Run> before, List<Run> after, out double a, out double b, out int verdict)
    {
        var x = before.Select(r => r.V[i]).ToList(); var y = after.Select(r => r.V[i]).ToList(); a = x.Average(); b = y.Average();
        double noise = (kind == "gioco" ? GameNoise : QuickNoise)[i], m = Math.Max(Math.Abs(a), 1e-9);
        // Se le misure della stessa fase ballano molto, serve una differenza piu' grande per crederci
        noise = Math.Max(noise, Math.Max(x.Max() - x.Min(), y.Max() - y.Min()) / 2 / m);
        if (Math.Min(x.Count, y.Count) < 3) noise *= 2;   // poche misure: servono differenze piu' nette
        double diff = (b - a) / m; bool higher = kind == "gioco" && i < 2;
        bool small = Math.Abs(b - a) < (kind == "gioco" ? GameFloor : QuickFloor)[i];
        verdict = small || Math.Abs(diff) <= noise ? 0 : diff > 0 == higher ? 1 : -1;
        return diff * 100;
    }

    // --------------------------------------------------------- misura nel gioco
    public static double[] Analyze(IEnumerable<string> lines)
    {
        int ms = -1, chain = -1; var all = new Dictionary<string, List<double>>();
        foreach (var line in lines)
        {
            var p = line.Split(',');
            if (ms < 0)
            {
                ms = Array.FindIndex(p, c => c.Trim().Equals("msBetweenPresents", StringComparison.OrdinalIgnoreCase)); chain = Array.FindIndex(p, c => c.Trim().Equals("SwapChainAddress", StringComparison.OrdinalIgnoreCase));
                if (ms < 0 || chain < 0) { ms = -1; } continue;
            }
            double v; if (p.Length <= Math.Max(ms, chain) || !double.TryParse(p[ms], NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v <= 0 || double.IsInfinity(v)) continue;
            List<double> l; if (!all.TryGetValue(p[chain], out l)) all[p[chain]] = l = new List<double>(); l.Add(v);
        }
        var f = all.Values.OrderByDescending(l => l.Count).FirstOrDefault(); if (f == null || f.Count < 100) return null;
        var s = f.OrderByDescending(v => v).ToList(); double sum = s.Sum(), median = s[s.Count / 2]; int worst = Math.Max(1, s.Count / 100);
        return new[] { 1000 * s.Count / sum, 1000 / s.Take(worst).Average(), s.Count(v => v > 2 * median && v > median + 4) / (sum / 60000) };
    }
    static Process StartTool(string exe, string args) { return Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }); }
    public static double[] Capture(int pid, int seconds, CancellationToken stop)
    {
#if TEST
        return Analyze(Fake.Frames());
#else
        if (!Environment.Is64BitOperatingSystem) throw new InvalidOperationException(Testi.T("err.bench"));
        Directory.CreateDirectory(Engine.Dir); string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Tool), csv = Path.Combine(Engine.Dir, "misura.csv");
        if (File.Exists(csv)) File.Delete(csv);
        if (!File.Exists(exe)) throw new InvalidOperationException(Testi.T("err.tool", Tool));   // strumento Intel, consegnato accanto al programma
        try
        {
            // Il file resta bloccato in scrittura mentre gira, cosi' nessuno puo' sostituirlo dopo il controllo
            using (var hold = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                using (var h = SHA256.Create()) if (BitConverter.ToString(h.ComputeHash(hold)).Replace("-", "") != ToolHash) throw new InvalidOperationException(Testi.T("err.bench"));
                try
                {
                    using (var p = StartTool(exe, "--process_id " + pid + " --timed " + seconds + " --terminate_after_timed --terminate_on_proc_exit --stop_existing_session --session_name " + Session + " --no_console_stats --no_track_input --no_track_gpu --no_track_display --v1_metrics --output_file \"" + csv + "\""))
                    {
                        var limit = Stopwatch.StartNew();
                        while (!p.WaitForExit(200)) if (stop.IsCancellationRequested || limit.Elapsed.TotalSeconds > seconds + 20)
                        {
                            p.Kill(); p.WaitForExit(); using (var q = StartTool(exe, "--terminate_existing_session --session_name " + Session)) q.WaitForExit(5000);
                            if (stop.IsCancellationRequested) return null; break;
                        }
                    }
                }
                catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException(Testi.T("err.bench")); }
            }
            return File.Exists(csv) ? Analyze(File.ReadAllLines(csv)) : null;
        }
        finally { try { File.Delete(csv); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
#endif
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    // Programma in primo piano, escluso Windows e frameOC
    public static string Foreground(out int pid)
    {
#if TEST
        pid = 1; return "FortniteClient-Win64-Shipping";
#else
        GetWindowThreadProcessId(GetForegroundWindow(), out pid); if (pid == 0) return null;
        try
        {
            using (var p = Process.GetProcessById(pid)) using (var me = Process.GetCurrentProcess())
                return pid == me.Id || new[] { "explorer", "dwm", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "LockApp", "Taskmgr" }.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase) ? null : p.ProcessName;
        }
        catch (ArgumentException) { return null; }
#endif
    }

    // ------------------------------------------------------------- test rapido
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    static double Median(List<double> l) { l.Sort(); return l[l.Count / 2]; }
    static double sink;
    public static double[] Quick(Action<int> progress, CancellationToken stop)
    {
#if TEST
        const int part = 1;
#else
        const int part = 10;
#endif
        double tick = 1000.0 / Stopwatch.Frequency; var late = new List<double>(); var pauses = new List<double>(); var calc = new List<double>();
        timeBeginPeriod(1);
        try
        {
            // 1. Quanto tardi si sveglia un programma che chiede 1 ms di attesa
            var w = Stopwatch.StartNew(); int shown = -1;
            Action<int> report = done => { int v = (int)((done + Math.Min(1, w.Elapsed.TotalSeconds / part)) * 100 / 3); if (v != shown) { shown = v; progress(v); } };
            while (w.Elapsed.TotalSeconds < part) { long t = Stopwatch.GetTimestamp(); Thread.Sleep(1); late.Add(Math.Max(0, (Stopwatch.GetTimestamp() - t) * tick - 1)); report(0); if (stop.IsCancellationRequested) return null; }
            // 2. Per quanto tempo Windows toglie la CPU a un programma che lavora senza sosta
            for (int s = 0; s < part * 2; s++)
            {
                w.Restart(); long last = Stopwatch.GetTimestamp(), max = 0; double end = .5;
                while (w.Elapsed.TotalSeconds < end) { long now = Stopwatch.GetTimestamp(); if (now - last > max) max = now - last; last = now; }
                pauses.Add(max * tick); progress((int)((1 + (s + 1.0) / (part * 2)) * 100 / 3)); if (stop.IsCancellationRequested) return null;
            }
            // 3. Tempo per un calcolo sempre uguale
            w.Restart();
            do
            {
                long t = Stopwatch.GetTimestamp(); double x = 1; for (int i = 1; i < 12000000; i++) x = x * 1.0000001 + 1.0 / i; sink = x;
                calc.Add((Stopwatch.GetTimestamp() - t) * tick); report(2); if (stop.IsCancellationRequested) return null;
            } while (w.Elapsed.TotalSeconds < part);
        }
        finally { timeEndPeriod(1); }
        late.Sort(); int count = 0; foreach (var p in Process.GetProcesses()) { count++; p.Dispose(); }
        return new[] { late[(int)((late.Count - 1) * .99)], Median(pauses), Median(calc), count, PcInfo.MemoryInUse() };
    }

    // ------------------------------------------------------------------- stima
    // Intervalli prudenti: partono sempre da zero, perche' nessuna voce garantisce un guadagno
    static Gain G(string id, string text, double avg, double low, bool auto) { return new Gain { Title = Testi.T("h." + id), Text = text, AvgHigh = avg, LowHigh = low, Auto = auto }; }
    static string T(string key, params object[] a) { return a.Length == 0 ? Testi.T(key) : Testi.T(key, a); }
    static int? Dword(string path, string name) { return Engine.Get(path, name) as int?; }
    public static List<Gain> Estimate(PcInfo pc)
    {
        var list = new List<Gain>(); var b = Engine.ReadBackup();
        Func<string, bool> off = id => { var t = Engine.Tweaks.First(x => x.Id == id); return Engine.Available(t) && !Engine.Active(t, b); };
        // Programmi in background: contano solo se ce ne sono ancora da spegnere
        double left = new[] { "services", "consumer", "bgapps", "edgebg", "widgets", "share" }.Count(off) / 6.0; double ram = Math.Round(pc.Ram); bool few = pc.Cores > 0 && pc.Cores <= 6;
        if (pc.Cores > 0) list.Add(G("cpu", T(few ? "c.cpu.few" : "c.cpu.many", pc.Cores), left * (pc.Cores <= 4 ? 1 : few ? .5 : 0), left * (pc.Cores <= 4 ? 3 : few ? 1.5 : .5), true));
        if (ram > 0) list.Add(G("ram", T(ram <= 9 ? "c.ram.low" : ram <= 17 ? "c.ram.mid" : "c.ram.high", Testi.N(ram)), left * (ram <= 9 ? 1.5 : ram <= 17 ? .5 : 0), left * (ram <= 9 ? 5 : ram <= 17 ? 2 : .5), true));
        if (pc.Gpu != null) { var g = G("gpu", T(pc.Integrated ? "c.gpu.int" : "c.gpu.ded"), 0, 0, true); g.NoRange = true; list.Add(g); }
        if (Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled") == 1) list.Add(G("rec", T("c.rec"), 4, 6, true));
        if (Dword(@"HKCU:\Software\Microsoft\GameBar", "AutoGameModeEnabled") == 0) list.Add(G("mode", T("c.mode"), 1, 4, true));
        if (!pc.Laptop && off("power") && off("ultimate")) list.Add(G("power", T("c.power"), 2, 3, true));
        if (off("tasks") || off("maint")) list.Add(G("sched", T("c.sched"), .5, 2, true));
        // Se il limite e' la grafica integrata, Windows incide ancora meno
        if (pc.Integrated) foreach (var g in list) g.AvgHigh /= 2;
        // Il guadagno piu' grande non viene da Windows: vale solo se la scheda video e' il limite e l'utente abbassa la grafica
        if (pc.Gpu != null) { var g = G("gfx", T("c.gfx"), 35, 35, false); g.Note = "est.manual"; g.Extra = true; list.Add(g); }
        var m = pc.Monitor;
        if (m != null && m[2] > 1 && m[3] - m[2] > 2) { var g = G("hz", T("c.hz", m[2], m[3], (1000.0 / m[2]).ToString("0.0", Testi.Culture), (1000.0 / m[3]).ToString("0.0", Testi.Culture)), 0, 0, false); g.Note = "est.calc"; g.NoRange = true; list.Add(g); }
        if (pc.RamType == 26 && pc.RamSpeed > 0 && pc.RamSpeed <= 2666 || pc.RamType == 34 && pc.RamSpeed > 0 && pc.RamSpeed <= 4800) { var g = G("xmp", T("c.xmp", pc.RamSpeed), 8, 10, false); g.Note = "est.manual"; g.Extra = true; list.Add(g); }
        if (pc.Hvci == true) { var g = G("hvci", T("c.hvci"), 10, 10, false); g.Note = "est.optional"; g.Extra = true; list.Add(g); }
        if (off("mitig")) { var g = G("mitig", T("c.mitig"), 5, 5, false); g.Note = "est.optional"; g.Extra = true; list.Add(g); }
        return list;
    }
    // Tetto prudente: i singoli guadagni non si sommano mai per intero
    public static int Total(List<Gain> list) { return (int)Math.Min(40, Math.Ceiling(list.Sum(g => g.Auto || g.Extra ? g.AvgHigh : 0) - .05)); }
    public static string Range(double high) { int h = (int)Math.Ceiling(high - .05); return h <= 0 ? Testi.T("est.zero") : (Testi.RightToLeft ? "\u202A" : "") + "+0\u2013" + h + "%" + (Testi.RightToLeft ? "\u202C" : ""); }
}
}
