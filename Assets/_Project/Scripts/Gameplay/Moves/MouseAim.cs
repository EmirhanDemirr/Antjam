using System.Reflection;
using Antjam.Core;
using Antjam.Flight;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// Mouse-aim flying: the mouse points where to go, the kiwi banks and pitches there by itself, at its own
    /// turning speed (so the wing design still decides how nimble it is). A/D still bank on top, Shift folds the
    /// wings, Space flaps; W and S are thrust and hover (see FlightAssist). F2 switches between this and the plain
    /// keyboard flying, at any time.
    ///
    /// How it stays out of the game code: while it is active in the air it drives the KiwiController through the
    /// controller's own external-input door (UseExternalInput / ExternalMove / ExternalTuck / ExternalFlap).
    /// The camera is the CameraRig's as it is: its free-look offsets are set every frame so that the view keeps
    /// pointing at the aim while the kiwi turns under it. Those offsets are private fields of CameraRig, reached
    /// by name; if they are renamed, mouse aim switches itself off and says so once in the console.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // before KiwiController.Update and before CameraRig.LateUpdate
    public sealed class MouseAim : MonoBehaviour
    {
        public const KeyCode ToggleKey = KeyCode.F2;
        const string Pref = "antjam.mouseAim";

        /// <summary>The player's choice (kept between sessions). The default comes from KiwiMovesSettings.</summary>
        public static bool Enabled
        {
            get
            {
                if (!s_loaded) { s_enabled = PlayerPrefs.GetInt(Pref, KiwiMovesSettings.Get().mouseAimDefault ? 1 : 0) != 0; s_loaded = true; }
                return s_enabled;
            }
            set { s_enabled = value; s_loaded = true; PlayerPrefs.SetInt(Pref, value ? 1 : 0); }
        }
        static bool s_enabled, s_loaded;
        /// <summary>For tests: act as if Shift were held.</summary>
        public static bool ForceTuck;

        public static MouseAim Instance { get; private set; }
        /// <summary>True while the mouse is steering (in the air, in play, with wings).</summary>
        public bool Active => _own;
        /// <summary>False if the camera rig's fields could not be found: mouse aim cannot run.</summary>
        public bool Available => _available;
        /// <summary>World direction the player is aiming at.</summary>
        public Vector3 AimDirection => Quaternion.Euler(-_aimPitch, _aimYaw, 0f) * Vector3.forward;
        public float AimYaw => _aimYaw;
        public float AimPitch => _aimPitch;

        KiwiMovesSettings _settings;
        KiwiController _kiwi;
        CameraRig _rig;
        FieldInfo _fieldYaw, _fieldPitch, _fieldForward, _fieldMouseTime;
        bool _available = true, _own, _fresh;
        float _aimYaw, _aimPitch;
        Vector2 _mouse;
        bool _forcedAim;
        bool _helpShown;
        float _helpAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; s_loaded = false; ForceTuck = false; }

        void Awake()
        {
            Instance = this;
            _settings = KiwiMovesSettings.Get();
            _kiwi = GetComponent<KiwiController>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        bool FindRig()
        {
            if (_rig != null) return true;
            _rig = FindAnyObjectByType<CameraRig>();
            if (_rig == null) return false;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var type = typeof(CameraRig);
            _fieldYaw = type.GetField("airYawOffset", flags);
            _fieldPitch = type.GetField("airPitchOffset", flags);
            _fieldForward = type.GetField("smoothFwd", flags);
            _fieldMouseTime = type.GetField("lastMouseTime", flags);
            if (_fieldYaw == null || _fieldPitch == null || _fieldForward == null || _fieldMouseTime == null
                || _fieldYaw.FieldType != typeof(float) || _fieldPitch.FieldType != typeof(float) || _fieldForward.FieldType != typeof(Vector3))
            {
                _available = false;
                Debug.LogWarning("[MouseAim] CameraRig's free-look fields (airYawOffset, airPitchOffset, smoothFwd, lastMouseTime) were not found. Mouse aim is off; keyboard flying still works.");
            }
            return _available;
        }

        /// <summary>For tests and scripted moments: aim at this heading (degrees) and climb angle (degrees, up positive).</summary>
        public void SetAim(float yaw, float pitch) { _aimYaw = yaw; _aimPitch = Mathf.Clamp(pitch, -80f, 70f); _forcedAim = true; }

        void Update()
        {
            if (Input.GetKeyDown(ToggleKey)) Enabled = !Enabled;

            bool want = Enabled && _available && _kiwi != null && _kiwi.InputEnabled && _kiwi.HasWings
                        && _kiwi.CurrentMode == KiwiController.Mode.Air && FindRig() && _rig.CurrentMode == CameraRig.Mode.Follow
                        && (Cursor.lockState == CursorLockMode.Locked || _forcedAim);
            if (!want) { Release(); return; }

            if (!_own)
            {
                if (_kiwi.UseExternalInput) return;   // something else is flying the kiwi (a test, a cutscene)
                _own = true;
                _fresh = true;
                _kiwi.UseExternalInput = true;
                if (!_forcedAim) { _aimYaw = _kiwi.Yaw; _aimPitch = PathPitch(); }
                if (!_helpShown) { _helpShown = true; _helpAt = Time.unscaledTime + 0.3f; }
            }

            // the game's own first-flight hint lists the keyboard controls: follow it with the ones in use now
            if (_helpAt > 0f && Time.unscaledTime >= _helpAt)
            {
                _helpAt = 0f;
                var hud = FindAnyObjectByType<GameHUD>();
                if (hud != null) hud.ShowMessage("Fare: nişan al  ·  W: çırp, nişana doğru hızlan (enerji)  ·  S: fren / süzül  ·  Sol tık: hedef / PLAYER 1 kilitle\nShift: kanatları kapat, dal  ·  bırak: fırla  ·  Space: tek çırpış  ·  F2: klavye modu", 10f);
            }

            // the mouse moves the aim (same axes and sensitivity as the rig's free look)
            _mouse = Vector2.zero;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                float y = Input.GetAxis("Mouse Y") * _rig.mouseSensitivity;
                _mouse = new Vector2(Input.GetAxis("Mouse X") * _rig.mouseSensitivity, _rig.invertY ? y : -y);
                _aimYaw += _mouse.x;
                _aimPitch = Mathf.Clamp(_aimPitch - _mouse.y, -80f, 70f);
            }

            // locked on the rival (a left click on PLAYER 1): the aim is held on it. The mouse can still push the
            // aim off for a moment, it comes back; another left click lets go (see KiwiMoves.ClickTarget).
            var moves = KiwiMoves.Instance;
            Transform chase = moves != null ? moves.ChaseTarget : null;
            if (chase != null)
            {
                Vector3 to = chase.position - _kiwi.transform.position;
                if (to.sqrMagnitude > 9f)   // right beside it there is no direction worth turning to
                {
                    to.Normalize();
                    float k = 1f - Mathf.Exp(-_settings.rivalAimSharpness * Time.unscaledDeltaTime);
                    _aimYaw += Mathf.DeltaAngle(_aimYaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) * k;
                    _aimPitch = Mathf.Clamp(Mathf.Lerp(_aimPitch, Mathf.Asin(Mathf.Clamp(to.y, -1f, 1f)) * Mathf.Rad2Deg, k), -80f, 70f);
                }
            }

            // keys on top of it
            float keyRoll = Axis(KeyCode.D, KeyCode.A, KeyCode.RightArrow, KeyCode.LeftArrow);
            bool tuck = ForceTuck || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.Space)) _kiwi.ExternalFlap();

            // bank towards the aim's heading; the bank is what turns the kiwi
            float yawError = Mathf.DeltaAngle(_kiwi.Yaw, _aimYaw);
            float roll = Mathf.Clamp(yawError / Mathf.Max(1f, _settings.aimFullBankAngle), -1f, 1f);

            // nose towards the aim's climb angle, but not so far above the flight path that the wing lets go
            float target = _aimPitch;
            // (not while beating the wings: the thrust carries the kiwi, it may point where it is going)
            var assist = FlightAssist.Instance;
            bool thrusting = assist != null && assist.Thrusting;
            if (_settings.aimStallAssist && !tuck && !thrusting) target = Mathf.Min(target, PathPitch() + AllowedLift());
            float pitch = Mathf.Clamp((target - _kiwi.Pitch) / Mathf.Max(1f, _settings.aimFullPitchAngle), -1f, 1f);   // + = nose up

            _kiwi.ExternalMove = new Vector2(Mathf.Clamp(roll + keyRoll, -1f, 1f), Mathf.Clamp(-pitch, -1f, 1f));
            _kiwi.ExternalTuck = tuck;
        }

        // how far above the flight path the nose may go (degrees). With speed in hand the kiwi can pull hard, up
        // to just under the stall; slow, it is held at the gliding attitude, so aiming at the horizon glides on
        // instead of hanging on the edge of a stall. Climbing has to be paid for with speed.
        float AllowedLift()
        {
            float best = _kiwi.Stats.bestGlideSpeed > 1f ? _kiwi.Stats.bestGlideSpeed : 12f;
            float spare = Mathf.InverseLerp(best * _settings.aimPullFromSpeed, best * _settings.aimPullFullSpeed, _kiwi.Airspeed);
            return Mathf.Lerp(4f, Mathf.Max(5f, _kiwi.stallAngle - 4f), spare);
        }

        // the climb angle of the flight through the air, in degrees
        float PathPitch()
        {
            Vector3 air = _kiwi.RelativeAir;
            float speed = air.magnitude;
            return speed > 1f ? Mathf.Asin(Mathf.Clamp(air.y / speed, -1f, 1f)) * Mathf.Rad2Deg : _kiwi.Pitch;
        }

        void Release()
        {
            if (!_own) return;
            _own = false;
            _forcedAim = false;
            if (_kiwi == null) return;
            _kiwi.UseExternalInput = false;
            _kiwi.ExternalMove = Vector2.zero;
            _kiwi.ExternalTuck = false;
        }

        void OnDisable() { Release(); }

        // keeps the rig's view on the aim: the rig looks along (its smoothed flight direction) turned by two
        // offsets; work out the flight direction it is about to use and set the offsets that land on the aim
        void LateUpdate()
        {
            if (!_own || _rig == null) return;
            if (_fresh) { _fresh = false; return; }   // on its first frame in the air the rig resets its offsets itself

            float dt = Time.unscaledDeltaTime;
            Vector3 smooth = (Vector3)_fieldForward.GetValue(_rig);
            Vector3 v = _kiwi.Velocity;
            Vector3 desired = v.magnitude > 2f ? Vector3.Slerp(_kiwi.transform.forward, v.normalized, 0.5f) : _kiwi.transform.forward;
            Vector3 next = Vector3.Slerp(smooth, desired, 1f - Mathf.Exp(-_rig.followSharpness * dt)).normalized;
            if (next.sqrMagnitude < 0.5f) return;
            Quaternion baseRotation = Quaternion.LookRotation(next);

            Vector3 e = (Quaternion.Inverse(baseRotation) * Quaternion.Euler(-_aimPitch, _aimYaw, 0f)).eulerAngles;
            float offsetPitch = Mathf.DeltaAngle(0f, e.x), offsetYaw = Mathf.DeltaAngle(0f, e.y);
            float clampedPitch = Mathf.Clamp(offsetPitch, -40f, 50f), clampedYaw = Mathf.Clamp(offsetYaw, -_settings.aimMaxLead, _settings.aimMaxLead);
            if (!Mathf.Approximately(clampedPitch, offsetPitch) || !Mathf.Approximately(clampedYaw, offsetYaw))
            {
                // the aim cannot run further ahead of the flight than the view can turn
                Vector3 forward = baseRotation * Quaternion.Euler(clampedPitch, clampedYaw, 0f) * Vector3.forward;
                _aimYaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                _aimPitch = Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            }
            // the rig adds this frame's mouse movement itself: take it out here, it is already in the aim
            _fieldYaw.SetValue(_rig, clampedYaw - _mouse.x);
            _fieldPitch.SetValue(_rig, clampedPitch - _mouse.y);
            _fieldMouseTime.SetValue(_rig, Time.unscaledTime);   // no drifting back to centre: the aim stays where it was put
        }

        static float Axis(KeyCode positive, KeyCode negative, KeyCode positive2, KeyCode negative2)
        {
            float value = 0f;
            if (Input.GetKey(positive) || Input.GetKey(positive2)) value += 1f;
            if (Input.GetKey(negative) || Input.GetKey(negative2)) value -= 1f;
            return value;
        }
    }
}
