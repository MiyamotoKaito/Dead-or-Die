using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadOrDie.Mock
{
    /// <summary>選べるキャラ1人分（技と見た目）。</summary>
    public sealed class MockCharacter
    {
        public string Name;
        public System.Func<MockMoveSet> CreateMoves;
        public bool UsePuppet;
        public Color SparkColor = new Color(1f, 0.95f, 0.7f);
        /// <summary>ポーズごとの一枚絵を置いた Resources のフォルダ。null ならパーツで描く。</summary>
        public string FramesFolder;
        /// <summary>一枚絵のコマ送りを入れた AnimatorController の Resources パス。</summary>
        public string AnimController;

        MockFrameSet frames;
        bool framesLoaded;
        public MockFrameSet Frames
        {
            get
            {
                if (!framesLoaded && FramesFolder != null) frames = MockFrameSet.Load(FramesFolder, AnimController);
                framesLoaded = true;
                return frames;
            }
        }
    }

    /// <summary>
    /// 手触り確認用モックの起点。ステージ・プレイヤー・敵を生成し、60Fの固定ステップで進める。
    /// 値はインスペクターから再生中に調整できる。
    /// </summary>
    public sealed class MockWorld : MonoBehaviour
    {
        public const float Dt = 1f / 60f;

        [Header("移動")]
        public float RunSpeed = 7.5f;
        public float GroundAccel = 90f;
        public float AirAccel = 45f;
        public float JumpSpeed = 16f;
        public int AirJumps = 1;
        public float Gravity = 55f;
        public float MaxFallSpeed = 25f;

        [Header("ダッシュ")]
        public float DashSpeed = 18f;
        public int DashFrames = 9;
        public int DashTotal = 15;
        [Tooltip("かかとで滑って止まるときの減速。小さいほど長く滑る")] public float SkidFriction = 30f;
        [Tooltip("この速さ以上で入力を離すと滑って止まる")] public float SkidMinSpeed = 7f;
        public int AirDashes = 1;

        [Header("戦闘の手触り")]
        [Range(0f, 3f)] public float HitstopScale = 1f;
        [Range(0f, 3f)] public float ShakeScale = 1f;
        [Range(0f, 3f)] public float ZoomScale = 1f;
        public int InputBufferFrames = 8;
        public int SkillCooldownFrames = 60;
        public float AirHitFloat = 3.5f;
        [Range(0.2f, 1.5f)] public float JuggleGravityScale = 0.8f;

        [Header("表示")]
        public bool ShowHitboxes = true;
        [Tooltip("カメラに映る縦の半分の長さ。小さいほどキャラが大きく見える")]
        [Range(2.5f, 6f)] public float CameraSize = 3.6f;
        public int DummyCount = 3;

        public readonly List<MockSolid> Solids = new List<MockSolid>();
        public MockPlayer Player { get; private set; }
        readonly List<MockDummy> dummies = new List<MockDummy>();
        readonly MockInput input = new MockInput();
        public IReadOnlyList<MockDummy> Dummies => dummies;
        /// <summary>必殺技の演出（出していない間は何もしない）。</summary>
        public MockSuper Super { get; private set; }

        readonly MockCharacter[] characters =
        {
            new MockCharacter { Name = "氷剣のメイド（大剣）", CreateMoves = MockMoveSet.CreateMaid, UsePuppet = true, SparkColor = new Color(0.75f, 0.95f, 1f), FramesFolder = "MaidFrames", AnimController = "MaidAnim/Maid" },
            new MockCharacter { Name = "刀（仮の箱キャラ）", CreateMoves = MockMoveSet.CreateKatana },
        };
        int characterIndex;

        float accumulator;
        Camera cam;
        float shake;
        float zoomPunch;
        const float RefCameraSize = 6f; // 寄りと揺れの強さを決めたときのカメラの大きさ
        float CameraRatio => CameraSize / RefCameraSize; // 寄るほど同じ量でも大きく見えるので、寄りと揺れをこの比率で弱める
        float CameraFloorY => CameraSize * 0.58f;        // 地面にいるときのカメラの高さ（床が画面の下から約2割に見える）
        Vector3 camBase;

        int comboCount, comboDamage, comboIdle;
        int lastCombo, lastDamage, bestCombo;

        readonly List<SpriteRenderer> debugBoxes = new List<SpriteRenderer>();
        Transform debugRoot;

        void Awake()
        {
            Application.targetFrameRate = 120;
            cam = Camera.main;
            if (cam != null)
            {
                cam.orthographicSize = CameraSize;
                cam.backgroundColor = SkyColor;
                cam.clearFlags = CameraClearFlags.SolidColor;
                MockIceFx.ApplyBloom(cam); // 新しい演出のときだけ発光（ポストプロセス）を使う
            }

            BuildStage();

            var pgo = new GameObject("MockPlayer");
            Player = pgo.AddComponent<MockPlayer>();
            Player.Input = input;
            Player.Init(this, new Vector2(-4f, 0f), new Color(0.3f, 0.75f, 1f), 20);
            Player.SetCharacter(characters[characterIndex]);

            for (int i = 0; i < DummyCount; i++)
            {
                var dgo = new GameObject($"MockDummy{i}");
                var d = dgo.AddComponent<MockDummy>();
                d.Id = i + 1;
                var pos = i == 2 ? new Vector2(6f, 3.5f) : new Vector2(1.5f + i * 2.5f, 0f); // 3体目は足場の上
                d.Init(this, pos, new Color(0.9f, 0.35f, 0.35f), 10);
                dummies.Add(d);
            }

            Super = gameObject.AddComponent<MockSuper>();
            Super.Init(this, cam);

            debugRoot = new GameObject("MockDebugBoxes").transform;
            if (cam != null) camBase = new Vector3(Player.Pos.x, CameraFloorY, cam.transform.position.z);
        }

        void BuildStage()
        {
            AddSolid(new Vector2(0f, -1f), new Vector2(44f, 2f), false, new Color(0.25f, 0.27f, 0.33f));   // 床
            AddSolid(new Vector2(-22.5f, 6f), new Vector2(1f, 16f), false, new Color(0.2f, 0.22f, 0.28f)); // 左壁
            AddSolid(new Vector2(22.5f, 6f), new Vector2(1f, 16f), false, new Color(0.2f, 0.22f, 0.28f));  // 右壁
            AddSolid(new Vector2(6f, 3.25f), new Vector2(4f, 0.5f), true, new Color(0.35f, 0.38f, 0.45f));  // 足場
            AddSolid(new Vector2(-9f, 3.25f), new Vector2(5f, 0.5f), true, new Color(0.35f, 0.38f, 0.45f));
            AddSolid(new Vector2(13f, 5.75f), new Vector2(4f, 0.5f), true, new Color(0.35f, 0.38f, 0.45f));
        }

        void AddSolid(Vector2 center, Vector2 size, bool oneWay, Color color)
        {
            Solids.Add(new MockSolid { Box = new Aabb(center, size), OneWay = oneWay });
            var sr = MockSprites.CreateBox(oneWay ? "Platform" : "Solid", transform, color, oneWay ? 0 : 35); // 床と壁はキャラより手前（地面に刺した剣が床で隠れる）
            sr.transform.position = center;
            sr.transform.localScale = new Vector3(size.x, size.y, 1f);
            stage.Add((sr, color));
        }

        static readonly Color SkyColor = new Color(0.08f, 0.09f, 0.13f);
        readonly List<(SpriteRenderer sr, Color color)> stage = new List<(SpriteRenderer sr, Color color)>();

        /// <summary>背景と地形だけを暗くする（0=普段どおり 1=ほぼ真っ暗）。キャラと敵の明るさは変えない。</summary>
        public void DimStage(float amount)
        {
            foreach (var (sr, color) in stage)
            {
                var dark = new Color(color.r * 0.10f, color.g * 0.07f, color.b * 0.14f, color.a);
                sr.color = Color.Lerp(color, dark, amount);
            }
            if (cam != null) cam.backgroundColor = Color.Lerp(SkyColor, new Color(0.012f, 0.004f, 0.016f), amount);
        }

        void Update()
        {
            input.BufferFrames = InputBufferFrames;
            input.Poll();

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f1Key.wasPressedThisFrame) ShowHitboxes = !ShowHitboxes;
                if (kb.rKey.wasPressedThisFrame) foreach (var d in dummies) d.ResetToHome();
                if (kb.tabKey.wasPressedThisFrame) SwitchCharacter();
                if (kb.f3Key.wasPressedThisFrame)
                {
                    MockIceFx.Enabled = !MockIceFx.Enabled; // 「中」4段の演出の新旧の見比べ
                    MockIceFx.ApplyBloom(cam);
                }
                if (kb.f2Key.wasPressedThisFrame && Player.Puppet != null)
                    Player.Puppet.UseFrames(Player.Puppet.UsingFrames ? null : Player.Character.Frames); // 一枚絵とパーツ絵の見比べ
            }
            var pad = Gamepad.current;
            if (pad != null && pad.selectButton.wasPressedThisFrame) SwitchCharacter();

            accumulator += Mathf.Min(Time.deltaTime, 0.1f);
            int steps = 0;
            while (accumulator >= Dt && steps < 6)
            {
                Tick();
                accumulator -= Dt;
                steps++;
            }

            Player.SyncView();
            foreach (var d in dummies) d.SyncView();
            UpdateCamera();
            DrawDebugBoxes();
        }

        void Tick()
        {
            input.Advance();
            Player.Tick();
            Super.Tick();
            if (!Super.Freezes) foreach (var d in dummies) d.Tick();
            Player.EmitSlashes();
            ResolveHits();

            // 誰も殴られていない時間が続いたらコンボを締める
            bool anyInCombo = false;
            foreach (var d in dummies) anyInCombo |= d.InCombo;
            if (comboCount > 0)
            {
                comboIdle = anyInCombo ? 0 : comboIdle + 1;
                if (comboIdle > 30)
                {
                    lastCombo = comboCount;
                    lastDamage = comboDamage;
                    comboCount = comboDamage = 0;
                }
            }

            shake = Mathf.MoveTowards(shake, 0f, 1.2f * Dt);
        }

        void ResolveHits()
        {
            foreach (var (hit, box) in Player.ActiveHits())
            {
                foreach (var d in dummies)
                {
                    if (!d.CanBeHit || !box.Overlaps(d.Hurtbox)) continue;
                    if (!Player.TryRegisterHit(d.Id, hit)) continue;

                    d.ReceiveHit(hit, Player.Facing, HitstopScale);
                    Player.OnHitLanded(hit);
                    Shake(hit.Shake);

                    var contact = new Vector2(
                        Mathf.Clamp(box.Center.x, d.Hurtbox.Min.x, d.Hurtbox.Max.x),
                        Mathf.Clamp(box.Center.y, d.Hurtbox.Min.y, d.Hurtbox.Max.y));
                    bool newFx = MockIceFx.Enabled && Player.CurrentMove.ArcFx;
                    if (newFx) MockIceFx.Hit(this, d, contact, Player.Facing, hit.SlashAngle, hit.Damage >= 10, Player.CurrentMove.Sakura);
                    else MockVfx.Spark(contact, Player.SparkColor, hit.Zoom > 0f ? 16 : hit.Damage >= 10 ? 10 : hit.Damage <= 2 ? 3 : 6);
                    if (Player.Puppet != null) MockVfx.IceShards(contact, hit.Damage >= 10 ? 8 : 3, sakura: Player.CurrentMove.Sakura); // 氷の大剣は当たると氷が散る
                    if (hit.Zoom > 0f)
                    {
                        // 重い一撃：衝撃波とカメラの寄り
                        MockVfx.Impact(contact, new Color(1f, 0.6f, 0.3f));
                        ZoomPunch(hit.Zoom);
                    }

                    CountHit(hit.Damage);
                }
            }
        }

        public void CountHit(int damage)
        {
            comboCount++;
            comboDamage += damage;
            comboIdle = 0;
            if (comboCount > bestCombo) bestCombo = comboCount;
        }

        void SwitchCharacter()
        {
            characterIndex = (characterIndex + 1) % characters.Length;
            Player.SetCharacter(characters[characterIndex]);
        }

        public void Shake(float amount) => shake = Mathf.Max(shake, amount * ShakeScale);

        public void ZoomPunch(float amount) => zoomPunch = Mathf.Max(zoomPunch, amount * ZoomScale);

        void UpdateCamera()
        {
            if (cam == null) return;
            if (Super.Active)
            {
                zoomPunch = 0f;
                Super.DriveCamera(ref camBase, CameraSize, CameraFloorY, shake > 0f ? Random.insideUnitCircle * (shake * CameraRatio) : Vector2.zero);
                return;
            }
            // 寄ったあと、ヒットストップが明けてからゆっくり戻す
            if (Player.Hitstop <= 0) zoomPunch = Mathf.MoveTowards(zoomPunch, 0f, 3f * Time.deltaTime);
            cam.orthographicSize = CameraSize - zoomPunch * CameraRatio;
            float limitX = Mathf.Max(0f, 22.7f - CameraSize * cam.aspect); // 左右の壁の外を映さない
            float targetX = Mathf.Clamp(Player.Pos.x, -limitX, limitX);
            float targetY = Mathf.Max(CameraFloorY, Player.Pos.y + 1.2f);
            float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
            camBase.x = Mathf.Lerp(camBase.x, targetX, k);
            camBase.y = Mathf.Lerp(camBase.y, targetY, k);
            Vector2 offset = shake > 0f ? Random.insideUnitCircle * (shake * CameraRatio) : Vector2.zero;
            cam.transform.position = camBase + (Vector3)offset;
        }

        void DrawDebugBoxes()
        {
            int used = 0;
            if (ShowHitboxes && !Super.Active)
            {
                Box(ref used, Player.Hurtbox, new Color(0.2f, 1f, 0.3f, 0.25f));
                foreach (var d in dummies)
                    if (d.CanBeHit) Box(ref used, d.Hurtbox, new Color(0.2f, 1f, 0.3f, 0.25f));
                foreach (var (_, box) in Player.ActiveHits())
                    Box(ref used, box, new Color(1f, 0.15f, 0.15f, 0.45f));
            }
            for (int i = used; i < debugBoxes.Count; i++) debugBoxes[i].enabled = false;
        }

        void Box(ref int used, Aabb box, Color color)
        {
            if (used >= debugBoxes.Count) debugBoxes.Add(MockSprites.CreateBox("DebugBox", debugRoot, color, 40));
            var sr = debugBoxes[used++];
            sr.enabled = true;
            sr.color = color;
            sr.transform.position = box.Center;
            sr.transform.localScale = new Vector3(box.Size.x, box.Size.y, 1f);
        }

        void OnGUI()
        {
            if (Super.Active) return; // 演出中は文字を隠す
            var style = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            style.normal.textColor = Color.white;
            GUILayout.BeginArea(new Rect(12, 10, 760, 300));
            GUILayout.Label("移動: A/D  上下: W/S  中: K  強: L  ジャンプ: Space  ダッシュ: Shift  スキル: I", style);
            GUILayout.Label("パッド: 左スティック / △中 ○強 ×ジャンプ R1・R2ダッシュ L1スキル", style);
            GUILayout.Label("必殺技: ↓↘→↓↘→＋中か強（左向きは ↓↙←↓↙←）", style);
            GUILayout.Label($"F1: 判定表示  R: 敵の位置リセット  Tab / Select: キャラ切り替え  F2: 一枚絵/パーツ絵  F3: 中攻撃の演出（{(MockIceFx.Enabled ? "新" : "旧")}）", style);
            GUILayout.Label($"キャラ: {characters[characterIndex].Name}", style);
            GUILayout.Space(8);
            GUILayout.Label($"状態: {Player.StateLabel}" + (Player.IsActing && Player.CurrentMove != null ? $"  ({Player.MoveFrame}F)" : ""), style);
            GUILayout.Label($"スキル: {(Player.SkillCooldown > 0 ? $"クールダウン {Player.SkillCooldown}F" : "使用可")}", style);
            GUILayout.EndArea();

            var big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            big.normal.textColor = new Color(1f, 0.85f, 0.3f);
            var small = new GUIStyle(style) { alignment = TextAnchor.UpperRight };
            if (comboCount > 0)
            {
                GUI.Label(new Rect(Screen.width - 320, 20, 300, 44), $"{comboCount} HIT", big);
                GUI.Label(new Rect(Screen.width - 320, 64, 300, 24), $"{comboDamage} DAMAGE", small);
            }
            GUI.Label(new Rect(Screen.width - 320, 92, 300, 24), $"前回 {lastCombo}HIT / {lastDamage}  最高 {bestCombo}HIT", small);
        }
    }
}
