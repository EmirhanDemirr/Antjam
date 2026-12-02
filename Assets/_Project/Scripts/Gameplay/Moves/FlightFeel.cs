using Antjam.Audio;
using Antjam.Core;
using Antjam.Flight;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// The weight of ordinary flight, added on top of what the camera rig and the wing rig already do (neither is
    /// edited: this runs after them every frame and adds to their result):
    ///   - camera lag: when the kiwi speeds up the camera is left behind for a moment and then catches up; when it
    ///     brakes the camera comes a little closer;
    ///   - wings: a flutter that grows with the speed, and the wings swept back while accelerating;
    ///   - cinematic bars: the top and bottom of the screen close in a little while accelerating and at high speed;
    ///   - a rush of air when an acceleration begins;
    ///   - field of view: it opens further while accelerating, and on the ground while sprinting. At the end of
    ///     the run-up, with wings on, the cinematic bars come in too.
    /// The sonic burst gets the same things at once: the camera is thrown back, the bars snap shut, the wings sweep.
    /// Every part has a switch in KiwiMovesSettings ("Uçuş hissi").
    /// </summary>
    [DefaultExecutionOrder(1100)]   // after CameraRig.LateUpdate and after KiwiController.Update has posed the wings
    public sealed class FlightFeel : MonoBehaviour
    {
        public static FlightFeel Instance { get; private set; }

        // ---- read by tests
        /// <summary>How far the camera is from where the rig put it (m), and the part of it that is behind the kiwi.</summary>
        public float LagMeters => _offset.magnitude;
        public float LagBack { get; private set; }
        /// <summary>0..1 how far the cinematic bars are closed.</summary>
        public float Bars => _bars;
        /// <summary>Smoothed change of speed along the flight (m/s²).</summary>
        public float Accel => _accel;
        public float FlutterDegrees { get; private set; }
        public float SweepDegrees => _sweep;
        public int SurgeCount { get; private set; }
        public int BurstsSeen { get; private set; }
        /// <summary>Degrees of field of view being added on top of the rig's.</summary>
        public float FovAdded => _fov;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        KiwiMovesSettings _s;
        KiwiController _kiwi;
        KiwiMoves _moves;
        CameraRig _rig;
        GameManager _game;
        float _nextFind;

        Vector3 _smoothVelocity, _offset;
        bool _tracking;
        float _accel, _lastSpeed, _bars, _pulse, _sweep, _phase;
        float _surgeTime = -10f;
        bool _surgeArmed = true;
        int _bursts, _rings;

        UnityEngine.Camera _lens;
        float _fov, _fovApplied;

        Quaternion _rightWritten, _leftWritten, _rightBase, _leftBase;
        bool _wingsWritten;

        const int Mask = ~(1 << 2);
        const float MinDistance = 3.5f;

        void Awake()
        {
            Instance = this;
            _s = KiwiMovesSettings.Get();
            _kiwi = GetComponent<KiwiController>();
            _moves = GetComponent<KiwiMoves>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        // The rig eases the field of view from its current value every LateUpdate. What was added last frame is
        // taken back here, before it runs, so the rig never sees it and it cannot pile up.
        void Update()
        {
            if (_fovApplied != 0f && _lens != null) _lens.fieldOfView -= _fovApplied;
            _fovApplied = 0f;
        }

        void LateUpdate()
        {
            if (_kiwi == null || !_s.flightFeel) { _bars = 0f; return; }
            if ((_rig == null || _game == null) && Time.unscaledTime >= _nextFind)
            {
                _nextFind = Time.unscaledTime + 1f;
                if (_rig == null) _rig = FindAnyObjectByType<CameraRig>();
                if (_game == null) _game = FindAnyObjectByType<GameManager>();
            }

            float dt = Time.deltaTime, real = Time.unscaledDeltaTime;
            bool play = _game == null || _game.CurrentState == GameManager.State.Play;
            bool flying = play && _kiwi.CurrentMode == KiwiController.Mode.Air && _kiwi.HasWings;
            Vector3 velocity = _kiwi.Velocity;
            float speed = velocity.magnitude;
            float airspeed = _moves != null ? _moves.Airspeed : speed;
            float charge = _moves != null ? _moves.SonicCharge : 0f;

            // a sonic burst or a wind ring just happened (seen from the counters: KiwiMoves is not edited for this)
            if (_moves != null)
            {
                if (_moves.SonicBursts > _bursts && flying) { _pulse = 1f; BurstsSeen++; _surgeTime = Time.unscaledTime; }
                if (_moves.RingsPassed > _rings) _surgeTime = Time.unscaledTime;   // the ring has its own rush
                _bursts = _moves.SonicBursts; _rings = _moves.RingsPassed;
            }
            _pulse = Mathf.MoveTowards(_pulse, 0f, real / 0.7f);

            if (!flying || !_tracking)
            {
                _smoothVelocity = velocity; _lastSpeed = speed; _accel = 0f;
                _tracking = flying;
            }
            else if (dt > 1e-5f)
            {
                float raw = Mathf.Clamp((speed - _lastSpeed) / dt, -60f, 60f);
                _lastSpeed = speed;
                _accel = Mathf.Lerp(_accel, raw, 1f - Mathf.Exp(-8f * dt));
                _smoothVelocity = Vector3.Lerp(_smoothVelocity, velocity, 1f - Mathf.Exp(-dt / Mathf.Max(0.05f, _s.cameraLagSeconds)));
            }
            bool thrusting = flying && FlightAssist.Instance != null && FlightAssist.Instance.Thrusting;
            // 0..1 how hard it is speeding up; beating the wings for thrust always counts as a push
            float push = Mathf.Max(Mathf.InverseLerp(_s.surgeAccel * 0.5f, _s.surgeFullAccel, _accel), thrusting ? _s.thrustPush : 0f);

            Camera(flying, velocity, speed, real);
            Wings(flying, airspeed, charge, push, dt, real);
            Sound(flying, airspeed, charge);

            // the run-up on the ground: 0..1 over the last part of the sprint, full when ready to take off
            bool running = play && _kiwi.CurrentMode == KiwiController.Mode.Ground;
            float sprint = running ? _kiwi.SprintFactor : 0f;
            float runUp = running && _kiwi.HasWings ? Mathf.Max(Mathf.InverseLerp(_s.letterboxRunFrom, 1f, sprint), _kiwi.LaunchReady ? 1f : 0f) : 0f;

            // cinematic bars
            float target = 0f;
            if (flying && _s.letterbox)
            {
                float fast = Mathf.InverseLerp(22f, 36f, airspeed) * _s.letterboxAtSpeed;
                float thrust = thrusting ? _s.letterboxAtThrust : 0f;
                target = Mathf.Clamp01(Mathf.Max(Mathf.Max(push, fast), Mathf.Max(thrust, _pulse)));
            }
            else if (_s.letterbox) target = runUp * _s.letterboxAtRun;
            _bars = Mathf.MoveTowards(_bars, target, real * (target > _bars ? (flying ? 5f : 2.5f) : 1.2f));

            // field of view, on top of the rig's own
            float fovTarget = 0f;
            bool follow = _rig != null && _rig.CurrentMode == CameraRig.Mode.Follow;
            if (_s.fovPush && follow)
            {
                if (flying) fovTarget = _s.fovPushDegrees * Mathf.Max(push, _pulse);
                else if (running) fovTarget = _s.fovRunDegrees * sprint;
            }
            _fov = Mathf.Lerp(_fov, fovTarget, 1f - Mathf.Exp(-(fovTarget > _fov ? 5f : 2f) * real));
            if (_lens == null && _rig != null) _lens = _rig.GetComponent<UnityEngine.Camera>();
            if (_lens != null && _fov > 0.01f)
            {
                float before = _lens.fieldOfView;
                _lens.fieldOfView = Mathf.Min(112f, before + _fov);
                _fovApplied = _lens.fieldOfView - before;
            }
        }

        // ------------------------------------------------------------------ camera

        void Camera(bool flying, Vector3 velocity, float speed, float real)
        {
            bool follow = _rig != null && _rig.CurrentMode == CameraRig.Mode.Follow;
            Vector3 want = Vector3.zero;
            float back = 0f;
            if (flying && follow && _s.cameraLag)
            {
                Vector3 direction = speed > 1f ? velocity / speed : _kiwi.transform.forward;
                Vector3 ahead = velocity - _smoothVelocity;                 // how far the kiwi has got ahead of the camera
                float along = Vector3.Dot(ahead, direction);
                Vector3 side = (ahead - direction * along) * (_s.cameraLagSide * _s.cameraLagPerSpeed);
                // in a folded dive the camera stays closer (the target below has to stay readable); the burst kicks on top
                float maxBack = _s.cameraLagMaxBack * Mathf.Lerp(1f, _s.cameraLagDiveFactor, _kiwi.Tuck);
                back = Mathf.Clamp(along * _s.cameraLagPerSpeed, -_s.cameraLagMaxForward, maxBack) + _pulse * _s.cameraLagBurstKick;
                want = -direction * back - Vector3.ClampMagnitude(side, 0.8f);
            }
            if (!follow) { _offset = Vector3.zero; LagBack = 0f; return; }
            _offset = Vector3.Lerp(_offset, want, 1f - Mathf.Exp(-12f * real));
            LagBack = Mathf.Lerp(LagBack, back, 1f - Mathf.Exp(-12f * real));
            if (_offset.sqrMagnitude < 1e-6f) return;
            var camera = _rig.transform;
            // never bring the camera closer to the kiwi than the rig had it, once that is under MinDistance
            // (near a wall the rig already pulls it in: coming forward on top of that would put it inside the kiwi)
            Vector3 offset = _offset, kiwi = _kiwi.transform.position;
            float rigDistance = (camera.position - kiwi).magnitude, newDistance = (camera.position + offset - kiwi).magnitude;
            float floor = Mathf.Min(rigDistance, MinDistance);
            if (newDistance < floor) offset *= Mathf.Clamp01((rigDistance - floor) / Mathf.Max(0.001f, rigDistance - newDistance));
            camera.position = Collide(camera.position, camera.position + offset);
        }

        // same rule as the rig: only large geometry (walls, ground, platforms) stops the camera
        static Vector3 Collide(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.01f) return to;
            float best = length;
            var hits = Physics.SphereCastAll(from, 0.25f, d / length, length, Mask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
                if (h.collider.bounds.size.magnitude > 6f && h.distance < best) best = h.distance;
            return best < length ? from + d / length * Mathf.Max(0f, best - 0.1f) : to;
        }

        // ------------------------------------------------------------------ wings

        void Wings(bool flying, float airspeed, float charge, float push, float dt, float real)
        {
            var rig = _kiwi.wingRig;
            if (!_s.wingFlutter || !flying || rig == null || rig.rightPivot == null || rig.leftPivot == null || rig.IsBuilding)
            {
                _wingsWritten = false; _sweep = 0f; FlutterDegrees = 0f;
                return;
            }
            // the wing rig writes the pose every Update; if it did not this frame, start from the pose it last wrote
            Quaternion right = rig.rightPivot.localRotation, left = rig.leftPivot.localRotation;
            if (_wingsWritten && right == _rightWritten) right = _rightBase;
            if (_wingsWritten && left == _leftWritten) left = _leftBase;
            _rightBase = right; _leftBase = left;

            float open = Mathf.Lerp(0.3f, 1f, 1f - _kiwi.Tuck);
            float fast = Mathf.InverseLerp(6f, 30f, airspeed);
            float heat = Mathf.Max(charge, _pulse);
            // already alive at cruising speed, strongest near the burst and while pushing
            float amplitude = _s.wingFlutterDegrees * (0.2f + 0.8f * fast + 0.5f * heat + 0.3f * push) * open;
            _phase += Mathf.Lerp(7f, 15f, fast) * dt * Mathf.PI * 2f;
            if (_phase > 1000f) _phase -= 1000f;
            float t = Time.time * 9f;
            float flutterRight = (Mathf.Sin(_phase) * 0.6f + (Mathf.PerlinNoise(t, 1.7f) - 0.5f) * 1.2f) * amplitude;
            float flutterLeft = (Mathf.Sin(_phase + 1.3f) * 0.6f + (Mathf.PerlinNoise(t, 5.3f) - 0.5f) * 1.2f) * amplitude;
            float twistRight = Mathf.Sin(_phase * 0.5f + 0.4f) * amplitude * 0.5f;
            float twistLeft = Mathf.Sin(_phase * 0.5f + 1.9f) * amplitude * 0.5f;
            float sweepTarget = _s.wingSweepDegrees * Mathf.Clamp01(Mathf.Max(push, _pulse)) * open;
            _sweep = Mathf.Lerp(_sweep, sweepTarget, 1f - Mathf.Exp(-(sweepTarget > _sweep ? 10f : 3f) * real));
            FlutterDegrees = amplitude;

            rig.rightPivot.localRotation = _rightWritten = right * Quaternion.Euler(twistRight, _sweep, flutterRight);
            rig.leftPivot.localRotation = _leftWritten = left * Quaternion.Euler(twistLeft, -_sweep, -flutterLeft);
            _wingsWritten = true;
        }

        // ------------------------------------------------------------------ sound

        void Sound(bool flying, float airspeed, float charge)
        {
            if (!flying || !_s.surgeSound) { _surgeArmed = true; return; }
            if (_accel < _s.surgeAccel * 0.5f) _surgeArmed = true;
            // once the sonic tension is building, that sound tells the story: no rush on top of it or of the burst
            if (!_surgeArmed || _accel < _s.surgeAccel || airspeed < 9f || charge > 0.3f || _pulse > 0f) return;
            if (Time.unscaledTime - _surgeTime < _s.surgeSoundGap) return;
            _surgeArmed = false;
            _surgeTime = Time.unscaledTime;
            SurgeCount++;
            float power = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(_s.surgeAccel, _s.surgeFullAccel, _accel)) * _s.surgeSoundVolume;
            FlightAudio.Boost(power);
        }

        // ------------------------------------------------------------------ bars

        void OnGUI()
        {
            if (_bars < 0.004f || Event.current.type != EventType.Repaint) return;
            GUI.depth = 50;   // behind the HUDs: they stay readable over the bars
            var matrix = GUI.matrix; var color = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            float height = Screen.height * _s.letterboxHeight * Mathf.SmoothStep(0f, 1f, _bars);
            GUI.color = new Color(0f, 0f, 0f, 1f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, Screen.height - height, Screen.width, height), Texture2D.whiteTexture);
            GUI.color = color; GUI.matrix = matrix;
        }
    }
}
