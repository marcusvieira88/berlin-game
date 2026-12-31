using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Sportplatz Alt-Stralau, home of BSV Victoria 90 Friedrichshain: the artificial-turf football pitch next to the
    /// Kleingartenanlage "Alfred Kowalke", at its OSM outline. Mown-stripe turf, the full line markings, two goals
    /// with nets, a high ball-stop fence with a gate, four floodlight masts and the two team benches.
    /// The kids' football match itself is Gameplay/Football.cs.
    /// </summary>
    public static class Sportplatz
    {
        public static bool Built { get; private set; }
        public static Vector2 Centre, Along, Across;   // Along: towards the goal at +Along
        public static float HalfLength, HalfWidth, Y;  // half sizes of the playing field (inside the lines), turf height
        public const float GoalHalfWidth = 3.66f, GoalHeight = 2.44f;
        /// <summary>The gate in the ball-stop fence towards Alt-Stralau: its centre on the fence line and the way in.</summary>
        public static Vector3 Gate, GateIn;
        public const float GateHalfWidth = 1.6f;

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        static Transform root;

        public static void Build(MeshBuilder solid, MeshBuilder deco, List<Vector2> poly, float ground, Transform parent)
        {
            var (c, u, L, W) = Roofs.Box(poly);
            if (L < W) { u = new Vector2(-u.y, u.x); (L, W) = (W, L); }
            Vector2 v = new Vector2(-u.y, u.x);
            Built = true; root = parent;
            Centre = c; Along = u; Across = v; Y = ground + 0.04f;
            HalfLength = L - 4f; HalfWidth = W - 3.5f;
            float y = Y;
            Vector2 P(float a, float b) => c + u * a + v * b;

            // turf: mown stripes across the pitch, the run-off a shade darker
            var turfA = Mats.Colored(new Color(0.24f, 0.52f, 0.22f), 0.15f);
            var turfB = Mats.Colored(new Color(0.28f, 0.58f, 0.25f), 0.15f);
            var runoff = Mats.Colored(new Color(0.2f, 0.42f, 0.2f), 0.1f);
            deco.Quad(runoff, V(P(-L, -W), y - 0.01f), V(P(-L, W), y - 0.01f), V(P(L, W), y - 0.01f), V(P(L, -W), y - 0.01f), 1f);
            int stripes = 12;
            for (int i = 0; i < stripes; i++)
            {
                float a0 = -HalfLength + 2 * HalfLength * i / stripes, a1 = -HalfLength + 2 * HalfLength * (i + 1) / stripes;
                deco.Quad(i % 2 == 0 ? turfA : turfB, V(P(a0, -HalfWidth), y), V(P(a0, HalfWidth), y), V(P(a1, HalfWidth), y), V(P(a1, -HalfWidth), y), 1f);
            }

            // line markings, 12 cm white
            var line = Mats.PaintWhite;
            float ly = y + 0.006f, lw = 0.06f;
            void Line(Vector2 a, Vector2 b)
            {
                Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x) * lw;
                deco.Quad(line, V(a - n, ly), V(a + n, ly), V(b + n, ly), V(b - n, ly), 1f);
            }
            void Arc(Vector2 centre, float r, float from, float to)
            {
                int seg = Mathf.Max(6, Mathf.RoundToInt((to - from) * r * 1.5f));
                Vector2 prev = centre + (u * Mathf.Cos(from) + v * Mathf.Sin(from)) * r;
                for (int i = 1; i <= seg; i++)
                {
                    float t = Mathf.Lerp(from, to, i / (float)seg);
                    Vector2 q = centre + (u * Mathf.Cos(t) + v * Mathf.Sin(t)) * r;
                    Line(prev, q); prev = q;
                }
            }
            float hl = HalfLength, hw = HalfWidth;
            Line(P(-hl, -hw), P(hl, -hw)); Line(P(-hl, hw), P(hl, hw));
            Line(P(-hl, -hw), P(-hl, hw)); Line(P(hl, -hw), P(hl, hw));
            Line(P(0, -hw), P(0, hw));
            Arc(c, 9.15f, 0, Mathf.PI * 2);
            float boxD = Mathf.Min(16.5f, hl * 0.35f), boxW = Mathf.Min(20.16f, hw - 1f), smallD = 5.5f, smallW = 9.16f;
            foreach (int s in new[] { -1, 1 })
            {
                float e = s * hl;
                Line(P(e, -boxW), P(e - s * boxD, -boxW)); Line(P(e, boxW), P(e - s * boxD, boxW)); Line(P(e - s * boxD, -boxW), P(e - s * boxD, boxW));
                Line(P(e, -smallW), P(e - s * smallD, -smallW)); Line(P(e, smallW), P(e - s * smallD, smallW)); Line(P(e - s * smallD, -smallW), P(e - s * smallD, smallW));
                Vector2 spot = P(e - s * 11f, 0);
                Arc(spot, 0.15f, 0, Mathf.PI * 2);
                float half = Mathf.Acos(Mathf.Clamp((boxD - 11f) / 9.15f, -1, 1));
                if (s > 0) Arc(spot, 9.15f, Mathf.PI - half, Mathf.PI + half);
                else Arc(spot, 9.15f, -half, half);
                Goal(solid, deco, P(e, 0), u * s, v, y);
            }

            // ball-stop fence round the whole pitch (Street View: tall green Doppelstab panels on high posts all round,
            // a little taller still behind the goals), with a hedge and poplars outside along the long sides
            var post = Mats.Colored(new Color(0.12f, 0.3f, 0.18f), 0.4f);
            Vector2[] ring = { P(-L, -W), P(L, -W), P(L, W), P(-L, W) };
            for (int k = 0; k < 4; k++)
            {
                Vector2 a = ring[k], b = ring[(k + 1) % 4];
                bool ends = k % 2 == 1;                       // the two short sides (behind the goals) are the tallest
                float h = ends ? 7f : 6f;
                float len = Vector2.Distance(a, b);
                int n = Mathf.CeilToInt(len / 2.5f);
                for (int i = 0; i <= n; i++)
                {
                    Vector2 q = Vector2.Lerp(a, b, i / (float)n);
                    if (k == 0 && Mathf.Abs(Vector2.Dot(q - c, u)) < GateHalfWidth + 0.3f) continue;   // the gate opening stays clear
                    solid.Box(post, V(q, ground) - new Vector3(0.04f, 0, 0.04f), V(q, ground + h) + new Vector3(0.04f, 0, 0.04f));
                }
                // gate on the long side towards Alt-Stralau (k == 0): a 4 m gap in the middle
                if (k == 0)
                {
                    Vector2 m = P(0, -W), d = (b - a).normalized;
                    float gh = GateHalfWidth;
                    FenceRun(solid, deco, post, a, m - d * gh, ground, h);
                    FenceRun(solid, deco, post, m + d * gh, b, ground, h);
                    Gate = V(m, ground); GateIn = new Vector3(v.x, 0, v.y);
                    // the gate: two square steel posts, a header bar over the opening at fence height, and the two
                    // leaves of a Doppelstab double gate standing open against the fence on the pitch side
                    var gpost = Mats.Colored(new Color(0.1f, 0.26f, 0.16f), 0.45f);
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        Vector2 gp = m + d * (sd * (gh + 0.06f));
                        solid.Box(gpost, V(gp, ground) - new Vector3(0.07f, 0, 0.07f), V(gp, ground + h) + new Vector3(0.07f, 0, 0.07f));
                        // leaf: 1.6 m wide, 2 m high, swung 90° open, flat against the inside of the fence
                        Vector2 hinge = gp + v * 0.1f, tip = hinge + d * (sd * 1.55f);
                        solid.Wall(gpost, hinge, tip, ground + 0.05f, ground + 0.1f, 0.05f);
                        solid.Wall(gpost, hinge, tip, ground + 1.95f, ground + 2.0f, 0.05f);
                        solid.Wall(gpost, tip - d * (sd * 0.025f), tip + d * (sd * 0.025f), ground + 0.05f, ground + 2.0f, 0.05f);
                        deco.Wall(Mats.Mesh, hinge, tip, ground + 0.1f, ground + 1.95f, 0.01f);
                    }
                    deco.Wall(gpost, m - d * (gh + 0.1f), m + d * (gh + 0.1f), ground + h - 0.12f, ground + h, 0.08f);
                    // a paved path from the gate out through the gap in the hedge
                    var paving = Mats.Colored(new Color(0.6f, 0.58f, 0.55f), 0.08f);
                    deco.Quad(paving, V(m - d * (gh + 0.4f) + v * 0.4f, ground + 0.03f), V(m - d * (gh + 0.4f) - v * 4.6f, ground + 0.03f),
                                      V(m + d * (gh + 0.4f) - v * 4.6f, ground + 0.03f), V(m + d * (gh + 0.4f) + v * 0.4f, ground + 0.03f), 0.5f);
                    deco.Quad(paving, V(m + d * (gh + 0.4f) + v * 0.4f, ground + 0.03f), V(m + d * (gh + 0.4f) - v * 4.6f, ground + 0.03f),
                                      V(m - d * (gh + 0.4f) - v * 4.6f, ground + 0.03f), V(m - d * (gh + 0.4f) + v * 0.4f, ground + 0.03f), 0.5f);
                }
                else FenceRun(solid, deco, post, a, b, ground, h);
            }

            // outside the long sides: a clipped hedge 2.5 m out and a row of poplars (gap at the gate)
            var hedge = Mats.Colored(new Color(0.16f, 0.3f, 0.14f), 0.05f);
            var trunk = Mats.Colored(new Color(0.3f, 0.24f, 0.18f), 0.1f);
            var crown = Mats.Colored(new Color(0.22f, 0.4f, 0.17f), 0.05f);
            foreach (int side in new[] { -1, 1 })
            {
                float off = side * (W + 2.5f);
                for (float a0 = -L; a0 < L; a0 += 3f)
                {
                    float a1 = Mathf.Min(L, a0 + 3f);
                    if (side == -1 && a1 > -2.5f && a0 < 2.5f) continue;     // the gate towards Alt-Stralau
                    Vector2 h0 = P(a0, off), h1 = P(a1, off);
                    solid.Wall(hedge, h0, h1, ground, ground + 1.6f, 0.9f);
                }
                for (float a = -L + 4f; a < L - 2f; a += 8f)
                {
                    if (side == -1 && Mathf.Abs(a) < 4f) continue;
                    Vector2 t = P(a, side * (W + 4.2f));
                    solid.Box(trunk, V(t, ground) - new Vector3(0.15f, 0, 0.15f), V(t, ground + 3f) + new Vector3(0.15f, 0, 0.15f));
                    deco.Box(crown, V(t, ground + 2.5f) - new Vector3(1.1f, 0, 1.1f), V(t, ground + 9f) + new Vector3(1.1f, 0, 1.1f));
                    deco.Box(crown, V(t, ground + 9f) - new Vector3(0.7f, 0, 0.7f), V(t, ground + 12f) + new Vector3(0.7f, 0, 0.7f));
                }
            }

            // four floodlight masts at the corners, lamps facing the pitch
            var lamp = Mats.Emissive(new Color(1f, 0.97f, 0.88f), 0.6f);
            foreach (var (a, b) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
            {
                Vector2 q = P(a * (L - 0.8f), b * (W + 0.8f));
                solid.Box(Mats.Metal, V(q, ground) - new Vector3(0.12f, 0, 0.12f), V(q, ground + 16f) + new Vector3(0.12f, 0, 0.12f));
                Vector2 into = (c - q).normalized, side = new Vector2(-into.y, into.x);
                solid.Wall(Mats.Anthracite, q - side * 1.2f, q + side * 1.2f, ground + 15.6f, ground + 16.8f, 0.3f);
                deco.Wall(lamp, q - side * 1.1f + into * 0.17f, q + side * 1.1f + into * 0.17f, ground + 15.7f, ground + 16.7f, 0.02f);
            }

            // team benches: two perspex dugouts on the long side opposite the gate
            foreach (float a in new[] { -7f, 7f })
            {
                Vector2 q = P(a, W - 1.4f);
                Vector2 d = u;
                solid.Wall(Mats.Anthracite, q - d * 2.5f + v * 0.6f, q + d * 2.5f + v * 0.6f, ground, ground + 2.1f, 0.05f);
                solid.Wall(Mats.BalconyGlass, q - d * 2.5f + v * 0.6f, q - d * 2.5f - v * 0.6f, ground, ground + 2.1f, 0.03f);
                solid.Wall(Mats.BalconyGlass, q + d * 2.5f + v * 0.6f, q + d * 2.5f - v * 0.6f, ground, ground + 2.1f, 0.03f);
                var r0 = V(q - d * 2.55f + v * 0.65f, ground + 2.12f); var r1 = V(q + d * 2.55f + v * 0.65f, ground + 2.12f);
                var r2 = V(q + d * 2.55f - v * 0.7f, ground + 1.95f); var r3 = V(q - d * 2.55f - v * 0.7f, ground + 1.95f);
                solid.Quad(Mats.BalconyGlass, r0, r1, r2, r3); solid.Quad(Mats.BalconyGlass, r3, r2, r1, r0);
                for (int i = -4; i <= 4; i++)
                {
                    Vector2 sp = q + d * (i * 0.5f) + v * 0.3f;
                    deco.Box(Mats.Colored(new Color(0.1f, 0.25f, 0.6f), 0.3f), V(sp, ground + 0.45f) - new Vector3(0.2f, 0, 0.2f), V(sp, ground + 0.5f) + new Vector3(0.2f, 0, 0.2f));
                }
            }

            // the club's banner on the fence beside the gate (not across it), facing the street
            Vector2 bn = P(-(GateHalfWidth + 5f), -W - 0.06f);
            deco.Wall(Mats.Colored(new Color(0.1f, 0.22f, 0.55f), 0.2f), bn - u * 4f, bn + u * 4f, ground + 1.0f, ground + 2.0f, 0.02f);
            Label(parent, "BSV VICTORIA 90", V(bn - v * 0.03f, ground + 1.65f), -v, 0.022f, Color.white);
            Label(parent, "Friedrichshain e.V. · Sportplatz Alt-Stralau", V(bn - v * 0.03f, ground + 1.25f), -v, 0.01f, new Color(1f, 0.85f, 0.2f));
        }

        static void FenceRun(MeshBuilder solid, MeshBuilder deco, Material post, Vector2 a, Vector2 b, float g, float h)
        {
            solid.Wall(post, a, b, g + h - 0.06f, g + h, 0.06f);
            solid.Wall(post, a, b, g + 1.1f, g + 1.16f, 0.05f);
            solid.Wall(Mats.Mesh, a, b, g, g + h, 0.01f);     // wire mesh: keeps the ball (and you) in
        }

        /// <summary>A full-size goal on the goal line at `mouth`, `outward` pointing away from the pitch.</summary>
        static void Goal(MeshBuilder solid, MeshBuilder deco, Vector2 mouth, Vector2 outward, Vector2 v, float y)
        {
            var white = Mats.PaintWhite;
            float w = GoalHalfWidth, h = GoalHeight, depth = 1.8f;
            Vector2 l = mouth - v * w, r = mouth + v * w;
            foreach (var p in new[] { l, r })
                solid.Box(white, V(p, y) - new Vector3(0.06f, 0, 0.06f), V(p, y + h) + new Vector3(0.06f, 0, 0.06f));
            solid.Wall(white, l - v * 0.06f, r + v * 0.06f, y + h, y + h + 0.12f, 0.12f);
            // net: back, sides and roof
            Vector2 lb = l + outward * depth, rb = r + outward * depth;
            deco.Wall(Mats.Mesh, lb, rb, y, y + h * 0.8f, 0.01f);
            deco.Wall(Mats.Mesh, l, lb, y, y + h, 0.01f);
            deco.Wall(Mats.Mesh, r, rb, y, y + h, 0.01f);
            var t0 = V(l, y + h); var t1 = V(r, y + h); var t2 = V(rb, y + h * 0.8f); var t3 = V(lb, y + h * 0.8f);
            deco.Quad(Mats.Mesh, t0, t1, t2, t3); deco.Quad(Mats.Mesh, t3, t2, t1, t0);
            // invisible solid back so the ball stays in the net
            var stop = new GameObject("Goal net");
            stop.transform.SetParent(root, false);
            stop.transform.position = V((lb + rb) / 2, y + h / 2);
            stop.transform.rotation = Quaternion.LookRotation(V(outward, 0));
            var bc = stop.AddComponent<BoxCollider>();
            bc.size = new Vector3(w * 2f, h, 0.1f);
            foreach (var s in new[] { -1f, 1f })
            {
                var side = new GameObject("Goal side");
                side.transform.SetParent(stop.transform, false);
                side.transform.localPosition = new Vector3(s * w, 0, -depth / 2);
                side.AddComponent<BoxCollider>().size = new Vector3(0.1f, h, depth);
            }
        }

        static void Label(Transform parent, string text, Vector3 pos, Vector2 facing, float size, Color c)
        {
            var go = new GameObject("Label " + text);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(-new Vector3(facing.x, 0, facing.y));
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.characterSize = size; tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = c; tm.fontStyle = FontStyle.Bold;
        }

        /// <summary>Goal line centre at the +Along (side=+1) or -Along (side=-1) end.</summary>
        public static Vector3 GoalCentre(int side) => V(Centre + Along * (side * HalfLength), Y);
        public static Vector2 ToLocal(Vector3 p) { Vector2 d = new Vector2(p.x, p.z) - Centre; return new Vector2(Vector2.Dot(d, Along), Vector2.Dot(d, Across)); }
        public static Vector3 ToWorld(float a, float b) => V(Centre + Along * a + Across * b, Y);
    }
}
