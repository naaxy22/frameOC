// frameOC - dati del PC mostrati nella panoramica
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;

namespace FrameOC {
sealed class PcInfo
{
    public string Os, Cpu, Gpu, Drive; public double Ram, RamUsed, Free = -1, FreePercent, Days; public int[] Monitor; public bool? Hvci; public int Startup; public bool Laptop, Integrated; public int Cores, RamSpeed, RamType;

    static List<Dictionary<string, object>> Wmi(string query, string scope = @"root\cimv2")
    {
        var list = new List<Dictionary<string, object>>();
        try
        {
            using (var s = new ManagementObjectSearcher(scope, query)) foreach (ManagementObject o in s.Get())
                using (o) list.Add(o.Properties.Cast<PropertyData>().ToDictionary(p => p.Name, p => p.Value));
        }
        catch { }
        return list;
    }
    public static double MemoryInUse()
    {
        var o = Wmi("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem").FirstOrDefault();
        return o == null ? 0 : (Convert.ToDouble(o["TotalVisibleMemorySize"]) - Convert.ToDouble(o["FreePhysicalMemory"])) / 1048576;
    }
    public static PcInfo Read()
    {
        var i = new PcInfo { Os = "Windows, build " + Engine.Build, Drive = Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\') };
        var o = Wmi("SELECT Caption, TotalVisibleMemorySize, FreePhysicalMemory, LastBootUpTime FROM Win32_OperatingSystem").FirstOrDefault();
        var cpu = Wmi("SELECT Name, NumberOfCores FROM Win32_Processor").FirstOrDefault(); if (cpu != null) { i.Cpu = Convert.ToString(cpu["Name"]).Trim(); try { i.Cores = Convert.ToInt32(cpu["NumberOfCores"]); } catch { } }
        var gpu = Wmi("SELECT Name FROM Win32_VideoController").Select(x => Convert.ToString(x["Name"])).Where(x => !Regex.IsMatch(x, "Basic|Virtual|Remote")).ToList(); if (gpu.Count > 0) i.Gpu = string.Join("\n", gpu);
        // Integrata solo se non c'e' anche una scheda dedicata
        i.Integrated = gpu.Count > 0 && gpu.All(x => Regex.IsMatch(x, @"Intel.*(UHD|HD|Iris)|Intel\(R\) Graphics|Radeon(\(TM\))? (Graphics|Vega \d+ Graphics|\d{3}M)( |$)", RegexOptions.IgnoreCase));
        var ram = Wmi("SELECT ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory").FirstOrDefault(); if (ram != null) try { i.RamSpeed = Convert.ToInt32(ram["ConfiguredClockSpeed"]); i.RamType = Convert.ToInt32(ram["SMBIOSMemoryType"]); } catch { }
        var guard = Wmi("SELECT SecurityServicesRunning FROM Win32_DeviceGuard", @"root\Microsoft\Windows\DeviceGuard").FirstOrDefault();
        i.Startup = Wmi("SELECT Name FROM Win32_StartupCommand").Count; i.Laptop = Wmi("SELECT Name FROM Win32_Battery").Count > 0;
        if (o != null)
            try
            {
                i.Os = o["Caption"] + ", build " + Engine.Build; double total = Convert.ToDouble(o["TotalVisibleMemorySize"]);
                i.RamUsed = 100 * (1 - Convert.ToDouble(o["FreePhysicalMemory"]) / total); i.Ram = total / 1048576;
                i.Days = (DateTime.Now - ManagementDateTimeConverter.ToDateTime(Convert.ToString(o["LastBootUpTime"]))).TotalDays;
            }
            catch { }
        try { var d = new DriveInfo(i.Drive + "\\"); i.FreePercent = 100.0 * d.TotalFreeSpace / d.TotalSize; i.Free = d.TotalFreeSpace / 1073741824.0; } catch { }
        i.Monitor = Native.Display();
        if (guard != null) { var run = guard["SecurityServicesRunning"] as Array; i.Hvci = run != null && run.Cast<object>().Any(x => Convert.ToInt32(x) == 2); }
        return i;
    }
}
}
