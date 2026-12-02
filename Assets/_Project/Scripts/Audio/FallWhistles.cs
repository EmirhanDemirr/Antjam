using System.Collections.Generic;
using Antjam.Core;
using Antjam.Level;
using GameAudioToolkit;
using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>
    /// "Viuuu": the whistle of a kiwi falling past. Not a cry of pain (that is kiwi_hurt, on landing); the sound
    /// of something small coming down fast.
    ///   - Who: the kiwis of the colony while they fall (KiwiNPC.State.Falling) and the burning meteor kiwis
    ///     (MeteorKiwi). Nothing in their code calls this: it starts by itself (see GameVoices.Boot) and watches.
    ///   - When: about a second before the kiwi passes closest to the listener, or before it lands, whichever
    ///     comes first; only if that happens within earshot. The whistle then covers the pass.
    ///   - Doppler: the voice follows the kiwi and its pitch is bent by how fast the two are closing, more than
    ///     real air would (FlightAudioSettings.fallWhistleDoppler): high coming in, dropping as it goes by.
    ///     Done here, not with Unity's own doppler, so a camera cut cannot make the pitch jump.
    ///   - A kiwi that lands stops whistling at once (its landing sound takes over).
    /// </summary>
    [DefaultExecutionOrder(960)]
    public sealed class FallWhistles : MonoBehaviour
    {
        public static FallWhistles Instance { get; private set; }
        /// <summary>Whistles started so far. For tests.</summary>
        public int WhistleCount { get; private set; }
        /// <summary>Voices sounding right now.</summary>
        public int ActiveVoices { get; private set; }
        /// <summary>Falling kiwis being watched right now.</summary>
        public int Watched => _fallers.Count;
        /// <summary>Of the voice started last: its pitch now (1 = as recorded) and the closing speed (m/s, + = nearing).</summary>
        public float LastPitch { get; private set; } = 1f;
        public float LastClosing { get; private set; }
        /// <summary>For tests: falls seen (colony, meteors), and why a fall did not whistle.</summary>
        public string Stats => $"seen colony {_seenNpc} meteor {_seenMeteor}, judged {_judged}: too far {_far}, chance {_chance}, too soon {_soon}, no voice {_noVoice}";
        int _seenNpc, _seenMeteor, _judged, _far, _chance, _soon, _noVoice;

        const int VoiceCount = 3;
        const float SpeedOfSound = 340f;

        sealed class Faller
        {
            public Transform transform;
            public KiwiNPC npc;          // null for a meteor kiwi
            public Vector3 last, velocity;
            public bool fresh = true, decided;
            // a kiwi of the colony is moved by its own code (its transform lags behind while it falls): ask it
            public Vector3 Position => npc != null ? npc.Position : transform.position;
        }

        sealed class Voice
        {
            public AudioSource source;
            public Faller faller;
            public float basePitch = 1f, baseVolume = 1f, fade = 1f, distance, closing;
            public bool fresh;
        }

        FlightAudioSettings _s;
        GameManager _game;
        readonly Dictionary<Transform, Faller> _fallers = new Dictionary<Transform, Faller>();
        readonly List<Transform> _gone = new List<Transform>();
        Voice[] _voices;
        Voice _lastVoice;
        Vector3 _listenerLast, _listenerVelocity;
        bool _listenerFresh = true;
        float _nextScan, _lastStart = -100f;
        int _lastClip = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this;
            _s = FlightAudioSettings.Get();
            _voices = new Voice[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("Whistle " + i);
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false; source.loop = false;
                source.spatialBlend = 1f; source.dopplerLevel = 0f; source.spread = 30f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.priority = 100;
                _voices[i] = new Voice { source = source };
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;   // paused: the voices are paused with the game
            var director = FlightAudioDirector.Instance;
            Transform listener = director != null ? director.Listener : null;
            if (listener == null) return;

            Vector3 ear = listener.position;
            // a jump of the camera (a cut, a new scene) is not movement
            if (_listenerFresh || (ear - _listenerLast).sqrMagnitude > 60f * 60f * dt * dt * 4f) { _listenerVelocity = Vector3.zero; _listenerFresh = false; }
            else _listenerVelocity = Vector3.Lerp(_listenerVelocity, (ear - _listenerLast) / dt, 1f - Mathf.Exp(-10f * dt));
            _listenerLast = ear;

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.35f;
                if (_game == null) _game = FindAnyObjectByType<GameManager>();
                Scan();
            }

            bool allowed = _s.fallWhistle && _game != null && FlightAudio.Has(Sfx.KiwiViu)
                           // in play, and in the opening fall: the others come down around the player
                           && (_game.CurrentState == GameManager.State.Play || _game.CurrentState == GameManager.State.Intro);

            _gone.Clear();
            foreach (var pair in _fallers)
            {
                var f = pair.Value;
                if (f.transform == null || (f.npc != null && f.npc.CurrentState != KiwiNPC.State.Falling)) { _gone.Add(pair.Key); continue; }
                Vector3 position = f.Position;
                if (f.fresh) { f.fresh = false; f.velocity = Vector3.zero; }
                else f.velocity = Vector3.Lerp(f.velocity, (position - f.last) / dt, 1f - Mathf.Exp(-10f * dt));
                f.last = position;
                if (allowed && !f.decided) Decide(f, position, ear);
            }
            for (int i = 0; i < _gone.Count; i++) _fallers.Remove(_gone[i]);

            DriveVoices(ear, dt);
        }

        // who is falling: the colony's kiwis in their fall, and the meteor kiwis
        void Scan()
        {
            foreach (var npc in FindObjectsByType<KiwiNPC>(FindObjectsInactive.Exclude))
            {
                if (npc.CurrentState != KiwiNPC.State.Falling) continue;
                if (!_fallers.ContainsKey(npc.transform)) { _fallers[npc.transform] = new Faller { transform = npc.transform, npc = npc }; _seenNpc++; }
            }
            foreach (var meteor in FindObjectsByType<MeteorKiwi>(FindObjectsInactive.Exclude))
            {
                if (!_fallers.ContainsKey(meteor.transform)) { _fallers[meteor.transform] = new Faller { transform = meteor.transform }; _seenMeteor++; }
            }
        }

        // one chance per fall: when the pass (or the landing) is about a second away and within earshot
        void Decide(Faller f, Vector3 position, Vector3 ear)
        {
            Vector3 rel = position - ear;
            Vector3 relVelocity = f.velocity - _listenerVelocity;
            float speed = relVelocity.magnitude;
            // (the colony's kiwis come down the eye of the vortex, held up by its rising air: a few m/s is a fall)
            if (f.velocity.y > -2f || speed < 3f) return;   // not falling yet

            float distance = rel.magnitude;
            float pass = -Vector3.Dot(rel, relVelocity) / (speed * speed);   // seconds to the closest point
            float nearest = pass > 0f ? (rel + relVelocity * pass).magnitude : distance;
            float lead = pass > 0f ? pass : 0f;
            if (f.npc != null)
            {
                // a kiwi of the colony comes down on the ground or in the lake: the whistle must end there
                float height = position.y - Lake.SurfaceY;
                if (Physics.Raycast(position, Vector3.down, out RaycastHit hit, 400f, ~(1 << 2), QueryTriggerInteraction.Ignore)) height = Mathf.Min(height > 0f ? height : float.MaxValue, hit.distance);
                if (height > 0f)
                {
                    float landing = height / Mathf.Max(2f, -f.velocity.y);
                    if (landing < lead) { lead = landing; nearest = Mathf.Min(distance, nearest); }
                }
            }
            if (lead > _s.fallWhistleLead) return;
            f.decided = true; _judged++;
            if (nearest > _s.fallWhistleRange) { _far++; return; }
            if (f.npc == null && Random.value > _s.fallWhistleMeteorChance) { _chance++; return; }
            if (Time.unscaledTime - _lastStart < _s.fallWhistleMinGap) { _soon++; return; }
            // how fast the two are closing right now: the whistle starts at the pitch that belongs to it
            float closing = distance > 0.5f ? -Vector3.Dot(rel / distance, relVelocity) : 0f;
            if (!Begin(f, distance, closing)) _noVoice++;
        }

        bool Begin(Faller f, float distance, float closing)
        {
            var library = GameAudio.Library;
            var e = library != null ? library.Find(Sfx.KiwiViu) : null;
            if (e == null || e.clips == null || e.clips.Length == 0) return false;
            Voice voice = null;
            foreach (var v in _voices) if (!v.source.isPlaying) { voice = v; break; }
            if (voice == null) return false;

            int pick = Random.Range(0, e.clips.Length);
            if (e.clips.Length > 1 && pick == _lastClip) pick = (pick + 1) % e.clips.Length;
            _lastClip = pick;
            if (e.clips[pick] == null) return false;

            voice.faller = f;
            voice.basePitch = Mathf.Pow(2f, Random.Range(e.pitchMinSemitones, e.pitchMaxSemitones) / 12f);
            voice.baseVolume = Random.Range(e.volumeMin, e.volumeMax) * _s.fallWhistleVolume;
            voice.fade = 1f; voice.distance = distance; voice.closing = Mathf.Clamp(closing, -80f, 80f); voice.fresh = true;
            var source = voice.source;
            source.clip = e.clips[pick];
            source.minDistance = Mathf.Max(1f, _s.fallWhistleRange * 0.12f);
            source.maxDistance = _s.fallWhistleRange * 1.5f;
            source.transform.position = f.Position;
            source.pitch = voice.basePitch * Shift(voice.closing);
            source.volume = voice.baseVolume * FlightAudio.SfxVolume;
            source.Play();
            _lastStart = Time.unscaledTime;
            _lastVoice = voice;
            WhistleCount++;
            if (f.npc != null && VoiceLobby.Instance != null) VoiceLobby.Instance.Speak(f.npc, source);   // its name tag
            return true;
        }

        // the pitch a listener would hear, with the effect made larger than life
        float Shift(float closing)
        {
            return Mathf.Clamp(SpeedOfSound / Mathf.Max(120f, SpeedOfSound - closing * _s.fallWhistleDoppler), 0.6f, 1.7f);
        }

        void DriveVoices(Vector3 ear, float dt)
        {
            int active = 0;
            foreach (var v in _voices)
            {
                var source = v.source;
                if (!source.isPlaying) { v.faller = null; continue; }
                active++;
                var f = v.faller;
                bool falling = f != null && f.transform != null && (f.npc == null || f.npc.CurrentState == KiwiNPC.State.Falling);
                if (!falling)
                {
                    // landed, or gone: the whistle is cut short, softly
                    v.fade -= dt / 0.12f;
                    if (v.fade <= 0f) { source.Stop(); v.faller = null; continue; }
                }
                else
                {
                    Vector3 position = f.Position;
                    source.transform.position = position;
                    float distance = (position - ear).magnitude;
                    if (v.fresh) v.fresh = false;
                    else v.closing = Mathf.Lerp(v.closing, Mathf.Clamp(-(distance - v.distance) / dt, -80f, 80f), 1f - Mathf.Exp(-14f * dt));
                    v.distance = distance;
                }
                source.pitch = v.basePitch * Shift(v.closing);
                source.volume = v.baseVolume * FlightAudio.SfxVolume * Mathf.Clamp01(v.fade);
                if (v == _lastVoice) { LastPitch = source.pitch / v.basePitch; LastClosing = v.closing; }
            }
            ActiveVoices = active;
        }
    }
}
