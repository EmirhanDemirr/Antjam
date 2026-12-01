using Antjam.Core;
using Antjam.Flight;
using Antjam.Wind;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Ara ara çukurun yukarısından, alev topu gibi yanan "meteor kiwiler" düşer (sadece görsel,
    /// oyuncuya çarpmaz). Girdabın başka kiwileri de yuttuğunu gösterir.
    /// Oyun sahnesi açılınca kendiliğinden kurulur (GameManager olan sahnelerde).
    /// Kiwi modeli olarak GameManager.player1VisualPrefab (KiwiVisual) kullanılır.
    /// </summary>
    public class FallingKiwis : MonoBehaviour
    {
        [Header("Sıklık")]
        public float minInterval = 4f;
        public float maxInterval = 8f;
        public int maxAlive = 4;
        [Tooltip("Oyun başladıktan sonra ilk meteorun gelme süresi (sn)")]
        public float firstDelay = 5f;

        [Header("Konum (oyuncuya göre)")]
        [Tooltip("Oyuncunun bu kadar üstünden başlar (m)")]
        public float minStartAbove = 70f, maxStartAbove = 110f;
        [Tooltip("Oyuncudan yatay uzaklık (m): çok yakın geçip görüşü kapatmasın, çok uzak da kalmasın")]
        public float minSide = 18f, maxSide = 55f;
        [Tooltip("Oyuncunun bu kadar altına inince yok olur (m)")]
        public float endBelow = 70f;

        [Header("Düşüş")]
        public float fallSpeed = 32f;
        [Tooltip("Girdap yönünde dönerek düşme hızı (derece/sn)")]
        public float swirl = 10f;
        public float tumble = 260f;

        GameManager game;
        KiwiController player;
        float timer;
        int alive;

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
            if (FindAnyObjectByType<FallingKiwis>() != null) return;
            var gm = FindAnyObjectByType<GameManager>();
            if (gm == null || gm.player1VisualPrefab == null) return;
            new GameObject("[FX] FallingKiwis").AddComponent<FallingKiwis>();
        }

        void Start()
        {
            game = FindAnyObjectByType<GameManager>();
            player = FindAnyObjectByType<KiwiController>();
            timer = firstDelay;
        }

        void Update()
        {
            if (game == null || player == null) return;
            if (game.CurrentState == GameManager.State.Ending || game.CurrentState == GameManager.State.Intro) return;

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Random.Range(minInterval, maxInterval);
            if (alive < maxAlive) Spawn();
        }

        void Spawn()
        {
            Vector3 p = player.transform.position;
            Vector3 center = WindField.Instance != null ? WindField.Instance.Center : new Vector3(0f, p.y - 50f, 0f);
            float pitTop = WindField.Instance != null ? center.y + WindField.Instance.pitHeight + 30f : float.MaxValue;

            // Oyuncunun önünde/yanında bir nokta: kameranın gördüğü tarafa daha çok düşsün
            Vector3 fwd = Camera.main != null ? Camera.main.transform.forward : player.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            float ang = Random.Range(-75f, 75f);
            Vector3 dir = Quaternion.Euler(0f, ang, 0f) * fwd;
            Vector3 start = p + dir * Random.Range(minSide, maxSide);
            start.y = Mathf.Min(p.y + Random.Range(minStartAbove, maxStartAbove), pitTop);
            if (start.y < p.y + 20f) start.y = p.y + 20f;

            var go = Instantiate(game.player1VisualPrefab, start, Random.rotation);
            go.name = "MeteorKiwi";
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            var look = KiwiLook.Apply(go.transform);
            if (look != null) look.flying = 0.3f;

            MeteorFx.Attach(go.transform, 1f, 1f);
            var m = go.AddComponent<MeteorKiwi>();
            m.Init(this, center, p.y - endBelow, fallSpeed, swirl, tumble);
            alive++;
        }

        internal void OnMeteorGone() { alive = Mathf.Max(0, alive - 1); }
    }
}
