using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Linq; using System.Windows.Forms;

// Почему лагало. Пока идёт игра, каждую секунду запоминаем, были ли рывки и что в этот миг показывали датчики.
// После игры сравниваем: если в моменты рывков что-то было занято намного чаще, чем в спокойные, называем это вероятной причиной.
static class Why {
  public static readonly string[] Codes = { "heat", "ghot", "vram", "ram", "disk", "back", "cpu", "gpu" }; const int Sure = 4; // первые четыре плохи сами по себе, даже если держались всю игру
  public class Stat {
    public DateTime From; public int Secs, Bad, Jerks; public long Frames; public double Ms; readonly int[] on = new int[8], at = new int[8], hist = new int[4000]; readonly Dictionary<string, int> progs = new Dictionary<string, int>();
    // times: кадры за прошедшую секунду; mid: обычная длительность кадра
    public void Add(float[] times, float mid, bool[] c, string prog) {
      float lim = Math.Max(2 * mid, mid + 16); int j = 0; bool was = false; foreach (var t in times) { if (t > 2000) { was = false; continue; } Frames++; Ms += t; hist[Math.Min(3999, (int)(t * 4))]++; bool b = t > lim; if (b && !was) j++; was = b; } // дольше двух секунд: загрузка или свёрнутая игра, это не рывок
      Secs++; Jerks += j; if (j > 0) Bad++; for (int i = 0; i < 8; i++) if (c[i]) { on[i]++; if (j > 0) at[i]++; } if (j > 0 && c[5] && prog != null) { int n; progs.TryGetValue(prog, out n); progs[prog] = n + 1; } }
    public int Fps { get { return Ms > 0 ? (int)Math.Round(1000 * Frames / Ms) : 0; } }
    // скорость, ниже которой был один кадр из ста
    public int Low { get { long need = Frames / 100, n = 0; if (Frames < 100) return 0; for (int i = 3999; i >= 0; i--) { n += hist[i]; if (n > need) return Math.Min(Fps, (int)Math.Round(1000 / ((i + .5) / 4))); } return 0; } }
    public string Prog { get { return progs.Count == 0 ? "" : progs.OrderByDescending(z => z.Value).First().Key; } }
    public string Cause() { if (Bad < 3) return ""; int calm = Secs - Bad, sure = -1; for (int i = 0; i < 8; i++) { float a = at[i] / (float)Bad, b = calm > 0 ? (on[i] - at[i]) / (float)calm : 0; if (a < .5f) continue; if (a >= 1.5f * b) return Codes[i]; if (i < Sure && sure < 0) sure = i; } return sure < 0 ? "" : Codes[sure]; }
  }
  static readonly object lk = new object(); static readonly Dictionary<string, Stat> now = new Dictionary<string, Stat>();
  static readonly string[] Own = { "dwm.exe", "system", "csrss.exe", "audiodg.exe", "registry", "memory compression", "presentmon.exe", "nekipi.exe" };
  // что происходит с компьютером в эту секунду
  public static bool[] Look(Snap s, string exe, out string prog) {
    prog = null; Func<string, Part> P = k => s.Parts.FirstOrDefault(z => z.Key == k) ?? new Part(); var c = P("cpu"); var g = P("gpu"); if (s.TopCpu != null) { var r = s.TopCpu.FirstOrDefault(z => z.Exe != null && z.V >= 12 && !z.Exe.Equals(exe + ".exe", StringComparison.OrdinalIgnoreCase) && !Own.Contains(z.Exe.ToLower())); if (r != null) prog = r.Name; }
    return new[] { c.Temp >= Sensors.CpuHot, g.Temp >= Sensors.GpuHot, g.Fill >= 95, Sensors.RamFull(P("ram").Load, P("ram").Gb), P("ssd").Load >= 90, prog != null, c.Core >= 95 && g.Load < 85, g.Load >= 97 }; }
  public static void Feed(string exe, float[] times, float mid, Snap s, DateTime t) { if (times.Length == 0 || mid <= 0) return; string prog; var c = Look(s, exe, out prog); lock (lk) { Stat x; if (!now.TryGetValue(exe, out x)) { if (now.Count > 20) now.Clear(); now[exe] = x = new Stat { From = t }; } if ((t - x.From).TotalSeconds < 15) return; x.Add(times, mid, c, prog); } } // первые 15 секунд игра загружается
  public static void Take(string exe, Games.G g) { Stat x; lock (lk) { if (exe == null || !now.TryGetValue(exe, out x)) return; now.Remove(exe); } if (x.Secs < 100) return; g.Secs = x.Secs; g.Fps = x.Fps; g.Low = x.Low; g.Jerks = x.Jerks; g.Cause = x.Cause(); g.Prog = g.Cause == "back" ? x.Prog : ""; }

  // --- слова
  public static float Rate(Games.G g) { return g.Secs > 0 ? g.Jerks * 600f / g.Secs : 0; } // рывков за десять минут
  static bool Slow(Games.G g) { return g.Fps > 0 && g.Fps < 40; }
  public static Lv Level(Games.G g) { if (g.Secs == 0) return Lv.None; float r = Rate(g); return r >= 20 ? Lv.Bad : r >= 3 || Slow(g) ? Lv.Mid : Lv.Good; }
  public static string Word(Games.G g) { if (g.Secs == 0) return "Без замера"; float r = Rate(g); return r >= 20 ? "Лагало" : r >= 3 ? "Были рывки" : Slow(g) ? "Мало кадров" : "Плавно"; }
  static string Key(Games.G g) { return Rate(g) >= 3 ? g.Cause : Slow(g) ? g.GpuL >= 85 ? "gpu" : g.Core >= 85 ? "cpu" : "" : "ok"; }
  public static string Say(Games.G g) { switch (Key(g)) {
      case "ok": return "Рывков почти не было, игра шла ровно."; case "heat": return "Похоже, процессор перегревался и замедлялся."; case "ghot": return "Похоже, видеокарта перегревалась и замедлялась."; case "vram": return "Похоже, не хватало видеопамяти."; case "ram": return "Похоже, не хватало памяти.";
      case "disk": return "Рывки совпадали с полной нагрузкой на диск."; case "back": return "Рывки совпадали с работой программы «" + g.Prog + "»."; case "cpu": return "Похоже, не успевал процессор."; case "gpu": return "Похоже, не успевала видеокарта."; default: return "По датчикам причина не видна."; } }
  public static string[] Steps(Games.G g) { switch (Key(g)) {
      case "ok": return new[] { "Делать ничего не нужно." }; case "heat": return new[] { "Проверь кулер процессора и убери пыль." }; case "ghot": return new[] { "Прибавь обороты вентиляторов видеокарты или снизь графику.", "Убери пыль и проверь обдув корпуса." }; case "vram": return new[] { "Снизь в игре качество текстур." };
      case "ram": return new[] { "Закрывай перед игрой браузер и другие тяжёлые программы." }; case "disk": return new[] { "Останови загрузки и обновления, пока играешь.", "Если игра лежит на жёстком диске, перенеси её на SSD." }; case "back": return new[] { "Закрой её перед игрой или дай ей закончить работу." };
      case "cpu": return new[] { "Снизь в игре дальность прорисовки и количество персонажей.", "Закрывай перед игрой браузер и другие тяжёлые программы." }; case "gpu": return new[] { "Снизь тени и включи в игре масштабирование FSR, DLSS или XeSS." };
      default: return new[] { "Так бывает, когда игра впервые загружает уровень или эффекты. Сыграй ещё раз: рывков может стать меньше.", "Поставь в игре ограничение кадров чуть ниже частоты экрана.", "Если дёргаются только другие игроки, дело в интернете: проверь пинг." }; } }
  // лишняя кнопка рядом с картинкой: где посмотреть подробнее
  public static string[] More(Games.G g) { var k = Key(g); return k == "back" || k == "ram" || k == "cpu" ? new[] { "Что грузит ПК", "page:Состояние/Что грузит ПК" } : k == "gpu" || k == "vram" || k == "disk" ? new[] { "Советы по железу", "page:Проверка/Что докупить" } : k == "heat" || k == "ghot" ? new[] { "История", "page:Состояние/История" } : null; }
}

// Картинка с итогом игры. Рисуется на компьютере и никуда не отправляется: человек сам копирует её или сохраняет.
static class Card {
  public const int W = 1200, H = 675;
  public static Bitmap Make(Games.G z, string cpu, string gpu, bool name) {
    var b = new Bitmap(W, H, PixelFormat.Format24bppRgb); using (var g = Graphics.FromImage(b)) { Ui.Hq(g); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; var r = new Rectangle(0, 0, W, H); var ac = Ui.Accent; Func<float, Color> dark = k => Color.FromArgb((int)(12 + ac.R * k), (int)(9 + ac.G * k), (int)(20 + ac.B * k));
      using (var q = new LinearGradientBrush(r, dark(.05f), dark(.36f), 25f)) g.FillRectangle(q, r); using (var q = new SolidBrush(Color.FromArgb(14, 255, 255, 255))) for (int i = 0; i < 4; i++) g.FillEllipse(q, 700 + i * 120, 210 - i * 70, 520, 520);
      using (var m = Program.Ico.ToBitmap()) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(m, 56, 44, 48, 48); } Ui.Heavy(g, L.App, 40, Ui.Ink, new RectangleF(120, 44, 400, 48));
      Ui.Text(g, L.Day(z.Start) + ", " + (z.Min >= 60 ? z.Min / 60 + " ч " : "") + z.Min % 60 + " мин", 24, false, Ui.Ink2, new RectangleF(740, 50, 404, 36), StringAlignment.Far);
      Ui.Heavy(g, name ? z.Name : "Итог игры", 54, Ui.Ink, new RectangleF(56, 122, 1088, 70)); var lv = Why.Level(z); global::Draw.Icon(g, lv, 56, 214, 40); Ui.Text(g, Why.Word(z), 32, true, Ui.Ink, new RectangleF(112, 212, 300, 46)); Ui.Text(g, Why.Say(z), 25, false, Ui.Ink2, new RectangleF(56, 268, 1088, 38));
      var kv = new[] { "Кадров в секунду", z.Fps.ToString(), "Просадки до", z.Low.ToString(), "Рывков", z.Jerks.ToString(), "Процессор", Deg(z.Cpu), "Видеокарта", Deg(z.Gpu) }; float w = (1088 - 4 * 16) / 5f; for (int i = 0; i < 5; i++) { var p = new RectangleF(56 + i * (w + 16), 336, w, 170); Ui.Fill(g, p, 30, Color.FromArgb(130, 10, 6, 18)); Ui.Line(g, p, 30, Color.FromArgb(60, 255, 255, 255), 1.5f); Ui.Heavy(g, kv[i * 2 + 1], 62, i == 0 ? ControlPaint.Light(ac, .5f) : Ui.Ink, new RectangleF(p.X + 14, p.Y + 28, w - 28, 74), 1); Ui.Text(g, kv[i * 2], 20, false, Ui.Ink2, new RectangleF(p.X + 10, p.Y + 116, w - 20, 32), StringAlignment.Center); }
      Ui.Text(g, string.Join("  ·  ", new[] { cpu, gpu }.Where(s => !string.IsNullOrEmpty(s))), 26, true, Ui.Ink, new RectangleF(56, 540, 1088, 38)); Ui.Text(g, "Узнай, почему лагает у тебя. Бесплатно: github.com/equudz-beep/nekipi", 22, false, Ui.Ink2, new RectangleF(56, 594, 1088, 34)); }
    return b; }
  static string Deg(float? v) { return v.HasValue ? v.Value.ToString("0") + "°" : "—"; }
}

class CardForm : GlassForm {
  Bitmap pic; bool name = true;
  public CardForm(Func<bool, Bitmap> make) : base("Картинка для друзей", "", 800, 580) {
    BarY = 512; Icon = Program.Ico; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; pic = make(true); Panels.Add(new RectangleF(20, 62, 760, 436)); var v = Put(new Area((g, w, h) => { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(pic, new RectangleF(0, 0, w, h)); }) { Plain = true, AccessibleName = L.T("Картинка для друзей") }, 35, 73, 730, 410.6f);
    var n = Put(new GlassButton("Без названия игры", 1), 20, 526, 220, 40); n.Click += (s, e) => { name = !name; var o = pic; pic = make(name); o.Dispose(); n.Text = name ? "Без названия игры" : "С названием игры"; n.Invalidate(); v.Invalidate(); };
    var f = Put(new GlassButton("Сохранить", 1), 420, 526, 170, 40); f.Click += (s, e) => { using (var d = new SaveFileDialog { Filter = "PNG|*.png", FileName = "NEKIPI " + DateTime.Now.ToString("yyyy-MM-dd") + ".png", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }) if (d.ShowDialog(this) == DialogResult.OK) try { pic.Save(d.FileName, ImageFormat.Png); f.Text = "Сохранено"; f.Invalidate(); } catch (Exception x) { Program.Log(x); GlassMsg.Show(this, "Не получилось сохранить. Выбери другую папку."); } };
    var c = Put(new GlassButton("Скопировать", 0), 600, 526, 180, 40); c.Tip = "Потом открой чат и нажми Ctrl + V."; c.Click += (s, e) => { try { Clipboard.SetImage(pic); c.Text = "Скопировано"; c.Invalidate(); } catch (Exception x) { Program.Log(x); } }; ActiveControl = c; }
  protected override void Dispose(bool d) { if (d && pic != null) { pic.Dispose(); pic = null; } base.Dispose(d); }
}
