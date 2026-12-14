// Перенос строк как в браузере для надписей шрифтом Neucha (описания карт).
// Unity меряет строку целыми ширинами букв в размере, которым рисует (у карт 27 при масштабе 1/3), и строка выходит
// на 1–2 точки шире, чем в Chrome: «Получить 8 защиты.» (веб 67,70 при рамке 68,3) делилась на две строки.
// Здесь ширина считается по точным ширинам букв и кернингу шрифта (Resources/Data/neucha_metrics.txt,
// tools/fonts/neucha_metrics.py), строки режутся на пробелах и после дефиса, как в Chrome, и в текст ставятся «\n».
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Fitil.Game
{
    public static class WebWrap
    {
        static Dictionary<int, int> adv;
        static Dictionary<long, int> kern;
        static float upm = 1000;
        static bool loaded;

        static bool Load()
        {
            if (loaded) return adv != null;
            loaded = true;
            var ta = Resources.Load<TextAsset>("Data/neucha_metrics");
            if (!ta) return false;
            adv = new Dictionary<int, int>();
            kern = new Dictionary<long, int>();
            foreach (var line in ta.text.Split('\n'))
            {
                var p = line.Trim().Split(' ');
                if (p.Length == 2 && p[0] == "upm") upm = int.Parse(p[1]);
                else if (p.Length == 3 && p[0] == "a") adv[int.Parse(p[1])] = int.Parse(p[2]);
                else if (p.Length == 4 && p[0] == "k") kern[Key(int.Parse(p[1]), int.Parse(p[2]))] = int.Parse(p[3]);
            }
            return adv.Count > 0;
        }

        static long Key(int a, int b) => ((long)a << 21) | (uint)b;
        static bool Cyr(char c) => c >= 'Ѐ' && c <= 'ӿ';
        static int Cp(char c) => c == ' ' ? ' ' : c;   // неразрывный пробел шириной с пробел

        /// <summary>Ширина куска текста без тегов в точках при кегле px; -1, если в шрифте нет какой-то буквы.
        /// Кернинг только между буквами одной письменности: Chrome шейпит кириллицу и остальное разными кусками.</summary>
        public static float Width(string s, int from, int to, float px)
        {
            if (!Load()) return -1;
            long sum = 0;
            for (var i = from; i < to; i++)
            {
                if (!adv.TryGetValue(Cp(s[i]), out var a)) return -1;
                sum += a;
                if (i + 1 < to && Cyr(s[i]) == Cyr(s[i + 1]) && kern.TryGetValue(Key(Cp(s[i]), Cp(s[i + 1])), out var k)) sum += k;
            }
            return sum * px / upm;
        }

        public static float Width(string s, float px) => Width(s, 0, s.Length, px);

        /// <summary>Текст с «\n» на местах переноса Chrome при ширине строки max (белый пробел normal: перенос на пробеле
        /// и после дефиса между буквами; неразрывный пробел держит слова вместе; слово шире строки остаётся целым).
        /// Теги rich text сохраняются и не занимают места. null — если в шрифте нет буквы или метрик нет: пусть режет Unity.</summary>
        public static string Wrap(string text, float px, float max)
        {
            if (string.IsNullOrEmpty(text) || !Load()) return null;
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
            var cut = new List<int>();   // места в s, где пробел станет переводом строки (или после дефиса вставится «\n»)
            var breakAfterHyphen = new List<int>();
            var lineStart = 0;
            var lastBreak = -1;          // последнее место переноса в текущей строке: индекс пробела или позиция после дефиса
            var lastIsSpace = false;
            for (var i = 0; i <= s.Length; i++)
            {
                var end = i == s.Length || s[i] == ' ' || s[i] == '\n';
                var hyphenEnd = i > 0 && i < s.Length && s[i - 1] == '-' && i >= 2 && char.IsLetter(s[i - 2]) && char.IsLetter(s[i]);
                if (!end && !hyphenEnd) continue;
                // конец слова: строка от lineStart до i
                var w = Width(s, lineStart, i, px);
                if (w < 0) return null;
                // Chrome оставляет в строке текст шире рамки на 0,06–0,07 точки (при рамке 68,3), а переносит с 0,13:
                // запас 0,15% ширины (проверено на 440 описаниях карт ru, en, de, pl: все строки как в вебе)
                if (w > max * 1.0015f && lastBreak >= 0)
                {
                    if (lastIsSpace) { cut.Add(lastBreak); lineStart = lastBreak + 1; }
                    else { breakAfterHyphen.Add(lastBreak); lineStart = lastBreak; }
                    lastBreak = -1;
                    // слово, перенесённое на новую строку, может само не влезть: тогда оно остаётся целым (как в браузере)
                }
                if (i == s.Length) break;
                if (s[i] == '\n') { lineStart = i + 1; lastBreak = -1; continue; }
                if (end) { lastBreak = i; lastIsSpace = true; }
                else { lastBreak = i; lastIsSpace = false; }
            }
            if (cut.Count == 0 && breakAfterHyphen.Count == 0) return text;
            var sb = new StringBuilder(text);
            // с конца, чтобы вставки не сдвигали ещё не обработанные места
            var marks = new List<(int pos, bool insert)>();
            foreach (var c in cut) marks.Add((at[c], false));
            foreach (var h in breakAfterHyphen) marks.Add((at[h], true));
            marks.Sort((a, b) => b.pos.CompareTo(a.pos));
            foreach (var (pos, insert) in marks)
            {
                if (insert) sb.Insert(pos, '\n');
                else sb[pos] = '\n';
            }
            return sb.ToString();
        }
    }
}
