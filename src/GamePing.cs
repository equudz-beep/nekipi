using System; using System.Collections.Generic; using System.Linq; using System.Net; using System.Net.NetworkInformation; using System.Net.Sockets; using System.Runtime.InteropServices; using System.Threading;

// Пинг игры: время ответа сервера, с которым она общается. Windows сообщает, какая программа и на какой адрес отправила пакет;
// содержимое пакетов мы не видим и в игру не вмешиваемся. Слушаем по 3 секунды, потом сами измеряем пинг до найденного адреса.
class GamePing {
  public enum St { Idle, Look, None, Ok, Least, Silent, Vpn } // Least: сервер не отвечает, измерен последний узел перед ним
  public class To { public IPAddress A, From; public bool Udp; public int N; public bool Same(To o) { return o != null && A.Equals(o.A); } }
  const string Name = "NEKIPI-NET"; static readonly Guid Net = new Guid("7DD42A49-5329-4832-8DFD-43D979153A88");
  readonly Etw e; readonly Dictionary<string, To> seen = new Dictionary<string, To>(); readonly AutoResetEvent go = new AutoResetEvent(false); readonly object lk = new object(); Thread th; volatile int pid; volatile St state; volatile int ms; public volatile To Now;
  public St State { get { return state; } } public int Ms { get { return ms; } }
  public GamePing() { e = new Etw(Name, On); }
  public static void Kill() { Etw.Kill(Name); }
  public void Watch(int id) { if (id == pid) return; pid = id; state = id == 0 ? St.Idle : St.Look; go.Set(); lock (lk) if (id != 0 && th == null) { th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; th.Start(); } }
  void On(IntPtr r) { try { int len = (ushort)Marshal.ReadInt16(r, 86); if (len < 20) return; var u = Marshal.ReadIntPtr(r, 96); if (Marshal.ReadInt32(u) != pid) return; int id = (ushort)Marshal.ReadInt16(r, 40); var b = new byte[Math.Min(len, 44)]; Marshal.Copy(u, b, 0, b.Length); Feed(seen, id, b); } catch { } }
  // событие «программа отправила пакет»: 10 и 26 это TCP, 42 и 58 это UDP
  public static void Feed(Dictionary<string, To> d, int id, byte[] b) {
    bool six = id == 26 || id == 58, udp = id == 42 || id == 58; int n = six ? 16 : 4; if (b.Length < 12 + 2 * n) return; var a = new IPAddress(b.Skip(8).Take(n).ToArray()); int port = b[8 + 2 * n] << 8 | b[9 + 2 * n]; if (!Fit(a, port)) return;
    var k = (udp ? "u" : "t") + a; lock (d) { To t; if (!d.TryGetValue(k, out t)) { if (d.Count > 500) return; d[k] = t = new To { A = a, From = new IPAddress(b.Skip(8 + n).Take(n).ToArray()), Udp = udp }; } t.N++; } }
  // сайты, поиск адресов и рассылки по домашней сети сервером игры не считаем
  static bool Fit(IPAddress a, int port) { if (new[] { 53, 80, 123, 443, 1900, 3702, 5353, 5355 }.Contains(port) || IPAddress.IsLoopback(a)) return false; var b = a.GetAddressBytes(); return b.Length == 16 ? b[0] != 0xFF && !(b[0] == 0xFE && (b[1] & 0xC0) == 0x80) : b[0] != 0 && b[0] < 224 && !(b[0] == 169 && b[1] == 254) && b[3] != 255; }
  // куда игра шлёт больше всего; прежний сервер не меняем, пока он не стал заметно тише
  public static To Pick(IEnumerable<To> all, To was, double sec) { var u = all.Where(t => t.N >= (t.Udp ? 5 : .6) * sec).OrderByDescending(t => t.Udp).ThenByDescending(t => t.N).ToArray(); if (u.Length == 0) return null; var old = u.FirstOrDefault(t => t.Same(was)); return old != null && old.Udp == u[0].Udp && old.N * 2 >= u[0].N ? old : u[0]; }
  static bool Home(IPAddress a) { var b = a.GetAddressBytes(); return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 100 && b[1] >= 64 && b[1] < 128); }
  static bool Tun(IPAddress from) { try { var n = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x => x.GetIPProperties().UnicastAddresses.Any(z => z.Address.Equals(from))); return n != null && NetMon.Virtual(n); } catch { return false; } }
  static int Ask(To t, int ttl, int wait, out IPAddress hop) { hop = null; if (t.A.AddressFamily == AddressFamily.InterNetwork) { uint h; int m = NetMon.Ping(BitConverter.ToUInt32(t.From.GetAddressBytes(), 0), BitConverter.ToUInt32(t.A.GetAddressBytes(), 0), ttl, wait, out h); if (m >= 0) hop = new IPAddress(h); return m; } if (ttl > 0) return -1; using (var p = new Ping()) { var q = p.Send(t.A, wait); if (q.Status != IPStatus.Success) return -1; hop = t.A; return (int)q.RoundtripTime; } }
  void Loop() {
    int id = 0, miss = 0, ttl = 0, bad = 0; To cur = null; bool tun = false; var res = new List<int>(); var next = DateTime.MinValue;
    while (true) { try {
      lock (lk) if (pid == 0) { Now = null; th = null; return; }
      if (id != pid) { id = pid; cur = null; Now = null; miss = 0; next = DateTime.MinValue; }
      if (DateTime.UtcNow >= next) { lock (seen) seen.Clear(); if (!e.Start(() => e.Enable(Net, 4, 0x30, 10, 26, 42, 58))) { state = St.None; Program.Log(new Exception("GamePing " + e.Error)); go.WaitOne(60000); continue; }
        To t; try { go.WaitOne(3000); } finally { e.Stop(); } if (pid != id) continue; Thread.Sleep(300); lock (seen) t = Pick(seen.Values.ToArray(), cur, 3);
        if (t != null) { miss = 0; if (!t.Same(cur)) { cur = t; Now = t; res.Clear(); ttl = bad = 0; tun = Tun(t.From); state = St.Look; } } else if (++miss >= 2) { cur = null; Now = null; state = St.None; } next = DateTime.UtcNow.AddSeconds(cur != null ? 20 : miss == 1 ? 0 : 6); }
      if (cur != null) { IPAddress hop; int m = Ask(cur, ttl, 1000, out hop); if (tun && m <= 1) m = -1; // VPN отвечает сам, это не сервер
        if (pid != id) continue; if (m >= 0) { bad = 0; res.Add(m); if (res.Count > 5) res.RemoveAt(0); ms = res.OrderBy(x => x).ElementAt(res.Count / 2); state = ttl == 0 ? St.Ok : St.Least; }
        else if (++bad >= 3) { bad = 0; res.Clear(); if (tun) state = St.Vpn; else { int was = ttl; ttl = was == 0 ? Last(cur, id) : 0; if (ttl == 0) state = St.Silent; } } }
      go.WaitOne(cur == null ? 1000 : state == St.Silent || state == St.Vpn ? 5000 : 2000);
    } catch (Exception x) { Program.Log(x); go.WaitOne(5000); } } }
  // сервер молчит: ищем самый дальний узел на пути к нему, который отвечает. Узлы своего провайдера не годятся, цифра была бы слишком хорошей
  int Last(To t, int id) { int best = 0; for (int i = 1, no = 0; i <= 24 && no < 5 && pid == id; i++) { IPAddress h; if (Ask(t, i, 500, out h) < 0) { no++; continue; } no = 0; if (!Home(h) && (i >= 6 || Near(h, t.A))) best = i; } return best; }
  static bool Near(IPAddress a, IPAddress b) { var x = a.GetAddressBytes(); var y = b.GetAddressBytes(); return x[0] == y[0] && x[1] == y[1]; }
}
