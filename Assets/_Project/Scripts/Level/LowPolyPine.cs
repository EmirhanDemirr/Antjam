using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Prosedürel low-poly çam: katman katman aşağı sarkan sivri dal grupları, ince altıgen gövde, tepe sivrisi.
    /// Yükseklik 1 birimdir; kullanırken ölçeklenir. Düz (faceted) gölgeleme için her üçgenin kendi köşeleri var.
    /// Birkaç varyant önbelleğe alınır, tüm ağaçlar bu mesh'leri paylaşır.
    /// </summary>
    public static class LowPolyPine
    {
        public const int Variants = 4;
        static Mesh[] trunks, leaves;

        public static void Get(int variant, out Mesh trunk, out Mesh leaf)
        {
            if (trunks == null || trunks[0] == null)
            {
                trunks = new Mesh[Variants];
                leaves = new Mesh[Variants];
                for (int i = 0; i < Variants; i++) Build(1000 + i * 7, out trunks[i], out leaves[i]);
            }
            int v = ((variant % Variants) + Variants) % Variants;
            trunk = trunks[v];
            leaf = leaves[v];
        }

        static void Build(int seed, out Mesh trunk, out Mesh leaf)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // --- Gövde: altıgen, yukarı incelen ---
            var tv = new List<Vector3>();
            var tt = new List<int>();
            const int sides = 6;
            float trunkTop = 0.6f, r0 = 0.045f, r1 = 0.022f; // üstü yapraklı orta gövdenin içine girer
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * r0, 0, Mathf.Sin(a0) * r0), b1 = new Vector3(Mathf.Cos(a1) * r0, 0, Mathf.Sin(a1) * r0);
                Vector3 u0 = new Vector3(Mathf.Cos(a0) * r1, trunkTop, Mathf.Sin(a0) * r1), u1 = new Vector3(Mathf.Cos(a1) * r1, trunkTop, Mathf.Sin(a1) * r1);
                Quad(tv, tt, b0, u0, u1, b1);
            }
            trunk = Make("PineTrunk", tv, tt);

            // --- Yapraklar: aşağıdan yukarı küçülen katmanlar ---
            var lv = new List<Vector3>();
            var lt = new List<int>();
            int tiers = rnd.Next(5, 7);
            float baseY = 0.22f;
            for (int k = 0; k < tiers; k++)
            {
                float t = k / (float)(tiers - 1);
                float topY = Mathf.Lerp(baseY + 0.12f, 0.9f, t);
                float radius = Mathf.Lerp(0.36f, 0.09f, Mathf.Pow(t, 0.85f)) * R(0.9f, 1.1f);
                float droop = radius * R(0.32f, 0.50f);
                int blades = Mathf.RoundToInt(Mathf.Lerp(9f, 5f, t));
                float twist = R(0f, Mathf.PI * 2f);
                for (int b = 0; b < blades; b++)
                {
                    float a = twist + b * Mathf.PI * 2f / blades + R(-0.15f, 0.15f);
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 side = Vector3.Cross(Vector3.up, dir);
                    float len = radius * R(0.85f, 1.1f);
                    float width = len * R(0.78f, 0.96f);

                    // İki parçalı, ucu sarkan dal: kök → dirsek → sivri uç
                    Vector3 root = new Vector3(0f, topY, 0f) + dir * 0.015f;
                    Vector3 elbow = root + dir * len * 0.55f + Vector3.down * droop * 0.35f;
                    Vector3 tip = root + dir * len + Vector3.down * droop;
                    Vector3 rootL = root - side * width * 0.12f, rootR = root + side * width * 0.12f;
                    Vector3 elbowL = elbow - side * width * 0.5f + Vector3.down * 0.01f, elbowR = elbow + side * width * 0.5f + Vector3.down * 0.01f;
                    // hafif tırtıklı kenar için dirsek tam ortada değil
                    elbowL += dir * R(-0.02f, 0.02f);
                    elbowR += dir * R(-0.02f, 0.02f);

                    DoubleTri(lv, lt, rootL, elbowL, rootR);
                    DoubleTri(lv, lt, rootR, elbowL, elbowR);
                    DoubleTri(lv, lt, elbowL, tip, elbowR);
                }
            }
            // Yapraklı orta gövde: gövdenin bittiği yerden tepeye incelen sütun. Üst katmanlar boşlukta asılı
            // görünmesin, katmanların arası dolu olsun (kenarları hafif tırtıklı: düz boru gibi durmasın).
            {
                const int cs = 6;
                float y0 = trunkTop - 0.06f, y1 = 0.97f;
                const int rings = 5;
                float twist0 = R(0f, Mathf.PI * 2f);
                var prev = new Vector3[cs];
                for (int r = 0; r <= rings; r++)
                {
                    float f = r / (float)rings;
                    float y = Mathf.Lerp(y0, y1, f);
                    float rad = Mathf.Lerp(0.075f, 0.012f, Mathf.Pow(f, 0.9f)) * (r % 2 == 0 ? 1f : 0.82f);
                    var ring = new Vector3[cs];
                    for (int i = 0; i < cs; i++)
                    {
                        float a = twist0 + i * Mathf.PI * 2f / cs + r * 0.35f;
                        ring[i] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                    }
                    if (r > 0)
                        for (int i = 0; i < cs; i++)
                        {
                            int j = (i + 1) % cs;
                            DoubleTri(lv, lt, prev[i], ring[i], ring[j]);
                            DoubleTri(lv, lt, prev[i], ring[j], prev[j]);
                        }
                    prev = ring;
                }
            }

            // Tepe sivrisi
            float tipY = 1f, coneBase = 0.86f, coneR = 0.045f;
            for (int i = 0; i < 5; i++)
            {
                float a0 = i * Mathf.PI * 2f / 5, a1 = (i + 1) * Mathf.PI * 2f / 5;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * coneR, coneBase, Mathf.Sin(a0) * coneR);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * coneR, coneBase, Mathf.Sin(a1) * coneR);
                DoubleTri(lv, lt, p0, new Vector3(0, tipY, 0), p1);
            }
            leaf = Make("PineLeaves", lv, lt);
        }

        static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Tri(v, t, a, b, c);
            Tri(v, t, a, c, d);
        }

        static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// <summary>Her iki taraftan görünen üçgen (dallar alttan da görünür).</summary>
        static void DoubleTri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            Tri(v, t, a, b, c);
            Tri(v, t, a, c, b);
        }

        static Mesh Make(string name, List<Vector3> v, List<int> t)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.SetVertices(v);
            var uv = new List<Vector2>(v.Count);
            foreach (var p in v) uv.Add(new Vector2(p.x + 0.63f * p.z, p.y - 0.35f * p.z));
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Tek başına bir çam objesi (menü, örnek yerleşim için). Yükseklik metre.</summary>
        public static GameObject Spawn(Transform parent, Vector3 localPos, Quaternion localRot, float height, int variant, Material trunkMat, Material leafMat, bool collider)
        {
            Get(variant, out var trunk, out var leaf);
            var root = new GameObject("Pine");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;
            root.transform.localScale = Vector3.one * height;
            Part(root.transform, "Trunk", trunk, trunkMat, collider);
            Part(root.transform, "Leaves", leaf, leafMat, false);
            return root;
        }

        static void Part(Transform parent, string name, Mesh mesh, Material mat, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
