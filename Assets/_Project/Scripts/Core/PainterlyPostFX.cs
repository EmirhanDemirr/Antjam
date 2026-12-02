using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Core
{
    /// <summary>
    /// "Boyalı / cartoony" görüntü filtresi: fırça lekesi (Kuwahara), kademeli yumuşak ışık, soğuk gölge,
    /// renkli kontur, uzaklarda mavi hava perspektifi, kâğıt dokusu, renk düzeni. Önce god rays (gökyüzünden süzülen
    /// ışın demetleri) eklenir, sonra filtre uygulanır. Her sahnede ana kameraya kendiliğinden eklenir.
    /// F7: filtreyi aç/kapa (god rays kalır). Görünüm ön ayarları: LookPresets (Numpad 1-8).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PainterlyPostFX : MonoBehaviour
    {
        public bool effect = true;
        [Range(0f, 1f)] public float amount = 1f;

        [Header("Fırça")]
        [Tooltip("Fırça lekesi boyu (1080p'de piksel)")]
        [Range(0.5f, 4f)] public float brushSize = 1.6f;
        [Tooltip("Fırça kenarı titremesi")]
        [Range(0f, 3f)] public float wobble = 1.2f;

        [Header("Ton")]
        [Tooltip("Işık kademe sayısı")]
        [Range(2f, 12f)] public float levels = 5f;
        [Range(0f, 1f)] public float posterize = 0.45f;
        [Range(0.3f, 2f)] public float saturation = 1.18f;
        [Tooltip("Gölgelerin kaydığı soğuk renk")]
        public Color shadowTint = new Color(0.55f, 0.6f, 0.85f);
        [Tooltip("Işıkların kaydığı sıcak renk")]
        public Color highlightTint = new Color(1f, 0.97f, 0.88f);

        [Header("Renk düzeni")]
        [Range(0.5f, 1.8f)] public float exposure = 1f;
        [Range(0.5f, 1.6f)] public float contrast = 1f;
        public Color tint = Color.white;

        [Header("Kontur")]
        [Range(0f, 1f)] public float outlineStrength = 0.75f;
        [Tooltip("Kenar sayılan göreli derinlik farkı")]
        public float outlineThreshold = 0.03f;
        [Tooltip("Kontur kalınlığı (1080p'de piksel)")]
        public float outlineWidth = 1.3f;

        [Header("Hava perspektifi")]
        public Color hazeColor = new Color(0.72f, 0.84f, 0.95f);
        public float hazeStart = 25f;
        public float hazeDensity = 0.012f;
        [Range(0f, 1f)] public float hazeMax = 0.6f;

        [Header("Yumuşaklık")]
        [Tooltip("Görüntüyü yumuşatır: kenarlar hafif karışır, parlak yerler parlar, kontur incelir (fazla keskin olmasın)")]
        [Range(0f, 1f)] public float softness = 0.27f;

        [Header("Kâğıt")]
        [Range(0f, 0.3f)] public float paper = 0.06f;

        [Header("God rays")]
        [Range(0f, 2f)] public float godRays = 0.8f;
        public Color godRayColor = new Color(1f, 0.93f, 0.75f);
        [Tooltip("Gökyüzünün hangi parlaklıktan sonra ışın vereceği")]
        [Range(0f, 1f)] public float godRayThreshold = 0.55f;
        [Tooltip("Işınların uzunluğu")]
        [Range(0.3f, 1.5f)] public float godRayLength = 0.9f;
        [Range(0.85f, 0.995f)] public float godRayDecay = 0.965f;
        [Tooltip("Güneş diskinin ekrandaki boyu")]
        [Range(0.02f, 0.4f)] public float sunSize = 0.12f;
        [Tooltip("Işın gücünün değişme süresi (sn): kamera dönünce aydınlık ani değişmesin")]
        [Range(0.05f, 4f)] public float godRaySmoothing = 1.5f;
        float rayLevel;

        Camera cam;
        Material mat, rayMat;

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F7)) effect = !effect;   // F5 artık sınırsız kanat (DevCheats)
        }

        static Material Load(ref Material m, string path)
        {
            // Shader Play sırasında yeniden derlenip bozulduysa (desteklenmiyor) materyali bırak, uyar
            if (m != null && m.shader != null && m.shader.isSupported) return m;
            var sh = Resources.Load<Shader>(path);
            if (sh == null || !sh.isSupported)
            {
                failedShader = path;
                if (!warnedFail) { Debug.LogError("[Painterly] Shader yüklenemedi ya da derlenemedi: " + path + " — Console'daki shader hatasına bakın."); warnedFail = true; }
                return null;
            }
            failedShader = null;
            m = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            return m;
        }
        static string failedShader;
        static bool warnedFail;

        void OnGUI()
        {
            // Filtre sessizce kaybolmasın: shader bozuksa köşede uyarı
            if (string.IsNullOrEmpty(failedShader) || !effect) return;
            Antjam.UI.UIKit.Begin();
            var r = new Rect(Antjam.UI.UIKit.RefW - 520, 20, 500, 34);
            Antjam.UI.UIKit.Round(r, new Color(0.6f, 0.08f, 0.06f, 0.9f), 10);
            GUI.Label(r, "  Boyalı filtre yüklenemedi (shader hatası): " + failedShader, Antjam.UI.UIKit.Small);
        }

        /// <summary>Sahnenin güneşi: RenderSettings.sun ya da ilk yönlü ışık.</summary>
        public static Light Sun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            // Önbellek: sahnedeki ışıkları her karede taramayalım (OnRenderImage her kare çağırır)
            if (cachedSun != null && cachedSun.isActiveAndEnabled) return cachedSun;
            if (Time.unscaledTime < nextSunSearch) return null;
            nextSunSearch = Time.unscaledTime + 2f;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.isActiveAndEnabled && !l.name.StartsWith("SunArea")) { cachedSun = l; return l; }
            return null;
        }
        static Light cachedSun;
        static float nextSunSearch;

        // Opak geometriden sonra, saydamlardan önce: güneş huzmeleri, partiküller ve hız çizgileri filtrenin
        // (özellikle hava perspektifi sisinin) altında silinmesin, üstüne net çizilsin.
        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            RenderTexture cur = src, tmp = null;

            // --- God rays
            var sun = godRays > 0.001f ? Sun() : null;
            if (sun != null && Load(ref rayMat, "Antjam/GodRays") != null)
            {
                Vector3 sunDir = -sun.transform.forward;
                float facing = Vector3.Dot(transform.forward, sunDir);
                // Işın gücü zamanla yumuşakça değişir: kamera güneşe dönünce aydınlık bir anda patlamasın
                float wantRays = godRays * Mathf.InverseLerp(-0.2f, 0.35f, facing);
                rayLevel = Mathf.Lerp(rayLevel, wantRays, 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.05f, godRaySmoothing)));
                if (facing > -0.2f && rayLevel > 0.005f)
                {
                    Vector3 vp = cam.WorldToViewportPoint(transform.position + sunDir * 1000f);
                    float fade = Mathf.InverseLerp(-0.2f, 0.35f, facing);
                    rayMat.SetVector("_SunUV", new Vector4(vp.x, vp.y, cam.aspect, 0));
                    rayMat.SetColor("_SunColor", godRayColor * sun.color);
                    rayMat.SetFloat("_Threshold", godRayThreshold);
                    rayMat.SetFloat("_SunSize", sunSize);
                    rayMat.SetFloat("_Density", godRayLength);
                    rayMat.SetFloat("_Decay", godRayDecay);
                    rayMat.SetFloat("_Weight", 0.06f);
                    rayMat.SetFloat("_RayExposure", 1f);
                    rayMat.SetFloat("_Intensity", rayLevel);

                    int w = src.width / 4, h = src.height / 4;
                    var a = RenderTexture.GetTemporary(w, h, 0, src.format);
                    var b = RenderTexture.GetTemporary(w, h, 0, src.format);
                    Graphics.Blit(src, a, rayMat, 0);
                    Graphics.Blit(a, b, rayMat, 1);
                    rayMat.SetFloat("_Density", godRayLength * 0.5f);
                    Graphics.Blit(b, a, rayMat, 1);
                    rayMat.SetTexture("_RaysTex", a);
                    tmp = RenderTexture.GetTemporary(src.descriptor);
                    Graphics.Blit(src, tmp, rayMat, 2);
                    RenderTexture.ReleaseTemporary(a);
                    RenderTexture.ReleaseTemporary(b);
                    cur = tmp;
                }
            }

            // --- Boyalı filtre
            if (!effect || amount <= 0.001f || Load(ref mat, "Antjam/PainterlyPostFX") == null)
            {
                Graphics.Blit(cur, dst);
            }
            else
            {
                float res = src.height / 1080f;
                mat.SetFloat("_Amount", amount);
                mat.SetFloat("_Radius", Mathf.Max(0.5f, brushSize * res));
                // Optimizasyon: küçük fırçada daha az örnek yeter (Kuwahara 64 → 36 örnek)
                if (brushSize * res < 1.4f) mat.EnableKeyword("KUWA_SMALL"); else mat.DisableKeyword("KUWA_SMALL");
                mat.SetFloat("_Wobble", wobble);
                mat.SetFloat("_Levels", levels);
                mat.SetFloat("_Posterize", posterize);
                mat.SetFloat("_Saturation", saturation);
                mat.SetColor("_ShadowTint", shadowTint);
                mat.SetColor("_HighlightTint", highlightTint);
                mat.SetFloat("_Exposure", exposure);
                mat.SetFloat("_Contrast", contrast);
                mat.SetColor("_Tint", tint);
                mat.SetFloat("_OutlineStrength", outlineStrength);
                mat.SetFloat("_OutlineThreshold", outlineThreshold);
                mat.SetFloat("_OutlineWidth", Mathf.Max(0.5f, outlineWidth * res));
                mat.SetColor("_HazeColor", hazeColor);
                mat.SetFloat("_HazeStart", hazeStart);
                mat.SetFloat("_HazeDensity", hazeDensity);
                mat.SetFloat("_HazeMax", hazeMax);
                mat.SetFloat("_Paper", paper);
                mat.SetFloat("_Soften", softness);
                Graphics.Blit(cur, dst, mat);
            }
            if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
        }

        void OnDisable()
        {
            if (mat != null) Destroy(mat);
            if (rayMat != null) Destroy(rayMat);
        }

        // ------------------------------------------------------------ Otomatik kurulum
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => Install();

        /// <summary>
        /// Çalışma anı performans ayarı (ProjectSettings'e dokunmaz): gölge kademesi en fazla 2, gölge mesafesi en fazla 120 m;
        /// boyalı filtre kenarları zaten yumuşattığı için MSAA kapalı.
        /// </summary>
        public static void TunePerformance()
        {
            QualitySettings.shadowCascades = Mathf.Min(QualitySettings.shadowCascades, 2);
            QualitySettings.shadowDistance = Mathf.Min(QualitySettings.shadowDistance, 120f);
            QualitySettings.antiAliasing = 0;
        }

        public static void Install()
        {
            TunePerformance();
            var c = Camera.main;
            if (c == null) return;
            if (c.GetComponent<PainterlyPostFX>() == null) c.gameObject.AddComponent<PainterlyPostFX>();
            if (c.GetComponent<LookPresets>() == null) c.gameObject.AddComponent<LookPresets>();
            if (c.GetComponent<LightTuner>() == null) c.gameObject.AddComponent<LightTuner>();
        }
    }
}
