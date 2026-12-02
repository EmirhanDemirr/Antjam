using Antjam.Level;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Core
{
    /// <summary>
    /// Kamera göl yüzeyini kesince ekranı su üstü / su altı diye ikiye böler (stilize su altı görünümü):
    /// alt kısım turkuaz, derinlik sisi, kostik ışık ağı, ışık huzmeleri, dalgalanma; arada parlak su çizgisi.
    /// Göl olan sahnelerde ana kameraya kendiliğinden eklenir. Kamera sudan uzaktayken hiç işlem yapmaz.
    /// Yüzerken kamera su seviyesine iner (CameraRig.waterlineCamera) ve bu görünüm oluşur.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class UnderwaterPostFX : MonoBehaviour
    {
        [Header("Renk")]
        public Color shallow = new Color(0.27f, 0.78f, 0.72f);
        public Color deep = new Color(0.03f, 0.2f, 0.26f);
        [Tooltip("Su çizgisinin rengi (alfa = yoğunluk)")]
        public Color lineColor = new Color(0.92f, 1f, 1f, 0.9f);

        [Header("Su altı")]
        public float fogDensity = 0.07f;
        [Range(0f, 2f)] public float causticStrength = 0.6f;
        public float causticScale = 0.9f;
        [Range(0f, 1f)] public float rayStrength = 0.35f;
        [Tooltip("Görüntü dalgalanması")]
        [Range(0f, 0.02f)] public float distort = 0.004f;
        [Tooltip("Su çizgisi kalınlığı (piksel)")]
        public float lineWidth = 2.5f;

        Camera cam;
        Material mat;
        readonly Vector3[] corners = new Vector3[4];

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            cam.depthTextureMode |= DepthTextureMode.Depth;
            // Emir'in IMGUI su altı karartması bu efektle üst üste binmesin
            var old = FindAnyObjectByType<UnderwaterFx>();
            if (old != null) { old.underwaterAlpha = 0f; old.underwaterVignette = Mathf.Min(old.underwaterVignette, 0.25f); }
        }

        bool EnsureMaterial()
        {
            if (mat != null) return true;
            var sh = Resources.Load<Shader>("Antjam/UnderwaterPostFX");
            if (sh == null || !sh.isSupported) return false;
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            var lake = Lake.Instance;
            if (lake == null || cam == null || !EnsureMaterial()) { Graphics.Blit(src, dst); return; }
            float waterY = Lake.SurfaceY;
            Vector3 c = lake.transform.position;
            Vector3 camPos = transform.position;
            float horiz = new Vector2(camPos.x - c.x, camPos.z - c.z).magnitude;
            // Kamera suya yakın değilse dokunma (ucuz)
            if (camPos.y - waterY > 1.2f || horiz > lake.radius + 10f) { Graphics.Blit(src, dst); return; }

            cam.CalculateFrustumCorners(new Rect(0, 0, 1, 1), cam.farClipPlane, Camera.MonoOrStereoscopicEye.Mono, corners);
            // Sıra: sol-alt, sol-üst, sağ-üst, sağ-alt (görünüm uzayı) → dünya yönleri
            mat.SetVector("_RayBL", transform.TransformVector(corners[0]));
            mat.SetVector("_RayTL", transform.TransformVector(corners[1]));
            mat.SetVector("_RayTR", transform.TransformVector(corners[2]));
            mat.SetVector("_RayBR", transform.TransformVector(corners[3]));
            mat.SetFloat("_Near01", cam.nearClipPlane / cam.farClipPlane);
            mat.SetFloat("_WaterY", waterY);
            mat.SetVector("_LakeCenter", new Vector4(c.x, c.y, c.z, lake.radius + 6f));
            mat.SetColor("_TintShallow", shallow);
            mat.SetColor("_TintDeep", deep);
            mat.SetColor("_LineColor", lineColor);
            mat.SetFloat("_FogDensity", fogDensity);
            mat.SetFloat("_CausticStrength", causticStrength);
            mat.SetFloat("_CausticScale", causticScale);
            mat.SetFloat("_RayStrength", rayStrength);
            mat.SetFloat("_Distort", distort);
            mat.SetFloat("_LineWidth", lineWidth);
            Graphics.Blit(src, dst, mat);
        }

        void OnDisable() { if (mat != null) Destroy(mat); }

        // ------------------------------------------------------------ Otomatik kurulum
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Install();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => Install();

        public static void Install()
        {
            if (Lake.Instance == null) return;
            var c = Camera.main;
            if (c != null && c.GetComponent<UnderwaterPostFX>() == null) c.gameObject.AddComponent<UnderwaterPostFX>();
        }
    }
}
