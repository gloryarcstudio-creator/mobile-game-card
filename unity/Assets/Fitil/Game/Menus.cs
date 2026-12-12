// Окна поверх экрана: настройки, пауза забега, справочник, сброс прогресса (showSettings, showPause,
// showGlossary, askReset в game.js). Панель — нарисованная рамка ui2/panel с крестиком в правом верхнем углу.
using System;
using System.Collections.Generic;
using Fitil.Core;
using Fitil.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public static class Menus
    {
        static GameObject open;   // открытое окно: новое заменяет прежнее

        static readonly Color Title = new Color32(0xFF, 0xE2, 0xA0, 0xFF);
        static readonly Color Soft = new Color32(0xC9, 0xC0, 0xD8, 0xFF);
        static readonly Color Line = new Color32(0x6C, 0x5A, 0x8C, 0xFF);

        public static void Close()
        {
            if (open) UnityEngine.Object.Destroy(open);
            open = null;
        }

        /// <summary>Новое окно во весь экран на месте прежнего (достижения, статистика, база знаний).</summary>
        public static GameObject Window(out RectTransform layer)
        {
            Close();
            open = Overlay.Open(out layer);
            return open;
        }

        /// <summary>Панель .settings: тёмная рамка ui2/panel, заголовок, крестик. Высота — по содержимому.</summary>
        static RectTransform Panel(string title, float top, Action onClose, out RectTransform layer, int padBottom = 30, float height = 0, float left = 24, float width = 352, float scale = 0.494f)
        {
            Close();
            open = Overlay.Open(out layer);
            var col = Ui.Node("panel", layer).Box(left, top, width, height > 0 ? height : 100);
            col.Column(0, TextAnchor.UpperCenter, 24, 24, 16, padBottom);
            // высота по содержимому; заданная высота — для окна с прокруткой (справочник)
            if (height <= 0) col.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var frame = Ui.Frame(col, "ui2/panel", scale, 4 * scale, 100 * scale, 4 * scale, 20 * scale);
            if (!frame.sprite) frame.color = new Color32(0x22, 0x1C, 0x30, 0xF5);
            var t = Ui.Label("title", col, title, 26, Title, TextAnchor.MiddleCenter, true).Shadow(2f);
            t.Pref(216, 34);
            // крестик нарисован на рамке: нажатие ловится прямо на нём
            var x = Ui.Hit("close", col, () => { Sound.Sfx("click"); onClose(); });
            x.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var xr = (RectTransform)x.transform;
            xr.anchorMin = xr.anchorMax = new Vector2(1, 1);
            xr.pivot = new Vector2(0.5f, 0.5f);
            xr.sizeDelta = new Vector2(44, 44);
            xr.anchoredPosition = new Vector2(-30, -30);
            if (!frame.sprite) Ui.Label("x", xr, "✕", 24, Ui.Paper).rectTransform.Fill();
            return col;
        }

        static void Sep(RectTransform col)
        {
            var box = Ui.Node("sline", col);
            box.Pref(300, 26);
            var l = Ui.Img("line", box, null, new Color(Line.r, Line.g, Line.b, 0.8f));
            l.rectTransform.anchorMin = new Vector2(0, 0.5f);
            l.rectTransform.anchorMax = new Vector2(1, 0.5f);
            l.rectTransform.sizeDelta = new Vector2(0, 2);
        }

        // ================= настройки =================
        /// <summary>Настройки. back — куда вернуться по крестику (null — просто закрыть).</summary>
        public static void ShowSettings(Action back = null)
        {
            // языков тринадцать (пять рядов): окно стоит выше, чем раньше, чтобы низ рамки остался на экране
            var col = Panel(Loc.Tr("Настройки"), 114, () => { if (back != null) back(); else Close(); }, out _);

            // Высоты и зазоры как в веб-версии (.sicons 84 с кнопками на 4 ниже, .sline 2 с полями 12, .srow 32 через 10,
            // язык: подпись 24 и ряды 20 через 4, строки .trow 24 через 9). Раньше круглые кнопки стояли на 12 выше,
            // а строки громкости и языков были выше по 44 и 24 и ползунок шире (150 вместо 116)
            Ui.Node("gap", col).Pref(304, 8);
            // четыре круглых кнопки: достижения, справочник, статистика, сброс
            var icons = Ui.Node("sicons", col);
            icons.Line(0, TextAnchor.UpperCenter);
            icons.Pref(304, 84);
            Icon(icons, "medal", Loc.Tr("Достижения"), () => Progress.ShowAchievements(() => ShowSettings(back)));
            Icon(icons, "magnifier", Loc.Tr("Справочник"), () => ShowGlossary(() => ShowSettings(back)));
            Icon(icons, "hourglass", Loc.Tr("Статистика"), () => Progress.ShowStats(() => ShowSettings(back)));
            Icon(icons, "sootbroom", Loc.Tr("Сбросить"), () => AskReset(back));
            Sep(col);

            Volume(col, "sfx", Loc.Tr("Звуки"), "horn", Sound.SfxVolume);
            Ui.Node("gap", col).Pref(304, 10);
            Volume(col, "music", Loc.Tr("Музыка"), "musicbox", Sound.MusicVolume);
            Sep(col);

            // язык: названия языков на них самих; смена языка перезапускает экран
            // название строки сверху, языки под ним по три в ряд во всю ширину
            var langs = Ui.Node("langrow", col);
            langs.Column(4, TextAnchor.UpperLeft);
            langs.Pref(304);
            Ui.Label("label", langs, Loc.Tr("Язык"), 15, Ui.Paper, TextAnchor.MiddleLeft, true).Pref(304, 24);
            RectTransform row = null;
            for (var li = 0; li < Loc.Langs.Length; li++)
            {
                if (li % 3 == 0)
                {
                    row = Ui.Node("trow", langs);
                    row.Line(4, TextAnchor.MiddleLeft);
                    row.Pref(304, 20);   // .langrow: кружок 20 и шаг рядов 4
                }
                var key = Loc.Langs[li];
                var name = Loc.LangNames[key];
                Radio(row, name, Loc.Lang == key, 99, () =>
                {
                    if (Loc.Lang == key) return;
                    Settings.Lang = key;
                    Boot.Instance.Relaunch(() => ShowSettings());
                });
            }

            Ui.Node("gap", col).Pref(304, 9);
            var toggles = Ui.Node("toggles", col);
            toggles.Column(9, TextAnchor.UpperLeft);
            toggles.Pref(304);
            Toggle(toggles, Loc.Tr("Вступление"), Loc.Tr("Показывать"), Loc.Tr("Пропускать"), !Settings.SkipIntro, v => Settings.SkipIntro = !v, back);
            Toggle(toggles, Loc.Tr("Анимации"), Loc.Tr("Обычные"), Loc.Tr("Быстрые"), !Settings.Fast, v => Settings.Fast = !v, back);
            Toggle(toggles, Loc.Tr("Снегопад"), Loc.Tr("Идёт"), Loc.Tr("Нет"), Settings.Snow, v => Settings.Snow = v, back);
            Toggle(toggles, Loc.Tr("Розыгрыш карты"), Loc.Tr("В 2 касания"), Loc.Tr("В 1 касание"), !Settings.OneTap, v => Settings.OneTap = !v, back);
            Toggle(toggles, Loc.Tr("Реплики врагов"), Loc.Tr("Показывать"), Loc.Tr("Скрывать"), Settings.Lines, v => Settings.Lines = v, back);
            Sep(col);
            // заставку можно пересмотреть, пока не идёт забег
            if (RunFlow.Current == null && Cinema.Has(Boot.Instance.Defs))
            {
                var link = Ui.Hit("cinema", col, () => { Sound.Sfx("click"); Close(); Boot.Instance.PlayCinema(); });
                link.Pref(304, 30);
                Link(link, Loc.Tr("Посмотреть заставку"));
            }
            // Европа: игрок вправе передумать насчёт рекламы по интересам — окно Google открывается отсюда
            if (Store.Ads != null && Store.Ads.PrivacyOptions)
            {
                var link = Ui.Hit("privacy", col, () => { Sound.Sfx("click"); Store.Ads.ShowPrivacyOptions(null); });
                link.Pref(304, 30);
                Link(link, Loc.Tr("Согласие на рекламу"));
            }
            // политика конфиденциальности студии: раздел этой игры на сайте
            {
                var link = Ui.Hit("policy", col, () => { Sound.Sfx("click"); Application.OpenURL(PolicyUrl); });
                link.Pref(304, 30);
                Link(link, Loc.Tr("Политика конфиденциальности"));
            }
            var foot = Ui.Label("sfoot", col, Loc.Tr("Версия {v}", ("v", Application.version)), 12, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft);
            foot.Pref(304, 18);
            // пять касаний по строке версии открывают окно с состоянием согласия и рекламы (работает и в сборке из магазина)
            foot.raycastTarget = true;
            var fb = foot.gameObject.AddComponent<Button>();
            fb.transition = Selectable.Transition.None;
            fb.onClick.AddListener(() =>
            {
                if (Time.unscaledTime - diagAt > 3f) diagTaps = 0;
                diagAt = Time.unscaledTime;
                if (++diagTaps >= 5) { diagTaps = 0; ShowDiag(back); }
            });
        }

        static int diagTaps;
        static float diagAt;

        /// <summary>Скрытая диагностика: согласие, реклама, аналитика. Текст сразу копируется в буфер. Id и ключей в нём нет.</summary>
        static void ShowDiag(Action back)
        {
            var text = "Последний луч " + Application.version + " (" + Application.platform + ", " + (Debug.isDebugBuild ? "разработка" : "выпуск") + ")"
                + "\nАналитика подключена: " + (Analytics.Any ? "да" : "нет") + ", Tenjin: " + (SdkIds.TenjinKey != null ? "ключ есть" : "ключа нет")
                + "\nСеть: " + Application.internetReachability
                + "\n" + (Store.Ads != null ? Store.Ads.Diag : "Реклама: плагина нет, идёт тестовый отсчёт");
            GUIUtility.systemCopyBuffer = text;
            var col = Panel("Диагностика", 150, () => ShowSettings(back), out _, 44);
            col.GetComponent<VerticalLayoutGroup>().spacing = 11;
            Ui.Label("diag", col, text, 12, new Color(1, 1, 1, 0.85f), TextAnchor.UpperLeft).Pref(300);
            Ui.Label("hint", col, "Текст скопирован в буфер.", 12, new Color(1, 1, 1, 0.6f)).Pref(300);
            Ui.Push(col, Loc.Tr("Закрыть"), () => ShowSettings(back), true, 18, 260, 48);
        }

        public const string PolicyUrl = "https://protekgames.com/privacy/#last-ray";

        // подчёркнутая ссылка шрифтом заголовков (.slink)
        static void Link(Component link, string text)
        {
            var t = Ui.Label("t", link.transform, text, 14, Ui.GoldHi, TextAnchor.MiddleCenter, true);
            t.rectTransform.Fill();
            var u = Ui.Img("u", link.transform, (Sprite)null, Ui.GoldHi);
            u.rectTransform.anchorMin = u.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            u.rectTransform.sizeDelta = new Vector2(t.preferredWidth, 1);
            u.rectTransform.anchoredPosition = new Vector2(0, -9);
        }

        static void Icon(RectTransform parent, string art, string label, Action onClick)
        {
            var box = Ui.Node("icon", parent);
            box.Pref(76, 84);
            box.Column(1, TextAnchor.UpperCenter, 0, 0, 4, 0);   // кнопка на 4 ниже верха .sicons
            var ring = Ui.Img("round", box, "ui2/round");
            if (!ring.sprite) { ring.sprite = Ui.Circle; ring.color = new Color32(0x3A, 0x2E, 0x48, 0xFF); }
            ring.raycastTarget = true;
            ring.Pref(56, 62);
            var pic = Ui.Img("pic", ring.transform, "r2/" + art);
            pic.preserveAspect = true;
            pic.rectTransform.Fill();
            pic.rectTransform.offsetMin = new Vector2(9, 8);
            pic.rectTransform.offsetMax = new Vector2(-9, -14);
            Ui.IconLift(pic, 38);
            Ui.Label("label", box, label, 13, Ui.GoldHi).Fit(9).Pref(76, 17);
            var b = box.gameObject.AddComponent<Button>();
            b.targetGraphic = ring;
            b.onClick.AddListener(() => { Sound.Sfx("click"); onClick(); });
        }

        static void Volume(RectTransform col, string kind, string label, string art, float v)
        {
            // .srow 32: значок 36 посреди места 64 (#app.skin .srow .sico), подпись 70, ползунок 116, число 30, зазоры 8
            var row = Ui.Node("srow", col);
            row.Line(8, TextAnchor.MiddleLeft);
            row.Pref(304, 32);
            var sico = Ui.Node("sico", row);
            sico.Pref(64, 32);
            var ico = Ui.Img("ico", sico, "r2/" + art);
            ico.preserveAspect = true;
            ico.rectTransform.anchorMin = ico.rectTransform.anchorMax = ico.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            ico.rectTransform.sizeDelta = new Vector2(36, 36);
            Ui.IconLift(ico, 36);
            Ui.Label("label", row, label, 17, Ui.Paper, TextAnchor.MiddleLeft, true).Pref(70, 30);
            var val = Ui.Label("val", row, "", 14, Ui.GoldHi, TextAnchor.MiddleRight);   // .sval
            var s = Slider(row, 116);
            val.transform.SetAsLastSibling();
            val.Pref(30, 30);
            s.value = Mathf.Round(v * 20);
            val.text = Mathf.RoundToInt(s.value * 5).ToString();
            s.onValueChanged.AddListener(x =>
            {
                val.text = Mathf.RoundToInt(x * 5).ToString();
                Sound.SetVolume(kind, x / 20f);
            });
            // звук-образец, чтобы услышать громкость
            if (kind == "sfx")
            {
                var up = s.gameObject.AddComponent<PointerUp>();
                up.Up = () => Sound.Sfx("coin");
            }
        }

        static Slider Slider(RectTransform parent, float w)
        {
            var rt = Ui.Node("slider", parent);
            rt.Pref(w, 32);
            // невидимая площадка на всю строку ползунка: по ней ловится нажатие и перетаскивание
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var s = rt.gameObject.AddComponent<Slider>();
            // .srow input[type=range]: коробка 18 вместе с тёмной каймой 2 (рамка внутри, а не снаружи, как была Outline),
            // внутри #2a2333 и золото #d8a94a до значения, сверху тень inset 0 2px 0 rgba(0, 0, 0, .35)
            var track = Ui.Round("track", rt, Ui.WebInk).Radius(4);
            track.rectTransform.anchorMin = new Vector2(0, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0, 18);
            var bed = Ui.Round("bed", track.transform, new Color32(0x2A, 0x23, 0x33, 0xFF)).Radius(2);
            bed.rectTransform.Fill();
            bed.rectTransform.offsetMin = new Vector2(2, 2);
            bed.rectTransform.offsetMax = new Vector2(-2, -2);
            var area = Ui.Node("fill area", rt);
            area.anchorMin = new Vector2(0, 0.5f);
            area.anchorMax = new Vector2(1, 0.5f);
            area.sizeDelta = new Vector2(-4, 14);
            var fill = Ui.Round("fill", area, new Color32(0xD8, 0xA9, 0x4A, 0xFF)).Radius(2);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var inset = Ui.Img("inset", rt, (Sprite)null, new Color(0, 0, 0, 0.35f));
            inset.raycastTarget = false;
            inset.rectTransform.anchorMin = new Vector2(0, 0.5f);
            inset.rectTransform.anchorMax = new Vector2(1, 0.5f);
            inset.rectTransform.pivot = new Vector2(0.5f, 1);
            inset.rectTransform.sizeDelta = new Vector2(-6, 2);
            inset.rectTransform.anchoredPosition = new Vector2(0, 7);
            // ручка (::-webkit-slider-thumb): 22×32 вместе с каймой 2 var(--ink), скругление 4, linear-gradient(#c9ccd8, #7a7f90)
            // сверху вниз; ходит внутри каймы ползунка, её середина от 13 до ширины без 13. Была ровно-светлой и на 3 больше
            var harea = Ui.Node("handle area", rt);
            harea.Fill();
            harea.offsetMin = new Vector2(13, 0);
            harea.offsetMax = new Vector2(-13, 0);
            var handle = Ui.Round("handle", harea, Ui.WebInk).Radius(4);
            // Slider сам растягивает ручку на всю высоту строки (32): sizeDelta по высоте — добавка к ней, а не размер
            handle.rectTransform.sizeDelta = new Vector2(22, 0);
            handle.raycastTarget = true;
            var face = Ui.Round("face", handle.transform, Color.white).Radius(2);
            face.raycastTarget = false;
            face.rectTransform.Fill();
            face.rectTransform.offsetMin = new Vector2(2, 2);
            face.rectTransform.offsetMax = new Vector2(-2, -2);
            VGrad.On(face, new[] { 0f, 1f }, new Color32(0xC9, 0xCC, 0xD8, 0xFF), new Color32(0x7A, 0x7F, 0x90, 0xFF));
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = 0;
            s.maxValue = 20;
            s.wholeNumbers = true;
            return s;
        }

        static RectTransform Row(RectTransform col, string label)
        {
            var row = Ui.Node("trow", col);
            row.Line(6, TextAnchor.MiddleLeft);
            // длинная подпись («Розыгрыш карты») встаёт в две строки, как в веб-версии, а не мельчает
            // .tlabel: 16px, строка 24 (normal у Kurale), в две строки 48. Было 15px с шагом 20, а одно длинное слово
            // (de «Animationen») ужималось подбором кегля; в веб-версии оно чуть выходит за свои 84 и не мельчает
            var l = Ui.Label("label", row, label, 16, Ui.Paper, TextAnchor.MiddleLeft, true);
            // .trow: подпись 84, два переключателя по 104, зазоры 6 (было 96 и 100: переключатели стояли на 12 правее)
            var cjk = Loc.Lang == "ja" || Loc.Lang == "zh";   // там слова без пробелов: кегль подбирает SolidFit, как раньше
            var two = !cjk && l.preferredWidth > 84 && label.Contains(" ");
            l.LineHeight(1.5f);
            if (two || cjk) l.Fit(11);
            else l.OneLine();
            l.Pref(84, two ? 48 : 24);
            row.Pref(304, two ? 48 : 24);   // .trow 24, в две строки 48
            return row;
        }

        static void Toggle(RectTransform col, string label, string a, string b, bool first, Action<bool> set, Action back)
        {
            var row = Row(col, label);
            Radio(row, a, first, 104, () => { set(true); ShowSettings(back); });
            Radio(row, b, !first, 104, () => { set(false); ShowSettings(back); });
        }

        static void Radio(RectTransform row, string text, bool on, float w, Action pick)
        {
            var box = Ui.Node("radio", row);
            box.Line(5, TextAnchor.MiddleLeft);
            box.Pref(w > 0 ? w : 66, 30);
            var ring = Ui.Img("ring", box, Ui.Circle, on ? Ui.Gold : new Color32(0x8A, 0x7A, 0xA8, 0xFF));
            ring.Pref(20, 20);
            var inner = Ui.Img("in", ring.transform, Ui.Circle, new Color32(0x1A, 0x15, 0x20, 0xFF));
            inner.rectTransform.Fill();
            inner.rectTransform.offsetMin = new Vector2(2, 2);
            inner.rectTransform.offsetMax = new Vector2(-2, -2);
            if (on)
            {
                var dot = Ui.Img("dot", inner.transform, Ui.Circle, Ui.GoldHi);
                dot.rectTransform.Fill();
                dot.rectTransform.offsetMin = new Vector2(3, 3);
                dot.rectTransform.offsetMax = new Vector2(-3, -3);
            }
            var t = Ui.Label("text", box, text, 14, on ? Ui.GoldHi : Soft, TextAnchor.MiddleLeft);
            t.Fit(9);
            t.Pref(w > 0 ? w - 25 : 41, 28);
            var hit = box.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var btn = box.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.onClick.AddListener(() => { Sound.Sfx("click"); pick(); });
        }

        // ================= пауза =================
        /// <summary>Пауза во время забега: справочник, настройки и выход в главное меню.</summary>
        public static void ShowPause()
        {
            var flow = RunFlow.Current;
            if (flow == null) { ShowGlossary(); return; }
            var col = Panel(Loc.Tr("Пауза"), 230, Close, out _, 44);
            // отступы как у окна паузы в веб-версии: между подписями шире, чем между кнопками
            col.GetComponent<VerticalLayoutGroup>().spacing = 11;
            col.GetComponent<VerticalLayoutGroup>().padding.bottom = 44;   // .pausebox: поле снизу 44
            Ui.Label("who", col, flow.Hero.Name + " · " + flow.DiffName, 14, new Color(1, 1, 1, 0.8f)).Pref(270, 30);
            // .ovhint: строки 17.5, поле снизу 4, до первой кнопки 11. Пустой узел-зазор давал ещё 11: кнопки стояли на 6 ниже
            var hint = Ui.Label("hint", col, Loc.Tr(flow.InFight
                ? "Прогресс сохранён до начала этого боя. Если выйти, бой начнётся заново."
                : "Прогресс сохранён. Можно выйти и вернуться позже."), 14, new Color(1, 1, 1, 0.8f));
            hint.Lines(1.25f, 270);
            hint.alignment = TextAnchor.UpperCenter;
            hint.GetComponent<LayoutElement>().preferredHeight += 4;
            Ui.Push(col, Loc.Tr("Вернуться в игру"), Close, false, 20, 260, 50);
            Ui.Push(col, Loc.Tr("Справочник"), () => ShowGlossary(ShowPause), true, 20, 260, 50);
            Ui.Push(col, Loc.Tr("Настройки"), () => ShowSettings(ShowPause), true, 20, 260, 50);
            Ui.Push(col, Loc.Tr("Главное меню"), () =>
            {
                if (flow.FightBusy) { Hud.Toast(Loc.Tr("Дождись конца хода")); return; }
                Close();
                flow.Quit();
            }, true, 20, 260, 50);
        }

        // ================= справочник =================
        /// <summary>Справочник: ключевые слова игры и их пояснения.</summary>
        public static void ShowGlossary(Action back = null)
        {
            // то же окно в рамке, что и настройки, во всю высоту экрана (.ov-inner: inset 58 9 10); закрывается крестиком
            var col = Panel(Loc.Tr("Справочник"), 58, () => { if (back != null) back(); else Close(); }, out _, 90, 792, 9, 382, 0.53f);
            // заголовок — h2 24px жирный золотой в строке 30 с поля 23 (не лента 26px, как у настроек)
            col.GetComponent<VerticalLayoutGroup>().padding.top = 23;
            var title = col.Find("title").GetComponent<Text>();
            title.fontSize = 24;
            title.fontStyle = FontStyle.Bold;
            title.color = Ui.GoldHi;
            title.Pref(216, 30);
            // .gloss: поле 8 под заголовком, ширина 306 от x 47, низ на 90 выше края окна; края списка мягко гаснут
            Ui.Node("gap", col).Pref(318, 8);
            var list = ScrollList(col, 318);
            list.parent.GetComponent<RectMask2D>().softness = new Vector2Int(0, 8);
            var lay = list.GetComponent<VerticalLayoutGroup>();
            lay.spacing = 0;
            lay.padding = new RectOffset(6, 6, 4, 16);
            var paper = new Color(Ui.Paper.r, Ui.Paper.g, Ui.Paper.b, 0.92f);
            var gl = Json.Arr(Json.Get(Boot.Instance.Data.Raw, "gloss"));
            var first = true;
            if (gl != null)
                foreach (var item in gl)
                {
                    var pair = Json.Arr(item);
                    if (pair == null || pair.Count < 2) continue;
                    // dt 17px (строка 26) с полем 10, у первого 4; dd 15px, строки 18, поле 2
                    Ui.Node("gap", list).Pref(306, first ? 4 : 10);
                    first = false;
                    Ui.Label("dt", list, Json.Str(pair[0]), 17, Ui.GoldHi, TextAnchor.MiddleLeft, true).Pref(306, 26);
                    Ui.Node("gap", list).Pref(306, 2);
                    Ui.Label("dd", list, Json.Str(pair[1]), 15, paper, TextAnchor.UpperLeft).Lines(1.2f, 306);
                }
        }

        /// <summary>Прокручиваемый столбик во всю оставшуюся высоту: возвращает узел для строк.</summary>
        public static RectTransform ScrollList(RectTransform parent, float w)
        {
            var view = Ui.Node("scroll", parent);
            var le = view.Pref(w, 100);
            le.flexibleHeight = 1;
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var content = Ui.Node("content", view);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            content.Column(4, TextAnchor.UpperLeft, 6, 6, 4, 12);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 30;
            sr.viewport = view;
            return content;
        }

        // ================= сброс =================
        static void AskReset(Action back)
        {
            Ask(Loc.Tr("Сбросить прогресс?"), Loc.Tr("Сохранённый забег, статистика и достижения будут удалены. Настройки и покупки останутся."),
                Loc.Tr("Сбросить"), () =>
            {
                var flow = RunFlow.Current;
                if (flow != null && flow.FightBusy) { Hud.Toast(Loc.Tr("Дождись конца хода")); return; }
                Close();
                if (flow != null) flow.Quit(false);
                RunFlow.ClearSave(Boot.Instance.Defs);
                Progress.Reset();
                Boot.Instance.ShowTitle();
                Hud.Toast(Loc.Tr("Прогресс сброшен"));
            }, () => ShowSettings(back));
        }

        /// <summary>Тур: окно «Сбросить прогресс?» (кадр 49_ask_reset), «Отмена» возвращает в настройки.</summary>
        internal static void TourAskReset() => AskReset(null);

        /// <summary>Вопрос в рамке паузы (.askbox: «Начать заново?», «Сбросить прогресс?»). Как в веб-версии: рамка с 270,
        /// заголовок 21 в одну строку (поле сверху 3, снизу 9 + 8), подсказка 14 с шагом 17.5 и полем 4, обе кнопки 260×50
        /// через 11, снизу 44; крестик работает как «Отмена». Раньше окно стояло на 40 выше, заголовок был 26, кнопки разные.</summary>
        internal static void Ask(string title, string hint, string yes, Action onYes, Action onNo)
        {
            var col = Panel(title, 270, onNo, out _, 44);
            var v = col.GetComponent<VerticalLayoutGroup>();
            v.spacing = 11;
            v.padding.top = 19;
            var t = col.Find("title").GetComponent<Text>();
            t.fontSize = 21;
            t.alignment = TextAnchor.UpperCenter;
            t.OneLine().Pref(212, 37);
            var h = Ui.Label("hint", col, hint, 14, new Color(1, 1, 1, 0.8f));
            h.Lines(1.25f, 270);
            h.alignment = TextAnchor.UpperCenter;
            h.GetComponent<LayoutElement>().preferredHeight += 4;
            Ui.Push(col, yes, onYes, false, 20, 260, 50);
            Ui.Push(col, Loc.Tr("Отмена"), onNo, true, 20, 260, 50);
        }
    }

    /// <summary>Отпускание пальца над элементом (звук-образец громкости).</summary>
    public sealed class PointerUp : MonoBehaviour, UnityEngine.EventSystems.IPointerUpHandler
    {
        public Action Up;
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) => Up?.Invoke();
    }
}
