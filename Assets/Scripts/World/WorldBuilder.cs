using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>Builds the Stralau / Treptow surroundings from the OpenStreetMap extract.</summary>
    public class WorldBuilder
    {
        public WorldData Data { get; private set; }
        public static WorldBuilder Current { get; private set; }       // for the map view
        public Terrain Terrain { get; private set; }
        readonly Transform root;

        public WorldBuilder(Transform root)
        {
            this.root = root;
            Current = this;
        }

        public void Build()
        {
            Data = WorldData.Load();
            Site.GroundY = Data.terrain.landY;
            BuildTerrain();
            Shops.Plan(Data, GroundAt);
            Allotments.Plan(Data, GroundAt);
            SecretParties.Plan(Data, GroundAt);      // the party street doors, before the facades are cut
            Entrances.Plan(this);                    // the real OSM doors, pinned to their walls before the facades are drawn
            BuildBuildings();
            Sidewalks.Plan(this);                  // which OSM footways and cycle tracks are pavements beside a street
            Junctions.Plan(this);                  // junction corners, lowered kerbs (after the pavement plan, before the pavements)
            BuildRoads();
            Sidewalks.Build(this, root);           // kerbs, Mosaikpflaster and slabs along every street
            Junctions.Build(this, root);           // rounded kerb corners, crossings, traffic lights, give-way and street-name signs
            new Places(this, root).Build();
            Allotments.Build(root);
            BuildPiers();
            ShoreGardens.Build(Data, root, GroundAt);
            Spreetunnel.Build(root, GroundAt);
            BuildTrees();
            Entrances.Build(this, root);           // doors, Tiefgarage ramps, fences, walls, hedges, gates, bollards, garages
            new StreetLife(this, root).Build();    // after the garages: no car parks across a driveway
            HouseNumbers.Build(this, root);        // blue number plates at every OSM address, beside the doors
            Werftkran.Build(this, root);           // the blue shipyard crane (Industriedenkmal Werftkran) on its jetty in the Spree
            Ankerplatz.Build(this, root);          // the gravel quay square by the Schiffskontor harbour, with its anchor
            Shops.Build(root);
            BuildSurroundings();
            SecretParties.Build(this, root);
            Cordon.Build(this, root);
            Riverside.Extras(root, GroundAt);      // the Spreepark Ferris wheel
            Landmarks.Build(this, root);           // Fernsehturm, Molecule Man, the barrier below the Elsenbrücke
        }

        public float GroundAt(float x, float z)
        {
            return Terrain.SampleHeight(new Vector3(x, 0, z)) + Terrain.transform.position.y;
        }

        // ------------------------------------------------------------------ terrain
        void BuildTerrain()
        {
            var t = Data.terrain;
            var b = Data.bounds;
            int res = t.res;
            var raw = Resources.Load<TextAsset>("World/heightmap").bytes;
            var heights = new float[res, res];
            float sizeX = b.xMax - b.xMin, sizeZ = b.zMax - b.zMin;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    int i = (z * res + x) * 2;
                    float h = (raw[i] | (raw[i + 1] << 8)) / 65535f;
                    var world = new Vector3(b.xMin + x / (float)(res - 1) * sizeX, 0, b.zMin + z / (float)(res - 1) * sizeZ);
                    if (Site.InPit(world)) h = 0f;               // dig the basement pit
                    else if (Site.InSlab(world)) h = (t.landY - 0.15f - t.minY) / t.height;
                    heights[z, x] = h;
                }

            var td = new TerrainData { heightmapResolution = res };
            td.size = new Vector3(sizeX, t.height, sizeZ);
            td.SetHeights(0, 0, heights);

            var layer = new TerrainLayer
            {
                diffuseTexture = Resources.Load<Texture2D>("World/colormap"),
                tileSize = new Vector2(sizeX, sizeZ),
                tileOffset = Vector2.zero,
                smoothness = 0.05f
            };
            td.terrainLayers = new[] { layer };
            td.alphamapResolution = 16;
            var alpha = new float[16, 16, 1];
            for (int i = 0; i < 16; i++) for (int j = 0; j < 16; j++) alpha[i, j, 0] = 1;
            td.SetAlphamaps(0, 0, alpha);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terrain (OSM)";
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(b.xMin, t.minY, b.zMin);
            Terrain = go.GetComponent<Terrain>();
            Terrain.heightmapPixelError = 2;
            Terrain.basemapDistance = 4000;
            Terrain.drawInstanced = false;   // instanced terrain does not draw correctly in the macOS player: the river showed through the banks
            var tmpl = Resources.Load<Material>("Materials/Terrain");
            if (tmpl != null) Terrain.materialTemplate = tmpl;
        }

        // ------------------------------------------------------------------ buildings
        public static List<Vector2> Poly(float[] p)
        {
            var l = new List<Vector2>(p.Length / 2);
            for (int i = 0; i + 1 < p.Length; i += 2) l.Add(new Vector2(p[i], p[i + 1]));
            return l;
        }

        void BuildBuildings()
        {
            var parent = new GameObject("OSM Buildings").transform;
            parent.SetParent(root, false);
            DbSystel.GroundAt = GroundAt; DbSystel.Root = parent;
            var chunks = new Dictionary<Vector2Int, MeshBuilder>();
            foreach (var bd in Data.buildings)
            {
                var poly = Poly(bd.p);
                if (poly.Count < 3) continue;
                if (bd.type == "carport" && Entrances.IsCarport(bd.id)) continue;   // a roof on posts, drawn in Entrances
                Vector2 c = Vector2.zero;
                foreach (var p in poly) c += p;
                c /= poly.Count;
                var cw = new Vector3(c.x, 0, c.y);
                if (Site.InSlab(cw)) continue;
                var key = new Vector2Int(Mathf.FloorToInt(c.x / 250f), Mathf.FloorToInt(c.y / 250f));
                if (!chunks.TryGetValue(key, out var mb)) chunks[key] = mb = new MeshBuilder();

                float baseY = float.MaxValue;
                foreach (var p in poly) baseY = Mathf.Min(baseY, GroundAt(p.x, p.y));
                baseY = Mathf.Max(baseY, Data.terrain.landY - 1.2f) - 0.4f;
                float top = baseY + 0.4f + bd.h;
                // the Lauben of the Kleingartenanlage "Alfred Kowalke"
                if (Allotments.IsLaube(bd.id)) { Allotments.Laube(mb, poly, baseY + 0.4f, bd); continue; }
                // Alt-Stralau: buildings described from the street (storeys, colours, windows, roofs, balconies)
                // the loft factory on Glasbläserallee and the Palmkernölspeicher: built by hand, with every floor inside
                if (Factories.Build(mb, bd, root, GroundAt)) continue;
                // the banks by the rescue ship: Kraftwerk Klingenberg and the cement works
                if (Riverside.Build(mb, bd, poly, baseY)) continue;
                if (Facades.TryGet(bd.id, out var facade)) { Facades.Build(mb, poly, baseY, facade); continue; }

                int variant = (int)(Mathf.Abs(bd.id) % 8);
                Material wall;
                bool windows = true;
                var tint = Roofs.ParseColour(bd.col);
                switch (bd.type)
                {
                    case "garage": case "garages": case "shed": case "hut": case "roof": case "kiosk": case "carport":
                        wall = Mats.Concrete; windows = false; break;
                    case "church": case "chapel":
                        wall = Mats.Brick; windows = false; break;
                    case "industrial": case "warehouse":
                        wall = variant % 2 == 0 ? Mats.Brick : Mats.Facade(5); break;
                    default:
                        // Berlin plaster colours: old buildings warm, post-war slabs grey and white
                        wall = tint.HasValue ? Mats.FacadeTint(tint.Value, bd.lv <= 4 && variant % 3 == 2) : Mats.FacadeTint(Palette[variant], bd.lv <= 5 && variant % 3 == 2);
                        break;
                }
                float area = Mathf.Abs(Triangulator.SignedArea(poly));
                string shape = bd.type == "church" || bd.type == "chapel" ? "pyramidal" : Roofs.ShapeFor(bd.roof, bd.type, area);
                float roofH = bd.rlv > 0 ? bd.rlv * 2.6f : 0f;
                // when the roof storeys are part of the OSM height, the walls stop below them
                float eave = shape != "flat" && bd.rlv > 0 ? Mathf.Max(baseY + 2.8f, top - roofH) : top;
                WallOwner = bd.id;
                AddWalls(mb, poly, baseY, eave, wall, windows);
                WallOwner = 0;
                var rc = Roofs.ParseColour(bd.rcol) ?? RoofColours[(variant + 3) % RoofColours.Length];
                Material roofMat = bd.type == "church" || bd.type == "chapel" ? Mats.HullRed : Mats.RoofTiles(rc);
                Roofs.Add(mb, poly, eave, shape, bd.type == "church" ? bd.h * 0.6f : roofH, roofMat, wall);
            }
            foreach (var kv in chunks)
                kv.Value.Build($"Buildings {kv.Key.x},{kv.Key.y}", parent, true);
        }

        static readonly Color[] Palette =
        {
            new Color(0.93f, 0.89f, 0.80f), new Color(0.88f, 0.80f, 0.64f), new Color(0.80f, 0.79f, 0.76f), new Color(0.86f, 0.70f, 0.58f),
            new Color(0.93f, 0.93f, 0.91f), new Color(0.70f, 0.72f, 0.71f), new Color(0.90f, 0.82f, 0.55f), new Color(0.74f, 0.62f, 0.55f),
        };
        static readonly Color[] RoofColours =
        {
            new Color(0.62f, 0.25f, 0.17f), new Color(0.50f, 0.22f, 0.16f), new Color(0.30f, 0.30f, 0.32f), new Color(0.66f, 0.33f, 0.2f), new Color(0.42f, 0.28f, 0.22f),
        };

        public static void AddExtrusion(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Material wall, bool windows)
        {
            AddWalls(mb, poly, y0, y1, wall, windows);
            mb.Polygon(Mats.Roof, poly, y1, true);
        }

        /// <summary>The building whose walls AddWalls is drawing (0: none), so garage doors can keep windows out.</summary>
        public static long WallOwner;
        static readonly List<(float o0, float o1)> garageCuts = new List<(float, float)>();

        public static void AddWalls(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Material wall, bool windows)
        {
            bool ccw = Triangulator.SignedArea(poly) > 0;
            float u = 0;
            int n = poly.Count;
            for (int k = 0; k < n; k++)
            {
                // walk the outline so the outside is on the right-hand side
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 0.05f) continue;
                Vector3 A0 = new Vector3(a.x, y0, a.y), B0 = new Vector3(b.x, y0, b.y);
                Vector3 A1 = new Vector3(a.x, y1, a.y), B1 = new Vector3(b.x, y1, b.y);
                float u0 = u / 3.4f, u1 = (u + len) / 3.4f;
                // windows start at street level: v=0 at ground floor bottom
                float v0 = -0.4f / 3.2f, v1 = (y1 - y0 - 0.4f) / 3.2f;
                if (!windows) { u0 = u * 0.5f; u1 = (u + len) * 0.5f; v0 = y0 * 0.5f; v1 = y1 * 0.5f; }
                // CCW outline in x/z → outside is on the right; quad A0,A1,B1,B0 faces outward
                if (windows && WallOwner != 0 && Entrances.GarageCuts(WallOwner, a, b, garageCuts))
                {
                    // garage doors in this wall: plain wall around them up to the first floor, windows elsewhere
                    var cuts = new List<float> { 0f, 1f };
                    foreach (var (g0, g1) in garageCuts) { cuts.Add(g0); cuts.Add(g1); }
                    cuts.Sort();
                    float gTop = Mathf.Min(y1, y0 + 3.2f);
                    for (int c = 0; c + 1 < cuts.Count; c++)
                    {
                        float t0 = cuts[c], t1 = cuts[c + 1];
                        if (t1 - t0 < 1e-4f) continue;
                        Vector2 p = Vector2.Lerp(a, b, t0), q = Vector2.Lerp(a, b, t1);
                        float uu0 = (u + len * t0) / 3.4f, uu1 = (u + len * t1) / 3.4f, mid = (t0 + t1) * 0.5f;
                        bool g = false; foreach (var (g0, g1) in garageCuts) if (mid > g0 && mid < g1) g = true;
                        float yb = y0;
                        if (g)
                        {
                            float vt = (gTop - y0 - 0.4f) / 3.2f;
                            mb.Quad(wall, new Vector3(p.x, y0, p.y), new Vector3(p.x, gTop, p.y), new Vector3(q.x, gTop, q.y), new Vector3(q.x, y0, q.y),
                                    new Vector2(0.02f, v0), new Vector2(0.02f, vt), new Vector2(0.08f, vt), new Vector2(0.08f, v0));
                            if (y1 <= gTop + 0.01f) continue;
                            yb = gTop;
                        }
                        float vb = (yb - y0 - 0.4f) / 3.2f;
                        mb.Quad(wall, new Vector3(p.x, yb, p.y), new Vector3(p.x, y1, p.y), new Vector3(q.x, y1, q.y), new Vector3(q.x, yb, q.y),
                                new Vector2(uu0, vb), new Vector2(uu0, v1), new Vector2(uu1, v1), new Vector2(uu1, vb));
                    }
                }
                else
                mb.Quad(wall, A0, A1, B1, B0, new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                u += len;
            }
        }

        // ------------------------------------------------------------------ roads
        void BuildRoads()
        {
            var parent = new GameObject("OSM Streets").transform;
            parent.SetParent(root, false);
            var surface = new Dictionary<Vector2Int, MeshBuilder>();
            var bridges = new MeshBuilder();
            float land = Data.terrain.landY;
            foreach (var r in Data.roads)
            {
                if (r.area == 1) continue;
                var pts = Poly(r.p);
                bool foot = r.hw == "footway" || r.hw == "path" || r.hw == "cycleway" || r.hw == "pedestrian" || r.hw == "track" || r.hw == "bridleway";
                Material m = foot ? FootSurface(r) : Mats.Asphalt;
                float lift = foot ? 0.05f : Sidewalks.RoadLift;   // asphalt low, so the kerb stands ~11 cm above it
                if (r.id == IronBridge.ParkwegId) { IronBridge.Build(this, parent, r); continue; }   // the old iron footbridge over the tracks
                if (r.bridge == 1 && RiverBridge(pts, out float total))
                {
                    AddRiverBridge(bridges, m, pts, total, r.w, land + 0.6f + Mathf.Max(0, r.layer - 1) * 0.5f);
                    continue;
                }
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    Vector2 mid = (a + b) * 0.5f;
                    var midW = new Vector3(mid.x, 0, mid.y);
                    if (Site.InRampOpening(midW)) continue;
                    if (foot && Sidewalks.Owns(r.id, i)) continue;   // a pavement or cycle track beside a street: raised, in Sidewalks
                    if (r.bridge == 1)
                    {
                        float deck = land + 0.6f + Mathf.Max(0, r.layer - 1) * 0.5f;
                        AddRoadSegment(bridges, m, a, b, r.w, deck, deck, true);
                        continue;
                    }
                    var key = new Vector2Int(Mathf.FloorToInt(mid.x / 250f), Mathf.FloorToInt(mid.y / 250f));
                    if (!surface.TryGetValue(key, out var mb)) surface[key] = mb = new MeshBuilder();
                    // in pieces of at most 4 m, so the ribbon follows the ground instead of bridging a dip in the air
                    float segL = (b - a).magnitude;
                    int nP = Mathf.Max(1, Mathf.CeilToInt(segL / 4f));
                    for (int k = 0; k < nP; k++)
                    {
                        Vector2 pa = Vector2.Lerp(a, b, k / (float)nP), pb = Vector2.Lerp(a, b, (k + 1) / (float)nP);
                        float ya = Site.InSlab(new Vector3(pa.x, 0, pa.y)) ? land + 0.06f : GroundAt(pa.x, pa.y);
                        float yb = Site.InSlab(new Vector3(pb.x, 0, pb.y)) ? land + 0.06f : GroundAt(pb.x, pb.y);
                        AddRoadSegment(mb, m, pa, pb, r.w, ya + lift, yb + lift, false, k == 0, k == nP - 1);
                    }
                }
            }
            foreach (var kv in surface) kv.Value.Build($"Streets {kv.Key.x},{kv.Key.y}", parent, false);
            bridges.Build("Bridges", parent, true);
        }

        /// <summary>A long bridge whose middle stands over the river (the Elsenbrücke): it gets an arched deck and river piers.</summary>
        bool RiverBridge(List<Vector2> pts, out float total)
        {
            total = 0f;
            for (int i = 0; i + 1 < pts.Count; i++) total += (pts[i + 1] - pts[i]).magnitude;
            if (total < 60f) return false;
            Vector2 mid = PointAlong(pts, total * 0.5f, out _);
            return GroundAt(mid.x, mid.y) < Data.terrain.landY - 2f;
        }

        static Vector2 PointAlong(List<Vector2> pts, float dist, out Vector2 dir)
        {
            dir = Vector2.right;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                float l = (pts[i + 1] - pts[i]).magnitude;
                if (l < 1e-4f) continue;
                dir = (pts[i + 1] - pts[i]) / l;
                if (dist <= l) return pts[i] + dir * dist;
                dist -= l;
            }
            return pts[pts.Count - 1];
        }

        /// <summary>Arched deck in short pieces (boats pass under the middle), and heavy concrete river piers that block them.</summary>
        public static readonly List<Vector3> RiverPiers = new List<Vector3>();
        void AddRiverBridge(MeshBuilder mb, Material m, List<Vector2> pts, float total, float w, float deck)
        {
            int n = Mathf.Max(4, Mathf.CeilToInt(total / 6f));
            float Y(float t) => deck + 3.4f * Mathf.Sin(Mathf.PI * t);
            for (int k = 0; k < n; k++)
            {
                float t0 = k / (float)n, t1 = (k + 1) / (float)n;
                Vector2 a = PointAlong(pts, t0 * total, out _), b = PointAlong(pts, t1 * total, out _);
                AddRoadSegment(mb, m, a, b, w, Y(t0), Y(t1), true);
            }
            // two river piers, each a long concrete block with pointed cutwaters, under the deck
            int piers = total > 80f ? 2 : 1;
            for (int k = 1; k <= piers; k++)
            {
                float t = k / (float)(piers + 1);
                Vector2 c = PointAlong(pts, t * total, out Vector2 dir);
                if (GroundAt(c.x, c.y) > Data.terrain.landY - 1f) continue;   // stands on land: no river pier
                float top = Y(t) - 1.2f;
                var rot = Matrix4x4.TRS(new Vector3(c.x, 0, c.y), Quaternion.LookRotation(new Vector3(-dir.y, 0, dir.x)), Vector3.one);
                // the long axis runs across the bridge (along the river), so local z = across the deck
                float half = w * 0.5f + 1.2f;
                mb.Transform = rot;
                mb.Box(Mats.Concrete, new Vector3(-1.6f, -6f, -half), new Vector3(1.6f, top, half));
                mb.Box(Mats.Concrete, new Vector3(-2.0f, top - 0.6f, -half - 0.3f), new Vector3(2.0f, top, half + 0.3f));   // cap
                for (int e = -1; e <= 1; e += 2)
                {
                    // cutwater: a wedge at each end
                    Vector3 tip = new Vector3(0, 0, e * (half + 2.2f));
                    Vector3 l = new Vector3(-1.6f, 0, e * half), r2 = new Vector3(1.6f, 0, e * half);
                    var up = Vector3.up * (top - 0.6f + 6f); var dn = Vector3.down * 6f;
                    // both windings: the wedges are seen from every side and must not vanish
                    mb.Quad(Mats.Concrete, l + dn, l + up, tip + up, tip + dn, 0.5f);
                    mb.Quad(Mats.Concrete, tip + dn, tip + up, l + up, l + dn, 0.5f);
                    mb.Quad(Mats.Concrete, tip + dn, tip + up, r2 + up, r2 + dn, 0.5f);
                    mb.Quad(Mats.Concrete, r2 + dn, r2 + up, tip + up, tip + dn, 0.5f);
                    mb.Triangle(Mats.Concrete, l + up, r2 + up, tip + up, Vector2.zero, Vector2.right, Vector2.up);
                    mb.Triangle(Mats.Concrete, r2 + up, l + up, tip + up, Vector2.zero, Vector2.right, Vector2.up);
                }
                mb.Transform = Matrix4x4.identity;
                RiverPiers.Add(new Vector3(c.x, top, c.y));
            }
        }

        /// <summary>Paths by their OSM surface: the Spree paths are packed earth and gravel, not paving.</summary>
        static Material FootSurface(RoadData r)
        {
            switch (r.surf)
            {
                case "gravel": case "fine_gravel": case "compacted": case "dirt": case "ground": case "earth": case "unpaved": case "grass": case "mud": case "sand":
                    return Mats.Earth;
                case "asphalt": return Mats.Asphalt;
                case "wood": return Mats.PierWood;
                case "paving_stones": case "sett": case "concrete": case "concrete:plates": case "cobblestone": return Mats.Sidewalk;
                default: return r.hw == "path" || r.hw == "track" ? Mats.Earth : Mats.Sidewalk;
            }
        }

        static void AddRoadSegment(MeshBuilder mb, Material m, Vector2 a, Vector2 b, float w, float ya, float yb, bool bridge, bool extA = true, bool extB = true)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return;
            Vector2 dir = d / len;
            Vector2 n = new Vector2(-dir.y, dir.x) * (w * 0.5f);
            // extend each segment so consecutive segments overlap at bends (pieces of one straight segment just meet)
            Vector2 ext = dir * Mathf.Min(w * 0.5f, 3f);
            Vector2 a2 = extA ? a - ext : a, b2 = extB ? b + ext : b;
            Vector3 p0 = new Vector3(a2.x + n.x, ya, a2.y + n.y), p1 = new Vector3(b2.x + n.x, yb, b2.y + n.y);
            Vector3 p2 = new Vector3(b2.x - n.x, yb, b2.y - n.y), p3 = new Vector3(a2.x - n.x, ya, a2.y - n.y);
            float s = 0.25f;
            // n points left of dir; seen from above (x right, z up) p0(left)->p1(left fwd)->p2(right fwd)->p3: clockwise from above
            mb.Quad(m, p0, p1, p2, p3, new Vector2(0, 0), new Vector2(0, (b2 - a2).magnitude * s), new Vector2(w * s, (b2 - a2).magnitude * s), new Vector2(w * s, 0));
            if (bridge)
            {
                var down = Vector3.down * 1.2f;
                mb.Quad(Mats.Concrete, p3 + down, p2 + down, p1 + down, p0 + down);
                mb.Wall(Mats.Concrete, new Vector2(p0.x, p0.z), new Vector2(p1.x, p1.z), ya - 1.2f, ya + 1.1f, 0.3f);
                mb.Wall(Mats.Concrete, new Vector2(p3.x, p3.z), new Vector2(p2.x, p2.z), ya - 1.2f, ya + 1.1f, 0.3f);
            }
        }

        // ------------------------------------------------------------------ piers
        public List<PierData> Piers => new List<PierData>(Data.piers);

        void BuildPiers()
        {
            var mb = new MeshBuilder();
            float deck = Data.terrain.landY - 0.45f;
            foreach (var p in Data.piers)
            {
                var pts = Poly(p.p);
                if (p.closed == 1 && pts.Count > 3)
                {
                    if (pts[0] == pts[pts.Count - 1]) pts.RemoveAt(pts.Count - 1);
                    mb.Polygon(Mats.PierWood, pts, deck, true, 0.5f);
                    foreach (var q in pts) mb.Box(Mats.PierWood, new Vector3(q.x - 0.15f, -3f, q.y - 0.15f), new Vector3(q.x + 0.15f, deck, q.y + 0.15f));
                    continue;
                }
                float w = Mathf.Clamp(p.w <= 0 ? 2.5f : p.w, 1.6f, 4f);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    mb.Wall(Mats.PierWood, pts[i], pts[i + 1], deck - 0.25f, deck, w, 0.5f);
                    Vector2 d = (pts[i + 1] - pts[i]);
                    int posts = Mathf.Max(1, (int)(d.magnitude / 3f));
                    Vector2 nrm = new Vector2(-d.normalized.y, d.normalized.x) * (w * 0.5f - 0.1f);
                    for (int k = 0; k <= posts; k++)
                    {
                        Vector2 q = Vector2.Lerp(pts[i], pts[i + 1], k / (float)posts);
                        foreach (var s in new[] { 1f, -1f })
                        {
                            Vector2 pp = q + nrm * s;
                            mb.Box(Mats.Trunk, new Vector3(pp.x - 0.12f, -3f, pp.y - 0.12f), new Vector3(pp.x + 0.12f, deck + 0.35f, pp.y + 0.12f));
                        }
                    }
                }
            }
            mb.Build("Piers / Stege", root, true);
        }

        // ------------------------------------------------------------------ trees
        void BuildTrees()
        {
            StreetTrees = 0;
            var parent = new GameObject("Trees").transform;
            parent.SetParent(root, false);
            var chunks = new Dictionary<Vector2Int, MeshBuilder>();
            var t = Data.trees;
            var rng = new System.Random(3);
            // street trees beside drivable roads: smaller crowns, lifted high, so the view from the bus stays clear
            var grid = new Dictionary<Vector2Int, List<(Vector2 a, Vector2 b, float r)>>();
            foreach (var r in Data.roads)
            {
                if (r.area == 1 || !(r.hw == "residential" || r.hw == "tertiary" || r.hw == "secondary" || r.hw == "primary" ||
                                     r.hw == "living_street" || r.hw == "unclassified" || r.hw == "service")) continue;
                for (int i = 0; i + 3 < r.p.Length; i += 2)
                {
                    var a = new Vector2(r.p[i], r.p[i + 1]); var b = new Vector2(r.p[i + 2], r.p[i + 3]);
                    float reach = r.w * 0.5f + 6f;
                    int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach) / 20f), x1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x) + reach) / 20f);
                    int z0 = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach) / 20f), z1 = Mathf.FloorToInt((Mathf.Max(a.y, b.y) + reach) / 20f);
                    for (int gx = x0; gx <= x1; gx++)
                        for (int gz = z0; gz <= z1; gz++)
                        {
                            var k = new Vector2Int(gx, gz);
                            if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<(Vector2, Vector2, float)>();
                            l.Add((a, b, reach));
                        }
                }
            }
            bool ByRoad(float x, float z)
            {
                if (!grid.TryGetValue(new Vector2Int(Mathf.FloorToInt(x / 20f), Mathf.FloorToInt(z / 20f)), out var l)) return false;
                var p = new Vector2(x, z);
                foreach (var (a, b, reach) in l)
                {
                    Vector2 ab = b - a;
                    float tt = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    if ((p - (a + ab * tt)).sqrMagnitude < reach * reach) return true;
                }
                return false;
            }
            for (int i = 0; i + 3 < t.Length; i += 4)
            {
                float x = t[i], z = t[i + 1], s = t[i + 2];
                int kind = (int)t[i + 3];
                var key = new Vector2Int(Mathf.FloorToInt(x / 250f), Mathf.FloorToInt(z / 250f));
                if (!chunks.TryGetValue(key, out var mb)) chunks[key] = mb = new MeshBuilder();
                var tw = new Vector3(x, 0, z);
                if (Site.HouseAt(tw, 1.5f) >= 0 || Site.InRampOpening(tw) || Allotments.NearLaube(new Vector2(x, z))) continue;
                float y = Site.InSlab(tw) ? Data.terrain.landY - 0.03f : GroundAt(x, z);
                if (y < Data.terrain.landY - 1.0f) continue;
                Trees.Add(tw);
                if (kind != 2 && ByRoad(x, z)) { AddStreetTree(mb, new Vector3(x, y, z), Mathf.Max(0.6f, s), rng.Next(3), (float)rng.NextDouble() * 360f); StreetTrees++; continue; }
                switch (kind)
                {
                    case 1: AddBirch(mb, new Vector3(x, y, z), s * 1.1f, (float)rng.NextDouble() * 360f); break;
                    case 2: AddConifer(mb, new Vector3(x, y, z), s * 1.1f); break;
                    case 3: AddTree(mb, new Vector3(x, y, z), Mathf.Max(0.5f, s), rng.Next(3), (float)rng.NextDouble() * 360f); break;
                    default: AddTree(mb, new Vector3(x, y, z), s * 1.15f, rng.Next(3), (float)rng.NextDouble() * 360f); break;
                }
            }
            foreach (var kv in chunks) kv.Value.Build($"Trees {kv.Key.x},{kv.Key.y}", parent, false);
        }

        public static void AddTree(MeshBuilder mb, Vector3 p, float s, int variant, float yaw)
        {
            float trunkH = 3.2f * s, r = 0.22f * s;
            var saved = mb.Transform;
            mb.Transform = saved * Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            Prism(mb, Mats.Trunk, Vector3.zero, r, trunkH + 1.5f * s, 5);
            // canopy: three overlapping low-poly blobs
            Blob(mb, Mats.Leaves(variant), new Vector3(0, trunkH + 2.6f * s, 0), new Vector3(3.2f, 2.9f, 3.2f) * s);
            Blob(mb, Mats.Leaves(variant + 1), new Vector3(1.3f * s, trunkH + 1.8f * s, 0.6f * s), new Vector3(2.2f, 2.0f, 2.2f) * s);
            Blob(mb, Mats.Leaves(variant), new Vector3(-1.1f * s, trunkH + 2.0f * s, -0.9f * s), new Vector3(2.3f, 2.1f, 2.3f) * s);
            mb.Transform = saved;
        }

        public static int StreetTrees;

        /// <summary>
        /// A pruned street tree: a tall clean trunk and a compact crown starting about 5.5 m up, about half as wide as a
        /// park tree, so the driver's view down the street (and the camera behind the bus) is not buried in leaves.
        /// </summary>
        public static void AddStreetTree(MeshBuilder mb, Vector3 p, float s, int variant, float yaw)
        {
            float k = Mathf.Clamp(s, 0.7f, 1.2f);
            float crownBase = 5.6f, r = 0.2f * k;
            var saved = mb.Transform;
            mb.Transform = saved * Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            Prism(mb, Mats.Trunk, Vector3.zero, r, crownBase + 1.2f, 5);
            Blob(mb, Mats.Leaves(variant), new Vector3(0, crownBase + 1.6f * k, 0), new Vector3(1.6f, 1.8f, 1.6f) * k);
            Blob(mb, Mats.Leaves(variant + 1), new Vector3(0.6f * k, crownBase + 1.0f * k, 0.3f * k), new Vector3(1.1f, 1.2f, 1.1f) * k);
            Blob(mb, Mats.Leaves(variant), new Vector3(-0.5f * k, crownBase + 1.2f * k, -0.4f * k), new Vector3(1.2f, 1.3f, 1.2f) * k);
            mb.Transform = saved;
        }

        /// <summary>Where the trees stand (x/z), so parked cars and props can keep clear of them.</summary>
        public static readonly List<Vector3> Trees = new List<Vector3>();

        static Material BirchBark => Mats.Colored(new Color(0.86f, 0.85f, 0.8f), 0.1f);

        /// <summary>A birch: slim white trunk, narrow airy crown of light green.</summary>
        public static void AddBirch(MeshBuilder mb, Vector3 p, float s, float yaw)
        {
            var saved = mb.Transform;
            mb.Transform = saved * Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            Prism(mb, BirchBark, Vector3.zero, 0.13f * s, 7.5f * s, 5, 0.5f);
            var leaf = Mats.Colored(new Color(0.42f, 0.55f, 0.22f), 0.05f);
            Blob(mb, leaf, new Vector3(0, 6.2f * s, 0), new Vector3(1.7f, 2.8f, 1.7f) * s);
            Blob(mb, leaf, new Vector3(0.5f * s, 4.4f * s, 0.3f * s), new Vector3(1.4f, 2.0f, 1.4f) * s);
            mb.Transform = saved;
        }

        /// <summary>A pine/spruce: dark green cone in three tiers.</summary>
        public static void AddConifer(MeshBuilder mb, Vector3 p, float s)
        {
            var saved = mb.Transform;
            mb.Transform = saved * Matrix4x4.Translate(p);
            Prism(mb, Mats.Trunk, Vector3.zero, 0.2f * s, 3f * s, 5);
            var needles = Mats.Colored(new Color(0.13f, 0.25f, 0.14f), 0.05f);
            for (int k = 0; k < 3; k++)
                Prism(mb, needles, new Vector3(0, (1.6f + k * 2.2f) * s, 0), (2.4f - k * 0.65f) * s, 3.2f * s, 7, 0.05f);
            mb.Transform = saved;
        }

        public static void Prism(MeshBuilder mb, Material m, Vector3 basePos, float r, float h, int sides, float topScale = 0.7f)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 b0 = basePos + d0 * r, b1 = basePos + d1 * r;
                Vector3 t0 = basePos + d0 * r * topScale + Vector3.up * h, t1 = basePos + d1 * r * topScale + Vector3.up * h;
                mb.Quad(m, b0, t0, t1, b1);
            }
        }

        static readonly Vector3[] ico = BuildIco();
        static Vector3[] BuildIco()
        {
            // octahedron subdivided once → 32 triangles, good enough for a tree canopy
            var baseTris = new List<Vector3>();
            Vector3[] v = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            int[,] f = { { 0, 4, 3 }, { 0, 3, 5 }, { 0, 5, 2 }, { 0, 2, 4 }, { 1, 3, 4 }, { 1, 5, 3 }, { 1, 2, 5 }, { 1, 4, 2 } };
            for (int i = 0; i < 8; i++)
            {
                Vector3 a = v[f[i, 0]], b = v[f[i, 1]], c = v[f[i, 2]];
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                baseTris.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
            }
            return baseTris.ToArray();
        }

        public static void Blob(MeshBuilder mb, Material m, Vector3 c, Vector3 scale)
        {
            for (int i = 0; i < ico.Length; i += 3)
            {
                Vector3 a = c + Vector3.Scale(ico[i], scale), b = c + Vector3.Scale(ico[i + 1], scale), d = c + Vector3.Scale(ico[i + 2], scale);
                // make sure the triangle faces outward
                Vector3 n = Vector3.Cross(b - a, d - a);
                if (Vector3.Dot(n, (a + b + d) / 3f - c) < 0) { var t = b; b = d; d = t; }
                mb.Triangle(m, a, b, d, new Vector2(a.x, a.y) * 0.3f, new Vector2(b.x, b.y) * 0.3f, new Vector2(d.x, d.z) * 0.3f);
            }
        }

        // ------------------------------------------------------------------ beyond the map edge
        void BuildSurroundings()
        {
            var b = Data.bounds;
            float land = Data.terrain.landY - 0.3f;
            var mb = new MeshBuilder();
            const float R = 9000f;
            // ground ring around the terrain
            var g = Mats.Colored(new Color(0.40f, 0.42f, 0.36f), 0.05f);
            mb.Quad(g, new Vector3(-R, land, b.zMax), new Vector3(-R, land, R), new Vector3(R, land, R), new Vector3(R, land, b.zMax), 0.01f);
            mb.Quad(g, new Vector3(-R, land, -R), new Vector3(-R, land, b.zMin), new Vector3(R, land, b.zMin), new Vector3(R, land, -R), 0.01f);
            mb.Quad(g, new Vector3(-R, land, b.zMin), new Vector3(-R, land, b.zMax), new Vector3(b.xMin, land, b.zMax), new Vector3(b.xMin, land, b.zMin), 0.01f);
            mb.Quad(g, new Vector3(b.xMax, land, b.zMin), new Vector3(b.xMax, land, b.zMax), new Vector3(R, land, b.zMax), new Vector3(R, land, b.zMin), 0.01f);

            // distant Berlin blocks so the horizon is not empty
            var rng = new System.Random(1990);
            for (int i = 0; i < 900; i++)
            {
                float x = Mathf.Lerp(-4500, 5500, (float)rng.NextDouble());
                float z = Mathf.Lerp(-4000, 4500, (float)rng.NextDouble());
                if (x > b.xMin - 40 && x < b.xMax + 40 && z > b.zMin - 40 && z < b.zMax + 40) continue;
                float w = 18 + (float)rng.NextDouble() * 50, d = 14 + (float)rng.NextDouble() * 30;
                float h = 14 + (float)rng.NextDouble() * 12 + (rng.NextDouble() < 0.06 ? 40 : 0);
                var poly = new List<Vector2> { new Vector2(x, z), new Vector2(x + w, z), new Vector2(x + w, z + d), new Vector2(x, z + d) };
                AddExtrusion(mb, poly, land, land + h, Mats.Facade(rng.Next(8)), true);
            }

            // (the Fernsehturm is in Landmarks.cs: drawn without fog so it shows on the horizon)
            mb.Build("Berlin skyline", root, false);
        }
    }
}
