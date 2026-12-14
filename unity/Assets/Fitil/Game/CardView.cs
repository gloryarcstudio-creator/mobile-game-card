// Карта на экране (cardHTML в game.js): нарисованная рамка своего типа, камень цены, название,
// круглая картинка, описание и подпись типа. Места частей — доли рамки из css/style.css (#app.skin .card.*),
// их считает tools/art/build_ui.py для веб-версии.
using System.Collections.Generic;
using Fitil.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public sealed class CardView : MonoBehaviour
    {
        public const float W = 104f;          // ширина карты в руке, как --w в веб-версии
        public const float Ratio = 1.4f;       // высота = ширина × 1.4 (нарисованные рамки)

        struct Layout
        {
            public float[] F, G, T, A, D; // рамка, камень цены, название, картинка, описание: left, top, width, height (доли)
            public float YL, YT;          // центр подписи типа
        }

        static readonly Dictionary<string, Layout> Layouts = new Dictionary<string, Layout>
        {
            ["atk"] = new Layout { F = new[] { -0.0026f, -0.0092f, 1.0051f, 1.0101f }, G = new[] { 0.0359f, 0f, 0.1897f, 0.1359f }, T = new[] { 0.2410f, 0.0386f, 0.5872f, 0.1561f }, A = new[] { 0.2564f, 0.2268f, 0.4872f, 0.3489f }, D = new[] { 0.0641f, 0.6152f, 0.8718f, 0.2755f }, YL = 0.5006f, YT = 0.9458f },
            ["skill"] = new Layout { F = new[] { -0.0481f, -0.0093f, 1.0747f, 1.0677f }, G = new[] { 0.0089f, 0f, 0.1975f, 0.1447f }, T = new[] { 0.2241f, 0.0445f, 0.7139f, 0.1113f }, A = new[] { 0.2241f, 0.1874f, 0.5772f, 0.4230f }, D = new[] { 0.1582f, 0.6735f, 0.7595f, 0.2542f }, YL = 0.5f, YT = 0.9722f },
            ["charm"] = new Layout { F = new[] { -0.0024f, 0f, 1.0049f, 1.0036f }, G = new[] { 0.0378f, 0.0416f, 0.1561f, 0.1158f }, T = new[] { 0.2341f, 0.0588f, 0.5341f, 0.0860f }, A = new[] { 0.2463f, 0.2054f, 0.5073f, 0.3765f }, D = new[] { 0.1463f, 0.6190f, 0.7341f, 0.2281f }, YL = 0.5f, YT = 0.9367f },
            ["status"] = new Layout { F = new[] { -0.0961f, -0.0360f, 1.1006f, 1.0658f }, G = new[] { -0.0691f, -0.0288f, 0.2342f, 0.1605f }, T = new[] { 0.1952f, 0.0360f, 0.7432f, 0.1492f }, A = new[] { 0.1682f, 0.2212f, 0.6607f, 0.4527f }, D = new[] { 0.265f, 0.688f, 0.66f, 0.23f }, YL = 0.4955f, YT = 0.9568f },
        };

        static readonly Dictionary<string, string> TypeLabel = new Dictionary<string, string>
        {
            ["atk"] = "Атака", ["skill"] = "Навык", ["charm"] = "Чары", ["status"] = "Помеха",
        };

        // свечение по редкости (box-shadow в веб-версии)
        static readonly Dictionary<string, Color> Glow = new Dictionary<string, Color>
        {
            ["uncommon"] = new Color(0.43f, 0.86f, 0.55f, 0.55f),
            ["rare"] = new Color(0.43f, 0.7f, 1f, 0.7f),
            ["epic"] = new Color(0.75f, 0.5f, 1f, 0.8f),
            ["legendary"] = new Color(1f, 0.63f, 0.2f, 0.9f),
        };

        // камешек редкости перед подписью типа (.gem.g-*)
        static readonly Dictionary<string, Color> Gems = new Dictionary<string, Color>
        {
            ["common"] = new Color32(0xD0, 0xCB, 0xC0, 0xFF),
            ["uncommon"] = new Color32(0x6E, 0xD8, 0x82, 0xFF),
            ["rare"] = new Color32(0x6E, 0xB4, 0xF0, 0xFF),
            ["epic"] = new Color32(0xC0, 0x82, 0xF0, 0xFF),
            ["legendary"] = new Color32(0xFF, 0xB8, 0x50, 0xFF),
        };

        public CardInst Card { get; private set; }
        public RectTransform Rect => (RectTransform)transform;
        Text cost, desc;
        Image glow, shade, costGlow, costNone;

        /// <summary>Описания карт текущего языка (cardtext.&lt;lang&gt;.json).</summary>
        public static Dictionary<string, CardTextEntry> Texts;

        public static CardView Make(Transform parent, CardInst card, Defs defs, Combat combat, float width = W)
        {
            var rt = Ui.Node("card " + card.Id, parent);
            rt.sizeDelta = new Vector2(width, width * Ratio);
            var v = rt.gameObject.AddComponent<CardView>();
            v.Build(card, defs, combat, width);
            if (RunFlow.Current != null) Progress.Codex("c", card.Id);   // карта попалась на глаза в забеге — открыта в базе знаний
            return v;
        }

        const int Super = 3;
        float descEm, cardH;
        Layout lay;
        Vector2 descBox;

        // ступени текста карты (.cdesc, .long, .xlong, .xxlong, .tiny): кегль в долях em и высота строки
        static readonly float[] DSize = { 1f, 0.92f, 0.84f, 0.78f, 0.72f }, DLine = { 1.1f, 1.06f, 1.02f, 1.01f, 1f };

        /// <summary>Название как fitCards в веб-версии (v114): .98em (длинное, больше 12 букв, — .84em), строки режутся по ширине
        /// плашки без полей .25em, как в браузере (WebWrap.Kurale), и могут выходить за низкую плашку; кегль на ступень меньше
        /// (.84, .75em), только если самая длинная строка шире плашки больше чем на точку (ts.offsetWidth > t.clientWidth + 1).
        /// Раньше Unity делила название на две строки, только когда они входили в плашку, иначе уменьшала его в одну строку
        /// до .5em («Вечная зима+», «Разжечь фитиль+» мельче веба), и делила по середине, а не как браузер («Перо Жар- / птицы+»).
        /// false — в шрифте нет букв (CJK): режет Unity по-старому.</summary>
        bool WebTitle(Text title, string name, bool longName, bool up, float width, float hgt, float em, Layout lay)
        {
            var kurale = WebWrap.Kurale;
            if (kurale == null) return false;
            var steps = longName ? new[] { 0.84f, 0.75f } : new[] { 0.98f, 0.84f, 0.75f };
            float R(float v) => Mathf.Floor(v + 0.5f);
            var boxW = lay.T[2] * width;   // .ctitle вместе с полями
            string text = null;
            for (var i = 0; i < steps.Length; i++)
            {
                var fs = em * steps[i];
                var content = boxW - 0.5f * fs;   // padding: 0 .25em в кегле названия
                text = kurale.Wrap(name, fs, content, up ? 0.1f * fs : 0, out var widest);   // .ctitle i: margin-left .1em
                if (text == null) return false;
                Px(title, fs, new Vector2(content, lay.T[3] * hgt));
                if (R(widest) > R(boxW) + 1 && i < steps.Length - 1) continue;
                break;
            }
            title.text = text;
            return true;
        }

        /// <summary>Прежняя подгонка названия (для языков, которых нет в Kurale): на вторую строку, только когда две строки
        /// помещаются в плашку названия, иначе мельче в одну строку.</summary>
        void OldTitle(Text title, string name, bool longName, float width, float hgt, float em, Layout lay)
        {
            var tBox = new Vector2(lay.T[2] * width - em * 0.5f, lay.T[3] * hgt);   // в точках карты, без полей .25em
            var steps = longName ? new[] { 0.84f, 0.75f, 0.66f, 0.58f, 0.5f } : new[] { 0.98f, 0.84f, 0.75f, 0.66f, 0.58f, 0.5f };
            var words = name.Split(' ');
            foreach (var st in steps)
            {
                Px(title, em * st, tBox);
                var gs = title.GetGenerationSettings(Vector2.zero);
                var k = title.rectTransform.localScale.x;
                float W(string x) => title.cachedTextGeneratorForLayout.GetPreferredWidth(x, gs) / title.pixelsPerUnit * k;
                if (W(name) <= tBox.x) break;                                  // вся строка входит
                if (words.Length < 2 || em * st * 2 * 1.04f > tBox.y * 1.16f) continue;
                // делим на две строки там, где они ровнее всего, и проверяем обе
                var best = 0; var bestW = float.MaxValue;
                for (var i = 1; i < words.Length; i++)
                {
                    var w2 = Mathf.Max(W(string.Join(" ", words, 0, i)), W(string.Join(" ", words, i, words.Length - i)));
                    if (w2 < bestW) { bestW = w2; best = i; }
                }
                if (bestW <= tBox.x) { title.text = string.Join(" ", words, 0, best) + "\n" + string.Join(" ", words, best, words.Length - best); break; }
            }
        }

        Text SuperLabel(string name, float[] box, float width, float height, float padX, string text, float size, Color color, bool titleFont)
        {
            var holder = Ui.Node(name, transform);
            holder.Frac(box[0], box[1], box[2], box[3]);
            var t = Ui.Label("t", holder, text, Mathf.RoundToInt(size * Super), color, TextAnchor.MiddleCenter, titleFont).Fit(5 * Super);
            // склейку текста карты ставит Refresh сам (в вебе на карте клеится только число, и то снимается, если текст не встаёт в рамку)
            if (t is GText g) g.NoGlue();
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            Px(t, size, new Vector2(box[2] * width - padX * 2, box[3] * height));
            return t;
        }

        /// <summary>Кегль ровно px точек карты: надпись набрана целым кеглем около px × 3 и уменьшена точно до px, рамка box в точках карты.
        /// Раньше кегль округлялся до трети точки: на маленькой карте «Ламповое стекло» (7,56 в вебе, 7,67 в Unity) на 0,4 точки
        /// не входило в строку и уходило на две, вылезая из плашки названия.</summary>
        static void Px(Text t, float px, Vector2 box)
        {
            var f = Mathf.Max(1, Mathf.RoundToInt(px * Super));
            var k = px / f;
            t.fontSize = f;
            t.rectTransform.localScale = Vector3.one * k;
            t.rectTransform.sizeDelta = box / k;
        }

        void Build(CardInst card, Defs defs, Combat combat, float width)
        {
            Card = card;
            var cd = defs.Cards[card.Id];
            var type = Layouts.ContainsKey(cd.Type) ? cd.Type : "skill";
            var L = Layouts[type];
            var em = width / 10f;

            // #app.skin .card: тень под каждой картой (box-shadow 0 .45em .8em rgba(0,0,0,.45)). Её не было: карты лежали на фоне
            // плоско, без тёмного края снизу и по бокам. Спад как у свечения ниже: полоса Ui.Soft = 1,25 размытия
            {
                shade = Ui.Img("shade", transform, Ui.Soft, new Color(0, 0, 0, 0.45f));
                shade.raycastTarget = false;
                shade.type = Image.Type.Sliced;
                var band = em * 0.8f * 1.25f;
                shade.pixelsPerUnitMultiplier = 16f / band;
                shade.rectTransform.Fill();
                shade.rectTransform.offsetMin = new Vector2(-band * 0.707f, -band * 0.707f - em * 0.45f);
                shade.rectTransform.offsetMax = new Vector2(band * 0.707f, band * 0.707f - em * 0.45f);
            }

            // свечение редкости под картой
            if (Glow.TryGetValue(cd.Rarity ?? "", out var gc))
            {
                // размытое свечение вокруг карты (box-shadow 0 0 1em), а не плашка с резким краем
                glow = Ui.Img("glow", transform, Ui.Soft, gc);
                glow.type = Image.Type.Sliced;
                // #app.skin .card.r-*: размытие .8em (необычная), 1em, 1.1em, 1.3em. У края карты тень box-shadow вполовину силы
                // и сходит на нет за размытие. Полоса спада Ui.Soft (16 точек) = 1,25 размытия, край её формы на 0,29 полосы внутри
                // карты: там сила (1 − 0,29)² = 0,5. Было: полоса 1em у всех и край формы у самого края карты, свечение у края
                // вдвое ярче веба
                var blur = cd.Rarity == "uncommon" ? 0.8f : cd.Rarity == "rare" ? 1f : cd.Rarity == "epic" ? 1.1f : 1.3f;
                var band = em * blur * 1.25f;
                glow.pixelsPerUnitMultiplier = 16f / band;
                glow.rectTransform.Fill();
                glow.rectTransform.offsetMin = new Vector2(-band * 0.707f, -band * 0.707f);
                glow.rectTransform.offsetMax = new Vector2(band * 0.707f, band * 0.707f);
                if (cd.Rarity == "legendary")
                {
                    // .card.r-legendary::after: второе свечение вокруг рамки на .35em шире карты, box-shadow 0 0 1em .25em
                    // rgba(255, 190, 80, .55), дышит .35 → 1 за 1,6 с туда и обратно (legend); основное свечение 1.3em ровное.
                    // Было: дышало основное, второго не было, и у легендарной карты свет за краем был втрое слабее веба
                    var legend = Ui.Img("legend", transform, Ui.Soft, new Color(1f, 190 / 255f, 80 / 255f, 0.55f));
                    legend.raycastTarget = false;
                    legend.type = Image.Type.Sliced;
                    var lband = em * 1.25f;
                    legend.pixelsPerUnitMultiplier = 16f / lband;
                    legend.rectTransform.Fill();
                    var o = em * (0.35f + 0.25f) + lband * 0.707f;
                    legend.rectTransform.offsetMin = new Vector2(-o, -o);
                    legend.rectTransform.offsetMax = new Vector2(o, o);
                    Breath.On(legend, 0.35f, 1, 1.6f);
                }
            }

            var art = Ui.CircleArt("art", transform, Ui.Art("c/" + card.Id));
            art.rectTransform.Frac(L.A[0], L.A[1], L.A[2], L.A[3]);

            var frameSprite = Ui.Art("ui2/f_" + type);
            var frame = Ui.Img("frame", transform, frameSprite, frameSprite ? Color.white : new Color(0.17f, 0.14f, 0.2f));
            frame.rectTransform.Frac(L.F[0], L.F[1], L.F[2], L.F[3]);
            art.transform.SetAsLastSibling();   // окошко рамки закрашено: картинка карты лежит поверх рамки, как в веб-версии

            // знак «+» у улучшенной карты ярко-зелёный (.ctitle i: #8dff9a), у заточенной в бою голубой (.card.sharp .ctitle i: #9ad4ff);
            // само название бледно-зелёное. Раньше «+» был цвета названия и почти не отличался
            var name = cd.Name + (card.Up ? (card.Sharp ? "<color=#9AD4FF>+</color>" : "<color=#8DFF9A>+</color>") : "");
            var longName = cd.Name.Length > 12;   // .ctitle.long по длине названия без «+», как c.name.length > 12 в веб-версии
            // Надписи карты набраны втрое крупнее и уменьшены: кегль получается дробным, как в веб-версии (8.6 точки
            // на маленькой карте), а не округлённым до целого. Иначе на картах в окне колоды строки переносились раньше.
            var hgt = width * Ratio;
            var title = SuperLabel("title", L.T, width, hgt, em * 0.25f, name, em * (longName ? 0.84f : 0.98f), card.Up ? new Color32(0xE4, 0xFF, 0xD8, 0xFF) : new Color32(0xFB, 0xEF, 0xD2, 0xFF), true);

            // Название как .ctitle в веб-версии: кегль .98em (длинное .84em), строки вплотную (line-height 1).
            title.resizeTextForBestFit = false;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.LineHeight(1.04f);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (!WebTitle(title, name, longName, card.Up, width, hgt, em, L)) OldTitle(title, name, longName, width, hgt, em, L);
            // #app.skin .card .ctitle: text-shadow 0 .08em 0 #000, 0 0 .3em rgba(0, 0, 0, .85) — em названия, в точках надписи это доли кегля.
            // Было: одна жёсткая тень на точку вниз, без тёмного ореола, и буквы на плашке читались бледнее веба
            var tf = title.fontSize;
            title.Halo(0, 0.08f * tf, 0, Color.black).Halo(0, 0, 0.3f * tf, new Color(0, 0, 0, 0.85f), true);

            // #app.skin .card.inhand:not(.nope) .cost:not(.none): кристалл цены карты, которую можно сыграть, светится бирюзой
            // (box-shadow 0 0 .32em .06em rgba(150,255,235,.85), 0 0 .9em .1em rgba(110,235,215,.45); em — шрифт цены 1,55em карты).
            // Свечение только снаружи круга камня, поверх рамки. Включает SetPlayable (только в руке)
            {
                var gw = L.G[2] * 10f; var gh = L.G[3] * Ratio * 10f;   // камень в em карты
                costGlow = Ui.Img("costglow", transform, CostGlow(type, gw, gh, out var m), Color.white);
                costGlow.raycastTarget = false;
                costGlow.rectTransform.Frac(L.G[0], L.G[1], L.G[2], L.G[3]);
                costGlow.rectTransform.offsetMin -= new Vector2(m * em, m * em);
                costGlow.rectTransform.offsetMax += new Vector2(m * em, m * em);
                costGlow.gameObject.SetActive(false);
                // .cost.none: у карты без цены серый круг на месте камня (radial-gradient(circle at 40% 35%, #b8b8c4, #5a5a68 65%, #2e2e38),
                // inset 0 0 0 .1em #1a1418) и всё вместе с крестиком в 0,82 величины
                costNone = Ui.Img("costnone", transform, NoneDisc(type, 0.155f / gw), Color.white);
                costNone.raycastTarget = false;
                costNone.rectTransform.Frac(L.G[0], L.G[1], L.G[2], L.G[3]);
                costNone.rectTransform.localScale = Vector3.one * 0.82f;
                costNone.gameObject.SetActive(false);
            }

            cost = Ui.Label("cost", transform, "", Mathf.RoundToInt(em * 1.55f), Color.white, TextAnchor.MiddleCenter, true)
                // #app.skin .card .cost: text-shadow 0 0 .2em #000, 0 .07em 0 #000, 0 0 .5em rgba(0, 0, 0, .7) (em цены).
                // Было: Outline .7 и жёсткая тень — кайма резче и без широкого тёмного облака
                .Halo(0, 0, 0.2f * em * 1.55f, Color.black).Halo(0, 0.07f * em * 1.55f, 0, Color.black).Halo(0, 0, 0.5f * em * 1.55f, new Color(0, 0, 0, 0.7f));
            cost.rectTransform.Frac(L.G[0], L.G[1], L.G[2], L.G[3]);

            descEm = em;
            cardH = hgt;
            lay = L;
            descBox = new Vector2(L.D[2] * width, L.D[3] * hgt);
            desc = SuperLabel("desc", L.D, width, hgt, 0, "", em, Ui.Paper, false);
            // .cdesc: text-shadow 0 .06em .12em #000 (было: жёсткая тень на точку вниз)
            desc.Halo(0, 0.06f * desc.fontSize, 0.12f * desc.fontSize, Color.black, true);
            desc.lineSpacing = 0.95f;

            // подпись типа (.ctype): у атаки — прямо на нарисованной ленте, у остальных — тёмная плашка с золотой каймой.
            // Перед словом камешек редкости (.gem): ромб своего цвета.
            var label = Loc.Tr(TypeLabel.TryGetValue(cd.Type, out var tl) ? tl : "Навык");
            var hasGem = Gems.TryGetValue(cd.Rarity ?? "", out var gemColor);
            var fs = Mathf.Max(1, Mathf.RoundToInt(em * 0.78f));
            var gemW = hasGem ? em * 0.95f : 0;
            var ty = Ui.Label("type", transform, label, fs, type == "atk" ? new Color32(0x3A, 0x24, 0x18, 0xFF) : new Color32(0xF1, 0xE4, 0xC4, 0xFF));
            ty.horizontalOverflow = HorizontalWrapMode.Overflow;
            var textW = ty.preferredWidth;
            var plateW = textW + gemW + em * 1.3f;
            ty.rectTransform.anchorMin = ty.rectTransform.anchorMax = new Vector2(L.YL, 1 - L.YT);
            ty.rectTransform.sizeDelta = new Vector2(textW + 2, em * 1.2f);
            ty.rectTransform.anchoredPosition = new Vector2(gemW / 2, 0);
            if (type != "atk")
            {
                var plate = Ui.Round("plate", transform, new Color32(18, 14, 26, 230)).Radius(em * 0.6f).Outline(new Color32(0xB8, 0x89, 0x3A, 0xFF), Mathf.Max(0.6f, em * 0.1f));
                plate.rectTransform.anchorMin = plate.rectTransform.anchorMax = ty.rectTransform.anchorMin;
                plate.rectTransform.sizeDelta = new Vector2(plateW, em * 1.2f);
                plate.transform.SetSiblingIndex(ty.transform.GetSiblingIndex());
            }
            if (hasGem)
            {
                // .gem: сторона .62em подписи типа (.78em карты) вместе с каймой .12em; у легендарной .75em
                var gemSide = em * 0.78f * ((cd.Rarity == "legendary" ? 0.75f : 0.62f) - 0.24f);
                var gem = Ui.Img("gem", transform, null, gemColor).Outline(Ui.Ink, em * 0.78f * 0.12f);
                gem.rectTransform.anchorMin = gem.rectTransform.anchorMax = ty.rectTransform.anchorMin;
                gem.rectTransform.sizeDelta = new Vector2(gemSide, gemSide);
                gem.rectTransform.anchoredPosition = new Vector2(-(textW + gemW) / 2 + em * 0.4f, 0);
                gem.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
            }

            Refresh(defs, combat);
        }

        /// <summary>Цена и описание зависят от боя (энергия, Огоньки, талисманы): обновляются при каждой отрисовке руки.</summary>
        public void Refresh(Defs defs, Combat combat)
        {
            var cd = defs.Cards[Card.Id];
            var c = combat != null ? combat.PlayCost(Card) : cd.CostOf(Card.Up);
            cost.text = c == null ? "✕" : c.Value.ToString();
            costNone.gameObject.SetActive(c == null);
            cost.rectTransform.localScale = Vector3.one * (c == null ? 0.82f : 1f);
            var raw = Describe(Card, defs, combat);
            // длинное описание сразу мельче (.cdesc.long и .xlong по числу букв, как cardHTML в веб-версии)
            var plain = System.Text.RegularExpressions.Regex.Replace(raw, "<[^>]+>", "").Length;
            var step = plain > 64 ? 2 : plain > 48 ? 1 : 0;
            if (Loc.Lang == "ja" || Loc.Lang == "zh")
            {
                // без пробелов строки режет и кегль подбирает SolidFit
                desc.text = raw;
                Px(desc, descEm * DSize[step], descBox);
                desc.resizeTextMaxSize = desc.fontSize;
                desc.LineHeight(DLine[step]);
                return;
            }
            // Подгонка как fitCards в веб-версии (v114): число склеено со своим словом; если текст не встаёт между рисунком
            // и ярлыком вида карты, сначала снимается склейка, потом шрифт уменьшается на ступень. Раньше текст ужимался
            // только до своей рамки, а она заходит на ярлык: на маленьких картах три строки налезали на «Навык»
            desc.resizeTextForBestFit = false;
            desc.verticalOverflow = VerticalWrapMode.Overflow;
            var glued = Typo.GlueNum(raw);
            var ng = glued == raw;
            var src = glued;
            for (var pass = 0; pass < 8; pass++)
            {
                Px(desc, descEm * DSize[step], descBox);
                desc.LineHeight(DLine[step]);
                SetDesc(src, descEm * DSize[step]);
                if (!Tight(DSize[step] * DLine[step], descEm * DSize[step])) break;
                if (!ng) { ng = true; src = raw; continue; }
                if (step == DSize.Length - 1) break;
                step++;
            }
        }

        /// <summary>Описание со строками, разрезанными как в браузере (WebWrap: точные ширины букв Neucha). Unity мерила
        /// целыми ширинами в 27-м кегле и делила «Получить 8 защиты.» на две строки там, где веб пишет одну.
        /// Если в шрифте нет какой-то буквы (×, −), строки режет сама Unity.</summary>
        void SetDesc(string s, float px)
        {
            var wrapped = WebWrap.Neucha?.Wrap(s, px, descBox.x);
            desc.horizontalOverflow = wrapped != null ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            desc.text = wrapped ?? s;
        }

        /// <summary>Тесно ли описанию (fitCards): строки по середине рамки описания выходят выше низа рисунка или ниже верха
        /// ярлыка вида карты (с запасом 0,8% высоты карты), или слово шире рамки. lh — высота строки в долях em.
        /// Веб меряет целыми точками (offsetTop, offsetHeight), и на границе решает округление: три строки «Ламповое стекло»
        /// отстоят от ярлыка на 1 точку при запасе 1,008 — тесно. Здесь те же округления.</summary>
        bool Tight(float lh, float px)
        {
            var rt = desc.rectTransform;
            var k = rt.localScale.x;
            var g = desc.cachedTextGeneratorForLayout;
            g.Populate(desc.text, desc.GetGenerationSettings(new Vector2(rt.sizeDelta.x, 100000)));
            float R(float v) => Mathf.Floor(v + 0.5f);
            var h = Mathf.Max(1, g.lineCount) * descEm * lh;
            var boxH = lay.D[3] * cardH;
            var top = R(lay.D[1] * cardH) + R((boxH - h) / 2);   // строки по середине рамки (flex, align-items: center)
            var bottom = top + R(h);
            var artBottom = R(lay.A[1] * cardH) + R(lay.A[3] * cardH);
            var typeTop = R(lay.YT * cardH) - R(1.077f * descEm) / 2;   // ярлык .ctype 1,077em высотой, по середине на YT
            if (typeTop - bottom < cardH * 0.008f || top < artBottom) return true;
            var gs = desc.GetGenerationSettings(Vector2.zero);
            var text = System.Text.RegularExpressions.Regex.Replace(desc.text, "<[^>]+>", "");
            foreach (var w in text.Split(' ', '\n'))
            {
                if (w.Length == 0) continue;
                // веб: ds.scrollWidth > d.clientWidth + 1, обе ширины целые
                var ww = WebWrap.Neucha?.Width(w, px) ?? -1;
                if (ww < 0) ww = desc.cachedTextGeneratorForLayout.GetPreferredWidth(w, gs) / desc.pixelsPerUnit * k - 1;
                if (R(ww) > R(descBox.x) + 1) return true;
            }
            return false;
        }

        public static string Describe(CardInst card, Defs defs, Combat combat)
        {
            var cd = defs.Cards[card.Id];
            string text = null;
            if (Texts != null && Texts.TryGetValue(card.Id, out var e))
            {
                var tpl = card.Up && e.Up != null ? e.Up : e.Base;
                tpl = Live(card, e, combat) ?? tpl;
                var atk = cd.Type == "atk";
                text = CardText.Render(tpl,
                    combat != null ? (k, n, spent) => combat.Num(k, n, spent, atk) : CardText.Static,
                    v => v.Up ? Ui.Paint(v.Value.ToString(), Ui.Green) : v.Down ? Ui.Paint(v.Value.ToString(), new Color32(0xFF, 0x8A, 0x7A, 0xFF)) : v.Value.ToString());
            }
            text ??= "";
            if (cd.Retain) text += " " + Loc.Tr("Удержание.");
            if (cd.Exhaust && cd.Type != "status") text += " " + Loc.Tr("Сгорает.");
            return text.Trim();
        }

        /// <summary>Боевой текст карты, зависящей от хода боя (desc с g.state в game.js): «Удвоить защиту (6 → 12)», «Нанести урон,
        /// равный вашей защите (9)». Снежный ком, Секрет и Заказное письмо и вне боя показывают выросший урон (c.grow, c.mult).
        /// Раньше эти 24 карты в бою показывали текст как вне боя, а прибавка Снежного кома шла отдельным «+N» в конце.</summary>
        static string Live(CardInst card, CardTextEntry e, Combat combat)
        {
            if (e.Combat == null) return null;
            var u = card.Up ? 1 : 0;
            if (combat == null)
            {
                if (e.Dynamic == null || !e.Dynamic.Exists(d => d.StartsWith("c."))) return null;
                return CardText.Fill(e.Combat[u], CardText.Slots(card.Id, card.Up, card, null));
            }
            if (e.Pad != null && combat.VulnPad) return e.Pad[u];
            var last = combat.LastCard;
            if (e.None != null && last == null) return e.None[u];
            var tpl = e.Combat[u];
            // Огненная ладонь без Огоньков: «(0)», без поправок урона (g.state.flame ? dmgText(…) : 0)
            if (card.Id == "palm" && combat.FlameNow == 0) tpl = System.Text.RegularExpressions.Regex.Replace(tpl, "⟦dmg:@0[^⟧]*⟧", "0");
            tpl = CardText.Fill(tpl, CardText.Slots(card.Id, card.Up, card, combat));
            return last != null ? tpl.Replace("⟦last⟧", last) : tpl;
        }

        /// <summary>Карту нельзя разыграть: темнее и серее (класс nope).</summary>
        Image lit;

        /// <summary>Золотое свечение вокруг карты: она выбрана или поднята над рукой и сыграет, если отпустить.</summary>
        // #app.skin .card.inhand.sel, .drag.ready: box-shadow 0 0 0 .14em rgba(255,226,150,.95), 0 0 1.6em rgba(255,210,120,.9) —
        // светлое кольцо .14em вокруг карты и мягкое свечение; тень под картой и свечение редкости этим правилом сняты.
        // Было: только свечение, у края в полную силу и на 1,4em вокруг, без кольца
        Image litRing;

        public void SetLit(bool on)
        {
            if (on && !lit)
            {
                var em = Rect.rect.width / 10f;
                if (em <= 0) em = W / 10f;
                lit = Ui.Img("lit", transform, Ui.Soft, new Color(1f, 0.82f, 0.47f, 0.9f));
                lit.raycastTarget = false;
                lit.type = Image.Type.Sliced;
                var band = em * 1.6f * 1.25f;
                lit.pixelsPerUnitMultiplier = 16f / band;
                lit.rectTransform.Fill();
                lit.rectTransform.offsetMin = new Vector2(-band * 0.707f, -band * 0.707f);
                lit.rectTransform.offsetMax = new Vector2(band * 0.707f, band * 0.707f);
                lit.transform.SetAsFirstSibling();
                litRing = Ui.Rim("litring", transform, new Color(1f, 0.886f, 0.588f, 0.95f), em * 0.84f, em * 0.14f);
                litRing.rectTransform.Fill();
                litRing.rectTransform.offsetMin = new Vector2(-em * 0.14f, -em * 0.14f);
                litRing.rectTransform.offsetMax = new Vector2(em * 0.14f, em * 0.14f);
                litRing.transform.SetSiblingIndex(1);   // под рамкой карты, как box-shadow под ::before
            }
            if (lit) lit.gameObject.SetActive(on);
            if (litRing) litRing.gameObject.SetActive(on);
            if (shade) shade.gameObject.SetActive(!on);
            if (glow) glow.gameObject.SetActive(!on);
        }

        public void SetPlayable(bool can)
        {
            var mat = Ui.DimMat;
            foreach (var g in GetComponentsInChildren<Graphic>(true))
            {
                if (g == costGlow) continue;
                // текст тускнеет вместе с картой (filter: grayscale(.6) brightness(.75) на всей карте). Было: текст не менялся,
                // а цена краснела — в веб-версии цена белая и тускнеет, как всё остальное
                if (g is Text)
                {
                    var dim = g.GetComponent<Dim>();
                    if (!can && !dim) g.gameObject.AddComponent<Dim>();
                    else if (dim) dim.enabled = !can;
                    continue;
                }
                // картинки — тем же фильтром по точкам (шейдер Fitil/UIDim), вместе со свечением редкости, плашкой типа и камешком,
                // как filter на всей карте в веб-версии. Было: цвет × (.62, .6, .64) — тёплая картинка оставалась тёплой
                if (mat) { g.material = can ? null : mat; continue; }
                if (g == glow || g == lit || g == litRing || g == shade || g.name == "legend" || g.name == "plate" || g.name == "gem") continue;   // плашка типа карты тёмная: её цвет не трогаем
                var keep = g.color.a;
                g.color = can ? new Color(1, 1, 1, keep) : new Color(0.62f, 0.6f, 0.64f, keep);
            }
            costGlow.gameObject.SetActive(can && cost.text != "✕");
        }

        static readonly Dictionary<string, Sprite> made = new Dictionary<string, Sprite>();

        /// <summary>Свечение кристалла цены: два box-shadow вокруг круга камня (w × h em карты) только снаружи круга.
        /// m — поле вокруг камня (разлёт + 3σ широкого слоя), на него картинка шире камня с каждой стороны.</summary>
        static Sprite CostGlow(string key, float w, float h, out float m)
        {
            const float F = 1.55f;                       // em шрифта цены в em карты
            m = 0.1f * F + 3f * 0.45f * F;
            if (made.TryGetValue("glow " + key, out var sp) && sp) return sp;
            const float ppe = 16f;                       // текселей на em карты
            int nx = Mathf.CeilToInt((w + 2 * m) * ppe), ny = Mathf.CeilToInt((h + 2 * m) * ppe);
            float sx = nx / (w + 2 * m), sy = ny / (h + 2 * m);
            var mm = m;
            // покрытие эллипса с полуосями ax, ay (сглаженный край в один тексель)
            float Cover(int x, int y, float ax, float ay)
            {
                float X = (x + 0.5f) / sx - (w / 2 + mm), Y = (y + 0.5f) / sy - (h / 2 + mm);
                var d = (Mathf.Sqrt(X * X / (ax * ax) + Y * Y / (ay * ay)) - 1f) * Mathf.Min(ax, ay);
                return Mathf.Clamp01(0.5f - d * ppe);
            }
            float[] Layer(float spread, float sigma)
            {
                var a = new float[nx * ny];
                for (var y = 0; y < ny; y++) for (var x = 0; x < nx; x++) a[y * nx + x] = Cover(x, y, w / 2 + spread, h / 2 + spread);
                Blur(a, nx, ny, sigma * sx, sigma * sy);
                return a;
            }
            var l1 = Layer(0.06f * F, 0.16f * F);        // 0 0 .32em .06em: σ = blur / 2
            var l2 = Layer(0.1f * F, 0.45f * F);         // 0 0 .9em .1em
            var c1 = new Color(150 / 255f, 1f, 235 / 255f); var c2 = new Color(110 / 255f, 235 / 255f, 215 / 255f);
            var px = new Color[nx * ny];
            for (var y = 0; y < ny; y++)
                for (var x = 0; x < nx; x++)
                {
                    var i = y * nx + x;
                    float a1 = 0.85f * l1[i], a2 = 0.45f * l2[i] * (1 - a1);   // первая тень поверх второй
                    var a = a1 + a2;
                    var col = a > 0 ? (c1 * a1 + c2 * a2) / a : c1;
                    col.a = a * (1 - Cover(x, y, w / 2, h / 2));               // внутри круга камня тени нет
                    px[i] = col;
                }
            var tex = new Texture2D(nx, ny, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply();
            return made["glow " + key] = Sprite.Create(tex, new Rect(0, 0, nx, ny), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Гауссово размытие по строкам и столбцам (σ в текселях).</summary>
        static void Blur(float[] a, int nx, int ny, float sgx, float sgy)
        {
            float[] Kernel(float sg, out int r)
            {
                r = Mathf.CeilToInt(sg * 3f);
                var k = new float[2 * r + 1]; var sum = 0f;
                for (var i = -r; i <= r; i++) sum += k[i + r] = Mathf.Exp(-i * i / (2 * sg * sg));
                for (var i = 0; i < k.Length; i++) k[i] /= sum;
                return k;
            }
            var kx = Kernel(sgx, out var rx); var ky = Kernel(sgy, out var ry);
            var t = new float[a.Length];
            for (var y = 0; y < ny; y++)
                for (var x = 0; x < nx; x++)
                {
                    var v = 0f;
                    for (var i = -rx; i <= rx; i++) { var xx = x + i; if (xx >= 0 && xx < nx) v += a[y * nx + xx] * kx[i + rx]; }
                    t[y * nx + x] = v;
                }
            for (var y = 0; y < ny; y++)
                for (var x = 0; x < nx; x++)
                {
                    var v = 0f;
                    for (var i = -ry; i <= ry; i++) { var yy = y + i; if (yy >= 0 && yy < ny) v += t[yy * nx + x] * ky[i + ry]; }
                    a[y * nx + x] = v;
                }
        }

        /// <summary>Серый круг цены у карты без цены (.cost.none): ring — кольцо inset .1em цены в долях ширины камня.</summary>
        static Sprite NoneDisc(string key, float ring)
        {
            if (made.TryGetValue("none " + key, out var sp) && sp) return sp;
            const int n = 64;
            var stops = new[] { 0f, 0.65f, 1f };
            var cols = new[] { new Color32(0xB8, 0xB8, 0xC4, 0xFF), new Color32(0x5A, 0x5A, 0x68, 0xFF), new Color32(0x2E, 0x2E, 0x38, 0xFF) };
            var far = Mathf.Sqrt(0.6f * 0.6f + 0.65f * 0.65f);   // circle at 40% 35%: до дальнего угла
            var px = new Color[n * n];
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = 1f - (y + 0.5f) / n;
                    var t = Mathf.Sqrt((u - 0.4f) * (u - 0.4f) + (v - 0.35f) * (v - 0.35f)) / far;
                    Color c = t < stops[1] ? Color.Lerp(cols[0], cols[1], t / stops[1]) : Color.Lerp(cols[1], cols[2], (t - stops[1]) / (1 - stops[1]));
                    var r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;   // 1 — край круга
                    var inRing = Mathf.Clamp01((r - (1f - 2f * ring)) * n / 2f + 0.5f);
                    c = Color.Lerp(c, new Color32(0x1A, 0x14, 0x18, 0xFF), inRing);
                    c.a = Mathf.Clamp01((1f - r) * n / 2f + 0.5f);
                    px[y * n + x] = c;
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px);
            tex.Apply();
            return made["none " + key] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
