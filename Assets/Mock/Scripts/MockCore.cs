using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>モック用の共通ユーティリティ（白い矩形スプライトと矩形判定）。</summary>
    public static class MockSprites
    {
        static Sprite white;

        public static Sprite White
        {
            get
            {
                if (white == null)
                {
                    var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
                    var px = new Color[16];
                    for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                    tex.SetPixels(px);
                    tex.Apply();
                    // 4px / PPU4 = 1ユニット四方
                    white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                }
                return white;
            }
        }

        static Material unlit;

        /// <summary>2Dライトの影響を受けず、指定した色がそのまま出るマテリアル。</summary>
        static Material Unlit
        {
            get
            {
                if (unlit == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    if (shader != null) unlit = new Material(shader);
                }
                return unlit;
            }
        }

        public static SpriteRenderer CreateBox(string name, Transform parent, Color color, int order) =>
            Create(name, parent, White, color, order);

        public static SpriteRenderer Create(string name, Transform parent, Sprite sprite, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (Unlit != null) sr.sharedMaterial = Unlit;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }
    }

    /// <summary>軸平行の矩形。</summary>
    public struct Aabb
    {
        public Vector2 Min;
        public Vector2 Max;

        public Aabb(Vector2 center, Vector2 size)
        {
            Min = center - size * 0.5f;
            Max = center + size * 0.5f;
        }

        public Vector2 Center => (Min + Max) * 0.5f;
        public Vector2 Size => Max - Min;

        public bool Overlaps(Aabb o) =>
            Min.x < o.Max.x && Max.x > o.Min.x && Min.y < o.Max.y && Max.y > o.Min.y;
    }

    /// <summary>地形。OneWay は上からのみ乗れる足場。</summary>
    public sealed class MockSolid
    {
        public Aabb Box;
        public bool OneWay;
    }
}
