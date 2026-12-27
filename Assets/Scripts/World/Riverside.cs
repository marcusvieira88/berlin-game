using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The banks around the rescue ship, built by hand instead of as generic blocks: on the east bank the Heizkraftwerk
    /// Klingenberg (the tank farm by the water, the maroon brick switch hall, the boiler house with its tall chimney,
    /// the relay bridge over the works road) and the cement works with its silos and conveyor; every other shed on
    /// those two sites gets plain industrial walls with high window bands instead of flat windows. On the west bank
    /// the Spreepark, abandoned since 2001, with its rusty Ferris wheel turning slowly in the storm wind.
    /// Footprints are the OpenStreetMap ones; heights and details are approximate.
    /// </summary>
    public static class Riverside
    {
        // Klingenberg oil tanks (man_made=storage_tank): id -> height
        static readonly Dictionary<long, float> Tanks = new Dictionary<long, float>
        {
            { 219575274, 15f }, { 219575276, 15f }, { 219575277, 15f }, { 219575278, 15f }, { 219575279, 15f },
            { 614123197, 15f }, { 125668416, 9f }, { 125668417, 9f }, { 31814527, 19f },
        };
        const long Chimney = 785147171, BoilerHouse = 53283595, SwitchHall = 145591730, RelayBridge = 145591726;
        const long CementTower = 614121716, Conveyor = 614121711;
        static readonly HashSet<long> Silos = new HashSet<long> { 614121713, 614121714, 614121715 };

        // the two works (landuse polygons, as boxes) and the Spreestudios/Flussbad plot inside the first, which stays as it is
        static readonly Rect Klingenberg = Rect.MinMaxRect(1555f, -880f, 2360f, -64f);
        static readonly Rect Studios = Rect.MinMaxRect(1380f, -492f, 1600f, -270f);
        static readonly Vector2 WheelAt = new Vector2(1330f, -952f);    // Spreepark, near the Spreeblitz (approximate)

        static Transform root;
        public static Transform Wheel { get; private set; }

        public static bool Handles(BuildingData bd, Vector2 c)
        {
            if (Tanks.ContainsKey(bd.id) || Silos.Contains(bd.id)) return true;
            if (bd.id == Chimney || bd.id == BoilerHouse || bd.id == SwitchHall || bd.id == RelayBridge || bd.id == CementTower || bd.id == Conveyor) return true;
            return Klingenberg.Contains(c) && !Studios.Contains(c) && bd.type != "houseboat";
        }

        public static bool Build(MeshBuilder mb, BuildingData bd, List<Vector2> poly, float baseY)
        {
            Vector2 c = Vector2.zero;
            foreach (var p in poly) c += p;
            c /= poly.Count;
            if (!Handles(bd, c)) return false;
            float g = baseY + 0.4f;
            float r = 0f;
            foreach (var p in poly) r += (p - c).magnitude;
            r /= poly.Count;

            if (Tanks.TryGetValue(bd.id, out float th)) { Tank(mb, c, r, g, th); return true; }
            if (Silos.Contains(bd.id)) { Silo(mb, c, Mathf.Max(r, 3.2f), g, 38f); return true; }
            if (bd.id == Chimney) { Stack(mb, c, g, 96f); return true; }

            var brick = Mats.BrickTinted(new Color(0.62f, 0.36f, 0.3f));
            var clad = Mats.Colored(new Color(0.55f, 0.57f, 0.58f), 0.25f);
            var cladDark = Mats.Colored(new Color(0.36f, 0.38f, 0.4f), 0.25f);
            switch (bd.id)
            {
                case SwitchHall:     // the 1920s brick switch hall: tall window strips between brick piers
                    Hall(mb, poly, g, g + 24f, brick, 4.2f, 1.6f, 3.5f, 2.5f, true);
                    return true;
                case BoilerHouse:    // the boiler house: grey cladding, a brick plinth, high window bands
                    Hall(mb, poly, g, g + 6f, brick, 0f, 0f, 0f, 0f, false);
                    Hall(mb, poly, g + 6f, g + 40f, clad, 7f, 4.5f, 26f, 2.2f, true, g + 9f);
                    return true;
                case CementTower:    // the cement works: a tall concrete tower, metal clad on top
                    Hall(mb, poly, g, g + 22f, Mats.Concrete, 0f, 0f, 0f, 0f, false);
                    Hall(mb, poly, g + 22f, g + 32f, cladDark, 5f, 3.5f, 2.2f, 2.5f, true, g + 25f);
                    return true;
                case RelayBridge:    // a building on legs over the works road
                    Lifted(mb, poly, g + 5.5f, g + 12f, clad);
                    return true;
                case Conveyor:       // the enclosed conveyor from the silos
                    Lifted(mb, poly, g + 14f, g + 17f, cladDark);
                    return true;
            }
            // any other shed on the two sites: industrial walls instead of a residential window grid
            float top = g + Mathf.Clamp(bd.h, 6f, 18f);
            bool useBrick = (Mathf.Abs(bd.id) % 3) == 0;
            Hall(mb, poly, g, top, useBrick ? brick : (Mathf.Abs(bd.id) % 3 == 1 ? clad : cladDark), 5f, 3f, Mathf.Min(2.2f, (top - g) * 0.25f), 2f, true, top - 3.2f);
            return true;
        }

        // ------------------------------------------------------------------ pieces
        /// <summary>Outer walls with an optional rhythm of window strips (glass set just outside the wall) and a flat roof with a parapet.</summary>
        static void Hall(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Material wall, float bay, float winW, float winH, float sill, bool roof, float winY = float.NaN)
        {
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;
            // window strips: from winY up winH, or (no winY) the whole height between the sills
            float wy0 = float.IsNaN(winY) ? y0 + sill : winY, wy1 = float.IsNaN(winY) ? y1 - sill : winY + winH;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 0.05f) continue;
                mb.Quad(wall, new Vector3(a.x, y0, a.y), new Vector3(a.x, y1, a.y), new Vector3(b.x, y1, b.y), new Vector3(b.x, y0, b.y), 0.5f);
                if (bay <= 0f || len < bay) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                int count = Mathf.FloorToInt(len / bay);
                float start = (len - count * bay) * 0.5f + bay * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    Vector2 m = a + d * (start + i * bay) + o * 0.06f;
                    float hw = Mathf.Min(winW, bay - 0.6f) * 0.5f;
                    mb.Wall(Mats.Glass, m - d * hw, m + d * hw, wy0, Mathf.Min(wy1, y1 - 0.6f), 0.06f);
                    // a lintel and sill in concrete
                    mb.Wall(Mats.Concrete, m - d * (hw + 0.15f) + o * 0.04f, m + d * (hw + 0.15f) + o * 0.04f, wy0 - 0.25f, wy0, 0.12f);
                }
            }
            if (!roof) return;
            mb.Polygon(Mats.Roof, poly, y1, true);
            // parapet
            for (int k = 0; k < n; k++)
                mb.Wall(wall, poly[k], poly[(k + 1) % n], y1, y1 + 0.8f, 0.3f);
        }

        static void Lifted(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Material wall)
        {
            Hall(mb, poly, y0, y1, wall, 3.5f, 2.4f, 1.4f, 1.2f, true, y0 + 2f);
            mb.Polygon(wall, poly, y0, false);
            var (c, u, L, W) = Roofs.Box(poly);
            Vector2 v = new Vector2(-u.y, u.x);
            float ground = Site.GroundY;
            foreach (float su in new[] { -0.85f, 0f, 0.85f })
                foreach (float sv in new[] { -0.8f, 0.8f })
                {
                    var p = c + u * L * su + v * W * sv;
                    mb.Box(Mats.Metal, new Vector3(p.x - 0.3f, ground - 1f, p.y - 0.3f), new Vector3(p.x + 0.3f, y0, p.y + 0.3f));
                }
        }

        /// <summary>A cylinder from rings of quads, outward facing, with an optional top disc.</summary>
        static void Cylinder(MeshBuilder mb, Material m, Vector2 c, float r, float y0, float y1, int sides = 24, bool top = true, float rTop = -1f)
        {
            if (rTop < 0) rTop = r;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 b = new Vector3(c.x, y0, c.y), t = new Vector3(c.x, y1, c.y);
                mb.Quad(m, b + d0 * r, t + d0 * rTop, t + d1 * rTop, b + d1 * r, 0.5f);
                if (top) mb.Triangle(m, t, t + d1 * rTop, t + d0 * rTop, Vector2.zero, Vector2.right, Vector2.up);
            }
        }

        static void Cone(MeshBuilder mb, Material m, Vector2 c, float r, float y0, float h, int sides = 24)
        {
            var apex = new Vector3(c.x, y0 + h, c.y);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                var p0 = new Vector3(c.x + Mathf.Cos(a0) * r, y0, c.y + Mathf.Sin(a0) * r);
                var p1 = new Vector3(c.x + Mathf.Cos(a1) * r, y0, c.y + Mathf.Sin(a1) * r);
                mb.Triangle(m, apex, p1, p0, Vector2.zero, Vector2.right, Vector2.up);
            }
        }

        /// <summary>An oil tank: pale steel shell with stiffening rings, a flat cone roof, a stair winding up the side, a railing on top.</summary>
        static void Tank(MeshBuilder mb, Vector2 c, float r, float g, float h)
        {
            var shell = Mats.Colored(new Color(0.82f, 0.82f, 0.78f), 0.35f);
            var ring = Mats.Colored(new Color(0.6f, 0.62f, 0.6f), 0.3f);
            Cylinder(mb, shell, c, r, g, g + h, 32, false);
            for (float y = g + 3f; y < g + h - 1f; y += 3f) Cylinder(mb, ring, c, r + 0.06f, y, y + 0.18f, 32, false);
            Cone(mb, ring, c, r + 0.2f, g + h, r * 0.12f, 32);
            // the bund wall round the tank
            Cylinder(mb, Mats.Concrete, c, r + 3f, g - 0.5f, g + 1.1f, 32, false);
            // a stair spiralling up a quarter of the way round, and the handrail on the roof edge
            int steps = Mathf.CeilToInt(h / 0.25f);
            for (int s = 0; s < steps; s++)
            {
                float a = 0.6f + s / (float)steps * Mathf.PI * 0.9f, y = g + s * h / steps;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r + 0.55f);
                mb.Box(Mats.Metal, new Vector3(p.x - 0.4f, y, p.y - 0.4f), new Vector3(p.x + 0.4f, y + 0.06f, p.y + 0.4f));
            }
            for (int i = 0; i < 24; i++)
            {
                float a0 = i * Mathf.PI * 2 / 24, a1 = (i + 1) * Mathf.PI * 2 / 24;
                mb.Wall(Mats.Metal, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * (r - 0.1f), c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (r - 0.1f), g + h + 1f, g + h + 1.08f, 0.06f);
            }
        }

        static void Silo(MeshBuilder mb, Vector2 c, float r, float g, float h)
        {
            Cylinder(mb, Mats.Concrete, c, r, g, g + h, 20, true);
            Cylinder(mb, Mats.ConcreteDark, c, r + 0.05f, g + h - 1.2f, g + h, 20, false);
            // the conveyor house across the top
            mb.Box(Mats.Colored(new Color(0.36f, 0.38f, 0.4f), 0.25f), new Vector3(c.x - r - 0.5f, g + h, c.y - 2f), new Vector3(c.x + r + 0.5f, g + h + 3.2f, c.y + 2f));
        }

        /// <summary>The power station chimney: tapering concrete, red and white bands at the top, service platforms, red aviation lights.</summary>
        static void Stack(MeshBuilder mb, Vector2 c, float g, float h)
        {
            float r0 = 4.4f, r1 = 2.7f;
            var red = Mats.Colored(new Color(0.75f, 0.15f, 0.12f), 0.3f);
            var white = Mats.Colored(new Color(0.92f, 0.92f, 0.9f), 0.3f);
            float bandStart = h - 18f;
            Cylinder(mb, Mats.Concrete, c, r0, g, g + bandStart, 20, false, Mathf.Lerp(r0, r1, bandStart / h));
            for (int b = 0; b < 6; b++)
            {
                float ya = bandStart + b * 3f, yb = ya + 3f;
                Cylinder(mb, b % 2 == 0 ? red : white, c, Mathf.Lerp(r0, r1, ya / h), g + ya, g + yb, 20, false, Mathf.Lerp(r0, r1, yb / h));
            }
            // the dark opening on top
            Cylinder(mb, Mats.Black, c, r1 - 0.25f, g + h - 0.5f, g + h + 0.01f, 20, true);
            foreach (float py in new[] { h * 0.45f, h - 9f, h - 1f })
            {
                float pr = Mathf.Lerp(r0, r1, py / h) + 0.9f;
                Cylinder(mb, Mats.Metal, c, pr, g + py, g + py + 0.2f, 20, true);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + 0.4f;
                    var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * pr;
                    mb.Box(Mats.RedLight, new Vector3(p.x - 0.25f, g + py + 0.2f, p.y - 0.25f), new Vector3(p.x + 0.25f, g + py + 0.7f, p.y + 0.25f));
                }
            }
        }

        // ------------------------------------------------------------------ the Spreepark Ferris wheel
        /// <summary>
        /// The Spreepark's 45 m Ferris wheel: two A-frames, a hub, two rusty rims with spokes, 36 gondolas that hang
        /// level while it turns. Abandoned, it still turns a little in the wind; tonight the storm turns it.
        /// </summary>
        public static void Extras(Transform parent, System.Func<float, float, float> ground)
        {
            root = new GameObject("Riverside (Klingenberg, Spreepark)").transform;
            root.SetParent(parent, false);
            float g = ground(WheelAt.x, WheelAt.y);
            const float R = 21f, hubY = 24f, half = 2.2f;
            var rust = Mats.Metallic(new Color(0.48f, 0.27f, 0.17f), 0.25f, 0.4f);
            var paint = Mats.Metallic(new Color(0.78f, 0.74f, 0.66f), 0.3f, 0.3f);
            var go = new GameObject("Spreepark Riesenrad");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(WheelAt.x, g, WheelAt.y);
            go.transform.rotation = Quaternion.Euler(0, 35f, 0);      // the wheel's plane faces roughly the river

            // the frame: two A-frames either side of the wheel, a cross brace, the boarding platform
            var fm = new MeshBuilder();
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * (half + 0.8f);
                foreach (float sz in new[] { -1f, 1f })
                    Strut(fm, paint, new Vector3(x, 0, sz * 12f), new Vector3(x, hubY, 0), 0.45f);
                Strut(fm, paint, new Vector3(x, 8f, -8.2f), new Vector3(x, 8f, 8.2f), 0.3f);
            }
            fm.Box(Mats.Concrete, new Vector3(-6f, -0.5f, -14f), new Vector3(6f, 0.4f, 14f));
            fm.Box(Mats.Wood, new Vector3(-3f, 0.4f, -3.5f), new Vector3(3f, 1.2f, 3.5f));
            fm.Box(paint, new Vector3(-half - 1.4f, hubY - 0.9f, -0.9f), new Vector3(half + 1.4f, hubY + 0.9f, 0.9f));
            fm.Build("Frame", go.transform, true);

            // the turning wheel
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(go.transform, false);
            wheel.localPosition = new Vector3(0, hubY, 0);
            var wm = new MeshBuilder();
            const int spokes = 36;
            foreach (float sx in new[] { -half, half })
            {
                for (int i = 0; i < spokes; i++)
                {
                    float a0 = i * Mathf.PI * 2 / spokes, a1 = (i + 1) * Mathf.PI * 2 / spokes;
                    Vector3 p0 = new Vector3(sx, Mathf.Cos(a0) * R, Mathf.Sin(a0) * R), p1 = new Vector3(sx, Mathf.Cos(a1) * R, Mathf.Sin(a1) * R);
                    Vector3 q0 = p0 * 0.86f, q1 = p1 * 0.86f; q0.x = q1.x = sx;
                    Strut(wm, rust, p0, p1, 0.35f);                    // outer rim
                    Strut(wm, rust, q0, q1, 0.22f);                    // inner rim
                    Strut(wm, rust, new Vector3(sx, 0, 0), p0, 0.12f); // spoke
                    if (i % 2 == 0) Strut(wm, rust, q0, p1, 0.1f);     // truss between the rims
                }
            }
            for (int i = 0; i < spokes; i += 3)
            {
                float a = i * Mathf.PI * 2 / spokes;
                Strut(wm, rust, new Vector3(-half, Mathf.Cos(a) * R, Mathf.Sin(a) * R), new Vector3(half, Mathf.Cos(a) * R, Mathf.Sin(a) * R), 0.12f);
            }
            wm.Box(paint, new Vector3(-half - 0.3f, -1.2f, -1.2f), new Vector3(half + 0.3f, 1.2f, 1.2f));
            wm.Build("Rims", wheel, false);

            // gondolas: hung from the rim, kept level by the turner
            var gondolas = new List<Transform>();
            var colours = new[] { new Color(0.75f, 0.2f, 0.15f), new Color(0.2f, 0.4f, 0.65f), new Color(0.85f, 0.65f, 0.15f), new Color(0.3f, 0.55f, 0.3f) };
            for (int i = 0; i < spokes; i++)
            {
                float a = i * Mathf.PI * 2 / spokes;
                var pivot = new GameObject("Gondola").transform;
                pivot.SetParent(wheel, false);
                pivot.localPosition = new Vector3(0, Mathf.Cos(a) * R, Mathf.Sin(a) * R);
                var gm = new MeshBuilder();
                var col = Mats.Colored(Color.Lerp(colours[i % colours.Length], new Color(0.45f, 0.35f, 0.3f), 0.45f), 0.2f);
                gm.Box(rust, new Vector3(-0.06f, -1.0f, -0.06f), new Vector3(0.06f, 0f, 0.06f));
                gm.Box(col, new Vector3(-1.0f, -2.6f, -0.8f), new Vector3(1.0f, -1.0f, 0.8f));
                gm.Box(col, new Vector3(-1.1f, -1.05f, -0.9f), new Vector3(1.1f, -0.9f, 0.9f));
                gm.Box(Mats.Glass, new Vector3(-1.02f, -1.9f, -0.82f), new Vector3(1.02f, -1.2f, 0.82f), 0.5f, false, false);
                gm.Build("Car", pivot, false);
                gondolas.Add(pivot);
            }
            var turner = go.AddComponent<WheelTurner>();
            turner.Wheel = wheel; turner.Gondolas = gondolas;
            Wheel = go.transform;
        }

        /// <summary>A square steel member from a to b.</summary>
        static void Strut(MeshBuilder mb, Material m, Vector3 a, Vector3 b, float w)
        {
            var saved = mb.Transform;
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            mb.Transform = saved * Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.forward : Vector3.up), Vector3.one);
            float h = d.magnitude * 0.5f;
            mb.Box(m, new Vector3(-w * 0.5f, -w * 0.5f, -h), new Vector3(w * 0.5f, w * 0.5f, h), 0.5f);
            mb.Transform = saved;
        }
    }

    /// <summary>Turns the abandoned wheel slowly (a little faster as the storm grows) and keeps its gondolas hanging level.</summary>
    public class WheelTurner : MonoBehaviour
    {
        public Transform Wheel;
        public List<Transform> Gondolas;
        float angle;
        void Update()
        {
            var gm = Gameplay.GameManager.I;
            if (gm != null && gm.Player != null && (gm.Player.transform.position - transform.position).sqrMagnitude > 1500f * 1500f) return;
            float storm = gm != null ? Mathf.Clamp01(gm.Elapsed / Gameplay.GameManager.Duration) : 0f;
            angle += Time.deltaTime * Mathf.Lerp(0.8f, 3f, storm) * (1f + 0.3f * Mathf.Sin(Time.time * 0.37f));
            Wheel.localRotation = Quaternion.Euler(angle, 0, 0);
            var inv = Quaternion.Euler(-angle, 0, 0);
            foreach (var t in Gondolas) t.localRotation = inv * Quaternion.Euler(Mathf.Sin(Time.time * 1.3f + t.GetSiblingIndex()) * 4f, 0, 0);
        }
    }
}
