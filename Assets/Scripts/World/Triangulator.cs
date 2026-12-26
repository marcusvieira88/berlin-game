using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>Ear-clipping triangulation for simple polygons. Output triangles are CCW (x right, y up).</summary>
    public static class Triangulator
    {
        public static float SignedArea(IList<Vector2> p)
        {
            float a = 0;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                a += p[j].x * p[i].y - p[i].x * p[j].y;
            return a * 0.5f;
        }

        public static List<int> Triangulate(IList<Vector2> poly)
        {
            var result = new List<int>();
            int n = poly.Count;
            if (n < 3) return result;
            var V = new List<int>(n);
            bool ccw = SignedArea(poly) > 0;
            for (int i = 0; i < n; i++) V.Add(ccw ? i : n - 1 - i);

            int guard = 0;
            while (V.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < V.Count; i++)
                {
                    int a = V[(i + V.Count - 1) % V.Count], b = V[i], c = V[(i + 1) % V.Count];
                    Vector2 A = poly[a], B = poly[b], C = poly[c];
                    float cross = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
                    if (cross <= 1e-6f) continue; // reflex or degenerate
                    bool inside = false;
                    for (int k = 0; k < V.Count; k++)
                    {
                        int p = V[k];
                        if (p == a || p == b || p == c) continue;
                        if (PointInTri(poly[p], A, B, C)) { inside = true; break; }
                    }
                    if (inside) continue;
                    result.Add(a); result.Add(b); result.Add(c);
                    V.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    // degenerate polygon: fall back to a fan for the rest
                    for (int i = 1; i < V.Count - 1; i++) { result.Add(V[0]); result.Add(V[i]); result.Add(V[i + 1]); }
                    return result;
                }
            }
            if (V.Count == 3) { result.Add(V[0]); result.Add(V[1]); result.Add(V[2]); }
            return result;
        }

        static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(p, a, b), d2 = Sign(p, b, c), d3 = Sign(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static float Sign(Vector2 p1, Vector2 p2, Vector2 p3) =>
            (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);

        public static bool PointInPolygon(Vector2 p, IList<Vector2> poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>Distance from origin along dir to the polygon boundary (first hit), or fallback.</summary>
        public static float RayToPolygon(Vector2 origin, Vector2 dir, IList<Vector2> poly, float fallback = 10f)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[j], b = poly[i];
                Vector2 e = b - a;
                float den = dir.x * e.y - dir.y * e.x;
                if (Mathf.Abs(den) < 1e-6f) continue;
                Vector2 ao = a - origin;
                float t = (ao.x * e.y - ao.y * e.x) / den;
                float u = (ao.x * dir.y - ao.y * dir.x) / den;
                if (t > 0.01f && u >= 0 && u <= 1 && t < best) best = t;
            }
            return best == float.MaxValue ? fallback : best;
        }
    }
}
