// Снимки всех экранов одной клавишей (F9 в редакторе Unity и в Development Build).
// Игра сама проходит по экранам и кладёт картинки в папку Screens рядом с Assets: их удобно сверять с веб-версией.
// Обход идёт настоящими экранами, поэтому в статистику редактора попадут пробный забег, победа и поражение.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Fitil.Core;
using UnityEngine;

namespace Fitil.Game
{
    public static class Tour
    {
        static bool running;
        /// <summary>Идёт обход экранов: плашки достижений не показываются сами, чтобы не закрывать снимки.</summary>
        public static bool Running => running;

        // Ключи командной строки пробной сборки: -tour запускает обход сам, -tourDir <папка> задаёт, куда класть снимки
        public static bool Wanted => wanted ?? (wanted = (Debug.isDebugBuild || Application.platform == RuntimePlatform.LinuxPlayer)
            && !Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-tour") >= 0).Value;
        static bool? wanted;

        // Экраны, которые идут на страницу игры в Google Play и App Store
        static readonly string[] StoreShots = { "00_title", "01_heroes", "10_map", "11_fight", "15_event", "16_shop", "19_reward", "20_boss_fight", "24_deck", "44_cx_cards" };

        /// <summary>Язык снимков: ключ -tourLang ru|en|uk|es|pt|de|fr.</summary>
        public static string Lang => Arg("-tourLang");

        static string Arg(string key)
        {
            var a = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(a, key);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        // Отметки в журнале при съёмке в GitHub: по ним видно, на каком шаге игра остановилась
        public static void Mark(string what)
        {
            if (!Wanted) return;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            Debug.Log("TOUR " + what + " t=" + Time.realtimeSinceStartup.ToString("0.0"));
        }

        static string ArgDir() => Arg("-tourDir");

        // Проверка надписей на экране: обрезанный текст (cut), текст шире или выше своей рамки (out) и текст за краем экрана (off).
        // Строка: шаг | вид | путь к надписи | насколько вышла | начало текста. Итог лежит в overflow.txt рядом со снимками.
        static readonly Vector3[] corners = new Vector3[4];
        static void Audit(string step, List<string> outp)
        {
            var canvas = Boot.Instance.GetComponentInParent<Canvas>() ?? UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (!canvas) return;
            var root = (RectTransform)canvas.transform;
            Rect In(RectTransform rt)
            {
                rt.GetWorldCorners(corners);
                var a = root.InverseTransformPoint(corners[0]);
                var b = root.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
            var screen = In(root);
            int webMoved = 0, webOther = 0, unity = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None))
            {
                // скрытые маской (за краем списка) не рисуются: их генератор хранит старые места букв
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text) || t.color.a < 0.05f || t.canvasRenderer.cull) continue;
                var hidden = false;
                foreach (var g in t.GetComponentsInParent<CanvasGroup>()) if (g.alpha < 0.05f) hidden = true;
                if (hidden) continue;
                var gen = t.cachedTextGenerator;
                var verts = gen.verts;
                if (verts.Count == 0) continue;
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                var any = false;
                void Add(Vector3 local)
                {
                    var w = root.InverseTransformPoint(t.rectTransform.TransformPoint(local));
                    x0 = Mathf.Min(x0, w.x); x1 = Mathf.Max(x1, w.x); y0 = Mathf.Min(y0, w.y); y1 = Mathf.Max(y1, w.y);
                    any = true;
                }
                // буквы, сдвинутые на места Chrome (GText.Place): края после сдвига
                if (t is GText moved && moved.WebState == "web moved")
                {
                    var r = moved.WebBounds;
                    if (r.width > 0 || r.height > 0)
                    {
                        Add(new Vector3(r.xMin, r.yMin)); Add(new Vector3(r.xMax, r.yMin));
                        Add(new Vector3(r.xMin, r.yMax)); Add(new Vector3(r.xMax, r.yMax));
                    }
                }
                else
                    for (var i = 0; i < verts.Count; i++)
                        if (verts[i].color.a != 0) Add(verts[i].position / t.pixelsPerUnit);
                if (!any) continue;
                var plain = System.Text.RegularExpressions.Regex.Replace(t.text, "<[^>]+>", "");
                var kinds = new List<string>();
                // обрезанный текст: строкам не хватило высоты рамки
                if (t.verticalOverflow == VerticalWrapMode.Truncate)
                {
                    if (!t.resizeTextForBestFit) { var need = t.preferredHeight - t.rectTransform.rect.height; if (need > 2f) kinds.Add("cut " + need.ToString("0")); }
                    else if (t.text == plain && gen.characterCountVisible < plain.TrimEnd().Length - 1) kinds.Add("cut fit " + gen.characterCountVisible + "/" + plain.Length);
                    else if (gen.fontSizeUsedForBestFit > 0 && gen.fontSizeUsedForBestFit <= t.resizeTextMinSize && t.resizeTextMinSize < t.resizeTextMaxSize) kinds.Add("min " + gen.fontSizeUsedForBestFit);
                }
                // вышел за свою рамку: ближайший родитель с ненулевым размером
                RectTransform box = null;
                for (var p = t.rectTransform.parent as RectTransform; p != null && p != root; p = p.parent as RectTransform)
                    if (p.rect.width > 4 && p.rect.height > 4) { box = p; break; }
                if (box != null)
                {
                    var b = In(box);
                    var over = Mathf.Max(b.xMin - x0, x1 - b.xMax, b.yMin - y0, y1 - b.yMax);
                    if (over > 3f) kinds.Add("out " + over.ToString("0") + " of " + box.name + " " + b.width.ToString("0") + "x" + b.height.ToString("0"));
                }
                var off = Mathf.Max(screen.xMin - x0, x1 - screen.xMax, screen.yMin - y0, y1 - screen.yMax);
                if (off > 2f) kinds.Add("off " + off.ToString("0"));
                // строки и буквы как в Chrome (GText.Place): «noquad» — буквы не сдвинулись, число букв на экране не сошлось с текстом
                if (t is GText gt)
                {
                    if (gt.WebState == "web moved") webMoved++;
                    else if (gt.WebState == null) unity++;
                    else { webOther++; kinds.Add(gt.WebState); }
                }
                if (kinds.Count == 0) continue;
                var path = t.name;
                for (var p = t.transform.parent; p != null && p != root && path.Length < 90; p = p.parent) path = p.name + "/" + path;
                outp.Add(step + " | " + string.Join(", ", kinds) + " | " + path + " | " + plain.Replace("\n", " ").Substring(0, Mathf.Min(40, plain.Length)));
            }
            outp.Add(step + " | web " + webMoved + " moved, " + webOther + " not moved, " + unity + " unity");
        }

        public static void Start()
        {
            if (running || !Boot.Instance) return;
            Boot.Instance.StartCoroutine(Run());
        }

        static IEnumerator Run()
        {
            running = true;
            var dir = ArgDir() != null ? Path.GetFullPath(ArgDir()) : Application.isEditor ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screens")) : Path.Combine(Application.persistentDataPath, "Screens");
            Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir, "*.png")) File.Delete(f);
            var boot = Boot.Instance;
            var log = new List<string>();
            var audit = new List<string>();
            var frames = new List<string>();
            // все ошибки и исключения игры за время обхода, с именем шага: в errors.txt. Обход открывает экраны напрямую,
            // и сбой внутри обработчика нажатия или сопрограммы иначе остался бы только в журнале игры.
            var errors = new List<string>();
            var stepNow = "start";
            Application.LogCallback onLog = (msg, stack, type) =>
            {
                if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
                var first = (stack ?? "").Split('\n')[0];
                var line = stepNow + " | " + type + " | " + msg.Replace("\n", " ") + (first.Length > 0 ? " | " + first : "");
                if (errors.Count < 300 && !errors.Contains(line)) errors.Add(line);
            };
            Application.logMessageReceived += onLog;

            // короткий обход для других пропорций экрана: ключ -tourOnly со списком шагов через запятую
            var only = Arg("-tourOnly")?.Split(',');

            IEnumerator Shot(string name, Action show, float wait = 1.8f)
            {
                if (only != null && Array.IndexOf(only, name) < 0) yield break;
                Menus.Close();
                Tip.Close();
                // окна прошлого шага (колода, выбор карты) закрываются: иначе они остались бы поверх следующего экрана
                for (var i = boot.Top.childCount - 1; i >= 0; i--)
                {
                    var c = boot.Top.GetChild(i);
                    if (c.name == "overlay" || c.name == "moment" || c.name == "achtoast") UnityEngine.Object.Destroy(c.gameObject);
                }
                yield return null;
                stepNow = name;
                Mark(name);
                try { show(); }
                catch (Exception e) { log.Add(name + ": " + e); Debug.LogError("Tour " + name + ": " + e); }
                int f0 = Time.frameCount; float g0 = Time.time, r0 = Time.realtimeSinceStartup;
                yield return new WaitForSecondsRealtime(wait);
                // сколько кадров и игрового времени прошло до снимка: на медленной машине CI игровое время отстаёт,
                // и кадр «через N мс» показывает более ранний миг анимации
                if (name.Contains("_t"))
                    frames.Add($"{name}: {Time.frameCount - f0} frames, game {(Time.time - g0) * 1000:0} ms, real {(Time.realtimeSinceStartup - r0) * 1000:0} ms");
                try { Audit(name, audit); } catch (Exception e) { log.Add("audit " + name + ": " + e.Message); }
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
                yield return new WaitForSecondsRealtime(0.35f);
                // снимки для страницы в магазине: те же экраны втрое крупнее (1200×2580)
                if (Array.IndexOf(StoreShots, name) >= 0)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "store_" + name + ".png"), 3);
                    yield return new WaitForSecondsRealtime(0.6f);
                }
            }

            // заставка первого запуска: вторая подпись сцены уже видна
            yield return Shot("00_cinema", () => Cinema.Play(boot.Defs, () => { }), 5f);
            yield return Shot("00_title", () => { Cinema.TourStop(); boot.ShowTitle(); });
            yield return Shot("01_heroes", boot.ShowHeroes);
            yield return Shot("02_settings", () => { boot.ShowTitle(); Menus.ShowSettings(); });
            yield return Shot("03_glossary", () => Menus.ShowGlossary());
            yield return Shot("04_achievements", () => Progress.ShowAchievements());
            yield return Shot("05_codex", () => Progress.ShowCodex());
            yield return Shot("06_stats", () => Progress.ShowStats());
            yield return Shot("07_store", () => StoreScreen.Show(() => Menus.Close()));
            yield return Shot("08_intro", () => { Menus.Close(); boot.ShowIntro("lamp", () => { }); });

            // пробный забег первым героем на обычной сложности
            RunFlow flow = null;
            try
            {
                Menus.Close();
                boot.Clear(); // как при старте забега с экрана героев
                flow = new RunFlow(boot.Defs, "lamp", 1);
                flow.Start();
            }
            catch (Exception e) { log.Add("run: " + e); Debug.LogError("Tour run: " + e); }
            if (flow != null)
                foreach (var (name, show) in flow.TourSteps())
                {
                    // кадры движения: имя кончается на _tNNN, снимок через NNN миллисекунд после открытия экрана
                    var at = name.LastIndexOf("_t", StringComparison.Ordinal);
                    var wait = at > 0 && int.TryParse(name.Substring(at + 2), out var ms) ? ms / 1000f
                        : name.Contains("quick") ? 0.45f : name.Contains("fight") || name.Contains("defeat") ? 3.2f : 1.8f;
                    yield return Shot(name, show, wait);
                }

            // база знаний с открытыми записями: вкладки и страницы записей
            Menus.Close();
            try { boot.ShowTitle(); Progress.TourOpenAll(); } catch (Exception e) { log.Add("codex: " + e); }
            yield return Shot("40_cx_heroes", () => Progress.ShowCodex());
            yield return Shot("41_cx_hero", () => Progress.ShowCodex(null, "h", "lamp"));
            yield return Shot("42_cx_enemies", () => Progress.ShowCodex(null, "e"));
            yield return Shot("43_cx_enemy", () => Progress.ShowCodex(null, "e", "scarfsnake"));
            yield return Shot("44_cx_cards", () => Progress.ShowCodex(null, "c"));
            yield return Shot("45_cx_card", () => Progress.ShowCodex(null, "c", "eveninglamp"));
            yield return Shot("46_cx_relics", () => Progress.ShowCodex(null, "r"));
            yield return Shot("47_cx_relic", () => Progress.ShowCodex(null, "r", "oilcan"));
            // вопросы в рамке паузы: новая игра поверх сохранения и сброс прогресса (в веб-версии .askbox)
            yield return Shot("48_ask_new", () => { Menus.Close(); boot.TourAskNew(); });
            yield return Shot("49_ask_reset", () => Menus.TourAskReset());

            // достижения полученными, история забегов и карты героя
            Menus.Close();
            try { Progress.TourSeed(); } catch (Exception e) { log.Add("seed: " + e); }
            var cats = Progress.Cats;
            for (var i = 0; i < cats.Count; i++)
            {
                var id = cats[i].id;
                yield return Shot("5" + i + "_ach_" + id, () => Progress.ShowAchievements(null, id));
            }
            yield return Shot("55_stats_sum", () => Progress.ShowStats());
            yield return Shot("56_stats_runs", () => Progress.ShowStats(null, "runs"));
            yield return Shot("57_stats_run_win", () => Progress.ShowStats(null, "runs", 0));
            yield return Shot("58_stats_run_lose", () => Progress.ShowStats(null, "runs", 1));
            yield return Shot("59_hero_cards", () =>
            {
                Menus.Close();
                boot.ShowHeroes();
                var hs = UnityEngine.Object.FindFirstObjectByType<HeroSelect>();
                if (hs) hs.TourCards("lamp");
            });
            // платный герой: серая плитка, зелёная кнопка «Открыть» с замком, «Магазин»
            yield return Shot("59_hero_locked", () =>
            {
                Menus.Close();
                boot.ShowHeroes();
                var hs = UnityEngine.Object.FindFirstObjectByType<HeroSelect>();
                if (hs) hs.TourPick("grinder");
            });

            // все карты игры страницами (обычные и улучшенные): проверка надписей на каждой
            var all = new List<CardInst>();
            foreach (var c in boot.Defs.Cards.Values) { all.Add(new CardInst { Id = c.Id }); if (c.Type != "status") all.Add(new CardInst { Id = c.Id, Up = true }); }
            for (var page = 0; page * 20 < all.Count; page++)
            {
                var from = page * 20;
                yield return Shot("7" + page.ToString("00") + "_quick_cards", () =>
                {
                    Menus.Window(out var layer);
                    for (var i = from; i < Mathf.Min(from + 20, all.Count); i++)
                    {
                        var v = CardView.Make(layer, all[i], boot.Defs, null, 92);
                        v.Rect.anchorMin = v.Rect.anchorMax = new Vector2(0, 1);
                        v.Rect.pivot = new Vector2(0.5f, 0.5f);
                        v.Rect.anchoredPosition = new Vector2(8 + 46 + (i - from) % 4 * 97, -(60 + 66 + (i - from) / 4 * 150));
                    }
                });
            }

            // проба касаний: старт забега настоящими нажатиями (вступление, «В путь», табличка на карте пути).
            // Пишет в taps.txt, во что попадает касание: так видно, если что-то невидимое лежит поверх кнопок.
            if (only == null)
            {
                var taps = new List<string>();
                stepNow = "taps";
                Menus.Close();
                try { boot.ShowIntro("lamp", () => { boot.Clear(); new RunFlow(boot.Defs, "lamp", 1).Start(); }); }
                catch (Exception e) { taps.Add("intro: " + e); }
                yield return new WaitForSecondsRealtime(1.5f);
                var go = FindLabel(Loc.Tr("В путь"));
                taps.Add("go: " + (go ? Tap(go, true) : "кнопка не найдена"));
                yield return new WaitForSecondsRealtime(2.5f);
                var encs = new List<RectTransform>();
                foreach (var rt in boot.GetComponentsInChildren<RectTransform>())
                    if (rt.name.StartsWith("enc ")) encs.Add(rt);
                taps.Add("enc count: " + encs.Count);
                foreach (var rt in encs) taps.Add(rt.name + ": " + Tap(rt, false));
                if (encs.Count > 0)
                {
                    // причина сбоя выбора пути (до исправления): вторую CanvasGroup Unity на объект не ставит и отдаёт null
                    var had = encs[0].GetComponent<CanvasGroup>();
                    var second = encs[0].gameObject.AddComponent<CanvasGroup>();
                    taps.Add("canvas group: была " + (had ? "да" : "нет") + ", вторая " + (second ? "добавилась" : "null"));
                    if (second && had) UnityEngine.Object.Destroy(second);
                    taps.Add("tap " + encs[0].name + ": " + Tap(encs[0], true));
                    yield return new WaitForSecondsRealtime(1.5f);
                    var left = 0;
                    foreach (var rt in boot.GetComponentsInChildren<RectTransform>())
                        if (rt.name.StartsWith("enc ")) left++;
                    taps.Add(left == 0 ? "after tap: путь продолжился" : "after tap: таблички остались (" + left + ")");
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "78_tap_map.png"));
                    yield return new WaitForSecondsRealtime(0.35f);

                    // дальше настоящими нажатиями: меню в углу, «Вернуться в игру», в бою «Конец хода»
                    yield return new WaitForSecondsRealtime(2.5f);
                    var cur = RunFlow.Current;
                    taps.Add("after choice: " + (cur == null ? "забега нет" : cur.InFight ? "бой" : "не бой"));
                    var menu = FindButton("menu");
                    taps.Add("menu: " + (menu ? Tap(menu, true) : "кнопка не найдена"));
                    yield return new WaitForSecondsRealtime(1.2f);
                    var back = FindLabel(Loc.Tr("Вернуться в игру"));
                    taps.Add("resume: " + (back ? Tap(back, true) : "окно паузы не открылось"));
                    yield return new WaitForSecondsRealtime(1.2f);
                    taps.Add("pause closed: " + (FindLabel(Loc.Tr("Вернуться в игру")) ? "нет" : "да"));
                    // до боя: разговор с врагом или встреча, нажимаем первую доступную кнопку ответа, пока не начнётся бой
                    for (var n = 0; n < 5 && cur != null && !cur.InFight; n++)
                    {
                        RectTransform pick = null;
                        foreach (var bt in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                        {
                            if (!bt.isActiveAndEnabled || !bt.interactable || bt.name == "menu" || bt.name == "gear") continue;
                            var r = (RectTransform)bt.transform;
                            // подсказки верхней и нижней полос не ответы: без этого проба нажимала лампу в полосе и до боя не доходила
                            var where = PathOf(r);
                            if (where.Contains("/topbar/") || where.Contains("/herobar/")) continue;
                            if (!Tap(r, false).EndsWith(where)) continue;   // под точкой другая кнопка или кнопка закрыта
                            if (pick == null || r.position.y > pick.position.y) pick = r;   // верхняя на экране
                        }
                        taps.Add("before fight " + n + ": " + (pick ? Tap(pick, true) : "кнопок нет"));
                        if (!pick) break;
                        yield return new WaitForSecondsRealtime(3f);
                    }
                    if (cur != null && cur.InFight)
                    {
                        yield return new WaitForSecondsRealtime(3f);
                        int Hand() { var k = 0; foreach (var rt in boot.GetComponentsInChildren<RectTransform>()) if (rt.name.StartsWith("card ") && rt.parent && rt.parent.name == "hand") k++; return k; }
                        RectTransform First() { foreach (var rt in boot.GetComponentsInChildren<RectTransform>()) if (rt.name.StartsWith("card ") && rt.parent && rt.parent.name == "hand") return rt; return null; }
                        taps.Add("hand: " + Hand());
                        var c1 = First();
                        if (c1)
                        {
                            taps.Add("card tap 1: " + Tap(c1, true));
                            yield return new WaitForSecondsRealtime(0.6f);
                            c1 = First();
                            if (c1) taps.Add("card tap 2: " + Tap(c1, true));
                            yield return new WaitForSecondsRealtime(3f);
                            taps.Add("hand after card: " + Hand());
                        }
                        var end = FindButton("end");
                        taps.Add("end turn: " + (end ? Tap(end, true) : "кнопка не найдена"));
                        yield return new WaitForSecondsRealtime(5f);
                        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "79_tap_end_turn.png"));
                        yield return new WaitForSecondsRealtime(0.35f);
                        var end2 = FindButton("end");
                        taps.Add("after end turn: " + (end2 ? "бой идёт, " + Tap(end2, false) : "кнопки конца хода нет") + ", hand " + Hand());
                    }
                }
                File.WriteAllLines(Path.Combine(dir, "taps.txt"), taps.ToArray());
            }

            Menus.Close();
            try { boot.ShowTitle(); } catch (Exception e) { log.Add("title: " + e); }
            File.WriteAllLines(Path.Combine(dir, "overflow.txt"), audit.ToArray());
            Application.logMessageReceived -= onLog;
            File.WriteAllLines(Path.Combine(dir, "errors.txt"), errors.Count > 0 ? errors.ToArray() : new[] { "ok" });
            File.WriteAllLines(Path.Combine(dir, "log.txt"), log.Count > 0 ? log.ToArray() : new[] { "ok" });
            File.WriteAllLines(Path.Combine(dir, "frames.txt"), frames.ToArray());
            Hud.Toast("Снимки готовы: папка Screens");
            running = false;
            if (Wanted) { Application.Quit(); yield break; }
            Application.OpenURL("file://" + dir.Replace('\\', '/'));
        }
            static RectTransform FindLabel(string text)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None))
                if (t.isActiveAndEnabled && Typo.Plain(t.text) == text) return t.rectTransform;
            return null;
        }

        static RectTransform FindButton(string name)
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                if (b.isActiveAndEnabled && b.name == name) return (RectTransform)b.transform;
            return null;
        }

        static string PathOf(Transform t)
        {
            var s = t.name;
            for (var i = 0; i < 4 && t.parent; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        /// <summary>Касание в середину элемента через систему событий, как от пальца: что под точкой и кто получит нажатие.</summary>
        static string Tap(RectTransform target, bool click)
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (!es) return "нет EventSystem";
            var canvas = target.GetComponentInParent<Canvas>();
            canvas = canvas ? canvas.rootCanvas : null;
            var cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var sp = RectTransformUtility.WorldToScreenPoint(cam, target.TransformPoint(target.rect.center));
            var ped = new UnityEngine.EventSystems.PointerEventData(es) { position = sp, button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            es.RaycastAll(ped, hits);
            if (hits.Count == 0) return "точка " + sp + ": под ней ничего";
            var top = hits[0].gameObject;
            var handler = UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(top);
            var res = "точка " + sp + ", сверху " + PathOf(top.transform) + ", нажатие получит " + (handler ? PathOf(handler.transform) : "никто");
            if (click && handler) UnityEngine.EventSystems.ExecuteEvents.Execute(handler, ped, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            return res;
        }
    }
}
