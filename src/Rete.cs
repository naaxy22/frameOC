// frameOC - test della rete: ping, sbalzi e pacchetti persi, a riposo e con la connessione occupata
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace FrameOC {
// Media, sbalzi (differenza media fra due ping di fila) e percentuale persa
sealed class PingStat
{
    public double Avg, Jitter, Loss; public int Count;
    public static PingStat From(IList<long> times)   // -1 = nessuna risposta
    {
        var ok = times.Where(x => x >= 0).ToList(); if (ok.Count < 3) return null;
        return new PingStat { Count = times.Count, Avg = ok.Average(x => (double)x), Jitter = ok.Zip(ok.Skip(1), (a, b) => (double)Math.Abs(a - b)).Average(), Loss = 100.0 * (times.Count - ok.Count) / times.Count };
    }
}
sealed class NetRun
{
    public bool Wifi; public PingStat Router, Idle, Down, Up; public double DownSpeed, UpSpeed; public List<KeyValuePair<string, double>> Regions = new List<KeyValuePair<string, double>>();
}
static class Rete
{
    static readonly string Store = Path.Combine(Engine.Dir, "rete.xml");
    const string Net1 = "1.1.1.1", Net2 = "8.8.8.8";
    const long DownCap = 250000000, UpCap = 150000000;
    // Indirizzi che Epic pubblica per misurare il ping; il primo di ogni regione comprende tutta l'area
    static readonly string[][] Regions =
    {
        new[] { "net.eu", "eu", "de", "fr", "gb" }, new[] { "net.nae", "nae", "va", "oh" }, new[] { "net.nac", "nac", "ia", "tx" }, new[] { "net.naw", "naw", "or", "ncal" },
        new[] { "net.me", "me", "bah" }, new[] { "net.asia", "asia" }, new[] { "net.oce", "oce" }, new[] { "net.br", "br" }
    };

    // ------------------------------------------------------------------- ping
    static long Ping(string host, int wait)
    {
#if TEST
        return Fake.Ping(host);
#else
        try { using (var p = new Ping()) { var r = p.Send(host, wait); return r.Status == IPStatus.Success ? r.RoundtripTime : -1; } }
        catch (PingException) { return -1; } catch (SocketException) { return -1; }
#endif
    }
    static PingStat Series(string host, int count, int gap, CancellationToken stop)
    {
        var l = new List<long>(); for (int i = 0; i < count; i++) { stop.ThrowIfCancellationRequested(); var t = Stopwatch.StartNew(); l.Add(Ping(host, 1000)); int rest = gap - (int)t.ElapsedMilliseconds; if (rest > 0) stop.WaitHandle.WaitOne(rest); }
        return PingStat.From(l);
    }
    static IPAddress Gateway(out bool wifi)
    {
        wifi = false;
#if TEST
        wifi = Fake.Wifi; return IPAddress.Parse("192.168.1.1");
#else
        // La scheda usata davvero per uscire su internet: con una VPN non e' detto che sia la prima
        IPAddress local = null; try { using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)) { s.Connect(Net1, 53); local = ((IPEndPoint)s.LocalEndPoint).Address; } } catch (SocketException) { }
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up))
        {
            var p = n.GetIPProperties(); if (local == null || !p.UnicastAddresses.Any(a => a.Address.Equals(local))) continue;
            wifi = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
            var g = p.GatewayAddresses.Select(a => a.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any)); if (g != null) return g;
        }
        if (local == null) throw new InvalidOperationException(Testi.T("err.net")); return null;
#endif
    }

    // ------------------------------------------------------------------ carico
    // Quattro connessioni insieme per qualche secondo, con un tetto ai dati; intanto si misura il ping
    static PingStat Load(bool up, string host, out double speed, CancellationToken stop)
    {
        speed = 0;
#if TEST
        speed = up ? Fake.Fail ? 0 : 21.4 : Fake.Fail ? 0 : 187; return Fake.Fail ? null : Series(host + (up ? "|up" : "|down"), 20, 0, stop);
#else
        long total = 0, cap = up ? UpCap : DownCap; var clock = Stopwatch.StartNew();
        ServicePointManager.DefaultConnectionLimit = Math.Max(ServicePointManager.DefaultConnectionLimit, 16);
        using (var end = CancellationTokenSource.CreateLinkedTokenSource(stop))
        {
            end.CancelAfter(10000); var token = end.Token;
            var jobs = Enumerable.Range(0, 4).Select(n => Task.Factory.StartNew(() =>
            {
                var buffer = new byte[65536]; if (up) new Random(n + 1).NextBytes(buffer);
                while (!token.IsCancellationRequested && Interlocked.Read(ref total) < cap)
                {
                    HttpWebRequest q = null;
                    try
                    {
                        q = (HttpWebRequest)WebRequest.Create("https://speed.cloudflare.com/" + (up ? "__up" : "__down?bytes=25000000")); q.UserAgent = "frameOC"; q.Timeout = q.ReadWriteTimeout = 8000; q.KeepAlive = true;
                        using (token.Register(q.Abort))
                        {
                            if (up)
                            {
                                const int size = 10485760; q.Method = "POST"; q.ContentType = "application/octet-stream"; q.ContentLength = size; q.AllowWriteStreamBuffering = false;
                                using (var s = q.GetRequestStream()) for (int sent = 0; sent < size; sent += buffer.Length) { s.Write(buffer, 0, buffer.Length); if (Interlocked.Add(ref total, buffer.Length) >= cap) { q.Abort(); return; } }
                                q.GetResponse().Close();
                            }
                            else using (var r = q.GetResponse()) using (var s = r.GetResponseStream()) { int k; while ((k = s.Read(buffer, 0, buffer.Length)) > 0) if (Interlocked.Add(ref total, k) >= cap) { q.Abort(); return; } }
                        }
                    }
                    catch (WebException) { if (Interlocked.Read(ref total) == 0) return; token.WaitHandle.WaitOne(300); }
                    catch (IOException) { token.WaitHandle.WaitOne(300); } catch (ObjectDisposedException) { return; }
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
            var all = Task.WhenAll(jobs); var seen = new List<double[]>();   // tempo, byte, ping
            while (!all.IsCompleted && !token.IsCancellationRequested)
            {
                var t = Stopwatch.StartNew(); double at = clock.Elapsed.TotalSeconds; long bytes = Interlocked.Read(ref total); long ms = Ping(host, 1000); if (all.IsCompleted) break; seen.Add(new[] { at, bytes, ms });
                int rest = 50 - (int)t.ElapsedMilliseconds; if (rest > 0) token.WaitHandle.WaitOne(rest);
            }
            end.Cancel(); try { all.Wait(3000); } catch (AggregateException) { }
            stop.ThrowIfCancellationRequested();
            // Il primo secondo e mezzo serve alla connessione per arrivare a regime; se i dati finiscono prima si usa quello che c'e'
            var steady = seen.Where(x => x[0] > 1.5).ToList(); if (steady.Count < 10) steady = seen.Where(x => x[1] > 0).ToList(); if (steady.Count < 3) return null;
            double[] first = steady[0], last = steady[steady.Count - 1]; if (last[0] > first[0]) speed = (last[1] - first[1]) * 8 / 1e6 / (last[0] - first[0]);
            return speed > 0 ? PingStat.From(steady.Select(x => (long)x[2]).ToList()) : null;
        }
#endif
    }

    // -------------------------------------------------------------------- test
    public static NetRun Test(Action<int> step, CancellationToken stop)
    {
        var r = new NetRun(); step(0); var gate = Gateway(out r.Wifi);
        string host = Ping(Net1, 2000) >= 0 || Ping(Net1, 2000) >= 0 ? Net1 : Net2;
        var a = gate == null ? null : Task.Run(() => Series(gate.ToString(), 50, 200, stop)); var b = Task.Run(() => Series(host, 50, 200, stop));
        r.Router = a == null ? null : a.GetAwaiter().GetResult(); r.Idle = b.GetAwaiter().GetResult();
        if (r.Idle == null) throw new InvalidOperationException(Testi.T("err.net"));
        step(1);
        var regions = Regions.Select(x => Task.Factory.StartNew(() =>
        {
            foreach (var code in x.Skip(1))
            {
                stop.ThrowIfCancellationRequested(); string name = "ping-" + code + ".ds.on.epicgames.com"; if (Ping(name, 1500) < 0 && Ping(name, 1500) < 0) continue;
                var s = Series(name, 8, 150, stop); if (s != null) return new KeyValuePair<string, double>(x[0], s.Avg);
            }
            return new KeyValuePair<string, double>(x[0], -1);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToList();
        r.Regions = regions.Select(x => x.GetAwaiter().GetResult()).OrderBy(x => x.Value < 0 ? double.MaxValue : x.Value).ToList();
        step(2); r.Down = Load(false, host, out r.DownSpeed, stop); stop.WaitHandle.WaitOne(1500);
        step(3); r.Up = Load(true, host, out r.UpSpeed, stop); stop.ThrowIfCancellationRequested();
        return r;
    }
    // Un router che scarta parte dei ping ma lascia passare tutto il resto non e' un problema: si guarda anche il tratto dopo
    public static List<string> Verdict(NetRun r)
    {
        var l = new List<string>(); bool far = r.Idle.Loss >= 4 || r.Idle.Jitter > 8, near = r.Router != null && (r.Router.Loss >= 4 && r.Idle.Loss >= 4 || r.Router.Jitter > 5 || r.Router.Avg > 15);
        if (near) l.Add(r.Wifi ? "net.v.wifi" : "net.v.cable"); else if (far) l.Add("net.v.isp");
        if (new[] { r.Down, r.Up }.Any(x => x != null && (x.Avg - r.Idle.Avg > 30 || x.Loss - r.Idle.Loss >= 5))) l.Add("net.v.bloat");
        if (r.Down == null || r.Up == null) l.Add("net.v.noload"); if (l.Count == 0) l.Add("net.v.ok"); return l;
    }

    // --------------------------------------------------- ultimi due risultati
    static readonly CultureInfo C = CultureInfo.InvariantCulture;
    static XElement Write(string name, PingStat s) { return s == null ? null : new XElement(name, new XAttribute("ms", s.Avg.ToString("R", C)), new XAttribute("sbalzi", s.Jitter.ToString("R", C)), new XAttribute("persi", s.Loss.ToString("R", C)), new XAttribute("n", s.Count)); }
    static PingStat Read(XElement e) { return e == null ? null : new PingStat { Avg = (double)e.Attribute("ms"), Jitter = (double)e.Attribute("sbalzi"), Loss = (double)e.Attribute("persi"), Count = (int)e.Attribute("n") }; }
    public static void Save(NetRun r)
    {
        var root = new XElement("rete"); try { if (File.Exists(Store)) root = XDocument.Load(Store).Root; } catch (System.Xml.XmlException) { }
        root.Add(new XElement("test", new XAttribute("wifi", r.Wifi), new XAttribute("giu", r.DownSpeed.ToString("R", C)), new XAttribute("su", r.UpSpeed.ToString("R", C)), Write("router", r.Router), Write("riposo", r.Idle), Write("scarica", r.Down), Write("carica", r.Up),
            r.Regions.Select(x => new XElement("regione", new XAttribute("id", x.Key), new XAttribute("ms", x.Value.ToString("R", C))))));
        while (root.Elements("test").Count() > 2) root.Elements("test").First().Remove(); Directory.CreateDirectory(Engine.Dir); new XDocument(root).Save(Store);
    }
    public static List<NetRun> LoadRuns()
    {
        if (!File.Exists(Store)) return new List<NetRun>();
        try
        {
            return XDocument.Load(Store).Root.Elements("test").Select(e => new NetRun { Wifi = (bool)e.Attribute("wifi"), DownSpeed = (double)e.Attribute("giu"), UpSpeed = (double)e.Attribute("su"), Router = Read(e.Element("router")), Idle = Read(e.Element("riposo")), Down = Read(e.Element("scarica")), Up = Read(e.Element("carica")),
                Regions = e.Elements("regione").Select(x => new KeyValuePair<string, double>((string)x.Attribute("id"), (double)x.Attribute("ms"))).Where(x => Regions.Any(z => z[0] == x.Key)).ToList() }).Where(r => r.Idle != null).ToList();
        }
        catch (Exception e) when (e is System.Xml.XmlException || e is FormatException || e is ArgumentNullException || e is IOException) { return new List<NetRun>(); }
    }
}
}
