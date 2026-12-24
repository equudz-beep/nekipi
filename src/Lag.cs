using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text;

// Полная задержка: сколько проходит от клика или от начала кадра до вывода на экран. Считает PresentMon от Intel, он лежит рядом с программой.
// Работает, только пока на экране подробный оверлей. В игру не вмешивается, как и счётчик кадров.
class Lag {
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr a, string n); [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int c, IntPtr i, int n); [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
  const string Name = "NEKIPI-PM"; static IntPtr job; Process p; int pid; readonly object lk = new object(); public readonly Log Data = new Log();
  public static string Exe { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PresentMon.exe"); } }
  public static void Kill() { Etw.Kill(Name); }
  public void Watch(int id) {
    if (id == pid) return; if (p != null) { try { if (!p.HasExited) p.Kill(); } catch { } p.Dispose(); p = null; Kill(); } pid = id; Data.Clear(); if (id == 0 || !File.Exists(Exe)) return;
    try { var q = new Process { StartInfo = new ProcessStartInfo(Exe, "--process_id " + id + " --output_stdout --no_console_stats --session_name " + Name + " --stop_existing_session --terminate_on_proc_exit") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 } }; q.OutputDataReceived += (s, e) => { if (e.Data != null && pid == id) Data.Add(e.Data, DateTime.UtcNow); }; q.Start(); Own(q); try { q.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } q.BeginOutputReadLine(); p = q; } catch (Exception e) { Program.Log(e); } }
  // если NEKIPI закроется сама не своя, Windows закроет и помощника
  static void Own(Process q) { if (job == IntPtr.Zero) { job = CreateJobObjectW(IntPtr.Zero, null); var b = Marshal.AllocHGlobal(144); try { for (int i = 0; i < 144; i += 8) Marshal.WriteInt64(b, i, 0); Marshal.WriteInt32(b, 16, 0x2000); SetInformationJobObject(job, 9, b, 144); } finally { Marshal.FreeHGlobal(b); } } AssignProcessToJobObject(job, q.Handle); }

  // Разбор строк PresentMon: первая строка называет столбцы, дальше по строке на кадр
  public class Log {
    struct Row { public DateTime At; public float Lag, Between, Gpu; public string Chain; } readonly Queue<Row> rows = new Queue<Row>(); readonly List<KeyValuePair<DateTime, float>> clicks = new List<KeyValuePair<DateTime, float>>(); Dictionary<string, int> col;
    public void Clear() { lock (rows) { rows.Clear(); clicks.Clear(); col = null; } }
    public void Add(string line, DateTime at) { lock (rows) { var c = line.Replace("\0", "").Trim('\uFEFF', '\r', '\n').Split(','); if (col == null) { if (!c.Contains("MsUntilDisplayed")) return; col = new Dictionary<string, int>(); for (int i = 0; i < c.Length; i++) col[c[i]] = i; return; }
      float? t = F(c, "TimeInMs"), b = F(c, "CPUStartTimeInMs"), u = F(c, "MsUntilDisplayed"), k = F(c, "MsClickToPhotonLatency"); if (k > 0 && k < 2000) { clicks.Add(new KeyValuePair<DateTime, float>(at, k.Value)); if (clicks.Count > 10) clicks.RemoveAt(0); }
      rows.Enqueue(new Row { At = at, Lag = t.HasValue && b.HasValue && u.HasValue ? t.Value - b.Value + u.Value : 0, Between = F(c, "MsBetweenPresents") ?? 0, Gpu = F(c, "MsGPUBusy") ?? 0, Chain = col.ContainsKey("SwapChainAddress") && c.Length > col["SwapChainAddress"] ? c[col["SwapChainAddress"]] : "" }); while (rows.Count > 0 && (at - rows.Peek().At).TotalSeconds > 3) rows.Dequeue(); } }
    float? F(string[] c, string n) { int i; double v; return col.TryGetValue(n, out i) && i < c.Length && double.TryParse(c[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? (float)v : (float?)null; }
    static float Mid(IEnumerable<float> v) { var a = v.OrderBy(x => x).ToArray(); return a.Length == 0 ? 0 : a[a.Length / 2]; }
    // задержка в миллисекундах, от клика ли она, и какую долю времени кадра занята видеокарта
    public bool Get(DateTime now, out float ms, out bool click, out float gpu) { ms = gpu = 0; click = false; lock (rows) { var all = rows.Where(r => (now - r.At).TotalSeconds < 3).ToArray(); if (all.Length == 0) return false; var main = all.GroupBy(r => r.Chain).OrderByDescending(g => g.Count()).First().ToArray(); float sum = main.Sum(r => r.Between); gpu = sum > 0 ? Math.Min(1, main.Sum(r => r.Gpu) / sum) : 0;
      var cl = clicks.Where(x => (now - x.Key).TotalSeconds < 60).Select(x => x.Value).ToArray(); click = cl.Length >= 3; ms = click ? Mid(cl) : Mid(main.Where(r => r.Lag > 0).Select(r => r.Lag)); return ms > 0; } }
  }
}

// Всё, что есть только в подробном виде
class More {
  public float Ms; public bool Click, Wait; public int Who; public float[] T = new float[0]; // Who: 1 видеокарта, 2 процессор, 3 ограничение кадров, 0 неизвестно
  public static More Sample { get { var t = Enumerable.Range(0, 1440).Select(i => 6.9f + (float)Math.Sin(i * .9) * .5f + (i % 37 == 0 ? 1.4f : 0)).ToArray(); t[420] = 17; t[421] = 12; t[1010] = 23; return new More { Ms = 31, Click = true, Who = 1, T = t }; } }
  static float At(float[] t, double q) { var a = (float[])t.Clone(); Array.Sort(a); return a.Length == 0 ? 0 : a[(int)((a.Length - 1) * q)]; }
  public static float Mid(float[] t) { return At(t, .5); }
  // рывок: кадр вдвое дольше обычного и заметно дольше на глаз
  public static int Jerks(float[] t) { float m = Mid(t), l = Math.Max(2 * m, m + 8); int n = 0; for (int i = 0; i < t.Length; i++) if (t[i] > l && (i == 0 || t[i - 1] <= l)) n++; return n; }
  // видеокарта занята почти весь кадр: дело в ней. Кадры идут ровно, а запас есть: стоит ограничение. Иначе ждём процессор
  public static int Guess(float busy, float? load, float[] t) { if (busy >= .85f || load >= 93) return 1; if (t.Length < 60) return 0; return At(t, .9) < At(t, .1) * 1.2f + .3f ? 3 : 2; }
}
