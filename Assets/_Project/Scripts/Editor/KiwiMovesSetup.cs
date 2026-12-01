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
            Selection.activeObject = Ensure();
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
