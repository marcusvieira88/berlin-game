using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The real places on the Stralau peninsula from OpenStreetMap: cafés and the bakery (signs, awnings and
    /// tables at their facade), kitas (sign and fenced play yard), playgrounds (sandpit, swings, slide,
    /// climbing frame, seesaw), sports pitches, memorials and the sailing school.
    /// </summary>
    public class Places
    {
        readonly WorldBuilder world;
        readonly MeshBuilder solid = new MeshBuilder(), deco = new MeshBuilder();
        readonly Transform parent;
        readonly List<(List<Vector2> poly, Rect box)> buildings = new List<(List<Vector2>, Rect)>();
        System.Random rng = new System.Random(2026);

        public Places(WorldBuilder world, Transform root)
        {
            this.world = world;
            parent = new GameObject("Places").transform;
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

        public void Build()
        {
            if (world.Data.pois == null) return;
            foreach (var p in world.Data.pois)
            {
                var pos = new Vector2(p.x, p.z);
                if (Site.InSlab(new Vector3(p.x, 0, p.z)) || world.GroundAt(p.x, p.z) < -0.5f) continue;   // in the river or on the houses
                var poly = p.p != null && p.p.Length >= 6 ? WorldBuilder.Poly(p.p) : null;
                if ((p.kind == "cafe" || p.kind == "restaurant") && NearHafenRow(pos)) continue;   // drawn with the kiosk row
                switch (p.kind)
                {
                    case "cafe": Shopfront(pos, p.name, new Color(0.15f, 0.32f, 0.3f), true); break;
                    case "restaurant": Shopfront(pos, p.name, new Color(0.45f, 0.12f, 0.1f), true); break;
                    case "kita": Kita(pos, poly, p.name); break;
                    case "playground": Playground(pos, poly, p.name); break;
                    case "pitch":
                        if (poly != null && !Sportplatz.Built && p.name != null && (p.name.Contains("Tempo90") || p.name.Contains("Victoria")))
                        {
                            Sportplatz.Build(solid, deco, poly, Ground(pos.x, pos.y), parent);
                            break;
                        }
                        Pitch(pos, poly, p.sport);
                        if (!string.IsNullOrEmpty(p.name)) Board(Edge(pos, poly), p.name, "Fußball · Sportplatz");
                        break;
                    case "cemetery": Cemetery(pos, poly, p.name); break;
                    case "sign": Board(pos, p.name, "Uferweg · Spree"); break;
                    case "memorial":
                        if (p.name != null && p.name.StartsWith("Karl-Marx")) KarlMarx(pos);
                        else Memorial(pos, p.name);
                        break;
                    case "boats": if (!string.IsNullOrEmpty(p.name)) Board(pos, p.name, "Segeln · Boote"); break;
                }
            }
            HafenTreptow();
            Board(new Vector2(480f, -158f), "Thalia-Grundschule", "Grundschule · Alt-Stralau 34");   // by the street, before the school yard
            ChurchDoorAndBell();
            solid.Build("Places (solid)", parent, true);
            deco.Build("Places (deco)", parent, false);
        }

        // ------------------------------------------------------------------ helpers
        void Label(string text, Vector3 pos, Vector2 facing, float size, Color c)
        {
            // AddLabel text is read by someone looking along the label's +z: the reader looks against 'facing'
            float yaw = Mathf.Atan2(-facing.x, -facing.y) * Mathf.Rad2Deg;
            Boat.AddLabel(parent, text, pos, Quaternion.Euler(0, yaw, 0), size, c);
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        void Post(Vector2 p, float y, float h, Material m, float r = 0.05f) => solid.Box(m, V(p, y) - new Vector3(r, 0, r), V(p, y + h) + new Vector3(r, 0, r));

        /// <summary>The building a point lies in, and the facade edge nearest to it (outward normal).</summary>
        bool Facade(Vector2 pos, out Vector2 a, out Vector2 b, out Vector2 outward)
        {
            a = b = outward = Vector2.zero;
            float best = 6f;
            bool found = false;
            foreach (var (poly, box) in buildings)
            {
                if (pos.x < box.xMin - 6 || pos.x > box.xMax + 6 || pos.y < box.yMin - 6 || pos.y > box.yMax + 6) continue;
                bool inside = Triangulator.PointInPolygon(pos, poly);
                bool ccw = Triangulator.SignedArea(poly) > 0;
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 p0 = poly[i], p1 = poly[(i + 1) % poly.Count];
                    float len = (p1 - p0).magnitude;
                    if (len < 2.5f) continue;
                    Vector2 d = (p1 - p0) / len;
                    float t = Mathf.Clamp(Vector2.Dot(pos - p0, d), 0, len);
                    float dist = (p0 + d * t - pos).magnitude + (inside ? 0 : 2f);
                    if (dist < best)
                    {
                        best = dist; found = true;
                        Vector2 n = new Vector2(d.y, -d.x) * (ccw ? 1 : -1);
                        float c = Mathf.Clamp(t, 1.2f, len - 1.2f);
                        a = p0 + d * (c - 1.1f); b = p0 + d * (c + 1.1f); outward = n;
                    }
                }
            }
            return found;
        }

        // ------------------------------------------------------------------ cafés and restaurants
        void Shopfront(Vector2 pos, string name, Color colour, bool tables)
        {
            if (string.IsNullOrEmpty(name)) return;
            Vector2 a, b, n;
            if (!Facade(pos, out a, out b, out n))
            {
                // a kiosk of its own
                float g0 = Ground(pos.x, pos.y);
                solid.Box(Mats.Colored(colour * 1.3f, 0.2f), V(pos, g0) - new Vector3(1.4f, 0, 1.1f), V(pos, g0 + 2.6f) + new Vector3(1.4f, 0, 1.1f));
                a = pos + new Vector2(-1.1f, -1.15f); b = pos + new Vector2(1.1f, -1.15f); n = Vector2.down;
            }
            Vector2 mid = (a + b) * 0.5f, along = (b - a).normalized;
            float g = Ground(mid.x + n.x, mid.y + n.y);
            var cm = Mats.Colored(colour, 0.3f);
            // sign board, awning, lit shop window
            deco.Wall(cm, a + n * 0.08f, b + n * 0.08f, g + 2.9f, g + 3.45f, 0.08f);
            Label(name, V(mid + n * 0.14f, g + 3.17f), n, Mathf.Min(0.035f, 2.0f / Mathf.Max(6, name.Length) * 0.12f), new Color(0.98f, 0.94f, 0.82f));
            var awning = Mats.Colored(Color.Lerp(colour, Color.white, 0.35f), 0.1f);
            solid.Quad(awning, V(a + n * 0.05f, g + 2.8f), V(b + n * 0.05f, g + 2.8f), V(b + n * 1.4f, g + 2.35f), V(a + n * 1.4f, g + 2.35f));
            solid.Quad(awning, V(a + n * 1.4f, g + 2.35f), V(b + n * 1.4f, g + 2.35f), V(b + n * 0.05f, g + 2.8f), V(a + n * 0.05f, g + 2.8f));
            if (Shops.Find(name) == null && !name.StartsWith("Schäfer")) deco.Wall(Mats.LampOn, a + n * 0.04f, b + n * 0.04f, g + 0.6f, g + 2.2f, 0.02f);   // walk-in shops have real windows
            if (!tables) return;
            for (int k = -1; k <= 1; k += 2)
            {
                Vector2 t = mid + along * (k * 1.3f) + n * 2.6f;
                float gy = Ground(t.x, t.y);
                Post(t, gy, 0.74f, Mats.Metal, 0.03f);
                solid.Box(Mats.Wood, V(t, gy + 0.72f) - new Vector3(0.35f, 0, 0.35f), V(t, gy + 0.76f) + new Vector3(0.35f, 0, 0.35f));
                foreach (var o in new[] { along * 0.65f, -along * 0.65f })
                    solid.Box(Mats.Metal, V(t + o, gy) - new Vector3(0.18f, 0, 0.18f), V(t + o, gy + 0.45f) + new Vector3(0.18f, 0, 0.18f));
            }
            // chalkboard
            Vector2 cb = mid + along * 2.6f + n * 0.9f;
            float cy = Ground(cb.x, cb.y);
            solid.Box(Mats.Black, V(cb, cy) - new Vector3(0.3f, 0, 0.05f), V(cb, cy + 0.9f) + new Vector3(0.3f, 0, 0.05f));
        }

        // ------------------------------------------------------------------ kitas
        void Kita(Vector2 pos, List<Vector2> poly, string name)
        {
            Shopfront(pos, "KITA · " + name, new Color(0.85f, 0.45f, 0.1f), false);
            if (poly == null) return;
            // a low fence around the grounds with a gate, and some toys in the yard
            var fence = Mats.Colored(new Color(0.2f, 0.45f, 0.25f), 0.2f);
            // a walk-in Kita (World/Shops.cs) gets a gate in the fence straight in front of its glass door
            var walkIn = Shops.All.Find(k => k.kind == "kita" && Triangulator.PointInPolygon(k.c, poly));
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p0 = poly[i], p1 = poly[(i + 1) % poly.Count];
                if (i == 0) p1 = Vector2.Lerp(p0, p1, Mathf.Max(0, 1 - 1.4f / Mathf.Max(0.1f, (p1 - p0).magnitude)));
                float g0 = Ground(p0.x, p0.y);
                if (walkIn != null)
                {
                    float len = (p1 - p0).magnitude;
                    Vector2 d = (p1 - p0) / Mathf.Max(0.01f, len);
                    float t = Vector2.Dot(walkIn.c - p0, d);
                    float off = Mathf.Abs(Vector2.Dot(walkIn.c - p0, new Vector2(-d.y, d.x)));
                    if (t > 2f && t < len - 2f && off < 12f && Vector2.Dot(walkIn.n, p0 + d * t - walkIn.c) > 0f)
                    {
                        solid.Wall(fence, p0, p0 + d * (t - 1.6f), g0, g0 + 1.0f, 0.05f);
                        solid.Wall(fence, p0 + d * (t + 1.6f), p1, g0, g0 + 1.0f, 0.05f);
                        foreach (float e in new[] { t - 1.6f, t + 1.6f })
                        {
                            Vector2 gp = p0 + d * e;
                            solid.Box(fence, V(gp, g0) - new Vector3(0.05f, 0, 0.05f), V(gp, g0 + 1.2f) + new Vector3(0.05f, 0, 0.05f));
                        }
                        continue;
                    }
                }
                solid.Wall(fence, p0, p1, g0, g0 + 1.0f, 0.05f);
            }
            for (int i = 0; i < 2; i++)
            {
                var p = RandomInside(poly, 2.5f);
                if (p.HasValue) { if (i == 0) Sandpit(p.Value); else Slide(p.Value); }
            }
        }

        // ------------------------------------------------------------------ playgrounds
        void Playground(Vector2 pos, List<Vector2> poly, string name)
        {
            if (poly == null)
            {
                poly = new List<Vector2>();
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; poly.Add(pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 9f); }
            }
            var used = new List<Vector2>();
            System.Action<Vector2>[] kit = { Sandpit, Swings, Slide, ClimbingFrame, Seesaw, Spring, Bench };
            int n = Mathf.Clamp((int)(Mathf.Abs(Triangulator.SignedArea(poly)) / 45f), 3, 7);
            for (int i = 0; i < n; i++)
            {
                for (int tries = 0; tries < 20; tries++)
                {
                    var p = RandomInside(poly, 2.2f);
                    if (!p.HasValue) break;
                    bool clear = true;
                    foreach (var u in used) if ((u - p.Value).sqrMagnitude < 16f) clear = false;
                    if (!clear) continue;
                    used.Add(p.Value);
                    kit[i % kit.Length](p.Value);
                    break;
                }
            }
            if (!string.IsNullOrEmpty(name) || true)
            {
                // sign at the edge of the playground nearest to its centre... the first vertex will do
                Vector2 s = Vector2.Lerp(poly[0], pos, 0.12f);
                float g = Ground(s.x, s.y);
                Post(s, g, 1.9f, Mats.Metal, 0.04f);
                Vector2 face = (s - pos).sqrMagnitude > 0.01f ? (s - pos).normalized : Vector2.down;
                deco.Box(Mats.Colored(new Color(0.15f, 0.45f, 0.75f), 0.3f), V(s, g + 1.45f) - new Vector3(0.45f, 0, 0.45f) + V(face * 0.05f, 0), V(s, g + 1.95f) + new Vector3(0.45f, 0, 0.45f) + V(face * 0.05f, 0));
                Label(string.IsNullOrEmpty(name) ? "Spielplatz" : name.StartsWith("Spielplatz") || name.Contains("spielplatz") ? name : "Spielplatz " + name,
                      V(s + face * 0.52f, g + 1.7f), face, 0.012f, Color.white);
            }
        }

        Vector2? RandomInside(List<Vector2> poly, float margin)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in poly) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.y); z1 = Mathf.Max(z1, p.y); }
            for (int i = 0; i < 40; i++)
            {
                var p = new Vector2(Mathf.Lerp(x0, x1, (float)rng.NextDouble()), Mathf.Lerp(z0, z1, (float)rng.NextDouble()));
                if (!Triangulator.PointInPolygon(p, poly)) continue;
                bool ok = true;
                foreach (var d in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                    if (!Triangulator.PointInPolygon(p + d * margin, poly)) ok = false;
                if (ok) return p;
            }
            return null;
        }

        static readonly Color[] Toy = { new Color(0.85f, 0.2f, 0.15f), new Color(0.15f, 0.45f, 0.8f), new Color(0.95f, 0.75f, 0.1f), new Color(0.2f, 0.6f, 0.3f) };
        Material ToyMat => Mats.Colored(Toy[rng.Next(Toy.Length)], 0.4f);

        void Sandpit(Vector2 p)
        {
            float g = Ground(p.x, p.y);
            var sand = Mats.Colored(new Color(0.86f, 0.78f, 0.58f), 0.02f);
            solid.Box(sand, V(p, g) - new Vector3(1.8f, 0, 1.8f), V(p, g + 0.12f) + new Vector3(1.8f, 0, 1.8f));
            foreach (var (a, b) in new[] { (new Vector2(-1.9f, -1.9f), new Vector2(1.9f, -1.9f)), (new Vector2(1.9f, -1.9f), new Vector2(1.9f, 1.9f)), (new Vector2(1.9f, 1.9f), new Vector2(-1.9f, 1.9f)), (new Vector2(-1.9f, 1.9f), new Vector2(-1.9f, -1.9f)) })
                solid.Wall(Mats.Wood, p + a, p + b, g, g + 0.3f, 0.18f);
        }

        void Swings(Vector2 p)
        {
            float g = Ground(p.x, p.y);
            var m = ToyMat;
            foreach (var x in new[] { -1.6f, 1.6f })
            {
                solid.Box(m, V(p + new Vector2(x, -0.6f), g) - new Vector3(0.05f, 0, 0.05f), V(p + new Vector2(x, 0f), g + 2.3f) + new Vector3(0.05f, 0, 0.05f));
                solid.Box(m, V(p + new Vector2(x, 0f), g) - new Vector3(0.05f, 0, 0.05f), V(p + new Vector2(x, 0.6f), g + 2.3f) + new Vector3(0.05f, 0, 0.05f));
            }
            solid.Box(m, V(p, g + 2.25f) - new Vector3(1.65f, 0, 0.06f), V(p, g + 2.35f) + new Vector3(1.65f, 0, 0.06f));
            // two swings you can sit on (they move: Gameplay/PlayThing.cs)
            foreach (var x in new[] { -0.7f, 0.7f }) PlayThing.Swing(parent, V(p + new Vector2(x, 0), g + 2.3f), 0f);
        }

        void Slide(Vector2 p)
        {
            float g = Ground(p.x, p.y);
            var m = ToyMat;
            // platform with a ladder, slide going down along +x
            foreach (var o in new[] { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(-0.5f, 0.5f), new Vector2(0.5f, 0.5f) })
                Post(p + o, g, 1.6f, Mats.Wood, 0.05f);
            solid.Box(Mats.Wood, V(p, g + 1.5f) - new Vector3(0.6f, 0, 0.6f), V(p, g + 1.6f) + new Vector3(0.6f, 0, 0.6f));
            solid.Box(m, V(p, g + 2.3f) - new Vector3(0.65f, 0, 0.65f), V(p, g + 2.38f) + new Vector3(0.65f, 0, 0.65f));
            solid.Ramp(Mats.Metal, V(p + new Vector2(0.6f, 0), g + 1.55f), V(p + new Vector2(3.2f, 0), g + 0.25f), 0.55f, 0.08f);
            for (int i = 0; i < 5; i++)
                deco.Box(Mats.Wood, V(p + new Vector2(-0.6f - i * 0.12f, 0), g + 0.3f * i) - new Vector3(0.03f, 0, 0.3f), V(p + new Vector2(-0.6f - i * 0.12f, 0), g + 0.3f * i + 0.04f) + new Vector3(0.03f, 0, 0.3f));
            PlayThing.Slide(parent, V(p + new Vector2(-1.1f, 0), g), V(p, g + 1.62f), V(p + new Vector2(0.6f, 0), g + 1.6f), V(p + new Vector2(3.2f, 0), g + 0.3f), V(p + new Vector2(3.9f, 0), g), 0f);
        }

        void ClimbingFrame(Vector2 p)
        {
            float g = Ground(p.x, p.y);
            var m = ToyMat;
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++)
                {
                    Vector2 q = p + new Vector2(-1.2f + i * 0.8f, -0.8f + j * 0.8f);
                    deco.Box(m, V(q, g) - new Vector3(0.03f, 0, 0.03f), V(q, g + 1.8f) + new Vector3(0.03f, 0, 0.03f));
                }
            for (int k = 1; k <= 3; k++)
                deco.Box(m, V(p, g + k * 0.6f) - new Vector3(1.23f, 0, 0.83f), V(p, g + k * 0.6f + 0.04f) + new Vector3(1.23f, 0, -0.77f));
            solid.Box(Mats.Colored(new Color(0.3f, 0.3f, 0.3f), 0.1f), V(p, g) - new Vector3(1.25f, 0, 0.85f), V(p, g + 1.8f) + new Vector3(1.25f, 0, 0.85f), 0.5f, false, false);
            PlayThing.Climb(parent, V(p, g), new Vector3(2.5f, 1.8f, 1.7f));
        }

        void Seesaw(Vector2 p)
        {
            float g = Ground(p.x, p.y);
            solid.Box(Mats.Metal, V(p, g) - new Vector3(0.1f, 0, 0.15f), V(p, g + 0.5f) + new Vector3(0.1f, 0, 0.15f));
            PlayThing.Seesaw(parent, V(p, g + 0.55f), 0f, ToyMat);
        }

        void Spring(Vector2 p)
        {
            float g = Ground(p.x, p.y);
            PlayThing.Spring(parent, V(p, g), 0f, ToyMat);
        }

        void Bench(Vector2 p)
        {
            float g = Ground(p.x, p.y);
            solid.Box(Mats.Wood, V(p, g + 0.42f) - new Vector3(0.9f, 0, 0.22f), V(p, g + 0.47f) + new Vector3(0.9f, 0, 0.22f));
            solid.Box(Mats.Wood, V(p + new Vector2(0, -0.22f), g + 0.47f) - new Vector3(0.9f, 0, 0.03f), V(p + new Vector2(0, -0.22f), g + 0.9f) + new Vector3(0.9f, 0, 0.03f));
            foreach (var x in new[] { -0.8f, 0.8f }) Post(p + new Vector2(x, 0), g, 0.42f, Mats.Anthracite, 0.04f);
        }

        // ------------------------------------------------------------------ sport, memorials, boards
        void Pitch(Vector2 pos, List<Vector2> poly, string sport)
        {
            float g = Ground(pos.x, pos.y);
            if (sport == "table_tennis")
            {
                solid.Box(Mats.Concrete, V(pos, g + 0.7f) - new Vector3(1.37f, 0, 0.76f), V(pos, g + 0.76f) + new Vector3(1.37f, 0, 0.76f));
                solid.Box(Mats.Concrete, V(pos, g) - new Vector3(0.3f, 0, 0.5f), V(pos, g + 0.7f) + new Vector3(0.3f, 0, 0.5f));
                deco.Box(Mats.Metal, V(pos, g + 0.76f) - new Vector3(0.01f, 0, 0.78f), V(pos, g + 0.92f) + new Vector3(0.01f, 0, 0.78f));
                return;
            }
            if (poly == null) return;
            var (c, u, L, W) = Roofs.Box(poly);
            Vector2 v = new Vector2(-u.y, u.x);
            float y = Ground(c.x, c.y);
            var white = Mats.PaintWhite;
            foreach (int s in new[] { -1, 1 })
            {
                Vector2 end = c + u * (s * (L - 1.2f));
                if (sport != null && sport.Contains("basketball") && s == 1)
                {
                    Post(end, y, 3.05f, Mats.Metal, 0.06f);
                    deco.Box(white, V(end - u * 0.3f, y + 2.9f) - new Vector3(0.6f, 0, 0.6f) * 0.5f, V(end - u * 0.35f, y + 3.9f) + new Vector3(0.6f, 0, 0.6f) * 0.5f);
                    continue;
                }
                // football goal: two posts and a crossbar
                Post(end + v * 2.5f, y, 2.2f, white, 0.06f);
                Post(end - v * 2.5f, y, 2.2f, white, 0.06f);
                deco.Wall(white, end - v * 2.55f, end + v * 2.55f, y + 2.14f, y + 2.26f, 0.12f);
            }
        }

        void Memorial(Vector2 pos, string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            float g = Ground(pos.x, pos.y);
            var stone = Mats.ConcreteDark;
            solid.Box(stone, V(pos, g) - new Vector3(0.6f, 0, 0.35f), V(pos, g + 1.3f) + new Vector3(0.6f, 0, 0.35f));
            deco.Box(Mats.Colored(new Color(0.6f, 0.48f, 0.25f), 0.6f), V(pos + new Vector2(0, -0.36f), g + 0.7f) - new Vector3(0.45f, 0, 0.01f), V(pos + new Vector2(0, -0.36f), g + 1.1f) + new Vector3(0.45f, 0, 0.01f));
            Label(name, V(pos + new Vector2(0, -0.38f), g + 0.9f), Vector2.down, Mathf.Min(0.01f, 0.4f / Mathf.Max(8, name.Length) * 0.25f), new Color(0.12f, 0.1f, 0.08f));
        }

        // a point just outside the outline, on the side nearest the place's centre line (for name boards)
        static Vector2 Edge(Vector2 pos, List<Vector2> poly)
        {
            if (poly == null || poly.Count < 3) return pos;
            Vector2 best = pos; float bd = float.MinValue;
            foreach (var q in poly) if (q.y - Mathf.Abs(q.x - pos.x) * 0.2f > bd) { bd = q.y - Mathf.Abs(q.x - pos.x) * 0.2f; best = q; }
            return best + (best - pos).normalized * 1.5f;
        }

        bool InBuilding(Vector2 p, float margin)
        {
            foreach (var (poly, box) in buildings)
            {
                if (p.x < box.xMin - margin || p.x > box.xMax + margin || p.y < box.yMin - margin || p.y > box.yMax + margin) continue;
                if (Triangulator.PointInPolygon(p, poly)) return true;
                foreach (var d in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                    if (Triangulator.PointInPolygon(p + d * margin, poly)) return true;
            }
            return false;
        }

        /// <summary>Churchyard of the Dorfkirche: wrought-iron fence with a gate, rows of graves, the name board.</summary>
        void Cemetery(Vector2 pos, List<Vector2> poly, string name)
        {
            var iron = Mats.Colored(new Color(0.07f, 0.07f, 0.08f), 0.4f);
            if (poly == null)
            {
                poly = new List<Vector2>();
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; poly.Add(pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 18f); }
            }
            // fence with a double gate in the middle of the longest side
            int gateEdge = 0; float longest = 0;
            for (int i = 0; i < poly.Count; i++) { float l = (poly[(i + 1) % poly.Count] - poly[i]).magnitude; if (l > longest) { longest = l; gateEdge = i; } }
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                float len = (b - a).magnitude;
                if (len < 0.2f) continue;
                Vector2 d = (b - a) / len;
                var spans = new List<(float, float)>();
                if (i == gateEdge) { spans.Add((0f, len / 2 - 1.6f)); spans.Add((len / 2 + 1.6f, len)); }
                else if (ChurchInterior.WaterGate(poly, i, out float w0, out float w1)) { spans.Add((0f, w0)); spans.Add((w1, len)); }   // the Fischerpforte
                else spans.Add((0f, len));
                foreach (var (s0, s1) in spans)
                {
                    if (s1 - s0 < 0.2f) continue;
                    Vector2 p = a + d * s0, q = a + d * s1;
                    float gp = Ground(p.x, p.y), gq = Ground(q.x, q.y), gy = Mathf.Min(gp, gq);
                    solid.Wall(iron, p, q, gy + 1.5f, gy + 1.56f, 0.05f);
                    deco.Wall(iron, p, q, gy + 0.15f, gy + 0.2f, 0.04f);
                    solid.Wall(iron, p, q, gy, gy + 1.5f, 0.02f);   // keeps people out; bars are drawn below
                    int bars = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / 0.25f));
                    for (int k = 0; k <= bars; k++)
                    {
                        Vector2 bp = Vector2.Lerp(p, q, k / (float)bars);
                        deco.Box(iron, V(bp, gy) - new Vector3(0.015f, 0, 0.015f), V(bp, gy + 1.68f) + new Vector3(0.015f, 0, 0.015f));
                    }
                }
                if (i == gateEdge)
                {
                    Vector2 m = a + d * (len / 2);
                    float gy = Ground(m.x, m.y);
                    Post(m - d * 1.65f, gy, 2.1f, iron, 0.09f);
                    Post(m + d * 1.65f, gy, 2.1f, iron, 0.09f);
                    // the two gate leaves stand open, swung inward
                    Vector2 inward = new Vector2(-d.y, d.x);
                    if (!Triangulator.PointInPolygon(m + inward * 2f, poly)) inward = -inward;
                    deco.Wall(iron, m - d * 1.55f, m - d * 1.55f + inward * 1.5f, gy + 0.1f, gy + 1.6f, 0.03f);
                    deco.Wall(iron, m + d * 1.55f, m + d * 1.55f + inward * 1.5f, gy + 0.1f, gy + 1.6f, 0.03f);
                    Board(m - inward * 1.6f + d * 3.2f, name, "Evangelischer Kirchhof");
                }
            }
            // graves in rows, around the church and the chapel
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in poly) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.y); z1 = Mathf.Max(z1, p.y); }
            Color[] stones = { new Color(0.55f, 0.55f, 0.53f), new Color(0.2f, 0.2f, 0.21f), new Color(0.45f, 0.3f, 0.27f), new Color(0.68f, 0.66f, 0.6f) };
            var ivy = Mats.Colored(new Color(0.16f, 0.3f, 0.14f), 0.05f);
            var candle = Mats.Colored(new Color(0.75f, 0.1f, 0.08f), 0.3f);
            int count = 0;
            for (float x = x0 + 2f; x < x1 - 1.5f; x += 2.3f)
                for (float z = z0 + 2f; z < z1 - 1.5f; z += 3.1f)
                {
                    var c = new Vector2(x + (float)(rng.NextDouble() - 0.5) * 0.4f, z);
                    if (!Triangulator.PointInPolygon(c, poly) || !Triangulator.PointInPolygon(c + new Vector2(0, -1.5f), poly)) continue;
                    if (InBuilding(c, 3f) || rng.NextDouble() < 0.18 || count > 320 || ChurchInterior.NearGate(c)) continue;
                    // keep a path from the gate
                    float gy = Ground(c.x, c.y);
                    var sm = Mats.Colored(stones[rng.Next(stones.Length)], 0.35f);
                    float h = 0.6f + (float)rng.NextDouble() * 0.55f, w = 0.35f + (float)rng.NextDouble() * 0.2f;
                    if (rng.NextDouble() < 0.2)
                    {
                        // cross
                        solid.Box(sm, V(c, gy) - new Vector3(0.06f, 0, 0.06f), V(c, gy + h + 0.35f) + new Vector3(0.06f, 0, 0.06f));
                        solid.Box(sm, V(c, gy + h) - new Vector3(0.3f, 0, 0.06f), V(c, gy + h + 0.12f) + new Vector3(0.3f, 0, 0.06f));
                    }
                    else solid.Box(sm, V(c, gy) - new Vector3(w, 0, 0.08f), V(c, gy + h) + new Vector3(w, 0, 0.08f));
                    deco.Box(ivy, V(c + new Vector2(0, -1.0f), gy) - new Vector3(0.45f, 0, 0.8f), V(c + new Vector2(0, -1.0f), gy + 0.12f) + new Vector3(0.45f, 0, 0.8f));
                    if (rng.NextDouble() < 0.3) deco.Box(candle, V(c + new Vector2(0.2f, -0.3f), gy + 0.12f) - new Vector3(0.05f, 0, 0.05f), V(c + new Vector2(0.2f, -0.3f), gy + 0.28f) + new Vector3(0.05f, 0, 0.05f));
                    count++;
                }
        }

        /// <summary>Karl-Marx-Erinnerungsstätte (1964): two rust-brown steel slabs on a low stone wall, with a plaque to read.</summary>
        /// <summary>
        /// Karl-Marx-Erinnerungsstätte (1964): a block wall of red sandstone ashlars, about 3.2 m wide, 2.5 m high and
        /// 0.9 m deep, with the relief of Marx' head on the side facing the square. In front a small grey stone cube;
        /// grey slab paving, a lawn edged by a low rail, and a bench looking out over the Spree.
        /// </summary>
        void KarlMarx(Vector2 pos)
        {
            // which way is the Spree? the lowest ground within 35 m
            Vector2 toWater = Vector2.down; float lowest = float.MaxValue;
            for (int i = 0; i < 24; i++)
            {
                var d = new Vector2(Mathf.Cos(i * Mathf.PI / 12), Mathf.Sin(i * Mathf.PI / 12));
                float h = world.GroundAt(pos.x + d.x * 35f, pos.y + d.y * 35f);
                if (h < lowest) { lowest = h; toWater = d; }
            }
            Vector2 side = new Vector2(-toWater.y, toWater.x);
            float g = Ground(pos.x, pos.y);
            Vector3 W(float s, float f, float y) => V(pos + side * s + toWater * f, g + y);

            // paved square of grey slabs, with a lawn towards the water
            var slabs = Mats.Colored(new Color(0.55f, 0.55f, 0.53f), 0.05f);
            deco.Quad(slabs, W(-6f, -3.5f, 0.03f), W(15f, -3.5f, 0.03f), W(15f, 4.5f, 0.03f), W(-6f, 4.5f, 0.03f), 1f);
            for (int i = -5; i <= 13; i++)
                deco.Quad(Mats.Colored(new Color(0.45f, 0.45f, 0.43f), 0.05f), W(i * 1.1f - 0.015f, -3.5f, 0.035f), W(i * 1.1f + 0.015f, -3.5f, 0.035f), W(i * 1.1f + 0.015f, 4.5f, 0.035f), W(i * 1.1f - 0.015f, 4.5f, 0.035f), 1f);
            var lawn = Mats.Colored(new Color(0.42f, 0.5f, 0.25f), 0.02f);
            deco.Quad(lawn, W(-4.5f, 4.5f, 0.035f), W(4.5f, 4.5f, 0.035f), W(4.5f, 9f, 0.035f), W(-4.5f, 9f, 0.035f), 1f);
            // low rail round the lawn
            var rail = Mats.Colored(new Color(0.15f, 0.15f, 0.15f), 0.3f);
            foreach (var (s0, f0, s1, f1) in new[] { (-4.5f, 4.6f, 4.5f, 4.6f), (-4.5f, 4.6f, -4.5f, 9f), (4.5f, 4.6f, 4.5f, 9f) })
            {
                var pa = pos + side * s0 + toWater * f0; var pb = pos + side * s1 + toWater * f1;
                deco.Wall(rail, pa, pb, g + 0.42f, g + 0.46f, 0.03f);
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(pa, pb) / 1.5f));
                for (int k = 0; k <= n; k++) Post(Vector2.Lerp(pa, pb, k / (float)n), g, 0.46f, rail, 0.02f);
            }

            // two sandstone walls about 9 m apart: five courses of ashlars with slightly different tones, offset joints
            float wHalf = 1.3f, dHalf = 0.45f, courseH = 0.45f;
            var tones = new[] { new Color(0.6f, 0.33f, 0.3f), new Color(0.56f, 0.3f, 0.28f), new Color(0.64f, 0.37f, 0.33f), new Color(0.58f, 0.32f, 0.31f) };
            foreach (float offs in new[] { 0f, 9f })
            {
                Vector2 cb = pos + side * offs;
                for (int row = 0; row < 5; row++)
                {
                    float y0 = row * courseH, y1 = y0 + courseH - 0.012f;
                    float[] cuts = row % 2 == 0 ? new[] { -wHalf, -0.4f, 0.5f, wHalf } : new[] { -wHalf, -0.85f, 0.05f, 0.9f, wHalf };
                    for (int k = 0; k + 1 < cuts.Length; k++)
                    {
                        var m = Mats.Colored(tones[(row * 3 + k + (offs > 0 ? 1 : 0)) % tones.Length], 0.08f);
                        solid.Wall(m, cb + side * (cuts[k] + 0.006f), cb + side * (cuts[k + 1] - 0.006f), g + y0, g + y1, dHalf * 2f);
                    }
                }
                solid.Wall(Mats.Colored(new Color(0.38f, 0.22f, 0.2f), 0.05f), cb - side * (wHalf - 0.02f), cb + side * (wHalf - 0.02f), g, g + 2.24f, dHalf * 2f - 0.03f);
                // uneven, rough-hewn top
                solid.Wall(Mats.Colored(new Color(0.55f, 0.31f, 0.29f), 0.08f), cb - side * (wHalf + 0.02f), cb + side * 0.2f, g + 2.24f, g + 2.33f, dHalf * 2f + 0.04f);
                solid.Wall(Mats.Colored(new Color(0.57f, 0.32f, 0.3f), 0.08f), cb + side * 0.2f, cb + side * (wHalf + 0.02f), g + 2.24f, g + 2.28f, dHalf * 2f + 0.04f);
            }
            // low dry-stone walls of grey rubble along the square, hedges and two dark conifers behind
            var rubble = Mats.Colored(new Color(0.5f, 0.48f, 0.45f), 0.05f);
            solid.Wall(rubble, pos + side * -6.5f - toWater * 3.6f, pos + side * 15.5f - toWater * 3.6f, g, g + 0.5f, 0.45f);
            solid.Wall(rubble, pos + side * -6.5f - toWater * 3.6f, pos + side * -6.5f + toWater * 4.4f, g, g + 0.5f, 0.45f);
            var hedgeM = Mats.Colored(new Color(0.2f, 0.34f, 0.17f), 0.05f);
            solid.Wall(hedgeM, pos + side * -7.4f - toWater * 4.5f, pos + side * 16f - toWater * 4.5f, g, g + 1.3f, 0.7f);
            foreach (float cx2 in new[] { -9.5f, 15.5f })
                WorldBuilder.AddConifer(deco, V(pos + side * cx2 - toWater * 4.8f, g), 0.9f);
            Vector2 c = pos;
            // the relief of Marx' head on the square side (facing away from the water), slightly raised
            Vector2 face = -toWater;
            Vector3 R(float s, float y, float o) => V(c + side * s + face * (dHalf + o), g + y);
            var relief = Mats.Colored(new Color(0.62f, 0.36f, 0.32f), 0.1f);
            WorldBuilder.Blob(deco, relief, R(0.05f, 1.62f, 0.02f), new Vector3(0.9f, 0.95f, 0.12f));      // head and hair
            WorldBuilder.Blob(deco, relief, R(0.1f, 1.18f, 0.03f), new Vector3(0.75f, 0.7f, 0.14f));      // the beard
            WorldBuilder.Blob(deco, relief, R(-0.12f, 1.5f, 0.07f), new Vector3(0.2f, 0.28f, 0.1f));      // nose and brow
            WorldBuilder.Blob(deco, Mats.Colored(new Color(0.5f, 0.27f, 0.25f), 0.1f), R(0.32f, 1.85f, 0.05f), new Vector3(0.45f, 0.35f, 0.1f));   // mane at the back
            Label("KARL MARX", R(0f, 0.7f, 0.02f), face, 0.011f, new Color(0.36f, 0.18f, 0.16f));
            Label("1818 – 1883", R(0f, 0.5f, 0.02f), face, 0.007f, new Color(0.36f, 0.18f, 0.16f));
            // the second stone carries a carved inscription panel, and a graffiti tag, as on the real one
            Vector2 c2 = pos + side * 9f;
            deco.Wall(Mats.Colored(new Color(0.5f, 0.28f, 0.25f), 0.08f), c2 - side * 0.8f + face * (dHalf + 0.005f), c2 + side * 0.8f + face * (dHalf + 0.005f), g + 1.1f, g + 1.8f, 0.01f);
            Label("1837", V(c2 + face * (dHalf + 0.02f), g + 1.45f), face, 0.012f, new Color(0.34f, 0.17f, 0.15f));
            Label("SUEZ", V(c2 + face * (dHalf + 0.02f), g + 0.75f), face, 0.028f, new Color(0.88f, 0.88f, 0.92f));

            // the small grey stone cube in front, on the square
            {
                Vector2 cube = pos + side * -2.5f + (-toWater) * 1.9f;
                solid.Wall(Mats.Colored(new Color(0.58f, 0.58f, 0.56f), 0.05f), cube - side * 0.45f, cube + side * 0.45f, g, g + 0.55f, 0.65f);
            }
            // one bench at the edge of the square, looking at the water (there is only the one)
            foreach (float s2 in new[] { 4.5f })
            {
                Vector2 bp = pos + side * s2 + toWater * 2.5f;
                float bg = Ground(bp.x, bp.y);
                solid.Wall(Mats.Wood, bp - side * 0.9f, bp + side * 0.9f, bg + 0.42f, bg + 0.47f, 0.44f);
                solid.Wall(Mats.Wood, bp - side * 0.9f - toWater * 0.22f, bp + side * 0.9f - toWater * 0.22f, bg + 0.47f, bg + 0.9f, 0.05f);
                foreach (float x in new[] { -0.8f, 0.8f }) Post(bp + side * x, bg, 0.42f, Mats.Anthracite, 0.04f);
            }

            var host = new GameObject("Karl-Marx-Erinnerungsstätte");
            host.transform.SetParent(parent, false);
            host.transform.position = V(c + face * 1.2f, g + 1.2f);
            var col = host.AddComponent<BoxCollider>();
            col.size = new Vector3(2.4f, 2.4f, 2.4f);
            col.isTrigger = true;
            Interactable.Add(host, "Read the memorial", () => GameManager.I.ShowNote(Story.KarlMarx));
        }

        /// <summary>The Dorfkirche's walk-in interior with its west door (World/ChurchInterior.cs) and the storm bell ringing in the tower.</summary>
        void ChurchDoorAndBell()
        {
            if (!Facades.HasChurch) return;
            float g = Facades.TowerGround;
            ChurchInterior.Build(parent, world);   // the door you can open, the nave, the tower and the Fischerpforte (World/ChurchInterior.cs)
            // the storm bell is heard only near the church, not as a constant alarm across the peninsula
            var bell = new GameObject("Storm bell");
            bell.transform.SetParent(parent, false);
            bell.transform.position = V(Facades.TowerCentre, g + 19f);
            var src = Audio.Sfx.Loop(bell, Audio.Sfx.Bell, 0.55f, true);
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 10f;
            src.maxDistance = 70f;
        }

        // ------------------------------------------------------------------ Hafen Treptow
        // The kiosk row on the Treptower Park quay opposite Stralau (OSM 35599675): one long low building with
        // red tiled roof, a serving hatch per kiosk facing the water, tables with parasols on the promenade
        // and the big soft-ice cone in front of the ice-cream kiosk.
        static readonly Vector2 HafenA = new Vector2(-304.5f, -94.6f), HafenB = new Vector2(-355.2f, -62.8f);

        static bool NearHafenRow(Vector2 p)
        {
            Vector2 d = HafenB - HafenA;
            float t = Mathf.Clamp01(Vector2.Dot(p - HafenA, d) / d.sqrMagnitude);
            return (HafenA + d * t - p).magnitude < 9f;
        }

        static readonly (string name, Color c)[] HafenKiosks =
        {
            ("FROZEN POINT", new Color(0.12f, 0.42f, 0.72f)),
            ("Bubble Tea", new Color(0.62f, 0.25f, 0.55f)),
            ("Buongiorno · il caffè", new Color(0.12f, 0.36f, 0.2f)),
            ("LA CREPERIE", new Color(0.7f, 0.18f, 0.16f)),
            ("Caffè degli Angeli", new Color(0.35f, 0.22f, 0.14f)),
            ("FroYo", new Color(0.85f, 0.4f, 0.6f)),
            ("Hafensüss", new Color(0.88f, 0.55f, 0.12f)),
            ("Massiro", new Color(0.18f, 0.2f, 0.24f)),
            ("Imbiss · Currywurst", new Color(0.75f, 0.12f, 0.1f)),
        };

        void HafenTreptow()
        {
            Vector2 along = (HafenB - HafenA).normalized, n = new Vector2(-along.y, along.x);
            if (Vector2.Dot(n, new Vector2(1, 1)) < 0) n = -n;          // toward the water (north-east)
            float len = (HafenB - HafenA).magnitude, unit = len / HafenKiosks.Length;
            var umbrellaPost = Mats.Colored(new Color(0.85f, 0.85f, 0.82f), 0.3f);
            for (int i = 0; i < HafenKiosks.Length; i++)
            {
                var (name, colour) = HafenKiosks[i];
                Vector2 a = HafenA + along * (i * unit + 0.5f) + n * 0.15f, b = HafenA + along * ((i + 1) * unit - 0.5f) + n * 0.15f;
                Vector2 mid = (a + b) * 0.5f;
                float g = Ground(mid.x + n.x * 2, mid.y + n.y * 2);
                var cm = Mats.Colored(colour, 0.3f);
                // sign over the hatch, lit hatch, counter shelf, striped awning
                deco.Wall(cm, a, b, g + 2.5f, g + 3.05f, 0.08f);
                Label(name, V(mid + n * 0.07f, g + 2.77f), n, Mathf.Min(0.03f, 2.6f / Mathf.Max(6, name.Length) * 0.11f), new Color(1f, 0.97f, 0.88f));
                Vector2 h0 = Vector2.Lerp(a, b, 0.15f), h1 = Vector2.Lerp(a, b, 0.85f);
                deco.Wall(Mats.LampOn, h0, h1, g + 1.05f, g + 2.25f, 0.02f);
                solid.Wall(Mats.Colored(new Color(0.55f, 0.4f, 0.28f), 0.3f), h0 + n * 0.25f, h1 + n * 0.25f, g + 1.0f, g + 1.08f, 0.4f);
                var aw = Mats.Colored(Color.Lerp(colour, Color.white, i % 2 == 0 ? 0.55f : 0.3f), 0.1f);
                deco.Quad(aw, V(a, g + 2.45f), V(b, g + 2.45f), V(b + n * 1.3f, g + 2.05f), V(a + n * 1.3f, g + 2.05f));
                deco.Quad(aw, V(a + n * 1.3f, g + 2.05f), V(b + n * 1.3f, g + 2.05f), V(b, g + 2.45f), V(a, g + 2.45f));
                // two tables with a parasol in the kiosk's colour on the promenade
                for (int k = 0; k < 2; k++)
                {
                    Vector2 t = mid + along * ((k - 0.5f) * unit * 0.5f) + n * (4.2f + 2.6f * ((i + k) % 2));
                    float gy = Ground(t.x, t.y);
                    if (gy < -0.5f) continue;
                    Post(t, gy, 0.74f, Mats.Metal, 0.03f);
                    solid.Box(Mats.Colored(new Color(0.92f, 0.92f, 0.9f), 0.3f), V(t, gy + 0.72f) - new Vector3(0.4f, 0, 0.4f), V(t, gy + 0.76f) + new Vector3(0.4f, 0, 0.4f));
                    foreach (var o in new[] { along * 0.7f, -along * 0.7f, n * 0.7f })
                        solid.Box(Mats.Metal, V(t + o, gy) - new Vector3(0.18f, 0, 0.18f), V(t + o, gy + 0.45f) + new Vector3(0.18f, 0, 0.18f));
                    deco.Box(umbrellaPost, V(t, gy + 0.76f) - new Vector3(0.025f, 0, 0.025f), V(t, gy + 2.3f) + new Vector3(0.025f, 0, 0.025f));
                    Parasol(V(t, gy + 2.3f), 1.35f, Mats.Colored(k == 0 ? Color.white : Color.Lerp(colour, Color.white, 0.2f), 0.15f));
                }
                if (i == 0) SoftIce(mid + n * 2.6f - along * 1.5f);
            }
            Board(HafenA + n * 9f - along * 2f, "Hafen Treptow", "Imbiss · Eis · Kaffee");
        }

        void Parasol(Vector3 apex, float r, Material m)
        {
            const int seg = 8;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                var p0 = apex + new Vector3(Mathf.Cos(a0) * r, -0.45f, Mathf.Sin(a0) * r);
                var p1 = apex + new Vector3(Mathf.Cos(a1) * r, -0.45f, Mathf.Sin(a1) * r);
                deco.Triangle(m, apex, p1, p0, Vector2.zero, Vector2.zero, Vector2.zero);
                deco.Triangle(m, apex, p0, p1, Vector2.zero, Vector2.zero, Vector2.zero);
            }
        }

        // the giant soft-serve cone on a pedestal: waffle cone, three swirls of vanilla, a cherry
        void SoftIce(Vector2 p)
        {
            float g = Ground(p.x, p.y);
            solid.Box(Mats.Colored(new Color(0.75f, 0.75f, 0.72f), 0.2f), V(p, g) - new Vector3(0.5f, 0, 0.5f), V(p, g + 0.8f) + new Vector3(0.5f, 0, 0.5f));
            var cone = Mats.Colored(new Color(0.82f, 0.6f, 0.32f), 0.25f);
            var cream = Mats.Colored(new Color(0.98f, 0.95f, 0.86f), 0.5f);
            const int seg = 10;
            Vector3 tip = V(p, g + 0.8f);
            float top = g + 2.3f, rc = 0.55f;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                var q0 = V(p, top) + new Vector3(Mathf.Cos(a0) * rc, 0, Mathf.Sin(a0) * rc);
                var q1 = V(p, top) + new Vector3(Mathf.Cos(a1) * rc, 0, Mathf.Sin(a1) * rc);
                solid.Triangle(cone, tip, q1, q0, Vector2.zero, Vector2.zero, Vector2.zero); solid.Triangle(cone, tip, q0, q1, Vector2.zero, Vector2.zero, Vector2.zero);
            }
            float y = top;
            for (int k = 0; k < 3; k++)
            {
                float r = 0.62f - k * 0.17f, h = 0.42f - k * 0.06f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg, tw = k * 0.5f;
                    var b0 = V(p, y) + new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r);
                    var b1 = V(p, y) + new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                    var c0 = V(p, y + h) + new Vector3(Mathf.Cos(a0 + tw) * r * 0.72f, 0, Mathf.Sin(a0 + tw) * r * 0.72f);
                    var c1 = V(p, y + h) + new Vector3(Mathf.Cos(a1 + tw) * r * 0.72f, 0, Mathf.Sin(a1 + tw) * r * 0.72f);
                    solid.Quad(cream, b0, c0, c1, b1); solid.Quad(cream, b1, c1, c0, b0);
                }
                y += h;
            }
            // tip of the swirl and the cherry
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg, r = 0.2f;
                Vector3 e0 = V(p, y) + new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r), e1 = V(p, y) + new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                solid.Triangle(cream, V(p, y + 0.3f), e1, e0, Vector2.zero, Vector2.zero, Vector2.zero);
                solid.Triangle(cream, V(p, y + 0.3f), e0, e1, Vector2.zero, Vector2.zero, Vector2.zero);
            }
            solid.Box(Mats.Colored(new Color(0.75f, 0.05f, 0.1f), 0.7f), V(p, y + 0.25f) - Vector3.one * 0.09f, V(p, y + 0.25f) + Vector3.one * 0.09f);
        }

        void Board(Vector2 pos, string name, string sub)
        {
            float g = Ground(pos.x, pos.y);
            Post(pos + new Vector2(-0.8f, 0), g, 2.2f, Mats.Wood, 0.05f);
            Post(pos + new Vector2(0.8f, 0), g, 2.2f, Mats.Wood, 0.05f);
            deco.Box(Mats.Colored(new Color(0.1f, 0.25f, 0.5f), 0.3f), V(pos, g + 1.5f) - new Vector3(0.9f, 0, 0.03f), V(pos, g + 2.2f) + new Vector3(0.9f, 0, 0.03f));
            Label(name, V(pos + new Vector2(0, -0.05f), g + 1.95f), Vector2.down, 0.016f, Color.white);
            Label(sub, V(pos + new Vector2(0, -0.05f), g + 1.68f), Vector2.down, 0.01f, Color.white);
        }
    }
}
