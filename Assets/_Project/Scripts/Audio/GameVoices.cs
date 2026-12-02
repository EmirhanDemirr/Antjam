using Antjam.Core;
using Antjam.Level;
using Antjam.Moves;
using Antjam.Survival;
using Antjam.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Audio
{
    /// <summary>
    /// The small voices of the game, tied to what already happens in it. Nothing in the game's own code calls this:
    /// it starts by itself, finds the colony, the inventory, the craftsman and the menu, and listens.
    ///   - kiwi_talk : the colony chatting around the player, a kiwi greeting on the first meeting, the craftsman's
    ///                 lines, the trader, the menu kiwi now and then, the player's own joy after a good move;
    ///   - kiwi_hurt : a kiwi landing hard, two kiwis bumping in the air (the player's own hurts: KiwiAudioBridge);
    ///   - kiwi_nam  : the player gathering wood, scrap and reeds; a kiwi pecking nearby;
    ///   - kiwi_viu  : a kiwi falling past (FallWhistles, started from here);
    ///   - a crowd talks over itself (one speaks, its neighbours answer on top of it) and answers together to what
    ///     the player does near it: a sonic burst, a hard crash, a broken wing. Who speaks is shown by VoiceLobby;
    ///   - ui_click  : every on-screen button of the game (menu, settings, pause, trade, workbench).
    /// </summary>
    [DefaultExecutionOrder(950)]
    public sealed class GameVoices : MonoBehaviour
    {
        public static GameVoices Instance { get; private set; }
        /// <summary>Kiwis of the colony that are near enough to be heard chatting. For tests.</summary>
        public int NearbyKiwis { get; private set; }
        /// <summary>How many times the colony chatted by itself.</summary>
        public int ChatterCount { get; private set; }
        /// <summary>How many times neighbours answered a kiwi that spoke, and lines of those answers that sounded.</summary>
        public int ConversationCount { get; private set; }
        public int AnswerCount { get; private set; }
        /// <summary>How many times the crowd answered together to something the player did, and why the last time.</summary>
        public int ReactionCount { get; private set; }
        public string LastReaction { get; private set; } = "";
        /// <summary>The kiwis of the colony (looked up once a second).</summary>
        internal KiwiNPC[] Npcs => _npcs;

        const float ChatterRange = 28f;

        KiwiColony _colony;
        Inventory _inventory;
        GameManager _game;
        KiwiMoves _moves;
        Antjam.Flight.KiwiController _player;
        FlightAudioSettings _settings;
        MainMenu _menu;
        KiwiNPC[] _npcs = new KiwiNPC[0];
        string _craftLine;
        GameManager.State _lastState;
        float _nextSearch, _nextChatter = 4f, _nextMenuChirp = 5f, _joyTime = -100f;
        string _menuScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("[Audio] GameVoices");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameVoices>();
            go.AddComponent<FallWhistles>();   // the whistle of the kiwis that fall past
            go.AddComponent<VoiceLobby>();     // who is speaking (name tags), and how far away they sound
        }

        void Awake() { _settings = FlightAudioSettings.Get(); _menuScene = _settings.menuScene; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Listen(null, null, null, null);
        }

        // ------------------------------------------------------------------ finding what to listen to

        void Listen(KiwiColony colony, Inventory inventory, KiwiMoves moves, Antjam.Flight.KiwiController player)
        {
            if (player != _player)
            {
                if (_player != null) { _player.HardImpact -= OnCrash; _player.WingsBrokeEvent -= OnWingsBroke; }
                _player = player;
                if (_player != null) { _player.HardImpact += OnCrash; _player.WingsBrokeEvent += OnWingsBroke; }
            }
            if (colony != _colony)
            {
                if (_colony != null) { _colony.Landed -= OnLanded; _colony.AirBonk -= OnAirBonk; _colony.FirstMeet -= OnFirstMeet; }
                _colony = colony;
                if (_colony != null) { _colony.Landed += OnLanded; _colony.AirBonk += OnAirBonk; _colony.FirstMeet += OnFirstMeet; }
            }
            if (inventory != _inventory)
            {
                if (_inventory != null) _inventory.Changed -= OnInventory;
                _inventory = inventory;
                if (_inventory != null) _inventory.Changed += OnInventory;
            }
            if (moves != _moves)
            {
                if (_moves != null) _moves.MoveDone -= OnMove;
                _moves = moves;
                if (_moves != null) _moves.MoveDone += OnMove;
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= _nextSearch)
            {
                _nextSearch = now + 1f;
                if (_game == null) _game = FindAnyObjectByType<GameManager>();
                Listen(FindAnyObjectByType<KiwiColony>(), Inventory.Instance, KiwiMoves.Instance, _game != null ? _game.kiwi : null);
                if (_menu == null) _menu = FindAnyObjectByType<MainMenu>();
                _npcs = _colony != null ? FindObjectsByType<KiwiNPC>(FindObjectsInactive.Exclude) : new KiwiNPC[0];
            }

            Menu(now);
            if (_game == null) return;

            // the craftsman says a new line
            var craftsman = CraftsmanKiwi.Current;
            string line = craftsman != null ? craftsman.Line : null;
            if (line != _craftLine)
            {
                _craftLine = line;
                if (craftsman != null && !string.IsNullOrEmpty(line)) FlightAudio.Talk(craftsman.transform.position, 1f, 0.15f);
            }

            // a trade opens: the kiwi being talked to greets
            var state = _game.CurrentState;
            if (state != _lastState)
            {
                if (state == GameManager.State.Trading) { var npc = Nearest(PlayerPosition(), 8f); if (npc != null) FlightAudio.Talk(npc.Position, 1f, 0.15f); }
                _lastState = state;
            }

            if (Time.timeScale > 0f && state != GameManager.State.Ending) { Chatter(now); Answers(now); }
            else _answers.Clear();
        }

        Vector3 PlayerPosition()
        {
            if (_game != null && _game.kiwi != null) return _game.kiwi.transform.position;
            var listener = FlightAudioDirector.Instance != null ? FlightAudioDirector.Instance.Listener : null;
            return listener != null ? listener.position : Vector3.zero;
        }

        KiwiNPC Nearest(Vector3 from, float range)
        {
            KiwiNPC best = null; float bestSqr = range * range;
            foreach (var npc in _npcs)
            {
                if (npc == null) continue;
                float sqr = (npc.Position - from).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = npc; }
            }
            return best;
        }

        // ------------------------------------------------------------------ the colony

        // every few seconds one of the kiwis near the player says something, or pecks at the ground
        void Chatter(float now)
        {
            if (now < _nextChatter) return;
            Vector3 player = PlayerPosition();
            int near = 0; KiwiNPC pick = null;
            foreach (var npc in _npcs)
            {
                if (npc == null || !npc.IsOnGround || npc.CurrentState == KiwiNPC.State.Dazed) continue;
                if ((npc.Position - player).sqrMagnitude > ChatterRange * ChatterRange) continue;
                near++;
                if (Random.Range(0, near) == 0) pick = npc;   // each of them equally likely
            }
            NearbyKiwis = near;
            // a crowd talks more often than a kiwi on its own
            _nextChatter = now + Random.Range(2.5f, 6f) / Mathf.Clamp(near / 6f, 0.6f, 1.5f);
            if (pick == null) return;
            ChatterCount++;
            bool pecking = pick.CurrentState == KiwiNPC.State.Idle && Random.value < 0.25f;
            if (pecking) FlightAudio.Nam(pick.Position, Random.Range(0.5f, 0.65f));
            else if (FlightAudio.Talk(pick.Position, Random.Range(0.6f, 0.85f), 0.5f) && _settings.voiceCrowd && near >= _settings.voiceCrowdFrom) Converse(pick, now);
        }

        // ------------------------------------------------------------------ a crowd talks over itself

        struct Answer { public float at; public KiwiNPC npc; public float volume, pitch; public string emoji; }
        readonly System.Collections.Generic.List<Answer> _answers = new System.Collections.Generic.List<Answer>();
        readonly System.Collections.Generic.List<KiwiNPC> _circle = new System.Collections.Generic.List<KiwiNPC>();
        float _nextReaction;

        // one kiwi spoke: one or two of those standing around it answer before it has finished
        void Converse(KiwiNPC speaker, float now)
        {
            Around(speaker.Position, 8f, speaker, true);
            if (_circle.Count == 0) return;
            ConversationCount++;
            int count = Mathf.Min(_circle.Count, Random.value < 0.45f ? 2 : 1);
            float at = now;
            for (int i = 0; i < count; i++)
            {
                at += Random.Range(0.14f, 0.3f);   // the lines are a third of a second long: this lands on top
                _answers.Add(new Answer { at = at, npc = _circle[i], volume = Random.Range(0.55f, 0.8f), pitch = 1f });
            }
        }

        // the kiwis around a place, nearest first, into _circle
        void Around(Vector3 at, float range, KiwiNPC except, bool groundOnly)
        {
            _circle.Clear();
            foreach (var npc in _npcs)
            {
                if (npc == null || npc == except || npc.CurrentState == KiwiNPC.State.Dazed || npc.CurrentState == KiwiNPC.State.Falling) continue;
                if (groundOnly && !npc.IsOnGround) continue;
                if ((npc.Position - at).sqrMagnitude > range * range) continue;
                _circle.Add(npc);
            }
            _circle.Sort((a, b) => (a.Position - at).sqrMagnitude.CompareTo((b.Position - at).sqrMagnitude));
        }

        void Answers(float now)
        {
            for (int i = _answers.Count - 1; i >= 0; i--)
            {
                var a = _answers[i];
                if (now < a.at) continue;
                _answers.RemoveAt(i);
                if (a.npc == null || now - a.at > 1f) continue;
                if (!FlightAudio.Talk(a.npc.Position, a.volume, 0.05f, a.pitch)) continue;
                AnswerCount++;
                if (a.emoji != null && EmoteSystem.Instance != null && a.npc.IsOnGround) EmoteSystem.Instance.Show(a.npc.transform, 1f, a.emoji);
            }
        }

        // ------------------------------------------------------------------ the crowd answers the player together

        static readonly string[] BurstEmoji = { "surprised", "exclaim", "surprised", "wind" };
        static readonly string[] CrashEmoji = { "laugh", "surprised", "dizzy", "laugh" };
        static readonly string[] BreakEmoji = { "surprised", "question", "exclaim" };

        // The kiwis within range shout one after another, the nearest first (the sound reaches them first), higher
        // and louder than their small talk. The nearest few show an emoji as well.
        void React(string why, Vector3 at, float range, int most, string[] emoji, float firstAfter)
        {
            float now = Time.unscaledTime;
            if (!_settings.voiceReactions || now < _nextReaction) return;
            if (_game == null || _game.CurrentState != GameManager.State.Play) return;
            Around(at, range, null, false);
            if (_circle.Count == 0) return;
            _nextReaction = now + Mathf.Max(0.5f, _settings.voiceReactGap);
            ReactionCount++; LastReaction = why;
            int count = Mathf.Min(_circle.Count, Mathf.Max(1, most));
            float time = now + firstAfter;
            for (int i = 0; i < count; i++)
            {
                var npc = _circle[i];
                time += Random.Range(0.13f, 0.24f);
                _answers.Add(new Answer
                {
                    at = time, npc = npc, volume = Random.Range(0.85f, 1f), pitch = Random.Range(1.1f, 1.3f),
                    emoji = i < 3 ? emoji[Random.Range(0, emoji.Length)] : null,
                });
            }
        }

        void OnCrash(float speed)
        {
            if (speed >= 12f) React("crash", PlayerPosition(), _settings.voiceReactRange * 0.5f, Mathf.Min(3, _settings.voiceReactMax), CrashEmoji, 0.3f);
        }

        void OnWingsBroke() { React("wing break", PlayerPosition(), _settings.voiceReactRange * 0.5f, Mathf.Min(3, _settings.voiceReactMax), BreakEmoji, 0.35f); }

        void OnLanded(Vector3 at, bool water, int count, bool isPlayer)
        {
            // (Emirhan) Göle inen herkesi koloni sesleriyle karşılar: dalga kime ulaşırsa o kiwi seslenir
            if (water) Greet(at, isPlayer);
            if (isPlayer || water) return;   // the player's own landing and the splashes are heard elsewhere
            FlightAudio.Hurt(at, 0.8f);
        }

        // ------------------------------------------------------------------ welcome chorus (Emirhan)
        // Göle biri inince: halka dalgası her kiwiye ulaştığı anda (KiwiNPC.Alert ile aynı gecikme) o kiwi "kiwi_talk" der.
        // Oyuncu inince daha kalabalık ve gür bir koro; koloniden biri inince birkaç yakın kiwi.
        const float GreetRangePlayer = 45f, GreetRangeOther = 30f;
        const int GreetersPlayer = 8, GreetersOther = 3;
        const float GreetGap = 0.12f;            // iki ses arası en az: üst üste binip boğulmasın (viyyy korosu biraz örtüşsün)
        float _nextOtherGreet;
        readonly System.Collections.Generic.List<(float time, KiwiNPC npc)> _greetPick = new System.Collections.Generic.List<(float, KiwiNPC)>();

        void Greet(Vector3 at, bool isPlayer)
        {
            float now = Time.time;
            if (!isPlayer)
            {
                if (now < _nextOtherGreet) return;   // kiwi yağmurunda her inişe koro olmasın
                _nextOtherGreet = now + 2.5f;
            }
            float range = isPlayer ? GreetRangePlayer : GreetRangeOther;
            _greetPick.Clear();
            foreach (var npc in _npcs)
            {
                if (npc == null) continue;
                var st = npc.CurrentState;
                if (st == KiwiNPC.State.Falling || st == KiwiNPC.State.Dazed || st == KiwiNPC.State.Flying) continue;
                float d = Vector3.Distance(npc.Position, at);
                if (d < 1.2f || d > range) continue;   // inen kiwinin kendisi değil
                _greetPick.Add((d / RippleEffect.WaveSpeed + Random.Range(0.12f, 0.45f), npc));
            }
            if (_greetPick.Count == 0) return;
            // Önce dalganın erken ulaştığı (yakın) kiwiler; aralarından rastgele birkaçı
            _greetPick.Sort((a, b) => a.time.CompareTo(b.time));
            int want = Mathf.Min(isPlayer ? GreetersPlayer : GreetersOther, _greetPick.Count);
            int pool = Mathf.Min(_greetPick.Count, want * 2);
            var chosen = _greetPick.GetRange(0, pool);
            for (int i = chosen.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (chosen[i], chosen[j]) = (chosen[j], chosen[i]); }
            chosen.RemoveRange(want, chosen.Count - want);
            StartCoroutine(GreetRoutine(chosen, isPlayer));
        }

        System.Collections.IEnumerator GreetRoutine(System.Collections.Generic.List<(float time, KiwiNPC npc)> list, bool isPlayer)
        {
            list.Sort((a, b) => a.time.CompareTo(b.time));
            float start = Time.time, last = -1f;
            foreach (var (time, npc) in list)
            {
                float at = Mathf.Max(time, last + GreetGap);
                last = at;
                while (Time.time - start < at) yield return null;
                if (npc == null) continue;
                if (isPlayer && FlightAudio.Has(Sfx.KiwiViu))
                {
                    // Oyuncu göle girince: tiz, uzun "viyyyy" tezahüratı — yüksek sesli, kiwinin yerinden (yönünü duyarsın)
                    var h = FlightAudio.Play(Sfx.KiwiViu, npc.Position, 1f);
                    h.SetPitch(Random.Range(1.25f, 1.6f));
                    h.SetVolume(Random.Range(1.1f, 1.35f) * FlightAudio.SfxVolume);
                    continue;
                }
                float vol = isPlayer ? Random.Range(0.8f, 1f) : Random.Range(0.6f, 0.8f);
                FlightAudio.Talk(npc.Position, vol, GreetGap * 0.8f);
            }
        }

        void OnAirBonk(Vector3 at) { FlightAudio.Hurt(at, 0.9f); }

        void OnFirstMeet()
        {
            var npc = Nearest(PlayerPosition(), 10f);
            FlightAudio.Talk(npc != null ? npc.Position : PlayerPosition(), 1f, 0.1f);
        }

        // ------------------------------------------------------------------ the player

        // more of something in the bag: gathered with the beak (nam nam), or handed over by a trader (a chirp)
        void OnInventory(Resource resource, int amount)
        {
            if (amount <= 0) return;
            if (_game != null && _game.CurrentState == GameManager.State.Trading)
            {
                var npc = Nearest(PlayerPosition(), 8f);
                FlightAudio.Talk(npc != null ? npc.Position : PlayerPosition(), 1f, 0.15f);
            }
            else FlightAudio.Nam(PlayerPosition(), 1f);
        }

        // a good move: now and then the kiwi cheers
        void OnMove(string move, int combo)
        {
            if (move == "SONIC BURST") React("sonic burst", PlayerPosition(), _settings.voiceReactRange, _settings.voiceReactMax, BurstEmoji, 0.15f);
            if (move == "SHOCKWAVE" || move == "PULL-UP") return;
            float now = Time.unscaledTime;
            bool big = move == "STRIKE" || move == "SONIC BURST" || combo >= 3;
            if (now - _joyTime < (big ? 2.5f : 6f)) return;
            if (!big && Random.value > 0.5f) return;
            if (FlightAudio.Talk(PlayerPosition(), 0.8f, 0.5f)) _joyTime = now;
        }

        // ------------------------------------------------------------------ the menu

        void Menu(float now)
        {
            if (_menu == null || _menu.kiwi == null || SceneManager.GetActiveScene().name != _menuScene) { _nextMenuChirp = now + Random.Range(4f, 8f); return; }
            if (now < _nextMenuChirp) return;
            _nextMenuChirp = now + Random.Range(7f, 14f);
            FlightAudio.Talk(_menu.kiwi.position, 0.55f, 0.5f);
        }

        // ------------------------------------------------------------------ buttons

        // The game's screens are drawn with GUI.Button. A button (or a slider) that is pressed becomes the "hot"
        // control and stops being it when the mouse lets go: that moment is the click. This script draws nothing;
        // it is asked first (lowest depth) so that it sees the mouse-up before the button takes it.
        bool _hot;

        void OnGUI()
        {
            GUI.depth = -10000;
            if (GUIUtility.hotControl != 0) { _hot = true; return; }
            if (!_hot) return;
            _hot = false;
            FlightAudio.UiClick();
        }
    }
}
