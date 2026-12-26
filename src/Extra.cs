using System.Net; using System.IO; using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Net.NetworkInformation; using System.Net.Sockets; using System.Runtime.InteropServices; using System.Text; using System.Threading;

class Row { public string Name, Exe, Path; public float V; }
// Список программ берём одним системным вызовом, сами процессы игр не открываем для чтения памяти.
class Procs {
  [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int c, IntPtr b, int n, out int need);
  [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, int pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint f, StringBuilder s, ref int n);
  public Row[] Cpu = new Row[0], Ram = new Row[0]; Dictionary<long, long> prev; DateTime at; readonly Dictionary<string, string> nice = new Dictionary<string, string>();
  public void Sample() {
    var now = DateTime.UtcNow; if ((now - at).TotalSeconds < 3) return; int size = 1 << 20, need; var buf = IntPtr.Zero;
    try { while (true) { buf = Marshal.AllocHGlobal(size); int st = NtQuerySystemInformation(5, buf, size, out need); if (st == 0) break; Marshal.FreeHGlobal(buf); buf = IntPtr.Zero; if (st != unchecked((int)0xC0000004) || size > 1 << 26) return; size = Math.Max(need, size) + 65536; }
      var cur = new Dictionary<long, long>(); var cpu = new Dictionary<string, double>(); var ram = new Dictionary<string, double>(); var pid = new Dictionary<string, int>(); var p = buf;
      while (true) { int next = Marshal.ReadInt32(p); int id = (int)Marshal.ReadInt64(p, 80); long made = Marshal.ReadInt64(p, 32), t = Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48); int len = Marshal.ReadInt16(p, 56); var np = Marshal.ReadIntPtr(p, 64);
        if (id != 0 && np != IntPtr.Zero) { var n = Marshal.PtrToStringUni(np, len / 2); double o; ram.TryGetValue(n, out o); ram[n] = o + Marshal.ReadInt64(p, 8); pid[n] = id; long key = made ^ ((long)id << 40), q; cur[key] = t; if (prev != null) { cpu.TryGetValue(n, out o); cpu[n] = o + (prev.TryGetValue(key, out q) ? t - q : 0); } }
        if (next == 0) break; p = IntPtr.Add(p, next); }
      if (prev != null) { var span = (now - at).Ticks * (double)Environment.ProcessorCount; Cpu = cpu.OrderByDescending(x => x.Value).Take(6).Select(x => new Row { Exe = x.Key, Name = Nice(x.Key, pid[x.Key]), Path = PathOf(x.Key), V = (float)(100 * x.Value / span) }).ToArray(); }
      Ram = ram.OrderByDescending(x => x.Value).Take(6).Select(x => new Row { Exe = x.Key, Name = Nice(x.Key, pid[x.Key]), Path = PathOf(x.Key), V = (float)(x.Value / 1073741824.0) }).ToArray(); prev = cur; at = now;
    } finally { if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf); } }
  readonly Dictionary<string, string> paths = new Dictionary<string, string>(); string PathOf(string exe) { string r; return paths.TryGetValue(exe, out r) ? r : null; }
  // части Windows, которые сами себя называют непонятно
  static readonly Dictionary<string, string> Sys = new Dictionary<string, string> { { "svchost.exe", "Службы Windows" }, { "dwm.exe", "Рабочий стол Windows" }, { "wmiprvse.exe", "Сведения о системе Windows" }, { "msmpeng.exe", "Защитник Windows" }, { "searchindexer.exe", "Поиск Windows" }, { "searchhost.exe", "Поиск Windows" }, { "searchprotocolhost.exe", "Поиск Windows" }, { "tiworker.exe", "Обновление Windows" }, { "trustedinstaller.exe", "Обновление Windows" }, { "mousocoreworker.exe", "Обновление Windows" }, { "audiodg.exe", "Звук Windows" }, { "registry", "Реестр Windows" }, { "csrss.exe", "Система Windows" }, { "lsass.exe", "Система Windows" }, { "services.exe", "Система Windows" } };
  public string Nice(string exe, int pid) {
    string r; if (nice.TryGetValue(exe, out r)) return r; var bare = exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? exe.Substring(0, exe.Length - 4) : exe; r = bare;
    if (exe == "System") r = "Система Windows"; else if (exe == "Memory Compression") r = "Сжатая память"; else if (Sys.TryGetValue(exe.ToLower(), out r)) { }
    else { r = bare; var h = OpenProcess(0x1000, false, pid); if (h != IntPtr.Zero) try { var b = new StringBuilder(1024); int n = 1024; if (QueryFullProcessImageName(h, 0, b, ref n)) { paths[exe] = b.ToString(); var d = FileVersionInfo.GetVersionInfo(b.ToString()).FileDescription; if (!string.IsNullOrWhiteSpace(d) && d.Trim().Length <= 40) r = d.Trim(); } } catch { } finally { CloseHandle(h); } }
    return nice[exe] = r; }
}

class NetMon {
  [StructLayout(LayoutKind.Sequential)] struct Reply { public uint Addr, Status, Rtt; public ushort Size, Res; public IntPtr Data; public byte Ttl, Tos, Flags, OptSize; public IntPtr Opt; }
  [DllImport("iphlpapi.dll")] static extern IntPtr IcmpCreateFile(); [DllImport("iphlpapi.dll")] static extern bool IcmpCloseHandle(IntPtr h);
  [DllImport("iphlpapi.dll")] static extern uint IcmpSendEcho2Ex(IntPtr h, IntPtr ev, IntPtr apc, IntPtr ctx, uint src, uint dst, byte[] d, ushort n, IntPtr opt, IntPtr rep, uint rn, uint ms);
  static readonly string[] Skip = { "tap", "tun", "vpn", "virtual", "hyper-v", "vmware", "wireguard", "wintun", "loopback", "bluetooth" };
  public string Name = ""; public float? Down, Up; public bool Link; string id; long rx, tx; DateTime at, scan, pingAt; NetworkInterface ni; volatile int busy; uint src; readonly object lk = new object(); readonly List<int> res = new List<int>(); bool ever;
  static NetworkInterface Pick() { return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel && !Skip.Any(k => n.Description.ToLower().Contains(k)) && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork)).FirstOrDefault(); }
  // считаем по настоящей сетевой карте: при VPN трафик не задваивается, а пинг идёт напрямую
  public void Sample() {
    var now = DateTime.UtcNow; if (ni == null || (now - scan).TotalSeconds > 10) { scan = now; ni = Pick(); if (ni != null) { var a = ni.GetIPProperties().UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork); src = a == null ? 0 : BitConverter.ToUInt32(a.Address.GetAddressBytes(), 0); Name = (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "кабель") + ", трафик сейчас"; } }
    Link = ni != null; if (!Link) { Down = Up = null; id = null; return; }
    var s = ni.GetIPStatistics(); long r = s.BytesReceived, t = s.BytesSent; var sec = (now - at).TotalSeconds;
    if (id == ni.Id && sec > 0.2 && r >= rx && t >= tx) { Down = (float)((r - rx) * 8 / sec / 1e6); Up = (float)((t - tx) * 8 / sec / 1e6); } id = ni.Id; rx = r; tx = t; at = now;
    if ((now - pingAt).TotalSeconds >= 5 && busy == 0) { pingAt = now; busy = 1; var a = src; ThreadPool.QueueUserWorkItem(_ => { try { int ms = Ping(a, 0x08080808); if (ms < 0) ms = Ping(a, 0x0808584D); lock (lk) { if (ms >= 0) ever = true; res.Add(ms); if (res.Count > 12) res.RemoveAt(0); } } catch (Exception e) { Program.Log(e); } finally { busy = 0; } }); } }
  public static bool Virtual(NetworkInterface n) { return n.NetworkInterfaceType == NetworkInterfaceType.Tunnel || Skip.Any(k => n.Description.ToLower().Contains(k)); }
  // ttl больше нуля: спросить не сам адрес, а узел на пути к нему с этим номером
  public static int Ping(uint src, uint dst, int ttl, int wait, out uint who) { who = 0; var h = IcmpCreateFile(); IntPtr b = Marshal.AllocHGlobal(256), o = IntPtr.Zero; try { if (ttl > 0) { o = Marshal.AllocHGlobal(16); Marshal.WriteInt64(o, 0, ttl); Marshal.WriteInt64(o, 8, 0); } if (IcmpSendEcho2Ex(h, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, src, dst, new byte[16], 16, o, b, 256, (uint)wait) == 0) return -1; var r = (Reply)Marshal.PtrToStructure(b, typeof(Reply)); if (r.Status != 0 && !(ttl > 0 && r.Status == 11013)) return -1; who = r.Addr; return (int)r.Rtt; } finally { Marshal.FreeHGlobal(b); if (o != IntPtr.Zero) Marshal.FreeHGlobal(o); IcmpCloseHandle(h); } }
  static int Ping(uint src, uint dst) { var h = IcmpCreateFile(); var b = Marshal.AllocHGlobal(256); try { var n = IcmpSendEcho2Ex(h, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, src, dst, new byte[16], 16, IntPtr.Zero, b, 256, 1000); if (n == 0) return -1; var r = (Reply)Marshal.PtrToStructure(b, typeof(Reply)); return r.Status == 0 ? (int)r.Rtt : -1; } finally { Marshal.FreeHGlobal(b); IcmpCloseHandle(h); } }
  public float? Ms { get { lock (lk) { var g = res.Skip(Math.Max(0, res.Count - 5)).Where(x => x >= 0).OrderBy(x => x).ToArray(); return g.Length == 0 ? (float?)null : g[g.Length / 2]; } } }
  public bool Dead { get { lock (lk) return ever && res.Count >= 3 && res.Skip(res.Count - 3).All(x => x < 0); } }
  public int Lost { get { lock (lk) return res.Count < 8 || !ever ? 0 : 100 * res.Count(x => x < 0) / res.Count; } }
}

// Проверка скорости: только по кнопке. Качаем пробные файлы с нескольких серверов сразу и выбрасываем, на диск ничего не пишем.
static class Speed {
  const long Cap = 250L * 1024 * 1024; const int Ms = 4500;
  static readonly string[] From = { "https://speedtest.selectel.ru/100MB", "https://proof.ovh.net/files/100Mb.dat", "https://speed.cloudflare.com/__down?bytes=50000000" }; const string To = "https://speed.cloudflare.com/__up";
  public static float? Down, Up; public static float Now; public static bool Failed; public static volatile int Stage; // 1 загрузка, 2 отдача
  static HttpWebRequest Req(string u) { var r = (HttpWebRequest)WebRequest.Create(u); r.Proxy = null; r.UserAgent = "Mozilla/5.0"; r.Timeout = 5000; r.ReadWriteTimeout = 5000; r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.BypassCache); r.ConnectionGroupName = Guid.NewGuid().ToString("N"); return r; }
  // первую треть (не больше 1,5 с) не считаем: соединение ещё разгоняется
  public static float? Meter(int lanes, int ms, long cap, Action<int, Func<bool>, Action<int>, Action<HttpWebRequest>> lane) {
    long sum = 0; bool stop = false; int live = lanes; var open = new List<HttpWebRequest>(); var marks = new List<KeyValuePair<double, long>>(); var w = System.Diagnostics.Stopwatch.StartNew();
    for (int i = 0; i < lanes; i++) { int k = i; new Thread(() => { try { while (!stop) lane(k, () => stop, n => Interlocked.Add(ref sum, n), r => { lock (open) { if (stop) throw new OperationCanceledException(); open.Add(r); } }); } catch { } finally { Interlocked.Decrement(ref live); } }) { IsBackground = true }.Start(); }
    while (w.ElapsedMilliseconds < ms && Interlocked.Read(ref sum) < cap && Thread.VolatileRead(ref live) > 0) { Thread.Sleep(50); marks.Add(new KeyValuePair<double, long>(w.Elapsed.TotalSeconds, Interlocked.Read(ref sum))); var o = marks.FirstOrDefault(m => m.Key >= w.Elapsed.TotalSeconds - 1); var z = marks[marks.Count - 1]; if (z.Key - o.Key > .2) Now = (float)((z.Value - o.Value) * 8 / (z.Key - o.Key) / 1e6); }
    stop = true; lock (open) foreach (var r in open) try { r.Abort(); } catch { }
    if (marks.Count < 3) return null; var e = marks[marks.Count - 1]; if (e.Value < 50000) return null; var b = marks.First(m => m.Key >= Math.Min(1.5, e.Key / 3)); return b.Key >= e.Key ? (float?)null : (float)((e.Value - b.Value) * 8 / (e.Key - b.Key) / 1e6); }
  public static void Run() {
    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; ServicePointManager.DefaultConnectionLimit = Math.Max(16, ServicePointManager.DefaultConnectionLimit); ServicePointManager.Expect100Continue = false; Failed = false; Down = Up = null; Now = 0; Stage = 1;
    try {
      Down = Meter(6, Ms, Cap, (k, stop, add, reg) => { var r = Req(From[k % From.Length]); reg(r); using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) { var b = new byte[65536]; int n; while (!stop() && (n = s.Read(b, 0, b.Length)) > 0) add(n); } });
      Now = 0; Stage = 2;
      Up = Meter(4, Ms, Cap / 2, (k, stop, add, reg) => { var r = Req(To); r.Method = "POST"; r.ContentType = "application/octet-stream"; r.AllowWriteStreamBuffering = false; r.ContentLength = 25000000; reg(r); using (var s = r.GetRequestStream()) { var b = new byte[16384]; for (long left = r.ContentLength; left > 0 && !stop();) { int n = (int)Math.Min(left, b.Length); s.Write(b, 0, n); add(n); left -= n; } } using (r.GetResponse()) { } });
      Failed = Down == null; if (Down.HasValue && Desk.TestFile == null) Keep();
    } finally { Stage = 0; Now = 0; } }
  // прошлые проверки: последние пять строк «когда;загрузка;отдача»
  static readonly string PastF = Path.Combine(Program.Data, "speed.csv"); public static List<string> Past() { if (Desk.TestFile != null) return new List<string> { DateTime.Now.AddDays(-3).ToString("s") + ";380;91", DateTime.Now.AddDays(-9).ToString("s") + ";402;95" }; try { return File.Exists(PastF) ? File.ReadAllLines(PastF).Reverse().Take(5).ToList() : new List<string>(); } catch { return new List<string>(); } }
  static void Keep() { try { var l = Past(); l.Reverse(); l.Add(DateTime.Now.ToString("s") + ";" + Down.Value.ToString("0") + ";" + (Up ?? 0).ToString("0")); File.WriteAllLines(PastF, l.Skip(Math.Max(0, l.Count - 5))); } catch (Exception e) { Program.Log(e); } }
  public static string PastSay() { var o = new List<string>(); foreach (var s in Past().Skip(Desk.TestFile == null ? 1 : 0).Take(3)) { var a = s.Split(';'); DateTime t; if (a.Length > 1 && DateTime.TryParse(a[0], out t)) o.Add(L.Day(t) + ": " + a[1]); } return o.Count == 0 ? null : "Раньше, Мбит/с: " + string.Join("  ·  ", o); }
  // на что хватит: игры, видео, стримы, загрузки
  public static KeyValuePair<Lv, string>[] For(float d, float? up, float? ping) { Func<Lv, string, KeyValuePair<Lv, string>> r = (l, s) => new KeyValuePair<Lv, string>(l, s); return new[] {
      d < 3 ? r(Lv.Bad, "Не хватит скорости") : !ping.HasValue ? r(Lv.None, "Пинг не виден") : ping < 60 ? r(Lv.Good, "Пинг хороший") : ping < 100 ? r(Lv.Mid, "Пинг средний") : r(Lv.Bad, "Мешает пинг"),
      d >= 25 ? r(Lv.Good, "Пойдёт в 4K") : d >= 8 ? r(Lv.Good, "Пойдёт в Full HD") : d >= 4 ? r(Lv.Mid, "Пойдёт в HD") : r(Lv.Bad, "Будет тормозить"),
      !up.HasValue ? r(Lv.None, "Отдача не видна") : up >= 8 ? r(Lv.Good, "Можно в Full HD") : up >= 4 ? r(Lv.Mid, "Можно в HD") : r(Lv.Bad, "Мало отдачи"),
      r(d >= 50 ? Lv.Good : d >= 15 ? Lv.Mid : Lv.Bad, "Игра 50 ГБ: " + (50 * 8000 / d / 60 < 90 ? Math.Max(1, (int)(50 * 8000 / d / 60)) + " мин" : (int)Math.Ceiling(50 * 8000 / d / 3600) + " ч")) }; }
  // пинг мешает играм, даже когда скорость большая
  public static bool Far(float? ping) { return ping >= 100; }
  public static string Say(float d, float? ping = null) { if (Far(ping) && d >= 8) return "Для видео и загрузок хватит, но в сетевых играх мешает пинг " + ping.Value.ToString("0") + " мс."; return d >= 100 ? "Хватит на всё: игры, видео в 4K и большие загрузки." : d >= 25 ? "Хватит для игр и видео в 4K." : d >= 8 ? "Хватит для игр и видео в HD." : "Медленно: видео и загрузки могут тормозить."; }
  public static Lv Level(float d, float? ping = null) { if (Far(ping) && d >= 25) return Lv.Mid; return d >= 25 ? Lv.Good : d >= 8 ? Lv.Mid : Lv.Bad; }
}

// Какие программы занимают видеокарту. Спрашиваем Windows, только пока открыта вкладка «Что грузит ПК».
static class GpuTop {
  static volatile bool busy; static DateTime at; public static volatile Row[] Top;
  public static void Beat() { if (busy || (DateTime.Now - at).TotalSeconds < 4) return; busy = true; at = DateTime.Now; new Thread(() => { try { Top = Read(); } catch (Exception e) { Program.Log(e); } busy = false; }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start(); }
  // готовые проценты Windows часто отдаёт нулями, поэтому берём счётчики времени и считаем сами: сколько видеокарта работала между двумя замерами
  static Dictionary<string, double> old; static double oldT; static DateTime oldAt;
  public static Row[] Read() {
    var cur = new Dictionary<string, double>(); double ts = 0; foreach (var z in Doctor.Wmi("select Name,UtilizationPercentage,Timestamp_Sys100NS from Win32_PerfRawData_GPUPerformanceCounters_GPUEngine")) { cur[Doctor.S(z["Name"])] = Convert.ToDouble(z["UtilizationPercentage"]); ts = Convert.ToDouble(z["Timestamp_Sys100NS"]); }
    var was = old; double dt = ts - oldT; bool stale = was == null || dt <= 0 || (DateTime.Now - oldAt).TotalSeconds > 20; old = cur; oldT = ts; oldAt = DateTime.Now; if (stale) { at = DateTime.Now.AddSeconds(-2.5); return Top; }
    var by = new Dictionary<int, Dictionary<string, float>>(); foreach (var z in cur) { double b; if (!was.TryGetValue(z.Key, out b) || z.Value <= b) continue; var m = System.Text.RegularExpressions.Regex.Match(z.Key, @"^pid_(\d+)_.*?engtype_(.*)$"); if (!m.Success) continue; int id = int.Parse(m.Groups[1].Value); if (id <= 4) continue; Dictionary<string, float> e; if (!by.TryGetValue(id, out e)) by[id] = e = new Dictionary<string, float>(); float v; e.TryGetValue(m.Groups[2].Value, out v); e[m.Groups[2].Value] = v + (float)((z.Value - b) / dt * 100); }
    var l = new List<Row>(); foreach (var k in by.Where(z => z.Value.Values.Max() >= .5f)) try { using (var p = System.Diagnostics.Process.GetProcessById(k.Key)) { string path = null; try { path = p.MainModule.FileName; } catch { } string nm = p.ProcessName; if (path != null) try { var d = System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileDescription; if (!string.IsNullOrWhiteSpace(d)) nm = d.Trim(); } catch { } l.Add(new Row { Name = nm, Exe = p.ProcessName + ".exe", Path = path, V = Math.Min(100, k.Value.Values.Max()) }); } } catch { }
    return l.GroupBy(z => z.Name).Select(q => { var f = q.First(); f.V = Math.Min(100, q.Sum(z => z.V)); return f; }).OrderByDescending(z => z.V).Take(3).ToArray(); }
}
