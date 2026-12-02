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
        Texture2D playArt, helpArt, settingsArt, exitArt;

        static bool CardboardButton(Rect hit, Texture2D art, string label, Color? tint = null)
        {
            if (art == null) return GUI.Button(hit, label, UIKit.Button);
            bool hover = GUI.enabled && hit.Contains(Event.current.mousePosition);
            float h = hit.height * (hover ? 0.96f : 0.85f);
            var old = GUI.color;
            if (tint.HasValue) GUI.color = old * tint.Value;
            // En-boy oranı korunur (ScaleToFit); doku içe aktarımında 2'nin kuvvetine ölçekleme kapalı olmalı
            GUI.DrawTexture(new Rect(hit.x, hit.center.y - h * 0.5f, hit.width, h), art, ScaleMode.ScaleToFit, true);
            GUI.color = old;
            return GUI.Button(hit, GUIContent.none, GUIStyle.none);
        }

        /// <summary>KIWI logosu iki iple asılı tabela: açılışta yukarıdan iner, sonra hafifçe sallanır.</summary>
        void DrawHangingLogo()
        {
            float t = Application.isPlaying ? Time.timeSinceLevelLoad : 10f;
            float drop = Mathf.Clamp01(t / 0.9f);
            // yukarıdan inip hafif zıplayarak oturur
            float settle = 1f - Mathf.Pow(1f - drop, 3f) + Mathf.Sin(drop * Mathf.PI) * 0.06f * (1f - drop);
            float yOff = (1f - settle) * -320f;
            float sway = Mathf.Sin(t * 1.3f) * 2.2f + Mathf.Sin(t * 0.55f) * 1.1f + (1f - drop) * 6f * Mathf.Sin(t * 9f);
            // Oyna: ipler tabelayı hızlanarak yukarı çeker, sallanma durulur
            float pt = PlayT;
            if (pt >= 0f)
            {
                float k = Mathf.Clamp01(pt / 0.55f);
                yOff -= k * k * 560f - Mathf.Sin(Mathf.Clamp01(pt / 0.12f) * Mathf.PI) * 10f;   // önce hafif çöker, sonra çekilir
                sway *= 1f - k;
            }

            // Logonun gerçek çizim alanı (oran korunur)
            var box = new Rect(90, 47 + yOff, 465, 230);
            float aspect = titleLogo.width / (float)Mathf.Max(1, titleLogo.height);
            float w = Mathf.Min(box.width, box.height * aspect), h = w / aspect;
            var r = new Rect(box.center.x - w * 0.5f, box.center.y - h * 0.5f, w, h);
            var pivot = new Vector2(r.center.x, -60f);

            var m = GUI.matrix;
            UIKit.RotateAround(sway, pivot);
            var rope = new Color(0.22f, 0.13f, 0.08f, 0.95f);
            // Bağlantı noktaları logonun gerçek üst kenarından (menu_title.png alfa taraması):
            // sol: K harfi (u 0.10, üst kenar v 0.19), sağ: i harfi (u 0.88, üst kenar v 0.054); ip harfin biraz içine girer
            float lx = r.x + r.width * 0.10f, ly = r.y + h * 0.215f;
            float rx = r.x + r.width * 0.88f, ry = r.y + h * 0.085f;
            UIKit.Line(new Vector2(lx, -40f), new Vector2(lx, ly), rope, 4f);
            UIKit.Line(new Vector2(rx, -40f), new Vector2(rx, ry), rope, 4f);
            UIKit.Circle(new Vector2(lx, ly), 5f, rope);
            UIKit.Circle(new Vector2(rx, ry), 5f, rope);
            GUI.DrawTexture(r, titleLogo, ScaleMode.ScaleToFit, true);
            GUI.matrix = m;
        }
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
            // Kamera sabit kalır. 1) KIWI tabelası ipleriyle yukarı çekilir, 2) butonlar sırayla sola kayar
            // (ikisi OnGUI'de playStart'a göre), 3) kiwi kanat çırparak sola uçup kadrajdan çıkar, 4) kararma → oyun.
            playStart = Time.time;
            var fx = cam.GetComponent<StylePostFX>();
            if (fx != null) fx.focusTarget = kiwi;
            if (menuLook != null) { menuLook.Flap(3f); menuLook.lookWeight = 0f; }

            // Kiwi o ana kadar yerinde süzülür (UI çekilirken)
            Vector3 hold = kiwi.position;
            while (Time.time - playStart < uiExitTime)
            {
                kiwi.position = hold + Vector3.up * Mathf.Sin((Time.time - playStart) * 6f) * 0.03f;
                yield return null;
            }

            // Sola uçuş: ekranın solu yönünde hızlanarak, hafif yukarı; poz (dönüş) korunur
            Vector3 left = -cam.transform.right;
            Vector3 v = left * 1.5f + Vector3.up * 0.4f;
            float e = 0f;
            if (menuLook != null) menuLook.Flap(2f);
            while (e < 2.5f)
            {
                e += Time.deltaTime;
                v += (left * flyAccel + Vector3.up * 0.6f) * Time.deltaTime;
                kiwi.position += v * Time.deltaTime;
                Vector3 vp = cam.WorldToViewportPoint(kiwi.position);
                if (vp.x < -0.25f) break;                       // kadrajdan çıktı
                fade = Mathf.Clamp01(Mathf.InverseLerp(0.15f, -0.2f, vp.x));
                yield return null;
            }
            // Kısa kararma ve oyun sahnesi
            float f0 = fade;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.3f) { fade = Mathf.Lerp(f0, 1f, k); yield return null; }
            fade = 1f;
            yield return null;
            SceneManager.LoadScene(gameScene);
        }

        [Header("Oyna geçişi")]
        [Tooltip("Tabela kalkıp butonlar kayarken geçen süre (sn); sonra kiwi uçar")]
        public float uiExitTime = 0.75f;
        [Tooltip("Kiwinin sola doğru ivmesi")]
        public float flyAccel = 16f;
        float playStart = -1f;

        /// <summary>Oyna'dan sonra geçen süre (oynanmıyorsa -1).</summary>
        float PlayT => playing && playStart >= 0f ? Time.time - playStart : -1f;

        /// <summary>Oyna sonrası i. butonun sola kayma miktarı (sırayla, hızlanarak ekrandan çıkar).</summary>
        float Slide(int i)
        {
            float pt = PlayT;
            if (pt < 0f) return 0f;
            float k = Mathf.Clamp01((pt - 0.12f - i * 0.07f) / 0.4f);
            return -k * k * 760f + Mathf.Sin(Mathf.Clamp01((pt - i * 0.07f) / 0.12f) * Mathf.PI) * 12f;   // önce hafif sağa, sonra sola fırlar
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
            if (Application.isPlaying && SettingsMenu.Draw()) return; // Emir'in ayarlar ekranı açıksa menü çizilmez
            if (uiAlpha > 0.01f)
            {
                var old = GUI.color;
                GUI.color = new Color(1, 1, 1, uiAlpha);

                // Sol taraf: logo ve dikey buton dizisi (koyu sütun, kırmızı çizgi, alt başlık ve Enter ipucu kaldırıldı)
                if (titleLogo == null)
                    {
                    titleLogo = Resources.Load<Texture2D>("Antjam/UI/menu_title");
                    playArt = Resources.Load<Texture2D>("Antjam/UI/menu_play");
                    helpArt = Resources.Load<Texture2D>("Antjam/UI/menu_howto");
                    settingsArt = Resources.Load<Texture2D>("Antjam/UI/menu_settings");
                    exitArt = Resources.Load<Texture2D>("Antjam/UI/menu_exit");
                }
                if (titleLogo != null) DrawHangingLogo();
                float y = 470f;
                if (CardboardButton(new Rect(96 + Slide(0), y, 420, 78), playArt, "OYNA", new Color(1f, 0.36f, 0.3f)) && !playing) Play();   // kızıl
                if (CardboardButton(new Rect(96 + Slide(1), y + 96, 420, 66), helpArt, showHowTo ? "NASIL OYNANIR  (kapat)" : "NASIL OYNANIR") && !playing) showHowTo = !showHowTo;
                if (CardboardButton(new Rect(96 + Slide(2), y + 180, 420, 66), settingsArt, "AYARLAR") && Application.isPlaying && !playing) { showHowTo = false; SettingsMenu.Open(); }
                if (CardboardButton(new Rect(96 + Slide(3), y + 264, 420, 66), exitArt, "ÇIKIŞ") && !playing) Application.Quit();
                GUI.enabled = true;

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
