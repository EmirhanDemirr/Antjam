using Antjam.Flight;
using Antjam.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Core
{
    /// <summary>
    /// Oyunun görsel imzası: kiwi kırmızı, dünya siyah-beyaz + kiwiye odaklı alan derinliği.
    /// Her sahne yüklendiğinde ana kameraya kendiliğinden eklenir (sahneye elle koymaya gerek yok).
    /// Seçici renk ton tabanlıdır: sahnede kiwi dışında doygun kırmızı bir şey kullanmayın.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class StylePostFX : MonoBehaviour
    {
        [Header("Alan derinliği")]
        public bool depthOfField = true;
        public Transform focusTarget;
        [Tooltip("Odak mesafesi etrafında net kalan bölge (m)")]
        public float focusRange = 7f;
        [Tooltip("1080p'de en fazla bulanıklık yarıçapı (piksel)")]
        public float maxBlur = 2f;

        [Header("Seçici kırmızı / siyah-beyaz")]
        public bool selectiveRed = false;
        [Range(0.01f, 0.15f)] public float hueWidth = 0.05f;
        [Range(0f, 1f)] public float minSaturation = 0.45f;
        [Tooltip("Kiwi kırmızısının doygunluk çarpanı (1 = olduğu gibi)")]
        [Range(1f, 2.5f)] public float redSaturation = 1.6f;
        [Tooltip("Kiwi kırmızısının parlaklık çarpanı (karanlıkta kahveye dönmesin)")]
        [Range(1f, 2f)] public float redBrightness = 1.3f;
        public float contrast = 1.25f;
        public float brightness = 0f;
        public float vignette = 0.18f;
        public float grain = 0.008f;

        Camera cam;
        Material mat;

        void OnEnable()
        {
            EnsureMaterial();
        }

        /// <summary>Materyal yoksa (ilk açılış ya da play modda kod yeniden derlenince) yeniden oluşturur.</summary>
        bool EnsureMaterial()
        {
            if (cam == null) cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
            if (mat != null) return true;
            var shader = Resources.Load<Shader>("Antjam/StylePostFX");
            if (shader == null || !shader.isSupported)
            {
                if (!warned) { Debug.LogWarning("[StylePostFX] Shader bulunamadı ya da desteklenmiyor — renk filtresi kapalı."); warned = true; }
                return false;
            }
            mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        bool warned;

        void Update()
        {
            // F9: filtreyi aç/kapa (karşılaştırma için; F3 artık kiwi dans partisi). F2 Fatih'in fare/klavye uçuş geçişi.
            if (Input.GetKeyDown(KeyCode.F9)) selectiveRed = !selectiveRed;
        }

        void OnDisable()
        {
            if (mat != null) Destroy(mat);
        }

        // Opak geometriden sonra, saydamlardan önce: halkalar/partiküller derinlik yazmadığı için bulanıklaşmasın.
        // Not: saydam objeler bu yüzden renk filtresinden geçmez, kendi renkleri gri olmalı.
        [ImageEffectOpaque]
        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!EnsureMaterial()) { Graphics.Blit(src, dst); return; }

            float focus = 10f;
            if (focusTarget != null) focus = Mathf.Max(0.5f, Vector3.Dot(focusTarget.position - transform.position, transform.forward));

            mat.SetFloat("_DofOn", depthOfField ? 1f : 0f);
            mat.SetFloat("_FocusDistance", focus);
            mat.SetFloat("_FocusRange", Mathf.Max(0.5f, focusRange));
            mat.SetFloat("_MaxBlur", maxBlur * src.height / 1080f);
            mat.SetFloat("_HueWidth", hueWidth);
            mat.SetFloat("_MinSat", minSaturation);
            mat.SetFloat("_ColorKeep", selectiveRed ? 1f : 0f);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Brightness", brightness);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Grain", grain);
            mat.SetFloat("_RedSat", redSaturation);
            mat.SetFloat("_RedBright", redBrightness);
            Graphics.Blit(src, dst, mat);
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

        /// <summary>Sahne başlangıcında açıkça çağrılır (statik abonelik yeniden derlemede kaybolabildiği için).</summary>
        public static void Install()
        {
            var c = Camera.main;
            if (c == null) return;
            var fx = c.GetComponent<StylePostFX>();
            if (fx == null) fx = c.gameObject.AddComponent<StylePostFX>();
            if (fx.focusTarget == null)
            {
                var kiwi = FindAnyObjectByType<KiwiController>();
                if (kiwi != null) fx.focusTarget = kiwi.transform;
                else
                {
                    var menu = FindAnyObjectByType<MainMenu>();
                    if (menu != null) { fx.selectiveRed = true; fx.focusTarget = menu.kiwi; fx.focusRange = 2.5f; }
                }
            }
        }
    }
}
