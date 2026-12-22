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
    /// Resources/MaidFrames の一枚絵から、技ごとの AnimationClip（60fps のスプライトのコマ送り）と
    /// それを並べた AnimatorController を作る。
    /// 再生する時刻はゲーム側（60F の技フレーム）が決めるので、遷移は張らずにステートだけを置く。
    /// </summary>
    public static class MockAnimBuilder
    {
        const string FramesFolder = "Assets/Mock/Resources/MaidFrames";
        const string AnimFolder = "Assets/Mock/Resources/MaidAnim";
        const string ControllerPath = AnimFolder + "/Maid.controller";
        const float Fps = 60f;

        [System.Serializable] sealed class Entry { public string id; public string move; public float frame; }
        [System.Serializable] sealed class EntryList { public Entry[] items; }

        [MenuItem("Dead or Die/Mock/メイドのAnimationを作り直す")]
        public static void Build()
        {
            var json = File.ReadAllText(FramesFolder + "/frames.json");
            var list = JsonUtility.FromJson<EntryList>("{\"items\":" + json + "}");
            var totals = MoveTotals();

            // 技名ごとにキーをまとめる（出てきた順を保つ）
            var order = new List<string>();
            var byMove = new Dictionary<string, List<Entry>>();
            foreach (var e in list.items)
            {
                if (!byMove.TryGetValue(e.move, out var l))
                {
                    byMove[e.move] = l = new List<Entry>();
                    order.Add(e.move);
                }
                l.Add(e);
            }

            if (!AssetDatabase.IsValidFolder(AnimFolder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(AnimFolder).Replace('\\', '/'), Path.GetFileName(AnimFolder));

            var clips = new List<(string state, AnimationClip clip)>();
            foreach (var move in order)
            {
                var keys = byMove[move];
                keys.Sort((a, b) => a.frame.CompareTo(b.frame));
                bool loco = keys[0].id.StartsWith("loco_");
                string file = loco ? (move == "Run" ? "loco_Run" : keys[0].id) : keys[0].id.Split('_')[0];
                float last = keys[keys.Count - 1].frame;
                float end = loco
                    ? (move == "Run" ? keys.Count : keys.Count > 1 ? last + (last - keys[keys.Count - 2].frame) : 1f) // 最後のコマも他と同じ長さだけ見せる
                    : (totals.TryGetValue(move, out var t) ? Mathf.Max(t, last + 1f) : last + 1f);
                var clip = WriteClip(AnimFolder + "/" + file + ".anim", keys, end, loop: loco);
                if (clip != null) clips.Add((move, clip));
            }

            WriteController(clips);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MockAnimBuilder] AnimationClip {clips.Count} 本と {ControllerPath} を作りました");
        }

        static AnimationClip WriteClip(string path, List<Entry> keys, float endFrame, bool loop)
        {
            var refs = new List<ObjectReferenceKeyframe>();
            Sprite last = null;
            foreach (var k in keys)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(FramesFolder + "/" + k.id + ".png");
                if (sp == null) { Debug.LogWarning($"[MockAnimBuilder] {k.id}.png がありません"); continue; }
                refs.Add(new ObjectReferenceKeyframe { time = k.frame / Fps, value = sp });
                last = sp;
            }
            if (last == null) return null;
            // 最後のコマを技の終わりまで出し続けるための止めキー。
            // スプライトのキーは最後のキーから1コマ分表示されるので、止めキーは終わりの1コマ手前に置く（クリップの長さ＝技の全体フレーム）
            if ((endFrame - 1f) / Fps > refs[refs.Count - 1].time + 0.0001f)
                refs.Add(new ObjectReferenceKeyframe { time = (endFrame - 1f) / Fps, value = last });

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
            if (isNew) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        static void WriteController(List<(string state, AnimationClip clip)> clips)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            int moveRow = 0, locoRow = 0;
            foreach (var (state, clip) in clips)
            {
                bool loco = clip.name.StartsWith("loco_");
                var pos = loco
                    ? new Vector3(-300f, locoRow++ * 60f)
                    : new Vector3(300f + (moveRow / 12) * 260f, (moveRow++ % 12) * 60f);
                var s = sm.AddState(state, pos);
                s.motion = clip;
                s.writeDefaultValues = false;
                if (state == "Idle") sm.defaultState = s;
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
