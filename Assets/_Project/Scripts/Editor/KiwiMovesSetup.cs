using System.IO;
using Antjam.Moves;
using UnityEditor;
using UnityEngine;

namespace Antjam.EditorTools
{
    /// <summary>Tools > Fatih > Mekanik Ayarları: makes Resources/KiwiMovesSettings if it is missing and selects it.</summary>
    public static class KiwiMovesSetup
    {
        const string Folder = "Assets/_Project/Data/Resources";

        [MenuItem("Tools/Fatih/Mekanik Ayarları (aç)")]
        public static void Open()
        {
            EnsureGlow();
            EnsureSoft();
            Selection.activeObject = Ensure();
        }

        [MenuItem("Tools/Fatih/Hayalet: en iyi koşuyu varsayılan yap")]
        public static void GhostMakeDefault()
        {
            if (!File.Exists(GhostRival.FilePath)) { Debug.LogWarning("[GhostRival] Kayıtlı koşu yok: önce oyunu bir kez bitir. (" + GhostRival.FilePath + ")"); return; }
            EnsureFolder();
            string target = Folder + "/" + GhostRival.DefaultResourcesName + ".json";
            File.Copy(GhostRival.FilePath, target, true);
            AssetDatabase.ImportAsset(target);
            var run = GhostRival.Load();
            Debug.Log("[GhostRival] Varsayılan hayalet yazıldı: " + target + (run != null ? " (" + run.duration.ToString("0") + " sn, " + run.time.Count + " örnek)" : ""));
        }

        [MenuItem("Tools/Fatih/Hayalet: bu bilgisayardaki kaydı sil")]
        public static void GhostDeleteLocal()
        {
            if (File.Exists(GhostRival.FilePath)) File.Delete(GhostRival.FilePath);
            Debug.Log("[GhostRival] Yerel kayıt silindi: " + GhostRival.FilePath);
        }

        /// <summary>
        /// The glowing material of the move effects (additive, soft round dot). Made once and kept as an asset so
        /// that its shader is part of a build; the dot texture lives inside the material file (no image file).
        /// </summary>
        public static Material EnsureGlow() { return EnsureDot(MovesFx.GlowResourcesName, "Legacy Shaders/Particles/Additive"); }

        /// <summary>The same soft dot, alpha-blended instead of additive: dust and smoke.</summary>
        public static Material EnsureSoft() { return EnsureDot(MovesFx.SoftResourcesName, "Legacy Shaders/Particles/Alpha Blended"); }

        static Material EnsureDot(string name, string shaderName)
        {
            string path = Folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            EnsureFolder();
            var shader = Shader.Find(shaderName);
            if (shader == null) { Debug.LogWarning("[KiwiMovesSetup] Shader " + shaderName + " not found; the effects will use the plain material."); return null; }

            const int size = 64;
            var dot = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "GlowDot", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    byte v = (byte)Mathf.RoundToInt(255f * d * d * (3f - 2f * d));
                    pixels[y * size + x] = new Color32(v, v, v, v);
                }
            dot.SetPixels32(pixels);
            dot.Apply(true);

            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.AddObjectToAsset(dot, material);
            material.mainTexture = dot;
            if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        static void EnsureFolder()
        {
            if (AssetDatabase.IsValidFolder(Folder)) return;
            string parent = Path.GetDirectoryName(Folder).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, Path.GetFileName(Folder));
        }

        public static KiwiMovesSettings Ensure()
        {
            string path = Folder + "/" + KiwiMovesSettings.ResourcesName + ".asset";
            var settings = AssetDatabase.LoadAssetAtPath<KiwiMovesSettings>(path);
            if (settings != null) return settings;
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                string parent = Path.GetDirectoryName(Folder).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(Folder));
            }
            settings = ScriptableObject.CreateInstance<KiwiMovesSettings>();
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}
