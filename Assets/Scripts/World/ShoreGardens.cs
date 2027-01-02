using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The gardens between the blocks on the south shore and the Spree path (Caroline-Tübbecke-Ufer), as in the photos
    /// of the stretch opposite Hafen Treptow: each block has its garden fenced off from the earth path by a green wire-mesh
    /// fence, mostly with a dense hedge behind it and shrubs in the lawn. Benches stand along the path facing the water,
    /// houseboats are moored at the bank.
    /// </summary>
    public static class ShoreGardens
    {
        public static int Fences, Hedges, Benches, Houseboats;
        public static readonly List<Vector3> BenchSpots = new List<Vector3>();

        public static void Build(WorldData d, Transform root, System.Func<float, float, float> ground)
        {
            Fences = Hedges = Benches = Houseboats = 0;
            BenchSpots.Clear();
            var path = new List<List<Vector2>>();
            foreach (var r in d.roads)
                if (r.name == "Caroline-Tübbecke-Ufer") path.Add(WorldBuilder.Poly(r.p));
            if (path.Count == 0) return;

            var solid = new MeshBuilder();
            var deco = new MeshBuilder();
            var mesh = Mats.Mesh;
            var post = Mats.Colored(new Color(0.24f, 0.32f, 0.26f), 0.3f);
            var hedge = Mats.Colored(new Color(0.17f, 0.32f, 0.14f), 0.04f);
            var hedge2 = Mats.Colored(new Color(0.22f, 0.38f, 0.17f), 0.04f);
            var lawn = Mats.Colored(new Color(0.32f, 0.47f, 0.22f), 0.03f);

            // every path segment, with the intervals along it that get a garden fence on one side
            var segs = new List<(Vector2 a, Vector2 b)>();
            foreach (var pl in path) for (int i = 0; i + 1 < pl.Count; i++) if ((pl[i + 1] - pl[i]).magnitude > 1f) segs.Add((pl[i], pl[i + 1]));
            var spans = new Dictionary<(int seg, int side), List<(float t0, float t1, long id)>>();

            foreach (var b in d.buildings)
            {
                var poly = WorldBuilder.Poly(b.p);
                if (poly.Count < 3) continue;
                Vector2 c = Vector2.zero; foreach (var p in poly) c += p; c /= poly.Count;
                if (c.magnitude < 75f) continue;                       // Alt-Stralau 13-15 has its own grounds
                if (Factories.Handles(b.id)) continue;
                if (b.type == "garage" || b.type == "garages" || b.type == "shed" || b.type == "houseboat" || b.type == "boat") continue;
                // the nearest path segment to the building
                int best = -1; float bd = 50f;
                for (int i = 0; i < segs.Count; i++)
                {
                    float dd = SegDist(c, segs[i].a, segs[i].b);
                    if (dd < bd) { bd = dd; best = i; }
                }
                if (best < 0) continue;
                var (a, e) = segs[best];
                float len = (e - a).magnitude;
                Vector2 u = (e - a) / len, n = new Vector2(-u.y, u.x);
                int side = Vector2.Dot(c - a, n) > 0 ? 1 : -1;
                float t0 = float.MaxValue, t1 = float.MinValue, near = float.MaxValue;
                foreach (var p in poly)
                {
                    float t = Vector2.Dot(p - a, u), o = Vector2.Dot(p - a, n) * side;
                    t0 = Mathf.Min(t0, t); t1 = Mathf.Max(t1, t); near = Mathf.Min(near, o);
                }
                if (near < 5f || near > 38f) continue;                 // standing on the path, or far behind other houses
                // is the building actually on the land side (higher ground than the path's other side)?
                Vector2 mid = a + u * Mathf.Clamp((t0 + t1) * 0.5f, 0, len);
                if (ground(mid.x + n.x * side * 4f, mid.y + n.y * side * 4f) < ground(mid.x - n.x * side * 4f, mid.y - n.y * side * 4f) - 0.3f) continue;
                t0 = Mathf.Max(-2f, t0 - 1.5f); t1 = Mathf.Min(len + 2f, t1 + 1.5f);
                if (t1 - t0 < 3f) continue;
                if (!spans.TryGetValue((best, side), out var list)) spans[(best, side)] = list = new List<(float, float, long)>();
                list.Add((t0, t1, b.id));
            }

            // roads and paths that come down to the shore path leave gaps (garden gates, street ends)
            var cross = new List<(Vector2 a, Vector2 b, float r)>();
            foreach (var r in d.roads)
            {
                if (r.name == "Caroline-Tübbecke-Ufer" || r.area == 1 || r.bridge == 1) continue;
                var q = r.p;
                for (int i = 0; i + 3 < q.Length; i += 2)
                {
                    var ra = new Vector2(q[i], q[i + 1]); var rb = new Vector2(q[i + 2], q[i + 3]);
                    var m = (ra + rb) * 0.5f;
                    bool nearPath = false;
                    foreach (var sg in segs) if (SegDist(m, sg.a, sg.b) < 60f + (rb - ra).magnitude) { nearPath = true; break; }
                    if (nearPath) cross.Add((ra, rb, r.w * 0.5f + 0.6f));
                }
            }
            bool Crossing(Vector2 p)
            {
                foreach (var c in cross) if (SegDist(p, c.a, c.b) < c.r) return true;
                return false;
            }

            var rng = new System.Random(1312);
            float R() => (float)rng.NextDouble();
            foreach (var kv in spans)
            {
                var (a, e) = segs[kv.Key.seg];
                float len = (e - a).magnitude;
                Vector2 u = (e - a) / len, n = new Vector2(-u.y, u.x) * kv.Key.side;
                // merge overlapping spans
                var list = kv.Value; list.Sort((x, y) => x.t0.CompareTo(y.t0));
                var merged = new List<(float t0, float t1, long id)>();
                foreach (var s in list)
                {
                    if (merged.Count > 0 && s.t0 <= merged[merged.Count - 1].t1 + 1f)
                    {
                        var m = merged[merged.Count - 1];
                        merged[merged.Count - 1] = (m.t0, Mathf.Max(m.t1, s.t1), m.id);
                    }
                    else merged.Add(s);
                }
                foreach (var (t0, t1, id) in merged)
                {
                    bool withHedge = id % 10 < 7;
                    const float fenceOff = 1.75f;
                    // walk along in 2.5 m panels, skipping where a road or path comes in
                    for (float t = t0; t < t1 - 0.3f; t += 2.5f)
                    {
                        float tb = Mathf.Min(t + 2.5f, t1);
                        Vector2 pa = a + u * t + n * fenceOff, pb = a + u * tb + n * fenceOff;
                        if (Crossing((pa + pb) * 0.5f) || Crossing(pa) || Crossing(pb)) continue;
                        float ga = ground(pa.x, pa.y), gb = ground(pb.x, pb.y), g = Mathf.Min(ga, gb);
                        if (g < Site.GroundY - 1.2f) continue;              // the bank drops away here
                        // wire mesh between two posts, top tube
                        Vector3 A = new Vector3(pa.x, g, pa.y), B = new Vector3(pb.x, g, pb.y);
                        float h = 1.25f;
                        deco.Quad(mesh, A, A + Vector3.up * h, B + Vector3.up * h, B, new Vector2(0, 0), new Vector2(0, 1), new Vector2(tb - t, 1), new Vector2(tb - t, 0));
                        deco.Quad(mesh, B, B + Vector3.up * h, A + Vector3.up * h, A, new Vector2(0, 0), new Vector2(0, 1), new Vector2(tb - t, 1), new Vector2(tb - t, 0));
                        solid.Wall(post, pa, pb, g + h - 0.03f, g + h + 0.02f, 0.04f);
                        solid.Box(post, new Vector3(pa.x - 0.035f, g, pa.y - 0.035f), new Vector3(pa.x + 0.035f, g + h + 0.05f, pa.y + 0.035f));
                        // an invisible-enough low collider so you can't walk through the mesh (you can still jump it)
                        solid.Wall(post, pa, pb, g, g + 0.05f, 0.05f);
                        Fences++;
                        // the hedge behind the fence: dense, uneven, sometimes with a gap
                        if (withHedge && R() > 0.06f)
                        {
                            Vector2 ha = pa + n * 0.75f, hb = pb + n * 0.75f;
                            float hh = 1.4f + R() * 0.7f;
                            solid.Wall(R() > 0.5f ? hedge : hedge2, ha, hb, g, g + hh, 0.85f + R() * 0.25f, 0.6f);
                            Hedges++;
                        }
                        // shrubs and lawn in the garden behind
                        if (R() < 0.45f)
                        {
                            Vector2 sp = a + u * (t + R() * 2.5f) + n * (fenceOff + 2.2f + R() * 3.5f);
                            float gs = ground(sp.x, sp.y), s = 0.45f + R() * 0.55f;
                            solid.Box(R() > 0.5f ? hedge : hedge2, new Vector3(sp.x - s, gs, sp.y - s), new Vector3(sp.x + s, gs + s * 1.7f, sp.y + s), 0.6f);
                        }
                    }
                    // a strip of lawn between fence and building, slightly above the terrain
                    {
                        Vector2 l0 = a + u * t0 + n * (fenceOff + 0.1f), l1 = a + u * t1 + n * (fenceOff + 0.1f);
                        Vector2 l2 = l1 + n * 4.5f, l3 = l0 + n * 4.5f;
                        float g = ground((l0.x + l2.x) * 0.5f, (l0.y + l2.y) * 0.5f) + 0.04f;
                        if (g > Site.GroundY - 1.2f)
                        {
                            var q0 = new Vector3(l0.x, g, l0.y); var q1 = new Vector3(l1.x, g, l1.y); var q2 = new Vector3(l2.x, g, l2.y); var q3 = new Vector3(l3.x, g, l3.y);
                            if (Vector3.Cross(q1 - q0, q2 - q0).y < 0) deco.Quad(lawn, q0, q1, q2, q3, 0.3f); else deco.Quad(lawn, q0, q3, q2, q1, 0.3f);
                        }
                    }
                }
            }

            // benches along the path, on the water side, facing the Spree: one every 42 m of path, each on its own.
            // The path comes from OSM in separate pieces: each piece is walked from its start (the spacing used to run
            // on across pieces and start them at a negative distance, stacking two to four benches within a few metres).
            var benchWood = Mats.Wood;
            // benches that stand there anyway: Herr Wolff's and Hanna's (Gameplay/Cast.cs) and the one at the Karl-Marx square
            var taken = new List<Vector2> { SiteW(76f, -27.3f), SiteW(27f, -26.25f), new Vector2(127.5f, -69.3f) };
            foreach (var pl in path)
            {
                float walked = 0f, next = 20f;
                for (int i = 0; i + 1 < pl.Count; i++)
                {
                    Vector2 a = pl[i], e = pl[i + 1];
                    float len = (e - a).magnitude;
                    if (len < 1f) { walked += len; continue; }
                    Vector2 u = (e - a) / len, n = new Vector2(-u.y, u.x);
                    for (; next <= walked + len; next += 42f)
                    {
                        Vector2 p = a + u * (next - walked);
                        float gl = ground(p.x + n.x * 5f, p.y + n.y * 5f), gr = ground(p.x - n.x * 5f, p.y - n.y * 5f);
                        Vector2 water = gl < gr ? n : -n;
                        Vector2 bp = p + water * 2.0f;
                        if (Crossing(bp)) continue;
                        float g = ground(bp.x, bp.y);
                        if (g < Site.GroundY - 0.8f || p.magnitude < 70f) continue;
                        bool near = false;
                        foreach (var q in BenchSpots) if ((new Vector2(q.x, q.z) - bp).magnitude < 20f) near = true;
                        foreach (var q in taken) if ((q - bp).magnitude < 20f) near = true;
                        if (near) continue;
                        Bench(solid, benchWood, post, bp, water, u, g);
                        BenchSpots.Add(new Vector3(bp.x, g, bp.y));
                        Benches++;
                    }
                    walked += len;
                }
            }

            solid.Build("Shore gardens", root, true);
            deco.Build("Shore gardens (mesh, lawn)", root, false);

            // houseboats moored at the bank opposite Hafen Treptow
            foreach (var (near, colour) in new[] { (new Vector2(110f, -100f), new Color(0.9f, 0.9f, 0.86f)), (new Vector2(205f, -155f), new Color(0.35f, 0.45f, 0.5f)), (new Vector2(310f, -186f), new Color(0.72f, 0.5f, 0.32f)) })
            {
                // nearest point on the path, then out over the water until it is deep enough
                int si = 0; float sd = float.MaxValue;
                for (int i = 0; i < segs.Count; i++) { float dd = SegDist(near, segs[i].a, segs[i].b); if (dd < sd) { sd = dd; si = i; } }
                var (a, e) = segs[si];
                Vector2 u = (e - a).normalized, n = new Vector2(-u.y, u.x);
                Vector2 onPath = a + u * Mathf.Clamp(Vector2.Dot(near - a, u), 0, (e - a).magnitude);
                if (ground(onPath.x + n.x * 8, onPath.y + n.y * 8) > ground(onPath.x - n.x * 8, onPath.y - n.y * 8)) n = -n;
                Vector2 spot = onPath;
                for (float o = 4f; o < 40f; o += 1f) { spot = onPath + n * o; if (ground(spot.x, spot.y) < -1.5f) break; }
                spot += n * 3.5f;
                Houseboat(root, new Vector3(spot.x, 0f, spot.y), Mathf.Atan2(u.x, u.y) * Mathf.Rad2Deg, colour);
                Houseboats++;
            }
        }

        static Vector2 SiteW(float x, float z) { var w = Site.ToWorld(x, 0f, z); return new Vector2(w.x, w.z); }

        static void Bench(MeshBuilder mb, Material wood, Material steel, Vector2 p, Vector2 facing, Vector2 along, float g)
        {
            Vector3 P(float x, float z, float y) => new Vector3(p.x + along.x * x + facing.x * z, g + y, p.y + along.y * x + facing.y * z);
            float yaw = Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg;
            var saved = mb.Transform;
            mb.Transform = Matrix4x4.TRS(new Vector3(p.x, g, p.y), Quaternion.Euler(0, yaw, 0), Vector3.one);
            // seat slats, backrest towards the path, two steel legs
            for (int k = 0; k < 3; k++) mb.Box(wood, new Vector3(-0.9f, 0.42f, -0.2f + k * 0.14f), new Vector3(0.9f, 0.46f, -0.09f + k * 0.14f));
            for (int k = 0; k < 2; k++) mb.Box(wood, new Vector3(-0.9f, 0.55f + k * 0.16f, -0.28f), new Vector3(0.9f, 0.66f + k * 0.16f, -0.24f));
            foreach (var x in new[] { -0.75f, 0.75f })
            {
                mb.Box(steel, new Vector3(x - 0.03f, 0f, -0.22f), new Vector3(x + 0.03f, 0.42f, 0.2f));
                mb.Box(steel, new Vector3(x - 0.03f, 0.42f, -0.3f), new Vector3(x + 0.03f, 0.9f, -0.24f));
            }
            mb.Transform = saved;
            _ = P(0, 0, 0);
        }

        /// <summary>A modern houseboat: a pontoon hull, a timber-clad cabin with big windows, a roof terrace with a railing. It floats with the flood.</summary>
        static void Houseboat(Transform root, Vector3 pos, float yaw, Color clad)
        {
            var go = new GameObject("Houseboat");
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true;
            var mb = new MeshBuilder();
            var hull = Mats.Colored(new Color(0.2f, 0.22f, 0.24f), 0.4f);
            var wall = Mats.Colored(clad, 0.2f);
            mb.Box(hull, new Vector3(-2.4f, -0.6f, -6f), new Vector3(2.4f, 0.4f, 6f));
            mb.Box(Mats.Wood, new Vector3(-2.4f, 0.4f, -6f), new Vector3(2.4f, 0.46f, 6f));
            // cabin: walls with a long window band on both sides and a glass front
            mb.Box(wall, new Vector3(-2.0f, 0.46f, -4.5f), new Vector3(2.0f, 1.2f, 3.5f));
            mb.Box(wall, new Vector3(-2.0f, 2.55f, -4.5f), new Vector3(2.0f, 2.85f, 3.5f));
            mb.Box(Mats.Glass, new Vector3(-1.98f, 1.2f, -4.4f), new Vector3(1.98f, 2.55f, 3.4f));
            for (float z = -4.5f; z <= 3.5f; z += 2f)
                foreach (var x in new[] { -2.0f, 1.9f })
                    mb.Box(wall, new Vector3(x, 1.2f, z - 0.06f), new Vector3(x + 0.1f, 2.55f, z + 0.06f));
            mb.Box(wall, new Vector3(-2.0f, 1.2f, -4.5f), new Vector3(2.0f, 2.55f, -4.3f));
            // roof terrace with railing and two chairs
            mb.Box(Mats.Wood, new Vector3(-2.2f, 2.85f, -4.7f), new Vector3(2.2f, 2.95f, 3.7f));
            foreach (var x in new[] { -2.15f, 2.1f }) mb.Box(Mats.Metal, new Vector3(x, 2.95f, -4.7f), new Vector3(x + 0.05f, 3.9f, 3.7f), 0.5f, true, false);
            mb.Box(Mats.Fabric(new Color(0.8f, 0.3f, 0.2f)), new Vector3(-0.8f, 2.95f, 1.5f), new Vector3(-0.2f, 3.4f, 2.1f));
            mb.Box(Mats.Fabric(new Color(0.2f, 0.4f, 0.6f)), new Vector3(0.3f, 2.95f, 1.5f), new Vector3(0.9f, 3.4f, 2.1f));
            // potted plants on the front deck
            mb.Box(Mats.Colored(new Color(0.22f, 0.42f, 0.18f), 0.05f), new Vector3(-1.8f, 0.46f, 4.6f), new Vector3(-1.0f, 1.3f, 5.4f));
            mb.Box(Mats.Colored(new Color(0.22f, 0.42f, 0.18f), 0.05f), new Vector3(1.0f, 0.46f, 4.8f), new Vector3(1.6f, 1.1f, 5.4f));
            var body = mb.Build("Hull", go.transform, true);
            body.isStatic = false;
            go.AddComponent<Gameplay.Bobber>();
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return (p - (a + ab * t)).magnitude;
        }
    }
}
