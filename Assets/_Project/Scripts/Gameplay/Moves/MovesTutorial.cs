using Antjam.Audio;
using Antjam.Core;
using Antjam.Flight;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// The first minute of flying, one move at a time: each step says what to do and waits until the player has
    /// done it (or a while has passed), then the next one comes. Every new step slows the world for a moment, so
    /// the line can be read in flight. The dive is only asked for once the kiwi has climbed high enough for it. Runs once per game session, from the first
    /// take-off with wings; Tab skips it. Drawn by MovesHud.
    /// </summary>
    public sealed class MovesTutorial : MonoBehaviour
    {
        public static MovesTutorial Instance { get; private set; }
        /// <summary>True once the tutorial has been through in this session (so a new player gets it again after a restart).</summary>
        public static bool SeenThisSession;

        /// <summary>Text of the current step, null when there is nothing to show.</summary>
        public string Text { get; private set; }
        public int Step { get; private set; }
        public int StepCount => Steps;
        /// <summary>0..1 how far the current step is done (for a progress bar).</summary>
        public float Progress { get; private set; }
        /// <summary>Unscaled time of the last completed step (the box flashes).</summary>
        public float DoneTime { get; private set; } = -10f;
        public bool Running { get; private set; }

        const int Steps = 9;
        // (Emir) İki bölüm: temel adımlar (nişan, çırp, süzül) ilk kanatla; sonra hediye kanat dağılır (Survival.Onboarding).
        // Dalış bölümü (kapat-dal, burst, fırla, strike, halka) yeni kanatla belli yüksekliğe çıkınca kendiliğinden başlar.
        const int BasicsLast = 3, ClimbStep = 4;
        /// <summary>Temel adımlar bitti (ya da Tab ile geçildi) bu oturumda.</summary>
        public static bool BasicsDone;
        /// <summary>(Emir) Devam bölümü bekletiliyor: oyuncu ana kanadını yapana kadar (Survival.Onboarding yönetir).</summary>
        public static bool WaitForMainWing;
        /// <summary>Temel adımlar bitince bir kez.</summary>
        public static event System.Action BasicsFinished;

        KiwiMovesSettings _settings;
        KiwiMoves _moves;
        KiwiController _kiwi;
        GameManager _game;
        float _stepTime, _held, _startYaw;
        int _startBursts, _startStrikes, _startRings, _startCombo;
        bool _popped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; SeenThisSession = false; BasicsDone = false; WaitForMainWing = false; BasicsFinished = null; }

        void Awake()
        {
            Instance = this;
            _settings = KiwiMovesSettings.Get();
            _kiwi = GetComponent<KiwiController>();
        }

        void Start()
        {
            _moves = GetComponent<KiwiMoves>();
            _game = FindAnyObjectByType<GameManager>();
            if (_kiwi != null) _kiwi.UnfoldPopped += OnPopped;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_kiwi != null) _kiwi.UnfoldPopped -= OnPopped;
        }

        void OnPopped() { _popped = true; }

        float FloorY()
        {
            var field = Antjam.Wind.WindField.Instance;
            return field != null ? field.Center.y : 0f;
        }

        // a new step: the world slows for a moment, so the line can be read while flying
        float _slowUntil = -1f;
        const float SlowEase = 0.35f;

        void SlowMotion()
        {
            float now = Time.unscaledTime;
            if (_slowUntil < 0f) return;
            float scale = _settings.tutorialSlowScale;
            float want = now < _slowUntil ? scale : Mathf.Lerp(scale, 1f, (now - _slowUntil) / SlowEase);
            // never over a pause (0) or a hit-stop (0.05): those are somebody else's
            if (Time.timeScale < 0.1f) { if (now >= _slowUntil + SlowEase) _slowUntil = -1f; return; }
            Time.timeScale = Mathf.Clamp(want, scale, 1f);
            if (now >= _slowUntil + SlowEase) { Time.timeScale = 1f; _slowUntil = -1f; }
        }

        void OnDisable() { if (_slowUntil >= 0f && Time.timeScale > 0.1f) Time.timeScale = 1f; _slowUntil = -1f; }

        void Begin(int step)
        {
            if (_settings.tutorialSlowMo && _settings.tutorialSlowSeconds > 0f) _slowUntil = Time.unscaledTime + _settings.tutorialSlowSeconds;
            Step = step;
            _stepTime = 0f; _held = 0f; Progress = 0f; _popped = false;
            _startYaw = _kiwi.Yaw;
            _startBursts = _moves.SonicBursts; _startStrikes = _moves.Strikes; _startRings = _moves.RingsPassed; _startCombo = _moves.BestCombo;
        }

        void Finish()
        {
            if (_slowUntil >= 0f && Time.timeScale > 0.1f) Time.timeScale = 1f;
            _slowUntil = -1f;
            Running = false;
            SeenThisSession = true;
            Text = null;
        }

        void EndBasics()
        {
            if (_slowUntil >= 0f && Time.timeScale > 0.1f) Time.timeScale = 1f;
            _slowUntil = -1f;
            Running = false;
            Text = null;
            BasicsDone = true;
            BasicsFinished?.Invoke();
        }

        void Update()
        {
            if (!_settings.tutorialEnabled || SeenThisSession || _moves == null) { Text = null; return; }
            bool playing = _kiwi.InputEnabled && (_game == null || _game.CurrentState == GameManager.State.Play);
            bool flying = playing && _kiwi.CurrentMode == KiwiController.Mode.Air && _kiwi.HasWings;

            if (!Running)
            {
                if (!flying) { Text = null; return; }
                if (!BasicsDone) { Running = true; Begin(1); }
                // (Emir) devam bölümü: ana kanatla ilk kalkışta "YÜKSEL" ile başlar, yeterince yükselince dalış adımları gelir
                else if (!WaitForMainWing) { Running = true; Begin(ClimbStep); }
                else { Text = null; return; }
            }
            if (Input.GetKeyDown(KeyCode.Tab)) { if (!BasicsDone) EndBasics(); else Finish(); return; }
            if (!playing)
            {
                // paused, at the table: wait, and give the clock back
                if (_slowUntil >= 0f && Time.timeScale > 0.1f) Time.timeScale = 1f;
                _slowUntil = -1f;
                Text = null;
                return;
            }
            SlowMotion();

            float dt = Time.deltaTime;
            bool mouse = MouseAim.Enabled && MouseAim.Instance != null && MouseAim.Instance.Available;
            var assist = FlightAssist.Instance;
            bool done = false;
            float limit = 22f;   // nobody is kept on a step for ever
            if (flying) _stepTime += dt;

            switch (Step)
            {
                case 1:
                    Text = mouse ? "FARE ile nişan al: kiwi baktığın yere uçar" : "A / D ile yat, W / S ile burnu indir ve kaldır";
                    Progress = Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(_startYaw, _kiwi.Yaw)) / 40f);
                    done = Progress >= 1f; limit = 14f;
                    break;
                case 2:
                    Text = mouse ? "W'ye basılı tut: nişana doğru kanat çırp (ENERJİ harcar)" : "Q'ya basılı tut: kanat çırp (ENERJİ harcar)";
                    if (assist != null && assist.Thrusting) _held += dt;
                    Progress = Mathf.Clamp01(_held / 1.2f);
                    done = Progress >= 1f; limit = 16f;
                    break;
                case 3:
                    Text = mouse ? "S'ye basılı tut: frenle ve süzül. Beyaz akımın içinde seni yukarı taşır" : "SAĞ TIK'a basılı tut: frenle ve süzül";
                    if (assist != null && assist.Hovering) _held += dt;
                    Progress = Mathf.Clamp01(_held / 1f);
                    done = Progress >= 1f; limit = 16f;
                    break;
                case 4:
                {
                    // the dive and the burst need room under the kiwi: first get up there
                    float need = _settings.tutorialDiveHeight;
                    float height = _kiwi.transform.position.y - FloorY();
                    Text = "Şimdi YÜKSEL: W ile çırp, beyaz akımın içinde S ile süzül  (" + Mathf.Max(0, Mathf.RoundToInt(height)) + " / " + Mathf.RoundToInt(need) + " m)";
                    Progress = Mathf.Clamp01(height / Mathf.Max(1f, need));
                    done = Progress >= 1f; limit = 240f;
                    break;
                }
                case 5:
                    Text = "SHIFT'i basılı tut ve aşağı nişan al: kanatları kapat, DAL";
                    if (_kiwi.Tuck > 0.6f && _moves.Airspeed > 22f) _held += dt;
                    Progress = Mathf.Clamp01(_held / 0.8f);
                    done = Progress >= 1f;
                    break;
                case 6:
                    Text = "Bırakma! Alttaki hız çubuğu işareti geçince: SONIC BURST";
                    Progress = Mathf.Max(_moves.SonicCharge, Mathf.InverseLerp(0f, _settings.sonicSpeed, _moves.Airspeed) * 0.9f);
                    done = _moves.SonicBursts > _startBursts; limit = 30f;
                    break;
                case 7:
                    Text = "SHIFT'i bırak: hızını yüksekliğe çevir, yukarı fırla";
                    Progress = _popped ? 1f : 0f;
                    done = _popped || (_stepTime > 1f && _kiwi.Tuck < 0.3f && _kiwi.Velocity.y > 2f); limit = 12f;
                    break;
                case 8:
                    Text = "Bir ENKAZA nişan al, SOL TIK ile kilitle, SHIFT ile üstüne dal (FALCON STRIKE)";
                    Progress = _moves.Strikes > _startStrikes ? 1f : 0f;
                    done = _moves.Strikes > _startStrikes; limit = 30f;
                    break;
                case 9:
                    Text = "Yeşil HALKALARDAN geç, hareketleri art arda yap: COMBO puanı katlar";
                    Progress = Mathf.Clamp01(Mathf.Max(_moves.Combo / 3f, _moves.RingsPassed > _startRings ? 1f : 0f));
                    done = _moves.RingsPassed > _startRings || _moves.Combo >= 3; limit = 30f;
                    break;
            }

            if (done || _stepTime > limit)
            {
                if (done)
                {
                    DoneTime = Time.unscaledTime;
                    // a small rising chime for every step learned
                    var director = FlightAudioDirector.Instance;
                    if (director != null && director.Moments != null)
                        director.Moments.Trigger(Moment.ComboNote, 0.8f, 0f, FlightAudioSettings.Get().RockHz(Step + 1) * 2f);
                }
                if (Step >= Steps) Finish(); else if (Step == BasicsLast && !BasicsDone) EndBasics(); else Begin(Step + 1);
            }
        }
    }
}
