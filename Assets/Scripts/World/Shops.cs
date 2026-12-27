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
            ("EDEKA", "supermarket", new Vector2(-182.8f, 283.5f), 22f, 16f, "Alt-Stralau"),
            // the bike shop in the courtyard block Glasbläserallee 21-25 (OSM relation 11733012), shop window on Glasbläserallee
            ("Radladen.", "bikes", new Vector2(-25.9f, 430.8f), 18f, 10f, "Glasbläserallee"),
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
                float open = spec.kind == "supermarket" ? Mathf.Min(12f, w) : w;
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
            Material floor = s.kind == "cafe" ? Mats.Parquet : Mats.Tiles;
            var wall = Mats.Colored(s.kind == "cafe" ? new Color(0.93f, 0.9f, 0.84f) : new Color(0.95f, 0.95f, 0.93f), 0.1f);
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
                l.intensity = s.kind == "cafe" ? 1.1f : 1.4f;
                l.color = s.kind == "cafe" ? new Color(1f, 0.86f, 0.68f) : new Color(1f, 0.98f, 0.94f);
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
            // counter along the right wall: dark green front, oak top, cake display and the espresso machine
            FixBox(solid, green, s, w - 1.0f, w - 0.35f, 0, 1.0f, 1.5f, D - 1.2f);
            FixBox(solid, oak, s, w - 1.05f, w - 0.3f, 1.0f, 1.06f, 1.45f, D - 1.15f);
            FixBox(solid, Mats.Glass, s, w - 1.0f, w - 0.4f, 1.06f, 1.45f, 1.6f, 3.0f);
            for (int i = 0; i < 6; i++)
            {
                float cz = 1.75f + i * 0.22f;
                var cake = Mats.Colored(i % 3 == 0 ? new Color(0.45f, 0.25f, 0.15f) : i % 3 == 1 ? new Color(0.95f, 0.88f, 0.75f) : new Color(0.85f, 0.3f, 0.35f), 0.3f);
                FixBox(deco, cake, s, w - 0.85f, w - 0.6f, 1.1f, 1.22f, cz - 0.08f, cz + 0.08f);
            }
            Coffee(deco, s, w - 0.7f, 1.06f, D - 2.0f);
            // shelves with cups behind the counter
            for (int k = 0; k < 3; k++)
            {
                FixBox(deco, oak, s, w - 0.3f, w - 0.02f, 1.4f + k * 0.4f, 1.44f + k * 0.4f, 2.0f, D - 1.0f);
                for (float z = 2.2f; z < D - 1.2f; z += 0.25f)
                    FixBox(deco, Mats.PaintWhite, s, w - 0.22f, w - 0.1f, 1.44f + k * 0.4f, 1.56f + k * 0.4f, z - 0.05f, z + 0.05f);
            }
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
            for (int gi = 0; gi < 4; gi++)
            {
                float x = -w + 3.5f + gi * ((w * 2 - 7f) / 3f);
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
        }
    }
}
