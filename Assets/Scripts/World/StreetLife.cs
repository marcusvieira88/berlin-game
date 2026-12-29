using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// What stands in the streets: BVG bus stops at their OSM positions, cars parked along the kerbs of the
    /// peninsula (German makes, and this being Stralau, some Porsches), and the Ringbahn viaduct that carries
    /// the S-Bahn over Alt-Stralau and the Spree.
    /// </summary>
    public class StreetLife
    {
        readonly WorldBuilder world;
        readonly Transform parent;
        readonly MeshBuilder solid = new MeshBuilder(), deco = new MeshBuilder();
        readonly System.Random rng = new System.Random(1990);
        readonly List<(List<Vector2> poly, Rect box)> buildings = new List<(List<Vector2>, Rect)>();
        readonly List<Vector2> stopsAt = new List<Vector2>();

        /// <summary>Top of the S-Bahn track bed above the river surface.</summary>
        public static float DeckY(WorldData d) => d.terrain.landY + 5.7f;   // ≈4.5 m clear under the girders, like the bridge over Alt-Stralau

        /// <summary>Streets on the peninsula that get parked cars.</summary>
        static readonly HashSet<string> ParkingStreets = new HashSet<string>
        {
            "Alt-Stralau", "Tunnelstraße", "Bahrfeldtstraße", "Fischzug", "Krachtstraße", "Glasbläserallee",
            "Friedrich-Junge-Straße", "Bootsbauerstraße", "Dora-Benjamin-Park", "Palmkernzeile", "Am Speicher",
            "Jollenseglerstraße", "Ankerplatz", "Hansa-Ufer", "Medaillonplatz", "Markgrafendamm",
        };

        public StreetLife(WorldBuilder world, Transform root)
        {
            this.world = world;
            parent = new GameObject("Street life").transform;
            parent.SetParent(root, false);
            foreach (var b in world.Data.buildings)
            {
                var poly = WorldBuilder.Poly(b.p);
                if (poly.Count < 3) continue;
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                foreach (var p in poly) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.y); z1 = Mathf.Max(z1, p.y); }
                buildings.Add((poly, Rect.MinMaxRect(x0, z0, x1, z1)));
            }
        }

        float Ground(float x, float z) => Site.InSlab(new Vector3(x, 0, z)) ? Site.GroundY : world.GroundAt(x, z);
        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        bool InBuilding(Vector2 p, float margin)
        {
            foreach (var (poly, box) in buildings)
            {
                if (p.x < box.xMin - margin || p.x > box.xMax + margin || p.y < box.yMin - margin || p.y > box.yMax + margin) continue;
                if (Triangulator.PointInPolygon(p, poly)) return true;
                if (margin > 0)
                    foreach (var d in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                        if (Triangulator.PointInPolygon(p + d * margin, poly)) return true;
            }
            return false;
        }

        public void Build()
        {
            BusStops();
            TerminusBus();
            ParkedCars();
            StreetFurniture();
            solid.Build("Street life (solid)", parent, true);
            deco.Build("Street life (deco)", parent, false);
            Viaduct();
        }

        // ------------------------------------------------------------------ BVG bus stops
        static readonly Color BvgYellow = new Color(0.97f, 0.83f, 0.05f);

        void BusStops()
        {
            if (world.Data.stops == null) return;
            var frame = Mats.Colored(new Color(0.18f, 0.2f, 0.22f), 0.5f);
            var yellow = Mats.Colored(BvgYellow, 0.3f);
            var green = Mats.Colored(new Color(0.0f, 0.5f, 0.27f), 0.3f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.2f);
            bool busPlaced = false;
            // every stop is served in both directions: one platform on each side of the street. OSM often has
            // only one of the pair, or both nodes on the carriageway, so pair them up by name and put the
            // second one across the road from the first (a little further along, as on the real street).
            var found = new List<(string name, bool shelter, Vector2 onRoad, Vector2 dir, float roadW, Vector2 side)>();
            foreach (var st in world.Data.stops)
            {
                var pos = new Vector2(st.x, st.z);
                if (world.GroundAt(st.x, st.z) < world.Data.terrain.landY - 1f) continue;
                if (!NearestRoad(pos, 25f, out var onR, out var dr, out var rw)) continue;
                Vector2 perp = new Vector2(-dr.y, dr.x);
                Vector2 off = pos - onR;
                Vector2 side = off.magnitude > 1.0f ? off.normalized : Vector2.zero;    // zero: on the carriageway, side unknown
                found.Add((st.name, st.shelter != "no", onR, dr, rw, side));
            }
            var sites = new List<(string name, bool shelter, Vector2 onRoad, Vector2 dir, float roadW, Vector2 n)>();
            var used = new bool[found.Count];
            for (int i = 0; i < found.Count; i++)
            {
                if (used[i]) continue;
                used[i] = true;
                var A = found[i];
                int j = -1;
                for (int k = i + 1; k < found.Count; k++)
                    if (!used[k] && found[k].name == A.name && Vector2.Distance(found[k].onRoad, A.onRoad) < 120f) { j = k; break; }
                Vector2 perpA = new Vector2(-A.dir.y, A.dir.x);
                if (j >= 0)
                {
                    used[j] = true;
                    var B = found[j];
                    Vector2 perpB = new Vector2(-B.dir.y, B.dir.x);
                    Vector2 nA = A.side != Vector2.zero ? A.side : (B.side != Vector2.zero ? -B.side : perpA);
                    Vector2 nB = B.side != Vector2.zero && Vector2.Dot(B.side, nA) < 0 ? B.side : -nA;
                    // snap to the road normals
                    nA = perpA * Mathf.Sign(Vector2.Dot(perpA, nA) + 1e-4f);
                    nB = perpB * Mathf.Sign(Vector2.Dot(perpB, nB) + 1e-4f);
                    sites.Add((A.name, A.shelter, A.onRoad, A.dir, A.roadW, nA));
                    sites.Add((B.name, B.shelter, B.onRoad, B.dir, B.roadW, nB));
                    // both on the same spot of the road: move the second one 18 m along
                    if (Vector2.Distance(A.onRoad, B.onRoad) < 6f)
                    {
                        var last = sites[sites.Count - 1];
                        Vector2 moved = last.onRoad + last.dir * 18f;
                        if (NearestRoad(moved, 10f, out var onM, out var dM, out var wM))
                            sites[sites.Count - 1] = (last.name, last.shelter, onM, dM, wM, new Vector2(-dM.y, dM.x) * Mathf.Sign(Vector2.Dot(new Vector2(-dM.y, dM.x), nB) + 1e-4f));
                    }
                }
                else
                {
                    Vector2 nA = A.side != Vector2.zero ? perpA * Mathf.Sign(Vector2.Dot(perpA, A.side) + 1e-4f) : perpA;
                    sites.Add((A.name, A.shelter, A.onRoad, A.dir, A.roadW, nA));
                    Vector2 other = A.onRoad - A.dir * 18f;
                    if (NearestRoad(other, 10f, out var onO, out var dO, out var wO))
                    {
                        Vector2 pO = new Vector2(-dO.y, dO.x);
                        sites.Add((A.name, false, onO, dO, wO, pO * Mathf.Sign(Vector2.Dot(pO, -nA) + 1e-4f)));
                    }
                }
            }
            int added = sites.Count - found.Count;
            int slid = 0, dropped = 0;
            foreach (var s0 in sites)
            {
                // the platform must stand on the pavement: not on this or any other carriageway, not in a house or the
                // water. Slide it along the kerb until it is clear (junctions, a side street's mouth), else leave it out.
                var s = s0;
                bool clear = false;
                foreach (float off in new[] { 0f, 4f, -4f, 8f, -8f, 12f, -12f, 16f, -16f, 22f, -22f })
                {
                    Vector2 onT = s0.onRoad, dT = s0.dir; float wT = s0.roadW;
                    if (off != 0f && !NearestRoad(s0.onRoad + s0.dir * off, 6f, out onT, out dT, out wT)) continue;
                    Vector2 pT = new Vector2(-dT.y, dT.x), nT = pT * Mathf.Sign(Vector2.Dot(pT, s0.n) + 1e-4f);
                    if (StopClear(onT, dT, wT, nT, s0.shelter))
                    {
                        s = (s0.name, s0.shelter, onT, dT, wT, nT);
                        clear = true; if (off != 0f) slid++;
                        break;
                    }
                }
                if (!clear) { dropped++; continue; }
                var onRoad = s.onRoad; var dir = s.dir; var roadW = s.roadW;
                Vector2 n = s.n;                                     // from the road towards the pavement
                Vector2 kerb = onRoad + n * (roadW / 2 + 0.4f);
                Vector2 c = kerb + n * 2.2f;                         // shelter centre, open side towards the road
                if (InBuilding(c, 0.5f)) c = kerb + n * 1.4f;
                stopsAt.Add(c);
                float g = Ground(c.x, c.y);
                Vector2 a = dir;                                     // along the road
                bool shelter = s.shelter;
                if (shelter)
                {
                    float hw = 1.9f, d = 0.8f;
                    // posts, glass back and side panels, flat dark roof leaning to the back
                    foreach (var o in new[] { -hw, hw })
                    {
                        solid.Box(frame, V(c + a * o + n * d, g) - new Vector3(0.05f, 0, 0.05f), V(c + a * o + n * d, g + 2.45f) + new Vector3(0.05f, 0, 0.05f));
                        solid.Box(frame, V(c + a * o - n * d, g) - new Vector3(0.05f, 0, 0.05f), V(c + a * o - n * d, g + 2.5f) + new Vector3(0.05f, 0, 0.05f));
                    }
                    solid.Wall(Mats.BalconyGlass, c - a * hw + n * d, c + a * hw + n * d, g + 0.1f, g + 2.3f, 0.02f);
                    solid.Wall(Mats.BalconyGlass, c - a * hw + n * d, c - a * hw - n * (d - 0.4f), g + 0.1f, g + 2.3f, 0.02f);
                    // the advert panel at the other end: BVG yellow, lit
                    solid.Wall(frame, c + a * hw + n * d, c + a * hw - n * (d - 0.2f), g + 0.15f, g + 2.3f, 0.1f);
                    deco.Wall(yellow, c + a * (hw - 0.07f) + n * (d - 0.08f), c + a * (hw - 0.07f) - n * (d - 0.3f), g + 0.35f, g + 2.1f, 0.02f);
                    deco.Wall(Mats.LampOn, c + a * (hw + 0.07f) + n * (d - 0.08f), c + a * (hw + 0.07f) - n * (d - 0.3f), g + 0.35f, g + 2.1f, 0.02f);
                    var r0 = V(c - a * (hw + 0.15f) - n * (d + 0.25f), g + 2.5f);
                    var r1 = V(c + a * (hw + 0.15f) - n * (d + 0.25f), g + 2.5f);
                    var r2 = V(c + a * (hw + 0.15f) + n * (d + 0.15f), g + 2.42f);
                    var r3 = V(c - a * (hw + 0.15f) + n * (d + 0.15f), g + 2.42f);
                    solid.Quad(frame, r0, r1, r2, r3); solid.Quad(frame, r3, r2, r1, r0);
                    // three single seats and the timetable case
                    for (int k = -1; k <= 1; k++)
                    {
                        var sp = c + a * (k * 0.55f - 0.4f) + n * (d - 0.3f);
                        deco.Box(frame, V(sp, g + 0.42f) - new Vector3(0.2f, 0, 0.2f), V(sp, g + 0.48f) + new Vector3(0.2f, 0, 0.2f));
                    }
                    deco.Wall(white, c - a * 0.2f + n * (d - 0.03f), c + a * 0.6f + n * (d - 0.03f), g + 1.1f, g + 1.9f, 0.02f);
                }
                // the stop sign: yellow pole, green H on a yellow disc, the stop's name below
                Vector2 pole = kerb + n * 0.4f + a * (shelter ? -3.0f : 0f);
                float pg = Ground(pole.x, pole.y);
                solid.Box(yellow, V(pole, pg) - new Vector3(0.04f, 0, 0.04f), V(pole, pg + 2.9f) + new Vector3(0.04f, 0, 0.04f));
                Disc(deco, yellow, V(pole, pg + 2.6f), a, n, 0.3f);
                Disc(deco, green, V(pole, pg + 2.6f) + V(n * 0.012f, 0), a, n, 0.26f);
                Disc(deco, green, V(pole, pg + 2.6f) - V(n * 0.012f, 0), a, n, 0.26f);
                foreach (var side in new[] { 1f, -1f })
                {
                    Label("H", V(pole + n * (0.03f * side), pg + 2.6f), n * side, 0.045f, BvgYellow);
                    deco.Wall(white, pole - a * 0.45f + n * 0.0f, pole + a * 0.45f, pg + 2.05f, pg + 2.25f, 0.03f);
                    Label(s.name, V(pole + n * (0.025f * side), pg + 2.15f), n * side, Mathf.Min(0.012f, 0.16f / Mathf.Max(8, s.name.Length)), new Color(0.05f, 0.25f, 0.15f));
                }
                deco.Wall(white, pole - a * 0.2f, pole + a * 0.2f, pg + 1.4f, pg + 1.9f, 0.04f);
                Label("BVG", V(pole + n * 0.03f, pg + 1.82f), n, 0.01f, new Color(0.1f, 0.1f, 0.1f));

                // a 347 left at the Glasbläserallee stop by the cafés, doors open, nobody aboard
                if (!busPlaced && s.name == "Glasbläserallee")
                {
                    busPlaced = true;
                    Vector2 bp = onRoad + n * (roadW / 2 - 1.4f) - a * 9f;
                    Bus(bp, Mathf.Atan2(a.x, a.y) * Mathf.Rad2Deg, Ground(bp.x, bp.y), "347", "Tunnelstraße");
                }
            }
            Debug.Log($"[street] {sites.Count - dropped} bus stops ({added} added so every stop has a platform on both sides of the street; {slid} slid along the kerb off a carriageway, {dropped} without room left out)");
            StopsDropped = dropped;
        }

        /// <summary>An M43 parked in the turning loop at the end of Tunnelstraße, where the buses wait between runs.</summary>
        void TerminusBus()
        {
            foreach (var r in world.Data.roads)
            {
                if (r.name != "Tunnelstraße" || r.hw != "service" || r.p.Length < 20) continue;
                int best = -1; float bestL = 0;
                for (int i = 0; i + 3 < r.p.Length; i += 2)
                {
                    float l = Vector2.Distance(new Vector2(r.p[i], r.p[i + 1]), new Vector2(r.p[i + 2], r.p[i + 3]));
                    if (l > bestL) { bestL = l; best = i; }
                }
                if (best < 0) continue;
                Vector2 a = new Vector2(r.p[best], r.p[best + 1]), b = new Vector2(r.p[best + 2], r.p[best + 3]);
                Vector2 c = (a + b) / 2, u = (b - a).normalized;
                Vector2 bp = c + new Vector2(u.y, -u.x) * 0.6f;
                Bus(bp, Mathf.Atan2(u.x, u.y) * Mathf.Rad2Deg, Ground(bp.x, bp.y), "M43", "Nicht einsteigen");
                Debug.Log($"[street] M43 parked at the Tunnelstraße loop ({bp.x:0}, {bp.y:0})");
                return;
            }
        }

        void Disc(MeshBuilder mb, Material m, Vector3 c, Vector2 along, Vector2 n, float r)
        {
            Vector3 u = new Vector3(along.x, 0, along.y), up = Vector3.up, nn = new Vector3(n.x, 0, n.y);
            const int seg = 16;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                Vector3 p0 = c + (u * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * r, p1 = c + (u * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * r;
                mb.Triangle(m, c, p0, p1, Vector2.zero, Vector2.zero, Vector2.zero);
                mb.Triangle(m, c, p1, p0, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        GameObject Label(string text, Vector3 pos, Vector2 facing, float size, Color c)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var go = new GameObject("Label " + text);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(-new Vector3(facing.x, 0, facing.y));
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = size;
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            tm.fontStyle = FontStyle.Bold;
            return go;
        }

        /// <summary>Where the parked buses stand (for the automated screenshots).</summary>
        /// <summary>First parked car (position, yaw) for the close-up capture.</summary>
        public static (Vector3 pos, float yaw)? FirstCar;
        public static readonly List<(string line, Vector3 pos, float yaw)> ParkedBuses = new List<(string, Vector3, float)>();

        void Bus(Vector2 p, float yaw, float g, string line, string destination)
        {
            ParkedBuses.Add((line, V(p, g), yaw));
            // its own object, so you can get in and drive it away (Gameplay/DrivableBus.cs)
            var go = new GameObject("Bus " + line);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(V(p, g), Quaternion.Euler(0, yaw, 0));
            var solid = new MeshBuilder(); var deco = new MeshBuilder();
            var yellow = Mats.Colored(BvgYellow, 0.5f);
            float L = 12f, W = 2.55f;
            solid.Box(yellow, new Vector3(-W / 2, 0.35f, -L / 2), new Vector3(W / 2, 1.1f, L / 2));
            solid.Box(Mats.Colored(new Color(0.1f, 0.13f, 0.16f), 0.95f), new Vector3(-W / 2 + 0.02f, 1.1f, -L / 2 + 0.3f), new Vector3(W / 2 - 0.02f, 2.3f, L / 2 - 0.05f));
            for (float z = -L / 2 + 0.6f; z < L / 2 - 1.5f; z += 2.4f)
                solid.Box(yellow, new Vector3(-W / 2 - 0.005f, 1.1f, z), new Vector3(W / 2 + 0.005f, 2.3f, z + 0.12f));     // window pillars
            solid.Box(yellow, new Vector3(-W / 2, 2.3f, -L / 2), new Vector3(W / 2, 3.0f, L / 2));
            solid.Box(yellow, new Vector3(-W / 2, 1.1f, -L / 2), new Vector3(W / 2, 2.3f, -L / 2 + 0.3f));
            solid.Box(Mats.Black, new Vector3(-0.9f, 2.4f, L / 2 - 0.02f), new Vector3(0.9f, 2.75f, L / 2 + 0.02f));
            deco.Box(Mats.Highlight, new Vector3(-0.85f, 2.45f, L / 2 + 0.02f), new Vector3(0.85f, 2.7f, L / 2 + 0.03f));
            // driver's seat and wheel, front left
            deco.Box(Mats.Fabric(new Color(0.15f, 0.18f, 0.25f)), new Vector3(-W / 2 + 0.35f, 0.9f, L / 2 - 2.0f), new Vector3(-W / 2 + 0.95f, 1.35f, L / 2 - 1.45f));
            deco.CylinderX(Mats.Black, -W / 2 + 0.6f, -W / 2 + 0.64f, 1.55f, L / 2 - 0.95f, 0.22f, 16);
            foreach (var z in new[] { -L / 2 + 2.4f, L / 2 - 2.6f })
                foreach (var sx in new[] { -1f, 1f })
                    deco.Wheel(Mats.Black, Mats.Metallic(new Color(0.7f, 0.71f, 0.72f), 0.8f, 0.9f), sx, sx * (W / 2 - 0.15f), sx * (W / 2 + 0.06f), 0.5f, z, 0.5f);
            // destination displays: front (orange LEDs on black), side by the door, rear line number
            solid.Box(Mats.Black, new Vector3(-W / 2 - 0.02f, 2.35f, L / 2 - 4.2f), new Vector3(-W / 2 + 0.02f, 2.65f, L / 2 - 2.6f));
            solid.Box(Mats.Black, new Vector3(-0.5f, 2.4f, -L / 2 - 0.02f), new Vector3(0.5f, 2.75f, -L / 2 + 0.02f));
            var body = solid.Build("Bus body", go.transform, true);
            body.isStatic = false;
            var details = deco.Build("Bus details", go.transform, false);
            details.isStatic = false;
            var q = Quaternion.Euler(0, yaw, 0);
            Vector2 fwd = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
            Vector2 left = new Vector2(-fwd.y, fwd.x);
            var led = new Color(1f, 0.62f, 0.1f);
            var labels = new[]
            {
                Label(line + "  " + destination, V(p, g) + q * new Vector3(0, 2.58f, L / 2 + 0.045f), fwd, 0.0085f, led),
                Label(line + "  " + destination, V(p, g) + q * new Vector3(-W / 2 - 0.035f, 2.5f, L / 2 - 3.4f), left, 0.006f, led),
                Label(line, V(p, g) + q * new Vector3(0, 2.58f, -L / 2 - 0.035f), -fwd, 0.012f, led),
                Label("BVG", V(p, g + 1.6f) + q * new Vector3(-W / 2 - 0.02f, 0, -2f), left, 0.03f, Color.white),
                Label("BVG", V(p, g + 1.6f) + q * new Vector3(W / 2 + 0.02f, 0, -2f), -left, 0.03f, Color.white),
            };
            foreach (var l in labels) if (l != null) l.transform.SetParent(go.transform, true);
            Gameplay.DrivableBus.Attach(go, line, L, W);
        }

        static Vector2 Rot2(float yaw) { float r = yaw * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(r), -Mathf.Sin(r)); }

        public static int StopsDropped { get; private set; }

        // a stop's shelter (or just its pole) clear of every carriageway, house and the water
        bool StopClear(Vector2 onRoad, Vector2 dir, float roadW, Vector2 n, bool shelter)
        {
            Vector2 kerb = onRoad + n * (roadW / 2 + 0.4f);
            Vector2 c = kerb + n * 2.2f;
            if (InBuilding(c, 0.5f)) c = kerb + n * 1.4f;
            var pts = new List<Vector2> { kerb + n * 0.4f + dir * (shelter ? -3.0f : 0f) };
            if (shelter)
                foreach (float u in new[] { -2.1f, 0f, 2.1f })
                    foreach (float v in new[] { -0.9f, 0.9f }) pts.Add(c + dir * u + n * v);
            foreach (var p in pts)
            {
                if (InBuilding(p, 0f) || world.GroundAt(p.x, p.y) < world.Data.terrain.landY - 0.4f) return false;
                foreach (var r in world.Data.roads)
                {
                    if (r.area != 0 || r.p == null || !(Drivable(r.hw) || r.hw == "service")) continue;
                    var q = r.p;
                    for (int i = 0; i + 3 < q.Length; i += 2)
                    {
                        Vector2 a = new Vector2(q[i], q[i + 1]), b = new Vector2(q[i + 2], q[i + 3]);
                        if ((a.x < p.x - 40f && b.x < p.x - 40f) || (a.x > p.x + 40f && b.x > p.x + 40f)) continue;
                        Vector2 ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                        if ((p - (a + ab * t)).magnitude < r.w * 0.5f + 0.25f) return false;
                    }
                }
            }
            return true;
        }

        bool NearestRoad(Vector2 p, float maxD, out Vector2 at, out Vector2 dir, out float width)
        {
            at = p; dir = Vector2.right; width = 6f;
            float best = maxD;
            foreach (var r in world.Data.roads)
            {
                if (r.area != 0 || r.bridge != 0 || !Drivable(r.hw)) continue;
                var q = r.p;
                for (int i = 0; i + 3 < q.Length; i += 2)
                {
                    Vector2 a = new Vector2(q[i], q[i + 1]), b = new Vector2(q[i + 2], q[i + 3]);
                    Vector2 ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    Vector2 c = a + ab * t;
                    float d = (p - c).magnitude;
                    if (d < best) { best = d; at = c; dir = ab.normalized; width = r.w; }
                }
            }
            return best < maxD;
        }

        static bool Drivable(string hw) => hw == "residential" || hw == "tertiary" || hw == "secondary" || hw == "primary" ||
                                           hw == "living_street" || hw == "unclassified";

        // ------------------------------------------------------------------ parked cars
        enum Model { Hatch, Sedan, Estate, Suv, Coupe, Van, Small, Taycan }

        static readonly (Model m, string make, float weight)[] Fleet =
        {
            (Model.Hatch, "VW Golf", 14), (Model.Hatch, "Audi A3", 6), (Model.Hatch, "BMW 1er", 5), (Model.Hatch, "Mercedes A-Klasse", 5),
            (Model.Sedan, "Mercedes E-Klasse", 6), (Model.Sedan, "BMW 5er", 6), (Model.Sedan, "Audi A6", 4), (Model.Sedan, "Mercedes S-Klasse", 2),
            (Model.Estate, "Audi A6 Avant", 6), (Model.Estate, "BMW 3er Touring", 6), (Model.Estate, "VW Passat Variant", 7), (Model.Estate, "Mercedes C T-Modell", 4),
            (Model.Suv, "Porsche Cayenne", 5), (Model.Suv, "BMW X5", 5), (Model.Suv, "Audi Q7", 3), (Model.Suv, "Mercedes GLE", 3), (Model.Suv, "VW Tiguan", 6), (Model.Suv, "Porsche Macan", 4),
            (Model.Coupe, "Porsche 911", 4), (Model.Taycan, "Porsche Taycan", 2),
            (Model.Van, "VW Multivan", 4), (Model.Van, "Mercedes Sprinter", 2),
            (Model.Small, "smart fortwo", 3), (Model.Small, "MINI", 4), (Model.Small, "VW up!", 3),
        };

        static readonly Color[] Paints =
        {
            new Color(0.05f, 0.05f, 0.06f), new Color(0.05f, 0.05f, 0.06f), new Color(0.92f, 0.92f, 0.9f), new Color(0.92f, 0.92f, 0.9f),
            new Color(0.62f, 0.64f, 0.66f), new Color(0.38f, 0.4f, 0.42f), new Color(0.38f, 0.4f, 0.42f), new Color(0.1f, 0.14f, 0.27f),
            new Color(0.25f, 0.27f, 0.29f), new Color(0.47f, 0.06f, 0.07f), new Color(0.14f, 0.24f, 0.18f), new Color(0.55f, 0.5f, 0.42f),
        };

        Model Pick(out string make)
        {
            float total = 0; foreach (var f in Fleet) total += f.weight;
            float r = (float)rng.NextDouble() * total;
            foreach (var f in Fleet) { r -= f.weight; if (r <= 0) { make = f.make; return f.m; } }
            make = "VW Golf"; return Model.Hatch;
        }

        void ParkedCars()
        {
            var data = world.Data;
            // junctions: road nodes used by more than one road
            var nodeUse = new Dictionary<Vector2Int, int>();
            foreach (var r in data.roads)
            {
                if (r.area != 0 || !(Drivable(r.hw) || r.hw == "service")) continue;
                for (int i = 0; i + 1 < r.p.Length; i += 2)
                {
                    var k = new Vector2Int(Mathf.RoundToInt(r.p[i] * 2), Mathf.RoundToInt(r.p[i + 1] * 2));
                    nodeUse[k] = nodeUse.TryGetValue(k, out var c) ? c + 1 : 1;
                }
            }
            var junctions = new List<Vector2>();
            foreach (var kv in nodeUse) if (kv.Value > 1) junctions.Add(new Vector2(kv.Key.x * 0.5f, kv.Key.y * 0.5f));
            var placed = new List<Vector2>();
            var placedDir = new List<(Vector2 c, Vector2 d)>();
            ParkedSpots.Clear();
            int count = 0;
            foreach (var r in data.roads)
            {
                if (r.area != 0 || r.bridge != 0 || !Drivable(r.hw) || string.IsNullOrEmpty(r.name) || !ParkingStreets.Contains(r.name)) continue;
                var q = r.p;
                for (int i = 0; i + 3 < q.Length; i += 2)
                {
                    Vector2 a = new Vector2(q[i], q[i + 1]), b = new Vector2(q[i + 2], q[i + 3]);
                    float len = (b - a).magnitude;
                    if (len < 6f) continue;
                    Vector2 d = (b - a) / len, n = new Vector2(-d.y, d.x);
                    float off = r.w / 2 - 1.05f;
                    // a bus (2.55 m) has to get through: cars on both kerbs only if the lane between them stays 3.8 m wide,
                    // otherwise the whole street parks on one side (the same side all along the street)
                    bool bothSides = 2f * off - CarWidth >= BusLane;
                    float oneSide = (Mathf.Abs(r.name.GetHashCode()) % 2 == 0) ? 1f : -1f;
                    foreach (var side in new[] { 1f, -1f })
                    {
                        if (!bothSides && side != oneSide) continue;
                        for (float s = 3f; s < len - 3f; s += 5.9f)
                        {
                            if (rng.NextDouble() < 0.3) continue;
                            Vector2 c = a + d * s + n * (off * side);
                            if (!Free(c, junctions, placed)) continue;
                            if (!LaneClear(c, d, r, placedDir)) continue;
                            if (Entrances.OnDriveLane(c, 3.4f) || Entrances.OnDriveLane(c + d * 2f, 3.0f) || Entrances.OnDriveLane(c - d * 2f, 3.0f)) continue;   // a garage driveway comes out here
                            var model = Pick(out var make);
                            float yaw = Mathf.Atan2(d.x * side, d.y * side) * Mathf.Rad2Deg;     // parked in the driving direction of its lane
                            Car(V(c, Ground(c.x, c.y)), yaw, model, Paints[rng.Next(Paints.Length)], make);
                            placed.Add(c);
                            placedDir.Add((c, d));
                            ParkedSpots.Add((c, d));
                            count++;
                        }
                    }
                }
            }
            Debug.Log($"[street] {count} parked cars, {stopsAt.Count} bus stops");
        }

        // ------------------------------------------------------------------ lamps, bins, road markings
        /// <summary>
        /// The things every Berlin street has and the peninsula lacked: street lamps along the kerb (every ~30 m,
        /// sides alternating), an orange BSR litter bin on every third one, and a dashed white centre line on the
        /// wider streets.
        /// </summary>
        void StreetFurniture()
        {
            var data = world.Data;
            float land = data.terrain.landY;
            var pole = Mats.Colored(new Color(0.24f, 0.27f, 0.26f), 0.45f);
            var head = Mats.Anthracite;
            var bsr = Mats.Colored(new Color(0.96f, 0.42f, 0.05f), 0.35f);
            var white = Mats.PaintWhite;
            var lamps = new List<Vector2>();
            int lampCount = 0, bins = 0, dashes = 0;
            // junction nodes, to keep lamps out of the crossings
            var nodeUse = new Dictionary<Vector2Int, int>();
            foreach (var r in data.roads)
            {
                if (r.area != 0 || !(Drivable(r.hw) || r.hw == "service")) continue;
                for (int i = 0; i + 1 < r.p.Length; i += 2)
                {
                    var k = new Vector2Int(Mathf.RoundToInt(r.p[i] * 2), Mathf.RoundToInt(r.p[i + 1] * 2));
                    nodeUse[k] = nodeUse.TryGetValue(k, out var c) ? c + 1 : 1;
                }
            }
            var junctions = new List<Vector2>();
            foreach (var kv in nodeUse) if (kv.Value > 1) junctions.Add(new Vector2(kv.Key.x * 0.5f, kv.Key.y * 0.5f));
            float RoadY(Vector2 p) => Site.InSlab(new Vector3(p.x, 0, p.y)) ? land + 0.06f : world.GroundAt(p.x, p.y);

            foreach (var r in data.roads)
            {
                if (r.area != 0 || r.bridge != 0 || !Drivable(r.hw) || string.IsNullOrEmpty(r.name) || !ParkingStreets.Contains(r.name)) continue;
                var pts = WorldBuilder.Poly(r.p);
                float run = 0f, nextLamp = 8f, nextDash = 2f;
                int sideFlip = (int)(Mathf.Abs(r.id) % 2);
                bool centre = r.w >= 7.5f;
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1];
                    float len = (b - a).magnitude;
                    if (len < 0.5f) { run += len; continue; }
                    Vector2 d = (b - a) / len, n = new Vector2(-d.y, d.x);
                    float ya = RoadY(a), yb = RoadY(b);
                    // dashed centre line: 3 m paint, 6 m gap, on the road surface (which runs straight from node to node)
                    if (centre)
                        while (nextDash < run + len)
                        {
                            float t0 = Mathf.Max(0f, nextDash - run), t1 = Mathf.Min(len, nextDash - run + 3f);
                            Vector2 m0 = a + d * t0, m1 = a + d * t1;
                            bool skip = false;
                            foreach (var j in junctions) if ((j - (m0 + m1) * 0.5f).sqrMagnitude < 9f * 9f) { skip = true; break; }
                            if (!skip && t1 - t0 > 0.5f && !Site.InRampOpening(new Vector3(m0.x, 0, m0.y)))
                            {
                                float y0 = Mathf.Lerp(ya, yb, t0 / len) + 0.1f, y1 = Mathf.Lerp(ya, yb, t1 / len) + 0.1f;
                                Vector2 h = n * 0.06f;
                                deco.Quad(white, V(m0 + h, y0), V(m1 + h, y1), V(m1 - h, y1), V(m0 - h, y0));
                                dashes++;
                            }
                            nextDash += 9f;
                        }
                    // lamps on the pavement, 0.6 m behind the kerb
                    while (nextLamp < run + len)
                    {
                        float t = nextLamp - run;
                        nextLamp += 30f;
                        float side = (sideFlip++ % 2 == 0) ? 1f : -1f;
                        Vector2 c = a + d * t + n * side * (r.w / 2 + 0.6f);
                        if (!LampFree(c, junctions, lamps)) continue;
                        float g = Ground(c.x, c.y);
                        Lamp(c, -n * side, g, pole, head);
                        lamps.Add(c);
                        lampCount++;
                        if (lampCount % 3 == 0)
                        {
                            // the orange bin hangs on the pole, on the pavement side
                            Vector2 bc = c + n * side * 0.28f;
                            Vector2 bu = d * 0.2f, bn = n * side * 0.15f;
                            solid.Box(bsr, V(bc - bu - bn, g + 0.55f) , V(bc + bu + bn, g + 1.15f));
                            deco.Box(Mats.Anthracite, V(bc - bu * 0.7f - bn * 0.6f, g + 1.15f), V(bc + bu * 0.7f + bn * 0.6f, g + 1.18f));
                            bins++;
                        }
                    }
                    run += len;
                }
            }
            Debug.Log($"[street] {lampCount} street lamps, {bins} BSR bins, {dashes} centre-line dashes");
        }

        bool LampFree(Vector2 c, List<Vector2> junctions, List<Vector2> lamps)
        {
            var w = new Vector3(c.x, 0, c.y);
            if (Site.InSlab(w) || Site.HouseAt(w, 1.5f) >= 0 || Site.InRampOpening(w)) return false;
            if (world.GroundAt(c.x, c.y) < world.Data.terrain.landY - 0.8f) return false;
            foreach (var j in junctions) if ((j - c).sqrMagnitude < 7f * 7f) return false;
            foreach (var s in stopsAt) if ((s - c).sqrMagnitude < 9f * 9f) return false;
            foreach (var l in lamps) if ((l - c).sqrMagnitude < 14f * 14f) return false;
            foreach (var t in WorldBuilder.Trees) if ((t.x - c.x) * (t.x - c.x) + (t.z - c.y) * (t.z - c.y) < 2f * 2f) return false;
            foreach (var sh in Shops.All)
            {
                Vector2 rel = c - sh.c;
                if (Mathf.Abs(Vector2.Dot(rel, sh.u)) < sh.width / 2 + 1f && Vector2.Dot(rel, sh.n) > -1f && Vector2.Dot(rel, sh.n) < 3f) return false;
            }
            return !InBuilding(c, 0.8f);
        }

        /// <summary>A Berlin street lamp: a slim anthracite-green mast, a short arm over the road and a flat LED head.</summary>
        void Lamp(Vector2 c, Vector2 toRoad, float g, Material pole, Material head)
        {
            float top = g + 6.6f;
            solid.Box(pole, V(c, g) - new Vector3(0.1f, 0, 0.1f), V(c, g + 0.5f) + new Vector3(0.1f, 0, 0.1f));         // foot
            solid.Box(pole, V(c, g + 0.5f) - new Vector3(0.06f, 0, 0.06f), V(c, top) + new Vector3(0.06f, 0, 0.06f));    // mast
            Vector2 tip = c + toRoad * 1.5f;
            deco.Wall(pole, c, tip, top - 0.04f, top + 0.08f, 0.06f);
            // the head: a flat box with a glowing underside
            Vector2 h0 = tip - toRoad * 0.15f, h1 = tip + toRoad * 0.5f;
            deco.Wall(head, h0, h1, top + 0.0f, top + 0.16f, 0.26f);
            Vector2 s2 = new Vector2(-toRoad.y, toRoad.x) * 0.11f;
            deco.Quad(Mats.LampOn, V(h0 - s2, top - 0.01f), V(h1 - s2, top - 0.01f), V(h1 + s2, top - 0.01f), V(h0 + s2, top - 0.01f));
        }

        public const float CarWidth = 1.95f, BusLane = 3.8f;
        /// <summary>Every parked car: kerb position and the street direction (for the capture check of the bus lane).</summary>
        public static readonly List<(Vector2 c, Vector2 d)> ParkedSpots = new List<(Vector2, Vector2)>();

        /// <summary>
        /// No second row: a car may not stand beside another one with less than a bus lane between them, and not inside
        /// the carriageway of another street (streets mapped as two parallel roads would otherwise park four rows).
        /// </summary>
        bool LaneClear(Vector2 c, Vector2 d, RoadData own, List<(Vector2 c, Vector2 d)> placed)
        {
            foreach (var (pc, pd) in placed)
            {
                var rel = pc - c;
                if (rel.sqrMagnitude > 9f * 9f) continue;
                float along = Mathf.Abs(Vector2.Dot(rel, d)), across = Mathf.Abs(Vector2.Dot(rel, new Vector2(-d.y, d.x)));
                if (along < 5.5f && across > 1.2f && across - CarWidth < BusLane) return false;   // side by side, not the next car along the kerb
            }
            foreach (var r in world.Data.roads)
            {
                if (r == own || r.area != 0 || r.bridge != 0 || !Drivable(r.hw)) continue;
                float inner = r.w / 2 - 1.3f;               // the kerb lane of that street is fine, its middle is not
                if (inner <= 0f) continue;
                for (int i = 0; i + 3 < r.p.Length; i += 2)
                {
                    Vector2 a = new Vector2(r.p[i], r.p[i + 1]), b = new Vector2(r.p[i + 2], r.p[i + 3]);
                    Vector2 ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(c - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    if ((c - (a + ab * t)).sqrMagnitude < inner * inner) return false;
                }
            }
            return true;
        }

        bool Free(Vector2 c, List<Vector2> junctions, List<Vector2> placed)
        {
            var w = new Vector3(c.x, 0, c.y);
            if (Site.InSlab(w) || Site.HouseAt(w, 3f) >= 0 || Site.InRampOpening(w)) return false;
            if (world.GroundAt(c.x, c.y) < world.Data.terrain.landY - 0.8f) return false;
            foreach (var j in junctions) if ((j - c).sqrMagnitude < 11f * 11f) return false;
            foreach (var s in stopsAt) if ((s - c).sqrMagnitude < 16f * 16f) return false;
            // no parking in front of a shop window or door: the frontage plus 3 m either side, out to 14 m from the facade
            foreach (var sh in Shops.All)
            {
                if (sh.kind == "nursing") continue;
                Vector2 rel = c - sh.c;
                float along = Vector2.Dot(rel, sh.u), outw = Vector2.Dot(rel, sh.n);
                if (Mathf.Abs(along) < sh.width / 2 + 3f && outw > -1f && outw < 14f) return false;
            }
            foreach (var p in placed) if ((p - c).sqrMagnitude < 4.6f * 4.6f) return false;
            foreach (var t in WorldBuilder.Trees) if ((t.x - c.x) * (t.x - c.x) + (t.z - c.y) * (t.z - c.y) < 1.6f * 1.6f) return false;
            return !InBuilding(c, 1.2f);
        }

        // two-sided quad, for the sloping panels of the car bodies
        void Q(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { mb.Quad(m, a, b, c, d); mb.Quad(m, d, c, b, a); }

        /// <summary>A parked car: body, glasshouse with sloped screens, wheels, lights and a Berlin number plate.</summary>
        void Car(Vector3 p, float yaw, Model model, Color paint, string make)
        {
            if (FirstCar == null && model == Model.Sedan) FirstCar = (p, yaw);
            float L, W, sill = 0.32f, belt, roof, hood, tail, rakeF, rakeR;
            switch (model)
            {
                case Model.Sedan: L = 4.9f; W = 1.86f; belt = 0.95f; roof = 1.46f; hood = 1.35f; tail = 1.05f; rakeF = 0.75f; rakeR = 0.6f; break;
                case Model.Estate: L = 4.85f; W = 1.85f; belt = 0.95f; roof = 1.48f; hood = 1.3f; tail = 0.15f; rakeF = 0.75f; rakeR = 0.15f; break;
                case Model.Suv: L = 4.9f; W = 1.98f; belt = 1.12f; roof = 1.72f; hood = 1.2f; tail = 0.25f; rakeF = 0.6f; rakeR = 0.25f; break;
                case Model.Coupe: L = 4.55f; W = 1.85f; belt = 0.82f; roof = 1.3f; hood = 1.3f; tail = 0.55f; rakeF = 0.8f; rakeR = 1.25f; break;
                case Model.Taycan: L = 4.96f; W = 1.97f; belt = 0.85f; roof = 1.38f; hood = 1.3f; tail = 0.7f; rakeF = 0.85f; rakeR = 1.0f; break;
                case Model.Van: L = 5.0f; W = 1.92f; belt = 1.1f; roof = 1.95f; hood = 0.75f; tail = 0.05f; rakeF = 0.45f; rakeR = 0.05f; break;
                case Model.Small: L = make == "smart fortwo" ? 2.7f : 3.7f; W = 1.68f; belt = 0.95f; roof = 1.5f; hood = 0.7f; tail = 0.15f; rakeF = 0.5f; rakeR = 0.15f; break;
                default: L = 4.28f; W = 1.79f; belt = 0.95f; roof = 1.47f; hood = 1.05f; tail = 0.2f; rakeF = 0.7f; rakeR = 0.35f; break;
            }
            float gloss = paint.r + paint.g + paint.b < 0.4f ? 0.85f : 0.75f;
            var body = Mats.Metallic(paint, gloss, 0.35f);
            var savedS = solid.Transform; var savedD = deco.Transform;
            var m = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            solid.Transform = savedS * m; deco.Transform = savedD * m;
            float hl = L / 2, hw = W / 2;
            // lower body
            solid.Box(body, new Vector3(-hw, sill, -hl), new Vector3(hw, belt, hl));
            // glasshouse: from the base of the windscreen back to the top of the rear screen
            float zf = hl - hood, zr = -hl + tail;
            float zfT = zf - rakeF, zrT = zr + rakeR, inset = 0.12f;
            Vector3 fl = new Vector3(-hw + 0.04f, belt, zf), fr = new Vector3(hw - 0.04f, belt, zf);
            Vector3 rl = new Vector3(-hw + 0.04f, belt, zr), rr = new Vector3(hw - 0.04f, belt, zr);
            Vector3 tfl = new Vector3(-hw + inset, roof, zfT), tfr = new Vector3(hw - inset, roof, zfT);
            Vector3 trl = new Vector3(-hw + inset, roof, zrT), trr = new Vector3(hw - inset, roof, zrT);
            var glass = Mats.Colored(new Color(0.12f, 0.15f, 0.18f), 0.95f);
            Q(solid, glass, fl, tfl, tfr, fr);           // windscreen
            Q(solid, glass, rr, trr, trl, rl);           // rear screen
            Q(solid, glass, rl, trl, tfl, fl);           // left side windows
            Q(solid, glass, fr, tfr, trr, rr);           // right side windows
            Q(solid, body, tfl, trl, trr, tfr);          // roof
            // pillars between the windows, in body colour
            float bz = (zf + zr) * 0.5f, bzT = (zfT + zrT) * 0.5f;
            foreach (var sx in new[] { -1f, 1f })
                Q(deco, body, new Vector3(sx * (hw - 0.03f), belt, bz - 0.06f), new Vector3(sx * (hw - inset + 0.01f), roof, bzT - 0.06f),
                              new Vector3(sx * (hw - inset + 0.01f), roof, bzT + 0.06f), new Vector3(sx * (hw - 0.03f), belt, bz + 0.06f));
            // wheels with silver rims
            float wr = model == Model.Suv || model == Model.Van ? 0.38f : 0.34f;
            float axle = Mathf.Min(1.45f, hl - 0.75f);
            var tyre = Mats.Black;
            var rim = Mats.Metallic(new Color(0.7f, 0.71f, 0.72f), 0.8f, 0.9f);
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -axle, axle })
                {
                    deco.Wheel(tyre, rim, sx, sx * (hw - 0.13f), sx * (hw + 0.11f), wr, sz, wr);
                }
            // lights: LED strips in front, red at the back (911 and Taycan: one red bar across)
            var lampF = Mats.Colored(new Color(0.9f, 0.92f, 0.95f), 0.9f);
            var lampR = Mats.Metallic(new Color(0.6f, 0.04f, 0.04f), 0.9f, 0f);
            deco.Box(lampF, new Vector3(-hw + 0.1f, belt - 0.22f, hl), new Vector3(-hw + 0.48f, belt - 0.1f, hl + 0.02f));
            deco.Box(lampF, new Vector3(hw - 0.48f, belt - 0.22f, hl), new Vector3(hw - 0.1f, belt - 0.1f, hl + 0.02f));
            if (model == Model.Coupe || model == Model.Taycan) deco.Box(lampR, new Vector3(-hw + 0.08f, belt - 0.16f, -hl - 0.02f), new Vector3(hw - 0.08f, belt - 0.08f, -hl));
            else
            {
                deco.Box(lampR, new Vector3(-hw + 0.08f, belt - 0.26f, -hl - 0.02f), new Vector3(-hw + 0.42f, belt - 0.08f, -hl));
                deco.Box(lampR, new Vector3(hw - 0.42f, belt - 0.26f, -hl - 0.02f), new Vector3(hw - 0.08f, belt - 0.08f, -hl));
            }
            // grille: Mercedes/BMW/Audi/VW all get a dark one, the kidney grille of a BMW is split
            var grille = Mats.Colored(new Color(0.08f, 0.08f, 0.09f), 0.6f);
            if (make.StartsWith("BMW"))
            {
                deco.Box(grille, new Vector3(-0.32f, belt - 0.3f, hl), new Vector3(-0.04f, belt - 0.05f, hl + 0.025f));
                deco.Box(grille, new Vector3(0.04f, belt - 0.3f, hl), new Vector3(0.32f, belt - 0.05f, hl + 0.025f));
            }
            else if (!make.StartsWith("Porsche") || model == Model.Suv)
                deco.Box(grille, new Vector3(-0.45f, belt - 0.32f, hl), new Vector3(0.45f, belt - 0.1f, hl + 0.02f));
            // number plates: white with the blue EU strip
            var plate = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.3f);
            var eu = Mats.Colored(new Color(0.0f, 0.2f, 0.6f), 0.3f);
            foreach (var sz in new[] { 1f, -1f })
            {
                float z = sz * (hl + 0.03f);
                deco.Box(plate, new Vector3(-0.26f, sill + 0.08f, z - 0.01f), new Vector3(0.26f, sill + 0.19f, z + 0.01f));
                deco.Box(eu, new Vector3(-0.26f, sill + 0.08f, z - 0.012f), new Vector3(-0.22f, sill + 0.19f, z + 0.012f));
            }
            // mirrors
            foreach (var sx in new[] { -1f, 1f })
                deco.Box(body, new Vector3(sx * hw - 0.09f + sx * 0.09f, belt + 0.03f, zf - 0.25f), new Vector3(sx * hw + 0.09f + sx * 0.09f, belt + 0.15f, zf - 0.1f));
            solid.Transform = savedS; deco.Transform = savedD;
        }

        // ------------------------------------------------------------------ Ringbahn viaduct
        void Viaduct()
        {
            var d = world.Data;
            if (d.rails == null) return;
            float H = DeckY(d);
            var vSolid = new MeshBuilder();
            var vDeco = new MeshBuilder();
            var concrete = Mats.Colored(new Color(0.58f, 0.56f, 0.53f), 0.08f);
            var brick = Mats.Colored(new Color(0.55f, 0.27f, 0.2f), 0.08f);
            var ballast = Mats.Colored(new Color(0.36f, 0.33f, 0.3f), 0.05f);
            var steel = Mats.Metallic(new Color(0.24f, 0.33f, 0.4f), 0.4f, 0.5f);
            var rail = Mats.Metallic(new Color(0.45f, 0.42f, 0.4f), 0.7f, 0.9f);
            var girder = Mats.Metallic(new Color(0.36f, 0.40f, 0.38f), 0.3f, 0.4f);
            var banner = Mats.Colored(new Color(0.78f, 0.09f, 0.1f), 0.2f);
            float landY = d.terrain.landY;
            int columns = 0;
            foreach (var r in d.rails)
            {
                var q = r.p;
                for (int i = 0; i + 3 < q.Length; i += 2)
                {
                    Vector2 a = new Vector2(q[i], q[i + 1]), b = new Vector2(q[i + 2], q[i + 3]);
                    float len = (b - a).magnitude;
                    if (len < 0.1f) continue;
                    Vector2 dir = (b - a) / len, n = new Vector2(-dir.y, dir.x);
                    // extend a little so the joints of the polyline close
                    Vector2 a2 = a - dir * 0.3f, b2 = b + dir * 0.3f;
                    vSolid.Wall(concrete, a2, b2, H - 1.1f, H - 0.25f, 4.8f);
                    vDeco.Wall(ballast, a2, b2, H - 0.25f, H, 3.6f);
                    vDeco.Wall(rail, a2 + n * 0.72f, b2 + n * 0.72f, H, H + 0.16f, 0.08f);
                    vDeco.Wall(rail, a2 - n * 0.72f, b2 - n * 0.72f, H, H + 0.16f, 0.08f);
                    vSolid.Wall(concrete, a2 + n * 2.3f, b2 + n * 2.3f, H - 0.25f, H + 0.9f, 0.18f);
                    vSolid.Wall(concrete, a2 - n * 2.3f, b2 - n * 2.3f, H - 0.25f, H + 0.9f, 0.18f);
                    // along the segment: brick-clad piers on land, steel trusses over the water, and over a street a
                    // low steel plate-girder span between two concrete abutments (Street View: the bridge over
                    // Alt-Stralau before Renate, ≈4.5 m clear, grey-green girders with a red advertising banner)
                    bool prevRoad = false;
                    for (float s = 0; s < len; s += 2f)
                    {
                        Vector2 c = a + dir * s;
                        float g = world.GroundAt(c.x, c.y);
                        bool water = g < landY - 1.0f;
                        string roadName = water ? null : RoadUnder(c, 1.5f);
                        bool road = roadName != null;
                        if (road)
                        {
                            foreach (var side in new[] { 1f, -1f })
                                vSolid.Wall(girder, c + n * (2.55f * side) - dir * 0.05f, c + n * (2.55f * side) + dir * 2.05f, H - 1.75f, H + 0.75f, 0.14f);
                            vDeco.Wall(girder, c - dir * 0.05f, c + dir * 2.05f, H - 1.6f, H - 1.1f, 4.9f);   // cross girders under the deck
                        }
                        if (road != prevRoad && s > 0)
                        {
                            // concrete abutment / pier at the kerb, across the whole width of the deck
                            Vector2 pc = c - dir * 1.0f;
                            vSolid.Wall(concrete, pc + n * 2.7f, pc - n * 2.7f, g - 0.5f, H - 1.1f, 1.4f);
                            vSolid.Wall(concrete, pc + n * 2.9f, pc - n * 2.9f, H - 1.75f, H - 1.1f, 1.8f);   // bearing shelf
                            columns++;
                            if (road && roadName == "Alt-Stralau")
                            {
                                Vector2 mid = c + dir * 4f;
                                foreach (var side in new[] { 1f, -1f })
                                {
                                    Vector2 e = mid + n * (2.65f * side);
                                    vDeco.Wall(banner, e - dir * 3.4f, e + dir * 3.4f, H - 1.6f, H + 0.55f, 0.04f);
                                }
                            }
                        }
                        prevRoad = road;
                        if (water)
                        {
                            if (Mathf.Repeat(s, 4f) < 1.99f)
                                foreach (var side in new[] { 1f, -1f })
                                {
                                    Vector2 e = c + n * (2.45f * side);
                                    vDeco.Box(steel, V(e, H + 0.9f) - new Vector3(0.09f, 0, 0.09f), V(e, H + 3.2f) + new Vector3(0.09f, 0, 0.09f));
                                    vDeco.Wall(steel, e, e + dir * 2f, H + 3.1f, H + 3.4f, 0.22f);
                                    // diagonal
                                    Vector3 p0 = V(e, H + 0.9f), p1 = V(e + dir * 2f, H + 3.2f), w = new Vector3(n.x, 0, n.y) * 0.08f;
                                    Q(vDeco, steel, p0 - w, p1 - w, p1 + w, p0 + w);
                                }
                            if (Mathf.Repeat(s, 32f) < 1.99f) { Pier(vSolid, concrete, c, dir, n, g, H - 1.1f, 3.6f); columns++; }
                        }
                        else if (Mathf.Repeat(s, 30f) < 1.99f && !OnRoad(c, 3f) && !InBuilding(c, 0.5f))
                        {
                            // a pair of slim brick columns under each track
                            foreach (var side in new[] { -1.4f, 1.4f })
                            {
                                Vector2 cc = c + n * side;
                                vSolid.Box(brick, V(cc, g - 0.5f) - new Vector3(0.4f, 0, 0.4f), V(cc, H - 1.1f) + new Vector3(0.4f, 0, 0.4f));
                            }
                            columns++;
                        }
                    }
                }
            }
            vSolid.Build("Ringbahn viaduct", parent, true);
            vDeco.Build("Ringbahn viaduct (rails)", parent, false);
            Debug.Log($"[street] Ringbahn viaduct: {d.rails.Length} tracks, {columns} piers");
        }

        void Pier(MeshBuilder mb, Material m, Vector2 c, Vector2 dir, Vector2 n, float g, float top, float w)
        {
            Vector2 a = c + n * 2.2f, b = c - n * 2.2f;
            mb.Wall(m, a, b, g - 0.5f, top, w);
        }

        /// <summary>Name of a street (not a footway) under p, or null.</summary>
        string RoadUnder(Vector2 p, float margin)
        {
            foreach (var r in world.Data.roads)
            {
                if (r.area != 0 || r.bridge != 0) continue;
                if (r.hw == "footway" || r.hw == "path" || r.hw == "cycleway" || r.hw == "steps" || r.hw == "track") continue;
                var q = r.p;
                float half = r.w / 2 + margin;
                for (int i = 0; i + 3 < q.Length; i += 2)
                {
                    float ax = q[i], az = q[i + 1], bx = q[i + 2], bz = q[i + 3];
                    if (p.x < Mathf.Min(ax, bx) - half || p.x > Mathf.Max(ax, bx) + half || p.y < Mathf.Min(az, bz) - half || p.y > Mathf.Max(az, bz) + half) continue;
                    Vector2 a = new Vector2(ax, az), ab = new Vector2(bx - ax, bz - az);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    if ((p - (a + ab * t)).sqrMagnitude < half * half) return string.IsNullOrEmpty(r.name) ? "street" : r.name;
                }
            }
            return null;
        }

        bool OnRoad(Vector2 p, float margin)
        {
            foreach (var r in world.Data.roads)
            {
                if (r.area != 0 || r.bridge != 0) continue;
                var q = r.p;
                float half = r.w / 2 + margin;
                for (int i = 0; i + 3 < q.Length; i += 2)
                {
                    float ax = q[i], az = q[i + 1], bx = q[i + 2], bz = q[i + 3];
                    if (p.x < Mathf.Min(ax, bx) - half || p.x > Mathf.Max(ax, bx) + half || p.y < Mathf.Min(az, bz) - half || p.y > Mathf.Max(az, bz) + half) continue;
                    Vector2 a = new Vector2(ax, az), ab = new Vector2(bx - ax, bz - az);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    if ((p - (a + ab * t)).sqrMagnitude < half * half) return true;
                }
            }
            return false;
        }
    }
}
