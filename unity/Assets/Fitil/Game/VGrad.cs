using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    /// <summary>Переход цвета сверху вниз (CSS linear-gradient) поверх цвета картинки.
    /// Каждый прямоугольник сетки (у картинки, растянутой по краям, их девять) режется по точкам перехода,
    /// поэтому переход точный и у скруглённой плашки. Stops — доли высоты сверху, по возрастанию;
    /// две одинаковые точки дают резкую границу (светлая кромка inset box-shadow).</summary>
    [DisallowMultipleComponent]
    public sealed class VGrad : BaseMeshEffect
    {
        public float[] Stops;
        public Color[] Colors;

        static readonly List<UIVertex> src = new List<UIVertex>(), dst = new List<UIVertex>();
        static readonly List<float> cuts = new List<float>();

        public static VGrad On(Graphic g, float[] stops, params Color[] colors)
        {
            var v = g.GetComponent<VGrad>();
            if (!v) v = g.gameObject.AddComponent<VGrad>();
            v.Stops = stops;
            v.Colors = colors;
            g.SetVerticesDirty();
            return v;
        }

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xFF), (byte)(rgb & 0xFF), 0xFF);

        /// <summary>Здоровье на панели героя (#app.skin .herobar .hpbar .fill): #ff7a66 → #c2302a 60% → #8e1f1c
        /// и светлая кромка в одну точку сверху (inset 0 1px 0 rgba(255, 220, 200, .45)).</summary>
        public static void HeroHp(Graphic g, float h)
        {
            Color c0 = Hex(0xFF7A66), c1 = Hex(0xC2302A), c2 = Hex(0x8E1F1C), hl = new Color(1f, 220 / 255f, 200 / 255f, 1f);
            var k = 1f / Mathf.Max(1f, h);
            var under = Color.Lerp(c0, c1, k / 0.6f);
            g.color = Color.white;
            On(g, new[] { 0f, k, k, 0.6f, 1f }, Color.Lerp(c0, hl, 0.45f), Color.Lerp(under, hl, 0.45f), under, c1, c2);
        }

        /// <summary>Здоровье врага (.ehp .fill): linear-gradient(#ff6a5a, #b82d28).</summary>
        public static void EnemyHp(Graphic g)
        {
            g.color = Color.white;
            On(g, new[] { 0f, 1f }, Hex(0xFF6A5A), Hex(0xB82D28));
        }

        /// <summary>Светлый след убывающего здоровья (.trail): linear-gradient(#fff3d6, #ffc98a).</summary>
        public static void Trail(Graphic g)
        {
            g.color = Color.white;
            On(g, new[] { 0f, 1f }, Hex(0xFFF3D6), Hex(0xFFC98A));
        }

        Color Eval(float t, float mid)
        {
            var n = Stops.Length;
            if (mid <= Stops[0]) return Colors[0];
            for (var i = 0; i + 1 < n; i++)
            {
                float a = Stops[i], b = Stops[i + 1];
                if (b > a && mid >= a && mid <= b) return Color.Lerp(Colors[i], Colors[i + 1], (t - a) / (b - a));
            }
            return Colors[n - 1];
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Stops == null || Colors == null || Stops.Length < 2 || Stops.Length != Colors.Length) return;
            var r = ((RectTransform)transform).rect;
            if (r.height <= 0) return;
            src.Clear();
            dst.Clear();
            vh.GetUIVertexStream(src);
            for (var q = 0; q + 5 < src.Count; q += 6)
            {
                // прямоугольник из двух треугольников: левый нижний и правый верхний углы
                UIVertex lo = src[q], hi = src[q];
                for (var i = q + 1; i < q + 6; i++)
                {
                    var p = src[i].position;
                    if (p.x <= lo.position.x && p.y <= lo.position.y) lo = src[i];
                    if (p.x >= hi.position.x && p.y >= hi.position.y) hi = src[i];
                }
                float y0 = lo.position.y, y1 = hi.position.y;
                if (y1 - y0 < 0.0001f || hi.position.x - lo.position.x < 0.0001f) continue;
                float tTop = (r.yMax - y1) / r.height, tBot = (r.yMax - y0) / r.height;
                cuts.Clear();
                cuts.Add(tTop);
                foreach (var s in Stops) if (s > tTop && s < tBot) cuts.Add(s);
                cuts.Add(tBot);
                for (var k = 0; k + 1 < cuts.Count; k++)
                {
                    float ta = cuts[k], tb = cuts[k + 1];
                    if (tb - ta < 0.00001f) continue;
                    var mid = (ta + tb) / 2;
                    Strip(lo, hi, r.yMax - ta * r.height, r.yMax - tb * r.height, Eval(ta, mid), Eval(tb, mid));
                }
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(dst);
        }

        // полоса прямоугольника между высотами top и bottom; картинка и цвет вершин — по месту
        static void Strip(UIVertex lo, UIVertex hi, float top, float bottom, Color cTop, Color cBottom)
        {
            UIVertex V(float x, float y, Color c)
            {
                var v = lo;
                var fx = (x - lo.position.x) / (hi.position.x - lo.position.x);
                var fy = (y - lo.position.y) / (hi.position.y - lo.position.y);
                v.position = new Vector3(x, y, lo.position.z);
                var uv = lo.uv0;
                uv.x = Mathf.Lerp(lo.uv0.x, hi.uv0.x, fx);
                uv.y = Mathf.Lerp(lo.uv0.y, hi.uv0.y, fy);
                v.uv0 = uv;
                v.color = (Color32)((Color)lo.color * c);
                return v;
            }
            float x0 = lo.position.x, x1 = hi.position.x;
            UIVertex bl = V(x0, bottom, cBottom), tl = V(x0, top, cTop), tr = V(x1, top, cTop), br = V(x1, bottom, cBottom);
            dst.Add(bl); dst.Add(tl); dst.Add(tr);
            dst.Add(tr); dst.Add(br); dst.Add(bl);
        }
    }
}
