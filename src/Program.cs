using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D;
using System.Drawing.Imaging; using System.Drawing.Text; using System.IO; using System.Reflection; using System.Linq; using System.Runtime.InteropServices;
using System.Text; using System.Threading; using System.Windows.Forms; using LibreHardwareMonitor.Hardware;

[assembly: System.Reflection.AssemblyTitle(L.App)] [assembly: System.Reflection.AssemblyProduct(L.App)] [assembly: System.Reflection.AssemblyVersion("2.1.0.0")]

static class N {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
  [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
  [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern int MapWindowPoints(IntPtr a, IntPtr b, ref RECT r, int n);
}

enum Lv { Good = 0, Mid = 1, Bad = 2, None = 3 }
class Pt { public DateTime T; public float V; }
class Part {
  public string Key, Title, Model = ""; public float? Up; public float? Temp, Load; public string Detail = "", Detail2 = "";
  public Lv Level = Lv.None; public string Advice = ""; public List<Pt> Hist = new List<Pt>(); public bool HistIsTemp = true;
  public Part Copy() { var p = (Part)MemberwiseClone(); var c = DateTime.Now.AddMinutes(-10); p.Hist = Hist.Where(x => x.T >= c).ToList(); var mx = Key == "net" ? p.Hist : Hist; p.Max = mx.Count > 0 ? mx.Max(x => x.V) : (float?)null; return p; }
  public Lv Main = Lv.None; public float Gb; public float? Used; // Main: оценка только главного числа; Used: сколько диска занято, %
  public float? Core; public float? Max, Fill; // Fill: занятость видеопамяти или износ диска, %
}
class Snap { public Part[] Parts; public Row[] TopCpu, TopRam; public bool Hot; public Lv Level; public string Head, Text; }

class Sensors {
  readonly Computer pc = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsStorageEnabled = true };
  readonly Part cpu = new Part { Key = "cpu", Title = "Процессор" }, gpu = new Part { Key = "gpu", Title = "Видеокарта" }, ram = new Part { Key = "ram", Title = "Память", HistIsTemp = false }, ssd = new Part { Key = "ssd", Title = "Диск" }, net = new Part { Key = "net", Title = "Интернет", HistIsTemp = false };
  readonly Dictionary<string, Queue<Pt>> avg = new Dictionary<string, Queue<Pt>>();
  readonly Dictionary<string, Lv> last = new Dictionary<string, Lv>();
  DateTime slowAt; static string ddr;
  static string Ddr() { if (ddr == null) { ddr = ""; try { using (var q = new System.Management.ManagementObjectSearcher("select SMBIOSMemoryType from Win32_PhysicalMemory")) foreach (var o in q.Get()) { int t = Convert.ToInt32(o["SMBIOSMemoryType"]); ddr = t == 24 ? "DDR3" : t == 26 ? "DDR4" : t == 34 ? "DDR5" : t == 30 ? "LPDDR4" : t == 35 ? "LPDDR5" : ""; } } catch { } } return ddr; }
  readonly Procs procs = new Procs(); readonly NetMon nm = new NetMon();
  // Нужна LibreHardwareMonitorLib 0.9.6 или новее (драйвер PawnIO). Старые версии ставят уязвимый WinRing0.
  public void Open() { if (typeof(Computer).Assembly.GetType("LibreHardwareMonitor.Hardware.Ring0") != null) throw new Exception("Старая библиотека датчиков, не запускаю"); pc.Open(); }
  public void Close() { try { pc.Close(); } catch (Exception e) { Program.Log(e); } }
  // сразу после включения драйвер датчика может опоздать: до трёх раз открываем датчики заново
  public static bool Late(Snap r, int tries, double sec) { return tries < 3 && sec >= 30 * (tries + 1) && !r.Parts[0].Temp.HasValue && Doctor.HasDriver; }
  public void Dump(string f) { Open(); for (int i = 0; i < 3; i++) { foreach (var h in pc.Hardware) h.Update(); Thread.Sleep(1000); } File.WriteAllLines(f, pc.Hardware.SelectMany(h => new[] { "== " + h.HardwareType + " " + h.Name }.Concat(h.Sensors.Select(q => q.SensorType + " | " + q.Name + " | " + q.Value)))); }
  static float? Get(IHardware h, SensorType t, params string[] names) {
    if (h == null) return null;
    foreach (var n in names) { var s = h.Sensors.FirstOrDefault(x => x.SensorType == t && x.Name == n); if (s != null && s.Value.HasValue && !float.IsNaN(s.Value.Value)) return s.Value; }
    return null; }
  float? Avg(string k, float? v, int sec) {
    Queue<Pt> q; if (!avg.TryGetValue(k, out q)) avg[k] = q = new Queue<Pt>();
    var now = DateTime.Now; if (v.HasValue) q.Enqueue(new Pt { T = now, V = v.Value });
    while (q.Count > 0 && (now - q.Peek().T).TotalSeconds > sec) q.Dequeue();
    return q.Count == 0 ? (float?)null : q.Average(x => x.V); }
  // пороги с запасом 2 на возврат, чтобы оценка не мигала
  Lv Judge(string k, float? v, float mid, float bad) {
    if (!v.HasValue) return Lv.None; Lv p; last.TryGetValue(k, out p);
    float m = p >= Lv.Mid ? mid - 2 : mid, b = p == Lv.Bad ? bad - 2 : bad;
    var r = v >= b ? Lv.Bad : v >= m ? Lv.Mid : Lv.Good; last[k] = r; return r; }
  static Lv Worst(params Lv[] a) { var x = a.Where(l => l != Lv.None).ToArray(); return x.Length == 0 ? Lv.None : x.Max(); }
  static void Add(Part p, float? v) { var n = DateTime.Now; if (v.HasValue) p.Hist.Add(new Pt { T = n, V = v.Value }); p.Hist.RemoveAll(x => (n - x.T).TotalMinutes > 60); }
  static string F(float? v, string f, string u) { return v.HasValue ? v.Value.ToString(f) + u : "нет данных"; }
  public static float CpuHot = 88; public const float GpuHot = 85; // отсюда начинается перегрев
  // Ryzen 7000 и 9000 без X3D сами держатся у 95°, новые Core и процессоры ноутбуков у 100°: для них это обычная работа
  public static float Limit(string cpu) { cpu = cpu ?? ""; if (System.Text.RegularExpressions.Regex.IsMatch(cpu, @"X3D")) return 88; return System.Text.RegularExpressions.Regex.IsMatch(cpu, @"Ryzen \d (PRO )?[79]\d{3}|Ryzen AI|\d{4,5}(H|HK|HX|HS|U|P)\b|\d{3}(H|HX|U|V)\b|1[1-4]\d{2}G\d|Ultra \d|i[3579]-1[234]\d{3}") ? 97 : 88; }
  // памяти правда мало: занято от 92% и свободно меньше 3 ГБ. На 64 ГБ те же 92% ничего плохого не значат. gb = 0: объём неизвестен
  public static bool RamFull(float? used, float gb) { return used >= 92 && (gb <= 0 || gb * (100 - used.Value) / 100 < 3); }
  static float? RamLoad(float? used, float? free) { return used >= 80 && free >= 6 ? 77 : used >= 90 && free >= 3 ? 89 : used; }
  // показываем диск, на котором стоит Windows, а не первый попавшийся
  IHardware disk; IHardware Disk() { if (disk != null) return disk; var l = pc.Hardware.Where(h => h.HardwareType == HardwareType.Storage).ToArray(); if (l.Length < 2) return l.FirstOrDefault(); int n = Doctor.WinDisk(); foreach (var h in l) try { dynamic q = h.GetType().GetProperty("Storage").GetValue(h, null); if ((int)q.DriveNumber == n) return disk = h; } catch (Exception e) { Program.Log(e); } return disk = l[0]; }
  public Snap Read() {
    // диск и планки памяти меняются медленно: опрашиваем раз в 5 секунд, чтобы не грузить систему
    bool slow = (DateTime.Now - slowAt).TotalSeconds >= 5; if (slow) slowAt = DateTime.Now;
    foreach (var h in pc.Hardware) try { if (slow || h.HardwareType != HardwareType.Storage && !(h.HardwareType == HardwareType.Memory && h.Name != "Total Memory")) h.Update(); } catch { }
    var c = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
    var g = pc.Hardware.Where(h => h.HardwareType == HardwareType.GpuAmd || h.HardwareType == HardwareType.GpuNvidia || h.HardwareType == HardwareType.GpuIntel).OrderByDescending(h => Get(h, SensorType.SmallData, "GPU Memory Total") ?? 0).FirstOrDefault();
    var m = pc.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Memory && h.Name == "Total Memory");
    var d = Disk();

    cpu.Model = c == null ? "" : c.Name.Replace("AMD ", ""); CpuHot = Limit(cpu.Model); cpu.Temp = Get(c, SensorType.Temperature, "Core (Tctl/Tdie)", "CPU Package"); if (cpu.Temp <= 0) cpu.Temp = null; 
    cpu.Load = Get(c, SensorType.Load, "CPU Total"); cpu.Core = Get(c, SensorType.Load, "CPU Core Max"); Add(cpu, cpu.Temp);
    var clk = c == null ? null : c.Sensors.Where(s => s.SensorType == SensorType.Clock && s.Name.StartsWith("Core #") && !s.Name.Contains("Eff")).Max(s => s.Value);
    cpu.Detail = "Частота: " + F(clk / 1000, "0.0", " ГГц"); var pw = Get(c, SensorType.Power, "Package"); if (pw <= 0) pw = null; cpu.Detail2 = "Расход: " + F(pw, "0", " Вт");
    var ct = Judge("ct", Avg("ct", cpu.Temp, 10), CpuHot - 10, CpuHot); var cl = Avg("cl", cpu.Load, 30) >= 90;

    gpu.Model = g == null ? "" : g.Name.Replace("AMD Radeon ", ""); gpu.Temp = Get(g, SensorType.Temperature, "GPU Core"); gpu.Load = Get(g, SensorType.Load, "GPU Core"); bool intel = g != null && g.HardwareType == HardwareType.GpuIntel;
    if (intel) { gpu.Model = gpu.Model.Replace("Intel(R) ", "").Replace("(R)", "").Replace("(TM)", ""); if (!gpu.Temp.HasValue) gpu.Temp = g.Sensors.Where(q => q.SensorType == SensorType.Temperature && !q.Name.Contains("Memory") && q.Value > 0).Max(q => q.Value); if (!gpu.Load.HasValue) gpu.Load = g.Sensors.Where(q => q.SensorType == SensorType.Load && !q.Name.Contains("Memory")).Max(q => q.Value); } Add(gpu, gpu.Temp);
    float? vu = Get(g, SensorType.SmallData, "GPU Memory Used"), vt = Get(g, SensorType.SmallData, "GPU Memory Total"), fan = Get(g, SensorType.Fan, "GPU Fan"), hs = Get(g, SensorType.Temperature, "GPU Hot Spot"), gm = Get(g, SensorType.Temperature, "GPU Memory");
    gpu.Detail = "Видеопамять " + F(vu / 1024, "0.0", "") + " из " + F(vt / 1024, "0", " ГБ"); if (intel && !vt.HasValue) gpu.Detail = "Видеопамять берётся из обычной"; gpu.Detail2 = intel && !fan.HasValue ? "" : fan == 0 ? "Вентиляторы стоят" : "Вентиляторы " + F(fan, "0", " об/мин");
    var gt = Worst(Judge("gt", Avg("gt", gpu.Temp, 10), 75, GpuHot), Judge("hs", Avg("hs", hs, 10), 92, 102), Judge("gm", Avg("gm", gm, 10), 94, 102));
    gpu.Fill = vt > 0 ? 100 * vu / vt : null; var vf = vt > 0 && Avg("vu", vu, 10) / vt >= 0.95f;

    float? used = Get(m, SensorType.Data, "Memory Used"), free = Get(m, SensorType.Data, "Memory Available"); ram.Load = Get(m, SensorType.Load, "Memory"); Add(ram, ram.Load);
    ram.Model = Ddr(); ram.Detail = "Занято " + F(used, "0.0", "") + " из " + F(used + free, "0", " ГБ"); 
    ram.Temp = pc.Hardware.Where(h => h.HardwareType == HardwareType.Memory).SelectMany(h => h.Sensors).Where(q => q.SensorType == SensorType.Temperature && q.Name.StartsWith("DIMM") && q.Value > 0).Max(q => q.Value);
    ram.Detail2 = "Температура " + F(ram.Temp, "0", "°"); var rt = Judge("rt", Avg("rt", ram.Temp, 10), 60, 75);
    ram.Gb = used + free ?? 0; var rl = Judge("rl", Avg("rl", RamLoad(ram.Load, free), 10), 80, 92);

    ssd.Model = d == null ? "" : d.Name.StartsWith("KINGSTON SKC3000") ? "Kingston KC3000" : d.Name; ssd.Temp = Get(d, SensorType.Temperature, "Temperature", "Temperature 1", "Composite Temperature"); ssd.Load = Get(d, SensorType.Load, "Total Activity"); Add(ssd, ssd.Temp);
    double fr = 100; try { var di = new DriveInfo(Environment.SystemDirectory.Substring(0, 1)); fr = 100.0 * di.AvailableFreeSpace / di.TotalSize; ssd.Used = (float)(100 - fr); ssd.Detail = "Свободно " + (di.AvailableFreeSpace / 1073741824.0).ToString("0") + " из " + (di.TotalSize / 1073741824.0).ToString("0") + " ГБ"; } catch { }
    var wear = Get(d, SensorType.Level, "Percentage Used"); ssd.Fill = wear; ssd.Detail2 = "Износ " + F(wear, "0", "%");
    var dt = Judge("dt", Avg("dt", ssd.Temp, 10), 62, 72); var df = fr < 7 ? Lv.Bad : fr < 15 ? Lv.Mid : Lv.Good; var dw = wear >= 90 ? Lv.Bad : wear >= 80 ? Lv.Mid : Lv.Good;

    if (cl || rl >= Lv.Mid && rl != Lv.None || Cfg.Show["top"] || SettingsForm.Live || Overlay.Spy) try { procs.Sample(); } catch (Exception e) { Program.Log(e); }
    string topCpu = procs.Cpu.Length > 0 ? procs.Cpu[0].Name : null, topRam = procs.Ram.Length > 0 ? procs.Ram[0].Name : null; string who = topCpu == null ? "" : " Больше всего грузит " + topCpu + ".", eats = topRam == null ? "" : " Больше всего: " + topRam + ".";
    cpu.Main = ct; gpu.Main = gt; ram.Main = rl; ssd.Main = dt; cpu.Level = Worst(ct, cl ? Lv.Mid : ct); cpu.Advice = ct == Lv.Bad ? "Процессор перегрет. Закрой тяжёлые программы и проверь кулер." : cl ? "Процессор загружен полностью." + who : ct == Lv.Mid ? "Процессор тёплый, под нагрузкой это допустимо." : "";
    gpu.Level = Worst(gt, vf ? Lv.Mid : gt); gpu.Advice = gt == Lv.Bad ? "Видеокарта перегрета. Снизь графику в игре или прибавь обороты вентиляторов." : vf ? "Видеопамять почти заполнена. Снизь качество текстур." : gt == Lv.Mid ? "Видеокарта тёплая, под нагрузкой это допустимо." : "";
    ram.Level = Worst(rl, rt); ram.Advice = rt == Lv.Bad && rl != Lv.Bad ? "Память перегрета. Проверь обдув корпуса." : rl == Lv.Bad ? "Память почти закончилась. Закрой лишнее." + eats : rl == Lv.Mid ? "Памяти остаётся немного." + eats : rt == Lv.Mid ? "Память тёплая, под нагрузкой это допустимо." : "";
    ssd.Level = Worst(dt, df, dw); ssd.Advice = dt == Lv.Bad ? "Диск перегрет. Останови копирование и дай ему остыть." : df == Lv.Bad ? "На диске почти нет места. Удали ненужное." : dw == Lv.Bad ? "Диск сильно изношен. Сделай копию важных файлов." : dt == Lv.Mid ? "Диск тёплый, под нагрузкой это допустимо." : df == Lv.Mid ? "На диске мало места, пора почистить." : dw == Lv.Mid ? "Диск заметно изношен, держи копию важного." : "";
    if (!cpu.Temp.HasValue) { cpu.Level = Lv.None; if (!cl) cpu.Advice = Worst(gpu.Level, ram.Level, ssd.Level) == Lv.Good ? "Температура процессора пока недоступна, остальное в норме." : "Температура процессора пока недоступна."; }
    if (Cfg.Show["net"] || SettingsForm.Live || Overlay.Live) {
      try { nm.Sample(); } catch (Exception e) { Program.Log(e); }
      net.Model = nm.Name; net.Temp = nm.Dead ? null : nm.Ms; net.Load = nm.Down; net.Up = nm.Up; Add(net, nm.Down); int lost = nm.Lost; var pl = Judge("ping", net.Temp, 80, 200);
      net.Detail = "Пинг"; net.Detail2 = nm.Dead ? "ответа нет" : lost > 0 ? "потери " + lost + "%" : net.Temp.HasValue ? "без потерь" : "измеряю";
      net.Main = nm.Dead ? Lv.None : pl; net.Level = !nm.Link || nm.Dead ? Lv.Bad : Worst(pl, lost >= 25 ? Lv.Mid : pl);
      net.Advice = !nm.Link ? "Сеть не подключена. Проверь кабель или Wi-Fi." : nm.Dead ? "Интернет не отвечает. Проверь роутер." : pl == Lv.Bad ? "Пинг очень высокий, в играх будут задержки." : lost >= 25 ? "Интернет теряет часть данных." : pl == Lv.Mid ? "Пинг повышен, в играх может быть заметно." : "";
    } else net.Advice = "";
    var parts = new List<Part> { cpu.Copy(), gpu.Copy(), ram.Copy(), ssd.Copy() }; if (Cfg.Show["net"] || SettingsForm.Live || Overlay.Live) parts.Add(net.Copy());
    var res = Sum(parts.ToArray()); res.TopCpu = procs.Cpu; res.TopRam = procs.Ram; res.Hot = ct == Lv.Bad || gt == Lv.Bad || rt == Lv.Bad || dt == Lv.Bad; return res;
  }
  public static Snap Sum(Part[] ps) {
    var l = Worst(ps.Select(p => p.Level).ToArray()); var t = ps.Where(p => p.Advice != "").OrderByDescending(p => p.Level == Lv.None ? -1 : (int)p.Level).Select(p => p.Advice).Take(2).ToArray();
    return new Snap { Parts = ps, Level = l, Head = l == Lv.Good ? "Всё хорошо" : l == Lv.Mid ? "Обрати внимание" : l == Lv.Bad ? "Плохо" : "Нет данных", Text = t.Length > 0 ? string.Join("\n", t) : l == Lv.None ? "Датчики пока не отвечают, подожди немного." : "Компьютер не перегревается, запас есть. Делать ничего не нужно." }; }
}

// Окно только под панели: лежит между обоями и значками, сами обои не меняет.
class Wall : NativeWindow, IDisposable {
  public readonly Screen Scr; public Snap S; readonly float k; readonly Rectangle R; public IntPtr Host;
  public Wall(Screen s) {
    Scr = s; float b = s.Bounds.Height / 1440f; var wa = s.WorkingArea; int mx = (int)(46 * b), my = (int)(36 * b); k = Draw.Zoom(s.Bounds.Height) * Cfg.Scale / 100f;
    k = Math.Min(k, Math.Min((wa.Height - 2f * my) / Draw.Height, (wa.Width - 2f * mx) / Draw.W0)); int w = (int)Math.Ceiling(Draw.W0 * k), h = (int)Math.Ceiling(Draw.Height * k);
    R = new Rectangle(wa.X + mx + (wa.Width - 2 * mx - w) * Cfg.PosX / 100, wa.Y + my + (wa.Height - 2 * my - h) * Cfg.PosY / 100, w, h); }
  public void Dispose() { if (Handle != IntPtr.Zero) DestroyHandle(); if (bg != null) bg.Dispose(); if (cur != null) cur.Dispose(); bg = cur = null; }
  // Под панелями рисуем тот же кусок обоев, поэтому окно непрозрачное, а выглядит прозрачным.
  Bitmap bg, cur;
  public void LoadBg() {
    using (var f = Desk.Shot(Scr.Bounds)) using (var sm = Desk.Small(f)) { if (Cfg.Auto && Scr.Primary) Cfg.Accent = Desk.Main(sm); int ox = R.X - Scr.Bounds.X, oy = R.Y - Scr.Bounds.Y; var n = f.Clone(new Rectangle(ox, oy, R.Width, R.Height), PixelFormat.Format32bppPArgb);
      using (var g = Graphics.FromImage(n)) { g.ScaleTransform(k, k); float sx = (float)sm.Width / f.Width, sy = (float)sm.Height / f.Height; Draw.Panels(g, sm, r => new RectangleF((ox + r.X * k) * sx, (oy + r.Y * k) * sy, r.Width * k * sx, r.Height * k * sy)); } if (bg != null) bg.Dispose(); bg = n; } }
  public void Update(Snap s) {
    S = s; if (bg == null) LoadBg(); if (cur == null) cur = new Bitmap(R.Width, R.Height, PixelFormat.Format32bppPArgb);
    using (var g = Graphics.FromImage(cur)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(bg, new Rectangle(0, 0, R.Width, R.Height), 0, 0, R.Width, R.Height, GraphicsUnit.Pixel); g.CompositingMode = CompositingMode.SourceOver; g.ScaleTransform(k, k); Draw.All(g, s); }
    Blit(); }
  void Blit() { if (cur != null) using (var g = Graphics.FromHwnd(Handle)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(cur, new Rectangle(0, 0, R.Width, R.Height), 0, 0, R.Width, R.Height, GraphicsUnit.Pixel); } }
  protected override void WndProc(ref Message m) { if (m.Msg == 0x14) { m.Result = (IntPtr)1; return; } base.WndProc(ref m); if (m.Msg == 0xF) Blit(); }
  public bool Attach() {
    var pm = N.FindWindow("Progman", null); if (pm == IntPtr.Zero) return false; IntPtr r; N.SendMessageTimeout(pm, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out r);
    var def = N.FindWindowEx(pm, IntPtr.Zero, "SHELLDLL_DefView", null); IntPtr parent, after;
    bool raised = (N.GetWindowLong(pm, -20) & 0x200000) != 0 && def != IntPtr.Zero;
    if (raised) { parent = pm; after = def; }
    else { IntPtr ww = IntPtr.Zero; bool icons = false; N.EnumWindows((t, l) => { if (N.FindWindowEx(t, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) { icons = true; ww = N.FindWindowEx(IntPtr.Zero, t, "WorkerW", null); } return true; }, IntPtr.Zero); if (!icons) return false; /* сразу после включения рабочий стол ещё не готов: попробуем позже */ parent = ww != IntPtr.Zero ? ww : pm; after = IntPtr.Zero; }
    var q = new N.RECT { L = R.Left, T = R.Top, R = R.Right, B = R.Bottom }; N.MapWindowPoints(IntPtr.Zero, parent, ref q, 2);
    // сразу дочернее окно рабочего стола: если переносить готовое, Windows 11 его не показывает
    CreateHandle(new CreateParams { Parent = parent, Style = 0x40000000 | 0x04000000, ExStyle = 0x80000 | 0x08000000, X = q.L, Y = q.T, Width = R.Width, Height = R.Height });
    N.SetLayeredWindowAttributes(Handle, 0, 255, 2); N.SetWindowPos(Handle, after, q.L, q.T, R.Width, R.Height, 0x10 | 0x40); Host = def != IntPtr.Zero ? def : parent; Update(S); return true; }
}

class App : ApplicationContext {
  readonly List<Wall> walls = new List<Wall>(); readonly System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer { Interval = 1000 }; readonly NotifyIcon tray;
  volatile Snap snap; volatile bool covered, stop; string wp = Desk.Stamp(); int wt; string lay; int bad;
  public App() {
    menu.Items.Add("", null, (s, e) => OpenSettings()); menu.Items.Add("", null, (s, e) => { OpenSettings(); sf.Show("Проверка", "Проверка ПК"); }); menu.Items.Add("", null, (s, e) => Hide(!off)); menu.Items.Add("", null, (s, e) => Quit()); tray = new NotifyIcon { Icon = Program.Ico, ContextMenuStrip = menu, Visible = true }; Names(); tray.DoubleClick += (s, e) => OpenSettings(); tray.BalloonTipClicked += (s, e) => { if (goTip == null) return; OpenSettings(); var q = goTip.Split('/'); sf.Show(q[0], q[1]); }; var mine = Upd.Mine.ToString(); if (Cfg.Ver != "" && Cfg.Ver != mine) hello = true; if (Cfg.Ver != mine) { Cfg.Ver = mine; Cfg.Save(); }
    Games.Done = g => played = g; Fps.Kill(); GamePing.Kill(); Lag.Kill(); over = new Overlay(); keys = new Hot { Press = i => { if (i == Hot.Open) OpenSettings(); else if (i == Hot.Cards) Hide(!off); else if (i > Hot.Cards) { OpenSettings(); if (i == Hot.Check) sf.Show("Проверка", "Проверка ПК"); else sf.Show("Состояние", i == Hot.Who ? "Что грузит ПК" : "Скорость"); } else { over.Press(i); Over(); if (sf != null) sf.OverChanged(); } } }; Over(); new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start(); Build(); tm.Tick += (s, e) => { try { Tick(); } catch (Exception x) { Program.Log(x); } }; tm.Start(); }
  readonly ContextMenuStrip menu = new ContextMenuStrip { Renderer = new DarkMenu(), Font = new Font("Segoe UI", 10f) };
  void Names() { menu.Items[0].Text = L.T("Открыть"); menu.Items[1].Text = L.T("Проверить компьютер"); menu.Items[2].Text = L.T(off ? "Показать карточки" : "Спрятать карточки"); menu.Items[3].Text = L.T("Закрыть программу"); Say(); }
  // подсказка у часов: температуры видно, даже когда обои закрыты окнами. Windows принимает не больше 63 знаков
  void Say() { var s = snap; Func<string, string> t = k => { var p = s.Parts.FirstOrDefault(z => z.Key == k); return p != null && p.Temp.HasValue ? p.Temp.Value.ToString("0") + "°" : "нет данных"; }; var x = L.T(s == null ? L.App + ": состояние ПК" : L.App + ": процессор " + t("cpu") + ", видеокарта " + t("gpu")); if (x.Length > 63) x = x.Substring(0, 62) + "…"; if (tray.Text != x) tray.Text = x; }
  Overlay over; Hot keys; void Over() { keys.Sync(over.Tick(snap)); }
  bool off; void Hide(bool v) { off = v; Names(); Build(); } // спрятать карточки до следующего запуска или пока не вернут
  // сменили язык: окно открываем заново на том же месте, карточки перерисуются сами
  void Relang() { Names(); var at = sf.Location; sf.Close(); OpenSettings(); sf.Location = at; sf.Show("Программа", "Настройки"); foreach (var w in walls) w.Update(snap); }
  // раз в день узнаём, вышла ли новая версия; о каждой говорим один раз
  bool hello; string goTip; DateTime askAt = DateTime.Now.AddSeconds(40); volatile bool asked;
  void Tip(int ms, string head, string text, ToolTipIcon ic, string go = null) { goTip = go; tray.ShowBalloonTip(ms, L.T(head), L.T(text), ic); }
  void News() {
    if (hello) { hello = false; Tip(8000, "Программа обновлена", "Теперь стоит версия " + SettingsForm.Ver + ".", ToolTipIcon.None, "Программа/О программе"); }
    if (DateTime.Now >= askAt) { askAt = DateTime.Now.AddHours(24); new Thread(() => { Upd.Tidy(); if (!Cfg.Upd) return; if (!Upd.Ask()) askAt = DateTime.Now.AddHours(3); asked = true; }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start(); }
    if (!asked) return; asked = false; if (sf != null) sf.UpdChanged(); var n = Upd.New; if (n != null && Cfg.UpdSeen != n.Name) { Cfg.UpdSeen = n.Name; Cfg.Save(); Tip(10000, "Вышла " + L.App + " " + n.Name, "Нажми сюда, чтобы обновить программу.", ToolTipIcon.None, "Программа/О программе"); } }
  SettingsForm sf; DateTime warned; bool wasHot;
  // окно должно выйти вперёд, даже если открыта другая программа
  static void Front(Form f) { if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal; f.TopMost = true; f.TopMost = false; f.Activate(); }
  void OpenSettings() { if (sf != null) { Front(sf); return; } sf = new SettingsForm(Build, () => snap, Quit) { Over = Over }; sf.Relang = Relang; sf.FormClosed += (s, e) => sf = null; sf.Show(); Front(sf); }
  readonly Procs names = new Procs(); volatile Games.G played;
  // программа впереди на весь экран: для отчётов об играх. Саму игру не открываем и не меняем.
  string Full(out string nice) { nice = null; var f = N.GetForegroundWindow(); N.RECT r; if (f == IntPtr.Zero || !N.GetWindowRect(f, out r)) return null; var c = new StringBuilder(64); N.GetClassName(f, c, 64); if (c.ToString() == "Progman" || c.ToString() == "WorkerW") return null; var b = Screen.FromHandle(f).Bounds; if (r.L > b.Left || r.T > b.Top || r.R < b.Right || r.B < b.Bottom) return null; int pid; N.GetWindowThreadProcessId(f, out pid); try { using (var p = Process.GetProcessById(pid)) { nice = names.Nice(p.ProcessName + ".exe", pid); return p.ProcessName; } } catch { return null; } }
  static string Lay() { return string.Join(";", Screen.AllScreens.Select(s => s.Bounds.ToString())); }
  void Loop() { Sensors s = null; int tries = 0; var open = DateTime.Now; while (!stop) { try { if (s == null) { var n = new Sensors(); n.Open(); s = n; open = DateTime.Now; } var r = s.Read(); snap = r; if (Sensors.Late(r, tries, (DateTime.Now - open).TotalSeconds)) { tries++; var q = s; s = null; q.Close(); } Hist.Feed(r, DateTime.UtcNow); string nice, exe = Full(out nice); Games.Feed(r, exe, nice, DateTime.Now); } catch (Exception e) { Program.Log(e); Thread.Sleep(5000); } for (int i = 0; i < (covered && !Overlay.Live ? 5 : 1) && !stop; i++) { Thread.Sleep(1000); if (!covered || Overlay.Live) break; } } }
  void Build() { foreach (var w in walls) try { w.Dispose(); } catch { } walls.Clear(); lay = Lay(); if (off) return; foreach (var s in Screen.AllScreens) { var w = new Wall(s) { S = snap }; if (!w.Attach()) { w.Dispose(); continue; } walls.Add(w); } }
  static bool Hidden(Screen s) { var f = N.GetForegroundWindow(); if (f == IntPtr.Zero) return false; var b = new StringBuilder(64); N.GetClassName(f, b, 64); var c = b.ToString(); if (c == "Progman" || c == "WorkerW") return false; N.RECT r; if (!N.GetWindowRect(f, out r)) return false; var a = s.WorkingArea; return r.L <= a.Left && r.T <= a.Top && r.R >= a.Right && r.B >= a.Bottom; }
  void Tick() {
    if (Program.ExitAsk.WaitOne(0)) { Quit(); return; } if (Program.OpenAsk.WaitOne(0)) OpenSettings(); try { Over(); } catch (Exception x) { Program.Log(x); } News(); if (Overlay.Live) Share.Overlay(); Share.Beat(() => snap); Coach.Beat(() => snap);
    var pg = played; if (pg != null) { played = null; if (sf != null) sf.GameDone(); if (Cfg.Report) Tip(8000, pg.Name + ": отчёт готов", pg.Secs > 0 ? "Рывков: " + pg.Jerks + ". " + Why.Say(pg) : "Процессор до " + Hist.D(pg.Cpu) + ", видеокарта до " + Hist.D(pg.Gpu) + ". " + Games.Say(pg), ToolTipIcon.None, "Состояние/Игры"); }
    var sn = snap; if (sn != null) { if (sn.Hot && !wasHot && Cfg.Notify && (DateTime.Now - warned).TotalMinutes > 10) { warned = DateTime.Now; Tip(8000, "Перегрев", sn.Text, ToolTipIcon.Warning); } wasHot = sn.Hot; } if (wt % 3 == 0) Say(); if (off) { wt++; covered = sf == null; return; }
    bool lost = walls.Count == 0 || walls.Any(w => !N.IsWindow(w.Handle) || !N.IsWindow(w.Host));
    if (lost || lay != Lay()) { if (++bad >= 3) { bad = 0; Build(); } return; } bad = 0;
    if (++wt % 5 == 0) { var p = Desk.Stamp(); if (p != wp) { wp = p; if (sf != null) sf.WallChanged(); foreach (var w in walls) { w.LoadBg(); w.Update(snap); } } }
    var hid = walls.Select(w => Hidden(w.Scr)).ToArray(); covered = hid.All(h => h); for (int i = 0; i < walls.Count; i++) if (!hid[i] && walls[i].S != snap) walls[i].Update(snap); }
  void Quit() { stop = true; tm.Stop(); tray.Visible = false; keys.Close(); over.Close(); if (sf != null) sf.Close(); foreach (var w in walls) w.Dispose(); ExitThread(); }
}

static class Program {
  public static readonly Icon Ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  public const string Task = L.App;
  public static readonly string Data = Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LiveWallpaper")).FullName;
  public static string LogText { get { try { return File.Exists(LogF) ? File.ReadAllText(LogF) : ""; } catch { return ""; } } }
  static readonly string LogF = Path.Combine(Data, "log.txt");
  public static void Log(Exception e) { try { if (File.Exists(LogF) && new FileInfo(LogF).Length > 200000) File.Delete(LogF); File.AppendAllText(LogF, DateTime.Now + " " + e + "\r\n"); } catch { } }
  public static EventWaitHandle OpenAsk, ExitAsk;
  [STAThread] static void Main(string[] a) {
    // Датчику процессора нужны права администратора. Установщик создаёт задание, через него программа стартует с ними без вопросов.
    if (a.Length == 0 && !new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)) for (int i = 0; i < (Stopwatch.GetTimestamp() / Stopwatch.Frequency < 300 ? 5 : 1); i++) try { if (i > 0) Thread.Sleep(3000); using (var t = Process.Start(new ProcessStartInfo("schtasks.exe", "/run /tn \"" + Task + "\"") { UseShellExecute = false, CreateNoWindow = true })) { if (!t.WaitForExit(20000)) { t.Kill(); continue; } if (t.ExitCode == 0) return; } } catch { }
    try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
    Cfg.Load(); var la = a.FirstOrDefault(z => z.StartsWith("lang=")); a = a.Where(z => z != la).ToArray(); L.Set(la != null ? la.Substring(5) : Cfg.Lang); OpenAsk = new EventWaitHandle(false, EventResetMode.AutoReset, "PcLiveWallpaperSettings"); ExitAsk = new EventWaitHandle(false, EventResetMode.AutoReset, "PcLiveWallpaperExit");
    if (a.Length >= 4 && a[0].StartsWith("--ui")) { // снимки окон на чужих обоях: --ui папка картинка расположение
      GlassForm.Zoom = 1; Desk.TestFile = a[2]; Desk.TestPos = int.Parse(a[3]); Cfg.Auto = true; Doctor.Example = a[0] == "--uiexample"; if (Doctor.Example) { Cfg.OvReset(); Cfg.Small = true; } Render(a[1] + "-cards.png", a[0] == "--ui"); // --uilive: с настоящими датчиками
      SettingsForm.Shots(demoS, a[1]); SettingsForm.SelfTest(demoS, a[1] + "-test.txt"); GlassForm.Test(new ColorPick(Cfg.Accent) { Icon = Ico }, a[1] + "-color.png"); File.WriteAllLines(a[1] + "-miss.txt", L.Miss.ToArray()); File.WriteAllLines(a[1] + "-tight.txt", Draw.Tight.ToArray()); if (a.Length > 4) { var f = new SettingsForm(() => { }, () => demoS, null); GlassForm.Test(f, a[1] + "-before.png", true); var s0 = Desk.Stamp(); Desk.TestFile = a[4]; File.WriteAllText(a[1] + "-changed.txt", (s0 != Desk.Stamp()).ToString()); f.WallChanged(); GlassForm.Test(f, a[1] + "-after.png"); } Environment.Exit(0); }
    if (a.Length >= 2 && a[0] == "--render") { Render(a[1], a.Length > 2); return; }
    if (a.Length == 2 && a[0] == "--advice") { Advice.Try(a[1]); return; }
    if (a.Length == 2 && a[0] == "--dump") { new Sensors().Dump(a[1]); return; }
    bool ok; using (var mx = new Mutex(true, "PcLiveWallpaper", out ok)) { if (!ok) { N.AllowSetForegroundWindow(-1); OpenAsk.Set(); return; } // повторный запуск открывает настройки
      Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += (s, e) => Log(e.Exception); Application.EnableVisualStyles(); Application.Run(new App()); } }
  static Snap demoS;
  static void Render(string f, bool demo) { // картинка для проверки вида; demo = выдуманные плохие значения
    if (!demo) { Snap s = null; var x = new Sensors(); x.Open(); for (int i = 0; i < 8; i++) { s = x.Read(); Thread.Sleep(1000); } demoS = s; } else demoS = Fake(Lv.Bad); bool was = Cfg.Small; Pic(demoS, f); Cfg.Small = !was; Pic(demoS, f.Replace(".png", "-other.png")); Cfg.Small = was; }
  // выдуманный компьютер: Good всё хорошо, Mid одна мелочь, Bad всё плохо, None датчики молчат
  public static Snap Fake(Lv v) {
    var r = new Random(1); bool b = v == Lv.Bad, no = v == Lv.None; Func<string, string, string, float?, float?, Lv, Lv, string, string, string, Part> mk = (key, t, m, tp, ld, l, mn, ad, d1, d2) => { var p = new Part { Key = key, Title = t, Model = m, Temp = no ? null : tp, Load = no ? null : ld, Level = no ? Lv.None : l, Main = no ? Lv.None : mn, Advice = no ? "" : ad, HistIsTemp = key != "ram" && key != "net", Detail = d1, Detail2 = d2 }; if (!no) for (int i = 600; i >= 0; i--) p.Hist.Add(new Pt { T = DateTime.Now.AddSeconds(-i), V = (float)((tp ?? ld) - i / 20.0 + r.NextDouble() * 4) }); return p.Copy(); };
    var disk = mk("ssd", "Диск", "Kingston KC3000", 45, 1, v == Lv.Mid ? Lv.Mid : Lv.Good, Lv.Good, v == Lv.Mid ? "На диске мало места, пора почистить." : "", v == Lv.Mid ? "Свободно 93 из 926 ГБ" : "Свободно 277 из 926 ГБ", "Износ 8%"); if (!no) disk.Used = v == Lv.Mid ? 90 : 70; var net = mk("net", "Интернет", "кабель, трафик сейчас", b ? 148 : 24, b ? 940 : 3.4f, b ? Lv.Mid : Lv.Good, b ? Lv.Mid : Lv.Good, b ? "Пинг повышен, в играх может быть заметно." : "", "Пинг", no ? "измеряю" : "без потерь"); if (!no) net.Up = b ? 12 : .3f;
    var s = Sensors.Sum(new[] { mk("cpu", "Процессор", "Ryzen 5 7500F", b ? 91 : 58, b ? 100 : 22, b ? Lv.Bad : Lv.Good, b ? Lv.Bad : Lv.Good, b ? "Процессор перегрет. Закрой тяжёлые программы и проверь кулер." : "", no ? "Частота: нет данных" : "Частота: 4,9 ГГц", no ? "Расход: нет данных" : "Расход: 88 Вт"), mk("gpu", "Видеокарта", "RX 9070 XT", b ? 77 : 54, b ? 99 : 30, b ? Lv.Mid : Lv.Good, b ? Lv.Mid : Lv.Good, b ? "Видеокарта тёплая, под нагрузкой это допустимо." : "", b ? "Видеопамять 15,6 из 16 ГБ" : "Видеопамять 2,5 из 16 ГБ", "Вентиляторы 1900 об/мин"), mk("ram", "Память", "DDR5", null, b ? 94 : 26, b ? Lv.Bad : Lv.Good, b ? Lv.Bad : Lv.Good, b ? "Память почти закончилась. Закрой лишнее. Больше всего занимает браузер." : "", b ? "Занято 30 из 32 ГБ" : "Занято 8,2 из 32 ГБ", "Температура 40°"), disk, net });
    if (!no) { s.TopCpu = new[] { new Row { Name = b ? "Очень длинное название программы для проверки" : "Google Chrome", V = b ? 88 : 4.2f }, new Row { Name = "OBS Studio", V = 3.1f }, new Row { Name = "Discord", V = .3f } }; s.TopRam = new[] { new Row { Name = "Google Chrome", V = 9.4f }, new Row { Name = "OBS Studio", V = 1.1f }, new Row { Name = "Discord", V = .4f } }; } return s; }
  public static void Pic(Snap s, string f, float k = 1) {
    var sr = new Rectangle(0, 0, 2560, 1440); int ox = 2514 - (int)(Draw.W0 * k); using (var b = Desk.Shot(sr)) using (var sm = Desk.Small(b)) using (var g = Graphics.FromImage(b)) { if (Cfg.Auto) Cfg.Accent = Desk.Main(sm); var st = g.Save(); g.TranslateTransform(ox, 36); g.ScaleTransform(k, k); Draw.Panels(g, sm, r => new RectangleF((ox + r.X * k) * sm.Width / 2560, (36 + r.Y * k) * sm.Height / 1440, r.Width * k * sm.Width / 2560, r.Height * k * sm.Height / 1440)); Draw.All(g, s); g.Restore(st); using (var c = b.Clone(new Rectangle(1660, 0, 900, 1440), PixelFormat.Format24bppRgb)) c.Save(f); } }
}
