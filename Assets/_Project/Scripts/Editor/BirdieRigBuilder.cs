using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Antjam.EditorTools
{
    /// <summary>
    /// Yeni kuş modeli (Tripo OBJ, "Birdie") için iskelet kurar ve KiwiVisual prefab'ına yerleştirir.
    ///  - Kemikler: Hips → Spine → Neck → Head, Spine → Wing_L/R, Hips → Leg → Shin → Foot (L/R).
    ///  - Deri ağırlıkları vertex konumundan bölgesel olarak hesaplanır (bacak/ayak, kanat, kafa, gövde), yumuşak geçişli.
    ///  - KiwiVisual'daki eski parça model silinir; Birdie aynı boyda ve aynı ayak hizasında eklenir.
    ///    Oyuncu, NPC kiwiler, Usta Kiwi, düşen kiwiler, PLAYER 1 ve menü kiwisi hep KiwiVisual'ı kullandığı için hepsi değişir.
    ///  - Kanat takma noktaları (WingPivot_L/R) ve Harness yeni gövdeye göre taşınır.
    /// Tekrar çalıştırılabilir: Birdie'yi silip yeniden kurar.
    /// </summary>
    public static class BirdieRigBuilder
    {
        const string Dir = "Assets/_Project/Art/Models/Birdie";
        const string ObjPath = Dir + "/tripo_convert_1bb95194-5657-4ec8-868a-9b12b112c158.obj";
        const string AlbedoPath = Dir + "/tripo_image_1bb95194-5657-4ec8-868a-9b12b112c158_0_0.jpg";
        const string NormalPath = Dir + "/tripo_image_1bb95194-5657-4ec8-868a-9b12b112c158_0_3.jpg";
        const string MeshAssetPath = Dir + "/Birdie_Skinned.asset";
        const string MatPath = Dir + "/M_Birdie.mat";
        const string VisualPrefab = "Assets/_Project/Prefabs/KiwiVisual.prefab";
        const string AutoMarker = "Temp/antjam_build_birdie";

        static readonly string[] OldParts = { "Body", "Head", "Beak", "Eye_L", "Eye_R", "Leg_L", "Leg_R", "Foot_L", "Foot_R", "Birdie" };

        [InitializeOnLoadMethod]
        static void AutoRun()
        {
            if (!File.Exists(AutoMarker)) return;
            File.Delete(AutoMarker);
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Build(); };
        }

        [MenuItem("Antjam/Yeni Kuş Modelini Kur (Birdie)")]
        public static void Build()
        {
            // --- İçe aktarma ayarları
            var ti = AssetImporter.GetAtPath(NormalPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            var mi = AssetImporter.GetAtPath(ObjPath) as ModelImporter;
            if (mi == null) { Debug.LogError("[Birdie] OBJ bulunamadı: " + ObjPath); return; }
            if (!mi.isReadable || mi.importNormals != ModelImporterNormals.Import)
            {
                mi.isReadable = true;
                mi.importNormals = ModelImporterNormals.Import;
                mi.SaveAndReimport();
            }
            var src = AssetDatabase.LoadAllAssetsAtPath(ObjPath).OfType<Mesh>().FirstOrDefault();
            if (src == null) { Debug.LogError("[Birdie] OBJ içinde mesh yok."); return; }

            // --- Ölçüler (mesh uzayı)
            var verts = src.vertices;
            var b = src.bounds;
            float H = b.size.y, minY = b.min.y, cx = b.center.x;
            // Gaga hangi yönde? Kafa bandında daha uzağa uzanan taraf önü gösterir
            float zMax = -1e9f, zMin = 1e9f;
            foreach (var v in verts)
            {
                float h = (v.y - minY) / H;
                if (h > 0.6f && h < 0.72f) { zMax = Mathf.Max(zMax, v.z); zMin = Mathf.Min(zMin, v.z); }
            }
            float front = zMax >= -zMin ? 1f : -1f;
            // Bacak merkezleri: ince bacak bandındaki vertex ortalamaları
            Vector3 legLc = Vector3.zero, legRc = Vector3.zero; int nl = 0, nr = 0;
            foreach (var v in verts)
            {
                float h = (v.y - minY) / H;
                if (h < 0.08f || h > 0.18f) continue;
                if (v.x < cx) { legLc += v; nl++; } else { legRc += v; nr++; }
            }
            legLc = nl > 0 ? legLc / nl : new Vector3(cx - 0.08f * H, 0, -0.1f * H * front);
            legRc = nr > 0 ? legRc / nr : new Vector3(cx + 0.08f * H, 0, -0.1f * H * front);
            float bodyZ = -0.08f * H * front;

            Vector3 P(float x, float h, float z) => new Vector3(x, minY + h * H, z);

            // --- Prefab'ı aç, eski modelin boyunu ölç, eski parçaları sil
            var prefab = PrefabUtility.LoadPrefabContents(VisualPrefab);
            try
            {
            float oldMin = float.MaxValue, oldMax = float.MinValue;
            foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!OldParts.Contains(r.name)) continue;
                var bb = r.bounds;
                oldMin = Mathf.Min(oldMin, bb.min.y); oldMax = Mathf.Max(oldMax, bb.max.y);
            }
            var existing = prefab.transform.Find("Birdie");
            if (oldMin == float.MaxValue && existing != null)
            {
                // tekrar çalıştırma: eski parçalar yok, önceki Birdie'nin yerleşimini kullan
                oldMin = existing.localPosition.y + minY * existing.localScale.y;
                oldMax = oldMin + H * existing.localScale.y;
            }
            if (oldMin == float.MaxValue) { oldMin = -0.4f; oldMax = 0.6f; }
            float scale = (oldMax - oldMin) / H;
            foreach (var n in OldParts)
            {
                var c = prefab.transform.Find(n);
                if (c != null) Object.DestroyImmediate(c.gameObject);
            }

            // --- İskelet (mesh uzayında; kök önce kimlik dönüşümde, ölçek en sonda — bindpose ölçekten bağımsız)
            var root = new GameObject("Birdie");
            root.transform.SetParent(prefab.transform, false);
            var arm = new GameObject("Armature").transform; arm.SetParent(root.transform, false);
            Transform Bone(string name, Transform parent, Vector3 pos)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.position = pos; // kök kimlikte: dünya = mesh uzayı
                return t;
            }
            var hips = Bone("Bone_Hips", arm, P(cx, 0.30f, bodyZ));
            var spine = Bone("Bone_Spine", hips, P(cx, 0.46f, bodyZ));
            var neck = Bone("Bone_Neck", spine, P(cx, 0.58f, -0.03f * H * front));
            var head = Bone("Bone_Head", neck, P(cx, 0.68f, 0f));
            Bone("Bone_HeadTop", head, P(cx, 1f, 0.04f * H * front));
            var wingL = Bone("Bone_Wing_L", spine, P(cx - 0.21f * H, 0.50f, bodyZ));
            Bone("Bone_WingTip_L", wingL, P(cx - 0.35f * H, 0.40f, bodyZ));
            var wingR = Bone("Bone_Wing_R", spine, P(cx + 0.21f * H, 0.50f, bodyZ));
            Bone("Bone_WingTip_R", wingR, P(cx + 0.35f * H, 0.40f, bodyZ));
            var legL = Bone("Bone_Leg_L", hips, P(legLc.x, 0.22f, legLc.z));
            var shinL = Bone("Bone_Shin_L", legL, P(legLc.x, 0.13f, legLc.z));
            var footL = Bone("Bone_Foot_L", shinL, P(legLc.x, 0.035f, legLc.z));
            Bone("Bone_Toe_L", footL, P(legLc.x, 0f, legLc.z + 0.16f * H * front));
            var legR = Bone("Bone_Leg_R", hips, P(legRc.x, 0.22f, legRc.z));
            var shinR = Bone("Bone_Shin_R", legR, P(legRc.x, 0.13f, legRc.z));
            var footR = Bone("Bone_Foot_R", shinR, P(legRc.x, 0.035f, legRc.z));
            Bone("Bone_Toe_R", footR, P(legRc.x, 0f, legRc.z + 0.16f * H * front));

            var bones = new[] { hips, spine, neck, head, wingL, wingR, legL, shinL, footL, legR, shinR, footR };
            int iHips = 0, iSpine = 1, iNeck = 2, iHead = 3, iWingL = 4, iWingR = 5, iLegL = 6, iShinL = 7, iFootL = 8, iLegR = 9, iShinR = 10, iFootR = 11;

            // --- Ağırlıklar
            var weights = new BoneWeight[verts.Length];
            var acc = new Dictionary<int, float>();
            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                float h = (v.y - minY) / H;
                float ax = Mathf.Abs(v.x - cx) / H;
                bool left = v.x < cx;
                acc.Clear();
                void W(int bone, float w) { if (w > 0.001f) acc[bone] = (acc.TryGetValue(bone, out var o) ? o : 0f) + w; }

                float rest = 1f;
                // Bacak zinciri: ince bacaklar ve geniş ayaklar (gövde altı h≈0.2'de başlar)
                bool legZone = h < 0.215f && (ax < 0.16f || h < 0.07f);
                if (legZone)
                {
                    float wFoot = 1f - SS(0.035f, 0.075f, h);
                    float wShin = (1f - wFoot) * (1f - SS(0.12f, 0.16f, h));
                    float wLeg = (1f - wFoot - wShin) * (1f - SS(0.175f, 0.215f, h));
                    W(left ? iFootL : iFootR, wFoot);
                    W(left ? iShinL : iShinR, wShin);
                    W(left ? iLegL : iLegR, wLeg);
                    rest -= wFoot + wShin + wLeg;
                }
                // Kanatlar: gövde yanından dışarı taşan, orta yükseklikteki bölüm
                float wWing = SS(0.235f, 0.285f, ax) * SS(0.30f, 0.34f, h) * (1f - SS(0.53f, 0.57f, h));
                if (wWing > 0f && rest > 0f)
                {
                    wWing *= rest;
                    W(left ? iWingL : iWingR, wWing);
                    rest -= wWing;
                }
                // Kafa (gaga dahil) ve boyun
                float wHead = SS(0.58f, 0.64f, h) * rest;
                float wNeck = SS(0.52f, 0.58f, h) * rest - wHead;
                if (wHead > 0f) { W(iHead, wHead); rest -= wHead; }
                if (wNeck > 0f) { W(iNeck, wNeck); rest -= wNeck; }
                // Gövde: alt kalça, üst omurga
                if (rest > 0f)
                {
                    float sp = SS(0.32f, 0.5f, h);
                    W(iSpine, rest * sp);
                    W(iHips, rest * (1f - sp));
                }

                var top = acc.OrderByDescending(kv => kv.Value).Take(4).ToArray();
                float sum = top.Sum(kv => kv.Value);
                var bw = new BoneWeight();
                for (int k = 0; k < top.Length; k++)
                {
                    float w = top[k].Value / sum;
                    switch (k)
                    {
                        case 0: bw.boneIndex0 = top[k].Key; bw.weight0 = w; break;
                        case 1: bw.boneIndex1 = top[k].Key; bw.weight1 = w; break;
                        case 2: bw.boneIndex2 = top[k].Key; bw.weight2 = w; break;
                        default: bw.boneIndex3 = top[k].Key; bw.weight3 = w; break;
                    }
                }
                weights[i] = bw;
            }

            // --- Deri mesh'i (kopya + ağırlıklar + bindpose)
            var mesh = new Mesh { name = "Birdie_Skinned", indexFormat = src.indexFormat };
            mesh.vertices = verts;
            mesh.normals = src.normals;
            mesh.uv = src.uv;
            mesh.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) mesh.SetTriangles(src.GetTriangles(s), s);
            mesh.RecalculateTangents();
            mesh.boneWeights = weights;
            var body = new GameObject("Body").transform; body.SetParent(root.transform, false);
            mesh.bindposes = bones.Select(t => t.worldToLocalMatrix * body.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds();
            var oldMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshAssetPath);
            if (oldMesh != null) { EditorUtility.CopySerialized(mesh, oldMesh); mesh = oldMesh; }
            else AssetDatabase.CreateAsset(mesh, MeshAssetPath);

            // --- Materyal
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null) { mat = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(mat, MatPath); }
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Glossiness", 0.3f);
            mat.SetFloat("_Metallic", 0f);
            mat.color = Color.white;
            EditorUtility.SetDirty(mat);

            var smr = body.gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.sharedMaterial = mat;
            smr.bones = bones;
            smr.rootBone = hips;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(hips.InverseTransformPoint(b.center), b.size * 1.4f);
            if (front < 0f) root.transform.localRotation = Quaternion.Euler(0, 180f, 0);

            // --- KiwiVisual'da yerine oturt: eski modelle aynı boy, aynı ayak hizası
                root.transform.localScale = Vector3.one * scale;
                root.transform.localPosition = new Vector3(-cx * scale, oldMin - minY * scale, 0f);

                // Kanat takma noktaları ve kemer: yeni gövdenin yanlarına/sırtına
                Vector3 Local(Vector3 meshPos) => prefab.transform.InverseTransformPoint(root.transform.TransformPoint(meshPos));
                var pl = prefab.transform.Find("WingPivot_L");
                var pr = prefab.transform.Find("WingPivot_R");
                if (pl != null) pl.localPosition = Local(P(cx - 0.27f * H, 0.47f, bodyZ));
                if (pr != null) pr.localPosition = Local(P(cx + 0.27f * H, 0.47f, bodyZ));
                var harness = prefab.transform.Find("Harness");
                if (harness != null) harness.localPosition = Local(P(cx, 0.47f, bodyZ));

                PrefabUtility.SaveAsPrefabAsset(prefab, VisualPrefab);
                Debug.Log($"[Birdie] Kuruldu: {verts.Length} vertex, {bones.Length} kemik, ölçek {scale:0.000}. KiwiVisual güncellendi.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }
            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefab);
        }

        static float SS(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
    }
}
