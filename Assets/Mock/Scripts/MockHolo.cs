using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// 氷のホログラムのエフェクト。光る刃のかけらを扇状に大きく広げて、背景に加算で重ねる。
    /// 絵はコードで作る（R=芯と縁の白い光、A=青い発光の広がり）。色ずれとノイズはシェーダーで付ける。
    /// </summary>
    public static class MockHolo
    {
        static Material material;
        static Sprite shard, spike;

        public static readonly Color Tint = new Color(0.45f, 0.80f, 1f);
        const int BackOrder = 4; // キャラ（11〜）より奥、背景より手前

        public static Material Material
        {
            get
            {
                if (material == null)
                {
                    var sh = Resources.Load<Shader>("MockHoloIce");
                    if (sh != null) material = new Material(sh);
                }
                return material;
            }
        }

        /// <summary>根元をピボットにした、+x 向きに伸びる反った刃のかけら（長さ1）。</summary>
        public static Sprite Shard => shard != null ? shard : (shard = Build(0.22f, 0.13f, false));

        /// <summary>地面から上に伸びる、まっすぐな氷柱（高さ1、幅1）。</summary>
        public static Sprite Spike => spike != null ? spike : (spike = Build(0f, 0.17f, true));

        /// <summary>a〜b の間でなめらかに 0→1（HLSL の smoothstep と同じ）。</summary>
        internal static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static Sprite Build(float curve, float width, bool vertical)
        {
            if (vertical) return Rotated(Build(curve, width, false));
            float x0 = -0.04f, x1 = 1.04f, y0 = -width - 0.12f, y1 = width + curve + 0.12f;
            // 縦横の比率を形の座標と揃える（揃えないと縦に潰れて細く見える）
            const int W = 512;
            int H = Mathf.CeilToInt(W * (y1 - y0) / (x1 - x0));
            var px = new Color32[W * H];
            for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                float x = Mathf.Lerp(x0, x1, (i + 0.5f) / W);
                float y = Mathf.Lerp(y0, y1, (j + 0.5f) / H);
                float xc = Mathf.Clamp01(x);
                float c = curve * xc * xc;
                float w = width * Mathf.Sin(Mathf.PI * Mathf.Pow(xc, 0.55f));
                float d = Mathf.Abs(y - c) - w;
                if (x < 0f || x > 1f) d = Mathf.Max(d, Mathf.Abs(x - xc) * 1.5f + Mathf.Max(0f, Mathf.Abs(y - c)));
                bool inside = d < 0f;
                float edge = Mathf.Exp(-(d * d) / (0.007f * 0.007f));
                float spine = Mathf.Exp(-Mathf.Pow((y - c) / 0.006f, 2f)) * 0.7f * (1f - Smooth(0.55f, 0.9f, xc));
                // 内側の斜めの切り込み（結晶の面）
                float facet = inside && Mathf.Repeat(xc * 7f + (y - c) * 9f, 1f) < 0.05f ? 0.6f : 0f;
                float core = Mathf.Clamp01(edge + (inside ? 0.28f + spine + facet : 0f));
                float glow = inside ? 0.75f : 0.9f * Mathf.Exp(-d / 0.05f);
                float a = Mathf.Clamp01(Mathf.Max(glow, core));
                px[j * W + i] = new Color32((byte)(core * 255), 255, 255, (byte)(a * 255));
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(-x0 / (x1 - x0), -y0 / (y1 - y0)), W / (x1 - x0));
        }

        // 横向きの絵を90度回して、根元が下の縦向きにする
        static Sprite Rotated(Sprite hor)
        {
            var src = hor.texture;
            int W = src.width, H = src.height;
            var a = src.GetPixels32();
            var b = new Color32[W * H];
            for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
                b[i * H + (H - 1 - j)] = a[j * W + i];
            var tex = new Texture2D(H, W, TextureFormat.RGBA32, false);
            tex.SetPixels32(b);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            var p = hor.pivot / new Vector2(W, H);
            return Sprite.Create(tex, new Rect(0, 0, H, W), new Vector2(1f - p.y, p.x), hor.pixelsPerUnit);
        }

        /// <summary>
        /// 刃のかけらを扇状に広げる。角度は右向きのときの値（0=前, 90=真上, 180=後ろ）で、向きに合わせて反転する。
        /// </summary>
        public static void Fan(Vector2 origin, int facing, float size, int count, float fromDeg, float toDeg, float stagger = 0.012f, float life = 0.7f)
        {
            // 奥に、少し遅れて細い光の刃を重ねて厚みを出す
            int inner = Mathf.Max(2, count / 2);
            for (int i = 0; i < inner; i++)
            {
                float t = inner <= 1 ? 0.5f : i / (float)(inner - 1);
                float a = Mathf.Lerp(fromDeg, toDeg, t) + Random.Range(-12f, 12f);
                float len = size * Random.Range(0.35f, 0.6f);
                MockHoloShard.Spawn(Shard, origin, facing > 0 ? a : 180f - a, facing, len, len * 0.55f, 0.03f + i * stagger, life * 0.8f, order: 3);
            }
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float a = Mathf.Lerp(fromDeg, toDeg, t) + Random.Range(-5f, 5f);
                float len = size * Random.Range(0.6f, 1f) * (0.75f + 0.25f * Mathf.Sin(t * Mathf.PI));
                float thick = len * Random.Range(0.85f, 1.2f); // 長さと同じ倍率で太らせる（形の比率を保つ）
                var pos = origin + Random.insideUnitCircle * size * 0.05f;
                MockHoloShard.Spawn(Shard, pos, facing > 0 ? a : 180f - a, facing, len, thick, i * stagger, life);
            }
        }

        /// <summary>地面から上へ伸びるホログラムの氷柱。</summary>
        public static void SpikeAt(Vector2 basePos, float height, float width, int dir, float delay)
        {
            float tilt = -dir * Random.Range(4f, 16f);
            MockHoloShard.Spawn(Spike, basePos + new Vector2(0f, -0.05f), 90f + tilt, 1, height, height * Mathf.Clamp(width / height, 0.75f, 1.4f), delay, 0.55f, vertical: true, order: 29);
        }
    }

    /// <summary>伸びて、ちらつきながら消えるホログラムのかけら1枚。</summary>
    public sealed class MockHoloShard : MonoBehaviour
    {
        const float Grow = 0.07f;
        SpriteRenderer sr;
        float delay, t, life, len, thick;
        bool vertical, started;
        Vector3 basePos;

        public static void Spawn(Sprite sprite, Vector2 pos, float angle, int facing, float len, float thick, float delay, float life,
            bool vertical = false, int order = 4)
        {
            var sr = MockSprites.Create("Holo", MockVfx.Root, sprite, MockHolo.Tint, order);
            if (MockHolo.Material != null) sr.sharedMaterial = MockHolo.Material;
            var s = sr.gameObject.AddComponent<MockHoloShard>();
            s.sr = sr;
            s.len = len;
            s.thick = thick;
            s.delay = delay;
            s.life = life;
            s.vertical = vertical;
            s.basePos = new Vector3(pos.x, pos.y, 0f);
            sr.enabled = false;
            sr.transform.position = s.basePos;
            // 縦の絵は上向きが基準なので -90 して角度を合わせる。反った刃は左向きのとき上下も反転して反りを揃える
            sr.transform.rotation = Quaternion.Euler(0f, 0f, vertical ? angle - 90f : angle);
            sr.transform.localScale = new Vector3(0.01f, facing < 0 && !vertical ? -thick : thick, 1f);
        }

        void Update()
        {
            if (delay > 0f)
            {
                delay -= Time.deltaTime;
                return;
            }
            if (!started)
            {
                started = true;
                sr.enabled = true;
            }
            t += Time.deltaTime;
            if (t >= life)
            {
                Destroy(gameObject);
                return;
            }
            float g = t < Grow ? 1f - Mathf.Pow(1f - t / Grow, 3f) : 1f + (t - Grow) * 0.25f; // 一気に伸びて、少しずつ伸び続ける
            float fade = 1f - MockHolo.Smooth(life * 0.45f, life, t);
            float flicker = Random.value < 0.08f ? 0.35f : 1f;           // たまに明滅
            var s = transform.localScale;
            if (vertical) transform.localScale = new Vector3(thick, len * g, 1f);
            else transform.localScale = new Vector3(len * g, s.y, 1f);
            // ときどき横にずれるノイズ
            transform.position = basePos + (Random.value < 0.06f ? new Vector3(Random.Range(-0.12f, 0.12f), 0f, 0f) : Vector3.zero);
            var c = MockHolo.Tint;
            c.a = fade * flicker * (t < Grow ? 1.3f : 1f);
            sr.color = c;
        }
    }
}
