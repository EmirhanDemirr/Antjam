using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Wings
{
    /// <summary>2D polygon yardımcıları: Shoelace alanı, basitlik kontrolü, ear-clipping üçgenleme.</summary>
    public static class PolygonUtil
    {
        public static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>Shoelace formülü. Pozitif = saat yönünün tersi (CCW).</summary>
        public static float SignedArea(IList<Vector2> p)
        {
            float a = 0f;
            for (int i = 0, n = p.Count; i < n; i++)
            {
                Vector2 c = p[i], d = p[(i + 1) % n];
                a += c.x * d.y - d.x * c.y;
            }
            return a * 0.5f;
        }

        public static float Area(IList<Vector2> p) => Mathf.Abs(SignedArea(p));

        public static float Perimeter(IList<Vector2> p)
        {
            float s = 0f;
            for (int i = 0, n = p.Count; i < n; i++) s += Vector2.Distance(p[i], p[(i + 1) % n]);
            return s;
        }

        /// <summary>Kenarlar birbirini kesmiyorsa true.</summary>
        public static bool IsSimple(IList<Vector2> p)
        {
            int n = p.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % n];
                for (int j = i + 1; j < n; j++)
                {
                    int jn = (j + 1) % n;
                    if (j == i || jn == i || j == (i + 1) % n) continue; // komşu kenarlar
                    if (SegmentsIntersect(a, b, p[j], p[jn])) return false;
                }
            }
            return true;
        }

        static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float d1 = Cross(d - c, a - c), d2 = Cross(d - c, b - c);
            float d3 = Cross(b - a, c - a), d4 = Cross(b - a, d - a);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) &&
                   ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        public static bool PointInPolygon(Vector2 pt, IList<Vector2> poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > pt.y) != (b.y > pt.y) &&
                    pt.x < (b.x - a.x) * (pt.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>Ear clipping. Basit (kendini kesmeyen) polygon için üçgen indeksleri döner.</summary>
        public static List<int> Triangulate(IList<Vector2> p)
        {
            var result = new List<int>();
            int n = p.Count;
            if (n < 3) return result;

            var idx = new List<int>(n);
            for (int i = 0; i < n; i++) idx.Add(i);
            if (SignedArea(p) < 0) idx.Reverse(); // CCW çalış

            int guard = 0;
            while (idx.Count > 3 && guard++ < 4 * n)
            {
                bool clipped = false;
                int c = idx.Count;
                for (int i = 0; i < c; i++)
                {
                    int i0 = idx[(i - 1 + c) % c], i1 = idx[i], i2 = idx[(i + 1) % c];
                    Vector2 a = p[i0], b = p[i1], d = p[i2];
                    if (Cross(b - a, d - b) <= 1e-7f) continue; // içbükey köşe

                    bool contains = false;
                    for (int k = 0; k < c; k++)
                    {
                        int ik = idx[k];
                        if (ik == i0 || ik == i1 || ik == i2) continue;
                        if (PointInTriangle(p[ik], a, b, d)) { contains = true; break; }
                    }
                    if (contains) continue;

                    result.Add(i0); result.Add(i1); result.Add(i2);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break; // dejenere polygon
            }
            if (idx.Count == 3) { result.Add(idx[0]); result.Add(idx[1]); result.Add(idx[2]); }
            return result;
        }

        static bool PointInTriangle(Vector2 pt, Vector2 a, Vector2 b, Vector2 c)
        {
            float c1 = Cross(b - a, pt - a), c2 = Cross(c - b, pt - b), c3 = Cross(a - c, pt - c);
            bool neg = c1 < 0 || c2 < 0 || c3 < 0;
            bool pos = c1 > 0 || c2 > 0 || c3 > 0;
            return !(neg && pos);
        }
    }
}
