using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    public enum ComboInput { Attack, UpAttack, DownAttack }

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
        public Color SlashColor = new Color(0.75f, 0.95f, 1f, 0.95f);
    }

    /// <summary>刀のスピード型・仮キャラの技とコンボグラフ。</summary>
    public sealed class MockMoveSet
    {
        public MockMove GroundAttack, GroundUp, AirAttack, AirDown, DashAttack, AirDashAttack, Skill;
        readonly Dictionary<MockMove, Dictionary<ComboInput, MockMove>> edges =
            new Dictionary<MockMove, Dictionary<ComboInput, MockMove>>();

        public void Link(MockMove from, ComboInput input, MockMove to)
        {
            if (!edges.TryGetValue(from, out var map)) edges[from] = map = new Dictionary<ComboInput, MockMove>();
            map[input] = to;
        }

        /// <summary>コンボの次の技。方向付きの派生がなければ通常の攻撃派生にフォールバック。</summary>
        public MockMove Next(MockMove from, ComboInput input)
        {
            if (!edges.TryGetValue(from, out var map)) return null;
            if (map.TryGetValue(input, out var to)) return to;
            if (input != ComboInput.Attack && map.TryGetValue(ComboInput.Attack, out to)) return to;
            return null;
        }

        static HitWindow H(int s, int e, float ox, float oy, float w, float h, int dmg,
            float kx, float ky, int stun, int stop, float shake, int group, float angle) =>
            new HitWindow
            {
                Start = s, End = e, Offset = new Vector2(ox, oy), Size = new Vector2(w, h), Damage = dmg,
                Knockback = new Vector2(kx, ky), Hitstun = stun, Hitstop = stop, Shake = shake,
                Group = group, SlashAngle = angle
            };

        static Impulse I(int s, int e, float? vx = null, float? vy = null, bool vyIsMin = false) =>
            new Impulse { Start = s, End = e, Vx = vx, Vy = vy, VyIsMin = vyIsMin };

        public static MockMoveSet CreateKatana()
        {
            var set = new MockMoveSet();

            // ---- 地上の連続技（5段） ----
            var g1 = new MockMove { Name = "斬り1", Total = 15, ComboFrom = 5, ComboTo = 15, DashCancelFrom = 6, SkillCancelFrom = 5, JumpCancelFrom = 7 };
            g1.Hits.Add(H(4, 5, 0.9f, 1.0f, 1.6f, 1.0f, 6, 2.5f, 0f, 18, 4, 0.04f, 0, -20f));
            g1.Impulses.Add(I(1, 3, vx: 4f));

            var g2 = new MockMove { Name = "斬り2", Total = 15, ComboFrom = 5, ComboTo = 15, DashCancelFrom = 6, SkillCancelFrom = 5, JumpCancelFrom = 7 };
            g2.Hits.Add(H(4, 5, 0.9f, 1.1f, 1.6f, 1.0f, 6, 2.5f, 0f, 18, 4, 0.04f, 0, 20f));
            g2.Impulses.Add(I(1, 3, vx: 4f));

            var g3 = new MockMove { Name = "二連斬り", Total = 18, ComboFrom = 9, ComboTo = 18, DashCancelFrom = 9, SkillCancelFrom = 8, JumpCancelFrom = 9 };
            g3.Hits.Add(H(3, 4, 0.9f, 1.0f, 1.7f, 1.0f, 4, 1.5f, 0f, 18, 3, 0.03f, 0, -10f));
            g3.Hits.Add(H(7, 8, 0.9f, 1.0f, 1.7f, 1.0f, 4, 2.5f, 0f, 18, 4, 0.04f, 1, 10f));
            g3.Impulses.Add(I(1, 6, vx: 5f));

            var g4 = new MockMove { Name = "突き", Total = 18, ComboFrom = 8, ComboTo = 18, DashCancelFrom = 8, SkillCancelFrom = 7, JumpCancelFrom = 8 };
            g4.Hits.Add(H(5, 7, 1.3f, 1.0f, 2.4f, 0.6f, 7, 4f, 0f, 20, 5, 0.06f, 0, 0f));
            g4.Impulses.Add(I(1, 5, vx: 10f));

            var g5 = new MockMove { Name = "袈裟斬り（締め）", Total = 30, DashCancelFrom = 12, SkillCancelFrom = 9 };
            g5.Hits.Add(H(6, 8, 1.0f, 1.1f, 2.2f, 1.8f, 12, 9f, 4f, 40, 10, 0.25f, 0, -35f));
            g5.Impulses.Add(I(1, 4, vx: 6f));
            g5.Impulses.Add(I(5, 8, vx: 0f));

            // ---- 切り上げ（相手と一緒に浮く） ----
            var launcher = new MockMove { Name = "切り上げ", Total = 24, GravityScale = 0.8f, ComboFrom = 10, ComboTo = 24, DashCancelFrom = 10, JumpCancelFrom = 8, SkillCancelFrom = 10, LandCheckFrom = 8 };
            launcher.Hits.Add(H(4, 7, 0.7f, 1.4f, 1.4f, 2.4f, 8, 1.5f, 18f, 30, 6, 0.1f, 0, 75f));
            launcher.Impulses.Add(I(1, 4, vx: 0f));
            launcher.Impulses.Add(I(5, 5, vx: 1f, vy: 17f));

            // ---- 空中の連続技（4段） ----
            MockMove Air(string name, int total, int comboFrom) => new MockMove
            {
                Name = name, Total = total, Air = true, GravityScale = 0.35f,
                ComboFrom = comboFrom, ComboTo = total, DashCancelFrom = 6, JumpCancelFrom = 6, SkillCancelFrom = 5
            };

            var a1 = Air("空中斬り1", 14, 5);
            a1.Hits.Add(H(3, 5, 0.8f, 0.9f, 1.5f, 1.2f, 5, 1.5f, 6f, 24, 4, 0.04f, 0, -25f));
            a1.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));

            var a2 = Air("空中斬り2", 14, 5);
            a2.Hits.Add(H(3, 5, 0.8f, 0.9f, 1.5f, 1.2f, 5, 1.5f, 6f, 24, 4, 0.04f, 0, 25f));
            a2.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));

            var a3 = Air("空中二連", 18, 9);
            a3.Hits.Add(H(3, 4, 0.8f, 0.9f, 1.6f, 1.3f, 4, 1f, 6f, 24, 3, 0.03f, 0, -15f));
            a3.Hits.Add(H(7, 8, 0.8f, 0.9f, 1.6f, 1.3f, 4, 1.5f, 6.5f, 24, 4, 0.04f, 1, 15f));
            a3.Impulses.Add(I(1, 1, vx: 1f, vy: 2.5f, vyIsMin: true));

            var a4 = Air("空中回転斬り（締め）", 22, 999);
            a4.Hits.Add(H(5, 8, 0.9f, 0.8f, 2.0f, 1.8f, 10, 7f, 5f, 35, 8, 0.18f, 0, -40f));
            a4.Impulses.Add(I(1, 1, vx: 0f, vy: 3f, vyIsMin: true));
            a4.JumpCancelFrom = 10;
            a4.DashCancelFrom = 10;
            a4.ComboFrom = 10;   // 攻撃の派生はないが、下+攻撃で急降下斬りへ
            a4.ComboTo = 22;

            // ---- 急降下斬り → 着地衝撃 ----
            var shock = new MockMove { Name = "着地衝撃", Total = 16, DashCancelFrom = 8, SkillCancelFrom = 8 };
            shock.Hits.Add(H(1, 2, 0f, 0.4f, 3.2f, 0.8f, 8, 4f, 9f, 30, 7, 0.2f, 0, 0f));
            shock.Impulses.Add(I(1, 16, vx: 0f));

            var plunge = new MockMove { Name = "急降下斬り", Total = 90, Air = true, GravityScale = 0f, LandMove = shock, DashCancelFrom = 999 };
            plunge.Hits.Add(H(4, 90, 0.3f, 0.0f, 1.2f, 1.2f, 6, 1f, -20f, 20, 4, 0.05f, 0, -90f));
            plunge.Impulses.Add(I(1, 3, vx: 0f, vy: 4f));
            plunge.Impulses.Add(I(4, 90, vx: 2f, vy: -26f));

            // ---- スキル：居合（前方へ一瞬で抜け、遅れて斬撃が走る） ----
            var skill = new MockMove { Name = "居合・閃", Total = 36, GravityScale = 0f, DashCancelFrom = 18, SlashColor = new Color(1f, 0.9f, 0.4f, 0.95f) };
            skill.Impulses.Add(I(1, 6, vx: 0f, vy: 0f));
            skill.Impulses.Add(I(7, 9, vx: 90f, vy: 0f));
            skill.Impulses.Add(I(10, 36, vx: 0f, vy: 0f));
            skill.Hits.Add(H(10, 11, -2.2f, 1.0f, 5.0f, 1.6f, 25, 3f, 6f, 45, 14, 0.35f, 0, 0f));

            // ---- コンボグラフ ----
            set.Link(g1, ComboInput.Attack, g2);
            set.Link(g2, ComboInput.Attack, g3);
            set.Link(g3, ComboInput.Attack, g4);
            set.Link(g4, ComboInput.Attack, g5);
            foreach (var g in new[] { g1, g2, g3, g4 }) set.Link(g, ComboInput.UpAttack, launcher);

            set.Link(launcher, ComboInput.Attack, a1);
            set.Link(a1, ComboInput.Attack, a2);
            set.Link(a2, ComboInput.Attack, a3);
            set.Link(a3, ComboInput.Attack, a4);
            foreach (var a in new[] { a1, a2, a3, a4, launcher }) set.Link(a, ComboInput.DownAttack, plunge);

            set.GroundAttack = g1;
            set.GroundUp = launcher;
            set.AirAttack = a1;
            set.AirDown = plunge;
            set.DashAttack = g4;      // ダッシュ中の攻撃は突きから始まる
            set.AirDashAttack = a1;
            set.Skill = skill;
            return set;
        }
    }
}
