using System.Collections.Generic;
using Antjam.Audio;
using Antjam.Core;
using Antjam.Flight;
using Antjam.Level;
using Antjam.Wind;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Antjam.EditorTools
{
    /// <summary>
    /// Açık sahnedeki çukuru yeniden boyutlandırır:
    /// - Yatay (genişlik) ×Wide: PitGenerator taban/ağız/göl yarıçapları, Lake, girdap halkası, enkaz alanı, dönen çizgiler.
    /// - Dikey (yükseklik) ×Tall: çukur yüksekliği, çıkış yüksekliği, rüzgâr/ses alanının yüksekliği, enkazın yükseklik aralığı.
    /// - Çukura elle yerleştirilmiş her şey (hub platformları, tezgâhlar, ağaçlar, rüzgâr hacimleri) aynı oranlarla taşınır:
    ///   eksenden dışarı ×Wide, zeminin üstündeki yüksekliği ×Tall. Duvardakiler duvarda, zemindekiler zeminde kalır.
    ///   Böylece hub'lar arası mesafe ve oyunun süresi uzar.
    /// Undo ile geri alınabilir. Batchmode: -executeMethod Antjam.EditorTools.PitWidenTool.ResizeSandboxEmirBatch
    /// </summary>
    public static class PitWidenTool
    {
        public const float Wide = 1.3f;
        public const float Tall = 1.5f;

        [MenuItem("Antjam/Çukuru büyüt (genişlik %30, yükseklik %50) — açık sahne")]
        static void ResizeMenu()
        {
            if (!EditorUtility.DisplayDialog("Çukuru büyüt",
                    "Açık sahnedeki çukur %30 genişletilecek ve %50 uzatılacak; hub'lar ve içindeki her şey buna göre taşınacak. Undo ile geri alınabilir. Devam?",
                    "Büyüt", "Vazgeç"))
                return;
            string report = Resize(Wide, Tall);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[PitWidenTool] " + report);
        }

        public static void ResizeSandboxEmirBatch()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Sandbox/Emir/Sandbox_Emir.unity");
            string report = Resize(Wide, Tall);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[PitWidenTool] " + report);
        }

        public static string Resize(float k, float kh)
        {
            var pit = Object.FindAnyObjectByType<PitGenerator>();
            if (pit == null) return "PitGenerator bulunamadı, hiçbir şey değişmedi.";
            Vector3 axis = pit.transform.position;
            var log = new List<string>();
            const string undo = "Çukuru büyüt";

            float oldBottom = pit.bottomRadius, oldTop = pit.topRadius, oldLake = pit.lakeRadius, oldHeight = pit.height;

            // --- Ölçülen bileşenler ---
            Undo.RecordObject(pit, undo);
            pit.bottomRadius *= k; pit.topRadius *= k; pit.lakeRadius *= k; pit.height *= kh;
            log.Add($"Pit: taban {oldBottom}→{pit.bottomRadius}, ağız {oldTop}→{pit.topRadius}, göl {oldLake}→{pit.lakeRadius}, yükseklik {oldHeight}→{pit.height}");

            foreach (var lake in Object.FindObjectsByType<Lake>(FindObjectsInactive.Include))
            { Undo.RecordObject(lake, undo); lake.radius *= k; }

            foreach (var f in Object.FindObjectsByType<WindField>(FindObjectsInactive.Include))
            {
                Undo.RecordObject(f, undo);
                f.coreRadius *= k; f.updraftRingWidth *= k; f.pitHeight *= kh;
                log.Add($"WindField: çekirdek → {f.coreRadius}, halka genişliği → {f.updraftRingWidth}, yükseklik → {f.pitHeight}");
            }
            foreach (var a in Object.FindObjectsByType<WindAudio>(FindObjectsInactive.Include))
            { Undo.RecordObject(a, undo); a.pitHeight *= kh; }
            foreach (var d in Object.FindObjectsByType<DebrisField>(FindObjectsInactive.Include))
            {
                Undo.RecordObject(d, undo);
                d.minRadius *= k; d.maxRadius *= k; d.minHeight *= kh; d.maxHeight *= kh;
            }
            foreach (var v in Object.FindObjectsByType<VortexSwirlLines>(FindObjectsInactive.Include))
            { Undo.RecordObject(v, undo); v.minRadius *= k; v.maxRadius *= k; }
            foreach (var gm in Object.FindObjectsByType<GameManager>(FindObjectsInactive.Include))
            {
                Undo.RecordObject(gm, undo);
                float old = gm.exitHeight;
                gm.exitHeight *= kh;
                log.Add($"Çıkış yüksekliği {old}→{gm.exitHeight}");
            }

            // --- Elle yerleştirilmiş objeleri taşı ---
            int moved = 0;
            var scene = EditorSceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
                moved += Move(root.transform, axis, k, kh, pit, oldBottom, oldLake);
            log.Add($"Taşınan obje: {moved}");

            pit.Generate();
            return string.Join(" | ", log);
        }

        /// <summary>Kendi başına konumlu objeyi taşır; boş kapsayıcıların (Ledges, Trees...) çocuklarına iner.</summary>
        static int Move(Transform t, Vector3 axis, float k, float kh, PitGenerator pit, float oldBottom, float oldLake)
        {
            if (IsSystem(t)) return 0;
            if (IsContainer(t))
            {
                int n = 0;
                foreach (Transform c in t) n += Move(c, axis, k, kh, pit, oldBottom, oldLake);
                return n;
            }

            Vector3 p = t.position;
            Vector3 off = new Vector3(p.x - axis.x, 0f, p.z - axis.z);
            float r = off.magnitude;
            float localY = p.y - axis.y;

            Vector3 np = axis + off * k;
            float oldFloor = OldFloorHeight(pit, r, oldBottom, oldLake);
            float newFloor = pit.FloorHeight(r * k);
            if (localY < 12f && Mathf.Abs(localY - oldFloor) < 4f)
                np.y = axis.y + newFloor + (localY - oldFloor);  // zemin objesi: zeminde kalsın
            else
                np.y = axis.y + localY * kh;                      // duvar / hub / ağız: yüksekliği uzasın

            if ((np - p).sqrMagnitude < 0.0001f) return 0;
            Undo.RecordObject(t, "Çukuru büyüt");
            t.position = np;
            return 1;
        }

        static float OldFloorHeight(PitGenerator pit, float r, float oldBottom, float oldLake)
        {
            // PitGenerator.FloorHeight'ın eski yarıçaplarla hali
            if (r < oldLake)
            {
                float t = r / oldLake;
                return Mathf.Lerp(-pit.lakeDepth, -0.4f, t * t);
            }
            float s = Mathf.Clamp01((r - oldLake) / 7f);
            return Mathf.Lerp(-0.4f, pit.shoreHeight, Mathf.SmoothStep(0, 1, s)) + Mathf.Max(0, r - oldBottom + 6f) * 0.25f;
        }

        static bool IsSystem(Transform t)
        {
            var light = t.GetComponent<Light>();
            return t.GetComponent<PitGenerator>() || t.GetComponent<Lake>() || t.GetComponent<WindField>()
                || t.GetComponent<DebrisField>() || t.GetComponent<VortexSwirlLines>() || t.GetComponent<Camera>()
                || (light != null && light.type == LightType.Directional)
                || t.GetComponent<GameManager>() || t.GetComponent<KiwiController>() || t.GetComponent<CameraRig>()
                || t.GetComponent<GameHUD>() || t.GetComponent<WindParticles>() || t.GetComponent<WindAudio>();
        }

        /// <summary>Sadece Transform'u olan, çocuklu boş obje (gruplama için).</summary>
        static bool IsContainer(Transform t)
        {
            if (t.childCount == 0) return false;
            return t.GetComponents<Component>().Length == 1 && !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject);
        }
    }
}
