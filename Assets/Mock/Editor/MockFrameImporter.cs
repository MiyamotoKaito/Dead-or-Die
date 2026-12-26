using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeadOrDie.Mock.EditorTools
{
    /// <summary>
    /// Resources/RoboFrames の一枚絵を、足元をピボットにしたスプライトとして取り込む。
    /// ピボットは同じフォルダの frames.json に書いてある（画像の左下が 0,0）。ppu があればその絵だけの大きさになる。
    /// 「○○_glow」は絵○○に重ねる光で、縦横半分の大きさで置いてあり、同じピボットを使う。
    /// </summary>
    public sealed class MockFrameImporter : AssetPostprocessor
    {
        const string Folder = "Assets/Mock/Resources/RoboFrames/";
        const float PixelsPerUnit = 160f;
        const string GlowSuffix = "_glow";

        [System.Serializable] sealed class Entry { public string id; public float[] pivot; public float ppu; }
        [System.Serializable] sealed class EntryList { public Entry[] items; }

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            var id = Path.GetFileNameWithoutExtension(assetPath);
            bool isGlow = id.EndsWith(GlowSuffix);
            var entry = EntryFor(isGlow ? id.Substring(0, id.Length - GlowSuffix.Length) : id);
            float ppu = entry != null && entry.ppu > 0f ? entry.ppu : PixelsPerUnit;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = isGlow ? ppu * 0.5f : ppu;
            ti.mipmapEnabled = entry != null && entry.ppu > 0f; // 細かく描いた絵は縮めて映るので、ちらつかないようにする
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = entry?.pivot != null && entry.pivot.Length == 2 ? new Vector2(entry.pivot[0], entry.pivot[1]) : new Vector2(0.5f, 0f);
            ti.SetTextureSettings(settings);
        }

        static Entry EntryFor(string id)
        {
            var json = Path.Combine(Folder, "frames.json");
            if (!File.Exists(json)) return null;
            var list = JsonUtility.FromJson<EntryList>("{\"items\":" + File.ReadAllText(json) + "}");
            foreach (var e in list.items)
                if (e.id == id) return e;
            return null;
        }
    }
}
