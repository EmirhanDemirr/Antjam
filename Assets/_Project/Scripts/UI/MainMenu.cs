using System.Collections;
using Antjam.Core;
using Antjam.Wind;
using Antjam.Wings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.UI
{
    /// <summary>
    /// Ana menü: göz hizasında kamera, kiwi 3/4 açıyla sol-öne süzülüyor, ağaçlı yamaç sonsuz akıyor.
    /// OYNA: kiwi kameranın yanından geçer, kamera dönüp arkasından takip eder, kiwi girdaplı çukura dalar → oyun sahnesi.
    /// </summary>
    [ExecuteAlways] // düzenleme modunda Game görünümü menü kadrajını ve butonları gösterir (konumlama için)
    public class MainMenu : MonoBehaviour
    {
        [Header("Elle konumlama")]
        [Tooltip("Açıkken kiwinin sahnedeki konumu, dönüşü ve rig (bacak/ayak/kafa) pozu aynen kullanılır; " +
                 "kod sadece üstüne hafif süzülme ekler. Kiwiyi Scene görünümünde taşı, Game görünümünde kadrajı gör.")]
        public bool manualPose = true;
        [Tooltip("Elle pozun üstüne eklenen süzülme/sallanma (0 = tamamen sabit)")]
        [Range(0f, 1f)] public float idleMotion = 1f;

        Vector3 restPos;
        Quaternion restRot = Quaternion.identity;
        KiwiLook menuLook;
        float flightBob;
        [Tooltip("Kiwinin etrafında hızı gösteren kızıl rüzgâr çizgileri")]
        public bool speedStreaks = true;
        SpeedStreaks streaks;

        public Transform kiwi;
        public WingRig kiwiWings;
        public Material debrisMaterial;
        public string gameScene = "Main";
        Texture2D titleLogo;
        public string gameSubtitle = "Kendi kanatlarını tasarla, rüzgârı arkana al.";

        [Header("Kadraj (referans açı)")]
        [Tooltip("Kiwinin ekrandaki konumu (0..1, sol-alt orijin)")]
        public float kiwiScreenX = 0.6f;
        public float kiwiScreenY = 0.56f;
        public float cameraDistance = 2.5f;
        public float fieldOfView = 36f;
        [Tooltip("Kiwinin bakış yönü (derece). -90 = tam sol, -180 = kameraya")]
        public float kiwiYaw = -128f;
        public float kiwiPitch = 10f;

        [Header("Yamaç")]
        public float slopeAngle = 24f;
        public float fallSpeed = 14f;
        public Color skyColor = new Color(0.82f, 0.84f, 0.86f);
        [Tooltip("Kütüphaneden ağaç prefab'ları. Boşsa ArtLibrary, o da boşsa prosedürel çam.")]
        public GameObject[] treePrefabs;

        [Header("Oyna sinematiği")]
        public float passDuration = 0.75f;
        public float diveDuration = 1.7f;
        public float diveSpeed = 22f;

        Camera cam;
        MenuSlopeBackground slope;
        float t, uiAlpha = 1f, fade;
        bool playing;

        void Start()
        {
            if (!Application.isPlaying) return;
            if (kiwi != null) { restPos = kiwi.position; restRot = kiwi.rotation; }
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cam = Camera.main;
            StylePostFX.Install();

            foreach (var s in FindObjectsByType<VortexSwirlLines>(FindObjectsInactive.Exclude)) s.gameObject.SetActive(false);

            if (cam != null)
            {
                cam.fieldOfView = fieldOfView;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = skyColor;
                cam.farClipPlane = 600f;
            }
            RenderSettings.fogColor = skyColor;
            RenderSettings.fogDensity = 0.012f;

            if (kiwi != null && speedStreaks) streaks = SpeedStreaks.Attach(kiwi);
            if (kiwi != null)
            {
                menuLook = KiwiLook.Apply(kiwi);
                if (menuLook != null)
                {
                    menuLook.flying = 1f;
                    menuLook.autoFlapCycle = true;   // birkaç çırpış, sonra süzülme
                    // Elle pozda bacaklara dokunulmaz: sahnede nasıl ayarlandıysa öyle kalır (kanat ve kafa animasyonu üstüne eklenir)
                    menuLook.animateLegs = !manualPose;
                }
            }
            if (kiwiWings != null) kiwiWings.SetVisible(false);

            slope = new GameObject("SlopeBackground").AddComponent<MenuSlopeBackground>();
            slope.slopeAngle = slopeAngle;
            slope.speed = fallSpeed;
            slope.treePrefabs = treePrefabs;

            var fx = cam != null ? cam.GetComponent<StylePostFX>() : null;
            if (fx != null) { fx.focusTarget = kiwi; fx.focusRange = 3f; fx.maxBlur = 11f; }
        }

        Quaternion IdleRotation()
        {
            return Quaternion.Euler(kiwiPitch + Mathf.Sin(t * 1.3f) * 3f, kiwiYaw + Mathf.Sin(t * 0.7f) * 4f, Mathf.Sin(t * 0.9f) * 5f);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                // Düzenleme modu: kamerayı oyundaki kadraja koy ki Game görünümü gerçek menüyü göstersin
                if (cam == null) cam = Camera.main;
                if (cam != null) PlaceCamera(true);
                return;
            }
            if (cam == null || playing) return;
            PlaceCamera(false);
        }

        /// <summary>Göz hizası: dünya orijini ekranın (kiwiScreenX, kiwiScreenY) noktasında, en-boy oranı değişse de.</summary>
        void PlaceCamera(bool onlyIfChanged)
        {
            if (onlyIfChanged && !Mathf.Approximately(cam.fieldOfView, fieldOfView)) cam.fieldOfView = fieldOfView;
            float halfH = cameraDistance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * cam.aspect;
            float ox = (kiwiScreenX - 0.5f) * 2f * halfW;
            float oy = (kiwiScreenY - 0.5f) * 2f * halfH;
            var p = new Vector3(-ox, -oy, -cameraDistance);
            if (onlyIfChanged && (cam.transform.position - p).sqrMagnitude < 1e-8f && cam.transform.rotation == Quaternion.identity) return;
            cam.transform.SetPositionAndRotation(p, Quaternion.identity);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            t += Time.deltaTime;
            if (!playing && kiwi != null)
            {
                if (manualPose)
                {
                    float m = idleMotion;
                    // Çırparken yükselir, süzülürken yavaşça alçalır; burun çırparken kalkar, süzülürken hafif iner
                    float lift = menuLook != null ? menuLook.Lift : 0f;
                    float flapping = menuLook != null ? menuLook.FlapAmount : 0f;
                    flightBob += (lift * 0.55f - 0.07f) * Time.deltaTime;
                    flightBob = Mathf.Lerp(flightBob, 0f, Time.deltaTime * 0.6f);
                    flightBob = Mathf.Clamp(flightBob, -0.12f, 0.12f);
                    float pitch = Mathf.Lerp(3f, -6f, flapping) - lift * 4f;
                    kiwi.rotation = restRot * Quaternion.Euler(pitch * m + Mathf.Sin(t * 1.3f) * 2f * m, Mathf.Sin(t * 0.7f) * 4f * m, Mathf.Sin(t * 0.9f) * 5f * m);
                    kiwi.position = restPos + new Vector3(Mathf.Sin(t * 0.7f) * 0.04f, flightBob + Mathf.Sin(t * 1.1f) * 0.02f, 0f) * m;
                }
                else
                {
                    kiwi.rotation = IdleRotation();
                    kiwi.position = new Vector3(Mathf.Sin(t * 0.7f) * 0.04f, Mathf.Sin(t * 1.1f) * 0.06f, 0f);
                }
                FollowCursor();
                // Ayarlar açıkken Enter/Space oyunu başlatmasın (Emir)
                if (!SettingsMenu.IsOpen && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) Play();
            }
        }

        [Header("Gaga imleci takip eder")]
        [Tooltip("İmleç kafanın solundayken gaga ucu imlece döner; sağa geçince bırakır")]
        public bool beakFollowsCursor = true;
        [Tooltip("Takibin çalıştığı ekran bölgesi (1920x1080 referans; varsayılan: üç buton)")]
        public Rect lookArea = new Rect(96f, 470f, 420f, 330f);
        [Tooltip("Kafanın en fazla dönüşü (derece). Büyütünce deri bozulabilir.")]
        [Range(5f, 40f)] public float lookMaxAngle = 22f;
        [Tooltip("Hedef noktanın kamera-kiwi arasındaki yeri (0 = kamera, 1 = kiwi derinliği). Küçüldükçe ekrana daha çok bakar.")]
        [Range(0.1f, 1f)] public float lookDepth = 0.45f;
        [Tooltip("Gagayı imlecin biraz altına indir (m)")]
        public float lookDown = 0.12f;

        /// <summary>Fare imlecini kiwi derinliğindeki düzlemde dünya noktasına çevirip gagaya hedef verir.</summary>
        void FollowCursor()
        {
            if (menuLook == null || cam == null) return;
            if (!beakFollowsCursor) { menuLook.lookWeight = 0f; return; }
            // Sadece üç butonun bulunduğu bölgede takip (1920x1080 referans: OYNA üstü → ÇIKIŞ altı), kenarlarda yumuşak bırakma.
            // Dönüş küçük tutulur: kafa deforme olmasın.
            menuLook.lookMaxAngle = lookMaxAngle;
            Vector3 mouse = Input.mousePosition;
            float s = Mathf.Min(Screen.width / UIKit.RefW, Screen.height / UIKit.RefH);
            float ox = (Screen.width - UIKit.RefW * s) * 0.5f, oy = (Screen.height - UIKit.RefH * s) * 0.5f;
            float gx = (mouse.x - ox) / s, gy = (Screen.height - mouse.y - oy) / s;
            const float fall = 90f;
            float wx = Mathf.Min(Mathf.InverseLerp(lookArea.xMin - fall, lookArea.xMin, gx), Mathf.InverseLerp(lookArea.xMax + fall, lookArea.xMax, gx));
            float wy = Mathf.Min(Mathf.InverseLerp(lookArea.yMin - fall, lookArea.yMin, gy), Mathf.InverseLerp(lookArea.yMax + fall, lookArea.yMax, gy));
            menuLook.lookWeight = Mathf.SmoothStep(0f, 1f, Mathf.Min(wx, wy));
            // Hedef: imleç ışınının kamera ile kiwi arasındaki noktası → gaga imlece ve ekrana (oyuncuya) doğru bakar.
            // lookDepth küçüldükçe daha çok ekrana döner; lookDown gagayı imlecin biraz altına indirir.
            var ray = cam.ScreenPointToRay(mouse);
            float kiwiDist = Vector3.Dot(kiwi.position - cam.transform.position, cam.transform.forward);
            float along = kiwiDist * lookDepth / Mathf.Max(0.01f, Vector3.Dot(ray.direction, cam.transform.forward));
            menuLook.lookTarget = ray.GetPoint(along) + Vector3.down * lookDown;
        }

        void Play()
        {
            if (menuLook != null) menuLook.lookWeight = 0f;
            if (playing || !Application.isPlaying) return; // düzenleme modunda buton önizlemesi bir şey başlatmasın
            playing = true;
            StartCoroutine(PlayCinematic());
        }

        // ------------------------------------------------------------ Oyna sinematiği
        IEnumerator PlayCinematic()
        {
            Transform ct = cam.transform;
            var fx = cam.GetComponent<StylePostFX>();

            // Yamaç akışı = kiwinin hareketi. Akışı durdurup aynı hızı kiwiye ver: dikişsiz geçiş.
            Vector3 vWorld = -slope.Uphill * fallSpeed;
            slope.flow = 0f;

            // --- 1) Kiwi kameranın sağından geçer ---
            Vector3 s0 = kiwi.position;
            Vector3 pass = ct.position + ct.right * 0.9f + Vector3.up * 0.25f - ct.forward * 2.5f;
            Vector3 ctrl = s0 + vWorld * (passDuration * 0.35f);
            Quaternion camStart = ct.rotation;
            float e = 0f;
            Vector3 prev = s0;
            while (e < passDuration)
            {
                e += Time.deltaTime;
                float k = Mathf.Clamp01(e / passDuration);
                float kk = k * k * (1.6f - 0.6f * k); // hızlanarak gelir
                Vector3 p = Bezier(s0, ctrl, pass, kk);
                Vector3 vel = (p - prev) / Mathf.Max(Time.deltaTime, 0.0001f);
                prev = p;
                kiwi.position = p;
                if (vel.sqrMagnitude > 0.01f) kiwi.rotation = Quaternion.Slerp(kiwi.rotation, Quaternion.LookRotation(vel), 10f * Time.deltaTime);
                // Kamera kiwiyi gözüyle takip eder, geçerken arkasına döner
                Quaternion look = Quaternion.LookRotation(p - ct.position + Vector3.down * 0.2f);
                ct.rotation = Quaternion.Slerp(ct.rotation, look, (k < 0.5f ? 4f : 14f) * Time.deltaTime);
                uiAlpha = 1f - k * 2f;
                if (fx != null) fx.focusTarget = kiwi;
                yield return null;
            }

            // --- 2) Kiwi girdaplı çukura dalar, kamera arkasından takip eder ---
            // Kameradan uzaklaşarak, yamaç aşağı ve hafif aşağı doğru
            Vector3 away = Vector3.ProjectOnPlane(kiwi.position - ct.position, Vector3.up).normalized;
            Vector3 diveDir = (away * 0.6f - slope.Uphill * 0.4f + Vector3.down * 0.4f).normalized;
            Vector3 pit = PlacePit(kiwi.position, diveDir);
            Vector3 v = diveDir * diveSpeed;
            e = 0f;
            // (Emir) Dalış yolundaki ve kameranın geçeceği yerdeki ağaçları gizle: içlerinden geçilmesin
            slope.HideTreesNear(kiwi.position, pit, 4f);
            slope.HideTreesNear(ct.position, pit, 3.5f);
            const float pitRadius = 9f; // PlacePit'teki silindir (ölçek 18)
            while (e < diveDuration)
            {
                e += Time.deltaTime;
                Vector3 toPit = (pit - kiwi.position);
                v = Vector3.Lerp(v, toPit.normalized * (diveSpeed + e * 12f), 3f * Time.deltaTime); // çukura doğru çekilir
                kiwi.position += v * Time.deltaTime;
                kiwi.rotation = Quaternion.Slerp(kiwi.rotation, Quaternion.LookRotation(v) * Quaternion.Euler(0, 0, Mathf.Sin(e * 9f) * 15f), 8f * Time.deltaTime);

                Vector3 want = kiwi.position - v.normalized * 3.2f + Vector3.up * 1.3f;
                ct.position = Vector3.Lerp(ct.position, want, 1f - Mathf.Exp(-7f * Time.deltaTime));
                // (Emir) Kamera zeminin içine girmesin
                float camH = slope.HeightAboveGround(ct.position);
                if (camH < 0.8f) ct.position += slope.Normal * (0.8f - camH);
                ct.rotation = Quaternion.Slerp(ct.rotation, Quaternion.LookRotation(kiwi.position + v * 0.4f - ct.position), 9f * Time.deltaTime);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 70f, 2f * Time.deltaTime);

                // Kararma: zamanla, ama kiwi zemine ya da çukurun ağzına yaklaşınca daha erken — duvar/zemin içi hiç görünmesin
                float timed = Mathf.Clamp01((e - diveDuration * 0.65f) / (diveDuration * 0.35f));
                float kiwiH = slope.HeightAboveGround(kiwi.position);
                float pitDist = Vector3.ProjectOnPlane(toPit, slope.Normal).magnitude;
                float nearGround = pitDist > pitRadius ? Mathf.InverseLerp(1.4f, 0.3f, kiwiH) : 0f;
                float nearPit = Mathf.InverseLerp(pitRadius + 8f, pitRadius + 1f, pitDist);
                fade = Mathf.Max(fade, timed, nearGround, nearPit);
                if (fade >= 1f) break;
                if (toPit.magnitude < 2f) break;
                yield return null;
            }
            fade = 1f;
            yield return null;
            SceneManager.LoadScene(gameScene);
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        /// <summary>Dalış yolunun yamaç düzlemini kestiği yere karanlık, girdaplı bir çukur ağzı koyar.</summary>
        Vector3 PlacePit(Vector3 from, Vector3 dir)
        {
            Vector3 n = slope.Normal;
            float denom = Vector3.Dot(dir, n);
            float dist = denom < -0.05f ? Vector3.Dot(slope.PlanePoint - from, n) / denom : 30f;
            dist = Mathf.Clamp(dist, 26f, 45f);
            Vector3 center = from + dir * dist;
            center -= n * Vector3.Dot(center - slope.PlanePoint, n); // yamaç düzlemine oturt

            var root = new GameObject("PitMouth").transform;
            root.position = center;
            root.rotation = Quaternion.FromToRotation(Vector3.up, n);

            var hole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(hole.GetComponent<Collider>());
            hole.transform.SetParent(root, false);
            hole.transform.localScale = new Vector3(18f, 4f, 18f);
            var m = new Material(Shader.Find("Standard")) { color = new Color(0.03f, 0.03f, 0.03f) };
            m.SetFloat("_Glossiness", 0f);
            hole.GetComponent<Renderer>().sharedMaterial = m;

            // Ağzın etrafında dönen girdap çizgileri
            var swirlRoot = new GameObject("PitSwirl").transform;
            swirlRoot.SetParent(root, false);
            swirlRoot.localPosition = Vector3.up * 4f;
            var swirl = swirlRoot.gameObject.AddComponent<VortexSwirlLines>();
            swirl.lineCount = 18;
            swirl.minRadius = 3f;
            swirl.maxRadius = 10f;
            swirl.height = 10f;
            swirl.angularSpeed = 220f;
            swirl.riseSpeed = -6f; // aşağı çeker
            swirl.trailTime = 0.5f;
            swirl.width = 0.25f;
            var any = FindAnyObjectByType<VortexSwirlLines>(FindObjectsInactive.Include);
            if (any != null && any != swirl) swirl.material = any.material;
            return center;
        }

        // ------------------------------------------------------------ UI
        bool showHowTo;

        void OnGUI()
        {
            UIKit.Begin();
            if (SettingsMenu.Draw()) return; // (Emir) ayarlar ekranı açıksa menünün yerine o çizilir
            if (uiAlpha > 0.01f)
            {
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, uiAlpha);

                // Sol sütun: başlık, alt başlık, dikey buton dizisi
                UIKit.Rect(new Rect(0, 0, 640, UIKit.RefH), new Color(0f, 0f, 0f, 0.35f));
                if (titleLogo == null)
                    titleLogo = Resources.Load<Texture2D>("Antjam/KiwiTitle");
                if (titleLogo != null)
                    GUI.DrawTexture(new Rect(72, 101, 518, 178), titleLogo, ScaleMode.ScaleToFit, true);
                UIKit.Rect(new Rect(96, 290, 90, 6), new Color(0.78f, 0.07f, 0.06f)); // kiwi kırmızısı çizgi
                var sub = new GUIStyle(UIKit.Label) { fontSize = 28, fontStyle = FontStyle.Italic };
                UIKit.Shadowed(new Rect(96, 312, 520, 90), gameSubtitle, sub);

                GUI.enabled = !playing;
                float y = 470f;
                if (GUI.Button(new Rect(96, y, 420, 78), "OYNA", UIKit.Button)) Play();
                if (GUI.Button(new Rect(96, y + 96, 420, 66), showHowTo ? "NASIL OYNANIR  (kapat)" : "NASIL OYNANIR", UIKit.Button)) showHowTo = !showHowTo;
                if (GUI.Button(new Rect(96, y + 180, 420, 66), "AYARLAR", UIKit.Button)) { showHowTo = false; SettingsMenu.Open(); }
                if (GUI.Button(new Rect(96, y + 264, 420, 66), "ÇIKIŞ", UIKit.Button)) Application.Quit();
                GUI.enabled = true;

                GUI.Label(new Rect(96, UIKit.RefH - 70, 520, 40), "Enter / Space: Oyna", UIKit.Small);

                if (showHowTo && !playing) DrawHowTo(new Rect(1180, 120, 680, 840));
                GUI.color = old;
            }
            if (fade > 0f) UIKit.Rect(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, fade));
        }

        static void DrawHowTo(Rect r)
        {
            UIKit.PanelBox(r);
            GUI.Label(new Rect(r.x + 32, r.y + 24, r.width - 64, 50), "Nasıl Oynanır", UIKit.Title);
            var st = new GUIStyle(UIKit.Small) { richText = true, wordWrap = true };
            st.normal.textColor = UIKit.Text;
            GUI.Label(new Rect(r.x + 32, r.y + 90, r.width - 64, r.height - 110),
                "<b>Amaç</b>\nGirdabın çukurundan, kendi tasarladığın kanatlarla kaç.\n\n" +
                "<b>Hayatta kal</b>\nAğaç kes (E basılı) → odun · Hurda topla → metal · Sazdan lif çek → kumaş\n" +
                "Ya da sol tıkla gagala: ağaç 4, saz 2, hurda 2 vuruşta toplanır.\n" +
                "Kiwilerle takas yap (E). Tezgâhtaki Usta Kiwi malzemeyle kanat yapar.\n\n" +
                "<b>Yerde</b>\nW/A/S/D yürü · Shift koş · Space zıpla · Koşarken Space: havalan · Fare: bak\n" +
                "Duvarın yanına zıpla: duvarda koş, Space ile sıçra\n\n" +
                "<b>Havada</b>\nS/W burun · A/D yatış · Space kanat çırp\nShift kanatları kapat (hızlan, dar yerden geç) · bırak: yukarı fırla\n" +
                "Fare modu: W itki · S / sağ tık fren-süzül · Sol tık hedef kilitle · F2: klavye moduna geç\n" +
                "Klavye modu: Q itki · Sağ tık fren-süzül\n" +
                "Beyaz partiküller yükselen akım, koyu olanlar çöken.\n\n" +
                "<b>Dikkat</b>\nHer dakika yeni bir kiwi düşer. Havada çarpışırsan BONK!",
                st);
        }
    }
}
