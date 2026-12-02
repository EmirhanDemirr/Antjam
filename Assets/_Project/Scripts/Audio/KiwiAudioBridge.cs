using Antjam.Flight;
using Antjam.Wind;
using Antjam.Wings;
using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>
    /// Connects the game to the audio without touching the game code: finds the KiwiController in the scene and
    /// tells FlightAudio what it is doing, every physics step.
    ///   - flight state (speed, wind, turbulence, tuck, bank), wing materials and damage, altitude range, wind field;
    ///   - the controller's events: hard impacts, splash, broken wings, the pop out of a dive, wall jumps;
    ///   - what the controller has no event for: wing beats (the flap counter), take-off, landing;
    ///   - until the game has these mechanics itself: the sonic tension and burst from the airspeed, and the near
    ///     miss whoosh from obstacles passing close at speed (both can be turned off in FlightAudioSettings, and
    ///     switch themselves off once the game calls FlightAudio.SonicBurst / NearMiss).
    /// The prototype's own WindAudio component is switched off while this runs (two winds would play at once).
    /// Starts by itself in every scene.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class KiwiAudioBridge : MonoBehaviour
    {
        public static KiwiAudioBridge Instance { get; private set; }
        /// <summary>The controller being listened to, null in scenes without one.</summary>
        public KiwiController Kiwi => _kiwi;
        public int FlapCount { get; private set; }
        public int LandCount { get; private set; }

        const int ObstacleMask = ~(1 << 2);   // the kiwi and its children are on layer 2

        FlightAudioSettings _settings;
        KiwiController _kiwi;
        WingDesignerUI _designer;
        float _nextSearch;

        float _lastFlaps;
        KiwiController.Mode _lastMode;
        WingDesign _lastDesign;
        float _lastWood = -1f, _lastMetal, _lastFabric;
        bool _hadWings, _lastFolded, _lastStalled;
        float _lastVerticalSpeed;
        bool _sonicArmed = true;
        bool _near;
        float _nearCooldown, _impactTime = -10f;
        Antjam.Core.GameManager _game;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("[Audio] KiwiAudioBridge");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<KiwiAudioBridge>();
        }

        void Awake() { _settings = FlightAudioSettings.Get(); }

        void Update()
        {
            if (_kiwi == null)
            {
                if (Time.unscaledTime < _nextSearch) return;
                _nextSearch = Time.unscaledTime + 0.5f;
                var kiwi = FindAnyObjectByType<KiwiController>();
                if (kiwi != null) Attach(kiwi);
                return;
            }

            // the crafting table: the wind steps back while the designer is open
            if (_designer == null) _designer = FindAnyObjectByType<WingDesignerUI>();
            if (_game == null) _game = FindAnyObjectByType<Antjam.Core.GameManager>();
            bool trading = _game != null && _game.CurrentState == Antjam.Core.GameManager.State.Trading;
            FlightAudio.SetCrafting((_designer != null && _designer.IsOpen) || trading);
            // the fall at the start: a held-back wind under the calm music
            FlightAudio.SetIntro(_game != null && _game.CurrentState == Antjam.Core.GameManager.State.Intro);
        }

        void Attach(KiwiController kiwi)
        {
            _kiwi = kiwi;
            _lastFlaps = kiwi.Flaps;
            _lastMode = kiwi.CurrentMode;
            _lastDesign = null; _lastWood = -1f; _hadWings = false;
            _sonicArmed = true; _near = false;

            kiwi.HardImpact += OnHardImpact;
            kiwi.Splashed += OnSplashed;
            kiwi.WingsBrokeEvent += OnWingsBroke;
            kiwi.UnfoldPopped += OnUnfoldPopped;
            kiwi.WallJumped += OnWallJumped;
            kiwi.Stunned += OnStunned;
            kiwi.Boosted += OnBoosted;
            kiwi.Launched += OnLaunched;
            kiwi.Bonked += OnBonked;

            // one wind is enough: the prototype's placeholder gives way to the full system
            foreach (var old in FindObjectsByType<WindAudio>(FindObjectsInactive.Include))
                if (old.enabled) old.enabled = false;

            FlightAudio.WindAt = WindField.SampleGlobal;
            var field = WindField.Instance;
            if (field != null) FlightAudio.SetAltitudeRange(field.Center.y, field.Center.y + field.pitHeight);
        }

        Vector3 KiwiPosition => _kiwi != null ? _kiwi.transform.position : Vector3.zero;

        void OnHardImpact(float speed)
        {
            _impactTime = Time.time;
            FlightAudio.Impact(speed, KiwiPosition);
            // a hard one hurts: the kiwi says so
            if (speed >= 9f) FlightAudio.Hurt(KiwiPosition, Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(9f, 25f, speed)));
        }
        // a real fall into the water gets the recorded splash; bobbing at the surface only a small one
        void OnSplashed()
        {
            float speed = _kiwi != null ? _kiwi.Velocity.magnitude : 10f;
            FlightAudio.Splash(Mathf.InverseLerp(3f, 25f, speed), speed < 9f);
        }
        void OnWingsBroke() { FlightAudio.WingBreak(); FlightAudio.Hurt(KiwiPosition, 1f); }
        // running take-off: the strong first wing beat and a happy chirp
        void OnLaunched(float power) { FlightAudio.Dash(1f); FlightAudio.Talk(KiwiPosition, 0.85f, 1.5f); }
        // bumped into another kiwi
        void OnBonked(Vector3 point, float speed)
        {
            FlightAudio.Impact(Mathf.Max(6f, speed), point);
            FlightAudio.Hurt(point, Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(3f, 18f, speed)));
        }
        void OnUnfoldPopped() { FlightAudio.PullUp(Mathf.InverseLerp(10f, 45f, _kiwi != null ? _kiwi.Airspeed : 20f) * 0.7f + 0.3f); FlightAudio.Play(Sfx.WingOpen); }
        // knocked silly by a slow hit on a rock: the thud, and the kiwi's own complaint if there is a recording
        void OnStunned(float seconds)
        {
            FlightAudio.Impact(9f, _kiwi != null ? _kiwi.transform.position : Vector3.zero);
            FlightAudio.Play(Sfx.KiwiScared);
            FlightAudio.Hurt(KiwiPosition, 1f);
        }

        // Space in the water throws the kiwi forward: a small splash (flaps and jumps are heard elsewhere)
        void OnBoosted(Vector3 direction, float power)
        {
            if (_kiwi != null && _kiwi.CurrentMode == KiwiController.Mode.Water) FlightAudio.Splash(0.35f, true);
        }

        void OnWallJumped() { FlightAudio.Land(0.5f); FlightAudio.Flap(0.8f); FlapCount++; }

        void FixedUpdate()
        {
            var kiwi = _kiwi;
            if (kiwi == null) return;
            var mode = kiwi.CurrentMode;
            if (mode == KiwiController.Mode.Frozen) { _lastMode = mode; return; }   // at the table: nothing moves

            Vector3 position = kiwi.transform.position;
            Vector3 velocity = kiwi.Velocity;
            bool air = mode == KiwiController.Mode.Air || mode == KiwiController.Mode.Scripted;
            bool grounded = mode == KiwiController.Mode.Ground || mode == KiwiController.Mode.Water;

            FlightAudio.Report(new FlightAudioState
            {
                position = position,
                velocity = velocity,
                wind = kiwi.Wind,
                turbulence = kiwi.Turbulence,
                grounded = grounded,
                dive = kiwi.Tuck,
                bank = kiwi.maxRoll > 0f ? Mathf.Clamp(kiwi.Roll / kiwi.maxRoll, -1f, 1f) : 0f,
            });

            Wing(kiwi);
            float airspeed = (velocity - kiwi.Wind).magnitude;

            // wing beats: the controller spends one flap from its counter
            if (kiwi.Flaps < _lastFlaps - 0.5f) { FlightAudio.Flap(1f); FlapCount++; }
            _lastFlaps = kiwi.Flaps;

            // take-off and landing
            if (mode != _lastMode)
            {
                if (_lastMode == KiwiController.Mode.Ground && mode == KiwiController.Mode.Air && velocity.y > 2f && kiwi.HasWings) { FlightAudio.Flap(0.85f); FlightAudio.Dash(1f); FlapCount++; }
                if (_lastMode == KiwiController.Mode.Air && mode == KiwiController.Mode.Ground) { FlightAudio.Land(Mathf.InverseLerp(1f, 12f, -_lastVerticalSpeed)); LandCount++; }
                _lastMode = mode;
            }
            _lastVerticalSpeed = velocity.y;

            // folding and spreading the wings, losing the air (recordings only: the synth already follows them)
            bool folded = kiwi.Folded;
            if (folded != _lastFolded) { if (folded) FlightAudio.Play(Sfx.WingClose); _lastFolded = folded; }
            bool stalled = kiwi.Stalled && mode == KiwiController.Mode.Air;
            if (stalled && !_lastStalled) FlightAudio.Play(Sfx.WingStall);
            _lastStalled = stalled;

            Sonic(air && mode == KiwiController.Mode.Air, airspeed);
            NearMiss(mode == KiwiController.Mode.Air, position, velocity, airspeed);
        }

        void Wing(KiwiController kiwi)
        {
            bool wings = kiwi.HasWings;
            var design = kiwi.Design;
            if (wings)
            {
                if (!_hadWings || design != _lastDesign || design.wood != _lastWood || design.metal != _lastMetal || design.fabric != _lastFabric)
                {
                    FlightAudio.SetWing(design.wood, design.metal, design.fabric);
                    _lastDesign = design; _lastWood = design.wood; _lastMetal = design.metal; _lastFabric = design.fabric;
                }
                FlightAudio.SetDamage(kiwi.Stats.maxHP > 0f ? 1f - kiwi.WingHP / kiwi.Stats.maxHP : 0f);
            }
            else if (_hadWings || _lastWood < 0f)
            {
                FlightAudio.ClearWing();
                FlightAudio.SetDamage(0f);
                _lastWood = 0f; _lastDesign = null;
            }
            _hadWings = wings;
        }

        // the tension as the speed nears the threshold, the burst when it gets there; armed again once slow
        void Sonic(bool flying, float airspeed)
        {
            if (!_settings.autoSonic || FlightAudio.SonicByGame) return;
            if (!flying) { FlightAudio.SonicCharge = 0f; return; }
            if (_sonicArmed)
            {
                FlightAudio.SonicCharge = Mathf.InverseLerp(_settings.sonicChargeFromSpeed, _settings.sonicSpeed, airspeed);
                if (airspeed >= _settings.sonicSpeed)
                {
                    _sonicArmed = false;
                    FlightAudio.SonicCharge = 0f;
                    FlightAudio.FireSonicBurst(1f);
                }
            }
            else
            {
                FlightAudio.SonicCharge = 0f;
                if (airspeed < _settings.sonicRearmSpeed) _sonicArmed = true;
            }
        }

        // an obstacle beside the flight path, close, at speed: a whoosh on that side as it arrives
        void NearMiss(bool flying, Vector3 position, Vector3 velocity, float airspeed)
        {
            _nearCooldown -= Time.fixedDeltaTime;
            if (!_settings.autoNearMiss || FlightAudio.NearMissByGame) return;
            float speed = velocity.magnitude;
            if (!flying || speed < _settings.nearMissMinSpeed) { _near = false; return; }

            Vector3 forward = velocity / speed;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(forward, right);
            float range = _settings.nearMissDistance;

            float side = 0f, closest = range;
            Probe(position, right, 1f, ref closest, ref side);
            Probe(position, -right, -1f, ref closest, ref side);
            Probe(position, up, 0f, ref closest, ref side);
            Probe(position, -up, 0f, ref closest, ref side);
            bool hit = closest < range;

            if (hit && !_near && _nearCooldown <= 0f && Time.time - _impactTime > 0.3f)
            {
                float power = Mathf.InverseLerp(_settings.nearMissMinSpeed, 45f, speed) * 0.6f + 0.4f * (1f - closest / range);
                FlightAudio.FireNearMiss(side, power);
                _nearCooldown = 0.45f;
            }
            _near = hit;
        }

        static void Probe(Vector3 from, Vector3 direction, float sideOfThis, ref float closest, ref float side)
        {
            if (!Physics.Raycast(from, direction, out RaycastHit hit, closest, ObstacleMask, QueryTriggerInteraction.Ignore)) return;
            if (hit.distance < closest) { closest = hit.distance; side = sideOfThis; }
        }

        void OnDestroy()
        {
            if (_kiwi == null) return;
            _kiwi.HardImpact -= OnHardImpact;
            _kiwi.Splashed -= OnSplashed;
            _kiwi.WingsBrokeEvent -= OnWingsBroke;
            _kiwi.UnfoldPopped -= OnUnfoldPopped;
            _kiwi.WallJumped -= OnWallJumped;
            _kiwi.Stunned -= OnStunned;
            _kiwi.Boosted -= OnBoosted;
            _kiwi.Launched -= OnLaunched;
            _kiwi.Bonked -= OnBonked;
        }
    }
}
