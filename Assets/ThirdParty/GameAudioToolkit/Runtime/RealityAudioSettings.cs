using System;
using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>How the mix sounds at one disobedience level.</summary>
    [Serializable]
    public class RealityLevel
    {
        public string note;
        [Header("Reality layer (lab) volumes")]
        [Range(0f, 1f)] public float labAmbience;
        [Range(0f, 1f)] public float labVoices;
        [Header("Simulation music")]
        [Range(0f, 1f)] public float musicVolume = 1f;
        [Tooltip("Constant grit on the music (AudioDistortionFilter).")]
        [Range(0f, 1f)] public float musicDistortion;
        [Tooltip("Detuned / unstable feel (AudioChorusFilter).")]
        [Range(0f, 1f)] public float musicWobble;
        [Tooltip("Thins the music out like a small speaker. 10 = off.")]
        [Range(10f, 3000f)] public float musicHighpassHz = 10f;
        [Header("Glitches")]
        [Tooltip("Random glitch every x..y seconds. (0,0) = no automatic glitches.")]
        public Vector2 glitchEverySeconds;

        public RealityLevel Clone() => (RealityLevel)MemberwiseClone();
    }

    /// <summary>
    /// "Reality bleed": the more the player disobeys the eye, the more the simulation's sound breaks and the
    /// lab behind it leaks through. Save as Resources/RealityAudio.asset; RealityAudio.SetDisobedience(n) finds it.
    /// </summary>
    [CreateAssetMenu(menuName = "Game Audio/Reality Audio Settings", fileName = RealityAudioSettings.DefaultResourcesName, order = 21)]
    public class RealityAudioSettings : ScriptableObject
    {
        public const string DefaultResourcesName = "RealityAudio";

        [Header("Reality layer clips (loops)")]
        [Tooltip("Lab room tone: fans, equipment hum, monitor beeps.")]
        public AudioClip labAmbience;
        [Tooltip("Muffled, unintelligible human speech.")]
        public AudioClip labVoices;
        [Tooltip("Short one-shots played on each glitch (static bursts, relay clicks, electrode zaps). Optional.")]
        public AudioClip[] glitchSounds = new AudioClip[0];
        [Range(0f, 1f)] public float glitchSoundVolume = 0.6f;

        [Header("Levels: 0 = obedient … last = collapse")]
        public RealityLevel[] levels = DefaultLevels();
        [Tooltip("Seconds to blend from one level to the next.")]
        [Min(0f)] public float levelChangeSeconds = 2f;

        [Header("Glitch")]
        [Tooltip("Glitch length range (seconds).")]
        public Vector2 glitchDuration = new Vector2(0.08f, 0.3f);
        [Tooltip("Music speed/pitch at the bottom of a glitch (0.5 = an octave down).")]
        [Range(0.05f, 1f)] public float glitchPitchDip = 0.5f;
        [Range(0f, 1f)] public float glitchDistortion = 0.7f;

        [Header("Collapse (last level)")]
        [Tooltip("Tape-stop the music when the last level is reached.")]
        public bool collapseTapeStop = true;
        [Min(0.01f)] public float collapseSeconds = 3f;
        [Range(0.05f, 1f)] public float collapseEndPitch = 0.2f;

        public static RealityLevel[] DefaultLevels() => new[]
        {
            new RealityLevel { note = "0: obedient — clean simulation" },
            new RealityLevel { note = "1: first disobedience — rare glitches", glitchEverySeconds = new Vector2(6f, 12f) },
            new RealityLevel { note = "2: lab bleeds through", labAmbience = 0.35f, labVoices = 0.2f, musicVolume = 0.85f,
                               musicDistortion = 0.12f, musicWobble = 0.3f, musicHighpassHz = 120f, glitchEverySeconds = new Vector2(3f, 6f) },
            new RealityLevel { note = "3: collapse — only the lab is left", labAmbience = 1f, labVoices = 0.7f, musicVolume = 0f,
                               musicDistortion = 0.5f, musicWobble = 0.6f, musicHighpassHz = 400f, glitchEverySeconds = new Vector2(0.8f, 2f) },
        };
    }
}
