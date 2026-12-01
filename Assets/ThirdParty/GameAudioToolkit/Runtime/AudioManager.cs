using System.Collections.Generic;
using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// Owns a pool of AudioSources and plays AudioEvents. Created automatically (DontDestroyOnLoad)
    /// the first time GameAudio is used in Play mode; you never need to add it yourself.
    /// You MAY place one in your first scene to tweak pool size or assign a library.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Game Audio/Audio Manager")]
    public class AudioManager : MonoBehaviour
    {
        [Tooltip("Optional. If empty, Resources/GameAudioLibrary is used.")]
        public AudioEventLibrary library;
        [Min(1)] public int initialPoolSize = 16;
        [Tooltip("Hard cap on simultaneous pooled sounds (music uses two extra sources).")]
        [Min(1)] public int maxPoolSize = 64;

        static AudioManager s_instance;
        static bool s_quitting;

        class Voice
        {
            public int id;                 // 0 = free
            public AudioSource source;
            public AudioEvent audioEvent;
            public Transform follow;
            public bool hasFollow;
            public float baseVolume = 1f, volumeMul = 1f, basePitch = 1f, pitchMul = 1f;
            public float fadeGain = 1f, fadeSpeed;   // fadeSpeed > 0 = fading out
            public bool started;
        }

        class EventState
        {
            public ClipSelector selector;
            public readonly CooldownTracker cooldown = new CooldownTracker();
            public readonly VoiceLimiter voices = new VoiceLimiter();
            public readonly List<AudioClip> validClips = new List<AudioClip>();
        }

        class MusicChannel
        {
            public AudioSource source;
            public float targetVolume;     // event volume
            public float basePitch = 1f;   // event pitch
            public float gain;             // 0..1 crossfade gain
            public float gainSpeed;        // per second, signed
            public bool stopWhenSilent;
        }

        readonly List<Voice> _pool = new List<Voice>();
        readonly Dictionary<int, Voice> _active = new Dictionary<int, Voice>();
        readonly Dictionary<AudioEvent, EventState> _states = new Dictionary<AudioEvent, EventState>();
        readonly List<int> _toRelease = new List<int>();
        int _nextVoiceId;
        IRandomSource _random = new SystemRandomSource();

        MusicChannel[] _music;
        int _musicCurrent;
        AudioEvent _currentMusicEvent;
        float _musicVolumeMul = 1f, _musicPitchMul = 1f, _musicUserVolume = 1f;

        /// <summary>Extra gain on all music (effects like RealityAudio use it). 1 = unchanged.</summary>
        public float MusicVolumeMultiplier { get => _musicVolumeMul; set => _musicVolumeMul = Mathf.Max(0f, value); }
        /// <summary>Extra pitch/speed factor on all music (tape-stop, glitches). 1 = unchanged.</summary>
        public float MusicPitchMultiplier { get => _musicPitchMul; set => _musicPitchMul = Mathf.Max(0.01f, value); }
        /// <summary>The player's music volume setting (0..1), e.g. an options-menu slider. Multiplies with <see cref="MusicVolumeMultiplier"/>,
        /// which effects (RealityAudio) overwrite every frame; this one is left alone by them.</summary>
        public float MusicUserVolume { get => _musicUserVolume; set => _musicUserVolume = Mathf.Clamp01(value); }

        /// <summary>The live manager. Auto-creates one in Play mode. Null in Edit mode or while quitting.</summary>
        public static AudioManager Instance
        {
            get
            {
                if (s_instance == null && !s_quitting && Application.isPlaying)
                {
                    var go = new GameObject("[GameAudio] AudioManager");
                    s_instance = go.AddComponent<AudioManager>();
                }
                return s_instance;
            }
        }

        /// <summary>True if a manager exists (does not create one).</summary>
        public static bool HasInstance => s_instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_instance = null; s_quitting = false; }

        /// <summary>Replace the random source (tests).</summary>
        public void SetRandomSource(IRandomSource random) { _random = random ?? new SystemRandomSource(); _states.Clear(); }

        void Awake()
        {
            if (s_instance != null && s_instance != this) { Destroy(gameObject); return; }
            s_instance = this;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            for (int i = 0; i < initialPoolSize && i < maxPoolSize; i++) CreateVoice();
            _music = new[] { CreateMusicChannel("Music A"), CreateMusicChannel("Music B") };
        }

        void OnApplicationQuit() { s_quitting = true; }

        void OnDestroy() { if (s_instance == this) s_instance = null; }

        // ----------------------------------------------------------------- one-shots / loops

        /// <summary>Core play call. position null + follow null = 2D at the listener.</summary>
        public AudioHandle Play(AudioEvent e, Vector3? position, Transform follow, bool forceLoop)
        {
            if (e == null) { Debug.LogWarning("[GameAudio] Play called with a null AudioEvent."); return AudioHandle.Invalid; }

            var state = GetState(e);
            state.validClips.Clear();
            if (e.clips != null) foreach (var c in e.clips) if (c != null) state.validClips.Add(c);
            if (state.validClips.Count == 0) { Debug.LogWarning($"[GameAudio] AudioEvent '{e.name}' has no clips.", e); return AudioHandle.Invalid; }

            if (!state.cooldown.TryConsume(Time.unscaledTimeAsDouble, e.cooldown)) return AudioHandle.Invalid;

            int voiceId = ++_nextVoiceId;
            if (!state.voices.TryAcquire(voiceId, e.maxVoices, e.voiceStealMode, out int stolen)) return AudioHandle.Invalid;
            if (stolen > 0) ReleaseVoice(stolen, releaseFromLimiter: false);

            var voice = GetFreeVoice();
            if (voice == null)
            {
                state.voices.Release(voiceId);
                Debug.LogWarning($"[GameAudio] Pool exhausted ({maxPoolSize} voices). '{e.name}' was not played. Raise AudioManager.maxPoolSize or set maxVoices on busy events.");
                return AudioHandle.Invalid;
            }

            int clipIndex = state.selector.Next(state.validClips.Count, e.avoidRepeat);
            var clip = state.validClips[clipIndex];

            voice.id = voiceId;
            voice.audioEvent = e;
            voice.follow = follow;
            voice.hasFollow = follow != null;
            voice.baseVolume = AudioMath.RandomBetween(_random, e.volumeMin, e.volumeMax);
            voice.basePitch = AudioMath.SemitonesToPitch(AudioMath.RandomBetween(_random, e.pitchMinSemitones, e.pitchMaxSemitones));
            voice.volumeMul = 1f; voice.pitchMul = 1f; voice.fadeGain = 1f; voice.fadeSpeed = 0f;

            bool is2D = position == null && follow == null;
            var t = voice.source.transform;
            t.position = follow != null ? follow.position : (position ?? transform.position);

            var s = voice.source;
            s.clip = clip;
            s.loop = forceLoop || e.loop;
            s.spatialBlend = is2D ? 0f : e.spatialBlend;
            s.minDistance = e.minDistance;
            s.maxDistance = Mathf.Max(e.minDistance, e.maxDistance);
            s.rolloffMode = e.rolloffMode;
            s.outputAudioMixerGroup = e.mixerGroup;
            s.priority = e.priority;
            ApplyVoice(voice);
            s.Play();
            voice.started = true;
            voice.source.gameObject.name = "Voice: " + e.name;

            _active.Add(voiceId, voice);
            return new AudioHandle(this, voiceId);
        }

        /// <summary>Number of voices of this event currently playing.</summary>
        public int CountVoices(AudioEvent e)
        {
            return e != null && _states.TryGetValue(e, out var st) ? st.voices.Count : 0;
        }

        /// <summary>Total pooled voices currently playing (excludes music).</summary>
        public int ActiveVoiceCount => _active.Count;

        /// <summary>Pool size right now (grows on demand up to maxPoolSize).</summary>
        public int PoolSize => _pool.Count;

        /// <summary>Stop every pooled sound (not music).</summary>
        public void StopAll(float fadeSeconds = 0f)
        {
            _toRelease.Clear();
            _toRelease.AddRange(_active.Keys);
            foreach (var id in _toRelease) StopVoice(id, fadeSeconds);
        }

        internal bool IsVoiceActive(int id) { return id > 0 && _active.ContainsKey(id); }

        internal AudioSource GetVoiceSource(int id) { return _active.TryGetValue(id, out var v) ? v.source : null; }

        internal void StopVoice(int id, float fadeSeconds)
        {
            if (!_active.TryGetValue(id, out var v)) return;
            if (fadeSeconds <= 0f) { ReleaseVoice(id, true); return; }
            v.fadeSpeed = 1f / fadeSeconds;
        }

        internal void SetVoiceVolume(int id, float mul)
        {
            if (_active.TryGetValue(id, out var v)) { v.volumeMul = Mathf.Max(0f, mul); ApplyVoice(v); }
        }

        internal void SetVoicePitch(int id, float mul)
        {
            if (_active.TryGetValue(id, out var v)) { v.pitchMul = Mathf.Max(0.01f, mul); ApplyVoice(v); }
        }

        // ----------------------------------------------------------------- music

        /// <summary>Crossfade to a music event on a dedicated pair of 2D sources. Same event already playing = no-op.</summary>
        public void PlayMusic(AudioEvent e, float crossfadeSeconds)
        {
            if (e == null) { StopMusic(crossfadeSeconds); return; }
            if (_currentMusicEvent == e && _music[_musicCurrent].source.isPlaying) return;
            var clip = PickMusicClip(e);
            if (clip == null) { Debug.LogWarning($"[GameAudio] Music event '{e.name}' has no clips.", e); return; }

            var old = _music[_musicCurrent];
            FadeChannel(old, 0f, crossfadeSeconds, stopWhenSilent: true);

            _musicCurrent = 1 - _musicCurrent;
            var ch = _music[_musicCurrent];
            var s = ch.source;
            s.Stop();
            s.clip = clip;
            s.loop = e.loop;
            s.outputAudioMixerGroup = e.mixerGroup;
            s.priority = Mathf.Min(e.priority, 64); // keep music from being culled
            ch.basePitch = AudioMath.SemitonesToPitch(AudioMath.RandomBetween(_random, e.pitchMinSemitones, e.pitchMaxSemitones));
            s.pitch = ch.basePitch * _musicPitchMul;
            ch.targetVolume = AudioMath.RandomBetween(_random, e.volumeMin, e.volumeMax);
            ch.gain = crossfadeSeconds > 0f ? 0f : 1f;
            ch.gainSpeed = 0f;
            ch.stopWhenSilent = false;
            FadeChannel(ch, 1f, crossfadeSeconds, stopWhenSilent: false);
            s.volume = ch.targetVolume * ch.gain * _musicVolumeMul * _musicUserVolume;
            s.Play();
            _currentMusicEvent = e;
        }

        public void StopMusic(float fadeSeconds)
        {
            if (_music == null) return;
            foreach (var ch in _music) FadeChannel(ch, 0f, fadeSeconds, stopWhenSilent: true);
            _currentMusicEvent = null;
        }

        /// <summary>The music AudioSource currently fading in / playing (for tests and debugging).</summary>
        public AudioSource CurrentMusicSource => _music?[_musicCurrent].source;
        /// <summary>The music AudioSource fading out (or idle).</summary>
        public AudioSource PreviousMusicSource => _music?[1 - _musicCurrent].source;
        public AudioEvent CurrentMusicEvent => _currentMusicEvent;

        AudioClip PickMusicClip(AudioEvent e)
        {
            var state = GetState(e);
            state.validClips.Clear();
            if (e.clips != null) foreach (var c in e.clips) if (c != null) state.validClips.Add(c);
            if (state.validClips.Count == 0) return null;
            return state.validClips[state.selector.Next(state.validClips.Count, e.avoidRepeat)];
        }

        static void FadeChannel(MusicChannel ch, float target, float seconds, bool stopWhenSilent)
        {
            ch.stopWhenSilent = stopWhenSilent;
            if (seconds <= 0f)
            {
                ch.gain = target; ch.gainSpeed = 0f;
                if (target <= 0f && stopWhenSilent) ch.source.Stop();
                ch.source.volume = ch.targetVolume * ch.gain; // LateUpdate applies the music multipliers
                return;
            }
            ch.gainSpeed = (target > ch.gain ? 1f : -1f) / seconds;
        }

        // ----------------------------------------------------------------- update

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            _toRelease.Clear();
            foreach (var kv in _active)
            {
                var v = kv.Value;
                if (v.hasFollow && v.follow != null) v.source.transform.position = v.follow.position;
                if (v.fadeSpeed > 0f)
                {
                    v.fadeGain -= v.fadeSpeed * dt;
                    if (v.fadeGain <= 0f) { _toRelease.Add(kv.Key); continue; }
                    ApplyVoice(v);
                }
                if (v.source == null || (!v.source.isPlaying && !AudioListener.pause)) _toRelease.Add(kv.Key);
            }
            foreach (var id in _toRelease) ReleaseVoice(id, true);

            if (_music != null)
            {
                foreach (var ch in _music)
                {
                    if (ch.gainSpeed != 0f)
                    {
                        ch.gain = Mathf.Clamp01(ch.gain + ch.gainSpeed * dt);
                        if (ch.gain <= 0f || ch.gain >= 1f)
                        {
                            ch.gainSpeed = 0f;
                            if (ch.gain <= 0f && ch.stopWhenSilent) ch.source.Stop();
                        }
                    }
                    ch.source.volume = ch.targetVolume * ch.gain * _musicVolumeMul * _musicUserVolume;
                    ch.source.pitch = ch.basePitch * _musicPitchMul;
                }
            }
        }

        // ----------------------------------------------------------------- internals

        EventState GetState(AudioEvent e)
        {
            if (!_states.TryGetValue(e, out var st))
            {
                st = new EventState { selector = new ClipSelector(_random) };
                _states.Add(e, st);
            }
            return st;
        }

        static void ApplyVoice(Voice v)
        {
            v.source.volume = v.baseVolume * v.volumeMul * Mathf.Clamp01(v.fadeGain);
            v.source.pitch = v.basePitch * v.pitchMul;
        }

        void ReleaseVoice(int id, bool releaseFromLimiter)
        {
            if (!_active.TryGetValue(id, out var v)) return;
            _active.Remove(id);
            if (releaseFromLimiter && v.audioEvent != null && _states.TryGetValue(v.audioEvent, out var st)) st.voices.Release(id);
            if (v.source != null)
            {
                v.source.Stop();
                v.source.clip = null;
                v.source.gameObject.name = "Voice (free)";
                v.source.transform.localPosition = Vector3.zero;
            }
            v.id = 0; v.audioEvent = null; v.follow = null; v.hasFollow = false; v.started = false;
        }

        Voice GetFreeVoice()
        {
            foreach (var v in _pool)
            {
                if (v.source == null) continue;
                if (v.id == 0) return v;
            }
            return _pool.Count < maxPoolSize ? CreateVoice() : null;
        }

        Voice CreateVoice()
        {
            var go = new GameObject("Voice (free)");
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            var v = new Voice { source = s };
            _pool.Add(v);
            return v;
        }

        MusicChannel CreateMusicChannel(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.loop = true;
            s.volume = 0f;
            return new MusicChannel { source = s };
        }
    }
}
