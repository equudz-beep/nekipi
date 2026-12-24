using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Net; using System.Security.Cryptography; using System.Text.RegularExpressions;

// Новые версии. Раз в день спрашиваем GitHub, какая версия последняя. Скачиваем и ставим только по кнопке.
static class Upd {
  public const string Repo = "equudz-beep/nekipi", Page = "https://github.com/" + Repo;
  const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest", From = Page + "/releases/download/";
  public class Rel { public Version V; public string Url, Sha; public long Size; public string Name { get { return V.Build > 0 ? V.ToString(3) : V.ToString(2); } } }
  public enum St { Idle, Asking, Fresh, Found, Fail, Loading, Setup }
  public static volatile St State; public static volatile Rel New; public static volatile int Pct;
  public static Version Mine { get { var v = typeof(Upd).Assembly.GetName().Version; return new Version(v.Major, v.Minor, v.Build); } }
  static string SetupName { get { return Path.GetFileNameWithoutExtension(L.Exe) + "-Setup.exe"; } }
  static HttpWebRequest Req(string u) { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(u); r.UserAgent = L.App; r.Timeout = 15000; r.ReadWriteTimeout = 20000; return r; }

  // разбор ответа GitHub. Всё, что не похоже на наш выпуск, отбрасываем
  public static Rel Parse(string json) {
    var o = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 4000000 }.DeserializeObject(json) as Dictionary<string, object>; if (o == null) return null; Func<Dictionary<string, object>, string, string> s = (d, k) => { object v; return d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; };
    if (s(o, "draft") == "True" || s(o, "prerelease") == "True") return null; var m = Regex.Match(s(o, "tag_name"), @"^v?(\d{1,4})\.(\d{1,4})(?:\.(\d{1,4}))?$"); if (!m.Success) return null; var r = new Rel { V = new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0) };
    object av; if (!o.TryGetValue("assets", out av) || !(av is object[])) return null; var a = ((object[])av).OfType<Dictionary<string, object>>().FirstOrDefault(z => s(z, "name") == SetupName); if (a == null) return null;
    r.Url = s(a, "browser_download_url"); var h = Regex.Match(s(a, "digest"), "^sha256:([0-9a-fA-F]{64})$"); if (!r.Url.StartsWith(From, StringComparison.Ordinal) || !h.Success || !long.TryParse(s(a, "size"), out r.Size) || r.Size < 100000 || r.Size > 100000000) return null; r.Sha = h.Groups[1].Value.ToLower(); return r; }

  // спросить, есть ли версия новее
  public static bool Ask() {
    if (State == St.Loading || State == St.Setup) return false; State = St.Asking;
    try { var q = Req(Api); q.Accept = "application/vnd.github+json"; using (var a = q.GetResponse()) using (var t = new StreamReader(a.GetResponseStream())) { var r = Parse(t.ReadToEnd()); if (r == null) { State = St.Fail; return false; } New = r.V > Mine ? r : null; State = New == null ? St.Fresh : St.Found; return true; } }
    catch (Exception e) { Program.Log(e); State = New != null ? St.Found : St.Fail; return false; } }

  // папка для установщика: внутри Program Files чужая программа не подменит файл между проверкой и запуском
  static string Own { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "update"); } }
  static string Dir() { try { return Directory.CreateDirectory(Own).FullName; } catch { return Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), L.App + "-" + Guid.NewGuid().ToString("N"))).FullName; } }
  public static void Tidy() { try { var f = Path.Combine(Own, SetupName); if (File.Exists(f)) File.Delete(f); if (Directory.Exists(Own) && !Directory.EnumerateFileSystemEntries(Own).Any()) Directory.Delete(Own); } catch { } }
  public static string Hash(Stream s) { using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(s).Select(b => b.ToString("x2"))); }

  // скачать, сверить размер и отпечаток, запустить. Установщик сам закроет программу и включит новую
  public static bool Get() {
    var r = New; if (r == null || State == St.Loading || State == St.Setup) return false; State = St.Loading; Pct = 0; string f = null;
    try { f = Path.Combine(Dir(), SetupName); using (var a = Req(r.Url).GetResponse()) using (var i = a.GetResponseStream()) using (var o = File.Create(f)) { var b = new byte[65536]; long n = 0; int k; while ((k = i.Read(b, 0, b.Length)) > 0) { n += k; if (n > r.Size) throw new Exception("Файл больше, чем должен быть"); o.Write(b, 0, k); Pct = (int)(100 * n / r.Size); } if (n != r.Size) throw new Exception("Файл скачался не полностью"); }
      using (var hold = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read)) { if (Hash(hold) != r.Sha) throw new Exception("Отпечаток файла не совпал"); var v = FileVersionInfo.GetVersionInfo(f); if (v.ProductName != L.App || new Version(v.FileVersion) <= Mine) throw new Exception("Это не новая версия " + L.App); State = St.Setup; Process.Start(new ProcessStartInfo(f, "/quiet") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(f) }); } return true; }
    catch (Exception e) { Program.Log(e); try { if (f != null) File.Delete(f); } catch { } State = St.Found; return false; } }
}
