using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    public enum AttackButton { Light, Medium, Heavy }
    public enum AttackDir { Neutral, Up, Down }

    /// <summary>攻撃判定1つ分。座標は右向き・足元中心が基準。フレームは1始まりで両端を含む。</summary>
    public sealed class HitWindow
    {
        public int Start, End;
        public Vector2 Offset, Size;
        public int Damage;
        /// <summary>相手に与える速度。x は向きで反転。y が正なら打ち上げ、負なら叩きつけ。</summary>
        public Vector2 Knockback;
        public int Hitstun;
        public int Hitstop;
        public float Shake;
        /// <summary>ヒット時にカメラを寄せる量（強攻撃の重さ用）。</summary>
        public float Zoom;
        /// <summary>同じグループは1つの技で1回だけ当たる。</summary>
        public int Group;
        /// <summary>斬撃エフェクトの角度（度）。</summary>
        public float SlashAngle;
    }

    /// <summary>指定フレームの間、自分の速度を上書きする。x は向きで反転。</summary>
    public sealed class Impulse
    {
        public int Start, End;
        public float? Vx, Vy;
        /// <summary>true なら Vy は上書きではなく「最低でもこの値」。上昇中の勢いを殺さない。</summary>
        public bool VyIsMin;
    }

    public sealed class MockMove
    {
        public string Name;
        public int Total;
        public int ReturnTotal;               // 出し切ったあと、剣を引き戻して待機の姿勢に戻る絵を見せるフレーム数（0 = なし。操作はいつでも割り込める）
        string returnName;
        /// <summary>戻りの絵を並べた区間の名前（frames.json の move）。</summary>
        public string ReturnName => returnName ??= Name + "・戻り";
        public bool Air;                      // 空中技（着地で終了）
        public float GravityScale = 1f;
        public readonly List<HitWindow> Hits = new List<HitWindow>();
        public readonly List<Impulse> Impulses = new List<Impulse>();

        public int ComboFrom = 999, ComboTo = -1;   // 次の攻撃への受付フレーム
        public int DashCancelFrom = 999;
        public int JumpCancelFrom = 999;            // ヒット時のみ
        public int SkillCancelFrom = 999;
        public int LandCheckFrom = 999;             // 地上技が浮いた後、このフレーム以降の着地で終了
        public MockMove LandMove;                   // 着地時に移行する技（急降下など）
        public MockMove FollowUp;                   // 最後まで出し切ったら自動で移行する技（一連の動作）
        public int ChargeUntil;                     // このフレームまで「溜め」の見た目にする
        public Color SlashColor = new Color(0.75f, 0.95f, 1f, 0.95f);
        public float SlashWidth = 1f;
        public bool Sakura;                         // 桜色の大剣を持つ新しい絵の技（斬撃とヒットの光を桜色にする）
        public bool ArcFx;                          // 三日月の斬撃を出す技（刃の残像は並べない）               // 斬撃エフェクトの太さの倍率
        public PoseClip Anim;                        // 体の動き（パーツで描くキャラ用）
        readonly List<Vector3> sway = new List<Vector3>(); // x=フレーム, y=傾き（+で後ろへ反る）, z=前後のずれ
        /// <summary>一枚絵の体をコマの間もなめらかに揺らす。止めの間も動き続けるので、静止画に見えない。</summary>
        public MockMove Sway(float frame, float tilt, float x = 0f) { sway.Add(new Vector3(frame, tilt, x)); return this; }
        public Vector2 SwayAt(float frame)
        {
            if (sway.Count == 0) return Vector2.zero;
            int i = 0;
            while (i + 1 < sway.Count && sway[i + 1].x <= frame) i++;
            if (i + 1 >= sway.Count) return new Vector2(sway[i].y, sway[i].z);
            float t = Mathf.SmoothStep(0f, 1f, (frame - sway[i].x) / (sway[i + 1].x - sway[i].x));
            return Vector2.Lerp(new Vector2(sway[i].y, sway[i].z), new Vector2(sway[i + 1].y, sway[i + 1].z), t);
        }
        public readonly List<MoveEvent> Events = new List<MoveEvent>(); // 特定フレームで出す演出
    }

    /// <summary>技の特定フレームで起こすこと（氷柱を出すなど）。</summary>
    public sealed class MoveEvent
    {
        public int Frame;
        public System.Action<MockPlayer> Fx;
    }

    /// <summary>刀のスピード型・仮キャラの技とコンボグラフ（弱・中・強の3ボタン）。</summary>
    public sealed partial class MockMoveSet
    {
        // コンボグラフの起点（実際には出ない、状態を表すだけの技）
        public readonly MockMove GroundIdle = new MockMove { Name = "(地上)" };
        public readonly MockMove AirIdle = new MockMove { Name = "(空中)" };
        public readonly MockMove GroundDash = new MockMove { Name = "(地上ダッシュ)" };
        public readonly MockMove AirDash = new MockMove { Name = "(空中ダッシュ)" };
        public MockMove Skill;
        public MockMove Super; // コマンド（↓↘→↓↘→＋攻撃）で出す必殺技。演出は MockSuper

        readonly Dictionary<MockMove, Dictionary<(AttackButton, AttackDir), MockMove>> edges =
            new Dictionary<MockMove, Dictionary<(AttackButton, AttackDir), MockMove>>();

        public void Link(MockMove from, AttackButton button, AttackDir dir, MockMove to)
        {
            if (!edges.TryGetValue(from, out var map)) edges[from] = map = new Dictionary<(AttackButton, AttackDir), MockMove>();
            map[(button, dir)] = to;
        }

        void Link(MockMove from, AttackButton button, MockMove to) => Link(from, button, AttackDir.Neutral, to);

        /// <summary>コンボの次の技。方向付きの派生がなければ方向なしの派生にフォールバック。</summary>
        public MockMove Next(MockMove from, AttackButton button, AttackDir dir)
        {
            if (from == null || !edges.TryGetValue(from, out var map)) return null;
            if (map.TryGetValue((button, dir), out var to)) return to;
            if (dir != AttackDir.Neutral && map.TryGetValue((button, AttackDir.Neutral), out to)) return to;
            return null;
        }

        static HitWindow H(int s, int e, float ox, float oy, float w, float h, int dmg,
            float kx, float ky, int stun, int stop, float shake, int group, float angle, float zoom = 0f) =>
            new HitWindow
            {
                Start = s, End = e, Offset = new Vector2(ox, oy), Size = new Vector2(w, h), Damage = dmg,
                Knockback = new Vector2(kx, ky), Hitstun = stun, Hitstop = stop, Shake = shake,
                Group = group, SlashAngle = angle, Zoom = zoom
            };

        static Impulse I(int s, int e, float? vx = null, float? vy = null, bool vyIsMin = false) =>
            new Impulse { Start = s, End = e, Vx = vx, Vy = vy, VyIsMin = vyIsMin };

        public static MockMoveSet CreateKatana()
        {
            var set = new MockMoveSet();
            const AttackButton L = AttackButton.Light, M = AttackButton.Medium, Hv = AttackButton.Heavy;

            // =========================================================
            // 弱：発生2F・硬直ほぼなし。連打で小さく削り続ける
            // =========================================================
            var l1 = new MockMove { Name = "弱・小突き", Total = 9, ComboFrom = 3, ComboTo = 9, DashCancelFrom = 4, SkillCancelFrom = 3, JumpCancelFrom = 4, SlashWidth = 0.5f, SlashColor = new Color(0.85f, 1f, 0.9f, 0.85f) };
            l1.Hits.Add(H(2, 3, 0.8f, 1.1f, 1.3f, 0.7f, 2, 0.8f, 0f, 12, 2, 0.01f, 0, 5f));
            l1.Impulses.Add(I(1, 2, vx: 2f));

            var l2 = new MockMove { Name = "弱・小斬り", Total = 9, ComboFrom = 3, ComboTo = 9, DashCancelFrom = 4, SkillCancelFrom = 3, JumpCancelFrom = 4, SlashWidth = 0.5f, SlashColor = l1.SlashColor };
            l2.Hits.Add(H(2, 3, 0.8f, 1.0f, 1.3f, 0.8f, 2, 0.8f, 0f, 12, 2, 0.01f, 0, -15f));
            l2.Impulses.Add(I(1, 2, vx: 2f));

            MockMove AirLight(string name, float angle)
            {
                var m = new MockMove { Name = name, Total = 10, Air = true, GravityScale = 0.25f, ComboFrom = 3, ComboTo = 10, DashCancelFrom = 4, SkillCancelFrom = 3, JumpCancelFrom = 4, SlashWidth = 0.5f, SlashColor = l1.SlashColor };
                m.Hits.Add(H(2, 3, 0.8f, 0.9f, 1.3f, 1.0f, 2, 0.6f, 4f, 16, 2, 0.01f, 0, angle));
                m.Impulses.Add(I(1, 1, vx: 0.5f, vy: 1.2f, vyIsMin: true)); // 連打中は少し浮いていられる
                return m;
            }
            var al1 = AirLight("空中弱・小突き", 5f);
            var al2 = AirLight("空中弱・小斬り", -15f);

            // =========================================================
            // 中：これまでの通常攻撃（地上5段、切り上げ、空中4段、急降下）
            // =========================================================
            var g1 = new MockMove { Name = "中・斬り1", Total = 15, ComboFrom = 5, ComboTo = 15, DashCancelFrom = 6, SkillCancelFrom = 5, JumpCancelFrom = 7 };
            g1.Hits.Add(H(4, 5, 0.9f, 1.0f, 1.6f, 1.0f, 6, 2.5f, 0f, 18, 4, 0.04f, 0, -20f));
            g1.Impulses.Add(I(1, 3, vx: 4f));

            var g2 = new MockMove { Name = "中・斬り2", Total = 15, ComboFrom = 5, ComboTo = 15, DashCancelFrom = 6, SkillCancelFrom = 5, JumpCancelFrom = 7 };
            g2.Hits.Add(H(4, 5, 0.9f, 1.1f, 1.6f, 1.0f, 6, 2.5f, 0f, 18, 4, 0.04f, 0, 20f));
            g2.Impulses.Add(I(1, 3, vx: 4f));

            var g3 = new MockMove { Name = "中・二連斬り", Total = 18, ComboFrom = 9, ComboTo = 18, DashCancelFrom = 9, SkillCancelFrom = 8, JumpCancelFrom = 9 };
            g3.Hits.Add(H(3, 4, 0.9f, 1.0f, 1.7f, 1.0f, 4, 1.5f, 0f, 18, 3, 0.03f, 0, -10f));
            g3.Hits.Add(H(7, 8, 0.9f, 1.0f, 1.7f, 1.0f, 4, 2.5f, 0f, 18, 4, 0.04f, 1, 10f));
            g3.Impulses.Add(I(1, 6, vx: 5f));

            var g4 = new MockMove { Name = "中・突き", Total = 18, ComboFrom = 8, ComboTo = 18, DashCancelFrom = 8, SkillCancelFrom = 7, JumpCancelFrom = 8 };
            g4.Hits.Add(H(5, 7, 1.3f, 1.0f, 2.4f, 0.6f, 7, 4f, 0f, 20, 5, 0.06f, 0, 0f));
            g4.Impulses.Add(I(1, 5, vx: 10f));

            var g5 = new MockMove { Name = "中・袈裟斬り（締め）", Total = 30, ComboFrom = 9, ComboTo = 20, DashCancelFrom = 12, SkillCancelFrom = 9 };
            g5.Hits.Add(H(6, 8, 1.0f, 1.1f, 2.2f, 1.8f, 12, 9f, 4f, 40, 10, 0.25f, 0, -35f));
            g5.Impulses.Add(I(1, 4, vx: 6f));
            g5.Impulses.Add(I(5, 8, vx: 0f));

            var launcher = new MockMove { Name = "中・切り上げ", Total = 24, GravityScale = 0.8f, ComboFrom = 10, ComboTo = 24, DashCancelFrom = 10, JumpCancelFrom = 8, SkillCancelFrom = 10, LandCheckFrom = 8 };
            launcher.Hits.Add(H(4, 7, 0.7f, 1.4f, 1.4f, 2.4f, 8, 1.5f, 18f, 30, 6, 0.1f, 0, 75f));
            launcher.Impulses.Add(I(1, 4, vx: 0f));
            launcher.Impulses.Add(I(5, 5, vx: 1f, vy: 17f));

            MockMove Air(string name, int total, int comboFrom) => new MockMove
            {
                Name = name, Total = total, Air = true, GravityScale = 0.35f,
                ComboFrom = comboFrom, ComboTo = total, DashCancelFrom = 6, JumpCancelFrom = 6, SkillCancelFrom = 5
            };

            var a1 = Air("空中中・斬り1", 14, 5);
            a1.Hits.Add(H(3, 5, 0.8f, 0.9f, 1.5f, 1.2f, 5, 1.5f, 6f, 24, 4, 0.04f, 0, -25f));
            a1.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));

            var a2 = Air("空中中・斬り2", 14, 5);
            a2.Hits.Add(H(3, 5, 0.8f, 0.9f, 1.5f, 1.2f, 5, 1.5f, 6f, 24, 4, 0.04f, 0, 25f));
            a2.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));

            var a3 = Air("空中中・二連", 18, 9);
            a3.Hits.Add(H(3, 4, 0.8f, 0.9f, 1.6f, 1.3f, 4, 1f, 6f, 24, 3, 0.03f, 0, -15f));
            a3.Hits.Add(H(7, 8, 0.8f, 0.9f, 1.6f, 1.3f, 4, 1.5f, 6.5f, 24, 4, 0.04f, 1, 15f));
            a3.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));

            var a4 = Air("空中中・回転斬り（締め）", 22, 10);
            a4.Hits.Add(H(5, 8, 0.9f, 0.8f, 2.0f, 1.8f, 10, 7f, 5f, 35, 8, 0.18f, 0, -40f));
            a4.Impulses.Add(I(1, 1, vx: 0f, vy: 3f, vyIsMin: true));
            a4.JumpCancelFrom = 10;
            a4.DashCancelFrom = 10;

            var shock = new MockMove { Name = "着地衝撃", Total = 16, DashCancelFrom = 8, SkillCancelFrom = 8 };
            shock.Hits.Add(H(1, 2, 0f, 0.4f, 3.2f, 0.8f, 8, 4f, 9f, 30, 7, 0.2f, 0, 0f));
            shock.Impulses.Add(I(1, 16, vx: 0f));

            var plunge = new MockMove { Name = "急降下斬り", Total = 90, Air = true, GravityScale = 0f, LandMove = shock };
            plunge.Hits.Add(H(4, 90, 0.3f, 0.0f, 1.2f, 1.2f, 6, 1f, -20f, 20, 4, 0.05f, 0, -90f));
            plunge.Impulses.Add(I(1, 3, vx: 0f, vy: 4f));
            plunge.Impulses.Add(I(4, 90, vx: 2f, vy: -26f));

            // =========================================================
            // 強：溜めてから振る。ヒットストップ・揺れ・カメラの寄りで一撃ごとに重さを出す
            // =========================================================
            var heavyColor = new Color(1f, 0.55f, 0.25f, 0.95f);

            var h1 = new MockMove { Name = "強・横薙ぎ", Total = 38, ChargeUntil = 11, ComboFrom = 22, ComboTo = 38, DashCancelFrom = 24, SkillCancelFrom = 20, JumpCancelFrom = 24, SlashColor = heavyColor, SlashWidth = 2.2f };
            h1.Impulses.Add(I(1, 4, vx: -2f));    // 振りかぶりで少し下がる
            h1.Impulses.Add(I(5, 11, vx: 0f));
            h1.Impulses.Add(I(12, 13, vx: 12f));  // 踏み込み
            h1.Impulses.Add(I(14, 38, vx: 0f));
            h1.Hits.Add(H(12, 14, 1.2f, 1.1f, 2.6f, 1.8f, 22, 6f, 3f, 45, 13, 0.35f, 0, -10f, zoom: 0.6f));

            var h2 = new MockMove { Name = "強・唐竹割り（締め）", Total = 44, ChargeUntil = 13, DashCancelFrom = 28, SkillCancelFrom = 26, SlashColor = heavyColor, SlashWidth = 2.6f };
            h2.Impulses.Add(I(1, 11, vx: 0f));
            h2.Impulses.Add(I(12, 15, vx: 14f));  // 大きく踏み込んで振り下ろす
            h2.Impulses.Add(I(16, 44, vx: 0f));
            h2.Hits.Add(H(14, 16, 1.3f, 1.2f, 2.2f, 2.4f, 30, 4f, -22f, 50, 16, 0.5f, 0, -80f, zoom: 0.9f));

            // 下＋強：昇り斬りで相手ごと跳び上がり、頂点で溜めてそのまま兜割りで叩き落とす一連の動作
            var hRise = new MockMove { Name = "下強・昇り斬り", Total = 34, GravityScale = 0.8f, ChargeUntil = 9, SlashColor = heavyColor, SlashWidth = 2.2f };
            hRise.Impulses.Add(I(1, 9, vx: 0f));
            hRise.Impulses.Add(I(10, 10, vx: 1f, vy: 18f));   // 相手と同じ勢いで跳ぶので、頂点まで一緒に上がる
            hRise.Hits.Add(H(10, 13, 0.8f, 1.6f, 1.6f, 3.0f, 18, 1f, 18f, 40, 10, 0.3f, 0, 80f, zoom: 0.5f));

            var heavyShock = new MockMove { Name = "兜割り・着地", Total = 26, DashCancelFrom = 16, SkillCancelFrom = 14, SlashColor = heavyColor, SlashWidth = 2.6f };
            heavyShock.Impulses.Add(I(1, 26, vx: 0f));
            heavyShock.Hits.Add(H(1, 3, 0f, 0.5f, 4.2f, 1.0f, 18, 5f, 12f, 40, 12, 0.45f, 0, 0f, zoom: 0.7f));

            var aH = new MockMove { Name = "空中強・断ち", Total = 34, Air = true, GravityScale = 0.15f, ChargeUntil = 8, ComboFrom = 16, ComboTo = 34, DashCancelFrom = 20, SkillCancelFrom = 18, JumpCancelFrom = 18, SlashColor = heavyColor, SlashWidth = 2.4f };
            aH.Impulses.Add(I(1, 8, vx: 0f, vy: 0f));    // 空中で止まって溜める
            aH.Impulses.Add(I(9, 10, vx: 6f));
            aH.Hits.Add(H(9, 11, 1.1f, 1.3f, 2.8f, 3.2f, 20, 8f, -8f, 40, 13, 0.35f, 0, -30f, zoom: 0.6f));

            var hAir = new MockMove { Name = "兜割り", Total = 90, Air = true, GravityScale = 0f, ChargeUntil = 8, LandMove = heavyShock, SlashColor = heavyColor, SlashWidth = 2.2f };
            hAir.Impulses.Add(I(1, 8, vx: 0f, vy: 0f));   // 空中で一瞬止まって溜める
            hAir.Impulses.Add(I(9, 90, vx: 1f, vy: -30f));
            hAir.Hits.Add(H(9, 90, 0.4f, 0.2f, 1.6f, 1.6f, 12, 1f, -24f, 30, 8, 0.2f, 0, -90f, zoom: 0.3f));
            hRise.FollowUp = hAir;   // 昇り斬りが終わったら自動で兜割りへ

            // ---- スキル：居合（前方へ一瞬で抜け、遅れて斬撃が走る） ----
            var skill = new MockMove { Name = "居合・閃", Total = 36, GravityScale = 0f, DashCancelFrom = 18, SlashColor = new Color(1f, 0.9f, 0.4f, 0.95f), SlashWidth = 1.5f };
            skill.Impulses.Add(I(1, 6, vx: 0f, vy: 0f));
            skill.Impulses.Add(I(7, 9, vx: 90f, vy: 0f));
            skill.Impulses.Add(I(10, 36, vx: 0f, vy: 0f));
            skill.Hits.Add(H(10, 11, -2.2f, 1.0f, 5.0f, 1.6f, 25, 3f, 6f, 45, 14, 0.35f, 0, 0f, zoom: 0.5f));
            set.Skill = skill;

            // =========================================================
            // コンボグラフ
            // =========================================================
            // 起点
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
            set.Link(set.GroundDash, M, g4);      // ダッシュ中の中は突きから
            set.Link(set.GroundDash, Hv, h1);
            set.Link(set.AirDash, L, al1);
            set.Link(set.AirDash, M, a1);
            set.Link(set.AirDash, Hv, aH);
            set.Link(set.AirDash, Hv, AttackDir.Down, hAir);

            // 弱：連打でループ。中・強へはいつでもつなげる（弱 → 中 → 強）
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

            // 中：これまでのコンボ
            set.Link(g1, M, g2);
            set.Link(g2, M, g3);
            set.Link(g3, M, g4);
            set.Link(g4, M, g5);
            foreach (var g in new[] { g1, g2, g3, g4 }) set.Link(g, M, AttackDir.Up, launcher);
            set.Link(launcher, M, a1);
            set.Link(a1, M, a2);
            set.Link(a2, M, a3);
            set.Link(a3, M, a4);
            foreach (var a in new[] { a1, a2, a3, a4, launcher }) set.Link(a, M, AttackDir.Down, plunge);

            // 中 → 強（中の途中や締めから重い一撃へ）
            foreach (var g in new[] { g1, g2, g3, g4, g5 })
            {
                set.Link(g, Hv, h1);
                set.Link(g, Hv, AttackDir.Down, hRise);
            }
            foreach (var a in new[] { a1, a2, a3, a4 })
            {
                set.Link(a, Hv, aH);
                set.Link(a, Hv, AttackDir.Down, hAir);
            }
            set.Link(aH, Hv, AttackDir.Down, hAir);   // 空中強で叩き落としてから兜割りで追う

            // 強：2段まで。昇り斬りは当てたらジャンプキャンセルして空中で追撃する
            set.Link(h1, Hv, h2);
            set.Link(h1, Hv, AttackDir.Down, hRise);

            return set;
        }
    }
}
