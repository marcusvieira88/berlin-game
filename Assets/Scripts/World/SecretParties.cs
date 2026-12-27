using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Five secret parties for the last day: people who decided to spend it dancing. Two are in cellars: the BUNKER is
    /// reached through a street door, a ground-floor hallway, an inside stair and the Keller corridor with its cages; the
    /// jazz cellar by a stair down beside the building, through a hole in the ground. Three are on roofs: a street door,
    /// a hallway and a switchback stairwell up through the building to a roof exit that opens onto a wooden deck.
    /// Each has its own theme, decoration, lights and synthesized music. None of them is on the map: you find them by
    /// the music you hear from the street, a coloured light, a sticker.
    ///
    /// The buildings were drawn once from the eligible ones (peninsula, apartments / residential / industrial, away from
    /// home, the factories, the shops, the care home and Tunnelstraße) with seed <see cref="Seed"/>, and are fixed here
    /// so every run has the same five. The people and their boats are in Gameplay/PartyCast.cs.
    /// </summary>
    public static class SecretParties
    {
        public const int Seed = 30;

        public class Venue
        {
            public string Key, Name;
            public long Building;
            public bool Basement;
            public Vector2 O, X, Z;               // local frame: X along the building side, Z out of the building
            public float G;                       // street level at the entrance
            public float FloorY;                  // the party floor (world y)
            public Rect Area;                     // the party floor in the local frame (x = X, y = Z)
            public Rect Shaft;                    // cellars: the open stair shaft (local)
            public Vector2 BuildingCentre;
            public Color Accent;
            public readonly List<(Vector3 pos, float yaw, bool sit)> Spots = new List<(Vector3, float, bool)>();
            public Vector3 KeeperPos; public float KeeperYaw; public bool KeeperSits;
            public Vector3 Entrance;              // where you step onto the stairs (street level)
            public Vector3 ShotPos, ShotLook;
            public AudioSource Music;
            public Transform Root;
            // the street door (BUNKER and the roof parties): DoorL is the door centre in the local frame, on the facade
            public bool HasDoor; public Vector2 DoorL; public StreetDoor Door;
            public readonly List<Rect> Dry = new List<Rect>();           // cellars: the dry parts (local), below street level
            public readonly Dictionary<string, (Vector3 min, Vector3 max)> Clue = new Dictionary<string, (Vector3, Vector3)>();   // puzzle props (local boxes)
            /// <summary>World point from door-local coordinates (x along the facade, z out of the building, 0 = the door).</summary>
            public Vector3 DW(float x, float y, float z) => W(DoorL.x + x, y, DoorL.y + z);
            public Vector3 DL(float x, float y, float z) => new Vector3(DoorL.x + x, y, DoorL.y + z);
            public Matrix4x4 DoorFrame => Frame * Matrix4x4.Translate(new Vector3(DoorL.x, 0, DoorL.y));

            public Vector3 W(float x, float y, float z) => new Vector3(O.x + X.x * x + Z.x * z, y, O.y + X.y * x + Z.y * z);
            public float Yaw(float dx, float dz) { var w = X * dx + Z * dz; return Mathf.Atan2(w.x, w.y) * Mathf.Rad2Deg; }
            public Matrix4x4 Frame => Matrix4x4.TRS(new Vector3(O.x, 0, O.y), Quaternion.LookRotation(new Vector3(Z.x, 0, Z.y), Vector3.up), Vector3.one);
            public Vector2 Local(Vector3 p) { var d = new Vector2(p.x - O.x, p.z - O.y); return new Vector2(Vector2.Dot(d, X), Vector2.Dot(d, Z)); }
            public Vector3 Centre => W(Area.center.x, FloorY, Area.center.y);
        }

        public static readonly List<Venue> Venues = new List<Venue>();
        /// <summary>Extra views for the capture: the street doors, the stairwells, the Keller corridor.</summary>
        public static readonly List<(string name, Vector3 pos, Vector3 look)> Shots = new List<(string, Vector3, Vector3)>();

        // drawn with seed 30 from the eligible buildings, then fixed
        static readonly (long id, string key, bool basement)[] Picks =
        {
            (141612840, "techno", true),    // the pink late-1990s block on the Rummelsburger See: a bunker cellar at its north end
            (246426286, "jazz", true),      // Alt-Stralau 32C: a vaulted jazz cellar
            (141612841, "disco", false),    // Alt-Stralau 28-30: a disco on the roof
            (32841188, "samba", false),     // Alt-Stralau 21-21A: a samba carnival on the roof
            (35585038, "gala", false),      // Dora-Benjamin-Park 6: a 1920s gala on the roof
        };

        static WorldBuilder world;
        static Transform root;

        public static bool IsPartyBuilding(long id) { foreach (var p in Picks) if (p.id == id) return true; return false; }
        public static Venue Find(string key) => Venues.Find(v => v.Key == key);

        /// <summary>Inside one of the cellars (the room, the corridor, the stairs), below street level.</summary>
        public static bool InBasement(Vector3 p)
        {
            foreach (var v in Venues)
            {
                if (!v.Basement || p.y > v.G - 0.1f) continue;
                var l = v.Local(p);
                foreach (var r in v.Dry) if (Grow(r, 0.35f).Contains(l)) return true;
            }
            return false;
        }
        /// <summary>The party whose floor you are standing on (in the room, at most a couple of metres above its floor), or null.</summary>
        public static Venue PartyAt(Vector3 p)
        {
            foreach (var v in Venues)
            {
                if (p.y < v.FloorY - 0.6f || p.y > v.FloorY + 2.2f) continue;
                if (Grow(v.Area, 0.5f).Contains(v.Local(p))) return v;
            }
            return null;
        }
        static Rect Grow(Rect r, float m) => Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m);

        // ================================================================== street doors
        // Planned before the buildings are built, so the facade can leave the opening (Facades.Walls asks Opening) and
        // the roof and the stilt soffit a hole over the stairwell (RoofPieces). The door goes on the facade edge nearest
        // the hint, at the hint.
        static readonly (long id, Vector2 near)[] DoorHints =
        {
            (141612840, new Vector2(321.6f, 279.0f)),    // BUNKER: the north end, on the Flaschenkai promenade
            (141612841, new Vector2(396.6f, -164.4f)),   // disco: the side towards Alt-Stralau
            (32841188, new Vector2(216.8f, -87.2f)),     // samba: the Alt-Stralau side
            (35585038, new Vector2(-131.4f, 99.7f)),     // gala: Dora-Benjamin-Park, between two of the stilts
        };
        public const float DoorHalf = 0.65f, DoorTop = 2.3f;
        // the roof stairwell, door-local: hallway z -2.2..0, core x -1.45..1.45 from z CoreFront back, landings 1.2 deep
        public const float CoreFront = -2.4f, CoreHalf = 1.45f, CoreWall = 0.2f, Landing = 1.2f, StepRun = 0.27f;

        public class StreetDoor
        {
            public long Building; public bool Roof, Stilts;
            public Vector2 A, B, Mid, Out;            // the facade edge, the door centre on it, outward
            public float G;                            // street level (the hallway floor)
            public float R, D;                         // roof surface, deck floor
            public int Flights, Steps; public float Rise, CoreBack;
            public Vector2 X => new Vector2(Out.y, -Out.x);
            public Vector2 Local(Vector2 q) { var d = q - Mid; return new Vector2(Vector2.Dot(d, X), Vector2.Dot(d, Out)); }
            public Vector2 World(float x, float z) => Mid + X * x + Out * z;
        }
        public static readonly Dictionary<long, StreetDoor> Doors = new Dictionary<long, StreetDoor>();

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f));
            return (p - (a + ab * t)).magnitude;
        }

        public static void Plan(WorldData data, System.Func<float, float, float> groundAt)
        {
            Doors.Clear();
            foreach (var (id, near) in DoorHints)
            {
                BuildingData bd = null;
                foreach (var b in data.buildings) if (b.id == id) { bd = b; break; }
                if (bd == null) continue;
                bool roof = true; foreach (var pk in Picks) if (pk.id == id) roof = !pk.basement;
                var poly = WorldBuilder.Poly(bd.p);
                int n = poly.Count; float best = float.MaxValue; Vector2 A = default, B = default;
                for (int k = 0; k < n; k++)
                {
                    Vector2 a = poly[k], b = poly[(k + 1) % n];
                    if ((b - a).magnitude < 2f * DoorHalf + 0.8f) continue;
                    float dd = SegDist(near, a, b);
                    if (dd < best) { best = dd; A = a; B = b; }
                }
                if (best == float.MaxValue) { Debug.LogWarning($"[parties] {id}: no facade edge for a door"); continue; }
                var sd = new StreetDoor { Building = id, Roof = roof, A = A, B = B };
                Vector2 dir = (B - A).normalized; float L = (B - A).magnitude;
                float t = Mathf.Clamp(Vector2.Dot(near - A, dir), DoorHalf + 0.3f, L - DoorHalf - 0.3f);
                sd.Mid = A + dir * t;
                var nrm = new Vector2(dir.y, -dir.x);
                if (Triangulator.PointInPolygon(sd.Mid + nrm * 0.3f, poly)) nrm = -nrm;
                sd.Out = nrm;
                // street level: the pavement outside and the ground under the hallway, whichever is higher
                float g = float.MinValue;
                foreach (var (x, z) in new[] { (0f, 1f), (0f, 0.3f), (-1f, -0.5f), (1f, -0.5f), (0f, -1.5f), (-1.5f, -2.5f), (1.5f, -2.5f), (0f, -3f), (-1.5f, -5f), (1.5f, -5f), (-1.5f, -7f), (1.5f, -7f) })
                { var q = sd.World(x, z); g = Mathf.Max(g, groundAt(q.x, q.y)); }
                sd.G = g + 0.03f;
                if (roof && Facades.TryGet(id, out var f))
                {
                    // the flat roof as Facades.Build makes it
                    float baseY = float.MaxValue; foreach (var q in poly) baseY = Mathf.Min(baseY, groundAt(q.x, q.y));
                    baseY = Mathf.Max(baseY, data.terrain.landY - 1.2f) - 0.4f;
                    float sh = f.storeyH > 0 ? f.storeyH : 3f;
                    sd.R = baseY + 0.4f + Mathf.Max(1, f.storeys) * sh + 0.12f;
                    sd.D = sd.R + 0.22f;
                    sd.Stilts = f.stilts && f.storeys > 1;
                    // an odd number of flights: the last one ends on the back landing, at the roof exit
                    float H = sd.D - sd.G;
                    int fl = Mathf.CeilToInt(H / 1.55f); if (fl % 2 == 0) fl++;
                    sd.Flights = fl;
                    sd.Steps = Mathf.CeilToInt(H / fl / 0.19f);
                    sd.Rise = H / fl / sd.Steps;
                    sd.CoreBack = CoreFront - 2f * Landing - sd.Steps * StepRun;
                }
                Doors[id] = sd;
            }
        }

        /// <summary>The street door cut into this facade edge, if there is one (0..1 along a→b, top in world y).</summary>
        public static bool Opening(long building, Vector2 a, Vector2 b, out float t0, out float t1, out float top)
        {
            t0 = t1 = top = 0;
            if (!Doors.TryGetValue(building, out var d)) return false;
            bool same = ((d.A - a).sqrMagnitude < 0.01f && (d.B - b).sqrMagnitude < 0.01f) || ((d.B - a).sqrMagnitude < 0.01f && (d.A - b).sqrMagnitude < 0.01f);
            if (!same) return false;
            var ab = b - a; float L2 = ab.sqrMagnitude;
            float tc = Vector2.Dot(d.Mid - a, ab) / L2, h = DoorHalf / Mathf.Sqrt(L2);
            t0 = tc - h; t1 = tc + h; top = d.G + DoorTop;
            return true;
        }

        /// <summary>The roof (or the soffit over stilts) of a party building, with a hole where the stairwell comes up.</summary>
        public static List<List<Vector2>> RoofPieces(long building, List<Vector2> poly)
        {
            var all = new List<List<Vector2>>();
            if (!Doors.TryGetValue(building, out var d) || !d.Roof) { all.Add(poly); return all; }
            float x0 = -CoreHalf - CoreWall, x1 = CoreHalf + CoreWall, z0 = d.CoreBack - CoreWall, z1 = CoreFront + CoreWall;
            float LX(Vector2 q) => d.Local(q).x; float LZ(Vector2 q) => d.Local(q).y;
            var regions = new List<System.Func<Vector2, float>[]>
            {
                new System.Func<Vector2, float>[] { q => x0 - LX(q) },
                new System.Func<Vector2, float>[] { q => LX(q) - x1 },
                new System.Func<Vector2, float>[] { q => LX(q) - x0, q => x1 - LX(q), q => LZ(q) - z1 },
                new System.Func<Vector2, float>[] { q => LX(q) - x0, q => x1 - LX(q), q => z0 - LZ(q) },
            };
            foreach (var r in regions)
            {
                var p = poly;
                foreach (var f in r) p = Clip(p, f);
                var clean = new List<Vector2>();
                foreach (var q in p) if (clean.Count == 0 || (clean[clean.Count - 1] - q).sqrMagnitude > 1e-4f) clean.Add(q);
                while (clean.Count > 1 && (clean[0] - clean[clean.Count - 1]).sqrMagnitude < 1e-4f) clean.RemoveAt(clean.Count - 1);
                if (clean.Count >= 3 && Mathf.Abs(Triangulator.SignedArea(clean)) > 0.01f) all.Add(clean);
            }
            return all;
        }

        static List<Vector2> Clip(List<Vector2> p, System.Func<Vector2, float> f)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                float fa = f(a), fb = f(b);
                if (fa >= 0) o.Add(a);
                if ((fa >= 0) != (fb >= 0)) o.Add(a + (b - a) * (fa / (fa - fb)));
            }
            return o;
        }

        /// <summary>The rules the five were drawn by (kept so a changed map can't silently move a party somewhere silly).</summary>
        public static bool Eligible(BuildingData bd, Vector2 c)
        {
            if (bd.type != "apartments" && bd.type != "residential" && bd.type != "industrial") return false;
            if (c.x < -250 || c.x > 700 || c.y < -350 || c.y > 700) return false;
            if (c.magnitude < 80f) return false;                                          // home
            if (c.x > 600f && c.y < -100f) return false;                                  // Tunnelstraße
            if (Factories.Handles(bd.id)) return false;
            foreach (var s in Shops.All) if (s.building == bd.id || Vector2.Distance(s.c, c) < 30f) return false;
            return true;
        }

        public static void Build(WorldBuilder w, Transform parent)
        {
            world = w;
            Venues.Clear();
            Shots.Clear();
            root = new GameObject("Secret parties").transform;
            root.SetParent(parent, false);
            Physics.SyncTransforms();
            var byId = new Dictionary<long, BuildingData>();
            foreach (var bd in w.Data.buildings) byId[bd.id] = bd;
            int i = 0;
            foreach (var (id, key, basement) in Picks)
            {
                if (!byId.TryGetValue(id, out var bd)) { Debug.LogWarning($"[parties] building {id} missing"); continue; }
                var poly = WorldBuilder.Poly(bd.p);
                Vector2 c = Vector2.zero; foreach (var q in poly) c += q; c /= poly.Count;
                if (!Eligible(bd, c)) Debug.LogWarning($"[parties] {id} no longer eligible, kept anyway");
                var v = new Venue { Key = key, Building = id, Basement = basement, BuildingCentre = c };
                v.Root = new GameObject("Party " + key).transform;
                v.Root.SetParent(root, false);
                try
                {
                    bool ok = key == "techno" ? Bunker(v, poly) : basement ? Cellar(v, poly) : RoofDeck(v, poly);
                    if (!ok) { Debug.LogWarning($"[parties] no room for the {key} party at {id}"); Object.Destroy(v.Root.gameObject); continue; }
                    Decorate(v);
                    v.Music = PartyMusic.Attach(v, i++);
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[parties] building the {key} party failed: {e}");
                    Object.Destroy(v.Root.gameObject);
                    continue;
                }
                Venues.Add(v);
                Debug.Log($"[parties] {key} at {id} ({(basement ? "cellar" : "roof")}) floor {v.FloorY:0.0} centre {v.Centre}");
            }
            root.gameObject.AddComponent<PartyLights>();
        }

        // ================================================================== materials
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Material Glow(Color c, float i = 2f) { string k = "g" + c + i; if (!mats.TryGetValue(k, out var m)) mats[k] = m = Mats.Emissive(c, i); return m; }
        static Material Col(Color c, float gloss = 0.3f) => Mats.Colored(c, gloss);
        static Material Shiny(Color c, float metal = 0.9f) => Mats.Metallic(c, 0.8f, metal);
        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        // ================================================================== frames and clearance
        static (Vector2 c, Vector2 u, float L, float W) box;

        static void SetSide(Venue v, Vector2 n, float half, float along)
        {
            v.Z = n.normalized;
            v.X = new Vector2(v.Z.y, -v.Z.x);
            v.O = box.c + v.Z * half + v.X * along;
        }

        /// <summary>Nothing solid (but the ground) in this local box?</summary>
        static bool Clear(Venue v, float x0, float x1, float z0, float z1, float y0, float y1)
        {
            var c = v.W((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
            var half = new Vector3(Mathf.Abs(x1 - x0) / 2, Mathf.Abs(y1 - y0) / 2, Mathf.Abs(z1 - z0) / 2);
            var rot = Quaternion.LookRotation(new Vector3(v.Z.x, 0, v.Z.y));
            foreach (var col in Physics.OverlapBox(c, half, rot, ~0, QueryTriggerInteraction.Ignore))
                if (!(col is TerrainCollider)) return false;
            return true;
        }

        static IEnumerable<(Vector2 n, float half, float along)> Sides(bool longFirst)
        {
            var u = box.u; var vv = new Vector2(-u.y, u.x);
            var list = new List<(Vector2, float, float)>();
            foreach (var along in new[] { 0f, 4f, -4f, 8f, -8f })
            {
                if (longFirst) { list.Add((vv, box.W, along)); list.Add((-vv, box.W, along)); }
                list.Add((u, box.L, along)); list.Add((-u, box.L, along));
                if (!longFirst) { list.Add((vv, box.W, along)); list.Add((-vv, box.W, along)); }
            }
            foreach (var s in list) yield return s;
        }

        // ================================================================== cellars
        // local: the cellar room X -7..7, Z -11..0.9 (under the building), the stair shaft beside the building wall
        // X -2.6..3.4, Z 1.2..2.6, sixteen steps down along +X, a door at the bottom into the room
        const float RoomX = 7f, RoomZ0 = -11f, RoomZ1 = 0.9f, ShaftX0 = -2.6f, ShaftX1 = 3.4f, ShaftZ0 = 1.2f, ShaftZ1 = 2.6f, Depth = 3.2f;

        static bool Cellar(Venue v, List<Vector2> poly)
        {
            box = Roofs.Box(poly);
            bool found = false;
            foreach (var (n, half, along) in Sides(false))
            {
                if (Mathf.Abs(along) > (n == box.u || n == -box.u ? box.W : box.L) - 4f) continue;
                SetSide(v, n, half + 0.6f, along);
                v.G = world.GroundAt(v.O.x, v.O.y);
                if (Clear(v, -4.2f, 4.0f, 0.9f, 3.2f, v.G + 0.25f, v.G + 3f)) { found = true; break; }
            }
            if (!found)
            {
                Debug.LogWarning($"[parties] {v.Key}: no clear side for the cellar stair, using the first");
                foreach (var (n, half, along) in Sides(false)) { SetSide(v, n, half + 0.6f, along); break; }
            }
            float G = v.G = Mathf.Max(world.GroundAt(v.W(-3, 0, 2).x, v.W(-3, 0, 2).z), world.GroundAt(v.W(3, 0, 2).x, v.W(3, 0, 2).z), v.G);
            float F = v.FloorY = G - Depth;
            v.Area = Rect.MinMaxRect(-RoomX, RoomZ0, RoomX, RoomZ1);
            v.Shaft = Rect.MinMaxRect(ShaftX0, ShaftZ0, ShaftX1, ShaftZ1);
            v.Dry.Add(v.Area); v.Dry.Add(v.Shaft);
            v.Entrance = v.W(-3.3f, G, 1.9f);

            var mb = new MeshBuilder { Transform = v.Frame };
            var concrete = Mats.Concrete; var dark = Mats.ConcreteDark;
            float ceil = G - 0.35f, top = G + 1.0f;
            // floor, ceiling, room walls
            mb.Box(dark, new Vector3(-RoomX - 0.3f, F - 0.3f, RoomZ0 - 0.3f), new Vector3(RoomX + 0.3f, F, RoomZ1 + 0.3f), 0.4f);
            mb.Box(concrete, new Vector3(-RoomX - 0.3f, ceil, RoomZ0 - 0.3f), new Vector3(RoomX + 0.3f, ceil + 0.2f, RoomZ1 + 0.3f), 0.4f);
            mb.Box(concrete, new Vector3(-RoomX - 0.3f, F, RoomZ0 - 0.3f), new Vector3(-RoomX, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(RoomX, F, RoomZ0 - 0.3f), new Vector3(RoomX + 0.3f, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(-RoomX, F, RoomZ0 - 0.3f), new Vector3(RoomX, ceil, RoomZ0));
            // the wall between room and shaft, with the door at the bottom of the stairs (X 2.3..3.3); above ground
            // along the shaft it is the parapet
            float dx0 = 2.35f, dx1 = 3.3f, dTop = F + 2.2f;
            mb.Box(concrete, new Vector3(-RoomX, F, RoomZ1), new Vector3(dx0, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(dx1, F, RoomZ1), new Vector3(RoomX, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(dx0, dTop, RoomZ1), new Vector3(dx1, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(ShaftX0, ceil, RoomZ1), new Vector3(ShaftX1 + 0.3f, top, RoomZ1 + 0.3f));
            // shaft: outer wall, far end, the stair, the landings
            mb.Box(concrete, new Vector3(ShaftX0, F - 0.3f, ShaftZ1), new Vector3(ShaftX1 + 0.3f, top, ShaftZ1 + 0.3f));
            mb.Box(concrete, new Vector3(ShaftX1, F - 0.3f, RoomZ1), new Vector3(ShaftX1 + 0.3f, top, ShaftZ1));
            mb.Box(Mats.Metal, new Vector3(ShaftX0, top, RoomZ1 - 0.02f), new Vector3(ShaftX1 + 0.32f, top + 0.06f, RoomZ1 + 0.32f));   // steel coping
            mb.Box(Mats.Metal, new Vector3(ShaftX0, top, ShaftZ1 - 0.02f), new Vector3(ShaftX1 + 0.32f, top + 0.06f, ShaftZ1 + 0.32f));
            mb.Box(concrete, new Vector3(-3.9f, G - 0.4f, RoomZ1), new Vector3(ShaftX0, G + 0.03f, ShaftZ1 + 0.3f));              // top landing
            const int N = 16;
            float run = (2.2f - ShaftX0) / N, rise = Depth / N;
            for (int k = 0; k < N; k++)
                mb.Box(concrete, new Vector3(ShaftX0 + k * run, F - 0.3f, ShaftZ0), new Vector3(ShaftX0 + (k + 1) * run, G - rise * (k + 1), ShaftZ1));
            mb.Box(concrete, new Vector3(2.2f, F - 0.3f, ShaftZ0), new Vector3(ShaftX1, F, ShaftZ1));
            // a handrail down the outer wall
            for (int k = 0; k <= 4; k++)
            {
                float x = Mathf.Lerp(ShaftX0 + 0.2f, 2.1f, k / 4f), y = Mathf.Lerp(G, F, (x - ShaftX0) / (2.2f - ShaftX0)) + 0.9f;
                mb.Box(Mats.Metal, new Vector3(x - 0.02f, y - 0.1f, ShaftZ1 - 0.12f), new Vector3(x + 0.02f, y, ShaftZ1));
            }
            mb.Build("Cellar " + v.Key, v.Root, true);

            // the paving round the shaft, over the hole in the ground
            Holes(v, G + 0.05f, poly, false);

            // a door leaf standing open into the room, a heavy curtain in the doorway (walk through it)
            var deco = new MeshBuilder { Transform = v.Frame };
            deco.Box(Mats.DoorWood, new Vector3(dx0 - 0.05f, F, RoomZ1 - 0.95f), new Vector3(dx0, dTop - 0.05f, RoomZ1));
            var velvet = Col(Color.Lerp(Color.black, Accent(v.Key), 0.35f), 0.15f);
            for (int k = 0; k < 6; k++)
            {
                float x = Mathf.Lerp(dx0 + 0.02f, dx1 - 0.02f, (k + 0.5f) / 6f);
                deco.Box(velvet, new Vector3(x - 0.075f, F + 0.05f, RoomZ1 + 0.12f + (k % 2) * 0.03f), new Vector3(x + 0.075f, dTop, RoomZ1 + 0.16f + (k % 2) * 0.03f));
            }
            deco.Build("Cellar door " + v.Key, v.Root, false);

            // the water plane of the Spree must not show inside while the cellar is dry
            var mask = new MeshBuilder();
            var mm = new Material(Resources.Load<Shader>("Shaders/PartyDepthMask") ?? Shader.Find("Hidden/Internal-Colored")) { renderQueue = 2999 };
            Vector3 a = v.W(-RoomX - 1.2f, 0, RoomZ0 - 1.2f), b = v.W(RoomX + 1.2f, 0, RoomZ0 - 1.2f), c2 = v.W(RoomX + 1.2f, 0, ShaftZ1 + 1.2f), d = v.W(-RoomX - 1.2f, 0, ShaftZ1 + 1.2f);
            UpQuad(mask, mm, a, b, c2, d);
            var mgo = mask.Build("Dry cellar " + v.Key, v.Root, false);
            mgo.isStatic = false;
            var mr = mgo.GetComponent<MeshRenderer>(); if (mr) { mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; }
            var inner = new MeshBuilder();
            UpQuad(inner, Mats.InteriorWater, a, b, c2, d);
            var igo = inner.Build("Cellar water " + v.Key, v.Root, false);
            igo.isStatic = false;
            var dry = v.Root.gameObject.AddComponent<DryCellar>();
            dry.Mask = mgo.transform; dry.Water = igo.transform; dry.Ceiling = ceil - 0.03f; dry.Street = G;

            // lamp over the shaft in the party colour (a bulb on a post), and the room light
            var post = new MeshBuilder { Transform = v.Frame };
            post.Box(Mats.Metal, new Vector3(ShaftX1 + 0.1f, top, ShaftZ1 + 0.1f), new Vector3(ShaftX1 + 0.2f, G + 2.4f, ShaftZ1 + 0.2f));
            post.Box(Mats.Metal, new Vector3(ShaftX1 - 0.4f, G + 2.4f, ShaftZ1 + 0.1f), new Vector3(ShaftX1 + 0.2f, G + 2.46f, ShaftZ1 + 0.2f));
            post.Box(Glow(Accent(v.Key), 2.5f), new Vector3(ShaftX1 - 0.4f, G + 2.24f, ShaftZ1 + 0.06f), new Vector3(ShaftX1 - 0.16f, G + 2.4f, ShaftZ1 + 0.24f));
            post.Build("Shaft lamp " + v.Key, v.Root, false);
            Lamp(v.Root, v.W(ShaftX1 - 0.3f, G + 2.1f, ShaftZ1 + 0.15f), Accent(v.Key), 1.6f, 6f);
            Lamp(v.Root, v.W(1.0f, G - 1.0f, 1.9f), Accent(v.Key), 1.2f, 5f);

            v.ShotPos = v.W(RoomX - 0.8f, F + 1.75f, RoomZ1 - 0.8f);
            v.ShotLook = v.W(-2f, F + 0.9f, RoomZ0 + 2.5f);
            return true;
        }

        static void UpQuad(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (Vector3.Cross(b - a, c - a).y < 0) { var t = b; b = d; d = t; }
            mb.Quad(m, a, b, c, d, 0.25f);
        }

        /// <summary>
        /// Cuts the ground open over the stair shaft (the terrain collider and the drawn ground) and lays paving over
        /// the rest of the cut cells, so the hole is exactly the shaft.
        /// </summary>
        static void Holes(Venue v, float paveTop, List<Vector2> poly, bool paveInside)
        {
            float G = paveTop - 0.05f;
            var sh = v.Shaft;
            var t = world.Terrain; if (t == null) return;
            var td = t.terrainData;
            int res = td.holesResolution;
            Vector3 tp = t.transform.position, size = td.size;
            float cx = size.x / res, cz = size.z / res;
            float xMin = float.MaxValue, xMax = float.MinValue, zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var p in new[] { v.W(sh.xMin, 0, sh.yMin), v.W(sh.xMax, 0, sh.yMin), v.W(sh.xMax, 0, sh.yMax), v.W(sh.xMin, 0, sh.yMax) })
            { xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x); zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z); }
            int i0 = Mathf.Clamp(Mathf.FloorToInt((xMin - tp.x) / cx), 0, res - 1), i1 = Mathf.Clamp(Mathf.FloorToInt((xMax - tp.x) / cx), 0, res - 1);
            int j0 = Mathf.Clamp(Mathf.FloorToInt((zMin - tp.z) / cz), 0, res - 1), j1 = Mathf.Clamp(Mathf.FloorToInt((zMax - tp.z) / cz), 0, res - 1);
            var holes = new bool[j1 - j0 + 1, i1 - i0 + 1];          // false = hole
            td.SetHoles(i0, j0, holes);

            // paving: world-aligned strips over the cut cells, leaving out the shaft and the building
            float x0 = tp.x + i0 * cx, x1 = tp.x + (i1 + 1) * cx, z0 = tp.z + j0 * cz, z1 = tp.z + (j1 + 1) * cz;
            var pave = new MeshBuilder();
            var mat = Mats.Sidewalk;
            const float s = 0.2f;
            int nx = Mathf.CeilToInt((x1 - x0) / s), nz = Mathf.CeilToInt((z1 - z0) / s);
            var shaft = Rect.MinMaxRect(sh.xMin + 0.05f, sh.yMin + 0.05f, sh.xMax - 0.05f, sh.yMax - 0.05f);
            for (int j = 0; j < nz; j++)
            {
                int start = -1;
                for (int i = 0; i <= nx; i++)
                {
                    bool solid = false;
                    if (i < nx)
                    {
                        var q = new Vector3(x0 + (i + 0.5f) * s, 0, z0 + (j + 0.5f) * s);
                        solid = !shaft.Contains(v.Local(q)) && (paveInside || !Triangulator.PointInPolygon(new Vector2(q.x, q.z), poly));
                    }
                    if (solid && start < 0) start = i;
                    if (!solid && start >= 0)
                    {
                        pave.Box(mat, new Vector3(x0 + start * s, G - 0.3f, z0 + j * s), new Vector3(x0 + i * s, paveTop, z0 + (j + 1) * s), 0.5f);
                        start = -1;
                    }
                }
            }
            pave.Build("Cellar paving " + v.Key, v.Root, true);
        }

        // ================================================================== the BUNKER: street door, hallway, stair down, Keller corridor
        // The club room keeps the old cellar's local frame (X -7..7, Z -11..0.9). The street door is at local (-3, 18.8),
        // on the facade; everything between is built door-local (x along the facade, z out of it): the hallway with the
        // mailboxes (z -2.8..0), the stair straight down (x -0.75..0.75, sixteen steps to z -7.28), the Keller corridor
        // (x -0.9..0.9) with cellar cages on both sides, and at its end the curtain into the club.
        const float BDx = -3f, BDz = 18.8f, BStairTop = -2.8f, BRun = 0.28f;
        const int BSteps = 16;
        const float BStairBot = BStairTop - BSteps * BRun;          // -7.28
        const float BCorr0 = RoomZ1 - BDz;                           // -17.9: the club's north wall

        static void DoorFrameFor(Venue v, StreetDoor sd, Vector2 doorL)
        {
            v.Door = sd; v.HasDoor = true; v.DoorL = doorL;
            v.Z = sd.Out; v.X = new Vector2(v.Z.y, -v.Z.x);
            v.O = sd.Mid - v.X * doorL.x - v.Z * doorL.y;
            v.Entrance = v.DW(0, sd.G, 1.0f);
        }

        static bool Bunker(Venue v, List<Vector2> poly)
        {
            if (!Doors.TryGetValue(v.Building, out var sd)) { Debug.LogWarning("[parties] the BUNKER has no street door"); return false; }
            DoorFrameFor(v, sd, new Vector2(BDx, BDz));
            float G = v.G = sd.G, F = v.FloorY = G - Depth, ceil = G - 0.35f;
            v.Area = Rect.MinMaxRect(-RoomX, RoomZ0, RoomX, RoomZ1);
            v.Shaft = Rect.MinMaxRect(BDx - 0.75f, BDz + BStairBot, BDx + 0.75f, BDz + BStairTop);
            v.Dry.Add(v.Area);
            v.Dry.Add(Rect.MinMaxRect(BDx - 4.1f, RoomZ1, BDx + 4.1f, BDz + BStairBot + 0.3f));     // corridor and cages
            v.Dry.Add(v.Shaft);
            var concrete = Mats.Concrete; var dark = Mats.ConcreteDark;

            // ---------------------------------------------------------------- the club room (club-local)
            var mb = new MeshBuilder { Transform = v.Frame };
            mb.Box(dark, new Vector3(-RoomX - 0.3f, F - 0.3f, RoomZ0 - 0.3f), new Vector3(RoomX + 0.3f, F, RoomZ1 + 0.3f), 0.4f);
            mb.Box(concrete, new Vector3(-RoomX - 0.3f, ceil, RoomZ0 - 0.3f), new Vector3(RoomX + 0.3f, ceil + 0.2f, RoomZ1 + 0.3f), 0.4f);
            mb.Box(concrete, new Vector3(-RoomX - 0.3f, F, RoomZ0 - 0.3f), new Vector3(-RoomX, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(RoomX, F, RoomZ0 - 0.3f), new Vector3(RoomX + 0.3f, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(-RoomX, F, RoomZ0 - 0.3f), new Vector3(RoomX, ceil, RoomZ0));
            float dx0 = BDx - 0.5f, dx1 = BDx + 0.5f, dTop = F + 2.2f;
            mb.Box(concrete, new Vector3(-RoomX, F, RoomZ1), new Vector3(dx0, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(dx1, F, RoomZ1), new Vector3(RoomX, ceil, RoomZ1 + 0.3f));
            mb.Box(concrete, new Vector3(dx0, dTop, RoomZ1), new Vector3(dx1, ceil, RoomZ1 + 0.3f));
            mb.Build("Cellar " + v.Key, v.Root, true);
            var deco = new MeshBuilder { Transform = v.Frame };
            deco.Box(Mats.DoorWood, new Vector3(dx0 - 0.05f, F, RoomZ1 - 0.95f), new Vector3(dx0, dTop - 0.05f, RoomZ1));
            var velvet = Col(Color.Lerp(Color.black, Accent(v.Key), 0.35f), 0.15f);
            for (int k = 0; k < 6; k++)
            {
                float x = Mathf.Lerp(dx0 + 0.02f, dx1 - 0.02f, (k + 0.5f) / 6f);
                deco.Box(velvet, new Vector3(x - 0.075f, F + 0.05f, RoomZ1 + 0.12f + (k % 2) * 0.03f), new Vector3(x + 0.075f, dTop, RoomZ1 + 0.16f + (k % 2) * 0.03f));
            }
            deco.Build("Cellar door " + v.Key, v.Root, false);

            // ---------------------------------------------------------------- door-local: corridor, cages, stair
            var b = new MeshBuilder { Transform = v.DoorFrame };
            float zs = BStairBot;
            b.Box(dark, new Vector3(-4.1f, F - 0.3f, BCorr0), new Vector3(4.1f, F, zs + 0.3f), 0.4f);
            b.Box(concrete, new Vector3(-4.1f, ceil, BCorr0 + 0.3f), new Vector3(4.1f, ceil + 0.2f, zs), 0.4f);
            b.Box(concrete, new Vector3(-4.1f, F - 0.3f, BCorr0 + 0.3f), new Vector3(-3.8f, ceil, zs + 0.3f));
            b.Box(concrete, new Vector3(3.8f, F - 0.3f, BCorr0 + 0.3f), new Vector3(4.1f, ceil, zs + 0.3f));
            b.Box(concrete, new Vector3(-4.1f, F - 0.3f, zs), new Vector3(-0.95f, ceil, zs + 0.3f));
            b.Box(concrete, new Vector3(0.95f, F - 0.3f, zs), new Vector3(4.1f, ceil, zs + 0.3f));
            b.Box(concrete, new Vector3(-0.95f, ceil, zs - 0.2f), new Vector3(0.95f, G + 2.75f, zs));                 // over the stair foot
            b.Box(concrete, new Vector3(-0.95f, F - 0.3f, zs), new Vector3(-0.75f, G + 2.75f, BStairTop));             // stair walls
            b.Box(concrete, new Vector3(0.75f, F - 0.3f, zs), new Vector3(0.95f, G + 2.75f, BStairTop));
            b.Box(concrete, new Vector3(-0.95f, G + 2.75f, zs - 0.2f), new Vector3(0.95f, G + 2.95f, BStairTop));      // ceiling over the stair
            var hallWall = Col(Hex(0xe8e2d4), 0.15f);
            b.Box(hallWall, new Vector3(-2.0f, G - 0.3f, BStairTop - 0.2f), new Vector3(-0.95f, G + 2.75f, BStairTop));  // the hallway's back wall
            b.Box(hallWall, new Vector3(0.95f, G - 0.3f, BStairTop - 0.2f), new Vector3(2.0f, G + 2.75f, BStairTop));
            float rise = Depth / BSteps;
            var stepM = Col(Hex(0x77736c), 0.3f);
            for (int k = 0; k < BSteps; k++)
                b.Box(stepM, new Vector3(-0.75f, F - 0.3f, BStairTop - (k + 1) * BRun), new Vector3(0.75f, G - rise * (k + 1), BStairTop - k * BRun));
            // a handrail on the left wall
            for (int k = 0; k <= 4; k++)
            {
                float z = Mathf.Lerp(BStairTop - 0.2f, zs + 0.2f, k / 4f), y = Mathf.Lerp(G, F, (BStairTop - z) / (BStairTop - zs)) + 0.9f;
                b.Box(Mats.Metal, new Vector3(-0.75f, y - 0.1f, z - 0.02f), new Vector3(-0.68f, y, z + 0.02f));
            }
            b.Build("Keller " + v.Key, v.Root, true);

            // the cellar cages: slatted fronts along the corridor, plywood between the cages, junk inside
            const float cz0 = -17.3f, cz1 = -8.8f;
            var cage = new MeshBuilder { Transform = v.DoorFrame };
            var slat = Col(Hex(0x9a7a52), 0.2f); var ply = Col(Hex(0xb89a6e), 0.15f);
            foreach (float sx in new[] { -1f, 1f })
            {
                float fx = sx * 0.9f;
                for (float z = cz0; z < cz1 - 0.05f; z += 0.14f)
                    cage.Box(slat, new Vector3(fx - 0.02f, F, z), new Vector3(fx + 0.02f, F + 2.2f, z + 0.08f));
                cage.Box(slat, new Vector3(fx - 0.03f, F + 2.2f, cz0), new Vector3(fx + 0.03f, F + 2.28f, cz1));
                for (int i = 0; i <= 4; i++)
                {
                    float z = Mathf.Lerp(cz0, cz1, i / 4f);
                    cage.Box(ply, new Vector3(Mathf.Min(fx, sx * 3.8f), F, z - 0.015f), new Vector3(Mathf.Max(fx, sx * 3.8f), F + 2.2f, z + 0.015f));
                }
            }
            var carton = Col(Hex(0xa77f52), 0.1f);
            cage.Box(carton, new Vector3(1.4f, F, -16.9f), new Vector3(2.1f, F + 0.5f, -16.2f));
            cage.Box(carton, new Vector3(1.5f, F + 0.5f, -16.8f), new Vector3(2.0f, F + 0.85f, -16.35f));
            cage.Box(carton, new Vector3(-3.4f, F, -12.6f), new Vector3(-2.6f, F + 0.6f, -11.9f));
            cage.Box(Col(Hex(0x3a5a8a), 0.4f), new Vector3(-2.2f, F, -14.6f), new Vector3(-1.4f, F + 0.55f, -14.25f));     // a suitcase
            cage.Box(Col(Hex(0x2a2a2a), 0.4f), new Vector3(2.0f, F + 0.6f, -11.6f), new Vector3(2.05f, F + 0.65f, -9.9f)); // a bike, leaning
            cage.Box(Col(Hex(0x2a2a2a), 0.4f), new Vector3(2.0f, F, -11.5f), new Vector3(2.05f, F + 0.6f, -11.45f));
            cage.Box(Col(Hex(0x2a2a2a), 0.4f), new Vector3(2.0f, F, -10.0f), new Vector3(2.05f, F + 0.6f, -9.95f));
            cage.Build("Keller cages " + v.Key, v.Root, true);
            var cd = new MeshBuilder { Transform = v.DoorFrame };
            for (int i = 0; i < 4; i++)
            {
                float z = Mathf.Lerp(cz0, cz1, (i + 0.5f) / 4f);
                Sign(v, (i + 1).ToString(), v.DL(0.86f, F + 1.95f, z), 270f, Color.white, 0.03f);
                Sign(v, (i + 5).ToString(), v.DL(-0.86f, F + 1.95f, z), 90f, Color.white, 0.03f);
            }
            // bare bulbs, a fuse box in the west niche, the club sign over the curtain
            foreach (float z in new[] { -10f, -15f })
            {
                cd.Box(Mats.Black, new Vector3(-0.02f, ceil - 0.15f, z - 0.02f), new Vector3(0.02f, ceil, z + 0.02f));
                cd.Box(Glow(new Color(1f, 0.85f, 0.6f), 2f), new Vector3(-0.05f, ceil - 0.25f, z - 0.05f), new Vector3(0.05f, ceil - 0.15f, z + 0.05f));
            }
            cd.Box(Col(Hex(0x8e9196), 0.5f), new Vector3(-1.5f, F + 1.3f, -8.4f), new Vector3(-1.2f, F + 1.9f, -7.8f));
            cd.Build("Keller lights " + v.Key, v.Root, false);
            Lamp(v.Root, v.DW(0, ceil - 0.3f, -10f), new Color(1f, 0.85f, 0.6f), 0.9f, 6f);
            AddLight(v, v.DL(0, ceil - 0.3f, -15f), new Color(1f, 0.8f, 0.55f), 0.8f, 5f, PartyLights.Mode.Flicker, 0.07f, 0.4f);
            Sign(v, "BUNKER", v.DL(0, F + 2.45f, BCorr0 + 0.33f), 180f, new Color(1f, 0.1f, 0.1f), 0.05f);
            // Nadja's locker, in the niche at the foot of the stair (PartyCast puts the keypad on it)
            v.Clue["locker"] = (v.DL(1.0f, F, -8.55f), v.DL(1.5f, F + 1.9f, -7.95f));

            // ---------------------------------------------------------------- the hallway and the street door
            Entrance(v, 1.8f, BStairTop, 2.75f);
            Sign(v, "KELLER  -1", v.DL(-1.45f, G + 2.0f, BStairTop + 0.02f), 180f, new Color(0.15f, 0.15f, 0.15f), 0.03f);
            var plate = new MeshBuilder { Transform = v.DoorFrame };
            plate.Box(Col(Hex(0xf2f0e8), 0.3f), new Vector3(-1.85f, G + 1.9f, BStairTop + 0.0f), new Vector3(-1.05f, G + 2.1f, BStairTop + 0.015f));
            plate.Build("Keller sign " + v.Key, v.Root, false);
            Holes(v, G - 0.01f, poly, true);

            // the water plane of the Spree must not show inside while the cellar is dry
            var mask = new MeshBuilder();
            var mm = new Material(Resources.Load<Shader>("Shaders/PartyDepthMask") ?? Shader.Find("Hidden/Internal-Colored")) { renderQueue = 2999 };
            Vector3 a = v.W(-RoomX - 1.2f, 0, RoomZ0 - 1.2f), bb = v.W(RoomX + 1.2f, 0, RoomZ0 - 1.2f), c2 = v.W(RoomX + 1.2f, 0, BDz - 0.3f), d = v.W(-RoomX - 1.2f, 0, BDz - 0.3f);
            UpQuad(mask, mm, a, bb, c2, d);
            var mgo = mask.Build("Dry cellar " + v.Key, v.Root, false);
            mgo.isStatic = false;
            var mr = mgo.GetComponent<MeshRenderer>(); if (mr) { mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; }
            var inner = new MeshBuilder();
            UpQuad(inner, Mats.InteriorWater, a, bb, c2, d);
            var igo = inner.Build("Cellar water " + v.Key, v.Root, false);
            igo.isStatic = false;
            var dry = v.Root.gameObject.AddComponent<DryCellar>();
            dry.Mask = mgo.transform; dry.Water = igo.transform; dry.Ceiling = ceil - 0.03f; dry.Street = G;

            v.ShotPos = v.W(RoomX - 0.8f, F + 1.75f, RoomZ1 - 0.8f);
            v.ShotLook = v.W(-2f, F + 0.9f, RoomZ0 + 2.5f);
            Shots.Add(("party_techno_street_door", v.DW(2.8f, G + 1.7f, 6.5f), v.DW(0, G + 1.3f, 0)));
            Shots.Add(("party_techno_stairwell", v.DW(1.3f, G + 1.7f, -0.7f), v.DW(0, G - 1.4f, -6.2f)));
            Shots.Add(("party_techno_keller_corridor", v.DW(0.2f, F + 1.65f, -7.9f), v.DW(0, F + 1.0f, -17.5f)));
            return true;
        }

        // ================================================================== street door and hallway (all four)
        /// <summary>The door in the facade, the inner wall round it, a hallway (x ±hh, z back..0) with mailboxes and a
        /// light, the bell panel, the coloured lamp over the door. Its back wall is the caller's.</summary>
        static void Entrance(Venue v, float hh, float back, float ch)
        {
            float G = v.G;
            var mb = new MeshBuilder { Transform = v.DoorFrame };
            var wall = Col(Hex(0xe8e2d4), 0.15f); var terrazzo = Col(Hex(0x8d8780), 0.35f);
            mb.Box(terrazzo, new Vector3(-hh - 0.2f, G - 0.3f, back), new Vector3(hh + 0.2f, G + 0.02f, -0.05f), 0.5f);
            mb.Box(Mats.Concrete, new Vector3(-0.95f, G - 0.4f, -0.05f), new Vector3(0.95f, G + 0.02f, 0.45f));         // the doorstep
            mb.Box(wall, new Vector3(-hh - 0.2f, G - 0.3f, -0.25f), new Vector3(-DoorHalf, G + ch, -0.05f));
            mb.Box(wall, new Vector3(DoorHalf, G - 0.3f, -0.25f), new Vector3(hh + 0.2f, G + ch, -0.05f));
            mb.Box(wall, new Vector3(-DoorHalf, G + DoorTop, -0.25f), new Vector3(DoorHalf, G + ch, -0.05f));
            mb.Box(wall, new Vector3(-DoorHalf - 0.12f, G, -0.06f), new Vector3(-DoorHalf, G + DoorTop + 0.12f, 0.02f));   // the reveal
            mb.Box(wall, new Vector3(DoorHalf, G, -0.06f), new Vector3(DoorHalf + 0.12f, G + DoorTop + 0.12f, 0.02f));
            mb.Box(wall, new Vector3(-DoorHalf, G + DoorTop, -0.06f), new Vector3(DoorHalf, G + DoorTop + 0.12f, 0.02f));
            mb.Box(wall, new Vector3(-hh - 0.2f, G - 0.3f, back), new Vector3(-hh, G + ch, -0.25f));
            mb.Box(wall, new Vector3(hh, G - 0.3f, back), new Vector3(hh + 0.2f, G + ch, -0.25f));
            mb.Box(wall, new Vector3(-hh - 0.2f, G + ch, back), new Vector3(hh + 0.2f, G + ch + 0.15f, -0.05f));
            // mailboxes on the left wall
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                {
                    float z = -0.6f - c * 0.42f, y = G + 1.05f + r * 0.17f;
                    mb.Box(Mats.Metal, new Vector3(-hh, y, z - 0.19f), new Vector3(-hh + 0.22f, y + 0.15f, z + 0.19f));
                }
            mb.Build("Hallway " + v.Key, v.Root, true);
            var d = new MeshBuilder { Transform = v.DoorFrame };
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 3; c++)
                {
                    float z = -0.6f - c * 0.42f, y = G + 1.05f + r * 0.17f;
                    d.Box(Mats.Black, new Vector3(-hh + 0.221f, y + 0.09f, z - 0.12f), new Vector3(-hh + 0.226f, y + 0.11f, z + 0.12f));
                }
            d.Box(Glow(new Color(1f, 0.92f, 0.75f), 1.5f), new Vector3(-0.25f, G + ch - 0.06f, back * 0.5f - 0.25f), new Vector3(0.25f, G + ch, back * 0.5f + 0.25f));
            d.Box(Glow(Accent(v.Key), 2.5f), new Vector3(0.9f, G + 2.42f, 0.03f), new Vector3(1.1f, G + 2.6f, 0.2f));     // the hint lamp
            d.Box(Mats.Metal, new Vector3(0.96f, G + 2.6f, 0.0f), new Vector3(1.04f, G + 2.66f, 0.2f));
            d.Box(Mats.Metal, new Vector3(-1.05f, G + 1.15f, 0.0f), new Vector3(-0.85f, G + 1.55f, 0.03f));               // the bells
            for (int k = 0; k < 5; k++) d.Box(Col(Hex(0xf2f0e8), 0.3f), new Vector3(-1.02f, G + 1.19f + k * 0.07f, 0.03f), new Vector3(-0.88f, G + 1.23f + k * 0.07f, 0.035f));
            d.Build("Hallway details " + v.Key, v.Root, false);
            Lamp(v.Root, v.DW(0, G + ch - 0.3f, back * 0.5f), new Color(1f, 0.9f, 0.75f), 1.1f, 6f);
            Lamp(v.Root, v.DW(1.0f, G + 2.3f, 0.45f), Accent(v.Key), 1.6f, 6f);
            StreetDoorLeaf(v);
        }

        static Door StreetDoorLeaf(Venue v)
        {
            var frame = new GameObject("Party door " + v.Key);
            frame.transform.SetParent(v.Root, false);
            frame.transform.position = v.DW(-DoorHalf + 0.03f, v.G + 0.02f, -0.15f);
            frame.transform.rotation = Quaternion.LookRotation(new Vector3(v.Z.x, 0, v.Z.y));
            var pivot = new GameObject("Pivot");
            pivot.transform.SetParent(frame.transform, false);
            var mb = new MeshBuilder();
            float w = 2f * DoorHalf - 0.06f;
            mb.Box(Col(Hex(0x4a3a2c), 0.35f), new Vector3(0.02f, 0.01f, -0.03f), new Vector3(w - 0.02f, DoorTop - 0.04f, 0.03f));
            mb.Box(Mats.Glass, new Vector3(0.3f, 1.25f, -0.035f), new Vector3(w - 0.3f, 2.0f, -0.03f));
            mb.Box(Mats.Metal, new Vector3(w - 0.16f, 1.0f, -0.08f), new Vector3(w - 0.08f, 1.05f, 0.08f));
            var panel = mb.Build("Panel", pivot.transform, true);
            panel.isStatic = false;
            var door = pivot.AddComponent<Door>();
            door.Label = "front door";
            door.OpenAngle = 95f;          // swings inwards
            return door;
        }

        static void DoorSticker(Venue v, string text, Color c)
        {
            if (v.HasDoor) Sticker(v, text, v.DL(1.05f, v.G + 1.4f, 0.04f), 180f, c);
        }

        // ================================================================== the roof stairwell
        /// <summary>
        /// One core behind the hallway (door-local x ±1.45, z CoreFront..CoreBack): switchback flights, the odd ones in the
        /// left lane going in, the even ones in the right lane coming back, landings at both ends; the last flight ends on
        /// the back landing at deck height, where a doorway in the stair hut opens onto the deck.
        /// </summary>
        static void Stairwell(Venue v, StreetDoor sd)
        {
            float G = sd.G, D = sd.D, cf = CoreFront, cb = sd.CoreBack, hx = CoreHalf, w = CoreWall;
            float fr = (D - G) / sd.Flights, rise = sd.Rise, top = D + 2.5f;
            int k = sd.Steps;
            var mb = new MeshBuilder { Transform = v.DoorFrame };
            var concrete = Mats.Concrete; var paint = Col(Hex(0xdcd6c8), 0.15f); var tread = Col(Hex(0x6b6862), 0.3f);
            mb.Box(Col(Hex(0x8d8780), 0.35f), new Vector3(-hx - w, G - 0.3f, cb - w), new Vector3(hx + w, G + 0.02f, cf + w), 0.5f);
            mb.Box(paint, new Vector3(-hx - w, G - 0.3f, cf), new Vector3(-1.1f, top, cf + w));                  // front wall, open to the hallway
            mb.Box(paint, new Vector3(1.1f, G - 0.3f, cf), new Vector3(hx + w, top, cf + w));
            mb.Box(paint, new Vector3(-1.1f, G + DoorTop, cf), new Vector3(1.1f, top, cf + w));
            mb.Box(paint, new Vector3(-hx - w, G - 0.3f, cb - w), new Vector3(-hx, top, cf + w));
            mb.Box(paint, new Vector3(hx, G - 0.3f, cb - w), new Vector3(hx + w, top, cf + w));
            mb.Box(paint, new Vector3(-hx - w, G - 0.3f, cb - w), new Vector3(hx + w, D, cb));                   // back wall, the exit at the top
            mb.Box(paint, new Vector3(-hx - w, D, cb - w), new Vector3(-0.6f, top, cb));
            mb.Box(paint, new Vector3(0.6f, D, cb - w), new Vector3(hx + w, top, cb));
            mb.Box(paint, new Vector3(-0.6f, D + 2.2f, cb - w), new Vector3(0.6f, top, cb));
            mb.Box(concrete, new Vector3(-hx - w - 0.1f, top, cb - w - 0.1f), new Vector3(hx + w + 0.1f, top + 0.2f, cf + w + 0.1f));   // hut roof
            for (int m = 1; m <= sd.Flights; m++)
            {
                float y = G + m * fr;
                if (m % 2 == 1) mb.Box(tread, new Vector3(-hx, y - 0.15f, cb), new Vector3(hx, y, cb + Landing));
                else mb.Box(tread, new Vector3(-hx, y - 0.15f, cf - Landing), new Vector3(hx, y, cf));
            }
            for (int j = 0; j < sd.Flights; j++)
            {
                float y0 = G + j * fr;
                bool laneA = j % 2 == 0;
                for (int s = 0; s < k; s++)
                {
                    float ty = y0 + (s + 1) * rise;
                    if (laneA) { float zh = cf - Landing - s * StepRun; mb.Box(tread, new Vector3(-hx, ty - 0.1f, zh - StepRun), new Vector3(-0.05f, ty, zh)); }
                    else { float zl = cb + Landing + s * StepRun; mb.Box(tread, new Vector3(0.05f, ty - 0.1f, zl), new Vector3(hx, ty, zl + StepRun)); }
                }
            }
            mb.Box(paint, new Vector3(-0.05f, G, cb + Landing), new Vector3(0.05f, D + 1.0f, cf - Landing));     // between the lanes
            mb.Box(Mats.Metal, new Vector3(0.05f, D, cb + Landing - 0.03f), new Vector3(hx, D + 1.0f, cb + Landing + 0.03f));   // rail at the top
            mb.Build("Stairwell " + v.Key, v.Root, true);
            var d = new MeshBuilder { Transform = v.DoorFrame };
            for (int m = 1; m <= sd.Flights; m += 3)
            {
                float y = G + m * fr + 2.1f, z = m % 2 == 1 ? cb + 0.6f : cf - 0.6f;
                d.Box(Glow(new Color(1f, 0.92f, 0.78f), 1.5f), new Vector3(-0.3f, y, z - 0.1f), new Vector3(0.3f, y + 0.08f, z + 0.1f));
                Lamp(v.Root, v.DW(0, y - 0.2f, z), new Color(1f, 0.9f, 0.75f), 0.9f, 5f);
            }
            d.Box(Glow(new Color(1f, 0.92f, 0.78f), 1.5f), new Vector3(-0.3f, D + 2.3f, cb + 0.5f), new Vector3(0.3f, D + 2.38f, cb + 0.7f));
            d.Box(Mats.DoorWood, new Vector3(0.6f, D, cb - w - 1.15f), new Vector3(0.65f, D + 2.15f, cb - w));        // the roof door, standing open
            d.Build("Stairwell details " + v.Key, v.Root, false);
            Lamp(v.Root, v.DW(0, D + 2.0f, cb + 0.6f), new Color(1f, 0.9f, 0.75f), 0.9f, 5f);
            Sign(v, "DACH", v.DL(0, D + 2.35f, cb + 0.03f), 180f, new Color(0.15f, 0.15f, 0.15f), 0.03f);
        }

        /// <summary>The deck behind the stair hut (local z up to yMax), as wide and deep as the roof allows, 1 m in from the edge.</summary>
        static Rect DeckArea(Venue v, List<Vector2> poly, float yMax)
        {
            bool In(float x, float z) { var q = v.W(x, 0, z); return Triangulator.PointInPolygon(new Vector2(q.x, q.z), poly); }
            bool Inset(float x, float z) => In(x, z) && In(x - 1f, z) && In(x + 1f, z) && In(x, z - 1f) && In(x, z + 1f);
            float dp = 0;
            while (dp < 14f && Inset(0, yMax - dp - 0.5f) && Inset(-1.5f, yMax - dp - 0.5f) && Inset(1.5f, yMax - dp - 0.5f)) dp += 0.5f;
            bool Column(float x) { for (float z = yMax - 0.5f; z > yMax - dp; z -= 1f) if (!Inset(x, z)) return false; return Inset(x, yMax - dp + 0.25f); }
            float xl = 1.5f, xr = 1.5f;
            while (xl < 9f && Column(-xl - 0.5f)) xl += 0.5f;
            while (xr < 9f && Column(xr + 0.5f)) xr += 0.5f;
            return Rect.MinMaxRect(-Mathf.Max(xl, CoreHalf + CoreWall + 0.05f), yMax - dp, Mathf.Max(xr, CoreHalf + CoreWall + 0.05f), yMax);
        }

        // ================================================================== roof decks
        static bool RoofDeck(Venue v, List<Vector2> poly)
        {
            if (!Doors.TryGetValue(v.Building, out var sd) || !sd.Roof) { Debug.LogWarning($"[parties] {v.Key}: no street door planned"); return false; }
            DoorFrameFor(v, sd, Vector2.zero);
            float G = v.G = sd.G, D = v.FloorY = sd.D, R = sd.R;
            var area = DeckArea(v, poly, sd.CoreBack - CoreWall);
            if (area.width < 5f || area.height < 5f) { Debug.LogWarning($"[parties] {v.Key}: deck only {area.width:0.0} x {area.height:0.0}"); return false; }
            v.Area = area;
            // the roof as built, against the plan
            float hit = float.MinValue;
            foreach (var h in Physics.RaycastAll(v.W(area.center.x, G + 80f, area.center.y), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
                if (!(h.collider is TerrainCollider)) hit = Mathf.Max(hit, h.point.y);
            if (Mathf.Abs(hit - R) > 0.3f) Debug.LogWarning($"[parties] {v.Key}: roof at {hit:0.00}, planned {R:0.00}");

            Entrance(v, 1.1f, -2.2f, 2.6f);
            Stairwell(v, sd);

            // ---------------------------------------------------------------- the deck, behind the stair hut
            var steel = Col(Hex(0x3b4046), 0.45f);
            var deck = new MeshBuilder { Transform = v.Frame };
            deck.Box(Mats.PierWood, new Vector3(area.xMin, R - 0.25f, area.yMin), new Vector3(area.xMax, D, area.yMax), 0.4f);
            var glass = Mats.BalconyGlass;
            void Rail(float x0, float z0, float x1, float z1)
            {
                deck.Box(glass, new Vector3(Mathf.Min(x0, x1) - 0.03f, D + 0.05f, Mathf.Min(z0, z1) - 0.03f), new Vector3(Mathf.Max(x0, x1) + 0.03f, D + 1.05f, Mathf.Max(z0, z1) + 0.03f));
                deck.Box(steel, new Vector3(Mathf.Min(x0, x1) - 0.04f, D + 1.05f, Mathf.Min(z0, z1) - 0.04f), new Vector3(Mathf.Max(x0, x1) + 0.04f, D + 1.12f, Mathf.Max(z0, z1) + 0.04f));
            }
            Rail(area.xMin, area.yMin, area.xMax, area.yMin);
            Rail(area.xMin, area.yMin, area.xMin, area.yMax);
            Rail(area.xMax, area.yMin, area.xMax, area.yMax);
            float hw = CoreHalf + CoreWall;
            if (area.xMin < -hw - 0.1f) Rail(area.xMin, area.yMax, -hw, area.yMax);
            if (area.xMax > hw + 0.1f) Rail(hw, area.yMax, area.xMax, area.yMax);
            deck.Build("Roof deck " + v.Key, v.Root, true);

            v.ShotPos = v.W(area.xMax - 0.7f, D + 2.2f, area.yMax - 0.7f);
            v.ShotLook = v.W(area.center.x - 1f, D + 0.6f, area.yMin + 1.5f);
            Shots.Add(($"party_{v.Key}_entrance", v.DW(2.6f, G + 1.7f, 6.5f), v.DW(0, G + 1.4f, 0)));
            Shots.Add(($"party_{v.Key}_stairwell", v.DW(0.9f, G + 1.7f, CoreFront - 0.3f), v.DW(-0.6f, G + 2.8f, sd.CoreBack + 0.6f)));
            return true;
        }

        // ================================================================== decoration
        public static Color Accent(string key) => key switch
        {
            "techno" => new Color(1f, 0.08f, 0.1f),
            "jazz" => new Color(1f, 0.62f, 0.25f),
            "disco" => new Color(1f, 0.2f, 0.85f),
            "samba" => new Color(0.1f, 0.85f, 0.3f),
            _ => new Color(1f, 0.82f, 0.4f),
        };

        static void Decorate(Venue v)
        {
            v.Accent = Accent(v.Key);
            var solid = new MeshBuilder { Transform = v.Frame };
            var deco = new MeshBuilder { Transform = v.Frame };
            switch (v.Key)
            {
                case "techno": Techno(v, solid, deco); v.Name = "BUNKER"; break;
                case "jazz": Jazz(v, solid, deco); v.Name = "Kellerjazz"; break;
                case "disco": Disco(v, solid, deco); v.Name = "Disco Inferno"; break;
                case "samba": Samba(v, solid, deco); v.Name = "Bloco do Fim"; break;
                default: Gala(v, solid, deco); v.Name = "The Last Gala"; break;
            }
            solid.Build("Furniture " + v.Key, v.Root, true);
            deco.Build("Decoration " + v.Key, v.Root, false);
        }

        static void Lamp(Transform parent, Vector3 p, Color c, float intensity, float range)
        {
            var l = new GameObject("Party light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = p;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
            l.shadows = LightShadows.None;
        }

        static Light AddLight(Venue v, Vector3 local, Color c, float intensity, float range, PartyLights.Mode mode, float period = 0.5f, float phase = 0f)
        {
            var l = new GameObject("Party light " + mode).AddComponent<Light>();
            l.transform.SetParent(v.Root, false);
            l.transform.position = v.W(local.x, local.y, local.z);
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            PartyLights.Animated.Add((l, mode, period, phase, intensity, c));
            return l;
        }

        static void Sticker(Venue v, string text, Vector3 local, float yawLocal, Color c, float size = 0.012f)
        {
            var w = v.W(local.x, local.y, local.z);
            var go = new GameObject("Sticker");
            go.transform.SetParent(v.Root, false);
            go.transform.position = w;
            go.transform.rotation = Quaternion.Euler(0, v.Yaw(Mathf.Sin(yawLocal * Mathf.Deg2Rad), Mathf.Cos(yawLocal * Mathf.Deg2Rad)), 0);
            // a little plate behind it, so it reads on the mesh cage too
            var mb = new MeshBuilder();
            int lines = text.Split('\n').Length;
            mb.Box(Col(new Color(0.08f, 0.08f, 0.09f), 0.2f), new Vector3(-0.2f, -0.06f * lines, 0.005f), new Vector3(0.2f, 0.06f * lines, 0.02f));
            mb.Build("Sticker plate", go.transform, false);
            Boat.AddLabel(go.transform, text, Vector3.zero, Quaternion.identity, size, c);
        }

        static void Sign(Venue v, string text, Vector3 local, float yawLocal, Color c, float size)
        {
            var go = new GameObject("Sign " + text);
            go.transform.SetParent(v.Root, false);
            go.transform.position = v.W(local.x, local.y, local.z);
            go.transform.rotation = Quaternion.Euler(0, v.Yaw(Mathf.Sin(yawLocal * Mathf.Deg2Rad), Mathf.Cos(yawLocal * Mathf.Deg2Rad)), 0);
            Boat.AddLabel(go.transform, text, Vector3.zero, Quaternion.identity, size, c);
        }

        /// <summary>A vertical cylinder (axis y) in the venue frame, from boxes rotated round its axis.</summary>
        static void Drum(MeshBuilder mb, Venue v, Material m, float x, float z, float y0, float y1, float r, int sides = 10)
        {
            var saved = mb.Transform;
            mb.Transform = saved * Matrix4x4.TRS(new Vector3(x, 0, z), Quaternion.Euler(0, 0, 90), Vector3.one);
            mb.CylinderX(m, y0, y1, 0, 0, r, sides, true);
            mb.Transform = saved;
        }

        static void Table(MeshBuilder mb, Material top, Material leg, float x, float z, float y, float r, float h = 0.74f)
        {
            mb.Box(top, new Vector3(x - r, y + h - 0.04f, z - r), new Vector3(x + r, y + h, z + r));
            mb.Box(leg, new Vector3(x - 0.04f, y, z - 0.04f), new Vector3(x + 0.04f, y + h - 0.04f, z + 0.04f));
            mb.Box(leg, new Vector3(x - 0.25f, y, z - 0.25f), new Vector3(x + 0.25f, y + 0.03f, z + 0.25f));
        }

        static void Stool(MeshBuilder mb, Material seat, float x, float z, float y, float h = 0.45f)
        {
            mb.Box(seat, new Vector3(x - 0.2f, y + h - 0.06f, z - 0.2f), new Vector3(x + 0.2f, y + h, z + 0.2f));
            mb.Box(Mats.Metal, new Vector3(x - 0.03f, y, z - 0.03f), new Vector3(x + 0.03f, y + h - 0.06f, z + 0.03f));
        }

        static void Spot(Venue v, float x, float z, float faceX, float faceZ, bool sit = false, float y = float.NaN)
        {
            float yy = float.IsNaN(y) ? v.FloorY : y;
            v.Spots.Add((v.W(x, yy, z), v.Yaw(faceX - x, faceZ - z), sit));
        }

        static void Keeper(Venue v, float x, float z, float faceX, float faceZ, bool sit = false, float y = float.NaN)
        {
            v.KeeperPos = v.W(x, float.IsNaN(y) ? v.FloorY : y, z);
            v.KeeperYaw = v.Yaw(faceX - x, faceZ - z);
            v.KeeperSits = sit;
        }

        // ------------------------------------------------------------------ BUNKER: Berlin techno in a black cellar
        static void Techno(Venue v, MeshBuilder s, MeshBuilder d)
        {
            float F = v.FloorY; var r = v.Area;
            var black = Col(Hex(0x111113), 0.2f); var grey = Col(Hex(0x2a2b2e), 0.4f);
            // painted black walls, a rubber floor
            d.Box(Col(Hex(0x0c0c0d), 0.05f), new Vector3(r.xMin, F, r.yMin), new Vector3(r.xMax, F + 0.01f, r.yMax), 0.4f);
            d.Box(black, new Vector3(r.xMin, F, r.yMin), new Vector3(r.xMin + 0.02f, F + 2.8f, r.yMax));
            d.Box(black, new Vector3(r.xMax - 0.02f, F, r.yMin), new Vector3(r.xMax, F + 2.8f, r.yMax));
            d.Box(black, new Vector3(r.xMin, F, r.yMin), new Vector3(r.xMax, F + 2.8f, r.yMin + 0.02f));
            // DJ booth at the far wall: a table of scaffold boards on crates, two decks and a mixer
            float bz = r.yMin + 1.2f;
            s.Box(Mats.PierWood, new Vector3(-1.4f, F + 1.0f, bz - 0.45f), new Vector3(1.4f, F + 1.08f, bz + 0.45f));
            s.Box(Col(Hex(0x3c5a2c), 0.2f), new Vector3(-1.3f, F, bz - 0.4f), new Vector3(-0.7f, F + 1.0f, bz + 0.4f));
            s.Box(Col(Hex(0x3c5a2c), 0.2f), new Vector3(0.7f, F, bz - 0.4f), new Vector3(1.3f, F + 1.0f, bz + 0.4f));
            foreach (float x in new[] { -0.8f, 0.8f })
            {
                d.Box(grey, new Vector3(x - 0.27f, F + 1.08f, bz - 0.22f), new Vector3(x + 0.27f, F + 1.18f, bz + 0.22f));
                Drum(d, v, Col(Hex(0x050505), 0.6f), x, bz, F + 1.18f, F + 1.19f, 0.16f, 12);
            }
            d.Box(black, new Vector3(-0.22f, F + 1.08f, bz - 0.2f), new Vector3(0.22f, F + 1.2f, bz + 0.2f));
            for (int k = 0; k < 4; k++) d.Box(Glow(new Color(0.2f, 1f, 0.4f), 1.5f), new Vector3(-0.17f + k * 0.1f, F + 1.2f, bz + 0.05f), new Vector3(-0.13f + k * 0.1f, F + 1.21f, bz + 0.15f));
            // speaker stacks
            foreach (float x in new[] { -4.2f, 4.2f, -6.2f, 6.2f })
            {
                s.Box(black, new Vector3(x - 0.55f, F, r.yMin + 0.2f), new Vector3(x + 0.55f, F + 2.3f, r.yMin + 1.1f));
                foreach (float y in new[] { 0.45f, 1.2f, 1.9f })
                    d.Box(grey, new Vector3(x - 0.35f, F + y - 0.3f, r.yMin + 1.1f), new Vector3(x + 0.35f, F + y + 0.3f, r.yMin + 1.13f));
            }
            // pipes along the ceiling, a fog machine, the bar at the side: crates, a fridge, Club-Mate
            float ceil = v.G - 0.35f;
            foreach (float z in new[] { -3f, -7f })
                d.CylinderX(Mats.Metal, r.xMin, r.xMax, ceil - 0.25f, z, 0.11f, 8, false);
            float bx = r.xMax - 0.6f;
            s.Box(Mats.PierWood, new Vector3(bx - 0.5f, F, -6.5f), new Vector3(bx + 0.4f, F + 1.05f, -2.5f));
            s.Box(Col(Hex(0xdedede), 0.5f), new Vector3(bx - 0.2f, F, -1.8f), new Vector3(bx + 0.55f, F + 1.8f, -1.0f));
            d.Box(Glow(new Color(0.5f, 0.8f, 1f), 0.6f), new Vector3(bx - 0.21f, F + 0.2f, -1.75f), new Vector3(bx - 0.2f, F + 1.7f, -1.05f));
            for (int k = 0; k < 9; k++)
                d.Box(Col(Hex(0xc78a12), 0.8f), new Vector3(bx - 0.4f + (k % 3) * 0.12f, F + 1.05f, -6.2f + k * 0.42f), new Vector3(bx - 0.34f + (k % 3) * 0.12f, F + 1.3f, -6.14f + k * 0.42f));
            // lasers: thin red beams from the booth across the room
            var laser = Glow(new Color(1f, 0.05f, 0.05f), 4f);
            for (int k = 0; k < 7; k++)
            {
                var saved = d.Transform;
                d.Transform = saved * Matrix4x4.TRS(new Vector3(0, F + 2.3f, bz + 0.6f), Quaternion.Euler(4f + k * 0.8f, -36f + k * 12f, 0), Vector3.one);
                d.Box(laser, new Vector3(-0.006f, -0.006f, 0), new Vector3(0.006f, 0.006f, 11f));
                d.Transform = saved;
            }
            d.Box(black, new Vector3(-0.3f, F + 2.2f, bz + 0.4f), new Vector3(0.3f, F + 2.45f, bz + 0.75f));
            Sign(v, "BUNKER", new Vector3(0, F + 2.15f, r.yMin + 0.05f), 180f, new Color(1f, 0.1f, 0.1f), 0.09f);
            DoorSticker(v, "BUNKER  -1\nno photos", new Color(1f, 0.15f, 0.15f));
            // the setlist taped to the front of the booth, the petrol can in the gap between the bar and the fridge
            v.Clue["setlist"] = (new Vector3(0.5f, F + 0.5f, bz + 0.45f), new Vector3(0.82f, F + 0.94f, bz + 0.47f));
            v.Clue["canister"] = (new Vector3(bx - 0.25f, F, -2.42f), new Vector3(bx + 0.15f, F + 0.45f, -1.95f));
            // lights: red washes, a white strobe, a blue one at the bar
            AddLight(v, new Vector3(-4f, F + 2.4f, -6f), new Color(1f, 0.05f, 0.05f), 2.2f, 9f, PartyLights.Mode.Pulse, 60f / 132f);
            AddLight(v, new Vector3(4f, F + 2.4f, -3f), new Color(1f, 0.05f, 0.1f), 2.2f, 9f, PartyLights.Mode.Pulse, 60f / 132f, 0.5f);
            AddLight(v, new Vector3(0f, F + 2.5f, -5f), Color.white, 3.5f, 12f, PartyLights.Mode.Strobe, 0.11f);
            AddLight(v, new Vector3(bx - 0.5f, F + 2.2f, -4f), new Color(0.2f, 0.4f, 1f), 1.4f, 5f, PartyLights.Mode.Steady);
            // the crowd faces the booth
            int n = 0;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4 && n < 10; col++, n++)
                    Spot(v, -3.3f + col * 2.1f + (row % 2) * 0.8f, -7.8f + row * 1.9f, 0, bz);
            Spot(v, bx - 0.9f, -4.3f, bx, -4.3f);
            // Mehmet keeps the door: just inside the curtain from the Keller corridor
            if (v.HasDoor && v.Spots.Count > 2) v.Spots[2] = (v.W(BDx + 1.4f, F, RoomZ1 - 1.3f), v.Yaw(-1.4f, 1.3f), false);
            Keeper(v, 0, bz - 0.9f, 0, 0);       // the DJ, behind the decks
        }

        // ------------------------------------------------------------------ Kellerjazz: candles in a brick vault
        static void Jazz(Venue v, MeshBuilder s, MeshBuilder d)
        {
            float F = v.FloorY; var r = v.Area; float ceil = v.G - 0.35f;
            var brick = Mats.BrickTinted(new Color(0.85f, 0.62f, 0.5f));
            d.Box(Mats.Parquet, new Vector3(r.xMin, F, r.yMin), new Vector3(r.xMax, F + 0.01f, r.yMax), 0.5f);
            d.Box(brick, new Vector3(r.xMin, F, r.yMin), new Vector3(r.xMin + 0.03f, ceil, r.yMax), 0.6f);
            d.Box(brick, new Vector3(r.xMax - 0.03f, F, r.yMin), new Vector3(r.xMax, ceil, r.yMax), 0.6f);
            d.Box(brick, new Vector3(r.xMin, F, r.yMin), new Vector3(r.xMax, ceil, r.yMin + 0.03f), 0.6f);
            // brick arches across the vault
            foreach (float z in new[] { -9f, -6f, -3f, 0f })
                for (int k = 0; k < 7; k++)
                {
                    float x0 = r.xMin + k * 2f, a = Mathf.Abs((x0 + 1f) / RoomX);
                    d.Box(brick, new Vector3(x0, ceil - 0.15f - (1f - a * a) * 0.05f - a * a * 0.45f, z - 0.2f), new Vector3(x0 + 2f, ceil, z + 0.2f), 0.6f);
                }
            // the stage at the far end: a low platform, a red curtain, an upright piano, a double bass, a little drum kit
            float sz = r.yMin + 2.2f;
            s.Box(Mats.Wood, new Vector3(-4f, F, r.yMin), new Vector3(4f, F + 0.3f, sz));
            var red = Col(Hex(0x6e0f16), 0.15f);
            for (int k = 0; k < 16; k++)
                d.Box(red, new Vector3(-4f + k * 0.5f, F + 0.3f, r.yMin + 0.05f + (k % 2) * 0.06f), new Vector3(-3.5f + k * 0.5f, ceil - 0.1f, r.yMin + 0.15f + (k % 2) * 0.06f));
            var lacquer = Col(Hex(0x120b08), 0.85f);
            s.Box(lacquer, new Vector3(-3.6f, F + 0.3f, r.yMin + 0.3f), new Vector3(-2.1f, F + 1.55f, r.yMin + 0.9f));
            d.Box(Col(Hex(0xf2efe6), 0.6f), new Vector3(-3.55f, F + 1.0f, r.yMin + 0.9f), new Vector3(-2.15f, F + 1.04f, r.yMin + 1.15f));
            var bassWood = Col(Hex(0x7a3d17), 0.7f);
            d.Box(bassWood, new Vector3(1.6f, F + 0.45f, sz - 0.9f), new Vector3(2.2f, F + 1.35f, sz - 0.7f));
            d.Box(bassWood, new Vector3(1.7f, F + 1.35f, sz - 0.88f), new Vector3(2.1f, F + 1.8f, sz - 0.72f));
            d.Box(Col(Hex(0x1a1a1a), 0.5f), new Vector3(1.87f, F + 1.8f, sz - 0.84f), new Vector3(1.93f, F + 2.25f, sz - 0.76f));
            Drum(d, v, Col(Hex(0xe8e2d6), 0.4f), -0.5f, r.yMin + 0.9f, F + 0.3f, F + 0.75f, 0.28f);
            Drum(d, v, Col(Hex(0xe8e2d6), 0.4f), 0.3f, r.yMin + 1.2f, F + 0.6f, F + 0.75f, 0.18f);
            Drum(d, v, Col(Hex(0xc9a227), 0.9f), 0.7f, r.yMin + 0.8f, F + 1.15f, F + 1.17f, 0.24f);
            d.Box(Mats.Metal, new Vector3(0.68f, F + 0.3f, r.yMin + 0.78f), new Vector3(0.72f, F + 1.15f, r.yMin + 0.82f));
            // a microphone
            d.Box(Mats.Metal, new Vector3(0.98f, F + 0.3f, sz - 0.42f), new Vector3(1.02f, F + 1.5f, sz - 0.38f));
            // round tables with candles, chairs around
            var cloth = Col(Hex(0x2b1d1a), 0.1f); var chair = Col(Hex(0x3a2418), 0.3f);
            var tables = new[] { (-4.5f, -6.0f), (-1.5f, -6.2f), (1.5f, -6.0f), (4.5f, -6.2f), (-4.8f, -2.6f), (-1.6f, -3.0f), (4.6f, -2.7f) };
            int ti = 0;
            foreach (var (x, z) in tables)
            {
                Table(s, cloth, Mats.Black, x, z, F, 0.42f);
                d.Box(Col(Hex(0xf3ead2), 0.2f), new Vector3(x - 0.03f, F + 0.74f, z - 0.03f), new Vector3(x + 0.03f, F + 0.86f, z + 0.03f));
                d.Box(Glow(new Color(1f, 0.7f, 0.3f), 3f), new Vector3(x - 0.012f, F + 0.86f, z - 0.012f), new Vector3(x + 0.012f, F + 0.9f, z + 0.012f));
                if (ti % 2 == 0) AddLight(v, new Vector3(x, F + 1.0f, z), new Color(1f, 0.62f, 0.28f), 1.3f, 3.5f, PartyLights.Mode.Flicker, 0.1f, ti * 0.37f);
                foreach (float a in new[] { 0f, 180f })
                {
                    float cxs = x + Mathf.Sin(a * Mathf.Deg2Rad) * 0.75f, czs = z + Mathf.Cos(a * Mathf.Deg2Rad) * 0.75f;
                    Stool(s, chair, cxs, czs, F, 0.46f);
                }
                ti++;
            }
            // the bar along the side wall, bottles, a lamp
            float bx = r.xMax - 0.5f;
            s.Box(Col(Hex(0x4a2a17), 0.5f), new Vector3(bx - 0.6f, F, -9.5f), new Vector3(bx, F + 1.1f, -7.5f));
            for (int k = 0; k < 6; k++)
                d.Box(Col(k % 2 == 0 ? Hex(0x2f5f2a) : Hex(0x7b4a12), 0.9f), new Vector3(bx - 0.3f, F + 1.1f, -9.3f + k * 0.3f), new Vector3(bx - 0.22f, F + 1.42f, -9.22f + k * 0.3f));
            AddLight(v, new Vector3(0, F + 2.4f, r.yMin + 1.6f), new Color(1f, 0.75f, 0.45f), 1.6f, 6f, PartyLights.Mode.Steady);
            AddLight(v, new Vector3(bx - 1f, F + 2.3f, -8.5f), new Color(1f, 0.55f, 0.2f), 1.0f, 4f, PartyLights.Mode.Steady);
            Sign(v, "KELLERJAZZ", new Vector3(0, ceil - 0.35f, r.yMin + 0.22f), 180f, new Color(1f, 0.75f, 0.35f), 0.05f);
            Sticker(v, "Kellerjazz\nknock twice", new Vector3(ShaftX0 + 0.7f, v.G + 0.7f, ShaftZ1 + 0.31f), 180f, new Color(1f, 0.7f, 0.3f));
            // the cloakroom by the door: a rail of old coats and hats (PartyCast makes the rail usable)
            // the whole rack is the clue (it was only the thin rail at shoulder height: hard to point at)
            v.Clue["coats"] = (new Vector3(3.95f, F + 0.5f, 0.28f), new Vector3(6.05f, F + 1.72f, 0.84f));
            s.Box(Mats.Metal, new Vector3(3.95f, F, 0.53f), new Vector3(4.03f, F + 1.68f, 0.6f));
            s.Box(Mats.Metal, new Vector3(5.97f, F, 0.53f), new Vector3(6.05f, F + 1.68f, 0.6f));
            Color[] coatC = { Hex(0x2b2622), Hex(0x3b3a40), Hex(0x4a3524), Hex(0x1c1f2a), Hex(0x5b4a3a), Hex(0x2f3a2f) };
            for (int k = 0; k < 9; k++)
            {
                float x = 4.15f + k * 0.21f;
                d.Box(Col(coatC[k % coatC.Length], 0.1f), new Vector3(x - 0.08f, F + 0.55f + (k % 3) * 0.08f, 0.3f), new Vector3(x + 0.08f, F + 1.6f, 0.82f));
            }
            // coat no. 27: Otto's camel coat in the middle of the rail, with a big cloakroom tag on its collar
            d.Box(Col(Hex(0xa8784a), 0.1f), new Vector3(4.92f - 0.08f, F + 0.6f, 0.29f), new Vector3(4.92f + 0.1f, F + 1.6f, 0.83f));
            d.Box(Col(Hex(0xe8e2d0), 0.2f), new Vector3(4.83f, F + 1.3f, 0.255f), new Vector3(5.03f, F + 1.48f, 0.275f));
            Sign(v, "27", new Vector3(4.93f, F + 1.39f, 0.25f), 0f, new Color(0.75f, 0.1f, 0.1f), 0.022f);
            // the band (bass, piano, drums), the audience at the tables, the barman
            Stool(s, chair, -2.85f, r.yMin + 1.5f, F + 0.3f, 0.46f);
            Stool(s, chair, -0.1f, r.yMin + 0.5f, F + 0.3f, 0.46f);
            Spot(v, 1.9f, r.yMin + 1.0f, 1.9f, 0f, false, F + 0.3f);
            Spot(v, -2.85f, r.yMin + 1.5f, -2.85f, r.yMin, true, F + 0.3f);
            Spot(v, -0.1f, r.yMin + 0.5f, -0.1f, 0f, true, F + 0.3f);
            foreach (var (x, z) in tables) Spot(v, x, z + 0.75f, x, z, true);
            Spot(v, bx + 0.22f, -8.6f, bx - 3f, -8.6f);
            Keeper(v, 2.9f, sz - 0.8f, 0, -3f, false, F + 0.3f);       // the trumpeter on the stage
        }

        // ------------------------------------------------------------------ Disco Inferno: mirror ball on the roof
        static void Disco(Venue v, MeshBuilder s, MeshBuilder d)
        {
            float D = v.FloorY; var r = v.Area; float cx = r.center.x, cz = r.center.y;
            // the light-up dance floor: 6 x 6 tiles in four colours that change with the beat
            var floorRoot = new GameObject("Dance floor").transform;
            floorRoot.SetParent(v.Root, false);
            var tileMats = new Material[4];
            Color[] tc = { new Color(1f, 0.1f, 0.6f), new Color(0.1f, 0.8f, 1f), new Color(1f, 0.85f, 0.1f), new Color(0.6f, 0.2f, 1f) };
            var tiles = new MeshBuilder { Transform = v.Frame };
            for (int k = 0; k < 4; k++) tileMats[k] = Mats.Emissive(tc[k], 1.4f);
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 6; j++)
                {
                    float x = cx - 3f + i, z = cz - 3f + j;
                    tiles.Box(tileMats[(i + j * 2) % 4], new Vector3(x + 0.03f, D, z + 0.03f), new Vector3(x + 0.97f, D + 0.03f, z + 0.97f));
                }
            tiles.Build("Tiles", floorRoot, false);
            PartyLights.Tiles.Add((tileMats, tc, 60f / 118f));
            // a truss over the floor and the mirror ball hanging from it
            var truss = Mats.Metallic(new Color(0.75f, 0.76f, 0.78f), 0.7f, 0.9f);
            foreach (float x in new[] { cx - 3.4f, cx + 3.4f })
                s.Box(truss, new Vector3(x - 0.12f, D, cz - 0.12f), new Vector3(x + 0.12f, D + 3.6f, cz + 0.12f));
            d.Box(truss, new Vector3(cx - 3.5f, D + 3.5f, cz - 0.12f), new Vector3(cx + 3.5f, D + 3.75f, cz + 0.12f));
            d.Box(Mats.Metal, new Vector3(cx - 0.01f, D + 2.9f, cz - 0.01f), new Vector3(cx + 0.01f, D + 3.5f, cz + 0.01f));
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(ball.GetComponent<Collider>());
            ball.name = "Mirror ball";
            ball.transform.SetParent(v.Root, false);
            ball.transform.position = v.W(cx, D + 2.65f, cz);
            ball.transform.localScale = Vector3.one * 0.6f;
            ball.GetComponent<MeshRenderer>().sharedMaterial = Mats.Metallic(new Color(0.9f, 0.92f, 0.95f), 0.97f, 1f);
            var facets = new MeshBuilder();
            for (int a = 0; a < 12; a++)
                for (int b = 1; b < 6; b++)
                {
                    float th = a * 30f * Mathf.Deg2Rad, ph = b * 30f * Mathf.Deg2Rad;
                    var p = new Vector3(Mathf.Sin(ph) * Mathf.Cos(th), Mathf.Cos(ph), Mathf.Sin(ph) * Mathf.Sin(th)) * 0.5f;
                    facets.Box(Glow(Color.white, (a + b) % 3 == 0 ? 2.5f : 0.6f), p - Vector3.one * 0.03f, p + Vector3.one * 0.03f);
                }
            facets.Build("Facets", ball.transform, false).isStatic = false;
            PartyLights.Spinners.Add((ball.transform, 40f));
            // coloured spots sweeping round under the ball
            for (int k = 0; k < 3; k++)
            {
                var spin = new GameObject("Spot rig").transform;
                spin.SetParent(v.Root, false);
                spin.position = v.W(cx, D + 2.6f, cz);
                var l = new GameObject("Spot").AddComponent<Light>();
                l.transform.SetParent(spin, false);
                l.transform.localRotation = Quaternion.Euler(55f, k * 120f, 0);
                l.type = LightType.Spot; l.spotAngle = 28f; l.range = 14f; l.intensity = 5f; l.color = tc[k]; l.shadows = LightShadows.None;
                PartyLights.Spinners.Add((spin, 70f + k * 15f));
            }
            // DJ table, a velvet sofa, gold tinsel curtain, a neon sign
            float bz = r.yMin + 1.6f;
            s.Box(Col(Hex(0xf4f4f4), 0.8f), new Vector3(cx - 1.3f, D, bz - 0.4f), new Vector3(cx + 1.3f, D + 1.0f, bz + 0.4f));
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                d.Box(Col(Hex(0x202020), 0.6f), new Vector3(cx + x - 0.27f, D + 1.0f, bz - 0.22f), new Vector3(cx + x + 0.27f, D + 1.1f, bz + 0.22f));
                Drum(d, v, Col(Hex(0x050505), 0.7f), cx + x, bz, D + 1.1f, D + 1.11f, 0.16f, 12);
            }
            var tinsel = Mats.Metallic(new Color(1f, 0.8f, 0.3f), 0.9f, 1f);
            for (int k = 0; k < 24; k++)
                d.Box(tinsel, new Vector3(cx - 3f + k * 0.25f, D + 0.3f, r.yMin + 0.12f), new Vector3(cx - 2.97f + k * 0.25f, D + 2.6f, r.yMin + 0.14f));
            d.Box(truss, new Vector3(cx - 3.1f, D, r.yMin + 0.1f), new Vector3(cx - 3.0f, D + 2.7f, r.yMin + 0.2f));
            d.Box(truss, new Vector3(cx + 3.0f, D, r.yMin + 0.1f), new Vector3(cx + 3.1f, D + 2.7f, r.yMin + 0.2f));
            d.Box(truss, new Vector3(cx - 3.1f, D + 2.6f, r.yMin + 0.1f), new Vector3(cx + 3.1f, D + 2.7f, r.yMin + 0.2f));
            var plush = Col(Hex(0x5d1a7a), 0.2f);
            float sx = r.xMin + 0.9f;
            s.Box(plush, new Vector3(sx - 0.5f, D, cz - 2f), new Vector3(sx + 0.4f, D + 0.45f, cz + 2f));
            s.Box(plush, new Vector3(sx - 0.5f, D, cz - 2f), new Vector3(sx - 0.25f, D + 0.95f, cz + 2f));
            Sign(v, "DISCO", new Vector3(cx, D + 2.95f, r.yMin + 0.3f), 180f, new Color(1f, 0.25f, 0.85f), 0.1f);
            DoorSticker(v, "DISCO 4 EVER\ntop floor", new Color(1f, 0.3f, 0.85f));
            AddLight(v, new Vector3(cx, D + 0.6f, cz), new Color(1f, 0.3f, 0.8f), 1.6f, 7f, PartyLights.Mode.Cycle, 60f / 118f * 4f);
            AddLight(v, new Vector3(r.xMin + 1f, D + 1.5f, cz), new Color(0.6f, 0.2f, 1f), 1.2f, 5f, PartyLights.Mode.Steady);
            // dancers on the tiles, two on the sofa
            int n = 0;
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3 && n < 9; j++, n++)
                    Spot(v, cx - 2.2f + i * 2.2f + (j % 2) * 0.4f, cz - 2.2f + j * 2.2f, cx, cz);
            Spot(v, sx, cz - 0.8f, sx + 3f, cz - 0.8f, true);
            Spot(v, sx, cz + 0.8f, sx + 3f, cz + 0.8f, true);
            Keeper(v, cx, bz - 0.85f, cx, cz);       // behind the turntables
        }

        // ------------------------------------------------------------------ Bloco do Fim: samba under bunting
        static void Samba(Venue v, MeshBuilder s, MeshBuilder d)
        {
            float D = v.FloorY; var r = v.Area; float cx = r.center.x, cz = r.center.y;
            Color[] flags = { new Color(0.05f, 0.6f, 0.25f), new Color(1f, 0.85f, 0.05f), new Color(0.05f, 0.3f, 0.75f), new Color(0.95f, 0.25f, 0.2f), new Color(1f, 0.5f, 0.1f), new Color(0.9f, 0.2f, 0.6f) };
            // poles at the corners, bunting criss-crossing, lanterns
            var pole = Col(Hex(0xd9d2c0), 0.3f);
            var corners = new[] { new Vector2(r.xMin + 0.4f, r.yMin + 0.4f), new Vector2(r.xMax - 0.4f, r.yMin + 0.4f), new Vector2(r.xMax - 0.4f, r.yMax - 0.4f), new Vector2(r.xMin + 0.4f, r.yMax - 0.4f) };
            foreach (var c in corners) s.Box(pole, new Vector3(c.x - 0.05f, D, c.y - 0.05f), new Vector3(c.x + 0.05f, D + 3.2f, c.y + 0.05f));
            int fi = 0;
            foreach (var (a, b) in new[] { (0, 2), (1, 3), (0, 1), (1, 2), (2, 3), (3, 0) })
            {
                Vector2 p = corners[a], q = corners[b];
                int n = Mathf.CeilToInt(Vector2.Distance(p, q) / 0.45f);
                for (int k = 1; k < n; k++)
                {
                    float t = k / (float)n;
                    var m = Vector2.Lerp(p, q, t);
                    float y = D + 3.1f - Mathf.Sin(t * Mathf.PI) * 0.6f;
                    var col = Col(flags[fi++ % flags.Length], 0.1f);
                    d.Box(col, new Vector3(m.x - 0.12f, y - 0.28f, m.y - 0.12f), new Vector3(m.x + 0.12f, y, m.y + 0.12f));
                    if (k % 5 == 0) d.Box(Glow(flags[(fi + 2) % flags.Length], 1.6f), new Vector3(m.x - 0.13f, y - 0.6f, m.y - 0.13f), new Vector3(m.x + 0.13f, y - 0.32f, m.y + 0.13f));
                }
            }
            // the bateria: surdos, a big caixa, repiniques on stands
            float bz = r.yMin + 1.4f;
            for (int k = 0; k < 3; k++)
            {
                float x = cx - 1.6f + k * 1.6f;
                Drum(s, v, Col(Hex(0xc0c4c8), 0.8f), x, bz, D, D + 0.62f, 0.32f);
                Drum(d, v, Col(Hex(0xf1eee8), 0.2f), x, bz, D + 0.62f, D + 0.64f, 0.3f);
            }
            Drum(d, v, Col(Hex(0x1f6fd1), 0.6f), cx + 2.6f, bz + 0.6f, D + 0.7f, D + 0.9f, 0.18f);
            d.Box(Mats.Metal, new Vector3(cx + 2.58f, D, bz + 0.58f), new Vector3(cx + 2.62f, D + 0.7f, bz + 0.62f));
            // the bar with fruit and caipirinhas, palm plants in pots
            float bx = r.xMax - 0.8f;
            s.Box(Col(Hex(0xf0a21e), 0.4f), new Vector3(bx - 0.5f, D, cz - 2f), new Vector3(bx + 0.3f, D + 1.05f, cz + 2f));
            for (int k = 0; k < 8; k++)
            {
                var c = k % 3 == 0 ? new Color(1f, 0.55f, 0.05f) : k % 3 == 1 ? new Color(0.55f, 0.85f, 0.2f) : new Color(0.95f, 0.85f, 0.2f);
                d.Box(Col(c, 0.5f), new Vector3(bx - 0.3f, D + 1.05f, cz - 1.8f + k * 0.45f), new Vector3(bx - 0.18f, D + 1.17f, cz - 1.68f + k * 0.45f));
            }
            var leaf = Col(new Color(0.15f, 0.5f, 0.15f), 0.2f);
            foreach (var c in new[] { new Vector2(r.xMin + 1.0f, r.yMin + 1.0f), new Vector2(r.xMax - 1.0f, r.yMin + 1.0f), new Vector2(r.xMin + 1.0f, r.yMax - 1.2f) })
            {
                s.Box(Col(Hex(0xb0532a), 0.2f), new Vector3(c.x - 0.3f, D, c.y - 0.3f), new Vector3(c.x + 0.3f, D + 0.5f, c.y + 0.3f));
                d.Box(Mats.Trunk, new Vector3(c.x - 0.06f, D + 0.5f, c.y - 0.06f), new Vector3(c.x + 0.06f, D + 2.1f, c.y + 0.06f));
                for (int k = 0; k < 6; k++)
                {
                    var saved = d.Transform;
                    d.Transform = saved * Matrix4x4.TRS(new Vector3(c.x, D + 2.1f, c.y), Quaternion.Euler(-25f, k * 60f, 0), Vector3.one);
                    d.Box(leaf, new Vector3(-0.12f, -0.02f, 0), new Vector3(0.12f, 0.02f, 1.1f));
                    d.Transform = saved;
                }
            }
            Sign(v, "BLOCO DO FIM", new Vector3(cx, D + 2.4f, r.yMin + 0.14f), 180f, new Color(1f, 0.85f, 0.1f), 0.08f);
            d.Box(Col(Hex(0x0b7a3b), 0.2f), new Vector3(cx - 2.6f, D + 2.05f, r.yMin + 0.05f), new Vector3(cx + 2.6f, D + 2.8f, r.yMin + 0.12f));
            d.Box(Mats.Metal, new Vector3(cx - 2.65f, D, r.yMin + 0.05f), new Vector3(cx - 2.6f, D + 2.8f, r.yMin + 0.12f));
            d.Box(Mats.Metal, new Vector3(cx + 2.6f, D, r.yMin + 0.05f), new Vector3(cx + 2.65f, D + 2.8f, r.yMin + 0.12f));
            DoorSticker(v, "BLOCO DO FIM\nsobe! go up!", new Color(1f, 0.85f, 0.1f));
            // the who-has-what board by the drums, the instrument trunk by the left rail
            float wbx = Mathf.Max(r.xMin + 0.3f, cx - 3.8f);
            v.Clue["board"] = (new Vector3(wbx, D + 0.95f, r.yMin + 1.55f), new Vector3(wbx + 1.0f, D + 1.65f, r.yMin + 1.6f));
            d.Box(Mats.Metal, new Vector3(wbx + 0.05f, D, r.yMin + 1.56f), new Vector3(wbx + 0.09f, D + 0.95f, r.yMin + 1.6f));
            d.Box(Mats.Metal, new Vector3(wbx + 0.91f, D, r.yMin + 1.56f), new Vector3(wbx + 0.95f, D + 0.95f, r.yMin + 1.6f));
            v.Clue["trunk"] = (new Vector3(r.xMin + 0.4f, D, cz - 0.35f), new Vector3(r.xMin + 1.4f, D + 0.6f, cz + 0.25f));
            AddLight(v, new Vector3(cx, D + 2.6f, cz), new Color(1f, 0.7f, 0.2f), 1.5f, 9f, PartyLights.Mode.Cycle, 60f / 100f * 8f);
            AddLight(v, new Vector3(cx, D + 1.2f, bz), new Color(0.2f, 1f, 0.4f), 1.2f, 5f, PartyLights.Mode.Pulse, 60f / 100f);
            // a ring of dancers, the drummers behind their surdos
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI * 2f / 8f;
                Spot(v, cx + Mathf.Cos(a) * 2.4f, cz + 0.6f + Mathf.Sin(a) * 2.0f, cx, cz + 0.6f);
            }
            Spot(v, cx - 1.6f, bz - 0.55f, cx - 1.6f, cz);
            Spot(v, cx + 1.6f, bz - 0.55f, cx + 1.6f, cz);
            Spot(v, bx - 1.0f, cz + 1.2f, bx, cz + 1.2f);
            Keeper(v, cx, bz - 0.55f, cx, cz);       // the mestre with the whistle, behind the middle surdo
        }

        // ------------------------------------------------------------------ The Last Gala: 1920s, gold and champagne
        static void Gala(Venue v, MeshBuilder s, MeshBuilder d)
        {
            float D = v.FloorY; var r = v.Area; float cx = r.center.x, cz = r.center.y;
            var gold = Mats.Metallic(new Color(0.95f, 0.75f, 0.3f), 0.85f, 1f);
            var white = Col(Hex(0xf6f3ea), 0.2f); var black = Col(Hex(0x0d0d0f), 0.8f);
            // a checkered dance floor
            var chk = new[] { Col(Hex(0xf1efe8), 0.7f), Col(Hex(0x141416), 0.7f) };
            for (int i = 0; i < 8; i++) for (int j = 0; j < 6; j++)
                {
                    float x = cx - 4f + i, z = cz - 2f + j * 1f;
                    d.Box(chk[(i + j) % 2], new Vector3(x, D, z), new Vector3(x + 1f, D + 0.015f, z + 1f));
                }
            // an art-deco fan of gold rays behind the band
            float az = r.yMin + 0.2f;
            for (int k = 0; k < 11; k++)
            {
                var saved = d.Transform;
                d.Transform = saved * Matrix4x4.TRS(new Vector3(cx, D + 0.3f, az), Quaternion.Euler(0, 0, -75f + k * 15f), Vector3.one);
                d.Box(gold, new Vector3(-0.04f, 0, -0.03f), new Vector3(0.04f, 2.9f, 0.03f));
                d.Transform = saved;
            }
            d.Box(gold, new Vector3(cx - 3.2f, D, az - 0.05f), new Vector3(cx + 3.2f, D + 0.3f, az + 0.05f));
            // a grand piano (black, lid up), a gramophone with a gold horn
            float px = cx - 2.4f, pz = r.yMin + 1.6f;
            s.Box(black, new Vector3(px - 0.75f, D + 0.62f, pz - 0.9f), new Vector3(px + 0.75f, D + 0.98f, pz + 0.9f));
            foreach (var (lx, lz) in new[] { (-0.6f, -0.75f), (0.6f, -0.75f), (0f, 0.75f) })
                s.Box(black, new Vector3(px + lx - 0.06f, D, pz + lz - 0.06f), new Vector3(px + lx + 0.06f, D + 0.62f, pz + lz + 0.06f));
            var lid = d.Transform;
            d.Transform = lid * Matrix4x4.TRS(new Vector3(px + 0.75f, D + 0.98f, pz), Quaternion.Euler(0, 0, -40f), Vector3.one);
            d.Box(black, new Vector3(-1.4f, 0, -0.85f), new Vector3(0, 0.03f, 0.85f));
            d.Transform = lid;
            d.Box(white, new Vector3(px - 0.7f, D + 0.7f, pz + 0.9f), new Vector3(px + 0.7f, D + 0.74f, pz + 1.1f));
            s.Box(black, new Vector3(px - 0.45f, D, pz + 1.3f), new Vector3(px + 0.45f, D + 0.47f, pz + 1.6f));
            float gx = cx + 2.6f, gz = r.yMin + 1.2f;
            s.Box(Mats.Wood, new Vector3(gx - 0.3f, D, gz - 0.3f), new Vector3(gx + 0.3f, D + 0.85f, gz + 0.3f));
            d.Box(Mats.Wood, new Vector3(gx - 0.22f, D + 0.85f, gz - 0.22f), new Vector3(gx + 0.22f, D + 1.0f, gz + 0.22f));
            for (int k = 0; k < 5; k++)
            {
                float w = 0.05f + k * 0.07f;
                d.Box(gold, new Vector3(gx - w, D + 1.05f + k * 0.08f, gz + 0.05f + k * 0.08f), new Vector3(gx + w, D + 1.13f + k * 0.08f, gz + 0.09f + k * 0.08f));
            }
            // the long table with a white cloth and the champagne tower, to one side of the roof door
            float tz = r.yMax - 1.3f;
            float tcx = cx >= 0f ? Mathf.Max(cx, 4.3f) : Mathf.Min(cx, -4.3f);
            if (tcx - 3f < r.xMin || tcx + 3f > r.xMax) tcx = cx;
            s.Box(white, new Vector3(tcx - 3f, D + 0.74f, tz - 0.45f), new Vector3(tcx + 3f, D + 0.78f, tz + 0.45f));
            s.Box(white, new Vector3(tcx - 3f, D + 0.1f, tz - 0.46f), new Vector3(tcx + 3f, D + 0.74f, tz - 0.44f));
            foreach (float x in new[] { tcx - 2.8f, tcx + 2.8f })
                s.Box(Mats.Black, new Vector3(x - 0.05f, D, tz - 0.05f), new Vector3(x + 0.05f, D + 0.74f, tz + 0.05f));
            var glassM = Mats.Glass; var champagne = Glow(new Color(1f, 0.85f, 0.45f), 0.7f);
            for (int lvl = 0; lvl < 4; lvl++)
            {
                int m = 4 - lvl;
                for (int i = 0; i < m; i++) for (int j = 0; j < m; j++)
                    {
                        float x = tcx - (m - 1) * 0.09f + i * 0.18f, z = tz - (m - 1) * 0.09f + j * 0.18f, y = D + 0.78f + lvl * 0.16f;
                        d.Box(glassM, new Vector3(x - 0.06f, y, z - 0.06f), new Vector3(x + 0.06f, y + 0.15f, z + 0.06f));
                        d.Box(champagne, new Vector3(x - 0.045f, y + 0.07f, z - 0.045f), new Vector3(x + 0.045f, y + 0.13f, z + 0.045f));
                    }
            }
            // strings of warm bulbs on gold poles
            var poles = new[] { new Vector2(r.xMin + 0.5f, r.yMin + 0.5f), new Vector2(r.xMax - 0.5f, r.yMin + 0.5f), new Vector2(r.xMax - 0.5f, r.yMax - 0.5f), new Vector2(r.xMin + 0.5f, r.yMax - 0.5f) };
            foreach (var p in poles) s.Box(gold, new Vector3(p.x - 0.05f, D, p.y - 0.05f), new Vector3(p.x + 0.05f, D + 3f, p.y + 0.05f));
            var bulb = Glow(new Color(1f, 0.85f, 0.55f), 2.2f);
            foreach (var (a, b) in new[] { (0, 2), (1, 3), (0, 1), (2, 3) })
            {
                int n = Mathf.CeilToInt(Vector2.Distance(poles[a], poles[b]) / 0.7f);
                for (int k = 1; k < n; k++)
                {
                    float t = k / (float)n; var m = Vector2.Lerp(poles[a], poles[b], t);
                    float y = D + 2.95f - Mathf.Sin(t * Mathf.PI) * 0.5f;
                    d.Box(bulb, new Vector3(m.x - 0.05f, y - 0.1f, m.y - 0.05f), new Vector3(m.x + 0.05f, y, m.y + 0.05f));
                }
            }
            // palms in gold urns
            var frond = Col(new Color(0.12f, 0.35f, 0.15f), 0.2f);
            foreach (var p in new[] { new Vector2(r.xMin + 1.1f, cz), new Vector2(r.xMax - 1.1f, cz) })
            {
                s.Box(gold, new Vector3(p.x - 0.28f, D, p.y - 0.28f), new Vector3(p.x + 0.28f, D + 0.7f, p.y + 0.28f));
                for (int k = 0; k < 7; k++)
                {
                    var saved = d.Transform;
                    d.Transform = saved * Matrix4x4.TRS(new Vector3(p.x, D + 0.7f, p.y), Quaternion.Euler(-40f, k * 51f, 0), Vector3.one);
                    d.Box(frond, new Vector3(-0.08f, -0.02f, 0), new Vector3(0.08f, 0.02f, 1.2f));
                    d.Transform = saved;
                }
            }
            Sign(v, "THE LAST GALA", new Vector3(cx, D + 3.35f, az + 0.1f), 180f, new Color(1f, 0.82f, 0.4f), 0.07f);
            DoorSticker(v, "R.S.V.P.\nThe Last Gala\nroof, black tie", new Color(1f, 0.82f, 0.4f));
            v.Clue["piano"] = (new Vector3(px - 0.7f, D + 0.98f, pz - 0.85f), new Vector3(px + 0.7f, D + 1.0f, pz + 0.85f));
            AddLight(v, new Vector3(cx, D + 2.6f, cz), new Color(1f, 0.8f, 0.5f), 1.6f, 9f, PartyLights.Mode.Steady);
            AddLight(v, new Vector3(tcx, D + 1.4f, tz), new Color(1f, 0.75f, 0.4f), 1.0f, 4f, PartyLights.Mode.Flicker, 0.2f);
            // couples on the floor, guests at the table, a pianist
            for (int k = 0; k < 4; k++)
            {
                float x = cx - 3f + k * 2f, z = cz + (k % 2 == 0 ? -0.6f : 0.8f);
                Spot(v, x, z, x + 0.7f, z);
                Spot(v, x + 0.7f, z, x, z);
            }
            Spot(v, tcx - 1.8f, tz - 0.9f, tcx - 1.8f, tz);
            Spot(v, tcx + 1.8f, tz - 0.9f, tcx + 1.8f, tz);
            Spot(v, px, pz + 1.45f, px, pz, true, D);
            Keeper(v, tcx + 0.4f, tz - 0.8f, cx, cz);   // the host, at the champagne tower
        }
    }

    /// <summary>Keeps a cellar dry until the street floods: hides the river's water plane inside, then lets it in.</summary>
    public class DryCellar : MonoBehaviour
    {
        public Transform Mask, Water;
        public float Ceiling, Street;
        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Flood == null) return;
            float outer = gm.Flood.Outer;
            bool flooded = outer > Street;
            if (Mask)
            {
                Mask.gameObject.SetActive(!flooded);
                Mask.position = new Vector3(0, outer + 0.03f, 0);
            }
            if (Water)
            {
                Water.gameObject.SetActive(flooded);
                Water.position = new Vector3(0, Mathf.Min(outer, Ceiling), 0);
            }
        }
    }

    /// <summary>Strobes, pulses, candle flicker, the dance floor tiles and the mirror ball, only while you are near.</summary>
    public class PartyLights : MonoBehaviour
    {
        public enum Mode { Steady, Pulse, Strobe, Flicker, Cycle }
        public static readonly List<(Light l, Mode mode, float period, float phase, float intensity, Color colour)> Animated = new List<(Light, Mode, float, float, float, Color)>();
        public static readonly List<(Transform t, float degPerSec)> Spinners = new List<(Transform, float)>();
        public static readonly List<(Material[] mats, Color[] colours, float beat)> Tiles = new List<(Material[], Color[], float)>();
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        void Awake() { }

        void Update()
        {
            var gm = GameManager.I;
            Vector3 pp = gm != null && gm.Player != null ? gm.Player.transform.position : Vector3.zero;
            float t = Time.time;
            for (int i = Animated.Count - 1; i >= 0; i--)
            {
                var a = Animated[i];
                if (a.l == null) { Animated.RemoveAt(i); continue; }
                bool near = (a.l.transform.position - pp).sqrMagnitude < 120f * 120f;
                if (a.l.enabled != near) a.l.enabled = near;
                if (!near) continue;
                float ph = t / a.period + a.phase;
                switch (a.mode)
                {
                    case Mode.Pulse: a.l.intensity = a.intensity * (0.25f + 0.75f * Mathf.Exp(-(ph % 1f) * 5f)); break;
                    case Mode.Strobe: a.l.intensity = (ph % 1f) < 0.25f ? a.intensity : 0f; break;
                    case Mode.Flicker: a.l.intensity = a.intensity * (0.75f + 0.25f * Mathf.PerlinNoise(ph, a.phase * 7f)); break;
                    case Mode.Cycle: a.l.color = Color.HSVToRGB((ph * 0.25f) % 1f, 0.8f, 1f); break;
                }
            }
            foreach (var (tr, deg) in Spinners) if (tr != null) tr.Rotate(0, deg * Time.deltaTime, 0, Space.World);
            foreach (var (ms, cs, beat) in Tiles)
            {
                int step = Mathf.FloorToInt(t / beat);
                for (int k = 0; k < ms.Length; k++)
                {
                    float on = ((step + k) % 4 == 0) ? 2.6f : ((step + k) % 2 == 0 ? 1.0f : 0.25f);
                    ms[k].SetColor(Emission, cs[k] * on);
                }
            }
        }

        void OnDestroy() { Animated.Clear(); Spinners.Clear(); Tiles.Clear(); }
    }

    /// <summary>
    /// Cheap synthesized loops, one per party, each in its own tempo and style: four bars rendered once at start into
    /// an AudioClip and played from a spatial source you can hear from the street.
    /// </summary>
    public static class PartyMusic
    {
        const int Rate = 22050;
        static System.Random rng;
        static float N() => (float)rng.NextDouble() * 2f - 1f;
        static float Mtof(float m) => 440f * Mathf.Pow(2f, (m - 69f) / 12f);

        public static AudioSource Attach(SecretParties.Venue v, int index)
        {
            rng = new System.Random(SecretParties.Seed + index);
            AudioClip clip = v.Key switch
            {
                "techno" => Techno(),
                "jazz" => Jazz(),
                "disco" => Disco(),
                "samba" => Samba(),
                _ => Charleston(),
            };
            var host = new GameObject("Music " + v.Key);
            host.transform.SetParent(v.Root, false);
            host.transform.position = v.Basement ? (v.HasDoor ? v.DW(0, v.G + 1.2f, -1.5f) : v.W(0.5f, v.G - 0.6f, 1.9f)) : v.Centre + Vector3.up * 1.5f;
            var src = host.AddComponent<AudioSource>();
            src.clip = clip; src.loop = true;
            src.volume = v.Basement ? 0.55f : 0.5f;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 60f;
            src.dopplerLevel = 0f;
            src.time = (index * 1.37f) % Mathf.Max(0.1f, clip.length);
            if (v.Basement && v.HasDoor) { src.maxDistance = 45f; host.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1100f; }   // through the door and two floors of concrete
            src.Play();
            // and a closer, louder one inside, so the room is full of it
            var inner = new GameObject("Music inside " + v.Key);
            inner.transform.SetParent(v.Root, false);
            inner.transform.position = v.Centre + Vector3.up * 1.5f;
            var s2 = inner.AddComponent<AudioSource>();
            s2.clip = clip; s2.loop = true; s2.volume = 0.5f; s2.spatialBlend = 1f; s2.rolloffMode = AudioRolloffMode.Linear;
            s2.minDistance = 3f; s2.maxDistance = v.Basement ? 16f : 22f; s2.dopplerLevel = 0f;
            s2.timeSamples = src.timeSamples;
            s2.Play();
            return src;
        }

        // ---------------------------------------------------------------- the little synth
        class Buf
        {
            public readonly float[] d; public readonly float beat; public readonly int n;
            public Buf(float bpm, int beats) { beat = 60f / bpm; n = (int)(beats * beat * Rate); d = new float[n]; }
            public void Add(float start, float dur, System.Func<float, float> f, float vol)
            {
                int s0 = (int)(start * Rate), len = (int)(dur * Rate);
                for (int i = 0; i < len; i++) d[(s0 + i) % n] += f(i / (float)Rate) * vol;
            }
            public AudioClip Clip(string name, float gain)
            {
                float peak = 0.001f; foreach (var x in d) peak = Mathf.Max(peak, Mathf.Abs(x));
                for (int i = 0; i < n; i++) d[i] = (float)System.Math.Tanh(d[i] / peak * 1.3f) * gain;
                var c = AudioClip.Create("party " + name, n, 1, Rate, false);
                c.SetData(d, 0);
                return c;
            }
        }

        static float Sin(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
        static float Saw(float f, float t) => ((f * t) % 1f) * 2f - 1f;
        static float Sq(float f, float t) => ((f * t) % 1f) < 0.5f ? 1f : -1f;
        static System.Func<float, float> Kick(float f0 = 48f, float drop = 110f, float decay = 7f) => t => Mathf.Sin(2f * Mathf.PI * (f0 * t + drop * (1f - Mathf.Exp(-t * 30f)) / 30f)) * Mathf.Exp(-t * decay);
        static System.Func<float, float> Noise(float decay) { float prev = 0; return t => { float x = N(); float h = x - prev; prev = x; return h * Mathf.Exp(-t * decay); }; }
        static System.Func<float, float> Tone(float f, float decay, float h2 = 0.3f) => t => (Sin(f, t) + h2 * Sin(f * 2f, t)) * Mathf.Exp(-t * decay);

        // BUNKER: 132 bpm, four on the floor, rolling bass, an acid line, offbeat hats, claps
        static AudioClip Techno()
        {
            var b = new Buf(132f, 16); float q = b.beat;
            int[] acid = { 45, 45, 57, 45, 48, 45, 55, 45, 45, 52, 45, 57, 45, 48, 60, 45 };
            for (int i = 0; i < 16; i++)
            {
                float t0 = i * q;
                b.Add(t0, 0.45f, Kick(), 1.0f);
                b.Add(t0 + q * 0.5f, 0.08f, Noise(45f), 0.22f);
                if (i % 2 == 1) b.Add(t0, 0.22f, Noise(14f), 0.35f);
                for (int s = 1; s < 4; s++)
                {
                    float f = Mtof(33);
                    b.Add(t0 + s * q / 4f, q / 4f * 0.9f, t => Saw(f, t) * Mathf.Exp(-t * 18f), 0.28f);
                }
                for (int s = 0; s < 4; s++)
                {
                    float f = Mtof(acid[(i * 4 + s) % 16]); float cut = 0.5f + 0.5f * Mathf.Sin(i * 0.4f);
                    float lp = 0;
                    b.Add(t0 + s * q / 4f, q / 4f, t => { float x = Saw(f, t) * Mathf.Exp(-t * 9f); lp += (x - lp) * (0.08f + 0.3f * cut); return lp; }, 0.22f);
                }
            }
            return b.Clip("techno", 0.8f);
        }

        // Kellerjazz: 96 bpm swing, walking bass, ride, soft piano comping on ii-V-I-VI
        static AudioClip Jazz()
        {
            var b = new Buf(96f, 16); float q = b.beat;
            int[][] chords = { new[] { 62, 65, 69, 72 }, new[] { 55, 59, 62, 65 }, new[] { 60, 64, 67, 71 }, new[] { 57, 61, 64, 67 } };
            int[] walk = { 38, 41, 45, 48, 43, 47, 50, 49, 36, 40, 43, 45, 45, 44, 43, 40 };
            for (int i = 0; i < 16; i++)
            {
                float t0 = i * q;
                float fb = Mtof(walk[i]);
                b.Add(t0, q * 0.95f, t => (Sin(fb, t) + 0.25f * Sin(fb * 2f, t)) * Mathf.Exp(-t * 3.5f) * Mathf.Min(1f, t * 200f), 0.6f);
                b.Add(t0, 0.5f, t => (Sin(5200f, t) * 0.3f + N() * 0.25f) * Mathf.Exp(-t * 9f), 0.12f);         // ding
                if (i % 2 == 1) b.Add(t0 + q * 0.66f, 0.3f, t => (Sin(5200f, t) * 0.3f + N() * 0.2f) * Mathf.Exp(-t * 12f), 0.09f);  // -a
                if (i % 2 == 1) b.Add(t0, 0.2f, t => N() * Mathf.Exp(-t * 20f), 0.08f);           // brushes on 2 and 4
                var ch = chords[i / 4];
                if (i % 4 == 1 || i % 4 == 3)
                    foreach (var m in ch) { float f = Mtof(m); b.Add(t0 + (i % 4 == 3 ? q * 0.66f : 0f), q * 1.2f, Tone(f, 3f, 0.4f), 0.09f); }
            }
            return b.Clip("jazz", 0.7f);
        }

        // Disco Inferno: 118 bpm, octave bass, open hats, claps, string stabs
        static AudioClip Disco()
        {
            var b = new Buf(118f, 16); float q = b.beat;
            int[] roots = { 45, 45, 50, 50, 43, 43, 48, 48 };
            int[][] chords = { new[] { 69, 72, 76 }, new[] { 69, 74, 77 }, new[] { 67, 71, 74 }, new[] { 67, 72, 76 } };
            for (int i = 0; i < 16; i++)
            {
                float t0 = i * q;
                b.Add(t0, 0.4f, Kick(55f, 90f, 9f), 0.9f);
                b.Add(t0 + q * 0.5f, 0.25f, Noise(12f), 0.2f);
                if (i % 2 == 1) b.Add(t0, 0.25f, Noise(16f), 0.32f);
                int root = roots[i / 2];
                for (int s = 0; s < 2; s++)
                {
                    float f = Mtof(root + (s == 1 ? 12 : 0));
                    b.Add(t0 + s * q / 2f, q / 2f * 0.85f, t => Saw(f, t) * 0.5f * Mathf.Exp(-t * 6f) + Sin(f, t) * 0.5f, 0.3f);
                }
                if (i % 2 == 1)
                    foreach (var m in chords[i / 4]) { float f = Mtof(m); b.Add(t0 + q * 0.5f, q * 0.4f, t => (Saw(f, t) * 0.4f + Sin(f * 1.003f, t)) * Mathf.Exp(-t * 7f), 0.08f); }
            }
            return b.Clip("disco", 0.75f);
        }

        // Bloco do Fim: 100 bpm samba batucada: surdos, tamborim, agogô, ganzá, a whistle
        static AudioClip Samba()
        {
            var b = new Buf(100f, 16); float q = b.beat;
            int[] tamb = { 1, 0, 1, 1, 0, 1, 1, 0, 1, 0, 1, 1, 0, 1, 0, 1 };
            for (int i = 0; i < 16; i++)
            {
                float t0 = i * q;
                bool strong = i % 2 == 1;
                b.Add(t0, 0.6f, t => Mathf.Sin(2f * Mathf.PI * (strong ? 62f : 70f) * t) * Mathf.Exp(-t * (strong ? 4f : 14f)), strong ? 0.9f : 0.45f);
                for (int s = 0; s < 4; s++)
                {
                    b.Add(t0 + s * q / 4f, 0.07f, Noise(60f), s == 0 ? 0.16f : 0.1f);                           // ganzá
                    if (tamb[(i % 4) * 4 + s] == 1) b.Add(t0 + s * q / 4f, 0.08f, t => (Sin(1250f, t) + N() * 0.4f) * Mathf.Exp(-t * 40f), 0.12f);
                }
                float ag = (i % 4 < 2) ? 820f : 1100f;
                b.Add(t0 + (i % 2) * q * 0.5f, 0.25f, t => (Sin(ag, t) + 0.5f * Sin(ag * 2.4f, t)) * Mathf.Exp(-t * 14f), 0.12f);
                if (i % 8 == 7) b.Add(t0, q * 0.9f, t => Sin(2600f + 300f * Sin(28f, t), t) * Mathf.Min(1f, t * 30f) * Mathf.Exp(-t * 2f), 0.07f);   // apito
                if (i % 4 == 2) b.Add(t0 + q * 0.25f, 0.35f, t => Sin(380f + 260f * Mathf.Sin(t * 9f), t) * Mathf.Exp(-t * 6f), 0.12f);        // cuíca
            }
            return b.Clip("samba", 0.75f);
        }

        // The Last Gala: a 1920s charleston, 200 bpm: tuba oom-pah, banjo on the off-beat, a clarinet tune
        static AudioClip Charleston()
        {
            var b = new Buf(200f, 32); float q = b.beat;
            int[] bass = { 38, 45, 43, 50, 36, 43, 45, 40 };
            int[][] chords = { new[] { 62, 66, 69 }, new[] { 67, 71, 74 }, new[] { 64, 67, 71 }, new[] { 69, 73, 76 } };
            int[] tune = { 74, 0, 71, 74, 0, 76, 74, 71, 69, 0, 71, 0, 67, 69, 71, 74, 76, 0, 74, 76, 78, 76, 74, 0, 71, 69, 67, 0, 66, 67, 69, 0 };
            for (int i = 0; i < 32; i++)
            {
                float t0 = i * q;
                if (i % 2 == 0) { float f = Mtof(bass[(i / 4) % 8]); b.Add(t0, q * 0.9f, t => (Sin(f, t) + 0.6f * Sin(f * 2f, t) + 0.2f * Sq(f, t)) * Mathf.Exp(-t * 4f), 0.45f); }
                else
                {
                    foreach (var m in chords[(i / 8) % 4]) { float f = Mtof(m); b.Add(t0, 0.22f, t => (Saw(f, t) * 0.5f + Sin(f, t)) * Mathf.Exp(-t * 18f), 0.1f); }
                    b.Add(t0, 0.12f, Noise(25f), 0.18f);
                }
                if (tune[i] > 0)
                {
                    float f = Mtof(tune[i]);
                    b.Add(t0, q * 0.95f, t => (Sq(f * (1f + 0.006f * Sin(5.5f, t)), t) * 0.35f + Sin(f, t) * 0.65f) * Mathf.Min(1f, t * 40f) * Mathf.Exp(-t * 2.5f), 0.16f);
                }
            }
            return b.Clip("gala", 0.7f);
        }
    }
}
