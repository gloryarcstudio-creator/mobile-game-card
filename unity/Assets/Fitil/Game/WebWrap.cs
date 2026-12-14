// Ширина текста и перенос строк как в браузере для надписей шрифтами Neucha (описания карт) и Kurale (названия карт).
// Unity меряет строку целыми ширинами букв в размере, которым рисует (у карт 27 при масштабе 1/3), и строка выходит
// на 1–2 точки шире, чем в Chrome: «Получить 8 защиты.» (веб 67,70 при рамке 68,3) делилась на две строки.
// Здесь ширина считается по точным ширинам букв, кернингу и лигатурам шрифта (Resources/Data/*_metrics.txt,
// tools/fonts/font_metrics.py) так же, как Chrome, строки режутся на пробелах и после дефиса, и в текст ставятся «\n».
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Fitil.Game
{
    public sealed class WebWrap
    {
        static WebWrap neucha, kurale;
        static bool neuchaTried, kuraleTried;

        /// <summary>Neucha (описания карт). null, если метрик нет.</summary>
        public static WebWrap Neucha
        {
            get { if (!neuchaTried) { neuchaTried = true; neucha = Load("neucha"); } return neucha; }
        }

        /// <summary>Kurale (названия карт). null, если метрик нет.</summary>
        public static WebWrap Kurale
        {
            get { if (!kuraleTried) { kuraleTried = true; kurale = Load("kurale"); } return kurale; }
        }

        readonly Dictionary<int, int> adv = new Dictionary<int, int>();
        readonly Dictionary<long, int> kern = new Dictionary<long, int>();
        readonly Dictionary<long, int> lig2 = new Dictionary<long, int>();
        readonly Dictionary<long, int> lig3 = new Dictionary<long, int>();   // ключ: первые две буквы, третья в старших битах
        readonly Dictionary<int, (int lo, int hi)> outline = new Dictionary<int, (int, int)>();   // края очертания буквы
        float upm = 1000;

        static WebWrap Load(string name)
        {
            var ta = Resources.Load<TextAsset>("Data/" + name + "_metrics");
            if (!ta) return null;
            var m = new WebWrap();
            foreach (var line in ta.text.Split('\n'))
            {
                var p = line.Trim().Split(' ');
                if (p.Length == 2 && p[0] == "upm") m.upm = int.Parse(p[1]);
                else if (p.Length == 3 && p[0] == "a") m.adv[int.Parse(p[1])] = int.Parse(p[2]);
                else if (p.Length == 4 && p[0] == "k") m.kern[Key(int.Parse(p[1]), int.Parse(p[2]))] = int.Parse(p[3]);
                else if (p.Length == 4 && p[0] == "l") m.lig2[Key(int.Parse(p[1]), int.Parse(p[2]))] = int.Parse(p[3]);
                else if (p.Length == 4 && p[0] == "g") m.outline[int.Parse(p[1])] = (int.Parse(p[2]), int.Parse(p[3]));
                else if (p.Length == 5 && p[0] == "l") m.lig3[Key3(int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]))] = int.Parse(p[4]);
            }
            return m.adv.Count > 0 ? m : null;
        }

        static long Key(int a, int b) => ((long)a << 21) | (uint)b;
        static long Key3(int a, int b, int c) => Key(a, b) | ((long)c << 42);
        static int Cp(char c) => c == ' ' ? ' ' : c;   // неразрывный пробел шириной с пробел

        /// <summary>Часть шрифта на Google Fonts (unicode-range): latin 0, cyrillic 1, cyrillic-ext 2, остальное 3 (latin-ext;
        /// польские буквы Neucha веб берёт из своего neucha-ext.woff). Chrome шейпит каждую часть отдельно: кернинг и лигатуры
        /// только между буквами одной части (пара «т.» не кернится). Те же части в tools/fonts/font_metrics.py.</summary>
        static int Subset(int c)
        {
            if ((c >= 0x400 && c < 0x460) || c == 0x490 || c == 0x491 || c == 0x4B0 || c == 0x4B1 || c == 0x301 || c == 0x2116) return 1;
            if (c >= 0x460 && c <= 0x52F) return 2;
            if (c < 0x100 || c == 0x131 || c == 0x152 || c == 0x153 || c == 0x2BB || c == 0x2BC || c == 0x2C6 || c == 0x2DA || c == 0x2DC
                || (c >= 0x2000 && c < 0x2070) || c == 0x20AC || c == 0x2122 || c == 0x2191 || c == 0x2193 || c == 0x2212 || c == 0x2215) return 0;
            return 3;
        }

        /// <summary>Кегль, которым Chrome на самом деле меряет буквы: дробный кегль округляется вниз до 1/64 точки
        /// (8.28 → 8.2656: строка описания карты на 0,1–0,3 уже точной ширины; 13.5 и 15 — как есть).</summary>
        static float Eff(float px) => Mathf.Floor(px * 64f + 0.001f) / 64f;

        /// <summary>Ширина куска текста без тегов в точках при кегле px; -1, если в шрифте нет какой-то буквы.</summary>
        public float Width(string s, int from, int to, float px)
        {
            px = Eff(px);
            long sum = 0;
            var prev = -1;
            for (var i = from; i < to;)
            {
                var c = Cp(s[i]);
                if (!adv.TryGetValue(c, out var a)) return -1;
                var step = 1;
                var sub = Subset(c);
                if (i + 2 < to && Subset(Cp(s[i + 1])) == sub && Subset(Cp(s[i + 2])) == sub
                    && lig3.TryGetValue(Key3(c, Cp(s[i + 1]), Cp(s[i + 2])), out var l3)) { a = l3; step = 3; }
                else if (i + 1 < to && Subset(Cp(s[i + 1])) == sub && lig2.TryGetValue(Key(c, Cp(s[i + 1])), out var l2)) { a = l2; step = 2; }
                if (prev >= 0 && Subset(prev) == sub && kern.TryGetValue(Key(prev, c), out var k)) sum += k;
                sum += a;
                prev = Cp(s[i + step - 1]);
                i += step;
            }
            return sum * px / upm;
        }

        public float Width(string s, float px) => Width(s, 0, s.Length, px);

        /// <summary>Где Chrome рисует каждую букву строки s[from..to): середина её очертания от начала строки, в точках
        /// при кегле px (с кернингом и лигатурами; буквы лигатуры — в её ширине по своим долям), NaN — у пробела.
        /// Возвращает ширину строки или -1, если какой-то буквы нет.</summary>
        public float Centres(string s, int from, int to, float px, float[] centre)
        {
            px = Eff(px);
            long pen = 0;
            var prev = -1;
            var k1 = px / upm;
            for (var i = from; i < to;)
            {
                var c = Cp(s[i]);
                if (!adv.TryGetValue(c, out var a)) return -1;
                var step = 1;
                var sub = Subset(c);
                if (i + 2 < to && Subset(Cp(s[i + 1])) == sub && Subset(Cp(s[i + 2])) == sub
                    && lig3.TryGetValue(Key3(c, Cp(s[i + 1]), Cp(s[i + 2])), out var l3)) { a = l3; step = 3; }
                else if (i + 1 < to && Subset(Cp(s[i + 1])) == sub && lig2.TryGetValue(Key(c, Cp(s[i + 1])), out var l2)) { a = l2; step = 2; }
                if (prev >= 0 && Subset(prev) == sub && kern.TryGetValue(Key(prev, c), out var k)) pen += k;
                if (step == 1) centre[i - from] = outline.TryGetValue(c, out var o) ? (pen + (o.lo + o.hi) / 2f) * k1 : float.NaN;
                else
                {
                    // Unity рисует буквы лигатуры по отдельности: они встают в её ширину в долях своих ширин
                    long sum = 0;
                    for (var j = 0; j < step; j++) sum += adv.TryGetValue(Cp(s[i + j]), out var aj) ? aj : 0;
                    long part = 0;
                    for (var j = 0; j < step; j++)
                    {
                        var cj = Cp(s[i + j]);
                        var aj = adv.TryGetValue(cj, out var x) ? x : 0;
                        var mid = outline.TryGetValue(cj, out var oj) ? (oj.lo + oj.hi) / 2f : aj / 2f;
                        centre[i + j - from] = sum > 0 ? (pen + (part + mid) * a / (float)sum) * k1 : float.NaN;
                        part += aj;
                    }
                }
                pen += a;
                prev = Cp(s[i + step - 1]);
                i += step;
            }
            return pen * k1;
        }

        /// <summary>Текст с «\n» на местах переноса Chrome при ширине строки max (white-space normal: перенос на пробеле
        /// и после дефиса между буквами; неразрывный пробел держит слова вместе; слово шире строки остаётся целым).
        /// tail — добавка к ширине последней буквы (у названия «+» с отступом .1em). widest — ширина самой длинной строки.
        /// Теги rich text сохраняются и не занимают места. null — если в шрифте нет буквы: пусть режет Unity.</summary>
        public string Wrap(string text, float px, float max, float tail, out float widest)
        {
            widest = 0;
            if (string.IsNullOrEmpty(text)) return null;
            // текст без тегов и место каждой его буквы в исходной строке
            var plain = new StringBuilder(text.Length);
            var at = new List<int>(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '<')
                {
                    var end = text.IndexOf('>', i);
                    if (end > i) { i = end; continue; }
                }
                plain.Append(text[i]);
                at.Add(i);
            }
            var s = plain.ToString();
            float W(int a, int b)
            {
                var w = Width(s, a, b, px);
                return w < 0 ? -1 : w + (b == s.Length ? tail : 0);
            }
            const float slack = 0.016f;
            var cuts = new List<(int pos, bool space)>();   // перенос: пробел становится «\n», после дефиса «\n» вставляется
            var lineStart = 0;
            var lastBreak = -1;
            var lastIsSpace = false;
            for (var i = 0; i <= s.Length; i++)
            {
                var end = i == s.Length || s[i] == ' ' || s[i] == '\n';
                var hyphenEnd = i >= 2 && i < s.Length && s[i - 1] == '-' && char.IsLetter(s[i - 2]) && char.IsLetter(s[i]);
                if (!end && !hyphenEnd) continue;
                var w = W(lineStart, i);
                if (w < 0) return null;
                // Строка входит, если она шире рамки не больше чем на 1/64 точки (LayoutUnit Chrome; замерено при кеглях
                // 7–30 в рамках 59–612: «…Число — сколько» 306,203 в 306 уже переносится). С кеглем, округлённым как в Chrome
                // (Eff), так режутся все 440 описаний и 113 названий карт ru, en, de, pl.
                if (w > max + slack && lastBreak >= 0)
                {
                    cuts.Add((lastBreak, lastIsSpace));
                    widest = Mathf.Max(widest, W(lineStart, lastBreak));
                    lineStart = lastIsSpace ? lastBreak + 1 : lastBreak;
                    lastBreak = -1;
                }
                if (i == s.Length) break;
                if (s[i] == '\n') { widest = Mathf.Max(widest, W(lineStart, i)); lineStart = i + 1; lastBreak = -1; continue; }
                lastBreak = i;
                lastIsSpace = end;
            }
            widest = Mathf.Max(widest, W(lineStart, s.Length));
            if (cuts.Count == 0) return text;
            var sb = new StringBuilder(text);
            for (var j = cuts.Count - 1; j >= 0; j--)   // с конца, чтобы вставки не сдвигали ещё не обработанные места
            {
                var (pos, space) = cuts[j];
                if (space) sb[at[pos]] = '\n';
                else sb.Insert(at[pos], '\n');
            }
            return sb.ToString();
        }

        public string Wrap(string text, float px, float max) => Wrap(text, px, max, 0, out _);
    }
}
