using Antjam.Flight;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Suda olduğumuz belli olsun:
    /// - Kamera su yüzeyinin altına girince ekran koyu, soğuk bir renge bürünür ve kenarlar kararır.
    /// - Kiwi suda yüzerken (kamera üstte olsa bile) ekran hafifçe kararır.
    /// Geçişler yumuşaktır. HUD'un arkasında çizilir, yazıları kapatmaz.
    /// Göl olan sahnelerde kendiliğinden kurulur.
    /// </summary>
    public class UnderwaterFx : MonoBehaviour
    {
        [Header("Kamera su altındayken")]
        public Color underwaterTint = new Color(0.02f, 0.08f, 0.12f, 1f);
        [Range(0f, 1f)] public float underwaterAlpha = 0.62f;
        [Range(0f, 1f)] public float underwaterVignette = 0.85f;

        [Header("Kiwi suda yüzerken")]
        // Yüzerken ortam kararmasın (göl zaten koyu; StylePostFX'in vinyeti de var). Sadece çok hafif kenar.
        [Range(0f, 1f)] public float swimmingAlpha = 0f;
        [Range(0f, 1f)] public float swimmingVignette = 0.15f;

        [Tooltip("Geçiş hızı (1/sn)")]
        public float fadeSpeed = 4f;

        KiwiController kiwi;
        float tint, vignette;
        static Texture2D white, vignetteTex;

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
            if (Lake.Instance == null || FindAnyObjectByType<UnderwaterFx>() != null) return;
            new GameObject("[FX] Underwater").AddComponent<UnderwaterFx>();
        }

        void Start()
        {
            kiwi = FindAnyObjectByType<KiwiController>();
        }

        void Update()
        {
            var cam = Camera.main;
            bool camUnder = cam != null && Lake.IsInWater(cam.transform.position);
            bool swimming = kiwi != null && kiwi.CurrentMode == KiwiController.Mode.Water;

            float targetTint = camUnder ? underwaterAlpha : swimming ? swimmingAlpha : 0f;
            float targetVig = camUnder ? underwaterVignette : swimming ? swimmingVignette : 0f;
            float step = fadeSpeed * Time.unscaledDeltaTime;
            tint = Mathf.MoveTowards(tint, targetTint, step);
            vignette = Mathf.MoveTowards(vignette, targetVig, step);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (tint <= 0.001f && vignette <= 0.001f) return;
            GUI.depth = 100; // HUD'un (depth 0) arkasında kalsın
            var full = new Rect(0, 0, Screen.width, Screen.height);
            var prev = GUI.color;

            // Su altında hafif dalgalanma: renk yoğunluğu nefes alır gibi değişir
            float wobble = 1f + Mathf.Sin(Time.time * 1.7f) * 0.04f;

            var c = underwaterTint;
            c.a = Mathf.Clamp01(tint * wobble);
            GUI.color = c;
            GUI.DrawTexture(full, White());

            var v = Color.black;
            v.a = vignette;
            GUI.color = v;
            GUI.DrawTexture(full, Vignette());

            GUI.color = prev;
        }

        static Texture2D White()
        {
            if (white == null)
            {
                white = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
                white.SetPixel(0, 0, Color.white);
                white.Apply();
            }
            return white;
        }

        static Texture2D Vignette()
        {
            if (vignetteTex != null) return vignetteTex;
            const int size = 128;
            vignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "UnderwaterVignette",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f; // köşe = 1
                    float a = Mathf.SmoothStep(0.25f, 1f, r);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            vignetteTex.SetPixels(px);
            vignetteTex.Apply();
            return vignetteTex;
        }
    }
}
