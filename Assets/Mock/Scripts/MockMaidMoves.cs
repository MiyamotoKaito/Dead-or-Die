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

        /// <summary>三日月の斬撃（新しい演出のときだけ）。x, y はキャラの足元から。</summary>
        static void NewSlash(MockPlayer p, float x, float y, float radius, float from, float to, float thick = 0.42f, float flat = 1f, float tilt = 0f, float life = 14f, bool sakura = false)
        {
            if (MockIceFx.Enabled) MockIceFx.Slash(Ahead(p, x) + new Vector2(0f, y), p.Facing, radius, from, to, thick, flat, tilt, life, sakura);
        }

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

            // 弱2・片手薙ぎ：剣を背中に回して溜め、右腕一本で水平に薙ぐ
            var l2 = Light("弱・片手薙ぎ");
            l2.Hits.Add(H(5, 6, 1.5f, 1.0f, 2.4f, 1.2f, 3, 1.5f, 0f, 13, 3, 0.03f, 0, 0f));
            l2.Impulses.Add(I(1, 3, vx: 0f));
            l2.Impulses.Add(I(4, 6, vx: 9f));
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
            // 中：大剣の連撃。4段とも違う形で見せる
            // 縦の振り下ろし → 踏み込んで低く薙ぐ → 2回転して斬り上げ → 跳んで縦に一回転し、叩きつける
            // 1段を約20〜35F見せ、溜めと振り終わりで止まる。フレームは調整済みの値をそのまま書く（Retime は通さない）
            // =========================================================
            MockMove Mid(string name, int total, int comboFrom, int dashFrom) => new MockMove
            {
                Name = name, Total = total, ComboFrom = comboFrom, ComboTo = total, DashCancelFrom = dashFrom,
                SkillCancelFrom = dashFrom, JumpCancelFrom = dashFrom, SlashColor = midCol, ArcFx = true
            };

            // 新しい主人公の1段目。剣を肩の後ろ上に担ぎ、踏み込みながら頭上を通して前の低い所へ斬り下ろし、振り抜かずにそこで止める
            var g1 = Mid("中・袈裟斬り", 38, 26, 18);
            g1.Sakura = true;
            g1.ReturnTotal = 10; // 前で止めた剣を体の横へ引き戻す
            g1.Hits.Add(H(13, 15, 1.4f, 1.1f, 2.6f, 2.0f, 7, 2.5f, 0f, 30, 5, 0.06f, 0, -55f));
            g1.Impulses.Add(I(1, 9, vx: 0.5f));
            g1.Impulses.Add(I(10, 14, vx: 5f));
            Fx(g1, 12, p => NewSlash(p, 1.4f, 1.65f, 3.04f, 166f, 30f, 0.46f, 0.64f, -58f, sakura: true)); // 絵の剣先3点を通る、斜めに傾けた楕円。体の後ろへは回らない
            Thud(g1, 16, 2.6f, 0.5f);
            var g1End = S(-62f, 0.95f, -72f, lean: 30f, bodyY: -0.22f, ffx: 0.54f, fbx: -0.3f, bodyX: 0.14f, tw: 1.1f);
            g1.Anim = new PoseClip()
                .K(0, ready)
                .K(9, S(95f, 0.55f, 160f, lean: -12f, bodyY: -0.08f, ffx: 0.24f, fbx: -0.34f, tw: -1.1f))
                .K(12, S(60f, 0.85f, 125f, lean: 2f, bodyY: -0.1f, ffx: 0.36f, fbx: -0.34f, tw: -0.3f), Out)
                .K(13, S(10f, 1f, 15f, lean: 18f, bodyY: -0.12f, ffx: 0.46f, bodyX: 0.06f, tw: 0.9f), Out)
                .K(17, g1End, Out)
                .K(26, g1End)
                .K(38, ready);
            g1.Sway(0, 0f).Sway(4, 0.8f, -0.05f).Sway(11, 1.6f, -0.12f).Sway(13, -1f, 0.05f).Sway(17, -0.6f, 0.06f).Sway(21, 0f, 0f).Sway(38, 0f); // 止めの傾きは、低い剣先が床に入らない範囲

            // 2段目。1段目で前に止めた剣を後ろへ引きながら背中を見せて低く溜め、踏み込みながら前下から斬り上げ、振り抜かずに体の前の高い所で止める。止めた剣は前へ倒しながら手元へ引き戻す（技名は絵の対応表に合わせて元のまま）
            var g2 = Mid("中・踏み込み薙ぎ", 40, 27, 19);
            g2.Sakura = true;
            g2.Hits.Add(H(12, 14, 1.5f, 1.5f, 3.0f, 2.8f, 7, 4.5f, 0f, 30, 5, 0.06f, 0, 65f));
            g2.Impulses.Add(I(1, 9, vx: 0.4f));
            g2.Impulses.Add(I(10, 14, vx: 6f));   // 低く踏み込んでから伸び上がる
            g2.Impulses.Add(I(15, 18, vx: 1f));
            Fx(g2, 11, p => NewSlash(p, 2.15f, 2.13f, 2.19f, -210f, -46f, 0.46f, 0.70f, 122f, sakura: true)); // 低い剣先から止めた剣先までを通る、1段目と同じ傾きの楕円。敵の高さで当たる範囲の近くまで前へ出る。体の後ろへは回らない
            var g2End = S(30f, 0.95f, 72f, lean: -4f, bodyY: -0.08f, ffx: 0.5f, fbx: -0.34f, tw: 0.8f);
            g2.Anim = new PoseClip()
                .K(0, g1End)
                .K(10, S(-150f, 0.8f, -172f, lean: 26f, bodyY: -0.22f, ffx: 0.5f, tw: 1.1f))
                .K(12, S(0f, 1f, 34f, lean: 8f, bodyY: -0.16f, ffx: 0.5f, tw: 1f), Out)
                .K(14, S(36f, 1f, 63f, lean: -8f, bodyY: -0.04f, ffx: 0.5f, tw: 0.8f), Out)
                .K(18, g2End, Out)
                .K(27, g2End)
                .K(40, ready);
            g2.Sway(0, 0f).Sway(9, -1.2f, 0.06f).Sway(11, 0f, 0f).Sway(14, 1f, -0.05f).Sway(18, 0.8f, -0.05f).Sway(23, 0f, 0f).Sway(40, 0f); // 斬り上げの出だしは剣先が低いので、床に入らないよう傾けない

            // 3段目。2段目で前に止めた剣を頭上から後ろへ担ぎ直し、体の手前の低い所を通して前へ斬り上げ、背中を見せて頭の後ろへ担ぐ。剣は手前の下から奥の上へ、体のまわりを回る。続けないときは頭上から前へ倒しながら手元へ引き戻す（技名は絵の対応表に合わせて元のまま）
            var g3 = Mid("中・旋回斬り上げ", 44, 31, 23);
            g3.Sakura = true;
            g3.Hits.Add(H(16, 19, 1.7f, 1.7f, 3.4f, 3.4f, 15, 4.5f, 15f, 40, 6, 0.10f, 0, 65f)); // 旧3回分の威力を1回にまとめる。4段目が溜めてから届くまで落ちない高さへ浮かせる
            g3.Impulses.Add(I(1, 12, vx: 0f));
            g3.Impulses.Add(I(13, 18, vx: 5f));
            g3.Impulses.Add(I(19, 22, vx: 1f));
            g3.Impulses.Add(I(27, 44, vx: 0f));
            Fx(g3, 15, p => NewSlash(p, 1.01f, 2.02f, 3.64f, 84f, 272f, 0.42f, 0.55f, 170f, 21f, sakura: true)); // 手前の低い所から前を回って奥の上へ抜ける、つぶれた輪。絵の剣先を通り、当たる範囲の近くまで前へ出る
            var g3End = S(110f, 0.95f, 150f, lean: -12f, bodyY: -0.04f, ffx: 0.34f, fbx: -0.36f, tw: 1f);
            g3.Anim = new PoseClip()
                .K(0, S(-330f, 0.95f, -288f, lean: -4f, bodyY: -0.08f, ffx: 0.5f, fbx: -0.34f, tw: 0.8f)) // 2段目の止めと同じ形
                .K(4, S(-220f, 0.9f, -210f, lean: -6f, bodyY: -0.04f, ffx: 0.44f, tw: -0.2f))
                .K(7, S(-180f, 1f, -165f, lean: 8f, bodyY: -0.06f, ffx: 0.44f, tw: -0.6f))
                .K(12, S(-155f, 1f, -153f, lean: 12f, bodyY: -0.16f, ffx: 0.44f, tw: -0.6f))
                .K(14, S(-78f, 0.7f, -62f, lean: 14f, bodyY: -0.16f, ffx: 0.46f, tw: 0.2f), Out)  // 体の手前を通る
                .K(15, S(-35f, 1f, -9f, lean: 20f, bodyY: -0.18f, ffx: 0.54f, tw: 0.6f), Out)
                .K(17, S(-5f, 1f, 17f, lean: 10f, bodyY: -0.1f, ffx: 0.5f, tw: 0.9f), Out)
                .K(19, S(40f, 1f, 62f, lean: 2f, bodyY: -0.06f, ffx: 0.42f, tw: 1f), Out)
                .K(21, S(80f, 1f, 94f, lean: -6f, bodyY: -0.04f, ffx: 0.36f, tw: 1f), Out)
                .K(23, g3End, Out)
                .K(31, g3End)
                .K(44, ready);
            g3.Sway(0, 0f).Sway(11, -1.2f, 0.06f).Sway(14, 0f, 0f).Sway(18, 1f, -0.05f).Sway(22, 1.4f, -0.05f).Sway(30, 0f, 0f).Sway(44, 0f); // 剣先が床の近くを通るコマは、床に入らないよう傾けない

            // 4段目（締め）。担いだ剣を背中を見せたまま体の奥へ沈め、深く溜めてから、踏み込んで奥の下から前へ出し、胴を前へ投げ出しながら手前の上へ振り抜いて、そこでぴたりと止める（剣だけを手首で回さない）。止めた剣は腕ごと後ろへ下ろし、体の手前の低い所を通して構えへ戻す（技名は元のまま）
            var g4 = Mid("中・跳び縦回転（締め）", 58, 42, 36);
            g4.Sakura = true;
            g4.JumpCancelFrom = 999;
            g4.Hits.Add(H(19, 23, 1.8f, 1.9f, 3.7f, 3.8f, 19, 6f, 12f, 40, 10, 0.2f, 0, 65f)); // 旧2回分の威力を1回にまとめ、高く打ち上げて締める
            g4.Impulses.Add(I(1, 16, vx: 0f));
            g4.Impulses.Add(I(17, 23, vx: 6f));   // 伸び上がりながら踏み込む
            g4.Impulses.Add(I(24, 28, vx: 1f));
            g4.Impulses.Add(I(29, 58, vx: 0f));
            Fx(g4, 18, p => NewSlash(p, 1.95f, 2.2f, 3.42f, 109f, 380f, 0.5f, 0.45f, 155f, 26f, sakura: true)); // 奥の低い所から前を回って手前の上へ抜ける、つぶれた輪。3段目と反対に傾く
            Thud(g4, 24, 0.8f, 0.8f);
            var g4End = S(152f, 1f, 156f, lean: 30f, bodyY: -0.1f, ffx: 0.56f, fbx: -0.4f, tw: -0.8f);
            g4.Anim = new PoseClip()
                .K(0, g3End)
                .K(5, S(200f, 0.6f, 176f, lean: 14f, bodyY: -0.12f, ffx: 0.34f, tw: 1f))
                .K(16, S(200f, 0.6f, 168f, lean: 30f, bodyY: -0.34f, ffx: 0.4f, fbx: -0.4f, tw: 1.2f))
                .K(17, S(-60f, 0.8f, -45f, lean: 28f, bodyY: -0.3f, ffx: 0.42f, tw: 1.1f), Out) // 手が先に出て、剣が遅れてついてくる
                .K(18, S(-30f, 1f, -12f, lean: 20f, bodyY: -0.2f, ffx: 0.44f, tw: 1f), Out)
                .K(20, S(10f, 1f, 25f, lean: 8f, bodyY: -0.08f, ffx: 0.5f, tw: 0.4f), Out)
                .K(22, S(90f, 1f, 92f, lean: 12f, bodyY: -0.08f, ffx: 0.54f, tw: -0.4f), Out)
                .K(24, g4End, Out)
                .K(42, g4End)
                .K(58, ready);
            g4.Sway(0, 0f).Sway(5, -1f, 0.05f).Sway(15, -1.6f, 0.08f).Sway(17, -0.2f, 0.02f).Sway(20, 1.2f, -0.05f).Sway(22, 1.2f, -0.055f).Sway(23, 1f, -0.012f)
                .Sway(24, 0f, 0.067f).Sway(25, 0f, 0.05f).Sway(26, 0f, 0.033f).Sway(27, 0f, 0.017f).Sway(28, 0f, 0f).Sway(58, 0f); // 24F で体・足・剣を同時に止める（踏み込みの余りで体が進む分だけ絵を戻し、足が滑らないようにする）

            var launcher = new MockMove { Name = "中・打ち上げ", Total = 36, ComboFrom = 10, ComboTo = 36, DashCancelFrom = 12, JumpCancelFrom = 10, SkillCancelFrom = 10, SlashColor = midCol };
            launcher.Hits.Add(H(5, 8, 1.0f, 1.6f, 1.8f, 2.8f, 8, 1.5f, 18f, 30, 6, 0.1f, 0, 75f));
            // 剣を斜め前に突き立て、柄に体重を預ける（刃の半分が地面から出ている）
            var stuck = S(5f, 1f, -62f, lean: 26f, bodyY: -0.2f, ffx: 0.5f, fbx: -0.34f, bodyX: 0.08f);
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
            h1.Hits.Add(H(18, 24, 3.0f, 0.6f, 3.2f, 1.3f, 8, 2f, 12f, 40, 5, 0.1f, 1, 90f));     // 走る氷柱
            Thud(h1, 17, 2.6f, 1.4f);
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
            Thud(skill, 12, 0.5f, 1.5f);
            skill.Anim = new PoseClip()
                .K(0, ready)
                .K(8, S(80f, 0.85f, -88f, lean: -4f, bodyY: 0.06f, ffx: 0.15f, ffy: 0.1f))
                .K(10, S(82f, 0.85f, -88f, lean: -6f, bodyY: 0.07f, ffx: 0.15f, ffy: 0.1f))
                .K(12, planted, Out)
                .K(30, planted)
                .K(44, ready);
            set.Skill = skill;
            set.Super = MockSuper.CreateMove(ready);

            // =========================================================
            // コンボグラフ（中 → 強、方向で派生）。弱は使わない：出し始めをつないでいないので、下の弱どうしのつなぎには入らない
            // =========================================================
            set.Link(set.GroundIdle, M, g1);
            set.Link(set.GroundIdle, M, AttackDir.Up, launcher);
            set.Link(set.GroundIdle, Hv, h1);
            set.Link(set.GroundIdle, Hv, AttackDir.Down, hRise);

            set.Link(set.AirIdle, M, a1);
            set.Link(set.AirIdle, M, AttackDir.Down, plunge);
            set.Link(set.AirIdle, Hv, aH);
            set.Link(set.AirIdle, Hv, AttackDir.Down, hAir);

            set.Link(set.GroundDash, M, g4);      // ダッシュから薙ぎ払い
            set.Link(set.GroundDash, Hv, h1);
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
            foreach (var m in new[] { a1, a2 }) Retime(m, 6, 5);                         // 空中中
            foreach (var m in new[] { launcher, a3 }) Retime(m, 7, 6);           // 中（締め・派生）
            Retime(h1, 8, 7);                                                            // 強
            Retime(aH, 8, 7);
            Retime(h2, 9, 8);                                                            // 強（締め）

            // ---- 新しい主人公の絵に合わせた桜色の斬撃（絵の剣先を通る、傾けた楕円） ----
            foreach (var m in new[] { l1, l2, l3, al1, al2, a1, a2, a3, launcher, h1, h2, hRise, hAir, heavyShock, aH, plunge, iceLand, skill })
            {
                m.Sakura = true;
                m.ArcFx = true;
            }
            Fx(l1, 4, p => NewSlash(p, -0.08f, 1.87f, 2.99f, -110f, 112f, 0.36f, life: 11f, sakura: true));
            Fx(l2, 4, p => NewSlash(p, 0.19f, 2.25f, 2.76f, 143f, -59f, 0.36f, life: 11f, sakura: true));
            Fx(l3, 4, p => NewSlash(p, 1.2f, 1.52f, 2.4f, 168f, 4f, 0.3f, flat: 0.14f, life: 12f, sakura: true));
            Fx(al1, 4, p => NewSlash(p, 1f, 1.7f, 2.3f, 168f, 4f, 0.28f, flat: 0.14f, life: 11f, sakura: true));
            Fx(al2, 4, p => NewSlash(p, -0.14f, 1.47f, 3.27f, 97f, -44f, 0.34f, life: 11f, sakura: true));
            Fx(a1, 5, p => NewSlash(p, 0.61f, 1.92f, 3.21f, -20f, -217f, 0.42f, 0.56f, 145f, 13f, sakura: true));
            Fx(a2, 5, p => NewSlash(p, 0.17f, 1.59f, 3.51f, 112f, 325f, 0.42f, 0.74f, 130f, 13f, sakura: true));
            Fx(a3, 6, p => NewSlash(p, 0.76f, 1.86f, 3.07f, 22f, -171f, 0.42f, 0.74f, 95f, 11f, sakura: true));
            Fx(a3, 14, p => NewSlash(p, 0.61f, 1.72f, 3.10f, 40f, -160f, 0.5f, 0.74f, 90f, 16f, sakura: true));
            Fx(aH, 7, p => NewSlash(p, 0.42f, 1.76f, 3.63f, 13f, -214f, 0.55f, 0.56f, 135f, 18f, sakura: true));
            Fx(hAir, 9, p => NewSlash(p, 0.06f, 1.17f, 3.31f, 5f, -183f, 0.5f, 0.74f, 120f, 14f, sakura: true));
            Fx(hRise, 9, p => NewSlash(p, 0.86f, 2.47f, 2.90f, -168f, -15f, 0.55f, 0.56f, 125f, 18f, sakura: true));
            Fx(launcher, 6, p => NewSlash(p, 0.81f, 2.44f, 2.85f, 156f, 360f, 0.46f, 0.68f, 130f, 15f, sakura: true));
            Fx(h1, 7, p => NewSlash(p, 1.65f, 2.30f, 2.68f, -16f, -183f, 0.6f, 0.56f, 125f, 22f, sakura: true));
            Fx(h2, 8, p => NewSlash(p, 1.02f, 2.45f, 3.05f, 89f, 239f, 0.5f, 0.68f, 145f, 16f, sakura: true));
            Fx(h2, 15, p => NewSlash(p, 0.82f, 2.05f, 2.98f, 84f, 334f, 0.6f, 0.68f, 165f, 24f, sakura: true));
            Fx(skill, 10, p => NewSlash(p, 1.56f, 2.30f, 2.68f, -18f, -191f, 0.5f, 0.56f, 125f, 18f, sakura: true));

            GrowReach(set);
            return set;
        }
    }
}
