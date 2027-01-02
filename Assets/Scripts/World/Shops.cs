using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The shops you can walk into on Alt-Stralau: Kap Frida (café, no. 61), the Insel Cafe (bakery café,
    /// no. 60) and the EDEKA supermarket with Schäfer's bakery counter at the start of Stralau (no. 66,
    /// near the club Renate). Each gets a glazed shopfront with an open door cut into its building's ground
    /// floor (Facades leaves the gap) and a furnished room behind it.
    /// </summary>
    public static class Shops
    {
        public class Shop
        {
            public string name, kind;
            public long building;
            public Vector2 e0, e1;          // the facade edge, in the building outline's order
            public float t0, t1;            // the opening along e0→e1 (0..1)
            public Vector2 c, u, n;         // opening centre on the facade line, along the facade, outward normal
            public float width, depth;      // room size (width along the facade)
            public float floorY = float.NaN, height = 3f, streetY, buildingGround;
            public Vector3 P(float x, float y, float z) => new Vector3(c.x + u.x * x - n.x * z, floorY + y, c.y + u.y * x - n.y * z);
            public Vector2 P2(float x, float z) => c + u * x - n * z;
            public Vector3 Inside(float z = 3f) => P(0, 0.05f, z);
        }

        public static readonly List<Shop> All = new List<Shop>();

        static readonly (string name, string kind, Vector2 pos, float width, float depth, string street)[] Specs =
        {
            ("Kap Frida", "cafe", new Vector2(-112.9f, 192.7f), 9f, 8f, "Alt-Stralau"),
            ("Insel Cafe", "bakery", new Vector2(-73.7f, 150.0f), 8f, 7f, "Alt-Stralau"),
            ("EDEKA", "supermarket", new Vector2(-182.8f, 283.5f), 30f, 24f, "Alt-Stralau"),
            // the bike shop in the courtyard block Glasbläserallee 21-25 (OSM relation 11733012), shop window on Glasbläserallee
            ("Radladen.", "bikes", new Vector2(-25.9f, 430.8f), 18f, 10f, "Glasbläserallee"),
            // the bar on the ground floor of Glasbläserallee 25 (OSM node 9862655130, "Urbayn"): on the long north-east
            // side of the block, facing Flaschenkai and the Rummelsburger See, near its west corner
            ("URBAyN Berlin", "bar", new Vector2(-23.0f, 503.6f), 14f, 9f, "Flaschenkai"),
            // the care home Senioren- und Therapiezentrum Haus an der Spree, Bootsbauerstraße 17: living room + 20 rooms
            ("Haus an der Spree", "nursing", new Vector2(202.1f, 279.7f), 44f, 14f, "(garden path)"),   // the long garden front on the west side
            // Kita Seemöwe in the kindergarten block Glasbläserallee 7 (OSM way 1051870198): the group room on the ground floor,
            // its glass door on the short front towards Glasbläserallee
            ("Kita Seemöwe", "kita", new Vector2(-96.5f, 296.6f), 12f, 14f, "Glasbläserallee"),
        };

        public static Shop Find(string name) => All.Find(s => s.name == name);

        /// <summary>Picks the building, facade edge and room of each shop (before the buildings are built).</summary>
        public static void Plan(WorldData d, System.Func<float, float, float> groundAt)
        {
            All.Clear();
            foreach (var spec in Specs)
            {
                BuildingData best = null; List<Vector2> bestPoly = null; float bestD = 20f;
                foreach (var b in d.buildings)
                {
                    var poly = WorldBuilder.Poly(b.p);
                    if (poly.Count < 3) continue;
                    if (Triangulator.PointInPolygon(spec.pos, poly)) { best = b; bestPoly = poly; bestD = 0; break; }
                    foreach (var p in poly)
                        if ((p - spec.pos).magnitude < bestD) { bestD = (p - spec.pos).magnitude; best = b; bestPoly = poly; }
                }
                if (best == null) continue;
                // the facade edge that faces Alt-Stralau (the shop window is on the street), near the OSM point
                int ei = 0; float ed = float.MaxValue, et = 0;
                for (int i = 0; i < bestPoly.Count; i++)
                {
                    Vector2 a = bestPoly[i], b = bestPoly[(i + 1) % bestPoly.Count];
                    if ((b - a).magnitude < Mathf.Min(spec.width, 8f) * 0.8f) continue;
                    Vector2 eu = (b - a).normalized, en = new Vector2(eu.y, -eu.x);
                    Vector2 mid = (a + b) * 0.5f;
                    if (Triangulator.PointInPolygon(mid + en * 0.5f, bestPoly)) en = -en;
                    float street = StreetDistance(d, mid + en * 4f, spec.street);
                    float t = Mathf.Clamp01(Vector2.Dot(spec.pos - a, b - a) / (b - a).sqrMagnitude);
                    float dd = street * 2f + (spec.pos - (a + (b - a) * t)).magnitude * 0.5f;
                    if (dd < ed) { ed = dd; ei = i; et = t; }
                }
                Vector2 e0 = bestPoly[ei], e1 = bestPoly[(ei + 1) % bestPoly.Count];
                float len = (e1 - e0).magnitude;
                Vector2 u = (e1 - e0) / len;
                Vector2 n = new Vector2(u.y, -u.x);
                if (Triangulator.PointInPolygon((e0 + e1) * 0.5f + n * 0.5f, bestPoly)) n = -n;       // outward
                float w = Mathf.Min(spec.width, len - 1.2f);
                float along = Mathf.Clamp(et * len, w / 2 + 0.6f, len - w / 2 - 0.6f);
                var shop = new Shop { name = spec.name, kind = spec.kind, building = best.id, e0 = e0, e1 = e1, u = u, n = n, width = w };
                shop.c = e0 + u * along;
                // as deep as the building allows
                float depth = spec.depth;
                while (depth > 3f)
                {
                    bool ok = true;
                    foreach (var p in new[] { shop.P2(-w / 2 + 0.3f, depth), shop.P2(w / 2 - 0.3f, depth), shop.P2(0, depth) })
                        if (!Triangulator.PointInPolygon(p, bestPoly)) { ok = false; break; }
                    if (ok) break;
                    depth -= 0.5f;
                }
                shop.depth = depth;
                Vector2 kerb = shop.c + n * 2f;
                shop.streetY = groundAt(kerb.x, kerb.y);
                float open = spec.kind == "supermarket" ? Mathf.Min(16f, w) : spec.kind == "nursing" ? Mathf.Min(12f, w) : w;
                shop.t0 = (along - open / 2) / len;
                shop.t1 = (along + open / 2) / len;
                All.Add(shop);
                Debug.Log($"[shops] {shop.name}: building {best.id}, facade edge {len:0.0} m, room {w:0.0} x {depth:0.0} m");
            }
        }

        static float StreetDistance(WorldData d, Vector2 p, string name)
        {
            float best = 1e6f;
            foreach (var r in d.roads)
            {
                if (r.name != name) continue;
                var q = r.p;
                for (int i = 0; i + 3 < q.Length; i += 2)
                {
                    Vector2 a = new Vector2(q[i], q[i + 1]), ab = new Vector2(q[i + 2] - q[i], q[i + 3] - q[i + 1]);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
                }
            }
            return best;
        }

        /// <summary>The opening (0..1 along a→b) cut into this facade edge, if a shop has one there.</summary>
        public static bool Opening(long building, Vector2 a, Vector2 b, out float t0, out float t1, out float top)
        {
            foreach (var s in All)
            {
                if (s.building != building) continue;
                top = (float.IsNaN(s.floorY) ? 0 : s.floorY) + s.height;
                if ((s.e0 - a).sqrMagnitude < 0.01f && (s.e1 - b).sqrMagnitude < 0.01f) { t0 = s.t0; t1 = s.t1; return true; }
                if ((s.e1 - a).sqrMagnitude < 0.01f && (s.e0 - b).sqrMagnitude < 0.01f) { t0 = 1 - s.t1; t1 = 1 - s.t0; return true; }
            }
            t0 = t1 = top = 0;
            return false;
        }

        public static void SetFloor(long building, float ground, float storeyH)
        {
            foreach (var s in All)
                if (s.building == building)
                {
                    // the shop is at street level, even where the building's own base is lower (it reaches down to the water)
                    s.buildingGround = ground;
                    s.floorY = Mathf.Max(ground, s.streetY + 0.02f);
                    s.height = Mathf.Clamp(storeyH - 0.25f, 2.7f, 3.4f);
                }
        }


        // ------------------------------------------------------------------ interiors
        static System.Random rng;

        public static void Build(Transform root)
        {
            rng = new System.Random(66);
            ShopSpots.Clear();
            foreach (var s in All)
            {
                if (float.IsNaN(s.floorY)) continue;
                Debug.Log($"[shops] {s.name}: centre {s.c}, outward {s.n}, floor {s.floorY:0.00}, height {s.height:0.00}, depth {s.depth:0.0}");
                var solid = new MeshBuilder();
                var deco = new MeshBuilder();
                var go = new GameObject("Shop " + s.name);
                go.transform.SetParent(root, false);
                Room(s, solid, deco, go.transform);
                switch (s.kind)
                {
                    case "cafe": KapFrida(s, solid, deco, go.transform); break;
                    case "bakery": InselCafe(s, solid, deco, go.transform); break;
                    case "supermarket": Edeka(s, solid, deco, go.transform); break;
                    case "bikes": BikeShop(s, solid, deco, go.transform); break;
                    case "bar": Urbayn(s, solid, deco, go.transform); break;
                    case "nursing": NursingHome(s, solid, deco, go.transform); break;
                    case "kita": Kita(s, solid, deco, go.transform); break;
                }
                solid.Build(s.name + " (solid)", go.transform, true);
                deco.Build(s.name + " (deco)", go.transform, false);
            }
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>Floor, ceiling, walls, the glazed shopfront with its open door, lights.</summary>
        static void Room(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            float w = s.width / 2, D = s.depth, H = s.height;
            Material floor = s.kind == "cafe" || s.kind == "nursing" || s.kind == "kita" ? Mats.Parquet : Mats.Tiles;
            var wall = Mats.Colored(s.kind == "cafe" ? new Color(0.93f, 0.9f, 0.84f) : s.kind == "nursing" ? new Color(0.96f, 0.93f, 0.86f) : s.kind == "kita" ? new Color(0.99f, 0.95f, 0.82f) : new Color(0.95f, 0.95f, 0.93f), 0.1f);
            // floor slab (from below street level so there is no gap) and ceiling
            FixBox(solid, floor, s, -w, w, Mathf.Min(-0.45f, s.buildingGround - s.floorY - 0.5f), 0f, -0.6f, D);
            FixBox(solid, wall, s, -w, w, H, H + 0.1f, 0f, D);
            // back and side walls, inner face of the front wall beside the opening
            FixBox(solid, wall, s, -w - 0.15f, w + 0.15f, 0, H, D, D + 0.15f);
            FixBox(solid, wall, s, -w - 0.15f, -w, 0, H, 0, D);
            FixBox(solid, wall, s, w, w + 0.15f, 0, H, 0, D);
            float open = (s.t1 - s.t0) * (s.e1 - s.e0).magnitude / 2;
            if (open < w - 0.05f)
            {
                FixBox(solid, wall, s, -w, -open, 0, H, 0.05f, 0.25f);
                FixBox(solid, wall, s, open, w, 0, H, 0.05f, 0.25f);
            }
            // shopfront: dark frame, glass from the plinth to the top, an open double door in the middle
            var frame = Mats.Colored(new Color(0.15f, 0.16f, 0.17f), 0.5f);
            float door = s.kind == "supermarket" ? 1.2f : 0.75f;
            FixBox(solid, frame, s, -open, open, H - 0.15f, H, -0.05f, 0.1f);
            for (float x = -open; x <= open + 0.01f; x += Mathf.Max(1.2f, (open * 2) / Mathf.Max(1, Mathf.Round(open * 2 / 1.8f))))
                if (Mathf.Abs(x) > door - 0.05f) FixBox(solid, frame, s, x - 0.04f, x + 0.04f, 0, H, -0.05f, 0.1f);
            FixBox(solid, frame, s, -door - 0.06f, -door, 0, H, -0.05f, 0.1f);
            FixBox(solid, frame, s, door, door + 0.06f, 0, H, -0.05f, 0.1f);
            FixBox(solid, Mats.Glass, s, -open, -door - 0.06f, 0.05f, H - 0.15f, 0.0f, 0.04f);
            FixBox(solid, Mats.Glass, s, door + 0.06f, open, 0.05f, H - 0.15f, 0.0f, 0.04f);
            // the door leaves stand open, pushed inward
            FixBox(deco, Mats.Glass, s, -door, -door + 0.04f, 0.05f, H - 0.4f, 0.1f, door * 0.95f);
            FixBox(deco, Mats.Glass, s, door - 0.04f, door, 0.05f, H - 0.4f, 0.1f, door * 0.95f);
            // light panels and two lamps
            for (float z = 1.5f; z < D - 0.5f; z += 2.6f)
                for (float x = -w + 1.2f; x < w - 0.8f; x += 3.2f)
                    FixBox(deco, Mats.LampOn, s, x - 0.3f, x + 0.3f, H - 0.03f, H, z - 0.3f, z + 0.3f);
            for (int i = 0; i < (s.kind == "supermarket" ? 4 : 2); i++)
            {
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(parent, false);
                l.type = LightType.Point;
                float fx = s.kind == "supermarket" ? (i % 2 == 0 ? -w * 0.5f : w * 0.5f) : (i == 0 ? -w * 0.4f : w * 0.4f);
                float fz = s.kind == "supermarket" ? (i < 2 ? D * 0.3f : D * 0.75f) : D * 0.5f;
                l.transform.position = s.P(fx, H - 0.4f, fz);
                l.range = Mathf.Max(8f, D);
                bool warm = s.kind == "cafe" || s.kind == "bar";
                l.intensity = warm ? 1.1f : 1.4f;
                l.color = warm ? new Color(1f, 0.86f, 0.68f) : new Color(1f, 0.98f, 0.94f);
                l.shadows = LightShadows.None;
            }
        }

        /// <summary>A box in the shop's frame: x along the facade, y up from the floor, z inward.</summary>
        static void FixBox(MeshBuilder mb, Material m, Shop s, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var saved = mb.Transform;
            float yaw = Mathf.Atan2(-s.n.x, -s.n.y) * Mathf.Rad2Deg;      // local +z = inward
            mb.Transform = saved * Matrix4x4.TRS(V(s.c, s.floorY), Quaternion.Euler(0, yaw, 0), Vector3.one);
            // in this frame local +x must point along u; flip x if the rotation mirrors it
            Vector3 lx = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            if (Vector2.Dot(new Vector2(lx.x, lx.z), s.u) < 0) { float t = x0; x0 = -x1; x1 = -t; }
            mb.Box(m, new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1)), new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1)), 0.5f);
            mb.Transform = saved;
        }

        static void Label(Shop s, Transform parent, string text, float x, float y, float z, float size, Color c, bool facingOut = false)
        {
            var go = new GameObject("Label " + text);
            go.transform.SetParent(parent, false);
            go.transform.position = s.P(x, y, z);
            Vector3 n = new Vector3(s.n.x, 0, s.n.y);
            // a TextMesh reads from its -forward side
            go.transform.rotation = Quaternion.LookRotation(-n);      // every sign here faces the street side
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.characterSize = size; tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = c; tm.fontStyle = FontStyle.Bold;
        }

        static void Table(MeshBuilder solid, Shop s, float x, float z, float top, Material wood, Material metal, int chairs, float r = 0.38f)
        {
            FixBox(solid, metal, s, x - 0.04f, x + 0.04f, 0, top, z - 0.04f, z + 0.04f);
            FixBox(solid, metal, s, x - 0.25f, x + 0.25f, 0, 0.03f, z - 0.25f, z + 0.25f);
            FixBox(solid, wood, s, x - r, x + r, top - 0.04f, top, z - r, z + r);
            float seat = top > 0.9f ? 0.75f : 0.45f;
            for (int i = 0; i < chairs; i++)
            {
                float a = i * Mathf.PI * 2 / chairs + 0.4f;
                float cx = x + Mathf.Cos(a) * (r + 0.32f), cz = z + Mathf.Sin(a) * (r + 0.32f);
                FixBox(solid, wood, s, cx - 0.2f, cx + 0.2f, seat - 0.04f, seat, cz - 0.2f, cz + 0.2f);
                foreach (var dx in new[] { -0.16f, 0.16f }) foreach (var dz in new[] { -0.16f, 0.16f })
                    FixBox(solid, metal, s, cx + dx - 0.02f, cx + dx + 0.02f, 0, seat - 0.04f, cz + dz - 0.02f, cz + dz + 0.02f);
                if (top < 0.9f)
                {
                    float bx = x + Mathf.Cos(a) * (r + 0.5f), bz = z + Mathf.Sin(a) * (r + 0.5f);
                    FixBox(solid, wood, s, bx - 0.18f, bx + 0.18f, seat, seat + 0.42f, bz - 0.03f, bz + 0.03f);
                }
            }
        }

        static void Plant(MeshBuilder deco, Shop s, float x, float z, float h)
        {
            FixBox(deco, Mats.Colored(new Color(0.85f, 0.83f, 0.78f), 0.2f), s, x - 0.22f, x + 0.22f, 0, 0.45f, z - 0.22f, z + 0.22f);
            var leaves = Mats.Leaves(1);
            var saved = deco.Transform;
            deco.Transform = Matrix4x4.identity;
            WorldBuilder.Blob(deco, leaves, s.P(x, 0.45f + h * 0.5f, z), new Vector3(0.45f, h * 0.5f, 0.45f));
            deco.Transform = saved;
        }

        static void Coffee(MeshBuilder deco, Shop s, float x, float y, float z)
        {
            var chrome = Mats.Metal;
            FixBox(deco, chrome, s, x - 0.4f, x + 0.4f, y, y + 0.45f, z - 0.25f, z + 0.25f);
            FixBox(deco, Mats.Black, s, x - 0.35f, x + 0.35f, y + 0.45f, y + 0.5f, z - 0.2f, z + 0.2f);
            FixBox(deco, Mats.Colored(new Color(0.65f, 0.1f, 0.08f), 0.6f), s, x - 0.4f, x + 0.4f, y + 0.3f, y + 0.36f, z - 0.26f, z - 0.25f);
            FixBox(deco, Mats.Black, s, x + 0.5f, x + 0.75f, y, y + 0.55f, z - 0.15f, z + 0.15f);   // grinder
        }

        // ------------------------------------------------------------------ Kap Frida
        static void KapFrida(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            float w = s.width / 2, D = s.depth;
            var oak = Mats.Wood;
            var black = Mats.Colored(new Color(0.12f, 0.12f, 0.13f), 0.4f);
            var green = Mats.Colored(new Color(0.16f, 0.3f, 0.28f), 0.3f);
            // the counter stands out from the right wall, with room behind it for the barista: dark green front, oak top
            // and the cake display; behind her the back counter with the espresso machine and the cup shelves
            FixBox(solid, green, s, w - 2.2f, w - 1.55f, 0, 1.0f, 1.5f, D - 1.2f);
            FixBox(solid, oak, s, w - 2.25f, w - 1.5f, 1.0f, 1.06f, 1.45f, D - 1.15f);
            FixBox(solid, Mats.Glass, s, w - 2.2f, w - 1.6f, 1.06f, 1.45f, 1.6f, 3.0f);
            for (int i = 0; i < 6; i++)
            {
                float cz = 1.75f + i * 0.22f;
                var cake = Mats.Colored(i % 3 == 0 ? new Color(0.45f, 0.25f, 0.15f) : i % 3 == 1 ? new Color(0.95f, 0.88f, 0.75f) : new Color(0.85f, 0.3f, 0.35f), 0.3f);
                FixBox(deco, cake, s, w - 2.05f, w - 1.8f, 1.1f, 1.22f, cz - 0.08f, cz + 0.08f);
            }
            // the till at the end of the counter
            FixBox(deco, black, s, w - 2.0f, w - 1.7f, 1.06f, 1.2f, D - 1.9f, D - 1.55f);
            FixBox(deco, Mats.Colored(new Color(0.3f, 0.55f, 0.75f), 0.6f), s, w - 1.98f, w - 1.72f, 1.2f, 1.38f, D - 1.75f, D - 1.72f);
            FixBox(solid, black, s, w - 0.75f, w - 0.02f, 0, 0.95f, 1.5f, D - 1.2f);
            FixBox(solid, oak, s, w - 0.78f, w - 0.02f, 0.95f, 1.0f, 1.45f, D - 1.15f);
            Coffee(deco, s, w - 0.45f, 1.0f, D * 0.5f);
            Coffee(deco, s, w - 0.45f, 1.0f, D * 0.5f - 1.6f);
            // shelves with cups behind the counter
            for (int k = 0; k < 3; k++)
            {
                FixBox(deco, oak, s, w - 0.3f, w - 0.02f, 1.4f + k * 0.4f, 1.44f + k * 0.4f, 2.0f, D - 1.0f);
                for (float z = 2.2f; z < D - 1.2f; z += 0.25f)
                    FixBox(deco, Mats.PaintWhite, s, w - 0.22f, w - 0.1f, 1.44f + k * 0.4f, 1.56f + k * 0.4f, z - 0.05f, z + 0.05f);
            }
            // cups waiting on the counter
            for (int k = 0; k < 3; k++)
                FixBox(deco, Mats.PaintWhite, s, w - 1.98f, w - 1.88f, 1.06f, 1.16f, D * 0.5f + k * 0.3f, D * 0.5f + k * 0.3f + 0.1f);
            // tables: two by the window, three further in; a long bench with cushions on the back wall
            Table(solid, s, -w + 1.2f, 1.4f, 0.75f, oak, black, 2);
            Table(solid, s, -w + 3.2f, 1.4f, 0.75f, oak, black, 2);
            Table(solid, s, -w + 1.2f, D * 0.55f, 0.75f, oak, black, 3);
            Table(solid, s, -w + 3.4f, D * 0.55f, 0.75f, oak, black, 4, 0.45f);
            Table(solid, s, 0.4f, D * 0.5f, 1.05f, oak, black, 2, 0.32f);
            FixBox(solid, oak, s, -w + 0.2f, w - 1.4f, 0, 0.45f, D - 0.65f, D - 0.05f);
            FixBox(deco, Mats.Fabric(new Color(0.55f, 0.6f, 0.52f)), s, -w + 0.25f, w - 1.45f, 0.45f, 0.55f, D - 0.6f, D - 0.1f);
            for (float x = -w + 1.0f; x < w - 2f; x += 1.8f) Table(solid, s, x, D - 1.3f, 0.75f, oak, black, 0, 0.35f);
            Plant(deco, s, -w + 0.4f, 0.6f, 1.2f);
            Plant(deco, s, w - 1.5f, D - 0.5f, 1.6f);
            // pendant lamps
            for (float x = -w + 1.2f; x < w - 1.2f; x += 2.0f)
            {
                FixBox(deco, black, s, x - 0.01f, x + 0.01f, s.height - 0.8f, s.height, D * 0.55f - 0.01f, D * 0.55f + 0.01f);
                FixBox(deco, Mats.LampOn, s, x - 0.15f, x + 0.15f, s.height - 0.95f, s.height - 0.8f, D * 0.55f - 0.15f, D * 0.55f + 0.15f);
            }
            // chalkboard menu
            FixBox(deco, Mats.Colored(new Color(0.1f, 0.12f, 0.11f), 0.1f), s, -1.2f, 1.2f, 1.4f, 2.4f, D - 0.05f, D);
            Label(s, parent, "KAP FRIDA", 0, 2.2f, D - 0.07f, 0.018f, new Color(0.95f, 0.93f, 0.85f));
            Label(s, parent, "Flat White 3,90\nCappuccino 3,60\nKuchen 4,20\nFrühstück bis 15 Uhr", 0, 1.8f, D - 0.07f, 0.008f, new Color(0.92f, 0.92f, 0.88f));
        }

        // ------------------------------------------------------------------ Insel Cafe
        static void InselCafe(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            float w = s.width / 2, D = s.depth;
            var wood = Mats.Wood;
            var steel = Mats.Metal;
            var counterFront = Mats.Colored(new Color(0.85f, 0.55f, 0.35f), 0.3f);
            // bakery counter across the room, glass display with bread, rolls, pretzels and cakes
            float cz = D - 2.2f;
            FixBox(solid, counterFront, s, -w + 0.4f, w - 1.6f, 0, 0.95f, cz - 0.4f, cz + 0.4f);
            FixBox(solid, steel, s, -w + 0.35f, w - 1.55f, 0.95f, 1.0f, cz - 0.45f, cz + 0.45f);
            FixBox(solid, Mats.Glass, s, -w + 0.45f, w - 1.65f, 1.0f, 1.4f, cz - 0.42f, cz - 0.35f);
            Color[] bakes = { new Color(0.72f, 0.45f, 0.2f), new Color(0.6f, 0.35f, 0.15f), new Color(0.85f, 0.65f, 0.35f), new Color(0.45f, 0.25f, 0.12f), new Color(0.9f, 0.8f, 0.6f) };
            for (float x = -w + 0.6f; x < w - 1.8f; x += 0.22f)
            {
                var m = Mats.Colored(bakes[rng.Next(bakes.Length)], 0.2f);
                FixBox(deco, m, s, x - 0.08f, x + 0.08f, 1.0f, 1.08f + (float)rng.NextDouble() * 0.06f, cz - 0.25f, cz - 0.05f);
                FixBox(deco, m, s, x - 0.08f, x + 0.08f, 1.0f, 1.07f, cz + 0.05f, cz + 0.25f);
            }
            // bread shelves with baskets on the back wall
            for (int k = 0; k < 4; k++)
            {
                FixBox(deco, wood, s, -w + 0.3f, w - 0.3f, 0.6f + k * 0.45f, 0.64f + k * 0.45f, D - 0.45f, D - 0.05f);
                for (float x = -w + 0.5f; x < w - 0.5f; x += 0.55f)
                    FixBox(deco, Mats.Colored(bakes[rng.Next(bakes.Length)], 0.2f), s, x - 0.22f, x + 0.22f, 0.64f + k * 0.45f, 0.82f + k * 0.45f, D - 0.4f, D - 0.12f);
            }
            Coffee(deco, s, w - 0.9f, 1.0f, cz);
            FixBox(solid, counterFront, s, w - 1.55f, w - 0.3f, 0, 1.0f, cz - 0.4f, cz + 0.4f);
            // drinks fridge, glowing
            FixBox(solid, Mats.Colored(new Color(0.9f, 0.9f, 0.9f), 0.3f), s, -w + 0.05f, -w + 0.75f, 0, 2.0f, 1.2f, 2.0f);
            FixBox(deco, Mats.LampOn, s, -w + 0.74f, -w + 0.76f, 0.2f, 1.85f, 1.3f, 1.9f);
            for (int k = 0; k < 4; k++)
                for (float z = 1.35f; z < 1.9f; z += 0.11f)
                    FixBox(deco, Mats.Colored(bakes[(k + (int)(z * 10)) % bakes.Length] * 0.6f + new Color(0.2f, 0.25f, 0.1f), 0.6f), s, -w + 0.4f, -w + 0.7f, 0.35f + k * 0.42f, 0.6f + k * 0.42f, z - 0.04f, z + 0.04f);
            // high tables by the window and two small tables
            Table(solid, s, -1.4f, 1.0f, 1.05f, wood, steel, 2, 0.3f);
            Table(solid, s, 1.4f, 1.0f, 1.05f, wood, steel, 2, 0.3f);
            Table(solid, s, -w + 1.6f, D * 0.45f, 0.75f, wood, steel, 3);
            Table(solid, s, w - 1.8f, D * 0.45f, 0.75f, wood, steel, 3);
            FixBox(deco, Mats.Colored(new Color(0.12f, 0.12f, 0.12f), 0.2f), s, -1.6f, 1.6f, 2.1f, 2.7f, D - 0.04f, D);
            Label(s, parent, "INSEL CAFE  ·  Backwaren", 0, 2.55f, D - 0.06f, 0.012f, new Color(0.98f, 0.85f, 0.5f));
            Label(s, parent, "Schrippe 0,45   Croissant 1,40   Kaffee 2,20   Pfannkuchen 1,60", 0, 2.25f, D - 0.06f, 0.0065f, Color.white);
        }

        // ------------------------------------------------------------------ Radladen. (bike shop, Glasbläserallee 21-25)
        /// <summary>The bikes for sale: every one can be ridden away (the owner gives them away today).</summary>
        public static readonly List<Gameplay.Bike> ShopBikes = new List<Gameplay.Bike>();

        static readonly (string model, Gameplay.BikeStyle style, Color colour, float speed)[] Stock =
        {
            ("Rennrad Aero", Gameplay.BikeStyle.Road, new Color(0.85f, 0.1f, 0.1f), 14.5f),
            ("Gravel Allroad", Gameplay.BikeStyle.Gravel, new Color(0.45f, 0.5f, 0.35f), 13.5f),
            ("Mountainbike Trail", Gameplay.BikeStyle.Mtb, new Color(0.1f, 0.35f, 0.75f), 12.4f),
            ("Fatbike Schnee", Gameplay.BikeStyle.Fat, new Color(0.95f, 0.5f, 0.05f), 10.5f),
            ("BMX Street", Gameplay.BikeStyle.Bmx, new Color(0.6f, 0.2f, 0.75f), 10f),
            ("Kinderrad 16\"", Gameplay.BikeStyle.Kids, new Color(0.3f, 0.75f, 0.85f), 7f),
            ("Stadtrad Classic", Gameplay.BikeStyle.City, new Color(0.15f, 0.3f, 0.2f), 12.4f),
            ("Hollandrad Oma", Gameplay.BikeStyle.Dutch, new Color(0.92f, 0.88f, 0.8f), 11f),
            ("Faltrad Mini", Gameplay.BikeStyle.Folding, new Color(0.85f, 0.85f, 0.85f), 10.5f),
            ("E-Bike Comfort", Gameplay.BikeStyle.Ebike, new Color(0.25f, 0.27f, 0.3f), 15f),
            ("Lastenrad Familie", Gameplay.BikeStyle.Cargo, new Color(0.75f, 0.1f, 0.2f), 11f),
        };
        public const string FlagshipModel = "VOLTSTROM X9";

        static void BikeShop(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            ShopBikes.Clear();
            float w = s.width / 2, D = s.depth;
            var red = new Color(0.82f, 0.12f, 0.12f);
            var dark = Mats.Colored(new Color(0.16f, 0.17f, 0.18f), 0.3f);
            var wood = Mats.Wood;
            float yaw = Mathf.Atan2(s.n.x, s.n.y) * Mathf.Rad2Deg;          // bikes face the door

            // two rows of bikes either side of the aisle, on low black plinths, each with a "GRATIS" tag
            var spots = new List<(float x, float z)>();
            for (int i = 0; i < 5; i++) spots.Add((-w + 1.0f + i * 1.0f, 2.3f));
            for (int i = 0; i < 5; i++) spots.Add((w - 1.0f - i * 1.0f, 2.3f));
            spots.Add((w - 2.2f, D - 4.2f));                                   // the cargo bike, further back
            FixBox(solid, dark, s, -w + 0.4f, -w + 5.6f, 0, 0.06f, 1.2f, 3.4f);
            FixBox(solid, dark, s, w - 5.6f, w - 0.4f, 0, 0.06f, 1.2f, 3.4f);
            for (int i = 0; i < Stock.Length && i < spots.Count; i++)
            {
                var (model, style, colour, speed) = Stock[i];
                var (x, z) = spots[i];
                var b = Gameplay.Bike.Create(parent, s.P(x, style == Gameplay.BikeStyle.Cargo ? 0f : 0.06f, z), yaw, colour, "Radladen",
                    $"Take the {model} (free today)", style, speed, model);
                ShopBikes.Add(b);
                // price tag on a little stand in front: old price crossed out, GRATIS
                float tz = z - 1.25f;
                FixBox(deco, Mats.Metal, s, x - 0.015f, x + 0.015f, 0, 1.05f, tz - 0.015f, tz + 0.015f);
                FixBox(deco, Mats.Colored(Color.white, 0.2f), s, x - 0.2f, x + 0.2f, 1.0f, 1.3f, tz - 0.01f, tz + 0.01f);
                Label(s, parent, model, x, 1.24f, tz - 0.02f, 0.0045f, new Color(0.1f, 0.1f, 0.12f));
                Label(s, parent, $"{(int)(speed * 3.6f)} km/h · statt {399 + i * 210},-", x, 1.15f, tz - 0.02f, 0.0038f, new Color(0.35f, 0.35f, 0.38f));
                Label(s, parent, "GRATIS", x, 1.06f, tz - 0.02f, 0.006f, red);
            }

            // the flagship on a lit round podium in the middle of the shop
            float px = -1.2f, pz = D - 3.4f;
            FixBox(solid, Mats.Colored(new Color(0.92f, 0.92f, 0.9f), 0.5f), s, px - 1.1f, px + 1.1f, 0, 0.25f, pz - 1.1f, pz + 1.1f);
            FixBox(deco, Mats.Colored(new Color(0.1f, 1f, 0.9f), 0.9f), s, px - 1.12f, px + 1.12f, 0.2f, 0.23f, pz - 1.12f, pz + 1.12f);
            var flag = Gameplay.Bike.Create(parent, s.P(px, 0.25f, pz), yaw + 35f, new Color(0.05f, 0.05f, 0.06f), "Radladen",
                $"Take the {FlagshipModel} (free today: the fastest bike on Stralau)", Gameplay.BikeStyle.SuperE, Gameplay.Bike.RideSpeed * 2f, FlagshipModel);
            ShopBikes.Add(flag);
            FixBox(deco, dark, s, px - 0.7f, px + 0.7f, 1.9f, 2.5f, pz + 1.0f, pz + 1.05f);
            Label(s, parent, FlagshipModel, px, 2.32f, pz + 0.98f, 0.012f, new Color(0.1f, 1f, 0.9f));
            Label(s, parent, $"Carbon · 2 Akkus · {(int)(Gameplay.Bike.RideSpeed * 7.2f)} km/h", px, 2.13f, pz + 0.98f, 0.0055f, Color.white);
            Label(s, parent, "GRATIS", px, 1.98f, pz + 0.98f, 0.008f, new Color(1f, 0.3f, 0.3f));
            var spot = new GameObject("Podium light").AddComponent<Light>();
            spot.transform.SetParent(parent, false);
            spot.type = LightType.Spot; spot.spotAngle = 50f; spot.range = 6f; spot.intensity = 3f;
            spot.color = new Color(0.8f, 1f, 1f); spot.shadows = LightShadows.None;
            spot.transform.position = s.P(px, s.height - 0.2f, pz);
            spot.transform.rotation = Quaternion.LookRotation(Vector3.down);

            // counter with the till on the left at the back, the workshop stand on the right
            float cx = -w + 2.8f, cz = D - 1.6f;
            FixBox(solid, wood, s, cx - 1.8f, cx + 1.8f, 0, 1.0f, cz - 0.35f, cz + 0.35f);
            FixBox(solid, dark, s, cx - 1.85f, cx + 1.85f, 1.0f, 1.04f, cz - 0.4f, cz + 0.4f);
            FixBox(deco, Mats.Black, s, cx + 0.6f, cx + 1.0f, 1.04f, 1.3f, cz - 0.1f, cz + 0.15f);
            // helmets and bottles on the left wall, tyres hanging on the right wall
            Color[] hel = { red, new Color(0.1f, 0.1f, 0.1f), new Color(0.95f, 0.95f, 0.95f), new Color(0.1f, 0.4f, 0.8f), new Color(0.95f, 0.75f, 0.1f) };
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < 5; i++)
                {
                    float z = 4.6f + i * 0.6f, y = 1.5f + k * 0.45f;
                    FixBox(deco, Mats.Colored(hel[(i + k) % hel.Length], 0.6f), s, -w + 0.02f, -w + 0.26f, y, y + 0.2f, z - 0.15f, z + 0.15f);
                }
            FixBox(deco, wood, s, -w + 0.02f, -w + 0.3f, 1.45f, 1.48f, 4.2f, 7.4f);
            FixBox(deco, wood, s, -w + 0.02f, -w + 0.3f, 1.9f, 1.93f, 4.2f, 7.4f);
            for (int i = 0; i < 6; i++)
            {
                float z = 4.2f + i * 0.55f;
                var c = s.P(w - 0.12f, 2.0f, z);
                var tmb = new MeshBuilder();
                for (int q = 0; q < 12; q++)
                {
                    float a0 = q * Mathf.PI / 6, a1 = (q + 1) * Mathf.PI / 6;
                    Vector3 o0 = new Vector3(0, Mathf.Sin(a0), Mathf.Cos(a0)) * 0.34f, o1 = new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1)) * 0.34f;
                    tmb.Box(Mats.Black, Vector3.Min(o0, o1) - new Vector3(0.03f, 0.03f, 0.03f), Vector3.Max(o0, o1) + new Vector3(0.03f, 0.03f, 0.03f));
                }
                var tg = tmb.Build("Tyre", parent, false);
                tg.transform.position = c;
                tg.transform.rotation = Quaternion.Euler(0, yaw + 90f, 0);
            }
            // workshop stand: a post with a clamp and a bike frame hanging in it, a tool board behind
            float wx = w - 1.6f, wz = D - 1.2f;
            FixBox(solid, Mats.Metal, s, wx - 0.04f, wx + 0.04f, 0, 1.3f, wz - 0.04f, wz + 0.04f);
            FixBox(solid, Mats.Metal, s, wx - 0.35f, wx + 0.35f, 0, 0.04f, wz - 0.3f, wz + 0.3f);
            FixBox(deco, Mats.Colored(new Color(0.2f, 0.45f, 0.3f), 0.2f), s, wx - 1.2f, wx + 1.2f, 1.2f, 2.3f, D - 0.04f, D);
            for (int i = 0; i < 7; i++) FixBox(deco, Mats.Metal, s, wx - 1.0f + i * 0.32f, wx - 0.96f + i * 0.32f, 1.4f, 1.4f + 0.2f + (i % 3) * 0.12f, D - 0.07f, D - 0.04f);
            // signs: the shop's name inside on the back wall and outside over the window
            FixBox(deco, Mats.Colored(Color.white, 0.2f), s, -2.5f, 2.5f, s.height - 0.75f, s.height - 0.15f, D - 0.04f, D);
            Label(s, parent, "Radladen.", 0, s.height - 0.45f, D - 0.06f, 0.02f, new Color(0.12f, 0.12f, 0.12f));
            FixBox(deco, Mats.Colored(new Color(0.97f, 0.97f, 0.95f), 0.2f), s, -3.6f, 3.6f, s.height + 0.05f, s.height + 0.95f, -0.16f, -0.08f);
            Label(s, parent, "Radladen.", 0, s.height + 0.5f, -0.18f, 0.06f, new Color(0.1f, 0.1f, 0.1f), true);
            Label(s, parent, "Heute alle Räder GRATIS", 0, 2.0f, -0.03f, 0.008f, red, true);
        }

        // ------------------------------------------------------------------ URBAyN Berlin (bar, Glasbläserallee 25)
        /// <summary>
        /// The bar, set up for a party: long light-oak tables with teal chairs, bunting across the ceiling, balloons
        /// and a big pink "1", white low cabinets with framed pictures on the back wall, the bar counter with taps
        /// and a bottle wall on the right, pendant lamps, a chalkboard by the door. Nobody came to the party.
        /// </summary>
        static void Urbayn(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            float w = s.width / 2, D = s.depth, H = s.height;
            var oak = Mats.Colored(new Color(0.8f, 0.64f, 0.44f), 0.35f);
            var legs = Mats.Colored(new Color(0.2f, 0.2f, 0.21f), 0.4f);
            var teal = Mats.Colored(new Color(0.05f, 0.42f, 0.45f), 0.45f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.25f);
            var dark = Mats.Colored(new Color(0.14f, 0.12f, 0.11f), 0.3f);

            // two long party tables running into the room, chairs on both sides
            float barX = w - 1.6f;
            float tablesRight = barX - 1.4f;
            var rows = new List<float>();
            for (float x = -w + 1.6f; x < tablesRight - 0.5f; x += 2.6f) rows.Add(x);
            float z0 = 1.6f, z1 = Mathf.Max(z0 + 2f, D - 2.0f);
            foreach (var x in rows)
            {
                FixBox(solid, oak, s, x - 0.45f, x + 0.45f, 0.72f, 0.76f, z0, z1);
                foreach (var lz in new[] { z0 + 0.15f, z1 - 0.15f })
                    foreach (var lx in new[] { x - 0.38f, x + 0.38f })
                        FixBox(solid, legs, s, lx - 0.03f, lx + 0.03f, 0, 0.72f, lz - 0.03f, lz + 0.03f);
                for (float cz = z0 + 0.4f; cz < z1 - 0.3f; cz += 0.62f)
                    foreach (var side in new[] { -1f, 1f })
                    {
                        float cx = x + side * 0.72f;
                        FixBox(solid, teal, s, cx - 0.22f, cx + 0.22f, 0.44f, 0.48f, cz - 0.22f, cz + 0.22f);         // seat
                        FixBox(deco, teal, s, cx + side * 0.2f - 0.025f, cx + side * 0.2f + 0.025f, 0.48f, 0.88f, cz - 0.2f, cz + 0.2f);   // back
                        foreach (var dz in new[] { -0.18f, 0.18f })
                            FixBox(deco, legs, s, cx - 0.015f, cx + 0.015f, 0, 0.44f, cz + dz - 0.015f, cz + dz + 0.015f);
                    }
                // party things on the table: plates, cups, party hats
                Color[] hat = { new Color(0.95f, 0.3f, 0.55f), new Color(0.2f, 0.6f, 0.95f), new Color(1f, 0.8f, 0.1f), new Color(0.3f, 0.8f, 0.4f) };
                int k = 0;
                for (float cz = z0 + 0.4f; cz < z1 - 0.3f; cz += 0.62f, k++)
                    foreach (var side in new[] { -1f, 1f })
                    {
                        float px = x + side * 0.28f;
                        FixBox(deco, white, s, px - 0.12f, px + 0.12f, 0.76f, 0.775f, cz - 0.12f, cz + 0.12f);
                        if ((k + (side > 0 ? 1 : 0)) % 3 == 0)
                        {
                            var hm = Mats.Colored(hat[(k + (int)side + 4) % hat.Length], 0.4f);
                            FixBox(deco, hm, s, px - 0.05f, px + 0.05f, 0.775f, 0.86f, cz - 0.05f, cz + 0.05f);
                            FixBox(deco, hm, s, px - 0.025f, px + 0.025f, 0.86f, 0.93f, cz - 0.025f, cz + 0.025f);
                        }
                        else FixBox(deco, Mats.Colored(new Color(0.9f, 0.4f, 0.35f), 0.3f), s, px + 0.1f, px + 0.16f, 0.76f, 0.86f, cz + 0.08f, cz + 0.14f);
                    }
            }
            // the birthday cake on the first table
            if (rows.Count > 0)
            {
                float cx = rows[0], cz = (z0 + z1) / 2;
                FixBox(deco, white, s, cx - 0.2f, cx + 0.2f, 0.76f, 0.9f, cz - 0.2f, cz + 0.2f);
                FixBox(deco, Mats.Colored(new Color(0.95f, 0.55f, 0.7f), 0.3f), s, cx - 0.21f, cx + 0.21f, 0.88f, 0.92f, cz - 0.21f, cz + 0.21f);
                FixBox(deco, Mats.Colored(new Color(0.2f, 0.6f, 0.95f), 0.3f), s, cx - 0.01f, cx + 0.01f, 0.92f, 1.0f, cz - 0.01f, cz + 0.01f);
                FixBox(deco, Mats.LampOn, s, cx - 0.012f, cx + 0.012f, 1.0f, 1.03f, cz - 0.012f, cz + 0.012f);
            }

            // the bar counter along the right wall, white top, bottle wall and taps behind, stools in front
            FixBox(solid, dark, s, barX - 0.35f, barX + 0.35f, 0, 1.05f, 1.4f, D - 1.2f);
            FixBox(solid, white, s, barX - 0.45f, barX + 0.4f, 1.05f, 1.1f, 1.35f, D - 1.15f);
            for (float tz = 2.2f; tz < D - 2f; tz += 0.5f)
            {
                FixBox(deco, Mats.Metal, s, barX + 0.05f, barX + 0.09f, 1.1f, 1.45f, tz - 0.02f, tz + 0.02f);
                FixBox(deco, Mats.Metal, s, barX - 0.05f, barX + 0.09f, 1.4f, 1.44f, tz - 0.02f, tz + 0.02f);
                FixBox(deco, dark, s, barX - 0.08f, barX - 0.04f, 1.32f, 1.48f, tz - 0.02f, tz + 0.02f);
            }
            for (float tz = 1.9f; tz < D - 1.4f; tz += 0.75f)
            {
                FixBox(solid, legs, s, barX - 0.85f, barX - 0.81f, 0, 0.72f, tz - 0.02f, tz + 0.02f);
                FixBox(solid, teal, s, barX - 1.0f, barX - 0.66f, 0.72f, 0.77f, tz - 0.17f, tz + 0.17f);
            }
            // bottle wall: three shelves of coloured bottles, lit from below
            Color[] bottle = { new Color(0.2f, 0.45f, 0.2f), new Color(0.55f, 0.35f, 0.12f), new Color(0.85f, 0.85f, 0.8f), new Color(0.6f, 0.1f, 0.15f), new Color(0.2f, 0.3f, 0.6f) };
            for (int sh = 0; sh < 3; sh++)
            {
                float y = 1.35f + sh * 0.45f;
                FixBox(deco, oak, s, w - 0.35f, w - 0.02f, y - 0.03f, y, 1.6f, D - 1.4f);
                FixBox(deco, Mats.LampOn, s, w - 0.33f, w - 0.05f, y - 0.045f, y - 0.03f, 1.6f, D - 1.4f);
                int b = 0;
                for (float bz = 1.75f; bz < D - 1.5f; bz += 0.16f, b++)
                    FixBox(deco, Mats.Colored(bottle[(b * 7 + sh * 3) % bottle.Length], 0.8f), s, w - 0.24f, w - 0.16f, y, y + 0.28f + (b % 3) * 0.03f, bz - 0.035f, bz + 0.035f);
            }

            // white low cabinets on the back wall with framed pictures above
            FixBox(solid, white, s, -w + 0.2f, barX - 1.0f, 0, 0.9f, D - 0.45f, D);
            for (float x = -w + 0.8f; x < barX - 1.2f; x += 0.9f)
                FixBox(deco, Mats.Colored(new Color(0.85f, 0.85f, 0.83f), 0.2f), s, x - 0.4f, x + 0.4f, 0.08f, 0.85f, D - 0.47f, D - 0.45f);
            Color[] pic = { new Color(0.85f, 0.45f, 0.3f), new Color(0.3f, 0.5f, 0.7f), new Color(0.9f, 0.8f, 0.3f), new Color(0.35f, 0.6f, 0.4f) };
            int pi = 0;
            for (float x = -w + 1.0f; x < barX - 1.4f; x += 1.3f, pi++)
            {
                float y = 1.4f + (pi % 2) * 0.25f;
                FixBox(deco, Mats.Black, s, x - 0.35f, x + 0.35f, y, y + 0.5f, D - 0.03f, D);
                FixBox(deco, Mats.Colored(pic[pi % pic.Length], 0.2f), s, x - 0.29f, x + 0.29f, y + 0.06f, y + 0.44f, D - 0.04f, D - 0.03f);
            }

            // bunting: zig-zag strings of coloured flags across the room, below the ceiling
            Color[] flag = { new Color(0.95f, 0.3f, 0.5f), new Color(0.15f, 0.6f, 0.9f), new Color(1f, 0.82f, 0.15f), new Color(0.35f, 0.8f, 0.45f), new Color(0.65f, 0.35f, 0.85f), new Color(1f, 0.5f, 0.15f) };
            var bmb = new MeshBuilder();
            int f = 0;
            for (float bz = 1.2f; bz < D - 0.6f; bz += 1.6f)
                for (float bx = -w + 0.3f; bx < w - 0.4f; bx += 0.32f, f++)
                {
                    float sag = 0.25f * Mathf.Sin(Mathf.PI * (bx + w) / (2 * w));
                    Vector3 top = s.P(bx, H - 0.25f - sag, bz);
                    Vector3 ud = new Vector3(s.u.x, 0, s.u.y);
                    Vector3 a = top - ud * 0.12f, b = top + ud * 0.12f;
                    Vector3 tip = top + Vector3.down * 0.3f;
                    var m = Mats.Colored(flag[f % flag.Length], 0.3f);
                    bmb.Triangle(m, a, b, tip, Vector2.zero, Vector2.zero, Vector2.zero);
                    bmb.Triangle(m, b, a, tip, Vector2.zero, Vector2.zero, Vector2.zero);
                }
            bmb.Build("Bunting", parent, false);

            // balloons in the corners and a big pink "1" by the cabinets
            var rngB = new System.Random(25);
            Color[] bal = { new Color(0.95f, 0.45f, 0.65f), new Color(1f, 1f, 1f), new Color(0.6f, 0.8f, 0.95f), new Color(0.98f, 0.75f, 0.85f) };
            foreach (var (bx, bz) in new[] { (-w + 0.5f, D - 0.9f), (-w + 0.5f, 0.9f), (barX - 1.3f, D - 0.8f) })
                for (int i = 0; i < 5; i++)
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(g.GetComponent<Collider>());
                    g.name = "Balloon";
                    g.transform.SetParent(parent, false);
                    g.transform.position = s.P(bx + (float)(rngB.NextDouble() - 0.5) * 0.5f, H - 0.45f - (float)rngB.NextDouble() * 0.5f, bz + (float)(rngB.NextDouble() - 0.5) * 0.5f);
                    g.transform.localScale = new Vector3(0.3f, 0.36f, 0.3f);
                    g.GetComponent<Renderer>().sharedMaterial = Mats.Metallic(bal[i % bal.Length], 0.85f, 0.3f);
                }
            var pink = Mats.Metallic(new Color(0.95f, 0.35f, 0.6f), 0.9f, 0.5f);
            float ox = -w + 1.0f, oz = D - 0.75f;
            FixBox(deco, pink, s, ox - 0.09f, ox + 0.09f, 0.9f, 2.0f, oz - 0.06f, oz + 0.06f);
            FixBox(deco, pink, s, ox - 0.3f, ox - 0.05f, 1.75f, 1.92f, oz - 0.06f, oz + 0.06f);
            FixBox(deco, pink, s, ox - 0.22f, ox + 0.22f, 0.9f, 1.0f, oz - 0.06f, oz + 0.06f);

            // pendant lamps over the tables
            foreach (var x in rows)
                for (float lz = z0 + 1.0f; lz < z1; lz += 2.2f)
                {
                    FixBox(deco, legs, s, x - 0.005f, x + 0.005f, H - 0.9f, H, lz - 0.005f, lz + 0.005f);
                    FixBox(deco, Mats.Colored(new Color(0.05f, 0.35f, 0.38f), 0.5f), s, x - 0.18f, x + 0.18f, H - 1.08f, H - 0.9f, lz - 0.18f, lz + 0.18f);
                    FixBox(deco, Mats.LampOn, s, x - 0.12f, x + 0.12f, H - 1.1f, H - 1.08f, lz - 0.12f, lz + 0.12f);
                }

            // chalkboard by the door, the name inside and over the window
            FixBox(deco, Mats.Colored(new Color(0.12f, 0.14f, 0.13f), 0.1f), s, -w + 0.02f, -w + 0.06f, 1.1f, 2.0f, 0.6f, 1.4f);
            FixBox(deco, Mats.Colored(Color.white, 0.2f), s, -2.0f, 2.0f, H - 0.75f, H - 0.15f, D - 0.04f, D);
            Label(s, parent, "URBAyN", 0, H - 0.45f, D - 0.06f, 0.022f, new Color(0.05f, 0.42f, 0.45f));
            FixBox(deco, Mats.Colored(new Color(0.06f, 0.36f, 0.4f), 0.3f), s, -3.2f, 3.2f, H + 0.05f, H + 1.0f, -0.16f, -0.08f);
            Label(s, parent, "URBAyN", 0, H + 0.6f, -0.18f, 0.055f, Color.white, true);
            Label(s, parent, "BERLIN · BAR", 0, H + 0.22f, -0.18f, 0.018f, new Color(0.85f, 0.95f, 0.95f), true);
            Label(s, parent, "Happy Hour bis die Welle kommt", 0, 2.0f, -0.03f, 0.008f, new Color(0.95f, 0.45f, 0.6f), true);
        }

        // ------------------------------------------------------------------ Haus an der Spree (care home)
        /// <summary>Where the residents' rooms are (shop frame): centre x, z of the armchair, the door side, and the resident's name.</summary>
        public static readonly List<(float x, float z, bool front, string name)> CareRooms = new List<(float, float, bool, string)>();
        public static Transform CareTv;

        public static readonly string[] Residents =
        {
            "Gertrud Behrendt", "Heinz Kowalczyk", "Ilse Marquardt", "Werner Pohl", "Hildegard Sommer",
            "Erich Lehmann", "Ursula Fink", "Klaus-Dieter Brandt", "Margot Schreiber", "Horst Winkler",
            "Elfriede Kühn", "Günther Ramdohr", "Waltraud Jäger", "Siegfried Otto", "Renate Vogel",
            "Manfred Engel", "Brigitte Haase", "Rudolf Stein", "Edith Krüger-Lenz", "Paul Albers",
        };

        /// <summary>
        /// The ground floor of the care home: in the middle the big living room behind the glass front (sofas and
        /// armchairs round the TV, two chess tables by the window, plants, a bookshelf, the nurses' trolley); to both
        /// sides a corridor with handrails and ten rooms each, five on each side: a care bed, nightstand, wardrobe,
        /// armchair, a picture, and a name plate by the open door.
        /// </summary>
        static void NursingHome(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            CareRooms.Clear();
            float w = s.width / 2, D = s.depth, H = s.height;
            var wall = Mats.Colored(new Color(0.96f, 0.93f, 0.86f), 0.1f);
            var wood = Mats.Colored(new Color(0.72f, 0.55f, 0.36f), 0.3f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.3f);
            var sofaM = Mats.Fabric(new Color(0.45f, 0.5f, 0.42f));
            var chairM = Mats.Fabric(new Color(0.62f, 0.4f, 0.32f));
            var steel = Mats.Metal;
            const float lw = 6f;                                    // living room: x in [-lw, lw]
            float cz0 = D / 2 - 1.05f, cz1 = D / 2 + 1.05f;          // corridor band in the wings
            float wing = w - lw;
            const int per = 5;
            float rw = wing / per;

            // ---- walls of the two wings
            foreach (var side in new[] { -1f, 1f })
            {
                float x0 = side * lw;
                // wall between living room and wing, open where the corridor starts
                FixBoxX(solid, wall, s, x0, 0.25f, cz0, H);
                FixBoxX(solid, wall, s, x0, cz1, D, H);
                for (int k = 0; k < per; k++)
                {
                    float ra = lw + k * rw, rb = ra + rw;                // |x| range of this room
                    float rc = (ra + rb) / 2;
                    // corridor walls with a 1 m door opening in the middle of each room
                    foreach (var zc in new[] { cz0, cz1 })
                    {
                        FixBox(solid, wall, s, side * ra, side * (rc - 0.5f), 0, H, zc - 0.06f, zc + 0.06f);
                        FixBox(solid, wall, s, side * (rc + 0.5f), side * rb, 0, H, zc - 0.06f, zc + 0.06f);
                        FixBox(solid, wall, s, side * (rc - 0.5f), side * (rc + 0.5f), 2.1f, H, zc - 0.06f, zc + 0.06f);
                        // the door frame lines the opening flush with both wall faces (jambs and head, so the
                        // underside of the lintel is not a dark overhang), with a slim casing 1 cm proud of each face
                        FixBox(deco, wood, s, side * (rc - 0.5f), side * (rc - 0.46f), 0, 2.1f, zc - 0.06f, zc + 0.06f);
                        FixBox(deco, wood, s, side * (rc + 0.46f), side * (rc + 0.5f), 0, 2.1f, zc - 0.06f, zc + 0.06f);
                        FixBox(deco, wood, s, side * (rc - 0.5f), side * (rc + 0.5f), 2.06f, 2.1f, zc - 0.06f, zc + 0.06f);
                        foreach (var f in new[] { -1f, 1f })
                        {
                            float fz0 = zc + f * 0.06f, fz1 = zc + f * 0.07f;
                            FixBox(deco, wood, s, side * (rc - 0.56f), side * (rc - 0.5f), 0, 2.16f, fz0, fz1);
                            FixBox(deco, wood, s, side * (rc + 0.5f), side * (rc + 0.56f), 0, 2.16f, fz0, fz1);
                            FixBox(deco, wood, s, side * (rc - 0.56f), side * (rc + 0.56f), 2.1f, 2.16f, fz0, fz1);
                        }
                    }
                    // walls between the rooms
                    if (k > 0)
                    {
                        FixBox(solid, wall, s, side * ra - 0.06f, side * ra + 0.06f, 0, H, 0.25f, cz0);
                        FixBox(solid, wall, s, side * ra - 0.06f, side * ra + 0.06f, 0, H, cz1, D);
                    }
                    // furniture: front room (towards the street) and back room (towards the garden)
                    foreach (var front in new[] { true, false })
                    {
                        float zIn = front ? 0.25f : D, zDoor = front ? cz0 : cz1;   // outer wall and corridor wall
                        float dir = front ? 1f : -1f;                                // from the outer wall towards the corridor
                        // care bed along the outer wall, head at the wall between rooms
                        float bx0 = side * (ra + 0.12f), bx1 = side * (ra + 0.12f + 2.05f);
                        float bz0 = zIn + dir * 0.15f, bz1 = zIn + dir * 1.1f;
                        FixBox(solid, white, s, bx0, bx1, 0.3f, 0.55f, bz0, bz1);
                        FixBox(deco, Mats.Fabric(new Color(0.85f, 0.88f, 0.92f)), s, bx0, bx1, 0.55f, 0.62f, bz0, bz1);
                        FixBox(deco, steel, s, bx0, bx1, 0.1f, 0.3f, (bz0 + bz1) / 2 - 0.3f, (bz0 + bz1) / 2 + 0.3f);
                        FixBox(deco, wood, s, bx0 - side * 0.05f, bx0, 0.1f, 1.05f, bz0, bz1);          // headboard
                        FixBox(deco, steel, s, bx0 + side * 0.3f, bx1 - side * 0.4f, 0.65f, 0.7f, bz1 - dir * 0.02f, bz1);   // side rail
                        FixBox(deco, white, s, bx0 + side * 0.15f, bx0 + side * 0.6f, 0.62f, 0.72f, bz0 + dir * 0.1f, bz1 - dir * 0.1f);  // pillow
                        // nightstand and lamp
                        float nx = side * (ra + 2.35f);
                        if (rw > 2.7f)
                        {
                            FixBox(solid, wood, s, nx - 0.22f, nx + 0.22f, 0, 0.6f, bz0, bz0 + dir * 0.45f);
                            FixBox(deco, Mats.LampOn, s, nx - 0.06f, nx + 0.06f, 0.6f, 0.85f, bz0 + dir * 0.15f, bz0 + dir * 0.27f);
                        }
                        // wardrobe against the wall to the next room, by the door
                        float wx = side * (rb - 0.36f);
                        FixBox(solid, wood, s, wx - 0.3f, wx + 0.3f, 0, 2.0f, zDoor - dir * 0.15f, zDoor - dir * 1.25f);
                        // armchair facing the door, a picture over the bed
                        float ax = side * (ra + 0.75f), az = zIn + dir * 2.0f;
                        if (Mathf.Abs(az - zDoor) > 0.9f)
                        {
                            FixBox(solid, chairM, s, ax - 0.33f, ax + 0.33f, 0, 0.45f, az - 0.33f, az + 0.33f);
                            FixBox(deco, chairM, s, ax - 0.33f, ax + 0.33f, 0.45f, 0.95f, az - dir * 0.33f, az - dir * 0.2f);
                            FixBox(deco, chairM, s, ax - 0.33f, ax - 0.22f, 0.45f, 0.65f, az - 0.33f, az + 0.33f);
                            FixBox(deco, chairM, s, ax + 0.22f, ax + 0.33f, 0.45f, 0.65f, az - 0.33f, az + 0.33f);
                        }
                        float px = side * (ra + 1.1f);
                        FixBox(deco, Mats.Black, s, px - 0.35f, px + 0.35f, 1.3f, 1.8f, zIn + dir * 0.02f, zIn + dir * 0.04f);
                        FixBox(deco, Mats.Colored(Color.HSVToRGB((k * 0.17f + (front ? 0.5f : 0f) + (side > 0 ? 0.25f : 0f)) % 1f, 0.35f, 0.8f), 0.2f), s,
                               px - 0.3f, px + 0.3f, 1.35f, 1.75f, zIn + dir * 0.04f, zIn + dir * 0.05f);
                        // the name plate by the door (corridor side)
                        int idx = (side < 0 ? 0 : 10) + k * 2 + (front ? 0 : 1);
                        string who = Residents[idx];
                        CareRooms.Add((side * (ra + 0.75f), az, front, who));
                        float tz = zDoor + dir * 0.06f;                               // the corridor face of the wall
                        FixBox(deco, white, s, side * (rc + 0.62f), side * (rc + 0.98f), 1.43f, 1.61f, tz, tz + dir * 0.012f);   // a small plate beside the door
                        CareLabel(s, parent, $"{(side < 0 ? 1 : 2)}{k * 2 + (front ? 1 : 2):00}\n{who}", side * (rc + 0.8f), 1.52f, tz + dir * 0.016f, 0.0052f, front);
                    }
                    // a ceiling light per room and in the corridor
                    FixBox(deco, Mats.LampOn, s, side * rc - 0.3f, side * rc + 0.3f, H - 0.03f, H, (cz0 + cz1) / 2 - 0.3f, (cz0 + cz1) / 2 + 0.3f);
                    FixBox(deco, Mats.LampOn, s, side * rc - 0.25f, side * rc + 0.25f, H - 0.03f, H, cz0 / 2 - 0.25f, cz0 / 2 + 0.25f);
                    FixBox(deco, Mats.LampOn, s, side * rc - 0.25f, side * rc + 0.25f, H - 0.03f, H, (cz1 + D) / 2 - 0.25f, (cz1 + D) / 2 + 0.25f);
                }
                // corridor handrails in wood on both walls, broken at every door so nothing crosses a doorway
                for (int k = 0; k < per; k++)
                {
                    float ra = lw + k * rw, rb = Mathf.Min(ra + rw, w - 0.1f), rc = (lw + k * rw + lw + (k + 1) * rw) / 2;
                    foreach (var (x0r, x1r) in new[] { (ra + 0.1f, rc - 0.62f), (rc + 0.62f, rb - 0.1f) })
                    {
                        if (x1r - x0r < 0.2f) continue;
                        FixBox(deco, wood, s, side * x0r, side * x1r, 0.88f, 0.94f, cz0 + 0.06f, cz0 + 0.12f);
                        FixBox(deco, wood, s, side * x0r, side * x1r, 0.88f, 0.94f, cz1 - 0.12f, cz1 - 0.06f);
                    }
                }
                var l = new GameObject("Corridor light").AddComponent<Light>();
                l.transform.SetParent(parent, false);
                l.type = LightType.Point; l.range = wing + 2f; l.intensity = 1.0f; l.color = new Color(1f, 0.93f, 0.82f); l.shadows = LightShadows.None;
                l.transform.position = s.P(side * (lw + wing / 2), H - 0.4f, D / 2);
            }

            // ---- the living room
            // TV on the back wall, on a low sideboard, sofas and armchairs facing it
            float tvZ = D - 0.12f;
            FixBox(solid, wood, s, -1.6f, 1.6f, 0, 0.55f, D - 0.5f, D);
            FixBox(deco, Mats.Black, s, -1.25f, 1.25f, 0.85f, 2.3f, tvZ - 0.06f, tvZ);
            var tvGo = new GameObject("Care home TV");
            tvGo.transform.SetParent(parent, false);
            tvGo.transform.position = s.P(0, 1.575f, tvZ - 0.07f);
            tvGo.transform.rotation = Quaternion.LookRotation(new Vector3(-s.n.x, 0, -s.n.y));   // TextMesh reads from -forward: the room side
            CareTv = tvGo.transform;
            tvGo.AddComponent<TvNews>();
            // sofas
            foreach (var (sx, sz, along) in new[] { (0f, D - 4.4f, true), (-3.2f, D - 3.2f, false), (3.2f, D - 3.2f, false) })
            {
                if (along)
                {
                    FixBox(solid, sofaM, s, sx - 1.2f, sx + 1.2f, 0, 0.45f, sz - 0.45f, sz + 0.45f);
                    FixBox(deco, sofaM, s, sx - 1.2f, sx + 1.2f, 0.45f, 0.9f, sz - 0.45f, sz - 0.25f);
                }
                else
                {
                    float fx = sx > 0 ? -1 : 1;     // backrest on the outside
                    FixBox(solid, sofaM, s, sx - 0.45f, sx + 0.45f, 0, 0.45f, sz - 1.0f, sz + 1.0f);
                    FixBox(deco, sofaM, s, sx - fx * 0.45f, sx - fx * 0.25f, 0.45f, 0.9f, sz - 1.0f, sz + 1.0f);
                }
            }
            FixBox(solid, wood, s, -0.7f, 0.7f, 0, 0.42f, D - 3.2f, D - 2.6f);                // coffee table
            FixBox(deco, Mats.Fabric(new Color(0.7f, 0.6f, 0.5f)), s, -2.5f, 2.5f, 0, 0.01f, D - 5.2f, D - 1.3f);  // rug
            // chess tables by the window
            foreach (var cx in new[] { -3.4f, 3.4f })
            {
                float cz = 2.6f;
                FixBox(solid, wood, s, cx - 0.4f, cx + 0.4f, 0.7f, 0.74f, cz - 0.4f, cz + 0.4f);
                FixBox(solid, steel, s, cx - 0.04f, cx + 0.04f, 0, 0.7f, cz - 0.04f, cz + 0.04f);
                // the board: 8 x 8 squares, a few pieces
                for (int i = 0; i < 8; i++)
                    for (int j = 0; j < 8; j++)
                    {
                        float qx = cx - 0.24f + i * 0.06f, qz = cz - 0.24f + j * 0.06f;
                        FixBox(deco, (i + j) % 2 == 0 ? Mats.Colored(new Color(0.92f, 0.88f, 0.78f), 0.3f) : Mats.Colored(new Color(0.35f, 0.22f, 0.12f), 0.3f),
                               s, qx, qx + 0.06f, 0.74f, 0.75f, qz, qz + 0.06f);
                    }
                var rngC = new System.Random((int)(cx * 10) + 7);
                for (int pc = 0; pc < 18; pc++)
                {
                    int i = rngC.Next(8), j = pc < 9 ? rngC.Next(3) : 5 + rngC.Next(3);
                    float qx = cx - 0.24f + i * 0.06f + 0.03f, qz = cz - 0.24f + j * 0.06f + 0.03f;
                    var pm = pc < 9 ? Mats.Colored(new Color(0.95f, 0.93f, 0.88f), 0.5f) : Mats.Colored(new Color(0.08f, 0.08f, 0.08f), 0.5f);
                    float ph = 0.04f + (pc % 4) * 0.012f;
                    FixBox(deco, pm, s, qx - 0.015f, qx + 0.015f, 0.75f, 0.75f + ph, qz - 0.015f, qz + 0.015f);
                }
                // two chairs, across the board
                foreach (var dz in new[] { -0.75f, 0.75f })
                {
                    FixBox(solid, wood, s, cx - 0.22f, cx + 0.22f, 0.43f, 0.47f, cz + dz - 0.22f, cz + dz + 0.22f);
                    float back = cz + dz + Mathf.Sign(dz) * 0.2f;
                    FixBox(deco, wood, s, cx - 0.22f, cx + 0.22f, 0.47f, 0.95f, back - 0.025f, back + 0.025f);
                    foreach (var lx in new[] { -0.18f, 0.18f }) FixBox(deco, wood, s, cx + lx - 0.02f, cx + lx + 0.02f, 0, 0.43f, cz + dz - 0.02f, cz + dz + 0.02f);
                }
            }
            // bookshelf, plants, the nurses' trolley, a dining table with a vase
            FixBox(solid, wood, s, -lw + 0.15f, -lw + 0.5f, 0, 2.0f, D - 4.5f, D - 1.0f);
            Color[] book = { new Color(0.6f, 0.15f, 0.12f), new Color(0.15f, 0.3f, 0.55f), new Color(0.2f, 0.45f, 0.25f), new Color(0.8f, 0.7f, 0.4f) };
            for (int r = 0; r < 4; r++)
                for (float bz = D - 4.4f; bz < D - 1.1f; bz += 0.09f)
                    FixBox(deco, Mats.Colored(book[(int)(bz * 11 + r) % book.Length], 0.3f), s, -lw + 0.5f, -lw + 0.53f, 0.2f + r * 0.48f, 0.48f + r * 0.48f - (int)(bz * 7) % 3 * 0.03f, bz, bz + 0.07f);
            foreach (var (px, pz) in new[] { (-lw + 0.6f, 0.8f), (lw - 0.6f, 0.8f), (lw - 0.6f, D - 0.8f) })
            {
                FixBox(solid, Mats.Colored(new Color(0.75f, 0.45f, 0.3f), 0.2f), s, px - 0.25f, px + 0.25f, 0, 0.45f, pz - 0.25f, pz + 0.25f);
                FixBox(deco, Mats.Leaves(1), s, px - 0.4f, px + 0.4f, 0.45f, 1.5f, pz - 0.4f, pz + 0.4f);
            }
            FixBox(solid, white, s, lw - 1.6f, lw - 0.8f, 0.2f, 0.95f, D - 3.0f, D - 2.4f);         // trolley
            FixBox(deco, steel, s, lw - 1.62f, lw - 0.78f, 0, 0.2f, D - 3.02f, D - 2.38f);
            FixBox(deco, Mats.Colored(new Color(0.9f, 0.3f, 0.3f), 0.3f), s, lw - 1.4f, lw - 1.2f, 0.95f, 1.05f, D - 2.85f, D - 2.6f);
            // lights over the living room, the name inside and outside
            for (float z = 1.8f; z < D - 1f; z += 3.2f)
                for (float x = -4f; x <= 4f; x += 4f)
                    FixBox(deco, Mats.LampOn, s, x - 0.35f, x + 0.35f, H - 0.03f, H, z - 0.35f, z + 0.35f);
            FixBox(deco, Mats.Colored(new Color(0.2f, 0.45f, 0.35f), 0.3f), s, -4.2f, 4.2f, H + 0.05f, H + 0.95f, -0.16f, -0.08f);
            Label(s, parent, "Haus an der Spree", 0, H + 0.62f, -0.18f, 0.03f, Color.white, true);
            Label(s, parent, "Senioren- und Therapiezentrum", 0, H + 0.25f, -0.18f, 0.014f, new Color(0.88f, 0.95f, 0.9f), true);
            // the sign outside with depth-tested text, so it does not show through the walls into the rooms
            foreach (var n in new[] { "Label Haus an der Spree", "Label Senioren- und Therapiezentrum" })
                if (parent.Find(n) is Transform lt && lt.GetComponent<TextMesh>() is TextMesh ltm) CareText(ltm);
        }

        /// <summary>The project's depth-tested text material (the default font material draws through walls).</summary>
        static void CareText(TextMesh tm)
        {
            var t = Resources.Load<Material>("Materials/Text");
            if (t != null) tm.GetComponent<MeshRenderer>().sharedMaterial = new Material(t) { mainTexture = tm.font.material.mainTexture };
        }

        /// <summary>A wall across the shop (constant x) from z0 to z1.</summary>
        static void FixBoxX(MeshBuilder mb, Material m, Shop s, float x, float z0, float z1, float H) => FixBox(mb, m, s, x - 0.07f, x + 0.07f, 0, H, z0, z1);

        /// <summary>A name plate: readable from the corridor (front rooms' plates face inward, back rooms' plates face the street side).</summary>
        static void CareLabel(Shop s, Transform parent, string text, float x, float y, float z, float size, bool front)
        {
            var go = new GameObject("Name plate");
            go.transform.SetParent(parent, false);
            go.transform.position = s.P(x, y, z);
            Vector3 n = new Vector3(s.n.x, 0, s.n.y);
            go.transform.rotation = Quaternion.LookRotation(front ? n : -n);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.characterSize = size; tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = new Color(0.15f, 0.2f, 0.3f);
            CareText(tm);
        }

        static void Storefront(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            float open = (s.t1 - s.t0) * (s.e1 - s.e0).magnitude / 2;
            float H = s.height, P = -3.2f;                  // the volume projects 3.2 m in front of the building line
            float x0 = -open, x1 = open;                    // the volume spans the opening
            float bx0 = x1 - 3.4f;                          // entrance box at the right end
            var pillar = Mats.Colored(new Color(0.6f, 0.6f, 0.58f), 0.1f);
            var slab = Mats.Colored(new Color(0.55f, 0.55f, 0.54f), 0.1f);
            var ribs = Mats.Metallic(new Color(0.72f, 0.74f, 0.76f), 0.55f, 0.6f);
            var rib = Mats.Metallic(new Color(0.6f, 0.62f, 0.64f), 0.55f, 0.6f);
            var mull = Mats.Colored(new Color(0.22f, 0.23f, 0.24f), 0.5f);
            var poster = Mats.Colored(new Color(0.12f, 0.16f, 0.24f), 0.2f);
            var yellow = Mats.Colored(EdekaYellow, 0.3f);
            var blue = Mats.Colored(EdekaBlue, 0.3f);
            var floor = Mats.Tiles;

            // floor of the volume (the store reaches out to the glass) and its roof slab with a terrace railing
            FixBox(solid, floor, s, x0, x1, -0.45f, 0f, P, 0.05f);
            FixBox(solid, slab, s, x0 - 0.15f, x1 + 0.15f, H, H + 0.5f, P - 0.15f, 0.05f);
            FixBox(deco, Mats.Metal, s, x0 - 0.1f, x1 + 0.1f, H + 1.55f, H + 1.6f, P - 0.08f, P - 0.03f);
            for (float x = x0; x <= x1 + 0.01f; x += (x1 - x0) / Mathf.Max(1, Mathf.Round((x1 - x0) / 1.4f)))
                FixBox(deco, Mats.Metal, s, x - 0.025f, x + 0.025f, H + 0.5f, H + 1.55f, P - 0.08f, P - 0.03f);
            FixBox(deco, Mats.BalconyGlass, s, x0, x1, H + 0.55f, H + 1.5f, P - 0.06f, P - 0.05f);
            foreach (var sx in new[] { x0 - 0.08f, x1 + 0.08f })
            {
                FixBox(deco, Mats.Metal, s, sx - 0.03f, sx + 0.03f, H + 1.55f, H + 1.6f, P, 0f);
                FixBox(deco, Mats.BalconyGlass, s, sx - 0.005f, sx + 0.005f, H + 0.55f, H + 1.5f, P, 0f);
            }
            // ring lights on the ceiling of the volume
            for (float x = x0 + 1.5f; x < bx0 - 0.5f; x += 3f)
                Ring(deco, Mats.LampOn, s, x, H - 0.04f, P / 2, 0.55f);

            // front face (z = P) and the two short side faces: pillars, ribbed panels below, mullioned glass above
            float bayW = 2.4f;
            int bays = Mathf.Max(1, Mathf.RoundToInt((bx0 - x0) / bayW));
            bayW = (bx0 - x0) / bays;
            int posterN = 0;
            for (int i = 0; i < bays; i++)
            {
                float a = x0 + i * bayW, b = a + bayW;
                FixBox(solid, pillar, s, a - 0.22f, a + 0.22f, 0, H, P - 0.22f, P + 0.22f);
                FixBox(solid, ribs, s, a + 0.22f, b - 0.22f, 0, 0.75f, P - 0.06f, P + 0.04f);
                for (float x = a + 0.3f; x < b - 0.25f; x += 0.12f)
                    FixBox(deco, rib, s, x - 0.02f, x + 0.02f, 0.02f, 0.73f, P - 0.09f, P - 0.06f);
                FixBox(solid, Mats.Glass, s, a + 0.22f, b - 0.22f, 0.75f, H - 0.05f, P - 0.02f, P + 0.02f);
                FixBox(deco, mull, s, a + 0.22f, b - 0.22f, 0.75f, 0.82f, P - 0.05f, P + 0.05f);
                FixBox(deco, mull, s, (a + b) / 2 - 0.03f, (a + b) / 2 + 0.03f, 0.75f, H - 0.05f, P - 0.05f, P + 0.05f);
                // dark posters in some windows
                if (i % 2 == 1 || i == bays - 1)
                {
                    float px0 = a + 0.4f, px1 = (a + b) / 2 - 0.12f;
                    FixBox(deco, poster, s, px0, px1, 0.95f, 2.15f, P + 0.06f, P + 0.08f);
                    string[] lines = { "Mo – Sa\n7 – 21", "Wir ♥\nLebensmittel", "E\nfrisch", "Mo – Sa\n7 – 21" };
                    Label(s, parent, lines[posterN++ % lines.Length], (px0 + px1) / 2, 1.6f, P + 0.0f, 0.018f, posterN % 3 == 2 ? EdekaYellow : Color.white, true);
                }
            }
            FixBox(solid, pillar, s, bx0 - 0.22f, bx0 + 0.22f, 0, H, P - 0.22f, P + 0.22f);
            // side faces of the volume
            foreach (var sx in new[] { x0, x1 })
            {
                FixBox(solid, pillar, s, sx - 0.22f, sx + 0.22f, 0, H, P - 0.22f, P + 0.22f);
                FixBox(solid, ribs, s, sx - 0.05f, sx + 0.05f, 0, 0.75f, P + 0.22f, -0.05f);
                FixBox(solid, Mats.Glass, s, sx - 0.02f, sx + 0.02f, 0.75f, H - 0.05f, P + 0.22f, -0.05f);
            }

            // the glass entrance box at the right end: stands out 0.6 m, a little taller, open sliding doors
            float bz = P - 0.6f, bh = H + 0.35f;
            FixBox(solid, mull, s, bx0, x1, bh - 0.08f, bh, bz, P);
            FixBox(deco, Mats.Glass, s, bx0 + 0.05f, x1 - 0.05f, H - 0.35f, bh - 0.08f, bz - 0.01f, bz + 0.02f);   // glass header
            foreach (var sx in new[] { bx0, x1 })
            {
                FixBox(solid, mull, s, sx - 0.05f, sx + 0.05f, 0, bh, bz - 0.05f, bz + 0.05f);
                FixBox(solid, Mats.Glass, s, sx - 0.02f, sx + 0.02f, 0, bh - 0.08f, bz, P);
            }
            float dm = (bx0 + x1) / 2;
            FixBox(solid, mull, s, bx0, x1, H - 0.42f, H - 0.35f, bz - 0.04f, bz + 0.04f);
            // sliding door leaves pushed aside behind the fixed panes
            FixBox(deco, Mats.Glass, s, bx0 + 0.05f, dm - 0.95f, 0.02f, H - 0.42f, bz + 0.08f, bz + 0.1f);
            FixBox(deco, Mats.Glass, s, dm + 0.95f, x1 - 0.05f, 0.02f, H - 0.42f, bz + 0.08f, bz + 0.1f);
            FixBox(solid, floor, s, bx0, x1, -0.45f, 0f, bz, P);
            // E logo (yellow disc look: a square badge) and "Schnelle" in white on the glass header
            FixBox(deco, blue, s, dm - 1.35f, dm - 0.65f, H - 0.3f, bh - 0.12f, bz - 0.05f, bz - 0.03f);
            Label(s, parent, "E", dm - 1.0f, (H - 0.3f + bh - 0.12f) / 2, bz - 0.07f, 0.06f, EdekaYellow, true);
            var sch = Label2(s, parent, "Schnelle", dm + 0.3f, (H - 0.3f + bh - 0.12f) / 2, bz - 0.07f, 0.03f, Color.white);
            sch.fontStyle = FontStyle.BoldAndItalic;
            // the building's own EDEKA lettering above the volume, on the office facade
            Label(s, parent, "EDEKA", (x0 + bx0) / 2, H + 2.1f, -0.06f, 0.06f, EdekaBlue, true);
            FixBox(deco, yellow, s, (x0 + bx0) / 2 - 2.0f, (x0 + bx0) / 2 + 2.0f, H + 1.7f, H + 2.5f, -0.05f, -0.03f);

            // bike stands in front
            for (int i = 0; i < 6; i++)
            {
                float x = x0 + 1.2f + i * 1.0f;
                FixBox(solid, Mats.Metal, s, x - 0.03f, x + 0.03f, 0, 0.8f, P - 2.2f, P - 2.15f);
                FixBox(solid, Mats.Metal, s, x - 0.03f, x + 0.03f, 0, 0.8f, P - 1.45f, P - 1.4f);
                FixBox(solid, Mats.Metal, s, x - 0.03f, x + 0.03f, 0.75f, 0.8f, P - 2.2f, P - 1.4f);
            }
        }

        /// <summary>A flat ring light (a circle of short lit segments) on a ceiling.</summary>
        static void Ring(MeshBuilder mb, Material m, Shop s, float x, float y, float z, float r)
        {
            for (int k = 0; k < 14; k++)
            {
                float a = k * Mathf.PI * 2f / 14f;
                float cx = x + Mathf.Cos(a) * r, cz = z + Mathf.Sin(a) * r;
                FixBox(mb, m, s, cx - 0.07f, cx + 0.07f, y - 0.03f, y, cz - 0.07f, cz + 0.07f);
            }
        }

        static TextMesh Label2(Shop s, Transform parent, string text, float x, float y, float z, float size, Color c)
        {
            Label(s, parent, text, x, y, z, size, c, true);
            return parent.Find("Label " + text).GetComponent<TextMesh>();
        }

        // ------------------------------------------------------------------ EDEKA + Schäfer's
        static readonly Color EdekaYellow = new Color(1f, 0.83f, 0.0f), EdekaBlue = new Color(0.1f, 0.27f, 0.6f);

        static void Edeka(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            float w = s.width / 2, D = s.depth;
            var yellow = Mats.Colored(EdekaYellow, 0.3f);
            var blue = Mats.Colored(EdekaBlue, 0.3f);
            var shelfGrey = Mats.Colored(new Color(0.78f, 0.79f, 0.8f), 0.4f);
            Color[] goods =
            {
                new Color(0.85f, 0.15f, 0.12f), new Color(0.95f, 0.75f, 0.1f), new Color(0.15f, 0.35f, 0.7f), new Color(0.95f, 0.95f, 0.93f),
                new Color(0.2f, 0.55f, 0.25f), new Color(0.55f, 0.3f, 0.15f), new Color(0.9f, 0.5f, 0.1f), new Color(0.6f, 0.15f, 0.45f),
                new Color(0.1f, 0.1f, 0.12f), new Color(0.75f, 0.85f, 0.9f),
            };
            var goodsMats = new Material[goods.Length];
            for (int i = 0; i < goods.Length; i++) goodsMats[i] = Mats.Colored(goods[i], 0.45f);

            // outside (Street View, Alt-Stralau 66): the market sits in the ground floor of the big grey office block as a
            // one-storey volume pushed out towards the street, with a roof terrace railing on top. Grey concrete pillars,
            // tall mullioned glass showing the ring lights inside, a low band of ribbed silver panels, dark posters in
            // the windows ("Mo–Sa 7–21", "Wir ♥ Lebensmittel") and, at the right-hand end, a glass entrance box with the
            // E logo and "Schnelle" on its header. Bike stands out front.
            Storefront(s, solid, deco, parent);

            // a yellow band round the walls, with the departments
            FixBox(deco, yellow, s, -w + 0.01f, w - 0.01f, s.height - 0.6f, s.height - 0.3f, D - 0.02f, D);
            Label(s, parent, "Molkerei  ·  Kühlung  ·  Getränke", 0, s.height - 0.45f, D - 0.05f, 0.02f, EdekaBlue);

            // fridges along the back wall: white cabinets with lit glass doors and full shelves
            FixBox(solid, Mats.Colored(new Color(0.92f, 0.92f, 0.92f), 0.3f), s, -w + 0.2f, w - 0.2f, 0, 2.2f, D - 1.0f, D - 0.05f);
            FixBox(deco, Mats.LampOn, s, -w + 0.3f, w - 0.3f, 2.05f, 2.15f, D - 1.02f, D - 0.98f);
            for (float x = -w + 0.4f; x < w - 0.4f; x += 0.3f)
                for (int k = 0; k < 5; k++)
                    if (rng.NextDouble() > 0.25)
                        FixBox(deco, goodsMats[rng.Next(goodsMats.Length)], s, x - 0.12f, x + 0.12f, 0.3f + k * 0.38f, 0.55f + k * 0.38f, D - 1.04f, D - 1.01f);
            for (float x = -w + 0.2f; x < w - 0.2f; x += 1.0f)
                FixBox(deco, Mats.Colored(new Color(0.75f, 0.76f, 0.78f), 0.5f), s, x - 0.02f, x + 0.02f, 0.2f, 2.0f, D - 1.06f, D - 1.0f);

            // four double-sided shelf gondolas, end caps in EDEKA yellow; some gaps where people grabbed everything
            float g0 = 5.0f, g1 = D - 2.5f;
            float gl = -w + 3.5f, gr = w - 6.2f;
            int gn = Mathf.Max(2, Mathf.FloorToInt((gr - gl) / 2.9f) + 1);
            for (int gi = 0; gi < gn; gi++)
            {
                float x = gl + gi * ((gr - gl) / (gn - 1));
                if (g1 - g0 < 2f) break;
                FixBox(solid, shelfGrey, s, x - 0.5f, x + 0.5f, 0, 0.15f, g0, g1);
                FixBox(solid, shelfGrey, s, x - 0.06f, x + 0.06f, 0, 1.9f, g0, g1);
                for (int k = 0; k < 5; k++)
                {
                    float y = 0.15f + k * 0.38f;
                    FixBox(solid, shelfGrey, s, x - 0.5f, x + 0.5f, y, y + 0.03f, g0, g1);
                    foreach (var side in new[] { -1f, 1f })
                        for (float z = g0 + 0.15f; z < g1 - 0.15f; z += 0.32f)
                        {
                            if (rng.NextDouble() < 0.22) continue;                    // empty spot: panic buying
                            float h = 0.18f + (float)rng.NextDouble() * 0.15f;
                            FixBox(deco, goodsMats[rng.Next(goodsMats.Length)], s, side < 0 ? x - 0.45f : x + 0.1f, side < 0 ? x - 0.1f : x + 0.45f, y + 0.03f, y + 0.03f + h, z - 0.13f, z + 0.13f);
                        }
                }
                FixBox(solid, yellow, s, x - 0.5f, x + 0.5f, 0, 1.9f, g0 - 0.06f, g0);
                FixBox(solid, yellow, s, x - 0.5f, x + 0.5f, 0, 1.9f, g1, g1 + 0.06f);
            }
            // things knocked off the shelves
            for (int i = 0; i < 14; i++)
            {
                float x = -w + 2f + (float)rng.NextDouble() * (w * 2 - 4f), z = g0 + (float)rng.NextDouble() * (g1 - g0);
                FixBox(deco, goodsMats[rng.Next(goodsMats.Length)], s, x - 0.12f, x + 0.12f, 0, 0.18f, z - 0.15f, z + 0.15f);
            }

            // fruit and vegetables by the entrance: crates on wooden stands
            Color[] produce = { new Color(0.8f, 0.1f, 0.1f), new Color(0.95f, 0.55f, 0.05f), new Color(0.98f, 0.85f, 0.2f), new Color(0.35f, 0.65f, 0.2f), new Color(0.5f, 0.3f, 0.6f), new Color(0.6f, 0.4f, 0.2f) };
            for (int i = 0; i < 6; i++)
            {
                float x = -w + 2.0f + (i % 3) * 1.4f, z = 2.2f + (i / 3) * 1.4f;
                FixBox(solid, Mats.Wood, s, x - 0.6f, x + 0.6f, 0, 0.75f, z - 0.45f, z + 0.45f);
                FixBox(deco, Mats.Colored(produce[i], 0.5f), s, x - 0.55f, x + 0.55f, 0.75f, 0.88f, z - 0.4f, z + 0.4f);
            }

            // checkouts on the right of the door: belt, till, the cashier's seat
            for (int i = 0; i < 2; i++)
            {
                float x = 2.4f + i * 2.4f;
                if (x > w - 1.5f) break;
                FixBox(solid, blue, s, x - 0.35f, x + 0.35f, 0, 0.85f, 1.4f, 4.0f);
                FixBox(deco, Mats.Black, s, x - 0.3f, x + 0.3f, 0.85f, 0.88f, 2.3f, 4.0f);
                FixBox(deco, Mats.Colored(new Color(0.85f, 0.85f, 0.85f), 0.4f), s, x - 0.3f, x + 0.05f, 0.88f, 1.15f, 1.5f, 1.9f);
                FixBox(deco, Mats.Black, s, x + 0.1f, x + 0.3f, 1.0f, 1.35f, 1.7f, 1.72f);
                Label(s, parent, "Kasse " + (i + 1), x, 2.2f, 1.6f, 0.012f, EdekaBlue, true);
                FixBox(deco, yellow, s, x - 0.25f, x + 0.25f, 2.0f, 2.4f, 1.55f, 1.6f);
            }
            // Schäfer's bakery counter to the left of the door
            var sch = Mats.Colored(new Color(0.55f, 0.15f, 0.12f), 0.3f);
            float bx = -w + 0.9f;
            FixBox(solid, sch, s, bx - 0.5f, bx + 0.5f, 0, 1.0f, 0.6f, 4.6f);
            FixBox(solid, Mats.Glass, s, bx - 0.45f, bx + 0.45f, 1.0f, 1.35f, 0.7f, 4.5f);
            for (float z = 0.8f; z < 4.4f; z += 0.2f)
                FixBox(deco, Mats.Colored(new Color(0.75f, 0.5f, 0.22f), 0.2f), s, bx - 0.3f, bx + 0.3f, 1.0f, 1.08f, z - 0.08f, z + 0.08f);
            Label(s, parent, "Schäfer's", bx + 0.55f, 2.3f, 2.6f, 0.02f, Color.white, false);
            // trolleys
            for (int i = 0; i < 4; i++)
            {
                float x = 0.6f + i * 0.25f;
                FixBox(deco, Mats.Mesh, s, x - 0.28f, x + 0.28f, 0.3f, 1.0f, 0.4f, 1.3f);
                FixBox(deco, Mats.Metal, s, x - 0.3f, x + 0.3f, 0, 0.08f, 0.4f, 1.3f);
            }
            EdekaShopping(s, solid, deco, parent, gl, g0, g1);
        }

        /// <summary>
        /// The drinks department along the right-hand wall (a lit glass-door fridge for each drink, beer crates stacked
        /// in front), chips on the first end cap, Brezeln at Schäfer's, and Kasse 1 where you pay. See Gameplay/Groceries.
        /// </summary>
        static void EdekaShopping(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent, float firstGondola, float g0, float g1)
        {
            float w = s.width / 2, D = s.depth, H = s.height;
            var white = Mats.Colored(new Color(0.93f, 0.93f, 0.93f), 0.3f);
            var yellow = Mats.Colored(EdekaYellow, 0.3f);
            var drinks = System.Array.FindAll(Gameplay.Groceries.Products, p => p.Bottle);
            float f0 = 5.5f, f1 = D - 1.6f, len = (f1 - f0) / drinks.Length;
            float fx = w - 0.9f;                                        // front of the fridge cabinet
            FixBox(solid, white, s, fx, w - 0.02f, 0, 2.25f, f0 - 0.1f, f1 + 0.1f);
            for (int i = 0; i < drinks.Length; i++)
            {
                var p = drinks[i];
                float z0 = f0 + i * len, z1 = z0 + len;
                var bottle = Mats.Colored(p.Color, 0.8f);
                var cap = Mats.Colored(Color.Lerp(p.Color, Color.white, 0.5f), 0.5f);
                // shelves full of bottles behind a lit glass door
                FixBox(deco, Mats.LampOn, s, fx - 0.02f, fx, 2.1f, 2.2f, z0 + 0.05f, z1 - 0.05f);
                for (int k = 0; k < 4; k++)
                {
                    float y = 0.25f + k * 0.48f;
                    FixBox(deco, white, s, fx - 0.06f, fx + 0.05f, y - 0.03f, y, z0 + 0.06f, z1 - 0.06f);
                    for (float z = z0 + 0.14f; z < z1 - 0.1f; z += 0.11f)
                    {
                        if (rng.NextDouble() < 0.12) continue;
                        FixBox(deco, bottle, s, fx - 0.05f, fx + 0.02f, y, y + 0.24f, z - 0.035f, z + 0.035f);
                        FixBox(deco, cap, s, fx - 0.03f, fx, y + 0.24f, y + 0.31f, z - 0.015f, z + 0.015f);
                    }
                }
                FixBox(deco, Mats.Glass, s, fx - 0.1f, fx - 0.08f, 0.1f, 2.1f, z0 + 0.03f, z1 - 0.03f);
                FixBox(deco, Mats.Metal, s, fx - 0.16f, fx - 0.1f, 0.9f, 1.4f, z1 - 0.2f, z1 - 0.15f);       // door handle
                // price label on the fridge header
                var lbl = Label2(s, parent, $"{p.Name}\n{Gameplay.Groceries.Euro(p.Price)}", fx - 0.12f, 2.42f, (z0 + z1) / 2, 0.016f, EdekaBlue);
                lbl.transform.rotation = Quaternion.LookRotation(-new Vector3(-s.u.x, 0, -s.u.y));          // faces the aisle
                FixBox(deco, yellow, s, fx - 0.11f, fx - 0.09f, 2.27f, 2.57f, z0 + 0.1f, z1 - 0.1f);
                ShopSpot(s, parent, "Fridge " + p.Name, fx - 0.5f, 1.2f, (z0 + z1) / 2, 0.8f, 2.0f, len * 0.9f,
                    () => $"Take a {p.Name} · {Gameplay.Groceries.Euro(p.Price)}", () => Gameplay.Groceries.Take(p));
            }
            // beer crates stacked in the drinks aisle: 20 bottles each, a few towers
            float cx = w - 3.3f;
            for (float z = g0 + 0.5f; z < g1 - 0.5f; z += 0.95f)
            {
                var p = drinks[rng.Next(4)];
                var crate = Mats.Colored(Color.Lerp(p.Color, Color.black, 0.15f), 0.4f);
                int n = 2 + rng.Next(4);
                for (int k = 0; k < n; k++)
                {
                    float y = k * 0.31f;
                    FixBox(k == 0 ? solid : deco, crate, s, cx - 0.2f, cx + 0.2f, y, y + 0.3f, z - 0.3f, z + 0.3f);
                    FixBox(deco, Mats.Colored(new Color(0.9f, 0.9f, 0.85f), 0.4f), s, cx - 0.17f, cx + 0.17f, y + 0.3f, y + 0.31f, z - 0.27f, z + 0.27f);
                }
                if (n > 1) FixBox(solid, crate, s, cx - 0.2f, cx + 0.2f, 0.3f, n * 0.31f, z - 0.3f, z + 0.3f);
            }
            // hanging department signs
            void Hanging(string text, float x, float z)
            {
                FixBox(deco, yellow, s, x - 1.3f, x + 1.3f, H - 0.75f, H - 0.35f, z - 0.02f, z + 0.02f);
                FixBox(deco, Mats.Metal, s, x - 0.01f, x + 0.01f, H - 0.35f, H, z - 0.01f, z + 0.01f);
                Label(s, parent, text, x, H - 0.55f, z - 0.04f, 0.022f, EdekaBlue, true);
            }
            Hanging("GETRÄNKE", w - 2.4f, 5.2f);
            Hanging("OBST & GEMÜSE", -w + 3.4f, 1.2f);
            Hanging("SÜSSWAREN · KNABBERN", firstGondola, g0 - 0.4f);
            // chips piled on the first end cap
            var chips = Gameplay.Groceries.Find("chips");
            var bagM = Mats.Colored(chips.Color, 0.5f);
            for (int k = 0; k < 3; k++)
                for (float x = firstGondola - 0.42f; x < firstGondola + 0.42f; x += 0.21f)
                    FixBox(deco, bagM, s, x - 0.09f, x + 0.09f, 0.25f + k * 0.45f, 0.55f + k * 0.45f, g0 - 0.22f, g0 - 0.1f);
            ShopSpot(s, parent, "Chips", firstGondola, 1.0f, g0 - 0.45f, 1.1f, 1.8f, 0.5f,
                () => $"Take Chips · {Gameplay.Groceries.Euro(chips.Price)}", () => Gameplay.Groceries.Take(chips));
            // Brezeln at Schäfer's counter
            var brezel = Gameplay.Groceries.Find("brezel");
            ShopSpot(s, parent, "Brezel", -w + 1.7f, 1.2f, 2.6f, 0.6f, 0.6f, 3.6f,
                () => $"Take a Brezel · {Gameplay.Groceries.Euro(brezel.Price)}", () => Gameplay.Groceries.Take(brezel));
            // pay at Kasse 1
            var pay = ShopSpot(s, parent, "Kasse 1", 2.4f, 1.0f, 3.0f, 0.9f, 0.6f, 2.0f,
                () => $"Pay at Kasse 1 · {Gameplay.Groceries.BasketCount} item(s) · {Gameplay.Groceries.Euro(Gameplay.Groceries.BasketTotal)}", Gameplay.Groceries.Pay);
            pay.Available = () => Gameplay.Groceries.BasketCount > 0;
            var watch = parent.gameObject.AddComponent<ShopWatch>();
            watch.Shop = s;
            EdekaFridges = drinks.Length;
        }
        public static int EdekaFridges;

        // ------------------------------------------------------------------ Kita Seemöwe
        /// <summary>Where the people of the Kita stand (world position and yaw), for Gameplay/KitaCast.cs.</summary>
        public static readonly Dictionary<string, (Vector3 pos, float yaw)> KitaSpots = new Dictionary<string, (Vector3, float)>();
        public static Vector3 KitaSeagull, KitaDoorOutside, KitaView, KitaViewLook;

        static float KitaYaw(Shop s, float dx, float dz)
        {
            Vector2 v = s.u * dx - s.n * dz;
            return Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// The Kita's group room as Berlin kitas have it: a cloakroom by the door with a low bench, coat hooks, little jackets
        /// and rows of tiny shoes; two low tables with small chairs and crayons; a round rug with a block tower; a play kitchen;
        /// a wooden loft (Hochebene) with a ladder and a slide, cushions and picture books under it; the children's drawings
        /// and a paper seagull garland; and on the shelf on the back wall the big wooden seagull the Kita is named after.
        /// </summary>
        static void Kita(Shop s, MeshBuilder solid, MeshBuilder deco, Transform parent)
        {
            KitaSpots.Clear();
            float w = s.width / 2, D = s.depth, H = s.height;
            var wood = Mats.Colored(new Color(0.82f, 0.66f, 0.45f), 0.25f);
            var birch = Mats.Colored(new Color(0.9f, 0.8f, 0.62f), 0.25f);
            Color[] fun = { new Color(0.95f, 0.3f, 0.25f), new Color(0.2f, 0.55f, 0.9f), new Color(0.98f, 0.8f, 0.15f), new Color(0.3f, 0.75f, 0.35f), new Color(0.95f, 0.55f, 0.15f), new Color(0.65f, 0.35f, 0.8f) };
            Material F(int i) => Mats.Colored(fun[((i % fun.Length) + fun.Length) % fun.Length], 0.3f);
            var r = new System.Random(7);

            // cloakroom along the right wall by the door: bench, hook rail, jackets, shoe rows
            FixBox(solid, birch, s, w - 0.45f, w - 0.02f, 0.28f, 0.33f, 0.8f, 5.6f);
            FixBox(solid, birch, s, w - 0.42f, w - 0.38f, 0f, 0.28f, 0.9f, 5.5f);
            FixBox(deco, birch, s, w - 0.08f, w - 0.02f, 1.05f, 1.2f, 0.8f, 5.6f);
            for (int i = 0; i < 9; i++)
            {
                float z = 1.05f + i * 0.52f;
                FixBox(deco, Mats.Metal, s, w - 0.16f, w - 0.02f, 1.12f, 1.15f, z - 0.02f, z + 0.02f);
                FixBox(deco, F(i), s, w - 0.2f, w - 0.06f, 0.62f, 1.12f, z - 0.17f, z + 0.17f);            // little jacket
                FixBox(deco, Mats.Colored(fun[(i + 2) % fun.Length] * 0.7f, 0.3f), s, w - 0.4f, w - 0.28f, 0f, 0.07f, z - 0.12f, z - 0.02f);   // a pair of shoes
                FixBox(deco, Mats.Colored(fun[(i + 2) % fun.Length] * 0.7f, 0.3f), s, w - 0.4f, w - 0.28f, 0f, 0.07f, z + 0.02f, z + 0.12f);
                Label(s, parent, ((char)('A' + i)).ToString(), w - 0.03f, 1.32f, z, 0.012f, fun[i % fun.Length]);
            }

            // two low tables with little chairs, crayons and paper
            foreach (var (tx, tz) in new[] { (-3.6f, 2.4f), (-3.6f, 5.0f) })
            {
                FixBox(solid, birch, s, tx - 0.9f, tx + 0.9f, 0.5f, 0.54f, tz - 0.5f, tz + 0.5f);
                foreach (var (lx, lz) in new[] { (-0.8f, -0.42f), (0.8f, -0.42f), (-0.8f, 0.42f), (0.8f, 0.42f) })
                    FixBox(solid, birch, s, tx + lx - 0.03f, tx + lx + 0.03f, 0f, 0.5f, tz + lz - 0.03f, tz + lz + 0.03f);
                for (int c = 0; c < 4; c++)
                {
                    float cx = tx + (c % 2 == 0 ? -0.45f : 0.45f), cz = tz + (c < 2 ? -0.78f : 0.78f), back = c < 2 ? -0.16f : 0.16f;
                    FixBox(solid, F(c + (int)tz), s, cx - 0.16f, cx + 0.16f, 0.29f, 0.32f, cz - 0.16f, cz + 0.16f);
                    FixBox(solid, F(c + (int)tz), s, cx - 0.16f, cx + 0.16f, 0.32f, 0.58f, cz + back - 0.015f, cz + back + 0.015f);
                    foreach (var (ox, oz) in new[] { (-0.13f, -0.13f), (0.13f, -0.13f), (-0.13f, 0.13f), (0.13f, 0.13f) })
                        FixBox(solid, birch, s, cx + ox - 0.015f, cx + ox + 0.015f, 0f, 0.29f, cz + oz - 0.015f, cz + oz + 0.015f);
                    FixBox(deco, Mats.Colored(Color.white, 0.1f), s, cx - 0.15f, cx + 0.15f, 0.545f, 0.548f, tz + (c < 2 ? -0.32f : 0.1f), tz + (c < 2 ? -0.1f : 0.32f));
                }
                for (int k = 0; k < 6; k++) { float kx = tx - 0.2f + k * 0.07f; FixBox(deco, F(k), s, kx - 0.01f, kx + 0.01f, 0.54f, 0.555f, tz - 0.06f, tz + 0.06f); }
            }

            // the round rug with a block tower and blocks scattered about
            float rx = 0.6f, rz = 8.2f;
            for (int i = 0; i < 24; i++)
            {
                float a0 = i * Mathf.PI / 12f, a1 = (i + 1) * Mathf.PI / 12f;
                Vector3 c = s.P(rx, 0.012f, rz), p0 = s.P(rx + Mathf.Cos(a0) * 1.9f, 0.012f, rz + Mathf.Sin(a0) * 1.9f), p1 = s.P(rx + Mathf.Cos(a1) * 1.9f, 0.012f, rz + Mathf.Sin(a1) * 1.9f);
                Vector3 nrm = Vector3.Cross(p0 - c, p1 - c);
                if (nrm.y > 0) deco.Triangle(F(i / 4), c, p0, p1, Vector2.zero, Vector2.up, Vector2.right);
                else deco.Triangle(F(i / 4), c, p1, p0, Vector2.zero, Vector2.up, Vector2.right);
            }
            for (int i = 0; i < 7; i++) FixBox(solid, F(i), s, rx + 0.5f - 0.13f, rx + 0.5f + 0.13f, i * 0.13f, i * 0.13f + 0.12f, rz - 0.4f - 0.13f, rz - 0.4f + 0.13f);
            for (int i = 0; i < 14; i++)
            {
                float bx = rx + (float)(r.NextDouble() * 2.6 - 1.3), bz = rz + (float)(r.NextDouble() * 2.6 - 1.3);
                FixBox(deco, F(i), s, bx - 0.06f, bx + 0.06f, 0.012f, 0.1f, bz - 0.06f, bz + 0.06f);
            }

            // the play kitchen on the left wall: cupboards, a hob with four rings, a little sink, pots
            float kz0 = 8.4f, kz1 = 10.6f;
            FixBox(solid, Mats.Colored(new Color(0.97f, 0.97f, 0.95f), 0.2f), s, -w, -w + 0.5f, 0f, 0.62f, kz0, kz1);
            FixBox(solid, birch, s, -w, -w + 0.52f, 0.62f, 0.66f, kz0, kz1);
            FixBox(deco, F(0), s, -w + 0.5f, -w + 0.52f, 0.08f, 0.56f, kz0 + 0.08f, kz0 + 1.05f);
            FixBox(deco, F(3), s, -w + 0.5f, -w + 0.52f, 0.08f, 0.56f, kz0 + 1.15f, kz1 - 0.08f);
            for (int i = 0; i < 4; i++) FixBox(deco, Mats.Black, s, -w + 0.12f + (i % 2) * 0.22f - 0.08f, -w + 0.12f + (i % 2) * 0.22f + 0.08f, 0.66f, 0.675f, kz0 + 0.3f + (i / 2) * 0.3f - 0.08f, kz0 + 0.3f + (i / 2) * 0.3f + 0.08f);
            FixBox(deco, Mats.Metal, s, -w + 0.1f, -w + 0.4f, 0.6f, 0.665f, kz1 - 0.7f, kz1 - 0.3f);
            FixBox(deco, F(1), s, -w + 0.15f, -w + 0.35f, 0.675f, 0.8f, kz0 + 0.22f, kz0 + 0.42f);       // a pot on the hob
            FixBox(deco, birch, s, -w, -w + 0.3f, 1.35f, 1.39f, kz0, kz1);                                 // shelf above, cups
            for (int i = 0; i < 5; i++) FixBox(deco, F(i + 2), s, -w + 0.08f, -w + 0.2f, 1.39f, 1.5f, kz0 + 0.2f + i * 0.42f, kz0 + 0.32f + i * 0.42f);

            // the wooden loft in the back right corner: posts, deck at 1.3 m with a rail, a ladder, a slide; cushions and books below
            float lx0 = w - 3.2f, lx1 = w - 0.05f, lz0 = D - 3.4f, lz1 = D - 0.05f, ly = 1.3f;
            FixBox(solid, wood, s, lx0, lx1, ly - 0.08f, ly, lz0, lz1);
            foreach (var (px, pz) in new[] { (lx0, lz0), (lx1 - 0.1f, lz0), (lx0, lz1 - 0.1f) })
                FixBox(solid, wood, s, px, px + 0.1f, 0f, ly + 0.9f, pz, pz + 0.1f);
            FixBox(solid, wood, s, lx0, lx1, ly + 0.82f, ly + 0.9f, lz0, lz0 + 0.06f);
            FixBox(solid, wood, s, lx0, lx0 + 0.06f, ly + 0.82f, ly + 0.9f, lz0, lz1);
            for (float x = lx0 + 0.9f; x < lx1 - 0.1f; x += 0.14f) FixBox(deco, wood, s, x, x + 0.03f, ly, ly + 0.82f, lz0, lz0 + 0.03f);
            for (int i = 0; i < 5; i++) FixBox(solid, wood, s, lx0 + 0.15f, lx0 + 0.75f, 0.25f + i * 0.26f, 0.29f + i * 0.26f, lz0 - 0.08f, lz0 - 0.02f);   // ladder rungs
            FixBox(solid, wood, s, lx0 + 0.1f, lx0 + 0.15f, 0f, ly + 0.5f, lz0 - 0.08f, lz0 - 0.02f);
            FixBox(solid, wood, s, lx0 + 0.75f, lx0 + 0.8f, 0f, ly + 0.5f, lz0 - 0.08f, lz0 - 0.02f);
            {
                // the slide: from the deck down towards the rug
                var slide = Mats.Colored(new Color(0.95f, 0.35f, 0.2f), 0.55f);
                Vector3 top0 = s.P(lx0 + 1.4f, ly, lz0), top1 = s.P(lx0 + 2.0f, ly, lz0), bot0 = s.P(lx0 + 1.4f, 0.15f, lz0 - 2.1f), bot1 = s.P(lx0 + 2.0f, 0.15f, lz0 - 2.1f);
                if (Vector3.Cross(top1 - top0, bot0 - top0).y > 0) deco.Quad(slide, top0, top1, bot1, bot0, 0.5f); else deco.Quad(slide, top0, bot0, bot1, top1, 0.5f);
                if (Vector3.Cross(top1 - top0, bot0 - top0).y > 0) deco.Quad(slide, top0, bot0, bot1, top1, 0.5f); else deco.Quad(slide, top0, top1, bot1, bot0, 0.5f);
            }
            for (int i = 0; i < 5; i++)
            {
                float cx = lx0 + 0.6f + (i % 3) * 0.8f, cz = lz0 + 0.8f + (i / 3) * 1.1f;
                FixBox(deco, F(i + 1), s, cx - 0.32f, cx + 0.32f, 0f, 0.18f, cz - 0.32f, cz + 0.32f);                  // cushions
            }
            FixBox(solid, birch, s, lx0 - 0.02f, lx0 + 0.32f, 0f, 0.9f, lz0 + 0.5f, lz1 - 0.3f);                     // book shelf
            for (int i = 0; i < 18; i++) { float bz = lz0 + 0.6f + i * 0.12f; FixBox(deco, F(i), s, lx0 - 0.02f, lx0 + 0.2f, 0.5f, 0.5f + 0.16f + (i % 3) * 0.03f, bz, bz + 0.08f); }

            // the children's drawings on the back wall and the left wall, a paper seagull garland across the room
            for (int i = 0; i < 9; i++)
            {
                float x = -w + 0.8f + i * 0.75f;
                if (x > lx0 - 0.4f) break;
                float y = 1.35f + (i % 2) * 0.35f;
                FixBox(deco, Mats.Colored(Color.white, 0.1f), s, x - 0.3f, x + 0.3f, y - 0.21f, y + 0.21f, D - 0.03f, D - 0.01f);
                FixBox(deco, F(i), s, x - 0.18f, x + 0.12f, y - 0.1f, y + 0.08f, D - 0.035f, D - 0.03f);
                FixBox(deco, F(i + 3), s, x + 0.02f, x + 0.22f, y - 0.16f, y - 0.02f, D - 0.04f, D - 0.035f);
            }
            for (int i = 0; i < 6; i++)
            {
                float z = 3f + i * 1.2f;
                FixBox(deco, Mats.Colored(Color.white, 0.1f), s, -w + 0.9f, -w + 1.5f, 1.3f, 1.72f, z, z + 0.02f);
                FixBox(deco, F(i + 1), s, -w + 1.0f, -w + 1.35f, 1.4f, 1.62f, z - 0.005f, z);
                if (i > 2) break;
            }
            for (int i = 0; i < 14; i++)
            {
                float z = 1.2f + i * (D - 2.4f) / 13f, x = -1.5f + Mathf.Sin(i * 0.7f) * 0.3f, y = H - 0.55f - Mathf.Sin(i / 13f * Mathf.PI) * 0.35f;
                FixBox(deco, Mats.Colored(Color.white, 0.2f), s, x - 0.16f, x + 0.16f, y - 0.01f, y + 0.01f, z - 0.05f, z + 0.05f);     // wings
                FixBox(deco, Mats.Colored(new Color(0.96f, 0.6f, 0.1f), 0.3f), s, x - 0.02f, x + 0.02f, y - 0.03f, y + 0.02f, z + 0.05f, z + 0.1f);  // beak
            }
            FixBox(deco, Mats.Colored(new Color(0.85f, 0.85f, 0.85f), 0.2f), s, -1.52f, -1.48f, H - 0.9f, H - 0.88f, 1f, D - 1f);   // the string

            // the shelf on the back wall with the big wooden seagull (the key hangs from its beak)
            float gx = lx0 - 1.6f, gy = 1.55f;
            FixBox(solid, birch, s, gx - 0.8f, gx + 0.8f, gy - 0.05f, gy, D - 0.35f, D - 0.01f);
            FixBox(solid, Mats.Colored(new Color(0.97f, 0.97f, 0.95f), 0.25f), s, gx - 0.25f, gx + 0.25f, gy, gy + 0.32f, D - 0.28f, D - 0.1f);   // body
            FixBox(solid, Mats.Colored(new Color(0.97f, 0.97f, 0.95f), 0.25f), s, gx - 0.6f, gx + 0.6f, gy + 0.22f, gy + 0.27f, D - 0.24f, D - 0.14f); // wings
            FixBox(solid, Mats.Colored(new Color(0.55f, 0.58f, 0.62f), 0.25f), s, gx - 0.6f, gx - 0.35f, gy + 0.22f, gy + 0.28f, D - 0.24f, D - 0.14f);
            FixBox(solid, Mats.Colored(new Color(0.55f, 0.58f, 0.62f), 0.25f), s, gx + 0.35f, gx + 0.6f, gy + 0.22f, gy + 0.28f, D - 0.24f, D - 0.14f);
            FixBox(solid, Mats.Colored(new Color(0.97f, 0.97f, 0.95f), 0.25f), s, gx + 0.15f, gx + 0.38f, gy + 0.3f, gy + 0.5f, D - 0.25f, D - 0.12f);  // head
            FixBox(solid, Mats.Colored(new Color(0.98f, 0.75f, 0.1f), 0.3f), s, gx + 0.38f, gx + 0.52f, gy + 0.36f, gy + 0.42f, D - 0.21f, D - 0.16f); // beak
            FixBox(deco, Mats.Black, s, gx + 0.3f, gx + 0.33f, gy + 0.43f, gy + 0.46f, D - 0.27f, D - 0.25f);                                          // eye
            KitaSeagull = s.P(gx + 0.45f, gy + 0.3f, D - 0.2f);
            Label(s, parent, "SEEMÖWE", gx, gy + 0.9f, D - 0.03f, 0.025f, new Color(0.15f, 0.35f, 0.7f));

            // outside: the sign over the glass door
            var signBoard = Mats.Colored(new Color(0.15f, 0.38f, 0.72f), 0.3f);
            FixBox(solid, signBoard, s, -2.2f, 2.2f, H + 0.25f, H + 0.95f, -0.12f, -0.02f);
            Label(s, parent, "KITA SEEMÖWE", 0f, H + 0.6f, -0.14f, 0.045f, Color.white, true);

            KitaDoorOutside = s.P(0, 0.05f, -2.5f);
            KitaView = s.P(w - 0.6f, 1.55f, 0.6f);
            KitaViewLook = s.P(-1.2f, 0.7f, D * 0.7f);
            void Spot(string key, float x, float z, float fx, float fz) => KitaSpots[key] = (s.P(x, 0.02f, z), KitaYaw(s, fx - x, fz - z));
            Spot("educator", -2.0f, 3.6f, -3.6f, 3.6f);
            Spot("lotta", lx0 + 1.4f, lz0 + 1.6f, 0f, 4f);      // hiding under the loft
            Spot("ben", rx + 0.9f, rz - 0.1f, rx + 0.5f, rz - 0.4f);
            Spot("aylin", -w + 0.9f, kz0 + 0.9f, -w, kz0 + 0.9f);
            Spot("noah", rx - 0.6f, rz + 0.6f, 0f, 2f);
            Spot("mila", lx0 + 0.6f, lz0 + 0.8f, 0f, 3f);
            Spot("jonas", -3.15f, 1.62f, -3.15f, 2.4f);
        }

        /// <summary>An invisible [E] spot in the shop's frame (a trigger, so it never blocks you).</summary>
        static Gameplay.Interactable ShopSpot(Shop s, Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, System.Func<string> prompt, System.Action use)
        {
            var go = new GameObject("Spot " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = s.P(x, y, z);
            Vector3 inward = -new Vector3(s.n.x, 0, s.n.y);
            go.transform.rotation = Quaternion.LookRotation(inward, Vector3.up);
            // local x must run along u; the box is symmetric in x so only the size order matters
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(sx, sy, sz);
            var it = go.AddComponent<Gameplay.Interactable>();
            it.Prompt = prompt;
            it.OnUse = use;
            ShopSpots.Add(it);
            return it;
        }
        public static readonly List<Gameplay.Interactable> ShopSpots = new List<Gameplay.Interactable>();

        /// <summary>True when a point is inside a shop's room (or its glass front volume).</summary>
        public static bool InRoom(Shop s, Vector3 p, float front = 3.8f)
        {
            Vector2 q = new Vector2(p.x, p.z) - s.c;
            float x = Vector2.Dot(q, s.u), z = -Vector2.Dot(q, s.n);
            return Mathf.Abs(x) < s.width / 2 && z > -front && z < s.depth && p.y > s.floorY - 1f && p.y < s.floorY + s.height + 0.5f;
        }
    }

    /// <summary>Leaving the EDEKA with an unpaid basket.</summary>
    public class ShopWatch : MonoBehaviour
    {
        public Shops.Shop Shop;
        bool wasIn;
        void Update()
        {
            var gm = Gameplay.GameManager.I;
            if (gm == null || gm.Player == null || Shop == null) return;
            bool inside = Shops.InRoom(Shop, gm.Player.transform.position);
            if (wasIn && !inside) Gameplay.Groceries.WalkedOut();
            wasIn = inside;
        }
    }

}
