using System.Collections.Generic;
using Antjam.Flight;
using Antjam.Level;
using Antjam.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Survival
{
    /// <summary>
    /// Kuşlar sadece emojiyle konuşur: başlarının üstünde yazısız konuşma baloncukları (1-2 emoji).
    ///  - Yürürken yanından geçtiğin kiwiler kimi zaman sana emoji atar (koşuyorsan 💨, kanadın varsa ✨, kırıksa ❓...).
    ///  - Olaylar: göle iniş 🎉👋, havada çarpışma 😵, ona çarparsan 💢, ilk karşılaşma 👋🙂, dans partisi 🎵.
    ///  - Oyuncu 1-5 tuşlarıyla emoji atar (👋 ❤️ 😆 ❓ 🎵); yakındaki kiwiler uygun emojiyle cevap verir.
    /// Emoji görselleri Resources/Antjam/Emoji/emoji_*.png. Koloni olan sahnelerde kendiliğinden kurulur.
    /// </summary>
    public class EmoteSystem : MonoBehaviour
    {
        public static EmoteSystem Instance { get; private set; }

        [Header("Yürürken emoji")]
        [Tooltip("Bu mesafedeki kiwiler emoji atabilir (m)")]
        public float walkByRange = 10f;
        [Tooltip("İki emoji arası en az (sn) — her kiwi ayrı ayrı")]
        public float perKiwiCooldown = 10f;
        [Tooltip("Herhangi iki emoji arası (sn)")]
        public Vector2 globalGap = new Vector2(1.6f, 4f);
        [Range(0f, 1f)] public float chance = 0.4f;

        [Header("Baloncuk")]
        public float bubbleLife = 2.6f;
        public float emojiSize = 46f;

        static readonly string[] PlayerEmoteSet = { "wave", "heart", "laugh", "question", "music" };

        class Bubble { public Transform target; public string[] emojis; public float born, height, life; }
        readonly List<Bubble> bubbles = new List<Bubble>();
        readonly Dictionary<string, Texture2D> tex = new Dictionary<string, Texture2D>();
        readonly Dictionary<KiwiNPC, float> lastEmote = new Dictionary<KiwiNPC, float>();
        readonly List<(float at, KiwiNPC npc, string[] emojis)> pending = new List<(float, KiwiNPC, string[])>();

        KiwiColony colony;
        KiwiController player;
        KiwiNPC[] npcs = new KiwiNPC[0];
        float nextSearch, nextWalkCheck, nextGlobal, lastPlayerEmote = -10f;
        Camera cam;
        Core.GameManager game;

        // ------------------------------------------------------------ kurulum
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }
        static void OnSceneLoaded(Scene s, LoadSceneMode m) => Install();
        static void Install()
        {
            if (FindAnyObjectByType<Core.GameManager>() == null || FindAnyObjectByType<EmoteSystem>() != null) return;
            new GameObject("[UI] Emotes").AddComponent<EmoteSystem>();
        }

        void Awake() { Instance = this; }
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Hook(null, null);
        }

        void Hook(KiwiColony c, KiwiController p)
        {
            if (c != colony)
            {
                if (colony != null) { colony.Landed -= OnLanded; colony.AirBonk -= OnAirBonk; colony.FirstMeet -= OnFirstMeet; }
                colony = c;
                if (colony != null) { colony.Landed += OnLanded; colony.AirBonk += OnAirBonk; colony.FirstMeet += OnFirstMeet; }
            }
            if (p != player)
            {
                if (player != null) player.Bonked -= OnPlayerBonked;
                player = p;
                if (player != null) player.Bonked += OnPlayerBonked;
            }
        }

        Texture2D Tex(string name)
        {
            if (!tex.TryGetValue(name, out var t) || t == null) tex[name] = t = Resources.Load<Texture2D>("Antjam/Emoji/emoji_" + name);
            return t;
        }

        // ------------------------------------------------------------ dış kullanım
        /// <summary>Hedefin başı üstünde emoji baloncuğu (varsa eskisinin yerine).</summary>
        public void Show(Transform target, float height, params string[] emojis) => ShowFor(target, height, bubbleLife, emojis);

        /// <summary>Belirli süre kalan baloncuk (önemli mesajlar için daha uzun).</summary>
        public void ShowFor(Transform target, float height, float life, params string[] emojis)
        {
            if (target == null || emojis == null || emojis.Length == 0) return;
            bubbles.RemoveAll(b => b.target == target);
            bubbles.Add(new Bubble { target = target, emojis = emojis, born = Time.unscaledTime, height = height, life = life });
            if (bubbles.Count > 10) bubbles.RemoveAt(0);
        }

        void NpcEmote(KiwiNPC npc, params string[] emojis)
        {
            if (npc == null) return;
            lastEmote[npc] = Time.time;
            Show(npc.transform, 1.0f, emojis);
            Audio.FlightAudio.Talk(npc.Position, 0.55f, 0.15f);
        }

        void Later(float delay, KiwiNPC npc, params string[] emojis) => pending.Add((Time.time + delay, npc, emojis));

        // ------------------------------------------------------------ döngü
        void Update()
        {
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                Hook(FindAnyObjectByType<KiwiColony>(), FindAnyObjectByType<KiwiController>());
                if (game == null) game = FindAnyObjectByType<Core.GameManager>();
                npcs = FindObjectsByType<KiwiNPC>(FindObjectsSortMode.None);
                cam = Camera.main;
            }
            if (player == null) return;

            // Gecikmeli cevaplar
            for (int i = pending.Count - 1; i >= 0; i--)
                if (Time.time >= pending[i].at) { var p = pending[i]; pending.RemoveAt(i); if (CanTalk(p.npc)) NpcEmote(p.npc, p.emojis); }

            PlayerEmotes();
            WalkBy();
            DanceMusic();
        }

        static bool CanTalk(KiwiNPC n)
        {
            if (n == null) return false;
            var s = n.CurrentState;
            return s != KiwiNPC.State.Falling && s != KiwiNPC.State.Flying;
        }

        bool Cooled(KiwiNPC n) => !lastEmote.TryGetValue(n, out float t) || Time.time - t > perKiwiCooldown;

        bool OnScreen(Vector3 p)
        {
            if (cam == null) return true;
            var v = cam.WorldToViewportPoint(p);
            return v.z > 0f && v.x > 0.05f && v.x < 0.95f && v.y > 0.05f && v.y < 0.95f;
        }

        // Oyuncu 1-5: kendi emojisi + yakındakilerin cevabı
        void PlayerEmotes()
        {
            if (game != null && game.CurrentState != Core.GameManager.State.Play) return;
            for (int k = 0; k < PlayerEmoteSet.Length; k++)
            {
                if (!Input.GetKeyDown(KeyCode.Alpha1 + k)) continue;
                if (Time.unscaledTime - lastPlayerEmote < 0.6f) return;
                lastPlayerEmote = Time.unscaledTime;
                string e = PlayerEmoteSet[k];
                Show(player.transform, 1.15f, e);
                int replies = 0;
                foreach (var n in Nearest(player.transform.position, 12f, 6))
                {
                    if (!CanTalk(n) || replies >= 3) continue;
                    Later(Random.Range(0.4f, 1.3f) + replies * 0.25f, n, Reply(e));
                    replies++;
                }
                return;
            }
        }

        static string[] Reply(string e)
        {
            switch (e)
            {
                case "wave": return Pick(new[] { "wave" }, new[] { "smile" }, new[] { "wave", "smile" });
                case "heart": return Pick(new[] { "heart" }, new[] { "laugh", "heart" }, new[] { "smile" });
                case "laugh": return Pick(new[] { "laugh" }, new[] { "laugh", "laugh" }, new[] { "smile" });
                case "question": return Pick(new[] { "question" }, new[] { "worm" }, new[] { "exclaim" }, new[] { "question", "question" });
                default: return Pick(new[] { "music" }, new[] { "party" }, new[] { "music", "laugh" });
            }
        }

        static string[] Pick(params string[][] options) => options[Random.Range(0, options.Length)];

        // Yürürken yanından geçilen kiwiler
        void WalkBy()
        {
            if (Time.time < nextWalkCheck) return;
            nextWalkCheck = Time.time + 0.5f;
            if (Time.time < nextGlobal) return;
            bool walking = (player.CurrentMode == KiwiController.Mode.Ground || player.CurrentMode == KiwiController.Mode.Water)
                           && new Vector2(player.Velocity.x, player.Velocity.z).magnitude > 1.2f;
            if (!walking || Random.value > chance) return;

            KiwiNPC pick = null; int seen = 0;
            foreach (var n in npcs)
            {
                if (!CanTalk(n) || !Cooled(n)) continue;
                if ((n.Position - player.transform.position).sqrMagnitude > walkByRange * walkByRange) continue;
                if (!OnScreen(n.Position + Vector3.up)) continue;
                seen++;
                if (Random.Range(0, seen) == 0) pick = n;
            }
            if (pick == null) return;
            nextGlobal = Time.time + Random.Range(globalGap.x, globalGap.y);
            NpcEmote(pick, Contextual(pick));
        }

        string[] Contextual(KiwiNPC n)
        {
            if (n.CurrentState == KiwiNPC.State.Idle && Random.value < 0.12f) return new[] { "zzz" };
            if (n.CurrentState == KiwiNPC.State.Swimming && Random.value < 0.4f) return Pick(new[] { "drop" }, new[] { "drop", "smile" });
            if (player.SprintFactor > 0.6f) return Pick(new[] { "wind" }, new[] { "surprised" }, new[] { "exclaim", "wind" });
            if (player.WingsBroken) return Pick(new[] { "question" }, new[] { "drop" }, new[] { "surprised" });
            if (player.Design != null && Random.value < 0.5f) return Pick(new[] { "sparkle" }, new[] { "surprised", "sparkle" }, new[] { "heart" });
            return Pick(new[] { "wave" }, new[] { "smile" }, new[] { "heart" }, new[] { "worm" }, new[] { "music" },
                        new[] { "laugh" }, new[] { "wave", "smile" }, new[] { "question" });
        }

        float nextDance;
        void DanceMusic()
        {
            if (Time.time < nextDance) return;
            nextDance = Time.time + 1.2f;
            foreach (var n in npcs)
                if (n != null && n.CurrentState == KiwiNPC.State.Dancing && Cooled(n) && Random.value < 0.25f && OnScreen(n.Position))
                { NpcEmote(n, Pick(new[] { "music" }, new[] { "party" }, new[] { "music", "laugh" })); break; }
        }

        // ------------------------------------------------------------ olaylar
        void OnLanded(Vector3 at, bool water, int count, bool isPlayer)
        {
            if (!water) return;
            int k = 0;
            foreach (var n in Nearest(at, 25f, 8))
            {
                if ((n.Position - at).sqrMagnitude < 1.5f || !CanTalk(n) || k >= (isPlayer ? 3 : 1)) continue;
                Later(Vector3.Distance(n.Position, at) / RippleEffect.WaveSpeed + 0.25f + k * 0.2f, n,
                      isPlayer ? Pick(new[] { "party" }, new[] { "wave" }, new[] { "laugh" }, new[] { "heart" }, new[] { "wave", "party" })
                               : Pick(new[] { "wave" }, new[] { "smile" }, new[] { "surprised" }));
                k++;
            }
        }

        void OnAirBonk(Vector3 at)
        {
            foreach (var n in Nearest(at, 4f, 2)) { NpcEmote(n, "dizzy"); break; }
        }

        void OnPlayerBonked(Vector3 at, float speed)
        {
            foreach (var n in Nearest(at, 3f, 1)) { NpcEmote(n, speed > 8f ? new[] { "dizzy" } : Pick(new[] { "anger" }, new[] { "anger", "exclaim" })); break; }
        }

        void OnFirstMeet()
        {
            foreach (var n in Nearest(player != null ? player.transform.position : Vector3.zero, 10f, 1)) { NpcEmote(n, "wave", "smile"); break; }
        }

        List<KiwiNPC> Nearest(Vector3 from, float range, int max)
        {
            var list = new List<KiwiNPC>();
            foreach (var n in npcs) if (n != null && (n.Position - from).sqrMagnitude < range * range) list.Add(n);
            list.Sort((a, b) => (a.Position - from).sqrMagnitude.CompareTo((b.Position - from).sqrMagnitude));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        // ------------------------------------------------------------ çizim
        void OnGUI()
        {
            if (bubbles.Count == 0 || cam == null) return;
            UIKit.Begin();
            float now = Time.unscaledTime;
            for (int i = bubbles.Count - 1; i >= 0; i--)
            {
                var b = bubbles[i];
                float age = now - b.born;
                if (b.target == null || age > b.life) { bubbles.RemoveAt(i); continue; }
                Vector3 head = b.target.position + Vector3.up * (b.height + Mathf.Sin(age * 3f) * 0.03f);
                if (!UIKit.WorldToGUI(cam, head, out Vector2 g)) continue;
                float dist = Vector3.Distance(cam.transform.position, head);
                if (dist > 45f) continue;

                // Açılış: zıplayarak büyür; kapanış: küçülüp söner. Uzaktakiler biraz küçük.
                float pop = age < 0.35f ? Mathf.SmoothStep(0f, 1f, age / 0.2f) * (1f + 0.25f * Mathf.Sin(Mathf.Clamp01(age / 0.35f) * Mathf.PI)) : 1f;
                float outK = Mathf.Clamp01((b.life - age) / 0.35f);
                float sc = pop * Mathf.Lerp(1f, 0.65f, Mathf.InverseLerp(8f, 40f, dist)) * Mathf.Lerp(0.6f, 1f, outK);
                float es = emojiSize * sc;
                float pad = 10f * sc;
                float w = b.emojis.Length * es + (b.emojis.Length - 1) * 4f * sc + pad * 2f, h = es + pad * 2f;
                var r = new Rect(g.x - w * 0.5f, g.y - h - 14f * sc, w, h);

                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, outK);
                // gölge, baloncuk, kuyruk
                UIKit.Round(new Rect(r.x, r.y + 4f, r.width, r.height), new Color(0, 0, 0, 0.25f), h * 0.5f);
                UIKit.Round(r, new Color(1f, 0.99f, 0.96f, 0.97f), h * 0.5f);
                var m = GUI.matrix;
                UIKit.RotateAround(45f, new Vector2(g.x, r.yMax));
                UIKit.Rect(new Rect(g.x - 7f * sc, r.yMax - 7f * sc, 14f * sc, 14f * sc), new Color(1f, 0.99f, 0.96f, 0.97f));
                GUI.matrix = m;
                for (int k = 0; k < b.emojis.Length; k++)
                {
                    var t = Tex(b.emojis[k]);
                    if (t == null) continue;
                    // her emoji kendi küçük gecikmesiyle zıplar
                    float ek = Mathf.Clamp01((age - k * 0.08f) / 0.25f);
                    float bob = (1f - ek) * 8f * sc;
                    GUI.DrawTexture(new Rect(r.x + pad + k * (es + 4f * sc), r.y + pad + bob, es, es), t, ScaleMode.ScaleToFit, true);
                }
                GUI.color = old;
            }
        }
    }
}
