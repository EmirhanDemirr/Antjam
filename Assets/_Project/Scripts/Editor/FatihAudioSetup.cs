using System.Collections.Generic;
using System.IO;
using System.Linq;
using Antjam.Audio;
using GameAudioToolkit;
using UnityEditor;
using UnityEngine;

namespace Antjam.EditorTools
{
    /// <summary>
    /// Tools > Fatih > Ses Kurulumu: makes (or refreshes) the audio assets from what is in the audio folders.
    ///   - Resources/FlightAudioSettings and Resources/GameAudioLibrary, if missing;
    ///   - one AudioEvent per sound in Audio/SFX and Audio/Music: files that differ only by a number at the end
    ///     (wing_flap_01, wing_flap_02) become the variations of one event, whose id is the name without the number;
    ///   - import settings for the clips (music streams, short sounds are decompressed on load).
    /// Safe to run again and again: existing events keep their levels, only their clip lists are brought up to date.
    /// Touches nothing outside Assets/_Project/Audio.
    /// </summary>
    public static class FatihAudioSetup
    {
        const string AudioRoot = "Assets/_Project/Audio";
        const string ResourcesFolder = AudioRoot + "/Resources";
        const string EventsFolder = AudioRoot + "/Events";
        const string SfxFolder = AudioRoot + "/SFX";
        const string MusicFolder = AudioRoot + "/Music";

        [MenuItem("Tools/Fatih/Ses Kurulumu (yenile)")]
        public static void Run()
        {
            string report = RunSilently();
            Debug.Log("[FatihAudioSetup] " + report);
        }

        public static string RunSilently()
        {
            EnsureFolder(ResourcesFolder);
            EnsureFolder(EventsFolder);

            var settings = AssetDatabase.LoadAssetAtPath<FlightAudioSettings>(ResourcesFolder + "/" + FlightAudioSettings.ResourcesName + ".asset");
            bool madeSettings = false;
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<FlightAudioSettings>();
                AssetDatabase.CreateAsset(settings, ResourcesFolder + "/" + FlightAudioSettings.ResourcesName + ".asset");
                madeSettings = true;
            }

            var library = AssetDatabase.LoadAssetAtPath<AudioEventLibrary>(ResourcesFolder + "/" + AudioEventLibrary.DefaultResourcesName + ".asset");
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioEventLibrary>();
                AssetDatabase.CreateAsset(library, ResourcesFolder + "/" + AudioEventLibrary.DefaultResourcesName + ".asset");
            }

            int created = 0, updated = 0, clipCount = 0;
            foreach (var folder in new[] { SfxFolder, MusicFolder })
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                bool music = folder == MusicFolder;
                var clips = AssetDatabase.FindAssets("t:AudioClip", new[] { folder })
                    .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                    .Select(path => AssetDatabase.LoadAssetAtPath<AudioClip>(path)).Where(c => c != null).ToList();
                clipCount += clips.Count;
                foreach (var clip in clips) ImportSettings(clip, music);

                foreach (var group in clips.GroupBy(c => ClipNameUtility.GetStem(c.name).ToLowerInvariant()))
                {
                    string id = group.Key;
                    if (string.IsNullOrEmpty(id)) continue;
                    string path = EventsFolder + "/" + id + ".asset";
                    var e = AssetDatabase.LoadAssetAtPath<AudioEvent>(path);
                    var list = group.OrderBy(c => c.name).ToArray();
                    if (e == null)
                    {
                        e = ScriptableObject.CreateInstance<AudioEvent>();
                        e.clips = list;
                        bool loop = music || ClipNameUtility.LooksLikeLoop(id);
                        e.loop = loop;
                        e.spatialBlend = music || id.StartsWith("ui_") || id.StartsWith("craft_") || id.StartsWith("wing_") ? 0f : 1f;
                        e.volumeMin = music ? 0.8f : 0.85f; e.volumeMax = music ? 0.8f : 1f;
                        if (!loop) { e.pitchMinSemitones = -0.7f; e.pitchMaxSemitones = 0.7f; }
                        e.maxDistance = 60f; e.minDistance = 3f;
                        AssetDatabase.CreateAsset(e, path);
                        created++;
                    }
                    else if (!SameClips(e.clips, list))
                    {
                        e.clips = list;
                        EditorUtility.SetDirty(e);
                        updated++;
                    }
                    if (library.Find(id) != e) { library.Add(id, e); EditorUtility.SetDirty(library); }
                }
            }

            // forget entries whose event was deleted
            int before = library.entries.Count;
            library.entries.RemoveAll(x => x == null || x.audioEvent == null);
            if (library.entries.Count != before) EditorUtility.SetDirty(library);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"clips={clipCount} eventsCreated={created} eventsUpdated={updated} libraryEntries={library.entries.Count} settingsCreated={madeSettings}";
        }

        static bool SameClips(AudioClip[] a, AudioClip[] b)
        {
            if (a == null || a.Length != b.Length) return false;
            var set = new HashSet<AudioClip>(a);
            return b.All(set.Contains);
        }

        static void ImportSettings(AudioClip clip, bool music)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
            if (importer == null) return;
            var want = importer.defaultSampleSettings;
            bool isLong = music || clip.length > 8f;
            var loadType = isLong ? AudioClipLoadType.Streaming : clip.length > 2f ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            bool changed = false;
            if (want.loadType != loadType) { want.loadType = loadType; changed = true; }
            if (want.compressionFormat != AudioCompressionFormat.Vorbis) { want.compressionFormat = AudioCompressionFormat.Vorbis; changed = true; }
            float quality = isLong ? 0.7f : 0.8f;
            if (Mathf.Abs(want.quality - quality) > 0.01f) { want.quality = quality; changed = true; }
            if (!changed) return;
            importer.defaultSampleSettings = want;
            importer.SaveAndReimport();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
