using Antjam.Core;
using Antjam.Flight;
using Antjam.Level;
using Antjam.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Survival
{
    /// <summary>
    /// Oyuncuyu ilk andan oyuna bağlayan rehber:
    ///  - Hedef satırı (sol üst, durum başlığının altında): her an "şimdi ne yapmalıyım" — göl → malzeme (eksikler sayıyla)
    ///    → tezgâh → havalan → sıradaki tezgâh/çıkış. Hedef tamamlanınca satır yeşil tikle zıplar.
    ///  - İşaretçi: hedef bir tezgâhsa ekrandayken üstünde mesafe, ekran dışındayken kenarda yönü gösteren ok.
    ///  - Hoş geldin kiwisi: kıyıya ilk çıkışta en yakın kiwi 👋❤️ ile yanına gelir, 2 kumaş + 1 odun hediye eder.
    /// Oyun sahnesinde (GameManager) kendiliğinden kurulur.
    /// </summary>
    public class Onboarding : MonoBehaviour
    {
        [Header("Malzeme hedefi (ilk kanat için)")]
        public int needWood = 3, needFabric = 2, needMetal = 0;

        GameManager game;
        KiwiController kiwi;
        GameHUD hud;
        float nextFind;
        bool welcomed;
        float groundTime;

        // hedef
        int stage = -1; float stageChangedAt = -10f; string text, sub;
        Workbench target;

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
            if (FindAnyObjectByType<GameManager>() == null || FindAnyObjectByType<Onboarding>() != null) return;
            new GameObject("[UI] Onboarding").AddComponent<Onboarding>();
        }

        void Update()
        {
            if (Time.unscaledTime >= nextFind)
            {
                nextFind = Time.unscaledTime + 1f;
                if (game == null) game = FindAnyObjectByType<GameManager>();
                if (kiwi == null) kiwi = game != null ? game.kiwi : FindAnyObjectByType<KiwiController>();
                if (hud == null) hud = game != null ? game.hud : FindAnyObjectByType<GameHUD>();
            }
            if (game == null || kiwi == null || game.CurrentState != GameManager.State.Play) return;

            SplashCue();
            Welcome();
            CraftsmanGift();
            Milestones();
            UpdateGoal();
        }

        // ------------------------------------------------------------ Usta Kiwi: hediye kanat + kısa anlatım
        static readonly (string text, string[] emote)[] GiftTalk =
        {
            ("Hoş geldin evlat! Girdap seni de mi savurdu? Burası kiwi çukuru.", new[] { "wave" }),
            ("Buradan tek çıkış var: uçmak. Al, ilk kanadın benden hediye!", new[] { "wing", "sparkle" }),
            ("Shift ile koş, hızlanınca Space'e bas: havalanırsın. Havada Space ile çırp.", new[] { "wind" }),
            ("Beyaz yükselen akımlara gir, seni yukarı taşır. Daire çizerek yüksel!", new[] { "sparkle" }),
            ("Kanadın kırılırsa malzeme getir: ağaçtan odun, sazdan kumaş, hurdadan metal. Yenisini yaparım.", new[] { "wing", "heart" }),
            ("Haydi, yukarı! Çukurun ağzında görüşürüz.", new[] { "laugh" }),
        };
        const float GiftLineTime = 4.2f;
        bool gifted;
        int giftLine = -1; float giftLineStart;
        CraftsmanKiwi giver;
        float nextGiverSearch;

        void CraftsmanGift()
        {
            if (giftLine >= 0)
            {
                bool skip = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                if (skip || Time.time - giftLineStart > GiftLineTime) NextGiftLine();
                return;
            }
            if (gifted || kiwi.Design != null || kiwi.CurrentMode != KiwiController.Mode.Ground) return;
            if (Time.time < nextGiverSearch) return;
            nextGiverSearch = Time.time + 0.3f;
            CraftsmanKiwi best = null; float bd = 4.8f * 4.8f;
            foreach (var c in FindObjectsByType<CraftsmanKiwi>())
            {
                float d = (c.transform.position - kiwi.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            if (best == null) return;
            gifted = true;
            giver = best;
            giftLine = -1;
            NextGiftLine();
        }

        void NextGiftLine()
        {
            giftLine++;
            giftLineStart = Time.time;
            if (giftLine >= GiftTalk.Length) { giftLine = -1; return; }
            var line = GiftTalk[giftLine];
            if (giver != null)
            {
                EmoteSystem.Instance?.ShowFor(giver.transform, 1.25f, GiftLineTime - 0.4f, line.emote);
                Audio.FlightAudio.Talk(giver.transform.position, 0.8f, 0.1f);
            }
            if (giftLine == 1 && kiwi.Design == null)
            {
                // Hediye kanat: ücretsiz, dengeli şablon
                kiwi.EquipWings(Wings.WingDesign.Default());
                hud?.FloatText(kiwi.transform.position + Vector3.up * 0.4f, "İlk kanat — Usta'dan hediye!", true);
                EmoteSystem.Instance?.ShowFor(kiwi.transform, 1.15f, 3f, "laugh", "heart");
            }
        }

        void DrawGiftTalk()
        {
            if (giftLine < 0 || giftLine >= GiftTalk.Length) return;
            float age = Time.time - giftLineStart;
            float a = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((GiftLineTime - age) / 0.25f + (giftLine < GiftTalk.Length - 1 ? 1f : 0f));
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            var r = new Rect(UIKit.RefW * 0.5f - 520f, UIKit.RefH - 300f, 1040f, 112f);
            UIKit.Round(new Rect(r.x, r.y + 6f, r.width, r.height), new Color(0f, 0f, 0f, 0.3f), 22f);
            UIKit.Round(r, new Color(0.05f, 0.04f, 0.03f, 0.9f), 22f);
            // usta rozeti: kızıl daire + çekiç
            var c = new Vector2(r.x + 56f, r.center.y);
            UIKit.Circle(c, 36f, UIKit.KiwiRed);
            UIKit.Ring(c, 36f, new Color(1f, 0.85f, 0.4f), 3f);
            UIKit.Line(c + new Vector2(-12f, 14f), c + new Vector2(8f, -8f), new Color(0.35f, 0.22f, 0.12f), 6f);
            UIKit.Round(new Rect(c.x - 2f, c.y - 22f, 26f, 14f), new Color(0.75f, 0.76f, 0.8f), 3f);
            if (stTalkName == null)
            {
                stTalkName = new GUIStyle(UIKit.Small) { fontSize = 18, fontStyle = FontStyle.Bold };
                stTalk = new GUIStyle(UIKit.Label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true };
                stTalkHint = new GUIStyle(UIKit.Small) { fontSize = 15, alignment = TextAnchor.MiddleRight };
            }
            UIKit.Print(new Rect(r.x + 112f, r.y + 12f, 300f, 24f), "USTA KİWİ", stTalkName, new Color(1f, 0.85f, 0.4f), false);
            // daktilo efekti: yazı harf harf belirir
            string full = GiftTalk[giftLine].text;
            int n = Mathf.Clamp(Mathf.FloorToInt(age * 55f), 0, full.Length);
            UIKit.Print(new Rect(r.x + 112f, r.y + 38f, r.width - 140f, 64f), full.Substring(0, n), stTalk, Color.white, false);
            // ilerleme noktaları + ipucu
            for (int i = 0; i < GiftTalk.Length; i++)
                UIKit.Circle(new Vector2(r.xMax - 150f + i * 14f, r.yMax - 16f), 4f, i <= giftLine ? Color.white : new Color(1f, 1f, 1f, 0.25f));
            UIKit.Print(new Rect(r.xMax - 330f, r.yMax - 28f, 160f, 24f), "Enter: geç", stTalkHint, new Color(1f, 1f, 1f, 0.5f), false);
            GUI.color = old;
        }
        GUIStyle stTalkName, stTalk, stTalkHint;

        // ------------------------------------------------------------ göle düşünce: 😢 + kanat
        bool splashCued; float waterSince = -1f;

        /// <summary>Göle ilk düşüşten hemen sonra kendi kuşumuz üzgün yüz ve kanat emojisi atar: "kanadım yok, kanat lazım".</summary>
        void SplashCue()
        {
            if (splashCued || kiwi.Design != null) return;
            if (kiwi.CurrentMode != KiwiController.Mode.Water) { waterSince = -1f; return; }
            if (waterSince < 0f) waterSince = Time.time;
            if (Time.time - waterSince < 0.9f) return;          // sıçrama dalgası bir otursun
            splashCued = true;
            EmoteSystem.Instance?.ShowFor(kiwi.transform, 1.15f, 4.5f, "sad", "wing");
            Audio.FlightAudio.Talk(kiwi.transform.position, 0.7f, 0.1f);
        }

        // ------------------------------------------------------------ kutlama anları
        bool celebratedWings, celebratedFlight;

        void Milestones()
        {
            if (!celebratedWings && kiwi.Design != null && !kiwi.WingsBroken && giftLine < 0)   // Usta konuşurken bekle
            {
                celebratedWings = true;
                hud?.ShowBanner("KANATLARIN HAZIR!", "Koşarak hızlan, Space ile havalan");
                Cheer(14f, 3, "party", "sparkle");
            }
            if (celebratedWings && !celebratedFlight && kiwi.CurrentMode == KiwiController.Mode.Air && kiwi.transform.position.y > 3f)
            {
                celebratedFlight = true;
                hud?.ShowBanner("İLK UÇUŞUN!", "Beyaz yükselen akımlara gir, çukurun ağzına yüksel");
                Cheer(30f, 4, "laugh", "party");
            }
        }

        /// <summary>Yakındaki kiwiler sırayla emojiyle alkışlar.</summary>
        void Cheer(float range, int count, string a, string b)
        {
            var emotes = EmoteSystem.Instance;
            if (emotes == null) return;
            int k = 0;
            foreach (var n in FindObjectsByType<KiwiNPC>())
            {
                if (k >= count || n == null || n.CurrentState == KiwiNPC.State.Falling) continue;
                if ((n.Position - kiwi.transform.position).sqrMagnitude > range * range) continue;
                emotes.Show(n.transform, 1f, k % 2 == 0 ? a : b);
                k++;
            }
            if (k > 0) Audio.FlightAudio.Talk(kiwi.transform.position, 0.8f, 0.1f);
        }

        // ------------------------------------------------------------ hoş geldin kiwisi
        void Welcome()
        {
            if (welcomed) return;
            if (kiwi.CurrentMode != KiwiController.Mode.Ground) { groundTime = 0f; return; }
            groundTime += Time.deltaTime;
            if (groundTime < 0.8f) return;      // kıyıya gerçekten çıktı
            welcomed = true;

            KiwiNPC best = null; float bestD = 30f * 30f;
            foreach (var n in FindObjectsByType<KiwiNPC>())
            {
                if (n == null || n.CurrentState == KiwiNPC.State.Falling || n.CurrentState == KiwiNPC.State.Flying) continue;
                float d = (n.Position - kiwi.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = n; }
            }
            if (best == null) return;
            best.Alert(kiwi.transform.position, 0f);                     // zıplar, döner, yanına yürür
            EmoteSystem.Instance?.Show(best.transform, 1f, "wave", "heart");
            Audio.FlightAudio.Talk(best.Position, 0.9f, 0.1f);
            StartCoroutine(Gift(best));
        }

        System.Collections.IEnumerator Gift(KiwiNPC from)
        {
            yield return new WaitForSeconds(1.6f);
            var inv = Inventory.Instance;
            if (inv != null) { inv.Add(Resource.Fabric, 2); inv.Add(Resource.Wood, 1); }
            if (hud != null)
            {
                Vector3 at = from != null ? from.Position : kiwi.transform.position;
                hud.FloatText(at + Vector3.up * 0.6f, "Hoş geldin hediyesi!", true);
                hud.FloatText(kiwi.transform.position, "+2 Kumaş  +1 Odun");
            }
            if (from != null) EmoteSystem.Instance?.Show(from.transform, 1f, "smile", "sparkle");
        }

        // ------------------------------------------------------------ hedef
        void UpdateGoal()
        {
            var inv = Inventory.Instance;
            int s; string t, sb = null; Workbench tgt = null;
            bool hasWings = kiwi.Design != null && !kiwi.WingsBroken;

            if (kiwi.CurrentMode == KiwiController.Mode.Water && kiwi.Design == null && !welcomed)
            { s = 0; t = "Kıyıya yüz"; sb = "W/A/S/D"; }
            else if (kiwi.WingsBroken)
            { s = 3; t = "Kanadın kırık — tezgâhta onar"; tgt = NearestBench(); sb = "E: Usta Kiwi"; }
            else if (!hasWings && !gifted)
            { s = 1; t = "Usta Kiwi'ye git — ilk kanadın hediye!"; tgt = NearestBench(); sb = "tezgâhın yanındaki kiwiye yürü"; }
            else if (giftLine >= 0)
            { s = 2; t = "Usta Kiwi'yi dinle"; sb = "Enter: geç"; }
            else if (!hasWings)
            {
                int w = inv != null ? inv.Get(Resource.Wood) : 0, f = inv != null ? inv.Get(Resource.Fabric) : 0, m = inv != null ? inv.Get(Resource.Metal) : 0;
                bool enough = Inventory.Unlimited || (w >= needWood && f >= needFabric && m >= needMetal);
                if (!enough)
                {
                    s = 1; t = "Malzeme topla";
                    sb = $"Odun {Mathf.Min(w, needWood)}/{needWood}   ·   Kumaş {Mathf.Min(f, needFabric)}/{needFabric}" + (needMetal > 0 ? $"   ·   Metal {Mathf.Min(m, needMetal)}/{needMetal}" : "")
                         + "   —   sol tık: gagala";
                }
                else { s = 2; t = "Tezgâha git — Usta Kiwi kanat yapar"; tgt = NearestBench(); sb = "E: kanat tasarla"; }
            }
            else if (kiwi.CurrentMode == KiwiController.Mode.Ground || kiwi.CurrentMode == KiwiController.Mode.Water)
            { s = 4; t = "Koş ve havalan"; sb = "Shift: koş   ·   hızlanınca Space"; }
            else
            {
                tgt = NextBenchAbove();
                s = 5;
                t = tgt != null ? "Yüksel — sıradaki tezgâh " + Mathf.RoundToInt(tgt.transform.position.y) + " m" : "Çıkışa yüksel — " + Mathf.RoundToInt(game.exitHeight) + " m";
                sb = "beyaz yükselen akımlara gir   ·   S: süzül";
            }

            if (s != stage)
            {
                if (stage >= 0 && s > stage) stageChangedAt = Time.unscaledTime;   // ilerleme: tik + zıplama
                stage = s;
            }
            text = t; sub = sb; target = tgt;
        }

        Workbench NearestBench()
        {
            Workbench best = null; float bd = float.MaxValue;
            foreach (var w in Workbench.All)
            {
                if (w == null) continue;
                // yerdeyken aynı kattaki (yakın yükseklikteki) tezgâhı tercih et
                float d = (w.transform.position - kiwi.transform.position).sqrMagnitude + Mathf.Abs(w.transform.position.y - kiwi.transform.position.y) * 40f;
                if (d < bd) { bd = d; best = w; }
            }
            return best;
        }

        Workbench NextBenchAbove()
        {
            Workbench best = null; float by = float.MaxValue;
            float y = kiwi.transform.position.y + 3f;
            foreach (var w in Workbench.All)
            {
                if (w == null) continue;
                float wy = w.transform.position.y;
                if (wy > y && wy < by) { by = wy; best = w; }
            }
            return best;
        }

        // ------------------------------------------------------------ çizim
        void OnGUI()
        {
            if (game == null || kiwi == null || game.CurrentState != GameManager.State.Play || string.IsNullOrEmpty(text)) return;
            UIKit.Begin();
            float now = Time.unscaledTime;
            float since = now - stageChangedAt;

            // Hedef satırı: durum başlığının altında (kanat kartı varsa onun altında)
            float y = kiwi.Design != null ? 246f : 140f;
            float pop = since < 0.6f ? 1f + 0.12f * Mathf.Sin(since / 0.6f * Mathf.PI) : 1f;
            if (stMain == null) { stMain = new GUIStyle(UIKit.Label) { fontStyle = FontStyle.Bold, wordWrap = false }; stSmall = new GUIStyle(UIKit.Small) { fontSize = 16, wordWrap = false }; }
            var main = stMain; main.fontSize = Mathf.RoundToInt(22 * pop);
            var small = stSmall;
            float tw = Mathf.Max(main.CalcSize(new GUIContent(text)).x, sub != null ? small.CalcSize(new GUIContent(sub)).x : 0f);
            var r = new Rect(120f, y, tw + 74f, sub != null ? 64f : 42f);
            bool done = since < 1.4f;
            UIKit.Round(r, done ? new Color(0.12f, 0.35f, 0.14f, 0.88f) : new Color(0.03f, 0.03f, 0.03f, 0.78f), 14);
            // simge: hedef halkası ya da tik
            var c = new Vector2(r.x + 26f, r.y + 21f);
            if (done)
            {
                UIKit.Circle(c, 12f, new Color(0.45f, 0.9f, 0.45f));
                UIKit.Line(c + new Vector2(-6, 0), c + new Vector2(-1, 5), Color.white, 3.5f);
                UIKit.Line(c + new Vector2(-1, 5), c + new Vector2(7, -5), Color.white, 3.5f);
            }
            else
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 4f);
                UIKit.Ring(c, 11f + pulse * 2f, new Color(1f, 0.85f, 0.4f, 0.9f), 3f);
                UIKit.Circle(c, 4f, new Color(1f, 0.85f, 0.4f));
            }
            UIKit.Print(new Rect(r.x + 48f, r.y + 6f, tw + 20f, 30f), text, main, Color.white, false);
            if (sub != null) UIKit.Print(new Rect(r.x + 48f, r.y + 36f, tw + 20f, 24f), sub, small, new Color(1f, 1f, 1f, 0.7f), false);

            if (target != null) DrawMarker(target.transform.position + Vector3.up * 2.6f);
            DrawGiftTalk();
        }

        GUIStyle stMain, stSmall, stMarker;
        GUIStyle MarkerStyle(int size)
        {
            if (stMarker == null) stMarker = new GUIStyle(UIKit.Small) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            stMarker.fontSize = size;
            return stMarker;
        }

        static Texture2D tri;
        /// <summary>Aşağıyı gösteren, kenarları yumuşak beyaz üçgen dokusu (renk GUI.color ile verilir).</summary>
        static Texture2D Triangle()
        {
            if (tri != null) return tri;
            const int s = 64;
            tri = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // GUI'de doku üstten alta: y=s-1 üst kenar (geniş), y=0 sivri uç (aşağı)
                    float v = (y + 0.5f) / s;                 // 0 alt uç, 1 üst
                    float half = v * 0.5f;                    // o satırdaki yarı genişlik
                    float u = Mathf.Abs((x + 0.5f) / s - 0.5f);
                    float a = Mathf.Clamp01((half - u) * s * 0.6f) * Mathf.Clamp01((1f - v) * s * 0.6f + 1f);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            tri.SetPixels(px);
            tri.Apply();
            return tri;
        }

        void DrawMarker(Vector3 world)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 vp = cam.WorldToViewportPoint(world);
            float dist = Vector3.Distance(kiwi.transform.position, world);
            Color gold = new Color(1f, 0.85f, 0.4f);
            bool onScreen = vp.z > 0f && vp.x > 0.04f && vp.x < 0.96f && vp.y > 0.06f && vp.y < 0.94f;
            if (onScreen)
            {
                if (!UIKit.WorldToGUI(cam, world, out Vector2 g)) return;
                // Aşağıyı gösteren üçgen (tezgâhın üstünde zıplar), altında mesafe
                float bob = Mathf.Sin(Time.unscaledTime * 3f) * 5f;
                var tri = Triangle();
                var old = GUI.color;
                GUI.color = new Color(0.12f, 0.08f, 0.04f, 0.9f);                                   // koyu kontur
                GUI.DrawTexture(new Rect(g.x - 19f, g.y + bob - 60f, 38f, 34f), tri);
                GUI.color = gold;
                GUI.DrawTexture(new Rect(g.x - 14f, g.y + bob - 56f, 28f, 25f), tri);
                GUI.color = old;
                UIKit.Print(new Rect(g.x - 60f, g.y + bob - 24f, 120f, 26f), Mathf.RoundToInt(dist) + " m", MarkerStyle(18), Color.white);
                return;
            }
            // Ekran dışında: kenarda yönü gösteren ok
            Vector3 local = cam.transform.InverseTransformPoint(world);
            Vector2 dir = new Vector2(local.x, local.y);
            if (local.z < 0f) dir = -dir;                         // arkada kaldıysa ters yön
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.down;
            dir.Normalize();
            var center = new Vector2(UIKit.RefW * 0.5f, UIKit.RefH * 0.5f);
            float hw = UIKit.RefW * 0.5f - 70f, hh = UIKit.RefH * 0.5f - 90f;
            float k = Mathf.Min(hw / Mathf.Max(0.001f, Mathf.Abs(dir.x)), hh / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
            Vector2 p = center + new Vector2(dir.x, -dir.y) * k;
            Vector2 sd = new Vector2(dir.x, -dir.y);
            Vector2 side = new Vector2(-sd.y, sd.x);
            Vector2 tip = p + sd * 16f;
            UIKit.Circle(p, 22f, new Color(0f, 0f, 0f, 0.55f));
            UIKit.Line(tip, p - sd * 8f + side * 12f, gold, 5f);
            UIKit.Line(tip, p - sd * 8f - side * 12f, gold, 5f);
            UIKit.Print(new Rect(p.x - 50f, p.y + 22f, 100f, 24f), Mathf.RoundToInt(dist) + " m", MarkerStyle(16), Color.white);
        }
    }
}
