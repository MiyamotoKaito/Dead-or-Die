using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DeadOrDie.Mock.EditorTools
{
    /// <summary>
    /// Resources/MaidFrames の一枚絵から、種類ごとにまとめた AnimationClip（60fps のスプライトのコマ送り）と
    /// それを並べた AnimatorController を作る。
    /// 1本のクリップには複数の技が順に並び、各技の先頭に AnimationEvent（MockClipSections.EventName）の目印を置く。
    /// 再生する時刻はゲーム側（60F の技フレーム）が決めるので、遷移は張らずにステートだけを置く。
    /// </summary>
    public static class MockAnimBuilder
    {
        const string FramesFolder = "Assets/Mock/Resources/MaidFrames";
        const string AnimFolder = "Assets/Mock/Resources/MaidAnim";
        const string ControllerPath = AnimFolder + "/Maid.controller";
        const float Fps = 60f;
        const float StillFrames = 12f; // 1枚絵だけの動き（ジャンプなど）をクリップ上で見せる長さ

        /// <summary>クリップのまとめ方。ここに書いた順でクリップの中に並ぶ。</summary>
        static readonly (string clip, string[] moves)[] Groups =
        {
            ("Maid_Idle", new[] { "Idle" }),
            ("Maid_Run", new[] { "Run" }),
            ("Maid_Move", new[] { "Dash", "JumpUp", "Fall", "Skid", "Land" }),
            ("Maid_Light", new[] { "弱・斬り上げ", "弱・片手薙ぎ", "弱・横一文字" }),
            ("Maid_Medium", new[] { "中・袈裟斬り", "中・袈裟斬り・戻り", "中・踏み込み薙ぎ", "中・旋回斬り上げ", "中・跳び縦回転（締め）", "中・打ち上げ",
                "中・逆袈裟", "中・薙ぎ払い（締め）", "中・予備の絵" }),
            ("Maid_Heavy", new[] { "強・大上段", "強・氷華旋風（締め）", "下強・氷柱昇り" }),
            ("Maid_Air", new[] { "空中弱・小突き", "空中弱・小振り", "空中中・横振り", "空中中・振り上げ", "空中中・縦回転（締め）", "空中強・断氷" }),
            ("Maid_Plunge", new[] { "空中中・落下突き", "落下突き・着地", "兜割り・氷墜", "兜割り・氷砕" }),
            ("Maid_Skill", new[] { "氷結陣" }),
            ("Maid_Super", new[] { "必殺技" }),
        };

        [System.Serializable] sealed class Entry { public string id; public string move; public float frame; public float show = -1f; public float hold; public float Show => show >= 0f ? show : frame; }
        [System.Serializable] sealed class EntryList { public Entry[] items; }

        [MenuItem("Dead or Die/Mock/メイドのAnimationを作り直す")]
        public static void Build()
        {
            var json = File.ReadAllText(FramesFolder + "/frames.json");
            var list = JsonUtility.FromJson<EntryList>("{\"items\":" + json + "}");
            var totals = MoveTotals();

            // 技名ごとにキーをまとめる
            var byMove = new Dictionary<string, List<Entry>>();
            foreach (var e in list.items)
            {
                if (!byMove.TryGetValue(e.move, out var l)) byMove[e.move] = l = new List<Entry>();
                l.Add(e);
            }

            if (!AssetDatabase.IsValidFolder(AnimFolder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(AnimFolder).Replace('\\', '/'), Path.GetFileName(AnimFolder));

            var clips = new List<AnimationClip>();
            var used = new HashSet<string>();
            foreach (var (name, moves) in Groups)
            {
                var sections = new List<(string move, List<Entry> keys, float length)>();
                foreach (var move in moves)
                {
                    if (!byMove.TryGetValue(move, out var keys)) { Debug.LogWarning($"[MockAnimBuilder] {name}: 「{move}」の絵がありません"); continue; }
                    used.Add(move);
                    keys.Sort((a, b) => a.frame.CompareTo(b.frame));
                    sections.Add((move, keys, Length(move, keys, totals)));
                }
                var clip = WriteClip(AnimFolder + "/" + name + ".anim", sections, loop: name == "Maid_Idle" || name == "Maid_Run");
                if (clip != null) clips.Add(clip);
            }
            foreach (var move in byMove.Keys)
                if (!used.Contains(move)) Debug.LogWarning($"[MockAnimBuilder] 「{move}」はどのクリップにも入っていません。Groups に足してください");

            WriteController(clips);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MockAnimBuilder] AnimationClip {clips.Count} 本と {ControllerPath} を作りました");
        }

        /// <summary>1つの技・動きがクリップの中で占めるフレーム数。</summary>
        static float Length(string move, List<Entry> keys, Dictionary<string, int> totals)
        {
            float last = keys[keys.Count - 1].frame;
            if (move == "Run") return keys.Count;
            if (keys[keys.Count - 1].hold > 0f) return last + keys[keys.Count - 1].hold; // コマごとに長さが違う動きは、最後のコマの長さを書いておく
            if (keys[0].id.StartsWith("loco_"))
                return keys.Count > 1 ? last + (last - keys[keys.Count - 2].frame) : StillFrames; // 最後のコマも他と同じ長さだけ見せる
            return totals.TryGetValue(move, out var t) ? Mathf.Max(t, last + 1f) : last + 1f;
        }

        static AnimationClip WriteClip(string path, List<(string move, List<Entry> keys, float length)> sections, bool loop)
        {
            var refs = new List<ObjectReferenceKeyframe>();
            var marks = new List<AnimationEvent>();
            Sprite last = null;
            float start = 0f;
            foreach (var (move, keys, length) in sections)
            {
                marks.Add(new AnimationEvent
                {
                    time = start / Fps, functionName = MockClipSections.EventName, stringParameter = move,
                    messageOptions = SendMessageOptions.DontRequireReceiver
                });
                foreach (var k in keys)
                {
                    var sp = AssetDatabase.LoadAssetAtPath<Sprite>(FramesFolder + "/" + k.id + ".png");
                    if (sp == null) { Debug.LogWarning($"[MockAnimBuilder] {k.id}.png がありません"); continue; }
                    refs.Add(new ObjectReferenceKeyframe { time = (start + k.Show) / Fps, value = sp });
                    last = sp;
                }
                start += length;
            }
            if (last == null) return null;
            // 最後のコマをクリップの終わりまで出し続けるための止めキー（途中の技は、次の技の先頭のキーまで表示され続ける）。
            // スプライトのキーは最後のキーから1コマ分表示されるので、止めキーは終わりの1コマ手前に置く
            if ((start - 1f) / Fps > refs[refs.Count - 1].time + 0.0001f)
                refs.Add(new ObjectReferenceKeyframe { time = (start - 1f) / Fps, value = last });

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = Fps;
            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, refs.ToArray());
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, marks.ToArray());
            if (isNew) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>ステート名はクリップ名と同じにする（MockClipSections がそれを頼りに引く）。</summary>
        static void WriteController(List<AnimationClip> clips)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            for (int i = 0; i < clips.Count; i++)
            {
                var s = sm.AddState(clips[i].name, new Vector3(300f, i * 60f));
                s.motion = clips[i];
                s.writeDefaultValues = false;
                if (i == 0) sm.defaultState = s;
            }
            EditorUtility.SetDirty(ctrl);
        }

        /// <summary>メイドの技セットから、技名 → 全体フレーム数 を集める。</summary>
        static Dictionary<string, int> MoveTotals()
        {
            var result = new Dictionary<string, int>();
            var set = MockMoveSet.CreateMaid();
            void Add(MockMove m)
            {
                if (m != null && !string.IsNullOrEmpty(m.Name) && m.Total > 0) result[m.Name] = m.Total;
            }
            Add(set.Skill);
            Add(set.Super);
            var edges = typeof(MockMoveSet).GetField("edges", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(set) as IDictionary;
            if (edges != null)
                foreach (DictionaryEntry e in edges)
                {
                    Add(e.Key as MockMove);
                    foreach (DictionaryEntry to in (IDictionary)e.Value) Add(to.Value as MockMove);
                }
            return result;
        }
    }
}
