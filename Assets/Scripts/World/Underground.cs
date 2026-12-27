using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Everything below ground (plans E1.1 / E1.2 Untergeschoss):
    ///  · Keller (-1) of Alt-Stralau 13 with the tenants' storage cages, TE numbers 087–129
    ///  · a small cellar lobby under the stair towers of no. 14 and 15
    ///  · one "Schleuse" (fire lock) per house, ramping down into the shared car park
    ///  · Tiefgarage (-2) under the forecourt of all three houses with Doppelparker car lifts,
    ///    the way in down the ramp next to no. 13 and the way out up the ramp next to no. 15
    ///  · the paved forecourt slab on top of it all
    /// Local frame = frame of house 13.
    /// </summary>
    public class Underground : BuildKit
    {
        readonly List<Vector2> P;     // footprint of house 13 (same shape for every house)
        public Vector3 CageBoxLocal;

        public Underground(Transform parent, List<Vector2> footprint)
        {
            var go = new GameObject("Underground");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Site.Rotation;
            root = go.transform;
            P = footprint;
        }

        static float G => Site.GroundY;
        static float YK => Site.LevelY(-1);
        static float YG => Site.LevelY(-2);

        public void Build()
        {
            Forecourt();
            SiteGrounds.Build(root, shell, deco, P);
            Cellar13();
            for (int i = 1; i < Site.Houses.Length; i++) TowerCellar(i);
            for (int i = 0; i < Site.Houses.Length; i++) Schleuse(i);
            Garage();
            BikeRoom();
            foreach (var r in Site.Ramps) Ramp(r.name, r.lane, r.topX, r.bottomX, r.turn);
            Finish();
        }

        // =====================================================================================
        void Forecourt()
        {
            var holes = new List<Rect>();
            foreach (var r in Site.Ramps) holes.Add(r.lane);
            foreach (var h in Site.Houses) holes.Add(Site.Offset(Site.StairHole, h.origin));
            foreach (var h in Site.Houses) holes.Add(Site.Offset(House.ShaftHole, h.origin));
            foreach (var r in Subtract(Site.Slab, holes.ToArray()))
            {
                shell.Box(Mats.Concrete, new Vector3(r.xMin, G - 0.35f, r.yMin), new Vector3(r.xMax, G - 0.06f, r.yMax), 0.5f);
                shell.Box(Mats.Sidewalk, new Vector3(r.xMin, G - 0.06f, r.yMin), new Vector3(r.xMax, G - 0.03f, r.yMax), 0.5f, true, false);
            }
            // a few planters and bike stands on the forecourt
            for (int i = 0; i < 3; i++)
            {
                float ox = Site.Houses[i].origin.x;
                shell.Box(Mats.ConcreteDark, new Vector3(ox + 6f, G, 17.5f), new Vector3(ox + 9f, G + 0.5f, 18.5f));
                deco.Box(Mats.Leaves(i), new Vector3(ox + 6.1f, G + 0.5f, 17.6f), new Vector3(ox + 8.9f, G + 0.9f, 18.4f));
                for (int k = 0; k < 5; k++)
                    deco.Box(Mats.Metal, new Vector3(ox + 10f + k * 0.8f, G, 17.9f), new Vector3(ox + 10.05f + k * 0.8f, G + 0.8f, 18.6f));
            }
        }

        // =====================================================================================
        // Keller of Alt-Stralau 13
        // =====================================================================================
        void Cellar13()
        {
            float y0 = YK, top = G - 0.03f;
            var m = Mats.Concrete;
            // outer walls along the footprint, with the Schleuse door in the tower's north face
            for (int i = 0; i < P.Count; i++)
            {
                Vector2 a = P[i], b = P[(i + 1) % P.Count];
                var mid = (a + b) * 0.5f;
                var openings = new List<Vector4>();
                if (mid.y > 15.5f && mid.x > -3f && mid.x < 5f)
                {
                    Vector2 dir = (b - a).normalized;
                    float t = Vector2.Dot(new Vector2(-1.65f, 15.9f) - a, dir);
                    openings.Add(Opening(t, 1.6f, y0, y0 + 2.2f));
                }
                WallWithOpenings(inner, m, a, b, y0, top, 0.3f, openings);
            }
            inner.Polygon(Mats.Concrete, P, y0, true, 0.5f);
            inner.Polygon(Mats.Concrete, P, y0 - 0.25f, false, 0.5f);
            SchleuseDoor(new Vector2(-1.65f, 15.9f), "Schleuse");

            // tower south wall with the cellar door
            WallX(inner, m, 10.8f, -2.66f, 3.91f, y0, top, 0.2f, (0f, 1.2f, 2.1f), (2.65f, 1.3f, 2.1f));
            var kd = AddDoor(new Vector2(-0.6f, 10.8f), Vector2.right, y0, 1.2f, "cellar door", Mats.Metal, 2.1f, -95f);
            kd.transform.parent.name = "Door cellar H13";
            kd.Toggle();
            Text("KELLER", new Vector3(0f, y0 + 2.3f, 10.92f), 180f, 0.04f, new Color(0.9f, 0.9f, 0.9f));
            Text("TIEFGARAGE", new Vector3(-1.65f, y0 + 2.3f, 15.6f), 0f, 0.03f, new Color(0.95f, 0.8f, 0.1f));

            // cage runs: (front start, front end, depth direction, count)
            var runs = new List<(Vector2 a, Vector2 b, Vector2 depth, int count)>
            {
                (new Vector2(1.4f, 8.7f), new Vector2(1.4f, -0.7f), Vector2.right, 7),     // the lift shaft takes the first metres
                (new Vector2(-1.4f, 10.4f), new Vector2(-1.4f, -0.7f), Vector2.left, 7),
                (new Vector2(1.4f, -2.2f), new Vector2(1.4f, -12.6f), Vector2.right, 7),
                (new Vector2(-1.4f, -2.2f), new Vector2(-1.4f, -12.6f), Vector2.left, 7),
                (new Vector2(3.6f, -0.7f), new Vector2(8.6f, -0.7f), Vector2.up, 4),
                (new Vector2(3.6f, -2.2f), new Vector2(8.6f, -2.2f), Vector2.down, 4),
                (new Vector2(-3.6f, -0.7f), new Vector2(-8.6f, -0.7f), Vector2.up, 4),
                (new Vector2(-3.6f, -2.2f), new Vector2(-8.6f, -2.2f), Vector2.down, 4),
            };
            int nr = 87;
            var rng = new System.Random(87);
            foreach (var run in runs)
            {
                Vector2 dir = (run.b - run.a).normalized;
                float w = (run.b - run.a).magnitude / run.count;
                for (int k = 0; k < run.count; k++)
                {
                    Vector2 fa = run.a + dir * (k * w), fb = fa + dir * w;
                    string label = nr <= 129 ? nr.ToString("000") : "HM";
                    Cage(fa, fb, run.depth, label, rng);
                    nr++;
                }
            }
            // end walls of the cross aisle and the corridor
            inner.Wall(m, new Vector2(8.8f, -0.7f), new Vector2(8.8f, -2.2f), y0, top, 0.25f);
            inner.Wall(m, new Vector2(-8.8f, -0.7f), new Vector2(-8.8f, -2.2f), y0, top, 0.25f);
            inner.Wall(m, new Vector2(-1.4f, -12.6f), new Vector2(1.4f, -12.6f), y0, top, 0.25f);
            Text("Waschküche · Hausanschluss: nur Hausmeister", new Vector3(0f, y0 + 1.6f, -12.45f), 180f, 0.02f, new Color(0.9f, 0.9f, 0.9f));
            for (int i = 0; i < 4; i++)
                PointLight("Emergency light", new Vector3(0, y0 + 2.0f, 8f - i * 6.5f), 7f, 0.3f, new Color(0.85f, 1f, 0.9f));
        }

        void Cage(Vector2 fa, Vector2 fb, Vector2 depth, string label, System.Random rng)
        {
            float y0 = YK;
            const float D = 2.2f, H = 2.12f;
            var mesh = Mats.Mesh;
            Vector2 along = (fb - fa).normalized;
            float w = (fb - fa).magnitude;
            Vector2 ba = fa + depth * D, bb = fb + depth * D;
            inner.Wall(mesh, ba, bb, y0, H + y0, 0.03f);
            inner.Wall(mesh, fa, ba, y0, H + y0, 0.03f);
            inner.Wall(mesh, fb, bb, y0, H + y0, 0.03f);
            const float dw = 0.8f;
            WallWithOpenings(inner, mesh, fa, fb, y0, y0 + H, 0.03f, new[] { Opening(0.12f + dw / 2, dw, y0, y0 + 1.95f) });
            float open = Vector2.Dot(new Vector2(along.y, -along.x), depth) > 0 ? 95f : -95f;
            var door = AddDoor(fa + along * 0.12f, along, y0, dw, $"cage {label}", mesh, 1.93f, open);
            door.transform.parent.name = $"Door cage {label}";
            Vector2 mid = (fa + fb) * 0.5f;
            float yaw = Mathf.Atan2(depth.x, depth.y) * Mathf.Rad2Deg;
            Vector2 lp0 = fa + along * Mathf.Max(0.12f + dw + 0.25f, w - 0.25f) - depth * 0.04f;
            Text(label, new Vector3(lp0.x, y0 + 1.55f, lp0.y), yaw, 0.02f, Color.white);

            Vector2 c = mid + depth * (D / 2);
            if (label == "128")
            {
                door.Jammed = true;
                door.LockedMessage = "Cage 128 · KRÜGER. A 4-digit combination padlock holds the door shut.";
                Vector2 lp = fa + along * (0.12f + dw + 0.08f) - depth * 0.06f;
                AddPadlock(door, new Vector3(lp.x, y0 + 1.05f, lp.y));
                Vector2 bp = mid + depth * (D - 0.6f);
                CageBoxLocal = new Vector3(bp.x, y0, bp.y);
                Prop("Boat box", new Vector3(bp.x - 0.4f, y0, bp.y - 0.3f), new Vector3(bp.x + 0.4f, y0 + 0.5f, bp.y + 0.3f), Mats.HullRed, "Open the metal box", () =>
                {
                    var gm = GameManager.I;
                    if (gm.Has("boatkey")) { gm.Toast("Empty now. Just a tide table and an old sandwich."); return; }
                    gm.Give("boatkey", "Boat key SPREEPERLE");
                    gm.Give("lifejacket", "Life jacket");
                    gm.Flag("boatkey");
                    gm.SetObjective(Story.ObjectiveJetty, gm.BoatPoint, "SPREEPERLE");
                    gm.ShowNote(Story.BoatBox);
                });
                deco.Box(Mats.Colored(new Color(0.9f, 0.4f, 0.05f)), new Vector3(c.x - 0.3f, y0, c.y - 0.3f), new Vector3(c.x + 0.3f, y0 + 1.1f, c.y + 0.3f)); // life ring stand
                return;
            }
            if (label == "121")
            {
                Prop("Your cage", new Vector3(c.x - 0.4f, y0, c.y - 0.4f), new Vector3(c.x + 0.4f, y0 + 0.7f, c.y + 0.4f), Mats.Colored(new Color(0.6f, 0.15f, 0.15f), 0.05f),
                    "Look at your own boxes", () => GameManager.I.ShowNote(Story.OwnCage));
                return;
            }
            if (rng.NextDouble() < 0.7)
            {
                inner.Box(Mats.Colored(new Color(0.55f, 0.45f, 0.32f), 0.05f), new Vector3(c.x - 0.4f, y0, c.y - 0.35f), new Vector3(c.x + 0.3f, y0 + 0.6f, c.y + 0.35f));
                if (rng.NextDouble() < 0.5)
                    inner.Box(Mats.Colored(new Color(0.5f, 0.42f, 0.3f), 0.05f), new Vector3(c.x - 0.35f, y0 + 0.6f, c.y - 0.3f), new Vector3(c.x + 0.25f, y0 + 1.0f, c.y + 0.3f));
            }
        }

        void AddPadlock(Door door, Vector3 pos)
        {
            var go = Prop("Padlock", pos - new Vector3(0.07f, 0.09f, 0.07f), pos + new Vector3(0.07f, 0.09f, 0.07f), Mats.PaintYellow, null, null);
            var it = go.GetComponentInChildren<MeshCollider>().gameObject.AddComponent<Interactable>();
            it.Prompt = () => "Padlock: enter the 4-digit code";
            it.OnUse = () =>
            {
                var gm = GameManager.I;
                gm.OpenKeypad(code =>
                {
                    if (code == Story.PadlockCode)
                    {
                        gm.CloseKeypad();
                        gm.Toast("Click. The padlock opens.");
                        Audio.Sfx.Play(Audio.Sfx.Pickup, go.transform.position);
                        door.Jammed = false;
                        door.Toggle();
                        go.SetActive(false);
                    }
                    else
                    {
                        gm.Toast("Wrong code.");
                        Audio.Sfx.Play(Audio.Sfx.Locked, go.transform.position);
                    }
                });
            };
        }

        void SchleuseDoor(Vector2 centre, string label)
        {
            var d = AddDoor(new Vector2(centre.x - 0.75f, centre.y), Vector2.right, YK, 1.5f, label, Mats.Colored(new Color(0.55f, 0.15f, 0.12f), 0.4f), 2.15f, -95f);
            d.transform.parent.name = $"Door {label} {centre.x:0}";
        }

        // =====================================================================================
        void TowerCellar(int house)
        {
            var o = Site.Houses[house].origin;
            float y0 = YK, top = G - 0.03f;
            var m = Mats.Concrete;
            float x0 = o.x - 2.6f, x1 = o.x + 4.15f, z0 = o.y + 10.8f, z1 = o.y + 15.9f;
            inner.Box(m, new Vector3(x0, y0 - 0.25f, z0), new Vector3(x1, y0, z1));
            WallX(inner, m, z0, x0, x1, y0, top, 0.25f, (o.x, 1.2f, 2.1f), (o.x + 2.65f, 1.3f, 2.1f));
            WallX(inner, m, z1, x0, x1, y0, top, 0.25f, (o.x - 1.65f, 1.6f, 2.2f));
            WallZ(inner, m, x0, z0, z1, y0, top, 0.25f);
            WallZ(inner, m, x1, z0, z1, y0, top, 0.25f);
            var d = AddDoor(new Vector2(o.x - 0.6f, z0), Vector2.right, y0, 1.2f, "cellar door", Mats.Metal, 2.1f, -95f);
            d.transform.parent.name = $"Door cellar H{Site.Houses[house].number}";
            Lock(d, $"Keller Alt-Stralau {Site.Houses[house].number}. Locked, and you don't have their key.");
            SchleuseDoor(new Vector2(o.x - 1.65f, z1), $"Schleuse {Site.Houses[house].number}");
            Text("KELLER", new Vector3(o.x, y0 + 2.3f, z0 + 0.14f), 180f, 0.04f, new Color(0.9f, 0.9f, 0.9f));
            PointLight("Emergency light", new Vector3(o.x + 0.2f, y0 + 2.0f, o.y + 12f), 6f, 0.3f, new Color(0.85f, 1f, 0.9f));
        }

        void Schleuse(int house)
        {
            var r = Site.Schleuse(house);
            var o = Site.Houses[house].origin;
            float zTower = house == 0 ? 15.95f : o.y + 15.9f;
            float top = G - 0.03f;
            var m = Mats.Concrete;
            float cx = (r.xMin + r.xMax) / 2;
            // short flat part at cellar level, then the ramp down to the garage
            inner.Box(m, new Vector3(r.xMin, YK - 0.25f, zTower), new Vector3(r.xMax, YK, zTower + 0.8f));
            inner.Ramp(m, new Vector3(cx, YK, zTower + 0.8f), new Vector3(cx, YG, r.yMax), r.width, 0.25f);
            inner.Wall(m, new Vector2(r.xMin, zTower), new Vector2(r.xMin, r.yMax), YG, top, 0.25f);
            inner.Wall(m, new Vector2(r.xMax, zTower), new Vector2(r.xMax, r.yMax), YG, top, 0.25f);
            Text($"HAUS {Site.Houses[house].number}", new Vector3(cx, YG + 2.85f, r.yMax - 0.15f), 0f, 0.04f, new Color(0.95f, 0.8f, 0.1f));
            Text($"Alt-Stralau {Site.Houses[house].number}", new Vector3(cx, YG + 2.4f, r.yMax + 0.16f), 180f, 0.03f, Color.white);
        }

        // =====================================================================================
        // Tiefgarage (-2)
        // =====================================================================================
        void Garage()
        {
            var g = Site.Garage;
            float y0 = YG, top = G - 0.03f;
            var m = Mats.Concrete;
            inner.Box(Mats.GarageFloor, new Vector3(g.xMin, y0 - 0.25f, g.yMin), new Vector3(g.xMax, y0, g.yMax), 0.5f);
            foreach (var r in Site.Ramps)
                inner.Box(Mats.GarageFloor, new Vector3(r.turn.xMin, y0 - 0.25f, r.turn.yMin), new Vector3(r.turn.xMax, y0, r.turn.yMax), 0.5f);

            // south wall with the three Schleuse doors
            var doors = new List<(float, float, float)>();
            for (int i = 0; i < Site.Houses.Length; i++)
            {
                var s = Site.Schleuse(i);
                doors.Add(((s.xMin + s.xMax) / 2, 1.8f, 2.6f));   // tall: you arrive from the Schleuse ramp
            }
            WallX(inner, m, g.yMin, g.xMin, g.xMax, y0, top, 0.3f, doors.ToArray());
            for (int i = 0; i < Site.Houses.Length; i++)
            {
                var s = Site.Schleuse(i);
                var d = AddDoor(new Vector2((s.xMin + s.xMax) / 2 - 0.85f, g.yMin), Vector2.right, y0, 1.7f, $"door to house {Site.Houses[i].number}",
                                Mats.Colored(new Color(0.55f, 0.15f, 0.12f), 0.4f), 2.55f, 95f);
                d.transform.parent.name = $"Door garage-house {Site.Houses[i].number}";
            }
            // north wall: open where the two turn blocks lead to the ramps
            var inR = Site.Ramps[0].turn; var outR = Site.Ramps[1].turn;
            inner.Wall(m, new Vector2(inR.xMax, g.yMax), new Vector2(BikeDoor.x, g.yMax), y0, top, 0.3f);
            inner.Wall(m, new Vector2(BikeDoor.y, g.yMax), new Vector2(outR.xMin, g.yMax), y0, top, 0.3f);
            inner.Wall(m, new Vector2(BikeDoor.x, g.yMax), new Vector2(BikeDoor.y, g.yMax), y0 + 2.4f, top, 0.3f);
            inner.Wall(m, new Vector2(g.xMin, g.yMin), new Vector2(g.xMin, inR.yMax), y0, top, 0.3f);
            inner.Wall(m, new Vector2(g.xMax, g.yMin), new Vector2(g.xMax, outR.yMax), y0, top, 0.3f);
            inner.Wall(m, new Vector2(inR.xMin, inR.yMax), new Vector2(inR.xMax, inR.yMax), y0, top, 0.3f);
            inner.Wall(m, new Vector2(outR.xMin, outR.yMax), new Vector2(outR.xMax, outR.yMax), y0, top, 0.3f);

            // aisle markings and pillars
            for (float x = g.xMin + 2; x < g.xMax - 3; x += 5)
                deco.Box(Mats.PaintWhite, new Vector3(x, y0 + 0.005f, 26.9f), new Vector3(x + 2.2f, y0 + 0.015f, 27.1f));
            for (float x = g.xMin + 7.8f; x < g.xMax - 1; x += 7.8f)
                inner.Box(Mats.ConcreteDark, new Vector3(x - 0.25f, y0, 24.55f), new Vector3(x + 0.25f, top, 25.05f));

            // Doppelparker bays along the south wall: lower space even number, upper platform odd
            var rng = new System.Random(171);
            Color[] cols = { new Color(0.1f, 0.1f, 0.12f), new Color(0.75f, 0.75f, 0.78f), new Color(0.55f, 0.08f, 0.08f), new Color(0.9f, 0.9f, 0.9f), new Color(0.2f, 0.25f, 0.35f), new Color(0.3f, 0.35f, 0.3f) };
            for (int k = 0; ; k++)
            {
                float x0 = g.xMin + 1f + k * 2.6f, x1 = x0 + 2.6f;
                if (x1 > g.xMax - 0.5f) break;
                bool blocked = false;
                for (int i = 0; i < Site.Houses.Length; i++)
                {
                    var s = Site.Schleuse(i);
                    if (x1 > s.xMin - 0.4f && x0 < s.xMax + 0.4f) blocked = true;
                }
                if (blocked) continue;
                int lower = 100 + 2 * k, upper = 101 + 2 * k;
                Doppelparker(x0, x1, lower, upper, rng, cols);
            }
            Text("TIEFGARAGE  -2", new Vector3(-1.65f, y0 + 2.9f, g.yMin + 0.17f), 180f, 0.04f, new Color(0.95f, 0.8f, 0.1f));
            Text("EINFAHRT", new Vector3(-17.5f, y0 + 2.6f, g.yMax + 3.83f), 0f, 0.05f, new Color(0.1f, 0.9f, 0.3f));
            Text("AUSFAHRT", new Vector3(80f, y0 + 2.6f, g.yMax - 0.17f), 0f, 0.05f, new Color(0.1f, 0.9f, 0.3f));
            for (int i = 0; i < 6; i++)
                PointLight("Emergency light", new Vector3(g.xMin + 8 + i * 20f, y0 + 2.9f, 26.5f), 12f, 0.35f, new Color(0.85f, 1f, 0.9f));
        }

        // the Fahrradraum: behind the north wall of the garage, between the two ramps
        static readonly Rect BikeRoomRect = Rect.MinMaxRect(24f, 29.5f, 34f, 33.4f);
        static readonly Vector2 BikeDoor = new Vector2(28f, 30f);          // x range of the doorway
        public readonly List<Bike> HeroBikes = new List<Bike>();

        void BikeRoom()
        {
            var r = BikeRoomRect;
            float y0 = YG, top = G - 0.03f;
            var m = Mats.Concrete;
            inner.Box(Mats.GarageFloor, new Vector3(r.xMin, y0 - 0.25f, r.yMin), new Vector3(r.xMax, y0, r.yMax), 0.5f);
            inner.Wall(m, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), y0, top, 0.3f);
            inner.Wall(m, new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), y0, top, 0.3f);
            inner.Wall(m, new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), y0, top, 0.3f);
            inner.Box(Mats.ConcreteDark, new Vector3(r.xMin, top - 0.2f, r.yMin), new Vector3(r.xMax, top, r.yMax), 0.5f);
            Text("FAHRRADRAUM", new Vector3((BikeDoor.x + BikeDoor.y) / 2, y0 + 2.6f, r.yMin - 0.17f), 0f, 0.03f, new Color(0.95f, 0.8f, 0.1f));
            Text("Fahrräder nur hier abstellen!", new Vector3(31.5f, y0 + 1.7f, r.yMax - 0.17f), 0f, 0.012f, new Color(0.15f, 0.15f, 0.15f));
            PointLight("Bike room light", new Vector3((r.xMin + r.xMax) / 2, y0 + 2.4f, (r.yMin + r.yMax) / 2), 8f, 0.6f, new Color(0.9f, 1f, 0.95f));
            // a rack along the back wall, full of the neighbours' bikes
            Color[] cols = { new Color(0.1f, 0.1f, 0.12f), new Color(0.75f, 0.1f, 0.1f), new Color(0.2f, 0.35f, 0.6f), new Color(0.85f, 0.85f, 0.82f), new Color(0.2f, 0.45f, 0.3f), new Color(0.55f, 0.55f, 0.58f), new Color(0.9f, 0.5f, 0.6f) };
            inner.Box(Mats.Metal, new Vector3(r.xMin + 0.3f, y0, r.yMax - 0.55f), new Vector3(r.xMax - 0.3f, y0 + 0.08f, r.yMax - 0.45f));
            var rng = new System.Random(24);
            for (float x = r.xMin + 0.6f; x < r.xMax - 0.4f; x += 0.7f)
            {
                if (rng.NextDouble() < 0.15) continue;
                var saved = deco.Transform;
                deco.Transform = saved * Matrix4x4.TRS(new Vector3(x, y0, r.yMax - 1.05f), Quaternion.identity, Vector3.one);
                Bike.BuildMesh(deco, cols[rng.Next(cols.Length)]);
                deco.Transform = saved;
            }
            // your two bikes, standing by the door
            var parent = root;
            HeroBikes.Add(Bike.Create(parent, root.TransformPoint(new Vector3(25.4f, y0, 31.0f)), Site.Yaw + 90f, new Color(0.99f, 0.82f, 0.08f), "Marcus", "Take Marcus' bike (yellow-green, BRASIL sticker)"));
            HeroBikes.Add(Bike.Create(parent, root.TransformPoint(new Vector3(25.4f, y0, 32.3f)), Site.Yaw + 90f, new Color(0.08f, 0.08f, 0.09f), "Avgu", "Take Avgu's bike (black, gold rims)"));
        }

        void Doppelparker(float x0, float x1, int lower, int upper, System.Random rng, Color[] cols)
        {
            float y0 = YG, z0 = 19.75f, z1 = 24.4f;
            float plat = y0 + 1.75f;
            // posts at the back and front
            foreach (var x in new[] { x0 + 0.08f, x1 - 0.2f })
                foreach (var z in new[] { z0, z1 - 0.12f })
                    inner.Box(Mats.PaintYellow, new Vector3(x, y0, z), new Vector3(x + 0.12f, y0 + 3.2f, z + 0.12f));
            inner.Box(Mats.Metal, new Vector3(x0 + 0.2f, plat - 0.08f, z0), new Vector3(x1 - 0.2f, plat, z1));
            Text(lower.ToString(), new Vector3((x0 + x1) / 2, y0 + 1.3f, 19.67f), 180f, 0.05f, new Color(0.95f, 0.8f, 0.1f));
            Text(upper.ToString(), new Vector3((x0 + x1) / 2, y0 + 2.95f, 19.67f), 180f, 0.05f, new Color(0.95f, 0.8f, 0.1f));
            float xc = (x0 + x1) / 2, zc = (z0 + z1) / 2;
            bool kruger = upper == 171;
            if (rng.NextDouble() < 0.6) AddCar(inner, new Vector3(xc, y0, zc), cols[rng.Next(cols.Length)], rng.NextDouble() < 0.3);
            if (kruger || rng.NextDouble() < 0.45) AddCar(inner, new Vector3(xc, plat, zc), kruger ? new Color(0.15f, 0.25f, 0.55f) : cols[rng.Next(cols.Length)], kruger);
            if (kruger)
            {
                Prop("Parking sign 171", new Vector3(xc - 0.5f, plat + 0.05f, z1 + 0.02f), new Vector3(xc + 0.5f, plat + 0.3f, z1 + 0.06f), Mats.PaintWhite, "Read the sign on the platform", () =>
                {
                    var gm = GameManager.I;
                    gm.ShowNote(Story.ParkingSign);
                    gm.Learn("space");
                });
                Text("171 · J. KRÜGER", new Vector3(xc, plat + 0.175f, z1 + 0.07f), 180f, 0.018f, new Color(0.1f, 0.1f, 0.1f));
            }
        }

        void Ramp(string name, Rect lane, float topX, float bottomX, Rect turn)
        {
            float yb = YG, top = G - 0.03f;
            var m = Mats.Concrete;
            float cz = (lane.yMin + lane.yMax) / 2;
            inner.Ramp(Mats.Asphalt, new Vector3(bottomX, yb, cz), new Vector3(topX, top, cz), lane.height, 0.3f);
            inner.Wall(m, new Vector2(lane.xMin, lane.yMin), new Vector2(lane.xMax, lane.yMin), yb, G + 1.0f, 0.3f);
            inner.Wall(m, new Vector2(lane.xMin, lane.yMax), new Vector2(lane.xMax, lane.yMax), yb, G + 1.0f, 0.3f);
            // gate frame where the ramp meets the street
            float gx = topX;
            shell.Box(Mats.Anthracite, new Vector3(gx - 0.1f, G + 2.4f, lane.yMin - 0.2f), new Vector3(gx + 0.1f, G + 3.2f, lane.yMax + 0.2f));
            // two posts carry the sign beam down to the street
            foreach (float pz in new[] { lane.yMin - 0.2f, lane.yMax + 0.05f })
                shell.Box(Mats.Anthracite, new Vector3(gx - 0.08f, top, pz), new Vector3(gx + 0.08f, G + 2.4f, pz + 0.15f));
            Text($"TIEFGARAGE · {name}", new Vector3(gx + (topX > bottomX ? 0.12f : -0.12f), G + 2.8f, cz), topX > bottomX ? -90f : 90f, 0.04f, Color.white);
            _ = turn;
        }
    }
}
