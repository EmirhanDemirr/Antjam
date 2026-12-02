using System;
using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Cosmetics
{
    /// <summary>
    /// Aksesuar modelleri için küçük prosedürel mesh kurucu:
    ///  - Lathe: (yarıçap, y) profilini y ekseninde döndürür (şapka, taç, küre). Profil (r,y) düzleminde saat yönünün tersine.
    ///  - Extrude: 2B dış hattı (CCW) eğimli kenarlarla kalınlaştırır (cam, kalp, papyon, siperlik).
    ///  - Tube: yol boyunca değişken yarıçaplı, istenirse basık tüp (çerçeve, sap, bıyık, tüy).
    /// Aynı konumdaki tekrarlı profil noktaları keskin kenar (crease) verir.
    /// </summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<int> T = new List<int>();

        public int Add(Vector3 p) { V.Add(p); return V.Count - 1; }
        public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
        public bool Empty => V.Count == 0;
        public (int v, int t) Mark => (V.Count, T.Count);

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(V);
            m.SetTriangles(T, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>İşaretten sonra kurulan geometriyi X'te aynalar (sağ yarıyı kurup sola kopyalamak için).</summary>
        public void MirrorX((int v, int t) from)
        {
            int vc = V.Count, tc = T.Count, off = vc - from.v;
            for (int i = from.v; i < vc; i++) { var p = V[i]; V.Add(new Vector3(-p.x, p.y, p.z)); }
            for (int i = from.t; i < tc; i += 3) Tri(T[i] + off, T[i + 2] + off, T[i + 1] + off);
        }

        // ------------------------------------------------------------ torna
        public void Lathe(IList<Vector2> prof, int seg, Matrix4x4 m)
        {
            int b0 = V.Count, n = prof.Count;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < seg; j++)
                {
                    float a = j * Mathf.PI * 2f / seg;
                    V.Add(m.MultiplyPoint3x4(new Vector3(prof[i].x * Mathf.Cos(a), prof[i].y, prof[i].x * Mathf.Sin(a))));
                }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = b0 + i * seg + j, b = b0 + i * seg + (j + 1) % seg;
                    int c = b0 + (i + 1) * seg + (j + 1) % seg, d = b0 + (i + 1) * seg + j;
                    Quad(a, d, c, b);
                }
        }

        public void Sphere(Vector3 c, Vector3 radii, int seg, Matrix4x4 m)
        {
            var prof = new List<Vector2>();
            int rings = Mathf.Max(4, seg / 2);
            for (int i = 0; i <= rings; i++)
            {
                float a = i * Mathf.PI / rings;
                prof.Add(new Vector2(Mathf.Max(0.0001f, Mathf.Sin(a)), -Mathf.Cos(a)));
            }
            Lathe(prof, seg, m * Matrix4x4.TRS(c, Quaternion.identity, radii));
        }

        // ------------------------------------------------------------ ekstrüzyon
        public void Extrude(IList<Vector2> outline, float depth, float bevel, Matrix4x4 m)
        {
            int n = outline.Count;
            var inset = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = outline[(i + n - 1) % n], p1 = outline[i], p2 = outline[(i + 1) % n];
                Vector2 e0 = (p1 - p0).normalized, e1 = (p2 - p1).normalized;
                Vector2 nv = (new Vector2(e0.y, -e0.x) + new Vector2(e1.y, -e1.x)).normalized;
                inset[i] = p1 - nv * bevel;
            }
            float hz = depth * 0.5f;
            var rings = new List<(IList<Vector2> pts, float z)>();
            if (bevel > 0f)
            {
                rings.Add((inset, hz));
                rings.Add((outline, hz - bevel));
                rings.Add((outline, -hz + bevel));
                rings.Add((inset, -hz));
            }
            else { rings.Add((outline, hz)); rings.Add((outline, -hz)); }

            int b0 = V.Count;
            foreach (var r in rings)
                for (int i = 0; i < n; i++) V.Add(m.MultiplyPoint3x4(new Vector3(r.pts[i].x, r.pts[i].y, r.z)));
            for (int k = 0; k < rings.Count - 1; k++)
                for (int i = 0; i < n; i++)
                {
                    int a = b0 + k * n + i, b = b0 + k * n + (i + 1) % n;
                    int c = b0 + (k + 1) * n + (i + 1) % n, d = b0 + (k + 1) * n + i;
                    Quad(a, d, c, b);
                }

            var tris = Triangulate(rings[0].pts);
            int f0 = V.Count;
            for (int i = 0; i < n; i++) V.Add(m.MultiplyPoint3x4(new Vector3(rings[0].pts[i].x, rings[0].pts[i].y, hz)));
            int k0 = V.Count;
            var back = rings[rings.Count - 1].pts;
            for (int i = 0; i < n; i++) V.Add(m.MultiplyPoint3x4(new Vector3(back[i].x, back[i].y, -hz)));
            for (int i = 0; i < tris.Count; i += 3)
            {
                Tri(f0 + tris[i], f0 + tris[i + 1], f0 + tris[i + 2]);
                Tri(k0 + tris[i], k0 + tris[i + 2], k0 + tris[i + 1]);
            }
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
            => Cross(b - a, p - a) >= 0f && Cross(c - b, p - b) >= 0f && Cross(a - c, p - c) >= 0f;

        /// <summary>Kulak kırpma (CCW basit çokgen).</summary>
        public static List<int> Triangulate(IList<Vector2> p)
        {
            var idx = new List<int>();
            for (int i = 0; i < p.Count; i++) idx.Add(i);
            var tris = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (Cross(p[b] - p[a], p[c] - p[b]) <= 1e-9f) continue;
                    bool inside = false;
                    foreach (int k in idx)
                    {
                        if (k == a || k == b || k == c) continue;
                        if (InTri(p[k], p[a], p[b], p[c])) { inside = true; break; }
                    }
                    if (inside) continue;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) idx.RemoveAt(0);   // bozuk köşe: atla
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }

        // ------------------------------------------------------------ tüp
        /// <param name="flat">B ekseninde basıklık (1 = yuvarlak).</param>
        public void Tube(IList<Vector3> path, Func<float, float> radius, int sides, bool closed, Matrix4x4 m, float flat = 1f, Vector3? normalHint = null)
        {
            int n = path.Count;
            if (n < 2) return;
            var tan = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = closed ? path[(i + n - 1) % n] : path[Mathf.Max(0, i - 1)];
                Vector3 next = closed ? path[(i + 1) % n] : path[Mathf.Min(n - 1, i + 1)];
                tan[i] = (next - prev).normalized;
            }
            Vector3 hint = normalHint ?? (Mathf.Abs(tan[0].y) < 0.9f ? Vector3.up : Vector3.right);
            Vector3 N = Vector3.Cross(hint, tan[0]).normalized;
            if (normalHint.HasValue) N = Vector3.ProjectOnPlane(normalHint.Value, tan[0]).normalized;
            int b0 = V.Count;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) N = Vector3.ProjectOnPlane(N, tan[i]).normalized;
                Vector3 B = Vector3.Cross(N, tan[i]);
                float t = closed ? i / (float)n : i / (float)(n - 1);
                float r = radius(t);
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    V.Add(m.MultiplyPoint3x4(path[i] + (N * Mathf.Cos(a) + B * Mathf.Sin(a) * flat) * r));
                }
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int i1 = (i + 1) % n;
                for (int k = 0; k < sides; k++)
                {
                    int a = b0 + i * sides + k, b = b0 + i * sides + (k + 1) % sides;
                    int c = b0 + i1 * sides + (k + 1) % sides, d = b0 + i1 * sides + k;
                    Quad(a, d, c, b);
                }
            }
            if (closed) return;
            int s = Add(m.MultiplyPoint3x4(path[0])), e = Add(m.MultiplyPoint3x4(path[n - 1]));
            int last = b0 + (n - 1) * sides;
            for (int k = 0; k < sides; k++)
            {
                Tri(s, b0 + k, b0 + (k + 1) % sides);
                Tri(e, last + (k + 1) % sides, last + k);
            }
        }

        // ------------------------------------------------------------ eğri yardımcıları
        /// <summary>Catmull-Rom ile yumuşatılmış açık yol.</summary>
        public static List<Vector3> Smooth(IList<Vector3> p, int perSeg)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector3 p0 = p[Mathf.Max(0, i - 1)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(p.Count - 1, i + 2)];
                for (int s = 0; s < perSeg; s++)
                {
                    float t = s / (float)perSeg, t2 = t * t, t3 = t2 * t;
                    o.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            o.Add(p[p.Count - 1]);
            return o;
        }

        /// <summary>Kapalı çokgen köşe yuvarlatma (Chaikin).</summary>
        public static List<Vector2> Chaikin(IList<Vector2> p, int iterations)
        {
            var cur = new List<Vector2>(p);
            for (int it = 0; it < iterations; it++)
            {
                var nx = new List<Vector2>();
                for (int i = 0; i < cur.Count; i++)
                {
                    Vector2 a = cur[i], b = cur[(i + 1) % cur.Count];
                    nx.Add(Vector2.Lerp(a, b, 0.25f));
                    nx.Add(Vector2.Lerp(a, b, 0.75f));
                }
                cur = nx;
            }
            return cur;
        }

        public static List<Vector2> Circle(float r, int n, Vector2 c = default)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; o.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
            return o;
        }

        public static List<Vector3> To3(IList<Vector2> p, float z = 0f)
        {
            var o = new List<Vector3>(p.Count);
            foreach (var q in p) o.Add(new Vector3(q.x, q.y, z));
            return o;
        }
    }
}
