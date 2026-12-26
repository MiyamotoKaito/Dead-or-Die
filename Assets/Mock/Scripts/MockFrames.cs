using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// ポーズごとの一枚絵（AIで生成したスプライト）の一覧。
    /// Resources/&lt;folder&gt;/frames.json に、技名・開始フレーム・画像IDが並んでいる。
    /// </summary>
    public sealed class MockFrameSet
    {
        [Serializable] sealed class Entry { public string id; public string move; public float frame; public float show = -1f; public float[] grip; }
        [Serializable] sealed class EntryList { public Entry[] items; }

        struct Key
        {
            public float Frame;
            public float Show;    // 絵を見せ始めるフレーム（速い振りで剣の影に遅れないよう、Frame より早いことがある）
            public Sprite Sprite;
            public Vector2? Grip; // 絵の中で剣を握っている位置（足元原点・右向き）
        }

        readonly Dictionary<string, List<Key>> keys = new Dictionary<string, List<Key>>();
        readonly Dictionary<string, Sprite> loco = new Dictionary<string, Sprite>();
        readonly List<Sprite> run = new List<Sprite>();
        readonly Dictionary<Sprite, Sprite> glows = new Dictionary<Sprite, Sprite>(); // 絵 → その絵に重ねる光

        public int Count { get; private set; }

        /// <summary>技ごとの AnimationClip を並べた AnimatorController（無ければ null で、従来どおりコードで絵を選ぶ）。</summary>
        public RuntimeAnimatorController Controller { get; private set; }

        public static MockFrameSet Load(string folder, string controller = null)
        {
            var json = Resources.Load<TextAsset>(folder + "/frames");
            if (json == null) return null;
            var list = JsonUtility.FromJson<EntryList>("{\"items\":" + json.text + "}");
            var set = new MockFrameSet();
            var runs = new SortedDictionary<float, Sprite>();
            foreach (var e in list.items)
            {
                var sp = Resources.Load<Sprite>(folder + "/" + e.id);
                if (sp == null) continue;
                set.Count++;
                var glow = Resources.Load<Sprite>(folder + "/" + e.id + "_glow");
                if (glow != null) set.glows[sp] = glow;
                if (e.id.StartsWith("loco_Run")) runs[e.frame] = sp;
                else if (e.id.StartsWith("loco_"))
                {
                    if (!set.loco.ContainsKey(e.move)) set.loco[e.move] = sp; // 複数コマある動き（待機）は最初のコマを代表にする
                }
                else
                {
                    if (!set.keys.TryGetValue(e.move, out var l)) set.keys[e.move] = l = new List<Key>();
                    l.Add(new Key { Frame = e.frame, Show = e.show >= 0f ? e.show : e.frame, Sprite = sp, Grip = e.grip != null && e.grip.Length == 2 ? new Vector2(e.grip[0], e.grip[1]) : (Vector2?)null });
                }
            }
            foreach (var l in set.keys.Values) l.Sort((a, b) => a.Frame.CompareTo(b.Frame));
            set.run.AddRange(runs.Values);
            if (controller != null) set.Controller = Resources.Load<RuntimeAnimatorController>(controller);
            return set.Count > 0 ? set : null;
        }

        /// <summary>技の今のフレームで見せる絵（直前のキーの絵を次のキーまで出し続ける）。</summary>
        public Sprite ForMove(string move, float frame)
        {
            if (!keys.TryGetValue(move, out var l) || l.Count == 0) return null;
            var s = l[0].Sprite;
            foreach (var k in l)
            {
                if (k.Show > frame) break;
                s = k.Sprite;
            }
            return s;
        }

        /// <summary>
        /// 骨格の握り位置と、絵に描かれた握り位置のずれ。キーの間は補間する。
        /// poseGrip には「そのフレームでの骨格の握り位置」を返す関数を渡す。握り位置の無い絵では 0。
        /// </summary>
        public Vector2 GripOffset(string move, float frame, Func<float, Vector2> poseGrip)
        {
            if (!keys.TryGetValue(move, out var l) || l.Count == 0) return Vector2.zero;
            int i = 0;
            while (i + 1 < l.Count && l[i + 1].Frame <= frame) i++;
            var a = Offset(l[i], poseGrip);
            if (i + 1 >= l.Count || frame <= l[i].Frame) return a;
            float t = (frame - l[i].Frame) / Mathf.Max(0.0001f, l[i + 1].Frame - l[i].Frame);
            return Vector2.Lerp(a, Offset(l[i + 1], poseGrip), t);
        }

        static Vector2 Offset(Key k, Func<float, Vector2> poseGrip) => k.Grip.HasValue ? k.Grip.Value - poseGrip(k.Frame) : Vector2.zero;

        /// <summary>走りの1周のコマ数。</summary>
        public int RunCount => run.Count;

        /// <summary>絵に重ねる光（剣の発光など）。無い絵では null。</summary>
        public Sprite GlowFor(Sprite sprite) => sprite != null && glows.TryGetValue(sprite, out var s) ? s : null;

        public Sprite Loco(string name) => loco.TryGetValue(name, out var s) ? s : null;

        /// <summary>走りの1周（0..2π）の位相に対応する絵。</summary>
        public Sprite Run(float phase)
        {
            if (run.Count == 0) return Loco("Idle");
            float t = Mathf.Repeat(phase, Mathf.PI * 2f) / (Mathf.PI * 2f);
            return run[Mathf.Clamp(Mathf.FloorToInt(t * run.Count), 0, run.Count - 1)];
        }
    }
}
