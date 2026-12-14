// Надпись со склейкой пробелов, как в веб-версии (glue в js/game.js): короткий предлог или союз не остаётся
// в конце строки («Сбежал с | бельевой» → «Сбежал | с бельевой»), число не отрывается от своего слова
// («Нанести 8 | урона»), тире не начинает строку. Обычный пробел в этих местах заменяется неразрывным (U+00A0):
// uGUI по нему строку не рвёт, а в Neucha и Kurale он есть. Правится только показываемый текст.
// Ещё GText режет строки так же, как Chrome (WebWrap: точные ширины букв Neucha и Kurale, кернинг внутри одной части
// шрифта, перенос на пробеле и после дефиса). Unity меряет строку целыми ширинами букв в том кегле, в котором рисует,
// и рвёт строки иначе, чем веб, причём на каждом экране по-своему: на CI «Огонёк. Каждый даёт атакам +2 урона. На 3 Огоньках»
// во вступлении влезало в строку (в вебе 302,5 при ширине 300, «На 3 Огоньках» уходит вниз). Переносы ставятся только
// при показе (OnPopulateMesh) и в расчёте высоты, свойство text остаётся прежним.
using System;
using System.Reflection;
using System.Text.RegularExpressions;
using Fitil.Core;
using UnityEngine;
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

        // ---- переносы как в браузере ----

        static readonly FieldInfo FontDataField = typeof(Text).GetField("m_FontData", BindingFlags.NonPublic | BindingFlags.Instance);
        bool webOff;
        // последний расчёт: текст, рамка, кегль, шрифт — и что вышло
        string cSrc, cOut;
        Vector2 cBox;
        int cSize, cMin, cMax, cPx;
        Font cFont;
        bool cRich, cFit, cWrap, cBest, cOn;

        float css;
        int cssBase;

        /// <summary>Кегль веб-версии, если он дробный (13.5px у пояснения на свитке): Unity рисует буквы целым кеглем
        /// fontSize и растягивает их до этого кегля, строки режутся и буквы встают по ширинам этого кегля.
        /// Действует, пока fontSize тот же, что был при установке (кегль поменяли — снова целый). Ставится через Ui.Css.</summary>
        public float CssPx
        {
            get => css > 0 && fontSize == cssBase ? css : 0;
            set { css = value; cssBase = fontSize; cOn = false; cW = null; SetAllDirty(); }
        }

        /// <summary>Кегль в точках веба, которым считаются строки и ширины (дробный CssPx или fontSize).</summary>
        public float EmPx => Em(fontSize);

        float Em(int px) => css > 0 && px == cssBase && fontSize == cssBase ? css : px;

        /// <summary>Строки режет сам Unity (для надписей, которые подгоняются своим кодом).</summary>
        public GText NoWebWrap()
        {
            webOff = true;
            cOn = false;
            SetAllDirty();
            return this;
        }

        WebWrap Metrics() => !font ? null : font == Ui.Font ? WebWrap.Neucha : font == Ui.TitleFont ? WebWrap.Kurale : null;

        /// <summary>Текст s с «\n» на местах переноса Chrome при ширине строки w и кегле px (шрифт этой надписи);
        /// null — если так посчитать нельзя: шрифт без метрик, нет буквы, тег size, японский и китайский (там SolidFit).</summary>
        string WebAt(string s, float w, int px, out float widest)
        {
            widest = 0;
            if (webOff || string.IsNullOrEmpty(s) || w < 1 || px < 1) return null;
            var lang = Loc.Lang;
            if (lang == "ja" || lang == "zh") return null;
            if (s.IndexOf('<') >= 0 && (!supportRichText || s.IndexOf("<size", StringComparison.OrdinalIgnoreCase) >= 0)) return null;
            var m = Metrics();
            return m == null ? null : m.Wrap(s, Em(px), w, 0, out widest);
        }

        /// <summary>Ширина строки s в Chrome кеглем надписи (без тегов), или -1, если так посчитать нельзя.</summary>
        public float WebWidth(string s)
        {
            if (webOff || string.IsNullOrEmpty(s)) return string.IsNullOrEmpty(s) ? 0 : -1;
            var lang = Loc.Lang;
            if (lang == "ja" || lang == "zh") return -1;
            var m = Metrics();
            return m == null ? -1 : m.Width(s, Em(fontSize));
        }

        /// <summary>Переносы Chrome для текста s в ширину w кеглем надписи (для text-wrap: balance в Ui.Balance).</summary>
        public string WebAt(string s, float w) => WebAt(s, w, fontSize, out _);

        TextGenerationSettings Settings(float w, int px)
        {
            var set = GetGenerationSettings(new Vector2(w, 0));
            set.fontSize = px;
            set.resizeTextForBestFit = false;
            return set;
        }

        /// <summary>Надпись, которую Unity целиком ставит в одну строку (рамка по ширине самого текста: ContentSizeFitter,
        /// раскладка), не рвётся, даже если по ширинам Chrome она на долю точки шире.</summary>
        bool UnityOneLine(string s, float w, int px)
        {
            var set = Settings(0, px);
            return cachedTextGeneratorForLayout.GetPreferredWidth(s, set) / pixelsPerUnit <= w + 0.5f;
        }

        float HeightOf(string web, float w, int px)
        {
            var set = Settings(w, px);
            set.horizontalOverflow = HorizontalWrapMode.Overflow;
            return cachedTextGeneratorForLayout.GetPreferredHeight(web, set) / pixelsPerUnit;
        }

        /// <summary>Что показать в рамке box вместо своего переноса Unity (и каким кеглем px), или null.
        /// С подбором кегля (Ui.Fit) кегль уменьшается, пока строки Chrome не встанут в высоту рамки, а самая длинная
        /// строка — в ширину (как делал подбор Unity, только по ширинам Chrome).</summary>
        string WebText(Vector2 box, bool useHeight, out int px)
        {
            px = fontSize;
            if (webOff) return null;
            var s = m_Text;
            var wrap = horizontalOverflow == HorizontalWrapMode.Wrap;
            var fit = resizeTextForBestFit && useHeight;
            if (cOn && (box.x == cBox.x || !wrap) && (!fit || box.y == cBox.y) && fit == cFit && wrap == cWrap && fontSize == cSize
                && resizeTextMinSize == cMin && resizeTextMaxSize == cMax && resizeTextForBestFit == cBest && font == cFont && supportRichText == cRich
                && string.Equals(s, cSrc, StringComparison.Ordinal))
            { px = cPx; return cOut; }
            string r = null;
            var w = box.x;
            // надпись в одну строку (OneLine): строки не режутся, только буквы встают на места Chrome
            if (!wrap) r = resizeTextForBestFit || WebAt(s, 1e6f, px, out _) == null ? null : s;
            else if (!fit) r = WebAt(s, w, px, out _);
            else
            {
                var max = Mathf.Max(1, resizeTextMaxSize);
                var min = Mathf.Clamp(resizeTextMinSize, 1, max);
                for (var fs = max; fs >= min; fs--)
                {
                    var t = WebAt(s, w, fs, out var widest);
                    if (t == null) { r = null; break; }
                    r = t; px = fs;
                    if (widest <= w * 1.0015f + 0.5f && HeightOf(t, w, fs) <= box.y + 0.5f) break;
                }
            }
            // Unity ставит надпись в одну строку целиком: так и остаётся (без переноса), буквы — на местах Chrome
            if (wrap && r != null && Count(r) > Count(s) && UnityOneLine(s, w, px)) r = s;
            if (r == null) px = fontSize;
            cOn = true; cSrc = s; cBox = box; cFit = fit; cWrap = wrap; cBest = resizeTextForBestFit; cSize = fontSize; cMin = resizeTextMinSize; cMax = resizeTextMaxSize;
            cFont = font; cRich = supportRichText; cOut = r; cPx = px;
            return r;
        }

        /// <summary>Как показана надпись в последний раз: null — строки резал Unity; «web» — переносы Chrome;
        /// «web moved» — и буквы на местах Chrome; «noquad N/M» — число букв на экране не сошлось с текстом (буквы не сдвинуты).</summary>
        public string WebState { get; private set; }

        /// <summary>Края видимых букв после Place (в координатах надписи): для проверки обхода, у генератора Unity
        /// остаются места букв до сдвига.</summary>
        public Rect WebBounds { get; private set; }

        static float[] centres = new float[128];

        /// <summary>Каждая буква встаёт туда, где её рисует Chrome: Unity округляет ширину буквы до целой точки в кегле
        /// экрана, и строка на CI выходила на 1–3,5% шире веб-версии (на телефоне меньше). Строка выравнивается
        /// по рамке по своей ширине в Chrome (строка шире рамки — от левого края, как в CSS). Сдвиг округляется до точки
        /// экрана, чтобы буквы оставались чёткими.</summary>
        void Place(VertexHelper vh, string web, int px)
        {
            WebState = "web";
            var m = Metrics();
            var n = vh.currentVertCount;
            if (m == null || n == 0 || (n & 3) != 0) return;
            var s = supportRichText && web.IndexOf('<') >= 0 ? Tags.Replace(web, "") : web;
            // у каких знаков Unity есть четырёхугольник: у видимых букв; может быть, и у неразрывного пробела или у всех пробелов
            int vis = 0, nb = 0, sp = 0;
            foreach (var c in s)
                if (c == Typo.NB) nb++;
                else if (c == '\n') { }
                else if (char.IsWhiteSpace(c)) sp++;
                else vis++;
            var quads = n >> 2;
            bool nbQuad = false, spQuad = false;
            if (quads == vis) { }
            else if (quads == vis + nb) nbQuad = true;
            else if (quads == vis + nb + sp) nbQuad = spQuad = true;
            else { WebState = "noquad " + quads + "/" + vis + "+" + nb + "+" + sp; return; }
            var r = rectTransform.rect;
            var align = (int)alignment % 3;
            var ppu = pixelsPerUnit;
            // дробный кегль веба (CssPx): буква, нарисованная целым кеглем, растягивается до него от своей середины
            var k = Em(px) / px;
            var scale = Mathf.Abs(k - 1) > 0.001f;
            var v = new UIVertex();
            var q = 0;
            for (var start = 0; start <= s.Length;)
            {
                var end = s.IndexOf('\n', start);
                if (end < 0) end = s.Length;
                if (centres.Length < end - start) centres = new float[Mathf.NextPowerOfTwo(end - start)];
                var w = m.Centres(s, start, end, Em(px), centres);
                if (w < 0) return;
                var trim = end;
                while (trim > start && s[trim - 1] == ' ') trim--;
                var wt = trim < end ? m.Width(s, start, trim, Em(px)) : w;
                var x0 = align == 0 || wt > r.width ? r.xMin : align == 1 ? r.center.x - wt / 2 : r.xMax - wt;
                for (var i = start; i < end && q < quads; i++)
                {
                    var c = s[i];
                    if (c == Typo.NB ? !nbQuad : char.IsWhiteSpace(c) && !spQuad) continue;
                    var cx = centres[i - start];
                    if (!float.IsNaN(cx))
                    {
                        float lo = float.MaxValue, hi = float.MinValue, bot = float.MaxValue, top = float.MinValue;
                        for (var j = 0; j < 4; j++)
                        {
                            vh.PopulateUIVertex(ref v, q * 4 + j);
                            lo = Mathf.Min(lo, v.position.x);
                            hi = Mathf.Max(hi, v.position.x);
                            bot = Mathf.Min(bot, v.position.y);
                            top = Mathf.Max(top, v.position.y);
                        }
                        var mid = (lo + hi) / 2;
                        var dx = Mathf.Round((x0 + cx - mid) * ppu) / ppu;
                        if (dx != 0 || scale)
                        {
                            var midY = (bot + top) / 2;
                            for (var j = 0; j < 4; j++)
                            {
                                vh.PopulateUIVertex(ref v, q * 4 + j);
                                if (scale)
                                {
                                    v.position.x = mid + (v.position.x - mid) * k;
                                    v.position.y = midY + (v.position.y - midY) * k;
                                }
                                v.position.x += dx;
                                vh.SetUIVertex(v, q * 4 + j);
                            }
                        }
                    }
                    q++;
                }
                start = end + 1;
            }
            float x0b = float.MaxValue, y0b = float.MaxValue, x1b = float.MinValue, y1b = float.MinValue;
            for (var i = 0; i < n; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                if (v.color.a == 0) continue;
                x0b = Mathf.Min(x0b, v.position.x); x1b = Mathf.Max(x1b, v.position.x);
                y0b = Mathf.Min(y0b, v.position.y); y1b = Mathf.Max(y1b, v.position.y);
            }
            WebBounds = x0b <= x1b ? Rect.MinMaxRect(x0b, y0b, x1b, y1b) : Rect.zero;
            WebState = "web moved";
        }

        static readonly Regex Tags = new Regex("<[^>]*>", RegexOptions.CultureInvariant);

        static int Count(string s)
        {
            var n = 1;
            foreach (var c in s) if (c == '\n') n++;
            return n;
        }

        bool CanWeb => FontDataField != null && font;

        /// <summary>Сколько строк займёт текст в ширину w (кеглем надписи): по переносам Chrome, если они действуют, иначе по Unity.</summary>
        public int WebLines(float w)
        {
            var web = CanWeb ? WebText(new Vector2(w, 0), false, out _) : null;
            if (web != null) return Count(web);
            var g = cachedTextGeneratorForLayout;
            g.Populate(m_Text, GetGenerationSettings(new Vector2(w, 4000)));
            return Mathf.Max(1, g.lineCount);
        }

        /// <summary>Высота текста в ширину w (preferredHeight при такой ширине) с теми же переносами, что на экране.</summary>
        public float WebHeight(float w)
        {
            var px = 0;
            var web = CanWeb ? WebText(new Vector2(w, 0), false, out px) : null;
            if (web != null) return HeightOf(web, w, px);
            return cachedTextGeneratorForLayout.GetPreferredHeight(m_Text, GetGenerationSettings(new Vector2(w, 0))) / pixelsPerUnit;
        }

        protected override void OnPopulateMesh(VertexHelper toFill)
        {
            var fd = CanWeb ? FontDataField.GetValue(this) as FontData : null;
            var px = 0;
            var web = fd != null ? WebText(rectTransform.rect.size, true, out px) : null;
            if (web == null) { WebState = null; base.OnPopulateMesh(toFill); return; }
            // строки уже разрезаны (и кегль подобран): Unity не должен резать их ещё раз по своим ширинам
            var keep = m_Text;
            var keepSize = fd.fontSize;
            var keepFit = fd.bestFit;
            var keepWrap = fd.horizontalOverflow;
            fd.horizontalOverflow = HorizontalWrapMode.Overflow;
            fd.fontSize = px;
            fd.bestFit = false;
            m_Text = web;
            try { base.OnPopulateMesh(toFill); }
            finally
            {
                m_Text = keep;
                fd.horizontalOverflow = keepWrap;
                fd.fontSize = keepSize;
                fd.bestFit = keepFit;
            }
            Place(toFill, web, px);
        }

        public override float preferredHeight => WebHeight(GetPixelAdjustedRect().size.x);

        string cW;
        float cWv;
        int cWSize;
        Font cWFont;
        bool cWRich;

        /// <summary>Ширина без переносов (max-content) как в Chrome: самая длинная строка между «\n» по ширинам веба.
        /// Буквы и так встают по Chrome, а рамки по ширине текста (кнопки, плашки, облачка) на CI выходили на 1–3,5%
        /// шире веба, и решения «влезает ли» шли по ширинам Unity.</summary>
        public override float preferredWidth
        {
            get
            {
                var s = m_Text;
                if (s != null && ReferenceEquals(s, cW) && fontSize == cWSize && font == cWFont && supportRichText == cWRich) return cWv;
                var w = WebMaxWidth(s);
                if (w < 0) return base.preferredWidth;
                cW = s; cWv = w; cWSize = fontSize; cWFont = font; cWRich = supportRichText;
                return w;
            }
        }

        float WebMaxWidth(string s)
        {
            if (webOff || !CanWeb || string.IsNullOrEmpty(s)) return -1;
            var lang = Loc.Lang;
            if (lang == "ja" || lang == "zh") return -1;
            if (s.IndexOf('<') >= 0)
            {
                if (!supportRichText || s.IndexOf("<size", StringComparison.OrdinalIgnoreCase) >= 0) return -1;
                s = Tags.Replace(s, "");
            }
            var m = Metrics();
            if (m == null) return -1;
            var px = Em(fontSize);
            var max = 0f;
            for (var start = 0; start <= s.Length;)
            {
                var end = s.IndexOf('\n', start);
                if (end < 0) end = s.Length;
                var trim = end;
                while (trim > start && (s[trim - 1] == ' ' || s[trim - 1] == Typo.NB)) trim--;
                if (trim > start)
                {
                    var w = m.Width(s, start, trim, px);
                    if (w < 0) return -1;
                    max = Mathf.Max(max, w);
                }
                start = end + 1;
            }
            return max;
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
