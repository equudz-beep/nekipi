using System; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading;

// Слушатель событий, которые Windows пишет сама. В чужие программы не вмешивается. Нужны права администратора.
class Etw {
  [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int StartTraceW(out ulong h, string n, IntPtr p);
  [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int ControlTraceW(ulong h, string n, IntPtr p, uint c);
  [DllImport("advapi32.dll")] static extern int EnableTraceEx2(ulong h, ref Guid g, uint code, byte level, ulong any, ulong all, uint wait, IntPtr par);
  [DllImport("advapi32.dll", SetLastError = true)] static extern ulong OpenTraceW(IntPtr f);
  [DllImport("advapi32.dll")] static extern int ProcessTrace(ulong[] h, uint n, IntPtr a, IntPtr b);
  [DllImport("advapi32.dll")] static extern int CloseTrace(ulong h);
  public delegate void Rec(IntPtr r);
  readonly string Name; readonly Rec cb; ulong ses, trace; Thread th; public int Error;
  public Etw(string name, Rec on) { Name = name; cb = on; }
  static IntPtr Props() { var p = Marshal.AllocHGlobal(1024); for (int i = 0; i < 1024; i += 8) Marshal.WriteInt64(p, i, 0); Marshal.WriteInt32(p, 0, 1024); Marshal.WriteInt32(p, 40, 1); Marshal.WriteInt32(p, 44, 0x20000); Marshal.WriteInt32(p, 48, 64); Marshal.WriteInt32(p, 52, 4); Marshal.WriteInt32(p, 56, 16); Marshal.WriteInt32(p, 64, 0x100); Marshal.WriteInt32(p, 68, 1); Marshal.WriteInt32(p, 116, 120); return p; }
  // слушаем только нужные события, остальные Windows нам не присылает
  public int Enable(Guid g, byte level, ulong any, params ushort[] ids) {
    IntPtr f = Marshal.AllocHGlobal(4 + ids.Length * 2), d = Marshal.AllocHGlobal(16), e = Marshal.AllocHGlobal(48); try { Marshal.WriteByte(f, 0, 1); Marshal.WriteByte(f, 1, 0); Marshal.WriteInt16(f, 2, (short)ids.Length); for (int i = 0; i < ids.Length; i++) Marshal.WriteInt16(f, 4 + i * 2, (short)ids[i]);
      Marshal.WriteInt64(d, 0, f.ToInt64()); Marshal.WriteInt32(d, 8, 4 + ids.Length * 2); Marshal.WriteInt32(d, 12, unchecked((int)0x80000200)); for (int i = 0; i < 48; i += 8) Marshal.WriteInt64(e, i, 0); Marshal.WriteInt32(e, 0, 2); Marshal.WriteInt64(e, 32, d.ToInt64()); Marshal.WriteInt32(e, 40, 1); return EnableTraceEx2(ses, ref g, 1, level, any, 0, 0, e); }
    finally { Marshal.FreeHGlobal(f); Marshal.FreeHGlobal(d); Marshal.FreeHGlobal(e); } }
  public static void Kill(string Name) { var p = Props(); try { ControlTraceW(0, Name, p, 1); } finally { Marshal.FreeHGlobal(p); } }
  public bool Start(Action set) {
    Kill(Name); var p = Props(); try { Error = StartTraceW(out ses, Name, p); } finally { Marshal.FreeHGlobal(p); } if (Error != 0) { ses = 0; return false; }
    set();
    IntPtr f = Marshal.AllocHGlobal(448), n = Marshal.StringToHGlobalUni(Name); for (int i = 0; i < 448; i += 8) Marshal.WriteInt64(f, i, 0); Marshal.WriteIntPtr(f, 8, n); Marshal.WriteInt32(f, 28, 0x100 | 0x1000 | 0x10000000); Marshal.WriteIntPtr(f, 424, Marshal.GetFunctionPointerForDelegate(cb));
    trace = OpenTraceW(f); if (trace == ulong.MaxValue) { Error = Marshal.GetLastWin32Error(); trace = 0; Marshal.FreeHGlobal(f); Marshal.FreeHGlobal(n); Stop(); return false; }
    var h = trace; th = new Thread(() => { ProcessTrace(new[] { h }, 1, IntPtr.Zero, IntPtr.Zero); CloseTrace(h); Marshal.FreeHGlobal(f); Marshal.FreeHGlobal(n); }) { IsBackground = true }; th.Start(); return true; }
  public bool Working { get { return ses != 0; } }
  public void Stop() { if (ses != 0) { var p = Props(); try { ControlTraceW(ses, null, p, 1); } finally { Marshal.FreeHGlobal(p); } ses = 0; } trace = 0; th = null; }
}

// Кадры в секунду. Windows сама пишет событие, когда программа выводит кадр; мы только считаем эти события.
// В игру ничего не внедряется, её память и файлы не читаются. Нужны права администратора.
class Fps : IDisposable {
  [DllImport("kernel32.dll")] static extern bool QueryPerformanceCounter(out long v); [DllImport("kernel32.dll")] static extern bool QueryPerformanceFrequency(out long v);
  const string Name = "NEKIPI-FPS"; static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9"), D3d9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9"), Krnl = new Guid("802EC45A-1E99-4B83-9920-87C98277BA9D");
  readonly Etw e; readonly object lk = new object(); readonly Dictionary<ulong, Queue<long>> hits = new Dictionary<ulong, Queue<long>>(); volatile int pid; bool krnl; long freq, since;
  public Fps() { e = new Etw(Name, On); QueryPerformanceFrequency(out freq); }
  // за чьими кадрами следить; повторный вызов с той же программой ничего не делает
  public void Watch(int id) { if (id == pid) return; pid = id; mark = 0; Fresh = new float[0]; lock (lk) hits.Clear(); QueryPerformanceCounter(out since); if (!e.Working && e.Error == 0) { krnl = false; e.Start(() => { e.Enable(Dxgi, 4, 0, 42, 55); e.Enable(D3d9, 4, 0, 1); }); } }
  public static void Kill() { Etw.Kill(Name); }
  void On(IntPtr r) {
    try { if (Marshal.ReadInt32(r, 12) != pid) return; ulong key; int a = Marshal.ReadInt32(r, 24); if (a == unchecked((int)0xCA11C036) || a == 0x783ACA0A) { var u = Marshal.ReadIntPtr(r, 96); int len = (ushort)Marshal.ReadInt16(r, 86); if (len < 12) return; if (a != 0x783ACA0A && (Marshal.ReadInt32(u, 8) & 1) != 0) return; key = (ulong)Marshal.ReadInt64(u); } // 1: пробный вывод без картинки
      else key = 1; long t = Marshal.ReadInt64(r, 16); lock (lk) { Queue<long> q; if (!hits.TryGetValue(key, out q)) { if (hits.Count > 32) hits.Clear(); hits[key] = q = new Queue<long>(); } q.Enqueue(t); while (q.Count > 0 && t - q.Peek() > 12 * freq) q.Dequeue(); } } catch { } }
  public float[] Times = new float[0]; // длительность каждого кадра за последние 10 секунд, от старых к новым
  public float[] Fresh = new float[0]; long mark; // кадры, которые появились после прошлого вопроса: для отчёта об игре
  public float Ms; // сколько миллисекунд ушло на один кадр, в среднем за последнюю секунду
  // кадры за последнюю секунду и просадка: скорость, ниже которой был один кадр из ста за 10 секунд
  public bool Get(out int fps, out int low) {
    fps = low = 0; long now; QueryPerformanceCounter(out now); long[] a = null; lock (lk) { foreach (var k in hits.Keys.ToArray()) { var q = hits[k]; while (q.Count > 0 && now - q.Peek() > 12 * freq) q.Dequeue(); if (q.Count == 0) hits.Remove(k); } var own = hits.Where(p => p.Key != 1).ToArray(); var best = (own.Length > 0 ? own : hits.ToArray()).OrderByDescending(p => p.Value.Count).FirstOrDefault(); if (best.Value != null) a = best.Value.ToArray(); }
    if (a == null && !krnl && e.Working && now - since > 3 * freq) { krnl = true; e.Enable(Krnl, 4, 0x8000000, 184); } // Vulkan и OpenGL видны только здесь
    Fresh = new float[0]; if (a == null || a.Length < 5 || now - a[a.Length - 1] > 3 * freq) return false; long end = a[a.Length - 1]; int n = 0, i = a.Length - 1; while (i > 0 && end - a[i - 1] <= freq) { i--; n++; } if (n < 2) return false; fps = (int)Math.Round(n * (double)freq / (end - a[i])); Ms = (float)(1000.0 * (end - a[i]) / freq / n);
    if (mark > 0) { var fr = new List<float>(); for (int j = 1; j < a.Length; j++) if (a[j] > mark) fr.Add((float)(1000.0 * (a[j] - a[j - 1]) / freq)); Fresh = fr.ToArray(); } mark = end;
    var d = new List<long>(); for (int j = a.Length - 1; j > 0 && end - a[j - 1] <= 10 * freq; j--) d.Add(a[j] - a[j - 1]); Times = d.Select(z => (float)(1000.0 * z / freq)).Reverse().ToArray(); if (d.Count >= 100) { d.Sort(); low = Math.Min(fps, (int)Math.Round((double)freq / d[(int)(d.Count * .99)])); } return true; }
  public void Stop() { pid = 0; e.Stop(); lock (lk) hits.Clear(); }
  public void Dispose() { Stop(); }
}
