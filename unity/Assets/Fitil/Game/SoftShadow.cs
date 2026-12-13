// Мягкая тень под надписью, как text-shadow с размытием в веб-версии (несколько слоёв подряд, первый лежит сверху).
// uGUI умеет только жёсткие Shadow и Outline: тёмная кайма в 1,5 точки делала подсказку карты тяжёлой и жирной,
// а в вебе вокруг букв мягкое тёмное свечение. Подобрано на снимках веба (подсказка карты: те же буквы без тени,
// фон без букв и настоящая тень; модель размытия совпала с Chrome в пределах 1 единицы цвета):
// - узкий слой (σ = blur / 2 не больше 3): шесть копий букв по кругу радиуса σ, у каждой 1/6 силы слоя;
// - широкий слой: размытый прямоугольник под буквами. Буквы закрывают около 19 % своего прямоугольника, и широкое
//   размытие от него почти такое же, как от самих букв. Картинка считается по размеру надписи, лежит соседом под ней.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    [RequireComponent(typeof(Text))]
    public sealed class SoftShadow : BaseMeshEffect
    {
        struct Layer { public Vector2 Off; public float Sigma; public Color C; }

        const float Ink = 0.19f;   // доля прямоугольника строк, закрытая буквами
        readonly List<Layer> narrow = new List<Layer>(), wide = new List<Layer>();
        static readonly List<UIVertex> src = new List<UIVertex>(), dst = new List<UIVertex>();
        Vector2 inkMin, inkMax, shownMin, shownMax;
        bool inkSet;
        RawImage cloud;
        Texture2D tex;
        Vector2 cloudMin;

        /// <summary>Добавить слой text-shadow: x y blur цвет (как в CSS: y вниз, blur — длина размытия).
        /// ring — кольцо копий букв при любом размытии: у надписи, набранной крупно и уменьшенной (текст карт), размытие
        /// в её точках втрое больше экранного, а на экране оно узкое.</summary>
        public SoftShadow Add(float x, float y, float blur, Color c, bool ring = false)
        {
            var l = new Layer { Off = new Vector2(x, -y), Sigma = blur / 2, C = c };
            (l.Sigma > 3 && !ring ? wide : narrow).Add(l);
            if (graphic) graphic.SetVerticesDirty();
            shownMax = shownMin = Vector2.zero;
            return this;
        }

        /// <summary>Убрать все слои (надпись, у которой тень меняется: подпись «Конец хода», когда ходить нечем).</summary>
        public SoftShadow Clear()
        {
            narrow.Clear();
            wide.Clear();
            if (cloud) cloud.enabled = false;
            shownMax = shownMin = Vector2.zero;
            if (graphic) graphic.SetVerticesDirty();
            return this;
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            src.Clear();
            vh.GetUIVertexStream(src);
            if (src.Count == 0) { inkSet = false; return; }
            var mn = new Vector2(float.MaxValue, float.MaxValue);
            var mx = -mn;
            foreach (var v in src) { mn = Vector2.Min(mn, v.position); mx = Vector2.Max(mx, v.position); }
            inkMin = mn; inkMax = mx; inkSet = true;
            if (narrow.Count == 0 || src.Count * (1 + 6 * narrow.Count) > 60000) return;
            dst.Clear();
            for (var i = narrow.Count - 1; i >= 0; i--)
            {
                var l = narrow[i];
                if (l.Sigma < 0.3f) { Copy(l.Off, l.C, 1); continue; }
                for (var k = 0; k < 6; k++)
                {
                    var t = Mathf.PI / 6 + k * Mathf.PI / 3;
                    Copy(l.Off + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * l.Sigma, l.C, 1f / 6);
                }
            }
            dst.AddRange(src);
            vh.Clear();
            vh.AddUIVertexTriangleStream(dst);
        }

        static void Copy(Vector2 off, Color c, float w)
        {
            for (var i = 0; i < src.Count; i++)
            {
                var v = src[i];
                v.position += (Vector3)off;
                v.color = new Color(c.r, c.g, c.b, c.a * w * v.color.a / 255f);
                dst.Add(v);
            }
        }

        void LateUpdate()
        {
            if (wide.Count == 0) return;
            if (!inkSet || !graphic.enabled)
            {
                if (cloud) cloud.enabled = false;
                return;
            }
            if (!cloud || inkMin != shownMin || inkMax != shownMax) Build();
            if (!cloud) return;
            cloud.enabled = true;
            // сосед лежит под надписью и повторяет её место, размер и прозрачность
            var rt = cloud.rectTransform;
            var me = (RectTransform)transform;
            rt.localScale = me.localScale;
            rt.localRotation = me.localRotation;
            rt.position = me.TransformPoint(cloudMin + rt.sizeDelta / 2);
            // прозрачность самой надписи и её CanvasGroup (проявление RiseIn висит на надписи, а сосед под ним не лежит)
            var c = cloud.color;
            var cg = GetComponent<CanvasGroup>();
            c.a = graphic.color.a * (cg ? cg.alpha : 1);
            cloud.color = c;
        }

        void Build()
        {
            shownMin = inkMin; shownMax = inkMax;
            var smax = 0f;
            foreach (var l in wide) smax = Mathf.Max(smax, l.Sigma);
            var m = 3 * smax;
            var lo = inkMin - Vector2.one * m;
            var size = inkMax - inkMin + Vector2.one * (2 * m);
            const float k = 2;   // точек надписи на точку картинки
            int tw = Mathf.Clamp(Mathf.CeilToInt(size.x / k), 2, 512), th = Mathf.Clamp(Mathf.CeilToInt(size.y / k), 2, 512);
            if (!tex || tex.width != tw || tex.height != th)
            {
                if (tex) Destroy(tex);
                tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            var fx = new float[wide.Count][];
            var fy = new float[wide.Count][];
            for (var i = 0; i < wide.Count; i++)
            {
                var l = wide[i];
                fx[i] = Profile(tw, size.x / tw, lo.x, inkMin.x + l.Off.x, inkMax.x + l.Off.x, l.Sigma);
                fy[i] = Profile(th, size.y / th, lo.y, inkMin.y + l.Off.y, inkMax.y + l.Off.y, l.Sigma);
            }
            var px = new Color32[tw * th];
            for (var y = 0; y < th; y++)
                for (var x = 0; x < tw; x++)
                {
                    // слои кладутся друг на друга: снизу последний
                    float a = 0, r = 0, g = 0, b = 0;
                    for (var i = wide.Count - 1; i >= 0; i--)
                    {
                        var s = Ink * wide[i].C.a * fx[i][x] * fy[i][y];
                        var c = wide[i].C;
                        r = r * (1 - s) + c.r * s; g = g * (1 - s) + c.g * s; b = b * (1 - s) + c.b * s;
                        a = a * (1 - s) + s;
                    }
                    px[y * tw + x] = a > 0.0001f ? new Color(r / a, g / a, b / a, a) : new Color(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            if (!cloud)
            {
                cloud = Ui.Node(name + " glow", transform.parent).gameObject.AddComponent<RawImage>();
                cloud.raycastTarget = false;
                cloud.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                cloud.transform.SetSiblingIndex(transform.GetSiblingIndex());
                var rt = cloud.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            }
            cloud.texture = tex;
            cloud.rectTransform.sizeDelta = size;
            cloudMin = lo;
        }

        // размытие отрезка [a, b] по Гауссу с σ в точках картинки (n штук по step, первая начинается с lo)
        static float[] Profile(int n, float step, float lo, float a, float b, float sigma)
        {
            var f = new float[n];
            var q = 1 / (sigma * 1.41421356f);
            for (var i = 0; i < n; i++)
            {
                var x = lo + (i + 0.5f) * step;
                f[i] = 0.5f * (Erf((x - a) * q) - Erf((x - b) * q));
            }
            return f;
        }

        // функция ошибок (Абрамовиц и Стиган 7.1.26, точность 1,5e-7)
        internal static float Erf(float x)
        {
            var s = Mathf.Sign(x);
            x = Mathf.Abs(x);
            var t = 1 / (1 + 0.3275911f * x);
            var y = 1 - ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t * Mathf.Exp(-x * x);
            return s * y;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (cloud) cloud.enabled = false;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (cloud) Destroy(cloud.gameObject);
            if (tex) Destroy(tex);
        }
    }
}
