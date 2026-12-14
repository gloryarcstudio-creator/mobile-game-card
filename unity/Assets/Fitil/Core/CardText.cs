// Описания карт. Шаблоны из cardtext.<lang>.json (tools/unity/export_card_text.js):
// "Deal ⟦dmg:6⟧ damage." — в метку подставляется число с поправками боя и талисманов,
// как это делают g.dmgText, g.blkText, g.thornsText и g.burnText в game.js.
using System;
using System.Collections.Generic;
using System.Text;

namespace Fitil.Core
{
    /// <summary>Число на карте: как оно выглядит и выросло ли оно (для подсветки, как &lt;b class="up"&gt;).</summary>
    public readonly struct CardNumber
    {
        public readonly int Value;
        public readonly int Base;
        public CardNumber(int value, int @base) { Value = value; Base = @base; }
        public bool Up => Value > Base;
        public bool Down => Value < Base;
    }

    public sealed class CardTextEntry
    {
        public string Base, Up;
        public int[] Price;          // Цена здоровьем: [обычная, улучшенная] или null
        public List<string> Dynamic; // текст зависит от хода боя
        // Боевой текст (desc с g.state): гнёзда ⟦@i⟧ и ⟦dmg:@i⟧ заполняет CardText.Slots; Slots — их числа-метки для теста.
        // None — Копирка без предыдущей карты, Pad — со Штемпельной подушкой (+1 Уязвимость). [обычная, улучшенная]
        public string[] Combat, None, Pad;
        public int[][] SlotMarks;
    }

    /// <summary>Величины боя, из которых считаются гнёзда боевого текста (как g.state, g.blockNow, g.played в game.js).</summary>
    public interface ISlotSource
    {
        int Block { get; }
        int Played { get; }
        int Flame { get; }
        int DiscCount { get; }
        int Thorns { get; }
        int Ginger { get; }
        int Dog { get; }
        int Paid { get; }
        int Burn { get; }
        int UpInHand(CardInst self);
        int UpCount(CardInst self);
        int BlkNum(int n);
        int ThornsGain(int n);
        int BurnNum(int n);
    }

    public static class CardText
    {
        public const char Open = '⟦', Close = '⟧';

        public static Dictionary<string, CardTextEntry> Parse(string json)
        {
            var d = new Dictionary<string, CardTextEntry>();
            foreach (var kv in Json.Obj(Json.Parse(json)))
            {
                var o = Json.Obj(kv.Value);
                var e = new CardTextEntry { Base = Json.Str(Json.Get(o, "base")), Up = Json.Str(Json.Get(o, "up")) };
                var p = Json.Arr(Json.Get(o, "price"));
                if (p != null && p.Count == 2) e.Price = new[] { Json.Int(p[0]), Json.Int(p[1]) };
                var dyn = Json.Arr(Json.Get(o, "dynamic"));
                if (dyn != null) { e.Dynamic = new List<string>(); foreach (var x in dyn) e.Dynamic.Add((string)x); }
                e.Combat = Pair(Json.Get(o, "combat"));
                e.None = Pair(Json.Get(o, "none"));
                e.Pad = Pair(Json.Get(o, "pad"));
                var sl = Json.Arr(Json.Get(o, "slots"));
                if (sl != null && sl.Count == 2)
                    e.SlotMarks = new[] { Ints(sl[0]), Ints(sl[1]) };
                d[kv.Key] = e;
            }
            return d;
        }

        static string[] Pair(object v)
        {
            var a = Json.Arr(v);
            return a != null && a.Count == 2 ? new[] { Json.Str(a[0]), Json.Str(a[1]) } : null;
        }

        static int[] Ints(object v)
        {
            var a = Json.Arr(v);
            var r = new int[a?.Count ?? 0];
            for (var i = 0; i < r.Length; i++) r[i] = Json.Int(a[i]);
            return r;
        }

        /// <summary>Числа гнёзд боевого текста: те же формулы, что в desc карт (js/data.js). null — у карты гнёзд нет.</summary>
        public static int[] Slots(string id, bool u, CardInst c, ISlotSource g)
        {
            switch (id)
            {
                case "payback": return new[] { g.Block };
                case "snowball": return new[] { (u ? 7 : 5) + (c?.Grow ?? 0) };
                case "flurry": return new[] { 3 + (u ? 4 : 3) * g.Played };
                case "palm": return new[] { (u ? 9 : 7) * g.Flame };
                case "secret": return new[] { (u ? 11 : 8) + (c?.Grow ?? 0) };
                case "finale": return new[] { g.Played + 1 };
                case "drift": return new[] { g.Block, g.Block + g.BlkNum(g.Block) };
                case "avalanche": return new[] { (u ? 3 : 2) * g.DiscCount };
                case "registered": return new[] { (u ? 9 : 6) * (c != null && c.Mult > 0 ? c.Mult : 1) };
                case "lampglass": return new[] { (u ? 5 : 3) + (u ? 3 : 2) * g.Flame };
                case "rushmail": return new[] { g.Played / 2 };
                case "hedge": return new[] { (g.Thorns + g.ThornsGain(u ? 3 : 2)) * 2 };
                case "fan": return new[] { g.Burn, g.Burn + g.BurnNum(g.Burn) };
                case "fair": return new[] { (u ? 4 : 3) * g.Ginger };
                case "gritsparks": return new[] { (u ? 6 : 4) + (u ? 3 : 2) * g.UpInHand(c) };
                case "steelring": return new[] { (u ? 4 : 3) * g.UpCount(c) };
                case "heel": return new[] { (u ? 6 : 4) + g.Dog };
                case "howl": return new[] { g.Dog, g.Dog * 2 };
                case "livingwater": return new[] { g.Paid };
                default: return null;
            }
        }

        /// <summary>Подставляет числа гнёзд: ⟦@i⟧ — само число, ⟦dmg:@i⟧ — метка с этим числом (её дальше оформит Render).</summary>
        public static string Fill(string template, int[] slots)
        {
            if (template == null || slots == null || template.IndexOf('@') < 0) return template;
            var sb = new StringBuilder(template.Length);
            for (var i = 0; i < template.Length; i++)
            {
                var ch = template[i];
                if (ch != '@' || i == 0 || (template[i - 1] != Open && template[i - 1] != ':')) { sb.Append(ch); continue; }
                var j = i + 1;
                while (j < template.Length && char.IsDigit(template[j])) j++;
                var k = int.Parse(template.Substring(i + 1, j - i - 1), System.Globalization.CultureInfo.InvariantCulture);
                var v = k < slots.Length ? slots[k] : 0;
                if (template[i - 1] == Open && j < template.Length && template[j] == Close)
                {
                    sb.Length--;   // само число: метка ⟦…⟧ не нужна
                    sb.Append(v.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    i = j;
                }
                else
                {
                    sb.Append(v.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    i = j - 1;
                }
            }
            return sb.ToString();
        }

        /// <summary>Вне боя: числа как есть (apiStatic в game.js).</summary>
        public static readonly Func<string, int, bool, CardNumber> Static = (kind, n, spent) => new CardNumber(n, n);

        /// <summary>Собрать текст. number(kind, base, spent) даёт число для метки; kind: dmg, blk, thorns, burn.
        /// wrap(текст числа, число) оформляет его (подсветка в UI); по умолчанию просто число.</summary>
        public static string Render(string template, Func<string, int, bool, CardNumber> number, Func<CardNumber, string> wrap = null)
        {
            if (template == null) return null;
            if (template.IndexOf(Open) < 0) return template;
            var sb = new StringBuilder(template.Length);
            var i = 0;
            while (i < template.Length)
            {
                var a = template.IndexOf(Open, i);
                if (a < 0) { sb.Append(template, i, template.Length - i); break; }
                var b = template.IndexOf(Close, a + 1);
                if (b < 0) throw new FormatException("CardText: незакрытая метка в «" + template + "»");
                sb.Append(template, i, a - i);
                var parts = template.Substring(a + 1, b - a - 1).Split(':');
                var n = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                var v = number(parts[0], n, parts.Length > 2 && parts[2] == "spent");
                sb.Append(wrap != null ? wrap(v) : v.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
                i = b + 1;
            }
            return sb.ToString();
        }
    }
}
