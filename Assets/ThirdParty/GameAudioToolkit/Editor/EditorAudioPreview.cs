using UnityEditor;
using UnityEngine;

namespace GameAudioToolkit.Editor
{
    /// <summary>Plays an AudioEvent in Edit mode through a hidden AudioSource (randomized like at runtime).</summary>
    public static class EditorAudioPreview
    {
        static AudioSource s_source;
        static readonly ClipSelector s_selector = new ClipSelector(new SystemRandomSource());
        static readonly IRandomSource s_random = new SystemRandomSource();

        public static AudioClip LastClip { get; private set; }

        public static void Play(AudioEvent e)
        {
            if (e == null || e.ValidClipCount == 0) return;
            if (EditorUtility.audioMasterMute) Debug.Log("[GameAudio] Preview: the Game view 'Mute Audio' toggle is on, you won't hear anything.");
            var clips = new System.Collections.Generic.List<AudioClip>();
            foreach (var c in e.clips) if (c != null) clips.Add(c);
            var clip = clips[s_selector.Next(clips.Count, e.avoidRepeat)];

            var s = GetSource();
            s.Stop();
            s.clip = clip;
            s.volume = AudioMath.RandomBetween(s_random, e.volumeMin, e.volumeMax);
            s.pitch = AudioMath.SemitonesToPitch(AudioMath.RandomBetween(s_random, e.pitchMinSemitones, e.pitchMaxSemitones));
            s.loop = e.loop;
            s.spatialBlend = 0f;
            s.outputAudioMixerGroup = e.mixerGroup;
            s.Play();
            LastClip = clip;
        }

        public static void Stop() { if (s_source != null) s_source.Stop(); }

        public static bool IsPlaying => s_source != null && s_source.isPlaying;

        static AudioSource GetSource()
        {
            if (s_source == null)
            {
                var go = EditorUtility.CreateGameObjectWithHideFlags("[GameAudio] Preview", HideFlags.HideAndDontSave, typeof(AudioSource));
                s_source = go.GetComponent<AudioSource>();
                s_source.playOnAwake = false;
            }
            return s_source;
        }
    }
}
