using System.Collections.Generic;
using UnityEngine;

namespace DeadOrDie.Mock
{
    /// <summary>
    /// 1本の AnimationClip に複数の技や動きを並べたときの「どこからどこまでが何か」の一覧。
    /// 区切りはクリップに置いた AnimationEvent（関数名 Section、文字列＝技名）で、
    /// Animation ウィンドウで目印を動かせば、そのまま再生位置に反映される。
    /// </summary>
    public sealed class MockClipSections
    {
        public const string EventName = "Section";

        public readonly struct Section
        {
            public readonly int StateHash;
            public readonly float Start, End;
            public readonly bool Loop;

            public Section(int stateHash, float start, float end, bool loop)
            {
                StateHash = stateHash;
                Start = start;
                End = end;
                Loop = loop;
            }

            /// <summary>区間の先頭からの秒数を、クリップ上の時刻に直す。隣の区間には入らず、最後の絵で止める。</summary>
            public float ToClipTime(float time)
            {
                float length = End - Start;
                return Start + (Loop ? Mathf.Repeat(time, length) : Mathf.Clamp(time, 0f, Mathf.Max(0f, length - 0.001f)));
            }
        }

        readonly Dictionary<string, Section> sections = new Dictionary<string, Section>();

        /// <summary>ステート名はクリップ名と同じにしてある前提で読み取る。</summary>
        public MockClipSections(RuntimeAnimatorController controller)
        {
            if (controller == null) return;
            foreach (var clip in controller.animationClips)
            {
                var marks = new List<AnimationEvent>();
                foreach (var e in clip.events)
                    if (e.functionName == EventName) marks.Add(e);
                marks.Sort((a, b) => a.time.CompareTo(b.time));
                int hash = Animator.StringToHash(clip.name);
                for (int i = 0; i < marks.Count; i++)
                {
                    float end = i + 1 < marks.Count ? marks[i + 1].time : clip.length;
                    sections[marks[i].stringParameter] = new Section(hash, marks[i].time, end, clip.isLooping);
                }
            }
        }

        public bool TryGet(string name, out Section section) => sections.TryGetValue(name, out section);
    }
}
