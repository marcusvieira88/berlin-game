using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The Parkwegbrücke (OSM way 19804131): the old riveted iron footbridge that carries the Parkweg over the
    /// water right beside the Ringbahn bridge. Two iron arch ribs spring from stone abutments on the banks, with
    /// spandrel posts up to a gently arched deck (boats pass under it), lattice parapet girders with crossed flat
    /// bars and little rings where they cross, rivet heads, and lanterns. Painted the dull grey-green of Berlin's old
    /// railway iron. It stands behind the police cordon (Cordon.cs): you see it from the barrier.
    /// </summary>
    public static class IronBridge
    {
        public const long ParkwegId = 19804131;
        public static float DeckY { get; private set; }
        public static Vector3 EndA, EndB, StairFootA, StairFootB;
        public static Vector2 Dir;
        public static int Panels, Trestles, Steps;

        public static void Build(WorldBuilder w, Transform parent, RoadData r)
        {
            var pts = WorldBuilder.Poly(r.p);
            if (pts.Count < 2) return;
            Vector2 a = pts[0], b = pts[pts.Count - 1];
            float L = (b - a).magnitude;
            Vector2 u = (b - a) / L, n = new Vector2(-u.y, u.x);
            Dir = u;
            float ga = w.GroundAt(a.x, a.y), gb = w.GroundAt(b.x, b.y);
            float land = w.Data.terrain.landY;
            float endA = Mathf.Max(ga, land - 0.3f) + 0.25f, endB = Mathf.Max(gb, land - 0.3f) + 0.25f;
            const float rise = 2.4f;                          // the deck arches up so boats pass under the middle
            float Yd(float z) => Mathf.Lerp(endA, endB, z / L) + rise * Mathf.Sin(Mathf.PI * Mathf.Clamp01(z / L));
            DeckY = Yd(L * 0.5f);
            const float half = 1.6f;
            var iron = Mats.Metallic(new Color(0.29f, 0.35f, 0.31f), 0.35f, 0.45f);
            var ironDark = Mats.Metallic(new Color(0.2f, 0.24f, 0.22f), 0.3f, 0.45f);
            var deck = Mats.Asphalt;
            var stone = Mats.Colored(new Color(0.55f, 0.52f, 0.48f), 0.08f);
            var solid = new MeshBuilder();
            var deco = new MeshBuilder();
            var go = new GameObject("Parkwegbrücke");
            go.transform.SetParent(parent, false);
            float yaw = Mathf.Atan2(u.x, u.y) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0, yaw, 0);
            var origin = new Vector3(a.x, 0, a.y);
            Matrix4x4 F = Matrix4x4.TRS(origin, rot, Vector3.one);
            void Bx(MeshBuilder mb, Material m, float x0, float y0, float z0, float x1, float y1, float z1)
            {
                mb.Transform = F;
                mb.Box(m, new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1)), new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1)));
                mb.Transform = Matrix4x4.identity;
            }
            // a bar from p to q in the bridge's (z, y) plane at offset x: wid tall (in its own plane), t thick across x
            void Bar(MeshBuilder mb, Material m, float x, Vector2 p, Vector2 q, float wid, float t, float xw = 0f)
            {
                Vector2 d = q - p; float len = d.magnitude;
                if (len < 1e-3f) return;
                float ang = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                mb.Transform = F * Matrix4x4.TRS(new Vector3(x, p.y, p.x), Quaternion.Euler(-(90f - ang), 0, 0), Vector3.one);
                float hx = xw > 0 ? xw / 2 : t / 2;
                mb.Box(m, new Vector3(-hx, -wid / 2, 0), new Vector3(hx, wid / 2, len));
                mb.Transform = Matrix4x4.identity;
            }

            int panelsN = Mathf.Max(8, Mathf.RoundToInt(L / 2.5f));
            float pl = L / panelsN;
            // the deck: sloped plates per panel, walkable (solid), with an iron edge beam under each side
            for (int i = 0; i < panelsN; i++)
            {
                float z0 = i * pl, z1 = (i + 1) * pl;
                var p0 = new Vector2(z0, Yd(z0)); var p1 = new Vector2(z1, Yd(z1));
                Bar(solid, deck, 0f, p0 + new Vector2(0, -0.06f), p1 + new Vector2(0, -0.06f), 0.12f, 0f, half * 2f);
                Bar(deco, ironDark, 0f, p0 + new Vector2(0, -0.3f), p1 + new Vector2(0, -0.3f), 0.36f, 0f, half * 2f + 0.1f);
                Bx(deco, iron, -half - 0.2f, Yd(z0) - 0.62f, z0 - 0.1f, half + 0.2f, Yd(z0) - 0.4f, z0 + 0.1f);      // cross girder
            }

            // lattice parapet girders along both sides, following the arch of the deck
            const float gh = 1.25f;
            Panels = 0;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (half + 0.08f);
                for (int i = 0; i <= panelsN; i++)
                {
                    float z = i * pl, y = Yd(z);
                    Bx(solid, iron, x - 0.07f, y - 0.5f, z - 0.06f, x + 0.07f, y + gh, z + 0.06f);                     // post
                    Bx(deco, ironDark, x - 0.11f, y + gh - 0.02f, z - 0.09f, x + 0.11f, y + gh + 0.04f, z + 0.09f);  // post cap
                    foreach (float yy in new[] { y - 0.3f, y + gh - 0.15f })
                        Bx(deco, ironDark, x - 0.11f, yy - 0.03f, z - 0.03f, x + 0.11f, yy + 0.03f, z + 0.03f);     // rivet heads
                    if (i == panelsN) break;
                    float z1 = z + pl, y1 = Yd(z1);
                    Bar(solid, iron, x, new Vector2(z, y + gh - 0.06f), new Vector2(z1, y1 + gh - 0.06f), 0.12f, 0.16f);   // handrail / top chord
                    Bar(deco, iron, x, new Vector2(z, y - 0.45f), new Vector2(z1, y1 - 0.45f), 0.3f, 0.12f);                // bottom chord
                    Bar(deco, iron, x, new Vector2(z + 0.06f, y + 0.05f), new Vector2(z1 - 0.06f, y1 + gh - 0.2f), 0.09f, 0.04f);
                    Bar(deco, iron, x, new Vector2(z + 0.06f, y + gh - 0.2f), new Vector2(z1 - 0.06f, y1 + 0.05f), 0.09f, 0.04f);
                    // a small iron ring where the bars cross, Berlin style
                    float zm = (z + z1) / 2, ym = (y + y1) / 2 + gh * 0.45f - 0.1f;
                    Bx(deco, ironDark, x - 0.05f, ym - 0.1f, zm - 0.1f, x + 0.05f, ym + 0.1f, zm + 0.1f);
                    Panels++;
                }
            }

            // two riveted iron arch ribs under the deck, springing from stone abutments at the banks, with
            // spandrel posts up to the deck
            float zs0 = 3.5f, zs1 = L - 3.5f;
            float spring = land - 1.3f;
            float crown = DeckY - 0.75f;
            float Ya(float z) => spring + (crown - spring) * Mathf.Sin(Mathf.PI * Mathf.Clamp01((z - zs0) / (zs1 - zs0)));
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (half - 0.25f);
                int segs = 28;
                for (int k = 0; k < segs; k++)
                {
                    float z0 = Mathf.Lerp(zs0, zs1, k / (float)segs), z1 = Mathf.Lerp(zs0, zs1, (k + 1) / (float)segs);
                    Bar(solid, iron, x, new Vector2(z0, Ya(z0)), new Vector2(z1, Ya(z1)), 0.55f, 0.32f);
                    Bar(deco, ironDark, x, new Vector2(z0, Ya(z0) - 0.3f), new Vector2(z1, Ya(z1) - 0.3f), 0.06f, 0.42f);   // flange
                }
                for (int i = 1; i < panelsN; i++)
                {
                    float z = i * pl;
                    if (z < zs0 + 0.5f || z > zs1 - 0.5f) continue;
                    float top = Yd(z) - 0.6f, bot = Ya(z) + 0.25f;
                    if (top - bot < 0.2f) continue;
                    Bx(deco, iron, x - 0.07f, bot, z - 0.07f, x + 0.07f, top, z + 0.07f);
                }
            }
            // cross bracing between the ribs
            for (int k = 1; k < 12; k++)
            {
                float z = Mathf.Lerp(zs0, zs1, k / 12f), y = Ya(z);
                Bx(deco, ironDark, -half + 0.25f, y - 0.08f, z - 0.06f, half - 0.25f, y + 0.08f, z + 0.06f);
            }
            // stone abutments at both banks: the arch springs from them and the deck rests on them
            foreach (var (z0, z1) in new[] { (-0.6f, zs0 + 0.6f), (zs1 - 0.6f, L + 0.6f) })
            {
                float top = Mathf.Min(Yd(z0), Yd(z1)) - 0.65f;
                Bx(solid, stone, -half - 0.5f, spring - 2.5f, z0, half + 0.5f, top, z1);
                Bx(deco, Mats.Colored(new Color(0.62f, 0.6f, 0.56f), 0.1f), -half - 0.6f, top - 0.25f, z0 - 0.1f, half + 0.6f, top, z1 + 0.1f);   // granite cap
            }
            Trestles = 2;
            Steps = 0;
            StairFootA = new Vector3(a.x, endA, a.y); StairFootB = new Vector3(b.x, endB, b.y);
            EndA = StairFootA; EndB = StairFootB;
            float D = DeckY;

            // lanterns on the parapet posts
            var glow = Mats.LampOn;
            for (int i = 2; i < panelsN; i += Mathf.Max(3, panelsN / 4))
            {
                float z = i * pl, x = half + 0.08f, y = Yd(z) + gh;
                Bx(deco, ironDark, x - 0.05f, y, z - 0.05f, x + 0.05f, y + 1.5f, z + 0.05f);
                Bx(deco, ironDark, x - 0.17f, y + 1.5f, z - 0.17f, x + 0.17f, y + 1.56f, z + 0.17f);
                Bx(deco, glow, x - 0.12f, y + 1.56f, z - 0.12f, x + 0.12f, y + 1.88f, z + 0.12f);
                Bx(deco, ironDark, x - 0.15f, y + 1.88f, z - 0.15f, x + 0.15f, y + 1.95f, z + 0.15f);
            }
            solid.Build("Parkwegbrücke (iron)", go.transform, true);
            deco.Build("Parkwegbrücke (lattice)", go.transform, false);
            // name plate on the girder, readable from the path below
            foreach (float side in new[] { -1f, 1f })
            {
                var t = new GameObject("Parkwegbrücke plate").AddComponent<TextMesh>();
                t.transform.SetParent(go.transform, false);
                t.transform.position = origin + rot * new Vector3(side * (half + 0.22f), D - 0.75f, L * 0.5f);
                t.transform.rotation = rot * Quaternion.Euler(0, side < 0 ? 90f : -90f, 0);     // read from outside
                t.text = "PARKWEGBRÜCKE"; t.fontSize = 64; t.characterSize = 0.05f; t.anchor = TextAnchor.MiddleCenter;
                t.color = new Color(0.85f, 0.85f, 0.8f); t.fontStyle = FontStyle.Bold;
            }
            Debug.Log($"[bridge] Parkwegbrücke: {L:0.0} m, ends {endA:0.00}/{endB:0.00}, crown {D:0.00}, arch {spring:0.0}..{crown:0.0}, {Panels} lattice panels");
        }
    }
}
