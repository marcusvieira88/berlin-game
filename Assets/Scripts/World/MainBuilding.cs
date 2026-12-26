using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Alt-Stralau 13, 10245 Berlin – the building the story is about.
    ///
    /// Exterior uses the real OSM footprint (way 534907941): a compact 6-storey block with the
    /// stepped / saw-tooth corners typical of the new waterfront buildings on Stralau, white render,
    /// large anthracite-framed windows and glass balconies facing the Spree. Interior is designed:
    ///   level 5..1  flats around a central stair core (L.1 NW, L.2 NE, L.3 SW, L.4 SE, L.5 E, L.6 W)
    ///   level 0     entrance lobby (north, street side), caretaker room (W), bike room (E)
    ///   level -1    cellar with storage compartments 1–20
    ///   level -2    underground car park, ramp up to the street on the west side
    /// </summary>
    public class MainBuilding
    {
        readonly Transform root;
        readonly List<Vector2> P = new List<Vector2>();
        readonly MeshBuilder shell = new MeshBuilder();
        readonly MeshBuilder inner = new MeshBuilder();
        readonly MeshBuilder deco = new MeshBuilder();
        readonly Rect stairHole = Rect.MinMaxRect(-3f, -1.8f, 0f, 3f);

        public Vector3 PlayerSpawnLocal = new Vector3(4.2f, 0, 8.6f);
        public float PlayerSpawnYaw = 200f;
        public Transform Root => root;

        public MainBuilding(Transform parent, WorldData data)
        {
            var go = new GameObject("Alt-Stralau 13");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Site.Rotation;
            root = go.transform;
            for (int i = 0; i + 1 < data.main.p.Length; i += 2)
                P.Add(Site.ToLocal2(new Vector3(data.main.p[i], 0, data.main.p[i + 1])));
            if (Triangulator.SignedArea(P) < 0) P.Reverse();
        }

        static float Y(int level) => Site.LevelY(level);
        static float G => Site.GroundY;

        public void Build()
        {
            BuildForecourt();
            for (int l = 0; l <= Site.UpperFloors; l++) BuildFacadeLevel(l);
            BuildRoof();
            for (int l = -2; l <= Site.UpperFloors; l++) BuildCore(l);
            for (int l = 0; l <= Site.UpperFloors; l++) BuildFlatsLevel(l);
            BuildCellar();
            BuildGarage();
            BuildRamp();
            BuildStoryObjects();

            shell.Build("Shell", root, true);
            inner.Build("Interior", root, true);
            deco.Build("Details", root, false);
        }

        // =====================================================================================
        // geometry helpers
        // =====================================================================================

        /// <summary>Sutherland–Hodgman clip of the footprint against an axis-aligned rectangle.</summary>
        static List<Vector2> Clip(List<Vector2> poly, Rect r)
        {
            List<Vector2> output = new List<Vector2>(poly);
            for (int e = 0; e < 4; e++)
            {
                var input = output;
                output = new List<Vector2>();
                if (input.Count == 0) break;
                for (int i = 0; i < input.Count; i++)
                {
                    Vector2 cur = input[i], prev = input[(i + input.Count - 1) % input.Count];
                    bool cin = Inside(cur, r, e), pin = Inside(prev, r, e);
                    if (cin)
                    {
                        if (!pin) output.Add(Intersect(prev, cur, r, e));
                        output.Add(cur);
                    }
                    else if (pin) output.Add(Intersect(prev, cur, r, e));
                }
            }
            return output;
        }

        static bool Inside(Vector2 p, Rect r, int e) => e switch
        {
            0 => p.x >= r.xMin, 1 => p.x <= r.xMax, 2 => p.y >= r.yMin, _ => p.y <= r.yMax
        };

        static Vector2 Intersect(Vector2 a, Vector2 b, Rect r, int e)
        {
            float t = e switch
            {
                0 => (r.xMin - a.x) / (b.x - a.x),
                1 => (r.xMax - a.x) / (b.x - a.x),
                2 => (r.yMin - a.y) / (b.y - a.y),
                _ => (r.yMax - a.y) / (b.y - a.y)
            };
            return Vector2.Lerp(a, b, t);
        }

        /// <summary>Splits rectangle 'outer' into rectangles that avoid all 'holes'.</summary>
        static List<Rect> Subtract(Rect outer, params Rect[] holes)
        {
            var xs = new List<float> { outer.xMin, outer.xMax };
            var zs = new List<float> { outer.yMin, outer.yMax };
            foreach (var h in holes)
            {
                if (h.xMin > outer.xMin && h.xMin < outer.xMax) xs.Add(h.xMin);
                if (h.xMax > outer.xMin && h.xMax < outer.xMax) xs.Add(h.xMax);
                if (h.yMin > outer.yMin && h.yMin < outer.yMax) zs.Add(h.yMin);
                if (h.yMax > outer.yMin && h.yMax < outer.yMax) zs.Add(h.yMax);
            }
            xs.Sort(); zs.Sort();
            var result = new List<Rect>();
            for (int j = 0; j + 1 < zs.Count; j++)
            {
                Rect? run = null;
                for (int i = 0; i + 1 < xs.Count; i++)
                {
                    var cell = Rect.MinMaxRect(xs[i], zs[j], xs[i + 1], zs[j + 1]);
                    bool blocked = false;
                    foreach (var h in holes) if (h.Contains(cell.center)) { blocked = true; break; }
                    if (blocked || cell.width < 1e-4f || cell.height < 1e-4f)
                    {
                        if (run.HasValue) { result.Add(run.Value); run = null; }
                        continue;
                    }
                    run = run.HasValue ? Rect.MinMaxRect(run.Value.xMin, cell.yMin, cell.xMax, cell.yMax) : cell;
                }
                if (run.HasValue) result.Add(run.Value);
            }
            return result;
        }

        Rect FootprintBounds()
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in P) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.y); z1 = Mathf.Max(z1, p.y); }
            return Rect.MinMaxRect(x0 - 1, z0 - 1, x1 + 1, z1 + 1);
        }

        /// <summary>Floor slab with the footprint outline, optional stair opening.</summary>
        void FootprintSlab(MeshBuilder mb, Material top, float y, bool hole, bool ceiling = true)
        {
            var cells = hole ? Subtract(FootprintBounds(), stairHole) : new List<Rect> { FootprintBounds() };
            foreach (var c in cells)
            {
                var piece = Clip(P, c);
                if (piece.Count < 3 || Mathf.Abs(Triangulator.SignedArea(piece)) < 0.01f) continue;
                mb.Polygon(top, piece, y, true, 0.5f);
                if (ceiling) mb.Polygon(Mats.PlasterInner, piece, y - 0.25f, false, 0.5f);
            }
            if (hole)
            {
                // edges of the stair opening
                mb.Box(Mats.Concrete, new Vector3(stairHole.xMin, y - 0.25f, stairHole.yMin - 0.01f), new Vector3(stairHole.xMax, y, stairHole.yMin));
            }
        }

        /// <summary>Wall from a to b with rectangular openings (centre distance along the wall, width, bottom, top).</summary>
        static void WallWithOpenings(MeshBuilder mb, Material m, Vector2 a, Vector2 b, float y0, float y1, float thick,
                                     IList<Vector4> openings)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            Vector2 dir = d / len;
            var sorted = new List<Vector4>(openings);
            sorted.Sort((p, q) => p.x.CompareTo(q.x));
            float cursor = 0;
            foreach (var o in sorted)
            {
                float s = Mathf.Clamp(o.x - o.y / 2, 0, len), e = Mathf.Clamp(o.x + o.y / 2, 0, len);
                if (s > cursor) mb.Wall(m, a + dir * cursor, a + dir * s, y0, y1, thick);
                if (o.z > y0 + 0.01f) mb.Wall(m, a + dir * s, a + dir * e, y0, y0 + o.z - y0 + 0, thick); // below opening
                if (o.w < y1 - 0.01f) mb.Wall(m, a + dir * s, a + dir * e, o.w, y1, thick);               // above opening
                cursor = Mathf.Max(cursor, e);
            }
            if (cursor < len) mb.Wall(m, a + dir * cursor, b, y0, y1, thick);
        }

        static Vector4 Opening(float centre, float width, float bottom, float top) => new Vector4(centre, width, bottom, top);

        /// <summary>Hinged door in an opening. hinge = local point, along = direction the door spans.</summary>
        Door AddDoor(Vector2 hinge, Vector2 along, float y, float width, string label, Material mat, float height = 2.1f, float openAngle = -95f)
        {
            var frame = new GameObject("Door " + label);
            frame.transform.SetParent(root, false);
            frame.transform.localPosition = new Vector3(hinge.x, y, hinge.y);
            frame.transform.localRotation = Quaternion.Euler(0, -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, 0);
            var pivot = new GameObject("Pivot");
            pivot.transform.SetParent(frame.transform, false);
            var mb = new MeshBuilder();
            mb.Box(mat, new Vector3(0.02f, 0.01f, -0.025f), new Vector3(width - 0.02f, height, 0.025f));
            mb.Box(Mats.Metal, new Vector3(width - 0.15f, 1.0f, -0.07f), new Vector3(width - 0.08f, 1.05f, 0.07f));
            var panel = mb.Build("Panel", pivot.transform, true);
            panel.isStatic = false;
            var door = pivot.AddComponent<Door>();
            door.Label = label;
            door.OpenAngle = openAngle;
            return door;
        }

        GameObject Text(string text, Vector3 localPos, float yawLocal, float size, Color color)
        {
            var host = new GameObject("Sign");
            host.transform.SetParent(root, false);
            host.transform.localPosition = localPos;
            host.transform.localRotation = Quaternion.Euler(0, yawLocal, 0);
            Boat.AddLabel(host.transform, text, Vector3.zero, Quaternion.identity, size, color);
            return host;
        }

        /// <summary>A small object the player can use; returns its GameObject.</summary>
        GameObject Prop(string name, Vector3 min, Vector3 max, Material m, string prompt, System.Action onUse)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var mb = new MeshBuilder();
            mb.Box(m, min, max);
            var built = mb.Build("Mesh", go.transform, true);
            built.isStatic = false;
            if (onUse != null)
            {
                var it = built.AddComponent<Interactable>();
                it.Prompt = () => prompt;
                it.OnUse = onUse;
            }
            return go;
        }

        // =====================================================================================
        // exterior
        // =====================================================================================

        void BuildForecourt()
        {
            var opening = Rect.MinMaxRect(Site.Trench.xMin, Site.RampBottomZ, Site.Trench.xMax, Site.RampTopZ);
            foreach (var r in Subtract(Site.Slab, stairHole, opening))
            {
                // skip the part directly under the building – the ground-floor slab covers it
                shell.Box(Mats.Sidewalk, new Vector3(r.xMin, G - 0.35f, r.yMin), new Vector3(r.xMax, G - 0.03f, r.yMax), 0.5f);
            }
        }

        void BuildFacadeLevel(int level)
        {
            float y0 = Y(level), y1 = Y(level + 1);
            bool ground = level == 0;
            int n = P.Count;
            // the street door sits in the edge whose midpoint is furthest north (local +z)
            int doorEdge = 0;
            float best = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                var mid = (P[i] + P[(i + 1) % n]) * 0.5f;
                float len = (P[(i + 1) % n] - P[i]).magnitude;
                if (len > 4f && mid.y > best) { best = mid.y; doorEdge = i; }
            }

            for (int i = 0; i < n; i++)
            {
                Vector2 a = P[i], b = P[(i + 1) % n];
                float len = (b - a).magnitude;
                Vector2 dir = (b - a) / len;
                Vector2 outward = new Vector2(dir.y, -dir.x); // CCW polygon → outside on the right
                var openings = new List<Vector4>();
                if (len >= 1.5f)
                {
                    int count = Mathf.Max(1, Mathf.FloorToInt(len / 2.5f));
                    float bay = len / count;
                    float w = Mathf.Min(1.45f, bay - 0.55f);
                    for (int k = 0; k < count; k++)
                    {
                        float c = bay * (k + 0.5f);
                        if (ground && i == doorEdge && Mathf.Abs(c - len / 2) < bay * 0.6f) continue;
                        float sill = ground ? 0.9f : 0.35f;
                        openings.Add(Opening(c, w, y0 + sill, y0 + 2.55f));
                    }
                }
                if (ground && i == doorEdge) openings.Add(Opening(len / 2, 2.0f, y0, y0 + 2.5f));
                WallWithOpenings(shell, Mats.Plaster, a, b, y0, y1, 0.3f, openings);

                foreach (var o in openings)
                {
                    if (ground && i == doorEdge && Mathf.Abs(o.x - len / 2) < 0.01f) continue;
                    Vector2 c = a + dir * o.x;
                    Vector2 h = dir * (o.y / 2);
                    // glass pane + anthracite frame
                    shell.Wall(Mats.Glass, c - h, c + h, o.z, o.w, 0.04f);
                    deco.Wall(Mats.Anthracite, c - h - outward * 0.12f, c + h - outward * 0.12f, o.z - 0.06f, o.z, 0.08f);
                    deco.Wall(Mats.Anthracite, c - h - outward * 0.12f, c + h - outward * 0.12f, o.w, o.w + 0.06f, 0.08f);
                    deco.Wall(Mats.Anthracite, c - h, c - h + dir * 0.06f, o.z, o.w, 0.12f);
                    deco.Wall(Mats.Anthracite, c + h - dir * 0.06f, c + h, o.z, o.w, 0.12f);
                    // interior window sill
                    deco.Wall(Mats.PaintWhite, c - h - outward * 0.2f, c + h - outward * 0.2f, o.z - 0.03f, o.z, 0.15f);
                }

                // anthracite plinth and slab bands
                if (ground) deco.Wall(Mats.Anthracite, a + outward * 0.17f, b + outward * 0.17f, G - 0.3f, G + 0.45f, 0.06f);
                deco.Wall(Mats.ConcreteDark, a + outward * 0.16f, b + outward * 0.16f, y0 - 0.12f, y0 + 0.05f, 0.04f);

                // balconies with glass balustrades on the Spree side (local -z), upper floors only
                if (!ground && outward.y < -0.6f && len > 3.2f)
                {
                    Vector2 a2 = a + dir * 0.3f, b2 = b - dir * 0.3f;
                    Vector2 o1 = outward * 1.6f;
                    var slab = new List<Vector2> { a2, a2 + o1, b2 + o1, b2 };
                    if (Triangulator.SignedArea(slab) < 0) slab.Reverse();
                    shell.Polygon(Mats.Concrete, slab, y0 - 0.02f, true, 0.5f);
                    shell.Polygon(Mats.Concrete, slab, y0 - 0.22f, false, 0.5f);
                    shell.Wall(Mats.ConcreteDark, a2 + o1, b2 + o1, y0 - 0.22f, y0 - 0.02f, 0.08f);
                    shell.Wall(Mats.BalconyGlass, a2 + o1 * 0.97f, b2 + o1 * 0.97f, y0, y0 + 1.0f, 0.03f);
                    shell.Wall(Mats.Metal, a2 + o1 * 0.97f, b2 + o1 * 0.97f, y0 + 1.0f, y0 + 1.06f, 0.06f);
                    shell.Wall(Mats.BalconyGlass, a2, a2 + o1, y0, y0 + 1.0f, 0.03f);
                    shell.Wall(Mats.BalconyGlass, b2, b2 + o1, y0, y0 + 1.0f, 0.03f);
                }
            }

            // floor of this level (with stair opening), ceiling below is drawn by the slab itself
            FootprintSlab(shell, level == 0 ? Mats.Tiles : Mats.Parquet, y0, true, level > 0);
            if (level == 0)
            {
                // house number and street sign next to the entrance
                var a = P[doorEdge]; var b = P[(doorEdge + 1) % n];
                var dir = (b - a).normalized;
                var outward = new Vector2(dir.y, -dir.x);
                var pos = (a + b) * 0.5f + dir * 1.7f + outward * 0.2f;
                float yaw = -Mathf.Atan2(outward.y, outward.x) * Mathf.Rad2Deg + 90f;
                Text("13", new Vector3(pos.x, G + 2.9f, pos.y), yaw + 180f, 0.09f, new Color(0.15f, 0.15f, 0.15f));
                Text("Alt-Stralau", new Vector3(pos.x, G + 2.6f, pos.y), yaw + 180f, 0.04f, new Color(0.15f, 0.15f, 0.15f));
                var hinge = (a + b) * 0.5f - dir * 1.0f;
                var d = AddDoor(hinge, dir, G, 2.0f, "front door", Mats.Glass, 2.45f, 90f);
                d.Toggle(); // left open – the residents ran
            }
        }

        void BuildRoof()
        {
            float top = Y(Site.UpperFloors + 1);
            shell.Polygon(Mats.Roof, P, top, true, 0.3f);
            shell.Polygon(Mats.PlasterInner, P, top - 0.25f, false, 0.5f);
            for (int i = 0; i < P.Count; i++)
                shell.Wall(Mats.Plaster, P[i], P[(i + 1) % P.Count], top, top + 0.9f, 0.3f);
            // roof plant / stair housing
            shell.Box(Mats.Plaster, new Vector3(-3.2f, top, -3.2f), new Vector3(2.8f, top + 2.6f, 3.2f));
            shell.Box(Mats.Metal, new Vector3(4f, top, 4f), new Vector3(6.5f, top + 1.4f, 6f));
        }

        // =====================================================================================
        // stair core (all levels)
        // =====================================================================================

        void BuildCore(int level)
        {
            float y0 = Y(level), y1 = Y(level + 1) - 0.25f;
            bool underground = level < 0;
            var wallM = underground ? Mats.Concrete : Mats.PlasterInner;

            // stairwell walls; door opening at the west wall, z ∈ [-3,-1.8]
            WallWithOpenings(inner, wallM, new Vector2(-3, -3), new Vector2(-3, 3), y0, y1 + 0.25f, 0.2f, new[] { Opening(0.6f, 1.1f, y0, y0 + 2.15f) });
            inner.Wall(wallM, new Vector2(-3, 3), new Vector2(2.6f, 3), y0, y1 + 0.25f, 0.2f);
            inner.Wall(wallM, new Vector2(-3, -3), new Vector2(2.6f, -3), y0, y1 + 0.25f, 0.2f);
            inner.Wall(wallM, new Vector2(0, -3), new Vector2(0, 3), y0, y1 + 0.25f, 0.2f);
            // lift shaft and services: closed box east of the stairs
            WallWithOpenings(inner, wallM, new Vector2(2.6f, -3), new Vector2(2.6f, 3), y0, y1 + 0.25f, 0.2f, new Vector4[0]);
            inner.Wall(wallM, new Vector2(0, -0.4f), new Vector2(2.6f, -0.4f), y0, y1 + 0.25f, 0.15f);
            // lift doors (brushed steel, closed)
            deco.Box(Mats.Metal, new Vector3(2.7f, y0, -2.4f), new Vector3(2.74f, y0 + 2.1f, -1.0f));
            deco.Box(Mats.Black, new Vector3(2.7f, y0 + 1.0f, -0.85f), new Vector3(2.76f, y0 + 1.25f, -0.7f));

            var sd = AddDoor(new Vector2(-3, -2.95f), new Vector2(0, 1), y0, 1.1f, "stairwell door", underground ? Mats.Metal : Mats.DoorWood, 2.1f, -100f);
            _ = sd;
            Text(level < 0 ? $"{level}" : level == 0 ? "EG" : $"{level}. OG", new Vector3(-3.12f, y0 + 2.4f, -2.4f), 90f, 0.035f, new Color(0.1f, 0.1f, 0.1f));

            // emergency light per landing
            var light = new GameObject("Emergency light").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = new Vector3(-1.5f, y0 + 2.1f, -2.5f);
            light.type = LightType.Point;
            light.range = 6f;
            light.intensity = underground ? 0.35f : 0.25f;
            light.color = new Color(0.85f, 1f, 0.9f);
            light.shadows = LightShadows.None;
            deco.Box(Mats.ExitSign, new Vector3(-3.15f, y0 + 2.2f, -2.1f), new Vector3(-3.1f, y0 + 2.35f, -1.75f));

            if (level >= Site.UpperFloors) return; // no stairs above the top floor

            // flight 1: lane x[-3,-1.55], from z=-1.8 up to z=1.2 (half storey)
            const int steps = 10;
            float rise = Site.FloorH / 2 / steps, run = 3.0f / steps;
            for (int i = 0; i < steps; i++)
            {
                float z0 = -1.8f + i * run, top = y0 + (i + 1) * rise;
                inner.Box(Mats.Concrete, new Vector3(-2.9f, top - 0.32f, z0), new Vector3(-1.58f, top, z0 + run + 0.01f));
            }
            // mid landing
            inner.Box(Mats.Concrete, new Vector3(-2.9f, y0 + 1.5f - 0.25f, 1.2f), new Vector3(-0.1f, y0 + 1.5f, 2.9f));
            // flight 2: lane x[-1.45,0], from z=1.2 back to z=-1.8 (full storey)
            for (int i = 0; i < steps; i++)
            {
                float z1 = 1.2f - i * run, top = y0 + 1.5f + (i + 1) * rise;
                inner.Box(Mats.Concrete, new Vector3(-1.42f, top - 0.32f, z1 - run - 0.01f), new Vector3(-0.1f, top, z1));
            }
            // central divider wall between the flights
            inner.Wall(wallM, new Vector2(-1.5f, -1.8f), new Vector2(-1.5f, 1.2f), y0, y1 + 0.25f + 1.2f, 0.1f);
            // handrail on the divider
            deco.Wall(Mats.Metal, new Vector2(-1.6f, -1.8f), new Vector2(-1.6f, 1.2f), y0 + 1.0f, y0 + 1.05f, 0.04f);
        }

        // =====================================================================================
        // flats (levels 0..5)
        // =====================================================================================

        enum Region { NW, NE, SW, SE, E, W }
        static readonly Vector2[] RegionCentre = { new Vector2(-6f, 8.2f), new Vector2(6f, 8.2f), new Vector2(-5f, -10.5f), new Vector2(4.5f, -10.5f), new Vector2(7.8f, 0f), new Vector2(-7.6f, 0f) };

        float ToShell(Vector2 from, Vector2 dir) => Triangulator.RayToPolygon(from, dir, P, 6f) - 0.1f;

        void BuildFlatsLevel(int level)
        {
            float y0 = Y(level), y1 = Y(level + 1) - 0.25f;
            bool eg = level == 0;
            var m = Mats.PlasterInner;
            const float th = 0.14f, dh = 2.12f;

            // hallway walls with flat doors
            if (eg)
                WallWithOpenings(inner, m, new Vector2(-5, 5), new Vector2(5, 5), y0, y1, th, new[] { Opening(5f, 4.2f, y0, y0 + 2.6f) });
            else
                WallWithOpenings(inner, m, new Vector2(-5, 5), new Vector2(5, 5), y0, y1, th, new[] { Opening(2.5f, 1.0f, y0, y0 + dh), Opening(7.5f, 1.0f, y0, y0 + dh) });
            WallWithOpenings(inner, m, new Vector2(-5, -5), new Vector2(5, -5), y0, y1, th, new[] { Opening(2.5f, 1.0f, y0, y0 + dh), Opening(7.5f, 1.0f, y0, y0 + dh) });
            WallWithOpenings(inner, m, new Vector2(5, -5), new Vector2(5, 5), y0, y1, th, new[] { Opening(6.5f, 1.0f, y0, y0 + dh) });
            WallWithOpenings(inner, m, new Vector2(-5, -5), new Vector2(-5, 5), y0, y1, th, new[] { Opening(6.5f, 1.0f, y0, y0 + dh) });

            // walls out to the facade separating the six regions
            void Radial(Vector2 from, Vector2 dir)
            {
                float len = ToShell(from, dir);
                inner.Wall(m, from, from + dir * len, y0, y1, th);
            }
            Radial(new Vector2(5, 5), Vector2.right);
            Radial(new Vector2(-5, 5), Vector2.left);
            Radial(new Vector2(5, -5), Vector2.right);
            Radial(new Vector2(-5, -5), Vector2.left);
            Radial(new Vector2(0, -5), Vector2.down);
            if (!eg) Radial(new Vector2(0, 5), Vector2.up);

            // hallway ceiling lamp (off – no power)
            deco.Box(Mats.PaintWhite, new Vector3(3.5f, y1 - 0.06f, -0.3f), new Vector3(4.1f, y1, 0.3f));

            // doors
            Door D(Region r, string label)
            {
                switch (r)
                {
                    case Region.NW: return AddDoor(new Vector2(-3.0f, 5), Vector2.right, y0, 1.0f, label, Mats.DoorWood, dh, 95f);
                    case Region.NE: return AddDoor(new Vector2(2.0f, 5), Vector2.right, y0, 1.0f, label, Mats.DoorWood, dh, 95f);
                    case Region.SW: return AddDoor(new Vector2(-3.0f, -5), Vector2.right, y0, 1.0f, label, Mats.DoorWood, dh, -95f);
                    case Region.SE: return AddDoor(new Vector2(2.0f, -5), Vector2.right, y0, 1.0f, label, Mats.DoorWood, dh, -95f);
                    case Region.E: return AddDoor(new Vector2(5, 1.0f), Vector2.up, y0, 1.0f, label, Mats.DoorWood, dh, -95f);
                    default: return AddDoor(new Vector2(-5, 1.0f), Vector2.up, y0, 1.0f, label, Mats.DoorWood, dh, 95f);
                }
            }

            if (eg)
            {
                // ground floor: lobby north (no door), caretaker W, bikes E, two flats south
                var care = D(Region.W, "caretaker's room");
                _ = care;
                D(Region.E, "bike room");
                Lock(D(Region.SW, "flat 0.3"), "Flat 0.3 is locked. Nobody answers.");
                Lock(D(Region.SE, "flat 0.4"), "Flat 0.4 is locked.");
                Text("Hausmeister", new Vector3(-4.92f, y0 + 2.3f, 1.5f), -90f, 0.03f, new Color(0.1f, 0.1f, 0.1f));
                Text("Fahrräder", new Vector3(4.92f, y0 + 2.3f, 1.5f), 90f, 0.03f, new Color(0.1f, 0.1f, 0.1f));
                FurnishBikeRoom(y0);
                FurnishCaretaker(y0);
                FurnishFlat(Region.SW, y0, level, true);
                FurnishFlat(Region.SE, y0, level, false);
                return;
            }

            for (int r = 0; r < 6; r++)
            {
                var region = (Region)r;
                string label = $"flat {level}.{r + 1}";
                var door = D(region, label);
                Text($"{level}.{r + 1}", DoorLabelPos(region, y0), DoorLabelYaw(region), 0.025f, new Color(0.15f, 0.15f, 0.15f));
                bool open = (level == 3 && region == Region.NE) || (level + r) % 3 == 0;
                if (level == 5 && region == Region.NW)
                {
                    door.KeyItem = "key51";
                    door.LockedMessage = "Flat 5.1, J. Krüger. Locked. The spare key should be in the caretaker's key box downstairs.";
                    open = true;
                }
                else if (level == 4 && region == Region.NW) Lock(door, Story.NeighbourNote4);
                else if (level == 2 && region == Region.NE) Lock(door, Story.NeighbourNote2);
                else if (!open) Lock(door, $"Flat {level}.{r + 1} is locked. You knock. Nothing.");
                if (level == 3 && region == Region.NE) door.Toggle();
                bool story = (level == 3 && region == Region.NE) || (level == 5 && region == Region.NW);
                if (!story) FurnishFlat(region, y0, level, open);
            }
        }

        static void Lock(Door d, string msg) { d.Jammed = true; d.LockedMessage = msg; }

        static Vector3 DoorLabelPos(Region r, float y0) => r switch
        {
            Region.NW => new Vector3(-1.7f, y0 + 1.6f, 4.92f),
            Region.NE => new Vector3(3.3f, y0 + 1.6f, 4.92f),
            Region.SW => new Vector3(-1.7f, y0 + 1.6f, -4.92f),
            Region.SE => new Vector3(3.3f, y0 + 1.6f, -4.92f),
            Region.E => new Vector3(4.92f, y0 + 1.6f, 2.3f),
            _ => new Vector3(-4.92f, y0 + 1.6f, 2.3f)
        };

        static float DoorLabelYaw(Region r) => r switch
        {
            Region.NW or Region.NE => 0f,
            Region.SW or Region.SE => 180f,
            Region.E => 90f,
            _ => -90f
        };

        bool InFootprint(Vector2 p, float margin = 0.25f)
        {
            if (!Triangulator.PointInPolygon(p, P)) return false;
            foreach (var d in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                if (!Triangulator.PointInPolygon(p + d * margin, P)) return false;
            return true;
        }

        void Furn(Material m, Vector2 c, Vector2 size, float y0, float h, float yOff = 0)
        {
            Vector2 a = c - size / 2, b = c + size / 2;
            if (!InFootprint(a) || !InFootprint(b) || !InFootprint(new Vector2(a.x, b.y)) || !InFootprint(new Vector2(b.x, a.y))) return;
            inner.Box(m, new Vector3(a.x, y0 + yOff, a.y), new Vector3(b.x, y0 + yOff + h, b.y));
        }

        void FurnishFlat(Region r, float y0, int level, bool open)
        {
            Vector2 c = RegionCentre[(int)r];
            var rng = new System.Random(level * 17 + (int)r * 5);
            Color[] sofa = { new Color(0.35f, 0.38f, 0.42f), new Color(0.55f, 0.25f, 0.2f), new Color(0.2f, 0.32f, 0.28f), new Color(0.6f, 0.55f, 0.45f) };
            var sofaM = Mats.Fabric(sofa[rng.Next(sofa.Length)]);
            bool north = r == Region.NW || r == Region.NE;
            bool south = r == Region.SW || r == Region.SE;
            if (north || south)
            {
                float s = north ? 1 : -1;     // "away from the hallway door"
                Furn(sofaM, c + new Vector2(0, 1.8f * s), new Vector2(2.2f, 0.9f), y0, 0.8f);
                Furn(Mats.Wood, c + new Vector2(0, 0.4f * s), new Vector2(1.1f, 0.6f), y0, 0.45f);
                Furn(Mats.Black, c + new Vector2(0, -1.5f * s), new Vector2(1.4f, 0.12f), y0, 0.7f, 0.5f);
                Furn(Mats.Wood, c + new Vector2(0, -1.5f * s), new Vector2(1.6f, 0.45f), y0, 0.5f);
                Furn(Mats.Wood, c + new Vector2(2.6f, 0.2f * s), new Vector2(1.2f, 0.9f), y0, 0.75f);
            }
            else
            {
                Furn(Mats.Fabric(new Color(0.7f, 0.7f, 0.68f)), c + new Vector2(0, -2.5f), new Vector2(1.6f, 2.0f), y0, 0.5f); // bed
                Furn(Mats.Wood, c + new Vector2(0.4f, 3.9f), new Vector2(1.6f, 0.6f), y0, 2.0f);                              // wardrobe
            }
            if (!open && rng.NextDouble() < 0.5)
                Furn(Mats.Fabric(new Color(0.3f, 0.2f, 0.15f)), c + new Vector2(0.5f, 0.3f), new Vector2(0.6f, 0.4f), y0, 0.6f); // suitcase
        }

        void FurnishBikeRoom(float y0)
        {
            var rng = new System.Random(3);
            for (int i = 0; i < 5; i++)
            {
                float z = -3.5f + i * 1.4f;
                var col = Mats.Colored(new Color((float)rng.NextDouble(), (float)rng.NextDouble() * 0.6f, (float)rng.NextDouble() * 0.5f), 0.5f);
                Furn(col, new Vector2(8.2f, z), new Vector2(1.7f, 0.08f), y0, 0.08f, 0.85f);
                Furn(Mats.Black, new Vector2(7.6f, z), new Vector2(0.05f, 0.65f), y0, 0.65f);
                Furn(Mats.Black, new Vector2(8.8f, z), new Vector2(0.05f, 0.65f), y0, 0.65f);
            }
        }

        void FurnishCaretaker(float y0)
        {
            Furn(Mats.Wood, new Vector2(-7.5f, -3.2f), new Vector2(1.6f, 0.8f), y0, 0.75f);     // desk
            Furn(Mats.Metal, new Vector2(-9.3f, -1.5f), new Vector2(0.6f, 1.6f), y0, 1.9f);     // shelf
            Furn(Mats.Fabric(new Color(0.2f, 0.2f, 0.25f)), new Vector2(-7.5f, -2.3f), new Vector2(0.5f, 0.5f), y0, 0.5f);
        }

        // =====================================================================================
        // cellar (level -1)
        // =====================================================================================

        void BasementShell(int level, Material floor, IList<Vector4> westOpenings)
        {
            float y0 = Y(level), y1 = level == -1 ? G - 0.35f : Y(level + 1) - 0.25f;
            var b = Site.Basement;
            var m = Mats.Concrete;
            float top = level == -1 ? G - 0.03f : y1 + 0.25f;
            inner.Wall(m, new Vector2(b.xMin, b.yMin), new Vector2(b.xMax, b.yMin), y0, top, 0.3f);
            inner.Wall(m, new Vector2(b.xMin, b.yMax), new Vector2(b.xMax, b.yMax), y0, top, 0.3f);
            inner.Wall(m, new Vector2(b.xMax, b.yMin), new Vector2(b.xMax, b.yMax), y0, top, 0.3f);
            WallWithOpenings(inner, m, new Vector2(b.xMin, b.yMin), new Vector2(b.xMin, b.yMax), y0, top, 0.3f, westOpenings);
            // floor slab (with stair hole except at the bottom level)
            var cells = level == -2 ? new List<Rect> { b } : Subtract(b, stairHole);
            foreach (var c in cells)
                inner.Box(floor, new Vector3(c.xMin, y0 - 0.25f, c.yMin), new Vector3(c.xMax, y0, c.yMax), 0.5f);
            // pillars on a 6 m grid
            for (float x = -12f; x <= 12f; x += 6f)
                for (float z = -12f; z <= 12f; z += 6f)
                {
                    if (x > -6 && x < 6 && z > -6 && z < 6) continue;
                    inner.Box(Mats.ConcreteDark, new Vector3(x - 0.25f, y0, z - 0.25f), new Vector3(x + 0.25f, top, z + 0.25f));
                }
        }

        void BuildCellar()
        {
            float y0 = Y(-1);
            BasementShell(-1, Mats.Concrete, new Vector4[0]);
            var meshM = Mats.Mesh;
            // two rows of storage compartments (Kellerabteile), 3 m wide
            for (int row = 0; row < 2; row++)
            {
                float zf = row == 0 ? 10.5f : -10.5f, zb = row == 0 ? 16.85f : -16.85f;
                for (int k = 0; k < 10; k++)
                {
                    int nr = row * 10 + k + 1;
                    float x0 = -16.6f + k * 3.1f, x1 = x0 + 3.1f;
                    // side mesh walls
                    inner.Wall(meshM, new Vector2(x1, zf), new Vector2(x1, zb), y0, y0 + 2.3f, 0.03f);
                    if (k == 0) inner.Wall(meshM, new Vector2(x0, zf), new Vector2(x0, zb), y0, y0 + 2.3f, 0.03f);
                    // front with door opening
                    float dc = (x0 + x1) / 2;
                    WallWithOpenings(inner, meshM, new Vector2(x0, zf), new Vector2(x1, zf), y0, y0 + 2.3f, 0.03f, new[] { Opening(dc - x0, 1.0f, y0, y0 + 2.0f) });
                    deco.Box(Mats.Metal, new Vector3(x0, y0 + 2.28f, Mathf.Min(zf, zb)), new Vector3(x1, y0 + 2.32f, Mathf.Max(zf, zb)));
                    var door = AddDoor(new Vector2(dc - 0.5f, zf), Vector2.right, y0, 1.0f, $"compartment {nr}", meshM, 2.0f, row == 0 ? 95f : -95f);
                    Text($"{nr}", new Vector3(dc, y0 + 2.15f, zf + (row == 0 ? -0.05f : 0.05f)), row == 0 ? 0f : 180f, 0.035f, Color.white);
                    if (nr == 9)
                    {
                        door.Jammed = true;
                        door.LockedMessage = "Compartment 9 – Krüger. A 4-digit combination padlock holds the door shut.";
                        AddPadlock(door, new Vector3(dc + 0.45f, y0 + 1.05f, zf - 0.08f));
                        // the metal box with the boat key
                        float zc = (zf + zb) / 2;
                        Prop("Boat box", new Vector3(dc - 0.4f, y0, zc + 1.2f), new Vector3(dc + 0.4f, y0 + 0.5f, zc + 1.8f), Mats.HullRed, "Open the metal box", () =>
                        {
                            var gm = GameManager.I;
                            if (gm.Has("boatkey")) { gm.Toast("Empty now. Just a tide table and an old sandwich."); return; }
                            gm.Give("boatkey", "Boat key SPREEPERLE");
                            gm.Give("lifejacket", "Life jacket");
                            gm.SetObjective("Get to the jetty behind the building (Spree side) and find the SPREEPERLE.", gm.BoatPoint, "SPREEPERLE");
                            gm.ShowNote("Inside the box: a floating key fob that says SPREEPERLE, a life jacket and a soggy tide table.\n\nNow run.");
                        });
                        deco.Box(Mats.Colored(new Color(0.9f, 0.4f, 0.05f)), new Vector3(dc + 0.6f, y0, zc - 1.5f), new Vector3(dc + 1.2f, y0 + 1.2f, zc - 1.1f));
                    }
                    else if (k % 2 == 0 || nr % 3 == 0)
                    {
                        // junk: boxes, an old bike
                        float zc = (zf + zb) / 2;
                        inner.Box(Mats.Colored(new Color(0.55f, 0.45f, 0.32f), 0.05f), new Vector3(x0 + 0.3f, y0, zc), new Vector3(x0 + 1.1f, y0 + 0.6f, zc + 0.8f));
                        inner.Box(Mats.Colored(new Color(0.5f, 0.42f, 0.3f), 0.05f), new Vector3(x0 + 0.35f, y0 + 0.6f, zc + 0.1f), new Vector3(x0 + 1.0f, y0 + 1.0f, zc + 0.7f));
                        inner.Box(Mats.Metal, new Vector3(x1 - 1.0f, y0, zc - 1.5f), new Vector3(x1 - 0.4f, y0 + 1.8f, zc + 1.5f));
                    }
                }
            }
            Text("KELLER  -1", new Vector3(-3.12f, y0 + 1.8f, -0.8f), 90f, 0.05f, new Color(0.9f, 0.9f, 0.9f));
        }

        void AddPadlock(Door door, Vector3 pos)
        {
            var go = Prop("Padlock", pos - new Vector3(0.06f, 0.08f, 0.03f), pos + new Vector3(0.06f, 0.08f, 0.03f), Mats.PaintYellow, "Padlock: enter code", null);
            var it = go.GetComponentInChildren<MeshCollider>().gameObject.AddComponent<Interactable>();
            it.Prompt = () => "Padlock: enter the 4-digit code";
            it.OnUse = () =>
            {
                var gm = GameManager.I;
                gm.OpenKeypad(code =>
                {
                    if (code == "1487")
                    {
                        gm.CloseKeypad();
                        gm.Toast("Click. The padlock opens.");
                        Audio.Sfx.Play(Audio.Sfx.Pickup, pos);
                        door.Jammed = false;
                        door.Toggle();
                        go.SetActive(false);
                    }
                    else
                    {
                        gm.Toast("Wrong code.");
                        Audio.Sfx.Play(Audio.Sfx.Locked, pos);
                    }
                });
            };
        }

        // =====================================================================================
        // underground car park (level -2)
        // =====================================================================================

        void BuildGarage()
        {
            float y0 = Y(-2);
            BasementShell(-2, Mats.GarageFloor, new[] { Opening(17f - 12f + 4.5f, 9f, y0, y0 + 2.5f) });
            var rng = new System.Random(14);
            Color[] carCols = { new Color(0.1f, 0.1f, 0.12f), new Color(0.75f, 0.75f, 0.78f), new Color(0.55f, 0.08f, 0.08f), new Color(0.9f, 0.9f, 0.9f), new Color(0.2f, 0.25f, 0.35f) };
            for (int row = 0; row < 2; row++)
            {
                float zWall = row == 0 ? 16.85f : -16.85f, zFront = row == 0 ? 11.4f : -11.4f;
                for (int k = 0; k < 12; k++)
                {
                    int nr = row * 12 + k + 1;
                    float x0 = -16.6f + k * 2.6f, x1 = x0 + 2.6f, xc = (x0 + x1) / 2;
                    // painted lines
                    deco.Box(Mats.PaintWhite, new Vector3(x1 - 0.06f, y0 + 0.005f, Mathf.Min(zWall, zFront)), new Vector3(x1 + 0.06f, y0 + 0.015f, Mathf.Max(zWall, zFront)));
                    // number on the wall
                    float zt = zWall + (row == 0 ? -0.17f : 0.17f);
                    Text($"{nr}", new Vector3(xc, y0 + 2.0f, zt), row == 0 ? 0f : 180f, 0.07f, new Color(0.95f, 0.8f, 0.1f));
                    bool kruger = nr == 14;
                    if (kruger)
                    {
                        var sign = Prop("Parking sign 14", new Vector3(xc - 0.6f, y0 + 1.25f, zt - 0.02f), new Vector3(xc + 0.6f, y0 + 1.6f, zt + 0.02f), Mats.PaintWhite, "Read the sign", () =>
                        {
                            var gm = GameManager.I;
                            gm.ShowNote(Story.ParkingSign);
                            if (gm.Is("letter") && !gm.Is("space")) { gm.Flag("space"); gm.UpdateCodeObjective(); }
                            else if (!gm.Is("space")) gm.Flag("space");
                        });
                        _ = sign;
                        Text("14 · J. KRÜGER", new Vector3(xc, y0 + 1.42f, zt + (row == 0 ? -0.03f : 0.03f)), row == 0 ? 0f : 180f, 0.022f, new Color(0.1f, 0.1f, 0.1f));
                    }
                    if (kruger || rng.NextDouble() < 0.55)
                    {
                        var col = kruger ? new Color(0.15f, 0.25f, 0.55f) : carCols[rng.Next(carCols.Length)];
                        float zc = (zWall + zFront) / 2 + (row == 0 ? 0.2f : -0.2f);
                        AddCar(new Vector3(xc, y0, zc), col, kruger);
                    }
                }
            }
            // direction arrows and the exit sign towards the ramp
            Text("<< AUSFAHRT", new Vector3(-16.83f, y0 + 2.2f, -1.5f), -90f, 0.05f, new Color(0.1f, 0.9f, 0.3f));
            Text("TIEFGARAGE  -2", new Vector3(-3.12f, y0 + 1.8f, -0.8f), 90f, 0.05f, new Color(0.95f, 0.8f, 0.1f));
            for (float x = -14; x < 12; x += 5)
                deco.Box(Mats.PaintWhite, new Vector3(x, y0 + 0.005f, -7.2f), new Vector3(x + 2.2f, y0 + 0.015f, -6.9f));
        }

        void AddCar(Vector3 p, Color c, bool estate)
        {
            var body = Mats.Colored(c, 0.75f);
            float L = estate ? 4.7f : 4.3f, W = 1.8f;
            inner.Box(body, new Vector3(p.x - W / 2, p.y + 0.3f, p.z - L / 2), new Vector3(p.x + W / 2, p.y + 1.0f, p.z + L / 2));
            float cabinBack = estate ? -L / 2 + 0.2f : -L / 2 + 0.9f;
            inner.Box(Mats.Glass, new Vector3(p.x - W / 2 + 0.1f, p.y + 1.0f, p.z + cabinBack), new Vector3(p.x + W / 2 - 0.1f, p.y + 1.45f, p.z + 0.9f));
            inner.Box(body, new Vector3(p.x - W / 2 + 0.08f, p.y + 1.45f, p.z + cabinBack), new Vector3(p.x + W / 2 - 0.08f, p.y + 1.52f, p.z + 0.9f));
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                    deco.Box(Mats.Black, new Vector3(p.x + sx * W / 2 - 0.12f, p.y, p.z + sz * (L / 2 - 0.8f) - 0.33f), new Vector3(p.x + sx * W / 2 + 0.12f, p.y + 0.62f, p.z + sz * (L / 2 - 0.8f) + 0.33f));
        }

        void BuildRamp()
        {
            var t = Site.Trench;
            float yb = Y(-2);
            var m = Mats.Concrete;
            // flat bottom section (garage level), opening east into the garage
            inner.Box(Mats.GarageFloor, new Vector3(t.xMin, yb - 0.25f, t.yMin), new Vector3(t.xMax + 0.15f, yb, Site.RampBottomZ));
            // ramp up to street level
            float cx = (t.xMin + t.xMax) / 2;
            inner.Ramp(Mats.Asphalt, new Vector3(cx, yb, Site.RampBottomZ), new Vector3(cx, G - 0.03f, Site.RampTopZ), t.width, 0.3f);
            // trench walls (+1 m parapet above ground around the opening)
            inner.Wall(m, new Vector2(t.xMin, t.yMin), new Vector2(t.xMin, Site.RampTopZ), yb, G + 1.0f, 0.3f);
            inner.Wall(m, new Vector2(t.xMax, Site.Basement.yMax), new Vector2(t.xMax, Site.RampTopZ), yb, G + 1.0f, 0.3f);
            inner.Wall(m, new Vector2(t.xMax, Site.RampBottomZ), new Vector2(t.xMax, Site.Basement.yMax), G - 0.03f, G + 1.0f, 0.3f);
            inner.Wall(m, new Vector2(t.xMin, t.yMin), new Vector2(t.xMax, t.yMin), yb, G, 0.3f);
            inner.Wall(m, new Vector2(t.xMin, Site.RampBottomZ), new Vector2(t.xMax, Site.RampBottomZ), G - 0.35f, G + 1.0f, 0.3f);
            // ceiling over the flat bottom section (underside of the forecourt) is provided by the forecourt slab
            Text("TIEFGARAGE", new Vector3(cx, G + 2.8f, Site.RampTopZ + 0.2f), 180f, 0.06f, Color.white);
            shell.Box(Mats.Anthracite, new Vector3(t.xMin - 0.2f, G + 2.4f, Site.RampTopZ - 0.1f), new Vector3(t.xMax + 0.2f, G + 3.2f, Site.RampTopZ + 0.1f));
            shell.Box(Mats.Anthracite, new Vector3(t.xMin - 0.2f, G - 0.03f, Site.RampTopZ - 0.1f), new Vector3(t.xMin + 0.05f, G + 2.4f, Site.RampTopZ + 0.1f));
            shell.Box(Mats.Anthracite, new Vector3(t.xMax - 0.05f, G - 0.03f, Site.RampTopZ - 0.1f), new Vector3(t.xMax + 0.2f, G + 2.4f, Site.RampTopZ + 0.1f));
        }

        // =====================================================================================
        // story objects
        // =====================================================================================

        void BuildStoryObjects()
        {
            var gm0 = GameManager.I;
            _ = gm0;
            // ---- player's flat 3.2 (NE) ---------------------------------------------------
            float y3 = Y(3);
            Vector2 c = RegionCentre[(int)Region.NE];
            inner.Box(Mats.PaintWhite, new Vector3(0.15f, y3, 6.2f), new Vector3(0.8f, y3 + 0.9f, 10.2f));            // kitchen run
            inner.Box(Mats.Anthracite, new Vector3(0.12f, y3 + 0.88f, 6.15f), new Vector3(0.83f, y3 + 0.92f, 10.25f));
            inner.Box(Mats.Wood, new Vector3(1.8f, y3, 12.2f), new Vector3(3.2f, y3 + 0.75f, 13.2f));                   // dining table (bay window)
            inner.Box(Mats.Fabric(new Color(0.35f, 0.38f, 0.42f)), new Vector3(5.2f, y3, 9.5f), new Vector3(7.4f, y3 + 0.8f, 10.3f));
            inner.Box(Mats.Wood, new Vector3(5.7f, y3, 8.0f), new Vector3(6.8f, y3 + 0.45f, 8.6f));
            inner.Box(Mats.Wood, new Vector3(5.4f, y3, 5.4f), new Vector3(7.0f, y3 + 0.5f, 5.9f));
            inner.Box(Mats.Black, new Vector3(5.6f, y3 + 0.5f, 5.6f), new Vector3(6.8f, y3 + 1.2f, 5.7f));
            Prop("Phone", new Vector3(0.35f, y3 + 0.92f, 8.0f), new Vector3(0.55f, y3 + 0.95f, 8.3f), Mats.Black, "Check your phone (1 voicemail)", () =>
            {
                var gm = GameManager.I;
                gm.ShowNote(Story.Voicemail);
                if (!gm.Is("voicemail"))
                {
                    gm.Flag("voicemail");
                    gm.SetObjective("Get the spare key for flat 5.1 from the caretaker's key box (ground floor, west side).");
                }
            });
            deco.Box(Mats.LampOn, new Vector3(0.37f, y3 + 0.951f, 8.02f), new Vector3(0.53f, y3 + 0.955f, 8.28f));
            Prop("Fridge", new Vector3(0.15f, y3, 10.3f), new Vector3(0.85f, y3 + 1.9f, 11.0f), Mats.PaintWhite, "Read the note on the fridge", () => GameManager.I.ShowNote(Story.FridgeNote));
            Prop("Radio", new Vector3(2.3f, y3 + 0.75f, 12.5f), new Vector3(2.7f, y3 + 0.95f, 12.7f), Mats.Colored(new Color(0.5f, 0.3f, 0.15f)), "Listen to the radio", () =>
            {
                var gm = GameManager.I;
                string last = "RADIO: static...";
                foreach (var r in Story.Radio) if (gm.Elapsed >= r.time) last = r.text;
                gm.Say(last, 9f);
            });
            PlayerSpawnLocal = new Vector3(3.6f, y3, 7.6f);
            PlayerSpawnYaw = -90f + Site.Yaw;
            var sofaLight = new GameObject("Window light").AddComponent<Light>();
            sofaLight.transform.SetParent(root, false);
            sofaLight.transform.localPosition = new Vector3(3.5f, y3 + 2.4f, 9f);
            sofaLight.type = LightType.Point; sofaLight.range = 9; sofaLight.intensity = 0.55f;
            sofaLight.color = new Color(1f, 0.85f, 0.7f);

            // ---- caretaker's room: key box ------------------------------------------------
            float y0 = Y(0);
            Prop("Key box", new Vector3(-8.3f, y0 + 1.2f, 4.8f), new Vector3(-7.3f, y0 + 1.9f, 4.92f), Mats.Metal, "Open the key box", () =>
            {
                var gm = GameManager.I;
                if (gm.Has("key51")) { gm.Toast("Dozens of hooks. You already have Krüger's key."); return; }
                gm.Give("key51", "Spare key flat 5.1");
                gm.SetObjective("Search Jonas Krüger's flat 5.1 (5th floor, north-west).");
            });
            Text("SCHLÜSSEL", new Vector3(-7.8f, y0 + 2.0f, 4.80f), 0f, 0.02f, new Color(0.1f, 0.1f, 0.1f));

            // ---- lobby: mailboxes and the lift sign -----------------------------------------
            Prop("Mailboxes", new Vector3(-4.6f, y0 + 0.9f, 5.08f), new Vector3(-2.4f, y0 + 1.7f, 5.4f), Mats.Anthracite, "Look at the mailboxes", () => GameManager.I.ShowNote(Story.Mailboxes));
            Prop("Lift sign", new Vector3(2.76f, y0 + 1.3f, -2.2f), new Vector3(2.8f, y0 + 1.6f, -1.3f), Mats.Paper, "Read the sign on the lift", () => GameManager.I.ShowNote(Story.ElevatorSign));

            // ---- Krüger's flat 5.1 (NW) ------------------------------------------------------
            float y5 = Y(5);
            Prop("Desk", new Vector3(-8.6f, y5, 8.8f), new Vector3(-7.2f, y5 + 0.75f, 10.0f), Mats.Wood, null, null);
            Prop("Letter", new Vector3(-8.1f, y5 + 0.75f, 9.2f), new Vector3(-7.7f, y5 + 0.77f, 9.5f), Mats.Paper, "Read the note on the desk", () =>
            {
                var gm = GameManager.I;
                gm.ShowNote(Story.KruegerLetter);
                if (!gm.Is("letter")) { gm.Flag("letter"); gm.UpdateCodeObjective(); }
            });
            Prop("Photo", new Vector3(-8.0f, y5 + 1.3f, 5.08f), new Vector3(-7.2f, y5 + 1.9f, 5.12f), Mats.Colored(new Color(0.3f, 0.45f, 0.6f)), "Look at the framed photo", () =>
            {
                var gm = GameManager.I;
                gm.ShowNote(Story.BoatPhoto);
                if (!gm.Is("year")) { gm.Flag("year"); if (gm.Is("letter")) gm.UpdateCodeObjective(); }
            });
            inner.Box(Mats.Fabric(new Color(0.2f, 0.3f, 0.5f)), new Vector3(-6.5f, y5, 9.6f), new Vector3(-4.3f, y5 + 0.8f, 10.4f));   // sofa
            deco.Box(Mats.Colored(new Color(0.9f, 0.4f, 0.05f)), new Vector3(-3.2f, y5, 9.8f), new Vector3(-2.6f, y5 + 0.9f, 10.3f));  // life ring stand
            deco.Box(Mats.PaintWhite, new Vector3(-1.9f, y5, 12.5f), new Vector3(-0.6f, y5 + 0.4f, 13.2f));                            // fenders
            var deskLight = new GameObject("Daylight").AddComponent<Light>();
            deskLight.transform.SetParent(root, false);
            deskLight.transform.localPosition = new Vector3(-7f, y5 + 2.4f, 8.5f);
            deskLight.type = LightType.Point; deskLight.range = 8; deskLight.intensity = 0.5f;
            deskLight.color = new Color(0.85f, 0.9f, 1f);
        }
    }
}
