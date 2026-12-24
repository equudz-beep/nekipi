using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Runtime.InteropServices; using System.Windows.Forms;

// Список с прокруткой: колёсико, полоска справа, стрелки, PageUp/PageDown, Home/End. Строки рисует страница, выключатель справа рисуется сам, если задан Check.
class Scroller : GlassControl {
  readonly int n; readonly float rh; readonly Action<Graphics, int, float, float> row; readonly Func<int, string> name; readonly Timer t = new Timer { Interval = 15 }; readonly float[] pos; float off, to, grab = -1; int hot = -1, sel, press = -1;
  public Func<int, bool> Check; public Action<int> Hit; public Func<int, string> Note;
  public Scroller(string text, int count, float rowH, Func<int, string> nm, Action<Graphics, int, float, float> draw) { Text = text; n = count; rh = rowH; row = draw; name = nm; pos = new float[n]; AccessibleRole = AccessibleRole.List; Cursor = Cursors.Default; t.Tick += (s, e) => Step(); }
  public void Ready() { for (int i = 0; i < n; i++) pos[i] = Check != null && Check(i) ? 1 : 0; Invalidate(); }
  float View { get { return Height / Z; } } float Full { get { return n * rh; } } float Most { get { return Math.Max(0, Full - View); } } bool Bar { get { return Most > 1; } }
  public float Off { get { return to; } } public int Sel { get { return sel; } } public float RowY(int i) { return (i + .5f) * rh - to; }
  void Step() { bool go = false; if (Math.Abs(to - off) > .5f) { off += (to - off) * .34f; go = true; } else off = to; for (int i = 0; i < n; i++) { float w = Check != null && Check(i) ? 1 : 0; if (pos[i] == w) continue; pos[i] = Math.Abs(pos[i] - w) <= .2f ? w : pos[i] + (w > pos[i] ? .2f : -.2f); go = true; } if (!go) t.Stop(); Look(PointToClient(MousePosition)); Invalidate(); }
  public void Scroll(float d, bool now = false) { to = Math.Max(0, Math.Min(Most, to + d)); if (now) { off = to; Invalidate(); } else t.Start(); }
  public void Restore(int i, float o) { sel = i; Scroll(o, true); }
  public void Wheel(int delta) { Scroll(-delta / 120f * rh * 1.5f); }
  protected override void OnMouseWheel(MouseEventArgs e) { Wheel(e.Delta); var h = e as HandledMouseEventArgs; if (h != null) h.Handled = true; }
  RectangleF Thumb() { float v = View - 4, h = Math.Max(36, v * View / Full); return new RectangleF(Width / Z - 9, 2 + (v - h) * (Most > 0 ? off / Most : 0), 6, h); }
  int At(Point p) { float x = p.X / Z, y = p.Y / Z; if (x < 0 || y < 0 || y > View || x > Width / Z - (Bar ? 16 : 0)) return -1; int i = (int)((y + off) / rh); return i < n ? i : -1; }
  void Look(Point p) { int i = Hot && grab < 0 ? At(p) : -1; if (i == hot) return; hot = i; Cursor = i >= 0 && Hit != null ? Cursors.Hand : Cursors.Default; Invalidate(); }
  protected override void OnMouseMove(MouseEventArgs e) { if (grab >= 0) { var b = Thumb(); float free = View - 4 - b.Height; if (free > 0) { to = off = Math.Max(0, Math.Min(Most, (e.Y / Z - grab - 2) / free * Most)); Invalidate(); } } else Look(e.Location); base.OnMouseMove(e); }
  protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Look(new Point(-1, -1)); }
  protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return; press = At(e.Location); if (press >= 0) { sel = press; return; } if (!Bar || e.X / Z < Width / Z - 16) return; var b = Thumb(); float y = e.Y / Z; if (y >= b.Y && y <= b.Bottom) grab = y - b.Y; else Scroll((y < b.Y ? -1 : 1) * (View - rh)); Invalidate(); }
  protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); grab = -1; if (e.Button == MouseButtons.Left && press >= 0 && At(e.Location) == press) Act(press); press = -1; }
  public void Act(int i) { if (Hit == null || i < 0 || i >= n) return; sel = i; Hit(i); t.Start(); AccessibilityNotifyClients(AccessibleEvents.StateChange, i); }
  void Pick(int i) { sel = Math.Max(0, Math.Min(n - 1, i)); float y = sel * rh; if (y < to) Scroll(y - to); else if (y + rh > to + View) Scroll(y + rh - View - to); AccessibilityNotifyClients(AccessibleEvents.Focus, sel); Invalidate(); }
  protected override void OnKeyDown(KeyEventArgs e) { int pg = Math.Max(1, (int)(View / rh) - 1); var k = e.KeyCode; if (n > 0) { if (k == Keys.Down) Pick(sel + 1); else if (k == Keys.Up) Pick(sel - 1); else if (k == Keys.PageDown) Pick(sel + pg); else if (k == Keys.PageUp) Pick(sel - pg); else if (k == Keys.Home) Pick(0); else if (k == Keys.End) Pick(n - 1); else if (k == Keys.Space || k == Keys.Enter) { Act(sel); e.Handled = true; } } base.OnKeyDown(e); }
  protected override void Draw(Graphics g, float w, float h) {
    float rw = w - (Bar ? 18 : 0); for (int i = Math.Max(0, (int)(off / rh)); i < n && i * rh - off < h; i++) { var st = g.Save(); g.TranslateTransform(0, i * rh - off);
      if (Check != null) { if (i == hot) Ui.Fill(g, new RectangleF(0, 2, rw, rh - 4), 16, Color.FromArgb(24, 255, 255, 255)); else using (var p = new Pen(Color.FromArgb(20, 255, 255, 255))) g.DrawLine(p, 14, rh - .5f, rw - 14, rh - .5f); }
      if (Ring && i == sel) Ui.Line(g, new RectangleF(1, 3, rw - 2, rh - 6), 16, Ui.Ink, 1.4f); row(g, i, Check == null ? rw : rw - 74, rh); if (Check != null) Toggle.Knob(g, new RectangleF(rw - 60, rh / 2 - 12, 44, 24), pos[i]); g.Restore(st); }
    if (!Bar) return; Ui.Fill(g, new RectangleF(w - 9, 2, 6, h - 4), 6, Color.FromArgb(28, 255, 255, 255)); var b = Thumb(); Ui.Fill(g, b, 6, grab >= 0 ? Ui.Accent : Color.FromArgb(Hot ? 190 : 130, 255, 255, 255)); }
  protected override void Dispose(bool d) { if (d) t.Dispose(); base.Dispose(d); }
  // для экранного диктора: каждая строка видна отдельно
  protected override AccessibleObject CreateAccessibilityInstance() { return new Acc(this); }
  class Acc : ControlAccessibleObject { readonly Scroller o; public Acc(Scroller s) : base(s) { o = s; } public override int GetChildCount() { return o.n; } public override AccessibleObject GetChild(int i) { return i >= 0 && i < o.n ? new Item(o, i) : null; } }
  class Item : AccessibleObject { readonly Scroller o; readonly int i; public Item(Scroller s, int k) { o = s; i = k; }
    public override string Name { get { return L.T(o.name(i)); } set { } } public override string Description { get { return o.Note == null ? null : L.T(o.Note(i)); } } public override AccessibleObject Parent { get { return o.AccessibilityObject; } } public override AccessibleRole Role { get { return o.Check == null ? AccessibleRole.ListItem : AccessibleRole.CheckButton; } }
    public override AccessibleStates State { get { var s = AccessibleStates.Focusable; if (o.Check != null && o.Check(i)) s |= AccessibleStates.Checked; if (o.Focused && o.sel == i) s |= AccessibleStates.Focused; float y = i * o.rh - o.to; if (y + o.rh <= 0 || y >= o.View) s |= AccessibleStates.Offscreen; return s; } }
    public override Rectangle Bounds { get { return o.RectangleToScreen(new Rectangle(0, (int)((i * o.rh - o.to) * o.Z), o.Width, (int)(o.rh * o.Z))); } } public override string DefaultAction { get { return o.Hit == null ? null : L.T("Переключить"); } } public override void DoDefaultAction() { o.Act(i); } }
}

// Значки программ так же, как их показывает Проводник. Нет значка: плитка с первой буквой.
static class Icons {
  [StructLayout(LayoutKind.Sequential)] struct SZ { public int W, H; } [StructLayout(LayoutKind.Sequential, Size = 104)] struct BM { public int type, w, h, stride; public short planes, bpp; public IntPtr bits; public int hSize, hW, hH; }
  [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IImg { [PreserveSig] int GetImage(SZ s, int f, out IntPtr h); }
  [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IItem { void A(IntPtr a, IntPtr b, IntPtr c, out IntPtr d); void B(out IItem p); [PreserveSig] int GetDisplayName(int k, out IntPtr s); }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string p, IntPtr c, ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o); [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BM b); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
  static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
  static object Item(string p) { var g = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"); object o; return SHCreateItemFromParsingName(p, IntPtr.Zero, ref g, out o) == 0 ? o : null; }
  public static string Title(string p) { try { var o = Item(p) as IItem; IntPtr s; if (o == null || o.GetDisplayName(0, out s) != 0) return null; var r = Marshal.PtrToStringUni(s); Marshal.FreeCoTaskMem(s); return r; } catch { return null; } }
  public static Bitmap Get(string p) { if (string.IsNullOrEmpty(p)) return null; lock (cache) { Bitmap b; if (cache.TryGetValue(p, out b)) return b; try { b = Load(p); } catch (Exception e) { Program.Log(e); } if (cache.Count > 300) cache.Clear(); return cache[p] = b; } }
  public static Bitmap Load(string p) { var o = Item(p) as IImg; IntPtr h; if (o == null || o.GetImage(new SZ { W = 48, H = 48 }, 5, out h) != 0) return null;
    try { BM m; if (GetObject(h, Marshal.SizeOf(typeof(BM)), out m) == 0 || m.bits == IntPtr.Zero || m.bpp != 32) return null; var px = new byte[m.stride * m.h]; Marshal.Copy(m.bits, px, 0, px.Length); bool raw = false; for (int i = 0; i < px.Length && !raw; i += 4) raw = px[i] > px[i + 3] || px[i + 1] > px[i + 3] || px[i + 2] > px[i + 3]; // Windows отдаёт прозрачность в двух видах
      var r = new Bitmap(m.w, m.h, PixelFormat.Format32bppPArgb); using (var src = new Bitmap(m.w, m.h, m.stride, raw ? PixelFormat.Format32bppArgb : PixelFormat.Format32bppPArgb, m.bits)) using (var g = Graphics.FromImage(r)) g.DrawImageUnscaled(src, 0, 0); if (m.hH > 0) r.RotateFlip(RotateFlipType.RotateNoneFlipY); return r; } finally { DeleteObject(h); } }
  public static void Draw(Graphics g, Bitmap b, string nm, RectangleF r, bool dim = false) {
    if (b == null) { Ui.Fill(g, r, r.Width * .5f, Color.FromArgb(dim ? 26 : 46, 255, 255, 255)); if (!string.IsNullOrEmpty(nm)) Ui.Text(g, nm.Substring(0, 1).ToUpper(), r.Height * .5f, true, dim ? Ui.Ink2 : Ui.Ink, r, StringAlignment.Center, StringAlignment.Center); return; }
    lock (cache) using (var a = new ImageAttributes()) { if (dim) a.SetColorMatrix(new ColorMatrix { Matrix33 = .5f }); a.SetWrapMode(WrapMode.TileFlipXY); var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, new[] { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) }, new RectangleF(0, 0, b.Width, b.Height), GraphicsUnit.Pixel, a); g.InterpolationMode = im; } }
}
