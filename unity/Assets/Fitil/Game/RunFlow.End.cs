// Награда за бой, трофей босса и финалы забега (goReward, goBossRelic, goVictory, endRun в game.js).
using System;
using System.Collections.Generic;
using Fitil.Core;
using Fitil.Platform;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Fitil.Game
{
    public sealed partial class RunFlow
    {
        // ================= награда =================
        void Reward(string tier)
        {
            var hp0 = Run.Hp;
            var gold0 = Run.Gold;
            var rw = G.MakeReward(tier);
            Save(new Pending { T = "reward", Reward = rw });
            if (tier != "boss") { Sound.Sfx("win"); Sound.Music(MapTrack); }
            var p = RenderReward(rw);
            Hud.Gain(p.Bar, Run.Hp - hp0, Run.Gold - gold0);
            Hud.Flush(G);
        }

        Page RenderReward(Reward rw)
        {
            var p = Open();
            Hud.ToastTop = 512;
            Bars(p);
            var col = Ui.Node("reward", p.Root).Box(0, 70, 400, 686);   // лента на 70, как .ribbon в веб-версии
            // места как в вебе: лента 70, .loot 141.7 (38), .pickhint 199.7 (27), карты 238.7, «Пропустить» 443.9.
            // Было через 13 везде: подсказка на 4 выше веба, кнопка на 3
            col.Column(0, TextAnchor.UpperCenter);
            col.SetAsFirstSibling();   // лента уходит под верхнюю панель, как в веб-версии
            Ui.Ribbon(col, rw.Boss ? Loc.Tr("Босс повержен!") : Loc.Tr("Победа!"));   // 70..130
            Spacer(col, 11.7f);
            var loot = Ui.Node("loot", col);
            loot.Line(6, TextAnchor.MiddleCenter, 10, 16, 3, 3);
            var lootBg = Ui.Bordered("bg", loot, new Color32(0x1A, 0x1E, 0x30, 0xFF), new Color32(0x8A, 0x70, 0x40, 0xFF), 18);
            lootBg.rectTransform.Fill();
            lootBg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var coin = Ui.Img("coin", loot, "i/coin");
            coin.preserveAspect = true;
            coin.Pref(30, 30);
            Ui.Label("n", loot, RunGame.Coins(rw.Gold) + (rw.Healed > 0 ? " · +" + rw.Healed + " HP" : ""), 22, Ui.GoldHi, TextAnchor.MiddleLeft).Shadow(1.5f).Pref(-1, 32);

            // .pickhint 18px: рамка 27 на 199.7; на кадрах буквы стояли на 2 выше веба при рамке на 197.2, теперь рамка на 199.2
            Spacer(col, 19.5f);
            var hint = Ui.Label("hint", col, Loc.Tr("Возьми одну карту в колоду"), 18, Ui.Paper, TextAnchor.MiddleCenter, true).HintHalo();   // .pickhint: та же мягкая тень, что у подсказки карты
            hint.Pref(380, 27);
            Spacer(col, 8.5f);   // карты на 238.7 (ряд начинается на 4 выше карты)

            var n = rw.Ids.Count;
            var w = n >= 4 ? 92f : 118f;
            var gap = n >= 4 ? 6f : 12f;
            var row = Ui.Node("cards", col);
            row.Pref(400, w * CardView.Ratio + 8);
            var x0 = 200 - (n * w + (n - 1) * gap) / 2;
            for (var i = 0; i < n; i++)
            {
                var id = rw.Ids[i];
                var v = CardView.Make(row, new CardInst { Id = id }, defs, null, w);
                var rt = v.Rect;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(x0 + w / 2 + i * (w + gap), -(4 + w * CardView.Ratio / 2));
                RiseIn.On(rt, 0.4f, i * 0.12f);   // .card.reward: rise .4s, карты идут через 120 мс
                var catcher = v.gameObject.AddComponent<Image>();
                catcher.color = new Color(0, 0, 0, 0);
                var b = v.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { Sound.Sfx("card"); Hud.FlyToDeck(rt); G.TakeCard(id); Hud.Flush(G); Next(); });
            }
            // .reward-cards: поле 40 под картами; «Пропустить» — .btn.ghost по ширине подписи (поля 22), а не 151 на всех языках
            Spacer(col, 36);
            Ui.Push(col, Loc.Tr("Пропустить"), Next, true, 20, 151, 50).FitWidth(44, 80, 260);
            return p;
        }

        // ================= трофей босса =================
        void BossRelic(List<string> saved = null)
        {
            var opts = saved ?? G.BossRelicOptions();
            if (saved == null) { Sound.Sfx("win"); Sound.Music(MapTrack); }
            if (opts.Count == 0) { Reward("boss"); return; }
            Save(new Pending { T = "bossrelic", Opts = opts });
            foreach (var r in opts) Progress.Codex("r", r);
            var p = Open();
            Hud.ToastTop = 512;
            Bars(p);
            var col = Ui.Node("trophy", p.Root).Box(0, 69, 400, 690);   // лента на 70, как в веб-версии
            col.Column(9, TextAnchor.UpperCenter);
            col.SetAsFirstSibling();
            Ui.Ribbon(col, Loc.Tr("Трофей босса"));
            Ui.Label("hint", col, Loc.Tr("Выбери один талисман"), 18, Ui.Paper, TextAnchor.MiddleCenter, true).Shadow(2f, 1f).Pref(380, 38);
            foreach (var id in opts)
            {
                var r = defs.Relics[id];
                var rowBtn = Ui.Node("relic", col);
                // плитка с окошком для значка (.brelic): та же картинка и масштаб, что у услуг лавки
                rowBtn.Line(10, TextAnchor.MiddleLeft, 20, 14, 4, 4);
                rowBtn.Pref(356, -1, 68);
                RiseIn.On(rowBtn, 0.4f, opts.IndexOf(id) * 0.12f);   // .brelic: rise .4s, плитки идут через 120 мс
                var frame = Ui.Frame(rowBtn, "ui2/row2", 0.41f, 7.4f, 12.3f, 4.9f, 7f);
                Glow.RowLamp(rowBtn, opts.IndexOf(id) + 1);   // v109: бирюзовый фонарик слева дышит (.brelic::before)
                frame.raycastTarget = true;
                var slot = Ui.Node("slot", rowBtn);
                slot.Pref(54, 42);
                var ic = Ui.Img("icon", slot, "r2/" + id);
                ic.preserveAspect = true;
                ic.rectTransform.Fill();
                ic.rectTransform.offsetMin = new Vector2(5, 0);
                ic.rectTransform.offsetMax = new Vector2(-5, 0);
                var text = Ui.Node("text", rowBtn);
                text.Column(0, TextAnchor.MiddleLeft);
                text.Pref(248);
                Ui.Label("name", text, r.Name, 19, Ui.GoldHi, TextAnchor.MiddleLeft, true).Shadow(1f).Pref(248);
                var d = Ui.Label("desc", text, r.Desc, 15, new Color(0.95f, 0.92f, 0.85f, 0.9f), TextAnchor.UpperLeft).Shadow(1f);
                d.LineHeight(1.15f);   // .brelic small: строки 17.25 (было 15.7)
                d.Pref(248);
                var b = rowBtn.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = frame;
                b.onClick.AddListener(() =>
                {
                    G.AddRelic(id);   // звук и крупный показ талисмана — в RunFlow.ShowRelic
                    Hud.Flush(G);
                    Reward("boss");
                });
            }
            Spacer(col, 0);
            var skip = Ui.Push(col, Loc.Tr("Не брать"), () => Reward("boss"), true, 20, 125, 50);
            var skipT = skip.GetComponentInChildren<Text>();
            if (skipT) skip.GetComponent<LayoutElement>().preferredWidth = Mathf.Clamp(skipT.preferredWidth + 42, 125, 300);
        }

        // ================= финалы =================
        /// <summary>Книга финала: картинка, заголовок, рассказ и строка итогов; под ней кнопка в главное меню.</summary>
        Page Book(string pic, string ribbon, string title, string story, string stats, bool dim, Dictionary<string, object> rec)
        {
            tourRec = rec;
            var p = Open();
            Boot.Instance.Corner("end");
            if (dim) Night(p);
            var col = Ui.Node("end", p.Root).Box(0, ribbon != null ? 40 : 81, 400, 800);   // книга на 144 с лентой и на 128 без неё, как в веб-версии
            col.Column(10, TextAnchor.UpperCenter);
            if (ribbon != null) Ui.Ribbon(col, ribbon);
            // под лентой книга ближе: в веб-версии от ленты до книги 46, без ленты книга на 128. После того как заголовок
            // и рассказ получили веб-строки (c71), рамка, картинка и итоги стояли на 6–8 выше веб-версии, а кнопки на месте
            Spacer(col, ribbon != null ? 24 : 37);
            var page = Ui.Node("page", col);
            page.Column(9, TextAnchor.UpperCenter, 27, 27, 14, 17);
            page.Pref(372);
            Ui.Frame(page, "ui2/parch", 0.47f, 4.7f, 35.7f, 4.7f, 8.5f);
            Glow.ParchLamp(page);   // v109: фонарь над пергаментом дышит тёплым светом
            // .page h1: text-wrap balance, строки 31.5; рассказ .page p: 17px, строки 21.25. Раньше заголовок был на 12.5 выше
            // (свой зазор шрифта), а рассказ на 2.6 за строку теснее, и одно почти гасило другое
            Ui.Label("title", page, title, 30, new Color32(0x5A, 0x2A, 0x26, 0xFF), TextAnchor.MiddleCenter, true).Outline(new Color32(0x5A, 0x2A, 0x26, 0xB0), 0.45f).Balance(250).Lines(1.05f, 250);
            BookPic(page, pic, 220, dim);
            Ui.Label("story", page, story, 17, Ui.Ink, TextAnchor.UpperLeft).Lines(1.25f, 318);
            var st = Ui.Label("stats", page, stats, 15, new Color32(0x5A, 0x2A, 0x26, 0xFF));
            st.Pref(318);
            // строка итогов переносится между частями, а точка-разделитель в конце строки не висит (tidyStats в веб-версии)
            var parts = stats.Split(new[] { " · " }, StringSplitOptions.None);
            if (parts.Length > 1 && st.preferredWidth > 318)
            {
                var best = stats; var bestDiff = float.MaxValue;
                for (var i = 1; i < parts.Length; i++)
                {
                    var a = string.Join(" · ", parts, 0, i); var b = string.Join(" · ", parts, i, parts.Length - i);
                    st.text = a; var wa = st.preferredWidth;
                    st.text = b; var wb = st.preferredWidth;
                    if (wa <= 318 && wb <= 318 && Mathf.Abs(wa - wb) < bestDiff) { bestDiff = Mathf.Abs(wa - wb); best = a + "\n" + b; }
                }
                st.text = best;
            }
            Spacer(col, 7);
            // большая кнопка и маленькая «Главное меню» шириной по подписи (.btn: поля 44, у .ghost 20), а не одной ширины на всех языках
            if (rec != null) Ui.Push(col, Loc.Tr("Итоги забега"), () => Summary(rec), false, 30, 268, 68).FitWidth(88, 200, 360);
            var home = Ui.Push(col, Loc.Tr("Главное меню"), () => { Close(); Boot.Instance.ShowTitle(); }, rec != null, rec != null ? 17 : 24, rec != null ? 152 : 240, rec != null ? 40 : 60);
            if (rec != null) home.FitWidth(40, 110, 300);
            return p;
        }

        /// <summary>Синие сумерки за книгой на экранах поражения (#bg::after в веб-версии).</summary>
        static void Night(Page p) => Ui.Img("night", p.Back, null, new Color32(8, 10, 30, 175)).rectTransform.Fill();

        public string DiffName => G.Diff.Name;

        void Victory()
        {
            var fin = Run.Final;
            var pic = fin == null ? "story_win" : fin.StartsWith("dk_") ? "ending_darkhero" : "ending_" + fin;
            if (!Ui.Art("pic/" + pic)) pic = "story_win";
            var saved = Run.FinalDark ?? Run.Forgiven;
            var story = defs.StoryHero("winText", Run.Cls) ?? defs.StoryStr("winText") ?? "";
            if (saved != null)
            {
                var dark = G.Lore.Dark(saved);
                var s = Json.Str(Json.Get(dark, "saved"));
                if (!string.IsNullOrEmpty(s)) story += " " + Loc.Tr(s);
            }
            var stats = string.Join(" · ", new[] { DiffName, Loc.Tr("Побед: {n}", ("n", Run.Fights)), Loc.Tr("Карт в колоде: {n}", ("n", Run.Deck.Count)), Loc.Tr("Талисманов: {n}", ("n", Run.Relics.Count)) });
            ClearSave(defs);
            ended = true;
            var rec = Progress.Victory(G, defs.MaxSteps);
            Sound.Music("title");
            Sound.Sfx("victory");
            var page = Book(pic, defs.StoryStr("winRibbon"), defs.StoryStr("winTitle"), story, stats, false, rec);
            // праздник: хлопушки у ленты и звёзды над книгой, когда экран уже проявился
            FxPlayer.Warm("fanfare");
            Delay(0.52f, () => { if (page.Root) Hud.FxOn(page.Root).Play("fanfare", null); });
        }

        /// <summary>Поражение: можно начать бой заново или вернуться на развилку перед ним (за рекламу,
        /// с «Без рекламы» сразу), или закончить забег.</summary>
        void Defeat(string enemy, string tier)
        {
            if (snapFight == null) { EndRun(); return; }
            lastFoe = enemy;
            Save(new Pending { T = "defeat", Enemy = enemy, Tier = tier, Fight = snapFight });
            Sound.Music(null);
            Sound.Sfx("defeat");
            var p = Open();
            Boot.Instance.Corner("end");
            Night(p);
            var col = Ui.Node("end", p.Root).Box(0, 104, 400, 750);
            col.Column(10, TextAnchor.UpperCenter);
            var page = Ui.Node("page", col);
            page.Column(9, TextAnchor.UpperCenter, 27, 27, 14, 17);
            page.Pref(372);
            Ui.Frame(page, "ui2/parch", 0.47f, 4.7f, 35.7f, 4.7f, 8.5f);
            Glow.ParchLamp(page);   // v109: фонарь над пергаментом дышит тёплым светом
            var title = Ui.Label("title", page, Loc.Tr("Тени настигли"), 30, new Color32(0x5A, 0x2A, 0x26, 0xFF), TextAnchor.MiddleCenter, true).Outline(new Color32(0x5A, 0x2A, 0x26, 0xB0), 0.45f).Balance(250);
            // строка заголовка в веб-версии 31.5 (30px × 1.05): у шрифта своя высота строки больше; в две строки (pt) было 6 короче
            title.Lines(1.05f, 250);
            BookPic(page, "story_lose", 170, true);
            Ui.Label("story", page, Loc.Tr("Но письмо ещё можно спасти. Попробуй этот бой снова или вернись на развилку перед ним и выбери другой путь."), 17, Ui.Ink, TextAnchor.UpperLeft).Lines(1.25f, 318);   // .page p: строки 21.25
            Spacer(col, 6);   // от книги до первой кнопки 26, как в веб-версии
            var ad = !Store.NoAds;
            var fightSnap = snapFight;
            var stepSnap = snapStep;
            var busy = false;
            void Revive(string snap, bool fight)
            {
                if (busy) return;
                busy = true;
                Store.Ad(Boot.Instance, seen =>
                {
                    busy = false;
                    if (!seen) { Hud.Toast(Store.AdNote ?? Loc.Tr("Реклама не досмотрена")); return; }
                    var r = RunSave.FromSnap(defs, snap);
                    if (r == null) { EndRun(); return; }
                    var prevSt = new Dictionary<string, long>(Run.St);
                    G.Run = r;
                    Progress.KeepSt(r, prevSt);
                    Progress.Revive(r);
                    Sound.Sfx("heal");
                    if (fight) Fight(enemy, tier); else Map();
                    Hud.Toast(Loc.Tr("Ещё одна попытка!"));
                }, Loc.Tr(fight ? "Бой начнётся заново" : "Вернуться на развилку перед боем"));
            }
            // .btn.rv: над названием плашка «Реклама» (.adtag), ниже мелкая подпись
            Button Rv(string name, string small, bool fight, string snap, int size)
            {
                // .btn.rv: столбик — плашка 20 (поле 3), название строкой size × 1.1, на 2 ниже подпись 13px (строка 14.3);
                // поля сверху и снизу 8 у большой и 10 у обычной. Раньше плашка лежала на рамке, а название
                // в коробке 32 ужималось подбором кегля и стояло на 13 выше
                var pad = size >= 24 ? 8f : 10f;
                var lh = size * 1.1f;
                var top = pad + (ad ? 23f : 0f);
                var h = pad * 2 + (ad ? 23f : 0f) + lh + 2 + 14.3f;
                var b = Ui.Push(col, Loc.Tr(name), () => Revive(snap, fight), false, size, 300, h);
                // мелкая подпись обычным шрифтом под названием (.btn.rv small: var(--body) 13px, opacity .85)
                var lbl = b.GetComponentInChildren<Text>();
                var tx = lbl.rectTransform;
                tx.anchorMin = new Vector2(0, 1); tx.anchorMax = new Vector2(1, 1); tx.pivot = new Vector2(0.5f, 0.5f);
                tx.sizeDelta = new Vector2(-16, size * 1.5f);
                tx.anchoredPosition = new Vector2(0, -(top + lh / 2));
                var sm = Ui.Label("small", b.transform, Loc.Tr(small), 13, new Color(1f, 0.957f, 0.839f, 0.85f), TextAnchor.UpperCenter).Shadow(1f);
                sm.raycastTarget = false;
                sm.alignment = TextAnchor.MiddleCenter;
                sm.rectTransform.anchorMin = new Vector2(0, 1);
                sm.rectTransform.anchorMax = new Vector2(1, 1);
                sm.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                sm.rectTransform.sizeDelta = new Vector2(-16, 20);
                sm.rectTransform.anchoredPosition = new Vector2(0, -(top + lh + 2 + 7.15f));
                sm.Fit(10);
                if (!ad) return b;
                var pill = Ui.Bordered("adtag", b.transform, new Color32(0xF3, 0xD2, 0x7C, 0xFF), Ui.Ink, 7, 1.5f);
                pill.raycastTarget = false;
                // значок рекламы 18 (i/ad) и слово, как .adtag в веб-версии; без картинки — прежний «▶»
                var adIco = Ui.Art("i/ad");
                var pl = Ui.Label("t", pill.transform, (adIco ? "" : "▶ ") + Loc.Tr("Реклама"), 12, Ui.Ink, TextAnchor.MiddleLeft);
                var left = adIco ? 24f : 6f;
                pl.rectTransform.Fill();
                pl.rectTransform.offsetMin = new Vector2(left, 0);
                if (adIco)
                {
                    var ai = Ui.Img("ic", pill.transform, adIco, Color.white);
                    ai.preserveAspect = true;
                    ai.raycastTarget = false;
                    ai.rectTransform.anchorMin = ai.rectTransform.anchorMax = ai.rectTransform.pivot = new Vector2(0, 0.5f);
                    ai.rectTransform.sizeDelta = new Vector2(18, 18);
                    ai.rectTransform.anchoredPosition = new Vector2(3, 0);
                }
                var prt = pill.rectTransform;
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1);
                prt.pivot = new Vector2(0.5f, 1);
                prt.sizeDelta = new Vector2(Mathf.Ceil(pl.preferredWidth) + left + 6, 20);
                prt.anchoredPosition = new Vector2(0, -pad);
                return b;
            }
            Rv("Начать бой заново", "с теми же HP и колодой, что перед боем", true, fightSnap, 24);
            if (stepSnap != null) Rv("Вернуться до боя", "снова на развилке перед этим боем", false, stepSnap, 20);
            Ui.Push(col, Loc.Tr("Закончить забег"), EndRun, true, 17, 169, 40).FitWidth(40, 120, 300);
        }

        /// <summary>Конец забега без второй попытки: книга поражения.</summary>
        void EndRun()
        {
            snapFight = null;
            snapStep = null;
            ClearSave(defs);
            ended = true;
            var rec = Progress.Loss(G, lastFoe, defs.MaxSteps);
            Sound.Music(null);
            Sound.Sfx("defeat");
            var story = defs.StoryHero("loseText", Run.Cls) ?? defs.StoryStr("loseText") ?? "";
            var stats = string.Join(" · ", new[] { DiffName, Loc.Tr("Уровень") + " " + Loc.Tr("{a} из {b}", ("a", Run.Step + 1), ("b", defs.MaxSteps)), Loc.Tr("Побед: {n}", ("n", Run.Fights)) });
            Book("story_lose", null, defs.StoryStr("loseTitle"), story, stats, true, rec);
        }

        /// <summary>Итоги забега (goSummary): карточка итогов, «Новый забег» и «Главное меню».</summary>
        void Summary(Dictionary<string, object> rec)
        {
            var p = Open();
            Boot.Instance.Corner("end");
            var col = Ui.Node("summary", p.Root).Box(0, 44, 400, 800);
            col.Column(0, TextAnchor.UpperCenter);
            Ui.Ribbon(col, Loc.Tr("Итоги забега"));
            Ui.Node("gap", col).Pref(400, 12);
            Progress.SummaryCard(col, rec, defs);
            // кнопки одна под другой: большая «Новый забег» и малая «Главное меню» (.endbtns): .sumcard margin-bottom 18,
            // между кнопками gap 10 (было 12 и 12: кнопки стояли на 5 выше веба)
            Ui.Node("gap", col).Pref(400, 18);
            Ui.Push(col, Loc.Tr("Новый забег"), () => { Close(); Boot.Instance.ShowHeroes(); }, false, 30, 265, 68).FitWidth(88, 200, 360);
            Ui.Node("gap", col).Pref(400, 10);
            Ui.Push(col, Loc.Tr("Главное меню"), () => { Close(); Boot.Instance.ShowTitle(); }, true, 17, 152, 40).FitWidth(40, 110, 300);
        }

        // .book-art (skin): кайма 2 #3a2616 со скруглением 4, снаружи кольцо 1 #b98a4a и тень 0 2px 5px .35; картинка 314
        // в каймe (object-fit: cover). Картинка не приглушается: класс dim в вебе только у запасного рисунка героя
        // (bookArt даёт .book-art.pic без него). Было: картинка 318 без каймы и темнее веба в 1,6 раза
        static void BookPic(RectTransform page, string pic, float h, bool dim)
        {
            var art = Ui.Node("art", page);
            art.Pref(318, h);
            var band = 5 * 1.25f;
            var shade = Ui.Img("shade", art, Ui.Soft, new Color(0, 0, 0, 0.35f));
            shade.raycastTarget = false;
            shade.type = Image.Type.Sliced;
            shade.pixelsPerUnitMultiplier = 16f / band;
            shade.rectTransform.Fill();
            shade.rectTransform.offsetMin = new Vector2(-band * 0.707f, -band * 0.707f - 2);
            shade.rectTransform.offsetMax = new Vector2(band * 0.707f, band * 0.707f - 2);
            var ring = Ui.Round("ring", art, new Color32(0xB9, 0x8A, 0x4A, 0xFF)).Radius(5);
            ring.rectTransform.Fill();
            ring.rectTransform.offsetMin = new Vector2(-1, -1);
            ring.rectTransform.offsetMax = new Vector2(1, 1);
            Ui.Round("edge", art, new Color32(0x3A, 0x26, 0x16, 0xFF)).Radius(4).rectTransform.Fill();
            var clip = Ui.Node("clip", art).Fill();
            clip.offsetMin = new Vector2(2, 2);
            clip.offsetMax = new Vector2(-2, -2);
            clip.gameObject.AddComponent<RectMask2D>();
            var img = Ui.Img("pic", clip, "pic/" + pic);
            img.rectTransform.Fill();
            if (img.sprite)
            {
                var fit = img.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = (float)img.sprite.texture.width / img.sprite.texture.height;
            }
            else img.color = dim ? new Color32(0x14, 0x1B, 0x2C, 0xFF) : (Color)new Color32(0x1C, 0x27, 0x40, 0xFF);
        }
    }
}
