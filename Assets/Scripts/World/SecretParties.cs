using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Five secret parties for the last day: people who decided to spend it dancing. Two are in cellars (a stair down
    /// beside the building, through a hole in the ground), three on roofs (an outside steel stair up to a wooden deck).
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

            public Vector3 W(float x, float y, float z) => new Vector3(O.x + X.x * x + Z.x * z, y, O.y + X.y * x + Z.y * z);
            public float Yaw(float dx, float dz) { var w = X * dx + Z * dz; return Mathf.Atan2(w.x, w.y) * Mathf.Rad2Deg; }
            public Matrix4x4 Frame => Matrix4x4.TRS(new Vector3(O.x, 0, O.y), Quaternion.LookRotation(new Vector3(Z.x, 0, Z.y), Vector3.up), Vector3.one);
            public Vector2 Local(Vector3 p) { var d = new Vector2(p.x - O.x, p.z - O.y); return new Vector2(Vector2.Dot(d, X), Vector2.Dot(d, Z)); }
            public Vector3 Centre => W(Area.center.x, FloorY, Area.center.y);
        }

        public static readonly List<Venue> Venues = new List<Venue>();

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

        /// <summary>Inside one of the cellars (the room or the stair shaft), below street level.</summary>
        public static bool InBasement(Vector3 p)
        {
            foreach (var v in Venues)
            {
                if (!v.Basement || p.y > v.G - 0.1f) continue;
                var l = v.Local(p);
                if (Grow(v.Area, 0.4f).Contains(l) || Grow(v.Shaft, 0.3f).Contains(l)) return true;
            }
            return false;
        }
        static Rect Grow(Rect r, float m) => Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m);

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
                    bool ok = basement ? Cellar(v, poly) : RoofDeck(v, poly);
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
            Holes(v, mb, G, poly);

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
            Vector3 a = v.W(-RoomX - 0.3f, 0, RoomZ0 - 0.3f), b = v.W(RoomX + 0.3f, 0, RoomZ0 - 0.3f), c2 = v.W(RoomX + 0.3f, 0, ShaftZ1 + 0.3f), d = v.W(-RoomX - 0.3f, 0, ShaftZ1 + 0.3f);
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
        static void Holes(Venue v, MeshBuilder unused, float G, List<Vector2> poly)
        {
            var t = world.Terrain; if (t == null) return;
            var td = t.terrainData;
            int res = td.holesResolution;
            Vector3 tp = t.transform.position, size = td.size;
            float cx = size.x / res, cz = size.z / res;
            float xMin = float.MaxValue, xMax = float.MinValue, zMin = float.MaxValue, zMax = float.MinValue;
            foreach (var p in new[] { v.W(ShaftX0, 0, ShaftZ0), v.W(ShaftX1, 0, ShaftZ0), v.W(ShaftX1, 0, ShaftZ1), v.W(ShaftX0, 0, ShaftZ1) })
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
            var shaft = Rect.MinMaxRect(ShaftX0 + 0.05f, ShaftZ0 + 0.05f, ShaftX1 - 0.05f, ShaftZ1 - 0.05f);
            for (int j = 0; j < nz; j++)
            {
                int start = -1;
                for (int i = 0; i <= nx; i++)
                {
                    bool solid = false;
                    if (i < nx)
                    {
                        var q = new Vector3(x0 + (i + 0.5f) * s, 0, z0 + (j + 0.5f) * s);
                        solid = !shaft.Contains(v.Local(q)) && !Triangulator.PointInPolygon(new Vector2(q.x, q.z), poly);
                    }
                    if (solid && start < 0) start = i;
                    if (!solid && start >= 0)
                    {
                        pave.Box(mat, new Vector3(x0 + start * s, G - 0.3f, z0 + j * s), new Vector3(x0 + i * s, G + 0.05f, z0 + (j + 1) * s), 0.5f);
                        start = -1;
                    }
                }
            }
            pave.Build("Cellar paving " + v.Key, v.Root, true);
        }

        // ================================================================== roof decks
        static bool RoofDeck(Venue v, List<Vector2> poly)
        {
            box = Roofs.Box(poly);
            const float gap = 1.6f, inset = 1.0f;
            // the steel stair: two lanes of switchback flights, X -1.15..1.15, from Z = gap outwards
            float depthGuess = 2.2f + 9 * 0.27f;
            // the deck: inside the roof edge, centred along the side, at most 18 x 14 m, and over the roof (not a courtyard)
            Rect DeckFor()
            {
                Vector2 toC = box.c - v.O;
                float cx0 = Vector2.Dot(toC, v.X), depthAll = -Vector2.Dot(toC, v.Z) * 2f;        // building depth from this side
                float alongHalf = (v.Z == box.u || v.Z == -box.u) ? box.W : box.L;
                float hw = Mathf.Min(alongHalf - inset, 9f), dp = Mathf.Min(depthAll - 2 * inset, 14f);
                var a = Rect.MinMaxRect(cx0 - hw, -inset - dp, cx0 + hw, -inset);
                if (a.xMin > -1.2f || a.xMax < 1.2f) a = Rect.MinMaxRect(Mathf.Min(a.xMin, -1.5f), a.yMin, Mathf.Max(a.xMax, 1.5f), a.yMax);
                return a;
            }
            float Coverage(Rect a)
            {
                int ins = 0, tot = 0;
                for (int i = 0; i <= 12; i++) for (int j = 0; j <= 12; j++)
                    {
                        var q = v.W(Mathf.Lerp(a.xMin, a.xMax, i / 12f), 0, Mathf.Lerp(a.yMin, a.yMax, j / 12f));
                        tot++; if (Triangulator.PointInPolygon(new Vector2(q.x, q.z), poly)) ins++;
                    }
                return ins / (float)tot;
            }
            bool found = false;
            float bestCov = -1f; (Vector2 n, float half, float along) bestSide = default;
            foreach (var (n, half, along) in Sides(true))
            {
                float otherHalf = n == box.u || n == -box.u ? box.W : box.L;
                if (Mathf.Abs(along) > otherHalf - 2.5f) continue;
                SetSide(v, n, half, along);
                float cov = Coverage(DeckFor());
                if (cov > bestCov) { bestCov = cov; bestSide = (n, half, along); }
                if (cov < 0.85f) continue;
                v.G = world.GroundAt(v.O.x, v.O.y);
                if (Clear(v, -1.4f, 1.4f, gap - 0.1f, gap + depthGuess + 0.3f, v.G + 0.3f, v.G + 9f)) { found = true; break; }
            }
            if (!found)
            {
                Debug.LogWarning($"[parties] {v.Key}: no clear side for the roof stair, using the one most over the roof");
                SetSide(v, bestSide.n, bestSide.half, bestSide.along);
                v.G = world.GroundAt(v.O.x, v.O.y);
            }
            float G = v.G = Mathf.Max(v.G, world.GroundAt(v.W(0, 0, gap + 2).x, v.W(0, 0, gap + 2).z));
            var area = DeckFor();
            if (area.width < 8f || area.height < 6f) return false;
            // how high is the roof? (the building collider, never the ground)
            float R = float.MinValue;
            for (float x = area.xMin; x <= area.xMax + 0.01f; x += 1f)
                for (float z = area.yMin; z <= gap; z += 1f)
                {
                    if (z > area.yMax && Mathf.Abs(x) > 1.2f) continue;          // beyond the deck only along the bridge
                    var o = v.W(x, G + 80f, z);
                    foreach (var h in Physics.RaycastAll(o, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore))
                        if (!(h.collider is TerrainCollider) && h.point.y > G + 2f) R = Mathf.Max(R, h.point.y);
                }
            if (R < G + 3f) return false;
            float D = v.FloorY = R + 0.22f;
            v.Area = area;

            // ---------------------------------------------------------------- the stair tower
            var mb = new MeshBuilder { Transform = v.Frame };
            var steel = Col(Hex(0x3b4046), 0.45f);
            var tread = Mats.Metallic(Hex(0x6d7177), 0.35f, 0.6f);
            float H = D - G;
            int flights = 2 * Mathf.CeilToInt(H / 3.4f);
            float fr = H / flights;
            int k = Mathf.CeilToInt(fr / 0.19f);
            float rise = fr / k, run = 0.27f;
            float zn0 = gap, zn1 = gap + 1.1f, zf0 = zn1 + k * run, zf1 = zf0 + 1.1f;
            for (int j = 0; j <= flights; j++)
            {
                float y = G + j * fr;
                bool near = j % 2 == 0;
                float a0 = near ? zn0 : zf0, a1 = near ? zn1 : zf1;
                mb.Box(tread, new Vector3(-1.15f, y - 0.12f, a0), new Vector3(1.15f, y + (j == 0 ? 0.02f : 0f), a1));
            }
            for (int j = 0; j < flights; j++)
            {
                float y = G + j * fr;
                bool up = j % 2 == 0;            // lane A (-X) goes out (+Z), lane B (+X) comes back
                float lx0 = up ? -1.15f : 0.05f, lx1 = up ? -0.05f : 1.15f;
                for (int s = 0; s < k; s++)
                {
                    float za = up ? zn1 + s * run : zf0 - (s + 1) * run, zb = za + run;
                    float ty = y + (s + 1) * rise;
                    mb.Box(tread, new Vector3(lx0, ty - 0.08f, za), new Vector3(lx1, ty, zb));
                }
                // stringers
                float y0 = y, y1 = y + fr;
                foreach (float sx in new[] { lx0, lx1 - 0.04f })
                    mb.Ramp(steel, new Vector3(sx + 0.02f, (up ? y0 : y1) - 0.15f, up ? zn1 : zn1), new Vector3(sx + 0.02f, (up ? y1 : y0) - 0.15f, zf0), 0.04f, 0.2f);
            }
            float topY = D + 1.15f;
            // corner posts, the mesh cage, the divider between the lanes
            foreach (var (px, pz) in new[] { (-1.2f, zn0), (1.2f, zn0), (-1.2f, zf1), (1.2f, zf1), (0f, zn1), (0f, zf0) })
                mb.Box(steel, new Vector3(px - 0.06f, G, pz - 0.06f), new Vector3(px + 0.06f, topY, pz + 0.06f));
            var cage = Mats.Mesh;
            mb.Box(cage, new Vector3(-0.03f, G + 0.02f, zn1), new Vector3(0.03f, D, zf0), 1.5f);
            mb.Box(cage, new Vector3(-1.25f, G + 2.4f, zn0), new Vector3(-1.19f, topY, zn1), 1.5f);       // entrance below
            mb.Box(cage, new Vector3(-1.25f, G + 0.02f, zn1), new Vector3(-1.19f, topY, zf1), 1.5f);
            mb.Box(cage, new Vector3(1.19f, G + 0.02f, zn0), new Vector3(1.25f, topY, zf1), 1.5f);
            mb.Box(cage, new Vector3(-1.25f, G + 0.02f, zf1 - 0.03f), new Vector3(1.25f, topY, zf1 + 0.03f), 1.5f);
            mb.Box(cage, new Vector3(-1.25f, G + 0.02f, zn0 - 0.03f), new Vector3(1.25f, D - 0.15f, zn0 + 0.03f), 1.5f);
            foreach (var (x0, x1) in new[] { (-1.25f, -1.0f), (1.0f, 1.25f) })
                mb.Box(cage, new Vector3(x0, D, zn0 - 0.03f), new Vector3(x1, topY, zn0 + 0.03f), 1.5f);
            // the bridge over the roof edge onto the deck, with rails
            mb.Box(tread, new Vector3(-1.0f, D - 0.12f, area.yMax - 0.2f), new Vector3(1.0f, D, zn0 + 0.05f));
            foreach (float sx in new[] { -1.0f, 0.96f })
            {
                mb.Box(steel, new Vector3(sx, D, area.yMax), new Vector3(sx + 0.04f, D + 1.1f, zn0));
            }
            mb.Build("Roof stair " + v.Key, v.Root, true);

            // ---------------------------------------------------------------- the deck
            var deck = new MeshBuilder { Transform = v.Frame };
            var wood = Mats.PierWood;
            deck.Box(wood, new Vector3(area.xMin, R - 0.25f, area.yMin), new Vector3(area.xMax, D, area.yMax), 0.4f);
            var glass = Mats.BalconyGlass;
            void Rail(float x0, float z0, float x1, float z1)
            {
                deck.Box(glass, new Vector3(Mathf.Min(x0, x1) - 0.03f, D + 0.05f, Mathf.Min(z0, z1) - 0.03f), new Vector3(Mathf.Max(x0, x1) + 0.03f, D + 1.05f, Mathf.Max(z0, z1) + 0.03f));
                deck.Box(steel, new Vector3(Mathf.Min(x0, x1) - 0.04f, D + 1.05f, Mathf.Min(z0, z1) - 0.04f), new Vector3(Mathf.Max(x0, x1) + 0.04f, D + 1.12f, Mathf.Max(z0, z1) + 0.04f));
            }
            Rail(area.xMin, area.yMin, area.xMax, area.yMin);
            Rail(area.xMin, area.yMin, area.xMin, area.yMax);
            Rail(area.xMax, area.yMin, area.xMax, area.yMax);
            Rail(area.xMin, area.yMax, -1.0f, area.yMax);
            Rail(1.0f, area.yMax, area.xMax, area.yMax);
            deck.Build("Roof deck " + v.Key, v.Root, true);

            v.Entrance = v.W(-1.8f, G, zn0 + 0.55f);
            v.ShotPos = v.W(area.xMax - 0.7f, D + 2.2f, area.yMax - 0.7f);
            v.ShotLook = v.W(area.center.x - 1f, D + 0.6f, area.yMin + 1.5f);
            // the light that gives it away from the street
            var bulb = new MeshBuilder { Transform = v.Frame };
            bulb.Box(Glow(Accent(v.Key), 2.5f), new Vector3(-1.45f, G + 2.5f, zn1 + 0.05f), new Vector3(-1.25f, G + 2.7f, zn1 + 0.25f));
            bulb.Build("Stair lamp " + v.Key, v.Root, false);
            Lamp(v.Root, v.W(-1.6f, G + 2.5f, zn1 + 0.15f), Accent(v.Key), 1.4f, 5f);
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
            Sticker(v, "BUNKER  -1\nno photos", new Vector3(ShaftX0 + 0.7f, v.G + 0.7f, ShaftZ1 + 0.31f), 180f, new Color(1f, 0.15f, 0.15f));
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
            Sticker(v, "DISCO 4 EVER\ntop floor", new Vector3(-1.29f, v.G + 1.5f, 3.2f), 90f, new Color(1f, 0.3f, 0.85f));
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
            Sticker(v, "BLOCO DO FIM\nsobe! go up!", new Vector3(-1.29f, v.G + 1.5f, 3.2f), 90f, new Color(1f, 0.85f, 0.1f));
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
            // the long table with a white cloth and the champagne tower
            float tz = r.yMax - 1.3f;
            s.Box(white, new Vector3(cx - 3f, D + 0.74f, tz - 0.45f), new Vector3(cx + 3f, D + 0.78f, tz + 0.45f));
            s.Box(white, new Vector3(cx - 3f, D + 0.1f, tz - 0.46f), new Vector3(cx + 3f, D + 0.74f, tz - 0.44f));
            foreach (float x in new[] { cx - 2.8f, cx + 2.8f })
                s.Box(Mats.Black, new Vector3(x - 0.05f, D, tz - 0.05f), new Vector3(x + 0.05f, D + 0.74f, tz + 0.05f));
            var glassM = Mats.Glass; var champagne = Glow(new Color(1f, 0.85f, 0.45f), 0.7f);
            for (int lvl = 0; lvl < 4; lvl++)
            {
                int m = 4 - lvl;
                for (int i = 0; i < m; i++) for (int j = 0; j < m; j++)
                    {
                        float x = cx - (m - 1) * 0.09f + i * 0.18f, z = tz - (m - 1) * 0.09f + j * 0.18f, y = D + 0.78f + lvl * 0.16f;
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
            Sticker(v, "R.S.V.P.\nThe Last Gala\nroof, black tie", new Vector3(-1.29f, v.G + 1.5f, 3.2f), 90f, new Color(1f, 0.82f, 0.4f));
            AddLight(v, new Vector3(cx, D + 2.6f, cz), new Color(1f, 0.8f, 0.5f), 1.6f, 9f, PartyLights.Mode.Steady);
            AddLight(v, new Vector3(cx, D + 1.4f, tz), new Color(1f, 0.75f, 0.4f), 1.0f, 4f, PartyLights.Mode.Flicker, 0.2f);
            // couples on the floor, guests at the table, a pianist
            for (int k = 0; k < 4; k++)
            {
                float x = cx - 3f + k * 2f, z = cz + (k % 2 == 0 ? -0.6f : 0.8f);
                Spot(v, x, z, x + 0.7f, z);
                Spot(v, x + 0.7f, z, x, z);
            }
            Spot(v, cx - 1.8f, tz - 0.9f, cx - 1.8f, tz);
            Spot(v, cx + 1.8f, tz - 0.9f, cx + 1.8f, tz);
            Spot(v, px, pz + 1.45f, px, pz, true, D);
            Keeper(v, cx + 0.4f, tz - 0.8f, cx, cz);    // the host, at the champagne tower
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
            host.transform.position = v.Basement ? v.W(0.5f, v.G - 0.6f, 1.9f) : v.Centre + Vector3.up * 1.5f;
            var src = host.AddComponent<AudioSource>();
            src.clip = clip; src.loop = true;
            src.volume = v.Basement ? 0.55f : 0.5f;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 60f;
            src.dopplerLevel = 0f;
            src.time = (index * 1.37f) % Mathf.Max(0.1f, clip.length);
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
