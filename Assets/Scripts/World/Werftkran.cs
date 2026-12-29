using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Industriedenkmal Werftkran, the "Blauer Kran" at Alt-Stralau 31 (OSM node 370689898): the old shipyard crane kept as a
    /// technical monument on a concrete jetty in the Spree. As in the photos: a square jetty with black bar railings, a tall
    /// blue cylindrical pedestal sprayed with graffiti low down, a round gallery with a railing, the blue machine house on its
    /// slewing ring, an A-frame lattice tower with two floodlights, and the lattice jib reaching out over the river on its
    /// guy cables, hook hanging. The information board stands by the path. The jetty and pedestal are solid.
    /// </summary>
    public static class Werftkran
    {
        public static readonly Vector2 Spot = new Vector2(424.23f, -220.46f);     // the crane (OSM)
        static readonly Vector2 BoardSpot = new Vector2(426.83f, -210.61f);      // "Industriedenkmal Werftkran" board (OSM)
        public static bool Built { get; private set; }
        public static Vector3 Base { get; private set; }
        public static Vector3 JibTip { get; private set; }
        public static Vector3 Out { get; private set; }            // towards the river

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        public static void Build(WorldBuilder w, Transform root)
        {
            Built = false;
            float land = w.Data.terrain.landY;
            float G(Vector2 p) => w.GroundAt(p.x, p.y);
            // which way the water is: average the directions that drop into the river within 14 m
            Vector2 outDir = Vector2.zero;
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI * 2f / 32f;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                for (float r = 3f; r <= 14f; r += 1f)
                    if (G(Spot + d * r) < land - 0.4f) { outDir += d / r; break; }
            }
            if (outDir.sqrMagnitude < 1e-4f) outDir = (Spot - BoardSpot).normalized;
            outDir.Normalize();
            Vector2 side = new Vector2(-outDir.y, outDir.x);
            // the jetty top: level with the bank path behind it
            float deck = Mathf.Max(G(Spot - outDir * 6f), G(Spot), land) + 0.12f;

            var parent = new GameObject("Industriedenkmal Werftkran").transform;
            parent.SetParent(root, false);
            var solid = new MeshBuilder();
            var deco = new MeshBuilder();
            var guard = new MeshBuilder();   // invisible walls behind the bar railings
            var concrete = Mats.Concrete;
            var blue = Mats.Colored(new Color(0.12f, 0.27f, 0.68f), 0.45f);
            var darkBlue = Mats.Colored(new Color(0.08f, 0.17f, 0.45f), 0.4f);
            var black = Mats.Colored(new Color(0.08f, 0.08f, 0.09f), 0.4f);
            var steel = Mats.Colored(new Color(0.3f, 0.31f, 0.33f), 0.5f);
            var glass = Mats.Metallic(new Color(0.15f, 0.2f, 0.25f), 0.9f, 0.3f);

            // ---- the jetty: 8 m out from the bank, 7 m wide, on piles, with bar railings on its three river sides
            Vector2 c0 = Spot - outDir * 3.5f, c1 = Spot + outDir * 3.0f;
            float hwJ = 3.5f;
            Vector2 j00 = c0 - side * hwJ, j01 = c0 + side * hwJ, j10 = c1 - side * hwJ, j11 = c1 + side * hwJ;
            Slab(solid, concrete, j00, j10, j11, j01, deck - 0.45f, deck);
            float bed = land - 3.5f;
            foreach (var pp in new[] { j10, j11, (j10 + j00) * 0.5f, (j11 + j01) * 0.5f, c1 })
            {
                var pc = pp - outDir * 0.3f + (pp == j10 ? side * 0.3f : pp == j11 ? -side * 0.3f : Vector2.zero);
                solid.Box(concrete, V(pc, bed) - new Vector3(0.22f, 0, 0.22f), V(pc, deck - 0.45f) + new Vector3(0.22f, 0, 0.22f));
            }
            Railing(deco, guard, black, j00 + outDir * 0.1f, j10, deck);
            Railing(deco, guard, black, j10, j11, deck);
            Railing(deco, guard, black, j11, j01 + outDir * 0.1f, deck);

            // ---- the pedestal: a blue steel column 1.7 m across, 6.5 m tall, graffiti on its lower half
            Vector2 cp = Spot + outDir * 0.3f;
            float pTop = deck + 6.5f;
            solid.Box(concrete, V(cp, deck) - new Vector3(1.2f, 0, 1.2f), V(cp, deck + 0.35f) + new Vector3(1.2f, 0, 1.2f));
            Cyl(solid, blue, cp, 0.85f, deck + 0.35f, pTop, 18);
            Cyl(deco, darkBlue, cp, 0.95f, pTop - 0.6f, pTop - 0.45f, 18);     // a flange ring
            var tags = new[] { new Color(0.85f, 0.85f, 0.9f), new Color(0.95f, 0.45f, 0.6f), new Color(0.2f, 0.2f, 0.25f), new Color(0.6f, 0.85f, 0.95f), new Color(0.95f, 0.85f, 0.3f) };
            var rnd = new System.Random(31);
            for (int k = 0; k < 26; k++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, y = deck + 0.6f + (float)rnd.NextDouble() * 2.6f;
                float wA = 0.15f + (float)rnd.NextDouble() * 0.3f, hT = 0.08f + (float)rnd.NextDouble() * 0.35f;
                var m = Mats.Colored(tags[k % tags.Length], 0.3f);
                for (int s = 0; s < 3; s++)
                {
                    float a0 = a + wA * s / 3f, a1 = a + wA * (s + 1) / 3f;
                    Vector2 q0 = cp + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 0.862f, q1 = cp + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 0.862f;
                    var mid = (q0 + q1) * 0.5f - cp;
                    Face(deco, m, V(q0, y), V(q1, y), V(q1, y + hT), V(q0, y + hT), new Vector3(mid.x, 0, mid.y));
                }
            }

            // ---- the round gallery on top, with its railing
            float gy = pTop;
            Disc(solid, darkBlue, cp, 2.3f, gy - 0.2f, gy, 24);
            for (int k = 0; k < 8; k++)   // brackets under it
            {
                float a = k * Mathf.PI / 4f; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Beam(deco, darkBlue, V(cp + d * 0.85f, gy - 1.5f), V(cp + d * 2.2f, gy - 0.2f), 0.06f);
            }
            for (int k = 0; k < 24; k++)
            {
                float a0 = k * Mathf.PI * 2f / 24f, a1 = (k + 1) * Mathf.PI * 2f / 24f;
                Vector2 q0 = cp + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 2.25f, q1 = cp + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 2.25f;
                Beam(deco, darkBlue, V(q0, gy + 1.05f), V(q1, gy + 1.05f), 0.03f);
                Beam(deco, darkBlue, V(q0, gy + 0.55f), V(q1, gy + 0.55f), 0.02f);
                Beam(deco, darkBlue, V(q0, gy), V(q0, gy + 1.05f), 0.025f);
            }

            // ---- the slewing ring and the machine house, turned so the jib reaches over the river
            Cyl(solid, darkBlue, cp, 1.25f, gy, gy + 0.4f, 18);
            float hy0 = gy + 0.4f, hy1 = hy0 + 2.6f;
            Vector2 hc = cp - outDir * 0.5f;
            OBox(solid, blue, hc, outDir, side, 1.9f, 1.4f, hy0, hy1);
            OBox(deco, darkBlue, hc, outDir, side, 2.0f, 1.5f, hy1, hy1 + 0.15f);           // the roof edge
            // windows towards the river and down both sides, a door at the back
            Face(deco, glass, V(hc + outDir * 1.905f - side * 0.9f, hy0 + 1.2f), V(hc + outDir * 1.905f + side * 0.9f, hy0 + 1.2f),
                 V(hc + outDir * 1.905f + side * 0.9f, hy0 + 2.2f), V(hc + outDir * 1.905f - side * 0.9f, hy0 + 2.2f), V(outDir, 0));
            foreach (float s in new[] { -1f, 1f })
                Face(deco, glass, V(hc + side * s * 1.405f + outDir * 0.4f, hy0 + 1.3f), V(hc + side * s * 1.405f + outDir * 1.5f, hy0 + 1.3f),
                     V(hc + side * s * 1.405f + outDir * 1.5f, hy0 + 2.1f), V(hc + side * s * 1.405f + outDir * 0.4f, hy0 + 2.1f), V(side * s, 0));
            Face(deco, darkBlue, V(hc - outDir * 1.905f - side * 0.4f, hy0), V(hc - outDir * 1.905f + side * 0.4f, hy0),
                 V(hc - outDir * 1.905f + side * 0.4f, hy0 + 2.0f), V(hc - outDir * 1.905f - side * 0.4f, hy0 + 2.0f), V(-outDir, 0));
            // the counterweight at the back
            OBox(solid, steel, hc - outDir * 2.4f, outDir, side, 0.5f, 1.2f, hy0 + 0.2f, hy0 + 1.6f);

            // ---- the A-frame tower on the roof: four lattice legs to an apex, two floodlights
            Vector2 tb = hc - outDir * 0.6f;
            Vector3 apex = V(tb, hy1 + 6.5f);
            var feet = new[] { V(tb + outDir * 1.3f + side * 1.1f, hy1), V(tb + outDir * 1.3f - side * 1.1f, hy1), V(tb - outDir * 1.3f + side * 1.1f, hy1), V(tb - outDir * 1.3f - side * 1.1f, hy1) };
            foreach (var f in feet) Beam(deco, blue, f, apex, 0.1f);
            for (int lv = 1; lv <= 5; lv++)
            {
                float t = lv / 6f;
                var ring = new Vector3[4];
                for (int i = 0; i < 4; i++) ring[i] = Vector3.Lerp(feet[i], apex, t);
                int[] order = { 0, 1, 3, 2 };
                for (int i = 0; i < 4; i++)
                {
                    var a = ring[order[i]]; var b = ring[order[(i + 1) % 4]];
                    Beam(deco, blue, a, b, 0.05f);
                    var a2 = Vector3.Lerp(feet[order[i]], apex, (lv - 1) / 6f);
                    Beam(deco, blue, a2, b, 0.035f);       // diagonals
                }
            }
            foreach (float s in new[] { -1f, 1f })
            {
                var lp = Vector3.Lerp(feet[0], apex, 0.78f) + V(side * s * 0.45f, 0);
                deco.Box(black, lp - Vector3.one * 0.16f, lp + Vector3.one * 0.16f);
                deco.Box(Mats.LampOn, lp + V(outDir * 0.16f, 0) - new Vector3(0.1f, 0.1f, 0.1f), lp + V(outDir * 0.18f, 0) + new Vector3(0.1f, 0.1f, 0.1f));
            }

            // ---- the jib: a tapering lattice boom from the front of the house, 55 degrees up, 17 m long, over the river
            Vector3 heel = V(hc + outDir * 1.6f, hy0 + 0.9f);
            Vector3 dirJ = (V(outDir, 0) * Mathf.Cos(55f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(55f * Mathf.Deg2Rad)).normalized;
            float jl = 17f;
            Vector3 tip = heel + dirJ * jl;
            Vector3 sd = V(side, 0);
            Vector3 upN = Vector3.Cross(sd, dirJ).normalized;       // the boom's own "up"
            var chords = new List<Vector3[]>();
            foreach (var (ss, uu) in new[] { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) })
            {
                var pts = new Vector3[2];
                pts[0] = heel + sd * ss * 0.55f + upN * uu * 0.45f;
                pts[1] = tip + sd * ss * 0.15f + upN * uu * 0.12f;
                Beam(deco, blue, pts[0], pts[1], 0.07f);
                chords.Add(pts);
            }
            int bays = 12;
            for (int b = 0; b <= bays; b++)
            {
                float t = b / (float)bays;
                var r = new Vector3[4];
                for (int i = 0; i < 4; i++) r[i] = Vector3.Lerp(chords[i][0], chords[i][1], t);
                Beam(deco, blue, r[0], r[1], 0.035f); Beam(deco, blue, r[2], r[3], 0.035f);
                Beam(deco, blue, r[0], r[2], 0.035f); Beam(deco, blue, r[1], r[3], 0.035f);
                if (b < bays)
                {
                    float t2 = (b + 1) / (float)bays;
                    var n0 = Vector3.Lerp(chords[0][0], chords[0][1], t2); var n1 = Vector3.Lerp(chords[1][0], chords[1][1], t2);
                    var n2 = Vector3.Lerp(chords[2][0], chords[2][1], t2); var n3 = Vector3.Lerp(chords[3][0], chords[3][1], t2);
                    Beam(deco, blue, (b % 2 == 0) ? r[0] : r[1], (b % 2 == 0) ? n1 : n0, 0.03f);
                    Beam(deco, blue, (b % 2 == 0) ? r[2] : r[3], (b % 2 == 0) ? n3 : n2, 0.03f);
                    Beam(deco, blue, (b % 2 == 0) ? r[0] : r[2], (b % 2 == 0) ? n2 : n0, 0.03f);
                }
            }
            // the sheave head, the guy cables from the A-frame apex, the hook on its rope
            deco.Box(darkBlue, tip - Vector3.one * 0.25f, tip + Vector3.one * 0.25f);
            Beam(deco, steel, apex, tip + upN * 0.2f + sd * 0.15f, 0.018f);
            Beam(deco, steel, apex, tip + upN * 0.2f - sd * 0.15f, 0.018f);
            Beam(deco, steel, apex, Vector3.Lerp(heel, tip, 0.55f) + upN * 0.4f, 0.015f);
            Vector3 hook = tip + Vector3.down * 5.5f;
            Beam(deco, steel, tip, hook, 0.012f);
            deco.Box(black, hook + new Vector3(-0.12f, -0.35f, -0.08f), hook + new Vector3(0.12f, 0f, 0.08f));
            deco.Box(black, hook + new Vector3(-0.04f, -0.62f, -0.04f), hook + new Vector3(0.04f, -0.35f, 0.04f));

            // ---- the information board by the path
            float bg = G(BoardSpot) + Sidewalks.Lift(BoardSpot);
            Vector2 bf = (Spot - BoardSpot).sqrMagnitude > 1f ? -(Spot - BoardSpot).normalized : -outDir;   // readable from the path
            Vector2 bs = new Vector2(-bf.y, bf.x);
            foreach (float s in new[] { -0.55f, 0.55f })
            {
                var pp = BoardSpot + bs * s;
                solid.Box(steel, V(pp, bg - 0.2f) - new Vector3(0.035f, 0, 0.035f), V(pp, bg + 1.55f) + new Vector3(0.035f, 0, 0.035f));
            }
            Face(deco, Mats.Colored(new Color(0.12f, 0.2f, 0.32f), 0.3f), V(BoardSpot - bs * 0.6f + bf * 0.04f, bg + 0.75f), V(BoardSpot + bs * 0.6f + bf * 0.04f, bg + 0.75f),
                 V(BoardSpot + bs * 0.6f + bf * 0.04f, bg + 1.55f), V(BoardSpot - bs * 0.6f + bf * 0.04f, bg + 1.55f), V(bf, 0));
            Face(deco, Mats.Colored(new Color(0.9f, 0.88f, 0.82f), 0.3f), V(BoardSpot - bs * 0.5f + bf * 0.05f, bg + 0.85f), V(BoardSpot + bs * 0.5f + bf * 0.05f, bg + 0.85f),
                 V(BoardSpot + bs * 0.5f + bf * 0.05f, bg + 1.3f), V(BoardSpot - bs * 0.5f + bf * 0.05f, bg + 1.3f), V(bf, 0));
            Label(parent, "Industriedenkmal Werftkran", V(BoardSpot + bf * 0.06f, bg + 1.42f), bf, 0.0075f, new Color(0.95f, 0.95f, 0.92f));
            Label(parent, "Technisches Denkmal\nAlt-Stralau 31", V(BoardSpot + bf * 0.06f, bg + 1.08f), bf, 0.0055f, new Color(0.1f, 0.1f, 0.12f));

            solid.Build("Jetty and pedestal", parent, true);
            deco.Build("Crane", parent, false);
            var gg = guard.Build("Jetty railing guard", parent, true);
            if (gg != null) foreach (var r in gg.GetComponentsInChildren<Renderer>()) r.enabled = false;
            Base = V(cp, deck); JibTip = tip; Out = V(outDir, 0);
            Built = true;
            Debug.Log($"[werftkran] built at ({cp.x:0.0}, {cp.y:0.0}), deck {deck - land:0.00} m above land, jib over the river towards ({outDir.x:0.00}, {outDir.y:0.00}), tip {tip.y - deck:0.0} m up");
        }

        // ------------------------------------------------------------------ helpers
        static void Slab(MeshBuilder mb, Material m, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float y0, float y1)
        {
            var poly = new List<Vector2> { a, b, c, d };
            if (Triangulator.SignedArea(poly) < 0) poly.Reverse();
            mb.Polygon(m, poly, y1, true);
            mb.Polygon(m, poly, y0, false);
            for (int i = 0; i < 4; i++) mb.Wall(m, poly[i], poly[(i + 1) % 4], y0, y1, 0.02f);
        }

        static void Railing(MeshBuilder deco, MeshBuilder solid, Material m, Vector2 a, Vector2 b, float y)
        {
            float L = (b - a).magnitude; Vector2 d = (b - a) / L;
            Beam(deco, m, V(a, y + 1.1f), V(b, y + 1.1f), 0.03f);
            Beam(deco, m, V(a, y + 0.1f), V(b, y + 0.1f), 0.02f);
            for (float s = 0f; s <= L + 0.01f; s += 0.13f)
            {
                var p = a + d * s;
                float r = Mathf.Abs(s % 2f) < 0.13f ? 0.035f : 0.012f;
                Beam(deco, m, V(p, y), V(p, y + 1.1f), r);
            }
            solid.Wall(m, a, b, y, y + 1.1f, 0.08f);   // to walk against: built into a collider whose renderer is switched off
        }

        static void Cyl(MeshBuilder mb, Material m, Vector2 c, float r, float y0, float y1, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector2 p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                var mid = (p0 + p1) * 0.5f - c;
                Face(mb, m, V(p0, y0), V(p1, y0), V(p1, y1), V(p0, y1), new Vector3(mid.x, 0, mid.y));
                mb.Triangle(m, V(c, y1), V(p1, y1), V(p0, y1), Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        static void Disc(MeshBuilder mb, Material m, Vector2 c, float r, float y0, float y1, int sides)
        {
            Cyl(mb, m, c, r, y0, y1, sides);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector2 p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                mb.Triangle(m, V(c, y0), V(p0, y0), V(p1, y0), Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        // a box turned to the crane's axes: half-lengths hf along f, hs along s
        static void OBox(MeshBuilder mb, Material m, Vector2 c, Vector2 f, Vector2 s, float hf, float hs, float y0, float y1)
        {
            Vector2 a = c - f * hf - s * hs, b = c + f * hf - s * hs, cc = c + f * hf + s * hs, d = c - f * hf + s * hs;
            Slab(mb, m, a, b, cc, d, y0, y1);
        }

        /// <summary>A square-section bar from a to b, r half its width.</summary>
        static void Beam(MeshBuilder mb, Material m, Vector3 a, Vector3 b, float r)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            Vector3 dn = d.normalized;
            Vector3 x = Vector3.Cross(dn, Mathf.Abs(dn.y) > 0.9f ? Vector3.right : Vector3.up).normalized * r;
            Vector3 y = Vector3.Cross(dn, x).normalized * r;
            Vector3[] o = { x + y, -x + y, -x - y, x - y };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p0 = o[i], p1 = o[(i + 1) % 4];
                Face(mb, m, a + p0, b + p0, b + p1, a + p1, (p0 + p1));
            }
        }

        static void Face(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 want)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), want) < 0) { var t = b; b = d; d = t; }
            mb.Quad(m, a, b, c, d, 0.5f);
        }

        static void Label(Transform parent, string text, Vector3 pos, Vector2 facing, float size, Color c)
        {
            var go = new GameObject("Board " + text.Split('\n')[0]);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(-new Vector3(facing.x, 0, facing.y));
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.characterSize = size; tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = c;
            var t = Resources.Load<Material>("Materials/Text");
            if (t != null) go.GetComponent<MeshRenderer>().sharedMaterial = new Material(t) { mainTexture = tm.font.material.mainTexture };
        }
    }
}
