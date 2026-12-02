using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Tezgâhın etrafına sıcak sarı ışık yayar (sahnenin normal ışığına ek olarak).
    /// İstenirse (useKiwiColor) renk kiwi gövde materyalinden okunur.
    ///
    /// Not: StylePostFX dünyayı siyah-beyaz yapar ve sadece çok doygun kırmızıyı bırakır.
    /// Gri yüzeye düşen renkli ışık yeterince doygun olmadığı için griye döner. Bu yüzden
    /// ışığın yanına saydam bir hale + yer ışık havuzu eklenir: saydam objeler renk
    /// filtresinden sonra çizildiği için ([ImageEffectOpaque]) rengini korur.
    /// </summary>
    [DisallowMultipleComponent]
    public class WorkbenchGlow : MonoBehaviour
    {
        [Header("Renk")]
        [Tooltip("Sıcak sarı tezgâh ışığı")]
        public Color glowColor = new Color(1f, 0.78f, 0.3f);
        [Tooltip("Açıksa renk kiwi gövde materyalinden alınır (eski davranış)")]
        public bool useKiwiColor = false;
        [Tooltip("useKiwiColor açıkken rengi alınacak materyal (M_KiwiBody). Boşsa sahnedeki kiwiden bulunur.")]
        public Material kiwiMaterial;

        [Header("Nokta ışığı (yüzeyleri aydınlatır)")]
        public Vector3 offset = new Vector3(0f, 1.6f, 0f);
        public float range = 10.5f;
        public float intensity = 1.2f;

        [Header("Hale (siyah-beyaz ekranda renkli görünen parıltı)")]
        public bool halo = true;
        public float haloSize = 6.75f;
        [Range(0f, 1f)] public float haloAlpha = 0.3f;

        [Header("Yer ışık havuzu")]
        public bool groundPool = true;
        public float groundRadius = 5.25f;
        [Range(0f, 1f)] public float groundAlpha = 0.22f;
        [Tooltip("Tezgâh pivotuna göre yer yüksekliği")]
        public float groundHeight = 0.04f;

        [Header("Yakında sönme (uzaktan parıltı görünür, içine girince kaybolur)")]
        [Tooltip("Kiwi ya da kamera bu mesafeden yakınsa hale ve yer havuzu tamamen görünmez (m)")]
        public float hideDistance = 4f;
        [Tooltip("Bu mesafeden uzakta hale ve yer havuzu tam görünür (m)")]
        public float showDistance = 10f;

        [Header("Nabız (0 = sabit)")]
        public float pulseAmount = 0.2f;
        public float pulseSpeed = 1.6f;

        Light glow;
        Transform haloT;
        Transform kiwiT;
        Material haloMat, groundMat;
        float phase;
        float visibility = 1f;

        static Texture2D haloTex, groundTex;

        // ------------------------------------------------------------ Otomatik kurulum
        // Prefab'e elle eklemeye gerek yok: her sahne yüklendiğinde tüm tezgâhlara eklenir.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }

        static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Install();

        static void Install()
        {
            foreach (var w in FindObjectsByType<Workbench>(FindObjectsInactive.Include))
                if (w.GetComponent<WorkbenchGlow>() == null) w.gameObject.AddComponent<WorkbenchGlow>();
        }

        /// <summary>Sahnedeki kiwinin gövde materyalini bulur (M_KiwiBody).</summary>
        static Material FindKiwiMaterial()
        {
            var kiwi = FindAnyObjectByType<Antjam.Flight.KiwiController>(FindObjectsInactive.Include);
            if (kiwi == null) return null;
            foreach (var r in kiwi.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name.StartsWith("M_KiwiBody")) return m;
            return null;
        }

        // Start: AddComponent ile eklendiğinde de alanlar hazır olsun diye Awake yerine burada kurulur.
        void Start()
        {
            if (useKiwiColor && kiwiMaterial == null) kiwiMaterial = FindKiwiMaterial();
            var kiwi = FindAnyObjectByType<Antjam.Flight.KiwiController>();
            if (kiwi != null) kiwiT = kiwi.transform;

            var go = new GameObject("KiwiGlow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = offset;

            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.shadows = LightShadows.None;
            // Kalite ayarlarında piksel ışık sayısı düşük; tezgâh ışığı her zaman piksel ışığı olsun.
            glow.renderMode = LightRenderMode.ForcePixel;

            if (halo)
            {
                haloT = CreateQuad("KiwiGlowHalo", HaloTexture(), out haloMat).transform;
                haloT.localPosition = offset;
                haloT.localScale = Vector3.one * haloSize;
            }

            if (groundPool)
            {
                var g = CreateQuad("KiwiGlowGround", GroundTexture(), out groundMat).transform;
                g.localPosition = new Vector3(0f, groundHeight, 0f);
                g.localRotation = Quaternion.Euler(90f, 0f, 0f); // yere yatır, yukarı baksın
                g.localScale = Vector3.one * groundRadius * 2f;
            }

            phase = Random.value * Mathf.PI * 2f; // tezgâhlar aynı anda yanıp sönmesin
            Refresh(1f);
        }

        GameObject CreateQuad(string name, Texture2D tex, out Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);

            // Sprites/Default: rüzgâr partikülleriyle aynı shader, build'e her zaman dahil.
            m = new Material(Shader.Find("Sprites/Default")) { name = name, mainTexture = tex };
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q;
        }

        Color KiwiColor => useKiwiColor && kiwiMaterial != null ? kiwiMaterial.color : glowColor;

        void Refresh(float pulse)
        {
            Color c = KiwiColor;
            glow.color = c;
            glow.range = range;
            glow.intensity = intensity * pulse;

            if (haloMat != null) { c.a = Mathf.Clamp01(haloAlpha * pulse * visibility); haloMat.color = c; }
            if (groundMat != null) { c.a = Mathf.Clamp01(groundAlpha * pulse * visibility); groundMat.color = c; }
        }

        /// <summary>Kiwi ya da kamera ışığın merkezine yaklaştıkça 1'den 0'a iner.</summary>
        float ComputeVisibility()
        {
            Vector3 center = transform.TransformPoint(offset);
            float d = float.MaxValue;
            if (kiwiT != null) d = Vector3.Distance(kiwiT.position, center);
            var cam = Camera.main;
            if (cam != null) d = Mathf.Min(d, Vector3.Distance(cam.transform.position, center));
            if (d == float.MaxValue) return 1f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hideDistance, Mathf.Max(hideDistance + 0.01f, showDistance), d));
        }

        void Update()
        {
            if (glow == null) return;
            visibility = ComputeVisibility();
            Refresh(1f + Mathf.Sin(Time.time * pulseSpeed + phase) * pulseAmount);
        }

        void LateUpdate()
        {
            // Hale her zaman kameraya baksın.
            var cam = Camera.main;
            if (haloT != null && cam != null)
                haloT.rotation = Quaternion.LookRotation(haloT.position - cam.transform.position, cam.transform.up);
        }

        void OnDestroy()
        {
            if (haloMat != null) Destroy(haloMat);
            if (groundMat != null) Destroy(groundMat);
        }

        /// <summary>Hale: belirgin kenarı olmayan, sise karışan yumuşak parıltı.</summary>
        static Texture2D HaloTexture()
        {
            if (haloTex == null) haloTex = MakeGlowTexture("KiwiGlowHalo", 0f);
            return haloTex;
        }

        /// <summary>Yer havuzu: düzgün daire yerine kenarı dalgalı, düzensiz ışık lekesi.</summary>
        static Texture2D GroundTexture()
        {
            if (groundTex == null) groundTex = MakeGlowTexture("KiwiGlowGround", 0.35f);
            return groundTex;
        }

        /// <param name="irregular">0 = düz yuvarlak, büyüdükçe kenar dalgalanır</param>
        static Texture2D MakeGlowTexture(string name, float irregular)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    if (irregular > 0f)
                    {
                        // Açıya bağlı gürültü: kenar dairesel değil, bulut gibi dağınık
                        float a = Mathf.Atan2(dy, dx);
                        float n = Mathf.PerlinNoise(Mathf.Cos(a) * 1.7f + 3.1f, Mathf.Sin(a) * 1.7f + 5.3f);
                        // Yüzey üzerinde küçük lekeler: ışık zemine düzensiz dağılsın
                        float m = Mathf.PerlinNoise(dx * 3.5f + 11f, dy * 3.5f + 7f);
                        r *= 1f + (n - 0.5f) * irregular * 1.6f + (m - 0.5f) * irregular * 0.6f;
                    }

                    // Gauss düşüşü: merkez yumuşak, kenar çizgisi oluşmaz; uçta tamamen sıfıra iner
                    float g = Mathf.Exp(-r * r * 5f);
                    float edge = 1f - Mathf.SmoothStep(0.55f, 1f, r);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(g * edge));
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        void OnDrawGizmosSelected()
        {
            Color c = KiwiColor;
            c.a = 0.35f;
            Gizmos.color = c;
            Gizmos.DrawWireSphere(transform.TransformPoint(offset), range);
        }
    }
}
