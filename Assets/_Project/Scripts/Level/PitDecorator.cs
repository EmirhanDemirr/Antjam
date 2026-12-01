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
                Add(sphere, m.rock, p, Yaw(), new Vector3(s * R(0.8f, 1.5f), s * R(0.4f, 0.8f), s * R(0.8f, 1.4f)), true);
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

            // --- Çalılar ---
            for (int i = 0; i < N(45); i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(lakeR + 2f, floorEdge);
                var c = Ring(r, a, pit.FloorHeight(r));
                if (Blocked(c, 4f)) continue;
                int blobs = rnd.Next(2, 5);
                for (int k = 0; k < blobs; k++)
                {
                    float s = R(0.6f, 1.4f);
                    Add(sphere, m.foliage, c + new Vector3(R(-0.6f, 0.6f), s * 0.3f, R(-0.6f, 0.6f)), Yaw(), new Vector3(s, s * 0.7f, s), false);
                }
            }

            // --- Ağaçlar: kütüphanede model varsa onu dağıt, yoksa basit kuru ağaç ---
            bool realTrees = Core.ArtLibrary.HasTrees(out var treePrefabs);
            var lib = Core.ArtLibrary.Get();
            const HideFlags treeFlags = HideFlags.DontSave | HideFlags.NotEditable;
            GameObject PickTree() => treePrefabs[rnd.Next(treePrefabs.Length)];
            float RH(Vector2 range) => R(range.x, range.y);

            if (realTrees)
            {
                // Taban: kıyı ile duvar arası koru
                for (int i = 0; i < N(60); i++)
                {
                    float a = R(0, Mathf.PI * 2), r = R(lakeR + 7f, floorEdge - 1f);
                    var p = Ring(r, a, pit.FloorHeight(r));
                    if (Blocked(p, 7f)) continue;
                    Core.ArtLibrary.SpawnTree(PickTree(), parent, p, Quaternion.Euler(R(-4, 4), R(0, 360), R(-4, 4)), RH(lib.floorTreeHeight), true, treeFlags);
                }
                // Çukurun üst kenarı: çıkışın silueti
                for (int i = 0; i < N(70); i++)
                {
                    float a = R(0, Mathf.PI * 2);
                    float rW = pit.WallRadius(a, pit.height);
                    float r = rW + R(2.5f, 45f);
                    var p = Ring(r, a, pit.height + (r - rW) / 120f * 2f);
                    Core.ArtLibrary.SpawnTree(PickTree(), parent, p, Quaternion.Euler(0, R(0, 360), 0), RH(lib.rimTreeHeight), true, treeFlags);
                }
                // Duvardan yana çıkanlar
                for (int i = 0; i < N(20); i++)
                {
                    float a = R(0, Mathf.PI * 2), h = R(12f, pit.height - 10f);
                    var p = Ring(pit.WallRadius(a, h) + 0.3f, a, h);
                    if (Blocked(p, 6f)) continue;
                    var inward = Quaternion.LookRotation(-new Vector3(p.x, 0, p.z).normalized);
                    Core.ArtLibrary.SpawnTree(PickTree(), parent, p, inward * Quaternion.Euler(R(35, 55), 0, 0), RH(lib.wallTreeHeight), true, treeFlags, false);
                }
            }
            else
            {
                for (int i = 0; i < N(16); i++)
                {
                    float a = R(0, Mathf.PI * 2), r = R(lakeR + 5f, floorEdge);
                    var basePos = Ring(r, a, pit.FloorHeight(r) - 0.2f);
                    if (Blocked(basePos, 5f)) continue;
                    DeadTree(basePos, Quaternion.Euler(0, R(0, 360), 0), R(3f, 6.5f), m, Add, R);
                }
            }

            // --- Hurda mekanik parçalar ---
            for (int i = 0; i < N(40); i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(lakeR + 3f, floorEdge);
                var p = Ring(r, a, pit.FloorHeight(r));
                if (Blocked(p, 4f)) continue;
                switch (rnd.Next(4))
                {
                    case 0: // dişli
                        float g = R(0.6f, 1.8f);
                        Add(cylinder, m.metal, p + Vector3.up * 0.15f, Quaternion.Euler(R(-40, 40), R(0, 360), R(-40, 40)), new Vector3(g, 0.06f, g), true);
                        break;
                    case 1: // boru
                        float l = R(1.5f, 4f);
                        Add(cylinder, m.metal, p + Vector3.up * 0.2f, Quaternion.Euler(90, R(0, 360), R(-10, 10)), new Vector3(0.3f, l * 0.5f, 0.3f), true);
                        break;
                    case 2: // sandık
                        float b = R(0.5f, 1.2f);
                        Add(cube, m.wood, p + Vector3.up * b * 0.4f, Yaw(), Vector3.one * b, true);
                        break;
                    default: // sac levha
                        Add(cube, m.metal, p + Vector3.up * 0.4f, Quaternion.Euler(R(20, 70), R(0, 360), R(-20, 20)), new Vector3(R(1f, 2.5f), 0.04f, R(0.8f, 1.8f)), true);
                        break;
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
                Add(sphere, m.rock, p, Yaw(), new Vector3(s * R(0.8f, 1.4f), s * R(0.5f, 0.9f), s * R(0.8f, 1.4f)), true);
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
                Add(sphere, m.rock, p, face * Quaternion.Euler(R(-20, 20), R(-20, 20), R(0, 360)), new Vector3(s * R(0.8f, 1.6f), s * R(0.35f, 0.8f), s * R(0.4f, 0.8f)), true);
            }

            // --- Duvardan yana çıkan ağaçlar (model yoksa) ---
            for (int i = 0; i < (realTrees ? 0 : N(26)); i++)
            {
                float a = R(0, Mathf.PI * 2), h = R(12f, pit.height - 10f);
                float r = pit.WallRadius(a, h) + 0.5f;
                var p = Ring(r, a, h);
                if (Blocked(p, 6f)) continue;
                var inward = Quaternion.LookRotation(-new Vector3(p.x, 0, p.z).normalized);
                // ağaç önce dışarı, sonra yukarı kıvrılır
                DeadTree(p, inward * Quaternion.Euler(R(35, 55), 0, 0), R(3f, 6f), m, Add, R, true);
            }

            // --- Birleştir ---
            foreach (var kv in batches)
            {
                Combine(parent, kv.Key, kv.Value.solid, true);
                Combine(parent, kv.Key, kv.Value.soft, false);
            }
        }

        delegate void AddFn(Mesh mesh, Material mat, Vector3 p, Quaternion r, Vector3 s, bool solid);
        delegate float RandFn(float a, float b);

        static void DeadTree(Vector3 basePos, Quaternion baseRot, float height, Materials m, AddFn add, RandFn R, bool foliage = false)
        {
            float lean = R(8f, 28f);
            Quaternion trunkRot = baseRot * Quaternion.Euler(lean, 0, 0);
            Vector3 up = trunkRot * Vector3.up;
            add(cylinder, m.wood, basePos + up * height * 0.5f, trunkRot, new Vector3(0.28f, height * 0.5f, 0.28f), true);

            Vector3 top = basePos + up * height;
            int branches = Mathf.RoundToInt(R(2f, 4.99f));
            for (int b = 0; b < branches; b++)
            {
                float t = R(0.5f, 0.95f);
                Vector3 at = basePos + up * height * t;
                Quaternion br = trunkRot * Quaternion.Euler(R(-65, 65), R(0, 360), R(-65, 65));
                float len = R(0.8f, 2.2f) * (1.2f - t);
                add(cylinder, m.wood, at + br * Vector3.up * len * 0.5f, br, new Vector3(0.1f, len * 0.5f, 0.1f), false);
                if (foliage) add(sphere, m.foliage, at + br * Vector3.up * len, br, Vector3.one * R(1f, 1.8f), false);
            }
            if (foliage) add(sphere, m.foliage, top, trunkRot, new Vector3(R(2f, 3f), R(1.3f, 2f), R(2f, 3f)), false);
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
