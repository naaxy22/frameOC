// frameOC 10 - lettura, applicazione e ripristino delle impostazioni.
// Alcune impostazioni sono riprese da WinUtil (github.com/ChrisTitusTech/winutil),
// licenza MIT, Copyright (c) 2022 CT Tech Group LLC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace FrameOC {
public sealed class RegEntry { public string Path, Name, Type, Value; public bool Service; }
public sealed class Tweak
{
    public string Page, Id, Tag, After, Kind;
    public bool Recommended; public int MinBuild;
    public List<RegEntry> Reg = new List<RegEntry>();
}
public sealed class SavedItem { public string Path, Name, Type; public object Old; }
public sealed class SavedDns { public string Guid; public List<string> Old = new List<string>(); }
public sealed class Backup
{
    public string PowerPlan;
    public List<SavedItem> Items = new List<SavedItem>();
    public List<SavedDns> Dns = new List<SavedDns>();
    public List<string> Tasks = new List<string>();
    public int Count { get { return Items.Count + Dns.Count + Tasks.Count + (PowerPlan == null ? 0 : 1); } }
}

static class Native
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettingsW(string device, int mode, byte[] devMode);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SystemParametersInfoW(uint action, uint param, int[] values, uint flags);
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    // Larghezza, altezza, Hz attuali, Hz massimi alla stessa risoluzione
    public static int[] Display()
    {
        var m = new byte[220]; m[68] = 220;
        if (!EnumDisplaySettingsW(null, -1, m)) return null;
        int w = BitConverter.ToInt32(m, 172), h = BitConverter.ToInt32(m, 176), hz = BitConverter.ToInt32(m, 184), max = hz;
        for (int i = 0; EnumDisplaySettingsW(null, i, m); i++)
            if (BitConverter.ToInt32(m, 172) == w && BitConverter.ToInt32(m, 176) == h) max = Math.Max(max, BitConverter.ToInt32(m, 184));
        return new[] { w, h, hz, max };
    }
    public static void SetMouse(int t1, int t2, int speed) { SystemParametersInfoW(4, 0, new[] { t1, t2, speed }, 3); }
    public static void DarkTitle(IntPtr hwnd) { try { int on = 1; DwmSetWindowAttribute(hwnd, 20, ref on, 4); } catch { } }
}

static class Engine
{
    const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    const string Ultimate = "0f71c5a0-5d1e-4b7a-9c36-0c7a11e5e001";    // copia creata dal programma
    const string UltimateId = "e9a42b02-d5df-448d-aa00-03f14749eb61";  // modello di Windows
    const string MouseKey = @"HKCU:\Control Panel\Mouse";
    const string MenuKey = @"HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
    const string Games = @"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";

    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "frameOC");
    static readonly string BackupFile = Path.Combine(Dir, "backup.json");
    // Valori salvati dalle versioni precedenti, quando il programma si chiamava OttimizzaPC
    static readonly string[] OldBackups = { Path.Combine(Path.GetDirectoryName(Dir), "OttimizzaPC", "backup2.json"), Path.Combine(Path.GetDirectoryName(Dir), "OttimizzaPC", "backup.json") };
    public static readonly int Build = Environment.OSVersion.Version.Build;
    public static readonly List<Tweak> Tweaks = new List<Tweak>();
    public static readonly XElement Data;

    static Engine()
    {
        using (var s = Resource("dati.xml")) Data = XDocument.Load(s).Root;
        foreach (var e in Data.Elements("voce"))
        {
            var t = new Tweak
            {
                Page = (string)e.Attribute("pagina"), Id = (string)e.Attribute("id"), Tag = (string)e.Attribute("etichetta"),
                After = (string)e.Attribute("dopo"),
                Kind = (string)e.Attribute("tipo"), Recommended = (string)e.Attribute("consigliata") == "1", MinBuild = (int)e.Attribute("build")
            };
            foreach (var r in e.Elements("reg"))
                t.Reg.Add(new RegEntry
                {
                    Path = (string)r.Attribute("chiave"), Name = (string)r.Attribute("nome"), Type = (string)r.Attribute("tipo"),
                    Value = (string)r.Attribute("valore") ?? "", Service = r.Attribute("servizio") != null
                });
            try { FindDevices(t); } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { }
            Tweaks.Add(t);
        }
    }
    static void Each(string path, Action<string, RegistryKey> work)
    {
        string sub; using (var h = Hive(path, out sub)) using (var k = h.OpenSubKey(sub))
            if (k != null) foreach (var n in k.GetSubKeyNames()) try { using (var c = k.OpenSubKey(n)) if (c != null) work(path + "\\" + n, c); } catch (System.Security.SecurityException) { }
    }
    // Cartella di Valorant (quella che contiene VALORANT.exe), scritta da Riot nei propri dati di installazione
    static string Valorant()
    {
        var dirs = new List<string>(); string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata\valorant.live\valorant.live.product_settings.yaml");
        try { if (File.Exists(data)) foreach (var line in File.ReadAllLines(data)) { var m = Regex.Match(line, @"^\s*product_install_full_path:\s*[""']?(.+?)[""']?\s*$"); if (m.Success) dirs.Add(m.Groups[1].Value); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
        dirs.Add(Path.GetPathRoot(Environment.SystemDirectory) + @"Riot Games\VALORANT\live");
        foreach (var d in dirs) try { string full = Path.GetFullPath(d.Replace('/', '\\')).TrimEnd('\\'); if (File.Exists(full + @"\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe")) return full; } catch (ArgumentException) { } catch (NotSupportedException) { } catch (PathTooLongException) { }
        return null;
    }
    // Alcune voci riguardano schede video e di rete: i percorsi dipendono dal PC. Si tocca solo cio' che il driver prevede gia'
    static void FindDevices(Tweak t)
    {
        Action<string, string, string> add = (path, name, type) => t.Reg.Add(new RegEntry { Path = path, Name = name, Type = type, Value = t.Kind == "msi" || t.Kind == "nagle" ? "1" : "0" });
        Func<RegistryKey, bool> card = k => { string id = Convert.ToString(k.GetValue("ComponentId")); return id.StartsWith("pci\\", StringComparison.OrdinalIgnoreCase) || id.StartsWith("usb\\", StringComparison.OrdinalIgnoreCase); };
        const string cards = @"HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
        if (t.Kind == "msi") Each(@"HKLM:\SYSTEM\CurrentControlSet\Enum\PCI", (a, x) => Each(a, (b, k) =>
        {
            if (!Convert.ToString(k.GetValue("ClassGUID")).Equals("{4d36e968-e325-11ce-bfc1-08002be10318}", StringComparison.OrdinalIgnoreCase)) return;
            string p = b + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties"; if (Get(p, "MSISupported") is int) add(p, "MSISupported", "DWord");
        }));
        else if (t.Kind == "nagle") Each(@"HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces", (p, k) => { add(p, "TcpAckFrequency", "DWord"); add(p, "TCPNoDelay", "DWord"); });
        else if (t.Kind != null && t.Kind.StartsWith("nic:", StringComparison.Ordinal)) Each(cards, (p, k) =>
        {
            if (!card(k)) return;
            foreach (var n in t.Kind.Substring(4).Split(',')) if (k.GetValue(n) is string) add(p, n, "String");
        });
        // 24 = Windows non puo' spegnere la scheda (la casella in Gestione dispositivi); il resto solo se il driver lo prevede
        else if (t.Kind == "sleep") Each(cards, (p, k) =>
        {
            if (!card(k)) return; t.Reg.Add(new RegEntry { Path = p, Name = "PnPCapabilities", Type = "DWord", Value = "24" });
            foreach (var n in new[] { "*SelectiveSuspend", "PowerSavingMode", "AdvancedEEE", "GigaLite", "ULPMode", "ReduceSpeedOnPowerDown" }) if (k.GetValue(n) is string) add(p, n, "String");
        });
        else if (t.Kind == "valgpu" || t.Kind == "valfso")
        {
            string dir = Valorant(); if (dir == null) return; string game = dir + @"\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe";
            // Si aggiunge solo la parte che serve: le altre scelte dell'utente per lo stesso programma restano
            if (t.Kind == "valgpu")
            {
                const string p = @"HKCU:\Software\Microsoft\DirectX\UserGpuPreferences"; string now = Convert.ToString(Get(p, game)), rest = Regex.Replace(now, @"GpuPreference=\d+;?", "");
                t.Reg.Add(new RegEntry { Path = p, Name = game, Type = "String", Value = now.Contains("GpuPreference=2;") ? now : "GpuPreference=2;" + rest });
            }
            else foreach (var exe in new[] { dir + @"\VALORANT.exe", game })
            {
                const string p = @"HKCU:\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", flag = "DISABLEDXMAXIMIZEDWINDOWEDMODE"; string now = Convert.ToString(Get(p, exe)).Trim();
                if (File.Exists(exe)) t.Reg.Add(new RegEntry { Path = p, Name = exe, Type = "String", Value = now.Contains(flag) ? now : (now == "" ? "~" : now) + " " + flag });
            }
        }
        // Il numero che indica i 5 GHz cambia da driver a driver: si legge dall'elenco del driver stesso
        else if (t.Kind == "wifi5") Each(cards, (p, k) =>
        {
            if (!card(k)) return;
            foreach (var n in new[] { "RoamingPreferredBandType", "PreferredBand", "PreferBand", "BandPreference" }) if (k.GetValue(n) is string) using (var list = k.OpenSubKey(@"Ndi\params\" + n + @"\enum"))
            {
                string v = list == null ? null : list.GetValueNames().FirstOrDefault(x => Regex.IsMatch(Convert.ToString(list.GetValue(x)), @"(?<![\d.])5(\.\d)?\s*G", RegexOptions.IgnoreCase) && !Regex.IsMatch(Convert.ToString(list.GetValue(x)), @"2[.,]4|6\s*G|only", RegexOptions.IgnoreCase));
                if (v != null) t.Reg.Add(new RegEntry { Path = p, Name = n, Type = "String", Value = v });
            }
        });
    }
    static bool Device(Tweak t) { return t.Kind == "valgpu" || t.Kind == "valfso" || t.Kind == "sleep" || t.Kind == "wifi5" || t.Kind == "msi" || t.Kind == "nagle" || t.Kind != null && t.Kind.StartsWith("nic:", StringComparison.Ordinal); }

    // Attivita' pianificate che raccolgono dati
    static readonly string[] DataTasks =
    {
        @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser", @"\Microsoft\Windows\Application Experience\ProgramDataUpdater", @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
        @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip", @"\Microsoft\Windows\Autochk\Proxy", @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector", @"\Microsoft\Windows\Feedback\Siuf\DmClient"
    };
    static void ApplyTasks(Backup b)
    {
        var on = DataTasks.Where(x => Sys.TaskOn(x) == true).ToList();
        if (on.Count == 0) throw new InvalidOperationException(Testi.T("err.tasks"));
        foreach (var x in on)
        {
            if (!b.Tasks.Contains(x)) b.Tasks.Add(x); WriteBackup(b);
            if (!Sys.SetTask(x, false)) { b.Tasks.Remove(x); WriteBackup(b); }   // attivita' protetta: resta com'era
        }
        if (b.Tasks.Count == 0) throw new InvalidOperationException(Testi.T("err.tasks"));
    }
    static void RestoreTasks(Backup b)
    {
        foreach (var x in b.Tasks.ToList()) { Sys.SetTask(x, true); b.Tasks.Remove(x); WriteBackup(b); }
    }
    public static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

    // ------------------------------------------------------------------ processi
    static string System32(string exe)
    {
        return Path.Combine(Environment.SystemDirectory, exe);
    }
    // Esegue un comando di Windows senza mostrare finestre
    public static string Run(string exe, string args, out int code)
    {
#if TEST
        if (exe == "powercfg.exe" || exe == "netsh.exe") return Fake.Run(exe, args, out code);
#endif
        var info = new ProcessStartInfo(System32(exe), args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var p = Process.Start(info))
        {
            var err = p.StandardError.ReadToEndAsync();
            string text = p.StandardOutput.ReadToEnd();
            p.WaitForExit(); code = p.ExitCode;
            return code == 0 ? text : text + err.Result;
        }
    }
    static string Check(string exe, string args, string error)
    {
        int code; string text = Run(exe, args, out code);
        if (code != 0) throw new InvalidOperationException(error);
        return text;
    }

    // ------------------------------------------------------------------ registro
    static RegistryKey Hive(string path, out string sub)
    {
        int i = path.IndexOf(@":\", StringComparison.Ordinal);
        sub = path.Substring(i + 2);
        return RegistryKey.OpenBaseKey(path.StartsWith("HKLM", StringComparison.Ordinal) ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
            Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default);
    }
    public static bool KeyExists(string path)
    {
        string sub; using (var h = Hive(path, out sub)) using (var k = h.OpenSubKey(sub)) return k != null;
    }
    public static object Get(string path, string name)
    {
        string sub; using (var h = Hive(path, out sub)) using (var k = h.OpenSubKey(sub))
            return k == null ? null : k.GetValue(name == "(default)" ? "" : name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
    }
    static void Set(string path, string name, string type, object value)
    {
        string sub; using (var h = Hive(path, out sub)) using (var k = h.CreateSubKey(sub))
        {
            if (k == null) throw new InvalidOperationException(Testi.T("err.regkey"));
            name = name == "(default)" ? "" : name;
            if (type == "DWord") k.SetValue(name, ToInt(value), RegistryValueKind.DWord);
            else if (type == "Binary") k.SetValue(name, ToBytes(value), RegistryValueKind.Binary);
            else k.SetValue(name, Convert.ToString(value), RegistryValueKind.String);
        }
    }
    static void DeleteValue(string path, string name)
    {
        string sub; using (var h = Hive(path, out sub)) using (var k = h.OpenSubKey(sub, true)) if (k != null) k.DeleteValue(name, false);
    }
    // Una regola di rete vuota non deve restare nel registro
    static void DeleteEmpty(string path)
    {
        string sub; using (var h = Hive(path, out sub)) { bool empty; using (var k = h.OpenSubKey(sub)) empty = k != null && k.ValueCount == 0 && k.SubKeyCount == 0; if (empty) h.DeleteSubKey(sub, false); }
    }
    static int ToInt(object v) { return v is int ? (int)v : unchecked((int)long.Parse(Convert.ToString(v))); }
    static byte[] ToBytes(object v)
    {
        return v as byte[] ?? Convert.ToString(v).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(byte.Parse).ToArray();
    }
    static bool Same(RegEntry r, object v)
    {
        if (v == null) return false;
        try
        {
            if (r.Type == "DWord") return v is int && (int)v == ToInt(r.Value);
            if (r.Type == "Binary") return v is byte[] && ((byte[])v).SequenceEqual(ToBytes(r.Value));
        }
        catch (FormatException) { return false; }
        return Convert.ToString(v) == r.Value;
    }

    // ------------------------------------------------------------------- backup
    // Accetta solo valori che il programma sa modificare: il file di backup e' scrivibile dall'utente
    static bool Known(string path, string name)
    {
        if (string.Equals(path, Games, StringComparison.OrdinalIgnoreCase) && (name == "GPU Priority" || name == "Priority" || name == "SFIO Priority")) return true;
        return Tweaks.Any(t => t.Reg.Any(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase) && string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)));
    }
    static string KnownType(SavedItem i)
    {
        var r = Tweaks.SelectMany(t => t.Reg).FirstOrDefault(x => string.Equals(x.Path, i.Path, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Name, i.Name, StringComparison.OrdinalIgnoreCase));
        return r != null ? r.Type : i.Name == "SFIO Priority" ? "String" : "DWord";
    }
    static object JsonValue(XElement e)
    {
        string type = e == null ? "null" : (string)e.Attribute("type") ?? "string";
        if (type == "null") return null;
        if (type == "object") return JsonValue(e.Element("value"));
        if (type == "array") return string.Join(" ", e.Elements().Select(x => x.Value));
        return e.Value;
    }
    public static Backup ReadBackup()
    {
        var b = new Backup();
        string file = new[] { BackupFile }.Concat(OldBackups).FirstOrDefault(File.Exists);
        if (file == null) return b;
        XElement root;
        using (var r = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(File.ReadAllText(file)), XmlDictionaryReaderQuotas.Max)) root = XElement.Load(r);
        Guid g;
        if (Guid.TryParse(Convert.ToString(JsonValue(root.Element("PowerPlan"))), out g)) b.PowerPlan = g.ToString();
        var items = root.Element("Items") ?? root.Element("Visual");
        if (items != null) foreach (var e in items.Elements())
        {
            var i = new SavedItem { Path = (string)e.Element("Path"), Name = (string)e.Element("Name"), Old = JsonValue(e.Element("Old")) };
            if (i.Path == null || i.Name == null || !Known(i.Path, i.Name)) continue;
            i.Type = KnownType(i); b.Items.Add(i);
        }
        var dns = root.Element("Dns");
        if (dns != null) foreach (var e in dns.Elements())
        {
            if (!Guid.TryParse((string)e.Element("Guid"), out g)) continue;
            var d = new SavedDns { Guid = g.ToString("B").ToUpperInvariant() };
            IPAddress ip;
            foreach (var a in Convert.ToString(JsonValue(e.Element("Old"))).Split(' ')) if (IPAddress.TryParse(a, out ip)) d.Old.Add(ip.ToString());
            b.Dns.Add(d);
        }
        var tasks = root.Element("Tasks");
        if (tasks != null) foreach (var e in tasks.Elements()) if (DataTasks.Contains(e.Value) && !b.Tasks.Contains(e.Value)) b.Tasks.Add(e.Value);
        return b;
    }
    static XElement J(string name, object v)
    {
        if (v == null) return new XElement(name, new XAttribute("type", "null"));
        if (v is int) return new XElement(name, new XAttribute("type", "number"), v);
        return new XElement(name, new XAttribute("type", "string"), v);
    }
    static XElement JList(string name, IEnumerable<XElement> items) { return new XElement(name, new XAttribute("type", "array"), items); }
    static XElement JItem(params XElement[] fields) { return new XElement("item", new XAttribute("type", "object"), fields); }
    public static void WriteBackup(Backup b)
    {
        Directory.CreateDirectory(Dir);
        if (b.Count == 0) { File.Delete(BackupFile); DeleteOld(); return; }
        var root = new XElement("root", new XAttribute("type", "object"), J("PowerPlan", b.PowerPlan),
            JList("Items", b.Items.Select(i => JItem(J("Path", i.Path), J("Name", i.Name), J("Type", i.Type),
                i.Old is byte[] ? JList("Old", ((byte[])i.Old).Select(x => J("item", (int)x))) : J("Old", i.Old)))),
            JList("Dns", b.Dns.Select(d => JItem(J("Guid", d.Guid), JList("Old", d.Old.Select(a => J("item", a)))))),
            JList("Tasks", b.Tasks.Select(x => J("item", x))));
        string tmp = BackupFile + ".tmp";
        using (var f = File.Create(tmp)) using (var w = JsonReaderWriterFactory.CreateJsonWriter(f, Encoding.UTF8)) root.WriteTo(w);
        if (File.Exists(BackupFile)) File.Delete(BackupFile);
        File.Move(tmp, BackupFile);
        DeleteOld();
    }
    static void DeleteOld() { foreach (var f in OldBackups) if (File.Exists(f)) File.Delete(f); }

    // -------------------------------------------------------------- impostazioni
    static string PowerPlan()
    {
        var g = Sys.Plan(); return g == null ? null : g.Value.ToString();
    }
    static IEnumerable<RegEntry> Entries(Tweak t) { return t.Reg.Where(r => !r.Service || KeyExists(r.Path)); }
    static bool Has(Backup b, RegEntry r) { return b.Items.Any(i => Match(i, r)); }
    static bool Match(SavedItem i, RegEntry r)
    {
        return string.Equals(i.Path, r.Path, StringComparison.OrdinalIgnoreCase) && string.Equals(i.Name, r.Name, StringComparison.OrdinalIgnoreCase);
    }
    public static bool Available(Tweak t) { return Build >= t.MinBuild && (t.Reg.Count == 0 && !Device(t) || Entries(t).Any()); }
    public static bool Active(Tweak t, Backup b)
    {
        switch (t.Kind)
        {
            case "power": return PowerPlan() == HighPerf;
            case "ultimate": { var p = PowerPlan(); return p == Ultimate || p == UltimateId; }
            case "dns": return b.Dns.Count > 0;
            case "tasks": return b.Tasks.Count > 0;
            case "hvci": { var v = Get(t.Reg[0].Path, t.Reg[0].Name); return !(v is int) || (int)v != 1; }
            case "dx": return Convert.ToString(Get(t.Reg[0].Path, t.Reg[0].Name)).Contains("SwapEffectUpgradeEnable=1");
            case "classic": return KeyExists(MenuKey + @"\InprocServer32");
        }
        return Entries(t).All(r => Same(r, Get(r.Path, r.Name)));
    }
    public static bool Saved(Tweak t, Backup b)
    {
        if (t.Kind == "power" || t.Kind == "ultimate") return b.PowerPlan != null;
        if (t.Kind == "dns") return b.Dns.Count > 0;
        if (t.Kind == "tasks") return b.Tasks.Count > 0;
        return t.Reg.Any(r => Has(b, r));
    }
    static string DxValue(string s)
    {
        if (Regex.IsMatch(s, @"SwapEffectUpgradeEnable=\d")) return Regex.Replace(s, @"SwapEffectUpgradeEnable=\d", "SwapEffectUpgradeEnable=1");
        return s + (s == "" || s.EndsWith(";", StringComparison.Ordinal) ? "" : ";") + "SwapEffectUpgradeEnable=1;";
    }
    public static void Apply(Tweak t)
    {
        var b = ReadBackup();
        if (t.Kind == "power" || t.Kind == "ultimate")
        {
            string now = PowerPlan();
            if (now == null) throw new InvalidOperationException(Testi.T("err.plan"));
            if (b.PowerPlan == null) { b.PowerPlan = now; WriteBackup(b); }
            if (t.Kind == "ultimate" && !Sys.HasPlan(new Guid(Ultimate))) Sys.CopyPlan(new Guid(UltimateId), new Guid(Ultimate));
            if (!Sys.SetPlan(new Guid(t.Kind == "power" ? HighPerf : Ultimate))) throw new InvalidOperationException(Testi.T("err.noplan"));
            return;
        }
        if (t.Kind == "dns") { ApplyDns(b); return; }
        if (t.Kind == "tasks") { ApplyTasks(b); return; }
        var entries = Entries(t).ToList();
        foreach (var r in entries) if (!Has(b, r)) b.Items.Add(new SavedItem { Path = r.Path, Name = r.Name, Type = r.Type, Old = Get(r.Path, r.Name) });
        WriteBackup(b);
        if (t.Kind == "hiber") { Check("powercfg.exe", "/hibernate off", Testi.T("err.hiber")); return; }
        foreach (var r in entries) Set(r.Path, r.Name, r.Type, t.Kind == "dx" ? DxValue(Convert.ToString(Get(r.Path, r.Name))) : r.Value);
        if (t.Kind == "mouse") Native.SetMouse(0, 0, 0);
    }
    static void ApplyDns(Backup b)
    {
        var nics = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0
            && (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet || n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)).ToList();
        if (nics.Count == 0) throw new InvalidOperationException(Testi.T("err.net"));
        foreach (var n in nics)
        {
            string id = Guid.Parse(n.Id).ToString("B").ToUpperInvariant();
            if (b.Dns.Any(d => d.Guid == id)) continue;
            var s = new SavedDns { Guid = id };
            foreach (var stack in new[] { "Tcpip", "Tcpip6" })
            {
                var v = Convert.ToString(Get(@"HKLM:\SYSTEM\CurrentControlSet\Services\" + stack + @"\Parameters\Interfaces\" + id, "NameServer"));
                IPAddress ip; foreach (var a in v.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (IPAddress.TryParse(a, out ip)) s.Old.Add(ip.ToString());
            }
            b.Dns.Add(s);
        }
        WriteBackup(b);
        foreach (var n in nics) SetDns(Guid.Parse(n.Id).ToString("B").ToUpperInvariant(), new[] { "1.1.1.1", "1.0.0.1", "2606:4700:4700::1111", "2606:4700:4700::1001" });
    }
    static void SetDns(string guid, ICollection<string> servers)
    {
        var n = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x => string.Equals(x.Id, guid, StringComparison.OrdinalIgnoreCase)); if (n == null) throw new InvalidOperationException(Testi.T("err.dns"));
        foreach (bool six in new[] { false, true })
        {
            int index; try { index = six ? n.GetIPProperties().GetIPv6Properties().Index : n.GetIPProperties().GetIPv4Properties().Index; } catch (NetworkInformationException) { continue; }   // protocollo spento su questa scheda
            var mine = servers.Where(a => a.Contains(":") == six).ToList(); string family = "interface " + (six ? "ipv6 " : "ipv4 ");
            Check("netsh.exe", family + "set dnsservers name=" + index + (mine.Count == 0 ? " source=dhcp" : " source=static address=" + mine[0] + " validate=no"), Testi.T("err.dns"));
            foreach (var a in mine.Skip(1)) Check("netsh.exe", family + "add dnsservers name=" + index + " address=" + a + " validate=no", Testi.T("err.dns"));
        }
        int code; Run("ipconfig.exe", "/flushdns", out code);
    }
    static void RestorePower(Backup b)
    {
        if (b.PowerPlan == null) return;
        if (!Sys.SetPlan(new Guid(b.PowerPlan))) throw new InvalidOperationException(Testi.T("err.powerback"));
        if (b.PowerPlan != Ultimate && Sys.HasPlan(new Guid(Ultimate))) Sys.DropPlan(new Guid(Ultimate));
        b.PowerPlan = null; WriteBackup(b);
    }
    static void RestoreDns(Backup b)
    {
        foreach (var d in b.Dns.ToList()) { SetDns(d.Guid, d.Old); b.Dns.Remove(d); WriteBackup(b); }
    }
    static void RestoreItems(Backup b, List<SavedItem> items)
    {
        bool mouse = false;
        foreach (var i in items)
        {
            if (i.Name == "HibernateEnabled") { if (Convert.ToString(i.Old) != "0") Check("powercfg.exe", "/hibernate on", Testi.T("err.hiberon")); }
            else if (i.Path.StartsWith(MenuKey, StringComparison.OrdinalIgnoreCase))
            {
                if (i.Old == null) { string sub; using (var h = Hive(MenuKey, out sub)) h.DeleteSubKeyTree(sub, false); }
            }
            else if (i.Old == null) { DeleteValue(i.Path, i.Name); if (i.Path.IndexOf(@"\Windows\QoS\", StringComparison.OrdinalIgnoreCase) > 0) DeleteEmpty(i.Path); }
            else Set(i.Path, i.Name, i.Type, i.Old);
            mouse |= string.Equals(i.Path, MouseKey, StringComparison.OrdinalIgnoreCase);
            b.Items.Remove(i); WriteBackup(b);
        }
        if (mouse) Native.SetMouse(Number("MouseThreshold1"), Number("MouseThreshold2"), Number("MouseSpeed"));
    }
    static int Number(string name) { int n; return int.TryParse(Convert.ToString(Get(MouseKey, name)), out n) ? n : 0; }
    public static void Undo(Tweak t)
    {
        var b = ReadBackup();
        if (t.Kind == "power" || t.Kind == "ultimate") RestorePower(b);
        else if (t.Kind == "dns") RestoreDns(b);
        else if (t.Kind == "tasks") RestoreTasks(b);
        else RestoreItems(b, b.Items.Where(i => t.Reg.Any(r => Match(i, r))).ToList());
    }
    public static void UndoAll()
    {
        var b = ReadBackup();
        RestoreItems(b, b.Items.ToList()); RestorePower(b); RestoreDns(b); RestoreTasks(b);
    }
}
}
