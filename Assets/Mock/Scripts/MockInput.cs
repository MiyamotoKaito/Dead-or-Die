using System.Collections.Generic;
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

        // 方向入力の履歴（必殺技のコマンド用）。向きが変わるたびに1つ増える
        const int DirHistory = 16;
        const int CommandWindow = 40; // 最初の↘（抜けたときは↓）から最後の→までに許すTick
        const int CommandGrace = 14;  // 最後の→を入れてから攻撃ボタンまでに許すTick
        readonly List<(int x, int y, int at)> dirs = new List<(int x, int y, int at)>();
        int clock;          // ヒットストップ中も進む時計（Tick）
        int attackAt = -99; // 攻撃ボタンを最後に押したTick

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
            RecordDir(x > 0f ? 1 : x < 0f ? -1 : 0, up == down ? 0 : up ? 1 : -1);
            if (pressed[(int)MockButton.Medium] || pressed[(int)MockButton.Heavy]) attackAt = clock;

            for (int i = 0; i < ButtonCount; i++)
            {
                if (!pressed[i]) continue;
                age[i] = 0;
                pressedUp[i] = up;
                pressedDown[i] = down;
            }
        }

        void RecordDir(int x, int y)
        {
            if (dirs.Count > 0 && dirs[dirs.Count - 1].x == x && dirs[dirs.Count - 1].y == y) return;
            dirs.Add((x, y, clock));
            if (dirs.Count > DirHistory) dirs.RemoveAt(0);
        }

        /// <summary>コマンドの時計を1Tick進める。ヒットストップ中も呼ぶ（止まっている間にも仕込めるように）。</summary>
        public void Advance() => clock++;

        /// <summary>
        /// 真空波動拳コマンド（↓↘→↓↘→＋攻撃）が入っていれば、その向き（右=1 左=-1）を返す。入っていなければ 0。
        /// ななめは抜けてもよく、最後は↘で止まってもよい。within は攻撃ボタンを押してから許すTick。
        /// </summary>
        public int SuperCommand(int within)
        {
            if (clock - attackAt > within) return 0;
            return Matches(1) ? 1 : Matches(-1) ? -1 : 0;
        }

        /// <summary>新しい方から「前・下・前・下」の順にたどれるか。</summary>
        bool Matches(int side)
        {
            int last = dirs.Count - 1;
            for (int i = last; i > 0 && clock - dirs[i].at <= CommandGrace + (clock - attackAt); i--)
            {
                if (dirs[i].x != side || dirs[i].y > 0) continue;
                bool diagonal = dirs[i].y < 0; // ↘で終わったときは、その前に真下（か後ろ下）が要る
                int d2 = Find(i - 1, d => d.y < 0 && !(diagonal && d.x == side));
                int f1 = Find(d2 - 1, d => d.x == side && d.y <= 0);
                int d1 = Find(f1 - 1, d => d.y < 0);
                if (d1 >= 0 && dirs[i].at - dirs[d1].at <= CommandWindow) return true;
            }
            return false;
        }

        int Find(int from, System.Predicate<(int x, int y, int at)> match)
        {
            for (int i = from; i >= 0; i--)
                if (match(dirs[i])) return i;
            return -1;
        }

        /// <summary>コマンドを使い切る（同じ入力で2回出ないように）。</summary>
        public void ClearCommand()
        {
            dirs.Clear();
            attackAt = -99;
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
