using Antjam.Core;
using Antjam.Flight;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// The score of a run: points for every move, multiplied by the combo it was made in; points for height won;
    /// a bonus for a fast escape. Counts what happened (bursts, strikes, best combo, top speed) for the summary at
    /// the end, where it turns into a medal. The best score is kept between sessions.
    /// </summary>
    public sealed class RunScore : MonoBehaviour
    {
        public static RunScore Instance { get; private set; }
        const string BestPref = "antjam.bestScore";

        public int Score { get; private set; }
        /// <summary>Points of the last gain and when it happened (unscaled time), for the pop-up.</summary>
        public int LastGain { get; private set; }
        public int LastMultiplier { get; private set; } = 1;
        public float LastGainTime { get; private set; } = -10f;
        public float TopSpeed { get; private set; }
        public float MaxHeight { get; private set; }
        public int MoveCount { get; private set; }

        /// <summary>Set once the run has ended.</summary>
        public bool Finished { get; private set; }
        public int TimeBonus { get; private set; }
        public int Total => Score + TimeBonus;
        public float FinishTime { get; private set; }
        /// <summary>0 none, 1 bronze, 2 silver, 3 gold.</summary>
        public int Medal { get; private set; }
        public int Best { get; private set; }
        public bool NewBest { get; private set; }

        KiwiMovesSettings _settings;
        KiwiMoves _moves;
        KiwiController _kiwi;
        GameManager _game;
        float _floorY, _heightCounted;
        bool _heightStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this;
            _settings = KiwiMovesSettings.Get();
            _kiwi = GetComponent<KiwiController>();
            Best = PlayerPrefs.GetInt(BestPref, 0);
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

        int PointsFor(string move)
        {
            switch (move)
            {
                case "SONIC BURST": return _settings.pointsSonicBurst;
                case "STRIKE": return _settings.pointsStrike;
                case "RING": return _settings.pointsRing;
                case "SHOCKWAVE": return _settings.pointsShockwave;
                case "NEAR MISS": return _settings.pointsNearMiss;
                case "PULL-UP": return _settings.pointsPullUp;
                default: return 0;
            }
        }

        void OnMove(string move, int combo)
        {
            if (Finished) return;
            int points = PointsFor(move);
            if (points <= 0) return;
            int multiplier = Mathf.Clamp(combo, 1, Mathf.Max(1, _settings.maxMultiplier));
            Add(points * multiplier, multiplier);
            MoveCount++;
        }

        void Add(int points, int multiplier)
        {
            Score += points;
            // gains close together are shown as one growing number
            LastGain = Time.unscaledTime - LastGainTime < 0.6f ? LastGain + points : points;
            LastMultiplier = multiplier;
            LastGainTime = Time.unscaledTime;
        }

        void Update()
        {
            if (_kiwi == null || Finished) return;
            var mode = _kiwi.CurrentMode;
            bool playing = _game == null || _game.CurrentState == GameManager.State.Play;

            if (playing && mode == KiwiController.Mode.Air && _kiwi.HasWings)
            {
                if (_moves != null && _moves.Airspeed > TopSpeed) TopSpeed = _moves.Airspeed;
                // height is counted from where the kiwi first took off, and every metre only once
                float y = _kiwi.transform.position.y;
                if (!_heightStarted) { _heightStarted = true; _floorY = y; _heightCounted = 0f; }
                float height = y - _floorY;
                if (height > MaxHeight) MaxHeight = height;
                int metres = Mathf.FloorToInt(height - _heightCounted);
                if (metres > 0)
                {
                    _heightCounted += metres;
                    Score += metres * _settings.pointsPerMetre;   // quietly: no pop-up for every metre
                }
            }

            if (_game != null && _game.CurrentState == GameManager.State.Ending) Finish(_game.PlayTime);
        }

        /// <summary>Ends the run: time bonus, medal, best score.</summary>
        public void Finish(float playSeconds)
        {
            if (Finished) return;
            Finished = true;
            FinishTime = playSeconds;
            // the par time is given for a pit 220 m deep and grows with the pit
            var field = Antjam.Wind.WindField.Instance;
            float par = _settings.parSeconds * (field != null ? Mathf.Max(0.25f, field.pitHeight / 220f) : 1f);
            TimeBonus = Mathf.Max(0, Mathf.RoundToInt((par - playSeconds) * _settings.pointsPerSecondUnderPar));
            int total = Total;
            Medal = total >= _settings.goldScore ? 3 : total >= _settings.silverScore ? 2 : total >= _settings.bronzeScore ? 1 : 0;
            NewBest = total > Best;
            if (NewBest) { Best = total; PlayerPrefs.SetInt(BestPref, total); }
        }
    }
}
