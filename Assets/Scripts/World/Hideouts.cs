using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Five secret places on the peninsula, each with somebody who has the gear to get off it (the people, the puzzles
    /// and the escapes are in Gameplay/HideoutCast.cs). They use buildings and a jetty that are already there: nothing
    /// new stands in the streets, only a fire ladder, a few things on a roof and one opened garage door.
    ///
    ///   radio   the flat roof of Alt-Stralau 37-39: a radio amateur's portable station and his guyed antenna mast.
    ///           The storm tore the coax off the mast; fix it, find the emergency relay's memory slot, and the police
    ///           helicopter lands on the Sportplatz next door.
    ///   glider  the roof of Alt-Stralau 52-53, the 11-storey tower: a fire ladder up the Spree side, a paraglider
    ///           pilot on the roof, her passenger harness in her van in the street. Tandem flight to Treptower Park.
    ///   zip     the roof of Alt-Stralau 25: an industrial climber has rigged a steel rope from a small gantry on the
    ///           penthouse roof to a ground anchor on the Treptow bank. The trolleys are in his locked tool chest.
    ///   amphi   the garage block in the walled yard on Tunnelstraße: its door facing the water stands open, and in it
    ///           a 1963 amphibious car with an empty tank. She rolls out and down the bank into the Rummelsburger See.
    ///   rescue  the jetty at Kap Stralau: a lifeguard with a twisted ankle, a flare from the jetty's end brings the
    ///           fire brigade boat alongside.
    /// None is on the map.
    /// </summary>
    public static class Hideouts
    {
        public class Place
        {
            public string Key, Name;
            public Vector3 O; public float Yaw;
            public Transform Root;
            public readonly Dictionary<string, GameObject> Props = new Dictionary<string, GameObject>();
            public readonly Dictionary<string, GameObject> Parts = new Dictionary<string, GameObject>();
            public readonly Dictionary<string, (Vector3 pos, float yaw)> Spots = new Dictionary<string, (Vector3, float)>();
            public Quaternion R => Quaternion.Euler(0, Yaw, 0);
            public Vector3 W(float x, float y, float z) => O + R * new Vector3(x, y, z);
            public Vector3 W(Vector3 l) => O + R * l;
            public Vector3 L(Vector3 w) => Quaternion.Inverse(R) * (w - O);
            public void Spot(string k, float x, float y, float z, float localYaw) => Spots[k] = (W(x, y, z), Yaw + localYaw);
        }

        public static Place Radio, Glider, Zip, Amphi, Rescue;
        public static readonly List<Place> All = new List<Place>();
        public static Place Find(string key) => All.Find(p => p.Key == key);

        // glider: where the tandem lands; zip: the rope's ends; rescue: the fire boat's berth and where it comes from
        public static Vector3 GliderLaunch, GliderLanding, ZipStart, ZipEnd, BoatBerth, BoatFrom, Gauge, CarWater, HeliPad, FlareFrom;
        public static float ZipSag, BoatYaw;
        public const float ZipHang = 2.1f;               // the rope above the rider's root
        public static readonly List<Vector3> CarPath = new List<Vector3>();   // out of the garage, down the bank, into the water
        public static List<Vector2> GaragePoly;
        public static float GarageFloor;
        public static Transform Car;                     // the amphibious car's root (made a Boat by HideoutCast)
        public static GameObject CarHull;
        public static Transform CarSeat;

        static WorldBuilder world;
        static float landY;
        static readonly List<(Vector2 a, Vector2 b, float hw, string kind)> roads = new List<(Vector2, Vector2, float, string)>();

        public const long TowerId = 141639579;           // Alt-Stralau 52-53, 11 storeys
        public const long RadioId = 141612813;           // Alt-Stralau 37-39, 5 storeys, flat roof
        public const long ZipId = 32641621;              // Alt-Stralau 25, 5 storeys and a penthouse
        public const long GarageId = 141641971;          // the garage block in the yard on Tunnelstraße
        public const long JettyId = 32622716;            // the jetty on the east side of Kap Stralau

        static float G(Vector2 p) => world.GroundAt(p.x, p.y);
        static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
        static Vector3 V3(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        static bool Wet(Vector2 p, float depth = 2f) => G(p) < landY - depth;

        public static void Build(WorldBuilder w, Transform parent)
        {
            world = w; landY = w.Data.terrain.landY;
            All.Clear(); Radio = Glider = Zip = Amphi = Rescue = null; Car = null; CarHull = null;
            CarPath.Clear();
            roads.Clear();
            foreach (var r in w.Data.roads)
            {
                if (r.bridge == 1 || r.p == null) continue;
                for (int i = 0; i + 3 < r.p.Length; i += 2)
                    roads.Add((new Vector2(r.p[i], r.p[i + 1]), new Vector2(r.p[i + 2], r.p[i + 3]), Mathf.Max(1f, r.w * 0.5f), r.hw));
            }
            var root = new GameObject("Hideouts (secret)").transform;
            root.SetParent(parent, false);
            Physics.SyncTransforms();
            Try("radio", () => Radio = BuildRadio(root));
            Try("glider", () => Glider = BuildGlider(root));
            Try("zip", () => Zip = BuildZip(root));
            Try("amphi", () => Amphi = BuildAmphi(root));
            Try("rescue", () => Rescue = BuildRescue(root));
            foreach (var p in All) Debug.Log($"[hideouts] {p.Key} at {p.O.x:0.0},{p.O.z:0.0} (y {p.O.y:0.00}, yaw {p.Yaw:0})");
        }

        static void Try(string key, System.Func<Place> f)
        {
            try
            {
                var p = f();
                if (p != null) { All.Add(p); Physics.SyncTransforms(); }
                else Debug.LogWarning($"[hideouts] {key}: no place found");
            }
            catch (System.Exception e) { Debug.LogError($"[hideouts] {key} failed: {e}"); }
        }

        // ================================================================== finding things
        static bool Carriageway(string k) => k == "residential" || k == "tertiary" || k == "secondary" || k == "living_street" || k == "unclassified" || k == "service";

        /// <summary>The direction from p to the nearest deep water (and how far).</summary>
        static Vector2 ToWater(Vector2 p, out float dist, float depth = 2f)
        {
            Vector2 best = Vector2.up; dist = 999f;
            for (int k = 0; k < 72; k++)
            {
                float a = k * 5f * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                for (float s = 1f; s < Mathf.Min(dist, 220f); s += 1f)
                    if (Wet(p + d * s, depth)) { if (s < dist) { dist = s; best = d; } break; }
            }
            return best;
        }

        static float YawOf(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        static BuildingData FindBuilding(WorldData data, long id)
        {
            foreach (var b in data.buildings) if (b.id == id) return b;
            return null;
        }

        /// <summary>A building's outline without the closing point, counter-clockwise.</summary>
        static List<Vector2> Outline(BuildingData bd)
        {
            var poly = WorldBuilder.Poly(bd.p);
            if (poly.Count > 2 && (poly[0] - poly[poly.Count - 1]).sqrMagnitude < 1e-4f) poly.RemoveAt(poly.Count - 1);
            if (Triangulator.SignedArea(poly) < 0) poly.Reverse();
            return poly;
        }

        static Vector2 Centroid(List<Vector2> poly)
        {
            Vector2 c = Vector2.zero;
            foreach (var q in poly) c += q;
            return c / poly.Count;
        }

        /// <summary>The top of whatever solid is under (x, z), from high above.</summary>
        static float TopAt(Vector2 q) =>
            Physics.Raycast(V3(q, 220f), Vector3.down, out var h, 400f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : float.NegativeInfinity;

        static Place NewPlace(Transform parent, string key, string name, Vector3 o, float yaw)
        {
            var p = new Place { Key = key, Name = name, O = o, Yaw = yaw };
            var go = new GameObject("Hideout " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = o;
            go.transform.rotation = p.R;
            p.Root = go.transform;
            return p;
        }

        static Transform Sub(Place p, string name, Vector3 pos, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(p.Root, true);
            t.position = pos;
            t.rotation = Quaternion.Euler(0, yaw, 0);
            return t;
        }

        /// <summary>An invisible trigger box (local centre and size) to hang an Interactable on.</summary>
        static GameObject Prop(Place p, string name, Vector3 c, Vector3 size, Transform under = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(under != null ? under : p.Root, false);
            go.transform.localPosition = c;
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
            p.Props[name] = go;
            return go;
        }

        static Light Lamp(Transform parent, Vector3 local, Color c, float range, float intensity)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = local;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        static Light Beacon(Transform parent, Vector3 local, Color c, float range, float period, float offset, float intensity = 5f)
        {
            var l = Lamp(parent, local, c, range, intensity);
            var b = l.gameObject.AddComponent<Gameplay.Blinker>();
            b.Period = period; b.Offset = offset; b.Intensity = intensity;
            return l;
        }

        // ------------------------------------------------------------------ mesh helpers
        /// <summary>A square beam of thickness t from a to b.</summary>
        public static void Beam(MeshBuilder mb, Material m, Vector3 a, Vector3 b, float t)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            var saved = mb.Transform;
            Vector3 up = Mathf.Abs(Vector3.Dot(d / len, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            mb.Transform = saved * Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(d, up), Vector3.one);
            mb.Box(m, new Vector3(-t / 2, -t / 2, -len / 2), new Vector3(t / 2, t / 2, len / 2));
            mb.Transform = saved;
        }

        /// <summary>A round tube from a to b (radius r, n sides).</summary>
        public static void Tube(MeshBuilder mb, Material m, Vector3 a, Vector3 b, float r, int n = 8)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            var saved = mb.Transform;
            mb.Transform = saved * Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.right, d / len), Vector3.one);
            mb.CylinderX(m, 0f, len, 0f, 0f, r, n);
            mb.Transform = saved;
        }

        /// <summary>A tube along a polyline.</summary>
        static void TubeLine(MeshBuilder mb, Material m, float r, params Vector3[] pts)
        {
            for (int i = 0; i + 1 < pts.Length; i++) Tube(mb, m, pts[i], pts[i + 1], r);
        }

        static void Quad2(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            mb.Quad(m, a, b, c, d, 0.5f);
            mb.Quad(m, a, d, c, b, 0.5f);
        }

        static void Tri2(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c)
        {
            mb.Triangle(m, a, b, c, new Vector2(a.z, a.y) * 0.5f, new Vector2(b.z, b.y) * 0.5f, new Vector2(c.z, c.y) * 0.5f);
            mb.Triangle(m, a, c, b, new Vector2(a.z, a.y) * 0.5f, new Vector2(c.z, c.y) * 0.5f, new Vector2(b.z, b.y) * 0.5f);
        }

        /// <summary>A quad turned so it faces the given outward direction.</summary>
        static void Face(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) mb.Quad(m, a, d, c, b, 0.5f);
            else mb.Quad(m, a, b, c, d, 0.5f);
        }

        static void FaceTri(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) (b, c) = (c, b);
            mb.Triangle(m, a, b, c, new Vector2(a.x + a.z, a.y) * 0.5f, new Vector2(b.x + b.z, b.y) * 0.5f, new Vector2(c.x + c.z, c.y) * 0.5f);
        }

        /// <summary>A flat plate (polygon in a plane, given as 3D points in order) with thickness along n, both faces and the rim.</summary>
        static void Plate(MeshBuilder mb, Material m, Vector3[] pts, Vector3 n, float t)
        {
            Vector3 h = n.normalized * (t * 0.5f);
            Vector3 c = Vector3.zero;
            foreach (var q in pts) c += q;
            c /= pts.Length;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 a = pts[i], b = pts[(i + 1) % pts.Length];
                FaceTri(mb, m, c + h, a + h, b + h, n);
                FaceTri(mb, m, c - h, a - h, b - h, -n);
                Vector3 mid = (a + b) * 0.5f;
                Face(mb, m, a - h, a + h, b + h, b - h, mid - c);
            }
        }

        /// <summary>A superellipse ring in the x/y plane at z: angle 0 at the top, n points.</summary>
        static Vector3[] Ring(float z, float yc, float w, float h, int n, float pw = 0.8f, float xc = 0f)
        {
            var r = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2f / n, s = Mathf.Sin(a), c = Mathf.Cos(a);
                r[k] = new Vector3(xc + w * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), pw), yc + h * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), pw), z);
            }
            return r;
        }

        /// <summary>Skin between rings (same point count); mat(segment, point) picks each panel's material.</summary>
        static void Loft(MeshBuilder mb, List<Vector3[]> rings, System.Func<int, int, Material> mat, Material capStart, Material capEnd)
        {
            int n = rings[0].Length;
            Vector3 Centre(Vector3[] r) { Vector3 c = Vector3.zero; foreach (var q in r) c += q; return c / r.Length; }
            for (int i = 0; i + 1 < rings.Count; i++)
            {
                Vector3 axis = (Centre(rings[i]) + Centre(rings[i + 1])) * 0.5f;
                for (int k = 0; k < n; k++)
                {
                    int k1 = (k + 1) % n;
                    Vector3 a = rings[i][k], b = rings[i + 1][k], c = rings[i + 1][k1], d = rings[i][k1];
                    Vector3 mid = (a + b + c + d) * 0.25f;
                    Face(mb, mat(i, k), a, b, c, d, mid - axis);
                }
            }
            void Cap(Vector3[] r, Vector3 outward, Material m)
            {
                if (m == null) return;
                Vector3 c = Centre(r);
                for (int k = 0; k < n; k++) FaceTri(mb, m, c, r[k], r[(k + 1) % n], outward);
            }
            Cap(rings[0], Centre(rings[0]) - Centre(rings[1]), capStart);
            Cap(rings[rings.Count - 1], Centre(rings[rings.Count - 1]) - Centre(rings[rings.Count - 2]), capEnd);
        }

        /// <summary>A rope or cable from a to b sagging by sag at its middle, as a chain of thin beams.</summary>
        public static void Cable(MeshBuilder mb, Material m, Vector3 a, Vector3 b, float sag, float t, int n = 24)
        {
            Vector3 prev = a;
            for (int i = 1; i <= n; i++)
            {
                float u = i / (float)n;
                Vector3 q = Vector3.Lerp(a, b, u) + Vector3.down * (sag * 4f * u * (1f - u));
                Beam(mb, m, prev, q, t);
                prev = q;
            }
        }

        /// <summary>A vertical ladder at local x0 (rails ±0.22 across x), standing off the wall at z, from y0 to y1.</summary>
        static void Ladder(MeshBuilder mb, Material m, float x0, float z, float y0, float y1)
        {
            mb.Box(m, new Vector3(x0 - 0.25f, y0, z - 0.03f), new Vector3(x0 - 0.2f, y1, z + 0.03f));
            mb.Box(m, new Vector3(x0 + 0.2f, y0, z - 0.03f), new Vector3(x0 + 0.25f, y1, z + 0.03f));
            for (float y = y0 + 0.3f; y < y1 - 0.05f; y += 0.3f)
                mb.Box(m, new Vector3(x0 - 0.2f, y - 0.015f, z - 0.015f), new Vector3(x0 + 0.2f, y + 0.015f, z + 0.015f));
        }

        static void Railing(MeshBuilder mb, Material m, Vector3 a, Vector3 b, float h = 1.05f)
        {
            Beam(mb, m, a + Vector3.up * h, b + Vector3.up * h, 0.05f);
            Beam(mb, m, a + Vector3.up * h * 0.5f, b + Vector3.up * h * 0.5f, 0.035f);
            float len = (b - a).magnitude;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 1.2f));
            for (int i = 0; i <= n; i++) Beam(mb, m, Vector3.Lerp(a, b, i / (float)n), Vector3.Lerp(a, b, i / (float)n) + Vector3.up * h, 0.045f);
        }

        /// <summary>A fixed steel ladder up a wall (the wall at z + 0.35): rungs, a safety cage, wall brackets, the goose-neck
        /// over the parapet at top and down onto the roof at roofY.</summary>
        static void FireLadder(MeshBuilder mb, MeshBuilder deco, Material m, float z, float y0, float top, float roofY, float over = 0.85f)
        {
            Ladder(mb, m, 0f, z, y0, top);
            if (top - y0 > 4f)
            {
                for (float y = y0 + 2.6f; y < top - 0.2f; y += 1.25f)
                {
                    Beam(deco, m, new Vector3(-0.42f, y, z), new Vector3(-0.42f, y, z - 0.65f), 0.035f);
                    Beam(deco, m, new Vector3(0.42f, y, z), new Vector3(0.42f, y, z - 0.65f), 0.035f);
                    Beam(deco, m, new Vector3(-0.42f, y, z - 0.65f), new Vector3(0.42f, y, z - 0.65f), 0.035f);
                }
                foreach (float cx in new[] { -0.42f, 0f, 0.42f }) Beam(deco, m, new Vector3(cx, y0 + 2.6f, z - 0.65f), new Vector3(cx, top - 0.3f, z - 0.65f), 0.03f);
            }
            for (float y = y0 + 1.5f; y < top; y += 3f) foreach (float sx in new[] { -0.22f, 0.22f }) Beam(deco, m, new Vector3(sx, y, z), new Vector3(sx, y, z + 0.37f), 0.05f);
            foreach (float sx in new[] { -0.22f, 0.22f })
            {
                Beam(mb, m, new Vector3(sx, top, z), new Vector3(sx, top, z + over), 0.05f);
                Beam(mb, m, new Vector3(sx, top, z + over), new Vector3(sx, roofY, z + over), 0.05f);
            }
        }

        /// <summary>
        /// A fire ladder up the wall of an existing building, on its longest-enough edge facing prefer. Returns a place
        /// with its origin at the ladder's foot, local +z into the building and x along the wall; ry is the roof height
        /// above the foot. With upper, a short second ladder climbs onto a penthouse (if there is one) and ry is its roof.
        /// </summary>
        static Place RoofPlace(Transform parent, long id, Vector2 prefer, string key, string name, string label, bool upper, out float ry, out List<Vector2> poly)
        {
            ry = 0f; poly = null;
            var bd = FindBuilding(world.Data, id);
            if (bd == null) return null;
            poly = Outline(bd);
            int best = -1; float score = -9f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count], d = b - a;
                if (d.magnitude < 8f) continue;
                d.Normalize();
                Vector2 o = new Vector2(d.y, -d.x);                          // outward, for a counter-clockwise outline
                float s = Vector2.Dot(o, prefer.normalized);
                if (s > score) { score = s; best = i; }
            }
            if (best < 0) return null;
            Vector2 A = poly[best], B = poly[(best + 1) % poly.Count], D = (B - A).normalized;
            Vector2 O2 = new Vector2(D.y, -D.x);
            float len = (B - A).magnitude;
            Vector2 foot = A + D * Mathf.Min(len * 0.3f, 6f) + O2 * 0.4f;
            float g = G(foot);
            float roofY = g + bd.h, parapet;
            float t1 = TopAt(foot - O2 * 3.5f);
            if (t1 > g + 8f) roofY = t1;
            parapet = roofY;
            float t2 = TopAt(foot - O2 * 0.55f);
            if (t2 > roofY - 0.5f && t2 < roofY + 2f) parapet = Mathf.Max(roofY, t2);
            var p = NewPlace(parent, key, name, V3(foot, g), YawOf(-O2));   // local +z into the building, x along the wall
            ry = roofY - g;
            float top = parapet - g + 1.1f;

            var mb = new MeshBuilder();
            var deco = new MeshBuilder();
            var red = Mats.Metallic(new Color(0.55f, 0.12f, 0.1f), 0.35f, 0.5f);
            FireLadder(mb, deco, red, 0.05f, 0f, top, ry);
            Gameplay.Boat.AddLabel(p.Root, label, new Vector3(0f, 2.3f, -0.66f), Quaternion.identity, 0.035f, new Color(0.95f, 0.95f, 0.9f));
            float topZ = 1.1f, standZ = 1.8f;
            if (upper)
            {
                // a penthouse: find its wall straight ahead and put a short ladder up it
                for (float z = 1.2f; z < 9f; z += 0.2f)
                {
                    float y = TopAt(XZ(p.W(0f, 0f, z)));
                    if (y > roofY + 1.5f && y < roofY + 5f)
                    {
                        float uy = y - g, wz = z - 0.1f;
                        FireLadder(mb, deco, red, wz - 0.35f, ry, uy + 1.0f, uy, 0.8f);
                        ry = uy; topZ = wz + 0.75f; standZ = wz + 1.5f;
                        Debug.Log($"[hideouts] {key}: penthouse roof {uy:0.0} m up, its wall {wz:0.0} m in");
                        break;
                    }
                }
            }
            mb.Build("Fire ladder", p.Root, true);
            deco.Build("Fire ladder details", p.Root, false);
            Prop(p, "LadderBottom", new Vector3(0f, 1.2f, -0.35f), new Vector3(1.0f, 2.4f, 0.8f));
            Prop(p, "LadderTop", new Vector3(0f, ry + 0.8f, topZ), new Vector3(1.0f, 1.6f, 0.8f));
            p.Spot("foot", 0f, 0.05f, -1.4f, 0f);
            p.Spot("roof", 0.6f, ry + 0.05f, standZ, 0f);
            return p;
        }

        /// <summary>The roof height at a place's local (x, z), or NaN if that is not this roof.</summary>
        static float RoofHere(Place p, List<Vector2> poly, float x, float z, float ry)
        {
            var w = p.W(x, 0f, z);
            if (!Triangulator.PointInPolygon(XZ(w), poly)) return float.NaN;
            float y = TopAt(XZ(w)) - p.O.y;
            return Mathf.Abs(y - ry) < 0.45f ? y : float.NaN;
        }

        // ================================================================== 1. the radio station on the roof of Alt-Stralau 37-39
        static Place BuildRadio(Transform parent)
        {
            var bd = FindBuilding(world.Data, RadioId);
            if (bd == null) return null;
            Vector2 sport = Sportplatz.Built ? Sportplatz.Centre : new Vector2(401f, -38f);
            var c = Centroid(Outline(bd));
            var p = RoofPlace(parent, RadioId, sport - c, "radio", "Roof of Alt-Stralau 37-39", "DACHAUSSTIEG", false, out float ry, out var poly);
            if (p == null) return null;
            p.Name = "Roof of Alt-Stralau 37-39";
            HeliPad = Sportplatz.Built ? new Vector3(Sportplatz.Centre.x, Sportplatz.Y, Sportplatz.Centre.y) : new Vector3(401f, G(new Vector2(401f, -38f)), -38f);

            // the station: a few metres along the roof from the ladder; the mast further in
            float sx = 3.6f, sz = 4.4f, mx = 8.5f, mz = 6.2f;
            for (int tries = 0; tries < 8 && (float.IsNaN(RoofHere(p, poly, sx, sz, ry)) || float.IsNaN(RoofHere(p, poly, mx, mz, ry))); tries++) { sx -= 0.5f; mx -= 0.8f; }
            var mb = new MeshBuilder();
            var deco = new MeshBuilder();
            var alu = Mats.Metallic(new Color(0.78f, 0.79f, 0.8f), 0.5f, 0.7f);
            var wood = Mats.Wood;
            var grey = Mats.Colored(new Color(0.55f, 0.55f, 0.52f), 0.5f);
            var bake = Mats.Colored(new Color(0.28f, 0.24f, 0.2f), 0.4f);
            float y0 = ry;
            // folding table with the sets, a car battery under it, a camping chair, a crate, a tarp against the wind
            Vector3 T(float x, float y, float z) => new Vector3(sx + x, y0 + y, sz + z);
            mb.Box(wood, T(-0.65f, 0.72f, -0.35f), T(0.65f, 0.76f, 0.35f));
            foreach (var (lx, lz) in new[] { (-0.6f, -0.3f), (0.6f, -0.3f), (-0.6f, 0.3f), (0.6f, 0.3f) })
                Beam(deco, alu, T(lx, 0f, lz), T(lx * 0.95f, 0.72f, lz * 0.9f), 0.03f);
            deco.Box(Mats.Anthracite, T(-0.5f, 0.76f, 0.0f), T(0.0f, 0.98f, 0.3f));
            deco.Box(Mats.Anthracite, T(-0.45f, 0.98f, 0.05f), T(-0.05f, 1.12f, 0.28f));
            deco.Box(grey, T(0.1f, 0.76f, 0.05f), T(0.5f, 0.92f, 0.3f));
            deco.Box(Mats.Emissive(new Color(1f, 0.6f, 0.2f), 1.6f), T(-0.45f, 0.83f, -0.002f), T(-0.12f, 0.93f, 0.0f));
            deco.Box(Mats.Emissive(new Color(0.3f, 1f, 0.4f), 1.4f), T(-0.4f, 1.02f, 0.048f), T(-0.2f, 1.07f, 0.05f));
            deco.Box(Mats.Black, T(0.15f, 0.76f, -0.25f), T(0.25f, 0.8f, -0.15f));                   // microphone
            deco.Box(Mats.Black, T(0.19f, 0.8f, -0.21f), T(0.21f, 0.98f, -0.19f));
            deco.Box(Mats.Metal, T(0.16f, 0.98f, -0.24f), T(0.24f, 1.06f, -0.16f));
            deco.Box(Mats.Black, T(-0.4f, 0f, 0.0f), T(-0.05f, 0.22f, 0.2f));                        // the battery
            deco.Box(Mats.RedLight, T(-0.38f, 0.22f, 0.02f), T(-0.33f, 0.25f, 0.06f));
            deco.Box(Mats.PaintYellow, T(0.45f, 0.76f, -0.3f), T(0.62f, 0.95f, -0.15f));             // a lantern
            // the chair (Rüdiger sits in it, facing the table)
            var canvas = Mats.Fabric(new Color(0.2f, 0.3f, 0.22f));
            mb.Box(canvas, T(-0.25f, 0.42f, -1.15f), T(0.25f, 0.46f, -0.7f));
            mb.Box(canvas, T(-0.25f, 0.46f, -1.2f), T(0.25f, 1.0f, -1.15f));
            foreach (var (lx, lz) in new[] { (-0.24f, -1.18f), (0.24f, -1.18f), (-0.24f, -0.72f), (0.24f, -0.72f) })
                Beam(deco, alu, T(lx, 0f, lz), T(lx, 0.44f, lz), 0.025f);
            // the crate with the QSL board leaning on it, and the call sign stencilled on it
            mb.Box(wood, T(1.0f, 0f, -0.4f), T(1.6f, 0.5f, 0.2f));
            deco.Box(Mats.Colored(new Color(0.6f, 0.45f, 0.3f), 0.05f), T(1.02f, 0.5f, -0.42f), T(1.58f, 1.25f, -0.38f));
            var cardCols = new[] { new Color(0.85f, 0.2f, 0.15f), new Color(0.9f, 0.85f, 0.6f), new Color(0.3f, 0.5f, 0.8f), new Color(0.95f, 0.95f, 0.92f), new Color(0.4f, 0.7f, 0.45f), new Color(0.9f, 0.6f, 0.2f) };
            for (int k = 0; k < 6; k++)
            {
                float cx = 1.07f + (k % 3) * 0.17f, cy = 0.58f + (k / 3) * 0.3f;
                deco.Box(Mats.Colored(cardCols[k], 0.1f), T(cx, cy, -0.435f), T(cx + 0.14f, cy + 0.2f, -0.42f));
            }
            // the tarp: two poles and a sheet on the weather side
            Beam(mb, alu, T(-0.9f, 0f, 0.8f), T(-0.9f, 1.9f, 0.8f), 0.04f);
            Beam(mb, alu, T(1.0f, 0f, 0.8f), T(1.0f, 1.9f, 0.8f), 0.04f);
            Quad2(deco, Mats.Fabric(new Color(0.12f, 0.32f, 0.5f)), T(-0.9f, 0.2f, 0.82f), T(-0.9f, 1.85f, 0.82f), T(1.0f, 1.85f, 0.82f), T(1.0f, 0.2f, 0.82f));
            Beam(deco, Mats.Fabric(new Color(0.9f, 0.9f, 0.85f)), T(-0.9f, 1.9f, 0.8f), T(-1.6f, 0f, 1.5f), 0.012f);
            Beam(deco, Mats.Fabric(new Color(0.9f, 0.9f, 0.85f)), T(1.0f, 1.9f, 0.8f), T(1.7f, 0f, 1.5f), 0.012f);

            // the mast: a slim triangular lattice, 9 m, guyed at 4.5 and 8 m, a work platform at 4.5 m, a beam antenna on top
            Vector3 mc = new Vector3(mx, y0, mz);
            mb.Box(Mats.Concrete, mc + new Vector3(-0.5f, 0f, -0.5f), mc + new Vector3(0.5f, 0.15f, 0.5f));
            var legs = new Vector3[3];
            for (int k = 0; k < 3; k++) { float a = (90f + k * 120f) * Mathf.Deg2Rad; legs[k] = mc + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.2f; }
            const float mastH = 9f, PY = 4.5f;
            for (int k = 0; k < 3; k++) Tube(mb, alu, legs[k] + Vector3.up * 0.15f, legs[k] + Vector3.up * mastH, 0.025f, 6);
            for (float y = 0.15f; y < mastH - 0.4f; y += 0.6f)
                for (int k = 0; k < 3; k++)
                {
                    var a = legs[k]; var b = legs[(k + 1) % 3];
                    Beam(deco, alu, a + Vector3.up * y, b + Vector3.up * (y + 0.6f), 0.015f);
                    Beam(deco, alu, a + Vector3.up * y, b + Vector3.up * y, 0.015f);
                }
            // guy wires to three roof anchors
            for (int k = 0; k < 3; k++)
            {
                float a = (30f + k * 120f) * Mathf.Deg2Rad;
                var anchor = mc + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3.6f;
                deco.Box(Mats.Metal, anchor + new Vector3(-0.12f, 0f, -0.12f), anchor + new Vector3(0.12f, 0.08f, 0.12f));
                Beam(deco, Mats.Black, anchor + Vector3.up * 0.08f, mc + Vector3.up * PY, 0.01f);
                Beam(deco, Mats.Black, anchor + Vector3.up * 0.08f, mc + Vector3.up * 8f, 0.01f);
            }
            // the platform on the side towards the station, with a hoop of railing
            Vector3 toSt = new Vector3(sx - mx, 0, sz - mz).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toSt);
            Vector3 pc = mc + toSt * 0.75f + Vector3.up * PY;
            var pr = new MeshBuilder();
            var rot = Quaternion.LookRotation(toSt);
            pr.Transform = Matrix4x4.TRS(pc, rot, Vector3.one);
            pr.Box(Mats.Mesh, new Vector3(-0.65f, -0.04f, -0.6f), new Vector3(0.65f, 0.02f, 0.6f));
            pr.Box(alu, new Vector3(-0.65f, -0.1f, -0.6f), new Vector3(0.65f, -0.04f, 0.6f), 0.5f, false, true);
            Railing(pr, alu, new Vector3(-0.65f, 0f, 0.6f), new Vector3(0.65f, 0f, 0.6f));
            Railing(pr, alu, new Vector3(-0.65f, 0f, -0.6f), new Vector3(-0.65f, 0f, 0.6f));
            Railing(pr, alu, new Vector3(0.65f, 0f, -0.6f), new Vector3(0.65f, 0f, 0.6f));
            Beam(pr, alu, new Vector3(-0.6f, -0.1f, 0.55f), new Vector3(-0.1f, -1.2f, -0.6f), 0.04f);
            Beam(pr, alu, new Vector3(0.6f, -0.1f, 0.55f), new Vector3(0.1f, -1.2f, -0.6f), 0.04f);
            pr.Build("Mast platform", p.Root, true);
            // the step bolts up the leg facing the station
            for (float y = 0.4f; y < PY; y += 0.35f)
                deco.Box(Mats.Metal, mc + toSt * 0.18f + side * -0.12f + Vector3.up * y, mc + toSt * 0.26f + side * 0.12f + Vector3.up * (y + 0.03f));
            // antennas: a vertical whip, a five-element beam
            Tube(mb, alu, mc + Vector3.up * mastH, mc + Vector3.up * (mastH + 3.2f), 0.02f, 6);
            Tube(mb, alu, mc + new Vector3(-1.8f, mastH + 0.4f, 0), mc + new Vector3(1.8f, mastH + 0.4f, 0), 0.025f, 6);
            for (int k = 0; k < 5; k++)
            {
                float ex = -1.6f + k * 0.8f, half = 1.05f - k * 0.08f;
                Beam(deco, alu, mc + new Vector3(ex, mastH + 0.4f, -half), mc + new Vector3(ex, mastH + 0.4f, half), 0.018f);
            }
            deco.Box(Mats.RedLight, mc + new Vector3(-0.06f, mastH + 3.2f, -0.06f), mc + new Vector3(0.06f, mastH + 3.32f, 0.06f));
            // the coax: across the roof from the table to the mast and up to the platform; above it fixed or hanging loose
            var coax = Mats.Black;
            Vector3 leg0 = mc + toSt * 0.2f - side * 0.05f;
            Beam(deco, coax, T(-0.3f, 0.02f, 0.25f), new Vector3(sx - 0.3f, y0 + 0.02f, sz + 0.25f) + (leg0 - T(-0.3f, 0f, 0.25f)) * 0.5f, 0.025f);
            Beam(deco, coax, new Vector3(sx - 0.3f, y0 + 0.02f, sz + 0.25f) + (leg0 - T(-0.3f, 0f, 0.25f)) * 0.5f, new Vector3(leg0.x, y0 + 0.02f, leg0.z), 0.025f);
            Beam(deco, coax, new Vector3(leg0.x, y0 + 0.02f, leg0.z), leg0 + Vector3.up * (PY + 0.4f), 0.025f);
            var top = new MeshBuilder();
            Beam(top, coax, leg0 + Vector3.up * (PY + 0.4f), leg0 + Vector3.up * (mastH + 0.3f), 0.025f);
            top.Box(Mats.Metal, leg0 + new Vector3(-0.06f, PY + 0.55f, -0.06f), leg0 + new Vector3(0.06f, PY + 0.75f, 0.06f));
            var loose = new MeshBuilder();
            Vector3 lp = leg0 + Vector3.up * (PY + 0.6f);
            Vector3[] dangle = { lp + Vector3.up * 2.2f, lp + Vector3.up * 1.0f + side * 0.2f, lp + side * 0.45f + toSt * 0.3f, lp + Vector3.down * 1.3f + side * 0.6f + toSt * 0.5f, lp + Vector3.down * 2.4f + side * 0.5f + toSt * 0.45f };
            for (int k = 0; k + 1 < dangle.Length; k++) Beam(loose, coax, dangle[k], dangle[k + 1], 0.03f);
            loose.Box(Mats.Metal, dangle[4] + new Vector3(-0.05f, -0.12f, -0.05f), dangle[4] + new Vector3(0.05f, 0f, 0.05f));
            loose.Box(Mats.Metal, leg0 + new Vector3(-0.06f, PY + 0.55f, -0.06f), leg0 + new Vector3(0.06f, PY + 0.75f, 0.06f));

            mb.Build("Radio station", p.Root, true);
            deco.Build("Radio station details", p.Root, false);
            p.Parts["cableFixed"] = top.Build("Coax (fixed)", p.Root, false);
            p.Parts["cableLoose"] = loose.Build("Coax (torn off)", p.Root, false);
            p.Parts["cableFixed"].isStatic = false; p.Parts["cableLoose"].isStatic = false;
            p.Parts["cableFixed"].SetActive(false);
            Lamp(p.Root, T(0.55f, 1.1f, -0.2f), new Color(1f, 0.82f, 0.55f), 6f, 1.4f);
            Gameplay.Boat.AddLabel(p.Root, "DL3RL", T(1.3f, 0.25f, -0.41f), Quaternion.identity, 0.03f, new Color(0.95f, 0.92f, 0.8f));

            Prop(p, "Radio", T(-0.25f, 0.95f, 0.15f), new Vector3(0.7f, 0.5f, 0.6f));
            Prop(p, "QSL", T(1.3f, 0.9f, -0.45f), new Vector3(0.7f, 0.8f, 0.3f));
            var mbProp = Prop(p, "MastBase", mc + toSt * 0.5f + Vector3.up * 1.2f, new Vector3(1.0f, 2.4f, 1.0f));
            _ = mbProp;
            Prop(p, "Connector", leg0 + Vector3.up * (PY + 0.65f), new Vector3(0.8f, 0.8f, 0.8f));
            Prop(p, "MastDown", pc + toSt * 0.4f + Vector3.up * 0.6f, new Vector3(0.9f, 1.2f, 0.6f));
            float chairYaw = YawOf(new Vector2(0f, 1f));
            p.Spot("ham", sx, y0 + 0.02f, sz - 0.92f, chairYaw);
            float yawToSt = YawOf(XZ(toSt));
            p.Spot("mastFoot", mx + toSt.x * 1.4f, y0 + 0.04f, mz + toSt.z * 1.4f, yawToSt + 180f);
            p.Spot("mastTop", pc.x + toSt.x * 0.25f, pc.y + 0.04f, pc.z + toSt.z * 0.25f, yawToSt + 180f);
            Debug.Log($"[hideouts] radio: roof {ry:0.0} m, station at {sx:0.0}/{sz:0.0}, mast at {mx:0.0}/{mz:0.0}");
            return p;
        }

        // ================================================================== 2. the roof of Alt-Stralau 52-53
        static Place BuildGlider(Transform parent)
        {
            var p = RoofPlace(parent, TowerId, Vector2.down, "glider", "Roof of Alt-Stralau 52-53", "FEUERLEITER · DACH", false, out float ry, out var poly);
            if (p == null) return null;
            _ = poly;
            Vector2 foot = XZ(p.O), O2 = XZ(p.R * Vector3.back);
            var mb = new MeshBuilder();
            var deco = new MeshBuilder();
            // up on the roof: the wing laid out downwind, the pilot's bag and helmet, the passenger harness spot
            var cols = new[] { new Color(0.95f, 0.45f, 0.1f), new Color(0.98f, 0.85f, 0.15f), new Color(0.15f, 0.55f, 0.85f) };
            for (int k = 0; k < 11; k++)
            {
                float x0 = -5.5f + k, x1 = x0 + 1f;
                deco.Box(Mats.Fabric(cols[k % 3]), new Vector3(x0, ry + 0.02f, 7.0f), new Vector3(x1 - 0.02f, ry + 0.12f, 9.6f));
            }
            for (int k = 0; k < 11; k++)
                deco.Box(Mats.Fabric(new Color(0.9f, 0.9f, 0.88f)), new Vector3(-5.2f + k * 1.0f, ry + 0.01f, 3.6f), new Vector3(-5.19f + k * 1.0f + 0.01f, ry + 0.02f, 7.0f));
            deco.Box(Mats.Fabric(new Color(0.15f, 0.15f, 0.18f)), new Vector3(-0.45f, ry, 2.9f), new Vector3(0.45f, ry + 0.35f, 3.6f));         // pilot harness
            deco.Box(Mats.Fabric(new Color(0.12f, 0.3f, 0.2f)), new Vector3(-2.3f, ry, 2.4f), new Vector3(-1.5f, ry + 0.45f, 3.0f));         // the bag
            deco.Box(Mats.Colored(new Color(0.96f, 0.96f, 0.94f), 0.6f), new Vector3(-2.15f, ry + 0.45f, 2.5f), new Vector3(-1.8f, ry + 0.7f, 2.85f));   // helmet
            // a windsock on the roof edge
            Beam(mb, Mats.Metal, new Vector3(3.2f, ry, 0.7f), new Vector3(3.2f, ry + 2.6f, 0.7f), 0.05f);
            for (int k = 0; k < 4; k++)
                deco.Box(Mats.Fabric(k % 2 == 0 ? new Color(0.95f, 0.4f, 0.1f) : new Color(0.95f, 0.95f, 0.92f)), new Vector3(3.05f, ry + 2.35f - k * 0.05f, 0.7f - 0.3f * (k + 1)), new Vector3(3.35f, ry + 2.6f - k * 0.05f, 0.7f - 0.3f * k));
            mb.Build("Roof things", p.Root, true);
            deco.Build("Roof details", p.Root, false);

            Prop(p, "Helmet", new Vector3(-1.95f, ry + 0.5f, 2.7f), new Vector3(0.9f, 0.8f, 0.9f));
            Prop(p, "Launch", new Vector3(0f, ry + 0.4f, 3.25f), new Vector3(1.2f, 0.8f, 1.0f));
            p.Spot("pilot", 1.6f, ry + 0.02f, 3.9f, 200f);
            p.Spot("helmet", -1.95f, ry, 2.7f, 0f);
            GliderLaunch = p.W(0f, ry + 1.0f, 0.2f);
            // landing: straight out from the wall, over the Spree, onto the far bank
            Vector2 dir = O2; float s0 = -1f, wetRun = 0f;
            GliderLanding = V3(foot + dir * 380f, landY);
            for (float s = 10f; s < 700f; s += 2f)
            {
                var q = foot + dir * s;
                wetRun = Wet(q) ? wetRun + 2f : 0f;
                if (s0 < 0f && wetRun >= 40f) s0 = s;           // the river, not a pit or a pond on the way
                if (s0 > 0f && !Wet(q, 0.3f) && !Wet(q + dir * 30f, 0.3f)) { GliderLanding = V3(q + dir * 45f, G(q + dir * 45f)); break; }
            }
            p.Spots["landing"] = (GliderLanding, YawOf(dir));

            // her van, in the street nearest the ladder, parked at the kerb
            BuildVan(p, foot);
            return p;
        }

        static void BuildVan(Place p, Vector2 near)
        {
            Vector2 bestQ = near, bestD = Vector2.up; float bestDist = 999f, bestHw = 3f;
            foreach (var (a, b, hw, kind) in roads)
            {
                if (!Carriageway(kind)) continue;
                Vector2 ab = b - a;
                if (ab.magnitude < 12f) continue;
                float t = Mathf.Clamp(Vector2.Dot(near - a, ab) / ab.sqrMagnitude, 0.15f, 0.85f);
                var q = a + ab * t;
                float d = (q - near).magnitude;
                if (d < bestDist) { bestDist = d; bestQ = q; bestD = ab.normalized; bestHw = hw; }
            }
            Vector2 side = new Vector2(-bestD.y, bestD.x);
            if (Vector2.Dot(near - bestQ, side) < 0) side = -side;
            Vector2 at = bestQ + side * Mathf.Max(0.6f, bestHw - 1.25f);
            float yaw = YawOf(bestD);
            var rot = Quaternion.Euler(0, yaw, 0);
            for (int k = 0; k < 12; k++)
            {
                float shift = (k / 2) * 6f * (k % 2 == 0 ? 1f : -1f);
                var c = at + bestD * shift;
                bool clear = true;
                foreach (var col in Physics.OverlapBox(V3(c, G(c) + 1.3f), new Vector3(1.1f, 0.9f, 2.9f), rot, ~0, QueryTriggerInteraction.Ignore))
                    if (!(col is TerrainCollider)) { clear = false; break; }
                if (clear) { at = c; break; }
            }
            var go = new GameObject("Jule's van");
            go.transform.SetParent(p.Root, true);
            go.transform.position = V3(at, G(at));
            go.transform.rotation = rot;
            var mb = new MeshBuilder();
            var body = Mats.Colored(new Color(0.12f, 0.32f, 0.62f), 0.55f);
            mb.Box(body, new Vector3(-1.0f, 0.42f, -2.6f), new Vector3(1.0f, 2.25f, 1.6f));
            mb.Box(body, new Vector3(-1.0f, 0.42f, 1.6f), new Vector3(1.0f, 1.25f, 2.55f));
            mb.Triangle(body, new Vector3(-1f, 2.25f, 1.6f), new Vector3(-1f, 1.25f, 2.35f), new Vector3(-1f, 1.25f, 1.6f), Vector2.zero, Vector2.up, Vector2.right);
            mb.Triangle(body, new Vector3(1f, 2.25f, 1.6f), new Vector3(1f, 1.25f, 1.6f), new Vector3(1f, 1.25f, 2.35f), Vector2.zero, Vector2.up, Vector2.right);
            mb.Quad(Mats.Glass, new Vector3(-0.95f, 1.27f, 2.33f), new Vector3(-0.95f, 2.2f, 1.63f), new Vector3(0.95f, 2.2f, 1.63f), new Vector3(0.95f, 1.27f, 2.33f), 1f);
            mb.Box(Mats.Glass, new Vector3(-1.01f, 1.35f, 0.7f), new Vector3(1.01f, 1.95f, 1.5f));
            mb.Box(Mats.Black, new Vector3(-1.02f, 0.3f, -2.62f), new Vector3(1.02f, 0.55f, 2.57f));
            foreach (float sx in new[] { -1f, 1f })
                foreach (float wz in new[] { -1.7f, 1.75f })
                    mb.Wheel(Mats.Black, Mats.Metal, sx, sx * 0.78f, sx * 1.02f, 0.36f, wz, 0.36f);
            mb.Box(Mats.LampOn, new Vector3(-0.9f, 0.85f, 2.55f), new Vector3(-0.6f, 1.0f, 2.57f));
            mb.Box(Mats.LampOn, new Vector3(0.6f, 0.85f, 2.55f), new Vector3(0.9f, 1.0f, 2.57f));
            mb.Box(Mats.RedLight, new Vector3(-0.98f, 1.0f, -2.62f), new Vector3(-0.85f, 1.3f, -2.6f));
            mb.Box(Mats.RedLight, new Vector3(0.85f, 1.0f, -2.62f), new Vector3(0.98f, 1.3f, -2.6f));
            mb.Box(Mats.Metal, new Vector3(0.25f, 1.15f, -2.66f), new Vector3(0.45f, 1.4f, -2.6f));                   // the key safe
            mb.Build("Van", go.transform, true);
            foreach (float sx in new[] { -1f, 1f })
                Gameplay.Boat.AddLabel(go.transform, "TANDEM FLIGHTS · BERLIN", new Vector3(sx * 1.02f, 1.6f, -0.6f), Quaternion.Euler(0, sx > 0 ? -90 : 90, 0), 0.05f, Color.white);
            var safe = new GameObject("VanSafe");
            safe.transform.SetParent(go.transform, false);
            safe.transform.localPosition = new Vector3(0.35f, 1.25f, -2.75f);
            var bc = safe.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(0.9f, 0.9f, 0.4f);
            p.Props["VanSafe"] = safe;
            p.Spots["van"] = (go.transform.TransformPoint(new Vector3(0.4f, 0.05f, -4.2f)), yaw);
        }

        // ================================================================== 3. the zip line from the roof of Alt-Stralau 25
        static Place BuildZip(Transform parent)
        {
            var p = RoofPlace(parent, ZipId, Vector2.up, "zip", "Roof of Alt-Stralau 25", "DACH · NUR FÜR MONTEURE", true, out float ry, out var poly);
            if (p == null) return null;
            var c = Centroid(poly);
            float upY = p.O.y + ry;
            var u = ToWater(c, out _);
            // the gantry: as far towards the water as the (penthouse) roof goes, a little in from its edge
            Vector2 edge = c;
            for (float s = 0f; s < 40f; s += 0.2f)
            {
                var q = c + u * s;
                if (!Triangulator.PointInPolygon(q, poly) || Mathf.Abs(TopAt(q) - upY) > 0.45f) break;
                edge = q;
            }
            Vector2 g0 = edge - u * 0.7f;
            // the far bank, straight across
            Vector2 anchor = g0 + u * 200f; bool wet = false;
            for (float s = 5f; s < 450f; s += 1f)
            {
                var q = g0 + u * s;
                if (Wet(q)) wet = true;
                else if (wet && !Wet(q, 0.3f) && !Wet(q + u * 15f, 0.3f)) { anchor = q + u * 12f; break; }
            }
            float yawU = YawOf(u);
            var gantry = Sub(p, "Zip gantry", V3(g0, upY), yawU);
            var mb = new MeshBuilder();
            var deco = new MeshBuilder();
            var steel = Mats.Metallic(new Color(0.85f, 0.62f, 0.12f), 0.35f, 0.5f);
            var galv = Mats.Metallic(new Color(0.72f, 0.74f, 0.76f), 0.45f, 0.7f);
            // two posts on base plates weighted with slabs, a crossbar, side stays, the rope clamp and a turnbuckle
            foreach (float sx in new[] { -0.75f, 0.75f })
            {
                mb.Box(galv, new Vector3(sx - 0.25f, 0f, -0.25f), new Vector3(sx + 0.25f, 0.03f, 0.25f));
                for (int k = 0; k < 3; k++) mb.Box(Mats.Concrete, new Vector3(sx - 0.3f, 0.03f + k * 0.07f, -0.95f), new Vector3(sx + 0.3f, 0.1f + k * 0.07f, -0.35f));
                Beam(mb, steel, new Vector3(sx, 0f, 0f), new Vector3(sx * 0.6f, 2.6f, 0f), 0.1f);
                Beam(deco, steel, new Vector3(sx * 0.6f, 2.3f, 0f), new Vector3(sx * 1.9f, 0f, -0.5f), 0.06f);
                deco.Box(galv, new Vector3(sx * 1.9f - 0.15f, 0f, -0.65f), new Vector3(sx * 1.9f + 0.15f, 0.03f, -0.35f));
            }
            Beam(mb, steel, new Vector3(-0.5f, 2.55f, 0f), new Vector3(0.5f, 2.55f, 0f), 0.12f);
            deco.Box(galv, new Vector3(-0.1f, 2.38f, -0.1f), new Vector3(0.1f, 2.5f, 0.12f));
            Beam(deco, Mats.Colored(new Color(0.2f, 0.2f, 0.22f), 0.6f), new Vector3(0f, 2.45f, 0f), new Vector3(0f, 0.1f, -1.6f), 0.025f);   // back-tie to a roof anchor
            deco.Box(galv, new Vector3(-0.12f, 0f, -1.75f), new Vector3(0.12f, 0.12f, -1.5f));
            deco.Box(galv, new Vector3(-0.03f, 1.15f, -0.9f), new Vector3(0.03f, 1.45f, -0.85f));
            // Kemal's tool chest, a coil of rope, a bucket
            var chest = Mats.Colored(new Color(0.18f, 0.32f, 0.5f), 0.4f);
            mb.Box(chest, new Vector3(1.2f, 0f, -2.2f), new Vector3(2.3f, 0.65f, -1.6f));
            deco.Box(Mats.Metal, new Vector3(1.2f, 0.62f, -2.22f), new Vector3(2.3f, 0.68f, -1.58f));
            deco.Box(Mats.Metallic(new Color(0.75f, 0.6f, 0.3f), 0.6f, 0.8f), new Vector3(1.68f, 0.42f, -1.6f), new Vector3(1.82f, 0.56f, -1.55f));
            for (int k = 0; k < 4; k++) deco.Box(Mats.Fabric(new Color(0.95f, 0.5f, 0.1f)), new Vector3(-2.1f + k * 0.02f, 0.04f * k, -1.9f + k * 0.02f), new Vector3(-1.5f - k * 0.02f, 0.04f * k + 0.05f, -1.3f - k * 0.02f));
            deco.Box(Mats.Black, new Vector3(-1.3f, 0f, -2.4f), new Vector3(-1.0f, 0.35f, -2.1f));
            mb.Build("Gantry", gantry, true);
            deco.Build("Gantry details", gantry, false);
            Gameplay.Boat.AddLabel(gantry, "SEILBAHN · TEST", new Vector3(0f, 2.75f, 0f), Quaternion.Euler(0, 180, 0), 0.03f, new Color(0.1f, 0.1f, 0.1f));

            // the ground anchor on the far bank: a slanted steel post on a buried block, a guy, the landing mat
            float ag = G(anchor);
            var aroot = Sub(p, "Zip anchor", V3(anchor, ag), yawU);
            var am = new MeshBuilder();
            am.Box(Mats.Concrete, new Vector3(-0.7f, -0.5f, -0.6f), new Vector3(0.7f, 0.2f, 0.8f));
            Beam(am, steel, new Vector3(0f, 0.2f, 0.2f), new Vector3(0f, 3.0f, -0.25f), 0.14f);
            Beam(am, Mats.Colored(new Color(0.2f, 0.2f, 0.22f), 0.6f), new Vector3(0f, 2.9f, -0.2f), new Vector3(0f, 0.05f, 3.2f), 0.025f);
            am.Box(galv, new Vector3(-0.2f, -0.2f, 3.1f), new Vector3(0.2f, 0.08f, 3.4f));
            am.Box(Mats.Colored(new Color(0.15f, 0.35f, 0.75f), 0.1f), new Vector3(-1.2f, 0f, -4.2f), new Vector3(1.2f, 0.35f, -0.9f));
            am.Box(Mats.Black, new Vector3(-0.2f, 2.6f, -0.45f), new Vector3(0.2f, 2.95f, -0.1f));            // the braking block on the rope
            am.Build("Zip anchor", aroot, true);
            ZipStart = gantry.TransformPoint(new Vector3(0f, 2.45f, 0.12f));
            ZipEnd = aroot.TransformPoint(new Vector3(0f, 2.8f, -0.3f));
            ZipSag = Vector3.Distance(ZipStart, ZipEnd) * 0.014f;
            var rope = new MeshBuilder();
            Cable(rope, Mats.Colored(new Color(0.2f, 0.2f, 0.22f), 0.6f), p.L(ZipStart), p.L(ZipEnd), ZipSag, 0.045f, 48);
            rope.Build("Zip line", p.Root, false);

            // the inspection tag at the foot of the fire ladder
            var tag = new MeshBuilder();
            tag.Box(Mats.PaintYellow, new Vector3(0.27f, 1.4f, -0.02f), new Vector3(0.29f, 1.7f, 0.18f));
            tag.Build("Inspection tag", p.Root, false);
            Gameplay.Boat.AddLabel(p.Root, "GEPRÜFT", new Vector3(0.3f, 1.55f, 0.08f), Quaternion.Euler(0, -90, 0), 0.012f, new Color(0.1f, 0.1f, 0.1f));
            Prop(p, "Tag", new Vector3(0.4f, 1.55f, -0.1f), new Vector3(0.4f, 0.5f, 0.5f));
            Prop(p, "Chest", new Vector3(1.75f, 0.5f, -1.45f), new Vector3(1.3f, 1.0f, 0.5f), gantry);
            Prop(p, "ZipStart", new Vector3(0f, 1.3f, -0.35f), new Vector3(1.2f, 1.6f, 0.7f), gantry);
            p.Spots["top"] = (gantry.TransformPoint(new Vector3(0f, 0.04f, -1.1f)), yawU);
            p.Spots["kemal"] = (gantry.TransformPoint(new Vector3(-1.1f, 0.03f, -1.5f)), yawU + 150f);
            p.Spots["chest"] = (gantry.TransformPoint(new Vector3(1.75f, 0.04f, -0.9f)), yawU + 180f);
            p.Spots["anchor"] = (aroot.TransformPoint(new Vector3(0, 0.36f, -2.6f)), yawU);
            Debug.Log($"[hideouts] zip: gantry {g0.x:0},{g0.y:0} y {upY:0.0}, anchor {anchor.x:0},{anchor.y:0}, rope {Vector3.Distance(ZipStart, ZipEnd):0} m");
            return p;
        }

        // ================================================================== 4. the garage on Tunnelstraße and the amphibious car
        static bool doorPlanned, doorOk;
        static Vector2 doorA, doorB, doorMid, doorOut;
        static float doorFloor;
        public const float DoorHalf = 1.5f, DoorTop = 2.45f;

        /// <summary>Which wall of the garage block gets the open door: the one facing the nearest water. Runs while the
        /// buildings are cut (terrain already there), and again at hideout time with the same result.</summary>
        static void PlanDoor()
        {
            doorPlanned = true; doorOk = false;
            var w = WorldBuilder.Current;
            if (w == null || w.Data == null || w.Terrain == null) { doorPlanned = false; return; }
            var bd = FindBuilding(w.Data, GarageId);
            if (bd == null) return;
            var poly = Outline(bd);
            float ly = w.Data.terrain.landY;
            float ground = float.MaxValue;
            foreach (var q in poly) ground = Mathf.Min(ground, w.GroundAt(q.x, q.y));
            doorFloor = Mathf.Max(ground, ly - 1.2f);                         // the same floor the facade is built on
            var c = Centroid(poly);
            Vector2 best = Vector2.up; float dist = 999f;
            for (int k = 0; k < 72; k++)
            {
                float a = k * 5f * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                for (float s = 1f; s < Mathf.Min(dist, 220f); s += 1f)
                    if (w.GroundAt(c.x + d.x * s, c.y + d.y * s) < ly - 2f) { if (s < dist) { dist = s; best = d; } break; }
            }
            float score = -9f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                if ((b - a).magnitude < 2f * DoorHalf + 0.8f) continue;
                var dn = (b - a).normalized;
                var o = new Vector2(dn.y, -dn.x);
                float s = Vector2.Dot(o, best);
                if (s > score) { score = s; doorA = a; doorB = b; doorOut = o; }
            }
            doorMid = (doorA + doorB) * 0.5f;
            doorOk = score > -9f;
        }

        /// <summary>Facades: the open door in the garage block's water-side wall.</summary>
        public static bool Opening(long id, Vector2 a, Vector2 b, out float t0, out float t1, out float top)
        {
            t0 = t1 = top = 0f;
            if (id != GarageId) return false;
            if (!doorPlanned) PlanDoor();
            if (!doorOk) return false;
            bool same = ((doorA - a).sqrMagnitude < 0.01f && (doorB - b).sqrMagnitude < 0.01f) || ((doorB - a).sqrMagnitude < 0.01f && (doorA - b).sqrMagnitude < 0.01f);
            if (!same) return false;
            var ab = b - a; float L2 = ab.sqrMagnitude;
            float tc = Vector2.Dot(doorMid - a, ab) / L2, h = DoorHalf / Mathf.Sqrt(L2);
            t0 = tc - h; t1 = tc + h; top = doorFloor + DoorTop;
            return true;
        }

        static Place BuildAmphi(Transform parent)
        {
            doorPlanned = false;
            PlanDoor();
            if (!doorOk) return null;
            var bd = FindBuilding(world.Data, GarageId);
            var poly = Outline(bd);
            GaragePoly = poly;
            var c = Centroid(poly);
            // the floor: a slab just above the highest ground inside
            float gmax = doorFloor;
            foreach (var q in poly) gmax = Mathf.Max(gmax, G(Vector2.Lerp(q, c, 0.15f)));
            gmax = Mathf.Max(gmax, G(c));
            float floorY = gmax + 0.06f;
            GarageFloor = floorY;
            var p = NewPlace(parent, "amphi", "Garage in the yard on Tunnelstraße", V3(c, floorY), YawOf(doorOut));   // local +z: out through the door
            var lp = new List<Vector2>();
            foreach (var q in poly) { var l = p.L(V3(q, floorY)); lp.Add(new Vector2(l.x, l.z)); }
            if (Triangulator.SignedArea(lp) < 0) lp.Reverse();
            float xmin = 99f, xmax = -99f, zmin = 99f, zmax = -99f;
            foreach (var q in lp) { xmin = Mathf.Min(xmin, q.x); xmax = Mathf.Max(xmax, q.x); zmin = Mathf.Min(zmin, q.y); zmax = Mathf.Max(zmax, q.y); }
            var dl = p.L(V3(doorMid, floorY));
            float dz = dl.z, dx = dl.x;
            float ceil = doorFloor + 3.0f - floorY - 0.06f;
            float lintel = doorFloor + DoorTop - floorY;

            var mb = new MeshBuilder();
            var deco = new MeshBuilder();
            var lining = Mats.Colored(new Color(0.78f, 0.77f, 0.72f), 0.1f);
            // inner faces of the walls (the facade is seen from outside only), split round the door
            for (int i = 0; i < lp.Count; i++)
            {
                Vector2 a = lp[i], b = lp[(i + 1) % lp.Count];
                var dn = (b - a).normalized;
                var inw = new Vector2(-dn.y, dn.x);
                Vector2 ai = a + inw * 0.1f, bi = b + inw * 0.1f;
                bool door = Mathf.Abs(Vector2.Dot((a + b) * 0.5f - new Vector2(dx, dz), inw)) < 0.3f && ((a + b) * 0.5f).y > 0.5f;
                if (!door) { mb.Wall(lining, ai, bi, 0f, ceil, 0.08f); continue; }
                float L = (b - a).magnitude, tc = Vector2.Dot(new Vector2(dx, dz) - a, dn);
                Vector2 m0 = ai + dn * (tc - DoorHalf), m1 = ai + dn * (tc + DoorHalf);
                mb.Wall(lining, ai, m0, 0f, ceil, 0.08f);
                mb.Wall(lining, m1, bi, 0f, ceil, 0.08f);
                mb.Wall(lining, m0, m1, lintel, ceil, 0.08f);
                _ = L;
            }
            mb.Polygon(Mats.GarageFloor, lp, 0f, true);
            mb.Polygon(lining, lp, ceil, false);
            // the sill: a short concrete ramp from the floor down to the yard outside the door
            float outG = G(XZ(p.W(dx, 0f, dz + 1.4f))) - floorY;
            mb.Ramp(Mats.Concrete, new Vector3(dx, 0.0f, dz - 0.05f), new Vector3(dx, Mathf.Min(0f, outG + 0.02f), dz + 1.4f), 2f * DoorHalf, 0.3f);
            // the rolled-up door in its box above the opening
            deco.Box(Mats.Metallic(new Color(0.35f, 0.5f, 0.72f), 0.4f, 0.5f), new Vector3(dx - DoorHalf, lintel - 0.3f, dz - 0.42f), new Vector3(dx + DoorHalf, lintel, dz - 0.12f));
            // the back wall: workbench, the old number plate, a pegboard with tools, a tyre stack in the corner
            float bz = zmin + 0.12f;
            mb.Box(Mats.Wood, new Vector3(-2.0f, 0.85f, bz), new Vector3(0.8f, 0.92f, bz + 0.65f));
            foreach (float lx in new[] { -1.9f, 0.7f }) mb.Box(Mats.Wood, new Vector3(lx - 0.04f, 0, bz + 0.05f), new Vector3(lx + 0.04f, 0.85f, bz + 0.6f));
            deco.Box(Mats.Black, new Vector3(-1.2f, 1.45f, bz + 0.01f), new Vector3(-0.15f, 1.7f, bz + 0.03f));
            deco.Box(Mats.PaintWhite, new Vector3(-1.17f, 1.48f, bz + 0.03f), new Vector3(-0.18f, 1.67f, bz + 0.04f));
            deco.Box(Mats.Wood, new Vector3(0.0f, 1.2f, bz + 0.01f), new Vector3(1.0f, 2.2f, bz + 0.04f));
            for (int k = 0; k < 5; k++) deco.Box(Mats.Metal, new Vector3(0.08f + k * 0.18f, 1.4f, bz + 0.05f), new Vector3(0.12f + k * 0.18f, 1.85f - (k % 3) * 0.1f, bz + 0.08f));
            deco.Box(Mats.Black, new Vector3(-1.85f, 0.92f, bz + 0.15f), new Vector3(-1.4f, 1.12f, bz + 0.45f));         // a vice
            for (int k = 0; k < 4; k++) mb.Box(Mats.Black, new Vector3(xmax - 0.95f, k * 0.24f, bz + 0.1f), new Vector3(xmax - 0.25f, 0.23f + k * 0.24f, bz + 0.8f));
            // the steel cabinet on the side wall, padlocked
            float cx0 = xmax - 0.62f, cz0 = zmin + 2.2f, cz1 = cz0 + 1.0f;
            var cab = Mats.Metallic(new Color(0.42f, 0.5f, 0.42f), 0.35f, 0.4f);
            mb.Box(cab, new Vector3(cx0, 0f, cz0), new Vector3(xmax - 0.12f, 1.95f, cz1));
            deco.Box(Mats.Black, new Vector3(cx0 - 0.01f, 0.05f, (cz0 + cz1) * 0.5f - 0.005f), new Vector3(cx0, 1.9f, (cz0 + cz1) * 0.5f + 0.005f));
            deco.Box(Mats.Metal, new Vector3(cx0 - 0.04f, 1.0f, (cz0 + cz1) * 0.5f - 0.12f), new Vector3(cx0 - 0.01f, 1.2f, (cz0 + cz1) * 0.5f - 0.04f));
            deco.Box(Mats.Metallic(new Color(0.75f, 0.6f, 0.3f), 0.6f, 0.8f), new Vector3(cx0 - 0.08f, 0.98f, (cz0 + cz1) * 0.5f - 0.04f), new Vector3(cx0 - 0.02f, 1.1f, (cz0 + cz1) * 0.5f + 0.04f));
            // shelves with oil cans on the other side wall
            for (int k = 0; k < 3; k++)
            {
                float sy = 0.5f + k * 0.55f;
                mb.Box(Mats.Wood, new Vector3(xmin + 0.12f, sy, zmin + 1.0f), new Vector3(xmin + 0.5f, sy + 0.03f, zmin + 3.0f));
                for (int j = 0; j < 4; j++) deco.Box(j % 2 == 0 ? Mats.Colored(new Color(0.75f, 0.15f, 0.1f), 0.5f) : Mats.PaintYellow, new Vector3(xmin + 0.18f, sy + 0.03f, zmin + 1.2f + j * 0.45f), new Vector3(xmin + 0.38f, sy + 0.3f, zmin + 1.4f + j * 0.45f));
            }
            // a fluorescent tube on the ceiling
            deco.Box(Mats.LampOn, new Vector3(-0.08f, ceil - 0.06f, -1.2f), new Vector3(0.08f, ceil - 0.01f, 0.6f));
            mb.Build("Garage inside", p.Root, true);
            deco.Build("Garage details", p.Root, false);
            Lamp(p.Root, new Vector3(0f, ceil - 0.3f, -0.3f), new Color(0.95f, 0.97f, 1f), 8f, 1.3f);
            Gameplay.Boat.AddLabel(p.Root, "EINFAHRT FREIHALTEN", new Vector3(dx, lintel + 0.25f, dz + 0.02f), Quaternion.Euler(0, 180, 0), 0.035f, new Color(0.95f, 0.95f, 0.9f));

            // the car, nose to the door
            float carZ = Mathf.Clamp(-0.3f, zmin + 2.6f, zmax - 2.6f);
            Car = BuildCar(p.Root, p.W(dx * 0.5f - 0.3f, 0.3f, carZ), p.Yaw).transform;
            Prop(p, "Plate", new Vector3(-0.68f, 1.58f, bz + 0.15f), new Vector3(1.2f, 0.5f, 0.3f));
            Prop(p, "Dashboard", Car.localPosition + new Vector3(0f, 0.95f, 0.6f), new Vector3(0.6f, 0.4f, 0.3f));
            Prop(p, "Cabinet", new Vector3(cx0 - 0.15f, 1.1f, (cz0 + cz1) * 0.5f), new Vector3(0.4f, 1.8f, 1.1f));
            p.Spot("inside", xmax - 1.3f, 0.02f, zmax - 1.6f, 210f);
            p.Spot("dittmar", xmin + 1.1f, 0.02f, zmax - 2.2f, 150f);
            p.Spot("cabinet", cx0 - 0.9f, 0.02f, (cz0 + cz1) * 0.5f, 90f);

            // the way out: through the door, across the yard, down the bank into the water, past anything in the way
            Vector3 exit = p.W(dx, 0f, dz + 1.6f);
            Vector2 e2 = XZ(p.W(dx, 0f, dz + 4.0f));
            Vector2 bestT = e2 + doorOut * 40f; float bestCost = float.MaxValue;
            var near = new List<Vector2>();
            foreach (var tr in WorldBuilder.Trees) if ((new Vector2(tr.x, tr.z) - e2).sqrMagnitude < 170f * 170f) near.Add(new Vector2(tr.x, tr.z));
            for (int k = 0; k < 72; k++)
            {
                float a = k * 5f * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                float s = -1f;
                for (float t = 2f; t < 160f; t += 1f) if (G(e2 + d * t) < landY - 3.4f) { s = t; break; }
                if (s < 0f) continue;
                int blocked = 0;
                for (float t = 0f; t <= s; t += 1f)
                {
                    var q = e2 + d * t;
                    float gq = G(q);
                    foreach (var col in Physics.OverlapBox(V3(q, gq + 1.0f), new Vector3(1.0f, 0.55f, 0.6f), Quaternion.Euler(0, YawOf(d), 0), ~0, QueryTriggerInteraction.Ignore))
                        if (!(col is TerrainCollider) && !col.transform.IsChildOf(p.Root)) { blocked++; break; }
                    foreach (var tr in near) if ((tr - q).sqrMagnitude < 1.4f * 1.4f) { blocked++; break; }
                }
                float cost = s + blocked * 50f + Vector2.Angle(d, doorOut) * 0.08f;
                if (cost < bestCost) { bestCost = cost; bestT = e2 + d * (s + 3f); }
            }
            CarPath.Clear();
            CarPath.Add(Car.position);
            CarPath.Add(exit);
            CarPath.Add(V3(e2, G(e2)));
            CarPath.Add(V3(bestT, 0f));
            CarWater = CarPath[CarPath.Count - 1];
            Debug.Log($"[hideouts] amphi: door {doorMid.x:0.0},{doorMid.y:0.0} facing {YawOf(doorOut):0}, floor {floorY:0.00}, water at {bestT.x:0},{bestT.y:0} (cost {bestCost:0})");
            return p;
        }

        // ================================================================== 5. the jetty at Kap Stralau
        static Place BuildRescue(Transform parent)
        {
            PierData pier = null;
            foreach (var pd in world.Data.piers) if (pd.id == JettyId) { pier = pd; break; }
            if (pier == null || pier.p == null || pier.p.Length < 4) return null;
            int n = pier.p.Length / 2;
            Vector2 e0 = new Vector2(pier.p[0], pier.p[1]), e1 = new Vector2(pier.p[2 * n - 2], pier.p[2 * n - 1]);
            if (G(e0) < G(e1)) (e0, e1) = (e1, e0);                    // e0 on the bank, e1 out over the water
            Vector2 dir = (e1 - e0).normalized;
            float L = (e1 - e0).magnitude;
            float hw = Mathf.Clamp(pier.w <= 0 ? 2.5f : pier.w, 1.6f, 4f) * 0.5f;
            float deck = landY - 0.45f;
            float t = TopAt(Vector2.Lerp(e0, e1, 0.5f));
            if (t > deck - 0.3f && t < deck + 0.3f) deck = t;
            var p = NewPlace(parent, "rescue", "Jetty at Kap Stralau", V3(e0, deck), YawOf(dir));   // local +z out along the jetty
            // the boat comes alongside on the deeper side
            Vector2 right = new Vector2(dir.y, -dir.x);
            float side = G(e1 - dir * 2f + right * (hw + 2.5f)) <= G(e1 - dir * 2f - right * (hw + 2.5f)) ? 1f : -1f;
            float gs = -side;                                         // the gauge board on the other side

            var mb = new MeshBuilder();
            var deco = new MeshBuilder();
            var redp = Mats.Colored(new Color(0.85f, 0.12f, 0.1f), 0.4f);
            // the gauge board, screwed to the jetty's outer posts, reaching down into the water
            float gx = gs * (hw + 0.12f), gz = L - 2.0f;
            mb.Box(Mats.Black, new Vector3(gx - 0.06f, -2.6f, gz - 0.06f), new Vector3(gx + 0.06f, 1.7f, gz + 0.06f));
            mb.Box(Mats.PaintWhite, new Vector3(gx - 0.2f, -1.9f, gz - 0.1f), new Vector3(gx + 0.2f, 1.6f, gz - 0.06f));
            for (int k = 0; k < 17; k++) deco.Box(Mats.Black, new Vector3(gx - 0.2f, -1.85f + k * 0.2f, gz - 0.11f), new Vector3(gx - 0.04f, -1.81f + k * 0.2f, gz - 0.1f));
            for (int k = 0; k < 17; k += 5) deco.Box(Mats.Black, new Vector3(gx - 0.2f, -1.88f + k * 0.2f, gz - 0.11f), new Vector3(gx + 0.12f, -1.78f + k * 0.2f, gz - 0.1f));
            foreach (float hy in new[] { 0.55f, 0.3f, 0.95f }) deco.Box(Mats.RedLight, new Vector3(gx - 0.26f, hy, gz - 0.12f), new Vector3(gx + 0.26f, hy + 0.03f, gz - 0.1f));
            // the signal box on a post at the end, a lantern above it
            float bx = -side * (hw - 0.3f), bzz = L - 0.6f;
            Beam(mb, Mats.Metal, new Vector3(bx, 0f, bzz), new Vector3(bx, 1.9f, bzz), 0.08f);
            mb.Box(Mats.Colored(new Color(0.95f, 0.75f, 0.1f), 0.4f), new Vector3(bx - 0.22f, 0.85f, bzz - 0.3f), new Vector3(bx + 0.22f, 1.3f, bzz + 0.05f));
            deco.Box(Mats.Black, new Vector3(bx - 0.08f, 1.0f, bzz - 0.31f), new Vector3(bx + 0.08f, 1.15f, bzz - 0.3f));
            deco.Box(Mats.LampOn, new Vector3(bx - 0.1f, 1.9f, bzz - 0.1f), new Vector3(bx + 0.1f, 2.15f, bzz + 0.1f));
            deco.Box(Mats.Black, new Vector3(bx - 0.13f, 2.15f, bzz - 0.13f), new Vector3(bx + 0.13f, 2.2f, bzz + 0.13f));
            // a life ring on a post at the bank end, Paula's rescue board and bag
            Beam(mb, Mats.Metal, new Vector3(side * (hw - 0.2f), 0f, 1.2f), new Vector3(side * (hw - 0.2f), 1.5f, 1.2f), 0.06f);
            for (int k = 0; k < 8; k++)
            {
                float a0 = k * Mathf.PI / 4f, a1 = (k + 1) * Mathf.PI / 4f;
                var c0 = new Vector3(side * (hw - 0.14f), 1.05f + Mathf.Sin(a0) * 0.3f, 1.2f + Mathf.Cos(a0) * 0.3f);
                var c1 = new Vector3(side * (hw - 0.14f), 1.05f + Mathf.Sin(a1) * 0.3f, 1.2f + Mathf.Cos(a1) * 0.3f);
                Beam(deco, k % 2 == 0 ? redp : Mats.PaintWhite, c0, c1, 0.1f);
            }
            mb.Box(redp, new Vector3(-side * (hw - 0.75f), 0f, 3.6f), new Vector3(-side * (hw - 0.2f), 0.12f, 6.4f));
            deco.Box(Mats.PaintWhite, new Vector3(-side * (hw - 0.75f) - 0.01f, 0.12f, 4.6f), new Vector3(-side * (hw - 0.2f) + 0.01f, 0.13f, 4.8f));
            deco.Box(Mats.Fabric(new Color(0.85f, 0.12f, 0.1f)), new Vector3(-side * 0.3f - 0.25f, 0f, 2.35f), new Vector3(-side * 0.3f + 0.25f, 0.42f, 2.85f));   // her bag, she sits on it
            mb.Build("Jetty things", p.Root, true);
            deco.Build("Jetty details", p.Root, false);
            Lamp(p.Root, new Vector3(bx, 2.3f, bzz), new Color(1f, 0.85f, 0.6f), 9f, 1.4f);
            Gameplay.Boat.AddLabel(p.Root, "WASSERRETTUNG", new Vector3(bx, 1.22f, bzz - 0.31f), Quaternion.identity, 0.02f, new Color(0.15f, 0.1f, 0.05f));
            Gauge = p.W(gx, 0f, gz);
            BoatYaw = p.Yaw;
            BoatBerth = p.W(side * (hw + 2.5f), 0f, L - 2.5f); BoatBerth.y = 0f;
            BoatFrom = BoatBerth + new Vector3(dir.x, 0, dir.y) * 160f + new Vector3(right.x, 0, right.y) * side * 90f;
            FlareFrom = p.W(0f, 1.6f, L);

            Prop(p, "SignalBox", new Vector3(bx, 1.05f, bzz - 0.15f), new Vector3(0.7f, 0.7f, 0.7f));
            Prop(p, "Fire", new Vector3(0f, 1.1f, L - 0.1f), new Vector3(2f * hw, 0.9f, 0.5f));
            Prop(p, "Gauge", new Vector3(gx, 0.6f, gz - 0.2f), new Vector3(0.8f, 1.6f, 0.8f));
            p.Spot("foot", 0f, 0.03f, 1.2f, 0f);
            p.Spot("end", 0f, 0.03f, L - 1.4f, 0f);
            p.Spot("paula", -side * 0.3f, 0.03f, 2.6f, side * 70f);
            p.Spot("gauge", gs * (hw - 0.45f), 0.03f, gz - 1.4f, 0f);
            Debug.Log($"[hideouts] rescue: jetty {e0.x:0},{e0.y:0} → {e1.x:0},{e1.y:0}, deck {deck:0.00}, boat side {side}, berth ground {G(XZ(BoatBerth)):0.0}");
            return p;
        }

        // ================================================================== the vehicles
        /// <summary>The LIBELLE: a 1960s convertible that swims. Root at the waterline when afloat (the wheels hang below),
        /// +z the bow.</summary>
        static GameObject BuildCar(Transform parent, Vector3 pos, float yaw)
        {
            var go = new GameObject("LIBELLE");
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var mb = new MeshBuilder();
            var lower = Mats.Colored(new Color(0.16f, 0.5f, 0.56f), 0.7f);    // lagoon blue under the chrome line
            var upper = Mats.Colored(new Color(0.94f, 0.91f, 0.82f), 0.65f);  // cream above
            var chrome = Mats.Metallic(new Color(0.85f, 0.86f, 0.88f), 0.9f, 0.9f);
            var seat = Mats.Colored(new Color(0.62f, 0.1f, 0.08f), 0.35f);
            var dark = Mats.Colored(new Color(0.06f, 0.07f, 0.08f), 0.4f);
            // the tub: a boat outline, square-ish stern, a long prow
            var hull = new List<Vector2>
            {
                new Vector2(-0.72f, -2.12f), new Vector2(0.72f, -2.12f), new Vector2(0.79f, -1.7f), new Vector2(0.8f, 0.9f), new Vector2(0.76f, 1.5f),
                new Vector2(0.62f, 1.95f), new Vector2(0.36f, 2.2f), new Vector2(0f, 2.27f), new Vector2(-0.36f, 2.2f), new Vector2(-0.62f, 1.95f),
                new Vector2(-0.76f, 1.5f), new Vector2(-0.8f, 0.9f), new Vector2(-0.79f, -1.7f),
            };
            var keel = new List<Vector2>();
            foreach (var q in hull) keel.Add(new Vector2(q.x * 0.82f, q.y * 0.95f - 0.02f));
            // the bottom: a narrower keel plate, sloped sides up to the outline
            for (int i = 0; i < hull.Count; i++)
            {
                int j = (i + 1) % hull.Count;
                Vector3 a = new Vector3(keel[i].x, -0.16f, keel[i].y), b = new Vector3(keel[j].x, -0.16f, keel[j].y);
                Vector3 c = new Vector3(hull[j].x, 0.08f, hull[j].y), d = new Vector3(hull[i].x, 0.08f, hull[i].y);
                Vector2 mid = (hull[i] + hull[j]) * 0.5f;
                Face(mb, lower, a, b, c, d, new Vector3(mid.x, -0.4f, mid.y));
            }
            mb.Polygon(lower, keel, -0.16f, false);
            WorldBuilder.AddWalls(mb, hull, 0.08f, 0.5f, lower, false);
            WorldBuilder.AddWalls(mb, hull, 0.53f, 0.84f, upper, false);
            WorldBuilder.AddWalls(mb, hull, 0.5f, 0.53f, chrome, false);
            // decks: the bonnet forward of the windscreen, the rear deck behind the back seat; the cockpit between
            var bonnet = new List<Vector2> { new Vector2(-0.8f, 0.55f), new Vector2(0.8f, 0.55f), hull[3], hull[4], hull[5], hull[6], hull[7], hull[8], hull[9], hull[10], hull[11] };
            mb.Polygon(upper, bonnet, 0.84f, true);
            var rear = new List<Vector2> { hull[0], hull[1], hull[2], new Vector2(0.8f, -1.42f), new Vector2(-0.8f, -1.42f), hull[12] };
            mb.Polygon(upper, rear, 0.86f, true);
            mb.Box(upper, new Vector3(-0.8f, 0.84f, -1.42f), new Vector3(-0.68f, 0.86f, 0.55f));
            mb.Box(upper, new Vector3(0.68f, 0.84f, -1.42f), new Vector3(0.8f, 0.86f, 0.55f));
            // the cockpit: floor, inner sides, the dashboard and the bulkhead behind the back seat
            mb.Box(dark, new Vector3(-0.68f, 0.08f, -1.42f), new Vector3(0.68f, 0.12f, 0.55f));
            foreach (float sx in new[] { -1f, 1f })
                mb.Box(Mats.Colored(new Color(0.5f, 0.08f, 0.06f), 0.3f), new Vector3(sx > 0 ? 0.64f : -0.68f, 0.12f, -1.42f), new Vector3(sx > 0 ? 0.68f : -0.64f, 0.84f, 0.55f));
            mb.Box(upper, new Vector3(-0.68f, 0.45f, 0.42f), new Vector3(0.68f, 0.84f, 0.55f));
            mb.Box(upper, new Vector3(-0.68f, 0.12f, -1.46f), new Vector3(0.68f, 0.86f, -1.42f));
            mb.Box(dark, new Vector3(-0.66f, 0.62f, 0.41f), new Vector3(0.66f, 0.78f, 0.43f));
            foreach (float dx in new[] { -0.46f, -0.24f })
                mb.Box(Mats.Emissive(new Color(0.95f, 0.85f, 0.6f), 0.8f), new Vector3(dx - 0.06f, 0.65f, 0.405f), new Vector3(dx + 0.06f, 0.75f, 0.41f));
            // seats, front pair and a rear bench, with piping
            foreach (float sx in new[] { -0.33f, 0.33f })
            {
                mb.Box(seat, new Vector3(sx - 0.26f, 0.25f, -0.4f), new Vector3(sx + 0.26f, 0.42f, 0.12f));
                mb.Box(seat, new Vector3(sx - 0.26f, 0.42f, -0.48f), new Vector3(sx + 0.26f, 0.95f, -0.34f));
                mb.Box(upper, new Vector3(sx - 0.27f, 0.95f, -0.49f), new Vector3(sx + 0.27f, 0.98f, -0.33f));
            }
            mb.Box(seat, new Vector3(-0.6f, 0.25f, -1.3f), new Vector3(0.6f, 0.42f, -0.8f));
            mb.Box(seat, new Vector3(-0.6f, 0.42f, -1.42f), new Vector3(0.6f, 0.9f, -1.3f));
            // the steering wheel: a ring on a column
            {
                Vector3 hub = new Vector3(-0.33f, 0.78f, 0.22f);
                Quaternion tilt = Quaternion.Euler(-60f, 0, 0);
                for (int k = 0; k < 12; k++)
                {
                    float a0 = k * Mathf.PI / 6f, a1 = (k + 1) * Mathf.PI / 6f;
                    Beam(mb, Mats.Colored(new Color(0.92f, 0.9f, 0.84f), 0.5f), hub + tilt * new Vector3(Mathf.Cos(a0) * 0.19f, Mathf.Sin(a0) * 0.19f, 0), hub + tilt * new Vector3(Mathf.Cos(a1) * 0.19f, Mathf.Sin(a1) * 0.19f, 0), 0.025f);
                }
                Beam(mb, chrome, hub, new Vector3(-0.33f, 0.62f, 0.42f), 0.04f);
                Beam(mb, chrome, hub + tilt * new Vector3(-0.19f, 0, 0), hub + tilt * new Vector3(0.19f, 0, 0), 0.015f);
            }
            // the windscreen in a chrome frame, raked back
            {
                Vector3 bl = new Vector3(-0.74f, 0.84f, 0.55f), br = new Vector3(0.74f, 0.84f, 0.55f);
                Vector3 tl = new Vector3(-0.7f, 1.24f, 0.36f), tr = new Vector3(0.7f, 1.24f, 0.36f);
                Quad2(mb, Mats.Glass, bl, tl, tr, br);
                Beam(mb, chrome, bl, tl, 0.035f); Beam(mb, chrome, br, tr, 0.035f); Beam(mb, chrome, tl, tr, 0.035f);
                mb.Box(chrome, new Vector3(-0.08f, 1.12f, 0.33f), new Vector3(0.08f, 1.16f, 0.4f));   // the mirror
            }
            // wheel arches (shadowed recesses) and the wheels in them
            foreach (float sx in new[] { -1f, 1f })
                foreach (float wz in new[] { -1.32f, 1.28f })
                {
                    float x0 = sx > 0 ? 0.795f : -0.81f, x1 = sx > 0 ? 0.81f : -0.795f;
                    mb.Box(dark, new Vector3(x0, -0.05f, wz - 0.42f), new Vector3(x1, 0.36f, wz + 0.42f));
                    mb.Box(dark, new Vector3(x0, 0.36f, wz - 0.32f), new Vector3(x1, 0.44f, wz + 0.32f));
                    mb.Box(chrome, new Vector3(x0 + sx * 0.01f, 0.44f, wz - 0.34f), new Vector3(x1 + sx * 0.01f, 0.47f, wz + 0.34f));
                    mb.Wheel(Mats.Black, Mats.Metallic(new Color(0.9f, 0.9f, 0.88f), 0.8f, 0.6f), sx, sx * 0.6f, sx * 0.8f, 0.03f, wz, 0.33f);
                }
            // tail fins, lamps, chrome bumpers with over-riders, the plate
            foreach (float sx in new[] { -1f, 1f })
            {
                Plate(mb, upper, new[] { new Vector3(sx * 0.74f, 0.86f, -2.1f), new Vector3(sx * 0.74f, 1.02f, -2.05f), new Vector3(sx * 0.74f, 0.86f, -1.2f) }, Vector3.right, 0.06f);
                mb.Box(Mats.RedLight, new Vector3(sx * 0.74f - 0.07f, 0.62f, -2.15f), new Vector3(sx * 0.74f + 0.07f, 0.8f, -2.12f));
                // round headlamps in chrome rings, high on the prow
                Tube(mb, chrome, new Vector3(sx * 0.44f, 0.72f, 2.0f), new Vector3(sx * 0.44f, 0.72f, 2.2f), 0.11f, 16);
                Tube(mb, Mats.LampOn, new Vector3(sx * 0.44f, 0.72f, 2.2f), new Vector3(sx * 0.44f, 0.72f, 2.215f), 0.085f, 16);
                Tube(mb, chrome, new Vector3(sx * 0.4f, 0.24f, 2.3f), new Vector3(sx * 0.4f, 0.5f, 2.3f), 0.04f, 8);     // over-riders
                Tube(mb, chrome, new Vector3(sx * 0.45f, 0.24f, -2.2f), new Vector3(sx * 0.45f, 0.5f, -2.2f), 0.04f, 8);
            }
            TubeLine(mb, chrome, 0.045f, new Vector3(-0.72f, 0.36f, 2.05f), new Vector3(-0.6f, 0.36f, 2.24f), new Vector3(0.6f, 0.36f, 2.24f), new Vector3(0.72f, 0.36f, 2.05f));
            TubeLine(mb, chrome, 0.045f, new Vector3(-0.78f, 0.36f, -1.95f), new Vector3(-0.68f, 0.36f, -2.17f), new Vector3(0.68f, 0.36f, -2.17f), new Vector3(0.78f, 0.36f, -1.95f));
            mb.Box(Mats.PaintWhite, new Vector3(-0.25f, 0.42f, -2.14f), new Vector3(0.25f, 0.54f, -2.12f));
            // the two screws under the tail, in a guard, and the rudder-wheel linkage
            foreach (float sx in new[] { -0.32f, 0.32f })
            {
                var brass = Mats.Metallic(new Color(0.78f, 0.6f, 0.3f), 0.7f, 0.9f);
                Tube(mb, Mats.Metal, new Vector3(sx, -0.05f, -1.9f), new Vector3(sx, -0.1f, -2.28f), 0.025f, 6);
                mb.Box(brass, new Vector3(sx - 0.04f, -0.14f, -2.34f), new Vector3(sx + 0.04f, -0.06f, -2.26f));
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 120f * Mathf.Deg2Rad + (sx > 0 ? 0.4f : 0f);
                    var tip = new Vector3(sx + Mathf.Cos(a) * 0.17f, -0.1f + Mathf.Sin(a) * 0.17f, -2.31f);
                    Plate(mb, brass, new[] { new Vector3(sx, -0.1f, -2.29f), tip + new Vector3(0, 0, 0.02f), tip + new Vector3(Mathf.Sin(a) * 0.05f, -Mathf.Cos(a) * 0.05f, -0.02f) }, Vector3.forward, 0.012f);
                }
            }
            // a pennant at the stern
            Beam(mb, chrome, new Vector3(0.62f, 0.86f, -1.95f), new Vector3(0.62f, 1.55f, -1.95f), 0.015f);
            Plate(mb, Mats.Fabric(new Color(0.9f, 0.15f, 0.1f)), new[] { new Vector3(0.62f, 1.55f, -1.95f), new Vector3(0.62f, 1.4f, -1.95f), new Vector3(0.62f, 1.47f, -2.25f) }, Vector3.right, 0.005f);
            var body = mb.Build("Body", go.transform, true);
            body.isStatic = false;
            CarHull = body;
            foreach (float sx in new[] { -1f, 1f })
                Gameplay.Boat.AddLabel(go.transform, "Libelle", new Vector3(sx * 0.82f, 0.7f, 1.2f), Quaternion.Euler(0, sx > 0 ? -90 : 90, 0), 0.035f, new Color(0.15f, 0.4f, 0.45f));
            Gameplay.Boat.AddLabel(go.transform, "B · LV 63", new Vector3(0f, 0.48f, -2.17f), Quaternion.identity, 0.018f, Color.black);
            var s = new GameObject("Seat");
            s.transform.SetParent(go.transform, false);
            s.transform.localPosition = new Vector3(-0.33f, 0.0f, -0.18f);
            CarSeat = s.transform;
            return go;
        }

        /// <summary>A police helicopter, a light twin in blue and silver: lofted fuselage with a tapering boom, cockpit
        /// glazing, skids, a five-blade main rotor (returned) and a tail rotor. Root on the ground under the skids, +z forward.</summary>
        public static GameObject BuildHelicopter(Transform parent, out Transform rotor, out Transform tail)
        {
            var go = new GameObject("Police helicopter");
            go.transform.SetParent(parent, false);
            var mb = new MeshBuilder();
            var blue = Mats.Colored(new Color(0.08f, 0.2f, 0.52f), 0.75f);
            var silver = Mats.Metallic(new Color(0.84f, 0.86f, 0.88f), 0.7f, 0.55f);
            var pane = Mats.Colored(new Color(0.09f, 0.13f, 0.17f), 0.9f);
            var dark = Mats.Colored(new Color(0.12f, 0.12f, 0.13f), 0.5f);
            const int N = 20;
            var st = new (float z, float yc, float w, float h)[]
            {
                (3.1f, 1.22f, 0.08f, 0.08f), (2.85f, 1.28f, 0.5f, 0.48f), (2.3f, 1.4f, 0.8f, 0.76f), (1.4f, 1.52f, 0.92f, 0.88f),
                (0.3f, 1.56f, 0.94f, 0.9f), (-1.0f, 1.6f, 0.9f, 0.86f), (-1.75f, 1.78f, 0.6f, 0.62f), (-2.6f, 1.96f, 0.3f, 0.32f),
                (-6.3f, 2.06f, 0.16f, 0.19f), (-6.9f, 2.12f, 0.11f, 0.14f),
            };
            var rings = new List<Vector3[]>();
            foreach (var s in st) rings.Add(Ring(s.z, s.yc, s.w, s.h, N, 0.75f));
            Material Skin(int seg, int k)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / N, c = Mathf.Cos(a);
                if (seg <= 1) return c > -0.15f ? pane : blue;                       // the nose: glazing over a blue chin
                if (seg == 2) return c > 0.88f ? silver : c > -0.15f ? pane : blue;  // the cockpit
                if (seg == 3) return c > 0.72f ? silver : (c > 0.08f && c < 0.62f) ? pane : c < -0.05f ? blue : silver;   // door windows
                if (seg == 4) return c > 0.7f ? silver : (c > 0.15f && c < 0.55f) ? pane : c < -0.05f ? blue : silver;
                return c < -0.05f ? blue : silver;
            }
            Loft(mb, rings, Skin, pane, blue);
            // a white pin stripe at the livery line, the door seams
            foreach (float sx in new[] { -1f, 1f })
            {
                mb.Box(Mats.PaintWhite, new Vector3(sx * 0.915f - 0.01f, 1.5f, -0.9f), new Vector3(sx * 0.915f + 0.01f, 1.54f, 1.35f));
                foreach (float dz in new[] { 1.3f, -0.85f }) mb.Box(dark, new Vector3(sx * 0.9f - 0.012f, 0.95f, dz - 0.01f), new Vector3(sx * 0.9f + 0.012f, 2.05f, dz + 0.01f));
                mb.Box(dark, new Vector3(sx * 0.93f - 0.01f, 1.3f, 0.95f), new Vector3(sx * 0.93f + 0.01f, 1.34f, 1.15f));   // door handle
            }
            // engine cowling on the roof: a lofted hump with intakes and exhausts
            var cowl = new List<Vector3[]>
            {
                Ring(1.0f, 2.32f, 0.3f, 0.1f, 12), Ring(0.6f, 2.42f, 0.5f, 0.24f, 12), Ring(-1.2f, 2.48f, 0.55f, 0.28f, 12), Ring(-2.0f, 2.3f, 0.3f, 0.16f, 12),
            };
            Loft(mb, cowl, (i, k) => silver, silver, silver);
            foreach (float sx in new[] { -1f, 1f })
            {
                mb.Box(dark, new Vector3(sx * 0.53f - 0.03f, 2.38f, 0.0f), new Vector3(sx * 0.53f + 0.03f, 2.6f, 0.45f));
                Tube(mb, dark, new Vector3(sx * 0.28f, 2.55f, -1.6f), new Vector3(sx * 0.34f, 2.6f, -2.15f), 0.09f, 8);
            }
            Tube(mb, Mats.Metal, new Vector3(0f, 2.7f, -0.2f), new Vector3(0f, 2.98f, -0.2f), 0.09f, 10);
            // tail: a swept fin with a ventral fin, the stabiliser with end plates
            Plate(mb, blue, new[] { new Vector3(0f, 2.15f, -5.95f), new Vector3(0f, 3.25f, -6.75f), new Vector3(0f, 3.35f, -7.15f), new Vector3(0f, 2.1f, -6.95f) }, Vector3.right, 0.08f);
            Plate(mb, blue, new[] { new Vector3(0f, 1.95f, -6.3f), new Vector3(0f, 1.55f, -6.75f), new Vector3(0f, 1.6f, -6.95f), new Vector3(0f, 2.0f, -6.9f) }, Vector3.right, 0.06f);
            mb.Box(silver, new Vector3(-1.05f, 2.02f, -5.95f), new Vector3(1.05f, 2.07f, -5.5f));
            foreach (float sx in new[] { -1f, 1f })
                Plate(mb, blue, new[] { new Vector3(sx * 1.06f, 1.9f, -5.5f), new Vector3(sx * 1.06f, 2.3f, -5.6f), new Vector3(sx * 1.06f, 2.35f, -6.0f), new Vector3(sx * 1.06f, 1.88f, -5.95f) }, Vector3.right, 0.04f);
            Tube(mb, Mats.Metal, new Vector3(-0.08f, 2.9f, -6.95f), new Vector3(-0.22f, 2.9f, -6.95f), 0.05f, 8);   // tail-rotor gearbox
            // skids on two bent cross tubes, with steps
            var tube = Mats.Metallic(new Color(0.3f, 0.32f, 0.34f), 0.5f, 0.6f);
            foreach (float sx in new[] { -1f, 1f })
            {
                TubeLine(mb, tube, 0.045f, new Vector3(sx * 1.08f, 0.06f, -1.6f), new Vector3(sx * 1.08f, 0.06f, 1.9f), new Vector3(sx * 1.08f, 0.14f, 2.25f), new Vector3(sx * 1.08f, 0.34f, 2.45f));
                foreach (float cz in new[] { 1.0f, -0.9f })
                    TubeLine(mb, tube, 0.04f, new Vector3(sx * 1.08f, 0.06f, cz), new Vector3(sx * 1.04f, 0.42f, cz), new Vector3(sx * 0.82f, 0.66f, cz), new Vector3(sx * 0.35f, 0.74f, cz), new Vector3(0f, 0.76f, cz));
                mb.Box(tube, new Vector3(sx * 0.98f - 0.12f, 0.5f, 0.35f), new Vector3(sx * 0.98f + 0.12f, 0.53f, 0.75f));
            }
            // lights: a red beacon on the cowling and under the belly, nav lights on the end plates, a strobe on the fin,
            // the searchlight under the nose
            mb.Box(Mats.RedLight, new Vector3(-0.06f, 2.76f, -1.75f), new Vector3(0.06f, 2.86f, -1.6f));
            mb.Box(Mats.RedLight, new Vector3(-0.06f, 0.62f, -0.3f), new Vector3(0.06f, 0.7f, -0.15f));
            mb.Box(Mats.Emissive(new Color(1f, 0.1f, 0.05f), 3f), new Vector3(-1.1f, 2.3f, -5.7f), new Vector3(-1.06f, 2.38f, -5.62f));
            mb.Box(Mats.Emissive(new Color(0.1f, 1f, 0.3f), 3f), new Vector3(1.06f, 2.3f, -5.7f), new Vector3(1.1f, 2.38f, -5.62f));
            mb.Box(Mats.LampOn, new Vector3(-0.05f, 3.35f, -7.12f), new Vector3(0.05f, 3.42f, -7.02f));
            mb.Box(dark, new Vector3(-0.16f, 0.78f, 1.9f), new Vector3(0.16f, 0.98f, 2.25f));
            mb.Box(Mats.LampOn, new Vector3(-0.12f, 0.8f, 2.25f), new Vector3(0.12f, 0.96f, 2.27f));
            Tube(mb, dark, new Vector3(0.45f, 1.25f, 2.6f), new Vector3(0.45f, 1.2f, 3.3f), 0.02f, 6);   // a pitot probe
            mb.Build("Body", go.transform, false);
            foreach (float sx in new[] { -1f, 1f })
            {
                Gameplay.Boat.AddLabel(go.transform, "POLIZEI", new Vector3(sx * 0.975f, 1.24f, -0.25f), Quaternion.Euler(0, sx > 0 ? -90 : 90, 0), 0.065f, Color.white);
                Gameplay.Boat.AddLabel(go.transform, "SPREE 3", new Vector3(sx * 0.2f, 2.05f, -4.4f), Quaternion.Euler(0, sx > 0 ? -90 : 90, 0), 0.035f, new Color(0.1f, 0.2f, 0.5f));
            }
            Beacon(go.transform, new Vector3(0f, 3.0f, -1.7f), new Color(1f, 0.15f, 0.1f), 18f, 1.1f, 0f, 4f);
            Beacon(go.transform, new Vector3(0f, 0.5f, -0.2f), new Color(1f, 0.15f, 0.1f), 7f, 1.1f, 0.5f, 1.0f);
            Beacon(go.transform, new Vector3(0f, 3.6f, -7.1f), Color.white, 20f, 0.9f, 0.2f, 5f);
            var sl = new GameObject("Searchlight").AddComponent<Light>();
            sl.transform.SetParent(go.transform, false);
            sl.transform.localPosition = new Vector3(0f, 0.85f, 2.3f);
            sl.transform.localRotation = Quaternion.Euler(28f, 0, 0);
            sl.type = LightType.Spot; sl.range = 60f; sl.spotAngle = 14f; sl.intensity = 1.8f; sl.color = new Color(0.95f, 0.97f, 1f);
            // the main rotor: five blades with tapered tips, a hub with pitch links
            var rm = new MeshBuilder();
            var bladeM = Mats.Colored(new Color(0.16f, 0.17f, 0.19f), 0.4f);
            for (int k = 0; k < 5; k++)
            {
                rm.Transform = Matrix4x4.Rotate(Quaternion.Euler(0, k * 72f, 0));
                rm.Box(Mats.Metal, new Vector3(-0.07f, -0.04f, 0.2f), new Vector3(0.07f, 0.04f, 0.6f));
                var root0 = new Vector3(-0.14f, 0f, 0.6f); var root1 = new Vector3(0.16f, 0f, 0.6f);
                var tip0 = new Vector3(-0.11f, 0.04f, 4.75f); var tip1 = new Vector3(0.13f, 0.04f, 4.75f);
                Plate(rm, bladeM, new[] { root0, tip0, tip1, root1 }, Vector3.up, 0.035f);
                Plate(rm, Mats.PaintYellow, new[] { tip0, new Vector3(-0.06f, 0.045f, 5.05f), new Vector3(0.12f, 0.045f, 5.0f), tip1 }, Vector3.up, 0.03f);
            }
            rm.Transform = Matrix4x4.identity;
            rm.Box(Mats.Metal, new Vector3(-0.24f, -0.08f, -0.24f), new Vector3(0.24f, 0.08f, 0.24f));
            rm.Box(dark, new Vector3(-0.1f, 0.08f, -0.1f), new Vector3(0.1f, 0.2f, 0.1f));
            var r = rm.Build("Rotor", go.transform, false);
            r.transform.localPosition = new Vector3(0, 3.0f, -0.2f);
            r.isStatic = false;
            rotor = r.transform;
            // the tail rotor on the left of the fin, spinning about x
            var tm = new MeshBuilder();
            for (int k = 0; k < 4; k++)
            {
                tm.Transform = Matrix4x4.Rotate(Quaternion.Euler(k * 90f, 0, 0));
                Plate(tm, k % 2 == 0 ? Mats.PaintWhite : Mats.Colored(new Color(0.85f, 0.1f, 0.08f), 0.4f), new[] { new Vector3(0f, 0.06f, -0.06f), new Vector3(0f, 0.68f, -0.05f), new Vector3(0f, 0.68f, 0.05f), new Vector3(0f, 0.06f, 0.06f) }, Vector3.right, 0.02f);
            }
            tm.Transform = Matrix4x4.identity;
            tm.CylinderX(Mats.Metal, -0.03f, 0.05f, 0f, 0f, 0.07f, 10);
            var t = tm.Build("Tail rotor", go.transform, false);
            t.transform.localPosition = new Vector3(-0.27f, 2.9f, -6.95f);
            t.isStatic = false;
            tail = t.transform;
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true; bc.center = new Vector3(0, 1.4f, 0.2f); bc.size = new Vector3(2.6f, 2.6f, 6f);
            return go;
        }

        /// <summary>The fire brigade boat: a 14 m red hull with a raked bow, a white wheelhouse with tinted windows, blue
        /// lights, a water cannon on the foredeck and one on the roof, rails, fenders. Root at the waterline, +z the bow.</summary>
        public static GameObject BuildFireBoat(Transform parent)
        {
            var go = new GameObject("Fire brigade boat");
            go.transform.SetParent(parent, false);
            var mb = new MeshBuilder();
            var red = Mats.Colored(new Color(0.78f, 0.07f, 0.05f), 0.6f);
            var white = Mats.HullWhite;
            var pane = Mats.Colored(new Color(0.09f, 0.13f, 0.17f), 0.9f);
            var deckM = Mats.Colored(new Color(0.32f, 0.34f, 0.35f), 0.15f);
            var steel = Mats.Metallic(new Color(0.78f, 0.8f, 0.82f), 0.6f, 0.8f);
            const float deckY = 0.95f, bulw = 1.3f;
            var hullPoly = new List<Vector2>
            {
                new Vector2(-2.0f, -6.5f), new Vector2(2.0f, -6.5f), new Vector2(2.15f, -5.6f), new Vector2(2.15f, 1.8f), new Vector2(1.98f, 3.9f),
                new Vector2(1.58f, 5.5f), new Vector2(0.95f, 6.75f), new Vector2(0.3f, 7.45f), new Vector2(0f, 7.6f), new Vector2(-0.3f, 7.45f),
                new Vector2(-0.95f, 6.75f), new Vector2(-1.58f, 5.5f), new Vector2(-1.98f, 3.9f), new Vector2(-2.15f, 1.8f), new Vector2(-2.15f, -5.6f),
            };
            // below the waterline a narrower keel, so the bow reads as a V
            var keel = new List<Vector2>();
            foreach (var q in hullPoly) keel.Add(new Vector2(q.x * 0.55f, q.y * 0.88f));
            for (int i = 0; i < hullPoly.Count; i++)
            {
                int j = (i + 1) % hullPoly.Count;
                Vector3 a = new Vector3(keel[i].x, -0.75f, keel[i].y), b = new Vector3(keel[j].x, -0.75f, keel[j].y);
                Vector3 c = new Vector3(hullPoly[j].x, -0.15f, hullPoly[j].y), d = new Vector3(hullPoly[i].x, -0.15f, hullPoly[i].y);
                Vector2 mid = (hullPoly[i] + hullPoly[j]) * 0.5f;
                Face(mb, Mats.Black, a, b, c, d, new Vector3(mid.x, -0.5f, mid.y));
            }
            mb.Polygon(Mats.Black, keel, -0.75f, false);
            WorldBuilder.AddWalls(mb, hullPoly, -0.15f, 0.05f, Mats.Black, false);          // boot-top
            WorldBuilder.AddWalls(mb, hullPoly, 0.05f, 0.62f, red, false);
            WorldBuilder.AddWalls(mb, hullPoly, 0.62f, 0.72f, white, false);               // a white line
            WorldBuilder.AddWalls(mb, hullPoly, 0.72f, bulw, red, false);
            mb.Polygon(deckM, hullPoly, deckY, true);
            for (int i = 0; i < hullPoly.Count; i++)
            {
                mb.Wall(red, hullPoly[i], hullPoly[(i + 1) % hullPoly.Count], deckY, bulw - 0.02f, 0.12f);          // the bulwark's inside face
                mb.Wall(white, hullPoly[i], hullPoly[(i + 1) % hullPoly.Count], bulw - 0.03f, bulw + 0.05f, 0.2f);   // capping
            }
            // fenders along the sheer, a rubbing strake at the bow
            foreach (float sx in new[] { -1f, 1f })
                for (float fz = -5.5f; fz < 2f; fz += 1.6f)
                    mb.Box(Mats.Black, new Vector3(sx * 2.15f - 0.09f, 0.0f, fz - 0.22f), new Vector3(sx * 2.15f + 0.09f, 0.58f, fz + 0.22f));
            mb.Box(Mats.Black, new Vector3(-0.12f, 0.2f, 7.5f), new Vector3(0.12f, 1.3f, 7.7f));
            // the wheelhouse: white lower part, slanted tinted front, side window band, an overhanging roof
            float wz0 = -1.8f, wz1 = 1.6f, wy = deckY + 1.05f, wTop = deckY + 2.2f;
            mb.Box(white, new Vector3(-1.5f, deckY, wz0), new Vector3(1.5f, wy, wz1));
            mb.Quad(pane, new Vector3(-1.45f, wy, wz1), new Vector3(-1.4f, wTop, wz1 - 0.45f), new Vector3(1.4f, wTop, wz1 - 0.45f), new Vector3(1.45f, wy, wz1));
            foreach (float sx in new[] { -1f, 1f })
            {
                Plate(mb, white, new[] { new Vector3(sx * 1.47f, wy, wz1), new Vector3(sx * 1.42f, wTop, wz1 - 0.45f), new Vector3(sx * 1.45f, wy, wz1 - 0.45f) }, Vector3.right, 0.06f);
                mb.Box(white, new Vector3(sx > 0 ? 1.44f : -1.5f, wy, wz1 - 0.6f), new Vector3(sx > 0 ? 1.5f : -1.44f, wTop, wz1 - 0.45f));
                mb.Box(white, new Vector3(sx > 0 ? 1.44f : -1.5f, wy, wz0), new Vector3(sx > 0 ? 1.5f : -1.44f, wTop, wz0 + 0.3f));
            }
            mb.Box(pane, new Vector3(-1.48f, wy + 0.08f, wz0 + 0.3f), new Vector3(1.48f, wTop - 0.08f, wz1 - 0.6f));
            mb.Box(white, new Vector3(-1.46f, wy + 0.08f, wz0 + 0.3f), new Vector3(1.46f, wTop, wz1 - 0.6f), 0.5f, true, false);
            mb.Box(white, new Vector3(-1.45f, wy, wz0 - 0.02f), new Vector3(1.45f, wTop, wz0 + 0.04f));
            mb.Box(pane, new Vector3(-0.45f, deckY + 0.05f, wz0 - 0.03f), new Vector3(0.45f, wTop - 0.15f, wz0 - 0.01f));   // the aft door
            mb.Box(white, new Vector3(-1.75f, wTop, wz0 - 0.3f), new Vector3(1.75f, wTop + 0.16f, wz1 + 0.15f));
            // on the roof: the blue light bar, a radar arch, a searchlight and the roof monitor
            mb.Box(Mats.Black, new Vector3(-0.9f, wTop + 0.16f, 0.6f), new Vector3(0.9f, wTop + 0.22f, 0.9f));
            foreach (float sx in new[] { -0.6f, 0.6f }) mb.Box(Mats.Emissive(new Color(0.2f, 0.4f, 1f), 3f), new Vector3(sx - 0.25f, wTop + 0.22f, 0.62f), new Vector3(sx + 0.25f, wTop + 0.38f, 0.88f));
            mb.Box(Mats.Black, new Vector3(-0.22f, wTop + 0.22f, 0.62f), new Vector3(0.22f, wTop + 0.32f, 0.88f));
            foreach (float sx in new[] { -1f, 1f }) Beam(mb, steel, new Vector3(sx * 1.2f, wTop + 0.16f, -1.0f), new Vector3(sx * 0.6f, wTop + 1.3f, -1.0f), 0.08f);
            Beam(mb, steel, new Vector3(-0.6f, wTop + 1.3f, -1.0f), new Vector3(0.6f, wTop + 1.3f, -1.0f), 0.08f);
            mb.Box(white, new Vector3(-0.7f, wTop + 1.38f, -1.12f), new Vector3(0.7f, wTop + 1.46f, -0.88f));
            Beam(mb, steel, new Vector3(0f, wTop + 1.34f, -1.0f), new Vector3(0f, wTop + 2.3f, -1.0f), 0.05f);
            mb.Box(Mats.LampOn, new Vector3(-0.05f, wTop + 2.3f, -1.05f), new Vector3(0.05f, wTop + 2.4f, -0.95f));
            mb.Box(steel, new Vector3(1.0f, wTop + 0.16f, 1.0f), new Vector3(1.3f, wTop + 0.45f, 1.4f));
            mb.Box(Mats.LampOn, new Vector3(1.03f, wTop + 0.2f, 1.4f), new Vector3(1.27f, wTop + 0.42f, 1.42f));
            Tube(mb, red, new Vector3(-0.9f, wTop + 0.16f, -0.2f), new Vector3(-0.9f, wTop + 0.55f, -0.2f), 0.09f, 10);
            Tube(mb, steel, new Vector3(-0.9f, wTop + 0.58f, -0.3f), new Vector3(-0.9f, wTop + 0.78f, 0.6f), 0.06f, 8);
            // the foredeck: a monitor (water cannon) on its pedestal, a hose reel, bollards, an anchor winch; railings
            Tube(mb, red, new Vector3(0f, deckY, 4.2f), new Vector3(0f, deckY + 0.75f, 4.2f), 0.16f, 12);
            mb.Box(red, new Vector3(-0.2f, deckY + 0.75f, 4.0f), new Vector3(0.2f, deckY + 1.0f, 4.4f));
            Tube(mb, steel, new Vector3(0f, deckY + 0.9f, 4.2f), new Vector3(0f, deckY + 1.25f, 5.35f), 0.08f, 10);
            Tube(mb, steel, new Vector3(0f, deckY + 1.25f, 5.35f), new Vector3(0f, deckY + 1.32f, 5.65f), 0.05f, 8);
            Beam(mb, Mats.Black, new Vector3(0.2f, deckY + 0.9f, 4.2f), new Vector3(0.35f, deckY + 0.9f, 4.7f), 0.03f);
            mb.CylinderX(red, -1.6f, -1.1f, deckY + 0.42f, 2.6f, 0.38f, 14);
            mb.CylinderX(Mats.PaintYellow, -1.58f, -1.12f, deckY + 0.42f, 2.6f, 0.3f, 14);
            foreach (float sx in new[] { -1.4f, 1.4f }) Tube(mb, Mats.Black, new Vector3(sx, deckY, 5.2f), new Vector3(sx, deckY + 0.35f, 5.2f), 0.1f, 8);
            mb.CylinderX(steel, -0.35f, 0.35f, deckY + 0.3f, 6.4f, 0.18f, 10);
            void Rail(Vector2 a2, Vector2 b2, float y)
            {
                mb.Wall(steel, a2, b2, y + 0.9f, y + 0.95f, 0.05f);
                mb.Wall(steel, a2, b2, y + 0.45f, y + 0.48f, 0.035f);
                int n = Mathf.Max(1, Mathf.CeilToInt((b2 - a2).magnitude / 1.3f));
                for (int k = 0; k <= n; k++) { var q = Vector2.Lerp(a2, b2, k / (float)n); mb.Box(steel, new Vector3(q.x - 0.025f, y, q.y - 0.025f), new Vector3(q.x + 0.025f, y + 0.95f, q.y + 0.025f)); }
            }
            for (int i = 3; i <= 12; i++) Rail(hullPoly[i] * 0.97f, hullPoly[i + 1] * 0.97f, bulw);
            foreach (float sx in new[] { -1f, 1f }) Rail(new Vector2(sx * 2.08f, -6.4f), new Vector2(sx * 2.08f, -2.2f), bulw);
            Rail(new Vector2(-1.94f, -6.42f), new Vector2(1.94f, -6.42f), bulw);
            Rail(new Vector2(-1.6f, wz0 - 0.25f), new Vector2(1.6f, wz0 - 0.25f), wTop + 0.16f);
            // the aft deck: hose boxes, a rescue stretcher, life rings, the ladder
            mb.Box(Mats.Colored(new Color(0.85f, 0.85f, 0.82f), 0.3f), new Vector3(1.0f, deckY, -6.0f), new Vector3(1.9f, deckY + 0.6f, -4.4f));
            mb.Box(Mats.Colored(new Color(0.95f, 0.5f, 0.1f), 0.3f), new Vector3(-1.9f, deckY, -4.6f), new Vector3(-1.35f, deckY + 0.12f, -2.6f));
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < 8; k++)
                {
                    float a0 = k * Mathf.PI / 4f, a1 = (k + 1) * Mathf.PI / 4f;
                    var p0 = new Vector3(sx * 1.52f, wy - 0.45f + Mathf.Sin(a0) * 0.28f, -0.6f + Mathf.Cos(a0) * 0.28f);
                    var p1 = new Vector3(sx * 1.52f, wy - 0.45f + Mathf.Sin(a1) * 0.28f, -0.6f + Mathf.Cos(a1) * 0.28f);
                    Beam(mb, k % 2 == 0 ? Mats.Colored(new Color(0.95f, 0.45f, 0.05f), 0.4f) : white, p0, p1, 0.09f);
                }
            for (float ly = 0.2f; ly < bulw; ly += 0.3f) mb.Box(steel, new Vector3(-0.45f, ly, -6.56f), new Vector3(0.45f, ly + 0.04f, -6.52f));
            mb.Build("Hull", go.transform, false);
            foreach (float sx in new[] { -1f, 1f })
            {
                Gameplay.Boat.AddLabel(go.transform, "FEUERWEHR", new Vector3(sx * 2.17f, 1.01f, -2.4f), Quaternion.Euler(0, sx > 0 ? -90 : 90, 0), 0.075f, Color.white);
                Gameplay.Boat.AddLabel(go.transform, "112", new Vector3(sx * 1.95f, 1.0f, 4.2f), Quaternion.Euler(0, sx > 0 ? -76 : 76, 0), 0.085f, Color.white);
                Gameplay.Boat.AddLabel(go.transform, "FEUERWEHR BERLIN", new Vector3(sx * 1.51f, wy - 0.25f, 0.2f), Quaternion.Euler(0, sx > 0 ? -90 : 90, 0), 0.03f, new Color(0.75f, 0.08f, 0.05f));
            }
            Gameplay.Boat.AddLabel(go.transform, "BERLIN", new Vector3(0, 0.5f, -6.52f), Quaternion.identity, 0.06f, Color.white);
            Beacon(go.transform, new Vector3(-0.6f, wTop + 0.6f, 0.75f), new Color(0.15f, 0.35f, 1f), 16f, 0.5f, 0f, 2.2f);
            Beacon(go.transform, new Vector3(0.6f, wTop + 0.6f, 0.75f), new Color(0.15f, 0.35f, 1f), 16f, 0.5f, 0.5f, 2.2f);
            var sl = new GameObject("Searchlight").AddComponent<Light>();
            sl.transform.SetParent(go.transform, false);
            sl.transform.localPosition = new Vector3(1.15f, wTop + 0.3f, 1.5f);
            sl.transform.localRotation = Quaternion.Euler(8f, -15f, 0);
            sl.type = LightType.Spot; sl.range = 80f; sl.spotAngle = 16f; sl.intensity = 5f; sl.color = new Color(0.95f, 0.97f, 1f);
            Lamp(go.transform, new Vector3(0, wTop - 0.3f, 0f), new Color(1f, 0.9f, 0.75f), 6f, 0.8f);
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true; bc.center = new Vector3(0, 1.3f, 0.5f); bc.size = new Vector3(4.6f, 3f, 14.5f);
            return go;
        }

        /// <summary>A tandem paraglider in flight: an arched wing of airfoil cells, the line cascades, risers, spreader
        /// bars and two seat harnesses. Root at the harness level (the riders hang at y≈0.3-0.8).</summary>
        public static GameObject BuildWing(Transform parent)
        {
            var go = new GameObject("Paraglider");
            go.transform.SetParent(parent, false);
            var mb = new MeshBuilder();
            var cols = new[] { new Color(0.95f, 0.42f, 0.08f), new Color(0.97f, 0.97f, 0.95f), new Color(0.12f, 0.45f, 0.82f) };
            const int N = 30;                 // cells
            const float R = 7.2f, Y0 = 1.6f, Span = 2.2f;
            // airfoil (fraction of chord from the leading edge, height as a fraction of chord)
            var up = new[] { (0f, 0f), (0.03f, 0.05f), (0.1f, 0.095f), (0.25f, 0.12f), (0.45f, 0.11f), (0.7f, 0.07f), (1f, 0.0f) };
            var lo = new[] { (1f, 0f), (0.7f, -0.008f), (0.45f, -0.018f), (0.25f, -0.028f), (0.1f, -0.03f), (0.03f, -0.022f), (0f, 0f) };
            Vector3 P(float a, float f, float h)
            {
                float t = Mathf.Abs(a) / (Span / 2f);
                float chord = Mathf.Lerp(3.1f, 1.7f, t * t);
                Vector3 radial = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                Vector3 centre = radial * R + Vector3.up * Y0;
                float sweep = t * t * 0.6f;                                       // the tips trail a little
                return centre + radial * (h * chord) + Vector3.forward * (chord * 0.3f - f * chord - sweep);
            }
            for (int k = 0; k < N; k++)
            {
                float a0 = Mathf.Lerp(-Span / 2f, Span / 2f, k / (float)N), a1 = Mathf.Lerp(-Span / 2f, Span / 2f, (k + 1) / (float)N);
                int band = k < 3 || k >= N - 3 ? 1 : (k / 4) % 2 == 0 ? 0 : 2;
                var top = Mats.Fabric(cols[band]);
                var bottom = Mats.Fabric(cols[band] * 0.78f);
                Vector3 radial = new Vector3(Mathf.Sin((a0 + a1) * 0.5f), Mathf.Cos((a0 + a1) * 0.5f), 0f);
                for (int i = 0; i + 1 < up.Length; i++)
                {
                    // the top skin bulges slightly between the ribs
                    Vector3 q00 = P(a0, up[i].Item1, up[i].Item2), q01 = P(a0, up[i + 1].Item1, up[i + 1].Item2);
                    Vector3 q10 = P(a1, up[i].Item1, up[i].Item2), q11 = P(a1, up[i + 1].Item1, up[i + 1].Item2);
                    Vector3 m0 = (q00 + q10) * 0.5f + radial * 0.04f, m1 = (q01 + q11) * 0.5f + radial * 0.04f;
                    Face(mb, top, q00, q01, m1, m0, radial);
                    Face(mb, top, m0, m1, q11, q10, radial);
                }
                for (int i = 0; i + 1 < lo.Length; i++)
                {
                    Vector3 q00 = P(a0, lo[i].Item1, lo[i].Item2), q01 = P(a0, lo[i + 1].Item1, lo[i + 1].Item2);
                    Vector3 q10 = P(a1, lo[i].Item1, lo[i].Item2), q11 = P(a1, lo[i + 1].Item1, lo[i + 1].Item2);
                    // the cell openings at the leading edge are dark
                    Face(mb, i >= lo.Length - 3 ? Mats.Fabric(new Color(0.08f, 0.08f, 0.1f)) : bottom, q00, q01, q11, q10, -radial);
                }
            }
            // end ribs (stabilos)
            foreach (float a in new[] { -Span / 2f, Span / 2f })
            {
                var pts = new List<Vector3>();
                foreach (var q in up) pts.Add(P(a, q.Item1, q.Item2));
                for (int i = 1; i + 1 < lo.Length; i++) pts.Add(P(a, lo[i].Item1, lo[i].Item2));
                Plate(mb, Mats.Fabric(cols[1]), pts.ToArray(), new Vector3(Mathf.Cos(a), -Mathf.Sin(a), 0f), 0.01f);
            }
            // lines: A, B, C rows from every second rib to a cascade, from the cascades to the risers; brakes from the tail
            var lineA = Mats.Fabric(new Color(0.95f, 0.75f, 0.2f));
            var lineC = Mats.Fabric(new Color(0.9f, 0.9f, 0.88f));
            foreach (float sgn in new[] { -1f, 1f })
            {
                Vector3 riserA = new Vector3(sgn * 0.42f, 1.75f, 0.1f), riserC = new Vector3(sgn * 0.42f, 1.75f, -0.1f), brake = new Vector3(sgn * 0.42f, 1.7f, -0.25f);
                for (int g = 0; g < 4; g++)
                {
                    // each group of ribs on this side meets in one cascade point, a third of the way down
                    float aMid = sgn * (0.12f + g * 0.3f);
                    foreach (var (f, riser, m) in new[] { (0.12f, riserA, lineA), (0.45f, riserA, lineA), (0.75f, riserC, lineC) })
                    {
                        Vector3 cas = Vector3.Lerp(P(aMid, f, -0.03f), riser, 0.38f);
                        for (int r = -1; r <= 1; r++)
                        {
                            float a = aMid + r * 0.08f;
                            if (Mathf.Abs(a) > Span / 2f) continue;
                            Beam(mb, m, P(a, f, -0.03f), cas, 0.01f);
                        }
                        Beam(mb, m, cas, riser, 0.014f);
                    }
                }
                for (int r = 0; r < 6; r++)
                {
                    float a = sgn * (0.2f + r * 0.16f);
                    Beam(mb, Mats.Fabric(new Color(0.85f, 0.2f, 0.15f)), P(a, 1f, 0f), Vector3.Lerp(P(sgn * 0.8f, 1f, 0f), brake, 0.4f), 0.008f);
                }
                Beam(mb, Mats.Fabric(new Color(0.85f, 0.2f, 0.15f)), Vector3.Lerp(P(sgn * 0.8f, 1f, 0f), brake, 0.4f), brake, 0.012f);
                // risers: webbing down to the spreader bar
                var web = Mats.Fabric(new Color(0.1f, 0.1f, 0.12f));
                Beam(mb, web, riserA, new Vector3(sgn * 0.42f, 1.3f, 0.0f), 0.035f);
                Beam(mb, web, riserC, new Vector3(sgn * 0.42f, 1.3f, 0.0f), 0.035f);
                // the spreader bar between the pilot behind and the passenger in front, straps to the harnesses
                var bar = Mats.Metallic(new Color(0.7f, 0.72f, 0.75f), 0.6f, 0.8f);
                Beam(mb, bar, new Vector3(sgn * 0.42f, 1.3f, 0.35f), new Vector3(sgn * 0.42f, 1.3f, -0.45f), 0.04f);
                Beam(mb, web, new Vector3(sgn * 0.42f, 1.3f, 0.3f), new Vector3(sgn * 0.22f, 1.15f, 0.3f), 0.03f);
                Beam(mb, web, new Vector3(sgn * 0.42f, 1.3f, -0.4f), new Vector3(sgn * 0.22f, 1.15f, -0.35f), 0.03f);
                Beam(mb, web, new Vector3(sgn * 0.22f, 1.15f, 0.3f), new Vector3(sgn * 0.2f, 0.62f, 0.45f), 0.04f);
                Beam(mb, web, new Vector3(sgn * 0.22f, 1.15f, -0.35f), new Vector3(sgn * 0.2f, 0.66f, -0.22f), 0.04f);
            }
            // the harnesses: a seat board and a back protector each, the reserve on the pilot's front
            var harness = Mats.Fabric(new Color(0.13f, 0.14f, 0.16f));
            foreach (var (hz, hy) in new[] { (0.3f, 0.58f), (-0.35f, 0.62f) })
            {
                mb.Box(harness, new Vector3(-0.23f, hy - 0.06f, hz - 0.05f), new Vector3(0.23f, hy + 0.02f, hz + 0.35f));
                mb.Box(harness, new Vector3(-0.22f, hy, hz - 0.12f), new Vector3(0.22f, hy + 0.55f, hz - 0.02f));
            }
            mb.Box(Mats.Fabric(new Color(0.95f, 0.42f, 0.08f)), new Vector3(-0.16f, 0.9f, -0.04f), new Vector3(0.16f, 1.1f, 0.05f));
            mb.Build("Wing", go.transform, false);
            return go;
        }

        /// <summary>The trolley that runs on the zip line (two pulleys between side plates), the lanyards and the rider's
        /// harness. Root at the rider; the rope at y 1.72 along z.</summary>
        public static GameObject BuildTrolley(Transform parent)
        {
            var go = new GameObject("Zip trolley");
            go.transform.SetParent(parent, false);
            var mb = new MeshBuilder();
            var plate = Mats.Metallic(new Color(0.85f, 0.15f, 0.08f), 0.5f, 0.6f);
            var steel = Mats.Metallic(new Color(0.8f, 0.82f, 0.84f), 0.7f, 0.9f);
            const float ry = ZipHang;
            foreach (float sx in new[] { -1f, 1f })
                Plate(mb, plate, new[] { new Vector3(sx * 0.04f, ry + 0.1f, -0.13f), new Vector3(sx * 0.04f, ry + 0.1f, 0.13f), new Vector3(sx * 0.04f, ry - 0.04f, 0.09f), new Vector3(sx * 0.04f, ry - 0.15f, 0.0f), new Vector3(sx * 0.04f, ry - 0.04f, -0.09f) }, Vector3.right, 0.01f);
            foreach (float wz in new[] { -0.07f, 0.07f })
            {
                mb.CylinderX(steel, -0.03f, 0.03f, ry + 0.05f, wz, 0.04f, 14);
                mb.CylinderX(Mats.Black, -0.04f, 0.04f, ry + 0.05f, wz, 0.01f, 6);
            }
            mb.CylinderX(steel, -0.045f, 0.045f, ry - 0.11f, 0f, 0.015f, 8);
            // the carabiner: a ring of short bars
            Vector3 cb = new Vector3(0f, ry - 0.22f, 0f);
            for (int k = 0; k < 10; k++)
            {
                float a0 = k * Mathf.PI / 5f, a1 = (k + 1) * Mathf.PI / 5f;
                Beam(mb, Mats.PaintYellow, cb + new Vector3(0, Mathf.Sin(a0) * 0.1f, Mathf.Cos(a0) * 0.06f), cb + new Vector3(0, Mathf.Sin(a1) * 0.1f, Mathf.Cos(a1) * 0.06f), 0.012f);
            }
            // two lanyards to the harness's belay loop; a second safety strap
            var web = Mats.Fabric(new Color(0.1f, 0.12f, 0.16f));
            var orange = Mats.Fabric(new Color(0.95f, 0.45f, 0.08f));
            Beam(mb, web, cb + Vector3.down * 0.1f, new Vector3(0f, 1.0f, 0.12f), 0.035f);
            Beam(mb, orange, cb + Vector3.down * 0.1f + Vector3.forward * 0.03f, new Vector3(0.05f, 1.0f, 0.14f), 0.025f);
            // the harness: a waist belt, the belay loop and two leg loops (the rider sits in it)
            Vector3 waist = new Vector3(0f, 1.0f, 0f);
            for (int k = 0; k < 12; k++)
            {
                float a0 = k * Mathf.PI / 6f, a1 = (k + 1) * Mathf.PI / 6f;
                Beam(mb, web, waist + new Vector3(Mathf.Cos(a0) * 0.19f, 0f, Mathf.Sin(a0) * 0.14f), waist + new Vector3(Mathf.Cos(a1) * 0.19f, 0f, Mathf.Sin(a1) * 0.14f), 0.06f);
            }
            foreach (float sx in new[] { -0.1f, 0.1f })
            {
                Vector3 leg = new Vector3(sx, 0.72f, 0.12f);
                for (int k = 0; k < 10; k++)
                {
                    float a0 = k * Mathf.PI / 5f, a1 = (k + 1) * Mathf.PI / 5f;
                    Beam(mb, orange, leg + new Vector3(Mathf.Cos(a0) * 0.09f, Mathf.Sin(a0) * 0.06f, Mathf.Sin(a0) * 0.05f), leg + new Vector3(Mathf.Cos(a1) * 0.09f, Mathf.Sin(a1) * 0.06f, Mathf.Sin(a1) * 0.05f), 0.04f);
                }
                Beam(mb, web, new Vector3(sx * 0.5f, 0.98f, 0.12f), leg + Vector3.up * 0.06f, 0.035f);
            }
            Beam(mb, steel, new Vector3(-0.04f, 0.98f, 0.13f), new Vector3(0.04f, 0.98f, 0.13f), 0.03f);
            mb.Build("Trolley", go.transform, false);
            return go;
        }
    }
}
