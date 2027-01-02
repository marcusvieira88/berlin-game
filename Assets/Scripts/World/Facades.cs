using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>One building on Alt-Stralau as it looks from the street (Resources/World/facades.json).</summary>
    [Serializable]
    public class FacadeData
    {
        public long id;
        public string addr, style, roof, wall, frame, plinth, window, balconies, roofColour, note;
        public int storeys;
        public float bay, storeyH;
        public bool penthouse;
        public string[] sequence;
        public string street;
        public bool shutters;      // external venetian blinds, half down
        public bool stilts;        // open ground floor on columns (carports)
        public bool canopy;        // a big steel louvre canopy on posts over the roof (the 1990s Stralau blocks)
        public bool stairglass;    // a glazed stair tower strip in the middle of the street facade
        public string columns;     // round columns (this colour) under the outer corners of the balcony stacks, down to the garden
        public string eave;        // a projecting flat roof edge with a fascia in this colour (the red roof edges on the shore)
        public string piers;       // clinker-brick stair towers (this colour) standing out between the balcony bays
        public int cladStoreys;    // the plinth colour runs up this many storeys (the stone-clad base of Tunnelstraße 28)
        public bool framed;        // every upper window in a deep dark frame standing out of the render
        public bool french;        // French balconies: a bar railing across each upper window
    }

    [Serializable]
    class FacadeFile { public FacadeData[] buildings; }

    /// <summary>
    /// Street-accurate buildings for Alt-Stralau: storeys, window rhythm and type, plaster/brick colours, plinths,
    /// mansards with dormers, set-back top storeys, balconies and loggias, colour rows of townhouses and the
    /// Dorfkirche with its tower. Everything else on the map keeps the generic OSM look.
    /// </summary>
    public static class Facades
    {
        static Dictionary<long, FacadeData> map;

        public static bool TryGet(long id, out FacadeData f)
        {
            if (map == null)
            {
                map = new Dictionary<long, FacadeData>();
                var ta = Resources.Load<TextAsset>("World/facades");
                if (ta != null)
                    foreach (var b in JsonUtility.FromJson<FacadeFile>(ta.text).buildings) map[b.id] = b;
            }
            return map.TryGetValue(id, out f);
        }

        static Color C(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex))
            {
                var h = hex.Trim();
                int sp = h.IndexOf(' ');
                if (sp > 0) h = h.Substring(0, sp);
                if (ColorUtility.TryParseHtmlString(h, out var c)) return c;
            }
            return fallback;
        }

        static bool Brick(FacadeData f) => f.style == "industrial" || f.style == "brick" || f.style == "church" || f.style == "chapel" || f.style == "clubhouse";

        // ------------------------------------------------------------------ build
        public static void Build(MeshBuilder mb, List<Vector2> poly, float baseY, FacadeData f)
        {
            if (f.style == "church") { Church(mb, poly, baseY, f); return; }
            if (f.style == "townhouse" && Townhouse(mb, poly, baseY, f)) return;

            float ground = baseY + 0.4f;
            float sh = f.storeyH > 0 ? f.storeyH : 3f;
            Shops.SetFloor(f.id, ground, sh);
            wallId = f.id;
            int storeys = Mathf.Max(1, f.storeys);
            float top = ground + storeys * sh;
            bool brick = Brick(f);
            Color wallC = C(f.wall, new Color(0.93f, 0.93f, 0.91f));
            Color frameC = C(f.frame, Color.white);
            bool hasPlinth = !string.IsNullOrEmpty(f.plinth);
            Color plinthC = C(f.plinth, wallC);
            string win = string.IsNullOrEmpty(f.window) ? "square" : f.window;
            float bay = f.bay > 0.8f ? f.bay : 2.6f;

            blinds = f.shutters;
            bool plainHut = f.style == "garage" || f.style == "container";
            var plinthMat = Facade(hasPlinth ? plinthC : wallC, frameC, win, brick, f.style == "altbau" && hasPlinth, true);
            var plain = Mats.Colored(hasPlinth ? plinthC * 0.92f : wallC * 0.9f, 0.1f);

            // colour rows (townhouses) split the outline along its long axis
            var colours = new List<Color>();
            if (f.sequence != null) foreach (var s in f.sequence) colours.Add(C(s, wallC));
            if (colours.Count == 0) colours.Add(wallC);
            var box = Roofs.Box(poly);
            Material Upper(int i) => plainHut ? Mats.Colored(colours[i], 0.15f) : Facade(colours[i], frameC, win, brick, false, false);
            if (plainHut) plinthMat = Mats.Colored(hasPlinth ? plinthC : wallC, 0.15f);

            // socket below street level, the ground floor and the upper floors
            Walls(mb, poly, baseY, ground, _ => plain, bay, sh, ground, box, colours.Count);
            if (f.stilts && storeys > 1)
            {
                // carports under the house: columns round the edge, a dark soffit, the upper floors on top
                Stilts(mb, poly, ground, ground + sh, Mats.Colored(Color.Lerp(wallC, Color.gray, 0.3f), 0.1f));
                Walls(mb, poly, ground + sh, top, Upper, bay, sh, ground, box, colours.Count);
            }
            else if (storeys > 1 || hasPlinth)
            {
                int clad = hasPlinth ? Mathf.Clamp(f.cladStoreys, 1, storeys) : 1;
                float cladTop = ground + sh * clad;
                Walls(mb, poly, ground, ground + sh, i => hasPlinth ? plinthMat : Upper(i), bay, sh, ground, box, colours.Count);
                if (clad > 1) Walls(mb, poly, ground + sh, cladTop, _ => Facade(plinthC, frameC, win, brick, false, false), bay, sh, ground, box, colours.Count);
                if (storeys > clad) Walls(mb, poly, cladTop, top, Upper, bay, sh, ground, box, colours.Count);
                else if (storeys > 1 && clad <= 1) Walls(mb, poly, ground + sh, top, Upper, bay, sh, ground, box, colours.Count);
            }
            else Walls(mb, poly, ground, top, Upper, bay, sh, ground, box, colours.Count);

            // cornice / coping
            Band(mb, poly, top - 0.18f, top + 0.12f, Mats.Colored(Brick(f) ? wallC * 0.8f : Color.Lerp(wallC, Color.white, 0.5f), 0.1f), 0.12f);
            if (f.style == "glasstower")
            {
                // the slim rim round the roof of the Treptowers: a glass screen hiding the plant, with a silver edge
                Band(mb, poly, top + 0.12f, top + 3.4f, Facade(C("#6f879e", wallC), frameC, "curtain", false, false, false), 0.05f);
                Band(mb, poly, top + 3.4f, top + 3.7f, Mats.Metallic(new Color(0.75f, 0.78f, 0.8f), 0.6f, 0.7f), 0.08f);
            }
            if (f.style == "altbau" && hasPlinth) Band(mb, poly, ground + sh - 0.12f, ground + sh + 0.05f, Mats.Colored(Color.Lerp(wallC, Color.white, 0.6f), 0.1f), 0.08f);

            Balconies(mb, poly, ground, sh, storeys, bay, f);
            ShoreDetails(mb, poly, ground, sh, storeys, top, bay, f, frameC);
            if (DbSystel.Is(f.id)) DbSystel.Details(mb, poly, ground, sh, storeys, top);   // bands, fins, the lobby and the DB sign
            else if (!plainHut && !f.stilts && f.style != "chapel" && f.style != "clubhouse") Entrances(mb, poly, ground, sh, f, frameC);
            if (f.stairglass) StairGlass(mb, poly, ground, top, frameC);

            // roof
            var roofC = C(f.roofColour, new Color(0.32f, 0.31f, 0.30f));
            switch (f.roof)
            {
                case "mansard": Mansard(mb, box, top, bay, roofC, wallC); break;
                case "round": Barrel(mb, box, top, roofC, wallC); break;
                case "gabled": case "hipped":
                    mb.Polygon(Mats.Roof, poly, top, true);
                    Roofs.Add(mb, poly, top + 0.12f, f.roof, 0f, Mats.RoofTiles(roofC), Upper(0));
                    break;
                default:
                    // a planted (green) roof when the facade gives a green roof colour, else the plain roofing
                    bool green = !string.IsNullOrEmpty(f.roofColour) && roofC.g > roofC.r * 1.1f && roofC.g > roofC.b * 1.1f;
                    foreach (var rp in SecretParties.RoofPieces(f.id, poly)) mb.Polygon(green ? Mats.Colored(roofC, 0.02f) : Mats.Roof, rp, top + 0.12f, true);   // a party stairwell comes up through it
                    if (f.penthouse) Penthouse(mb, box, top + 0.12f, sh, wallC, frameC);
                    if (f.canopy) Canopy(mb, poly, box, top + 0.12f + (f.penthouse && box.L >= 9f && box.W >= 8f ? sh - 0.2f : 0f));
                    break;
            }
        }

        /// <summary>
        /// The steel louvre canopy of the late-1990s Stralau blocks: slim posts rising from the roof edge, a frame
        /// that overhangs the walls by a metre and thin slats across it, casting stripes on the roof terraces.
        /// </summary>
        static void Canopy(MeshBuilder mb, List<Vector2> poly, (Vector2 c, Vector2 u, float L, float W) b, float roof)
        {
            var steel = Mats.Metallic(new Color(0.5f, 0.52f, 0.55f), 0.5f, 0.6f);
            // an L, U or bent block: the box would hang over the courtyard, so follow the outline instead
            if (Mathf.Abs(Triangulator.SignedArea(poly)) < 0.9f * 4f * b.L * b.W) { CanopyFollow(mb, poly, b, roof, steel); return; }
            Vector2 v = new Vector2(-b.u.y, b.u.x);
            float yaw = Mathf.Atan2(b.u.x, b.u.y) * Mathf.Rad2Deg;
            var saved = mb.Transform;
            mb.Transform = saved * Matrix4x4.TRS(new Vector3(b.c.x, 0, b.c.y), Quaternion.Euler(0, yaw, 0), Vector3.one);
            // local z = along u (long axis), local x = across
            float L = b.L + 0.9f, W = b.W + 0.9f, top = roof + 3.3f;
            for (float z = -b.L + 0.3f; z <= b.L - 0.2f; z += Mathf.Max(5f, (2 * b.L - 0.6f) / Mathf.Max(1, Mathf.Round((2 * b.L - 0.6f) / 6f))))
                foreach (var x in new[] { -b.W + 0.3f, b.W - 0.3f })
                    mb.Box(steel, new Vector3(x - 0.09f, roof, z - 0.09f), new Vector3(x + 0.09f, top, z + 0.09f));
            // frame round the edge
            mb.Box(steel, new Vector3(-W, top, -L), new Vector3(W, top + 0.3f, -L + 0.18f));
            mb.Box(steel, new Vector3(-W, top, L - 0.18f), new Vector3(W, top + 0.3f, L));
            mb.Box(steel, new Vector3(-W, top, -L), new Vector3(-W + 0.18f, top + 0.3f, L));
            mb.Box(steel, new Vector3(W - 0.18f, top, -L), new Vector3(W, top + 0.3f, L));
            // slats across
            for (float z = -L + 0.6f; z < L - 0.4f; z += 0.7f)
                mb.Box(steel, new Vector3(-W + 0.18f, top + 0.08f, z - 0.05f), new Vector3(W - 0.18f, top + 0.22f, z + 0.05f));
            mb.Transform = saved;
        }

        /// <summary>The louvre canopy over a footprint that is not a rectangle: posts at the corners, the frame along the
        /// outline, and slats clipped to the inside of the outline.</summary>
        static void CanopyFollow(MeshBuilder mb, List<Vector2> poly, (Vector2 c, Vector2 u, float L, float W) b, float roof, Material steel)
        {
            float top = roof + 3.3f;
            int n = poly.Count;
            for (int k = 0; k < n; k++)
            {
                Vector2 p = poly[k], prev = poly[(k + n - 1) % n], next = poly[(k + 1) % n];
                if ((p - prev).magnitude < 2.5f && (next - p).magnitude < 2.5f) continue;
                Vector2 cIn = Vector2.zero; // nudge the post 0.3 m inside the corner
                Vector2 bis = ((prev - p).normalized + (next - p).normalized);
                if (bis.sqrMagnitude > 0.01f) cIn = bis.normalized * 0.3f;
                if (!Triangulator.PointInPolygon(p + cIn, poly)) cIn = -cIn;
                Vector2 q = p + cIn;
                mb.Box(steel, new Vector3(q.x - 0.09f, roof, q.y - 0.09f), new Vector3(q.x + 0.09f, top, q.y + 0.09f));
            }
            Band(mb, poly, top, top + 0.3f, steel, 0.18f);
            // slats across the long axis, every 0.7 m, only where they lie over the roof
            Vector2 u = b.u, v = new Vector2(-u.y, u.x);
            var xs = new List<float>();
            for (float z = -b.L + 0.5f; z < b.L - 0.3f; z += 0.7f)
            {
                xs.Clear();
                Vector2 o = b.c + u * z;
                for (int k = 0; k < n; k++)
                {
                    Vector2 p0 = poly[k] - o, p1 = poly[(k + 1) % n] - o;
                    float z0 = Vector2.Dot(p0, u), z1 = Vector2.Dot(p1, u);
                    if ((z0 > 0) == (z1 > 0)) continue;
                    float t = z0 / (z0 - z1);
                    xs.Add(Mathf.Lerp(Vector2.Dot(p0, v), Vector2.Dot(p1, v), t));
                }
                xs.Sort();
                for (int i = 0; i + 1 < xs.Count; i += 2)
                {
                    if (xs[i + 1] - xs[i] < 0.5f) continue;
                    Vector2 s0 = o + v * xs[i], s1 = o + v * xs[i + 1];
                    mb.Wall(steel, s0, s1, top + 0.08f, top + 0.22f, 0.1f);
                }
            }
        }

        /// <summary>A glazed stair tower: a slim strip of glass and mullions standing out of the facade that faces the street, roof to ground.</summary>
        static void StairGlass(MeshBuilder mb, List<Vector2> poly, float ground, float top, Color frameC)
        {
            // the longest edge whose outside is nearest a street
            int n = poly.Count; int best = -1; float score = float.MaxValue;
            Vector2 cen = Vector2.zero; foreach (var p in poly) cen += p; cen /= n;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = poly[k], b = poly[(k + 1) % n];
                float len = (b - a).magnitude;
                if (len < 8f) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                if (Vector2.Dot(o, (a + b) * 0.5f - cen) < 0) o = -o;
                float sc = StreetDist((a + b) * 0.5f + o * 6f) - len * 0.3f;
                if (sc < score) { score = sc; best = k; }
            }
            if (best < 0) return;
            Vector2 a0 = poly[best], b0 = poly[(best + 1) % n];
            float l = (b0 - a0).magnitude;
            Vector2 dd = (b0 - a0) / l, oo = new Vector2(dd.y, -dd.x);
            if (Vector2.Dot(oo, (a0 + b0) * 0.5f - cen) < 0) oo = -oo;
            Vector2 m = (a0 + b0) * 0.5f;
            var glass = Mats.Metallic(new Color(0.2f, 0.26f, 0.32f), 0.9f, 0.4f);
            var fr = Mats.Colored(new Color(0.35f, 0.37f, 0.4f), 0.5f);
            float hw = 1.6f;
            Vector2 p0 = m - dd * hw, p1 = m + dd * hw;
            mb.Wall(glass, p0 + oo * 0.35f, p1 + oo * 0.35f, ground, top + 0.6f, 0.06f);
            mb.Wall(fr, p0, p0 + oo * 0.4f, ground, top + 0.6f, 0.12f);
            mb.Wall(fr, p1, p1 + oo * 0.4f, ground, top + 0.6f, 0.12f);
            for (float t = -hw + 0.8f; t < hw - 0.1f; t += 0.8f)
            {
                Vector2 q = m + dd * t;
                mb.Wall(fr, q - dd * 0.03f + oo * 0.4f, q + dd * 0.03f + oo * 0.4f, ground, top + 0.6f, 0.06f);
            }
            for (float y = ground + 1.5f; y < top + 0.6f; y += 1.5f)
                mb.Wall(fr, p0 + oo * 0.4f, p1 + oo * 0.4f, y - 0.04f, y + 0.04f, 0.06f);
            mb.Wall(fr, p0 + oo * 0.2f, p1 + oo * 0.2f, top + 0.6f, top + 0.75f, 0.45f);
        }

        /// <summary>A barrel (segmental) roof along the long axis, closed by semicircular gables: old warehouses.</summary>
        static void Barrel(MeshBuilder mb, (Vector2 c, Vector2 u, float L, float W) box, float top, Color roofC, Color wallC)
        {
            var (c, u, L, W) = box;
            if (L < W) { u = new Vector2(-u.y, u.x); (L, W) = (W, L); }
            Vector2 v = new Vector2(-u.y, u.x);
            var roof = Mats.Colored(roofC, 0.35f);
            var gable = Mats.Colored(wallC, 0.08f);
            float rise = Mathf.Min(W * 0.45f, 5f);
            const int seg = 12;
            Vector3 P(float along, float t) { float a = Mathf.PI * t; var q = c + u * along + v * (-Mathf.Cos(a) * (W + 0.15f)); return new Vector3(q.x, top + Mathf.Sin(a) * rise, q.y); }
            for (int i = 0; i < seg; i++)
            {
                float t0 = i / (float)seg, t1 = (i + 1) / (float)seg;
                Vector3 a0 = P(-L - 0.15f, t0), a1 = P(L + 0.15f, t0), b0 = P(-L - 0.15f, t1), b1 = P(L + 0.15f, t1);
                mb.Quad(roof, a0, b0, b1, a1); mb.Quad(roof, a1, b1, b0, a0);
                foreach (float s in new[] { -L, L })
                {
                    Vector3 g0 = P(s, t0), g1 = P(s, t1), gc = new Vector3(c.x + u.x * s, top, c.y + u.y * s);
                    mb.Triangle(gable, gc, g0, g1, Vector2.zero, Vector2.zero, Vector2.zero);
                    mb.Triangle(gable, gc, g1, g0, Vector2.zero, Vector2.zero, Vector2.zero);
                }
            }
            // a row of skylights along the crown
            for (float s = -L + 3f; s < L - 2f; s += 6f)
            {
                Vector3 k0 = P(s, 0.42f) + Vector3.up * 0.05f, k1 = P(s + 2f, 0.42f) + Vector3.up * 0.05f, k2 = P(s + 2f, 0.58f) + Vector3.up * 0.05f, k3 = P(s, 0.58f) + Vector3.up * 0.05f;
                mb.Quad(Mats.Glass, k0, k1, k2, k3);
            }
        }

        static long wallId;
        static readonly List<(float o0, float o1)> garageCuts = new List<(float, float)>();

        // walls of an outline, with facade UVs: one texture tile = one window bay x one storey
        static void Walls(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Func<int, Material> mat, float bay, float sh, float ground,
                          (Vector2 c, Vector2 u, float L, float W) box, int parts)
        {
            if (y1 - y0 < 0.02f) return;
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 0.05f) continue;
                // split where the edge crosses a boundary between two houses of a row
                var cuts = new List<float> { 0f, 1f };
                if (parts > 1)
                {
                    float pa = Vector2.Dot(a - box.c, box.u) + box.L / 2, pb = Vector2.Dot(b - box.c, box.u) + box.L / 2;
                    for (int i = 1; i < parts; i++)
                    {
                        float x = box.L * i / parts;
                        if ((pa - x) * (pb - x) < 0) cuts.Add((x - pa) / (pb - pa));
                    }
                    cuts.Sort();
                }
                // a shop's door and windows cut into the ground floor
                float o0 = 0, o1 = 0, openTop = 0;
                // (or a secret party's street door)
                bool shopEdge = (Shops.Opening(wallId, a, b, out o0, out o1, out openTop) || SecretParties.Opening(wallId, a, b, out o0, out o1, out openTop) || ChurchInterior.Opening(a, b, out o0, out o1, out openTop) || Hideouts.Opening(wallId, a, b, out o0, out o1, out openTop)) && y0 < openTop - 0.01f;
                if (shopEdge) { cuts.Add(o0); cuts.Add(o1); cuts.Sort(); }
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / bay));
                // garage doors: the ground floor around them is plain wall (whole bays, so no window is cut in half)
                bool garageEdge = y0 < ground + sh - 0.01f && World.Entrances.GarageCuts(wallId, a, b, garageCuts);
                if (garageEdge)
                    for (int g = 0; g < garageCuts.Count; g++)
                    {
                        float g0 = Mathf.Floor(garageCuts[g].o0 * bays + 0.02f) / bays, g1 = Mathf.Ceil(garageCuts[g].o1 * bays - 0.02f) / bays;
                        garageCuts[g] = (g0, g1);
                        cuts.Add(g0); cuts.Add(g1);
                    }
                if (garageEdge) cuts.Sort();
                for (int s = 0; s + 1 < cuts.Count; s++)
                {
                    Vector2 p = Vector2.Lerp(a, b, cuts[s]), q = Vector2.Lerp(a, b, cuts[s + 1]);
                    int part = 0;
                    if (parts > 1)
                    {
                        float pm = Vector2.Dot((p + q) * 0.5f - box.c, box.u) + box.L / 2;
                        part = Mathf.Clamp((int)(pm / box.L * parts), 0, parts - 1);
                    }
                    float u0 = cuts[s] * bays, u1 = cuts[s + 1] * bays;
                    float yy0 = y0;
                    if (shopEdge && (cuts[s] + cuts[s + 1]) * 0.5f > o0 && (cuts[s] + cuts[s + 1]) * 0.5f < o1)
                    {
                        if (y1 <= openTop + 0.01f) continue;          // socket and shop window: open
                        yy0 = Mathf.Max(y0, openTop);                 // lintel above the shopfront
                    }
                    float v0 = (yy0 - ground) / sh, v1 = (y1 - ground) / sh;
                    if (len < 1.2f) { u0 = 0.02f; u1 = 0.08f; }           // tiny edges: plain wall, no half windows
                    if (garageEdge && (q - p).sqrMagnitude > 1e-4f)
                    {
                        float cm = (cuts[s] + cuts[s + 1]) * 0.5f;
                        bool inGarage = false;
                        foreach (var gc in garageCuts) if (cm > gc.o0 && cm < gc.o1) inGarage = true;
                        if (inGarage)
                        {
                            float gTop = Mathf.Min(y1, ground + sh);
                            mb.Quad(mat(part), new Vector3(p.x, yy0, p.y), new Vector3(p.x, gTop, p.y), new Vector3(q.x, gTop, q.y), new Vector3(q.x, yy0, q.y),
                                    new Vector2(0.02f, v0), new Vector2(0.02f, (gTop - ground) / sh), new Vector2(0.08f, (gTop - ground) / sh), new Vector2(0.08f, v0));
                            if (y1 <= gTop + 0.01f) continue;
                            yy0 = gTop; v0 = (yy0 - ground) / sh;
                        }
                    }
                    mb.Quad(mat(part), new Vector3(p.x, yy0, p.y), new Vector3(p.x, y1, p.y), new Vector3(q.x, y1, q.y), new Vector3(q.x, yy0, q.y),
                            new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                }
            }
        }

        static bool blinds;

        static void Stilts(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Material column)
        {
            int n = poly.Count;
            var dark = Mats.Colored(new Color(0.3f, 0.3f, 0.31f), 0.1f);
            foreach (var rp in SecretParties.RoofPieces(wallId, poly)) mb.Polygon(dark, rp, y1, false);
            mb.Polygon(Mats.Concrete, poly, y0 + 0.01f, true);
            for (int k = 0; k < n; k++)
            {
                Vector2 a = poly[k], b = poly[(k + 1) % n];
                float len = (b - a).magnitude;
                int cols = Mathf.Max(1, Mathf.RoundToInt(len / 5.5f));
                Vector2 c0 = Vector2.zero;
                foreach (var p in poly) c0 += p;
                c0 /= n;
                for (int i = 0; i < cols; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)cols);
                    p += (c0 - p).normalized * 0.35f;           // just inside the outline
                    mb.Box(column, new Vector3(p.x - 0.2f, y0, p.y - 0.2f), new Vector3(p.x + 0.2f, y1, p.y + 0.2f));
                }
            }
        }

        // a thin projecting band all round (cornice, coping)
        static void Band(MeshBuilder mb, List<Vector2> poly, float y0, float y1, Material m, float depth)
        {
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                if ((b - a).magnitude < 0.3f) continue;
                Vector2 d = (b - a).normalized, o = new Vector2(d.y, -d.x) * depth;
                mb.Quad(m, V(a + o, y0), V(a + o, y1), V(b + o, y1), V(b + o, y0), 0.5f);
                mb.Quad(m, V(a, y1), V(b, y1), V(b + o, y1), V(a + o, y1), 0.5f);
                mb.Quad(m, V(a + o, y0), V(b + o, y0), V(b, y0), V(a, y0), 0.5f);
            }
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // ------------------------------------------------------------------ balconies, loggias
        static void Balconies(MeshBuilder mb, List<Vector2> poly, float ground, float sh, int storeys, float bay, FacadeData f)
        {
            string kind = f.balconies;
            if (string.IsNullOrEmpty(kind) || kind == "none" || storeys < 2) return;
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;
            var slabM = Mats.Colored(new Color(0.88f, 0.88f, 0.86f), 0.1f);
            var rail = Mats.Colored(new Color(0.35f, 0.36f, 0.38f), 0.4f);
            var wood = Mats.Colored(new Color(0.5f, 0.36f, 0.24f), 0.15f);
            var recess = Mats.Colored(new Color(0.24f, 0.27f, 0.3f), 0.5f);
            var soffit = f.style == "tower" ? Mats.Colored(C("#c9a26b", Color.gray), 0.1f) : Mats.Colored(new Color(0.8f, 0.8f, 0.78f), 0.1f);
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 5f) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                if (kind == "gallery")
                {
                    // continuous white balconies along the whole facade on every floor (the care home on Bootsbauerstraße)
                    if (len < 12f) continue;
                    var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.3f);
                    Vector2 gp = a + d * 0.4f, gq = b - d * 0.4f;
                    for (int s = 1; s < storeys; s++)
                    {
                        float y = ground + s * sh;
                        Slab(mb, white, gp, gq, gp + o * 1.6f, gq + o * 1.6f, y - 0.22f, y);
                        mb.Wall(white, gp + o * 1.58f, gq + o * 1.58f, y + 1.0f, y + 1.06f, 0.06f);
                        mb.Wall(white, gp + o * 1.58f, gq + o * 1.58f, y + 0.12f, y + 0.16f, 0.04f);
                        for (float t = 0; t <= (gq - gp).magnitude; t += 0.15f)
                        {
                            Vector2 rp = gp + d * t + o * 1.58f;
                            mb.Wall(white, rp - d * 0.012f, rp + d * 0.012f, y + 0.16f, y + 1.0f, 0.025f);
                        }
                        for (float t = 0; t <= (gq - gp).magnitude + 0.01f; t += 4.2f)
                        {
                            Vector2 rp = gp + d * t + o * 1.5f;
                            mb.Wall(white, rp - d * 0.06f, rp + d * 0.06f, y, y + sh - 0.22f, 0.12f);   // posts up to the slab above
                        }
                    }
                    continue;
                }
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / bay));
                float bl = len / bays;
                for (int i = 0; i < bays; i++)
                {
                    bool every = kind == "loggia" && f.style == "tower";
                    if (!every && (i % 2 == 1 || i == 0 && bays > 2 || i == bays - 1 && bays > 2)) continue;
                    float w = kind == "cantilever" ? Mathf.Min(bl * 1.7f, 4.8f) : Mathf.Min(bl * (every ? 0.9f : 1.6f), 3.6f);
                    Vector2 c = a + d * (bl * (i + 0.5f));
                    Vector2 p = c - d * (w / 2), q = c + d * (w / 2);
                    for (int s = 1; s < storeys; s++)
                    {
                        float y = ground + s * sh;
                        if (kind == "round")
                        {
                            // a rounded pod: half-disc slab with a solid curved parapet in grey perforated metal
                            float r = Mathf.Min(w / 2, 1.4f);
                            var pts = new List<Vector2>();
                            for (int q2i = 0; q2i <= 12; q2i++) { float an = Mathf.PI * q2i / 12f; pts.Add(c + d * (Mathf.Cos(an) * r) + o * (Mathf.Sin(an) * r * 1.05f)); }
                            var flip = new List<Vector2>(pts);
                            if (Triangulator.SignedArea(flip) < 0) flip.Reverse();
                            mb.Polygon(slabM, flip, y, true);
                            mb.Polygon(slabM, flip, y - 0.2f, false);
                            var perf = Mats.Colored(new Color(0.62f, 0.64f, 0.66f), 0.45f);
                            for (int q2i = 0; q2i < 12; q2i++)
                            {
                                mb.Wall(perf, pts[q2i], pts[q2i + 1], y - 0.2f, y + 1.05f, 0.05f);
                            }
                            continue;
                        }
                        if (kind == "loggia")
                        {
                            // recessed loggia: dark glazing at the back, a wood-lined soffit on top, glass balustrade in front
                            Vector2 lp = c - d * (w * 0.4f), lq = c + d * (w * 0.4f);
                            mb.Quad(recess, V(lp + o * 0.03f, y + 0.05f), V(lp + o * 0.03f, y + sh - 0.6f), V(lq + o * 0.03f, y + sh - 0.6f), V(lq + o * 0.03f, y + 0.05f), 0.5f);
                            mb.Quad(soffit, V(lp + o * 0.03f, y + sh - 0.6f), V(lp + o * 0.03f, y + sh - 0.35f), V(lq + o * 0.03f, y + sh - 0.35f), V(lq + o * 0.03f, y + sh - 0.6f), 0.5f);
                            mb.Wall(Mats.BalconyGlass, lp + o * 0.08f, lq + o * 0.08f, y, y + 1.0f, 0.03f);
                            continue;
                        }
                        if (kind == "cantilever")
                        {
                            // deep white slab with a thick edge, a grey glass parapet between steel posts, a handrail
                            float cd = 2.0f;
                            Vector2 cp2 = p + o * cd, cq2 = q + o * cd;
                            Slab(mb, slabM, p, q, cp2, cq2, y - 0.32f, y);
                            var glassP = Mats.Colored(C(string.IsNullOrEmpty(f.frame) ? "#4a4e54" : "#4a4e54", Color.gray), 0.5f);
                            var steelP = Mats.Colored(new Color(0.62f, 0.64f, 0.66f), 0.5f);
                            foreach (var (e0, e1) in new[] { (cp2, cq2), (p + o * 0.05f, cp2), (cq2, q + o * 0.05f) })
                            {
                                mb.Wall(glassP, e0, e1, y + 0.1f, y + 0.92f, 0.025f);
                                mb.Wall(steelP, e0, e1, y + 0.95f, y + 1.02f, 0.05f);
                                float el = (e1 - e0).magnitude;
                                for (float t = 0f; t <= el + 0.01f; t += 1.3f)
                                {
                                    var rp = e0 + (e1 - e0).normalized * Mathf.Min(t, el);
                                    mb.Box(steelP, V(rp, y) - new Vector3(0.025f, 0, 0.025f), V(rp, y + 1.0f) + new Vector3(0.025f, 0, 0.025f));
                                }
                            }
                            if (s == storeys - 1 && !string.IsNullOrEmpty(f.columns))
                            {
                                // one round column under the outer corner, from the garden to the top slab
                                var colM = Mats.Colored(C(f.columns, Color.white), 0.2f);
                                Vector2 cc = cq2 - d * 0.35f - o * 0.35f;
                                float rr = colM.color.r > 0.8f && colM.color.g > 0.8f ? 0.11f : 0.16f;
                                Cylinder(mb, colM, cc, rr, ground - 0.4f, y - 0.32f, 10);
                            }
                            continue;
                        }
                        float dep = kind == "timber" ? 1.8f : 1.4f;
                        Vector2 p2 = p + o * dep, q2 = q + o * dep;
                        Slab(mb, kind == "timber" ? wood : slabM, p, q, p2, q2, y - 0.2f, y);
                        switch (kind)
                        {
                            case "glass":
                                mb.Wall(Mats.BalconyGlass, p2, q2, y, y + 1.0f, 0.03f);
                                mb.Wall(Mats.BalconyGlass, p, p2, y, y + 1.0f, 0.03f);
                                mb.Wall(Mats.BalconyGlass, q, q2, y, y + 1.0f, 0.03f);
                                mb.Wall(rail, p2, q2, y + 1.0f, y + 1.05f, 0.05f);
                                break;
                            case "trays":
                                mb.Wall(slabM, p2, q2, y, y + 1.0f, 0.12f);
                                mb.Wall(slabM, p, p2, y, y + 1.0f, 0.12f);
                                mb.Wall(slabM, q, q2, y, y + 1.0f, 0.12f);
                                break;
                            case "timber":
                                mb.Wall(wood, p2, q2, y, y + 1.0f, 0.06f);
                                mb.Wall(wood, p2, p2 + o * 0.01f + d * 0.12f, y, y + sh, 0.12f);
                                mb.Wall(wood, q2 - d * 0.12f, q2, y, y + sh, 0.12f);
                                break;
                            default: // metal railing
                                mb.Wall(rail, p2, q2, y + 0.95f, y + 1.0f, 0.04f);
                                mb.Wall(rail, p2, q2, y + 0.45f, y + 0.48f, 0.03f);
                                mb.Wall(rail, p, p2, y + 0.95f, y + 1.0f, 0.04f);
                                mb.Wall(rail, q, q2, y + 0.95f, y + 1.0f, 0.04f);
                                for (int r = 0; r <= 4; r++) { var rp = Vector2.Lerp(p2, q2, r / 4f); mb.Wall(rail, rp - d * 0.02f, rp + d * 0.02f, y, y + 1.0f, 0.04f); }
                                break;
                        }
                    }
                }
            }
        }

        static void Cylinder(MeshBuilder mb, Material m, Vector2 c, float r, float y0, float y1, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector2 p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                Vector3 A = V(p0, y0), B = V(p0, y1), Cc = V(p1, y1), D = V(p1, y0);
                Vector2 mid = (p0 + p1) * 0.5f - c;
                if (Vector3.Dot(Vector3.Cross(B - A, Cc - A), new Vector3(mid.x, 0, mid.y)) < 0) { var t = B; B = D; D = t; }
                mb.Quad(m, A, B, Cc, D, 0.5f);
            }
        }

        /// <summary>The waterfront blocks at the east tip: a projecting roof edge with a coloured fascia, clinker-brick stair
        /// towers between the balcony bays, deep dark frames round the upper windows, French balcony railings.</summary>
        static void ShoreDetails(MeshBuilder mb, List<Vector2> poly, float ground, float sh, int storeys, float top, float bay, FacadeData f, Color frameC)
        {
            bool any = !string.IsNullOrEmpty(f.eave) || !string.IsNullOrEmpty(f.piers) || f.framed || f.french;
            if (!any) return;
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;
            var (wx0, wx1, wy0, wy1) = Opening(string.IsNullOrEmpty(f.window) ? "square" : f.window, false);
            var frameM = Mats.Colored(frameC, 0.25f);
            var bars = Mats.Colored(new Color(0.1f, 0.1f, 0.11f), 0.4f);
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 1.5f) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                if (!string.IsNullOrEmpty(f.eave))
                {
                    // the flat roof reaches out 0.75 m: a white soffit and a slim fascia in the given colour
                    const float ov = 0.75f;
                    var soffitM = Mats.Colored(new Color(0.93f, 0.93f, 0.91f), 0.1f);
                    var fasciaM = Mats.Colored(C(f.eave, Color.white), 0.25f);
                    Vector2 ea = a - d * ov, eb = b + d * ov;
                    Slab(mb, soffitM, ea, eb, ea + o * ov, eb + o * ov, top + 0.05f, top + 0.2f);
                    mb.Wall(fasciaM, ea + o * ov, eb + o * ov, top + 0.02f, top + 0.32f, 0.06f);
                }
                if (len < 4f) continue;
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / bay));
                float bl = len / bays;
                bool hasBalc = !string.IsNullOrEmpty(f.balconies) && f.balconies != "none" && len >= 5f;
                for (int i = 0; i < bays; i++)
                {
                    Vector2 c = a + d * (bl * (i + 0.5f));
                    bool balcBay = hasBalc && !(i % 2 == 1 || i == 0 && bays > 2 || i == bays - 1 && bays > 2);
                    if (!string.IsNullOrEmpty(f.piers) && hasBalc && i % 2 == 1 && i > 0 && i < bays - 1)
                    {
                        // a clinker stair tower standing out of the render, with a slim stair window on each landing
                        var brickM = Facade(C(f.piers, new Color(0.85f, 0.75f, 0.5f)), C(f.piers, Color.white), "none", true, false, false);   // sand-yellow clinker
                        float pw = bl * 0.45f;
                        mb.Wall(brickM, c - d * pw + o * 0.15f, c + d * pw + o * 0.15f, ground - 0.3f, top + 0.4f, 0.3f);
                        var slit = Mats.Colored(new Color(0.16f, 0.2f, 0.24f), 0.6f);
                        for (int st = 0; st < storeys; st++)
                        {
                            float y = ground + st * sh + sh * 0.5f;
                            mb.Wall(slit, c - d * 0.3f + o * 0.31f, c + d * 0.3f + o * 0.31f, y - 0.2f, y + 1.1f, 0.02f);
                        }
                        continue;
                    }
                    if (balcBay && f.balconies == "cantilever") continue;
                    for (int st = 1; st < storeys; st++)
                    {
                        float y = ground + st * sh;
                        Vector2 w0 = a + d * (bl * (i + wx0)), w1 = a + d * (bl * (i + wx1));
                        float sill = y + sh * wy0, head = y + sh * wy1;
                        if (f.framed)
                        {
                            // a deep frame box round the window, standing 0.18 m out
                            mb.Wall(frameM, w0 - d * 0.12f + o * 0.09f, w1 + d * 0.12f + o * 0.09f, head, head + 0.12f, 0.18f);
                            mb.Wall(frameM, w0 - d * 0.12f + o * 0.09f, w1 + d * 0.12f + o * 0.09f, sill - 0.12f, sill, 0.18f);
                            mb.Wall(frameM, w0 - d * 0.12f + o * 0.09f, w0 + o * 0.09f, sill - 0.12f, head + 0.12f, 0.18f);
                            mb.Wall(frameM, w1 + o * 0.09f, w1 + d * 0.12f + o * 0.09f, sill - 0.12f, head + 0.12f, 0.18f);
                        }
                        if (f.french)
                        {
                            // a black bar railing across the lower part of the window
                            float ry0 = sill + 0.05f, ry1 = sill + 0.95f, off = f.framed ? 0.2f : 0.07f;
                            mb.Wall(bars, w0 + o * off, w1 + o * off, ry1 - 0.04f, ry1, 0.03f);
                            mb.Wall(bars, w0 + o * off, w1 + o * off, ry0, ry0 + 0.03f, 0.03f);
                            float wl = (w1 - w0).magnitude;
                            for (float t = 0.05f; t < wl; t += 0.11f)
                            {
                                var rp = w0 + d * t + o * off;
                                mb.Wall(bars, rp - d * 0.008f, rp + d * 0.008f, ry0, ry1, 0.016f);
                            }
                        }
                    }
                }
            }
        }

        static void Slab(MeshBuilder mb, Material m, Vector2 p, Vector2 q, Vector2 p2, Vector2 q2, float y0, float y1)
        {
            mb.Quad(m, V(p, y1), V(p2, y1), V(q2, y1), V(q, y1), 0.5f);      // top
            mb.Quad(m, V(p, y0), V(q, y0), V(q2, y0), V(p2, y0), 0.5f);      // underside
            mb.Quad(m, V(p2, y0), V(p2, y1), V(q2, y1), V(q2, y0), 0.5f);    // front
            mb.Quad(m, V(p, y0), V(p, y1), V(p2, y1), V(p2, y0), 0.5f);
            mb.Quad(m, V(q2, y0), V(q2, y1), V(q, y1), V(q, y0), 0.5f);
        }

        // ------------------------------------------------------------------ roofs
        static Vector2[] Rect((Vector2 c, Vector2 u, float L, float W) b, float halfL, float halfW)
        {
            Vector2 v = new Vector2(-b.u.y, b.u.x);
            return new[] { b.c - b.u * halfL - v * halfW, b.c + b.u * halfL - v * halfW, b.c + b.u * halfL + v * halfW, b.c - b.u * halfL + v * halfW };
        }

        /// <summary>Berlin mansard: steep slate slopes front and back with dormers, flat top.</summary>
        static void Mansard(MeshBuilder mb, (Vector2 c, Vector2 u, float L, float W) b, float eave, float bay, Color roofC, Color wallC)
        {
            float h = 2.9f, inset = Mathf.Min(1.2f, b.W * 0.2f);
            var lo = Rect(b, b.L / 2 + 0.12f, b.W / 2 + 0.12f);
            var hi = Rect(b, b.L / 2 - 0.15f, b.W / 2 - inset);
            var slate = Mats.RoofTiles(roofC);
            float y1 = eave + h;
            // faces between the lower and upper rectangles (lower rect is CCW in x/z when u x v > 0)
            bool ccw = Triangulator.SignedArea(new List<Vector2>(lo)) > 0;
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                int a = ccw ? i : j, c = ccw ? j : i;
                mb.Quad(slate, V(lo[a], eave), V(hi[a], y1), V(hi[c], y1), V(lo[c], eave), 0.6f);
            }
            mb.Polygon(Mats.Roof, new List<Vector2>(hi), y1, true);
            mb.Polygon(Mats.Roof, new List<Vector2>(lo), eave, true);
            // dormers along both long sides
            Vector2 v = new Vector2(-b.u.y, b.u.x);
            int count = Mathf.Max(1, Mathf.FloorToInt((b.L - 1f) / bay));
            var white = Mats.Colored(Color.Lerp(wallC, Color.white, 0.7f), 0.1f);
            var glass = Mats.Glass;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 o = v * side;
                for (int k = 0; k < count; k++)
                {
                    float t = -b.L / 2 + 0.5f + (b.L - 1f) * (k + 0.5f) / count;
                    Vector2 c = b.c + b.u * t + o * (b.W / 2 - inset * 0.55f);
                    Vector2 p = c - b.u * 0.55f, q = c + b.u * 0.55f;
                    float y0 = eave + 0.7f, yt = eave + 2.2f;
                    // cheeks, face with a window, little flat roof
                    Vector2 pb = p - o * 0.8f, qb = q - o * 0.8f;
                    Vector2 pf = side > 0 ? q : p, qf = side > 0 ? p : q;   // front face wound outward
                    mb.Quad(white, V(pf, y0), V(pf, yt), V(qf, yt), V(qf, y0), 0.5f);
                    Vector2 pi = Vector2.Lerp(pf, qf, 0.18f) + o * 0.02f, qi = Vector2.Lerp(pf, qf, 0.82f) + o * 0.02f;
                    mb.Quad(glass, V(pi, y0 + 0.15f), V(pi, yt - 0.15f), V(qi, yt - 0.15f), V(qi, y0 + 0.15f), 1f);
                    if (side > 0) { mb.Quad(white, V(pb, y0), V(pb, yt), V(p, yt), V(p, y0), 0.5f); mb.Quad(white, V(q, y0), V(q, yt), V(qb, yt), V(qb, y0), 0.5f); }
                    else { mb.Quad(white, V(p, y0), V(p, yt), V(pb, yt), V(pb, y0), 0.5f); mb.Quad(white, V(qb, y0), V(qb, yt), V(q, yt), V(q, y0), 0.5f); }
                    Vector2 pr = p - b.u * 0.08f + o * 0.12f, qr = q + b.u * 0.08f + o * 0.12f, prb = pr - o * 0.95f, qrb = qr - o * 0.95f;
                    var cap = new List<Vector2> { pr, qr, qrb, prb };
                    if (Triangulator.SignedArea(cap) < 0) cap.Reverse();
                    mb.Polygon(slate, cap, yt + 0.08f, true);
                }
            }
        }

        /// <summary>Set-back top storey with floor-to-ceiling glass and a railing round the roof edge.</summary>
        static void Penthouse(MeshBuilder mb, (Vector2 c, Vector2 u, float L, float W) b, float y0, float sh, Color wallC, Color frameC)
        {
            if (b.L < 9f || b.W < 8f) return;
            var r = new List<Vector2>(Rect(b, b.L / 2 - 1.8f, b.W / 2 - 1.8f));
            if (Triangulator.SignedArea(r) < 0) r.Reverse();
            var m = Facade(Color.Lerp(wallC, Color.white, 0.4f), frameC, "floor", false, false, false);
            Walls(mb, r, y0, y0 + sh - 0.2f, _ => m, 2.4f, sh - 0.2f, y0, b, 1);
            mb.Polygon(Mats.Roof, r, y0 + sh - 0.2f, true);
            Band(mb, r, y0 + sh - 0.35f, y0 + sh - 0.1f, Mats.Colored(Color.Lerp(wallC, Color.white, 0.6f), 0.1f), 0.35f);
        }

        // ------------------------------------------------------------------ front doors
        /// <summary>
        /// Front doors on the walls that face a street: a recessed glazed door in a dark frame, a slim concrete
        /// canopy, a lamp and a house-number plate. Long fronts get one door every ~24 m (at most four per building);
        /// a wall with a shop or a party door in it is left to that.
        /// </summary>
        static void Entrances(MeshBuilder mb, List<Vector2> poly, float ground, float sh, FacadeData f, Color frameC)
        {
            if (World.Entrances.HasDoors(f.id)) return;   // OSM has this building's doors: World.Entrances draws them where they are
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count, made = 0;
            var cand = new List<(Vector2 a, Vector2 b, float len, float dist)>();
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 7f) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                float dist = StreetDist((a + b) * 0.5f + o * 3f);
                if (dist > 16f) continue;
                if (Shops.Opening(f.id, a, b, out _, out _, out _) || SecretParties.Opening(f.id, a, b, out _, out _, out _)) continue;
                cand.Add((a, b, len, dist));
            }
            cand.Sort((x, y) => x.dist.CompareTo(y.dist));
            var frame = Mats.Colored(Color.Lerp(frameC, new Color(0.2f, 0.21f, 0.23f), 0.6f), 0.4f);
            var glass = Mats.Metallic(new Color(0.12f, 0.15f, 0.18f), 0.9f, 0.3f);
            var slab = Mats.Colored(new Color(0.78f, 0.78f, 0.76f), 0.1f);
            var plate = Mats.Colored(new Color(0.1f, 0.25f, 0.55f), 0.3f);
            foreach (var (a, b, len, _) in cand)
            {
                if (made >= 4) break;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                int doors = Mathf.Clamp(Mathf.RoundToInt(len / 24f), 1, 4 - made);
                for (int i = 0; i < doors; i++)
                {
                    float t = len * (i + 0.5f) / doors;
                    // land the door between two window bays, clear of the corners
                    t = Mathf.Clamp(t, 2.5f, len - 2.5f);
                    Vector2 c = a + d * t;
                    float hw = 0.75f, top = ground + Mathf.Min(2.45f, sh - 0.35f);
                    // frame and door leaf, standing just proud of the wall
                    mb.Wall(frame, c - d * (hw + 0.12f) + o * 0.05f, c + d * (hw + 0.12f) + o * 0.05f, ground, top + 0.12f, 0.08f);
                    mb.Wall(glass, c - d * hw + o * 0.1f, c + d * hw + o * 0.1f, ground + 0.05f, top, 0.02f);
                    mb.Wall(frame, c - d * 0.04f + o * 0.12f, c + d * 0.04f + o * 0.12f, ground + 0.05f, top, 0.03f);      // the meeting stile
                    mb.Wall(frame, c - d * hw + o * 0.12f, c + d * hw + o * 0.12f, ground + 0.95f, ground + 1.02f, 0.03f);   // push bar
                    // a step and a canopy
                    mb.Wall(slab, c - d * (hw + 0.4f) + o * 0.5f, c + d * (hw + 0.4f) + o * 0.5f, ground - 0.15f, ground + 0.02f, 1.0f);
                    mb.Wall(slab, c - d * (hw + 0.5f) + o * 0.55f, c + d * (hw + 0.5f) + o * 0.55f, top + 0.3f, top + 0.42f, 1.1f);
                    // lamp beside the door and the blue house-number plate
                    Vector2 lp = c + d * (hw + 0.45f) + o * 0.08f;
                    mb.Box(Mats.LampOn, V(lp, top - 0.2f) - new Vector3(0.07f, 0, 0.07f), V(lp, top + 0.05f) + new Vector3(0.07f, 0, 0.07f));
                    Vector2 pp = c - d * (hw + 0.45f) + o * 0.06f;
                    mb.Wall(plate, pp - d * 0.15f, pp + d * 0.15f, top - 0.35f, top - 0.1f, 0.02f);
                    made++;
                }
            }
        }

        // ------------------------------------------------------------------ townhouses (Stadthäuser)
        static List<(Vector2 a, Vector2 b)> streetSegs;

        /// <summary>Distance from p to the nearest street (not footpaths): the townhouses have their fronts there.</summary>
        static float StreetDist(Vector2 p)
        {
            if (streetSegs == null)
            {
                streetSegs = new List<(Vector2, Vector2)>();
                var d = WorldBuilder.Current != null ? WorldBuilder.Current.Data : null;
                if (d != null && d.roads != null)
                    foreach (var r in d.roads)
                    {
                        if (r.p == null || r.w < 3.5f || r.hw == "footway" || r.hw == "path" || r.hw == "cycleway" || r.hw == "steps") continue;
                        for (int i = 0; i + 3 < r.p.Length; i += 2) streetSegs.Add((new Vector2(r.p[i], r.p[i + 1]), new Vector2(r.p[i + 2], r.p[i + 3])));
                    }
            }
            float best = 1e6f;
            foreach (var (a, b) in streetSegs)
            {
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, (p - (a + ab * t)).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        // the rendered colours of the Stralau townhouse rows (Fischzug, Jollenseglerstraße, Bahrfeldtstraße, ...)
        static readonly Color[] TownPalette =
        {
            new Color(0.96f, 0.96f, 0.94f),   // white
            new Color(0.85f, 0.5f, 0.3f),     // terracotta orange
            new Color(0.72f, 0.24f, 0.18f),   // brick red
            new Color(0.36f, 0.38f, 0.41f),   // anthracite
            new Color(0.8f, 0.81f, 0.82f),    // light grey
            new Color(0.93f, 0.87f, 0.74f),   // sand
        };

        /// <summary>
        /// A row of narrow townhouses as in Street View: each house (about 6 m wide) has its own render colour, a
        /// garage door and the front door with a little canopy on the street side, tall French windows with Juliet
        /// railings above, white or dark window frames, downpipes between the houses, a flat roof with a coping and,
        /// where the data says so, a set-back top storey with a roof terrace (glass railing, privacy walls, pergola).
        /// The garden side has big glass doors and small balconies. Returns false for outlines that are not boxy.
        /// </summary>
        static bool Townhouse(MeshBuilder mb, List<Vector2> poly, float baseY, FacadeData f)
        {
            var box = Roofs.Box(poly);
            float L = box.L, W = box.W;
            float area = Mathf.Abs(Triangulator.SignedArea(poly));
            if (W < 2.5f || area < 0.82f * 4f * L * W) return false;

            float ground = baseY + 0.4f;
            float sh = f.storeyH > 0 ? f.storeyH : 3f;
            Shops.SetFloor(f.id, ground, sh);
            int storeys = Mathf.Max(2, f.storeys);
            float top = ground + storeys * sh;
            var rng = new System.Random((int)(f.id % 100000007));
            Vector2 u = box.u, v = new Vector2(-u.y, u.x);
            // one narrow, deep house whose short end faces the street (Glasbläserallee): that end is the front
            if (2 * W < 9f)
            {
                float sideMin = Mathf.Min(StreetDist(box.c + v * (W + 4f)), StreetDist(box.c - v * (W + 4f)));
                float endMin = Mathf.Min(StreetDist(box.c + u * (L + 4f)), StreetDist(box.c - u * (L + 4f)));
                if (endMin + 1.5f < sideMin) { u = v; v = new Vector2(-u.y, u.x); (L, W) = (W, L); }
            }

            // the street side
            float dPlus = StreetDist(box.c + v * (W + 4f)), dMinus = StreetDist(box.c - v * (W + 4f));
            float fs = dPlus <= dMinus ? 1f : -1f;

            // houses along the long axis, each with its own colour
            int units = Mathf.Max(1, Mathf.RoundToInt(2 * L / 6.2f));
            float uw = 2 * L / units;
            Color wallC = C(f.wall, TownPalette[0]);
            var seq = new List<Color>();
            if (f.sequence != null) foreach (var c in f.sequence) seq.Add(C(c, wallC));
            var cols = new Color[units];
            for (int i = 0; i < units; i++)
            {
                if (seq.Count >= 2) cols[i] = seq[i % seq.Count];
                else if (units == 1) cols[i] = wallC;
                else
                {
                    // mostly the row's own colour, with coloured houses in between (never two equal neighbours)
                    Color c = rng.NextDouble() < 0.45 ? wallC : TownPalette[rng.Next(TownPalette.Length)];
                    if (i > 0 && c == cols[i - 1]) c = c == wallC ? TownPalette[(rng.Next(TownPalette.Length - 1) + 1) % TownPalette.Length] : wallC;
                    cols[i] = c;
                }
            }
            Color frameC = C(f.frame, new Color(0.25f, 0.27f, 0.3f));
            var frameM = Mats.Colored(frameC, 0.4f);
            var whiteFrame = Mats.Colored(new Color(0.97f, 0.97f, 0.96f), 0.4f);
            var glass = Mats.Metallic(new Color(0.16f, 0.2f, 0.25f), 0.92f, 0.35f);
            var rail = Mats.Colored(new Color(0.22f, 0.23f, 0.25f), 0.5f);
            var cap = Mats.Colored(new Color(0.85f, 0.86f, 0.86f), 0.3f);
            var pipe = Mats.Colored(new Color(0.55f, 0.56f, 0.58f), 0.5f);
            var socket = Mats.Colored(new Color(0.62f, 0.62f, 0.6f), 0.1f);
            Color[] garageCols = { new Color(0.16f, 0.33f, 0.62f), new Color(0.3f, 0.32f, 0.35f), new Color(0.62f, 0.4f, 0.22f), new Color(0.92f, 0.92f, 0.9f) };
            Color garageC = !string.IsNullOrEmpty(f.plinth) && f.plinth != f.wall ? C(f.plinth, garageCols[0]) : garageCols[rng.Next(garageCols.Length)];
            var garageM = Mats.Colored(garageC, 0.35f);
            var groove = Mats.Colored(garageC * 0.8f, 0.35f);
            var doorM = Mats.Colored(rng.NextDouble() < 0.5 ? new Color(0.16f, 0.33f, 0.62f) : new Color(0.2f, 0.21f, 0.23f), 0.4f);
            bool gabled = f.roof == "gabled" || f.roof == "hipped";
            bool penthouse = f.penthouse && !gabled && W > 4f;
            bool balconies = !string.IsNullOrEmpty(f.balconies) && f.balconies != "none";
            int pattern = rng.Next(3);

            // a frame: local x along u (-L..L), y up, local z outward on the side 'side' (wall plane at z = W)
            Matrix4x4 saved = mb.Transform;
            float fx = 1f;                                  // -1 where the frame's local x runs against u
            void Frame(float side)
            {
                Vector3 o = new Vector3(v.x * side, 0, v.y * side);
                var rot = Quaternion.LookRotation(o, Vector3.up);
                Vector3 right = rot * Vector3.right;
                fx = Vector2.Dot(new Vector2(right.x, right.z), u) < 0 ? -1f : 1f;
                mb.Transform = saved * Matrix4x4.TRS(new Vector3(box.c.x, 0, box.c.y), rot, Vector3.one);
            }
            void B(Material m, float x0, float x1, float y0, float y1, float z0, float z1)
            {
                x0 *= fx; x1 *= fx;
                mb.Box(m, new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1)), new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1)), 0.5f);
            }

            void Window(float x, float y, float wdt, float sill, float head, Material fr, bool juliet)
            {
                B(fr, x - wdt / 2, x + wdt / 2, y + sill, y + head, W - 0.02f, W + 0.04f);
                B(glass, x - wdt / 2 + 0.07f, x + wdt / 2 - 0.07f, y + sill + 0.07f, y + head - 0.07f, W + 0.04f, W + 0.05f);
                B(fr, x - 0.025f, x + 0.025f, y + sill + 0.07f, y + head - 0.07f, W + 0.05f, W + 0.06f);
                if (sill > 0.5f) B(cap, x - wdt / 2 - 0.05f, x + wdt / 2 + 0.05f, y + sill - 0.05f, y + sill, W, W + 0.1f);
                if (!juliet) return;
                float rw = wdt / 2 + 0.06f;
                B(rail, x - rw, x + rw, y + 0.98f, y + 1.02f, W + 0.12f, W + 0.16f);
                B(rail, x - rw, x + rw, y + 0.16f, y + 0.19f, W + 0.12f, W + 0.15f);
                for (float bx = x - rw + 0.1f; bx < x + rw - 0.05f; bx += 0.12f) B(rail, bx - 0.008f, bx + 0.008f, y + 0.19f, y + 0.98f, W + 0.13f, W + 0.145f);
            }

            float[] Slots() => uw >= 4.8f ? new[] { 0.27f, 0.73f } : new[] { 0.5f };

            for (int side = 0; side < 2; side++)
            {
                float sgn = side == 0 ? fs : -fs;
                bool street = side == 0;
                Frame(sgn);
                // socket below the ground floor
                B(socket, -L, L, baseY, ground, W - 0.12f, W + 0.02f);
                for (int i = 0; i < units; i++)
                {
                    float s0 = -L + i * uw, s1 = s0 + uw;
                    var wallM = Mats.Colored(cols[i], 0.12f);
                    bool dark = cols[i].grayscale < 0.5f;
                    var fr = dark ? whiteFrame : (cols[i].grayscale > 0.85f ? frameM : whiteFrame);
                    B(wallM, s0, s1, ground, top, W - 0.12f, W);
                    // ground floor
                    if (street)
                    {
                        float gx = uw >= 4.8f ? s0 + uw * 0.33f : s0 + uw * 0.5f;
                        float gw = Mathf.Min(2.5f, uw * 0.45f);
                        B(garageM, gx - gw / 2, gx + gw / 2, ground, ground + 2.25f, W - 0.02f, W + 0.03f);
                        for (int g = 1; g < 5; g++) B(groove, gx - gw / 2, gx + gw / 2, ground + g * 0.45f - 0.015f, ground + g * 0.45f + 0.015f, W + 0.03f, W + 0.04f);
                        B(fr, gx - gw / 2 - 0.08f, gx + gw / 2 + 0.08f, ground + 2.25f, ground + 2.33f, W - 0.02f, W + 0.05f);
                        if (uw >= 4.8f)
                        {
                            float dx = s0 + uw * 0.76f;
                            B(doorM, dx - 0.5f, dx + 0.5f, ground, ground + 2.3f, W - 0.02f, W + 0.03f);
                            B(glass, dx - 0.1f, dx + 0.1f, ground + 0.9f, ground + 2.0f, W + 0.03f, W + 0.04f);
                            B(cap, dx - 0.75f, dx + 0.75f, ground + 2.45f, ground + 2.53f, W, W + 0.95f);       // canopy
                            B(cap, dx - 0.6f, dx + 0.6f, ground - 0.4f, ground + 0.02f, W, W + 0.5f);           // step
                            B(rail, dx + 0.65f, dx + 0.95f, ground + 1.3f, ground + 1.6f, W, W + 0.08f);         // letterbox
                        }
                    }
                    else
                    {
                        // garden side: a wide glass door and a window
                        float gx = uw >= 4.8f ? s0 + uw * 0.4f : s0 + uw * 0.5f;
                        Window(gx, ground, Mathf.Min(2.6f, uw * 0.45f), 0.02f, 2.35f, fr, false);
                        if (uw >= 4.8f) Window(s0 + uw * 0.8f, ground, 0.9f, 0.9f, 2.3f, fr, false);
                    }
                    // upper floors
                    for (int st = 1; st < storeys; st++)
                    {
                        float y = ground + st * sh;
                        var slots = Slots();
                        for (int k = 0; k < slots.Length; k++)
                        {
                            float x = s0 + uw * slots[k];
                            bool french = pattern == 0 || (pattern == 1 && (k + st) % 2 == 0) || (pattern == 2 && st < storeys - 1);
                            if (!street && balconies && st == 1 && k == 0)
                            {
                                // a small balcony over the garden
                                Window(x, y, 1.0f, 0.05f, 2.3f, fr, false);
                                B(cap, x - 1.1f, x + 1.1f, y - 0.18f, y, W, W + 1.2f);
                                B(rail, x - 1.1f, x + 1.1f, y + 0.98f, y + 1.03f, W + 1.15f, W + 1.2f);
                                B(Mats.BalconyGlass, x - 1.08f, x + 1.08f, y, y + 0.98f, W + 1.16f, W + 1.18f);
                                foreach (var ex in new[] { x - 1.1f, x + 1.08f }) B(rail, ex, ex + 0.03f, y, y + 1.03f, W, W + 1.2f);
                                continue;
                            }
                            if (french) Window(x, y, 1.0f, 0.05f, 2.35f, fr, true);
                            else Window(x, y, 1.0f, 0.9f, 2.3f, fr, false);
                        }
                    }
                    // downpipe and a thin joint between two houses
                    if (i > 0)
                    {
                        B(cap, s0 - 0.04f, s0 + 0.04f, ground, top, W, W + 0.03f);
                        B(pipe, s0 + 0.08f, s0 + 0.16f, baseY, top, W + 0.03f, W + 0.11f);
                    }
                }
                // coping along this side
                if (!gabled) B(cap, -L - 0.06f, L + 0.06f, top, top + 0.22f, W - 0.3f, W + 0.08f);
            }

            // the two end walls (gables of the row), with a window per floor
            for (int e = 0; e < 2; e++)
            {
                float ex = e == 0 ? -L : L;
                var wallM = Mats.Colored(cols[e == 0 ? 0 : units - 1], 0.12f);
                // build in a frame whose outward axis is along u
                Vector3 o = new Vector3(u.x * (e == 0 ? -1 : 1), 0, u.y * (e == 0 ? -1 : 1));
                mb.Transform = saved * Matrix4x4.TRS(new Vector3(box.c.x, 0, box.c.y), Quaternion.LookRotation(o, Vector3.up), Vector3.one);
                fx = 1f;
                B(socket, -W, W, baseY, ground, L - 0.12f, L + 0.02f);
                B(wallM, -W, W, ground, top, L - 0.12f, L);
                if (!gabled) B(cap, -W - 0.06f, W + 0.06f, top, top + 0.22f, L - 0.3f, L + 0.08f);
                for (int st = 1; st < storeys; st++)
                {
                    float y = ground + st * sh;
                    B(whiteFrame, -0.4f, 0.4f, y + 0.9f, y + 2.2f, L - 0.02f, L + 0.04f);
                    B(glass, -0.33f, 0.33f, y + 0.97f, y + 2.13f, L + 0.04f, L + 0.05f);
                }
            }
            mb.Transform = saved;

            // roof
            var rect = new List<Vector2>
            {
                box.c - u * L - v * W, box.c + u * L - v * W, box.c + u * L + v * W, box.c - u * L + v * W
            };
            if (Triangulator.SignedArea(rect) < 0) rect.Reverse();
            if (gabled)
            {
                var roofC = C(f.roofColour, new Color(0.32f, 0.31f, 0.30f));
                mb.Polygon(Mats.Roof, rect, top, true);
                Roofs.Add(mb, rect, top + 0.02f, f.roof, 0f, Mats.RoofTiles(roofC), Mats.Colored(cols[0], 0.12f));
                return true;
            }
            mb.Polygon(Mats.Roof, rect, top + 0.02f, true);
            if (!penthouse) return true;

            // set-back top storey: 2.2 m back from the street, a roof terrace in front
            float ph = sh - 0.15f, back = 0.3f, front = 2.2f;
            Frame(fs);
            var phWall = Mats.Colored(new Color(0.85f, 0.86f, 0.87f), 0.15f);
            for (int i = 0; i < units; i++)
            {
                float s0 = -L + i * uw, s1 = s0 + uw;
                bool darkUnit = cols[i].grayscale < 0.5f;
                var pm = darkUnit ? Mats.Colored(cols[i], 0.15f) : phWall;
                float zf = W - front;
                B(pm, s0 + 0.15f, s1 - 0.15f, top, top + ph, zf - 0.12f, zf);
                B(pm, s0 + 0.15f, s1 - 0.15f, top, top + ph, -W + back, -W + back + 0.12f);
                B(pm, s0 + 0.15f, s0 + 0.27f, top, top + ph, -W + back, zf);
                B(pm, s1 - 0.27f, s1 - 0.15f, top, top + ph, -W + back, zf);
                // a big glass front onto the terrace
                float gw = Mathf.Min(3.2f, uw - 1.2f);
                float gx = (s0 + s1) / 2;
                B(frameM, gx - gw / 2, gx + gw / 2, top + 0.05f, top + 2.35f, zf, zf + 0.04f);
                B(glass, gx - gw / 2 + 0.06f, gx + gw / 2 - 0.06f, top + 0.1f, top + 2.3f, zf + 0.04f, zf + 0.05f);
                B(frameM, gx - 0.02f, gx + 0.02f, top + 0.1f, top + 2.3f, zf + 0.05f, zf + 0.06f);
                // roof of the top storey with a thin fascia
                B(cap, s0 + 0.05f, s1 - 0.05f, top + ph, top + ph + 0.2f, -W + back - 0.1f, zf + 0.25f);
                // privacy wall to the neighbour's terrace and, on dark houses, a pergola frame
                if (i > 0) B(cap, s0 - 0.05f, s0 + 0.05f, top, top + 1.8f, zf, W - 0.2f);
                if (darkUnit)
                {
                    B(pm, s0 + 0.15f, s0 + 0.3f, top, top + ph + 0.2f, W - 0.35f, W - 0.2f);
                    B(pm, s1 - 0.3f, s1 - 0.15f, top, top + ph + 0.2f, W - 0.35f, W - 0.2f);
                    B(pm, s0 + 0.15f, s1 - 0.15f, top + ph, top + ph + 0.2f, W - 0.35f, W - 0.2f);
                    B(pm, s0 + 0.15f, s0 + 0.3f, top + ph, top + ph + 0.2f, zf, W - 0.2f);
                    B(pm, s1 - 0.3f, s1 - 0.15f, top + ph, top + ph + 0.2f, zf, W - 0.2f);
                }
            }
            // terrace railing along the street edge: posts, handrail and glass
            float rz = W - 0.12f;
            B(rail, -L + 0.1f, L - 0.1f, top + 1.05f, top + 1.1f, rz - 0.03f, rz + 0.03f);
            B(Mats.BalconyGlass, -L + 0.1f, L - 0.1f, top + 0.22f, top + 1.05f, rz - 0.01f, rz + 0.01f);
            for (float px = -L + 0.12f; px <= L - 0.1f; px += 1.4f) B(rail, px - 0.02f, px + 0.02f, top + 0.22f, top + 1.1f, rz - 0.02f, rz + 0.02f);
            mb.Transform = saved;
            return true;
        }

        // ------------------------------------------------------------------ Dorfkirche Stralau
        /// <summary>Where the church tower stands (set while the world is built), for the story and the bell.</summary>
        public static bool HasChurch;
        public static Vector2 TowerCentre, TowerWest;
        public static float TowerSize, TowerGround;

        /// <summary>
        /// Dorfkirche Stralau, after a second Street View pass: a fieldstone hall nave (grey, brown and rust stones,
        /// red-brick round-arched windows, three per side) under a steep red-brown plain-tile roof with low eaves; a pale
        /// plastered polygonal apse at the east end with pointed windows; the small sacristy; and at the west end the
        /// white rendered tower in three stages (oculus, arched louvres, clock faces) with a tall dark slate octagonal
        /// spire, four corner pinnacles and a cross.
        /// </summary>
        static void Church(MeshBuilder mb, List<Vector2> poly, float baseY, FacadeData f)
        {
            float ground = baseY + 0.4f;
            var b = Roofs.Box(poly);
            Vector2 west = b.u.x < 0 ? b.u : -b.u;
            Vector2 side = new Vector2(-west.y, west.x);
            float ts = Mathf.Min(5.6f, b.W * 1.2f);
            Vector2 tc = b.c + west * (b.L - ts / 2);
            TowerCentre = tc; TowerWest = west; TowerSize = ts; TowerGround = ground; HasChurch = true;
            ChurchInterior.Plan(poly, b.c, west, b.L, ts, ground); wallId = f.id;   // the walk-in interior (World/ChurchInterior.cs)

            // the nave is the footprint east of the tower
            var navePoly = ClipHalfPlane(poly, b.c + west * (b.L - ts + 0.05f), -west);
            if (navePoly.Count < 3) navePoly = poly;
            float eaves = ground + 5.65f;   // high enough for the organ gallery inside (ChurchInterior.C)
            var stone = FieldstoneFacade();
            Walls(mb, navePoly, baseY, eaves, _ => stone, 4.4f, 4.4f, ground, b, 1);
            mb.Polygon(Mats.Roof, navePoly, eaves, true);
            var tiles = Mats.RoofTiles(C(f.roofColour, new Color(0.6f, 0.3f, 0.21f)));
            var nb = Roofs.Box(navePoly);
            Roofs.Add(mb, navePoly, eaves, "hipped", Mathf.Clamp(nb.W * 1.25f, 4.5f, 6.8f), tiles, stone);

            // the apse: the rounded east end, plastered pale pink, with tall pointed windows
            var plaster = Mats.Colored(new Color(0.93f, 0.86f, 0.82f), 0.08f);
            var glass = Mats.Colored(new Color(0.16f, 0.18f, 0.2f), 0.7f);
            var brickRed = Mats.Colored(new Color(0.6f, 0.26f, 0.18f), 0.1f);
            Vector2 east = -west;
            float eastLimit = Vector2.Dot(b.c - b.c, east) + b.L - 5.5f;
            for (int i = 0; i < navePoly.Count; i++)
            {
                Vector2 p0 = navePoly[i], p1 = navePoly[(i + 1) % navePoly.Count];
                if (Vector2.Dot(p0 - b.c, east) < eastLimit || Vector2.Dot(p1 - b.c, east) < eastLimit) continue;
                Vector2 d = (p1 - p0).normalized, n = new Vector2(d.y, -d.x);
                if (Vector2.Dot(n, (p0 + p1) / 2 - b.c) < 0) n = -n;
                float len = Vector2.Distance(p0, p1);
                Vector2 o = n * 0.03f;
                mb.Quad(plaster, V(p0 + o, baseY), V(p0 + o, eaves), V(p1 + o, eaves), V(p1 + o, baseY), 0.5f);
                if (len > 1.6f)
                {
                    Vector2 m = (p0 + p1) / 2 + n * 0.05f;
                    mb.Quad(glass, V(m - d * 0.32f, ground + 1.3f), V(m - d * 0.32f, ground + 3.4f), V(m + d * 0.32f, ground + 3.4f), V(m + d * 0.32f, ground + 1.3f), 1f);
                    mb.Triangle(glass, V(m - d * 0.32f, ground + 3.4f), V(m, ground + 4.05f), V(m + d * 0.32f, ground + 3.4f), Vector2.zero, Vector2.zero, Vector2.zero);
                }
            }
            // a plinth of grey fieldstone round the whole nave
            Band(mb, navePoly, baseY, ground + 0.45f, Mats.Colored(new Color(0.45f, 0.43f, 0.4f), 0.05f), 0.08f);

            // the tower: white render, three stages divided by thin cornices
            var render = Mats.Colored(new Color(0.94f, 0.93f, 0.9f), 0.08f);
            var dark = Mats.Colored(new Color(0.1f, 0.1f, 0.1f), 0.2f);
            float s1 = ground + 9f, s2 = ground + 15.5f, s3 = ground + 21f, apex = s3 + 18f;
            ChurchInterior.TowerShell(mb, tc, west, ts / 2, baseY, s3, render);   // as TowerBox, with the west door and the arch open
            foreach (var y in new[] { s1, s2, s3 }) Band(mb, Square(tc, west, ts / 2), y - 0.12f, y + 0.12f, render, 0.14f);
            Band(mb, Square(tc, west, ts / 2), s3 - 0.1f, s3 + 0.35f, render, 0.28f);
            foreach (var dir in new[] { west, -west, side, -side })
            {
                Vector2 along = new Vector2(dir.y, -dir.x);
                Vector2 face = tc + dir * (ts / 2 + 0.02f);
                // stage 1: a round oculus (west and the two sides; the east face meets the nave roof)
                if (dir != -west)
                    for (int k = 0; k < 12; k++)
                    {
                        float a0 = k * Mathf.PI / 6, a1 = (k + 1) * Mathf.PI / 6;
                        Vector3 cc = V(face, ground + 6.6f);
                        mb.Triangle(dark, cc, V(face, 0) + (V(along, 0) * Mathf.Cos(a1) + Vector3.up * Mathf.Sin(a1)) * 0.5f + Vector3.up * (ground + 6.6f), V(face, 0) + (V(along, 0) * Mathf.Cos(a0) + Vector3.up * Mathf.Sin(a0)) * 0.5f + Vector3.up * (ground + 6.6f), Vector2.zero, Vector2.zero, Vector2.zero);
                    }
                // stage 2: one tall round-arched louvre opening
                mb.Quad(dark, V(face - along * 0.45f, s1 + 1.4f), V(face - along * 0.45f, s2 - 1.5f), V(face + along * 0.45f, s2 - 1.5f), V(face + along * 0.45f, s1 + 1.4f), 1f);
                for (int k = 0; k < 8; k++)
                {
                    float a0 = k * Mathf.PI / 8, a1 = (k + 1) * Mathf.PI / 8;
                    Vector3 cc = V(face, s2 - 1.5f);
                    mb.Triangle(dark, cc, cc + V(along, 0) * (0.45f * Mathf.Cos(a1)) + Vector3.up * (0.45f * Mathf.Sin(a1)), cc + V(along, 0) * (0.45f * Mathf.Cos(a0)) + Vector3.up * (0.45f * Mathf.Sin(a0)), Vector2.zero, Vector2.zero, Vector2.zero);
                }
                for (float ly = s1 + 1.6f; ly < s2 - 1.6f; ly += 0.3f)
                    mb.Quad(render, V(face - along * 0.43f + dir * 0.02f, ly), V(face - along * 0.43f + dir * 0.02f, ly + 0.06f), V(face + along * 0.43f + dir * 0.02f, ly + 0.06f), V(face + along * 0.43f + dir * 0.02f, ly), 1f);
                // stage 3: the clock face, white with black numerals and hands
                Vector3 clock = V(face + dir * 0.02f, (s2 + s3) / 2f);
                var white = Mats.Colored(new Color(0.97f, 0.97f, 0.95f), 0.3f);
                for (int k = 0; k < 24; k++)
                {
                    float a0 = k * Mathf.PI / 12, a1 = (k + 1) * Mathf.PI / 12;
                    mb.Triangle(white, clock, clock + V(along, 0) * (1.05f * Mathf.Cos(a1)) + Vector3.up * (1.05f * Mathf.Sin(a1)), clock + V(along, 0) * (1.05f * Mathf.Cos(a0)) + Vector3.up * (1.05f * Mathf.Sin(a0)), Vector2.zero, Vector2.zero, Vector2.zero);
                    mb.Triangle(dark, clock - V(dir, 0) * 0.005f, clock + V(along, 0) * (1.12f * Mathf.Cos(a0)) + Vector3.up * (1.12f * Mathf.Sin(a0)) - V(dir, 0) * 0.005f, clock + V(along, 0) * (1.12f * Mathf.Cos(a1)) + Vector3.up * (1.12f * Mathf.Sin(a1)) - V(dir, 0) * 0.005f, Vector2.zero, Vector2.zero, Vector2.zero);
                }
                Vector3 cf = clock + V(dir, 0) * 0.02f;
                for (int h = 0; h < 12; h++)
                {
                    float a = h * Mathf.PI / 6;
                    Vector3 mk = cf + V(along, 0) * (0.88f * Mathf.Cos(a)) + Vector3.up * (0.88f * Mathf.Sin(a));
                    mb.Quad(dark, mk - V(along, 0) * 0.04f - Vector3.up * 0.04f, mk - V(along, 0) * 0.04f + Vector3.up * 0.04f, mk + V(along, 0) * 0.04f + Vector3.up * 0.04f, mk + V(along, 0) * 0.04f - Vector3.up * 0.04f, 1f);
                }
                // hands at five to twelve
                mb.Quad(dark, cf - V(along, 0) * 0.03f, cf - V(along, 0) * 0.03f + Vector3.up * 0.8f, cf + V(along, 0) * 0.03f + Vector3.up * 0.8f, cf + V(along, 0) * 0.03f, 1f);
                Vector3 hr = (V(along, 0) * -0.26f + Vector3.up * 0.45f);
                mb.Quad(dark, cf - V(along, 0) * 0.035f, cf - V(along, 0) * 0.035f + hr, cf + V(along, 0) * 0.035f + hr, cf + V(along, 0) * 0.035f, 1f);
            }
            // the tall octagonal slate spire with four corner pinnacles, and the cross
            var slate = Mats.Opaque(new Color(0.24f, 0.25f, 0.27f), 0.4f, 0.2f);
            Spire(mb, tc, ts / 2 - 0.2f, s3 + 0.3f, apex, slate);
            foreach (var cs in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
            {
                Vector2 pc = tc + west * (cs.x * (ts / 2 - 0.4f)) + side * (cs.y * (ts / 2 - 0.4f));
                Spire(mb, pc, 0.34f, s3 + 0.3f, s3 + 3.4f, slate);
            }
            var metal = Mats.Opaque(new Color(0.35f, 0.34f, 0.3f), 0.6f, 0.7f);
            mb.Box(metal, V(tc, apex) - new Vector3(0.05f, 0, 0.05f), V(tc, apex + 1.6f) + new Vector3(0.05f, 0, 0.05f));
            mb.Box(metal, V(tc, apex + 1.0f) - new Vector3(0.4f, 0, 0.05f), V(tc, apex + 1.1f) + new Vector3(0.4f, 0, 0.05f));
        }

        static List<Vector2> ClipHalfPlane(List<Vector2> poly, Vector2 point, Vector2 keepDir)
        {
            var res = new List<Vector2>();
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                float da = Vector2.Dot(a - point, keepDir), db = Vector2.Dot(b - point, keepDir);
                if (da >= 0) res.Add(a);
                if ((da >= 0) != (db >= 0)) res.Add(a + (b - a) * (da / (da - db)));
            }
            return res;
        }

        /// <summary>Fieldstone wall with a red-brick round-arched window in each bay (the Dorfkirche nave).</summary>
        static Material FieldstoneFacade()
        {
            if (cache.TryGetValue("fieldstone", out var m)) return m;
            const int W = 128, H = 128;
            var px = new Color32[W * H];
            var rng = new System.Random(1459);
            // stones: jittered cells, each a colour from grey, brown, ochre and rust
            Color[] stones = { new Color(0.52f, 0.5f, 0.47f), new Color(0.45f, 0.4f, 0.35f), new Color(0.6f, 0.5f, 0.38f), new Color(0.55f, 0.36f, 0.26f), new Color(0.4f, 0.39f, 0.38f), new Color(0.63f, 0.58f, 0.52f) };
            var centres = new List<(Vector2 p, Color c)>();
            for (int gy = 0; gy < 10; gy++)
                for (int gx = 0; gx < 8; gx++)
                    centres.Add((new Vector2((gx + 0.2f + 0.6f * (float)rng.NextDouble()) / 8f, (gy + 0.2f + 0.6f * (float)rng.NextDouble()) / 10f), stones[rng.Next(stones.Length)] * (0.9f + 0.2f * (float)rng.NextDouble())));
            Color mortar = new Color(0.72f, 0.69f, 0.63f);
            Color glassLo = new Color(0.15f, 0.17f, 0.2f), glassHi = new Color(0.36f, 0.42f, 0.48f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float d1 = 9, d2 = 9; Color c1 = mortar;
                    foreach (var (p, c) in centres)
                    {
                        Vector2 dd = new Vector2(Mathf.Repeat(u - p.x + 0.5f, 1f) - 0.5f, (Mathf.Repeat(v - p.y + 0.5f, 1f) - 0.5f) * 0.8f);
                        float d = dd.magnitude;
                        if (d < d1) { d2 = d1; d1 = d; c1 = c; } else if (d < d2) d2 = d;
                    }
                    Color col = d2 - d1 < 0.012f ? mortar : c1 * (0.92f + 0.08f * Mathf.PerlinNoise(u * 40f, v * 40f));
                    // round-arched window with a red brick surround
                    float x0 = 0.38f, x1 = 0.62f, y0 = 0.2f, ys = 0.72f, r = (x1 - x0) / 2, cx = 0.5f;
                    float du = (u - cx) / r, dv = (v - ys) / r;
                    bool inWin = (u > x0 && u < x1 && v > y0 && v <= ys) || (v > ys && du * du + dv * dv < 1f);
                    float ro = 1.45f;
                    bool inBrick = !inWin && ((u > x0 - 0.06f && u < x1 + 0.06f && v > y0 - 0.04f && v <= ys) || (v > ys && du * du + dv * dv < ro * ro));
                    if (inBrick)
                    {
                        bool joint = (y % 4 == 0) || ((x + (y / 4 % 2) * 3) % 6 == 0);
                        col = joint ? mortar : new Color(0.6f, 0.26f, 0.18f) * (0.9f + 0.15f * (float)rng.NextDouble());
                    }
                    if (inWin)
                    {
                        col = Color.Lerp(glassLo, glassHi, (v - y0) / 0.7f);
                        if (Mathf.Abs(u - cx) < 0.008f || Mathf.Abs(((v - y0) * 12f) % 1f - 0.5f) > 0.46f) col = new Color(0.12f, 0.12f, 0.12f);   // lead cames
                    }
                    px[y * W + x] = col;
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(true);
            m = Mats.Opaque(Color.white, 0.06f);
            m.mainTexture = t;
            cache["fieldstone"] = m;
            return m;
        }

        static List<Vector2> Square(Vector2 c, Vector2 u, float h)
        {
            Vector2 v = new Vector2(-u.y, u.x);
            var l = new List<Vector2> { c - u * h - v * h, c + u * h - v * h, c + u * h + v * h, c - u * h + v * h };
            if (Triangulator.SignedArea(l) < 0) l.Reverse();
            return l;
        }

        static void TowerBox(MeshBuilder mb, Vector2 c, Vector2 u, float h, float y0, float y1, Material m)
        {
            var sq = Square(c, u, h);
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = sq[i], b = sq[(i + 1) % 4];
                mb.Quad(m, V(a, y0), V(a, y1), V(b, y1), V(b, y0), 0.5f);
            }
            mb.Polygon(m, sq, y1, true);
        }

        static void Spire(MeshBuilder mb, Vector2 c, float r, float y0, float y1, Material m)
        {
            Vector3 apex = V(c, y1);
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * Mathf.PI / 4, a1 = (i + 1) * Mathf.PI / 4;
                Vector3 p = V(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, y0), q = V(c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, y0);
                mb.Triangle(m, q, p, apex, new Vector2(1, 0), new Vector2(0, 0), new Vector2(0.5f, 4f));
            }
        }

        // ------------------------------------------------------------------ facade textures
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        /// <summary>One window bay x one storey: wall (plaster or brick), window of the given type with frame, sill and glass.</summary>
        static Material Facade(Color wall, Color frame, string window, bool brick, bool rusticated, bool groundFloor)
        {
            string key = $"{wall}{frame}{window}{brick}{rusticated}{groundFloor}{blinds}";
            if (cache.TryGetValue(key, out var m)) return m;
            const int W = 128, H = 128;
            var px = new Color32[W * H];
            var rng = new System.Random(key.GetHashCode());
            Color glassLo = new Color(0.17f, 0.21f, 0.25f), glassHi = new Color(0.42f, 0.5f, 0.58f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float n = (float)rng.NextDouble() * 0.05f;
                    Color c = wall * (0.96f + n);
                    if (brick)
                    {
                        int row = y / 4;
                        bool mortar = y % 4 == 0 || (x + (row % 2) * 4) % 8 == 0;
                        c = mortar ? Color.Lerp(wall, new Color(0.78f, 0.75f, 0.7f), 0.55f) : wall * (0.88f + (float)rng.NextDouble() * 0.2f);
                    }
                    if (rusticated && y % 12 == 0) c *= 0.82f;     // horizontal grooves in the Altbau ground floor
                    var (x0, x1, y0, y1) = Opening(window, groundFloor);
                    bool arched = window == "arched" || window == "pointed";
                    float archTop = y1, archR = (x1 - x0) / 2, cx = (x0 + x1) / 2;
                    bool inArch = false, inArchFrame = false;
                    if (arched)
                    {
                        float yb = y1 - archR;
                        if (v > yb)
                        {
                            float dx = (u - cx) / archR, dy = (v - yb) / (window == "pointed" ? archR * 1.6f : archR);
                            float d = window == "pointed" ? Mathf.Abs(dx) + dy * dy : dx * dx + dy * dy;
                            inArch = d < 1f; inArchFrame = d < 1.25f;
                        }
                        else { inArch = u > x0 && u < x1 && v > y0; inArchFrame = u > x0 - 0.03f && u < x1 + 0.03f && v > y0 - 0.03f; }
                    }
                    bool glass = arched ? inArch : u > x0 && u < x1 && v > y0 && v < y1;
                    bool frm = arched ? inArchFrame && !inArch : u > x0 - 0.025f && u < x1 + 0.025f && v > y0 - 0.025f && v < y1 + 0.025f && !glass;
                    if (window == "altbau_ornament" || (!brick && window == "tall" && !groundFloor))
                    {
                        // Altbau: lintel cornice and a slightly lighter surround
                        if (u > x0 - 0.07f && u < x1 + 0.07f && v > y1 + 0.025f && v < y1 + 0.07f) c = Color.Lerp(c, Color.white, 0.45f);
                        else if (!glass && !frm && u > x0 - 0.06f && u < x1 + 0.06f && v > y0 - 0.06f && v < y1 + 0.03f) c = Color.Lerp(c, Color.white, 0.18f);
                    }
                    if (frm) c = frame;
                    if (glass)
                    {
                        c = Color.Lerp(glassLo, glassHi, Mathf.InverseLerp(y0, y1, v) * 0.8f + n);
                        // glass curtain wall (the Treptowers): blue-grey reflective glass, a slim silver mullion grid,
                        // and a darker spandrel band at every floor slab
                        if (window == "curtain")
                        {
                            c = Color.Lerp(new Color(0.22f, 0.33f, 0.46f), new Color(0.5f, 0.64f, 0.78f), Mathf.InverseLerp(y0, y1, v) * 0.7f + n * 2f);
                            if (v < y0 + 0.16f) c = new Color(0.2f, 0.27f, 0.35f);
                            if (Mathf.Abs((u * 2f) % 1f - 0.5f) > 0.47f) c = frame;
                        }
                        // glazing bars
                        if (window == "tall" || window == "floor" || window == "arched" || window == "pointed")
                            if (Mathf.Abs(u - cx) < 0.012f || (window == "tall" && Mathf.Abs(v - (y0 + (y1 - y0) * 0.68f)) < 0.012f)) c = frame;
                        if (window == "band" && Mathf.Abs((u * 4f) % 1f - 0.5f) > 0.47f) c = frame;
                        // old factory windows: a steel grid of small panes, one pane tilted open here and there
                        if (window == "factory")
                        {
                            float gu = (u - x0) / (x1 - x0) * 6f, gv = (v - y0) / (y1 - y0) * 5f;
                            if (Mathf.Abs(gu - Mathf.Round(gu)) < 0.06f || Mathf.Abs(gv - Mathf.Round(gv)) < 0.07f) c = frame;
                            else if ((int)gu == 2 && (int)gv == 3) c = Color.Lerp(c, glassHi, 0.5f);
                        }
                        if (window == "floor" && !groundFloor && v > y0 + 0.28f && v < y0 + 0.31f) c = new Color(0.25f, 0.26f, 0.28f);
                        // external venetian blinds, lowered over the top half
                        if (blinds && !groundFloor && v > y0 + (y1 - y0) * 0.5f)
                            c = (y % 3 == 0) ? new Color(0.32f, 0.34f, 0.36f) : new Color(0.46f, 0.48f, 0.5f);
                    }
                    // sill
                    if (blinds && !groundFloor && !arched && u > x0 - 0.03f && u < x1 + 0.03f && v > y1 + 0.025f && v < y1 + 0.06f) c = new Color(0.4f, 0.42f, 0.44f);   // blind box
                    if (!arched && window != "band" && u > x0 - 0.05f && u < x1 + 0.05f && v > y0 - 0.05f && v < y0 - 0.025f) c = Color.Lerp(wall, Color.white, 0.6f) * 0.95f;
                    px[y * W + x] = c;
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px);
            t.Apply(true);
            m = Mats.Opaque(Color.white, window == "curtain" ? 0.7f : 0.08f, window == "curtain" ? 0.35f : 0f);
            m.mainTexture = t;
            cache[key] = m;
            return m;
        }

        static (float x0, float x1, float y0, float y1) Opening(string w, bool groundFloor)
        {
            switch (w)
            {
                case "none": return (2f, 2f, 2f, 2f);      // blank: only the wall texture
                case "tall": return groundFloor ? (0.3f, 0.7f, 0.3f, 0.86f) : (0.3f, 0.7f, 0.2f, 0.86f);
                case "band": return (0.03f, 0.97f, 0.3f, 0.8f);
                case "floor": return (0.12f, 0.88f, 0.03f, 0.88f);
                case "slit": return (0.42f, 0.58f, 0.08f, 0.9f);
                case "arched": return (0.3f, 0.7f, 0.18f, 0.82f);
                case "pointed": return (0.38f, 0.62f, 0.2f, 0.85f);
                case "factory": return (0.1f, 0.9f, 0.14f, 0.86f);
                case "curtain": return (0.02f, 0.98f, 0.02f, 0.99f);
                default: return (0.2f, 0.8f, 0.28f, 0.82f);
            }
        }
    }
}
