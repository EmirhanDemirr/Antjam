using System.Linq;
using Antjam.Core;
using Antjam.Flight;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Level
{
    /// <summary>
    /// Sıradaki hub'ı belirler: son checkpoint'ten daha yukarıdaki en alçak tezgâh.
    /// Ekranda arayüz çizmez; HubBeacon bu bilgiyi okur ve sıradaki hub kameranın görüş alanındayken
    /// nefes alır gibi yavaşça parlayıp söner.
    /// Oyun sahnesinde kendiliğinden kurulur.
    /// </summary>
    public class HubWaypoint : MonoBehaviour
    {
        /// <summary>Sıradaki hub (yoksa null: tüm tezgâhlar geçildi ya da oyun oynanmıyor).</summary>
        public static Workbench Next { get; private set; }

        GameManager game;
        KiwiController kiwi;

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
            Next = null;
            if (FindAnyObjectByType<GameManager>() == null || FindAnyObjectByType<HubWaypoint>() != null) return;
            new GameObject("[Logic] HubWaypoint").AddComponent<HubWaypoint>();
        }

        void Start()
        {
            game = FindAnyObjectByType<GameManager>();
            kiwi = FindAnyObjectByType<KiwiController>();
        }

        void Update()
        {
            Next = null;
            if (game == null || kiwi == null) return;
            // Kanat takılıyken, oyun oynanırken
            if (game.CurrentState != GameManager.State.Play || kiwi.Design == null) return;

            float fromY = game.Checkpoint != null ? game.Checkpoint.transform.position.y : kiwi.transform.position.y;
            Next = Workbench.All
                .Where(w => w != null && w.transform.position.y > fromY + 3f)
                .OrderBy(w => w.transform.position.y)
                .FirstOrDefault();
        }

        void OnDestroy()
        {
            Next = null;
        }
    }
}
