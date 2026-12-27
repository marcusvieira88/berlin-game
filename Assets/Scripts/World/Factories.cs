using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The two old factories on the peninsula, built by hand instead of from the generic facade rules, inside and out:
    ///
    /// The loft factory on Glasbläserallee (OSM 141639586): a long dark red-brown brick hall of three storeys with big
    /// white steel-grid windows, a dark steel gallery along the courtyard at the first floor, a recessed dark top storey
    /// with a roof terrace, railings and planters, a corten stair tower and a little gabled brick annex with graffiti.
    /// In front a fenced courtyard: anthracite bar fence, sand, raised beds and sunflowers.
    ///
    /// The Palmkernölspeicher, Am Speicher 11-15 (OSM 141612818): the old red brick palm kernel oil warehouse, six storeys
    /// of small round-arched windows over big arched doors and windows on the ground floor, brick cornice bands and a
    /// stepped gable with pilaster strips at each end under a pitched roof.
    ///
    /// Both are lofts now. Every floor is there: slabs, a corridor, flats on both sides, and a switchback staircase in
    /// the stair tower that you can climb. Most flat doors are shut; a few are open, and someone is still at home.
    /// Street View was only looked at in a browser for reference; nothing from it is stored.
    /// </summary>
    public static class Factories
    {
        public const long LoftId = 141639586, SpeicherId = 141612818;

        public class Flat
        {
            public string building, key;
            public int floor;
            public Vector3 centre, door;      // world
            public float yaw;                 // world yaw that looks from the room towards its door
            public Vector3 sofa;              // a place to sit (world)
            public float sofaYaw;
        }

        /// <summary>The flats whose door stands open, keyed "loft-2-E3" (building-floor-side+index).</summary>
        public static readonly Dictionary<string, Flat> OpenFlats = new Dictionary<string, Flat>();
        /// <summary>Named world points for tests and characters: entrances, stair landings, the courtyard.</summary>
        public static readonly Dictionary<string, Vector3> Points = new Dictionary<string, Vector3>();
        /// <summary>World y of every floor of each building.</summary>
        public static readonly Dictionary<string, float[]> FloorLevels = new Dictionary<string, float[]>();

        // which flats are open: (building, floor, side 0 = low z / 1 = high z, index along the corridor)
        static readonly HashSet<string> OpenSet = new HashSet<string> { "loft-2-1-3", "loft-1-0-5", "speicher-3-1-2", "speicher-5-1-4" };

        // ------------------------------------------------------------------ local frame
        // x along the building, z to its left, y absolute. All footprints here are rectangles in their own frame.
        static Vector2 O, X, Z;
        static Transform root;
        static System.Func<float, float, float> groundAt;

        static void SetFrame(Vector2 origin, Vector2 towards)
        {
            O = origin; X = (towards - origin).normalized; Z = new Vector2(-X.y, X.x);
        }
        static Matrix4x4 Frame => Matrix4x4.TRS(new Vector3(O.x, 0, O.y), Quaternion.LookRotation(new Vector3(Z.x, 0, Z.y), Vector3.up), Vector3.one);
        static Vector3 W(float x, float y, float z) => new Vector3(O.x + X.x * x + Z.x * z, y, O.y + X.y * x + Z.y * z);
        static float Yaw(float dx, float dz) { var w = X * dx + Z * dz; return Mathf.Atan2(w.x, w.y) * Mathf.Rad2Deg; }
        static float GroundLocal(float x, float z) { var w = W(x, 0, z); return groundAt(w.x, w.z); }

        public static bool Handles(long id) => id == LoftId || id == SpeicherId;

        /// <summary>A point in a factory's own frame (x along the building, z to its left), in world space.</summary>
        public static Vector3 At(long id, float x, float y, float z)
        {
            Vector2 o = id == LoftId ? new Vector2(-73.9f, 420.0f) : new Vector2(368.8f, 261.2f);
            Vector2 t = id == LoftId ? new Vector2(-102.9f, 360.7f) : new Vector2(411.4f, 235.4f);
            Vector2 xd = (t - o).normalized, zd = new Vector2(-xd.y, xd.x);
            return new Vector3(o.x + xd.x * x + zd.x * z, y, o.y + xd.y * x + zd.y * z);
        }

        public static bool Build(MeshBuilder mb, BuildingData bd, Transform parent, System.Func<float, float, float> ground)
        {
            if (!Handles(bd.id)) return false;
            groundAt = ground;
            if (root == null)
            {
                root = new GameObject("Factories (details)").transform;
                root.SetParent(parent, false);
            }
            var saved = mb.Transform;
            if (bd.id == LoftId)
            {
                SetFrame(new Vector2(-73.9f, 420.0f), new Vector2(-102.9f, 360.7f));
                mb.Transform = Frame;
                Loft(mb);
            }
            else
            {
                SetFrame(new Vector2(368.8f, 261.2f), new Vector2(411.4f, 235.4f));
                mb.Transform = Frame;
                Speicher(mb);
            }
            mb.Transform = saved;
            return true;
        }

        // ------------------------------------------------------------------ building blocks
        struct Hole { public float s0, s1, y0, y1; public Hole(float a, float b, float c, float d) { s0 = a; s1 = b; y0 = c; y1 = d; } }

        static void Slab(MeshBuilder mb, Material m, float x0, float z0, float x1, float z1, float y0, float y1, float uv = 0.5f) =>
            mb.Box(m, new Vector3(Mathf.Min(x0, x1), y0, Mathf.Min(z0, z1)), new Vector3(Mathf.Max(x0, x1), y1, Mathf.Max(z0, z1)), uv);

        /// <summary>A wall along x (at z = c) or along z (at x = c), from s0 to s1, with rectangular holes cut out.</summary>
        static void Pierced(MeshBuilder mb, Material m, bool alongX, float c, float th, float s0, float s1, float y0, float y1, List<Hole> holes, float uv = 0.8f)
        {
            var cuts = new List<float> { s0, s1 };
            if (holes != null) foreach (var h in holes) { cuts.Add(Mathf.Clamp(h.s0, s0, s1)); cuts.Add(Mathf.Clamp(h.s1, s0, s1)); }
            cuts.Sort();
            void Seg(float a, float b, float ya, float yb)
            {
                if (yb - ya < 0.005f || b - a < 0.005f) return;
                if (alongX) mb.Box(m, new Vector3(a, ya, c - th / 2), new Vector3(b, yb, c + th / 2), uv);
                else mb.Box(m, new Vector3(c - th / 2, ya, a), new Vector3(c + th / 2, yb, b), uv);
            }
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float a = cuts[i], b = cuts[i + 1];
                if (b - a < 0.005f) continue;
                float mid = (a + b) * 0.5f;
                bool hole = false;
                if (holes != null)
                    foreach (var h in holes)
                        if (mid > h.s0 && mid < h.s1) { hole = true; Seg(a, b, y0, Mathf.Max(y0, h.y0)); Seg(a, b, Mathf.Min(y1, h.y1), y1); break; }
                if (!hole) Seg(a, b, y0, y1);
            }
        }

        /// <summary>Glass with a steel grid in an opening; out = +1/-1, the side of the wall that faces outside.</summary>
        static void Window(MeshBuilder mb, Material frame, bool alongX, float c, float out_, float s0, float s1, float y0, float y1, int cols, int rows, float bar = 0.06f)
        {
            float pc = c + out_ * 0.06f;
            void B(float a, float b, float ya, float yb, float d0, float d1)
            {
                if (alongX) mb.Box(frame, new Vector3(a, ya, pc + d0), new Vector3(b, yb, pc + d1));
                else mb.Box(frame, new Vector3(pc + d0, ya, a), new Vector3(pc + d1, yb, b));
            }
            if (alongX) mb.Box(Mats.Glass, new Vector3(s0, y0, pc - 0.01f), new Vector3(s1, y1, pc + 0.01f));
            else mb.Box(Mats.Glass, new Vector3(pc - 0.01f, y0, s0), new Vector3(pc + 0.01f, y1, s1));
            for (int k = 0; k <= cols; k++)
            {
                float s = Mathf.Lerp(s0, s1, k / (float)cols);
                float w = k == 0 || k == cols ? bar * 1.4f : bar;
                B(Mathf.Max(s0, s - w / 2), Mathf.Min(s1, s + w / 2), y0, y1, -0.04f, 0.04f);
            }
            for (int k = 0; k <= rows; k++)
            {
                float y = Mathf.Lerp(y0, y1, k / (float)rows);
                float w = k == 0 || k == rows ? bar * 1.4f : bar;
                B(s0, s1, Mathf.Max(y0, y - w / 2), Mathf.Min(y1, y + w / 2), -0.04f, 0.04f);
            }
        }

        /// <summary>Brick filling the top corners of a rectangular opening so that it reads as a round arch.</summary>
        static void ArchFill(MeshBuilder mb, Material brick, Material rim, bool alongX, float c, float th, float out_, float s0, float s1, float top)
        {
            float r = (s1 - s0) * 0.5f, spring = top - r;
            const int N = 5;
            for (int k = 0; k < N; k++)
            {
                float ya = spring + r * k / N, yb = spring + r * (k + 1) / N;
                float hm = r * (k + 0.5f) / N;
                float half = Mathf.Sqrt(Mathf.Max(0, r * r - hm * hm));
                float w = r - half;
                if (w < 0.01f) continue;
                if (alongX)
                {
                    mb.Box(brick, new Vector3(s0, ya, c - th / 2), new Vector3(s0 + w, yb, c + th / 2), 0.8f);
                    mb.Box(brick, new Vector3(s1 - w, ya, c - th / 2), new Vector3(s1, yb, c + th / 2), 0.8f);
                }
                else
                {
                    mb.Box(brick, new Vector3(c - th / 2, ya, s0), new Vector3(c + th / 2, yb, s0 + w), 0.8f);
                    mb.Box(brick, new Vector3(c - th / 2, ya, s1 - w), new Vector3(c + th / 2, yb, s1), 0.8f);
                }
            }
            // a rim of headers round the arch, standing a little proud of the wall
            for (int k = 0; k <= 6; k++)
            {
                float a = Mathf.PI * k / 6f;
                float s = (s0 + s1) * 0.5f - Mathf.Cos(a) * (r + 0.08f), y = spring + Mathf.Sin(a) * (r + 0.08f);
                float o = c + out_ * (th / 2 + 0.03f);
                if (alongX) mb.Box(rim, new Vector3(s - 0.13f, y - 0.1f, o - 0.04f), new Vector3(s + 0.13f, y + 0.1f, o + 0.04f));
                else mb.Box(rim, new Vector3(o - 0.04f, y - 0.1f, s - 0.13f), new Vector3(o + 0.04f, y + 0.1f, s + 0.13f));
            }
        }

        /// <summary>
        /// Switchback stairs in a tower: lanes run along +z from the floor landing (z0..z1) up to a half landing (z2..z3)
        /// and back. Lane A is the first flight, lane B the return flight.
        /// </summary>
        static void Switchback(MeshBuilder mb, Material m, float xa0, float xa1, float xb0, float xb1, float z0, float z1, float z2, float z3, float[] floors)
        {
            for (int i = 0; i < floors.Length; i++) Slab(mb, m, xa0 - 0.05f, z0, xb1 + 0.05f, z1, floors[i] - 0.25f, floors[i]);
            for (int i = 0; i + 1 < floors.Length; i++)
            {
                float f = floors[i], f2 = floors[i + 1], half = (f + f2) * 0.5f;
                int n = Mathf.CeilToInt((half - f) / 0.2f - 0.01f);
                float rise = (half - f) / n, run = (z2 - z1) / n;
                for (int k = 0; k < n; k++)
                {
                    float top = f + rise * (k + 1);
                    Slab(mb, m, xa0, z1 + run * k, xa1, z1 + run * (k + 1) + 0.02f, top - 0.24f, top, 0.5f);
                    float topB = half + rise * (k + 1);
                    Slab(mb, m, xb0, z2 - run * (k + 1) - 0.02f, xb1, z2 - run * k, topB - 0.24f, topB, 0.5f);
                }
                Slab(mb, m, xa0 - 0.05f, z2, xb1 + 0.05f, z3, half - 0.25f, half);
            }
            // the core wall between the lanes, with a handrail cap
            Slab(mb, Mats.PlasterInner, xa1, z1, xb0, z2, floors[0], floors[floors.Length - 1] + 1.0f);
        }

        static Material Mat(Color c, float gloss = 0.2f) => Mats.Colored(c, gloss);

        /// <summary>
        /// One floor of flats: a corridor along x, flats on both sides with partitions, corridor walls with doors (most shut),
        /// furniture in every flat. The hall (stairs side) leaves a gap on one side at one end.
        /// </summary>
        static void FloorOfFlats(MeshBuilder mb, string bname, int floor, float y, float h, float xA, float xB, float zA, float zB,
                                 float cz0, float cz1, int hallSide, float hx0, float hx1, float flatLen, System.Random rng)
        {
            var wallM = Mats.PlasterInner;
            var doorShut = Mat(new Color(0.32f, 0.3f, 0.29f), 0.3f);
            float ceil = y + h - 0.3f;
            for (int side = 0; side < 2; side++)
            {
                float z0 = side == 0 ? zA : cz1, z1 = side == 0 ? cz0 : zB;
                float cw = side == 0 ? cz0 : cz1;                    // the corridor wall
                float r0 = xA, r1 = xB;
                if (side == hallSide)
                {
                    if (hx0 <= xA + 0.2f) r0 = hx1; else r1 = hx0;
                    float hb = hx0 <= xA + 0.2f ? hx1 : hx0;
                    Slab(mb, wallM, hb - 0.075f, z0, hb + 0.075f, z1, y, ceil);   // hall / first flat
                }
                int n = Mathf.Max(1, Mathf.RoundToInt((r1 - r0) / flatLen));
                float fl = (r1 - r0) / n;
                for (int i = 0; i < n; i++)
                {
                    float x0 = r0 + i * fl, x1 = x0 + fl;
                    string key = $"{bname}-{floor}-{side}-{i}";
                    bool open = OpenSet.Contains(key);
                    if (i < n - 1) Slab(mb, wallM, x1 - 0.075f, z0, x1 + 0.075f, z1, y, ceil);
                    float d0 = x0 + 0.9f, d1 = d0 + 1.0f;
                    Pierced(mb, wallM, true, cw, 0.15f, x0, x1, y, ceil, new List<Hole> { new Hole(d0, d1, y - 1f, y + 2.15f) }, 0.5f);
                    float inward = side == 0 ? -1f : 1f;              // from the corridor into the flat
                    if (open)
                    {
                        // the door stands open into the flat
                        Slab(mb, Mat(new Color(0.8f, 0.78f, 0.74f), 0.3f), d0, cw + inward * 0.08f, d0 + 0.05f, cw + inward * 1.02f, y, y + 2.12f);
                    }
                    else
                    {
                        Slab(mb, doorShut, d0, cw - 0.03f, d1, cw + 0.03f, y, y + 2.15f);
                        // handle and a little name plate on the corridor side
                        float cs = cw - inward * 0.05f;
                        Slab(mb, Mats.Metal, d1 - 0.18f, cs - 0.02f, d1 - 0.06f, cs + 0.02f, y + 1.0f, y + 1.04f);
                        Slab(mb, Mats.Paper, d1 + 0.1f, cs - 0.01f, d1 + 0.3f, cs + 0.01f, y + 1.45f, y + 1.53f);
                    }
                    Furnish(mb, rng, x0 + 0.1f, x1 - 0.1f, side == 0 ? z0 + 0.25f : z0 + 0.1f, side == 0 ? z1 - 0.1f : z1 - 0.25f, y, side == 0, d0, d1, open);
                    if (open)
                    {
                        float mx = (x0 + x1) * 0.5f, mz = (z0 + z1) * 0.5f;
                        float dz = cw - mz;
                        var flat = new Flat
                        {
                            building = bname, key = key, floor = floor,
                            centre = W(mx, y + 0.05f, mz), door = W((d0 + d1) * 0.5f, y + 0.05f, cw - inward * 0.8f),
                            yaw = Yaw((d0 + d1) * 0.5f - mx, dz),
                            sofa = W(x1 - 1.3f, y + 0.05f, side == 0 ? z0 + 1.6f : z1 - 1.6f), sofaYaw = Yaw(-1f, 0f),
                        };
                        OpenFlats[key] = flat;
                        // daylight is dim this afternoon: the people at home have a lamp on
                        var l = new GameObject("Flat lamp " + key).AddComponent<Light>();
                        l.transform.SetParent(root, false);
                        l.transform.position = W(mx, ceil - 0.5f, mz);
                        l.type = LightType.Point; l.range = 9f; l.intensity = 0.9f; l.color = new Color(1f, 0.84f, 0.64f);
                        l.shadows = LightShadows.None;
                    }
                }
            }
        }

        /// <summary>A lived-in flat in a few boxes: rug, sofa, table, bed, shelf, kitchen counter, plants.</summary>
        static void Furnish(MeshBuilder mb, System.Random rng, float x0, float x1, float z0, float z1, float y, bool outerIsLowZ, float d0, float d1, bool open)
        {
            float R() => (float)rng.NextDouble();
            Color[] fabrics = { new Color(0.3f, 0.36f, 0.42f), new Color(0.55f, 0.32f, 0.22f), new Color(0.75f, 0.7f, 0.6f), new Color(0.24f, 0.4f, 0.3f), new Color(0.5f, 0.5f, 0.52f) };
            var fab = Mats.Fabric(fabrics[rng.Next(fabrics.Length)]);
            var wood = Mats.Wood;
            var white = Mat(new Color(0.92f, 0.92f, 0.9f), 0.3f);
            // floor: oiled boards over the slab
            Slab(mb, Mats.Parquet, x0, z0, x1, z1, y, y + 0.02f, 0.5f);
            float outerZ = outerIsLowZ ? z0 : z1, innerZ = outerIsLowZ ? z1 : z0, io = outerIsLowZ ? 1f : -1f;   // io: from the windows inwards
            // sofa facing the windows' side wall, a low table and a rug
            float sx = x1 - 0.95f, sz = Mathf.Lerp(outerZ, innerZ, 0.3f);
            Slab(mb, fab, sx - 0.45f, sz - 1.0f, sx + 0.45f, sz + 1.0f, y, y + 0.45f);
            Slab(mb, fab, sx + 0.25f, sz - 1.0f, sx + 0.45f, sz + 1.0f, y, y + 0.85f);
            Slab(mb, Mats.Fabric(fabrics[rng.Next(fabrics.Length)] * 0.8f), sx - 2.6f, sz - 1.1f, sx - 0.6f, sz + 1.1f, y + 0.02f, y + 0.03f);
            Slab(mb, wood, sx - 1.8f, sz - 0.45f, sx - 1.0f, sz + 0.45f, y, y + 0.4f);
            // dining table with four chairs near the windows
            float tx = x0 + 1.6f + R() * 0.6f, tz = outerZ + io * 1.4f;
            Slab(mb, wood, tx - 0.8f, tz - 0.45f, tx + 0.8f, tz + 0.45f, y + 0.72f, y + 0.76f);
            Slab(mb, Mats.Anthracite, tx - 0.05f, tz - 0.05f, tx + 0.05f, tz + 0.05f, y, y + 0.72f);
            foreach (var cx in new[] { -0.45f, 0.45f })
                foreach (var cz in new[] { -0.7f, 0.7f })
                    Slab(mb, Mats.Anthracite, tx + cx - 0.2f, tz + cz - 0.2f, tx + cx + 0.2f, tz + cz + 0.2f, y + 0.42f, y + 0.46f);
            // bed in the inner corner away from the door
            float bx = d1 + 1.4f < x1 - 2.4f ? x1 - 1.2f : x0 + 1.2f, bz = innerZ - io * 1.3f;
            if (Mathf.Abs(bz - sz) < 2.2f) bz = sz - io * 2.3f;
            Slab(mb, white, bx - 0.8f, bz - 1.0f, bx + 0.8f, bz + 1.0f, y, y + 0.48f);
            Slab(mb, Mats.Fabric(fabrics[rng.Next(fabrics.Length)]), bx - 0.82f, bz - 0.3f, bx + 0.82f, bz + 1.02f, y + 0.48f, y + 0.55f);
            // kitchen counter along the corridor wall, next to the door
            float kx0 = d1 + 0.3f, kx1 = Mathf.Min(x1 - 0.2f, kx0 + 2.4f);
            if (kx1 - kx0 > 1f)
            {
                Slab(mb, white, kx0, innerZ - io * 0.62f, kx1, innerZ - io * 0.02f, y, y + 0.9f);
                Slab(mb, Mats.Anthracite, kx0, innerZ - io * 0.64f, kx1, innerZ - io * 0.02f, y + 0.9f, y + 0.94f);
            }
            // a tall shelf of books and a big plant by the window
            float shx = x0 + 0.2f;
            Slab(mb, wood, shx, innerZ - io * 2.6f, shx + 0.35f, innerZ - io * 1.0f, y, y + 2.0f);
            var leaves = Mats.Colored(new Color(0.2f, 0.42f, 0.18f), 0.1f);
            float px = x1 - 0.5f, pz = outerZ + io * 0.5f;
            Slab(mb, Mats.Colored(new Color(0.75f, 0.45f, 0.3f), 0.1f), px - 0.2f, pz - 0.2f, px + 0.2f, pz + 0.2f, y, y + 0.4f);
            Slab(mb, leaves, px - 0.35f, pz - 0.35f, px + 0.35f, pz + 0.35f, y + 0.4f, y + 1.3f + R() * 0.4f);
        }

        static void Label(string text, Vector3 pos, float yaw, float size, Color c, FontStyle style = FontStyle.Bold)
        {
            var go = new GameObject("Graffiti " + text);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var t = Resources.Load<Material>("Materials/Text");
            tm.GetComponent<MeshRenderer>().sharedMaterial = t != null ? new Material(t) { mainTexture = tm.font.material.mainTexture } : tm.font.material;
            tm.fontSize = 96; tm.characterSize = size; tm.fontStyle = style;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = c;
        }

        // ================================================================== the loft factory, Glasbläserallee
        static void Loft(MeshBuilder mb)
        {
            const float L = 66f, D = 16.35f, H = 3.6f, th = 0.45f;
            float G = Site.GroundY + 0.05f;
            float[] f = { G, G + H, G + 2 * H, G + 3 * H };
            float topH = 3.2f, roofTop = f[3] + topH;
            FloorLevels["loft"] = f;
            var brick = Mats.BrickTinted(new Color(0.72f, 0.62f, 0.6f));
            var brickDark = Mats.BrickTinted(new Color(0.5f, 0.42f, 0.4f));
            var white = Mat(new Color(0.93f, 0.94f, 0.94f), 0.45f);
            var steel = Mats.Metallic(new Color(0.16f, 0.17f, 0.18f), 0.4f, 0.6f);
            var corten = Mats.Colored(new Color(0.5f, 0.24f, 0.1f), 0.12f);
            var concrete = Mats.Concrete;

            // ---- slabs (the brick hall has three floors, the top storey sits on the roof)
            Slab(mb, concrete, 0.2f, 0.2f, L - 0.2f, D - 0.2f, G - 0.6f, G);
            Slab(mb, concrete, 0.2f, 0.2f, L - 0.2f, D - 0.2f, f[1] - 0.3f, f[1]);
            Slab(mb, concrete, 0.2f, 0.2f, L - 0.2f, D - 0.2f, f[2] - 0.3f, f[2]);
            Slab(mb, Mats.Roof, -0.05f, -0.05f, L + 0.05f, D + 0.05f, f[3] - 0.35f, f[3]);

            // ---- brick walls with the big white steel-grid windows
            int bays = 16; float bay = L / bays;
            for (int s = 0; s < 3; s++)
            {
                float y0 = s == 0 ? G - 0.6f : f[s], y1 = f[s + 1];
                float sill = f[s] + (s == 0 ? 0.45f : 0.6f), head = f[s] + 3.1f;
                foreach (int side in new[] { 0, 1 })
                {
                    float c = side == 0 ? 0f : D, out_ = side == 0 ? -1f : 1f;
                    var holes = new List<Hole>();
                    for (int i = 0; i < bays; i++)
                    {
                        float x0 = (i + 0.5f) * bay - 1.5f, x1 = x0 + 3.0f;
                        if (side == 1 && i == 0) { holes.Add(new Hole(0.8f, 3.0f, f[s], f[s] + 2.4f)); continue; }     // the stair tower
                        if (side == 1 && s < 2 && x1 > 42.8f && x0 < 47.2f) continue;                                     // the annex in front
                        holes.Add(new Hole(x0, x1, sill, head));
                        Window(mb, white, true, c, out_, x0, x1, sill, head, 4, 4);
                    }
                    Pierced(mb, brick, true, c, th, -th / 2, L + th / 2, y0, y1, holes);
                }
                // the ends: north has the entrance at the corridor, south three windows
                foreach (int end in new[] { 0, 1 })
                {
                    float c = end == 0 ? 0f : L, out_ = end == 0 ? -1f : 1f;
                    var holes = new List<Hole>();
                    foreach (var zc in new[] { 2.9f, 13.45f })
                    {
                        holes.Add(new Hole(zc - 1.5f, zc + 1.5f, sill, head));
                        Window(mb, white, false, c, out_, zc - 1.5f, zc + 1.5f, sill, head, 4, 4);
                    }
                    if (end == 0 && s == 0)
                    {
                        holes.Add(new Hole(7.2f, 9.2f, f[0], f[0] + 2.6f));   // the open entrance into the corridor
                        Window(mb, steel, false, c, out_, 7.2f, 9.2f, f[0] + 2.6f, f[0] + 3.1f, 2, 1);
                        holes[holes.Count - 1] = new Hole(7.2f, 9.2f, f[0], f[0] + 3.1f);
                    }
                    else
                    {
                        holes.Add(new Hole(7.2f, 9.2f, sill, head));
                        Window(mb, white, false, c, out_, 7.2f, 9.2f, sill, head, 2, 4);
                    }
                    Pierced(mb, brick, false, c, th, th / 2, D - th / 2, y0, y1, holes);
                }
                // a darker brick band at each floor line
                if (s > 0)
                {
                    Slab(mb, brickDark, -0.3f, -0.3f, L + 0.3f, -0.2f, f[s] - 0.15f, f[s] + 0.1f, 0.8f);
                    Slab(mb, brickDark, -0.3f, D + 0.2f, L + 0.3f, D + 0.3f, f[s] - 0.15f, f[s] + 0.1f, 0.8f);
                }
            }
            // parapet coping round the roof terrace, and the black bar railing on top
            var coping = Mat(new Color(0.55f, 0.55f, 0.53f), 0.2f);
            Pierced(mb, brick, true, 0f, th, -th / 2, L + th / 2, f[3], f[3] + 0.35f, null);
            Pierced(mb, brick, true, D, th, -th / 2, L + th / 2, f[3], f[3] + 0.35f, new List<Hole> { new Hole(0.8f, 3.0f, f[3] - 1f, f[3] + 5f) });
            Pierced(mb, brick, false, 0f, th, th / 2, D - th / 2, f[3], f[3] + 0.35f, null);
            Pierced(mb, brick, false, L, th, th / 2, D - th / 2, f[3], f[3] + 0.35f, null);
            Slab(mb, coping, -0.3f, -0.3f, L + 0.3f, 0.3f, f[3] + 0.35f, f[3] + 0.45f);
            Slab(mb, coping, -0.3f, D - 0.3f, 0.8f, D + 0.3f, f[3] + 0.35f, f[3] + 0.45f);
            Slab(mb, coping, 3.0f, D - 0.3f, L + 0.3f, D + 0.3f, f[3] + 0.35f, f[3] + 0.45f);
            Slab(mb, coping, -0.3f, 0.3f, 0.3f, D - 0.3f, f[3] + 0.35f, f[3] + 0.45f);
            Slab(mb, coping, L - 0.3f, 0.3f, L + 0.3f, D - 0.3f, f[3] + 0.35f, f[3] + 0.45f);
            Railing(mb, steel, true, 0.05f, 0f, L, f[3] + 0.45f, 1.0f);
            Railing(mb, steel, true, D - 0.05f, 3.4f, L, f[3] + 0.45f, 1.0f);
            Railing(mb, steel, false, 0.05f, 0f, D, f[3] + 0.45f, 1.0f);
            Railing(mb, steel, false, L - 0.05f, 0f, D, f[3] + 0.45f, 1.0f);

            // ---- the recessed dark top storey: dark metal, floor-to-ceiling glass, a roof terrace all round
            float tx0 = 0.9f, tx1 = L - 0.9f, tz0 = 1.9f, tz1 = 14.6f;
            {
                var dark = Mats.Metallic(new Color(0.2f, 0.21f, 0.22f), 0.35f, 0.5f);
                foreach (int side in new[] { 0, 1 })
                {
                    float c = side == 0 ? tz0 : tz1, out_ = side == 0 ? -1f : 1f;
                    var holes = new List<Hole>();
                    for (float x = tx0 + 0.6f; x + 2.4f < tx1 - 0.4f; x += 3.2f)
                    {
                        if (side == 1 && x < 3.4f) { holes.Add(new Hole(1.0f, 2.8f, f[3], f[3] + 2.3f)); continue; }   // door to the tower
                        holes.Add(new Hole(x, x + 2.4f, f[3] + 0.05f, f[3] + 2.55f));
                        Window(mb, steel, true, c, out_, x, x + 2.4f, f[3] + 0.05f, f[3] + 2.55f, 2, 1, 0.07f);
                    }
                    Pierced(mb, dark, true, c, 0.25f, tx0, tx1, f[3], roofTop, holes, 0.5f);
                }
                foreach (int end in new[] { 0, 1 })
                {
                    float c = end == 0 ? tx0 : tx1, out_ = end == 0 ? -1f : 1f;
                    var holes = new List<Hole> { new Hole(4.5f, 7.0f, f[3] + 0.05f, f[3] + 2.55f), new Hole(9.4f, 11.9f, f[3] + 0.05f, f[3] + 2.55f) };
                    Window(mb, steel, false, c, out_, 4.5f, 7.0f, f[3] + 0.05f, f[3] + 2.55f, 2, 1, 0.07f);
                    Window(mb, steel, false, c, out_, 9.4f, 11.9f, f[3] + 0.05f, f[3] + 2.55f, 2, 1, 0.07f);
                    Pierced(mb, dark, false, c, 0.25f, tz0, tz1, f[3], roofTop, holes, 0.5f);
                }
                Slab(mb, dark, tx0 - 0.4f, tz0 - 0.4f, tx1 + 0.4f, tz1 + 0.4f, roofTop, roofTop + 0.3f);
                // planters and potted trees on the terrace along both long sides
                var planter = Mats.Metallic(new Color(0.25f, 0.26f, 0.27f), 0.3f, 0.4f);
                var green = Mats.Colored(new Color(0.22f, 0.42f, 0.2f), 0.08f);
                var rng = new System.Random(141);
                for (float x = 4f; x < L - 3f; x += 5.5f)
                {
                    foreach (var z in new[] { 0.9f, D - 0.9f })
                    {
                        if (z > D / 2 && x < 4.5f) continue;
                        Slab(mb, planter, x - 0.6f, z - 0.35f, x + 0.6f, z + 0.35f, f[3], f[3] + 0.5f);
                        float hh = 0.4f + (float)rng.NextDouble() * 0.9f;
                        Slab(mb, green, x - 0.55f, z - 0.3f, x + 0.55f, z + 0.3f, f[3] + 0.5f, f[3] + 0.5f + hh);
                    }
                    // a parasol and two chairs here and there
                    if (rng.Next(3) == 0)
                    {
                        float z = D - 1.3f + 0.1f;
                        Slab(mb, Mats.Anthracite, x + 1.5f, z - 0.03f, x + 1.56f, z + 0.03f, f[3], f[3] + 2.2f);
                        Slab(mb, Mats.Fabric(new Color(0.9f, 0.88f, 0.82f)), x + 0.4f, z - 0.9f, x + 2.6f, z + 0.9f, f[3] + 2.2f, f[3] + 2.26f);
                    }
                }
            }

            // ---- floors of lofts: corridor z 7.0-9.4; the hall to the stair tower at the north end on the courtyard side
            var rngF = new System.Random(586);
            for (int s = 0; s < 3; s++)
                FloorOfFlats(mb, "loft", s, f[s], H, 0.25f, L - 0.25f, 0.25f, D - 0.25f, 7.0f, 9.4f, 1, 0.25f, 3.5f, 8f, rngF);
            FloorOfFlats(mb, "loft", 3, f[3], topH, tx0 + 0.15f, tx1 - 0.15f, tz0 + 0.15f, tz1 - 0.15f, 7.0f, 9.4f, 1, tx0 + 0.15f, 3.5f, 8f, rngF);

            // ---- the corten stair tower on the courtyard side at the north end
            {
                float x0 = 0.5f, x1 = 3.3f, z0 = D, z1 = 24.6f, top = roofTop + 0.6f;
                // north face: the door at the bottom; slit windows up the east face
                Pierced(mb, corten, false, x0 + 0.1f, 0.2f, z0, z1, G - 0.4f, top, new List<Hole> { new Hole(16.75f, 17.8f, G, G + 2.3f) }, 0.5f);
                Pierced(mb, corten, false, x1 - 0.1f, 0.2f, z0, z1, G - 0.4f, top, null, 0.5f);
                var slits = new List<Hole>();
                Pierced(mb, corten, true, z1 - 0.1f, 0.2f, x0, x1, G - 0.4f, top, new List<Hole> { new Hole(1.6f, 2.2f, G + 1.2f, top - 1.2f) }, 0.5f);
                Window(mb, steel, true, z1 - 0.1f, 1f, 1.6f, 2.2f, G + 1.2f, top - 1.2f, 1, 12, 0.05f);
                // above the roof terrace the tower has its own wall towards the hall, with a door onto the terrace
                Pierced(mb, corten, true, z0 + 0.1f, 0.2f, x0, x1, f[3] + 0.35f, top, new List<Hole> { new Hole(0.8f, 3.0f, f[3], f[3] + 2.3f) }, 0.5f);
                Slab(mb, corten, x0 - 0.1f, z0 - 0.1f, x1 + 0.1f, z1 + 0.1f, top, top + 0.15f);
                // vertical corten fins on the outside
                for (float z = z0 + 0.6f; z < z1 - 0.3f; z += 1.1f)
                    Slab(mb, corten, x0 - 0.12f, z - 0.04f, x0, z + 0.04f, G, top);
                Switchback(mb, concrete, 0.7f, 1.85f, 1.95f, 3.1f, z0 + 0.22f, 17.85f, 22.85f, 24.5f, f);
                Points["loft tower door"] = W(x0 - 1.2f, G, 17.25f);
                Points["loft tower landing"] = W(1.3f, G + 0.05f, 17.3f);
                Points["loft tower top"] = W(2.0f, f[3] + 0.05f, 17.2f);
                Points["loft terrace"] = W(20f, f[3] + 0.05f, D - 1.0f);
            }
            Points["loft entrance"] = W(-2.5f, G, 8.2f);
            Points["loft corridor 1"] = W(30f, f[1] + 0.05f, 8.2f);

            // ---- the dark steel gallery along the courtyard at the first floor, on slim posts
            foreach (var (gx0, gx1) in new[] { (4.3f, 42.6f), (47.4f, 65.6f) })
            {
                Slab(mb, steel, gx0, D + th / 2, gx1, D + 2.0f, f[1] - 0.2f, f[1] - 0.05f);
                Railing(mb, steel, true, D + 1.95f, gx0, gx1, f[1] - 0.05f, 1.05f);
                for (float x = gx0 + 0.1f; x < gx1; x += 4.125f)
                    Slab(mb, steel, x, D + 1.8f, x + 0.14f, D + 1.94f, G, f[1] - 0.2f);
            }

            // ---- the small gabled brick annex in front, with WBR sprayed on its side
            {
                float x0 = 43.0f, x1 = 47.0f, z0 = D, z1 = 26.5f, eave = G + 4.2f, ridge = G + 6.4f, xm = (x0 + x1) * 0.5f;
                Pierced(mb, brick, false, x0 + 0.18f, 0.36f, z0 + 0.2f, z1, G - 0.4f, eave, new List<Hole> { new Hole(19.5f, 21.5f, G + 1.0f, G + 2.8f) });
                Window(mb, white, false, x0 + 0.18f, -1f, 19.5f, 21.5f, G + 1.0f, G + 2.8f, 3, 3);
                Pierced(mb, brick, false, x1 - 0.18f, 0.36f, z0 + 0.2f, z1, G - 0.4f, eave, null);
                Pierced(mb, brick, true, z1 - 0.18f, 0.36f, x0, x1, G - 0.4f, eave, new List<Hole> { new Hole(xm - 0.6f, xm + 0.6f, G, G + 2.4f) });
                Slab(mb, steel, xm - 0.6f, z1 - 0.2f, xm + 0.6f, z1 - 0.14f, G, G + 2.4f);   // a steel door
                // the gable (stepped brick courses) and the roof
                for (int k = 0; k < 8; k++)
                {
                    float ya = eave + (ridge - eave) * k / 8f, yb = eave + (ridge - eave) * (k + 1) / 8f;
                    float inset = (x1 - x0) * 0.5f * (k + 0.5f) / 8f;
                    Slab(mb, brick, x0 + inset, z1 - 0.36f, x1 - inset, z1, ya, yb, 0.8f);
                }
                var roofM = Mats.RoofTiles(new Color(0.3f, 0.3f, 0.32f));
                Vector3 a0 = new Vector3(x0 - 0.3f, eave - 0.2f, z0), a1 = new Vector3(x0 - 0.3f, eave - 0.2f, z1 + 0.3f);
                Vector3 r0 = new Vector3(xm, ridge + 0.1f, z0), r1 = new Vector3(xm, ridge + 0.1f, z1 + 0.3f);
                Vector3 b0 = new Vector3(x1 + 0.3f, eave - 0.2f, z0), b1 = new Vector3(x1 + 0.3f, eave - 0.2f, z1 + 0.3f);
                mb.Quad(roofM, a0, r0, r1, a1, 0.5f); mb.Quad(roofM, a1, r1, r0, a0, 0.5f);
                mb.Quad(roofM, r0, b0, b1, r1, 0.5f); mb.Quad(roofM, r1, b1, b0, r0, 0.5f);
                Label("WBR", W(x0 - 0.03f, G + 2.2f, 23.6f), Yaw(1f, 0f) + 0f, 0.09f, new Color(0.95f, 0.95f, 0.98f));
                Label("~ wbr ~", W(x0 - 0.03f, G + 1.1f, 24.6f), Yaw(1f, 0f), 0.04f, new Color(0.95f, 0.45f, 0.7f), FontStyle.Italic);
            }

            Courtyard(mb, G);
        }

        /// <summary>A bar railing (cutout bar texture) with posts and a top rail, along x (at z = c) or along z (at x = c).</summary>
        static void Railing(MeshBuilder mb, Material steel, bool alongX, float c, float s0, float s1, float y, float h)
        {
            var bars = Mats.BarFence;
            if (alongX)
            {
                mb.Quad(bars, new Vector3(s0, y, c), new Vector3(s0, y + h, c), new Vector3(s1, y + h, c), new Vector3(s1, y, c),
                        new Vector2(0, 0), new Vector2(0, 1), new Vector2((s1 - s0) / 1.2f, 1), new Vector2((s1 - s0) / 1.2f, 0));
                mb.Quad(bars, new Vector3(s1, y, c), new Vector3(s1, y + h, c), new Vector3(s0, y + h, c), new Vector3(s0, y, c),
                        new Vector2(0, 0), new Vector2(0, 1), new Vector2((s1 - s0) / 1.2f, 1), new Vector2((s1 - s0) / 1.2f, 0));
                mb.Box(steel, new Vector3(s0, y + h, c - 0.03f), new Vector3(s1, y + h + 0.05f, c + 0.03f));
                for (float s = s0; s <= s1 + 0.01f; s += 2.0f) mb.Box(steel, new Vector3(s - 0.03f, y, c - 0.03f), new Vector3(s + 0.03f, y + h, c + 0.03f));
            }
            else
            {
                mb.Quad(bars, new Vector3(c, y, s0), new Vector3(c, y + h, s0), new Vector3(c, y + h, s1), new Vector3(c, y, s1),
                        new Vector2(0, 0), new Vector2(0, 1), new Vector2((s1 - s0) / 1.2f, 1), new Vector2((s1 - s0) / 1.2f, 0));
                mb.Quad(bars, new Vector3(c, y, s1), new Vector3(c, y + h, s1), new Vector3(c, y + h, s0), new Vector3(c, y, s0),
                        new Vector2(0, 0), new Vector2(0, 1), new Vector2((s1 - s0) / 1.2f, 1), new Vector2((s1 - s0) / 1.2f, 0));
                mb.Box(steel, new Vector3(c - 0.03f, y + h, s0), new Vector3(c + 0.03f, y + h + 0.05f, s1));
                for (float s = s0; s <= s1 + 0.01f; s += 2.0f) mb.Box(steel, new Vector3(c - 0.03f, y, s - 0.03f), new Vector3(c + 0.03f, y + h, s + 0.03f));
            }
        }

        /// <summary>The loft's front yard to Glasbläserallee: sand, raised beds, sunflowers, shrubs and an anthracite bar fence.</summary>
        static void Courtyard(MeshBuilder mb, float G)
        {
            const float D = 16.35f, fz = 36.6f;
            var rng = new System.Random(2022);
            float R() => (float)rng.NextDouble();
            var sand = Mats.Colored(new Color(0.82f, 0.74f, 0.58f), 0.03f);
            var anth = Mats.Metallic(new Color(0.18f, 0.19f, 0.2f), 0.35f, 0.5f);
            float gy = GroundLocal(30f, 26f);
            // sand over the whole yard, a paved strip along the building
            Slab(mb, sand, 3.5f, D + 0.2f, 70f, fz - 0.3f, gy - 0.1f, gy + 0.04f, 0.25f);
            Slab(mb, Mats.Sidewalk, 3.5f, D + 0.2f, 66f, D + 2.2f, gy - 0.1f, gy + 0.06f, 0.5f);
            // the fence along the street, with two gates (the service path and the footpath)
            foreach (var (a, b) in new[] { (-6f, 21.6f), (23.8f, 29.4f), (31.4f, 74f) })
            {
                float y = GroundLocal((a + b) * 0.5f, fz);
                Railing(mb, anth, true, fz, a, b, y, 1.7f);
            }
            Railing(mb, anth, false, 74f, D - 2f, fz, GroundLocal(74f, 26f), 1.7f);
            // raised beds of rough timber with vegetables and flowers
            var timber = Mats.Wood;
            var leaf = Mats.Colored(new Color(0.24f, 0.46f, 0.2f), 0.06f);
            var flower = new[] { Mats.Colored(new Color(0.9f, 0.3f, 0.45f), 0.1f), Mats.Colored(new Color(0.95f, 0.85f, 0.3f), 0.1f), Mats.Colored(new Color(0.6f, 0.4f, 0.85f), 0.1f) };
            foreach (var x in new[] { 12f, 19f, 36f, 52f, 59f })
            {
                float z = 27f + R() * 3f;
                Slab(mb, timber, x - 1.5f, z - 0.6f, x + 1.5f, z + 0.6f, gy, gy + 0.5f);
                Slab(mb, leaf, x - 1.4f, z - 0.5f, x + 1.4f, z + 0.5f, gy + 0.5f, gy + 0.75f);
                for (int k = 0; k < 6; k++)
                {
                    float px = x - 1.2f + R() * 2.4f, pz = z - 0.35f + R() * 0.7f;
                    Slab(mb, flower[rng.Next(3)], px - 0.08f, pz - 0.08f, px + 0.08f, pz + 0.08f, gy + 0.75f, gy + 0.9f + R() * 0.15f);
                }
            }
            // sunflowers along the inside of the fence, heads turned to the street (the afternoon sun)
            var stalk = Mats.Colored(new Color(0.3f, 0.48f, 0.18f), 0.05f);
            var petals = Mats.Colored(new Color(0.98f, 0.78f, 0.1f), 0.1f);
            var seeds = Mats.Colored(new Color(0.3f, 0.18f, 0.08f), 0.05f);
            for (float x = 2f; x < 72f; x += 1.3f + R() * 2.2f)
            {
                if (x > 20.6f && x < 24.8f || x > 28.4f && x < 32.4f) continue;
                float z = fz - 0.8f - R() * 0.8f, h = 1.5f + R() * 0.9f;
                Slab(mb, stalk, x - 0.025f, z - 0.025f, x + 0.025f, z + 0.025f, gy, gy + h);
                Slab(mb, leaf, x - 0.25f, z - 0.03f, x + 0.25f, z + 0.03f, gy + h * 0.5f, gy + h * 0.5f + 0.12f);
                Slab(mb, petals, x - 0.2f, z + 0.03f, x + 0.2f, z + 0.08f, gy + h - 0.2f, gy + h + 0.2f);
                Slab(mb, seeds, x - 0.11f, z + 0.08f, x + 0.11f, z + 0.1f, gy + h - 0.11f, gy + h + 0.11f);
            }
            // shrubs, a young tree and a long table with benches
            for (int k = 0; k < 14; k++)
            {
                float x = 5f + R() * 62f, z = D + 3f + R() * 4f;
                if (x > 41.5f && x < 48.5f) continue;
                float s = 0.5f + R() * 0.6f;
                Slab(mb, leaf, x - s, z - s, x + s, z + s, gy, gy + s * 1.6f);
            }
            Slab(mb, timber, 26f, 22.6f, 32f, 23.6f, gy + 0.72f, gy + 0.78f);
            foreach (var z in new[] { 22.0f, 24.2f }) Slab(mb, timber, 26.2f, z - 0.18f, 31.8f, z + 0.18f, gy + 0.42f, gy + 0.46f);
            foreach (var x in new[] { 26.6f, 31.4f }) Slab(mb, timber, x - 0.05f, 22.8f, x + 0.05f, 23.4f, gy, gy + 0.72f);
            Points["loft courtyard"] = W(33f, gy + 0.05f, 30f);
            Points["loft street"] = W(30.4f, GroundLocal(30.4f, 44f), 44f);
        }

        // ================================================================== Palmkernölspeicher, Am Speicher 11-15
        static void Speicher(MeshBuilder mb)
        {
            const float L = 49.3f, D = 14.4f, th = 0.6f;
            float G = Site.GroundY + 0.05f;
            float[] f = { G, G + 3.6f, G + 6.7f, G + 9.8f, G + 12.9f, G + 16.0f };
            float eave = G + 19.1f, ridge = eave + 5.6f;
            FloorLevels["speicher"] = f;
            var brick = Mats.BrickTinted(new Color(1f, 0.9f, 0.82f));
            var band = Mats.BrickTinted(new Color(0.78f, 0.62f, 0.55f));
            var rim = Mats.BrickTinted(new Color(0.9f, 0.7f, 0.6f));
            var frame = Mats.Colored(new Color(0.17f, 0.18f, 0.19f), 0.3f);
            var concrete = Mats.Concrete;

            // ---- slabs and a quay plinth down into the water on the north side
            Slab(mb, concrete, 0.3f, 0.3f, L - 0.3f, D - 0.3f, G - 0.6f, G);
            for (int s = 1; s < f.Length; s++) Slab(mb, concrete, 0.3f, 0.3f, L - 0.3f, D - 0.3f, f[s] - 0.3f, f[s]);
            Slab(mb, concrete, 0.3f, 0.3f, L - 0.3f, D - 0.3f, eave - 0.3f, eave);
            Pierced(mb, band, true, -0.06f, 0.72f, -0.42f, L + 0.42f, -3.5f, G + 0.7f, null);
            Pierced(mb, band, true, D + 0.06f, 0.72f, -0.42f, L + 0.42f, -3.5f, G + 0.7f, null);
            Pierced(mb, band, false, -0.06f, 0.72f, 0.3f, D - 0.3f, -3.5f, G + 0.7f, null);
            Pierced(mb, band, false, L + 0.06f, 0.72f, 0.3f, D - 0.3f, -3.5f, G + 0.7f, new List<Hole> { new Hole(0.55f, 1.75f, G - 1f, G + 2.3f) });

            // ---- walls: big arched openings below, rows of small arched windows above
            for (int s = 0; s < f.Length; s++)
            {
                float y0 = s == 0 ? G + 0.7f : f[s], y1 = s == f.Length - 1 ? eave : f[s + 1];
                bool big = s == 0;
                float w = big ? 2.2f : 1.3f, sill = big ? f[s] + 0.75f : f[s] + 0.85f, top = big ? f[s] + 3.25f : f[s] + 2.7f;
                foreach (int side in new[] { 0, 1 })
                {
                    float c = side == 0 ? 0f : D, out_ = side == 0 ? -1f : 1f;
                    var holes = new List<Hole>();
                    int bays = 15; float bay = L / bays;
                    for (int i = 0; i < bays; i++)
                    {
                        float xc = (i + 0.5f) * bay, x0 = xc - w / 2, x1 = xc + w / 2;
                        bool door = big && side == 0 && i % 4 == 1;
                        float b = door ? f[s] : sill;
                        holes.Add(new Hole(x0, x1, door ? y0 - 1f : b, top));
                        if (door) Slab(mb, i == 5 ? Mats.Colored(new Color(0.88f, 0.45f, 0.12f), 0.3f) : Mats.Metallic(new Color(0.3f, 0.32f, 0.33f), 0.3f, 0.5f),
                                       x0, c - 0.05f, x1, c + 0.05f, f[s], top - w / 2);
                        else Window(mb, frame, true, c, out_, x0, x1, b, top - w / 2, 2, big ? 3 : 2, 0.05f);
                        Window(mb, frame, true, c, out_, x0, x1, top - w / 2, top, 2, 1, 0.05f);
                        ArchFill(mb, brick, rim, true, c, th, out_, x0, x1, top);
                    }
                    Pierced(mb, brick, true, c, th, -th / 2, L + th / 2, y0, y1, holes);
                }
                foreach (int end in new[] { 0, 1 })
                {
                    float c = end == 0 ? 0f : L, out_ = end == 0 ? -1f : 1f;
                    var holes = new List<Hole>();
                    for (int i = 0; i < 4; i++)
                    {
                        float zc = (i + 0.5f) * (D / 4), z0 = zc - w / 2, z1 = zc + w / 2;
                        if (end == 1 && zc < 6.6f)
                        {
                            if (i == 0) holes.Add(new Hole(0.55f, 1.75f, f[s], f[s] + 2.3f));     // into the stair tower
                            continue;
                        }
                        holes.Add(new Hole(z0, z1, sill, top));
                        Window(mb, frame, false, c, out_, z0, z1, sill, top - w / 2, 2, big ? 3 : 2, 0.05f);
                        Window(mb, frame, false, c, out_, z0, z1, top - w / 2, top, 2, 1, 0.05f);
                        ArchFill(mb, brick, rim, false, c, th, out_, z0, z1, top);
                    }
                    Pierced(mb, brick, false, c, th, th / 2, D - th / 2, y0, y1, holes);
                }
                // cornice band at each floor
                if (s > 0)
                {
                    Slab(mb, band, -0.42f, -0.42f, L + 0.42f, -0.28f, f[s] - 0.22f, f[s] + 0.08f, 0.8f);
                    Slab(mb, band, -0.42f, D + 0.28f, L + 0.42f, D + 0.42f, f[s] - 0.22f, f[s] + 0.08f, 0.8f);
                    Slab(mb, band, -0.42f, -0.42f, -0.28f, D + 0.42f, f[s] - 0.22f, f[s] + 0.08f, 0.8f);
                    Slab(mb, band, L + 0.28f, -0.42f, L + 0.42f, D + 0.42f, f[s] - 0.22f, f[s] + 0.08f, 0.8f);
                }
            }
            // a heavy corbelled cornice at the eaves
            for (int k = 0; k < 3; k++)
            {
                float o = 0.35f + k * 0.12f, y = eave - 0.6f + k * 0.2f;
                Slab(mb, band, -o, -o, L + o, -o + 0.3f, y, y + 0.22f, 0.8f);
                Slab(mb, band, -o, D + o - 0.3f, L + o, D + o, y, y + 0.22f, 0.8f);
            }
            // pilaster strips up the long sides
            for (int i = 0; i <= 15; i += 3)
            {
                float x = i * (L / 15);
                foreach (var c in new[] { -0.3f - 0.06f, D + 0.3f + 0.06f })
                    Slab(mb, brick, x - 0.3f, c - 0.06f, x + 0.3f, c + 0.06f, G + 0.7f, eave - 0.6f, 0.8f);
            }

            // ---- pitched roof between two stepped gables
            var roofM = Mats.RoofTiles(new Color(0.45f, 0.47f, 0.5f));
            {
                Vector3 a0 = new Vector3(0.3f, eave, -0.4f), a1 = new Vector3(L - 0.3f, eave, -0.4f);
                Vector3 r0 = new Vector3(0.3f, ridge, D / 2), r1 = new Vector3(L - 0.3f, ridge, D / 2);
                Vector3 b0 = new Vector3(0.3f, eave, D + 0.4f), b1 = new Vector3(L - 0.3f, eave, D + 0.4f);
                mb.Quad(roofM, a1, a0, r0, r1, 0.5f);
                mb.Quad(roofM, b0, b1, r1, r0, 0.5f);
                // dormer-like roof lights for the attic studios
                for (float x = 6f; x < L - 5f; x += 8f)
                    foreach (var side in new[] { -1f, 1f })
                    {
                        float zc = D / 2 + side * 3.6f, yc = Mathf.Lerp(ridge, eave, 3.6f / (D / 2 + 0.4f));
                        mb.Box(Mats.Glass, new Vector3(x - 0.6f, yc - 0.05f, zc - 0.5f), new Vector3(x + 0.6f, yc + 0.18f, zc + 0.5f));
                    }
            }
            foreach (int end in new[] { 0, 1 })
            {
                float c0 = end == 0 ? -0.3f : L - 0.3f, c1 = c0 + 0.6f, out_ = end == 0 ? -1f : 1f;
                const int steps = 6;
                for (int k = 0; k < steps; k++)
                {
                    float inset = k * (D / 2 - 1.2f) / (steps - 1);
                    float ya = eave + (ridge + 1.4f - eave) * k / steps, yb = eave + (ridge + 1.4f - eave) * (k + 1) / steps;
                    Slab(mb, brick, c0, inset - 0.3f, c1, D - inset + 0.3f, ya, yb, 0.8f);
                    // stone coping on each step
                    var cap = Mats.Colored(new Color(0.62f, 0.6f, 0.56f), 0.1f);
                    float nextInset = (k + 1) * (D / 2 - 1.2f) / (steps - 1);
                    if (k == steps - 1) nextInset = D / 2;
                    Slab(mb, cap, c0 - 0.05f, inset - 0.35f, c1 + 0.05f, Mathf.Min(nextInset, D / 2) - 0.3f + 0.05f, yb, yb + 0.12f);
                    Slab(mb, cap, c0 - 0.05f, D - Mathf.Min(nextInset, D / 2) + 0.3f - 0.05f, c1 + 0.05f, D - inset + 0.35f, yb, yb + 0.12f);
                }
                // pilaster strips and blind arches on the gable
                float face = end == 0 ? c0 : c1;
                foreach (var z in new[] { 3.4f, 5.8f, 8.6f, 11.0f })
                {
                    float topY = eave + (ridge + 1.4f - eave) * (1f - Mathf.Abs(z - D / 2) / (D / 2)) - 0.4f;
                    Slab(mb, band, face + out_ * 0.0f, z - 0.22f, face + out_ * 0.12f, z + 0.22f, eave - 0.6f, topY, 0.8f);
                }
                foreach (var (za, zb) in new[] { (3.75f, 5.45f), (6.15f, 8.25f), (8.95f, 10.65f) })
                {
                    float hh = (zb - za) * 0.5f, topY = eave + (ridge + 1.4f - eave) * (1f - Mathf.Abs((za + zb) * 0.5f - D / 2) / (D / 2)) - 1.2f;
                    Slab(mb, Mats.BrickTinted(new Color(0.6f, 0.45f, 0.4f)), face + out_ * 0.0f, za, face + out_ * 0.04f, zb, eave + 0.4f, topY - hh, 0.8f);
                    ArchFill(mb, Mats.BrickTinted(new Color(0.6f, 0.45f, 0.4f)), rim, false, face + out_ * 0.02f, 0.04f, out_, za, zb, topY);
                }
                // the painted number on the street end
                if (end == 1) Label("11–15", W(L + 0.36f, G + 4.4f, 9.0f), Yaw(-1f, 0f), 0.06f, new Color(0.95f, 0.92f, 0.85f));
            }

            // ---- floors of lofts: corridor z 6.0-8.4; the hall to the stair tower at the east end on the street side
            var rng = new System.Random(818);
            for (int s = 0; s < f.Length; s++)
            {
                float h = (s == f.Length - 1 ? eave : f[s + 1]) - f[s];
                FloorOfFlats(mb, "speicher", s, f[s], h, 0.3f, L - 0.3f, 0.3f, D - 0.3f, 6.0f, 8.4f, 0, 46.5f, L - 0.3f, 7.7f, rng);
            }

            // ---- the brick stair tower at the east end, on the street side
            {
                float x0 = L - 0.3f, x1 = 52.5f, z0 = 0f, z1 = 6.3f, top = eave + 0.8f;
                Pierced(mb, brick, true, z0 + 0.15f, 0.3f, x0, x1, G - 0.6f, top, new List<Hole> { new Hole(49.6f, 50.75f, G, G + 2.4f) });
                Slab(mb, Mats.Metallic(new Color(0.3f, 0.32f, 0.33f), 0.3f, 0.5f), 49.55f, -0.08f, 49.62f, 1.0f, G, G + 2.4f);   // the steel door, standing open
                var slits = new List<Hole>();
                for (int s = 0; s < f.Length; s++) slits.Add(new Hole(2.6f, 3.7f, f[s] + 1.9f, f[s] + 2.9f));
                Pierced(mb, brick, false, x1 - 0.15f, 0.3f, z0, z1, G - 0.6f, top, slits);
                foreach (var h in slits) Window(mb, frame, false, x1 - 0.15f, 1f, h.s0, h.s1, h.y0, h.y1, 1, 2, 0.05f);
                Pierced(mb, brick, true, z1 - 0.15f, 0.3f, x0, x1, G - 0.6f, top, null);
                Slab(mb, band, x0 - 0.2f, z0 - 0.2f, x1 + 0.2f, z1 + 0.2f, top, top + 0.3f);
                Switchback(mb, concrete, 49.62f, 50.85f, 50.95f, 52.2f, 0.3f, 1.75f, 4.6f, 6.15f, f);
                Points["speicher tower door"] = W(50.2f, G, -1.3f);
                Points["speicher tower landing"] = W(50.1f, G + 0.05f, 1.0f);
                Points["speicher tower top"] = W(50.6f, f[f.Length - 1] + 0.05f, 1.0f);
            }
            Points["speicher quay"] = W(20f, GroundLocal(20f, -3f), -3f);
        }
    }
}
