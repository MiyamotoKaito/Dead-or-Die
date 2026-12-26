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
        [Serializable] sealed class Entry { public string id; public string move; public float frame; }
        [Serializable] sealed class EntryList { public Entry[] items; }

        struct Key
        {
            public float Frame;
            public Sprite Sprite;
        }

        readonly Dictionary<string, List<Key>> keys = new Dictionary<string, List<Key>>();
        readonly Dictionary<string, Sprite> loco = new Dictionary<string, Sprite>();
        readonly List<Sprite> run = new List<Sprite>();
        readonly Dictionary<Sprite, Sprite> glows = new Dictionary<Sprite, Sprite>(); // 絵 → その絵に重ねる光

        public int Count { get; private set; }

        /// <summary>技ごとの AnimationClip を並べた AnimatorController（無ければ null で、コードで絵を選ぶ）。</summary>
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
                    l.Add(new Key { Frame = e.frame, Sprite = sp });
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
                if (k.Frame > frame) break;
                s = k.Sprite;
            }
            return s;
        }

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
