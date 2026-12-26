using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// 斬撃の演出（発光・三日月の斬撃・ヒットの光）。時間はすべて60F換算。
    /// </summary>
    public static class MockSlashFx
    {
        const int FrontOrder = 34;
        static Material material;
        static Volume bloom;

        internal static Material Material
        {
            get
            {
                if (material == null)
                {
                    var sh = Resources.Load<Shader>("MockSlashFx");
                    if (sh != null) material = new Material(sh);
                }
                return material;
            }
        }

        /// <summary>カメラの発光（ポストプロセス）を入れる。1を超える明るさ（斬撃とヒットの光）だけがにじむ。</summary>
        public static void ApplyBloom(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) return;
            if (bloom == null)
            {
                bloom = new GameObject("MockBloom").AddComponent<Volume>();
                bloom.isGlobal = true;
                bloom.priority = 100f;
                var b = bloom.profile.Add<Bloom>(true);
                b.threshold.Override(1.05f);
                b.intensity.Override(0.8f);
                b.scatter.Override(0.6f);
                b.tint.Override(new Color(0.75f, 0.9f, 1f));
            }
            data.renderPostProcessing = true;
        }

        /// <summary>
        /// 三日月の斬撃。角度は右向きのときの値（0=前, 90=真上）。flat を小さくすると横回転の平たい輪になる。
        /// </summary>
        public static void Slash(Vector2 center, int facing, float radius, float fromDeg, float toDeg,
            float thick = 0.42f, float flat = 1f, float tilt = 0f, float life = 14f)
        {
            float size = radius * 2f * 1.15f; // シェーダー側の余白と合わせる
            MockSlashQuad.Spawn(MockSlashQuad.Crescent, center, new Vector2(size * facing, size * flat), tilt * facing, life,
                new Vector4(fromDeg * Mathf.Deg2Rad, toDeg * Mathf.Deg2Rad, thick, 2.2f), FrontOrder);
        }

        /// <summary>当たった相手ごとの光の針と、とげの輪。</summary>
        public static void Hit(Vector2 contact, int facing, float angle, bool finisher)
        {
            float size = finisher ? 6.4f : 4.8f;
            MockSlashQuad.Spawn(MockSlashQuad.Spark, contact, new Vector2(size, size), (angle + Random.Range(-14f, 14f)) * facing, finisher ? 22f : 18f,
                new Vector4(finisher ? 0.36f : 0.28f, 0.045f, 0f, 0f), FrontOrder + 1);
        }
    }

    /// <summary>MockSlashFx シェーダーで描く板1枚。</summary>
    public sealed class MockSlashQuad : MonoBehaviour
    {
        /// <summary>シェーダーの描き方の番号（_Mode）。</summary>
        public const int Crescent = 0, Spark = 1;

        static readonly int FrameId = Shader.PropertyToID("_F"), ModeId = Shader.PropertyToID("_Mode"),
            LifeId = Shader.PropertyToID("_Life"), ParamId = Shader.PropertyToID("_P");

        SpriteRenderer sr;
        MaterialPropertyBlock block;
        float frame, life;

        public static void Spawn(int mode, Vector2 pos, Vector2 size, float angle, float life, Vector4 param, int order)
        {
            if (MockSlashFx.Material == null) return;
            var sr = MockSprites.Create("SlashFx", MockVfx.Root, MockSprites.White, Color.white, order);
            sr.sharedMaterial = MockSlashFx.Material;
            sr.transform.position = pos;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            sr.transform.localScale = new Vector3(size.x, size.y, 1f);
            var q = sr.gameObject.AddComponent<MockSlashQuad>();
            q.sr = sr;
            q.life = life;
            q.block = new MaterialPropertyBlock();
            sr.GetPropertyBlock(q.block);
            q.block.SetFloat(ModeId, mode);
            q.block.SetFloat(LifeId, life);
            q.block.SetVector(ParamId, param);
            q.Apply();
        }

        void Apply()
        {
            block.SetFloat(FrameId, frame);
            sr.SetPropertyBlock(block);
        }

        void LateUpdate()
        {
            frame += Time.deltaTime * 60f;
            if (frame >= life) Destroy(gameObject);
            else Apply();
        }
    }
}
