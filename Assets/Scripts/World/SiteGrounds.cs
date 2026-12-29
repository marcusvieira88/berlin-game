using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The grounds of Alt-Stralau 13–15, as seen from the street and from above: a mown lawn all round the three
    /// white houses (on top of the shared garage), paved paths to the doors, clipped hedges, a few small
    /// round-crowned trees and shrubs, and a low (about 1 m) anthracite double-bar mesh fence round the whole
    /// property on all four sides, with gates to Alt-Stralau, to the two garage driveways and to the Uferweg.
    /// Built in the local frame of house 13 (x along the street, z towards Alt-Stralau).
    /// </summary>
    public static class SiteGrounds
    {
        // the fenced property (local frame of house 13)
        public static readonly Rect Property = Rect.MinMaxRect(-25.2f, -19.6f, 98.6f, 35.6f);
        /// <summary>On the 13-15 property (world position), with a small margin.</summary>
        public static bool InPropertyWorld(Vector3 world) => Site.InRect(world, Property, 1.5f);
        const float FenceH = 1.03f;

        // paved paths (centre lines, from the OSM footways inside the property, adjusted to the doors and ramps)
        static readonly Vector2[][] Paths =
        {
            // along the street side, just inside the fence
            new[] { new Vector2(-25.2f, 34.6f), new Vector2(98.6f, 34.6f) },
            // no. 13: front door → round the planters → the driveway next to the Einfahrt
            new[] { new Vector2(4.9f, 11.75f), new Vector2(6.8f, 19.1f), new Vector2(8.3f, 22.6f), new Vector2(8.7f, 27.4f), new Vector2(14.5f, 27.6f), new Vector2(14.5f, 34.6f) },
            new[] { new Vector2(6.8f, 19.1f), new Vector2(2.8f, 17.5f), new Vector2(-1.1f, 17.4f), new Vector2(-5.1f, 18.1f), new Vector2(-12.6f, 20.1f), new Vector2(-16.9f, 18.9f), new Vector2(-21.5f, 22f), new Vector2(-22.5f, 34.6f) },
            // between the houses
            new[] { new Vector2(6.8f, 19.1f), new Vector2(11.8f, 18.2f), new Vector2(15.4f, 13.1f), new Vector2(20.4f, 12.8f), new Vector2(28.6f, 18.6f), new Vector2(32.6f, 18.6f), new Vector2(37.6f, 14.9f), new Vector2(43.0f, 14.5f), new Vector2(49.6f, 18.2f), new Vector2(53.8f, 18.0f), new Vector2(60f, 19f), new Vector2(68f, 16.5f), new Vector2(76f, 18.5f), new Vector2(86.6f, 8.9f) },
            // no. 14: front door → Alt-Stralau
            new[] { new Vector2(46.1f, 9.9f), new Vector2(43.0f, 14.5f), new Vector2(41.2f, 24.5f), new Vector2(41.2f, 34.6f) },
            // no. 15: front door → Alt-Stralau (east of the Ausfahrt)
            new[] { new Vector2(86.6f, 8.9f), new Vector2(90f, 13f), new Vector2(90f, 34.6f) },
            // the Ausfahrt driveway
            new[] { new Vector2(58f, 27.6f), new Vector2(58f, 34.6f) },
            // garden doors → the Uferweg gates
            new[] { new Vector2(-0.65f, -13.7f), new Vector2(-0.65f, -19.6f) },
            new[] { new Vector2(40.57f, -15.6f), new Vector2(40.57f, -19.6f) },
            new[] { new Vector2(81.1f, -16.6f), new Vector2(81.1f, -19.6f) },
            // along the Uferweg side, linking the garden gates
            new[] { new Vector2(-24f, -18.2f), new Vector2(97.5f, -18.2f) },
        };
        const float PathHalf = 1.15f;

        // fully paved areas: garage driveways, planters and bike stands in front of every house, terraces at the garden doors
        static IEnumerable<Rect> PavedAreas()
        {
            yield return Rect.MinMaxRect(11f, 27.0f, 18.5f, 35.6f);     // Einfahrt
            yield return Rect.MinMaxRect(54.5f, 27.0f, 62f, 35.6f);     // Ausfahrt
            foreach (var h in Site.Houses)
            {
                float ox = h.origin.x, oz = h.origin.y;
                yield return Rect.MinMaxRect(ox + 5.3f, oz + 16.8f, ox + 14.8f, oz + 19.3f);
                yield return Rect.MinMaxRect(ox - 4.2f, oz - 16.6f, ox + 2.9f, oz - 13.5f);
            }
        }

        // gaps in the fence: (side, from, to). side 0 = street (z max), 1 = Uferweg (z min), 2 = west, 3 = east
        static readonly (int side, float a, float b)[] Gates =
        {
            (0, -24.0f, -21.0f), (0, 11.2f, 18.3f), (0, 40.0f, 42.4f), (0, 54.7f, 61.8f), (0, 88.8f, 91.2f),
            (1, -1.85f, 0.55f), (1, 39.37f, 41.77f), (1, 79.9f, 82.3f), (1, 96.0f, 98.0f),
            (2, 32.4f, 35.4f), (2, -18.8f, -16.6f),
            (3, 29.0f, 32.0f),
        };

        public static void Build(Transform root, MeshBuilder solid, MeshBuilder deco, List<Vector2> footprint)
        {
            float g = Site.GroundY;
            float yLawn = g - 0.015f;
            var lawn = Mats.Colored(new Color(0.34f, 0.5f, 0.22f), 0.03f);
            var lawn2 = Mats.Colored(new Color(0.37f, 0.53f, 0.24f), 0.03f);
            var hedge = Mats.Colored(new Color(0.17f, 0.31f, 0.15f), 0.05f);
            var paved = new List<Rect>(PavedAreas());

            var houses = new List<Vector2[]>();
            foreach (var h in Site.Houses)
            {
                var poly = new Vector2[footprint.Count];
                for (int i = 0; i < poly.Length; i++) poly[i] = footprint[i] + h.origin;
                houses.Add(poly);
            }

            bool NearHouse(Vector2 p, float m)
            {
                foreach (var poly in houses)
                {
                    if (Inside(poly, p)) return true;
                    for (int i = 0; i < poly.Length; i++)
                        if (SegDist(p, poly[i], poly[(i + 1) % poly.Length]) < m) return true;
                }
                return false;
            }
            bool OnPath(Vector2 p, float m)
            {
                foreach (var path in Paths)
                    for (int i = 0; i + 1 < path.Length; i++)
                        if (SegDist(p, path[i], path[i + 1]) < PathHalf + m) return true;
                foreach (var r in paved) if (Site.InRect(p, r, m)) return true;
                return false;
            }
            bool InRamp(Vector2 p, float m)
            {
                foreach (var r in Site.Ramps) if (Site.InRect(p, r.lane, m)) return true;
                return false;
            }
            bool IsLawn(Vector2 p) => Site.InRect(p, Property, -0.25f) && !NearHouse(p, 0.6f) && !OnPath(p, 0f) && !InRamp(p, 0.45f);

            // ---- lawn: 0.5 m cells merged into runs along x
            const float C = 0.5f;
            int nx = Mathf.CeilToInt(Property.width / C), nz = Mathf.CeilToInt(Property.height / C);
            int cells = 0;
            for (int j = 0; j < nz; j++)
            {
                float z0 = Property.yMin + j * C, z1 = z0 + C;
                int i = 0;
                while (i < nx)
                {
                    if (!IsLawn(new Vector2(Property.xMin + (i + 0.5f) * C, z0 + C / 2))) { i++; continue; }
                    int s = i;
                    while (i < nx && IsLawn(new Vector2(Property.xMin + (i + 0.5f) * C, z0 + C / 2))) i++;
                    float x0 = Property.xMin + s * C, x1 = Property.xMin + i * C;
                    var m = ((j / 4) % 2 == 0) ? lawn : lawn2;    // faint mowing stripes
                    deco.Quad(m, new Vector3(x0, yLawn, z0), new Vector3(x0, yLawn, z1), new Vector3(x1, yLawn, z1), new Vector3(x1, yLawn, z0), 0.5f);
                    cells += i - s;
                }
            }

            // ---- the fence round the property, with gates
            var corners = new[]
            {
                new Vector2(Property.xMax, Property.yMax), new Vector2(Property.xMin, Property.yMax),   // street side, east → west
                new Vector2(Property.xMin, Property.yMin), new Vector2(Property.xMax, Property.yMin),   // Uferweg side, west → east
            };
            int pieces = 0;
            void Run(int side, Vector2 a, Vector2 b)
            {
                // along-coordinate of a point on this side
                float Coord(Vector2 p) => side <= 1 ? p.x : p.y;
                float ca = Coord(a), cb = Coord(b);
                float lo = Mathf.Min(ca, cb), hi = Mathf.Max(ca, cb);
                var gaps = new List<(float, float)>();
                foreach (var gt in Gates) if (gt.side == side) gaps.Add((gt.a, gt.b));
                gaps.Sort((p, q) => p.Item1.CompareTo(q.Item1));
                float cur = lo;
                Vector2 At(float c) => side <= 1 ? new Vector2(c, a.y) : new Vector2(a.x, c);
                foreach (var (ga, gb) in gaps)
                {
                    if (gb <= cur || ga >= hi) continue;
                    if (ga > cur) { Fence(root, solid, deco, At(cur), At(ga)); pieces++; }
                    GatePosts(solid, At(ga), At(gb));
                    cur = gb;
                }
                if (cur < hi) { Fence(root, solid, deco, At(cur), At(hi)); pieces++; }
            }
            Run(0, corners[1], corners[0]);
            Run(1, corners[2], corners[3]);
            Run(2, corners[2], corners[1]);
            Run(3, corners[3], corners[0]);

            // ---- clipped hedges just inside the fence on the Uferweg side and the two ends, broken at the gates
            int hedges = 0;
            void HedgeRun(Vector2 a, Vector2 b, float h)
            {
                float len = (b - a).magnitude;
                Vector2 d = (b - a) / len;
                float t = 0;
                while (t < len)
                {
                    float s = t;
                    while (t < len && IsLawn(a + d * t)) t += 0.5f;
                    if (t - s > 2.5f) { solid.Wall(hedge, a + d * s, a + d * (t - 0.4f), g, g + h, 0.7f); hedges++; }
                    t += 0.5f;
                }
            }
            HedgeRun(new Vector2(Property.xMin + 0.8f, Property.yMin + 0.65f), new Vector2(Property.xMax - 0.8f, Property.yMin + 0.65f), 0.95f);
            HedgeRun(new Vector2(Property.xMin + 0.65f, Property.yMin + 2f), new Vector2(Property.xMin + 0.65f, Property.yMax - 2.4f), 1.1f);
            HedgeRun(new Vector2(Property.xMax - 0.65f, Property.yMin + 2f), new Vector2(Property.xMax - 0.65f, Property.yMax - 2.4f), 1.1f);
            // low box hedges framing the terraces at the garden doors
            foreach (var h in Site.Houses)
            {
                float ox = h.origin.x, oz = h.origin.y;
                solid.Wall(hedge, new Vector2(ox - 4.6f, oz - 13.6f), new Vector2(ox - 4.6f, oz - 16.8f), g, g + 0.7f, 0.55f);
                solid.Wall(hedge, new Vector2(ox + 3.3f, oz - 13.6f), new Vector2(ox + 3.3f, oz - 16.8f), g, g + 0.7f, 0.55f);
                hedges += 2;
            }

            // ---- small round-crowned trees and shrubs on the lawn
            var rng = new System.Random(1315);
            var trunk = Mats.Trunk;
            int trees = 0, shrubs = 0;
            var placed = new List<Vector2>();
            for (float z = Property.yMin + 3f; z < Property.yMax - 2f; z += 6.5f)
                for (float x = Property.xMin + 3f; x < Property.xMax - 2f; x += 7.5f)
                {
                    var p = new Vector2(x + (float)rng.NextDouble() * 3f - 1.5f, z + (float)rng.NextDouble() * 3f - 1.5f);
                    if (!IsLawn(p) || NearHouse(p, 3.2f) || OnPath(p, 1.6f) || InRamp(p, 2f)) continue;
                    bool crowded = false;
                    foreach (var q in placed) if ((q - p).sqrMagnitude < 64f) crowded = true;
                    if (crowded || rng.NextDouble() < 0.35) continue;
                    placed.Add(p);
                    float s = 0.8f + (float)rng.NextDouble() * 0.4f;
                    float th = 1.9f * s;
                    deco.Box(trunk, new Vector3(p.x - 0.09f, g, p.y - 0.09f), new Vector3(p.x + 0.09f, g + th + 0.3f, p.y + 0.09f));
                    WorldBuilder.Blob(deco, Mats.Leaves(trees % 3), new Vector3(p.x, g + th + 1.1f * s, p.y), new Vector3(1.5f, 1.35f, 1.5f) * s);
                    trees++;
                }
            // shrubs along the house walls and by the fence
            for (int k = 0; k < 400 && shrubs < 46; k++)
            {
                var p = new Vector2(Mathf.Lerp(Property.xMin, Property.xMax, (float)rng.NextDouble()), Mathf.Lerp(Property.yMin, Property.yMax, (float)rng.NextDouble()));
                bool byWall = NearHouse(p, 2.4f);
                bool byFence = !Site.InRect(p, Property, -2.2f);
                if ((!byWall && !byFence) || !IsLawn(p) || OnPath(p, 0.6f) || InRamp(p, 1f)) continue;
                float r = 0.45f + (float)rng.NextDouble() * 0.45f;
                WorldBuilder.Blob(deco, Mats.Leaves(k % 3 + 1), new Vector3(p.x, g + r * 0.75f, p.y), new Vector3(r * 1.3f, r, r * 1.3f));
                shrubs++;
            }

            Debug.Log($"[grounds] Alt-Stralau 13–15: {cells * C * C:0} m² lawn, {pieces} fence runs, {Gates.Length} gates, {hedges} hedges, {trees} trees, {shrubs} shrubs");
        }

        /// <summary>A straight run of 1 m double-bar mesh: posts every 2.5 m, the mesh panel both ways round, and a collider.</summary>
        static void Fence(Transform root, MeshBuilder solid, MeshBuilder deco, Vector2 a, Vector2 b)
        {
            float g = Site.GroundY;
            float len = (b - a).magnitude;
            if (len < 0.3f) return;
            Vector2 d = (b - a) / len;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.5f));
            var post = Mats.Anthracite;
            for (int i = 0; i <= n; i++)
            {
                var p = a + d * (len * i / n);
                solid.Box(post, new Vector3(p.x - 0.03f, g - 0.03f, p.y - 0.03f), new Vector3(p.x + 0.03f, g + FenceH + 0.05f, p.y + 0.03f));
            }
            Vector3 A0 = new Vector3(a.x, g + 0.04f, a.y), B0 = new Vector3(b.x, g + 0.04f, b.y);
            Vector3 A1 = A0 + Vector3.up * FenceH, B1 = B0 + Vector3.up * FenceH;
            var m = Mats.BarFence;
            deco.Quad(m, A0, A1, B1, B0, new Vector2(0, 0), new Vector2(0, 1), new Vector2(len, 1), new Vector2(len, 0));
            deco.Quad(m, B0, B1, A1, A0, new Vector2(len, 0), new Vector2(len, 1), new Vector2(0, 1), new Vector2(0, 0));

            // invisible collider: nobody walks through it; go round by a gate or jump it
            var go = new GameObject("Fence");
            go.transform.SetParent(root, false);
            var mid = (a + b) / 2;
            go.transform.localPosition = new Vector3(mid.x, g + FenceColliders.Height / 2, mid.y);
            go.transform.localRotation = Quaternion.Euler(0, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 0);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(len, FenceColliders.Height, 0.08f);   // low enough to jump over
        }

        /// <summary>Two stouter posts either side of a gate opening.</summary>
        static void GatePosts(MeshBuilder solid, Vector2 a, Vector2 b)
        {
            float g = Site.GroundY;
            var post = Mats.Anthracite;
            foreach (var p in new[] { a, b })
                solid.Box(post, new Vector3(p.x - 0.05f, g - 0.03f, p.y - 0.05f), new Vector3(p.x + 0.05f, g + FenceH + 0.12f, p.y + 0.05f));
        }

        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            return c;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (a + ab * t - p).magnitude;
        }
    }
}
