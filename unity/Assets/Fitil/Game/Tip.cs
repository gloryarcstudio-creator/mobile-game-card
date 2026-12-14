// Подсказка к значку (showTip в game.js): нажатие на намерение врага, статус, чары или лампу показывает
// плашку с пояснением у самого значка. Висит столько, сколько нужно на чтение, и закрывается следующим касанием.
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public sealed class Tip : MonoBehaviour
    {
        static readonly Color Bg = new Color32(15, 18, 30, 255);
        static readonly Color Ink = new Color32(0xF1, 0xEA, 0xD8, 0xFF);
        static readonly Color WebGold = new Color32(0xD8, 0xA9, 0x4A, 0xFF);   // --gold
        static Tip open;

        CanvasGroup group;
        RectTransform target;
        float age, life;
        Vector3 home;
        Vector2 size;

        /// <summary>Убрать подсказку. true — она была на экране.</summary>
        public static bool Close()
        {
            var was = (bool)open;
            if (open) Destroy(open.gameObject);
            open = null;
            return was;
        }

        /// <summary>Показать подсказку у значка target. title — заголовок (название статуса), может быть пустым.</summary>
        public static void Show(RectTransform target, string text, string title = null)
        {
            Close();
            if (!target || string.IsNullOrEmpty(text) || !Boot.Instance) return;
            var top = Boot.Instance.Top;
            var box = Ui.Node("tip", top);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0, 1);

            // .tipb (border-box): кайма 2 --gold внутри плашки со скруглением 11, поля 8 13 9, ширина 120–300,
            // тень 0 6px 16px rgba(0,0,0,.55); строки 15.5px × 1.22. Было: светлая кайма 1.6 снаружи (Outline),
            // плашка на 4 ниже веба (строка короче 18.9) и без тени
            var shade = Ui.Img("shade", box, Ui.Soft, new Color(0, 0, 0, 0.55f));
            shade.raycastTarget = false;
            shade.type = Image.Type.Sliced;
            const float band = 16 * 1.25f;
            shade.pixelsPerUnitMultiplier = 16f / band;
            var arrow = Ui.Img("arrow", box, null, WebGold);
            var plate = Ui.Round("plate", box, Bg).Radius(11);
            var rt = plate.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = Vector2.zero;
            var rim = Ui.Rim("rim", rt, WebGold, 11, 2);
            rim.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rim.rectTransform.Fill();
            rt.Column(3, TextAnchor.UpperLeft, 15, 15, 10, 11);
            Text head = null;
            if (!string.IsNullOrEmpty(title)) head = Ui.Label("b", rt, title, 17, Ui.GoldHi, TextAnchor.UpperLeft, true);
            var body = Ui.Label("t", rt, text, 15, Ink, TextAnchor.UpperLeft).Css(15.5f);
            // ширина по тексту (ширины Chrome): от 90 до 270 (120–300 в веб-версии вместе с полями и каймой)
            var w = Mathf.Clamp(Mathf.Max(body.preferredWidth, head ? head.preferredWidth : 0) + 0.02f, 90, 270);
            body.Lines(1.22f, w);   // рамка ровно на строки 18.9
            body.alignment = TextAnchor.MiddleLeft;
            if (head) head.Pref(w);
            var fit = plate.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            var size = rt.rect.size;
            box.sizeDelta = size;
            var srt = shade.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0, 1);
            srt.pivot = new Vector2(0, 1);
            srt.sizeDelta = size + new Vector2(2 * band * 0.707f, 2 * band * 0.707f);
            srt.anchoredPosition = new Vector2(-band * 0.707f, band * 0.707f - 6);

            // где значок — в координатах верхнего слоя
            var c = new Vector3[4];
            target.GetWorldCorners(c);
            Vector2 lo = top.InverseTransformPoint(c[0]);
            Vector2 hi = top.InverseTransformPoint(c[2]);
            var area = top.rect;
            var cx = (lo.x + hi.x) / 2;
            var left = Mathf.Max(area.xMin + 8, Mathf.Min(area.xMax - 8 - size.x, cx - size.x / 2));
            // под значком, если там хватает места и значок в верхней половине (или сверху места нет)
            var fitsBelow = lo.y - 10 - size.y > area.yMin + 8;
            var fitsAbove = hi.y + 10 + size.y < area.yMax - 8;
            var below = fitsBelow && ((lo.y + hi.y) / 2 > area.center.y || !fitsAbove);
            box.localPosition = new Vector3(left, below ? lo.y - 10 : hi.y + 10 + size.y, 0);

            // стрелка (.tipb::before): квадрат 12 с каймой 2 сверху и слева, повёрнут на 45°, середина на внешнем крае
            // плашки и на 1 правее --ax; тёмная часть (10) сдвинута внутрь на √2 и закрывает кайму плашки
            var ax = Mathf.Clamp(cx - left, 16, size.x - 16) + 1;
            var ay = below ? 0 : -size.y;
            Diamond(arrow.rectTransform, ax, ay, 12);
            var inner = Ui.Img("arrow2", rt, null, Bg);
            inner.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Diamond(inner.rectTransform, ax, ay + (below ? -1.41f : 1.41f), 10);

            open = box.gameObject.AddComponent<Tip>();
            open.group = Ui.Cg(box.gameObject);
            open.group.blocksRaycasts = false;
            open.group.interactable = false;
            open.group.alpha = 0;
            open.life = Mathf.Min(7f, 2.2f + (text.Length + (title ?? "").Length) * 0.045f);
            open.target = target;
            open.home = box.localPosition;
            open.size = size;
            open.Grow(0);
        }

        static void Diamond(RectTransform d, float x, float y, float size)
        {
            d.anchorMin = d.anchorMax = new Vector2(0, 1);
            d.pivot = new Vector2(0.5f, 0.5f);
            d.sizeDelta = new Vector2(size, size);
            d.anchoredPosition = new Vector2(x, y);
            d.localRotation = Quaternion.Euler(0, 0, 45);
        }

        void Update()
        {
            age += Time.unscaledDeltaTime;
            Grow(Anim.EaseOut(Mathf.Clamp01(age / 0.16f)));
            // значок исчез (экран сменился, статус сняли) — подсказка над пустым местом не висит
            if (age > life || Input.GetMouseButtonDown(0) || !target || !target.gameObject.activeInHierarchy) Close();
        }

        /// <summary>tipin: плашка проявляется и вырастает из 0,86 от своей середины (точка опоры у неё в левом верхнем углу).</summary>
        void Grow(float k)
        {
            if (group) group.alpha = k;
            var s = Mathf.Lerp(0.86f, 1f, k);
            transform.localScale = new Vector3(s, s, 1);
            transform.localPosition = home + new Vector3(size.x / 2 * (1 - s), -size.y / 2 * (1 - s), 0);
        }

        void OnDestroy()
        {
            if (open == this) open = null;
        }
    }
}
