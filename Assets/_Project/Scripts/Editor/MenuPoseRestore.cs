using System.IO;
using Antjam.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Antjam.EditorTools
{
    /// <summary>
    /// Menü kiwisinin elle verilmiş kemik pozunu geri yükler. Kiwi.fbx prefab'a yeniden yerleşince
    /// sahnedeki kemik ayarları eski obje kimliklerinde kalmıştı; değerler sahne dosyasından okunup
    /// kemiğin dinlenme konumuna göre eşleştirildi (bacak/ayak/kanat/boyun/kafa).
    /// </summary>
    public static class MenuPoseRestore
    {
        const string ScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string Marker = "Temp/antjam_restore_menu_pose";

        static readonly (string bone, Quaternion rot)[] Pose =
        {
            ("Bone_Leg_L",     new Quaternion(0.32268438f, 0f, 0f, 0.9465066f)),
            ("Bone_Leg_R",     new Quaternion(0.31768656f, 0f, 0f, 0.94819576f)),
            ("Bone_Foot_L",    new Quaternion(0.4239148f, 0f, 0f, 0.9057021f)),
            ("Bone_Foot_R",    new Quaternion(0.39466137f, 0f, 0f, 0.91882664f)),
            ("Bone_Wing_L",    new Quaternion(-0.06620296f, 0.21530028f, -0.20023845f, 0.9535027f)),
            ("Bone_Neck",      new Quaternion(-0.59963524f, 0f, 0f, 0.80027354f)),
            ("Bone_Head",      new Quaternion(-0.63626117f, 0f, 0f, 0.7714737f)),
            ("Bone_HeadTop",   new Quaternion(-0.112964965f, 0f, 0f, 0.993599f)),
            ("Bone_HeadTop1",  new Quaternion(-0.112964965f, 0f, 0f, 0.993599f)),
        };

        [MenuItem("Antjam/Menü Kiwisinin Pozunu Geri Yükle")]
        public static void Restore()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[MenuPose] Önce Play'i durdurun."); return; }
            var active = EditorSceneManager.GetActiveScene();
            if (active.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            var menu = Object.FindAnyObjectByType<MainMenu>();
            if (menu == null || menu.kiwi == null) { Debug.LogWarning("[MenuPose] Menü kiwisi bulunamadı."); return; }

            int n = 0;
            foreach (var (bone, rot) in Pose)
            {
                var t = Deep(menu.kiwi, bone);
                if (t == null) continue;
                Undo.RecordObject(t, "Menü kiwisi pozu");
                t.localRotation = rot;
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                n++;
            }
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            EditorSceneManager.SaveScene(menu.gameObject.scene);
            Selection.activeTransform = menu.kiwi;
            Debug.Log($"[MenuPose] {n} kemiğin pozu geri yüklendi ve sahne kaydedildi.");
        }

        static Transform Deep(Transform r, string n)
        {
            if (r.name == n) return r;
            foreach (Transform c in r) { var f = Deep(c, n); if (f != null) return f; }
            return null;
        }

        [InitializeOnLoadMethod]
        static void Watch()
        {
            double next = 0;
            EditorApplication.update += () =>
            {
                if (EditorApplication.timeSinceStartup < next) return;
                next = EditorApplication.timeSinceStartup + 1.0;
                if (!File.Exists(Marker) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
                File.Delete(Marker);
                Restore();
            };
        }
    }
}
