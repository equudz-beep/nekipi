using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;

// Обои того человека, у которого стоит программа: своя картинка на каждом мониторе, любое расположение, слайд-шоу или просто цвет.
static class Desk {
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
  [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDesktopWallpaper {
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m, [MarshalAs(UnmanagedType.LPWStr)] string w); [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m);
    [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint i); uint GetMonitorDevicePathCount(); RECT GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string m); void SetBackgroundColor(uint c); uint GetBackgroundColor(); void SetPosition(int p); int GetPosition(); }
  [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class DesktopWallpaper { }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint p, StringBuilder s, uint f);
  public static string TestFile; public static int TestPos = 4; // только для проверочных снимков
  static void Info(Rectangle scr, out string file, out int pos, out Color back) {
    file = ""; pos = 4; back = Color.Black; if (TestFile != null) { file = TestFile; pos = TestPos; back = Color.FromArgb(20, 60, 110); return; }
    try { var o = (IDesktopWallpaper)new DesktopWallpaper(); try { pos = o.GetPosition(); uint c = o.GetBackgroundColor(); back = Color.FromArgb((int)(c & 255), (int)(c >> 8 & 255), (int)(c >> 16 & 255)); uint n = o.GetMonitorDevicePathCount(); for (uint i = 0; i < n; i++) try { var m = o.GetMonitorDevicePathAt(i); var r = o.GetMonitorRECT(m); if (r.L == scr.Left && r.T == scr.Top) { file = o.GetWallpaper(m) ?? ""; return; } } catch { } file = o.GetWallpaper(null) ?? ""; } finally { Marshal.ReleaseComObject(o); } } catch { }
    if (file == "") { var b = new StringBuilder(600); SystemParametersInfo(0x73, 600, b, 0); file = b.ToString(); } }
  public static string Stamp() { var s = new StringBuilder(); foreach (var c in Screen.AllScreens) { string f; int p; Color b; Info(c.Bounds, out f, out p, out b); s.Append(f).Append('|').Append(p).Append('|').Append(b.ToArgb()).Append('|'); try { if (File.Exists(f)) s.Append(File.GetLastWriteTimeUtc(f).Ticks); } catch { } s.Append(';'); } return s.ToString(); }
  static Image Open(string f) {
    // форматы, которые не читаются напрямую (webp, heic), Windows сама держит перекодированными
    foreach (var p in new[] { f, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper") }) try { if (!File.Exists(p)) continue; var i = Image.FromStream(new MemoryStream(File.ReadAllBytes(p))); if (Array.IndexOf(i.PropertyIdList, 0x112) >= 0) { int o = i.GetPropertyItem(0x112).Value[0]; i.RotateFlip(o == 3 ? RotateFlipType.Rotate180FlipNone : o == 6 ? RotateFlipType.Rotate90FlipNone : o == 8 ? RotateFlipType.Rotate270FlipNone : RotateFlipType.RotateNoneFlipNone); } return i; } catch { }
    return null; }
  public static Bitmap Shot(Rectangle scr) {
    string file; int pos; Color back; Info(scr, out file, out pos, out back); var b = new Bitmap(scr.Width, scr.Height, PixelFormat.Format32bppPArgb);
    using (var g = Graphics.FromImage(b)) { g.Clear(back); if (file == "") return b; using (var i = Open(file)) { if (i == null) return b; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var a = pos == 5 ? SystemInformation.VirtualScreen : scr; float x = a.X - scr.X, y = a.Y - scr.Y, w = a.Width, h = a.Height, rx = w / i.Width, ry = h / i.Height;
        using (var at = new ImageAttributes()) { at.SetWrapMode(WrapMode.TileFlipXY); Action<float, float, float, float> put = (px, py, pw, ph) => g.DrawImage(i, new[] { new PointF(px, py), new PointF(px + pw, py), new PointF(px, py + ph) }, new RectangleF(0, 0, i.Width, i.Height), GraphicsUnit.Pixel, at);
          if (pos == 1) { for (float ty = 0; ty < h; ty += i.Height) for (float tx = 0; tx < w; tx += i.Width) put(tx, ty, i.Width, i.Height); } else if (pos == 2) put(x, y, w, h); else { float r = pos == 0 ? 1 : pos == 3 ? Math.Min(rx, ry) : Math.Max(rx, ry); put(x + (w - i.Width * r) / 2, y + (h - i.Height * r) / 2, i.Width * r, i.Height * r); } } } }
    return b; }
  // маленькая копия: растянутая обратно, она даёт размытие «матового стекла»
  public static Bitmap Small(Bitmap s) { var b = new Bitmap(Math.Max(8, s.Width / 20), Math.Max(8, s.Height / 20), PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) using (var at = new ImageAttributes()) { at.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(s, new Rectangle(0, 0, b.Width, b.Height), 0, 0, s.Width, s.Height, GraphicsUnit.Pixel, at); } return b; }
  public static float Light(Bitmap small) { double t = 0; for (int y = 0; y < small.Height; y += 2) for (int x = 0; x < small.Width; x += 2) { var c = small.GetPixel(x, y); t += (.3 * c.R + .59 * c.G + .11 * c.B) / 255; } return (float)(t / (((small.Height + 1) / 2) * ((small.Width + 1) / 2))); }
  // главный цвет обоев, осветлённый так, чтобы его было видно на тёмном стекле
  public static Color Main(Bitmap small) {
    var bin = new double[36]; double all = 0; int n = 0; for (int y = 0; y < small.Height; y++) for (int x = 0; x < small.Width; x++) { var c = small.GetPixel(x, y); double mx = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0, mn = Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0, w = (mx - mn) * mx; bin[(int)(c.GetHue() / 10) % 36] += w; all += w; n++; }
    if (all / n < .02) return Color.FromArgb(214, 107, 255); int best = 0; double top = 0; for (int i = 0; i < 36; i++) { double v = bin[i] + .6 * (bin[(i + 1) % 36] + bin[(i + 35) % 36]); if (v > top) { top = v; best = i; } }
    return ColorPick.Hsv(best * 10 + 5, .56f, 1f); }
}
