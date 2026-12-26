using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Drawing.Text; using System.Runtime.InteropServices; using System.Windows.Forms;

// Общий вид окон: фон как у обоев, поверх полупрозрачные панели. Используется и в программе, и в установщике.
static class Ui {
  public static readonly Color Ink = Color.FromArgb(250, 245, 255), Ink2 = Color.FromArgb(205, 190, 218); public static Color Accent = Color.FromArgb(214, 107, 255);
  public static GraphicsPath Round(RectangleF r, float d) { var p = new GraphicsPath(); d = Math.Max(1, Math.Min(d, Math.Min(r.Width, r.Height))); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
  public static void Fill(Graphics g, RectangleF r, float d, Color c) { using (var p = Round(r, d)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
  public static void Line(Graphics g, RectangleF r, float d, Color c, float w) { using (var p = Round(r, d)) using (var b = new Pen(c, w)) g.DrawPath(b, p); }
  // скошенная плашка и жирный широкий курсив: общий почерк кнопок и вкладок
  public static GraphicsPath Skew(RectangleF r, float d) { float k = .2f, m = r.Height * k / 2; var p = Round(new RectangleF(r.X + m, r.Y, r.Width - 2 * m, r.Height), d); using (var t = new Matrix(1, 0, -k, 1, k * (r.Y + r.Height / 2), 0)) p.Transform(t); return p; }
  static FontFamily blk; static float capT, capH;
  static FontFamily Blk { get { if (blk == null) { foreach (var n in new[] { "Segoe UI Black", "Arial Black", "Segoe UI", "Tahoma" }) try { blk = new FontFamily(n); break; } catch { } if (blk == null) blk = FontFamily.GenericSansSerif; using (var p = new GraphicsPath()) { p.AddString("Н", blk, 0, 100, PointF.Empty, StringFormat.GenericTypographic); var b = p.GetBounds(); capT = b.Y / 100; capH = b.Height / 100; } } return blk; } }
  static GraphicsPath HeavyPath(string s, float px, bool it) { var f = Blk; var p = new GraphicsPath(); p.AddString(s, f, (int)(it && f.IsStyleAvailable(FontStyle.Italic) ? FontStyle.Italic : FontStyle.Regular), px, PointF.Empty, StringFormat.GenericTypographic); using (var m = new Matrix(1.1f, 0, 0, 1, 0, 0)) p.Transform(m); return p; }
  public static float HeavyW(string s, float px, bool it = true) { s = L.T(s); using (var p = HeavyPath(s, px, it)) return p.GetBounds().Width; }
  // al: 0 слева, 1 по центру; по высоте всегда по центру прямоугольника
  public static float Heavy(Graphics g, string s, float px, Color c, RectangleF r, int al = 0, bool it = true) { s = L.T(s); float w = HeavyW(s, px, it); if (w > r.Width) { px *= r.Width / w; w = r.Width; } using (var p = HeavyPath(s, px, it)) { var b = p.GetBounds(); using (var m = new Matrix(1, 0, 0, 1, (al == 1 ? r.X + (r.Width - w) / 2 : r.X) - b.X, r.Y + (r.Height - capH * px) / 2 - capT * px)) p.Transform(m); using (var q = new SolidBrush(c)) g.FillPath(q, p); } return w; }
  public static void Hot(Graphics g, RectangleF r, float d, bool hot, bool down) { using (var p = Skew(r, d)) { using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), ControlPaint.Light(Accent, hot ? .7f : .45f), Accent, 75f)) g.FillPath(b, p); if (down) using (var b = new SolidBrush(Color.FromArgb(50, 0, 0, 0))) g.FillPath(b, p); } }
  public static void Hq(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.PixelOffsetMode = PixelOffsetMode.HighQuality; }
  public static void Text(Graphics g, string s, float px, bool bold, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Near) { s = L.T(s); px = Fit(g, s, px, bold, r); using (var f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c)) using (var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = h, LineAlignment = v }) g.DrawString(s, f, b, r, sf); }
  // переводы бывают длиннее русского текста: чуть уменьшаем шрифт, если не помещается
  static readonly Dictionary<string, float> fit = new Dictionary<string, float>();
  static float Fit(Graphics g, string s, float px, bool bold, RectangleF r) {
    if (L.Ru || string.IsNullOrEmpty(s) || r.Width < 5 || r.Height < 5) return px; var k = px + "|" + bold + "|" + (int)r.Width + "|" + (int)r.Height + "|" + s; float q; if (fit.TryGetValue(k, out q)) return q; bool one = r.Height < 2.8f * px;
    for (q = px; q > px * .68f; q -= .5f) using (var f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", q, GraphicsUnit.Pixel)) { var z = g.MeasureString(s, f, one ? 9999 : (int)r.Width, StringFormat.GenericTypographic); if (one ? z.Width <= r.Width : z.Height <= r.Height + 2) break; }
    if (fit.Count > 3000) fit.Clear(); return fit[k] = q; }
  public static void Glyph(Graphics g, string s, float px, Color c, RectangleF r) {
    if (s == "cpu" || s == "ram") { float u = px / 20, cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2; using (var p = new Pen(c, 1.35f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { // этих значков нет в шрифте Windows
        if (s == "cpu") { using (var q = Round(new RectangleF(cx - 6.5f * u, cy - 6.5f * u, 13 * u, 13 * u), 4 * u)) g.DrawPath(p, q); g.DrawRectangle(p, cx - 2.5f * u, cy - 2.5f * u, 5 * u, 5 * u); for (int i = -1; i < 2; i++) { float o = i * 4 * u; g.DrawLine(p, cx + o, cy - 9.3f * u, cx + o, cy - 6.5f * u); g.DrawLine(p, cx + o, cy + 6.5f * u, cx + o, cy + 9.3f * u); g.DrawLine(p, cx - 9.3f * u, cy + o, cx - 6.5f * u, cy + o); g.DrawLine(p, cx + 6.5f * u, cy + o, cx + 9.3f * u, cy + o); } }
        else { using (var q = Round(new RectangleF(cx - 9.3f * u, cy - 5.5f * u, 18.6f * u, 8.5f * u), 3 * u)) g.DrawPath(p, q); for (int i = -1; i < 2; i++) g.DrawLine(p, cx + i * 4.8f * u, cy - 2.8f * u, cx + i * 4.8f * u, cy + .3f * u); for (int i = -2; i < 3; i++) g.DrawLine(p, cx + i * 3.4f * u, cy + 3 * u, cx + i * 3.4f * u, cy + 5.8f * u); } } return; }
    using (var f = new Font("Segoe MDL2 Assets", px, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c)) using (var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(s, f, b, r, sf); }
  public static Color Over(Color c) { return .3 * c.R + .59 * c.G + .11 * c.B > 120 ? Color.FromArgb(18, 8, 26) : Color.White; }
  // матовое стекло: размытый кусок обоев, тёмная тонировка, светлая кромка сверху
  public static void Glass(Graphics g, RectangleF r, float d, Bitmap small, RectangleF from, int alpha) {
    using (var p = Round(r, d)) { var st = g.Save(); g.SetClip(p, CombineMode.Intersect); g.InterpolationMode = InterpolationMode.HighQualityBicubic; using (var at = new ImageAttributes()) { at.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(small, new[] { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) }, from, GraphicsUnit.Pixel, at); } g.Restore(st);
      using (var b = new SolidBrush(Color.FromArgb(alpha, 12, 6, 18))) g.FillPath(b, p); using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, 72), Color.FromArgb(26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f)) { var s2 = g.Save(); g.SetClip(p, CombineMode.Intersect); g.FillRectangle(b, r.X, r.Y, r.Width, 70); g.Restore(s2); } }
    using (var p = Round(new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), d)) using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(96, 255, 255, 255), Color.FromArgb(26, 255, 255, 255), 90f)) using (var e = new Pen(b, 1)) g.DrawPath(e, p); }
}

class GlassForm : Form {
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
  protected class Txt { public string S; public RectangleF R; public float Px; public bool Bold; public Color C; }
  public static readonly Color FieldBg = Color.FromArgb(26, 20, 34); protected readonly List<RectangleF> Fields = new List<RectangleF>(); protected readonly List<RectangleF> Panels = new List<RectangleF>(); protected readonly List<Txt> Texts = new List<Txt>(); public float Z { get; private set; } Bitmap src, back, small; float light; Rectangle scr; readonly Timer fade = new Timer { Interval = 15 }; readonly string title, sub; protected float BarY, LineY, HeadPx = 20; protected float TitleEnd; protected virtual void Extra(Graphics g) { } public Bitmap Soft { get { return small; } } public Bitmap Src { get { return src; } } public Bitmap Back { get { return back; } }
  // фон окна: обои человека, кусок ровно под окном, поэтому окно выглядит стеклянным
  public GlassForm(string t, string s, int w, int h) {
    baseW = w; baseH = h; Z = Math.Min(Dpi * (Zoom > 0 ? Zoom : Usual), Hi(Screen.PrimaryScreen)); title = t; sub = s;
    Reload(Screen.PrimaryScreen); Text = L.T(t + (s == "" ? "" : ": " + s)); FormBorderStyle = FormBorderStyle.None; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(P(w), P(h)); BackColor = Color.FromArgb(20, 6, 30); ForeColor = Ui.Ink; KeyPreview = true; MaximizeBox = false; Font = new Font("Segoe UI", 15 * Z, GraphicsUnit.Pixel); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    var x = new GlassButton("", 1) { Glyph = true, AccessibleName = L.T("Закрыть"), TabStop = false }; Put(x, w - 50, 12, 36, 32); x.Click += (a, b) => Close(); if (h > 430) { var mi = new GlassButton("", 1) { Glyph = true, Min = true, AccessibleName = L.T("Свернуть"), TabStop = false }; Put(mi, w - 90, 12, 36, 32); mi.Click += (a, b) => WindowState = FormWindowState.Minimized; } KeyDown += (a, b) => { if (b.KeyCode == Keys.Escape) Close(); }; }
  // Размер окна: всё внутри хранится в «обычных» единицах, а Z переводит их в точки экрана. Поэтому при растягивании окно растёт целиком, вместе с буквами
  public static float Zoom = 1; // размер, который выбрал человек; 0: обычный
  protected bool Grow; protected readonly int baseW, baseH; readonly Dictionary<Control, RectangleF> spots = new Dictionary<Control, RectangleF>(); static float dpi;
  static float Dpi { get { if (dpi == 0) using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96f; return dpi; } }
  // чуть больше прежнего, если экран позволяет
  public static float Usual { get { var a = Screen.PrimaryScreen.WorkingArea; return Math.Max(1, Math.Min(1.15f, Math.Min(a.Width * .85f / 1080, a.Height * .85f / 660) / Dpi)); } }
  float Hi(Screen c) { var a = c.WorkingArea; return Math.Min(a.Width * .98f / baseW, a.Height * .98f / baseH); } float Clamp(float z) { float hi = Hi(Screen.FromControl(this)); return Math.Max(Math.Min(.85f * Dpi, hi), Math.Min(hi, z)); }
  protected virtual void Zoomed() { } protected virtual void ZoomDone() { }
  protected override void OnControlRemoved(ControlEventArgs e) { spots.Remove(e.Control); base.OnControlRemoved(e); }
  void Fit() { if (veil != null || !Grow || WindowState != FormWindowState.Normal || ClientSize.Width < 100) return; float z = ClientSize.Width / (float)baseW; if (Math.Abs(z - Z) < .0001f && (back == null || back.Size == ClientSize)) return; float k = z / Z; Z = z; SuspendLayout(); foreach (var p in spots) { var r = p.Value; if (p.Key is TextBox) p.Key.Font = new Font(p.Key.Font.FontFamily, p.Key.Font.Size * k, GraphicsUnit.Pixel); p.Key.Bounds = new Rectangle(P(r.X), P(r.Y), P(r.Width), P(r.Height)); } Zoomed(); ResumeLayout(); if (src != null && IsHandleCreated) { Compose(); Update(); } }
  protected override void OnResize(EventArgs e) { base.OnResize(e); if (veil != null) { veil.Bounds = ClientRectangle; veil.Refresh(); } else Fit(); }
  // Пока окно тянут, поверх него лежит его же снимок и растягивается целиком: ничего не мигает. Отпустили: рисуем всё заново, чётко
  Veil veil; protected bool Covered { get { return veil != null; } }
  void Cover() { if (veil != null || !Grow || !Visible || back == null || WindowState != FormWindowState.Normal) return; var v = new Veil(this); if (!v.Ok) { v.Dispose(); return; } v.Bounds = ClientRectangle; Controls.Add(v); v.BringToFront(); v.Update(); veil = v; }
  void Uncover() { var v = veil; if (v == null) return; veil = null; if (IsDisposed || Disposing) return; Fit(); Controls.Remove(v); v.Dispose(); if (seat != Location) Settle(); Update(); }
  // Пока окно тащат, его двигает сама Windows, а кусок обоев под ним меняем один раз, когда отпустили
  bool slide; Point seat; void Settle() { if (back == null || WindowState != FormWindowState.Normal || Grow && back.Size != ClientSize) return; var c = Screen.FromControl(this); if (c.Bounds != scr) Reload(c); Compose(); }
  // новый размер вокруг середины окна, не вылезая за экран
  public void SetZoom(float k) { float z = Clamp(k * Dpi); int w = (int)Math.Round(baseW * z), h = (int)Math.Round(baseH * z); var a = Screen.FromControl(this).WorkingArea; var r = new Rectangle(Left + (Width - w) / 2, Top + (Height - h) / 2, w, h); if (testTop < 0 && Desk.TestFile == null) { r.X = Math.Max(a.X, Math.Min(a.Right - w, r.X)); r.Y = Math.Max(a.Y, Math.Min(a.Bottom - h, r.Y)); } Cover(); Bounds = r; Uncover(); Zoom = Z / Dpi; ZoomDone(); }
  public void Bigger(int d) { SetZoom((float)Math.Round(Z / Dpi * 20) / 20 + d * .05f); }
  [StructLayout(LayoutKind.Sequential)] public struct Box4 { public int L, T, R, B; }
  // пока человек тянет край: держим пропорции, неподвижной остаётся противоположная сторона
  public Box4 Keep(Box4 r, int edge) { float zw = (r.R - r.L) / (float)baseW, zh = (r.B - r.T) / (float)baseH, z = Clamp(edge < 3 ? zw : edge == 3 || edge == 6 ? zh : Math.Max(zw, zh)); int w = (int)Math.Round(baseW * z), h = (int)Math.Round(baseH * z); if (edge == 1 || edge == 4 || edge == 7) r.L = r.R - w; else r.R = r.L + w; if (edge == 3 || edge == 4 || edge == 5) r.T = r.B - h; else r.B = r.T + h; return r; }
  // за что взялась мышка: край 10 точек, правый нижний угол 26
  int Edge(Point p) { int w = ClientSize.Width, h = ClientSize.Height, e = P(10), c = P(26); if (p.X >= w - c && p.Y >= h - c) return 17; bool l = p.X < e, r = p.X >= w - e, t = p.Y < e, b = p.Y >= h - e; if (t) return p.X < c ? 13 : p.X >= w - c ? 14 : 12; if (b) return p.X < c ? 16 : 15; return l ? p.Y < c ? 13 : p.Y >= h - c ? 16 : 10 : r ? p.Y < c ? 14 : 11 : 0; }
  public int P(float v) { return (int)Math.Round(v * Z); }
  public T Put<T>(T c, float x, float y, float w, float h) where T : Control { spots[c] = new RectangleF(x, y, w, h); c.Bounds = new Rectangle(P(x), P(y), P(w), P(h)); Controls.Add(c); return c; }
  protected void Say(string s, float x, float y, float w, float h, float px, bool bold = false, Color? c = null) { Texts.Add(new Txt { S = s, R = new RectangleF(x, y, w, h), Px = px, Bold = bold, C = c ?? (bold ? Ui.Ink : Ui.Ink2) }); }
  protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ClassStyle |= 0x20000; c.Style |= 0x20000 | 0x80000; return c; } }
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int v = 2; DwmSetWindowAttribute(Handle, 33, ref v, 4); v = 0x7A2A8A; v = (Ui.Accent.B / 2 << 16) | (Ui.Accent.G / 2 << 8) | Ui.Accent.R / 2; DwmSetWindowAttribute(Handle, 34, ref v, 4); }
  protected override bool ShowWithoutActivation { get { return Desk.TestFile != null; } }
  public void Reload(Screen c) { scr = c.Bounds; if (src != null) src.Dispose(); if (small != null) small.Dispose(); src = Desk.Shot(scr); small = Desk.Small(src); light = Desk.Light(small); }
  protected override void OnLoad(EventArgs e) { if (Desk.TestFile == null) { Opacity = 0; fade.Tick += (a, b) => { Opacity = Math.Min(1, Opacity + .14); if (Opacity >= 1) fade.Stop(); }; fade.Start(); } base.OnLoad(e); Compose(); }
  protected override void OnMove(EventArgs e) { base.OnMove(e); if (!slide && veil == null) Settle(); }
  public static void Test(GlassForm f, string file, bool keep = false) { f.ShowInTaskbar = false; f.StartPosition = FormStartPosition.Manual; f.Location = new Point(900, -4000); f.Show(); f.Top = 400 - 4400; f.testTop = 400; f.Compose(); Application.DoEvents(); using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(file); } } int testTop = -1;
  public void Compose() { seat = Location;
    if (back != null && back.Size != ClientSize) { back.Dispose(); back = null; } var b = back ?? new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
    using (var g = Graphics.FromImage(b)) { var full = new Rectangle(0, 0, b.Width, b.Height); g.Clear(BackColor);
      int x = Math.Max(0, Math.Min(src.Width - b.Width, Left - scr.X)), y = Math.Max(0, Math.Min(src.Height - b.Height, (testTop >= 0 ? testTop : Top) - scr.Y)); float sx = (float)small.Width / src.Width, sy = (float)small.Height / src.Height; Func<RectangleF, RectangleF> at = r => new RectangleF((x + r.X * Z) * sx, (y + r.Y * Z) * sy, r.Width * Z * sx, r.Height * Z * sy);
      Ui.Hq(g); g.ScaleTransform(Z, Z); var all = new RectangleF(0, 0, b.Width / Z, b.Height / Z); g.InterpolationMode = InterpolationMode.HighQualityBicubic; using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(small, new[] { new PointF(0, 0), new PointF(all.Width, 0), new PointF(0, all.Height) }, at(all), GraphicsUnit.Pixel, ia); }
      using (var t = new SolidBrush(Color.FromArgb((int)(128 + 82 * light), 12, 6, 18))) g.FillRectangle(t, all);
      if (BarY > 0) { using (var t = new SolidBrush(Color.FromArgb(105, 8, 4, 12))) g.FillRectangle(t, 0, BarY, all.Width, all.Height); using (var q = new Pen(Color.FromArgb(44, 255, 255, 255))) g.DrawLine(q, 0, BarY, all.Width, BarY); } if (LineY > 0) using (var q = new Pen(Color.FromArgb(44, 255, 255, 255))) g.DrawLine(q, 0, LineY, all.Width, LineY);
      float ih = HeadPx * 1.45f; using (var ic = new Icon(Icon, 48, 48)) using (var im = ic.ToBitmap()) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(im, 24, 34 - ih / 2, ih, ih); }
      float tx = 24 + ih + 12; TitleEnd = tx + Ui.Heavy(g, L.T(title).ToUpper(), HeadPx, Ui.Ink, new RectangleF(tx, 14, 420, 40)); if (sub != "") Ui.Text(g, sub, 16, false, Ui.Ink2, new RectangleF(TitleEnd + 14, 14, 300, 39), StringAlignment.Near, StringAlignment.Center);
      foreach (var r in Panels) Ui.Glass(g, r, 26, small, at(r), (int)(150 + 70 * light)); foreach (var r in Fields) { Ui.Fill(g, r, 18, FieldBg); Ui.Line(g, new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, r.Height - 1), 18, Color.FromArgb(70, 255, 255, 255), 1); }
      foreach (var t in Texts) Ui.Text(g, t.S, t.Px, t.Bold, t.C, t.R); Extra(g);
      if (Grow) using (var q = new Pen(Color.FromArgb(120, 255, 255, 255), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) for (int i = 0; i < 3; i++) g.DrawLine(q, all.Width - 7 - i * 4.5f, all.Height - 5, all.Width - 5, all.Height - 7 - i * 4.5f); }
    back = b; Invalidate(true); }
  protected override void OnPaint(PaintEventArgs e) { if (back != null) e.Graphics.DrawImage(back, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel); }
  // Windows не даёт тянуть окно без рамки (пункт «Размер» у него выключен), поэтому тянем сами
  int pull; Point pullAt; Rectangle pullFrom;
  static Cursor Arrows(int code) { return code == 10 || code == 11 ? Cursors.SizeWE : code == 12 || code == 15 ? Cursors.SizeNS : code == 13 || code == 17 ? Cursors.SizeNWSE : code == 14 || code == 16 ? Cursors.SizeNESW : null; }
  bool Pull(ref Message m) { if (!Grow) return false;
    if (m.Msg == 0x20 && m.WParam == Handle) { var k = Arrows((int)((long)m.LParam & 0xFFFF)); if (k == null || WindowState != FormWindowState.Normal) return false; Cursor.Current = k; return true; } // две стрелочки у края, как у обычных окон
    if (m.Msg == 0xA3) { if ((int)m.WParam == 2) SetZoom(Math.Abs(Z / Dpi - Usual) > .01f ? Usual : 99); return true; } // двойной щелчок по шапке: на весь экран и обратно
    if (m.Msg == 0xA1 && (int)m.WParam >= 10 && (int)m.WParam <= 17 && WindowState == FormWindowState.Normal) { if (Desk.TestFile == null) Activate(); pull = (int)m.WParam - 9; pullAt = Spot(m.LParam); pullFrom = Bounds; Capture = true; Cover(); Cursor.Current = Arrows(pull + 9); return true; }
    if (pull == 0) return false; if (m.Msg == 0x202 || m.Msg == 0x215) { pull = 0; Capture = false; Uncover(); if (Bounds.Size != pullFrom.Size) { Zoom = Z / Dpi; ZoomDone(); } return true; } if (m.Msg != 0x200) return false;
    var p = PointToScreen(Spot(m.LParam)); int dx = p.X - pullAt.X, dy = p.Y - pullAt.Y; var r = new Box4 { L = pullFrom.Left, T = pullFrom.Top, R = pullFrom.Right, B = pullFrom.Bottom }; if (pull == 1 || pull == 4 || pull == 7) r.L += dx; else if (pull != 3 && pull != 6) r.R += dx; if (pull == 3 || pull == 4 || pull == 5) r.T += dy; else if (pull > 5) r.B += dy;
    r = Keep(r, pull); var n = Rectangle.FromLTRB(r.L, r.T, r.R, r.B); if (n != Bounds) { Cover(); Bounds = n; } return true; }
  static Point Spot(IntPtr l) { return new Point((short)((long)l & 0xFFFF), (short)(((long)l >> 16) & 0xFFFF)); }
  protected override void WndProc(ref Message m) { if (Pull(ref m)) { m.Result = (IntPtr)(m.Msg == 0x20 ? 1 : 0); return; }
    if (m.Msg == 0x231) slide = true; else if (m.Msg == 0x232) { slide = false; if (seat != Location) Settle(); } else if (m.Msg == 0x46 && veil != null) { int at = IntPtr.Size * 2 + 16; Marshal.WriteInt32(m.LParam, at, Marshal.ReadInt32(m.LParam, at) | 0x100); } // старую картинку не переносить: меньше дрожи
    base.WndProc(ref m); if (m.Msg == 0x84 && (int)m.Result == 1) { var p = PointToClient(new Point((short)((long)m.LParam & 0xFFFF), (short)(((long)m.LParam >> 16) & 0xFFFF))); int e = Grow ? Edge(p) : 0; if (e > 0) m.Result = (IntPtr)e; else if (p.Y < P(62)) m.Result = (IntPtr)2; }
  }
  protected override void Dispose(bool d) { base.Dispose(d); if (d) { if (back != null) back.Dispose(); if (src != null) src.Dispose(); if (small != null) small.Dispose(); fade.Dispose(); back = src = small = null; } }
}

// Снимок окна, который растягивается, пока человек тянет край. Точки считаем сами на всех ядрах: гладко и в несколько раз быстрее, чем умеет Windows
class Veil : Control {
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, int f); [DllImport("gdi32.dll")] static extern int SetDIBitsToDevice(IntPtr d, int x, int y, int w, int h, int sx, int sy, uint first, uint n, IntPtr bits, ref Head i, uint use);
  [StructLayout(LayoutKind.Sequential)] struct Head { public int Size, W, H; public short Planes, Bits; public int Comp, Len, Dx, Dy, Used, Need; }
  readonly int w, h; readonly int[] src; int[] dst = new int[0], at = new int[0], part = new int[0]; public readonly bool Ok;
  public Veil(Form f) { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; w = f.ClientSize.Width; h = f.ClientSize.Height;
    using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(b)) { var d = g.GetHdc(); try { Ok = PrintWindow(f.Handle, d, 3); } finally { g.ReleaseHdc(d); } } src = new int[w * h]; var l = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(l.Scan0, src, 0, src.Length); b.UnlockBits(l); } }
  static int Mix(int a, int b, int k) { uint x = (uint)a, y = (uint)b; uint rb = ((x & 0xFF00FF) * (uint)(256 - k) + (y & 0xFF00FF) * (uint)k) >> 8 & 0xFF00FF, g = ((x & 0xFF00) * (uint)(256 - k) + (y & 0xFF00) * (uint)k) >> 8 & 0xFF00; return (int)(rb | g); }
  // откуда брать точку i, если n точек растянуты в m: номер и доля следующей из 256
  static void From(int i, int n, int m, out int p, out int k) { long v = Math.Max(0, ((2L * i + 1) * n * 128) / m - 128); p = (int)(v >> 8); k = (int)(v & 255); if (p >= n - 1) { p = n - 2; k = 256; } }
  void Fill(int W, int H) { if (dst.Length < W * H) dst = new int[W * H * 5 / 4]; if (at.Length < W) { at = new int[W * 5 / 4]; part = new int[at.Length]; } for (int i = 0; i < W; i++) From(i, w, W, out at[i], out part[i]);
    int n = Math.Max(1, Math.Min(8, Environment.ProcessorCount - 1)) * 2; System.Threading.Tasks.Parallel.For(0, n, q => { int[] s = src, t = dst, xs = at, ks = part; for (int y = H * q / n, end = H * (q + 1) / n; y < end; y++) { int sy, ky; From(y, h, H, out sy, out ky); int up = sy * w, o = y * W; for (int x = 0; x < W; x++) { int c = up + xs[x], k = ks[x]; t[o + x] = Mix(Mix(s[c], s[c + 1], k), Mix(s[c + w], s[c + w + 1], k), ky); } } }); }
  protected override void OnPaint(PaintEventArgs e) { int W = Width, H = Height; if (W < 2 || H < 2) return; Fill(W, H); var i = new Head { Size = 40, W = W, H = -H, Planes = 1, Bits = 32 }; var pin = GCHandle.Alloc(dst, GCHandleType.Pinned); var d = e.Graphics.GetHdc(); try { SetDIBitsToDevice(d, 0, 0, W, H, 0, 0, 0, (uint)H, pin.AddrOfPinnedObject(), ref i, 0); } finally { e.Graphics.ReleaseHdc(d); pin.Free(); } }
}

// Основа для своих элементов: рисуют под собой кусок фона окна, поэтому выглядят прозрачными.
class GlassControl : Control {
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (!L.Ru) { AccessibleName = L.T(AccessibleName ?? Text); AccessibleDescription = L.T(AccessibleDescription); } }
  public string Tip; public static Action<string> Hint; void Help(string s) { if (Tip != null && Hint != null) Hint(s); } // подсказка внизу окна, пока мышка над элементом
  protected bool Hot, Down; protected float Z { get { var f = FindForm() as GlassForm; return f == null ? 1 : f.Z; } }
  public GlassControl() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }
  protected override void OnMouseEnter(EventArgs e) { Hot = true; Help(Tip); Invalidate(); base.OnMouseEnter(e); } protected override void OnMouseLeave(EventArgs e) { Hot = false; Help(null); Invalidate(); base.OnMouseLeave(e); }
  protected override void OnGotFocus(EventArgs e) { if (ShowFocusCues) Help(Tip); Invalidate(); base.OnGotFocus(e); } protected override void OnLostFocus(EventArgs e) { Down = false; if (!Hot) Help(null); Invalidate(); base.OnLostFocus(e); }
  protected override void OnMouseDown(MouseEventArgs e) { Focus(); Down = true; Invalidate(); base.OnMouseDown(e); } protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
  protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
  protected bool Ring { get { return Focused && ShowFocusCues; } }
  protected override void OnPaint(PaintEventArgs e) { var f = FindForm() as GlassForm; if (f != null && f.Back != null) e.Graphics.DrawImage(f.Back, ClientRectangle, Left, Top, Width, Height, GraphicsUnit.Pixel); Ui.Hq(e.Graphics); e.Graphics.ScaleTransform(Z, Z); Draw(e.Graphics, Width / Z, Height / Z); }
  protected virtual void Draw(Graphics g, float w, float h) { }
}

class GlassButton : GlassControl, IButtonControl {
  readonly int kind; public bool Glyph, Min; public DialogResult DialogResult { get; set; } // 0 главная, 1 обычная
  public GlassButton(string t, int k) { Text = t; kind = k; AccessibleRole = AccessibleRole.PushButton; SetStyle(ControlStyles.StandardClick, true); } public void NotifyDefault(bool v) { } public void PerformClick() { if (Enabled && Visible) OnClick(EventArgs.Empty); }
  protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { PerformClick(); e.Handled = true; } base.OnKeyDown(e); }
  protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); } protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
  protected override void Draw(Graphics g, float w, float h) {
    var r = new RectangleF(1, 1, w - 2, h - 2); 
    if (Glyph) { if (Hot) Ui.Fill(g, r, 14, Color.FromArgb(60, 255, 255, 255)); using (var p = new Pen(Ui.Ink, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { float x = w / 2, y = h / 2; if (Min) { g.DrawLine(p, x - 5, y, x + 5, y); return; } g.DrawLine(p, x - 5, y - 5, x + 5, y + 5); g.DrawLine(p, x + 5, y - 5, x - 5, y + 5); } return; }
    using (var p = Ui.Skew(r, 14)) { if (kind == 0) Ui.Hot(g, r, 14, Hot, Down); else using (var b = new SolidBrush(Color.FromArgb(Down ? 24 : Hot ? 62 : 34, 255, 255, 255))) g.FillPath(b, p); if (Ring) using (var q = new Pen(Ui.Ink, 1.6f)) g.DrawPath(q, p); }
    if (kind == 0) Ui.Heavy(g, L.T(Text).ToUpper(), h > 44 ? 21 : 16, Ui.Over(Ui.Accent), new RectangleF(16, 0, w - 32, h), 1); else Ui.Text(g, Text, h < 38 ? 14 : 16, true, Enabled ? Ui.Ink : Color.FromArgb(110, Ui.Ink2), new RectangleF(0, 0, w, h - 1), StringAlignment.Center, StringAlignment.Center); }
}

class Toggle : GlassControl {
  bool on; float pos; readonly Timer t = new Timer { Interval = 15 }; public event Action<bool> Changed; public string Glyph, Sub;
  public Toggle(string text, bool v) { Text = text; on = v; pos = v ? 1 : 0; AccessibleRole = AccessibleRole.CheckButton; Desc(); t.Tick += (s, e) => { pos += on ? .2f : -.2f; if (pos <= 0 || pos >= 1) { pos = on ? 1 : 0; t.Stop(); } Invalidate(); }; }
  void Desc() { AccessibleDescription = L.T(on ? "включено" : "выключено"); }
  public bool On { get { return on; } set { if (on == value) return; on = value; Desc(); t.Start(); if (Changed != null) Changed(on); } }
  protected override void OnClick(EventArgs e) { On = !On; base.OnClick(e); } protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) On = !On; base.OnKeyDown(e); }
  protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
  protected override void Draw(Graphics g, float w, float h) {
    if (Hot) Ui.Fill(g, new RectangleF(0, 1, w, h - 2), 14, Color.FromArgb(22, 255, 255, 255)); if (Ring) Ui.Line(g, new RectangleF(1, 2, w - 2, h - 4), 14, Ui.Ink, 1.4f);
    Ui.Text(g, Text, 17, false, on ? Ui.Ink : Ui.Ink2, new RectangleF(Glyph == null ? 10 : 46, Sub == null ? 0 : 5, w - (Glyph == null ? 68 : 104), Sub == null ? h - 1 : h / 2 - 3), StringAlignment.Near, StringAlignment.Center); if (Sub != null) Ui.Text(g, Sub, 14, false, Ui.Ink2, new RectangleF(Glyph == null ? 10 : 46, h / 2 + 1, w - 110, h / 2 - 3)); if (Glyph != null) Ui.Glyph(g, Glyph, 19, on ? Ui.Accent : Ui.Ink2, new RectangleF(8, 0, 28, h));
    Knob(g, new RectangleF(w - 54, h / 2 - 12, 44, 24), pos); }
  public static void Knob(Graphics g, RectangleF r, float pos) { pos = Math.Max(0, Math.Min(1, pos)); Ui.Fill(g, r, 24, Color.FromArgb(46, 255, 255, 255)); if (pos > 0) Ui.Fill(g, r, 24, Color.FromArgb((int)(255 * pos), Ui.Accent)); Ui.Line(g, r, 24, Color.FromArgb(70, 255, 255, 255), 1);
    using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, r.X + 3 + 20 * pos, r.Y + 3, 18, 18); }
}

class Slide : GlassControl {
  readonly int lo, hi; int v; readonly Func<int, string> fmt; public bool Row; float A { get { return Row ? Width / Z * .42f : 12; } } float B { get { return Width / Z - (Row ? 78 : 12); } } public event Action<int> Changed;
  public Slide(string text, int l, int h, int val, Func<int, string> f) { Text = text; lo = l; hi = h; v = val; fmt = f; AccessibleRole = AccessibleRole.Slider; AccessibleDescription = f(v); }
  public int Value { get { return v; } set { value = Math.Max(lo, Math.Min(hi, value)); if (value == v) return; v = value; AccessibleDescription = fmt(v); Invalidate(); if (Changed != null) Changed(v); } }
  void At(int x) { float a = A, b = B; Value = lo + (int)Math.Round((hi - lo) * Math.Max(0, Math.Min(1, (x / Z - a) / (b - a)))); }
  protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); At(e.X); } protected override void OnMouseMove(MouseEventArgs e) { if (Down) At(e.X); base.OnMouseMove(e); }
  protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value -= 5; if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value += 5; base.OnKeyDown(e); }
  protected override void Draw(Graphics g, float w, float h) {
    float a = A, b = B, y = Row ? h / 2 : h - 12; Ui.Text(g, Text, Row ? 17 : 16, false, Row ? Ui.Ink : Ui.Ink2, new RectangleF(10, 0, w - 90, Row ? h - 1 : 24), StringAlignment.Near, Row ? StringAlignment.Center : StringAlignment.Near); Ui.Text(g, fmt(v), Row ? 17 : 16, true, Ui.Ink, new RectangleF(w - 90, 0, 80, Row ? h - 1 : 24), StringAlignment.Far, Row ? StringAlignment.Center : StringAlignment.Near);
    float x = a + (b - a) * (v - lo) / (hi - lo); Ui.Fill(g, new RectangleF(a - 2, y - 3, b - a + 4, 6), 6, Color.FromArgb(50, 255, 255, 255)); if (x - a > 3) Ui.Fill(g, new RectangleF(a - 2, y - 3, x - a + 2, 6), 6, Ui.Accent);
    float d = Down ? 20 : Hot ? 19 : 17; using (var k = new SolidBrush(Color.White)) g.FillEllipse(k, x - d / 2, y - d / 2, d, d); if (Ring) using (var p = new Pen(Ui.Accent, 2)) g.DrawEllipse(p, x - d / 2, y - d / 2, d, d); }
}

// Вкладки: Kind 0 верхняя скошенная, 1 подвкладка с чертой, 2 большая плитка-набор
class Tab : GlassControl {
  readonly int kind; bool sel; public string Glyph; public Tab(string t, int k) { Text = t; kind = k; AccessibleRole = k == 2 ? AccessibleRole.RadioButton : AccessibleRole.PageTab; SetStyle(ControlStyles.StandardClick, true); }
  public bool Sel { get { return sel; } set { if (sel == value) return; sel = value; AccessibleDescription = value ? L.T("выбрано") : ""; Invalidate(); } }
  protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
  protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
  protected override void Draw(Graphics g, float w, float h) {
    var r = new RectangleF(1, 1, w - 2, h - 2); var ink = sel ? Ui.Over(Ui.Accent) : Hot ? Ui.Ink : Ui.Ink2;
    if (kind == 1) { Ui.Text(g, Text, 17, sel, sel || Hot ? Ui.Ink : Ui.Ink2, new RectangleF(0, 0, w, h - 5), StringAlignment.Center, StringAlignment.Center); if (sel) Ui.Fill(g, new RectangleF(0, h - 4, w, 4), 3, Ui.Accent); if (Ring) Ui.Line(g, new RectangleF(1, 1, w - 2, h - 8), 10, Ui.Ink, 1.2f); return; }
    if (sel) Ui.Hot(g, r, kind == 2 ? 18 : 12, Hot, Down); else if (kind == 2 || Hot) using (var p = Ui.Skew(r, kind == 2 ? 18 : 12)) using (var b = new SolidBrush(Color.FromArgb(!Enabled ? 12 : Hot ? 50 : 27, 255, 255, 255))) g.FillPath(b, p);
    if (kind == 2 && Glyph != null) using (var p = Ui.Skew(r, 18)) { var st = g.Save(); g.SetClip(p, CombineMode.Intersect); Ui.Glyph(g, Glyph, 66, Color.FromArgb(sel ? 46 : 30, sel ? ink : Color.White), new RectangleF(w - 92, -10, 80, h + 24)); g.Restore(st); }
    if (Ring) using (var p = Ui.Skew(r, kind == 2 ? 18 : 12)) using (var q = new Pen(Ui.Ink, 1.6f)) g.DrawPath(q, p);
    if (kind == 2) Ui.Heavy(g, Text, 20, Enabled ? sel ? ink : Ui.Ink : sel ? Color.FromArgb(200, ink) : Color.FromArgb(165, Ui.Ink2), new RectangleF(24, 0, w - 48, h)); else Ui.Heavy(g, L.T(Text).ToUpper(), 17, ink, new RectangleF(12, 0, w - 24, h), 1); }
}

// Область с живыми данными: перерисовывается сама, без остального окна
class Area : GlassControl {
  readonly Action<Graphics, float, float> d; Action go; public bool Plain; public Action Go { set { go = value; Cursor = Cursors.Hand; Click += (s, e) => go(); } } // по такой области можно щёлкнуть
  public Area(Action<Graphics, float, float> draw) { d = draw; TabStop = false; SetStyle(ControlStyles.Selectable, false); Cursor = Cursors.Default; }
  protected override void Draw(Graphics g, float w, float h) { if (go != null && Hot && !Plain) Ui.Fill(g, new RectangleF(0, 0, w, h), 24, Color.FromArgb(Down ? 34 : 20, 255, 255, 255)); d(g, w, h); }
}

class DarkMenu : ToolStripProfessionalRenderer {
  class Col : ProfessionalColorTable { static readonly Color B = Color.FromArgb(30, 12, 42), H = Color.FromArgb(84, 36, 108); public override Color ToolStripDropDownBackground { get { return B; } } public override Color ImageMarginGradientBegin { get { return B; } } public override Color ImageMarginGradientMiddle { get { return B; } } public override Color ImageMarginGradientEnd { get { return B; } } public override Color MenuBorder { get { return H; } } public override Color MenuItemBorder { get { return H; } } public override Color MenuItemSelected { get { return H; } } public override Color MenuItemSelectedGradientBegin { get { return H; } } public override Color MenuItemSelectedGradientEnd { get { return H; } } }
  public DarkMenu() : base(new Col()) { RoundedEdges = true; } protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Ui.Ink; base.OnRenderItemText(e); }
}

// Сообщения и вопросы в том же стиле вместо системных окошек.
class GlassMsg : GlassForm {
  GlassMsg(string text, string yes, string no) : base(L.App, "", 460, 226) {
    BarY = 160;
    try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { } Panels.Add(new RectangleF(20, 58, 420, 94)); Say(text, 38, 72, 386, 72, 16, false, Ui.Ink);
    var y = Put(new GlassButton(yes, 0), 300, 173, 140, 40); y.Click += (s, e) => { DialogResult = DialogResult.Yes; Close(); }; if (no != null) { var n = Put(new GlassButton(no, 1), 176, 173, 116, 40); n.Click += (s, e) => Close(); } AcceptButton = y; ActiveControl = y; }
  public static int Asked = -1; // в проверке окна не открываем, а считаем вопросы и отвечаем «да»
  public static bool Show(IWin32Window o, string text, string yes = "Понятно", string no = null) { if (Asked >= 0) { Asked++; return true; } using (var f = new GlassMsg(text, yes, no)) { if (o != null) f.StartPosition = FormStartPosition.CenterParent; return f.ShowDialog(o) == DialogResult.Yes; } }
}

class HueBar : GlassControl {
  public float H; public event Action Changed; public HueBar() { Text = "Оттенок"; AccessibleRole = AccessibleRole.Slider; }
  void At(float x) { float w = Width / Z; H = 360 * Math.Max(0, Math.Min(1, (x / Z - 10) / (w - 20))); Invalidate(); Changed(); }
  protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); At(e.X); } protected override void OnMouseMove(MouseEventArgs e) { if (Down) At(e.X); base.OnMouseMove(e); }
  protected override void OnKeyDown(KeyEventArgs e) { int d = e.KeyCode == Keys.Left ? -4 : e.KeyCode == Keys.Right ? 4 : 0; if (d != 0) { H = Math.Max(0, Math.Min(360, H + d)); Invalidate(); Changed(); } base.OnKeyDown(e); }
  protected override void Draw(Graphics g, float w, float h) { var r = new RectangleF(4, h / 2 - 7, w - 8, 14); using (var p = Ui.Round(r, 14)) using (var b = new LinearGradientBrush(new RectangleF(3, 0, w - 6, h), Color.Red, Color.Red, 0f)) { b.InterpolationColors = new ColorBlend(7) { Colors = new[] { Color.Red, Color.Yellow, Color.Lime, Color.Cyan, Color.Blue, Color.Magenta, Color.Red }, Positions = new[] { 0f, 1 / 6f, 2 / 6f, 3 / 6f, 4 / 6f, 5 / 6f, 1f } }; g.FillPath(b, p); }
    float x = 10 + (w - 20) * H / 360; using (var b = new SolidBrush(ColorPick.Hsv(H, 1, 1))) g.FillEllipse(b, x - 9, h / 2 - 9, 18, 18); using (var p = new Pen(Color.White, 2.5f)) g.DrawEllipse(p, x - 9, h / 2 - 9, 18, 18); }
}

class ShadeBox : GlassControl {
  public float H, Sat, Val; public event Action Changed; public ShadeBox() { Text = "Насыщенность и яркость"; AccessibleRole = AccessibleRole.Graphic; }
  void At(float x, float y) { Sat = Math.Max(0, Math.Min(1, x / Width)); Val = 1 - Math.Max(0, Math.Min(1, y / Height)); Invalidate(); Changed(); }
  protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); At(e.X, e.Y); } protected override void OnMouseMove(MouseEventArgs e) { if (Down) At(e.X, e.Y); base.OnMouseMove(e); }
  protected override void OnKeyDown(KeyEventArgs e) { float x = Sat * Width, y = (1 - Val) * Height, d = 6 * Z; if (e.KeyCode == Keys.Left) At(x - d, y); if (e.KeyCode == Keys.Right) At(x + d, y); if (e.KeyCode == Keys.Up) At(x, y - d); if (e.KeyCode == Keys.Down) At(x, y + d); base.OnKeyDown(e); }
  protected override void Draw(Graphics g, float w, float h) { var r = new RectangleF(1, 1, w - 2, h - 2); var o = new RectangleF(-1, -1, w + 2, h + 2); using (var p = Ui.Round(r, 16)) { using (var b = new LinearGradientBrush(o, Color.White, ColorPick.Hsv(H, 1, 1), 0f)) g.FillPath(b, p); using (var b = new LinearGradientBrush(o, Color.FromArgb(0, 0, 0, 0), Color.Black, 90f)) g.FillPath(b, p); } Ui.Line(g, r, 16, Color.FromArgb(Ring ? 255 : 90, 255, 255, 255), Ring ? 2 : 1);
    float x = Math.Max(9, Math.Min(w - 9, Sat * w)), y = Math.Max(9, Math.Min(h - 9, (1 - Val) * h)); using (var b = new SolidBrush(ColorPick.Hsv(H, Sat, Val))) g.FillEllipse(b, x - 8, y - 8, 16, 16); using (var p = new Pen(Color.White, 2.5f)) g.DrawEllipse(p, x - 8, y - 8, 16, 16); }
}

class ColorPick : GlassForm {
  readonly ShadeBox box; readonly HueBar hue; readonly TextBox hex; readonly Color was; public Color Value; bool mute;
  public static Color Hsv(float h, float s, float v) { h = (h % 360) / 60; int i = (int)h; float f = h - i, p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f)), r = i == 0 || i == 5 ? v : i == 1 ? q : i == 4 ? t : p, g = i == 1 || i == 2 ? v : i == 0 ? t : i == 3 ? q : p, b = i == 3 || i == 4 ? v : i == 2 ? t : i == 5 ? q : p; return Color.FromArgb(255, (int)Math.Round(r * 255), (int)Math.Round(g * 255), (int)Math.Round(b * 255)); }
  public ColorPick(Color c) : base("Свой цвет", "", 480, 416) {
    BarY = 350;
    was = c; Value = c; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; Panels.Add(new RectangleF(20, 62, 440, 278)); Fields.Add(new RectangleF(324, 206, 118, 38)); Say("Было и стало", 324, 78, 120, 24, 15); Say("Код цвета", 324, 180, 120, 24, 15);
    box = Put(new ShadeBox(), 38, 80, 266, 200); hue = Put(new HueBar(), 34, 294, 274, 30); hex = Put(new TextBox { BorderStyle = BorderStyle.None, BackColor = FieldBg, ForeColor = Ui.Ink, MaxLength = 7, AccessibleName = L.T("Код цвета") }, 338, 215, 92, 22);
    From(c); box.Changed += Pull; hue.Changed += () => { box.H = hue.H; box.Invalidate(); Pull(); }; hex.TextChanged += (s, e) => { int v; if (!mute && hex.Text.Trim().TrimStart('#').Length == 6 && int.TryParse(hex.Text.Trim().TrimStart('#'), System.Globalization.NumberStyles.HexNumber, null, out v)) { var k = Color.FromArgb(255, (v >> 16) & 255, (v >> 8) & 255, v & 255); Set(k); Value = k; Invalidate(); } };
    var no = Put(new GlassButton("Отмена", 1), 180, 363, 120, 40); no.Click += (s, e) => Close(); var ok = Put(new GlassButton("Выбрать", 0), 310, 363, 150, 40); ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); }; AcceptButton = ok; }
  void Set(Color c) { float mx = Math.Max(c.R, Math.Max(c.G, c.B)) / 255f, mn = Math.Min(c.R, Math.Min(c.G, c.B)) / 255f; box.Val = mx; box.Sat = mx == 0 ? 0 : 1 - mn / mx; if (mx > mn) box.H = hue.H = c.GetHue(); box.Invalidate(); hue.Invalidate(); }
  void From(Color c) { Set(c); mute = true; hex.Text = "#" + (c.ToArgb() & 0xFFFFFF).ToString("X6"); mute = false; }
  void Pull() { Value = Hsv(box.H, box.Sat, box.Val); mute = true; hex.Text = "#" + (Value.ToArgb() & 0xFFFFFF).ToString("X6"); mute = false; Invalidate(); }
  protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); var g = e.Graphics; Ui.Hq(g); g.ScaleTransform(Z, Z); using (var p = Ui.Round(new RectangleF(324, 106, 118, 58), 16)) { var st = g.Save(); g.SetClip(p); using (var b = new SolidBrush(was)) g.FillRectangle(b, 324, 106, 59, 58); using (var b = new SolidBrush(Value)) g.FillRectangle(b, 383, 106, 59, 58); g.Restore(st); } Ui.Line(g, new RectangleF(324, 106, 118, 58), 16, Color.FromArgb(90, 255, 255, 255), 1); }
}
