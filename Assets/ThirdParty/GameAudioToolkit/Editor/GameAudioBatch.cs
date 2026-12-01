using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GameAudioToolkit.Editor
{
    /// <summary>
    /// Command-line helpers (Unity -batchmode -executeMethod …) so assets can be set up without opening the editor.
    ///   -executeMethod GameAudioToolkit.Editor.GameAudioBatch.CreateEvent
    ///      -gaClip Assets/…/clip.wav  -gaId music_x  [-gaMusic] [-gaLoop] [-gaBpm 120] [-gaLibrary Assets/…/Resources]
    /// Creates (never overwrites) an AudioEvent next to the clip, adds it to the GameAudioLibrary in the given
    /// Resources folder (created if missing), and for -gaMusic sets the clip to stream (Vorbis, quality 0.7).
    /// </summary>
    public static class GameAudioBatch
    {
        public static void CreateEvent()
        {
            var a = Environment.GetCommandLineArgs();
            string Arg(string name) { for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1]; return null; }
            bool Flag(string name) => Array.IndexOf(a, name) >= 0;

            var clipPath = Arg("-gaClip") ?? throw new ArgumentException("missing -gaClip");
            var id = Arg("-gaId") ?? Path.GetFileNameWithoutExtension(clipPath);
            bool music = Flag("-gaMusic");
            float bpm = float.TryParse(Arg("-gaBpm"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var b) ? b : 0f;
            var libFolder = Arg("-gaLibrary");

            if (music && AssetImporter.GetAtPath(clipPath) is AudioImporter imp)
            {
                var s = imp.defaultSampleSettings;
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip == null) throw new ArgumentException("not an AudioClip: " + clipPath);

            var eventPath = Path.GetDirectoryName(clipPath).Replace('\\', '/') + "/" + id + ".asset";
            var e = AssetDatabase.LoadAssetAtPath<AudioEvent>(eventPath);
            if (e == null)
            {
                e = AudioEvent.Create(clip);
                e.loop = Flag("-gaLoop");
                if (music) { e.spatialBlend = 0f; e.avoidRepeat = 0; e.priority = 0; }
                e.bpm = bpm;
                AssetDatabase.CreateAsset(e, eventPath);
                Debug.Log($"[GameAudio] Created {eventPath} (loop {e.loop}, bpm {e.bpm})");
            }
            else Debug.Log($"[GameAudio] {eventPath} already exists, left unchanged.");

            if (!string.IsNullOrEmpty(libFolder))
            {
                libFolder = libFolder.TrimEnd('/');
                if (!AssetDatabase.IsValidFolder(libFolder))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(libFolder).Replace('\\', '/'), Path.GetFileName(libFolder));
                var libPath = libFolder + "/" + AudioEventLibrary.DefaultResourcesName + ".asset";
                var lib = AssetDatabase.LoadAssetAtPath<AudioEventLibrary>(libPath);
                if (lib == null) { lib = ScriptableObject.CreateInstance<AudioEventLibrary>(); AssetDatabase.CreateAsset(lib, libPath); }
                if (!lib.Contains(id)) { lib.Add(id, e); EditorUtility.SetDirty(lib); Debug.Log($"[GameAudio] Added '{id}' to {libPath}"); }
                else Debug.Log($"[GameAudio] '{id}' already in {libPath}");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>-executeMethod GameAudioToolkit.Editor.GameAudioBatch.CreateRealitySettings -gaResources Assets/…/Resources</summary>
        public static void CreateRealitySettings()
        {
            var a = Environment.GetCommandLineArgs();
            string folder = null;
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-gaResources") folder = a[i + 1];
            if (folder == null) throw new ArgumentException("missing -gaResources");
            Debug.Log("[GameAudio] " + CreateRealitySettingsIn(folder));
        }

        [MenuItem("Tools/Game Audio/Create Reality Audio Settings…")]
        static void CreateRealitySettingsMenu()
        {
            var abs = EditorUtility.OpenFolderPanel("Resources folder for RealityAudio.asset", Application.dataPath, "");
            if (string.IsNullOrEmpty(abs)) return;
            var data = Application.dataPath.Replace('\\', '/');
            abs = abs.Replace('\\', '/');
            if (!abs.StartsWith(data) || Path.GetFileName(abs) != "Resources")
            {
                EditorUtility.DisplayDialog("Reality Audio", "Pick a folder named 'Resources' inside Assets.", "OK");
                return;
            }
            EditorUtility.DisplayDialog("Reality Audio", CreateRealitySettingsIn("Assets" + abs.Substring(data.Length)), "OK");
        }

        static string CreateRealitySettingsIn(string folder)
        {
            folder = folder.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
            var path = folder + "/" + RealityAudioSettings.DefaultResourcesName + ".asset";
            if (AssetDatabase.LoadAssetAtPath<RealityAudioSettings>(path) != null) return path + " already exists, left unchanged.";
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<RealityAudioSettings>(), path);
            AssetDatabase.SaveAssets();
            return "Created " + path;
        }
    }
}
