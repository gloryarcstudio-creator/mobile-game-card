// Анимации по ключевым кадрам, как @keyframes в css/style.css веб-версии: те же доли времени, значения и
// плавность между кадрами (у CSS по умолчанию ease = cubic-bezier(.25, .1, .25, 1) на каждом отрезке).
using System;
using System.Collections;
using UnityEngine;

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
            r.cg = c.gameObject.GetComponent<CanvasGroup>() ?? c.gameObject.AddComponent<CanvasGroup>();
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
}
