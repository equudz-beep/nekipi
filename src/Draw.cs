using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Text; using System.Linq;

static class Draw {
  public const int W0 = 804; const int HeadH = 140, CardH = 164, Gap = 10;
  static readonly Color Ink = Color.FromArgb(250, 245, 255), Ink2 = Color.FromArgb(205, 190, 218);
  static Color Data { get { return Cfg.Accent; } }
  static Color C(Lv l) { return l == Lv.Good ? Color.FromArgb(61, 220, 132) : l == Lv.Mid ? Color.FromArgb(250, 190, 60) : l == Lv.Bad ? Color.FromArgb(255, 98, 98) : Color.FromArgb(170, 160, 180); }
  public static string Word(Lv l) { return l == Lv.Good ? "Хорошо" : l == Lv.Mid ? "Нормально" : l == Lv.Bad ? "Плохо" : "Нет данных"; }
  static GraphicsPath Round(RectangleF r, float d) { var p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height)); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
  // подложки карточек рисуются один раз, при смене обоев или настроек
  public static void Panels(Graphics g, Bitmap small, Func<RectangleF, RectangleF> at) { Ui.Hq(g); int a = Math.Min(250, Cfg.Alpha + (int)(45 * Desk.Light(small))); float y = 0; for (int i = 0, n = 1 + Cfg.Show.Count(p => p.Value); i < n; i++) { var r = new RectangleF(0, y, W0, i == 0 ? HeadH : CardH); Ui.Glass(g, r, 30, small, at(r), a); y += r.Height + Gap; } }
  static string Gl(string k) { return k == "cpu" ? "cpu" : k == "gpu" ? "\uE7F4" : k == "ram" ? "ram" : k == "ssd" ? "\uEDA2" : k == "net" ? "\uE774" : "\uE9D9"; } public static string GlyphOf(string k) { return Gl(k); }
  static void Head(Graphics g, string k, string t, float y) { Ui.Glyph(g, Gl(k), 24, Data, new RectangleF(28, y + 12, 28, 32)); T(g, t, 26, Ink, 66, y + 10, true); }
  static Font Fnt(float px, bool bold) { return new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel); }
  static float Wd(Graphics g, string s, float px, bool bold) { s = L.T(s); using (var f = Fnt(px, bold)) return g.MeasureString(s, f, 9999, StringFormat.GenericTypographic).Width; }
  static void T(Graphics g, string s, float px, Color c, float x, float y, bool bold = false, bool right = false, float w = 0, float h = 0) {
    s = L.T(s);
    using (var f = Fnt(px, bold)) using (var b = new SolidBrush(c)) using (var sf = new StringFormat(StringFormat.GenericTypographic)) { if (right) sf.Alignment = StringAlignment.Far;
      if (w > 0) { sf.Trimming = StringTrimming.EllipsisCharacter; if (h == 0) { sf.FormatFlags |= StringFormatFlags.NoWrap; h = px * 1.6f; } g.DrawString(s, f, b, new RectangleF(x, y, w, h), sf); } else g.DrawString(s, f, b, x, y, sf); } }
  public static void Icon(Graphics g, Lv l, float x, float y, float d) {
    using (var b = new SolidBrush(C(l))) g.FillEllipse(b, x, y, d, d);
    using (var p = new Pen(Color.FromArgb(20, 5, 30), d * .11f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
      if (l == Lv.Good) g.DrawLines(p, new[] { new PointF(x + d * .28f, y + d * .52f), new PointF(x + d * .44f, y + d * .68f), new PointF(x + d * .73f, y + d * .35f) });
      else if (l == Lv.Bad) { g.DrawLine(p, x + d * .33f, y + d * .33f, x + d * .67f, y + d * .67f); g.DrawLine(p, x + d * .67f, y + d * .33f, x + d * .33f, y + d * .67f); }
      else { g.DrawLine(p, x + d * .5f, y + d * .25f, x + d * .5f, y + d * .55f); g.DrawLine(p, x + d * .5f, y + d * .74f, x + d * .5f, y + d * .745f); } } }
  public static int Height { get { return HeadH + Cfg.Show.Count(p => p.Value) * (CardH + Gap); } }
  static string Mb(float? v) { return !v.HasValue ? "нет данных" : v < 1 ? (v.Value * 1000).ToString("0") + " Кбит/с" : v.Value.ToString(v < 10 ? "0.0" : "0") + " Мбит/с"; }
  public static void All(Graphics g, Snap s) {
    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    if (s == null) { T(g, "Читаю датчики…", 40, Ink, 30, 40, true); return; }
    Icon(g, s.Level, 28, 20, 46); T(g, s.Head, 42, Ink, 90, 12, true); T(g, s.Text, 20, Ink2, 30, 76, false, false, W0 - 60, 58);
    float y = HeadH + Gap; foreach (var p in s.Parts) if (Cfg.Show[p.Key]) { Card(g, p, y); y += CardH + Gap; }
    if (Cfg.Show["top"]) Top(g, s, y); }
  static void Top(Graphics g, Snap s, float y) {
    Head(g, "top", "Кто грузит ПК", y); List(g, "Процессор", s.TopCpu, 30, y, v => v.ToString(v < 10 ? "0.0" : "0") + "%"); List(g, "Память", s.TopRam, 424, y, v => v.ToString("0.0") + " ГБ"); }
  static void List(Graphics g, string t, Row[] r, float x, float y, Func<float, string> f) {
    T(g, t, 18, Ink2, x, y + 46); if (r == null || r.Length == 0) { T(g, "Считаю…", 20, Ink2, x, y + 72); return; }
    for (int i = 0; i < Math.Min(3, r.Length); i++) { T(g, r[i].Name, 20, Ink, x, y + 72 + i * 27, false, false, 250); T(g, f(r[i].V), 20, Ink, x + 350, y + 72 + i * 27, true, true); } }
  static void Card(Graphics g, Part p, float y) {
    const float w = W0; bool net = p.Key == "net", t = p.HistIsTemp; Head(g, p.Key, p.Title, y); T(g, p.Model, 20, Ink2, 66 + Wd(g, p.Title, 26, true) + 14, y + 15);
    T(g, Word(p.Level), 24, Ink, w - 30, y + 11, true, true); Icon(g, p.Level, w - 30 - Wd(g, Word(p.Level), 24, true) - 36, y + 14, 27);
    var big = net ? (p.Temp.HasValue ? p.Temp.Value.ToString("0") : "—") : t ? (p.Temp.HasValue ? p.Temp.Value.ToString("0") + "°" : "—") : (p.Load.HasValue ? p.Load.Value.ToString("0") + "%" : "—");
    T(g, big, 58, Ink, 28, y + 42, true); if (net && p.Temp.HasValue) T(g, "мс", 24, Ink2, 34 + Wd(g, big, 58, true), y + 79);
    const float bx = 200, bw = 250;
    if (net) { T(g, "Загрузка", 20, Ink2, bx, y + 56); T(g, Mb(p.Load), 20, Ink, bx + bw, y + 56, true, true); T(g, "Отдача", 20, Ink2, bx, y + 86); T(g, Mb(p.Up), 20, Ink, bx + bw, y + 86, true, true); }
    else { T(g, p.Key == "ssd" ? "Активность" : p.Key == "ram" ? "Занято" : "Нагрузка", 20, Ink2, bx, y + 56); T(g, p.Load.HasValue ? p.Load.Value.ToString("0") + "%" : "нет", 20, Ink, bx + bw, y + 56, true, true);
      using (var a = Round(new RectangleF(bx, y + 91, bw, 13), 13)) using (var b = new SolidBrush(Color.FromArgb(70, Data))) g.FillPath(b, a);
      if (p.Load > 0) using (var a = Round(new RectangleF(bx, y + 91, Math.Max(13, bw * Math.Min(100, p.Load.Value) / 100), 13), 13)) using (var b = new SolidBrush(Data)) g.FillPath(b, a); }
    string cap = !p.Max.HasValue ? "" : net ? "10 мин, макс. " + Mb(p.Max) : "10 мин, макс. за час " + p.Max.Value.ToString("0") + (t ? "°" : "%"); float cw = cap == "" ? 0 : Wd(g, cap, 17, false);
    T(g, cap, 17, Ink2, w - 30, y + 127, false, true); T(g, p.Detail2 == "" ? p.Detail : p.Detail + "  ·  " + p.Detail2, 20, Ink2, 30, y + 124, false, false, w - 60 - cw - 14);
    float hx = 490, hw = w - 520, hy = y + 52, hh = 62; using (var ax = new Pen(Color.FromArgb(60, 255, 255, 255), 1)) g.DrawLine(ax, hx, hy + hh, hx + hw, hy + hh);
    if (p.Hist.Count > 1) { var now = DateTime.Now; float lo = t && !net ? 20 : 0, hi = net ? Math.Max(1, p.Hist.Max(q => q.V)) : 100; Func<Pt, PointF> m = q => new PointF(hx + hw * (1 - (float)((now - q.T).TotalSeconds / 600)), hy + hh * (1 - Math.Max(0, Math.Min(1, (q.V - lo) / (hi - lo)))));
      int step = Math.Max(1, p.Hist.Count / 280); var pts = p.Hist.Where((q, i) => i % step == 0).Select(m).ToList(); pts.Add(m(p.Hist[p.Hist.Count - 1]));
      var poly = new List<PointF>(pts); poly.Add(new PointF(pts[pts.Count - 1].X, hy + hh)); poly.Add(new PointF(pts[0].X, hy + hh));
      using (var b = new SolidBrush(Color.FromArgb(40, Data))) g.FillPolygon(b, poly.ToArray()); using (var l = new Pen(Data, 2) { LineJoin = LineJoin.Round }) g.DrawLines(l, pts.ToArray());
      var e = pts[pts.Count - 1]; using (var b = new SolidBrush(Data)) g.FillEllipse(b, e.X - 4, e.Y - 4, 8, 8); } }
  public static void Big(Graphics g, string v, string unit, bool has) { T(g, v, 54, Ink, 17, 44, true); if (has) T(g, unit, 20, Ink2, 26 + Wd(g, v, 54, true), 78); }
  // сколько градусов осталось до перегрева: полоска заполняется, чем ближе к пределу
  public static string Left(Snap s, string k) { var p = s.Parts.FirstOrDefault(z => z.Key == k); if (p == null || !p.Temp.HasValue) return "нет данных"; float d = (k == "cpu" ? Sensors.CpuHot : Sensors.GpuHot) - p.Temp.Value; return d <= 0 ? "кипит" : "ещё " + Math.Ceiling(d).ToString("0") + "°"; }
  public static void Boil(Graphics g, Snap s, float w, float h) {
    if (s.Level != Lv.Good) { Ui.Text(g, "До перегрева: процессор " + Left(s, "cpu") + ", видеокарта " + Left(s, "gpu"), 14, true, Ink, new RectangleF(18, h - 32, w - 34, 22)); return; }
    Ui.Text(g, "До перегрева", 14, true, Ink, new RectangleF(18, 112, 200, 20)); var ks = new[] { "cpu", "gpu" }; for (int i = 0; i < 2; i++) { var p = s.Parts.FirstOrDefault(z => z.Key == ks[i]); float y = 136 + i * 24; Ui.Text(g, i == 0 ? "Процессор" : "Видеокарта", 14, false, Ink2, new RectangleF(18, y, 92, 20)); Ui.Text(g, Left(s, ks[i]), 14, true, Ink, new RectangleF(w - 98, y, 80, 20), StringAlignment.Far); if (p == null || !p.Temp.HasValue) continue;
      float v = Math.Max(0, Math.Min(1, (p.Temp.Value - 25) / ((i == 0 ? Sensors.CpuHot : Sensors.GpuHot) - 25))), x = 114, bw = w - 214; Ui.Fill(g, new RectangleF(x, y + 7, bw, 7), 7, Color.FromArgb(50, 255, 255, 255)); if (v > 0) Ui.Fill(g, new RectangleF(x, y + 7, Math.Max(7, bw * v), 7), 7, Data); } }
  // та же карточка, но компактно: для вкладки «Состояние»
  public static void Cell(Graphics g, Part p, float w, float h) {
    bool net = p.Key == "net", t = p.HistIsTemp; Ui.Glyph(g, Gl(p.Key), 20, Data, new RectangleF(16, 12, 26, 26)); Ui.Text(g, p.Title, 18, true, Ink, new RectangleF(50, 12, 150, 26)); var wd = Word(p.Level); T(g, wd, 16, Ink, w - 18, 14, true, true); Icon(g, p.Level, w - 18 - Wd(g, wd, 16, true) - 26, 15, 19);
    T(g, p.Model, 14, Ink2, 18, 42, false, false, w - 36); var big = net ? (p.Temp.HasValue ? p.Temp.Value.ToString("0") : "—") : t ? (p.Temp.HasValue ? p.Temp.Value.ToString("0") + "°" : "—") : (p.Load.HasValue ? p.Load.Value.ToString("0") + "%" : "—"); T(g, big, 42, Ink, 17, 58, true); if (net && p.Temp.HasValue) T(g, "мс", 18, Ink2, 22 + Wd(g, big, 42, true), 84);
    float hx = 134, hw = w - 154, hy = 70, hh = 40; using (var ax = new Pen(Color.FromArgb(50, 255, 255, 255), 1)) g.DrawLine(ax, hx, hy + hh, hx + hw, hy + hh);
    if (p.Hist.Count > 1) { var now = DateTime.Now; float lo = t && !net ? 20 : 0, hi = net ? Math.Max(1, p.Hist.Max(q => q.V)) : 100; int step = Math.Max(1, p.Hist.Count / 160); var pts = p.Hist.Where((q, i) => i % step == 0).Select(q => new PointF(hx + hw * (1 - (float)((now - q.T).TotalSeconds / 600)), hy + hh * (1 - Math.Max(0, Math.Min(1, (q.V - lo) / (hi - lo)))))).ToList(); if (pts.Count > 1) { var poly = new List<PointF>(pts); poly.Add(new PointF(pts[pts.Count - 1].X, hy + hh)); poly.Add(new PointF(pts[0].X, hy + hh)); using (var b = new SolidBrush(Color.FromArgb(40, Data))) g.FillPolygon(b, poly.ToArray()); using (var l = new Pen(Data, 1.8f) { LineJoin = LineJoin.Round }) g.DrawLines(l, pts.ToArray()); } }
    if (net) { T(g, "Загрузка " + Mb(p.Load), 14, Ink2, 18, 124); T(g, "Отдача " + Mb(p.Up), 14, Ink2, w - 18, 124, false, true); }
    else { T(g, p.Key == "ssd" ? "Активность" : p.Key == "ram" ? "Занято" : "Нагрузка", 14, Ink2, 18, 122); float v = Math.Max(0, Math.Min(100, p.Load ?? 0)); Ui.Fill(g, new RectangleF(112, 129, w - 178, 7), 7, Color.FromArgb(50, 255, 255, 255)); if (v > 0) Ui.Fill(g, new RectangleF(112, 129, Math.Max(7, (w - 178) * v / 100), 7), 7, Data); T(g, p.Load.HasValue ? v.ToString("0") + "%" : "нет", 14, Ink, w - 18, 122, true, true); }
    var one = p.Detail2 == "" ? p.Detail : p.Detail + "  ·  " + p.Detail2; if (Wd(g, one, 14, false) <= w - 38) T(g, one, 14, Ink2, 18, 152); else { T(g, p.Detail, 14, Ink2, 18, 147, false, false, w - 36); T(g, p.Detail2, 14, Ink2, 18, 167, false, false, w - 36); } }
}
