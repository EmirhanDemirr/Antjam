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

        const float ChatterRange = 28f;

        KiwiColony _colony;
        Inventory _inventory;
        GameManager _game;
        KiwiMoves _moves;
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
        }

        void Awake() { _menuScene = FlightAudioSettings.Get().menuScene; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Listen(null, null, null);
        }

        // ------------------------------------------------------------------ finding what to listen to

        void Listen(KiwiColony colony, Inventory inventory, KiwiMoves moves)
        {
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
                Listen(FindAnyObjectByType<KiwiColony>(), Inventory.Instance, KiwiMoves.Instance);
                if (_game == null) _game = FindAnyObjectByType<GameManager>();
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

            if (Time.timeScale > 0f && state != GameManager.State.Ending) Chatter(now);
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
            else FlightAudio.Talk(pick.Position, Random.Range(0.6f, 0.85f), 0.5f);
        }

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
