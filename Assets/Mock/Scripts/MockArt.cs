using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// コードでスプライトを描くための簡易キャンバス。座標はユニット単位で、(0,0) がピボット。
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

        public Sprite Build()
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels(px);
            tex.Apply();
            var pivot = new Vector2(-minX * Ppu / w, -minY * Ppu / h);
            return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, Ppu);
        }
    }

    /// <summary>エフェクト用の小さな絵。</summary>
    public static class MockArt
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Sprite Get(string key, Func<Sprite> build)
        {
            if (!cache.TryGetValue(key, out var s) || s == null) cache[key] = s = build();
            return s;
        }

        public static Sprite Diamond => Get("diamond", () =>
        {
            var c = new MockCanvas(-0.5f, -0.5f, 0.5f, 0.5f);
            c.Fill(p => Mathf.Abs(p.x) + Mathf.Abs(p.y) <= 0.5f, Color.white);
            return c.Build();
        });

        public static Sprite Glow => Get("glow", () =>
        {
            var c = new MockCanvas(-0.5f, -0.5f, 0.5f, 0.5f);
            c.Fill(p => p.magnitude < 0.5f, p => new Color(1f, 1f, 1f, Mathf.Pow(1f - p.magnitude * 2f, 2f)));
            return c.Build();
        });
    }
}
