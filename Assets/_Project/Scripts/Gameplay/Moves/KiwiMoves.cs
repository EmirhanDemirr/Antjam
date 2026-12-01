using System;
using System.Collections;
using System.Collections.Generic;
using Antjam.Audio;
using Antjam.Core;
using Antjam.Flight;
using Antjam.Level;
using Antjam.Wind;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Moves
{
    /// <summary>
    /// The flight moves that turn flying into the game: CRAFT, DIVE, STRIKE, ASCEND.
    ///   - Dive: folded wings pointing down accelerate hard (heavier wings harder).
    ///   - Pull-up: letting go of the dive at speed trades the speed for height, with a helping push.
    ///   - Sonic burst: past a speed threshold a shock wave goes off; debris around is blown apart, the kiwi surges.
    ///   - Falcon strike: diving into a piece of debris smashes it and throws the kiwi back up.
    ///   - Near miss: passing an obstacle closely at speed.
    ///   - Combo: these chained together; while it lasts the kiwi gets a tailwind.
    /// Adds itself to the KiwiController at runtime and only reads the controller and pushes its Rigidbody:
    /// the controller, the prefab and the scene are not changed. Tuning: Resources/KiwiMovesSettings.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class KiwiMoves : MonoBehaviour
    {
        public static KiwiMoves Instance { get; private set; }

        // state others read (HUD, tests)
        public float Airspeed { get; private set; }
        /// <summary>0..1 how close the speed is to a sonic burst.</summary>
        public float SonicCharge { get; private set; }
        public bool SonicArmed => _sonicArmed;
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        /// <summary>0..1 time left before the combo is lost.</summary>
        public float ComboTimeLeft01 => Combo > 0 ? Mathf.Clamp01(_comboTimer / Mathf.Max(0.1f, _settings.comboSeconds)) : 0f;
        /// <summary>1 right after a sonic burst, falling to 0 as its strike window runs out.</summary>
        public float StrikeWindow01 => Mathf.Clamp01(_strikeWindow / Mathf.Max(0.1f, _settings.sonicStrikeWindow));
        public int SonicBursts { get; private set; }
        public int Strikes { get; private set; }
        public int NearMisses { get; private set; }
        public int RingsPassed { get; private set; }
        public KiwiController Kiwi => _kiwi;

        /// <summary>A move happened: its name ("SONIC BURST", "STRIKE", "NEAR MISS", "RING", "PULL-UP") and the combo after it.</summary>
        public event Action<string, int> MoveDone;
        public event Action ComboLost;

        const int ObstacleMask = ~(1 << 2);   // the kiwi and its children are on layer 2

        KiwiMovesSettings _settings;
        KiwiController _kiwi;
        Rigidbody _body;
        CameraRig _camera;
        GameManager _game;

        bool _sonicArmed = true;
        float _strikeWindow, _zoomTimer, _zoomPower, _comboTimer;
        bool _near;
        float _nearCooldown, _impactTime = -10f, _impactFxTime = -10f;
        readonly RaycastHit[] _hits = new RaycastHit[8];
        readonly HashSet<Collider> _shattered = new HashSet<Collider>();
        readonly Collider[] _overlap = new Collider[64];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Attach(); }

        static void Attach()
        {
            var kiwi = FindAnyObjectByType<KiwiController>();
            if (kiwi == null || kiwi.GetComponent<KiwiMoves>() != null) return;
            kiwi.gameObject.AddComponent<KiwiMoves>();
        }

        void Awake()
        {
            Instance = this;
            _settings = KiwiMovesSettings.Get();
            _kiwi = GetComponent<KiwiController>();
            _body = GetComponent<Rigidbody>();
            _kiwi.UnfoldPopped += OnUnfoldPopped;
            _kiwi.HardImpact += OnHardImpact;
        }

        void Start()
        {
            _camera = FindAnyObjectByType<CameraRig>();
            _game = FindAnyObjectByType<GameManager>();
            if (_settings.ringsEnabled) WindRing.SpawnAll(_settings);
            if (_settings.hud && GetComponent<MovesHud>() == null) gameObject.AddComponent<MovesHud>();
            if (_settings.speedLines) MovesFx.EnsureSpeedLines(this);
            if (GetComponent<MouseAim>() == null) gameObject.AddComponent<MouseAim>();
            if (GetComponent<FlightAssist>() == null) gameObject.AddComponent<FlightAssist>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_kiwi != null) { _kiwi.UnfoldPopped -= OnUnfoldPopped; _kiwi.HardImpact -= OnHardImpact; }
        }

        bool Playing => _kiwi.InputEnabled && (_game == null || _game.CurrentState == GameManager.State.Play);

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            var mode = _kiwi.CurrentMode;
            bool flying = mode == KiwiController.Mode.Air && _kiwi.HasWings && Playing;
            Vector3 velocity = _body.linearVelocity;
            Airspeed = (velocity - _kiwi.Wind).magnitude;
            _strikeWindow -= dt;
            _nearCooldown -= dt;

            if (!flying)
            {
                SonicCharge = 0f;
                _zoomTimer = 0f;
                _near = false;
                if (!_sonicArmed && Airspeed < _settings.sonicRearmSpeed) _sonicArmed = true;
                // feet on the ground or in the water: the run is over
                if (Combo > 0 && (mode == KiwiController.Mode.Ground || mode == KiwiController.Mode.Water || !_kiwi.HasWings)) LoseCombo();
                if (_settings.sonicEnabled) FlightAudio.SetSonicCharge(0f);
                return;
            }

            float speed = velocity.magnitude;
            Vector3 direction = speed > 0.5f ? velocity / speed : transform.forward;

            Dive(direction);
            Zoom(direction, dt);
            Sonic(direction);
            Strike(direction, speed, dt);
            NearMiss(direction, speed);
            ComboTick(direction, dt);
        }

        // ------------------------------------------------------------------ dive and pull-up

        void Dive(Vector3 direction)
        {
            if (!_settings.diveEnabled || _kiwi.Tuck < 0.5f) return;
            float steep = Mathf.Clamp01(-direction.y * 1.25f);   // 0 level, 1 from about 53 degrees down
            if (steep <= 0f) return;
            float heavy = Mathf.InverseLerp(3.3f, 4.9f, _body.mass);
            float accel = _settings.diveAccel * Mathf.Lerp(_settings.diveLightFactor, _settings.diveHeavyFactor, heavy);
            _body.AddForce(direction * (accel * steep * _kiwi.Tuck), ForceMode.Acceleration);
        }

        void OnUnfoldPopped()
        {
            if (!_settings.zoomEnabled || !Playing) return;
            _zoomPower = Mathf.InverseLerp(14f, 42f, Airspeed);
            if (_zoomPower <= 0f) return;
            _zoomTimer = _settings.zoomSeconds;
            if (_zoomPower > 0.45f) Register("PULL-UP");
            if (_camera != null) _camera.Shake(0.12f + 0.2f * _zoomPower);
            MovesFx.FovPunch(4f + 8f * _zoomPower);
        }

        void Zoom(Vector3 direction, float dt)
        {
            if (_zoomTimer <= 0f) return;
            _zoomTimer -= dt;
            if (_kiwi.Tuck > 0.5f) { _zoomTimer = 0f; return; }   // folded again: the pull-up is over
            float left = Mathf.Clamp01(_zoomTimer / Mathf.Max(0.1f, _settings.zoomSeconds));
            _body.AddForce(direction * (_settings.zoomAccel * _zoomPower * left), ForceMode.Acceleration);
        }

        // ------------------------------------------------------------------ sonic burst

        void Sonic(Vector3 direction)
        {
            if (!_settings.sonicEnabled) return;
            if (!_sonicArmed)
            {
                SonicCharge = 0f;
                if (Airspeed < _settings.sonicRearmSpeed) _sonicArmed = true;
                FlightAudio.SetSonicCharge(0f);
                return;
            }
            SonicCharge = Mathf.InverseLerp(_settings.sonicChargeFromSpeed, _settings.sonicSpeed, Airspeed);
            if (Airspeed < _settings.sonicSpeed) { FlightAudio.SetSonicCharge(SonicCharge); return; }

            // the burst
            _sonicArmed = false;
            SonicCharge = 0f;
            SonicBursts++;
            _strikeWindow = _settings.sonicStrikeWindow;
            FlightAudio.SonicBurst();
            _body.AddForce(direction * _settings.sonicSurge, ForceMode.VelocityChange);
            Vector3 position = _body.position;
            MovesFx.SonicBurst(position, direction, _settings.sonicRadius);
            MovesFx.FovPunch(16f);
            if (_settings.hitStop) MovesFx.HitStop(0.07f);
            if (_camera != null) _camera.Shake(0.6f);
            Register("SONIC BURST");

            // the shock wave takes the debris around with it; each piece counts
            int count = Physics.OverlapSphereNonAlloc(position, _settings.sonicRadius, _overlap, ObstacleMask, QueryTriggerInteraction.Ignore);
            int broken = 0;
            for (int i = 0; i < count; i++)
                if (IsDebris(_overlap[i]) && Shatter(_overlap[i], direction)) broken++;
            for (int i = 0; i < broken && i < 4; i++) Register("SHOCKWAVE");
        }

        // ------------------------------------------------------------------ falcon strike

        static bool IsDebris(Collider collider)
        {
            if (collider == null || collider.isTrigger) return false;
            var body = collider.attachedRigidbody;
            return body != null && body.isKinematic && collider.transform.parent != null && collider.transform.parent.GetComponent<DebrisField>() != null;
        }

        void Strike(Vector3 direction, float speed, float dt)
        {
            if (!_settings.strikeEnabled) return;
            bool striking = (_kiwi.Tuck > 0.5f || _strikeWindow > 0f) && speed >= _settings.strikeMinSpeed;
            if (!striking) return;
            // look far enough ahead to get there before the physics does: a strike is not a crash
            float reach = speed * dt * 2f + _settings.strikeReach;
            int count = Physics.SphereCastNonAlloc(_body.position, _settings.strikeReach, direction, _hits, reach, ObstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var collider = _hits[i].collider;
                if (!IsDebris(collider) || !Shatter(collider, direction)) continue;
                Strikes++;
                float power = Mathf.InverseLerp(_settings.strikeMinSpeed, 45f, speed);
                FlightAudio.FalconStrike(0.5f + 0.5f * power);
                FlightAudio.Impact(8f + 14f * power, collider.bounds.center);

                // the dive is thrown back up: what was falling speed becomes climbing speed
                Vector3 v = _body.linearVelocity;
                if (v.y < 0f) v.y = -v.y * _settings.strikeBounce + _settings.strikeLift;
                else v.y += _settings.strikeLift;
                _body.linearVelocity = v;

                if (_camera != null) _camera.Shake(0.3f + 0.25f * power);
                MovesFx.Flash(0.18f + 0.15f * power, MovesFx.Energy);
                MovesFx.FovPunch(6f + 6f * power);
                if (_settings.hitStop) MovesFx.HitStop(0.05f);
                Register("STRIKE");
                break;
            }
        }

        /// <summary>Breaks a piece of debris: it is gone for a while, then drifts back in. False if it was already gone.</summary>
        bool Shatter(Collider collider, Vector3 direction)
        {
            if (!_shattered.Add(collider)) return false;
            var renderer = collider.GetComponent<Renderer>();
            Color color = renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_Color") ? renderer.sharedMaterial.color : Color.gray;
            MovesFx.Fragments(collider.bounds.center, direction, color, collider.bounds.extents.magnitude);
            // the field keeps moving its piece (it holds the Rigidbody), so the piece is only hidden, not destroyed
            collider.enabled = false;
            if (renderer != null) renderer.enabled = false;
            StartCoroutine(Restore(collider, renderer));
            return true;
        }

        IEnumerator Restore(Collider collider, Renderer renderer)
        {
            yield return new WaitForSeconds(_settings.debrisRespawnSeconds);
            if (collider == null) yield break;
            // not on top of the player
            while (_body != null && (collider.transform.position - _body.position).sqrMagnitude < 64f) yield return new WaitForSeconds(0.5f);
            if (collider == null) yield break;
            collider.enabled = true;
            if (renderer != null) renderer.enabled = true;
            _shattered.Remove(collider);
        }

        // ------------------------------------------------------------------ near miss

        // every solid hit is felt, not only the ones hard enough to damage the wing
        void OnCollisionEnter(Collision collision)
        {
            if (!_settings.impactFx || collision.contactCount == 0) return;
            var mode = _kiwi.CurrentMode;
            if (mode == KiwiController.Mode.Scripted || mode == KiwiController.Mode.Frozen) return;
            var contact = collision.GetContact(0);
            float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            if (impact < _settings.impactFxMinSpeed || Time.time - _impactFxTime < 0.15f) return;
            _impactFxTime = Time.time;
            float power = Mathf.InverseLerp(_settings.impactFxMinSpeed, _settings.impactFxFullSpeed, impact);
            MovesFx.Impact(contact.point, contact.normal, power, _camera, _settings.hitStop);
        }

        void OnHardImpact(float speed)
        {
            _impactTime = Time.time;
            if (Combo > 0) LoseCombo();
        }

        void NearMiss(Vector3 direction, float speed)
        {
            if (!_settings.nearMissEnabled) return;
            if (speed < _settings.nearMissMinSpeed) { _near = false; return; }

            Vector3 right = Vector3.Cross(Vector3.up, direction);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(direction, right);
            float range = _settings.nearMissDistance;
            Vector3 position = _body.position;

            float closest = range, side = 0f;
            Probe(position, right, 1f, ref closest, ref side);
            Probe(position, -right, -1f, ref closest, ref side);
            Probe(position, up, 0f, ref closest, ref side);
            Probe(position, -up, 0f, ref closest, ref side);
            bool hit = closest < range;

            if (hit && !_near && _nearCooldown <= 0f && Time.time - _impactTime > 0.3f)
            {
                _nearCooldown = 0.6f;
                NearMisses++;
                float power = Mathf.InverseLerp(_settings.nearMissMinSpeed, 45f, speed) * 0.6f + 0.4f * (1f - closest / range);
                FlightAudio.NearMiss(side, power);
                _body.AddForce(direction * _settings.nearMissBoost, ForceMode.VelocityChange);
                MovesFx.FovPunch(3f);
                Register("NEAR MISS");
            }
            _near = hit;
        }

        void Probe(Vector3 from, Vector3 direction, float sideOfThis, ref float closest, ref float side)
        {
            if (!Physics.Raycast(from, direction, out RaycastHit hit, closest, ObstacleMask, QueryTriggerInteraction.Ignore)) return;
            if (_shattered.Contains(hit.collider)) return;
            if (hit.distance < closest) { closest = hit.distance; side = sideOfThis; }
        }

        // ------------------------------------------------------------------ rings (called by WindRing)

        internal void RingPassed(WindRing ring)
        {
            if (!Playing) return;
            RingsPassed++;
            Vector3 v = _body.linearVelocity;
            float speed = v.magnitude;
            Vector3 axis = ring.Axis;
            // bend the flight towards where the ring points, then throw it
            Vector3 bent = Vector3.Slerp(speed > 0.5f ? v / speed : axis, axis, _settings.ringRedirect) * speed;
            _body.linearVelocity = bent + axis * _settings.ringBoost;
            FlightAudio.Boost(1f);
            MovesFx.RingBurst(ring.transform.position, axis);
            MovesFx.FovPunch(9f);
            if (_camera != null) _camera.Shake(0.2f);
            Register("RING");
        }

        // ------------------------------------------------------------------ combo

        void Register(string move)
        {
            if (_settings.comboEnabled)
            {
                Combo++;
                if (Combo > BestCombo) BestCombo = Combo;
                _comboTimer = _settings.comboSeconds;
                FlightAudio.Combo(Combo);
            }
            MoveDone?.Invoke(move, Combo);
        }

        void ComboTick(Vector3 direction, float dt)
        {
            if (Combo <= 0) return;
            _comboTimer -= dt;
            if (_comboTimer <= 0f) { LoseCombo(); return; }
            // momentum: the longer the chain, the stronger the tailwind
            if (Combo >= 2)
                _body.AddForce(direction * (_settings.comboThrustPerStep * Mathf.Min(Combo, _settings.comboThrustMaxSteps)), ForceMode.Acceleration);
        }

        void LoseCombo()
        {
            if (Combo <= 0) return;
            Combo = 0;
            _comboTimer = 0f;
            FlightAudio.ComboBreak();
            ComboLost?.Invoke();
        }
    }
}
