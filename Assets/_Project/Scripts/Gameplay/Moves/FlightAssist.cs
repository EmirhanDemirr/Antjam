using Antjam.Audio;
using Antjam.Core;
using Antjam.Flight;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// Two things that make the flying forgiving:
    ///   - Thrust (W with mouse aim, Q with keyboard flying): the kiwi beats its wings hard and accelerates towards
    ///     the aim, up as well as down. It runs on energy: climbing costs more, gliding and rising air give it
    ///     back, and every move (strike, near miss, ring, sonic burst) refills a part of it.
    ///   - Hover (S with mouse aim, or right mouse button): the wings spread wide, the kiwi brakes hard and then
    ///     floats, sinking only slowly through the air around it. In rising air that means going up. It uses the
    ///     same energy, slowly; with none left the kiwi still brakes but sinks faster.
    /// Like the other moves it only pushes the KiwiController's Rigidbody. Tuning: KiwiMovesSettings.
    /// </summary>
    [DefaultExecutionOrder(25)]
    public sealed class FlightAssist : MonoBehaviour
    {
        public static FlightAssist Instance { get; private set; }
        /// <summary>For tests: act as if the key were held.</summary>
        public static bool ForceThrust, ForceHover;

        /// <summary>0..1 energy left for thrust.</summary>
        public float Energy { get; private set; } = 1f;
        /// <summary>Enerji tamamen bitince geri dolmayan süre (sn, kalan). Bu sürede çubuk kırmızı. (Emir)</summary>
        public float ExhaustedTimer { get; private set; }
        public bool Exhausted => ExhaustedTimer > 0f;
        public bool Thrusting { get; private set; }
        public bool Hovering { get; private set; }

        KiwiMovesSettings _settings;
        KiwiController _kiwi;
        Rigidbody _body;
        KiwiMoves _moves;
        GameManager _game;
        bool _thrustHeld, _hoverHeld, _empty;
        float _beat, _rest = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; ForceThrust = ForceHover = false; }

        void Awake()
        {
            Instance = this;
            _settings = KiwiMovesSettings.Get();
            _kiwi = GetComponent<KiwiController>();
            _body = GetComponent<Rigidbody>();
        }

        void Start()
        {
            _moves = GetComponent<KiwiMoves>();
            _game = FindAnyObjectByType<GameManager>();
            if (_moves != null) _moves.MoveDone += OnMove;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_moves != null) _moves.MoveDone -= OnMove;
        }

        void OnMove(string move, int combo)
        {
            if (move == "SHOCKWAVE") return;
            if (Exhausted) return; // tükenmişken hareketler de doldurmaz
            Energy = Mathf.Min(1f, Energy + _settings.energyPerMove);
        }

        void Update()
        {
            // keys are read here, used in the physics step
            bool play = _kiwi.InputEnabled && Cursor.lockState == CursorLockMode.Locked;
            var aim = MouseAim.Instance;
            bool aiming = aim != null && aim.Active;
            // W with mouse aim; with keyboard flying W is the nose, so thrust is Q there (the left button picks targets)
            _thrustHeld = ForceThrust || (play && _settings.thrustEnabled && (aiming ? Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) : Input.GetKey(KeyCode.Q)));
            _hoverHeld = ForceHover || (play && _settings.hoverEnabled && (Input.GetMouseButton(1) || (aiming && (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)))));
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            var mode = _kiwi.CurrentMode;
            bool playing = _kiwi.InputEnabled && (_game == null || _game.CurrentState == GameManager.State.Play);
            bool flying = mode == KiwiController.Mode.Air && _kiwi.HasWings && playing;
            Thrusting = Hovering = false;
            if (ExhaustedTimer > 0f) ExhaustedTimer = Mathf.Max(0f, ExhaustedTimer - dt);

            if (!flying)
            {
                // on the ground the kiwi catches its breath at once
                if (mode == KiwiController.Mode.Ground || mode == KiwiController.Mode.Water) { Energy = 1f; _empty = false; ExhaustedTimer = 0f; }
                return;
            }

            bool folded = _kiwi.Tuck > 0.5f;
            Vector3 velocity = _body.linearVelocity;
            // (Emir) kanadın malzemesi itkiyi, enerjiyi ve süzülmeyi değiştirir: WingMaterials'taki terazi tablosu
            var st = _kiwi.Stats;
            float thrustMul = Antjam.Wings.WingStats.M(st.thrustMul), topMul = Antjam.Wings.WingStats.M(st.topSpeedMul);
            float drainMul = Antjam.Wings.WingStats.M(st.drainMul), rechargeMul = Antjam.Wings.WingStats.M(st.rechargeMul);
            float sinkMul = Antjam.Wings.WingStats.M(st.hoverSinkMul);
            Vector3 wind = _kiwi.Wind;

            // ---- hover: brake, then float
            if (_hoverHeld && !folded)
            {
                Hovering = true;
                Vector3 air = velocity - wind;
                Vector3 flat = new Vector3(air.x, 0f, air.z);
                float speed = flat.magnitude;
                if (speed > _settings.hoverSpeed)
                    _body.AddForce(-flat / speed * Mathf.Min(_settings.hoverBrake, (speed - _settings.hoverSpeed) / dt), ForceMode.Acceleration);
                // floating costs a little energy; with none left the kiwi still brakes but sinks faster
                float before = Energy;
                Energy = Mathf.Max(0f, Energy - dt * _settings.hoverDrain * drainMul);
                if (before > 0f && Energy <= 0f) ExhaustedTimer = _settings.exhaustedLockSeconds;
                float sink = (Energy > 0f ? _settings.hoverSink : _settings.hoverSinkEmpty) * sinkMul;
                // through the air it sinks at that speed and no faster; faster climbing than that is left alone
                float sinking = -sink - air.y;
                if (sinking > 0f) _body.AddForce(Vector3.up * Mathf.Min(_settings.hoverLift, sinking * 10f + 9.81f), ForceMode.Acceleration);
            }

            // ---- thrust: wing beats towards the aim
            if (_empty && Energy >= _settings.energyRestart) _empty = false;
            bool thrust = _thrustHeld && !folded && !Hovering && !_empty && Energy > 0f;
            if (thrust)
            {
                Thrusting = true;
                var aim = MouseAim.Instance;
                Vector3 direction = aim != null && aim.Active ? aim.AimDirection : transform.forward;
                // less and less push as the speed towards the aim nears the top speed of flapping flight
                float along = Vector3.Dot(velocity, direction);
                float room = Mathf.Clamp01(1f - along / Mathf.Max(1f, _settings.thrustMaxSpeed * topMul));
                _body.AddForce(direction * (_settings.thrustAccel * thrustMul * room), ForceMode.Acceleration);
                // beating wings carry part of the weight, or a climb could never start
                _body.AddForce(Vector3.up * (9.81f * _settings.thrustCarry * Mathf.Clamp01(room * 3f)), ForceMode.Acceleration);

                float climb = Mathf.Max(0f, direction.y);
                Energy -= dt * _settings.energyDrain * drainMul * (1f + climb * _settings.energyClimbCost);
                if (Energy <= 0f) { Energy = 0f; _empty = true; ExhaustedTimer = _settings.exhaustedLockSeconds; }

                // the first beat after a rest is the strong one
                if (_rest > 0.5f) FlightAudio.Dash(0.55f);
                _rest = 0f;
                _beat -= dt;
                if (_beat <= 0f)
                {
                    _beat = _settings.thrustBeatSeconds;
                    if (_kiwi.wingRig != null) _kiwi.wingRig.TriggerFlap();
                    FlightAudio.Flap(0.7f);
                    MovesFx.ThrustPuff(_body.position - direction * 0.5f, -direction);
                }
            }
            if (!thrust) _rest += dt;
            if (!thrust && !Hovering)
            {
                _beat = 0f;
                float gain = _settings.energyRecharge * rechargeMul;
                if (wind.y > 1.5f) gain *= _settings.energyUpdraftFactor;   // rising air carries the kiwi: it rests
                if (!Exhausted) Energy = Mathf.Min(1f, Energy + dt * gain); // tükenince bir süre hiç dolmaz
            }
        }
    }
}
