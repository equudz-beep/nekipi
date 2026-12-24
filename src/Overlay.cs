using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Drawing.Text; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;

// Клавиши, которые работают везде, даже в игре. Меняются на странице «Клавиши».
class Hot : NativeWindow {
  [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint k); [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
  public const int Show = 0, View = 1, Corner = 2, Size = 3, Open = 4, Cards = 5, Check = 6, Who = 7, Speed = 8, Count = 9;
  public static readonly string[] Id = { "key_overlay", "key_view", "key_corner", "key_size", "key_open", "key_cards", "key_check", "key_who", "key_speed" };
  public static readonly string[] Names = { "Показать или спрятать оверлей", "Сменить вид оверлея", "Переставить оверлей в другой угол", "Сменить размер оверлея", "Открыть NEKIPI", "Спрятать или показать карточки", "Проверить компьютер", "Посмотреть, кто грузит ПК", "Открыть проверку скорости" };
  public static readonly Keys[] Def = { Keys.Control | Keys.Shift | Keys.F9, Keys.Control | Keys.Shift | Keys.F10, Keys.Control | Keys.Shift | Keys.F11, Keys.None, Keys.Control | Keys.Shift | Keys.F12, Keys.None, Keys.None, Keys.None, Keys.None }; // None: клавиша не назначена
  public static bool Over(int i) { return i == View || i == Corner || i == Size; }
  readonly Keys[] on = new Keys[Count]; public Action<int> Press; public static bool Pause; // Pause: человек сейчас выбирает новую клавишу
  public Hot() { CreateHandle(new CreateParams { Parent = (IntPtr)(-3) }); me = this; }
  static uint Mod(Keys k) { return 0x4000u | ((k & Keys.Alt) != 0 ? 1u : 0) | ((k & Keys.Control) != 0 ? 2u : 0) | ((k & Keys.Shift) != 0 ? 4u : 0); }
  // занять нужные клавиши и отпустить лишние; смена вида и угла занята, только пока оверлей на экране
  public void Sync(bool overlay) { for (int i = 0; i < Count; i++) { var want = Pause || i == Show && Cfg.OvMode == 2 || Over(i) && !overlay ? Keys.None : Cfg.Key[i]; if (on[i] == want) continue; if (on[i] != Keys.None) UnregisterHotKey(Handle, i); on[i] = want != Keys.None && RegisterHotKey(Handle, i, Mod(want), (uint)(want & Keys.KeyCode)) ? want : Keys.None; } }
  public bool Mine(Keys k) { return on.Contains(k); }
  static Hot me; // занято ли сочетание кем-то другим
  public static bool Busy(Keys k) { return k != Keys.None && (me == null || !me.Mine(k)) && !Free(k); }
  public static bool Free(Keys k) { if (!RegisterHotKey(IntPtr.Zero, 77, Mod(k), (uint)(k & Keys.KeyCode))) return false; UnregisterHotKey(IntPtr.Zero, 77); return true; }
  protected override void WndProc(ref Message m) { if (m.Msg == 0x312 && Press != null) { int i = (int)m.WParam; if (i >= 0 && i < Count && on[i] != Keys.None) Press(i); return; } base.WndProc(ref m); }
  public void Close() { for (int i = 0; i < Count; i++) if (on[i] != Keys.None) UnregisterHotKey(Handle, i); DestroyHandle(); }
  static bool F(Keys c) { return c >= Keys.F1 && c <= Keys.F24; } static bool Abc(Keys c) { return c >= Keys.A && c <= Keys.Z || c >= Keys.D0 && c <= Keys.D9 || c >= Keys.NumPad0 && c <= Keys.NumPad9; }
  static readonly Dictionary<Keys, string> nm = new Dictionary<Keys, string> { { Keys.Home, "Home" }, { Keys.End, "End" }, { Keys.Insert, "Insert" }, { Keys.PageUp, "Page Up" }, { Keys.PageDown, "Page Down" }, { Keys.Pause, "Pause" }, { Keys.Oemtilde, "~" }, { Keys.Up, "↑" }, { Keys.Down, "↓" }, { Keys.Left, "←" }, { Keys.Right, "→" } };
  public static bool IsMod(Keys k) { var c = k & Keys.KeyCode; return c == Keys.ControlKey || c == Keys.ShiftKey || c == Keys.Menu || c == Keys.LWin || c == Keys.RWin || c == Keys.None; }
  // одиночные Ctrl+C и похожие не берём, иначе они перестанут работать в других программах
  public static bool Good(Keys k) { var c = k & Keys.KeyCode; int n = ((k & Keys.Control) != 0 ? 1 : 0) + ((k & Keys.Alt) != 0 ? 1 : 0) + ((k & Keys.Shift) != 0 ? 1 : 0); if (k == (Keys.Alt | Keys.F4) || (k & (Keys.Control | Keys.Alt)) == 0) return false; return F(c) ? n > 0 : (Abc(c) || nm.ContainsKey(c)) && n > 1; }
  public static string Say(Keys k) { if (k == Keys.None) return "Не назначена"; var c = k & Keys.KeyCode; string s; if (!nm.TryGetValue(c, out s)) s = c >= Keys.D0 && c <= Keys.D9 ? ((char)c).ToString() : c >= Keys.NumPad0 && c <= Keys.NumPad9 ? "Num " + (c - Keys.NumPad0) : c.ToString(); return ((k & Keys.Control) != 0 ? "Ctrl + " : "") + ((k & Keys.Alt) != 0 ? "Alt + " : "") + ((k & Keys.Shift) != 0 ? "Shift + " : "") + s; }
}

// Плашка поверх игры: отдельное окно Windows, сквозь которое проходят клики. В игру не вмешивается.
class Overlay : NativeWindow {
  [StructLayout(LayoutKind.Sequential)] struct Pnt { public int X, Y; public Pnt(int x, int y) { X = x; Y = y; } }
  [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Bl { public byte Op, Fl, A, Fmt; }
  [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr d, ref Pnt at, ref Pnt size, IntPtr src, ref Pnt from, int key, ref Bl b, int fl);
  [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
  public static Overlay Cur; public static volatile bool Live; // Live: оверлей на экране, датчики читаем каждую секунду
  readonly Fps fps = new Fps(); readonly GamePing gp = new GamePing(); bool forced; int hidden, last, pid; DateTime until, came; bool hint; Rectangle at;
  public Overlay() { CreateHandle(new CreateParams { Style = unchecked((int)0x80000000), ExStyle = 0x80000 | 0x20 | 0x8 | 0x80 | 0x08000000 }); Cur = this; }
  // игра впереди на весь экран; браузеры, проигрыватели и рабочий стол не считаем
  readonly Dictionary<int, string> known = new Dictionary<int, string>();
  string NameOf(int id) { string s; if (known.TryGetValue(id, out s)) return s; try { using (var p = Process.GetProcessById(id)) s = p.ProcessName; } catch { s = ""; } if (known.Count > 200) known.Clear(); return known[id] = s; }
  int Front(out int any, out Screen scr, out bool full) { any = 0; full = false; scr = Screen.PrimaryScreen; var f = N.GetForegroundWindow(); N.RECT r; if (f == IntPtr.Zero || !N.GetWindowRect(f, out r)) return 0; scr = Screen.FromHandle(f); N.GetWindowThreadProcessId(f, out any); var c = new StringBuilder(64); N.GetClassName(f, c, 64); if (c.ToString() == "Progman" || c.ToString() == "WorkerW") { any = 0; return 0; } var b = scr.Bounds; full = r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom; var n = NameOf(any); return full && n != "" && !Games.Skip(n) ? any : 0; }
  public bool Tick(Snap s) { // true: оверлей сейчас виден
    int any; Screen scr; bool full; int game = Front(out any, out scr, out full); if (game != 0 && game != last) { last = game; came = DateTime.Now; hint = Cfg.OvSeen < 3; if (hint && Cfg.OvMode == 0) { Cfg.OvSeen++; Cfg.Save(); } }
    bool demo = DateTime.Now < until, show = demo || Cfg.OvMode != 2 && (forced || Cfg.OvMode == 0 && game != 0 && game != hidden);
    if (!show || s == null) { if (Live) { Live = false; ShowWindow(Handle, 0); fps.Stop(); gp.Watch(0); pid = 0; } return false; }
    if ((Cfg.Ov["ov_fps"] || Cfg.Ov["ov_ms"]) && any != 0) { if (any != pid) { pid = any; came = DateTime.Now; } fps.Watch(any); } else { pid = 0; fps.Stop(); } gp.Watch(Cfg.Ov["ov_net"] ? any : 0); int f = 0, low = 0; bool ok = pid != 0 && fps.Get(out f, out low); float fm = ok ? fps.Ms : 0; if (demo && !ok) { ok = true; f = 144; low = 97; }
    float k = scr.Bounds.Height / 1440f * 1.1f * Cfg.OvScale / 100f; using (var b = Make(s, ok, f, low, !ok && pid != 0 && (DateTime.Now - came).TotalSeconds < 6, k, hint && game != 0 && (DateTime.Now - came).TotalSeconds < 12, demo && gp.State != GamePing.St.Ok && gp.State != GamePing.St.Least ? GamePing.St.Ok : gp.State, demo && gp.State != GamePing.St.Ok && gp.State != GamePing.St.Least ? 35 : gp.Ms, fm)) { var z = full ? scr.Bounds : scr.WorkingArea; int m = (int)(14 * k); at = new Rectangle(Cfg.OvCorner % 2 == 0 ? z.Left + m : z.Right - m - b.Width, Cfg.OvCorner < 2 ? z.Top + m : z.Bottom - m - b.Height, b.Width, b.Height); Put(b); }
    if (!Live) ShowWindow(Handle, 8); Live = true; N.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); return true; }
  void Put(Bitmap b) { var d = CreateCompatibleDC(IntPtr.Zero); var h = b.GetHbitmap(Color.FromArgb(0)); var o = SelectObject(d, h); try { var p = new Pnt(at.X, at.Y); var z = new Pnt(at.Width, at.Height); var q = new Pnt(0, 0); var bl = new Bl { A = 255, Fmt = 1 }; UpdateLayeredWindow(Handle, IntPtr.Zero, ref p, ref z, d, ref q, 0, ref bl, 2); } finally { SelectObject(d, o); DeleteObject(h); DeleteDC(d); } }
  public void Press(int i) {
    if (i == Hot.Show) { int any; Screen sc; bool fl; int game = Front(out any, out sc, out fl); until = DateTime.MinValue; if (Live) { forced = false; hidden = game; } else { hidden = 0; forced = Cfg.OvMode == 1 || game == 0; } }
    else if (i == Hot.View) { Cfg.OvView = 1 - Cfg.OvView; Cfg.Save(); } else if (i == Hot.Corner) { Cfg.OvCorner = new[] { 1, 3, 0, 2 }[Cfg.OvCorner]; Cfg.Save(); } else if (i == Hot.Size) { Cfg.OvScale = Cfg.OvScale < 90 ? 100 : Cfg.OvScale < 110 ? 125 : Cfg.OvScale < 140 ? 150 : 75; Cfg.Save(); } } // по часовой стрелке
  public void Demo() { until = DateTime.Now.AddSeconds(10); }
  public void Close() { fps.Dispose(); gp.Watch(0); Live = false; Cur = null; DestroyHandle(); }

  // --- вид
  class It { public string L, V, S, Tv, Ts; public Color C = Ui.Ink; } // Tv, Ts: самые длинные значения, чтобы плашка не прыгала
  static readonly Color Warm = Color.FromArgb(255, 200, 80), Red = Color.FromArgb(255, 120, 120);
  static Color Heat(float? t, float mid, float bad) { return t >= bad ? Red : t >= mid ? Warm : Ui.Ink; }
  static string Num(float? v, string u) { return v.HasValue ? v.Value.ToString("0") + u : "–"; }
  // одна короткая фраза, только когда что-то не так
  static string Alarm(Snap s) { foreach (var p in s.Parts.OrderByDescending(z => (int)z.Level % 3)) if (p.Advice != "" && (p.Level == Lv.Bad && p.Key != "ssd" || p.Advice.StartsWith("Видеопамять"))) { if (p.Key == "net" && !Cfg.Ov["ov_net"]) continue; var t = L.T(p.Advice); int i = t.IndexOf(". "); return i > 0 ? t.Substring(0, i) : t.TrimEnd('.'); } return null; }
  static float W(Graphics g, string s, float px, bool b) { if (string.IsNullOrEmpty(s)) return 0; using (var f = new Font(b ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel)) return g.MeasureString(L.T(s), f, 9999, StringFormat.GenericTypographic).Width; }
  static void T(Graphics g, string s, float px, bool b, Color c, float x, float y, float h) { if (string.IsNullOrEmpty(s)) return; using (var f = new Font(b ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel)) using (var q = new SolidBrush(c)) using (var sf = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center }) { sf.FormatFlags |= StringFormatFlags.NoWrap; g.DrawString(L.T(s), f, q, new RectangleF(x, y, 2000, h), sf); } }
  static void Plate(Graphics g, RectangleF r) { Ui.Fill(g, r, 16, Color.FromArgb(205, 14, 7, 21)); Ui.Line(g, new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), 16, Color.FromArgb(70, 255, 255, 255), 1); }
  static List<It> Items(Snap s, bool ok, int fps, int low, bool wait, GamePing.St ps, int ms, float fm) {
    var l = new List<It>(); Func<string, Part> P = k => s.Parts.FirstOrDefault(z => z.Key == k) ?? new Part { Key = k };
    if (Cfg.Ov["ov_fps"]) l.Add(new It { L = "FPS", V = ok ? fps.ToString() : wait ? "…" : "–", S = ok ? low > 0 ? "просадки " + low : "" : wait ? "считаю" : "нет данных", Tv = "000", Ts = "просадки 000", C = ok ? Ui.Accent : Ui.Ink2 });
    if (Cfg.Ov["ov_ms"]) { if (fm <= 0 && fps > 0) fm = 1000f / fps; bool own = !Cfg.Ov["ov_fps"]; l.Add(new It { L = "Задержка кадра", V = ok ? string.Format(L.T("{0} мс"), fm.ToString(fm < 99.95f ? "0.0" : "0")) : wait ? "…" : "–", S = ok || !own ? null : wait ? "считаю" : "нет данных", Tv = "00.0 мс", C = ok ? Heat(fm, 25, 50) : Ui.Ink2 }); }
    if (Cfg.Ov["ov_gpu"]) { var p = P("gpu"); l.Add(new It { L = "Видеокарта", V = Num(p.Temp, "°"), S = Num(p.Load, "%"), Tv = "00°", Ts = "100%", C = Heat(p.Temp, 75, Sensors.GpuHot) }); }
    if (Cfg.Ov["ov_cpu"]) { var p = P("cpu"); l.Add(new It { L = "Процессор", V = Num(p.Temp, "°"), S = Num(p.Load, "%"), Tv = "00°", Ts = "100%", C = Heat(p.Temp, 78, Sensors.CpuHot) }); }
    if (Cfg.Ov["ov_ram"]) { var p = P("ram"); l.Add(new It { L = "Память", V = Num(p.Load, "%"), Tv = "00%", C = Heat(p.Load, 80, 92) }); }
    if (Cfg.Ov["ov_net"]) { bool has = ps == GamePing.St.Ok || ps == GamePing.St.Least; var no = ps == GamePing.St.Look ? "ищу сервер" : ps == GamePing.St.None ? "сервер не найден" : ps == GamePing.St.Silent ? "сервер молчит" : ps == GamePing.St.Vpn ? "мешает VPN" : null; l.Add(new It { L = "Пинг игры", V = has ? string.Format(L.T(ps == GamePing.St.Ok ? "{0} мс" : "от {0} мс"), ms) : "–", S = no, Ts = no, Tv = has ? "000 мс" : null, C = has ? Heat(ms, 80, 200) : Ui.Ink2 }); } return l; }
  public static Bitmap Make(Snap s, bool ok, int fps, int low, bool wait, float k, bool hint, GamePing.St ps = GamePing.St.Ok, int ms = 35, float fm = 0) {
    var l = Items(s, ok, fps, low, wait, ps, ms, fm); var al = Alarm(s); bool line = Cfg.OvView == 0; string hs = hint && Cfg.Key[Hot.Show] != Keys.None ? "Спрятать: " + Hot.Say(Cfg.Key[Hot.Show]) : null; float w, h, tl = 0, tv = 0, ts = 0; const float P = 13, G = 6; var ws = new float[l.Count];
    using (var t = new Bitmap(1, 1)) using (var g = Graphics.FromImage(t)) {
      if (line) { w = 2 * P; h = 34; for (int i = 0; i < l.Count; i++) { var z = l[i]; float v = Math.Max(W(g, z.V, 18, true), W(g, z.Tv, 18, true)), q = z.Ts == null ? 0 : Math.Max(W(g, z.S, 14, false), W(g, z.Ts, 14, false)); ws[i] = W(g, z.L, 14, false) + G + v + (q > 0 ? G + q : 0); w += ws[i] + (i > 0 ? 25 : 0); } if (l.Count == 0) w = h = 0; }
      else { foreach (var z in l) { bool big = z.L == "FPS"; tl = Math.Max(tl, W(g, z.L, 15, false)); tv = Math.Max(tv, Math.Max(W(g, z.V, big ? 27 : 18, true), W(g, z.Tv, big ? 27 : 18, true))); ts = Math.Max(ts, Math.Max(W(g, z.S, 14, false), W(g, z.Ts, 14, false))); } w = l.Count == 0 ? 0 : 2 * P + tl + 14 + tv + (ts > 0 ? 9 + ts : 0); h = l.Count == 0 ? 0 : 14 + l.Sum(z => z.L == "FPS" ? 34 : 25); }
      float aw = al == null ? 0 : 2 * P + 24 + W(g, al, 15, true), hw = hs == null ? 0 : 2 * P + W(g, hs, 14, false), W0 = Math.Max(20, Math.Max(w, Math.Max(aw, hw))), H0 = Math.Max(20, h + (al == null ? 0 : 38) + (hs == null ? 0 : 36));
      var b = new Bitmap((int)Math.Ceiling(W0 * k), (int)Math.Ceiling(H0 * k), PixelFormat.Format32bppPArgb); using (var c = Graphics.FromImage(b)) { c.SmoothingMode = SmoothingMode.AntiAlias; c.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; c.ScaleTransform(k, k); bool right = Cfg.OvCorner % 2 == 1, down = Cfg.OvCorner > 1; Func<float, float> X = q => right ? W0 - q : 0; float y = down ? H0 - h : 0, x = X(w);
        if (l.Count > 0) { Plate(c, new RectangleF(x, y, w, h)); if (line) { float q = x + P; for (int i = 0; i < l.Count; i++) { var z = l[i]; if (i > 0) { using (var pn = new Pen(Color.FromArgb(60, 255, 255, 255))) c.DrawLine(pn, q + 12, y + 10, q + 12, y + h - 10); q += 25; } float a = W(c, z.L, 14, false), v = Math.Max(W(c, z.V, 18, true), W(c, z.Tv, 18, true)); T(c, z.L, 14, false, Ui.Ink2, q, y, h); T(c, z.V, 18, true, z.C, q + a + G, y - 1, h); T(c, z.S, 14, false, Ui.Ink2, q + a + G + v + G, y, h); q += ws[i]; } }
          else { float q = y + 7; foreach (var z in l) { bool big = z.L == "FPS"; float rh = big ? 34 : 25; T(c, z.L, 15, false, Ui.Ink2, x + P, q, rh); T(c, z.V, big ? 27 : 18, true, z.C, x + P + tl + 14, q - 1, rh); T(c, z.S, 14, false, Ui.Ink2, x + P + tl + 14 + tv + 9, q, rh); q += rh; } } }
        float o = down ? y - 38 : h + 6; if (al != null) { x = X(aw); Plate(c, new RectangleF(x, o, aw, 32)); global::Draw.Icon(c, Lv.Bad, x + P - 2, o + 7, 18); T(c, al, 15, true, Ui.Ink, x + P + 22, o - 1, 32); o += down ? -36 : 38; } if (hs != null) { if (down && al == null) o = y - 36; x = X(hw); Plate(c, new RectangleF(x, o, hw, 30)); T(c, hs, 14, false, Ui.Ink, x + P, o - 1, 30); } } return b; } }
}
