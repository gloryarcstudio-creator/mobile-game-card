// Запуск игры. Сцена одна и пустая: всё создаётся кодом, поэтому проект можно собирать
// и проверять без ручной работы в редакторе. Этот файл — каркас: данные, язык, экран
// и безопасная зона. Экраны игры появляются по этапам плана переноса.
using System.Collections.Generic;
using System.Linq;
using Fitil.Core;
using Fitil.Platform;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fitil.Game
{
    public sealed class Boot : MonoBehaviour
    {
        /// <summary>Логический экран веб-версии: 400 точек в ширину, 860 в высоту.
        /// На высоких телефонах высота растёт, на планшетах — ширина (режим Expand).</summary>
        public static readonly Vector2 Logical = new Vector2(400, 860);

        public static Boot Instance { get; private set; }
        public GameData Data { get; private set; }
        public Defs Defs { get; private set; }
        GameObject screen;   // текущий экран (титул, выбор героя); бой живёт в RunFlow
        public RectTransform Back { get; private set; }  // фоны: весь экран, под вырезом камеры тоже
        public RectTransform Safe { get; private set; }  // кнопки и текст: только безопасная зона
        public RectTransform Top { get; private set; }   // окна поверх экрана и всплывающие сообщения
        RectTransform corner;                            // шестерёнка и меню в правом верхнем углу
        /// <summary>Слой над экраном, который смена экрана не чистит (шестерёнка, меню, летящая в колоду карта).</summary>
        public RectTransform Above => corner;
        Button gearBtn, menuBtn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start0()
        {
            if (Instance) return;
            var go = new GameObject("Fitil");
            DontDestroyOnLoad(go);
            go.AddComponent<Boot>();
        }

        void Awake()
        {
            Instance = this;
#if FITIL_REFCHECK
            Application.targetFrameRate = 60; // проверка сборки без Unity 6: refreshRateRatio появился в 2022.2
#else
            Application.targetFrameRate = Mathf.Max(60, (int)Screen.currentResolution.refreshRateRatio.value);
#endif
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            Input.multiTouchEnabled = false; // одна карта за раз, как в веб-версии (щипок отключён)

            // на сервере у окна нет фокуса, а без фокуса игра на компьютере стоит на паузе
            if (Tour.Wanted) Application.runInBackground = true;
            Tour.Mark("awake");
            Application.lowMemory -= Ui.TrimMemory;
            Application.lowMemory += Ui.TrimMemory;
            LoadLanguage();
            Tour.Mark("language");
            Sound.Init(gameObject);
            Tour.Mark("sound");
            StoreScreen.Install();
            BuildCanvas();
            Tour.Mark("canvas");
            // при первом запуске — заставка, потом титул (при съёмке экранов заставка не нужна)
            if (Cinema.Has(Defs) && !Cinema.Seen && !Tour.Wanted) PlayCinema();
            else ShowTitle();
            Tour.Mark("title");
        }

        void LoadLanguage()
        {
            string saved = null;
            var settings = SaveStore.Read("lastray.settings");
            if (settings != null)
            {
                try { saved = Json.Str(Json.Get(Json.Obj(Json.Parse(settings)), "lang")); }
                catch { /* испорченные настройки: язык телефона */ }
            }
            if (Tour.Wanted && Tour.Lang != null) saved = Tour.Lang; // снимки для сверки делаются на заданном языке
            var lang = Loc.Detect(saved, SystemTwoLetter());
            Dictionary<string, string> strings = null;
            if (lang != "ru") strings = Loc.ParseStrings(Resources.Load<TextAsset>("Data/strings." + lang).text);
            Loc.Use(lang, strings);
            Data = GameData.Parse(lang, Resources.Load<TextAsset>("Data/data." + lang).text);
            Defs = Defs.From(Data);
            CardView.Texts = CardText.Parse(Resources.Load<TextAsset>("Data/cardtext." + lang).text);
            Store.Init(Data);
        }

        static string SystemTwoLetter()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Ukrainian: return "uk";
                case SystemLanguage.Belarusian: return "ru";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.Portuguese: return "pt";
                case SystemLanguage.German: return "de";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.ChineseTraditional: return "zh";
                default: return "en";
            }
        }

        void BuildCanvas()
        {
            if (!Camera.main)
            {
                var cam = new GameObject("Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Ui.Night;
                DontDestroyOnLoad(cam.gameObject);
            }
            gameObject.AddComponent<PressFx>();
            if (!FindAnyObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                DontDestroyOnLoad(es);
            }

            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TapGuard));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Logical;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;

            Back = Ui.Node("Back", canvasGo.transform).Fill();
            Ui.Node("Snow", canvasGo.transform).Fill().gameObject.AddComponent<Snow>();   // снегопад над фонами, под экраном
            Safe = Stage("Safe", canvasGo.transform);
            corner = Stage("Corner", canvasGo.transform);
            Top = Stage("Top", canvasGo.transform);

            // #gear и #menu: настройки и пауза забега (вне забега — справочник)
            gearBtn = CornerButton("gear", () => Menus.ShowSettings());
            menuBtn = CornerButton("menu", () => { if (RunFlow.Current != null) Menus.ShowPause(); else Menus.ShowGlossary(); });
        }

        /// <summary>Слой экрана: колонка шириной 400 посреди безопасной зоны, как #app в веб-версии.
        /// На экране шире 400:860 (9:16, планшет) вёрстка стоит по центру, а не прижата к левому краю; фон идёт во всю ширину.</summary>
        static RectTransform Stage(string name, Transform canvas)
        {
            var area = Ui.Node(name + " area", canvas).Fill();
            area.gameObject.AddComponent<SafeArea>();
            var col = Ui.Node(name, area);
            col.anchorMin = new Vector2(0.5f, 0);
            col.anchorMax = new Vector2(0.5f, 1);
            col.pivot = new Vector2(0.5f, 0.5f);
            col.sizeDelta = new Vector2(Logical.x, 0);
            col.anchoredPosition = Vector2.zero;
            return col;
        }

        Button CornerButton(string icon, System.Action onClick)
        {
            var ring = Ui.Img(icon, corner, Ui.Circle, new Color(0.08f, 0.09f, 0.15f, 0.75f));
            ring.raycastTarget = true;   // Ui.Img по умолчанию не ловит нажатия: без этого кнопка молчит
            ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = new Vector2(1, 1);
            ring.rectTransform.pivot = new Vector2(1, 1);
            ring.rectTransform.sizeDelta = new Vector2(38, 38);
            // #app.skin :is(#gear, #menu): без каймы, фон — резной шар ui2/round (ширина 112%, место 50% 60%), обрезанный кругом
            // кнопки (border-radius 50%): тёмное поле с бирюзовым камнем сверху и печатью снизу. Было: серый круг с золотой
            // каймой 2 снаружи (42 вместо 38)
            var art = Ui.Art("ui2/round");
            if (art)
            {
                ring.color = Color.white;
                ring.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var bg = Ui.Img("round", ring.transform, art, Color.white);
                var w = 38 * 1.12f;
                var h = w * art.rect.height / art.rect.width;
                bg.rectTransform.anchorMin = bg.rectTransform.anchorMax = bg.rectTransform.pivot = new Vector2(0, 1);
                bg.rectTransform.sizeDelta = new Vector2(w, h);
                bg.rectTransform.anchoredPosition = new Vector2((38 - w) * 0.5f, -(38 - h) * 0.6f);
            }
            else ring.Outline(Ui.Gold, 2f);
            var pic = Ui.Img("icon", ring.transform, "i/" + icon);
            pic.preserveAspect = true;
            pic.rectTransform.Fill();
            var pad = icon == "menu" ? 2 : 3;   // #gear padding 3, #menu 2
            pic.rectTransform.offsetMin = new Vector2(pad, pad);
            pic.rectTransform.offsetMax = new Vector2(-pad, -pad);
            if (!pic.sprite) Ui.Label("t", pic.transform, icon == "gear" ? "⚙" : "≡", 22, Ui.Gold).rectTransform.Fill();
            var b = ring.gameObject.AddComponent<Button>();
            b.targetGraphic = ring;
            b.onClick.AddListener(() => { Sound.Sfx("click"); onClick(); });
            return b;
        }

        /// <summary>Где стоят шестерёнка и меню (#gear, #menu): title — меню скрыто, шестерёнка выше;
        /// combat — чуть выше обычного; end — меню скрыто; run и heroes — обычное место.</summary>
        public void Corner(string mode)
        {
            if (!gearBtn) return;
            // как в веб-версии: в забеге и в бою под верхней панелью (84 и 128), на титуле 6, на выборе героя, вступлении и финалах 12
            var gy = mode == "title" ? 6 : mode == "heroes" || mode == "end" ? 12 : 84;
            ((RectTransform)gearBtn.transform).anchoredPosition = new Vector2(-8, -gy);
            ((RectTransform)menuBtn.transform).anchoredPosition = new Vector2(-8, -(gy + 44));
            menuBtn.gameObject.SetActive(mode != "title" && mode != "end" && mode != "heroes");
        }

        /// <summary>Сменился язык: тексты читаются заново, экран открывается на новом языке
        /// (забег — с сохранения, как перезагрузка страницы в веб-версии), потом after.</summary>
        public void Relaunch(System.Action after)
        {
            var inRun = RunFlow.Current != null;
            RunFlow.Current?.Quit(false);
            Clear();
            LoadLanguage();
            var save = inRun ? RunFlow.LoadSave(Defs) : null;
            if (save != null) RunFlow.Continue(Defs, save);
            else ShowTitle();
            after?.Invoke();
        }

        /// <summary>Фон на весь экран, с обрезкой по краям без искажения (background-size: cover).</summary>
        public static Image Background(RectTransform parent, string art)
        {
            var bg = Ui.Img("bg", parent, Ui.Art(art), Color.white);
            bg.rectTransform.Fill();
            if (bg.sprite)
            {
                var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)bg.sprite.texture.width / bg.sprite.texture.height;
                BgLights.Make(bg.rectTransform, art);
                Glow.VignetteOn(parent).rectTransform.SetSiblingIndex(bg.transform.GetSiblingIndex() + 1);
                GroundBg.Ghost(parent, bg.transform.parent.GetChild(bg.transform.GetSiblingIndex() + 1), bg.sprite, false);
                GroundBg.Remember(bg.sprite);
            }
            else bg.color = Ui.Night;
            return bg;
        }

        /// <summary>Нарисованный фон шага забега (setBg в game.js): город днём, вечером и на закате,
        /// окраина в начале, в середине и ночью, в финале — дом.</summary>
        /// <summary>Линия снега на картинке фона в точках макета (FEET в js/paint.js): сюда встают ноги.</summary>
        public static float FeetOf(string art)
        {
            switch (art)
            {
                case "bg/bg_stage2_outskirts_start": return 660;
                case "bg/bg_stage2_outskirts_mid": return 670;
                case "bg/bg_stage2_outskirts_night": return 685;
                case "bg/bg_final_house": return 650;
                case "bg/bg_title": return 726;
                case "bg/scene_talk": return 700;
                case "bg/scene_meet": return 715;
                case "bg/scene_shop": return 515;
                case "bg/scene_campfire": return 700;
                default: return 690;
            }
        }

        public static string BgFor(Defs defs, int step)
        {
            if (defs.Stages.Count > 1 && defs.IsFinalStep(step)) return "bg/bg_final_house";
            var si = Mathf.Max(0, defs.StageOf(step));
            var g = defs.Stages[si];
            var t = g.Len > 1 ? (float)(step - g.Start) / (g.Len - 1) : 1;
            if (g.Scene == "outskirts" || si > 0) return t < 0.34f ? "bg/bg_stage2_outskirts_start" : t < 0.67f ? "bg/bg_stage2_outskirts_mid" : "bg/bg_stage2_outskirts_night";
            return t < 0.34f ? "bg/bg_stage1_town_day" : t < 0.67f ? "bg/bg_stage1_town_mid" : "bg/bg_stage1_town_sunset";
        }

        string screenKind;
        Coroutine screenFade;

        /// <summary>Новый экран проявляется мягко (#screen в game.js: opacity 0 → 1, 260 мс ease-out, в быстром режиме 120),
        /// только когда экран действительно сменился (другой класс), а не при перерисовке того же экрана (покупка в лавке).
        /// Фон не участвует: у него своя тень прежнего вида (bgGhost). Раньше экран появлялся сразу.</summary>
        public void ScreenIn(string kind)
        {
            if (kind == screenKind) return;
            screenKind = kind;
            var cg = Ui.Cg(Safe.gameObject);
            if (screenFade != null) StopCoroutine(screenFade);
            cg.alpha = 0;
            screenFade = StartCoroutine(FadeSafe(cg, Settings.Fast ? 0.12f : 0.26f));
        }

        static System.Collections.IEnumerator FadeSafe(CanvasGroup cg, float dur)
        {
            for (var t = 0f; t < dur && cg; t += Time.unscaledDeltaTime)
            {
                cg.alpha = Anim.EaseOut(t / dur);
                yield return null;
            }
            if (cg) cg.alpha = 1;
        }

        internal void Clear()
        {
            if (screen) Destroy(screen);
            screen = null;
            Ui.Clear(Back);
            Ui.Clear(Safe);
            Ui.Clear(Top);
            Hud.ForgetToasts();
            Hud.ToastTop = 470;   // .toast по умолчанию; титул, беседы и награда ставят своё место после Clear
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.GetComponent<CombatScreen>() || c.GetComponent<HeroSelect>()) Destroy(c.gameObject);
            }
        }

        /// <summary>Титульный экран: заставка, нарисованное название и «Новая игра».</summary>
        public void ShowTitle()
        {
            RunFlow.Drop();
            Clear();
            ScreenIn("title");
            Corner("title");
            Hud.ToastTop = 430;
            screen = new GameObject("Title");
            screen.transform.SetParent(transform, false);
            Sound.Music("title");

            var save = RunFlow.LoadSave(Defs);
            if (save != null) Hud.ToastTop = 338;   // с сохранением герой меньше и выше, сообщение тоже выше (.title-hero.small)
            var logo = Ui.Art("ui2/logo_" + Loc.Lang) ?? Ui.Art(Loc.Lang == "ru" ? "ui2/logo_ru" : "ui2/logo_en");
            if (logo)
            {
                var img = Ui.Img("logo", Safe, logo, Color.white);
                img.preserveAspect = true;
                // .logo 360×150 с поля 40; с сохранением экран длиннее, и в веб-версии логотип ужимается до 123
                var lh = save != null ? 123.3f : 149.3f;
                img.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0, -(40 + lh / 2)), new Vector2(360, lh));
                LogoLamp(img, lh);
                RiseIn.On(img, 0.6f);   // .logo: rise .6s
            }
            else
            {
                var story = Json.Obj(Json.Get(Json.Obj(Data.Story["STORIES"]), "sunset"));
                var title = Ui.Label("title", Safe, Json.Str(Json.Get(story, "title"), "Последний луч"), 40, Ui.Gold, TextAnchor.MiddleCenter, true);
                title.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0, -90), new Vector2(380, 60));
            }

            // «Продолжить» с героем, сложностью, уровнем и здоровьем сохранённого забега
            var feet = TitleHero(save != null ? save.Run.Cls : Settings.Cls, save != null);
            // камера фона опускается герою под ноги: снег с картинки встаёт под сапоги (726 — FEET.bg_title в js/paint.js)
            if (feet) GroundBg.Make(Back, "bg/bg_title", FeetOf("bg/bg_title"), feet);
            else Background(Back, "bg/bg_title");
            if (save != null)
            {
                var r = save.Run;
                var hero = Data.Classes.TryGetValue(r.Cls, out var h) ? h.Name : r.Cls;
                var diff = Data.Difficulties[Mathf.Clamp(r.Diff, 0, Data.Difficulties.Count - 1)].Name;
                // строка под «Продолжить» из двух половин: помещается целиком — одна строка, иначе половины одна под другой (menuAlign)
                var half1 = hero + " · " + diff;
                var half2 = Loc.Tr("ур. {n}", ("n", r.Step + 1)) + " · " + r.Hp + "/" + r.MaxHp + " HP";
                // .menu .btn.big: подпись 28px (было 24), под ней .btn small 14px шириной 230 (было 13px и 226)
                var cont = Ui.Push(Safe, Loc.Tr("Продолжить"), () => { Clear(); RunFlow.Continue(Defs, save); }, false, 28, 260, 84);
                var sm = Ui.Label("saveinfo", cont.transform, half1 + " · " + half2, 14, new Color(1f, 0.957f, 0.839f, 0.9f), TextAnchor.MiddleCenter).Shadow(1f);
                sm.raycastTarget = false;
                var two = sm.preferredWidth > 230;
                if (two) { sm.text = half1 + "\n" + half2; sm.LineHeight(16f / 14); }   // .saveinfo.two: половины строками по 16
                sm.rectTransform.anchorMin = Vector2.zero;
                sm.rectTransform.anchorMax = new Vector2(1, 0);
                sm.rectTransform.pivot = new Vector2(0.5f, 0);
                sm.rectTransform.sizeDelta = new Vector2(-30, two ? 32 : 18);
                sm.rectTransform.anchoredPosition = new Vector2(0, two ? 5 : 9);   // .saveinfo: низ строки в 10 от низа кнопки
                var ct = cont.GetComponentInChildren<Text>().rectTransform;
                ct.offsetMin = new Vector2(ct.offsetMin.x, two ? 40 : 28.6f);   // строка подписи 41.4 с 10 от верха кнопки
                ct.offsetMax = new Vector2(ct.offsetMax.x, two ? -8 : -10);
                ((RectTransform)cont.transform).At(new Vector2(0.5f, 0f), new Vector2(0, 434.7f), new Vector2(270, 80));   // .btn.big 270×80 с 385
            }
            // без сохранения «Новая игра» — главная красная кнопка (.btn.big 270×62), с сохранением главная «Продолжить»
            // с сохранением «Новая игра» — тёмная кнопка во всю ширину меню (.btn.ghost 270×50 с 477)
            var play = save != null ? Ui.Push(Safe, Loc.Tr("Новая игра"), () => AskNewGame(save), true, 20, 270, 50) : Ui.Push(Safe, Loc.Tr("Новая игра"), () => { Sound.Sfx("click"); ShowHeroes(); }, false, 28, 270, 62);
            ((RectTransform)play.transform).At(new Vector2(0.5f, 0f), new Vector2(0, save != null ? 358 : 348), save != null ? new Vector2(270, 50) : new Vector2(270, 62));
            // cta: главная кнопка титула тихо светится тёплым, круг за 2,8 с
            var main = Safe.GetChild(Safe.childCount - (save != null ? 2 : 1));
            var cta = Ui.Img("cta", main, Ui.Soft, new Color32(255, 190, 110, 140));
            cta.type = Image.Type.Sliced;
            cta.raycastTarget = false;
            cta.rectTransform.Fill();
            cta.rectTransform.offsetMin = new Vector2(-22, -20);
            cta.rectTransform.offsetMax = new Vector2(22, 20);
            cta.rectTransform.SetAsFirstSibling();
            Breath.On(cta, 0, 1, 1.4f);

            // достижения, база знаний и статистика: значок, название и счёт под ним (.achbtn)
            // с сохранением под меню строка-подсказка (.savehint: 14px, поля 6 и 8), и всё меню стоит на 16 выше
            var up = save != null ? 16 : 0;
            var ach = Progress.List;
            MenuRow("medal", Loc.Tr("Достижения"), Loc.Tr("{a} из {b}", ("a", ach.Count(Progress.Done)), ("b", ach.Count)), 280 + up, () => Progress.ShowAchievements(ShowTitle), Progress.HasNew);
            MenuRow("bookmark", Loc.Tr("База знаний"), Loc.Tr("{a} из {b}", ("a", Progress.CodexCount), ("b", Progress.CodexTotal)), 218 + up, () => Progress.ShowCodex(ShowTitle));
            MenuRow("ribbon", Loc.Tr("Магазин"), Loc.Tr("Герои и режим без рекламы"), 95 + up, () => StoreScreen.Show(ShowTitle));
            MenuRow("hourglass", Loc.Tr("Статистика"), Progress.Stat("runs") > 0 ? Loc.Tr("Забегов: {a} · доставлено писем: {b}", ("a", Progress.Stat("runs")), ("b", Progress.Stat("wins"))) : Loc.Tr("Итоги твоих забегов"), 156 + up, () => Progress.ShowStats(ShowTitle));
            var gloss = Ui.Push(Safe, Loc.Tr("Справочник"), () => Menus.ShowGlossary(ShowTitle), true, 17, 128, 42);
            ((RectTransform)gloss.transform).At(new Vector2(0.5f, 0f), new Vector2(-70, 36 + up), new Vector2(130, 44));
            var sets = Ui.Push(Safe, Loc.Tr("Настройки"), () => Menus.ShowSettings(ShowTitle), true, 17, 128, 42);
            ((RectTransform)sets.transform).At(new Vector2(0.5f, 0f), new Vector2(70, 36 + up), new Vector2(130, 44));
            if (save != null)
            {
                var hint = Ui.Label("savehint", Safe, Loc.Tr("Прогресс сохраняется после каждого уровня"), 14, new Color(1f, 0.957f, 0.839f, 0.85f)).Halo(0, 2, 4, Color.black);   // .savehint: 0 2px 4px #000
                hint.raycastTarget = false;
                hint.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(380, 18));
            }

            // номер сборки: мелко внизу, с сохранением — в правом углу, чтобы не лезть на подсказку
            var ver = Ui.Label("version", Safe, "Unity " + Application.unityVersion + " · " + Loc.Lang, 11, new Color(1, 1, 1, 0.45f), save != null ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
            ver.fontSize = 9;
            ver.raycastTarget = false;
            if (save != null) ver.rectTransform.At(new Vector2(1, 0), new Vector2(-50, 4), new Vector2(92, 10));
            else ver.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0, 6), new Vector2(380, 12));
        }

        // ================= кнопка «Назад» на Android =================
        bool tourAsked;
        int frames;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) GoBack();
            // F9 в редакторе и в пробной сборке: снимки всех экранов в папку Screens (Tour.cs)
            if (Input.GetKeyDown(KeyCode.F9) && (Application.isEditor || Debug.isDebugBuild)) Tour.Start();
            // запуск с ключом -tour (снимки в GitHub): обход начинается сам, по окончании игра закрывается
            if (!tourAsked && Tour.Wanted)
            {
                if (frames++ == 0) Tour.Mark("first update");
                if (Time.realtimeSinceStartup > 4f || frames > 240) { tourAsked = true; Tour.Mark("start, frame " + frames); Tour.Start(); }
            }
        }

        /// <summary>Системная «Назад» (и Esc в редакторе) делает то же, что кнопка закрытия на экране: закрывает подсказку,
        /// верхнее окно («✕», «Назад», «Закрыть», «Отмена»), в забеге открывает паузу, на титуле выходит из игры.</summary>
        void GoBack()
        {
            if (Tip.Close()) return;
            for (var i = Top.childCount - 1; i >= 0; i--)
            {
                var c = Top.GetChild(i);
                if (!c.gameObject.activeInHierarchy) continue;
                if (c.name == "guard") return;                       // идёт переход: касания и «Назад» ждут
                if (c.name != "overlay" && c.name != "cinema") continue; // плашки сообщений и крупный показ не окна
                PressBack(c);                                         // окно без кнопки закрытия ждёт ответа игрока
                return;
            }
            if (RunFlow.Current != null) { Menus.ShowPause(); return; }
            if (PressBack(Safe)) return;                              // выбор героя, вступление
            if (screen && screen.name == "Title" && Application.platform == RuntimePlatform.Android) Application.Quit();
        }

        static bool PressBack(Transform root)
        {
            var words = new[] { "✕", Loc.Tr("Назад"), Loc.Tr("Закрыть"), Loc.Tr("Отмена"), Loc.Tr("Пропустить") };
            var buttons = root.GetComponentsInChildren<Button>(false);
            // крестик, нарисованный на рамке окна, — кнопка без текста с именем close
            foreach (var b in buttons)
                if (b.interactable && b.name == "close") { b.onClick.Invoke(); return true; }
            foreach (var w in words)
                foreach (var b in buttons)
                {
                    if (!b.interactable) continue;
                    foreach (var t in b.GetComponentsInChildren<Text>(false))
                        if (Typo.Plain(t.text) == w) { b.onClick.Invoke(); return true; }
                }
            return false;
        }

        /// <summary>Герой на титуле (.title-hero): тот, кто идёт в сохранённом забеге, или выбранный в прошлый раз.
        /// Стоит между названием и кнопками, под ногами мягкая тень, чуть покачивается. С сохранением — поменьше.</summary>
        /// <summary>v112: фонарь Ивы на вывеске дышит тёплым светом (#app.skin .logo::before). Свет считается в прямоугольнике самой картинки,
        /// вписанной в рамку 360 × lh: эллипс 6,4% её ширины на lry высоты с серединой в lx, ly; lampglow 4,9 с со сдвигом −2 с.
        /// У каждой вывески своё место фонаря; другие языки показывают английскую вывеску и берут её место
        /// (в веб-версии у них остаются места русской вывески, и свет висит мимо фонаря).</summary>
        static void LogoLamp(Image logo, float lh)
        {
            var name = logo.sprite.texture.name;   // у спрайта из Ui.Art имени нет, у картинки — имя файла
            float lx = 0.292f, ly = 0.372f, lry = 0.157f;
            if (name.EndsWith("_ru")) { lx = 0.227f; ly = 0.414f; lry = 0.154f; }
            else if (name.EndsWith("_uk")) { lx = 0.317f; ly = 0.346f; lry = 0.165f; }
            var a = logo.sprite.rect.width / logo.sprite.rect.height;
            float w = 360, h = lh;
            if (w / h > a) w = h * a; else h = w / a;
            var sp = Glow.Tinted("logolamp", new[] { 0f, 0.42f, 1f },
                new[] { new Color(1f, 226 / 255f, 150 / 255f, 0.55f), new Color(1f, 186 / 255f, 96 / 255f, 0.26f), new Color(1f, 150 / 255f, 50 / 255f, 0) });
            Glow.Breath(logo.transform, sp, new Vector2(0.5f, 0.5f), new Vector2((lx - 0.5f) * w, (ly - 0.5f) * h), new Vector2(2 * 0.064f * w, 2 * lry * h), 4.9f, 2f);
        }

        RectTransform TitleHero(string cls, bool small)
        {
            var art = Ui.Art("h/" + cls) ?? Ui.Art("h/lamp");
            if (!art) return null;
            float w = small ? 170 : 230, h = small ? 200 : 272, top = small ? 171 : 196;   // .title-hero.small: под ужатым логотипом (163 + 8)
            var box = Ui.Node("title hero", Safe);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 1);
            box.pivot = new Vector2(0.5f, 0);
            box.sizeDelta = new Vector2(w, h);
            box.anchoredPosition = new Vector2(0, -(top + h));
            // .title-hero::before: мягкое пятно (22, 14, 52) .66 → .38 на 55% → 0, 72% ширины, 20 высотой, низ на 6 ниже ног
            var shade = Ui.Img("shade", box, Glow.Radial("titleshade", new[] { 0f, 0.55f, 1f }, new[] { 0.66f, 0.38f, 0f }), new Color32(22, 14, 52, 255));
            shade.raycastTarget = false;
            shade.rectTransform.At(new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(w * 0.72f, 20));
            var img = Ui.Img("hero", box, art, Color.white);
            img.preserveAspect = true;
            img.rectTransform.Fill();
            // v106: фонарь в руке Ивы дышит тёплым светом и качается вместе с ней (.title-hero[data-h="lamp"]::after):
            // круг 34% ширины с серединой на 69,2% / 40,6% рамки, lampglow 4,6 с. У других героев фонаря нет
            if (cls == "lamp")
                Glow.Breath(box, Glow.Tinted("herolamp", new[] { 0f, 0.36f, 1f },
                        new[] { new Color(1f, 226 / 255f, 150 / 255f, 0.62f), new Color(1f, 186 / 255f, 96 / 255f, 0.3f), new Color(1f, 150 / 255f, 50 / 255f, 0) }),
                    new Vector2(0.692f, 0.406f), Vector2.zero, new Vector2(w * 0.34f, w * 0.34f), 4.6f, 0);
            box.gameObject.AddComponent<HeroSway>();
            box.SetAsFirstSibling();   // кнопки и название — поверх героя
            // неподвижная метка линии ног: сама фигура поднимается и покачивается, фон за ней ходить не должен
            var mark = Ui.Node("feet", Safe);
            mark.anchorMin = mark.anchorMax = new Vector2(0.5f, 1);
            mark.pivot = new Vector2(0.5f, 0);
            mark.sizeDelta = new Vector2(w, 1);
            // линия ног веба: offsetTop + offsetHeight .title-hero (197 + 270 = 467, у малого 171 + 200 = 371). Метка стояла
            // на 6 выше (462 и 365): фон на титуле был поднят на 5–6 точек выше веба (дома и фонари выше)
            mark.anchoredPosition = new Vector2(0, -(small ? 371 : 467));
            mark.SetAsFirstSibling();
            return mark;
        }

        /// <summary>Заставка (первый запуск или «Посмотреть заставку» в настройках), потом титул.</summary>
        public void PlayCinema()
        {
            RunFlow.Drop();
            Clear();
            Corner("end");
            Cinema.Play(Defs, ShowTitle);
        }

        /// <summary>Страница вступления перед новым забегом (goIntro): картинка, название, рассказ и три правила.</summary>
        internal void ShowIntro(string cls, System.Action start)
        {
            Clear();
            ScreenIn("intro");
            Corner("heroes");
            screen = new GameObject("Intro");
            screen.transform.SetParent(transform, false);
            Background(Back, BgFor(Defs, 0));
            var col = Ui.Node("intro", Safe).Box(0, 84, 400, 760);
            col.Column(26, TextAnchor.UpperCenter);
            var page = Ui.Node("page", col);
            page.Column(9, TextAnchor.UpperCenter, 22, 22, 14, 20);
            // название стоит над картинкой (#app.skin .page h1 { order: -1 })
            // .page h1: 30px, длинное название (больше 14 знаков) 26px (h1.long); высота строки 1.05.
            // Своя высота строки у шрифта больше: заголовок занимал 44 вместо 31.5 и картинка стояла на 13 ниже
            var storyTitle = Defs.StoryStr("title") ?? "";
            var hs = storyTitle.Length > 14 ? 26 : 30;
            var h1 = Ui.Label("title", page, storyTitle, hs, new Color32(0x5A, 0x2A, 0x26, 0xFF), TextAnchor.MiddleCenter, true);
            h1.fontStyle = FontStyle.Bold;   // .page h1: заголовок жирный
            h1.LineHeight(1.05f);
            h1.Balance(250);   // text-wrap: balance
            h1.verticalOverflow = VerticalWrapMode.Overflow;
            h1.Pref(250, hs * 1.05f * h1.LinesAt(250));
            page.Pref(372);
            Ui.Frame(page, "ui2/parch", 0.47f, 4.7f, 35.7f, 4.7f, 8.5f);
            Glow.ParchLamp(page);   // v109: фонарь над пергаментом дышит тёплым светом
            var brown = new Color32(0x5A, 0x2A, 0x26, 0xFF);
            // на картинке вступления нарисована Ива: другим героям вместо неё — сам герой
            var pic = cls == "lamp" ? Ui.Art("pic/story_intro") : null;
            var art = Ui.Node("art", page);
            art.Pref(318, 220);   // .book-art 318×220 (поля страницы 27)
            art.gameObject.AddComponent<RectMask2D>();
            var img = Ui.Img("pic", art, pic ? pic : Ui.Art("h/" + cls), Color.white);
            img.rectTransform.Fill();
            if (pic)
            {
                var fit = img.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)pic.texture.width / pic.texture.height;
            }
            else img.preserveAspect = true;
            // тёмная рамка вокруг картинки (.book-art: border 3px solid var(--ink))
            for (var side = 0; side < 4; side++)
            {
                var edge = Ui.Img("edge", art, null, Ui.Ink).rectTransform;
                edge.anchorMin = new Vector2(side == 1 ? 1 : 0, side == 2 ? 1 : 0);
                edge.anchorMax = new Vector2(side == 0 ? 0 : 1, side == 3 ? 0 : 1);
                edge.pivot = new Vector2(side == 1 ? 1 : 0, side == 2 ? 1 : 0);
                edge.sizeDelta = side < 2 ? new Vector2(3, 0) : new Vector2(0, 3);
                edge.anchoredPosition = Vector2.zero;
            }
            var story = Ui.Label("story", page, Defs.StoryHero("intro", cls) ?? "", 17, Ui.Ink, TextAnchor.UpperLeft);
            story.LineHeight(1.25f);   // .page p: 17px, строки 21.25 (было 19.4)
            story.Pref(318);   // .page p: 318 (поля страницы 27); было 328 — под более широкие буквы Unity
            var rules = new List<string>
            {
                Loc.Tr("<b>Огонёк.</b> Каждый даёт атакам +{b} урона. На {m} Огоньках лампа бьёт врага на {d}.", ("b", Balance.FlameBonus), ("m", Balance.FlameMax), ("d", Balance.BurstDmg)),
                Loc.Tr("<b>Меню</b> в углу: пауза, справочник и выход. Прогресс сохраняется сам."),
            };
            var path = Json.Str(Json.Get(Json.Obj(Json.Get(Json.Obj(Json.Get(Data.Raw, "storyText")), Defs.StoryId)), "pathRule"));
            if (path != null) rules.Add(path.Replace("{total}", Defs.MaxSteps.ToString()));
            // список правил: точка слева, строки продолжения стоят под текстом, а не под точкой (ul с отступом)
            var list = Ui.Node("rules", page);
            list.Column(0, TextAnchor.UpperLeft, 0, 0, 1, 0);   // ul: 10 под текстом, пункты вплотную (li без отступов)
            list.Pref(318);
            foreach (var r in rules)
            {
                var row = Ui.Node("rule", list);
                row.Line(0, TextAnchor.UpperLeft);
                row.Pref(318);
                // маркер списка: середина точки на 4,5 правее начала строки, как у веба (буквы теперь стоят на местах Chrome,
                // и «  •» с двумя пробелами уходил на 6 правее)
                var dotBox = Ui.Node("dotbox", row);
                dotBox.Pref(18, 18.75f);
                var dot = Ui.Label("dot", dotBox, "•", 15, Ui.Ink, TextAnchor.UpperLeft);
                dot.rectTransform.Fill();
                dot.rectTransform.offsetMin = new Vector2(2.2f, 0);
                var rl = Ui.Label("text", row, r, 15, Ui.Ink, TextAnchor.UpperLeft);
                rl.LineHeight(1.25f);   // li: 15px, строки 18.75
                rl.Pref(300);   // li: 300 (ul отступ 18)
            }
            // .btn.big шириной по подписи (поля 44): de «Aufbrechen» 238.6, в постоянные 178 подпись ужималась
            Ui.Push(col, Loc.Tr("В путь"), () => { Sound.Sfx("click"); start(); }, false, 30, 178, 68).FitWidth(88, 0, 360);
        }

        /// <summary>Строка меню на титуле: значок, название и мелкая строка под ним; точка — есть новое.</summary>
        void MenuRow(string icon, string title, string sub, float y, System.Action onClick, bool dot = false)
        {
            var b = Ui.Push(Safe, "", () => { Sound.Sfx("click"); onClick(); }, true, 20, 270, 50);
            var rt = (RectTransform)b.transform;
            rt.At(new Vector2(0.5f, 0f), new Vector2(0, y), new Vector2(270, 50));
            var label = b.GetComponentInChildren<Text>();
            Ui.TwoLines(label, title, sub, 85, 14);
            var ic = Ui.Img("icon", rt, "r2/" + icon);
            ic.preserveAspect = true;
            ic.rectTransform.At(new Vector2(0, 0.5f), new Vector2(56, 0), new Vector2(38, 38));
            // .achbtn > .mico: filter drop-shadow(0 2px 2px rgba(0, 0, 0, .6)) — мягкая тень на 2 ниже значка
            var pad = 0f;
            var shade = ic.sprite ? Ui.DropGlow(ic.sprite, 2f / 38, out pad) : null;
            if (shade)
            {
                var sh = Ui.Img("icon shadow", rt, shade, new Color(0, 0, 0, 0.6f));
                sh.raycastTarget = false;
                sh.preserveAspect = true;
                sh.rectTransform.At(new Vector2(0, 0.5f), new Vector2(56, -2), Vector2.one * 38 * (1 + 2 * pad));
                sh.transform.SetSiblingIndex(ic.transform.GetSiblingIndex());
            }
            if (dot)
            {
                var d = Ui.Img("newdot", rt, Ui.Circle, Ui.Red);
                d.rectTransform.At(new Vector2(1, 1), new Vector2(-8, -8), new Vector2(12, 12));
            }
        }

        /// <summary>Новая игра поверх сохранения: сначала спросить, ведь сохранённый забег пропадёт. Окно то же, что «Сбросить
        /// прогресс?» (.askbox). Как в веб-версии, «Начать заново» сразу стирает сохранение (раньше «Продолжить» оставалось,
        /// если вернуться с выбора героя), а урон, монеты и время брошенного забега идут в общий счёт статистики.</summary>
        void AskNewGame(SaveFile save)
        {
            Menus.Ask(Loc.Tr("Начать заново?"), Loc.Tr("Сохранённый забег на уровне {n} из {total} будет потерян.", ("n", save.Run.Step + 1), ("total", Defs.MaxSteps)),
                Loc.Tr("Начать заново"), () =>
                {
                    Menus.Close();
                    Progress.Abandon(save.Run);
                    RunFlow.ClearSave(Defs);
                    ShowHeroes();
                }, Menus.Close);
        }

        /// <summary>Тур: титул и окно «Начать заново?» над сохранённым забегом (кадр 48_ask_new).</summary>
        internal void TourAskNew()
        {
            ShowTitle();
            var s = RunFlow.LoadSave(Defs);
            if (s != null) AskNewGame(s);
        }

        public void ShowHeroes()
        {
            Clear();
            ScreenIn("heroes");
            Corner("heroes");
            screen = HeroSelect.Show(Data, Defs, Settings.Cls, Settings.Diff, (cls, diff) =>
            {
                Settings.Cls = cls;
                Settings.Diff = diff;
                Clear();
                // страница вступления перед первым шагом; в настройках её можно пропускать
                if (Settings.SkipIntro) new RunFlow(Defs, cls, diff).Start();
                else ShowIntro(cls, () => { Clear(); new RunFlow(Defs, cls, diff).Start(); });
            }, ShowTitle).gameObject;
        }

        void OnApplicationPause(bool paused)
        {
            AudioListener.pause = paused;
            if (paused) { RunFlow.Current?.SaveNow(); Progress.Flush(); }
        }

        void OnApplicationQuit()
        {
            RunFlow.Current?.SaveNow();
            Progress.Flush();
        }
    }
}

namespace Fitil.Game
{
    /// <summary>Герой на титуле поднимается на место и тихо покачивается (rise и herosway в css/style.css).</summary>
    public sealed class HeroSway : MonoBehaviour
    {
        RectTransform rt;
        CanvasGroup cg;
        Vector2 home;
        float age;

        void Awake()
        {
            rt = (RectTransform)transform;
            cg = Ui.Cg(gameObject);
            cg.blocksRaycasts = false;
            cg.alpha = 0;
        }

        void Start() => home = rt.anchoredPosition;

        void Update()
        {
            age += Time.unscaledDeltaTime;
            // rise: 0,6 с после короткой задержки
            var k = Mathf.Clamp01((age - 0.1f) / 0.6f);
            var e = 1 - (1 - k) * (1 - k);
            cg.alpha = e;
            rt.anchoredPosition = home + new Vector2(0, -40 * (1 - e));
            // herosway: ±0,6° за 5,2 с вокруг ступней
            var sway = age > 0.7f ? Mathf.Cos((age - 0.7f) / 5.2f * Mathf.PI * 2) : 1f;
            rt.localRotation = Quaternion.Euler(0, 0, 0.6f * sway);
        }
    }
}
