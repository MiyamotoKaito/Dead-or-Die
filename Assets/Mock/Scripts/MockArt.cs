using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// コードでスプライトを描くための簡易キャンバス。座標はユニット単位で、(0,0) がピボット。
    /// 塗った後に1pxの輪郭線を付ける。
    /// </summary>
    public sealed class MockCanvas
    {
        public const float Ppu = 96f;
        readonly float minX, minY;
        readonly int w, h;
        readonly Color[] px;

        public MockCanvas(float x0, float y0, float x1, float y1)
        {
            float m = 2f / Ppu;
            minX = x0 - m;
            minY = y0 - m;
            w = Mathf.CeilToInt((x1 - x0 + 2f * m) * Ppu);
            h = Mathf.CeilToInt((y1 - y0 + 2f * m) * Ppu);
            px = new Color[w * h];
        }

        Vector2 P(int x, int y) => new Vector2(minX + (x + 0.5f) / Ppu, minY + (y + 0.5f) / Ppu);

        public MockCanvas Fill(Func<Vector2, bool> shape, Color c) => Fill(shape, _ => c);

        public MockCanvas Fill(Func<Vector2, bool> shape, Func<Vector2, Color> color)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = P(x, y);
                if (shape(p)) px[y * w + x] = color(p);
            }
            return this;
        }

        /// <summary>塗ってある所だけ明るさを掛ける（陰影・模様用）。</summary>
        public MockCanvas Tint(Func<Vector2, bool> shape, float k)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (px[i].a <= 0.01f || !shape(P(x, y))) continue;
                var c = px[i];
                px[i] = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);
            }
            return this;
        }

        public Sprite Build(Color outline)
        {
            var outPx = (Color[])px.Clone();
            if (outline.a > 0f)
            {
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (px[y * w + x].a > 0.01f) continue;
                    if (Solid(x - 1, y) || Solid(x + 1, y) || Solid(x, y - 1) || Solid(x, y + 1)) outPx[y * w + x] = outline;
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels(outPx);
            tex.Apply();
            var pivot = new Vector2(-minX * Ppu / w, -minY * Ppu / h);
            return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, Ppu);
        }

        bool Solid(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && px[y * w + x].a > 0.5f;

        // ---------------- 形 ----------------
        public static Func<Vector2, bool> Ellipse(float cx, float cy, float rx, float ry) =>
            p => Sq((p.x - cx) / rx) + Sq((p.y - cy) / ry) <= 1f;

        public static Func<Vector2, bool> Rect(float x0, float y0, float x1, float y1) =>
            p => p.x >= x0 && p.x <= x1 && p.y >= y0 && p.y <= y1;

        public static Func<Vector2, bool> Capsule(Vector2 a, Vector2 b, float r) =>
            p =>
            {
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                return (p - (a + ab * t)).sqrMagnitude <= r * r;
            };

        public static Func<Vector2, bool> Poly(params Vector2[] v) =>
            p =>
            {
                bool inside = false;
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
                {
                    if ((v[i].y > p.y) != (v[j].y > p.y) &&
                        p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x)
                        inside = !inside;
                }
                return inside;
            };

        static float Sq(float x) => x * x;
    }

    /// <summary>氷の大剣を持つメイドのパーツ絵と、エフェクト用の絵。すべて右向きで描く。</summary>
    public static class MockArt
    {
        public static readonly Color Dress = new Color(0.19f, 0.19f, 0.31f);
        public static readonly Color White = new Color(0.96f, 0.97f, 1f);
        public static readonly Color Skin = new Color(1f, 0.88f, 0.80f);
        public static readonly Color Hair = new Color(0.80f, 0.88f, 0.98f);
        public static readonly Color HairShade = new Color(0.60f, 0.71f, 0.88f);
        public static readonly Color Eye = new Color(0.30f, 0.80f, 1f);
        public static readonly Color Lash = new Color(0.18f, 0.20f, 0.32f);
        public static readonly Color Ribbon = new Color(0.35f, 0.78f, 1f);
        public static readonly Color Stocking = new Color(0.93f, 0.93f, 0.97f);
        public static readonly Color Shoe = new Color(0.14f, 0.12f, 0.17f);
        public static readonly Color Steel = new Color(0.72f, 0.77f, 0.88f);
        public static readonly Color Grip = new Color(0.16f, 0.20f, 0.34f);
        public static readonly Color Gem = new Color(0.45f, 0.95f, 1f);
        public static readonly Color IceLight = new Color(0.88f, 0.97f, 1f, 0.95f);
        public static readonly Color IceMid = new Color(0.60f, 0.88f, 1f, 0.92f);
        public static readonly Color IceDeep = new Color(0.40f, 0.68f, 0.95f, 0.92f);
        static readonly Color Ink = new Color(0.06f, 0.06f, 0.11f);
        static readonly Color IceInk = new Color(0.12f, 0.25f, 0.48f);

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Sprite Get(string key, Func<Sprite> build)
        {
            if (!cache.TryGetValue(key, out var s) || s == null) cache[key] = s = build();
            return s;
        }

        static Vector2 V(float x, float y) => new Vector2(x, y);

        // ---------------- 体 ----------------
        public static Sprite Torso => Get("torso", () =>
        {
            var c = new MockCanvas(-0.2f, -0.05f, 0.24f, 0.56f);
            c.Fill(MockCanvas.Poly(V(-0.12f, 0f), V(0.12f, 0f), V(0.15f, 0.18f), V(0.16f, 0.34f), V(0.13f, 0.47f), V(-0.12f, 0.47f), V(-0.15f, 0.34f), V(-0.13f, 0.18f)), Dress);
            c.Fill(MockCanvas.Ellipse(0.10f, 0.32f, 0.075f, 0.065f), Dress);
            c.Tint(p => p.x < -0.06f, 0.78f);
            c.Fill(MockCanvas.Poly(V(0.03f, 0f), V(0.135f, 0f), V(0.175f, 0.30f), V(0.15f, 0.38f), V(0.05f, 0.38f)), White); // 胸当て
            c.Fill(MockCanvas.Capsule(V(0.06f, 0.38f), V(-0.09f, 0.46f), 0.016f), White);                                 // 肩紐
            c.Fill(MockCanvas.Rect(-0.13f, -0.02f, 0.14f, 0.03f), White);                                                 // 腰紐
            c.Fill(MockCanvas.Ellipse(0.02f, 0.48f, 0.10f, 0.035f), White);                                               // 襟
            c.Fill(MockCanvas.Ellipse(0.13f, 0.455f, 0.035f, 0.025f), Ribbon);                                            // 胸元のリボン
            c.Fill(MockCanvas.Poly(V(0.12f, 0.45f), V(0.15f, 0.38f), V(0.165f, 0.40f)), Ribbon);
            return c.Build(Ink);
        });

        public static Sprite Head => Get("head", () =>
        {
            var c = new MockCanvas(-0.2f, -0.02f, 0.2f, 0.36f);
            var hc = V(-0.01f, 0.17f);
            c.Fill(MockCanvas.Rect(-0.035f, -0.01f, 0.035f, 0.07f), Skin);                                    // 首
            c.Fill(MockCanvas.Ellipse(-0.015f, 0.175f, 0.15f, 0.15f), Hair);                                  // 髪
            var face = MockCanvas.Ellipse(0.035f, 0.12f, 0.105f, 0.11f);
            c.Fill(p => face(p) && p.x > -0.035f && p.y < 0.19f, Skin);                                       // 顔
            c.Fill(MockCanvas.Poly(V(0.0f, 0.21f), V(0.15f, 0.19f), V(0.125f, 0.13f), V(0.10f, 0.17f), V(0.075f, 0.12f), V(0.05f, 0.17f), V(0.0f, 0.13f)), Hair); // 前髪
            c.Fill(MockCanvas.Capsule(V(-0.03f, 0.16f), V(-0.01f, 0.03f), 0.032f), Hair);                     // 横髪
            c.Tint(p => p.x < -0.07f, 0.85f);
            c.Fill(MockCanvas.Rect(0.075f, 0.095f, 0.10f, 0.145f), Eye);                                     // 目
            c.Fill(MockCanvas.Rect(0.065f, 0.14f, 0.11f, 0.155f), Lash);
            c.Fill(MockCanvas.Rect(0.08f, 0.125f, 0.09f, 0.14f), White);
            c.Fill(MockCanvas.Ellipse(0.10f, 0.082f, 0.022f, 0.011f), new Color(1f, 0.65f, 0.7f));           // 頬
            c.Fill(MockCanvas.Rect(0.115f, 0.052f, 0.13f, 0.06f), new Color(0.75f, 0.35f, 0.4f));            // 口
            // ホワイトブリム（カチューシャ）
            c.Fill(p => { float d = (p - hc).magnitude; return d > 0.14f && d < 0.17f && p.y > 0.25f && p.x > -0.09f && p.x < 0.11f; }, White);
            for (float a = 55f; a <= 125f; a += 14f)
            {
                var f = hc + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * 0.175f;
                c.Fill(MockCanvas.Ellipse(f.x, f.y, 0.024f, 0.024f), White);
            }
            return c.Build(Ink);
        });

        public static Sprite HairBack => Get("hairback", () =>
        {
            var c = new MockCanvas(-0.16f, -0.62f, 0.1f, 0.04f);
            c.Fill(MockCanvas.Poly(V(-0.07f, 0.03f), V(0.08f, 0.03f), V(0.05f, -0.25f), V(0.02f, -0.5f), V(-0.05f, -0.6f), V(-0.1f, -0.45f), V(-0.13f, -0.2f)), Hair);
            c.Tint(p => Mathf.Repeat(p.x * 18f - p.y * 2f, 1f) < 0.18f, 0.82f);
            c.Fill(MockCanvas.Ellipse(-0.01f, -0.08f, 0.05f, 0.03f), Ribbon); // 髪留め
            return c.Build(Ink);
        });

        public static Sprite Skirt => Get("skirt", () =>
        {
            var c = new MockCanvas(-0.34f, -0.48f, 0.34f, 0.06f);
            c.Fill(MockCanvas.Poly(V(-0.14f, 0.03f), V(0.14f, 0.03f), V(0.31f, -0.42f), V(-0.31f, -0.42f)), Dress);
            c.Tint(p => p.y < -0.05f && Mathf.Repeat(p.x * 14f - p.y * 3f, 1f) < 0.14f, 0.72f); // プリーツ
            c.Fill(MockCanvas.Rect(-0.30f, -0.43f, 0.30f, -0.385f), White);                     // 裾のフリル
            for (float x = -0.29f; x <= 0.30f; x += 0.058f) c.Fill(MockCanvas.Ellipse(x, -0.435f, 0.032f, 0.022f), White);
            c.Fill(MockCanvas.Poly(V(0.03f, 0.02f), V(0.15f, 0.02f), V(0.27f, -0.34f), V(0.05f, -0.36f)), White); // エプロン
            for (float x = 0.07f; x <= 0.26f; x += 0.05f) c.Fill(MockCanvas.Ellipse(x, -0.355f, 0.028f, 0.02f), White);
            c.Fill(MockCanvas.Ellipse(-0.20f, 0.0f, 0.075f, 0.045f), White);                    // 後ろのリボン
            c.Fill(MockCanvas.Ellipse(-0.13f, 0.0f, 0.03f, 0.03f), White);
            c.Fill(MockCanvas.Poly(V(-0.14f, -0.01f), V(-0.21f, -0.21f), V(-0.16f, -0.21f), V(-0.11f, -0.02f)), White);
            return c.Build(Ink);
        });

        public static Sprite Thigh => Get("thigh", () =>
        {
            var c = new MockCanvas(-0.09f, -0.47f, 0.09f, 0.05f);
            c.Fill(MockCanvas.Poly(V(-0.075f, 0.03f), V(0.075f, 0.03f), V(0.055f, -0.45f), V(-0.05f, -0.45f)), Stocking);
            return c.Build(Ink);
        });

        public static Sprite Shin => Get("shin", () =>
        {
            var c = new MockCanvas(-0.09f, -0.47f, 0.08f, 0.04f);
            c.Fill(MockCanvas.Poly(V(-0.055f, 0.03f), V(0.055f, 0.03f), V(0.04f, -0.44f), V(-0.04f, -0.44f)), Stocking);
            c.Fill(MockCanvas.Ellipse(-0.02f, -0.15f, 0.055f, 0.11f), Stocking);
            return c.Build(Ink);
        });

        public static Sprite ShoeSprite => Get("shoe", () =>
        {
            var c = new MockCanvas(-0.08f, -0.08f, 0.15f, 0.06f);
            c.Fill(MockCanvas.Poly(V(-0.055f, 0.04f), V(0.05f, 0.04f), V(0.135f, -0.01f), V(0.14f, -0.06f), V(-0.065f, -0.06f)), Shoe);
            c.Fill(MockCanvas.Rect(-0.01f, 0.0f, 0.06f, 0.018f), new Color(0.35f, 0.33f, 0.42f));
            return c.Build(Ink);
        });

        public static Sprite UpperArm => Get("upperarm", () =>
        {
            var c = new MockCanvas(-0.1f, -0.33f, 0.1f, 0.06f);
            c.Fill(MockCanvas.Poly(V(-0.045f, -0.06f), V(0.05f, -0.06f), V(0.045f, -0.31f), V(-0.04f, -0.31f)), Dress);
            c.Fill(MockCanvas.Ellipse(0f, -0.045f, 0.085f, 0.085f), Dress); // パフスリーブ
            c.Fill(MockCanvas.Ellipse(0.02f, -0.02f, 0.03f, 0.025f), new Color(0.32f, 0.32f, 0.48f));
            return c.Build(Ink);
        });

        public static Sprite ForeArm => Get("forearm", () =>
        {
            var c = new MockCanvas(-0.07f, -0.31f, 0.07f, 0.04f);
            c.Fill(MockCanvas.Poly(V(-0.04f, 0.03f), V(0.04f, 0.03f), V(0.04f, -0.23f), V(-0.04f, -0.23f)), Dress);
            c.Fill(MockCanvas.Rect(-0.052f, -0.29f, 0.052f, -0.215f), White); // カフス
            return c.Build(Ink);
        });

        public static Sprite Hand => Get("hand", () =>
        {
            var c = new MockCanvas(-0.06f, -0.06f, 0.06f, 0.06f);
            c.Fill(MockCanvas.Ellipse(0f, 0f, 0.048f, 0.05f), Skin);
            return c.Build(Ink);
        });

        // ---------------- 氷の大剣（ピボット＝握り、+x が刃先） ----------------
        // 機械の大剣：分厚い鋼の刃に装甲板と発光ライン、鍔は機関部（ピストンと排気口）
        static Func<Vector2, bool> BladeShape => MockCanvas.Poly(
            V(0.10f, 0.20f), V(0.62f, 0.20f), V(0.70f, 0.27f), V(1.60f, 0.27f), V(1.68f, 0.22f), V(2.35f, 0.22f),
            V(2.90f, -0.02f), V(2.55f, -0.22f), V(1.70f, -0.22f), V(1.62f, -0.17f), V(0.70f, -0.17f), V(0.62f, -0.22f),
            V(0.10f, -0.22f));

        static readonly Color Gun = new Color(0.30f, 0.33f, 0.38f);
        static readonly Color Metal = new Color(0.62f, 0.66f, 0.72f);
        static readonly Color MetalLight = new Color(0.86f, 0.89f, 0.93f);
        static readonly Color Neon = new Color(0.35f, 0.95f, 1f);

        public static Sprite Sword => Get("sword", () =>
        {
            var c = new MockCanvas(-0.48f, -0.62f, 2.95f, 0.62f);
            c.Fill(BladeShape, p =>
            {
                var col = p.y > 0.06f ? MetalLight : p.y < -0.08f ? Gun : Metal;
                if (p.x > 0.7f && p.x < 2.3f && Mathf.Abs(p.y - 0.02f) < 0.025f) col = Neon;               // 発光ライン
                if (Mathf.Abs(Mathf.Repeat(p.x, 0.45f) - 0.22f) < 0.012f && p.x < 2.2f) col = Gun;          // 装甲板の継ぎ目
                return col;
            });
            // 機関部の鍔：四角い箱、上にピストン、下に排気口
            c.Fill(MockCanvas.Rect(-0.08f, -0.38f, 0.14f, 0.38f), Gun);
            c.Fill(MockCanvas.Rect(-0.05f, -0.34f, 0.11f, 0.34f), Metal);
            c.Fill(MockCanvas.Rect(0.0f, 0.38f, 0.06f, 0.55f), MetalLight);
            c.Fill(MockCanvas.Rect(-0.03f, -0.52f, 0.09f, -0.38f), Gun);
            c.Fill(MockCanvas.Ellipse(0.03f, 0f, 0.05f, 0.05f), Neon);
            c.Fill(MockCanvas.Rect(-0.36f, -0.04f, -0.08f, 0.04f), Grip);                                            // 両手で握る長い柄
            c.Tint(p => p.x < -0.08f && p.x > -0.36f && Mathf.Repeat(p.x * 30f + p.y * 20f, 1f) < 0.3f, 1.8f);
            c.Fill(MockCanvas.Rect(-0.46f, -0.07f, -0.36f, 0.07f), Gun);                                             // 柄頭
            return c.Build(new Color(0.08f, 0.09f, 0.12f));
        });

        /// <summary>剣筋の残像用。刃の形だけを白で塗る（色は描画時に付ける）。</summary>
        public static Sprite BladeGhost => Get("bladeghost", () =>
        {
            var c = new MockCanvas(-0.48f, -0.62f, 2.95f, 0.62f);
            // 一枚絵の大剣（短い柄の先に、葉の形をした幅広の刃）の輪郭に合わせる
            c.Fill(MockCanvas.Poly(V(0.23f, 0.10f), V(0.58f, 0.18f), V(0.93f, 0.25f), V(1.58f, 0.24f), V(2.03f, 0.15f), V(2.41f, 0f),
                V(2.03f, -0.15f), V(1.58f, -0.24f), V(0.93f, -0.25f), V(0.58f, -0.18f), V(0.23f, -0.10f)), Color.white);
            return c.Build(Color.clear);
        });

        // ---------------- エフェクト ----------------
        public static Sprite IceSpike => Get("icespike", () =>
        {
            var c = new MockCanvas(-0.5f, 0f, 0.5f, 1f);
            c.Fill(MockCanvas.Poly(V(-0.5f, 0f), V(0.5f, 0f), V(0.06f, 1f)), p => Color.Lerp(IceDeep, IceLight, p.y));
            c.Fill(MockCanvas.Poly(V(-0.12f, 0.04f), V(0.06f, 0.04f), V(0.06f, 0.92f)), new Color(0.95f, 1f, 1f, 0.95f));
            return c.Build(IceInk);
        });

        public static Sprite Diamond => Get("diamond", () =>
        {
            var c = new MockCanvas(-0.5f, -0.5f, 0.5f, 0.5f);
            c.Fill(p => Mathf.Abs(p.x) + Mathf.Abs(p.y) <= 0.5f, Color.white);
            return c.Build(Color.clear);
        });

        public static Sprite Glow => Get("glow", () =>
        {
            var c = new MockCanvas(-0.5f, -0.5f, 0.5f, 0.5f);
            c.Fill(p => p.magnitude < 0.5f, p => new Color(1f, 1f, 1f, Mathf.Pow(1f - p.magnitude * 2f, 2f)));
            return c.Build(Color.clear);
        });
    }
}
