using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// DB Systel, Kynaststraße 1-3 (OSM way 571652305): the long ten-storey office the railway's IT company moved into at
    /// the start of Stralau, between Kynaststraße and Glasbläserallee, with the EDEKA in its south end. Street View (2022)
    /// still shows it with builders' fences; here it is finished. Facades (facades.json) draws the white walls with
    /// storey-high glazing; this adds what makes it look like the real one on both long sides: a white floor band that
    /// stands out at every storey, slim white fins between the window bays, a glazed ground floor behind white columns,
    /// a glass balustrade round the roof with the plant rooms set back, the red DB sign on the roof edge, and the main
    /// entrance on Kynaststraße: a two-storey glass lobby under a flat canopy with the DB logo and "DB Systel" on it,
    /// a revolving door, a paved forecourt with black bollards and bike stands.
    /// </summary>
    public static class DbSystel
    {
        public const long Id = 571652305;
        public static bool Is(long id) => id == Id;

        /// <summary>The Google Maps pin of DB Systel (52.497083, 13.4668193): the main entrance is on the street front nearest it.</summary>
        static readonly Vector2 Pin = new Vector2(-177.4f, 322.6f);

        public static System.Func<float, float, float> GroundAt;
        public static Transform Root;
        public static bool Built { get; private set; }
        public static Vector3 EntranceOutside, EntranceLook, RoofSign;
        public static int Fins, Bands;

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        public static void Details(MeshBuilder mb, List<Vector2> poly, float ground, float sh, int storeys, float top)
        {
            Built = true; Fins = Bands = 0;
            var white = Mats.Colored(new Color(0.94f, 0.94f, 0.93f), 0.2f);
            var whiteEdge = Mats.Colored(new Color(0.86f, 0.87f, 0.87f), 0.2f);
            var frame = Mats.Colored(new Color(0.18f, 0.19f, 0.21f), 0.5f);
            bool ccw = Triangulator.SignedArea(poly) > 0;
            int n = poly.Count;

            // the main entrance: the longest-enough street front nearest the pin
            int entEdge = -1; float entBest = float.MaxValue, entT = 0.5f;
            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 18f || Shops.Opening(Id, a, b, out _, out _, out _)) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                if (Vector2.Dot(o, new Vector2(-0.85f, 0.5f)) < 0.3f) continue;      // the Kynaststraße side faces west-north-west
                float t = Mathf.Clamp(Vector2.Dot(Pin - a, d), 9f, len - 9f);
                float dist = (a + d * t - Pin).magnitude;
                if (dist < entBest) { entBest = dist; entEdge = k; entT = t / len; }
            }
            const float entHalf = 7.5f;

            for (int k = 0; k < n; k++)
            {
                Vector2 a = ccw ? poly[k] : poly[n - 1 - k];
                Vector2 b = ccw ? poly[(k + 1) % n] : poly[(n - 2 - k + n) % n];
                float len = (b - a).magnitude;
                if (len < 1.5f) continue;
                Vector2 d = (b - a) / len, o = new Vector2(d.y, -d.x);
                bool shop = Shops.Opening(Id, a, b, out float s0, out float s1, out _);
                bool ent = k == entEdge;
                float e0 = ent ? entT * len - entHalf : -1f, e1 = ent ? entT * len + entHalf : -1f;

                // the white floor band at every storey, 0.4 m proud of the glass (and the top one as the roof edge)
                for (int i = 1; i <= storeys; i++)
                {
                    float y = ground + i * sh;
                    Vector2 p = a - d * 0.2f, q = b + d * 0.2f;
                    mb.Wall(i == storeys ? white : whiteEdge, p + o * 0.2f, q + o * 0.2f, y - (i == storeys ? 0.5f : 0.34f), y + (i == storeys ? 0.15f : 0.02f), 0.42f);
                    Bands++;
                }
                // slim fins between the bays, on the upper floors (the texture's bays line up with them)
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / 1.35f));
                if (len >= 3f)
                    for (int i = 0; i <= bays; i++)
                    {
                        Vector2 p = a + d * (len * i / bays);
                        mb.Wall(white, p + o * 0.02f, p + o * 0.36f, ground + sh, top - 0.35f, 0.11f);
                        Fins++;
                    }
                // the glazed ground floor behind white columns, every fourth bay (not in the EDEKA shopfront, not at the lobby)
                if (len >= 4f)
                    for (int i = 0; i <= bays; i += 4)
                    {
                        float t = len * i / bays;
                        if (shop && t / len > s0 - 0.02f && t / len < s1 + 0.02f) continue;
                        if (ent && t > e0 - 0.6f && t < e1 + 0.6f) continue;
                        Vector2 p = a + d * t + o * 0.45f;
                        mb.Box(white, V(p, ground - 0.3f) - new Vector3(0.22f, 0, 0.22f), V(p, ground + sh - 0.3f) + new Vector3(0.22f, 0, 0.22f));
                    }
                // a glass balustrade round the roof terrace, set just inside the edge
                {
                    Vector2 p = a + o * -0.35f, q = b + o * -0.35f;
                    mb.Wall(Mats.Glass, p, q, top + 0.15f, top + 1.25f, 0.03f);
                    mb.Wall(frame, p, q, top + 1.2f, top + 1.27f, 0.06f);
                }
                if (ent) Entrance(mb, a, d, o, entT * len, entHalf, ground, sh, top, white, frame);
            }

            // plant rooms on the roof, set back from the edge, and the red DB sign on the roof edge above the entrance
            var box = Roofs.Box(poly);
            var plant = Mats.Colored(new Color(0.72f, 0.73f, 0.74f), 0.15f);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 c = box.c + box.u * (box.L * 0.28f * i);
                if (!Triangulator.PointInPolygon(c, poly)) continue;
                Vector2 side = new Vector2(-box.u.y, box.u.x);
                var corners = new List<Vector2> { c - box.u * 7f - side * 3.5f, c + box.u * 7f - side * 3.5f, c + box.u * 7f + side * 3.5f, c - box.u * 7f + side * 3.5f };
                bool inside = true;
                foreach (var p in corners) if (!Triangulator.PointInPolygon(p, poly)) inside = false;
                if (!inside) continue;
                mb.Wall(plant, c - box.u * 7f, c + box.u * 7f, top + 0.12f, top + 3.4f, 7f);
                mb.Wall(Mats.Anthracite, c - box.u * 7.1f, c + box.u * 7.1f, top + 3.4f, top + 3.55f, 7.2f);
            }
        }

        /// <summary>The main entrance: a two-storey glass lobby front with a revolving door, a flat canopy, the DB logo, a forecourt.</summary>
        static void Entrance(MeshBuilder mb, Vector2 a, Vector2 d, Vector2 o, float at, float half, float ground, float sh, float top, Material white, Material frame)
        {
            Vector2 c = a + d * at;
            float lobbyTop = ground + sh * 2f - 0.34f;
            // glass front with dark mullions, a transom at the first floor, a revolving door in the middle
            Vector2 g0 = c - d * half + o * 0.08f, g1 = c + d * half + o * 0.08f;
            mb.Wall(Mats.Glass, g0, g1, ground, lobbyTop, 0.04f);
            for (float x = -half; x <= half + 0.01f; x += 1.5f)
            {
                Vector2 p = c + d * x + o * 0.12f;
                mb.Wall(frame, p - d * 0.04f, p + d * 0.04f, ground, lobbyTop, 0.1f);
            }
            mb.Wall(frame, g0 + o * 0.05f, g1 + o * 0.05f, ground + sh - 0.1f, ground + sh + 0.05f, 0.12f);
            {
                // the revolving door: a glass drum with a dark roof, four wings
                Vector2 rc = c + o * 1.2f;
                for (int i = 0; i < 16; i++)
                {
                    float a0 = i * Mathf.PI / 8f, a1 = (i + 1) * Mathf.PI / 8f;
                    if (i % 8 == 0 || i % 8 == 7) continue;       // the open sides, in and out
                    Vector2 p = rc + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 1.3f, q = rc + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 1.3f;
                    mb.Wall(Mats.Glass, p, q, ground, ground + 2.5f, 0.03f);
                }
                mb.Wall(frame, rc - d * 1.35f, rc + d * 1.35f, ground + 2.5f, ground + 2.75f, 2.7f);
                mb.Wall(Mats.Glass, rc - d * 1.25f, rc + d * 1.25f, ground + 0.02f, ground + 2.5f, 0.03f);
                mb.Wall(Mats.Glass, rc - o * 1.25f, rc + o * 1.25f, ground + 0.02f, ground + 2.5f, 0.03f);
            }
            // the canopy: a thin white slab 4 m deep on two slim steel posts, a dark fascia with the logo
            float cy = ground + 4.2f;
            Vector2 k0 = c - d * (half + 1f), k1 = c + d * (half + 1f);
            mb.Wall(white, k0 + o * 2f, k1 + o * 2f, cy, cy + 0.3f, 4.2f);
            foreach (float x in new[] { -half + 0.5f, half - 0.5f })
            {
                Vector2 p = c + d * x + o * 3.7f;
                mb.Box(Mats.Metal, V(p, ground) - new Vector3(0.08f, 0, 0.08f), V(p, cy) + new Vector3(0.08f, 0, 0.08f));
            }
            for (float x = -half + 1f; x < half; x += 2.5f)
            {
                Vector2 p = c + d * x + o * 2f;
                mb.Box(Mats.LampOn, V(p, cy - 0.02f) - new Vector3(0.25f, 0, 0.25f), V(p, cy) + new Vector3(0.25f, 0, 0.25f));
            }
            // forecourt: grey slabs out to the pavement, a step of granite, black bollards, bike stands
            float gy = GroundAt != null ? Mathf.Max(GroundAt(c.x + o.x * 5f, c.y + o.y * 5f), ground - 0.3f) : ground;
            var slabs = Mats.Sidewalk;
            var fq = new List<Vector2> { c - d * (half + 3f), c + d * (half + 3f), c + d * (half + 3f) + o * 6.5f, c - d * (half + 3f) + o * 6.5f };
            mb.Polygon(slabs, fq, Mathf.Max(gy, ground) + 0.03f, true);
            mb.Wall(Mats.ConcreteDark, fq[3], fq[2], Mathf.Min(gy, ground) - 0.3f, Mathf.Max(gy, ground) + 0.03f, 0.1f);
            for (float x = -half - 2f; x <= half + 2.01f; x += 1.6f)
            {
                if (Mathf.Abs(x) < 2.2f) continue;          // the way in stays open
                Vector2 p = c + d * x + o * 6.9f;
                float py = GroundAt != null ? GroundAt(p.x, p.y) : gy;
                mb.Box(Mats.Black, V(p, py) - new Vector3(0.1f, 0, 0.1f), V(p, py + 0.9f) + new Vector3(0.1f, 0, 0.1f));
            }
            for (int i = 0; i < 6; i++)
            {
                Vector2 p = c + d * (half + 4.5f + i * 1.1f) + o * 3.5f;
                float py = GroundAt != null ? GroundAt(p.x, p.y) : gy;
                mb.Wall(Mats.Metal, p - o * 0.45f, p + o * 0.45f, py + 0.72f, py + 0.78f, 0.05f);
                mb.Wall(Mats.Metal, p - o * 0.45f, p - o * 0.4f, py, py + 0.78f, 0.05f);
                mb.Wall(Mats.Metal, p + o * 0.4f, p + o * 0.45f, py, py + 0.78f, 0.05f);
            }
            // the DB logo on the canopy fascia (red box, white DB), "DB Systel" beside it, and big on the roof edge
            var red = Mats.Colored(new Color(0.93f, 0.11f, 0.14f), 0.35f);
            // a dark fascia standing on the front edge of the canopy, for the lettering
            mb.Wall(Mats.Anthracite, k0 + o * 4.15f, k1 + o * 4.15f, cy, cy + 0.95f, 0.08f);
            Vector2 logo = c - d * (half - 1.6f) + o * 4.22f;
            mb.Wall(red, logo - d * 0.7f, logo + d * 0.7f, cy - 0.15f, cy + 0.85f, 0.06f);
            mb.Wall(Mats.Colored(Color.white, 0.3f), logo - d * 0.58f + o * 0.01f, logo + d * 0.58f + o * 0.01f, cy - 0.05f, cy + 0.75f, 0.06f);
            mb.Wall(red, logo - d * 0.5f + o * 0.02f, logo + d * 0.5f + o * 0.02f, cy + 0.03f, cy + 0.67f, 0.06f);
            EntranceOutside = V(c + o * 14f, ground + 1.7f);
            EntranceLook = V(c, ground + 3f);
            if (Root == null) return;
            var face = Quaternion.LookRotation(-new Vector3(o.x, 0, o.y));
            Gameplay.Boat.AddLabel(Root, "DB", V(logo + o * 0.07f, cy + 0.35f), face, 0.05f, Color.white);
            Gameplay.Boat.AddLabel(Root, "DB Systel", V(c + d * 1.5f + o * 4.22f, cy + 0.47f), face, 0.07f, Color.white);
            // the roof sign: a red panel with DB in white, standing on the roof edge over the entrance
            float roofY = top;
            Vector2 rs = c + o * -0.6f;
            mb.Wall(red, rs - d * 3f, rs + d * 3f, roofY + 0.5f, roofY + 4.5f, 0.25f);
            mb.Wall(Mats.Colored(Color.white, 0.3f), rs - d * 2.6f + o * 0.13f, rs + d * 2.6f + o * 0.13f, roofY + 0.85f, roofY + 4.15f, 0.02f);
            mb.Wall(red, rs - d * 2.25f + o * 0.15f, rs + d * 2.25f + o * 0.15f, roofY + 1.15f, roofY + 3.85f, 0.02f);
            Gameplay.Boat.AddLabel(Root, "DB", V(rs + o * 0.18f, roofY + 2.5f), face, 0.3f, Color.white);
            RoofSign = V(rs, roofY + 2.5f);
        }
    }
}
