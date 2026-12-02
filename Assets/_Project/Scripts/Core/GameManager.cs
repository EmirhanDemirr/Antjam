using System.Collections;
using System.Linq;
using Antjam.Flight;
using Antjam.Level;
using Antjam.UI;
using Antjam.Wings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Core
{
    /// <summary>Oyun akışı: giriş (göle düşüş) → keşif / tasarım / uçuş → final sinematiği.</summary>
    public class GameManager : MonoBehaviour
    {
        public enum State { Intro, Play, Designing, Paused, Ending, Trading }

        [Header("Referanslar")]
        public KiwiController kiwi;
        public CameraRig cameraRig;
        public WingDesignerUI designer;
        public GameHUD hud;
        public Workbench startBench;
        [Tooltip("Final sahnesindeki 'PLAYER 1' kiwisi (sadece görsel)")]
        public GameObject player1VisualPrefab;
        public Material wingMaterial;

        [Header("Ayarlar")]
        [Tooltip("Menüdeki dalıştan devam: kiwi bu yükseklikten hızla göle düşer")]
        public float introFallHeight = 60f;
        public float introFallSpeed = 22f;
        [Tooltip("(Emir) Girişte göle iniş noktası: göl yarıçapının bu aralığında rastgele. 0-0 = tam orta (eski davranış)")]
        public Vector2 introLandingSpread = new Vector2(0.2f, 0.55f);
        public float exitHeight = 214f;
        public string menuScene = "MainMenu";

        public State CurrentState { get; private set; }
        public Workbench Checkpoint { get; private set; }
        public float PlayTime { get; private set; }

        WingDesign lastDesign;
        bool shownFlightHelp, leftWater;
        bool skipIntro;

        void Start()
        {
            Time.timeScale = 1f;
            StylePostFX.Install();
            Level.LowPolyProps.ReplaceLegacyProps(); // sahnedeki eski küre-ağaçlar → çam, Ledge altı → köşeli kaya
            Checkpoint = startBench != null ? startBench : Workbench.All.OrderBy(w => w.order).FirstOrDefault();
            kiwi.HardImpact += s => { cameraRig.Shake(Mathf.Clamp(s * 0.02f, 0.1f, 0.5f)); };
            kiwi.WingsBrokeEvent += () => hud.ShowMessage("Kanatların kırıldı!  [R] son tezgâha dön", 5f);
            kiwi.Splashed += () => cameraRig.Shake(0.3f);

            // Kiwi çukuru: diğer kiwiler + tepeden düşenler
            var colony = KiwiColony.Create(player1VisualPrefab, FindAnyObjectByType<PitGenerator>());
            colony.FirstMeet += () => hud.ShowEmojiLine(new[] { ("gitmem", "go"), ("gerek", "exclaim"), ("yukarı", "up"), ("kanatla", "wing") }, 3f);
            colony.Landed += (at, water, count, isPlayer) =>
            {
                if (isPlayer)
                {
                    hud.ShowToast($"Çukura yeni biri düştü: SEN · Çukurdaki kiwi: {count}", 3.5f);
                    return;
                }
                // Dalga oyuncuya ulaşınca kamera hafifçe sarsılır; tüm çukur yeni geleni duyar
                float dist = Vector3.Distance(at, kiwi.transform.position);
                StartCoroutine(ShakeLater(dist / RippleEffect.WaveSpeed, Mathf.Lerp(0.22f, 0.05f, Mathf.InverseLerp(5f, 80f, dist))));
                hud.ShowToast($"Yeni bir kiwi düştü · Çukurdaki kiwi: {count}", 3f);
            };

            // Oyuncunun kendi düşüşü de dalga yaratır ve tüm kiwiler duyar
            kiwi.Splashed += () =>
            {
                Vector3 p = kiwi.transform.position;
                colony.OnLanded(null, new Vector3(p.x, Lake.SurfaceY, p.z), true);
            };
            kiwi.HardImpact += speed =>
            {
                if (speed > 12f && kiwi.CurrentMode != KiwiController.Mode.Water)
                    colony.OnLanded(null, kiwi.transform.position + Vector3.down * 0.36f, false);
            };

            SetupSurvival(colony);
            StartCoroutine(Intro());
        }

        // ------------------------------------------------------------ Hayatta kalma
        Survival.Inventory inventory;
        Survival.TradeUI tradeUI;
        Survival.Interactable holdTarget;
        float holdTime;
        bool shownGatherHelp;

        void SetupSurvival(KiwiColony colony)
        {
            inventory = GetComponent<Survival.Inventory>();
            if (inventory == null) inventory = gameObject.AddComponent<Survival.Inventory>();
            tradeUI = GetComponent<Survival.TradeUI>();
            if (tradeUI == null) tradeUI = gameObject.AddComponent<Survival.TradeUI>();

            var pit = FindAnyObjectByType<PitGenerator>();
            var resources = Survival.ResourceField.Create(pit);

            // Her tezgâhta bir Usta Kiwi
            foreach (var wb in Workbench.All)
                if (wb.GetComponentInChildren<Survival.CraftsmanKiwi>() == null && player1VisualPrefab != null)
                    Survival.CraftsmanKiwi.Spawn(player1VisualPrefab, wb);

            colony.wingMaterial = wingMaterial;
            colony.AirBonk += at => { hud.FloatText(at, "BONK!", true); };
            colony.MinuteArrival += n => hud.ShowToast("Dakika başı: yukarıdan yeni bir kiwi geliyor!", 3f);

            kiwi.Bonked += (at, speed) =>
            {
                hud.FloatText(at, "BONK!", true);
                cameraRig.Shake(Mathf.Clamp(speed * 0.03f, 0.15f, 0.5f));
            };

            Survival.RandomEvents.Create(colony, resources, (title, sub) => hud.ShowBanner(title, sub));
        }

        /// <summary>Kaynak toplandı (Harvestable çağırır)</summary>
        public void OnHarvested(Survival.Harvestable h, int amount)
        {
            hud.FloatText(h.Point + Vector3.up * 0.5f, $"+{amount} {Survival.Inventory.Name(h.ResourceType)}");
        }

        public void OpenTrade(Survival.KiwiTrader trader)
        {
            CurrentState = State.Trading;
            kiwi.SetFrozen(true);
            tradeUI.Open(trader, () =>
            {
                uiClosedFrame = Time.frameCount; // (Emir) Esc ile kapanınca menü açılmasın
                kiwi.SetFrozen(false);
                CurrentState = State.Play;
            });
        }

        /// <summary>Yerdeyken en yakın etkileşimi (ağaç, hurda, saz, takas) yönetir. Tezgâh ayrıca ele alınır.</summary>
        void UpdateInteraction()
        {
            hud.HoldProgress = 0f;
            if (kiwi.CurrentMode != KiwiController.Mode.Ground && kiwi.CurrentMode != KiwiController.Mode.Water) { holdTarget = null; return; }

            var target = Survival.Interactable.Nearest(kiwi.transform.position);
            if (target != holdTarget) { holdTarget = target; holdTime = 0f; }
            if (target == null) return;

            hud.Prompt = target.Prompt;
            if (target.HoldTime <= 0f)
            {
                if (Input.GetKeyDown(KeyCode.E)) target.Interact(this);
                return;
            }
            if (Input.GetKey(KeyCode.E))
            {
                // Kiwi işe yönelir
                Vector3 to = target.Point - kiwi.transform.position;
                if (to.sqrMagnitude > 0.01f) kiwi.SetYaw(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                holdTime += Time.deltaTime;
                float p = Mathf.Clamp01(holdTime / target.HoldTime);
                target.OnHold(p);
                hud.HoldProgress = p;
                if (p >= 1f) { target.Interact(this); holdTime = 0f; }
            }
            else holdTime = 0f;
        }

        IEnumerator ShakeLater(float delay, float amount)
        {
            yield return new WaitForSeconds(delay);
            if (CurrentState == State.Play) cameraRig.Shake(amount);
        }

        // ------------------------------------------------------------ Intro
        IEnumerator Intro()
        {
            CurrentState = State.Intro;
            kiwi.EquipWings(null);
            Vector3 lake = Lake.Instance != null ? Lake.Instance.transform.position : Vector3.zero;
            // (Emir) Her oyunda gölün farklı bir yerine düş: hep tam ortadan başlamasın
            {
                float lakeR = Lake.Instance != null ? Lake.Instance.radius : 20f;
                float lo = Mathf.Clamp01(Mathf.Min(introLandingSpread.x, introLandingSpread.y)), hi = Mathf.Clamp01(Mathf.Max(introLandingSpread.x, introLandingSpread.y));
                float r = lakeR * Random.Range(lo, hi), a = Random.Range(0f, Mathf.PI * 2f);
                lake += new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            // Menüdeki dalışın devamı: siyahtan açıl, kamera arkadan-üstten takip, kiwi başaşağı hızla göle
            hud.SetFade(1f);
            StartCoroutine(hud.FadeTo(0f, 0.35f));
            const float introYaw = 35f;
            kiwi.Teleport(lake + Vector3.up * introFallHeight, introYaw); // girdabın gözünden göle (iniş noktası yukarıda rastgele seçildi)
            kiwi.SetScripted(true);
            Vector3 flatFwd = Quaternion.Euler(0, introYaw, 0) * Vector3.forward;
            kiwi.Body.linearVelocity = Vector3.down * introFallSpeed;
            kiwi.SetScriptedRotation(Quaternion.LookRotation(Vector3.down, flatFwd));
            cameraRig.SetMode(CameraRig.Mode.Intro);

            hud.ShowSubtitle("Girdap kanatlarımı paramparça etti...", 2.2f);
            float t = 0f;
            while (!Lake.IsInWater(kiwi.transform.position))
            {
                t += Time.deltaTime;
                // Başaşağı dalış, rüzgârda çırpınma
                kiwi.SetScriptedRotation(Quaternion.LookRotation(Vector3.down, flatFwd) * Quaternion.Euler(Mathf.Sin(t * 7f) * 12f, Mathf.Sin(t * 5f) * 10f, t * 160f));
                if (skipIntro)
                {
                    skipIntro = false;
                    kiwi.Teleport(lake + Vector3.up * 2f + Vector3.right * 3f, 0f);
                    kiwi.SetScripted(true);
                    kiwi.Body.linearVelocity = Vector3.down * 8f;
                }
                yield return null;
            }

            kiwi.SetScripted(false);
            cameraRig.SetMode(CameraRig.Mode.Follow);
            CurrentState = State.Play;
            hud.ShowSubtitle("...ve beni çukurun dibine savurdu. Brr. En azından suya düştüm.", 3.5f);
            hud.ShowMessage("Kıyıya yüz  —  W/A/S/D", 6f);
        }

        // ------------------------------------------------------------ Döngü
        void Update()
        {
            // Oynarken imleç kilitli (fare kamerayı çevirir); tezgâh, pause ve sinematiklerde serbest
            // Işık paneli (F6) açıkken imleç serbest: kaydırıcılar kullanılabilsin
            bool wantLock = CurrentState == State.Play && !LightTuner.IsOpen;
            if (wantLock != (Cursor.lockState == CursorLockMode.Locked))
            {
                Cursor.lockState = wantLock ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !wantLock;
            }

            switch (CurrentState)
            {
                case State.Intro:
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) skipIntro = true;
                    break;
                case State.Play: PlayUpdate(); break;
                case State.Paused:
                    // Ayarlar açıksa Esc önce ayarları kapatır (SettingsMenu kendi kapatır)
                    if (Input.GetKeyDown(KeyCode.Escape) && !SettingsMenu.IsOpen) Resume();
                    break;
            }
        }

        void PlayUpdate()
        {
            PlayTime += Time.deltaTime;
            hud.Prompt = null;

            // (Emir) Tezgâh/takas Esc ile kapandıysa aynı karede menü açılmasın
            if (Input.GetKeyDown(KeyCode.Escape) && Time.frameCount != uiClosedFrame) { Pause(); return; }

            // Checkpoint: hub platformuna herhangi bir şekilde değmek yeter (konmasa, çarpıp düşse bile).
            // İlerleme yüksekliğe göre: sadece mevcut checkpoint'ten yukarıdaki hub sayılır.
            var reached = Workbench.CheckpointAt(kiwi.transform.position);
            if (reached != null && reached != Checkpoint
                && (Checkpoint == null || reached.transform.position.y > Checkpoint.transform.position.y + 1f))
            {
                Checkpoint = reached;
                if (reached != startBench) hud.ShowMessage("Yeni tezgâh bulundu — checkpoint kaydedildi", 3.5f);
            }

            var near = Workbench.Nearest(kiwi.transform.position);
            if (near != null && kiwi.CurrentMode == KiwiController.Mode.Ground)
            {
                hud.HoldProgress = 0f;
                // (Emir) İlk kanat Usta'nın hediyesi: o gelmeden tasarım ekranı (boya/yazı) açılmasın
                if (Survival.Onboarding.GiftPending) hud.Prompt = "[E]  Usta Kiwi'den ilk kanadını al";
                // (Emir) Hediye kanat kopana kadar tezgâh kapalı: önce uçmayı öğren
                else if (Survival.Onboarding.BenchLocked) { if (Input.GetKeyDown(KeyCode.E)) hud.ShowToast("Usta: Önce hediye kanatla uç!", 2.5f); }
                else
                {
                    hud.Prompt = kiwi.Design == null ? "[E]  Usta Kiwi ile kanat yap" : "[E]  Kanadı yeniden yap / onar";
                    if (Input.GetKeyDown(KeyCode.E)) OpenDesigner(near);
                }
            }
            else UpdateInteraction();

            if (!leftWater && kiwi.CurrentMode == KiwiController.Mode.Ground)
            {
                leftWater = true;
                if (kiwi.Design == null) hud.ShowMessage("Kanat için malzeme lazım: ağaç kes, hurda topla, sazdan lif çek.\nSonra tezgâhtaki Usta Kiwi'ye git.", 7f);
            }
            if (!shownGatherHelp && holdTarget != null)
            {
                shownGatherHelp = true;
                hud.ShowMessage("Diğer kiwilerle de takas yapabilirsin — yanlarına gidip E'ye bas.", 5f);
            }

            if (Input.GetKeyDown(KeyCode.R) && Checkpoint != null) Respawn();

            if (!shownFlightHelp && kiwi.HasWings && kiwi.CurrentMode == KiwiController.Mode.Air)
            {
                shownFlightHelp = true;
                hud.ShowMessage("S burun yukarı · W burun aşağı · A/D yatış · Space çırp\nShift: kanatları kapat, hızlan · bırak: fırla — beyaz akımlarda daire çizerek yüksel!", 9f);
            }

            if (kiwi.transform.position.y > exitHeight) StartCoroutine(Ending());
        }

        // ------------------------------------------------------------ Tasarım
        void OpenDesigner(Workbench bench)
        {
            var usta = bench != null ? bench.GetComponentInChildren<Survival.CraftsmanKiwi>() : null;
            if (usta != null) usta.SayGreeting();
            CurrentState = State.Designing;
            kiwi.SetFrozen(true);
            cameraRig.SetMode(CameraRig.Mode.Designer);
            designer.bodyMass = kiwi.bodyMass;
            designer.Open(lastDesign ?? kiwi.Design, OnEquip, OnCancelDesign, d => kiwi.PreviewWings(d));
        }

        void OnEquip(WingDesign d)
        {
            lastDesign = d;
            kiwi.SetFrozen(false);
            kiwi.EquipWings(d);
            cameraRig.SetMode(CameraRig.Mode.Follow);
            CurrentState = State.Play;
            hud.ShowMessage("Kanatlar takıldı!  Shift ile koş, hızlanınca Space ile havalan", 6f);
        }

        int uiClosedFrame = -1;

        void OnCancelDesign()
        {
            uiClosedFrame = Time.frameCount;
            kiwi.SetFrozen(false);
            if (kiwi.Design != null && (kiwi.WingsBroken || kiwi.WingHP < kiwi.Stats.maxHP - 0.5f))
            {
                // Onarım bedava değil: 1 odun + 1 kumaş
                if (inventory != null && inventory.TrySpend(1, 0, 1))
                {
                    kiwi.RepairWings();
                    hud.ShowMessage("Usta kanadını onardı  (-1 Odun, -1 Kumaş)", 3.5f);
                }
                else
                {
                    kiwi.RefreshWingVisual();
                    hud.ShowMessage("Onarım için 1 odun + 1 kumaş lazım", 3.5f);
                }
            }
            else if (kiwi.Design != null) kiwi.RefreshWingVisual();
            else kiwi.PreviewWings(null);
            cameraRig.SetMode(CameraRig.Mode.Follow);
            CurrentState = State.Play;
        }

        public void Respawn()
        {
            if (Checkpoint == null) return;
            kiwi.Teleport(Checkpoint.SpawnPosition, Checkpoint.SpawnYaw); // onarım tezgâhta, malzemeyle
            cameraRig.SetMode(CameraRig.Mode.Follow);
            hud.ShowMessage("Son tezgâha döndün", 2.5f);
        }

        // ------------------------------------------------------------ Pause
        public void Pause() { CurrentState = State.Paused; Time.timeScale = 0f; hud.ShowPause = true; }
        public void Resume() { if (SettingsMenu.IsOpen) SettingsMenu.Close(); CurrentState = State.Play; Time.timeScale = 1f; hud.ShowPause = false; }
        public void BackToMenu()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(menuScene);
        }

        // ------------------------------------------------------------ Final
        IEnumerator Ending()
        {
            CurrentState = State.Ending;
            hud.Prompt = null;
            kiwi.InputEnabled = false;
            kiwi.SetScripted(true);
            var rb = kiwi.Body;
            rb.useGravity = false;
            Vector3 fwd = Vector3.ProjectOnPlane(kiwi.transform.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            rb.linearVelocity = fwd * 3f + Vector3.up * 1f;
            kiwi.SetScriptedRotation(Quaternion.LookRotation(fwd));
            cameraRig.SetMode(CameraRig.Mode.Ending);
            hud.ShowSubtitle("Başardım... ÖZGÜRÜM!", 2.5f);
            yield return new WaitForSeconds(2f);

            // PLAYER 1 belirir
            Vector3 spawn = kiwi.transform.position + fwd * 45f + Vector3.up * 4f;
            GameObject p1 = player1VisualPrefab != null ? Instantiate(player1VisualPrefab, spawn, Quaternion.identity) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            p1.transform.position = spawn;
            SetupPlayer1(p1);
            hud.TrackLabel(p1.transform, "PLAYER 1");
            hud.ShowSubtitle("...hm?", 1.5f);

            const float p1Speed = 30f;
            while (Vector3.Distance(p1.transform.position, kiwi.transform.position) > 0.9f)
            {
                Vector3 to = kiwi.transform.position - p1.transform.position;
                p1.transform.rotation = Quaternion.LookRotation(to);
                p1.transform.position += to.normalized * Mathf.Min(p1Speed * Time.deltaTime, to.magnitude);
                yield return null;
            }

            // Çarpışma
            Vector3 hitDir = (kiwi.transform.position - p1.transform.position).normalized;
            rb.useGravity = true;
            rb.linearVelocity = hitDir * 16f + Vector3.down * 6f;
            cameraRig.Shake(0.8f);
            hud.Flash();
            hud.ShowSubtitle("AAAAaaaa...!", 2f);
            float t = 0f;
            Vector3 p1Dir = p1.transform.forward;
            while (t < 2.6f)
            {
                t += Time.deltaTime;
                kiwi.SetScriptedRotation(Quaternion.Euler(t * 500f, t * 220f, t * 330f));
                p1.transform.position += p1Dir * p1Speed * Time.deltaTime;
                yield return null;
            }
            Destroy(p1);
            hud.TrackLabel(null, null);

            yield return hud.FadeTo(1f, 1.2f);
            hud.BigText = "YOU ESCAPED THE VORTEX.";
            yield return new WaitForSeconds(1.8f);
            hud.BigSubText = "...bir süreliğine.\n\nSüre: " + FormatTime(PlayTime) + "\n\nDevam etmek için bir tuşa bas";
            yield return new WaitForSeconds(0.5f);
            while (!Input.anyKeyDown) yield return null;
            BackToMenu();
        }

        void SetupPlayer1(GameObject p1)
        {
            // Bilerek bizim kiwimizle birebir aynı: tek fark üstündeki PLAYER 1 etiketi
            foreach (var c in p1.GetComponentsInChildren<Collider>()) c.enabled = false;
            var look = KiwiLook.Apply(p1.transform);
            if (look != null) look.flying = 1f;

            var rig = p1.AddComponent<WingRig>();
            rig.rightPivot = FindDeep(p1.transform, "WingPivot_R");
            rig.leftPivot = FindDeep(p1.transform, "WingPivot_L");
            rig.wingMaterial = wingMaterial;
            if (rig.rightPivot != null && rig.leftPivot != null) rig.Build(WingDesign.Armored());
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        public static string FormatTime(float s) => $"{(int)(s / 60)}:{(int)(s % 60):00}";
    }
}
