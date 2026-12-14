// Экраны прогресса: достижения, статистика, база знаний и карточка итогов забега
// (showAchievements, showStats, showCodex, summaryHTML в game.js). Окно во весь экран: заголовок, список, вкладки внизу.
using System;
using System.Collections.Generic;
using System.Linq;
using Fitil.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public static partial class Progress
    {
        static readonly Color RowBg = new Color32(0x24, 0x22, 0x36, 0xEE);
        static readonly Color RowDone = new Color32(0x33, 0x2A, 0x22, 0xF2);
        static readonly Color Soft = new Color(1, 1, 1, 0.7f);
        static readonly Color Brown = new Color32(0x5A, 0x2A, 0x26, 0xFF);

        sealed class Sheet
        {
            public RectTransform List, Tabs;
            public ScrollRect Scroll;
        }

        /// <summary>Окно .achp: значок и заголовок, крестик, полоса прогресса (got ≥ 0), список и строка вкладок.</summary>
        static Sheet MakeSheet(string title, string icon, Action close, int got = -1, int total = 0, float listW = 372)
        {
            Menus.Window(out var layer);
            // фон окна (.achp): фиолетовое свечение сверху, книзу темнее. Картинка выше экрана, чтобы центр перехода был у верхнего края.
            var glow = Ui.Img("bg", layer, Ui.HeroBg("sheet"), Color.white);
            glow.rectTransform.Fill();
            glow.rectTransform.offsetMin = new Vector2(-200, 0);
            glow.rectTransform.offsetMax = new Vector2(200, 460);
            var col = Ui.Node("sheet", layer);
            col.anchorMin = Vector2.zero;
            col.anchorMax = Vector2.one;
            col.offsetMin = new Vector2(0, 12);
            col.offsetMax = new Vector2(0, -14);
            // у статистики список во всю ширину окна (.statp .achlist): строки забегов 380
            col.Column(8, TextAnchor.UpperCenter, listW > 372 ? 0 : 14, listW > 372 ? 0 : 14, 0, 0);
            var head = Ui.Node("head", col);
            head.Pref(372, 40);
            var ic = Ui.Img("icon", head, "r2/" + icon);
            ic.preserveAspect = true;
            ic.rectTransform.Box(10, 5, 32, 32);
            var t = Ui.Label("title", head, title, 19, Ui.GoldHi, TextAnchor.MiddleLeft, true).Shadow(2f);
            // заголовок на тёмной плашке по ширине названия (.achtag)
            var tag = Ui.Round("tag", head, new Color32(0x1C, 0x19, 0x2B, 0xF2)).Dark();
            tag.rectTransform.Box(0, 4, Mathf.Min(300, t.preferredWidth + 68), 34);
            tag.transform.SetAsFirstSibling();
            t.rectTransform.Box(48, 4, 250, 34);
            t.Fit(13);
            var x = Ui.CloseBtn(head, () => { Sound.Sfx("click"); close(); }, 44);
            ((RectTransform)x.transform).Box(328, -1, 44, 44);
            // .achbar: margin-top 14 (между блоками колонки уже 8); у статистики полосы нет, место под шапкой то же
            Ui.Node("gap", col).Pref(1, got >= 0 ? 0 : 9);
            if (got >= 0)
            {
                // .achbar 372×24 вместе с каймой стоит в 69..93; список под ней начинается там же, где раньше (место в столбике 21)
                var hb = Ui.Node("achbar", col);
                hb.Pref(372, 21);
                var br = Bar(hb, got, total, 372, 24, true).rectTransform;
                br.anchorMin = Vector2.zero;
                br.anchorMax = Vector2.one;
                br.offsetMin = new Vector2(0, -2);
                br.offsetMax = new Vector2(0, 1);
            }
            var list = Menus.ScrollList(col, listW);
            var tabs = Ui.Node("tabs", col);
            tabs.Line(0, TextAnchor.MiddleCenter, 14, 14, 0, 0);
            tabs.Pref(382, 66);
            // вкладки стоят на общей тёмной плашке (.achtabs 382×66)
            var tabsBg = Ui.Round("bg", tabs, new Color32(0x1C, 0x19, 0x2B, 0xF2)).Dark();
            tabsBg.rectTransform.Fill();
            tabsBg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return new Sheet { List = list, Tabs = tabs, Scroll = list.parent.GetComponent<ScrollRect>() };
        }

        static Texture2D abarTex;

        static Texture2D capGlow;

        static Image Bar(Transform parent, int got, int total, float w, float h, bool number)
        {
            if (!number)
            {
                // .abar: 6 вместе с чёрной каймой 1 (radius 4), внутри #120f19, заполнение linear-gradient(90deg, #b08a2a, #f3d27c)
                // по длине самого заполнения. Была ровная тёмная полоса без каймы и ровное золото
                var box = Ui.Round("bar", parent, Color.black).Radius(4);
                box.Pref(w, h);
                var bed = Ui.Round("bed", box.transform, new Color32(0x12, 0x0F, 0x19, 0xFF)).Radius(3);
                bed.rectTransform.Fill();
                bed.rectTransform.offsetMin = new Vector2(1, 1);
                bed.rectTransform.offsetMax = new Vector2(-1, -1);
                var kk = total > 0 ? Mathf.Clamp01((float)got / total) : 0;
                if (kk > 0)
                {
                    if (!abarTex)
                    {
                        abarTex = new Texture2D(2, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                        abarTex.SetPixels32(new[] { new Color32(0xB0, 0x8A, 0x2A, 0xFF), new Color32(0xF3, 0xD2, 0x7C, 0xFF) });
                        abarTex.Apply();
                    }
                    var fillGo = new GameObject("fill", typeof(RectTransform));
                    fillGo.transform.SetParent(bed.transform, false);
                    var raw = fillGo.AddComponent<RawImage>();
                    raw.texture = abarTex;
                    raw.uvRect = new Rect(0.25f, 0, 0.5f, 1);   // от середины первой точки до середины второй: ровно от #b08a2a до #f3d27c
                    raw.raycastTarget = false;
                    var fr = raw.rectTransform;
                    fr.anchorMin = Vector2.zero;
                    fr.anchorMax = new Vector2(kk, 1);
                    fr.offsetMin = fr.offsetMax = Vector2.zero;
                }
                return box;
            }
            // .achbar: 372×24 вместе с каймой 2 var(--ink) (radius 4), внутри #241d2e и тень inset 0 2px 0 rgba(0, 0, 0, .4);
            // заполнение linear-gradient(#e0574a, #8a2a24) со светлой кромкой inset 0 2px 0 rgba(255, 210, 180, .35);
            // на конце светлая черта 4 (#fff4d6) с ореолом 0 0 8px #ffd6a0, всё обрезано по каёмке (overflow hidden);
            // число 17px #fff4d6 с тенью 0 2px 0 var(--ink). Было: ровная красная полоса, кайма снаружи, черта 2,5 без ореола
            var bar = Ui.Round("bar", parent, Ui.WebInk).Radius(4);
            bar.Pref(w, h);
            var inner = Ui.Round("bed", bar.transform, new Color32(0x24, 0x1D, 0x2E, 0xFF)).Radius(2);
            inner.rectTransform.Fill();
            inner.rectTransform.offsetMin = new Vector2(2, 2);
            inner.rectTransform.offsetMax = new Vector2(-2, -2);
            inner.gameObject.AddComponent<RectMask2D>();
            var ih = h - 4;
            var shadeTop = Ui.Img("inset", inner.transform, (Sprite)null, new Color(0, 0, 0, 0.4f));
            shadeTop.raycastTarget = false;
            shadeTop.rectTransform.anchorMin = new Vector2(0, 1);
            shadeTop.rectTransform.anchorMax = Vector2.one;
            shadeTop.rectTransform.pivot = new Vector2(0.5f, 1);
            shadeTop.rectTransform.sizeDelta = new Vector2(0, 2);
            shadeTop.rectTransform.anchoredPosition = Vector2.zero;
            var k = total > 0 ? Mathf.Clamp01((float)got / total) : 0;
            var fill = Ui.Img("fill", inner.transform, (Sprite)null, Color.white);
            fill.raycastTarget = false;
            var r = fill.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = new Vector2(k, 1);
            r.offsetMin = r.offsetMax = Vector2.zero;
            {
                Color c0 = new Color32(0xE0, 0x57, 0x4A, 0xFF), c1 = new Color32(0x8A, 0x2A, 0x24, 0xFF), hl = new Color32(255, 210, 180, 255);
                var e = 2f / Mathf.Max(1f, ih);
                var under = Color.Lerp(c0, c1, e);
                VGrad.On(fill, new[] { 0f, e, e, 1f }, Color.Lerp(c0, hl, 0.35f), Color.Lerp(under, hl, 0.35f), under, c1);
            }
            // ореол черты: box-shadow 0 0 8px (σ 4) у полосы шириной 4 — поперёк erf-профиль, вдоль черта длиннее полосы.
            // Мягкая плашка Ui.Soft на такой узкой черте сжималась и светила вчетверо сильнее веба
            if (!capGlow)
            {
                const int n = 64;
                capGlow = new Texture2D(n, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n];
                var q = 1f / (4f * Mathf.Sqrt(2f));
                for (var i = 0; i < n; i++)
                {
                    var x = (i + 0.5f) / n * 32f - 16f;
                    var v = 0.5f * (SoftShadow.Erf((x + 2) * q) - SoftShadow.Erf((x - 2) * q));
                    px[i] = new Color32(0xFF, 0xD6, 0xA0, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(v)));
                }
                capGlow.SetPixels32(px);
                capGlow.Apply();
            }
            var glowGo = new GameObject("capglow", typeof(RectTransform));
            glowGo.transform.SetParent(inner.transform, false);
            var glow = glowGo.AddComponent<RawImage>();
            glow.texture = capGlow;
            glow.raycastTarget = false;
            var cap = Ui.Img("cap", inner.transform, (Sprite)null, new Color32(0xFF, 0xF4, 0xD6, 0xFF));
            cap.raycastTarget = false;
            foreach (var (g, wd) in new[] { (glow.rectTransform, 32f), (cap.rectTransform, 4f) })
            {
                g.anchorMin = new Vector2(k, 0);
                g.anchorMax = new Vector2(k, 1);
                g.pivot = new Vector2(0.5f, 0.5f);
                g.sizeDelta = new Vector2(wd, 4);   // черта на 2 выше и ниже заполнения: её обрезает кайма
                g.anchoredPosition = Vector2.zero;
            }
            Ui.Label("n", bar.transform, got + "/" + total, 17, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleCenter, true).Halo(0, 2, 0, Ui.WebInk).rectTransform.Fill();
            return bar;
        }

        static void Tab(RectTransform tabs, string name, string sub, bool on, float w, Action pick)
        {
            // выбранная вкладка светится тёплым пятном, остальные без подложки
            var bg = Ui.Round("tab", tabs, new Color(0, 0, 0, 0));
            bg.Pref(w, 54);
            if (on)
            {
                // выбранная вкладка (.achtabs button.on): radial-gradient(ellipse at 50% 100%, rgba(216, 169, 74, .35), transparent 70%)
                // по кнопке во всю высоту плашки (66, вкладка 54 стоит посередине). Эллипс от середины низа, полуоси — √2 от половины
                // ширины и от высоты (замерено в Chrome), обрезан кнопкой. Была светлая полоса-пилюля под подписью
                var clip = Ui.Node("glowclip", bg.transform);
                clip.Fill();
                clip.offsetMin = new Vector2(0, -6);
                clip.offsetMax = new Vector2(0, 6);
                clip.gameObject.AddComponent<RectMask2D>();
                var glow = Ui.Img("glow", clip, Glow.Radial("tabglow", new[] { 0f, 0.7f }, new[] { 1f, 0f }), new Color32(216, 169, 74, 89));
                glow.raycastTarget = false;
                glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0.5f, 0);
                glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                glow.rectTransform.anchoredPosition = Vector2.zero;
                glow.rectTransform.sizeDelta = new Vector2(w * 1.41421f, 66 * 2 * 1.41421f);
            }
            // .achtabs button.on: имя #fff4d6, подпись золотая, у обеих тёплое свечение 0 0 10px rgba(255, 200, 120, .7)
            var t = Ui.Label("name", bg.transform, name, 14, on ? new Color32(0xFF, 0xF4, 0xD6, 0xFF) : new Color32(0xC9, 0xC0, 0xD8, 0xFF), TextAnchor.LowerCenter, true);
            // строки подписей на 3 ниже прежнего: буквы имени и подписи стояли на 3 выше веба во всех окнах (замерено на кадрах)
            t.rectTransform.Box(3, 9, w - 6, 22);
            t.Fit(10);
            var st = Ui.Label("sub", bg.transform, sub, 13, on ? Ui.GoldHi : (Color)new Color32(0x9A, 0x90, 0xAC, 0xFF), TextAnchor.UpperCenter);
            st.rectTransform.Box(3, 31, w - 6, 20);
            st.Fit(9);
            if (on)
            {
                var warm = new Color(1f, 200 / 255f, 120 / 255f, 0.7f);
                t.Halo(0, 0, 10, warm);
                st.Halo(0, 0, 10, warm);
            }
            bg.raycastTarget = true;
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { Sound.Sfx("click"); pick(); });
        }

        static void Top(Sheet s)
        {
            Canvas.ForceUpdateCanvases();
            if (s.Scroll) s.Scroll.verticalNormalizedPosition = 1;
        }

        static void Close(Action back)
        {
            if (back != null) back();
            else Menus.Close();
        }

        // ================= достижения =================
        /// <summary>Достижения по вкладкам: Путь, Мастерство, Коллекция, Истории. Новые с прошлого раза помечены.</summary>
        public static void ShowAchievements(Action back = null, string startTab = null)
        {
            var since = Num(A, "seenAt");
            A["seenAt"] = (double)Now;
            SaveAch();
            var all = List;
            var cats = Cats;
            var tab = startTab ?? (cats.Count > 0 ? cats[0].id : "path");
            Sheet s = null;
            void Render()
            {
                // список во всю ширину окна (.achlist 400, поля 10): строки 380 от края 10, как в веб-версии (были 360 от 20)
                s = MakeSheet(Loc.Tr("Достижения"), "medal", () => Close(back), all.Count(Done), all.Count, 400);
                var lg = s.List.GetComponent<VerticalLayoutGroup>();
                lg.spacing = 16;                       // рамки плиток выступают за строку: без зазора они ложились бы друг на друга
                lg.padding = new RectOffset(10, 10, 16, 16);
                foreach (var a in all.Where(a => Json.Str(Json.Get(a, "cat")) == tab)) AchRow(s.List, a, since);
                var w = 354f / Math.Max(1, cats.Count);
                foreach (var (id, name) in cats)
                {
                    var n = all.Count(a => Json.Str(Json.Get(a, "cat")) == id);
                    var g = all.Count(a => Json.Str(Json.Get(a, "cat")) == id && Done(a));
                    Tab(s.Tabs, name, g + "/" + n, id == tab, w, () => { tab = id; Render(); });
                }
                Top(s);
            }
            Render();
        }

        /// <summary>Почтовый штемпель (achStamp в game.js): два кольца, слово по дуге, число и месяц, волнистые линии гашения.</summary>
        static RectTransform Stamp(RectTransform host, double ts, Vector2 at, float scale = 1.15f, bool waves = true)
        {
            var ink = new Color(216 / 255f, 169 / 255f, 74 / 255f, 0.85f);
            var body = Ui.Node("ink", host);
            body.anchorMin = body.anchorMax = body.pivot = new Vector2(0.5f, 0.5f);
            body.sizeDelta = new Vector2(52, 52);
            body.localScale = Vector3.one * scale;
            body.anchoredPosition = at;
            body.localEulerAngles = new Vector3(0, 0, 14);
            var outer = Ui.Img("ring", body, Ui.Ring(0.09f), ink);
            outer.rectTransform.Fill();
            var inner = Ui.Img("ring2", body, Ui.Ring(0.07f), ink);
            inner.rectTransform.anchorMin = inner.rectTransform.anchorMax = inner.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            inner.rectTransform.sizeDelta = new Vector2(35, 35);
            inner.rectTransform.anchoredPosition = Vector2.zero;
            // слово по верхней дуге между кольцами
            var word = Loc.Tr("ПОЛУЧЕНО");
            const float r = 21.2f;
            var step = Mathf.Min(17f, 150f / Mathf.Max(1, word.Length));
            for (var i = 0; i < word.Length; i++)
            {
                var ang = (i - (word.Length - 1) / 2f) * step;   // градусы от вершины, по часовой
                var l = Ui.Label("c", body, word[i].ToString(), 8, ink, TextAnchor.MiddleCenter, true);
                l.horizontalOverflow = HorizontalWrapMode.Overflow;
                var lr = l.rectTransform;
                lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0.5f, 0.5f);
                lr.sizeDelta = new Vector2(12, 12);
                var rad = ang * Mathf.Deg2Rad;
                lr.anchoredPosition = new Vector2(Mathf.Sin(rad) * r, Mathf.Cos(rad) * r);
                lr.localEulerAngles = new Vector3(0, 0, -ang);
            }
            var d = DateTimeOffset.FromUnixTimeMilliseconds((long)ts).ToLocalTime().DateTime;
            var date = Ui.Label("date", body, d.ToString(Loc.Lang == "en" || Loc.Lang == "ja" || Loc.Lang == "ko" || Loc.Lang == "zh" ? "MM'/'dd" : Loc.Lang == "es" || Loc.Lang == "pt" || Loc.Lang == "fr" || Loc.Lang == "it" ? "dd'/'MM" : "dd'.'MM", System.Globalization.CultureInfo.InvariantCulture), 10, ink, TextAnchor.MiddleCenter, true);
            date.horizontalOverflow = HorizontalWrapMode.Overflow;
            date.rectTransform.Fill();
            if (!waves) return body;   // на плашке линий гашения нет: они заходили бы на звёзды у названия
            var wave = Ui.Label("waves", body, "~~~\n~~~\n~~~", 11, ink, TextAnchor.MiddleCenter);
            wave.lineSpacing = 0.55f;
            wave.horizontalOverflow = HorizontalWrapMode.Overflow;
            var wr = wave.rectTransform;
            wr.anchorMin = wr.anchorMax = wr.pivot = new Vector2(0.5f, 0.5f);
            wr.sizeDelta = new Vector2(24, 30);
            wr.anchoredPosition = new Vector2(-34, 0);
            return body;
        }

        static void AchRow(RectTransform list, Dictionary<string, object> a, double since)
        {
            var done = Done(a);
            var goal = Goal(a);
            var p = Math.Min(ProgressOf(a), goal);
            // плитка с окошком для значка (.arow в веб-версии: рамка ui2/tile, окошко 71×71 слева, строка 93)
            var rt = Ui.Node("arow", list);
            rt.Line(12, TextAnchor.MiddleLeft, 34, 10, 12, 10);
            rt.Pref(380, -1, 93);
            var frame = Ui.Frame(rt, "ui2/tile", 0.5205f, 9.4f, 15.6f, 6.2f, 8.8f);
            if (!frame.sprite) frame.color = done ? RowDone : RowBg;

            var port = Ui.Node("port", rt);
            port.Pref(71, 71);
            // подложка по разделу достижения; неполученное — потемневшая картинка (grayscale + brightness .55)
            var plate = Ui.Img("bg", port, Ui.HeroBg(Json.Str(Json.Get(a, "cat")) ?? "path"), done ? Color.white : new Color(0.86f, 0.84f, 0.88f, 1));
            plate.rectTransform.Fill();
            var art = ArtOf(a);
            // неполученное: серая потемневшая картинка (filter: grayscale(1) brightness(.55))
            var pic = Ui.Img("art", port, done ? art : Ui.Gray(art), done ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1));
            pic.preserveAspect = true;
            pic.rectTransform.Fill();
            pic.rectTransform.offsetMin = new Vector2(4, 4);
            pic.rectTransform.offsetMax = new Vector2(-4, -4);
            var stars = Json.Int(Json.Get(a, "stars"));
            if (stars > 0)
            {
                // .arank: внизу окошка тёмная полоса 23 (linear-gradient(transparent, rgba(8, 8, 16, .82) 55%)), на ней звёзды 14px —
                // золотые (#f3d27c), у неполученного светло-серые (#c9c2d6), с тенью 0 1px 0 и тёмным ореолом 4px и 2px.
                // Были мелкие (12) золотые звёзды без подложки
                var band = Ui.Img("rankbg", port, (Sprite)null, Color.white);
                band.raycastTarget = false;
                band.rectTransform.anchorMin = Vector2.zero;
                band.rectTransform.anchorMax = new Vector2(1, 0);
                band.rectTransform.pivot = new Vector2(0.5f, 0);
                band.rectTransform.sizeDelta = new Vector2(0, 23);
                band.rectTransform.anchoredPosition = Vector2.zero;
                VGrad.On(band, new[] { 0f, 0.55f, 1f }, new Color(8 / 255f, 8 / 255f, 16 / 255f, 0), new Color(8 / 255f, 8 / 255f, 16 / 255f, 0.82f), new Color(8 / 255f, 8 / 255f, 16 / 255f, 0.82f));
                var st = Ui.Label("stars", port, new string('★', stars), 14, done ? new Color32(0xF3, 0xD2, 0x7C, 0xFF) : new Color32(0xC9, 0xC2, 0xD6, 0xFF), TextAnchor.MiddleCenter)
                    .Halo(0, 1, 0, Color.black).Halo(0, 0, 4, Color.black).Halo(0, 0, 2, Color.black);
                st.raycastTarget = false;
                st.rectTransform.anchorMin = Vector2.zero;
                st.rectTransform.anchorMax = new Vector2(1, 0);
                st.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                st.rectTransform.sizeDelta = new Vector2(0, 16);
                st.rectTransform.anchoredPosition = new Vector2(0, 9);
            }
            if (done && Num(Got, Id(a)) > since)
            {
                var nw = Ui.Round("new", port, Ui.Red);
                nw.rectTransform.Box(-4, -4, 42, 16);
                Ui.Label("t", nw.transform, Loc.Tr("новое"), 11, Color.white).rectTransform.Fill();
            }

            var text = Ui.Node("text", rt);
            // .arow.tight (название длиннее 20 знаков и описание длиннее 28): название 15.5, описание 13.5 строками 1.1, отступ 2
            var tight = (Json.Str(Json.Get(a, "name")) ?? "").Length > 20 && (Json.Str(Json.Get(a, "desc")) ?? "").Length > 28;
            text.Column(tight ? 2 : 3, TextAnchor.MiddleLeft);
            const float TextW = 183f;   // .atext 182.9: справа поле 70 под круг или печать
            text.Pref(TextW);
            var nameT = Ui.Label("name", text, Json.Str(Json.Get(a, "name")), 17, done ? new Color32(0xFF, 0xF4, 0xD6, 0xFF) : new Color32(0xB8, 0xB0, 0xC8, 0xFF), TextAnchor.MiddleLeft, true).LineHeight(1.08f)   /* .atext h3, .arow.locked h3 */;
            // справа круг печати: текст до него не доходит (.atext padding-right 70), длинное название мельче только
            // в .arow.tight (15.5px); иначе 17px в две строки, как в вебе (было: длиннее строки по Unity — 15)
            if (tight) nameT.Css(15.5f);
            nameT.Balance(TextW);   // .atext h3: text-wrap balance
            // .atext h3: line-height 1.06, рамка ровно на строки: своя высота строки шрифта больше, описание под ним уходило на 5 ниже
            nameT.Lines(1.06f, TextW);
            var desc = (Json.Str(Json.Get(a, "desc")) ?? "").Replace("{p}", "<color=#F3D27C>" + Fmt(p) + "/" + Fmt(goal) + "</color>");
            var d = Ui.Label("desc", text, desc, tight ? 13 : 14, new Color32(0xD8, 0xD0, 0xE4, 0xFF), TextAnchor.MiddleLeft).Css(tight ? 13.5f : 14.5f);
            // .atext p: строки 16.7 (в тесной строке 14.85), рамка ровно на строки (Ui.Lines): своя высота строки шрифта
            // больше, и описание стояло на 6 ниже веба, а полоса под ним — вплотную
            d.Lines(tight ? 1.1f : 1.15f, TextW);
            if (!done && goal > 1)
            {
                // .abar: margin-top 5 (между описанием и полосой): в столбике зазор 3, полоса 6 стоит внизу места 8
                var holder = Ui.Node("abar", text);
                holder.Pref(TextW, 8);
                var br = Bar(holder, p, goal, TextW, 6, false).rectTransform;
                br.anchorMin = Vector2.zero;
                br.anchorMax = new Vector2(1, 0);
                br.pivot = new Vector2(0.5f, 0);
                br.sizeDelta = new Vector2(0, 6);
                br.anchoredPosition = Vector2.zero;
            }

            if (done)
            {
                // штемпель «Получено» с датой, как в списке веб-версии
                // штемпель стоит не в строке, а у правого края плитки, как .astamp (right 22.4, ширина 70.4,
                // кольцо на 58.7% ширины): центр кольца в 51.5 от правого края. В строке он съезжал вслед за текстом
                var stamp = Ui.Node("stamp", rt);
                stamp.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                stamp.anchorMin = stamp.anchorMax = stamp.pivot = new Vector2(1, 0.5f);
                stamp.sizeDelta = new Vector2(60, 60);
                stamp.anchoredPosition = new Vector2(-51.5f + 30, 0);
                Stamp(stamp, Num(Got, Id(a)), Vector2.zero);
            }
        }

        // ================= статистика =================
        /// <summary>Статистика: «Итоги» — всё время и рекорды, «Забеги» — прошлые забеги с подробными итогами.</summary>
        public static void ShowStats(Action back = null, string startTab = "sum", int startOpen = -1)
        {
            var tab = startTab;
            var open = startOpen;
            var list = Runs.Select(Json.Obj).Where(r => r != null).ToList();
            var maxSteps = Boot.Instance.Defs.MaxSteps;
            double Best(string k) => list.Aggregate(0.0, (m, r) => Math.Max(m, Num(r, k)));
            void Render()
            {
                var s = MakeSheet(Loc.Tr("Статистика"), "hourglass", () => Close(back), -1, 0, 400);
                if (tab == "sum")
                {
                    // рамка списка шире обычных строк (.statp .statlist: поля 3): у листа итогов поля уже, строки по центру
                    s.List.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
                    Group(s.List, Loc.Tr("Всего"));
                    Dl(s.List, new[]
                    {
                        ("Забегов начато", Fmt(Num(St, "runs"))), ("Писем доставлено", Fmt(Num(St, "wins"))), ("Поражений", Fmt(Num(St, "losses"))),
                        ("Лучший уровень", Num(St, "best") > 0 ? Loc.Tr("{a} из {b}", ("a", (int)Num(St, "best")), ("b", maxSteps)) : "—"),
                        ("Побед в боях", Fmt(Num(St, "fights"))), ("Побеждено элит", Fmt(Num(St, "elites"))), ("Побеждено боссов", Fmt(Num(St, "bosses"))),
                        ("Сыграно карт", Fmt(Num(St, "cards"))), ("Урон врагам", Fmt(Num(St, "dmg"))), ("Монет собрано", Fmt(Num(St, "gold"))),
                        ("Время в пути", Num(St, "ms") > 0 ? FmtTime(Num(St, "ms")) : "—"),
                    });
                    Group(s.List, Loc.Tr("Рекорды"), false, 4);
                    Dl(s.List, new[]
                    {
                        ("Самая быстрая доставка", Num(St, "fast") > 0 ? FmtTime(Num(St, "fast")) : "—"),
                        ("Сильнейший удар", Fmt(Math.Max(Num(C, "maxhit"), Best("hit")))),
                        ("Больше всего урона за забег", Fmt(Math.Max(Num(St, "runDmg"), Best("dmg")))),
                        ("Больше всего побед за забег", Fmt(Best("fights"))),
                    });
                }
                else if (open >= 0 && open < list.Count)
                {
                    // .cxback: небольшая кнопка слева по ширине подписи; карточка итогов 380, как строки
                    var blg = s.List.GetComponent<VerticalLayoutGroup>();
                    blg.padding.left = blg.padding.right = 10;
                    blg.spacing = 12;
                    var bb = Ui.Push(s.List, "← " + Loc.Tr("Все забеги"), () => { open = -1; Render(); }, true, 16, 136, 39);
                    var bl = bb.GetComponentInChildren<Text>();
                    if (bl) bb.GetComponent<LayoutElement>().preferredWidth = Mathf.Clamp(bl.preferredWidth + 44, 110, 260);
                    SummaryCard(s.List, list[open], Boot.Instance.Defs, 380);
                }
                else if (list.Count == 0)
                    Ui.Label("empty", s.List, Loc.Tr("Здесь появятся итоги законченных забегов."), 16, Soft).Pref(388, 80);
                else
                {
                    var lg = s.List.GetComponent<VerticalLayoutGroup>();
                    lg.spacing = 13;                   // рамки строк выступают за строку
                    lg.padding = new RectOffset(10, 10, 4, 14);
                    for (var i = 0; i < list.Count; i++) { var k = i; RunRow(s.List, list[i], maxSteps, () => { open = k; Render(); }); RiseIn.On(s.List.GetChild(s.List.childCount - 1), 0.3f, Mathf.Min(i, 8) * 0.04f); }
                }
                var sub = list.Count > 1 ? Loc.Tr("последние {n}", ("n", list.Count)) : list.Count == 1 ? Loc.Tr("последний") : Loc.Tr("пока нет");
                Tab(s.Tabs, Loc.Tr("Итоги"), Loc.Tr("всё время"), tab == "sum", 177, () => { tab = "sum"; open = -1; Render(); });
                Tab(s.Tabs, Loc.Tr("Забеги"), sub, tab == "runs", 177, () => { tab = "runs"; open = -1; Render(); });
                Top(s);
            }
            Render();
        }

        static void Group(RectTransform list, string title, bool cx = false, float above = 0)
        {
            // название раздела с тонкой золотой чертой под ним (.cxgroup: отступ сверху 12, черта 1.5).
            // В базе знаний список шире (380): раздел стоит с полями 4 (.cxgroup margin 0 4), черта на 2 выше, до плиток 8.
            // В статистике от черты до рамки строк 8 (.cxgroup margin-bottom 8): рамка стояла на 2 ближе. above — добавка сверху:
            // после списка строк отступ 16 (margin-bottom .statlist схлопывается с margin-top 12 раздела), «Рекорды» стояли на 7 выше
            var g = Ui.Node("group", list);
            g.Pref(cx ? 380 : 372, 42 + above);   // статистика: h4.cxgroup 372 от края 14 (было 364: название и черта на 4 правее)
            var t = Ui.Label("t", g, title, 17, Ui.GoldHi, TextAnchor.LowerLeft, true).Shadow(1f);
            t.rectTransform.Fill();
            t.rectTransform.offsetMin = new Vector2(cx ? 4 : 0, 8);
            if (cx) t.rectTransform.offsetMax = new Vector2(-4, 0);
            var rule = Ui.Img("rule", g, (Sprite)null, new Color(216 / 255f, 169 / 255f, 74 / 255f, 0.3f));
            rule.rectTransform.anchorMin = new Vector2(0, 0);
            rule.rectTransform.anchorMax = new Vector2(1, 0);
            rule.rectTransform.pivot = new Vector2(0.5f, 0);
            rule.rectTransform.sizeDelta = new Vector2(cx ? -8 : 0, 1.5f);
            rule.rectTransform.anchoredPosition = new Vector2(0, 4);
        }

        static void Dl(RectTransform list, IEnumerable<(string k, string v)> rows)
        {
            // строки в общей тёмной рамке, между ними тонкие черты (.statlist: строка 36, название 16, число 17)
            var box = Ui.Node("statlist", list);
            box.Column(0, TextAnchor.UpperCenter, 18, 18, 12, 13);   // #app.skin .statp .statlist: поля 12 18 13
            // .statp .statlist: поля листа 3 в списке 380 — рамка 374 от края 13, строки 338 от 31 (было 366 и 330:
            // названия стояли на 4 правее, числа на 4 левее веба)
            box.Pref(374);
            var bg = Ui.Round("bg", box, new Color32(0x1C, 0x19, 0x2B, 0xF2)).Dark();
            bg.rectTransform.Fill();
            bg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var first = true;
            RectTransform last = null;
            foreach (var (k, v) in rows)
            {
                // черта под строкой rgba(216, 169, 74, .16) во всю ширину списка (была белая .1)
                if (!first) Ui.Img("rule", box, null, new Color(216 / 255f, 169 / 255f, 74 / 255f, 0.16f)).Pref(338, 1);
                first = false;
                var row = last = Ui.Node("dl", box);
                row.Line(8, TextAnchor.MiddleLeft, 0, 0, 2, 2);
                row.Pref(338, -1, 35);
                // название стоит на одной опорной линии с числом (align-items: baseline): у крупного числа она ниже,
                // по середине строки название выходило на 2 выше
                var dtBox = Ui.Node("dtbox", row);
                var dt = Ui.Label("dt", dtBox, Loc.Tr(k), 16, Ui.Paper, TextAnchor.MiddleLeft);
                var dtH = dt.HeightAt(226);
                dtBox.Pref(226, Mathf.Max(31, dtH));   // длинное название в две строки растит строку, как раньше
                dt.rectTransform.Fill();
                dt.rectTransform.offsetMin = new Vector2(0, -2);
                dt.rectTransform.offsetMax = new Vector2(0, -2);
                Ui.Label("dd", row, v, 17, Ui.GoldHi, TextAnchor.MiddleRight, true).Pref(104);
            }
            // в вебе каждая строка 36 вместе с чертой, и последняя тоже (черта у неё просто не видна): список был на 1 ниже
            if (last) last.Pref(338, -1, 36);
        }

        static void RunRow(RectTransform list, Dictionary<string, object> r, int maxSteps, Action open)
        {
            var data = Boot.Instance.Data;
            var cls = Json.Str(Json.Get(r, "cls"));
            if (cls == null || !data.Classes.ContainsKey(cls)) cls = "lamp";
            var win = Json.Bool(Json.Get(r, "win"));
            var diff = data.Difficulties[Mathf.Clamp(Json.Int(Json.Get(r, "diff"), 1), 0, data.Difficulties.Count - 1)];
            // .runrow в оформлении skin: рамка ui2/row2 с окошком для лица героя, как у строк базы знаний
            var rt = Ui.Node("runrow", list);
            rt.Line(12, TextAnchor.MiddleLeft, 21, 30, 6, 6);
            rt.Pref(380, -1, 72);
            var frame = Ui.Frame(rt, "ui2/row2", 0.41f, 7.4f, 12.3f, 4.9f, 7f);
            if (!frame.sprite) frame.color = win ? RowDone : RowBg;
            var port = Ui.Node("port", rt);
            port.Pref(54, 50);
            Ui.Img("bg", port, Ui.HeroBg(cls), win ? Color.white : new Color(0.8f, 0.8f, 0.8f, 1)).rectTransform.Fill();
            var faceArt = Ui.Art("h/" + cls + "_face");
            // проигранный забег: лицо приглушено (filter: grayscale(.6) brightness(.85))
            var face = Ui.Img("face", port, win ? faceArt : Ui.Gray(faceArt, 0.6f), win ? Color.white : new Color(0.85f, 0.85f, 0.85f, 1));
            face.preserveAspect = true;
            face.rectTransform.Fill();

            var text = Ui.Node("text", rt);
            text.Column(1, TextAnchor.MiddleLeft);
            text.Pref(163);
            var nm = Ui.Label("name", text, data.Classes[cls].Name, 18, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleLeft, true);
            nm.Pref(158);
            var small = new Color32(0xC9, 0xC0, 0xD8, 0xFF);
            var lvl = Loc.Tr("Уровень {a} из {b}", ("a", Json.Int(Json.Get(r, "lvl"))), ("b", maxSteps)) + " · " + FmtTime(Num(r, "ms"));
            Ui.Label("diff", text, diff.Name, 13, small, TextAnchor.MiddleLeft).Css(13.5f).Pref(158);   // .runtext small 13.5px
            var lv = Ui.Label("lvl", text, lvl, 13, small, TextAnchor.MiddleLeft).Css(13.5f);
            lv.horizontalOverflow = HorizontalWrapMode.Overflow;
            lv.Pref(158);

            var res = Ui.Node("res", rt);
            res.Column(3, TextAnchor.UpperRight);   // метка и дата в верхних двух строках: третья строка слева может быть длинной
            res.Pref(88, 46);
            var pill = Ui.Round("em", res, win ? new Color32(0xDE, 0xB6, 0x5B, 0xFF) : new Color32(0x46, 0x2E, 0x37, 0xFF)).Radius(5);
            pill.rectTransform.Pref(88, 26);
            Ui.Label("t", pill.transform, win ? Loc.Tr("Доставлено") : Loc.Tr("Поражение"), 13,
                win ? new Color32(0x2A, 0x1C, 0x0C, 0xFF) : new Color32(0xF1, 0xD8, 0xD4, 0xFF), TextAnchor.MiddleCenter, true).Css(13.5f).rectTransform.Fill();   // .runres em 13.5px
            Ui.Label("date", res, FmtDate(Num(r, "at")), 13, new Color32(0xA8, 0x9C, 0xBC, 0xFF), TextAnchor.MiddleRight).Pref(88);

            var hit = Ui.Img("hit", rt, (Sprite)null, new Color(0, 0, 0, 0));
            hit.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            hit.rectTransform.Fill();
            hit.raycastTarget = true;
            var b = hit.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { Sound.Sfx("click"); open(); });
        }

        /// <summary>Карточка итогов забега (summaryHTML): герой и исход, восемь плиток с числами, талисманы.</summary>
        public static RectTransform SummaryCard(RectTransform parent, Dictionary<string, object> rec, Defs defs, float w = 360)
        {
            var data = defs.Data;
            var cls = Json.Str(Json.Get(rec, "cls"));
            if (cls == null || !data.Classes.ContainsKey(cls)) cls = "lamp";
            var win = Json.Bool(Json.Get(rec, "win"));
            var diff = data.Difficulties[Mathf.Clamp(Json.Int(Json.Get(rec, "diff"), 1), 0, data.Difficulties.Count - 1)];
            // .sumcard 360: тёмная рамка с золотой каймой (ui2/btn_dark), поля 17, внутри 326
            var cardBg = Ui.Round("sumcard", parent, new Color32(0x1C, 0x19, 0x2B, 0xF2)).Dark();
            var card = cardBg.rectTransform;
            RiseIn.On(card, 0.5f);   // .sumcard: rise .5s
            // зазоры как в вебе (раньше везде 8): .sumlast 8, .sumgrid 10 и 6 между рядами, .sumrel 8, .sumnote 8;
            // плитки шли на 2 выше веба в первом ряду и на 4 ниже в последнем
            card.Column(0, TextAnchor.UpperLeft, 17, 17, 17, 15);
            card.Pref(w);
            void Gap(float h) => Ui.Node("gap", card).Pref(w - 34, h);
            var inner = w - 34;
            var tileW = (inner - 6) / 2;
            var resW = w > 360 ? 115f : 112f;
            var whoW = inner - 64 - 20 - resW;

            var head = Ui.Node("head", card);
            head.Line(10, TextAnchor.MiddleLeft);
            head.Pref(inner, 64);
            Ui.Portrait("face", head, cls, 64, 64).Pref(64, 64);
            var who = Ui.Node("who", head);
            who.Column(0, TextAnchor.MiddleLeft);
            who.Pref(whoW);
            Ui.Label("name", who, data.Classes[cls].Name, 22, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleLeft, true).Shadow(1f).Pref(whoW, 26);
            Ui.Label("diff", who, diff.Name, 14, new Color32(0xC9, 0xC0, 0xD8, 0xFF), TextAnchor.MiddleLeft).Pref(whoW, 16);
            Ui.Label("date", who, FmtDate(Num(rec, "at")), 14, new Color32(0xC9, 0xC0, 0xD8, 0xFF), TextAnchor.MiddleLeft).Pref(whoW, 16);
            // исход забега: наклонённая плашка (.sumres), золотая у победы и тёмно-красная у поражения
            var res = Ui.Round("res", head, win ? (Color)new Color32(0xDE, 0xB6, 0x5B, 0xFF) : new Color32(0x46, 0x2E, 0x37, 0xFF)).Outline(win ? Ui.Ink : (Color)new Color32(0xA0, 0x5A, 0x5A, 0xFF), 1.2f);
            res.Pref(resW, w > 360 ? 53 : 48);
            var rl = Ui.Label("t", res.transform, win ? Loc.Tr("Письмо доставлено") : Loc.Tr("Тени настигли"), 15, win ? (Color)new Color32(0x2A, 0x1C, 0x0C, 0xFF) : new Color32(0xF1, 0xD8, 0xD4, 0xFF), TextAnchor.MiddleCenter, true);
            rl.rectTransform.Fill();
            rl.rectTransform.offsetMin = new Vector2(8, 4);
            rl.rectTransform.offsetMax = new Vector2(-8, -4);
            rl.LineHeight(1.1f);   // .sumres: строки 16.5 (заглавным шрифтом с 0.9 было 20)
            res.gameObject.AddComponent<Tilt>().Angle = 4;

            string Foe(string k) { var id = Json.Str(Json.Get(rec, k)); return id != null && defs.Enemies.TryGetValue(id, out var e) ? e.Name : null; }
            var last = win ? (Foe("fin") is string f ? Loc.Tr("Финальный бой: {name}", ("name", f)) : null) : (Foe("by") is string b ? Loc.Tr("Последний бой: {name}", ("name", b)) : null);
            if (last != null)
            {
                // .sumlast: margin 8px 2px 0
                Gap(8);
                var lr = Ui.Node("lastrow", card);
                lr.Line(0, TextAnchor.MiddleLeft, 2, 2, 0, 0);
                lr.Pref(inner);
                Ui.Label("last", lr, last, w > 360 ? 15 : 14, Soft, TextAnchor.MiddleLeft).Pref(inner - 4);
            }

            var maxSteps = defs.MaxSteps;
            int N(string k) => Json.Int(Json.Get(rec, k));
            var tiles = new[]
            {
                (Loc.Tr("Уровень"), Loc.Tr("{a} из {b}", ("a", N("lvl")), ("b", maxSteps)), (string)null),
                (Loc.Tr("Время в пути"), FmtTime(Num(rec, "ms")), null),
                (Loc.Tr("Побед в боях"), Fmt(N("fights")), Loc.Tr("элит: {a} · боссов: {b}", ("a", N("elites")), ("b", N("bosses")))),
                (Loc.Tr("Сыграно карт"), Fmt(N("cards")), null),
                (Loc.Tr("Урон врагам"), Fmt(N("dmg")), Loc.Tr("сильнейший удар: {n}", ("n", Fmt(N("hit"))))),
                (Loc.Tr("Потеряно HP"), Fmt(N("taken")), Loc.Tr("вылечено: {n}", ("n", Fmt(N("healed"))))),
                (Loc.Tr("Монет собрано"), Fmt(N("gold")), Loc.Tr("потрачено: {n}", ("n", Fmt(N("spent"))))),
                (Loc.Tr("Колода"), Loc.Tr("{n} {n|карта|карты|карт}", ("n", N("deck"))), Loc.Tr("улучшено: {n}", ("n", N("ups")))),
            };
            var gold34 = new Color(0.85f, 0.66f, 0.29f, 0.34f);
            for (var i = 0; i < tiles.Length; i += 2)
            {
                Gap(i == 0 ? 10 : 6);
                var line = Ui.Node("tiles", card);
                line.Line(6, TextAnchor.UpperLeft);
                line.Pref(inner);
                var tall = tiles[i].Item3 != null || tiles[i + 1].Item3 != null;
                for (var j = i; j < i + 2; j++)
                {
                    var (label, value, sub) = tiles[j];
                    // плитка .sumtile: всё прижато влево, число крупное шрифтом заголовков
                    // кайма — отдельная плашка под тёмной серединой: Outline на полупрозрачной плашке красил бы её целиком
                    var t = Ui.Round("tile", line, gold34).Radius(4);
                    var tr = t.rectTransform;
                    var mid = Ui.Round("mid", tr, new Color32(0x12, 0x10, 0x1C, 0xF4)).Radius(3);
                    mid.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    mid.rectTransform.Fill();
                    mid.rectTransform.offsetMin = new Vector2(1.2f, 1.2f);
                    mid.rectTransform.offsetMax = new Vector2(-1.2f, -1.2f);
                    tr.Column(0, TextAnchor.UpperLeft, 8, 8, 5, 6);
                    tr.Pref(tileW, -1, tall ? 70 : 55);
                    Ui.Label("k", tr, label, 14, new Color32(0xB8, 0xAE, 0xCB, 0xFF), TextAnchor.MiddleLeft).Pref(tileW - 18, 15);
                    Ui.Label("v", tr, value, 23, Ui.GoldHi, TextAnchor.MiddleLeft, true).Pref(tileW - 18, 26);
                    if (sub != null) Ui.Label("s", tr, sub, 13, new Color32(0xC9, 0xC0, 0xD8, 0xFF), TextAnchor.MiddleLeft).Fit(9).Pref(tileW - 18, 15);
                }
            }

            var relics = (Json.Arr(Json.Get(rec, "relics")) ?? new List<object>()).Select(x => Json.Str(x)).Where(r => r != null && defs.Relics.ContainsKey(r)).ToList();
            // .sumrel: margin-top 8, подпись в строке 18 (шрифт карточки 16px), значки ниже на 3, ряды через 4
            Gap(8);
            Ui.Label("rt", card, Loc.Tr("Талисманы") + " · " + relics.Count, 14, new Color32(0xB8, 0xAE, 0xCB, 0xFF), TextAnchor.MiddleLeft).Pref(inner, 18);
            // значки мельче, когда их больше трёх рядов (v170)
            var size = relics.Count <= 24 ? 34f : relics.Count <= 40 ? 28 : relics.Count <= 60 ? 22 : 18;
            var perRow = Mathf.Max(1, (int)((inner + 4) / (size + 4)));
            var pad = size >= 34 ? 4 : 2;
            for (var i = 0; i < relics.Count; i += perRow)
            {
                Gap(i == 0 ? 3 : 4);
                var line = Ui.Node("relics", card);
                line.Line(4, TextAnchor.MiddleLeft);
                line.Pref(inner, size);
                foreach (var r in relics.Skip(i).Take(perRow))
                {
                    // кружок .sumr: тёмная подложка с золотой каймой, внутри значок
                    var chip = Ui.Img("r", line, Ui.Circle, new Color32(0x2E, 0x27, 0x44, 0xFF)).Outline(new Color(0.85f, 0.66f, 0.29f, 0.6f), 1f);
                    chip.Pref(size, size);
                    var ic = Ui.Img("ic", chip.transform, "r2/" + r);
                    ic.preserveAspect = true;
                    ic.rectTransform.Fill();
                    ic.rectTransform.offsetMin = new Vector2(pad, pad);
                    ic.rectTransform.offsetMax = new Vector2(-pad, -pad);
                }
            }
            var notes = new[]
            {
                N("met") > 0 ? Loc.Tr("Встречено героев: {n}", ("n", N("met"))) : null,
                N("fallen") > 0 ? Loc.Tr("Ушли в Тень: {n}", ("n", N("fallen"))) : null,
                N("revives") > 0 ? Loc.Tr("Повторных боёв: {n}", ("n", N("revives"))) : null,
            }.Where(x => x != null).ToList();
            if (notes.Count > 0)
            {
                // .sumnote: margin 8px 2px 0
                Gap(8);
                var nr = Ui.Node("noterow", card);
                nr.Line(0, TextAnchor.MiddleLeft, 2, 2, 0, 0);
                nr.Pref(inner);
                Ui.Label("note", nr, string.Join(" · ", notes), 14, new Color32(0xB8, 0xAE, 0xCB, 0xFF), TextAnchor.MiddleLeft).Pref(inner - 4);
            }
            return card;
        }

        // ================= база знаний =================
        static readonly (string k, string name)[] CxTabs = { ("h", "Герои"), ("e", "Враги"), ("c", "Карты"), ("r", "Талисманы") };

        /// <summary>База знаний: герои, враги, карты и талисманы, которые уже встречались в игре.</summary>
        public static void ShowCodex(Action back = null, string startTab = "h", string startOpen = null)
        {
            var tab = startTab;
            var open = startOpen;
            var defs = Boot.Instance.Defs;
            void Render()
            {
                // список во всю ширину окна (.achlist 400, поля 10): сетка 380 от края 10; страница записи с прежними полями 20
                var s = MakeSheet(Loc.Tr("База знаний"), "bookmark", () => Close(back), CodexCount, CodexTotal, 400);
                var lay = s.List.GetComponent<VerticalLayoutGroup>();
                // страница записи (.cxdetail): поля 10 + 4, ширина 372; зазоры между частями задаёт сама страница (CxGap)
                lay.padding.left = lay.padding.right = open != null ? 14 : 10;
                if (open != null) lay.spacing = 0;
                if (open != null) Detail(s.List, tab, open, defs, () => { open = null; Render(); });
                else Grid(s.List, tab, defs, id => { open = id; Render(); });
                foreach (var (k, name) in CxTabs)
                {
                    var l = CodexList(k);
                    Tab(s.Tabs, Loc.Tr(name), l.Count(id => CxHas(k, id)) + "/" + l.Count, k == tab, 88.5f, () => { tab = k; open = null; Render(); });
                }
                Top(s);
            }
            Render();
        }

        static string CxName(string kind, string id, Defs d) =>
            kind == "h" ? (d.Data.Classes.TryGetValue(id, out var h) ? h.Name : id)
            : kind == "e" ? (d.Enemies.TryGetValue(id, out var e) ? e.Name : id)
            : kind == "c" ? (d.Cards.TryGetValue(id, out var c) ? c.Name : id)
            : d.Relics.TryGetValue(id, out var r) ? r.Name : id;

        static Sprite CxArt(string kind, string id) =>
            kind == "h" ? Ui.Art("h/" + id + "_face") : kind == "e" ? Ui.Art("e/" + id) : kind == "r" ? Ui.Art("r2/" + id) : Ui.Art("c/" + id);

        static void Grid(RectTransform list, string kind, Defs defs, Action<string> open)
        {
            var ids = CodexList(kind);
            void Tiles(string title, List<string> part)
            {
                if (part.Count == 0) return;
                if (title != null) Group(list, title, true);
                const int per = 4;
                for (var i = 0; i < part.Count; i += per)
                {
                    var line = Ui.Node("cxrow", list);
                    // .cxgrid: четыре колонки по 89.8 с зазором 7 на всю ширину списка 380
                    // ряды через 10 (gap 10: поле 6 и зазор 4 списка), было 7 + 4 — ряд карт вставал на 1 ниже с каждым рядом
                    line.Line(7, TextAnchor.UpperLeft, 0, 0, 0, 6);
                    line.Pref(380);
                    foreach (var id in part.Skip(i).Take(per)) Tile(line, kind, id, defs, open);
                }
            }
            // у героев нет названия раздела: сетка начинается с отступа списка (.achlist padding-top 14)
            // у героев плитки с 117, как в вебе (с отступом 12 стояли на 2 ниже)
            Ui.Node("gap", list).Pref(356, kind == "h" ? 10 : 14);
            if (kind == "h") { Tiles(null, ids); return; }
            if (kind == "e")
            {
                // враг, который встречается в двух стадиях, стоит один раз: там, где встречается впервые
                var shown = new HashSet<string>();
                foreach (var g in defs.Stages)
                {
                    var foes = ids.Where(id => !shown.Contains(id) && (g.Normals.Contains(id) || g.Early.Contains(id) || g.Elites.Contains(id) || g.Boss.Contains(id))).ToList();
                    foreach (var id in foes) shown.Add(id);
                    Tiles(g.Name, foes);
                }
                Tiles(Loc.Tr("Мрачные герои"), ids.Where(id => !shown.Contains(id) && defs.Enemies.TryGetValue(id, out var e) && e.Dark != null).ToList());
                Tiles(null, ids.Where(id => !shown.Contains(id) && !(defs.Enemies.TryGetValue(id, out var e) && e.Dark != null)).ToList());
                return;
            }
            if (kind == "c")
            {
                bool Status(string id) => defs.Cards.TryGetValue(id, out var c) && c.Rarity == "status";
                string Cls(string id) => defs.Cards.TryGetValue(id, out var c) ? c.Cls : null;
                Tiles(Loc.Tr("Общие карты"), ids.Where(id => Cls(id) == null && !Status(id)).ToList());
                foreach (var h in CodexList("h")) Tiles(CxName("h", h, defs), ids.Where(id => Cls(id) == h).ToList());
                Tiles(Loc.Tr("Помехи"), ids.Where(Status).ToList());
                return;
            }
            var heroRelic = defs.Data.Classes.Values.ToDictionary(h => h.Relic ?? "", h => h.Id);
            string Owner(string id) => defs.Relics.TryGetValue(id, out var r) && r.Cls != null ? r.Cls : heroRelic.TryGetValue(id, out var h) ? h : null;
            bool Boss(string id) => defs.Relics.TryGetValue(id, out var r) && r.Tier == "boss";
            Tiles(Loc.Tr("Талисманы"), ids.Where(id => Owner(id) == null && !Boss(id)).ToList());
            Tiles(Loc.Tr("Трофеи боссов"), ids.Where(Boss).ToList());
            foreach (var h in CodexList("h")) Tiles(CxName("h", h, defs), ids.Where(id => Owner(id) == h).ToList());
        }

        static readonly Color32 RingElite = new Color32(0xC5, 0x8C, 0xFF, 0xFF), RingBoss = new Color32(0xE0, 0x5A, 0x4A, 0xFF), RingOff = new Color32(0x5A, 0x50, 0x70, 0xFF);

        static Color RelicRing(string tier) =>
            tier == "uncommon" ? new Color32(0x7A, 0xD0, 0x8A, 0xFF) : tier == "rare" ? new Color32(0x6F, 0xB8, 0xFF, 0xFF) : tier == "epic" ? RingElite
            : tier == "legendary" ? new Color32(0xFF, 0x9A, 0x3A, 0xFF) : tier == "boss" ? RingBoss : WebGold;

        // --gold веба #d8a94a: кольцо окошек базы знаний (было бледное Ui.Gold #f2d28a)
        static readonly Color32 WebGold = new Color32(0xD8, 0xA9, 0x4A, 0xFF);

        // кайма круга талисмана — цвет редкости из .relic.rt-* (у обычного серая #b8b2a4, у босса --gold-hi, у героя бирюзовая)
        static Color RelicEdge(string tier) =>
            tier == "common" ? new Color32(0xB8, 0xB2, 0xA4, 0xFF) : tier == "uncommon" ? new Color32(0x7A, 0xD0, 0x8A, 0xFF)
            : tier == "rare" ? new Color32(0x6F, 0xB8, 0xFF, 0xFF) : tier == "epic" ? RingElite : tier == "legendary" ? new Color32(0xFF, 0xB3, 0x47, 0xFF)
            : tier == "boss" ? new Color32(0xF3, 0xD2, 0x7C, 0xFF) : tier == "class" ? new Color32(0x5F, 0xD0, 0xC0, 0xFF) : (Color)WebGold;

        /// <summary>Картинка записи в окошке (.cxpic, .cxport.relic): у героя и врага квадрат с каймой, у талисмана круг с кольцом редкости.
        /// pad — поля окошка (padding): картинка стоит внутри каймы 2 и полей.</summary>
        static void CxPic(RectTransform slotRt, string kind, string id, Defs defs, bool on, float pad)
        {
            var art = CxArt(kind, id);
            Image pic;
            if (kind == "r")
            {
                // .cxpic.relic / .cxport.relic: круг с каймой 2 цвета редкости (.relic.rt-*), внутри подложка
                // radial-gradient(circle at 50% 35%, #4a3f6a, #1a1528 75%), поверх неё кольцо 2 (inset box-shadow, у обычного --gold),
                // поля pad: в плитке картинка 38 в круге 58, на странице записи 60 в 92.
                // Было: ровный тёмный круг с одним кольцом, картинка на 4 больше
                var side = slotRt.rect.width > 1 ? slotRt.rect.width : 58f;
                var tier = defs.Relics.TryGetValue(id, out var rr) ? rr.Tier : null;
                Ui.Img("edge", slotRt, Ui.Circle, RelicEdge(tier)).rectTransform.Fill();
                // подложка на 3 внутри: край маски (без сглаживания) прячется под кольцом 2..4, иначе между каймой
                // и кольцом проступали тёмные точки
                var disc = Ui.Img("disc", slotRt, Ui.Circle, Color.white);
                disc.rectTransform.Fill();
                disc.rectTransform.offsetMin = new Vector2(3, 3);
                disc.rectTransform.offsetMax = new Vector2(-3, -3);
                disc.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                Ui.Img("bg", disc.transform, Ui.HeroBg("cx"), Color.white).rectTransform.Fill();
                var ring = Ui.Img("ring", slotRt, Ui.Ring(2f / Mathf.Max(4f, side / 2 - 2)), on ? RelicRing(tier) : (Color)RingOff);
                ring.rectTransform.Fill();
                ring.rectTransform.offsetMin = new Vector2(2, 2);
                ring.rectTransform.offsetMax = new Vector2(-2, -2);
                pic = Ui.Img("pic", slotRt, art, Color.white);
            }
            else
            {
                // .cxpic (#app.skin .cxtile .cxpic: 68, скругление 4): кайма 2 чернилами, внутри подложка героя или врага,
                // поверх неё кольцо 2 (inset box-shadow: --gold, у элиты #c58cff, у босса #e05a4a, у закрытой #5a5070),
                // поля 3: картинка 58 от (5, 5). Было: кольцо 1.6 бледным золотом у самого края, без каймы, картинка 60
                var tier = kind == "e" && defs.Enemies.TryGetValue(id, out var en) ? en.Tier : null;
                var edge = !on ? RingOff : tier == "elite" ? RingElite : tier == "boss" ? RingBoss : WebGold;
                Ui.Round("ink", slotRt, Ui.WebInk).Radius(4).rectTransform.Fill();
                var slot = Ui.Img("bg", slotRt, Ui.HeroBg(kind == "h" ? "cxhero" : "cx"), Color.white);
                slot.rectTransform.Fill();
                slot.rectTransform.offsetMin = new Vector2(2, 2);
                slot.rectTransform.offsetMax = new Vector2(-2, -2);
                slot.gameObject.AddComponent<RectMask2D>();
                var ring = Ui.Rim("ring", slotRt, edge, 2, 2);
                ring.rectTransform.Fill();
                ring.rectTransform.offsetMin = new Vector2(2, 2);
                ring.rectTransform.offsetMax = new Vector2(-2, -2);
                pic = Ui.Img("pic", slot.transform, art, Color.white);
            }
            // у талисмана картинка лежит в окошке (кайма 2 + поля), у героя и врага — в подложке, которая уже на 2 внутри каймы
            var inset = kind == "r" ? 2 + pad : pad;
            pic.preserveAspect = true;
            pic.rectTransform.Fill();
            pic.rectTransform.offsetMin = new Vector2(inset, inset);
            pic.rectTransform.offsetMax = new Vector2(-inset, -inset);
            if (!art) pic.color = new Color(0, 0, 0, 0);
            else if (!on) pic.color = new Color(0, 0, 0, 0.55f);   // силуэт: brightness(0) opacity(.55)
        }

        static void Tile(RectTransform line, string kind, string id, Defs defs, Action<string> open)
        {
            var on = CxHas(kind, id);
            Image box;
            if (kind == "c")
            {
                // карты стоят без плитки, четыре в ряд (.cxtile.t-c: карта 84, отступы 10 и 12)
                box = Ui.Img("cxtile", line, (Sprite)null, new Color(0, 0, 0, 0));
                var rt = box.rectTransform;
                rt.Pref(89.75f, 139.6f);   // .cxtile.t-c: карта 84 (117.6) и поля 10 и 12
                if (on && defs.Cards.ContainsKey(id))
                {
                    var v = CardView.Make(rt, new CardInst { Id = id }, defs, null, 84);
                    var vr = v.Rect;
                    vr.anchorMin = vr.anchorMax = vr.pivot = new Vector2(0.5f, 0.5f);
                    vr.anchoredPosition = new Vector2(0, 1);
                }
                else
                {
                    // неоткрытая карта лежит рубашкой вверх (.cxcardback)
                    var back = Ui.Img("back", rt, Ui.Art("ui2/back"), Color.white);
                    back.rectTransform.anchorMin = back.rectTransform.anchorMax = back.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    back.rectTransform.sizeDelta = new Vector2(84, 84 * CardView.Ratio);
                    back.rectTransform.anchoredPosition = new Vector2(0, 1);
                    if (!back.sprite) { back.color = new Color32(0x24, 0x1D, 0x30, 0xFF); Ui.Label("q", rt, "?", 34, new Color(1, 1, 1, 0.3f), TextAnchor.MiddleCenter, true).rectTransform.Fill(); }
                }
            }
            else
            {
                // плитка .cxtile: окошко 68 (у талисмана круг 58), под ним название до двух строк
                box = Ui.Round("cxtile", line, on ? RowBg : new Color32(0x16, 0x16, 0x22, 0xE6)).Dark();
                var rt = box.rectTransform;
                rt.Pref(89.75f, kind == "h" ? 104 : 118);
                var slot = Ui.Node("slot", rt);
                if (kind == "r") slot.Box(15.9f, 16, 58, 58); else slot.Box(10.9f, 11, 68, 68);
                CxPic(slot, kind, id, defs, on, kind == "r" ? 8 : 3);
                var n = Ui.Label("name", rt, on ? CxName(kind, id, defs) : "???", 13, on ? (Color)new Color32(0xF1, 0xEA, 0xD8, 0xFF) : new Color32(0x8A, 0x80, 0x98, 0xFF), TextAnchor.UpperCenter).Css(12.5f);
                n.LineHeight(1.1f);   // .cxname 12.5px: строки 13.75 (было 12.9)
                n.rectTransform.Box(5, 82, 79.75f, kind == "h" ? 16 : 30);   // .cxname 12.5px шириной 79.8: длинные названия встают в две строки
                // длинное название через дефис переносится после него, как в веб-версии (overflow-wrap)
                if (on && n.preferredWidth > 79 && n.text.Contains("-") && !n.text.Contains(" ")) n.text = n.text.Replace("-", "-\n");
                // слово длиннее строки («Glücksschneemann») делится с дефисом, как hyphens: auto, а не ужимает кегль
                else if (on) n.Hyphenate(79);
                // название в три строки (fr «Bonhomme de neige porte-bonheur») в веб-версии растит плитку, а с ней весь ряд
                // сетки; раньше третья строка обрезалась. Плитки ряда тянутся до самой высокой (flexibleHeight)
                // Высота плитки как в вебе: поля 11 и 9, окошко 68, зазор 4 и строки названия по 13.75 — 105.75 с одной строкой,
                // 119.5 с двумя (было 104 у героев и всегда 118 у прочих: ряды шли на 1–2 выше или ниже веба)
                var le = rt.GetComponent<LayoutElement>();
                le.flexibleHeight = 1;
                var lines = Mathf.Clamp(n.LinesAt(79.75f), 1, 3);
                n.rectTransform.Box(5, 82, 79.75f, 2 + 14 * lines);
                le.preferredHeight = 92 + 13.75f * lines;
                n.Fit(11);
            }
            box.raycastTarget = true;
            var b = box.gameObject.AddComponent<Button>();
            b.targetGraphic = box;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() =>
            {
                if (!CxHas(kind, id)) { Hud.Toast(Loc.Tr("Ещё не встречалось в игре")); return; }
                Sound.Sfx("click");
                open(id);
            });
        }

        static readonly Color32 CxText = new Color32(0xE4, 0xDC, 0xEE, 0xFF), CxName2 = new Color32(0xFF, 0xF4, 0xD6, 0xFF), ChipBg = new Color32(0x24, 0x1D, 0x2E, 0xFF);

        // ширина страницы записи (.cxdetail 380 минус поля 4)
        const float CxW = 372f;
        static float cxPend;

        /// <summary>Зазор перед частью страницы записи: нижнее поле предыдущей и верхнее этой схлопываются, как margin в веб-версии.</summary>
        static void CxGap(RectTransform list, float top, float bottom)
        {
            var g = Mathf.Max(cxPend, top);
            if (g > 0.01f) Ui.Node("gap", list).Pref(CxW, g);
            cxPend = bottom;
        }

        // .cxdetail h4: 18px, строка 27, поля 16 и 6
        static void H4(RectTransform list, string title)
        {
            CxGap(list, 16, 6);
            Ui.Label("h4", list, title, 18, Ui.GoldHi, TextAnchor.MiddleLeft, true).Shadow(1f).Lines(1.478f, CxW);
        }

        // .cxdetail p: 15px, строки 18.75, поле снизу 6
        static Text P(RectTransform list, string text, Color? c = null, int size = 15, TextAnchor align = TextAnchor.UpperLeft)
        {
            CxGap(list, 0, 6);
            var t = Ui.Label("p", list, text, size, c ?? CxText, align);
            t.Lines(1.25f, CxW);
            return t;
        }

        /// <summary>Тёмные плашки в ряд с переносом (.cxstats, .cxmoves): надпись и, если есть, значок слева.</summary>
        // .cxstats span: 14px, поля 2 10, рамка 1.5, высота 22, зазор 8; .cxmoves span: значок 22 с полем 3, зазор 4, справа 9, высота 28, зазор 6
        static void Chips(RectTransform list, IEnumerable<(string icon, string text)> items, float size, float h, float gap)
        {
            RectTransform row = null;
            var used = 0f;
            foreach (var (icon, text) in items)
            {
                var probe = Ui.Label("t", list, text, Mathf.RoundToInt(size), CxName2).Css(size);
                probe.horizontalOverflow = HorizontalWrapMode.Overflow;
                var w = probe.preferredWidth + (icon != null ? 41.5f : 23);
                if (row == null || used + w > CxW)
                {
                    if (row != null) Ui.Node("gap", list).Pref(CxW, gap);
                    row = Ui.Node("chips", list);
                    row.Line(gap, TextAnchor.MiddleLeft);
                    row.Pref(CxW, h);
                    used = 0;
                }
                used += w + gap;
                var chip = Ui.Round("chip", row, ChipBg).Radius(icon != null ? 12 : 10).Outline(new Color32(0x0C, 0x0A, 0x12, 0xFF), 1.5f);
                chip.Pref(w, h);
                if (icon != null)
                {
                    var ic = Ui.Img("ic", chip.transform, icon);
                    ic.preserveAspect = true;
                    ic.rectTransform.Box(4.5f, (h - 22) / 2, 22, 22);
                }
                probe.transform.SetParent(chip.transform, false);
                probe.alignment = TextAnchor.MiddleLeft;
                probe.rectTransform.Fill();
                probe.rectTransform.offsetMin = new Vector2(icon != null ? 30.5f : 11.5f, 0);
            }
        }

        /// <summary>Строка-связь (.cxrow): окошко с картинкой, имя, необязательная метка и текст; незнакомый — силуэт и подсказка.</summary>
        static void CxRow(RectTransform list, string kind, string id, Defs defs, string text, string label = null)
        {
            CxGap(list, 0, 13);
            var on = CxHas(kind, id);
            var row = Ui.Node("cxrow", list);
            // .cxrow во всю ширину 372: поля 6 22 6 20.5, зазор 12, высота не меньше 68; окошко 54 тянется на всю высоту строки (поля 4 и 2)
            row.Line(12, TextAnchor.MiddleLeft, 20, 22, 6, 6);
            row.Pref(CxW, -1, 68);
            Ui.Frame(row, "ui2/row2", 0.41f, 7.4f, 12.3f, 4.9f, 7f);
            var slot = Ui.Node("slot", row);
            slot.Pref(54, -1, 50).flexibleHeight = 1;
            var box = Ui.Node("mini", slot);
            box.Fill();
            box.offsetMin = new Vector2(0, 2);
            box.offsetMax = new Vector2(0, -4);
            // .cxmini: тёмная (у героя тёплая) подложка без каймы, картинка с полем 2 по центру
            Ui.Img("bg", box, Ui.HeroBg(kind == "h" ? "cxhero" : "cx"), Color.white).rectTransform.Fill();
            var art = CxArt(kind, id);
            var pic = Ui.Img("pic", box, art, Color.white);
            pic.preserveAspect = true;
            pic.rectTransform.Fill();
            pic.rectTransform.offsetMin = new Vector2(2, 2);
            pic.rectTransform.offsetMax = new Vector2(-2, -2);
            if (!art) pic.color = new Color(0, 0, 0, 0);
            else if (!on) pic.color = new Color(0, 0, 0, 0.55f);   // силуэт: brightness(0) opacity(.55)
            var col = Ui.Node("text", row);
            col.Column(1, TextAnchor.MiddleLeft);
            col.Pref(263);
            var nm = Ui.Label("name", col, on ? CxName(kind, id, defs) : "???", 16, CxName2, TextAnchor.MiddleLeft, true).Shadow(1f);
            nm.horizontalOverflow = HorizontalWrapMode.Overflow;
            nm.Pref(263, 20);
            if (!string.IsNullOrEmpty(label))
            {
                // метка «Свои» / «Соперники» (b em): золотая надпись 12px в тонкой рамке сразу за именем
                var tag = Ui.Rim("tag", nm.transform, new Color(216 / 255f, 169 / 255f, 74 / 255f, 0.6f), 8, 1);
                var tl = Ui.Label("t", tag.transform, label, 12, Ui.GoldHi);
                tl.horizontalOverflow = HorizontalWrapMode.Overflow;
                tl.alignment = TextAnchor.MiddleCenter;
                tl.rectTransform.Fill();
                var tr = tag.rectTransform;
                tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0, 0.5f);
                tr.sizeDelta = new Vector2(tl.preferredWidth + 14, 16);
                tr.anchoredPosition = new Vector2(nm.preferredWidth + 4, -1);
            }
            var p = Ui.Label("p", col, on ? text : Loc.Tr(kind == "h" ? "Встреть этого героя, чтобы узнать больше" : "Встреть этого врага, чтобы узнать больше"), 14, on ? (Color)CxText : new Color32(0x9A, 0x90, 0xB0, 0xFF), TextAnchor.UpperLeft);
            p.Lines(1.25f, 263);   // .cxrow p: 14px, строки 17.5
        }

        static void Detail(RectTransform list, string kind, string id, Defs defs, Action back)
        {
            cxPend = 0;
            // «‹ Назад» (.cxback): шириной по подписи (поля 18), видимая рамка 27 высотой с 131-й точки, под ней поле 12
            Ui.Node("gap", list).Pref(CxW, 25.8f);
            var backRow = Ui.Node("backrow", list);
            backRow.Line(0, TextAnchor.UpperLeft, 2);
            backRow.Pref(CxW, 46.7f);
            var bb = Ui.Push(backRow, "‹ " + Loc.Tr("Назад"), back, true, 16, 94, 30.3f);
            var bl = bb.GetComponentInChildren<Text>();
            if (bl) bb.Pref(Mathf.Clamp(Mathf.Ceil(bl.preferredWidth) + 36, 80, 200), 30.3f);
            var data = defs.Data;
            var lore = data.Lore;
            if (kind == "c")
            {
                // .cxcards: две карты 130 с зазором 18, поля 14 и 10
                CxGap(list, 14, 10);
                var cards = Ui.Node("cards", list);
                cards.Line(18, TextAnchor.MiddleCenter);
                cards.Pref(CxW, 182);
                var up = defs.Cards[id].Rarity != "status";
                foreach (var u in up ? new[] { false, true } : new[] { false })
                {
                    var slot = Ui.Node("slot", cards);
                    slot.Pref(130, 182);
                    var v = CardView.Make(slot, new CardInst { Id = id, Up = u }, defs, null, 130);
                    var vr = v.Rect;
                    vr.anchorMin = vr.anchorMax = new Vector2(0.5f, 0.5f);
                    vr.anchoredPosition = Vector2.zero;
                }
                if (up) P(list, Loc.Tr("Слева обычная, справа улучшенная"), new Color(Ui.GoldHi.r, Ui.GoldHi.g, Ui.GoldHi.b, 0.9f), 14, TextAnchor.UpperCenter);
                var cd = defs.Cards[id];
                var info = Loc.Tr(Rarity(cd.Rarity));
                if (cd.Cls != null && data.Classes.TryGetValue(cd.Cls, out var ch)) info += " · " + Loc.Tr("Карта героя: {name}", ("name", ch.Name));
                P(list, info, null, 15, TextAnchor.UpperCenter);
                var from = CodexList("e").Where(eid => defs.Enemies.TryGetValue(eid, out var e) && e.Pattern.Any(it => (it.K == "curse" && it.Card == id) || (it.Then != null && it.Then.K == "curse" && it.Then.Card == id))).ToList();
                if (from.Count > 0) P(list, Loc.Tr("Подкидывают: {list}", ("list", string.Join(", ", from.Select(x => CxHas("e", x) ? defs.Enemies[x].Name : "???")))), null, 15, TextAnchor.UpperCenter);
                CxEnd(list);
                return;
            }
            // .cxhead: портрет 112 (у талисмана круг 92), справа с отступом 12 имя 24px (строка 25.2), подпись 14px и описание 15px
            var head = Ui.Node("cxhead", list);
            var side = kind == "r" ? 92f : 112f;
            var portBox = Ui.Node("port", head);
            portBox.Box(0, 0, side, side);
            if (kind != "r")
            {
                // окошко .cxport в рамке btn_dark (срез 24 на 12 точек, выступ 2), картинка поверх рамки:
                // подложка 106×94 от (3, 9), сам портрет квадратом 94 посередине
                Ui.Frame(portBox, "ui2/btn_dark", 0.5f, 2, 2, 2, 2);
                Ui.Img("bg", portBox, Ui.HeroBg(kind == "h" ? "cxhero" : "cx"), Color.white).rectTransform.Box(3, 9, 106, 94);
                var art = CxArt(kind, id);
                var pic = Ui.Img("pic", portBox, art, Color.white);
                pic.preserveAspect = true;
                pic.rectTransform.Box(9, 9, 94, 94);
                if (!art) pic.color = new Color(0, 0, 0, 0);
            }
            else CxPic(portBox, kind, id, defs, true, 14);
            var tx = side + 12;
            var tw = CxW - tx;
            var ty = 0f;
            void HeadLine(string name, string text, int size, Color color, float lh, float before, bool title = false)
            {
                ty += before;
                var label = Ui.Label(name, head, text, size, color, TextAnchor.MiddleLeft, title);
                if (title) label.Shadow(1f);
                var lineH = label.Lines(lh, tw);
                label.rectTransform.Box(tx, ty, tw, lineH);
                ty += lineH;
            }
            HeadLine("name", CxName(kind, id, defs), 24, CxName2, 1.05f, 0, true);
            var sub = new Color(Ui.GoldHi.r, Ui.GoldHi.g, Ui.GoldHi.b, 0.9f);
            void EndHead(string subText, string about)
            {
                HeadLine("sub", subText, 14, sub, 1.25f, 2);
                HeadLine("about", about, 15, CxText, 1.25f, 6);
                head.Pref(CxW, Mathf.Max(side, ty));
            }
            if (kind == "h")
            {
                var c = data.Classes[id];
                EndHead(c.Role + " · " + c.Build, c.About);
                var bio = Json.Obj(Json.Get(Json.Obj(Json.Get(lore, "BIO")), id));
                H4(list, Loc.Tr("О герое")); P(list, Loc.Tr(Json.Str(Json.Get(bio, "who")) ?? ""));
                H4(list, Loc.Tr("Зачем в пути")); P(list, Loc.Tr(Json.Str(Json.Get(bio, "why")) ?? ""));
                H4(list, Loc.Tr("Тайна"));
                if (Has("secrets", id)) P(list, Loc.Tr(Json.Str(Json.Get(bio, "secret")) ?? ""));
                else P(list, "<i>" + Loc.Tr("Откроется после тайного разговора за этого героя") + "</i>", new Color32(0x9A, 0x90, 0xB0, 0xFF));
                var pairs = Json.Obj(Json.Get(lore, "PAIRS"));
                H4(list, Loc.Tr("Связи с героями"));
                foreach (var o in CodexList("h").Where(o => o != id))
                {
                    var key = string.CompareOrdinal(id, o) < 0 ? id + "+" + o : o + "+" + id;
                    CxRow(list, "h", o, defs, Loc.Tr(Json.Str(Json.Get(pairs, key)) ?? ""));
                }
                var att = new List<string>();
                foreach (var (k, label) in new[] { ("like", "Любят"), ("fear", "Боятся"), ("hate", "Не терпят") })
                {
                    var foes = CodexList("e").Where(eid => Json.Str(Json.Get(Json.Obj(Json.Get(Json.Obj(Json.Get(lore, "ATT")), eid)), k)) == id).ToList();
                    if (foes.Count > 0) att.Add("<color=#" + (k == "like" ? "8DE0A0" : k == "fear" ? "9AD4FF" : "FF9A8A") + ">" + Loc.Tr(label) + ":</color> " + string.Join(", ", foes.Select(x => CxHas("e", x) ? defs.Enemies[x].Name : "???")));
                }
                if (att.Count > 0) { H4(list, Loc.Tr("Отношение врагов")); foreach (var a in att) P(list, a); }
                var friend = Json.Obj(Json.Get(Json.Obj(Json.Get(lore, "FRIEND")), id));
                if (friend != null) { H4(list, Loc.Tr("Друг в финале")); P(list, Loc.Tr(Json.Str(Json.Get(friend, "bonus")) ?? "")); }
                var dk = "dk_" + id;
                if (CxHas("e", dk))
                {
                    var dark = Json.Obj(Json.Get(Json.Obj(Json.Get(lore, "DARK")), id));
                    H4(list, Loc.Tr("Мрачная версия"));
                    CxRow(list, "e", dk, defs, Loc.Tr("«{t}»", ("t", Loc.Tr(Json.Str(Json.Get(dark, "intro")) ?? ""))));
                }
                CxEnd(list);
                return;
            }
            if (kind == "e")
            {
                var e = defs.Enemies[id];
                var stage = defs.Stages.FirstOrDefault(g => g.Normals.Contains(id) || g.Early.Contains(id) || g.Elites.Contains(id) || g.Boss.Contains(id));
                var final = e.Dark != null || (defs.Stages.Count > 0 && defs.Stages[defs.Stages.Count - 1].Boss.Contains(id));
                var tierName = Loc.Tr(final ? "Финал" : e.Tier == "boss" ? "Босс" : e.Tier == "elite" ? "Элита" : "Противник");
                EndHead(tierName + (stage != null && e.Dark == null ? " · " + stage.Name : ""), e.Line);
                // в длинном сюжете босс крепче своей записи, начинает с Силой и впадает в Ярость (Balance)
                var bsi = defs.Long && e.Tier == "boss" ? (final ? 2 : Math.Max(0, defs.Stages.IndexOf(stage))) : -1;
                // обычные враги и элиты крепнут с каждым уровнем: показываем, сколько HP у врага бывает там, где он встречается
                // (обычная сложность, те же правила, что при выборе дороги и в начале боя)
                int hpLo = int.MaxValue, hpHi = 0;
                if (defs.Long && bsi < 0)
                    for (var si = 0; si < defs.Stages.Count; si++)
                    {
                        var g = defs.Stages[si];
                        for (var st = g.Start; st < g.End; st++)
                        {
                            var k = st - g.Start;
                            var muls = new List<double>();
                            if ((k < 8 && g.Early.Count > 0 ? g.Early : g.Normals).Contains(id)) muls.Add(1);
                            if (g.Elites.Contains(id) && (si > 0 || k >= 6)) muls.Add(Balance.EliteHp[Math.Min(1, si)]);
                            foreach (var m in muls)
                            {
                                var v = (int)Math.Floor(e.Hp * (1 + st * Balance.HpStep) * m + 0.5);
                                hpLo = Math.Min(hpLo, v);
                                hpHi = Math.Max(hpHi, v);
                            }
                        }
                    }
                var hpShown = bsi >= 0 ? ((int)Math.Floor(e.Hp * Balance.BossHp[bsi] + 0.5)).ToString()
                    : hpHi > hpLo ? hpLo + "–" + hpHi : (hpHi > 0 ? hpHi : e.Hp).ToString();
                CxGap(list, 10, 4);
                Chips(list, new[] { ((string)null, hpShown + " HP"), ((string)null, Loc.Tr("Побед над этим врагом: {n}", ("n", Kills(id)))) }, 14, 22, 8);
                var say = Json.Obj(Json.Get(Json.Obj(Json.Get(lore, "SAY")), id));
                var start = Json.Get(say, "start");
                var said = start is List<object> l && l.Count > 0 ? Json.Str(l[0]) : Json.Str(start);
                if (!string.IsNullOrEmpty(said)) P(list, "<i>" + Loc.Tr("«{t}»", ("t", Loc.Tr(said))) + "</i>", new Color32(0xF3, 0xD9, 0xA8, 0xFF));
                var moves = new List<string>();
                foreach (var p in e.Pattern)
                    foreach (var it in new[] { p, p.Then })
                    {
                        if (it == null) continue;
                        var k = it.K == "attack" ? (it.Leech ? "leech" : it.Hits > 0 ? "hits" : "attack") : it.K;
                        if (MoveLabel.ContainsKey(k) && !moves.Contains(k)) moves.Add(k);
                    }
                if (moves.Count > 0)
                {
                    H4(list, Loc.Tr("Приёмы"));
                    CxGap(list, 0, 0);
                    Chips(list, moves.Select(k => ("it/" + (k == "hits" ? "attack" : k), Loc.Tr(MoveLabel[k]))), 13.5f, 28, 6);
                }
                var traits = new[]
                {
                    bsi >= 0 && Balance.BossStr[bsi] > 0 ? Loc.Tr("Начинает бой с Силой {n}.", ("n", Balance.BossStr[bsi])) : null,
                    bsi >= 0 ? Loc.Tr("Ярость: на половине HP получает Силу +{n} и {b} защиты.", ("n", Balance.RageStr[bsi]), ("b", Balance.RageBlock[bsi])) : null,
                    e.Thorns > 0 ? Loc.Tr("Каждый ваш удар по врагу ранит вас на {n}", ("n", e.Thorns)) : null,
                    e.Nest > 0 ? Loc.Tr("Когда её HP кончится, она раскроется и выпустит новую, поменьше. Осталось внутри: {n}.", ("n", e.Nest)) : null,
                    e.Boil > 0 ? Loc.Tr("Каждый пропущенный удар добавляет +1 урона его следующей атаке (до +5). После своего хода он остывает. Поджог его не злит.") : null,
                    e.Tally > 0 ? Loc.Tr("Каждая {n}-я карта за ход: кукушка кукует и бьёт вас на 3.", ("n", e.Tally)) : null,
                    e.Plating ? Loc.Tr("Латы: защита не сгорает, а копится от хода к ходу. Поджог бьёт прямо по HP.") : null,
                    e.Alarm > 0 ? Loc.Tr("Каждый ваш Навык даёт сторожу {n} защиты до конца вашего хода. Бейте до хитростей.", ("n", e.Alarm)) : null,
                }.Where(x => x != null).ToList();
                if (traits.Count > 0) { H4(list, Loc.Tr("Особенности")); foreach (var t in traits) P(list, t); }
                var attE = Json.Obj(Json.Get(Json.Obj(Json.Get(lore, "ATT")), id));
                var rows = new List<string>();
                foreach (var (k, label) in new[] { ("like", "Любит"), ("fear", "Боится"), ("hate", "Не терпит") })
                {
                    var h = Json.Str(Json.Get(attE, k));
                    if (h != null) rows.Add("<color=#" + (k == "like" ? "8DE0A0" : k == "fear" ? "9AD4FF" : "FF9A8A") + ">" + Loc.Tr(label) + ":</color> " + (CxHas("h", h) ? CxName("h", h, defs) : "???"));
                }
                if (rows.Count > 0) { H4(list, Loc.Tr("Отношение к героям")); foreach (var r in rows) P(list, r); }
                var ties = new Fitil.Core.Lore(data).Ties.Where(t => t.a == id || t.b == id).ToList();
                if (ties.Count > 0)
                {
                    H4(list, Loc.Tr("Связи с врагами"));
                    foreach (var t in ties)
                    {
                        var other = t.a == id ? t.b : t.a;
                        CxRow(list, "e", other, defs, Loc.Tr(t.text), Loc.Tr(t.k == "kin" ? "Свои" : "Соперники"));
                    }
                }
                CxEnd(list);
                return;
            }
            // талисман
            var rd = defs.Relics[id];
            var heroOf = rd.Cls ?? data.Classes.Values.FirstOrDefault(h => h.Relic == id)?.Id;
            EndHead(Loc.Tr(TierLabel(rd.Tier)) + (heroOf != null && data.Classes.TryGetValue(heroOf, out var oh) ? " · " + oh.Name : ""), rd.Desc);
            CxEnd(list);
        }

        // низ страницы записи: поле последней части и поле 16 самой .cxdetail
        static void CxEnd(RectTransform list) { Ui.Node("gap", list).Pref(CxW, cxPend + 16); cxPend = 0; }

        static readonly Dictionary<string, string> MoveLabel = new Dictionary<string, string>
        {
            ["attack"] = "приём::Атака", ["hits"] = "приём::Серия ударов", ["leech"] = "приём::Пьёт здоровье", ["block"] = "приём::Защита", ["buff"] = "приём::Усиление",
            ["debuff"] = "приём::Слабость", ["curse"] = "приём::Помехи", ["steal"] = "приём::Кража монет", ["sap"] = "приём::Сбивает ритм", ["snuff"] = "приём::Гасит Огоньки",
            ["mist"] = "приём::Туман", ["boom"] = "приём::Взрыв", ["bury"] = "приём::Заметает руку", ["frail"] = "приём::Хрупкость", ["spikes"] = "приём::Шипы", ["heal"] = "приём::Лечение",
        };

        static string Rarity(string r) =>
            r == "start" ? "Стартовая" : r == "uncommon" ? "Необычная" : r == "rare" ? "Редкая" : r == "epic" ? "Эпическая" : r == "legendary" ? "Легендарная"
            : r == "token" ? "Создаётся в бою" : r == "status" ? "Помеха" : "Обычная";

        static string TierLabel(string t) =>
            t == "uncommon" ? "Необычный" : t == "rare" ? "Редкий" : t == "epic" ? "Эпический" : t == "legendary" ? "Легендарный"
            : t == "boss" ? "Трофей босса" : t == "class" ? "Особенность героя" : "Обычный";
    }
}
