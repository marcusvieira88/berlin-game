using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    [Serializable] public class CrossingNode { public float x, z; public string m; public int sig; }
    [Serializable] public class SignalNode { public float x, z; }
    [Serializable] public class GiveWayNode { public float x, z; public string kind, dir; }
    [Serializable] public class KerbNode { public float x, z; public string k; }
    [Serializable] public class CrossingData { public CrossingNode[] crossings; public SignalNode[] signals; public GiveWayNode[] giveways; public KerbNode[] kerbs; }

    /// <summary>
    /// Berlin street junctions:
    /// - the pavements turn the corner on a kerb radius (granite kerb, Mosaikpflaster, slabs), instead of stopping;
    /// - lowered kerbs (Bordsteinabsenkungen, with light ribbed tactile slabs) where people cross: at both ends of each
    ///   corner, at every OSM crossing and lowered-kerb node;
    /// - zebra stripes (Zebrastreifen) and the dashed Fußgängerfurt at marked and signal crossings, stop lines and
    ///   traffic lights with pedestrian heads at the signals, give-way teeth (Haifischzähne) and the red-and-white
    ///   triangle where OSM has a give-way or stop, and a Wartelinie with the sign where a side street meets a main road;
    /// - corner bollards on the main roads, and the white Berlin street-name signs on a pole at the corner.
    /// Crossings, signals and give-ways come from Tools/osm_crossings.py → Resources/World/crossings.json.
    /// </summary>
    public static class Junctions
    {
        public static int Corners { get; private set; }
        public static int LoweredSpots => lowered.Count;
        public static int Zebras { get; private set; }
        public static int Furts { get; private set; }
        public static int Lights { get; private set; }
        public static int GiveWays { get; private set; }
        public static int NameSigns { get; private set; }
        public static readonly List<(Vector3 at, Vector3 outward)> CornerSpots = new List<(Vector3, Vector3)>();
        public static readonly List<(Vector3 at, Vector3 along)> CrossingSpots = new List<(Vector3, Vector3)>();
        public static readonly List<(Vector3 at, Vector3 facing)> LightSpots = new List<(Vector3, Vector3)>();

        class Arm { public RoadData r; public Vector2 d; public bool fwd; public float len, ang; public Vector2 a, b; }
        class Corner
        {
            public Vector2 node, C, O, T1, T2, d1, d2; public float R, W, a0, sweep; public Arm A1, A2; public bool main;
        }
        class Junction { public Vector2 p; public List<Arm> arms = new List<Arm>(); public Corner first; }

        static readonly List<Corner> corners = new List<Corner>();
        static readonly List<Junction> junctions = new List<Junction>();
        static readonly List<Vector2> lowered = new List<Vector2>();
        static CrossingData data;
        static Material greenLamp;
        static WorldBuilder world;
        static float land;

        static bool Street(string hw) => Sidewalks.Gets(hw);
        static int Rank(string hw) =>
            hw.StartsWith("primary") ? 5 : hw.StartsWith("secondary") ? 4 : hw.StartsWith("tertiary") ? 3 :
            hw == "unclassified" ? 2 : hw == "residential" ? 1 : 0;
        static float Width(string hw) => hw.StartsWith("primary") || hw.StartsWith("secondary") ? 3.4f : hw.StartsWith("tertiary") ? 3.0f : 2.5f;
        static Vector2 Perp(Vector2 v) => new Vector2(-v.y, v.x);   // counter-clockwise
        static float G(Vector2 p) => world.GroundAt(p.x, p.y);
        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>Inside the square corner of two kerb lines but outside the rounded kerb: road, not pavement.</summary>
        public static bool InCornerCut(Vector2 p)
        {
            foreach (var c in corners)
            {
                if ((p - c.O).sqrMagnitude <= c.R * c.R || (p - c.O).sqrMagnitude > (c.R + 8f) * (c.R + 8f)) continue;
                if (Triangulator.PointInPolygon(p, new List<Vector2> { c.C, c.T1, c.O, c.T2 })) return true;
            }
            return false;
        }

        /// <summary>A lowered kerb within r of this kerb point.</summary>
        public static bool LoweredAt(Vector2 p, float r)
        {
            foreach (var q in lowered) if ((q - p).sqrMagnitude < r * r) return true;
            return false;
        }

        static void AddLowered(Vector2 p)
        {
            foreach (var q in lowered) if ((q - p).sqrMagnitude < 1.5f * 1.5f) return;
            lowered.Add(p);
        }

        // walk along the polyline from vertex i in direction step until dist metres away
        static Vector2 Along(List<Vector2> pts, int i, int step, float dist, out float len)
        {
            float run = 0f; int j = i;
            len = 0f;
            while (j + step >= 0 && j + step < pts.Count)
            {
                float s = (pts[j + step] - pts[j]).magnitude;
                if (run + s >= dist) { len = dist; return pts[j] + (pts[j + step] - pts[j]) * ((dist - run) / Mathf.Max(s, 1e-4f)); }
                run += s; j += step;
            }
            len = run;
            return pts[j];
        }

        static bool Solve(Vector2 p, Vector2 u, Vector2 q, Vector2 v, out float s, out float t)
        {
            // p + u s = q + v t
            float det = u.x * -v.y - u.y * -v.x;
            s = t = 0f;
            if (Mathf.Abs(det) < 1e-4f) return false;
            Vector2 r = q - p;
            s = (r.x * -v.y - r.y * -v.x) / det;
            t = (u.x * r.y - u.y * r.x) / det;
            return true;
        }

        // the sidewalk tag on the side of the arm that faces the corner (n = arm's left when left=true)
        static string SideTag(Arm a, bool left) => (a.fwd == left) ? a.r.swl : a.r.swr;

        /// <summary>After Sidewalks.Plan, before Sidewalks.Build: find the junctions, their corners and the lowered kerbs.</summary>
        public static void Plan(WorldBuilder w)
        {
            world = w; land = w.Data.terrain.landY;
            corners.Clear(); junctions.Clear(); lowered.Clear();
            var ta = Resources.Load<TextAsset>("World/crossings");
            data = ta != null ? JsonUtility.FromJson<CrossingData>(ta.text) : null;

            var nodes = new Dictionary<Vector2Int, Junction>();
            foreach (var r in w.Data.roads)
            {
                if (r.area == 1 || r.bridge == 1 || r.p == null || r.id == IronBridge.ParkwegId) continue;
                if (!(Street(r.hw) || r.hw == "living_street")) continue;
                var pts = WorldBuilder.Poly(r.p);
                for (int i = 0; i < pts.Count; i++)
                {
                    var k = new Vector2Int(Mathf.RoundToInt(pts[i].x * 2f), Mathf.RoundToInt(pts[i].y * 2f));
                    if (!nodes.TryGetValue(k, out var j)) nodes[k] = j = new Junction { p = pts[i] };
                    for (int step = -1; step <= 1; step += 2)
                    {
                        if (i + step < 0 || i + step >= pts.Count) continue;
                        var far = Along(pts, i, step, 6f, out _);
                        Along(pts, i, step, 40f, out float len);
                        var d = (far - pts[i]).normalized;
                        j.arms.Add(new Arm { r = r, d = d, fwd = step > 0, len = len, ang = Mathf.Atan2(d.y, d.x), a = pts[i], b = pts[i + step] });
                    }
                }
            }
            foreach (var j in nodes.Values)
            {
                if (j.arms.Count < 3) continue;
                var ids = new HashSet<long>(); foreach (var a in j.arms) ids.Add(a.r.id);
                if (ids.Count < 2) continue;
                j.arms.Sort((x, y) => x.ang.CompareTo(y.ang));
                junctions.Add(j);
                for (int i = 0; i < j.arms.Count; i++)
                {
                    Arm A1 = j.arms[i], A2 = j.arms[(i + 1) % j.arms.Count];
                    float th = A2.ang - A1.ang; if (th <= 0f) th += Mathf.PI * 2f;
                    if (th > 150f * Mathf.Deg2Rad || th < 25f * Mathf.Deg2Rad) continue;
                    if (!Street(A1.r.hw) || !Street(A2.r.hw)) continue;
                    if (SideTag(A1, true) == "no" || SideTag(A2, false) == "no") continue;
                    Vector2 n1 = Perp(A1.d), n2 = -Perp(A2.d);
                    float hw1 = A1.r.w * 0.5f, hw2 = A2.r.w * 0.5f;
                    float R = Rank(A1.r.hw) >= 3 && Rank(A2.r.hw) >= 3 ? 6f : 4.5f;
                    if (!Solve(j.p + n1 * (hw1 + R), A1.d, j.p + n2 * (hw2 + R), A2.d, out float s, out float t)) continue;
                    if (s < 0.5f || t < 0.5f || s > Mathf.Min(A1.len, 24f) || t > Mathf.Min(A2.len, 24f)) continue;
                    if (!Solve(j.p + n1 * hw1, A1.d, j.p + n2 * hw2, A2.d, out float s0, out _)) continue;
                    Vector2 O = j.p + n1 * (hw1 + R) + A1.d * s;
                    var c = new Corner
                    {
                        node = j.p, O = O, R = R, C = j.p + n1 * hw1 + A1.d * s0, T1 = O - n1 * R, T2 = O - n2 * R, d1 = A1.d, d2 = A2.d,
                        W = Mathf.Min(Width(A1.r.hw), Width(A2.r.hw)), A1 = A1, A2 = A2, main = Mathf.Max(Rank(A1.r.hw), Rank(A2.r.hw)) >= 3,
                    };
                    c.W = Mathf.Min(c.W, R - 0.8f);
                    // the arc runs from T1 to T2 the short way round, past the square corner C
                    float a1 = Mathf.Atan2(c.T1.y - O.y, c.T1.x - O.x), a2 = Mathf.Atan2(c.T2.y - O.y, c.T2.x - O.x);
                    float sw = Mathf.DeltaAngle(a1 * Mathf.Rad2Deg, a2 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    c.a0 = a1; c.sweep = sw;
                    // room for it: the middle of the kerb and both ends are free ground
                    Vector2 mid = O + new Vector2(Mathf.Cos(a1 + sw * 0.5f), Mathf.Sin(a1 + sw * 0.5f)) * (R - 0.4f);
                    if (!Sidewalks.FreeSpot(mid) || !Sidewalks.FreeSpot(c.T1 + n1 * 0.4f) || !Sidewalks.FreeSpot(c.T2 + n2 * 0.4f)) continue;
                    if (Sidewalks.InHouseAt(O + (mid - O).normalized * (R - c.W))) continue;
                    corners.Add(c);
                    if (j.first == null) j.first = c;
                    AddLowered(c.T1 + A1.d * 0.9f);
                    AddLowered(c.T2 + A2.d * 0.9f);
                }
            }
            if (data == null) return;
            // OSM crossings: lowered kerbs on both sides of the street
            if (data.crossings != null)
                foreach (var cr in data.crossings)
                    if (OnStreet(new Vector2(cr.x, cr.z), 3f, out var cp, out var cd, out var cw, out _))
                    {
                        AddLowered(cp + Perp(cd) * cw * 0.5f);
                        AddLowered(cp - Perp(cd) * cw * 0.5f);
                    }
            if (data.kerbs != null)
                foreach (var kb in data.kerbs)
                {
                    if (kb.k != "lowered" && kb.k != "flush") continue;
                    var p = new Vector2(kb.x, kb.z);
                    if (!OnStreet(p, 9f, out var cp, out var cd, out var cw, out _)) continue;
                    float side = Mathf.Sign(Vector2.Dot(p - cp, Perp(cd)));
                    if (Mathf.Abs((p - cp).magnitude - cw * 0.5f) > 3f) continue;
                    AddLowered(cp + Perp(cd) * side * cw * 0.5f);
                }
        }

        // nearest street segment within reach: closest point, direction, width
        static bool OnStreet(Vector2 p, float reach, out Vector2 cp, out Vector2 dir, out float w, out RoadData road)
        {
            cp = dir = Vector2.zero; w = 0f; road = null;
            float best = reach;
            foreach (var r in world.Data.roads)
            {
                if (r.area == 1 || r.bridge == 1 || r.p == null || !(Street(r.hw) || r.hw == "living_street" || r.hw == "service")) continue;
                var q = r.p;
                for (int i = 0; i + 3 < q.Length; i += 2)
                {
                    Vector2 a = new Vector2(q[i], q[i + 1]), b = new Vector2(q[i + 2], q[i + 3]);
                    if (Mathf.Abs(a.x - p.x) > 80f && Mathf.Abs(b.x - p.x) > 80f) continue;
                    Vector2 ab = b - a; float L2 = ab.sqrMagnitude; if (L2 < 1e-4f) continue;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / L2);
                    var c = a + ab * t; float d = (p - c).magnitude;
                    if (d < best) { best = d; cp = c; dir = ab.normalized; w = r.w; road = r; }
                }
            }
            return road != null;
        }

        // ------------------------------------------------------------------ build
        public static void Build(WorldBuilder w, Transform root)
        {
            Corners = Zebras = Furts = Lights = GiveWays = NameSigns = 0;
            CornerSpots.Clear(); CrossingSpots.Clear(); LightSpots.Clear();
            var parent = new GameObject("Junctions").transform;
            parent.SetParent(root, false);
            var solid = new MeshBuilder();    // corner pavements, poles
            var paint = new MeshBuilder();    // road markings
            var deco = new MeshBuilder();     // sign plates, lamps

            foreach (var c in corners) BuildCorner(solid, deco, c);
            BuildCrossings(paint, solid, deco);
            BuildSignals(paint, solid, deco);
            BuildGiveWays(paint, solid, deco);
            BuildNameSigns(solid, deco, parent);

            solid.Build("Corners and poles", parent, true);
            paint.Build("Road markings", parent, false);
            deco.Build("Signs and lights", parent, false);
            Debug.Log($"[junctions] {junctions.Count} junctions, {Corners} rounded corners, {lowered.Count} lowered kerbs ({Sidewalks.LoweredPieces} pieces), " +
                      $"{Sidewalks.MouthPieces} pavement pieces across driveways, {Zebras} zebras, {Furts} marked crossings, {Lights} traffic lights, {GiveWays} give-way signs, {NameSigns} street-name signs");
        }

        static void BuildCorner(MeshBuilder mb, MeshBuilder deco, Corner c)
        {
            const float KerbW = 0.16f, MosaicW = 0.6f;
            float H = Sidewalks.Height, rl = Sidewalks.RoadLift;
            int N = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(c.sweep) * c.R / 0.6f));
            Vector2 U(int i) { float a = c.a0 + c.sweep * i / N; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
            Vector3 P(Vector2 u, float r, float y) { var q = c.O + u * r; return new Vector3(q.x, G(q) + y, q.y); }
            for (int i = 0; i < N; i++)
            {
                Vector2 u0 = U(i), u1 = U(i + 1);
                Vector2 um = (u0 + u1).normalized;
                Sidewalks.Face(mb, Mats.Kerb, P(u0, c.R, rl - 0.04f), P(u1, c.R, rl - 0.04f), P(u1, c.R, H), P(u0, c.R, H), new Vector3(um.x, 0, um.y));
                Sidewalks.Up(mb, Mats.Kerb, P(u0, c.R, H), P(u1, c.R, H), P(u1, c.R - KerbW, H), P(u0, c.R - KerbW, H), 0.5f);
                Sidewalks.Up(mb, Mats.Mosaic, P(u0, c.R - KerbW, H), P(u1, c.R - KerbW, H), P(u1, c.R - KerbW - MosaicW, H), P(u0, c.R - KerbW - MosaicW, H), 1.1f);
                Sidewalks.Up(mb, Mats.Sidewalk, P(u0, c.R - KerbW - MosaicW, H), P(u1, c.R - KerbW - MosaicW, H), P(u1, c.R - c.W, H), P(u0, c.R - c.W, H), 0.7f);
                Sidewalks.Face(mb, Mats.Kerb, P(u0, c.R - c.W, -0.12f), P(u1, c.R - c.W, -0.12f), P(u1, c.R - c.W, H), P(u0, c.R - c.W, H), new Vector3(-um.x, 0, -um.y));
            }
            // fill the square between the rounded kerb and the inner corner of the two straight pavements
            for (float r = c.R - c.W + 0.3f; r < c.R; r += 0.5f)
                for (int i = 0; i <= N; i++) Sidewalks.CoverAt(c.O + U(i) * r);
            Vector2 mid = U(N / 2);
            CornerSpots.Add((P(mid, c.R - 1f, H), new Vector3(mid.x, 0, mid.y)));
            // Berlin keeps the corners clear with bollards on the main roads
            if (c.main)
            {
                var dark = Mats.Colored(new Color(0.2f, 0.21f, 0.22f), 0.4f);
                var band = Mats.Colored(new Color(0.85f, 0.12f, 0.1f), 0.4f);
                for (int k = 1; k <= 3; k++)
                {
                    var q = c.O + U(N * k / 4) * (c.R - 0.4f);
                    float g = G(q) + H;
                    mb.Box(dark, V(q, g - 0.1f) - new Vector3(0.07f, 0, 0.07f), V(q, g + 0.95f) + new Vector3(0.07f, 0, 0.07f));
                    deco.Box(band, V(q, g + 0.75f) - new Vector3(0.073f, 0, 0.073f), V(q, g + 0.84f) + new Vector3(0.073f, 0, 0.073f));
                }
            }
            Corners++;
        }

        // ------------------------------------------------------------------ markings
        static float RoadY(Vector2 p) => G(p) + Sidewalks.RoadLift + 0.022f;
        static void Mark(MeshBuilder mb, Vector2 a, Vector2 b, float halfW)
        {
            Vector2 d = (b - a).normalized, n = Perp(d) * halfW;
            Sidewalks.Up(mb, Mats.PaintWhite, V(a + n, RoadY(a + n)), V(b + n, RoadY(b + n)), V(b - n, RoadY(b - n)), V(a - n, RoadY(a - n)), 0.5f);
        }

        static void BuildCrossings(MeshBuilder paint, MeshBuilder solid, MeshBuilder deco)
        {
            if (data?.crossings == null) return;
            var done = new List<Vector2>();
            foreach (var cr in data.crossings)
            {
                if (cr.m == "none") continue;
                var p = new Vector2(cr.x, cr.z);
                if (!OnStreet(p, 3f, out var cp, out var d, out var w, out var road) || road.hw == "service") continue;
                if (done.Exists(q => (q - cp).sqrMagnitude < 9f)) continue;
                done.Add(cp);
                Vector2 n = Perp(d); float hw = w * 0.5f;
                if (cr.m == "zebra")
                {
                    // stripes 0.5 m wide and 3 m long, lying along the road, 0.5 m apart, kerb to kerb
                    for (float o = -hw + 0.4f; o <= hw - 0.4f; o += 1f)
                        Mark(paint, cp + n * (o + 0.25f) - d * 1.5f, cp + n * (o + 0.25f) + d * 1.5f, 0.25f);
                    for (int s = -1; s <= 1; s += 2) ZebraSign(solid, deco, cp + n * s * (hw + 0.55f), d * s);
                    Zebras++;
                }
                else
                {
                    // Fußgängerfurt: two dashed lines across the road, 4 m apart
                    for (int s = -1; s <= 1; s += 2)
                        for (float o = -hw + 0.2f; o < hw - 0.3f; o += 0.7f)
                            Mark(paint, cp + d * (s * 2f) + n * o, cp + d * (s * 2f) + n * (o + 0.5f), 0.06f);
                    Furts++;
                }
                if (cr.sig == 1)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        // traffic coming along s*d keeps right (-n*s): stop line before the crossing, light on its right
                        Vector2 dir = d * s, right = -Perp(dir);
                        Mark(paint, cp - dir * 3.5f, cp - dir * 3.5f + right * (hw - 0.2f), 0.15f);
                        TrafficLight(solid, deco, cp - dir * 2.6f + right * (hw + 0.6f), -dir, -right);
                    }
                }
                CrossingSpots.Add((V(cp, RoadY(cp)), new Vector3(n.x, 0, n.y)));
            }
        }

        static void BuildSignals(MeshBuilder paint, MeshBuilder solid, MeshBuilder deco)
        {
            if (data?.signals == null) return;
            var poles = new List<Vector2>();
            foreach (var sg in data.signals)
            {
                var p = new Vector2(sg.x, sg.z);
                if (!OnStreet(p, 3f, out var cp, out var d, out var w, out var road) || road.hw == "service") continue;
                // a junction node: the lights stand back from the middle, by the corners
                bool atJunction = junctions.Exists(j => (j.p - cp).sqrMagnitude < 4f);
                float back = atJunction ? 9f : 3f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 dir = d * s, right = -Perp(dir);
                    Vector2 pole = cp - dir * back + right * (w * 0.5f + 0.6f);
                    if (poles.Exists(q => (q - pole).sqrMagnitude < 16f) || !Sidewalks.FreeSpot(pole)) continue;
                    poles.Add(pole);
                    Mark(paint, cp - dir * (back + 1f), cp - dir * (back + 1f) + right * (w * 0.5f - 0.2f), 0.15f);
                    TrafficLight(solid, deco, pole, -dir, -right);
                }
            }
        }

        static void BuildGiveWays(MeshBuilder paint, MeshBuilder solid, MeshBuilder deco)
        {
            var signs = new List<Vector2>();
            if (data?.giveways != null)
                foreach (var gw in data.giveways)
                {
                    var p = new Vector2(gw.x, gw.z);
                    if (!OnStreet(p, 3f, out var cp, out var d, out var w, out _)) continue;
                    // towards the nearest junction
                    Junction best = null; float bd = 40f;
                    foreach (var j in junctions) { float dd = (j.p - cp).magnitude; if (dd < bd && dd > 1f) { bd = dd; best = j; } }
                    Vector2 dir = best != null ? (Vector2.Dot(best.p - cp, d) >= 0 ? d : -d) : d;
                    Vector2 right = -Perp(dir); float hw = w * 0.5f;
                    // Haifischzähne: white triangles across the lane, pointing at the waiting driver
                    for (float o = 0.2f; o + 0.5f <= hw - 0.1f; o += 0.75f)
                    {
                        Vector2 b0 = cp + right * o, b1 = cp + right * (o + 0.5f), tip = cp + right * (o + 0.25f) - dir * 0.6f;
                        Vector3 A = V(b0, RoadY(b0)), B = V(b1, RoadY(b1)), T = V(tip, RoadY(tip));
                        if (Vector3.Cross(B - A, T - A).y < 0) { var tmp = B; B = T; T = tmp; }
                        paint.Triangle(Mats.PaintWhite, A, B, T, Vector2.zero, Vector2.zero, Vector2.zero);
                    }
                    var sp = cp - dir * 0.5f + right * (hw + 0.55f);
                    if (gw.kind == "stop") StopSign(solid, deco, sp, -dir); else GiveWaySign(solid, deco, sp, -dir);
                    signs.Add(cp);
                }
            // a side street meeting a main road: Wartelinie (broken wide line) and the triangle, unless OSM had one
            foreach (var j in junctions)
            {
                int top = 0; foreach (var a in j.arms) top = Mathf.Max(top, Rank(a.r.hw));
                if (top < 3) continue;
                foreach (var a in j.arms)
                {
                    if (Rank(a.r.hw) >= 3 || !Street(a.r.hw) && a.r.hw != "living_street") continue;
                    float majorHalf = 0f; foreach (var b in j.arms) if (Rank(b.r.hw) >= 3) majorHalf = Mathf.Max(majorHalf, b.r.w * 0.5f);
                    Vector2 at = j.p + a.d * (majorHalf + 1.2f);
                    if (signs.Exists(q => (q - at).sqrMagnitude < 15f * 15f) || a.len < majorHalf + 4f) continue;
                    Vector2 dir = -a.d, right = -Perp(dir); float hw = a.r.w * 0.5f;   // traffic leaving the side street
                    for (float o = 0.15f; o + 0.4f <= hw; o += 0.8f) Mark(paint, at + right * o, at + right * (o + 0.5f), 0.15f);
                    var sp = at + right * (hw + 0.55f) - dir * 0.6f;
                    if (Sidewalks.FreeSpot(sp)) GiveWaySign(solid, deco, sp, -dir);
                    signs.Add(at);
                }
            }
        }

        // ------------------------------------------------------------------ poles and signs
        static Material PoleM => Mats.Colored(new Color(0.62f, 0.64f, 0.65f), 0.45f);
        static void Pole(MeshBuilder mb, Vector2 p, float h)
        {
            float g = G(p) + Sidewalks.Lift(p);
            mb.Box(PoleM, V(p, g - 0.2f) - new Vector3(0.04f, 0, 0.04f), V(p, g + h) + new Vector3(0.04f, 0, 0.04f));
        }
        static float Top(Vector2 p) => G(p) + Sidewalks.Lift(p);

        static void GiveWaySign(MeshBuilder solid, MeshBuilder deco, Vector2 p, Vector2 facing)
        {
            Pole(solid, p, 2.6f);
            float y = Top(p) + 2.2f;
            Vector2 side = Perp(facing);
            Vector2 c = p + facing * 0.06f;
            var red = Mats.Colored(new Color(0.8f, 0.08f, 0.08f), 0.4f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.4f);
            // point-down triangle: red border, white inside (front), grey back
            Tri(deco, red, c, side, y + 0.35f, 0.42f, -0.5f, facing, 0f);
            Tri(deco, white, c, side, y + 0.29f, 0.3f, -0.37f, facing, 0.005f);
            Tri(deco, PoleM, c, side, y + 0.35f, 0.42f, -0.5f, -facing, -0.005f);
            GiveWays++;
        }
        static void StopSign(MeshBuilder solid, MeshBuilder deco, Vector2 p, Vector2 facing)
        {
            Pole(solid, p, 2.6f);
            float y = Top(p) + 2.35f;
            Vector2 side = Perp(facing), c = p + facing * 0.06f;
            var red = Mats.Colored(new Color(0.8f, 0.08f, 0.08f), 0.4f);
            for (int i = 0; i < 8; i++)
            {
                float a0 = (i + 0.5f) * Mathf.PI / 4f, a1 = (i + 1.5f) * Mathf.PI / 4f;
                Vector3 C = V(c, y), A = V(c + side * Mathf.Cos(a0) * 0.32f, y + Mathf.Sin(a0) * 0.32f), B = V(c + side * Mathf.Cos(a1) * 0.32f, y + Mathf.Sin(a1) * 0.32f);
                Face3(deco, red, C, A, B, facing);
                Face3(deco, PoleM, C - V(facing * 0.01f, 0), A - V(facing * 0.01f, 0), B - V(facing * 0.01f, 0), -facing);
            }
            GiveWays++;
        }
        static void ZebraSign(MeshBuilder solid, MeshBuilder deco, Vector2 p, Vector2 facing)
        {
            Pole(solid, p, 2.7f);
            float y = Top(p) + 2.3f;
            Vector2 side = Perp(facing);
            var blue = Mats.Colored(new Color(0.08f, 0.3f, 0.7f), 0.4f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.4f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 f = facing * s, c = p + f * 0.05f;
                Sidewalks.Face(deco, blue, V(c - side * 0.3f, y), V(c + side * 0.3f, y), V(c + side * 0.3f, y + 0.6f), V(c - side * 0.3f, y + 0.6f), new Vector3(f.x, 0, f.y));
                Tri(deco, white, c, side, y + 0.08f, 0.24f, 0.42f, f, 0.005f);
            }
        }
        // an isosceles triangle in the vertical plane: base at y0 with half-width hw, apex at y0+height (height<0: points down)
        static void Tri(MeshBuilder mb, Material m, Vector2 c, Vector2 side, float y0, float hw, float height, Vector2 facing, float push)
        {
            Vector2 cc = c + facing * push;
            Face3(mb, m, V(cc - side * hw, y0), V(cc + side * hw, y0), V(cc, y0 + height), facing);
        }
        static void Face3(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector2 facing)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), new Vector3(facing.x, 0, facing.y)) < 0) { var t = b; b = c; c = t; }
            mb.Triangle(m, a, b, c, Vector2.zero, Vector2.zero, Vector2.zero);
        }

        /// <summary>A Berlin traffic light: grey pole, black head of three lamps facing the traffic, and a pedestrian head across the road.</summary>
        static void TrafficLight(MeshBuilder solid, MeshBuilder deco, Vector2 p, Vector2 facing, Vector2 across)
        {
            if (!Sidewalks.FreeSpot(p)) return;
            Pole(solid, p, 3.3f);
            float g = Top(p);
            var black = Mats.Colored(new Color(0.06f, 0.06f, 0.07f), 0.4f);
            var dim = Mats.Colored(new Color(0.18f, 0.16f, 0.12f), 0.6f);
            var green = greenLamp != null ? greenLamp : (greenLamp = Mats.Emissive(new Color(0.1f, 1f, 0.45f), 2.2f));
            Vector2 side = Perp(facing);
            Vector2 hc = p + facing * 0.14f;
            solid.Box(black, Box3(hc, side, facing, 0.16f, 0.12f, g + 2.3f, g + 3.2f));
            for (int i = 0; i < 3; i++)
            {
                float y = g + 3.03f - i * 0.29f;
                Vector2 lc = hc + facing * 0.125f;
                deco.Box(i == 2 ? green : i == 0 ? Mats.Colored(new Color(0.3f, 0.06f, 0.05f), 0.6f) : dim, Box3(lc, side, facing, 0.1f, 0.015f, y - 0.1f, y + 0.1f));
                deco.Box(black, Box3(lc + facing * 0.06f, side, facing, 0.12f, 0.05f, y + 0.1f, y + 0.13f));   // visor
            }
            // the pedestrian head (Ampelmännchen), facing the people waiting on the far side
            Vector2 pc = p + across * 0.14f;
            Vector2 pside = Perp(across);
            solid.Box(black, Box3(pc, pside, across, 0.13f, 0.1f, g + 1.95f, g + 2.55f));
            deco.Box(Mats.Colored(new Color(0.3f, 0.06f, 0.05f), 0.6f), Box3(pc + across * 0.1f, pside, across, 0.09f, 0.012f, g + 2.28f, g + 2.5f));
            deco.Box(green, Box3(pc + across * 0.1f, pside, across, 0.09f, 0.012f, g + 2.0f, g + 2.22f));
            // the yellow request button box
            solid.Box(Mats.Colored(new Color(0.95f, 0.75f, 0.1f), 0.4f), Box3(p + across * 0.07f, pside, across, 0.07f, 0.05f, g + 0.95f, g + 1.25f));
            Lights++;
            LightSpots.Add((V(p, g), new Vector3(facing.x, 0, facing.y)));
        }
        // an axis-aligned box around a rotated footprint (good enough for these small parts)
        static (Vector3, Vector3) Box3Raw(Vector2 c, Vector2 side, Vector2 fwd, float hs, float hf, float y0, float y1)
        {
            Vector2 e = new Vector2(Mathf.Abs(side.x) * hs + Mathf.Abs(fwd.x) * hf, Mathf.Abs(side.y) * hs + Mathf.Abs(fwd.y) * hf);
            return (new Vector3(c.x - e.x, y0, c.y - e.y), new Vector3(c.x + e.x, y1, c.y + e.y));
        }
        static Bounds Box3(Vector2 c, Vector2 side, Vector2 fwd, float hs, float hf, float y0, float y1)
        {
            var (lo, hi) = Box3Raw(c, side, fwd, hs, hf, y0, y1);
            var b = new Bounds(); b.SetMinMax(lo, hi); return b;
        }
        static void Box(this MeshBuilder mb, Material m, Bounds b) => mb.Box(m, b.min, b.max);

        // ------------------------------------------------------------------ street-name signs
        static void BuildNameSigns(MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            var textMat = Resources.Load<Material>("Materials/Text");
            Material shared = null;
            var white = Mats.Colored(new Color(0.96f, 0.96f, 0.94f), 0.35f);
            var black = Mats.Colored(new Color(0.08f, 0.08f, 0.09f), 0.3f);
            var signs = new GameObject("Street-name signs").transform;
            signs.SetParent(parent, false);
            foreach (var j in junctions)
            {
                var c = j.first;
                if (c == null) continue;
                string n1 = c.A1.r.name, n2 = c.A2.r.name;
                if (string.IsNullOrEmpty(n1) || string.IsNullOrEmpty(n2) || n1 == n2) continue;
                float mida = c.a0 + c.sweep * 0.5f;
                Vector2 um = new Vector2(Mathf.Cos(mida), Mathf.Sin(mida));
                Vector2 p = c.O + um * (c.R - 0.55f);
                Pole(solid, p, 3.15f);
                float g = Top(p);
                var go = new GameObject($"Street sign {n1} / {n2}");
                go.transform.SetParent(signs, false);
                Plate(deco, go.transform, ref shared, textMat, white, black, p, c.d1, g + 2.62f, n1);
                Plate(deco, go.transform, ref shared, textMat, white, black, p, c.d2, g + 2.9f, n2);
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.012f, go.GetComponentsInChildren<Renderer>()) });
                NameSigns++;
            }
        }

        static void Plate(MeshBuilder deco, Transform parent, ref Material shared, Material textMat, Material white, Material black,
                          Vector2 pole, Vector2 along, float y, string name)
        {
            float cs = Mathf.Min(0.017f, 1.3f / (name.Length * 3.2f));
            float half = name.Length * cs * 1.6f + 0.12f;
            Vector2 c = pole + along * (half + 0.05f);
            Vector2 n = Perp(along);
            // black rim, white face on both sides
            deco.Wall(black, c - along * half, c + along * half, y - 0.125f, y + 0.125f, 0.03f);
            deco.Wall(white, c - along * (half - 0.02f), c + along * (half - 0.02f), y - 0.105f, y + 0.105f, 0.036f);
            for (int s = -1; s <= 1; s += 2)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.position = V(c + n * s * 0.021f, y);
                go.transform.rotation = Quaternion.LookRotation(-new Vector3(n.x * s, 0, n.y * s));
                var tm = go.AddComponent<TextMesh>();
                tm.text = name; tm.characterSize = cs; tm.fontSize = 64;
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                tm.color = new Color(0.05f, 0.05f, 0.06f); tm.fontStyle = FontStyle.Bold;
                if (textMat != null)
                {
                    if (shared == null) shared = new Material(textMat) { mainTexture = tm.font.material.mainTexture };
                    go.GetComponent<MeshRenderer>().sharedMaterial = shared;
                }
            }
        }
    }
}
