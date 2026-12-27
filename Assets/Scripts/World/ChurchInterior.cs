using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The inside of the Dorfkirche Stralau (a late-Gothic fieldstone hall church with a west tower). You go in by the
    /// west door of the tower; the tower base leads through an arch into a single nave: plastered walls, pointed
    /// windows with glowing stained glass, a flat wooden beamed ceiling, two blocks of pews with a centre aisle,
    /// the stone font by the entrance, the pulpit, the lectern with the parish register, memorial plaques, the hymn
    /// board, an organ on a west gallery (with its own stair) and a raised chancel in the apse with the altar, cross
    /// and candles. South of the chancel is the sacristy with the old fishermen's chest. A wooden stair climbs the
    /// tower walls to the belfry and the great bell.
    ///
    /// Everything is laid out in the church's own frame: a = metres east along the nave from the footprint's centre,
    /// n = metres north across it. The figures fit the OSM outline of the church (32702267); the tower is the
    /// square that Facades.Church draws at the west end. Outside, a narrow iron gate in the churchyard fence (the
    /// Fischerpforte) opens towards the Spree, where Gameplay/ChurchCast.cs moors the church's old punt.
    /// </summary>
    public class ChurchInterior : BuildKit
    {
        // ------------------------------------------------------------------ frame (set by Facades.Church)
        static bool planned;
        static Vector2 O, E, N;
        static List<Vector2> footprint;
        static float clipA, towerA, towerHalf;
        public static float G, F, C, FB, TC;          // ground, nave floor, ceiling, belfry floor, tower ceiling
        public static bool Built => instance != null;
        static ChurchInterior instance;

        // inside the tower: half the clear width, the stair band
        const float IH = 2.3f, Band = 0.95f;
        // the nave and its neighbours (church frame)
        const float NaveA0 = -7.2f, NaveA1 = 8.3f, NaveN0 = -1.6f, NaveN1 = 4.8f;
        const float ChA1 = 11.6f, ChN0 = -0.7f, ChN1 = 3.9f;
        const float SacA0 = 4.6f, SacA1 = 8.1f, SacN0 = -5.8f, SacN1 = -2.3f;
        const float GalA = -4.6f, GalUp = 2.25f;
        static readonly Vector2 ArchN = new Vector2(-0.4f, 1.2f), DoorN = new Vector2(-0.8f, 0.8f);

        /// <summary>Called by Facades.Church before it draws the walls: the frame of the church.</summary>
        public static void Plan(List<Vector2> poly, Vector2 boxCentre, Vector2 west, float halfLength, float towerSize, float ground)
        {
            O = boxCentre; E = -west; N = new Vector2(-E.y, E.x);
            footprint = new List<Vector2>(poly);
            clipA = -(halfLength - towerSize + 0.05f);
            towerA = -(halfLength - towerSize / 2f);
            towerHalf = towerSize / 2f;
            G = ground; F = G + 0.48f; C = G + 4.76f; FB = F + 9.59f; TC = G + 15.3f;
            planned = true;
            gatePoly = null; HasGate = false;
            instance = null;
        }

        public static Vector2 P2(float a, float n) => O + E * a + N * n;
        public static Vector3 World(float a, float y, float n) { var p = P2(a, n); return new Vector3(p.x, y, p.y); }
        public static Vector2 Local(Vector3 w) { var d = new Vector2(w.x, w.z) - O; return new Vector2(Vector2.Dot(d, E), Vector2.Dot(d, N)); }
        /// <summary>World yaw of someone looking along the church-frame direction (da, dn).</summary>
        public static float YawOf(float da, float dn) { var d = E * da + N * dn; return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }

        public static bool InNave(Vector3 p)
        {
            if (!planned) return false;
            var l = Local(p);
            return l.x > NaveA0 && l.x < ChA1 && l.y > NaveN0 && l.y < NaveN1 && p.y > F - 0.6f && p.y < C;
        }

        public static bool InChurch(Vector3 p)
        {
            if (!planned) return false;
            var l = Local(p);
            bool tower = Mathf.Abs(l.x - towerA) < towerHalf && Mathf.Abs(l.y) < towerHalf;
            return (tower || Triangulator.PointInPolygon(new Vector2(p.x, p.z), footprint)) && p.y > G - 1f && p.y < TC + 1f;
        }

        // ------------------------------------------------------------------ hooks for the exterior (Facades)
        /// <summary>The arch from the tower into the nave, cut into the nave's west wall (like a shop door in Facades.Walls).</summary>
        public static bool Opening(Vector2 a, Vector2 b, out float o0, out float o1, out float openTop)
        {
            o0 = o1 = openTop = 0f;
            if (!planned) return false;
            Vector2 la = Local(new Vector3(a.x, 0, a.y)), lb = Local(new Vector3(b.x, 0, b.y));
            if (Mathf.Abs(la.x - clipA) > 0.08f || Mathf.Abs(lb.x - clipA) > 0.08f || Mathf.Abs(lb.y - la.y) < 0.5f) return false;
            float t0 = (ArchN.x - la.y) / (lb.y - la.y), t1 = (ArchN.y - la.y) / (lb.y - la.y);
            o0 = Mathf.Clamp01(Mathf.Min(t0, t1)); o1 = Mathf.Clamp01(Mathf.Max(t0, t1));
            openTop = F + 2.35f;
            return o1 > o0;
        }

        /// <summary>The rendered tower walls (as Facades.TowerBox), with the west door and the arch to the nave left open.</summary>
        public static void TowerShell(MeshBuilder mb, Vector2 c, Vector2 west, float h, float y0, float y1, Material m)
        {
            foreach (var w in new[] { west, -west, new Vector2(-west.y, west.x), new Vector2(west.y, -west.x) })
            {
                Vector2 t = new Vector2(-w.y, w.x);
                Vector2 fc = c + w * h;
                bool isWest = Vector2.Dot(w, west) > 0.9f, isEast = Vector2.Dot(w, west) < -0.9f;
                if (!planned || (!isWest && !isEast)) { FaceQuad(mb, m, fc - t * h, fc + t * h, y0, y1); continue; }
                // hole in the face, as distances along t from the face centre (t is -N on the west face, +N on the east)
                Vector2 nr = isWest ? DoorN : ArchN;
                float s = Vector2.Dot(t, N);
                float h0 = Mathf.Min(nr.x * s, nr.y * s), h1 = Mathf.Max(nr.x * s, nr.y * s);
                float top = isWest ? F + 2.4f : F + 2.35f;
                FaceQuad(mb, m, fc - t * h, fc + t * h0, y0, y1);
                FaceQuad(mb, m, fc + t * h1, fc + t * h, y0, y1);
                FaceQuad(mb, m, fc + t * h0, fc + t * h1, top, y1);
            }
            var sq = new List<Vector2> { c - west * h - new Vector2(-west.y, west.x) * h, c + west * h - new Vector2(-west.y, west.x) * h, c + west * h + new Vector2(-west.y, west.x) * h, c - west * h + new Vector2(-west.y, west.x) * h };
            if (Triangulator.SignedArea(sq) < 0) sq.Reverse();
            mb.Polygon(m, sq, y1, true);
        }

        /// <summary>A vertical quad from A to B facing the left-hand side of A→B turned outward (as in Facades.Walls).</summary>
        static void FaceQuad(MeshBuilder mb, Material m, Vector2 a, Vector2 b, float y0, float y1)
        {
            if ((b - a).sqrMagnitude < 1e-4f || y1 - y0 < 0.01f) return;
            mb.Quad(m, new Vector3(a.x, y0, a.y), new Vector3(a.x, y1, a.y), new Vector3(b.x, y1, b.y), new Vector3(b.x, y0, b.y), 0.5f);
        }

        // ------------------------------------------------------------------ hooks for the churchyard (Places.Cemetery)
        static List<Vector2> gatePoly;
        static int gateEdge = -1;
        static float gateT;
        public static bool HasGate;
        public static Vector2 GateCentre, GateAlong, GateOut;
        const float GateHalf = 0.75f;

        /// <summary>The Fischerpforte: a gap in the churchyard fence on the edge nearest the church that faces deep water.</summary>
        public static bool WaterGate(List<Vector2> poly, int i, out float g0, out float g1)
        {
            g0 = g1 = 0f;
            if (!planned || poly == null) return false;
            if (!ReferenceEquals(poly, gatePoly)) PlanGate(poly);
            if (!HasGate || !ReferenceEquals(poly, gatePoly) || i != gateEdge) return false;
            g0 = gateT - GateHalf; g1 = gateT + GateHalf;
            return true;
        }

        static void PlanGate(List<Vector2> poly)
        {
            if (!Triangulator.PointInPolygon(O, poly)) return;           // a different cemetery
            gatePoly = poly; HasGate = false;
            var w = WorldBuilder.Current;
            if (w == null) return;
            float best = float.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                float len = (b - a).magnitude;
                if (len < 6f) continue;
                Vector2 d = (b - a) / len, n = new Vector2(d.y, -d.x);
                if (Triangulator.PointInPolygon((a + b) * 0.5f + n * 0.8f, poly)) n = -n;
                for (float t = 2.5f; t <= len - 2.5f; t += 1f)
                {
                    Vector2 cp = a + d * t;
                    float dist = (cp - O).magnitude;
                    if (dist >= best) continue;
                    if (w.GroundAt(cp.x - n.x * 4f, cp.y - n.y * 4f) < 1.2f) continue;                // dry churchyard just behind the gate
                    if (w.GroundAt(cp.x + n.x * 8f, cp.y + n.y * 8f) > -1.4f || w.GroundAt(cp.x + n.x * 12f, cp.y + n.y * 12f) > -1.4f) continue;
                    best = dist; gateEdge = i; gateT = t; GateCentre = cp; GateAlong = d; GateOut = n; HasGate = true;
                }
            }
            // the fence runs along the waterline: the jetty starts this far inside, where the churchyard is as high as its deck
            GateLand = 4f;
            if (HasGate)
                for (float s = 0f; s <= 8f; s += 0.25f)
                    if (w.GroundAt(GateCentre.x - GateOut.x * s, GateCentre.y - GateOut.y * s) >= Deck - 0.05f) { GateLand = s; break; }
        }

        /// <summary>The deck of the Kirchsteg (and the sill of the Fischerpforte), as high as the other jetties.</summary>
        public static float Deck => G - 0.3f;
        /// <summary>How far inside the fence the jetty begins.</summary>
        public static float GateLand = 4f;

        /// <summary>Keep the graves off the path from the church door to the Fischerpforte.</summary>
        public static bool NearGate(Vector2 c)
        {
            if (!HasGate) return false;
            if ((c - GateCentre).magnitude < 2.8f) return true;
            Vector2 j = GateCentre - GateOut * (GateLand + 1f), jd = GateCentre - j;
            float jt = Mathf.Clamp01(Vector2.Dot(c - j, jd) / Mathf.Max(jd.sqrMagnitude, 1e-4f));
            if ((j + jd * jt - c).magnitude < 1.6f) return true;
            Vector2 a = PathStart, b = GateCentre - GateOut * GateLand, d = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(c - a, d) / Mathf.Max(d.sqrMagnitude, 1e-4f));
            return (a + d * t - c).magnitude < 1.4f;
        }

        static Vector2 PathStart => P2(towerA - towerHalf - 1.6f, 0f);

        // ------------------------------------------------------------------ built objects, for Gameplay/ChurchCast.cs
        public static Door EntranceDoor, SacristyDoor, GateDoor;
        public static readonly Dictionary<string, GameObject> Props = new Dictionary<string, GameObject>();
        public static Transform BellPivot, ChestLid, OarsOnBeam;
        public static Vector3 OarsFloor;

        /// <summary>Builds the interior (from Places, once the church and its churchyard fence are drawn).</summary>
        public static void Build(Transform parent, WorldBuilder world)
        {
            if (!planned || instance != null) return;
            Props.Clear();
            instance = new ChurchInterior();
            instance.Make(parent, world);
        }

        WorldBuilder world;
        MeshBuilder stairCols;

        // materials
        static Material plaster, floorStone, darkWood, brass, stoneGrey, candle, towerBrick;

        void Make(Transform parent, WorldBuilder w)
        {
            world = w;
            root = new GameObject("Dorfkirche (inside)").transform;
            root.SetParent(parent, false);
            root.position = new Vector3(O.x, 0, O.y);
            root.rotation = Quaternion.Euler(0, Mathf.Atan2(-E.y, E.x) * Mathf.Rad2Deg, 0);   // local x = east along the nave, z = north
            plaster = Mats.PlasterInner;
            floorStone = Mats.Sidewalk;
            darkWood = Mats.Colored(new Color(0.27f, 0.16f, 0.09f), 0.25f);
            brass = Mats.Metallic(new Color(0.8f, 0.62f, 0.3f), 0.7f, 0.9f);
            stoneGrey = Mats.Colored(new Color(0.63f, 0.61f, 0.57f), 0.1f);
            candle = Mats.Colored(new Color(0.96f, 0.94f, 0.86f), 0.2f);
            towerBrick = Mats.BrickTinted(new Color(0.88f, 0.83f, 0.77f));
            stairCols = new MeshBuilder();

            TowerInside();
            Nave();
            Gallery();
            Chancel();
            Sacristy();
            Entrance();
            Lights();
            Fischerpforte();

            Finish();
            // the stairs walk on smooth invisible ramps; the steps you see are drawn in the details
            var cols = stairCols.Build("Stair ramps", root, true);
            var mr = cols.GetComponent<MeshRenderer>();
            if (mr) mr.enabled = false;
        }

        // ------------------------------------------------------------------ helpers (church frame)
        void Slab(MeshBuilder mb, Material m, float a0, float a1, float n0, float n1, float y0, float y1)
            => mb.Box(m, new Vector3(Mathf.Min(a0, a1), y0, Mathf.Min(n0, n1)), new Vector3(Mathf.Max(a0, a1), y1, Mathf.Max(n0, n1)));

        static Vector3 L(float a, float y, float n) => new Vector3(a, y, n);

        /// <summary>A rectangle in the church frame as a counter-clockwise outline (for MeshBuilder.Polygon).</summary>
        static List<Vector2> RectPoly(float a0, float a1, float n0, float n1)
        {
            var l = new List<Vector2> { new Vector2(a0, n0), new Vector2(a1, n0), new Vector2(a1, n1), new Vector2(a0, n1) };
            if (Triangulator.SignedArea(l) < 0) l.Reverse();
            return l;
        }

        /// <summary>A flat panel at 'centre' (church frame) facing 'facing', with an optional pointed top (apex above y1).</summary>
        static void Panel(MeshBuilder mb, Material m, Vector2 centre, Vector2 facing, float w, float y0, float y1, float apex = 0f)
        {
            Vector2 t = new Vector2(-facing.y, facing.x);
            Vector2 a = centre - t * (w / 2), b = centre + t * (w / 2);
            float vTop = apex > y1 ? (y1 - y0) / (apex - y0) : 1f;
            mb.Quad(m, L(a.x, y0, a.y), L(a.x, y1, a.y), L(b.x, y1, b.y), L(b.x, y0, b.y), new Vector2(0, 0), new Vector2(0, vTop), new Vector2(1, vTop), new Vector2(1, 0));
            if (apex > y1)
                mb.Triangle(m, L(a.x, y1, a.y), L(centre.x, apex, centre.y), L(b.x, y1, b.y), new Vector2(0, vTop), new Vector2(0.5f, 1f), new Vector2(1, vTop));
        }

        GameObject PropBox(string name, Vector3 min, Vector3 max, Material m)
        {
            var go = Prop(name, min, max, m, null, null);
            Props[name] = go.GetComponentInChildren<MeshCollider>().gameObject;
            return go;
        }

        void Label(string text, float a, float y, float n, float yawLocal, float size, Color c)
        {
            Boat.AddLabel(root, text, new Vector3(a, y, n), Quaternion.Euler(0, yawLocal, 0), size, c);
        }

        /// <summary>A stair flight from p0 (at y0) to p1 (at y1) along one axis: invisible ramp, wooden steps, a balustrade on one side.</summary>
        void Flight(Vector2 p0, Vector2 p1, float y0, float y1, float width, int railSide)
        {
            stairCols.Ramp(Mats.Wood, L(p0.x, y0, p0.y), L(p1.x, y1, p1.y), width, 0.25f);
            Vector2 d = (p1 - p0).normalized, side = new Vector2(-d.y, d.x);
            float len = (p1 - p0).magnitude;
            int steps = Mathf.Max(2, Mathf.CeilToInt((y1 - y0) / 0.21f));
            float run = len / steps, rise = (y1 - y0) / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector2 c = p0 + d * (run * (i + 0.5f));
                Vector2 c0 = c - d * (run * 0.5f + 0.02f) - side * (width / 2), c1 = c + d * (run * 0.5f) + side * (width / 2);
                float top = y0 + rise * (i + 1);
                Slab(deco, Mats.Wood, c0.x, c1.x, c0.y, c1.y, top - 0.05f, top);
                Slab(deco, darkWood, c0.x, c1.x, c0.y, c1.y, top - rise, top - 0.05f);       // riser
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 o = side * (s * (width / 2 + 0.03f));
                deco.Ramp(darkWood, L(p0.x + o.x, y0 + 0.05f, p0.y + o.y), L(p1.x + o.x, y1 + 0.05f, p1.y + o.y), 0.06f, 0.32f);
            }
            if (railSide != 0)
            {
                Vector2 o = side * (railSide * (width / 2 + 0.06f));
                inner.Ramp(darkWood, L(p0.x + o.x, y0 + 1.0f, p0.y + o.y), L(p1.x + o.x, y1 + 1.0f, p1.y + o.y), 0.05f, 0.95f);
                deco.Ramp(Mats.Wood, L(p0.x + o.x, y0 + 1.06f, p0.y + o.y), L(p1.x + o.x, y1 + 1.06f, p1.y + o.y), 0.09f, 0.06f);
            }
        }

        void Rail(Vector2 a, Vector2 b, float y)
        {
            inner.Wall(darkWood, a, b, y, y + 1.0f, 0.05f);
            deco.Wall(Mats.Wood, a, b, y + 1.0f, y + 1.06f, 0.09f);
        }

        // ------------------------------------------------------------------ the tower: base, stair, belfry
        void TowerInside()
        {
            float a0 = towerA - IH, a1 = towerA + IH, outerW = towerA - towerHalf + 0.08f, outerE = towerA + towerHalf - 0.05f;
            float edge = towerHalf - 0.08f;
            // walls (whitewashed brick) with the west door and the arch to the nave
            inner.Box(towerBrick, L(outerW, F - 0.3f, IH), L(outerE, TC, edge));
            inner.Box(towerBrick, L(outerW, F - 0.3f, -edge), L(outerE, TC, -IH));
            WallWithOpenings(inner, towerBrick, new Vector2((outerW + a0) / 2, -IH), new Vector2((outerW + a0) / 2, IH), F - 0.3f, TC, a0 - outerW,
                new List<Vector4> { Opening(IH + DoorN.x + (DoorN.y - DoorN.x) / 2, DoorN.y - DoorN.x, F - 0.3f, F + 2.4f) });
            WallWithOpenings(inner, towerBrick, new Vector2((a1 + outerE) / 2, -IH), new Vector2((a1 + outerE) / 2, IH), F - 0.3f, TC, outerE - a1,
                new List<Vector4> { Opening(IH + ArchN.x + (ArchN.y - ArchN.x) / 2, ArchN.y - ArchN.x, F - 0.3f, F + 2.35f) });
            // floor, ceiling
            Slab(inner, floorStone, outerW - 0.05f, outerE, -IH, IH, F - 0.3f, F);
            Slab(inner, floorStone, outerW - 0.05f, a0, DoorN.x, DoorN.y, F - 0.3f, F);
            deco.Polygon(darkWood, RectPoly(a0, a1, -IH, IH), TC - 0.01f, false);

            // the stair round the walls: five flights, four corner landings
            float w = Band, hb = Band / 2;
            float y1 = F + 2.03f, y2 = y1 + 1.89f, y3 = y2 + 1.89f, y4 = y3 + 1.89f;
            Flight(new Vector2(a1 - 0.75f, IH - hb), new Vector2(a0 + w, IH - hb), F, y1, w, 1);
            Landing(a0, a0 + w, IH - w, IH, y1);
            Flight(new Vector2(a0 + hb, IH - w), new Vector2(a0 + hb, -IH + w), y1, y2, w, 1);
            Landing(a0, a0 + w, -IH, -IH + w, y2);
            Flight(new Vector2(a0 + w, -IH + hb), new Vector2(a1 - w, -IH + hb), y2, y3, w, 1);
            Landing(a1 - w, a1, -IH, -IH + w, y3);
            Flight(new Vector2(a1 - hb, -IH + w), new Vector2(a1 - hb, IH - w), y3, y4, w, 1);
            Landing(a1 - w, a1, IH - w, IH, y4);
            Flight(new Vector2(a1 - w, IH - hb), new Vector2(a0 + w, IH - hb), y4, FB, w, 1);

            // the belfry floor, open where the stair comes up
            var holes = new[] { Rect.MinMaxRect(a0 + w, IH - w, a1, IH), Rect.MinMaxRect(a1 - w, ArchN.x, a1, IH) };
            foreach (var r in Subtract(Rect.MinMaxRect(a0, -IH, a1, IH), holes))
                Slab(inner, Mats.PierWood, r.xMin, r.xMax, r.yMin, r.yMax, FB - 0.2f, FB);
            Rail(new Vector2(a0 + w + 0.3f, IH - w - 0.03f), new Vector2(a1 - w, IH - w - 0.03f), FB);
            Rail(new Vector2(a1 - w - 0.03f, ArchN.x), new Vector2(a1 - w - 0.03f, IH - w), FB);
            Rail(new Vector2(a1 - w, ArchN.x - 0.03f), new Vector2(a1, ArchN.x - 0.03f), FB);

            // the oak bell frame, the great bell, and the oars laid up on the top beam
            float ba = towerA - 0.3f, bn = -0.9f;
            var oak = Mats.Colored(new Color(0.36f, 0.25f, 0.15f), 0.15f);
            foreach (float pa in new[] { a0 + 0.35f, a1 - w - 0.25f })
            {
                Slab(inner, oak, pa - 0.12f, pa + 0.12f, bn - 0.42f, bn - 0.18f, FB, FB + 3.5f);
                Slab(inner, oak, pa - 0.12f, pa + 0.12f, bn + 0.18f, bn + 0.42f, FB, FB + 3.5f);
                deco.Ramp(oak, L(pa, FB, bn - 1.1f), L(pa, FB + 2.2f, bn - 0.3f), 0.16f, 0.16f);      // braces
                deco.Ramp(oak, L(pa, FB, bn + 1.1f), L(pa, FB + 2.2f, bn + 0.3f), 0.16f, 0.16f);
            }
            Slab(inner, oak, a0 + 0.2f, a1 - w - 0.1f, bn - 0.42f, bn + 0.42f, FB + 3.5f, FB + 3.72f);   // top beam
            Slab(deco, oak, a0 + 0.35f, a1 - w - 0.25f, bn - 0.08f, bn + 0.08f, FB + 2.7f, FB + 2.86f);  // axle beam

            var pivot = new GameObject("Great bell");
            pivot.transform.SetParent(root, false);
            pivot.transform.localPosition = L(ba, FB + 2.78f, bn);
            var bell = new MeshBuilder();
            var bronze = Mats.Metallic(new Color(0.55f, 0.42f, 0.24f), 0.65f, 0.85f);
            Lathe(bell, bronze, new[] { new Vector2(0.58f, -1.32f), new Vector2(0.55f, -1.22f), new Vector2(0.46f, -1.0f), new Vector2(0.39f, -0.72f), new Vector2(0.35f, -0.45f), new Vector2(0.31f, -0.28f), new Vector2(0.2f, -0.2f), new Vector2(0.0f, -0.18f) }, 16);
            bell.Box(oak, new Vector3(-0.55f, -0.18f, -0.14f), new Vector3(0.55f, 0.05f, 0.14f));          // the yoke
            bell.Box(Mats.Black, new Vector3(-0.04f, -1.25f, -0.04f), new Vector3(0.04f, -0.25f, 0.04f));  // the clapper
            bell.Box(Mats.Black, new Vector3(-0.09f, -1.38f, -0.09f), new Vector3(0.09f, -1.2f, 0.09f));
            bell.Box(Mats.Fabric(new Color(0.8f, 0.72f, 0.55f)), new Vector3(-0.03f, -1.2f, -0.05f), new Vector3(0.03f, -0.4f, 0.4f)); // the rope that ties it
            var bellGo = bell.Build("Bell", pivot.transform, false);
            bellGo.isStatic = false;
            var trig = new GameObject("Bell trigger");
            trig.transform.SetParent(pivot.transform, false);
            trig.transform.localPosition = new Vector3(0, -0.8f, 0);
            var bc = trig.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1.3f, 1.3f, 1.3f);
            Props["Bell"] = trig;
            BellPivot = pivot.transform;

            var oars = new GameObject("Oars");
            oars.transform.SetParent(root, false);
            oars.transform.localPosition = L(ba, FB + 3.72f, bn);
            var ob = new MeshBuilder();
            OarMesh(ob, Mats.Wood, 0.12f); OarMesh(ob, Mats.Wood, -0.12f);
            var oGo = ob.Build("Oar mesh", oars.transform, false); oGo.isStatic = false;
            var oc = oars.AddComponent<BoxCollider>(); oc.isTrigger = true; oc.size = new Vector3(2.8f, 0.3f, 0.6f); oc.center = new Vector3(0, 0.06f, 0);
            Props["Oars"] = oars;
            OarsOnBeam = oars.transform;
            OarsFloor = root.TransformPoint(L(ba, FB + 0.02f, -IH + 0.6f));
        }

        void Landing(float a0, float a1, float n0, float n1, float y)
        {
            Slab(inner, Mats.PierWood, a0, a1, n0, n1, y - 0.2f, y);
        }

        static void OarMesh(MeshBuilder mb, Material m, float n)
        {
            mb.Box(m, new Vector3(-1.35f, 0.0f, n - 0.03f), new Vector3(0.75f, 0.06f, n + 0.03f));     // loom and shaft
            mb.Box(m, new Vector3(0.75f, 0.01f, n - 0.08f), new Vector3(1.4f, 0.05f, n + 0.08f));      // blade
            mb.Box(Mats.Colored(new Color(0.15f, 0.3f, 0.55f), 0.3f), new Vector3(1.2f, 0.008f, n - 0.085f), new Vector3(1.4f, 0.052f, n + 0.085f));
        }

        /// <summary>A body of revolution round the local y axis (profile: radius, height), outward facing.</summary>
        static void Lathe(MeshBuilder mb, Material m, Vector2[] prof, int sides)
        {
            for (int k = 0; k + 1 < prof.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                    Vector3 p00 = new Vector3(Mathf.Cos(a0) * prof[k].x, prof[k].y, Mathf.Sin(a0) * prof[k].x);
                    Vector3 p01 = new Vector3(Mathf.Cos(a1) * prof[k].x, prof[k].y, Mathf.Sin(a1) * prof[k].x);
                    Vector3 p10 = new Vector3(Mathf.Cos(a0) * prof[k + 1].x, prof[k + 1].y, Mathf.Sin(a0) * prof[k + 1].x);
                    Vector3 p11 = new Vector3(Mathf.Cos(a1) * prof[k + 1].x, prof[k + 1].y, Mathf.Sin(a1) * prof[k + 1].x);
                    Vector3 mid = (p00 + p01 + p10 + p11) * 0.25f, outward = new Vector3(mid.x, 0, mid.z);
                    if (Vector3.Dot(Vector3.Cross(p10 - p00, p11 - p00), outward) >= 0) mb.Quad(m, p00, p10, p11, p01, 1f);
                    else mb.Quad(m, p00, p01, p11, p10, 1f);
                    // the inside of the bell, seen from below
                    if (Vector3.Dot(Vector3.Cross(p10 - p00, p11 - p00), outward) >= 0) mb.Quad(m, p00, p01, p11, p10, 1f);
                    else mb.Quad(m, p00, p10, p11, p01, 1f);
                }
        }

        // ------------------------------------------------------------------ the nave
        void Nave()
        {
            float wallW = clipA + 0.03f;
            // walls: west (to the tower), north, south (with the sacristy door), the chancel arch at the east
            WallWithOpenings(inner, plaster, new Vector2((wallW + NaveA0) / 2, NaveN0 - 0.4f), new Vector2((wallW + NaveA0) / 2, NaveN1), F - 0.3f, C, NaveA0 - wallW,
                new List<Vector4> { Opening((ArchN.x + ArchN.y) / 2 - (NaveN0 - 0.4f), ArchN.y - ArchN.x, F - 0.3f, F + 2.35f) });
            Slab(inner, plaster, NaveA0, NaveA1 + 0.3f, NaveN1, NaveN1 + 0.5f, F - 0.3f, C);
            Slab(inner, plaster, NaveA0, -3.3f, NaveN0 - 0.4f, NaveN0, F - 0.3f, C);
            WallWithOpenings(inner, plaster, new Vector2(-3.3f, NaveN0 - 0.35f), new Vector2(NaveA1 + 0.3f, NaveN0 - 0.35f), F - 0.3f, C, 0.7f,
                new List<Vector4> { Opening(5.5f + 3.3f, 1.0f, F - 0.3f, F + 2.05f) });
            Slab(inner, plaster, NaveA1, NaveA1 + 0.3f, NaveN0, ChN0, F - 0.3f, C);
            Slab(inner, plaster, NaveA1, NaveA1 + 0.3f, ChN1, NaveN1, F - 0.3f, C);
            // floor and ceiling: stone slabs, a flat ceiling of dark boards on beams
            Slab(inner, floorStone, wallW - 0.02f, NaveA1, NaveN0, NaveN1, F - 0.3f, F);
            Slab(inner, floorStone, wallW - 0.02f, NaveA0, ArchN.x, ArchN.y, F - 0.3f, F);
            deco.Polygon(darkWood, RectPoly(NaveA0, NaveA1, NaveN0, NaveN1), C, false);
            for (float a = NaveA0 + 0.6f; a < NaveA1; a += 1.3f) Slab(deco, Mats.Wood, a - 0.1f, a + 0.1f, NaveN0, NaveN1, C - 0.22f, C - 0.005f);
            Slab(deco, Mats.Wood, NaveA0, NaveA1, NaveN1 - 0.18f, NaveN1, C - 0.3f, C - 0.005f);
            Slab(deco, Mats.Wood, NaveA0, NaveA1, NaveN0, NaveN0 + 0.18f, C - 0.3f, C - 0.005f);
            // a painted band and a stone skirting
            Slab(deco, Mats.Colored(new Color(0.55f, 0.3f, 0.22f), 0.1f), NaveA0, NaveA1, NaveN1 - 0.01f, NaveN1, F + 0.0f, F + 0.25f);
            Slab(deco, Mats.Colored(new Color(0.55f, 0.3f, 0.22f), 0.1f), -3.3f, NaveA1, NaveN0, NaveN0 + 0.01f, F + 0.0f, F + 0.25f);

            // pointed windows with stained glass: three in the north wall, two in the south wall
            var north = new Vector2(0, -1); var south = new Vector2(0, 1);
            Window(new Vector2(0.4f, NaveN1 - 0.012f), north, "ship");
            Window(new Vector2(3.2f, NaveN1 - 0.012f), north, "keys");
            Window(new Vector2(6.0f, NaveN1 - 0.012f), north, "dove");
            Window(new Vector2(-2.2f, NaveN0 + 0.012f), south, "star");
            Window(new Vector2(1.2f, NaveN0 + 0.012f), south, "lamb");

            // memorial plaques under four windows, each a prop you can read
            Plaque("Plaque ship", 0.4f, NaveN1, north, new Color(0.55f, 0.53f, 0.48f), "1853");
            Plaque("Plaque keys", 3.2f, NaveN1, north, new Color(0.62f, 0.5f, 0.28f), "1847");
            Plaque("Plaque dove", 6.0f, NaveN1, north, new Color(0.3f, 0.3f, 0.32f), "1914 · 1939");
            Plaque("Plaque star", -2.2f, NaveN0, south, new Color(0.55f, 0.53f, 0.48f), "1952 – 1991");

            // the hymn board on the south wall: black wood with white numbers
            PropBox("Hymn board", L(3.05f, F + 1.75f, NaveN0), L(3.75f, F + 2.85f, NaveN0 + 0.06f), darkWood);
            Slab(deco, Mats.Wood, 3.0f, 3.8f, NaveN0, NaveN0 + 0.08f, F + 2.85f, F + 2.98f);
            Label("LIEDER", 3.4f, F + 2.72f, NaveN0 + 0.07f, 180f, 0.016f, new Color(0.92f, 0.9f, 0.84f));
            Label("18", 3.4f, F + 2.42f, NaveN0 + 0.07f, 180f, 0.05f, new Color(0.95f, 0.95f, 0.92f));
            Label("47", 3.4f, F + 2.07f, NaveN0 + 0.07f, 180f, 0.05f, new Color(0.95f, 0.95f, 0.92f));
            Label("Bartholomäus 24.8.", 3.4f, F + 1.86f, NaveN0 + 0.07f, 180f, 0.01f, new Color(0.85f, 0.85f, 0.8f));

            // pews: six rows in two blocks, a centre aisle and narrow side aisles along the walls
            var pew = Mats.Wood;
            for (int i = 0; i < 6; i++)
            {
                float s0 = i * 0.92f;
                foreach (var (n0, n1) in new[] { (2.2f, 3.9f), (-0.9f, 1.0f) })
                {
                    Slab(inner, pew, s0, s0 + 0.44f, n0, n1, F + 0.4f, F + 0.46f);
                    Slab(inner, pew, s0 - 0.06f, s0, n0, n1, F + 0.25f, F + 0.98f);
                    Slab(inner, darkWood, s0 - 0.08f, s0 + 0.46f, n0 - 0.05f, n0, F, F + 1.02f);
                    Slab(inner, darkWood, s0 - 0.08f, s0 + 0.46f, n1, n1 + 0.05f, F, F + 1.02f);
                    Slab(deco, darkWood, s0 + 0.62f, s0 + 0.78f, n0, n1, F + 0.08f, F + 0.14f);      // kneeler
                }
            }
            // the stone font by the entrance, with a brass lid
            float fa = -3.0f, fn = -0.8f;
            Lathe(inner, stoneGrey, new[] { new Vector2(0.38f, F), new Vector2(0.36f, F + 0.12f), new Vector2(0.18f, F + 0.2f), new Vector2(0.16f, F + 0.6f), new Vector2(0.42f, F + 0.75f), new Vector2(0.46f, F + 0.98f), new Vector2(0.0f, F + 0.99f) }, 10, fa, fn);
            Lathe(deco, brass, new[] { new Vector2(0.42f, F + 0.99f), new Vector2(0.25f, F + 1.08f), new Vector2(0.05f, F + 1.18f), new Vector2(0.0f, F + 1.2f) }, 10, fa, fn);
            // a stand of votive candles beside it
            Slab(inner, Mats.Black, -1.6f, -1.0f, NaveN0 + 0.15f, NaveN0 + 0.55f, F, F + 0.9f);
            for (int k = 0; k < 10; k++)
            {
                float ca = -1.55f + (k % 5) * 0.12f, cn = NaveN0 + 0.24f + (k / 5) * 0.2f;
                Slab(deco, candle, ca - 0.025f, ca + 0.025f, cn - 0.025f, cn + 0.025f, F + 0.9f, F + 0.98f + (k % 3) * 0.02f);
                Slab(deco, Mats.LampOn, ca - 0.01f, ca + 0.01f, cn - 0.01f, cn + 0.01f, F + 0.99f + (k % 3) * 0.02f, F + 1.03f + (k % 3) * 0.02f);
            }
            // a brass chandelier with candles over the aisle
            float ha = 2.5f, hn = 1.6f, hy = C - 1.4f;
            Slab(deco, brass, ha - 0.02f, ha + 0.02f, hn - 0.02f, hn + 0.02f, hy, C);
            for (int k = 0; k < 8; k++)
            {
                float ang = k * Mathf.PI / 4;
                float ca = ha + Mathf.Cos(ang) * 0.55f, cn = hn + Mathf.Sin(ang) * 0.55f;
                deco.Wall(brass, new Vector2(ha, hn), new Vector2(ca, cn), hy - 0.03f, hy, 0.03f);
                Slab(deco, candle, ca - 0.025f, ca + 0.025f, cn - 0.025f, cn + 0.025f, hy, hy + 0.16f);
                Slab(deco, Mats.LampOn, ca - 0.012f, ca + 0.012f, cn - 0.012f, cn + 0.012f, hy + 0.16f, hy + 0.21f);
            }
            // the pulpit: a wooden tub on a column against the north wall, with its sounding board
            float pa = 7.3f, pn = 4.3f;
            Slab(inner, darkWood, pa - 0.15f, pa + 0.15f, pn - 0.15f, pn + 0.15f, F, F + 1.05f);
            Slab(inner, darkWood, pa - 0.45f, pa + 0.45f, pn - 0.45f, NaveN1, F + 1.05f, F + 1.2f);
            Slab(inner, Mats.Wood, pa - 0.45f, pa + 0.45f, pn - 0.45f, pn - 0.4f, F + 1.2f, F + 2.15f);
            Slab(inner, Mats.Wood, pa - 0.45f, pa - 0.4f, pn - 0.45f, NaveN1, F + 1.2f, F + 2.15f);
            Slab(inner, Mats.Wood, pa + 0.4f, pa + 0.45f, pn - 0.45f, NaveN1, F + 1.2f, F + 2.15f);
            Slab(deco, Mats.Colored(new Color(0.5f, 0.1f, 0.1f), 0.1f), pa - 0.42f, pa + 0.42f, pn - 0.47f, pn - 0.45f, F + 1.6f, F + 2.1f);  // the red antependium
            Slab(deco, darkWood, pa - 0.6f, pa + 0.6f, pn - 0.6f, NaveN1, F + 3.4f, F + 3.52f);
            for (int k = 0; k < 6; k++) Slab(deco, Mats.Wood, pa - 1.2f + k * 0.12f, pa - 1.08f + k * 0.12f, pn - 0.2f, pn + 0.25f, F + k * 0.18f, F + 0.18f + k * 0.18f);
            // the lectern with the parish register, at the front on the south side
            float la = 6.9f, ln = -0.45f;
            Slab(inner, darkWood, la - 0.06f, la + 0.06f, ln - 0.06f, ln + 0.06f, F, F + 1.0f);
            Slab(inner, darkWood, la - 0.3f, la + 0.3f, ln - 0.25f, ln + 0.25f, F, F + 0.05f);
            deco.Ramp(darkWood, L(la - 0.22f, F + 1.0f, ln), L(la + 0.22f, F + 1.12f, ln), 0.5f, 0.04f);
            PropBox("Parish register", L(la - 0.18f, F + 1.07f, ln - 0.2f), L(la + 0.18f, F + 1.15f, ln + 0.2f), Mats.Paper);
            Slab(deco, Mats.Colored(new Color(0.45f, 0.1f, 0.1f), 0.2f), la - 0.19f, la + 0.19f, ln - 0.21f, ln - 0.19f, F + 1.06f, F + 1.13f);
            // memorial on the north wall by the door: the fishermen's board with the old guild sign
            Slab(deco, Mats.Colored(new Color(0.16f, 0.24f, 0.36f), 0.2f), -6.4f, -5.2f, NaveN1 - 0.04f, NaveN1, F + 1.0f, F + 1.9f);
            Label("FISCHERINNUNG", -5.8f, F + 1.75f, NaveN1 - 0.05f, 0f, 0.014f, new Color(0.95f, 0.85f, 0.45f));
            Label("STRALAU", -5.8f, F + 1.6f, NaveN1 - 0.05f, 0f, 0.014f, new Color(0.95f, 0.85f, 0.45f));
        }

        void Plaque(string name, float a, float wallN, Vector2 facing, Color colour, string year)
        {
            float d = facing.y > 0 ? 0.05f : -0.05f;
            var m = Mats.Metallic(colour, 0.5f, 0.6f);
            PropBox(name, L(a - 0.34f, F + 1.15f, Mathf.Min(wallN, wallN + d)), L(a + 0.34f, F + 1.62f, Mathf.Max(wallN, wallN + d)), m);
            Label(year, a, F + 1.32f, wallN + d * 1.2f, facing.y > 0 ? 180f : 0f, 0.022f, new Color(0.12f, 0.1f, 0.08f));
            Label("†", a, F + 1.5f, wallN + d * 1.2f, facing.y > 0 ? 180f : 0f, 0.02f, new Color(0.12f, 0.1f, 0.08f));
        }

        void Window(Vector2 at, Vector2 facing, string motif)
        {
            var glass = StainedGlass(motif);
            Panel(deco, glass, at, facing, 0.9f, F + 1.8f, F + 3.35f, F + 3.95f);
            // a pale stone reveal round it
            Vector2 t = new Vector2(-facing.y, facing.x);
            var rim = Mats.Colored(new Color(0.8f, 0.76f, 0.7f), 0.1f);
            Panel(deco, rim, at + facing * 0.004f + t * 0.5f, facing, 0.1f, F + 1.72f, F + 3.35f);
            Panel(deco, rim, at + facing * 0.004f - t * 0.5f, facing, 0.1f, F + 1.72f, F + 3.35f);
            Panel(deco, rim, at + facing * 0.004f, facing, 1.1f, F + 1.72f, F + 1.8f);
        }

        // ------------------------------------------------------------------ the west gallery with the organ
        void Gallery()
        {
            float y = F + GalUp;
            Slab(inner, Mats.PierWood, NaveA0, GalA, NaveN0, NaveN1, y - 0.18f, y);
            Slab(deco, darkWood, GalA - 0.02f, GalA + 0.06f, NaveN0, NaveN1, y - 0.35f, y - 0.18f);     // the beam under its front
            Rail(new Vector2(GalA + 0.03f, NaveN0), new Vector2(GalA + 0.03f, 3.9f), y);
            foreach (float pn in new[] { -1.0f, 3.4f }) Slab(inner, darkWood, GalA - 0.1f, GalA + 0.1f, pn - 0.1f, pn + 0.1f, F, y - 0.18f);
            // the gallery stair along the north wall
            Flight(new Vector2(-1.3f, 4.35f), new Vector2(GalA, 4.35f), F, y, 0.9f, 1);
            // the organ: a dark case with silver pipes, the console and the bench
            float oa0 = NaveA0, oa1 = -6.5f;
            Slab(inner, darkWood, oa0, oa1, 0.3f, 3.0f, y, y + 1.9f);
            var tin = Mats.Metallic(new Color(0.78f, 0.79f, 0.8f), 0.8f, 0.9f);
            for (int k = 0; k < 9; k++)
            {
                float pn = 0.45f + k * 0.3f;
                float h = 0.7f + 0.55f * (1f - Mathf.Abs(k - 4) / 4f);
                Slab(deco, tin, oa1, oa1 + 0.09f, pn - 0.08f, pn + 0.08f, y + 1.0f, y + 1.0f + h);
                Slab(deco, Mats.Black, oa1 + 0.09f, oa1 + 0.1f, pn - 0.04f, pn + 0.04f, y + 1.08f, y + 1.14f);
            }
            Slab(deco, Mats.Wood, oa1 - 0.02f, oa1 + 0.12f, 0.2f, 3.1f, y + 1.9f, y + 2.0f);
            Slab(inner, darkWood, oa1, oa1 + 0.5f, 1.05f, 1.1f, y, y + 1.0f);
            Slab(inner, darkWood, oa1, oa1 + 0.5f, 2.2f, 2.25f, y, y + 1.0f);
            Slab(inner, darkWood, oa1 + 0.05f, oa1 + 0.48f, 1.1f, 2.2f, y + 0.7f, y + 0.74f);
            Slab(deco, Mats.PaintWhite, oa1 + 0.12f, oa1 + 0.45f, 1.12f, 2.18f, y + 0.74f, y + 0.77f);       // the keys
            for (int k = 0; k < 14; k++) Slab(deco, Mats.Black, oa1 + 0.12f, oa1 + 0.3f, 1.16f + k * 0.072f, 1.18f + k * 0.072f, y + 0.77f, y + 0.79f);
            Slab(deco, Mats.Paper, oa1 + 0.01f, oa1 + 0.04f, 1.3f, 2.0f, y + 0.85f, y + 1.15f);                // the music
            Slab(inner, darkWood, -5.95f, -5.5f, 1.35f, 1.85f, y, y + 0.45f);                                // the bench
        }

        // ------------------------------------------------------------------ the chancel in the apse
        void Chancel()
        {
            Slab(inner, plaster, NaveA1, ChA1, ChN1, ChN1 + 0.5f, F - 0.3f, C);
            Slab(inner, plaster, NaveA1, ChA1, ChN0 - 0.5f, ChN0, F - 0.3f, C);
            Slab(inner, plaster, ChA1, ChA1 + 0.4f, ChN0 - 0.5f, ChN1 + 0.5f, F - 0.3f, C);
            Slab(inner, floorStone, NaveA1, ChA1, ChN0, ChN1, F - 0.3f, F);
            float py = F + 0.16f;
            Slab(inner, Mats.Colored(new Color(0.58f, 0.52f, 0.45f), 0.15f), 7.9f, ChA1, ChN0, ChN1, F, py);  // the raised chancel floor
            Slab(deco, Mats.Fabric(new Color(0.55f, 0.08f, 0.1f)), 8.4f, 10.2f, 0.9f, 2.3f, py, py + 0.008f);  // a red runner
            deco.Polygon(darkWood, RectPoly(NaveA1, ChA1, ChN0, ChN1), C, false);
            for (float a = NaveA1 + 0.5f; a < ChA1; a += 1.1f) Slab(deco, Mats.Wood, a - 0.1f, a + 0.1f, ChN0, ChN1, C - 0.22f, C - 0.005f);
            // stained glass in the two side walls of the apse
            Window(new Vector2(10.0f, ChN1 - 0.012f), new Vector2(0, -1), "anchor");
            Window(new Vector2(10.0f, ChN0 + 0.012f), new Vector2(0, 1), "cross");
            // the altar: a stone block with a white cloth, a brass cross and two candles
            float aa0 = 10.35f, aa1 = 11.0f, an0 = 0.75f, an1 = 2.45f, at = py + 0.95f;
            Slab(inner, stoneGrey, aa0, aa1, an0, an1, py, at);
            Slab(deco, Mats.PaintWhite, aa0 - 0.03f, aa1 + 0.01f, an0 - 0.03f, an1 + 0.03f, at, at + 0.012f);
            Slab(deco, Mats.PaintWhite, aa0 - 0.035f, aa0 - 0.025f, an0 - 0.03f, an1 + 0.03f, at - 0.3f, at);
            Slab(deco, Mats.Colored(new Color(0.15f, 0.35f, 0.25f), 0.1f), aa0 - 0.04f, aa0 - 0.035f, 1.3f, 1.9f, at - 0.5f, at);   // the green parament
            Slab(deco, brass, 10.72f, 10.78f, 1.57f, 1.63f, at, at + 0.62f);
            Slab(deco, brass, 10.72f, 10.78f, 1.42f, 1.78f, at + 0.4f, at + 0.46f);
            Slab(deco, brass, 10.65f, 10.85f, 1.5f, 1.7f, at, at + 0.04f);
            foreach (float cn in new[] { 1.0f, 2.2f })
            {
                Slab(deco, brass, 10.62f, 10.78f, cn - 0.08f, cn + 0.08f, at, at + 0.05f);
                Slab(deco, brass, 10.68f, 10.72f, cn - 0.02f, cn + 0.02f, at + 0.05f, at + 0.22f);
                Slab(deco, candle, 10.66f, 10.74f, cn - 0.04f, cn + 0.04f, at + 0.22f, at + 0.62f);
                Slab(deco, Mats.LampOn, 10.69f, 10.71f, cn - 0.012f, cn + 0.012f, at + 0.63f, at + 0.7f);
            }
            // two tall candle stands before the altar
            foreach (float cn in new[] { -0.2f, 3.4f })
            {
                Slab(inner, brass, 9.55f, 9.75f, cn - 0.1f, cn + 0.1f, py, py + 0.06f);
                Slab(inner, brass, 9.62f, 9.68f, cn - 0.03f, cn + 0.03f, py + 0.06f, py + 1.15f);
                Slab(deco, candle, 9.6f, 9.7f, cn - 0.05f, cn + 0.05f, py + 1.15f, py + 1.55f);
                Slab(deco, Mats.LampOn, 9.635f, 9.665f, cn - 0.015f, cn + 0.015f, py + 1.56f, py + 1.64f);
            }
            // the big wooden cross on the east wall
            Slab(deco, darkWood, ChA1 - 0.08f, ChA1, 1.5f, 1.7f, F + 1.5f, F + 3.95f);
            Slab(deco, darkWood, ChA1 - 0.08f, ChA1, 1.0f, 2.2f, F + 3.05f, F + 3.25f);
            // the communion rail
            Slab(inner, darkWood, 8.05f, 8.15f, ChN0, 0.9f, py, py + 0.8f);
            Slab(inner, darkWood, 8.05f, 8.15f, 2.3f, ChN1, py, py + 0.8f);
        }

        // ------------------------------------------------------------------ the sacristy, with the fishermen's chest
        void Sacristy()
        {
            Slab(inner, plaster, SacA0 - 0.3f, SacA0, SacN0 - 0.3f, SacN1, F - 0.3f, C);
            Slab(inner, plaster, SacA1, SacA1 + 0.3f, SacN0 - 0.3f, SacN1, F - 0.3f, C);
            Slab(inner, plaster, SacA0 - 0.3f, SacA1 + 0.3f, SacN0 - 0.3f, SacN0, F - 0.3f, C);
            Slab(inner, floorStone, SacA0, SacA1, SacN0, NaveN0, F - 0.3f, F);
            deco.Polygon(darkWood, RectPoly(SacA0, SacA1, SacN0, SacN1), C - 0.6f, false);
            Window(new Vector2(6.35f, SacN0 + 0.012f), new Vector2(0, 1), "plain");
            // a vestment cupboard, a table with a cross, robes on hooks
            Slab(inner, darkWood, SacA0, SacA0 + 0.55f, -5.5f, -3.0f, F, F + 2.0f);
            Slab(deco, Mats.Wood, SacA0 + 0.55f, SacA0 + 0.57f, -5.45f, -4.27f, F + 0.05f, F + 1.95f);
            Slab(deco, Mats.Wood, SacA0 + 0.55f, SacA0 + 0.57f, -4.23f, -3.05f, F + 0.05f, F + 1.95f);
            Slab(inner, Mats.Wood, 6.3f, 7.7f, -3.25f, -2.6f, F + 0.75f, F + 0.8f);
            foreach (var (a, n) in new[] { (6.35f, -3.2f), (7.65f, -3.2f), (6.35f, -2.65f), (7.65f, -2.65f) }) Slab(inner, Mats.Wood, a - 0.03f, a + 0.03f, n - 0.03f, n + 0.03f, F, F + 0.75f);
            Slab(deco, brass, 7.0f, 7.03f, -2.95f, -2.9f, F + 0.8f, F + 1.15f);
            Slab(deco, brass, 7.0f, 7.03f, -3.02f, -2.83f, F + 1.03f, F + 1.06f);
            Slab(deco, Mats.Black, SacA1 - 0.08f, SacA1, -4.2f, -3.6f, F + 0.6f, F + 1.9f);                   // the black gown
            Slab(deco, Mats.PaintWhite, SacA1 - 0.07f, SacA1, -4.15f, -3.65f, F + 1.75f, F + 1.85f);
            // the chest: oak with iron bands and four brass number wheels on the front
            float ca0 = 6.55f, ca1 = 7.85f, cn0 = SacN0 + 0.05f, cn1 = SacN0 + 0.7f, ch = F + 0.62f;
            var oak = Mats.Colored(new Color(0.4f, 0.27f, 0.15f), 0.2f);
            PropBox("Fischertruhe", L(ca0, F, cn0), L(ca1, ch, cn1), oak);
            foreach (float a in new[] { ca0 + 0.15f, ca1 - 0.2f }) Slab(deco, Mats.Black, a, a + 0.05f, cn0 - 0.005f, cn1 + 0.005f, F + 0.02f, ch + 0.005f);
            for (int k = 0; k < 4; k++) Slab(deco, brass, 7.0f + k * 0.11f, 7.08f + k * 0.11f, cn1, cn1 + 0.03f, ch - 0.2f, ch - 0.08f);
            Label("FISCHER  ·  STRALAU", 7.2f, ch - 0.33f, cn1 + 0.012f, 180f, 0.008f, new Color(0.85f, 0.7f, 0.4f));
            var lid = new GameObject("Chest lid");
            lid.transform.SetParent(root, false);
            lid.transform.localPosition = L((ca0 + ca1) / 2, ch, cn0);
            var lm = new MeshBuilder();
            lm.Box(oak, new Vector3(-(ca1 - ca0) / 2 - 0.02f, 0, -0.02f), new Vector3((ca1 - ca0) / 2 + 0.02f, 0.1f, cn1 - cn0 + 0.02f));
            lm.Box(Mats.Black, new Vector3(-(ca1 - ca0) / 2 + 0.13f, 0.1f, -0.02f), new Vector3(-(ca1 - ca0) / 2 + 0.2f, 0.105f, cn1 - cn0 + 0.02f));
            lm.Box(Mats.Black, new Vector3((ca1 - ca0) / 2 - 0.2f, 0.1f, -0.02f), new Vector3((ca1 - ca0) / 2 - 0.13f, 0.105f, cn1 - cn0 + 0.02f));
            var lg = lm.Build("Lid", lid.transform, false); lg.isStatic = false;
            ChestLid = lid.transform;
            // inside: an old iron key on a red cord (visible once the lid is up)
            Slab(deco, Mats.Colored(new Color(0.6f, 0.1f, 0.1f), 0.2f), 7.0f, 7.4f, cn0 + 0.25f, cn0 + 0.45f, ch - 0.1f, ch - 0.08f);
            Slab(deco, Mats.Metallic(new Color(0.3f, 0.3f, 0.3f), 0.5f, 0.8f), 7.05f, 7.35f, cn0 + 0.32f, cn0 + 0.38f, ch - 0.08f, ch - 0.05f);
            SacristyDoor = AddDoor(new Vector2(5.0f, NaveN0 - 0.35f), Vector2.right, F, 1.0f, "the sacristy door", darkWood, 2.03f, -95f);
        }

        // ------------------------------------------------------------------ the west door, the steps and the notice board
        void Entrance()
        {
            float aw = towerA - towerHalf;
            Slab(inner, stoneGrey, aw - 1.0f, aw + 0.1f, DoorN.x - 0.45f, DoorN.y + 0.45f, G - 0.2f, G + 0.24f);
            Slab(inner, stoneGrey, aw - 0.5f, aw + 0.1f, DoorN.x - 0.45f, DoorN.y + 0.45f, G + 0.2f, F);
            // a red-brick pointed surround on the white tower
            var brick = Mats.Colored(new Color(0.6f, 0.26f, 0.18f), 0.1f);
            Slab(deco, brick, aw - 0.06f, aw, DoorN.x - 0.25f, DoorN.x, G, F + 2.4f);
            Slab(deco, brick, aw - 0.06f, aw, DoorN.y, DoorN.y + 0.25f, G, F + 2.4f);
            Panel(deco, brick, new Vector2(aw - 0.03f, 0f), new Vector2(-1, 0), DoorN.y - DoorN.x + 0.5f, F + 2.4f, F + 2.6f, F + 3.25f);
            Panel(deco, Mats.Colored(new Color(0.94f, 0.93f, 0.9f), 0.08f), new Vector2(aw - 0.065f, 0f), new Vector2(-1, 0), DoorN.y - DoorN.x, F + 2.4f, F + 2.4f, F + 3.0f);
            EntranceDoor = AddDoor(new Vector2(aw + 0.06f, DoorN.x), Vector2.up, F, DoorN.y - DoorN.x, "the church door", darkWood, 2.38f, -95f);
            // an invisible ramp from the churchyard up to the threshold, so uneven ground in front never leaves a step
            // too high to walk (the stone steps above stay the visible ones)
            {
                float gOut = GroundL(new Vector2(aw - 2.4f, 0f));
                Vector3 r0 = World(aw - 2.4f, Mathf.Min(gOut, G - 0.2f), 0f), r1 = World(aw - 0.5f, F + 0.02f, 0f);   // flush with the top step: no lip for the step-up to climb
                var rgo = new GameObject("Church door ramp");
                rgo.transform.SetParent(root, false);
                Vector3 d = r1 - r0;
                rgo.transform.position = (r0 + r1) * 0.5f - Vector3.up * 0.06f;
                rgo.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                var rc = rgo.AddComponent<BoxCollider>();
                rc.size = new Vector3(DoorN.y - DoorN.x + 0.8f, 0.12f, d.magnitude);
            }
            EntranceDoor.transform.parent.name = "Dorfkirche door";
            // the notice board beside the door: what the church is (the old "Look into the Dorfkirche" text)
            float ba = aw - 1.4f, bn = DoorN.x - 1.6f;
            Slab(inner, darkWood, ba - 0.05f, ba + 0.05f, bn - 0.55f, bn - 0.45f, G, G + 1.9f);
            Slab(inner, darkWood, ba - 0.05f, ba + 0.05f, bn + 0.45f, bn + 0.55f, G, G + 1.9f);
            PropBox("Notice board", L(ba - 0.04f, G + 1.0f, bn - 0.5f), L(ba + 0.04f, G + 1.75f, bn + 0.5f), Mats.Colored(new Color(0.16f, 0.24f, 0.36f), 0.2f));
            Label("Ev. Dorfkirche Stralau", ba - 0.05f, G + 1.6f, bn, 90f, 0.012f, new Color(0.95f, 0.95f, 0.9f));
            Label("erbaut 1459–1464", ba - 0.05f, G + 1.45f, bn, 90f, 0.009f, new Color(0.9f, 0.9f, 0.85f));
            // a gravel path through the churchyard to the Fischerpforte
            if (HasGate)
            {
                Vector2 a = Local(new Vector3(PathStart.x, 0, PathStart.y)), b = Local(new Vector3(GateCentre.x - GateOut.x * (GateLand + 0.2f), 0, GateCentre.y - GateOut.y * (GateLand + 0.2f)));
                Vector2 d = (b - a).normalized, s = new Vector2(-d.y, d.x) * 0.55f;
                int seg = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 2f));
                for (int k = 0; k < seg; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, k / (float)seg), q = Vector2.Lerp(a, b, (k + 1) / (float)seg);
                    float gp = GroundL(p) + 0.03f, gq = GroundL(q) + 0.03f;
                    deco.Quad(Mats.Gravel, L(p.x - s.x, gp, p.y - s.y), L(p.x + s.x, gp, p.y + s.y), L(q.x + s.x, gq, q.y + s.y), L(q.x - s.x, gq, q.y - s.y), 0.5f);
                    deco.Quad(Mats.Gravel, L(p.x + s.x, gp, p.y + s.y), L(p.x - s.x, gp, p.y - s.y), L(q.x - s.x, gq, q.y - s.y), L(q.x + s.x, gq, q.y + s.y), 0.5f);
                }
            }
        }

        float GroundL(Vector2 local) { var p = P2(local.x, local.y); return world.GroundAt(p.x, p.y); }

        // ------------------------------------------------------------------ the Fischerpforte in the churchyard fence
        void Fischerpforte()
        {
            if (!HasGate) return;
            var iron = Mats.Colored(new Color(0.07f, 0.07f, 0.08f), 0.4f);
            float g = Deck, foot = Mathf.Min(world.GroundAt(GateCentre.x, GateCentre.y), Deck) - 1.5f;
            Vector2 c = Local(new Vector3(GateCentre.x, 0, GateCentre.y));
            Vector2 al = new Vector2(Vector2.Dot(GateAlong, E), Vector2.Dot(GateAlong, N));
            Vector2 inward = -new Vector2(Vector2.Dot(GateOut, E), Vector2.Dot(GateOut, N));
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 p = c + al * (s * (GateHalf + 0.16f));
                inner.Box(stoneGrey, L(p.x - 0.14f, foot, p.y - 0.14f), L(p.x + 0.14f, g + 1.9f, p.y + 0.14f));
                deco.Box(stoneGrey, L(p.x - 0.18f, g + 1.9f, p.y - 0.18f), L(p.x + 0.18f, g + 2.0f, p.y + 0.18f));
            }
            Vector2 hinge = c - al * GateHalf;
            float open = Vector2.Dot(new Vector2(-al.y, al.x), inward) > 0 ? -95f : 95f;
            GateDoor = AddDoor(hinge, al, g, GateHalf * 2f, "the Fischerpforte", iron, 1.62f, open);
            GateDoor.transform.parent.name = "Fischerpforte";
            // a little enamel sign on the post
            Vector2 sp = c + al * (GateHalf + 0.16f) + inward * 0.15f;
            float yaw = Mathf.Atan2(-inward.x, -inward.y) * Mathf.Rad2Deg;
            Slab(deco, Mats.PaintWhite, sp.x - 0.12f, sp.x + 0.12f, sp.y - 0.12f, sp.y + 0.12f, g + 1.35f, g + 1.55f);
            Label("Kirchsteg", sp.x + inward.x * 0.13f, g + 1.45f, sp.y + inward.y * 0.13f, yaw, 0.008f, new Color(0.1f, 0.15f, 0.35f));
        }

        // ------------------------------------------------------------------ candle light: a few warm point lights, no shadows
        void Lights()
        {
            var warm = new Color(1f, 0.74f, 0.45f);
            PointLight("Altar candles", L(9.9f, F + 2.4f, 1.0f), 9.5f, 1.25f, warm);
            PointLight("Chandelier", L(2.5f, C - 1.3f, 1.6f), 10f, 1.0f, warm);
            PointLight("Gallery", L(-5.6f, F + 3.6f, 1.6f), 8f, 0.85f, warm);
            PointLight("Tower stair lantern", L(towerA, F + 5.0f, 0f), 7f, 0.7f, new Color(1f, 0.8f, 0.55f));
            PointLight("Belfry lantern", L(towerA + 0.4f, FB + 2.6f, 0.8f), 6.5f, 0.85f, new Color(1f, 0.82f, 0.6f));
            // the lantern itself, on the belfry wall
            Slab(deco, Mats.LampOn, towerA + 0.3f, towerA + 0.5f, IH - 0.2f, IH - 0.02f, FB + 2.2f, FB + 2.45f);
            Slab(deco, Mats.LampOn, towerA - 0.1f, towerA + 0.1f, IH - 0.2f, IH - 0.02f, F + 4.6f, F + 4.85f);
        }

        // ------------------------------------------------------------------ stained glass
        static readonly Dictionary<string, Material> glassCache = new Dictionary<string, Material>();

        static Material StainedGlass(string motif)
        {
            if (glassCache.TryGetValue(motif, out var cached)) return cached;
            const int W = 40, H = 96;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[W * H];
            Color lead = new Color(0.07f, 0.06f, 0.06f);
            Color[] quarry = { new Color(0.12f, 0.28f, 0.85f), new Color(0.82f, 0.12f, 0.14f), new Color(0.98f, 0.72f, 0.18f), new Color(0.18f, 0.62f, 0.32f), new Color(0.5f, 0.72f, 0.95f), new Color(0.55f, 0.2f, 0.6f) };
            int seed = 7; foreach (char ch in motif) seed = seed * 31 + ch;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float gu = (x + y * 0.5f) / 7f, gv = (x - y * 0.5f + 200f) / 7f;
                    int cu = Mathf.FloorToInt(gu), cv = Mathf.FloorToInt(gv);
                    Color c = quarry[Mathf.Abs(cu * 3 + cv * 7 + seed) % quarry.Length];
                    c *= 0.82f + 0.18f * Mathf.PerlinNoise(x * 0.35f + seed % 13, y * 0.35f);
                    bool onLead = gu - cu < 0.13f || gv - cv < 0.13f;
                    if (x < 3 || x >= W - 3 || y < 3) { c = (y / 6) % 2 == 0 ? new Color(0.85f, 0.15f, 0.12f) : new Color(0.95f, 0.75f, 0.2f); onLead = x == 3 || x == W - 4 || y == 3; }
                    if (onLead) c = lead;
                    var m = Motif(motif, (u - 0.1f) / 0.8f, (v - 0.16f) / 0.6f);
                    if (m.HasValue) c = m.Value;
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            var mat = Mats.Emissive(Color.white, 1f);
            mat.color = new Color(0.55f, 0.55f, 0.55f);
            mat.mainTexture = tex;
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", Color.white * 1.35f);
            glassCache[motif] = mat;
            return mat;
        }

        static bool Seg(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            Vector2 a = new Vector2(ax, ay), d = new Vector2(bx - ax, by - ay), p = new Vector2(x, y);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
            return (a + d * t - p).magnitude < r;
        }

        static bool Ell(float x, float y, float cx, float cy, float rx, float ry) { float dx = (x - cx) / rx, dy = (y - cy) / ry; return dx * dx + dy * dy < 1f; }

        /// <summary>The picture in the middle of a window, in motif space (0..1 across and up); null where the quarries show.</summary>
        static Color? Motif(string motif, float x, float y)
        {
            Color gold = new Color(1f, 0.82f, 0.3f), white = new Color(0.95f, 0.95f, 0.9f), silver = new Color(0.78f, 0.85f, 0.92f);
            if (x < 0 || x > 1 || y < 0 || y > 1) return null;
            switch (motif)
            {
                case "keys":      // St. Peter: two crossed keys over a fish
                    if (Ell(x, y, 0.45f, 0.17f, 0.3f, 0.08f)) return Ell(x, y, 0.27f, 0.18f, 0.03f, 0.02f) ? new Color(0.1f, 0.1f, 0.15f) : silver;
                    if (x > 0.73f && x < 0.92f && Mathf.Abs(y - 0.17f) < (x - 0.73f) * 0.75f) return silver;
                    if (Seg(x, y, 0.25f, 0.38f, 0.72f, 0.86f, 0.045f) || Seg(x, y, 0.75f, 0.38f, 0.28f, 0.86f, 0.045f)) return gold;
                    if (Ell(x, y, 0.75f, 0.9f, 0.1f, 0.06f) && !Ell(x, y, 0.75f, 0.9f, 0.05f, 0.03f)) return gold;
                    if (Ell(x, y, 0.25f, 0.9f, 0.1f, 0.06f) && !Ell(x, y, 0.25f, 0.9f, 0.05f, 0.03f)) return gold;
                    if ((x > 0.2f && x < 0.3f && y > 0.33f && y < 0.42f) || (x > 0.7f && x < 0.8f && y > 0.33f && y < 0.42f)) return gold;
                    return null;
                case "ship":
                    if (y > 0.2f && y < 0.33f && x > 0.18f + (0.33f - y) * 0.9f && x < 0.82f - (0.33f - y) * 0.9f) return new Color(0.5f, 0.28f, 0.1f);
                    if (x > 0.48f && x < 0.52f && y > 0.33f && y < 0.9f) return new Color(0.45f, 0.25f, 0.1f);
                    if (x > 0.53f && y > 0.38f && y < 0.85f && (x - 0.53f) < (0.85f - y) * 0.6f) return white;
                    if (y < 0.15f && Mathf.Abs(Mathf.Sin(x * 25f) * 0.03f + 0.08f - y) < 0.025f) return silver;
                    return null;
                case "dove":
                    if (Ell(x, y, 0.5f, 0.55f, 0.2f, 0.1f) || Ell(x, y, 0.42f, 0.7f, 0.24f, 0.07f) || Ell(x, y, 0.7f, 0.62f, 0.07f, 0.06f)) return white;
                    if (Seg(x, y, 0.76f, 0.6f, 0.84f, 0.58f, 0.015f)) return gold;
                    if (Seg(x, y, 0.78f, 0.55f, 0.92f, 0.45f, 0.015f) || Ell(x, y, 0.86f, 0.5f, 0.04f, 0.02f)) return new Color(0.3f, 0.7f, 0.3f);
                    if (Ell(x, y, 0.5f, 0.55f, 0.45f, 0.38f) && !Ell(x, y, 0.5f, 0.55f, 0.42f, 0.35f)) return gold;
                    return null;
                case "star":
                {
                    float dx = x - 0.5f, dy = (y - 0.55f) * 0.55f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Repeat(Mathf.Atan2(dx, dy) * Mathf.Rad2Deg, 72f) / 36f;
                    float edge = ang <= 1f ? Mathf.Lerp(0.34f, 0.14f, ang) : Mathf.Lerp(0.14f, 0.34f, ang - 1f);
                    return r < edge ? gold : (Color?)null;
                }
                case "lamb":
                    if (Ell(x, y, 0.48f, 0.42f, 0.25f, 0.1f) || Ell(x, y, 0.74f, 0.52f, 0.09f, 0.06f)) return white;
                    foreach (float lx in new[] { 0.32f, 0.42f, 0.56f, 0.64f }) if (x > lx - 0.025f && x < lx + 0.025f && y > 0.22f && y < 0.34f) return white;
                    if (x > 0.3f && x < 0.33f && y > 0.45f && y < 0.85f) return gold;
                    if (x > 0.33f && x < 0.55f && y > 0.7f && y < 0.84f) return new Color(0.85f, 0.1f, 0.1f);
                    return null;
                case "anchor":
                    if (x > 0.46f && x < 0.54f && y > 0.22f && y < 0.82f) return gold;
                    if (Ell(x, y, 0.5f, 0.88f, 0.08f, 0.05f) && !Ell(x, y, 0.5f, 0.88f, 0.04f, 0.025f)) return gold;
                    if (x > 0.3f && x < 0.7f && y > 0.72f && y < 0.76f) return gold;
                    if (y < 0.42f && Ell(x, y, 0.5f, 0.42f, 0.3f, 0.22f) && !Ell(x, y, 0.5f, 0.42f, 0.24f, 0.17f)) return gold;
                    return null;
                case "cross":
                    if ((x > 0.44f && x < 0.56f && y > 0.08f && y < 0.95f) || (y > 0.62f && y < 0.72f && x > 0.2f && x < 0.8f)) return gold;
                    if (Ell(x, y, 0.5f, 0.67f, 0.3f, 0.14f) && !Ell(x, y, 0.5f, 0.67f, 0.27f, 0.12f)) return white;
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>A body of revolution standing at (a, n) in the church frame (profile y values are absolute heights).</summary>
        static void Lathe(MeshBuilder mb, Material m, Vector2[] prof, int sides, float a, float n)
        {
            var saved = mb.Transform;
            mb.Transform = saved * Matrix4x4.Translate(new Vector3(a, 0, n));
            Lathe(mb, m, prof, sides);
            mb.Transform = saved;
        }
    }

}
