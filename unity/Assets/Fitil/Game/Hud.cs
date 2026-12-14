// Верхняя панель и панель героя вне боя (topBar и heroBar(false) в game.js), всплывающие сообщения (toast)
// и числа у портрета (showGain). Места частей — как в веб-версии с нарисованным оформлением (#app.skin).
using System;
using System.Collections;
using System.Linq;
using Fitil.Core;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Fitil.Game
{
    public static class Hud
    {
        static readonly Color Coin = new Color32(0xFF, 0xB8, 0x45, 0xFF);

        // ================= верхняя панель =================
        /// <summary>Монеты, название стадии со свечой пути и последний талисман (нажатие — список всех).</summary>
        public static RectTransform Top(RectTransform parent, RunGame g)
        {
            var d = g.Defs;
            var run = g.Run;
            var bar = Ui.Node("topbar", parent).Box(0, 0, 400, 80);
            var art = Ui.Img("bg", bar, "ui2/topbar");
            art.rectTransform.Fill();
            if (!art.sprite) art.color = new Color32(20, 24, 38, 230);
            else
            {
                // фонарь слева и свеча над полоской пути дышат тёплым светом (.topbar::before и ::after)
                Glow.Lamp(bar, 17, 52, 44, 4.8f, 2.2f);
                Glow.Lamp(bar, 297, 41, 36, 3.4f, 0);
            }

            var gold = Ui.Node("gold", bar).Box(41, 31, 38, 38);
            var coin = Ui.Img("coin", gold, "i/coin");
            coin.preserveAspect = true;
            coin.rectTransform.Box(10.5f, 3, 17, 17);
            var gt = Ui.Label("n", gold, run.Gold.ToString(), 14, Ui.GoldHi, TextAnchor.MiddleCenter, true).Halo(0, 1, 2, Color.black);   // .gold b: 0 1px 2px #000
            gt.rectTransform.Box(-6, 19, 50, 17);

            var si = Math.Max(0, d.StageOf(run.Step));
            var st = d.Stages[si];
            var left = st.End - run.Step;
            var pct = st.Len > 1 ? Mathf.Max(0, (float)left / (st.Len - 1)) : 0;
            var title = Ui.Label("stage", bar, st.Name, 14, Ui.GoldHi, TextAnchor.MiddleCenter, true).Css(13.5f).Halo(0, 1, 2, Color.black);   // .ch-title 13.5px: 0 1px 2px #000
            title.rectTransform.Box(83, 25, 188, 17);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            var candle = Ui.Round("candle", bar, new Color32(0x0E, 0x12, 0x20, 0xFF));
            candle.rectTransform.Box(103, 46, 148, 8);
            candle.Outline(new Color32(0x8A, 0x6A, 0x2E, 0xFF), 1.2f);
            var wax = Ui.Round("wax", candle.transform, new Color32(0xF4, 0xE6, 0xC4, 0xFF));
            wax.rectTransform.anchorMin = Vector2.zero;
            wax.rectTransform.anchorMax = new Vector2(pct, 1);
            wax.rectTransform.offsetMin = wax.rectTransform.offsetMax = Vector2.zero;
            wax.gameObject.SetActive(pct > 0.001f);
            var sub = Ui.Label("sub", bar, d.Countdown(run.Step), 11, new Color(0.95f, 0.92f, 0.85f, 0.85f)).Css(10.5f);   // .ch-sub 10.5px: без тени
            sub.rectTransform.Box(83, 57, 188, 14);
            sub.horizontalOverflow = HorizontalWrapMode.Overflow;

            foreach (var id in run.Relics) Progress.Codex("r", id);
            if (run.Relics.Count > 0)
            {
                var last = run.Relics[run.Relics.Count - 1];
                var r = Ui.Img("relic", bar, "r2/" + last);
                r.preserveAspect = true;
                r.rectTransform.Box(339, 35, 29, 29);
                // нажатие на талисман говорит, что он делает; на «+N» — открывает весь список (relicIcons)
                var more = run.Relics.Count - 1;
                var def = g.Defs.Relics.TryGetValue(last, out var rd) ? rd : null;
                var hit = Ui.Hit("relic tip", bar, () =>
                {
                    Sound.Sfx("click");
                    if (def != null) Tip.Show(r.rectTransform, def.Desc, def.Name); else ShowRelics(g);
                });
                ((RectTransform)hit.transform).Box(326, 22, 60, 56);
                if (more > 0)
                {
                    var m = Ui.Round("more", bar, new Color32(0x1A, 0x15, 0x24, 0xFF));
                    m.rectTransform.Box(359, 53, 23, 23);
                    m.Outline(new Color32(0xD8, 0xA9, 0x4A, 0xFF), 1.2f);
                    var mt = Ui.Label("n", m.transform, "+" + more, 11, Ui.Paper, TextAnchor.MiddleCenter, true).Css(11.5f);   // .relic.more 11.5px
                    mt.rectTransform.Fill();
                    var list = Ui.Hit("relics", bar, () => ShowRelics(g));
                    ((RectTransform)list.transform).Box(352, 46, 38, 36);
                }
            }
            return bar;
        }

        /// <summary>Список талисманов: картинка, название, редкость и что делает.</summary>
        public static void ShowRelics(RunGame g) => ShowRelics(g.Defs, g.Run);

        public static void ShowRelics(Defs defs, RunState run)
        {
            // окно как .ov-inner: жирный заголовок 24 на 40..75, список шириной 400 с полями 10, строки .rrow 372 с 91, шаг 9.
            // «Закрыть» (.btn, position: sticky; bottom 14): под коротким списком на 14 ниже его поля 20, под длинным — у нижнего
            // края, список прокручивается под ней. Раньше строки были 356 (текст 248, переносился раньше), заголовок не жирный,
            // а кнопка всегда висела внизу, даже под одним талисманом
            Menus.Window(out var layer);
            var outer = Ui.Node("list", layer);
            outer.anchorMin = Vector2.zero;
            outer.anchorMax = Vector2.one;
            outer.offsetMin = new Vector2(0, 12);
            outer.offsetMax = new Vector2(0, -16);
            outer.Column(8, TextAnchor.UpperCenter);
            Ui.Node("gap", outer).Pref(1, 16);
            var head = Ui.Label("title", outer, Loc.Tr("Талисманы") + " · " + run.Relics.Count, 24, Ui.GoldHi, TextAnchor.MiddleCenter, true).Shadow(2f);
            head.fontStyle = FontStyle.Bold;
            head.Pref(372, 35);
            var col = Menus.ScrollList(outer, 400);
            var lv = col.GetComponent<VerticalLayoutGroup>();
            lv.spacing = 9;
            lv.childAlignment = TextAnchor.UpperCenter;
            lv.padding = new RectOffset(10, 10, 8, 12);
            RectTransform last = null;
            foreach (var id in run.Relics)
            {
                var r = defs.Relics[id];
                // плитка с окошком для значка (.rrow): та же картинка и масштаб, что у услуг лавки, строка не ниже 68
                var rt = Ui.Node("row", col);
                rt.Line(13, TextAnchor.MiddleLeft, 20, 13, 8, 8);   // как в окне карт героя: 20+50+13+274+13 входит в 372
                rt.Pref(372, -1, 68);
                Ui.Frame(rt, "ui2/row2", 0.41f, 7.4f, 12.3f, 4.9f, 7f);
                var ic = Ui.Img("icon", rt, "r2/" + id);
                ic.preserveAspect = true;
                ic.Pref(50, 42);
                var text = Ui.Node("text", rt);
                text.Column(0, TextAnchor.MiddleLeft);
                text.Pref(274);   // .rrow span 271.6 от x 98.6 (+2: целые ширины букв переносили последнее слово раньше)
                var nm = Ui.Label("name", text, r.Name, 16, Ui.GoldHi, TextAnchor.MiddleLeft, true).Shadow(1f);
                nm.horizontalOverflow = HorizontalWrapMode.Overflow;
                nm.Pref(274, 24);   // .rrow b: строка 24, под ней описание
                TierTag(nm, 274, r.Tier, TierLabel(r.Tier) + (r.Cls != null && Boot.Instance.Defs.Data.Classes.TryGetValue(r.Cls, out var oc) ? " · " + oc.Name : ""));
                var d = Ui.Label("desc", text, r.Desc, 13, new Color(0.95f, 0.92f, 0.85f, 0.9f), TextAnchor.UpperLeft);
                d.Lines(1.15f, 274);   // .rrow small: 13px, строки 14.95
                last = rt;
            }
            Ui.Node("gap", col).Pref(1, 76);
            // .btn 20px по ширине подписи (поля 22), как в веб-версии: была 22px шириной 124 на всех языках
            var close = Ui.Push(layer, Loc.Tr("Закрыть"), () => { Sound.Sfx("click"); Menus.Close(); }, false, 20, 124, 50).FitWidth(44, 80, 260);
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(crt.sizeDelta.x, 50);
            crt.anchoredPosition = new Vector2(0, 70);
            if (last) close.gameObject.AddComponent<StickyClose>().Last = last;
        }

        /// <summary>Цвет каймы талисмана по редкости (.relic.rt-*).</summary>
        public static Color32 TierRim(string tier) => tier == "common" ? new Color32(0xB8, 0xB2, 0xA4, 0xFF) : tier == "uncommon" ? new Color32(0x7A, 0xD0, 0x8A, 0xFF)
            : tier == "rare" ? new Color32(0x6F, 0xB8, 0xFF, 0xFF) : tier == "epic" ? new Color32(0xC5, 0x8C, 0xFF, 0xFF) : tier == "legendary" ? new Color32(0xFF, 0xB3, 0x47, 0xFF)
            : tier == "class" ? new Color32(0x5F, 0xD0, 0xC0, 0xFF) : (Color32)Ui.GoldHi;

        // ================= панель героя =================
        /// <summary>Портрет, здоровье, имя, энергия и кнопка «Колода» с числом карт.</summary>
        public static RectTransform Hero(RectTransform parent, RunGame g, Action onDeck)
        {
            var run = g.Run;
            var bar = Ui.Node("herobar", parent).Box(0, 768, 400, 92, 0);
            var dim = Ui.Img("dim", bar, Ui.Fade, new Color32(14, 16, 28, 204));
            dim.rectTransform.Fill();
            var bg = Ui.Img("bg", bar, "ui2/herobar");
            bg.rectTransform.Fill();
            if (!bg.sprite) bg.color = new Color32(20, 24, 38, 235);
            else HeroLamps(bar);

            var face = Ui.HeroFace("face", bar, run.Cls);
            face.rectTransform.Box(9, 20, 65, 65);

            // #app.skin .herobar .hero-name: 0 2px 2px #000 и тёмный ореол 0 0 8px rgba(0, 0, 0, .9)
            var name = Ui.Label("name", bar, g.Hero.Name, 17, Ui.GoldHi, TextAnchor.LowerLeft, true).Halo(0, 2, 2, Color.black).Halo(0, 0, 8, new Color(0, 0, 0, 0.9f));
            name.rectTransform.Box(86, 8, 200, 24);

            // #app.skin .herobar .hpbar: без ложа и каймы (пустую часть рисует панель), заливка с переходом цвета
            var bed = Ui.Round("hp", bar, new Color(0, 0, 0, 0)).Radius(9);
            bed.rectTransform.Box(108, 50, 110, 19);
            var pct = run.MaxHp > 0 ? Mathf.Clamp01((float)run.Hp / run.MaxHp) : 0;
            var fill = Ui.Round("fill", bed.transform, Color.white).Radius(9);
            VGrad.HeroHp(fill, 19);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(pct, 1);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            fill.enabled = pct > 0.001f;
            var low = run.Hp > 0 && run.Hp <= run.MaxHp * 0.25f;
            var hp = Ui.Label("n", bed.transform, run.Hp + "/" + run.MaxHp, 14, low ? new Color32(0xFF, 0xE0, 0xD6, 0xFF) : (Color32)Color.white).Css(13.5f)   // .hpbar span 13.5px
                .Halo(0, 1, 2, Color.black).Halo(0, 0, 3, Color.black);   // .herobar .hpbar span: 0 1px 2px #000, 0 0 3px #000
            hp.rectTransform.Fill();
            if (low) LowHp(bed.rectTransform);

            // шар энергии нарисован на самой панели: поверх только число
            var orb = Ui.Img("energy", bar, bg.sprite ? null : Ui.Circle, bg.sprite ? new Color(0, 0, 0, 0) : (Color)new Color32(0x1F, 0x8D, 0x88, 0xFF));
            orb.rectTransform.Box(238, 38, 44, 44);
            // .energy.idle b: та же жирная цифра, что в бою, чуть прозрачнее
            CombatScreen.EnergyLabel(orb.transform, 23, new Color(1, 1, 1, 0.9f)).text = "<b>" + MaxEnergy(run) + "</b>";

            var deck = Ui.Btn("deck", bar, Loc.Tr("Колода") + "\n<size=16><b><color=#FFE08A>" + run.Deck.Count + "</color></b></size>", () => onDeck?.Invoke(), 13, bg.sprite);
            ((RectTransform)deck.transform).Box(297, 40, 76, 40);
            var deckText = deck.GetComponentInChildren<Text>();
            deckText.color = new Color32(0xE8, 0xDC, 0xC0, 0xFF);
            deckText.GetComponent<SoftShadow>().Clear();
            deckText.Halo(0, 1, 2, Color.black);   // .herobar .btn.deckbtn: 0 1px 2px #000
            // .deckbtn: 12.5 и число 16, line-height 1. Подгонка под высоту кнопки уменьшала надпись почти вдвое
            deckText.resizeTextForBestFit = false;
            deckText.verticalOverflow = VerticalWrapMode.Overflow;
            deckText.horizontalOverflow = HorizontalWrapMode.Overflow;
            deckText.LineHeight(1.02f);
            return bar;
        }

        // ================= карта летит в колоду =================
        /// <summary>flyToDeck (game.js): купленная или взятая в награду карта — её копия едет к кнопке «Колода» (460 мс, в быстром
        /// режиме 240; на 40 % пути ×.35 по x, ×.25 по y и 30 вверх, .8 величины; в конце .16 и прозрачность .2; яркость 1.4 → 1.1 → 1),
        /// потом кнопка подпрыгивает (1 → 1.22 и brightness 1.5 → 1, 260 мс). Копия живёт над экранами: следующий экран её не обрывает.
        /// Этого не было: карта пропадала вместе с экраном, число колоды менялось молча.</summary>
        public static void FlyToDeck(RectTransform card)
        {
            var boot = Boot.Instance;
            if (!card || !boot) return;
            var to = DeckBtn(boot);
            if (!to) return;
            var layer = boot.Above;
            var copy = Object.Instantiate(card.gameObject, layer, true);
            copy.name = "flycard";
            foreach (var c in copy.GetComponentsInChildren<MonoBehaviour>(true))
                if (c is RiseIn || c is Selectable || c is CardView || c is CardTouch || c is Glide) Object.DestroyImmediate(c);
            var cg = Ui.Cg(copy);
            cg.alpha = 1; cg.blocksRaycasts = false; cg.interactable = false;
            var rt = (RectTransform)copy.transform;
            var a = (Vector2)rt.localPosition;
            var b = (Vector2)layer.InverseTransformPoint(((RectTransform)to.transform).TransformPoint(((RectTransform)to.transform).rect.center));
            var s0 = rt.localScale;
            var bright = Ui.Brighten(rt, 0.4f);
            var mid = new Vector2((b.x - a.x) * 0.35f, (b.y - a.y) * 0.25f + 30);
            boot.StartCoroutine(FlyDeckRun(rt, cg, bright, a, mid, b - a, s0, Settings.Fast ? 0.24f : 0.46f));
        }

        /// <summary>Для снимка: полёт стоит на доле TourFlyP пути до TourFlyUntil (realtime), потом идёт дальше.</summary>
        public static float TourFlyP = -1, TourFlyUntil;

        static Button DeckBtn(Boot boot) => boot.Safe.GetComponentsInChildren<Button>().FirstOrDefault(x => x.name == "deck" && x.gameObject.activeInHierarchy);

        static IEnumerator FlyDeckRun(RectTransform rt, CanvasGroup cg, Action<float> bright, Vector2 a, Vector2 mid, Vector2 end, Vector3 s0, float dur)
        {
            for (var t = 0f; rt; t += Time.unscaledDeltaTime)
            {
                if (TourFlyP >= 0 && Time.realtimeSinceStartup < TourFlyUntil) t = TourFlyP * dur;
                var e = Anim.Bezier(0.4f, 0f, 0.7f, 0.4f, Mathf.Clamp01(t / dur));
                Vector2 d; float s, o, k;
                if (e < 0.4f) { var q = e / 0.4f; d = mid * q; s = Mathf.Lerp(1, 0.8f, q); o = 1; k = Mathf.Lerp(1, 0.25f, q); }
                else { var q = (e - 0.4f) / 0.6f; d = Vector2.Lerp(mid, end, q); s = Mathf.Lerp(0.8f, 0.16f, q); o = Mathf.Lerp(1, 0.2f, q); k = Mathf.Lerp(0.25f, 0, q); }
                rt.localPosition = a + d;
                rt.localScale = s0 * s;
                cg.alpha = o;
                bright(k);
                if (t >= dur) break;
                yield return null;
            }
            if (rt) Object.Destroy(rt.gameObject);
            // кнопка «Колода» уже на новом экране: подпрыгивает
            var boot = Boot.Instance;
            var btn = boot ? DeckBtn(boot) : null;
            if (!btn) yield break;
            var br = (RectTransform)btn.transform;
            var lift = Ui.Brighten(br, 0.5f);
            for (var t = 0f; br; t += Time.unscaledDeltaTime)
            {
                var e = Anim.EaseOut(Mathf.Clamp01(t / 0.26f));
                var w = e < 0.5f ? e / 0.5f : (1 - e) / 0.5f;
                br.localScale = Vector3.one * (1 + 0.22f * w);
                lift(w);
                if (t >= 0.26f) break;
                yield return null;
            }
            if (br) { br.localScale = Vector3.one; lift(0); }
        }

        static int MaxEnergy(RunState run) => Balance.MaxEnergy + new[] { "hourglass", "bottomless", "crown", "sunstone" }.Count(run.HasRelic);

        // ================= редкость талисмана =================
        public static string TierLabel(string t) => Loc.Tr(
            t == "uncommon" ? "Необычный" : t == "rare" ? "Редкий" : t == "epic" ? "Эпический" : t == "legendary" ? "Легендарный"
            : t == "boss" ? "Трофей босса" : t == "class" ? "Особенность героя" : "Обычный");

        /// <summary>Цветная метка редкости сразу за названием талисмана (.rtier): name — надпись в одну строку шириной width.</summary>
        public static void TierTag(Text name, float width, string tier, string label)
        {
            var bg = tier == "uncommon" ? new Color32(0x8E, 0xE0, 0x9A, 0xFF) : tier == "rare" ? new Color32(0x7E, 0xC0, 0xFF, 0xFF)
                : tier == "epic" ? new Color32(0xD0, 0xA0, 0xFF, 0xFF) : tier == "legendary" ? new Color32(0xFF, 0xB6, 0x52, 0xFF)
                : tier == "boss" ? new Color32(0xF3, 0xD2, 0x7C, 0xFF) : tier == "class" ? new Color32(0x6F, 0xD8, 0xC8, 0xFF) : new Color32(0xB8, 0xB2, 0xA4, 0xFF);
            var pill = Ui.Round("rtier", name.transform, bg).Radius(6);
            var t = Ui.Label("t", pill.transform, label, 11, new Color32(0x1A, 0x15, 0x20, 0xFF));
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.Fill();
            float W(Text x) => x.cachedTextGeneratorForLayout.GetPreferredWidth(x.text, x.GetGenerationSettings(Vector2.zero)) / x.pixelsPerUnit;
            var pw = W(t) + 12;
            var rt = pill.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 0.5f);
            rt.sizeDelta = new Vector2(pw, 16);
            rt.anchoredPosition = new Vector2(Mathf.Min(W(name) + 6, Mathf.Max(0, width - pw)), 0);
        }

        // ================= сообщения =================
        // сообщения на экране и их места в столбике: место считается по живым, как в веб-версии (app.querySelectorAll('.toast')),
        // а не счётчиком: убранное без затухания сообщение (смена экрана) больше не сдвигает следующие на строку вниз
        static readonly System.Collections.Generic.List<(GameObject go, int slot)> shown = new System.Collections.Generic.List<(GameObject, int)>();
        /// <summary>Где на экране встаёт сообщение (.toast top в style.css): 470, у событий и бесед 100, у награды 512, на титуле 430.</summary>
        public static float ToastTop = 470;
        // та же подсказка повторно (второе нажатие на недоступную карту) встаёт на своё место, а не второй строкой
        static readonly System.Collections.Generic.Dictionary<string, (GameObject go, int slot)> liveToasts = new System.Collections.Generic.Dictionary<string, (GameObject, int)>();
        static readonly System.Collections.Generic.HashSet<int> replaced = new System.Collections.Generic.HashSet<int>();

        /// <summary>Сообщения убраны вместе с экраном (Boot.Clear): Destroy срабатывает в конце кадра, а новое сообщение
        /// в том же кадре иначе встало бы строкой ниже уходящих.</summary>
        internal static void ForgetToasts() { shown.Clear(); liveToasts.Clear(); }

        /// <summary>Сообщение посреди экрана: висит дольше, если длинное; несколько встают столбиком.</summary>
        public static void Toast(string text)
        {
            if (string.IsNullOrEmpty(text) || !Boot.Instance) return;
            var plate = Ui.Round("toast", Boot.Instance.Top, new Color32(15, 18, 30, 245));
            plate.Outline(Ui.Gold, 1.5f);
            var rt = plate.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
            rt.pivot = new Vector2(0.5f, 1);
            var t = Ui.Label("text", rt, text, 16, Ui.Paper);
            var w = Mathf.Min(312, t.preferredWidth + 2);
            rt.Column(0, TextAnchor.MiddleCenter, 14, 14, 7, 8);
            t.Pref(w);
            t.Balance(w);   // .toast: text-wrap balance, плашка остаётся прежней ширины
            var fit = plate.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            const float h = 40;
            shown.RemoveAll(x => !x.go);
            int slot = 0, others;
            if (liveToasts.TryGetValue(text, out var old) && old.go)
            {
                slot = old.slot;
                replaced.Add(old.go.GetInstanceID());
                shown.RemoveAll(x => x.go == old.go);
                UnityEngine.Object.Destroy(old.go);
                others = 0;   // повтор той же подсказки висит обычное время
            }
            else
            {
                foreach (var x in shown) slot = Math.Max(slot, x.slot + 1);
                if (slot > 5) slot = 0;   // веб: столбик ниже 230 точек начинается сверху
                others = shown.Count;
            }
            shown.Add((plate.gameObject, slot));
            liveToasts[text] = (plate.gameObject, slot);
            rt.anchoredPosition = new Vector2(0, -(ToastTop + slot * 6) - Math.Min(slot, 4) * (h - 6));
            var life = Mathf.Min(6.5f, 1.5f + Mathf.Max(0, text.Length - 22) * 0.05f) + Mathf.Min(4, others) * 0.5f;
            Boot.Instance.StartCoroutine(Fade(plate.gameObject, life));
        }

        /// <summary>Фонарики по краям панели героя (.herobar::before и ::after).</summary>
        public static void HeroLamps(RectTransform bar)
        {
            Glow.Lamp(bar, 7, 78, 30, 5.1f, 1.7f);
            Glow.Lamp(bar, 381, 72, 44, 4.3f, 0);
        }

        /// <summary>Мало здоровья (.herobar.low .hpbar::after): красная кайма и свечение вокруг полоски, дышат прозрачностью.
        /// Слой ::after шире полоски на 3 точки (скругление 12); кайма — тень 0 0 0 2px снаружи него (3–5 точек от полоски),
        /// свечение — тень 0 0 12px 3px. Тени снаружи рисуются только за краем слоя, поэтому внутри видна панель героя
        /// (раньше там были сплошные плашки, их закрывало тёмное ложе полоски, которого в веб-версии нет).</summary>
        public static GameObject LowHp(RectTransform bed)
        {
            var box = Ui.Node("lowhp", bed.parent);
            box.anchorMin = bed.anchorMin; box.anchorMax = bed.anchorMax; box.pivot = bed.pivot;
            box.anchoredPosition = bed.anchoredPosition;
            box.sizeDelta = bed.sizeDelta;
            box.SetSiblingIndex(bed.GetSiblingIndex());
            var halo = Ui.Img("halo", box, LowHalo, Color.white);
            halo.type = Image.Type.Sliced;
            halo.pixelsPerUnitMultiplier = 1;
            halo.raycastTarget = false;
            halo.rectTransform.Fill();
            halo.rectTransform.offsetMin = new Vector2(-3 - HaloPad, -3 - HaloPad);
            halo.rectTransform.offsetMax = new Vector2(3 + HaloPad, 3 + HaloPad);
            Breath.On(box, 0.15f, 1, 0.9f);
            return box.gameObject;
        }

        const int HaloPad = 20, HaloR = 12;
        static Sprite lowHalo;

        // кайма и свечение вокруг скруглённого слоя ::after, точка картинки = точка экрана; середина тянется
        static Sprite LowHalo
        {
            get
            {
                if (lowHalo) return lowHalo;
                const int b = HaloPad + HaloR, n = 2 * b + 2;
                const float half = n / 2f - HaloPad;   // полуширина слоя ::after в картинке
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                for (var y = 0; y < n; y++)
                    for (var x = 0; x < n; x++)
                    {
                        var qx = Mathf.Abs(x + 0.5f - n / 2f) - (half - HaloR);
                        var qy = Mathf.Abs(y + 0.5f - n / 2f) - (half - HaloR);
                        var d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - HaloR;
                        var outside = Mathf.Clamp01(d + 0.5f);
                        var ring = 0.95f * Mathf.Clamp01(d + 0.5f) * Mathf.Clamp01(2.5f - d);
                        var glow = 0.8f * Phi((3 - d) / 6f);   // размытие 12px = 2σ, разлёт 3
                        var a = ring + glow * (1 - ring);
                        if (a <= 0.0001f) { px[y * n + x] = new Color32(255, 50, 30, 0); continue; }
                        var g = (96 * ring + 50 * glow * (1 - ring)) / a;
                        var bl = (70 * ring + 30 * glow * (1 - ring)) / a;
                        px[y * n + x] = new Color32(255, (byte)Mathf.RoundToInt(g), (byte)Mathf.RoundToInt(bl), (byte)Mathf.RoundToInt(255 * a * outside));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return lowHalo = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            }
        }

        // доля нормального распределения левее x (край размытой тени)
        static float Phi(float x)
        {
            var t = 1 / (1 + 0.2316419f * Mathf.Abs(x));
            var poly = t * (0.31938153f + t * (-0.356563782f + t * (1.781477937f + t * (-1.821255978f + t * 1.330274429f))));
            var tail = 0.39894228f * Mathf.Exp(-x * x / 2) * poly;
            return x >= 0 ? 1 - tail : tail;
        }

        // ================= крупный миг =================
        /// <summary>Сколько экран ждёт, пока идёт крупный показ карты (afterMoment).</summary>
        public static float MomentWait => Settings.Fast ? 0.52f : 1.1f;

        /// <summary>Новый талисман крупно посреди экрана, с лучами (moment, вид talis).</summary>
        public static void MomentRelic(Defs defs, string id)
        {
            if (!defs.Relics.TryGetValue(id, out var r)) return;
            Moment("talis", new Vector2(124, 124), body =>
            {
                // .moment .mrelic: box-shadow 0 0 0 3px var(--ink), 0 0 34px rgba(255, 214, 130, .8) — тёмное кольцо 3 вокруг
                // золотой каймы и золотое свечение (σ 17, как у box-shadow 34). Их не было: круг стоял без ореола
                var glow = Ui.DropGlow(Ui.Circle, 17f / 124, out var pad);
                if (glow)
                {
                    var g = Ui.Img("glow", body, glow, new Color32(255, 214, 130, 204));
                    g.raycastTarget = false;
                    g.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * 124 * (1 + 2 * pad));
                }
                var ink = Ui.Img("ink", body, Ui.Circle, new Color32(0x17, 0x12, 0x1F, 0xFF));
                ink.rectTransform.Fill();
                ink.rectTransform.offsetMin = new Vector2(-3, -3);
                ink.rectTransform.offsetMax = new Vector2(3, 3);
                var ring = Ui.Img("ring", body, Ui.Circle, new Color32(0xE6, 0xC4, 0x5A, 0xFF));
                ring.rectTransform.Fill();
                // фон круга radial-gradient(#3a3150, #1e1a2c): до угла квадрата 116, у края круга — 0,707 пути. Был ровный #2b253d
                var disc = Ui.Img("disc", body, Ui.Circle, new Color32(0x1E, 0x1A, 0x2C, 0xFF));
                disc.rectTransform.Fill();
                disc.rectTransform.offsetMin = new Vector2(4, 4);
                disc.rectTransform.offsetMax = new Vector2(-4, -4);
                disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                var mid = Ui.Img("mid", disc.transform, Glow.Radial("mrelicdisc", new[] { 0f, 1f }, new[] { 1f, 0.293f }), new Color32(0x3A, 0x31, 0x50, 0xFF));
                mid.raycastTarget = false;
                mid.rectTransform.Fill();
                var ic = Ui.Img("i", body, "r2/" + id);
                ic.preserveAspect = true;
                ic.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92, 92));
            }, Loc.Tr("Талисман: {name}", ("name", r.Name)));
        }

        /// <summary>Карта крупно посреди экрана: улучшена (с лучами) или убрана (темнеет и падает).</summary>
        public static void MomentCard(Defs defs, CardInst card, string label, bool gone)
        {
            const float w = 168;
            Moment(gone ? "gone" : "up", new Vector2(w, w * CardView.Ratio), body =>
            {
                var v = CardView.Make(body, card, defs, null, w);
                v.Rect.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, w * CardView.Ratio));
            }, label);
        }

        /// <summary>Крупный миг (moment в game.js): живёт поверх экранов и сам исчезает, касаний не ловит.</summary>
        static void Moment(string kind, Vector2 size, Action<RectTransform> build, string label)
        {
            if (!Boot.Instance) return;
            var top = Boot.Instance.Top;
            var old = top.Find("moment");
            if (old) Object.Destroy(old.gameObject);
            var box = Ui.Node("moment", top);
            box.At(new Vector2(0.5f, 0.5f), new Vector2(0, 34), new Vector2(372, 320));
            var cg = Ui.Cg(box.gameObject);
            cg.blocksRaycasts = false;
            cg.interactable = false;
            cg.alpha = 0;
            RectTransform rays = null;
            if (kind != "gone")
            {
                var r = Ui.Img("rays", box, Rays, new Color32(255, 220, 140, 255));
                rays = r.rectTransform;
                rays.At(new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(380, 380));
            }
            var body = Ui.Node("body", box);
            body.At(new Vector2(0.5f, 0.5f), new Vector2(0, 26), size);
            build(body);
            if (kind == "up")
            {
                // .moment.up .mbody: drop-shadow(0 0 16px rgba(255, 220, 130, .95)) — золотой ореол вокруг улучшенной карты
                // (у drop-shadow σ = 16). Полоса спада Ui.Soft = 2,5 σ, край формы на 0,29 полосы внутри карты
                const float band = 16 * 2.5f;
                var halo = Ui.Img("halo", body, Ui.Soft, new Color32(255, 220, 130, 242));
                halo.type = Image.Type.Sliced;
                halo.raycastTarget = false;
                halo.pixelsPerUnitMultiplier = 16f / band;
                halo.rectTransform.Fill();
                halo.rectTransform.offsetMin = new Vector2(-band * 0.707f, -band * 0.707f);
                halo.rectTransform.offsetMax = new Vector2(band * 0.707f, band * 0.707f);
                halo.rectTransform.SetAsFirstSibling();
            }
            RectTransform sheen = null;
            if (kind == "up")
            {
                // блик по улучшенной карте (.moment.up .mbody::after, msweep): светлая косая полоса слева направо
                var clip = Ui.Node("sheen", body);
                clip.Fill();
                clip.gameObject.AddComponent<RectMask2D>();
                var band = Ui.Img("band", clip, Glow.Sheen, new Color(1, 1, 1, 0.8f));
                band.raycastTarget = false;
                sheen = band.rectTransform;
                sheen.At(new Vector2(0.5f, 0.5f), new Vector2(-size.x * 1.5f, 0), new Vector2(size.y * 1.6f, size.x * 0.9f));
                sheen.localRotation = Quaternion.Euler(0, 0, 65);
            }
            var plate = Ui.Round("label", box, new Color32(15, 18, 30, 240));
            plate.Outline(Ui.Gold, 1.6f);
            var prt = plate.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 1);
            prt.anchoredPosition = new Vector2(0, 26 - size.y / 2 - 12);
            prt.Column(0, TextAnchor.MiddleCenter, 16, 16, 6, 7);
            var t = Ui.Label("b", prt, label, 18, new Color32(0xFF, 0xE9, 0xB0, 0xFF), TextAnchor.MiddleCenter, true);
            t.Pref(Mathf.Min(318, t.preferredWidth + 2));
            var fit = plate.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Boot.Instance.StartCoroutine(MomentLife(box.gameObject, cg, body, rays, kind == "gone", sheen));
        }

        static IEnumerator MomentLife(GameObject box, CanvasGroup cg, RectTransform body, RectTransform rays, bool gone, RectTransform sheen = null)
        {
            var dur = Settings.Fast ? 0.7f : 1.4f;
            var home = body.anchoredPosition;
            var bodyFade = gone ? Ui.Cg(body.gameObject) : null;
            for (float age = 0; age < dur && box; age += Time.unscaledDeltaTime)
            {
                var k = age / dur;
                // mlife: проявиться, постоять, растаять
                cg.alpha = k < 0.1f ? k / 0.1f : k < 0.82f ? 1 : 1 - (k - 0.82f) / 0.18f;
                if (rays) rays.localRotation = Quaternion.Euler(0, 0, -72 * age);
                if (sheen)
                {
                    var w = body.rect.width;
                    var q = Anim.Ease(Mathf.Clamp01((k - 0.15f) / 0.6f));
                    sheen.anchoredPosition = new Vector2(Mathf.Lerp(-w * 1.5f, w * 1.5f, q), 0);
                }
                if (!gone)
                {
                    // mpop: вырасти с запасом и встать
                    var sc = k < 0.16f ? Mathf.Lerp(0.5f, 1.12f, k / 0.16f) : k < 0.28f ? Mathf.Lerp(1.12f, 1f, (k - 0.16f) / 0.12f) : 1f;
                    body.localScale = new Vector3(sc, sc, 1);
                }
                else if (k < 0.4f)
                {
                    var sc = k < 0.14f ? Mathf.Lerp(0.7f, 1f, k / 0.14f) : 1f;
                    body.localScale = new Vector3(sc, sc, 1);
                }
                else
                {
                    // mgone: карта темнеет, уменьшается и падает вбок
                    var q = (k - 0.4f) / 0.6f;
                    var sc = Mathf.Lerp(1f, 0.72f, q);
                    body.localScale = new Vector3(sc, sc, 1);
                    body.anchoredPosition = home + new Vector2(0, -46 * q);
                    body.localRotation = Quaternion.Euler(0, 0, -7 * q);
                    bodyFade.alpha = 1 - 0.6f * q;
                }
                yield return null;
            }
            if (box) Object.Destroy(box);
        }

        static Sprite rays;

        /// <summary>Лучи за находкой (.mrays): расходящиеся полосы, плотные в середине и тающие к краю.</summary>
        static Sprite Rays
        {
            get
            {
                if (rays) return rays;
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                    var r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                    var deg = Mathf.Repeat(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, 22f);
                    // полоса 9° из каждых 22°, со сглаженными краями
                    var edge = deg <= 9f ? Mathf.Min(deg, 9f - deg) : -Mathf.Min(deg - 9f, 22f - deg);
                    var band = Mathf.Clamp01(edge * r * 2.2f + 0.5f);
                    var mask = Mathf.Clamp01((0.96f - r) / 0.68f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * 0.5f * band * mask));
                }
                tex.SetPixels32(px);
                tex.Apply();
                rays = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
                return rays;
            }
        }

        /// <summary>На время s секунд экран не принимает касаний (переход после крупного показа карты).</summary>
        public static void Block(float s)
        {
            if (!Boot.Instance || s <= 0) return;
            var img = Ui.Img("guard", Boot.Instance.Top, null, new Color(0, 0, 0, 0));
            img.rectTransform.Fill();
            img.raycastTarget = true;
            Object.Destroy(img.gameObject, s);
        }

        static IEnumerator Fade(GameObject go, float life)
        {
            var cg = Ui.Cg(go);
            var key = go.GetInstanceID();
            cg.blocksRaycasts = false;
            // toast в style.css: за первые 12% от 1,5 с проявляется и поднимается на 10 точек
            var rt = (RectTransform)go.transform;
            var home = rt.anchoredPosition;
            for (float t = 0; t < 0.18f && go; t += Time.deltaTime)
            {
                var k = Anim.Ease(t / 0.18f);
                cg.alpha = k;
                rt.anchoredPosition = home + new Vector2(0, -10 * (1 - k));
                yield return null;
            }
            if (go) { cg.alpha = 1; rt.anchoredPosition = home; }
            yield return new WaitForSeconds(Mathf.Max(0.3f, life - 0.48f));
            for (float t = 0; t < 0.3f && go; t += Time.deltaTime) { cg.alpha = 1 - t / 0.3f; yield return null; }
            if (go) UnityEngine.Object.Destroy(go);
            replaced.Remove(key);
        }

        /// <summary>Сообщения, которые накопила логика забега (талисманы, покупки, новые друзья).</summary>
        public static void Flush(RunGame g)
        {
            foreach (var n in g.Notes) Toast(n);
            g.Notes.Clear();
        }

        /// <summary>Что изменилось у героя вне боя: число здоровья и монет у портрета (showGain).</summary>
        public static void Gain(RectTransform bar, int dHp, int dGold)
        {
            if (!bar) return;
            var fx = dHp > 0 || dGold > 0 ? FxOn((RectTransform)bar.parent) : null;
            if (dHp > 0) { Sound.Sfx("heal"); fx.Play("heal", "hero"); }
            if (dHp < 0) Sound.Sfx("hurt");
            var y = 0f;
            if (dHp != 0) { Float(bar, dHp > 0 ? "+" + dHp : "−" + (-dHp), dHp > 0 ? (Color)new Color32(0x8D, 0xFF, 0x9A, 0xFF) : new Color32(0xFF, 0x62, 0x50, 0xFF), y, dHp > 0 ? 34 : 24); y += 30; }
            if (dGold == 0) return;
            // монеты — следом за здоровьем, чтобы числа не легли одно на другое
            var gy = y;
            Boot.Instance.StartCoroutine(Later(dHp != 0 ? (Settings.Fast ? 0.32f : 0.64f) : 0, () =>
            {
                if (!bar) return;
                if (dGold > 0) fx.Play("gold", "hero");   // звон монет звучит в самом эффекте
                Float(bar, dGold > 0 ? RunGame.Coins(dGold) : "−" + (-dGold), new Color32(0xFF, 0xB8, 0x45, 0xFF), gy, 24);
            }));
        }

        static IEnumerator Later(float s, Action a)
        {
            if (s > 0) yield return new WaitForSeconds(s);
            a();
        }

        /// <summary>Слой эффектов поверх экрана вне боя (лечение, монеты, находки): цель hero — портрет на панели героя.</summary>
        public static FxPlayer FxOn(RectTransform root)
        {
            var have = root.GetComponentInChildren<FxPlayer>();
            if (have) { have.transform.SetAsLastSibling(); return have; }
            var layer = Ui.Node("fx", root);
            layer.Fill();
            var fx = FxPlayer.On(layer);
            FxPlayer.Warm("heal", "gold", "heart");
            if (root.Find("herobar/face") is RectTransform face) fx.Targets["hero"] = face;
            return fx;
        }

        // Вне боя число героя всплывает правее его имени, над полоской здоровья (.float.hf, floatlow в style.css)
        static void Float(RectTransform bar, string text, Color color, float dy, int size)
        {
            var t = Ui.Label("float", bar, text, size, color, TextAnchor.MiddleCenter, true).Outline(Ui.Ink, 2f);
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.rectTransform.Box(100, -4 - dy, 200, 36);
            Boot.Instance.StartCoroutine(Rise(t));
        }

        static IEnumerator Rise(Text t)
        {
            var rt = t.rectTransform;
            var from = rt.anchoredPosition;
            for (float k = 0; k < 1.2f && t; k += Time.deltaTime)
            {
                rt.anchoredPosition = from + new Vector2(0, 30 * Mathf.Min(1, k / 0.8f));
                var c = t.color; c.a = k < 0.8f ? 1 : 1 - (k - 0.8f) / 0.4f; t.color = c;
                yield return null;
            }
            if (t) UnityEngine.Object.Destroy(t.gameObject);
        }
    }

    /// <summary>Тёмное окно поверх экрана (showOverlay): список талисманов, выбор карты, колода.</summary>
    public static class Overlay
    {
        public static GameObject Open(out RectTransform root)
        {
            // окно поверх экрана сплошное (#overlay #080a12, v141): надписи экрана под ним не проступают
            // окно проявляется за 0.2 с (#overlay.show: fadein); перерисовка уже открытого окна не мигает
            var top = Boot.Instance.Top;
            var redraw = false;
            for (var i = 0; i < top.childCount && !redraw; i++) redraw = top.GetChild(i).name == "overlay";
            var shade = Ui.Img("overlay", top, null, new Color32(0x08, 0x0A, 0x12, 0xFF));
            shade.raycastTarget = true;
            if (!redraw) RiseIn.On(shade, 0.2f).From = 0;
            // подложка шире безопасной зоны: закрывает и вырез камеры
            shade.rectTransform.Fill();
            shade.rectTransform.offsetMin = new Vector2(-400, -400);
            shade.rectTransform.offsetMax = new Vector2(400, 400);
            root = Ui.Node("inner", shade.transform).Fill();
            root.offsetMin = new Vector2(400, 400);
            root.offsetMax = new Vector2(-400, -400);
            return shade.gameObject;
        }
    }

    /// <summary>«Закрыть» окна-списка (position: sticky; bottom 14 в веб-версии): на 34 ниже последней строки (поле списка 20
    /// и отступ кнопки 14), но не ниже своего места у нижнего края, куда её поставили при создании.</summary>
    public sealed class StickyClose : MonoBehaviour
    {
        public RectTransform Last;
        float floor = float.NaN;
        readonly Vector3[] c = new Vector3[4];

        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            if (!Last || !parent) return;
            if (float.IsNaN(floor)) floor = rt.anchoredPosition.y;   // центр кнопки над нижним краем слоя
            Last.GetWorldCorners(c);
            var bottom = parent.InverseTransformPoint(c[0]).y - parent.rect.yMin;   // низ последней строки над нижним краем
            var y = Mathf.Max(floor, bottom - 34 - rt.sizeDelta.y / 2);
            if (Mathf.Abs(rt.anchoredPosition.y - y) > 0.01f) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }
    }
}
