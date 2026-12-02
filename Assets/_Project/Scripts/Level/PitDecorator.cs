using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Çukuru prosedürel detaylarla doldurur: kıyıda kaya/saz/çalı, tabanda kuru ağaç ve hurda,
    /// duvar dibinde kaya yığınları, duvarlarda çıkıntılar ve yandan çıkan ağaçlar.
    /// Hepsi malzeme başına tek mesh'te birleştirilir (az draw call). Tezgâh çevreleri boş bırakılır.
    /// Sanatçı gerçek modelleri hazırlayınca bu sınıfın ürettiği parçalar prefab'larla değiştirilebilir.
    /// </summary>
    public static class PitDecorator
    {
        public struct Materials { public Material rock, wood, foliage, metal, reed; }

        static Mesh sphere, cylinder, cube;
        static Material mushroomStem, mushroomCap, rootMat;

        static Material SimpleMat(string name, Color c, float gloss)
        {
            var mat = new Material(Shader.Find("Standard")) { name = name, color = c, hideFlags = HideFlags.DontSave };
            mat.SetFloat("_Glossiness", gloss);
            return mat;
        }

        class Batch { public List<CombineInstance> solid = new List<CombineInstance>(), soft = new List<CombineInstance>(); }

        public static void Build(PitGenerator pit, Transform parent, Materials m, float density)
        {
            CachePrimitives();
            var rnd = new System.Random(pit.seed * 7919 + 13);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            int N(int baseCount) => Mathf.RoundToInt(baseCount * density);

            var batches = new Dictionary<Material, Batch>();
            void Add(Mesh mesh, Material mat, Vector3 p, Quaternion r, Vector3 s, bool solid)
            {
                if (mat == null) return;
                if (!batches.TryGetValue(mat, out var b)) batches[mat] = b = new Batch();
                var ci = new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(p, r, s) };
                (solid ? b.solid : b.soft).Add(ci);
            }

            // Tezgâh çevrelerini boş bırak
            var clear = new List<Vector3>();
            foreach (var wb in Object.FindObjectsByType<Workbench>(FindObjectsInactive.Exclude))
                clear.Add(parent.InverseTransformPoint(wb.transform.position));
            bool Blocked(Vector3 p, float radius)
            {
                foreach (var c in clear)
                    if ((new Vector2(p.x - c.x, p.z - c.z)).sqrMagnitude < radius * radius && Mathf.Abs(p.y - c.y) < 6f) return true;
                return false;
            }

            Vector3 Ring(float r, float a, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            Quaternion Yaw() => Quaternion.Euler(R(-12, 12), R(0, 360), R(-12, 12));

            float lakeR = pit.lakeRadius;
            float floorEdge = pit.bottomRadius - 4f;

            // --- Kıyı kayaları (bazıları yarı suda) ---
            for (int i = 0; i < N(70); i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(lakeR - 3f, lakeR + 7f);
                var p = Ring(r, a, pit.FloorHeight(r) - R(0.1f, 0.4f));
                if (Blocked(p, 4f)) continue;
                float s = R(0.5f, 2.2f);
                Add(LowPolyProps.Rock(rnd.Next(LowPolyProps.RockVariants)), m.rock, p, Yaw(), new Vector3(s * R(0.8f, 1.5f), s * R(0.4f, 0.8f), s * R(0.8f, 1.4f)), true);
            }

            // --- Sazlıklar: su kenarında kümeler ---
            for (int i = 0; i < N(55); i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(lakeR - 2.5f, lakeR + 1.5f);
                var c = Ring(r, a, 0);
                if (Blocked(c, 4f)) continue;
                int stems = rnd.Next(5, 11);
                for (int k = 0; k < stems; k++)
                {
                    float h = R(0.8f, 2f);
                    var p = c + new Vector3(R(-0.7f, 0.7f), 0, R(-0.7f, 0.7f));
                    p.y = Mathf.Max(pit.FloorHeight(new Vector2(p.x, p.z).magnitude), -1.5f) + h * 0.5f - 0.1f;
                    Add(cylinder, m.reed, p, Quaternion.Euler(R(-14, 14), 0, R(-14, 14)), new Vector3(0.035f, h * 0.5f, 0.035f), false);
                }
            }

            // --- Çalılar: eğrelti kümeleri ve genç çamlar (yuvarlak blob değil, ne olduğu okunsun) ---
            for (int i = 0; i < N(45); i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(lakeR + 2f, floorEdge);
                var c = Ring(r, a, pit.FloorHeight(r));
                if (Blocked(c, 4f)) continue;
                int ferns = rnd.Next(1, 4);
                for (int k = 0; k < ferns; k++)
                {
                    float s = R(0.6f, 1.3f);
                    var p = c + new Vector3(R(-0.9f, 0.9f), -0.05f, R(-0.9f, 0.9f));
                    Add(LowPolyProps.Fern(rnd.Next(LowPolyProps.FernVariants)), m.foliage, p, Quaternion.Euler(R(-6, 6), R(0, 360), R(-6, 6)), new Vector3(s, s * R(0.8f, 1.2f), s), false);
                }
                if (rnd.NextDouble() < 0.35)
                {
                    // Fidan: küçük çam
                    LowPolyPine.Get(rnd.Next(LowPolyPine.Variants), out var st, out var sl);
                    float h = R(1.4f, 3f);
                    var p = c + new Vector3(R(-1.2f, 1.2f), -0.05f, R(-1.2f, 1.2f));
                    var rot = Quaternion.Euler(R(-4, 4), R(0, 360), R(-4, 4));
                    Add(st, m.wood, p, rot, Vector3.one * h, false);
                    Add(sl, m.foliage, p, rot, Vector3.one * h, false);
                }
            }

            // --- Ağaçlar: kütüphanede model varsa onu dağıt, yoksa basit kuru ağaç ---
            bool realTrees = Core.ArtLibrary.HasTrees(out var treePrefabs);
            var lib = Core.ArtLibrary.Get();
            const HideFlags treeFlags = HideFlags.DontSave | HideFlags.NotEditable;
            GameObject PickTree() => treePrefabs[rnd.Next(treePrefabs.Length)];
            float RH(Vector2 range) => R(range.x, range.y);

            // Kütüphane modeli varsa o, yoksa prosedürel low-poly çam
            Vector2 floorH = lib != null ? lib.floorTreeHeight : new Vector2(7f, 14f);
            Vector2 rimH = lib != null ? lib.rimTreeHeight : new Vector2(8f, 16f);
            Vector2 wallH = lib != null ? lib.wallTreeHeight : new Vector2(4f, 8f);
            void Tree(Vector3 p, Quaternion rot, float h, bool alignBase)
            {
                if (realTrees)
                {
                    Core.ArtLibrary.SpawnTree(PickTree(), parent, p, rot, h, true, treeFlags, alignBase);
                    return;
                }
                LowPolyPine.Get(rnd.Next(LowPolyPine.Variants), out var trunk, out var leaf);
                Vector3 s = Vector3.one * h;
                Add(trunk, m.wood, p + rot * Vector3.down * 0.15f, rot, s, true);
                Add(leaf, m.foliage, p + rot * Vector3.down * 0.15f, rot, s, false);
            }

            // Taban: kıyı ile duvar arası çam ormanı (kümeler halinde)
            for (int c = 0; c < N(14); c++)
            {
                float ca = R(0, Mathf.PI * 2), cr = R(lakeR + 9f, floorEdge - 2f);
                int count = rnd.Next(3, 8);
                for (int i = 0; i < count; i++)
                {
                    float a = ca + R(-0.12f, 0.12f), r = Mathf.Clamp(cr + R(-5f, 5f), lakeR + 7f, floorEdge - 1f);
                    var p = Ring(r, a, pit.FloorHeight(r));
                    if (Blocked(p, 7f)) continue;
                    Tree(p, Quaternion.Euler(R(-4, 4), R(0, 360), R(-4, 4)), RH(floorH), true);
                }
            }
            // Çukurun üst kenarı: çıkışın silueti
            for (int i = 0; i < N(80); i++)
            {
                float a = R(0, Mathf.PI * 2);
                float rW = pit.WallRadius(a, pit.height);
                float r = rW + R(2.5f, 45f);
                var p = Ring(r, a, pit.height + (r - rW) / 120f * 2f);
                Tree(p, Quaternion.Euler(0, R(0, 360), 0), RH(rimH), true);
            }
            // Duvardan yana çıkan, sonra yukarı kıvrılan çamlar
            for (int i = 0; i < N(28); i++)
            {
                float a = R(0, Mathf.PI * 2), h = R(12f, pit.height - 10f);
                var p = Ring(pit.WallRadius(a, h) + 0.3f, a, h);
                if (Blocked(p, 6f)) continue;
                var inward = Quaternion.LookRotation(-new Vector3(p.x, 0, p.z).normalized);
                Tree(p, inward * Quaternion.Euler(R(35, 55), 0, 0), RH(wallH), false);
            }

            // --- Orman tabanı: kütük, devrik gövde, mantar kümesi, kaya yığını (eski hurda küp/levhaların yerine; ne olduğu okunsun) ---
            if (mushroomStem == null) mushroomStem = SimpleMat("MushroomStem", new Color(0.86f, 0.82f, 0.72f), 0.15f);
            if (mushroomCap == null) mushroomCap = SimpleMat("MushroomCap", new Color(0.55f, 0.33f, 0.2f), 0.3f);
            for (int i = 0; i < N(40); i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(lakeR + 3f, floorEdge);
                var p = Ring(r, a, pit.FloorHeight(r));
                if (Blocked(p, 4f)) continue;
                switch (rnd.Next(4))
                {
                    case 0: // kesik kütük
                    {
                        float s = R(1.2f, 2.2f);
                        Add(LowPolyProps.Stump(rnd.Next(LowPolyProps.StumpVariants)), m.wood, p + Vector3.down * 0.05f, Quaternion.Euler(R(-4, 4), R(0, 360), R(-4, 4)), Vector3.one * s, true);
                        if (rnd.NextDouble() < 0.5) Mushrooms(p + new Vector3(R(-0.6f, 0.6f), 0, R(-0.6f, 0.6f)), rnd.Next(2, 4), 0.6f);
                        break;
                    }
                    case 1: // devrik ağaç gövdesi
                    {
                        float len = R(2.5f, 5f), th = R(1.4f, 2.2f);
                        Add(LowPolyProps.Log(rnd.Next(LowPolyProps.LogVariants)), m.wood, p + Vector3.down * 0.08f, Quaternion.Euler(R(-3, 3), R(0, 360), R(-6, 6)), new Vector3(th, th, len), true);
                        break;
                    }
                    case 2: // mantar kümesi
                        Mushrooms(p, rnd.Next(3, 7), 1f);
                        break;
                    default: // küçük kaya yığını
                    {
                        int k = rnd.Next(2, 5);
                        for (int j = 0; j < k; j++)
                        {
                            float s = R(0.35f, 0.9f) * (j == 0 ? 1.4f : 1f);
                            var q = p + new Vector3(R(-0.7f, 0.7f), s * 0.15f - 0.05f, R(-0.7f, 0.7f));
                            Add(LowPolyProps.Rock(rnd.Next(LowPolyProps.RockVariants)), m.rock, q, Yaw(), new Vector3(s * R(0.9f, 1.3f), s * R(0.6f, 0.9f), s * R(0.9f, 1.3f)), true);
                        }
                        break;
                    }
                }
            }

            // --- Üst kenardan ve üst raflardan sarkan kökler/sarmaşıklar: çukurun içinde olma hissi ---
            if (rootMat == null) rootMat = SimpleMat("HangingRoots", new Color(0.3f, 0.21f, 0.15f), 0.05f);
            for (int i = 0; i < N(110); i++)
            {
                float a = R(0, Mathf.PI * 2);
                float h = pit.height - Mathf.Pow(R(0f, 1f), 2f) * 40f;          // çoğu kenara yakın
                var p = Ring(pit.WallRadius(a, h) - 0.12f, a, h);
                bool vine = rnd.NextDouble() < 0.3;
                float len = vine ? R(3f, 9f) : R(2f, 7f);
                float th = R(1.4f, 3f);
                var rot = Quaternion.Euler(0f, R(0, 360), 0f);
                Add(LowPolyProps.Root(rnd.Next(LowPolyProps.RootVariants)), vine ? m.foliage : rootMat, p, rot, new Vector3(th, len, th), false);
                // kümeler halinde
                int extra = rnd.Next(0, 3);
                for (int k = 0; k < extra; k++)
                {
                    float a2 = a + R(-0.02f, 0.02f), h2 = h + R(-1f, 0.5f);
                    var p2 = Ring(pit.WallRadius(a2, h2) - 0.12f, a2, h2);
                    Add(LowPolyProps.Root(rnd.Next(LowPolyProps.RootVariants)), vine ? m.foliage : rootMat, p2, Quaternion.Euler(0f, R(0, 360), 0f), new Vector3(th * R(0.6f, 1f), len * R(0.5f, 1.1f), th * R(0.6f, 1f)), false);
                }
            }

            void Mushrooms(Vector3 c, int count, float scale)
            {
                for (int j = 0; j < count; j++)
                {
                    LowPolyProps.Mushroom(rnd.Next(LowPolyProps.MushroomVariants), out var stem, out var cap);
                    float s = R(0.9f, 1.8f) * scale;
                    var q = c + new Vector3(R(-0.45f, 0.45f), -0.02f, R(-0.45f, 0.45f));
                    var rot = Quaternion.Euler(R(-8, 8), R(0, 360), R(-8, 8));
                    Add(stem, mushroomStem, q, rot, Vector3.one * s, false);
                    Add(cap, mushroomCap, q, rot, Vector3.one * s, false);
                }
            }

            // --- Duvar dibi kaya yığınları ---
            for (int i = 0; i < N(90); i++)
            {
                float a = R(0, Mathf.PI * 2), h = R(-1f, 6f);
                float r = pit.WallRadius(a, h) - R(0.5f, 4f);
                var p = Ring(r, a, pit.FloorHeight(Mathf.Min(r, floorEdge)) + R(-0.5f, 1.5f));
                if (Blocked(p, 4f)) continue;
                float s = R(1.5f, 5f);
                Add(LowPolyProps.Rock(rnd.Next(LowPolyProps.RockVariants)), m.rock, p, Yaw(), new Vector3(s * R(0.8f, 1.4f), s * R(0.5f, 0.9f), s * R(0.8f, 1.4f)), true);
            }

            // --- Duvar çıkıntıları (yükseklik algısı ve süzülürken referans) ---
            for (int i = 0; i < N(140); i++)
            {
                float a = R(0, Mathf.PI * 2), h = R(8f, pit.height - 4f);
                float r = pit.WallRadius(a, h) - R(0.2f, 1.2f);
                var p = Ring(r, a, h);
                if (Blocked(p, 6f)) continue;
                float s = R(2f, 7f);
                Quaternion face = Quaternion.LookRotation(-new Vector3(p.x, 0, p.z).normalized);
                Add(LowPolyProps.Rock(rnd.Next(LowPolyProps.RockVariants)), m.rock, p, face * Quaternion.Euler(R(-20, 20), R(-20, 20), R(0, 360)), new Vector3(s * R(0.8f, 1.6f), s * R(0.35f, 0.8f), s * R(0.4f, 0.8f)), true);
            }

            // --- Birleştir ---
            foreach (var kv in batches)
            {
                Combine(parent, kv.Key, kv.Value.solid, true);
                Combine(parent, kv.Key, kv.Value.soft, false);
            }
        }

        static void Combine(Transform parent, Material mat, List<CombineInstance> list, bool solid)
        {
            if (list.Count == 0) return;
            var mesh = new Mesh { name = "Decor_" + mat.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            mesh.CombineMeshes(list.ToArray(), true, true);
            mesh.RecalculateBounds();
            var go = new GameObject($"Decor_{mat.name}_{(solid ? "solid" : "soft")}") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static void CachePrimitives()
        {
            if (sphere != null && cylinder != null && cube != null) return;
            sphere = PrimMesh(PrimitiveType.Sphere);
            cylinder = PrimMesh(PrimitiveType.Cylinder);
            cube = PrimMesh(PrimitiveType.Cube);
        }

        static Mesh PrimMesh(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            return mesh;
        }
    }
}
