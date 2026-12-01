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
        public enum State { Intro, Play, Designing, Paused, Ending }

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
        public float introDropHeight = 95f;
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
            Checkpoint = startBench != null ? startBench : Workbench.All.OrderBy(w => w.order).FirstOrDefault();
            kiwi.HardImpact += s => { cameraRig.Shake(Mathf.Clamp(s * 0.02f, 0.1f, 0.5f)); };
            kiwi.WingsBrokeEvent += () => hud.ShowMessage("Kanatların kırıldı!  [R] son tezgâha dön", 5f);
            kiwi.Splashed += () => cameraRig.Shake(0.3f);
            StartCoroutine(Intro());
        }

        // ------------------------------------------------------------ Intro
        IEnumerator Intro()
        {
            CurrentState = State.Intro;
            kiwi.EquipWings(null);
            Vector3 lake = Lake.Instance != null ? Lake.Instance.transform.position : Vector3.zero;
            kiwi.Teleport(lake + Vector3.up * introDropHeight + Vector3.right * 3f, 0f);
            kiwi.SetScripted(true);
            kiwi.Body.linearVelocity = Vector3.down * 6f;
            cameraRig.SetMode(CameraRig.Mode.Intro);

            hud.ShowSubtitle("Girdap kanatlarımı paramparça etti...", 3.5f);
            float t = 0f;
            bool second = false;
            while (!Lake.IsInWater(kiwi.transform.position))
            {
                t += Time.deltaTime;
                if (!second && t > 3.6f) { hud.ShowSubtitle("...ve beni çukurun en dibine savurdu.", 3.5f); second = true; }
                kiwi.SetScriptedRotation(Quaternion.Euler(t * 200f, t * 90f, t * 130f));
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
            hud.ShowSubtitle("Brr. En azından suya düştüm.", 3f);
            hud.ShowMessage("Kıyıya yüz  —  W/A/S/D", 6f);
        }

        // ------------------------------------------------------------ Döngü
        void Update()
        {
            // Oynarken imleç kilitli (fare kamerayı çevirir); tezgâh, pause ve sinematiklerde serbest
            bool wantLock = CurrentState == State.Play;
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

            if (Input.GetKeyDown(KeyCode.Escape)) { Pause(); return; }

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
            if (near != null)
            {
                if (kiwi.CurrentMode == KiwiController.Mode.Ground)
                {
                    hud.Prompt = kiwi.Design == null ? "[E]  Kanat tasarla" : "[E]  Kanadı yeniden tasarla / onar";
                    if (Input.GetKeyDown(KeyCode.E)) OpenDesigner();
                }
            }

            if (!leftWater && kiwi.CurrentMode == KiwiController.Mode.Ground)
            {
                leftWater = true;
                if (kiwi.Design == null) hud.ShowMessage("Eski çalışma tezgâhını bul", 5f);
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
        void OpenDesigner()
        {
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
            hud.ShowMessage("Kanatlar takıldı!  Space ile zıpla ve havalan", 5f);
        }

        void OnCancelDesign()
        {
            kiwi.SetFrozen(false);
            if (kiwi.Design != null) kiwi.RepairWings(); else kiwi.PreviewWings(null);
            cameraRig.SetMode(CameraRig.Mode.Follow);
            CurrentState = State.Play;
        }

        public void Respawn()
        {
            if (Checkpoint == null) return;
            kiwi.Teleport(Checkpoint.SpawnPosition, Checkpoint.SpawnYaw);
            kiwi.RepairWings();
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
