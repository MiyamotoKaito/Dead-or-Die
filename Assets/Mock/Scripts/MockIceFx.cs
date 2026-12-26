using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// 「中」4段で試している新しい演出（発光・三日月の斬撃・締めの氷・ヒットの光）。
    /// Enabled を切ると元の演出に戻る（再生中は F3）。時間はすべて60F換算。
    /// </summary>
    public static class MockIceFx
    {
        public static bool Enabled = true;

        /// <summary>締めの輪が出てから結晶が弾けるまで。</summary>
        public const int BurstDelay = 20;

        const int FrontOrder = 34;
        static Material material;
        static Volume bloom;

        internal static Material Material
        {
            get
            {
                if (material == null)
                {
                    var sh = Resources.Load<Shader>("MockIceFx");
                    if (sh != null) material = new Material(sh);
                }
                return material;
            }
        }

        /// <summary>カメラの発光を今の設定に合わせる。1を超える明るさ（斬撃と氷）だけがにじむ。</summary>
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
            data.renderPostProcessing = Enabled;
        }

        /// <summary>
        /// 三日月の斬撃。角度は右向きのときの値（0=前, 90=真上）。flat を小さくすると横回転の平たい輪になる。
        /// </summary>
        public static void Slash(Vector2 center, int facing, float radius, float fromDeg, float toDeg,
            float thick = 0.42f, float flat = 1f, float tilt = 0f, float life = 14f, bool sakura = false)
        {
            float size = radius * 2f * 1.15f; // シェーダー側の余白と合わせる
            MockIceQuad.Spawn(0, center, new Vector2(size * facing, size * flat), tilt * facing, life,
                new Vector4(fromDeg * Mathf.Deg2Rad, toDeg * Mathf.Deg2Rad, thick, 2.2f), FrontOrder, sakura: sakura);
        }

        /// <summary>締め：白い輪 → 氷の紋様 → 少し遅れて結晶が弾ける。</summary>
        public static void Finisher(MockWorld world, Vector2 center, int facing, float radius)
        {
            MockIceQuad.Spawn(1, center, new Vector2(radius * 2.3f * facing, radius * 0.95f), 6f * facing, BurstDelay + 10f,
                new Vector4(BurstDelay, 0f, 0f, 0f), 9);
            MockIceBurst.Spawn(world, null, center, facing, 5.2f, 14, 0.3f, BurstDelay);
        }

        /// <summary>当たった相手ごとの光の針・雪の輪・ノイズ。</summary>
        public static void Hit(MockWorld world, MockDummy target, Vector2 contact, int facing, float angle, bool finisher, bool sakura = false)
        {
            float size = finisher ? 6.4f : 4.8f;
            MockIceQuad.Spawn(2, contact, new Vector2(size, size), (angle + Random.Range(-14f, 14f)) * facing, finisher ? 22f : 18f,
                new Vector4(finisher ? 0.36f : 0.28f, 0.045f, 0f, 0f), FrontOrder + 1, sakura: sakura);
            if (sakura) return; // 桜色の大剣は、相手を凍らせる見た目（青いノイズ）を出さない
            MockIceQuad.Spawn(3, Vector2.zero, new Vector2(target.Size.x * 1.6f, target.Size.y), 0f, 22f, Vector4.zero, 12, target);
            target.Ice(22f);
            if (finisher) MockIceBurst.Spawn(world, target, contact, facing, 2.6f, 8, 0f, BurstDelay + 12f); // ヒットストップの分だけ遅らせ、締めの輪と同時に弾けさせる
        }
    }

    /// <summary>MockIceFx シェーダーで描く板1枚。</summary>
    public sealed class MockIceQuad : MonoBehaviour
    {
        static readonly int FrameId = Shader.PropertyToID("_F"), ModeId = Shader.PropertyToID("_Mode"),
            LifeId = Shader.PropertyToID("_Life"), ParamId = Shader.PropertyToID("_P"), SakuraId = Shader.PropertyToID("_Sakura");

        SpriteRenderer sr;
        MaterialPropertyBlock block;
        MockDummy follow;
        float frame, life;

        public static void Spawn(int mode, Vector2 pos, Vector2 size, float angle, float life, Vector4 param, int order, MockDummy follow = null, bool sakura = false)
        {
            if (MockIceFx.Material == null) return;
            var sr = MockSprites.Create("IceFx", MockVfx.Root, MockSprites.White, Color.white, order);
            sr.sharedMaterial = MockIceFx.Material;
            sr.transform.position = pos;
            sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            sr.transform.localScale = new Vector3(size.x, size.y, 1f);
            var q = sr.gameObject.AddComponent<MockIceQuad>();
            q.sr = sr;
            q.life = life;
            q.follow = follow;
            q.block = new MaterialPropertyBlock();
            sr.GetPropertyBlock(q.block);
            q.block.SetFloat(ModeId, mode);
            q.block.SetFloat(LifeId, life);
            q.block.SetVector(ParamId, param);
            q.block.SetFloat(SakuraId, sakura ? 1f : 0f);
            q.Apply();
        }

        void Apply()
        {
            block.SetFloat(FrameId, frame);
            sr.SetPropertyBlock(block);
            if (follow != null) transform.position = follow.Hurtbox.Center;
        }

        void LateUpdate()
        {
            frame += Time.deltaTime * 60f;
            if (frame >= life) Destroy(gameObject);
            else Apply();
        }
    }

    /// <summary>少し遅れて弾ける氷の結晶。target があればその相手を追いかける。</summary>
    public sealed class MockIceBurst : MonoBehaviour
    {
        MockWorld world;
        MockDummy target;
        int facing, count;
        float delay, size, shake;

        public static void Spawn(MockWorld world, MockDummy target, Vector2 pos, int facing, float size, int count, float shake, float delay)
        {
            var go = new GameObject("IceBurstLater");
            go.transform.SetParent(MockVfx.Root, false);
            go.transform.position = pos;
            var b = go.AddComponent<MockIceBurst>();
            b.world = world;
            b.target = target;
            b.facing = facing;
            b.size = size;
            b.count = count;
            b.shake = shake;
            b.delay = delay;
        }

        void Update()
        {
            delay -= Time.deltaTime * 60f;
            if (delay > 0f) return;
            Vector2 pos = target != null ? target.Hurtbox.Center : (Vector2)transform.position;
            MockHolo.Fan(pos, facing, size, count, target != null ? 0f : 15f, target != null ? 330f : 165f, 0.004f, 0.42f);
            if (target == null) MockVfx.IceSpikes(new Vector2(pos.x - 1.2f * facing, pos.y - 0.55f), facing, 5, 0.75f, 1.5f, 0.02f); // 地面からも突き出す
            MockVfx.IceShards(pos, count, 11f);
            if (shake > 0f && world != null) world.Shake(shake);
            Destroy(gameObject);
        }
    }
}
