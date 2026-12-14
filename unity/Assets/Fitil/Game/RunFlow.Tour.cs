// Обход экранов забега для снимков (клавиша F9 в редакторе, см. Tour.cs): каждый шаг открывает один экран.
using System;
using System.Collections.Generic;
using System.Linq;
using Fitil.Core;
using Fitil.Platform;

namespace Fitil.Game
{
    public sealed partial class RunFlow
    {
        Dictionary<string, object> tourRec;
        // эффекты без цели (играются у героя): так же они запускаются на опорных снимках веб-версии
        static readonly string[] FxOnHero = { "heal", "shield", "energy", "heart", "gold", "coin", "lantern", "cards", "letter", "deliver", "arrive", "price", "flamelet", "growl", "rage", "aura" };

        /// <summary>Экраны забега по порядку: имя снимка и действие, которое его открывает.</summary>
        public List<(string name, Action show)> TourSteps()
        {
            var foe = defs.Enemies.ContainsKey("scarfsnake") ? "scarfsnake" : defs.Enemies.Keys.First();
            var boss = defs.Enemies.Values.FirstOrDefault(e => e.Tier == "boss")?.Id ?? foe;
            var friend = defs.Data.Classes.Keys.FirstOrDefault(k => k != Run.Cls) ?? Run.Cls;
            var steps = new List<(string, Action)>
            {
                ("10_map", Map),
                ("09_map_toast", () => { Map(); Progress.TourToast(); }),
                ("11_fight", () => Fight(foe, "fight")),
                ("12_talk", () => Talk(foe, "fight")),
                ("13_plea", () => Plea(foe, "fight")),
                ("14_meet", () => Meet(friend)),
                ("15_event", () => Event("well")),
                ("16_shop", () => Shop(false)),
                ("17_rest", () => Rest(false)),
                ("18_chest", Chest),
                ("19_reward", () => Reward("fight")),
                ("20_boss_fight", () => Fight(boss, "boss")),
                ("21_boss_talk", () => Talk(boss, "boss")),
                ("22_boss_relic", () => BossRelic()),
                ("23_pause", Menus.ShowPause),
                ("24_deck", () => ShowDeck(Run.Deck, Loc.Tr("Колода") + " · " + Run.Deck.Count, null)),
                ("25_relics", () => { Map(); Hud.ShowRelics(G); }),
                ("26_fight_toast", () => { Fight(foe, "fight"); Progress.TourToast(); }),
                // бой в движении: выбранная карта, удар по врагу, ответный ход врага
                ("27_fight_select", () => { Fight(foe, "fight"); combat.StartCoroutine(combat.TourMoves(true, false)); }),
                ("28_fight_hit", () => { Fight(foe, "fight"); combat.StartCoroutine(combat.TourMoves(false, false)); }),
                ("29_fight_enemy_turn", () => { Fight(foe, "fight"); combat.StartCoroutine(combat.TourMoves(false, true)); }),
                ("35_pick_upgrade", () => { Rest(false); Prompt(DeckPrompt.Upgrade, 0, _ => { }); }),
                ("36_pick_remove", () => { Rest(false); Prompt(DeckPrompt.Remove, 0, _ => { }); }),
                // подсказка к намерению врага (нажатие на значок)
                ("26_fight_tip_t2000", () => { Fight(foe, "fight"); combat.StartCoroutine(combat.TourTip()); }),
                // пустой сброс в начале боя: «Пусто» и кнопка сразу под ним
                ("36_pile_empty", () => { Fight(foe, "fight"); ShowPile(new List<CardInst>(), Loc.Tr("Сброс")); }),
                // короткие сообщения и числа героя: снимок через полсекунды, пока они на экране
                ("37_quick_reward_gain", () => Reward("fight")),
                ("38_quick_combat_toast", () => { Fight(foe, "fight"); Hud.Toast(Loc.Tr("Не хватает энергии")); Hud.Toast(Loc.Tr("Не хватает энергии")); }),
                ("39_quick_talk_toast", () => { Talk(foe, "fight"); Hud.Toast("Снеговик-талисман. После победы восстановить 4 HP."); }),
            };
            // бой в движении, кадр за кадром: появление врага и раздача, удар картой, ход врага
            foreach (var ms in new[] { 450, 600, 750, 950 }) steps.Add(("60_motion_start_t" + ms, () => Fight(foe, "fight")));
            foreach (var ms in new[] { 1580, 1680, 1800, 1950, 2200 }) steps.Add(("61_motion_hit_t" + ms, () => { Fight(foe, "fight"); combat.StartCoroutine(combat.TourMoves(false, false)); }));
            foreach (var ms in new[] { 1900, 2150, 2400, 2700, 3000 }) steps.Add(("62_motion_enemy_t" + ms, () => { Fight(foe, "fight"); combat.StartCoroutine(combat.TourMoves(false, true)); }));
            steps.Add(("30_defeat", () => { Fight(foe, "fight"); Defeat(foe, "fight"); }));
            steps.Add(("31_victory", Victory));
            steps.Add(("32_summary_win", () => { if (tourRec != null) { Summary(tourRec); Progress.TourToast(); } }));
            steps.Add(("33_lose", EndRun));
            steps.Add(("34_summary_lose", () => { if (tourRec != null) Summary(tourRec); }));
            // свет и движение, которых нет на обычных шагах: мало здоровья и ярость, открытый сундук с находкой
            foreach (var ms in new[] { 1500, 1950 }) steps.Add(("63_motion_low_t" + ms, () => { Fight(boss, "boss"); combat.TourLow(); }));
            foreach (var ms in new[] { 300, 800, 1600 }) steps.Add(("64_motion_chest_t" + ms, () =>
            {
                Chest();
                var open = Boot.Instance.Safe.GetComponentsInChildren<UnityEngine.UI.Button>()
                    .FirstOrDefault(b => b.GetComponentInChildren<UnityEngine.UI.Text>() is UnityEngine.UI.Text t && Typo.Plain(t.text) == Loc.Tr("Открыть"));
                if (open) open.onClick.Invoke();
            }));
            steps.Add(("65_motion_fallen_t1200", () => { Fight(foe, "fight"); combat.TourFallen(); }));
            // крупный миг улучшенной карты: лучи и блик по карте
            if (Tour.Lang == null || Tour.Lang == "ru")
                foreach (var ms in new[] { 500, 750 }) steps.Add(("67_moment_up_t" + ms, () =>
                {
                    Chest();
                    var c = Run.Deck[0];
                    c.Up = true;   // карта уже улучшена, как в игре (ApplyPrompt до показа): «+» в названии
                    Hud.MomentCard(defs, c, Loc.Tr("Улучшена: {name}", ("name", G.CardName(c))), false);
                }));
            // сыгранная карта летит к врагу (карта играется через 1.5 с после начала боя)
            if (Tour.Lang == null || Tour.Lang == "ru")
                foreach (var ms in new[] { 1560, 1640, 1720 }) steps.Add(("70_card_fly_t" + ms, () => { Fight(foe, "fight"); combat.StartCoroutine(combat.TourMoves(false, false)); }));
            // лицо героя в пике выпада, раны и защиты (.portrait.lunge / .hurt / .guard на паузе): вспышка и сдвиг внутри круга
            if (Tour.Lang == null || Tour.Lang == "ru")
                foreach (var k in new[] { "lunge", "hurt", "guard" }) steps.Add(("78_face_" + k, () => { Fight(foe, "fight"); combat.TourFace(k); }));
            // удар по живому врагу в пике: сдвиг и вспышка (.enemy.hit > canvas.live, phit на 35 %)
            if (Tour.Lang == null || Tour.Lang == "ru")
                steps.Add(("79_enemy_hit", () => { Fight(foe, "fight"); combat.TourHit(); }));
            // сработавшие талисманы (FX.relic): круг с золотой каймой, лучи и подпись; первый талисман героя отъехал в ряд
            if (Tour.Lang == null || Tour.Lang == "ru")
                steps.Add(("79_relic_pop", () => { Fight(foe, "fight"); combat.TourRelics("oilcan", "bell", "scarf"); }));
            // новый талисман крупно: золотая кайма, тёмное кольцо и золотое свечение вокруг круга (.moment .mrelic)
            if (Tour.Lang == null || Tour.Lang == "ru")
                steps.Add(("79_moment_relic_t700", () => { Chest(); Hud.MomentRelic(defs, "oilcan"); }));
            // элита и босс на карте: мягкий золотой и лиловый ореол вокруг карточки (#app.skin .enc.t-elite / .t-boss)
            if (Tour.Lang == null || Tour.Lang == "ru")
            {
                steps.Add(("79_map_elite", () =>
                {
                    Run.Choices = new List<Encounter> { new Encounter { T = "elite", Enemy = "owl" }, new Encounter { T = "fight", Enemy = "scarfsnake" }, new Encounter { T = "shop" } };
                    Map();
                }));
                steps.Add(("79_map_boss", () =>
                {
                    Run.Choices = new List<Encounter> { new Encounter { T = "boss", Enemy = Run.Bosses.Count > 0 ? Run.Bosses[0] : boss } };
                    Map();
                    Run.Choices = null;
                }));
                // выбор на карте: лавка посередине подалась вперёд, светлее и в золотом ореоле, соседи погасли (.enc.picked / .passed)
                steps.Add(("79_map_pick", () =>
                {
                    Run.Choices = new List<Encounter> { new Encounter { T = "fight", Enemy = "scarfsnake" }, new Encounter { T = "shop" }, new Encounter { T = "rest" } };
                    Map();
                    Run.Choices = null;
                    TourPick(1);
                }));
            }
            // матрёшка: после двух раскрытий стоит меньше прежней
            if (Tour.Lang == null || Tour.Lang == "ru")
            {
                steps.Add(("72_hand10_t1500", () => { Fight(foe, "fight"); combat.TourFullHand(); }));
                // кристалл цены светится бирюзой у карт, которые можно сыграть; у карт без цены серый круг; прочие тускнеют (.nope)
                steps.Add(("79_hand_nope_t1500", () => { Fight(foe, "fight"); combat.TourHand(new[] { "strike", "heavy", "icy", "blot", "guard" }, 1); }));
                steps.Add(("71_statuses_t1500", () => { Fight(foe, "fight"); combat.TourStatuses(); }));
                foreach (var ms in new[] { 200, 1500 }) steps.Add(("69_nest_t" + ms, () => { Fight("matryoshka", "fight"); combat.TourNest(); }));
            }
            // смена экрана: прежний вид фона тает поверх нового
            if (Tour.Lang == null || Tour.Lang == "ru")
                foreach (var ms in new[] { 120, 300 }) steps.Add(("68_bg_ghost_t" + ms, () => Fight(foe, "fight")));
            // эффекты карт кадр за кадром: те же виды и те же миги, что на снимках веб-версии (200 и 450 мс после запуска)
            // Снимаются только в русском обходе: от языка эффекты не зависят
            if (Tour.Lang == null || Tour.Lang == "ru")
                foreach (var kind in ("slash fire snowball shield heal blizzard beam frost bite starfall stamp weak arrive aura avalanche bonk cards claw clock coin confetti crumbs deliver energy "
                    + "fanfare find flamelet flash flour ginger gold grind growl heart heavy icicle ink lantern letter loot mirror notes price rage roots shatter sigil sleep snow sparks spikes "
                    + "steam sugar thorns triumph vuln wind parcel").Split(' '))
                {
                    var k = kind;
                    var onHero = Array.IndexOf(FxOnHero, k) >= 0;
                    steps.Add(("66_fx_" + k + "_t2350", () => { Fight(foe, "fight"); combat.StartCoroutine(combat.TourFx(k, onHero ? null : "enemy")); }));
                }
            // много талисманов: полоса значков в бою и длинный список (в самом конце, чтобы не менять прежние кадры)
            if (Tour.Lang == null || Tour.Lang == "ru")
            {
                steps.Add(("73_relics12_fight_t1500", () =>
                {
                    foreach (var id in defs.Relics.Keys.OrderBy(k => k, StringComparer.Ordinal).Take(12)) if (!Run.Relics.Contains(id)) Run.Relics.Add(id);
                    Fight(foe, "fight");
                }));
                steps.Add(("74_relics12_list", () => { Map(); Hud.ShowRelics(G); }));
            }
            // статусы на других языках: подписи длиннее
            if (Tour.Lang != null && Tour.Lang != "ru")
                steps.Add(("75_statuses_t1500", () => { Fight(foe, "fight"); combat.TourStatuses(); }));
            if (Tour.Lang == null || Tour.Lang == "ru")
            {
                steps.Add(("76_charms_t1500", () => { Fight(foe, "fight"); combat.TourCharms(); }));
                steps.Add(("77_deck40", () =>
                {
                    var ids = defs.Cards.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
                    for (var i = 0; Run.Deck.Count < 40 && i < ids.Count; i += 3) Run.Deck.Add(new CardInst { Id = ids[i], Up = i % 2 == 0 });
                    Map();
                    ShowDeck(Run.Deck, Loc.Tr("Колода") + " · " + Run.Deck.Count, null);
                }));
                // нарисованная гибель врага: тень под ним тает за длину ролика
                steps.Add(("79_enemy_death_t2600", () => { Fight(foe, "fight"); combat.TourDeath(); }));
                // «Вспышка!» лампы: большой огонёк и подпись над врагом (.burst), на 30 % пути (веб: /tmp/w/burst.js, 270 мс)
                steps.Add(("79_burst", () => { Fight(foe, "fight"); combat.TourBurst(0.3f); }));
                // новый экран проявляется (opacity 0 → 1 за 260 мс): путь сразу после боя
                steps.Add(("79_screen_in_t100", () => Map()));
                // щиты защиты: у героя на правом конце полосы здоровья (.hblk), у врага слева от полосы (.eblk)
                steps.Add(("79_blocks", () => { Fight(foe, "fight"); combat.TourBlocks(); }));
                // сундук-соня: буква «z» на 65 % цикла zrise (веб: /tmp/w/chestz.js, 1300 мс; «z» 253..264 × 420..433)
                steps.Add(("79_chest_z", () => { ChestSnore.TourT = 0.65f; ChestSnore.TourUntil = UnityEngine.Time.realtimeSinceStartup + 8; Chest(); }));
                // купленная карта летит к кнопке «Колода» (flyToDeck): кадр на середине полёта (веб: /tmp/w/flydeck.js, 230 мс)
                steps.Add(("79_fly_deck", () => { Run.Gold = 999; Shop(false); Boot.Instance.StartCoroutine(TourBuy()); }));
            }
            return steps;
        }

        static System.Collections.IEnumerator TourBuy()
        {
            yield return new UnityEngine.WaitForSecondsRealtime(0.9f);
            Hud.TourFlyP = 0.5f;
            Hud.TourFlyUntil = UnityEngine.Time.realtimeSinceStartup + 1.5f;
            var cards = Boot.Instance.Safe.GetComponentsInChildren<UnityEngine.UI.Button>().Where(b => b.name.StartsWith("card ")).ToList();
            if (cards.Count > 1) cards[1].onClick.Invoke();
        }
    }
}
