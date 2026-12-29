using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Pitched roofs for the OpenStreetMap buildings: gabled, hipped, pyramidal and skillion roofs over the
    /// footprint's minimum-area bounding rectangle. The walls stop at the eave and the footprint is
    /// closed with a flat cap there, so irregular outlines have no holes.
    /// </summary>
    public static class Roofs
    {
        /// <summary>Minimum-area rectangle: centre, long axis, half length and half width.</summary>
        public static (Vector2 c, Vector2 u, float L, float W) Box(List<Vector2> poly)
        {
            float best = float.MaxValue;
            (Vector2, Vector2, float, float) res = (Vector2.zero, Vector2.right, 1, 1);
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 e = poly[(i + 1) % poly.Count] - poly[i];
                if (e.sqrMagnitude < 0.01f) continue;
                Vector2 u = e.normalized, v = new Vector2(-u.y, u.x);
                float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
                foreach (var p in poly)
                {
                    float a = Vector2.Dot(p, u), b = Vector2.Dot(p, v);
                    u0 = Mathf.Min(u0, a); u1 = Mathf.Max(u1, a); v0 = Mathf.Min(v0, b); v1 = Mathf.Max(v1, b);
                }
                float area = (u1 - u0) * (v1 - v0);
                if (area < best)
                {
                    best = area;
                    Vector2 c = u * ((u0 + u1) / 2) + v * ((v0 + v1) / 2);
                    float L = (u1 - u0) / 2, W = (v1 - v0) / 2;
                    res = L >= W ? (c, u, L, W) : (c, v, W, L);
                }
            }
            return res;
        }

        /// <summary>Roof shape for a building: OSM roof:shape, or a sensible default for houses.</summary>
        public static string ShapeFor(string osmShape, string type, float area)
        {
            if (!string.IsNullOrEmpty(osmShape))
            {
                switch (osmShape)
                {
                    case "gabled": case "hipped": case "pyramidal": case "skillion": case "flat": return osmShape;
                    case "half-hipped": case "mansard": case "gambrel": case "many": case "round": case "dome": case "saltbox": return "hipped";
                    default: return "flat";
                }
            }
            switch (type)
            {
                case "house": case "detached": case "semidetached_house": case "bungalow": case "farm": case "cabin":
                case "allotment_house": case "hut": case "chapel": case "church":
                    return area < 140 ? "gabled" : "hipped";
                case "terrace":
                    return "gabled";
                default:
                    return "flat";
            }
        }

        static void Tri(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) { var t = b; b = c; c = t; }
            float s = 0.4f;
            mb.Triangle(m, a, b, c, new Vector2(a.x + a.z, a.y) * s, new Vector2(b.x + b.z, b.y) * s, new Vector2(c.x + c.z, c.y) * s);
        }

        static void QuadOut(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(mb, m, a, b, c, outward);
            Tri(mb, m, a, c, d, outward);
        }

        // a roof plane seen from both sides: the overhang's underside shows when you look up at the eaves from the street
        static void TriBoth(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Tri(mb, m, a, b, c, outward);
            Tri(mb, Mats.Soffit, a, b, c, -outward);
        }

        static void QuadBoth(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            TriBoth(mb, m, a, b, c, outward);
            TriBoth(mb, m, a, c, d, outward);
        }

        /// <summary>Builds the roof on top of walls that end at 'eave'. Returns the ridge height above the eave.</summary>
        public static float Add(MeshBuilder mb, List<Vector2> poly, float eave, string shape, float height, Material roof, Material gable)
        {
            mb.Polygon(Mats.Roof, poly, eave, true);
            if (shape == "flat") return 0;
            var (c, u, L, W) = Box(poly);
            Vector2 v = new Vector2(-u.y, u.x);
            const float over = 0.35f;
            float Lo = L + over, Wo = W + over;
            float h = height > 0 ? height : Mathf.Clamp(W * 0.85f, 1.6f, 5.5f);
            float y0 = eave - over * h / Mathf.Max(W, 0.5f);       // eave drops a little at the overhang
            Vector3 P(Vector2 p, float y) => new Vector3(p.x, y, p.y);
            Vector2 A = c - u * Lo - v * Wo, B = c + u * Lo - v * Wo, C = c + u * Lo + v * Wo, D = c - u * Lo + v * Wo;
            Vector3 up = Vector3.up;
            switch (shape)
            {
                case "gabled":
                {
                    Vector3 r0 = P(c - u * Lo, eave + h), r1 = P(c + u * Lo, eave + h);
                    Vector3 nv = new Vector3(v.x, 0, v.y);
                    QuadBoth(mb, roof, P(A, y0), P(B, y0), r1, r0, up - nv);
                    QuadBoth(mb, roof, P(D, y0), P(C, y0), r1, r0, up + nv);
                    Vector3 nu = new Vector3(u.x, 0, u.y);
                    Tri(mb, gable, P(c - u * L - v * W, eave), P(c - u * L + v * W, eave), P(c - u * L, eave + h * (W / Wo)), -nu);
                    Tri(mb, gable, P(c + u * L - v * W, eave), P(c + u * L + v * W, eave), P(c + u * L, eave + h * (W / Wo)), nu);
                    break;
                }
                case "hipped":
                {
                    float rl = Mathf.Max(0, Lo - Wo);
                    Vector3 r0 = P(c - u * rl, eave + h), r1 = P(c + u * rl, eave + h);
                    Vector3 nv = new Vector3(v.x, 0, v.y), nu = new Vector3(u.x, 0, u.y);
                    QuadBoth(mb, roof, P(A, y0), P(B, y0), r1, r0, up - nv);
                    QuadBoth(mb, roof, P(D, y0), P(C, y0), r1, r0, up + nv);
                    TriBoth(mb, roof, P(A, y0), P(D, y0), r0, up - nu);
                    TriBoth(mb, roof, P(B, y0), P(C, y0), r1, up + nu);
                    break;
                }
                case "pyramidal":
                {
                    Vector3 apex = P(c, eave + h);
                    Vector2[] q = { A, B, C, D };
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2 m2 = (q[i] + q[(i + 1) % 4]) * 0.5f - c;
                        TriBoth(mb, roof, P(q[i], y0), P(q[(i + 1) % 4], y0), apex, up + new Vector3(m2.x, 0, m2.y).normalized);
                    }
                    break;
                }
                case "skillion":
                {
                    float hs = Mathf.Min(h, 2.2f);
                    Vector3 nv = new Vector3(v.x, 0, v.y);
                    QuadBoth(mb, roof, P(A, y0), P(B, y0), P(C, eave + hs), P(D, eave + hs), up - nv);
                    QuadOut(mb, gable, P(c + u * L + v * W, eave), P(c + u * L + v * W, eave + hs), P(c - u * L + v * W, eave + hs), P(c - u * L + v * W, eave), nv);
                    // close both ends under the slope, so you never look into the roof from the side
                    Vector3 nu = new Vector3(u.x, 0, u.y);
                    Tri(mb, gable, P(c - u * L - v * W, eave), P(c - u * L + v * W, eave), P(c - u * L + v * W, eave + hs), -nu);
                    Tri(mb, gable, P(c + u * L - v * W, eave), P(c + u * L + v * W, eave), P(c + u * L + v * W, eave + hs), nu);
                    h = hs;
                    break;
                }
            }
            return h;
        }

        /// <summary>OSM colour value (#rrggbb or a colour name) → Color, or null.</summary>
        public static Color? ParseColour(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            if (ColorUtility.TryParseHtmlString(s.StartsWith("#") ? s : "#" + s, out var c)) return c;
            switch (s.ToLowerInvariant())
            {
                case "red": return new Color(0.62f, 0.22f, 0.16f);
                case "brown": return new Color(0.42f, 0.3f, 0.22f);
                case "grey": case "gray": return new Color(0.55f, 0.55f, 0.55f);
                case "darkgrey": case "darkgray": return new Color(0.3f, 0.3f, 0.3f);
                case "white": return new Color(0.92f, 0.92f, 0.9f);
                case "black": return new Color(0.12f, 0.12f, 0.12f);
                case "yellow": return new Color(0.9f, 0.8f, 0.45f);
                case "beige": case "cream": return new Color(0.9f, 0.85f, 0.72f);
                case "green": return new Color(0.35f, 0.5f, 0.35f);
                case "blue": return new Color(0.35f, 0.45f, 0.6f);
                case "orange": return new Color(0.85f, 0.55f, 0.3f);
            }
            if (ColorUtility.TryParseHtmlString(s, out c)) return c;
            return null;
        }
    }
}
