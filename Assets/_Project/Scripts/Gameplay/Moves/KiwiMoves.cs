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
        float _strikeWindow, _comboTimer;
        bool _diving;
        float _diveStartY, _zoomTargetY, _zoomUntil;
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
            if (_settings.flightFeel && GetComponent<FlightFeel>() == null) gameObject.AddComponent<FlightFeel>();
            if (_settings.guideHushInAir && GetComponent<GuideHush>() == null) gameObject.AddComponent<GuideHush>();
            if (_settings.scoreEnabled && GetComponent<RunScore>() == null) gameObject.AddComponent<RunScore>();
            if (GetComponent<MovesTutorial>() == null) gameObject.AddComponent<MovesTutorial>();
            if (_settings.ghostEnabled && GetComponent<GhostRival>() == null) gameObject.AddComponent<GhostRival>();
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
                _zoomUntil = 0f; _diving = false; _lock = null; _hover = null; _rivalLock = false; _rivalHover = false; NearbyTargets.Clear();
                _near = false;
                if (!_sonicArmed && Airspeed < _settings.sonicRearmSpeed) _sonicArmed = true;
                // feet on the ground or in the water: the run is over
                // (so is it when the game takes the kiwi over: the ending, the crafting table)
                if (Combo > 0 && (mode == KiwiController.Mode.Ground || mode == KiwiController.Mode.Water || !_kiwi.HasWings || !Playing)) LoseCombo();
                if (_settings.sonicEnabled) FlightAudio.SetSonicCharge(0f);
                return;
            }

            float speed = velocity.magnitude;
            Vector3 direction = speed > 0.5f ? velocity / speed : transform.forward;

            Dive(direction);
            Zoom(direction, speed);
            direction = Target(direction, speed, dt);
            Sonic(direction);
            Strike(direction, speed, dt);
            NearMiss(direction, speed);
            ComboTick(direction, dt);
        }

        // ------------------------------------------------------------------ dive and pull-up

        void Dive(Vector3 direction)
        {
            bool folded = _kiwi.Tuck > 0.5f;
            float y = _body.position.y;
            if (folded && !_diving)
            {
                // a dive begins: remember where from, the pull-up will bring the kiwi back above it
                _diving = true;
                _diveStartY = y;
                _zoomUntil = 0f;
            }
            else if (!folded && _diving)
            {
                _diving = false;
                float drop = _diveStartY - y;
                if (_settings.zoomEnabled && drop >= _settings.zoomMinDrop)
                {
                    _zoomTargetY = _diveStartY + _settings.zoomBonus + _settings.zoomBonusPerDrop * drop;
                    _zoomUntil = Time.time + _settings.zoomSeconds;
                }
            }

            if (!_settings.diveEnabled || !folded) return;
            float steep = Mathf.Clamp01(-direction.y * 2f);   // 0 level, 1 from 30 degrees down
            if (steep <= 0f) return;
            float heavy = Mathf.InverseLerp(3.3f, 4.9f, _body.mass);
            float accel = _settings.diveAccel * Mathf.Lerp(_settings.diveLightFactor, _settings.diveHeavyFactor, heavy);
            // the nearer the sonic threshold, the harder the pull: the last stretch must not drag
            accel *= 1f + _settings.diveChargeBoost * SonicCharge;
            _body.AddForce(direction * (accel * steep * _kiwi.Tuck), ForceMode.Acceleration);
        }

        void OnUnfoldPopped()
        {
            if (!_settings.zoomEnabled || !Playing) return;
            float power = Mathf.InverseLerp(14f, 42f, Airspeed);
            if (power <= 0f) return;
            if (power > 0.45f) Register("PULL-UP");
            if (_camera != null) _camera.Shake(0.12f + 0.2f * power);
            MovesFx.FovPunch(4f + 8f * power);
        }

        /// <summary>Height the pull-up is carrying the kiwi to, or 0 when no pull-up is under way.</summary>
        public float ZoomTargetY => Time.time < _zoomUntil ? _zoomTargetY : 0f;

        // After a dive the kiwi is given back what the air took: enough energy to arrive, still flying, a little
        // above where the dive began. Part of it is push along the flight (the player turns it into height by
        // pulling up), part of it lifts straight up.
        void Zoom(Vector3 direction, float speed)
        {
            if (Time.time >= _zoomUntil) return;
            if (_kiwi.Tuck > 0.5f) { _zoomUntil = 0f; return; }   // folded again: a new dive
            float y = _body.position.y;
            if (y >= _zoomTargetY) { _zoomUntil = 0f; return; }
            float arrive = _settings.zoomArriveSpeed;
            float need = 9.81f * (_zoomTargetY - y) + 0.5f * arrive * arrive;
            float deficit = need - 0.5f * speed * speed;
            if (deficit <= 0f) return;
            float accel = Mathf.Min(_settings.zoomMaxAccel, deficit / (Mathf.Max(4f, speed) * 0.6f));
            // partly straight up: the height comes even from a pull-up that is not flown perfectly
            Vector3 push = (direction * (1f - _settings.zoomLift) + Vector3.up * _settings.zoomLift).normalized;
            _body.AddForce(push * accel, ForceMode.Acceleration);
        }

        // ------------------------------------------------------------------ targets in a dive

        /// <summary>What is locked: the piece of debris the dive is bent to, or the rival (PLAYER 1). Null if nothing.</summary>
        public Transform LockedTarget => RivalLocked ? Rival : _lock != null && _lock.enabled ? _lock.transform : null;
        /// <summary>True while the lock is on the rival: the mouse aim then stays on it (see MouseAim).</summary>
        public bool RivalLocked => _rivalLock && Rival != null;
        /// <summary>The rival's kiwi while it is locked, null otherwise: where the aim is held.</summary>
        public Transform ChaseTarget => RivalLocked ? Rival : null;
        static Transform Rival => GhostRival.Instance != null ? GhostRival.Instance.RivalTransform : null;
        bool _rivalLock, _rivalHover;
        /// <summary>Pieces of debris ahead that could be struck (for marking them on screen).</summary>
        public readonly List<Transform> NearbyTargets = new List<Transform>();

        Collider[] _debris = new Collider[0];
        float _nextDebrisScan;
        Collider _lock;
        Vector3 _lockLastCenter;
        bool _lockFresh;

        /// <summary>The piece under the aim right now: what a left click would lock. Null if none.</summary>
        public Transform HoverTarget => _rivalHover && !_rivalLock && Rival != null ? Rival
                                        : _hover != null && _hover.enabled && _hover != _lock ? _hover.transform : null;
        Collider _hover;

        /// <summary>
        /// What a left click does: lock what is under the aim (a piece of debris, or the rival), or with nothing
        /// there, let go of the lock. A lock on the rival holds the aim on it, so the next click lets go of it.
        /// </summary>
        public void ClickTarget()
        {
            if (_rivalLock)
            {
                _rivalLock = false;
                if (_hover == null || !_hover.enabled) return;   // only let go; a piece under the aim is taken instead
            }
            else if (_rivalHover && Rival != null)
            {
                _rivalLock = true; _lock = null;
                LockSound();
                return;
            }
            if (_hover != null && _hover.enabled && _hover != _lock)
            {
                _lock = _hover; _lockFresh = true;
                LockSound();
            }
            else if (_hover == null) _lock = null;
        }

        static void LockSound()
        {
            FlightAudio.Play(Sfx.UiClick);
            var director = FlightAudioDirector.Instance;
            if (director != null && director.Moments != null) director.Moments.Trigger(Moment.ComboNote, 0.5f, 0f, FlightAudioSettings.Get().RockHz(7) * 2f);
        }

        void Update()
        {
            // the click is read here (it lasts one frame), the pieces are looked for in the physics step
            if (!_settings.targetAssist || !Playing || Cursor.lockState != CursorLockMode.Locked) return;
            if (_kiwi.CurrentMode != KiwiController.Mode.Air || !_kiwi.HasWings) return;
            if (Input.GetMouseButtonDown(0)) ClickTarget();
        }

        // Nothing is locked unless the player says so. The pieces ahead are marked in a dive; the one under the
        // aim is offered; a left click locks it. Only then, and only in a dive, is the flight bent towards where
        // that piece is going to be. A dive made for the speed alone is left alone.
        Vector3 Target(Vector3 direction, float speed, float dt)
        {
            NearbyTargets.Clear();
            _hover = null;
            _rivalHover = false;
            if (!_settings.strikeEnabled || !_settings.targetAssist) { _lock = null; _rivalLock = false; return direction; }

            if (Time.time >= _nextDebrisScan)
            {
                _nextDebrisScan = Time.time + 3f;
                var found = new List<Collider>();
                foreach (var field in FindObjectsByType<DebrisField>(FindObjectsInactive.Exclude))
                    foreach (var collider in field.GetComponentsInChildren<Collider>(true))
                        if (collider.transform != field.transform) found.Add(collider);
                _debris = found.ToArray();
            }

            Vector3 position = _body.position;
            bool hunting = _kiwi.Tuck > 0.5f || _strikeWindow > 0f;
            // "under the aim": with mouse aim that is the aim itself, without it the flight path
            Vector3 look = direction;
            var aim = MouseAim.Instance;
            bool aiming = aim != null && aim.Active;
            if (aiming) look = aim.AimDirection;
            float pickAngle = aiming ? _settings.targetLockAngle : _settings.targetLockAngle * 1.4f;

            float best = float.MaxValue;
            for (int i = 0; i < _debris.Length; i++)
            {
                var collider = _debris[i];
                if (collider == null || !collider.enabled) continue;
                Vector3 to = collider.bounds.center - position;
                float distance = to.magnitude;
                if (distance > _settings.targetRange || distance < 1f) continue;
                float angle = Vector3.Angle(look, to);
                if (hunting && Mathf.Min(angle, Vector3.Angle(direction, to)) < _settings.targetShowAngle) NearbyTargets.Add(collider.transform);
                if (angle > pickAngle) continue;
                float score = angle + distance * 0.05f;
                if (score < best) { best = score; _hover = collider; }
            }

            // the rival (PLAYER 1) can be locked too: a small bird that keeps moving, so it is easier to pick
            // than a rock and from further away. Its lock bends nothing here: the mouse aim follows it.
            var rival = Rival;
            if (rival == null) _rivalLock = false;
            else
            {
                Vector3 to = rival.position - position;
                float distance = to.magnitude;
                if (_rivalLock && distance > _settings.rivalLockRange * 1.3f) _rivalLock = false;
                if (distance <= _settings.rivalLockRange && distance > 1f)
                {
                    float angle = Vector3.Angle(look, to);
                    float score = angle * 0.6f + distance * 0.05f;
                    if (angle <= pickAngle * _settings.rivalPickFactor && score < best) { best = score; _hover = null; _rivalHover = true; }
                }
            }
            if (_rivalLock) { _lock = null; return direction; }

            // a lock lasts until the piece is gone, far away, or well behind
            if (_lock != null)
            {
                Vector3 to = _lock.bounds.center - position;
                if (!_lock.enabled || to.magnitude > _settings.targetRange * 1.3f || Vector3.Dot(direction, to.normalized) < -0.3f) _lock = null;
            }
            if (_lock == null) return direction;

            Vector3 center = _lock.bounds.center;
            Vector3 targetVelocity = _lockFresh ? Vector3.zero : (center - _lockLastCenter) / dt;
            _lockLastCenter = center; _lockFresh = false;
            if (!hunting || speed < _settings.strikeMinSpeed * 0.6f || _settings.strikeHoming <= 0f) return direction;
            // aim at where the piece will be when the kiwi gets there
            float eta = Mathf.Min(1.5f, (center - position).magnitude / Mathf.Max(5f, speed));
            Vector3 want = (center + targetVelocity * eta - position).normalized;
            // close in, the pull tightens: the last metres decide the hit
            float closing = Mathf.Lerp(2f, 1f, Mathf.InverseLerp(8f, 25f, (center - position).magnitude));
            Vector3 bent = Vector3.RotateTowards(direction, want, _settings.strikeHoming * closing * Mathf.Deg2Rad * dt, 0f);
            _body.linearVelocity = bent * speed;
            return bent;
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
            Burst(direction);
        }

        // the shock wave itself: at the speed threshold, or set off early by a strike made close to it
        void Burst(Vector3 direction)
        {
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
            // (not the piece the dive is locked on: that one is left for the strike)
            for (int i = 0; i < count; i++)
                if (_overlap[i] != _lock && IsDebris(_overlap[i]) && Shatter(_overlap[i], direction)) broken++;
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
            // a sweep does not report what it already touches at its start, and the debris moves: a piece drifting
            // in from the side would be missed and become a crash. So what is already within reach counts too.
            int near = Physics.OverlapSphereNonAlloc(_body.position, _settings.strikeReach, _overlap, ObstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count + near; i++)
            {
                var collider = i < count ? _hits[i].collider : _overlap[i - count];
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
                // struck while the burst was nearly there: the hit sets it off (a dive at a target is not
                // punished for arriving a moment before the threshold)
                if (_settings.sonicEnabled && _sonicArmed && SonicCharge >= _settings.sonicOnStrikeCharge)
                {
                    Vector3 away = _body.linearVelocity;
                    Burst(away.sqrMagnitude > 1f ? away.normalized : direction);
                    FlightAudio.SetSonicCharge(0f);
                }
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
