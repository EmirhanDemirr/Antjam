using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Wings
{
    /// <summary>Çizilen 2D kanat polygonundan ince, çift yüzlü 3D mesh üretir.</summary>
    public static class WingMeshBuilder
    {
        /// <param name="mirrorX">Sol kanat için true.</param>
        public static Mesh Build(IList<Vector2> poly, bool mirrorX, float thickness = 0.025f, Mesh reuse = null)
        {
            int n = poly.Count;
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++) pts[i] = new Vector2(mirrorX ? -poly[i].x : poly[i].x, poly[i].y);

            var tris2D = PolygonUtil.Triangulate(pts);
            float h = thickness * 0.5f;

            var verts = new List<Vector3>(n * 2 + n * 4);
            var uvs = new List<Vector2>(verts.Capacity);
            var tris = new List<int>(tris2D.Count * 2 + n * 12);

            // Üst ve alt yüzler
            for (int i = 0; i < n; i++) { verts.Add(new Vector3(pts[i].x, h, pts[i].y)); uvs.Add(UV(pts[i])); }
            for (int i = 0; i < n; i++) { verts.Add(new Vector3(pts[i].x, -h, pts[i].y)); uvs.Add(UV(pts[i])); }

            for (int t = 0; t < tris2D.Count; t += 3)
            {
                int a = tris2D[t], b = tris2D[t + 1], c = tris2D[t + 2];
                // Unity'de ön yüz, bakan kişiye göre saat yönündedir. Yukarıdan (x sağ, z yukarı) bakınca CW = negatif alan.
                if (PolygonUtil.Cross(pts[b] - pts[a], pts[c] - pts[a]) > 0) { int tmp = b; b = c; c = tmp; }
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a + n); tris.Add(c + n); tris.Add(b + n);
            }

            // Kenar duvarları (her iki yöne de çizilir, yön hesabına gerek kalmaz)
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                int baseIdx = verts.Count;
                verts.Add(new Vector3(pts[i].x, h, pts[i].y));
                verts.Add(new Vector3(pts[j].x, h, pts[j].y));
                verts.Add(new Vector3(pts[j].x, -h, pts[j].y));
                verts.Add(new Vector3(pts[i].x, -h, pts[i].y));
                uvs.Add(UV(pts[i])); uvs.Add(UV(pts[j])); uvs.Add(UV(pts[j])); uvs.Add(UV(pts[i]));
                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
            }

            var mesh = reuse != null ? reuse : new Mesh { name = mirrorX ? "Wing_L" : "Wing_R" };
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // (Emir) boya ızgarasıyla birebir: v artık kiriş boyunca 0..1 (eskiden 0..1 dışına taşıyordu)
        static Vector2 UV(Vector2 p) => WingPaint.UV(p);
    }
}
