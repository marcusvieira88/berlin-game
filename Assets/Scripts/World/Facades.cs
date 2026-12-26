using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>One building on Alt-Stralau as it looks from the street (Resources/World/facades.json).</summary>
    [Serializable]
    public class FacadeData
    {
        public long id;
        public string addr, style, roof, wall, frame, plinth, window, balconies, roofColour, note;
        public int storeys;
        public float bay, storeyH;
        public bool penthouse;
        public string[] sequence;
    }

    [Serializable]
    class FacadeFile { public FacadeData[] buildings; }

    /// <summary>
    /// Street-accurate buildings for Alt-Stralau: storeys, window rhythm and type, plaster/brick colours, plinths,
    /// mansards with dormers, set-back top storeys, balconies and loggias, colour rows of townhouses and the
    /// Dorfkirche with its tower. Everything else on the map keeps the generic OSM look.
    /// </summary>
    public static class Facades
    {
        static Dictionary<long, FacadeData> map;

        public static bool TryGet(long id, out FacadeData f)
        {
            if (map == null)
            {
                map = new Dictionary<long, FacadeData>();
                var ta = Resources.Load<TextAsset>("World/facades");
                if (ta != null)
                    foreach (var b in JsonUtility.FromJson<FacadeFile>(ta.text).buildings) map[b.id] = b;
            }
            return map.TryGetValue(id, out f);
        }

        static Color C(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex))
            {
                var h = hex.Trim();
                int sp = h.IndexOf(' ');
                if (sp > 0) h = h.Substring(0, sp);
                if (ColorUtility.TryParseHtmlString(h, out var c)) return c;
            }
            return fallback;
        }

        static bool Brick(FacadeData f) => f.style == "industrial" || f.style == "brick" || f.style == "church" || f.style == "chapel" || f.style == "clubhouse";

        // ------------------------------------------------------------------ build
        public static void Build(MeshBuilder mb, List<Vector2> poly, float baseY, FacadeData f)
        {
            if (f.style == "church") { Church(mb, poly, baseY, f); return; }

            float ground = baseY + 0.4f;
            float sh = f.storeyH > 0 ? f.storeyH : 3f;
            int storeys = Mathf.Max(1, f.storeys);
            float top = ground + storeys * sh;
            bool brick = Brick(f);
            Color wallC = C(f.wall, new Color(0.93f, 0.93f, 0.91f));
            Color frameC = C(f.frame, Color.white);
            bool hasPlinth = !string.IsNullOrEmpty(f.plinth);
            Color plinthC = C(f.plinth, wallC);
            string win = string.IsNullOrEmpty(f.window) ? "square" : f.window;
            float bay = f.bay > 0.8f ? f.bay : 2.6f;

            var plinthMat = Facade(hasPlinth ? plinthC : wallC, frameC, win, brick, f.style == "altbau" && hasPlinth, true);
            var plain = Mats.Colored(hasPlinth ? plinthC * 0.92f : wallC * 0.9f, 0.1f);

            // colour rows (townhouses) split the outline along its long axis
            var colours = new List<Color>();
            if (f.sequence != null) foreach (var s in f.sequence) colours.Add(C(s, wallC));
            if (colours.Count == 0) colours.Add(wallC);
            var box = Roofs.Box(poly);
            Material Upper(int i) => Facade(colours[i], frameC, win, brick, false, false);

            // socket below street level, the ground floor and the upper floors
            Walls(mb, poly, baseY, ground, _ => plain, bay, sh, ground, box, colours.Count);
            if (storeys > 1 || hasPlinth)
            {
                Walls(mb, poly, ground, ground + sh, i => hasPlinth ? plinthMat : Upper(i), bay, sh, ground, box, colours.Count);
                if (storeys > 1) Walls(mb, poly, ground + sh, top, Upper, bay, sh, ground, box, colours.Count);
            }
            else Walls(mb, poly, ground, top, Upper, bay, sh, ground, box, colours.Count);

            // cornice / coping
            Band(mb, poly, top - 0.18f, top + 0.12f, Mats.Colored(Brick(f) ? wallC * 0.8f : Color.Lerp(wallC, Color.white, 0.5f), 0.1f), 0.12f);
            if (f.style == "altbau" && hasPlinth) Band(mb, poly, ground + sh - 0.12f, ground + sh + 0.05f, Mats.Colored(Color.Lerp(wallC, Color.white, 0.6f), 0.1f), 0.08f);

            Balconies(mb, poly, ground, sh, storeys, bay, f);

            // roof
            var roofC = C(f.roofColour, new Color(0.32f, 0.31f, 0.30f));
            switch (f.roof)
            {
                case "mansard": Mansard(mb, box, top, bay, roofC, wallC); break;
                case "gabled": case "hipped":
                    mb.Polygon(Mats.Roof, poly, top, true);
                    Roofs.Add(mb, poly, top + 0.12f, f.roof, 0f, Mats.RoofTiles(roofC), Upper(0));
                    break;
                default:
                    mb.Polygon(Mats.Roof, poly, top + 0.12f, true);
                    if (f.penthouse) Penthouse(mb, box, top + 0.12f, sh, wallC, frameC);
                    break;
            }
        }

        // walls of an outline, with facade UVs: one texture tile = one window bay x one storey
        static void Walls(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Func<int, Material> mat, float bay, float sh, float ground,
                          (Vector2 c, Vector2 u, float L, float W) box, int parts)
        {
            if (y1 - y0 < 0.02f) return;
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 0.05f) continue;
                // split where the edge crosses a boundary between two houses of a row
                var cuts = new List<float> { 0f, 1f };
                if (parts > 1)
                {
                    float pa = Vector2.Dot(a - box.c, box.u) + box.L / 2, pb = Vector2.Dot(b - box.c, box.u) + box.L / 2;
                    for (int i = 1; i < parts; i++)
                    {
                        float x = box.L * i / parts;
                        if ((pa - x) * (pb - x) < 0) cuts.Add((x - pa) / (pb - pa));
                    }
                    cuts.Sort();
                }
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / bay));
                for (int s = 0; s + 1 < cuts.Count; s++)
                {
                    Vector2 p = Vector2.Lerp(a, b, cuts[s]), q = Vector2.Lerp(a, b, cuts[s + 1]);
                    int part = 0;
                    if (parts > 1)
                    {
                        float pm = Vector2.Dot((p + q) * 0.5f - box.c, box.u) + box.L / 2;
                        part = Mathf.Clamp((int)(pm / box.L * parts), 0, parts - 1);
                    }
                    float u0 = cuts[s] * bays, u1 = cuts[s + 1] * bays;
                    float v0 = (y0 - ground) / sh, v1 = (y1 - ground) / sh;
                    if (len < 1.2f) { u0 = 0.02f; u1 = 0.08f; }           // tiny edges: plain wall, no half windows
                    mb.Quad(mat(part), new Vector3(p.x, y0, p.y), new Vector3(p.x, y1, p.y), new Vector3(q.x, y1, q.y), new Vector3(q.x, y0, q.y),
                            new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                }
            }
        }

        // a thin projecting band all round (cornice, coping)
        static void Band(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Material m, float depth)
        {
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                if ((b - a).magnitude < 0.3f) continue;
                Vector2 d = (b - a).normalized, o = new Vector2(d.y, -d.x) * depth;
                mb.Quad(m, V(a + o, y0), V(a + o, y1), V(b + o, y1), V(b + o, y0), 0.5f);
                mb.Quad(m, V(a, y1), V(b, y1), V(b + o, y1), V(a + o, y1), 0.5f);
                mb.Quad(m, V(a + o, y0), V(b + o, y0), V(b, y0), V(a, y0), 0.5f);
            }
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // ------------------------------------------------------------------ balconies, loggias
        static void Balconies(MeshBuilder mb, List<Vector2> poly, float ground, float sh, int storeys, float bay, FacadeData f)
        {
            string kind = f.balconies;
            if (string.IsNullOrEmpty(kind) || kind == "none" || storeys < 2) return;
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;
            var slabM = Mats.Colored(new Color(0.88f, 0.88f, 0.86f), 0.1f);
            var rail = Mats.Colored(new Color(0.35f, 0.36f, 0.38f), 0.4f);
            var wood = Mats.Colored(new Color(0.5f, 0.36f, 0.24f), 0.15f);
            var recess = Mats.Colored(new Color(0.24f, 0.27f, 0.3f), 0.5f);
            var soffit = f.style == "tower" ? Mats.Colored(C("#c9a26b", Color.gray), 0.1f) : Mats.Colored(new Color(0.8f, 0.8f, 0.78f), 0.1f);
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 5f) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / bay));
                float bl = len / bays;
                for (int i = 0; i < bays; i++)
                {
                    bool every = kind == "loggia" && f.style == "tower";
                    if (!every && (i % 2 == 1 || i == 0 && bays > 2 || i == bays - 1 && bays > 2)) continue;
                    float w = Mathf.Min(bl * (every ? 0.9f : 1.6f), 3.6f);
                    Vector2 c = a + d * (bl * (i + 0.5f));
                    Vector2 p = c - d * (w / 2), q = c + d * (w / 2);
                    for (int s = 1; s < storeys; s++)
                    {
                        float y = ground + s * sh;
                        if (kind == "loggia")
                        {
                            // recessed loggia: dark glazing at the back, a wood-lined soffit on top, glass balustrade in front
                            Vector2 lp = c - d * (w * 0.4f), lq = c + d * (w * 0.4f);
                            mb.Quad(recess, V(lp + o * 0.03f, y + 0.05f), V(lp + o * 0.03f, y + sh - 0.6f), V(lq + o * 0.03f, y + sh - 0.6f), V(lq + o * 0.03f, y + 0.05f), 0.5f);
                            mb.Quad(soffit, V(lp + o * 0.03f, y + sh - 0.6f), V(lp + o * 0.03f, y + sh - 0.35f), V(lq + o * 0.03f, y + sh - 0.35f), V(lq + o * 0.03f, y + sh - 0.6f), 0.5f);
                            mb.Wall(Mats.BalconyGlass, lp + o * 0.08f, lq + o * 0.08f, y, y + 1.0f, 0.03f);
                            continue;
                        }
                        float dep = kind == "timber" ? 1.8f : 1.4f;
                        Vector2 p2 = p + o * dep, q2 = q + o * dep;
                        Slab(mb, kind == "timber" ? wood : slabM, p, q, p2, q2, y - 0.2f, y);
                        switch (kind)
                        {
                            case "glass":
                                mb.Wall(Mats.BalconyGlass, p2, q2, y, y + 1.0f, 0.03f);
                                mb.Wall(Mats.BalconyGlass, p, p2, y, y + 1.0f, 0.03f);
                                mb.Wall(Mats.BalconyGlass, q, q2, y, y + 1.0f, 0.03f);
                                mb.Wall(rail, p2, q2, y + 1.0f, y + 1.05f, 0.05f);
                                break;
                            case "trays":
                                mb.Wall(slabM, p2, q2, y, y + 1.0f, 0.12f);
                                mb.Wall(slabM, p, p2, y, y + 1.0f, 0.12f);
                                mb.Wall(slabM, q, q2, y, y + 1.0f, 0.12f);
                                break;
                            case "timber":
                                mb.Wall(wood, p2, q2, y, y + 1.0f, 0.06f);
                                mb.Wall(wood, p2, p2 + o * 0.01f + d * 0.12f, y, y + sh, 0.12f);
                                mb.Wall(wood, q2 - d * 0.12f, q2, y, y + sh, 0.12f);
                                break;
                            default: // metal railing
                                mb.Wall(rail, p2, q2, y + 0.95f, y + 1.0f, 0.04f);
                                mb.Wall(rail, p2, q2, y + 0.45f, y + 0.48f, 0.03f);
                                mb.Wall(rail, p, p2, y + 0.95f, y + 1.0f, 0.04f);
                                mb.Wall(rail, q, q2, y + 0.95f, y + 1.0f, 0.04f);
                                for (int r = 0; r <= 4; r++) { var rp = Vector2.Lerp(p2, q2, r / 4f); mb.Wall(rail, rp - d * 0.02f, rp + d * 0.02f, y, y + 1.0f, 0.04f); }
                                break;
                        }
                    }
                }
            }
        }

        static void Slab(MeshBuilder mb, Material m, Vector2 p, Vector2 q, Vector2 p2, Vector2 q2, float y0, float y1)
        {
            mb.Quad(m, V(p, y1), V(p2, y1), V(q2, y1), V(q, y1), 0.5f);      // top
            mb.Quad(m, V(p, y0), V(q, y0), V(q2, y0), V(p2, y0), 0.5f);      // underside
            mb.Quad(m, V(p2, y0), V(p2, y1), V(q2, y1), V(q2, y0), 0.5f);    // front
            mb.Quad(m, V(p, y0), V(p, y1), V(p2, y1), V(p2, y0), 0.5f);
            mb.Quad(m, V(q2, y0), V(q2, y1), V(q, y1), V(q, y0), 0.5f);
        }

        // ------------------------------------------------------------------ roofs
        static Vector2[] Rect((Vector2 c, Vector2 u, float L, float W) b, float halfL, float halfW)
        {
            Vector2 v = new Vector2(-b.u.y, b.u.x);
            return new[] { b.c - b.u * halfL - v * halfW, b.c + b.u * halfL - v * halfW, b.c + b.u * halfL + v * halfW, b.c - b.u * halfL + v * halfW };
        }

        /// <summary>Berlin mansard: steep slate slopes front and back with dormers, flat top.</summary>
        static void Mansard(MeshBuilder mb, (Vector2 c, Vector2 u, float L, float W) b, float eave, float bay, Color roofC, Color wallC)
        {
            float h = 2.9f, inset = Mathf.Min(1.2f, b.W * 0.2f);
            var lo = Rect(b, b.L / 2 + 0.12f, b.W / 2 + 0.12f);
            var hi = Rect(b, b.L / 2 - 0.15f, b.W / 2 - inset);
            var slate = Mats.RoofTiles(roofC);
            float y1 = eave + h;
            // faces between the lower and upper rectangles (lower rect is CCW in x/z when u x v > 0)
            bool ccw = Triangulator.SignedArea(new List<Vector2>(lo)) > 0;
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                int a = ccw ? i : j, c = ccw ? j : i;
                mb.Quad(slate, V(lo[a], eave), V(hi[a], y1), V(hi[c], y1), V(lo[c], eave), 0.6f);
            }
            mb.Polygon(Mats.Roof, new List<Vector2>(hi), y1, true);
            mb.Polygon(Mats.Roof, new List<Vector2>(lo), eave, true);
            // dormers along both long sides
            Vector2 v = new Vector2(-b.u.y, b.u.x);
            int count = Mathf.Max(1, Mathf.FloorToInt((b.L - 1f) / bay));
            var white = Mats.Colored(Color.Lerp(wallC, Color.white, 0.7f), 0.1f);
            var glass = Mats.Glass;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 o = v * side;
                for (int k = 0; k < count; k++)
                {
                    float t = -b.L / 2 + 0.5f + (b.L - 1f) * (k + 0.5f) / count;
                    Vector2 c = b.c + b.u * t + o * (b.W / 2 - inset * 0.55f);
                    Vector2 p = c - b.u * 0.55f, q = c + b.u * 0.55f;
                    float y0 = eave + 0.7f, yt = eave + 2.2f;
                    // cheeks, face with a window, little flat roof
                    Vector2 pb = p - o * 0.8f, qb = q - o * 0.8f;
                    Vector2 pf = side > 0 ? q : p, qf = side > 0 ? p : q;   // front face wound outward
                    mb.Quad(white, V(pf, y0), V(pf, yt), V(qf, yt), V(qf, y0), 0.5f);
                    Vector2 pi = Vector2.Lerp(pf, qf, 0.18f) + o * 0.02f, qi = Vector2.Lerp(pf, qf, 0.82f) + o * 0.02f;
                    mb.Quad(glass, V(pi, y0 + 0.15f), V(pi, yt - 0.15f), V(qi, yt - 0.15f), V(qi, y0 + 0.15f), 1f);
                    if (side > 0) { mb.Quad(white, V(pb, y0), V(pb, yt), V(p, yt), V(p, y0), 0.5f); mb.Quad(white, V(q, y0), V(q, yt), V(qb, yt), V(qb, y0), 0.5f); }
                    else { mb.Quad(white, V(p, y0), V(p, yt), V(pb, yt), V(pb, y0), 0.5f); mb.Quad(white, V(qb, y0), V(qb, yt), V(q, yt), V(q, y0), 0.5f); }
                    Vector2 pr = p - b.u * 0.08f + o * 0.12f, qr = q + b.u * 0.08f + o * 0.12f, prb = pr - o * 0.95f, qrb = qr - o * 0.95f;
                    var cap = new List<Vector2> { pr, qr, qrb, prb };
                    if (Triangulator.SignedArea(cap) < 0) cap.Reverse();
                    mb.Polygon(slate, cap, yt + 0.08f, true);
                }
            }
        }

        /// <summary>Set-back top storey with floor-to-ceiling glass and a railing round the roof edge.</summary>
        static void Penthouse(MeshBuilder mb, (Vector2 c, Vector2 u, float L, float W) b, float y0, float sh, Color wallC, Color frameC)
        {
            if (b.L < 9f || b.W < 8f) return;
            var r = new List<Vector2>(Rect(b, b.L / 2 - 1.8f, b.W / 2 - 1.8f));
            if (Triangulator.SignedArea(r) < 0) r.Reverse();
            var m = Facade(Color.Lerp(wallC, Color.white, 0.4f), frameC, "floor", false, false, false);
            Walls(mb, r, y0, y0 + sh - 0.2f, _ => m, 2.4f, sh - 0.2f, y0, b, 1);
            mb.Polygon(Mats.Roof, r, y0 + sh - 0.2f, true);
            Band(mb, r, y0 + sh - 0.35f, y0 + sh - 0.1f, Mats.Colored(Color.Lerp(wallC, Color.white, 0.6f), 0.1f), 0.35f);
        }

        // ------------------------------------------------------------------ Dorfkirche Stralau
        /// <summary>Where the church tower stands (set while the world is built), for the story and the bell.</summary>
        public static bool HasChurch;
        public static Vector2 TowerCentre, TowerWest;
        public static float TowerSize, TowerGround;

        static void Church(MeshBuilder mb, List<Vector2> poly, float baseY, FacadeData f)
        {
            float ground = baseY + 0.4f;
            var b = Roofs.Box(poly);
            // tower at the west end of the long axis
            Vector2 west = b.u.x < 0 ? b.u : -b.u;
            float naveTop = ground + 6.5f;
            var nave = Facade(C(f.wall, new Color(0.56f, 0.31f, 0.22f)), C(f.frame, new Color(0.35f, 0.25f, 0.19f)), "pointed", true, false, false);
            Walls(mb, poly, baseY, naveTop, _ => nave, 3.2f, 6.1f, ground, b, 1);
            mb.Polygon(Mats.Roof, poly, naveTop, true);
            var pantile = Mats.RoofTiles(C(f.roofColour, new Color(0.65f, 0.33f, 0.23f)));
            Roofs.Add(mb, poly, naveTop, "gabled", Mathf.Clamp(b.W * 0.95f, 5f, 9f), pantile, nave);

            // square rendered tower with a narrower belfry stage and a slim octagonal needle spire
            float ts = Mathf.Min(5.2f, b.W * 0.75f);
            Vector2 tc = b.c + west * (b.L / 2 - ts / 2 + 0.6f);
            TowerCentre = tc; TowerWest = west; TowerSize = ts; TowerGround = ground; HasChurch = true;
            var render = Mats.Colored(new Color(0.925f, 0.9f, 0.84f), 0.08f);
            var dark = Mats.Colored(new Color(0.12f, 0.11f, 0.1f), 0.2f);
            float t1 = ground + 17f, t2 = ground + 22f, t3 = ground + 32f;
            TowerBox(mb, tc, west, ts / 2, baseY, t1, render);
            TowerBox(mb, tc, west, ts / 2 - 0.25f, t1, t2, render);
            Band(mb, Square(tc, west, ts / 2), t1 - 0.2f, t1 + 0.1f, render, 0.15f);
            // arched sound openings and a clock-sized round window on each face
            Vector2 side = new Vector2(-west.y, west.x);
            foreach (var dir in new[] { west, -west, side, -side })
            {
                Vector2 o = dir * (ts / 2 - 0.25f + 0.02f), along = new Vector2(dir.y, -dir.x);
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector2 c = tc + o + along * (k * 0.65f);
                    mb.Quad(dark, V(c + along * 0.28f, t1 + 1.2f), V(c + along * 0.28f, t1 + 3.4f), V(c - along * 0.28f, t1 + 3.4f), V(c - along * 0.28f, t1 + 1.2f), 1f);
                }
                Vector2 lo = tc + dir * (ts / 2 + 0.02f);
                mb.Quad(dark, V(lo + along * 0.25f, ground + 9f), V(lo + along * 0.25f, ground + 10.4f), V(lo - along * 0.25f, ground + 10.4f), V(lo - along * 0.25f, ground + 9f), 1f);
            }
            var spireM = Mats.Opaque(new Color(0.29f, 0.30f, 0.31f), 0.35f, 0.3f);
            Spire(mb, tc, ts / 2 - 0.15f, t2, t3, spireM);
            foreach (var cs in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                Vector2 pc = tc + west * (cs.x * (ts / 2 - 0.45f)) + side * (cs.y * (ts / 2 - 0.45f));
                Spire(mb, pc, 0.28f, t2, t2 + 2.2f, spireM);
            }
            // cross on top
            var gold = Mats.Opaque(new Color(0.75f, 0.6f, 0.25f), 0.6f, 0.6f);
            mb.Box(gold, V(tc, t3) - new Vector3(0.05f, 0, 0.05f), V(tc, t3 + 1.4f) + new Vector3(0.05f, 0, 0.05f));
            mb.Box(gold, V(tc, t3 + 0.85f) - new Vector3(0.35f, 0, 0.05f), V(tc, t3 + 0.95f) + new Vector3(0.35f, 0, 0.05f));
        }

        static List<Vector2> Square(Vector2 c, Vector2 u, float h)
        {
            Vector2 v = new Vector2(-u.y, u.x);
            var l = new List<Vector2> { c - u * h - v * h, c + u * h - v * h, c + u * h + v * h, c - u * h + v * h };
            if (Triangulator.SignedArea(l) < 0) l.Reverse();
            return l;
        }

        static void TowerBox(MeshBuilder mb, Vector2 c, Vector2 u, float h, float y0, float y1, Material m)
        {
            var sq = Square(c, u, h);
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = sq[i], b = sq[(i + 1) % 4];
                mb.Quad(m, V(a, y0), V(a, y1), V(b, y1), V(b, y0), 0.5f);
            }
            mb.Polygon(m, sq, y1, true);
        }

        static void Spire(MeshBuilder mb, Vector2 c, float r, float y0, float y1, Material m)
        {
            Vector3 apex = V(c, y1);
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * Mathf.PI / 4, a1 = (i + 1) * Mathf.PI / 4;
                Vector3 p = V(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, y0), q = V(c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, y0);
                mb.Triangle(m, q, p, apex, new Vector2(1, 0), new Vector2(0, 0), new Vector2(0.5f, 4f));
            }
        }

        // ------------------------------------------------------------------ facade textures
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        /// <summary>One window bay x one storey: wall (plaster or brick), window of the given type with frame, sill and glass.</summary>
        static Material Facade(Color wall, Color frame, string window, bool brick, bool rusticated, bool groundFloor)
        {
            string key = $"{wall}{frame}{window}{brick}{rusticated}{groundFloor}";
            if (cache.TryGetValue(key, out var m)) return m;
            const int W = 128, H = 128;
            var px = new Color32[W * H];
            var rng = new System.Random(key.GetHashCode());
            Color glassLo = new Color(0.17f, 0.21f, 0.25f), glassHi = new Color(0.42f, 0.5f, 0.58f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float n = (float)rng.NextDouble() * 0.05f;
                    Color c = wall * (0.96f + n);
                    if (brick)
                    {
                        int row = y / 4;
                        bool mortar = y % 4 == 0 || (x + (row % 2) * 4) % 8 == 0;
                        c = mortar ? Color.Lerp(wall, new Color(0.78f, 0.75f, 0.7f), 0.55f) : wall * (0.88f + (float)rng.NextDouble() * 0.2f);
                    }
                    if (rusticated && y % 12 == 0) c *= 0.82f;     // horizontal grooves in the Altbau ground floor
                    var (x0, x1, y0, y1) = Opening(window, groundFloor);
                    bool arched = window == "arched" || window == "pointed";
                    float archTop = y1, archR = (x1 - x0) / 2, cx = (x0 + x1) / 2;
                    bool inArch = false, inArchFrame = false;
                    if (arched)
                    {
                        float yb = y1 - archR;
                        if (v > yb)
                        {
                            float dx = (u - cx) / archR, dy = (v - yb) / (window == "pointed" ? archR * 1.6f : archR);
                            float d = window == "pointed" ? Mathf.Abs(dx) + dy * dy : dx * dx + dy * dy;
                            inArch = d < 1f; inArchFrame = d < 1.25f;
                        }
                        else { inArch = u > x0 && u < x1 && v > y0; inArchFrame = u > x0 - 0.03f && u < x1 + 0.03f && v > y0 - 0.03f; }
                    }
                    bool glass = arched ? inArch : u > x0 && u < x1 && v > y0 && v < y1;
                    bool frm = arched ? inArchFrame && !inArch : u > x0 - 0.025f && u < x1 + 0.025f && v > y0 - 0.025f && v < y1 + 0.025f && !glass;
                    if (window == "altbau_ornament" || (!brick && window == "tall" && !groundFloor))
                    {
                        // Altbau: lintel cornice and a slightly lighter surround
                        if (u > x0 - 0.07f && u < x1 + 0.07f && v > y1 + 0.025f && v < y1 + 0.07f) c = Color.Lerp(c, Color.white, 0.45f);
                        else if (!glass && !frm && u > x0 - 0.06f && u < x1 + 0.06f && v > y0 - 0.06f && v < y1 + 0.03f) c = Color.Lerp(c, Color.white, 0.18f);
                    }
                    if (frm) c = frame;
                    if (glass)
                    {
                        c = Color.Lerp(glassLo, glassHi, Mathf.InverseLerp(y0, y1, v) * 0.8f + n);
                        // glazing bars
                        if (window == "tall" || window == "floor" || window == "arched" || window == "pointed")
                            if (Mathf.Abs(u - cx) < 0.012f || (window == "tall" && Mathf.Abs(v - (y0 + (y1 - y0) * 0.68f)) < 0.012f)) c = frame;
                        if (window == "band" && Mathf.Abs((u * 4f) % 1f - 0.5f) > 0.47f) c = frame;
                        if (window == "floor" && !groundFloor && v > y0 + 0.28f && v < y0 + 0.31f) c = new Color(0.25f, 0.26f, 0.28f);
                    }
                    // sill
                    if (!arched && window != "band" && u > x0 - 0.05f && u < x1 + 0.05f && v > y0 - 0.05f && v < y0 - 0.025f) c = Color.Lerp(wall, Color.white, 0.6f) * 0.95f;
                    px[y * W + x] = c;
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px);
            t.Apply(true);
            m = Mats.Opaque(Color.white, 0.08f);
            m.mainTexture = t;
            cache[key] = m;
            return m;
        }

        static (float x0, float x1, float y0, float y1) Opening(string w, bool groundFloor)
        {
            switch (w)
            {
                case "tall": return groundFloor ? (0.3f, 0.7f, 0.3f, 0.86f) : (0.3f, 0.7f, 0.2f, 0.86f);
                case "band": return (0.03f, 0.97f, 0.3f, 0.8f);
                case "floor": return (0.12f, 0.88f, 0.03f, 0.88f);
                case "slit": return (0.42f, 0.58f, 0.08f, 0.9f);
                case "arched": return (0.3f, 0.7f, 0.18f, 0.82f);
                case "pointed": return (0.38f, 0.62f, 0.2f, 0.85f);
                default: return (0.2f, 0.8f, 0.28f, 0.82f);
            }
        }
    }
}
