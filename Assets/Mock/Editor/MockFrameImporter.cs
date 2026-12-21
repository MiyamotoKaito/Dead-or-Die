using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeadOrDie.Mock.EditorTools
{
    /// <summary>
    /// Resources/MaidFrames の一枚絵を、足元をピボットにしたスプライトとして取り込む。
    /// ピボットは同じフォルダの frames.json に書いてある（画像の左下が 0,0）。
    /// </summary>
    public sealed class MockFrameImporter : AssetPostprocessor
    {
        const string Folder = "Assets/Mock/Resources/MaidFrames/";
        const float PixelsPerUnit = 160f;

        [System.Serializable] sealed class Entry { public string id; public float[] pivot; }
        [System.Serializable] sealed class EntryList { public Entry[] items; }

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = PixelsPerUnit;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = PivotFor(Path.GetFileNameWithoutExtension(assetPath));
            ti.SetTextureSettings(settings);
        }

        static Vector2 PivotFor(string id)
        {
            var json = Path.Combine(Folder, "frames.json");
            if (!File.Exists(json)) return new Vector2(0.5f, 0f);
            var list = JsonUtility.FromJson<EntryList>("{\"items\":" + File.ReadAllText(json) + "}");
            foreach (var e in list.items)
                if (e.id == id && e.pivot != null && e.pivot.Length == 2) return new Vector2(e.pivot[0], e.pivot[1]);
            return new Vector2(0.5f, 0f);
        }
    }
}
