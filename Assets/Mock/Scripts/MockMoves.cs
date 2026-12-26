using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    public enum AttackButton { Medium, Heavy }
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
        /// <summary>当たったときの光の針の角度（度）。</summary>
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
        public MockMove LandMove;                   // 着地時に移行する技（急降下など）
        public MockMove FollowUp;                   // 最後まで出し切ったら自動で移行する技（一連の動作）
        public int ChargeUntil;                     // このフレームまで「溜め」の見た目にする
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

    /// <summary>技の特定フレームで起こすこと（三日月の斬撃や土ぼこりを出すなど）。</summary>
    public sealed class MoveEvent
    {
        public int Frame;
        public System.Action<MockPlayer> Fx;
    }

    /// <summary>1キャラ分の技とコンボグラフ（中・強の2ボタン）。</summary>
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
    }
}
