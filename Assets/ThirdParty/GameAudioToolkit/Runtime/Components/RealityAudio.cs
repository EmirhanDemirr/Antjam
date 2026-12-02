using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// "Reality bleed". Each disobedience level makes the simulation's music less stable (glitches, grit,
    /// wobble, thinner) and brings the lab (room tone, voices) forward. The last level tape-stops the music.
    ///
    /// Gameplay code:  RealityAudio.SetDisobedience(consecutiveDisobediences);   // 0..3
    /// Optional:       RealityAudio.Glitch();                                    // one glitch now
    ///                 RealityAudio.GlitchStarted += seconds => ...;            // sync a visual glitch
    ///
    /// Created automatically from Resources/RealityAudio.asset (RealityAudioSettings); nothing goes in a scene.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Game Audio/Reality Audio")]
    public class RealityAudio : MonoBehaviour
    {
        public RealityAudioSettings settings;

        [Header("Testing without code")]
        public bool driveFromInspector;
        [Range(0, 3)] public int inspectorLevel;

        /// <summary>Raised when a glitch starts (argument: its length in seconds). Use it to sync visual glitches.</summary>
        public static event Action<float> GlitchStarted;

        static RealityAudio s_instance;
        static bool s_warnedMissing;
        static readonly List<AudioSource> s_extraMusic = new List<AudioSource>();

        readonly List<AudioSource> _musicScratch = new List<AudioSource>();
        AudioSource _lab, _voices, _glitchSfx;
        GlitchTimer _timer;
        IRandomSource _random = new SystemRandomSource();
        int _level;
        RealityLevel _from, _current;
        float _blend = 1f, _glitchT = -1f, _glitchLength, _collapseT;
        int _glitchCount;

        // ----------------------------------------------------------------- static API

        /// <summary>0 = obedient … 3 = collapse. Values outside the configured levels are clamped.</summary>
        public static void SetDisobedience(int level) { var i = GetOrCreate(); if (i != null) i.SetLevel(level); }

        /// <summary>Trigger one glitch now (e.g. on the first disobedience). seconds ≤ 0 = random length.</summary>
        public static void Glitch(float seconds = 0f) { var i = GetOrCreate(); if (i != null) i.StartGlitch(seconds); }

        /// <summary>Also process music you play yourself (not via GameAudio.PlayMusic).</summary>
        public static void RegisterMusicSource(AudioSource s) { if (s != null && !s_extraMusic.Contains(s)) s_extraMusic.Add(s); }
        public static void UnregisterMusicSource(AudioSource s) { s_extraMusic.Remove(s); }

        public static RealityAudio Instance => s_instance;

        // ----------------------------------------------------------------- read-only state (UI / tests)

        public int Level => _level;
        public int GlitchCount => _glitchCount;
        public bool IsGlitching => _glitchT >= 0f;
        public float MusicPitchMultiplier { get; private set; } = 1f;
        public float MusicVolumeMultiplier { get; private set; } = 1f;
        public float LabAmbienceVolume => _lab != null ? _lab.volume : 0f;
        public float LabVoicesVolume => _voices != null ? _voices.volume : 0f;
        internal RealityLevel CurrentMix => _current;

        /// <summary>Deterministic glitch timing for tests.</summary>
        public void SetRandomSource(IRandomSource random) { _random = random ?? new SystemRandomSource(); _timer = new GlitchTimer(_random); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_instance = null; s_warnedMissing = false; s_extraMusic.Clear(); GlitchStarted = null; }

        static RealityAudio GetOrCreate()
        {
            if (s_instance != null) return s_instance;
            if (!Application.isPlaying) return null;
            var st = Resources.Load<RealityAudioSettings>(RealityAudioSettings.DefaultResourcesName);
            if (st == null)
            {
                if (!s_warnedMissing)
                {
                    s_warnedMissing = true;
                    Debug.LogWarning($"[GameAudio] RealityAudio: no settings found. Create one (Create > Game Audio > Reality Audio Settings), name it '{RealityAudioSettings.DefaultResourcesName}' and put it in a Resources folder.");
                }
                return null;
            }
            var go = new GameObject("[GameAudio] RealityAudio");
            go.SetActive(false);
            var c = go.AddComponent<RealityAudio>();
            c.settings = st;
            go.SetActive(true);
            DontDestroyOnLoad(go);
            return c;
        }

        // ----------------------------------------------------------------- lifecycle

        void Awake()
        {
            if (s_instance != null && s_instance != this) { Destroy(gameObject); return; }
            s_instance = this;
            _timer = new GlitchTimer(_random);
            _lab = CreateSource("Lab Ambience", true);
            _voices = CreateSource("Lab Voices", true);
            _glitchSfx = CreateSource("Glitch", false);
        }

        void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
            ResetMusic();
        }

        void OnDisable() { ResetMusic(); }

        AudioSource CreateSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.loop = loop;
            s.volume = 0f;
            return s;
        }

        RealityLevel LevelData(int i)
        {
            var lv = settings != null ? settings.levels : null;
            if (lv == null || lv.Length == 0) return new RealityLevel();
            return lv[RealityMath.ClampLevel(i, lv.Length)] ?? new RealityLevel();
        }

        void SetLevel(int level)
        {
            int count = settings != null && settings.levels != null ? settings.levels.Length : 1;
            level = RealityMath.ClampLevel(level, count);
            if (_current == null) _current = LevelData(_level).Clone();   // start from the clean level
            else if (level == _level) return;
            _from = _current.Clone();
            _level = level;
            _blend = 0f;
            if (level < count - 1) _collapseT = 0f;
        }

        void StartGlitch(float seconds)
        {
            if (settings == null) return;
            _glitchLength = seconds > 0f ? seconds : _random.Range(settings.glitchDuration.x, settings.glitchDuration.y);
            _glitchT = 0f;
            _glitchCount++;
            var sounds = settings.glitchSounds;
            if (sounds != null && sounds.Length > 0)
            {
                var clip = sounds[_random.Range(0, sounds.Length)];
                if (clip != null) _glitchSfx.PlayOneShot(clip, settings.glitchSoundVolume);
            }
            GlitchStarted?.Invoke(_glitchLength);
        }

        // ----------------------------------------------------------------- per frame

        void Update()
        {
            if (settings == null) return;
            if (driveFromInspector) SetLevel(inspectorLevel);
            if (_current == null) { _current = LevelData(_level).Clone(); _from = _current.Clone(); }
            float dt = Time.unscaledDeltaTime;

            // blend towards the target level
            var target = LevelData(_level);
            _blend = settings.levelChangeSeconds > 0f ? Mathf.Min(1f, _blend + dt / settings.levelChangeSeconds) : 1f;
            Blend(_from, target, _blend, _current);

            // automatic glitches
            if (_timer.Tick(Time.unscaledTimeAsDouble, target.glitchEverySeconds.x, target.glitchEverySeconds.y)) StartGlitch(0f);

            float pitch = 1f, glitchDist = 0f;
            if (_glitchT >= 0f)
            {
                _glitchT += dt / Mathf.Max(0.01f, _glitchLength);
                if (_glitchT >= 1f) _glitchT = -1f;
                else
                {
                    pitch = RealityMath.GlitchPitch(_glitchT, settings.glitchPitchDip);
                    glitchDist = settings.glitchDistortion;
                }
            }

            float volume = _current.musicVolume;
            int last = settings.levels != null ? settings.levels.Length - 1 : 0;
            if (settings.collapseTapeStop && _level == last && last > 0)
            {
                _collapseT = Mathf.Min(1f, _collapseT + dt / settings.collapseSeconds);
                pitch *= RealityMath.TapeStop(_collapseT, settings.collapseEndPitch);
                volume = _from.musicVolume * (1f - _collapseT * _collapseT);
            }

            MusicPitchMultiplier = pitch;
            MusicVolumeMultiplier = volume;
            ApplyMusic(Mathf.Max(_current.musicDistortion, glitchDist), _current.musicWobble, _current.musicHighpassHz);
            ApplyLayer(_lab, settings.labAmbience, _current.labAmbience);
            ApplyLayer(_voices, settings.labVoices, _current.labVoices);
        }

        static void Blend(RealityLevel a, RealityLevel b, float t, RealityLevel o)
        {
            o.labAmbience = Mathf.Lerp(a.labAmbience, b.labAmbience, t);
            o.labVoices = Mathf.Lerp(a.labVoices, b.labVoices, t);
            o.musicVolume = Mathf.Lerp(a.musicVolume, b.musicVolume, t);
            o.musicDistortion = Mathf.Lerp(a.musicDistortion, b.musicDistortion, t);
            o.musicWobble = Mathf.Lerp(a.musicWobble, b.musicWobble, t);
            o.musicHighpassHz = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(10f, a.musicHighpassHz)), Mathf.Log(Mathf.Max(10f, b.musicHighpassHz)), t));
            o.glitchEverySeconds = b.glitchEverySeconds;
        }

        static void ApplyLayer(AudioSource s, AudioClip clip, float volume)
        {
            if (s == null) return;
            if (clip == null) { if (s.isPlaying) s.Stop(); s.volume = 0f; return; }
            if (s.clip != clip) { s.clip = clip; s.Stop(); }
            s.volume = volume;
            if (volume > 0.001f && !s.isPlaying) s.Play();
            else if (volume <= 0.001f && s.isPlaying) s.Stop();
        }

        void CollectMusic()
        {
            _musicScratch.Clear();
            if (AudioManager.HasInstance)
            {
                var m = AudioManager.Instance;
                if (m.CurrentMusicSource != null) _musicScratch.Add(m.CurrentMusicSource);
                if (m.PreviousMusicSource != null) _musicScratch.Add(m.PreviousMusicSource);
            }
            foreach (var s in s_extraMusic) if (s != null) _musicScratch.Add(s);
        }

        void ApplyMusic(float distortion, float wobble, float highpassHz)
        {
            if (AudioManager.HasInstance)
            {
                AudioManager.Instance.MusicPitchMultiplier = MusicPitchMultiplier;
                AudioManager.Instance.MusicVolumeMultiplier = MusicVolumeMultiplier;
            }
            CollectMusic();
            foreach (var s in _musicScratch)
            {
                SetFilter<AudioDistortionFilter>(s, distortion > 0.01f, f => f.distortionLevel = distortion);
                SetFilter<AudioChorusFilter>(s, wobble > 0.01f, f =>
                {
                    f.dryMix = 1f - 0.3f * wobble;
                    f.wetMix1 = f.wetMix2 = f.wetMix3 = 0.5f * wobble;
                    f.delay = 20f; f.rate = 0.6f; f.depth = 0.1f + 0.4f * wobble;
                });
                SetFilter<AudioHighPassFilter>(s, highpassHz > 20f, f => f.cutoffFrequency = highpassHz);
            }
        }

        static void SetFilter<T>(AudioSource s, bool on, Action<T> set) where T : Behaviour
        {
            if (!s.TryGetComponent<T>(out var f))
            {
                if (!on) return;
                f = s.gameObject.AddComponent<T>();
            }
            if (on) set(f);
            f.enabled = on;
        }

        void ResetMusic()
        {
            if (AudioManager.HasInstance)
            {
                AudioManager.Instance.MusicPitchMultiplier = 1f;
                AudioManager.Instance.MusicVolumeMultiplier = 1f;
            }
            CollectMusic();
            foreach (var s in _musicScratch)
            {
                if (s.TryGetComponent<AudioDistortionFilter>(out var d)) d.enabled = false;
                if (s.TryGetComponent<AudioChorusFilter>(out var c)) c.enabled = false;
                if (s.TryGetComponent<AudioHighPassFilter>(out var h)) h.enabled = false;
            }
        }
    }
}
