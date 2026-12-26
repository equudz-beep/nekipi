using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Net; using System.Text; using System.Threading; using System.Windows.Forms;

// Сводка для автора: на каких компьютерах работает программа и что в ней помогает. Только с согласия человека, раз в день, со случайным номером вместо имени.
// Имена, почта, файлы, названия игр и программ, вопросы помощнику сюда не попадают.
static class Share {
  public static string Url = "https://nekipi.equudz.workers.dev"; // куда отправлять. Пусто: ничего не спрашиваем и не отправляем
  public static bool Can { get { return Url != ""; } } public static bool On { get { return Can && Cfg.Share == 1; } }
  public static string F = Path.Combine(Program.Data, "share.json"); static readonly object lk = new object();
  static string id, gone, day; static int n; static bool ov, read; static readonly string[] Kinds = { "tabs", "btn", "yes", "no" }; static readonly Dictionary<string, Dictionary<string, int>> use = Kinds.ToDictionary(k => k, k => new Dictionary<string, int>());
  static readonly System.Web.Script.Serialization.JavaScriptSerializer js = new System.Web.Script.Serialization.JavaScriptSerializer();
  public static string Id { get { lock (lk) { Load(); return id; } } } public static string Gone { get { lock (lk) { Load(); return gone; } } }

  static void Load() { if (read) return; read = true; try { if (!File.Exists(F)) return; var o = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(F)); Func<string, string> s = k => { object v; return o.TryGetValue(k, out v) ? v as string : null; }; id = s("id"); gone = s("gone"); day = s("day"); object x; if (o.TryGetValue("n", out x)) n = Convert.ToInt32(x); if (o.TryGetValue("ov", out x)) ov = Equals(x, true); foreach (var k in Kinds) if (o.TryGetValue(k, out x) && x is Dictionary<string, object>) foreach (var p in (Dictionary<string, object>)x) use[k][p.Key] = Convert.ToInt32(p.Value); } catch (Exception e) { Program.Log(e); } }
  static void Save() { try { if (id == null && gone == null) { if (File.Exists(F)) File.Delete(F); return; } var o = new Dictionary<string, object> { { "id", id }, { "gone", gone }, { "day", day }, { "n", n }, { "ov", ov } }; foreach (var k in Kinds) o[k] = use[k]; File.WriteAllText(F, js.Serialize(o)); } catch (Exception e) { Program.Log(e); } }
  static void Clear() { ov = false; foreach (var k in Kinds) use[k].Clear(); }
  public static void Forget_() { lock (lk) { read = false; id = gone = day = null; n = 0; Clear(); } next = DateTime.MinValue; } // для проверки: прочитать с диска заново

  // согласился: появляется случайный номер. Передумал: номер забываем и просим удалить всё, что уже ушло
  public static void Set(bool yes) { lock (lk) { Load(); if (yes) { if (id == null) { var b = new byte[16]; using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(b); id = string.Concat(b.Select(z => z.ToString("x2"))); n = 0; day = null; Clear(); } } else { if (id != null && n > 0) gone = id; id = null; day = null; n = 0; Clear(); } Save(); } Cfg.Share = yes ? 1 : 2; Cfg.Save(); next = DateTime.Now.AddMinutes(yes ? 10 : 0); }
  public static void Hit(string kind, string name) { if (!On) return; lock (lk) { Load(); if (id == null) return; int v; var d = use[kind]; d.TryGetValue(name, out v); if (v >= 999 || d.Count >= 40 && v == 0) return; d[name] = v + 1; Save(); } }
  public static void Overlay() { if (!On || ov) return; lock (lk) { Load(); if (id == null) return; ov = true; Save(); } }

  // что было с компьютером за сутки: только да или нет
  static List<string> Trouble(Pc p) { var l = new List<string>(); var h = Hist.Last(1440); float? c = h.Max(z => z.V[0]), g = h.Max(z => z.V[1]), m = h.Max(z => z.V[2]); if (c >= Sensors.CpuHot) l.Add("cpu"); if (g >= Sensors.GpuHot) l.Add("gpu"); if (p.Full(m)) l.Add("ram"); if (p.Free < 10) l.Add("disk"); return l; }
  static bool Temp(Snap s) { var c = s == null ? null : s.Parts.FirstOrDefault(z => z.Key == "cpu"); return c != null && c.Temp.HasValue; }
  static string Cut(string s) { s = (s ?? "").Trim(); return s.Length > 70 ? s.Substring(0, 70) : s; }
  public static string Json(Pc p, Snap s) { lock (lk) { Load(); var o = new Dictionary<string, object> { { "id", id }, { "n", n + 1 }, { "v", SettingsForm.Ver }, { "lang", L.Code }, { "win", Cut(p.Win) }, { "build", p.Build }, { "cpu", Cut(p.Cpu) }, { "gpu", Cut(p.Gpu) }, { "ram", p.RamGb }, { "laptop", p.Laptop }, { "w", p.W }, { "h", p.H }, { "hz", p.Hz }, { "temp", Temp(s) }, { "bad", Trouble(p) }, { "ov", ov } }; foreach (var k in Kinds) o[k] = use[k]; return js.Serialize(o); } }
  // то же самое словами, для окна с вопросом
  public static List<string> Lines(Pc p) { var c = new List<string>(); if (p.Cpu != "") c.Add(p.Cpu); if (p.Gpu != "") c.Add(p.Gpu); if (p.RamGb > 0) c.Add(p.RamGb + " ГБ"); if (p.W > 0) c.Add(p.W + "×" + p.H + (p.Hz > 0 ? ", " + p.Hz + " Гц" : "")); return new List<string> { "Система: " + (p.Win == "" ? "Windows" : p.Win) + ", " + L.Names[Array.IndexOf(L.Codes, L.Code)], "Компьютер: " + string.Join(", ", c), "Был ли перегрев, хватает ли памяти и места", "Какие вкладки и кнопки NEKIPI ты открываешь", "Какие ответы помощника помогли", "Случайный номер вместо имени" }; }

  static bool Post(string path, string body) { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(Url + path); r.Method = "POST"; r.ContentType = "application/json"; r.UserAgent = L.App; r.Timeout = 15000; r.ReadWriteTimeout = 15000; r.AllowAutoRedirect = false; var b = Encoding.UTF8.GetBytes(body); using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); using (var a = (HttpWebResponse)r.GetResponse()) return a.StatusCode == HttpStatusCode.OK; }
  public static bool Send(Pc p, Snap s) {
    string g, me; lock (lk) { Load(); g = gone; me = id; } if (g != null) { if (!Post("/v1/forget", js.Serialize(new Dictionary<string, object> { { "id", g } }))) return false; lock (lk) { gone = null; Save(); } }
    if (!On || me == null || day == DateTime.Today.ToString("yyyy-MM-dd")) return true; string body; Dictionary<string, Dictionary<string, int>> sent; lock (lk) { body = Json(p, s); sent = use.ToDictionary(k => k.Key, k => new Dictionary<string, int>(k.Value)); }
    if (!Post("/v1/day", body)) return false; lock (lk) { if (id != me) { if (id == null && gone == null) { gone = me; Save(); } return true; } n++; day = DateTime.Today.ToString("yyyy-MM-dd"); ov = false; foreach (var k in Kinds) foreach (var z in sent[k]) { int v = use[k][z.Key] - z.Value; if (v > 0) use[k][z.Key] = v; else use[k].Remove(z.Key); } Save(); } return true; }

  // зовут раз в секунду. Первая сводка через 10 минут после запуска, потом раз в день; нет интернета: ещё раз через 3 часа
  static DateTime next = DateTime.MinValue, born = DateTime.Now; static volatile bool busy;
  public static void Beat(Func<Snap> snap) { if (!Can || busy || DateTime.Now < next) return; if (Cfg.Share != 1 && Gone == null) { next = DateTime.Now.AddMinutes(1); return; } if (next == DateTime.MinValue && Gone == null) { next = born.AddMinutes(10); return; } busy = true; next = DateTime.Now.AddHours(3); new Thread(() => { try { var s = snap(); Send(Pc.Read(s), s); } catch (WebException) { } catch (Exception e) { Program.Log(e); } busy = false; }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start(); }
}

// Вопрос о согласии. Кнопки равны, без согласия ничего не уходит, закрытие окна значит «нет».
class ShareAsk : GlassForm {
  public ShareAsk(Pc p, bool ask) : base(L.App, "", 620, 480) {
    BarY = 412; Panels.Add(new RectangleF(20, 62, 580, 334)); Say(ask ? "Поможешь сделать NEKIPI лучше?" : "Что отправляется автору", 42, 76, 536, 30, 21, true); Say(ask ? "Можно раз в день отправлять автору короткую сводку:" : Cfg.Share == 1 ? "Раз в день, пока включено:" : "Сейчас ничего. Если включить, раз в день уйдёт это:", 42, 108, 536, 24, 15.5f);
    var l = Share.Lines(p); for (int i = 0; i < l.Count; i++) { Say("•", 42, 138 + i * 26, 16, 24, 16, true, Ui.Accent); Say(l[i], 58, 138 + i * 26, 524, 24, 15.5f, false, Ui.Ink); }
    Say("Не уйдёт никогда", 42, 304, 536, 24, 15.5f, true, Ui.Accent); Say("Имя, почта, файлы, названия игр и программ, вопросы помощнику.", 42, 327, 536, 22, 15.5f, false, Ui.Ink); Say("Передумать можно в любой момент: «Программа» → «Настройки». Тогда всё, что уже ушло, удалится.", 42, 350, 536, 42, 14);
    if (!ask) { var k = Put(new GlassButton("Понятно", 0), 440, 426, 160, 40); k.Click += (s, e) => Close(); AcceptButton = k; ActiveControl = k; return; }
    var no = Put(new GlassButton("Не делиться", 1), 230, 426, 180, 40); no.Click += (s, e) => Close(); var y = Put(new GlassButton("Делиться", 1), 420, 426, 180, 40); y.Click += (s, e) => { DialogResult = DialogResult.Yes; Close(); }; ActiveControl = no; }
}
