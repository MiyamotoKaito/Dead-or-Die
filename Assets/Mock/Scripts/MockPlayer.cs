using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>刀のスピード型・仮キャラ。状態は Neutral / Move / Dash の3つだけ。</summary>
    public sealed class MockPlayer : MockBody
    {
        enum State { Neutral, Move, Dash }

        public MockInput Input;
        public MockMoveSet Moves;

        State state;
        public MockMove CurrentMove { get; private set; }
        public int MoveFrame { get; private set; }
        bool hitThisMove;
        int slashEmittedFrame = -1;
        readonly HashSet<int> hitKeys = new HashSet<int>();

        int dashFrame;
        int airJumpsLeft;
        int airDashesLeft;
        public int SkillCooldown { get; private set; }

        SpriteRenderer blade;
        static readonly Color BodyColor = new Color(0.30f, 0.75f, 1f);

        public bool IsActing => state != State.Neutral;
        public string StateLabel => state == State.Move ? CurrentMove.Name : state == State.Dash ? "ダッシュ" : (Grounded ? "地上" : "空中");

        public override void Init(MockWorld world, Vector2 pos, Color color, int order)
        {
            base.Init(world, pos, color, order);
            blade = MockSprites.CreateBox("Blade", transform, new Color(0.9f, 0.95f, 1f), order + 1);
        }

        public void Tick()
        {
            if (Hitstop > 0)
            {
                Hitstop--;
                return; // 止まっている間も入力は溜めておく（Ageしない）
            }

            if (SkillCooldown > 0) SkillCooldown--;
            if (Grounded)
            {
                airJumpsLeft = World.AirJumps;
                airDashesLeft = World.AirDashes;
            }

            switch (state)
            {
                case State.Neutral: TickNeutral(); break;
                case State.Move: TickMove(); break;
                case State.Dash: TickDash(); break;
            }

            Input.Age();
        }

        // ---------------- Neutral ----------------
        void TickNeutral()
        {
            if (TryStartFromNeutral()) return;

            float target = Input.MoveX * World.RunSpeed;
            float accel = Grounded ? World.GroundAccel : World.AirAccel;
            Vel.x = Mathf.MoveTowards(Vel.x, target, accel * MockWorld.Dt);
            if (Input.MoveX != 0f) Facing = Input.MoveX > 0 ? 1 : -1;

            if (Integrate(1f)) OnLand();
        }

        bool TryStartFromNeutral()
        {
            if (TrySkill()) return true;
            if (TryDash()) return true;
            if (Input.Has(MockButton.Attack))
            {
                Input.Consume(MockButton.Attack);
                var input = CurrentComboInput();
                MockMove m;
                if (Grounded) m = input == ComboInput.UpAttack ? Moves.GroundUp : Moves.GroundAttack;
                else m = input == ComboInput.DownAttack ? Moves.AirDown : Moves.AirAttack;
                StartMove(m);
                return true;
            }
            if (TryJump()) return true;
            return false;
        }

        // ---------------- Move ----------------
        void TickMove()
        {
            MoveFrame++;
            var m = CurrentMove;

            bool vxSet = false;
            foreach (var imp in m.Impulses)
            {
                if (MoveFrame < imp.Start || MoveFrame > imp.End) continue;
                if (imp.Vx.HasValue) { Vel.x = imp.Vx.Value * Facing; vxSet = true; }
                if (imp.Vy.HasValue) Vel.y = imp.VyIsMin ? Mathf.Max(Vel.y, imp.Vy.Value) : imp.Vy.Value;
            }
            if (!vxSet) Vel.x = Mathf.MoveTowards(Vel.x, 0f, (Grounded ? 60f : 15f) * MockWorld.Dt);

            // キャンセル（優先度：スキル > ダッシュ > コンボ > ジャンプ）
            if (MoveFrame >= m.SkillCancelFrom && TrySkill()) return;
            if (MoveFrame >= m.DashCancelFrom && TryDash()) return;
            if (MoveFrame >= m.ComboFrom && MoveFrame <= m.ComboTo && Input.Has(MockButton.Attack))
            {
                var next = Moves.Next(m, CurrentComboInput());
                if (next != null)
                {
                    Input.Consume(MockButton.Attack);
                    StartMove(next);
                    return;
                }
            }
            if (MoveFrame >= m.JumpCancelFrom && hitThisMove && TryJump()) return;

            bool landed = Integrate(m.GravityScale);

            if (m.Air && Grounded && MoveFrame > 1)
            {
                OnLand();
                if (m.LandMove != null) StartMove(m.LandMove);
                else EnterNeutral();
                return;
            }
            if (landed && MoveFrame >= m.LandCheckFrom)
            {
                OnLand();
                EnterNeutral();
                return;
            }
            if (MoveFrame >= m.Total) EnterNeutral();
        }

        void StartMove(MockMove m)
        {
            if (Input.MoveX != 0f) Facing = Input.MoveX > 0 ? 1 : -1; // 技の出だしだけ振り向ける
            state = State.Move;
            CurrentMove = m;
            MoveFrame = 0;
            hitThisMove = false;
            hitKeys.Clear();
            slashEmittedFrame = -1;
            TickMove(); // 入力したTickから1フレーム目を進める
        }

        ComboInput CurrentComboInput()
        {
            // 攻撃ボタンを押した瞬間の方向を優先する（ヒットストップ中に離しても派生が出るように）
            if (Input.AttackUp || Input.Up) return ComboInput.UpAttack;
            if ((Input.AttackDown || Input.Down) && !Grounded) return ComboInput.DownAttack;
            return ComboInput.Attack;
        }

        // ---------------- Dash ----------------
        bool TryDash()
        {
            if (!Input.Has(MockButton.Dash)) return false;
            if (!Grounded && airDashesLeft <= 0) return false;
            Input.Consume(MockButton.Dash);
            if (!Grounded) airDashesLeft--;
            if (Input.MoveX != 0f) Facing = Input.MoveX > 0 ? 1 : -1;
            state = State.Dash;
            dashFrame = 0;
            CurrentMove = null;
            Squash(1.3f, 0.8f);
            TickDash();
            return true;
        }

        void TickDash()
        {
            dashFrame++;
            bool air = !Grounded;
            if (dashFrame <= World.DashFrames) Vel.x = Facing * World.DashSpeed;
            else Vel.x = Mathf.MoveTowards(Vel.x, Facing * World.RunSpeed, 120f * MockWorld.Dt);
            if (air && dashFrame <= World.DashFrames) Vel.y = 0f;

            if (dashFrame % 2 == 0) MockVfx.Afterimage(Pos, Size, new Color(0.3f, 0.75f, 1f, 0.5f));

            if (dashFrame >= 4 && Input.Has(MockButton.Attack))
            {
                Input.Consume(MockButton.Attack);
                StartMove(Grounded ? Moves.DashAttack : Moves.AirDashAttack);
                return;
            }
            if (dashFrame >= 4 && TrySkill()) return;
            if (dashFrame >= 4 && TryJump()) return;

            if (Integrate(air && dashFrame <= World.DashFrames ? 0f : 1f)) OnLand();
            if (dashFrame >= World.DashTotal) EnterNeutral();
        }

        // ---------------- Jump / Skill ----------------
        bool TryJump()
        {
            if (!Input.Has(MockButton.Jump)) return false;
            if (!Grounded && airJumpsLeft <= 0) return false;
            Input.Consume(MockButton.Jump);
            if (!Grounded) airJumpsLeft--;
            Vel.y = World.JumpSpeed;
            Vel.x = Input.MoveX * World.RunSpeed;
            if (Input.MoveX != 0f) Facing = Input.MoveX > 0 ? 1 : -1;
            Grounded = false;
            Squash(0.75f, 1.3f);
            EnterNeutral();
            Integrate(1f);
            return true;
        }

        bool TrySkill()
        {
            if (!Input.Has(MockButton.Skill) || SkillCooldown > 0) return false;
            Input.Consume(MockButton.Skill);
            SkillCooldown = World.SkillCooldownFrames;
            StartMove(Moves.Skill);
            return true;
        }

        void EnterNeutral()
        {
            state = State.Neutral;
            CurrentMove = null;
        }

        void OnLand() => Squash(1.25f, 0.8f);

        // ---------------- 攻撃判定 ----------------
        /// <summary>今フレームで有効な攻撃判定を列挙する（ワールド座標）。</summary>
        public IEnumerable<(HitWindow hit, Aabb box)> ActiveHits()
        {
            if (state != State.Move) yield break;
            foreach (var h in CurrentMove.Hits)
            {
                if (MoveFrame < h.Start || MoveFrame > h.End) continue;
                yield return (h, WorldBox(h));
            }
        }

        public Aabb WorldBox(HitWindow h) =>
            new Aabb(Pos + new Vector2(h.Offset.x * Facing, h.Offset.y), h.Size);

        public bool TryRegisterHit(int targetId, HitWindow h) => hitKeys.Add(targetId * 100 + h.Group);

        public void OnHitLanded(HitWindow h)
        {
            hitThisMove = true;
            Hitstop = Mathf.Max(Hitstop, Mathf.RoundToInt(h.Hitstop * World.HitstopScale));
            if (!Grounded) airDashesLeft = World.AirDashes; // 空中で当てたら空中ダッシュ回復
        }

        /// <summary>攻撃判定の出始めに斬撃エフェクトを出す（Tick後に呼ばれる）。</summary>
        public void EmitSlashes()
        {
            if (state != State.Move || MoveFrame == slashEmittedFrame) return;
            slashEmittedFrame = MoveFrame;
            foreach (var h in CurrentMove.Hits)
            {
                if (MoveFrame != h.Start) continue;
                var box = WorldBox(h);
                float angle = Facing > 0 ? h.SlashAngle : 180f - h.SlashAngle;
                float length = Mathf.Max(box.Size.x, box.Size.y) * 1.15f;
                MockVfx.Slash(box.Center, length, angle, CurrentMove.SlashColor);
            }
        }

        public override void SyncView()
        {
            base.SyncView();
            Body.color = state == State.Dash ? new Color(0.6f, 0.9f, 1f) :
                         SkillCooldown > 0 && CurrentMove == Moves.Skill ? new Color(1f, 0.9f, 0.5f) : BodyColor;
            // 刀の向き（攻撃中は前に突き出す）
            bool attacking = state == State.Move;
            blade.transform.localPosition = new Vector3(Facing * (attacking ? 0.75f : 0.35f), Size.y * 0.55f, 0f);
            blade.transform.localScale = new Vector3(attacking ? 1.1f : 0.15f, attacking ? 0.08f : 0.9f, 1f);
            blade.transform.localRotation = Quaternion.Euler(0f, 0f, attacking ? 0f : Facing * -20f);
        }
    }
}
