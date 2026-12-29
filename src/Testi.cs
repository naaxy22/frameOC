// frameOC - lingue
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FrameOC {
public static class Testi
{
    // Codice, nome nella propria lingua
    public static readonly string[][] Lingue =
    {
        new[] { "en", "English" }, new[] { "it", "Italiano" }, new[] { "es", "Español" }, new[] { "fr", "Français" },
        new[] { "ru", "Русский" }, new[] { "de", "Deutsch" }, new[] { "zh", "中文（普通话）" }, new[] { "ar", "العربية" }
    };
    static Dictionary<string, string> current, english;
    static readonly string SavedFile = Path.Combine(Engine.Dir, "lingua.txt");
    public static string Code { get; private set; }
    public static CultureInfo Culture { get; private set; }
    public static bool RightToLeft { get { return Code == "ar"; } }

    static Dictionary<string, string> Read(string code)
    {
        var d = new Dictionary<string, string>();
        using (var r = new StreamReader(Engine.Resource("lang." + code + ".txt"), Encoding.UTF8))
            for (string l; (l = r.ReadLine()) != null;) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1).Replace("\\n", "\n"); }
        return d;
    }
    static bool Known(string code) { return Array.Exists(Lingue, l => l[0] == code); }
    public static void Start()
    {
        english = Read("en"); string code = null;
        try { if (File.Exists(SavedFile)) code = File.ReadAllText(SavedFile).Trim(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        if (!Known(code)) code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        Use(Known(code) ? code : "en");
    }
    public static void Use(string code)
    {
        Code = code; current = code == "en" ? english : Read(code);
        Culture = CultureInfo.GetCultureInfo(code == "zh" ? "zh-CN" : code == "ar" ? "ar-EG" : code);
    }
    public static void Save()
    {
        try { Directory.CreateDirectory(Engine.Dir); File.WriteAllText(SavedFile, Code); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    public static string T(string key)
    {
        string v; return current != null && current.TryGetValue(key, out v) || english != null && english.TryGetValue(key, out v) ? v : key;
    }
    public static string T(string key, params object[] args) { return string.Format(Culture, T(key), args); }
    public static string Part(string key, int i) { var p = T(key).Split('|'); return i < p.Length ? p[i] : ""; }
    public static string Up(string text) { return text.ToUpper(Culture); }
    public static string N(double n) { return n.ToString("N0", CultureInfo.InvariantCulture).Replace(",", Code == "en" || Code == "zh" || Code == "ar" ? "," : "\u00A0"); }
}
}
