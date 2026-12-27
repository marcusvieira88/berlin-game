using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// One of the three identical houses Alt-Stralau 13 / 14 / 15, built after the architect's plans
    /// (E2.01 Erdgeschoss, E2.06 Dachgeschoss, E2.07 Gebäudeschnitt):
    ///  · stair tower with lift on the street side, a central corridor running towards the Spree
    ///  · EG–4.OG: four flats on each side of the corridor (east x01–x04 from the stairs to the Spree,
    ///    west x05–x08 from the Spree back to the stairs; x = house number in the plans)
    ///  · DG: flats 127 (west), 129 (east) and the big Spree-end flat 128
    ///  · flat roof with a stair housing
    /// House-local frame: origin = centroid of the OSM footprint, +z = street, -z = Spree.
    /// </summary>
    public class House : BuildKit
    {
        public readonly int Index, Number, PlanHouse;
        readonly List<Vector2> P;
        public readonly Dictionary<string, Door> Doors = new Dictionary<string, Door>();
        public readonly HashSet<string> CustomFlats = new HashSet<string>();
        public bool Furnished;
        /// <summary>The level of Marcus and Avgu's flat 407 (west side, second row): -1 in the other houses.</summary>
        public int HomeLevel = -1;
        public const string HomeUnit = "407";

        // layout (metres, house-local)
        public const float CX = 1.4f;                                // corridor half-width
        public static readonly float[] RowZ = { 10.8f, 6.4f, -1.45f, -8.5f, -16f };  // row boundaries (row r between RowZ[r-1] and RowZ[r])
        public const float CorrEndUpper = -9.2f, CorrEndEG = -13.7f;
        public static readonly float[] DoorZ = { 0, 8.0f, 0.5f, -7.0f, -11.2f };   // corridor door centre per row (row 4: EG only)
        public static readonly Rect Lift = Rect.MinMaxRect(1.5f, 8.6f, 3.9f, 10.8f);   // enlarged: room for the whole group

        public House(Transform parent, List<Vector2> footprint, int index)
        {
            Index = index;
            Number = Site.Houses[index].number;
            PlanHouse = Site.Houses[index].planHouse;
            var o = Site.Houses[index].origin;
            var go = new GameObject("Alt-Stralau " + Number);
            go.transform.SetParent(parent, false);
            go.transform.position = Site.ToWorld(o.x, 0, o.y);
            go.transform.rotation = Site.Rotation;
            root = go.transform;
            P = footprint;
        }

        public Vector3 World(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));
        public Vector3 World(Vector3 local) => root.TransformPoint(local);

        static float Y(int level) => Site.LevelY(level);

        /// <summary>Flat number: storey + position 1..8, e.g. "407" on the 4.OG (EG "001"–"008"); the DG keeps 127/128/129 from the plans.</summary>
        public string Unit(int level, int pos) => level == Site.TopFloor ? $"1{27 + pos}" : $"{level}{pos:00}";
        public static int Pos(bool east, int row) => east ? row : 9 - row;
        public static string Key(int level, string unit) => $"{level}:{unit}";

        public void Build()
        {
            for (int l = 0; l <= Site.TopFloor; l++) Facade(l);
            RoofLevel();
            for (int l = -1; l <= Site.TopFloor; l++) Tower(l);
            for (int l = 0; l < Site.TopFloor; l++) Floor(l);
            DachGeschoss();
            Finish();
            Gameplay.Elevator.Build(root, "Alt-Stralau " + Number);
        }

        // =====================================================================================
        // shell
        // =====================================================================================
        Rect Bounds()
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in P) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.y); z1 = Mathf.Max(z1, p.y); }
            return Rect.MinMaxRect(x0 - 1, z0 - 1, x1 + 1, z1 + 1);
        }

        /// <summary>The lift shaft is open through every floor slab (not the roof), or the cabin would carry people into the concrete.</summary>
        public static readonly Rect ShaftHole = Rect.MinMaxRect(Lift.xMin, Lift.yMin, Lift.xMax, Lift.yMax + 0.05f);

        void Slab(MeshBuilder mb, Material top, float y, bool hole, bool ceiling = true, bool shaft = true)
        {
            var cells = hole ? (shaft ? Subtract(Bounds(), Site.StairHole, ShaftHole) : Subtract(Bounds(), Site.StairHole)) : new List<Rect> { Bounds() };
            foreach (var c in cells)
            {
                var piece = Clip(P, c);
                if (piece.Count < 3 || Mathf.Abs(Triangulator.SignedArea(piece)) < 0.01f) continue;
                mb.Polygon(top, piece, y, true, 0.5f);
                if (ceiling) mb.Polygon(Mats.PlasterInner, piece, y - 0.25f, false, 0.5f);
            }
        }

        public bool InFootprint(Vector2 p, float margin = 0.25f)
        {
            if (!Triangulator.PointInPolygon(p, P)) return false;
            foreach (var d in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                if (!Triangulator.PointInPolygon(p + d * margin, P)) return false;
            return true;
        }

        float ToShell(Vector2 from, Vector2 dir) => Triangulator.RayToPolygon(from, dir, P, 6f) - 0.1f;

        void Facade(int level)
        {
            float y0 = Y(level), y1 = Y(level + 1);
            bool eg = level == 0;
            int n = P.Count;
            bool home = level == HomeLevel;

            for (int i = 0; i < n; i++)
            {
                Vector2 a = P[i], b = P[(i + 1) % n];
                float len = (b - a).magnitude;
                Vector2 dir = (b - a) / len;
                Vector2 outward = new Vector2(dir.y, -dir.x);
                Vector2 mid = (a + b) * 0.5f;
                var windows = new List<Vector4>();
                var doors = new List<Vector4>();
                bool towerEast = mid.x > 3.5f && mid.x < 4.6f && mid.y > 11f;
                bool garden = Mathf.Abs(mid.y + 13.72f) < 0.1f && Mathf.Abs(mid.x) < 2f;
                bool towerNorth = mid.y > 15.5f;
                if (eg && towerEast) doors.Add(Opening(Mathf.InverseLerp(a.y, b.y, 11.75f) * len, 1.15f, y0, y0 + 2.4f));
                if (eg && garden) doors.Add(Opening(Vector2.Dot(new Vector2(0, mid.y) - a, dir), 1.3f, y0, y0 + 2.4f));

                if (len >= 1.5f)
                {
                    int count = Mathf.Max(1, Mathf.FloorToInt(len / 2.4f));
                    float bay = len / count;
                    float w = Mathf.Min(1.5f, bay - 0.6f);
                    for (int k = 0; k < count; k++)
                    {
                        float c = bay * (k + 0.5f);
                        bool clash = false;
                        foreach (var d in doors) if (Mathf.Abs(d.x - c) < (d.y + w) / 2 + 0.2f) clash = true;
                        if (clash) continue;
                        float sill = towerNorth ? 1.2f : (eg ? 0.85f : 0.3f);
                        float top = y0 + Mathf.Min(2.5f, y1 - y0 - 0.35f);
                        windows.Add(Opening(c, w, y0 + sill, top));
                    }
                }
                // flat 407: floor-to-ceiling glass in the living room and the door to the glass balcony
                var glazing = new List<(float u0, float u1, float g0, float g1, float balcony)>();
                if (home)
                    foreach (var gl in HomeGlazing)
                        if (OnSegment(gl.p0, a, b) && OnSegment(gl.p1, a, b))
                        {
                            float u0 = Vector2.Dot(gl.p0 - a, dir), u1 = Vector2.Dot(gl.p1 - a, dir);
                            float g0 = Mathf.Lerp(u0, u1, gl.gap0), g1 = Mathf.Lerp(u0, u1, gl.gap1);
                            glazing.Add((Mathf.Min(u0, u1), Mathf.Max(u0, u1), Mathf.Min(g0, g1), Mathf.Max(g0, g1), gl.balcony));
                        }
                foreach (var gz in glazing)
                {
                    windows.RemoveAll(o => o.x + o.y / 2 > gz.u0 - 0.2f && o.x - o.y / 2 < gz.u1 + 0.2f);
                    doors.Add(Opening((gz.u0 + gz.u1) / 2, gz.u1 - gz.u0, y0, y0 + 2.45f));
                }
                var all = new List<Vector4>(windows);
                all.AddRange(doors);
                WallWithOpenings(shell, Mats.Plaster, a, b, y0, y1, 0.3f, all);
                foreach (var gz in glazing) GlassFront(a, dir, outward, gz, y0);

                foreach (var o in windows)
                {
                    Vector2 c = a + dir * o.x;
                    Vector2 h = dir * (o.y / 2);
                    shell.Wall(Mats.Glass, c - h, c + h, o.z, o.w, 0.04f);
                    deco.Wall(Mats.Anthracite, c - h - outward * 0.12f, c + h - outward * 0.12f, o.z - 0.06f, o.z, 0.08f);
                    deco.Wall(Mats.Anthracite, c - h - outward * 0.12f, c + h - outward * 0.12f, o.w, o.w + 0.06f, 0.08f);
                    deco.Wall(Mats.Anthracite, c - h, c - h + dir * 0.06f, o.z, o.w, 0.12f);
                    deco.Wall(Mats.Anthracite, c + h - dir * 0.06f, c + h, o.z, o.w, 0.12f);
                    deco.Wall(Mats.PaintWhite, c - h - outward * 0.2f, c + h - outward * 0.2f, o.z - 0.03f, o.z, 0.15f);
                    // french balcony rail on the upper floors
                    if (!eg && o.z - y0 < 0.5f) deco.Wall(Mats.Anthracite, c - h + outward * 0.2f, c + h + outward * 0.2f, y0 + 0.95f, y0 + 1.0f, 0.04f);
                }

                if (eg) deco.Wall(Mats.Anthracite, a + outward * 0.17f, b + outward * 0.17f, Site.GroundY - 0.3f, Site.GroundY + 0.45f, 0.06f);
                deco.Wall(Mats.ConcreteDark, a + outward * 0.16f, b + outward * 0.16f, y0 - 0.12f, y0 + 0.05f, 0.04f);

                // balconies with glass balustrades on the Spree side, upper floors
                if (!eg && outward.y < -0.6f && len > 3.2f)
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

                if (eg && towerEast)
                {
                    float t = Mathf.InverseLerp(a.y, b.y, 11.75f) * len;
                    Vector2 c = a + dir * t;
                    var d = AddDoor(c - dir * 0.55f, dir, y0, 1.1f, "front door", Mats.Glass, 2.4f, -100f);
                    d.Toggle();   // left open, the residents ran
                    float yaw = -Mathf.Atan2(outward.y, outward.x) * Mathf.Rad2Deg + 90f;
                    Vector2 sp = c + dir * 1.25f + outward * 0.2f;
                    Text(Number.ToString(), new Vector3(sp.x, y0 + 2.75f, sp.y), yaw + 180f, 0.09f, new Color(0.15f, 0.15f, 0.15f));
                    Text("Alt-Stralau", new Vector3(sp.x, y0 + 2.45f, sp.y), yaw + 180f, 0.035f, new Color(0.15f, 0.15f, 0.15f));
                    // canopy
                    Vector2 c0 = c - dir * 1.0f, c1 = c + dir * 1.0f;
                    shell.Wall(Mats.Anthracite, c0 + outward * 0.75f, c1 + outward * 0.75f, y0 + 2.5f, y0 + 2.62f, 1.5f);
                }
                if (eg && garden)
                {
                    var d = AddDoor(new Vector2(-0.65f, mid.y), Vector2.right, y0, 1.3f, "garden door", Mats.Glass, 2.4f, 95f);
                    d.transform.parent.name = $"Door garden H{Number}";
                }
            }

            Slab(shell, level == 0 ? Mats.Tiles : Mats.Parquet, y0, true, true);
        }

        void RoofLevel()
        {
            float top = Y(Site.Roof);
            Slab(shell, Mats.Roof, top, true, true, false);
            for (int i = 0; i < P.Count; i++)
                shell.Wall(Mats.Plaster, P[i], P[(i + 1) % P.Count], top, top + 1.0f, 0.3f);
            // stair housing on the roof
            var t = Site.Tower;
            float h = top + 2.7f;
            float x0 = -2.3f, x1 = 4.05f, z0 = 10.9f, z1 = 15.7f;
            WallX(shell, Mats.Plaster, z0, x0, x1, top, h, 0.25f);
            WallX(shell, Mats.Plaster, z1, x0, x1, top, h, 0.25f);
            WallZ(shell, Mats.Plaster, x0, z0, z1, top, h, 0.25f);
            WallZ(shell, Mats.Plaster, x1, z0, z1, top, h, 0.25f, (11.7f, 1.0f, 2.15f));
            shell.Box(Mats.Roof, new Vector3(x0 - 0.3f, h, z0 - 0.3f), new Vector3(x1 + 0.3f, h + 0.25f, z1 + 0.3f));
            var d = AddDoor(new Vector2(x1, 11.2f), Vector2.up, top, 1.0f, "roof door", Mats.Metal, 2.15f, 95f);
            d.transform.parent.name = $"Door roof H{Number}";
            _ = t;
            // lift overrun on the roof
            shell.Box(Mats.Plaster, new Vector3(Lift.xMin - 0.1f, top, Lift.yMin - 0.1f), new Vector3(Lift.xMax + 0.1f, top + 1.3f, Lift.yMax + 0.1f));
            // plant and solar panels
            shell.Box(Mats.Metal, new Vector3(5f, top, -6f), new Vector3(7.5f, top + 1.4f, -3.5f));
            for (int k = 0; k < 4; k++)
                deco.Box(Mats.Colored(new Color(0.1f, 0.13f, 0.22f), 0.8f), new Vector3(-9f, top + 0.5f, -10f + k * 2.2f), new Vector3(-4f, top + 0.6f, -8.6f + k * 2.2f));
        }

        // =====================================================================================
        // stair tower and lift, all levels
        // =====================================================================================
        void Tower(int level)
        {
            float y0 = Y(level), h = Site.StoreyH(level), y1 = y0 + h;
            bool under = level < 0;
            var wm = under ? Mats.Concrete : Mats.PlasterInner;

            if (!under)
            {
                // south wall of the tower (towards the flats) left and right of the corridor
                inner.Wall(wm, new Vector2(-2.66f, 10.8f), new Vector2(-CX, 10.8f), y0, y1 - 0.25f, 0.16f);
                WallX(inner, wm, 10.8f, CX, 3.91f, y0, y1 - 0.25f, 0.16f, (2.65f, 1.3f, 2.1f));   // lift doors (Elevator.cs)
                // steel frame around the lift doors
                deco.Box(Mats.Metal, new Vector3(1.92f, y0, 10.86f), new Vector3(2.0f, y0 + 2.18f, 10.91f));
                deco.Box(Mats.Metal, new Vector3(3.3f, y0, 10.86f), new Vector3(3.38f, y0 + 2.18f, 10.91f));
                deco.Box(Mats.Metal, new Vector3(1.92f, y0 + 2.1f, 10.86f), new Vector3(3.38f, y0 + 2.18f, 10.91f));
                Text(Site.FloorName(level), new Vector3(-1.9f, y0 + 2.2f, 10.9f), 180f, 0.03f, new Color(0.1f, 0.1f, 0.1f));
            }

            if (level < Site.Roof)
            {
                // lift shaft, Keller to DG
                inner.Wall(wm, new Vector2(Lift.xMin, Lift.yMin), new Vector2(Lift.xMax, Lift.yMin), y0, y1, 0.15f);
                inner.Wall(wm, new Vector2(Lift.xMin, Lift.yMin), new Vector2(Lift.xMin, Lift.yMax), y0, y1, 0.15f);
                inner.Wall(wm, new Vector2(Lift.xMax, Lift.yMin), new Vector2(Lift.xMax, Lift.yMax), y0, y1, 0.15f);
                if (level == -1) inner.Box(Mats.Concrete, new Vector3(Lift.xMin, y0 - 0.6f, Lift.yMin), new Vector3(Lift.xMax, y0 - 0.3f, Lift.yMax));
            }

            // emergency light per landing
            PointLight("Emergency light", new Vector3(0.2f, y0 + 2.2f, 12f), 6.5f, under ? 0.35f : 0.28f, new Color(0.85f, 1f, 0.9f));
            deco.Box(Mats.ExitSign, new Vector3(-0.2f, y0 + 2.3f, 10.9f), new Vector3(0.5f, y0 + 2.45f, 10.95f));

            // railing where the landing borders the opening down to the mid landing below
            if (level >= 0)
            {
                deco.Wall(Mats.Metal, new Vector2(1.4f, 12.42f), new Vector2(3.95f, 12.42f), y0 + 0.95f, y0 + 1.0f, 0.05f);
                inner.Wall(Mats.BalconyGlass, new Vector2(1.4f, 12.42f), new Vector2(3.95f, 12.42f), y0, y0 + 0.95f, 0.03f);
            }

            if (level >= Site.Roof) return;
            // switchback stairs, 2 × 8 steps (flights along x, landing lane on the south side)
            const int steps = 8;
            float rise = h / (2 * steps), run = 0.3f;
            var sm = under ? Mats.Concrete : Mats.ConcreteDark;
            for (int i = 0; i < steps; i++)
            {
                float x0 = -1.0f + i * run, top = y0 + (i + 1) * rise;
                inner.Box(sm, new Vector3(x0, top - 0.3f, 12.42f), new Vector3(x0 + run + 0.01f, top, 13.86f));
            }
            inner.Box(sm, new Vector3(1.4f, y0 + h / 2 - 0.25f, 12.42f), new Vector3(4.0f, y0 + h / 2, 15.45f));
            for (int i = 0; i < steps; i++)
            {
                float x1 = 1.4f - i * run, top = y0 + h / 2 + (i + 1) * rise;
                inner.Box(sm, new Vector3(x1 - run - 0.01f, top - 0.3f, 13.94f), new Vector3(x1, top, 15.45f));
            }
            inner.Wall(wm, new Vector2(-1.0f, 13.9f), new Vector2(1.4f, 13.9f), y0 - 0.3f, y1 - 0.3f, 0.08f);
            deco.Wall(Mats.Metal, new Vector2(-1.0f, 13.84f), new Vector2(1.4f, 13.84f), y0 + 0.9f + h / 4, y0 + 0.95f + h / 4, 0.04f);
        }

        // =====================================================================================
        // regular floors EG–4.OG
        // =====================================================================================
        void Floor(int level)
        {
            float y0 = Y(level), y1 = Y(level + 1) - 0.25f;
            bool eg = level == 0;
            var m = Mats.PlasterInner;
            const float th = 0.14f, dh = 2.1f, dw = 0.95f;
            float corrEnd = eg ? CorrEndEG : CorrEndUpper;

            // corridor walls with flat doors (rows 1–3, row 4 on the EG)
            var eastDoors = new List<(float, float, float)>();
            var westDoors = new List<(float, float, float)>();
            for (int r = 1; r <= (eg ? 4 : 3); r++)
            {
                eastDoors.Add((DoorZ[r], dw, dh));
                westDoors.Add((DoorZ[r], dw, dh));
            }
            WallZ(inner, m, CX, corrEnd, 10.8f, y0, y1, th, eastDoors.ToArray());
            WallZ(inner, m, -CX, corrEnd, 10.8f, y0, y1, th, westDoors.ToArray());

            // party walls between the rows, out to the facade
            for (int r = 1; r <= 3; r++)
            {
                float z = RowZ[r];
                inner.Wall(m, new Vector2(CX, z), new Vector2(CX + ToShell(new Vector2(CX, z), Vector2.right), z), y0, y1, 0.2f);
                inner.Wall(m, new Vector2(-CX, z), new Vector2(-CX - ToShell(new Vector2(-CX, z), Vector2.left), z), y0, y1, 0.2f);
            }
            if (!eg)
            {
                // the corridor ends here; row-4 flats are entered through the end wall, split at x = 0
                WallX(inner, m, CorrEndUpper, -CX, CX, y0, y1, th, (-0.72f, 0.9f, dh), (0.72f, 0.9f, dh));
                inner.Wall(m, new Vector2(0, CorrEndUpper), new Vector2(0, CorrEndUpper - ToShell(new Vector2(0, CorrEndUpper), Vector2.down)), y0, y1, 0.2f);
            }
            deco.Box(Mats.PaintWhite, new Vector3(-0.3f, y1 - 0.05f, 2.5f), new Vector3(0.3f, y1, 3.1f));
            deco.Box(Mats.PaintWhite, new Vector3(-0.3f, y1 - 0.05f, -5.5f), new Vector3(0.3f, y1, -4.9f));

            for (int side = 0; side < 2; side++)
            {
                bool east = side == 0;
                for (int row = 1; row <= 4; row++)
                {
                    int pos = Pos(east, row);
                    string unit = Unit(level, pos);
                    Door door;
                    Vector3 labelPos;
                    float labelYaw;
                    float s = east ? 1 : -1;
                    if (row <= 3 || eg)
                    {
                        float zc = DoorZ[row];
                        door = AddDoor(new Vector2(s * CX, zc - dw / 2), Vector2.up, y0, dw, $"flat {unit}", Mats.DoorWood, dh, east ? 95f : -95f);
                        labelPos = new Vector3(s * (CX - 0.09f), y0 + 1.6f, zc + 0.75f);
                        labelYaw = east ? 90f : -90f;
                    }
                    else
                    {
                        float xc = s * 0.72f;
                        door = AddDoor(new Vector2(xc - 0.45f, CorrEndUpper), Vector2.right, y0, 0.9f, $"flat {unit}", Mats.DoorWood, dh, 95f);
                        labelPos = new Vector3(xc, y0 + 2.25f, CorrEndUpper + 0.09f);
                        labelYaw = 180f;
                    }
                    door.transform.parent.name = $"Door H{Number} {Site.FloorName(level)} {unit}";
                    Lock(door, $"Flat {unit} is locked. You knock. Nothing.");
                    Doors[Key(level, unit)] = door;
                    Text(unit, labelPos, labelYaw, 0.016f, new Color(0.15f, 0.15f, 0.15f));
                    if (Furnished && !CustomFlats.Contains(Key(level, unit))) FurnishFlat(east, row, y0, level);
                }
            }
            if (eg && Furnished) Mailboxes(y0);
            if (level == HomeLevel) HomeWalls(y0, y1);
        }

        // =====================================================================================
        // flat 407 (west side, row 2): hall, bathroom, bedroom, big living room with open kitchen,
        // storage room, a glass balcony and a glass front towards the Spree. About 68 m².
        // =====================================================================================
        static readonly (Vector2 p0, Vector2 p1, float gap0, float gap1, float balcony)[] HomeGlazing =
        {
            (new Vector2(-10.56f, 6.15f), new Vector2(-13.47f, 3.52f), 0f, 0f, 0f),         // living room: floor-to-ceiling glass
            (new Vector2(-13.48f, 3.10f), new Vector2(-11.74f, 1.21f), 0.6f, 0.94f, 0f),    // glass with the open balcony door; the balcony is the same as on every other flat
        };

        static bool OnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float t = Vector2.Dot(p - a, d) / d.sqrMagnitude;
            return t > -0.01f && t < 1.01f && (a + d * t - p).magnitude < 0.08f;
        }

        void GlassFront(Vector2 a, Vector2 dir, Vector2 outward, (float u0, float u1, float g0, float g1, float balcony) gz, float y0)
        {
            float top = y0 + 2.45f;
            // panes with slim frames; the open sliding door leaves a gap to walk through
            var panes = new List<(float, float)>();
            if (gz.g1 > gz.g0) { panes.Add((gz.u0, gz.g0)); panes.Add((gz.g1, gz.u1)); } else panes.Add((gz.u0, gz.u1));
            foreach (var (p0, p1) in panes)
            {
                if (p1 - p0 < 0.05f) continue;
                shell.Wall(Mats.Glass, a + dir * p0, a + dir * p1, y0 + 0.02f, top, 0.04f);
                int mull = Mathf.Max(1, Mathf.RoundToInt((p1 - p0) / 1.2f));
                for (int k = 0; k <= mull; k++)
                {
                    float u = Mathf.Lerp(p0, p1, k / (float)mull);
                    deco.Wall(Mats.Anthracite, a + dir * (u - 0.03f), a + dir * (u + 0.03f), y0, top, 0.08f);
                }
            }
            deco.Wall(Mats.Anthracite, a + dir * gz.u0, a + dir * gz.u1, top, top + 0.06f, 0.1f);
            deco.Wall(Mats.Anthracite, a + dir * gz.u0, a + dir * gz.u1, y0, y0 + 0.03f, 0.1f);
            if (gz.balcony <= 0) return;
            // concrete floor, glass all round
            Vector2 b0 = a + dir * gz.u0 + outward * 0.15f, b1 = a + dir * gz.u1 + outward * 0.15f, o = outward * gz.balcony;
            var slab = new List<Vector2> { b0, b1, b1 + o, b0 + o };
            if (Triangulator.SignedArea(slab) < 0) slab.Reverse();
            shell.Polygon(Mats.Concrete, slab, y0 - 0.02f, true, 0.5f);
            shell.Polygon(Mats.Concrete, slab, y0 - 0.24f, false, 0.5f);
            shell.Wall(Mats.ConcreteDark, b0 + o, b1 + o, y0 - 0.24f, y0 - 0.02f, 0.08f);
            shell.Wall(Mats.ConcreteDark, b0, b0 + o, y0 - 0.24f, y0 - 0.02f, 0.08f);
            shell.Wall(Mats.ConcreteDark, b1, b1 + o, y0 - 0.24f, y0 - 0.02f, 0.08f);
            foreach (var (p, q) in new[] { (b0 + o, b1 + o), (b0, b0 + o), (b1, b1 + o) })
            {
                shell.Wall(Mats.BalconyGlass, p, q, y0, y0 + 1.1f, 0.03f);
                shell.Wall(Mats.Metal, p, q, y0 + 1.1f, y0 + 1.15f, 0.05f);
            }
        }

        void HomeWalls(float y0, float y1)
        {
            var m = Mats.PlasterInner;
            const float th = 0.1f, dh = 2.05f;
            WallX(inner, m, 4.2f, -4.0f, -CX, y0, y1, th, (-2.0f, 0.7f, dh));                 // hall | storage room + kitchen
            WallZ(inner, m, -2.6f, 4.2f, RowZ[1], y0, y1, th);                                  // storage room | kitchen
            WallZ(inner, m, -4.0f, RowZ[2], 4.2f, y0, y1, th, (0.5f, 0.8f, dh), (2.6f, 1.1f, 2.1f));   // hall | bedroom, opening to the living room
            WallX(inner, m, -0.15f, -4.0f, -CX, y0, y1, th, (-3.2f, 0.75f, dh));              // bathroom | hall
            float toFacade = ToShell(new Vector2(-4.0f, 1.0f), Vector2.left);
            WallX(inner, m, 1.0f, -4.0f - toFacade, -4.0f, y0, y1, th);                          // bedroom | living room
            var bed = AddDoor(new Vector2(-4.0f, 0.1f), Vector2.up, y0, 0.8f, "bedroom", Mats.DoorWood, dh, -95f);
            var bath = AddDoor(new Vector2(-3.575f, -0.15f), Vector2.right, y0, 0.75f, "bathroom", Mats.DoorWood, dh, 95f);
            var store = AddDoor(new Vector2(-2.35f, 4.2f), Vector2.right, y0, 0.7f, "storage room", Mats.DoorWood, dh, -95f);
            bed.Toggle(); bath.Toggle();
            store.transform.parent.name = "Door 407 storage";
            // bathroom tiles and fittings
            inner.Box(Mats.Tiles, new Vector3(-3.95f, y0, -1.4f), new Vector3(-1.45f, y0 + 0.01f, -0.2f));
            inner.Box(Mats.PaintWhite, new Vector3(-3.95f, y0, -1.4f), new Vector3(-3.05f, y0 + 0.55f, -0.65f));     // bath
            inner.Box(Mats.PaintWhite, new Vector3(-1.85f, y0, -1.4f), new Vector3(-1.5f, y0 + 0.45f, -0.9f));       // toilet
            inner.Box(Mats.PaintWhite, new Vector3(-2.75f, y0 + 0.8f, -1.4f), new Vector3(-2.2f, y0 + 0.9f, -1.0f)); // basin
            deco.Box(Mats.Glass, new Vector3(-2.75f, y0 + 1.2f, -1.42f), new Vector3(-2.2f, y0 + 1.8f, -1.4f));    // mirror
            // storage room shelves
            inner.Box(Mats.Wood, new Vector3(-2.55f, y0, 5.9f), new Vector3(-1.5f, y0 + 1.9f, 6.3f));
        }

        void Mailboxes(float y0)
        {
            deco.Box(Mats.Anthracite, new Vector3(CX - 0.25f, y0 + 0.9f, 4.0f), new Vector3(CX - 0.07f, y0 + 1.7f, 6.0f));
        }

        // =====================================================================================
        // Dachgeschoss: 127 west, 129 east, 128 at the Spree end
        // =====================================================================================
        void DachGeschoss()
        {
            int level = Site.TopFloor;
            float y0 = Y(level), y1 = Y(level + 1) - 0.25f;
            var m = Mats.PlasterInner;
            const float dh = 2.1f;
            float zEnd = RowZ[2];
            WallZ(inner, m, CX, zEnd, 10.8f, y0, y1, 0.14f, (3.0f, 0.95f, dh));
            WallZ(inner, m, -CX, zEnd, 10.8f, y0, y1, 0.14f, (3.0f, 0.95f, dh));
            float east = ToShell(new Vector2(CX, zEnd), Vector2.right), west = ToShell(new Vector2(-CX, zEnd), Vector2.left);
            WallX(inner, m, zEnd, -CX - west, CX + east, y0, y1, 0.2f, (0f, 1.0f, dh));

            var d127 = AddDoor(new Vector2(-CX, 3.0f - 0.475f), Vector2.up, y0, 0.95f, "flat 127", Mats.DoorWood, dh, -95f);
            var d129 = AddDoor(new Vector2(CX, 3.0f - 0.475f), Vector2.up, y0, 0.95f, "flat 129", Mats.DoorWood, dh, 95f);
            var d128 = AddDoor(new Vector2(-0.5f, zEnd), Vector2.right, y0, 1.0f, "flat 128", Mats.DoorWood, dh, 95f);
            foreach (var (d, u) in new[] { (d127, "127"), (d128, "128"), (d129, "129") })
            {
                d.transform.parent.name = $"Door H{Number} DG {u}";
                Lock(d, $"Flat {u} is locked.");
                Doors[Key(level, u)] = d;
            }
            Text("127", new Vector3(-CX + 0.09f, y0 + 1.6f, 3.75f), -90f, 0.016f, new Color(0.15f, 0.15f, 0.15f));
            Text("129", new Vector3(CX - 0.09f, y0 + 1.6f, 3.75f), 90f, 0.016f, new Color(0.15f, 0.15f, 0.15f));
            Text("128", new Vector3(0, y0 + 2.25f, zEnd + 0.11f), 180f, 0.016f, new Color(0.15f, 0.15f, 0.15f));
            if (Furnished)
            {
                if (!CustomFlats.Contains(Key(level, "127"))) FurnishFlat(false, 2, y0, level);
                if (!CustomFlats.Contains(Key(level, "129"))) FurnishFlat(true, 2, y0, level);
            }
        }

        // =====================================================================================
        // furniture
        // =====================================================================================
        public static Vector2 RowCentre(bool east, int row)
        {
            float z = row switch { 1 => 8.4f, 2 => 2.5f, 3 => -5.0f, _ => -12.2f };
            return new Vector2(east ? 6.2f : -6.2f, z);
        }

        public void Furn(Material m, Vector2 c, Vector2 size, float y0, float h, float yOff = 0)
        {
            Vector2 a = c - size / 2, b = c + size / 2;
            if (!InFootprint(a) || !InFootprint(b) || !InFootprint(new Vector2(a.x, b.y)) || !InFootprint(new Vector2(b.x, a.y))) return;
            // keep the lift shaft clear (it was enlarged; the row-1 dining tables used to stick into it)
            if (a.x < Lift.xMax + 0.1f && b.x > Lift.xMin - 0.1f && a.y < Lift.yMax + 0.1f && b.y > Lift.yMin - 0.1f)
            {
                if (c.y < Lift.center.y) { float dz = b.y - (Lift.yMin - 0.12f); a.y -= dz; b.y -= dz; }
                else return;
            }
            inner.Box(m, new Vector3(a.x, y0 + yOff, a.y), new Vector3(b.x, y0 + yOff + h, b.y));
        }

        public void FurnDeco(Material m, Vector3 min, Vector3 max) => deco.Box(m, min, max);
        public void FurnSolid(Material m, Vector3 min, Vector3 max) => inner.Box(m, min, max);

        public static (float lo, float hi) RowBand(int row) => (RowZ[row], row == 1 ? 10.6f : RowZ[row - 1]);

        public void FurnishFlat(bool east, int row, float y0, int level)
        {
            var rng = new System.Random(level * 17 + row * 5 + (east ? 1 : 0) + Number * 31);
            Color[] sofa = { new Color(0.35f, 0.38f, 0.42f), new Color(0.55f, 0.25f, 0.2f), new Color(0.2f, 0.32f, 0.28f), new Color(0.6f, 0.55f, 0.45f), new Color(0.42f, 0.3f, 0.5f) };
            var sofaM = Mats.Fabric(sofa[rng.Next(sofa.Length)]);
            float s = east ? 1 : -1;
            var (lo, hi) = RowBand(row);
            if (row == 4) lo = -13.2f;
            float inward = row == 4 ? -1 : 1;
            float kz = row == 4 ? hi - 0.45f : lo + 0.45f;
            float mid = (lo + hi) / 2;
            // kitchen run against the party wall, dining table in front of it
            Furn(Mats.PaintWhite, new Vector2(s * 3.7f, kz), new Vector2(2.4f, 0.65f), y0, 0.9f);
            Furn(Mats.Anthracite, new Vector2(s * 3.7f, kz), new Vector2(2.44f, 0.68f), y0, 0.04f, 0.9f);
            Furn(Mats.PaintWhite, new Vector2(s * 5.3f, kz), new Vector2(0.7f, 0.68f), y0, 1.9f);       // fridge
            Furn(Mats.Wood, new Vector2(s * 3.6f, kz + inward * 1.7f), new Vector2(1.4f, 0.9f), y0, 0.75f);
            // living corner towards the facade
            float lz = row == 1 ? 8.3f : mid + inward * 0.8f;
            Furn(sofaM, new Vector2(s * 8.2f, lz), new Vector2(0.9f, 2.2f), y0, 0.8f);
            Furn(Mats.Wood, new Vector2(s * 7.0f, lz), new Vector2(0.6f, 1.1f), y0, 0.42f);
            Furn(Mats.Wood, new Vector2(s * 5.6f, lz), new Vector2(0.45f, 1.6f), y0, 0.5f);
            Furn(Mats.Black, new Vector2(s * 5.6f, lz), new Vector2(0.1f, 1.3f), y0, 0.7f, 0.5f);
            // bed + wardrobe in the far part of the row (rows 2–4)
            if (row > 1)
            {
                float bz = row == 4 ? lo + 1.3f : hi - 1.3f;
                Furn(Mats.Fabric(new Color(0.75f, 0.74f, 0.7f)), new Vector2(s * 7.0f, bz), new Vector2(2.0f, 1.6f), y0, 0.5f);
                Furn(Mats.Wood, new Vector2(s * 4.0f, bz + (row == 4 ? -0.4f : 0.4f)), new Vector2(1.6f, 0.6f), y0, 2.0f);
            }
            if (rng.NextDouble() < 0.5)
                Furn(Mats.Fabric(new Color(0.3f, 0.2f, 0.15f)), new Vector2(s * 6.2f, kz + inward * 1.2f), new Vector2(0.6f, 0.4f), y0, 0.65f);   // suitcase
            Furn(Mats.Leaves(rng.Next(3)), new Vector2(s * 9.0f, lz + 1.7f), new Vector2(0.45f, 0.45f), y0, 1.1f);
        }
    }
}
