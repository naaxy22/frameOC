// frameOC - preset grafici per Fortnite: modifica solo le voci che il gioco stesso scrive dal proprio menu
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace FrameOC {
static class Preset
{
    public static readonly string[] Ids = { "fps", "bal", "sharp" };
    const string Main = "/Script/FortniteGame.FortGameUserSettings", Quality = "ScalabilityGroups", Render = "D3DRHIPreference", Perf = "PerformanceMode";
    static readonly string Saved = Path.Combine(Engine.Dir, "fortnite.xml"), Copy = Path.Combine(Engine.Dir, "Fortnite-GameUserSettings-originale.ini");
    static readonly string Ini = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini");
    // Byte per byte: chi legge e riscrive non altera accenti o caratteri sconosciuti
    static readonly Encoding Raw = Encoding.GetEncoding(28591);

    sealed class Value { public string Section, Key, New; public bool OnlyIfPresent; }
    static List<Value> Values(string id, PcInfo pc)
    {
        var l = new List<Value>(); Action<string, string, string> set = (s, k, v) => l.Add(new Value { Section = s, Key = k, New = v }); Action<string, string> soft = (k, v) => l.Add(new Value { Section = Main, Key = k, New = v, OnlyIfPresent = true });
        set(Main, "bUseVSync", "False"); set(Main, "bUseDynamicResolution", "False"); set(Main, "bMotionBlur", "False"); set(Main, "bShowGrass", "False"); set(Main, "bShowFPS", "True"); soft("bEnableDLSSFrameGeneration", "False");
        if (pc != null && pc.Gpu != null && pc.Gpu.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) set(Main, "LatencyTweak2", "1");
        int hz = pc == null || pc.Monitor == null ? 0 : pc.Monitor[2];
        if (id == "fps") set(Main, "FrameRateLimit", "0.000000"); else if (hz >= 60) set(Main, "FrameRateLimit", hz + ".000000");
        string res = id == "fps" ? "75" : "100"; set(Quality, "sg.ResolutionQuality", res); soft("NeverUpscaledResolutionQuality", res + ".000000");
        bool sharp = id == "sharp";
        set(Quality, "sg.ViewDistanceQuality", id == "fps" ? "1" : id == "bal" ? "2" : "3"); set(Quality, "sg.ShadowQuality", "0"); set(Quality, "sg.PostProcessQuality", sharp ? "1" : "0"); set(Quality, "sg.EffectsQuality", sharp ? "1" : "0");
        set(Quality, "sg.TextureQuality", sharp ? "2" : id == "bal" ? "1" : "0"); set(Quality, "sg.FoliageQuality", sharp ? "1" : "0"); set(Quality, "sg.GlobalIlluminationQuality", "0"); set(Quality, "sg.ReflectionQuality", "0");
        foreach (var k in new[] { "DesiredGlobalIlluminationQuality", "DesiredReflectionQuality", "PreNaniteGlobalIlluminationQuality", "PreNaniteReflectionQuality" }) soft(k, "0");
        soft("bUseNanite", "False"); soft("bRayTracing", "False");
        if (!sharp) { set(Render, "PreferredFeatureLevel", "es31"); set(Perf, "MeshQuality", "0"); }
        return l;
    }

    // ------------------------------------------------------------ file del gioco
    static string eol = "\r\n";
    static List<string> Read(out Encoding enc)
    {
        var b = File.ReadAllBytes(Ini); int skip = 0; enc = Raw;
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) { enc = new UnicodeEncoding(false, true); skip = 2; }
        else if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { enc = new UTF8Encoding(true); skip = 3; }
        string text = enc.GetString(b, skip, b.Length - skip); eol = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
        return text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).ToList();
    }
    static void Write(List<string> lines, Encoding enc)
    {
        string tmp = Ini + ".frameoc"; var attr = File.GetAttributes(Ini);
        using (var f = File.Create(tmp)) { var p = enc.GetPreamble(); f.Write(p, 0, p.Length); var b = enc.GetBytes(string.Join(eol, lines)); f.Write(b, 0, b.Length); }
        if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(Ini, attr & ~FileAttributes.ReadOnly);
        File.Copy(tmp, Ini, true); File.Delete(tmp); File.SetAttributes(Ini, attr);
    }
    static bool Bounds(List<string> l, string section, out int from, out int to)
    {
        from = l.FindIndex(x => x.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase)); to = l.Count; if (from < 0) return false;
        for (int i = from + 1; i < l.Count; i++) if (l[i].StartsWith("[", StringComparison.Ordinal)) { to = i; break; }
        from++; return true;
    }
    static int Find(List<string> l, string section, string key)
    {
        int a, b; if (Bounds(l, section, out a, out b)) for (int i = a; i < b; i++) if (l[i].StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
    static string Get(List<string> l, string section, string key) { int i = Find(l, section, key); return i < 0 ? null : l[i].Substring(l[i].IndexOf('=') + 1).Trim(); }
    static void Set(List<string> l, string section, string key, string value)
    {
        int i = Find(l, section, key);
        if (value == null) { if (i >= 0) l.RemoveAt(i); return; }
        if (i >= 0) { l[i] = l[i].Substring(0, l[i].IndexOf('=') + 1) + value; return; }
        int a, b; if (!Bounds(l, section, out a, out b)) { if (l.Count > 0 && l[l.Count - 1].Length > 0) l.Add(""); l.Add("[" + section + "]"); l.Add(key + "=" + value); l.Add(""); return; }
        while (b > a && l[b - 1].Trim().Length == 0) b--; l.Insert(b, key + "=" + value);
    }
    static void Check()
    {
        var p = Process.GetProcessesByName("FortniteClient-Win64-Shipping"); bool open = p.Length > 0; foreach (var x in p) x.Dispose();
        if (open) throw new InvalidOperationException(Testi.T("pre.running")); if (!File.Exists(Ini)) throw new InvalidOperationException(Testi.T("pre.missing"));
    }

    // ------------------------------------------------------------------- azioni
    public static bool HasSaved { get { return File.Exists(Saved); } }
    static bool Same(string a, string b)
    {
        double x, y; var c = System.Globalization.CultureInfo.InvariantCulture;
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase) || double.TryParse(a, System.Globalization.NumberStyles.Float, c, out x) && double.TryParse(b, System.Globalization.NumberStyles.Float, c, out y) && Math.Abs(x - y) < .01;
    }
    public static string Current(PcInfo pc)
    {
        if (!File.Exists(Ini)) return null; Encoding e; List<string> l; try { l = Read(out e); } catch (IOException) { return null; }
        return Ids.FirstOrDefault(id => Values(id, pc).All(v => { var now = Get(l, v.Section, v.Key); return now == null ? v.OnlyIfPresent : Same(now, v.New); }));
    }
    public static void Apply(string id, PcInfo pc)
    {
        Check(); Encoding e; var l = Read(out e); Directory.CreateDirectory(Engine.Dir);
        var root = File.Exists(Saved) ? XDocument.Load(Saved).Root : new XElement("fortnite"); if (!File.Exists(Saved)) File.Copy(Ini, Copy, true);
        var list = Values(id, pc).Where(v => !v.OnlyIfPresent || Find(l, v.Section, v.Key) >= 0).ToList();
        // Prestazioni con DirectX 11 (legacy) solo per chi arriva da un'altra modalita'; chi la usa gia' tiene la sua
        if (id != "sharp" && !Same(Get(l, Render, "PreferredFeatureLevel") ?? "", "es31")) list.Add(new Value { Section = Render, Key = "PreferredRHI", New = "dx11" });
        foreach (var v in list) if (!root.Elements("voce").Any(x => (string)x.Attribute("sezione") == v.Section && (string)x.Attribute("chiave") == v.Key))
        {
            var x = new XElement("voce", new XAttribute("sezione", v.Section), new XAttribute("chiave", v.Key)); var old = Get(l, v.Section, v.Key); if (old != null) x.Add(new XAttribute("valore", old)); root.Add(x);
        }
        new XDocument(root).Save(Saved);
        // Cio' che un preset precedente aveva cambiato e questo non tocca torna com'era
        foreach (var x in root.Elements("voce")) if (!list.Any(v => v.Section == (string)x.Attribute("sezione") && v.Key == (string)x.Attribute("chiave")) && id == "sharp") Set(l, (string)x.Attribute("sezione"), (string)x.Attribute("chiave"), (string)x.Attribute("valore"));
        foreach (var v in list) Set(l, v.Section, v.Key, v.New);
        Write(l, e);
    }
    public static void Restore()
    {
        if (!File.Exists(Saved)) return; Check(); Encoding e; var l = Read(out e);
        // Solo voci che i preset possono toccare: il file salvato e' scrivibile dall'utente
        var known = new HashSet<string>(Ids.SelectMany(id => Values(id, new PcInfo { Gpu = "NVIDIA", Monitor = new[] { 0, 0, 60, 60 } })).Select(v => v.Section + "|" + v.Key)) { Render + "|PreferredRHI" };
        foreach (var x in XDocument.Load(Saved).Root.Elements("voce"))
        {
            string s = (string)x.Attribute("sezione"), k = (string)x.Attribute("chiave"), v = (string)x.Attribute("valore"); if (known.Contains(s + "|" + k) && (v == null || v.IndexOfAny(new[] { '\r', '\n' }) < 0)) Set(l, s, k, v);
        }
        foreach (var s in new[] { Quality, Render, Perf }) { int a, b; if (Bounds(l, s, out a, out b) && l.Skip(a).Take(b - a).All(z => z.Trim().Length == 0)) l.RemoveRange(a - 1, b - a + 1); }
        Write(l, e); File.Delete(Saved); if (File.Exists(Copy)) File.Delete(Copy);
    }
}
}
