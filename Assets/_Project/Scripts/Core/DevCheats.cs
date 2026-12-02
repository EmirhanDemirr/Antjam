using System.Linq;
using Antjam.Flight;
using Antjam.Level;
using Antjam.UI;
using Antjam.Wings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Antjam.Core
{
    /// <summary>
    /// (Emirhan) Geliştirici kısayolları (F4 sınırsız malzeme Inventory'de):
    ///  - F5: sınırsız kanat. Kanat yoksa varsayılan kanat takılır, kırıksa onarılır; açıkken hasar yok, çırpma bitmez.
    ///  - F6: en yukarıdaki tezgâha (checkpoint) ışınlan. Oraya değince GameManager onu checkpoint olarak kaydeder.
    /// Sahneye dokunmaz: GameManager olan her sahnede kendini kurar.
    /// </summary>
    public class DevCheats : MonoBehaviour
    {
        GameManager game;
        KiwiController kiwi;
        GUIStyle tagStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Install();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Install();

        static void Install()
        {
            var gm = FindAnyObjectByType<GameManager>();
            if (gm == null || gm.GetComponent<DevCheats>() != null) return;
            gm.gameObject.AddComponent<DevCheats>();
        }

        void Start()
        {
            game = GetComponent<GameManager>();
            kiwi = FindAnyObjectByType<KiwiController>();
        }

        bool Playing => game != null && kiwi != null && game.CurrentState == GameManager.State.Play;

        void Update()
        {
            if (kiwi == null) kiwi = FindAnyObjectByType<KiwiController>();
            if (!Playing) return;

            if (Input.GetKeyDown(KeyCode.F5))
            {
                KiwiController.UnlimitedWings = !KiwiController.UnlimitedWings;
                if (KiwiController.UnlimitedWings)
                {
                    if (kiwi.Design == null) kiwi.EquipWings(WingDesign.Default());
                    else if (kiwi.WingsBroken) kiwi.RepairWings();
                }
                if (game.hud != null) game.hud.ShowMessage(KiwiController.UnlimitedWings ? "Sınırsız kanat: AÇIK" : "Sınırsız kanat: KAPALI", 2f);
            }

            if (Input.GetKeyDown(KeyCode.F6))
            {
                var top = Workbench.All.Where(w => w != null).OrderByDescending(w => w.transform.position.y).FirstOrDefault();
                if (top != null)
                {
                    kiwi.Teleport(top.SpawnPosition, top.SpawnYaw);
                    if (game.hud != null) game.hud.ShowMessage("En üst checkpoint'e ışınlandın", 2f);
                }
            }
        }

        void OnGUI()
        {
            if (!KiwiController.UnlimitedWings || !Playing) return;
            UIKit.Begin();
            if (tagStyle == null) tagStyle = new GUIStyle(UIKit.Small) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            // F4 etiketinin (sol alt) hemen üstünde
            var tag = new Rect(120f, UIKit.RefH - 184f, 240f, 28f);
            UIKit.Round(tag, new Color(1f, 1f, 1f, 0.9f), 14f);
            UIKit.Print(tag, "SINIRSIZ KANAT · F5", tagStyle, Color.black, false);
        }
    }
}
