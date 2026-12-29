// frameOC - funzioni di Windows chiamate direttamente, senza avviare altri programmi
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace FrameOC {
static class Sys
{
#if TEST
    public static Guid? Plan() { return Fake.Plan(); }
    public static bool SetPlan(Guid g) { return Fake.SetPlan(g); }
    public static bool HasPlan(Guid g) { return Fake.HasPlan(g); }
    public static bool CopyPlan(Guid from, Guid to) { return Fake.CopyPlan(to); }
    public static bool DropPlan(Guid g) { return Fake.DropPlan(g); }
    public static bool? TaskOn(string path) { return Fake.TaskOn(path); }
    public static bool SetTask(string path, bool on) { return Fake.SetTask(path, on); }
#else
    // ------------------------------------------------------- piani energetici
    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
    [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr root, IntPtr scheme, IntPtr group, uint access, uint index, ref Guid buffer, ref uint size);
    [DllImport("powrprof.dll")] static extern uint PowerDuplicateScheme(IntPtr root, ref Guid source, ref IntPtr target);
    [DllImport("powrprof.dll")] static extern uint PowerDeleteScheme(IntPtr root, ref Guid scheme);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    public static Guid? Plan()
    {
        IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0 || p == IntPtr.Zero) return null;
        try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); }
    }
    public static bool SetPlan(Guid g) { return PowerSetActiveScheme(IntPtr.Zero, ref g) == 0; }
    public static bool HasPlan(Guid g)
    {
        for (uint i = 0; i < 200; i++) { var x = Guid.Empty; uint size = 16; if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, ref x, ref size) != 0) return false; if (x == g) return true; }
        return false;
    }
    public static bool CopyPlan(Guid from, Guid to)
    {
        var p = Marshal.AllocHGlobal(16); try { Marshal.StructureToPtr(to, p, false); var target = p; return PowerDuplicateScheme(IntPtr.Zero, ref from, ref target) == 0; } finally { Marshal.FreeHGlobal(p); }
    }
    public static bool DropPlan(Guid g) { return PowerDeleteScheme(IntPtr.Zero, ref g) == 0; }

    // -------------------------------------------------- attivita' pianificate
    static object Call(object o, string name, BindingFlags kind, params object[] args) { return o.GetType().InvokeMember(name, kind, null, o, args); }
    static object Task(string path)
    {
        var s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)); Call(s, "Connect", BindingFlags.InvokeMethod);
        int cut = path.LastIndexOf('\\'); var folder = Call(s, "GetFolder", BindingFlags.InvokeMethod, path.Substring(0, cut)); return Call(folder, "GetTask", BindingFlags.InvokeMethod, path.Substring(cut + 1));
    }
    // null = l'attivita' non esiste o non e' leggibile
    public static bool? TaskOn(string path)
    {
        try { return (bool)Call(Task(path), "Enabled", BindingFlags.GetProperty); } catch (TargetInvocationException) { return null; } catch (COMException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (System.IO.IOException) { return null; }
    }
    public static bool SetTask(string path, bool on)
    {
        try { var t = Task(path); Call(t, "Enabled", BindingFlags.SetProperty, on); return (bool)Call(t, "Enabled", BindingFlags.GetProperty) == on; } catch (TargetInvocationException) { return false; } catch (COMException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (System.IO.IOException) { return false; }
    }
#endif

    // -------------------------------------------------------- app dello Store
    // Nome dell'app -> nome completo del pacchetto, per l'utente attuale
    public static Dictionary<string, string> Packages()
    {
#if TEST
        return Fake.Packages();
#else
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
        {
            if (k == null) throw new InvalidOperationException(Testi.T("err.apps"));
            return k.GetSubKeyNames().Where(n => n.IndexOf('_') > 0).GroupBy(n => n.Substring(0, n.IndexOf('_')), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
        }
#endif
    }
    // Disinstallazione con la funzione ufficiale di Windows (PackageManager). Vero solo se Windows conferma
    public static bool RemovePackage(string full)
    {
#if TEST
        return Fake.RemovePackage(full);
#else
        var type = Type.GetType("Windows.Management.Deployment.PackageManager, Windows.Management.Deployment, ContentType=WindowsRuntime", true); var info = Type.GetType("Windows.Foundation.IAsyncInfo, Windows.Foundation, ContentType=WindowsRuntime", true);
        var job = type.GetMethod("RemovePackageAsync", new[] { typeof(string) }).Invoke(Activator.CreateInstance(type), new object[] { full }); var state = info.GetProperty("Status");
        for (int i = 0; i < 1200; i++) { int s = Convert.ToInt32(state.GetValue(job, null)); if (s != 0) return s == 1; Thread.Sleep(100); }
        return false;
#endif
    }
}
}
