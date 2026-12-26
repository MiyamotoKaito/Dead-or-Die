using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>殴られ役の敵。のけぞり・浮き・叩きつけバウンド・ダウン・起き上がりだけを持つ。</summary>
    public sealed class MockDummy : MockBody
    {
        public enum State { Idle, Hitstun, Air, Knockdown, GetUp }

        public int Id;
        public float Shade = 1f; // 必殺技の暗転で体を沈める（1=そのまま）
        public bool Inked;       // 必殺技で画面が白く飛ぶ瞬間は、覆う白より手前に黒い影絵で出す
        int baseOrder;
        public State Current { get; private set; }
        int timer;
        bool bounced;
        int flash;
        float iceTime; // 氷のノイズをかぶせている残り時間
        Vector2 home;

        static readonly Color IdleColor = new Color(0.9f, 0.35f, 0.35f);
        static readonly Color HurtColor = new Color(1f, 0.6f, 0.3f);
        static readonly Color IceColor = new Color(0.10f, 0.22f, 0.45f);
        static readonly Color DownColor = new Color(0.5f, 0.4f, 0.4f);

        public bool CanBeHit => Current != State.Knockdown && Current != State.GetUp;
        public bool InCombo => Current == State.Hitstun || Current == State.Air || Hitstop > 0;

        public override void Init(MockWorld world, Vector2 pos, Color color, int order)
        {
            base.Init(world, pos, color, order);
            baseOrder = order;
            home = pos;
        }

        public void ResetToHome()
        {
            Pos = home;
            Vel = Vector2.zero;
            Current = State.Idle;
            Hitstop = 0;
        }

        public void ReceiveHit(HitWindow h, int attackerFacing, float hitstopScale)
        {
            Hitstop = Mathf.RoundToInt(h.Hitstop * hitstopScale);
            flash = 3;
            Facing = -attackerFacing;
            Vel.x = h.Knockback.x * attackerFacing;

            bool airborne = !Grounded || Current == State.Air;
            if (h.Knockback.y > 0f)
            {
                Vel.y = airborne ? Mathf.Max(h.Knockback.y, Vel.y) : h.Knockback.y;
                Current = State.Air;
                bounced = false;
            }
            else if (h.Knockback.y < 0f)
            {
                Vel.y = h.Knockback.y; // 叩きつけ
                Current = State.Air;
            }
            else if (airborne)
            {
                Vel.y = Mathf.Max(Vel.y * 0.3f, World.AirHitFloat); // 空中で当て続けると浮いたまま
                Current = State.Air;
            }
            else
            {
                Current = State.Hitstun;
            }
            timer = h.Hitstun;
            Squash(0.8f, 1.15f);
        }

        /// <summary>体を暗い青にして、上に重ねる氷のノイズを見せる。</summary>
        public void Ice(float frames) => iceTime = frames / 60f;

        public void Tick()
        {
            if (Hitstop > 0)
            {
                Hitstop--;
                return;
            }

            switch (Current)
            {
                case State.Idle:
                    Vel.x = Mathf.MoveTowards(Vel.x, 0f, 40f * MockWorld.Dt);
                    if (World.Player != null) Facing = World.Player.Pos.x > Pos.x ? 1 : -1;
                    Integrate(1f);
                    break;

                case State.Hitstun:
                    Vel.x = Mathf.MoveTowards(Vel.x, 0f, 30f * MockWorld.Dt);
                    Integrate(1f);
                    if (!Grounded) Current = State.Air;
                    else if (--timer <= 0) Current = State.Idle;
                    break;

                case State.Air:
                    Vel.x = Mathf.MoveTowards(Vel.x, 0f, 4f * MockWorld.Dt);
                    float fallSpeed = -Vel.y;
                    if (Integrate(World.JuggleGravityScale) || (Grounded && Vel.y <= 0f))
                    {
                        if (fallSpeed > 12f && !bounced)
                        {
                            // 叩きつけで強く落ちたら一度バウンド
                            bounced = true;
                            Vel.y = 8f;
                            Grounded = false;
                            World.Shake(0.12f);
                            MockVfx.Spark(Pos, new Color(1f, 0.8f, 0.5f), 5);
                        }
                        else
                        {
                            Current = State.Knockdown;
                            timer = 40;
                            Vel.x = 0f;
                            Squash(1.3f, 0.5f);
                        }
                    }
                    break;

                case State.Knockdown:
                    Integrate(1f);
                    if (--timer <= 0) { Current = State.GetUp; timer = 14; }
                    break;

                case State.GetUp:
                    Integrate(1f);
                    if (--timer <= 0) Current = State.Idle;
                    break;
            }

            // 落下しすぎたら戻す
            if (Pos.y < -10f) ResetToHome();
        }

        public override void SyncView()
        {
            base.SyncView();
            if (flash > 0 && Hitstop > 0) Body.color = Color.white;
            else if (iceTime > 0f) Body.color = IceColor;
            else if (Current == State.Knockdown || Current == State.GetUp) Body.color = DownColor;
            else if (InCombo) Body.color = HurtColor;
            else Body.color = IdleColor;
            if (Shade < 1f) Body.color = new Color(Body.color.r * Shade, Body.color.g * Shade, Body.color.b * Shade, Body.color.a);
            if (Inked) Body.color = MockSuper.InkBlack;
            Body.sortingOrder = Inked ? MockSuper.InkOrder : baseOrder;
            if (Hitstop <= 0 && flash > 0) flash--;
            if (iceTime > 0f) iceTime -= Time.deltaTime;

            // ダウン中は横倒しに見せる
            if (Current == State.Knockdown)
            {
                Body.transform.localScale = new Vector3(Size.y, Size.x * 0.6f, 1f);
                Body.transform.localPosition = new Vector3(0f, Size.x * 0.3f, 0f);
            }
        }
    }
}
