using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>斬撃・火花・残像・氷の簡易エフェクト。実時間で動く。</summary>
    public sealed class MockVfx : MonoBehaviour
    {
        static Transform root;
        internal static Transform Root => root != null ? root : (root = new GameObject("MockVfx").transform);

        SpriteRenderer sr;
        float life, maxLife;
        Vector2 velocity;
        float gravity, spin;
        Vector3 startScale, endScale;
        Color color;

        static MockVfx Spawn(Sprite sprite, Vector2 pos, Quaternion rot, Vector3 scale, Vector3 endScale, Color color, float life, int order)
        {
            var sr = MockSprites.Create("Vfx", Root, sprite, color, order);
            var v = sr.gameObject.AddComponent<MockVfx>();
            v.sr = sr;
            v.life = v.maxLife = life;
            v.color = color;
            v.startScale = scale;
            v.endScale = endScale;
            sr.transform.position = new Vector3(pos.x, pos.y, 0f);
            sr.transform.rotation = rot;
            sr.transform.localScale = scale;
            return v;
        }

        static MockVfx Spawn(Vector2 pos, Vector3 scale, Vector3 endScale, float angle, Color color, float life, int order) =>
            Spawn(MockSprites.White, pos, Quaternion.Euler(0f, 0f, angle), scale, endScale, color, life, order);

        /// <summary>細長い斬撃。太く出て細く消える。</summary>
        public static void Slash(Vector2 center, float length, float angle, Color color, float width = 1f)
        {
            float life = 0.14f * Mathf.Lerp(1f, 1.8f, Mathf.InverseLerp(1f, 2.6f, width)); // 太い斬撃ほど長く残す
            Spawn(center, new Vector3(length, 0.35f * width, 1f), new Vector3(length * 1.1f, 0.02f, 1f), angle, color, life, 30);
            Spawn(center, new Vector3(length * 0.9f, 0.1f * width, 1f), new Vector3(length, 0.01f, 1f), angle, Color.white, life * 0.7f, 31);
        }

        /// <summary>重い一撃用の衝撃波（広がって消える輪の代わりに菱形を2枚重ねる）。</summary>
        public static void Impact(Vector2 pos, Color color)
        {
            Spawn(pos, new Vector3(0.6f, 0.6f, 1f), new Vector3(4.5f, 4.5f, 1f), 45f, new Color(color.r, color.g, color.b, 0.55f), 0.22f, 29);
            Spawn(pos, new Vector3(0.4f, 0.4f, 1f), new Vector3(3.0f, 3.0f, 1f), 0f, new Color(1f, 1f, 1f, 0.7f), 0.16f, 29);
        }

        public static void Spark(Vector2 pos, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, 360f);
                var v = Spawn(pos, new Vector3(0.5f, 0.08f, 1f), new Vector3(0.05f, 0.02f, 1f), a, color, Random.Range(0.12f, 0.22f), 32);
                v.velocity = Quaternion.Euler(0f, 0f, a) * Vector2.right * Random.Range(6f, 12f);
            }
            Spawn(pos, new Vector3(0.9f, 0.9f, 1f), new Vector3(0.1f, 0.1f, 1f), 45f, new Color(1f, 1f, 1f, 0.9f), 0.08f, 33);
        }

        public static void Afterimage(Vector2 feet, Vector2 size, Color color)
        {
            var center = feet + new Vector2(0f, size.y * 0.5f);
            Spawn(center, new Vector3(size.x, size.y, 1f), new Vector3(size.x, size.y, 1f), 0f, color, 0.18f, 5);
        }

        /// <summary>スプライトをそのままの姿勢で写し取って薄く消す（剣筋・残像）。</summary>
        public static void Ghost(Sprite sprite, Vector2 pos, Quaternion rot, Vector3 scale, Color color, float life, int order) =>
            Spawn(sprite, pos, rot, scale, scale, color, life, order);

        /// <summary>大きさを変えながら消える一枚絵（三日月の斬撃など）。</summary>
        public static void Ghost2(Sprite sprite, Vector2 pos, Quaternion rot, Vector3 scale, Vector3 endScale, Color color, float life, int order) =>
            Spawn(sprite, pos, rot, scale, endScale, color, life, order);

        /// <summary>
        /// 大剣が地面を叩いた衝撃。土ぼこりが左右に吹き、火花が跳ね、画面が揺れる。power は 0.5〜1.5 くらい。sakura=光に照らされた桜色。
        /// </summary>
        public static void GroundImpact(MockWorld world, Vector2 pos, float power, bool sakura = false)
        {
            var dust = sakura ? new Color(0.95f, 0.62f, 0.82f, 0.38f) : new Color(0.72f, 0.74f, 0.8f, 0.55f);
            var spark = sakura ? new Color(1f, 0.80f, 0.92f) : new Color(1f, 0.9f, 0.6f);
            int n = Mathf.RoundToInt(10 * power);
            for (int i = 0; i < n; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                float s = Random.Range(0.18f, 0.42f) * power;
                var v = Spawn(MockArt.Glow, pos + new Vector2(side * Random.Range(0f, 0.3f), 0.05f), Quaternion.identity,
                    new Vector3(s, s * 0.7f, 1f), new Vector3(s * 2.4f, s * 1.6f, 1f), dust, Random.Range(0.35f, 0.6f), 28);
                v.velocity = new Vector2(side * Random.Range(3f, 7f) * power, Random.Range(0.3f, 1.6f));
                v.gravity = -1f; // ほこりはゆっくり舞い上がる
            }
            for (int i = 0; i < Mathf.RoundToInt(6 * power); i++)
            {
                float a = Random.Range(25f, 155f);
                var v = Spawn(pos, new Vector3(0.35f, 0.05f, 1f), new Vector3(0.05f, 0.02f, 1f), a, spark, Random.Range(0.15f, 0.3f), 32);
                v.velocity = Quaternion.Euler(0f, 0f, a) * Vector2.right * Random.Range(5f, 10f);
                v.gravity = 30f;
            }
            // 地面を這う衝撃の線
            Spawn(pos + new Vector2(0f, 0.04f), new Vector3(0.4f, 0.12f, 1f), new Vector3(5f * power, 0.02f, 1f), 0f, new Color(1f, 1f, 1f, 0.8f), 0.2f, 33);
            if (world != null)
            {
                world.Shake(0.12f * power);
                world.ZoomPunch(0.15f * power);
            }
        }

        /// <summary>かかとで滑っているときの摩擦。前に出したかかとから火花が後ろへ飛び、土ぼこりが尾を引く。strength は 0〜1。</summary>
        public static void SkidDust(Vector2 pos, int dir, float strength, int frame)
        {
            strength = Mathf.Clamp01(strength);
            var heel = pos + new Vector2(dir * 0.7f, 0.05f);
            if (frame % 2 == 0)
            {
                float s = Random.Range(0.2f, 0.38f) * (0.5f + 0.5f * strength);
                var v = Spawn(MockArt.Glow, heel, Quaternion.identity, new Vector3(s, s * 0.7f, 1f), new Vector3(s * 3f, s * 2f, 1f),
                    new Color(0.72f, 0.74f, 0.8f, 0.5f), Random.Range(0.3f, 0.5f), 28);
                v.velocity = new Vector2(-dir * Random.Range(0.5f, 2f), Random.Range(0.4f, 1.4f));
                v.gravity = -1f;
            }
            int sparks = strength > 0.4f ? 2 : 1;
            for (int i = 0; i < sparks; i++)
            {
                float a = dir > 0 ? Random.Range(140f, 172f) : Random.Range(8f, 40f);
                var v = Spawn(heel, new Vector3(0.3f, 0.045f, 1f), new Vector3(0.05f, 0.02f, 1f), a, new Color(1f, 0.72f, 0.86f), Random.Range(0.12f, 0.25f), 32);
                v.velocity = Quaternion.Euler(0f, 0f, a) * Vector2.right * Random.Range(4f, 9f) * (0.5f + 0.5f * strength);
                v.gravity = 25f;
            }
        }

        /// <summary>氷のかけら。重力で落ちながら回って消える。</summary>
        public static void IceShards(Vector2 pos, int count, float speed = 7f, bool sakura = false)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(20f, 160f);
                float s = Random.Range(0.08f, 0.2f);
                var col = Color.Lerp(sakura ? new Color(1f, 0.55f, 0.8f) : MockArt.IceMid, Color.white, Random.value * 0.6f);
                var v = Spawn(MockArt.Diamond, pos, Quaternion.Euler(0f, 0f, Random.Range(0f, 90f)),
                    new Vector3(s, s * 1.6f, 1f), new Vector3(s * 0.4f, s * 0.6f, 1f), col, Random.Range(0.3f, 0.55f), 32);
                v.velocity = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * Random.Range(speed * 0.5f, speed);
                v.gravity = 25f;
                v.spin = Random.Range(-720f, 720f);
            }
        }

        /// <summary>地面から氷柱を一列に突き出す。dir の向きへ順番に生える。</summary>
        public static void IceSpikes(Vector2 start, int dir, int count, float spacing, float height, float interval)
        {
            for (int i = 0; i < count; i++)
            {
                float h = height * Mathf.Lerp(0.75f, 1.15f, count <= 1 ? 1f : i / (float)(count - 1));
                MockHolo.SpikeAt(start + new Vector2(dir * spacing * i, 0f), h * 1.25f, (0.45f + h * 0.12f) * 2f, dir, i * interval); // ホログラムの氷柱
                MockIceShardsLater.Spawn(start + new Vector2(dir * spacing * i, 0f), i * interval);
            }
        }

        /// <summary>足元から左右に氷柱を広げる。</summary>
        public static void IceBurst(Vector2 center, int perSide, float spacing, float height)
        {
            MockHolo.SpikeAt(center, height * 1.5f, 1.6f, 1, 0f);
            IceSpikes(center + new Vector2(spacing, 0f), 1, perSide, spacing, height, 0.03f);
            IceSpikes(center - new Vector2(spacing, 0f), -1, perSide, spacing, height, 0.03f);
            Impact(center + new Vector2(0f, 0.4f), MockArt.IceMid);
        }

        void Update() => Step(Time.deltaTime);

        /// <summary>dt秒ぶん進める（止めた時間の中で1Fずつ撮るときにも使う）。</summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;
            life -= dt;
            if (life <= 0f)
            {
                gameObject.SetActive(false); // 同じフレーム内でも二度と映らないように
                Destroy(gameObject);
                return;
            }
            float t = 1f - life / maxLife;
            velocity.y -= gravity * dt;
            transform.position += (Vector3)(velocity * dt);
            if (spin != 0f) transform.Rotate(0f, 0f, spin * dt);
            transform.localScale = Vector3.Lerp(startScale, endScale, t);
            var c = color;
            c.a *= 1f - t * t;
            sr.color = c;
        }
    }

    /// <summary>少し遅れて氷のかけらを散らす（ホログラムの氷柱の出だしに合わせる）。</summary>
    public sealed class MockIceShardsLater : MonoBehaviour
    {
        float delay;

        public static void Spawn(Vector2 pos, float delay)
        {
            var go = new GameObject("IceShardsLater");
            go.transform.SetParent(MockVfx.Root, false);
            go.transform.position = pos;
            go.AddComponent<MockIceShardsLater>().delay = delay;
        }

        void Update()
        {
            delay -= Time.deltaTime;
            if (delay > 0f) return;
            MockVfx.IceShards(transform.position, 3, 5f);
            Destroy(gameObject);
        }
    }

    /// <summary>地面から突き出して、少し残ってから砕ける氷柱。</summary>
    public sealed class MockIceSpike : MonoBehaviour
    {
        const float Grow = 0.06f, Hold = 0.3f, Fade = 0.16f;

        SpriteRenderer sr;
        float delay, t, height, width;
        bool started, shattered;

        public static void Spawn(Vector2 basePos, float height, float width, int dir, float delay)
        {
            var sr = MockSprites.Create("IceSpike", MockVfx.Root, MockArt.IceSpike, Color.white, 29);
            var s = sr.gameObject.AddComponent<MockIceSpike>();
            s.sr = sr;
            s.height = height;
            s.width = width;
            s.delay = delay;
            sr.enabled = false;
            sr.transform.position = new Vector3(basePos.x, basePos.y - 0.05f, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, -dir * Random.Range(4f, 16f)); // 進む向きへ少し傾ける
            sr.transform.localScale = new Vector3(width, 0.01f, 1f);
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
                MockVfx.IceShards(transform.position, 3, 5f);
            }

            t += Time.deltaTime;
            float h = t < Grow ? height * (1f - Mathf.Pow(1f - t / Grow, 3f)) : height;
            float alpha = 1f;
            if (t > Grow + Hold)
            {
                float k = (t - Grow - Hold) / Fade;
                if (!shattered)
                {
                    shattered = true;
                    MockVfx.IceShards(transform.position + transform.up * height * 0.5f, 6, 6f);
                }
                alpha = 1f - k;
                h *= 1f - k * 0.35f;
                if (k >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            transform.localScale = new Vector3(width, h, 1f);
            sr.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
