// Выбор героя и сложности перед забегом (goClassSelect в game.js): восемь героев плиткой, выбранный герой
// в полный рост с HP, монетами, стилем игры и историей, его особенность (талисман), его карты, сложность
// стрелками и точками. Платный герой без покупки открывается здесь же или в магазине.
using System;
using System.Linq;
using Fitil.Core;
using Fitil.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public sealed class HeroSelect : MonoBehaviour
    {
        RectTransform root, back, info, bottom;
        GameData data;
        Defs defs;
        Action<string, int> go;
        Action cancel;
        string current;
        int diff;
        RectTransform grid;
        float diffDown;   // рамка сложности ниже (или выше) места 646 на столько, как в раскладке веб-версии
        bool tight;       // #screen[data-tight]: строки 1.06 и отступы 3, когда рамка сложности иначе наезжает на кнопки

        public static HeroSelect Show(GameData data, Defs defs, string cls, int diff, Action<string, int> go, Action cancel)
        {
            var o = new GameObject("HeroSelect");
            o.transform.SetParent(Boot.Instance.transform, false);
            var s = o.AddComponent<HeroSelect>();
            s.data = data;
            s.defs = defs;
            s.go = go;
            s.cancel = cancel;
            s.diff = Mathf.Clamp(diff, 0, data.Difficulties.Count - 1);
            s.Build(data.Classes.ContainsKey(cls ?? "") ? cls : "lamp");
            return s;
        }

        void OnEnable() => Store.Changed += Refresh;
        void OnDisable() => Store.Changed -= Refresh;

        // герой открылся (покупка здесь, в магазине или дошла отложенная): замок снять, кнопка «В путь»
        void Refresh()
        {
            if (this && root && current != null) Pick(current);
        }

        void OnDestroy()
        {
            if (root) Destroy(root.gameObject);
            if (back) Destroy(back.gameObject);
        }

        void Build(string first)
        {
            back = Ui.Node("heroes back", Boot.Instance.Back).Fill();
            Boot.Background(back, "bg/bg_title");
            var dim = Ui.Img("dim", back, null, new Color(0.04f, 0.05f, 0.1f, 0.6f));
            dim.rectTransform.Fill();

            root = Ui.Node("heroes", Boot.Instance.Safe).Fill();
            var title = Ui.Label("title", root, Loc.Tr("Кто понесёт письмо?"), 28, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleCenter, true)
                .Halo(0, 3, 0, Ui.WebInk).Halo(0, 0, 18, new Color(1f, 170 / 255f, 90 / 255f, 0.7f));   // .clshead h2: тень чернилами вниз на 3 и тёплое свечение 18px
            title.rectTransform.Box(0, 8, 400, 36);   // буквы на 17..35, как у веба (h2 5..47); было на 2 ниже
            var sub = Ui.Label("sub", root, Loc.Tr("У каждого героя свой путь к победе"), 15, new Color(1f, 0.957f, 0.839f, 0.9f)).Halo(0, 2, 3, Color.black);   // .clshead p: 0 2px 3px #000
            sub.rectTransform.Box(0, 48.5f, 400, 20);   // .clshead p 51..68: буквы на 54..63; было на 4,5 выше

            // размеры и места — как у .clsrow, .clsinfo, .clsrelic, .clscards, .diffbox и .clsbtns в веб-версии
            grid = Ui.Node("grid", root).Box(11, 78, 378, 205);   // .clsrow 78: плитки с каймой внутри (было 75 под кайму снаружи)
            info = Ui.Node("info", root).Box(14, 282, 372, 358);
            bottom = Ui.Node("bottom", root).Box(0, 860 - 214, 400, 214, 0);   // сложность и кнопки — у нижнего края
            // .clshead: rise .4s, .clsinfo: rise .3s
            RiseIn.On(title, 0.4f);
            RiseIn.On(sub, 0.4f);
            RiseIn.On(info, 0.3f);
            Pick(first);
        }

        void Tiles()
        {
            Ui.Clear(grid);
            var i = 0;
            foreach (var kv in data.Classes)
            {
                var h = kv.Value;
                var owned = Store.HeroOwned(data, h.Id);
                var on = h.Id == current;
                var tile = Ui.Hit("hero " + h.Id, grid, () => { Sound.Sfx("click"); Pick(h.Id); });
                var rt = (RectTransform)tile.transform;
                // .clscard: тёмно-лиловая плитка с тонкой светлой кромкой; выбранная приподнята, кромка золотая, вокруг свет
                rt.Box((i % 4) * 96, (i / 4) * 103 - (on ? 3 : 0), 90, 97);
                if (on)
                {
                    var halo = Ui.Img("halo", rt, Ui.Soft, new Color(1f, 0.78f, 0.43f, 0.55f));
                    halo.raycastTarget = false;
                    halo.type = Image.Type.Sliced;
                    halo.rectTransform.Fill();
                    halo.rectTransform.offsetMin = new Vector2(-12, -12);
                    halo.rectTransform.offsetMax = new Vector2(12, 12);
                }
                // .clscard: тень 0 4px 8px rgba(0,0,0,.45) (у выбранной 0 6px 10px .5), кайма 2 чернилами внутри плитки,
                // под ней кольцо 2 (inset box-shadow) #5a5070, у выбранной --gold-hi, фон #2b2440 → #171320.
                // Было: кайма Outline снаружи плитки, светлое кольцо у самого края и ровный фон
                var sb = (on ? 10 : 8) * 1.25f;
                var shade = Ui.Img("shade", rt, Ui.Soft, new Color(0, 0, 0, on ? 0.5f : 0.45f));
                shade.raycastTarget = false;
                shade.type = Image.Type.Sliced;
                shade.pixelsPerUnitMultiplier = 16f / sb;
                shade.rectTransform.Fill();
                shade.rectTransform.offsetMin = new Vector2(-sb * 0.707f, -sb * 0.707f - (on ? 6 : 4));
                shade.rectTransform.offsetMax = new Vector2(sb * 0.707f, sb * 0.707f - (on ? 6 : 4));
                Ui.Round("edge", rt, Ui.WebInk).Radius(8).rectTransform.Fill();
                var ring = Ui.Round("ring", rt, on ? (Color)new Color32(0xF3, 0xD2, 0x7C, 0xFF) : new Color32(0x5A, 0x50, 0x70, 0xFF)).Radius(6);
                ring.rectTransform.Fill();
                ring.rectTransform.offsetMin = new Vector2(2, 2);
                ring.rectTransform.offsetMax = new Vector2(-2, -2);
                var plate = Ui.Round("plate", rt, Color.white).Radius(4);
                VGrad.On(plate, new[] { 0f, 1f }, new Color32(0x2B, 0x24, 0x40, 0xFF), new Color32(0x17, 0x13, 0x20, 0xFF));
                plate.rectTransform.Fill();
                plate.rectTransform.offsetMin = new Vector2(4, 4);
                plate.rectTransform.offsetMax = new Vector2(-4, -4);
                // портрет на цветном фоне героя (.clscard .cp): 78×60 с каймой 2 чернилами, место под рисунок 74×56;
                // у Ивы (класс .lamp) в вебе ещё поля 2 и 6 из правила .lamp верхней панели — рисунок 62×52 (было 78×58 у всех)
                var cp = Ui.Round("cp", rt, Ui.WebInk).Radius(6);
                cp.rectTransform.Box(6, 6, 78, 60);
                var face = Ui.Portrait("face", cp.transform, h.Id, 74, 56).Radius(4);
                face.rectTransform.Box(2, 2, 74, 56);
                var fi = face.transform.Find("face") is Transform ft ? ft.GetComponent<Image>() : null;
                if (fi && h.Id == "lamp")
                {
                    var art = Ui.Node("art", face.transform).Box(6, 2, 62, 52);
                    art.gameObject.AddComponent<RectMask2D>();
                    fi.transform.SetParent(art, false);
                    fi.rectTransform.At(new Vector2(0.5f, 1), new Vector2(0, -31), new Vector2(62, 62));
                }
                // невыбранный герой приглушён, закрытый почти серый; цветной фон остаётся (.clscard .cp svg: grayscale и brightness)
                // закрытый герой серый и выбранным: правило .clscard.locked стоит в css после .clscard.on (имя тоже #a89cbc)
                if ((!on || !owned) && fi)
                {
                    fi.sprite = Ui.Gray(fi.sprite, owned ? 0.55f : 0.9f);
                    var br = owned ? 0.8f : 0.55f;
                    fi.color = new Color(br, br, br, 1);
                }
                if (!owned)
                {
                    var lockIc = Ui.Img("lock", rt, "i/lock");
                    lockIc.preserveAspect = true;
                    lockIc.rectTransform.Box(54, 36, 26, 26);   // .lockico: right 2, bottom 2 в .cp
                }
                var name = Ui.Label("name", rt, h.Name, 16, !owned ? (Color)new Color32(0xA8, 0x9C, 0xBC, 0xFF) : on ? Ui.GoldHi : (Color)new Color32(0xD8, 0xD0, 0xE4, 0xFF), TextAnchor.MiddleCenter, true).Shadow().Fit(9);
                name.rectTransform.Box(6, 68, 78, 24);   // .clscard b: 78 шириной под портретом
                i++;
            }
        }

        void Pick(string id)
        {
            var swap = current != null && current != id;
            current = id;
            Tiles();
            Ui.Clear(info);
            Ui.Clear(bottom);
            var h = data.Classes[id];
            var owned = Store.HeroOwned(data, id);
            var d = data.Difficulties[diff];

            // рамка с героем слева и рассказом о нём справа (.clsinfo 372×180)
            var card = Ui.Round("card", info, new Color32(0x24, 0x1E, 0x36, 0xF5));
            card.rectTransform.Box(0, 0, 372, 180);
            card.Dark();
            // .clsbig 128×160: кайма 2 чернилами, внутри кольцо 2 --gold (inset box-shadow) поверх фона героя, рисунок
            // в полях 4 (116×148). Было: золотая кайма Outline снаружи и лиловая полоса внутри, рисунок в полях 2
            var big = Ui.Round("big", info, Ui.WebInk).Radius(8);
            big.rectTransform.Box(12, 10, 128, 160);
            var grad = Ui.Round("grad", big.transform, Color.white).Radius(6);
            grad.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            grad.rectTransform.Fill();
            grad.rectTransform.offsetMin = new Vector2(2, 2);
            grad.rectTransform.offsetMax = new Vector2(-2, -2);
            Ui.Img("bg", grad.transform, Ui.HeroBg(id), Color.white).rectTransform.Fill();
            var goldRing = Ui.Rim("gold", big.transform, new Color32(0xD8, 0xA9, 0x4A, 0xFF), 6, 2);
            goldRing.rectTransform.Fill();
            goldRing.rectTransform.offsetMin = new Vector2(2, 2);
            goldRing.rectTransform.offsetMax = new Vector2(-2, -2);
            var body = Ui.Img("body", big.transform, "h/" + id);
            body.preserveAspect = true;
            body.rectTransform.Fill();
            body.rectTransform.offsetMin = new Vector2(6, 6);
            body.rectTransform.offsetMax = new Vector2(-6, -6);
            var name = Ui.Label("name", info, h.Name, 26, Ui.GoldHi, TextAnchor.MiddleLeft, true).Shadow(2f);
            name.rectTransform.Box(152, 8, 208, 30);
            var role = Ui.Label("role", info, h.Role, 15, new Color32(0xE8, 0xDC, 0xC0, 0xFF), TextAnchor.MiddleLeft);
            role.rectTransform.Box(152, 37, 208, 18);
            // HP с поправкой сложности, как в забеге (v157)
            Stat(info, "i/heart", (h.Hp + d.HeroHp) + " HP", 152, 60);
            Stat(info, "i/coin", h.Gold.ToString(), 240, 60);
            // чем силён герой: красная плашка (.clsbuild)
            var tag = Ui.Round("build", info, new Color32(0x8A, 0x2A, 0x24, 0xFF));
            tag.Outline(Ui.Ink, 1f);
            var build = Ui.Label("t", tag.transform, h.Build, 15, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleCenter, true);
            // .clsbuild inline-block: поля 9 и рамка 1.5 с боков, строка 21.5, высота 28. Длинная подпись (de «Flämmchen und
            // Lampenblitze») в веб-версии переносится: плашка во всю ширину 208, высота 50, строки слева. Раньше её ужимал
            // подбор кегля в одну строку, и рассказ, особенность и карты стояли на 22 выше
            var tagTwo = Loc.Lang != "ja" && Loc.Lang != "zh" && h.Build.IndexOf(' ') > 0 && build.preferredWidth > 208 - 21;
            var tw = tagTwo ? 208 : Mathf.Min(208, build.preferredWidth + 21);
            tag.rectTransform.Box(152, 92, tw, tagTwo ? 50 : 28);
            build.rectTransform.Fill();
            if (tagTwo)
            {
                build.alignment = TextAnchor.MiddleLeft;
                build.rectTransform.offsetMin = new Vector2(10.5f, 0);
                build.rectTransform.offsetMax = new Vector2(-10.5f, 0);
                build.LineHeight(1.433f);
                build.verticalOverflow = VerticalWrapMode.Overflow;
            }
            else build.Fit(10);
            var tagExtra = tagTwo ? 22f : 0f;
            var about = Ui.Label("about", info, h.About ?? h.Who ?? "", 15, Ui.Paper, TextAnchor.UpperLeft).Shadow(1f);
            about.rectTransform.Box(152, 124, 208, 50);
            about.Fit(10);

            // особенность героя: его талисман (.clsrelic 372×92)
            RectTransform relicRow = null, ringRt = null;
            Text relicCap = null, relicName = null, relicText = null;
            if (h.Relic != null && defs.Relics.TryGetValue(h.Relic, out var r))
            {
                var row = Ui.Round("relic", info, new Color32(0x14, 0x11, 0x1E, 0xEB));
                relicRow = row.rectTransform;
                row.rectTransform.Box(0, 186, 372, 92);
                row.Dark();
                // значок в круге с золотой каймой (.clsrelic > svg)
                var ring = Ui.Img("ring", row.transform, Ui.Circle, new Color32(0x44, 0x38, 0x54, 0xFF)).Outline(Ui.Gold, 1.2f);
                ring.rectTransform.Box(13, 23, 46, 46);
                ringRt = ring.rectTransform;
                var ic = Ui.Img("ic", ring.transform, "r2/" + h.Relic);
                ic.preserveAspect = true;
                ic.rectTransform.Fill();
                ic.rectTransform.offsetMin = new Vector2(6, 6);
                ic.rectTransform.offsetMax = new Vector2(-6, -6);
                var cap = Ui.Label("cap", row.transform, Loc.Tr("Особенность").ToUpperInvariant(), 12, Ui.GoldHi, TextAnchor.MiddleLeft);
                cap.rectTransform.Box(69, 9, 292, 15);
                var rn = Ui.Label("name", row.transform, r.Name, 17, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleLeft, true).Shadow(1f);
                rn.rectTransform.Box(69, 24, 292, 22);
                var t = Ui.Label("t", row.transform, r.Desc, 15, new Color32(0xD8, 0xD0, 0xE4, 0xFF), TextAnchor.UpperLeft);
                t.rectTransform.Box(69, 46, 290, 40);
                relicCap = cap; relicName = rn; relicText = t;
            }
            // карты героя
            var own = defs.Cards.Values.Where(c => c.Cls == id).ToList();
            // плитка «Карты героя»: кружки первых карт, название, список и стрелка (.clscards)
            var cardsRow = Ui.Round("cards", info, new Color32(0x14, 0x11, 0x1E, 0xEB));
            cardsRow.rectTransform.Box(0, 283, 372, 74);   // .clscards 372×74: список карт в две строки
            cardsRow.Dark();
            var shown = Math.Min(4, own.Count);
            var discs = new System.Collections.Generic.List<RectTransform>();
            for (var i = 0; i < shown; i++)
            {
                var disc = Ui.Img("mini", cardsRow.transform, Ui.Circle, new Color32(0x4A, 0x58, 0x7A, 0xFF)).Outline(Ui.Gold, 1.2f);
                disc.rectTransform.Box(13 + i * 26, 19, 36, 36);
                discs.Add(disc.rectTransform);
                var pic = Ui.CircleArt("pic", disc.transform, Ui.Art("c/" + own[i].Id));
                pic.rectTransform.Fill();
                pic.rectTransform.offsetMin = new Vector2(3, 3);
                pic.rectTransform.offsetMax = new Vector2(-3, -3);
            }
            // текст с x 109 (кружки с наложением -10, отступы 8 и 10), шириной 227; название 26 высотой, список две строки по 1.15
            var tx = shown > 0 ? 13 + (shown - 1) * 26 + 36 + 8 : 13;
            var ct = Ui.Label("title", cardsRow.transform, Loc.Tr("Карты героя"), 17, Ui.GoldHi, TextAnchor.MiddleLeft, true).Shadow(1f);
            ct.rectTransform.Box(tx, 9, 336 - tx, 26);
            var cs = Ui.Label("list", cardsRow.transform, string.Join(", ", own.Select(c => c.Name)), 13, new Color32(0xD8, 0xD0, 0xE4, 0xFF), TextAnchor.UpperLeft);
            cs.rectTransform.Box(tx, 35, 336 - tx, 31);
            cs.LineHeight(1.15f);
            cs.verticalOverflow = VerticalWrapMode.Truncate;
            // стрелка «›» обычным шрифтом 28 (.clscards i), как в веб-версии
            var go2 = Ui.Label("go", cardsRow.transform, "›", 28, Ui.GoldHi, TextAnchor.MiddleCenter);
            go2.rectTransform.Box(340, 21, 26, 31);
            var cardsHit = Ui.Hit("hit", cardsRow.transform, () => { Sound.Sfx("click"); ShowCards(id); });
            ((RectTransform)cardsHit.transform).Fill();

            // Раскладка как в веб-версии, сверху вниз: рамка героя растёт под рассказ (строки 18 с 127, поле 10, не меньше 180),
            // особенность — под описание талисмана (21 + подпись 14.4, название 20.4 и строки 18; одна строка — 73.8),
            // «Карты героя» — 59 при списке в одну строку и 74 в две, между ними по 6, рамка сложности сразу за картами.
            // Если она так наезжает на кнопки (ближе 4), включается плотный вид (data-tight): строки 1.06 и отступы 3.
            // Раньше особенность была всегда 92 с подбором кегля, а сложность стояла на 646: у описания в три строки шрифт
            // мельчал, а при одной строке между картами и сложностью оставалась щель до 33.
            int LinesAt(Text t, float w) => t.LinesAt(w);
            var cjk = Loc.Lang == "ja" || Loc.Lang == "zh";   // строки там режет SolidFit: раскладка прежняя
            var listLines = Mathf.Min(2, LinesAt(cs, 336 - tx));
            var aboutLines = LinesAt(about, 208);
            var relicLines = relicText ? LinesAt(relicText, 290) : 0;
            float InfoH(float lh) => Mathf.Max(180f, 127 + tagExtra + aboutLines * 15 * lh + 10);
            float RelicH(float lh) => relicRow ? 21 + Mathf.Max(46, (12 + 17 + relicLines * 15) * lh) : 0;
            float CardsH(float lh) => 44 + listLines * 13 * lh;   // список 13px строками 1.15: 73.9 и 58.9
            float Bottom(bool t)
            {
                float lh = t ? 1.06f : 1.2f, gap = t ? 3 : 6;
                return 282 + InfoH(lh) + gap + (relicRow ? RelicH(lh) + gap : 0) + CardsH(t ? 1.06f : 1.15f) + gap;
            }
            var btnTop = owned ? 788f : 790f;   // верх кнопок (.clsbtns): «Открыть» ниже на 2
            tight = !cjk && btnTop - (Bottom(false) + 119) < 4;
            var lhT = tight ? 1.06f : 1.2f;
            var gapT = tight ? 3f : 6f;
            float infoH, cardsH, relicH;
            if (cjk)
            {
                infoH = 180; cardsH = 74; relicH = 92; listLines = 2;
                diffDown = 0;
                if (relicText) { relicText.rectTransform.Box(69, 46, 292, 40); relicText.Fit(10); }
            }
            else
            {
                infoH = InfoH(lhT);
                relicH = RelicH(lhT);
                cardsH = CardsH(tight ? 1.06f : 1.15f);
                diffDown = Bottom(tight) - 646;
                about.resizeTextForBestFit = false;
                about.Lines(lhT, 208);   // .clsabout: 15px, строки 18 (плотно 15.9)
                about.alignment = TextAnchor.MiddleLeft;
                about.rectTransform.Box(152, 127 + tagExtra, 208, aboutLines * 15 * lhT);
                if (relicText)
                {
                    // плотно: подпись 12.72 и название 18.02 вместо 14.4 и 20.4 — всё выше на 0.8 и 2.9
                    relicCap.rectTransform.Box(69, tight ? 8.2f : 9, 292, 15);
                    relicName.rectTransform.Box(69, tight ? 21.1f : 24, 292, 22);
                    var th = relicText.Lines(lhT, 290);
                    relicText.alignment = TextAnchor.MiddleLeft;
                    relicText.rectTransform.Box(69, tight ? 42.7f : 46.8f, 290, th);
                    ringRt.Box(13, (relicH - 46) / 2 + 1.5f, 46, 46);   // по середине, поля 12 сверху и 9 снизу
                }
            }
            card.rectTransform.Box(0, 0, 372, infoH);
            if (relicRow) relicRow.Box(0, infoH + gapT, 372, relicH);
            cardsRow.rectTransform.Box(0, infoH + gapT + (relicRow ? relicH + gapT : 0), 372, cardsH);
            foreach (var dr in discs) dr.anchoredPosition = new Vector2(dr.anchoredPosition.x, -(cardsH - 36) / 2);
            go2.rectTransform.Box(340, (cardsH - 31) / 2, 26, 31);
            var listLh = tight ? 1.06f : 1.15f;
            cs.LineHeight(listLh);
            cs.rectTransform.Box(tx, tight ? 34 : 35, 336 - tx, listLines * 13 * listLh + 1);

            Difficulty();
            Buttons(owned);
            if (swap) SwapIn(big.rectTransform);
        }

        /// <summary>Сменили героя (heroswap): портрет вырастает из 0,9 с лёгким перелётом, остальное в рамке проявляется.</summary>
        void SwapIn(RectTransform big)
        {
            Anim.Center(big);
            var fades = new System.Collections.Generic.List<CanvasGroup>();
            for (var i = 0; i < info.childCount; i++)
            {
                var ch = info.GetChild(i);
                var cg = ch.GetComponent<CanvasGroup>() ?? Ui.Cg(ch.gameObject);
                cg.alpha = 0;
                if (ch != big) fades.Add(cg);
            }
            var bigCg = big.GetComponent<CanvasGroup>();
            Anim.Run(Boot.Instance, 0.28f, p =>
            {
                if (!big) return;
                var k = Anim.Bezier(0.3f, 1.4f, 0.6f, 1f, p);
                big.localScale = Vector3.one * Mathf.LerpUnclamped(0.9f, 1f, k);
                bigCg.alpha = Mathf.Clamp01(k);
                var f = Anim.Ease(Mathf.Clamp01(p * 0.28f / 0.25f));
                foreach (var cg in fades) if (cg) cg.alpha = f;
            });
        }

        static readonly Color32[] PipTints =
        {
            new Color32(0x7A, 0xD0, 0x7A, 0xFF), new Color32(0xE6, 0xC4, 0x5A, 0xFF), new Color32(0xE8, 0x90, 0x2A, 0xFF),
            new Color32(0xD8, 0x50, 0x3A, 0xFF), new Color32(0x9A, 0x3A, 0xD8, 0xFF),
        };

        static void Stat(RectTransform parent, string icon, string text, float x, float y)
        {
            var ic = Ui.Img("ic", parent, icon);
            ic.preserveAspect = true;
            ic.rectTransform.Box(x, y + 2, 22, 22);
            Ui.Label("v", parent, text, 17, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleLeft).Shadow(1f).rectTransform.Box(x + 26, y, 70, 26);   // .clsstats: обычный шрифт
        }

        /// <summary>Сложность: стрелки, «Сложность a из b», название (✓ — уже побеждена), точки и подсказка.</summary>
        void Difficulty()
        {
            var n = data.Difficulties.Count;
            var d = data.Difficulties[diff];
            var box = Ui.Round("diffbox", bottom, new Color32(0x14, 0x14, 0x22, 0xDC));
            box.rectTransform.Box(14, diffDown, 372, 119);
            box.Dark();
            var won = Progress.Has("winsDiff", (double)diff);
            // .diffhead: строка «Сложность» 12px с отступа 13, название 21px под ней (26..57), как в веб-версии
            var cap = Ui.Label("cap", box.transform, Loc.Tr("Сложность {a} из {b}", ("a", diff + 1), ("b", n)).ToUpperInvariant(), 12, Ui.GoldHi, TextAnchor.MiddleCenter);
            cap.rectTransform.Box(56, 12, 260, 15);
            var head = Ui.Label("head", box.transform, d.Name + (won ? " <color=#7AD07A><size=16>✓</size></color>" : ""), 21, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleCenter, true).Shadow(1f);
            head.rectTransform.Box(56, 26, 260, 31);
            Arrow(box.rectTransform, "‹", 13, diff > 0, () => SetDiff(diff - 1));
            Arrow(box.rectTransform, "›", 319, diff < n - 1, () => SetDiff(diff + 1));
            var pipW = 44f;
            var x0 = 186 - (n * pipW + (n - 1) * 8) / 2;
            for (var i = 0; i < n; i++)
            {
                var k = i;
                var pip = Ui.Hit("pip", box.transform, () => SetDiff(k));
                ((RectTransform)pip.transform).Box(x0 + i * (pipW + 8), 57, pipW, 16);
                // .dpip 44×9 с тёмной каймой 1.5 (var(--ink)): без неё пустые деления сливались с плашкой
                Color fill = i <= diff ? PipTints[Mathf.Min(i, PipTints.Length - 1)] : new Color32(0x2A, 0x23, 0x33, 0xFF);
                var bar = Ui.Bordered("bar", pip.transform, fill, new Color32(0x17, 0x12, 0x1F, 0xFF), 4.5f, 1.5f);
                bar.rectTransform.Box(0, 4, pipW, 9);
                // побеждённая сложность: маленькая зелёная галочка над делением (.dpip.won::after, 11px на 15 выше), кайма та же.
                // Раньше вместо неё зеленела кайма, а у названия стояла галочка 21px другого цвета
                if (Progress.Has("winsDiff", (double)i))
                {
                    var tick = Ui.Label("won", pip.transform, "✓", 11, new Color32(0x7A, 0xD0, 0x7A, 0xFF));
                    tick.raycastTarget = false;
                    tick.OneLine().rectTransform.Box(0, -11, pipW, 13);
                }
            }
            var hint = Ui.Label("hint", box.transform, d.Hint, 14, new Color(1, 1, 1, 0.78f));
            // .diffhint: с отступа 76, строки 1.2, сверху вниз
            hint.alignment = TextAnchor.UpperCenter;
            hint.rectTransform.Box(13, 76, 346, 36);
            hint.LineHeight(tight ? 1.06f : 1.2f);
            hint.Fit(9);
        }

        void Arrow(RectTransform box, string text, float x, bool on, Action act)
        {
            // .darrow 40×40: синеватая плашка с золотой каймой, выключенная — прозрачнее
            var plate = Ui.Round("arrow", box, new Color32(0x30, 0x39, 0x54, 0xFF)).Radius(8).Outline(Ui.Gold, 1.2f);
            plate.rectTransform.Box(x, 15, 40, 40);
            plate.raycastTarget = true;
            var b = plate.gameObject.AddComponent<Button>();
            b.targetGraphic = plate;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { if (on) { Sound.Sfx("click"); act(); } });
            // «‹ ›» обычным шрифтом 28 (.darrow), заглавным шрифтом знак выходил мелкой галочкой
            var t = Ui.Label("t", plate.transform, text, 28, Ui.GoldHi, TextAnchor.MiddleCenter);
            t.rectTransform.Fill();
            t.rectTransform.offsetMin = new Vector2(0, 2);
            if (!on) Ui.Cg(plate.gameObject).alpha = 0.3f;
        }

        void SetDiff(int d)
        {
            diff = Mathf.Clamp(d, 0, data.Difficulties.Count - 1);
            Pick(current);
        }

        void Buttons(bool owned)
        {
            var row = Ui.Node("btns", bottom).Box(0, 142, 400, 62);
            // .clsbtns: кнопки шириной по подписи через 26 (#app.skin .clsbtns). «Назад» 18 с полями 18 (высота 45), «В путь» 28
            // с полями 40; у закрытого героя «Назад» и «Магазин» 16 с полями 12 (высота 42). Раньше ширины были постоянные:
            // «Назад» 110 налезал на конверт кнопки «В путь», а de «Aufbrechen» ужимался в 164
            row.Line(26, TextAnchor.MiddleCenter);
            Ui.Push(row, Loc.Tr("Назад"), () => { Sound.Sfx("click"); cancel?.Invoke(); }, true, owned ? 18 : 16, 110, owned ? 45 : 42).FitWidth(owned ? 36 : 24, 0, 200);
            if (owned)
            {
                Ui.Push(row, Loc.Tr("В путь"), () => { Sound.Sfx("click"); go?.Invoke(current, diff); }, false, 28, 164, 62).FitWidth(80, 0, 360);
                return;
            }
            var cls = current;
            BuyHero(row, Store.PriceOf("hero_" + cls), () => StoreScreen.Buy("hero_" + cls, () => { if (this) Pick(cls); }));
            Ui.Push(row, Loc.Tr("Магазин"), () =>
            {
                Sound.Sfx("click");
                StoreScreen.Show(() => { Menus.Close(); if (this) Pick(cls); });
            }, true, 16, 110, 42).FitWidth(24, 0, 200);
        }

        /// <summary>.btn.buyhero: зелёная кнопка (рамка 3 цвета чернил, радиус 10, тень 4 вниз), замок 28, «Открыть» 21 и цена 17
        /// строкой ниже, по левому краю; поля 7 и 14, между замком и подписью 8. Раньше была красная кнопка 140×58 без замка.</summary>
        static void BuyHero(RectTransform row, string price, Action onClick)
        {
            var paper = new Color32(0xFF, 0xF4, 0xD6, 0xFF);
            var edge = Ui.Bordered("buy", row, new Color32(0x3F, 0x82, 0x45, 0xFF), Ui.Ink, 10, 3).Shadow(4, 1);
            edge.raycastTarget = true;
            var shine = Ui.Round("shine", edge.transform, new Color(1, 1, 1, 0.12f)).Radius(7);
            shine.raycastTarget = false;
            shine.rectTransform.Fill();
            shine.rectTransform.offsetMin = new Vector2(3, 30);
            shine.rectTransform.offsetMax = new Vector2(-3, -3);
            var lockIc = Ui.Img("lock", edge.transform, "i/lock");
            lockIc.preserveAspect = true;
            lockIc.raycastTarget = false;
            lockIc.rectTransform.At(new Vector2(0, 0.5f), new Vector2(17 + 14, 0), new Vector2(28, 28));
            // строки 21 и 17 (line-height 1): у шрифтов Unity строка выше, поэтому текст по середине своей строки, а не от верха
            // (от верха «Открыть» опускался на цену)
            var open = Ui.Label("open", edge.transform, Loc.Tr("герой::Открыть"), 21, paper, TextAnchor.MiddleLeft, true).OneLine().Shadow();
            var cost = Ui.Label("price", edge.transform, price, 17, paper, TextAnchor.MiddleLeft).OneLine();
            var w = Mathf.Ceil(Mathf.Max(open.preferredWidth, cost.preferredWidth));
            open.rectTransform.Box(53, 10, w, 21);
            cost.rectTransform.Box(53, 33, w, 17);
            edge.Pref(w + 70, 60);
            var b = edge.gameObject.AddComponent<Button>();
            b.targetGraphic = edge;
            b.onClick.AddListener(() => onClick());
        }

        /// <summary>Свои карты героя, его талисманы и стартовая колода (showClassCards).</summary>
        internal void TourCards(string id) => ShowCards(id);

        /// <summary>Тур: выбрать героя (кадр 59_hero_locked с платным героем).</summary>
        internal void TourPick(string id) { if (data.Classes.ContainsKey(id)) Pick(id); }

        void ShowCards(string id)
        {
            var h = data.Classes[id];
            Menus.Window(out var layer);
            var col = Ui.Node("cards", layer);
            col.anchorMin = Vector2.zero;
            col.anchorMax = Vector2.one;
            col.offsetMin = new Vector2(0, 12);
            col.offsetMax = new Vector2(0, -16);
            col.Column(8, TextAnchor.UpperCenter, 0, 0, 0, 0);
            // заголовок жирный и стоит на той же высоте, что в веб-версии (#overlay h2: 40..75)
            Ui.Node("gap", col).Pref(1, 16);
            var h2 = Ui.Label("h2", col, h.Name + " · " + h.Role, 24, Ui.GoldHi, TextAnchor.MiddleCenter, true).Shadow(2f);
            h2.fontStyle = FontStyle.Bold;
            h2.Pref(372, 35);
            // список как .ov-inner: поля 10, подсказки и сетки шириной 380, строки талисманов 372 по центру.
            // Отступы между блоками заданы явно (у .ovhint margin -8 сверху и 14 снизу, у .grid 24 снизу, у .rlist 20)
            var list = Menus.ScrollList(col, 400);
            var lv = list.GetComponent<VerticalLayoutGroup>();
            lv.spacing = 0;
            lv.childAlignment = TextAnchor.UpperCenter;
            lv.padding = new RectOffset(10, 10, 0, 12);
            void Gap(float g) => Ui.Node("gap", list).Pref(1, g);
            void Hint(string t) { Ui.Label("hint", list, t, 14, new Color(1, 1, 1, 0.75f)).Pref(380, -1, 16); Gap(14); }
            void Cards(System.Collections.Generic.List<CardInst> cards)
            {
                // .grid в окне: по три маленькие карты в ряд, ряд по центру
                const float w = 90, gap = 8;   // .card.mini 90px, .grid gap 16px 8px
                for (var i = 0; i < cards.Count; i += 3)
                {
                    if (i > 0) Gap(16);
                    var line = Ui.Node("line", list);
                    line.Line(gap, TextAnchor.MiddleCenter);
                    line.Pref(380, w * CardView.Ratio);
                    foreach (var c in cards.Skip(i).Take(3))
                    {
                        var slot = Ui.Node("slot", line);
                        slot.Pref(w, w * CardView.Ratio);
                        var v = CardView.Make(slot, c, defs, null, w);
                        var vr = v.Rect;
                        vr.anchorMin = vr.anchorMax = new Vector2(0.5f, 0.5f);
                        vr.anchoredPosition = Vector2.zero;
                    }
                }
            }
            Hint(Loc.Tr("Свои карты: выпадают в наградах и лавке только этому герою"));
            Cards(defs.Cards.Values.Where(c => c.Cls == id).Select(c => new CardInst { Id = c.Id }).ToList());
            Gap(16);
            Hint(Loc.Tr("Особенность и свой талисман: он выпадает только этому герою"));
            var relics = new[] { h.Relic }.Concat(defs.Relics.Values.Where(r => r.Cls == id).Select(r => r.Id)).Where(r => r != null && defs.Relics.ContainsKey(r));
            var firstRow = true;
            foreach (var rid in relics)
            {
                if (!firstRow) Gap(9);   // .rlist gap 9
                firstRow = false;
                var r = defs.Relics[rid];
                // .rrow в оформлении skin: плитка с окошком для значка, за названием цветная метка редкости
                var rt = Ui.Node("rrow", list);
                rt.Line(13, TextAnchor.MiddleLeft, 20, 13, 8, 8);   // поля 20 и 13: 20+50+13+274+13 входит в 372, иначе раскладка ужимала текст
                rt.Pref(372, -1, 68);
                var frame = Ui.Frame(rt, "ui2/row2", 0.41f, 7.4f, 12.3f, 4.9f, 7f);
                if (!frame.sprite) frame.color = new Color32(0x26, 0x2D, 0x45, 0xEE);
                var ic = Ui.Img("icon", rt, "r2/" + rid);
                ic.preserveAspect = true;
                ic.Pref(50, 46);
                var text = Ui.Node("text", rt);
                text.Column(2, TextAnchor.MiddleLeft);
                text.Pref(274);   // .rrow span 271.6 от x 98.6 (+2: целые ширины букв переносили последнее слово раньше)
                var nm = Ui.Label("name", text, r.Name, 17, Ui.GoldHi, TextAnchor.MiddleLeft, true).Shadow(1f);
                nm.horizontalOverflow = HorizontalWrapMode.Overflow;
                nm.Pref(274, 21);
                Hud.TierTag(nm, 274, r.Tier, rid == h.Relic ? Loc.Tr("Особенность") : Hud.TierLabel(r.Tier));
                var d = Ui.Label("desc", text, r.Desc, 13, new Color(Ui.Paper.r, Ui.Paper.g, Ui.Paper.b, 0.88f), TextAnchor.MiddleLeft);
                d.LineHeight(1.15f);   // .rrow small: строки 14.95 (было 13.6)
                d.Pref(274);
            }
            Gap(12);
            Hint(Loc.Tr("Стартовая колода") + " · " + h.Deck.Count);
            Cards(h.Deck.Select(k => new CardInst { Id = k }).ToList());
            // красная «Закрыть» висит поверх списка у нижнего края, список прокручивается под ней (как в веб-версии)
            Ui.Node("gap", list).Pref(1, 76);
            // .btn 20px по ширине подписи (поля 22), как в веб-версии: была 22px шириной 124 на всех языках
            var close = Ui.Push(layer, Loc.Tr("Закрыть"), () => { Sound.Sfx("click"); Menus.Close(); }, false, 20, 124, 50).FitWidth(44, 80, 260);
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(crt.sizeDelta.x, 50);
            crt.anchoredPosition = new Vector2(0, 70);
        }
    }
}
