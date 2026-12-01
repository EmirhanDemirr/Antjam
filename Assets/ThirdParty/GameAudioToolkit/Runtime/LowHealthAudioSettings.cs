using UnityEngine;

namespace GameAudioToolkit
{
    public enum HeartbeatRhythm
    {
        /// <summary>Heart rate rises from bpmAtThreshold to bpmAtZero as health drops.</summary>
        HeartRateFromHealth,
        /// <summary>Lock to the beat of the current GameAudio music (needs bpm on its AudioEvent); falls back to HeartRateFromHealth.</summary>
        FollowMusic,
    }

    /// <summary>
    /// Sound design for the "low health" state: muffled music, heartbeat, monitor beep, tinnitus.
    /// Save it as Resources/LowHealthAudio.asset (any Resources folder) and LowHealthAudio.SetHealth(...)
    /// finds it automatically — nothing has to be added to a scene.
    /// </summary>
    [CreateAssetMenu(menuName = "Game Audio/Low Health Audio Settings", fileName = LowHealthAudioSettings.DefaultResourcesName, order = 20)]
    public class LowHealthAudioSettings : ScriptableObject
    {
        public const string DefaultResourcesName = "LowHealthAudio";

        [Header("When")]
        [Tooltip("Effect starts when health drops below this fraction (0.3 = 30%).")]
        [Range(0.01f, 1f)] public float threshold = 0.3f;
        [Tooltip("Effect stops only when health rises above threshold + this, so it doesn't flicker while healing.")]
        [Range(0f, 0.3f)] public float exitHysteresis = 0.05f;

        [Header("Clips (any length: the first hit is found and cut automatically)")]
        public AudioClip heartbeat;
        public AudioClip monitorBeep;
        public AudioClip tinnitus;

        [Header("Rhythm")]
        public HeartbeatRhythm rhythm = HeartbeatRhythm.HeartRateFromHealth;
        [Tooltip("Heart rate at the threshold (30% health). Resting is 60-80, 100+ is tachycardia.")]
        [Range(40f, 220f)] public float bpmAtThreshold = 110f;
        [Tooltip("Heart rate at 0 health.")]
        [Range(40f, 220f)] public float bpmAtZero = 150f;
        [Tooltip("How fast the heart rate follows health changes (BPM per second).")]
        [Min(1f)] public float bpmChangePerSecond = 25f;
        [Tooltip("FollowMusic: the music tempo is doubled/halved into this range (e.g. 70 BPM music -> 140 heart).")]
        public Vector2 heartRangeForMusic = new Vector2(90f, 170f);

        [Header("Mix (linear 0..1)")]
        [Range(0f, 1f)] public float heartbeatVolume = 1f;
        [Range(0f, 1f)] public float monitorBeepVolume = 0.8f;
        [Tooltip("Beep every N heartbeats. 0 = never.")]
        [Range(0, 8)] public int beepEveryNthBeat = 1;
        [Tooltip("Seconds the beep is shifted against the heartbeat (negative = before; on a real ECG the R-wave comes just before the 'lub').")]
        [Range(-0.2f, 0.2f)] public float beepOffsetSeconds = 0f;
        [Tooltip("Heartbeat/beep volume at the threshold relative to full (they get louder as health drops).")]
        [Range(0f, 1f)] public float volumeAtThreshold = 0.7f;

        [Header("Tinnitus (looped, rings in then settles)")]
        [Range(0f, 1f)] public float tinnitusVolume = 0.5f;
        [Min(0f)] public float tinnitusAttackSeconds = 0.4f;
        [Tooltip("After the attack the ringing settles to this fraction over tinnitusSettleSeconds.")]
        [Range(0f, 1f)] public float tinnitusSustain = 0.4f;
        [Min(0f)] public float tinnitusSettleSeconds = 5f;
        [Tooltip("Crossfade used to make the tinnitus clip loop without a click.")]
        [Min(0f)] public float tinnitusLoopCrossfade = 1.5f;

        [Header("Music low-pass (muffled)")]
        [Tooltip("Cutoff at the threshold (Hz).")]
        [Range(100f, 22000f)] public float muffledCutoffHz = 800f;
        [Tooltip("Cutoff at 0 health (Hz).")]
        [Range(100f, 22000f)] public float criticalCutoffHz = 400f;
        [Range(1f, 3f)] public float lowpassResonance = 1f;
        [Tooltip("Seconds to go muffled ('suddenly').")]
        [Min(0f)] public float muffleSeconds = 0.3f;
        [Tooltip("Seconds to open up again after healing.")]
        [Min(0f)] public float recoverSeconds = 1.5f;

        [Header("Exit")]
        [Min(0f)] public float fadeOutSeconds = 1.5f;

        /// <summary>Inspector ⋮ menu: print where the transients are and which part will be used.</summary>
        [ContextMenu("Analyze transients (Console)")]
        public void AnalyzeToConsole()
        {
            Debug.Log(Describe(heartbeat, "Heartbeat") + "\n" + Describe(monitorBeep, "Monitor beep"));
        }

        static string Describe(AudioClip clip, string label)
        {
            if (clip == null) return label + ": (none)";
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) return $"{label}: can't read '{clip.name}' (set Load Type = Decompress On Load)";
            var mono = TransientDetector.ToMono(data, clip.channels);
            var s = TransientDetector.FirstHit(mono, clip.frequency);
            var sb = new System.Text.StringBuilder();
            sb.Append($"{label} '{clip.name}': {s.onsets.Count} transient(s) at ");
            for (int i = 0; i < s.onsets.Count && i < 16; i++) sb.Append(i == 0 ? "" : ", ").Append((s.onsets[i] * 1000).ToString("0")).Append(" ms");
            if (s.cycleSeconds > 0) sb.Append($"\n  cycle {s.cycleSeconds * 1000:0} ms = {60.0 / s.cycleSeconds:0.0} BPM in the file");
            if (s.IsValid) sb.Append($"\n  using {s.startSample * 1000.0 / clip.frequency:0}–{(s.startSample + s.lengthSamples) * 1000.0 / clip.frequency:0} ms, transient {s.preRollSeconds * 1000:0} ms after slice start");
            return sb.ToString();
        }
    }
}
