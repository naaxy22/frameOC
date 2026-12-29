// frameOC - il PC in 3D nella panoramica: nomi veri dei componenti e impostazioni attive
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace FrameOC {
sealed partial class MainUi
{
    Machine machine; Dictionary<string, int> powers;
    void BuildHero()
    {
        var host = F<Grid>("Hero"); host.Children.Clear(); var m = machine = new Machine(); AutomationProperties.SetName(m, L("mac.name")); AutomationProperties.SetHelpText(m, L("mac.hint")); host.Children.Add(m);
        var names = new Dictionary<string, string> { { "mon", L("home.mon") }, { "cpu", L("home.cpu") }, { "gpu", L("home.gpu") }, { "ram", L("home.ram") }, { "ssd", L("home.disk", pc.Drive) }, { "net", L("nav.net") }, { "tpm", L("nav.priv") } }; string none = L("v.none");
        foreach (var p in m.Parts)
        {
            p.Name = names[p.Id]; string page = L("nav." + p.Page.ToLowerInvariant());
            p.Info = p.Id == "mon" ? pc.Monitor == null ? none : pc.Monitor[0] + " x " + pc.Monitor[1] + (pc.Monitor[2] > 1 ? ", " + pc.Monitor[2] + " Hz" : "") : p.Id == "cpu" ? pc.Cpu ?? none : p.Id == "gpu" ? pc.Gpu ?? none : p.Id == "ram" ? pc.Ram <= 0 ? none : L("home.ramv", Testi.N(pc.Ram), Testi.N(pc.RamUsed)) : p.Id == "ssd" ? pc.Free < 0 ? none : L("home.diskv", Testi.N(pc.Free), Testi.N(pc.FreePercent)) : null;
            p.State = L("mac.open", page);
        }
        var box = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, MaxWidth = 330, IsHitTestVisible = false, Margin = new Thickness(4, 0, 0, 6) }; host.Children.Add(box);
        Action<Part> show = p =>
        {
            box.Children.Clear(); if (p == null) { box.Children.Add(Text(L("mac.hint"), "Sub")); return; }
            var t = Text(p.Name, "H1"); t.FontSize = 24; t.Foreground = new SolidColorBrush(p.Tint); box.Children.Add(t); if (p.Info != null) box.Children.Add(Text(Ltr(p.Info), "H2", new Thickness(0, 3, 0, 0)));
            string count = Count(p.Page); if (count != null) box.Children.Add(Text(count, "Sub", new Thickness(0, 3, 0, 0))); box.Children.Add(Text(p.State, "Sub", new Thickness(0, 3, 0, 0)));
        };
        m.Hover += show; show(null); m.Open += p => { F<RadioButton>("Nav" + p.Page).IsChecked = true; };
        if (Fx.Possible)
        {
            var fx = new Button { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Content = L(Fx.On ? "fx.on" : "fx.off"), Margin = new Thickness(0, 0, 2, 4) }; fx.Click += delegate { Fx.On = !Fx.On; fx.Content = L(Fx.On ? "fx.on" : "fx.off"); }; host.Children.Add(fx);
        }
        Light();
    }
    // 1 spenta, 2 e 3 attiva: contano solo le voci consigliate e disponibili su questo PC
    IEnumerable<Tweak> Wanted(string page) { return Engine.Tweaks.Where(t => t.Page == page && Recommended(t) && powers != null && powers[t.Id] > 0); }
    string Count(string page) { var l = Wanted(page).ToList(); return l.Count == 0 ? null : L("mac.count", l.Count(t => powers[t.Id] > 1), l.Count); }
    void Energize(Dictionary<string, int> state) { powers = state; Light(); }
    void Light()
    {
        if (machine == null || powers == null) return;
        foreach (var p in machine.Parts) { var l = Wanted(p.Page).ToList(); machine.Power(p.Page, l.Count == 0 ? .6 : (double)l.Count(t => powers[t.Id] > 1) / l.Count); }
    }
}
}
