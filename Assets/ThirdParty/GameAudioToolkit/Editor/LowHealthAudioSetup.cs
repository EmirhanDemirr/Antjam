using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameAudioToolkit.Editor
{
    /// <summary>Creates Resources/LowHealthAudio.asset and fills in clips found by name (heart, beep, tinnitus).</summary>
    public static class LowHealthAudioSetup
    {
        [MenuItem("Tools/Game Audio/Create Low Health Audio Settings…")]
        static void CreateFromMenu()
        {
            var abs = EditorUtility.OpenFolderPanel("Folder with the heartbeat / beep / tinnitus clips", Application.dataPath, "");
            if (string.IsNullOrEmpty(abs)) return;
            var clipsFolder = ToProjectPath(abs);
            if (clipsFolder == null) { EditorUtility.DisplayDialog("Low Health Audio", "Pick a folder inside this project's Assets.", "OK"); return; }
            var settings = Create(clipsFolder, out string path);
            if (settings != null)
            {
                Selection.activeObject = settings;
                EditorGUIUtility.PingObject(settings);
                EditorUtility.DisplayDialog("Low Health Audio", "Created " + path + "\n\n" + Summary(settings), "OK");
            }
        }

        /// <summary>Batch mode: -executeMethod GameAudioToolkit.Editor.LowHealthAudioSetup.CreateFromCommandLine -gaClips Assets/…</summary>
        public static void CreateFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string clips = null;
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-gaClips") clips = args[i + 1];
            if (clips == null) throw new ArgumentException("missing -gaClips <Assets/… folder>");
            var s = Create(clips, out string path);
            Debug.Log("[GameAudio] LowHealthAudioSetup: " + (s != null ? path + "\n" + Summary(s) : "failed"));
        }

        /// <summary>
        /// Creates (or reuses) &lt;parent of clipsFolder&gt;/Resources/LowHealthAudio.asset and assigns clips whose
        /// names contain "heart", "beep"/"monitor" and "tinnit". Never overwrites an existing asset's clips that are set.
        /// </summary>
        public static LowHealthAudioSettings Create(string clipsFolder, out string assetPath)
        {
            clipsFolder = clipsFolder.TrimEnd('/');
            var parent = Path.GetDirectoryName(clipsFolder)?.Replace('\\', '/');
            // Assets/X/SFX/LowHealth -> Assets/X/Resources
            while (parent != null && parent != "Assets" && Path.GetFileName(parent) == "SFX") parent = Path.GetDirectoryName(parent)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent)) parent = "Assets";
            var resources = parent + "/Resources";
            if (!AssetDatabase.IsValidFolder(resources)) AssetDatabase.CreateFolder(parent, "Resources");
            assetPath = resources + "/" + LowHealthAudioSettings.DefaultResourcesName + ".asset";

            var settings = AssetDatabase.LoadAssetAtPath<LowHealthAudioSettings>(assetPath);
            bool created = settings == null;
            if (created) settings = ScriptableObject.CreateInstance<LowHealthAudioSettings>();

            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { clipsFolder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                var n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (n.Contains("heart") && settings.heartbeat == null) settings.heartbeat = clip;
                else if ((n.Contains("beep") || n.Contains("monitor")) && settings.monitorBeep == null) settings.monitorBeep = clip;
                else if (n.Contains("tinnit") && settings.tinnitus == null) settings.tinnitus = clip;
            }

            if (created) AssetDatabase.CreateAsset(settings, assetPath);
            else EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        static string Summary(LowHealthAudioSettings s)
        {
            string N(UnityEngine.Object o) => o != null ? o.name : "(not found)";
            return $"heartbeat: {N(s.heartbeat)}\nmonitor beep: {N(s.monitorBeep)}\ntinnitus: {N(s.tinnitus)}";
        }

        static string ToProjectPath(string abs)
        {
            abs = abs.Replace('\\', '/');
            var data = Application.dataPath.Replace('\\', '/');
            if (!abs.StartsWith(data)) return null;
            return "Assets" + abs.Substring(data.Length);
        }
    }
}
