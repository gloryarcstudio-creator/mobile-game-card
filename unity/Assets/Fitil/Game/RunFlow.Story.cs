// События, разговор до боя, пощада после боя и встречи с героями (goEvent, goTalk, goAfter, goMeet в game.js):
// картинка или собеседник, пергамент с названием и текстом, под ним свитки-ответы.
using System;
using System.Collections.Generic;
using Fitil.Core;
using Fitil.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public sealed partial class RunFlow
    {
        sealed class Scene
        {
            public RectTransform Col, Art, Box, Scrolls;
            public LayoutElement ArtSize;
            public float ArtH, MinH = 84;
            public bool Stand;
            public EnemyAnim Live;
            public Text Title, Text, Note;
        }

        /// <summary>Столбик экрана: картинка (pic — нарисованная сцена в рамке), пергамент, свитки.
        /// Если ответов много, картинка становится ниже, и все свитки остаются над панелью героя.</summary>
        Scene StoryScene(Page p, string art, bool pic, float top, float artW, float artH, string title, string text, string note = null, float gap = 16, bool stand = false)
        {
            var sc = new Scene { ArtH = artH, MinH = stand ? 140 : 84, Stand = stand };
            // собеседник (stand) стоит на снегу: столбик прижат к низу, над панелью героя, как .scr-talk в веб-версии (отступы 66 и 104)
            sc.Col = Ui.Node("scene", p.Root).Box(0, top, 400, (stand ? 756 : 768) - top);
            sc.Col.Column(0, stand ? TextAnchor.LowerCenter : TextAnchor.UpperCenter);

            sc.Art = Ui.Node("art", sc.Col);
            sc.ArtSize = sc.Art.Pref(pic ? 330 : artW, artH);
            if (pic)
            {
                // .ev-pic-wrap: кайма 3 чернилами со скруглением 8, рисунок срезан по скруглённому краю (overflow hidden),
                // тень 0 8px 18px rgba(0,0,0,.45); золотое кольцо inset веба лежит под рисунком и не видно.
                // Было: прямые углы (RectMask2D) и четыре полоски каймы поверх рисунка
                var band = 18 * 1.25f;
                var shade = Ui.Img("shade", sc.Art, Ui.Soft, new Color(0, 0, 0, 0.45f));
                shade.raycastTarget = false;
                shade.type = Image.Type.Sliced;
                shade.pixelsPerUnitMultiplier = 16f / band;
                shade.rectTransform.Fill();
                shade.rectTransform.offsetMin = new Vector2(-band * 0.707f, -band * 0.707f - 8);
                shade.rectTransform.offsetMax = new Vector2(band * 0.707f, band * 0.707f - 8);
                Ui.Round("border", sc.Art, Ui.WebInk).Radius(8).rectTransform.Fill();
                var clip = Ui.Round("clip", sc.Art, Color.white).Radius(5);
                clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                clip.rectTransform.Fill();
                clip.rectTransform.offsetMin = new Vector2(3, 3);
                clip.rectTransform.offsetMax = new Vector2(-3, -3);
                RiseIn.On(sc.Art, 0.5f);   // .ev-pic-wrap: rise .5s
                var img = Ui.Img("pic", clip.transform, art);
                img.rectTransform.Fill();
                if (img.sprite)
                {
                    var fit = img.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fit.aspectRatio = (float)img.sprite.texture.width / img.sprite.texture.height;
                }
                else img.color = new Color32(0x1C, 0x27, 0x40, 0xFF);
            }
            else
            {
                var img = Ui.Img("img", sc.Art, art);
                img.preserveAspect = true;
                img.rectTransform.Fill();
                if (!img.sprite) img.color = new Color(0, 0, 0, 0);
                else
                {
                    p.Bg.StandOn(sc.Art);   // собеседник стоит на снегу, а не на фоне неба
                    // тень под ногами (.talk-art::before, .ev-art::before)
                    if (art.StartsWith("e/")) Ui.EnemyShade(sc.Art, art.Substring(2)); else Ui.GroundShade(sc.Art);
                }
                // собеседник-враг оживает (Art.enemyLive)
                if (art != null && art.StartsWith("e/")) LiveIn(sc, art.Substring(2));
            }

            Spacer(sc.Col, stand ? 52 : 26);   // событие: плашка на 368, как в веб-версии (было на 8 ниже)
            sc.Box = Ui.Node("box", sc.Col);
            sc.Box.Column(5, TextAnchor.UpperCenter, 28, 28, 16, 15);
            sc.Box.Pref(348);
            Ui.Frame(sc.Box, "ui2/parch", 0.47f, 4.7f, 35.7f, 4.7f, 8.5f);
            Glow.ParchLamp(sc.Box);   // v109: фонарь над пергаментом дышит тёплым светом (.ev-box::before)
            sc.Title = Ui.Label("title", sc.Box, title, 24, new Color32(0x5A, 0x2A, 0x26, 0xFF), TextAnchor.MiddleCenter, true);
            sc.Title.lineSpacing = 0.95f;
            // h2 в веб-версии чуть утолщён; жирное начертание в Unity подменяло шрифт заголовков чужим
            sc.Title.Outline(new Color32(0x5A, 0x2A, 0x26, 0xB0), 0.4f);
            // длинное название не уходит на вторую строку, а мельчает (h2.long, h2.xlong)
            if (sc.Title.preferredWidth > 224) { sc.Title.fontSize = 21; if (sc.Title.preferredWidth > 224) sc.Title.fontSize = 18; }
            sc.Title.Pref(224);
            Hud.ToastTop = 100;
            sc.Text = Ui.Label("text", sc.Box, text, 17, Ui.Ink);
            sc.Text.lineSpacing = 1.05f;
            sc.Text.Pref(292);
            if (!string.IsNullOrEmpty(note))
            {
                sc.Note = Ui.Label("note", sc.Box, "<i>" + note + "</i>", 14, new Color32(0x4A, 0x3A, 0x2A, 0xFF));
                sc.Note.Pref(292);
            }
            Spacer(sc.Col, gap);
            sc.Scrolls = Ui.Node("scrolls", sc.Col);
            sc.Scrolls.Column(stand ? 11 : 13, TextAnchor.UpperCenter);   // .scr-talk .scrolls:has(small): gap 11
            sc.Scrolls.Pref(400);
            return sc;
        }

        // живой враг вместо неподвижной картинки; прежний живой (другой враг вступил в разговор) убирается
        static void LiveIn(Scene sc, string id)
        {
            if (sc.Live) UnityEngine.Object.Destroy(sc.Live.gameObject);
            sc.Live = EnemyAnim.Make(sc.Art, id);
            var img = sc.Art.Find("img")?.GetComponent<Image>();
            if (img) img.enabled = !sc.Live;
        }

        static void Spacer(Transform parent, float h) => Ui.Node("gap", parent).Pref(1, h);

        /// <summary>Ответы на месте прежних. Картинка становится ниже, если свитки не помещаются.</summary>
        void Answers(Scene sc, IEnumerable<(string text, string hint, bool off, string why, bool glow, Action pick)> list)
        {
            Ui.Clear(sc.Scrolls);
            foreach (var a in list)
            {
                var why = a.why;
                // первый знак \u0001 или \u0002 — метка ответа за рекламу (.adtag): плашка слева в строке названия
                var tag = a.text.Length > 0 && a.text[0] <= '\u0002' ? a.text[0] : '\0';
                var b = Ui.Scroll(sc.Scrolls, tag != '\0' ? new string('\u00A0', 11) + a.text.Substring(1) : a.text, a.hint, a.pick, a.off, why != null ? () => { Sound.Sfx("deny"); Hud.Toast(Loc.Tr(why)); } : (Action)null, a.glow, 320, sc.Stand);
                if (tag == '\0') continue;
                var free = tag == '\u0002';
                var pill = Ui.Bordered("adtag", b.transform, free ? new Color32(0x4F, 0x9A, 0x54, 0xFF) : new Color32(0xF3, 0xD2, 0x7C, 0xFF), Ui.Ink, 7, 1.5f);
                pill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                // .adtag: значок рекламы 18 (i/ad) и слово 12px, поля 3 и 6; у «Бонус» значка нет
                var adIco = free ? null : Ui.Art("i/ad");
                var pl = Ui.Label("t", pill.transform, free ? Loc.Tr("Бонус") : (adIco ? "" : "▶ ") + Loc.Tr("Реклама"), 12, free ? new Color32(0xFF, 0xF4, 0xD6, 0xFF) : Ui.Ink, TextAnchor.MiddleLeft);
                var left = adIco ? 24f : 6f;
                pl.rectTransform.Fill();
                pl.rectTransform.offsetMin = new Vector2(left, 0);
                if (adIco)
                {
                    var ai = Ui.Img("ic", pill.transform, adIco, Color.white);
                    ai.preserveAspect = true;
                    ai.rectTransform.anchorMin = ai.rectTransform.anchorMax = ai.rectTransform.pivot = new Vector2(0, 0.5f);
                    ai.rectTransform.sizeDelta = new Vector2(18, 18);
                    ai.rectTransform.anchoredPosition = new Vector2(3, 0);
                }
                var pw = Mathf.Ceil(pl.preferredWidth) + left + 6;
                var prt = pill.rectTransform;
                prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0, 1);
                prt.sizeDelta = new Vector2(pw, 20);
                // плашка стоит в строке названия перед ним, и вместе они по центру свитка (inline-flex, margin-right 6).
                // Место под неё в названии — неразрывные пробелы; если название в две строки, плашка остаётся слева
                var px = 42f;
                var title = b.transform.Find("text") ? b.transform.Find("text").GetComponent<Text>() : null;
                if (title && title.text.IndexOf('\n') < 0)
                {
                    var gs = title.GetGenerationSettings(Vector2.zero);
                    var gt = title as GText;
                    // ширина как на экране: буквы GText стоят по ширинам Chrome
                    float TW(string x) { var w = gt ? gt.WebWidth(x) : -1; return w >= 0 ? w : title.cachedTextGeneratorForLayout.GetPreferredWidth(x, gs) / title.pixelsPerUnit; }
                    var rest = title.text.TrimStart('\u00A0');
                    var sp = Mathf.Max(1f, TW("\u00A0\u00A0") - TW("\u00A0"));
                    var line = new string('\u00A0', Mathf.CeilToInt((pw + 6) / sp)) + rest;
                    if (TW(line) <= 240)
                    {
                        title.text = line;
                        px = (320 - TW(line)) / 2;
                    }
                }
                prt.anchoredPosition = new Vector2(px, -8);
            }
            Boot.Instance.StartCoroutine(FitScene(sc));
        }

        System.Collections.IEnumerator FitScene(Scene sc)
        {
            yield return null;   // уничтоженные свитки уходят из раскладки только к следующему кадру
            if (!sc.Col) yield break;
            sc.ArtSize.preferredHeight = sc.ArtH;
            LayoutRebuilder.ForceRebuildLayoutImmediate(sc.Col);
            var over = LayoutUtility.GetPreferredHeight(sc.Col) - sc.Col.rect.height;
            if (over > 0)
            {
                sc.ArtSize.preferredHeight = Mathf.Max(sc.MinH, sc.ArtH - over);
                LayoutRebuilder.ForceRebuildLayoutImmediate(sc.Col);
            }
        }

        void One(Scene sc, string text, Action pick) => Answers(sc, new[] { (text, (string)null, false, (string)null, false, pick) });

        // ================= событие =================
        void Event(string id)
        {
            var p = Open();
            Bars(p);
            var ev = G.EventData(id);
            var art = EventArt(Json.Str(Json.Get(ev, "art")), true);
            var pic = art != null && art.StartsWith("pic/");
            var sc = StoryScene(p, art, pic, 86, 150, pic ? 248 : 150, Json.Str(Json.Get(ev, "title")), Loc.Fill(Json.Str(Json.Get(ev, "text"))));
            var opts = G.EventOptions(id);
            Progress.Put("events", id);
            var list = new List<(string, string, bool, string, bool, Action)>();
            for (var i = 0; i < opts.Count; i++)
            {
                var k = i;
                var o = opts[i];
                // ответ за рекламу помечен: «▶ Реклама», а с «Без рекламы» — «Бонус» (adTag)
                var text = o.Ad ? (Store.NoAds ? "\u0002" : "\u0001") + o.Text : o.Text;
                list.Add((text, o.Hint, !o.Can, o.Why, o.Ad, () => EventPick(p, sc, id, k, o.Ad ? o.Hint : null)));
            }
            Answers(sc, list);
        }

        bool adBusy;

        /// <summary>Ответ события. adFor — ответ за рекламу: сначала ролик (без рекламы — сразу), не досмотрен — награды нет.</summary>
        void EventPick(Page p, Scene sc, string id, int i, string adFor = null)
        {
            if (adFor != null)
            {
                if (adBusy) return;
                adBusy = true;
                Store.Ad(Boot.Instance, seen =>
                {
                    adBusy = false;
                    if (!seen) { Hud.Toast(Store.AdNote ?? Loc.Tr("Реклама не досмотрена, награды нет")); return; }
                    if (!Store.NoAds) Progress.StatAdd("ads");
                    if (sc.Col) EventPick(p, sc, id, i);
                }, adFor);
                return;
            }
            var hp0 = Run.Hp;
            var gold0 = Run.Gold;
            var res = G.EventAct(id, i);
            if (res.Prompt != DeckPrompt.None)
            {
                // выбор карты: отмена возвращает к тем же ответам, выбор ведёт дальше по пути
                Prompt(res.Prompt, res.PromptCost, ok => { if (ok) { Save(P("next")); AfterPrompt(res.Prompt, Next); } });
                return;
            }
            sc.Text.text = res.Text;
            After(p, hp0, gold0);
            if (res.Fight != null)
            {
                Save(P("fight", res.Fight));
                Ui.Clear(sc.Scrolls);
                Delay(0.6f, () => Fight(res.Fight, res.FightTier));
                return;
            }
            Save(P("next"));
            One(sc, Loc.Tr("Дальше"), Next);
        }

        // ================= разговор до боя =================
        void Talk(string id, string tier)
        {
            Save(P("talk", id, tier));
            Progress.Codex("e", id);
            var p = Open();
            Bars(p);
            var e = defs.Enemies[id];
            var boss = e.Tier == "boss";
            var sc = StoryScene(p, "e/" + id, false, 66, boss ? 320 : 260, boss ? 310 : 290, e.Name,
                Quote(G.TalkLine(id)), G.TieNote(id) is string n && n != "" ? Loc.Tr(n) : null, 14, true);
            var list = new List<(string, string, bool, string, bool, Action)>();
            foreach (var o in G.TalkOptions(id, tier))
            {
                var k = o.K;
                list.Add((Loc.Tr(o.Text), o.Hint, !o.Can, o.Why, o.Secret, () => TalkPick(p, sc, id, tier, k)));
            }
            Answers(sc, list);
        }

        static string Quote(string t) => Loc.Tr("«{t}»", ("t", Loc.Tr(t ?? "")));

        void TalkPick(Page p, Scene sc, string id, string tier, string k)
        {
            var hp0 = Run.Hp;
            var gold0 = Run.Gold;
            var res = G.TalkChoose(id, tier, k, out var quoteIt);
            if (res.Fight != null && string.IsNullOrEmpty(res.Text)) { Fight(res.Fight, tier); return; }
            sc.Text.text = quoteIt ? Loc.Tr("«{t}»", ("t", res.Text)) : res.Text;
            if (sc.Note) sc.Note.gameObject.SetActive(false);
            if (res.Fight != null && res.Fight != id)
            {
                sc.Title.text = defs.Enemies[res.Fight].Name;
                var img = sc.Art.Find("img")?.GetComponent<Image>();
                if (img) img.sprite = Ui.Art("e/" + res.Fight);
                LiveIn(sc, res.Fight);
            }
            After(p, hp0, gold0);
            if (res.Next == "fight") { Save(P(tier, res.Fight)); One(sc, Loc.Tr("В бой"), () => Fight(res.Fight, tier)); }
            else if (res.Next == "bossrelic") { Save(P("bossrelic")); One(sc, Loc.Tr("Дальше"), () => BossRelic()); }
            else { Save(P("next")); One(sc, Loc.Tr("Дальше"), Next); }
        }

        // ================= пощада после боя =================
        void Plea(string id, string tier)
        {
            Save(P("after", id, tier));
            var p = Open();
            Bars(p);
            var e = defs.Enemies[id];
            var boss = e.Tier == "boss";
            var sc = StoryScene(p, "e/" + id, false, 66, boss ? 320 : 260, boss ? 310 : 290, e.Name, Quote(G.PleaLine(id)), null, 14, true);
            // побеждённый враг стоит чуть накренившись (.talk-art.beaten)
            var still = sc.Art.Find("img");
            if (still) still.localRotation = Quaternion.Euler(0, 0, 7);
            if (sc.Live)
            {
                sc.Live.transform.localRotation = Quaternion.Euler(0, 0, 5);
                sc.Live.transform.localScale = Vector3.one * 0.95f;
            }
            Answers(sc, new (string, string, bool, string, bool, Action)[]
            {
                (Loc.Tr("Пощадить"), Loc.Tr(tier == "boss" ? "Враг отдаст талисман" : "Враг оставит подарок"), false, null, false, () => PleaPick(p, sc, id, tier, true)),
                (Loc.Tr("Забрать всё"), Loc.Tr("Монет в полтора раза больше, но враг запомнит обиду"), false, null, false, () => PleaPick(p, sc, id, tier, false)),
            });
        }

        void PleaPick(Page p, Scene sc, string id, string tier, bool spare)
        {
            var hp0 = Run.Hp;
            var gold0 = Run.Gold;
            sc.Text.text = G.AfterChoose(id, tier, spare);
            Save(P("afterdone", null, tier));
            After(p, hp0, gold0);
            One(sc, Loc.Tr("Дальше"), () => { if (tier == "boss") BossRelic(); else Reward(tier); });
        }

        // ================= встреча с героем =================
        void Meet(string h)
        {
            var p = Open("meet");
            Bars(p);
            var m = G.Lore.Meet(h);
            var sc = StoryScene(p, "h/" + h, false, 66, 220, 290, Loc.Tr(Json.Str(Json.Get(m, "title"))), Loc.Tr(Json.Str(Json.Get(m, "text"))), null, 14, true);
            MeetAnswers(p, sc, h);
        }

        void MeetAnswers(Page p, Scene sc, string h)
        {
            var list = new List<(string, string, bool, string, bool, Action)>();
            foreach (var o in G.MeetOptions(h))
            {
                var op = o;
                list.Add((Loc.Tr(o.Text), o.Hint, !o.Can, o.Why, o.Secret, () => MeetPick(p, sc, h, op, false)));
            }
            Answers(sc, list);
        }

        void MeetPick(Page p, Scene sc, string h, Option o, bool picked)
        {
            // карту для улучшения выбирают до платы: отмена возвращает к ответам
            if (!picked && G.MeetNeedsUpgrade(o))
            {
                Prompt(DeckPrompt.Upgrade, 0, ok => { if (ok) MeetPick(p, sc, h, o, true); });
                return;
            }
            var hp0 = Run.Hp;
            var gold0 = Run.Gold;
            sc.Text.text = G.MeetChoose(h, o);
            Save(P("next"));
            After(p, hp0, gold0);
            One(sc, Loc.Tr("Дальше"), Next);
        }
    }
}
