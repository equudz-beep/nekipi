using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Threading;

// Главный совет: один, самый важный, с доказательством. Помнит, как компьютер вёл себя раньше, замечает перемены и проверяет, помог ли совет.
// Правила смотрят только на то, что им передали, поэтому их можно проверить на выдуманных данных. Мало данных: молчим.
static class Coach {
  public class Tip { public string Key, Text, Proof = "", Btn, Act; public Lv L; public int Sure; public bool Can; } // Sure: 0 точно, 1 похоже. Can: результат можно измерить, поэтому есть кнопка «Я сделал»
  public class Day { public DateTime D; public float? Cpu, Gpu, Free, Wear; public int CpuN, GpuN; public string Drv = "", Build = ""; } // Cpu и Gpu: средняя температура под нагрузкой за день, N: сколько минут нагрузки
  public class Did { public string Key; public DateTime At; public float Was; public bool Hide; } // что человек сделал или скрыл
  public static readonly string[] Sures = { "Точно", "Похоже" };
  public static string Say(Tip t) { return t.Proof == "" ? "" : L.T(Sures[t.Sure]) + ": " + L.T(t.Proof); }

  // --- правила
  static float? Mean(IEnumerable<float?> l) { var a = l.Where(v => v.HasValue).ToArray(); return a.Length == 0 ? (float?)null : a.Average(); }
  static float? Heat(IEnumerable<Day> l, bool gpu, int need) { var a = l.Where(d => gpu ? d.Gpu.HasValue && d.GpuN >= 15 : d.Cpu.HasValue && d.CpuN >= 15).ToArray(); return a.Length < need ? (float?)null : Mean(a.Select(d => gpu ? d.Gpu : d.Cpu)); }
  // во сколько раз и на что смотреть, чтобы понять, помог ли совет
  public static float? Metric(string key, List<Day> days, List<Games.G> games, DateTime from, DateTime to, int need) {
    var l = days.Where(d => d.D >= from.Date && d.D < to.Date).ToArray(); if (key == "heat-cpu" || key == "heat-gpu") return Heat(l, key == "heat-gpu", need); if (key == "disk") { var q = l.LastOrDefault(d => d.Free.HasValue); return q == null ? null : q.Free; }
    if (key.StartsWith("game:")) { var g = games.Where(z => z.Name == key.Substring(5) && z.Secs >= 300 && z.Start >= from && z.Start < to).ToArray(); return g.Length == 0 ? (float?)null : g.Average(z => Why.Rate(z)); } return null; }
  static string D(float v) { return v.ToString("0"); }
  static string DaysSay(int n) { return n < 14 ? n + " дн." : n / 7 + " нед."; }

  public static List<Tip> All(Pc p, List<Day> days, List<Games.G> games, List<Did> did, int goal, List<Doctor.Item> items, DateTime now) {
    var l = new List<Tip>(); days = days.OrderBy(d => d.D).ToList(); Func<Lv, string, string, string, int, string, string, bool, Tip> add = (lv, key, text, proof, sure, btn, act, can) => { var t = new Tip { L = lv, Key = key, Text = text, Proof = proof ?? "", Sure = sure, Btn = btn, Act = act, Can = can }; l.Add(t); return t; };
    // помог ли прошлый совет: сравниваем, что было до и что стало после. Нужны хотя бы два дня
    foreach (var d in did.Where(z => !z.Hide && (now - z.At).TotalDays >= 1 && (now - z.At).TotalDays <= 14)) { var v = Metric(d.Key, days, games, d.Key.StartsWith("game:") ? d.At : d.At.AddDays(1), now.AddDays(1), d.Key.StartsWith("heat") ? 2 : 1); if (!v.HasValue) continue; float df = v.Value - d.Was; bool heat = d.Key.StartsWith("heat"), disk = d.Key == "disk", good = heat ? df <= -3 : disk ? df >= 3 : v < d.Was * .6f;
      var was = heat ? "было " + D(d.Was) + "°, стало " + D(v.Value) + "°." : disk ? "было свободно " + D(d.Was) + "%, стало " + D(v.Value) + "%." : "рывков за 10 минут было " + D(d.Was) + ", стало " + D(v.Value) + "."; add(good ? Lv.Good : Lv.Mid, "done:" + d.Key, good ? "Совет помог" : "Пока лучше не стало", was, 0, null, null, false); }

    // железо: первые бесплатные шаги из советов, сначала срочные
    foreach (var r in Advice.Rows(p, 0).Where(z => z.L == Lv.Bad || z.L == Lv.Mid).OrderBy(z => z.L == Lv.Bad ? 0 : 1)) { var s = r.Steps.OrderBy(z => z.Cost).FirstOrDefault(); if (s == null) continue; bool hot = r.Name == "Охлаждение", disk = r.Name == "Диск" && s.Text.StartsWith("Освободи"); add(r.L, hot ? p.GpuHot > p.CpuHot ? "heat-gpu" : "heat-cpu" : disk ? "disk" : "part:" + r.Name + ":" + s.Topic, s.Text, s.Proof, 0, s.Btn ?? (hot ? "График" : "Подробнее"), s.Act ?? (hot ? "page:Состояние/История" : "page:Проверка/Что докупить"), hot || disk); }
    if (items != null) foreach (var n in new[] { "Сбои железа", "Внезапные выключения", "Драйверы", "Перезагрузка", "Защита" }) { var z = items.FirstOrDefault(y => y.Name == n && (y.L == Lv.Bad || y.L == Lv.Mid)); if (z != null) add(n == "Перезагрузка" || n == "Драйверы" || n == "Защита" ? Lv.Mid : z.L, "item:" + n, n == "Сбои железа" ? "Верни обычные настройки, если есть разгон" : n == "Внезапные выключения" ? "Узнай, почему компьютер выключался" : n == "Драйверы" ? "Поставь недостающий или свежий драйвер" : n == "Перезагрузка" ? "Перезагрузи компьютер" : "Включи антивирус", z.Text, 0, z.Btn, z.Act, false); }

    // последняя игра с рывками
    var g0 = games.OrderByDescending(z => z.Start).FirstOrDefault(z => z.Secs >= 300); if (g0 != null && (now - g0.Start).TotalDays <= 7 && g0.Cause != "" && Why.Rate(g0) >= 3) { var m = Why.More(g0); add(Why.Level(g0), "game:" + g0.Name, Why.Steps(g0)[0], "в «" + g0.Name + "» рывков за 10 минут: " + D(Why.Rate(g0)) + ".", 1, "Игры", "page:Состояние/Игры", true); }

    // как обычно: последние дни против прошлых недель, при одинаковой нагрузке
    foreach (bool gpu in new[] { false, true }) { float? was = Heat(days.Where(d => d.D < now.Date.AddDays(-6) && d.D >= now.Date.AddDays(-45)), gpu, 3), cur = Heat(days.Where(d => d.D >= now.Date.AddDays(-3)), gpu, 2); if (!(cur - was >= 7) || cur < 65 || l.Any(z => z.Key == (gpu ? "heat-gpu" : "heat-cpu"))) continue; add(Lv.Mid, gpu ? "heat-gpu" : "heat-cpu", "Почисти пыль и проверь, что все вентиляторы крутятся.", (gpu ? "видеокарта под нагрузкой обычно " : "процессор под нагрузкой обычно ") + D(was.Value) + "°, а последние дни " + D(cur.Value) + "°.", 1, "График", "page:Состояние/История", true); }

    // перемены после обновления: одни и те же игры до и после
    for (int i = days.Count - 1; i > 0; i--) { if ((now - days[i].D).TotalDays > 21) break; var a = days.Take(i).LastOrDefault(d => d.Drv != ""); var b = days[i]; if (a == null || b.Drv == "") continue; bool drv = a.Drv != b.Drv, win = a.Build != b.Build && a.Build != "" && b.Build != ""; if (!drv && !win) continue;
      foreach (var n in games.Select(z => z.Name).Distinct()) { var x = games.Where(z => z.Name == n && z.Secs >= 600 && z.Fps > 0).ToArray(); var o = x.Where(z => z.Start < b.D && (b.D - z.Start).TotalDays <= 45).ToArray(); var u = x.Where(z => z.Start >= b.D.AddDays(1)).ToArray(); if (o.Length < 2 || u.Length < 2) continue; float fo = (float)o.Average(z => z.Fps), fu = (float)u.Average(z => z.Fps); if (fu > fo * .87f) continue;
        add(Lv.Mid, "drv:" + b.Drv + b.Build, drv ? "Попробуй прошлую версию драйвера видеокарты" : "Проверь, нет ли нового обновления Windows", (drv ? "после обновления драйвера" : "после обновления Windows") + " в «" + n + "» кадров было " + D(fo) + ", стало " + D(fu) + ".", 1, drv ? "Драйверы" : "Открыть", drv ? "page:Проверка/Драйверы" : "ms-settings:windowsupdate", false); break; } break; }

    // предупредить заранее: место и ресурс диска
    var fr = days.Where(d => d.Free.HasValue && (now - d.D).TotalDays <= 30).ToArray(); if (fr.Length >= 7 && (fr.Last().D - fr[0].D).TotalDays >= 7 && fr.Last().Free >= 7) { double left = End(fr.Select(d => new KeyValuePair<double, double>((d.D - fr[0].D).TotalDays, d.Free.Value - 5)).ToArray()); if (left < 45 && !l.Any(z => z.Key == "disk")) add(Lv.Mid, "disk", "Освободи место на диске заранее", "место закончится примерно через " + DaysSay(Math.Max(1, (int)left)) + " Сейчас свободно " + D(fr.Last().Free.Value) + "%.", 1, "Очистка", "page:Порядок/Очистка", true); }
    var wr = days.Where(d => d.Wear.HasValue).ToArray(); if (wr.Length >= 20 && (wr.Last().D - wr[0].D).TotalDays >= 30 && wr.Last().Wear >= 50) { double left = End(wr.Select(d => new KeyValuePair<double, double>((d.D - wr[0].D).TotalDays, 100 - d.Wear.Value)).ToArray()); if (left < 200) add(Lv.Mid, "wear", "Копируй важные файлы на другой диск", "ресурс диска закончится примерно через " + DaysSay((int)left), 1, null, null, false); }

    // запас и желания человека: только если всё хорошо
    var last = games.Where(z => z.Secs >= 300 && (now - z.Start).TotalDays <= 14).OrderByDescending(z => z.Start).ToArray(); var g1 = last.FirstOrDefault(); if (g1 != null && g1.Fps > 0) {
      if (goal == 2 && Advice.Rich(p, g1) && g1.GpuL < 75 && g1.GpuL > 20) add(Lv.Good, "goal:" + g1.Name, "Можно поднять графику в «" + g1.Name + "»", "кадров " + g1.Fps + ", видеокарта занята только на " + D(g1.GpuL) + "%.", 1, "Игры", "page:Состояние/Игры", false);
      else if (goal == 1 && p.Hz > 0 && g1.Fps > p.Hz * 1.1f) add(Lv.Good, "goal:" + g1.Name, "Ограничь кадры в «" + g1.Name + "» до " + p.Hz + ": станет тише", "кадров " + g1.Fps + ", а экран показывает " + p.Hz + ".", 0, "Игры", "page:Состояние/Игры", false);
      else if (goal == 0 && g1.Low > 0 && g1.Low < g1.Fps * .5f && Why.Rate(g1) >= 1 && Why.Rate(g1) < 3) add(Lv.Good, "goal:" + g1.Name, "Поставь в игре ограничение кадров чуть ниже частоты экрана.", "в «" + g1.Name + "» обычно " + g1.Fps + " кадров, а в тяжёлых местах " + g1.Low + ".", 1, "Игры", "page:Состояние/Игры", false); }

    // скрытое не показываем 30 дней, сделанное две недели: пока проверяем
    l.RemoveAll(t => did.Any(z => z.Key == t.Key && (now - z.At).TotalDays < (z.Hide ? 30 : 14))); return l.OrderBy(t => t.L == Lv.Bad ? 0 : t.Key.StartsWith("done:") ? 1 : t.L == Lv.Mid ? 2 : 3).ToList(); }
  // через сколько дней прямая дойдёт до нуля
  static double End(KeyValuePair<double, double>[] a) { double mx = a.Average(z => z.Key), my = a.Average(z => z.Value), s = a.Sum(z => (z.Key - mx) * (z.Key - mx)); if (s <= 0) return 9999; double k = a.Sum(z => (z.Key - mx) * (z.Value - my)) / s; return k >= -.01 ? 9999 : Math.Max(0, a.Last().Value / -k); }

  // --- память: одна строка в день, хранится 400 дней
  static readonly string DaysF = Path.Combine(Program.Data, "days.csv"), DidF = Path.Combine(Program.Data, "advice.txt"); static readonly object lk = new object(); static List<Day> days; static List<Did> did; static readonly CultureInfo I = CultureInfo.InvariantCulture;
  static float? N(string s) { float v; return float.TryParse(s, NumberStyles.Float, I, out v) ? v : (float?)null; } static string S(float? v) { return v.HasValue ? v.Value.ToString("0.#", I) : ""; }
  public static string Line(Day d) { return string.Join(";", d.D.ToString("yyyy-MM-dd"), S(d.Cpu), d.CpuN, S(d.Gpu), d.GpuN, S(d.Free), S(d.Wear), d.Drv, d.Build); }
  public static Day Parse(string s) { var a = s.Split(';'); DateTime t; if (a.Length < 9 || !DateTime.TryParseExact(a[0], "yyyy-MM-dd", I, DateTimeStyles.None, out t)) return null; return new Day { D = t, Cpu = N(a[1]), CpuN = (int)(N(a[2]) ?? 0), Gpu = N(a[3]), GpuN = (int)(N(a[4]) ?? 0), Free = N(a[5]), Wear = N(a[6]), Drv = a[7], Build = a[8] }; }
  static void Load() { if (days != null) return; days = new List<Day>(); did = new List<Did>(); if (Desk.TestFile != null) return; try { if (File.Exists(DaysF)) days = File.ReadAllLines(DaysF).Select(Parse).Where(z => z != null).GroupBy(z => z.D).Select(z => z.Last()).ToList(); if (File.Exists(DidF)) foreach (var s in File.ReadAllLines(DidF)) { var a = s.Split('\t'); DateTime t; if (a.Length >= 4 && DateTime.TryParse(a[1], I, DateTimeStyles.None, out t) && (DateTime.Now - t).TotalDays < 60) did.Add(new Did { Key = a[0], At = t, Was = N(a[2]) ?? 0, Hide = a[3] == "1" }); } } catch (Exception e) { Program.Log(e); } }
  static void Save() { if (Desk.TestFile != null) return; try { File.WriteAllLines(DaysF, days.OrderBy(z => z.D).Skip(Math.Max(0, days.Count - 400)).Select(Line)); File.WriteAllLines(DidF, did.Select(z => z.Key.Replace('\t', ' ') + "\t" + z.At.ToString("s", I) + "\t" + S(z.Was) + "\t" + (z.Hide ? "1" : "0"))); } catch (Exception e) { Program.Log(e); } }
  // минуты истории складываем в дни. Нагрузка: процессор от 40%, видеокарта от 70%
  public static void Fold(List<Day> to, List<Hist.P> h, DateTime today, Pc p) {
    foreach (var q in h.GroupBy(z => z.T.ToLocalTime().Date)) { var c = q.Where(z => z.V[0].HasValue && z.V[3] >= 40).ToArray(); var g = q.Where(z => z.V[1].HasValue && z.V[5] >= 70).ToArray(); var d = to.FirstOrDefault(z => z.D == q.Key); if (d == null) to.Add(d = new Day { D = q.Key }); if (c.Length >= d.CpuN && c.Length > 0) { d.Cpu = c.Average(z => z.V[0].Value); d.CpuN = c.Length; } if (g.Length >= d.GpuN && g.Length > 0) { d.Gpu = g.Average(z => z.V[1].Value); d.GpuN = g.Length; } }
    var t = to.FirstOrDefault(z => z.D == today); if (t == null) to.Add(t = new Day { D = today }); if (p != null) { t.Free = (float)p.Free; t.Wear = p.Wear; t.Drv = (p.DrvVer ?? "").Replace(';', ','); t.Build = p.Build > 0 ? p.Build.ToString() : ""; } }

  // --- живая часть
  public static Pc P; public static List<Doctor.Item> Items; static volatile Tip now; public static Tip Now { get { return now; } } public static void Put(Tip t) { now = t; } static DateTime next = DateTime.Now.AddSeconds(90); static volatile bool busy;
  static void Find() { if (P == null) return; List<Day> a; List<Did> b; lock (lk) { Load(); a = days.ToList(); b = did.ToList(); } now = All(P, a, Games.List(), b, Cfg.Goal, Items, DateTime.Now).FirstOrDefault(); }
  // спросили компьютер заново: раз в три часа и когда человек открыл окно
  public static void Ask(Snap s) { var p = P; if (p == null || (DateTime.Now - at).TotalHours >= 3) { p = Doctor.Example ? Pc.Demo() : Pc.Read(s); at = DateTime.Now; } else { p.Watch(s); try { var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)); p.Free = 100.0 * d.AvailableFreeSpace / d.TotalSize; } catch { } } lock (lk) { Load(); if (!Doctor.Example) Fold(days, Hist.Last(10080), DateTime.Today, p); Save(); } P = p; Find(); } static DateTime at;
  public static void Refresh() { try { Find(); } catch (Exception e) { Program.Log(e); } }
  // зовут раз в секунду
  public static void Beat(Func<Snap> snap) { if (busy || DateTime.Now < next) return; busy = true; next = DateTime.Now.AddHours(3); new Thread(() => { try { Ask(snap()); } catch (Exception e) { Program.Log(e); } busy = false; }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start(); }
  // «Я сделал»: запоминаем, что было до. «Скрыть»: не показываем месяц
  public static void Mark(Tip t, bool hide) { lock (lk) { Load(); var key = t.Key.StartsWith("done:") ? t.Key : t.Key; did.RemoveAll(z => z.Key == key || "done:" + z.Key == key); float was = hide ? 0 : Metric(t.Key, days, Games.List(), DateTime.Now.AddDays(-7), DateTime.Now.AddDays(1), 1) ?? 0; if (!hide && was == 0 && !t.Key.StartsWith("game:") && t.Key != "disk") hide = true; did.Add(new Did { Key = key, At = DateTime.Now, Was = was, Hide = hide }); Save(); } Refresh(); }

  // --- проверка на выдуманных историях
  public static Dictionary<string, Tip[]> Stories(out Dictionary<string, Func<Tip[], bool>> want) {
    var r = new Dictionary<string, Tip[]>(); var w = new Dictionary<string, Func<Tip[], bool>>(); var now = DateTime.Today.AddHours(20); Func<Pc> ok = () => Advice.Fakes()["средний"];
    Func<int, Action<Day, int>, List<Day>> line = (n, f) => Enumerable.Range(0, n).Select(i => { var d = new Day { D = now.Date.AddDays(i - n + 1), Cpu = 70, CpuN = 60, Gpu = 62, GpuN = 60, Free = 40, Wear = 5, Drv = "1", Build = "26200" }; if (f != null) f(d, n - 1 - i); return d; }).ToList();
    Func<string, int, int, int, int, string, Games.G> g = (n, ago, fps, low, jerks, cause) => new Games.G { Name = n, Start = now.AddDays(-ago).AddHours(-3), Min = 60, Secs = 3600, Fps = fps, Low = low, Jerks = jerks, Cause = cause, Cpu = 70, Gpu = 62, Ram = 50, CpuL = 40, GpuL = 60, Vram = 60, Core = 60 };
    Action<string, Pc, List<Day>, List<Games.G>, List<Did>, int, Func<Tip[], bool>> t = (n, p, d, gs, did2, goal, f) => { p.Games = gs; r[n] = All(p, d, gs, did2, goal, null, now).ToArray(); w[n] = f; }; var none = new List<Did>(); Func<Tip[], string, bool> first = (a, k) => a.Length > 0 && a[0].Key.StartsWith(k); var good = new List<Games.G> { g("А", 1, 144, 110, 0, ""), g("Б", 2, 144, 110, 0, "") };
    t("всё хорошо: молчим", ok(), line(30, null), good, none, 0, a => a.Length == 0);
    t("первый день: молчим", ok(), line(1, null), new List<Games.G>(), none, 0, a => a.Length == 0);
    t("греется на 9° больше обычного", ok(), line(30, (d, ago) => { if (ago < 4) d.Cpu = 79; }), good, none, 0, a => first(a, "heat-cpu") && a[0].Sure == 1 && a[0].Proof.Contains("70°") && a[0].Proof.Contains("79°"));
    t("один жаркий день: молчим", ok(), line(30, (d, ago) => { if (ago == 1) d.Cpu = 84; }), good, none, 0, a => a.Length == 0);
    t("стало холоднее: молчим", ok(), line(30, (d, ago) => { if (ago < 4) d.Cpu = 60; }), good, none, 0, a => a.Length == 0);
    t("мало дней для сравнения: молчим", ok(), line(6, (d, ago) => { if (ago < 3) d.Cpu = 82; }), good, none, 0, a => a.Length == 0);
    t("место кончается", ok(), line(20, (d, ago) => d.Free = 15 + ago), good, none, 0, a => first(a, "disk") && a[0].Proof.Contains("10 дн."));
    t("место то больше, то меньше: молчим", ok(), line(20, (d, ago) => d.Free = 20 + ago % 2), good, none, 0, a => a.Length == 0);
    t("драйвер убавил кадры", ok(), line(30, (d, ago) => d.Drv = ago > 8 ? "1" : "2"), new List<Games.G> { g("А", 1, 100, 80, 0, ""), g("А", 3, 102, 80, 0, ""), g("А", 12, 140, 110, 0, ""), g("А", 15, 142, 110, 0, "") }, none, 0, a => first(a, "drv") && a[0].Proof.Contains("141") && a[0].Proof.Contains("101"));
    t("драйвер ничего не испортил: молчим", ok(), line(30, (d, ago) => d.Drv = ago > 8 ? "1" : "2"), new List<Games.G> { g("А", 1, 138, 110, 0, ""), g("А", 3, 140, 110, 0, ""), g("А", 12, 140, 110, 0, ""), g("А", 15, 142, 110, 0, "") }, none, 0, a => a.Length == 0);
    t("кадров меньше в другой игре: драйвер ни при чём", ok(), line(30, (d, ago) => d.Drv = ago > 8 ? "1" : "2"), new List<Games.G> { g("А", 1, 144, 110, 0, ""), g("А", 3, 144, 110, 0, ""), g("Б", 12, 300, 200, 0, ""), g("Б", 15, 300, 200, 0, "") }, none, 0, a => a.Length == 0);
    t("рывки в последней игре", ok(), line(30, null), new List<Games.G> { g("А", 1, 100, 40, 60, "vram") }, none, 0, a => first(a, "game:А") && a[0].Can);
    t("скрытое не вернулось", ok(), line(30, null), new List<Games.G> { g("А", 1, 100, 40, 60, "vram") }, new List<Did> { new Did { Key = "game:А", At = now.AddDays(-2), Hide = true } }, 0, a => a.Length == 0);
    t("почистил: помогло", ok(), line(30, (d, ago) => d.Cpu = ago > 5 ? 82 : 71), good, new List<Did> { new Did { Key = "heat-cpu", At = now.AddDays(-6), Was = 82 } }, 0, a => first(a, "done:heat-cpu") && a[0].L == Lv.Good && a[0].Proof.Contains("82°") && a[0].Proof.Contains("71°"));
    t("почистил: не помогло", ok(), line(30, (d, ago) => d.Cpu = 82), good, new List<Did> { new Did { Key = "heat-cpu", At = now.AddDays(-6), Was = 82 } }, 0, a => first(a, "done:heat-cpu") && a[0].L == Lv.Mid);
    t("почистил сегодня: ждём", ok(), line(30, (d, ago) => d.Cpu = 82), good, new List<Did> { new Did { Key = "heat-cpu", At = now, Was = 82 } }, 0, a => a.Length == 0);
    t("цель красивее: есть запас", ok(), line(30, null), good, none, 2, a => first(a, "goal:") && a[0].L == Lv.Good);
    t("цель тише: кадров больше, чем у экрана", ok(), line(30, null), new List<Games.G> { g("А", 1, 400, 250, 0, "") }, none, 1, a => first(a, "goal:") && a[0].Text.Contains("А"));
    want = w; return r; }
}
