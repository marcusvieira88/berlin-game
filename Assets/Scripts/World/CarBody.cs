using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// A car body for every parked car on the peninsula: a shell lofted through cross-sections from the nose to the tail
    /// (a sloping bonnet, rounded corners in plan and section, a boot or a hatch), a raked glasshouse with body-coloured
    /// A and C pillars and a black B pillar, dark wheel arches with the wheels set in them, black side skirts and
    /// bumper lips, door shut lines and handles, shaped head and tail lights, grille, mirrors and number plates.
    /// Built in car space (x right, y up, z forward, ground at y 0) into whatever Transform the builders carry.
    /// </summary>
    public static class CarBody
    {
        public struct Spec
        {
            public float L, W, sill, belt, roof, hood, tail, rakeF, rakeR;
            public float noseDrop, tailDrop;     // how far the bonnet front / boot end sit below the belt line
            public float wheel;                  // wheel radius
            public int doors;                    // 2 or 4 (5 with a hatch: still 4 side doors)
            public bool sliding, rails, oneTailBar, kidney, noGrille;
        }

        /// <summary>Typical proportions for the kinds of car parked in Berlin streets.</summary>
        public static Spec For(string kind, string make = "")
        {
            var s = new Spec { sill = 0.3f, wheel = 0.34f, doors = 4, noseDrop = 0.16f, tailDrop = 0.06f };
            switch (kind)
            {
                case "sedan": s.L = 4.9f; s.W = 1.86f; s.belt = 0.95f; s.roof = 1.46f; s.hood = 1.35f; s.tail = 1.0f; s.rakeF = 0.75f; s.rakeR = 0.6f; s.noseDrop = 0.17f; s.tailDrop = 0.02f; break;
                case "estate": s.L = 4.85f; s.W = 1.85f; s.belt = 0.95f; s.roof = 1.48f; s.hood = 1.3f; s.tail = 0.18f; s.rakeF = 0.75f; s.rakeR = 0.18f; s.rails = true; break;
                case "suv": s.L = 4.9f; s.W = 1.98f; s.belt = 1.1f; s.roof = 1.72f; s.hood = 1.2f; s.tail = 0.25f; s.rakeF = 0.6f; s.rakeR = 0.28f; s.wheel = 0.39f; s.sill = 0.42f; s.noseDrop = 0.12f; s.rails = true; break;
                case "coupe": s.L = 4.55f; s.W = 1.85f; s.belt = 0.82f; s.roof = 1.3f; s.hood = 1.3f; s.tail = 0.55f; s.rakeF = 0.8f; s.rakeR = 1.25f; s.doors = 2; s.noseDrop = 0.24f; s.tailDrop = 0.04f; s.oneTailBar = true; s.noGrille = true; s.sill = 0.26f; break;
                case "taycan": s.L = 4.96f; s.W = 1.97f; s.belt = 0.85f; s.roof = 1.38f; s.hood = 1.3f; s.tail = 0.7f; s.rakeF = 0.85f; s.rakeR = 1.0f; s.noseDrop = 0.24f; s.oneTailBar = true; s.noGrille = true; s.sill = 0.26f; break;
                case "van": s.L = 5.0f; s.W = 1.92f; s.belt = 1.1f; s.roof = 1.95f; s.hood = 0.75f; s.tail = 0.06f; s.rakeF = 0.45f; s.rakeR = 0.06f; s.wheel = 0.37f; s.sill = 0.38f; s.noseDrop = 0.22f; s.tailDrop = 0.02f; s.sliding = true; break;
                case "small": s.L = make == "smart fortwo" ? 2.7f : 3.7f; s.W = 1.68f; s.belt = 0.95f; s.roof = 1.5f; s.hood = 0.7f; s.tail = 0.15f; s.rakeF = 0.5f; s.rakeR = 0.18f; s.wheel = 0.3f; s.doors = make == "VW up!" ? 4 : 2; s.noseDrop = 0.14f; break;
                default: s.L = 4.28f; s.W = 1.79f; s.belt = 0.95f; s.roof = 1.47f; s.hood = 1.05f; s.tail = 0.2f; s.rakeF = 0.7f; s.rakeR = 0.38f; break;   // hatch
            }
            if (make.StartsWith("BMW")) s.kidney = true;
            if (make.StartsWith("Porsche") && kind != "suv") s.noGrille = true;
            return s;
        }

        static Material glassM, darkM, trimM, rimM, lampF, lampR, plateM, euM, chromeM;
        static void Init()
        {
            glassM = Mats.Metallic(new Color(0.09f, 0.12f, 0.15f), 0.95f, 0.25f);
            darkM = Mats.Colored(new Color(0.03f, 0.03f, 0.035f), 0.1f);
            trimM = Mats.Colored(new Color(0.06f, 0.06f, 0.07f), 0.45f);
            rimM = Mats.Metallic(new Color(0.7f, 0.71f, 0.72f), 0.8f, 0.9f);
            lampF = Mats.Metallic(new Color(0.88f, 0.9f, 0.93f), 0.95f, 0.6f);
            lampR = Mats.Metallic(new Color(0.62f, 0.04f, 0.05f), 0.9f, 0.1f);
            plateM = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.3f);
            euM = Mats.Colored(new Color(0.0f, 0.2f, 0.6f), 0.3f);
            chromeM = Mats.Metallic(new Color(0.8f, 0.81f, 0.83f), 0.9f, 0.9f);
        }

        /// <summary>A quad turned so its face points along `hint`.</summary>
        static void Out(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 hint)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0) mb.Quad(m, a, d, c, b, 1f);
            else mb.Quad(m, a, b, c, d, 1f);
        }
        static void OutTri(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 hint)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0) (b, c) = (c, b);
            mb.Triangle(m, a, b, c, Vector2.zero, Vector2.zero, Vector2.zero);
        }

        struct Station { public float z, w, top, bot; }

        /// <summary>Builds the car at the builders' current Transform. The shell and glass go into `solid` (they collide).</summary>
        public static void Build(MeshBuilder solid, MeshBuilder deco, Spec s, Material body)
        {
            Init();
            float hl = s.L / 2, hw = s.W / 2, belt = s.belt, sill = s.sill;
            float zf = hl - s.hood, zr = -hl + s.tail;
            float axle = Mathf.Min(1.45f, hl - 0.72f);
            float R = s.wheel + 0.06f;                  // wheel-arch radius

            // ---- the shell: cross-sections from the nose to the tail
            float nTop = belt - s.noseDrop, tTop = belt - s.tailDrop;
            var st = new List<Station>
            {
                new Station { z = hl, w = hw - 0.24f, top = nTop - 0.12f, bot = sill + 0.1f },
                new Station { z = hl - 0.1f, w = hw - 0.08f, top = nTop - 0.03f, bot = sill + 0.02f },
                new Station { z = hl - 0.32f, w = hw - 0.01f, top = nTop, bot = sill },
                new Station { z = zf, w = hw, top = belt, bot = sill },
                new Station { z = zr, w = hw, top = belt, bot = sill },
                new Station { z = -hl + 0.3f, w = hw - 0.01f, top = Mathf.Min(belt, tTop + 0.03f), bot = sill },
                new Station { z = -hl + 0.08f, w = hw - 0.07f, top = tTop - 0.04f, bot = sill + 0.02f },
                new Station { z = -hl, w = hw - 0.2f, top = tTop - 0.12f, bot = sill + 0.1f },
            };
            st.Sort((a, b) => b.z.CompareTo(a.z));
            for (int i = st.Count - 1; i > 0; i--)
                if (st[i - 1].z - st[i].z < 0.04f)
                {
                    // two stations at (nearly) the same place: keep the higher top (the glasshouse has to sit on it)
                    var keep = st[i - 1]; keep.top = Mathf.Max(keep.top, st[i].top); keep.w = Mathf.Max(keep.w, st[i].w); st[i - 1] = keep;
                    st.RemoveAt(i);
                }
            float cy = (sill + belt) * 0.5f;
            Vector3[] Section(Station t)
            {
                float ch = Mathf.Min(0.08f, t.w * 0.1f), sh = Mathf.Min(0.12f, (t.top - t.bot) * 0.3f);
                return new[]
                {
                    new Vector3(t.w - 0.05f, t.bot, t.z), new Vector3(t.w, t.bot + 0.1f, t.z), new Vector3(t.w, t.top - sh, t.z), new Vector3(t.w - ch, t.top, t.z),
                    new Vector3(-t.w + ch, t.top, t.z), new Vector3(-t.w, t.top - sh, t.z), new Vector3(-t.w, t.bot + 0.1f, t.z), new Vector3(-t.w + 0.05f, t.bot, t.z),
                };
            }
            Vector3 Hint(Vector3 c) => c - new Vector3(0, cy, Mathf.Clamp(c.z, -hl + 0.9f, hl - 0.9f));
            var secs = new List<Vector3[]>();
            foreach (var t in st) secs.Add(Section(t));
            for (int i = 0; i + 1 < secs.Count; i++)
                for (int j = 0; j < 8; j++)
                {
                    int k = (j + 1) % 8;
                    Vector3 a = secs[i][j], b = secs[i][k], c = secs[i + 1][k], d = secs[i + 1][j];
                    var mat = j == 7 ? darkM : body;   // the underside
                    Out(solid, mat, a, b, c, d, Hint((a + b + c + d) * 0.25f));
                }
            foreach (var (sec, dir) in new[] { (secs[0], 1f), (secs[secs.Count - 1], -1f) })
            {
                Vector3 mid = Vector3.zero; foreach (var p in sec) mid += p; mid /= sec.Length;
                for (int j = 0; j < 8; j++) OutTri(solid, body, mid, sec[j], sec[(j + 1) % 8], new Vector3(0, 0, dir));
            }

            // ---- glasshouse
            float zfT = zf - s.rakeF, zrT = zr + s.rakeR, inset = 0.13f, gx = hw - 0.05f;
            Vector3 fl = new Vector3(-gx, belt, zf), fr = new Vector3(gx, belt, zf);
            Vector3 rl = new Vector3(-gx, belt, zr), rr = new Vector3(gx, belt, zr);
            Vector3 tfl = new Vector3(-hw + inset, s.roof, zfT), tfr = new Vector3(hw - inset, s.roof, zfT);
            Vector3 trl = new Vector3(-hw + inset, s.roof, zrT), trr = new Vector3(hw - inset, s.roof, zrT);
            Vector3 gc = new Vector3(0, (belt + s.roof) * 0.5f, (zf + zr) * 0.5f);
            Out(solid, glassM, fl, tfl, tfr, fr, Vector3.forward + Vector3.up * 0.5f);     // windscreen
            Out(solid, glassM, rr, trr, trl, rl, Vector3.back + Vector3.up * 0.5f);        // rear screen
            Out(solid, glassM, rl, trl, tfl, fl, Vector3.left);
            Out(solid, glassM, fr, tfr, trr, rr, Vector3.right);
            // the roof, a little crowned
            Vector3 tml = new Vector3(0, s.roof + 0.035f, zfT), tmr = new Vector3(0, s.roof + 0.035f, zrT);
            Out(solid, body, tfl, trl, tmr, tml, Vector3.up);
            Out(solid, body, tml, tmr, trr, tfr, Vector3.up);

            // pillars: a strip on the glass along an edge, `w` wide towards `into`, lifted 6 mm off the glass
            void Strip(Material m, Vector3 a, Vector3 b, Vector3 into, float w, Vector3 normal)
            {
                Vector3 lift = normal.normalized * 0.006f, o = into.normalized * w;
                Out(deco, m, a + lift, b + lift, b + o + lift, a + o + lift, normal);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 bF = sx < 0 ? fl : fr, tF = sx < 0 ? tfl : tfr, bR = sx < 0 ? rl : rr, tR = sx < 0 ? trl : trr;
                Vector3 sideN = Vector3.Cross(tF - bF, bR - bF) * -sx; if (sideN.x * sx < 0) sideN = -sideN;
                Vector3 wsN = Vector3.Cross(tfr - fr, fl - fr); if (Vector3.Dot(wsN, Vector3.forward) < 0) wsN = -wsN;
                Vector3 rsN = Vector3.Cross(trr - rr, rl - rr); if (Vector3.Dot(rsN, Vector3.back) < 0) rsN = -rsN;
                // A pillar: on the side window and on the windscreen
                Strip(body, bF, tF, bR - bF, 0.07f, sideN);
                Strip(body, bF, tF, new Vector3(-sx, 0, 0), 0.07f, wsN);
                // C pillar: wide on a saloon or hatch, a thin D pillar on an estate, SUV or van
                float cw = s.tail > 0.4f ? 0.12f : (s.rails || s.sliding ? 0.08f : 0.22f);
                Strip(body, bR, tR, bF - bR, cw, sideN);
                Strip(body, bR, tR, new Vector3(-sx, 0, 0), 0.06f, rsN);
                // B pillar (and a C post on a four-door estate), gloss black; roof-edge drip rail
                if (s.doors >= 4 && !s.sliding)
                {
                    float t = 0.52f;
                    Vector3 b0 = Vector3.Lerp(bF, bR, t), b1 = Vector3.Lerp(tF, tR, t);
                    Strip(trimM, b0 + (bF - bR).normalized * 0.05f, b1 + (tF - tR).normalized * 0.05f, bR - bF, 0.1f, sideN);
                }
                Strip(trimM, tF, tR, new Vector3(0, -1, 0), 0.025f, sideN);
                // the belt trim under the side windows
                Strip(trimM, bF + Vector3.up * 0.02f, bR + Vector3.up * 0.02f, Vector3.down, 0.03f, sideN);
            }
            // roof rails on estates and SUVs
            if (s.rails)
                foreach (float sx in new[] { -1f, 1f })
                {
                    float x = sx * (hw - inset - 0.08f);
                    deco.Box(chromeM, new Vector3(x - 0.025f, s.roof + 0.04f, zrT + 0.08f), new Vector3(x + 0.025f, s.roof + 0.09f, zfT - 0.12f));
                }

            // ---- wheels in dark arches, side skirts, bumper lips
            float xa = hw + 0.004f;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float az in new[] { -axle, axle })
                {
                    var pts = new List<Vector3> { new Vector3(sx * xa, sill - 0.02f, az + R) };
                    for (int k = 0; k <= 10; k++)
                    {
                        float ang = Mathf.PI * k / 10f;
                        pts.Add(new Vector3(sx * xa, s.wheel + Mathf.Sin(ang) * R, az + Mathf.Cos(ang) * R));
                    }
                    pts.Add(new Vector3(sx * xa, sill - 0.02f, az - R));
                    Vector3 hub = new Vector3(sx * xa, sill - 0.02f, az);
                    for (int k = 0; k + 1 < pts.Count; k++) OutTri(deco, darkM, hub, pts[k], pts[k + 1], new Vector3(sx, 0, 0));
                    // a thin black flare round the arch
                    for (int k = 1; k + 2 < pts.Count; k++)
                    {
                        Vector3 p0 = pts[k], p1 = pts[k + 1];
                        Vector3 c0 = new Vector3(p0.x, s.wheel, az), q0 = p0 + (p0 - c0).normalized * 0.04f;
                        Vector3 q1 = p1 + (p1 - new Vector3(p1.x, s.wheel, az)).normalized * 0.04f;
                        Out(deco, trimM, p0 + Vector3.right * sx * 0.002f, p1 + Vector3.right * sx * 0.002f, q1 + Vector3.right * sx * 0.002f, q0 + Vector3.right * sx * 0.002f, new Vector3(sx, 0, 0));
                    }
                    deco.Wheel(Mats.Black, rimM, sx, sx * (hw - 0.22f), sx * (hw + 0.025f), s.wheel, az, s.wheel);
                }
            foreach (float sx in new[] { -1f, 1f })
            {
                float x0 = sx * (hw - 0.02f), x1 = sx * (hw + 0.012f);
                deco.Box(trimM, new Vector3(Mathf.Min(x0, x1), sill - 0.03f, -axle + R + 0.02f), new Vector3(Mathf.Max(x0, x1), sill + 0.07f, axle - R - 0.02f));
            }
            deco.Box(trimM, new Vector3(-hw + 0.3f, sill - 0.04f, hl - 0.34f), new Vector3(hw - 0.3f, sill + 0.11f, hl - 0.04f));
            deco.Box(trimM, new Vector3(-hw + 0.3f, sill - 0.04f, -hl + 0.04f), new Vector3(hw - 0.3f, sill + 0.11f, -hl + 0.34f));

            // ---- doors: shut lines and handles on both sides
            float dTop = belt - 0.02f, dBot = sill + 0.08f;
            float frontEdge = Mathf.Min(zf + 0.05f, axle - R - 0.03f), rearLimit = -axle + R + 0.03f;
            var lines = new List<float> { frontEdge };
            if (s.sliding) { lines.Add(frontEdge - 1.0f); lines.Add(frontEdge - 1.95f); }
            else if (s.doors >= 4) { float b = Mathf.Lerp(zf, zr, 0.52f); lines.Add(b); lines.Add(Mathf.Max(rearLimit, b - 0.95f)); }
            else lines.Add(Mathf.Max(rearLimit, frontEdge - 1.25f));
            for (int i = lines.Count - 1; i > 0; i--) if (lines[i] < rearLimit - 0.01f || lines[i - 1] - lines[i] < 0.4f) lines.RemoveAt(i);
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * (hw + 0.003f);
                foreach (float z in lines)
                    Out(deco, trimM, new Vector3(x, dBot, z - 0.008f), new Vector3(x, dTop, z - 0.008f), new Vector3(x, dTop, z + 0.008f), new Vector3(x, dBot, z + 0.008f), new Vector3(sx, 0, 0));
                for (int i = 0; i + 1 < lines.Count; i++)
                {
                    float hz = lines[i + 1] + 0.12f;
                    float hx0 = sx * (hw + 0.004f), hx1 = sx * (hw + 0.022f);
                    deco.Box(chromeM, new Vector3(Mathf.Min(hx0, hx1), belt - 0.13f, hz), new Vector3(Mathf.Max(hx0, hx1), belt - 0.1f, hz + 0.16f));
                }
                // mirror on a stalk at the base of the A pillar
                float mx0 = sx * (hw - 0.02f), mx1 = sx * (hw + 0.2f);
                deco.Box(body, new Vector3(Mathf.Min(mx0, mx1), belt + 0.06f, zf - 0.28f), new Vector3(Mathf.Max(mx0, mx1), belt + 0.19f, zf - 0.14f));
                deco.Box(trimM, new Vector3(Mathf.Min(mx0, mx1), belt + 0.06f, zf - 0.285f), new Vector3(Mathf.Max(mx0, mx1), belt + 0.19f, zf - 0.278f));
            }

            // ---- front: headlights at the top corners of the nose, grille, plate
            var n0 = st[0];
            float fz = n0.z + 0.004f;
            foreach (float sx in new[] { -1f, 1f })
            {
                float xo = sx * (n0.w - 0.03f), xi = sx * Mathf.Max(0.3f, n0.w - 0.42f);
                Vector3 a = new Vector3(xi, n0.top - 0.12f, fz), b = new Vector3(xo, n0.top - 0.07f, fz), c = new Vector3(xo, n0.top - 0.015f, fz), d = new Vector3(xi, n0.top - 0.04f, fz);
                Out(deco, lampF, a, b, c, d, Vector3.forward);
                // the lamp wraps over the corner onto the bonnet's leading edge
                var n1 = st[1];
                Vector3 e = new Vector3(sx * (n1.w - 0.04f), n1.top - 0.02f, n1.z), f = new Vector3(sx * Mathf.Max(0.32f, n1.w - 0.44f), n1.top - 0.03f, n1.z);
                Out(deco, lampF, d + Vector3.up * 0.002f, c + Vector3.up * 0.002f, e + Vector3.up * 0.004f, f + Vector3.up * 0.004f, Vector3.up + Vector3.forward);
            }
            if (!s.noGrille)
            {
                if (s.kidney)
                {
                    deco.Box(darkM, new Vector3(-0.3f, n0.top - 0.2f, fz - 0.01f), new Vector3(-0.04f, n0.top - 0.03f, fz + 0.012f));
                    deco.Box(darkM, new Vector3(0.04f, n0.top - 0.2f, fz - 0.01f), new Vector3(0.3f, n0.top - 0.03f, fz + 0.012f));
                    deco.Box(chromeM, new Vector3(-0.31f, n0.top - 0.21f, fz - 0.012f), new Vector3(0.31f, n0.top - 0.2f, fz + 0.014f));
                }
                else
                {
                    float gw = Mathf.Min(0.5f, n0.w - 0.45f);
                    deco.Box(darkM, new Vector3(-gw, n0.top - 0.2f, fz - 0.01f), new Vector3(gw, n0.top - 0.05f, fz + 0.012f));
                    deco.Box(chromeM, new Vector3(-gw, n0.top - 0.13f, fz + 0.012f), new Vector3(gw, n0.top - 0.12f, fz + 0.016f));
                }
            }
            // lower air intake in the bumper
            deco.Box(darkM, new Vector3(-n0.w + 0.25f, n0.bot + 0.02f, fz - 0.01f), new Vector3(n0.w - 0.25f, n0.bot + 0.12f, fz + 0.01f));

            // ---- rear: tail lights that wrap round the corners, plate
            var r0 = st[st.Count - 1];
            float bz = r0.z - 0.004f;
            if (s.oneTailBar)
                Out(deco, lampR, new Vector3(-r0.w + 0.03f, r0.top - 0.1f, bz), new Vector3(r0.w - 0.03f, r0.top - 0.1f, bz), new Vector3(r0.w - 0.03f, r0.top - 0.05f, bz), new Vector3(-r0.w + 0.03f, r0.top - 0.05f, bz), Vector3.back);
            foreach (float sx in new[] { -1f, 1f })
            {
                float xo = sx * (r0.w - 0.02f), xi = sx * Mathf.Max(0.25f, r0.w - 0.4f);
                Out(deco, lampR, new Vector3(xi, r0.top - 0.17f, bz), new Vector3(xo, r0.top - 0.17f, bz), new Vector3(xo, r0.top - 0.04f, bz), new Vector3(xi, r0.top - 0.04f, bz), Vector3.back);
                // round the corner onto the side
                var r1 = st[st.Count - 2];
                Vector3 a = new Vector3(xo, r0.top - 0.17f, bz), b = new Vector3(xo, r0.top - 0.04f, bz);
                Vector3 c = new Vector3(sx * (r1.w + 0.004f), r1.top - 0.07f, r1.z), d = new Vector3(sx * (r1.w + 0.004f), r1.top - 0.2f, r1.z);
                Out(deco, lampR, a, b, c, d, new Vector3(sx, 0, -1));
            }
            // plates: white with the blue EU strip, front in the bumper, rear between the lamps
            foreach (var (z, y, dir) in new[] { (n0.z + 0.012f, n0.bot + 0.15f, 1f), (r0.z - 0.012f, r0.bot + 0.2f, -1f) })
            {
                deco.Box(plateM, new Vector3(-0.26f, y, z - 0.008f), new Vector3(0.26f, y + 0.11f, z + 0.008f));
                deco.Box(euM, new Vector3(-0.26f, y, z - 0.01f), new Vector3(-0.22f, y + 0.11f, z + 0.01f));
            }
        }
    }
}
