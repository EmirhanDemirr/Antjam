using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Antjam.EditorTools
{
    /// <summary>
    /// Maya'da düzenlenen Kiwi.fbx'i (iskelet + boyanmış deri ağırlıkları) bütün kuşların modeli yapar:
    /// KiwiVisual içindeki "Birdie"yi bu FBX'in örneğiyle değiştirir (aynı boy, aynı ayak hizası),
    /// M_Birdie materyalini atar, kanat takma noktalarını kanat kemiklerine taşır.
    /// FBX'i Maya'dan tekrar çıkarıp üstüne yazarsanız prefab otomatik güncellenir (iç içe prefab örneği).
    /// </summary>
    public static class KiwiFbxSwap
    {
        const string FbxPath = "Assets/_Project/Art/Models/Birdie/Kiwi.fbx";
        const string MatPath = "Assets/_Project/Art/Models/Birdie/M_Birdie.mat";
        const string VisualPrefab = "Assets/_Project/Prefabs/KiwiVisual.prefab";
        const string Marker = "Temp/antjam_swap_kiwi_fbx";

        [MenuItem("Antjam/Kuşları Kiwi.fbx ile Değiştir")]
        public static void Swap()
        {
            var mi = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (mi == null) { Debug.LogError("[KiwiFbx] FBX bulunamadı: " + FbxPath); return; }
            bool dirty = false;
            if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
            if (mi.animationType != ModelImporterAnimationType.Generic) { mi.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (dirty) mi.SaveAndReimport();

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            var prefab = PrefabUtility.LoadPrefabContents(VisualPrefab);
            try
            {
                // Hedef yerleşim: önceki Birdie (yoksa eski kiwi boyu)
                float targetBottom = -0.39f, targetHeight = 0.989f;
                var old = prefab.transform.Find("Birdie");
                // Zaten Kiwi.fbx örneğiyse silip yeniden kurma: FBX üstüne yazılınca örnek kendiliğinden güncellenir,
                // yeniden kurmak obje kimliklerini değiştirir ve sahnelerdeki kemik pozları (ör. menü) kaybolur.
                bool reuse = old != null && PrefabUtility.IsAnyPrefabInstanceRoot(old.gameObject)
                             && AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject)) == FbxPath;
                if (reuse)
                {
                    var smrR = old.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (smrR != null && mat != null) smrR.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, smrR.sharedMesh.subMeshCount)).ToArray();
                    var h = prefab.transform.Find("Harness");
                    if (h != null) Object.DestroyImmediate(h.gameObject);
                    PrefabUtility.SaveAsPrefabAsset(prefab, VisualPrefab);
                    Debug.Log("[KiwiFbx] Kiwi.fbx örneği korunarak güncellendi.");
                    return;
                }
                if (old != null)
                {
                    var oldSmr = old.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (oldSmr != null && oldSmr.sharedMesh != null && !PrefabUtility.IsPartOfPrefabInstance(old))
                    {
                        var wb = WorldBounds(oldSmr.transform, oldSmr.sharedMesh.bounds, prefab.transform);
                        targetBottom = wb.min.y; targetHeight = wb.size.y;
                    }
                    else if (PrefabUtility.IsPartOfPrefabInstance(old))
                    {
                        var smr0 = old.GetComponentInChildren<SkinnedMeshRenderer>();
                        if (smr0 != null) { var wb = WorldBounds(smr0.transform, smr0.sharedMesh.bounds, prefab.transform); targetBottom = wb.min.y; targetHeight = wb.size.y; }
                    }
                    Object.DestroyImmediate(old.gameObject);
                }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, prefab.transform);
                inst.name = "Birdie";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;

                var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
                if (smr == null) { Debug.LogError("[KiwiFbx] FBX'te SkinnedMeshRenderer yok (deri bağlanmamış olabilir)."); return; }
                if (mat != null) smr.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, smr.sharedMesh.subMeshCount)).ToArray();
                smr.updateWhenOffscreen = false;

                // Boy ve ayak hizası
                var nb = WorldBounds(smr.transform, smr.sharedMesh.bounds, prefab.transform);
                float s = targetHeight / Mathf.Max(0.0001f, nb.size.y);
                inst.transform.localScale = Vector3.one * s;
                nb = WorldBounds(smr.transform, smr.sharedMesh.bounds, prefab.transform);
                inst.transform.localPosition = new Vector3(-nb.center.x, targetBottom - nb.min.y, 0f);

                // Kanat takma noktaları: kanat kemiklerinin biraz dışı (taraf, konuma göre)
                Transform Deep(Transform r, string n) { if (r.name == n) return r; foreach (Transform c in r) { var f = Deep(c, n); if (f != null) return f; } return null; }
                var wl = Deep(inst.transform, "Bone_Wing_L");
                var wr = Deep(inst.transform, "Bone_Wing_R");
                var pl = prefab.transform.Find("WingPivot_L");
                var pr = prefab.transform.Find("WingPivot_R");
                if (wl != null && wr != null && pl != null && pr != null)
                {
                    Vector3 a = prefab.transform.InverseTransformPoint(wl.position), b = prefab.transform.InverseTransformPoint(wr.position);
                    Vector3 left = a.x < b.x ? a : b, right = a.x < b.x ? b : a;
                    pl.localPosition = left + Vector3.left * 0.02f;
                    pr.localPosition = right + Vector3.right * 0.02f;
                }
                // Eski gri koşum takımı küpü yeni modelde gövdeden taşıyor: kaldırıldı
                var harness = prefab.transform.Find("Harness");
                if (harness != null) Object.DestroyImmediate(harness.gameObject);

                PrefabUtility.SaveAsPrefabAsset(prefab, VisualPrefab);
                Debug.Log($"[KiwiFbx] KiwiVisual artık Kiwi.fbx kullanıyor (ölçek {s:0.000}, {smr.bones.Length} kemik).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Mesh sınırlarının (8 köşe) hedef uzaydaki eksen hizalı kutusu.</summary>
        static Bounds WorldBounds(Transform meshTr, Bounds local, Transform space)
        {
            var bb = new Bounds(space.InverseTransformPoint(meshTr.TransformPoint(local.min)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? local.min.x : local.max.x, (i & 2) == 0 ? local.min.y : local.max.y, (i & 4) == 0 ? local.min.z : local.max.z);
                bb.Encapsulate(space.InverseTransformPoint(meshTr.TransformPoint(c)));
            }
            return bb;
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
                Swap();
            };
        }
    }
}
