using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>位置・速度・地形との当たりを持つキャラの基底。Pos は足元の中心。</summary>
    public abstract class MockBody : MonoBehaviour
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public Vector2 Size = new Vector2(0.8f, 1.8f);
        public bool Grounded;
        public int Facing = 1;
        public int Hitstop;

        protected MockWorld World;
        protected SpriteRenderer Body;
        protected Vector2 VisualScale = Vector2.one;

        public Aabb Hurtbox => new Aabb(Pos + new Vector2(0f, Size.y * 0.5f), Size);

        public virtual void Init(MockWorld world, Vector2 pos, Color color, int order)
        {
            World = world;
            Pos = pos;
            Body = MockSprites.CreateBox("Body", transform, color, order);
            transform.position = new Vector3(pos.x, pos.y, 0f);
        }

        /// <summary>重力をかけて移動し、地形で押し戻す。着地した瞬間なら true。</summary>
        protected bool Integrate(float gravityScale)
        {
            float dt = MockWorld.Dt;
            bool wasGrounded = Grounded;

            Vel.y -= World.Gravity * gravityScale * dt;
            if (Vel.y < -World.MaxFallSpeed) Vel.y = -World.MaxFallSpeed;

            // X方向
            Pos.x += Vel.x * dt;
            foreach (var s in World.Solids)
            {
                if (s.OneWay) continue;
                var box = Hurtbox;
                if (!box.Overlaps(s.Box)) continue;
                // 上に乗っているだけの時は横に押し戻さない
                if (box.Min.y >= s.Box.Max.y - 0.05f) continue;
                if (box.Center.x < s.Box.Center.x) Pos.x = s.Box.Min.x - Size.x * 0.5f;
                else Pos.x = s.Box.Max.x + Size.x * 0.5f;
                Vel.x = 0f;
            }

            // Y方向
            float prevBottom = Pos.y;
            Pos.y += Vel.y * dt;
            Grounded = false;
            foreach (var s in World.Solids)
            {
                var box = Hurtbox;
                if (!box.Overlaps(s.Box)) continue;
                if (s.OneWay)
                {
                    if (Vel.y <= 0f && prevBottom >= s.Box.Max.y - 0.001f)
                    {
                        Pos.y = s.Box.Max.y;
                        Vel.y = 0f;
                        Grounded = true;
                    }
                }
                else if (Vel.y <= 0f)
                {
                    Pos.y = s.Box.Max.y;
                    Vel.y = 0f;
                    Grounded = true;
                }
                else
                {
                    Pos.y = s.Box.Min.y - Size.y;
                    Vel.y = 0f;
                }
            }

            return Grounded && !wasGrounded;
        }

        public virtual void SyncView()
        {
            // ヒットストップ中は少し震わせる
            float jitter = Hitstop > 0 && this is MockDummy ? Random.Range(-0.06f, 0.06f) : 0f;
            transform.position = new Vector3(Pos.x + jitter, Pos.y, 0f);
            VisualScale = Vector2.Lerp(VisualScale, Vector2.one, 1f - Mathf.Exp(-18f * Time.deltaTime));
            Body.transform.localScale = new Vector3(Size.x * VisualScale.x, Size.y * VisualScale.y, 1f);
            Body.transform.localPosition = new Vector3(0f, Size.y * VisualScale.y * 0.5f, 0f);
        }

        public void Squash(float x, float y) => VisualScale = new Vector2(x, y);
    }
}
