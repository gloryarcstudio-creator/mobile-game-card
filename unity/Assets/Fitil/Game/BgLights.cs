// Живой свет на нарисованных фонах (LIGHTS и .bg-lights в веб-версии): мягкие ореолы поверх фонарей и окон дышат,
// вокруг солнца медленно поворачивается веер лучей, у луны холодный ореол, над костром взлетают искры.
// Меняются только прозрачность и место. Снегопад выключен в настройках: свет стоит ровно, искр нет.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fitil.Game
{
    public sealed class BgLights : MonoBehaviour
    {
        // [x, y, радиус, вид] на экране 400×860 без сдвига камеры; вид: ' ' фонарь, 'w' окно, 'f' костёр, 's' солнце, 'm' луна
        static readonly Dictionary<string, (float x, float y, float r, char kind)[]> Lights = new Dictionary<string, (float, float, float, char)[]>
        {
            ["bg_stage1_town_day"] = new[] { (362f, 592f, 22f, 'w'), (10, 572, 20, 'w'), (104, 125, 84, 's') },
            ["bg_stage1_town_mid"] = new[] { (58f, 467f, 40f, ' '), (355, 598, 22, 'w'), (8, 575, 18, 'w'), (116, 191, 104, 's') },
            ["bg_stage1_town_sunset"] = new[] { (41f, 432f, 38f, ' '), (181, 425, 36, ' '), (303, 432, 36, ' '), (360, 585, 24, 'w'), (390, 492, 20, ' '), (249, 432, 96, 's') },
            ["bg_stage2_outskirts_start"] = new[] { (120f, 467f, 40f, ' '), (290, 493, 28, ' '), (348, 537, 22, 'w'), (58, 455, 20, 'w') },
            ["bg_stage2_outskirts_mid"] = new[] { (83f, 470f, 34f, ' '), (312, 478, 30, ' '), (179, 480, 30, 'w') },
            ["bg_stage2_outskirts_night"] = new[] { (70f, 492f, 40f, ' '), (332, 515, 40, ' '), (163, 515, 36, 'w') },
            ["bg_final_house"] = new[] { (107f, 507f, 34f, ' '), (297, 497, 34, ' '), (177, 492, 40, 'w') },
            ["bg_title"] = new[] { (82f, 545f, 36f, ' '), (278, 572, 34, ' '), (30, 515, 22, 'w'), (338, 637, 22, 'w'), (380, 637, 22, 'w'), (153, 449, 104, 's') },
            ["scene_campfire"] = new[] { (210f, 585f, 95f, 'f'), (290, 248, 46, ' '), (22, 345, 34, 'w'), (392, 340, 30, 'w'), (91, 117, 70, 'm') },
            ["scene_meet"] = new[] { (243f, 268f, 46f, ' '), (335, 318, 30, 'w'), (40, 478, 26, 'w'), (107, 148, 64, 'm') },
            ["scene_shop"] = new[] { (66f, 205f, 44f, ' '), (392, 165, 20, ' ') },
        };

        // lampglow и fireglow из style.css
        static readonly float[] LampAt = { 0f, 0.21f, 0.36f, 0.54f, 0.7f, 0.86f, 1f }, LampV = { 0.3f, 0.8f, 0.5f, 1f, 0.62f, 0.9f, 0.3f };
        static readonly float[] FireAt = { 0f, 0.14f, 0.29f, 0.46f, 0.61f, 0.8f, 1f }, FireV = { 0.5f, 0.95f, 0.62f, 1f, 0.55f, 0.9f, 0.5f };
        // emberrise: доли времени, путь вбок и вверх, размер и прозрачность искры
        static readonly float[] EmAt = { 0f, 0.32f, 0.62f, 1f }, EmX = { 0f, 0.6f, 0.25f, 1f }, EmY = { 0f, 0.42f, 0.72f, 1f }, EmS = { 1f, 0.9f, 0.72f, 0.35f };
        static readonly float[] EmOpAt = { 0f, 0.07f, 0.32f, 0.62f, 1f }, EmOp = { 0f, 1f, 1f, 0.8f, 0f };

        // радиус круга у radial-gradient(circle) идёт до угла рамки, поэтому доли из CSS умножены на √2
        const float D = 1.41421f;

        struct Halo { public Image img; public float[] at, v; public float period, phase; }
        struct Ember { public RectTransform rt; public Image img; public float sx, dx, up, t, d; }

        readonly List<Halo> halos = new List<Halo>();
        readonly List<Ember> embers = new List<Ember>();
        readonly List<Image> breath = new List<Image>();
        RectTransform rays, root, host;
        GroundBg ground;
        float age;

        /// <summary>Свет для фона art («bg/…») поверх host. ground — фон с камерой: ореолы едут вместе с картинкой.</summary>
        public static BgLights Make(RectTransform host, string art, GroundBg ground = null)
        {
            var key = art != null && art.StartsWith("bg/") ? art.Substring(3) : art;
            if (key == null || !Ui.Art(art)) return null;
            Lights.TryGetValue(key, out var list);
            if (list == null && !ground) return null;
            var rt = Ui.Node("lights", host);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(400, 860);
            var l = rt.gameObject.AddComponent<BgLights>();
            l.root = rt; l.host = host; l.ground = ground;
            if (ground) l.AddMist(key, ground.FeetPx);
            for (var i = 0; list != null && i < list.Length; i++) l.Add(list[i].x, list[i].y, list[i].r, list[i].kind, i);
            l.Place();
            l.Paint();
            return l;
        }

        Image Spot(Transform parent, string name, Sprite sprite, Color color, float x, float y, float r)
        {
            var img = Ui.Img(name, parent, sprite, color);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(2 * r, 2 * r);
            return img;
        }

        /// <summary>Дымка у земли за фигурой (#bg::before, v98): три мягких облака и полоса у линии ног, слой медленно ходит
        /// из стороны в сторону. Цвет и сила зависят от света сцены (data-light). Видна, пока на фоне кто-то стоит.</summary>
        void AddMist(string key, float feet)
        {
            Color32 c; float force;
            if (key.Contains("night") || key.Contains("final")) { c = new Color32(150, 168, 230, 255); force = 0.8f; }
            else if (key.Contains("outskirts")) { c = new Color32(214, 190, 226, 255); force = 0.55f; }
            else if (key.Contains("sunset")) { c = new Color32(255, 214, 190, 255); force = 1f; }
            else if (key.Contains("town_mid")) { c = new Color32(196, 190, 235, 255); force = 0.85f; }
            else { c = new Color32(236, 242, 255, 255); force = 1f; }
            mist = Ui.Node("mist", root);
            mist.anchorMin = mist.anchorMax = new Vector2(0, 1);
            mist.pivot = new Vector2(0, 1);
            mist.sizeDelta = new Vector2(560, 200);
            mistHome = new Vector2(-80, -(feet - 150));
            mist.anchoredPosition = mistHome;
            mistCg = mist.gameObject.AddComponent<CanvasGroup>();
            mistCg.blocksRaycasts = false;
            mistCg.alpha = 0;
            mistForce = force;
            var band = Ui.Img("band", mist, Glow.Band, c);
            band.raycastTarget = false;
            band.rectTransform.Fill();
            Cloud(c, 0.18f, 0.62f, 0.32f, 0.38f, 0.5f);
            Cloud(c, 0.74f, 0.56f, 0.38f, 0.32f, 0.44f);
            Cloud(c, 0.46f, 0.70f, 0.30f, 0.40f, 0.3f);
        }

        void Cloud(Color32 c, float cx, float cy, float rx, float ry, float a)
        {
            var img = Ui.Img("cloud", mist, Glow.Cloud, new Color(c.r / 255f, c.g / 255f, c.b / 255f, a));
            img.raycastTarget = false;
            img.rectTransform.Frac(cx - rx, cy - ry, rx * 2, ry * 2);
        }

        RectTransform mist;
        CanvasGroup mistCg;
        Vector2 mistHome;
        float mistForce;

        void Add(float x, float y, float r, char kind, int i)
        {
            if (kind == 's' || kind == 'm')
            {
                if (kind == 's') rays = Spot(root, "rays", Rays, new Color32(255, 236, 190, 255), x, y, r).rectTransform;
                var glow = kind == 's'
                    ? Spot(root, "sun", Glow.Radial("sun", new[] { 0f, 0.38f * D, 0.7f * D, 1f }, new[] { 0.5f, 0.2f, 0f, 0f }), new Color32(255, 228, 176, 255), x, y, r * 0.64f)
                    : Spot(root, "moon", Glow.Radial("moon", new[] { 0f, 0.4f * D, 0.7f * D, 1f }, new[] { 0.42f, 0.16f, 0f, 0f }), new Color32(200, 220, 255, 255), x, y, r);
                breath.Add(glow);
                return;
            }
            var sprite = kind == 'w' ? Glow.Radial("win", new[] { 0f, 0.4f * D, 0.7f * D, 1f }, new[] { 0.3f, 0.13f, 0f, 0f })
                : kind == 'f' ? Glow.Radial("fire", new[] { 0f, 0.4f * D, 0.7f * D, 1f }, new[] { 0.34f, 0.16f, 0f, 0f })
                : Glow.Radial("lamp", new[] { 0f, 0.36f * D, 0.7f * D, 1f }, new[] { 0.42f, 0.2f, 0f, 0f });
            var tint = kind == 'w' ? new Color32(255, 188, 98, 255) : kind == 'f' ? new Color32(255, 174, 82, 255) : new Color32(255, 200, 118, 255);
            halos.Add(new Halo
            {
                img = Spot(root, kind == 'w' ? "window" : kind == 'f' ? "fire" : "lamp", sprite, tint, x, y, r),
                at = kind == 'f' ? FireAt : LampAt, v = kind == 'f' ? FireV : LampV,
                period = kind == 'f' ? 1.5f : 3.7f + i * 1.37f % 2.1f, phase = i * 1.9f % 5f,
            });
            if (kind != 'f') return;
            // восемь искр со своим ходом (embersHTML): взлетают из пламени и гаснут
            var spark = Glow.Radial("ember", new[] { 0f, 0.16f * D, 0.3f * D, 0.7f * D, 1f }, new[] { 1f, 1f, 0.9f, 0f, 0f });
            for (var k = 0; k < 8; k++)
            {
                var img = Spot(root, "ember", spark, new Color32(255, 200, 110, 255), x, y - r * 0.42f, 4);
                embers.Add(new Ember
                {
                    rt = img.rectTransform, img = img, sx = k * 37 % 29 - 14, dx = k * 53 % 41 - 20, up = 96 + k * 47 % 60,
                    t = 2.6f + k * 0.83f % 1.9f, d = k * 1.31f % 4.3f,
                });
            }
        }

        void LateUpdate()
        {
            Place();
            age += Time.unscaledDeltaTime;
            Paint();
        }

        /// <summary>Ореолы лежат в точках макета 400×860 на самой картинке: слой растянут по ней и едет вместе с камерой.</summary>
        void Place()
        {
            if (!host || !root) return;
            var r = host.rect;
            float x0 = r.xMin, top = r.yMax, w = r.width, h = r.height;
            if (ground) ground.Frame(out x0, out top, out w, out h);
            root.anchoredPosition = new Vector2(x0 - r.center.x, top - r.center.y);
            root.localScale = new Vector3(w / 400f, h / 860f, 1);
        }

        void Paint()
        {
            var live = Settings.Snow;
            if (mist)
            {
                // проявляется за 0,9 с, когда на фоне кто-то встал; mistdrift: ±34 точки за 24 с туда и обратно
                var want = ground && ground.Standing ? mistForce : 0;
                mistCg.alpha = Mathf.MoveTowards(mistCg.alpha, want, Time.unscaledDeltaTime / 0.9f);
                mist.anchoredPosition = mistHome + new Vector2(live ? Mathf.Lerp(-34, 34, Anim.EaseInOut(Mathf.PingPong(age / 24f, 1))) : 0, 0);
            }
            foreach (var hl in halos)
            {
                if (!hl.img) continue;
                var c = hl.img.color;
                c.a = live ? Anim.Key((age + hl.phase) % hl.period / hl.period, hl.at, hl.v, Anim.EaseInOut) : 0.55f;
                hl.img.color = c;
            }
            // sunbreath: ореол солнца и луны дышит от 0,55 до 1 за 7 секунд и обратно
            foreach (var g in breath)
            {
                if (!g) continue;
                var c = g.color;
                c.a = live ? Mathf.Lerp(0.55f, 1f, Anim.EaseInOut(Mathf.PingPong(age / 7f, 1))) : 0.55f;
                g.color = c;
            }
            if (rays && live) rays.localRotation = Quaternion.Euler(0, 0, -3f * age);   // sunturn: круг за 120 секунд
            foreach (var e in embers)
            {
                if (!e.img) continue;
                var p = (age + e.d) % e.t / e.t;
                var c = e.img.color;
                c.a = live ? Anim.Key(p, EmOpAt, EmOp, k => k) : 0;
                e.img.color = c;
                if (!live) continue;
                e.rt.localPosition = new Vector3(e.sx + e.dx * Anim.Key(p, EmAt, EmX, k => k), e.up * Anim.Key(p, EmAt, EmY, k => k), 0) + Home(e);
                e.rt.localScale = Vector3.one * Anim.Key(p, EmAt, EmS, k => k);
            }
        }

        // место костра, откуда летят искры: запоминается при первом кадре
        readonly Dictionary<RectTransform, Vector3> homes = new Dictionary<RectTransform, Vector3>();
        Vector3 Home(Ember e)
        {
            if (!homes.TryGetValue(e.rt, out var h)) homes[e.rt] = h = e.rt.localPosition;
            return h;
        }

        static Sprite raysSprite;
        /// <summary>Веер лучей солнца (repeating-conic-gradient с маской): широкий и узкий луч каждые 45°, к краю тают.</summary>
        static Sprite Rays
        {
            get
            {
                if (raysSprite) return raysSprite;
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                float[] at = { 0f, 7f, 15f, 22f, 27f, 33f, 45f }, v = { 0f, 0.34f, 0f, 0f, 0.2f, 0f, 0f };
                float[] mAt = { 0f, 0.08f * D, 0.32f * D, 0.7f * D, 1f }, mV = { 1f, 1f, 0.55f, 0f, 0f };
                for (var y = 0; y < n; y++)
                    for (var x = 0; x < n; x++)
                    {
                        float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                        var d = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                        var a = Mathf.Repeat(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg, 45f);
                        px[y * n + x] = new Color(1, 1, 1, d >= 1 ? 0 : Anim.Key(a / 45f, Scale(at), v, k => k) * Anim.Key(d, mAt, mV, k => k));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return raysSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        static float[] scaled;
        static float[] Scale(float[] deg)
        {
            if (scaled != null) return scaled;
            scaled = new float[deg.Length];
            for (var i = 0; i < deg.Length; i++) scaled[i] = deg[i] / 45f;
            return scaled;
        }
    }
}
