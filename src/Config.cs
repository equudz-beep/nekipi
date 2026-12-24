using System; using System.Collections.Generic; using System.Drawing; using System.Globalization; using System.IO; using System.Linq; using System.Windows.Forms;

static class Cfg {
  public static Color Accent = Color.FromArgb(214, 107, 255); public static int Alpha = 178, Scale = 100, PosX = 100, PosY = 0; public static bool Notify = false, Report = true, Auto = true; public static string Lang = ""; public static int OvMode = 0, OvView = 0, OvCorner = 0, OvScale = 100, OvSeen = 0; // оверлей: 0 сам в играх, 1 по клавише, 2 выключен; вид: 0 строка, 1 столбик; угол: 0 и 1 сверху, 2 и 3 снизу // Auto: цвет под обои
  public static readonly Dictionary<string, bool> Show = new Dictionary<string, bool> { { "cpu", true }, { "gpu", true }, { "ram", true }, { "ssd", true }, { "net", true }, { "top", true } };
  public static readonly Dictionary<string, bool> Ov = new Dictionary<string, bool> { { "ov_fps", true }, { "ov_ms", true }, { "ov_gpu", true }, { "ov_cpu", true }, { "ov_ram", true }, { "ov_net", true } }; public static readonly Keys[] Key = (Keys[])Hot.Def.Clone();
  static readonly string F = Path.Combine(Program.Data, "settings.ini");
  static int Num(string v, int lo, int hi, int def) { int n; return int.TryParse(v, out n) ? Math.Max(lo, Math.Min(hi, n)) : def; }
  public static void Load() { try { if (File.Exists(F)) foreach (var l in File.ReadAllLines(F)) { var i = l.IndexOf('='); if (i < 1) continue; string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim(); int c;
      if (k == "accent") { Auto = v == "auto"; if (!Auto && int.TryParse(v, NumberStyles.HexNumber, null, out c)) Accent = Color.FromArgb(255, (c >> 16) & 255, (c >> 8) & 255, c & 255); } else if (k == "alpha") Alpha = Num(v, 60, 250, Alpha); else if (k == "scale") Scale = Num(v, 50, 130, Scale); else if (k == "x") PosX = Num(v, 0, 100, PosX); else if (k == "y") PosY = Num(v, 0, 100, PosY); else if (k == "notify") Notify = v == "1"; else if (k == "lang") Lang = v; else if (k == "report") Report = v == "1"; else if (k == "ov_mode") OvMode = Num(v, 0, 2, OvMode); else if (k == "ov_view") OvView = Num(v, 0, 1, OvView); else if (k == "ov_corner") OvCorner = Num(v, 0, 3, OvCorner); else if (k == "ov_scale") OvScale = Num(v, 60, 160, OvScale); else if (k == "ov_seen") OvSeen = Num(v, 0, 9, OvSeen); else if (Ov.ContainsKey(k)) Ov[k] = v == "1"; else if (Array.IndexOf(Hot.Id, k) >= 0) { var q = (Keys)Num(v, 0, int.MaxValue, -1); if (q == Keys.None || Hot.Good(q)) Key[Array.IndexOf(Hot.Id, k)] = q; } else if (Show.ContainsKey(k)) Show[k] = v == "1"; } } catch (Exception e) { Program.Log(e); } }
  public static void Save() { if (Desk.TestFile != null) return; try { File.WriteAllLines(F, new[] { "accent=" + (Auto ? "auto" : (Accent.ToArgb() & 0xFFFFFF).ToString("X6")), "alpha=" + Alpha, "scale=" + Scale, "x=" + PosX, "y=" + PosY, "notify=" + (Notify ? 1 : 0), "report=" + (Report ? 1 : 0) }.Concat(Lang == "" ? new string[0] : new[] { "lang=" + Lang }).Concat(Show.Concat(Ov).Select(p => p.Key + "=" + (p.Value ? 1 : 0))).Concat(new[] { "ov_mode=" + OvMode, "ov_view=" + OvView, "ov_corner=" + OvCorner, "ov_scale=" + OvScale, "ov_seen=" + OvSeen }).Concat(Hot.Id.Select((t, i) => t + "=" + (int)Key[i]))); } catch (Exception e) { Program.Log(e); } }
}

class Swatch : GlassControl {
  public Color C; public bool Sel, Custom, Wall; public Swatch(Color c, string n) { C = c; Text = n; AccessibleRole = AccessibleRole.RadioButton; SetStyle(ControlStyles.StandardClick, true); }
  protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
  protected override void Draw(Graphics g, float w, float h) {
    float d = Hot ? 25 : 23, x = (w - d) / 2, y = (h - d) / 2; if (Custom && !Sel) using (var p = new Pen(Ui.Ink2, 1.6f)) { g.DrawEllipse(p, x, y, d, d); g.DrawLine(p, w / 2 - 5, h / 2, w / 2 + 5, h / 2); g.DrawLine(p, w / 2, h / 2 - 5, w / 2, h / 2 + 5); } else using (var b = new SolidBrush(C)) g.FillEllipse(b, x, y, d, d); if (Wall) Ui.Glyph(g, "\uE91B", 13, Ui.Over(C), new RectangleF(0, 0, w, h));
    if (Sel || Ring) using (var p = new Pen(Ui.Ink, 2)) g.DrawEllipse(p, 1.5f, 1.5f, w - 3, h - 3); }
}

// Мини-экран: блок с панелями можно перетащить туда, где он должен быть.
class PosPick : GlassControl {
  public event Action Changed; float gx, gy; Bitmap thumb; public PosPick() { Text = "Место на экране"; AccessibleRole = AccessibleRole.Graphic; AccessibleDescription = "Перетащи блок мышью или двигай стрелками"; }
  public void Drop() { if (thumb != null) thumb.Dispose(); thumb = null; }
  RectangleF Block(float w, float h) { var o = Screen.PrimaryScreen.Bounds; float k = h / 1440f * Cfg.Scale / 100f, m = h * 36 / 1440f, H = global::Draw.Height; float usable = h * .966f; k = Math.Min(k, (usable - 2 * m) / H); float bw = global::Draw.W0 * k, bh = H * k; return new RectangleF(m + (w - 2 * m - bw) * Cfg.PosX / 100f, m + (usable - 2 * m - bh) * Cfg.PosY / 100f, bw, bh); }
  void To(float x, float y) { float w = Width / Z, h = Height / Z; var b = Block(w, h); float m = h * 36 / 1440f, fx = w - 2 * m - b.Width, fy = h * .966f - 2 * m - b.Height; Func<float, float, int> c = (v, f) => f <= 1 ? 0 : (int)Math.Round(100 * Math.Max(0, Math.Min(1, v / f))); int nx = Near(c(x - gx - m, fx)), ny = Near(c(y - gy - m, fy)); Set(nx, ny); }
  static int Near(int v) { return v < 5 ? 0 : v > 95 ? 100 : Math.Abs(v - 50) < 4 ? 50 : v; }
  void Set(int x, int y) { x = Math.Max(0, Math.Min(100, x)); y = Math.Max(0, Math.Min(100, y)); if (x == Cfg.PosX && y == Cfg.PosY) return; Cfg.PosX = x; Cfg.PosY = y; Invalidate(); if (Changed != null) Changed(); }
  protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); var b = Block(Width / Z, Height / Z); float x = e.X / Z, y = e.Y / Z; if (b.Contains(x, y)) { gx = x - b.X; gy = y - b.Y; } else { gx = b.Width / 2; gy = b.Height / 2; To(x, y); } }
  protected override void OnMouseMove(MouseEventArgs e) { if (Down) To(e.X / Z, e.Y / Z); base.OnMouseMove(e); }
  protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Left) Set(Cfg.PosX - 10, Cfg.PosY); if (e.KeyCode == Keys.Right) Set(Cfg.PosX + 10, Cfg.PosY); if (e.KeyCode == Keys.Up) Set(Cfg.PosX, Cfg.PosY - 10); if (e.KeyCode == Keys.Down) Set(Cfg.PosX, Cfg.PosY + 10); base.OnKeyDown(e); }
  protected override void Dispose(bool d) { if (d && thumb != null) thumb.Dispose(); base.Dispose(d); }
  protected override void Draw(Graphics g, float w, float h) {
    var f = FindForm() as GlassForm; if (thumb == null && f != null) { thumb = new Bitmap(Width, Height); using (var t = Graphics.FromImage(thumb)) { t.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; t.DrawImage(f.Src, new Rectangle(0, 0, Width, Height), 0, 0, f.Src.Width, f.Src.Height, GraphicsUnit.Pixel); } }
    var r = new RectangleF(1, 1, w - 2, h - 2); using (var p = Ui.Round(r, 16)) { var st = g.Save(); g.SetClip(p, System.Drawing.Drawing2D.CombineMode.Intersect); if (thumb != null) g.DrawImage(thumb, 0, 0, w, h); using (var b = new SolidBrush(Color.FromArgb(200, 20, 12, 28))) g.FillRectangle(b, 0, h * .966f, w, h); g.Restore(st); } Ui.Line(g, r, 16, Color.FromArgb(Ring ? 255 : 110, 255, 255, 255), Ring ? 2 : 1);
    var q = Block(w, h); int n = 1 + Cfg.Show.Count(x => x.Value); float y = q.Y, u = q.Height / global::Draw.Height; for (int i = 0; i < n; i++) { float ch = (i == 0 ? 140 : 164) * u; Ui.Fill(g, new RectangleF(q.X, y, q.Width, ch), 4, Color.FromArgb(Hot ? 225 : 190, 24, 6, 36)); Ui.Line(g, new RectangleF(q.X, y, q.Width, ch), 4, Color.FromArgb(200, Ui.Accent), 1); y += ch + 10 * u; } }
}

