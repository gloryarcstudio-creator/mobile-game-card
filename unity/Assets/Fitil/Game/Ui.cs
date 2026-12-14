// Вёрстка кодом: маленькие помощники для uGUI. Размеры в логических точках веб-версии
// (экран 400 точек в ширину, как в css/style.css), CanvasScaler сам переводит их в пиксели телефона.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public static class Ui
    {
        // Шрифты веб-версии (Google Fonts, лицензия OFL — файлы рядом): Neucha для текста, Kurale для заголовков и чисел.
        // В Neucha нет знаков −, × и ≤: Unity берёт их из системного шрифта.
        static Font body, title;
        public static Font Font => body ? body : (body = Resources.Load<Font>("Fonts/Neucha") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        public static Font TitleFont => title ? title : (title = Resources.Load<Font>("Fonts/Kurale") ?? Font);

        public static readonly Color Gold = new Color32(0xF2, 0xD2, 0x8A, 0xFF);
        public static readonly Color GoldHi = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        public static readonly Color Night = new Color32(0x14, 0x17, 0x2A, 0xFF);
        public static readonly Color Ink = new Color32(0x1C, 0x14, 0x10, 0xFF);
        /// <summary>--ink веб-версии (#17121f): тени надписей text-shadow 0 Npx 0 var(--ink).</summary>
        public static readonly Color WebInk = new Color32(0x17, 0x12, 0x1F, 0xFF);
        public static readonly Color Paper = new Color32(0xF1, 0xEA, 0xD8, 0xFF);
        public static readonly Color Red = new Color32(0xE0, 0x4A, 0x3E, 0xFF);
        public static readonly Color Blue = new Color32(0x9F, 0xC3, 0xFF, 0xFF);
        public static readonly Color Green = new Color32(0x8D, 0xFF, 0x9A, 0xFF);
        public static readonly Color Orange = new Color32(0xFF, 0xB0, 0x80, 0xFF);
        public static readonly Color Violet = new Color32(0xD6, 0xB0, 0xFF, 0xFF);

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Растянуть на всего родителя.</summary>
        public static RectTransform Fill(this RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>Положить по якорю (0..1) с размером в точках.</summary>
        public static RectTransform At(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Положить как в вёрстке веб-версии: левый верхний угол (x, y) и размер в точках,
        /// считая от верхнего края (anchorY = 1) или от нижнего (anchorY = 0, y — от низа экрана 860).</summary>
        public static RectTransform Box(this RectTransform rt, float x, float y, float w, float h, float anchorY = 1)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, anchorY);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = anchorY >= 1 ? new Vector2(x, -y) : new Vector2(x, 860 - y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Положить в долях родителя (как left/top/width/height в процентах).</summary>
        public static RectTransform Frac(this RectTransform rt, float l, float t, float w, float h)
        {
            rt.anchorMin = new Vector2(l, 1 - t - h);
            rt.anchorMax = new Vector2(l + w, 1 - t);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Img(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = Node(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image Img(string name, Transform parent, string art) => Img(name, parent, Art(art), Color.white);

        public static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool titleFont = false)
        {
            // GText склеивает пробелы, как веб-версия: короткий предлог не висит в конце строки, число не отрывается от слова
            var t = Node(name, parent).gameObject.AddComponent<GText>();
            t.font = titleFont ? TitleFont : Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            // японский и китайский: строки режет SolidFit (знак препинания не начинает строку)
            if (Fitil.Core.Loc.Lang == "ja" || Fitil.Core.Loc.Lang == "zh") t.gameObject.AddComponent<SolidFit>();
            return t;
        }

        /// <summary>Текст сам уменьшается, чтобы влезть в рамку (как ступени long/xlong в веб-версии).</summary>
        static readonly Dictionary<(Sprite, int), Sprite> grays = new Dictionary<(Sprite, int), Sprite>();

        /// <summary>Серая копия картинки (CSS filter: grayscale(amount)); считается один раз и хранится.</summary>
        public static Sprite Gray(Sprite src, float amount = 1)
        {
            if (!src || amount <= 0) return src;
            var key = (src, Mathf.RoundToInt(amount * 100));
            if (grays.TryGetValue(key, out var g) && g) return g;
            try { g = MakeGray(src, amount); } catch (System.Exception) { g = src; }
            grays[key] = g;
            return g;
        }

        static readonly Dictionary<(Sprite, int, int), Sprite> brights = new Dictionary<(Sprite, int, int), Sprite>();

        /// <summary>Светлая копия картинки (CSS filter: brightness(k) saturate(sat)); считается один раз и хранится.
        /// Цвет Image умеет только темнить, поэтому яркость больше 1 — отдельной картинкой.</summary>
        public static Sprite Bright(Sprite src, float k, float sat = 1)
        {
            if (!src) return src;
            var key = (src, Mathf.RoundToInt(k * 100), Mathf.RoundToInt(sat * 100));
            if (brights.TryGetValue(key, out var g) && g) return g;
            try
            {
                g = Recolor(src, c =>
                {
                    float r = c.r * k, gg = c.g * k, b = c.b * k;
                    // saturate(s): матрица CSS Filter Effects (0.2126, 0.7152, 0.0722), после яркости, как в цепочке filter
                    var y = 0.2126f * r + 0.7152f * gg + 0.0722f * b;
                    r = y + (r - y) * sat; gg = y + (gg - y) * sat; b = y + (b - y) * sat;
                    return new Color32((byte)Mathf.Clamp(r, 0, 255), (byte)Mathf.Clamp(gg, 0, 255), (byte)Mathf.Clamp(b, 0, 255), c.a);
                });
            }
            catch (System.Exception) { g = src; }
            brights[key] = g;
            return g;
        }

        static readonly Dictionary<(Sprite, int, int), Sprite> glows = new Dictionary<(Sprite, int, int), Sprite>();

        /// <summary>Свечение по контуру картинки, как CSS filter: drop-shadow(0 0 blur color): альфа картинки, размытая
        /// по Гауссу с σ = blur (у drop-shadow, в отличие от box-shadow, длина — само σ: замерено в Chrome), белым цветом; цвет и силу даёт Image.color. blur — в долях ширины
        /// места картинки (2 px у значка 26 → 2 / 26). Картинка шире исходной на pad с каждой стороны (в долях ширины):
        /// её ставят под исходную с такими же полями. Считается один раз в 64 точки по ширине и хранится.</summary>
        public static Sprite DropGlow(Sprite src, float blur, out float pad)
        {
            const int n = 64;
            var g = AlphaGlow(src, n, blur * n, false, out var p);
            pad = (float)p / n;
            return g;
        }

        /// <summary>Значок настроек (.sicons span.pic svg, .srow .sico svg.icon): filter brightness(1.12)
        /// drop-shadow(0 2px 2px rgba(0, 0, 0, .55)) drop-shadow(0 0 4px rgba(255, 214, 140, .35)) — светлее, с тенью на 2 ниже
        /// и тёплым ореолом. size — сторона нарисованного значка (картинка квадратная, preserveAspect).
        /// Тень и ореол — соседи под значком с той же рамкой, увеличенные на поля размытой копии.</summary>
        public static void IconLift(Image pic, float size)
        {
            var src = pic ? pic.sprite : null;
            if (!src) return;
            pic.sprite = Bright(src, 1.12f);
            var at = pic.transform.GetSiblingIndex();
            void Under(string name, float sigma, Color c, float dy)
            {
                var g = DropGlow(src, sigma / size, out var pad);
                if (!g) return;
                var img = Img(name, pic.transform.parent, g, c);
                img.raycastTarget = false;
                img.preserveAspect = true;
                var r = img.rectTransform;
                var pr = pic.rectTransform;
                r.anchorMin = pr.anchorMin; r.anchorMax = pr.anchorMax; r.pivot = pr.pivot;
                r.offsetMin = pr.offsetMin; r.offsetMax = pr.offsetMax;
                r.anchoredPosition = pr.anchoredPosition + new Vector2(0, dy);
                r.localScale = Vector3.one * (1 + 2 * pad);
                var le = img.gameObject.AddComponent<LayoutElement>();
                le.ignoreLayout = true;
                img.transform.SetSiblingIndex(at);
            }
            // снизу вверх: тёплый ореол (второй drop-shadow ложится под всё, что было), тёмная тень, сам значок
            Under("lift glow", 4f, new Color32(255, 214, 140, 89), 0);
            Under("lift shadow", 2f, new Color32(0, 0, 0, 140), -2);
        }

        /// <summary>То же свечение для картинки, которую рисуют срезами (Image.Type.Sliced, рамка-border-image): sigma — в точках
        /// исходной картинки, считается в down раз мельче. Срезы свечения = срезы исходной / down + поля, поэтому оно повторяет
        /// контур растянутой рамки (арку сверху у таблички карты), а не прямоугольник. pad — поля в точках исходной картинки:
        /// свечение ставят под рамку с pixelsPerUnitMultiplier рамки / down и полями pad.</summary>
        public static Sprite DropGlowSliced(Sprite src, float sigma, int down, out float pad)
        {
            pad = 0;
            if (!src) return null;
            var g = AlphaGlow(src, Mathf.Max(1, Mathf.RoundToInt(src.textureRect.width / down)), sigma / down, true, out var p);
            pad = p * down;
            return g;
        }

        static Material dimMat;
        static bool dimTried;

        /// <summary>Материал серости (шейдер Fitil/UIDim: grayscale(.6) brightness(.75) по точкам). null, если шейдер не загрузился.</summary>
        public static Material DimMat
        {
            get
            {
                if (dimTried) return dimMat;
                dimTried = true;
                var sh = Resources.Load<Shader>("Shaders/UIDim");
                if (sh && sh.isSupported) dimMat = new Material(sh);
                return dimMat;
            }
        }

        static Material addMat;
        static bool addTried;

        /// <summary>Материал сложения (шейдер Fitil/UIAdd): картинка прибавляется к тому, что под ней. Копия с прозрачностью k
        /// поверх самой себя даёт CSS brightness(1 + k). null, если шейдер не загрузился.</summary>
        public static Material AddMat
        {
            get
            {
                if (addTried) return addMat;
                addTried = true;
                var sh = Resources.Load<Shader>("Shaders/UIAdd");
                if (sh && sh.isSupported) addMat = new Material(sh);
                return addMat;
            }
        }

        /// <summary>CSS filter: brightness(1 + k) на целой ветке: у каждой картинки копия сложением поверх (прозрачность — её
        /// доля k), цвет надписей умножается. Возвращает, как выставить силу от 0 до 1 (0 — как было).</summary>
        public static System.Action<float> Brighten(RectTransform root, float k)
        {
            var adds = new List<(Image img, float a)>();
            var texts = new List<(Text t, Color c)>();
            var mat = AddMat;
            if (mat)
                foreach (var src in root.GetComponentsInChildren<Image>(true))
                {
                    if (!src.enabled || src.material == mat) continue;
                    var add = Img(src.name + " +", src.transform, src.sprite, src.color);
                    add.material = mat;
                    add.raycastTarget = false;
                    add.type = src.type;
                    add.fillCenter = src.fillCenter;
                    add.preserveAspect = src.preserveAspect;
                    add.pixelsPerUnitMultiplier = src.pixelsPerUnitMultiplier;
                    add.rectTransform.Fill();
                    add.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    adds.Add((add, src.color.a * k));
                }
            foreach (var t in root.GetComponentsInChildren<Text>(true)) texts.Add((t, t.color));
            return w =>
            {
                foreach (var (img, a) in adds)
                    if (img) { var c = img.color; c.a = a * w; img.color = c; img.enabled = w > 0.004f; }
                foreach (var (t, c) in texts)
                    if (t) t.color = new Color(Mathf.Min(1, c.r * (1 + k * w)), Mathf.Min(1, c.g * (1 + k * w)), Mathf.Min(1, c.b * (1 + k * w)), c.a);
            };
        }

        static Sprite AlphaGlow(Sprite src, int n, float sigma, bool sliced, out int p)
        {
            p = Mathf.CeilToInt(sigma * 3);
            if (!src) return null;
            var key = (src, n, Mathf.RoundToInt(sigma * 100));
            if (glows.TryGetValue(key, out var g) && g) return g;
            try
            {
                var r = src.textureRect;
                float tw = src.texture.width, th = src.texture.height;
                int w = n, h = Mathf.Max(1, Mathf.RoundToInt(n * r.height / r.width));
                var rtex = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(src.texture, rtex, new Vector2(r.width / tw, r.height / th), new Vector2(r.x / tw, r.y / th));
                var prev = RenderTexture.active;
                RenderTexture.active = rtex;
                var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rtex);
                var a0 = read.GetPixels32();
                UnityEngine.Object.Destroy(read);
                int W = w + 2 * p, H = h + 2 * p;
                var a = new float[W * H];
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++) a[(y + p) * W + x + p] = a0[y * w + x].a / 255f;
                var k = new float[2 * p + 1];
                var sum = 0f;
                for (var i = -p; i <= p; i++) sum += k[i + p] = Mathf.Exp(-i * i / (2 * sigma * sigma));
                for (var i = 0; i < k.Length; i++) k[i] /= sum;
                var row = new float[W * H];
                for (var y = 0; y < H; y++)
                    for (var x = 0; x < W; x++)
                    {
                        var v = 0f;
                        for (var i = Mathf.Max(-p, -x); i <= p && x + i < W; i++) v += a[y * W + x + i] * k[i + p];
                        row[y * W + x] = v;
                    }
                var px = new Color32[W * H];
                for (var y = 0; y < H; y++)
                    for (var x = 0; x < W; x++)
                    {
                        var v = 0f;
                        for (var i = Mathf.Max(-p, -y); i <= p && y + i < H; i++) v += row[(y + i) * W + x] * k[i + p];
                        px[y * W + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255), 0, 255));
                    }
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                tex.SetPixels32(px);
                tex.Apply(true);
                var border = sliced ? src.border * ((float)w / r.width) + new Vector4(p, p, p, p) : Vector4.zero;
                g = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            }
            catch (Exception) { g = null; }
            glows[key] = g;
            return g;
        }

        static readonly Dictionary<(Sprite, string), Sprite> filtered = new Dictionary<(Sprite, string), Sprite>();

        /// <summary>Копия картинки с цепочкой CSS filter: «brightness 1.5 sepia .6 saturate 2.4 hue -35» (hue — hue-rotate в градусах).
        /// Матрицы из Filter Effects, каждый шаг обрезается в 0..1, как у фильтров в браузере; считается один раз и хранится.</summary>
        public static Sprite Filter(Sprite src, string chain)
        {
            if (!src || string.IsNullOrEmpty(chain)) return src;
            var key = (src, chain);
            if (filtered.TryGetValue(key, out var g) && g) return g;
            var parts = chain.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var steps = new List<float[]>();
            for (var i = 0; i + 1 < parts.Length; i += 2)
            {
                var v = float.Parse(parts[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                steps.Add(FilterMatrix(parts[i], v));
            }
            try
            {
                g = Recolor(src, c =>
                {
                    float r = c.r / 255f, gg = c.g / 255f, b = c.b / 255f;
                    foreach (var m in steps)
                    {
                        float nr = m[0] * r + m[1] * gg + m[2] * b, ng = m[3] * r + m[4] * gg + m[5] * b, nb = m[6] * r + m[7] * gg + m[8] * b;
                        r = Mathf.Clamp01(nr); gg = Mathf.Clamp01(ng); b = Mathf.Clamp01(nb);
                    }
                    return new Color32((byte)Mathf.RoundToInt(r * 255), (byte)Mathf.RoundToInt(gg * 255), (byte)Mathf.RoundToInt(b * 255), c.a);
                });
            }
            catch (Exception) { g = src; }
            filtered[key] = g;
            return g;
        }

        static float[] FilterMatrix(string fn, float v)
        {
            switch (fn)
            {
                case "brightness": return new[] { v, 0, 0, 0, v, 0, 0, 0, v };
                case "sepia":
                {
                    var k = 1 - Mathf.Clamp01(v);
                    return new[]
                    {
                        0.393f + 0.607f * k, 0.769f - 0.769f * k, 0.189f - 0.189f * k,
                        0.349f - 0.349f * k, 0.686f + 0.314f * k, 0.168f - 0.168f * k,
                        0.272f - 0.272f * k, 0.534f - 0.534f * k, 0.131f + 0.869f * k,
                    };
                }
                case "saturate":
                    return new[]
                    {
                        0.213f + 0.787f * v, 0.715f - 0.715f * v, 0.072f - 0.072f * v,
                        0.213f - 0.213f * v, 0.715f + 0.285f * v, 0.072f - 0.072f * v,
                        0.213f - 0.213f * v, 0.715f - 0.715f * v, 0.072f + 0.928f * v,
                    };
                case "hue":
                {
                    float cs = Mathf.Cos(v * Mathf.Deg2Rad), sn = Mathf.Sin(v * Mathf.Deg2Rad);
                    return new[]
                    {
                        0.213f + cs * 0.787f - sn * 0.213f, 0.715f - cs * 0.715f - sn * 0.715f, 0.072f - cs * 0.072f + sn * 0.928f,
                        0.213f - cs * 0.213f + sn * 0.143f, 0.715f + cs * 0.285f + sn * 0.140f, 0.072f - cs * 0.072f - sn * 0.283f,
                        0.213f - cs * 0.213f - sn * 0.787f, 0.715f - cs * 0.715f + sn * 0.715f, 0.072f + cs * 0.928f + sn * 0.072f,
                    };
                }
                default: return new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 };
            }
        }

        static Sprite MakeGray(Sprite src, float amount) => Recolor(src, c =>
        {
            var y = (byte)((c.r * 54 + c.g * 183 + c.b * 19) >> 8);
            return new Color32((byte)(c.r + (y - c.r) * amount), (byte)(c.g + (y - c.g) * amount), (byte)(c.b + (y - c.b) * amount), c.a);
        });

        static Sprite Recolor(Sprite src, System.Func<Color32, Color32> f)
        {
            var r = src.textureRect;
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            var rtex = RenderTexture.GetTemporary(src.texture.width, src.texture.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src.texture, rtex);
            var prev = RenderTexture.active;
            RenderTexture.active = rtex;
            // копия с мип-уровнями, если они есть у исходника (TextureImport): иначе серый или яркий значок рябил бы мельче исходного
            var mips = src.texture.mipmapCount > 1;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mips) { wrapMode = TextureWrapMode.Clamp, filterMode = src.texture.filterMode };
            tex.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rtex);
            var px = tex.GetPixels32();
            for (var i = 0; i < px.Length; i++) px[i] = f(px[i]);
            tex.SetPixels32(px);
            tex.Apply(mips);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), src.pixelsPerUnit);
        }

        const string Vowels = "aeiouyäöüàáâãåæèéêëìíîïòóôõøùúûýœąęаеёиоуыэюяіїє";

        static bool Vowel(char c) => Vowels.IndexOf(char.ToLowerInvariant(c)) >= 0;

        /// <summary>Слово, которое не входит в строку шириной width, переносится с дефисом, как hyphens: auto в веб-версии
        /// («Messingglöck-chen»), а не ужимает кегль всей надписи. Место переноса — перед последним согласным перед гласной
        /// (ch, ck, sch, sh, th, ph не делятся), из подходящих берётся самое правое, чтобы первая строка была полной.</summary>
        public static Text Hyphenate(this Text t, float width)
        {
            var lang = Fitil.Core.Loc.Lang;
            if (lang == "ja" || lang == "zh" || string.IsNullOrEmpty(t.text) || t.supportRichText && t.text.IndexOf('<') >= 0) return t;
            var gs = t.GetGenerationSettings(Vector2.zero);
            float W(string x)
            {
                var c = t is GText g ? g.WebWidth(x) : -1;   // ширина Chrome (кеглем Css), как в вебе
                return c >= 0 ? c : t.cachedTextGeneratorForLayout.GetPreferredWidth(x, gs) / t.pixelsPerUnit;
            }
            var words = t.text.Split(' ');
            var changed = false;
            for (var i = 0; i < words.Length; i++)
            {
                var w = words[i];
                if (w.Length < 7 || w.IndexOf('\n') >= 0 || W(w) <= width) continue;
                var best = -1;
                for (var k = 3; k <= w.Length - 3; k++)
                {
                    if (!char.IsLetter(w[k - 1]) || !char.IsLetter(w[k]) || Vowel(w[k]) || !Vowel(w[k + 1])) continue;
                    var at = k;
                    var pair = char.ToLowerInvariant(w[k - 1]).ToString() + char.ToLowerInvariant(w[k]);
                    if (pair == "ch" || pair == "ck" || pair == "sh" || pair == "th" || pair == "ph") at = k - 1;
                    if (at >= 3 && char.ToLowerInvariant(w[at - 1]) == 's' && char.ToLowerInvariant(w[at]) == 'c' && at + 1 < w.Length && char.ToLowerInvariant(w[at + 1]) == 'h') at--;
                    if (at < 3 || at > w.Length - 3) continue;
                    if (W(w.Substring(0, at) + "-") > width) break;
                    best = at;
                }
                if (best < 0) continue;
                words[i] = w.Substring(0, best) + "-\n" + w.Substring(best);
                changed = true;
            }
            if (changed) t.text = string.Join(" ", words).Replace("\n ", "\n");
            return t;
        }

        /// <summary>Надпись в одну строку: не переносится и не обрезается по рамке (SolidFit японского и китайского её не трогает).</summary>
        public static Text OneLine(this Text t)
        {
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Дробный font-size веб-версии (13.5px): буквы рисуются целым кеглем (прежним, если он ближе точки,
        /// иначе ближайшим) и растягиваются до px, строки, ширины и шаг строк (LineHeight, Lines) считаются по px.
        /// Вызывать до LineHeight и Lines.</summary>
        public static Text Css(this Text t, float px)
        {
            if (Mathf.Abs(t.fontSize - px) >= 1f) t.fontSize = Mathf.Max(1, Mathf.RoundToInt(px));
            if (t is GText g) g.CssPx = Mathf.Abs(px - t.fontSize) < 0.001f ? 0 : px;
            return t;
        }

        /// <summary>Кегль надписи в точках веба: дробный из Css, если он есть, иначе fontSize.</summary>
        public static float EmPx(this Text t) => t is GText g ? g.EmPx : t.fontSize;

        /// <summary>Высота строки как line-height в CSS (в долях кегля): у шрифтов своя высота строки больше, строки расходились.</summary>
        public static Text LineHeight(this Text t, float css)
        {
            var f = t.font;
            if (f && f.lineHeight > 0 && f.fontSize > 0 && t.fontSize > 0)
                t.lineSpacing = Mathf.Clamp(css * t.EmPx() / t.fontSize * f.fontSize / f.lineHeight, 0.5f, 1.3f);
            return t;
        }

        /// <summary>Строки как в веб-версии: шаг line-height (lh × кегль), рамка ровно на эти строки шириной width,
        /// текст по её середине (у шрифта Unity свой межстрочный зазор, и без этого абзацы шли то теснее, то шире).
        /// Возвращает высоту рамки.</summary>
        public static float Lines(this Text t, float lh, float width)
        {
            t.LineHeight(lh);
            var h = t.LinesAt(width) * t.EmPx() * lh;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var a = (int)t.alignment % 3;   // 0 слева, 1 по центру, 2 справа
            t.alignment = a == 0 ? TextAnchor.MiddleLeft : a == 1 ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            t.Pref(width, h);
            return h;
        }

        /// <summary>Сколько строк займёт надпись в ширину w: у GText по переносам Chrome (как она и покажется), иначе по Unity.</summary>
        public static int LinesAt(this Text t, float w)
        {
            if (t is GText g) return g.WebLines(w);
            var gen = t.cachedTextGeneratorForLayout;
            gen.Populate(t.text, t.GetGenerationSettings(new Vector2(w, 4000)));
            return Mathf.Max(1, gen.lineCount);
        }

        /// <summary>Высота надписи в ширину w с теми переносами, которые будут на экране.</summary>
        public static float HeightAt(this Text t, float w) => t is GText g ? g.WebHeight(w)
            : t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, t.GetGenerationSettings(new Vector2(w, 0))) / t.pixelsPerUnit;

        /// <summary>text-wrap: balance из веб-версии: если текст в ширину width ложится в несколько строк, строки делаются
        /// примерно равными (самая узкая ширина, при которой строк столько же), переносы ставятся явно. Только для
        /// простого текста с пробелами: без тегов, без своих переносов (японский и китайский переносит SolidFit).</summary>
        public static Text Balance(this Text t, float width)
        {
            var s = t.text;
            if (string.IsNullOrEmpty(s) || s.IndexOf(' ') < 0 || s.IndexOf('<') >= 0 || s.IndexOf('\n') >= 0 || s.IndexOf('\u00AD') >= 0) return t;
            // переносы Chrome (GText.WebAt), если надпись режется по ним: та же ширина, что и на экране
            var gt = t as GText;
            if (gt != null && t.horizontalOverflow == HorizontalWrapMode.Wrap && !t.resizeTextForBestFit && gt.WebAt(s, width) != null)
            {
                int WebCount(float w) { var r = gt.WebAt(s, w); return r == null ? int.MaxValue : r.Split('\n').Length; }
                var wn = WebCount(width);
                if (wn < 2) return t;
                float wlo = 1, whi = width;
                for (var i = 0; i < 14; i++) { var mid = (wlo + whi) / 2; if (WebCount(mid) > wn) wlo = mid; else whi = mid; }
                var best = gt.WebAt(s, whi);
                if (best != null && best.Split('\n').Length == wn) t.text = best;
                return t;
            }
            var g = new TextGenerator();
            int Count(float w) { g.Populate(s, t.GetGenerationSettings(new Vector2(w, 4000))); return g.lineCount; }
            var n = Count(width);
            if (n < 2) return t;
            float lo = 1, hi = width;
            for (var i = 0; i < 14; i++) { var mid = (lo + hi) / 2; if (Count(mid) > n) lo = mid; else hi = mid; }
            if (Count(hi + 0.5f) != n) return t;
            var starts = new List<int>();
            foreach (var l in g.lines) starts.Add(l.startCharIdx);
            var parts = new List<string>();
            for (var i = 0; i < starts.Count; i++)
            {
                var a = starts[i]; var b = i + 1 < starts.Count ? starts[i + 1] : s.Length;
                if (a < 0 || b > s.Length || b <= a) return t;
                // перенос должен прийтись на пробел или дефис, иначе номера знаков не совпали с текстом: оставить как есть
                if (b < s.Length && s[b - 1] != ' ' && s[b - 1] != '-' && s[b] != ' ') return t;
                parts.Add(s.Substring(a, b - a).Trim());
            }
            t.text = string.Join("\n", parts);
            return t;
        }

        /// <summary>Тень под ногами (#app.painted-bg :is(.enemy, .talk-art, .shopkeeper, .chest)::before): овал по низу рамки фигуры,
        /// по середине, шириной wFrac её ширины, высотой h, нижний край на bottom от низа рамки; радиальный переход
        /// closest-side rgba(8, 10, 22): .8 в середине, .45 на половине, к краю ноль. Встаёт первым ребёнком, под картинкой.</summary>
        public static Image GroundShade(RectTransform box, float wFrac = 0.56f, float h = 28, float bottom = -13, float alpha = 1)
        {
            var sp = Glow.Radial("groundshade", new[] { 0f, 0.5f, 1f }, new[] { 0.8f, 0.45f, 0f });
            var img = Img("shade", box, sp, new Color(8 / 255f, 10 / 255f, 22 / 255f, alpha));
            img.raycastTarget = false;
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f - wFrac / 2, 0);
            rt.anchorMax = new Vector2(0.5f + wFrac / 2, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(0, h);
            rt.anchoredPosition = new Vector2(0, bottom);
            rt.SetAsFirstSibling();
            return img;
        }

        /// <summary>Тень под врагом: у летающих и парящих (EnemyAnim.Aloft) уже, ниже и бледнее (:has(> .aloft)::before).</summary>
        public static Image EnemyShade(RectTransform box, string id) =>
            EnemyAnim.Aloft(id) || AloftIds.Contains(id) ? GroundShade(box, 0.4f, 24, -30, 0.55f) : GroundShade(box);

        // ALOFT в paint.js: у них нет пустой полоски под ногами, они висят в воздухе
        static readonly HashSet<string> AloftIds = new HashSet<string> { "bat", "lampghost", "mist", "skywhale", "wisp", "icicle", "laundress" };

        static readonly Dictionary<int, Sprite> rims = new Dictionary<int, Sprite>();

        /// <summary>Скруглённая рамка без заливки (border у метки): линия width точек при скруглении radius.</summary>
        public static Image Rim(string name, Transform parent, Color color, float radius, float width = 1f)
        {
            const int size = 32, r = 10;
            var thick = width * r / Mathf.Max(1f, radius);   // толщина в пикселях картинки (скругление картинки 10)
            var key = Mathf.RoundToInt(thick * 100);
            if (!rims.TryGetValue(key, out var sp) || !sp)
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[size * size];
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, size - r), cy = Mathf.Clamp(y + 0.5f, r, size - r);
                    var d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    var a = Mathf.Clamp01(r - d + 0.5f) * Mathf.Clamp01(thick - (r - d) + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(px);
                tex.Apply();
                sp = rims[key] = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            }
            var img = Img(name, parent, sp, color);
            img.type = Image.Type.Sliced;
            // середина рамки всегда пустая: при толщине, равной скруглению (кольцо 2 при радиусе 2), середина картинки
            // выходила полупрозрачной, и окошки базы знаний заливало золотом
            img.fillCenter = false;
            img.raycastTarget = false;
            return img.Radius(radius);
        }

        public static Text Fit(this Text t, int min)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = min;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            // В японском и китайском нет пробелов: встроенный подбор кегля считает всю фразу одним словом
            // и ужимает её до минимума. Для них кегль подбирает SolidFit по высоте рамки.
            var solid = t.GetComponent<SolidFit>();
            if (!solid && (Fitil.Core.Loc.Lang == "ja" || Fitil.Core.Loc.Lang == "zh")) solid = t.gameObject.AddComponent<SolidFit>();
            if (solid) solid.Fit = true;
            return t;
        }

        /// <summary>Подбор кегля и перенос строк для текста без пробелов (японский, китайский): самый крупный кегль,
        /// при котором строки входят в рамку. Строки режет сам: знак препинания не уходит в начало строки,
        /// открывающая скобка не остаётся в конце, числа и латинские слова не рвутся.</summary>
        public sealed class SolidFit : MonoBehaviour
        {
            const string NoStart = "。、，．.,！？!?：；:;」』）)】》”’…‥・ー％%";
            const string NoEnd = "「『（(【《“‘";
            Text t;
            string source, shown;
            Vector2 seenSize;
            int seenMax = -1;
            bool mine;
            /// <summary>Подбирать и кегль (метки с Ui.Fit); без этого только перенос строк.</summary>
            public bool Fit;
            float maxW;
            int waitFrame = -1;
            readonly List<string> units = new List<string>();
            readonly List<float> widths = new List<float>();

            void LateUpdate()
            {
                if (!t) { t = GetComponent<Text>(); if (!t) return; }
                if (t.horizontalOverflow == HorizontalWrapMode.Overflow && !mine) return;   // строка в одну линию ужимается своим кодом
                var size = t.rectTransform.rect.size;
                if (mine && seenSize == size && seenMax == t.resizeTextMaxSize && t.text == shown) return;
                // ширину метки может задавать вёрстка по самому тексту: тогда рамка обновится только после кадра
                var fitter = GetComponent<ContentSizeFitter>();
                if (fitter && fitter.horizontalFit != ContentSizeFitter.FitMode.Unconstrained) return;   // метка в одну строку по ширине текста
                var group = transform.parent ? transform.parent.GetComponent<HorizontalOrVerticalLayoutGroup>() : null;
                var led = group && group.childControlWidth;
                if (t.text != shown)
                {
                    // текст, который печатается по букве, растёт в той же рамке: её ширину не сбрасываем
                    var grows = source != null && source.Length > 0 && t.text.StartsWith(source, StringComparison.Ordinal);
                    source = t.text;
                    if (!grows) maxW = 0;
                    if (led && mine && !grows)
                    {
                        // новый текст в рамке от старого: кадр ждём, пока вёрстка даст ширину
                        t.horizontalOverflow = HorizontalWrapMode.Wrap;
                        mine = false;
                        shown = source;
                        waitFrame = Time.frameCount;
                        return;
                    }
                }
                else if (waitFrame == Time.frameCount) return;
                else if (seenSize == size && seenMax == t.resizeTextMaxSize && mine) return;
                if (size.x <= 0 || !t.font || (Fit && size.y <= 0)) return;
                seenSize = size; seenMax = t.resizeTextMaxSize;
                var width = size.x;
                if (led) { maxW = Mathf.Max(maxW, width); width = maxW; }
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                mine = true;
                Split(source ?? "");
                string text;
                if (!Fit) text = Wrap(t.fontSize, width - 1f);
                else
                {
                    t.resizeTextForBestFit = false;
                    var min = Mathf.Max(1, t.resizeTextMinSize);
                    text = source ?? "";
                    for (var fs = Mathf.Max(min, t.resizeTextMaxSize); fs >= min; fs--)
                    {
                        t.fontSize = fs;
                        text = Wrap(fs, width - 1f);
                        var gs = t.GetGenerationSettings(new Vector2(width, 0));
                        var h = t.cachedTextGeneratorForLayout.GetPreferredHeight(text, gs) / t.pixelsPerUnit;
                        if (h <= size.y + 0.5f) break;
                    }
                }
                shown = text;
                if (t.text != text) t.text = text;
            }

            static bool Glue(char c) => c < 0x250 && (char.IsLetterOrDigit(c) || c == '+' || c == '-' || c == '−' || c == '×' || c == '/' || c == '\'' || c == '’');

            // Куски, которые нельзя рвать: метка оформления, число или латинское слово, один знак.
            void Split(string s)
            {
                units.Clear();
                for (var i = 0; i < s.Length;)
                {
                    var j = i + 1;
                    if (s[i] == '<') { var e = s.IndexOf('>', i); if (e > i) j = e + 1; }
                    else if (Glue(s[i])) while (j < s.Length && Glue(s[j])) j++;
                    else if (char.IsHighSurrogate(s[i]) && j < s.Length) j++;
                    units.Add(s.Substring(i, j - i));
                    i = j;
                }
            }

            static bool Tag(string u) => u.Length > 1 && u[0] == '<' && u[u.Length - 1] == '>';

            string Wrap(int fs, float width)
            {
                var plain = new System.Text.StringBuilder();
                foreach (var u in units) if (!Tag(u)) plain.Append(u);
                t.font.RequestCharactersInTexture(plain.ToString(), fs, t.fontStyle);
                widths.Clear();
                foreach (var u in units)
                {
                    var w = 0f;
                    if (!Tag(u)) foreach (var c in u) if (t.font.GetCharacterInfo(c, out var ci, fs, t.fontStyle)) w += ci.advance; else w += fs;
                    widths.Add(w);
                }
                var sb = new System.Text.StringBuilder();
                var line = 0f;
                var lineStart = 0;       // место в sb, где началась строка
                var lastBreak = -1;      // место в sb перед последним видимым куском этой строки
                var lastW = 0f;
                for (var i = 0; i < units.Count; i++)
                {
                    var u = units[i];
                    if (u == "\n") { sb.Append(u); line = 0; lineStart = sb.Length; lastBreak = -1; continue; }
                    if (Tag(u)) { sb.Append(u); continue; }
                    if (line > 0 && line + widths[i] > width && u != " ")
                    {
                        var prevOpens = lastBreak >= 0 && sb.Length > lastBreak && NoEnd.IndexOf(sb[lastBreak]) >= 0;
                        if ((NoStart.IndexOf(u[0]) >= 0 || prevOpens) && lastBreak > lineStart)
                        {
                            // знак препинания не начинает строку: вниз уходит и кусок перед ним
                            sb.Insert(lastBreak, '\n');
                            lineStart = lastBreak + 1;
                            line = lastW;
                        }
                        else
                        {
                            while (sb.Length > lineStart && sb[sb.Length - 1] == ' ') sb.Length--;
                            sb.Append('\n');
                            lineStart = sb.Length;
                            line = 0;
                        }
                        lastBreak = -1;
                    }
                    if (u == " " && line == 0) continue;
                    lastBreak = sb.Length;
                    lastW = widths[i];
                    sb.Append(u);
                    line += widths[i];
                }
                return sb.ToString();
            }
        }

        /// <summary>Тень под текстом, как text-shadow в веб-версии.</summary>
        public static T Shadow<T>(this T g, float d = 1.5f, float a = 0.85f) where T : Graphic
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, a);
            s.effectDistance = new Vector2(0, -d);
            return g;
        }

        /// <summary>Слой мягкой тени text-shadow: x y blur цвет, как в CSS (SoftShadow). Слои идут в порядке CSS, первый сверху.</summary>
        public static T Halo<T>(this T t, float x, float y, float blur, Color c, bool ring = false) where T : Text
        {
            var s = t.GetComponent<SoftShadow>();
            if (!s) s = t.gameObject.AddComponent<SoftShadow>();
            s.Add(x, y, blur, c, ring);
            return t;
        }

        static readonly Color HintInk = new Color32(0x0B, 0x10, 0x24, 0xFF);

        /// <summary>Тень крупной подсказки на тёмном небе (.map-hint и .pickhint в style.css): 0 0 2px #0b1024, 0 0 5px #0b1024,
        /// 0 2px 3px #0b1024, 0 0 12px rgba(8, 12, 30, .9), 0 0 22px rgba(8, 12, 30, .6).</summary>
        public static T HintHalo<T>(this T t) where T : Text =>
            t.Halo(0, 0, 2, HintInk).Halo(0, 0, 5, HintInk).Halo(0, 2, 3, HintInk)
             .Halo(0, 0, 12, new Color(8 / 255f, 12 / 255f, 30 / 255f, 0.9f)).Halo(0, 0, 22, new Color(8 / 255f, 12 / 255f, 30 / 255f, 0.6f));

        /// <summary>Тень мелкой строки подсказки (.map-hint small): 0 0 2px, 0 0 4px, 0 1px 2px #0b1024, 0 0 10px rgba(8, 12, 30, .95), 0 0 18px .7.</summary>
        public static T SmallHintHalo<T>(this T t) where T : Text =>
            t.Halo(0, 0, 2, HintInk).Halo(0, 0, 4, HintInk).Halo(0, 1, 2, HintInk)
             .Halo(0, 0, 10, new Color(8 / 255f, 12 / 255f, 30 / 255f, 0.95f)).Halo(0, 0, 18, new Color(8 / 255f, 12 / 255f, 30 / 255f, 0.7f));

        public static T Outline<T>(this T g, Color c, float d = 1.2f) where T : Graphic
        {
            var s = g.gameObject.AddComponent<Outline>();
            s.effectColor = c;
            s.effectDistance = new Vector2(d, -d);
            return g;
        }

        /// <summary>Прямоугольник с закруглёнными углами заданного цвета (фон плашек, полосок и кнопок).</summary>
        public static Image Round(string name, Transform parent, Color color)
        {
            var img = Img(name, parent, RoundSprite, color);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2f;
            return img;
        }

        /// <summary>Плашка с каймой: кайма — нижняя плашка, середина лежит на ней с отступом. Компонент Outline для этого
        /// не годится: на полупрозрачной плашке он рисует её четыре раза цветом каймы и красит всю середину.</summary>
        public static Image Bordered(string name, Transform parent, Color fill, Color border, float radius, float width = 1.2f)
        {
            var edge = Round(name, parent, border).Radius(radius);
            var mid = Round("mid", edge.transform, new Color(fill.r, fill.g, fill.b, 1)).Radius(Mathf.Max(1, radius - width));
            mid.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            mid.rectTransform.Fill();
            mid.rectTransform.offsetMin = new Vector2(width, width);
            mid.rectTransform.offsetMax = new Vector2(-width, -width);
            return edge;
        }

        /// <summary>Радиус скругления плашки в точках макета (по умолчанию у Round — 5).</summary>
        public static Image Radius(this Image img, float r)
        {
            img.pixelsPerUnitMultiplier = 10f / Mathf.Max(1f, r);
            return img;
        }

        public static Button Btn(string name, Transform parent, string text, Action onClick, int size = 22, bool bare = false)
        {
            var rt = Node(name, parent);
            var bg = rt.gameObject.AddComponent<Image>();
            var dark = Art("ui2/btn_dark");
            Graphic face = bg;
            if (bare) bg.color = new Color(0, 0, 0, 0);   // рамка уже нарисована на подложке (панель героя)
            else if (dark)
            {
                // Сама кнопка — прозрачная область нажатия, а рамка-картинка выступает за её края, как border-image
                // с outset в веб-версии (у картинки прозрачные поля: без выступа кнопка выходила ниже и уже, чем надо).
                // Срез 24 пикселя картинки — на кнопке 13 точек; выступ 7 сверху и снизу, 2 по бокам.
                bg.color = new Color(0, 0, 0, 0);
                face = Frame(rt, "ui2/btn_dark", 13f / 24f, 2, 7, 2, 7);
            }
            else { bg.sprite = RoundSprite; bg.type = Image.Type.Sliced; bg.color = new Color32(0x2A, 0x2F, 0x4A, 0xF0); }
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = face;
            b.onClick.AddListener(() => onClick?.Invoke());
            // цвет текста всех кнопок (.btn); тень #app.skin .btn: 0 2px 2px rgba(0, 0, 0, .8) (было: жёсткая тень 1,5 вниз)
            var label = Label("label", rt, text, size, new Color32(0xFF, 0xF4, 0xD6, 0xFF), TextAnchor.MiddleCenter, true).Halo(0, 2, 2, new Color(0, 0, 0, 0.8f));
            label.rectTransform.Fill();
            label.rectTransform.offsetMin = new Vector2(8, 2);
            label.rectTransform.offsetMax = new Vector2(-8, -2);
            label.Fit(10);
            return b;
        }

        /// <summary>Невидимая область нажатия.</summary>
        public static Button Hit(string name, Transform parent, Action onClick)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0, 0, 0, 0);
            var b = rt.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick?.Invoke());
            return b;
        }

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        /// <summary>Система сообщила, что памяти мало: игра забывает картинки, которых сейчас нет на экране.
        /// Те, что на экране, остаются; остальные загрузятся снова, когда понадобятся.</summary>
        public static void TrimMemory()
        {
            sprites.Clear();
            FxPlayer.Forget();
            Resources.UnloadUnusedAssets();
        }

        // Срезы рамок (border-image в css/style.css), в пикселях картинки: слева, снизу, справа, сверху
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            ["ui2/mapcard"] = new Vector4(58, 156, 58, 160),
            ["ui2/scroll"] = new Vector4(125, 30, 125, 35),
            ["ui2/parch"] = new Vector4(130, 145, 130, 150),
            ["ui2/bubble"] = new Vector4(80, 100, 80, 110),
            ["ui2/panel"] = new Vector4(90, 170, 90, 250),
            ["ui2/tile"] = new Vector4(215, 40, 70, 60),
            ["ui2/row2"] = new Vector4(215, 40, 70, 60),
            ["ui2/btn_red"] = new Vector4(75, 32, 62, 45),
            ["ui2/btn_dark"] = new Vector4(30, 24, 30, 24),
        };

        /// <summary>Картинка из Resources/Art (её собирает tools/unity/export_assets.py). Нет картинки — null.
        /// Картинки рамок и кнопок (ui2) режутся на девять частей, как border-image в веб-версии.</summary>
        public static Sprite Art(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (sprites.TryGetValue(path, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Art/" + path);
            if (tex)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                var border = Borders.TryGetValue(path, out var b) ? b
                    : path.StartsWith("ui2/btn") ? new Vector4(tex.width * 0.18f, tex.height * 0.3f, tex.width * 0.18f, tex.height * 0.3f)
                    : path == "ui2/topbar" ? new Vector4(tex.width * 0.2f, tex.height * 0.35f, tex.width * 0.2f, tex.height * 0.35f)
                    : Vector4.zero;
                s = Sprite.Create(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            }
            sprites[path] = s;
            return s;
        }

        /// <summary>Рамка-картинка за содержимым узла, как border-image: scale — масштаб срезов (--s в css),
        /// l, t, r, b — насколько рамка выступает за край узла (outset). В раскладке не участвует.</summary>
        public static Image Frame(RectTransform box, string art, float scale, float l = 0, float t = 0, float r = 0, float b = 0)
        {
            var img = Img("frame", box, art);
            if (img.sprite) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f / scale; }
            else img.color = new Color32(0xEA, 0xD9, 0xB6, 0xFF);
            img.rectTransform.Fill();
            img.rectTransform.offsetMin = new Vector2(-l, -b);
            img.rectTransform.offsetMax = new Vector2(r, t);
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            img.transform.SetAsFirstSibling();
            return img;
        }

        /// <summary>Столбик: дети друг под другом, высота каждого — по его содержимому.</summary>
        public static VerticalLayoutGroup Column(this RectTransform rt, float spacing, TextAnchor align = TextAnchor.UpperCenter, int l = 0, int r = 0, int t = 0, int b = 0)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = align;
            v.padding = new RectOffset(l, r, t, b);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = false;
            v.childForceExpandHeight = false;
            return v;
        }

        /// <summary>Строка: дети слева направо.</summary>
        public static HorizontalLayoutGroup Line(this RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleCenter, int l = 0, int r = 0, int t = 0, int b = 0)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = align;
            h.padding = new RectOffset(l, r, t, b);
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return h;
        }

        /// <summary>Размер элемента в столбике или строке (-1 — не задавать).</summary>
        public static LayoutElement Pref(this Component c, float w = -1, float h = -1, float minH = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (!le) le = c.gameObject.AddComponent<LayoutElement>();
            if (w >= 0) le.preferredWidth = w;
            if (h >= 0) le.preferredHeight = h;
            if (minH >= 0) le.minHeight = minH;
            return le;
        }

        /// <summary>Свиток-ответ (.scroll): название и пояснение мелким шрифтом. Погашенный ответ с причиной
        /// нажимается и говорит причину (why), без причины не нажимается.</summary>
        public static Button Scroll(Transform parent, string text, string hint, Action onClick, bool off = false, Action why = null, bool glow = false, float width = 320, bool compact = false)
        {
            var rt = Node("scroll", parent);
            var hasHint = !string.IsNullOrEmpty(hint);
            // поля как в веб-версии (#app.skin .scroll): сверху 8 (с пояснением 7, в разговоре и встрече 7), снизу 7
            // (в разговоре 6; с пояснением 12, в разговоре 11); пояснение на 2 ниже названия. Строки названия по 1.12 кегля,
            // пояснения по 14.85 (Ui.Lines): свиток с названием в две строки растёт на строку, как в вебе (раньше строки Unity
            // были выше и свиток выходил на 5 выше веба). Без пояснения свиток не ниже 43
            rt.Column(hasHint ? 2 : 0, TextAnchor.MiddleCenter, 40, 40, hasHint || compact ? 7 : 8, hasHint ? (compact ? 11 : 12) : (compact ? 6 : 7));
            rt.Pref(width, -1, hasHint ? -1 : 43);
            var frame = Frame(rt, "ui2/scroll", 0.5f, 20, 7.5f, 20, 6);
            frame.raycastTarget = true;
            if (glow && frame.sprite)
            {
                // тайный и рекламный ответ светятся мягким золотым ореолом по контуру свитка
                // (#app.skin .scroll.secret, .scroll.adopt: filter drop-shadow(0 0 7px rgba(255, 210, 110, .85)), у drop-shadow σ = 7).
                // Ореол — размытая копия картинки свитка срезами (Ui.DropGlowSliced, в 4 раза мельче), как у карточек карты.
                // Прямоугольный ореол был ярче веба над свитком и в углах, где у свитка завитки, а не край
                const float s = 0.5f;   // картинка свитка в половину своего размера (border-image 35 125 30 125 / 17.5 62.5 15 62.5)
                var g = DropGlowSliced(frame.sprite, 7f / s, 4, out var pad);
                if (g)
                {
                    var halo = Img("halo", rt, g, new Color32(255, 210, 110, 217));
                    halo.type = Image.Type.Sliced;
                    halo.raycastTarget = false;
                    halo.pixelsPerUnitMultiplier = 1f / (4 * s);
                    halo.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    halo.rectTransform.Fill();
                    halo.rectTransform.offsetMin = frame.rectTransform.offsetMin - new Vector2(pad * s, pad * s);
                    halo.rectTransform.offsetMax = frame.rectTransform.offsetMax + new Vector2(pad * s, pad * s);
                    halo.rectTransform.SetAsFirstSibling();
                }
            }
            // .scroll 19px, в разговоре 18px; строки как в вебе (GText: перенос Chrome, без выравнивания строк —
            // в вебе у свитка нет text-wrap: balance: «Lui donner votre petite / lanterne»)
            var t = Label("text", rt, text, compact ? 18 : 19, Ui.Ink, TextAnchor.MiddleCenter, true);
            t.Lines(1.12f, width - 80);
            if (hasHint)
            {
                var h = Label("hint", rt, hint, 13, new Color32(0x4A, 0x38, 0x2A, 0xFF)).Css(13.5f);   // .scroll small: 13.5px
                h.Lines(1.1f, width - 80);   // строки 14.85
            }
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = frame;
            var cg = Ui.Cg(rt.gameObject);
            if (off) cg.alpha = 0.45f;
            b.onClick.AddListener(() => { if (off) why?.Invoke(); else onClick?.Invoke(); });
            if (off && why == null) b.interactable = false;
            return b;
        }

        /// <summary>Лента-свиток с крупной надписью («Победа!», «Трофей босса»).</summary>
        public static RectTransform Ribbon(Transform parent, string text)
        {
            var rt = Node("ribbon", parent);
            // .ribbon.long (надпись длиннее 13 знаков, de «Zusammenfassung des Laufs»): 22px, поля 17/16; лента не уже 210
            var longT = text.Length > 13;
            rt.Column(0, TextAnchor.MiddleCenter, 46, 46, longT ? 17 : 15, longT ? 16 : 13);
            rt.Pref(-1, -1, 60).minWidth = 210;
            Frame(rt, "ui2/scroll", 0.5f, 20, 7.5f, 20, 6);
            var t = Label("text", rt, text, longT ? 22 : 27, new Color32(0x5A, 0x2A, 0x26, 0xFF), TextAnchor.MiddleCenter, true);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.Pref(-1, longT ? 24.2f : 30);   // строка кегль × 1.1, как в веб-версии: своя высота строки у шрифта больше и лента выходила выше
            return rt;
        }

        /// <summary>Кнопка-ящик для раскладки: красная (как .btn) или тёмная (.btn.ghost).</summary>
        public static Button Push(Transform parent, string text, Action onClick, bool ghost = false, int size = 20, float w = 170, float h = 50)
        {
            var b = Btn("btn", parent, text, onClick, size);
            var img = (Image)b.targetGraphic;
            if (!ghost)
            {
                var red = Art("ui2/btn_red");
                if (red)
                {
                    // красная кнопка: масштаб .44, у большой (.btn.big) .58; выступы рамки 45, 25, 50, 16 точек картинки
                    var k = size >= 24 ? 0.58f : 0.44f;
                    img.sprite = red;
                    img.pixelsPerUnitMultiplier = 1f / k;
                    img.rectTransform.offsetMin = new Vector2(-45 * k, -16 * k);
                    img.rectTransform.offsetMax = new Vector2(50 * k, 25 * k);
                    // бирюзовый фонарь у правого края рамки дышит светом (.btn::after, v101)
                    var lamp = Glow.Lamp(b.transform, 0, 0, 76 * k, 4.6f, 0.9f, true).rectTransform;
                    lamp.anchorMin = lamp.anchorMax = new Vector2(1, 0.45f);   // правый край, 55% высоты: кнопку может растянуть раскладка
                    lamp.anchoredPosition = new Vector2(25 * k, 0);
                }
                var label = b.GetComponentInChildren<Text>();
                label.color = new Color32(0xFF, 0xF4, 0xD6, 0xFF);
            }
            b.Pref(w, h);
            return b;
        }

        /// <summary>Кнопка шириной по подписи, как .btn в веб-версии: текст и по 25 с каждой стороны, но не шире max.</summary>
        public static Button PushFit(Transform parent, string text, Action onClick, bool ghost = false, int size = 20, float h = 50, float max = 180)
        {
            var b = Push(parent, text, onClick, ghost, size, 120, h);
            var label = b.GetComponentInChildren<Text>();
            if (label) b.Pref(Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + 50, 96, max), h);
            return b;
        }

        /// <summary>Ширина кнопки по подписи, как у .btn в веб-версии (width: auto): подпись и поля pad на обе стороны вместе.</summary>
        public static Button FitWidth(this Button b, float pad, float min, float max)
        {
            var label = b.GetComponentInChildren<Text>();
            var le = b.GetComponent<LayoutElement>();
            if (label && le)
            {
                le.preferredWidth = Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + pad, min, max);
                var rt = (RectTransform)b.transform;
                rt.sizeDelta = new Vector2(le.preferredWidth, rt.sizeDelta.y);
            }
            return b;
        }

        /// <summary>CanvasGroup объекта: уже стоящая или новая. Второй CanvasGroup на объект Unity не добавляет и возвращает
        /// null, а группу часто уже поставила анимация появления (RiseIn). Из-за этого на телефоне не выбирался путь на карте.</summary>
        public static CanvasGroup Cg(GameObject go)
        {
            var cg = go.GetComponent<CanvasGroup>();
            return cg ? cg : go.AddComponent<CanvasGroup>();
        }

        /// <summary>Тёмная рамка с золотой каймой, как у кнопок (ui2/btn_dark): в веб-версии ею обведены плашки выбора героя,
        /// товары магазина, заголовок и вкладки окон (#app.skin .clsinfo, .sitem, .achtag, .achtabs). Без картинки остаётся плашка.</summary>
        public static Image Dark(this Image img)
        {
            var dark = Art("ui2/btn_dark");
            if (!dark) return img;
            // рамка выступает на 3 точки за плашку (border-image … / 3px), сама плашка прозрачна
            img.sprite = null;
            img.color = new Color(0, 0, 0, 0);
            Frame(img.rectTransform, "ui2/btn_dark", 13f / 24f, 3, 3, 3, 3);
            return img;
        }

        /// <summary>Кнопка в две строки: название шрифтом заголовков сверху и пояснение мелким обычным шрифтом снизу.
        /// Каждая строка в своей половине кнопки: одна надпись с переносом вылезала за рамку (у шрифтов разная высота строки).</summary>
        public static void TwoLines(Text label, string title, string sub, float left, int subSize)
        {
            var box = (RectTransform)label.transform.parent;
            label.text = title;
            label.alignment = TextAnchor.LowerLeft;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = label.rectTransform;
            rt.anchorMin = new Vector2(0, 0.5f);
            rt.anchorMax = new Vector2(1, 1);
            // строка названия в веб-версии 21 (20px × 1.05) и кончается на 2 ниже середины кнопки; своя высота строки
            // шрифта больше, и по нижнему краю название вставало на 3 выше веба
            rt.offsetMin = new Vector2(left, -6);
            rt.offsetMax = new Vector2(-10, -6);
            var s = Label("sub", box, sub, subSize, new Color32(0xE8, 0xDC, 0xC0, 0xFF), TextAnchor.UpperLeft);
            s.horizontalOverflow = HorizontalWrapMode.Wrap;
            s.verticalOverflow = VerticalWrapMode.Truncate;
            s.resizeTextForBestFit = true;
            s.resizeTextMaxSize = subSize;
            s.resizeTextMinSize = 8;
            s.rectTransform.anchorMin = new Vector2(0, 0);
            s.rectTransform.anchorMax = new Vector2(1, 0.5f);
            s.rectTransform.offsetMin = new Vector2(left, 5);
            s.rectTransform.offsetMax = new Vector2(-10, -2);
        }

        static Sprite round, circle;

        /// <summary>Белый скруглённый квадрат 32×32 с углами 10: основа для плашек (тянется без искажения углов).</summary>
        public static Sprite RoundSprite => round ? round : (round = MakeRound(32, 10, true));

        /// <summary>Белый круг: маска для круглых картинок карт и портретов.</summary>
        public static Sprite Circle => circle ? circle : (circle = MakeRound(128, 64, false));

        static readonly Dictionary<int, Sprite> rings = new Dictionary<int, Sprite>();

        /// <summary>Белое кольцо: thick — толщина линии в долях радиуса (штемпель достижения).</summary>
        public static Sprite Ring(float thick)
        {
            var key = Mathf.RoundToInt(thick * 1000);
            if (rings.TryGetValue(key, out var have) && have) return have;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float R = size / 2f, inner = R * (1 - thick);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var d = Mathf.Sqrt((x + 0.5f - R) * (x + 0.5f - R) + (y + 0.5f - R) * (y + 0.5f - R));
                var al = Mathf.Clamp01(R - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(al * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return rings[key] = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeRound(int size, int r, bool sliced)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                // расстояние до ближайшего угла скругления
                float cx = Mathf.Clamp(x + 0.5f, r, size - r), cy = Mathf.Clamp(y + 0.5f, r, size - r);
                var d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                var a = Mathf.Clamp01(r - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            var border = sliced ? new Vector4(r, r, r, r) : Vector4.zero;
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        /// <summary>Картинка внутри круга (картинка карты, портрет).</summary>
        public static Image CircleArt(string name, Transform parent, Sprite sprite)
        {
            var maskImg = Img(name, parent, Circle, Color.white);
            maskImg.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var art = Img("art", maskImg.transform, sprite, sprite ? Color.white : new Color(0.3f, 0.25f, 0.3f));
            art.rectTransform.Fill();
            art.preserveAspect = true;
            return maskImg;
        }

        /// <summary>Портрет героя на панели (#app.skin .herobar .portrait): круг 65 с фоном radial-gradient(circle at 50% 35%,
        /// #3f5578, #18283a 75%) и лицом (child «art»). Раньше фона не было, сквозь круг была видна тёмная панель.</summary>
        public static Image HeroFace(string name, Transform parent, string cls)
        {
            var mask = Img(name, parent, Circle, Color.white);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Img("bg", mask.transform, FaceBg, Color.white).rectTransform.Fill();
            var sp = Art("h/" + cls + "_face");
            var art = Img("art", mask.transform, sp, sp ? Color.white : new Color(0.3f, 0.25f, 0.3f));
            art.rectTransform.Fill();
            art.preserveAspect = true;
            return mask;
        }

        static Sprite vecFlame;

        /// <summary>Огонёк лампы, как Art.flame() в веб-версии (flameShape в js/art.js): оранжевый язык #ffb23e с контуром
        /// цвета чернил (3 из 100) и жёлтая серединка #ffe38a. Рисованная картинка i/flame_pip в веб-версии нигде не стоит.</summary>
        public static Sprite VecFlame
        {
            get
            {
                if (vecFlame) return vecFlame;
                const float s = 1.2f, x0 = 50, y0 = 44;
                var outer = QPath(x0, y0 + 26 * s, s, new float[] { -20, -8, -14, -28, 4, -12, 10, -22, 2, 12, 8, 14, 2, -12, 10, -18, 14, 22, 6, 38, -6, 12, -20, 16 });
                var inner = QPath(x0, y0 + 22 * s, s, new float[] { -8, -6, -4, -16, 4, 4, 6, 6, 2, -6, 4, -10, 8, 12, -6, 20 });
                const int n = 64, ss = 3;
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (var v in outer) { minX = Mathf.Min(minX, v.x); minY = Mathf.Min(minY, v.y); maxX = Mathf.Max(maxX, v.x); maxY = Mathf.Max(maxY, v.y); }
                Color c1 = new Color32(0xFF, 0xB2, 0x3E, 255), c2 = new Color32(0xFF, 0xE3, 0x8A, 255), ink = new Color32(0x17, 0x12, 0x1F, 255);
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                for (var y = 0; y < n; y++)
                    for (var x = 0; x < n; x++)
                    {
                        float r = 0, g = 0, b = 0, a = 0;
                        for (var sy = 0; sy < ss; sy++)
                            for (var sx = 0; sx < ss; sx++)
                            {
                                var p = new Vector2((x + (sx + 0.5f) / ss) * 100f / n, 100f - (y + (sy + 0.5f) / ss) * 100f / n);
                                if (p.x < minX - 2 || p.x > maxX + 2 || p.y < minY - 2 || p.y > maxY + 2) continue;
                                Color c;
                                if (Inside(inner, p)) c = c2;   // серединка лежит поверх контура
                                else if (Dist(outer, p) <= 1.5f) c = ink;
                                else if (Inside(outer, p)) c = c1;
                                else continue;
                                r += c.r; g += c.g; b += c.b; a += 1;
                            }
                        px[y * n + x] = a > 0 ? (Color32)new Color(r / a, g / a, b / a, a / (ss * ss)) : new Color32(0, 0, 0, 0);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return vecFlame = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        static readonly Dictionary<int, (Sprite sp, Rect vb)> flames = new Dictionary<int, (Sprite sp, Rect vb)>();

        /// <summary>Art.flame(k) веб-версии крупно: flameShape(50, 44, 1.2k) в viewBox 100 (у svg overflow visible, язык выходит
        /// за рамку). vb — кусок viewBox, который занимает картинка (x, y сверху, ширина, высота). Заливка строками, контур
        /// по отрезкам: на большой картинке проверка каждой точки по всему контуру была бы долгой.</summary>
        public static Sprite FlameArt(float k, out Rect vb)
        {
            var key = Mathf.RoundToInt(k * 100);
            if (flames.TryGetValue(key, out var f) && f.sp) { vb = f.vb; return f.sp; }
            var s = 1.2f * k;
            const float x0 = 50, y0 = 44, ppu = 2f, half = 1.5f;
            const int ss = 3;
            var outer = QPath(x0, y0 + 26 * s, s, new float[] { -20, -8, -14, -28, 4, -12, 10, -22, 2, 12, 8, 14, 2, -12, 10, -18, 14, 22, 6, 38, -6, 12, -20, 16 });
            var inner = QPath(x0, y0 + 22 * s, s, new float[] { -8, -6, -4, -16, 4, 4, 6, 6, 2, -6, 4, -10, 8, 12, -6, 20 });
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var v in outer) { minX = Mathf.Min(minX, v.x); minY = Mathf.Min(minY, v.y); maxX = Mathf.Max(maxX, v.x); maxY = Mathf.Max(maxY, v.y); }
            minX -= 2.5f; minY -= 2.5f; maxX += 2.5f; maxY += 2.5f;
            int w = Mathf.CeilToInt((maxX - minX) * ppu), h = Mathf.CeilToInt((maxY - minY) * ppu);
            int W = w * ss, H = h * ss;
            var step = 1f / (ppu * ss);
            var cls = new byte[W * H];   // 1 язык, 2 контур, 3 серединка
            void Fill(List<Vector2> poly, byte val)
            {
                var xs = new List<float>();
                for (var j = 0; j < H; j++)
                {
                    var y = minY + (j + 0.5f) * step;
                    xs.Clear();
                    for (int i = 0, m = poly.Count - 1; i < poly.Count; m = i++)
                    {
                        Vector2 a = poly[i], b = poly[m];
                        if ((a.y > y) != (b.y > y)) xs.Add(a.x + (y - a.y) * (b.x - a.x) / (b.y - a.y));
                    }
                    xs.Sort();
                    for (var q = 0; q + 1 < xs.Count; q += 2)
                    {
                        int i0 = Mathf.Max(0, Mathf.CeilToInt((xs[q] - minX) / step - 0.5f)), i1 = Mathf.Min(W - 1, Mathf.FloorToInt((xs[q + 1] - minX) / step - 0.5f));
                        for (var i = i0; i <= i1; i++) cls[j * W + i] = val;
                    }
                }
            }
            Fill(outer, 1);
            for (int i = 0, m = outer.Count - 1; i < outer.Count; m = i++)
            {
                Vector2 a = outer[m], ab = outer[i] - a;
                int ia = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, a.x + ab.x) - half - minX) / step)), ib = Mathf.Min(W - 1, Mathf.CeilToInt((Mathf.Max(a.x, a.x + ab.x) + half - minX) / step));
                int ja = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, a.y + ab.y) - half - minY) / step)), jb = Mathf.Min(H - 1, Mathf.CeilToInt((Mathf.Max(a.y, a.y + ab.y) + half - minY) / step));
                var len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
                for (var j = ja; j <= jb; j++)
                    for (var ii = ia; ii <= ib; ii++)
                    {
                        var p = new Vector2(minX + (ii + 0.5f) * step, minY + (j + 0.5f) * step);
                        var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                        if ((a + ab * t - p).sqrMagnitude <= half * half) cls[j * W + ii] = 2;
                    }
            }
            Fill(inner, 3);   // серединка лежит поверх контура
            var cols = new[] { new Color(0, 0, 0, 0), (Color)new Color32(0xFF, 0xB2, 0x3E, 255), (Color)new Color32(0x17, 0x12, 0x1F, 255), (Color)new Color32(0xFF, 0xE3, 0x8A, 255) };
            var px = new Color32[w * h];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (var sy = 0; sy < ss; sy++)
                        for (var sx = 0; sx < ss; sx++)
                        {
                            var c = cls[(y * ss + sy) * W + x * ss + sx];
                            if (c == 0) continue;
                            r += cols[c].r; g += cols[c].g; b += cols[c].b; a += 1;
                        }
                    px[(h - 1 - y) * w + x] = a > 0 ? (Color32)new Color(r / a, g / a, b / a, a / (ss * ss)) : new Color32(0, 0, 0, 0);
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply();
            vb = new Rect(minX, minY, maxX - minX, maxY - minY);
            var sp = Sprite.Create(tex, new UnityEngine.Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            flames[key] = (sp, vb);
            return sp;
        }

        // путь из квадратичных кривых q (dx1 dy1 dx dy) от точки (x, y), каждая кривая — 12 отрезков; масштаб s
        static List<Vector2> QPath(float x, float y, float s, float[] q)
        {
            var pts = new List<Vector2> { new Vector2(x, y) };
            var cur = new Vector2(x, y);
            for (var i = 0; i + 3 < q.Length; i += 4)
            {
                var c = cur + new Vector2(q[i], q[i + 1]) * s;
                var e = cur + new Vector2(q[i + 2], q[i + 3]) * s;
                for (var k = 1; k <= 12; k++)
                {
                    var t = k / 12f;
                    pts.Add((1 - t) * (1 - t) * cur + 2 * (1 - t) * t * c + t * t * e);
                }
                cur = e;
            }
            return pts;
        }

        static bool Inside(List<Vector2> poly, Vector2 p)
        {
            var inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        static float Dist(List<Vector2> poly, Vector2 p)
        {
            var best = float.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[j], ab = poly[i] - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        static Sprite faceBg;
        static Sprite FaceBg
        {
            get
            {
                if (faceBg) return faceBg;
                const int n = 64;
                Color32 c0 = new Color32(0x3F, 0x55, 0x78, 255), c1 = new Color32(0x18, 0x28, 0x3A, 255);
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                var far = Mathf.Sqrt(0.5f * 0.5f + 0.65f * 0.65f);   // circle: до дальнего угла
                for (var y = 0; y < n; y++)
                    for (var x = 0; x < n; x++)
                    {
                        var dx = (x + 0.5f) / n - 0.5f;
                        var dy = (1 - (y + 0.5f) / n) - 0.35f;
                        px[y * n + x] = Color32.Lerp(c0, c1, Mathf.Sqrt(dx * dx + dy * dy) / far / 0.75f);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return faceBg = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        // Фон портрета героя: круговой переход, как .cp.<герой> в веб-версии (центр на 35% высоты)
        static readonly Dictionary<string, Color32[]> HeroTints = new Dictionary<string, Color32[]>
        {
            ["lamp"] = new[] { new Color32(0xF7, 0xC9, 0x8A, 255), new Color32(0xE8, 0x83, 0x6A, 255), new Color32(0x4A, 0x3F, 0x7A, 255) },
            ["courier"] = new[] { new Color32(0xBC, 0xD8, 0xEC, 255), new Color32(0x6F, 0x8F, 0xC8, 255), new Color32(0x26, 0x30, 0x4E, 255) },
            ["guard"] = new[] { new Color32(0xD8, 0xE4, 0xC0, 255), new Color32(0x7A, 0x9A, 0x6A, 255), new Color32(0x2A, 0x3A, 0x26, 255) },
            ["stoker"] = new[] { new Color32(0xFF, 0xC8, 0x9A, 255), new Color32(0xC8, 0x60, 0x3A, 255), new Color32(0x3A, 0x24, 0x30, 255) },
            ["baker"] = new[] { new Color32(0xFF, 0xE4, 0xB0, 255), new Color32(0xD8, 0x92, 0x4A, 255), new Color32(0x4A, 0x2A, 0x20, 255) },
            ["grinder"] = new[] { new Color32(0xE4, 0xE8, 0xF0, 255), new Color32(0x8A, 0x94, 0xAC, 255), new Color32(0x2A, 0x2E, 0x3A, 255) },
            ["shepherd"] = new[] { new Color32(0xF8, 0xD8, 0xE4, 255), new Color32(0xB0, 0x7A, 0xA8, 255), new Color32(0x3A, 0x24, 0x40, 255) },
            // подложки картинок: достижения по разделам (.aport.path/.fight/.collect) и плитки базы знаний (.cxpic)
            ["path"] = new[] { new Color32(0xF7, 0xC9, 0x8A, 255), new Color32(0xE8, 0x83, 0x6A, 255), new Color32(0x4A, 0x3F, 0x7A, 255) },
            ["fight"] = new[] { new Color32(0x7A, 0x5A, 0xA0, 255), new Color32(0x3A, 0x2F, 0x55, 255), new Color32(0x14, 0x12, 0x26, 255) },
            ["collect"] = new[] { new Color32(0x6F, 0xB8, 0xA8, 255), new Color32(0x2F, 0x5D, 0x62, 255), new Color32(0x15, 0x2A, 0x2E, 255) },
            ["cx"] = new[] { new Color32(0x4A, 0x3F, 0x6A, 255), new Color32(0x2A, 0x23, 0x40, 255), new Color32(0x1A, 0x15, 0x28, 255) },
            ["cxhero"] = new[] { new Color32(0xF7, 0xC9, 0x8A, 255), new Color32(0xC8, 0x70, 0x5A, 255), new Color32(0x3A, 0x2F, 0x55, 255) },
            ["sheet"] = new[] { new Color32(0x2D, 0x25, 0x44, 255), new Color32(0x14, 0x11, 0x20, 255), new Color32(0x0F, 0x0D, 0x18, 255) },
            ["herbalist"] = new[] { new Color32(0xD0, 0xF4, 0xE4, 255), new Color32(0x4A, 0x9A, 0x84, 255), new Color32(0x1A, 0x34, 0x30, 255) },
        };
        static Sprite soft;
        /// <summary>Мягкое свечение (box-shadow с размытием): скруглённая плашка, гаснущая к краям за 16 точек картинки.</summary>
        public static Sprite Soft
        {
            get
            {
                if (soft) return soft;
                const int n = 64, m = 16, rad = 6;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                for (var y = 0; y < n; y++)
                    for (var x = 0; x < n; x++)
                    {
                        // расстояние до скруглённого прямоугольника, отступившего на m от краёв
                        var qx = Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - m - rad);
                        var qy = Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - m - rad);
                        var d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - rad;
                        var a = Mathf.Clamp01(1 - d / m);
                        px[y * n + x] = new Color(1, 1, 1, a * a);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return soft = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(24, 24, 24, 24));
            }
        }

        static Sprite fade;
        /// <summary>Затемнение книзу: сверху прозрачно, с середины и до низа ровно (linear-gradient(0, a 50%) в веб-версии).</summary>
        public static Sprite Fade
        {
            get
            {
                if (fade) return fade;
                const int n = 32;
                var tex = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n];
                for (var y = 0; y < n; y++)
                {
                    var t = 1 - (y + 0.5f) / n;   // 0 сверху
                    px[y] = new Color(1, 1, 1, Mathf.Clamp01(t / 0.5f));
                }
                tex.SetPixels32(px);
                tex.Apply();
                return fade = Sprite.Create(tex, new UnityEngine.Rect(0, 0, 1, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        static readonly Dictionary<string, Sprite> heroBgs = new Dictionary<string, Sprite>();

        public static Sprite HeroBg(string cls)
        {
            if (cls == null || !HeroTints.TryGetValue(cls, out var c)) cls = "lamp";
            if (heroBgs.TryGetValue(cls, out var sp) && sp) return sp;
            c = HeroTints[cls];
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            var far = Mathf.Sqrt(0.5f * 0.5f + 0.65f * 0.65f); // до дальнего угла
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var dx = (x + 0.5f) / n - 0.5f;
                    var dy = (1 - (y + 0.5f) / n) - 0.35f; // y в текстуре идёт снизу
                    var t = Mathf.Sqrt(dx * dx + dy * dy) / far;
                    px[y * n + x] = t < 0.5f ? Color32.Lerp(c[0], c[1], t / 0.5f) : Color32.Lerp(c[1], c[2], (t - 0.5f) / 0.5f);
                }
            tex.SetPixels32(px);
            tex.Apply();
            sp = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            heroBgs[cls] = sp;
            return sp;
        }

        /// <summary>Портрет героя в рамке со скруглением: цветной фон героя и лицо, прижатое к верху (как .cp в веб-версии).</summary>
        public static Image Portrait(string name, Transform parent, string cls, float w, float h)
        {
            var box = Round(name, parent, Color.white);
            box.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            box.rectTransform.sizeDelta = new Vector2(w, h);
            Img("bg", box.transform, HeroBg(cls), Color.white).rectTransform.Fill();
            var side = Mathf.Max(w, h);
            var face = Img("face", box.transform, Art("h/" + cls + "_face"), Color.white);
            face.rectTransform.At(new Vector2(0.5f, 1), new Vector2(0, -side / 2), new Vector2(side, side));
            return box;
        }

        /// <summary>Круглый крестик закрытия на кнопке-шаре (.sclose: ui2/round).</summary>
        public static Button CloseBtn(Transform parent, Action onClick, float size = 42)
        {
            var rt = Node("close", parent);
            rt.sizeDelta = new Vector2(size, size);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Art("ui2/round");
            bg.preserveAspect = true;
            if (!bg.sprite) { bg.sprite = Circle; bg.color = new Color32(0x2A, 0x2F, 0x4A, 0xF0); }
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => onClick?.Invoke());
            var x = Label("label", rt, "✕", Mathf.RoundToInt(size * 0.48f), Paper).Shadow();
            x.rectTransform.Fill();
            x.rectTransform.offsetMin = new Vector2(0, 2);
            return b;
        }

        public static void Clear(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        public static string Paint(string text, Color c) => $"<color=#{Hex(c)}>{text}</color>";
    }

    /// <summary>Наклон плашки внутри строки вёрстки: раскладка сбрасывает поворот, поэтому он ставится каждый кадр после неё.</summary>
    public sealed class Tilt : MonoBehaviour
    {
        public float Angle;
        void LateUpdate() => transform.localEulerAngles = new Vector3(0, 0, Angle);
    }
}
