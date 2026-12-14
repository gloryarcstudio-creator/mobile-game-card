// Экран боя (renderCombat, renderHand и анимации боя в game.js).
// Бой считается в Fitil.Core.Combat сразу целиком; экран проигрывает его события по очереди:
// всплывающие числа, удары, паузы. Полоски здоровья и защита берутся из снимка в каждом событии,
// поэтому меняются вместе с ударами, а не сразу после розыгрыша.
// Места частей экрана — как в веб-версии (экран 400×860): верх привязан к верху, рука и панель героя — к низу.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Fitil.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fitil.Game
{
    public sealed class CombatScreen : MonoBehaviour
    {
        public Combat C { get; private set; }
        Defs defs;
        Action<CombatEnd> done;
        bool busy;
        int evAt;
        int selected = -1;
        float speed = Settings.Fast ? 0.5f : 1f;   // доля длительности пауз из боя (настройка «Анимации: быстрые» — вдвое короче)

        RectTransform root, back, hand, fxLayer, intentRow, eStatus, hStatus;
        RectTransform enemyBox, heroBar;
        Image enemyShade;
        Image enemyImg, eFill, eTrail, hFill, hTrail, flash, vignette;
        GameObject lowEdges, lowRing, rageGlow, endGlow, orbGlow;
        Squash squash;
        Text eName, eHpText, hHpText, energyText, drawText, discText, stepText, sayText;
        GameObject eBlock, hBlock, sayBubble;
        Text eBlockText, hBlockText;
        Image[] pips;
        Sprite pipOn;
        Button endBtn;
        readonly List<CardView> cards = new List<CardView>();
        Vector2 enemyHome;
        EnemyAnim live;                 // живой враг (раскадровки); null — неподвижная картинка
        FxPlayer fx;                    // нарисованные эффекты боя
        RectTransform faceRt, lampRt, orbRt;
        bool dying;
        float animSpeed = Settings.AnimSpeed;   // скорость нарисованных движений (2 — быстрые анимации)
        public bool Busy => busy;
        // Полоса здоровья (hpMove в game.js, hpmove в style.css): заливка доходит до нового значения за 0.28 с,
        // светлый след потерянного здоровья ждёт 0.26 с и догоняет её за 0.52 с; в быстром бою всё вдвое скорее
        sealed class Gauge
        {
            public Image Fill, Trail;
            float fFrom, fTo, tFrom, tTo, t0 = -10, k = 1;
            bool init;

            float FillNow(float now) => Mathf.Lerp(fFrom, fTo, Anim.EaseOut(Mathf.Clamp01((now - t0) / (0.28f * k))));
            float TrailNow(float now) => Mathf.Lerp(tFrom, tTo, Anim.EaseOut(Mathf.Clamp01((now - t0 - 0.26f * k) / (0.52f * k))));

            public void Set(float v, float speed)
            {
                var now = Time.time;
                if (!init) { init = true; fFrom = fTo = tFrom = tTo = v; Step(); return; }
                if (Mathf.Abs(v - fTo) < 0.0005f) return;
                var f = FillNow(now);
                var t = Mathf.Max(TrailNow(now), f);
                k = 1 / Mathf.Max(0.1f, speed);
                fFrom = f; fTo = v;
                tFrom = v < t ? t : v; tTo = v;   // лечение следа не оставляет
                t0 = now;
            }

            public void Step()
            {
                if (!Fill) return;
                var now = Time.time;
                var f = FillNow(now);
                Fill.rectTransform.anchorMax = new Vector2(f, 1);
                Fill.enabled = f > 0.001f;
                if (!Trail) return;
                var t = TrailNow(now);
                Trail.rectTransform.anchorMax = new Vector2(t, 1);
                Trail.enabled = t > f + 0.001f;
            }
        }
        readonly Gauge eBar = new Gauge(), hBar = new Gauge();
        readonly System.Random uiRnd = new System.Random();

        public static CombatScreen Show(Defs defs, RunState run, string enemyId, string tier, CombatSetup setup, Action<CombatEnd> done)
        {
            var go = new GameObject("CombatScreen");
            go.transform.SetParent(Boot.Instance.transform, false);
            var s = go.AddComponent<CombatScreen>();
            s.defs = defs;
            s.done = done;
            s.C = new Combat(defs, run);
            s.tier = tier;
            chgMem.Clear(); chgSeq.Clear(); chgNth.Clear();
            s.Build(enemyId);
            s.C.Start(enemyId, tier, setup ?? new CombatSetup());
            s.StartCoroutine(s.Replay(true));
            s.ZoneIn();
            return s;
        }

        // появление врага в начале боя (zonein в style.css): через 0,35 с проявляется и поднимается на 24 точки за 0,6 с
        void ZoneIn()
        {
            // вместе с врагом проявляется вся его зона: намерения, имя, полоса здоровья, статусы (.enemy-zone)
            var parts = new List<(RectTransform rt, Vector2 home, CanvasGroup cg)>();
            foreach (Transform ch in root)
            {
                if (ch.name != "intent" && ch.name != "nameplate" && ch.name != "hp" && ch.name != "eblk" && ch.name != "estatus") continue;
                var cg = ch.gameObject.GetComponent<CanvasGroup>() ?? Ui.Cg(ch.gameObject);
                parts.Add(((RectTransform)ch, ((RectTransform)ch).anchoredPosition, cg));
            }
            var still = enemyImg.color;
            Action<float> set = k =>
            {
                foreach (var (rt, home, cg) in parts)
                {
                    if (!rt) continue;
                    cg.alpha = dying ? 1 : k;
                    // ряд статусов врага в плотном виде стоит выше своего места (EHome): появление не должно его сбрасывать
                    rt.anchoredPosition = (rt == eStatus ? EHome : home) + new Vector2(0, dying ? 0 : -24 * (1 - k));
                }
                if (!enemyBox || dying) return;
                enemyBox.anchoredPosition = enemyHome + new Vector2(0, -24 * (1 - k));
                if (live) live.Alpha = k; else enemyImg.color = new Color(still.r, still.g, still.b, still.a * k);
            };
            set(0);
            Anim.Run(this, 0.6f, p => set(Anim.Ease(p)), 0.35f);
        }

        /// <summary>Бой закрыт и будет удалён в конце кадра (Destroy не мгновенный).</summary>
        internal bool Gone;

        void OnDestroy()
        {
            if (root) Destroy(root.gameObject);
            if (back) Destroy(back.gameObject);
        }

        // ================= построение =================
        void Build(string enemyId)
        {
            var boot = Boot.Instance;
            back = Ui.Node("combat back", boot.Back).Fill();
            root = Ui.Node("combat", boot.Safe).Fill();
            boot.ScreenIn("combat");
            // нажатие мимо карт снимает выбор
            Ui.Hit("tap", root, () => { if (!busy) Select(-1); }).GetComponent<RectTransform>().Fill();

            BuildTop();
            BuildEnemy(enemyId);
            BuildHeroBar();

            // .hstatus: 26 высотой с 526 (низ в 308 от края), значки через 4. Ряд был 24 с 530: значки растягивались до него
            // и стояли на 3 ниже
            hStatus = Ui.Node("hstatus", root).Box(8, 526, 384, 26, 0);
            CenterPivot(hStatus);
            hPos = hStatus.anchoredPosition;
            Row(hStatus, TextAnchor.MiddleCenter, 4 + 3);   // .hstatus: justify-content center, gap 4 между рамками (кайма 1.5 снаружи плашек)

            hand = Ui.Node("hand", root).Box(0, 560, 400, 200, 0);

            fxLayer = Ui.Node("fx", root).Fill();
            flash = Ui.Img("flash", fxLayer, null, new Color(1, 0.85f, 0.5f, 0));
            flash.rectTransform.Fill();
            // удар по герою: красные края экрана вспыхивают и тают (#app.redflash::after), а не весь экран краснеет
            vignette = Ui.Img("hurt", fxLayer, Glow.Edges, new Color32(200, 40, 40, 0));
            vignette.raycastTarget = false;
            vignette.rectTransform.Fill();
            // мало здоровья: красные края экрана (.scr-combat:has(.herobar.low)::after)
            var edges = Ui.Img("lowedges", fxLayer, Glow.Edges, new Color32(190, 20, 10, 140));
            edges.raycastTarget = false;
            edges.rectTransform.Fill();
            Breath.On(edges, 0.15f, 1, 1.1f);
            lowEdges = edges.gameObject;
            lowEdges.SetActive(false);
            fx = FxPlayer.On(fxLayer);
            fx.Targets["enemy"] = enemyBox;
            fx.Targets["hero"] = faceRt;
            fx.Targets["lamp"] = lampRt;
            fx.Targets["energy"] = orbRt;
            FxPlayer.Warm("bonk", "shield", "claw");
            Ui.FlameArt(1.4f, out _);   // огонёк «Вспышки» рисуется заранее, а не в миг вспышки
            fx.Shake = p => { if (!dying) StartCoroutine(ZoneShake(p)); };
            fx.Tint = (c, s) => StartCoroutine(EnemyTint(c, s));

        }

        void BuildTop()
        {
            // узкая полоса боя (.topbar.slim): тёмная рамка с золотой каймой, а не резная панель карты пути
            var bar = Ui.Img("topbar", root, null, new Color(0, 0, 0, 0));
            bar.rectTransform.Box(3, 3, 394, 46);
            var frame = Ui.Frame(bar.rectTransform, "ui2/btn_dark", 13f / 24f);
            if (!frame.sprite) frame.color = new Color32(20, 24, 38, 220);
            var relics = Ui.Node("relics", bar.transform);
            relics.Box(14, 8.5f, 260, 29);
            var x = 0f;
            // последние талисманы и кнопка «+N» со всем списком (relicIcons(6)); кайма по редкости, нажатие говорит, что талисман делает
            var all = C.Run.Relics;
            var skip = all.Count > 6 ? all.Count - 5 : 0;
            for (var i = skip; i < all.Count; i++)
            {
                var id = all[i];
                var def = defs.Relics.TryGetValue(id, out var rd) ? rd : null;
                var chip = RelicRing(relics, x, def != null ? Hud.TierRim(def.Tier) : RelicGold, def?.Tier);
                var r = Ui.Img("ic", chip.transform, "r2/" + id);
                r.preserveAspect = true;
                r.rectTransform.Fill();
                r.rectTransform.offsetMin = new Vector2(4.5f, 4.5f);
                r.rectTransform.offsetMax = new Vector2(-4.5f, -4.5f);
                if (def != null)
                {
                    var hit = Ui.Hit("tip", chip.transform, () => { Sound.Sfx("click"); Tip.Show(chip.rectTransform, def.Desc, def.Name); });
                    ((RectTransform)hit.transform).Fill();
                }
                x += 37;
            }
            if (skip > 0)
            {
                var m = RelicRing(relics, x, RelicGold, null);
                Ui.Label("n", m.transform, "+" + skip, 13, Ui.GoldHi, TextAnchor.MiddleCenter, true).rectTransform.Fill();
                var hit = Ui.Hit("relics", m.transform, () => { Sound.Sfx("click"); Hud.ShowRelics(defs, C.Run); });
                ((RectTransform)hit.transform).Fill();
            }
            var max = defs.MaxSteps;
            stepText = Ui.Label("step", bar.transform, StepLabel(max), 15, Ui.GoldHi, TextAnchor.MiddleRight, true).Halo(0, 1, 2, Color.black);   // .stepl: 0 1px 2px #000
            stepText.rectTransform.Box(198, 8, 180, 30);
        }

        static readonly Color32 RelicGold = new Color32(0xD8, 0xA9, 0x4A, 0xFF);   // var(--gold)

        // .topbar.slim .relic: круг 29 вместе с каймой 2 цвета редкости, поле #262d45, значок 20 (поля 2,5), у редкости от
        // необычной мягкое свечение (box-shadow 0 0 6..9px). Было: кайма 1,2 снаружи круга 29 и значок 23, всё на 15% крупнее
        static Image RelicRing(Transform parent, float x, Color32 rim, string tier)
        {
            var (glow, blur) = tier switch
            {
                "uncommon" => (new Color32(110, 220, 140, 115), 6f),
                "rare" => (new Color32(110, 180, 255, 128), 6f),
                "epic" => (new Color32(190, 130, 255, 153), 7f),
                "legendary" => (new Color32(255, 170, 60, 204), 9f),
                "boss" => (new Color32(255, 210, 120, 153), 7f),
                _ => (default(Color32), 0f),
            };
            if (blur > 0)
            {
                // тень круга с размытием blur: на краю половина силы, через blur/2 около 0,16, через blur почти ничего
                var R = 14.5f + blur;
                var sp = Glow.Radial("relicglow" + blur, new[] { 0f, 14.5f / R, (14.5f + blur / 2) / R, 1f }, new[] { 1f, 0.5f, 0.16f, 0f });
                var g = Ui.Img("glow", parent, sp, glow);
                g.raycastTarget = false;
                g.rectTransform.Box(x - blur, -blur, 29 + 2 * blur, 29 + 2 * blur);
            }
            var ring = Ui.Img("r", parent, Ui.Circle, rim);
            ring.rectTransform.Box(x, 0, 29, 29);
            var fill = Ui.Img("f", ring.transform, Ui.Circle, new Color32(0x26, 0x2D, 0x45, 0xFF));
            fill.raycastTarget = false;
            fill.rectTransform.Fill();
            fill.rectTransform.offsetMin = new Vector2(2, 2);
            fill.rectTransform.offsetMax = new Vector2(-2, -2);
            return ring;
        }

        string tier;
        string StepLabel(int max) => tier == "boss" ? Loc.Tr(defs.IsFinalStep(C.Run.Step) ? "Финал" : "Босс стадии") : Loc.Tr("Уровень {a}/{b}", ("a", C.Run.Step + 1), ("b", max));

        void BuildEnemy(string enemyId)
        {
            intentRow = Ui.Node("intent", root).Box(0, 66, 400, 42);
            Row(intentRow, TextAnchor.MiddleCenter, 14);   // .intent gap 10 между рамками; кайма 2 рисуется снаружи плашек

            // рамка врага (.enemy): у босса шире и выше
            var boss = tier == "boss";
            enemyBox = boss ? Ui.Node("enemy", root).Box(40, 106, 320, 300) : Ui.Node("enemy", root).Box(75, 120, 250, 260);
            enemyHome = enemyBox.anchoredPosition;
            // тень под ногами (.enemy::before): дышит, трясётся и тает вместе с врагом
            enemyShade = Ui.EnemyShade(enemyBox, enemyId);
            // фон опускается врагу под ноги: снег с картинки встаёт под ним (groundCam в веб-версии).
            // Метка неподвижная: сам враг трясётся и делает выпады, фон за ним ходить не должен
            var feet = boss ? Ui.Node("feet", root).Box(40, 405, 320, 1) : Ui.Node("feet", root).Box(75, 379, 250, 1);
            var bgArt = Boot.BgFor(defs, C.Run.Step);
            GroundBg.Make(back, bgArt, Boot.FeetOf(bgArt), feet);
            // свет сцены слегка тонирует врага под вечер, закат или ночь (data-light в style.css)
            sceneTint = bgArt.Contains("night") || bgArt.Contains("final") ? new Color(0.82f, 0.83f, 0.87f)
                : bgArt.Contains("outskirts") ? new Color(0.9f, 0.88f, 0.85f)
                : bgArt.Contains("sunset") ? new Color(0.99f, 0.93f, 0.82f)
                : bgArt.Contains("town_mid") ? new Color(0.99f, 0.97f, 0.93f) : Color.white;
            enemyImg = Ui.Img("art", enemyBox, "e/" + enemyId);
            EnemyAnim.Stand(enemyImg, enemyId, boss ? 300 : 250);
            enemyImg.raycastTarget = true;
            // нажатие на врага разыгрывает выбранную карту
            var hit = enemyImg.gameObject.AddComponent<Button>();
            hit.transition = Selectable.Transition.None;
            hit.onClick.AddListener(() => { if (!busy && selected >= 0) Play(selected); });
            if (!enemyImg.sprite) enemyImg.color = new Color(0, 0, 0, 0);
            // живой враг рисуется поверх, неподвижная картинка остаётся невидимой целью для нажатия
            live = EnemyAnim.Make(enemyBox, enemyId);
            if (live) enemyImg.color = new Color(1, 1, 1, 0);
            SetTint(Color.white);
            // враг без своей раскадровки тихо дышит (.enemy: breathe 2.6s); у живого дыхание уже в кадрах
            if (!live && enemyImg.sprite) squash = enemyImg.gameObject.AddComponent<Squash>();

            // реплика врага: светлая плашка слева над ним (.saybub)
            // пузырь с фонарём, как у ежа в лавке, но отражён: хвостик смотрит на врага (.saybub 172 в ширину)
            var sb = Ui.Node("say", root).Box(10, 108, 172, 52);
            sayBubble = sb.gameObject;
            // поля как в веб-версии (v107: padding 9px 18px 8px), иначе строка встаёт на завитки рамки
            sb.Column(0, TextAnchor.MiddleCenter, 18, 18, 9, 8);
            sb.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sf = Ui.Frame(sb, "ui2/bubble", 0.33f, 0, 18.2f, 0, 20.8f);
            if (sf.sprite) sf.rectTransform.localScale = new Vector3(-1, 1, 1);
            else { sf.sprite = Ui.RoundSprite; sf.type = Image.Type.Sliced; sf.color = new Color32(250, 240, 214, 242); }
            sayText = Ui.Label("text", sb, "", 15, Ui.Ink);
            sayText.Pref(136);
            sayBubble.SetActive(false);

            var plate = Ui.Round("nameplate", root, new Color32(20, 24, 38, 150)).Radius(12);
            plate.rectTransform.Box(107, 402, 186, 31);
            eName = Ui.Label("name", plate.transform, defs.Enemies[enemyId].Name, 20, new Color32(0xF6, 0xEC, 0xD2, 0xFF), TextAnchor.MiddleCenter, true).Halo(0, 2, 4, Color.black).Fit(10);   // .ename: 0 2px 4px #000
            eName.rectTransform.Fill();
            // у босса и элиты за именем метка (.ename i): «Босс», «Финал», «Элита»
            var foeTier = defs.Enemies[enemyId].Tier;
            var tierTag = foeTier == "boss" ? Loc.Tr(defs.IsFinalStep(C.Run.Step) ? "Финал" : "Босс") : foeTier == "elite" ? Loc.Tr("Элита") : null;
            if (tierTag != null)
            {
                var pill = Ui.Round("tier", plate.transform, new Color32(0xA0, 0x74, 0x2A, 0xFF)).Radius(6);
                var pt = Ui.Label("t", pill.transform, tierTag, 12, new Color32(0xF6, 0xEC, 0xD2, 0xFF), TextAnchor.MiddleCenter, true);
                pt.rectTransform.Fill();
                var tw = pt.preferredWidth + 12;
                var pw = Mathf.Clamp(eName.preferredWidth + 24 + 6 + tw, 186, 320);
                plate.rectTransform.Box(200 - pw / 2, 402, pw, 31);
                eName.rectTransform.offsetMin = new Vector2(8, 0);
                eName.rectTransform.offsetMax = new Vector2(-(tw + 12), 0);
                var prt = pill.rectTransform;
                prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(1, 0.5f);
                prt.sizeDelta = new Vector2(tw, 18);
                prt.anchoredPosition = new Vector2(-8, 0);
            }

            Bar(root, 50, 437, 300, 16, out eFill, out eTrail, out eHpText, false);

            // .eblk: 32×32, left -16, top -10 от рамки .ehp (бордюр 2): 36, 429
            eBlock = Badge(root, "eblk", 36, 429, 32, out eBlockText);

            eStatus = Ui.Node("estatus", root).Box(4, 459, 392, 22);
            CenterPivot(eStatus);
            ePos = eStatus.anchoredPosition;
            Row(eStatus, TextAnchor.MiddleCenter, 4 + 3);   // gap 4 между рамками, кайма снаружи плашек
        }

        void BuildHeroBar()
        {
            heroBar = Ui.Node("herobar", root).Box(0, 768, 400, 92, 0);
            Ui.Img("dim", heroBar, Ui.Fade, new Color32(14, 16, 28, 204)).rectTransform.Fill();
            var bg = Ui.Img("bg", heroBar, "ui2/herobar");
            bg.rectTransform.Fill();
            if (!bg.sprite) bg.color = new Color32(20, 24, 38, 235);

            if (bg.sprite) Hud.HeroLamps(heroBar);
            var face = Ui.HeroFace("face", heroBar, C.Run.Cls);
            face.rectTransform.Box(9, 20, 65, 65);
            faceRt = face.rectTransform;
            // копии лица с фильтрами вспышек считаются заранее, чтобы первый удар не запинался
            if (Ui.Art("h/" + C.Run.Cls + "_face") is Sprite fs)
                foreach (var f in new[] { LungeFilter, GuardFilter, HurtFilter }) Ui.Filter(fs, f);

            // Огоньки лампы
            var lamp = Ui.Node("flame", heroBar).Box(86, 8, 90, 23);
            lampRt = lamp;
            pips = new Image[C.FlameMaxNow];
            // Огонёк — рисунок Art.flame() веб-версии (оранжевый язык с жёлтой серединкой), не рисованная i/flame_pip
            pipOn = Ui.VecFlame;
            // плашка под Огоньками (#app.skin .herobar .lamp): rgba(20, 16, 28, .85) — сквозь неё видны завитки панели,
            // кайма 1.5 #b8893a, поля 1/6, Огоньки 19 через 2. Была непрозрачной с каймой 1.2
            var lampBg = Ui.Round("plate", lamp, new Color32(20, 16, 28, 217)).Radius(12);
            lampBg.rectTransform.Box(0, 0, pips.Length * 21 + 13, 24);
            var lampRim = Ui.Rim("rim", lampBg.transform, new Color32(0xB8, 0x89, 0x3A, 0xFF), 12, 1.5f);
            lampRim.rectTransform.Fill();
            for (var i = 0; i < pips.Length; i++)
            {
                var p = Ui.Img("pip", lamp, pipOn, Color.white);
                p.preserveAspect = true;
                p.rectTransform.Box(7.5f + i * 21, 2.5f, 19, 19);
                Anim.Center(p.rectTransform);
                // горящий Огонёк подрагивает, как пламя (.pip.on: flicker .9s)
                var wob = p.gameObject.AddComponent<Wobble>();
                wob.Phase = i * 0.37f;
                wob.enabled = false;
                pips[i] = p;
            }
            // нажатие на лампу объясняет Огоньки с учётом талисманов
            var lampHit = Ui.Hit("tip", lamp, () => { Sound.Sfx("click"); Tip.Show(lampRt, LampTip()); });
            ((RectTransform)lampHit.transform).Fill();

            Bar(heroBar, 108, 50, 110, 19, out hFill, out hTrail, out hHpText, true);
            // .hblk: 34×34 у правого конца полосы здоровья (right -10, top -12 от .hpbar 108, 50, 110×19), а не у сердца
            hBlock = Badge(heroBar, "hblk", 108 + 110 + 10 - 34, 50 - 12, 34, out hBlockText);

            // шар энергии нарисован на самой панели героя: поверх только число
            var barArt = Ui.Art("ui2/herobar");
            var orb = Ui.Img("energy", heroBar, barArt ? null : Ui.Circle, barArt ? new Color(0, 0, 0, 0) : (Color)new Color32(0x1F, 0x8D, 0x88, 0xFF));
            orb.rectTransform.Box(238, 38, 44, 44);
            orbRt = orb.rectTransform;
            // пока энергия есть, стекло шара дышит бирюзовым светом изнутри (orbbreath)
            var og = Ui.Img("orbglow", orb.transform, Glow.Orb, new Color32(155, 255, 237, 255));
            og.raycastTarget = false;
            og.rectTransform.Fill();
            og.rectTransform.offsetMin = new Vector2(-1, -1);
            og.rectTransform.offsetMax = new Vector2(1, 1);
            Breath.On(og, 0.25f, 1, 2.4f);
            orbGlow = og.gameObject;
            energyText = EnergyLabel(orb.transform, 23, Color.white);

            drawRt = Pile("draw", out drawText);
            discRt = Pile("disc", out discText);
            // нажатие на стопку показывает её карты (pile-draw, pile-disc); зона нажатия выше самой плашки
            drawHitRt = (RectTransform)Ui.Hit("draw hit", heroBar, () => { if (!busy) RunFlow.Current?.ShowPile(C.Draw, Loc.Tr("Осталось в колоде")); }).transform;
            discHitRt = (RectTransform)Ui.Hit("disc hit", heroBar, () => { if (!busy) RunFlow.Current?.ShowPile(C.Disc, Loc.Tr("Сброс")); }).transform;
            // колода появляется только при начале боя (Draw пока null), точные числа ставит RenderAll
            SetPiles(C.Draw?.Count ?? 0, C.Disc.Count);

            endBtn = Ui.Btn("end", heroBar, Loc.Tr("Конец<br>хода").Replace("<br>", "\n"), EndTurn, 14, barArt);
            ((RectTransform)endBtn.transform).Box(297, 40, 76, 40);
            var endText = endBtn.GetComponentInChildren<Text>();
            endText.color = new Color32(0xA8, 0xF5, 0xE6, 0xFF);
            EndHalo(endText, false);   // .herobar .btn.end: 0 1px 2px #000
            // .btn.end: обычная (не жирная, font-weight 400) подпись заглавным шрифтом в две тесные строки (line-height 1.05).
            // Жирная выходила на треть шире и ярче, чем в веб-версии
            // .herobar .btn.end 13.5px, строки 13.5 (в вебе line-height 13.5px): было 14 с шагом 14, вторая строка на 1 ниже
            endText.Css(13.5f).LineHeight(1f);
            // в руке есть карты, но ни одну нельзя сыграть: кнопка мягко дышит светом (endglow)
            var eg = Ui.Img("endglow", endBtn.transform, Glow.EndGlow, new Color32(120, 255, 225, 255));
            eg.raycastTarget = false;
            eg.rectTransform.Fill();
            eg.rectTransform.offsetMin = new Vector2(-9, -7);
            eg.rectTransform.offsetMax = new Vector2(9, 7);
            eg.rectTransform.SetAsFirstSibling();
            Breath.On(eg, 0.25f, 1, 1.5f);
            endGlow = eg.gameObject;
            endGlow.SetActive(false);
        }

        RectTransform drawRt, discRt, drawHitRt, discHitRt;
        bool endStuck;

        /// <summary>Тень подписи «Конец хода»: 0 1px 2px #000, а когда ходить нечем — ещё бирюзовое свечение 0 0 8px .9.</summary>
        void EndHalo(Text t, bool stuck)
        {
            endStuck = stuck;
            var s = t.GetComponent<SoftShadow>();
            if (s) s.Clear();
            t.Halo(0, 1, 2, Color.black);
            if (stuck) t.Halo(0, 0, 8, new Color(120 / 255f, 1f, 225 / 255f, 0.9f));
        }

        // стопка (#app.skin .herobar .pile): rgba(20, 16, 28, .88), кайма 1.5 #b8893a, скругление 9; ширина по надписи.
        // Были плашки постоянной ширины 56 и 54: «Odrzucone 0», «버린 카드 0» вылезали за край
        RectTransform Pile(string name, out Text text)
        {
            var plate = Ui.Round(name, heroBar, new Color32(20, 16, 28, 224)).Radius(9);
            Ui.Rim("rim", plate.transform, new Color32(0xB8, 0x89, 0x3A, 0xFF), 9, 1.5f).rectTransform.Fill();
            text = Ui.Label("t", plate.transform, "", 11, Ui.Paper).Css(11.5f).OneLine();   // .pile 11.5px: без тени
            text.rectTransform.Fill();
            return plate.rectTransform;
        }

        // .piles: прижаты вправо (right 10), между ними 4; поля 7 и кайма 1.5 по бокам
        void SetPiles(int draw, int disc)
        {
            drawText.text = Loc.Tr("Колода") + " <b>" + Ui.Paint(draw.ToString(), Ui.GoldHi) + "</b>";
            discText.text = Loc.Tr("Сброс") + " <b>" + Ui.Paint(disc.ToString(), Ui.GoldHi) + "</b>";
            if (!drawRt || !discRt) return;
            float wDisc = Mathf.Ceil(discText.preferredWidth) + 17, wDraw = Mathf.Ceil(drawText.preferredWidth) + 17;
            discRt.Box(390 - wDisc, 4, wDisc, 18);
            drawRt.Box(390 - wDisc - 4 - wDraw, 4, wDraw, 18);
            discHitRt.Box(390 - wDisc - 2, 0, wDisc + 5, 30);
            drawHitRt.Box(390 - wDisc - 4 - wDraw - 2, 0, wDraw + 4, 30);
        }

        /// <summary>Полоска здоровья: тёмное ложе, светлый «след» убывающего здоровья, красная заливка и число.</summary>
        static void Bar(Transform parent, float x, float y, float w, float h, out Image fill, out Image trail, out Text text, bool hero)
        {
            // .ehp: кайма цвета чернил 2 точки внутри полоски (border-box 16), тёмное ложе, заливка 12 со скруглением 6.
            // .herobar .hpbar (#app.skin): ни ложа, ни каймы, пустую часть полоски рисует сама панель героя.
            // Раньше у обеих было ложе #2a1a20 и кайма Outline в 1 точку снаружи, заливка во всю высоту
            var bed = Ui.Round("hp", parent, hero ? new Color(0, 0, 0, 0) : (Color)new Color32(0x17, 0x12, 0x1F, 0xFF)).Radius(h / 2);
            bed.rectTransform.Box(x, y, w, h);
            var inner = bed.rectTransform;
            if (!hero)
            {
                var mid = Ui.Round("bed", bed.transform, new Color32(0x2A, 0x1A, 0x20, 0xFF)).Radius(h / 2 - 2);
                inner = mid.rectTransform.Fill();
                inner.offsetMin = new Vector2(2, 2);
                inner.offsetMax = new Vector2(-2, -2);
            }
            var r = hero ? 9f : h / 2 - 2;
            trail = Ui.Round("trail", inner, Color.white).Radius(r);
            trail.rectTransform.Fill();
            VGrad.Trail(trail);
            fill = Ui.Round("fill", inner, Color.white).Radius(r);
            fill.rectTransform.Fill();
            if (hero) VGrad.HeroHp(fill, h);
            else VGrad.EnemyHp(fill);
            // .herobar .hpbar span: 0 1px 2px #000, 0 0 3px #000; .ehp span: 0 1px 2px #000 (было: жёсткая тень на точку)
            text = Ui.Label("n", bed.transform, "", hero ? 14 : 13, Color.white).Css(hero ? 13.5f : 13).Halo(0, 1, 2, Color.black);   // .herobar .hpbar span 13.5px, .ehp span 13px (было 14 и 12)
            if (hero) text.Halo(0, 0, 3, Color.black);
            text.rectTransform.Fill();
        }

        /// <summary>Число энергии в шаре (#app.skin .herobar .energy): жирная цифра 23 с тёмно-бирюзовой тенью
        /// (0 2px 0 #06302e и ореол 6px), «/3» — обычным начертанием 11. Было 24 без жирности, чёрная тень, «/3» 13.</summary>
        internal static Text EnergyLabel(Transform orb, int size, Color color)
        {
            var ink = new Color(6 / 255f, 48 / 255f, 46 / 255f, 1f);
            var t = Ui.Label("n", orb, "", size, color, TextAnchor.MiddleCenter, true).Halo(0, 2, 0, ink).Halo(0, 0, 6, ink);   // было: Outline .45 и жёсткая тень
            t.rectTransform.Fill();
            return t;
        }

        /// <summary>Значок защиты с числом рядом с полоской здоровья.</summary>
        static GameObject Badge(Transform parent, string name, float x, float y, float size, out Text text)
        {
            var img = Ui.Img(name, parent, "it/block");
            img.preserveAspect = true;
            img.rectTransform.Box(x, y, size, size);
            if (!img.sprite) { img.sprite = Ui.Circle; img.color = new Color32(0x4A, 0x6A, 0xA8, 0xFF); }
            // .hblk b, .eblk b: Neucha жирный 14 цвета текста, тень 0 1px 2px #000 (было: Kurale 16 белым с жёсткой тенью)
            text = Ui.Label("n", img.transform, "", 14, Ui.Paper, TextAnchor.MiddleCenter).Halo(0, 1, 2, Color.black);
            text.fontStyle = FontStyle.Bold;
            text.rectTransform.Fill();
            img.gameObject.SetActive(false);
            return img.gameObject;
        }

        static void Row(RectTransform rt, TextAnchor align, float gap = 4)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = align;
            h.spacing = gap;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
        }

        /// <summary>Значок с подписью (статус, намерение): плашка, картинка слева, текст справа.</summary>
        /// tip — пояснение по нажатию (showTip); withTitle — подпись значка идёт заголовком (у статусов со словом).
        // Что изменилось с прошлой отрисовки (popChanged в game.js): статус или намерение коротко «подскакивает».
        // Строки перерисовываются часто и целиком, поэтому помним время изменения и продолжаем подскок с нужного места.
        sealed class Chg { public string Val; public float At; public bool Up; public int Seq; }
        static readonly Dictionary<string, Chg> chgMem = new Dictionary<string, Chg>();
        static readonly Dictionary<string, int> chgSeq = new Dictionary<string, int>();
        static readonly float[] PopAt = { 0f, 0.25f, 1f }, PopScale = { 1f, 1.15f, 1f };
        static readonly float[] ItPopAt = { 0f, 0.35f, 1f }, ItPopScale = { 0.5f, 1.2f, 1f };

        static int Digits(string s)
        {
            var n = 0; var any = false;
            foreach (var ch in s ?? "") if (ch >= '0' && ch <= '9') { n = n * 10 + (ch - '0'); any = true; if (n > 100000) break; }
            return any ? n : 0;
        }

        /// <summary>Новая отрисовка строки: значки, которых не было в прошлой, считаются новыми.</summary>
        static void ChipScope(Transform row)
        {
            chgSeq.TryGetValue(row.name, out var seq);
            chgSeq[row.name] = seq + 1;
            foreach (var k in chgNth.Keys.Where(k => k.StartsWith(row.name + ":")).ToList()) chgNth.Remove(k);
        }
        // два одинаковых значка в одной строке (две атаки подряд) различаются порядковым номером
        static readonly Dictionary<string, int> chgNth = new Dictionary<string, int>();

        void ChipChanged(Transform row, string icon, string text, RectTransform plate)
        {
            var scope = row.name;
            chgSeq.TryGetValue(scope, out var seq);
            var word = new string((text ?? "").Where(ch => char.IsLetter(ch)).ToArray());
            var key = scope + ":" + icon + ":" + word;
            chgNth.TryGetValue(key, out var nth);
            chgNth[key] = nth + 1;
            key += ":" + nth;
            var now = Time.time;
            if (!chgMem.TryGetValue(key, out var m) || m.Seq < seq - 1 || m.Val != text)
            {
                var up = m == null || m.Seq < seq - 1 || Digits(text) >= Digits(m.Val);
                m = chgMem[key] = new Chg { Val = text, At = now, Up = up };
            }
            m.Seq = seq;
            var age = now - m.At;
            var intent = row == intentRow;
            if (age < 0.5f)
            {
                if (intent)
                {
                    var cg = Ui.Cg(plate.gameObject);
                    Anim.Run(this, 0.5f, p =>
                    {
                        if (!plate) return;
                        plate.localScale = Vector3.one * Anim.Key(p, ItPopAt, ItPopScale);
                        cg.alpha = Mathf.Clamp01(Anim.Ease(p / 0.35f));
                    }, 0, age);
                }
                else Anim.Scale(this, plate, 0.5f, PopAt, PopScale, age);
            }
        }

        static Color32 H(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0xFF);

        RectTransform Chip(Transform row, string icon, string text, Color color, int size = 13, float h = 22, string tip = null, bool withTitle = false, Color32? bg = null)
        {
            // статусы (.estatus i, .hstatus i): цветная плашка по смыслу с тёмной каймой, подпись обычным шрифтом
            var status = bg != null;
            var hero = status && row == hStatus;
            // размеры статусов задаёт StatusLook (обычный и плотный вид)
            if (status) { size = dense ? 11 : hero ? 13 : 12; h = StatusH(hero, dense); }
            var plate = Ui.Round("chip", row, status ? (Color)bg.Value : new Color32(20, 24, 38, 215)).Radius(status ? 8 : Mathf.Min(14, h * 0.4f));
            // намерение (.it): тёмная кайма 2, значок 26, поля 6 и 10. Было без каймы и со значком 36 (на 40% крупнее)
            var it = row == intentRow;
            if (status) plate.Outline(Ui.Ink, 1.5f);
            else if (it)
            {
                // .it border 2px var(--ink) вокруг поля rgba(20,24,38,.85). Эффект Outline рисовал четыре тёмные копии плашки
                // под полупрозрачным полем, и на дневном небе плашка выходила заметно темнее веба. Теперь кайма — отдельное кольцо
                // кольцо заходит на 1 под край поля: иначе между сглаженными краями просвечивало небо светлой полоской
                var rim = Ui.Rim("rim", plate.transform, Ui.Ink, Mathf.Min(14, h * 0.4f) + 2, 3);
                rim.rectTransform.Fill();
                rim.rectTransform.offsetMin = new Vector2(-2, -2);
                rim.rectTransform.offsetMax = new Vector2(2, 2);
                rim.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            if (!string.IsNullOrEmpty(tip))
            {
                plate.raycastTarget = true;
                var b = plate.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = plate;
                var title = withTitle && HasWord(text) ? text : null;
                b.onClick.AddListener(() => { Sound.Sfx("click"); Tip.Show(plate.rectTransform, tip, title); });
            }
            var lay = plate.gameObject.AddComponent<HorizontalLayoutGroup>();
            lay.padding = it ? new RectOffset(6, 10, 1, 1) : new RectOffset(4, 8, 1, 1);
            lay.spacing = 3;
            lay.childAlignment = TextAnchor.MiddleCenter;
            lay.childControlWidth = true;
            lay.childControlHeight = true;
            lay.childForceExpandWidth = false;
            var le = plate.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            // у HorizontalLayoutGroup плашки childForceExpandHeight по умолчанию true: она объявляла себя растяжимой, и ряд
            // намерений (42) растягивал её до 42 + кайма = 46 вместо 40
            if (it || status) le.flexibleHeight = 0;
            if (icon != null)
            {
                var sp = Ui.Art(icon);
                // .it.atk .intent-ico: filter brightness(1.55) saturate(1.1) drop-shadow(0 0 2px rgba(255, 190, 170, .55)) —
                // меч, пиявка и шутиха светлее остальных значков и с розовым свечением по контуру
                var atk = sp && it && (icon == "it/attack" || icon == "it/leech" || icon == "it/boom");
                var pad = 0f;
                var glow = atk ? Ui.DropGlow(sp, 2f / 26, out pad) : null;
                if (atk) sp = Ui.Bright(sp, 1.55f, 1.1f);
                if (sp)
                {
                    // значок статуса обрезан кругом и увеличен, чтобы тёмная рамка картинки не съедала рисунок (.st-ico: clip-path, scale 1.34)
                    // круг 90% (clip-path: circle(45%)) внутри места полного размера: значок занимает в строке 18 (20, 15), как в вебе
                    var cell = status && icon.StartsWith("st/") || glow ? Ui.Node("m", plate.transform) : null;
                    var hole = cell && !glow ? Ui.Img("c", cell, Ui.Circle, Color.white) : null;
                    if (hole) { hole.rectTransform.anchorMin = new Vector2(0.05f, 0.05f); hole.rectTransform.anchorMax = new Vector2(0.95f, 0.95f); hole.rectTransform.offsetMin = hole.rectTransform.offsetMax = Vector2.zero; hole.gameObject.AddComponent<Mask>().showMaskGraphic = false; }
                    if (glow)
                    {
                        var gl = Ui.Img("glow", cell, glow, new Color32(255, 190, 170, 140));
                        gl.raycastTarget = false;
                        gl.rectTransform.Fill();
                        gl.rectTransform.offsetMin = new Vector2(-pad * 26, -pad * 26);
                        gl.rectTransform.offsetMax = new Vector2(pad * 26, pad * 26);
                    }
                    var im = Ui.Img("i", hole ? hole.transform : glow ? cell : plate.transform, sp, Color.white);
                    im.preserveAspect = true;
                    if (glow) im.rectTransform.Fill();
                    if (hole) { im.rectTransform.Fill(); im.rectTransform.localScale = new Vector3(1.48f, 1.48f, 1); }
                    var ie = (cell ? cell.gameObject : im.gameObject).AddComponent<LayoutElement>();
                    ie.preferredWidth = ie.preferredHeight = it ? 26 : h - 2;
                }
            }
            if (!string.IsNullOrEmpty(text))
            {
                var t = status ? Ui.Label("t", plate.transform, text, size, color, TextAnchor.MiddleLeft) : Ui.Label("t", plate.transform, text, size, color, TextAnchor.MiddleLeft, true);   // .it b: без тени
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                // .it b: Kurale жирный 20 (b), было обычное начертание — цифры тоньше и ниже на 2 px
                if (it) t.fontStyle = FontStyle.Bold;
            }
            if (status) StatusLook(plate.transform, hero, dense);
            ChipChanged(row, icon, text, plate.rectTransform);
            // намерения врага покачиваются (.it: bob 1,4 с; шутиха перед взрывом чаще)
            if (row == intentRow) plate.gameObject.AddComponent<Bob>().Period = icon == "it/boom" ? 0.5f : 1.4f;
            return plate.rectTransform;
        }

        // Плашки статусов (.estatus i, .hstatus i): поле 20 и 24 (значок 18 и 20 и поля 1 и 2), кайма 1.5 снаружи, шрифт 12 и 13,
        // поля 7 и 8, зазор 3. Плотный вид (#screen[data-dense]): поле 15, шрифт 11, поля 5, значок 15, зазор 2.
        // Раньше ряд растягивал плашки до своей высоты (22 и 24 + кайма), а плотный вид просто уменьшал оба ряда до 0,85:
        // у героя значки не помещались в строку и вставали в два ряда
        static float StatusH(bool hero, bool d) => d ? 15 : hero ? 24 : 20;

        static void StatusLook(Transform plate, bool hero, bool d)
        {
            plate.GetComponent<LayoutElement>().preferredHeight = StatusH(hero, d);
            var lay = plate.GetComponent<HorizontalLayoutGroup>();
            lay.padding = d ? new RectOffset(5, 5, 0, 0) : hero ? new RectOffset(8, 8, 2, 2) : new RectOffset(7, 7, 1, 1);
            lay.spacing = d ? 2 : 3;
            foreach (Transform c in plate)
            {
                var t = c.GetComponent<Text>();
                if (t) { t.fontSize = d ? 11 : hero ? 13 : 12; continue; }
                var ie = c.GetComponent<LayoutElement>();
                if (ie) ie.preferredWidth = ie.preferredHeight = d ? 15 : hero ? 20 : 18;
            }
        }

        /// <summary>Плотный вид обоих рядов статусов: плашки, зазоры между ними и место рядов.</summary>
        void DenseLook(bool d)
        {
            dense = d;
            foreach (Transform c in eStatus) StatusLook(c, false, d);
            foreach (Transform c in hStatus) StatusLook(c, true, d);
            // зазор 4 между рамками (у героя в плотном виде 3), кайма 1.5 рисуется снаружи плашек
            hStatus.GetComponent<HorizontalLayoutGroup>().spacing = d ? 6 : 7;
            // .estatus margin-top 6 → 4, .hstatus bottom 308 → 302: середины рядов на 4,5 выше и на 10,5 ниже
            eStatus.anchoredPosition = EHome;
            hStatus.anchoredPosition = hPos - (d ? new Vector2(0, 10.5f) : Vector2.zero);
        }

        /// <summary>Ярость босса (.enemy.rage::after): красное зарево за спиной, дышит прозрачностью и размером.</summary>
        void RageGlow(bool on)
        {
            if (on && !rageGlow && enemyBox)
            {
                var g = Ui.Img("rage", enemyBox, Glow.Rage, new Color32(255, 34, 13, 255));
                g.raycastTarget = false;
                var rt = g.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.53f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(enemyBox.sizeDelta.x * 1.24f, enemyBox.sizeDelta.y * 1.08f);
                rt.SetAsFirstSibling();
                Breath.On(g, 0.5f, 1, 1.3f, 0.93f, 1.06f);
                rageGlow = g.gameObject;
            }
            if (rageGlow) rageGlow.SetActive(on);
        }

        GameObject aimGlow;

        /// <summary>Карта-атака поднята над рукой и сыграет, если отпустить: враг подсвечен тёплым светом (#app.aim).</summary>
        void AimGlow(bool on)
        {
            if (on && !aimGlow && enemyBox)
            {
                var g = Ui.Img("aim", enemyBox, Glow.Cloud, new Color32(255, 150, 80, 150));
                g.raycastTarget = false;
                var rt = g.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(enemyBox.sizeDelta.x * 1.15f, enemyBox.sizeDelta.y * 1.15f);
                rt.SetAsFirstSibling();
                aimGlow = g.gameObject;
            }
            if (aimGlow) aimGlow.SetActive(on);
        }

        /// <summary>«Вспышка!» над врагом, когда лампа набрала Огоньки (.burst): вырастает, поднимается и тает.</summary>
        // .burst в веб-версии: коробка 160 на 160 (зона врага left 50% −80, top 120, то есть середина 200, 250) с большим огоньком
        // Art.flame(1.4) и подписью 30 px у нижнего края (bottom −10); @keyframes burst .9 с, ease на каждом отрезке:
        // 30 % — scale 1.2, видна; 100 % — scale(1.4) translateY(−30px), тает. Огонька не было: всплывала одна подпись.
        float tourBurstP = -1;

        IEnumerator BurstLabel()
        {
            var box = Ui.Node("burst", root);
            box.anchorMin = box.anchorMax = new Vector2(0, 1);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(160, 160);
            var home = new Vector2(200, -250);
            box.anchoredPosition = home;
            var cg = Ui.Cg(box.gameObject);
            cg.blocksRaycasts = false;
            cg.alpha = 0;
            var fl = Ui.Img("flame", box, Ui.FlameArt(1.4f, out var vb), Color.white);
            fl.raycastTarget = false;
            var frt = fl.rectTransform;
            frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f);
            frt.pivot = new Vector2(0, 1);
            frt.anchoredPosition = new Vector2(-80 + vb.x * 1.6f, 80 - vb.y * 1.6f);   // viewBox 100 на 160 точек
            frt.sizeDelta = new Vector2(vb.width * 1.6f, vb.height * 1.6f);
            var t = Ui.Label("t", box, Loc.Tr("Вспышка!"), 30, new Color32(0xFF, 0xE3, 0x8A, 0xFF), TextAnchor.MiddleCenter, true).Shadow(3f, 1f);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var trt = t.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(160, 44);
            trt.anchoredPosition = new Vector2(0, -68);   // низ подписи на 10 ниже коробки
            const float dur = 0.9f;
            for (float age = 0; age < dur && box; age += Time.deltaTime)
            {
                var k = tourBurstP >= 0 ? tourBurstP : age / dur;
                if (tourBurstP >= 0) age = 0;
                float sc, ty, o;
                if (k < 0.3f) { var e = Anim.Ease(k / 0.3f); sc = Mathf.Lerp(0.3f, 1.2f, e); ty = 0; o = e; }
                else { var e = Anim.Ease((k - 0.3f) / 0.7f); sc = Mathf.Lerp(1.2f, 1.4f, e); ty = 30 * e; o = 1 - e; }
                box.localScale = new Vector3(sc, sc, 1);
                box.anchoredPosition = home + new Vector2(0, ty * sc);   // translateY после scale: сдвиг тоже растёт
                cg.alpha = o;
                yield return null;
            }
            if (box) Destroy(box.gameObject);
        }

        /// <summary>Для снимка: «Вспышка!» стоит на доле p своего пути (0,3 — самая яркая).</summary>
        public void TourBurst(float p) => StartCoroutine(TourBurstRun(p));

        IEnumerator TourBurstRun(float p)
        {
            yield return new WaitForSecondsRealtime(1f);
            tourBurstP = p;
            StartCoroutine(BurstLabel());
        }

        // подпись из одних цифр и знаков (число у чар) заголовком не идёт
        static bool HasWord(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var ch in text) if (!char.IsDigit(ch) && !char.IsWhiteSpace(ch)) return true;
            return false;
        }

        /// <summary>Пояснение из справочника по его русскому названию (GL в game.js).</summary>
        static string Gl(string name)
        {
            var key = Loc.Tr(name);
            var gl = Json.Arr(Json.Get(Boot.Instance.Data.Raw, "gloss"));
            if (gl != null)
                foreach (var item in gl)
                {
                    var pair = Json.Arr(item);
                    if (pair != null && pair.Count >= 2 && Json.Str(pair[0]) == key) return Json.Str(pair[1]);
                }
            return "";
        }

        string CardName(string id) => defs.Cards.TryGetValue(id, out var c) ? c.Name : id;

        /// <summary>Что делает лампа сейчас (lampTip): талисманы меняют и прибавку, и число Огоньков, и вспышку.</summary>
        string LampTip()
        {
            var m = C.FlameMaxNow;
            var d = Balance.BurstDmg + (C.Run.HasRelic("flint") ? 5 : 0);
            return C.FlameBonusNow != 0
                ? Loc.Tr("Каждый Огонёк даёт атакам +{b} урона. На {m} Огоньках лампа вспыхивает и бьёт врага на {d}.", ("b", C.FlameBonusNow), ("m", m), ("d", d))
                : Loc.Tr("Огоньки не усиливают атаки. На {m} Огоньках лампа вспыхивает и бьёт врага на {d}.", ("m", m), ("d", d));
        }

        /// <summary>Что делают активные чары (CHARM_TIP): перед текстом ставится название карты.</summary>
        static string CharmTip(string id, int n)
        {
            switch (id)
            {
                case "mittens": return Loc.Tr("в начале хода {n} защиты", ("n", n));
                case "inkpen": return Loc.Tr("каждый Навык наносит {n} урона", ("n", n));
                case "eveninglamp": return Loc.Tr("в начале хода +{n} {n|Огонёк|Огонька|Огоньков}", ("n", n));
                case "stubborn": return Loc.Tr("в начале хода +{n} Решимость", ("n", n));
                case "compass": return Loc.Tr("каждый ход +{n} {n|карта|карты|карт}", ("n", n));
                case "hearth": return Loc.Tr("в начале хода Поджог {n}", ("n", n));
                case "rhythm": return Loc.Tr("каждая третья карта за ход даёт +{n} {n|Огонёк|Огонька|Огоньков}", ("n", n));
                case "standfast": return Loc.Tr("защита не сгорает в начале хода");
                case "firebird": return Loc.Tr("в начале хода +{a} {a|Огонёк|Огонька|Огоньков} и Поджог {b}", ("a", 2 * n), ("b", 3 * n));
                case "eternalwinter": return Loc.Tr("в начале хода враг теряет {a} Силы, а вы получаете {b} защиты", ("a", 2 * n), ("b", 8 * n));
                case "nightshift": return Loc.Tr("в конце хода {n} защиты за каждую неистраченную энергию", ("n", n));
                case "aurora": return Loc.Tr("в начале хода +{n} {n|энергия|энергии|энергии}", ("n", n));
                case "gingerhouse": return Loc.Tr("каждый Пряник наносит ещё {n} урона", ("n", 4 * n));
                case "apprentice": return Loc.Tr("в начале хода заточить {n} {n|карту|карты|карт}", ("n", 2 * n));
                case "wolfhound": return Loc.Tr("Дружок кусает в конце хода {n} {n|раз|раза|раз}", ("n", 1 + n));
                default: return "";
            }
        }

        // ================= отрисовка состояния =================
        // Матрёшка: каждая следующая меньше прежней на 0.15, уменьшается от ног за 0.35 с (--nest в style.css)
        float nestWant = 1, nestNow = 1;

        void ApplySnap(CombatSnap s)
        {
            nestWant = 1 - 0.15f * s.ELayer;
            var ef = s.EMax > 0 ? Mathf.Clamp01((float)Math.Max(0, s.EHp) / s.EMax) : 0;
            eBar.Fill = eFill; eBar.Trail = eTrail;
            eBar.Set(ef, animSpeed);
            eHpText.text = $"{Math.Max(0, s.EHp)}/{s.EMax}";
            eBlock.SetActive(s.EBlock > 0);
            eBlockText.text = s.EBlock.ToString();
            BlockPop((RectTransform)eBlock.transform, ref prevEBlock, s.EBlock);

            var hf = s.MaxHp > 0 ? Mathf.Clamp01((float)Math.Max(0, s.Hp) / s.MaxHp) : 0;
            hBar.Fill = hFill; hBar.Trail = hTrail;
            hBar.Set(hf, animSpeed);
            hHpText.text = $"{Math.Max(0, s.Hp)}/{s.MaxHp}";
            // порог как в веб-версии: четверть здоровья и меньше
            var low = s.Hp > 0 && s.Hp <= s.MaxHp * 0.25f;
            hHpText.color = low ? new Color32(0xFF, 0xE0, 0xD6, 0xFF) : (Color32)Color.white;   // .herobar.low .hpbar span
            if (low && !lowRing) lowRing = Hud.LowHp((RectTransform)hFill.transform.parent);
            if (lowRing) lowRing.SetActive(low);
            if (lowEdges) lowEdges.SetActive(low);
            hBlock.SetActive(s.Block > 0);
            hBlockText.text = s.Block.ToString();
            BlockPop((RectTransform)hBlock.transform, ref prevBlock, s.Block);

            energyText.text = $"<b>{s.Energy}</b><size=11>/{C.MaxEnergy}</size>";
            if (orbGlow) orbGlow.SetActive(s.Energy > 0);
            // энергия кончилась: число тускнеет (.energy.empty b: opacity .55, saturate .4)
            energyText.color = s.Energy > 0 ? Color.white : new Color(0.8f, 0.86f, 0.86f, 0.55f);
            if (prevEnergy >= 0 && s.Energy != prevEnergy) EnergyPop(s.Energy > prevEnergy);
            prevEnergy = s.Energy;
            for (var i = 0; i < pips.Length; i++)
            {
                // погасший Огонёк серый и едва виден (.pip: grayscale, opacity .22)
                var on = i < s.Flame;
                pips[i].sprite = on ? pipOn : Ui.Gray(pipOn);
                pips[i].color = on ? Color.white : new Color(1f, 1f, 1f, 0.22f);
                if (pips[i].GetComponent<Wobble>() is Wobble wob && wob.enabled != on) wob.enabled = on;
            }
        }

        int prevEnergy = -1, prevBlock = -1, prevEBlock = -1;
        static readonly float[] GainAt = { 0f, 0.3f, 1f }, GainScale = { 1f, 1.5f, 1f };
        static readonly float[] SpendAt = { 0f, 0.35f, 1f }, SpendScale = { 1f, 0.72f, 1f };
        static readonly float[] BlkDownScale = { 1f, 0.82f, 1f };

        // энергия прибавилась: число подскакивает и от шара расходится кольцо (engain, enring); потрачена: число сжимается (enspend)
        void EnergyPop(bool up)
        {
            var num = energyText.rectTransform;
            if (up) Anim.Scale(this, num, 0.5f, GainAt, GainScale);
            else { Anim.Scale(this, num, 0.36f, SpendAt, SpendScale); return; }
            var ring = Ui.Img("ring", orbRt, Ui.Ring(0.11f), new Color32(160, 255, 236, 242));
            ring.raycastTarget = false;
            var rt = ring.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-4, -4); rt.offsetMax = new Vector2(4, 4);
            Anim.Run(this, 0.5f, p =>
            {
                if (!ring) return;
                rt.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.55f, Anim.Ease(p));
                var a = p < 0.25f ? p / 0.25f : 1 - (p - 0.25f) / 0.75f;
                ring.color = new Color32(160, 255, 236, (byte)(242 * Mathf.Clamp01(a)));
            }, 0, 0, () => { if (ring) Destroy(ring.gameObject); });
        }

        // защита выросла: значок подскакивает (chgpop); уменьшилась: сжимается (blkdown)
        void BlockPop(RectTransform badge, ref int prev, int now)
        {
            if (prev >= 0 && now != prev && now > 0) Anim.Scale(this, badge, 0.5f, PopAt, now > prev ? PopScale : BlkDownScale);
            prev = now;
        }

        // Значков статуса бывает больше, чем входит в строку: тогда они встают в несколько рядов, как в веб-версии
        // (flex-wrap): у врага ряды растут вниз, у героя вверх. Раскладка идёт кадром позже отрисовки,
        // когда старые значки уже убраны.
        // ePos и hPos — места рядов, запомненные при постройке. Раньше они запоминались при первой раскладке, когда враг
        // ещё только появлялся (ряд на 24 ниже): плотный вид включался зря, а сдвиг ряда врага вверх затирало появление
        int wrapAt = -1;
        bool dense;
        Vector2 ePos, hPos;
        Vector2 EHome => ePos + (dense ? new Vector2(0, 4.5f) : Vector2.zero);
        float WrapChips(RectTransform row, float max, bool down)
        {
            if (!row) return 0;
            var ext = WrapLines(row, max, down);
            return ext;
        }

        // Опорная точка ряда статусов в его середине: плотный вид сжимает ряд к середине экрана,
        // и сдвиг не теряется, когда появление врага возвращает ряд на место.
        static void CenterPivot(RectTransform rt)
        {
            var d = new Vector2(0.5f, 0.5f) - rt.pivot;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += Vector2.Scale(rt.sizeDelta, d);
        }

        /// <summary>Раскладывает значки по рядам и возвращает, насколько они вышли за середину первого ряда.</summary>
        // Ряд героя растёт вверх, но первые значки стоят в верхней строке (flex-wrap в ряду, прижатом низом), а последняя строка
        // остаётся на месте ряда. Было наоборот: первые значки внизу
        float WrapLines(RectTransform row, float max, bool down)
        {
            var lay = row.GetComponent<HorizontalLayoutGroup>();
            lay.enabled = true;
            var n = row.childCount;
            if (n < 1) return 0;
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            var h = ((RectTransform)row.GetChild(0)).rect.height;
            var half = h / 2 + 1.5f;   // с каймой
            if (n < 2) return half;
            var w = new float[n];
            var sum = lay.spacing * (n - 1);
            // ширина по содержимому: строка, которой тесно, сжимает значки и обрезает подписи
            for (var i = 0; i < n; i++) { w[i] = Mathf.Ceil(LayoutUtility.GetPreferredWidth((RectTransform)row.GetChild(i))); sum += w[i]; }
            if (sum <= max && sum <= row.rect.width) return half;
            lay.enabled = false;
            // строки: row-gap 3 у врага и 4 у героя, в плотном виде 2 и 3; кайма 1.5 снаружи плашек
            var pitch = h + 3 + (down ? (dense ? 2 : 3) : (dense ? 3 : 4));
            var breaks = new List<(int from, int to, float width)>();
            for (var from = 0; from < n;)
            {
                var to = from;
                var width = 0f;
                while (to < n && (to == from || width + lay.spacing + w[to] <= max)) { width += (to == from ? 0 : lay.spacing) + w[to]; to++; }
                breaks.Add((from, to, width));
                from = to;
            }
            var lines = breaks.Count;
            for (var line = 0; line < lines; line++)
            {
                var (from, to, width) = breaks[line];
                var x = -width / 2;
                var y = down ? -line * pitch : (lines - 1 - line) * pitch;
                for (var i = from; i < to; i++)
                {
                    var c = (RectTransform)row.GetChild(i);
                    c.anchorMin = c.anchorMax = c.pivot = new Vector2(0.5f, 0.5f);
                    c.sizeDelta = new Vector2(w[i], h);
                    c.anchoredPosition = new Vector2(x + w[i] / 2, y);
                    x += w[i] + lay.spacing;
                }
            }
            return (lines - 1) * pitch + half;
        }

        void Update()
        {
            if (wrapAt >= 0 && Time.frameCount >= wrapAt)
            {
                wrapAt = -1;
                // как в вебе: плотность решается по обычному виду. Новые значки уже нарисованы в прежнем виде, чтобы не мигали,
                // и всё переключается в одном кадре
                DenseLook(false);
                var eb = eStatus.position.y - WrapChips(eStatus, 392, true) * eStatus.lossyScale.y;
                var ht = hStatus.position.y + WrapChips(hStatus, 384, false) * hStatus.lossyScale.y;
                // ряды врага и героя встретились: значки становятся плотнее (#screen[data-dense])
                if (eStatus.childCount > 0 && hStatus.childCount > 0 && eStatus.childCount + hStatus.childCount > 5 && eb < ht + 3 * eStatus.lossyScale.y)
                {
                    DenseLook(true);
                    WrapChips(eStatus, 392, true);
                    WrapChips(hStatus, 384, false);
                }
            }
            eBar.Step();
            hBar.Step();
            StepTint();
            if (nestNow != nestWant)
            {
                nestNow = Mathf.MoveTowards(nestNow, nestWant, Time.deltaTime * 0.15f / 0.35f);
                if (live) live.transform.localScale = new Vector3(nestNow, nestNow, 1);
            }
        }


        void RenderAll()
        {
            ApplySnap(C.Snap());
            RenderIntents();
            RenderEnemyStatus();
            RenderHeroStatus();
            RenderHand();
            SetPiles(C.Draw.Count, C.Disc.Count);
            if (!C.SaidHurt && C.Enemy.Hp > 0 && C.Enemy.Hp <= C.Enemy.Max / 2.0) { C.SaidHurt = true; Say("hurt"); }
        }

        void RenderIntents()
        {
            Ui.Clear(intentRow);
            ChipScope(intentRow);
            if (C.Enemy.Hp <= 0 || C.End != CombatEnd.None) return;
            var add = 0;
            foreach (var it0 in C.CurrentIntents())
            {
                var it = it0;
                if (add != 0 && it.HasV && (it.K == "attack" || it.K == "boom" || it.K == "snuff" || it.K == "steal")) it = it.With(add);
                IntentChip(it);
                if (it.K == "buff") add += it.V;
            }
        }

        /// <summary>Что враг сделает этим намерением, словами (подсказки в intentHTML).</summary>
        string IntentTip(IntentDef it)
        {
            var d = C.EnemyDmg(it.V);
            switch (it.K)
            {
                case "attack":
                    return Loc.Tr("Атака: {d} урона", ("d", d))
                        + (it.Hits > 0 ? " " + Loc.Tr("{n} {n|раз|раза|раз}", ("n", it.Hits)) : "")
                        + (it.Leech ? ". " + Loc.Tr("Враг вылечится на весь урон, который пройдёт сквозь защиту") : "");
                case "sap": return Loc.Tr("Собьёт с ритма: в ваш следующий ход −{n} {n|энергия|энергии|энергии}", ("n", it.V));
                case "mist": return Loc.Tr("Напустит туман: до её следующего хода любой удар по ней наносит не больше {n} урона. Поджог проходит", ("n", it.V));
                case "boom": return Loc.Tr("Взорвётся: {d} урона, и после этого исчезнет", ("d", d));
                case "bury": return Loc.Tr("Заметёт руку: в следующий ход на {n} {n|карту|карты|карт} меньше", ("n", it.V));
                case "frail": return Loc.Tr("Хрупкость на {n} {n|ход|хода|ходов}: ваша защита слабее на 25%", ("n", it.V));
                case "block": return Loc.Tr("Защита {n}", ("n", it.V));
                case "buff": return Loc.Tr("Враг станет сильнее: Сила +{n}", ("n", it.V));
                case "debuff": return Loc.Tr("Слабость на {n} {n|ход|хода|ходов}: ваши атаки слабее на 25%", ("n", it.V));
                case "snuff": return Loc.Tr("Погасит все Огоньки и ударит на {d}", ("d", d));
                case "curse": return Loc.Tr("Подкинет в колоду: {name} ×{n}", ("name", defs.Cards.TryGetValue(it.Card ?? "", out var card) ? card.Name : ""), ("n", it.N));
                case "steal": return Loc.Tr("Ударит на {d} и украдёт до {g} {g|монеты|монет|монет}", ("d", d), ("g", it.Gold));
                case "heal": return Loc.Tr("Восстановит {n} HP", ("n", it.V));
                case "spikes": return Loc.Tr("Отрастит Шипы {n}: каждый ваш удар по нему будет ранить вас", ("n", it.V));
                case "sleep": return Loc.Tr("Враг спит и пропустит ход");
                default: return null;
            }
        }

        void IntentChip(IntentDef it)
        {
            string icon = "it/" + it.K, text;
            var col = Ui.Paper;
            switch (it.K)
            {
                case "attack": icon = it.Leech ? "it/leech" : "it/attack"; text = C.EnemyDmg(it.V) + (it.Hits > 0 ? "×" + it.Hits : ""); col = new Color32(0xFF, 0x9A, 0x8A, 0xFF); break;
                // цвета числа по классу .it: atk коралловый, deb и snf обычные (#f1ead8), blk голубой, buf оранжевый, cur лиловый
                case "boom": case "steal": text = C.EnemyDmg(it.V).ToString(); col = new Color32(0xFF, 0x9A, 0x8A, 0xFF); break;
                case "snuff": text = C.EnemyDmg(it.V).ToString(); break;
                case "sap": case "bury": text = "−" + it.V; break;
                case "mist": text = "≤" + it.V; col = Ui.Blue; break;
                case "frail": case "debuff": text = it.V.ToString(); break;
                case "block": text = it.V.ToString(); col = Ui.Blue; break;
                case "buff": text = "+" + it.V; col = Ui.Orange; break;
                case "curse": text = "×" + it.N; col = Ui.Violet; break;
                case "heal": text = "+" + it.V; col = Ui.Green; break;
                case "spikes": text = "+" + it.V; col = Ui.Blue; break;
                case "sleep": text = Loc.Tr("Спит"); col = new Color32(0xF4, 0xE6, 0xA8, 0xFF); break;
                default: text = it.V.ToString(); break;
            }
            Chip(intentRow, icon, text, col, 20, 36, IntentTip(it));   // 36 и кайма 2 = 40, как .it
        }

        void RenderEnemyStatus()
        {
            wrapAt = Time.frameCount + 1;
            eStatus.GetComponent<HorizontalLayoutGroup>().enabled = true;
            Ui.Clear(eStatus);
            ChipScope(eStatus);
            var e = C.Enemy;
            var ed = defs.Enemies[C.Id];
            if (e.Str != 0) Chip(eStatus, "st/enemy_strength", Loc.Tr("Сила {n}", ("n", e.Str)), Ui.Paper, tip: Gl("Сила врага"), withTitle: true, bg: H(0x7A2F2A));
            RageGlow(e.Raged && !dying && e.Hp > 0);
            if (e.Raged) Chip(eStatus, "st/enemy_strength", Loc.Tr("Ярость"), new Color32(0xFF, 0xE2, 0xC4, 0xFF), tip: Gl("Ярость босса"), withTitle: true, bg: H(0xA3261C));
            if (e.Weak > 0) Chip(eStatus, "st/weak", Loc.Tr("Ослаблен {n}", ("n", e.Weak)), Ui.Paper, tip: Gl("Ослаблен"), withTitle: true, bg: H(0x4A3466));
            if (e.Vuln > 0) Chip(eStatus, "st/vulnerable", Loc.Tr("Уязвим {n}", ("n", e.Vuln)), Ui.Paper, tip: Gl("Уязвим"), withTitle: true, bg: H(0x9A4A2A));
            if (e.Burn > 0) Chip(eStatus, "st/burn", Loc.Tr("Поджог {n}", ("n", e.Burn)), Ui.Paper, tip: Gl("Поджог"), withTitle: true, bg: H(0x8A3A1A));
            if (e.Thorns > 0) Chip(eStatus, "st/thorns", Loc.Tr("Колючки {n}", ("n", e.Thorns)), Ui.Paper, tip: Loc.Tr("Каждый ваш удар по врагу ранит вас на {n}", ("n", e.Thorns)), withTitle: true, bg: H(0x3A6A5A));
            if (e.Nest > 0) Chip(eStatus, null, Loc.Tr("Матрёшка ×{n}", ("n", e.Nest)), Ui.Paper, tip: Loc.Tr("Когда её HP кончится, она раскроется и выпустит новую, поменьше. Осталось внутри: {n}.", ("n", e.Nest)), withTitle: true, bg: H(0x2F4A6A));
            if (ed.Boil > 0) Chip(eStatus, null, Loc.Tr("Кипит +{n}", ("n", e.Boil)), Ui.Paper, tip: Loc.Tr("Каждый пропущенный удар добавляет +1 урона его следующей атаке (до +5). После своего хода он остывает. Поджог его не злит."), withTitle: true, bg: e.Boil > 0 ? H(0x8A3A1A) : H(0x2F4A6A));
            if (ed.Tally > 0) Chip(eStatus, null, Loc.Tr("Ку-ку {a}/{b}", ("a", C.PlayedTurn % ed.Tally), ("b", ed.Tally)), Ui.Paper, tip: Loc.Tr("Каждая {n}-я карта за ход: кукушка кукует и бьёт вас на 3.", ("n", ed.Tally)), withTitle: true, bg: H(0x2F4A6A));
            if (ed.Plating) Chip(eStatus, null, Loc.Tr("Латы"), Ui.Paper, tip: Loc.Tr("Латы: защита не сгорает, а копится от хода к ходу. Поджог бьёт прямо по HP."), withTitle: true, bg: H(0x2F4A6A));
            if (ed.Alarm > 0) Chip(eStatus, null, Loc.Tr("Колотушка +{n}", ("n", ed.Alarm)), Ui.Paper, tip: Loc.Tr("Каждый ваш Навык даёт сторожу {n} защиты до конца вашего хода. Бейте до хитростей.", ("n", ed.Alarm)), withTitle: true, bg: H(0x2F4A6A));
            if (e.Mist > 0) Chip(eStatus, null, Loc.Tr("Туман ≤{n}", ("n", e.Mist)), Ui.Paper, tip: Loc.Tr("Пока туман, любой удар по ней наносит не больше {n} урона. Поджог проходит. Туман рассеется, когда она снова сходит.", ("n", e.Mist)), withTitle: true, bg: H(0x4A3466));
            var bi = ed.Pattern.FindIndex(p => p.K == "boom");
            if (bi >= 0)
            {
                var L = ed.Pattern.Count;
                var left = ((bi - (e.Pi % L)) + L) % L + 1;
                Chip(eStatus, null, Loc.Tr("Фитиль {n}", ("n", left)), Ui.Paper, tip: Loc.Tr("Через {n} {n|ход|хода|ходов} шутиха взорвётся: сильно ударит и исчезнет. Победите её раньше, если успеете.", ("n", left)), withTitle: true, bg: H(0x8A3A1A));
            }
            if (e.Stun > 0) Chip(eStatus, "st/asleep", Loc.Tr("Спит"), Ui.Paper, tip: Gl("Спит"), withTitle: true, bg: H(0x4A3466));
            if (C.Stolen > 0) Chip(eStatus, "st/steal", Loc.Tr("Украдено {n}", ("n", C.Stolen)), Ui.Paper, tip: Gl("Кража"), withTitle: true, bg: H(0x8A6A2A));
        }

        void RenderHeroStatus()
        {
            wrapAt = Time.frameCount + 1;
            hStatus.GetComponent<HorizontalLayoutGroup>().enabled = true;
            Ui.Clear(hStatus);
            ChipScope(hStatus);
            var res = C.Str + C.TmpStr;
            if (res != 0) Chip(hStatus, "st/resolve", Loc.Tr("Решимость {n}", ("n", res)), Ui.Paper, tip: Gl("Решимость") + (C.TmpStr != 0 ? " " + Loc.Tr("До конца хода: {n}.", ("n", C.TmpStr)) : ""), withTitle: true, bg: H(0x8A3A1A));
            if (C.ThornsNow > 0) Chip(hStatus, "st/thorns", Loc.Tr("Шипы {n}", ("n", C.ThornsNow)), Ui.Paper, tip: Gl("Шипы"), withTitle: true, bg: H(0x3A6A5A));
            if (C.DogNow > 0)
                Chip(hStatus, "r2/dogfriend", C.DogNow.ToString(), Ui.Paper, tip: Gl("Дружок") + " " + Loc.Tr("Злость {n}: укус на {d}", ("n", C.DogNow), ("d", C.DogDmg))
                    + (C.Charms.TryGetValue("wolfhound", out var wolf) && wolf > 0 ? ", " + Loc.Tr("{n} {n|раз|раза|раз} за ход", ("n", 1 + wolf)) : "") + ".", bg: H(0x8A5A32));
            if (C.Glazed) Chip(hStatus, "c/glaze", "", Ui.Paper, tip: CardName("glaze") + ": " + Loc.Tr("до конца боя все Пряники улучшены"), bg: H(0x4A3466));
            if (C.Paid > 0) Chip(hStatus, "st/price", Loc.Tr("Цена {n}", ("n", C.Paid)), Ui.Paper, tip: Gl("Цена") + " " + Loc.Tr("В этом бою уже отдано {n} HP.", ("n", C.Paid)), withTitle: true, bg: H(0x6A2A3A));
            if (C.PWeak > 0) Chip(hStatus, "st/weak", Loc.Tr("Слабость {n}", ("n", C.PWeak)), Ui.Paper, tip: Gl("Слабость"), withTitle: true, bg: H(0x4A3466));
            if (C.Frail > 0) Chip(hStatus, "st/frail", Loc.Tr("Хрупкость {n}", ("n", C.Frail)), Ui.Paper, tip: Gl("Хрупкость"), withTitle: true, bg: H(0x4A3466));
            if (C.Deliveries.Count > 0) Chip(hStatus, "st/delivery", Loc.Tr("Доставка {n}", ("n", C.Deliveries.Count)), Ui.Paper, tip: Gl("Доставка") + " " + Loc.Tr("В пути: {list}.", ("list", string.Join(", ", C.Deliveries.Select(x => x.Name)))), withTitle: true, bg: H(0x8A6A2A));
            foreach (var kv in C.Charms) Chip(hStatus, "c/" + kv.Key, kv.Value.ToString(), Ui.Paper, tip: CardName(kv.Key) + ": " + CharmTip(kv.Key, kv.Value), bg: H(0x4A3466));
        }

        // ================= рука =================
        bool dragReady;
        bool glide;   // рука перерисована из-за выбора карты: карты плавно переходят на новые места

        void RenderHand()
        {
            // прежние места карт: выбранная поднимается, а отпущенная опускается за 0.18 с (.card.inhand: transition), а не прыгает
            List<(Vector2 at, Vector3 scale, Quaternion rot)> was = null;
            if (glide && cards.Count == C.Hand.Count)
            {
                was = new List<(Vector2, Vector3, Quaternion)>();
                foreach (var c in cards) was.Add(c ? (c.Rect.anchoredPosition, c.Rect.localScale, c.Rect.localRotation) : (Vector2.zero, Vector3.one, Quaternion.identity));
            }
            glide = false;
            Ui.Clear(hand);
            cards.Clear();
            var n = C.Hand.Count;
            var stuck = n > 0;
            for (var i = 0; i < n && stuck; i++) if (C.CantPlay(C.Hand[i]) == null) stuck = false;
            if (endGlow)
            {
                endGlow.SetActive(stuck);
                var et = endBtn.GetComponentInChildren<Text>();
                et.color = stuck ? new Color32(0xF2, 0xFF, 0xFC, 0xFF) : new Color32(0xA8, 0xF5, 0xE6, 0xFF);
                // и сама подпись светится бирюзой: text-shadow 0 1px 2px #000, 0 0 8px rgba(120, 255, 225, .9)
                if (stuck != endStuck) EndHalo(et, stuck);
            }
            const float W = CardView.W, avail = 384;
            var step = n > 1 ? Mathf.Min(W + 4, (avail - W) / (n - 1)) : 0;
            var total = W + step * (n - 1);
            var x0 = (400 - total) / 2;
            for (var i = 0; i < n; i++)
            {
                var v = CardView.Make(hand, C.Hand[i], defs, C);
                var rt = v.Rect;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                var rot = (i - (n - 1) / 2f) * 3.5f;
                var lift = Mathf.Abs(i - (n - 1) / 2f) * 5;
                var left = x0 + i * step;
                var hgt = W * CardView.Ratio;
                if (i == selected)
                {
                    left = Mathf.Clamp(left, 26, 400 - W - 26);
                    rt.anchoredPosition = new Vector2(left + W / 2, -(20 + hgt / 2) + 70);
                    rt.localScale = Vector3.one * 1.32f;
                    rt.localRotation = Quaternion.identity;
                    v.SetLit(true);
                }
                else
                {
                    rt.anchoredPosition = new Vector2(left + W / 2, -(20 + hgt / 2) - lift);
                    rt.localRotation = Quaternion.Euler(0, 0, -rot);
                }
                if (was != null) v.gameObject.AddComponent<Glide>().From(was[i].at, was[i].scale, was[i].rot);
                v.SetPlayable(C.CantPlay(C.Hand[i]) == null);
                var touch = v.gameObject.AddComponent<CardTouch>();
                touch.Screen = this;
                touch.Index = i;
                var catcher = v.gameObject.AddComponent<Image>();
                catcher.color = new Color(0, 0, 0, 0);
                cards.Add(v);
            }
            if (selected >= 0 && selected < cards.Count) cards[selected].transform.SetAsLastSibling();
            // эффекты карт в руке грузятся заранее, чтобы первый удар не ждал (конец draw в game.js)
            var kinds = new List<string>();
            foreach (var c in C.Hand)
            {
                var k = Cards.AtkFx(c.Id);
                if (k != null) { kinds.Add(k); kinds.Add(Cards.AtkFxNext(k)); }
                var cast = Cards.CastFx(c.Id);
                if (cast != null && cast.Length > 0) kinds.Add(cast[0]);
            }
            if (tier == "boss" && !C.Enemy.Raged) kinds.Add("rage");
            FxPlayer.Warm(kinds.ToArray());
        }

        public void Select(int i)
        {
            if (busy) return;
            selected = i >= 0 && i < C.Hand.Count && selected != i ? i : -1;
            if (selected >= 0) Sound.Sfx("draw");
            glide = true;
            RenderHand();
        }

        public void Tap(int i)
        {
            if (busy) return;
            if (selected == i || Settings.OneTap) Play(i);
            else Select(i);
        }

        public void Play(int i)
        {
            if (busy || C.End != CombatEnd.None || i < 0 || i >= C.Hand.Count) return;
            selected = -1;
            if (i < cards.Count && cards[i] && C.CantPlay(C.Hand[i]) == null) { StartCoroutine(PlayFly(i)); return; }
            C.PlayCard(i);
            StartCoroutine(Replay(false));
        }

        static Vector3 MidOf(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return (c[0] + c[2]) / 2;
        }

        /// <summary>Сыгранная карта вспыхивает и летит к цели (.card.inhand.fly и aimCard в game.js): атака во врага,
        /// навык и чары к герою, прочее просто вверх; гаснет ближе к концу пути. Эффект карты начинается, когда она долетела.</summary>
        IEnumerator PlayFly(int i)
        {
            busy = true;
            endBtn.interactable = false;
            var v = cards[i];
            cards[i] = null;
            var rt = v.Rect;
            var type = defs.Cards.TryGetValue(C.Hand[i].Id, out var cd) ? cd.Type : "";
            var touch = v.GetComponent<CardTouch>();
            if (touch) Destroy(touch);
            var gl = v.GetComponent<Glide>();
            if (gl) Destroy(gl);
            rt.SetParent(fxLayer, true);
            rt.SetAsLastSibling();
            var from = rt.position;
            var s0 = rt.localScale.x;
            var r0 = rt.localRotation;
            Vector3 to;
            float s1;
            if (type == "atk") { to = MidOf(enemyBox); s1 = 0.4f; }
            else if (type == "skill" || type == "charm") { to = MidOf(faceRt); s1 = 0.26f; }
            else { to = from + rt.parent.TransformVector(new Vector3(0, 330, 0)); s1 = 0.6f; }
            var cg = v.gameObject.GetComponent<CanvasGroup>() ?? Ui.Cg(v.gameObject);
            cg.blocksRaycasts = false;
            var k = 1 / Mathf.Max(0.1f, animSpeed);
            float dur = 0.22f * k, fadeAt = 0.1f * k, fade = 0.12f * k;
            for (var t = 0f; t < dur && rt; t += Time.deltaTime)
            {
                var p = Anim.Bezier(0.5f, 0f, 0.8f, 0.6f, t / dur);
                rt.position = Vector3.LerpUnclamped(from, to, p);
                var sc = Mathf.LerpUnclamped(s0, s1, p);
                rt.localScale = new Vector3(sc, sc, 1);
                rt.localRotation = Quaternion.SlerpUnclamped(r0, Quaternion.identity, p);
                cg.alpha = 1 - Mathf.Clamp01((t - fadeAt) / fade);
                yield return null;
            }
            if (v) Destroy(v.gameObject);
            C.PlayCard(i);
            RenderHand();
            yield return Replay(false);
        }

        /// <summary>Шаги боя для снимков (Tour): выбрать карту, сыграть первую карту-атаку, закончить ход.</summary>
        /// <summary>Для снимка: герой при смерти, враг в ярости (красные края, пульс полоски, зарево за врагом).</summary>
        public void TourLow()
        {
            C.Run.Hp = Math.Max(1, C.Run.MaxHp / 5);
            C.Enemy.Raged = true;
            ApplySnap(C.Snap());
            RenderEnemyStatus();
            Say("start");
        }

        /// <summary>Для снимков: матрёшка уже раскрылась дважды и стала меньше.</summary>
        /// <summary>Для снимка: много статусов у врага и героя разом (ряды переносятся).</summary>
        public void TourStatuses()
        {
            var e = C.Enemy;
            e.Str = 4; e.Raged = true; e.Weak = 2; e.Vuln = 3; e.Burn = 6; e.Thorns = 2; e.Stun = 1;
            C.Str = 3; C.PWeak = 2; C.Frail = 2; C.Paid = 5; C.ThornsNow = 4;
            ApplySnap(C.Snap());
            RenderEnemyStatus();
            RenderHeroStatus();
        }

        /// <summary>Для снимка: чары, Дружок, украденное и туман (значки без подписи и с короткой подписью).</summary>
        public void TourCharms()
        {
            C.Charms["mittens"] = 4; C.Charms["inkpen"] = 2; C.Charms["eveninglamp"] = 1;
            C.DogNow = 5; C.Stolen = 12; C.Enemy.Mist = 6; C.Str = 2;
            ApplySnap(C.Snap());
            RenderEnemyStatus();
            RenderHeroStatus();
        }

        /// <summary>Для снимка: полная рука (10 карт).</summary>
        public void TourFullHand()
        {
            var ids = defs.Cards.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            for (var i = 0; C.Hand.Count < Balance.HandMax && i < ids.Count; i += 7) C.Hand.Add(new CardInst { Id = ids[i] });
            ApplySnap(C.Snap());
            RenderHand();
        }

        /// <summary>Для снимка: рука из этих карт и столько энергии (кристалл цены светится у карт, которые можно сыграть).</summary>
        public void TourHand(string[] ids, int energy)
        {
            C.Hand.Clear();
            foreach (var id in ids) if (defs.Cards.ContainsKey(id)) C.Hand.Add(new CardInst { Id = id });
            C.EnergyNow = energy;
            ApplySnap(C.Snap());
            RenderHand();
        }

        public void TourNest()
        {
            C.Enemy.Layer = 2;
            ApplySnap(C.Snap());
        }

        /// <summary>Для покадровой сверки с веб-версией: эффект карты через 2 секунды после начала боя.</summary>
        public IEnumerator TourFx(string kind, string target)
        {
            FxPlayer.Warm(kind);
            yield return new WaitForSecondsRealtime(2f);
            fx.Play(kind, target);
        }

        /// <summary>Для снимка: темнота последнего удара без конца боя.</summary>
        public void TourFallen() => Fallen();

        /// <summary>Для снимка: подсказка к намерению врага, как после нажатия на него (через секунду, когда намерение уже на месте).</summary>
        public IEnumerator TourTip()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            var b = intentRow ? intentRow.GetComponentInChildren<Button>() : null;
            if (b) b.onClick.Invoke();
        }

        public IEnumerator TourMoves(bool select, bool endTurn)
        {
            yield return new WaitForSecondsRealtime(endTurn ? 0.5f : 1.5f);
            var i = 0;
            for (var k = 0; k < C.Hand.Count; k++)
                if (defs.Cards.TryGetValue(C.Hand[k].Id, out var cd) && cd.Type == "atk") { i = k; break; }
            if (select) { Select(i); yield break; }
            Play(i);
            if (!endTurn) yield break;
            yield return new WaitForSecondsRealtime(0.6f);
            while (busy) yield return null;
            EndTurn();
        }

        void EndTurn()
        {
            if (busy || C.End != CombatEnd.None) return;
            selected = -1;
            // рука уходит в сброс сразу, а не висит весь ход врага (как в веб-версии)
            var n = 0;
            foreach (var c in cards)
                if (c) StartCoroutine(Toss(c, n++));
            // счётчик сброса растёт сразу, пока враг ходит; точные числа встанут после хода (RenderAll)
            var gone = C.Disc.Count + C.Hand.Count;
            var left = C.Draw.Count;
            C.EndTurn();
            SetPiles(left, gone);
            StartCoroutine(Replay(true));
        }

        /// <summary>Сброс руки в конце хода (.card.inhand.toss): карты одна за другой улетают к стопке «Сброс»,
        /// уменьшаясь, поворачиваясь и тая.</summary>
        IEnumerator Toss(CardView v, int order)
        {
            var k = 1 / Mathf.Max(0.1f, animSpeed);
            yield return new WaitForSeconds(order * 0.022f * k);
            if (!v) yield break;
            var rt = v.Rect;
            var from = rt.anchoredPosition;
            var to = new Vector2(300 + CardView.W / 2, from.y - 124);
            var s0 = rt.localScale.x;
            var r0 = rt.localRotation;
            var r1 = Quaternion.Euler(0, 0, -24);
            var cg = v.gameObject.GetComponent<CanvasGroup>() ?? Ui.Cg(v.gameObject);
            cg.blocksRaycasts = false;
            float dur = 0.2f * k, fadeAt = 0.06f * k, fade = 0.14f * k;
            for (var t = 0f; t < dur && rt; t += Time.deltaTime)
            {
                var p = Anim.Bezier(0.5f, 0f, 0.8f, 0.6f, t / dur);
                rt.anchoredPosition = Vector2.LerpUnclamped(from, to, p);
                var sc = Mathf.LerpUnclamped(s0, 0.22f, p);
                rt.localScale = new Vector3(sc, sc, 1);
                rt.localRotation = Quaternion.SlerpUnclamped(r0, r1, p);
                cg.alpha = 1 - Mathf.Clamp01((t - fadeAt) / fade);
                yield return null;
            }
            if (cg) cg.alpha = 0;
        }

        /// <summary>Перетаскивание карты: вверх выше руки — розыгрыш, иначе карта возвращается.</summary>
        public void DragTo(int i, Vector2 delta, bool release)
        {
            if (busy || i < 0 || i >= cards.Count) return;
            var rt = cards[i].Rect;
            if (!release)
            {
                // карту не пересоздаём посреди перетаскивания: только поднимаем над остальными
                if (selected != i) { selected = i; rt.SetAsLastSibling(); rt.localScale = Vector3.one * 1.18f; Sound.Sfx("draw"); }
                rt.anchoredPosition += delta;
                rt.localRotation = Quaternion.identity;
                // выше руки карта загорается, а враг подсвечивается, если это атака (drag.ready и #app.aim)
                var ready = rt.anchoredPosition.y > 60 && C.CantPlay(C.Hand[i]) == null;
                if (ready != dragReady)
                {
                    dragReady = ready;
                    cards[i].SetLit(ready);
                    AimGlow(ready && defs.Cards.TryGetValue(C.Hand[i].Id, out var dc) && dc.Type == "atk");
                    if (ready) Sound.Sfx("click");
                }
                return;
            }
            dragReady = false;
            AimGlow(false);
            // рука начинается на 560-й точке; карта поднята над ней — играем
            if (rt.anchoredPosition.y > 60) Play(i);
            else RenderHand();
        }

        // ================= проигрывание событий =================
        readonly Dictionary<string, float> floats = new Dictionary<string, float>();

        IEnumerator Replay(bool deal)
        {
            busy = true;
            endBtn.interactable = false;
            yield return Drain();
            if (C.End == CombatEnd.Win) yield return WinShow();
            RenderAll();
            if (deal) StartCoroutine(Deal());
            busy = false;
            endBtn.interactable = C.End == CombatEnd.None;
            if (C.End != CombatEnd.None)
            {
                busy = true;
                if (C.Run.Hp <= 0) Fallen();
                yield return new WaitForSeconds(0.9f);
                done?.Invoke(C.End);
            }
        }

        /// <summary>Последний удар (v66, data-fallen): сумерки опускаются на фон, темнота сходится к портрету героя, портрет гаснет.</summary>
        void Fallen()
        {
            var dusk = Ui.Img("dusk", back, null, new Color32(8, 10, 30, 0));
            dusk.raycastTarget = false;
            dusk.rectTransform.Fill();
            var dark = Ui.Img("fallen", fxLayer, Glow.Fallen, new Color32(8, 10, 26, 0));
            dark.raycastTarget = false;
            var rt = dark.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(42, -812);
            rt.sizeDelta = new Vector2(1800, 1800);
            var art = faceRt ? faceRt.Find("art") : null;
            var face = art ? art.GetComponent<Image>() : null;
            if (face && face.sprite) face.sprite = Ui.Gray(face.sprite, 0.85f);
            Anim.Run(this, Settings.Fast ? 0.4f : 0.8f, p =>
            {
                var k = Anim.EaseOut(p);
                if (dusk) dusk.color = new Color32(8, 10, 30, (byte)(175 * k));
                if (dark) dark.color = new Color(8 / 255f, 10 / 255f, 26 / 255f, 0.6f * k);
                if (face) { var b = Mathf.Lerp(1f, 0.78f, k); face.color = new Color(b, b, b, 1); }
            });
        }

        /// <summary>Проиграть всё, что бой успел записать.</summary>
        IEnumerator Drain()
        {
            var events = C.Events;
            while (evAt < events.Count)
            {
                var e = events[evAt++];
                ApplySnap(e.S);
                switch (e.Kind)
                {
                    case Ev.Wait:
                        yield return new WaitForSeconds(e.N / 1000f * speed);
                        break;
                    case Ev.Float:
                        Float(e.A, e.B, e.C, floats);
                        break;
                    case Ev.Toast:
                        ShowToast(e.B);
                        break;
                    case Ev.Render:
                        RenderIntents();
                        RenderEnemyStatus();
                        RenderHeroStatus();
                        break;
                    case Ev.EnemyAct:
                        if (e.A == "attack")
                        {
                            // урон приходит в момент нарисованного удара
                            var strike = live ? live.Play("attack", animSpeed) : 0;
                            if (strike > 0) yield return new WaitForSeconds(Mathf.Clamp(strike, 0.18f, 0.6f));
                            else yield return EnemyLunge();
                        }
                        else if (e.A == "hurt")
                        {
                            if (live && live.Play("hurt", animSpeed) > 0) StartCoroutine(PHit());
                            else StartCoroutine(Shake(enemyBox, enemyHome, 7, 0.22f, enemyImg));
                        }
                        break;
                    case Ev.HeroMove:
                        if (e.A == "hurt") StartCoroutine(Pulse(vignette, 0.8f, 0.5f, false));
                        HeroMove(e.A);
                        break;
                    case Ev.Burst:
                        StartCoroutine(Pulse(flash, 0.45f, 0.4f));
                        StartCoroutine(BurstLabel());
                        break;
                    case Ev.Relic:
                        RelicPop(e.A, e.B == "enemy");
                        break;
                    case Ev.Say:
                        // первая реплика боя звучит не сразу, а когда враг встал на место (setTimeout 700 в startCombat)
                        if (!saidFirst) { saidFirst = true; var kind = e.A; StartCoroutine(LaterDo(Settings.Fast ? 0.3f : 0.7f, () => Say(kind))); }
                        else Say(e.A);
                        break;
                    case Ev.Fx:
                        {
                            // удар по врагу ждёт, пока долетит снаряд или опустится штемпель
                            var hit = PlayFx(e.A, e.B);
                            if (e.N == 1 && hit > 0) yield return new WaitForSeconds(hit);
                        }
                        break;
                    case Ev.Sfx:
                        Sound.Sfx(e.A, e.N > 0 ? e.N / 100f : 1);
                        break;
                    case Ev.Track:
                        Progress.Track(e.A, e.B, e.N);
                        break;
                }
            }
        }

        /// <summary>Эффект боя (js/fx.js) над врагом или героем и его звук. Возвращает секунды до удара.</summary>
        float PlayFx(string kind, string target)
        {
            fx.Speed = animSpeed;
            return fx.Play(kind, target);
        }

        // Движения портрета героя (plunge, pbite, phurt, pguard в style.css): выпад при ударе, укус Дружка,
        // вздрагивание от раны (краснеет) и от удара в защиту (не краснеет)
        static readonly float[] LungeAt = { 0f, 0.45f, 1f }, LungeY = { 0f, 5f, 0f }, LungeS = { 1f, 1.15f, 1f };
        static readonly float[] BiteAt = { 0f, 0.4f, 1f }, BiteX = { 0f, 6f, 0f }, BiteR = { 0f, -4f, 0f }, BiteS = { 1f, 1.08f, 1f };
        static readonly float[] HurtAt = { 0f, 0.15f, 0.4f, 0.65f, 0.85f, 1f }, HurtX = { 0f, -6f, 5f, -3f, 2f, 0f }, HurtS = { 1f, 1.07f, 1f, 1f, 1f, 1f }, HurtTint = { 0f, 1f, 0f, 0f, 0f, 0f };
        static readonly float[] GuardAt = { 0f, 0.2f, 0.55f, 0.8f, 1f }, GuardX = { 0f, -3f, 2f, -1f, 0f }, GuardS = { 1f, 1.03f, 1f, 1f, 1f };
        static readonly float[] LungeFx = { 0f, 1f, 0f }, GuardFx = { 0f, 1f, 0f, 0f, 0f };
        // filter в тех же кадрах: brightness выше 1 цвет картинки не умеет, поэтому поверх лица проявляется
        // готовая копия с фильтром (Ui.Filter). Раньше красноту давал цвет круга-маски, а его не видно: рана не вспыхивала
        const string LungeFilter = "brightness 1.25", GuardFilter = "brightness 1.35 saturate .65",
            HurtFilter = "brightness 1.5 sepia .6 saturate 2.4 hue -35";
        int faceMove;

        void HeroMove(string kind)
        {
            var art = faceRt ? faceRt.Find("art") as RectTransform : null;
            var step = FacePose(art, kind, out var dur);
            if (step == null) return;
            var id = ++faceMove;
            // новое движение перебивает прежнее, как смена класса у .portrait
            Anim.Run(this, dur / animSpeed, p => { if (id == faceMove) step(p); });
        }

        static Action<float> FacePose(RectTransform art, string kind, out float dur)
        {
            dur = 0;
            if (!art) return null;
            switch (kind)
            {
                case "lunge": dur = 0.3f; return p => Face(art, new Vector2(0, Anim.Key(p, LungeAt, LungeY)), Anim.Key(p, LungeAt, LungeS), 0, LungeFilter, Anim.Key(p, LungeAt, LungeFx));
                case "bite": dur = 0.35f; return p => Face(art, new Vector2(Anim.Key(p, BiteAt, BiteX), 0), Anim.Key(p, BiteAt, BiteS), Anim.Key(p, BiteAt, BiteR), null, 0);
                case "hurt": dur = 0.38f; return p => Face(art, new Vector2(Anim.Key(p, HurtAt, HurtX), 0), Anim.Key(p, HurtAt, HurtS), 0, HurtFilter, Anim.Key(p, HurtAt, HurtTint));
                case "guard": dur = 0.32f; return p => Face(art, new Vector2(Anim.Key(p, GuardAt, GuardX), 0), Anim.Key(p, GuardAt, GuardS), 0, GuardFilter, Anim.Key(p, GuardAt, GuardFx));
                default: return null;
            }
        }

        /// <summary>Для снимков: лицо героя замирает в пике движения (выпад 45 %, рана 15 %, защита 20 %),
        /// как .portrait.lunge / .hurt / .guard на паузе в тот же миг. Кадры движения в обходе ловят его не всегда.</summary>
        public void TourFace(string kind)
        {
            var art = faceRt ? faceRt.Find("art") as RectTransform : null;
            FacePose(art, kind, out _)?.Invoke(kind == "lunge" ? LungeAt[1] : kind == "hurt" ? HurtAt[1] : GuardAt[1]);
        }

        // двигается само лицо внутри круга (#app.skin .herobar .portrait.hurt > *), круг с фоном стоит на месте
        static void Face(RectTransform art, Vector2 off, float scale, float rot, string filter, float k)
        {
            if (!art) return;
            art.anchoredPosition = off;
            art.localScale = Vector3.one * scale;
            art.localRotation = Quaternion.Euler(0, 0, rot);
            var fi = art.Find("flash") is RectTransform fl ? fl.GetComponent<Image>() : null;
            if (filter == null || k <= 0.001f) { if (fi) fi.enabled = false; return; }
            var src = art.GetComponent<Image>().sprite;
            if (!src) return;
            if (!fi)
            {
                fi = Ui.Img("flash", art, null, Color.white);
                fi.preserveAspect = true;
                fi.rectTransform.Fill();
            }
            var want = Ui.Filter(src, filter);
            if (fi.sprite != want) fi.sprite = want;
            fi.enabled = true;
            fi.color = new Color(1, 1, 1, k);
        }

        // удар по живому врагу (.enemy.hit > canvas.live: phit .25s): один толчок вправо на 5 и вспышка brightness(1.35)
        // на 35 %, обратно к 100 %. Было: дрожь туда-сюда почти три раза и без вспышки
        static readonly float[] PHitAt = { 0f, 0.35f, 1f }, PHitX = { 0f, 5f, 0f }, PHitB = { 0f, 0.35f, 0f };
        int hitSeq;

        IEnumerator PHit()
        {
            var my = ++hitSeq;
            for (var t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                if (!enemyBox || dying || my != hitSeq) yield break;
                var p = t / 0.25f;
                enemyBox.anchoredPosition = enemyHome + new Vector2(Anim.Key(p, PHitAt, PHitX), 0);
                if (live) live.Flash = Anim.Key(p, PHitAt, PHitB);
                yield return null;
            }
            if (my != hitSeq) yield break;
            if (live) live.Flash = 0;
            if (enemyBox && !dying) enemyBox.anchoredPosition = enemyHome;
        }

        /// <summary>Для снимка: живой враг в пике удара (phit на 35 %): сдвиг на 5 вправо и вспышка 1,35.
        /// Ставится через секунду, когда зона врага уже проявилась (ZoneIn двигает её сама).</summary>
        public void TourHit() => StartCoroutine(HoldHit());

        /// <summary>Для снимка: щиты защиты у героя (5) и врага (7), только на экране (веб: /tmp/w/blk.js).</summary>
        public void TourBlocks() => StartCoroutine(TourBlocksRun());

        IEnumerator TourBlocksRun()
        {
            yield return new WaitForSecondsRealtime(0.8f);
            var s = C.Snap();
            s.Block = 5;
            s.EBlock = 7;
            ApplySnap(s);
        }

        /// <summary>Для снимка: через секунду враг играет свою гибель, тень под ним тает (без конца боя).</summary>
        public void TourDeath() => StartCoroutine(TourDeathRun());

        IEnumerator TourDeathRun()
        {
            yield return new WaitForSecondsRealtime(1f);
            if (!live) yield break;
            var dur = live.Duration("death", animSpeed);
            if (dur <= 0) yield break;
            dying = true;
            live.Play("death", animSpeed);
            if (enemyShade) StartCoroutine(FadeShade(dur));
        }

        IEnumerator HoldHit()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            if (!live || !enemyBox) yield break;
            live.Flash = PHitB[1];
            enemyBox.anchoredPosition = enemyHome + new Vector2(PHitX[1], 0);
        }

        // встряска зоны врага (shake в fx.js): 6 точек на единицу силы, 0,34 с
        IEnumerator ZoneShake(float power)
        {
            var d = 6 * power;
            var keys = new[] { 0f, d, -d, d * 0.6f, -d * 0.3f, 0f };
            const float dur = 0.34f;
            for (var t = 0f; t < dur; t += Time.deltaTime)
            {
                if (!enemyBox || dying) yield break;
                var p = t / dur * 5;
                var i = Mathf.Min(4, (int)p);
                var x = Mathf.Lerp(keys[i], keys[i + 1], p - i);
                enemyBox.anchoredPosition = enemyHome + new Vector2(x, i % 2 == 0 ? 1 : -1);
                yield return null;
            }
            if (enemyBox && !dying) enemyBox.anchoredPosition = enemyHome;
        }

        // окраска врага на время: горит, замёрз, ослаб (.enemy.burning / .frosty / .withered)
        int tintSeq;
        IEnumerator EnemyTint(string kind, float dur)
        {
            var c = kind == "burning" ? new Color(1f, 0.78f, 0.55f) : kind == "frosty" ? new Color(0.72f, 0.88f, 1f) : new Color(0.82f, 0.7f, 0.95f);
            var my = ++tintSeq;
            SetTint(c);
            yield return new WaitForSeconds(dur);
            if (my == tintSeq) SetTint(Color.white);
        }

        Color sceneTint = Color.white;

        // окраска приходит и уходит за 0.25 с (.enemy > canvas: transition filter .25s), а не щелчком
        Color tintWant = Color.white, tintNow = Color.white;
        bool tintSet;

        void SetTint(Color c)
        {
            tintWant = new Color(c.r * sceneTint.r, c.g * sceneTint.g, c.b * sceneTint.b, 1);
            if (!tintSet) { tintSet = true; tintNow = tintWant; ApplyTint(); }
        }

        void StepTint()
        {
            if (tintNow == tintWant) return;
            var d = Time.deltaTime / 0.25f;
            tintNow = new Color(Mathf.MoveTowards(tintNow.r, tintWant.r, d), Mathf.MoveTowards(tintNow.g, tintWant.g, d), Mathf.MoveTowards(tintNow.b, tintWant.b, d), 1);
            ApplyTint();
        }

        void ApplyTint()
        {
            var c = tintNow;
            if (live) live.Tint = c;
            else if (enemyImg) enemyImg.color = new Color(c.r, c.g, c.b, enemyImg.color.a);
        }

        IEnumerator FadeShade(float dur)
        {
            for (var t = 0f; t < dur && enemyShade; t += Time.deltaTime)
            {
                enemyShade.canvasRenderer.SetAlpha(1 - Anim.Bezier(0.6f, 0f, 0.9f, 0.6f, t / dur));
                yield return null;
            }
            if (enemyShade) enemyShade.canvasRenderer.SetAlpha(0);
        }

        // гибель без своей раскадровки (.enemy.dying): враг оседает, уменьшается и тает
        IEnumerator Dying(float dur)
        {
            dying = true;
            if (squash) squash.enabled = false;
            if (rageGlow) rageGlow.SetActive(false);
            var c = enemyImg.color;
            for (var t = 0f; t < dur; t += Time.deltaTime)
            {
                if (!enemyBox) yield break;
                var k = t / dur;
                var sc = 1 - 0.4f * k;
                var size = enemyBox.sizeDelta;
                // уменьшается к ногам: низ рамки по середине остаётся на месте и оседает на 30 точек
                enemyBox.anchoredPosition = enemyHome + new Vector2((1 - sc) * size.x / 2, -(1 - sc) * size.y - 30 * k);
                enemyBox.localScale = Vector3.one * sc;
                if (live) live.Alpha = 1 - k;
                else enemyImg.color = new Color(c.r, c.g, c.b, c.a * (1 - k));
                if (enemyShade) enemyShade.canvasRenderer.SetAlpha(1 - k);
                yield return null;
            }
            if (live) live.Alpha = 0;
            else enemyImg.color = new Color(c.r, c.g, c.b, 0);
        }

        /// <summary>Гибель врага (winCombat в game.js): последняя фраза, нарисованная гибель или растворение,
        /// из врага сыплются монеты. Шутиха взрывается в момент вспышки своей гибели и может забрать героя с собой.</summary>
        IEnumerator WinShow()
        {
            if (!C.Boomed && Say("death")) yield return new WaitForSeconds(0.8f);
            var prize = tier == "boss" ? "triumph" : "loot";
            FxPlayer.Warm(prize);   // ролики монет и праздника грузятся, пока враг падает
            var juice = 0.9f / animSpeed;
            var dur = live ? live.Duration("death", animSpeed) : 0;
            if (dur > 0)
            {
                var flash = live.Play("death", animSpeed);
                // тень под ногами тает вместе с нарисованной гибелью (.enemy.dying.drawn::before: opacity 0 за длину ролика,
                // cubic-bezier(.6, 0, .9, .6)). Раньше тень оставалась на снегу под пустым местом
                if (enemyShade) StartCoroutine(FadeShade(dur));
                var lead = dur * 0.4f;
                var gone = 0f;
                if (C.Blast > 0)
                {
                    gone = Mathf.Min(flash > 0 ? flash : lead, lead);
                    yield return new WaitForSeconds(gone);
                    if (C.BlastHero()) { yield return Drain(); yield break; }
                    yield return Drain();
                    gone += 0.3f;
                }
                yield return new WaitForSeconds(Mathf.Max(0, lead - gone));
                PlayFx(prize, "enemy");
                yield return new WaitForSeconds(Mathf.Max(dur + 0.2f - Mathf.Max(lead, gone), juice));
            }
            else
            {
                StartCoroutine(Dying(0.8f / animSpeed));
                yield return new WaitForSeconds(0.25f);
                if (C.Blast > 0)
                {
                    var dead = C.BlastHero();
                    yield return Drain();
                    if (dead) yield break;
                }
                PlayFx(prize, "enemy");
                yield return new WaitForSeconds(Mathf.Max(0.55f, juice));
            }
        }

        // раздача (deal в style.css): карта прилетает слева снизу, повёрнутая на 30°, и проявляется; 0,35 с, карты идут через 60 мс
        IEnumerator Deal()
        {
            var list = cards.ToList();
            for (var i = 0; i < list.Count; i++)
            {
                var rt = list[i].Rect;
                var home = rt.anchoredPosition;
                var rot = rt.localEulerAngles.z > 180 ? rt.localEulerAngles.z - 360 : rt.localEulerAngles.z;
                var cg = rt.gameObject.GetComponent<CanvasGroup>() ?? Ui.Cg(rt.gameObject);
                cg.alpha = 0;
                rt.anchoredPosition = home + new Vector2(-200, -160);
                rt.localRotation = Quaternion.Euler(0, 0, 30);
                Anim.Run(this, 0.35f, p =>
                {
                    if (!rt) return;
                    var k = Anim.Ease(p);
                    rt.anchoredPosition = Vector2.LerpUnclamped(home + new Vector2(-200, -160), home, k);
                    rt.localRotation = Quaternion.Euler(0, 0, Mathf.LerpUnclamped(30, rot, k));
                    cg.alpha = k;
                }, i * 0.06f);
            }
            yield break;
        }

        static IEnumerator Slide(RectTransform rt, Vector2 to, float dur, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            if (!rt) yield break;
            var from = rt.anchoredPosition;
            for (var t = 0f; t < dur; t += Time.deltaTime)
            {
                if (!rt) yield break;
                var k = 1 - Mathf.Pow(1 - t / dur, 3);
                rt.anchoredPosition = Vector2.LerpUnclamped(from, to, k);
                yield return null;
            }
            if (rt) rt.anchoredPosition = to;
        }

        // выпад врага (elunge в style.css): за 0.3 с подаётся вниз на 40 и вырастает до 1.12, потом назад
        static readonly float[] ELungeAt = { 0f, 0.5f, 1f }, ELungeY = { 0f, -40f, 0f }, ELungeS = { 1f, 1.12f, 1f };
        IEnumerator EnemyLunge()
        {
            const float dur = 0.3f;
            for (var t = 0f; t < dur; t += Time.deltaTime)
            {
                if (!enemyBox) yield break;
                var p = t / dur;
                enemyBox.anchoredPosition = enemyHome + new Vector2(0, Anim.Key(p, ELungeAt, ELungeY, Anim.Ease));
                var sc = Anim.Key(p, ELungeAt, ELungeS, Anim.Ease);
                enemyBox.localScale = new Vector3(sc, sc, 1);
                yield return null;
            }
            if (!enemyBox) yield break;
            enemyBox.anchoredPosition = enemyHome;
            enemyBox.localScale = Vector3.one;
        }

        static IEnumerator Shake(RectTransform rt, Vector2 home, float amp, float dur, Image tint)
        {
            if (tint) tint.color = new Color(1f, 0.55f, 0.5f, tint.color.a);
            for (var t = 0f; t < dur; t += Time.deltaTime)
            {
                if (!rt) yield break;
                var k = 1 - t / dur;
                rt.anchoredPosition = home + new Vector2(Mathf.Sin(t * 70) * amp * k, 0);
                yield return null;
            }
            if (rt) rt.anchoredPosition = home;
            if (tint) tint.color = new Color(1, 1, 1, tint.color.a);
        }

        static IEnumerator Tint(Image img, Color c, float dur)
        {
            if (!img) yield break;
            var a = img.color.a;
            img.color = new Color(c.r, c.g, c.b, a);
            yield return new WaitForSeconds(dur);
            if (img) img.color = new Color(1, 1, 1, img.color.a);
        }

        static IEnumerator Pulse(Image img, float peak, float dur, bool rise = true)
        {
            var c = img.color;
            for (var t = 0f; t < dur; t += Time.deltaTime)
            {
                // rise: быстро разгорается и гаснет; иначе сразу в полную силу и тает (fadeout)
                var k = !rise ? 1 - t / dur : t < dur * 0.25f ? t / (dur * 0.25f) : 1 - (t - dur * 0.25f) / (dur * 0.75f);
                img.color = new Color(c.r, c.g, c.b, peak * k);
                yield return null;
            }
            img.color = new Color(c.r, c.g, c.b, 0);
        }

        static IEnumerator Fade(Image img, float dur)
        {
            if (!img) yield break;
            var c = img.color;
            for (var t = 0f; t < dur; t += Time.deltaTime)
            {
                if (!img) yield break;
                img.color = new Color(c.r, c.g, c.b, c.a * (1 - t / dur));
                yield return null;
            }
            if (img) img.color = new Color(c.r, c.g, c.b, 0);
        }

        static readonly Dictionary<string, Color> FloatColor = new Dictionary<string, Color>
        {
            ["dmgf"] = new Color32(0xFF, 0x62, 0x50, 0xFF),
            ["blockf"] = new Color32(0xA9, 0xCB, 0xFF, 0xFF),
            ["burnf"] = new Color32(0xFF, 0xB8, 0x45, 0xFF),
            ["healf"] = new Color32(0x8D, 0xFF, 0x9A, 0xFF),
            ["weakf"] = new Color32(0xDC, 0xBC, 0xFF, 0xFF),
        };

        // размеры всплывающих надписей из style.css (.float 34, .dmgf 46, .small 24, .blockf 26, .burnf 24, .weakf 22)
        static readonly Dictionary<string, int> FloatSize = new Dictionary<string, int>
        {
            ["dmgf"] = 46, ["blockf"] = 26, ["burnf"] = 24, ["weakf"] = 22,
        };

        /// <summary>Всплывающая надпись над врагом или героем (floatText в game.js).</summary>
        void Float(string target, string text, string cls, Dictionary<string, float> recent, bool late = false)
        {
            // «Ярость» выходит чуть позже числа урона, чтобы не лечь на него (setTimeout 380 в rageCheck)
            if (!late && (cls ?? "").Contains("ragef"))
            {
                StartCoroutine(LaterDo(Settings.Fast ? 0.16f : 0.38f, () => Float(target, text, cls, recent, true)));
                return;
            }
            var key = target ?? "hero";
            var now = Time.time;
            var stack = recent.TryGetValue(key, out var at) && now - at < 0.35f;
            recent[key] = now;
            var baseCls = (cls ?? "").Split(' ')[0];
            var small = (cls ?? "").Contains("small");
            var col = FloatColor.TryGetValue(baseCls, out var c) ? c : Ui.Paper;
            var size = small ? 24 : FloatSize.TryGetValue(baseCls, out var fs) ? fs : 34;
            var t = Ui.Label("float", fxLayer, text, size, col, TextAnchor.MiddleCenter, true).Outline(new Color(0.1f, 0.07f, 0.13f, 1f), 2f);
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var pos = key == "enemy" ? new Vector2(200, -250) : new Vector2(150, -(Boot.Instance.Safe.rect.height - 130));
            pos += new Vector2((float)(uiRnd.NextDouble() * 40 - 20), stack ? -34 : 0);
            // «Ярость» стоит выше и почти не всплывает: прямо над ней значки намерений (.float.ragef)
            var rage = (cls ?? "").Contains("ragef");
            if (rage) { t.fontSize = 30; t.color = new Color32(0xFF, 0x7A, 0x4A, 0xFF); pos += new Vector2(0, 94); }
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0, 1);
            t.rectTransform.sizeDelta = new Vector2(300, 56);
            t.rectTransform.anchoredPosition = pos;
            StartCoroutine(Rise(t, 1.15f, rage ? FloatRageAt : FloatAt, rage ? FloatRageY : FloatY));
        }

        // floatup и floatrage из style.css: вылет с подскоком, подъём и растворение
        static readonly float[] FloatAt = { 0f, 0.12f, 0.24f, 0.62f, 1f }, FloatY = { -8f, 6f, 10f, 34f, 72f };
        static readonly float[] FloatRageAt = { 0f, 0.12f, 0.24f, 0.7f, 1f }, FloatRageY = { -8f, 4f, 6f, 14f, 20f };
        static readonly float[] FloatScale = { 0.5f, 1.22f, 1f, 1f, 0.96f }, FloatAlpha = { 0f, 1f, 1f, 1f, 0f };

        static IEnumerator Rise(Text t, float dur, float[] at, float[] y)
        {
            var rt = t.rectTransform;
            var from = rt.anchoredPosition;
            var c = t.color;
            var outline = t.GetComponents<Shadow>();
            for (var k = 0f; k < dur; k += Time.deltaTime)
            {
                if (!t) yield break;
                var p = k / dur;
                rt.anchoredPosition = from + new Vector2(0, Anim.Key(p, at, y));
                rt.localScale = Vector3.one * Anim.Key(p, at, FloatScale);
                var a = Anim.Key(p, at, FloatAlpha);
                t.color = new Color(c.r, c.g, c.b, a);
                foreach (var o in outline) { var oc = o.effectColor; o.effectColor = new Color(oc.r, oc.g, oc.b, a); }
                yield return null;
            }
            if (t) Destroy(t.gameObject);
        }

        // Талисман сработал (FX.relic): значок с названием всплывает у героя или у врага и тает, звучит «proc».
        // Несколько подряд (начало боя) идут одной очередью на обе стороны (relicQ в fx.js), через 0,4 с (быстрые анимации — 0,22),
        // чтобы названия не легли одно на другое.
        float relicNext;
        float relicHold = -1;   // обход: доля жизни, на которой значки замирают (−1 — живут как обычно)
        readonly List<RelicLive> relicLive = new List<RelicLive>();

        sealed class RelicLive
        {
            public RectTransform Outer;
            public Vector2 Home;
            public Image Rays;
            public CanvasGroup Name;
            public int Side, Slot;
        }

        void RelicPop(string id, bool onEnemy)
        {
            var now = Time.time;
            var at = Mathf.Max(now, relicNext);
            relicNext = at + (Settings.Fast ? 0.22f : 0.4f);
            StartCoroutine(RelicRise(id, onEnemy, at - now));
        }

        static Sprite relicRays;

        /// <summary>.relicpop .rays: repeating-conic-gradient(rgba(255, 220, 140, .55) 0 10deg, transparent 10deg 30deg) — 12 лучей
        /// по 10°, под маской radial-gradient(closest-side, #000 35%, transparent): до 0,35 радиуса полностью, к краю на нет.</summary>
        static Sprite RelicRays
        {
            get
            {
                if (relicRays) return relicRays;
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                for (var y = 0; y < n; y++)
                    for (var x = 0; x < n; x++)
                    {
                        float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                        var rr = Mathf.Sqrt(dx * dx + dy * dy);
                        var r = rr / (n / 2f);
                        // угол от верха по часовой стрелке, как у conic-gradient; край луча сглажен на одну точку текстуры
                        var deg = Mathf.Repeat(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg, 30f);
                        var edge = (deg <= 10f ? Mathf.Min(deg, 10f - deg) : -Mathf.Min(deg - 10f, 30f - deg)) * Mathf.Deg2Rad * rr;
                        var band = Mathf.Clamp01(edge + 0.5f);
                        var mask = Mathf.Clamp01((1f - r) / 0.65f);
                        px[y * n + x] = new Color32(255, 220, 140, (byte)Mathf.RoundToInt(255 * 0.55f * band * mask));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                relicRays = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
                return relicRays;
            }
        }

        // keyframes fxrelic (1,1 с, ease-out на каждом отрезке): 0 % translateY(16) scale(.4) прозрачен, 18 % scale(1.08) виден,
        // 28 % scale(1), 80 % ещё виден, 100 % translateY(−24) прозрачен. Масштаб — от середины столбика (значок и название)
        static void RelicKeys(float p, out float y, out float s, out float o)
        {
            if (p < 0.18f) { var k = Anim.EaseOut(p / 0.18f); y = 16 * (1 - k); s = 0.4f + 0.68f * k; }
            else if (p < 0.28f) { var k = Anim.EaseOut((p - 0.18f) / 0.1f); y = 0; s = 1.08f - 0.08f * k; }
            else { var k = Anim.EaseOut((p - 0.28f) / 0.72f); y = -24 * k; s = 1; }
            o = p < 0.18f ? Anim.EaseOut(p / 0.18f) : p < 0.8f ? 1 : 1 - Anim.EaseOut((p - 0.8f) / 0.2f);
        }

        IEnumerator RelicRise(string id, bool onEnemy, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            var sprite = Ui.Art("r2/" + id);
            if (!sprite || !fxLayer || fx == null) yield break;
            var side = onEnemy ? 1 : 0;
            // прежние значки той же стороны отъезжают в ряд, мельчают до .7 и теряют подпись и лучи (.fx.relicup.old)
            relicLive.RemoveAll(l => !l.Outer);
            foreach (var l in relicLive)
                if (l.Side == side) { l.Slot++; StartCoroutine(RelicAside(l, onEnemy ? -1 : 1)); }
            // место как в fx.js: у врага на 90 правее и 80 выше середины его рамки, у героя на 60 правее и 120 выше портрета
            var a = fx.Anchor(onEnemy ? "enemy" : "hero");
            var at = onEnemy ? new Vector2(a.X + 90, a.Y - 80) : new Vector2(a.X + 60, a.Y - 120);
            var outer = Ui.Node("relic " + id, fxLayer);
            outer.anchorMin = outer.anchorMax = new Vector2(0, 1);
            outer.pivot = new Vector2(0.5f, 0.5f);
            outer.sizeDelta = Vector2.zero;
            outer.anchoredPosition = new Vector2(at.x, -at.y);
            var box = Ui.Node("pop", outer);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(100, 84);
            var cg = Ui.Cg(box.gameObject);
            cg.blocksRaycasts = false;
            cg.interactable = false;
            // столбик .relicpop: круг 58 (кайма 3), на 3 ниже название в строку 22; середина столбика — в точке at,
            // поэтому середина круга на 12,6 выше неё, название на 30,6 ниже
            var c = new Vector2(0, 12.6f);
            var rays = Ui.Img("rays", box, RelicRays, Color.white);
            rays.raycastTarget = false;
            rays.rectTransform.At(new Vector2(0.5f, 0.5f), c, new Vector2(100, 100));
            // box-shadow 0 0 0 2px var(--ink), 0 0 14px rgba(255, 210, 120, .8): тёмное кольцо 2 вокруг каймы и золотое свечение (σ 7)
            var glowSprite = Ui.DropGlow(Ui.Circle, 7f / 58.4f, out var pad);
            if (glowSprite)
            {
                var g = Ui.Img("glow", box, glowSprite, new Color32(255, 210, 120, 204));
                g.raycastTarget = false;
                g.rectTransform.At(new Vector2(0.5f, 0.5f), c, Vector2.one * 58.4f * (1 + 2 * pad));
            }
            var ink = Ui.Img("ink", box, Ui.Circle, Ui.WebInk);
            ink.raycastTarget = false;
            ink.rectTransform.At(new Vector2(0.5f, 0.5f), c, new Vector2(62.4f, 62.4f));
            var ring = Ui.Img("ring", box, Ui.Circle, new Color32(0xE6, 0xC4, 0x5A, 0xFF));
            ring.raycastTarget = false;
            ring.rectTransform.At(new Vector2(0.5f, 0.5f), c, new Vector2(58.4f, 58.4f));
            // фон круга radial-gradient(#3a3150, #1e1a2c), у края круга 0,707 пути (как у крупного мига талисмана)
            var disc = Ui.Img("disc", box, Ui.Circle, new Color32(0x1E, 0x1A, 0x2C, 0xFF));
            disc.raycastTarget = false;
            disc.rectTransform.At(new Vector2(0.5f, 0.5f), c, new Vector2(52.4f, 52.4f));
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var mid = Ui.Img("mid", disc.transform, Glow.Radial("mrelicdisc", new[] { 0f, 1f }, new[] { 1f, 0.293f }), new Color32(0x3A, 0x31, 0x50, 0xFF));
            mid.raycastTarget = false;
            mid.rectTransform.Fill();
            var img = Ui.Img("i", box, sprite, Color.white);
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.At(new Vector2(0.5f, 0.5f), c, new Vector2(44, 44));
            CanvasGroup nameCg = null;
            if (defs.Relics.TryGetValue(id, out var def) && !string.IsNullOrEmpty(def.Name))
            {
                // .relicpop b: 15px заголовочным шрифтом, #ffe9b0, тень 0 2px 0 var(--ink) и ореол 0 0 4px #000
                var name = Ui.Label("b", box, def.Name, 15, new Color32(0xFF, 0xE9, 0xB0, 0xFF), TextAnchor.MiddleCenter, true)
                    .Halo(0, 2, 0, Ui.WebInk).Halo(0, 0, 4, Color.black);
                name.raycastTarget = false;
                name.horizontalOverflow = HorizontalWrapMode.Overflow;
                name.rectTransform.At(new Vector2(0.5f, 0.5f), new Vector2(0, -30.6f), new Vector2(200, 22));
                nameCg = Ui.Cg(name.gameObject);
            }
            var me = new RelicLive { Outer = outer, Home = outer.anchoredPosition, Rays = rays, Name = nameCg, Side = side };
            relicLive.Add(me);
            Sound.Sfx("proc");
            // столбик живёт 1,1 с и при быстрых анимациях (в fx.js его время не сокращается); лучи вертятся раз в 3 с
            const float dur = 1.1f;
            for (var t = 0f; ; t += Time.deltaTime)
            {
                if (!box) yield break;
                var p = t / dur;
                if (relicHold >= 0) p = Mathf.Min(p, relicHold);
                else if (p >= 1) break;
                RelicKeys(p, out var y, out var s, out var o);
                box.anchoredPosition = new Vector2(0, -y);
                box.localScale = Vector3.one * s;
                cg.alpha = o;
                rays.rectTransform.localEulerAngles = new Vector3(0, 0, relicHold >= 0 ? 0 : -360f * Mathf.Repeat(t / 3f, 1f));
                yield return null;
            }
            relicLive.Remove(me);
            if (outer) Destroy(outer.gameObject);
        }

        // .fx.relicup.old: translate(slot × dir × 46, −8), scale .7 за .22 с ease-out; подпись и лучи гаснут за .14 с
        IEnumerator RelicAside(RelicLive l, int dir)
        {
            var from = l.Outer.anchoredPosition;
            var s0 = l.Outer.localScale.x;
            var to = l.Home + new Vector2(l.Slot * dir * 46f, 8f);
            var a0 = l.Name ? l.Name.alpha : 0;
            var r0 = l.Rays ? l.Rays.color.a : 0;
            for (var t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                if (!l.Outer) yield break;
                var k = Anim.EaseOut(t / 0.22f);
                l.Outer.anchoredPosition = Vector2.Lerp(from, to, k);
                l.Outer.localScale = Vector3.one * Mathf.Lerp(s0, 0.7f, k);
                var f = Mathf.Clamp01(t / 0.14f);
                if (l.Name) l.Name.alpha = Mathf.Lerp(a0, 0, f);
                if (l.Rays) l.Rays.color = new Color(1, 1, 1, Mathf.Lerp(r0, 0, f));
                yield return null;
            }
            if (!l.Outer) yield break;
            l.Outer.anchoredPosition = to;
            l.Outer.localScale = Vector3.one * 0.7f;
            if (l.Name) l.Name.alpha = 0;
            if (l.Rays) l.Rays.color = new Color(1, 1, 1, 0);
        }

        /// <summary>Обход: два талисмана героя подряд (первый отъехал в ряд) и один у врага, замершие на 30 % жизни (330 мс):
        /// круг с каймой, лучи и подпись видны целиком.</summary>
        public void TourRelics(string hero1, string hero2, string enemy) => StartCoroutine(HoldRelics(hero1, hero2, enemy));

        IEnumerator HoldRelics(string hero1, string hero2, string enemy)
        {
            yield return new WaitForSecondsRealtime(1f);
            relicHold = 0.3f;
            StartCoroutine(RelicRise(hero1, false, 0));
            StartCoroutine(RelicRise(enemy, true, 0));
            StartCoroutine(RelicRise(hero2, false, 0));
        }

        void ShowToast(string text)
        {
            // то же сообщение, что и вне боя (toast в game.js): плашка по ширине текста с золотой каймой над рукой
            Hud.Toast(text);
        }

        static IEnumerator HideLater(GameObject go, float sec)
        {
            yield return new WaitForSeconds(sec);
            if (go) go.SetActive(false);
        }

        // ================= реплики врага (js/lore.js SAY) =================
        Coroutine sayCo;
        bool saidFirst;
        IEnumerator LaterDo(float s, Action fn)
        {
            yield return new WaitForSeconds(s);
            if (this) fn();
        }

        bool Say(string kind)
        {
            var line = Settings.Lines ? LineOf(C.Id, kind) : null;   // «Реплики врагов: скрывать»
            if (string.IsNullOrEmpty(line)) return false;
            sayText.text = line;
            sayBubble.SetActive(true);
            // saypop: пузырь вырастает из 0,6 и проявляется за четверть секунды
            var sayCg = sayBubble.GetComponent<CanvasGroup>() ?? Ui.Cg(sayBubble);
            sayCg.blocksRaycasts = false;
            var sayRt = (RectTransform)sayBubble.transform;
            Anim.Run(this, 0.25f, p =>
            {
                if (!sayRt) return;
                var k = Anim.EaseOut(p);
                sayRt.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, k);
                sayCg.alpha = k;
            });
            Progress.Add("lines");
            // длинная реплика висит дольше: 50 мс на знак (v155)
            var life = Mathf.Min(5.2f, Mathf.Max(2.6f, 0.6f + line.Length * 0.05f)) * (Settings.Fast ? 0.7f : 1);
            if (sayCo != null) StopCoroutine(sayCo);
            sayCo = StartCoroutine(HideLater(sayBubble, life));
            return true;
        }

        string LineOf(string id, string kind)
        {
            try
            {
                var say = Json.Obj(Json.Get(defs.Data.Lore, "SAY"));
                var mine = Json.Obj(Json.Get(say, id));
                if (mine == null) return null;
                if (kind != null && kind.StartsWith("tie:")) kind = "start";
                var v = Json.Get(mine, kind ?? "start") ?? Json.Get(mine, "start");
                if (v is string s) return Loc.Tr(s);
                var arr = Json.Arr(v);
                if (arr != null && arr.Count > 0) return Loc.Tr((string)arr[uiRnd.Next(arr.Count)]);
            }
            catch (Exception) { /* реплика необязательна */ }
            return null;
        }
    }

    /// <summary>Нажатие и перетаскивание карты в руке.</summary>
    public sealed class CardTouch : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public CombatScreen Screen;
        public int Index;
        bool dragging;

        public void OnPointerClick(PointerEventData e)
        {
            if (dragging) return;
            Screen.Tap(Index);
        }

        public void OnBeginDrag(PointerEventData e) { dragging = true; }

        public void OnDrag(PointerEventData e)
        {
            var canvas = GetComponentInParent<Canvas>();
            var k = canvas ? canvas.scaleFactor : 1f;
            Screen.DragTo(Index, e.delta / k, false);
        }

        public void OnEndDrag(PointerEventData e)
        {
            dragging = false;
            Screen.DragTo(Index, Vector2.zero, true);
        }
    }
}
