using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>メイドの基本姿勢と、技のポーズを書くための短縮関数。</summary>
    public static class MaidPoses
    {
        /// <summary>地上の姿勢。hand=手の方向, reach=腕の伸び, sword=剣の向き。</summary>
        public static Pose S(float hand, float reach, float sword, float lean = 8f, float bodyY = -0.06f, float two = 1f,
            float ffx = 0.30f, float fbx = -0.26f, float bodyX = 0f, float flip = 0f, float ffy = 0.06f, float fby = 0.06f, float head = 0f) =>
            new Pose
            {
                HandAng = hand, HandReach = reach, Sword = sword, Lean = lean, BodyY = bodyY, TwoHand = two,
                FootF = new Vector2(ffx, ffy), FootB = new Vector2(fbx, fby), BodyX = bodyX, Flip = flip, Head = head
            };

        /// <summary>空中の姿勢（脚をたたむ）。</summary>
        public static Pose A(float hand, float reach, float sword, float lean = 6f, float two = 1f, float flip = 0f,
            float ffx = 0.2f, float ffy = 0.36f, float fbx = -0.14f, float fby = 0.24f) =>
            S(hand, reach, sword, lean, 0f, two, ffx, fbx, 0f, flip, ffy, fby);

        /// <summary>構え（攻撃の戻り先）。両手で剣を前に立てる。</summary>
        public static readonly Pose Ready = S(-35f, 0.75f, 55f);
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
        public static MockMoveSet CreateMaid()
        {
            var set = new MockMoveSet();
            const AttackButton L = AttackButton.Light, M = AttackButton.Medium, Hv = AttackButton.Heavy;
            const Ease Out = Ease.Out;
            var lightCol = new Color(0.75f, 0.95f, 1f, 0.9f);
            var midCol = new Color(0.62f, 0.9f, 1f, 0.95f);
            var heavyCol = new Color(0.88f, 0.98f, 1f, 1f);
            var ready = MaidPoses.Ready;
            Pose S(float hand, float reach, float sword, float lean = 8f, float bodyY = -0.06f, float two = 1f,
                float ffx = 0.30f, float fbx = -0.26f, float bodyX = 0f, float flip = 0f, float ffy = 0.06f, float fby = 0.06f) =>
                MaidPoses.S(hand, reach, sword, lean, bodyY, two, ffx, fbx, bodyX, flip, ffy, fby);
            Pose A(float hand, float reach, float sword, float lean = 6f, float flip = 0f, float ffy = 0.36f, float fby = 0.24f, float ffx = 0.2f, float fbx = -0.14f) =>
                MaidPoses.A(hand, reach, sword, lean, 1f, flip, ffx, ffy, fbx, fby);

            // =========================================================
            // 弱：大剣を短く持って、突きと小振りを交互に。発生2〜3F
            // =========================================================
            var l1 = new MockMove { Name = "弱・小突き", Total = 10, ComboFrom = 3, ComboTo = 10, DashCancelFrom = 4, SkillCancelFrom = 3, JumpCancelFrom = 4, SlashColor = lightCol, SlashWidth = 0.6f };
            l1.Hits.Add(H(2, 3, 1.75f, 1.2f, 1.9f, 0.6f, 2, 0.8f, 0f, 12, 2, 0.01f, 0, 0f));
            l1.Impulses.Add(I(1, 2, vx: 2f));
            l1.Anim = new PoseClip()
                .K(0, S(-20f, 0.55f, 10f, lean: 4f))
                .K(2, S(-5f, 1f, 2f, lean: 16f, bodyX: 0.08f, ffx: 0.42f), Out)
                .K(4, S(-5f, 1f, 2f, lean: 16f, bodyX: 0.08f, ffx: 0.42f))
                .K(10, S(-20f, 0.65f, 20f, lean: 8f));

            var l2 = new MockMove { Name = "弱・小振り", Total = 11, ComboFrom = 4, ComboTo = 11, DashCancelFrom = 5, SkillCancelFrom = 4, JumpCancelFrom = 5, SlashColor = lightCol, SlashWidth = 0.6f };
            l2.Hits.Add(H(3, 4, 1.5f, 1.0f, 2.2f, 1.5f, 3, 0.8f, 0f, 13, 2, 0.015f, 0, -20f));
            l2.Impulses.Add(I(1, 2, vx: 2f));
            l2.Anim = new PoseClip()
                .K(0, S(30f, 0.7f, 75f, lean: 4f))
                .K(3, S(-25f, 1f, -15f, lean: 16f, bodyX: 0.06f, ffx: 0.4f), Out)
                .K(5, S(-25f, 1f, -15f, lean: 16f, bodyX: 0.06f, ffx: 0.4f))
                .K(11, S(-20f, 0.6f, 10f, lean: 6f));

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
            var g1 = new MockMove { Name = "中・袈裟斬り", Total = 18, ComboFrom = 7, ComboTo = 18, DashCancelFrom = 8, SkillCancelFrom = 7, JumpCancelFrom = 9, SlashColor = midCol };
            g1.Hits.Add(H(5, 7, 1.4f, 1.1f, 2.6f, 2.0f, 7, 2.5f, 0f, 20, 5, 0.06f, 0, -40f));
            g1.Impulses.Add(I(1, 5, vx: 4f));
            var g1End = S(-50f, 0.9f, -60f, lean: 20f, bodyY: -0.14f, ffx: 0.45f, bodyX: 0.08f);
            g1.Anim = new PoseClip()
                .K(0, ready)
                .K(3, S(75f, 0.75f, 135f, lean: -6f, bodyY: -0.02f, ffx: 0.22f))
                .K(5, S(10f, 1f, 15f, lean: 16f, bodyY: -0.1f, ffx: 0.42f, bodyX: 0.05f), Out)
                .K(7, g1End, Out)
                .K(11, g1End)
                .K(18, ready);

            var g2 = new MockMove { Name = "中・逆袈裟", Total = 18, ComboFrom = 7, ComboTo = 18, DashCancelFrom = 8, SkillCancelFrom = 7, JumpCancelFrom = 9, SlashColor = midCol };
            g2.Hits.Add(H(5, 7, 1.3f, 1.3f, 2.6f, 2.2f, 7, 2.5f, 0f, 20, 5, 0.06f, 0, 40f));
            g2.Impulses.Add(I(1, 5, vx: 4f));
            var g2End = S(60f, 0.95f, 75f, lean: -4f, bodyY: 0f, ffx: 0.38f);
            g2.Anim = new PoseClip()
                .K(0, g1End)
                .K(3, S(-100f, 0.8f, -155f, lean: 18f, bodyY: -0.14f, ffx: 0.4f))
                .K(5, S(-20f, 1f, 0f, lean: 10f, bodyY: -0.08f, ffx: 0.42f), Out)
                .K(7, g2End, Out)
                .K(11, g2End)
                .K(18, ready);

            // 旋回：前で一度振り、背中側を回ってもう一度前で振る（2Dなので回る瞬間は左右反転で見せる）
            var g3 = new MockMove { Name = "中・旋回斬り", Total = 26, ComboFrom = 13, ComboTo = 26, DashCancelFrom = 13, SkillCancelFrom = 12, JumpCancelFrom = 13, SlashColor = midCol };
            g3.Hits.Add(H(5, 6, 1.5f, 1.0f, 2.6f, 1.4f, 5, 1.5f, 0f, 22, 4, 0.05f, 0, 0f));
            g3.Hits.Add(H(8, 12, 0f, 1.0f, 5.0f, 1.4f, 6, 3f, 0f, 24, 5, 0.08f, 1, 0f));
            g3.Impulses.Add(I(1, 10, vx: 3f));
            var g3End = S(0f, 1f, -5f, lean: 14f, bodyY: -0.1f, ffx: 0.42f);
            g3.Anim = new PoseClip()
                .K(0, g2End)
                .K(3, S(170f, 0.7f, 178f, lean: -8f, bodyY: -0.04f))
                .K(5, S(0f, 1f, 0f, lean: 14f, bodyY: -0.1f, ffx: 0.4f), Out)
                .K(7, S(150f, 0.8f, 160f, lean: 0f, bodyY: -0.08f, flip: 1f))
                .K(9, S(0f, 1f, 5f, lean: 10f, bodyY: -0.1f, flip: 1f), Out)
                .K(10, S(170f, 0.8f, 175f, lean: 0f, bodyY: -0.08f))
                .K(12, g3End, Out)
                .K(16, g3End)
                .K(26, ready);

            var g4 = new MockMove { Name = "中・薙ぎ払い（締め）", Total = 32, ComboFrom = 11, ComboTo = 22, DashCancelFrom = 14, SkillCancelFrom = 11, SlashColor = midCol, SlashWidth = 1.3f };
            g4.Hits.Add(H(9, 11, 1.5f, 1.0f, 2.8f, 1.8f, 12, 9f, 4f, 40, 10, 0.25f, 0, -15f));
            g4.Impulses.Add(I(1, 8, vx: 0f));
            g4.Impulses.Add(I(9, 10, vx: 9f));
            g4.Impulses.Add(I(11, 32, vx: 0f));
            var g4End = S(-95f, 0.85f, -150f, lean: 26f, bodyY: -0.18f, ffx: 0.5f, bodyX: 0.1f);
            g4.Anim = new PoseClip()
                .K(0, ready)
                .K(4, S(150f, 0.8f, 165f, lean: -12f, bodyY: -0.02f, ffx: 0.2f))
                .K(8, S(155f, 0.8f, 172f, lean: -14f, bodyY: 0f, ffx: 0.2f))
                .K(10, S(-5f, 1f, -10f, lean: 24f, bodyY: -0.16f, ffx: 0.5f, bodyX: 0.1f), Out)
                .K(13, g4End, Out)
                .K(22, g4End)
                .K(32, ready);

            var launcher = new MockMove { Name = "中・打ち上げ", Total = 26, GravityScale = 0.8f, ComboFrom = 10, ComboTo = 26, DashCancelFrom = 10, JumpCancelFrom = 8, SkillCancelFrom = 10, LandCheckFrom = 8, SlashColor = midCol };
            launcher.Hits.Add(H(5, 8, 1.0f, 1.6f, 1.8f, 2.8f, 8, 1.5f, 18f, 30, 6, 0.1f, 0, 75f));
            launcher.Impulses.Add(I(1, 4, vx: 0f));
            launcher.Impulses.Add(I(5, 5, vx: 1f, vy: 17f));
            launcher.Anim = new PoseClip()
                .K(0, ready)
                .K(4, S(-60f, 0.9f, -40f, lean: 22f, bodyY: -0.2f, ffx: 0.42f))
                .K(7, S(85f, 1f, 95f, lean: -6f, bodyY: 0.05f, ffx: 0.2f, ffy: 0.25f, fby: 0.15f), Out)
                .K(10, S(95f, 0.95f, 100f, lean: -8f, bodyY: 0.05f, ffx: 0.2f, ffy: 0.3f, fby: 0.2f))
                .K(26, A(90f, 0.9f, 100f, lean: -4f));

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
            var h1 = new MockMove { Name = "強・大上段", Total = 42, ChargeUntil = 13, ComboFrom = 26, ComboTo = 42, DashCancelFrom = 26, SkillCancelFrom = 22, JumpCancelFrom = 26, SlashColor = heavyCol, SlashWidth = 2.4f };
            h1.Impulses.Add(I(1, 4, vx: -2f));
            h1.Impulses.Add(I(5, 13, vx: 0f));
            h1.Impulses.Add(I(14, 15, vx: 10f));
            h1.Impulses.Add(I(16, 42, vx: 0f));
            h1.Hits.Add(H(15, 17, 1.5f, 1.1f, 2.8f, 2.4f, 22, 5f, 3f, 45, 13, 0.35f, 0, -60f, zoom: 0.6f));
            h1.Hits.Add(H(18, 24, 3.0f, 0.6f, 3.2f, 1.3f, 8, 2f, 12f, 40, 5, 0.1f, 1, 90f));     // 走る氷柱
            Fx(h1, 16, p => MockVfx.IceSpikes(Ahead(p, 1.6f), p.Facing, 5, 0.6f, 1.3f, 0.035f));
            var h1End = S(-35f, 1f, -28f, lean: 34f, bodyY: -0.24f, ffx: 0.55f, bodyX: 0.14f);
            h1.Anim = new PoseClip()
                .K(0, ready)
                .K(6, S(100f, 0.95f, 105f, lean: -8f, bodyY: 0.02f, ffx: 0.26f))
                .K(13, S(115f, 0.9f, 125f, lean: -14f, bodyY: 0.03f, ffx: 0.26f))
                .K(15, S(15f, 1f, 15f, lean: 22f, bodyY: -0.14f, ffx: 0.5f, bodyX: 0.1f), Out)
                .K(17, h1End, Out)
                .K(28, h1End)
                .K(42, ready);

            // 氷華旋風：低く溜めて前で一閃、背中を回して二閃目で周囲に氷柱を咲かせる
            var h2 = new MockMove { Name = "強・氷華旋風（締め）", Total = 52, ChargeUntil = 12, DashCancelFrom = 32, SkillCancelFrom = 30, SlashColor = heavyCol, SlashWidth = 2.6f };
            h2.Impulses.Add(I(1, 12, vx: 0f));
            h2.Impulses.Add(I(13, 14, vx: 8f));
            h2.Impulses.Add(I(15, 52, vx: 0f));
            h2.Hits.Add(H(13, 15, 1.4f, 1.0f, 2.8f, 1.6f, 14, 2f, 4f, 45, 10, 0.25f, 0, 0f, zoom: 0.4f));
            h2.Hits.Add(H(19, 22, 0f, 1.2f, 6.0f, 2.6f, 24, 6f, 15f, 55, 16, 0.5f, 1, 0f, zoom: 0.9f));
            Fx(h2, 20, p => MockVfx.IceBurst(p.Pos, 3, 0.75f, 1.8f));
            var h2End = S(70f, 1f, 85f, lean: -6f, bodyY: 0f);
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
                .K(38, h2End)
                .K(52, ready);

            // 下＋強：足元から氷柱を突き上げて相手ごと昇り、頂点から剣ごと落ちる一連の動作
            var hRise = new MockMove { Name = "下強・氷柱昇り", Total = 34, GravityScale = 0.8f, ChargeUntil = 9, SlashColor = heavyCol, SlashWidth = 2.2f };
            hRise.Impulses.Add(I(1, 9, vx: 0f));
            hRise.Impulses.Add(I(10, 10, vx: 1f, vy: 18f));
            hRise.Hits.Add(H(10, 13, 0.9f, 1.6f, 1.8f, 3.2f, 18, 1f, 18f, 40, 10, 0.3f, 0, 80f, zoom: 0.5f));
            Fx(hRise, 10, p => { MockIceSpike.Spawn(Ahead(p, 0.9f), 3.0f, 1.0f, p.Facing, 0f); MockVfx.IceShards(Ahead(p, 0.9f), 8); });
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
            Fx(heavyShock, 1, p => MockVfx.IceBurst(p.Pos, 3, 0.65f, 1.5f));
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
            Fx(skill, 12, p => MockVfx.IceBurst(p.Pos, 5, 0.65f, 2.0f));
            var planted = S(-75f, 0.95f, -90f, lean: 22f, bodyY: -0.3f, ffx: 0.42f, fbx: -0.36f);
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
            set.Link(l2, L, l1);
            set.Link(al1, L, al2);
            set.Link(al2, L, al1);
            foreach (var l in new[] { l1, l2 })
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
            set.Link(launcher, M, a1);
            set.Link(a1, M, a2);
            set.Link(a2, M, a3);
            foreach (var a in new[] { a1, a2, a3, launcher }) set.Link(a, M, AttackDir.Down, plunge);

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

            return set;
        }
    }
}
