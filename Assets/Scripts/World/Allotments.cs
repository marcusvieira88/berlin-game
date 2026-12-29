using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Kleingartenanlage "Alfred Kowalke": many small Lauben (the 44 allotment houses from OpenStreetMap, on their
    /// real footprints), each in its own little garden behind a picket fence or a hedge, with a garden gate onto one of
    /// the two narrow lanes that cross the colony from Alt-Stralau to the Uferweg by the bay. A hedge runs round the
    /// whole colony, with a gate and the club's sign where the lanes come in from Alt-Stralau.
    /// Gardens are laid out by giving every patch of ground to the nearest Laube; fences follow the borders.
    /// </summary>
    public static class Allotments
    {
        public static bool Built { get; private set; }
        public static Vector3 GardenerSpot;
        public static Vector2 MainGate, MainGateInward;
        public static float GardenerYaw;

        static List<Vector2> outline;
        static readonly List<(List<Vector2> poly, Vector2 c, BuildingData b)> huts = new List<(List<Vector2>, Vector2, BuildingData)>();
        static readonly List<(Vector2 a, Vector2 b)> lanes = new List<(Vector2, Vector2)>();

        /// <summary>A point a few metres into the lane from the main gate, and the direction the lane runs on.</summary>
        public static (Vector2 at, Vector2 dir) LaneFromGate(float inside)
        {
            float best = float.MaxValue; Vector2 a0 = MainGate, b0 = MainGate + MainGateInward;
            foreach (var (a, b) in lanes)
            {
                if ((a - MainGate).sqrMagnitude < best) { best = (a - MainGate).sqrMagnitude; a0 = a; b0 = b; }
                if ((b - MainGate).sqrMagnitude < best) { best = (b - MainGate).sqrMagnitude; a0 = b; b0 = a; }
            }
            Vector2 d = (b0 - a0).normalized;
            return (a0 + d * Mathf.Min(inside, (b0 - a0).magnitude * 0.5f), d);
        }
        static System.Func<float, float, float> ground;
        static readonly System.Random rng = new System.Random(1944);

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        static float R() => (float)rng.NextDouble();

        /// <summary>Before the buildings: find the colony, its Lauben and its lanes.</summary>
        public static void Plan(WorldData data, System.Func<float, float, float> groundAt)
        {
            ground = groundAt;
            huts.Clear(); lanes.Clear(); outline = null;
            if (data.pois == null) return;
            foreach (var p in data.pois)
                if (p.kind == "allotments" && p.p != null && p.p.Length >= 6) { outline = WorldBuilder.Poly(p.p); break; }
            if (outline == null) return;
            foreach (var b in data.buildings)
            {
                if (b.type != "allotment_house") continue;
                var poly = WorldBuilder.Poly(b.p);
                if (poly.Count < 3) continue;
                Vector2 c = Vector2.zero; foreach (var q in poly) c += q; c /= poly.Count;
                if (Triangulator.PointInPolygon(c, outline)) huts.Add((poly, c, b));
            }
            foreach (var r in data.roads)
            {
                if (r.hw != "footway" && r.hw != "path") continue;
                for (int i = 0; i + 3 < r.p.Length; i += 2)
                {
                    Vector2 a = new Vector2(r.p[i], r.p[i + 1]), b = new Vector2(r.p[i + 2], r.p[i + 3]);
                    if (Triangulator.PointInPolygon((a + b) / 2, outline) || Triangulator.PointInPolygon(a, outline) || Triangulator.PointInPolygon(b, outline))
                        lanes.Add((a, b));
                }
            }
        }

        /// <summary>Inside the colony's outline (it has its own fences and gates).</summary>
        public static bool Inside(Vector2 p) => outline != null && Triangulator.PointInPolygon(p, outline);

        /// <summary>Would a tree here stand in (or right against) a Laube?</summary>
        public static bool NearLaube(Vector2 p) { foreach (var h in huts) if ((h.c - p).sqrMagnitude < 16f) return true; return false; }

        public static bool IsLaube(long id) { foreach (var h in huts) if (h.b.id == id) return true; return false; }

        static float LaneDistance(Vector2 p, out Vector2 nearest)
        {
            float best = float.MaxValue; nearest = p;
            foreach (var (a, b) in lanes)
            {
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                Vector2 q = a + ab * t;
                float d = (p - q).magnitude;
                if (d < best) { best = d; nearest = q; }
            }
            return best;
        }

        // ------------------------------------------------------------------ the Lauben
        static readonly Color[] HutColours =
        {
            new Color(0.32f, 0.45f, 0.3f), new Color(0.55f, 0.2f, 0.16f), new Color(0.82f, 0.72f, 0.5f), new Color(0.3f, 0.42f, 0.55f),
            new Color(0.45f, 0.32f, 0.2f), new Color(0.9f, 0.88f, 0.8f), new Color(0.65f, 0.55f, 0.35f), new Color(0.25f, 0.3f, 0.28f),
        };

        /// <summary>A Laube on its OSM footprint: plank walls, a door towards the lane, a window with shutters, its roof.</summary>
        public static void Laube(MeshBuilder mb, List<Vector2> poly, float g, BuildingData b)
        {
            var (c, u, L, W) = Roofs.Box(poly);
            L = Mathf.Max(L - 0.05f, 1.2f); W = Mathf.Max(W - 0.05f, 1.0f);
            Vector2 v = new Vector2(-u.y, u.x);
            int k = (int)(Mathf.Abs(b.id) % HutColours.Length);
            var planks = Mats.Colored(HutColours[k], 0.15f);
            var trim = Mats.Colored(k == 5 ? new Color(0.3f, 0.45f, 0.3f) : new Color(0.92f, 0.9f, 0.84f), 0.2f);
            float h = b.lv >= 2 ? 4.2f : 2.35f;
            Vector2[] q = { c - u * L - v * W, c + u * L - v * W, c + u * L + v * W, c - u * L + v * W };
            for (int i = 0; i < 4; i++) mb.Wall(planks, q[i], q[(i + 1) % 4], g, g + h, 0.08f);
            mb.Polygon(Mats.Wood, new List<Vector2>(q), g + 0.05f, true);
            // vertical battens give the plank look
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = q[i], e = q[(i + 1) % 4], d = (e - a).normalized, n = new Vector2(d.y, -d.x);
                float len = Vector2.Distance(a, e);
                for (float s = 0.3f; s < len - 0.1f; s += 0.6f)
                    mb.Wall(trim, a + d * s + n * 0.05f, a + d * (s + 0.04f) + n * 0.05f, g, g + h, 0.02f);
            }

            // door on the side facing the nearest lane, a window with shutters beside it
            LaneDistance(c, out var lane);
            Vector2 toLane = lane - c;
            Vector2 face; float half;
            if (Mathf.Abs(Vector2.Dot(toLane, u)) / L > Mathf.Abs(Vector2.Dot(toLane, v)) / W) { face = u * Mathf.Sign(Vector2.Dot(toLane, u)); half = L; }
            else { face = v * Mathf.Sign(Vector2.Dot(toLane, v)); half = W; }
            Vector2 along = new Vector2(-face.y, face.x);
            float sideHalf = face == u || face == -u ? W : L;
            Vector2 front = c + face * (half + 0.05f);
            var door = Mats.Colored(new Color(0.25f, 0.18f, 0.12f), 0.2f);
            Vector2 dc = front - along * Mathf.Min(0.45f, sideHalf * 0.4f);
            mb.Wall(door, dc - along * 0.42f, dc + along * 0.42f, g + 0.05f, g + 1.95f, 0.03f);
            if (sideHalf > 1.1f)
            {
                Vector2 wc = front + along * Mathf.Min(0.75f, sideHalf * 0.5f);
                mb.Wall(Mats.Colored(new Color(0.12f, 0.15f, 0.18f), 0.9f), wc - along * 0.35f, wc + along * 0.35f, g + 0.95f, g + 1.7f, 0.03f);
                mb.Wall(trim, wc - along * 0.38f, wc + along * 0.38f, g + 0.9f, g + 0.95f, 0.06f);
                var shutter = Mats.Colored(k % 2 == 0 ? new Color(0.2f, 0.4f, 0.25f) : new Color(0.6f, 0.15f, 0.12f), 0.2f);
                mb.Wall(shutter, wc - along * 0.72f, wc - along * 0.38f, g + 0.95f, g + 1.7f, 0.04f);
                mb.Wall(shutter, wc + along * 0.38f, wc + along * 0.72f, g + 0.95f, g + 1.7f, 0.04f);
            }

            // roof: gabled ridge along the long side, skillion falling to the back, or flat with felt
            string shape = string.IsNullOrEmpty(b.roof) ? (k % 3 == 0 ? "skillion" : "gabled") : b.roof;
            var felt = Mats.Colored(k % 2 == 0 ? new Color(0.22f, 0.22f, 0.23f) : new Color(0.45f, 0.18f, 0.14f), 0.1f);
            float o = 0.3f;
            Vector2 c0 = c - u * (L + o) - v * (W + o), c1 = c + u * (L + o) - v * (W + o), c2 = c + u * (L + o) + v * (W + o), c3 = c - u * (L + o) + v * (W + o);
            float top = g + h;
            if (shape == "skillion" || shape == "flat")
            {
                float rise = shape == "flat" ? 0.12f : 0.55f;
                Vector3 a0 = V(c0, top), a1 = V(c1, top), a2 = V(c2, top + rise), a3 = V(c3, top + rise);
                mb.Quad(felt, a0, a1, a2, a3); mb.Quad(felt, a3, a2, a1, a0);
                // gable triangles of the slope
                mb.Triangle(planks, V(q[1], top), V(q[2], top), V(q[2], top + rise), Vector2.zero, Vector2.zero, Vector2.zero);
                mb.Triangle(planks, V(q[3], top + rise), V(q[3], top), V(q[0], top), Vector2.zero, Vector2.zero, Vector2.zero);
                mb.Wall(planks, q[2], q[3], top, top + rise, 0.08f);
            }
            else
            {
                float rise = Mathf.Min(W * 0.9f, 1.3f);
                Vector3 r0 = V(c - u * (L + o), top + rise), r1 = V(c + u * (L + o), top + rise);
                mb.Quad(felt, V(c0, top - 0.05f), V(c1, top - 0.05f), r1, r0); mb.Quad(felt, r0, r1, V(c1, top - 0.05f), V(c0, top - 0.05f));
                mb.Quad(felt, V(c2, top - 0.05f), V(c3, top - 0.05f), r0, r1); mb.Quad(felt, r1, r0, V(c3, top - 0.05f), V(c2, top - 0.05f));
                foreach (int s in new[] { -1, 1 })
                {
                    Vector2 e0 = c + u * (s * L) - v * W, e1 = c + u * (s * L) + v * W;
                    Vector3 apex = V(c + u * (s * L), top + rise);
                    mb.Triangle(planks, V(e0, top), apex, V(e1, top), Vector2.zero, Vector2.zero, Vector2.zero);
                    mb.Triangle(planks, V(e1, top), apex, V(e0, top), Vector2.zero, Vector2.zero, Vector2.zero);
                }
            }
        }

        // ------------------------------------------------------------------ gardens, fences, hedges, gates
        public static void Build(Transform parent)
        {
            void label(string text, Vector3 pos, Vector2 facing, float size, Color col)
            {
                var go = new GameObject("Label " + text);
                go.transform.SetParent(parent, false);
                go.transform.position = pos;
                go.transform.rotation = Quaternion.LookRotation(-new Vector3(facing.x, 0, facing.y));
                var tm = go.AddComponent<TextMesh>();
                tm.text = text; tm.characterSize = size; tm.fontSize = 64; tm.color = col; tm.fontStyle = FontStyle.Bold;
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            }
            if (outline == null || huts.Count == 0) return;
            Built = true;
            gatesAt.Clear();
            var solid = new MeshBuilder(); var deco = new MeshBuilder();
            var fenceCol = new FenceColliders();
            var picket = PicketMaterial();
            var hedge = Mats.Colored(new Color(0.18f, 0.33f, 0.16f), 0.05f);

            // grid in the colony's own frame (along the lanes)
            Vector2 u = Vector2.up;
            if (lanes.Count > 0)
            {
                Vector2 sum = Vector2.zero;
                foreach (var (a, b) in lanes) { var d = b - a; if (d.y < 0) d = -d; sum += d; }
                u = sum.normalized;
            }
            Vector2 v = new Vector2(-u.y, u.x);
            float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
            foreach (var p in outline) { float a = Vector2.Dot(p, u), b = Vector2.Dot(p, v); a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); b0 = Mathf.Min(b0, b); b1 = Mathf.Max(b1, b); }
            const float cell = 1f;
            int na = Mathf.CeilToInt((a1 - a0) / cell), nb = Mathf.CeilToInt((b1 - b0) / cell);
            var owner = new int[na, nb];   // -2 outside, -1 lane / common ground, else hut index
            Vector2 Cell(int i, int j) => u * (a0 + (i + 0.5f) * cell) + v * (b0 + (j + 0.5f) * cell);
            for (int i = 0; i < na; i++)
                for (int j = 0; j < nb; j++)
                {
                    var p = Cell(i, j);
                    if (!Triangulator.PointInPolygon(p, outline)) { owner[i, j] = -2; continue; }
                    if (LaneDistance(p, out _) < 1.9f) { owner[i, j] = -1; continue; }
                    int best = -1; float bd = 15f * 15f;
                    for (int h = 0; h < huts.Count; h++) { float d = (huts[h].c - p).sqrMagnitude; if (d < bd) { bd = d; best = h; } }
                    owner[i, j] = best;
                }

            // each garden's gate: the border cell nearest its Laube that touches a lane
            var gate = new Dictionary<int, (int i, int j, int di, int dj)>();
            var gateD = new Dictionary<int, float>();
            int[,] dirs = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };
            for (int i = 0; i < na; i++)
                for (int j = 0; j < nb; j++)
                {
                    int o = owner[i, j]; if (o < 0) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        int ii = i + dirs[k, 0], jj = j + dirs[k, 1];
                        if (ii < 0 || jj < 0 || ii >= na || jj >= nb || owner[ii, jj] != -1) continue;
                        float d = (Cell(i, j) - huts[o].c).sqrMagnitude;
                        if (!gateD.TryGetValue(o, out var cur) || d < cur) { gateD[o] = d; gate[o] = (i, j, dirs[k, 0], dirs[k, 1]); }
                    }
                }

            // fences along every border between two gardens, or a garden and the lane; hedges between some gardens
            int fenceRuns = 0;
            void Border(Vector2 pa, Vector2 pb, bool isHedge)
            {
                float ga = ground(pa.x, pa.y), gb = ground(pb.x, pb.y), gg = Mathf.Min(ga, gb);
                if (isHedge) solid.Wall(hedge, pa, pb, gg, gg + 1.5f, 0.6f);
                else
                {
                    deco.Quad(picket, V(pa, gg), V(pa, gg + 1.0f), V(pb, gg + 1.0f), V(pb, gg), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
                    deco.Quad(picket, V(pb, gg), V(pb, gg + 1.0f), V(pa, gg + 1.0f), V(pa, gg), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0));
                    fenceCol.Add(pa, pb, gg);          // you have to jump it, or use the garden gate
                }
                fenceRuns++;
            }
            for (int i = 0; i < na; i++)
                for (int j = 0; j < nb; j++)
                {
                    int o = owner[i, j]; if (o < 0) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        int ii = i + dirs[k, 0], jj = j + dirs[k, 1];
                        int other = ii < 0 || jj < 0 || ii >= na || jj >= nb ? -2 : owner[ii, jj];
                        if (other == o) continue;
                        if (other >= 0 && other < o) continue;           // garden/garden borders drawn once
                        if (other == -2) continue;                       // the outer hedge does the colony border
                        if (gate.TryGetValue(o, out var gt) && gt.i == i && gt.j == j && gt.di == dirs[k, 0] && gt.dj == dirs[k, 1]) continue;   // garden gate: open
                        Vector2 c = Cell(i, j), off = (u * dirs[k, 0] + v * dirs[k, 1]) * (cell / 2), side = (v * dirs[k, 0] - u * dirs[k, 1]) * (cell / 2);
                        bool isHedge = other >= 0 && ((o * 7 + other * 13) % 4 == 0);
                        Border(c + off - side, c + off + side, isHedge);
                    }
                }

            // the outer hedge, with gaps where the lanes come in and go out
            for (int e = 0; e < outline.Count; e++)
            {
                Vector2 pa = outline[e], pb = outline[(e + 1) % outline.Count];
                float len = Vector2.Distance(pa, pb);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / 1.5f));
                for (int s = 0; s < n; s++)
                {
                    Vector2 qa = Vector2.Lerp(pa, pb, s / (float)n), qb = Vector2.Lerp(pa, pb, (s + 1) / (float)n);
                    if (LaneDistance((qa + qb) / 2, out _) < 2.2f) continue;
                    float gg = Mathf.Min(ground(qa.x, qa.y), ground(qb.x, qb.y));
                    solid.Wall(hedge, qa, qb, gg, gg + 1.8f, 0.9f);
                }
            }

            // gates and signs where each lane meets the colony border
            int signs = 0;
            Vector2 mainGate = Vector2.zero; float mainScore = float.MaxValue;
            foreach (var (a, b) in lanes)
                foreach (var end in new[] { a, b })
                {
                    if (Triangulator.PointInPolygon(end, outline) && DistToOutline(end) > 3f) continue;
                    if (DistToOutline(end) > 6f) continue;
                    bool dup = false;
                    foreach (var prev in gatesAt) if ((prev - end).sqrMagnitude < 25f) dup = true;
                    if (dup) continue;
                    gatesAt.Add(end);
                    Vector2 inward = (Centroid() - end).normalized;
                    Vector2 across = new Vector2(-inward.y, inward.x);
                    float g0 = ground(end.x, end.y);
                    var wood = Mats.Colored(new Color(0.36f, 0.25f, 0.15f), 0.2f);
                    foreach (int s in new[] { -1, 1 })
                        solid.Box(wood, V(end + across * (s * 1.4f), g0) - new Vector3(0.07f, 0, 0.07f), V(end + across * (s * 1.4f), g0 + 2.6f) + new Vector3(0.07f, 0, 0.07f));
                    solid.Wall(wood, end - across * 1.55f, end + across * 1.55f, g0 + 2.45f, g0 + 2.95f, 0.12f);
                    label("Kleingartenanlage", V(end - inward * 0.08f, g0 + 2.83f), -inward, 0.0075f, new Color(0.95f, 0.9f, 0.75f));
                    label("»Alfred Kowalke« e.V.", V(end - inward * 0.08f, g0 + 2.6f), -inward, 0.0085f, new Color(0.95f, 0.9f, 0.75f));
                    signs++;
                    // the main gate is the one nearest Alt-Stralau (south-west end)
                    float score = end.x + end.y;
                    if (score < mainScore) { mainScore = score; mainGate = end; }
                }

            MainGate = mainGate;
            MainGateInward = (Centroid() - mainGate).normalized;
            // garden life: beds, a fruit tree, sunflowers, a rain barrel, chairs and a parasol, the odd gnome
            var cellsOf = new Dictionary<int, List<Vector2>>();
            for (int i = 0; i < na; i++) for (int j = 0; j < nb; j++) { int o = owner[i, j]; if (o < 0) continue; if (!cellsOf.TryGetValue(o, out var l)) cellsOf[o] = l = new List<Vector2>(); l.Add(Cell(i, j)); }
            var soil = Mats.Colored(new Color(0.33f, 0.24f, 0.16f), 0.02f);
            var leaf = Mats.Colored(new Color(0.3f, 0.52f, 0.22f), 0.05f);
            var trunk = Mats.Trunk;
            var lawn = Mats.Colored(new Color(0.36f, 0.52f, 0.24f), 0.03f);
            foreach (var kv in cellsOf)
            {
                var hut = huts[kv.Key];
                var free = kv.Value.FindAll(p => !Triangulator.PointInPolygon(p, hut.poly) && MinDistToPoly(p, hut.poly) > 1.3f);
                // a mown lawn under it all
                foreach (var p in kv.Value)
                {
                    float gp = ground(p.x, p.y) + 0.025f;
                    Vector2 hu = u * 0.5f, hv = v * 0.5f;
                    deco.Quad(lawn, V(p - hu - hv, gp), V(p - hu + hv, gp), V(p + hu + hv, gp), V(p + hu - hv, gp), 1f);
                }
                Shuffle(free);
                int used = 0;
                Vector2 Next() => free[used++ % Mathf.Max(1, free.Count)];
                if (free.Count < 4) continue;
                // two or three vegetable beds
                int beds = 2 + rng.Next(2);
                for (int bI = 0; bI < beds; bI++)
                {
                    var p = Next(); float gp = ground(p.x, p.y);
                    solid.Wall(Mats.Wood, p - u * 1.1f, p + u * 1.1f, gp, gp + 0.3f, 0.9f);
                    deco.Wall(soil, p - u * 1.05f, p + u * 1.05f, gp + 0.3f, gp + 0.32f, 0.85f);
                    for (int r = -1; r <= 1; r++)
                        for (float s = -0.9f; s <= 0.9f; s += 0.3f)
                            WorldBuilder.Blob(deco, leaf, V(p + u * s + v * (r * 0.28f), gp + 0.42f), new Vector3(0.22f, 0.2f, 0.22f));
                }
                // a fruit tree
                {
                    var p = Next(); float gp = ground(p.x, p.y);
                    WorldBuilder.Prism(solid, trunk, V(p, gp), 0.09f, 1.7f, 5);
                    WorldBuilder.Blob(deco, Mats.Leaves(rng.Next(3)), V(p, gp + 2.4f), new Vector3(2.2f, 1.8f, 2.2f));
                    if (rng.Next(2) == 0)
                        for (int f = 0; f < 6; f++)
                            WorldBuilder.Blob(deco, Mats.Colored(new Color(0.8f, 0.15f, 0.1f), 0.4f), V(p + new Vector2(R() - 0.5f, R() - 0.5f) * 1.6f, gp + 1.8f + R() * 0.9f), Vector3.one * 0.12f);
                }
                // sunflowers
                if (rng.Next(3) > 0)
                {
                    var p = Next(); float gp = ground(p.x, p.y);
                    for (int f = 0; f < 4; f++)
                    {
                        Vector2 q = p + new Vector2(R() - 0.5f, R() - 0.5f) * 0.9f;
                        float hgt = 1.5f + R() * 0.6f;
                        deco.Box(leaf, V(q, gp) - new Vector3(0.02f, 0, 0.02f), V(q, gp + hgt) + new Vector3(0.02f, 0, 0.02f));
                        WorldBuilder.Blob(deco, Mats.Colored(new Color(0.95f, 0.75f, 0.1f), 0.2f), V(q, gp + hgt), new Vector3(0.36f, 0.36f, 0.12f));
                        WorldBuilder.Blob(deco, Mats.Colored(new Color(0.3f, 0.18f, 0.08f), 0.2f), V(q, gp + hgt) + new Vector3(0, 0, -0.02f), new Vector3(0.16f, 0.16f, 0.1f));
                    }
                }
                // a rain barrel by the Laube
                {
                    Vector2 p = hut.c + (Next() - hut.c).normalized * (MaxRadius(hut.poly, hut.c) + 0.5f);
                    float gp = ground(p.x, p.y);
                    WorldBuilder.Prism(solid, Mats.Colored(new Color(0.15f, 0.35f, 0.2f), 0.4f), V(p, gp), 0.32f, 0.95f, 8, 1f);
                }
                // table, two chairs and a parasol
                if (rng.Next(2) == 0)
                {
                    var p = Next(); float gp = ground(p.x, p.y);
                    var white = Mats.Colored(new Color(0.92f, 0.92f, 0.9f), 0.3f);
                    deco.Box(white, V(p, gp + 0.7f) - new Vector3(0.4f, 0, 0.4f), V(p, gp + 0.74f) + new Vector3(0.4f, 0, 0.4f));
                    deco.Box(white, V(p, gp) - new Vector3(0.03f, 0, 0.03f), V(p, gp + 0.7f) + new Vector3(0.03f, 0, 0.03f));
                    foreach (int s in new[] { -1, 1 })
                    {
                        Vector2 ch = p + u * (s * 0.7f);
                        deco.Box(white, V(ch, gp + 0.42f) - new Vector3(0.22f, 0, 0.22f), V(ch, gp + 0.46f) + new Vector3(0.22f, 0, 0.22f));
                        deco.Box(white, V(ch + u * (s * 0.2f), gp + 0.46f) - new Vector3(0.03f, 0, 0.2f), V(ch + u * (s * 0.2f), gp + 0.9f) + new Vector3(0.03f, 0, 0.2f));
                    }
                    deco.Box(Mats.Metal, V(p, gp) - new Vector3(0.02f, 0, 0.02f), V(p, gp + 2.2f) + new Vector3(0.02f, 0, 0.02f));
                    var cloth = Mats.Colored(rng.Next(2) == 0 ? new Color(0.85f, 0.2f, 0.15f) : new Color(0.95f, 0.85f, 0.4f), 0.1f);
                    for (int s = 0; s < 8; s++)
                    {
                        float t0 = s * Mathf.PI / 4, t1 = (s + 1) * Mathf.PI / 4;
                        Vector3 apex = V(p, gp + 2.3f), e0 = V(p + new Vector2(Mathf.Cos(t0), Mathf.Sin(t0)) * 1.1f, gp + 1.85f), e1 = V(p + new Vector2(Mathf.Cos(t1), Mathf.Sin(t1)) * 1.1f, gp + 1.85f);
                        deco.Triangle(cloth, apex, e1, e0, Vector2.zero, Vector2.zero, Vector2.zero);
                        deco.Triangle(cloth, apex, e0, e1, Vector2.zero, Vector2.zero, Vector2.zero);
                    }
                }
                // a garden gnome, of course
                if (rng.Next(3) == 0)
                {
                    var p = Next(); float gp = ground(p.x, p.y);
                    deco.Box(Mats.Colored(new Color(0.2f, 0.35f, 0.7f), 0.4f), V(p, gp) - new Vector3(0.09f, 0, 0.07f), V(p, gp + 0.2f) + new Vector3(0.09f, 0, 0.07f));
                    WorldBuilder.Blob(deco, Mats.Colored(new Color(0.95f, 0.8f, 0.7f), 0.3f), V(p, gp + 0.26f), Vector3.one * 0.12f);
                    WorldBuilder.Blob(deco, Mats.Colored(new Color(0.95f, 0.95f, 0.95f), 0.3f), V(p, gp + 0.2f), new Vector3(0.12f, 0.1f, 0.1f));
                    WorldBuilder.Prism(deco, Mats.Colored(new Color(0.85f, 0.1f, 0.1f), 0.4f), V(p, gp + 0.3f), 0.07f, 0.2f, 6, 0.05f);
                }
            }

            // the gardener stands in the garden nearest the main gate
            int gi = 0; float gd = float.MaxValue;
            for (int h = 0; h < huts.Count; h++) { float d = (huts[h].c - mainGate).sqrMagnitude; if (d < gd && cellsOf.ContainsKey(h)) { gd = d; gi = h; } }
            if (cellsOf.TryGetValue(gi, out var gc) && gc.Count > 0)
            {
                Vector2 spot = gc[0];
                float sd = float.MaxValue;
                foreach (var p in gc) { float d = LaneDistance(p, out _); float hd = MinDistToPoly(p, huts[gi].poly); if (hd > 1.5f && d < sd) { sd = d; spot = p; } }
                LaneDistance(spot, out var ln);
                GardenerSpot = V(spot, ground(spot.x, spot.y));
                Vector2 look = ln - spot;
                GardenerYaw = Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg;
            }

            var host = new GameObject("Kleingartenanlage Alfred Kowalke").transform;
            host.SetParent(parent, false);
            solid.Build("Kleingärten (solid)", host, true);
            deco.Build("Kleingärten (deco)", host, false);
            fenceCol.Build("Kleingärten (fence colliders)", host);
            Debug.Log($"[allotments] {huts.Count} Lauben, {cellsOf.Count} gardens, {lanes.Count} lane segments, {fenceRuns} fence pieces, {signs} gates");
        }

        static readonly List<Vector2> gatesAt = new List<Vector2>();

        static Vector2 Centroid() { Vector2 c = Vector2.zero; foreach (var p in outline) c += p; return c / outline.Count; }

        static float DistToOutline(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Count], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        static float MinDistToPoly(Vector2 p, List<Vector2> poly)
        {
            if (Triangulator.PointInPolygon(p, poly)) return 0f;
            float best = float.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }

        static float MaxRadius(List<Vector2> poly, Vector2 c) { float r = 0; foreach (var p in poly) r = Mathf.Max(r, (p - c).magnitude); return r; }

        static void Shuffle(List<Vector2> l) { for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }

        static Material picketMat;
        static Material PicketMaterial()
        {
            if (picketMat != null) return picketMat;
            // white-ish wooden pickets with pointed tops and two cross rails, alpha cut out
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    int sx = x % 11;
                    float fy = y / 63f;
                    bool slat = sx >= 2 && sx <= 8 && fy < 0.88f - Mathf.Abs(sx - 5f) * 0.03f;
                    bool rail = (fy > 0.2f && fy < 0.28f) || (fy > 0.66f && fy < 0.74f);
                    float shade = 0.85f + 0.1f * ((x * 7 + y * 3) % 5) / 5f;
                    px[y * 64 + x] = slat || rail ? new Color(0.88f * shade, 0.86f * shade, 0.8f * shade, 1f) : new Color(0, 0, 0, 0);
                }
            tex.SetPixels(px); tex.Apply();
            picketMat = Mats.Cutout(Color.white);
            picketMat.mainTexture = tex;
            return picketMat;
        }
    }
}
