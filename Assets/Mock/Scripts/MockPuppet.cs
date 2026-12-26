using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    public enum Ease { Linear, Out, In, Smooth }

    /// <summary>
    /// 1フレーム分の姿勢。右向き・足元を原点にした座標で、角度は度。
    /// 手足は関節角ではなく「手と足首をどこに置くか」で指定し、IKで腕と脚を解く。
    /// </summary>
    public struct Pose
    {
        public float BodyX, BodyY;   // 腰の位置のずれ（しゃがむと BodyY が負）
        public float Lean;           // 上体の前傾（+で前のめり、-で反る）
        public float Head;           // 頭の前傾
        public Vector2 FootF, FootB; // 前脚・後脚の足首の位置
        public float HandAng;        // 肩から見た手の方向（0=前, 90=上, -90=下）
        public float HandReach;      // 腕の伸び具合 0..1
        public float Sword;          // 剣の向き（0=前, 90=上, -90=下）。回転技では360度を超えてよい
        public float TwoHand;        // 1で両手持ち、0で後ろの腕を下ろす
        public float Flip;           // 0.5以上で見た目だけ左右反転（回転斬りで背中側を振る表現）
        public float Twist;          // 上体のひねり。-1=肩を後ろへ引く（肩甲骨を寄せて振りかぶる）, +1=肩を前へ突き出す（振り抜き）

        public static Pose Lerp(Pose a, Pose b, float t) => new Pose
        {
            BodyX = Mathf.LerpUnclamped(a.BodyX, b.BodyX, t),
            BodyY = Mathf.LerpUnclamped(a.BodyY, b.BodyY, t),
            Lean = Mathf.LerpUnclamped(a.Lean, b.Lean, t),
            Head = Mathf.LerpUnclamped(a.Head, b.Head, t),
            FootF = Vector2.LerpUnclamped(a.FootF, b.FootF, t),
            FootB = Vector2.LerpUnclamped(a.FootB, b.FootB, t),
            HandAng = Mathf.LerpUnclamped(a.HandAng, b.HandAng, t),
            HandReach = Mathf.LerpUnclamped(a.HandReach, b.HandReach, t),
            Sword = Mathf.LerpUnclamped(a.Sword, b.Sword, t),
            TwoHand = Mathf.Clamp01(Mathf.LerpUnclamped(a.TwoHand, b.TwoHand, t)),
            Flip = t < 0.5f ? a.Flip : b.Flip,
            Twist = Mathf.LerpUnclamped(a.Twist, b.Twist, t),
        };

        /// <summary>角度を target の近く（±180度以内）に揃える。技をまたいで補間するとき遠回りしないように。</summary>
        public Pose WrapNear(Pose target)
        {
            var p = this;
            p.Sword = target.Sword + Mathf.DeltaAngle(target.Sword, Sword);
            p.HandAng = target.HandAng + Mathf.DeltaAngle(target.HandAng, HandAng);
            return p;
        }
    }

    /// <summary>技のフレームに対応するキーポーズの列。キーの間は補間する。</summary>
    public sealed class PoseClip
    {
        readonly List<float> frames = new List<float>();
        readonly List<Pose> poses = new List<Pose>();
        readonly List<Ease> eases = new List<Ease>();

        /// <summary>frame にこの姿勢になる。ease は直前のキーからここまでの動き方。</summary>
        /// <summary>キーのフレームを付け替える（技の発生・硬直を調整するとき用）。</summary>
        public void Remap(System.Func<float, float> f)
        {
            for (int i = 0; i < frames.Count; i++) frames[i] = f(frames[i]);
        }

        public PoseClip K(float frame, Pose pose, Ease ease = Ease.Smooth)
        {
            frames.Add(frame);
            poses.Add(pose);
            eases.Add(ease);
            return this;
        }

        public Pose Evaluate(float f)
        {
            if (f <= frames[0]) return poses[0];
            for (int i = 1; i < frames.Count; i++)
            {
                if (f > frames[i]) continue;
                float t = (f - frames[i - 1]) / Mathf.Max(0.0001f, frames[i] - frames[i - 1]);
                return Pose.Lerp(poses[i - 1], poses[i], Apply(eases[i], t));
            }
            return poses[poses.Count - 1];
        }

        static float Apply(Ease e, float t)
        {
            switch (e)
            {
                case Ease.Out: return 1f - (1f - t) * (1f - t) * (1f - t);
                case Ease.In: return t * t * t;
                case Ease.Smooth: return t * t * (3f - 2f * t);
                default: return t;
            }
        }
    }

    /// <summary>
    /// パーツを組み合わせたキャラの見た目（メイド・約6.5頭身）。
    /// パーツはすべてこの直下に並べ、姿勢から位置と角度を毎フレーム計算して置く。
    /// </summary>
    public sealed class MockPuppet : MonoBehaviour
    {
        // 体の寸法（全高 約1.8、頭 約0.28 で 6.5頭身）
        const float HipH = 0.90f, Thigh = 0.44f, Shin = 0.44f, Upper = 0.30f, Fore = 0.28f, ArmLen = Upper + Fore;
        static readonly Color BackTint = new Color(0.66f, 0.68f, 0.80f);
        static readonly object Loco = new object();

        struct Rig
        {
            public Vector2 Hip, Neck, SF, SB, HipF, HipB, KneeF, KneeB, AnkleF, AnkleB, ElbowF, ElbowB, G, GB;
            public float Lean, HeadRot, Sword;
        }

        Transform root;
        SpriteRenderer torso, head, hairBack, skirt, thighF, shinF, shoeF, thighB, shinB, shoeB;
        SpriteRenderer upperF, foreF, handF, upperB, foreB, handB, sword, glow;
        readonly List<SpriteRenderer> parts = new List<SpriteRenderer>();
        int baseOrder;

        // 一枚絵モード（AI生成のポーズ絵）。null ならパーツで描く
        MockFrameSet frames;
        SpriteRenderer frame, frameGlow; // frameGlow は絵ごとの光（剣の発光）を重ねる
        static Material glowMaterial;
        // 一枚絵のコマ送りは AnimatorController の AnimationClip で流す。
        // 時計はゲームの技フレーム（60F）が持つので、Animator は自分では進めず、毎回その時刻を指定して評価する
        Animator animator;
        MockClipSections sections; // まとめたクリップの中で、各技がどこにあるか
        readonly HashSet<string> missingStates = new HashSet<string>();
        public bool UsingFrames => frames != null;
        /// <summary>いま出ている一枚絵。演出が、同じ絵を重ねて効果をかけるのに使う。</summary>
        public SpriteRenderer Picture => UsingFrames ? frame : null;
        /// <summary>一枚絵を出すか隠すか（演出が、主人公のいない画面を写し取る間だけ隠す）。</summary>
        public void ShowPicture(bool on)
        {
            if (UsingFrames) frame.enabled = frameGlow.enabled = on;
        }
        public bool UsingAnimator => animator != null && animator.runtimeAnimatorController != null;

        Pose shown, blendFrom;
        float blendT = 1f, blendDur = 0.04f;
        object source;
        bool hasShown;
        float idleTime; // 待機に入ってからの秒数（待機クリップのループ再生に使う）
        const float RunPhasePerUnit = 1.5708f; // 1ユニット進むごとに脚の周期を進める量（走りの速さ 7.5 で1周 約0.42秒。足が地面を滑らない歩幅に合わせてある）
        float runPhase, skirtSway, skirtVel, hairSway, hairVel, glowAlpha;

        Vector2 prevG;
        float prevAng;
        int prevFace;
        bool hasPrev;

        public static MockPuppet Create(Transform parent, int order)
        {
            var go = new GameObject("Puppet");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<MockPuppet>();
            p.Build(order);
            return p;
        }

        void Build(int order)
        {
            root = transform;
            baseOrder = order;
            hairBack = Part("HairBack", MockArt.HairBack, 0, false);
            upperB = Part("UpperArmB", MockArt.UpperArm, 1, true);
            foreB = Part("ForeArmB", MockArt.ForeArm, 2, true);
            handB = Part("HandB", MockArt.Hand, 3, true);
            thighB = Part("ThighB", MockArt.Thigh, 4, true);
            shinB = Part("ShinB", MockArt.Shin, 5, true);
            shoeB = Part("ShoeB", MockArt.ShoeSprite, 6, true);
            thighF = Part("ThighF", MockArt.Thigh, 7, false);
            shinF = Part("ShinF", MockArt.Shin, 8, false);
            shoeF = Part("ShoeF", MockArt.ShoeSprite, 9, false);
            skirt = Part("Skirt", MockArt.Skirt, 10, false);
            torso = Part("Torso", MockArt.Torso, 11, false);
            glow = Part("SwordGlow", MockArt.Glow, 12, false);
            sword = Part("Sword", MockArt.Sword, 13, false);
            head = Part("Head", MockArt.Head, 14, false);   // 担いだ剣は頭の後ろを通す
            upperF = Part("UpperArmF", MockArt.UpperArm, 15, false);
            foreF = Part("ForeArmF", MockArt.ForeArm, 16, false);
            handF = Part("HandF", MockArt.Hand, 17, false);
            glow.color = Color.clear;
        }

        /// <summary>ポーズごとの一枚絵で描く。null を渡すとパーツ描画に戻す。</summary>
        public void UseFrames(MockFrameSet set)
        {
            frames = set;
            if (frame == null) frame = MockSprites.Create("Frame", root, null, Color.white, baseOrder + 11);
            frame.enabled = set != null;
            if (frameGlow == null)
            {
                frameGlow = MockSprites.Create("FrameGlow", frame.transform, null, Color.white, baseOrder + 12);
                if (glowMaterial == null) glowMaterial = new Material(Resources.Load<Shader>("MockGlow"));
                frameGlow.sharedMaterial = glowMaterial;
            }
            frameGlow.enabled = set != null;
            if (animator == null) animator = frame.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = set?.Controller;
            animator.enabled = false; // Update(0) で手動評価する
            animator.fireEvents = false; // クリップのイベントは区切りの目印にだけ使う
            sections = new MockClipSections(set?.Controller);
            foreach (var sr in parts)
                if (sr != glow) sr.enabled = set == null;
        }

        /// <summary>今の状態に対応する区間の名前と、区間の先頭からの時刻（秒）。</summary>
        (string section, float time) AnimState(MockPlayer p)
        {
            const float fps = 60f, eps = 0.01f; // キーちょうどのフレームで前のコマを拾わないよう少しだけ進める
            var m = p.CurrentMove;
            if (m != null && m.Anim != null) return (m.Name, (p.MoveFrame + eps) / fps);
            if (p.IsDashing) return ("Dash", 0f);
            if (!p.Grounded) return (p.Vel.y > 0f ? "JumpUp" : "Fall", 0f);
            if (p.IsSkidding) return ("Skid", (p.SkidFrame + eps) / fps);
            if (p.IsLanding) return ("Land", (p.LandFrame + eps) / fps);
            if (p.ReturnMove != null) return (p.ReturnMove.ReturnName, (p.ReturnFrame + eps) / fps);
            if (Mathf.Abs(p.Vel.x) < 0.3f) return ("Idle", idleTime);
            // 走りの1周（0..2π）を、1コマ1フレームで並べたループクリップの時刻に直す
            return ("Run", Mathf.Repeat(runPhase, Mathf.PI * 2f) / (Mathf.PI * 2f) * frames.RunCount / fps + eps / fps);
        }

        /// <summary>Animator で絵を出す。区間が無ければ false（コードで選ぶ方に戻す）。</summary>
        bool Animate(MockPlayer p)
        {
            if (!UsingAnimator) return false;
            var (name, time) = AnimState(p);
            if (!sections.TryGet(name, out var section) || !animator.HasState(0, section.StateHash))
            {
                if (missingStates.Add(name)) Debug.LogWarning($"[MockPuppet] AnimationClip に区間「{name}」がありません。コードで絵を選びます");
                return false;
            }
            animator.PlayInFixedTime(section.StateHash, 0, section.ToClipTime(time));
            animator.Update(0f);
            return true;
        }

        Sprite PickFrame(MockPlayer p)
        {
            var m = p.CurrentMove;
            if (m != null && m.Anim != null) return frames.ForMove(m.Name, p.MoveFrame);
            if (p.IsDashing) return frames.Loco("Dash");
            if (!p.Grounded) return frames.Loco(p.Vel.y > 0f ? "JumpUp" : "Fall");
            if (p.IsSkidding) return frames.ForMove("Skid", p.SkidFrame);
            if (p.IsLanding) return frames.ForMove("Land", p.LandFrame);
            if (p.ReturnMove != null) return frames.ForMove(p.ReturnMove.ReturnName, p.ReturnFrame);
            if (Mathf.Abs(p.Vel.x) < 0.3f) return frames.Loco("Idle");
            return frames.Run(runPhase);
        }

        SpriteRenderer Part(string name, Sprite s, int order, bool back)
        {
            var sr = MockSprites.Create(name, root, s, back ? BackTint : Color.white, baseOrder + order);
            parts.Add(sr);
            return sr;
        }

        // ---------------- 姿勢の決定 ----------------
        Pose Target(MockPlayer p, float dt)
        {
            var m = p.CurrentMove;
            if (m != null && m.Anim != null) return m.Anim.Evaluate(p.MoveFrame);
            if (p.IsDashing) return MaidPoses.Dash;
            if (!p.Grounded) return Pose.Lerp(MaidPoses.JumpUp, MaidPoses.Fall, Mathf.InverseLerp(6f, -8f, p.Vel.y));

            var idle = MaidPoses.Idle;
            idle.BodyY += Mathf.Sin(Time.time * 3f) * 0.012f; // 呼吸
            float speed = Mathf.Abs(p.Vel.x);
            if (speed < 0.3f) return idle;
            runPhase += speed * dt * RunPhasePerUnit;
            return Pose.Lerp(idle, MaidPoses.Run(runPhase), Mathf.Clamp01(speed / 6f));
        }

        public void Render(MockPlayer p, float dt)
        {
            bool idling = p.CurrentMove == null && !p.IsDashing && !p.IsSkidding && !p.IsLanding && p.ReturnMove == null && p.Grounded && Mathf.Abs(p.Vel.x) < 0.3f;
            idleTime = idling ? idleTime + dt : 0f;
            var target = Target(p, dt);
            object src = p.CurrentMove != null && p.CurrentMove.Anim != null ? p.CurrentMove : Loco;
            if (!hasShown)
            {
                shown = target;
                hasShown = true;
                source = src;
            }
            if (!ReferenceEquals(src, source))
            {
                // 技の切り替わりは一瞬だけ補間してつなぐ
                blendFrom = shown;
                blendT = 0f;
                blendDur = src == Loco ? 0.10f : 0.035f;
                source = src;
            }
            if (blendT < 1f)
            {
                blendT = Mathf.Min(1f, blendT + dt / blendDur);
                float k = blendT * blendT * (3f - 2f * blendT);
                shown = Pose.Lerp(blendFrom.WrapNear(target), target, k);
            }
            else if (src == Loco) shown = Pose.Lerp(shown.WrapNear(target), target, 1f - Mathf.Exp(-24f * dt));
            else shown = target;

            // スカートと髪は速度に遅れてなびく
            float fwd = p.Vel.x * p.Facing;
            float air = p.Grounded ? 0f : -p.Vel.y;
            Spring(ref skirtSway, ref skirtVel, Mathf.Clamp(fwd * 1.4f + air * 0.6f, -8f, 16f), dt, 16f);
            Spring(ref hairSway, ref hairVel, Mathf.Clamp(fwd * 3f + air * 1.6f, -15f, 45f), dt, 10f);

            int face = p.Facing * (shown.Flip >= 0.5f ? -1 : 1);
            var vs = p.ViewScale;
            root.localScale = new Vector3(face * vs.x, vs.y, 1f);
            Apply(Solve(shown));

            if (frames != null)
            {
                if (!Animate(p))
                {
                    var picked = PickFrame(p);
                    if (picked != null) frame.sprite = picked;
                }
                frameGlow.sprite = frames.GlowFor(frame.sprite);
                // 絵には向きの反転が描き込み済みなので、体の向きだけで左右を決める
                float side = Mathf.Sign(root.localScale.x) * p.Facing;
                var sway = p.CurrentMove != null ? p.CurrentMove.SwayAt(p.MoveFrame) : Vector2.zero;
                frame.transform.localPosition = new Vector3(sway.y * side, 0f, 0f);
                frame.transform.localRotation = Quaternion.Euler(0f, 0f, sway.x * side);
                frame.transform.localScale = new Vector3(side, 1f, 1f);
            }

            // 溜め中は剣が冷たく光る
            bool charging = p.CurrentMove != null && p.MoveFrame <= p.CurrentMove.ChargeUntil;
            glowAlpha = Mathf.MoveTowards(glowAlpha, charging ? 1f : 0f, dt * (charging ? 10f : 4f));
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 32f);
            glow.color = new Color(0.55f, 0.92f, 1f, frames != null ? 0f : 0.6f * glowAlpha * pulse); // 絵で描くキャラは、剣の光も絵の側（frameGlow）にある
            sword.color = Color.Lerp(Color.white, new Color(0.75f, 1f, 1f), glowAlpha * pulse);
            if (frame != null) frame.color = Color.Lerp(Color.white, new Color(0.85f, 1f, 1f), glowAlpha * pulse * 0.5f);
        }

        static void Spring(ref float x, ref float v, float target, float dt, float w)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                v += (-1.2f * w * v - w * w * (x - target)) * h; // 少しだけ揺れ返す
                x += v * h;
            }
        }

        // ---------------- IK ----------------
        static Rig Solve(Pose p)
        {
            var r = new Rig { Lean = p.Lean, Sword = p.Sword, HeadRot = -(p.Lean * 0.45f + p.Head) };
            var up = Dir(90f - p.Lean);
            var right = Dir(-p.Lean);
            r.Hip = new Vector2(p.BodyX, HipH + p.BodyY);
            r.Neck = r.Hip + up * 0.50f;
            var shoulder = r.Hip + up * 0.43f;
            // ひねり：前の肩は前後に大きく、後ろの肩は逆へ動く（横から見た肩幅の変化で胴の回転を見せる）。
            // 腕を頭より上に上げると肩もすくむように上がる
            float tw = Mathf.Clamp(p.Twist, -1.2f, 1.2f);
            float lift = Mathf.Max(0f, Mathf.Sin(p.HandAng * Mathf.Deg2Rad)) * 0.05f;
            r.SF = shoulder + right * (0.03f + 0.10f * tw) + up * (lift - 0.015f * Mathf.Abs(tw));
            r.SB = shoulder - right * (0.04f + 0.06f * tw) + up * (0.01f * tw);
            r.HipF = r.Hip + new Vector2(0.03f, 0f);
            r.HipB = r.Hip - new Vector2(0.03f, 0f);

            r.AnkleF = Reach(r.HipF, p.FootF, Thigh + Shin);
            r.KneeF = TwoBone(r.HipF, r.AnkleF, Thigh, Shin, 1f);   // 膝は前に曲がる
            r.AnkleB = Reach(r.HipB, p.FootB, Thigh + Shin);
            r.KneeB = TwoBone(r.HipB, r.AnkleB, Thigh, Shin, 1f);

            r.G = r.SF + Dir(p.HandAng) * (ArmLen * Mathf.Clamp(p.HandReach, 0.2f, 1f));
            r.ElbowF = TwoBone(r.SF, r.G, Upper, Fore, -1f);         // 肘は下・外側に逃がす
            var grip = r.G - Dir(p.Sword) * 0.20f;                    // 両手持ちは柄の少し下を握る
            var hang = r.SB + Dir(-97f) * 0.54f;
            r.GB = Reach(r.SB, Vector2.Lerp(hang, grip, p.TwoHand), ArmLen);
            r.ElbowB = TwoBone(r.SB, r.GB, Upper, Fore, -1f);
            return r;
        }

        static Vector2 Reach(Vector2 from, Vector2 to, float max)
        {
            var d = to - from;
            return d.magnitude > max ? from + d.normalized * (max * 0.999f) : to;
        }

        static Vector2 TwoBone(Vector2 a, Vector2 end, float l1, float l2, float sign)
        {
            var d = end - a;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.0001f);
            float cos = (l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist);
            float ang = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            float baseAng = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            return a + Dir(baseAng + sign * ang) * l1;
        }

        void Apply(Rig r)
        {
            Place(torso, r.Hip, -r.Lean);
            Place(head, r.Neck, r.HeadRot);
            Place(hairBack, r.Neck + Rot(new Vector2(-0.07f, 0.21f), r.HeadRot), r.HeadRot * 0.3f + hairSway);
            Place(skirt, r.Hip + Dir(90f - r.Lean) * 0.03f, -r.Lean * 0.35f + skirtSway);

            Bone(thighF, r.HipF, r.KneeF);
            Bone(shinF, r.KneeF, r.AnkleF);
            Place(shoeF, r.AnkleF, ToeAngle(r.AnkleF));
            Bone(thighB, r.HipB, r.KneeB);
            Bone(shinB, r.KneeB, r.AnkleB);
            Place(shoeB, r.AnkleB, ToeAngle(r.AnkleB));

            Bone(upperF, r.SF, r.ElbowF);
            Bone(foreF, r.ElbowF, r.G);
            Place(handF, r.G, r.Sword);
            Bone(upperB, r.SB, r.ElbowB);
            Bone(foreB, r.ElbowB, r.GB);
            Place(handB, r.GB, 0f);

            Place(sword, r.G, r.Sword);
            Place(glow, r.G + Dir(r.Sword) * 1.45f, r.Sword);
            glow.transform.localScale = new Vector3(3.6f, 1.1f, 1f);
        }

        static float ToeAngle(Vector2 ankle) => Mathf.Clamp((ankle.y - 0.08f) * -90f, -45f, 0f); // 浮いた足はつま先が下がる

        static void Place(SpriteRenderer sr, Vector2 pos, float rot)
        {
            sr.transform.localPosition = pos;
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
        }

        static void Bone(SpriteRenderer sr, Vector2 a, Vector2 b)
        {
            var d = b - a;
            Place(sr, a, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f); // パーツは下向きに描いてある
        }

        static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        static Vector2 Rot(Vector2 v, float deg)
        {
            float c = Mathf.Cos(deg * Mathf.Deg2Rad), s = Mathf.Sin(deg * Mathf.Deg2Rad);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        // ---------------- 剣筋と残像 ----------------
        /// <summary>固定ステップごとに呼ぶ。攻撃判定の前後で、剣が動いた分だけ刃の残像を並べる。</summary>
        public void TickTrail(MockPlayer p)
        {
            var m = p.CurrentMove;
            bool swing = false;
            if (m != null && m.Anim != null && !(m.ArcFx && MockIceFx.Enabled))
                foreach (var h in m.Hits)
                    if (p.MoveFrame >= h.Start - 2 && p.MoveFrame <= h.End + 1) swing = true;
            if (!swing)
            {
                hasPrev = false;
                return;
            }

            var pose = m.Anim.Evaluate(p.MoveFrame);
            var r = Solve(pose);
            if (frames != null) r.G += frames.GripOffset(m.Name, p.MoveFrame, f => Solve(m.Anim.Evaluate(f)).G); // 絵に描かれた剣の位置に合わせる
            int face = p.Facing * (pose.Flip >= 0.5f ? -1 : 1);
            if (hasPrev && prevFace == face)
            {
                float delta = r.Sword - prevAng;
                if (Mathf.Abs(delta) > 3f)
                {
                    bool heavy = m.SlashWidth >= 1.5f;
                    var col = Color.Lerp(m.SlashColor, new Color(0.5f, 0.88f, 1f, 1f), 0.55f); // 暗い背景で灰色に見えないよう青みを足す
                    int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(delta) / 10f), 1, 20); // 10度おきに並べ、剣の影が扇状に1枚ずつ見えるようにする
                    for (int i = 1; i <= n; i++)
                    {
                        float t = i / (float)n;
                        var g = Vector2.Lerp(prevG, r.G, t);
                        float a = prevAng + delta * t;
                        var pos = p.Pos + new Vector2(g.x * face, g.y);
                        var c = new Color(col.r, col.g, col.b, col.a * (heavy ? 0.55f : 0.4f) * (0.35f + 0.65f * t));
                        MockVfx.Ghost(MockArt.BladeGhost, pos, Quaternion.Euler(0f, 0f, face > 0 ? a : -a),
                            new Vector3(face, 1f, 1f), c, heavy ? 0.2f : 0.13f, baseOrder - 1);
                    }
                }
            }
            prevG = r.G;
            prevAng = r.Sword;
            prevFace = face;
            hasPrev = true;
        }

        /// <summary>今の見た目を色付きで写し取る（ダッシュの残像）。</summary>
        public void Afterimage(Color color, int order = 2, float life = 0.2f)
        {
            var s = root.localScale;
            int face = s.x < 0f ? -1 : 1;
            foreach (var sr in parts)
            {
                if (sr == glow || !sr.enabled) continue;
                float z = sr.transform.localEulerAngles.z;
                var ls = sr.transform.localScale;
                MockVfx.Ghost(sr.sprite, sr.transform.position, Quaternion.Euler(0f, 0f, face > 0 ? z : -z),
                    new Vector3(s.x * ls.x, s.y * ls.y, 1f), color, life, order + sr.sortingOrder - baseOrder);
            }
            if (frames != null && frame.sprite != null)
                MockVfx.Ghost(frame.sprite, frame.transform.position, Quaternion.identity,
                    new Vector3(s.x * frame.transform.localScale.x, s.y, 1f), color, life, order + 11);
        }
    }
}
