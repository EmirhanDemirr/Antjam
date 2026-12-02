using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Audio
{
    /// <summary>Forces a music level, for cutscenes and tests. Auto: the game state decides.</summary>
    public enum MusicMood { Auto, Calm, Flight, Peak }

    /// <summary>
    /// The music of the game, in energy levels:
    ///   menu   : one track in the menu scene;
    ///   ground : one long quiet track, from the fall at the start of a run and whenever the kiwi is on the ground
    ///            (it is paused during a flight and goes on from where it was);
    ///   calm   : the way down from a flight: for a while after landing, before the ground track is back. Its
    ///            stems come in with what the kiwi does: the synths when standing, bass and drums when moving.
    ///            Without a ground track this is the music of the ground;
    ///   flight : in the air on the kiwi's own wings. Two sets take turns so the same loop does not go on for ever;
    ///   peak   : when a sonic burst is charging or has gone off, on a strike, at a long combo.
    /// All sets have the same tempo. A change of set waits for the next bar line of the set that is playing:
    /// the new one starts on that sample (PlayScheduled) and the old one fades behind it.
    /// Made by FlightAudioDirector; the sets are in FlightAudioSettings (Tools > Fatih > Ses Kurulumu fills them).
    /// </summary>
    public sealed class AdaptiveMusic : MonoBehaviour
    {
        public static AdaptiveMusic Instance { get; private set; }

        /// <summary>-1 nothing, 0 calm, 1 flight, 2 peak: the level the game state asks for.</summary>
        public int Tier { get; private set; } = -1;
        /// <summary>Name of the set that is playing ("" if none), and of the one waiting for its bar line.</summary>
        public string CurrentSet => _current >= 0 ? _players[_current].set.name : "";
        public string PendingSet => _pending >= 0 ? _players[_pending].set.name : "";
        /// <summary>0..1: sonic charge, combo and speed, quick up and slow down.</summary>
        public float Excitement { get; private set; }
        /// <summary>0..1: what the kiwi does on the ground (workbench, standing, walking, running).</summary>
        public float Activity { get; private set; }
        /// <summary>0..1: how far the flight music has built up since take-off (its stems come in one after another).</summary>
        public float Build { get; private set; }
        public bool MenuPlaying => _menu != null && _menu.isPlaying;
        public float MenuLevel => _menuLevel;
        /// <summary>The quiet ground track: is it sounding, how far it is faded in (0..1), where it is (seconds).</summary>
        public bool GroundPlaying => _ground != null && _ground.isPlaying;
        public float GroundLevel => _groundLevel;
        public float GroundTime => _ground != null ? _ground.time : 0f;
        /// <summary>Seconds of the calm set left after a landing, before the ground track returns.</summary>
        public float Cooldown => _cool;
        /// <summary>How many times the set changed.</summary>
        public int Switches { get; private set; }
        /// <summary>Seconds from asking for the last change to its bar line.</summary>
        public float LastWait { get; private set; }
        /// <summary>0..1: how far the music is pulled down right now (after a burst or a strike).</summary>
        public float Duck => _duck;

        sealed class Player
        {
            public MusicSet set;
            public AudioSource[] sources;
            public float[] levels;
            public float fade;
            public bool playing;
            public double startDsp, length, bar;
            public int entries;   // how many times this set was started
            public int pass;      // entries + rounds played since the last start: stems can sit out every other pass
        }

        FlightAudioSettings _s;
        Player[] _players = new Player[0];
        int _current = -1, _pending = -1, _lastFlightSet = -1;
        double _pendingAt;
        AudioSource _menu, _ground;
        float _menuLevel, _groundLevel, _cool;
        bool _groundPaused;
        Scene _scene;
        bool _flight, _peak;
        float _airTime, _groundTime, _peakTime, _peakRest, _sceneTime;
        int _lastBurst, _lastStrike;
        float _duck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this;
            _s = FlightAudioSettings.Get();
            var sets = _s.musicSets ?? new MusicSet[0];
            _players = new Player[sets.Length];
            for (int i = 0; i < sets.Length; i++)
            {
                var set = sets[i];
                var stems = set != null && set.stems != null ? set.stems : new MusicStem[0];
                var p = new Player { set = set ?? new MusicSet(), sources = new AudioSource[stems.Length], levels = new float[stems.Length] };
                for (int k = 0; k < stems.Length; k++)
                {
                    var stem = stems[k];
                    if (stem == null || stem.clip == null || stem.gain <= 0f) continue;
                    p.sources[k] = Source(set.name + " " + stem.name + " " + k, stem.clip, 4);
                    if (p.length <= 0.0) p.length = (double)stem.clip.samples / stem.clip.frequency;   // the first stem is the ruler
                }
                p.bar = p.length / Mathf.Max(1, p.set.bars);
                _players[i] = p;
            }
            if (_s.menuMusic != null) _menu = Source("menu", _s.menuMusic, 6);
            if (_s.groundMusic != null && _s.groundMusicGain > 0f) _ground = Source("ground", _s.groundMusic, 6);
            _lastBurst = FlightAudio.SonicBurstCount; _lastStrike = FlightAudio.StrikeCount;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        AudioSource Source(string label, AudioClip clip, int priority)
        {
            var go = new GameObject("Music " + label);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.spatialBlend = 0f; s.playOnAwake = false; s.volume = 0f; s.priority = priority;
            s.bypassReverbZones = true; s.bypassEffects = true; s.ignoreListenerPause = true; s.dopplerLevel = 0f;
            return s;
        }

        /// <summary>Volume (0..1, before gains) of a stem of a set right now. For meters and tests.</summary>
        public float StemLevel(string setName, string stemName)
        {
            foreach (var p in _players)
            {
                if (p == null || p.set.name != setName || !p.playing) continue;
                for (int k = 0; k < p.set.stems.Length; k++)
                    if (p.set.stems[k] != null && p.set.stems[k].name == stemName) return p.levels[k] * p.fade;
            }
            return 0f;
        }

        void Update()
        {
            // a scene that has just loaded reports one very long frame: fades must not jump with it
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 1e-4f, 0.1f);
            double now = AudioSettings.dspTime;
            var scene = SceneManager.GetActiveScene();
            bool newScene = scene != _scene;
            if (newScene) { _scene = scene; _sceneTime = Time.unscaledTime; }
            bool menu = scene.name == _s.menuScene;
            bool on = FlightAudio.MusicWanted && !menu;
            // the music steps back for a moment under a sonic burst or a strike, so the hit lands
            _duck = Mathf.MoveTowards(_duck, 0f, dt / Mathf.Max(0.1f, _s.musicDuckSeconds));
            float master = _s.musicVolume * FlightAudio.MusicVolume * (1f - _duck);

            Decide(dt, on);
            // on the ground no set plays (only the place is heard, or the quiet ground track if there is one),
            // except on the way down from a flight
            bool noSet = Tier == 0 && _cool <= 0f && (_ground != null || !_s.calmSetOnGround);
            bool ground = _ground != null && noSet;
            int want = noSet ? -1 : Pick(Tier);
            int target = _pending >= 0 ? _pending : _current;
            if (want != target) Schedule(want, now);

            // the bar line has come: the waiting set is the one that plays
            if (_pending >= 0 && now >= _pendingAt)
            {
                _current = _pending; _pending = -1;
                if (_players[_current].set.tier == 1) _lastFlightSet = _current;
                Switches++;
            }
            Swap(now);

            for (int i = 0; i < _players.Length; i++)
            {
                var p = _players[i];
                if (p == null || !p.playing) continue;
                bool live = i == _current || i == _pending;
                p.pass = p.entries + (p.length > 0.0 && now > p.startDsp ? (int)((now - p.startDsp) / p.length) : 0);
                p.fade = live ? Mathf.MoveTowards(p.fade, 1f, dt / Mathf.Max(0.05f, _s.musicEntryFade))
                              : Mathf.MoveTowards(p.fade, 0f, dt / Mathf.Max(0.05f, _current < 0 ? 1.5f : _s.musicSetFade));
                if (!live && p.fade <= 0f) { Halt(p); continue; }
                float fade = Smooth(p.fade) * p.set.gain * master;
                for (int k = 0; k < p.sources.Length; k++)
                {
                    var source = p.sources[k];
                    if (source == null) continue;
                    p.levels[k] = Mathf.MoveTowards(p.levels[k], StemWant(p, p.set.stems[k]), dt / Mathf.Max(0.05f, _s.musicStemFade));
                    source.volume = Smooth(p.levels[k]) * p.set.stems[k].gain * fade;
                }
            }

            if (_ground != null)
            {
                // a new run: the track starts from its beginning (it opens with the forest)
                if (newScene) { _ground.Stop(); _ground.time = 0f; _groundPaused = false; _groundLevel = 0f; }
                // quickly in at the start of a run (the fall is short), gently when it comes back after a flight
                _groundLevel = Mathf.MoveTowards(_groundLevel, ground ? 1f : 0f, dt / (!ground ? 1.5f : _groundPaused || _ground.time > 5f ? 2.5f : 1.2f));
                if (_groundLevel > 0f && !_ground.isPlaying)
                {
                    if (_groundPaused) _ground.UnPause(); else _ground.Play();
                    _groundPaused = false;
                }
                else if (_groundLevel <= 0f && _ground.isPlaying)
                {
                    if (on) { _ground.Pause(); _groundPaused = true; }   // a flight: go on from here after landing
                    else { _ground.Stop(); _groundPaused = false; }
                }
                _ground.volume = Smooth(_groundLevel) * _s.groundMusicGain * master;
            }

            if (_menu != null)
            {
                // after Play the menu music goes on through the fall, fading; the splash ends it
                bool falling = !menu && (FlightAudio.Intro || Time.unscaledTime - _sceneTime < 1.2f);
                float seconds = menu ? 1f : falling ? _s.menuFallFadeSeconds : _s.menuEndFadeSeconds;
                _menuLevel = Mathf.MoveTowards(_menuLevel, menu ? 1f : 0f, dt / Mathf.Max(0.05f, seconds));
                if (menu && !_menu.isPlaying) _menu.Play();
                _menu.volume = Smooth(_menuLevel) * _s.menuMusicGain * master;
                if (!menu && _menuLevel <= 0f && _menu.isPlaying) _menu.Stop();
            }
        }

        // ------------------------------------------------------------------ which level

        void Decide(float dt, bool on)
        {
            bool fresh = FlightAudio.HasReport && Time.unscaledTime - FlightAudio.ReportTime < 0.5f;
            var st = FlightAudio.State;
            bool focus = FlightAudio.Crafting;

            // a paused game sends no reports: keep what was decided
            if (Time.timeScale > 0f)
            {
                bool flying = fresh && !st.grounded && FlightAudio.HasWing;
                if (flying) { _airTime += dt; _groundTime = 0f; } else { _groundTime += dt; _airTime = 0f; }
                if (!_flight && _airTime >= _s.musicFlightAfter) _flight = true;
                if (_flight && (_groundTime >= _s.musicCalmAfter || focus)) _flight = false;
                // after a flight the calm set brings the music down before the ground track is back
                if (_flight) _cool = Mathf.Max(0f, _s.musicCooldownSeconds);
                else if (focus) _cool = 0f;
                else _cool = Mathf.Max(0f, _cool - dt);

                float target = 0f;
                if (_flight)
                {
                    if (FlightAudio.SonicCharge > 0.05f) target = Mathf.Max(target, 0.45f + 0.55f * FlightAudio.SonicCharge);
                    if (FlightAudio.ComboStep >= 1) target = Mathf.Max(target, Mathf.Min(1f, 0.3f + 0.17f * FlightAudio.ComboStep));
                    target = Mathf.Max(target, 0.6f * Mathf.InverseLerp(0.55f, 1f, FlightAudio.Speed01));
                }
                Excitement = target > Excitement ? Mathf.MoveTowards(Excitement, target, dt * 3f)
                                                 : Mathf.MoveTowards(Excitement, target, dt / Mathf.Max(0.5f, _s.musicPeakRelease));
                if (FlightAudio.SonicBurstCount != _lastBurst)
                {
                    _lastBurst = FlightAudio.SonicBurstCount;
                    _duck = Mathf.Max(_duck, _s.musicDuck);
                    if (_flight) Excitement = 1f;
                }
                if (FlightAudio.StrikeCount != _lastStrike)
                {
                    _lastStrike = FlightAudio.StrikeCount;
                    _duck = Mathf.Max(_duck, _s.musicDuck * 0.6f);
                    if (_flight) Excitement = Mathf.Max(Excitement, 0.9f);
                }

                _peakRest = Mathf.Max(0f, _peakRest - dt);
                if (!_flight) _peak = false;
                else if (!_peak) { if (Excitement >= _s.musicPeakOn && _peakRest <= 0f) { _peak = true; _peakTime = 0f; } }
                else
                {
                    _peakTime += dt;
                    if (_peakTime >= _s.musicPeakHold && Excitement < _s.musicPeakOff) _peak = false;
                    // dive after dive: the peak does not stay for ever, a flight set gets a turn in between
                    else if (_s.musicPeakMaxSeconds > 0f && _peakTime >= _s.musicPeakMaxSeconds) { _peak = false; _peakRest = _s.musicPeakRestSeconds; }
                }

                // the flight music builds up: its stems come in one after another, sooner when the flying is fast
                if (_peak) Build = 1f;
                else if (_flight) Build = Mathf.MoveTowards(Build, 1f, dt / Mathf.Max(0.5f, _s.musicBuildSeconds) * (1f + 2f * Excitement));
                else Build = Mathf.MoveTowards(Build, 0f, dt / 6f);

                float activity;
                if (focus) activity = 0.1f;
                else if (!fresh) activity = 0.45f;
                else if (!st.grounded) activity = 1f;
                else activity = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.5f, 9f, new Vector2(st.velocity.x, st.velocity.z).magnitude));
                Activity = Mathf.MoveTowards(Activity, activity, dt * 1.2f);
            }

            int tier = !_flight ? 0 : _peak ? 2 : 1;
            if (FlightAudio.Mood != MusicMood.Auto) tier = FlightAudio.Mood == MusicMood.Calm ? 0 : FlightAudio.Mood == MusicMood.Flight ? 1 : 2;
            Tier = on ? tier : -1;
        }

        float StemWant(Player p, MusicStem stem)
        {
            if (stem.pass == 1 && (p.pass & 1) == 0) return 0f;
            if (stem.pass == 2 && (p.pass & 1) == 1) return 0f;
            if (stem.to <= 0f && stem.from <= 0f) return 1f;
            float x = p.set.tier == 0 ? Activity : Build;
            if (stem.to <= stem.from) return x >= stem.from ? 1f : 0f;
            return Mathf.Clamp01((x - stem.from) / (stem.to - stem.from));
        }

        // the set for a level: the one already playing if it fits, otherwise the next in turn; a level with no set
        // falls back to the nearest lower one
        int Pick(int tier)
        {
            if (tier < 0) return -1;
            int target = _pending >= 0 ? _pending : _current;
            for (int t = tier; t >= 0; t--)
            {
                if (target >= 0 && Usable(target) && _players[target].set.tier == t) return target;
                int first = -1, other = -1;
                for (int i = 0; i < _players.Length; i++)
                {
                    if (!Usable(i) || _players[i].set.tier != t) continue;
                    if (first < 0) first = i;
                    if (other < 0 && i != _lastFlightSet) other = i;
                }
                if (first >= 0) return t == 1 && other >= 0 ? other : first;
            }
            return -1;
        }

        bool Usable(int i) { return i >= 0 && i < _players.Length && _players[i] != null && _players[i].length > 0.0; }

        // ------------------------------------------------------------------ changing the set

        void Schedule(int want, double now)
        {
            // a set that was waiting for its bar line has not sounded yet: take it back
            if (_pending >= 0) { Halt(_players[_pending]); _pending = -1; }
            if (want == _current) return;
            if (want < 0) { _current = -1; return; }   // everything fades out

            double at = now + 0.12;
            var current = _current >= 0 ? _players[_current] : null;
            bool fromSilence = current == null || !current.playing;
            if (!fromSilence && current.bar > 0.0)
                at = current.startDsp + Math.Ceiling((now + 0.12 - current.startDsp) / current.bar) * current.bar;
            LastWait = (float)(at - now);
            Begin(_players[want], at, fromSilence);
            _pending = want; _pendingAt = at;
        }

        // two flight sets: after a few rounds of one, the other takes over at the end of the round
        void Swap(double now)
        {
            if (_pending >= 0 || _current < 0 || _s.musicSwapAfterLoops <= 0 || Tier != 1) return;
            var current = _players[_current];
            if (current.set.tier != 1 || !current.playing) return;
            double end = current.startDsp + _s.musicSwapAfterLoops * current.length;
            if (now >= end - 0.05) { if (now >= end) current.startDsp = end; return; }   // too late for this round: count from here
            if (now < end - 0.5) return;
            int other = -1;
            for (int i = 0; i < _players.Length; i++) if (i != _current && Usable(i) && _players[i].set.tier == 1) { other = i; break; }
            if (other < 0) return;
            Begin(_players[other], end, false);
            _pending = other; _pendingAt = end;
        }

        void Begin(Player p, double at, bool fadeIn)
        {
            p.fade = fadeIn ? 0f : 1f;
            p.entries++; p.pass = p.entries;
            for (int k = 0; k < p.sources.Length; k++)
            {
                var source = p.sources[k];
                if (source == null) continue;
                source.Stop();
                source.timeSamples = 0;
                p.levels[k] = StemWant(p, p.set.stems[k]);
                source.volume = fadeIn ? 0f : Smooth(p.levels[k]) * p.set.stems[k].gain * p.set.gain * _s.musicVolume * FlightAudio.MusicVolume;
                source.PlayScheduled(at);
            }
            p.playing = true;
            p.startDsp = at;
        }

        static void Halt(Player p)
        {
            foreach (var source in p.sources) if (source != null) { source.Stop(); source.volume = 0f; }
            p.playing = false; p.fade = 0f;
        }

        static float Smooth(float x) { return x * x * (3f - 2f * x); }
    }
}
