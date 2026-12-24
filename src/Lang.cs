using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Reflection; using System.Text.RegularExpressions; using System.Threading;

// Языки. В коде тексты написаны по-русски, перевод подставляется при рисовании по таблице lang.txt.
static class L {
  // название программы: меняется только здесь, сборка берёт имя файла отсюда же
  public const string App = "NEKIPI", Exe = "Nekipi.exe", Old = "Живые обои", OldExe = "PcWallpaper.exe";
  public static readonly string[] Codes = { "ru", "en", "es", "pt", "de", "fr" }, Names = { "Русский", "English", "Español", "Português", "Deutsch", "Français" };
  static readonly string[] Cult = { "ru-RU", "en-US", "es-ES", "pt-BR", "de-DE", "fr-FR" };
  class Tpl { public Regex R; public string Out; public int Len; }
  static int cur; static Dictionary<string, string> map = new Dictionary<string, string>(); static List<Tpl> tpl = new List<Tpl>(); static readonly Dictionary<string, string> memo = new Dictionary<string, string>(); static readonly object lk = new object();
  public static readonly HashSet<string> Miss = new HashSet<string>(); // тексты без перевода, для проверки
  public static string Code { get { return Codes[cur]; } } public static bool Ru { get { return cur == 0; } }
  // язык Windows; русский берём и там, где он обычно понятен
  public static string System_ { get { var c = CultureInfo.InstalledUICulture.TwoLetterISOLanguageName; try { c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; } catch { } return Codes.Contains(c) ? c : new[] { "be", "kk", "ky", "uz", "tg", "hy", "az" }.Contains(c) ? "ru" : "en"; } }
  // выбранный в программе язык лежит в настройках; установщик и удаление читают его же
  public static void Boot() { string c = null; try { var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LiveWallpaper", "settings.ini"); if (File.Exists(f)) c = File.ReadAllLines(f).Where(l => l.StartsWith("lang=")).Select(l => l.Substring(5).Trim()).FirstOrDefault(); } catch { } Set(c); }
  public static void Set(string code) {
    int i = Array.IndexOf(Codes, code); if (i < 0) i = Array.IndexOf(Codes, System_); var m = new Dictionary<string, string>(); var t = new List<Tpl>();
    if (i > 0) using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("lang.txt")) using (var r = new StreamReader(s)) for (string l; (l = r.ReadLine()) != null;) { if (l == "" || l[0] == '#') continue; var a = l.Split('|'); if (a.Length <= i) continue; if (!a[0].Contains("{0}")) { m[a[0]] = a[i]; continue; }
        t.Add(new Tpl { R = new Regex("^" + Regex.Replace(Regex.Escape(a[0]), @"\\\{(\d)}", "(?<a$1>.+?)") + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant), Out = a[i], Len = Regex.Replace(a[0], @"\{\d\}", "").Length }); }
    lock (lk) { cur = i; map = m; tpl = t.OrderByDescending(z => z.Len).ToList(); memo.Clear(); } var c = CultureInfo.GetCultureInfo(Cult[i]); CultureInfo.DefaultThreadCurrentCulture = c; Thread.CurrentThread.CurrentCulture = c; }
  static bool Cyr(string s) { foreach (var c in s) if (c >= 'Ѐ' && c <= 'ӿ') return true; return false; }
  public static string T(string s) { if (cur == 0 || string.IsNullOrEmpty(s) || !Cyr(s)) return s; lock (lk) { string r; if (memo.TryGetValue(s, out r)) return r; r = Find(s, 0); if (memo.Count > 3000) memo.Clear(); return memo[s] = r; } }
  static string Find(string s, int deep) {
    string r; if (!Cyr(s)) return s; if (map.TryGetValue(s, out r)) return r; if (deep > 6) return s;
    foreach (var sep in new[] { "\n", "  ·  " }) if (s.Contains(sep)) return string.Join(sep, s.Split(new[] { sep }, StringSplitOptions.None).Select(z => Find(z, deep + 1)));
    foreach (var t in tpl) { var m = t.R.Match(s); if (m.Success) return Regex.Replace(t.Out, @"\{(\d)\}", q => Find(m.Groups["a" + q.Groups[1].Value].Value, deep + 1)); }
    Miss.Add(s); return s; }
  // дата привычным для языка видом: 24.12.2026 или 24 Dec 2026
  public static string Day(DateTime d) { return d.ToString(Ru ? "dd.MM.yyyy" : "d MMM yyyy"); } public static string DayTime(DateTime d) { return d.ToString(Ru ? "dd.MM HH:mm" : "d MMM HH:mm"); } public static string DayShort(DateTime d) { return d.ToString(Ru ? "dd.MM" : "d MMM"); }
}
