// Анимации по ключевым кадрам, как @keyframes в css/style.css веб-версии: те же доли времени, значения и
// плавность между кадрами (у CSS по умолчанию ease = cubic-bezier(.25, .1, .25, 1) на каждом отрезке).
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public static class Anim
    {
        /// <summary>Плавность ease из CSS: cubic-bezier(.25, .1, .25, 1).</summary>
        public static float Ease(float t) => Bezier(0.25f, 0.1f, 0.25f, 1f, t);
        /// <summary>ease-out из CSS: cubic-bezier(0, 0, .58, 1).</summary>
        public static float EaseOut(float t) => Bezier(0f, 0f, 0.58f, 1f, t);
        /// <summary>ease-in-out из CSS: cubic-bezier(.42, 0, .58, 1).</summary>
        public static float EaseInOut(float t) => Bezier(0.42f, 0f, 0.58f, 1f, t);

        public static float Bezier(float x1, float y1, float x2, float y2, float x)
        {
            if (x <= 0) return 0;
            if (x >= 1) return 1;
            // ищем параметр кривой, при котором её x равен нужной доле времени
            float lo = 0, hi = 1, u = x;
            for (var i = 0; i < 14; i++)
            {
                var cx = 3 * (1 - u) * (1 - u) * u * x1 + 3 * (1 - u) * u * u * x2 + u * u * u;
                if (cx < x) lo = u; else hi = u;
                u = (lo + hi) / 2;
            }
            return 3 * (1 - u) * (1 - u) * u * y1 + 3 * (1 - u) * u * u * y2 + u * u * u;
        }

        /// <summary>Значение по ключевым кадрам: at — доли времени по возрастанию (первая 0, последняя 1), v — значения.</summary>
        public static float Key(float p, float[] at, float[] v, Func<float, float> ease = null)
        {
            if (p <= at[0]) return v[0];
            for (var i = 1; i < at.Length; i++)
            {
                if (p > at[i]) continue;
                var k = (p - at[i - 1]) / Mathf.Max(1e-5f, at[i] - at[i - 1]);
                return Mathf.LerpUnclamped(v[i - 1], v[i], (ease ?? Ease)(k));
            }
            return v[v.Length - 1];
        }

        /// <summary>Проигрывает dur секунд, вызывая step с долей 0..1. start — с какой секунды начать (анимация уже шла).</summary>
        public static Coroutine Run(MonoBehaviour host, float dur, Action<float> step, float delay = 0, float start = 0, Action done = null)
            => host && host.isActiveAndEnabled ? host.StartCoroutine(Play(dur, step, delay, start, done)) : null;

        static IEnumerator Play(float dur, Action<float> step, float delay, float start, Action done)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            for (var t = start; t < dur; t += Time.deltaTime)
            {
                step(t / dur);
                yield return null;
            }
            step(1);
            done?.Invoke();
        }

        /// <summary>Переносит точку опоры в середину, не сдвигая сам элемент: размер и поворот идут от центра, как в CSS.</summary>
        public static void Center(RectTransform rt)
        {
            if (!rt) return;
            var d = new Vector2((0.5f - rt.pivot.x) * rt.sizeDelta.x, (0.5f - rt.pivot.y) * rt.sizeDelta.y);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += d;
        }

        /// <summary>Подскок размера по ключевым кадрам (chgpop, itpop, engain и т. п.).</summary>
        public static void Scale(MonoBehaviour host, RectTransform rt, float dur, float[] at, float[] scale, float start = 0)
        {
            if (!rt) return;
            Run(host, dur, p => { if (rt) rt.localScale = Vector3.one * Key(p, at, scale); }, 0, start);
        }
    }

    /// <summary>Покачивание вверх-вниз (bob в style.css): на amp точек за period секунд и обратно.</summary>
    public sealed class Bob : MonoBehaviour
    {
        public float Amp = 4, Period = 1.4f;
        /// <summary>Нижняя точка (ниже исходного места), сдвиг по времени в секундах и плавность ease-in-out вместо ease.</summary>
        public float Low, Phase;
        public bool InOut;
        float t, last, baseY;
        bool have;

        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            var y = rt.anchoredPosition.y;
            // строку мог переставить макет: тогда берём новое место за исходное
            if (!have || Mathf.Abs(y - (baseY + last)) > 0.01f) { baseY = y; have = true; }
            t += Time.deltaTime;
            var k = Mathf.PingPong((t + Phase) / Period, 1);
            last = Mathf.Lerp(-Low, Amp, InOut ? Anim.EaseInOut(k) : Anim.Ease(k));
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY + last);
        }
    }

    /// <summary>Появление снизу (rise в style.css): элемент поднимается на 40 точек и проявляется.
    /// Сдвиг добавляется к месту, которое задал макет, поэтому работает и внутри колонок и строк.</summary>
    /// <summary>Плавный переход с прежнего места, размера и наклона на нынешние за Dur секунд (transition: transform в CSS).</summary>
    public sealed class Glide : MonoBehaviour
    {
        public float Dur = 0.18f;
        Vector2 at0, at1;
        Vector3 sc0, sc1;
        Quaternion r0, r1;
        float t;

        public void From(Vector2 at, Vector3 scale, Quaternion rot)
        {
            var rt = (RectTransform)transform;
            at0 = at; sc0 = scale; r0 = rot;
            at1 = rt.anchoredPosition; sc1 = rt.localScale; r1 = rt.localRotation;
            Apply(0);
        }

        void Apply(float k)
        {
            var rt = (RectTransform)transform;
            rt.anchoredPosition = Vector2.LerpUnclamped(at0, at1, k);
            rt.localScale = Vector3.LerpUnclamped(sc0, sc1, k);
            rt.localRotation = Quaternion.SlerpUnclamped(r0, r1, k);
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (t >= Dur) { Apply(1); Destroy(this); return; }
            Apply(Anim.Ease(t / Dur));
        }
    }

    public sealed class RiseIn : MonoBehaviour
    {
        public float Dur = 0.4f, Delay, From = 40;
        float t, last, baseY;
        bool have;
        CanvasGroup cg;

        public static RiseIn On(Component c, float dur, float delay = 0)
        {
            var r = c.gameObject.AddComponent<RiseIn>();
            r.Dur = dur; r.Delay = delay;
            r.cg = c.gameObject.GetComponent<CanvasGroup>() ?? Ui.Cg(c.gameObject);
            r.cg.alpha = 0;
            return r;
        }

        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            var y = rt.anchoredPosition.y;
            if (!have || Mathf.Abs(y - (baseY + last)) > 0.01f) { baseY = y; have = true; }
            t += Time.unscaledDeltaTime;
            var k = Anim.Ease(Mathf.Clamp01((t - Delay) / Dur));
            last = -From * (1 - k);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY + last);
            if (cg) cg.alpha = k;
            if (t >= Delay + Dur)
            {
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY);
                if (cg) cg.alpha = 1;
                Destroy(this);
            }
        }
    }

    /// <summary>Дыхание прозрачности и размера туда-обратно (lowhp, rageglow в style.css): alternate с плавностью ease-in-out.</summary>
    public sealed class Breath : MonoBehaviour
    {
        public float From = 0.15f, To = 1, Period = 0.9f, ScaleFrom = 1, ScaleTo = 1, Phase;
        CanvasGroup cg;
        float t;

        public static Breath On(Component c, float from, float to, float period, float scaleFrom = 1, float scaleTo = 1)
        {
            var b = c.gameObject.AddComponent<Breath>();
            b.From = from; b.To = to; b.Period = period; b.ScaleFrom = scaleFrom; b.ScaleTo = scaleTo;
            b.cg = c.gameObject.GetComponent<CanvasGroup>() ?? Ui.Cg(c.gameObject);
            b.cg.blocksRaycasts = false;
            b.cg.interactable = false;
            b.Apply();
            return b;
        }

        void Update() { t += Time.unscaledDeltaTime; Apply(); }

        void Apply()
        {
            var k = Anim.EaseInOut(Mathf.PingPong((t + Phase) / Period, 1));
            if (cg) cg.alpha = Mathf.Lerp(From, To, k);
            if (ScaleFrom != ScaleTo) transform.localScale = Vector3.one * Mathf.Lerp(ScaleFrom, ScaleTo, k);
        }
    }

    /// <summary>Дыхание неподвижной фигуры (breathe в style.css): к середине круга чуть шире и ниже, от ног.</summary>
    public sealed class Squash : MonoBehaviour
    {
        public float Period = 2.6f, Amount = 0.02f;
        float t;

        void OnDisable() => transform.localScale = Vector3.one;

        void Update()
        {
            t += Time.deltaTime;
            var k = Anim.EaseInOut(Mathf.PingPong(t / (Period / 2), 1));
            transform.localScale = new Vector3(1 + Amount * k, 1 - Amount * k, 1);
        }
    }

    /// <summary>Пламя (flicker в style.css): размер от 1 до 1,12 и наклон от −3° до 3°, туда и обратно.</summary>
    public sealed class Wobble : MonoBehaviour
    {
        public float Period = 0.9f, Phase;
        float t;

        void OnDisable()
        {
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            var k = Anim.Ease(Mathf.PingPong((t + Phase) / Period, 1));
            transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.12f, k);
            transform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(3f, -3f, k));
        }
    }

    /// <summary>Мерцание света по кругу (lampglow в style.css): сначала проявляется за FadeIn секунд, потом дышит по ключевым кадрам.</summary>
    public sealed class Flicker : MonoBehaviour
    {
        static readonly float[] At = { 0f, 0.21f, 0.36f, 0.54f, 0.7f, 0.86f, 1f }, V = { 0.3f, 0.8f, 0.5f, 1f, 0.62f, 0.9f, 0.3f };
        public float Period = 3.4f, FadeIn = 0.5f, Phase;
        CanvasGroup cg;
        float t;

        public static Flicker On(Component c, float period, float fadeIn)
        {
            var f = c.gameObject.AddComponent<Flicker>();
            f.Period = period; f.FadeIn = fadeIn;
            f.cg = c.gameObject.GetComponent<CanvasGroup>() ?? Ui.Cg(c.gameObject);
            f.cg.blocksRaycasts = false;
            f.cg.interactable = false;
            f.cg.alpha = 0;
            return f;
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (!cg) return;
            // пока свет проявляется, он стоит на первом кадре мерцания (animation-delay у lampglow)
            // снегопад выключен в настройках (#app.calm): свет стоит ровно
            if (!Settings.Snow && t >= FadeIn) { cg.alpha = 1; return; }
            cg.alpha = t < FadeIn ? V[0] * Anim.EaseOut(t / FadeIn) : Anim.Key((t - FadeIn + Phase) % Period / Period, At, V, Anim.EaseInOut);
        }
    }

    /// <summary>Нарисованные кодом пятна света: круглое зарево и красные края экрана.</summary>
    public static class Glow
    {
        static readonly System.Collections.Generic.Dictionary<string, Sprite> made = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>Круглое пятно (radial-gradient closest-side): at — доли радиуса, a — прозрачность на них.</summary>
        public static Sprite Radial(string key, float[] at, float[] a)
        {
            if (made.TryGetValue(key, out var sp) && sp) return sp;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f);
                    px[y * n + x] = new Color(1, 1, 1, Anim.Key(Mathf.Clamp01(d), at, a, k => k));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return made[key] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Живой огонёк на рамке (v101 в style.css): ореол поверх нарисованного фонаря дышит, как фонари на фонах.
        /// x, y — середина ореола от левого верхнего угла parent; teal — бирюзовый фонарь красных кнопок.</summary>
        public static Image Lamp(Transform parent, float x, float y, float size, float period, float phase, bool teal = false)
        {
            const float d = 1.41421f;   // доли radial-gradient(circle) считаются до угла рамки
            var sp = teal ? Radial("uiteal", new[] { 0f, 0.38f * d, 0.7f * d, 1f }, new[] { 0.55f, 0.26f, 0f, 0f })
                : Radial("uilamp", new[] { 0f, 0.38f * d, 0.7f * d, 1f }, new[] { 0.6f, 0.26f, 0f, 0f });
            var img = Ui.Img("lampglow", parent, sp, teal ? new Color32(140, 240, 228, 255) : new Color32(255, 200, 118, 255));
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(size, size);
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var f = Flicker.On(img, period, 0);
            f.Phase = phase;
            return img;
        }

        /// <summary>Свечение кнопки конца хода (.btn.end::after): бирюзовый овал.</summary>
        public static Sprite EndGlow => Radial("endglow", new[] { 0f, 0.68f, 1f }, new[] { 0.62f, 0.3f, 0f });

        /// <summary>Окошко таблички пути (#app.skin .enc: radial-gradient(ellipse at 50% 40%, #3a4468, #161a2b 78%) content-box):
        /// эллипс до дальнего угла — полуоси ширина/√2 и 0,6·√2 высоты, поэтому в долях окошка картинка одна на любой размер.</summary>
        public static Sprite EncWindow
        {
            get
            {
                if (made.TryGetValue("encwin", out var sp) && sp) return sp;
                const int w = 48, h = 96;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[w * h];
                Color c0 = new Color32(0x3A, 0x44, 0x68, 0xFF), c1 = new Color32(0x16, 0x1A, 0x2B, 0xFF);
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w - 0.5f, v = 1 - (y + 0.5f) / h - 0.4f;   // v сверху вниз, как в CSS
                        var d = Mathf.Sqrt(2 * u * u + v * v / 0.72f);
                        px[y * w + x] = Color.Lerp(c0, c1, Mathf.Clamp01(d / 0.78f));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return made["encwin"] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>Бирюзовый огонёк на фонаре таблички пути (#app.skin .enc::after): radial-gradient(circle,
        /// rgba(190, 255, 244, .6) 0, rgba(96, 228, 214, .28) 38%, прозрачно 70%) — доли до угла квадрата, цвет меняется по пути.</summary>
        public static Sprite EncLamp => Tinted("enclamp", new[] { 0f, 0.38f, 0.7f },
            new[] { new Color(190 / 255f, 1f, 244 / 255f, 0.6f), new Color(96 / 255f, 228 / 255f, 214 / 255f, 0.28f), Color.clear }, 1.41421f);

        /// <summary>Цветное пятно света (radial-gradient closest-side с цветными точками, at — доли радиуса, at[0] = 0).
        /// Переход в CSS идёт по цвету, умноженному на прозрачность; reach — во сколько раз 100% дальше края картинки (√2 — до угла).
        /// Растянутая по сторонам картинка даёт эллипс (radial-gradient(ellipse rx ry)).</summary>
        public static Sprite Tinted(string key, float[] at, Color[] c, float reach = 1)
        {
            if (made.TryGetValue(key, out var sp) && sp) return sp;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            var pre = new Vector4[c.Length];
            for (var i = 0; i < c.Length; i++) pre[i] = new Vector4(c[i].r * c[i].a, c[i].g * c[i].a, c[i].b * c[i].a, c[i].a);
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f) / reach;
                    var v = pre[pre.Length - 1];
                    for (var i = 1; i < at.Length; i++)
                        if (d <= at[i]) { v = Vector4.Lerp(pre[i - 1], pre[i], (d - at[i - 1]) / (at[i] - at[i - 1])); break; }
                    px[y * n + x] = v.w > 0.0001f ? new Color(v.x / v.w, v.y / v.w, v.z / v.w, v.w) : new Color(0, 0, 0, 0);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return made[key] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Дышащий свет над нарисованным фонарём (lampglow, меняется только прозрачность) поверх всего в parent, вне раскладки.
        /// at — середина в долях parent от левого верхнего угла, off — сдвиг вправо и вниз, size — ширина и высота пятна.
        /// phase — минус animation-delay, секунды.</summary>
        public static Image Breath(Transform parent, Sprite sp, Vector2 at, Vector2 off, Vector2 size, float period, float phase)
        {
            var img = Ui.Img("lampglow", parent, sp, Color.white);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(at.x, 1 - at.y);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(off.x, -off.y);
            rt.sizeDelta = size;
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Flicker.On(img, period, 0).Phase = phase;
            return img;
        }

        /// <summary>Тёплый фонарь над пергаментом события, разговора, вступления и финалов (v109, :is(.ev-box, .page)::before):
        /// круг 104·s с серединой на 19·s выше верхнего края плашки, по центру; lampglow 4,7 с со сдвигом −1,3 с. s — масштаб рамки.</summary>
        public static Image ParchLamp(RectTransform box, float s = 0.47f)
        {
            var sp = Tinted("parchlamp", new[] { 0f, 0.45f, 1f },
                new[] { new Color(1f, 220 / 255f, 150 / 255f, 0.5f), new Color(1f, 180 / 255f, 90 / 255f, 0.24f), new Color(1f, 150 / 255f, 50 / 255f, 0) });
            return Breath(box, sp, new Vector2(0.5f, 0), new Vector2(0, -19 * s), new Vector2(104 * s, 104 * s), 4.7f, 1.3f);
        }

        /// <summary>Бирюзовый фонарик слева у строки лавки и трофея босса (v109, :is(.svc, .brelic)::before): круг 66·s,
        /// середина на 7·s от левого края и на 7 ниже середины строки. nth — номер строки в списке с 1: чётные дышат 5,3 с
        /// со сдвигом −2,1 с, каждая третья со сдвигом −3,4 с, остальные 4,5 с без сдвига.</summary>
        public static Image RowLamp(RectTransform row, int nth, float s = 0.41f)
        {
            var sp = Tinted("rowlamp", new[] { 0f, 0.5f, 1f },
                new[] { new Color(150 / 255f, 250 / 255f, 232 / 255f, 0.42f), new Color(90 / 255f, 226 / 255f, 210 / 255f, 0.2f), new Color(70 / 255f, 210 / 255f, 200 / 255f, 0) });
            var period = nth % 2 == 0 ? 5.3f : 4.5f;
            var phase = nth % 3 == 0 ? 3.4f : nth % 2 == 0 ? 2.1f : 0f;
            return Breath(row, sp, new Vector2(0, 0.5f), new Vector2(7 * s, 7), new Vector2(66 * s, 66 * s), period, phase);
        }

        /// <summary>Ровный переход сверху вниз: сверху прозрачно, снизу плотно.</summary>
        public static Sprite Ramp
        {
            get
            {
                if (made.TryGetValue("ramp", out var sp) && sp) return sp;
                const int n = 32;
                var tex = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n];
                for (var y = 0; y < n; y++) px[y] = new Color(1, 1, 1, 1 - (y + 0.5f) / n);
                tex.SetPixels32(px);
                tex.Apply();
                return made["ramp"] = Sprite.Create(tex, new Rect(0, 0, 1, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>Края сцены чуть темнее середины (#app::before, v98): овал 88%×70% с центром на 40% высоты,
        /// до 52% радиуса прозрачно, к краю овала темнеет. Картинка под экран 400×860.</summary>
        public static Sprite Vignette
        {
            get
            {
                if (made.TryGetValue("vig", out var sp) && sp) return sp;
                const int w = 100, h = 215;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[w * h];
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w, v = 1 - (y + 0.5f) / h;   // v — доля высоты от верха
                        var d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) / (0.88f * 0.88f) + (v - 0.4f) * (v - 0.4f) / (0.7f * 0.7f));
                        px[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01((d - 0.52f) / 0.48f));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return made["vig"] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>Затемнение краёв поверх фона host: неподвижный слой над картинкой, под фигурами и интерфейсом.</summary>
        public static Image VignetteOn(RectTransform host)
        {
            var img = Ui.Img("vig", host, Vignette, new Color32(6, 10, 30, 107));   // --vig: .42
            img.raycastTarget = false;
            img.rectTransform.Fill();
            return img;
        }

        /// <summary>Темнота вокруг портрета павшего героя (#screen[data-fallen]::after): светло в 50 точках, дальше 240 темно.</summary>
        public static Sprite Fallen => Radial("fallen", new[] { 0f, 50f / 900f, 240f / 900f, 1f }, new[] { 0f, 0f, 1f, 1f });

        /// <summary>Свет внутри шара энергии (.energy::before): бирюзовое кольцо у стекла.</summary>
        public static Sprite Orb => Radial("orb", new[] { 0f, 0.24f, 0.46f, 0.58f, 0.66f, 1f }, new[] { 0f, 0f, 0.3f, 0.5f, 0f, 0f });
        /// <summary>Облако дымки: плотное в середине, сходит на нет к 70% радиуса.</summary>
        public static Sprite Cloud => Radial("cloud", new[] { 0f, 0.7f, 1f }, new[] { 1f, 0f, 0f });

        /// <summary>Полоса дымки (linear-gradient: 0 на 30%, .16 на 66%, 0 на 96% сверху вниз).</summary>
        public static Sprite Band
        {
            get
            {
                if (made.TryGetValue("band", out var sp) && sp) return sp;
                const int n = 64;
                var tex = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n];
                for (var y = 0; y < n; y++)
                {
                    var t = 1 - (y + 0.5f) / n;   // 0 сверху
                    px[y] = new Color(1, 1, 1, Anim.Key(t, new[] { 0f, 0.3f, 0.66f, 0.96f, 1f }, new[] { 0f, 0f, 0.16f, 0f, 0f }, k => k));
                }
                tex.SetPixels32(px);
                tex.Apply();
                return made["band"] = Sprite.Create(tex, new Rect(0, 0, 1, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>Блик по карте: полоса, яркая посередине и тающая к обоим краям.</summary>
        public static Sprite Sheen
        {
            get
            {
                if (made.TryGetValue("sheen", out var sp) && sp) return sp;
                const int n = 32;
                var tex = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n];
                for (var y = 0; y < n; y++) px[y] = new Color(1, 1, 1, 1 - Mathf.Abs((y + 0.5f) / n * 2 - 1));
                tex.SetPixels32(px);
                tex.Apply();
                return made["sheen"] = Sprite.Create(tex, new Rect(0, 0, 1, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        /// <summary>Зарево ярости босса (.enemy.rage::after).</summary>
        public static Sprite Rage => Radial("rage", new[] { 0f, 0.55f, 0.82f, 1f }, new[] { 0.9f, 0.55f, 0.18f, 0f });
        /// <summary>Свет из-под крышки сундука: яркая середина и мягкий край.</summary>
        public static Sprite Slit => Radial("slit", new[] { 0f, 0.42f, 1f }, new[] { 1f, 0.6f, 0f });
        public static Sprite Column => Radial("column", new[] { 0f, 0.55f, 1f }, new[] { 0.6f, 0.26f, 0f });

        /// <summary>Края экрана (box-shadow: inset 0 0 70px 14px): плотно у кромки и сходит на нет к 49-й точке. Картинка под экран 400×860.</summary>
        public static Sprite Edges
        {
            get
            {
                if (made.TryGetValue("edges", out var sp) && sp) return sp;
                const int w = 100, h = 215;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[w * h];
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        var d = Mathf.Min(Mathf.Min(x + 0.5f, w - x - 0.5f), Mathf.Min(y + 0.5f, h - y - 0.5f)) * 4f;
                        px[y * w + x] = new Color(1, 1, 1, 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-21, 49, d)));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return made["edges"] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
        }
    }
}
