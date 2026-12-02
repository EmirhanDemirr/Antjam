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

        // ------------------------------------------------------------------ Kütük, devrik gövde, mantar
        public const int StumpVariants = 3, LogVariants = 3, MushroomVariants = 3;
        static Mesh[] stumps, logs, mushStems, mushCaps;

        /// <summary>Kesik ağaç kütüğü: dibi kök çıkıntılı, üstü hafif eğik kesik. Yükseklik ≈ 0.5, yarıçap ≈ 0.3.</summary>
        public static Mesh Stump(int variant)
        {
            if (stumps == null || stumps[0] == null) { stumps = new Mesh[StumpVariants]; for (int i = 0; i < StumpVariants; i++) stumps[i] = BuildStump(1300 + i * 11); }
            return stumps[((variant % StumpVariants) + StumpVariants) % StumpVariants];
        }

        /// <summary>Devrik ağaç gövdesi (z ekseni boyunca, uzunluk 1) ve kırık dal çıkıntısı.</summary>
        public static Mesh Log(int variant)
        {
            if (logs == null || logs[0] == null) { logs = new Mesh[LogVariants]; for (int i = 0; i < LogVariants; i++) logs[i] = BuildLog(1500 + i * 13); }
            return logs[((variant % LogVariants) + LogVariants) % LogVariants];
        }

        /// <summary>Mantar: sap ve şapka ayrı mesh (ayrı renk). Yükseklik ≈ 0.33.</summary>
        public static void Mushroom(int variant, out Mesh stem, out Mesh cap)
        {
            if (mushStems == null || mushStems[0] == null)
            {
                mushStems = new Mesh[MushroomVariants]; mushCaps = new Mesh[MushroomVariants];
                for (int i = 0; i < MushroomVariants; i++) BuildMushroom(1700 + i * 17, out mushStems[i], out mushCaps[i]);
            }
            int v = ((variant % MushroomVariants) + MushroomVariants) % MushroomVariants;
            stem = mushStems[v]; cap = mushCaps[v];
        }

        /// <summary>Halkalar arası yan yüzler (her halka aynı köşe sayısında), istenirse alt/üst kapak.</summary>
        static void Loft(List<Vector3> v, List<int> t, List<Vector3[]> rings, bool capBottom, bool capTop)
        {
            for (int r = 1; r < rings.Count; r++)
            {
                var a = rings[r - 1]; var b = rings[r];
                for (int i = 0; i < a.Length; i++)
                {
                    int j = (i + 1) % a.Length;
                    AddTri(v, t, a[i], b[i], b[j]);
                    AddTri(v, t, a[i], b[j], a[j]);
                }
            }
            if (capBottom) Fan(v, t, rings[0], true);
            if (capTop) Fan(v, t, rings[rings.Count - 1], false);
        }

        static void Fan(List<Vector3> v, List<int> t, Vector3[] ring, bool flip)
        {
            Vector3 c = Vector3.zero; foreach (var p in ring) c += p; c /= ring.Length;
            for (int i = 0; i < ring.Length; i++)
            {
                int j = (i + 1) % ring.Length;
                if (flip) AddTri(v, t, c, ring[i], ring[j]); else AddTri(v, t, c, ring[j], ring[i]);
            }
        }

        static void AddTri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        static Vector3[] Ring(int n, float y, float r, float twist, System.Func<int, float> jitter = null)
        {
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = twist + i * Mathf.PI * 2f / n;
                float rr = r * (jitter != null ? jitter(i) : 1f);
                ring[i] = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
            }
            return ring;
        }

        static Mesh BuildStump(int seed)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var v = new List<Vector3>(); var t = new List<int>();
            const int n = 9;
            float tw = R(0, 6.28f);
            float h = R(0.38f, 0.6f);
            var rings = new List<Vector3[]>
            {
                Ring(n, 0f, 0.36f, tw, i => i % 2 == 0 ? R(1.1f, 1.3f) : R(0.8f, 0.9f)),   // kök çıkıntıları
                Ring(n, 0.08f, 0.3f, tw, i => i % 2 == 0 ? 1.05f : 0.92f),
                Ring(n, h * 0.6f, 0.27f, tw, i => R(0.95f, 1.05f)),
                Ring(n, h, 0.26f, tw, i => R(0.96f, 1.04f)),
            };
            // Üst kesik hafif eğik ve tırtıklı
            var top = rings[3];
            Vector3 tilt = new Vector3(R(-1, 1), 0, R(-1, 1)).normalized;
            for (int i = 0; i < n; i++) top[i].y += Vector3.Dot(top[i], tilt) * 0.25f + R(-0.015f, 0.015f);
            Loft(v, t, rings, false, true);
            return Faceted("LowPolyStump", v, t, false);
        }

        static Mesh BuildLog(int seed)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var v = new List<Vector3>(); var t = new List<int>();
            const int n = 7;
            float tw = R(0, 6.28f);
            float r0 = R(0.15f, 0.19f);
            var rings = new List<Vector3[]>();
            for (int k = 0; k <= 4; k++)
            {
                float z = Mathf.Lerp(0.5f, -0.5f, k / 4f); // +z'den -z'ye: yüz normalleri dışa baksın
                var ring = Ring(n, 0f, r0 * Mathf.Lerp(1.1f, 0.85f, k / 4f), tw + k * 0.2f, i => R(0.93f, 1.07f));
                // halka XY düzleminde dursun (gövde z boyunca yatar)
                for (int i = 0; i < n; i++) ring[i] = new Vector3(ring[i].x, ring[i].z + r0, z);
                rings.Add(ring);
            }
            Loft(v, t, rings, true, true);
            // Kırık dal çıkıntısı
            Vector3 basePos = new Vector3(0, r0 * 1.9f, R(-0.2f, 0.2f));
            Vector3 dir = new Vector3(R(-0.6f, 0.6f), 1f, R(-0.4f, 0.4f)).normalized;
            Vector3 side = Vector3.Cross(dir, Vector3.forward).normalized, side2 = Vector3.Cross(dir, side);
            var b0 = new Vector3[5]; var b1 = new Vector3[5];
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5;
                Vector3 o = side * Mathf.Cos(a) - side2 * Mathf.Sin(a); // dışa bakan yüzler için ters yön
                b0[i] = basePos - dir * 0.05f + o * 0.05f;
                b1[i] = basePos + dir * R(0.18f, 0.28f) + o * 0.025f;
            }
            Loft(v, t, new List<Vector3[]> { b0, b1 }, false, true);
            return Faceted("LowPolyLog", v, t, false);
        }

        static void BuildMushroom(int seed, out Mesh stem, out Mesh cap)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            const int n = 7;
            float tw = R(0, 6.28f);
            float h = R(0.2f, 0.3f), lean = R(-0.04f, 0.04f);
            var sv = new List<Vector3>(); var st = new List<int>();
            var s0 = Ring(n, 0f, 0.04f, tw); var s1 = Ring(n, h, 0.03f, tw);
            for (int i = 0; i < n; i++) s1[i].x += lean;
            Loft(sv, st, new List<Vector3[]> { s0, s1 }, false, false);
            stem = Faceted("MushroomStem", sv, st, false);

            var cv = new List<Vector3>(); var ct = new List<int>();
            float cr = R(0.1f, 0.15f);
            var c0 = Ring(n, h - 0.01f, cr, tw, i => R(0.95f, 1.05f));
            var c1 = Ring(n, h + cr * 0.35f, cr * 0.8f, tw + 0.2f);
            var c2 = Ring(n, h + cr * 0.6f, cr * 0.35f, tw + 0.4f);
            foreach (var ring in new[] { c0, c1, c2 }) for (int i = 0; i < n; i++) ring[i].x += lean;
            Loft(cv, ct, new List<Vector3[]> { c0, c1, c2 }, true, true);
            cap = Faceted("MushroomCap", cv, ct, false);
        }

        // ------------------------------------------------------------------ Sarkan kök / sarmaşık
        public const int RootVariants = 4;
        static Mesh[] roots;

        /// <summary>Duvardan sarkan kök teli: y=0 (tutunma) → y=-1 (uç), dalgalı, incelen, 1-2 yan dalcık.</summary>
        public static Mesh Root(int variant)
        {
            if (roots == null || roots[0] == null) { roots = new Mesh[RootVariants]; for (int i = 0; i < RootVariants; i++) roots[i] = BuildRoot(2100 + i * 19); }
            return roots[((variant % RootVariants) + RootVariants) % RootVariants];
        }

        static Mesh BuildRoot(int seed)
        {
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var v = new List<Vector3>(); var t = new List<int>();

            void Strand(Vector3 top, Vector3 bottom, float r0, float r1, int segs, float wiggle)
            {
                // Aşağıdan yukarı halkalar (yüz normalleri dışa)
                var rings = new List<Vector3[]>();
                float ph = R(0, 6.28f);
                for (int k = segs; k >= 0; k--)
                {
                    float f = k / (float)segs;                       // 0 = üst, 1 = uç
                    Vector3 c = Vector3.Lerp(top, bottom, f);
                    c += new Vector3(Mathf.Sin(f * 7f + ph), 0, Mathf.Cos(f * 5f + ph * 1.3f)) * wiggle * f;
                    var ring = Ring(5, 0f, Mathf.Lerp(r0, r1, f), ph);
                    for (int i = 0; i < ring.Length; i++) ring[i] += c;
                    rings.Add(ring);
                }
                Loft(v, t, rings, false, false);
            }

            Strand(Vector3.zero, new Vector3(R(-0.06f, 0.06f), -1f, R(-0.06f, 0.06f)), 0.035f, 0.004f, 8, 0.05f);
            int side = rnd.Next(1, 3);
            for (int s = 0; s < side; s++)
            {
                float y = -R(0.2f, 0.6f);
                Vector3 from = new Vector3(0, y, 0);
                Vector3 to = from + new Vector3(R(-0.12f, 0.12f), -R(0.15f, 0.35f), R(-0.12f, 0.12f));
                Strand(from, to, 0.018f, 0.003f, 4, 0.02f);
            }
            return Faceted("HangingRoot", v, t, false);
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
