using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Berlin pavements along every street, as Street View shows them on Stralau: a granite kerb about 11 cm above
    /// the asphalt, a strip of small grey Mosaikpflaster setts along it, then the grey concrete slabs (Gehwegplatten)
    /// up to the front gardens and house walls. Where the street has a cycle track on the pavement (OSM
    /// cycleway:left/right=track) a strip of red pavers runs between the setts and the slabs. Where OpenStreetMap maps
    /// the pavement or the cycle track as its own way beside the street, that way is raised to pavement height (red
    /// for a cycle track) and the gap to the kerb is paved. Pavements stop at junctions, at buildings, at the water,
    /// on sides tagged sidewalk=no and on the property of 13-15 (which has its own forecourt).
    /// </summary>
    public static class Sidewalks
    {
        public const float Height = 0.14f;          // top of the pavement above the ground
        public const float RoadLift = 0.03f;         // the asphalt (WorldBuilder.BuildRoads)
        const float KerbW = 0.16f, MosaicW = 0.6f, SafetyW = 0.5f, Step = 2f, Cell = 24f, Reach = 7f;

        static readonly HashSet<Vector2Int> covered = new HashSet<Vector2Int>();   // 1 m cells under a pavement
        static readonly HashSet<(long, int)> owned = new HashSet<(long, int)>();   // OSM foot segments drawn here, raised
        public static int Pieces { get; private set; }
        public static float Metres { get; private set; }
        public static float BikeMetres { get; private set; }
        public static int RaisedWays { get; private set; }

        /// <summary>Extra height of the pavement at p (0 off it): for people placed on the ground by code.</summary>
        public static float Lift(Vector2 p) => On(p) ? Height : 0f;
        public const float LowY = RoadLift + 0.03f;  // a lowered kerb (Bordsteinabsenkung): 3 cm above the asphalt
        public static int LoweredPieces { get; private set; }
        public static int MouthPieces { get; private set; }
        internal static void CoverAt(Vector2 q) => covered.Add(new Vector2Int(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y)));
        public static bool On(Vector2 p) => covered.Contains(new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y)));
        /// <summary>This segment of an OSM footway or cycleway is a pavement beside a street: Sidewalks draws it, raised.</summary>
        public static bool Owns(long id, int seg) => owned.Contains((id, seg));

        public static bool Gets(string hw) => hw == "residential" || hw == "tertiary" || hw == "secondary" || hw == "primary" ||
                                              hw == "unclassified" || hw == "tertiary_link" || hw == "secondary_link" || hw == "primary_link";
        static bool Drivable(string hw) => Gets(hw) || hw == "living_street" || hw == "service" || hw == "motorway" || hw == "trunk";
        static bool Foot(RoadData r) => r.hw == "footway" || r.hw == "cycleway" || r.hw == "pedestrian" ||
                                        (r.hw == "path" && (r.surf == "paving_stones" || r.surf == "asphalt" || r.surf == "concrete" || r.surf == "sett"));
        static float Width(string hw) => hw.StartsWith("primary") || hw.StartsWith("secondary") ? 3.4f : hw.StartsWith("tertiary") ? 3.0f : 2.5f;

        struct Seg { public Vector2 a, b; public float w; public long id; public int i; public string hw; public bool bridge, foot; }

        static readonly Dictionary<Vector2Int, List<Seg>> segs = new Dictionary<Vector2Int, List<Seg>>();
        static readonly Dictionary<Vector2Int, List<(List<Vector2> poly, Rect box)>> houses = new Dictionary<Vector2Int, List<(List<Vector2>, Rect)>>();
        static WorldBuilder world;
        static float land;

        static Vector2Int Key(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));

        static float SegDist(Vector2 p, Seg s, out Vector2 dir, out Vector2 closest)
        {
            Vector2 d = s.b - s.a; float L = d.magnitude;
            dir = L > 1e-4f ? d / L : Vector2.right;
            float t = L > 1e-4f ? Mathf.Clamp(Vector2.Dot(p - s.a, dir), 0f, L) : 0f;
            closest = s.a + dir * t;
            return (p - closest).magnitude;
        }

        /// <summary>Before the streets are drawn: index roads and buildings, and claim the OSM pavements and cycle tracks beside streets.</summary>
        public static void Plan(WorldBuilder w)
        {
            world = w; land = w.Data.terrain.landY;
            segs.Clear(); houses.Clear(); owned.Clear(); covered.Clear(); SkippedOnRoad = 0;
            var data = w.Data;
            foreach (var r in data.roads)
            {
                if (r.area == 1 || r.p == null) continue;
                var pts = WorldBuilder.Poly(r.p);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var s = new Seg { a = pts[i], b = pts[i + 1], w = r.w, id = r.id, i = i, hw = r.hw, bridge = r.bridge == 1, foot = Foot(r) };
                    Vector2 lo = Vector2.Min(s.a, s.b) - Vector2.one * 9f, hi = Vector2.Max(s.a, s.b) + Vector2.one * 9f;
                    for (int x = Mathf.FloorToInt(lo.x / Cell); x <= Mathf.FloorToInt(hi.x / Cell); x++)
                        for (int z = Mathf.FloorToInt(lo.y / Cell); z <= Mathf.FloorToInt(hi.y / Cell); z++)
                        {
                            var k = new Vector2Int(x, z);
                            if (!segs.TryGetValue(k, out var l)) segs[k] = l = new List<Seg>();
                            l.Add(s);
                        }
                }
            }
            foreach (var b in data.buildings)
            {
                var poly = WorldBuilder.Poly(b.p);
                if (poly.Count < 3) continue;
                Vector2 lo = poly[0], hi = poly[0];
                foreach (var p in poly) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
                var box = Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
                for (int x = Mathf.FloorToInt(lo.x / Cell); x <= Mathf.FloorToInt(hi.x / Cell); x++)
                    for (int z = Mathf.FloorToInt(lo.y / Cell); z <= Mathf.FloorToInt(hi.y / Cell); z++)
                    {
                        var k = new Vector2Int(x, z);
                        if (!houses.TryGetValue(k, out var l)) houses[k] = l = new List<(List<Vector2>, Rect)>();
                        l.Add((poly, box));
                    }
            }
            // OSM pavements and cycle tracks that run alongside a street (not crossings, not park paths)
            foreach (var r in data.roads)
            {
                if (r.area == 1 || r.bridge == 1 || r.p == null || !Foot(r) || r.fw == "crossing") continue;
                var pts = WorldBuilder.Poly(r.p);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    float L = (b - a).magnitude;
                    if (L < 0.5f) continue;
                    Vector2 dir = (b - a) / L, mid = (a + b) * 0.5f;
                    if (Beside(mid, dir, r.w) && Beside(Vector2.Lerp(a, b, 0.15f), dir, r.w) && Beside(Vector2.Lerp(a, b, 0.85f), dir, r.w))
                        owned.Add((r.id, i));
                }
            }
        }

        // a street runs parallel within reach of this point (its kerb at most Reach away from the strip's near edge)
        static bool Beside(Vector2 p, Vector2 dir, float w)
        {
            if (!segs.TryGetValue(Key(p), out var l)) return false;
            foreach (var s in l)
            {
                if (!Gets(s.hw) || s.bridge) continue;
                float d = SegDist(p, s, out var sd, out _);
                if (d - w * 0.5f - s.w * 0.5f < Reach && d > s.w * 0.5f && Mathf.Abs(Vector2.Dot(sd, dir)) > 0.85f) return true;
            }
            return false;
        }

        static bool InHouse(Vector2 p)
        {
            if (!houses.TryGetValue(Key(p), out var l)) return false;
            foreach (var (poly, box) in l)
                if (box.Contains(p) && Triangulator.PointInPolygon(p, poly)) return true;
            return false;
        }

        // the spot can be pavement: not in a house, not in the water, not on another carriageway or bridge
        static bool Free(Vector2 p, long own) => Block(p, own, Vector2.zero) == 0;

        /// <summary>0: free for pavement. 1: blocked. 2: only the mouth of a driveway or living street crosses here (pass
        /// dir, the street's direction): the pavement runs on across it, lowered (Gehwegüberfahrt).</summary>
        static int Block(Vector2 p, long own, Vector2 dir)
        {
            var w3 = new Vector3(p.x, 0, p.y);
            if (Site.InSlab(w3) || Site.HouseAt(w3, 1f) >= 0 || Site.InRampOpening(w3)) return 1;
            if (world.GroundAt(p.x, p.y) < land - 0.4f) return 1;
            if (InHouse(p) || Junctions.InCornerCut(p)) return 1;
            int res = 0;
            if (segs.TryGetValue(Key(p), out var l))
                foreach (var s in l)
                {
                    if (s.id == own || !(Drivable(s.hw) || s.bridge)) continue;
                    if (SegDist(p, s, out var sd, out _) >= s.w * 0.5f + 0.25f) continue;
                    if (dir != Vector2.zero && !s.bridge && (s.hw == "service" || s.hw == "living_street") && Mathf.Abs(Vector2.Dot(sd, dir)) < 0.6f) res = 2;
                    else return 1;
                }
            return res;
        }
        // inside a drivable carriageway (other than the way itself) by more than the margin
        static bool OnRoadway(Vector2 p, long own, float margin)
        {
            if (!segs.TryGetValue(Key(p), out var l)) return false;
            foreach (var s in l)
            {
                if (s.id == own || s.foot || !Drivable(s.hw)) continue;
                if (SegDist(p, s, out _, out _) < s.w * 0.5f - margin) return true;
            }
            return false;
        }
        public static int SkippedOnRoad;
        internal static bool FreeSpot(Vector2 p) => Free(p, long.MinValue);
        internal static bool InHouseAt(Vector2 p) => InHouse(p);

        // the nearest claimed OSM strip on this side of the street: distance of its near edge from the centre line
        static bool MappedEdge(Vector2 c, Vector2 nn, Vector2 dir, float half, out float edge, out bool bike, out float outer)
        {
            edge = float.MaxValue; bike = false; outer = 0f;
            if (!segs.TryGetValue(Key(c), out var l)) return false;
            foreach (var s in l)
            {
                if (!s.foot || !owned.Contains((s.id, s.i))) continue;
                float d = SegDist(c, s, out var sd, out var cl);
                if (Vector2.Dot(cl - c, nn) <= 0f || Mathf.Abs(Vector2.Dot(sd, dir)) < 0.85f) continue;
                // measured across the street, not along it
                float across = Vector2.Dot(cl - c, nn);
                if (Mathf.Abs(Vector2.Dot(cl - c, dir)) > 1.5f) continue;
                float e = across - s.w * 0.5f;
                if (e < half - 0.3f || e > half + Reach) continue;
                if (e < edge) { edge = e; bike = s.hw == "cycleway"; outer = across + s.w * 0.5f; }
            }
            return edge < float.MaxValue;
        }

        public static void Build(WorldBuilder w, Transform root)
        {
            Pieces = 0; Metres = 0f; BikeMetres = 0f; RaisedWays = 0; LoweredPieces = 0; MouthPieces = 0;
            var data = w.Data;
            var chunks = new Dictionary<Vector2Int, MeshBuilder>();
            MeshBuilder Chunk(Vector2 p)
            {
                var k = new Vector2Int(Mathf.FloorToInt(p.x / 250f), Mathf.FloorToInt(p.y / 250f));
                if (!chunks.TryGetValue(k, out var mb)) chunks[k] = mb = new MeshBuilder();
                return mb;
            }
            float G(Vector2 p) => world.GroundAt(p.x, p.y);
            void Cover(Vector2 a, Vector2 dir, Vector2 nn, float t0, float t1, float o0, float o1)
            {
                for (float u = 0.25f; u < t1 - t0; u += 0.6f)
                    for (float v = o0 + 0.2f; v < o1; v += 0.6f)
                    {
                        var q = a + dir * (t0 + u) + nn * v;
                        covered.Add(new Vector2Int(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y)));
                    }
            }

            // ---- 1. pavements generated along the kerbs
            foreach (var r in data.roads)
            {
                if (r.area == 1 || r.bridge == 1 || r.p == null || !Gets(r.hw)) continue;
                if (r.id == IronBridge.ParkwegId) continue;
                var pts = WorldBuilder.Poly(r.p);
                float W = Width(r.hw), half = r.w * 0.5f;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    float L = (b - a).magnitude;
                    if (L < 0.3f) continue;
                    Vector2 dir = (b - a) / L, left = new Vector2(-dir.y, dir.x);
                    int n = Mathf.Max(1, Mathf.CeilToInt(L / Step));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        string sw = side > 0 ? r.swl : r.swr, cw = side > 0 ? r.cwl : r.cwr;
                        if (sw == "no") continue;
                        bool track = cw == "track";
                        float cwW = side > 0 ? r.cwlw : r.cwrw; if (cwW < 0.9f) cwW = 1.6f;
                        Vector2 nn = left * side;
                        // 0 none, 1 pavement, 2 lowered kerb, 3 across a driveway mouth
                        var mode = new int[n];
                        for (int k = 0; k < n; k++)
                        {
                            Vector2 c = a + dir * (L * (k + 0.5f) / n);
                            int bl = Block(c + nn * (half + KerbW + 0.2f), r.id, dir);
                            if (bl == 1) continue;
                            if (bl == 2) { mode[k] = InHouse(c + nn * (half + W)) ? 0 : 3; continue; }
                            mode[k] = Junctions.LoweredAt(c + nn * (half + 0.1f), (L / n) * 0.55f) ? 2 : 1;
                        }
                        for (int k = 0; k < n; k++)
                        {
                            float t0 = L * k / n, t1 = L * (k + 1) / n;
                            Vector2 c = a + dir * (t0 + t1) * 0.5f;
                            if (mode[k] == 0) continue;
                            if (mode[k] == 3)
                            {
                                // the pavement carries on across the driveway at kerb-stone height, so cars roll over it
                                Vector2 q0 = a + dir * t0, q1 = a + dir * t1;
                                var mm = Chunk(c);
                                Face(mm, Mats.Kerb, At(q0, nn, half, 0f, RoadLift - 0.04f, G), At(q1, nn, half, 0f, RoadLift - 0.04f, G),
                                     At(q1, nn, half, 0f, LowY, G), At(q0, nn, half, 0f, LowY, G), new Vector3(-nn.x, 0, -nn.y));
                                StripH(mm, Mats.Kerb, q0, q1, nn, half, 0f, KerbW, LowY, LowY, 0.5f, G);
                                StripH(mm, Mats.Mosaic, q0, q1, nn, half, KerbW, W, LowY, LowY + 0.02f, 1.1f, G);
                                MouthPieces++; Pieces++; Metres += t1 - t0;
                                continue;
                            }
                            float wNeed = track ? KerbW + SafetyW + cwW + 0.3f + 1.6f : W;
                            float wTo;   // how far out the paving goes from the kerb
                            bool mapped = MappedEdge(c, nn, dir, half, out float edge, out bool mappedBike, out float mappedOuter);
                            if (mapped) wTo = Mathf.Max(KerbW + 0.3f, edge - half + 0.02f);
                            else
                            {
                                wTo = KerbW + MosaicW;
                                while (wTo + 0.5f <= wNeed + 0.01f && Free(c + nn * (half + wTo + 0.4f), r.id)) wTo += 0.5f;
                                if (wTo < KerbW + MosaicW + 0.4f) wTo = KerbW + MosaicW + 0.4f;
                            }
                            float e0 = k == 0 ? 0f : 0.03f, e1 = k == n - 1 ? 0f : 0.03f;
                            Vector2 p0 = a + dir * (t0 - e0), p1 = a + dir * (t1 + e1);
                            var mb = Chunk(c);
                            // open ends (a junction, a driveway, a house corner): close the step with a kerb face
                            float hEnd = Height;
                            if (k == 0 ? false : mode[k - 1] != 1 && mode[k - 1] != 2) EndCap(mb, p0, nn, half, wTo, dir, G);
                            if (k == n - 1 ? false : mode[k + 1] != 1 && mode[k + 1] != 2) EndCap(mb, p1, nn, half, wTo, -dir, G);
                            if (mode[k] == 2)
                            {
                                // Bordsteinabsenkung: the kerb drops to 3 cm, white ribbed tactile slabs ramp up to the pavement
                                const float rampW = 1.1f;
                                Face(mb, Mats.Kerb, At(p0, nn, half, 0f, RoadLift - 0.04f, G), At(p1, nn, half, 0f, RoadLift - 0.04f, G),
                                     At(p1, nn, half, 0f, LowY, G), At(p0, nn, half, 0f, LowY, G), new Vector3(-nn.x, 0, -nn.y));
                                StripH(mb, Mats.Kerb, p0, p1, nn, half, 0f, KerbW, LowY, LowY, 0.5f, G);
                                StripH(mb, Mats.Tactile, p0, p1, nn, half, KerbW, rampW, LowY, hEnd, 1.6f, G);
                                Cheek(mb, p0, nn, half, rampW, dir, G);
                                Cheek(mb, p1, nn, half, rampW, -dir, G);
                                if (track && !(mapped && mappedBike) && wTo >= KerbW + SafetyW + cwW + 0.3f)
                                {
                                    float r0 = Mathf.Max(KerbW + SafetyW, rampW), r1 = KerbW + SafetyW + cwW;
                                    Strip(mb, Mats.BikeRed, p0, p1, nn, half, r0, r1, 0.9f, G);
                                    Strip(mb, Mats.Mosaic, p0, p1, nn, half, r1, Mathf.Min(r1 + 0.3f, wTo), 1.1f, G);
                                    Strip(mb, Mats.Sidewalk, p0, p1, nn, half, r1 + 0.3f, wTo, 0.7f, G);
                                    BikeMetres += t1 - t0;
                                }
                                else Strip(mb, Mats.Sidewalk, p0, p1, nn, half, rampW, wTo, 0.7f, G);
                                LoweredPieces++;
                            }
                            else Kerb(mb, p0, p1, nn, half, G);
                            if (mode[k] == 2) { /* drawn above */ }
                            else if (track && !(mapped && mappedBike) && wTo >= KerbW + SafetyW + cwW + 0.3f)
                            {
                                float r0 = KerbW + SafetyW, r1 = r0 + cwW;
                                Strip(mb, Mats.Kerb, p0, p1, nn, half, 0f, KerbW, 0.5f, G);
                                Strip(mb, Mats.Mosaic, p0, p1, nn, half, KerbW, r0, 1.1f, G);
                                Strip(mb, Mats.BikeRed, p0, p1, nn, half, r0, r1, 0.9f, G);
                                Strip(mb, Mats.Mosaic, p0, p1, nn, half, r1, Mathf.Min(r1 + 0.3f, wTo), 1.1f, G);
                                Strip(mb, Mats.Sidewalk, p0, p1, nn, half, r1 + 0.3f, wTo, 0.7f, G);
                                BikeMetres += t1 - t0;
                            }
                            else
                            {
                                Strip(mb, Mats.Kerb, p0, p1, nn, half, 0f, KerbW, 0.5f, G);
                                Strip(mb, Mats.Mosaic, p0, p1, nn, half, KerbW, Mathf.Min(KerbW + MosaicW, wTo), 1.1f, G);
                                if (wTo > KerbW + MosaicW) Strip(mb, Mats.Sidewalk, p0, p1, nn, half, KerbW + MosaicW, wTo, 0.7f, G);
                            }
                            if (!mapped) BackEdge(mb, p0, p1, nn, half, wTo, G);
                            Cover(a, dir, nn, t0, t1, half, half + wTo);
                            // only a cycle track is mapped on its own: give the walkers their slabs behind it
                            if (mapped && mappedBike && Free(c + nn * (mappedOuter + 1.0f), r.id) && !MappedEdge(c, nn, dir, mappedOuter - 0.1f, out _, out _, out _))
                            {
                                float o0 = mappedOuter - half - 0.02f, o1 = o0 + 2.0f;
                                while (o1 > o0 + 0.8f && !Free(c + nn * (half + o1 - 0.2f), r.id)) o1 -= 0.4f;
                                if (o1 > o0 + 0.8f)
                                {
                                    Strip(mb, Mats.Sidewalk, p0, p1, nn, half, o0, o1, 0.7f, G);
                                    BackEdge(mb, p0, p1, nn, half, o1, G);
                                    Cover(a, dir, nn, t0, t1, half + o0, half + o1);
                                }
                            }
                            Pieces++; Metres += t1 - t0;
                        }
                    }
                }
            }

            // ---- 2. the OSM pavements and cycle tracks beside streets, raised to pavement height
            foreach (var r in data.roads)
            {
                if (r.area == 1 || r.p == null || !Foot(r)) continue;
                var pts = WorldBuilder.Poly(r.p);
                bool any = false;
                var m = r.hw == "cycleway" ? Mats.BikeRed : r.surf == "sett" || r.surf == "cobblestone" ? Mats.Mosaic : Mats.Sidewalk;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    if (!owned.Contains((r.id, i))) continue;
                    any = true;
                    Vector2 a = pts[i], b = pts[i + 1];
                    float L = (b - a).magnitude;
                    Vector2 dir = (b - a) / L, left = new Vector2(-dir.y, dir.x);
                    // extend a little so consecutive segments overlap at bends
                    float ext = Mathf.Min(r.w * 0.5f, 1f);
                    int n = Mathf.Max(1, Mathf.CeilToInt((L + 2 * ext) / Step));
                    for (int k = 0; k < n; k++)
                    {
                        float t0 = -ext + (L + 2 * ext) * k / n, t1 = -ext + (L + 2 * ext) * (k + 1) / n;
                        Vector2 p0 = a + dir * t0, p1 = a + dir * t1, c = (p0 + p1) * 0.5f;
                        if (G(c) < land - 0.4f) continue;
                        // never raised where it runs over a carriageway (a cycle track crossing a side street, a lane mapped too close)
                        if (OnRoadway(c, r.id, 0.2f)) { SkippedOnRoad++; if (SkippedOnRoad <= 6) Debug.Log($"[sidewalks] {r.hw} {r.id} piece at ({c.x:0.0}, {c.y:0.0}) runs over a carriageway: not raised"); continue; }
                        var mb = Chunk(c);
                        Strip(mb, m, p0, p1, left, -r.w * 0.5f, 0f, r.w, r.hw == "cycleway" ? 0.9f : 0.7f, G, 0.004f);
                        BackEdge(mb, p0, p1, left, -r.w * 0.5f, r.w, G);
                        BackEdge(mb, p0, p1, -left, -r.w * 0.5f, r.w, G);
                        Cover(p0, dir, left, 0f, t1 - t0, -r.w * 0.5f, r.w * 0.5f);
                        if (r.hw == "cycleway") BikeMetres += t1 - t0;
                    }
                }
                if (any) RaisedWays++;
            }

            var parent = new GameObject("Pavements").transform;
            parent.SetParent(root, false);
            foreach (var kv in chunks) kv.Value.Build($"Pavements {kv.Key.x},{kv.Key.y}", parent, true);
            Debug.Log($"[sidewalks] {Pieces} pieces, {Metres / 1000f:F1} km of street sides, {RaisedWays} OSM pavements raised, {BikeMetres / 1000f:F1} km of cycle track, {SkippedOnRoad} raised pieces left out over a carriageway");
        }

        internal static Vector3 At(Vector2 basePt, Vector2 nn, float half, float off, float lift, System.Func<Vector2, float> G)
        {
            var q = basePt + nn * (half + off);
            return new Vector3(q.x, G(q) + lift, q.y);
        }

        /// <summary>A strip whose height runs from h0 at offset o0 to h1 at o1 (the ramp of a lowered kerb).</summary>
        static void StripH(MeshBuilder mb, Material m, Vector2 p0, Vector2 p1, Vector2 nn, float half, float o0, float o1, float h0, float h1, float uv,
                           System.Func<Vector2, float> G)
        {
            if (o1 - o0 < 0.02f) return;
            Up(mb, m, At(p0, nn, half, o0, h0, G), At(p1, nn, half, o0, h0, G), At(p1, nn, half, o1, h1, G), At(p0, nn, half, o1, h1, G), uv);
        }

        // the end of a pavement piece: a kerb face across its whole width, facing along `facing`
        static void EndCap(MeshBuilder mb, Vector2 p, Vector2 nn, float half, float wTo, Vector2 facing, System.Func<Vector2, float> G) =>
            Face(mb, Mats.Kerb, At(p, nn, half, 0f, -0.12f, G), At(p, nn, half, wTo, -0.12f, G), At(p, nn, half, wTo, Height, G),
                 At(p, nn, half, 0f, Height, G), new Vector3(-facing.x, 0, -facing.y));

        // the triangle at the side of a lowered kerb, between the ramp and the full-height pavement beside it
        static void Cheek(MeshBuilder mb, Vector2 p, Vector2 nn, float half, float rampW, Vector2 into, System.Func<Vector2, float> G)
        {
            Vector3 a = At(p, nn, half, 0f, LowY, G), b = At(p, nn, half, 0f, Height, G), c = At(p, nn, half, rampW, Height, G);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), new Vector3(into.x, 0, into.y)) < 0) { var t = b; b = c; c = t; }
            mb.Triangle(Mats.Kerb, a, b, c, Vector2.zero, new Vector2(0, 0.1f), new Vector2(0.5f, 0.1f));
        }

        static void Strip(MeshBuilder mb, Material m, Vector2 p0, Vector2 p1, Vector2 nn, float half, float o0, float o1, float uv,
                          System.Func<Vector2, float> G, float extra = 0f)
        {
            if (o1 - o0 < 0.02f) return;
            float h = Height + extra;
            Up(mb, m, At(p0, nn, half, o0, h, G), At(p1, nn, half, o0, h, G), At(p1, nn, half, o1, h, G), At(p0, nn, half, o1, h, G), uv);
        }

        // kerb face towards the road, from just under the asphalt up to the top
        static void Kerb(MeshBuilder mb, Vector2 p0, Vector2 p1, Vector2 nn, float half, System.Func<Vector2, float> G) =>
            Face(mb, Mats.Kerb, At(p0, nn, half, 0f, RoadLift - 0.04f, G), At(p1, nn, half, 0f, RoadLift - 0.04f, G),
                 At(p1, nn, half, 0f, Height, G), At(p0, nn, half, 0f, Height, G), new Vector3(-nn.x, 0, -nn.y));

        // the outer edge, down into the ground (seen where a front garden or verge lies lower)
        static void BackEdge(MeshBuilder mb, Vector2 p0, Vector2 p1, Vector2 nn, float half, float o, System.Func<Vector2, float> G) =>
            Face(mb, Mats.Kerb, At(p0, nn, half, o, -0.12f, G), At(p1, nn, half, o, -0.12f, G), At(p1, nn, half, o, Height, G),
                 At(p0, nn, half, o, Height, G), new Vector3(nn.x, 0, nn.y));

        /// <summary>Upward quad with world-planar UVs (the slab grid runs on across pieces).</summary>
        internal static void Up(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float s)
        {
            if (Vector3.Cross(b - a, c - a).y < 0) { var t = b; b = d; d = t; }
            mb.Quad(m, a, b, c, d, new Vector2(a.x, a.z) * s, new Vector2(b.x, b.z) * s, new Vector2(c.x, c.z) * s, new Vector2(d.x, d.z) * s);
        }

        internal static void Face(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 want)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), want) < 0) { var t = b; b = d; d = t; }
            mb.Quad(m, a, b, c, d, 0.5f);
        }
    }
}
