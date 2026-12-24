using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Text; using System.Linq;

static class Draw {
  const int WB = 804, WS = 680; public static int W0 { get { return Cfg.Small ? WS : WB; } } const int HeadH = 124, CardH = 148, Gap = 10;
  static readonly Color Ink = Color.FromArgb(250, 245, 255), Ink2 = Color.FromArgb(205, 190, 218);
  static Color Data { get { return Cfg.Accent; } }
  static Color C(Lv l) { return l == Lv.Good ? Color.FromArgb(61, 220, 132) : l == Lv.Mid ? Color.FromArgb(250, 190, 60) : l == Lv.Bad ? Color.FromArgb(255, 98, 98) : Color.FromArgb(170, 160, 180); }
  public static string Word(Lv l) { return l == Lv.Good ? "Хорошо" : l == Lv.Mid ? "Нормально" : l == Lv.Bad ? "Плохо" : "Нет данных"; }
  static GraphicsPath Round(RectangleF r, float d) { var p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height)); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
  // подложки карточек рисуются один раз, при смене обоев или настроек
  // рамки на обоях: одна панель в компактном виде или по карточке на деталь в подробном; по ним же рисуется маленький экран в окне
  public static List<RectangleF> Boxes() { var l = new List<RectangleF>(); if (Cfg.Small) { l.Add(new RectangleF(0, 0, WS, Height)); return l; } float y = 0; for (int i = 0, n = 1 + Cfg.Show.Count(p => p.Value); i < n; i++) { float h = i == 0 ? HeadH : CardH; l.Add(new RectangleF(0, y, WB, h)); y += h + Gap; } return l; }
  public static void Panels(Graphics g, Bitmap small, Func<RectangleF, RectangleF> at) { Ui.Hq(g); int a = Math.Min(250, Cfg.Alpha + (int)(45 * Desk.Light(small))); foreach (var r in Boxes()) Ui.Glass(g, r, 30, small, at(r), a); }
  static string Gl(string k) { return k == "cpu" ? "cpu" : k == "gpu" ? "\uE7F4" : k == "ram" ? "ram" : k == "ssd" ? "\uEDA2" : k == "net" ? "\uE774" : "\uE9D9"; } public static string GlyphOf(string k) { return Gl(k); }
  static void Head(Graphics g, string k, string t, float y) { Ui.Glyph(g, Gl(k), 24, Data, new RectangleF(28, y + 12, 28, 32)); T(g, t, 26, Ink, 66, y + 10, true); }
  static Font Fnt(float px, bool bold) { return new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel); }
  public static readonly HashSet<string> Tight = new HashSet<string>(); // что не поместилось целиком, для проверки
  static float Wd(Graphics g, string s, float px, bool bold) { s = L.T(s); using (var f = Fnt(px, bold)) return g.MeasureString(s, f, 9999, StringFormat.GenericTypographic).Width; }
  static void T(Graphics g, string s, float px, Color c, float x, float y, bool bold = false, bool right = false, float w = 0, float h = 0) {
    s = L.T(s);
    using (var f = Fnt(px, bold)) using (var b = new SolidBrush(c)) using (var sf = new StringFormat(StringFormat.GenericTypographic)) { if (right) sf.Alignment = StringAlignment.Far;
      if (w > 0) { sf.Trimming = StringTrimming.EllipsisCharacter; if (h == 0) { sf.FormatFlags |= StringFormatFlags.NoWrap; h = px * 1.6f; if (Desk.TestFile != null && g.MeasureString(s, f, 9999, StringFormat.GenericTypographic).Width > w + 1) lock (Tight) Tight.Add(s); } g.DrawString(s, f, b, new RectangleF(x, y, w, h), sf); } else g.DrawString(s, f, b, x, y, sf); } }
  public static void Icon(Graphics g, Lv l, float x, float y, float d) {
    using (var b = new SolidBrush(C(l))) g.FillEllipse(b, x, y, d, d);
    using (var p = new Pen(Color.FromArgb(20, 5, 30), d * .11f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
      if (l == Lv.Good) g.DrawLines(p, new[] { new PointF(x + d * .28f, y + d * .52f), new PointF(x + d * .44f, y + d * .68f), new PointF(x + d * .73f, y + d * .35f) });
      else if (l == Lv.Bad) { g.DrawLine(p, x + d * .33f, y + d * .33f, x + d * .67f, y + d * .67f); g.DrawLine(p, x + d * .67f, y + d * .33f, x + d * .33f, y + d * .67f); }
      else { g.DrawLine(p, x + d * .5f, y + d * .25f, x + d * .5f, y + d * .55f); g.DrawLine(p, x + d * .5f, y + d * .74f, x + d * .5f, y + d * .745f); } } }
  // на экранах ниже 1440 точек компактный вид уменьшаем слабее, иначе мелкий текст не прочитать
  public static float Zoom(float screen) { float b = screen / 1440f; return Cfg.Small ? Math.Max(b, .9f) : b; }
  public const int SmHead = 100, SmRow = 78, SmTop = 92;
  public static int Height { get { int n = Cfg.Show.Count(p => p.Value); bool top = Cfg.Show["top"]; return Cfg.Small ? SmHead + (n - (top ? 1 : 0)) * SmRow + (top ? SmTop : 0) + 8 : HeadH + n * (CardH + Gap); } }
  static string Mb(float? v) { return !v.HasValue ? "нет данных" : v < 1 ? (v.Value * 1000).ToString("0") + " Кбит/с" : v.Value.ToString(v < 10 ? "0.0" : "0") + " Мбит/с"; }
  public static void All(Graphics g, Snap s) {
    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    if (s == null) { T(g, "Читаю датчики…", Cfg.Small ? 28 : 40, Ink, Cfg.Small ? 24 : 30, Cfg.Small ? 24 : 40, true); return; }
    if (Cfg.Small) { Compact(g, s); return; }
    bool one = s.Text.IndexOf('\n') < 0; float t0 = one ? 8 : 0; Icon(g, s.Level, 28, 15 + t0, 46); T(g, s.Head, 42, Ink, 90, 7 + t0, true); T(g, s.Text, 20, Ink2, 30, 65 + t0, false, false, WB - 60, 56); if (s.Level != Lv.Bad) Room(g, s, WB - 30, 14 + t0);
    float y = HeadH + Gap; foreach (var p in s.Parts) if (Cfg.Show[p.Key]) { Card(g, p, y); y += CardH + Gap; }
    if (Cfg.Show["top"]) Top(g, s, y); }
  // компактный вид: одна панель, строка на деталь, цветом выделена только строка с проблемой
  static void Fit(Graphics g, string s, float px, Color c, float x, float y, float w, float min) { float k = Wd(g, s, px, false); float z = k <= w ? px : Math.Max(min, px * w / k - .2f); T(g, s, z, c, x, y + (px - z) * .7f, false, false, w); }
  static void Say(string advice, out string why, out string act) { var a = L.T(advice); int i = a.IndexOf(". "); why = (i < 0 ? a : a.Substring(0, i)).TrimEnd('.'); act = i < 0 ? null : a.Substring(i + 2); }
  static void Compact(Graphics g, Snap s) {
    string act = null, why; foreach (var p in s.Parts.Where(z => z.Level == Lv.Mid || z.Level == Lv.Bad).OrderByDescending(z => (int)z.Level)) { Say(p.Advice, out why, out act); if (act != null) break; }
    Icon(g, s.Level, 26, 27, 46);
    if (act != null) { T(g, s.Head, 32, Ink, 88, 11, true); bool one = Wd(g, act, 19, false) <= WS - 116; T(g, act, one ? 19 : 17, Ink2, 88, one ? 56 : 51, false, false, WS - 116, one ? 0 : 48); }
    else { T(g, s.Head, 40, Ink, 88, 21, true); Room(g, s, WS - 30, 24); }
    float y = SmHead; foreach (var p in s.Parts) if (Cfg.Show[p.Key]) { Line(g, p, y); y += SmRow; }
    if (Cfg.Show["top"]) { Sep(g, y); Ui.Glyph(g, Gl("top"), 28, Data, new RectangleF(26, y + 30, 32, 34)); Most(g, "Грузит процессор", s.TopCpu, y + 14, v => v.ToString(v < 10 ? "0.0" : "0") + "%"); Most(g, "Занимает память", s.TopRam, y + 50, v => v.ToString("0.0") + " ГБ"); } }
  static void Room(Graphics g, Snap s, float x, float y) { var a = s.Parts.Where(z => (z.Key == "cpu" || z.Key == "gpu") && z.Temp.HasValue).Select(z => (z.Key == "cpu" ? Sensors.CpuHot : Sensors.GpuHot) - z.Temp.Value).ToArray(); if (a.Length > 0 && a.Min() > 0) { T(g, "до перегрева", 18, Ink2, x, y, false, true); T(g, "ещё " + Math.Ceiling(a.Min()).ToString("0") + "°", 24, Ink, x, y + 22, true, true); } }
  static void Sep(Graphics g, float y) { using (var p = new Pen(Color.FromArgb(26, 255, 255, 255), 1)) g.DrawLine(p, 26, y, WS - 26, y); }
  static void Most(Graphics g, string t, Row[] r, float y, Func<float, string> f) { Fit(g, t, 18, Ink2, 72, y + 2, 170, 15); bool no = r == null || r.Length == 0; T(g, no ? "Считаю…" : r[0].Name, 20, no ? Ink2 : Ink, 254, y, false, false, 290); if (!no) T(g, f(r[0].V), 20, Ink, WS - 30, y, true, true); }
  static string Known(params string[] a) { return string.Join("  ·  ", a.Where(z => !string.IsNullOrEmpty(z) && !z.Contains("нет данных"))); }
  static void Line(Graphics g, Part p, float y) {
    bool net = p.Key == "net", ram = p.Key == "ram", bad = p.Level == Lv.Mid || p.Level == Lv.Bad; Sep(g, y); Ui.Glyph(g, Gl(p.Key), 28, bad ? C(p.Level) : Data, new RectangleF(26, y + 22, 32, 34));
    var big = ram ? (p.Load.HasValue ? p.Load.Value.ToString("0") + "%" : "—") : p.Temp.HasValue ? p.Temp.Value.ToString("0") + (net ? "" : "°") : "—"; float r = WS - 30; if (net && p.Temp.HasValue) { T(g, "мс", 19, Ink2, r, y + 35, false, true); r -= Wd(g, "мс", 19, false) + 5; }
    T(g, big, 42, p.Main == Lv.Mid || p.Main == Lv.Bad ? C(p.Main) : Ink, r, y + 10, true, true); T(g, p.Title, 24, Ink, 72, y + 9, true);
    if (bad && p.Advice != "") { string why, act; Say(p.Advice, out why, out act); Fit(g, why, 18, C(p.Level), 72, y + 42, 462, 15); return; }
    Fit(g, p.Key == "cpu" ? !p.Temp.HasValue ? "Датчик пока недоступен" : Known(p.Detail.Replace("Частота: ", ""), p.Detail2.Replace("Расход: ", "")) : net ? p.Detail2 == "без потерь" ? "Пинг, без потерь" : p.Detail2 : Known(p.Detail), 18, Ink2, 72, y + 42, 272, 15);
    const float bx = 358, bw = 172; if (net) { for (int i = 0; i < 2; i++) { var z = i == 0 ? p.Load : p.Up; if (!z.HasValue) continue; var v = Mb(z); float k = Wd(g, v, 17, true); Fit(g, i == 0 ? "загрузка" : "отдача", 17, Ink2, bx, y + 13 + i * 28, bw - k - 6, 13); T(g, v, 17, Ink, bx + bw, y + 13 + i * 28, true, true); } return; }
    float? full = p.Key == "ssd" ? p.Used : p.Load; if (!full.HasValue) return; if (!ram) { T(g, p.Key == "ssd" ? "занято" : "нагрузка", 17, Ink2, bx, y + 14); T(g, full.Value.ToString("0") + "%", 17, Ink, bx + bw, y + 14, true, true); }
    float by = ram ? y + 34 : y + 46; Ui.Fill(g, new RectangleF(bx, by, bw, 10), 10, Color.FromArgb(60, Data)); if (full > 0) Ui.Fill(g, new RectangleF(bx, by, Math.Max(10, bw * Math.Min(100, full.Value) / 100), 10), 10, Data); }
  static void Top(Graphics g, Snap s, float y) {
    List(g, "cpu", "Грузит процессор", s.TopCpu, 28, y, v => v.ToString(v < 10 ? "0.0" : "0") + "%"); List(g, "ram", "Занимает память", s.TopRam, 422, y, v => v.ToString("0.0") + " ГБ"); }
  static void List(Graphics g, string k, string t, Row[] r, float x, float y, Func<float, string> f) {
    Ui.Glyph(g, Gl(k), 24, Data, new RectangleF(x, y + 12, 28, 32)); T(g, t, 24, Ink, x + 38, y + 11, true); if (r == null || r.Length == 0) { T(g, "Считаю…", 20, Ink2, x + 2, y + 54); return; }
    for (int i = 0; i < Math.Min(3, r.Length); i++) { T(g, r[i].Name, 20, Ink2, x + 2, y + 52 + i * 29, false, false, 250); T(g, f(r[i].V), 20, Ink, x + 352, y + 52 + i * 29, true, true); } }
  static void Card(Graphics g, Part p, float y) {
    const float w = WB; bool net = p.Key == "net", ram = p.Key == "ram", ssd = p.Key == "ssd", t = p.HistIsTemp, ok = p.Level == Lv.Good; Head(g, p.Key, p.Title, y); T(g, p.Model.Replace(", трафик сейчас", ""), 20, Ink2, 66 + Wd(g, p.Title, 26, true) + 14, y + 15);
    // слово пишем только там, где есть на что посмотреть; когда всё хорошо, хватает галочки
    if (!ok) T(g, Word(p.Level), 24, Ink, w - 30, y + 11, true, true); Icon(g, p.Level, w - 30 - (ok ? 24 : Wd(g, Word(p.Level), 24, true) + 36), y + 14, ok ? 24 : 27);
    var big = ram ? (p.Load.HasValue ? p.Load.Value.ToString("0") + "%" : "—") : p.Temp.HasValue ? p.Temp.Value.ToString("0") + (net ? "" : "°") : "—";
    T(g, big, 58, p.Main == Lv.Mid || p.Main == Lv.Bad ? C(p.Main) : Ink, 28, y + 36, true); if (net && p.Temp.HasValue) T(g, "мс", 24, Ink2, 34 + Wd(g, big, 58, true), y + 73);
    const float bx = 200, bw = 250; string d1 = p.Detail, d2 = p.Detail2;
    if (net) { T(g, "Загрузка", 20, Ink2, bx, y + 49); T(g, Mb(p.Load), 20, Ink, bx + bw, y + 49, true, true); T(g, "Отдача", 20, Ink2, bx, y + 78); T(g, Mb(p.Up), 20, Ink, bx + bw, y + 78, true, true); }
    else { float? full = ssd ? p.Used : p.Load; string cap1 = full.HasValue ? full.Value.ToString("0") + "%" : "нет"; if (ram && full.HasValue && d1.StartsWith("Занято ")) { cap1 = d1.Substring(7); d1 = ""; } T(g, ram || ssd ? "Занято" : "Нагрузка", 20, Ink2, bx, y + 49); T(g, cap1, 20, Ink, bx + bw, y + 49, true, true);
      Ui.Fill(g, new RectangleF(bx, y + 84, bw, 13), 13, Color.FromArgb(70, Data)); if (full > 0) Ui.Fill(g, new RectangleF(bx, y + 84, Math.Max(13, bw * Math.Min(100, full.Value) / 100), 13), 13, Data); }
    float? mx = p.Hist.Count > 0 ? p.Hist.Max(q => q.V) : (float?)null; string cap = !mx.HasValue ? "" : net ? "трафик за 10 мин, до " + Mb(mx) : "за 10 мин, до " + mx.Value.ToString("0") + (t ? "°" : "%"); float cw = cap == "" ? 0 : Wd(g, cap, 18, false);
    T(g, cap, 18, Ink2, w - 30, y + 112, false, true); T(g, string.Join("  ·  ", new[] { d1, d2, ssd && p.Load.HasValue ? "Активность " + p.Load.Value.ToString("0") + "%" : "" }.Where(z => z != "")), 20, Ink2, 30, y + 110, false, false, w - 60 - cw - 14);
    float hx = 490, hw = w - 520, hy = y + 46, hh = 60; using (var ax = new Pen(Color.FromArgb(60, 255, 255, 255), 1)) g.DrawLine(ax, hx, hy + hh, hx + hw, hy + hh);
    float lo = t ? 20 : 0, hi = net ? Math.Max(1, mx ?? 1) : 100; if (p.Key == "cpu" || p.Key == "gpu") { float hot = p.Key == "cpu" ? Sensors.CpuHot : Sensors.GpuHot, ly = hy + hh * (1 - (hot - lo) / (hi - lo)); using (var q = new Pen(Color.FromArgb(120, C(Lv.Bad)), 1) { DashPattern = new[] { 5f, 5f } }) g.DrawLine(q, hx, ly, hx + hw, ly); } // красный пунктир: здесь начинается перегрев
    if (p.Hist.Count > 1) { var now = DateTime.Now; Func<Pt, PointF> m = q => new PointF(hx + hw * (1 - (float)((now - q.T).TotalSeconds / 600)), hy + hh * (1 - Math.Max(0, Math.Min(1, (q.V - lo) / (hi - lo)))));
      int step = Math.Max(1, p.Hist.Count / 280); var pts = p.Hist.Where((q, i) => i % step == 0).Select(m).ToList(); pts.Add(m(p.Hist[p.Hist.Count - 1]));
      var poly = new List<PointF>(pts); poly.Add(new PointF(pts[pts.Count - 1].X, hy + hh)); poly.Add(new PointF(pts[0].X, hy + hh));
      using (var b = new SolidBrush(Color.FromArgb(40, Data))) g.FillPolygon(b, poly.ToArray()); using (var l = new Pen(Data, 2) { LineJoin = LineJoin.Round }) g.DrawLines(l, pts.ToArray());
      var e = pts[pts.Count - 1]; using (var b = new SolidBrush(Data)) g.FillEllipse(b, e.X - 4, e.Y - 4, 8, 8); } }
  public static void Big(Graphics g, string v, string unit, bool has) { T(g, v, 54, Ink, 17, 44, true); if (has) T(g, unit, 20, Ink2, 26 + Wd(g, v, 54, true), 78); }
  // сколько градусов осталось до перегрева: полоска заполняется, чем ближе к пределу
  public static string Left(Snap s, string k) { var p = s.Parts.FirstOrDefault(z => z.Key == k); if (p == null || !p.Temp.HasValue) return "нет данных"; float d = (k == "cpu" ? Sensors.CpuHot : Sensors.GpuHot) - p.Temp.Value; return d <= 0 ? "кипит" : "ещё " + Math.Ceiling(d).ToString("0") + "°"; }
  public static void Boil(Graphics g, Snap s, float w, float h) {
    if (s.Level != Lv.Good) { var bt = "До перегрева: процессор " + Left(s, "cpu") + ", видеокарта " + Left(s, "gpu"); float px = 14; for (; px > 11; px -= .5f) using (var f = new Font("Segoe UI Semibold", px, GraphicsUnit.Pixel)) if (g.MeasureString(L.T(bt), f, 9999, StringFormat.GenericTypographic).Width < w - 42) break; Ui.Text(g, bt, px, true, Ink, new RectangleF(18, h - 32, w - 34, 22)); return; }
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
