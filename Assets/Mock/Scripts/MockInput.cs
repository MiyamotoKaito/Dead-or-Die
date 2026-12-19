using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadOrDie.Mock
{
    public enum MockButton { Attack, Jump, Dash, Skill }

    /// <summary>
    /// 入力の読み取りと先行入力バッファ。
    /// 押下は描画フレーム(Update)で拾い、固定ステップ(Tick)で消費する。
    /// </summary>
    public sealed class MockInput
    {
        const int ButtonCount = 4;
        readonly int[] age = { -1, -1, -1, -1 }; // -1 = 入力なし、0以上 = 押されてからの経過Tick

        public float MoveX { get; private set; }
        public bool Up { get; private set; }
        public bool Down { get; private set; }
        /// <summary>攻撃ボタンを押した瞬間に上/下が入っていたか。</summary>
        public bool AttackUp { get; private set; }
        public bool AttackDown { get; private set; }
        public int BufferFrames = 8;

        public void Poll()
        {
            float x = 0f;
            bool up = false, down = false;
            bool attack = false, jump = false, dash = false, skill = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                up |= kb.wKey.isPressed || kb.upArrowKey.isPressed;
                down |= kb.sKey.isPressed || kb.downArrowKey.isPressed;

                attack |= kb.jKey.wasPressedThisFrame;
                jump |= kb.spaceKey.wasPressedThisFrame;
                dash |= kb.kKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame;
                skill |= kb.lKey.wasPressedThisFrame;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 v = gp.leftStick.ReadValue() + gp.dpad.ReadValue();
                if (Mathf.Abs(v.x) > 0.4f) x += Mathf.Sign(v.x);
                up |= v.y > 0.5f;
                down |= v.y < -0.5f;

                attack |= gp.buttonWest.wasPressedThisFrame;
                jump |= gp.buttonSouth.wasPressedThisFrame;
                dash |= gp.buttonEast.wasPressedThisFrame || gp.rightShoulder.wasPressedThisFrame;
                skill |= gp.buttonNorth.wasPressedThisFrame;
            }

            MoveX = Mathf.Clamp(x, -1f, 1f);
            Up = up;
            Down = down;

            if (attack)
            {
                Press(MockButton.Attack);
                AttackUp = up;
                AttackDown = down;
            }
            if (jump) Press(MockButton.Jump);
            if (dash) Press(MockButton.Dash);
            if (skill) Press(MockButton.Skill);
        }

        void Press(MockButton b) => age[(int)b] = 0;

        public bool Has(MockButton b) => age[(int)b] >= 0;

        public void Consume(MockButton b)
        {
            age[(int)b] = -1;
            if (b == MockButton.Attack) AttackUp = AttackDown = false;
        }

        /// <summary>1Tickぶん古くする。ヒットストップ中は呼ばない（止まっている間に仕込めるように）。</summary>
        public void Age()
        {
            for (int i = 0; i < ButtonCount; i++)
            {
                if (age[i] < 0) continue;
                age[i]++;
                if (age[i] > BufferFrames) Consume((MockButton)i);
            }
        }
    }
}
