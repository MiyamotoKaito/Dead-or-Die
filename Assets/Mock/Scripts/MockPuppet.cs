using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// ポーズごとの一枚絵で描くキャラの見た目。今の状態に合う絵を選んで、体の向きに合わせて置く。
    /// </summary>
    public sealed class MockPuppet : MonoBehaviour
    {
        MockFrameSet frames;
        SpriteRenderer frame, frameGlow; // frameGlow は絵ごとの光（剣の発光）を重ねる
        static Material glowMaterial;
        // 絵のコマ送りは AnimatorController の AnimationClip で流す。
        // 時計はゲームの技フレーム（60F）が持つので、Animator は自分では進めず、毎回その時刻を指定して評価する
        Animator animator;
        MockClipSections sections; // まとめたクリップの中で、各技がどこにあるか
        readonly HashSet<string> missingStates = new HashSet<string>();

        /// <summary>いま出ている絵。演出が、同じ絵を重ねて効果をかけるのに使う。</summary>
        public SpriteRenderer Picture => frame;
        /// <summary>絵を出すか隠すか（演出が、主人公のいない画面を写し取る間だけ隠す）。</summary>
        public void ShowPicture(bool on) => frame.enabled = frameGlow.enabled = on;
        public bool UsingAnimator => animator.runtimeAnimatorController != null;

        float idleTime; // 待機に入ってからの秒数（待機クリップのループ再生に使う）
        const float RunPhasePerUnit = 1.5708f; // 1ユニット進むごとに走りの周期（0..2π）を進める量。1周で4ユニット進み、走りの速さ 7.5 なら32F。足が地面を滑らない歩幅に合わせてある
        float runPhase, chargeAlpha;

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
            frame = MockSprites.Create("Frame", transform, null, Color.white, order);
            frameGlow = MockSprites.Create("FrameGlow", frame.transform, null, Color.white, order + 1);
            if (glowMaterial == null) glowMaterial = new Material(Resources.Load<Shader>("MockGlow"));
            frameGlow.sharedMaterial = glowMaterial;
            animator = frame.gameObject.AddComponent<Animator>();
            animator.enabled = false; // Update(0) で手動評価する
            animator.fireEvents = false; // クリップのイベントは区切りの目印にだけ使う
        }

        /// <summary>使う絵のひとそろいを決める。</summary>
        public void UseFrames(MockFrameSet set)
        {
            frames = set;
            ShowPicture(set != null);
            animator.runtimeAnimatorController = set?.Controller;
            sections = new MockClipSections(set?.Controller);
        }

        /// <summary>今の状態に対応する区間の名前と、区間の先頭からの時刻（秒）。</summary>
        (string section, float time) AnimState(MockPlayer p)
        {
            const float fps = 60f, eps = 0.01f; // キーちょうどのフレームで前のコマを拾わないよう少しだけ進める
            var m = p.CurrentMove;
            if (m != null) return (m.Name, (p.MoveFrame + eps) / fps);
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
            if (m != null) return frames.ForMove(m.Name, p.MoveFrame);
            if (p.IsDashing) return frames.Loco("Dash");
            if (!p.Grounded) return frames.Loco(p.Vel.y > 0f ? "JumpUp" : "Fall");
            if (p.IsSkidding) return frames.ForMove("Skid", p.SkidFrame);
            if (p.IsLanding) return frames.ForMove("Land", p.LandFrame);
            if (p.ReturnMove != null) return frames.ForMove(p.ReturnMove.ReturnName, p.ReturnFrame);
            if (Mathf.Abs(p.Vel.x) < 0.3f) return frames.Loco("Idle");
            return frames.Run(runPhase);
        }

        public void Render(MockPlayer p, float dt)
        {
            float speed = Mathf.Abs(p.Vel.x);
            bool free = p.CurrentMove == null && !p.IsDashing && p.Grounded;
            idleTime = free && !p.IsSkidding && !p.IsLanding && p.ReturnMove == null && speed < 0.3f ? idleTime + dt : 0f;
            if (free && speed >= 0.3f) runPhase += speed * dt * RunPhasePerUnit;

            var vs = p.ViewScale;
            transform.localScale = new Vector3(p.Facing * vs.x, vs.y, 1f);
            if (frames == null) return;

            if (!Animate(p))
            {
                var picked = PickFrame(p);
                if (picked != null) frame.sprite = picked;
            }
            frameGlow.sprite = frames.GlowFor(frame.sprite);
            var sway = p.CurrentMove != null ? p.CurrentMove.SwayAt(p.MoveFrame) : Vector2.zero;
            frame.transform.localPosition = new Vector3(sway.y, 0f, 0f);
            frame.transform.localRotation = Quaternion.Euler(0f, 0f, sway.x);

            // 溜め中は体がほんのり明滅する
            bool charging = p.CurrentMove != null && p.MoveFrame <= p.CurrentMove.ChargeUntil;
            chargeAlpha = Mathf.MoveTowards(chargeAlpha, charging ? 1f : 0f, dt * (charging ? 10f : 4f));
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 32f);
            frame.color = Color.Lerp(Color.white, new Color(0.85f, 1f, 1f), chargeAlpha * pulse * 0.5f);
        }

        /// <summary>今の見た目を色付きで写し取る（ダッシュの残像）。</summary>
        public void Afterimage(Color color, int order = 13, float life = 0.2f)
        {
            if (frame.sprite == null) return;
            var s = transform.localScale;
            MockVfx.Ghost(frame.sprite, frame.transform.position, Quaternion.identity, new Vector3(s.x, s.y, 1f), color, life, order);
        }
    }
}
