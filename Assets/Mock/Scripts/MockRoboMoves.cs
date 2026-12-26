using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    public sealed partial class MockMoveSet
    {
        static void Fx(MockMove m, int frame, System.Action<MockPlayer> fx) => m.Events.Add(new MoveEvent { Frame = frame, Fx = fx });

        /// <summary>三日月の斬撃。x, y はキャラの足元から。</summary>
        static void Slash(MockPlayer p, float x, float y, float radius, float from, float to, float thick = 0.42f, float flat = 1f, float tilt = 0f, float life = 14f) =>
            MockSlashFx.Slash(Ahead(p, x) + new Vector2(0f, y), p.Facing, radius, from, to, thick, flat, tilt, life);

        static Vector2 Ahead(MockPlayer p, float x) => p.Pos + new Vector2(x * p.Facing, 0f);

        /// <summary>大剣の長さの分だけ、剣の攻撃判定を前に伸ばす（Group が 0 でない別の判定はそのまま）。</summary>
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
        /// 判定・移動・演出・受付を、発生前／持続／硬直の3区間ごとに伸び縮みさせる。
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
            m.Total = t1;
        }

        /// <summary>
        /// 桜色の大剣を片手で振る、三本角のロボ。中は大剣の連撃、強は溜めてからの重い一撃。
        /// 刀より1段ずつ遅いぶん、判定が広い。
        /// </summary>
        public static MockMoveSet CreateRobo()
        {
            var set = new MockMoveSet();
            const AttackButton L = AttackButton.Light, M = AttackButton.Medium, Hv = AttackButton.Heavy;
            void Thud(MockMove m, int frame, float ahead, float power) =>
                Fx(m, frame, p => MockVfx.GroundImpact(p.Stage, Ahead(p, ahead), power));

            // =========================================================
            // 弱：今は使わない（下のコンボグラフで、出し始めをつないでいない）。3段とも発生5F・硬直3F
            // =========================================================
            MockMove Light(string name) => new MockMove
            {
                Name = name, Total = 9, ComboFrom = 6, ComboTo = 9, DashCancelFrom = 7, SkillCancelFrom = 6, JumpCancelFrom = 7
            };

            // 弱1・斬り上げ：低く沈んで剣を後ろ下に引き、足元から前上へ振り抜く。一振りごとに大きく前へ滑る
            var l1 = Light("弱・斬り上げ");
            l1.Hits.Add(H(5, 6, 1.3f, 1.4f, 2.2f, 2.0f, 2, 1.5f, 1.5f, 12, 3, 0.03f, 1, 0f));
            l1.Impulses.Add(I(1, 3, vx: -1f));
            l1.Impulses.Add(I(4, 6, vx: 10f));
            l1.Impulses.Add(I(7, 9, vx: 0f));

            // 弱2・片手薙ぎ：剣を背中に回して溜め、右腕一本で水平に薙ぐ
            var l2 = Light("弱・片手薙ぎ");
            l2.Hits.Add(H(5, 6, 1.5f, 1.0f, 2.4f, 1.2f, 3, 1.5f, 0f, 13, 3, 0.03f, 0, 0f));
            l2.Impulses.Add(I(1, 3, vx: 0f));
            l2.Impulses.Add(I(4, 6, vx: 9f));
            l2.Impulses.Add(I(7, 9, vx: 0f));

            // 弱3・横一文字：2撃目で前下へ流れた剣を、そのまま体の脇を通して後ろへ回し、腰の高さで前へ大きく薙ぎ払う。締めの一撃
            var l3 = Light("弱・横一文字");
            l3.Hits.Add(H(5, 6, 1.6f, 1.0f, 3.0f, 1.1f, 4, 3.5f, 1f, 16, 4, 0.06f, 1, 0f));
            l3.Impulses.Add(I(1, 3, vx: 0f));
            l3.Impulses.Add(I(4, 6, vx: 11f));
            l3.Impulses.Add(I(7, 9, vx: 0f));

            MockMove AirLight(string name, int hitFrame, float angle)
            {
                var m = new MockMove { Name = name, Total = 11, Air = true, GravityScale = 0.25f, ComboFrom = hitFrame + 1, ComboTo = 11, DashCancelFrom = 4, SkillCancelFrom = 3, JumpCancelFrom = 4 };
                m.Hits.Add(H(hitFrame, hitFrame + 1, 1.5f, 1.0f, 2.1f, 1.4f, 2, 0.6f, 4f, 16, 2, 0.01f, 0, angle));
                m.Impulses.Add(I(1, 1, vx: 0.5f, vy: 1.2f, vyIsMin: true));
                return m;
            }
            var al1 = AirLight("空中弱・小突き", 2, 0f);
            var al2 = AirLight("空中弱・小振り", 3, -20f);

            // =========================================================
            // 中：大剣の連撃。4段とも違う形で見せる
            // 斜めに斬り下ろす → 前下から斬り上げる → 体のまわりを回して斬り上げ、担ぐ → 奥の下から手前の上へ振り抜く
            // 1段を38〜58F見せ、溜めと振り終わりで止まる。フレームは調整済みの値をそのまま書く（Retime は通さない）
            // =========================================================
            MockMove Mid(string name, int total, int comboFrom, int dashFrom) => new MockMove
            {
                Name = name, Total = total, ComboFrom = comboFrom, ComboTo = total, DashCancelFrom = dashFrom,
                SkillCancelFrom = dashFrom, JumpCancelFrom = dashFrom, ArcFx = true
            };

            // 1段目。剣を肩の後ろ上に担ぎ、踏み込みながら頭上を通して前の低い所へ斬り下ろし、振り抜かずにそこで止める
            var g1 = Mid("中・袈裟斬り", 38, 26, 18);
            g1.ReturnTotal = 10; // 前で止めた剣を体の横へ引き戻す
            g1.Hits.Add(H(13, 15, 1.4f, 1.1f, 2.6f, 2.0f, 7, 2.5f, 0f, 30, 5, 0.06f, 0, -55f));
            g1.Impulses.Add(I(1, 9, vx: 0.5f));
            g1.Impulses.Add(I(10, 14, vx: 5f));
            Fx(g1, 12, p => Slash(p, 1.4f, 1.65f, 3.04f, 166f, 30f, 0.46f, 0.64f, -58f)); // 絵の剣先3点を通る、斜めに傾けた楕円。体の後ろへは回らない
            Thud(g1, 16, 2.6f, 0.5f);
            g1.Sway(0, 0f).Sway(4, 0.8f, -0.05f).Sway(11, 1.6f, -0.12f).Sway(13, -1f, 0.05f).Sway(17, -0.6f, 0.06f).Sway(21, 0f, 0f).Sway(38, 0f); // 止めの傾きは、低い剣先が床に入らない範囲

            // 2段目。1段目で前に止めた剣を後ろへ引きながら背中を見せて低く溜め、踏み込みながら前下から斬り上げ、振り抜かずに体の前の高い所で止める。止めた剣は前へ倒しながら手元へ引き戻す（技名は絵の対応表に合わせて元のまま）
            var g2 = Mid("中・踏み込み薙ぎ", 40, 27, 19);
            g2.Hits.Add(H(12, 14, 1.5f, 1.5f, 3.0f, 2.8f, 7, 4.5f, 0f, 30, 5, 0.06f, 0, 65f));
            g2.Impulses.Add(I(1, 9, vx: 0.4f));
            g2.Impulses.Add(I(10, 14, vx: 6f));   // 低く踏み込んでから伸び上がる
            g2.Impulses.Add(I(15, 18, vx: 1f));
            Fx(g2, 11, p => Slash(p, 2.15f, 2.13f, 2.19f, -210f, -46f, 0.46f, 0.70f, 122f)); // 低い剣先から止めた剣先までを通る、1段目と同じ傾きの楕円。敵の高さで当たる範囲の近くまで前へ出る。体の後ろへは回らない
            g2.Sway(0, 0f).Sway(9, -1.2f, 0.06f).Sway(11, 0f, 0f).Sway(14, 1f, -0.05f).Sway(18, 0.8f, -0.05f).Sway(23, 0f, 0f).Sway(40, 0f); // 斬り上げの出だしは剣先が低いので、床に入らないよう傾けない

            // 3段目。2段目で前に止めた剣を頭上から後ろへ担ぎ直し、体の手前の低い所を通して前へ斬り上げ、背中を見せて頭の後ろへ担ぐ。剣は手前の下から奥の上へ、体のまわりを回る。続けないときは頭上から前へ倒しながら手元へ引き戻す（技名は絵の対応表に合わせて元のまま）
            var g3 = Mid("中・旋回斬り上げ", 44, 31, 23);
            g3.Hits.Add(H(16, 19, 1.7f, 1.7f, 3.4f, 3.4f, 15, 4.5f, 15f, 40, 6, 0.10f, 0, 65f)); // 旧3回分の威力を1回にまとめる。4段目が溜めてから届くまで落ちない高さへ浮かせる
            g3.Impulses.Add(I(1, 12, vx: 0f));
            g3.Impulses.Add(I(13, 18, vx: 5f));
            g3.Impulses.Add(I(19, 22, vx: 1f));
            g3.Impulses.Add(I(27, 44, vx: 0f));
            Fx(g3, 15, p => Slash(p, 1.01f, 2.02f, 3.64f, 84f, 272f, 0.42f, 0.55f, 170f, 21f)); // 手前の低い所から前を回って奥の上へ抜ける、つぶれた輪。絵の剣先を通り、当たる範囲の近くまで前へ出る
            g3.Sway(0, 0f).Sway(11, -1.2f, 0.06f).Sway(14, 0f, 0f).Sway(18, 1f, -0.05f).Sway(22, 1.4f, -0.05f).Sway(30, 0f, 0f).Sway(44, 0f); // 剣先が床の近くを通るコマは、床に入らないよう傾けない

            // 4段目（締め）。担いだ剣を背中を見せたまま体の奥へ沈め、深く溜めてから、踏み込んで奥の下から前へ出し、胴を前へ投げ出しながら手前の上へ振り抜いて、そこでぴたりと止める（剣だけを手首で回さない）。止めた剣は腕ごと後ろへ下ろし、体の手前の低い所を通して構えへ戻す（技名は元のまま）
            var g4 = Mid("中・跳び縦回転（締め）", 58, 42, 36);
            g4.JumpCancelFrom = 999;
            g4.Hits.Add(H(19, 23, 1.8f, 1.9f, 3.7f, 3.8f, 19, 6f, 12f, 40, 10, 0.2f, 0, 65f)); // 旧2回分の威力を1回にまとめ、高く打ち上げて締める
            g4.Impulses.Add(I(1, 16, vx: 0f));
            g4.Impulses.Add(I(17, 23, vx: 6f));   // 伸び上がりながら踏み込む
            g4.Impulses.Add(I(24, 28, vx: 1f));
            g4.Impulses.Add(I(29, 58, vx: 0f));
            Fx(g4, 18, p => Slash(p, 1.95f, 2.2f, 3.42f, 109f, 380f, 0.5f, 0.45f, 155f, 26f)); // 奥の低い所から前を回って手前の上へ抜ける、つぶれた輪。3段目と反対に傾く
            Thud(g4, 24, 0.8f, 0.8f);
            g4.Sway(0, 0f).Sway(5, -1f, 0.05f).Sway(15, -1.6f, 0.08f).Sway(17, -0.2f, 0.02f).Sway(20, 1.2f, -0.05f).Sway(22, 1.2f, -0.055f).Sway(23, 1f, -0.012f)
                .Sway(24, 0f, 0.067f).Sway(25, 0f, 0.05f).Sway(26, 0f, 0.033f).Sway(27, 0f, 0.017f).Sway(28, 0f, 0f).Sway(58, 0f); // 24F で体・足・剣を同時に止める（踏み込みの余りで体が進む分だけ絵を戻し、足が滑らないようにする）

            var launcher = new MockMove { Name = "中・打ち上げ", Total = 36, ComboFrom = 10, ComboTo = 36, DashCancelFrom = 12, JumpCancelFrom = 10, SkillCancelFrom = 10 };
            launcher.Hits.Add(H(5, 8, 1.0f, 1.6f, 1.8f, 2.8f, 8, 1.5f, 18f, 30, 6, 0.1f, 0, 75f));
            Thud(launcher, 14, 1.9f, 1.2f);
            launcher.Impulses.Add(I(1, 4, vx: 1.5f));
            launcher.Impulses.Add(I(5, 36, vx: 0f));

            MockMove Air(string name, int total, int comboFrom) => new MockMove
            {
                Name = name, Total = total, Air = true, GravityScale = 0.35f,
                ComboFrom = comboFrom, ComboTo = total, DashCancelFrom = 7, JumpCancelFrom = 7, SkillCancelFrom = 6
            };

            var a1 = Air("空中中・横振り", 15, 6);
            a1.Hits.Add(H(3, 5, 1.4f, 1.0f, 2.6f, 1.8f, 5, 1.5f, 6f, 24, 4, 0.04f, 0, -25f));
            a1.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));

            var a2 = Air("空中中・振り上げ", 15, 7);
            a2.Hits.Add(H(4, 6, 1.3f, 1.3f, 2.6f, 2.2f, 5, 1.5f, 6.5f, 24, 4, 0.04f, 0, 30f));
            a2.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));

            // 縦回転：剣を体の前で一回転させて2回当てる
            var a3 = Air("空中中・縦回転（締め）", 24, 15);
            a3.Hits.Add(H(4, 6, 1.4f, 1.1f, 2.6f, 2.0f, 5, 1f, 6f, 24, 4, 0.04f, 0, -30f));
            a3.Hits.Add(H(12, 14, 1.4f, 0.9f, 2.6f, 2.0f, 10, 7f, 5f, 35, 8, 0.18f, 1, -40f));
            a3.Impulses.Add(I(1, 1, vx: 0f, vy: 3f, vyIsMin: true));
            a3.JumpCancelFrom = 14;
            a3.DashCancelFrom = 14;

            var plungeLand = new MockMove { Name = "落下突き・着地", Total = 18, DashCancelFrom = 9, SkillCancelFrom = 9 };
            plungeLand.Hits.Add(H(1, 3, 0f, 0.5f, 3.6f, 1.0f, 8, 4f, 9f, 30, 7, 0.2f, 0, 0f));
            plungeLand.Impulses.Add(I(1, 18, vx: 0f));
            Thud(plungeLand, 1, 0.3f, 0.8f);

            var plunge = new MockMove { Name = "空中中・落下突き", Total = 90, Air = true, GravityScale = 0f, LandMove = plungeLand };
            plunge.Hits.Add(H(4, 90, 0.1f, 0.0f, 1.0f, 1.8f, 6, 1f, -20f, 20, 4, 0.05f, 0, -90f));
            plunge.Impulses.Add(I(1, 3, vx: 0f, vy: 4f));
            plunge.Impulses.Add(I(4, 90, vx: 2f, vy: -26f));

            // =========================================================
            // 強：大剣の本領。溜めてから振り下ろす
            // =========================================================
            var h1 = new MockMove { Name = "強・大上段", Total = 50, ChargeUntil = 13, ComboFrom = 26, ComboTo = 42, DashCancelFrom = 26, SkillCancelFrom = 22, JumpCancelFrom = 26 };
            h1.Impulses.Add(I(1, 4, vx: -2f));
            h1.Impulses.Add(I(5, 13, vx: 0f));
            h1.Impulses.Add(I(14, 15, vx: 10f));
            h1.Impulses.Add(I(16, 50, vx: 0f));
            h1.Hits.Add(H(15, 17, 1.5f, 1.1f, 2.8f, 2.4f, 22, 5f, 3f, 45, 13, 0.35f, 0, -60f, zoom: 0.6f));
            h1.Hits.Add(H(18, 24, 3.0f, 0.6f, 3.2f, 1.3f, 8, 2f, 12f, 40, 5, 0.1f, 1, 90f));     // 振り下ろした先の床ぎわへ伸びる判定
            Thud(h1, 17, 2.6f, 1.4f);

            // 低く溜めて前で一閃、背中を回して二閃目で周囲をまとめて斬る
            var h2 = new MockMove { Name = "強・旋風斬り（締め）", Total = 58, ChargeUntil = 12, DashCancelFrom = 32, SkillCancelFrom = 30 };
            h2.Impulses.Add(I(1, 12, vx: 0f));
            h2.Impulses.Add(I(13, 14, vx: 8f));
            h2.Impulses.Add(I(15, 58, vx: 0f));
            h2.Hits.Add(H(13, 15, 1.4f, 1.0f, 2.8f, 1.6f, 14, 2f, 4f, 45, 10, 0.25f, 0, 0f, zoom: 0.4f));
            h2.Hits.Add(H(19, 22, 0f, 1.2f, 6.0f, 2.6f, 24, 6f, 15f, 55, 16, 0.5f, 1, 0f, zoom: 0.9f));
            Thud(h2, 44, 2.0f, 0.7f);

            // 下＋強：斬り上げながら相手ごと昇り、頂点から剣ごと落ちる一連の動作
            var hRise = new MockMove { Name = "下強・昇り斬り", Total = 34, GravityScale = 0.8f, ChargeUntil = 9 };
            hRise.Impulses.Add(I(1, 9, vx: 0f));
            hRise.Impulses.Add(I(10, 10, vx: 1f, vy: 18f));
            hRise.Hits.Add(H(10, 13, 0.9f, 1.6f, 1.8f, 3.2f, 18, 1f, 18f, 40, 10, 0.3f, 0, 80f, zoom: 0.5f));

            var heavyShock = new MockMove { Name = "兜割り・着地", Total = 28, DashCancelFrom = 16, SkillCancelFrom = 14 };
            heavyShock.Impulses.Add(I(1, 28, vx: 0f));
            heavyShock.Hits.Add(H(1, 3, 0f, 0.6f, 5.0f, 1.4f, 18, 5f, 12f, 40, 12, 0.45f, 0, 0f, zoom: 0.7f));
            Thud(heavyShock, 1, 1.0f, 1.5f);

            var hAir = new MockMove { Name = "兜割り・落下", Total = 90, Air = true, GravityScale = 0f, ChargeUntil = 8, LandMove = heavyShock };
            hAir.Impulses.Add(I(1, 8, vx: 0f, vy: 0f));
            hAir.Impulses.Add(I(9, 90, vx: 1f, vy: -30f));
            hAir.Hits.Add(H(9, 90, 0.9f, 0.3f, 1.8f, 1.8f, 12, 1f, -24f, 30, 8, 0.2f, 0, -90f, zoom: 0.3f));
            hRise.FollowUp = hAir;

            var aH = new MockMove { Name = "空中強・断ち斬り", Total = 34, Air = true, GravityScale = 0.15f, ChargeUntil = 8, ComboFrom = 16, ComboTo = 34, DashCancelFrom = 20, SkillCancelFrom = 18, JumpCancelFrom = 18 };
            aH.Impulses.Add(I(1, 8, vx: 0f, vy: 0f));
            aH.Impulses.Add(I(9, 10, vx: 6f));
            aH.Hits.Add(H(9, 11, 1.4f, 1.0f, 2.8f, 2.6f, 20, 8f, -8f, 40, 13, 0.35f, 0, -30f, zoom: 0.6f));

            // ---- スキル：大地割り（剣を地面に突き立て、周囲一帯に当てる） ----
            var skill = new MockMove { Name = "スキル・大地割り", Total = 44, GravityScale = 0f, ChargeUntil = 10, DashCancelFrom = 26 };
            skill.Impulses.Add(I(1, 44, vx: 0f, vy: 0f));
            skill.Hits.Add(H(12, 14, 0f, 1.0f, 7.0f, 2.4f, 22, 4f, 15f, 50, 14, 0.45f, 0, 0f, zoom: 0.6f));
            Thud(skill, 12, 0.5f, 1.5f);
            set.Skill = skill;
            set.Super = MockSuper.CreateMove();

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

            // ---- 絵に合わせた桜色の斬撃（絵の剣先を通る、傾けた楕円） ----
            foreach (var m in new[] { l1, l2, l3, al1, al2, a1, a2, a3, launcher, h1, h2, hRise, hAir, heavyShock, aH, plunge, plungeLand, skill })
                m.ArcFx = true;
            Fx(l1, 4, p => Slash(p, -0.08f, 1.87f, 2.99f, -110f, 112f, 0.36f, life: 11f));
            Fx(l2, 4, p => Slash(p, 0.19f, 2.25f, 2.76f, 143f, -59f, 0.36f, life: 11f));
            Fx(l3, 4, p => Slash(p, 1.2f, 1.52f, 2.4f, 168f, 4f, 0.3f, flat: 0.14f, life: 12f));
            Fx(al1, 4, p => Slash(p, 1f, 1.7f, 2.3f, 168f, 4f, 0.28f, flat: 0.14f, life: 11f));
            Fx(al2, 4, p => Slash(p, -0.14f, 1.47f, 3.27f, 97f, -44f, 0.34f, life: 11f));
            Fx(a1, 5, p => Slash(p, 0.61f, 1.92f, 3.21f, -20f, -217f, 0.42f, 0.56f, 145f, 13f));
            Fx(a2, 5, p => Slash(p, 0.17f, 1.59f, 3.51f, 112f, 325f, 0.42f, 0.74f, 130f, 13f));
            Fx(a3, 6, p => Slash(p, 0.76f, 1.86f, 3.07f, 22f, -171f, 0.42f, 0.74f, 95f, 11f));
            Fx(a3, 14, p => Slash(p, 0.61f, 1.72f, 3.10f, 40f, -160f, 0.5f, 0.74f, 90f, 16f));
            Fx(aH, 7, p => Slash(p, 0.42f, 1.76f, 3.63f, 13f, -214f, 0.55f, 0.56f, 135f, 18f));
            Fx(hAir, 9, p => Slash(p, 0.06f, 1.17f, 3.31f, 5f, -183f, 0.5f, 0.74f, 120f, 14f));
            Fx(hRise, 9, p => Slash(p, 0.86f, 2.47f, 2.90f, -168f, -15f, 0.55f, 0.56f, 125f, 18f));
            Fx(launcher, 6, p => Slash(p, 0.81f, 2.44f, 2.85f, 156f, 360f, 0.46f, 0.68f, 130f, 15f));
            Fx(h1, 7, p => Slash(p, 1.65f, 2.30f, 2.68f, -16f, -183f, 0.6f, 0.56f, 125f, 22f));
            Fx(h2, 8, p => Slash(p, 1.02f, 2.45f, 3.05f, 89f, 239f, 0.5f, 0.68f, 145f, 16f));
            Fx(h2, 15, p => Slash(p, 0.82f, 2.05f, 2.98f, 84f, 334f, 0.6f, 0.68f, 165f, 24f));
            Fx(skill, 10, p => Slash(p, 1.56f, 2.30f, 2.68f, -18f, -191f, 0.5f, 0.56f, 125f, 18f));

            GrowReach(set);
            return set;
        }
    }
}
