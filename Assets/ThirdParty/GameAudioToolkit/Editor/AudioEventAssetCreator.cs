using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GameAudioToolkit.Editor
{
    /// <summary>Plans and creates AudioEvent assets from clips grouped by name stem.</summary>
    public static class AudioEventAssetCreator
    {
        public class PlannedEvent
        {
            public string stem;
            public string assetPath;
            public List<AudioClip> clips = new List<AudioClip>();
            public bool alreadyExists;
        }

        public static List<PlannedEvent> Plan(IEnumerable<AudioClip> clips)
        {
            var byName = new Dictionary<string, AudioClip>();
            foreach (var c in clips) if (c != null && !byName.ContainsKey(c.name)) byName.Add(c.name, c);
            var plan = new List<PlannedEvent>();
            foreach (var group in ClipNameUtility.GroupByStem(byName.Keys))
            {
                var first = byName[group.Value[0]];
                string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(first))?.Replace('\\', '/') ?? "Assets";
                var p = new PlannedEvent { stem = group.Key, assetPath = folder + "/" + group.Key + ".asset" };
                p.clips.AddRange(group.Value.Select(n => byName[n]));
                p.alreadyExists = AssetDatabase.LoadAssetAtPath<Object>(p.assetPath) != null;
                plan.Add(p);
            }
            return plan;
        }

        /// <summary>Creates the planned assets (skips ones that already exist). Returns created events.</summary>
        public static List<AudioEvent> Create(List<PlannedEvent> plan)
        {
            var created = new List<AudioEvent>();
            // Note: Unity's Undo cannot undo asset creation, so the window asks for confirmation first.
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in plan)
                {
                    if (p.alreadyExists) continue;
                    var e = ScriptableObject.CreateInstance<AudioEvent>();
                    e.clips = p.clips.ToArray();
                    e.loop = ClipNameUtility.LooksLikeLoop(p.stem);
                    if (p.clips.Count > 1) { e.volumeMin = 0.85f; e.pitchMinSemitones = -1f; e.pitchMaxSemitones = 1f; }
                    AssetDatabase.CreateAsset(e, p.assetPath);
                    created.Add(e);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
            }
            return created;
        }
    }
}
