using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadOrDie.Mock
{
    public enum MockButton { Light, Medium, Heavy, Jump, Dash, Skill }

    /// <summary>
    /// 入力の読み取りと先行入力バッファ。
    /// 押下は描画フレーム(Update)で拾い、固定ステップ(Tick)で消費する。
    /// </summary>
    public sealed class MockInput
    {
        const int ButtonCount = 6;
        readonly int[] age = { -1, -1, -1, -1, -1, -1 }; // -1 = 入力なし、0以上 = 押されてからの経過Tick
        readonly bool[] pressedUp = new bool[ButtonCount];   // 押した瞬間に上が入っていたか
        readonly bool[] pressedDown = new bool[ButtonCount]; // 押した瞬間に下が入っていたか

        public float MoveX { get; private set; }
        public bool Up { get; private set; }
        public bool Down { get; private set; }
        public int BufferFrames = 8;

        public void Poll()
        {
            float x = 0f;
            bool up = false, down = false;
            var pressed = new bool[ButtonCount];

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                up |= kb.wKey.isPressed || kb.upArrowKey.isPressed;
                down |= kb.sKey.isPressed || kb.downArrowKey.isPressed;

                pressed[(int)MockButton.Light] |= kb.jKey.wasPressedThisFrame;
                pressed[(int)MockButton.Medium] |= kb.kKey.wasPressedThisFrame;
                pressed[(int)MockButton.Heavy] |= kb.lKey.wasPressedThisFrame;
                pressed[(int)MockButton.Jump] |= kb.spaceKey.wasPressedThisFrame;
                pressed[(int)MockButton.Dash] |= kb.leftShiftKey.wasPressedThisFrame || kb.semicolonKey.wasPressedThisFrame;
                pressed[(int)MockButton.Skill] |= kb.iKey.wasPressedThisFrame;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 v = gp.leftStick.ReadValue() + gp.dpad.ReadValue();
                if (Mathf.Abs(v.x) > 0.4f) x += Mathf.Sign(v.x);
                up |= v.y > 0.5f;
                down |= v.y < -0.5f;

                pressed[(int)MockButton.Light] |= gp.buttonWest.wasPressedThisFrame;
                pressed[(int)MockButton.Medium] |= gp.buttonNorth.wasPressedThisFrame;
                pressed[(int)MockButton.Heavy] |= gp.buttonEast.wasPressedThisFrame;
                pressed[(int)MockButton.Jump] |= gp.buttonSouth.wasPressedThisFrame;
                pressed[(int)MockButton.Dash] |= gp.rightShoulder.wasPressedThisFrame || gp.rightTrigger.wasPressedThisFrame;
                pressed[(int)MockButton.Skill] |= gp.leftShoulder.wasPressedThisFrame;
            }

            MoveX = Mathf.Clamp(x, -1f, 1f);
            Up = up;
            Down = down;

            for (int i = 0; i < ButtonCount; i++)
            {
                if (!pressed[i]) continue;
                age[i] = 0;
                pressedUp[i] = up;
                pressedDown[i] = down;
            }
        }

        public bool Has(MockButton b) => age[(int)b] >= 0;

        /// <summary>押した瞬間、または今、上が入っているか。</summary>
        public bool UpFor(MockButton b) => pressedUp[(int)b] || Up;

        /// <summary>押した瞬間、または今、下が入っているか。</summary>
        public bool DownFor(MockButton b) => pressedDown[(int)b] || Down;

        public void Consume(MockButton b)
        {
            age[(int)b] = -1;
            pressedUp[(int)b] = pressedDown[(int)b] = false;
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
