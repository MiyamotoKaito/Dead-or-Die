using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// 剣の通り道を一枚で見せる大きな三日月の斬撃と、突きの光の筋。
    /// 当たった瞬間に振りの全体を一気に出し、少し広がりながら消える。
    /// </summary>
    public static class MockArc
    {
        static Sprite crescent, streak;

        // 半円の三日月。円の中心が原点、半径1。局所角0°（右端）→180°（左端）へ向かって振ったときの形で、
        // 180°側（振り終わり＝剣が今ある側）が明るく太く、0°側（振り始め）は薄く細い。
        static Sprite Crescent => crescent != null ? crescent : (crescent = BuildCrescent());
        static Sprite Streak => streak != null ? streak : (streak = BuildStreak());

        static Sprite BuildCrescent()
        {
            const int W = 512, H = 272;               // y は -0.06〜1.0 を描く
            const float y0 = -0.06f, y1 = 1.0f;
            const float d = 0.42f;                    // 内側の円をずらす量（大きいほど真ん中が太い）
            float ri = Mathf.Sqrt(1f + d * d);        // 内側の円は両端(±1,0)を通る → 端は細く尖る
            var px = new Color32[W * H];
            for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                float x = Mathf.Lerp(-1f, 1f, (i + 0.5f) / W);
                float y = Mathf.Lerp(y0, y1, (j + 0.5f) / H);
                float ro = Mathf.Sqrt(x * x + y * y);
                float rin = Mathf.Sqrt(x * x + (y + d) * (y + d));
                float outer = 1f - ro;                // 外側の縁からの距離（内側が正）
                float inner = rin - ri;               // 内側の縁からの距離（外側が正）
                float a = 0f, core = 0f;
                if (y > -0.02f && outer > -0.03f && inner > -0.03f)
                {
                    float th = Mathf.Max(0.001f, outer + inner);
                    float k = Mathf.Clamp01(inner / th);                    // 0=内縁 1=外縁
                    float phi = Mathf.Atan2(Mathf.Max(y, 0f), x) * Mathf.Rad2Deg; // 0〜180
                    float lead = Mathf.Clamp01(phi / 180f);
                    float body = Mathf.Clamp01(Mathf.Min(outer, inner) / 0.012f);
                    // 外縁ほど白く、内側へ青く抜ける。振り終わり側ほど濃い
                    core = Mathf.Pow(k, 1.6f);
                    a = body * Mathf.Lerp(0.12f, 1f, Mathf.Pow(lead, 0.8f)) * Mathf.Lerp(0.35f, 1f, k);
                }
                // 外縁の外にうっすら光
                float glow = Mathf.Exp(-Mathf.Max(0f, -outer) / 0.025f) * 0.35f * (y > 0f ? Mathf.Clamp01(Mathf.Atan2(y, x) / Mathf.PI) : 0f);
                if (inner < 0f) glow = 0f;
                a = Mathf.Max(a, glow);
                var c = Color.Lerp(new Color(0.5f, 0.85f, 1f), Color.white, core);
                px[j * W + i] = new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(Mathf.Clamp01(a) * 255));
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, -y0 / (y1 - y0)), W / 2f);
        }

        // 突きの筋。根元(0)から先端(1)へ細長い紡錘形、中心が白い
        static Sprite BuildStreak()
        {
            const int W = 512, H = 64;
            var px = new Color32[W * H];
            for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                float x = (i + 0.5f) / W;
                float y = ((j + 0.5f) / H) * 2f - 1f;
                float w = Mathf.Sin(Mathf.PI * Mathf.Pow(x, 0.7f));       // 先端寄りが太い
                float r = Mathf.Abs(y) / Mathf.Max(0.001f, w);
                float a = Mathf.Clamp01((1f - r) / 0.15f) * Mathf.Lerp(0.2f, 1f, x);
                float core = Mathf.Exp(-r * r / 0.08f);
                var c = Color.Lerp(new Color(0.35f, 0.75f, 1f), Color.white, core);
                px[j * W + i] = new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(a * 255));
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0f, 0.5f), W);
        }

        /// <summary>
        /// 三日月の斬撃。fromDeg→toDeg は右向きのときの剣の角度（0°=前、90°=真上）で、その間を振り抜いた形になる。
        /// 振り幅は180°ぶんの形を角度方向に伸縮して合わせる。
        /// </summary>
        public static void Slash(Vector2 center, int facing, float radius, float fromDeg, float toDeg, float thick = 1f, float life = 0.11f)
        {
            float span = Mathf.Abs(toDeg - fromDeg);
            float mid = (fromDeg + toDeg) * 0.5f;
            bool ccw = toDeg > fromDeg;              // 反時計回り（振り上げ）
            // 局所の形は「0°→180°へ振る」向き。時計回りなら左右を反転して振り終わりを合わせる
            float sx = ccw ? 1f : -1f;
            float rot = mid - 90f;
            if (facing < 0) { rot = -rot; sx = -sx; }
            // 振り幅が180°より狭い/広いときは横に縮めて伸ばす（半円の開き具合がそれっぽく変わる）
            float wScale = radius * Mathf.Lerp(0.75f, 1.1f, Mathf.InverseLerp(90f, 220f, span));
            float hScale = radius * thick;
            var start = new Vector3(sx * wScale * 0.92f, hScale * 0.9f, 1f);
            var end = new Vector3(sx * wScale * 1.08f, hScale * 1.05f, 1f);
            MockVfx.Ghost2(Crescent, center, Quaternion.Euler(0f, 0f, rot), start, end, Color.white, life, 34);
            // 内側に一回り小さい残りの層を重ねて厚みを出す
            MockVfx.Ghost2(Crescent, center, Quaternion.Euler(0f, 0f, rot + (ccw ? -8f : 8f) * (facing < 0 ? -1 : 1)),
                start * 0.82f, end * 0.86f, new Color(0.6f, 0.85f, 1f, 0.6f), life * 1.2f, 33);
        }

        /// <summary>突きの光の筋。from から前へ length。</summary>
        public static void Thrust(Vector2 from, int facing, float length, float thick = 1.0f, float life = 0.13f)
        {
            var rot = Quaternion.identity;
            MockVfx.Ghost2(Streak, from, rot, new Vector3(facing * length * 0.7f, thick, 1f), new Vector3(facing * length * 1.15f, thick * 0.25f, 1f),
                Color.white, life, 34);
            MockVfx.Ghost2(Streak, from + new Vector2(0f, 0.05f), rot, new Vector3(facing * length * 0.5f, thick * 1.8f, 1f),
                new Vector3(facing * length * 0.9f, thick * 0.6f, 1f), new Color(0.5f, 0.8f, 1f, 0.45f), life * 1.3f, 33);
        }
    }
}
