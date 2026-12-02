using System.Collections.Generic;
using Antjam.Core;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Bir objeyi düzlemle ikiye keser (kesik yüzü kapatılır), iki yarıyı birbirinden ayrılarak savurur,
    /// yarılar anlık bembeyaz yanar, sonra küçülüp kaybolur. Kiwi uçarken bir objenin içinden geçtiğinde kullanılır.
    /// Dışbükeye yakın mesh'lerde (kaya vb.) doğru kapak üretir.
    /// </summary>
    public static class MeshSlicer
    {
        /// <param name="planePoint">Kesme düzleminin bir noktası (dünya)</param>
        /// <param name="planeNormal">Kesme düzleminin normali (dünya); yarılar bu yönde ayrılır</param>
        /// <param name="velocity">Objenin kendi hızı (yarılar bunu taşır)</param>
        /// <param name="push">Kesen şeyin yönü × hız payı (yarılar o yöne savrulur)</param>
        public static bool Slice(MeshFilter src, Material mat, Vector3 planePoint, Vector3 planeNormal, Vector3 velocity, Vector3 push, float separate = 5f)
        {
            if (src == null || src.sharedMesh == null || mat == null) return false;
            var tr = src.transform;
            Mesh mesh = src.sharedMesh;
            if (!mesh.isReadable) return false;

            Vector3 p = tr.InverseTransformPoint(planePoint);
            Vector3 n = tr.localToWorldMatrix.transpose.MultiplyVector(planeNormal).normalized;

            var verts = mesh.vertices;
            var norms = mesh.normals;
            var uvs = mesh.uv;
            bool hasN = norms != null && norms.Length == verts.Length;
            bool hasUV = uvs != null && uvs.Length == verts.Length;
            var tris = mesh.triangles;

            var A = new Half(); var B = new Half();
            var cut = new List<Vector3>();
            var segs = new List<(Vector3, Vector3)>();

            for (int i = 0; i < tris.Length; i += 3)
            {
                int i0 = tris[i], i1 = tris[i + 1], i2 = tris[i + 2];
                V v0 = Make(verts, norms, uvs, hasN, hasUV, i0), v1 = Make(verts, norms, uvs, hasN, hasUV, i1), v2 = Make(verts, norms, uvs, hasN, hasUV, i2);
                float d0 = Vector3.Dot(v0.p - p, n), d1 = Vector3.Dot(v1.p - p, n), d2 = Vector3.Dot(v2.p - p, n);
                bool s0 = d0 >= 0f, s1 = d1 >= 0f, s2 = d2 >= 0f;
                if (s0 == s1 && s1 == s2) { (s0 ? A : B).Tri(v0, v1, v2); continue; }

                // Tek kalan köşe hangisi? Diğer ikisi karşı tarafta. Sırayı koruyarak döndür.
                V a, b, c; float da, db, dc;
                if (s0 != s1 && s0 != s2) { a = v0; b = v1; c = v2; da = d0; db = d1; dc = d2; }
                else if (s1 != s0 && s1 != s2) { a = v1; b = v2; c = v0; da = d1; db = d2; dc = d0; }
                else { a = v2; b = v0; c = v1; da = d2; db = d0; dc = d1; }
                V ab = Lerp(a, b, da / (da - db));
                V ac = Lerp(a, c, da / (da - dc));
                Half lone = da >= 0f ? A : B, pair = da >= 0f ? B : A;
                lone.Tri(a, ab, ac);
                pair.Tri(ab, b, c);
                pair.Tri(ab, c, ac);
                segs.Add((ab.p, ac.p));
                cut.Add(ab.p); cut.Add(ac.p);
            }
            if (A.Count == 0 || B.Count == 0 || segs.Count == 0) return false;

            // Kapak: kesik noktalarının ortasından yelpaze
            Vector3 center = Vector3.zero;
            foreach (var q in cut) center += q;
            center /= cut.Count;
            foreach (var (q0, q1) in segs)
            {
                A.Cap(center, q0, q1, -n); // A pozitif taraf: kesik yüzü -n'e bakar
                B.Cap(center, q0, q1, n);
            }

            Spawn(A, tr, mat, velocity + push + tr.TransformDirection(n).normalized * separate);
            Spawn(B, tr, mat, velocity + push - tr.TransformDirection(n).normalized * separate);
            return true;
        }

        struct V { public Vector3 p, n; public Vector2 uv; }

        static V Make(Vector3[] v, Vector3[] n, Vector2[] uv, bool hasN, bool hasUV, int i)
            => new V { p = v[i], n = hasN ? n[i] : Vector3.up, uv = hasUV ? uv[i] : Vector2.zero };

        static V Lerp(V a, V b, float t)
            => new V { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t).normalized, uv = Vector2.Lerp(a.uv, b.uv, t) };

        class Half
        {
            public readonly List<Vector3> p = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
            public int Count => t.Count;

            public void Tri(V a, V b, V c)
            {
                int i = p.Count;
                p.Add(a.p); p.Add(b.p); p.Add(c.p);
                n.Add(a.n); n.Add(b.n); n.Add(c.n);
                uv.Add(a.uv); uv.Add(b.uv); uv.Add(c.uv);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            public void Cap(Vector3 c, Vector3 q0, Vector3 q1, Vector3 facing)
            {
                if (Vector3.Dot(Vector3.Cross(q0 - c, q1 - c), facing) < 0f) (q0, q1) = (q1, q0);
                int i = p.Count;
                p.Add(c); p.Add(q0); p.Add(q1);
                n.Add(facing); n.Add(facing); n.Add(facing);
                uv.Add(Vector2.zero); uv.Add(Vector2.zero); uv.Add(Vector2.zero);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
        }

        static void Spawn(Half h, Transform src, Material mat, Vector3 vel)
        {
            // Mesh'i kendi merkezine taşı: rigidbody doğal dönsün
            Vector3 c = Vector3.zero;
            foreach (var q in h.p) c += q;
            c /= h.p.Count;
            for (int i = 0; i < h.p.Count; i++) h.p[i] -= c;

            var m = new Mesh { name = "SliceHalf" };
            m.SetVertices(h.p); m.SetNormals(h.n); m.SetUVs(0, h.uv); m.SetTriangles(h.t, 0);
            m.RecalculateBounds();

            var go = new GameObject("SliceHalf");
            go.transform.SetPositionAndRotation(src.TransformPoint(c), src.rotation);
            go.transform.localScale = src.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearVelocity = vel;
            rb.angularVelocity = Random.insideUnitSphere * 6f;
            go.AddComponent<SliceHalf>().Init(mat, m);
        }
    }

    /// <summary>Kesilmiş yarı: anlık beyaz yanar, bir süre savrulur, sonra küçülüp kaybolur.</summary>
    public class SliceHalf : MonoBehaviour
    {
        public float flashTime = 0.12f, life = 2.6f, shrinkTime = 0.6f;
        Material mat; Mesh mesh; float age; Vector3 baseScale; MeshRenderer rend;

        public void Init(Material m, Mesh owned)
        {
            mat = m; mesh = owned;
            rend = GetComponent<MeshRenderer>();
            baseScale = transform.localScale;
            rend.sharedMaterial = HitFlash.White;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (rend != null && rend.sharedMaterial != mat && age >= flashTime) rend.sharedMaterial = mat;
            if (age > life)
            {
                float k = (age - life) / shrinkTime;
                transform.localScale = baseScale * Mathf.Max(0f, 1f - k);
                if (k >= 1f) Destroy(gameObject);
            }
        }

        void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
