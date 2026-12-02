using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>
    /// Turns what the game reports through FlightAudio into sound: runs the wind synth, the recorded loops that
    /// replace synth layers, the forest behind everything, and the adaptive music stems.
    /// Starts by itself in every scene and survives scene changes; nothing has to be placed in a scene.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class FlightAudioDirector : MonoBehaviour
    {
        public static FlightAudioDirector Instance { get; private set; }

        /// <summary>The wind synth (meters, tuning). Null before the first frame.</summary>
        public WindSynthCore Synth => _host != null ? _host.Core : null;
        /// <summary>The one-shot synth for the big moments. Null before the first frame.</summary>
        public MomentSynthCore Moments => _host != null ? _host.Moments : null;
        /// <summary>The scene's listener (for placing 2D moments left or right). May be null.</summary>
        public Transform Listener
        {
            get
            {
                if (_listener == null) { var l = FindAnyObjectByType<AudioListener>(); if (l != null) _listener = l.transform; }
                return _listener;
            }
        }
        Transform _listener;

        /// <summary>The values the synth is being driven with right now.</summary>
        public WindSynthCore.Params Current => _current;
        /// <summary>Volume (0..1) each music layer is at right now.</summary>
        public float[] MusicLevels => _musicLevels;
        public bool MusicPlaying => _musicStarted;
        /// <summary>0..1: how much of the forest loop is heard right now (before its gain).</summary>
        public float ForestLevel => _forestLevel;
        /// <summary>0..1: the wind's own fade (0 when a scene has just opened, held low during the intro fall).</summary>
        public float WindEase => _windEase;

        FlightAudioSettings _settings;
        WindSynthHost _host;
        WindSynthCore.Params _current;
        float _load;

        AudioSource[] _loopSources;
        AudioSource[] _musicSources;
        float[] _musicLevels = new float[0];
        bool _musicStarted;
        AudioSource _forest;
        float _forestLevel, _windEase;
        UnityEngine.SceneManagement.Scene _scene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("[Audio] FlightAudioDirector");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<FlightAudioDirector>();
        }

        void Awake()
        {
            _settings = FlightAudioSettings.Get();

            var windObject = new GameObject("Wind");
            windObject.transform.SetParent(transform, false);
            var source = windObject.AddComponent<AudioSource>();
            source.clip = SilentClip();
            source.loop = true;
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.priority = 0;
            source.bypassReverbZones = true;
            _host = windObject.AddComponent<WindSynthHost>();   // after the source: it writes what the source "plays"
            _host.Init(_settings.synth, _settings.moments);
            source.Play();

            BuildLoops();
            BuildMusic();

            if (_settings.forestLoop != null)
            {
                var forestObject = new GameObject("Forest");
                forestObject.transform.SetParent(transform, false);
                _forest = forestObject.AddComponent<AudioSource>();
                _forest.clip = _settings.forestLoop; _forest.loop = true; _forest.spatialBlend = 0f; _forest.playOnAwake = false;
                _forest.volume = 0f; _forest.priority = 20; _forest.bypassReverbZones = true; _forest.dopplerLevel = 0f;
            }

            // the energy levels of the music (menu, calm, flight, peak)
            var musicObject = new GameObject("Music");
            musicObject.transform.SetParent(transform, false);
            musicObject.AddComponent<AdaptiveMusic>();
        }

        static AudioClip s_silent;
        static AudioClip SilentClip()
        {
            if (s_silent == null) s_silent = AudioClip.Create("silence", 4096, 2, Mathf.Max(8000, AudioSettings.outputSampleRate), false);
            return s_silent;
        }

        void BuildLoops()
        {
            var loops = _settings.loops ?? new LoopLayer[0];
            _loopSources = new AudioSource[loops.Length];
            for (int i = 0; i < loops.Length; i++)
            {
                var l = loops[i];
                if (l == null || l.clip == null || l.layer == WindLayer.Count) continue;
                var go = new GameObject("Loop " + l.layer);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.clip = l.clip; s.loop = true; s.spatialBlend = 0f; s.playOnAwake = false; s.volume = 0f; s.priority = 16;
                s.bypassReverbZones = true;
                s.time = Random.value * l.clip.length * 0.9f;
                s.Play();
                _loopSources[i] = s;
            }
        }

        void BuildMusic()
        {
            var layers = _settings.music ?? new MusicLayer[0];
            _musicSources = new AudioSource[layers.Length];
            _musicLevels = new float[layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                var m = layers[i];
                if (m == null || m.clip == null) continue;
                var go = new GameObject("Music " + m.name);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.clip = m.clip; s.loop = true; s.spatialBlend = 0f; s.playOnAwake = false; s.volume = 0f; s.priority = 8;
                s.bypassReverbZones = true; s.ignoreListenerPause = true;
                _musicSources[i] = s;
            }
        }

        void Update()
        {
            float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
            var s = _settings;
            FlightAudio.Tick();
            var p = new WindSynthCore.Params { open = 1f };
            bool fresh = FlightAudio.HasReport && Time.unscaledTime - FlightAudio.ReportTime < 0.5f;
            float altitude = 0f;

            // a scene has just opened: the wind comes in, it is not simply there
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene != _scene) { _scene = scene; _windEase = 0f; }
            float forest = 0f;

            if (fresh)
            {
                var st = FlightAudio.State;
                Vector3 air = st.velocity - st.wind;
                p.speed = Mathf.Clamp01(air.magnitude / Mathf.Max(0.1f, s.airspeedForFull));
                p.turbulence = Mathf.Clamp01(st.turbulence);
                p.updraft = Mathf.Clamp(st.wind.y / Mathf.Max(0.1f, s.updraftForFull), -1f, 1f);
                p.vortex = Mathf.Clamp01(st.wind.magnitude / Mathf.Max(0.1f, s.windForFull));
                p.open = 1f - Mathf.Clamp01(st.dive);
                p.bank = Mathf.Clamp(st.bank, -1f, 1f);

                // how hard the wing is bent: quickly up, slowly back, so a creak has time to sound
                float target = Mathf.Clamp01(FlightAudio.WingLoad / Mathf.Max(0.1f, s.loadForFull));
                _load = target > _load ? Mathf.Lerp(_load, target, 1f - Mathf.Exp(-dt / 0.03f)) : Mathf.MoveTowards(_load, target, dt / 0.35f);
                p.load = _load;

                if (st.grounded)
                {
                    // on the ground the folded wing does not flutter or sing; the wind around is still there
                    p.open = 0.15f;
                    p.load = 0f;
                }
                altitude = FlightAudio.HasAltitudeRange ? Mathf.InverseLerp(FlightAudio.BottomY, FlightAudio.TopY, st.position.y) : 0f;

                // the place itself: the forest at the bottom of the pit, and the pit's own hollow sound.
                // Both step back as the air on the kiwi takes over, the forest also on the way up.
                forest = st.grounded ? 1f : Mathf.Lerp(1f, s.forestAtFullSpeed, p.speed) * Mathf.Lerp(1f, s.forestAtTop, altitude);
                p.pit = st.grounded ? 1f : Mathf.Lerp(0.9f, 0.5f, p.speed);
                if (!FlightAudio.MusicWanted && !_musicStarted) FlightAudio.MusicWanted = true;
            }
            else
            {
                p.vortex = s.idleVortex;
                _load = 0f;
            }

            p.wood = FlightAudio.Wood; p.metal = FlightAudio.Metal; p.fabric = FlightAudio.Fabric; p.damage = FlightAudio.Damage;
            p.focus = FlightAudio.Crafting ? 1f : 0f;

            if (FlightAudio.Override.HasValue) p = FlightAudio.Override.Value;
            if (FlightAudio.OverrideAltitude >= 0f) altitude = Mathf.Clamp01(FlightAudio.OverrideAltitude);

            _current = p;
            FlightAudio.Speed01 = p.speed; FlightAudio.Vortex01 = p.vortex; FlightAudio.Altitude01 = altitude;

            var core = _host.Core;
            core.Tuning = s.synth;
            core.Target = p;
            _windEase = Mathf.MoveTowards(_windEase, FlightAudio.Intro ? s.introWindGain : 1f, dt / Mathf.Max(0.1f, s.windEaseSeconds));
            core.OutputGain = s.windVolume * FlightAudio.WindVolume * _windEase;
            if (FlightAudio.PendingFlap > 0f) { core.Flap(FlightAudio.PendingFlap); FlightAudio.PendingFlap = 0f; }

            if (_forest != null)
            {
                if (FlightAudio.Override.HasValue) forest = p.pit;
                _forestLevel = Mathf.MoveTowards(_forestLevel, forest * Mathf.Lerp(1f, 0.7f, p.focus), dt / 1.5f);
                float volume = _forestLevel * s.forestGain * FlightAudio.WindVolume;
                if (volume > 0.0005f && !_forest.isPlaying) _forest.Play();
                else if (volume <= 0.0005f && _forest.isPlaying) _forest.Pause();
                _forest.volume = Mathf.Clamp01(volume);
            }

            var moments = _host.Moments;
            moments.Tuning = s.moments;
            moments.Charge = FlightAudio.SonicCharge;
            moments.OutputGain = FlightAudio.SfxVolume * Mathf.Lerp(1f, 0.6f, p.focus);

            DriveLoops(core, p);
            DriveMusic(p, altitude, dt);
        }

        void DriveLoops(WindSynthCore core, in WindSynthCore.Params p)
        {
            var loops = _settings.loops;
            for (int i = 0; i < core.Mute.Length; i++) core.Mute[i] = false;
            // recorded wing beats: the synth keeps the wing's answer (a ping, a creak) but not its own whoosh
            if (_settings.recordingsReplaceSynth && FlightAudio.Has(Sfx.WingFlap)) core.Mute[(int)WindLayer.Flap] = true;
            if (loops == null) return;
            float focus = Mathf.Lerp(1f, _settings.synth.focusGain, p.focus);
            for (int i = 0; i < loops.Length && i < _loopSources.Length; i++)
            {
                var source = _loopSources[i];
                if (source == null) continue;
                var l = loops[i];
                int layer = (int)l.layer;
                if (l.replaceSynth) core.Mute[layer] = true;
                source.volume = Mathf.Clamp01(core.LayerDrive[layer] * l.gain * _settings.windVolume * FlightAudio.WindVolume * focus);
                source.pitch = Mathf.Lerp(l.pitchAtRest, l.pitchAtFull, p.speed);
            }
        }

        void DriveMusic(in WindSynthCore.Params p, float altitude, float dt)
        {
            var layers = _settings.music;
            if (layers == null || _musicSources.Length == 0) return;

            if (FlightAudio.MusicWanted && !_musicStarted)
            {
                // every stem starts on the same sample, so they stay together for as long as they loop
                double at = AudioSettings.dspTime + 0.15;
                foreach (var source in _musicSources) if (source != null) { source.volume = 0f; source.PlayScheduled(at); }
                _musicStarted = true;
            }

            bool any = false;
            for (int i = 0; i < layers.Length && i < _musicSources.Length; i++)
            {
                var source = _musicSources[i];
                if (source == null) continue;
                var m = layers[i];
                float x = m.drive == MusicDrive.Altitude ? altitude : m.drive == MusicDrive.Speed ? p.speed
                        : m.drive == MusicDrive.Turbulence ? p.turbulence : m.drive == MusicDrive.Crafting ? p.focus
                        : m.drive == MusicDrive.Combo ? FlightAudio.Combo01 : m.drive == MusicDrive.SonicCharge ? FlightAudio.SonicCharge : 1f;
                float want = m.drive == MusicDrive.Always ? 1f : Ramp(m.inFrom, m.inTo, x) * (1f - Ramp(m.outFrom, m.outTo, x));
                if (!FlightAudio.MusicWanted) want = 0f;
                _musicLevels[i] = Mathf.MoveTowards(_musicLevels[i], want, dt / Mathf.Max(0.05f, _settings.musicFadeSeconds));
                float level = _musicLevels[i];
                source.volume = level * level * (3f - 2f * level) * m.gain * _settings.musicVolume * FlightAudio.MusicVolume;
                if (level > 0.0005f) any = true;
            }

            if (_musicStarted && !FlightAudio.MusicWanted && !any)
            {
                foreach (var source in _musicSources) if (source != null) source.Stop();
                _musicStarted = false;
            }
        }

        static float Ramp(float from, float to, float x)
        {
            if (to <= from) return x >= from ? 1f : 0f;
            return Mathf.Clamp01((x - from) / (to - from));
        }
    }

    /// <summary>Sits next to the wind's AudioSource and writes the synth into what that source plays.</summary>
    public sealed class WindSynthHost : MonoBehaviour
    {
        public WindSynthCore Core { get; private set; }
        public MomentSynthCore Moments { get; private set; }

        public void Init(WindSynthTuning tuning, MomentTuning moments)
        {
            Core = new WindSynthCore(AudioSettings.outputSampleRate) { Tuning = tuning };
            Moments = new MomentSynthCore(AudioSettings.outputSampleRate) { Tuning = moments };
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            var core = Core;
            if (core == null) return;
            core.Process(data, channels);
            var moments = Moments;
            if (moments != null) moments.Process(data, channels);
            for (int i = 2; i < channels; i++)
                for (int at = i; at < data.Length; at += channels) data[at] = 0f;
        }
    }
}
