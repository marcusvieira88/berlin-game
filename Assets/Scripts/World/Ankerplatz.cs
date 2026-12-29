using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The Ankerplatz by the Berliner Schiffskontor harbour at the east tip (OSM way 32697450, a fine-gravel square): an open
    /// grey gravel quay where the Hansa-Ufer path meets the Rummelsburger See. As in the photos: a flat gravel square with a
    /// concrete quay wall to the water, a white concrete kerb strip and a brown timber capping beam along the edge, a
    /// railing of flat dark-grey steel posts with a heavy timber handrail and two steel tubes, an old rusty anchor with its
    /// chain lying in the middle of the gravel on a patch of bare earth, a white painted cross, and benches looking out over
    /// the harbour. The marina's boats are left out. The square and its quay are solid; the railing stops you at the edge.
    /// </summary>
    public static class Ankerplatz
    {
        public const long OsmId = 32697450;
        public static bool Built { get; private set; }
        public static List<Vector2> Poly { get; private set; }
        public static float Deck { get; private set; }
        public static Vector3 Anchor { get; private set; }
        public static int QuayMetres { get; private set; }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        public static bool Contains(Vector2 p) => Poly != null && Triangulator.PointInPolygon(p, Poly);

        public static void Build(WorldBuilder w, Transform root)
        {
            Built = false; Poly = null; QuayMetres = 0;
            RoadData sq = null;
            foreach (var r in w.Data.roads) if (r.id == OsmId) { sq = r; break; }
            if (sq == null) return;
            var poly = WorldBuilder.Poly(sq.p);
            if (poly.Count > 3 && (poly[0] - poly[poly.Count - 1]).sqrMagnitude < 0.01f) poly.RemoveAt(poly.Count - 1);
            if (poly.Count < 3) return;
            if (Triangulator.SignedArea(poly) < 0) poly.Reverse();   // counter-clockwise: the outward normal of a→b is (dz, -dx)
            Poly = poly;
            float land = w.Data.terrain.landY;
            float G(Vector2 p) => w.GroundAt(p.x, p.y);

            // the deck: level with the highest land inside, so no grass pokes through the gravel
            Vector2 lo = poly[0], hi = poly[0];
            foreach (var p in poly) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
            float top = land;
            for (float x = lo.x; x <= hi.x; x += 1.5f)
                for (float z = lo.y; z <= hi.y; z += 1.5f)
                {
                    var q = new Vector2(x, z);
                    if (!Triangulator.PointInPolygon(q, poly)) continue;
                    float g = G(q);
                    if (g > land - 0.6f) top = Mathf.Max(top, g);
                }
            float deck = Mathf.Min(top, land + 0.6f) + 0.04f;
            Deck = deck;

            var parent = new GameObject("Ankerplatz (Schiffskontor quay)").transform;
            parent.SetParent(root, false);
            var solid = new MeshBuilder();
            var deco = new MeshBuilder();
            var guard = new MeshBuilder();
            var gravel = Mats.Colored(new Color(0.74f, 0.73f, 0.7f), 0.04f);
            gravel.mainTexture = Mats.Gravel.mainTexture;
            var quayM = Mats.ConcreteDark;
            var kerbM = Mats.Colored(new Color(0.86f, 0.86f, 0.83f), 0.1f);
            var timber = Mats.Colored(new Color(0.36f, 0.24f, 0.18f), 0.15f);
            var post = Mats.Colored(new Color(0.3f, 0.32f, 0.35f), 0.4f);
            var tube = Mats.Metallic(new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.5f);
            var rust = Mats.Colored(new Color(0.4f, 0.2f, 0.11f), 0.2f);
            var earth = Mats.Colored(new Color(0.42f, 0.33f, 0.22f), 0.03f);
            var paint = Mats.Colored(new Color(0.86f, 0.86f, 0.84f), 0.05f);

            // gravel top and its sides
            solid.Polygon(gravel, poly, deck, true);
            int n = poly.Count;
            var waterEdges = new List<(Vector2 a, Vector2 b, Vector2 o)>();
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % n];
                float L = (b - a).magnitude; if (L < 0.3f) continue;
                Vector2 d = (b - a) / L, o = new Vector2(d.y, -d.x);
                // a side over the water gets the quay wall; elsewhere a low skirt down into the ground
                bool water = false;
                for (float t = 0.2f; t <= 0.8f; t += 0.3f)
                    if (G(Vector2.Lerp(a, b, t) + o * 3.5f) < land - 0.6f) water = true;
                if (water && L >= 2f) waterEdges.Add((a, b, o));
                float yb = water ? -1.6f : Mathf.Min(G(a), G(b)) - 0.4f;
                solid.Wall(water ? quayM : gravel, a, b, yb, deck, 0.05f);
            }

            // the quay: wall face, white kerb strip, timber capping beam, railing of flat posts with a timber handrail
            foreach (var (a, b, o) in waterEdges)
            {
                float L = (b - a).magnitude; Vector2 d = (b - a) / L;
                Vector2 a2 = a + d * 0.05f, b2 = b - d * 0.05f;
                solid.Wall(quayM, a2 + o * 0.25f, b2 + o * 0.25f, -1.6f, deck - 0.02f, 0.5f);
                deco.Wall(kerbM, a2 - o * 0.55f, b2 - o * 0.55f, deck - 0.02f, deck + 0.015f, 0.3f);
                solid.Wall(timber, a2 - o * 0.1f, b2 - o * 0.1f, deck - 0.05f, deck + 0.07f, 0.55f);
                float yr = deck + 0.07f;
                int posts = Mathf.Max(1, Mathf.RoundToInt(L / 2.2f));
                for (int k = 0; k <= posts; k++)
                {
                    Vector2 pp = Vector2.Lerp(a2, b2, k / (float)posts) + o * 0.05f;
                    deco.Wall(post, pp - d * 0.06f, pp + d * 0.06f, deck - 0.3f, yr + 1.0f, 0.03f);
                    deco.Wall(post, pp - d * 0.02f - o * 0.06f, pp + d * 0.02f - o * 0.06f, deck - 0.3f, yr + 0.95f, 0.1f);   // the stiffening rib
                }
                Vector2 hr = o * 0.02f;
                deco.Wall(timber, a2 + hr, b2 + hr, yr + 1.0f, yr + 1.08f, 0.16f);
                deco.Wall(tube, a2 + o * 0.08f, b2 + o * 0.08f, yr + 0.62f, yr + 0.66f, 0.04f);
                deco.Wall(tube, a2 + o * 0.08f, b2 + o * 0.08f, yr + 0.3f, yr + 0.34f, 0.04f);
                guard.Wall(post, a2, b2, deck, yr + 1.1f, 0.15f);
                QuayMetres += Mathf.RoundToInt(L);
            }

            // the anchor and its chain on a patch of trodden earth, near the middle
            Vector2 c = Vector2.zero; foreach (var p in poly) c += p; c /= n;
            Vector2 ax = waterEdges.Count > 0 ? (waterEdges[0].b - waterEdges[0].a).normalized : Vector2.right, ay = new Vector2(-ax.y, ax.x);
            Vector2 ac = c + ax * 2f;
            Disc(deco, earth, ac, 2.6f, deck + 0.008f, 14, 0.7f, ax);
            // shank lying flat, the crown with two curved arms and flukes, the stock, the ring
            Beam(deco, rust, V(ac - ax * 1.3f, deck + 0.14f), V(ac + ax * 1.2f, deck + 0.14f), 0.11f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c0 = V(ac + ax * 1.2f, deck + 0.14f), c1 = V(ac + ax * 1.0f + ay * s * 0.8f, deck + 0.13f), c2 = V(ac + ax * 0.45f + ay * s * 1.15f, deck + 0.12f);
                Beam(deco, rust, c0, c1, 0.1f); Beam(deco, rust, c1, c2, 0.09f);
                Vector2 f = ac + ax * 0.55f + ay * s * 1.1f;
                deco.Box(rust, V(f, deck) - new Vector3(0.22f, 0, 0.22f), V(f, deck + 0.12f) + new Vector3(0.22f, 0, 0.22f));
            }
            Beam(deco, rust, V(ac - ax * 1.15f + ay * 0.9f, deck + 0.09f), V(ac - ax * 1.15f - ay * 0.9f, deck + 0.09f), 0.07f);
            Beam(deco, rust, V(ac - ax * 1.45f + ay * 0.15f, deck + 0.08f), V(ac - ax * 1.6f, deck + 0.18f), 0.05f);
            Beam(deco, rust, V(ac - ax * 1.6f, deck + 0.18f), V(ac - ax * 1.45f - ay * 0.15f, deck + 0.08f), 0.05f);
            // the chain: alternating links snaking away over the gravel
            Vector2 ch = ac - ax * 1.55f;
            for (int k = 0; k < 16; k++)
            {
                float t = k * 0.22f;
                Vector2 p0 = ch - ax * t + ay * Mathf.Sin(t * 1.3f) * 0.35f, p1 = ch - ax * (t + 0.22f) + ay * Mathf.Sin((t + 0.22f) * 1.3f) * 0.35f;
                Beam(deco, rust, V(p0, deck + 0.05f), V(p1, deck + (k % 2 == 0 ? 0.09f : 0.05f)), 0.035f);
            }
            guard.Box(rust, V(ac, deck) - new Vector3(0.9f, 0, 0.9f), V(ac, deck + 0.18f) + new Vector3(0.9f, 0, 0.9f));   // trip over it, don't walk through it
            Anchor = V(ac, deck);

            // a white painted cross on the gravel near the quay, as in the photo
            if (waterEdges.Count > 0)
            {
                var (qa, qb, qo) = waterEdges[0];
                Vector2 xc = Vector2.Lerp(qa, qb, 0.3f) - qo * 3.2f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 e = (ax + ay * s).normalized;
                    Vector2 nrm = new Vector2(-e.y, e.x) * 0.09f;
                    Vector2 p0 = xc - e * 1.1f, p1 = xc + e * 1.1f;
                    UpQuad(deco, paint, V(p0 - nrm, deck + 0.006f + s * 0.001f), V(p1 - nrm, deck + 0.006f + s * 0.001f), V(p1 + nrm, deck + 0.006f + s * 0.001f), V(p0 + nrm, deck + 0.006f + s * 0.001f));
                }
            }

            // benches by the quay, facing the water
            int benches = 0;
            foreach (var (a, b, o) in waterEdges)
            {
                float L = (b - a).magnitude;
                for (float t = 4f; t < L - 2f && benches < 4; t += 9f)
                {
                    Vector2 d = (b - a) / L, bp = a + d * t - o * 2.2f;
                    if (!Triangulator.PointInPolygon(bp, poly)) continue;
                    Bench(solid, deco, bp, d, o, deck);
                    benches++;
                }
            }

            solid.Build("Ankerplatz gravel and quay", parent, true);
            deco.Build("Ankerplatz railing, anchor and benches", parent, false);
            var gg = guard.Build("Ankerplatz railing guard", parent, true);
            if (gg != null) foreach (var r in gg.GetComponentsInChildren<Renderer>()) r.enabled = false;
            Built = true;
            Debug.Log($"[ankerplatz] gravel quay square of {n} corners, deck {deck - land:0.00} m above land, {waterEdges.Count} quay sides ({QuayMetres} m of railing), anchor at ({ac.x:0.0}, {ac.y:0.0}), {benches} benches");
        }

        static void Bench(MeshBuilder solid, MeshBuilder deco, Vector2 c, Vector2 d, Vector2 o, float y)
        {
            var wood = Mats.Wood;
            var iron = Mats.Colored(new Color(0.15f, 0.16f, 0.17f), 0.4f);
            // seat slats facing the water (o), backrest behind (-o)
            for (int k = 0; k < 3; k++)
            {
                float off = -0.2f + k * 0.15f;
                deco.Wall(wood, c - d * 0.9f + o * off, c + d * 0.9f + o * off, y + 0.43f, y + 0.47f, 0.12f);
            }
            deco.Wall(wood, c - d * 0.9f - o * 0.3f, c + d * 0.9f - o * 0.3f, y + 0.55f, y + 0.68f, 0.04f);
            deco.Wall(wood, c - d * 0.9f - o * 0.3f, c + d * 0.9f - o * 0.3f, y + 0.74f, y + 0.87f, 0.04f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 e = c + d * s * 0.75f;
                deco.Wall(iron, e - o * 0.3f, e + o * 0.25f, y, y + 0.43f, 0.06f);
                deco.Wall(iron, e - o * 0.32f, e - o * 0.26f, y + 0.43f, y + 0.88f, 0.06f);
            }
            solid.Wall(wood, c - d * 0.9f, c + d * 0.9f, y, y + 0.45f, 0.5f);
        }

        static void Disc(MeshBuilder mb, Material m, Vector2 c, float r, float y, int sides, float squash, Vector2 ax)
        {
            Vector2 ay = new Vector2(-ax.y, ax.x);
            var pts = new List<Vector2>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float rr = r * (0.8f + 0.2f * Mathf.Sin(a * 3f + 1f));
                pts.Add(c + ax * Mathf.Cos(a) * rr + ay * Mathf.Sin(a) * rr * squash);
            }
            if (Triangulator.SignedArea(pts) < 0) pts.Reverse();
            mb.Polygon(m, pts, y, true);
        }

        static void Beam(MeshBuilder mb, Material m, Vector3 a, Vector3 b, float r)
        {
            Vector3 ax = b - a; float L = ax.magnitude; if (L < 1e-3f) return;
            ax /= L;
            Vector3 u = Mathf.Abs(Vector3.Dot(ax, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 s1 = Vector3.Cross(ax, u).normalized * r, s2 = Vector3.Cross(ax, s1).normalized * r;
            Vector3[] q = { s1 + s2, s1 - s2, -s1 - s2, -s1 + s2 };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p0 = q[i], p1 = q[(i + 1) % 4];
                Vector3 A = a + p0, B = b + p0, C = b + p1, D = a + p1;
                if (Vector3.Dot(Vector3.Cross(B - A, C - A), p0 + p1) < 0) { var t = B; B = D; D = t; }
                mb.Quad(m, A, B, C, D, 0.5f);
            }
        }

        static void UpQuad(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (Vector3.Cross(b - a, c - a).y < 0) { var t = b; b = d; d = t; }
            mb.Quad(m, a, b, c, d, new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z), new Vector2(d.x, d.z));
        }
    }
}
