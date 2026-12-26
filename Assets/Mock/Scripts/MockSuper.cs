using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// 必殺技の演出。技のフレーム（60F）に合わせて、暗転 → カットイン → 突進 → 乱舞 →
    /// 両手で構える → 掲げた剣から光があふれる → そのまま振り下ろす → 光の奔流 → 爆発 の順に進める。
    /// キャラの絵は frames.json の「必殺技」の行が持ち、ここは立ち位置・敵・カメラ・画面全体の光を動かす。
    /// </summary>
    public sealed class MockSuper : MonoBehaviour
    {
        public const string MoveName = "必殺技";

        // 区切りのフレーム。Raise からが締めの一撃（構える・掲げる・光があふれる・さらに強まる・反る・振る・当たる・奔流・細る・爆発）
        const int CutIn = 26, CutOut = 86, Dash = 88, Through = 94, Rush = 110;
        const int Raise = 172, Hoist = 196, Erupt = 204, Surge = 224, Lean = 240, Swing = 248, Impact = 254, Flood = 259, Thin = 300, Burst = 312, Total = 350;
        const int EyeBeat = 16;         // カットインの1拍目（目だけの細い帯）の長さ
        const float Reach = 9.5f;       // この距離までの前の敵を巻き込む
        const float Stand = 4.4f;       // 締めの一撃は、敵の集まりからこれだけ離れて撃つ

        /// <summary>乱舞の1太刀。立つ位置は敵の集まりから自分の向きの後ろへ Back、三日月は足元から。</summary>
        sealed class Blow
        {
            public readonly int At, Face;
            public readonly float Back, Y, Sx, Sy, Radius, From, To, Thick, Flat, Tilt;

            public Blow(int at, int face, float back, float y, float sx, float sy, float radius, float from, float to, float thick, float flat, float tilt)
            {
                At = at; Face = face; Back = back; Y = y;
                Sx = sx; Sy = sy; Radius = radius; From = from; To = to; Thick = thick; Flat = flat; Tilt = tilt;
            }
        }

        static readonly Blow[] Blows =
        {
            new Blow(110,  1, 2.3f, 0f,   1.40f, 1.65f, 3.04f,  166f,   30f, 0.46f, 0.64f, -58f),
            new Blow(120, -1, 2.4f, 0f,   2.15f, 2.13f, 2.40f, -210f,  -46f, 0.46f, 0.70f, 122f),
            new Blow(129,  1, 1.9f, 1.3f, 0.61f, 1.92f, 3.21f,  -20f, -217f, 0.42f, 0.56f, 145f),
            new Blow(137, -1, 1.8f, 1.6f, 0.42f, 1.76f, 3.63f,   13f, -214f, 0.55f, 0.56f, 135f),
            new Blow(144,  1, 2.2f, 0f,   1.01f, 2.02f, 3.64f,   84f,  272f, 0.42f, 0.55f, 170f),
            new Blow(150, -1, 1.7f, 0.9f, 0.17f, 1.59f, 3.51f,  112f,  325f, 0.42f, 0.74f, 130f),
            new Blow(156,  1, 1.8f, 1.9f, 0.76f, 1.86f, 3.07f,   22f, -171f, 0.42f, 0.74f,  95f),
            new Blow(161, -1, 2.1f, 0f,   0.81f, 2.44f, 3.10f,  156f,  360f, 0.50f, 0.68f, 130f),
        };

        /// <summary>両手で持つ絵ごとの、つばと剣先の位置（右向きのとき、足元から）。frames.json の「必殺技」の行と同じフレームで替わる。</summary>
        sealed class Held
        {
            public readonly int At;
            public readonly Vector2 Guard, Tip;
            public readonly float Angle; // 度。0=前 90=真上

            public Held(int at, float guardX, float guardY, float tipX, float tipY)
            {
                At = at;
                Guard = new Vector2(guardX, guardY);
                Tip = new Vector2(tipX, tipY);
                Angle = Mathf.Atan2(tipY - guardY, tipX - guardX) * Mathf.Rad2Deg;
            }
        }

        static readonly Held[] Swords =
        {
            new Held(Raise,     0.793f, 1.968f,  0.852f, 3.651f), // 体の前に立てて構える
            new Held(Hoist,     0.114f, 3.070f, -0.032f, 4.748f), // 頭の上へ運ぶ
            new Held(Hoist + 4, 0.139f, 3.280f,  0.021f, 4.960f), // 掲げる
            new Held(Lean,     -0.132f, 3.247f, -0.476f, 4.628f), // 反る
            new Held(Swing,     0.139f, 3.280f,  0.021f, 4.960f),
            new Held(Swing + 2, 1.338f, 2.962f,  2.131f, 4.452f),
            new Held(Swing + 4, 2.006f, 1.690f,  3.476f, 2.344f),
            new Held(Impact,    1.770f, 0.627f,  3.364f, 0.346f), // 振り切って止まる
        };

        sealed class Target
        {
            public MockDummy Dummy;
            public Vector2 From, Slot, Kick; // 巻き込む前の位置、乱舞の間に浮かぶ位置、斬られたときのずれ
        }

        MockWorld world;
        Camera cam;
        Material back, front, cut, rise;
        SpriteRenderer backQuad, frontQuad, cutQuad, riseQuad;
        Material lit, ink;
        SpriteRenderer heroLit, heroInk; // 主人公に重ねる効果（光を浴びた体・影絵）
        RenderTexture snapshot; // 一撃の瞬間の、主人公のいない画面
        bool wantSnapshot;
        readonly List<Target> targets = new List<Target>();

        int frame, facing;
        Vector2 start, center;
        Vector3 camFrom;
        float sizeFrom, roll;

        public const int InkOrder = 62; // 影絵を描く順番。画面を覆う白や白黒（61）より手前
        public static readonly Color InkBlack = new Color(0.19f, 0f, 0.19f);

        /// <summary>演出の途中か。</summary>
        public bool Active { get; private set; }
        /// <summary>敵の時間を止めているか（最後の爆発までは、敵はこの演出が動かす）。</summary>
        public bool Freezes => Active && frame < Burst;

        /// <summary>コマンドで出す技。当たりと立ち位置はこの演出が決めるので、技そのものには判定を持たせない。</summary>
        public static MockMove CreateMove(Pose pose) => new MockMove
        {
            Name = MoveName, Total = Total, GravityScale = 0f, ArcFx = true, Sakura = true,
            Anim = new PoseClip().K(0, pose).K(Total, pose)
        };

        public void Init(MockWorld owner, Camera camera)
        {
            world = owner;
            cam = camera;
            var shader = Resources.Load<Shader>("MockSuper");
            if (cam == null || shader == null) return;
            riseQuad = Quad("SuperRise", 2, rise = new Material(shader));
            backQuad = Quad("SuperBack", 3, back = new Material(shader));
            cutQuad = Quad("SuperCutIn", 60, cut = new Material(shader));
            frontQuad = Quad("SuperFront", 61, front = new Material(shader));
            var face = Resources.Load<Texture2D>("MaidFrames/cutin_face");
            if (face != null)
            {
                cut.SetTexture("_Face", face);
                cut.SetVector("_P", new Vector4(CutInEye.x, CutInEye.y, face.width / (float)face.height, 0f));
            }
            var eyes = Resources.Load<Texture2D>("MaidFrames/cutin_eyes");
            if (eyes != null) cut.SetTexture("_Eyes", eyes);
            cut.SetFloat("_Beat", eyes != null ? EyeBeat : 0f);
            var hero = Resources.Load<Shader>("MockHeroFx");
            if (hero != null)
            {
                heroLit = Over("HeroLit", 24, lit = new Material(hero));  // 体のすぐ上。あふれる光（61）よりは奥
                heroInk = Over("HeroInk", InkOrder + 1, ink = new Material(hero));
            }
            rise.SetFloat("_Mode", 6f);
            cut.SetFloat("_Mode", 2f);
            cut.SetFloat("_Len", CutOut - CutIn);
        }

        static readonly Vector2 CutInEye = new Vector2(0.472f, 0.342f); // カットインの絵の中の目の位置（左下が 0,0）

        SpriteRenderer Quad(string name, int order, Material material)
        {
            var sr = MockSprites.Create(name, cam.transform, MockSprites.White, Color.white, order);
            sr.sharedMaterial = material;
            sr.transform.localPosition = new Vector3(0f, 0f, 10f);
            sr.enabled = false;
            return sr;
        }

        SpriteRenderer Over(string name, int order, Material material)
        {
            var sr = MockSprites.Create(name, transform, null, Color.white, order);
            sr.sharedMaterial = material;
            sr.enabled = false;
            return sr;
        }

        void OnDestroy()
        {
            if (snapshot != null) snapshot.Release();
            Destroy(lit);
            Destroy(ink);
            Destroy(back);
            Destroy(front);
            Destroy(cut);
            Destroy(rise);
        }

        // ---------------- 進行 ----------------
        /// <summary>プレイヤーが動いたあとに毎Tick呼ぶ。</summary>
        public void Tick()
        {
            var p = world.Player;
            bool on = backQuad != null && p.CurrentMove != null && p.CurrentMove == p.Moves.Super;
            if (!on)
            {
                if (Active) Finish();
                return;
            }
            if (!Active || p.MoveFrame < frame) Begin(p);
            frame = p.MoveFrame;

            MovePlayer(p);
            MoveTargets();
            Effects(p);
        }

        void Begin(MockPlayer p)
        {
            Active = true;
            facing = p.Facing;
            start = p.Pos;
            camFrom = cam.transform.position;
            sizeFrom = cam.orthographicSize;
            targets.Clear();
            float sum = 0f;
            foreach (var d in world.Dummies)
            {
                float ahead = (d.Pos.x - start.x) * facing;
                if (ahead < -0.8f || ahead > Reach || Mathf.Abs(d.Pos.y - start.y) > 4.5f) continue;
                targets.Add(new Target { Dummy = d, From = d.Pos });
                sum += d.Pos.x;
            }
            float cx = targets.Count > 0 ? sum / targets.Count : start.x + facing * 4f;
            if ((cx - start.x) * facing < 3f) cx = start.x + facing * 3f; // 近すぎると駆け抜けて見えない
            center = new Vector2(Mathf.Clamp(cx, -16.3f, 16.3f), start.y); // 壁ぎわでは少し内側に集めて、体も敵も壁に隠れないようにする
            targets.Sort((a, b) => ((a.From.x - b.From.x) * facing).CompareTo(0f));
            for (int i = 0; i < targets.Count; i++)
            {
                float side = i - (targets.Count - 1) * 0.5f;
                targets[i].Slot = center + new Vector2(side * 1.05f * facing, 0.75f + (i % 2 == 0 ? 0f : 0.45f));
            }
        }

        void Finish()
        {
            Active = false;
            backQuad.enabled = cutQuad.enabled = frontQuad.enabled = riseQuad.enabled = false;
            if (heroInk != null) heroLit.enabled = heroInk.enabled = false;
            wantSnapshot = false;
            world.DimStage(0f);
            foreach (var d in world.Dummies)
            {
                d.Shade = 1f;
                d.Inked = false;
            }
            cam.transform.rotation = Quaternion.identity;
            targets.Clear();
        }

        static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
        static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, t);
        float Span(int from, int to) => Mathf.InverseLerp(from, to, frame);

        /// <summary>画面を覆う白の強さ。光があふれた時・強まった時・奔流の出だし・爆発で白く飛び、すぐに引く。</summary>
        float White()
        {
            if (frame >= Burst - 1) return frame < Burst ? 1f : Mathf.Pow(1f - Span(Burst + 1, Burst + 14), 2.4f);
            if (frame >= Flood) return 0.9f * Mathf.Pow(1f - Span(Flood, Flood + 7), 2f);
            if (frame >= Surge) return 0.55f * Mathf.Pow(1f - Span(Surge, Surge + 6), 2f);
            return frame >= Erupt ? Mathf.Pow(1f - Span(Erupt, Erupt + 8), 2f) : 0f;
        }

        /// <summary>画面が白く飛ぶ瞬間、体を影絵にする強さ。</summary>
        float InkPower() => Mathf.InverseLerp(0.16f, 0.27f, White());

        // ---------------- 立ち位置 ----------------
        void MovePlayer(MockPlayer p)
        {
            Vector2 pos;
            int face = facing;
            if (frame == CutIn + EyeBeat && start.x * facing > 16.3f)
            {
                start.x = 16.3f * facing; // カットインで画面が隠れているあいだに壁から離れ、駆け抜ける距離をとる
                p.Pos = start;
            }
            if (frame < Dash) pos = start;
            else if (frame < Rush) pos = new Vector2(Mathf.Lerp(start.x, center.x + facing * 3.3f, Ease(Span(Dash - 1, Through))), start.y);
            else if (frame < Raise)
            {
                var b = Blows[0];
                foreach (var x in Blows) if (frame >= x.At) b = x;
                face = b.Face * facing;
                float slip = 0.45f * Ease((frame - b.At) / 5f); // 振り抜きながら少し前へ滑る
                pos = center + new Vector2(face * (slip - b.Back - 0.25f), b.Y);
            }
            else pos = center + new Vector2(-facing * Stand, 0f);

            float edge = Mathf.Max(19.6f, Mathf.Abs(start.x));
            pos.x = Mathf.Clamp(pos.x, -edge, edge);
            if (((Vector2)p.Pos - pos).sqrMagnitude > 0.6f && p.Puppet != null) Trail(p, p.Pos, pos);
            p.Facing = face;
            p.Pos = pos;
            p.Vel = Vector2.zero;
            p.Grounded = pos.y <= start.y + 0.01f;
        }

        /// <summary>瞬間移動した間に、薄い残像を並べる。</summary>
        void Trail(MockPlayer p, Vector2 from, Vector2 to)
        {
            for (int i = 0; i < 4; i++)
            {
                p.Puppet.transform.position = Vector2.Lerp(from, to, i / 4f);
                p.Puppet.Afterimage(new Color(1f, 0.55f, 0.82f, 0.18f + 0.10f * i), life: 0.16f + 0.03f * i);
            }
            p.Puppet.transform.localPosition = Vector3.zero;
        }

        // ---------------- 敵 ----------------
        void MoveTargets()
        {
            float shade = 1f; // 主役と光が見えるように敵を沈める。奔流の中では真っ黒な影にする
            if (frame < Dash) shade = Mathf.Lerp(1f, 0.30f, frame / 8f);
            else if (frame >= Raise && frame < Burst) shade = Mathf.Lerp(Mathf.Lerp(1f, 0.40f, Span(Raise, Raise + 8)), 0.04f, Span(Lean, Swing + 2));
            foreach (var d in world.Dummies)
            {
                d.Shade = shade;
                d.Inked = InkPower() > 0.5f;
            }
            if (frame >= Burst) return;
            foreach (var t in targets)
            {
                if (t.Dummy.Hitstop > 0) t.Dummy.Hitstop--;
                t.Kick *= 0.80f;
                var pos = t.From;
                if (frame >= Through) pos = Vector2.Lerp(t.From, t.Slot, Smooth(Span(Through, Rush - 2)));
                if (frame >= Rush) pos += new Vector2(0f, 0.10f * Mathf.Sin(frame * 0.35f + t.Slot.x));
                if (frame >= Flood) pos += new Vector2(facing * 1.2f * Smooth(Span(Flood, Burst)) + 0.05f * Mathf.Sin(frame * 2.3f + t.Slot.y * 9f), 0.05f * Mathf.Sin(frame * 1.9f + t.Slot.x * 7f)); // 光に押される
                t.Dummy.Pos = pos + t.Kick;
                t.Dummy.Vel = Vector2.zero;
            }
        }

        void HitAll(int damage, int face, Vector2 kick, float shake)
        {
            foreach (var t in targets)
            {
                t.Dummy.ReceiveHit(new HitWindow { Damage = damage, Hitstun = 60, Hitstop = 4, Knockback = Vector2.zero }, face, 1f);
                t.Kick = new Vector2(kick.x * face, kick.y);
                world.CountHit(damage);
            }
            world.Shake(shake);
        }

        // ---------------- 効果 ----------------
        void Effects(MockPlayer p)
        {
            // 発動：剣を引いた手元に光が集まる
            if (frame == 1) Spark(start + new Vector2(-facing * 0.35f, 1.25f), 7f, 0f, 24f, 0.30f, 0.05f);
            if (frame == 1) world.Shake(0.12f);

            // 突進
            if (frame == Dash)
            {
                Spark(new Vector2((start.x + center.x) * 0.5f + facing * 1.5f, start.y + 1.35f), 16f, 0f, 26f, 0f, 0.035f);
                world.Shake(0.2f);
            }
            if (frame == Through - 1)
            {
                HitAll(8, facing, new Vector2(0.5f, 0.1f), 0.3f);
                foreach (var t in targets) Spark(t.Dummy.Pos + new Vector2(0f, 0.95f), 5.6f, Random.Range(-14f, 14f), 20f, 0.26f, 0.045f);
            }

            // 乱舞
            for (int i = 0; i < Blows.Length; i++)
            {
                var b = Blows[i];
                if (frame != b.At + 1) continue;
                int face = b.Face * facing;
                MockIceFx.Slash(p.Pos + new Vector2(b.Sx * face, b.Sy), face, b.Radius * 1.12f, b.From, b.To, b.Thick, b.Flat, b.Tilt, 15f, true);
                HitAll(5, face, new Vector2(0.28f, i % 2 == 0 ? 0.10f : -0.05f), 0.16f + 0.02f * i);
                float angle = (i % 2 == 0 ? -1f : 1f) * (24f + 13f * i);
                Spark(center + new Vector2(0f, 1.6f), 9.5f, angle, 13f, 0f, 0.012f);
                foreach (var t in targets) Spark(t.Dummy.Hurtbox.Center, 2.8f, angle + Random.Range(-20f, 20f), 12f, 0.22f, 0.03f);
            }

            // 掲げた剣から光があふれる
            if (frame == Raise + 10) Spark(OnHero(Swords[0].Tip), 4.5f, 0f, 14f, 0f, 0.05f); // 剣先が光る（握った両手は隠さない）
            if (frame == Erupt)
            {
                Spark(OnHero(SwordNow().Guard), 17f, 0f, 14f, 0f, 0.03f);
                MockVfx.GroundImpact(world, p.Pos, 2.2f, sakura: true);
                world.Shake(0.6f);
            }
            if (frame == Surge)
            {
                Spark(OnHero(SwordNow().Guard), 22f, 0f, 12f, 0f, 0.03f);
                world.Shake(0.6f);
            }
            if (frame > Erupt && frame < Swing && frame % 3 == 0) world.Shake(Mathf.Lerp(0.10f, 0.22f, Span(Erupt, Swing)));

            // 振り下ろして、光の奔流
            if (frame == Impact)
            {
                HitAll(10, facing, new Vector2(0.3f, 0f), 0f);
                wantSnapshot = true;
            }
            if (frame == Flood)
            {
                MockVfx.GroundImpact(world, OnHero(new Vector2(3.2f, 0f)), 2.6f, sakura: true);
                world.Shake(0.7f);
            }
            if (frame > Flood && frame < Thin)
            {
                if (frame % 3 == 0) world.Shake(0.26f);
                if ((frame - Flood) % 8 == 3) HitAll(2, facing, new Vector2(0.22f, 0f), 0f);
            }
            if (frame == Burst) Explode(p);
        }

        /// <summary>絵の中の位置（右向きのとき、足元から）を世界の位置に直す。</summary>
        Vector2 OnHero(Vector2 local) => (Vector2)world.Player.Pos + new Vector2(local.x * facing, local.y);

        /// <summary>いま出ている絵の剣。</summary>
        Held SwordNow()
        {
            var now = Swords[0];
            foreach (var s in Swords) if (frame >= s.At) now = s;
            return now;
        }

        void Explode(MockPlayer p)
        {
            int n = 0;
            foreach (var t in targets)
            {
                t.Dummy.Grounded = false;
                t.Dummy.ReceiveHit(new HitWindow { Damage = 40, Hitstun = 70, Hitstop = 3, Knockback = new Vector2(8f + 3f * n++, 17f) }, facing, 1f);
                world.CountHit(40);
            }
            var at = center + new Vector2(facing * 1.2f, 0f);
            Spark(at + new Vector2(0f, 1.2f), 24f, 0f, 34f, 0f, 0.05f);
            MockVfx.GroundImpact(world, at, 2f, sakura: true);
            MockVfx.Impact(at + new Vector2(0f, 1f), new Color(1f, 0.6f, 0.85f));
            MockVfx.IceShards(at + new Vector2(0f, 0.8f), 26, 15f, true);
            world.Shake(0.75f);
        }

        static void Spark(Vector2 pos, float size, float angle, float life, float ring, float thick) =>
            MockIceQuad.Spawn(2, pos, new Vector2(size, size), angle, life, new Vector4(ring, thick, 0f, 0f), 36, sakura: true);

        // ---------------- カメラと画面全体 ----------------
        /// <summary>MockWorld が毎描画フレーム、普段のカメラの代わりに呼ぶ。</summary>
        public void DriveCamera(ref Vector3 camBase, float normalSize, float floorOffset, Vector2 shake)
        {
            Vector2 pos;
            float size, turn = 0f;
            float floor = start.y;
            var closeUp = new Vector2(start.x + facing * 0.30f, floor + 1.70f);
            if (frame < CutOut)
            {
                float k = Ease(frame / 13f);
                pos = Vector2.Lerp(camFrom, closeUp, k);
                size = Mathf.Lerp(sizeFrom, 2.15f, k) - 0.0022f * frame;
                turn = -5f * k;
            }
            else if (frame < Rush)
            {
                size = 3.75f;
                float k = Smooth(Span(Dash, Through + 6));
                pos = new Vector2(Mathf.Lerp((start.x + center.x) * 0.5f, center.x + facing * 0.9f, k), floor + size * 0.52f);
            }
            else if (frame < Raise)
            {
                int i = 0;
                while (i + 1 < Blows.Length && frame >= Blows[i + 1].At) i++;
                float k = Ease((frame - Blows[i].At) / 6f);
                size = 3.15f - 0.07f * (i + k);
                float to = (i % 2 == 0 ? -1f : 1f) * (1.6f + 0.35f * i), from = i == 0 ? 0f : -Mathf.Sign(to) * (1.6f + 0.35f * (i - 1));
                turn = Mathf.Lerp(from, to, k);
                pos = new Vector2(center.x, floor + 1.85f);
            }
            else if (frame < Erupt)
            {
                float k = Smooth(Span(Hoist - 4, Erupt - 2));
                size = Mathf.Lerp(2.55f - 0.20f * Span(Raise, Hoist), 2.85f, k);
                pos = OnHero(new Vector2(Mathf.Lerp(0.55f, 0.20f, k), Mathf.Lerp(2.00f, 2.60f, k))); // 影絵になる時に、足先から切っ先まで入れる
            }
            else if (frame < Swing)
            {
                float k = Ease(Span(Erupt, Erupt + 10)), far = Ease(Span(Surge, Surge + 9)); // 光が立つと引き、強まるとさらに引く
                size = Mathf.Lerp(2.85f, 3.9f, k) + 1.3f * far;
                pos = OnHero(new Vector2(Mathf.Lerp(0.20f, 1.2f, k) + 2.0f * far, Mathf.Lerp(2.60f, 3.1f, k) + 0.7f * far));
            }
            else if (frame < Burst)
            {
                float k = frame < Flood ? Ease(Mathf.InverseLerp(Swing + 2, Impact + 2, Mathf.Min(frame, Impact))) : 1f; // 白黒の間は、写し取った画面とずれないように止める
                size = Mathf.Lerp(5.2f, 4.5f, k) - 0.3f * Smooth(Span(Flood, Burst));
                pos = OnHero(new Vector2(Mathf.Lerp(3.2f, 4.2f, k), Mathf.Lerp(3.8f, 2.6f, k)));
            }
            else
            {
                float k = Smooth(Span(Burst + 12, Total));
                size = Mathf.Lerp(4.3f, normalSize, k);
                pos = Vector2.Lerp(new Vector2(center.x + facing * 0.3f, floor + 2.3f), new Vector2(world.Player.Pos.x, Mathf.Max(floorOffset, world.Player.Pos.y + 1.2f)), k);
            }
            float limit = Mathf.Max(0f, 22.7f - size * cam.aspect);
            pos.x = Mathf.Clamp(pos.x, -limit, limit);
            camBase = new Vector3(pos.x, pos.y, camBase.z);
            if (frame >= Impact && frame < Flood) shake = Vector2.zero; // 写し取った画面と主人公がずれないように
            cam.orthographicSize = size;
            cam.transform.SetPositionAndRotation(camBase + (Vector3)shake, Quaternion.Euler(0f, 0f, turn * facing));
            Paint(size);
        }

        /// <summary>画面の中の位置を、板に描くときの座標（縦が -1〜1）に直す。</summary>
        Vector2 ToScreen(Vector2 worldPos)
        {
            Vector2 local = cam.transform.InverseTransformPoint(worldPos);
            return local / cam.orthographicSize;
        }

        void Paint(float size)
        {
            float aspect = cam.aspect;
            foreach (var q in new[] { backQuad, cutQuad, frontQuad, riseQuad }) q.transform.localScale = new Vector3(size * 2f * aspect, size * 2f, 1f);
            foreach (var m in new[] { back, cut, front, rise })
            {
                m.SetFloat("_Aspect", aspect);
                m.SetFloat("_Dir", facing);
                m.SetFloat("_T", frame);
            }
            world.DimStage(frame < Burst ? Ease(frame / 8f) : 1f - Smooth(Span(Burst + 8, Burst + 36)));

            // 後ろの線
            backQuad.enabled = true;
            if (frame < CutOut) Back(0f, 1.0f * Ease(frame / 6f), ToScreen(start + new Vector2(-facing * 0.35f, 1.25f)));
            else if (frame < Through + 4) Back(1f, 1.6f, Vector2.zero);
            else if (frame < Rush) backQuad.enabled = false;
            else if (frame < Raise) Back(1f, 0.8f, Vector2.zero);
            else if (frame < Erupt) backQuad.enabled = false;
            else if (frame < Burst) PaintBeam(size);
            else if (frame >= Burst && frame < Burst + 42)
            {
                Back(7f, 1f - Smooth(Span(Burst + 28, Burst + 42)), ToScreen(new Vector2(center.x + facing * 1.2f, start.y)));
                back.SetVector("_P", back.GetVector("_P") + new Vector4(0f, 0f, 1f / size, 0f));
                back.SetFloat("_T", frame - Burst);
            }
            else backQuad.enabled = false;

            // 足元から立ちのぼる光と、剣へ集まる光
            riseQuad.enabled = frame >= Raise && frame < Impact;
            if (riseQuad.enabled)
            {
                var sword = SwordNow();
                Vector2 foot = ToScreen(world.Player.Pos), tip = ToScreen(OnHero(sword.Tip)), guard = ToScreen(OnHero(sword.Guard));
                rise.SetFloat("_K", 1.3f * Ease(Span(Raise + 2, Hoist)) * (1f - Smooth(Span(Lean, Impact))));
                rise.SetVector("_P", new Vector4(foot.x, foot.y, 0.62f, 0f));
                rise.SetVector("_Q", new Vector4(tip.x, tip.y, guard.x, guard.y));
                rise.SetVector("_R", new Vector4(frame < Erupt ? 0.7f : 0f, 0f, 0f, 0f));
            }

            // カットイン
            cutQuad.enabled = frame >= CutIn && frame < CutOut;
            cut.SetFloat("_T", frame - CutIn);

            // 手前。光のかぶり → 当たった瞬間の白黒 → 光のかぶり → 爆発の白
            frontQuad.enabled = frame >= Erupt && frame < Burst + 14;
            if (frame >= Impact && frame < Flood)
            {
                front.SetFloat("_Mode", 4f);
                front.SetVector("_P", new Vector4(frame < Impact + 3 ? 1f : 0f, 0f, 0f, 0f));
            }
            else if (frame >= Burst - 1)
            {
                front.SetFloat("_Mode", 5f);
                front.SetFloat("_K", White());
            }
            PaintHero();
        }

        /// <summary>主人公にも画面と同じ効果をかける。光があふれる間は光を浴び、画面が白く飛ぶ瞬間と白黒の一瞬は影絵になる。</summary>
        void PaintHero()
        {
            var picture = world.Player.Puppet != null ? world.Player.Puppet.Picture : null;
            if (heroInk == null) return;
            heroLit.enabled = heroInk.enabled = false;
            if (picture == null || picture.sprite == null || frame < Erupt) return;

            // 光の根元（絵の足元から、右向きで）と向き、強さ、届く長さ
            Vector4 light;
            float power, range;
            if (frame < Burst)
            {
                var sword = SwordNow();
                float a = sword.Angle * Mathf.Deg2Rad;
                light = new Vector4(sword.Guard.x, sword.Guard.y, Mathf.Cos(a), Mathf.Sin(a));
                power = (0.85f + 0.15f * Span(Surge, Surge + 4) + 0.05f * Mathf.Sin(frame * 1.9f)) * (1f - Smooth(Span(Thin, Thin + 7)));
                range = 1.5f;
            }
            else
            {
                light = new Vector4((center.x - world.Player.Pos.x) * facing + 1.2f, 1.2f, 0f, 0f); // 爆発の中心
                power = Mathf.Pow(1f - Span(Burst + 2, Burst + 26), 1.5f);
                range = 5f;
            }
            Lay(heroLit, lit, picture, light, power, 0f);
            lit.SetFloat("_Range", range);

            bool twoTone = frame >= Impact && frame < Flood;
            Lay(heroInk, ink, picture, light, twoTone ? 1f : InkPower(), twoTone && frame >= Impact + 3 ? 2f : 1f);
            ink.SetFloat("_Behind", twoTone ? 1f : 0f);
        }

        /// <summary>主人公と同じ絵を、同じ所に重ねる。</summary>
        static void Lay(SpriteRenderer over, Material material, SpriteRenderer picture, Vector4 light, float power, float mode)
        {
            over.enabled = power > 0.01f;
            if (!over.enabled) return;
            if (over.transform.parent != picture.transform) over.transform.SetParent(picture.transform, false);
            var s = picture.sprite;
            over.sprite = s;
            material.SetFloat("_Mode", mode);
            material.SetFloat("_K", power);
            material.SetVector("_Light", light);
            material.SetVector("_Size", new Vector4(s.rect.width / s.pixelsPerUnit, s.rect.height / s.pixelsPerUnit, s.pivot.x / s.rect.width, s.pivot.y / s.rect.height));
        }

        /// <summary>剣からあふれる光。つばを根元にして剣の向きへ噴き出し続け、振る間は先の方が遅れてついてくる。</summary>
        void PaintBeam(float size)
        {
            var sword = SwordNow();
            float wide, far, reach = 40f, root = 0f, fan = 0f, wrap = 1f; // far=先の方の向き
            if (frame < Swing)
            {
                int t = frame - Erupt;
                wide = Mathf.Lerp(0.3f, 1.15f, Ease(t / 9f)) + 0.95f * Ease(Span(Surge, Surge + 7));
                reach = 3f + 4f * t;
                far = Mathf.Lerp(Swords[2].Angle, Swords[3].Angle, Smooth(Span(Lean + 2, Swing)));
            }
            else
            {
                float thin = Span(Thin, Burst);
                wide = (Mathf.Lerp(1.9f, 3.5f, Ease(Span(Impact, Flood + 8))) + 0.5f * Span(Flood, Thin)) * Mathf.Pow(1f - thin, 1.6f) + 0.02f;
                far = Mathf.Lerp(Swords[3].Angle, 3f, Mathf.Pow(Span(Swing, Impact), 1.6f));
                root = 26f * thin * thin;
                fan = 0.7f * Mathf.Exp(-Mathf.Max(0, frame - Impact) / 5f);
                wrap = 1f - Span(Swing, Impact);
            }
            wide *= 1f + 0.05f * Mathf.Sin(frame * 1.9f);
            Vector2 guard = ToScreen(OnHero(sword.Guard));
            foreach (var m in new[] { back, front })
            {
                m.SetFloat("_Mode", 3f);
                m.SetFloat("_K", 1f);
                m.SetVector("_P", new Vector4(guard.x, guard.y, 1f / size, (start.y - cam.transform.position.y) / size));
                m.SetVector("_Q", new Vector4(sword.Angle * Mathf.Deg2Rad, Mathf.DeltaAngle(sword.Angle, far) * Mathf.Deg2Rad, wide, reach));
                m.SetVector("_R", new Vector4(root, fan, m == front ? 1f : 0f, wrap));
            }
            front.SetFloat("_Flash", White());
        }

        void Back(float mode, float strength, Vector2 at)
        {
            back.SetFloat("_Mode", mode);
            back.SetFloat("_K", strength);
            back.SetVector("_P", new Vector4(at.x, at.y, 0f, 0f));
        }

        /// <summary>一撃の瞬間の画面を写し取る。絵とカメラが揃ったあと（LateUpdate）に1回だけ。主人公は影絵にして上に重ねるので、写さない。</summary>
        void LateUpdate()
        {
            if (!wantSnapshot) return;
            wantSnapshot = false;
            bool shown = frontQuad.enabled, inked = heroInk != null && heroInk.enabled, bathed = inked && heroLit.enabled;
            frontQuad.enabled = false;
            if (inked)
            {
                heroInk.enabled = heroLit.enabled = false;
                world.Player.Puppet.ShowPicture(false);
            }
            Shoot(ref snapshot);
            frontQuad.enabled = shown;
            if (inked)
            {
                heroInk.enabled = true;
                heroLit.enabled = bathed;
                world.Player.Puppet.ShowPicture(true);
            }
            front.SetTexture("_Snap", snapshot);
            if (inked) ink.SetTexture("_Snap", snapshot);
        }

        void Shoot(ref RenderTexture target)
        {
            int w = Mathf.Max(cam.pixelWidth, 16), h = Mathf.Max(cam.pixelHeight, 16);
            if (target == null || target.width != w || target.height != h)
            {
                if (target != null) target.Release();
                target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "MockSuperSnapshot" };
            }
            var before = cam.targetTexture;
            cam.targetTexture = target;
            cam.Render();
            cam.targetTexture = before;
        }
    }
}
