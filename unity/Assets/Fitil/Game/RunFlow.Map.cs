// Карта пути (goMap, encHTML, mapHint в game.js): подсказка уровня и две-три таблички на выбор.
using System;
using System.Collections;
using Fitil.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public sealed partial class RunFlow
    {
        bool picking;
        readonly System.Collections.Generic.List<RectTransform> encCards = new System.Collections.Generic.List<RectTransform>();

        void Map()
        {
            var p = Open();
            picking = false;
            Run.Fmod = null;   // уговоры и дразнилки из разговора действуют только на один бой
            Sound.Music(MapTrack);
            var choices = G.Choices();
            Save();
            snapStep = RunSave.Snap(Run);   // для «Вернуться до боя»
            Bars(p);

            // название крупно шрифтом заголовков, пояснение под ним обычным шрифтом (.map-hint b и small): так оно читается
            var hintText = MapHint().Split('\n');
            var hint = Ui.Label("hint", p.Root, hintText[0], 22, new Color32(0xE6, 0xED, 0xF8, 0xFF), TextAnchor.UpperCenter, true).HintHalo();   // мягкое тёмное свечение, как в вебе (была жёсткая кайма 1,5)
            hint.rectTransform.Box(10, 102, 380, 28);
            if (hintText.Length > 1)
            {
                var small = Ui.Label("small", p.Root, hintText[1], 15, new Color32(0xE6, 0xED, 0xF8, 0xFF), TextAnchor.UpperCenter).SmallHintHalo();
                small.rectTransform.Box(24, 137, 352, 40);
            }

            var widths = new float[choices.Count];
            var total = 0f;
            for (var i = 0; i < choices.Count; i++) { widths[i] = choices[i].T == "boss" ? 200 : 124; total += widths[i]; }
            total += 8 * (choices.Count - 1);
            var x = (400 - total) / 2;
            encCards.Clear();
            for (var i = 0; i < choices.Count; i++)
            {
                var card = EncCard(p.Root, choices[i], i);
                encCards.Add(card);
                var h = choices[i].T == "boss" ? 360 : 300;
                card.Box(x, 158, widths[i], h);
                // опора в середине: выбранная табличка растёт от центра
                card.pivot = new Vector2(0.5f, 0.5f);
                RiseIn.On(card, 0.45f, i * 0.09f);   // .enc: rise .45s, таблички идут через 90 мс
                card.anchoredPosition += new Vector2(widths[i] / 2, -h / 2f);
                x += widths[i] + 8;
            }
        }

        /// <summary>Какая пьеса звучит на пути: город, окраина или финальная ночь.</summary>
        string MapTrack => new[] { "stage1", "stage2", "night" }[Math.Min(2, Math.Max(0, defs.StageOf(Run.Step)))];

        string MapHint()
        {
            var si = Math.Max(0, defs.StageOf(Run.Step));
            var g = defs.Stages[si];
            var intro = Json.Arr(Json.Get(defs.Story, "stageIntro"));
            if (Run.Step == g.Start && intro != null)
                return g.Name + "\n" + (si < intro.Count ? Json.Str(intro[si]) : "");
            if (Run.Step == 0) return Loc.Tr("Выбери, куда идти");
            if (Run.Forced && Run.Choices != null && Run.Choices.TrueForAll(o => o.T == "fight" || o.T == "elite"))
                return Loc.Tr("Уровень {n}", ("n", Run.Step + 1)) + "\n" + Loc.Tr("После передышки дорога ведёт через бой");
            return Loc.Tr("Уровень {n}", ("n", Run.Step + 1));
        }

        static readonly System.Collections.Generic.Dictionary<string, string> EvPic = new System.Collections.Generic.Dictionary<string, string>
        {
            ["well"] = "ev_well", ["puppet"] = "ev_puppet", ["lantern"] = "ev_lantern", ["snowman"] = "ev_snowman", ["coin"] = "ev_coins",
            ["whetstone"] = "ev_smith", ["stampbook"] = "ev_postoffice", ["frostglass"] = "ev_icemirror", ["showbooth"] = "ev_showbooth",
        };

        /// <summary>Картинка события: нарисованная сцена (pic) или значок.</summary>
        static string EventArt(string art, bool preferPic)
        {
            var pic = EvPic.TryGetValue(art ?? "", out var k) ? "pic/" + k : null;
            if (preferPic && pic != null && Ui.Art(pic)) return pic;
            if (Ui.Art("i/" + art)) return "i/" + art;
            return pic;
        }

        /// <summary>Табличка пути: рамка с окошком, сверху вид встречи, в окошке имя, картинка и текст.</summary>
        RectTransform EncCard(RectTransform parent, Encounter o, int i)
        {
            string title, art, text, tag;
            var boss = o.T == "boss";
            switch (o.T)
            {
                case "fight": case "elite": case "boss":
                {
                    var e = defs.Enemies[o.Enemy];
                    title = e.Name; art = "e/" + o.Enemy; text = e.Line;
                    tag = Loc.Tr(boss ? (defs.IsFinalStep(Run.Step) ? "Финальный босс" : "Босс стадии") : o.T == "elite" ? "Элита" : "Бой");
                    break;
                }
                case "event":
                {
                    var ev = G.EventData(o.Ev);
                    title = Json.Str(Json.Get(ev, "title")); art = EventArt(Json.Str(Json.Get(ev, "art")), false);
                    text = Loc.Tr("Что-то происходит впереди…"); tag = Loc.Tr("Событие");
                    break;
                }
                case "meet":
                {
                    var h = G.Defs.Data.Classes[o.Hero];
                    title = Loc.Tr(Json.Str(Json.Get(G.Lore.Meet(o.Hero), "title"))); art = "h/" + o.Hero;
                    text = string.IsNullOrEmpty(h.Who) ? "" : char.ToUpper(h.Who[0]) + h.Who.Substring(1); tag = Loc.Tr("Встреча");
                    break;
                }
                case "shop":
                    title = Loc.Tr(o.Last ? "Лавка у последней двери" : "Лавка Игольника"); art = "e/hedgehog";
                    text = Loc.Tr(o.Last ? "Ёж Игольник догнал тебя со своим прилавком." : "Ёж торгует всем, что нашёл в сугробах."); tag = Loc.Tr("Лавка");
                    break;
                case "chest":
                    title = Loc.Tr("Сундук-соня"); art = "i/chest2"; text = Loc.Tr("Сундук храпит. Внутри что-то звенит."); tag = Loc.Tr("Сундук");
                    break;
                default:
                    title = Loc.Tr(o.Last ? "Последний костёр" : "Костёр"); art = "i/fire";
                    text = Loc.Tr(o.Last ? "Последний привал перед дверью адресата." : "Тёплый огонь. Можно передохнуть."); tag = Loc.Tr("Привал");
                    break;
            }

            var s = boss ? 0.6667f : 0.4133f;
            var w = boss ? 200f : 124f;
            var h0 = boss ? 360f : 300f;
            var rt = Ui.Node("enc " + o.T, parent);
            rt.sizeDelta = new Vector2(w, h0);
            float padT = 128 * s, padS = 32 * s, padB = 126 * s;

            // окошко: ночное небо под рамкой, светлее в середине чуть выше центра (было ровное #262c46)
            var win = Ui.Img("window", rt, Glow.EncWindow, Color.white);
            win.rectTransform.Box(padS, padT, w - 2 * padS, h0 - padT - padB);
            var frame = Ui.Img("frame", rt, "ui2/mapcard");
            frame.rectTransform.Fill();
            if (frame.sprite) { frame.type = Image.Type.Sliced; frame.fillCenter = false; frame.pixelsPerUnitMultiplier = 1f / s; }
            else frame.color = new Color32(0x26, 0x20, 0x36, 0xFF);
            frame.raycastTarget = true;
            // #app.skin .enc.t-elite: drop-shadow(0 0 6px rgba(240, 190, 90, .75)), .t-boss: drop-shadow(0 0 10px rgba(180, 120, 240, .8)) —
            // мягкий ореол вокруг всей карточки (у drop-shadow σ равна длине: 6 и 10). Была жёсткая кайма 2–3 по краю рамки.
            // Ореол повторяет контур рамки (арку с фонарём сверху): размытая копия рамки срезами (Ui.DropGlowSliced), в 4 раза мельче.
            // Прямоугольный ореол горел золотыми углами над аркой, где у веба небо
            var pad = 0f;
            var glow = (o.T == "elite" || boss) && frame.sprite ? Ui.DropGlowSliced(frame.sprite, (boss ? 10f : 6f) / s, 4, out pad) : null;
            if (glow)
            {
                var halo = Ui.Img("halo", rt, glow, boss ? new Color32(180, 120, 240, 204) : new Color32(240, 190, 90, 191));
                halo.type = Image.Type.Sliced;
                halo.raycastTarget = false;
                halo.pixelsPerUnitMultiplier = 1f / (4 * s);
                halo.rectTransform.Fill();
                halo.rectTransform.offsetMin = new Vector2(-pad * s, -pad * s);
                halo.rectTransform.offsetMax = new Vector2(pad * s, pad * s);
                halo.rectTransform.SetAsFirstSibling();
            }

            var tagT = Ui.Label("tag", rt, tag, boss ? 16 : 13, new Color32(0xFF, 0xF1, 0xCC, 0xFF), TextAnchor.MiddleCenter).Css(boss ? 16 : 12.5f)   // .enc-tag 12.5px, у босса 16
                .Halo(0, 1, 2, Color.black).Halo(0, 0, 6, new Color(0, 0, 0, 0.8f));   // .enc-tag: 0 1px 2px #000, 0 0 6px rgba(0, 0, 0, .8)
            tagT.rectTransform.Box(0, 91 * s - 11, w, 22);

            var cw = w - 2 * padS;
            // длинное имя через дефис переносится после дефиса, как в веб-версии (uGUI сам так не умеет)
            if (!boss && title.Length > 12 && !title.Contains(" ") && title.Contains("-")) title = title.Replace("-", "-\n");
            // .enc-title: 14px (у босса 18), строки 1.05. Было 15px с lineSpacing 0.9 от строки шрифта 1.48: две строки
            // имени шли с шагом 20 вместо 14.7 (de «Kochender / Samowar»)
            var t = Ui.Label("title", rt, title, boss ? 18 : 14, new Color32(0xFF, 0xE2, 0xA0, 0xFF), TextAnchor.MiddleCenter, true).Halo(0, 2, 2, Color.black);   // .enc-title: 0 2px 2px #000
            t.rectTransform.Box(padS, padT, cw, 36);
            t.LineHeight(1.05f);
            t.Fit(10);

            var artH = boss ? 112f : 84f;
            var a = Ui.Img("art", rt, art);
            a.preserveAspect = true;
            a.rectTransform.Box(padS + 2, padT + 36, cw - 4, artH);
            if (!a.sprite) a.color = new Color(0, 0, 0, 0);
            // картинка на табличке чуть плавает (encfloat): у каждой таблички свой темп и сдвиг
            var fl = a.gameObject.AddComponent<Bob>();
            fl.InOut = true; fl.Low = 1.5f; fl.Amp = 2.5f;
            fl.Period = i == 1 ? 4.5f : i == 2 ? 4.1f : 3.8f;
            fl.Phase = i == 1 ? 1.6f : i == 2 ? 2.9f : 0f;

            var body = Ui.Label("text", rt, text, 13, Ui.Paper).Halo(0, 1, 2, Color.black);   // .enc-text: 0 1px 2px #000
            body.LineHeight(1.12f);   // .enc-text: 13px, строки 14.56 (было 13.2)
            body.rectTransform.Box(padS + 2, padT + 38 + artH, cw - 4, h0 - padB - padT - 40 - artH);
            body.Fit(9);

            // бирюзовый огонёк на фонаре рамки дышит (#app.skin .enc::after: круг 88 точек рамки с серединой на 44 от верха,
            // lampglow 4,4 / 5,2 / 3,9 с со сдвигом 0 / 1,9 / 3,1 с). Его не было: фонари на табличках стояли тусклыми
            if (frame.sprite)
            {
                var lamp = Glow.Lamp(rt, w / 2, 44 * s, 88 * s, i == 1 ? 5.2f : i == 2 ? 3.9f : 4.4f, i == 1 ? 1.9f : i == 2 ? 3.1f : 0f, true);
                lamp.sprite = Glow.EncLamp;
                lamp.color = Color.white;
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = frame;
            btn.onClick.AddListener(() =>
            {
                if (picking) return;
                picking = true;
                Boot.Instance.StartCoroutine(Pick(rt, i));
            });
            return rt;
        }

        // выбранная табличка подаётся вперёд и светится, остальные гаснут (.enc.picked и .enc.passed), и через 230 мс путь продолжается.
        // Было: соседи гасли сразу, выбранная росла без отскока, не светлела и без золотого ореола
        IEnumerator Pick(RectTransform card, int i)
        {
            var look = PickLook(card);
            for (float t = 0; t < 0.2f && card; t += Time.deltaTime)
            {
                look(t);
                yield return null;
            }
            if (card) look(1);
            yield return new WaitForSeconds(0.03f);
            Choose(i);
        }

        /// <summary>Вид выбора по времени t (с): выбранная растёт до 1,07 с отскоком (cubic-bezier(.3, 1.6, .6, 1), .2 с), светлеет
        /// (brightness 1.25) и окружается золотым ореолом drop-shadow(0 0 14px rgba(255, 214, 130, .85)) за .15 с; остальные за .2 с
        /// гаснут до .35 и сжимаются до .96. У элиты и босса своё свечение в веб-версии сильнее правила выбора (#app.skin .enc.t-elite):
        /// они только растут.</summary>
        System.Action<float> PickLook(RectTransform card)
        {
            var passed = new System.Collections.Generic.List<(RectTransform rt, CanvasGroup cg)>();
            foreach (Transform sib in card.parent)
                if (sib != card && sib.name.StartsWith("enc ")) passed.Add(((RectTransform)sib, Ui.Cg(sib.gameObject)));
            card.SetAsLastSibling();   // z-index 2: ореол ложится поверх соседей (таблички стоят без раскладки, место не меняется)
            System.Action<float> bright = null;
            Image halo = null;
            var plain = card.name != "enc elite" && card.name != "enc boss";
            var frame = card.Find("frame")?.GetComponent<Image>();
            if (plain && frame && frame.sprite)
            {
                bright = Ui.Brighten(card, 0.25f);
                var s = frame.pixelsPerUnitMultiplier > 0 ? 1f / frame.pixelsPerUnitMultiplier : 0.4133f;
                var glow = Ui.DropGlowSliced(frame.sprite, 14f / s, 4, out var pad);
                if (glow)
                {
                    halo = Ui.Img("pickglow", card, glow, new Color32(255, 214, 130, 0));
                    halo.type = Image.Type.Sliced;
                    halo.pixelsPerUnitMultiplier = 1f / (4 * s);
                    halo.rectTransform.Fill();
                    halo.rectTransform.offsetMin = new Vector2(-pad * s, -pad * s);
                    halo.rectTransform.offsetMax = new Vector2(pad * s, pad * s);
                    halo.rectTransform.SetAsFirstSibling();
                }
            }
            return t =>
            {
                if (!card) return;
                card.localScale = Vector3.one * (1 + 0.07f * Anim.Bezier(0.3f, 1.6f, 0.6f, 1f, t / 0.2f));
                var f = Anim.Ease(Mathf.Clamp01(t / 0.15f));
                bright?.Invoke(f);
                if (halo) halo.color = new Color32(255, 214, 130, (byte)Mathf.RoundToInt(217 * f));
                var q = Anim.Ease(Mathf.Clamp01(t / 0.2f));
                foreach (var (rt, cg) in passed)
                {
                    if (!rt) continue;
                    cg.alpha = 1 - 0.65f * q;
                    rt.localScale = Vector3.one * (1 - 0.04f * q);
                }
            };
        }

        /// <summary>Для снимка: средняя табличка выбрана (вид через .2 с), путь дальше не идёт.</summary>
        public void TourPick(int i) => Boot.Instance.StartCoroutine(HoldPick(i));

        IEnumerator HoldPick(int i)
        {
            yield return new WaitForSecondsRealtime(0.9f);   // таблички уже поднялись (rise .45 с и задержки по 90 мс)
            var card = i < encCards.Count ? encCards[i] : null;
            if (!card) yield break;
            picking = true;
            PickLook(card)(1);
        }
    }
}
