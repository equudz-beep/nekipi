using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.IO.Compression; using System.Linq; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using Microsoft.Win32;
[assembly: AssemblyTitle(L.App + " Setup")] [assembly: AssemblyProduct(L.App)] [assembly: AssemblyVersion("1.8.0.0")]

static class Core {
  public const string Name = L.App, Exe = L.Exe, Un = "Uninstall.exe", Reg = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PcLiveWallpaper";
  public static string DefDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name); } }
  static string Lnk(Environment.SpecialFolder f, string n) { return Path.Combine(Environment.GetFolderPath(f), n + ".lnk"); }
  static string Startup { get { return Lnk(Environment.SpecialFolder.Startup, Name); } }
  static string Desk { get { return Lnk(Environment.SpecialFolder.DesktopDirectory, Name); } }
  static string Menu { get { return Lnk(Environment.SpecialFolder.Programs, Name); } }
  // при обновлении повторяем прежний выбор: какие ярлыки были, те и останутся
  public static bool HadDesk { get { return Installed == null || File.Exists(Desk) || File.Exists(Lnk(Environment.SpecialFolder.DesktopDirectory, L.Old)); } }
  public static bool HadAuto { get { return Installed == null || File.Exists(Startup) || File.Exists(Lnk(Environment.SpecialFolder.Startup, L.Old)); } }
  // куда ставить: туда же, а папку со старым названием меняем на новую рядом
  public static string Target { get { var d = Installed; if (d == null) return DefDir; d = d.TrimEnd('\\'); return Path.GetFileName(d) == L.Old ? Path.Combine(Path.GetDirectoryName(d), Name) : d; } }
  public static string Installed { get { using (var k = Registry.LocalMachine.OpenSubKey(Reg)) return k == null ? null : k.GetValue("InstallLocation") as string; } }
  public static bool HasDriver { get { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO")) return k != null; } }
  static ZipArchive Zip() { return new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")); }
  static int Run(string f, string a) { using (var p = Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(15000); return p.HasExited ? p.ExitCode : -1; } }
  static void Link(string file, string dir) { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l = sh.CreateShortcut(file); l.TargetPath = Path.Combine(dir, Exe); l.WorkingDirectory = dir; l.Save(); }
  // закрываем только нашу программу: сначала просим, потом завершаем
  static Process[] Ours { get { return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe)).Concat(Process.GetProcessesByName(Path.GetFileNameWithoutExtension(L.OldExe))).ToArray(); } }
  public static void Stop() {
    try { EventWaitHandle h; if (EventWaitHandle.TryOpenExisting("PcLiveWallpaperExit", out h)) using (h) h.Set(); } catch { }
    for (int i = 0; i < 16 && Ours.Length > 0; i++) Thread.Sleep(250);
    foreach (var p in Ours) try { p.Kill(); p.WaitForExit(3000); } catch { } }
  public static void Install(string dir, bool desk, bool auto, Action<int> step) {
    dir = Path.GetFullPath(dir); var prev = Installed; Stop(); step(10); Directory.CreateDirectory(dir); long size = 0;
    using (var z = Zip()) { int n = 0; foreach (var e in z.Entries) { var f = Path.Combine(dir, e.Name); e.ExtractToFile(f, true); size += e.Length; step(10 + 60 * ++n / z.Entries.Count); } }
    var me = Application.ExecutablePath; if (!string.Equals(me, Path.Combine(dir, Un), StringComparison.OrdinalIgnoreCase)) File.Copy(me, Path.Combine(dir, Un), true); size += new FileInfo(me).Length;
    // задание без расписания: даёт запуск с правами администратора без окна подтверждения. Только в Program Files, куда чужая программа не сможет подложить файл.
    bool safe = dir.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\", StringComparison.OrdinalIgnoreCase);
    Run("schtasks.exe", "/delete /tn \"" + Name + "\" /f");
    if (safe) { var x = Path.GetTempFileName(); Func<string, string> q = System.Security.SecurityElement.Escape;
      File.WriteAllText(x, "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Triggers/><Principals><Principal id=\"A\"><UserId>" + q(System.Security.Principal.WindowsIdentity.GetCurrent().Name) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><AllowStartOnDemand>true</AllowStartOnDemand><Priority>7</Priority></Settings><Actions Context=\"A\"><Exec><Command>" + q(Path.Combine(dir, Exe)) + "</Command><WorkingDirectory>" + q(dir) + "</WorkingDirectory></Exec></Actions></Task>", System.Text.Encoding.Unicode);
      int rc = Run("schtasks.exe", "/create /tn \"" + Name + "\" /xml \"" + x + "\" /f"); File.Delete(x); if (rc != 0) throw new Exception("Не удалось создать задание запуска, код " + rc); }
    step(80); Link(Menu, dir); if (desk) Link(Desk, dir); else if (File.Exists(Desk)) File.Delete(Desk); if (auto) Link(Startup, dir); else if (File.Exists(Startup)) File.Delete(Startup);
    using (var k = Registry.LocalMachine.CreateSubKey(Reg)) { var u = "\"" + Path.Combine(dir, Un) + "\" /uninstall"; k.SetValue("DisplayName", Name); k.SetValue("DisplayVersion", "1.8.0"); k.SetValue("DisplayIcon", Path.Combine(dir, Exe)); k.SetValue("InstallLocation", dir); k.SetValue("UninstallString", u); k.SetValue("QuietUninstallString", u + " /quiet"); k.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord); }
    Tidy(prev, dir); step(100); }
  // убираем следы прежней установки: старое название и прежнюю папку, только свои файлы
  static void Tidy(string prev, string dir) {
    Run("schtasks.exe", "/delete /tn \"" + L.Old + "\" /f"); foreach (var f in new[] { Environment.SpecialFolder.Startup, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs }) { var l = Lnk(f, L.Old); if (File.Exists(l)) try { File.Delete(l); } catch { } }
    if (prev == null) return; prev = Path.GetFullPath(prev).TrimEnd('\\'); bool same = string.Equals(prev, dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    Wipe(prev, same ? new List<string> { L.OldExe, L.OldExe + ".config" } : Files().Concat(new[] { L.OldExe, L.OldExe + ".config" }).ToList()); }
  static List<string> Files() { using (var z = Zip()) return z.Entries.Select(e => e.Name).Concat(new[] { Un }).ToList(); }
  static void Wipe(string dir, List<string> names) {
    foreach (var n in names) { var f = Path.Combine(dir, n); for (int i = 0; i < 10 && File.Exists(f); i++) try { File.Delete(f); } catch { Thread.Sleep(300); } }
    try { if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch { } }
  public static void Launch(string dir) { if (Run("schtasks.exe", "/run /tn \"" + Name + "\"") != 0) Process.Start(new ProcessStartInfo(Path.Combine(dir, Exe)) { WorkingDirectory = dir }); }
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool MoveFileEx(string a, string b, int f);
  // удаляем только свои файлы; папку убираем, если она осталась пустой
  public static void Remove(string dir) {
    Stop(); Run("schtasks.exe", "/delete /tn \"" + Name + "\" /f"); foreach (var l in new[] { Startup, Desk, Menu }) if (File.Exists(l)) File.Delete(l);
    Wipe(dir, Files());
    var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LiveWallpaper"); foreach (var n in new[] { "settings.ini", "log.txt", "history.csv", "games.csv" }) { var f = Path.Combine(data, n); if (File.Exists(f)) File.Delete(f); } if (Directory.Exists(data) && !Directory.EnumerateFileSystemEntries(data).Any()) Directory.Delete(data);
    Registry.LocalMachine.DeleteSubKeyTree(Reg, false); MoveFileEx(Application.ExecutablePath, null, 4); }
}

class Wizard : GlassForm {
  readonly TextBox path; readonly Toggle desk, auto, run; readonly GlassButton browse, next, cancel, drv; int page, pct; bool busy; string state = "";
  public Wizard(int at = 0) : base(L.App, "установка", 660, 456) {
    BarY = 384;
    Ui.Accent = Desk.Main(Soft); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    path = Put(new TextBox { Text = Core.Target, BackColor = FieldBg, ForeColor = Ui.Ink, BorderStyle = BorderStyle.None, AccessibleName = L.T("Папка установки") }, 54, 219, 420, 24); browse = Put(new GlassButton("Обзор…", 1), 500, 209, 110, 40);
    browse.Click += (s, e) => { using (var d = new FolderBrowserDialog()) if (d.ShowDialog(this) == DialogResult.OK) path.Text = Path.GetFileName(d.SelectedPath.TrimEnd('\\')) == Core.Name ? d.SelectedPath : Path.Combine(d.SelectedPath, Core.Name); };
    desk = Put(new Toggle("Ярлык на рабочем столе", Core.HadDesk), 40, 296, 285, 40); auto = Put(new Toggle("Включать с Windows", Core.HadAuto), 335, 296, 285, 40); run = Put(new Toggle("Запустить сейчас", true), 40, 296, 285, 40);
    drv = Put(new GlassButton("Открыть сайт PawnIO", 1), 50, 232, 220, 40); drv.Click += (s, e) => Process.Start("https://pawnio.eu/");
    cancel = Put(new GlassButton("Отмена", 1), 346, 399, 120, 42); next = Put(new GlassButton("Установить", 0), 474, 399, 168, 42); AcceptButton = next; next.Click += (s, e) => Next(); cancel.Click += (s, e) => Close(); FormClosing += (s, e) => { if (busy) e.Cancel = true; }; Page(at); ActiveControl = next; }
  void Page(int i) {
    page = i; Panels.Clear(); Fields.Clear(); Texts.Clear(); Panels.Add(new RectangleF(20, 62, 620, 306)); path.Visible = browse.Visible = desk.Visible = auto.Visible = i == 0; run.Visible = i == 2; drv.Visible = i == 2 && !Core.HasDriver; cancel.Visible = i == 0; next.Visible = i != 1;
    if (i == 0) { Say("Состояние компьютера прямо на обоях", 50, 82, 560, 34, 25, true); Say("Температура, нагрузка и интернет с простой оценкой: хорошо, нормально или плохо.", 50, 122, 540, 48, 16); Say("Куда установить", 50, 182, 300, 24, 16); Fields.Add(new RectangleF(42, 209, 446, 40)); Say("В другой папке может не показываться температура процессора.", 50, 258, 570, 24, 14); }
    if (i == 1) { Say("Устанавливаю", 50, 82, 560, 34, 25, true); }
    if (i == 2) { next.Text = "Готово"; Say("Готово, программа установлена", 50, 82, 560, 34, 25, true); Say("Настройки открываются двойным щелчком по значку у часов.", 50, 124, 560, 26, 16); if (!Core.HasDriver) Say("Чтобы видеть температуру процессора, поставь бесплатный драйвер PawnIO с официального сайта, потом перезапусти программу.", 50, 166, 550, 52, 16); }
    if (IsHandleCreated) Compose(); }
  protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); if (page != 1) return; var g = e.Graphics; Ui.Hq(g); g.ScaleTransform(Z, Z); Ui.Fill(g, new RectangleF(50, 190, 560, 12), 12, Color.FromArgb(50, 255, 255, 255)); if (pct > 2) Ui.Fill(g, new RectangleF(50, 190, 5.6f * pct, 12), 12, Ui.Accent); Ui.Text(g, state, 16, false, Ui.Ink2, new RectangleF(50, 214, 400, 26)); Ui.Text(g, pct + "%", 16, true, Ui.Ink, new RectangleF(510, 214, 100, 26), StringAlignment.Far); }
  void Next() {
    if (page == 2) { if (run.On) try { Core.Launch(path.Text); } catch (Exception x) { GlassMsg.Show(this, x.Message); } Close(); return; } if (busy) return;
    var dir = path.Text.Trim(); if (dir.Length < 4 || !Path.IsPathRooted(dir)) { GlassMsg.Show(this, "Укажи полный путь к папке."); return; } path.Text = dir; bool d = desk.On, a = auto.On; busy = true; Page(1);
    var th = new Thread(() => { Exception err = null; try { Core.Install(dir, d, a, p => BeginInvoke((Action)(() => { pct = p; state = p < 70 ? "Копирую файлы" : "Настраиваю запуск"; Invalidate(); }))); } catch (Exception x) { err = x; }
      BeginInvoke((Action)(() => { busy = false; if (err != null) { Page(0); GlassMsg.Show(this, "Установка не удалась: " + err.Message); } else Page(2); })); }); th.SetApartmentState(ApartmentState.STA); th.Start(); }
}

static class Entry {
  [STAThread] static int Main(string[] a) {
    Application.EnableVisualStyles(); var la = a.FirstOrDefault(z => z.StartsWith("lang=")); a = a.Where(z => z != la).ToArray(); if (la != null) L.Set(la.Substring(5)); else L.Boot(); if (a.Length == 4 && a[0] == "--ui") { Desk.TestFile = a[2]; Desk.TestPos = int.Parse(a[3]); for (int i = 0; i < 3; i++) GlassForm.Test(new Wizard(i), a[1] + "-setup" + i + ".png"); File.WriteAllLines(a[1] + "-setupmiss.txt", L.Miss.ToArray()); Environment.Exit(0); } bool quiet = a.Contains("/quiet"); var me = Application.ExecutablePath;
    try {
      if (a.Contains("/uninstall")) { var dir = Core.Installed; if (dir == null) { if (!quiet) GlassMsg.Show(null, "Программа уже удалена."); return 0; }
        if (string.Equals(Path.GetDirectoryName(me), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) { if (!quiet && !GlassMsg.Show(null, "Удалить " + L.App + " и настройки программы?", "Удалить", "Отмена")) return 1; var td = Path.Combine(Path.GetTempPath(), "LiveWallpaperUn-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(td); var t = Path.Combine(td, "Uninstall.exe"); File.Copy(me, t); Process.Start(new ProcessStartInfo(t, "/uninstall" + (quiet ? " /quiet" : "")) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }); return 0; }
        Core.Remove(dir); if (!quiet) GlassMsg.Show(null, "Программа удалена."); return 0; }
      if (quiet) { var dir = Core.Target; try { Core.Install(dir, Core.HadDesk, Core.HadAuto, p => { }); } finally { if (File.Exists(Path.Combine(dir, Core.Exe))) Core.Launch(dir); } return 0; }
      Application.Run(new Wizard()); return 0;
    } catch (Exception e) { if (!quiet) GlassMsg.Show(null, e.Message); return 2; } }
}
