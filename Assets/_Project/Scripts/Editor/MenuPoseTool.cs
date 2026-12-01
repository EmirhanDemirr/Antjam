using Antjam.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Antjam.EditorTools
{
    /// <summary>
    /// Menü kiwisini elle konumlamak için: MainMenu sahnesini açar, kiwiyi seçer, Scene görünümünde ona odaklanır.
    /// Game görünümü (play'e basmadan) menünün gerçek kadrajını ve butonlarını gösterir.
    /// Kiwiyi taşı/döndür; rig parçaları (Leg_L/R, Foot_L/R, Head, Beak...) kiwinin altında, onları da döndürebilirsin.
    /// Bittiğinde sahneyi kaydet (Ctrl+S).
    /// </summary>
    public static class MenuPoseTool
    {
        const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string AutoOpenMarker = "Temp/antjam_open_menu_pose";

        [MenuItem("Antjam/Menü Kiwisini Konumla")]
        public static void Open()
        {
            // Play moddaysa önce çık, edit moda dönünce aç
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged -= OpenAfterPlay;
                EditorApplication.playModeStateChanged += OpenAfterPlay;
                EditorApplication.isPlaying = false;
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var menu = Object.FindAnyObjectByType<MainMenu>();
            if (menu == null || menu.kiwi == null) { Debug.LogWarning("[MenuPoseTool] MainMenu ya da kiwi bulunamadı."); return; }

            if (!menu.manualPose)
            {
                Undo.RecordObject(menu, "Elle konumlama");
                menu.manualPose = true;
            }
            // İlk kez: kiwiyi şu ana kadar koddan gelen bakış açısına koy (sıfırdan başlamasın)
            if (Quaternion.Angle(menu.kiwi.rotation, Quaternion.identity) < 0.5f)
            {
                Undo.RecordObject(menu.kiwi, "Menü kiwisi başlangıç pozu");
                menu.kiwi.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(menu.kiwiPitch, menu.kiwiYaw, 0f));
                EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            }

            Selection.activeTransform = menu.kiwi;
            EditorGUIUtility.PingObject(menu.kiwi);
            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                sv.Focus();
                sv.FrameSelected();
            }
            // Game görünümünü de öne getir: kadraj orada
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            if (sv != null) sv.Focus();
            Debug.Log("[MenuPoseTool] Kiwiyi Scene görünümünde taşı/döndür; Game görünümü menü kadrajını gösterir. " +
                      "Rig parçaları kiwinin altında. Bitince Ctrl+S.");
        }

        /// <summary>Claude'un bıraktığı işaret dosyası varsa derleme sonrası bir kez otomatik açar.</summary>
        static void OpenAfterPlay(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= OpenAfterPlay;
            EditorApplication.delayCall += Open;
        }

        /// <summary>
        /// Claude'un bıraktığı işaret dosyasını izler (derleme gerekmeden, saniyede bir kontrol):
        /// dosya belirince bir kez açar. Play modda da çalışır (önce play'den çıkar).
        /// </summary>
        [InitializeOnLoadMethod]
        static void WatchMarker()
        {
            double next = 0;
            EditorApplication.update += () =>
            {
                if (EditorApplication.timeSinceStartup < next) return;
                next = EditorApplication.timeSinceStartup + 1.0;
                if (!System.IO.File.Exists(AutoOpenMarker)) return;
                System.IO.File.Delete(AutoOpenMarker);
                Open();
            };
        }
    }
}
