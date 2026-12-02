using System.Reflection;
using Antjam.Flight;
using Antjam.Survival;
using UnityEngine;

namespace Antjam.Moves
{
    /// <summary>
    /// The craftsman's welcome talk (Onboarding, Emirhan's) runs on a timer: six lines, about 25 seconds. The wings
    /// are handed over on the second line, so a player who takes off straight away kept reading the rest of the talk
    /// up in the air. This watches the player and ends the talk once they are flying or have walked away.
    /// Onboarding itself is not edited: its line counter is a private field, reached by reflection. If that field is
    /// renamed this does nothing (and says so once in the console).
    /// Only the welcome talk is ended. The talk about materials (Emir's: it starts when the gift wing falls apart in
    /// the air, and is meant to be heard while falling) is left alone, and so is anything said while the kiwi has no
    /// wings: falling is not taking off.
    /// </summary>
    public sealed class GuideHush : MonoBehaviour
    {
        /// <summary>How many times a talk was ended (tests).</summary>
        public static int HushCount { get; private set; }
        /// <summary>The talk's current line, -1 when silent or unknown (tests).</summary>
        public int Line => _onboarding != null && _line != null ? (int)_line.GetValue(_onboarding) : -1;
        /// <summary>True while the talk that is running is the welcome talk (tests).</summary>
        public bool WelcomeTalk => _onboarding != null && _talk != null && _welcome != null && ReferenceEquals(_talk.GetValue(_onboarding), _welcome.GetValue(null));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { HushCount = 0; }

        const float AirSeconds = 0.6f;      // flying this long: the talk is over
        const float AirHeight = 2.5f;       // ... and this far above where the talk began (a hop does not count)
        const float WalkAway = 16f;         // or this far from the craftsman (m)

        KiwiController _kiwi;
        Onboarding _onboarding;
        FieldInfo _line, _giver, _talk, _welcome;
        bool _warned;
        float _nextFind, _air, _groundY;
        int _lastLine = -1;

        void Awake() { _kiwi = GetComponent<KiwiController>(); }

        void Update()
        {
            if (_kiwi == null) return;
            if (_onboarding == null)
            {
                if (Time.unscaledTime < _nextFind) return;
                _nextFind = Time.unscaledTime + 1f;
                _onboarding = FindAnyObjectByType<Onboarding>();
                if (_onboarding == null) return;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                _line = typeof(Onboarding).GetField("giftLine", flags);
                _giver = typeof(Onboarding).GetField("giver", flags);
                _talk = typeof(Onboarding).GetField("talk", flags);
                _welcome = typeof(Onboarding).GetField("GiftTalk", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if ((_line == null || _line.FieldType != typeof(int)) && !_warned)
                {
                    _warned = true; _line = null;
                    Debug.LogWarning("[GuideHush] Onboarding.giftLine was not found: the craftsman's talk will not be cut short in the air.");
                }
            }
            if (_line == null) return;

            int line = (int)_line.GetValue(_onboarding);
            if (line < 0) { _lastLine = -1; _air = 0f; return; }
            if (_lastLine < 0) _groundY = _kiwi.transform.position.y;   // the talk has just begun
            _lastLine = line;

            // which talk is running: without the two fields (an older Onboarding) there is only the welcome talk
            bool welcome = _talk == null || _welcome == null || ReferenceEquals(_talk.GetValue(_onboarding), _welcome.GetValue(null));
            if (!welcome || !_kiwi.HasWings) { _air = 0f; return; }

            bool flying = _kiwi.CurrentMode == KiwiController.Mode.Air && _kiwi.transform.position.y > _groundY + AirHeight;
            _air = flying ? _air + Time.deltaTime : 0f;
            bool away = false;
            if (_giver != null && _giver.GetValue(_onboarding) is Component giver && giver != null)
                away = (giver.transform.position - _kiwi.transform.position).sqrMagnitude > WalkAway * WalkAway;

            if (_air >= AirSeconds || away)
            {
                _line.SetValue(_onboarding, -1);
                _lastLine = -1; _air = 0f;
                HushCount++;
            }
        }
    }
}
