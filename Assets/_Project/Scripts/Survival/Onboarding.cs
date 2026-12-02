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
    ///  - Hoş geldin kiwisi: kıyıya ilk çıkışta en yakın kiwi 👋❤️ ile yanına gelir; 1 odun + 2 kumaş yazısız, tek tek envantere düşer.
    /// Oyun sahnesinde (GameManager) kendiliğinden kurulur.
    /// </summary>
    public class Onboarding : MonoBehaviour
    {
        [Header("Malzeme hedefi (ilk kanat için)")]
        public int needWood = 3, needFabric = 2, needMetal = 0;
        [Tooltip("(Emir) Temel eğitim bittikten bu kadar sn sonra hediye kanat kopar (havadaysa; yerdeyse ilk kalkışta)")]
        public float freeFlightSeconds = 5f;

        GameManager game;
        KiwiController kiwi;
        GameHUD hud;
        float nextFind;
        bool welcomed;
        float groundTime;
        bool hasCraftsman, lockedForTalk;

        /// <summary>(Emir) Usta'nın hediye kanadı henüz verilmedi: tezgâhta tasarım ekranı açılmasın.</summary>
        public static bool GiftPending { get; private set; }
        /// <summary>(Emir) Hediye kanat takılıyken (kopana kadar) tezgâh açılmaz.</summary>
        public static bool BenchLocked { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { GiftPending = false; BenchLocked = false; }

        void OnEnable() { Moves.MovesTutorial.BasicsFinished += OnBasicsFinished; }
        void OnDisable() { Moves.MovesTutorial.BasicsFinished -= OnBasicsFinished; }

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
                hasCraftsman = FindAnyObjectByType<CraftsmanKiwi>() != null;
            }
            // (Emir) Hediye bekleniyor: tezgâhta E tasarım ekranını açmasın (Usta yoksa beklemeye gerek yok)
            GiftPending = !gifted && hasCraftsman && kiwi != null && kiwi.Design == null;
            BenchLocked = giftDesign != null && kiwi != null && kiwi.Design == giftDesign;
            // (Emirhan) hediye kanat hasardan kırılırsa tamir beklemez: hemen elimizden düşer
            if (BenchLocked && kiwi.WingsBroken && !dropping)
            {
                giftBroken = true;
                Moves.MovesTutorial.WaitForMainWing = true;
                if (breakRoutine != null) StopCoroutine(breakRoutine);
                breakRoutine = StartCoroutine(DropGift());
            }
            // (Emir) Takas/duraklatma sırasında Usta'nın konuşması beklesin, satırlar kaçmasın
            if (game != null && game.CurrentState != GameManager.State.Play && giftLine >= 0) giftLineStart += Time.deltaTime;
            if (game == null || kiwi == null || game.CurrentState != GameManager.State.Play) return;

            SplashCue();
            Welcome();
            CraftsmanGift();
            Milestones();
            UpdateTour();
            // (Emir) Usta'nın ilk konuşması bitene kadar kiwi durur, kalkamaz
            bool lockTalk = giftLine >= 0 && talk == GiftTalk;
            if (lockTalk != lockedForTalk) { kiwi.InputEnabled = !lockTalk; lockedForTalk = lockTalk; }
            // (Emir) ana kanat takıldı: eğitimin devamı ilk kalkışta başlar
            if (Moves.MovesTutorial.WaitForMainWing && kiwi.Design != null && kiwi.Design != giftDesign) Moves.MovesTutorial.WaitForMainWing = false;
            UpdateGoal();
        }

        // ------------------------------------------------------------ Usta Kiwi: hediye kanat + kısa anlatım
        static readonly (string text, string[] emote)[] GiftTalk =
        {
            ("Merhaba, kiwi!", new[] { "wave", "smile" }),
            ("Kanat. Hediye. Uç!", new[] { "wing", "sparkle", "wind" }),
        };

        // (Emir) Hediye kanat temel eğitimden sonra dağılır; Usta malzemelerin işini anlatır, oyuncu kendi kanadını yapar
        static readonly (string text, string[] emote)[] MaterialTalk =
        {
            ("Eyvah! Kanat kırık!", new[] { "exclaim", "wing", "sad" }),
            ("Odun! Metal! Kumaş!", new[] { "wood", "metal", "fabric" }),
        };

        const float GiftLineTime = 3.2f;
        // (Emir) Kısa satır kısa durur, uzun satır okunacak kadar
        float LineTime => giftLine >= 0 && giftLine < talk.Length ? Mathf.Max(GiftLineTime, talk[giftLine].text.Length * 0.06f) : GiftLineTime;
        static string[] HeadEmotes(string[] ids)
        {
            // kafadaki baloncukta malzeme ikonu yok: onların yerine ünlem
            var list = new System.Collections.Generic.List<string>();
            foreach (var id in ids) if (id != "wood" && id != "metal" && id != "fabric") list.Add(id);
            if (list.Count == 0) list.Add("exclaim");
            return list.ToArray();
        }
        bool gifted;
        int giftLine = -1; float giftLineStart;
        (string text, string[] emote)[] talk = GiftTalk;
        Wings.WingDesign giftDesign;
        bool giftBroken;
        CraftsmanKiwi giver;

        void CraftsmanGift()
        {
            if (giftLine >= 0)
            {
                bool skip = talk != GiftTalk && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)); // (Emir) ilk konuşma geçilemez
                if (skip || Time.time - giftLineStart > LineTime) NextGiftLine();
                return;
            }
            if (gifted || kiwi.Design != null || kiwi.CurrentMode != KiwiController.Mode.Ground) return;
            // (Emir) Tezgâhta / Usta'nın yanında bir kez E: kanat hemen takılır, tasarım paneli açılmaz
            if (!Input.GetKeyDown(KeyCode.E)) return;
            var bench = Workbench.Nearest(kiwi.transform.position);
            CraftsmanKiwi best = null; float bd = float.MaxValue;
            foreach (var c in FindObjectsByType<CraftsmanKiwi>())
            {
                float d = (c.transform.position - kiwi.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            if (best == null || (bench == null && bd > 4.8f * 4.8f)) return;
            gifted = true;
            giver = best;
            giftLine = -1;
            NextGiftLine();
        }

        void NextGiftLine()
        {
            giftLine++;
            giftLineStart = Time.time;
            if (giftLine >= talk.Length) { giftLine = -1; return; }
            var line = talk[giftLine];
            if (giver != null)
            {
                EmoteSystem.Instance?.ShowFor(giver.transform, 1.25f, LineTime - 0.4f, HeadEmotes(line.emote));
                Audio.FlightAudio.Talk(giver.transform.position, 0.8f, 0.1f);
            }
            if (talk == GiftTalk && giftLine == 0 && kiwi.Design == null)
            {
                // Hediye kanat: ücretsiz, dengeli şablon (boya/yazı ekranına girmeden)
                giftDesign = Wings.WingDesign.Default();
                kiwi.EquipWings(giftDesign);
                hud?.FloatText(kiwi.transform.position + Vector3.up * 0.4f, "İlk kanat — Usta'dan hediye!", true);
                EmoteSystem.Instance?.ShowFor(kiwi.transform, 1.15f, 3f, "laugh", "heart");
            }
        }

        // ------------------------------------------------------------ (Emir) temel uçuş eğitimi bitti: hediye kanat dağılır
        void OnBasicsFinished()
        {
            if (giftBroken || kiwi == null || giftDesign == null || kiwi.Design != giftDesign) return;
            giftBroken = true;
            Moves.MovesTutorial.WaitForMainWing = true; // eğitimin devamı ana kanat yapılınca
            breakRoutine = StartCoroutine(BreakGift());
        }

        Coroutine breakRoutine;
        bool dropping;

        System.Collections.IEnumerator BreakGift()
        {
            // Önce serbest uçuş: oyuncu uçma hissini tatsın, kanat havadayken kopsun
            hud?.ShowMessage("Harika! Biraz daha uç, kanadın tadını çıkar...", 4f);
            float air = 0f;
            while (kiwi != null && kiwi.Design == giftDesign && (air < freeFlightSeconds || kiwi.CurrentMode != KiwiController.Mode.Air))
            {
                if (game != null && game.CurrentState == GameManager.State.Play) air += Time.deltaTime;
                yield return null;
            }
            if (kiwi == null || kiwi.Design != giftDesign) yield break; // bu arada kendi kanadını yaptıysa dokunma
            yield return DropGift();
        }

        /// <summary>Hediye kanat parçalanıp düşer, Usta malzeme konuşmasına başlar, sonra malzeme turu.</summary>
        System.Collections.IEnumerator DropGift()
        {
            if (dropping || kiwi == null || kiwi.Design != giftDesign) yield break;
            dropping = true;
            Vector3 p = kiwi.transform.position;
            for (int i = 0; i < 5; i++)
                Moves.MovesFx.Fragments(p + Random.insideUnitSphere * 0.5f, Random.onUnitSphere + Vector3.up, new Color(0.9f, 0.9f, 0.9f, 0.95f), 0.07f);
            Audio.FlightAudio.WingBreak();
            if (game != null && game.cameraRig != null) game.cameraRig.Shake(0.4f);
            // kırık kanat parçaları kollardan aşağı dökülür
            for (int i = 0; i < 6; i++)
            {
                Vector3 side = kiwi.transform.right * (i % 2 == 0 ? 0.45f : -0.45f);
                Moves.MovesFx.Fragments(p + side + Random.insideUnitSphere * 0.2f, Vector3.down + side + Random.insideUnitSphere * 0.4f, new Color(0.85f, 0.85f, 0.85f, 0.95f), 0.09f);
            }
            kiwi.EquipWings(null);
            hud?.ShowMessage("Hediye kanat elinden düştü!", 3f);   // "[R] son tezgâha dön" yerine
            hud?.ShowBanner("HEDİYE KANAT DAĞILDI!", "Kendi kanadını yapma zamanı");
            EmoteSystem.Instance?.ShowFor(kiwi.transform, 1.15f, 3f, "sad", "wing");
            celebratedWings = false; // yeni kanat takılınca yine kutlansın

            // (Emir) Düşmeye başlar başlamaz: Usta'nın eski konuşması (sürüyorsa) kesilir, "Eyvah..." hemen başlar
            giver = null; float bd = float.MaxValue;
            foreach (var c in FindObjectsByType<CraftsmanKiwi>())
            {
                float d = (c.transform.position - kiwi.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; giver = c; }
            }
            talk = MaterialTalk;
            giftLine = -1;
            NextGiftLine();

            // Konuşma bitince yakındaki birer ağaç, hurda ve saz işaretlenir: oyuncu onları toplar
            // (yere/suya inmeden işaretleme yapma: en yakın kaynaklar indiği yere göre seçilsin)
            while (giftLine >= 0 || kiwi.CurrentMode == KiwiController.Mode.Air || kiwi.CurrentMode == KiwiController.Mode.Scripted) yield return null;
            StartTour();
        }

        // ------------------------------------------------------------ (Emir) malzeme turu: birer odun, metal, kumaş
        static readonly Harvestable.Kind[] TourKinds = { Harvestable.Kind.Tree, Harvestable.Kind.Scrap, Harvestable.Kind.Reed };
        static readonly string[] TourNames = { "ODUN", "METAL", "KUMAŞ" };
        readonly Harvestable[] tourTarget = new Harvestable[3];
        readonly int[] tourBase = new int[3];
        readonly bool[] tourDone = new bool[3];
        bool tourActive;

        bool TourComplete => tourDone[0] && tourDone[1] && tourDone[2];

        void StartTour()
        {
            var inv = Inventory.Instance;
            for (int k = 0; k < 3; k++)
            {
                tourDone[k] = false;
                tourBase[k] = inv != null ? inv.Get(KindResource(k)) : 0;
                tourTarget[k] = NearestOf(TourKinds[k]);
                if (tourTarget[k] == null) tourDone[k] = true; // sahnede yoksa bekletme
            }
            tourActive = !TourComplete;
        }

        static Resource KindResource(int k) => k == 0 ? Resource.Wood : k == 1 ? Resource.Metal : Resource.Fabric;

        Harvestable NearestOf(Harvestable.Kind kind)
        {
            Harvestable best = null; float bd = float.MaxValue;
            Vector3 p = kiwi.transform.position;
            foreach (var it in Interactable.All)
            {
                if (!(it is Harvestable h) || h.kind != kind || !h.Available) continue;
                Vector3 d = h.Point - p;
                float score = new Vector2(d.x, d.z).sqrMagnitude + d.y * d.y * 16f; // aynı kattakini tercih et
                if (score < bd) { bd = score; best = h; }
            }
            return best;
        }

        void UpdateTour()
        {
            if (!tourActive) return;
            var inv = Inventory.Instance;
            for (int k = 0; k < 3; k++)
            {
                if (tourDone[k]) continue;
                int have = inv != null ? inv.Get(KindResource(k)) : 0;
                if (have > tourBase[k])
                {
                    tourDone[k] = true;
                    stageChangedAt = Time.unscaledTime; // satır yeşil tikle zıplasın
                    continue;
                }
                // Başkası topladı / kayboldu: en yakın yenisini göster
                if (tourTarget[k] == null || !tourTarget[k].Available) tourTarget[k] = NearestOf(TourKinds[k]);
                if (tourTarget[k] == null) tourDone[k] = true;
            }
            if (TourComplete)
            {
                tourActive = false;
                hud?.ShowBanner("MALZEMELER TAMAM!", "Tezgâha dön: bu sefer kanadını sen tasarla");
            }
        }

        void DrawGiftTalk()
        {
            if (giftLine < 0 || giftLine >= talk.Length) return;
            float age = Time.time - giftLineStart;
            float a = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01((LineTime - age) / 0.25f + (giftLine < talk.Length - 1 ? 1f : 0f));
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            var r = new Rect(UIKit.RefW * 0.5f - 520f, UIKit.RefH - 206f, 1040f, 172f);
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
            string full = talk[giftLine].text;
            int n = Mathf.Clamp(Mathf.FloorToInt(age * 55f), 0, full.Length);
            UIKit.Print(new Rect(r.x + 112f, r.y + 96f, r.width - 140f, 66f), full.Substring(0, n), stTalk, Color.white, false);
            // ilerleme noktaları + ipucu
            for (int i = 0; i < talk.Length; i++)
                UIKit.Circle(new Vector2(r.xMax - 150f + i * 14f, r.yMax - 16f), 4f, i <= giftLine ? Color.white : new Color(1f, 1f, 1f, 0.25f));
            if (talk != GiftTalk) UIKit.Print(new Rect(r.xMax - 330f, r.yMax - 28f, 160f, 24f), "Enter: geç", stTalkHint, new Color(1f, 1f, 1f, 0.5f), false);
            // (Emir) satırla ilgili emojiler kutunun içinde: ismin altında, sözün üstünde
            EmojiStrip.Draw(new Rect(r.x + 112f, r.y + 44f, Mathf.Min(r.width - 300f, talk[giftLine].emote.Length * 110f), 48f), talk[giftLine].emote, 42f, age);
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
            // Yazı/duyuru yok: malzemeler envantere tek tek "tık tık tık" düşer (HUD ikonu her birinde zıplar)
            yield return new WaitForSeconds(0.5f);
            var inv = Inventory.Instance;
            if (inv == null) yield break;
            foreach (var r in new[] { Resource.Wood, Resource.Fabric, Resource.Fabric })
            {
                inv.Add(r, 1);
                Audio.FlightAudio.UiClick();
                yield return new WaitForSeconds(0.22f);
            }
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
            { s = 1; t = "Usta Kiwi'ye git — ilk kanadın hediye!"; tgt = NearestBench(); sb = "tezgâhta E"; }
            else if (giftLine >= 0)
            { s = 2; t = "Usta Kiwi'yi dinle"; sb = talk == GiftTalk ? null : "Enter: geç"; }
            else if (!hasWings && tourActive)
            {
                // (Emir) İşaretli kaynaklar: hangisi toplandı
                s = 1; t = "İşaretli malzemeleri topla";
                sb = "";
                for (int k = 0; k < 3; k++) sb += (k > 0 ? "   ·   " : "") + TourNames[k] + (tourDone[k] ? " (tamam)" : "");
                sb += "   —   sol tık: gagala";
            }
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
                else { s = 2; t = giftBroken ? "Tezgâha git — kendi kanadını tasarla" : "Tezgâha git — Usta Kiwi kanat yapar"; tgt = NearestBench(); sb = "E: kanat tasarla"; }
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
            // arka plan yok: yazılar koyu kenarlı, her zeminde okunur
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
                UIKit.Ring(c, 12.5f + pulse * 2f, new Color(0f, 0f, 0f, 0.6f), 6f);
                UIKit.Ring(c, 11f + pulse * 2f, new Color(1f, 0.85f, 0.4f, 0.9f), 3f);
                UIKit.Circle(c, 4f, new Color(1f, 0.85f, 0.4f));
            }
            OutlinedText(new Rect(r.x + 48f, r.y + 6f, tw + 20f, 30f), text, main, done ? new Color(0.7f, 1f, 0.7f) : Color.white);
            if (sub != null) OutlinedText(new Rect(r.x + 48f, r.y + 36f, tw + 20f, 24f), sub, small, new Color(1f, 1f, 1f, 0.85f));

            if (target != null) DrawMarker(target.transform.position + Vector3.up * 2.6f);
            // (Emir) malzeme turu: toplanmamış her kaynağın üstünde adı ve mesafesi
            if (tourActive && giftLine < 0)
                for (int k = 0; k < 3; k++)
                    if (!tourDone[k] && tourTarget[k] != null)
                        DrawMarker(tourTarget[k].Point + Vector3.up * (k == 0 ? 3.2f : 1.4f), TourNames[k], TourColors[k]);
            DrawGiftTalk();
        }

        static void OutlinedText(Rect r, string s, GUIStyle st, Color c)
        {
            var o = new Color(0f, 0f, 0f, 0.85f * c.a);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 0.25f;
                UIKit.Print(new Rect(r.x + Mathf.Cos(a) * 2f, r.y + Mathf.Sin(a) * 2f, r.width, r.height), s, st, o, false);
            }
            UIKit.Print(r, s, st, c, false);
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

        static readonly Color[] TourColors = { new Color(1f, 0.62f, 0.3f), new Color(0.6f, 0.85f, 1f), new Color(0.6f, 1f, 0.6f) };

        void DrawMarker(Vector3 world, string label = null, Color? tint = null)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 vp = cam.WorldToViewportPoint(world);
            float dist = Vector3.Distance(kiwi.transform.position, world);
            Color gold = tint ?? new Color(1f, 0.85f, 0.4f);
            string dText = (label != null ? label + "  " : "") + Mathf.RoundToInt(dist) + " m";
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
                UIKit.Print(new Rect(g.x - 110f, g.y + bob - 24f, 220f, 26f), dText, MarkerStyle(18), Color.white);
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
            UIKit.Print(new Rect(p.x - 100f, p.y + 22f, 200f, 24f), dText, MarkerStyle(16), Color.white);
        }
    }
}
