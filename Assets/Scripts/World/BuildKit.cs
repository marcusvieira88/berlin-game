using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>Shared helpers for the hand-built parts of the level (houses, cellar, car park).</summary>
    public abstract class BuildKit
    {
        protected Transform root;
        protected readonly MeshBuilder shell = new MeshBuilder();   // exterior, collider
        protected readonly MeshBuilder inner = new MeshBuilder();   // interior structure, collider
        protected readonly MeshBuilder deco = new MeshBuilder();    // small details, no collider

        public Transform Root => root;

        protected void Finish()
        {
            shell.Build("Shell", root, true);
            inner.Build("Interior", root, true);
            deco.Build("Details", root, false);
        }

        // ------------------------------------------------------------------ polygons and rectangles
        /// <summary>Sutherland–Hodgman clip of a polygon against an axis-aligned rectangle.</summary>
        public static List<Vector2> Clip(List<Vector2> poly, Rect r)
        {
            var output = new List<Vector2>(poly);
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
        public static List<Rect> Subtract(Rect outer, params Rect[] holes)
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

        /// <summary>Wall from a to b with rectangular openings (x = centre distance along the wall, y = width, z = bottom, w = top).</summary>
        public static void WallWithOpenings(MeshBuilder mb, Material m, Vector2 a, Vector2 b, float y0, float y1, float thick, IList<Vector4> openings)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Vector2 dir = d / len;
            var sorted = new List<Vector4>(openings);
            sorted.Sort((p, q) => p.x.CompareTo(q.x));
            float cursor = 0;
            foreach (var o in sorted)
            {
                float s = Mathf.Clamp(o.x - o.y / 2, 0, len), e = Mathf.Clamp(o.x + o.y / 2, 0, len);
                if (e <= s) continue;
                if (s > cursor) mb.Wall(m, a + dir * cursor, a + dir * s, y0, y1, thick);
                if (o.z > y0 + 0.01f) mb.Wall(m, a + dir * s, a + dir * e, y0, o.z, thick);
                if (o.w < y1 - 0.01f) mb.Wall(m, a + dir * s, a + dir * e, o.w, y1, thick);
                cursor = Mathf.Max(cursor, e);
            }
            if (cursor < len) mb.Wall(m, a + dir * cursor, b, y0, y1, thick);
        }

        public static Vector4 Opening(float centre, float width, float bottom, float top) => new Vector4(centre, width, bottom, top);

        /// <summary>Axis-aligned wall along x (z fixed) or z (x fixed) with door openings given in absolute coordinates.</summary>
        protected void WallX(MeshBuilder mb, Material m, float z, float x0, float x1, float y0, float y1, float th, params (float centre, float width, float height)[] doors)
        {
            var o = new List<Vector4>();
            foreach (var d in doors) o.Add(Opening(d.centre - x0, d.width, y0, y0 + d.height));
            WallWithOpenings(mb, m, new Vector2(x0, z), new Vector2(x1, z), y0, y1, th, o);
        }

        protected void WallZ(MeshBuilder mb, Material m, float x, float z0, float z1, float y0, float y1, float th, params (float centre, float width, float height)[] doors)
        {
            var o = new List<Vector4>();
            foreach (var d in doors) o.Add(Opening(d.centre - z0, d.width, y0, y0 + d.height));
            WallWithOpenings(mb, m, new Vector2(x, z0), new Vector2(x, z1), y0, y1, th, o);
        }

        // ------------------------------------------------------------------ objects
        /// <summary>Hinged door. hinge = local point, along = direction the closed door spans from the hinge.</summary>
        protected Door AddDoor(Vector2 hinge, Vector2 along, float y, float width, string label, Material mat, float height = 2.1f, float openAngle = -95f)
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

        protected static void Lock(Door d, string msg) { d.Jammed = true; d.LockedMessage = msg; }

        protected GameObject Text(string text, Vector3 localPos, float yawLocal, float size, Color color)
        {
            var host = new GameObject("Sign");
            host.transform.SetParent(root, false);
            host.transform.localPosition = localPos;
            host.transform.localRotation = Quaternion.Euler(0, yawLocal, 0);
            Boat.AddLabel(host.transform, text, Vector3.zero, Quaternion.identity, size, color);
            return host;
        }

        /// <summary>A small box the player can use (onUse may be null for scenery that should still be named).</summary>
        protected GameObject Prop(string name, Vector3 min, Vector3 max, Material m, string prompt, System.Action onUse)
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

        protected Light PointLight(string name, Vector3 local, float range, float intensity, Color color, bool shadows = false)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = local;
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        protected void AddCar(MeshBuilder solid, Vector3 p, Color c, bool estate, float yaw = 0f)
        {
            var body = Mats.Colored(c, 0.75f);
            float L = estate ? 4.7f : 4.3f, W = 1.8f;
            var saved = solid.Transform;
            var savedDeco = deco.Transform;
            var m = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            solid.Transform = saved * m;
            deco.Transform = savedDeco * m;
            solid.Box(body, new Vector3(-W / 2, 0.3f, -L / 2), new Vector3(W / 2, 1.0f, L / 2));
            float cabinBack = estate ? -L / 2 + 0.2f : -L / 2 + 0.9f;
            solid.Box(Mats.Glass, new Vector3(-W / 2 + 0.1f, 1.0f, cabinBack), new Vector3(W / 2 - 0.1f, 1.45f, 0.9f));
            solid.Box(body, new Vector3(-W / 2 + 0.08f, 1.45f, cabinBack), new Vector3(W / 2 - 0.08f, 1.52f, 0.9f));
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                    deco.Wheel(Mats.Black, Mats.Metallic(new Color(0.7f, 0.71f, 0.72f), 0.8f, 0.9f), sx, sx * (W / 2 - 0.12f), sx * (W / 2 + 0.1f), 0.31f, sz * (L / 2 - 0.8f), 0.31f);
            deco.Box(Mats.LampOn, new Vector3(-W / 2 + 0.15f, 0.65f, L / 2), new Vector3(-W / 2 + 0.45f, 0.8f, L / 2 + 0.02f));
            deco.Box(Mats.LampOn, new Vector3(W / 2 - 0.45f, 0.65f, L / 2), new Vector3(W / 2 - 0.15f, 0.8f, L / 2 + 0.02f));
            solid.Transform = saved;
            deco.Transform = savedDeco;
        }
    }
}
