using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    [Serializable] public class EntranceDoor { public float x, z; public string kind, no; public int steps, survey; }
    [Serializable] public class EntranceGarage { public float x, z, mh; public string kind; }
    [Serializable] public class EntranceGate { public float x, z, w; public string kind; }
    [Serializable] public class EntranceBarrier { public string kind, ft, mat; public float h; public float[] p; public int survey; }
    [Serializable] public class EntranceRamp { public string tun, svc; public int layer; public float[] p; }
    [Serializable] public class EntranceBlock { public long id; public string kind; public float[] p; }
    // the street-frontage survey, building by building (Resources/World/frontage.json): facade A→B, outward n
    [Serializable] public class FrontDoor { public float t; public string kind; public int steps, ramp; }
    [Serializable] public class FrontFeature { public string kind, at; public float h, t0, t1; }
    [Serializable] public class FrontGarage { public string type; public float t; }
    [Serializable] public class FrontEntry { public long id; public float[] a, b, n; public string gf; public int bollards; public FrontDoor[] doors; public FrontFeature[] front; public FrontGarage[] garage; }
    [Serializable] public class FrontageData { public FrontEntry[] b; }
    [Serializable] public class EntranceData
    {
        public EntranceDoor[] doors; public EntranceGarage[] garages; public float[] bollards; public EntranceGate[] gates;
        public EntranceBarrier[] barriers; public EntranceRamp[] ramps; public EntranceBlock[] garageBlocks;
    }

    /// <summary>
    /// What stands where the buildings meet the street, at the places OpenStreetMap records them
    /// (Tools/osm_entrances.py → Resources/World/entrances.json):
    /// - front doors at the real entrance nodes (glazed door, canopy, step, lamp, house number), garage doors and
    ///   steel service doors, instead of the doors Facades guesses;
    /// - the ramps down to the underground garages (Tiefgaragen) at every parking entrance: a concrete trough cut into
    ///   the ground with parapets and railings, a roller door at the bottom;
    /// - fences (anthracite bar-mat panels, railings, wire mesh, wooden fences), walls, retaining walls, hedges and
    ///   guard rails along their OSM lines, with open gates where OSM has a gate, all solid;
    /// - bollards, and roller doors on the garage blocks; carports as roofs on posts.
    /// The 13-15 property, the allotments, the Sportplatz and the gardens on the Spree path have their own fences.
    /// </summary>
    public static class Entrances
    {
        public static int Doors { get; private set; }
        public static int Ramps { get; private set; }
        public static int FencePieces { get; private set; }
        public static float FenceMetres { get; private set; }
        public static int Gates { get; private set; }
        public static int BollardCount { get; private set; }
        public static int GarageDoors { get; private set; }
        public static readonly List<Vector3> RampBottoms = new List<Vector3>();   // floor in front of each ramp's roller door
        public static readonly List<Vector3> RampTops = new List<Vector3>();
        public static readonly List<(Vector3 at, Vector3 outward)> DoorSpots = new List<(Vector3, Vector3)>();
        public static readonly List<(Vector3 at, Vector3 normal, string kind)> FenceSpots = new List<(Vector3, Vector3, string)>();
        public static readonly List<(Vector3 at, Vector3 outward)> GarageSpots = new List<(Vector3, Vector3)>();

        static EntranceData data;
        static WorldBuilder world;
        static float land;
        static readonly HashSet<long> withDoors = new HashSet<long>();
        static readonly List<(EntranceDoor d, long id, Vector2 a, Vector2 b, Vector2 o)> placed = new List<(EntranceDoor, long, Vector2, Vector2, Vector2)>();
        const float Cell = 24f;
        static readonly Dictionary<Vector2Int, List<(long id, List<Vector2> poly, Rect box)>> houses = new Dictionary<Vector2Int, List<(long, List<Vector2>, Rect)>>();
        static readonly Dictionary<Vector2Int, List<(Vector2 a, Vector2 b, float w, string hw)>> roads = new Dictionary<Vector2Int, List<(Vector2, Vector2, float, string)>>();
        static List<List<Vector2>> shorePath;

        /// <summary>A building whose doors come from OSM: Facades leaves its own guesses out.</summary>
        public static bool HasDoors(long buildingId) => withDoors.Contains(buildingId);

        static Vector2Int Key(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));
        static void Index<T>(Dictionary<Vector2Int, List<T>> map, Vector2 lo, Vector2 hi, T item)
        {
            for (int x = Mathf.FloorToInt(lo.x / Cell); x <= Mathf.FloorToInt(hi.x / Cell); x++)
                for (int z = Mathf.FloorToInt(lo.y / Cell); z <= Mathf.FloorToInt(hi.y / Cell); z++)
                {
                    var k = new Vector2Int(x, z);
                    if (!map.TryGetValue(k, out var l)) map[k] = l = new List<T>();
                    l.Add(item);
                }
        }
        static float SegDist(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a; float L2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / L2);
            return (p - (a + ab * t)).magnitude;
        }
        static bool Drivable(string hw) => Sidewalks.Gets(hw) || hw == "living_street" || hw == "service" || hw == "motorway" || hw == "trunk";

        /// <summary>Before the buildings: read the data and pin each door to its building wall.</summary>
        public static void Plan(WorldBuilder w)
        {
            world = w; land = w.Data.terrain.landY;
            withDoors.Clear(); placed.Clear(); garageDoors.Clear(); houses.Clear(); roads.Clear(); shorePath = new List<List<Vector2>>();
            var ta = Resources.Load<TextAsset>("World/entrances");
            data = ta != null ? JsonUtility.FromJson<EntranceData>(ta.text) : null;
            foreach (var b in w.Data.buildings)
            {
                var poly = WorldBuilder.Poly(b.p);
                if (poly.Count < 3) continue;
                Vector2 lo = poly[0], hi = poly[0];
                foreach (var p in poly) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
                Index(houses, lo - Vector2.one * 2f, hi + Vector2.one * 2f, (b.id, poly, Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y)));
            }
            foreach (var r in w.Data.roads)
            {
                if (r.p == null || r.area == 1) continue;
                var pts = WorldBuilder.Poly(r.p);
                if (r.name == "Caroline-Tübbecke-Ufer") shorePath.Add(pts);
                for (int i = 0; i + 1 < pts.Count; i++)
                    Index(roads, Vector2.Min(pts[i], pts[i + 1]) - Vector2.one * 8f, Vector2.Max(pts[i], pts[i + 1]) + Vector2.one * 8f, (pts[i], pts[i + 1], r.w, r.hw));
            }
            if (data == null) return;
            var fa = Resources.Load<TextAsset>("World/frontage");
            frontage = fa != null ? JsonUtility.FromJson<FrontageData>(fa.text) : null;
            MergeSurvey();
            if (data.doors == null) return;
            foreach (var d in data.doors)
            {
                var p = new Vector2(d.x, d.z);
                var w3 = new Vector3(p.x, 0, p.y);
                if (Site.HouseAt(w3, 2f) >= 0 || SiteGrounds.InPropertyWorld(w3)) continue;   // 13-15 have their own doors
                if (!houses.TryGetValue(Key(p), out var l)) continue;
                float best = 1.3f; (long id, Vector2 a, Vector2 b, Vector2 o) hit = default; bool found = false;
                foreach (var (id, poly, box) in l)
                {
                    int n = poly.Count;
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 a = poly[k], b = poly[(k + 1) % n];
                        float dd = SegDist(p, a, b, out float t);
                        if (dd >= best || (b - a).magnitude < 1.6f) continue;
                        Vector2 dir = (b - a).normalized, o = new Vector2(dir.y, -dir.x);
                        Vector2 m = Vector2.Lerp(a, b, t);
                        if (Triangulator.PointInPolygon(m + o * 0.3f, poly)) o = -o;      // outward
                        best = dd; hit = (id, a, b, o); found = true;
                    }
                }
                if (!found) continue;
                if (Shops.Opening(hit.id, hit.a, hit.b, out _, out _, out _) || SecretParties.Opening(hit.id, hit.a, hit.b, out _, out _, out _)) continue;
                if (Allotments.IsLaube(hit.id)) continue;
                // a surveyed door where OSM already has one on this wall: keep the OSM door, take the survey's steps
                if (d.survey == 1)
                {
                    bool twin = false;
                    for (int q = 0; q < placed.Count; q++)
                        if (placed[q].id == hit.id && placed[q].d.survey == 0 && (new Vector2(placed[q].d.x, placed[q].d.z) - p).sqrMagnitude < 2.5f * 2.5f)
                        { twin = true; if (placed[q].d.steps == 0) placed[q].d.steps = d.steps; }
                    if (twin) continue;
                }
                withDoors.Add(hit.id);
                placed.Add((d, hit.id, hit.a, hit.b, hit.o));
                if (d.kind == "garage")
                {
                    if (!garageDoors.TryGetValue(hit.id, out var gl)) garageDoors[hit.id] = gl = new List<Vector2>();
                    gl.Add(p);
                }
            }
        }

        static readonly Dictionary<long, List<Vector2>> garageDoors = new Dictionary<long, List<Vector2>>();

        /// <summary>Where a garage door sits in this wall (fractions along a→b, widened to the door frame): the facade keeps
        /// its windows out of the ground floor there.</summary>
        public static bool GarageCuts(long id, Vector2 a, Vector2 b, List<(float o0, float o1)> into)
        {
            into.Clear();
            if (!garageDoors.TryGetValue(id, out var l)) return false;
            float L = (b - a).magnitude;
            if (L < 2f) return false;
            foreach (var p in l)
            {
                if (SegDist(p, a, b, out float t) > 0.6f) continue;
                float c = Mathf.Clamp(t * L, Mathf.Min(1.6f, L * 0.5f), Mathf.Max(L - 1.6f, L * 0.5f));   // as BuildDoors slides it
                into.Add((Mathf.Clamp01((c - 1.75f) / L), Mathf.Clamp01((c + 1.75f) / L)));
            }
            return into.Count > 0;
        }

        static FrontageData frontage;
        public static int SurveyBuildings => frontage?.b?.Length ?? 0;
        public static int SurveyDoors { get; private set; }
        public static int SurveyFronts { get; private set; }
        static readonly List<Vector2> surveyBollards = new List<Vector2>();
        public static int SurveyPieces { get; private set; }
        static int surveySkipped, surveyShallow;

        /// <summary>The surveyed street facade of a building: its middle and outward normal (for the screenshots).</summary>
        public static bool SurveyFacade(long id, out Vector3 mid, out Vector3 outward)
        {
            mid = outward = Vector3.zero;
            if (frontage?.b == null) return false;
            foreach (var e in frontage.b)
            {
                if (e.id != id) continue;
                var m = (FA(e) + FB(e)) * 0.5f;
                mid = new Vector3(m.x, G(m), m.y); outward = new Vector3(e.n[0], 0, e.n[1]);
                return true;
            }
            return false;
        }

        static Vector2 FA(FrontEntry e) => new Vector2(e.a[0], e.a[1]);
        static Vector2 FB(FrontEntry e) => new Vector2(e.b[0], e.b[1]);
        static Vector2 FN(FrontEntry e) => new Vector2(e.n[0], e.n[1]);

        /// <summary>Doors and garage entrances from the frontage survey join the OSM ones (OSM doors go first, so they win a tie).</summary>
        static void MergeSurvey()
        {
            SurveyDoors = 0;
            if (frontage?.b == null) return;
            var doors = new List<EntranceDoor>(data.doors ?? new EntranceDoor[0]);
            var garages = new List<EntranceGarage>(data.garages ?? new EntranceGarage[0]);
            foreach (var e in frontage.b)
            {
                Vector2 a = FA(e), b = FB(e), n = FN(e);
                if (e.doors != null)
                    foreach (var d in e.doors)
                    {
                        var p = Vector2.Lerp(a, b, d.t) + n * 0.05f;
                        doors.Add(new EntranceDoor { x = p.x, z = p.y, kind = d.kind == "service" ? "service" : "yes", no = "", steps = Mathf.Clamp(d.steps, 0, 10), survey = 1 });
                        SurveyDoors++;
                    }
                if (e.garage != null)
                    foreach (var g in e.garage)
                    {
                        var p = Vector2.LerpUnclamped(a, b, Mathf.Clamp(g.t, -0.1f, 1.1f));
                        if (g.type == "garage_door" && g.t >= 0f && g.t <= 1f)
                            doors.Add(new EntranceDoor { x = p.x + n.x * 0.05f, z = p.y + n.y * 0.05f, kind = "garage", no = "", survey = 1 });
                        else if (g.type == "ramp_down")
                            garages.Add(new EntranceGarage { x = p.x + n.x * 0.6f, z = p.y + n.y * 0.6f, kind = "underground" });
                    }
            }
            data.doors = doors.ToArray();
            data.garages = garages.ToArray();
        }

        // how far out from the facade the free front strip goes: to the pavement or the carriageway (0: none found)
        static float FrontDepth(Vector2 p, Vector2 n)
        {
            for (float e = 0.25f; e < 14f; e += 0.25f)
            {
                var q = p + n * e;
                if (Sidewalks.On(q) || OnCarriageway(q, 0.2f) || OnPath(q) || G(q) < land - 0.4f) return e;
                if (InHouse(q)) return 0f;
            }
            return 0f;
        }

        /// <summary>After the pavements exist: the surveyed front fences, hedges, walls, planters, bike stands and kerb bollards become barriers.</summary>
        static void SurveyFrontage()
        {
            SurveyFronts = 0; SurveyPieces = 0; surveySkipped = 0; surveyShallow = 0; surveyBollards.Clear();
            if (frontage?.b == null) return;
            var list = new List<EntranceBarrier>(data.barriers ?? new EntranceBarrier[0]);
            foreach (var e in frontage.b)
            {
                Vector2 a = FA(e), b = FB(e), n = FN(e);
                float L = (b - a).magnitude;
                if (L < 1f) continue;
                if (e.front != null)
                    foreach (var f in e.front)
                    {
                        string kind = f.kind, ft = "";
                        if (kind == "railing") { kind = "fence"; ft = "railing"; }
                        else if (kind == "bins_enclosure") kind = "bins";
                        int steps = Mathf.Max(1, Mathf.CeilToInt((f.t1 - f.t0) * L / 1.5f));
                        var pts = new List<float>();
                        void Flush()
                        {
                            if (pts.Count >= 4) { list.Add(new EntranceBarrier { kind = kind, ft = ft, mat = "", h = f.h, p = pts.ToArray(), survey = 1 }); SurveyFronts++; }
                            pts = new List<float>();
                        }
                        for (int i = 0; i <= steps; i++)
                        {
                            float t = Mathf.Lerp(f.t0, f.t1, i / (float)steps);
                            var fp = Vector2.Lerp(a, b, t);
                            float depth = FrontDepth(fp, n);
                            if (depth < 0.9f) { surveyShallow++; Flush(); continue; }
                            float off = f.at == "facade" ? Mathf.Min(0.7f, depth * 0.35f) : f.at == "between" ? depth * 0.5f : depth - 0.3f;
                            var q = fp + n * off;
                            pts.Add(q.x); pts.Add(q.y);
                        }
                        if (pts.Count == 2 && (kind == "planters" || kind == "bike_racks" || kind == "bins"))
                        {
                            // a single spot: give it a short line along the facade
                            var q = new Vector2(pts[0], pts[1]); var dir = (b - a) / L;
                            pts = new List<float> { q.x - dir.x * 1.2f, q.y - dir.y * 1.2f, q.x + dir.x * 1.2f, q.y + dir.y * 1.2f };
                        }
                        Flush();
                    }
                if (e.bollards == 1)
                    for (float s = 1f; s < L - 0.5f; s += 2.2f)
                    {
                        var fp = a + (b - a) * (s / L);
                        // out to the kerb: the first point on the carriageway
                        for (float k = 1f; k < 18f; k += 0.25f)
                        {
                            var q = fp + n * k;
                            if (InHouse(q)) break;
                            if (OnCarriageway(q, 0f, false)) { surveyBollards.Add(fp + n * (k - 0.45f)); break; }
                        }
                    }
            }
            data.barriers = list.ToArray();
        }

        static bool InHouse(Vector2 p, float margin = 0f)
        {
            if (!houses.TryGetValue(Key(p), out var l)) return false;
            foreach (var (_, poly, box) in l)
            {
                if (p.x < box.xMin - margin || p.x > box.xMax + margin || p.y < box.yMin - margin || p.y > box.yMax + margin) continue;
                if (Triangulator.PointInPolygon(p, poly)) return true;
            }
            return false;
        }
        static bool OnCarriageway(Vector2 p, float extra = 0.3f, bool driveways = true)
        {
            if (!roads.TryGetValue(Key(p), out var l)) return false;
            foreach (var (a, b, w, hw) in l)
                if ((driveways ? Drivable(hw) : Drivable(hw) && hw != "service") && SegDist(p, a, b, out _) < w * 0.5f + extra) return true;
            return false;
        }
        static bool OnPath(Vector2 p)
        {
            if (!roads.TryGetValue(Key(p), out var l)) return false;
            foreach (var (a, b, w, hw) in l)
                if (SegDist(p, a, b, out _) < w * 0.5f + 0.2f) return true;
            return false;
        }
        // places with fences of their own, or where an OSM fence would only double one
        static bool HasOwnFences(Vector2 p)
        {
            var w3 = new Vector3(p.x, 0, p.y);
            if (SiteGrounds.InPropertyWorld(w3) || Site.InSlab(w3) || Site.InRampOpening(w3)) return true;
            if (Allotments.Inside(p)) return true;
            if (Sportplatz.Built)
            {
                var sl = Sportplatz.ToLocal(w3);
                if (Mathf.Abs(sl.x) < Sportplatz.HalfLength + 14f && Mathf.Abs(sl.y) < Sportplatz.HalfWidth + 12f) return true;
            }
            foreach (var path in shorePath)
                for (int i = 0; i + 1 < path.Count; i++)
                    if (SegDist(p, path[i], path[i + 1], out _) < 22f) return true;
            return false;
        }
        static float G(Vector2 p) => world.GroundAt(p.x, p.y);
        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // ------------------------------------------------------------------ build
        public static void Build(WorldBuilder w, Transform root)
        {
            Doors = Ramps = FencePieces = Gates = BollardCount = GarageDoors = 0; FenceMetres = 0f;
            RampBottoms.Clear(); RampTops.Clear(); DoorSpots.Clear(); FenceSpots.Clear(); GarageSpots.Clear();
            if (data == null) return;
            var parent = new GameObject("Entrances, fences and ramps").transform;
            parent.SetParent(root, false);
            var mb = new MeshBuilder();          // seen
            var cut = new MeshBuilder();         // seen, cut-out fence panels (no collider: the boxes below stop you)
            var block = new MeshBuilder();       // unseen collision boxes
            var solid = new MeshBuilder();       // seen and solid: ramp floors, aprons, walls

            SurveyFrontage();
            driveLanes.Clear(); Driveways.Clear(); GaragesNoPath = 0; DrivewayPieces = 0;
            BuildDoors(mb, solid);
            BuildRamps(solid, mb);
            BuildGarageBlocks(mb, solid);      // before the fences: every garage's driveway leaves a gap in them
            BuildBarriers(mb, cut, block);
            BuildBollards(mb, block);

            mb.Build("Doors, gates and bollards", parent, false);
            cut.Build("Fence panels", parent, false);
            solid.Build("Ramps and carports", parent, true);
            var bl = block.Build("Fence colliders", parent, true);
            if (bl != null) foreach (var r in bl.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            Debug.Log($"[entrances] {Doors} doors, {Ramps} garage ramps, {FencePieces} fence pieces ({FenceMetres:F0} m), {Gates} gates, {BollardCount} bollards, {GarageDoors} garage doors ({Driveways.Count} driveways, {DrivewayPieces} paved pieces, {GaragesNoPath} doors left out with no way to a street); survey: {SurveyDoors} doors, {SurveyFronts} front lines ({SurveyPieces} pieces, {surveySkipped} on paths, {surveyShallow} points without room), {surveyBollards.Count} kerb bollards");
        }

        // ------------------------------------------------------------------ doors
        static void BuildDoors(MeshBuilder mb, MeshBuilder solid)
        {
            var frame = Mats.Colored(new Color(0.2f, 0.21f, 0.23f), 0.4f);
            var glass = Mats.Metallic(new Color(0.12f, 0.15f, 0.18f), 0.9f, 0.3f);
            var slab = Mats.Colored(new Color(0.78f, 0.78f, 0.76f), 0.1f);
            var plate = Mats.Colored(new Color(0.1f, 0.25f, 0.55f), 0.3f);
            var steel = Mats.Colored(new Color(0.55f, 0.57f, 0.58f), 0.35f);
            foreach (var (d, id, a, b, o) in placed)
            {
                Vector2 dir = (b - a).normalized;
                Vector2 c = new Vector2(d.x, d.z);
                // slide onto the wall line, clear of the corners
                float t = Vector2.Dot(c - a, dir), L = (b - a).magnitude;
                float half = d.kind == "garage" ? 1.4f : 0.75f;
                t = Mathf.Clamp(t, Mathf.Min(half + 0.2f, L * 0.5f), Mathf.Max(L - half - 0.2f, L * 0.5f));
                c = a + dir * t;
                float g = Mathf.Max(G(c + o * 0.6f), G(c - o * 0.3f));
                if (d.steps > 0 && d.kind != "garage")
                {
                    // a raised ground floor: a landing and a flight of steps out to the pavement, railings beside them
                    float rise = d.steps * 0.16f, sw = d.kind == "yes" ? 1.3f : 0.9f;
                    var stone = Mats.Colored(new Color(0.7f, 0.69f, 0.66f), 0.15f);
                    float baseY = g - 0.15f;
                    solid.Wall(stone, c - dir * sw + o * 0.5f, c + dir * sw + o * 0.5f, baseY, g + rise, 1.0f);
                    for (int st = 1; st <= d.steps; st++)
                    {
                        float mid = 1.0f + (st - 0.5f) * 0.3f;
                        solid.Wall(stone, c - dir * sw + o * mid, c + dir * sw + o * mid, baseY, g + rise - st * 0.16f, 0.3f);
                    }
                    if (d.steps >= 3)
                    {
                        float run = 1.0f + d.steps * 0.3f;
                        var railM = Mats.Colored(new Color(0.2f, 0.21f, 0.23f), 0.45f);
                        for (int sd = -1; sd <= 1; sd += 2)
                        {
                            Vector2 e0 = c + dir * sd * (sw - 0.05f) + o * 0.1f, e1 = c + dir * sd * (sw - 0.05f) + o * run;
                            mb.Box(railM, V(e0, g + rise) - new Vector3(0.025f, 0, 0.025f), V(e0, g + rise + 0.95f) + new Vector3(0.025f, 0, 0.025f));
                            mb.Box(railM, V(e1, g) - new Vector3(0.025f, 0, 0.025f), V(e1, g + 0.95f) + new Vector3(0.025f, 0, 0.025f));
                            // the handrail, sloping down the flight
                            Vector3 h0 = V(e0, g + rise + 0.95f), h1 = V(c + dir * sd * (sw - 0.05f) + o * 1.0f, g + rise + 0.95f), h2 = V(e1, g + 0.95f);
                            Rail(mb, railM, h0, h1); Rail(mb, railM, h1, h2);
                        }
                    }
                    g += rise;
                }
                if (d.kind == "garage")
                {
                    if (!Driveway(mb, c, o, 1.4f)) { GaragesNoPath++; continue; }
                    RollerDoor(mb, c, dir, o, g, 1.35f, 2.15f);
                    Lintel(mb, c, dir, o, g, 1.35f, 2.15f);
                    GarageDoors++;
                }
                else if (d.kind == "service" || d.kind == "emergency" || d.kind == "exit")
                {
                    mb.Wall(frame, c - dir * 0.6f + o * 0.04f, c + dir * 0.6f + o * 0.04f, g, g + 2.25f, 0.08f);
                    mb.Wall(steel, c - dir * 0.5f + o * 0.09f, c + dir * 0.5f + o * 0.09f, g + 0.02f, g + 2.12f, 0.02f);
                    mb.Wall(frame, c + dir * 0.32f + o * 0.11f, c + dir * 0.42f + o * 0.11f, g + 1.02f, g + 1.06f, 0.04f);   // handle
                }
                else
                {
                    float hw = 0.75f, top = g + 2.45f;
                    mb.Wall(frame, c - dir * (hw + 0.12f) + o * 0.05f, c + dir * (hw + 0.12f) + o * 0.05f, g, top + 0.12f, 0.08f);
                    mb.Wall(glass, c - dir * hw + o * 0.1f, c + dir * hw + o * 0.1f, g + 0.05f, top, 0.02f);
                    mb.Wall(frame, c - dir * 0.04f + o * 0.12f, c + dir * 0.04f + o * 0.12f, g + 0.05f, top, 0.03f);
                    mb.Wall(frame, c - dir * hw + o * 0.12f, c + dir * hw + o * 0.12f, g + 0.95f, g + 1.02f, 0.03f);
                    mb.Wall(slab, c - dir * (hw + 0.4f) + o * 0.5f, c + dir * (hw + 0.4f) + o * 0.5f, g - 0.15f, g + 0.04f, 1.0f);
                    mb.Wall(slab, c - dir * (hw + 0.5f) + o * 0.55f, c + dir * (hw + 0.5f) + o * 0.55f, top + 0.3f, top + 0.42f, 1.1f);
                    Vector2 lp = c + dir * (hw + 0.45f) + o * 0.08f;
                    mb.Box(Mats.LampOn, V(lp, top - 0.2f) - new Vector3(0.07f, 0, 0.07f), V(lp, top + 0.05f) + new Vector3(0.07f, 0, 0.07f));
                    Vector2 pp = c - dir * (hw + 0.45f) + o * 0.06f;
                    // (the house-number plate beside it comes from World/HouseNumbers.cs)
                    // the bell panel and letter boxes beside the door
                    Vector2 bp = c - dir * (hw + 0.45f) + o * 0.06f;
                    mb.Wall(steel, bp - dir * 0.12f, bp + dir * 0.12f, g + 1.1f, g + 1.55f, 0.03f);
                    DoorSpots.Add((V(c, g), new Vector3(o.x, 0, o.y)));
                }
                Doors++;
            }
        }

        static void Rail(MeshBuilder mb, Material m, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; if (d.sqrMagnitude < 1e-4f) return;
            Vector3 side = Vector3.Cross(d.normalized, Vector3.up).normalized * 0.025f, up = Vector3.up * 0.025f;
            mb.Quad(m, a - side + up, b - side + up, b + side + up, a + side + up);
            mb.Quad(m, a + side + up, b + side + up, b + side - up, a + side - up);
            mb.Quad(m, a - side - up, b - side - up, b - side + up, a - side + up);
        }

        /// <summary>A ribbed roller / sectional garage door in a dark frame, facing o.</summary>
        static void RollerDoor(MeshBuilder mb, Vector2 c, Vector2 dir, Vector2 o, float floor, float halfW, float h)
        {
            var frame = Mats.Colored(new Color(0.22f, 0.23f, 0.24f), 0.35f);
            var leaf = Mats.Colored(new Color(0.62f, 0.63f, 0.62f), 0.3f);
            var rib = Mats.Colored(new Color(0.45f, 0.46f, 0.46f), 0.3f);
            mb.Wall(frame, c - dir * (halfW + 0.12f) + o * 0.04f, c - dir * halfW + o * 0.04f, floor, floor + h + 0.12f, 0.1f);
            mb.Wall(frame, c + dir * halfW + o * 0.04f, c + dir * (halfW + 0.12f) + o * 0.04f, floor, floor + h + 0.12f, 0.1f);
            mb.Wall(frame, c - dir * (halfW + 0.12f) + o * 0.04f, c + dir * (halfW + 0.12f) + o * 0.04f, floor + h, floor + h + 0.14f, 0.1f);
            mb.Wall(leaf, c - dir * halfW + o * 0.06f, c + dir * halfW + o * 0.06f, floor + 0.01f, floor + h, 0.04f);
            for (float y = floor + 0.25f; y < floor + h - 0.1f; y += 0.27f)
                mb.Wall(rib, c - dir * (halfW - 0.02f) + o * 0.085f, c + dir * (halfW - 0.02f) + o * 0.085f, y, y + 0.025f, 0.012f);
        }

        // a rendered lintel over a garage door in a house front, up to the first floor: no window ends in the door's head
        static void Lintel(MeshBuilder mb, Vector2 c, Vector2 dir, Vector2 o, float floor, float halfW, float h)
        {
            var render = Mats.Colored(new Color(0.8f, 0.79f, 0.76f), 0.1f);
            if (floor + h + 0.14f < floor + 3.05f)
                mb.Wall(render, c - dir * (halfW + 0.45f) + o * 0.03f, c + dir * (halfW + 0.45f) + o * 0.03f, floor + h + 0.13f, floor + 3.05f, 0.05f);
        }

        // ------------------------------------------------------------------ underground garage ramps
        static void BuildRamps(MeshBuilder solid, MeshBuilder mb)
        {
            if (data.garages == null) return;
            var td = world.Terrain.terrainData;
            int hres = td.holesResolution;
            var holes = new bool[hres, hres];
            for (int z = 0; z < hres; z++) for (int x = 0; x < hres; x++) holes[z, x] = true;
            bool anyHole = false;
            var b = world.Data.bounds;
            float cellX = (b.xMax - b.xMin) / hres, cellZ = (b.zMax - b.zMin) / hres;
            float diag = Mathf.Sqrt(cellX * cellX + cellZ * cellZ);
            var concrete = Mats.Concrete;
            var floorM = Mats.Asphalt;
            var rail = Mats.Colored(new Color(0.22f, 0.23f, 0.25f), 0.45f);
            var apronM = Mats.Sidewalk;
            var done = new List<Vector2>();

            foreach (var gnode in data.garages)
            {
                if (gnode.kind != "underground") continue;
                var p = new Vector2(gnode.x, gnode.z);
                var w3 = new Vector3(p.x, 0, p.y);
                if (HasOwnFences(p) || Site.HouseAt(w3, 6f) >= 0) continue;
                bool dup = false; foreach (var q in done) if ((q - p).sqrMagnitude < 36f) dup = true;
                if (dup) continue;
                // which way the ramp climbs: along the driveway that ends here, else straight out of the nearest wall
                Vector2 up = Vector2.zero;
                if (data.ramps != null)
                {
                    float best = 6f;
                    foreach (var r in data.ramps)
                    {
                        var pts = WorldBuilder.Poly(r.p);
                        for (int i = 0; i + 1 < pts.Count; i++)
                        {
                            float dd = SegDist(p, pts[i], pts[i + 1], out float t);
                            if (dd >= best) continue;
                            best = dd;
                            Vector2 sd = (pts[i + 1] - pts[i]).normalized;
                            // away from the door: towards whichever end lies further from it
                            up = (pts[pts.Count - 1] - p).sqrMagnitude > (pts[0] - p).sqrMagnitude ? sd : -sd;
                        }
                    }
                }
                Vector2 wallO = Vector2.zero; bool atWall = WallNear(p, 3f, out wallO);
                if (up == Vector2.zero) { if (!atWall) continue; up = wallO; }
                if (atWall && Vector2.Dot(up, wallO) < 0.3f) up = wallO;      // a ramp leaves a building, it does not run along it
                Vector2 side = new Vector2(-up.y, up.x);
                float halfW = 1.9f, depth = 2.75f;
                // as long as the ground in front allows: no house, no carriageway
                Vector2 start = p + up * (atWall ? 0.15f : 0f);
                float L = 0f;
                for (float s = 1f; s <= 17f; s += 1f)
                {
                    bool ok = true;
                    foreach (float k in new[] { -halfW - 0.4f, 0f, halfW + 0.4f })
                    {
                        var q = start + up * s + side * k;
                        if (InHouse(q) || OnCarriageway(q, 0.5f, false) || HasOwnFences(q) || G(q) < land - 0.6f || Sidewalks.On(q)) { ok = false; break; }   // its own driveway is fine; the trough never runs under a pavement slab
                    }
                    if (!ok) break;
                    L = s;
                }
                if (L < 9f)
                {
                    // no room for a ramp outside: the garage door is in the facade at street level
                    if (atWall && Driveway(mb, p, wallO, 1.7f)) { RollerDoor(mb, p, side, wallO, G(p + wallO), 1.6f, Mathf.Clamp(gnode.mh, 2f, 2.6f)); Lintel(mb, p, side, wallO, G(p + wallO), 1.6f, Mathf.Clamp(gnode.mh, 2f, 2.6f)); GarageDoors++; done.Add(p); }
                    else if (atWall) GaragesNoPath++;
                    continue;
                }
                L = Mathf.Min(L, 16f);
                if (!Driveway(mb, start + up * L, up, halfW, true)) { GaragesNoPath++; continue; }
                driveLanes.Add((start, start + up * L, halfW + 0.5f));
                done.Add(p);
                float gTop = G(start + up * L), gDoor = G(start);
                float topY = gTop + 0.02f, floorDoor = Mathf.Min(gTop, gDoor) - depth;
                // the floor: flat 2 m at the door, then rising to the street
                float Y(float s) => s < 2f ? floorDoor : Mathf.Lerp(floorDoor, topY, Mathf.SmoothStep(0f, 1f, (s - 2f) / (L - 2f)));
                const int N = 12;
                for (int k = 0; k < N; k++)
                {
                    float s0 = L * k / N, s1 = L * (k + 1) / N;
                    Vector2 a0 = start + up * s0, a1 = start + up * s1;
                    var A = V(a0 - side * halfW, Y(s0)); var B = V(a1 - side * halfW, Y(s1));
                    var C = V(a1 + side * halfW, Y(s1)); var D = V(a0 + side * halfW, Y(s0));
                    UpQuad(solid, floorM, A, B, C, D);
                    // side walls from below the floor to the parapet
                    foreach (int sg in new[] { -1, 1 })
                    {
                        Vector2 w0 = a0 + side * sg * (halfW + 0.15f), w1 = a1 + side * sg * (halfW + 0.15f);
                        float yb = Mathf.Min(Y(s0), Y(s1)) - 0.3f, yt = Mathf.Max(G(w0), G(w1)) + 0.95f;
                        solid.Wall(concrete, w0, w1, yb, yt, 0.3f);
                        // coping and a railing on top
                        mb.Wall(Mats.Kerb, w0, w1, yt, yt + 0.06f, 0.36f);
                        mb.Wall(rail, w0, w1, yt + 0.88f, yt + 0.93f, 0.05f);
                        for (float u = 0f; u <= (w1 - w0).magnitude + 0.01f; u += 1.4f)
                        {
                            var pp = w0 + (w1 - w0).normalized * u;
                            mb.Box(rail, V(pp, yt + 0.06f) - new Vector3(0.025f, 0, 0.025f), V(pp, yt + 0.9f) + new Vector3(0.025f, 0, 0.025f));
                        }
                    }
                }
                // the head wall over the door and the roller door at the bottom (unless the house wall is right there)
                Vector2 dc = start + up * 0.05f;
                float headTop = gDoor + 0.95f;
                solid.Wall(concrete, dc - side * (halfW + 0.3f) - up * 0.2f, dc + side * (halfW + 0.3f) - up * 0.2f, floorDoor - 0.3f, headTop, 0.3f);
                RollerDoor(mb, dc, side, up, floorDoor, halfW - 0.25f, Mathf.Clamp(gnode.mh, 2f, 2.5f));
                mb.Box(Mats.LampOn, V(dc + side * (halfW - 0.1f) + up * 0.05f, floorDoor + 2.45f) - new Vector3(0.08f, 0, 0.08f),
                       V(dc + side * (halfW - 0.1f) + up * 0.05f, floorDoor + 2.6f) + new Vector3(0.08f, 0, 0.08f));
                // a paved apron round the cut covers the terrain cells taken out for it
                float ap = diag + 0.3f;
                Apron(solid, apronM, start, up, side, L, halfW + 0.3f, ap);
                // punch the terrain: every hole cell that touches the trough (walls included)
                Vector2 c0 = start + up * (L * 0.5f);
                for (int z = 0; z < hres; z++)
                {
                    float cz = b.zMin + (z + 0.5f) * cellZ;
                    if (Mathf.Abs(cz - c0.y) > L + 6f) continue;
                    for (int x = 0; x < hres; x++)
                    {
                        float cx = b.xMin + (x + 0.5f) * cellX;
                        if (Mathf.Abs(cx - c0.x) > L + 6f) continue;
                        Vector2 q = new Vector2(cx, cz) - c0;
                        float along = Vector2.Dot(q, up), across = Vector2.Dot(q, side);
                        // cell overlaps the trough interior (grown by half a cell diagonal), but not the open street end
                        if (Mathf.Abs(along) <= L * 0.5f - 0.5f + diag * 0.5f && along < L * 0.5f - 1.2f && Mathf.Abs(across) <= halfW + diag * 0.5f)
                        { holes[z, x] = false; anyHole = true; }
                    }
                }
                RampTops.Add(V(start + up * (L - 0.5f), topY));
                RampBottoms.Add(V(start + up * 1.2f, floorDoor));
                Ramps++;
            }
            if (anyHole) td.SetHoles(0, 0, holes);
        }

        // paved surround of a ramp: a ring at street level outside the side and head walls
        static void Apron(MeshBuilder mb, Material m, Vector2 start, Vector2 up, Vector2 side, float L, float inner, float width)
        {
            const float lift = 0.035f;
            void Patch(float s0, float s1, float o0, float o1)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 2f));
                for (int k = 0; k < n; k++)
                {
                    float a = s0 + (s1 - s0) * k / n, b2 = s0 + (s1 - s0) * (k + 1) / n;
                    Vector2 p00 = start + up * a + side * o0, p10 = start + up * b2 + side * o0, p11 = start + up * b2 + side * o1, p01 = start + up * a + side * o1;
                    UpQuad(mb, m, V(p00, G(p00) + lift), V(p10, G(p10) + lift), V(p11, G(p11) + lift), V(p01, G(p01) + lift), 0.7f);
                }
            }
            Patch(-width, L - 0.6f, inner, inner + width);           // right side
            Patch(-width, L - 0.6f, -inner - width, -inner);         // left side
            Patch(-width, -0.05f, -inner, inner);                    // behind the head wall
        }

        static bool WallNear(Vector2 p, float within, out Vector2 outward)
        {
            outward = Vector2.zero;
            if (!houses.TryGetValue(Key(p), out var l)) return false;
            float best = within;
            foreach (var (_, poly, box) in l)
            {
                int n = poly.Count;
                for (int k = 0; k < n; k++)
                {
                    Vector2 a = poly[k], b = poly[(k + 1) % n];
                    float dd = SegDist(p, a, b, out float t);
                    if (dd >= best) continue;
                    Vector2 dir = (b - a).normalized, o = new Vector2(dir.y, -dir.x), m = Vector2.Lerp(a, b, t);
                    if (Triangulator.PointInPolygon(m + o * 0.3f, poly)) o = -o;
                    best = dd; outward = o;
                }
            }
            return outward != Vector2.zero;
        }

        // ------------------------------------------------------------------ fences, walls, hedges
        static void BuildBarriers(MeshBuilder mb, MeshBuilder cut, MeshBuilder block)
        {
            if (data.barriers == null) return;
            var gatePts = new List<EntranceGate>();
            if (data.gates != null) gatePts.AddRange(data.gates);
            var post = Mats.Colored(new Color(0.2f, 0.21f, 0.23f), 0.4f);
            var wood = Mats.Wood;
            var hedge = Mats.Leaves(2);
            var steel = Mats.Metallic(new Color(0.7f, 0.72f, 0.74f), 0.5f, 0.6f);
            foreach (var r in data.barriers)
            {
                var pts = WorldBuilder.Poly(r.p);
                string kind = r.kind;
                float h = r.h > 0.2f ? Mathf.Min(r.h, 3f) :
                          kind == "hedge" ? 1.3f : kind == "wall" ? 1.2f : kind == "retaining_wall" ? 0.7f : kind == "guard_rail" ? 0.75f :
                          r.ft == "railing" ? 1.0f : r.ft == "wire" || r.ft == "chain_link" ? 1.5f : 1.2f;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    float L = (b - a).magnitude;
                    if (L < 0.2f) continue;
                    Vector2 dir = (b - a) / L, o = new Vector2(dir.y, -dir.x);
                    // gaps at the gates on this line
                    var cuts = new List<(float s0, float s1, EntranceGate g)>();
                    foreach (var g in gatePts)
                    {
                        var gp = new Vector2(g.x, g.z);
                        if (SegDist(gp, a, b, out float t) > 0.6f) continue;
                        float gw = g.w > 0.5f ? g.w : g.kind == "gate" || g.kind == "kissing_gate" || g.kind == "entrance" ? 1.2f : 3.6f;
                        cuts.Add((t * L - gw * 0.5f, t * L + gw * 0.5f, g));
                    }
                    cuts.Sort((x, y) => x.s0.CompareTo(y.s0));
                    float s = 0f;
                    var runs = new List<(float, float)>();
                    foreach (var c in cuts) { if (c.s0 > s) runs.Add((s, c.s0)); s = Mathf.Max(s, c.s1); }
                    if (s < L) runs.Add((s, L));
                    foreach (var (r0, r1) in runs)
                    {
                        int n = Mathf.Max(1, Mathf.CeilToInt((r1 - r0) / 3f));
                        for (int k = 0; k < n; k++)
                        {
                            float s0 = r0 + (r1 - r0) * k / n, s1 = r0 + (r1 - r0) * (k + 1) / n;
                            Vector2 p0 = a + dir * s0, p1 = a + dir * s1, mid = (p0 + p1) * 0.5f;
                            if (HasOwnFences(mid) || InHouse(mid) || OnCarriageway(mid) || G(mid) < land - 0.5f || OnDriveLane(mid, 0.3f)) continue;
                            if (r.survey == 1 && OnPath(mid)) { surveySkipped++; continue; }
                            if (r.survey == 1) SurveyPieces++;
                            float g0 = G(p0), g1 = G(p1), gl = Mathf.Min(g0, g1), gh = Mathf.Max(g0, g1);
                            switch (kind)
                            {
                                case "hedge":
                                    mb.Wall(hedge, p0, p1, gl - 0.1f, gh + h, 0.8f);
                                    block.Wall(hedge, p0, p1, gl - 0.2f, gh + h, 0.6f);
                                    break;
                                case "wall":
                                case "retaining_wall":
                                    var wm = r.mat == "brick" ? Mats.Brick : kind == "retaining_wall" || r.mat == "concrete" ? Mats.Concrete : Mats.Plaster;
                                    float th = kind == "retaining_wall" ? 0.4f : 0.3f;
                                    mb.Wall(wm, p0, p1, gl - 0.3f, gh + h, th);
                                    mb.Wall(Mats.Kerb, p0, p1, gh + h, gh + h + 0.06f, th + 0.06f);
                                    block.Wall(wm, p0, p1, gl - 0.3f, gh + h, th);
                                    break;
                                case "planters":
                                    // concrete troughs with clipped shrubs, one per piece
                                    {
                                        Vector2 pc = mid, ph = dir * Mathf.Min(0.7f, (s1 - s0) * 0.4f), pw = o * 0.3f;
                                        float py = G(pc);
                                        AABB(mb, Mats.Concrete, pc - ph - pw, pc + ph + pw, py - 0.1f, py + 0.5f);
                                        AABB(mb, hedge, pc - ph * 0.9f - pw * 0.8f, pc + ph * 0.9f + pw * 0.8f, py + 0.5f, py + 0.95f);
                                        AABB(block, Mats.Concrete, pc - ph - pw, pc + ph + pw, py - 0.1f, py + 0.5f);
                                    }
                                    break;
                                case "bike_racks":
                                    // Berlin's steel hoops (Kreuzberger Bügel), across the line, 1.2 m apart
                                    for (float u = 0.6f; u < s1 - s0; u += 1.2f)
                                    {
                                        var hp = p0 + dir * u; float hy = G(hp);
                                        Vector2 l0 = hp - o * 0.35f, l1 = hp + o * 0.35f;
                                        mb.Box(steel, V(l0, hy - 0.1f) - new Vector3(0.025f, 0, 0.025f), V(l0, hy + 0.8f) + new Vector3(0.025f, 0, 0.025f));
                                        mb.Box(steel, V(l1, hy - 0.1f) - new Vector3(0.025f, 0, 0.025f), V(l1, hy + 0.8f) + new Vector3(0.025f, 0, 0.025f));
                                        mb.Wall(steel, l0, l1, hy + 0.76f, hy + 0.82f, 0.05f);
                                        block.Wall(steel, l0, l1, hy, hy + 0.8f, 0.08f);
                                    }
                                    break;
                                case "bins":
                                    // the bin shelter: slatted wooden box with a flat roof
                                    {
                                        Vector2 pc = mid + o * 0.3f, ph = dir * Mathf.Min(1.3f, (s1 - s0) * 0.5f), pw = o * 0.6f;
                                        float py = G(pc);
                                        AABB(mb, wood, pc - ph - pw, pc + ph + pw, py - 0.05f, py + 1.3f);
                                        AABB(mb, post, pc - ph * 1.04f - pw * 1.08f, pc + ph * 1.04f + pw * 1.08f, py + 1.3f, py + 1.36f);
                                        AABB(block, wood, pc - ph - pw, pc + ph + pw, py - 0.05f, py + 1.3f);
                                    }
                                    break;
                                case "guard_rail":
                                    mb.Wall(steel, p0, p1, gl + h - 0.33f, gl + h, 0.06f);
                                    for (float u = 0f; u <= s1 - s0 + 0.01f; u += 2f)
                                    {
                                        var pp = p0 + dir * u;
                                        mb.Box(post, V(pp, G(pp) - 0.2f) - new Vector3(0.05f, 0, 0.05f), V(pp, G(pp) + h - 0.05f) + new Vector3(0.05f, 0, 0.05f));
                                    }
                                    block.Wall(steel, p0, p1, gl - 0.2f, gl + h, 0.2f);
                                    break;
                                default:   // fences
                                    if (r.ft == "wood")
                                    {
                                        mb.Wall(wood, p0, p1, gl + 0.25f, gl + 0.33f, 0.05f);
                                        mb.Wall(wood, p0, p1, gl + h - 0.3f, gl + h - 0.22f, 0.05f);
                                        for (float u = 0.06f; u < s1 - s0; u += 0.14f)
                                        {
                                            var pp = p0 + dir * u;
                                            mb.Wall(wood, pp - dir * 0.045f + o * 0.04f, pp + dir * 0.045f + o * 0.04f, G(pp) + 0.05f, G(pp) + h, 0.02f);
                                        }
                                    }
                                    else
                                    {
                                        // anthracite bar-mat panels (Doppelstabmatten), steel railings or wire mesh, both faces
                                        var pm = r.ft == "wire" || r.ft == "chain_link" ? Mats.Mesh : Mats.BarFence;
                                        float top = gl + h;
                                        cut.Quad(pm, V(p0, gl), V(p0, top), V(p1, top), V(p1, gl),
                                                 new Vector2(s0, 0), new Vector2(s0, h), new Vector2(s1, h), new Vector2(s1, 0));
                                        cut.Quad(pm, V(p1, gl), V(p1, top), V(p0, top), V(p0, gl),
                                                 new Vector2(s1, 0), new Vector2(s1, h), new Vector2(s0, h), new Vector2(s0, 0));
                                        if (r.ft == "railing") mb.Wall(post, p0, p1, top - 0.05f, top + 0.02f, 0.06f);
                                    }
                                    // posts at the start of each piece
                                    mb.Box(post, V(p0, g0 - 0.2f) - new Vector3(0.04f, 0, 0.04f), V(p0, g0 + h + 0.05f) + new Vector3(0.04f, 0, 0.04f));
                                    block.Wall(post, p0, p1, gl - 0.2f, gl + h, 0.12f);
                                    break;
                            }
                            FencePieces++; FenceMetres += s1 - s0;
                            if (k == 0) FenceSpots.Add((V(mid, (g0 + g1) * 0.5f), new Vector3(o.x, 0, o.y), kind + (r.ft != "" ? ":" + r.ft : "")));
                        }
                    }
                    // the gates, standing open: a leaf swung back on its hinge, or a barrier arm up
                    foreach (var c in cuts)
                    {
                        Vector2 hinge = a + dir * Mathf.Clamp(c.s0, 0f, L);
                        if (HasOwnFences(hinge) || InHouse(hinge)) continue;
                        float gw = c.s1 - c.s0, gy = G(hinge);
                        float gh = kind == "hedge" || kind == "wall" ? Mathf.Min(h, 1.4f) : h;
                        mb.Box(post, V(hinge, gy - 0.2f) - new Vector3(0.06f, 0, 0.06f), V(hinge, gy + gh + 0.1f) + new Vector3(0.06f, 0, 0.06f));
                        Vector2 far = a + dir * Mathf.Clamp(c.s1, 0f, L);
                        mb.Box(post, V(far, G(far) - 0.2f) - new Vector3(0.06f, 0, 0.06f), V(far, G(far) + gh + 0.1f) + new Vector3(0.06f, 0, 0.06f));
                        if (c.g.kind == "lift_gate")
                        {
                            mb.Box(Mats.Colored(new Color(0.85f, 0.85f, 0.82f), 0.3f), V(hinge, gy) - new Vector3(0.15f, 0, 0.15f), V(hinge, gy + 1.0f) + new Vector3(0.15f, 0, 0.15f));
                            mb.Wall(Mats.Colored(new Color(0.85f, 0.15f, 0.12f), 0.3f), hinge, hinge + Vector2.up * 0.01f, gy + 1f, gy + 1f + Mathf.Min(gw, 4f), 0.08f);
                        }
                        else
                        {
                            // the leaf, swung 80 degrees inward (away from the street side is unknown: away from the nearer road)
                            Vector2 swing = Rotate(dir, 80f);
                            if (NearestRoadSide(hinge, o) > 0) swing = Rotate(dir, -80f);
                            float leafW = Mathf.Min(gw * (c.g.kind == "swing_gate" ? 0.5f : 1f), 1.6f);
                            Vector2 tip = hinge + swing * leafW;
                            cut.Quad(Mats.BarFence, V(hinge, gy + 0.05f), V(hinge, gy + gh), V(tip, gy + gh), V(tip, gy + 0.05f),
                                     new Vector2(0, 0), new Vector2(0, gh), new Vector2(leafW, gh), new Vector2(leafW, 0));
                            cut.Quad(Mats.BarFence, V(tip, gy + 0.05f), V(tip, gy + gh), V(hinge, gy + gh), V(hinge, gy + 0.05f),
                                     new Vector2(leafW, 0), new Vector2(leafW, gh), new Vector2(0, gh), new Vector2(0, 0));
                            mb.Wall(post, hinge, tip, gy + gh - 0.04f, gy + gh + 0.02f, 0.05f);
                            mb.Wall(post, hinge, tip, gy + 0.03f, gy + 0.09f, 0.05f);
                        }
                        Gates++;
                    }
                }
            }
        }

        // corners of an axis-aligned box spanning two ground points (Box wants min and max)
        static void AABB(MeshBuilder mb, Material m, Vector2 a, Vector2 b, float y0, float y1)
        {
            Vector2 lo = Vector2.Min(a, b), hi = Vector2.Max(a, b);
            mb.Box(m, new Vector3(lo.x, y0, lo.y), new Vector3(hi.x, y1, hi.y));
        }

        static Vector2 Rotate(Vector2 v, float deg)
        {
            float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
        // +1 when the nearest street lies on the o side of p, -1 otherwise
        static int NearestRoadSide(Vector2 p, Vector2 o)
        {
            if (!roads.TryGetValue(Key(p), out var l)) return 1;
            float best = 1e9f; int sgn = 1;
            foreach (var (a, b, w, hw) in l)
            {
                if (!Drivable(hw)) continue;
                float d = SegDist(p, a, b, out float t);
                if (d < best) { best = d; sgn = Vector2.Dot(Vector2.Lerp(a, b, t) - p, o) > 0 ? 1 : -1; }
            }
            return sgn;
        }

        // ------------------------------------------------------------------ bollards
        static void BuildBollards(MeshBuilder mb, MeshBuilder block)
        {
            var pts = new List<Vector2>();
            if (data.bollards != null) for (int i = 0; i + 1 < data.bollards.Length; i += 2) pts.Add(new Vector2(data.bollards[i], data.bollards[i + 1]));
            pts.AddRange(surveyBollards);
            var dark = Mats.Colored(new Color(0.18f, 0.19f, 0.2f), 0.4f);
            var band = Mats.Colored(new Color(0.92f, 0.92f, 0.9f), 0.5f);
            foreach (var p in pts)
            {
                if (OnCarriageway(p, 0.1f) || InHouse(p, 0.2f) || HasOwnFences(p) || G(p) < land - 0.5f || OnDriveLane(p, 0.3f)) continue;
                float g = G(p) + Sidewalks.Lift(p);
                mb.Box(dark, V(p, g - 0.1f) - new Vector3(0.06f, 0, 0.06f), V(p, g + 0.9f) + new Vector3(0.06f, 0, 0.06f));
                mb.Box(band, V(p, g + 0.72f) - new Vector3(0.063f, 0, 0.063f), V(p, g + 0.8f) + new Vector3(0.063f, 0, 0.063f));
                block.Box(dark, V(p, g - 0.1f) - new Vector3(0.08f, 0, 0.08f), V(p, g + 0.9f) + new Vector3(0.08f, 0, 0.08f));
                BollardCount++;
            }
        }

        // ------------------------------------------------------------------ garage blocks and carports
        public static bool IsCarport(long id)
        {
            if (data?.garageBlocks == null) return false;
            foreach (var g in data.garageBlocks) if (g.id == id && g.kind == "carport") return true;
            return false;
        }

        static void BuildGarageBlocks(MeshBuilder mb, MeshBuilder solid)
        {
            if (data.garageBlocks == null) return;
            var roofM = Mats.Colored(new Color(0.35f, 0.36f, 0.37f), 0.2f);
            var postM = Mats.Colored(new Color(0.3f, 0.31f, 0.33f), 0.4f);
            foreach (var gb in data.garageBlocks)
            {
                var poly = WorldBuilder.Poly(gb.p);
                if (poly.Count < 3) continue;
                Vector2 c = Vector2.zero; foreach (var q in poly) c += q; c /= poly.Count;
                if (HasOwnFences(c)) continue;
                float g = G(c);
                if (gb.kind == "carport")
                {
                    // a flat roof on slim posts, open all round
                    float top = g + 2.3f;
                    Vector2 lo = poly[0], hi = poly[0];
                    foreach (var q in poly) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
                    var tri = Triangulator.Triangulate(poly);
                    for (int t = 0; t + 2 < tri.Count; t += 3)
                    {
                        Vector3 A = V(poly[tri[t]], top), B = V(poly[tri[t + 1]], top), C = V(poly[tri[t + 2]], top);
                        if (Vector3.Cross(B - A, C - A).y < 0) { var tmp = B; B = C; C = tmp; }
                        solid.Triangle(roofM, A, B, C, new Vector2(A.x, A.z) * 0.3f, new Vector2(B.x, B.z) * 0.3f, new Vector2(C.x, C.z) * 0.3f);
                        solid.Triangle(roofM, A, C, B, new Vector2(A.x, A.z) * 0.3f, new Vector2(C.x, C.z) * 0.3f, new Vector2(B.x, B.z) * 0.3f);
                    }
                    int n = poly.Count;
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 a = poly[k], b = poly[(k + 1) % n];
                        mb.Wall(roofM, a, b, top - 0.18f, top + 0.02f, 0.08f);
                        float L = (b - a).magnitude;
                        for (float u = 0f; u < L; u += 3f)
                        {
                            var pp = a + (b - a).normalized * u;
                            solid.Box(postM, V(pp, G(pp)) - new Vector3(0.06f, 0, 0.06f), V(pp, top) + new Vector3(0.06f, 0, 0.06f));
                        }
                    }
                    continue;
                }
                // garages: roller doors along the walls that face a road or driveway
                bool ccw = Triangulator.SignedArea(poly) > 0;
                int m = poly.Count;
                for (int k = 0; k < m; k++)
                {
                    Vector2 a = poly[k], b = poly[(k + 1) % m];
                    float L = (b - a).magnitude;
                    if (L < 2.8f) continue;
                    Vector2 dir = (b - a) / L, o = ccw ? new Vector2(dir.y, -dir.x) : new Vector2(-dir.y, dir.x);
                    Vector2 front = (a + b) * 0.5f + o * 4f;
                    if (!NearAnyRoad(front, 6f) || InHouse(front)) continue;
                    if (!Driveway(mb, (a + b) * 0.5f + o * 0.02f, o, Mathf.Max(1.4f, L * 0.5f - 0.2f))) { GaragesNoPath++; continue; }
                    int doors = Mathf.Max(1, Mathf.FloorToInt(L / 3f));
                    for (int i = 0; i < doors; i++)
                    {
                        Vector2 dc = a + dir * (L * (i + 0.5f) / doors) + o * 0.01f;
                        RollerDoor(mb, dc, dir, o, G(dc + o * 0.5f), 1.2f, 2.05f);
                        GarageDoors++;
                        if (i == 0) GarageSpots.Add((V(dc, G(dc)), new Vector3(o.x, 0, o.y)));
                    }
                }
            }
        }

        // ------------------------------------------------------------------ driveways
        static readonly List<(Vector2 a, Vector2 b, float half)> driveLanes = new List<(Vector2, Vector2, float)>();
        /// <summary>Every garage door's way out: the door, and the points of the paved lane to the street.</summary>
        public static readonly List<(Vector3 door, Vector3 outward, List<Vector3> path)> Driveways = new List<(Vector3, Vector3, List<Vector3>)>();
        public static int GaragesNoPath, DrivewayPieces;

        public static bool OnDriveLane(Vector2 p, float extra = 0f)
        {
            foreach (var (a, b, half) in driveLanes)
                if (SegDist(p, a, b, out _) < half + extra) return true;
            return false;
        }

        // where a lane may run: no house, no water, no other fenced site
        static bool LaneFree(Vector2 q, Vector2 side, float half)
        {
            foreach (float k in new[] { -half, 0f, half })
            {
                var r = q + side * k;
                if (InHouse(r) || G(r) < land - 0.5f) return false;
                var w3 = new Vector3(r.x, 0, r.y);
                if (Site.InSlab(w3) || Site.HouseAt(w3, 0.3f) >= 0) return false;
            }
            return true;
        }
        static bool AtStreet(Vector2 q) => OnCarriageway(q, 0.2f, true) || Sidewalks.On(q);

        /// <summary>Finds the way from a garage door (facing outward o) to a street or driveway: straight out, or out 3 m and
        /// then turning up to 75°, at most 30 m, over no house or water. Paves it (where no street, path or pavement is already
        /// drawn), keeps fences and bollards off it, and records it. False when there is no such way.</summary>
        static bool Driveway(MeshBuilder mb, Vector2 door, Vector2 o, float half, bool fromRampTop = false)
        {
            List<Vector2> best = null; float bestL = float.MaxValue;
            foreach (float ang in new[] { 0f, 25f, -25f, 50f, -50f, 75f, -75f })
            {
                Vector2 turn = ang == 0f ? door : door + o * 3f;
                float rad = ang * Mathf.Deg2Rad;
                Vector2 d = new Vector2(o.x * Mathf.Cos(rad) - o.y * Mathf.Sin(rad), o.x * Mathf.Sin(rad) + o.y * Mathf.Cos(rad));
                bool ok = true;
                if (ang != 0f)
                    for (float t = 0.6f; t <= 3f && ok; t += 0.5f) { var q = door + o * t; if (AtStreet(q)) break; ok = LaneFree(q, new Vector2(-o.y, o.x), half); }
                if (!ok) continue;
                float hw = ang == 0f ? half : Mathf.Min(half, 1.6f);     // a turning lane narrows to one car
                float reach = -1f;
                for (float t = ang == 0f ? 0.6f : 0f; t <= 30f; t += 0.5f)
                {
                    var q = turn + d * t;
                    if (AtStreet(q)) { reach = t; break; }
                    if (!LaneFree(q, new Vector2(-d.y, d.x), hw)) break;
                }
                if (reach < 0f) continue;
                float total = (ang == 0f ? 0f : 3f) + reach;
                if (total < bestL) { bestL = total; best = ang == 0f ? new List<Vector2> { door, turn + d * reach } : new List<Vector2> { door, turn, turn + d * reach }; }
            }
            if (best == null) return false;
            var path3 = new List<Vector3>();
            foreach (var q in best) path3.Add(V(q, G(q)));
            Driveways.Add((V(door, G(door)), new Vector3(o.x, 0, o.y), path3));
            // pave it: concrete pavers on the ground, only where nothing is drawn yet
            var pav = Mats.Colored(new Color(0.6f, 0.59f, 0.56f), 0.08f);
            for (int i = 0; i + 1 < best.Count; i++)
            {
                Vector2 a = best[i], b = best[i + 1];
                float L = (b - a).magnitude; if (L < 0.05f) continue;
                Vector2 dir = (b - a) / L, side = new Vector2(-dir.y, dir.x);
                float hw = i == 0 ? half : Mathf.Min(half, 1.6f);
                driveLanes.Add((a, b, hw));
                if (fromRampTop && i == 0 && L < 0.6f) continue;
                int n = Mathf.Max(1, Mathf.CeilToInt(L));
                for (int k = 0; k < n; k++)
                {
                    float t0 = L * k / n, t1 = L * (k + 1) / n;
                    Vector2 c = a + dir * ((t0 + t1) * 0.5f);
                    if (AtStreet(c) || OnPath(c)) continue;
                    Vector2 p00 = a + dir * t0 - side * hw, p10 = a + dir * t1 - side * hw, p11 = a + dir * t1 + side * hw, p01 = a + dir * t0 + side * hw;
                    UpQuad(mb, pav, V(p00, G(p00) + 0.04f), V(p10, G(p10) + 0.04f), V(p11, G(p11) + 0.04f), V(p01, G(p01) + 0.04f), 0.7f);
                    DrivewayPieces++;
                }
            }
            return true;
        }

        static bool NearAnyRoad(Vector2 p, float within)
        {
            if (!roads.TryGetValue(Key(p), out var l)) return false;
            foreach (var (a, b, w, hw) in l)
                if (hw != "footway" && hw != "path" && SegDist(p, a, b, out _) < within + w * 0.5f) return true;
            return false;
        }

        static void UpQuad(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float s = 0.5f)
        {
            if (Vector3.Cross(b - a, c - a).y < 0) { var t = b; b = d; d = t; }
            mb.Quad(m, a, b, c, d, new Vector2(a.x, a.z) * s, new Vector2(b.x, b.z) * s, new Vector2(c.x, c.z) * s, new Vector2(d.x, d.z) * s);
        }
    }
}
