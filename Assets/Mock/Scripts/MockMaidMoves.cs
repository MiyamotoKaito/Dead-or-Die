using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>メイドの基本姿勢と、技のポーズを書くための短縮関数。</summary>
    public static class MaidPoses
    {
        /// <summary>地上の姿勢。hand=手の方向, reach=腕の伸び, sword=剣の向き。</summary>
        public static Pose S(float hand, float reach, float sword, float lean = 8f, float bodyY = -0.06f, float two = 1f,
            float ffx = 0.30f, float fbx = -0.26f, float bodyX = 0f, float flip = 0f, float ffy = 0.06f, float fby = 0.06f, float head = 0f, float twist = 0f) =>
            new Pose
            {
                HandAng = hand, HandReach = reach, Sword = sword, Lean = lean, BodyY = bodyY, TwoHand = two,
                FootF = new Vector2(ffx, ffy), FootB = new Vector2(fbx, fby), BodyX = bodyX, Flip = flip, Head = head, Twist = twist
            };

        /// <summary>
        /// 重い物を持つ構え：足を大きく開き、届かない分だけ腰を落とす（地上の攻撃姿勢に使う）。
        /// </summary>
        public static Pose Planted(Pose p)
        {
            const float Leg = 0.86f, Hip = 0.90f;
            // 地面に着いている足だけ開く（蹴り上げている足はそのまま）
            bool gf = p.FootF.y < 0.2f, gb = p.FootB.y < 0.2f;
            if (gf) p.FootF.x = Mathf.Min(p.FootF.x * 1.35f + 0.06f, 0.62f);
            if (gb) p.FootB.x = Mathf.Max(p.FootB.x * 1.35f - 0.07f, -0.56f);
            // 着いている足のうち、いちばん開いた足が地面に届く高さまで腰を下げる
            float spread = 0f, low = 1f;
            if (gf) { spread = Mathf.Max(spread, Mathf.Abs(p.FootF.x - p.BodyX - 0.03f)); low = Mathf.Min(low, p.FootF.y); }
            if (gb) { spread = Mathf.Max(spread, Mathf.Abs(p.FootB.x - p.BodyX + 0.03f)); low = Mathf.Min(low, p.FootB.y); }
            if (!gf && !gb) return p;
            float need = low + Mathf.Sqrt(Mathf.Max(0.01f, Leg * Leg - spread * spread)) - Hip;
            p.BodyY = Mathf.Min(p.BodyY, need);
            return p;
        }

        /// <summary>空中の姿勢（脚をたたむ）。</summary>
        public static Pose A(float hand, float reach, float sword, float lean = 6f, float two = 1f, float flip = 0f,
            float ffx = 0.2f, float ffy = 0.36f, float fbx = -0.14f, float fby = 0.24f) =>
            S(hand, reach, sword, lean, 0f, two, ffx, fbx, 0f, flip, ffy, fby);

        /// <summary>構え（攻撃の戻り先）。両手で剣を前に立てる。</summary>
        public static readonly Pose Ready = Planted(S(-35f, 0.75f, 55f, bodyY: -0.1f));
        /// <summary>待機。大剣を肩に担ぐ。</summary>
        public static readonly Pose Idle = S(-45f, 0.55f, 140f, lean: 4f, bodyY: -0.03f, two: 0f, ffx: 0.16f, fbx: -0.14f);
        public static readonly Pose JumpUp = A(-45f, 0.55f, 150f, lean: 4f, two: 0f, ffx: 0.18f, ffy: 0.42f, fbx: -0.1f, fby: 0.24f);
        public static readonly Pose Fall = A(-20f, 0.6f, 160f, lean: 0f, two: 0f, ffx: 0.12f, ffy: 0.12f, fbx: -0.16f, fby: 0.26f);
        /// <summary>ダッシュ。前傾して大剣を後ろに引きずる。</summary>
        public static readonly Pose Dash = S(-120f, 0.9f, -168f, lean: 28f, bodyY: -0.12f, two: 0f, ffx: 0.45f, fbx: -0.45f, fby: 0.2f);

        /// <summary>走り。phase で脚を回す（担いだまま走る）。</summary>
        public static Pose Run(float phase)
        {
            float c = Mathf.Cos(phase), s = Mathf.Sin(phase);
            return S(-40f, 0.55f, 148f, lean: 14f, bodyY: -0.05f - 0.035f * Mathf.Abs(c), two: 0f,
                ffx: 0.06f + 0.36f * c, ffy: 0.06f + Mathf.Max(0f, -s) * 0.24f,
                fbx: 0.06f - 0.36f * c, fby: 0.06f + Mathf.Max(0f, s) * 0.24f, bodyX: 0.05f);
        }
    }

    public sealed partial class MockMoveSet
    {
        static void Fx(MockMove m, int frame, System.Action<MockPlayer> fx) => m.Events.Add(new MoveEvent { Frame = frame, Fx = fx });

        static Vector2 Ahead(MockPlayer p, float x) => p.Pos + new Vector2(x * p.Facing, 0f);

        /// <summary>
        /// 氷の大剣を振るメイド。弱は小回りの突きと小振り、中は大剣の連撃、強は氷柱を伴う重い一撃。
        /// 刀より1段ずつ遅いぶん、判定が広く、当たると氷が出る。
        /// </summary>
        /// <summary>大剣を大きくした分だけ、剣の攻撃判定を前に伸ばす（氷柱などの別判定はそのまま）。</summary>
        static void GrowReach(MockMoveSet set)
        {
            const float Reach = 1.35f;
            var seen = new HashSet<MockMove>();
            void Grow(MockMove m)
            {
                if (m == null || !seen.Add(m)) return;
                foreach (var h in m.Hits)
                {
                    if (h.Group != 0) continue;
                    h.Offset.x *= Reach;
                    h.Size = new Vector2(h.Size.x * 1.4f, h.Size.y * 1.2f);
                }
                Grow(m.LandMove);
                Grow(m.FollowUp);
            }
            foreach (var e in set.edges)
            {
                Grow(e.Key);
                foreach (var t in e.Value.Values) Grow(t);
            }
            Grow(set.Skill);
        }

        /// <summary>
        /// 技の「発生（攻撃まで）」と「硬直（攻撃から終了まで）」を指定のフレーム数に合わせる。
        /// 判定・移動・演出・受付・ポーズのキーを、発生前／持続／硬直の3区間ごとに伸び縮みさせる。
        /// </summary>
        static void Retime(MockMove m, int startup, int recovery)
        {
            if (m.Hits.Count == 0) return;
            int s0 = int.MaxValue, e0 = 0;
            foreach (var h in m.Hits) { s0 = Mathf.Min(s0, h.Start); e0 = Mathf.Max(e0, h.End); }
            int t0 = m.Total, s1 = startup, e1 = s1 + (e0 - s0), t1 = e1 + recovery;
            float F(float x)
            {
                if (x <= s0) return s0 <= 0 ? x : x * s1 / s0;
                if (x <= e0) return x - s0 + s1;
                return t0 <= e0 ? x - e0 + e1 : e1 + (x - e0) * (t1 - e1) / (float)(t0 - e0);
            }
            int R(int x) => x >= 900 ? x : Mathf.RoundToInt(F(x));
            foreach (var h in m.Hits) { h.Start = R(h.Start); h.End = Mathf.Max(h.Start, R(h.End)); }
            foreach (var i in m.Impulses) { i.Start = R(i.Start); i.End = Mathf.Max(i.Start, R(i.End)); }
            foreach (var ev in m.Events) ev.Frame = R(ev.Frame);
            m.ComboFrom = R(m.ComboFrom); m.ComboTo = m.ComboTo == t0 ? t1 : R(m.ComboTo);
            m.DashCancelFrom = R(m.DashCancelFrom); m.JumpCancelFrom = R(m.JumpCancelFrom);
            m.SkillCancelFrom = R(m.SkillCancelFrom); m.LandCheckFrom = R(m.LandCheckFrom);
            m.ChargeUntil = R(m.ChargeUntil);
            m.Anim?.Remap(F);
            m.Total = t1;
        }

        public static MockMoveSet CreateMaid()
        {
            var set = new MockMoveSet();
            const AttackButton L = AttackButton.Light, M = AttackButton.Medium, Hv = AttackButton.Heavy;
            const Ease Out = Ease.Out;
            var lightCol = new Color(0.75f, 0.95f, 1f, 0.9f);
            var midCol = new Color(0.62f, 0.9f, 1f, 0.95f);
            var heavyCol = new Color(0.88f, 0.98f, 1f, 1f);
            var ready = MaidPoses.Ready;
            // 大剣を地面に突き立てて体重を預けた姿勢（切り上げの締めと氷結陣で共用）
            var planted = MaidPoses.Planted(MaidPoses.S(-75f, 0.95f, -90f, lean: 22f, bodyY: -0.3f, ffx: 0.42f, fbx: -0.36f));
            void Thud(MockMove m, int frame, float ahead, float power) =>
                Fx(m, frame, p => MockVfx.GroundImpact(p.Stage, Ahead(p, ahead), power));
            Pose S(float hand, float reach, float sword, float lean = 8f, float bodyY = -0.06f, float two = 1f,
                float ffx = 0.30f, float fbx = -0.26f, float bodyX = 0f, float flip = 0f, float ffy = 0.06f, float fby = 0.06f, float tw = 0f) =>
                MaidPoses.Planted(MaidPoses.S(hand, reach, sword, lean, bodyY, two, ffx, fbx, bodyX, flip, ffy, fby, twist: tw));
            Pose A(float hand, float reach, float sword, float lean = 6f, float flip = 0f, float ffy = 0.36f, float fby = 0.24f, float ffx = 0.2f, float fbx = -0.14f) =>
                MaidPoses.A(hand, reach, sword, lean, 1f, flip, ffx, ffy, fbx, fby);

            // =========================================================
            // 弱：3段とも別の動き。柄で殴る → 片手で薙ぐ → 剣を支えに蹴り上げる
            // どれも発生5F・硬直3F。振りの間はほぼ1Fごとに絵を変えて、コマ送りに見せない
            // =========================================================
            MockMove Light(string name) => new MockMove
            {
                Name = name, Total = 9, ComboFrom = 6, ComboTo = 9, DashCancelFrom = 7, SkillCancelFrom = 6, JumpCancelFrom = 7,
                SlashColor = lightCol, SlashWidth = 0.6f
            };

            // どの弱も同じ区切りで、1Fごとに違う姿勢を描く：
            //   0F 入り / 1〜3F 構え（だんだん深く溜める）/ 4F 振り出し
            //   5〜6F 攻撃（当たってからさらに伸びる）/ 7F 勢いで行き過ぎる / 8〜9F 戻り

            // 弱1・斬り上げ：低く沈んで剣を後ろ下に引き、足元から前上へ振り抜く。一振りごとに大きく前へ滑る
            var l1 = Light("弱・斬り上げ");
            l1.Hits.Add(H(5, 6, 1.3f, 1.4f, 2.2f, 2.0f, 2, 1.5f, 1.5f, 12, 3, 0.03f, 1, 0f));
            l1.Impulses.Add(I(1, 3, vx: -1f));
            l1.Impulses.Add(I(4, 6, vx: 10f));
            l1.Impulses.Add(I(7, 9, vx: 0f));
            Fx(l1, 5, p => MockArc.Slash(p.Pos + new Vector2(0.3f * p.Facing, 1.4f), p.Facing, 1.9f, -150f, 85f));
            l1.Anim = new PoseClip()
                .K(0, S(-80f, 0.7f, -120f, lean: 10f, tw: -0.4f))
                .K(1, S(-122f, 0.75f, -148f, lean: 16f, bodyY: -0.1f, ffx: 0.5f, fbx: -0.4f, tw: -0.9f))          // 沈み始める
                .K(2, S(-143f, 0.79f, -161f, lean: 20f, bodyY: -0.14f, ffx: 0.54f, fbx: -0.44f, tw: -1.1f))
                .K(3, S(-154f, 0.82f, -170f, lean: 24f, bodyY: -0.18f, ffx: 0.57f, fbx: -0.47f, tw: -1.3f))      // いちばん溜めた姿勢
                .K(4, S(-45f, 1f, -25f, lean: 14f, bodyY: -0.1f, ffx: 0.6f, tw: 0f))                              // 足元をくぐる
                .K(5, S(58f, 1f, 70f, lean: -5f, bodyX: 0.1f, ffx: 0.62f, fbx: -0.36f, tw: 1.2f))                 // 当たる
                .K(6, S(74f, 1f, 88f, lean: -10f, bodyX: 0.13f, ffx: 0.62f, fbx: -0.36f, tw: 1.32f))             // まだ伸びていく
                .K(7, S(93f, 0.92f, 110f, lean: -12f, bodyX: 0.14f, ffx: 0.62f, tw: 1.4f))                        // 行き過ぎる
                .K(8, S(78f, 0.8f, 120f, lean: -7f, bodyX: 0.12f, ffx: 0.56f, tw: 1.0f))                          // 腕が戻り始める
                .K(9, S(60f, 0.7f, 125f, lean: -2f, bodyX: 0.1f, ffx: 0.5f, tw: 0.6f));
            l1.ArcFx = true;

            // 弱2・片手薙ぎ：剣を背中に回して溜め、右腕一本で水平に薙ぐ
            var l2 = Light("弱・片手薙ぎ");
            l2.Hits.Add(H(5, 6, 1.5f, 1.0f, 2.4f, 1.2f, 3, 1.5f, 0f, 13, 3, 0.03f, 0, 0f));
            l2.Impulses.Add(I(1, 3, vx: 0f));
            l2.Impulses.Add(I(4, 6, vx: 9f));
            Fx(l2, 5, p => MockArc.Slash(p.Pos + new Vector2(0.2f * p.Facing, 1.1f), p.Facing, 2.1f, 175f, -45f));
            l2.ArcFx = true;
            l2.Impulses.Add(I(7, 9, vx: 0f));
            l2.Anim = new PoseClip()
                .K(0, S(90f, 0.7f, 160f, lean: 0f, two: 0.3f, tw: -0.5f))
                .K(1, S(130f, 0.75f, 178f, lean: -5f, two: 0.1f, ffx: 0.38f, tw: -0.9f))                          // 剣を背中へ回し始める
                .K(2, S(152f, 0.78f, 190f, lean: -9f, two: 0f, bodyX: -0.02f, ffx: 0.4f, tw: -1.15f))
                .K(3, S(168f, 0.8f, 198f, lean: -13f, two: 0f, bodyX: -0.05f, ffx: 0.41f, tw: -1.35f))           // 胸を開き切る
                .K(4, S(80f, 1f, 150f, lean: 6f, two: 0f, ffx: 0.5f, tw: -0.1f))                                  // 腕が先に走り、剣は後ろに残る
                .K(5, S(12f, 1f, 12f, lean: 18f, two: 0f, bodyX: 0.09f, ffx: 0.58f, tw: 1.1f))                    // 当たる
                .K(6, S(-15f, 1f, -18f, lean: 22f, two: 0f, bodyX: 0.1f, ffx: 0.58f, tw: 1.28f))                 // 振り抜いていく
                .K(7, S(-48f, 1f, -55f, lean: 25f, two: 0f, bodyX: 0.11f, ffx: 0.58f, tw: 1.4f))                 // 剣先が下へ流れる
                .K(8, S(-58f, 0.92f, -66f, lean: 22f, two: 0.25f, bodyX: 0.1f, ffx: 0.55f, tw: 1.2f))           // 左手が戻ってくる
                .K(9, S(-60f, 0.85f, -70f, lean: 20f, two: 0.5f, bodyX: 0.08f, ffx: 0.52f, tw: 1f));            // 左手を添えて止める

            // 弱3・横一文字：2撃目で前下へ流れた剣を、そのまま体の脇を通して後ろへ回し、腰の高さで前へ大きく薙ぎ払う。締めの一撃
            var l3 = Light("弱・横一文字");
            l3.Hits.Add(H(5, 6, 1.6f, 1.0f, 3.0f, 1.1f, 4, 3.5f, 1f, 16, 4, 0.06f, 1, 0f));
            l3.Impulses.Add(I(1, 3, vx: 0f));
            l3.Impulses.Add(I(4, 6, vx: 11f));
            l3.Impulses.Add(I(7, 9, vx: 0f));
            Fx(l3, 5, p => MockArc.Slash(p.Pos + new Vector2(0.3f * p.Facing, 1.0f), p.Facing, 2.4f, 185f, -10f, 0.42f));
            l3.ArcFx = true;
            l3.Anim = new PoseClip()
                .K(0, S(-58f, 0.88f, -68f, lean: 18f, two: 0.4f, bodyX: 0.06f, ffx: 0.52f, tw: 0.9f))                       // 2撃目の振り終わりから
                .K(1, S(-100f, 0.85f, -140f, lean: 14f, two: 0.2f, bodyY: -0.06f, ffx: 0.5f, fbx: -0.42f, tw: 0.2f))       // 剣先を足元から後ろへ流す
                .K(2, S(-150f, 0.85f, -172f, lean: 9f, two: 0f, bodyY: -0.1f, ffx: 0.52f, fbx: -0.46f, tw: -0.6f))
                .K(3, S(185f, 0.9f, 181f, lean: 4f, two: 0f, bodyY: -0.12f, ffx: 0.54f, fbx: -0.48f, tw: -1.3f))          // 腰の高さで真後ろに構え切る
                .K(4, S(-75f, 0.75f, -55f, lean: 16f, two: 0f, bodyX: 0.05f, bodyY: -0.1f, ffx: 0.6f, tw: 0.3f))          // 腰の脇を通って前へ
                .K(5, S(8f, 1f, 5f, lean: 24f, two: 0f, bodyX: 0.14f, bodyY: -0.08f, ffx: 0.66f, fbx: -0.4f, tw: 1.25f))   // 当たる
                .K(6, S(-5f, 1f, -8f, lean: 28f, two: 0f, bodyX: 0.17f, bodyY: -0.09f, ffx: 0.68f, fbx: -0.4f, tw: 1.4f))  // 振り抜いていく
                .K(7, S(-30f, 1f, -35f, lean: 30f, two: 0f, bodyX: 0.19f, ffx: 0.68f, tw: 1.5f))                          // 勢いで行き過ぎる
                .K(8, S(-45f, 0.9f, -60f, lean: 22f, two: 0.25f, bodyX: 0.16f, ffx: 0.62f, tw: 1.1f))
                .K(9, S(-50f, 0.8f, -75f, lean: 14f, two: 0.5f, bodyX: 0.12f, ffx: 0.55f, tw: 0.6f));                     // 左手を添えて止める

            MockMove AirLight(string name, Pose wind, Pose hit, int hitFrame, float angle)
            {
                var m = new MockMove { Name = name, Total = 11, Air = true, GravityScale = 0.25f, ComboFrom = hitFrame + 1, ComboTo = 11, DashCancelFrom = 4, SkillCancelFrom = 3, JumpCancelFrom = 4, SlashColor = lightCol, SlashWidth = 0.6f };
                m.Hits.Add(H(hitFrame, hitFrame + 1, 1.5f, 1.0f, 2.1f, 1.4f, 2, 0.6f, 4f, 16, 2, 0.01f, 0, angle));
                m.Impulses.Add(I(1, 1, vx: 0.5f, vy: 1.2f, vyIsMin: true));
                m.Anim = new PoseClip().K(0, wind).K(hitFrame, hit, Out).K(hitFrame + 2, hit).K(11, wind);
                return m;
            }
            var al1 = AirLight("空中弱・小突き", A(-20f, 0.55f, 10f), A(-5f, 1f, 0f, lean: 14f), 2, 0f);
            var al2 = AirLight("空中弱・小振り", A(30f, 0.7f, 75f), A(-25f, 1f, -15f, lean: 14f), 3, -20f);

            // =========================================================
            // 中：大剣の連撃（袈裟 → 逆袈裟 → 旋回 → 薙ぎ払い）
            // =========================================================
            var g1 = new MockMove { Name = "中・袈裟斬り", Total = 24, ComboFrom = 7, ComboTo = 24, DashCancelFrom = 8, SkillCancelFrom = 7, JumpCancelFrom = 9, SlashColor = midCol };
            g1.Hits.Add(H(5, 7, 1.4f, 1.1f, 2.6f, 2.0f, 7, 2.5f, 0f, 20, 5, 0.06f, 0, -40f));
            g1.Impulses.Add(I(1, 5, vx: 4f));
            var g1End = S(-62f, 0.95f, -72f, lean: 30f, bodyY: -0.22f, ffx: 0.54f, fbx: -0.3f, bodyX: 0.14f, tw: 1.1f);
            Thud(g1, 7, 2.3f, 0.5f);
            g1.Anim = new PoseClip()
                .K(0, ready)
                .K(2, S(70f, 0.6f, 120f, lean: -6f, bodyY: -0.08f, ffx: 0.26f, fbx: -0.32f, tw: -0.6f))
                .K(3, S(95f, 0.55f, 160f, lean: -12f, bodyY: -0.08f, ffx: 0.24f, fbx: -0.34f, tw: -1.1f)) // 肘を上げて肩を引き切る
                .K(4, S(60f, 0.85f, 125f, lean: 2f, bodyY: -0.1f, ffx: 0.36f, fbx: -0.34f, tw: -0.3f), Out) // 腕が先に振り下ろされ、剣は後ろに残る
                .K(5, S(10f, 1f, 15f, lean: 18f, bodyY: -0.12f, ffx: 0.46f, bodyX: 0.06f, tw: 0.9f), Out)  // 肩を前へ出して剣が追いつく
                .K(7, g1End, Out)                                                                  // 剣の重さに引かれて前に沈む
                .K(13, g1End)
                .K(18, S(-20f, 0.8f, 18f, lean: -6f, bodyY: -0.12f, ffx: 0.42f, fbx: -0.3f), Ease.Smooth) // 体を反らして持ち上げる
                .K(24, ready);

            var g2 = new MockMove { Name = "中・逆袈裟", Total = 24, ComboFrom = 7, ComboTo = 24, DashCancelFrom = 8, SkillCancelFrom = 7, JumpCancelFrom = 9, SlashColor = midCol };
            g2.Hits.Add(H(5, 7, 1.3f, 1.3f, 2.6f, 2.2f, 7, 2.5f, 0f, 20, 5, 0.06f, 0, 40f));
            g2.Impulses.Add(I(1, 5, vx: 4f));
            var g2End = S(68f, 0.95f, 88f, lean: -14f, bodyY: -0.02f, ffx: 0.36f, fbx: -0.36f, tw: 1f);
            g2.Anim = new PoseClip()
                .K(0, g1End)
                .K(3, S(-108f, 0.7f, -165f, lean: 24f, bodyY: -0.2f, ffx: 0.44f, tw: -1.1f))     // 剣を後ろ下へ引き、肩を引き切る
                .K(4, S(-70f, 0.9f, -135f, lean: 18f, bodyY: -0.16f, ffx: 0.44f, tw: -0.3f), Out) // 腕が先に前へ、剣先は地面を擦って遅れる
                .K(5, S(-20f, 1f, 0f, lean: 10f, bodyY: -0.1f, ffx: 0.44f, tw: 0.8f), Out)
                .K(7, g2End, Out)                                                                   // 勢いで上体が後ろへ流れる
                .K(12, g2End)
                .K(17, S(-5f, 0.85f, 35f, lean: 12f, bodyY: -0.2f, ffx: 0.44f), Ease.In)             // 落ちてくる剣を膝で受ける
                .K(24, ready);

            // 旋回：前で一度振り、背中側を回ってもう一度前で振る（2Dなので回る瞬間は左右反転で見せる）
            var g3 = new MockMove { Name = "中・旋回斬り", Total = 32, ComboFrom = 13, ComboTo = 32, DashCancelFrom = 13, SkillCancelFrom = 12, JumpCancelFrom = 13, SlashColor = midCol };
            g3.Hits.Add(H(5, 6, 1.5f, 1.0f, 2.6f, 1.4f, 5, 1.5f, 0f, 22, 4, 0.05f, 0, 0f));
            g3.Hits.Add(H(8, 12, 0f, 1.0f, 5.0f, 1.4f, 6, 3f, 0f, 24, 5, 0.08f, 1, 0f));
            g3.Impulses.Add(I(1, 10, vx: 3f));
            g3.Impulses.Add(I(12, 14, vx: 4f));
            g3.Impulses.Add(I(15, 32, vx: 0f));
            var g3End = S(0f, 1f, -5f, lean: 14f, bodyY: -0.1f, ffx: 0.42f, tw: 1f);
            g3.Anim = new PoseClip()
                .K(0, g2End)
                .K(3, S(170f, 0.7f, 178f, lean: -8f, bodyY: -0.04f, tw: -1.1f))
                .K(4, S(110f, 0.85f, 150f, lean: 2f, bodyY: -0.08f, tw: -0.4f), Out)
                .K(5, S(0f, 1f, 0f, lean: 14f, bodyY: -0.1f, ffx: 0.4f, tw: 1f), Out)
                .K(7, S(150f, 0.8f, 160f, lean: 0f, bodyY: -0.08f, flip: 1f))
                .K(9, S(0f, 1f, 5f, lean: 10f, bodyY: -0.1f, flip: 1f), Out)
                .K(10, S(170f, 0.8f, 175f, lean: 0f, bodyY: -0.08f))
                .K(12, g3End, Out)
                .K(15, S(-45f, 0.95f, -55f, lean: 28f, bodyY: -0.2f, ffx: 0.54f, bodyX: 0.12f), Out)  // 遠心力で前に流れる
                .K(21, S(-45f, 0.95f, -55f, lean: 28f, bodyY: -0.2f, ffx: 0.54f, bodyX: 0.12f))
                .K(32, ready);

            var g4 = new MockMove { Name = "中・薙ぎ払い（締め）", Total = 38, ComboFrom = 11, ComboTo = 22, DashCancelFrom = 14, SkillCancelFrom = 11, SlashColor = midCol, SlashWidth = 1.3f };
            g4.Hits.Add(H(9, 11, 1.5f, 1.0f, 2.8f, 1.8f, 12, 9f, 4f, 40, 10, 0.25f, 0, -15f));
            Fx(g4, 9, p => MockHolo.Fan(p.Pos + new Vector2(0f, 0.9f), p.Facing, 4.6f, 8, -15f, 35f));
            Thud(g4, 13, -1.2f, 0.6f);
            g4.Impulses.Add(I(1, 8, vx: 0f));
            g4.Impulses.Add(I(9, 10, vx: 9f));
            g4.Impulses.Add(I(11, 13, vx: 3f));   // 剣に引っぱられて少し滑る
            g4.Impulses.Add(I(14, 38, vx: 0f));
            var g4End = S(-95f, 0.85f, -150f, lean: 26f, bodyY: -0.18f, ffx: 0.5f, bodyX: 0.1f, tw: 1.2f);
            g4.Anim = new PoseClip()
                .K(0, ready)
                .K(4, S(150f, 0.8f, 165f, lean: -12f, bodyY: -0.02f, ffx: 0.2f))
                .K(8, S(155f, 0.75f, 175f, lean: -14f, bodyY: 0f, ffx: 0.2f, tw: -1.2f))
                .K(9, S(95f, 0.9f, 150f, lean: 4f, bodyY: -0.08f, ffx: 0.36f, tw: -0.3f), Out)
                .K(10, S(-5f, 1f, -10f, lean: 24f, bodyY: -0.16f, ffx: 0.5f, bodyX: 0.1f, tw: 1f), Out)
                .K(13, g4End, Out)
                .K(22, g4End)
                .K(29, S(-40f, 0.9f, -15f, lean: -8f, bodyY: -0.1f, ffx: 0.4f, fbx: -0.34f))          // 体を起こして剣を引き上げる
                .K(38, ready);

            var launcher = new MockMove { Name = "中・打ち上げ", Total = 36, ComboFrom = 10, ComboTo = 36, DashCancelFrom = 12, JumpCancelFrom = 10, SkillCancelFrom = 10, SlashColor = midCol };
            launcher.Hits.Add(H(5, 8, 1.0f, 1.6f, 1.8f, 2.8f, 8, 1.5f, 18f, 30, 6, 0.1f, 0, 75f));
            Fx(launcher, 5, p => MockHolo.Fan(Ahead(p, 0.6f), p.Facing, 5.5f, 8, 60f, 100f));
            // 剣を斜め前に突き立て、柄に体重を預ける（刃の半分が地面から出ている）
            var stuck = S(5f, 1f, -62f, lean: 26f, bodyY: -0.2f, ffx: 0.5f, fbx: -0.34f, bodyX: 0.08f);
            Fx(launcher, 14, p => { MockHolo.SpikeAt(Ahead(p, 1.9f), 2.2f, 2.0f, p.Facing, 0f); MockHolo.Fan(Ahead(p, 1.9f), p.Facing, 4.5f, 7, 40f, 140f); });
            Thud(launcher, 14, 1.9f, 1.2f);
            launcher.Impulses.Add(I(1, 4, vx: 1.5f));
            launcher.Impulses.Add(I(5, 36, vx: 0f));
            launcher.Anim = new PoseClip()
                .K(0, ready)
                .K(4, S(-62f, 0.9f, -45f, lean: 26f, bodyY: -0.24f, ffx: 0.46f))                    // 低く沈んで剣先を引きずる
                .K(7, S(85f, 1f, 95f, lean: -10f, bodyY: 0.02f, ffx: 0.24f, fbx: -0.3f), Out)        // 全身で振り上げる
                .K(10, S(98f, 0.95f, 105f, lean: -14f, bodyY: 0.03f, ffx: 0.22f, fbx: -0.32f))       // 頂点で一瞬止まる
                .K(14, stuck, Ease.In)                                                                // 重さに任せて地面に突き立てる
                .K(26, stuck)
                .K(36, ready);

            MockMove Air(string name, int total, int comboFrom) => new MockMove
            {
                Name = name, Total = total, Air = true, GravityScale = 0.35f, SlashColor = midCol,
                ComboFrom = comboFrom, ComboTo = total, DashCancelFrom = 7, JumpCancelFrom = 7, SkillCancelFrom = 6
            };

            var a1 = Air("空中中・横振り", 15, 6);
            a1.Hits.Add(H(3, 5, 1.4f, 1.0f, 2.6f, 1.8f, 5, 1.5f, 6f, 24, 4, 0.04f, 0, -25f));
            a1.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));
            var a1End = A(-40f, 0.95f, -50f, lean: 16f);
            a1.Anim = new PoseClip()
                .K(0, A(60f, 0.8f, 120f))
                .K(3, A(0f, 1f, 5f, lean: 14f), Out)
                .K(5, a1End, Out)
                .K(15, A(-20f, 0.8f, 20f));

            var a2 = Air("空中中・振り上げ", 15, 7);
            a2.Hits.Add(H(4, 6, 1.3f, 1.3f, 2.6f, 2.2f, 5, 1.5f, 6.5f, 24, 4, 0.04f, 0, 30f));
            a2.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));
            a2.Anim = new PoseClip()
                .K(0, a1End)
                .K(2, A(-90f, 0.8f, -140f, lean: 14f))
                .K(4, A(-10f, 1f, 0f, lean: 8f), Out)
                .K(6, A(70f, 0.95f, 80f, lean: -4f), Out)
                .K(15, A(40f, 0.8f, 70f));

            // 縦回転：剣を体の前で一回転させて2回当てる
            var a3 = Air("空中中・縦回転（締め）", 24, 15);
            a3.Hits.Add(H(4, 6, 1.4f, 1.1f, 2.6f, 2.0f, 5, 1f, 6f, 24, 4, 0.04f, 0, -30f));
            a3.Hits.Add(H(12, 14, 1.4f, 0.9f, 2.6f, 2.0f, 10, 7f, 5f, 35, 8, 0.18f, 1, -40f));
            a3.Impulses.Add(I(1, 1, vx: 0f, vy: 3f, vyIsMin: true));
            a3.Anim = new PoseClip()
                .K(0, A(40f, 0.8f, 70f))
                .K(2, A(100f, 0.85f, 110f, lean: -6f))
                .K(5, A(0f, 1f, 0f, lean: 14f), Out)
                .K(7, A(-80f, 0.95f, -90f, lean: 20f))
                .K(9, A(-170f, 0.85f, -180f, lean: 10f), Ease.Linear)
                .K(11, A(-270f, 0.85f, -270f, lean: 0f), Ease.Linear)
                .K(13, A(-360f, 1f, -360f, lean: 14f), Out)
                .K(16, A(-400f, 0.95f, -410f, lean: 18f), Out)
                .K(24, A(-340f, 0.8f, -300f));
            a3.JumpCancelFrom = 14;
            a3.DashCancelFrom = 14;

            var iceLand = new MockMove { Name = "落下突き・着地", Total = 18, DashCancelFrom = 9, SkillCancelFrom = 9, SlashColor = midCol };
            iceLand.Hits.Add(H(1, 3, 0f, 0.5f, 3.6f, 1.0f, 8, 4f, 9f, 30, 7, 0.2f, 0, 0f));
            iceLand.Impulses.Add(I(1, 18, vx: 0f));
            Fx(iceLand, 1, p => MockVfx.IceBurst(p.Pos, 1, 0.7f, 0.9f));
            Thud(iceLand, 1, 0.3f, 0.8f);
            iceLand.Anim = new PoseClip()
                .K(0, S(-80f, 0.9f, -92f, lean: 20f, bodyY: -0.25f, ffx: 0.35f, fbx: -0.3f))
                .K(6, S(-80f, 0.9f, -92f, lean: 20f, bodyY: -0.25f, ffx: 0.35f, fbx: -0.3f))
                .K(18, S(-60f, 0.8f, -80f, lean: 10f, bodyY: -0.1f));

            var plunge = new MockMove { Name = "空中中・落下突き", Total = 90, Air = true, GravityScale = 0f, LandMove = iceLand, SlashColor = midCol };
            plunge.Hits.Add(H(4, 90, 0.1f, 0.0f, 1.0f, 1.8f, 6, 1f, -20f, 20, 4, 0.05f, 0, -90f));
            plunge.Impulses.Add(I(1, 3, vx: 0f, vy: 4f));
            plunge.Impulses.Add(I(4, 90, vx: 2f, vy: -26f));
            var plungePose = A(-85f, 0.85f, -92f, lean: 6f, ffx: 0.08f, ffy: 0.45f, fbx: -0.1f, fby: 0.35f);
            plunge.Anim = new PoseClip().K(0, A(80f, 0.8f, 95f, lean: -4f, ffy: 0.3f)).K(4, plungePose, Out).K(90, plungePose);

            // =========================================================
            // 強：氷の大剣の本領。溜めて振り下ろすと氷柱が走る
            // =========================================================
            var h1 = new MockMove { Name = "強・大上段", Total = 50, ChargeUntil = 13, ComboFrom = 26, ComboTo = 42, DashCancelFrom = 26, SkillCancelFrom = 22, JumpCancelFrom = 26, SlashColor = heavyCol, SlashWidth = 2.4f };
            h1.Impulses.Add(I(1, 4, vx: -2f));
            h1.Impulses.Add(I(5, 13, vx: 0f));
            h1.Impulses.Add(I(14, 15, vx: 10f));
            h1.Impulses.Add(I(16, 50, vx: 0f));
            h1.Hits.Add(H(15, 17, 1.5f, 1.1f, 2.8f, 2.4f, 22, 5f, 3f, 45, 13, 0.35f, 0, -60f, zoom: 0.6f));
            Fx(h1, 15, p => MockHolo.Fan(p.Pos + new Vector2(-0.4f * p.Facing, 0.2f), p.Facing, 8f, 11, 35f, 155f)); // 背中に氷の翼
            h1.Hits.Add(H(18, 24, 3.0f, 0.6f, 3.2f, 1.3f, 8, 2f, 12f, 40, 5, 0.1f, 1, 90f));     // 走る氷柱
            Thud(h1, 17, 2.6f, 1.4f);
            Fx(h1, 16, p => MockVfx.IceSpikes(Ahead(p, 1.6f), p.Facing, 5, 0.6f, 1.3f, 0.035f));
            var h1End = S(-35f, 1f, -28f, lean: 34f, bodyY: -0.24f, ffx: 0.55f, bodyX: 0.14f, tw: 1.2f);
            h1.Anim = new PoseClip()
                .K(0, ready)
                .K(6, S(100f, 0.95f, 105f, lean: -8f, bodyY: 0.02f, ffx: 0.26f))
                .K(13, S(118f, 0.8f, 140f, lean: -18f, bodyY: 0.0f, ffx: 0.24f, fbx: -0.34f, tw: -1.2f)) // 弓なりに反って溜める
                .K(14, S(80f, 0.95f, 125f, lean: 2f, bodyY: -0.06f, ffx: 0.4f, fbx: -0.34f, tw: -0.2f), Out)
                .K(15, S(15f, 1f, 15f, lean: 22f, bodyY: -0.14f, ffx: 0.5f, bodyX: 0.1f, tw: 1f), Out)
                .K(17, h1End, Out)
                .K(30, h1End)
                .K(40, S(-10f, 0.85f, 30f, lean: -8f, bodyY: -0.14f, ffx: 0.46f, fbx: -0.3f))        // 腰を入れて引き抜く
                .K(50, ready);

            // 氷華旋風：低く溜めて前で一閃、背中を回して二閃目で周囲に氷柱を咲かせる
            var h2 = new MockMove { Name = "強・氷華旋風（締め）", Total = 58, ChargeUntil = 12, DashCancelFrom = 32, SkillCancelFrom = 30, SlashColor = heavyCol, SlashWidth = 2.6f };
            h2.Impulses.Add(I(1, 12, vx: 0f));
            h2.Impulses.Add(I(13, 14, vx: 8f));
            h2.Impulses.Add(I(15, 58, vx: 0f));
            h2.Hits.Add(H(13, 15, 1.4f, 1.0f, 2.8f, 1.6f, 14, 2f, 4f, 45, 10, 0.25f, 0, 0f, zoom: 0.4f));
            h2.Hits.Add(H(19, 22, 0f, 1.2f, 6.0f, 2.6f, 24, 6f, 15f, 55, 16, 0.5f, 1, 0f, zoom: 0.9f));
            Fx(h2, 19, p => MockHolo.Fan(p.Pos + new Vector2(0f, 0.3f), p.Facing, 8.5f, 15, 0f, 180f));
            Fx(h2, 20, p => MockVfx.IceBurst(p.Pos, 3, 0.75f, 1.8f));
            var h2End = S(70f, 1f, 85f, lean: -12f, bodyY: -0.02f, fbx: -0.34f);
            Thud(h2, 44, 2.0f, 0.7f);
            h2.Anim = new PoseClip()
                .K(0, h1End)
                .K(6, S(-150f, 0.8f, -170f, lean: 26f, bodyY: -0.22f, ffx: 0.45f))
                .K(12, S(-160f, 0.8f, -178f, lean: 28f, bodyY: -0.24f, ffx: 0.45f))
                .K(14, S(0f, 1f, 0f, lean: 14f, bodyY: -0.12f, ffx: 0.45f), Out)
                .K(16, S(150f, 0.8f, 160f, lean: 0f, flip: 1f))
                .K(18, S(0f, 1f, 5f, lean: 10f, flip: 1f), Out)
                .K(19, S(170f, 0.8f, 175f, lean: 0f))
                .K(21, S(10f, 1f, 20f, lean: 16f, bodyY: -0.1f, ffx: 0.45f), Out)
                .K(24, h2End, Out)
                .K(36, h2End)
                .K(44, S(-30f, 0.9f, -40f, lean: 26f, bodyY: -0.24f, ffx: 0.5f), Ease.In)             // 剣の重みで前に落ちる
                .K(58, ready);

            // 下＋強：足元から氷柱を突き上げて相手ごと昇り、頂点から剣ごと落ちる一連の動作
            var hRise = new MockMove { Name = "下強・氷柱昇り", Total = 34, GravityScale = 0.8f, ChargeUntil = 9, SlashColor = heavyCol, SlashWidth = 2.2f };
            hRise.Impulses.Add(I(1, 9, vx: 0f));
            hRise.Impulses.Add(I(10, 10, vx: 1f, vy: 18f));
            hRise.Hits.Add(H(10, 13, 0.9f, 1.6f, 1.8f, 3.2f, 18, 1f, 18f, 40, 10, 0.3f, 0, 80f, zoom: 0.5f));
            Fx(hRise, 10, p => MockHolo.Fan(Ahead(p, 0.9f), p.Facing, 8f, 7, 72f, 108f));
            Fx(hRise, 10, p => { MockHolo.SpikeAt(Ahead(p, 0.9f), 3.0f, 2.2f, p.Facing, 0f); MockVfx.IceShards(Ahead(p, 0.9f), 8); });
            hRise.Anim = new PoseClip()
                .K(0, ready)
                .K(5, S(-55f, 0.9f, -35f, lean: 24f, bodyY: -0.24f, ffx: 0.4f))
                .K(9, S(-58f, 0.9f, -32f, lean: 26f, bodyY: -0.26f, ffx: 0.4f))
                .K(11, S(80f, 1f, 95f, lean: -8f, bodyY: 0.05f, ffx: 0.15f, ffy: 0.3f, fby: 0.12f), Out)
                .K(16, A(90f, 0.95f, 98f, lean: -10f, ffy: 0.35f, fby: 0.2f))
                .K(34, A(95f, 0.9f, 105f, lean: -8f, ffy: 0.3f, fby: 0.2f));

            var heavyShock = new MockMove { Name = "兜割り・氷砕", Total = 28, DashCancelFrom = 16, SkillCancelFrom = 14, SlashColor = heavyCol, SlashWidth = 2.6f };
            heavyShock.Impulses.Add(I(1, 28, vx: 0f));
            heavyShock.Hits.Add(H(1, 3, 0f, 0.6f, 5.0f, 1.4f, 18, 5f, 12f, 40, 12, 0.45f, 0, 0f, zoom: 0.7f));
            Fx(heavyShock, 1, p => MockHolo.Fan(p.Pos, p.Facing, 7f, 12, 5f, 175f));
            Fx(heavyShock, 1, p => MockVfx.IceBurst(p.Pos, 3, 0.65f, 1.5f));
            Thud(heavyShock, 1, 1.0f, 1.5f);
            var shockPose = S(-40f, 1f, -25f, lean: 34f, bodyY: -0.28f, ffx: 0.5f, fbx: -0.32f);
            heavyShock.Anim = new PoseClip().K(0, shockPose).K(16, shockPose).K(28, ready);

            var hAir = new MockMove { Name = "兜割り・氷墜", Total = 90, Air = true, GravityScale = 0f, ChargeUntil = 8, LandMove = heavyShock, SlashColor = heavyCol, SlashWidth = 2.2f };
            hAir.Impulses.Add(I(1, 8, vx: 0f, vy: 0f));
            hAir.Impulses.Add(I(9, 90, vx: 1f, vy: -30f));
            hAir.Hits.Add(H(9, 90, 0.9f, 0.3f, 1.8f, 1.8f, 12, 1f, -24f, 30, 8, 0.2f, 0, -90f, zoom: 0.3f));
            var diving = A(-40f, 1f, -60f, lean: 24f, ffy: 0.45f, fby: 0.35f);
            hAir.Anim = new PoseClip()
                .K(0, A(95f, 0.9f, 105f, lean: -8f))
                .K(8, A(115f, 0.9f, 130f, lean: -14f, ffy: 0.4f, fby: 0.3f))
                .K(10, diving, Out)
                .K(90, diving);
            hRise.FollowUp = hAir;

            var aH = new MockMove { Name = "空中強・断氷", Total = 34, Air = true, GravityScale = 0.15f, ChargeUntil = 8, ComboFrom = 16, ComboTo = 34, DashCancelFrom = 20, SkillCancelFrom = 18, JumpCancelFrom = 18, SlashColor = heavyCol, SlashWidth = 2.4f };
            aH.Impulses.Add(I(1, 8, vx: 0f, vy: 0f));
            aH.Impulses.Add(I(9, 10, vx: 6f));
            aH.Hits.Add(H(9, 11, 1.4f, 1.0f, 2.8f, 2.6f, 20, 8f, -8f, 40, 13, 0.35f, 0, -30f, zoom: 0.6f));
            Fx(aH, 9, p => MockHolo.Fan(p.Pos + new Vector2(-0.3f * p.Facing, 1.0f), p.Facing, 6.5f, 8, -55f, 35f));
            aH.Anim = new PoseClip()
                .K(0, A(60f, 0.85f, 100f))
                .K(8, A(110f, 0.9f, 128f, lean: -12f))
                .K(10, A(-10f, 1f, -15f, lean: 18f), Out)
                .K(12, A(-45f, 1f, -60f, lean: 24f), Out)
                .K(34, A(-20f, 0.85f, 10f));

            // ---- スキル：氷結陣（剣を地面に突き立て、周囲一帯に氷柱を咲かせる） ----
            var skill = new MockMove { Name = "氷結陣", Total = 44, GravityScale = 0f, ChargeUntil = 10, DashCancelFrom = 26, SlashColor = heavyCol, SlashWidth = 2.6f };
            skill.Impulses.Add(I(1, 44, vx: 0f, vy: 0f));
            skill.Hits.Add(H(12, 14, 0f, 1.0f, 7.0f, 2.4f, 22, 4f, 15f, 50, 14, 0.45f, 0, 0f, zoom: 0.6f));
            Fx(skill, 12, p =>
            {
                MockHolo.Fan(p.Pos + new Vector2(0f, 0.2f), p.Facing, 9.5f, 18, 0f, 180f, 0.01f, 0.85f);
                MockHolo.Fan(p.Pos + new Vector2(0f, 0.2f), -p.Facing, 6.5f, 10, 20f, 160f, 0.02f, 0.75f);
            });
            Fx(skill, 12, p => MockVfx.IceBurst(p.Pos, 5, 0.65f, 2.0f));
            Thud(skill, 12, 0.5f, 1.5f);
            skill.Anim = new PoseClip()
                .K(0, ready)
                .K(8, S(80f, 0.85f, -88f, lean: -4f, bodyY: 0.06f, ffx: 0.15f, ffy: 0.1f))
                .K(10, S(82f, 0.85f, -88f, lean: -6f, bodyY: 0.07f, ffx: 0.15f, ffy: 0.1f))
                .K(12, planted, Out)
                .K(30, planted)
                .K(44, ready);
            set.Skill = skill;

            // =========================================================
            // コンボグラフ（刀と同じ構造：弱 → 中 → 強、方向で派生）
            // =========================================================
            set.Link(set.GroundIdle, L, l1);
            set.Link(set.GroundIdle, M, g1);
            set.Link(set.GroundIdle, M, AttackDir.Up, launcher);
            set.Link(set.GroundIdle, Hv, h1);
            set.Link(set.GroundIdle, Hv, AttackDir.Down, hRise);

            set.Link(set.AirIdle, L, al1);
            set.Link(set.AirIdle, M, a1);
            set.Link(set.AirIdle, M, AttackDir.Down, plunge);
            set.Link(set.AirIdle, Hv, aH);
            set.Link(set.AirIdle, Hv, AttackDir.Down, hAir);

            set.Link(set.GroundDash, L, l1);
            set.Link(set.GroundDash, M, g4);      // ダッシュから薙ぎ払い
            set.Link(set.GroundDash, Hv, h1);
            set.Link(set.AirDash, L, al1);
            set.Link(set.AirDash, M, a1);
            set.Link(set.AirDash, Hv, aH);
            set.Link(set.AirDash, Hv, AttackDir.Down, hAir);

            set.Link(l1, L, l2);
            set.Link(l2, L, l3);
            set.Link(l3, L, l1);
            set.Link(al1, L, al2);
            set.Link(al2, L, al1);
            foreach (var l in new[] { l1, l2, l3 })
            {
                set.Link(l, M, g1);
                set.Link(l, M, AttackDir.Up, launcher);
                set.Link(l, Hv, h1);
                set.Link(l, Hv, AttackDir.Down, hRise);
            }
            foreach (var l in new[] { al1, al2 })
            {
                set.Link(l, M, a1);
                set.Link(l, M, AttackDir.Down, plunge);
                set.Link(l, Hv, aH);
                set.Link(l, Hv, AttackDir.Down, hAir);
            }

            set.Link(g1, M, g2);
            set.Link(g2, M, g3);
            set.Link(g3, M, g4);
            foreach (var g in new[] { g1, g2, g3 }) set.Link(g, M, AttackDir.Up, launcher);
            set.Link(a1, M, a2);
            set.Link(a2, M, a3);
            foreach (var a in new[] { a1, a2, a3 }) set.Link(a, M, AttackDir.Down, plunge);

            foreach (var g in new[] { g1, g2, g3, g4 })
            {
                set.Link(g, Hv, h1);
                set.Link(g, Hv, AttackDir.Down, hRise);
            }
            foreach (var a in new[] { a1, a2, a3 })
            {
                set.Link(a, Hv, aH);
                set.Link(a, Hv, AttackDir.Down, hAir);
            }
            set.Link(aH, Hv, AttackDir.Down, hAir);

            set.Link(h1, Hv, h2);
            set.Link(h1, Hv, AttackDir.Down, hRise);

            // ---- フレームデータ（発生＝攻撃まで / 硬直＝攻撃から終了まで） ----
            foreach (var m in new[] { l1, l2, l3, al1, al2 }) Retime(m, 5, 3);               // 弱
            foreach (var m in new[] { g1, g2, a1, a2 }) Retime(m, 6, 5);                 // 中
            foreach (var m in new[] { g3, g4, launcher, a3 }) Retime(m, 7, 6);           // 中（締め・派生）
            Retime(h1, 8, 7);                                                            // 強
            Retime(aH, 8, 7);
            Retime(h2, 9, 8);                                                            // 強（締め）

            GrowReach(set);
            return set;
        }
    }
}
