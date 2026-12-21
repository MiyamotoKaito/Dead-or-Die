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

        /// <summary>パーツで描くキャラの見た目（null なら箱で描く）。</summary>
        public MockPuppet Puppet { get; private set; }
        /// <summary>技の演出から画面揺れなどを呼ぶための参照。</summary>
        public MockWorld Stage => World;
        public MockCharacter Character { get; private set; }
        public Color SparkColor => Character != null ? Character.SparkColor : new Color(1f, 0.95f, 0.7f);
        public bool IsDashing => state == State.Dash;
        public Vector2 ViewScale => VisualScale;

        public bool IsActing => state != State.Neutral;
        public string StateLabel => state == State.Move ? CurrentMove.Name : state == State.Dash ? "ダッシュ" : (Grounded ? "地上" : "空中");

        public override void Init(MockWorld world, Vector2 pos, Color color, int order)
        {
            base.Init(world, pos, color, order);
            blade = MockSprites.CreateBox("Blade", transform, new Color(0.9f, 0.95f, 1f), order + 1);
        }

        /// <summary>キャラを差し替える（技・見た目）。状態はニュートラルに戻す。</summary>
        public void SetCharacter(MockCharacter c)
        {
            Character = c;
            Moves = c.CreateMoves();
            if (c.UsePuppet && Puppet == null) Puppet = MockPuppet.Create(transform, 11);
            if (!c.UsePuppet && Puppet != null)
            {
                Destroy(Puppet.gameObject);
                Puppet = null;
            }
            if (Puppet != null) Puppet.UseFrames(c.Frames);
            Body.enabled = Puppet == null;
            blade.enabled = Puppet == null;
            EnterNeutral();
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
            if (TryAttackFrom(Grounded ? Moves.GroundIdle : Moves.AirIdle)) return true;
            if (TryJump()) return true;
            return false;
        }

        // ---------------- Move ----------------
        void TickMove()
        {
            MoveFrame++;
            var m = CurrentMove;
            foreach (var ev in m.Events)
                if (ev.Frame == MoveFrame) ev.Fx(this);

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
            if (MoveFrame >= m.ComboFrom && MoveFrame <= m.ComboTo && TryAttackFrom(m)) return;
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
            if (MoveFrame >= m.Total)
            {
                // 一連の動作は、出し切ったら向きを保ったまま次の技へ自動で移る
                if (m.FollowUp != null) StartMove(m.FollowUp, keepFacing: true);
                else EnterNeutral();
            }
        }

        void StartMove(MockMove m, bool keepFacing = false)
        {
            if (!keepFacing && Input.MoveX != 0f) Facing = Input.MoveX > 0 ? 1 : -1; // 技の出だしだけ振り向ける
            state = State.Move;
            CurrentMove = m;
            MoveFrame = 0;
            hitThisMove = false;
            hitKeys.Clear();
            slashEmittedFrame = -1;
            TickMove(); // 入力したTickから1フレーム目を進める
        }

        static readonly (MockButton input, AttackButton button)[] AttackButtons =
        {
            // 同時に押されていたら重い方を優先
            (MockButton.Heavy, AttackButton.Heavy),
            (MockButton.Medium, AttackButton.Medium),
            (MockButton.Light, AttackButton.Light),
        };

        /// <summary>溜まっている攻撃入力から、コンボグラフで次の技を探して出す。</summary>
        bool TryAttackFrom(MockMove from)
        {
            foreach (var (input, button) in AttackButtons)
            {
                if (!Input.Has(input)) continue;
                var next = Moves.Next(from, button, DirFor(input));
                if (next == null) continue; // つながらない入力は捨てずに残す（受付が開いたら出る）
                Input.Consume(input);
                StartMove(next);
                return true;
            }
            return false;
        }

        AttackDir DirFor(MockButton b)
        {
            // 押した瞬間の方向を優先する（ヒットストップ中に離しても派生が出るように）
            if (Input.UpFor(b)) return AttackDir.Up;
            if (Input.DownFor(b)) return AttackDir.Down;
            return AttackDir.Neutral;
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

            if (dashFrame % 2 == 0)
            {
                if (Puppet != null) Puppet.Afterimage(new Color(0.55f, 0.85f, 1f, 0.4f));
                else MockVfx.Afterimage(Pos, Size, new Color(0.3f, 0.75f, 1f, 0.5f));
            }

            if (dashFrame >= 4 && TryAttackFrom(Grounded ? Moves.GroundDash : Moves.AirDash)) return;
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
            if (state != State.Move)
            {
                if (Puppet != null) Puppet.TickTrail(this);
                return;
            }
            if (MoveFrame == slashEmittedFrame) return; // ヒットストップ中は進めない
            slashEmittedFrame = MoveFrame;
            if (Puppet != null)
            {
                Puppet.TickTrail(this); // パーツで描くキャラは剣の通り道を残像で見せる
                return;
            }
            foreach (var h in CurrentMove.Hits)
            {
                if (MoveFrame != h.Start) continue;
                var box = WorldBox(h);
                float angle = Facing > 0 ? h.SlashAngle : 180f - h.SlashAngle;
                float length = Mathf.Max(box.Size.x, box.Size.y) * 1.15f;
                MockVfx.Slash(box.Center, length, angle, CurrentMove.SlashColor, CurrentMove.SlashWidth);
            }
        }

        public override void SyncView()
        {
            base.SyncView();
            if (Puppet != null)
            {
                Puppet.Render(this, Time.deltaTime);
                return;
            }
            bool charging = state == State.Move && MoveFrame <= CurrentMove.ChargeUntil;
            if (charging)
            {
                // 溜め中は橙に明滅させて「来るぞ」を見せる
                float t = Mathf.PingPong(Time.time * 18f, 1f);
                Body.color = Color.Lerp(new Color(1f, 0.55f, 0.2f), new Color(1f, 0.9f, 0.6f), t);
            }
            else
            {
                Body.color = state == State.Dash ? new Color(0.6f, 0.9f, 1f) :
                             SkillCooldown > 0 && CurrentMove == Moves.Skill ? new Color(1f, 0.9f, 0.5f) : BodyColor;
            }

            // 刀の向き（溜め中は背中側に振りかぶる、攻撃中は前に突き出す）
            bool attacking = state == State.Move && !charging;
            if (charging)
            {
                blade.transform.localPosition = new Vector3(-Facing * 0.45f, Size.y * 0.85f, 0f);
                blade.transform.localScale = new Vector3(1.3f, 0.12f, 1f);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, Facing * -35f);
                return;
            }
            blade.transform.localPosition = new Vector3(Facing * (attacking ? 0.75f : 0.35f), Size.y * 0.55f, 0f);
            blade.transform.localScale = new Vector3(attacking ? 1.1f : 0.15f, attacking ? 0.08f : 0.9f, 1f);
            blade.transform.localRotation = Quaternion.Euler(0f, 0f, attacking ? 0f : Facing * -20f);
        }
    }
}
