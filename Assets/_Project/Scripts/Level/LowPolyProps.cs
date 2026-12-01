using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Okunur prosedürel dekor parçaları (yuvarlak "blob" yerine):
    ///  - Rock: köşeli, düz yüzeyli kaya (bozulmuş ikosfer, altı düz). Birim küre yerine birebir kullanılır (çap ≈ 1).
    ///  - Fern: yerden yayılan, ucu sarkan yapraklı eğrelti/çalı (yükseklik ≈ 1, yarıçap ≈ 1).
    /// Ayrıca sahneye eskiden gömülü kalmış primitif dekorları (BentTree, Ledge altı) oyun başında değiştirir.
    /// </summary>
    public static class LowPolyProps
    {
        public const int RockVariants = 6, FernVariants = 4;
        static Mesh[] rocks, ferns;

        public static Mesh Rock(int variant)
        {
            if (rocks == null || rocks[0] == null)
            {
                rocks = new Mesh[RockVariants];
                for (int i = 0; i < RockVariants; i++) rocks[i] = BuildRock(300 + i * 13);
            }
            return rocks[((variant % RockVariants) + RockVariants) % RockVariants];
        }

        public static Mesh Fern(int variant)
        {
            if (ferns == null || ferns[0] == null)
            {
                ferns = new Mesh[FernVariants];
                for (int i = 0; i < FernVariants; i++) ferns[i] = BuildFern(700 + i * 31);
            }
            return ferns[((variant % FernVariants) + FernVariants) % FernVariants];
        }

        // ------------------------------------------------------------------ Kaya
        static Mesh BuildRock(int seed)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // İkosahedron, bir kez bölünmüş (42 köşe): az ama belirgin yüzey
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            var tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int idx)) return idx;
                verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                return mid[key] = verts.Count - 1;
            }
            var sub = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                sub.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }

            // Bozma: birkaç büyük "kesik" düzlem + küçük gürültü → kırık taş yüzeyleri
            var cuts = new List<(Vector3 n, float d)>();
            int cutCount = rnd.Next(3, 6);
            for (int i = 0; i < cutCount; i++)
            {
                var n = new Vector3(R(-1, 1), R(-0.3f, 1f), R(-1, 1)).normalized;
                cuts.Add((n, R(0.55f, 0.8f)));
            }
            float squash = R(0.55f, 0.8f);
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i] * R(0.85f, 1.08f);
                foreach (var (n, d) in cuts)
                {
                    float k = Vector3.Dot(v, n);
                    if (k > d) v -= n * (k - d);   // düzleme yasla
                }
                if (v.y < -0.35f) v.y = -0.35f - (v.y + 0.35f) * 0.15f; // altı düz: zemine oturur
                v.y *= squash;
                verts[i] = v * 0.5f;
            }
            return Faceted("LowPolyRock", verts, sub);
        }

        // ------------------------------------------------------------------ Eğrelti / çalı
        static Mesh BuildFern(int seed)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var v = new List<Vector3>();
            var tr = new List<int>();

            int fronds = rnd.Next(9, 14);
            float twist = R(0, Mathf.PI * 2);
            for (int f = 0; f < fronds; f++)
            {
                float a = twist + f * Mathf.PI * 2f / fronds + R(-0.2f, 0.2f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                float len = R(0.75f, 1.05f);
                float rise = R(0.55f, 0.95f);
                const int segs = 6;
                // Yay: önce yükselir, uca doğru sarkar
                Vector3 Spine(float s) => dir * len * s + Vector3.up * (rise * Mathf.Sin(s * Mathf.PI * 0.8f) - 0.15f * s * s);
                for (int s = 0; s < segs; s++)
                {
                    float s0 = s / (float)segs, s1 = (s + 1) / (float)segs;
                    Vector3 p0 = Spine(s0), p1 = Spine(s1);
                    float w = Mathf.Lerp(0.2f, 0.02f, s1) * len;
                    // Orta damar boyunca iki yanda sivri yaprakçık (testere dişi silüet)
                    Vector3 leafOut = (side + dir * 0.6f).normalized;
                    Vector3 leafOutR = (-side + dir * 0.6f).normalized;
                    Vector3 droop = Vector3.down * w * 0.4f;
                    DoubleTri(v, tr, p0, p1, (p0 + p1) * 0.5f + leafOut * w + droop);
                    DoubleTri(v, tr, p0, (p0 + p1) * 0.5f + leafOutR * w + droop, p1);
                }
            }
            // Orta: küçük yaprak demeti (boşluk kalmasın)
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5 + R(-0.3f, 0.3f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                DoubleTri(v, tr, d * 0.05f, d * 0.25f + Vector3.up * 0.45f, Quaternion.Euler(0, 40, 0) * d * 0.05f);
            }
            return Faceted("LowPolyFern", v, tr, false);
        }

        // ------------------------------------------------------------------ Kamış (hasır otu)
        public const int CattailVariants = 3;
        static Mesh[] cattailLeaves, cattailHeads;

        /// <summary>
        /// Kamış kümesi: dışa kıvrılan uzun sivri yapraklar + ince saplar (leaves) ve
        /// sapların ucunda koyu, sosis biçimli koçanlar (heads). Yükseklik ≈ 1, metre ile ölçeklenir.
        /// </summary>
        public static void Cattail(int variant, out Mesh leaves, out Mesh heads)
        {
            if (cattailLeaves == null || cattailLeaves[0] == null)
            {
                cattailLeaves = new Mesh[CattailVariants];
                cattailHeads = new Mesh[CattailVariants];
                for (int i = 0; i < CattailVariants; i++) BuildCattail(900 + i * 17, out cattailLeaves[i], out cattailHeads[i]);
            }
            int v = ((variant % CattailVariants) + CattailVariants) % CattailVariants;
            leaves = cattailLeaves[v];
            heads = cattailHeads[v];
        }

        static void BuildCattail(int seed, out Mesh leaves, out Mesh heads)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var lv = new List<Vector3>(); var lt = new List<int>();
            var hv = new List<Vector3>(); var ht = new List<int>();

            // Yapraklar: kökten çıkıp yukarı uzanan, uca doğru incelip dışa sarkan bıçaklar
            int blades = rnd.Next(11, 16);
            for (int b = 0; b < blades; b++)
            {
                float a = R(0, Mathf.PI * 2);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Vector3 basePos = dir * R(0.02f, 0.12f);
                float h = R(0.5f, 0.85f), lean = R(0.15f, 0.45f), w = R(0.035f, 0.05f);
                const int segs = 5;
                Vector3 prevL = basePos - side * w, prevR = basePos + side * w;
                for (int s = 1; s <= segs; s++)
                {
                    float k = s / (float)segs;
                    Vector3 c = basePos + Vector3.up * h * k + dir * lean * k * k; // uca doğru kıvrılır
                    float ww = w * (1f - k * 0.9f);
                    // bıçak hafif dönerek yükselir (düz levha gibi durmasın)
                    Vector3 sd = Quaternion.AngleAxis(k * R(20f, 50f), Vector3.up) * side;
                    Vector3 l = c - sd * ww, r = c + sd * ww;
                    if (s == segs) { DoubleTri(lv, lt, prevL, c, prevR); break; }
                    DoubleTri(lv, lt, prevL, l, prevR);
                    DoubleTri(lv, lt, prevR, l, r);
                    prevL = l; prevR = r;
                }
            }

            // Saplar + koçanlar
            int stems = rnd.Next(3, 6);
            for (int i = 0; i < stems; i++)
            {
                float a = R(0, Mathf.PI * 2);
                Vector3 root = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(0f, 0.1f);
                Vector3 tilt = new Vector3(R(-0.08f, 0.08f), 1f, R(-0.08f, 0.08f)).normalized;
                float h = R(0.82f, 1f);
                Vector3 top = root + tilt * h;
                Prism(lv, lt, root, top - tilt * 0.22f, 0.012f, 0.009f, 4);           // sap
                Vector3 hb = top - tilt * 0.24f, he = top - tilt * 0.04f;
                Prism(hv, ht, hb, he, 0.042f, 0.042f, 6, true);                         // koçan (yuvarlak uçlu)
                Prism(lv, lt, he, top + tilt * 0.08f, 0.006f, 0.002f, 3);               // tepe sivrisi
            }

            leaves = Faceted("CattailLeaves", lv, lt, false);
            heads = Faceted("CattailHeads", hv, ht, false);
        }

        /// <summary>a→b boyunca n kenarlı prizma (r0 altta, r1 üstte). capped: uçları küt koni.</summary>
        static void Prism(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, float r0, float r1, int n, bool capped = false)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 w = Vector3.Cross(axis, u);
            Vector3 P(Vector3 c, float r, int i) { float ang = i * Mathf.PI * 2f / n; return c + (u * Mathf.Cos(ang) + w * Mathf.Sin(ang)) * r; }
            for (int i = 0; i < n; i++)
            {
                Vector3 a0 = P(a, r0, i), a1 = P(a, r0, i + 1), b0 = P(b, r1, i), b1 = P(b, r1, i + 1);
                DoubleTri(v, t, a0, b0, b1); DoubleTri(v, t, a0, b1, a1);
                if (capped)
                {
                    DoubleTri(v, t, a - axis * r0 * 0.8f, a0, a1);
                    DoubleTri(v, t, b + axis * r1 * 0.8f, b1, b0);
                }
            }
        }

        static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        // ------------------------------------------------------------------ Yardımcılar
        static void DoubleTri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            i = v.Count;
            v.Add(a); v.Add(c); v.Add(b);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// <summary>Her üçgene kendi köşelerini verir → düz (faceted) gölgeleme.</summary>
        static Mesh Faceted(string name, List<Vector3> verts, List<int> tris, bool split = true)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (split)
            {
                var v = new List<Vector3>(tris.Count);
                var t = new List<int>(tris.Count);
                for (int i = 0; i < tris.Count; i++) { v.Add(verts[tris[i]]); t.Add(i); }
                m.SetVertices(v);
                m.SetTriangles(t, 0);
            }
            else
            {
                m.SetVertices(verts);
                m.SetTriangles(tris, 0);
            }
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ Sahnedeki eski primitifler
        /// <summary>
        /// Sahneye kaydedilmiş eski "BentTree" (çubuk + basık küre) ağaçlarını eğik low-poly çamla,
        /// Ledge altındaki pürüzsüz küreyi köşeli kayayla değiştirir. Sadece play modda, sahne dosyasına dokunmaz.
        /// </summary>
        public static void ReplaceLegacyProps()
        {
            int i = 0;
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            {
                if (tr == null) continue;
                if (tr.name == "BentTree" && tr.Find("Pine") == null) ReplaceBentTree(tr, i++);
                else if (tr.name == "Underside" && tr.TryGetComponent<MeshFilter>(out var mf))
                    mf.sharedMesh = Rock(i++);
            }
        }

        static void ReplaceBentTree(Transform t, int variant)
        {
            Material wood = null, leaf = null;
            var trunk = t.Find("Trunk");
            var canopy = t.Find("Canopy");
            if (trunk != null && trunk.TryGetComponent<Renderer>(out var tr)) { wood = tr.sharedMaterial; tr.enabled = false; }
            if (canopy != null && canopy.TryGetComponent<Renderer>(out var cr)) { leaf = cr.sharedMaterial; cr.enabled = false; }
            if (trunk != null) foreach (var c in trunk.GetComponents<Collider>()) c.enabled = false;
            if (canopy != null) foreach (var c in canopy.GetComponents<Collider>()) c.enabled = false;
            if (leaf == null) leaf = wood;
            if (wood == null) return;

            // Eskisi gibi öne eğik, ama çam silüetiyle: ne olduğu bir bakışta anlaşılsın
            float lean = 14f + (variant * 7) % 14;
            var pine = LowPolyPine.Spawn(t, Vector3.zero, Quaternion.Euler(lean, 0, 0), 5.5f + (variant % 3) * 0.8f, variant, wood, leaf, true);
            pine.name = "Pine";
            pine.layer = t.gameObject.layer;
        }
    }
}
