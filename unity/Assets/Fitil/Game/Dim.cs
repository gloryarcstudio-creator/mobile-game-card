using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    /// <summary>filter: grayscale(Gray) brightness(Bright) на цветах вершин: текст карты, которую нельзя разыграть (.card.inhand.nope).
    /// Цвет надписи (Text.color) не меняется, поэтому цветные числа описания (&lt;color&gt;) тускнеют вместе с остальным текстом.</summary>
    [DisallowMultipleComponent]
    public sealed class Dim : BaseMeshEffect
    {
        public float Gray = 0.6f, Bright = 0.75f;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            var v = new UIVertex();
            for (var i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                Color c = v.color;
                var l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                c.r = Mathf.Lerp(c.r, l, Gray) * Bright;
                c.g = Mathf.Lerp(c.g, l, Gray) * Bright;
                c.b = Mathf.Lerp(c.b, l, Gray) * Bright;
                v.color = c;
                vh.SetUIVertex(v, i);
            }
        }
    }
}
