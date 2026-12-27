using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The police cordon just past the EDEKA, across the neck of the peninsula from the Spree to the Rummelsburger
    /// See: red-and-white barrier panels, police vans with flashing blue lights where the streets cross, and an
    /// invisible wall over the land. Walking, cycling and swimming past it are turned back (PlayerController);
    /// the bus is stopped by the wall. Only a boat gets you off Stralau.
    /// The line runs parallel to the neck (the breach channel), <see cref="Offset"/> m on its mainland side.
    /// </summary>
    public static class Cordon
    {
        public const float Offset = 52f;
        static Vector2 a, dir, west;
        static bool ready;
        public static readonly List<Vector3> Vans = new List<Vector3>();
        public static readonly List<BoxCollider> Walls = new List<BoxCollider>();
        public static int Panels;
        public static Vector3 OfficerSpot; public static float OfficerYaw;
        static float lastToast = -99f;

        /// <summary>How far past the cordon line a point is (positive = off the peninsula).</summary>
        public static float Past(Vector3 p) => ready ? Vector2.Dot(new Vector2(p.x, p.z) - a, west) - Offset : -999f;
        public static bool Beyond(Vector3 p) => Past(p) > 0f;
        /// <summary>A point on the peninsula side of the line, <paramref name="back"/> m before it, at the given position along it.</summary>
        public static Vector3 Before(Vector3 p, float back) { float d = Past(p) + back; return p - new Vector3(west.x, 0, west.y) * d; }
        public static Vector2 Along => dir;
        public static Vector2 West => west;

        public static void Turned(Gameplay.GameManager gm)
        {
            if (gm == null || Time.time - lastToast < 3.5f) return;
            lastToast = Time.time;
            string[] lines =
            {
                "POLIZEI: \"Stop! Nobody passes. Markgrafendamm is under water, the Ringbahn bridge is closed. Back!\"",
                "The barrier is chained to the next one. Behind it the police wave you back.",
                "POLIZEI: \"No way through here. The only way off Stralau now is by boat.\"",
            };
            gm.Toast(lines[Random.Range(0, lines.Length)], 3.5f);
        }

        public static void Build(WorldBuilder w, Transform root)
        {
            Vans.Clear(); Walls.Clear(); Panels = 0;
            var neck = w.Data.neck;
            if (neck == null) { ready = false; return; }
            a = new Vector2(neck.ax, neck.az);
            dir = (new Vector2(neck.bx, neck.bz) - a).normalized;
            west = new Vector2(-dir.y, dir.x);
            if (west.x > 0) west = -west;            // the mainland side is to the west
            ready = true;
            var go = new GameObject("Police cordon");
            go.transform.SetParent(root, false);

            // walk the line and find where it crosses land
            var b = w.Data.bounds;
            Vector2 o = a + west * Offset;
            var land = new List<(float t0, float t1)>();
            float? start = null;
            const float step = 2f;
            for (float t = -700f; t <= 900f; t += step)
            {
                var p = o + dir * t;
                bool inside = p.x > b.xMin + 5 && p.x < b.xMax - 5 && p.y > b.zMin + 5 && p.y < b.zMax - 5;
                bool isLand = inside && w.GroundAt(p.x, p.y) > -0.8f;
                if (isLand && start == null) start = t;
                if (!isLand && start != null) { land.Add((start.Value, t - step)); start = null; }
            }
            if (start != null) land.Add((start.Value, 900f));

            // buildings the line runs through: no panels inside them
            var polys = new List<(Rect r, List<Vector2> poly)>();
            foreach (var bd in w.Data.buildings)
            {
                var poly = WorldBuilder.Poly(bd.p);
                if (poly.Count < 3) continue;
                float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
                foreach (var q in poly) { x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.y); z1 = Mathf.Max(z1, q.y); }
                polys.Add((Rect.MinMaxRect(x0, z0, x1, z1), poly));
            }
            bool InBuilding(Vector2 p, float pad)
            {
                foreach (var (r, poly) in polys)
                {
                    if (p.x < r.xMin - pad || p.x > r.xMax + pad || p.y < r.yMin - pad || p.y > r.yMax + pad) continue;
                    if (Triangulator.PointInPolygon(p, poly)) return true;
                }
                return false;
            }

            var red = Mats.Colored(new Color(0.85f, 0.1f, 0.08f), 0.4f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.4f);
            var foot = Mats.Colored(new Color(0.18f, 0.18f, 0.18f), 0.2f);
            var mb = new MeshBuilder();
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;     // local +z along the line
            var rot = Quaternion.Euler(0, yaw, 0);

            foreach (var (t0, t1) in land)
            {
                // invisible wall over the land, reaching 25 m into the water on each side
                float s0 = t0 - 25f, s1 = t1 + 25f;
                var mid = o + dir * ((s0 + s1) * 0.5f);
                var wall = new GameObject("Cordon wall");
                wall.transform.SetParent(go.transform, false);
                wall.transform.SetPositionAndRotation(new Vector3(mid.x, 10f, mid.y), rot);
                var bc = wall.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.6f, 40f, s1 - s0);
                Walls.Add(bc);

                // barrier panels: 2 m red-and-white grids on black feet
                for (float t = t0 + 1f; t < t1 - 1f; t += 2.1f)
                {
                    var p = o + dir * t;
                    if (InBuilding(p, 0.5f)) continue;
                    float g = w.GroundAt(p.x, p.y);
                    var saved = mb.Transform;
                    mb.Transform = Matrix4x4.TRS(new Vector3(p.x, g, p.y), rot, Vector3.one);
                    mb.Box(foot, new Vector3(-0.3f, 0, -0.95f), new Vector3(0.3f, 0.08f, -0.75f));
                    mb.Box(foot, new Vector3(-0.3f, 0, 0.75f), new Vector3(0.3f, 0.08f, 0.95f));
                    mb.Box(red, new Vector3(-0.03f, 0.08f, -0.9f), new Vector3(0.03f, 1.1f, -0.85f));
                    mb.Box(red, new Vector3(-0.03f, 0.08f, 0.85f), new Vector3(0.03f, 1.1f, 0.9f));
                    for (int k = 0; k < 4; k++)
                    {
                        float z0 = -0.85f + k * 0.425f;
                        mb.Box(k % 2 == 0 ? red : white, new Vector3(-0.02f, 0.85f, z0), new Vector3(0.02f, 1.1f, z0 + 0.425f));
                    }
                    mb.Box(white, new Vector3(-0.015f, 0.2f, -0.85f), new Vector3(0.015f, 0.24f, 0.85f));
                    for (float z = -0.75f; z < 0.8f; z += 0.15f) mb.Box(white, new Vector3(-0.01f, 0.24f, z - 0.01f), new Vector3(0.01f, 0.85f, z + 0.01f));
                    mb.Transform = saved;
                    Panels++;
                }
            }
            mb.Build("Barrier panels", go.transform, false);

            // police vans where drivable streets cross the line
            var crossings = new List<Vector2>();
            foreach (var r in w.Data.roads)
            {
                if (r.area == 1 || r.bridge == 1) continue;
                bool drive = r.hw == "residential" || r.hw == "tertiary" || r.hw == "secondary" || r.hw == "primary" || r.hw == "living_street" || r.hw == "unclassified";
                bool path = r.hw == "footway" || r.hw == "path" || r.hw == "cycleway";
                if (!drive && !path) continue;
                for (int i = 0; i + 3 < r.p.Length; i += 2)
                {
                    var p0 = new Vector2(r.p[i], r.p[i + 1]); var p1 = new Vector2(r.p[i + 2], r.p[i + 3]);
                    float d0 = Vector2.Dot(p0 - a, west) - Offset, d1 = Vector2.Dot(p1 - a, west) - Offset;
                    if (d0 * d1 > 0 || Mathf.Approximately(d0, d1)) continue;
                    var x = Vector2.Lerp(p0, p1, d0 / (d0 - d1));
                    if (crossings.Exists(c => (c - x).sqrMagnitude < 18f * 18f)) continue;
                    if (w.GroundAt(x.x, x.y) < -0.5f) continue;
                    crossings.Add(x);
                    if (drive) Van(w, go.transform, x - west * 3.2f + dir * 2.5f, rot);
                    Sign(w, go.transform, x - west * 0.6f, rot);
                }
            }
            // the officer at the Alt-Stralau crossing (the one nearest the EDEKA)
            Vector2 edeka = new Vector2(-193.8f, 277.4f);
            Vector2 best = crossings.Count > 0 ? crossings[0] : o;
            foreach (var c in crossings) if ((c - edeka).sqrMagnitude < (best - edeka).sqrMagnitude) best = c;
            var spot = best - west * 1.6f - dir * 1.8f;
            OfficerSpot = new Vector3(spot.x, w.GroundAt(spot.x, spot.y), spot.y);
            OfficerYaw = Mathf.Atan2(-west.x, -west.y) * Mathf.Rad2Deg;     // facing the peninsula
            Debug.Log($"[cordon] {land.Count} land stretches, {Walls.Count} walls, {Panels} panels, {crossings.Count} crossings, {Vans.Count} vans; officer at {OfficerSpot}");
        }

        static void Van(WorldBuilder w, Transform parent, Vector2 p, Quaternion rot)
        {
            float g = w.GroundAt(p.x, p.y);
            var go = new GameObject("Police van");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(p.x, g, p.y), rot * Quaternion.Euler(0, 90f, 0));
            BuildVanBody(go.transform);
            foreach (float side in new[] { -1f, 1f })
            {
                var t = new GameObject("POLIZEI").AddComponent<TextMesh>();
                t.transform.SetParent(go.transform, false);
                t.transform.localPosition = new Vector3(side * 1.035f, 1.18f, -0.4f);
                t.transform.localRotation = Quaternion.Euler(0, side > 0 ? -90f : 90f, 0);
                t.text = "POLIZEI"; t.fontSize = 64; t.characterSize = 0.05f; t.anchor = TextAnchor.MiddleCenter;
                t.color = Color.white; t.fontStyle = FontStyle.Bold;
            }
            var l = new GameObject("Blue light").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0, 3.0f, 2f);
            l.type = LightType.Point; l.color = new Color(0.2f, 0.35f, 1f); l.range = 16f; l.shadows = LightShadows.None;
            go.AddComponent<BlueLight>().L = l;
            Vans.Add(go.transform.position);
        }

        /// <summary>
        /// A Berlin police van (a high-roof panel van): the side profile (long roof, raked windscreen, short bonnet)
        /// extruded across 2 m, silver with the blue livery band and a yellow-free Berlin blue, tinted cab and side
        /// windows, round wheels in black arches, bumpers, headlights, tail lights, mirrors, a roof light bar with two
        /// blue domes and the number plate. Front is +z.
        /// </summary>
        public static void BuildVanBody(Transform parent)
        {
            var mb = new MeshBuilder();
            var silver = Mats.Metallic(new Color(0.82f, 0.84f, 0.86f), 0.6f, 0.4f);
            var blue = Mats.Metallic(new Color(0.08f, 0.22f, 0.55f), 0.6f, 0.3f);
            var pane = Mats.Colored(new Color(0.07f, 0.09f, 0.12f), 0.92f);
            var black = Mats.Colored(new Color(0.06f, 0.06f, 0.07f), 0.3f);
            var tyre = Mats.Colored(new Color(0.05f, 0.05f, 0.05f), 0.15f);
            var rim = Mats.Metallic(new Color(0.7f, 0.72f, 0.74f), 0.5f, 0.6f);
            const float hw = 1.0f;
            // side profile (z forward, y up), counter-clockwise seen from +x
            var prof = new List<Vector2>
            {
                new Vector2(-2.75f, 0.42f), new Vector2(2.55f, 0.42f), new Vector2(2.78f, 0.55f), new Vector2(2.8f, 0.95f),
                new Vector2(2.62f, 1.18f), new Vector2(2.05f, 1.32f), new Vector2(1.45f, 2.18f), new Vector2(1.2f, 2.48f),
                new Vector2(-2.7f, 2.5f), new Vector2(-2.78f, 2.4f), new Vector2(-2.78f, 0.5f),
            };
            Extrude(mb, silver, prof, -hw, hw);
            // the blue band along the flanks and across the back, a thin blue line at the sill
            mb.Box(blue, new Vector3(-hw - 0.012f, 0.98f, -2.76f), new Vector3(hw + 0.012f, 1.38f, 2.05f), 0.5f, false, false);
            mb.Box(blue, new Vector3(-hw + 0.05f, 0.98f, -2.792f), new Vector3(hw - 0.05f, 1.38f, -2.78f));
            // cab windows: windscreen on the rake, side glass, then the windows of the passenger box
            mb.Quad(pane, new Vector3(-0.92f, 1.36f, 2.0f), new Vector3(-0.92f, 2.14f, 1.47f), new Vector3(0.92f, 2.14f, 1.47f), new Vector3(0.92f, 1.36f, 2.0f));
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * (hw + 0.006f);
                mb.Box(pane, new Vector3(Mathf.Min(x, x + sx * 0.01f) - 0.003f, 1.45f, 0.75f), new Vector3(Mathf.Max(x, x + sx * 0.01f) + 0.003f, 2.12f, 1.55f), 0.5f, false, false);
                mb.Box(pane, new Vector3(Mathf.Min(x, x + sx * 0.01f) - 0.003f, 1.55f, -2.5f), new Vector3(Mathf.Max(x, x + sx * 0.01f) + 0.003f, 2.15f, 0.45f), 0.5f, false, false);
                // door seams
                foreach (float z in new[] { 0.6f, -0.9f })
                    mb.Box(black, new Vector3(x - 0.004f, 0.5f, z - 0.01f), new Vector3(x + 0.004f, 2.3f, z + 0.01f), 0.5f, false, false);
                // mirror on a stalk
                mb.Box(black, new Vector3(sx > 0 ? hw : -hw - 0.22f, 1.6f, 1.55f), new Vector3(sx > 0 ? hw + 0.22f : -hw, 1.63f, 1.6f));
                mb.Box(black, new Vector3(sx > 0 ? hw + 0.16f : -hw - 0.3f, 1.5f, 1.52f), new Vector3(sx > 0 ? hw + 0.3f : -hw - 0.16f, 1.82f, 1.62f));
            }
            mb.Box(pane, new Vector3(-0.85f, 1.55f, -2.792f), new Vector3(-0.08f, 2.25f, -2.785f));
            mb.Box(pane, new Vector3(0.08f, 1.55f, -2.792f), new Vector3(0.85f, 2.25f, -2.785f));
            // bumpers, grille, lights, plate
            mb.Box(black, new Vector3(-hw - 0.02f, 0.4f, 2.6f), new Vector3(hw + 0.02f, 0.72f, 2.86f));
            mb.Box(black, new Vector3(-hw - 0.02f, 0.4f, -2.88f), new Vector3(hw + 0.02f, 0.7f, -2.7f));
            mb.Box(black, new Vector3(-0.55f, 0.78f, 2.79f), new Vector3(0.55f, 1.05f, 2.82f));
            foreach (float sx in new[] { -1f, 1f })
            {
                mb.Box(Mats.LampOn, new Vector3(sx * 0.62f - 0.2f, 0.9f, 2.76f), new Vector3(sx * 0.62f + 0.2f, 1.08f, 2.81f));
                mb.Box(Mats.RedLight, new Vector3(sx * 0.9f - 0.08f, 0.8f, -2.8f), new Vector3(sx * 0.9f + 0.08f, 1.5f, -2.77f));
            }
            mb.Box(Mats.PaintWhite, new Vector3(-0.26f, 0.48f, 2.865f), new Vector3(0.26f, 0.6f, 2.87f));
            mb.Box(Mats.PaintWhite, new Vector3(-0.26f, 0.75f, -2.795f), new Vector3(0.26f, 0.87f, -2.79f));
            // wheels in black arches
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in new[] { -1.85f, 1.75f })
                {
                    float x0 = sx > 0 ? hw - 0.26f : -hw + 0.02f, x1 = sx > 0 ? hw - 0.02f : -hw + 0.26f;
                    mb.CylinderX(tyre, x0, x1, 0.36f, z, 0.36f, 18);
                    mb.CylinderX(rim, sx > 0 ? x1 : x0 - 0.005f, sx > 0 ? x1 + 0.005f : x0, 0.36f, z, 0.2f, 12);
                    mb.Box(black, new Vector3(sx > 0 ? hw - 0.01f : -hw - 0.01f, 0.42f, z - 0.48f), new Vector3(sx > 0 ? hw + 0.01f : -hw + 0.01f, 0.82f, z + 0.48f), 0.5f, false, false);
                }
            // the light bar on the cab roof: a black base with two blue domes and a POLIZEI box between them
            mb.Box(black, new Vector3(-0.75f, 2.48f, 0.95f), new Vector3(0.75f, 2.56f, 1.25f));
            var dome = Mats.Emissive(new Color(0.15f, 0.35f, 1f), 3f);
            mb.Box(dome, new Vector3(-0.72f, 2.56f, 0.98f), new Vector3(-0.32f, 2.72f, 1.22f));
            mb.Box(dome, new Vector3(0.32f, 2.56f, 0.98f), new Vector3(0.72f, 2.72f, 1.22f));
            mb.Box(Mats.PaintWhite, new Vector3(-0.3f, 2.56f, 1.0f), new Vector3(0.3f, 2.68f, 1.2f));
            mb.Build("Van", parent, true);
            Gameplay.Boat.AddLabel(parent, "POLIZEI", new Vector3(0, 1.22f, 2.83f), Quaternion.Euler(0, 180f, 0), 0.03f, Color.white);
            Gameplay.Boat.AddLabel(parent, "POLIZEI", new Vector3(0, 1.22f, -2.8f), Quaternion.identity, 0.04f, Color.white);
            Gameplay.Boat.AddLabel(parent, "B-3110", new Vector3(0, 0.54f, 2.875f), Quaternion.Euler(0, 180f, 0), 0.012f, new Color(0.1f, 0.1f, 0.1f));
        }

        /// <summary>Extrudes a side profile (z, y; counter-clockwise seen from +x) between x0 and x1.</summary>
        static void Extrude(MeshBuilder mb, Material m, List<Vector2> prof, float x0, float x1)
        {
            var tri = Triangulator.Triangulate(prof);
            for (int i = 0; i + 2 < tri.Count; i += 3)
            {
                Vector2 a = prof[tri[i]], b = prof[tri[i + 1]], c = prof[tri[i + 2]];
                Vector3 A1 = new Vector3(x1, a.y, a.x), B1 = new Vector3(x1, b.y, b.x), C1 = new Vector3(x1, c.y, c.x);
                Vector3 A0 = new Vector3(x0, a.y, a.x), B0 = new Vector3(x0, b.y, b.x), C0 = new Vector3(x0, c.y, c.x);
                // pick the winding that faces outward (+x on the right side, -x on the left)
                if (Vector3.Cross(B1 - A1, C1 - A1).x > 0) { mb.Triangle(m, A1, B1, C1, Vector2.zero, Vector2.right, Vector2.up); mb.Triangle(m, A0, C0, B0, Vector2.zero, Vector2.right, Vector2.up); }
                else { mb.Triangle(m, A1, C1, B1, Vector2.zero, Vector2.right, Vector2.up); mb.Triangle(m, A0, B0, C0, Vector2.zero, Vector2.right, Vector2.up); }
            }
            int n = prof.Count;
            Vector2 cen = Vector2.zero; foreach (var p in prof) cen += p; cen /= n;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = prof[i], b = prof[(i + 1) % n];
                Vector3 a0 = new Vector3(x0, a.y, a.x), a1 = new Vector3(x1, a.y, a.x), b0 = new Vector3(x0, b.y, b.x), b1 = new Vector3(x1, b.y, b.x);
                Vector2 mid = (a + b) * 0.5f, e = b - a, out2 = new Vector2(e.y, -e.x);
                if (Vector2.Dot(out2, mid - cen) < 0) out2 = -out2;
                var outward = new Vector3(0, out2.y, out2.x);
                if (Vector3.Dot(Vector3.Cross(a1 - a0, b1 - a0), outward) > 0) mb.Quad(m, a0, a1, b1, b0, 0.5f);
                else mb.Quad(m, b0, b1, a1, a0, 0.5f);
            }
        }

        static void Sign(WorldBuilder w, Transform parent, Vector2 p, Quaternion rot)
        {
            float g = w.GroundAt(p.x, p.y);
            var go = new GameObject("Cordon sign");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(p.x, g, p.y), rot);
            var mb = new MeshBuilder();
            mb.Box(Mats.Metal, new Vector3(-0.04f, 0, -0.04f), new Vector3(0.04f, 1.9f, 0.04f));
            mb.Box(Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.3f), new Vector3(-0.07f, 1.3f, -0.6f), new Vector3(-0.04f, 2.1f, 0.6f));
            mb.Box(Mats.Colored(new Color(0.85f, 0.1f, 0.08f), 0.3f), new Vector3(-0.075f, 1.95f, -0.6f), new Vector3(-0.07f, 2.1f, 0.6f));
            mb.Build("Sign", go.transform, false);
            // readable from the peninsula side (east of the line): a TextMesh reads from its -forward side
            var t = new GameObject("Text").AddComponent<TextMesh>();
            t.transform.SetParent(go.transform, false);
            t.transform.localPosition = new Vector3(-0.08f, 1.62f, 0);
            t.transform.localRotation = Quaternion.Euler(0, 90f, 0);
            if (Vector3.Dot(t.transform.forward, new Vector3(west.x, 0, west.y)) < 0) t.transform.localRotation = Quaternion.Euler(0, -90f, 0);
            t.text = "POLIZEI · GESPERRT\nHochwasser\nkein Durchgang"; t.fontSize = 64; t.characterSize = 0.022f;
            t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.color = new Color(0.1f, 0.1f, 0.12f); t.fontStyle = FontStyle.Bold;
        }
    }

    /// <summary>Double flash of a blue police light.</summary>
    public class BlueLight : MonoBehaviour
    {
        public Light L;
        float phase;
        void Start() => phase = Random.value;
        void Update()
        {
            if (!L) return;
            float k = (Time.time * 1.4f + phase) % 1f;
            L.intensity = (k < 0.08f || (k > 0.16f && k < 0.24f)) ? 4f : 0.1f;
        }
    }
}
