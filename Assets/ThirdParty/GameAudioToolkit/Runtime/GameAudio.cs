using System.Collections.Generic;
using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// One-line audio calls for gameplay code. Works with AudioEvent assets or string ids from the library.
    /// <code>
    /// GameAudio.Play(jumpEvent);                          // 2D
    /// GameAudio.Play("footstep", transform.position);     // 3D at a point
    /// var h = GameAudio.PlayLoop("engine", transform);    // follows the object
    /// h.Stop(0.5f);
    /// GameAudio.PlayMusic("level1", 2f);                  // crossfade
    /// </code>
    /// </summary>
    public static class GameAudio
    {
        static AudioEventLibrary s_library;
        static bool s_libraryLoaded;
        static readonly HashSet<string> s_warnedIds = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_library = null; s_libraryLoaded = false; s_warnedIds.Clear(); }

        /// <summary>
        /// Library used for string ids. Lookup order: value you assign here, AudioManager.library,
        /// then Resources/GameAudioLibrary (Assets/Resources/GameAudioLibrary.asset).
        /// </summary>
        public static AudioEventLibrary Library
        {
            get
            {
                if (s_library != null) return s_library;
                if (AudioManager.HasInstance && AudioManager.Instance.library != null) return AudioManager.Instance.library;
                if (!s_libraryLoaded)
                {
                    s_libraryLoaded = true;
                    s_library = Resources.Load<AudioEventLibrary>(AudioEventLibrary.DefaultResourcesName);
                }
                return s_library;
            }
            set { s_library = value; s_libraryLoaded = value != null; } // null = go back to auto-loading
        }

        /// <summary>Look up an event by id. Logs one warning per unknown id. Null if missing.</summary>
        public static AudioEvent Find(string id)
        {
            var lib = Library;
            var e = lib != null ? lib.Find(id) : null;
            if (e == null && s_warnedIds.Add(id ?? "<null>"))
            {
                Debug.LogWarning(lib == null
                    ? $"[GameAudio] No AudioEventLibrary found (looked for Resources/{AudioEventLibrary.DefaultResourcesName}). Can't play '{id}'."
                    : $"[GameAudio] No AudioEvent with id '{id}' in library '{lib.name}'.");
            }
            return e;
        }

        static AudioManager M
        {
            get
            {
                var m = AudioManager.Instance;
                if (m == null && !Application.isPlaying) Debug.LogWarning("[GameAudio] GameAudio only plays in Play mode. Use the AudioEvent inspector's Preview button in Edit mode.");
                return m;
            }
        }

        // ---------- one-shots (also loop if the event's loop flag is on)

        /// <summary>Play as 2D (ignores spatialBlend) — UI, player voice, stingers.</summary>
        public static AudioHandle Play(AudioEvent e) { var m = M; return m != null ? m.Play(e, null, null, false) : default; }
        /// <summary>Play at a world position (uses the event's spatialBlend / distances).</summary>
        public static AudioHandle Play(AudioEvent e, Vector3 position) { var m = M; return m != null ? m.Play(e, position, null, false) : default; }
        /// <summary>Play attached to a moving object (position updated every frame).</summary>
        public static AudioHandle Play(AudioEvent e, Transform follow) { var m = M; return m != null ? m.Play(e, null, follow, false) : default; }

        public static AudioHandle Play(string id) { return Play(Find(id)); }
        public static AudioHandle Play(string id, Vector3 position) { return Play(Find(id), position); }
        public static AudioHandle Play(string id, Transform follow) { return Play(Find(id), follow); }

        // ---------- loops (forced loop regardless of the event's loop flag). Keep the handle to stop it.

        public static AudioHandle PlayLoop(AudioEvent e) { var m = M; return m != null ? m.Play(e, null, null, true) : default; }
        public static AudioHandle PlayLoop(AudioEvent e, Vector3 position) { var m = M; return m != null ? m.Play(e, position, null, true) : default; }
        public static AudioHandle PlayLoop(AudioEvent e, Transform follow) { var m = M; return m != null ? m.Play(e, null, follow, true) : default; }

        public static AudioHandle PlayLoop(string id) { return PlayLoop(Find(id)); }
        public static AudioHandle PlayLoop(string id, Vector3 position) { return PlayLoop(Find(id), position); }
        public static AudioHandle PlayLoop(string id, Transform follow) { return PlayLoop(Find(id), follow); }

        // ---------- music (2 dedicated sources, crossfade)

        /// <summary>Crossfade to this music. Set loop on the event for looping music. Same music twice = ignored.</summary>
        public static void PlayMusic(AudioEvent e, float crossfadeSeconds = 1f) { var m = M; if (m != null) m.PlayMusic(e, crossfadeSeconds); }
        public static void PlayMusic(string id, float crossfadeSeconds = 1f) { PlayMusic(Find(id), crossfadeSeconds); }
        public static void StopMusic(float fadeSeconds = 1f) { if (AudioManager.HasInstance) AudioManager.Instance.StopMusic(fadeSeconds); }

        /// <summary>Stop all pooled sounds (not music).</summary>
        public static void StopAll(float fadeSeconds = 0f) { if (AudioManager.HasInstance) AudioManager.Instance.StopAll(fadeSeconds); }
    }
}
