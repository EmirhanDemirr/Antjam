using Antjam.Core;
using Antjam.Flight;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Girişte göle düşen kiwimiz: düşüşün başında normal, sonra meteor efekti yavaş yavaş
    /// belirginleşir (alfa 0 → 1). Göle girip giriş bitince efekt hızla söner.
    /// Final sahnesindeki PLAYER 1 kiwisine eklenmez.
    /// Oyun sahnesi açılınca kendiliğinden kurulur.
    /// </summary>
    public class IntroMeteor : MonoBehaviour
    {
        [Tooltip("Düşüş başladıktan sonra efektin görünmeye başladığı an (sn)")]
        public float igniteDelay = 0.6f;
        [Tooltip("Efektin tam yoğunluğa ulaşma süresi (sn)")]
        public float igniteDuration = 2.6f;
        [Tooltip("Giriş bitince sönme süresi (sn)")]
        public float fadeOut = 0.4f;
        public float scale = 0.85f;

        GameManager game;
        MeteorFx fx;
        float t;
        bool introSeen;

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
            if (FindAnyObjectByType<GameManager>() == null) return;
            var kiwi = FindAnyObjectByType<KiwiController>();
            if (kiwi != null && kiwi.GetComponent<IntroMeteor>() == null) kiwi.gameObject.AddComponent<IntroMeteor>();
        }

        void Start()
        {
            game = FindAnyObjectByType<GameManager>();
            fx = MeteorFx.Attach(transform, 0f, scale);
        }

        void Update()
        {
            if (game == null || fx == null) return;

            if (game.CurrentState == GameManager.State.Intro)
            {
                if (!introSeen) { introSeen = true; t = 0f; fx.ClearTrails(); }
                t += Time.deltaTime;
                float k = Mathf.Clamp01((t - igniteDelay) / Mathf.Max(0.05f, igniteDuration));
                fx.intensity = Mathf.SmoothStep(0f, 1f, k);
            }
            else
            {
                fx.intensity = Mathf.MoveTowards(fx.intensity, 0f, Time.deltaTime / Mathf.Max(0.05f, fadeOut));
                // Giriş bir daha oynamaz; efekt söndükten sonra bileşeni kaldır
                if (introSeen && fx.intensity <= 0f)
                {
                    Destroy(fx.gameObject, 2f); // kuyruk kendi kendine solsun
                    Destroy(this);
                }
            }
        }
    }
}
