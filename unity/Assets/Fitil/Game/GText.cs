// Надпись со склейкой пробелов, как в веб-версии (glue в js/game.js): короткий предлог или союз не остаётся
// в конце строки («Сбежал с | бельевой» → «Сбежал | с бельевой»), число не отрывается от своего слова
// («Нанести 8 | урона»), тире не начинает строку. Обычный пробел в этих местах заменяется неразрывным (U+00A0):
// uGUI по нему строку не рвёт, а в Neucha и Kurale он есть. Правится только показываемый текст.
using System.Text.RegularExpressions;
using Fitil.Core;
using UnityEngine.UI;

namespace Fitil.Game
{
    /// <summary>Text, который склеивает пробелы при каждой смене текста (Typo.Glue). Ui.Label создаёт такие надписи.
    /// На картах склейки нет (NoGlue): в вебе там клеится только число, а если и это не даёт тексту встать
    /// в рамку, склейка снимается.</summary>
    public sealed class GText : Text
    {
        string raw;
        bool off;

        public override string text
        {
            get => base.text;
            set { raw = value; base.text = off ? value : Typo.Glue(value); }
        }

        /// <summary>Без склейки: текст показывается как есть.</summary>
        public void NoGlue()
        {
            off = true;
            if (raw != null) base.text = raw;
        }
    }

    public static class Typo
    {
        public const char NB = ' ';

        // короткие слова как SHORT_WORDS в game.js; в других языках склеиваются только числа и тире
        static readonly Regex ReNum = new Regex("([0-9]%?) (?=[A-Za-zА-Яа-яЁёІіЇїЄєҐґ])", RegexOptions.CultureInvariant);
        static readonly Regex ReDash = new Regex(" (?=[—–](?:\\s|$))", RegexOptions.CultureInvariant);
        static Regex reShort;
        static string shortLang;

        static Regex Short(string lang)
        {
            if (lang == shortLang) return reShort;
            shortLang = lang;
            var words = lang == "ru" ? "в|во|и|к|ко|с|со|у|о|об|а|на|но|не|ни|по|за|из|от|до"
                : lang == "uk" ? "в|у|і|й|з|із|зі|та|на|не|ні|по|за|до|від|а|о" : null;
            reShort = words == null ? null
                : new Regex("(^|[\\s" + NB + "«(„\"])(" + words + ") (?=\\S)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return reShort;
        }

        /// <summary>Склейка пробелов (glue в game.js). Японский и китайский не трогаются: строки там режет SolidFit.</summary>
        public static string Glue(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf(' ') < 0) return s;
            var lang = Loc.Lang;
            if (lang == "ja" || lang == "zh") return s;
            var o = ReNum.Replace(s, "$1" + NB);
            o = ReDash.Replace(o, NB.ToString());
            var re = Short(lang);
            // дважды: в «и в доме» два коротких слова подряд
            if (re != null) o = re.Replace(re.Replace(o, "$1$2" + NB), "$1$2" + NB);
            return o;
        }

        /// <summary>Склейка только числа со своим словом (glue(s, true) в game.js): так клеится текст карт.</summary>
        public static string GlueNum(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf(' ') < 0 || Loc.Lang == "ja" || Loc.Lang == "zh") return s;
            return ReNum.Replace(s, "$1" + NB);
        }

        /// <summary>Текст без склейки: для сравнения надписи на экране с исходной строкой.</summary>
        public static string Plain(string s) => string.IsNullOrEmpty(s) || s.IndexOf(NB) < 0 ? s : s.Replace(NB, ' ');
    }
}
