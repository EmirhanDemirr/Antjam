using System.Collections.Generic;
using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// "Low health" sound state. Below the threshold the music goes muffled (low-pass), a heartbeat and a
    /// monitor beep play in rhythm (sample-accurate, AudioSettings.dspTime) and a tinnitus ring fades in.
    ///
    /// Gameplay code only calls:  LowHealthAudio.SetHealth(currentHp, maxHp);
    /// The component creates itself from Resources/LowHealthAudio.asset (LowHealthAudioSettings) the first
    /// time it is needed, so nothing has to be added to a scene. You may also place it in a scene.
    ///
    /// Clips can contain several hits (e.g. a heartbeat loop): the first hit is found from its transients,
    /// cut out with tiny fades and re-triggered at the wanted tempo, so the transient lands exactly on the beat.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Game Audio/Low Health Audio")]
    public class LowHealthAudio : MonoBehaviour
    {
        public LowHealthAudioSettings settings;

        [Header("Testing without code")]
        [Tooltip("Tick in Play mode and move the slider to try the effect.")]
        public bool driveFromInspector;
        [Range(0f, 1f)] public float inspectorHealth = 1f;

        const int HeartVoices = 4, BeepVoices = 3;
        const double LookAhead = 0.12;   // seconds of beats scheduled in advance
        const float OpenCutoff = 22000f;

        static LowHealthAudio s_instance;
        static bool s_warnedMissing;
        static readonly List<AudioSource> s_extraMusic = new List<AudioSource>();

        readonly List<AudioSource> _heart = new List<AudioSource>();
        readonly List<AudioSource> _beep = new List<AudioSource>();
        AudioSource _tinnitus;
        AudioClip _heartClip, _beepClip, _tinnitusClip;
        TransientDetector.Slice _heartSlice, _beepSlice;
        bool _prepared, _active;
        int _heartIndex, _beepIndex, _beats;
        double _nextBeat = -1, _lastBeat = -1;
        float _bpm, _level, _tinnitusTime, _logCutoff = Mathf.Log(OpenCutoff), _cutoff = OpenCutoff;
        readonly List<AudioSource> _musicScratch = new List<AudioSource>();

        // ----------------------------------------------------------------- static API (for gameplay code)

        /// <summary>Report the hero's health. Call whenever it changes (calling every frame is fine).</summary>
        public static void SetHealth(float current, float max) { SetHealth01(max > 0f ? current / max : 0f); }

        /// <summary>Report health as 0..1.</summary>
        public static void SetHealth01(float health01)
        {
            var i = GetOrCreate();
            if (i != null) i.Health01 = Mathf.Clamp01(health01);
        }

        /// <summary>Filter this AudioSource too (music you play yourself instead of GameAudio.PlayMusic).</summary>
        public static void RegisterMusicSource(AudioSource source)
        {
            if (source != null && !s_extraMusic.Contains(source)) s_extraMusic.Add(source);
        }

        public static void UnregisterMusicSource(AudioSource source)
        {
            s_extraMusic.Remove(source);
            if (source != null && source.TryGetComponent<AudioLowPassFilter>(out var f)) f.enabled = false;
        }

        /// <summary>The live instance (null until first used or placed in a scene).</summary>
        public static LowHealthAudio Instance => s_instance;

        // ----------------------------------------------------------------- state (read-only, for UI/tests)

        public float Health01 { get; private set; } = 1f;
        public bool IsActive => _active;
        /// <summary>Current heart rate (BPM).</summary>
        public float CurrentBpm => _bpm;
        public int BeatsScheduled => _beats;
        public float MusicCutoffHz => _cutoff;
        public float TinnitusVolume => _tinnitus != null ? _tinnitus.volume : 0f;
        public TransientDetector.Slice HeartbeatSlice => _heartSlice;
        public TransientDetector.Slice MonitorBeepSlice => _beepSlice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_instance = null; s_warnedMissing = false; s_extraMusic.Clear(); }

        static LowHealthAudio GetOrCreate()
        {
            if (s_instance != null) return s_instance;
            if (!Application.isPlaying) return null;
            var st = Resources.Load<LowHealthAudioSettings>(LowHealthAudioSettings.DefaultResourcesName);
            if (st == null)
            {
                if (!s_warnedMissing)
                {
                    s_warnedMissing = true;
                    Debug.LogWarning($"[GameAudio] LowHealthAudio: no settings found. Create one (Create > Game Audio > Low Health Audio Settings), name it '{LowHealthAudioSettings.DefaultResourcesName}' and put it in a Resources folder.");
                }
                return null;
            }
            var go = new GameObject("[GameAudio] LowHealthAudio");
            go.SetActive(false);
            var c = go.AddComponent<LowHealthAudio>();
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
            Prepare();
        }

        void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
            ApplyCutoff(OpenCutoff);
        }

        void OnDisable() { ApplyCutoff(OpenCutoff); }

        void Prepare()
        {
            if (_prepared || settings == null) return;
            _prepared = true;
            _heartClip = MakeHit(settings.heartbeat, "heartbeat", out _heartSlice);
            _beepClip = MakeHit(settings.monitorBeep, "monitor beep", out _beepSlice);
            _tinnitusClip = MakeLoop(settings.tinnitus, settings.tinnitusLoopCrossfade);
            for (int i = 0; i < HeartVoices; i++) _heart.Add(CreateSource("Heartbeat " + i, 0));
            for (int i = 0; i < BeepVoices; i++) _beep.Add(CreateSource("Monitor Beep " + i, 10));
            _tinnitus = CreateSource("Tinnitus", 10);
            _tinnitus.loop = true;
            _tinnitus.clip = _tinnitusClip;
            _bpm = settings.bpmAtThreshold;
        }

        AudioSource CreateSource(string name, int priority)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.priority = priority;
            s.volume = 0f;
            return s;
        }

        static bool TryGetSamples(AudioClip clip, out float[] data)
        {
            data = null;
            if (clip == null) return false;
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0))
            {
                Debug.LogError($"[GameAudio] LowHealthAudio can't read '{clip.name}'. In its import settings set Load Type = Decompress On Load.", clip);
                return false;
            }
            return true;
        }

        static AudioClip MakeHit(AudioClip clip, string label, out TransientDetector.Slice slice)
        {
            slice = default;
            if (!TryGetSamples(clip, out var data)) return null;
            var mono = TransientDetector.ToMono(data, clip.channels);
            slice = TransientDetector.FirstHit(mono, clip.frequency);
            if (!slice.IsValid)
            {
                Debug.LogWarning($"[GameAudio] LowHealthAudio: no transient found in '{clip.name}' ({label}); using the whole clip.", clip);
                slice = new TransientDetector.Slice { startSample = 0, lengthSamples = clip.samples, preRollSeconds = 0, onsets = new List<double>() };
            }
            var cut = TransientDetector.Cut(data, clip.channels, slice.startSample, slice.lengthSamples, clip.frequency);
            var outClip = AudioClip.Create(clip.name + " (hit)", cut.Length / clip.channels, clip.channels, clip.frequency, false);
            outClip.SetData(cut, 0);
            return outClip;
        }

        static AudioClip MakeLoop(AudioClip clip, float crossfade)
        {
            if (!TryGetSamples(clip, out var data)) return clip;
            var loop = TransientDetector.MakeSeamlessLoop(data, clip.channels, clip.frequency, crossfade);
            var outClip = AudioClip.Create(clip.name + " (loop)", loop.Length / clip.channels, clip.channels, clip.frequency, false);
            outClip.SetData(loop, 0);
            return outClip;
        }

        // ----------------------------------------------------------------- per frame

        void Update()
        {
            if (settings == null) return;
            Prepare();
            var st = settings;
            if (driveFromInspector) Health01 = inspectorHealth;
            float dt = Time.unscaledDeltaTime;

            float h = Health01;
            if (!_active && h < st.threshold) Enter();
            else if (_active && h > st.threshold + st.exitHysteresis) _active = false;

            float severity = _active ? HeartRate.Severity(h, st.threshold) : 0f;

            // master level of the effect: fast in, slow out
            float levelSpeed = _active ? 20f : (st.fadeOutSeconds > 0f ? 1f / st.fadeOutSeconds : 1000f);
            _level = Mathf.MoveTowards(_level, _active ? 1f : 0f, levelSpeed * dt);

            if (st.rhythm == HeartbeatRhythm.FollowMusic && TryMusicTempo(out var src, out var e, out float ratio))
                _bpm = e.bpm * ratio * src.pitch;
            else
            {
                float targetBpm = HeartRate.FromHealth(h, st.threshold, st.bpmAtThreshold, st.bpmAtZero);
                _bpm = Mathf.MoveTowards(_bpm, targetBpm, st.bpmChangePerSecond * dt);
            }

            if (_level > 0.001f) ScheduleBeats(severity);
            else { _nextBeat = -1; _lastBeat = -1; }

            UpdateTinnitus(dt);
            UpdateMusicFilter(severity, dt);
        }

        void Enter()
        {
            _active = true;
            _tinnitusTime = 0f;
            if (_tinnitus != null && _tinnitus.clip != null && !_tinnitus.isPlaying) _tinnitus.Play();
        }

        // ----------------------------------------------------------------- beats

        void ScheduleBeats(float severity)
        {
            var st = settings;
            double now = AudioSettings.dspTime;
            if (_nextBeat < now + 0.01) _nextBeat = NextBeatAfter(now + 0.03, now);
            int guard = 0;
            while (_nextBeat <= now + LookAhead && guard++ < 8)
            {
                float vol = Mathf.Lerp(st.volumeAtThreshold, 1f, severity) * _level;
                if (_heartClip != null)
                {
                    var s = _heart[_heartIndex++ % _heart.Count];
                    s.clip = _heartClip;
                    s.volume = st.heartbeatVolume * vol;
                    s.PlayScheduled(_nextBeat - _heartSlice.preRollSeconds);
                }
                if (_beepClip != null && st.beepEveryNthBeat > 0 && _beats % st.beepEveryNthBeat == 0)
                {
                    var b = _beep[_beepIndex++ % _beep.Count];
                    b.clip = _beepClip;
                    b.volume = st.monitorBeepVolume * vol;
                    b.PlayScheduled(_nextBeat + st.beepOffsetSeconds - _beepSlice.preRollSeconds);
                }
                _beats++;
                _lastBeat = _nextBeat;
                double period = 60.0 / Mathf.Max(20f, _bpm);
                _nextBeat = NextBeatAfter(_lastBeat + period * 0.5, now);
            }
        }

        /// <summary>DSP time of the next beat at or after dsp time t.</summary>
        double NextBeatAfter(double t, double now)
        {
            if (settings.rhythm == HeartbeatRhythm.FollowMusic && TryMusicBeat(t, now, out double musicBeat)) return musicBeat;
            double period = 60.0 / Mathf.Max(20f, _bpm);
            return _lastBeat > 0 ? System.Math.Max(t, _lastBeat + period) : t;
        }

        bool TryMusicTempo(out AudioSource src, out AudioEvent e, out float ratio)
        {
            src = null; e = null; ratio = 1f;
            if (!AudioManager.HasInstance) return false;
            var m = AudioManager.Instance;
            src = m.CurrentMusicSource;
            e = m.CurrentMusicEvent;
            if (src == null || e == null || e.bpm <= 0f || src.clip == null || !src.isPlaying || src.pitch <= 0f) return false;
            var range = settings.heartRangeForMusic;
            ratio = HeartRate.FoldRatio(e.bpm, range.x, range.y);
            return true;
        }

        bool TryMusicBeat(double t, double now, out double dsp)
        {
            dsp = 0;
            if (!TryMusicTempo(out var src, out var e, out float ratio)) return false;
            double heartPeriod = 60.0 / (e.bpm * ratio);              // in clip seconds
            double clipLen = (double)src.clip.samples / src.clip.frequency;
            double clipTime = (double)src.timeSamples / src.clip.frequency;
            double target = clipTime + (t - now) * src.pitch, wrap = 0;
            if (src.loop && target >= clipLen) { target -= clipLen; wrap = clipLen; }
            double beat = HeartRate.NextBeatInClip(target, clipLen, e.firstBeatSeconds, heartPeriod, src.loop);
            if (beat < 0) return false;
            dsp = now + (beat + wrap - clipTime) / src.pitch;
            return true;
        }

        // ----------------------------------------------------------------- tinnitus

        void UpdateTinnitus(float dt)
        {
            if (_tinnitus == null || _tinnitus.clip == null) return;
            var st = settings;
            _tinnitusTime += dt;
            float env;
            if (_tinnitusTime < st.tinnitusAttackSeconds) env = _tinnitusTime / Mathf.Max(0.0001f, st.tinnitusAttackSeconds);
            else
            {
                float k = st.tinnitusSettleSeconds > 0f ? Mathf.Clamp01((_tinnitusTime - st.tinnitusAttackSeconds) / st.tinnitusSettleSeconds) : 1f;
                env = Mathf.Lerp(1f, st.tinnitusSustain, k);
            }
            _tinnitus.volume = st.tinnitusVolume * env * _level;
            if (!_active && _level <= 0.001f && _tinnitus.isPlaying) _tinnitus.Stop();
        }

        // ----------------------------------------------------------------- music filter

        void UpdateMusicFilter(float severity, float dt)
        {
            var st = settings;
            float target = _active ? Mathf.Lerp(st.muffledCutoffHz, st.criticalCutoffHz, severity) : OpenCutoff;
            float logTarget = Mathf.Log(target), span = Mathf.Log(OpenCutoff) - Mathf.Log(Mathf.Max(100f, st.muffledCutoffHz));
            float seconds = _active ? st.muffleSeconds : st.recoverSeconds;
            _logCutoff = seconds <= 0f ? logTarget : Mathf.MoveTowards(_logCutoff, logTarget, span / seconds * dt);
            ApplyCutoff(Mathf.Exp(_logCutoff));
        }

        void ApplyCutoff(float cutoff)
        {
            _cutoff = cutoff;
            _musicScratch.Clear();
            if (AudioManager.HasInstance)
            {
                var m = AudioManager.Instance;
                if (m.CurrentMusicSource != null) _musicScratch.Add(m.CurrentMusicSource);
                if (m.PreviousMusicSource != null) _musicScratch.Add(m.PreviousMusicSource);
            }
            foreach (var s in s_extraMusic) if (s != null) _musicScratch.Add(s);

            bool open = cutoff >= OpenCutoff - 1000f;
            foreach (var s in _musicScratch)
            {
                if (!s.TryGetComponent<AudioLowPassFilter>(out var f))
                {
                    if (open) continue;
                    f = s.gameObject.AddComponent<AudioLowPassFilter>();
                }
                f.cutoffFrequency = cutoff;
                if (settings != null) f.lowpassResonanceQ = settings.lowpassResonance;
                f.enabled = !open;
            }
        }
    }
}
