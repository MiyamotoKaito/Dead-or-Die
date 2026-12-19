using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>斬撃・火花・残像の簡易エフェクト。実時間で動く。</summary>
    public sealed class MockVfx : MonoBehaviour
    {
        static Transform root;

        SpriteRenderer sr;
        float life, maxLife;
        Vector2 velocity;
        Vector3 startScale, endScale;
        Color color;

        static MockVfx Spawn(Vector2 pos, Vector3 scale, Vector3 endScale, float angle, Color color, float life, int order)
        {
            if (root == null) root = new GameObject("MockVfx").transform;
            var sr = MockSprites.CreateBox("Vfx", root, color, order);
            var v = sr.gameObject.AddComponent<MockVfx>();
            v.sr = sr;
            v.life = v.maxLife = life;
            v.color = color;
            v.startScale = scale;
            v.endScale = endScale;
            sr.transform.position = new Vector3(pos.x, pos.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            sr.transform.localScale = scale;
            return v;
        }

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

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            float t = 1f - life / maxLife;
            transform.position += (Vector3)(velocity * Time.deltaTime);
            transform.localScale = Vector3.Lerp(startScale, endScale, t);
            var c = color;
            c.a *= 1f - t * t;
            sr.color = c;
        }
    }
}
