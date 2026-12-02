using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// Maps string ids ("footstep", "door_open") to AudioEvents so gameplay code needs no asset references.
    /// Found automatically if saved as Assets/Resources/GameAudioLibrary.asset (or assign it to GameAudio.Library).
    /// </summary>
    [CreateAssetMenu(menuName = "Game Audio/Audio Event Library", fileName = AudioEventLibrary.DefaultResourcesName, order = 1)]
    public class AudioEventLibrary : ScriptableObject
    {
        public const string DefaultResourcesName = "GameAudioLibrary";

        [Serializable]
        public class Entry
        {
            [Tooltip("Id used in code. If empty, the AudioEvent's asset name is used.")]
            public string id;
            public AudioEvent audioEvent;
        }

        public List<Entry> entries = new List<Entry>();

        Dictionary<string, AudioEvent> _lookup;

        /// <summary>Find by id (case-insensitive). Falls back to matching the AudioEvent asset name. Null if not found.</summary>
        public AudioEvent Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_lookup == null) Rebuild();
            _lookup.TryGetValue(id, out var e);
            return e;
        }

        public bool Contains(string id) { return Find(id) != null; }

        /// <summary>Add or replace an entry at runtime/editor time.</summary>
        public void Add(string id, AudioEvent audioEvent)
        {
            if (audioEvent == null) return;
            if (string.IsNullOrEmpty(id)) id = audioEvent.name;
            entries.RemoveAll(x => x != null && string.Equals(EntryId(x), id, StringComparison.OrdinalIgnoreCase));
            entries.Add(new Entry { id = id, audioEvent = audioEvent });
            _lookup = null;
        }

        static string EntryId(Entry e)
        {
            if (!string.IsNullOrEmpty(e.id)) return e.id.Trim();
            return e.audioEvent != null ? e.audioEvent.name : null;
        }

        void Rebuild()
        {
            _lookup = new Dictionary<string, AudioEvent>(StringComparer.OrdinalIgnoreCase);
            if (entries == null) return;
            foreach (var e in entries)
            {
                if (e == null || e.audioEvent == null) continue;
                string id = EntryId(e);
                if (!string.IsNullOrEmpty(id) && !_lookup.ContainsKey(id)) _lookup.Add(id, e.audioEvent);
            }
            // Asset-name fallback (only if the name isn't already used as an explicit id).
            foreach (var e in entries)
            {
                if (e == null || e.audioEvent == null) continue;
                if (!_lookup.ContainsKey(e.audioEvent.name)) _lookup.Add(e.audioEvent.name, e.audioEvent);
            }
        }

        void OnValidate() { _lookup = null; }
        void OnEnable() { _lookup = null; }
    }
}
