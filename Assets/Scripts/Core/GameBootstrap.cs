using System.Collections;
using System.Collections.Generic;
using Stralau.Characters;
using Stralau.Gameplay;
using Stralau.Player;
using Stralau.UI;
using Stralau.World;
using UnityEngine;

namespace Stralau.Core
{
    /// <summary>
    /// Entry point. Builds the whole level procedurally at startup from the OSM data in Resources,
    /// so the scene file only contains this one component.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        House[] houses;
        Cast cast;
        // the jetty right behind Alt-Stralau 13 (OSM way 141124496) – where the SPREEPERLE is moored
        const long EscapePier = 141124496;
        static readonly (long pier, string name)[] Decoys =
        {
            (141612847, "MÖWE"), (302268752, "LUISE"), (302268750, "HAVELKIND"), (142702406, "BERTA"),
            (1024832649, "KLEINE FREIHEIT"), (35600684, "TREPTOW II"), (35600686, "SPREEWIND"),
            (35600688, "LOTTE"), (35600690, "ODIN"), (141124495, "ANKE")
        };
        static readonly Vector3 RescueShipPos = new Vector3(1250f, 0f, -620f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (FindFirstObjectByType<GameBootstrap>() == null)
                new GameObject("Game").AddComponent<GameBootstrap>();
        }

        WorldBuilder world;

        void Awake()
        {
            gameObject.AddComponent<Performance>();
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.gameObject.SetActive(false);
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.gameObject.SetActive(false);

            var gm = gameObject.AddComponent<GameManager>();
            var worldRoot = new GameObject("World").transform;

            var world = this.world = new WorldBuilder(worldRoot);
            world.Build();
            Gameplay.SBahn.Create(world.Data, worldRoot);

            // footprint of the three identical houses (local frame, counter-clockwise)
            var P = new List<Vector2>();
            for (int i = 0; i + 1 < world.Data.main.p.Length; i += 2)
                P.Add(Site.ToLocal2(new Vector3(world.Data.main.p[i], 0, world.Data.main.p[i + 1])));
            if (Triangulator.SignedArea(P) < 0) P.Reverse();
            houses = new House[Site.Houses.Length];
            for (int i = 0; i < houses.Length; i++) houses[i] = new House(worldRoot, P, i);
            Cast.MarkCustomFlats(houses[0], houses[1]);
            cast = new Cast(houses, world, worldRoot);
            cast.Furnish();
            foreach (var h in houses) h.Build();
            new Underground(worldRoot, P).Build();

            var flood = new GameObject("Flood").AddComponent<FloodController>();
            flood.Build(world.Data);
            gm.Flood = flood;

            new GameObject("Atmosphere").AddComponent<Atmosphere>().Build();

            var wave = new GameObject("Wave").AddComponent<Wave>();
            wave.Build();
            gm.Wave = wave;

            PlaceBoats(world, worldRoot, gm);
            PlaceSups(world, worldRoot);
            Boat.CreateRescueShip(worldRoot, RescueShipPos, 125f);
            gm.RescuePoint = RescueShipPos;

            cast.Build();
            HideoutCast.Build(world, worldRoot);       // five secret places with a way off the peninsula
            KitaCast.Build(world, worldRoot);          // Kita Seemöwe: play with the six children and they show you their canoe
            gm.TotalNeighbours = cast.TotalRescuable;

            gm.Player = PlayerController.Spawn(cast.SpawnPos + Vector3.up * 0.05f, cast.SpawnYaw, world);
            gm.Player.IntroCamPos = cast.IntroCamPos;
            gm.Player.IntroCamLook = cast.IntroCamLook;
            gm.OnChoose += marcus =>
            {
                var mine = marcus ? cast.MarcusFig : cast.AvguFig;
                var other = marcus ? cast.AvguFig : cast.MarcusFig;
                gm.Player.AttachModel(mine, cast.SpawnYaw);
                gm.Companion = cast.MakeCompanion(other, !marcus, gm.PlayerName);
                gm.Companion.Follow();
            };

            gameObject.AddComponent<Hud>();

            string lines = Arg("-voicelines");
            if (lines != null) { StartCoroutine(DumpVoiceLines(lines, cast)); return; }

            if (RestartCheck != null) { StartCoroutine(CheckRestart(RestartCheck, gm)); return; }
            string capture = CaptureDir();
            if (capture != null)
            {
                Application.runInBackground = true;
                GameManager.Unattended = true;   // stray key presses (Esc) must not pause the automated run
                Performance.Apply(Performance.Level.High);   // screenshots always at full quality
                StartCoroutine(Capture(capture, gm));
            }
        }

        void PlaceBoats(WorldBuilder world, Transform parent, GameManager gm)
        {
            var piers = new Dictionary<long, PierData>();
            foreach (var p in world.Data.piers) piers[p.id] = p;

            if (piers.TryGetValue(EscapePier, out var ep))
            {
                var (pos, yaw) = MooringSpot(world, ep, 2.9f);
                var b = Boat.Create(parent, "SPREEPERLE", pos, yaw, Mats.HullWhite, true, world);
                gm.BoatPoint = b.transform.position;
            }
            var hulls = new[] { Mats.HullBlue, Mats.HullRed, Mats.HullWhite };
            int i = 0;
            foreach (var (id, name) in Decoys)
            {
                if (!piers.TryGetValue(id, out var p)) continue;
                var (pos, yaw) = MooringSpot(world, p, 2.6f);
                Boat.Create(parent, name, pos, yaw, hulls[i++ % hulls.Length], false, world);
            }
        }

        /// <summary>
        /// Stand-up paddle boards: two at the quay of the Palmkernölspeicher (the loft people's boards) and one at the
        /// end of Glasbläserallee on the Rummelsburger Bucht. Each floats at the nearest water that is deep enough,
        /// lying along the bank.
        /// </summary>
        public static readonly (string name, Vector2 near, Color colour)[] SupSpots =
        {
            ("Nixe", new Vector2(398f, 258f), new Color(0.1f, 0.62f, 0.72f)),
            ("Welle", new Vector2(388f, 266f), new Color(0.95f, 0.55f, 0.15f)),
            ("Bucht", new Vector2(20f, 492f), new Color(0.85f, 0.85f, 0.2f)),
        };

        static void PlaceSups(WorldBuilder world, Transform parent)
        {
            Boat.Sups.Clear();
            foreach (var (name, near, colour) in SupSpots)
            {
                Vector2 best = near; bool found = false;
                for (float r = 0; r < 160f && !found; r += 1.5f)
                    for (int k = 0; k < 48 && !found; k++)
                    {
                        float a = k * Mathf.PI * 2f / 48f;
                        var q = near + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                        if (world.GroundAt(q.x, q.y) < -0.6f) { best = q; found = true; }
                    }
                // lie along the bank: perpendicular to the slope of the ground
                float gx = world.GroundAt(best.x + 2f, best.y) - world.GroundAt(best.x - 2f, best.y);
                float gz = world.GroundAt(best.x, best.y + 2f) - world.GroundAt(best.x, best.y - 2f);
                Vector2 downhill = new Vector2(-gx, -gz).normalized;
                best += downhill * 2.5f;
                float yaw = Mathf.Atan2(-downhill.y, downhill.x) * Mathf.Rad2Deg;
                Boat.CreateSup(parent, name, new Vector3(best.x, 0.05f, best.y), yaw, colour, world);
            }
        }

        /// <summary>Beside the longest segment of a pier, on whichever side the water is deeper.</summary>
        static (Vector3, float) MooringSpot(WorldBuilder world, PierData p, float offset)
        {
            Vector2 a = Vector2.zero, b = Vector2.zero;
            float best = -1;
            for (int i = 0; i + 3 < p.p.Length; i += 2)
            {
                var pa = new Vector2(p.p[i], p.p[i + 1]);
                var pb = new Vector2(p.p[i + 2], p.p[i + 3]);
                float l = (pb - pa).magnitude;
                if (l > best) { best = l; a = pa; b = pb; }
            }
            Vector2 dir = (b - a).normalized;
            Vector2 n = new Vector2(-dir.y, dir.x);
            Vector2 mid = (a + b) * 0.5f;
            if (best > 8f) mid = b - dir * 4.5f; // near the outer end of long piers
            Vector2 c1 = mid + n * offset, c2 = mid - n * offset;
            Vector2 c = world.GroundAt(c1.x, c1.y) < world.GroundAt(c2.x, c2.y) ? c1 : c2;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            return (new Vector3(c.x, 0, c.y), yaw);
        }

        // ------------------------------------------------------------------ automated screenshots
        // Run a player build with:  -capture /some/dir   to render a set of views and quit.
        static string Arg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        /// <summary>-voicelines file.tsv: writes every spoken line (key, voice profile, text) for Tools/voices.py, then quits.</summary>
        IEnumerator DumpVoiceLines(string file, Cast cast)
        {
            yield return null;
            cast.CollectVoiceLines();
            var sb = new System.Text.StringBuilder();
            foreach (var kv in Audio.Voice.Lines) sb.Append(kv.Key).Append('\t').Append(kv.Value.profile).Append('\t').Append(kv.Value.text).Append('\n');
            System.IO.File.WriteAllText(file, sb.ToString());
            Application.Quit();
        }

        static string CaptureDir()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-capture") return args[i + 1];
            return null;
        }

        IEnumerator Capture(string dir, GameManager gm)
        {
            System.IO.Directory.CreateDirectory(dir);
            yield return null;
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "00_intro_character_select.png"));
            yield return new WaitForSeconds(0.5f);
            gm.StartGame(true);
            var player = gm.Player;
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "01_third_person_flat_407.png"));
            yield return new WaitForSeconds(0.5f);
            // UI screens: conversation, note, keypad
            gm.StartDialogue(gm.Companion);
            yield return new WaitForSeconds(0.5f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "01b_ui_dialogue.png"));
            yield return new WaitForSeconds(0.4f);
            gm.EndDialogue();
            gm.ShowNote(Story.Voicemail);
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "01c_ui_note.png"));
            yield return new WaitForSeconds(0.4f);
            gm.CloseNote();
            gm.OpenKeypad(_ => { });
            gm.KeypadPress("7"); gm.KeypadPress("1");
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "01d_ui_keypad.png"));
            yield return new WaitForSeconds(0.4f);
            gm.CloseKeypad();

            player.enabled = false;
            player.GetComponent<CharacterController>().enabled = false;
            player.Model.SetVisible(false);
            gm.Companion.Wait();
            var cam = player.Cam.transform;
            var h13 = houses[0]; var h14 = houses[1];

            string only = Arg("-captureOnly");      // e.g. -captureOnly 76 renders only the care home shots, then quits
            IEnumerator Shot(string name, Vector3 pos, Vector3 lookAt, float elapsed = 5f) => ShotBody(name, pos, lookAt, elapsed, null);
            IEnumerator ShotBody(string name, Vector3 pos, Vector3 lookAt, float elapsed, Vector3? body)
            {
                if (only != null && !System.Array.Exists(only.Split(','), o => name.StartsWith(o))) yield break;
                SetElapsed(gm, elapsed);
                player.transform.position = body ?? pos;      // (a close-up can park the player, and whoever follows them, out of the picture)
                cam.position = pos;
                cam.rotation = Quaternion.LookRotation(lookAt - pos);
                yield return new WaitForSeconds(0.7f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForSeconds(0.4f);
            }
            Vector3 L(float x, float y, float z) => Site.ToWorld(x, y, z);
            float G = Site.GroundY, Y0 = Site.LevelY(0), Y2 = Site.LevelY(2), Y4 = Site.LevelY(4), Y5 = Site.LevelY(5), YK = Site.LevelY(-1), YG = Site.LevelY(-2), YR = Site.LevelY(Site.Roof);

            yield return Shot("02_aerial_peninsula", new Vector3(-250, 260, 250), new Vector3(400, 0, -250));
            yield return Shot("03_houses_street_side", L(20, G + 1.7f, 50), L(40, G + 9, 0));
            yield return Shot("04_houses_spree_side", L(40, G + 3f, -48), L(40, G + 9, 0));
            yield return Shot("05_houses_aerial", L(40, G + 60, 75), L(40, G, 8));
            yield return Shot("06_frau_schulz_401", h13.World(2.6f, Y4 + 1.6f, 7.4f), h13.World(6.3f, Y4 + 1.1f, 9.9f));
            yield return Shot("07_stairwell", h13.World(-1.8f, Y2 + 1.65f, 11.6f), h13.World(1.8f, Y2 + 2.4f, 14.5f));
            yield return Shot("08_corridor_4OG", h13.World(0, Y4 + 1.65f, 10.4f), h13.World(0, Y4 + 1.3f, -9f));
            yield return Shot("09_okafor_family_206", h13.World(-1.9f, Y2 + 1.6f, -2.3f), h13.World(-5.5f, Y2 + 0.9f, -5.4f));
            yield return Shot("10a_flat_407_living_glass", h13.World(-4.6f, Y4 + 1.6f, 5.2f), h13.World(-12.2f, Y4 + 1.0f, 3.2f));
            yield return Shot("10b_flat_407_kitchen", h13.World(-9.6f, Y4 + 1.6f, 2.4f), h13.World(-4.2f, Y4 + 1.0f, 6.0f));
            yield return Shot("10c_flat_407_balcony", h13.World(-12.0f, Y4 + 1.6f, 3.0f), h13.World(-15.5f, Y4 + 0.6f, -0.6f));
            yield return Shot("10d_flat_407_from_outside", h13.World(-24f, Y4 + 2.5f, -6f), h13.World(-12.5f, Y4 + 1.2f, 2.6f));
            yield return Shot("10e_flat_407_bedroom", h13.World(-4.5f, Y4 + 1.6f, 0.6f), h13.World(-9.5f, Y4 + 0.8f, -0.6f));
            yield return Shot("10f_shore_path", L(10f, G + 1.7f, -24.5f), L(60f, G + 0.5f, -29.5f));
            yield return Shot("10g_place_karl_marx", L(140f, G + 2.0f, -6f), L(145.1f, G + 0.8f, 3.7f));
            yield return Shot("10h_place_insel_cafe", L(-138.8f, G + 6f, 75f), L(-138.8f, G + 1f, 93f));
            yield return Shot("10i_place_linden_spielplatz", L(-44f, G + 7f, -1f), L(-58.6f, G, -8.9f));
            // Alt-Stralau as seen from the street (world coordinates: x east, z north)
            yield return Shot("22_street_altbau_10_12", new Vector3(2f, G + 1.7f, 77f), new Vector3(-22f, G + 8f, 52f));
            yield return Shot("23_street_tower_52_53", new Vector3(30f, G + 1.7f, 26f), new Vector3(68f, G + 16f, 56f));
            yield return Shot("24_street_townhouses_58_59", new Vector3(-24f, G + 1.7f, 84f), new Vector3(-44f, G + 7f, 110f));
            // pavements: stand on the pavement of a street and look along it (by OSM way id)
            IEnumerator Pavement(string name, long id, int seg, int side, float back)
            {
                var rd = System.Array.Find(world.Data.roads, x => x.id == id);
                if (rd == null) yield break;
                var pp = WorldBuilder.Poly(rd.p);
                Vector2 a0 = pp[seg], b0 = pp[seg + 1], dd = (b0 - a0).normalized, nl = new Vector2(-dd.y, dd.x) * side;
                Vector2 eye = a0 + dd * back + nl * (rd.w * 0.5f + 1.3f), look = eye + dd * 14f - nl * 1.2f;
                float ge = world.GroundAt(eye.x, eye.y), gl = world.GroundAt(look.x, look.y);
                yield return Shot(name, new Vector3(eye.x, ge + 1.75f, eye.y), new Vector3(look.x, gl + 0.6f, look.y));
            }
            yield return Pavement("16e_pavement_cycle_track", 665689267, 0, 1, 2f);
            var asRoad = System.Array.Find(world.Data.roads, x => x.name == "Alt-Stralau" && x.hw != "footway" && WorldBuilder.Poly(x.p).Count > 1 && (WorldBuilder.Poly(x.p)[0] - new Vector2(30f, 60f)).magnitude < 140f);
            if (asRoad != null) yield return Pavement("16f_pavement_alt_stralau", asRoad.id, 0, -1, 3f);
            // entrances: a Tiefgarage ramp, front doors, fences, garage doors (the ones nearest the middle of the peninsula)
            {
                Vector3 mid = new Vector3(250f, 0, -60f);
                int Near<T>(List<T> l, System.Func<T, Vector3> at) { int bi = -1; float bd = 1e9f; for (int i = 0; i < l.Count; i++) { var q = at(l[i]); q.y = 0; float dd = (q - mid).sqrMagnitude; if (dd < bd) { bd = dd; bi = i; } } return bi; }
                int ri = Near(Entrances.RampTops, x => x);
                if (ri >= 0)
                {
                    Vector3 top = Entrances.RampTops[ri], bot = Entrances.RampBottoms[ri], dirR = (top - bot); dirR.y = 0; dirR.Normalize();
                    yield return Shot("16g_tiefgarage_ramp", top + dirR * 5f + Vector3.up * 2.6f + Vector3.Cross(dirR, Vector3.up) * 1.5f, bot + Vector3.up * 1.2f);
                }
                int di = Near(Entrances.DoorSpots, x => x.at);
                if (di >= 0) { var (at, ow) = Entrances.DoorSpots[di]; yield return Shot("16h_front_door", at + ow * 6f + Vector3.up * 1.7f + Vector3.Cross(ow, Vector3.up) * 2f, at + Vector3.up * 1.3f); }
                // a fence seen from the open: the camera not under a roof, the view to the fence clear
                var fs = new List<(Vector3 at, Vector3 n, string kind)>(Entrances.FenceSpots);
                fs.Sort((x, y) => (x.at - mid).sqrMagnitude.CompareTo((y.at - mid).sqrMagnitude));
                foreach (var (at, nf, kind) in fs)
                {
                    if (!kind.StartsWith("fence")) continue;
                    bool shotOk = false;
                    foreach (float sd in new[] { 1f, -1f })
                    {
                        Vector3 eye = at + nf * sd * 5f + Vector3.up * 1.8f + Vector3.Cross(nf, Vector3.up) * 3f;
                        if (Physics.Raycast(eye, Vector3.up, 30f) || Physics.CheckSphere(eye, 0.6f)) continue;
                        if (Physics.Linecast(eye, at + nf * sd * 0.4f + Vector3.up * 0.8f)) continue;
                        yield return Shot("16i_fence", eye, at + Vector3.up * 0.6f);
                        shotOk = true; break;
                    }
                    if (shotOk) break;
                }
                int gi = Near(Entrances.GarageSpots, x => x.at);
                if (gi >= 0) { var (at, og) = Entrances.GarageSpots[gi]; yield return Shot("16j_garage_doors", at + og * 9f + Vector3.up * 2.2f + Vector3.Cross(og, Vector3.up) * 3f, at + Vector3.up * 1.2f); }
                // Berlin junctions: a rounded kerb corner with its street-name sign, a traffic light, a marked crossing
                int ci = Near(Junctions.CornerSpots, x => x.at);
                if (ci >= 0) { var (at, oc) = Junctions.CornerSpots[ci]; yield return Shot("16k_junction_corner", at + oc * 9f + Vector3.up * 3.2f + Vector3.Cross(oc, Vector3.up) * 4f, at + Vector3.up * 0.8f); }
                var ls = new List<(Vector3 at, Vector3 facing)>(Junctions.LightSpots);
                ls.Sort((x, y) => (x.at - mid).sqrMagnitude.CompareTo((y.at - mid).sqrMagnitude));
                foreach (var (at, fl) in ls)
                {
                    Vector3 eye = at + fl * 7f + Vector3.up * 2.3f - Vector3.Cross(fl, Vector3.up) * 3.5f;
                    if (Physics.CheckSphere(eye, 0.5f) || Physics.Linecast(eye, at + fl * 0.5f + Vector3.up * 2.6f)) continue;
                    yield return Shot("16l_traffic_light", eye, at + Vector3.up * 2.4f);
                    break;
                }
                int xi = Near(Junctions.CrossingSpots, x => x.at);
                if (xi >= 0) { var (at, al) = Junctions.CrossingSpots[xi]; var sideX = Vector3.Cross(al, Vector3.up); yield return Shot("16m_crossing", at + sideX * 12f + al * 3f + Vector3.up * 4.5f, at); }
                // a house-number plate beside a door
                int hi = Near(HouseNumbers.Spots, x => x.at);
                if (hi >= 0) { var (at, oh, _) = HouseNumbers.Spots[hi]; yield return Shot("16o_house_number", at + oh * 3.2f - Vector3.up * 0.7f + Vector3.Cross(oh, Vector3.up) * 1.2f, at); }
                // the frontage survey: a raised entrance with its steps and railing
                bool svShot = false;
                foreach (long sid in new long[] { 32728322, 32653260, 573279963, 548762127, 141639577, 32653865 })
                {
                    if (svShot || !Entrances.SurveyFacade(sid, out var sm, out var sn)) continue;
                    foreach (float back in new[] { 13f, 9f, 6f })
                    {
                        Vector3 eye = sm + sn * back + Vector3.up * 3.6f;
                        if (Physics.CheckSphere(eye, 0.5f) || Physics.Linecast(eye, sm + sn * 0.6f + Vector3.up * 1.4f)) continue;
                        yield return Shot("16n_survey_frontage", eye, sm + Vector3.up * 1.4f);
                        svShot = true; break;
                    }
                }
            }
            if (Werftkran.Built)
            {
                Vector3 wb = Werftkran.Base, wo = Werftkran.Out, ws = Vector3.Cross(wo, Vector3.up);
                yield return Shot("18e_werftkran", wb - wo * 15f + ws * 7f + Vector3.up * 1.8f, wb + Vector3.up * 8f + wo * 3f);
                yield return Shot("18f_werftkran_from_spree", wb + wo * 30f - ws * 10f + Vector3.up * 2.5f, wb + Vector3.up * 9f);
            }
            // the Ankerplatz quay by the Schiffskontor harbour: along the quay both ways, and the shore houses at the east tip
            {
                Vector3 GV(float x, float z, float up) => new Vector3(x, world.GroundAt(x, z) + up, z);
                yield return Shot("18g_ankerplatz_quay_nw", GV(876.5f, -350.5f, 1.7f), GV(850f, -318f, 1.2f));
                yield return Shot("18h_ankerplatz_quay_se", GV(866f, -337f, 1.7f), GV(893f, -372f, 2.0f));
                yield return Shot("18i_shore_houses_east_tip", GV(908.6f, -478f, 1.8f), GV(908.6f - 0.208f * 30f, -478f - 0.978f * 30f, 5f));
                // the shore blocks: from level ground on the shore side, with the first thing in view the building itself
                {
                    float landS = world.Data.terrain.landY;
                    var bc = new Vector2(878f, -448f);
                    Vector3 tgt = new Vector3(bc.x, landS + 7f, bc.y);
                    Vector3 eyeS = GV(902f, -430f, 3.2f); float bestS = -1e9f;
                    for (int ai = 0; ai < 24; ai++)
                        for (float rad = 20f; rad <= 32f; rad += 4f)
                        {
                            float an = ai * 15f * Mathf.Deg2Rad;
                            var dirS = new Vector2(Mathf.Cos(an), Mathf.Sin(an));
                            var q = bc + dirS * rad;
                            float gq = world.GroundAt(q.x, q.y);
                            if (gq < landS - 0.3f) continue;                       // no dips, no water
                            var e = new Vector3(q.x, gq + 1.8f, q.y);
                            if (Physics.CheckSphere(e, 0.5f, ~0, QueryTriggerInteraction.Ignore) || Physics.Raycast(e, Vector3.up, 20f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            // the first thing the view meets must be the building (within its own footprint radius)
                            if (!Physics.Linecast(e, tgt, out var hs, ~0, QueryTriggerInteraction.Ignore)) continue;
                            var hp = new Vector2(hs.point.x, hs.point.z);
                            if ((hp - bc).magnitude > 13f) continue;
                            float score = dirS.x * 10f - Mathf.Abs(rad - 24f) + (gq - landS) * 2f;   // the shore (east) side, a middle distance, high ground
                            if (score > bestS) { bestS = score; eyeS = e; }
                        }
                    yield return Shot("18j_shore_balconies", eyeS, tgt);
                }
                // the anchor: from a side where nobody stands between the camera and the anchor
                {
                    var anc = Ankerplatz.Anchor; Vector3 eyeA = anc + new Vector3(4f, 2.2f, 3f);
                    var people = new List<Transform>();
                    foreach (var h in FindObjectsByType<Humanoid>(FindObjectsSortMode.None)) people.Add(h.transform);
                    foreach (var h in FindObjectsByType<Npc>(FindObjectsSortMode.None)) people.Add(h.transform);
                    foreach (var h in FindObjectsByType<Passerby>(FindObjectsSortMode.None)) people.Add(h.transform);
                    foreach (var h in FindObjectsByType<StreetWalker>(FindObjectsSortMode.None)) people.Add(h.transform);
                    foreach (var h in FindObjectsByType<Dog>(FindObjectsSortMode.None)) people.Add(h.transform);
                    foreach (var r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) people.Add(r.transform);
                    bool foundA = false;
                    for (int ai = 0; ai < 48 && !foundA; ai++)
                    {
                        float an = (ai % 24) * 15f * Mathf.Deg2Rad, rA = ai < 24 ? 4.5f : 3.2f;
                        var e = anc + new Vector3(Mathf.Cos(an) * rA, 2.3f, Mathf.Sin(an) * rA);
                        if (!Ankerplatz.Contains(new Vector2(e.x, e.z))) continue;
                        bool blocked = false;
                        foreach (var h in people)
                        {
                            if (h == null || !h.gameObject.activeInHierarchy) continue;
                            Vector3 hp = h.position; hp.y = 0;
                            Vector3 a0 = e; a0.y = 0; Vector3 a1 = anc; a1.y = 0;
                            Vector3 ab = a1 - a0; float tt = Mathf.Clamp01(Vector3.Dot(hp - a0, ab) / ab.sqrMagnitude);
                            if ((hp - (a0 + ab * tt)).magnitude < 1.6f || (hp - a0).magnitude < 1.5f) { blocked = true; break; }
                            // nobody anywhere in the picture near the anchor: inside the view cone within 10 m
                            Vector3 tp = hp - a0; float dist = tp.magnitude;
                            float angP = Vector3.Angle(tp, ab); if ((dist < 12f && angP < 58f) || (dist < 6f && angP < 85f)) { blocked = true; break; }   // the frame is ~90° wide
                        }
                        if (blocked || Physics.CheckSphere(e, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        eyeA = e; foundA = true;
                    }
                    Vector3 away = eyeA + (eyeA - anc).normalized * 25f; away.y = world.GroundAt(away.x, away.z) + 0.1f;
                    yield return ShotBody("18k_ankerplatz_anchor", eyeA, anc + Vector3.up * 0.1f, 5f, away);
                }
            }
            // garages: a driveway from the street to the door; a pitched roof seen from right below its eaves
            {
                Vector3 midG = new Vector3(250f, 0, -60f); int gi = -1; float gd = 1e9f;
                for (int i = 0; i < Entrances.Driveways.Count; i++) { var dz = Entrances.Driveways[i].door - midG; dz.y = 0; if (dz.sqrMagnitude < gd && Entrances.Driveways[i].path.Count >= 2) { gd = dz.sqrMagnitude; gi = i; } }
                if (gi >= 0)
                {
                    var (gdoor, gow, gpath) = Entrances.Driveways[gi];
                    Vector3 end = gpath[gpath.Count - 1], back = end - gdoor; back.y = 0;
                    Vector3 eyeG = end + back.normalized * 3f + Vector3.Cross(back.normalized, Vector3.up) * 2f + Vector3.up * 1.8f;
                    yield return Shot("16p_garage_driveway", eyeG, gdoor + Vector3.up * 1.2f);
                }
                float gR = world.GroundAt(220f, -25.2f);
                yield return Shot("16q_roof_from_below", new Vector3(220.5f, gR + 1.6f, -25.5f), new Vector3(215f, gR + 17f, -22.5f));
            }
            yield return Shot("25_street_brick_25_27", new Vector3(318f, G + 1.7f, -126f), new Vector3(330f, G + 7f, -160f));
            yield return Shot("26_street_west_end", new Vector3(-150f, G + 1.7f, 205f), new Vector3(-250f, G + 8f, 300f));
            yield return Shot("27_street_aerial", new Vector3(120f, G + 70f, 140f), new Vector3(120f, G, -60f));
            yield return Shot("28_dorfkirche_stralau", new Vector3(625f, G + 1.7f, -306f), new Vector3(656f, G + 12f, -336f));
            yield return Shot("29_karl_marx_stele", new Vector3(122f, G + 1.8f, -62f), new Vector3(127.5f, G + 0.8f, -69.3f));
            SBahn.I?.Preview(new Vector3(-255f, 0, 305f), 45f);
            yield return Shot("30_sbahn_viaduct_alt_stralau", new Vector3(-206f, G + 3.8f, 278f), new Vector3(-255f, G + 4.5f, 305f));
            yield return Shot("31_sbahn_aerial", new Vector3(-170f, G + 45f, 230f), new Vector3(-260f, G + 5f, 320f));
            yield return Shot("32_bus_stop_alt_stralau", new Vector3(478f, G + 1.7f, -150f), new Vector3(493f, G + 1.2f, -168f));
            yield return Shot("33_parked_cars_alt_stralau", new Vector3(-62f, G + 1.6f, 142f), new Vector3(-20f, G + 0.6f, 100f));
            var edeka = Shops.Find("EDEKA");
            if (edeka != null && !float.IsNaN(edeka.floorY))
                yield return Shot("39_edeka_aerial", edeka.P(0, 30f, -40f), edeka.P(0, 0, 4f));
            if (edeka != null && !float.IsNaN(edeka.floorY))
                yield return Shot("37_lina_jamal", edeka.P(-5.5f, 1.6f, -10.5f), edeka.P(-7.5f, 1.2f, -7f));
            yield return Shot("40_street_caroline-tuebbecke-ufer", new Vector3(-58f, G + 1.7f, 22f), new Vector3(-81.4f, G + 6f, 45.8f));
            yield return Shot("41_street_dora-benjamin-park", new Vector3(-233.5f, G + 1.7f, 188.3f), new Vector3(-215.9f, G + 6f, 175.9f));
            yield return Shot("42_street_palmkernzeile", new Vector3(301.8f, G + 1.7f, 106.6f), new Vector3(274.8f, G + 6f, 107.8f));
            yield return Shot("43_street_fischzug", new Vector3(64.9f, G + 1.7f, 361.0f), new Vector3(24.1f, G + 6f, 368.8f));
            yield return Shot("44_street_krachtstrasse", new Vector3(12.1f, G + 1.7f, 280.2f), new Vector3(24.5f, G + 6f, 244.4f));
            yield return Shot("45_street_jollenseglerstrasse", new Vector3(20.6f, G + 1.7f, 92.7f), new Vector3(-5.8f, G + 6f, 91.9f));
            yield return Shot("46_street_glasblaeserallee", new Vector3(-39.4f, G + 1.7f, 368.4f), new Vector3(-70.6f, G + 6f, 388.7f));
            yield return Shot("47_street_hansa-ufer", new Vector3(912.1f, G + 1.7f, -475.6f), new Vector3(892.6f, G + 6f, -490.3f));
            yield return Shot("48_street_bahrfeldtstrasse", new Vector3(252.2f, G + 1.7f, 40.5f), new Vector3(248.4f, G + 6f, -13.8f));
            yield return Shot("38_herr_wolff_bench", L(77.5f, G + 1.6f, -23.8f), L(76f, G + 0.8f, -27.3f));
            yield return Shot("36_fahrradraum", L(31.5f, YG + 1.7f, 25.5f), L(27f, YG + 0.6f, 32.5f), 300f);
            Vector3 Wd(float x, float h, float z) => new Vector3(x, world.GroundAt(x, z) + h, z);
            if (Sportplatz.Built)
            {
                Vector3 S(float a, float b, float h) => Sportplatz.ToWorld(a, b) + Vector3.up * h;
                yield return Shot("50_sportplatz_aerial", S(-Sportplatz.HalfLength - 25f, -Sportplatz.HalfWidth - 30f, 38f), S(0, 0, 0), 200f);
                yield return Shot("51_football_kids", S(-14f, -Sportplatz.HalfWidth - 3.5f, 1.7f), S(-2f, 0, 0.6f), 200f);
                yield return Shot("51b_football_parents", S(-1.5f, -Sportplatz.HalfWidth + 2.5f, 1.6f), S(-6.5f, -Sportplatz.HalfWidth - 1.9f, 0.8f), 200f);
                // the gate from the path outside: an open way in, the club banner on the fence beside it
                yield return Shot("51c_sportplatz_gate", S(2.5f, -Sportplatz.HalfWidth - 11f, 1.7f), S(-2f, -Sportplatz.HalfWidth, 1.6f), 200f);
            }
            if (Allotments.Built)
            {
                Vector2 gI = Allotments.MainGateInward, gS = new Vector2(-gI.y, gI.x);
                Vector3 A(Vector2 at, float h) => Wd(at.x, h, at.y);
                yield return Shot("52_kleingarten_gate", A(Allotments.MainGate - gI * 9f + gS * 2f, 1.7f), A(Allotments.MainGate + gI * 4f, 2f));
                var (laneAt, laneDir) = Allotments.LaneFromGate(6f);
                yield return Shot("53_kleingarten_lane", A(laneAt, 1.7f), A(laneAt + laneDir * 25f, 1.2f));
                yield return Shot("54_kleingarten_aerial", A(Allotments.MainGate + gI * 40f + gS * 45f, 40f), A(Allotments.MainGate + gI * 80f, 0f));
                var gp = Allotments.GardenerSpot;
                yield return Shot("59_kowalski_gardener", gp + new Vector3(2.2f, 1.6f, 2.2f), gp + Vector3.up * 1.0f);
            }
            foreach (var (line, bpos, byaw) in World.StreetLife.ParkedBuses)
            {
                var fwd = Quaternion.Euler(0, byaw, 0) * Vector3.forward;
                var sideV = Quaternion.Euler(0, byaw, 0) * Vector3.left;
                yield return Shot("55_bus_" + line, bpos + fwd * 13f + sideV * 5f + Vector3.up * 1.8f, bpos + Vector3.up * 1.8f);
            }
            if (World.StreetLife.ParkedBuses.Count > 0)
            {
                var (_, bpos, byaw) = World.StreetLife.ParkedBuses[0];
                var q = Quaternion.Euler(0, byaw, 0);
                yield return Shot("55b_bus_wheel", bpos + q * new Vector3(-4.2f, 0.9f, 6.2f), bpos + q * new Vector3(-1.3f, 0.5f, 3.4f));
            }
            if (World.StreetLife.FirstCar is (Vector3 cpos, float cyaw))
            {
                var q = Quaternion.Euler(0, cyaw, 0);
                yield return Shot("33b_car_wheel", cpos + q * new Vector3(-3.2f, 0.9f, 3.4f), cpos + q * new Vector3(-0.9f, 0.35f, 1.45f));
                // the car bodies: front three-quarter and rear three-quarter from the pavement side
                yield return Shot("33c_car_front", cpos + q * new Vector3(-4.6f, 1.55f, 6.4f), cpos + q * new Vector3(0f, 0.7f, 0.6f));
                yield return Shot("33d_car_rear", cpos + q * new Vector3(-4.2f, 1.6f, -7.0f), cpos + q * new Vector3(0f, 0.75f, -1.2f));
            }
            {
                // portraits of the two protagonists on the lawn in front of number 13
                var spot = L(30f, G, 31f);
                var fwdP = (L(30f, G, 40f) - spot).normalized;
                var rightP = Vector3.Cross(Vector3.up, fwdP);
                var m = Humanoid.Create("Portrait Marcus", Humanoid.Marcus);
                var a = Humanoid.Create("Portrait Avgu", Humanoid.Avgu);
                m.transform.SetPositionAndRotation(spot - rightP * 0.45f, Quaternion.LookRotation(fwdP));
                a.transform.SetPositionAndRotation(spot + rightP * 0.45f, Quaternion.LookRotation(fwdP));
                yield return Shot("63_marcus_avgu", spot + fwdP * 3.4f + Vector3.up * 1.4f, spot + Vector3.up * 1.05f);
                yield return Shot("63b_marcus_face", m.transform.position + fwdP * 0.75f + rightP * 0.15f + Vector3.up * 1.72f, m.transform.position + Vector3.up * 1.68f);
                yield return Shot("63c_avgu_face", a.transform.position + fwdP * 0.75f - rightP * 0.15f + Vector3.up * 1.72f, a.transform.position + Vector3.up * 1.68f);
                m.transform.rotation = a.transform.rotation = Quaternion.LookRotation(-fwdP);
                yield return Shot("63d_back_view", spot + fwdP * 3.4f + Vector3.up * 1.4f, spot + Vector3.up * 1.05f);
                Destroy(m.gameObject); Destroy(a.gameObject);
            }
            yield return Shot("57_locke_glatze", Wd(-43f, 1.7f, 372f), Wd(-71f, 6f, 389f));
            yield return Shot("58_palmkernoelspeicher", Wd(372f, 1.7f, 222f), Wd(407f, 8f, 246f));
            yield return Shot("58b_palmkernoelspeicher_aerial", Wd(340f, 45f, 190f), Wd(407f, 5f, 246f));
            yield return Shot("60_treptowers", new Vector3(-300f, G + 2f, 285f), new Vector3(-532f, G + 50f, 132f));
            yield return Shot("60b_treptowers_aerial", new Vector3(-390f, G + 110f, 330f), new Vector3(-590f, G + 15f, 120f));
            yield return Shot("64_school_aerial", new Vector3(455f, G + 60f, 15f), new Vector3(525f, G, -85f));
            yield return Shot("64b_sportplatz_fence", new Vector3(470f, G + 1.7f, -12f), new Vector3(420f, G + 3f, -30f));
            yield return Shot("65_stops_glasblaeserallee", new Vector3(-90f, G + 18f, 140f), new Vector3(-112f, G, 170f));
            yield return Shot("65b_stops_tunnelstrasse", new Vector3(745f, G + 22f, -470f), new Vector3(772f, G, -440f));
            yield return Shot("66_hafen_treptow", new Vector3(-316f, G + 2.2f, -62f), new Vector3(-334f, G + 1.2f, -84f));
            yield return Shot("66b_hafen_treptow_wide", new Vector3(-290f, G + 14f, -40f), new Vector3(-335f, G, -85f));
            yield return Shot("67_bay_north_shore", new Vector3(640f, G + 30f, 330f), new Vector3(570f, G + 8f, 540f));
            yield return Shot("67b_bay_townhouses", new Vector3(790f, G + 18f, 290f), new Vector3(740f, G + 5f, 390f));
            yield return Shot("67c_alt_rummelsburg", new Vector3(960f, G + 25f, 300f), new Vector3(1020f, G + 4f, 410f));
            yield return Shot("64c_thalia_school", new Vector3(470f, G + 1.8f, -175f), new Vector3(500f, G + 4f, -120f));
            var insel = Shops.Find("Insel Cafe");
            if (insel != null && !float.IsNaN(insel.floorY))
                yield return Shot("68_insel_cafe_people", insel.P(1.6f, 1.6f, 0.7f), insel.P(-0.8f, 1.1f, insel.depth - 1.6f));
            var fridaS = Shops.Find("Kap Frida");
            if (fridaS != null && !float.IsNaN(fridaS.floorY))
            {
                float fw2 = fridaS.width / 2;
                yield return Shot("68b_kap_frida_barista", fridaS.P(-0.6f, 1.6f, 1.0f), fridaS.P(fw2 - 1.2f, 1.25f, fridaS.depth * 0.5f));
                yield return Shot("68c_kap_frida_counter", fridaS.P(fw2 - 3.4f, 1.55f, fridaS.depth * 0.5f - 1.6f), fridaS.P(fw2 - 1.1f, 1.2f, fridaS.depth * 0.5f));
            }
            if (edeka != null && !float.IsNaN(edeka.floorY))
                yield return Shot("69_edeka_cashiers", edeka.P(0.6f, 1.7f, 5.2f), edeka.P(3.9f, 1.0f, 1.8f));
                // the bigger market: the long aisles, and the drinks department with a fridge for every drink
                yield return Shot("88_edeka_aisles", edeka.P(-edeka.width / 2 + 1.2f, 1.75f, 4.2f), edeka.P(edeka.width / 2 - 4f, 0.9f, edeka.depth - 2f));
                yield return Shot("88b_edeka_drinks", edeka.P(edeka.width / 2 - 4.2f, 1.7f, 4.6f), edeka.P(edeka.width / 2 - 0.6f, 1.1f, edeka.depth * 0.6f));
            var radladen = Shops.Find("Radladen.");
            if (radladen != null && !float.IsNaN(radladen.floorY))
            {
                yield return Shot("71_radladen_outside", radladen.P(-3f, 1.7f, -9f), radladen.P(0f, 2.2f, 0f));
                yield return Shot("71b_radladen_inside", radladen.P(2.5f, 1.65f, 0.6f), radladen.P(-2.5f, 0.9f, radladen.depth - 2.5f));
                yield return Shot("71c_radladen_bikes", radladen.P(-1.5f, 1.5f, 5.0f), radladen.P(-6.5f, 0.7f, 2.0f));
                yield return Shot("71d_radladen_flagship", radladen.P(0.8f, 1.4f, radladen.depth - 5.6f), radladen.P(-1.2f, 0.7f, radladen.depth - 3.4f));
            }
            // the map from the pause menu
            UI.MapView.Open = true; gm.Paused = true;
            yield return new WaitForSecondsRealtime(1.5f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "73_map.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            UI.MapView.Open = false; gm.Paused = false;
            // zoomed in on Glasbläserallee: street names, shops, the bar
            UI.MapView.SetView(new Vector2(-20f, 420f), 5f);
            UI.MapView.Open = true; gm.Paused = true;
            yield return new WaitForSecondsRealtime(1.0f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "73b_map_zoom.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            UI.MapView.SetView(new Vector2(250f, 0f), 2.2f);
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "73c_map_stralau_names.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            // zooming: three scroll notches in, a button press in, then back out
            {
                UI.MapView.SetView(Vector2.zero, 1f);
                float z0 = UI.MapView.Zoom, zIn = UI.MapView.TestZoom(3f, 1f), zOut = UI.MapView.TestZoom(-3f, -1f);
                bool okZoom = zIn > z0 * 2.5f && Mathf.Abs(zOut - z0) < 0.05f;
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "map_test.txt"),
                    $"map zoom: {z0:0.00}x -> scroll in + button {zIn:0.00}x -> back out {zOut:0.00}x -> {(okZoom ? "OK" : "FAIL")}\n");
            }
            UI.MapView.Open = false; gm.Paused = false;
            UI.MapView.SetView(Vector2.zero, 1f);
            yield return Shot("72_glasblaeserallee_block_aerial", new Vector3(30f, G + 45f, 400f), new Vector3(-38f, G + 5f, 450f));
            var urbayn = Shops.Find("URBAyN Berlin");
            if (urbayn != null && !float.IsNaN(urbayn.floorY))
            {
                yield return Shot("74_urbayn_outside", urbayn.P(-4f, 1.7f, -11f), urbayn.P(0f, 2.4f, 0f));
                yield return Shot("74b_urbayn_inside", urbayn.P(-urbayn.width / 2 + 0.6f, 1.65f, 0.6f), urbayn.P(urbayn.width / 2 - 2f, 1.0f, urbayn.depth - 1.5f));
                yield return Shot("74c_urbayn_party_table", urbayn.P(urbayn.width / 2 - 2.6f, 1.7f, 1.4f), urbayn.P(-urbayn.width / 2 + 1.6f, 0.8f, urbayn.depth * 0.6f));
            }
            else Debug.LogWarning("[capture] URBAyN not built");
            // the care home: outside, the living room with the TV news, chess, the corridor and a resident's room
            var care = Shops.Find("Haus an der Spree");
            if (care != null && !float.IsNaN(care.floorY))
            {
                float cd = care.depth, cw = care.width / 2;
                yield return Shot("76_care_home_outside", care.P(-3f, 1.7f, -13f), care.P(0f, 3.5f, 0f));
                yield return Shot("76b_care_living_room_tv", care.P(-2.2f, 1.6f, 0.9f), care.P(0.3f, 1.3f, cd - 0.2f));
                // the TV news: one shot per segment (0 map of the north, 1 aerial pictures, 2 anchor, 3 the wave and Berlin)
                var tvn = World.TvNews.I;
                tvn?.Hold(0, 7f, 3f);
                yield return Shot("76c_care_tv_screen", care.P(0f, 1.6f, cd - 2.4f), care.P(0f, 1.55f, cd - 0.15f));
                tvn?.Hold(1, 6f, 3f);
                yield return Shot("76g_care_tv_aerial", care.P(0f, 1.6f, cd - 2.4f), care.P(0f, 1.55f, cd - 0.15f));
                tvn?.Hold(2, 3f, 3f);
                yield return Shot("76h_care_tv_anchor", care.P(0f, 1.6f, cd - 2.4f), care.P(0f, 1.55f, cd - 0.15f));
                tvn?.Hold(3, 7f, 3f);
                yield return Shot("76i_care_tv_berlin", care.P(0f, 1.6f, cd - 2.4f), care.P(0f, 1.55f, cd - 0.15f));
                yield return Shot("76d_care_chess", care.P(-1.6f, 1.55f, 1.0f), care.P(-3.4f, 0.75f, 2.6f));
                yield return Shot("76e_care_corridor", care.P(6.6f, 1.6f, cd / 2), care.P(cw - 0.5f, 1.1f, cd / 2));
                if (Shops.CareRooms.Count > 12)
                {
                    var room = Shops.CareRooms[12];
                    float cz0 = cd / 2 - 1.05f;
                    float sx = Mathf.Sign(room.x);
                    yield return Shot("76f_care_resident_room", care.P(room.x + sx * 1.25f, 1.6f, cz0 - 0.55f), care.P(room.x, 0.9f, room.z));
                    // the doorways from the corridor: the frame flush with the wall, the name plate beside the door
                    float doorX = 6f + (cw - 6f) / 5f * 1.5f;
                    yield return Shot("76j_care_doorways", care.P(doorX + 1.7f, 1.6f, cd / 2 + 0.7f), care.P(doorX + 0.3f, 1.35f, cz0));
                }
            }
            else Debug.LogWarning("[capture] care home not built");
            // round K: the loft factory and the Palmkernölspeicher (outside, stairs, corridors, the people at home),
            // the gardens on the Spree path, the open land link to the EDEKA, the Elsenbrücke piers, the paddle boards
            {
                long LF = Factories.LoftId, SP = Factories.SpeicherId;
                float FG = G + 0.05f;
                yield return Shot("78_loft_factory_courtyard", Factories.At(LF, 52f, G + 1.7f, 44f), Factories.At(LF, 30f, G + 6f, 14f));
                yield return Shot("78b_loft_factory_tower_gallery", Factories.At(LF, -9f, G + 2.5f, 30f), Factories.At(LF, 12f, G + 6f, 17f));
                yield return Shot("78c_loft_factory_aerial", Factories.At(LF, 80f, G + 38f, 60f), Factories.At(LF, 30f, G + 6f, 12f));
                yield return Shot("78d_loft_factory_west", Factories.At(LF, 10f, G + 1.8f, -7f), Factories.At(LF, 40f, G + 6f, 0f));
                yield return Shot("78e_loft_annex_wbr", Factories.At(LF, 37f, G + 1.7f, 27f), Factories.At(LF, 43f, G + 2.4f, 23.5f));
                yield return Shot("78f_loft_stair_tower", Factories.At(LF, 1.3f, FG + 1.6f, 17.2f), Factories.At(LF, 1.3f, FG + 2.6f, 23f));
                yield return Shot("78g_loft_corridor", Factories.At(LF, 2.2f, FG + 3.6f + 1.6f, 8.2f), Factories.At(LF, 40f, FG + 3.6f + 1.2f, 8.2f));
                yield return Shot("78h_loft_roof_terrace", Factories.At(LF, 4f, FG + 10.8f + 1.6f, 15.6f), Factories.At(LF, 40f, FG + 10.8f + 1.4f, 14f));
                if (Factories.OpenFlats.TryGetValue("loft-2-1-3", out var mf))
                    yield return Shot("78i_loft_flat_mira", mf.door + Vector3.up * 1.6f, mf.centre + Vector3.up * 1.1f);
                if (Factories.OpenFlats.TryGetValue("loft-1-0-5", out var bf))
                    yield return Shot("78j_loft_flat_bernd", bf.door + Vector3.up * 1.6f, bf.sofa + Vector3.up * 0.9f);
                yield return Shot("79_speicher_nixenkai", Factories.At(SP, 62f, G + 1.7f, -14f), Factories.At(SP, 25f, G + 9f, 2f));
                yield return Shot("79b_speicher_stepped_gable", Factories.At(SP, -22f, G + 6f, -6f), Factories.At(SP, 0f, G + 16f, 7f));
                yield return Shot("79c_speicher_from_water", Factories.At(SP, 30f, G + 1.5f, 48f), Factories.At(SP, 25f, G + 10f, 14f));
                yield return Shot("79d_speicher_arched_windows", Factories.At(SP, 18f, G + 1.7f, -6f), Factories.At(SP, 24f, G + 4f, 0f));
                yield return Shot("79e_speicher_stairs", Factories.At(SP, 51.6f, FG + 1.6f, 0.8f), Factories.At(SP, 50.2f, FG + 2.8f, 5.5f));
                if (Factories.OpenFlats.TryGetValue("speicher-3-1-2", out var rf))
                    yield return Shot("79f_speicher_flat_ruth", rf.door + Vector3.up * 1.6f, rf.centre + Vector3.up * 1.1f);
                if (Factories.OpenFlats.TryGetValue("speicher-5-1-4", out var kf))
                    yield return Shot("79g_speicher_flat_kofi", kf.door + Vector3.up * 1.6f, kf.centre + Vector3.up * 1.1f);
                yield return Shot("80_shore_gardens_path", new Vector3(150f, G + 1.7f, -112f), new Vector3(110f, G + 1.0f, -88f));
                yield return Shot("80b_shore_gardens_west", new Vector3(-80f, G + 1.7f, 26f), new Vector3(-40f, G + 1.0f, 2f));
                yield return Shot("80d_houseboats", new Vector3(190f, G + 3f, -140f), new Vector3(215f, G - 1f, -165f));
                if (IronBridge.Panels > 0)
                {
                    // the iron Parkwegbrücke over the tracks, from the path below and on the deck
                    var bu = new Vector3(IronBridge.Dir.x, 0, IronBridge.Dir.y); var bn = new Vector3(-bu.z, 0, bu.x);
                    var bm = (IronBridge.EndA + IronBridge.EndB) * 0.5f;
                    yield return Shot("91_parkwegbruecke", bm + bn * 30f - bu * 8f + Vector3.up * 1.5f, bm - Vector3.up * 1.5f);
                    yield return Shot("91b_parkwegbruecke_deck", IronBridge.EndA + bu * 3f + Vector3.up * 1.7f, IronBridge.EndB + Vector3.up * 1.2f);
                    yield return Shot("91c_parkwegbruecke_arch", bm - bn * 16f + bu * 12f + Vector3.up * 0.6f, bm - Vector3.up * 1.8f);
                }
                if (Cordon.Walls.Count > 0)
                {
                    var cw = new Vector3(Cordon.West.x, 0, Cordon.West.y); var cd = new Vector3(Cordon.Along.x, 0, Cordon.Along.y);
                    var cc0 = Cordon.OfficerSpot + cw * 1.6f + cd * 1.8f;
                    yield return Shot("88c_police_cordon", cc0 - cw * 12f - cd * 5f + Vector3.up * 1.8f, cc0 + Vector3.up * 1.2f);
                    yield return Shot("88d_cordon_aerial", cc0 - cw * 40f - cd * 25f + Vector3.up * 32f, cc0 + cw * 4f);
                }
                yield return Shot("81_edeka_reachable_min5", new Vector3(-150f, G + 2f, 250f), new Vector3(-185f, G + 1.5f, 283f), 300f);
                yield return Shot("81b_breach_open_min16", new Vector3(-120f, G + 25f, 230f), new Vector3(-185f, G, 290f), 16f * 60f);
                if (WorldBuilder.RiverPiers.Count > 0)
                {
                    var rp = WorldBuilder.RiverPiers[0];
                    yield return Shot("82_elsenbruecke_piers", new Vector3(rp.x + 28f, 1.4f, rp.z - 22f), new Vector3(rp.x, 2.2f, rp.z));
                }
                if (Boat.Sups.Count > 0)
                {
                    var sp = Boat.Sups[0].transform.position;
                    yield return Shot("83_sup_at_the_quay", sp + new Vector3(4f, 2.6f, 4f), sp);
                }
            }
            // the five secret parties (not on the map): a wide shot inside each, the stair down to the BUNKER, each keeper's boat
            {
                for (int k = 0; k < SecretParties.Venues.Count; k++)
                {
                    var v = SecretParties.Venues[k];
                    yield return Shot($"84{(char)('a' + k)}_party_{v.Key}", v.ShotPos, v.ShotLook);
                }
                // the street doors, the stairwells, the Keller corridor, then one clue per party (84f = the BUNKER's street door)
                char sl = 'f';
                {
                    // dancing at the disco: someone standing in your spot with [N] pressed (the player model is hidden in shots)
                    var dv = SecretParties.Find("disco");
                    if (dv != null && (only == null || "84z".StartsWith(only) || only.StartsWith("84z")))
                    {
                        var dpos = dv.ShotLook; dpos.y = dv.FloorY;
                        var d1 = Humanoid.Create("Dancer you", Humanoid.Marcus); d1.transform.position = dpos; d1.DanceStyle = "disco";
                        var d2 = Humanoid.Create("Dancer partner", Humanoid.Avgu); d2.transform.position = dpos + (dv.ShotPos - dpos).normalized * 0.2f + Vector3.Cross(Vector3.up, (dv.ShotPos - dpos).normalized) * 1.1f; d2.DanceStyle = "disco";
                        var toCam = dv.ShotPos - dpos; toCam.y = 0;
                        d1.transform.rotation = d2.transform.rotation = Quaternion.LookRotation(toCam);
                        yield return new WaitForSeconds(0.3f);
                        yield return Shot("84z_dance_disco", dpos + toCam.normalized * 5.2f + Vector3.up * 2.0f, dpos + Vector3.up * 1.0f);
                        Destroy(d1.gameObject); Destroy(d2.gameObject);
                    }
                }
                foreach (var (sn, sp, sk) in SecretParties.Shots) yield return Shot($"84{sl++}_{sn}", sp, sk);
                foreach (var (sn, sp, sk) in PartyCast.ClueShots) yield return Shot($"84{sl++}_{sn}", sp, sk);
                for (int k = 0; k < PartyCast.Vehicles.Count; k++)
                {
                    var bt = PartyCast.Vehicles[k].transform;
                    yield return Shot($"85{(char)('a' + k)}_party_boat_{PartyCast.Vehicles[k].BoatName.ToLowerInvariant()}", bt.position + bt.right * 5.5f + bt.forward * 3f + Vector3.up * 2.6f, bt.position + Vector3.up * 0.5f);
                }
            }
            // round L: the secret Spreetunnel under Tunnelstraße, and street trees pruned for the bus
            {
                yield return Shot("86_spreetunnel_hut", Spreetunnel.DoorOutside + new Vector3(0, 1.6f, 0) + (Spreetunnel.DoorOutside - Spreetunnel.TopLift).normalized * 3f, Spreetunnel.TopLift + Vector3.up * 1.4f);
                yield return Shot("86b_spreetunnel_shelter", Spreetunnel.ShelterView, Spreetunnel.Along(14f, Spreetunnel.Floor + 1.0f));
                yield return Shot("86c_spreetunnel_ewald", Spreetunnel.Along(15.5f, Spreetunnel.Floor + 1.6f) + (Spreetunnel.OldManSpot - Spreetunnel.Along(18.4f, Spreetunnel.Floor)) * 0.2f, Spreetunnel.OldManSpot + Vector3.up * 0.8f);
                yield return Shot("86d_spreetunnel_track", Spreetunnel.TrackView, Spreetunnel.Along(60f, Spreetunnel.Floor + 1.4f));
                yield return Shot("86e_spreetunnel_wall", Spreetunnel.WallView, Spreetunnel.Along(Spreetunnel.WallAt, Spreetunnel.Floor + 1.4f));
                // the view from behind a bus on Alt-Stralau: the crowns sit above the camera now
                yield return Shot("87_street_trees_bus_view", new Vector3(-101f, G + 3.2f, 158.5f), new Vector3(-60f, G + 1.8f, 112f));
                yield return Shot("87b_street_trees_tunnelstrasse", new Vector3(650f, G + 4.8f, -282f), new Vector3(700f, G + 2.5f, -345f));
            }
            // round M: inside the Dorfkirche, the clue under St. Peter's window, the belfry, and the church punt at the Kirchsteg
            if (ChurchInterior.Built)
            {
                float CF = ChurchInterior.F;
                if (ChurchInterior.EntranceDoor != null)
                {
                    var hd = ChurchInterior.Local(ChurchInterior.EntranceDoor.transform.parent.position);
                    if (!ChurchInterior.EntranceDoor.IsOpen) ChurchInterior.EntranceDoor.Toggle();
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot("89f_church_door_outside", ChurchInterior.World(hd.x - 4.5f, ChurchInterior.G + 1.7f, 0.6f), ChurchInterior.World(hd.x + 2f, ChurchInterior.F + 0.6f, 0f));
                    yield return Shot("89g_church_door_inside", ChurchInterior.World(hd.x + 2.2f, ChurchInterior.F + 1.6f, 0.3f), ChurchInterior.World(hd.x - 1f, ChurchInterior.F + 0.3f, 0f));
                    ChurchInterior.EntranceDoor.Toggle();
                    yield return new WaitForSeconds(0.8f);
                }
                yield return Shot("89h_church_organ_gallery", ChurchInterior.World(-4.9f, CF + 2.25f + 1.65f, 4.1f), ChurchInterior.World(-6.9f, CF + 2.25f + 1.2f, 1.4f));
                yield return Shot("89_church_nave", ChurchInterior.World(-5.2f, CF + 3.7f, 1.6f), ChurchInterior.World(10.5f, CF + 1.2f, 1.6f));
                yield return Shot("89b_church_altar", ChurchInterior.World(6.0f, CF + 1.65f, 2.7f), ChurchInterior.World(10.8f, CF + 1.3f, 1.6f));
                yield return Shot("89c_church_clue", ChurchInterior.World(3.2f, CF + 1.75f, 1.7f), ChurchInterior.World(3.2f, CF + 2.3f, 4.8f));
                if (ChurchInterior.BellPivot != null)
                    yield return Shot("89d_church_tower_bell", ChurchInterior.World(-12.3f, ChurchInterior.FB + 1.8f, 0.9f), ChurchInterior.BellPivot.position + Vector3.down * 0.7f);
                if (ChurchCast.Punt != null)
                {
                    var gv = ChurchInterior.GateCentre; var go = ChurchInterior.GateOut;
                    yield return Shot("89e_church_boat", new Vector3(gv.x - go.x * 3.5f, G + 1.9f, gv.y - go.y * 3.5f), ChurchCast.Punt.transform.position + Vector3.up * 0.2f);
                }
            }
            yield return Shot("77_bridge_building_am_speicher", new Vector3(298f, G + 1.7f, 168f), new Vector3(335f, G + 9f, 205f));
            yield return Shot("77b_bootsbauerstrasse_blocks", new Vector3(190f, G + 1.7f, 172f), new Vector3(196f, G + 12f, 212f));
            yield return Shot("77c_peninsula_end_aerial", new Vector3(340f, G + 60f, 130f), new Vector3(250f, G, 270f));
            // townhouse rows as in Street View
            yield return Shot("75_townhouses_fischzug", new Vector3(131f, G + 1.7f, 312f), new Vector3(100f, G + 6f, 385f));
            yield return Shot("75b_townhouses_jollenseglerstrasse", new Vector3(40f, G + 1.7f, 105f), new Vector3(0f, G + 6f, 122f));
            yield return Shot("75c_townhouses_aerial", new Vector3(200f, G + 38f, 330f), new Vector3(115f, G + 5f, 365f));
            yield return Shot("75d_townhouses_glasblaeserallee", new Vector3(-8f, G + 1.7f, 425f), new Vector3(25f, G + 6f, 452f));
            // the street families: a family on Fischzug, a dog walker, children playing, Lotte who lost her dog
            foreach (var sf in StreetFamilies.Shots.ToArray()) yield return Shot(sf.name, sf.pos(), sf.look());
            yield return Shot("14d_ramp_inside", L(6f, G - 1.2f, 31.5f), L(-12f, YG + 0.5f, 31.5f));
            yield return Shot("61_grounds_fence_street", L(30f, G + 1.7f, 37f), L(42f, G + 0.6f, 24f));
            yield return Shot("61b_grounds_spree_side", L(20f, G + 1.7f, -17f), L(60f, G + 0.8f, -12f));
            if (edeka != null && !float.IsNaN(edeka.floorY))
                yield return Shot("62_edeka_entrance", edeka.P(1.5f, 1.7f, -10f), edeka.P(3.5f, 1.8f, -3.2f));
            foreach (var shop in Shops.All)
            {
                if (float.IsNaN(shop.floorY)) continue;
                string tag = shop.name.Replace(" ", "_").ToLowerInvariant();
                yield return Shot("34_shop_" + tag + "_outside", shop.P(-3f, 1.7f, -9f), shop.P(0, 2.2f, 0));
                yield return Shot("35_shop_" + tag + "_inside", shop.P(-shop.width / 2 + 0.8f, 1.65f, 0.8f), shop.P(shop.width / 4, 1.0f, shop.depth - 1f));
            }
            yield return Shot("11_flat_128", h13.World(0.3f, Y5 + 1.65f, -2.2f), h13.World(-5.5f, Y5 + 0.9f, -6.4f));
            yield return Shot("12_keller_cages", h13.World(0, YK + 1.65f, 9.8f), h13.World(0, YK + 1.0f, -2f), 300f);
            yield return Shot("13_tiefgarage_doppelparker", L(62, YG + 1.8f, 28.5f), L(71.5f, YG + 2.0f, 22f), 420f);
            yield return Shot("13c_tiefgarage_wheels", L(66f, YG + 0.8f, 26.5f), L(71.5f, YG + 0.5f, 22.5f), 425f);
            yield return Shot("14_ramp_einfahrt", L(20, G + 2f, 31.5f), L(-13, G - 3f, 31.5f), 420f);
            yield return Shot("14b_ramp_side", L(4, G + 6f, 42f), L(-2, G - 2f, 31.5f), 420f);
            yield return Shot("14c_ramp_from_below", L(-12, G - 2.2f, 31.5f), L(12, G + 1.2f, 31.5f), 420f);
            yield return Shot("15_shore_swans", L(44.6f, G + 1.7f, -23.5f), L(44.6f, G - 0.8f, -36f));
            yield return Shot("16_kim_mila_luna", L(93f, G + 1.6f, 11.5f), L(89.5f, G + 0.9f, 15.5f));
            if (only == null || "16b".StartsWith(only) || only.StartsWith("16b"))
            {
                // the new shoes up close: two people standing on the shore path, seen from knee height
                var fp = L(12f, G, -24.5f);
                var a = Humanoid.Create("Feet A", Humanoid.Marcus); a.transform.position = fp; a.transform.rotation = Quaternion.Euler(0, 200f, 0);
                var b = Humanoid.Create("Feet B", Humanoid.Avgu); b.transform.position = fp + new Vector3(0.9f, 0, 0.3f); b.transform.rotation = Quaternion.Euler(0, 160f, 0);
                var fwd = a.transform.forward;
                yield return Shot("16b_feet_closeup", fp + fwd * 1.6f + new Vector3(0.6f, 0.55f, 0), fp + new Vector3(0.45f, 0.15f, 0.1f));
                yield return Shot("16c_people_full", fp + fwd * 3.2f + new Vector3(0.5f, 1.2f, 0), fp + new Vector3(0.45f, 0.9f, 0.1f));
                // drinking: a beer to the mouth (head back), a to-go cup held, a pretzel
                a.Drink(Humanoid.Prop.Bottle, new Color(0.12f, 0.45f, 0.18f), 4f);
                b.Hold(Humanoid.Prop.Cup, new Color(0.16f, 0.3f, 0.28f), 999f);
                yield return new WaitForSeconds(1.4f);
                yield return Shot("16d_drinking", fp + fwd * 2.2f + new Vector3(0.9f, 1.5f, 0), fp + new Vector3(0.45f, 1.35f, 0.1f));
                Destroy(a.gameObject); Destroy(b.gameObject);
            }
            yield return Shot("17_jetty_boat", gm.BoatPoint + new Vector3(-12, 4, 10), gm.BoatPoint);
            yield return Shot("18_breach", new Vector3(-60, 30, 320), new Vector3(-150, 0, 300));
            if (Landmarks.BarrierSegments > 0)
            {
                // the police barrier across the Spree just below the Elsenbrücke, the Molecule Man beyond it, the Fernsehturm on the horizon
                var bm = Landmarks.BarrierMid;
                yield return Shot("18b_elsen_barrier", bm - Landmarks.BarrierNormal * 32f - Landmarks.BarrierDir * 28f + Vector3.up * 9f, bm + Landmarks.BarrierDir * 8f);
                yield return Shot("18c_molecule_man", Landmarks.MoleculeManPos + new Vector3(55f, 6f, -40f), Landmarks.MoleculeManPos + new Vector3(0, 14f, 0));
                yield return Shot("18cc_molecule_man_close", new Vector3(Landmarks.MoleculeManPos.x, 7f, Landmarks.MoleculeManPos.z) + Quaternion.Euler(0, 32f, 0) * new Vector3(-33f, 0, -24f), new Vector3(Landmarks.MoleculeManPos.x, 14f, Landmarks.MoleculeManPos.z));
                yield return Shot("18d_fernsehturm_from_stralau", bm + Landmarks.BarrierNormal * 92f - Landmarks.BarrierDir * 70f + Vector3.up * 24f, new Vector3(-4069f, 200f, 2958f));
            }
            yield return Shot("19_rescue_ship", RescueShipPos + new Vector3(-120, 25, 60), RescueShipPos, 1500f);
            {
                // the rescue ship up close, and the banks around it: Kraftwerk Klingenberg, the cement works, the Spreepark wheel
                var rq = Quaternion.Euler(0, 125f, 0);
                Vector3 RS(float x, float y, float z) => RescueShipPos + rq * new Vector3(x, y, z);
                yield return Shot("19b_rescue_ship_stern", RS(-16f, 7f, -62f), RS(0f, 5f, -12f), 1500f);
                yield return Shot("19c_rescue_ship_bow", RS(22f, 12f, 58f), RS(0f, 6f, 0f), 1500f);
                yield return Shot("19d_klingenberg_tanks", new Vector3(1420f, G + 6f, -560f), new Vector3(1640f, G + 22f, -560f), 1500f);
                yield return Shot("19e_klingenberg_chimney_cement", new Vector3(1560f, G + 14f, -700f), new Vector3(1830f, G + 45f, -600f), 1500f);
                yield return Shot("19f_spreepark_wheel", new Vector3(1262f, G + 4f, -842f), new Vector3(1330f, G + 22f, -952f), 1500f);
                yield return Shot("19g_riverside_aerial", new Vector3(1060f, G + 120f, -380f), new Vector3(1520f, G, -720f), 1500f);
            }
            yield return Shot("20_wave_over_the_roofs", h13.World(-10f, YR + 30f, 25f), new Vector3(-260, 10, -40), GameManager.Duration - 9f);
            yield return Shot("21_flooded_street", L(20, G + 1.7f, 50), L(40, G + 5, 0), GameManager.Duration - 60f);
            // Kita Seemöwe (94…) and DB Systel (95…)
            {
                var kita = Shops.Find("Kita Seemöwe");
                if (kita != null && !float.IsNaN(kita.floorY))
                {
                    yield return Shot("94a_kita_room", Shops.KitaView, Shops.KitaViewLook, 200f);
                    yield return Shot("94b_kita_front", kita.P(-4f, 1.7f, -13f), kita.P(0f, 2.2f, 0f), 200f);
                    if (KitaCast.Canoe != null)
                    {
                        var ct = KitaCast.Canoe.transform;
                        yield return Shot("94c_kita_canoe", ct.position + ct.right * 6f - ct.forward * 4f + Vector3.up * 3f, ct.position + Vector3.up * 0.3f, 200f);
                    }
                }
                if (DbSystel.Built)
                {
                    yield return Shot("95a_db_systel_entrance", DbSystel.EntranceOutside, DbSystel.EntranceLook, 200f);
                    float gd = world.GroundAt(-190f, 345f);
                    yield return Shot("95b_db_systel_kynaststrasse", new Vector3(-196f, gd + 1.7f, 322f), new Vector3(-150f, gd + 14f, 372f), 200f);
                    float ge = world.GroundAt(-136f, 296f);
                    yield return Shot("95c_db_systel_east_side", new Vector3(-136f, ge + 1.7f, 294f), new Vector3(-142f, ge + 16f, 352f), 200f);
                    yield return Shot("95d_db_systel_aerial", new Vector3(-30f, gd + 95f, 250f), new Vector3(-125f, gd + 5f, 410f), 200f);
                }
                // the shore path: one bench at a time (it used to stack two to four within a few metres)
                if (ShoreGardens.BenchSpots.Count > 1)
                {
                    // near the Elsenbrücke, where three stood within 4 m
                    Vector3 b0 = ShoreGardens.BenchSpots[0];
                    foreach (var bs in ShoreGardens.BenchSpots) if (Vector2.Distance(new Vector2(bs.x, bs.z), new Vector2(-281f, 128f)) < Vector2.Distance(new Vector2(b0.x, b0.z), new Vector2(-281f, 128f))) b0 = bs;
                    Vector3 dirB = new Vector3(-0.885f, 0f, 0.466f);
                    yield return Shot("96_shore_benches", b0 - dirB * 12f + Vector3.up * 3.5f, b0 + dirB * 6f + Vector3.up * 0.5f, 200f);
                }
            }
            yield return HideoutCast.Shots(Shot);      // the five secret hideouts (93a…)
            if (only == null || only.StartsWith("92")) yield return FootballMatch.Shots(Shot);   // the football challenge (92a…)
            if (only != null) { if (only == "move") yield return MoveTest(dir, gm); if (only == "hideout") yield return HideoutCast.Test(dir, gm); if (only == "football") yield return FootballMatch.Test(dir, gm); if (only == "kita") yield return KitaCast.Test(dir, gm); Application.Quit(); yield break; }
            yield return LiftTest(dir, gm);
            yield return MoveTest(dir, gm);
            yield return PartyTest(dir, gm);
            yield return StoryTest(dir, gm);
            yield return HideoutCast.Test(dir, gm);
            yield return FootballMatch.Test(dir, gm);   // you against the kids, first to 3
            yield return KitaCast.Test(dir, gm);        // play with the six Kita children, the secret, the key, the canoe
            // the end: stand on Alt-Stralau as the wave comes, let it hit (the view turns to it), then the flood screen
            {
                var pc = gm.Player;
                var cc = pc.GetComponent<CharacterController>();
                var at = Site.ToWorld(24f, 0f, 46f);
                at.y = world.GroundAt(at.x, at.z) + 0.1f;
                pc.enabled = false; cc.enabled = false;
                pc.transform.position = at; Physics.SyncTransforms();
                pc.Face(Site.Yaw); cc.enabled = true; pc.enabled = true; pc.TestInput = null;
                SetElapsed(gm, GameManager.Duration - 6f);
                yield return new WaitForSeconds(4.2f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "49_wave_coming.png"));
                for (float w = 0; w < 8f && gm.Phase == Phase.Playing; w += Time.deltaTime) yield return null;
                if (gm.Phase == Phase.Playing) gm.Die(Story.WaveEnd, true);
            }
            yield return new WaitForSecondsRealtime(2.2f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "49a_wave_end_swept.png"));
            yield return new WaitForSecondsRealtime(5.5f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "49b_wave_end_message.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            RestartCheck = dir;
            gm.Restart();
        }

        static string RestartCheck;

        /// <summary>After the capture restarts the game: is the new world complete and playable (now as Avgu)?</summary>
        IEnumerator CheckRestart(string dir, GameManager gm)
        {
            RestartCheck = null;
            yield return new WaitForSeconds(2f);
            var log = new System.Text.StringBuilder();
            log.AppendLine($"after restart: phase {gm.Phase}, elapsed {gm.Elapsed:0}, people {Npc.All.Count}, animals {Animal.All.Count}, lifts {FindObjectsByType<Elevator>(FindObjectsSortMode.None).Length}");
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "22_after_restart.png"));
            yield return new WaitForSeconds(0.5f);
            gm.StartGame(false);
            yield return new WaitForSeconds(2f);
            log.AppendLine($"started as {gm.PlayerName}, companion {gm.CompanionName}, phase {gm.Phase}");
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "23_playing_avgu.png"));
            yield return new WaitForSeconds(0.5f);
            // both protagonists side by side, front and back
            var cam = gm.Player.Cam.transform;
            gm.Player.enabled = false;
            var m = gm.Companion.transform; var a = gm.Player.Model != null ? gm.Player.Model.transform : gm.Player.transform;
            gm.Companion.Wait();
            m.position = a.position + a.right * 0.9f;
            gm.Companion.enabled = false;
            m.rotation = a.rotation;
            Physics.SyncTransforms();
            Vector3 mid = (a.position + m.position) * 0.5f + Vector3.up * 1.1f;
            cam.position = mid + a.forward * 2.6f + Vector3.up * 0.15f;
            cam.rotation = Quaternion.LookRotation(mid - cam.position);
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "24_outfits_front.png"));
            yield return new WaitForSeconds(0.4f);
            gm.Companion.enabled = false;           // keep the partner from turning towards the player
            var back = Quaternion.AngleAxis(180f, Vector3.up);
            a.rotation = back * a.rotation;
            m.rotation = a.rotation;
            m.position = a.position - a.right * 0.9f;
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "25_outfits_back.png"));
            yield return new WaitForSeconds(0.4f);
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "restart_test.txt"), log.ToString());
            Application.Quit();
        }

        static void SetElapsed(GameManager gm, float t) => gm.DebugSetElapsed(t);

        /// <summary>Calls the lift of no. 13 to the 4th floor, rides it down to the EG and checks the player came along.</summary>
        IEnumerator LiftTest(string dir, GameManager gm)
        {
            var log = new System.Text.StringBuilder();
            SetElapsed(gm, 120f);
            var h13 = houses[0];
            var lift = h13.Root.GetComponent<Elevator>();
            var cam = gm.Player.Cam.transform;
            float Y4 = Site.LevelY(4), Y0 = Site.LevelY(0);
            Interactable Find(string n)
            {
                foreach (var it in FindObjectsByType<Interactable>(FindObjectsSortMode.None)) if (it.name == n) return it;
                return null;
            }
            IEnumerator WaitFor(int level)
            {
                float t = 0;
                while ((lift.CurrentLevel != level || lift.Moving) && t < 25f) { t += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(1.6f);   // doors open
            }
            log.AppendLine($"lift starts on {Site.FloorName(lift.CurrentLevel)}");
            Find("Lift call Alt-Stralau 13 4").Use();
            yield return WaitFor(4);
            log.AppendLine($"called to 4.OG -> lift on {Site.FloorName(lift.CurrentLevel)}");
            gm.Player.transform.position = h13.World(1.2f, Y4 + 1.65f, 12.25f);
            cam.position = gm.Player.transform.position;
            cam.rotation = Quaternion.LookRotation(h13.World(2.75f, Y4 + 1.1f, 9.8f) - cam.position);
            yield return new WaitForSeconds(0.3f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "08b_lift_open_4OG.png"));
            yield return new WaitForSeconds(0.4f);

            // walk in, ride, walk out: EG, DG, Keller, back to 4.OG
            var pc = gm.Player;
            var cc = pc.GetComponent<CharacterController>();
            pc.transform.position = h13.World(2.65f, Y4 + 0.05f, 12.0f);
            Physics.SyncTransforms();
            cc.enabled = true;
            pc.enabled = true;
            Vector3 Local() => h13.Root.InverseTransformPoint(pc.transform.position);
            float YawLocal(float local) => Mathf.Atan2(h13.Root.TransformDirection(Mathf.Sin(local * Mathf.Deg2Rad), 0, Mathf.Cos(local * Mathf.Deg2Rad)).x,
                                                        h13.Root.TransformDirection(Mathf.Sin(local * Mathf.Deg2Rad), 0, Mathf.Cos(local * Mathf.Deg2Rad)).z) * Mathf.Rad2Deg;
            IEnumerator Walk(float localYaw, System.Func<bool> until, float max = 4f)
            {
                pc.Face(YawLocal(localYaw));
                pc.TestInput = Vector3.forward;
                float t = 0;
                while (!until() && t < max) { t += Time.deltaTime; yield return null; }
                pc.TestInput = null;
                yield return new WaitForSeconds(0.2f);
            }
            var comp = gm.Companion;
            comp.Follow();
            comp.transform.position = h13.World(1.0f, Y4 + 0.02f, 12.6f);
            bool first = true;
            foreach (var (to, btn) in new[] { (0, "E"), (5, "DG"), (-1, "K"), (4, "4") })
            {
                yield return Walk(180f, () => Local().z < 9.8f);
                var inside = Local();
                bool ok = inside.z < 10.5f && inside.x > 1.8f && inside.x < 3.5f;
                log.AppendLine($"walked into the cabin on {Site.FloorName(lift.CurrentLevel)}: local ({inside.x:0.00}, {inside.y - Site.LevelY(lift.CurrentLevel):0.00}, {inside.z:0.00}) -> {(ok ? "OK" : "FAIL")}");
                if (first)
                {
                    first = false;
                    cam.position = h13.World(2.65f, Y4 + 1.6f, 9.3f);
                    pc.enabled = false;
                    cam.rotation = Quaternion.LookRotation(h13.World(3.6f, Y4 + 1.1f, 10.4f) - cam.position);
                    yield return new WaitForSeconds(0.3f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "08c_lift_cabin.png"));
                    yield return new WaitForSeconds(0.3f);
                    pc.enabled = true;
                }
                Find($"Lift button Alt-Stralau 13 {btn}").Use();
                yield return new WaitForSeconds(0.5f);
                if (btn == "K")
                {
                    // the long ride DG -> K: screenshots from the player's camera, and anything solid found inside the shaft
                    int shotN = 0; float nextShot = 0f, tt = 0f;
                    var intruders = new HashSet<string>();
                    while (tt < 30f && !(lift.CurrentLevel == to && !lift.Moving && tt > 3f))
                    {
                        tt += Time.deltaTime;
                        Vector3 cabinMid = h13.World(2.7f, Local().y + 1.2f, 9.7f);
                        var cols = Physics.OverlapBox(cabinMid, new Vector3(0.95f, 1.2f, 0.88f), h13.Root.rotation, ~0, QueryTriggerInteraction.Ignore);
                        foreach (var cl in cols)
                        {
                            if (cl.transform.IsChildOf(pc.transform) || cl.transform.IsChildOf(lift.transform.Find("Lift cabin")) || cl.GetComponentInParent<Npc>() != null || cl.GetComponentInParent<Animal>() != null) continue;
                            intruders.Add($"{cl.name} (parent {(cl.transform.parent ? cl.transform.parent.name : "-")}) at {Site.FloorName(Mathf.RoundToInt((Local().y - Site.LevelY(0)) / 3f))}");
                        }
                        if (tt >= nextShot && shotN < 5)
                        {
                            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"08d_lift_ride_{shotN++}.png"));
                            nextShot = tt + 1.8f;
                        }
                        yield return null;
                    }
                    log.AppendLine($"  inside the shaft on the ride down: {(intruders.Count == 0 ? "nothing" : string.Join("; ", intruders))} -> {(intruders.Count == 0 ? "OK" : "FAIL")}");
                }
                yield return WaitFor(to);
                float ly = Local().y - Site.LevelY(to);
                {
                    var cl = h13.Root.InverseTransformPoint(comp.transform.position);
                    bool withUs = Mathf.Abs(cl.y - Site.LevelY(to)) < 0.4f && Vector3.Distance(comp.transform.position, pc.transform.position) < 4f;
                    log.AppendLine($"  {comp.Name} after the ride: {cl.y - Site.LevelY(to):+0.00;-0.00} m above {Site.FloorName(to)}, {Vector3.Distance(comp.transform.position, pc.transform.position):0.0} m from you -> {(withUs ? "OK" : "FAIL")}");
                }
                yield return Walk(0f, () => Local().z > 11.6f);
                var outside = Local();
                bool out_ = outside.z > 11.3f && Mathf.Abs(outside.y - Site.LevelY(to)) < 0.3f;
                log.AppendLine($"rode to {Site.FloorName(to)} (feet {ly:+0.00;-0.00} above floor), walked out: local z {outside.z:0.00}, y {outside.y:0.00} -> {(out_ ? "OK" : "FAIL: locked in")}");
            }
            pc.enabled = false;
            SetElapsed(gm, 27f * 60f);   // Keller flooded by now
            yield return new WaitForSeconds(0.2f);
            Find("Lift button Alt-Stralau 13 K").Use();
            bool refused = false;
            foreach (var t in gm.Toasts) if (t.text.Contains("won't go down")) refused = true;
            yield return new WaitForSeconds(0.5f);
            log.AppendLine($"flooded Keller (water {gm.Flood.Underground:0.00}) -> refused: {refused}, lift on {Site.FloorName(lift.CurrentLevel)}, moving {lift.Moving} -> {(refused && !lift.Moving ? "OK" : "FAIL")}");
            SetElapsed(gm, 120f);
            comp.Wait();
            cc.enabled = false;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "lift_test.txt"), log.ToString());
        }

        /// <summary>Walks Keller -> Schleuse -> Tiefgarage, the street ramp down into the garage, runs, and swims back onto the shore.</summary>
        IEnumerator MoveTest(string dir, GameManager gm)
        {
            var log = new System.Text.StringBuilder();
            SetElapsed(gm, 120f);
            var h13 = houses[0];
            var pc = gm.Player;
            var cc = pc.GetComponent<CharacterController>();
            var cam = pc.Cam.transform;
            Vector3 Local() => h13.Root.InverseTransformPoint(pc.transform.position);
            float YawLocal(float local)
            {
                var d = h13.Root.TransformDirection(Mathf.Sin(local * Mathf.Deg2Rad), 0, Mathf.Cos(local * Mathf.Deg2Rad));
                return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
            void Place(Vector3 local, float localYaw)
            {
                pc.enabled = false; cc.enabled = false;
                pc.transform.position = h13.Root.TransformPoint(local);
                Physics.SyncTransforms();
                pc.Face(YawLocal(localYaw));
                cc.enabled = true; pc.enabled = true;
            }
            IEnumerator Walk(float localYaw, System.Func<bool> until, float max)
            {
                pc.Face(YawLocal(localYaw));
                pc.TestInput = Vector3.forward;
                float t = 0;
                while (!until() && t < max) { t += Time.deltaTime; pc.Face(YawLocal(localYaw)); yield return null; }
                pc.TestInput = null;
                yield return new WaitForSeconds(0.2f);
            }
            void OpenDoor(string objName)
            {
                foreach (var d in FindObjectsByType<Door>(FindObjectsSortMode.None))
                    if (d.transform.parent != null && d.transform.parent.name == objName) { if (!d.IsOpen) d.Toggle(); return; }
                log.AppendLine($"MISSING door {objName}");
            }
            float YK = Site.LevelY(-1), YG = Site.LevelY(-2), G = Site.GroundY;

            // 1) Keller of no. 13 -> Schleuse -> garage
            OpenDoor("Door Schleuse -2");
            OpenDoor("Door garage-house 13");
            yield return new WaitForSeconds(1.2f);
            Place(new Vector3(-1.65f, YK + 0.05f, 15.0f), 0f);
            yield return Walk(0f, () => Local().z > 21.0f, 12f);
            var p = Local();
            bool ok = p.z > 20.5f && Mathf.Abs(p.y - YG) < 0.3f;
            if (p.z < 20.5f)
            {
                var c0 = pc.transform.position + h13.Root.forward * 0.25f;
                foreach (var hgt in new[] { 0.05f, 0.2f, 0.4f, 0.8f, 1.2f, 1.6f, 1.85f, 2.0f })
                    if (Physics.Raycast(pc.transform.position + Vector3.up * hgt, h13.Root.forward, out var rh, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                        log.AppendLine($"  ray at {hgt:0.00}: {rh.collider.name} ({(rh.collider.transform.parent ? rh.collider.transform.parent.name : "-")}) at {rh.distance:0.00} m, normal {rh.normal}");
                foreach (var col in Physics.OverlapCapsule(c0 + Vector3.up * 0.35f, c0 + Vector3.up * 1.5f, 0.32f))
                    if (col.transform != pc.transform) log.AppendLine($"  blocked by {col.name} (parent {(col.transform.parent ? col.transform.parent.name : "-")}) bounds {col.bounds.min.y - YG:0.00}..{col.bounds.max.y - YG:0.00}");
            }
            log.AppendLine($"Keller 13 -> Schleuse -> Tiefgarage: local ({p.x:0.00}, {p.y - YG:+0.00;-0.00} above garage floor, {p.z:0.00}) -> {(ok ? "OK" : "FAIL")}");
            cam.position = h13.World(-1.65f, YG + 1.6f, 23.5f);
            pc.enabled = false;
            cam.rotation = Quaternion.LookRotation(h13.World(-1.65f, YG + 0.6f, 17f) - cam.position);
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "13b_schleuse_from_garage.png"));
            yield return new WaitForSeconds(0.3f);
            pc.enabled = true;
            // and back up into the Keller
            yield return Walk(180f, () => Local().z < 15.4f, 12f);
            p = Local();
            ok = p.z < 15.8f && Mathf.Abs(p.y - YK) < 0.3f;
            log.AppendLine($"Tiefgarage -> Schleuse -> Keller 13: local ({p.x:0.00}, {p.y - YK:+0.00;-0.00} above Keller floor, {p.z:0.00}) -> {(ok ? "OK" : "FAIL")}");

            // 2) the street ramp (EINFAHRT) down into the garage, on foot
            Place(new Vector3(11.5f, G + 0.3f, 31.5f), -90f);
            yield return Walk(-90f, () => Local().x < -15f, 20f);
            p = Local();
            ok = p.x < -14f && Mathf.Abs(p.y - YG) < 0.3f;
            log.AppendLine($"street -> EINFAHRT ramp -> garage: local ({p.x:0.00}, {p.y - YG:+0.00;-0.00} above garage floor, {p.z:0.00}) -> {(ok ? "OK" : "FAIL")}");

            // 3) running: walk vs. run speed (Shift / Tab); a stray Tab press during the capture must not count
            pc.RunToggle = false;
            Place(new Vector3(-12f, YG + 0.05f, 27.6f), 90f);
            yield return new WaitForSeconds(0.3f);
            var a = pc.transform.position;
            yield return Walk(90f, () => false, 1.5f);
            float walk = Vector3.Distance(a, pc.transform.position) / 1.5f;
            Place(new Vector3(-12f, YG + 0.05f, 27.6f), 90f);
            yield return new WaitForSeconds(0.3f);
            pc.TestRun = true;
            a = pc.transform.position;
            bool sawRunning = false;
            pc.Face(YawLocal(90f)); pc.TestInput = Vector3.forward;
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { sawRunning |= pc.Running; yield return null; }
            pc.TestInput = null; pc.TestRun = false;
            float run = Vector3.Distance(a, pc.transform.position) / 1.5f;
            log.AppendLine($"walk {walk:0.0} m/s, run {run:0.0} m/s, HUD running flag {sawRunning} -> {(run > walk * 1.4f && sawRunning ? "OK" : "FAIL")}");

            // 3a) walk from the garage aisle through the doorway into the Fahrradraum
            Place(new Vector3(29f, YG + 0.05f, 27.6f), 0f);
            yield return Walk(0f, () => Local().z > 31.2f, 6f);
            p = Local();
            ok = p.z > 30.8f && Mathf.Abs(p.y - YG) < 0.3f;
            log.AppendLine($"garage -> Fahrradraum doorway: local ({p.x:0.00}, {p.y - YG:+0.00;-0.00}, {p.z:0.00}) -> {(ok ? "OK" : "FAIL")}");
            cam.position = h13.World(29f, YG + 1.6f, 30.4f);
            pc.enabled = false;
            cam.rotation = Quaternion.LookRotation(h13.World(25.4f, YG + 0.6f, 31.8f) - cam.position);
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "36b_fahrradraum_inside.png"));
            yield return new WaitForSeconds(0.3f);
            pc.enabled = true;

            // 3b) the bike from the Fahrradraum: twice the running speed along the garage aisle
            Bike heroBike = null;
            foreach (var bk in FindObjectsByType<Bike>(FindObjectsSortMode.None)) if (bk.Owner == (gm.PlayingMarcus ? "Marcus" : "Avgu")) heroBike = bk;
            if (heroBike != null)
            {
                Place(new Vector3(-12f, YG + 0.05f, 27.6f), 90f);
                yield return new WaitForSeconds(0.2f);
                pc.MountBike(heroBike);
                pc.Face(YawLocal(90f)); pc.TestInput = Vector3.forward;
                yield return new WaitForSeconds(3f);
                a = pc.transform.position;
                yield return new WaitForSeconds(1.5f);
                float ride = Vector3.Distance(a, pc.transform.position) / 1.5f;
                pc.TestInput = null;
                bool riding = pc.Riding;
                pc.DismountBike();
                yield return new WaitForSeconds(0.3f);
                bool parked = heroBike.Rider == null;
                log.AppendLine($"bike {ride:0.0} m/s (run {run:0.0}), riding {riding}, parked after [B] {parked} -> {(ride > run * 1.8f && riding && parked ? "OK" : "FAIL")}");

                // 3c) the Radladen flagship e-bike, ridden along the same aisle: twice as fast as the normal bike
                Bike flagship = null;
                foreach (var bk in Shops.ShopBikes) if (bk.Model == Shops.FlagshipModel) flagship = bk;
                if (flagship != null)
                {
                    Vector3 home = flagship.transform.position; Quaternion homeRot = flagship.transform.rotation;
                    Place(new Vector3(-12f, YG + 0.05f, 27.6f), 90f);
                    yield return new WaitForSeconds(0.2f);
                    pc.MountBike(flagship);
                    pc.Face(YawLocal(90f)); pc.TestInput = Vector3.forward;
                    yield return new WaitForSeconds(5.2f);
                    a = pc.transform.position;
                    yield return new WaitForSeconds(1.0f);
                    float fast = Vector3.Distance(a, pc.transform.position) / 1.0f;
                    pc.TestInput = null;
                    pc.DismountBike();
                    flagship.transform.SetPositionAndRotation(home, homeRot);
                    yield return new WaitForSeconds(0.3f);
                    log.AppendLine($"{Shops.FlagshipModel} {fast:0.0} m/s vs normal bike {ride:0.0} m/s ({fast / Mathf.Max(0.1f, ride):0.00}x), {Shops.ShopBikes.Count} bikes in the shop -> {(fast > ride * 1.8f && Shops.ShopBikes.Count >= 10 ? "OK" : "FAIL")}");
                }
                else log.AppendLine("Radladen flagship: not found -> FAIL");
            }
            else log.AppendLine("bike: no bike found in the Fahrradraum -> FAIL");

            // 3b) the playground: sit on a swing and swing (W), get off; go down a slide
            {
                PlayThing swing = null, slide = null;
                foreach (var t in PlayThing.All)
                {
                    if (t.kind == PlayThing.Kind.Swing && swing == null) swing = t;
                    if (t.kind == PlayThing.Kind.Slide && slide == null) slide = t;
                }
                if (swing != null)
                {
                    pc.enabled = false; cc.enabled = false;
                    pc.transform.position = swing.transform.position + Vector3.down * 2.2f + swing.transform.forward * -1.2f;
                    Physics.SyncTransforms(); cc.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.3f);
                    swing.Interact();
                    bool seated = pc.Playing == swing && pc.PlaySeated;
                    pc.TestInput = Vector3.forward;
                    Vector3 lo = pc.transform.position, hi = lo;
                    for (float t = 0; t < 5f; t += Time.deltaTime) { lo = Vector3.Min(lo, pc.transform.position); hi = Vector3.Max(hi, pc.transform.position); yield return null; }
                    pc.TestInput = null;
                    float sway = Vector3.Distance(lo, hi);
                    swing.Leave(pc);
                    yield return new WaitForSeconds(0.4f);
                    bool off = pc.Playing == null && cc.enabled && !pc.Swimming;
                    log.AppendLine($"swing: seated {seated}, swung {sway:0.0} m, off again {off} -> {(seated && sway > 1.5f && off ? "OK" : "FAIL")}");
                }
                else log.AppendLine("swing: none found -> FAIL");
                if (slide != null)
                {
                    slide.Interact();
                    float t = 0;
                    while (pc.Playing == slide && t < 6f) { t += Time.deltaTime; yield return null; }
                    yield return new WaitForSeconds(0.3f);
                    log.AppendLine($"slide: down and off after {t:0.0}s, standing {cc.enabled && pc.Playing == null} -> {(pc.Playing == null && t < 6f ? "OK" : "FAIL")}");
                }
            }
            // 3c) football on the Sportplatz: run into the ball and it rolls away
            if (Football.I != null)
            {
                var ball = Football.I.BallPosition;
                var kickDir = (Sportplatz.ToWorld(0, 0) - Sportplatz.ToWorld(-10, 0)).normalized;
                pc.enabled = false; cc.enabled = false;
                pc.transform.position = ball - kickDir * 3f;
                pc.transform.position = new Vector3(pc.transform.position.x, Sportplatz.Y + 0.05f, pc.transform.position.z);
                Physics.SyncTransforms(); cc.enabled = true; pc.enabled = true;
                pc.Face(Mathf.Atan2(kickDir.x, kickDir.z) * Mathf.Rad2Deg);
                var b0 = Football.I.BallPosition;
                pc.TestInput = Vector3.forward;
                for (float t = 0; t < 1.6f; t += Time.deltaTime) { pc.Face(Mathf.Atan2((Football.I.BallPosition - pc.transform.position).x, (Football.I.BallPosition - pc.transform.position).z) * Mathf.Rad2Deg); yield return null; }
                pc.TestInput = null;
                yield return new WaitForSeconds(0.8f);
                float moved = Vector3.Distance(b0, Football.I.BallPosition);
                log.AppendLine($"football: ball moved {moved:0.0} m, score {Football.I.Score[0]}:{Football.I.Score[1]} -> {(moved > 1f ? "OK" : "FAIL")}");
            }

            // 3d) ride to the pitch, kick the ball (gets you off the bike), walk away, come back and ride on
            if (Football.I != null && heroBike != null)
            {
                var ball = Football.I.BallPosition;
                var kickDir = (Sportplatz.ToWorld(0, 0) - Sportplatz.ToWorld(-10, 0)).normalized;
                pc.enabled = false; cc.enabled = false;
                var start = ball - kickDir * 1.6f; start.y = Sportplatz.Y + 0.05f;
                pc.transform.position = start;
                Physics.SyncTransforms(); cc.enabled = true; pc.enabled = true;
                pc.Face(Mathf.Atan2(kickDir.x, kickDir.z) * Mathf.Rad2Deg);
                yield return new WaitForSeconds(0.2f);
                pc.MountBike(heroBike);
                yield return new WaitForSeconds(0.4f);
                bool wasRiding = pc.Riding;
                var b0 = Football.I.BallPosition;
                Football.I.TestShoot();
                yield return new WaitForSeconds(0.8f);
                float kicked = Vector3.Distance(b0, Football.I.BallPosition);
                bool off = !pc.Riding && heroBike.Rider == null && Bike.LastParked == heroBike;
                float bikeAbove = heroBike.transform.position.y - Sportplatz.Y;
                Vector3 bikeAt = heroBike.transform.position;
                // walk 8 m away and back again
                pc.TestInput = Vector3.back;
                yield return new WaitForSeconds(2f);
                pc.TestInput = null;
                float away = Vector3.Distance(pc.transform.position, bikeAt);
                bool stayed = Vector3.Distance(bikeAt, heroBike.transform.position) < 0.05f;
                pc.enabled = false; cc.enabled = false;
                pc.transform.position = bikeAt - heroBike.transform.right * 0.6f;
                Physics.SyncTransforms(); cc.enabled = true; pc.enabled = true;
                yield return new WaitForSeconds(0.2f);
                pc.MountBike(heroBike);
                pc.TestInput = Vector3.forward;
                var r0 = pc.transform.position;
                yield return new WaitForSeconds(2.5f);
                pc.TestInput = null;
                float rode = Vector3.Distance(r0, pc.transform.position);
                bool again = pc.Riding;
                if (rode < 6f && Physics.SphereCast(pc.transform.position + Vector3.up * 0.9f, 0.3f, pc.transform.forward, out var bkB, 2f, ~0, QueryTriggerInteraction.Ignore))
                    log.AppendLine($"  ride on blocked by {bkB.collider.name} (parent {(bkB.collider.transform.parent ? bkB.collider.transform.parent.name : "-")}) {bkB.distance:0.0} m ahead; away walk blocked {(Physics.SphereCast(bikeAt + Vector3.up * 0.9f, 0.3f, -pc.transform.forward, out var bkA, 3f, ~0, QueryTriggerInteraction.Ignore) ? bkA.collider.name : "-")}");
                else if (rode < 6f) log.AppendLine($"  ride on: nothing ahead, at ({pc.transform.position.x:0.0}, {pc.transform.position.z:0.0}), riding {pc.Riding}");
                pc.DismountBike();
                yield return new WaitForSeconds(0.3f);
                bool bfbOk = wasRiding && off && kicked > 0.5f && Mathf.Abs(bikeAbove) < 0.35f && away > 4f && stayed && again && rode > 6f;
                log.AppendLine($"bike -> football -> bike: riding {wasRiding}, kick got you off {off} (ball {kicked:0.0} m), bike stands {bikeAbove:+0.00;-0.00} m on the pitch, walked {away:0.0} m away, bike stayed {stayed}, rode on {again} {rode:0.0} m -> {(bfbOk ? "OK" : "FAIL")}");
            }

            // 3f) the land link holds for the first quarter of an hour: the EDEKA is dry land at minute 5, the breach is open at 16
            {
                var flood = gm.Flood;
                var edeka = new Vector3(-182.8f, 0, 283.5f);
                float gE = world.GroundAt(edeka.x, edeka.z);
                SetElapsed(gm, 300f); yield return null; yield return null;
                float l5 = flood.LevelAt(edeka); bool dry = l5 < gE - 0.3f && !flood.BreachOpen;
                SetElapsed(gm, 16f * 60f); yield return null; yield return null;
                float l16 = flood.LevelAt(edeka); bool wet = flood.BreachOpen && l16 > gE + 0.8f;
                SetElapsed(gm, 5f);
                yield return null;
                log.AppendLine($"breach: EDEKA ground {gE:0.00}, water at min 5 {l5:0.00} (dry {dry}), at min 16 {l16:0.00} (flooded {wet}) -> {(dry && wet ? "OK" : "FAIL")}");
            }
            // 3g) boats bump off piers: the hull test at a river pier of the Elsenbrücke and at a jetty, open water is free
            {
                bool okB = false; string why = "no paddle board / no river pier";
                if (Boat.Sups.Count > 0 && WorldBuilder.RiverPiers.Count > 0)
                {
                    var b = Boat.Sups[Boat.Sups.Count - 1];
                    var rp = WorldBuilder.RiverPiers[0];
                    bool atPier = b.WouldHit(new Vector3(rp.x, 0, rp.z), 0.3f);
                    bool atJetty = false;
                    foreach (var pd in world.Data.piers)
                    {
                        if (pd.p.Length < 4) continue;
                        var q = new Vector3((pd.p[0] + pd.p[2]) * 0.5f, 0, (pd.p[1] + pd.p[3]) * 0.5f);
                        if (world.GroundAt(q.x, q.z) > -0.5f) continue;
                        atJetty = b.WouldHit(q, 1.0f); if (atJetty) break;
                    }
                    bool open = !b.WouldHit(new Vector3(rp.x + 40f, 0, rp.z + 40f), 0.3f) || !b.WouldHit(new Vector3(rp.x - 40f, 0, rp.z - 40f), 0.3f);
                    okB = atPier && atJetty && open;
                    why = $"river pier {atPier}, jetty {atJetty}, open water free {open}";
                }
                log.AppendLine($"boat collisions: {why}, {WorldBuilder.RiverPiers.Count} river piers -> {(okB ? "OK" : "FAIL")}");
            }
            // 3i) getting off a boat like off the bike: a paddle board at the shore lets you step onto land, then back on;
            //     out on open water it refuses
            {
                bool okX = false; string whyX = "no paddle board";
                if (Boat.Sups.Count > 0)
                {
                    var b = Boat.Sups[0];
                    var useB = b.GetComponentInChildren<Interactable>();
                    pc.enabled = false; cc.enabled = false; pc.transform.position = b.transform.position + Vector3.up * 1f; Physics.SyncTransforms(); cc.enabled = true; pc.enabled = true;
                    useB.OnUse();
                    yield return new WaitForSeconds(0.3f);
                    bool boarded = pc.InBoat;
                    bool spot = b.LandingSpot(out var landAt, out _);
                    b.Leave();
                    yield return new WaitForSeconds(0.4f);
                    float wLvl = gm.Flood.LevelAt(pc.transform.position);
                    bool off = !pc.InBoat && cc.enabled && pc.transform.position.y > wLvl - 0.2f && !b.Driving;
                    var offAt = pc.transform.position;
                    useB.OnUse();
                    yield return new WaitForSeconds(0.3f);
                    bool again = pc.InBoat;
                    b.Leave();
                    yield return new WaitForSeconds(0.3f);
                    if (pc.InBoat) { b.Leave(); }
                    if (pc.InBoat) { pc.ExitBoat(Site.ToWorld(20f, Site.GroundY + 0.1f, 50f), 0f); }     // never leave the next tests on the water
                    okX = boarded && spot && off && again && !b.Driving;
                    whyX = $"boarded {boarded}, landing spot {spot} ({Vector3.Distance(landAt, b.transform.position):0.0} m), off on land {off} at y {offAt.y:0.00} (water {wLvl:0.00}), boarded again {again}{(spot ? "" : ", " + Boat.LastLandingWhy)}";
                }
                log.AppendLine($"boat exit: {whyX} -> {(okX ? "OK" : "FAIL")}");
            }
            // 3l) parked cars never stand two side by side with less than a bus lane between them
            {
                int pairs = 0; float narrowest = 99f;
                var spots = StreetLife.ParkedSpots;
                for (int i = 0; i < spots.Count; i++)
                    for (int j = i + 1; j < spots.Count; j++)
                    {
                        var rel = spots[j].c - spots[i].c;
                        if (rel.sqrMagnitude > 81f) continue;
                        var d = spots[i].d;
                        float along = Mathf.Abs(Vector2.Dot(rel, d)), across = Mathf.Abs(Vector2.Dot(rel, new Vector2(-d.y, d.x)));
                        if (along < 4.5f && across > 1.2f) { pairs++; narrowest = Mathf.Min(narrowest, across - StreetLife.CarWidth); }
                    }
                bool okP = spots.Count > 60 && (pairs == 0 || narrowest >= StreetLife.BusLane - 0.05f);
                log.AppendLine($"parked cars: {spots.Count}, {pairs} side-by-side pairs, narrowest lane between them {(pairs == 0 ? "-" : narrowest.ToString("0.00"))} m (bus needs {StreetLife.BusLane}) -> {(okP ? "OK" : "FAIL")}");
            }
            // 3m) drinking: buy a Flat White over the counter, [G]: the cup goes to the mouth, then it is gone
            {
                Groceries.Buy("flatwhite");
                while (Groceries.Selected != null && Groceries.Selected.Id != "flatwhite") Groceries.Next();
                bool bought = Groceries.InBag("flatwhite") > 0;
                bool drank = Groceries.Consume();
                yield return new WaitForSeconds(0.9f);
                bool inHand = pc.Model != null && pc.Model.HoldingSomething;
                yield return new WaitForSeconds(2.5f);
                bool gone = pc.Model != null && !pc.Model.HoldingSomething;
                bool okDr = bought && drank && inHand && gone;
                log.AppendLine($"drinking: bought {bought}, drank {drank}, cup in hand {inHand}, put away after {gone} -> {(okDr ? "OK" : "FAIL")}");
            }
            // 3n) the barrier below the Elsenbrücke stops boats, and the Molecule Man stands in the river below it
            {
                bool okL = false; string whyL = "no barrier";
                if (Landmarks.BarrierSegments > 0 && Boat.Sups.Count > 0)
                {
                    var b = Boat.Sups[0];
                    bool blocks = b.WouldHit(Landmarks.BarrierMid, 0.3f);
                    bool mm = Landmarks.MoleculeManPos != Vector3.zero && world.GroundAt(Landmarks.MoleculeManPos.x, Landmarks.MoleculeManPos.z) < Site.GroundY - 1f;
                    // the wind blows through the figures: a ray through the middle of a hole passes the figure untouched
                    okL = blocks && mm && Landmarks.BarrierSegments > 20 && Landmarks.MoleculeHoles >= 150;
                    whyL = $"{Landmarks.BarrierSegments} floats, a boat at the barrier hits it {blocks}, Molecule Man in the river {mm} with {Landmarks.MoleculeHoles} holes through its 3 figures";
                }
                log.AppendLine($"river barrier: {whyL} -> {(okL ? "OK" : "FAIL")}");
            }
            // 3o) pavements along the streets: kerb, setts and slabs, solid underfoot
            {
                int solidHits = 0, probes = 0;
                foreach (var r in world.Data.roads)
                {
                    if (r.area == 1 || r.bridge == 1 || !Sidewalks.Gets(r.hw) || probes >= 40) continue;
                    var pts = WorldBuilder.Poly(r.p);
                    if (pts.Count < 2) continue;
                    Vector2 a0 = pts[0], b0 = pts[1]; if ((b0 - a0).magnitude < 4f) continue;
                    Vector2 d0 = (b0 - a0).normalized, n0 = new Vector2(-d0.y, d0.x), m0 = (a0 + b0) * 0.5f;
                    foreach (int sd in new[] { -1, 1 })
                    {
                        var q = m0 + n0 * sd * (r.w * 0.5f + 1.2f);
                        if (!Sidewalks.On(q)) continue;
                        probes++;
                        float g = world.GroundAt(q.x, q.y);
                        if (Physics.Raycast(new Vector3(q.x, g + 2f, q.y), Vector3.down, out var hit, 3f) && Mathf.Abs(hit.point.y - (g + Sidewalks.Height)) < 0.06f) solidHits++;
                    }
                }
                bool okW = Sidewalks.Pieces > 500 && Sidewalks.Metres > 5000f && probes >= 20 && solidHits >= probes * 0.8f;
                log.AppendLine($"pavements: {Sidewalks.Pieces} pieces, {Sidewalks.Metres / 1000f:F1} km of street sides, {solidHits}/{probes} probes stand on the pavement top -> {(okW ? "OK" : "FAIL")}");
            }
            // 3p) entrances: real doors, Tiefgarage ramps you can walk down, fences, gates, bollards
            {
                int downOk = 0;
                foreach (var bot in Entrances.RampBottoms)
                    if (Physics.Raycast(bot + Vector3.up * 1.5f, Vector3.down, out var hit, 3f) && Mathf.Abs(hit.point.y - bot.y) < 0.15f) downOk++;
                // and actually walk down each ramp from the street to its roller door
                int walkedOk = 0;
                var ccR = pc.GetComponent<CharacterController>();
                var startR = pc.transform.position;
                for (int ri = 0; ri < Entrances.RampTops.Count; ri++)
                {
                    Vector3 top = Entrances.RampTops[ri], bot = Entrances.RampBottoms[ri];
                    Vector3 dn = bot - top; dn.y = 0; float runL = dn.magnitude; dn /= runL;
                    Vector3 from = top - dn * 2.5f; from.y = world.GroundAt(from.x, from.z) + 0.3f;
                    float yawR = Mathf.Atan2(dn.x, dn.z) * Mathf.Rad2Deg;
                    pc.enabled = false; ccR.enabled = false; pc.transform.position = from; Physics.SyncTransforms();
                    pc.Face(yawR); ccR.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.15f);
                    pc.TestInput = Vector3.forward;
                    bool reached = false;
                    for (float t = 0; t < runL / 2.2f + 4f && !reached; t += Time.deltaTime)
                    {
                        pc.Face(yawR);
                        var hp = pc.transform.position - bot; float hy = hp.y; hp.y = 0;
                        reached = Vector3.Dot(pc.transform.position - top, dn) > runL - 1.2f && hp.magnitude < 2.2f && Mathf.Abs(hy) < 0.4f;
                        yield return null;
                    }
                    pc.TestInput = null;
                    if (reached) { walkedOk++; continue; }
                    var at = pc.transform.position;
                    float along = Vector3.Dot(at - top, dn);
                    string by = "-";
                    if (Physics.SphereCast(at + Vector3.up * 0.9f, 0.3f, pc.transform.forward, out var blkR, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                        by = $"{blkR.collider.name} (parent {(blkR.collider.transform.parent ? blkR.collider.transform.parent.name : "-")}) at y {blkR.point.y - at.y:0.00}";
                    log.AppendLine($"  ramp {ri} at ({top.x:0.0}, {top.z:0.0}): stuck {along:0.0} m past the top of {runL:0.0}, {at.y - bot.y:0.00} m above the door floor, blocked by {by}");
                }
                pc.enabled = false; ccR.enabled = false; pc.transform.position = startR; Physics.SyncTransforms(); ccR.enabled = true; pc.enabled = true;
                yield return null;
                // every garage door has a driveway to the street with nothing standing in it
                int driveClear = 0, driveShown = 0;
                foreach (var (door, ow, path) in Entrances.Driveways)
                {
                    bool clearD = true;
                    for (int k = 0; k + 1 < path.Count && clearD; k++)
                    {
                        Vector3 pa = path[k] + (k == 0 ? ow * 0.7f : Vector3.zero), pb = path[k + 1];
                        Vector3 dd = pb - pa; dd.y = 0; float lenD = dd.magnitude; if (lenD < 0.1f) continue; dd /= lenD;
                        Vector3 lo = new Vector3(pa.x, world.GroundAt(pa.x, pa.z) + 0.65f, pa.z), hi = lo + Vector3.up * 1.0f;
                        if (Physics.CapsuleCast(lo, hi, 0.3f, dd, out var hd, lenD, ~0, QueryTriggerInteraction.Ignore))
                        {
                            clearD = false;
                            if (driveShown++ < 8) log.AppendLine($"  driveway from ({door.x:0.0}, {door.z:0.0}) blocked by {hd.collider.name} (parent {(hd.collider.transform.parent ? hd.collider.transform.parent.name : "-")}) {hd.distance:0.0} m along leg {k}");
                        }
                    }
                    if (clearD) driveClear++;
                }
                log.AppendLine($"garage driveways: {Entrances.Driveways.Count} garage doors and ramps with a way to the street, {driveClear} clear all along, {Entrances.GaragesNoPath} doors left out with no way -> {(Entrances.Driveways.Count >= 20 && driveClear >= Entrances.Driveways.Count * 0.95f ? "OK" : "FAIL")}");
                bool okE = Entrances.Doors > 150 && Entrances.Ramps >= 10 && downOk == Entrances.Ramps && walkedOk == Entrances.Ramps && Entrances.FencePieces > 300 && Entrances.Gates > 20;
                log.AppendLine($"entrances: {Entrances.Doors} doors, {Entrances.Ramps} Tiefgarage ramps ({downOk} with a floor you stand on at the door, {walkedOk} walked down from the street), {Entrances.FencePieces} fence pieces ({Entrances.FenceMetres:F0} m), {Entrances.Gates} gates, {Entrances.BollardCount} bollards, {Entrances.GarageDoors} garage doors -> {(okE ? "OK" : "FAIL")}");
            }
            // 3q) Berlin junctions: rounded kerb corners you stand on, lowered kerbs, crossings, lights, signs; the frontage survey
            {
                int onTop = 0, probesJ = 0;
                for (int i = 0; i < Junctions.CornerSpots.Count && probesJ < 30; i += Mathf.Max(1, Junctions.CornerSpots.Count / 30))
                {
                    var at = Junctions.CornerSpots[i].at; probesJ++;
                    if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 3f) && Mathf.Abs(hit.point.y - at.y) < 0.08f) onTop++;
                }
                bool okJ = Junctions.Corners > 50 && Junctions.LoweredSpots > 100 && Sidewalks.LoweredPieces > 100 && Junctions.Lights >= 10 &&
                           Junctions.NameSigns > 20 && onTop >= probesJ * 0.8f && Entrances.SurveyDoors >= 40 && Entrances.SurveyFronts >= 30;
                log.AppendLine($"junctions: {Junctions.Corners} rounded corners ({onTop}/{probesJ} stand on the kerb corner), {Junctions.LoweredSpots} lowered kerbs ({Sidewalks.LoweredPieces} pieces), {Sidewalks.MouthPieces} across driveways, {Junctions.Zebras} zebras, {Junctions.Furts} marked crossings, {Junctions.Lights} traffic lights, {Junctions.GiveWays} give-way signs, {Junctions.NameSigns} street-name signs; survey {Entrances.SurveyBuildings} buildings, {Entrances.SurveyDoors} doors, {Entrances.SurveyFronts} front features -> {(okJ ? "OK" : "FAIL")}");
            }
            // 3j) the rain stops under any roof: in flat 407, in the loft factory, not out on the street
            {
                bool flat = Atmosphere.RoofAbove(h13.World(-4.6f, Site.LevelY(4) + 1.6f, 5.2f), pc.transform);
                bool loft = Factories.Points.TryGetValue("loft corridor 1", out var lc) && Atmosphere.RoofAbove(lc + Vector3.up * 1.6f, pc.transform);
                bool street = Atmosphere.RoofAbove(Site.ToWorld(20f, Site.GroundY + 1.7f, 50f), pc.transform);
                bool loftOut = Factories.Points.TryGetValue("loft street", out var ls) && Atmosphere.RoofAbove(ls + Vector3.up * 1.7f, pc.transform);
                bool okR = flat && loft && !street && !loftOut;
                log.AppendLine($"rain shelter: flat 407 {flat}, loft corridor {loft}, street {street}, outside the loft {loftOut} -> {(okR ? "OK" : "FAIL")}");
            }
            // 3k) dancing at a party: [N] on the disco floor starts it, walking stops it, and outside a party it does nothing
            {
                var dv = SecretParties.Find("disco");
                bool okD = false; string whyD = "no disco";
                if (dv != null)
                {
                    pc.enabled = false; cc.enabled = false; pc.transform.position = dv.Centre + Vector3.up * 0.1f; Physics.SyncTransforms(); cc.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.3f);
                    pc.TestDance = true;
                    yield return new WaitForSeconds(0.5f);
                    bool dancing = pc.Dancing && pc.Model != null && pc.Model.DanceStyle == "disco";
                    pc.TestInput = Vector3.forward;
                    yield return new WaitForSeconds(0.3f);
                    pc.TestInput = null;
                    bool stopped = !pc.Dancing;
                    pc.enabled = false; cc.enabled = false; pc.transform.position = Site.ToWorld(20f, Site.GroundY + 0.1f, 50f); Physics.SyncTransforms(); cc.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.2f);
                    pc.TestDance = true;
                    yield return new WaitForSeconds(0.3f);
                    bool outside = !pc.Dancing;
                    pc.TestDance = false;
                    okD = dancing && stopped && outside;
                    whyD = $"dancing on the disco floor {dancing}, walking stops it {stopped}, nothing outside a party {outside}";
                }
                log.AppendLine($"dance: {whyD} -> {(okD ? "OK" : "FAIL")}");
            }
            // 3h) the factory lofts: every floor, four people at home, and the corten stair tower can be climbed
            {
                int floorsL = Factories.FloorLevels.TryGetValue("loft", out var fl) ? fl.Length : 0;
                int floorsS = Factories.FloorLevels.TryGetValue("speicher", out var fs) ? fs.Length : 0;
                int people = Cast.FactoryResidents.Count;
                bool climbed = false; float rise = 0f;
                if (Factories.Points.TryGetValue("loft tower landing", out var land))
                {
                    var ccF = pc.GetComponent<CharacterController>();
                    pc.enabled = false; ccF.enabled = false;
                    pc.transform.position = land + Vector3.up * 0.1f; Physics.SyncTransforms();
                    var up = Factories.At(Factories.LoftId, 1.3f, 0, 22f) - Factories.At(Factories.LoftId, 1.3f, 0, 17.3f);
                    pc.Face(Mathf.Atan2(up.x, up.z) * Mathf.Rad2Deg);
                    ccF.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.3f);
                    float y0 = pc.transform.position.y;
                    pc.TestInput = Vector3.forward;
                    for (float t = 0; t < 3.2f; t += Time.deltaTime) yield return null;
                    pc.TestInput = null;
                    rise = pc.transform.position.y - y0;
                    climbed = rise > 1.4f;
                }
                bool okF = floorsL == 4 && floorsS == 6 && people == 4 && climbed && Factories.OpenFlats.Count == 4;
                log.AppendLine($"factories: loft {floorsL} floors, Speicher {floorsS} floors, {Factories.OpenFlats.Count} open flats, {people} people at home, stairs climbed {rise:0.00} m -> {(okF ? "OK" : "FAIL")}");
            }
            // 3i) the paddle boards float, the shore path has its fenced gardens, benches and houseboats
            {
                int floating = 0;
                foreach (var b in Boat.Sups) if (world.GroundAt(b.transform.position.x, b.transform.position.z) < gm.Flood.LevelAt(b.transform.position) - 0.2f) floating++;
                float benchGap = float.MaxValue;
                for (int bi = 0; bi < ShoreGardens.BenchSpots.Count; bi++)
                    for (int bj = bi + 1; bj < ShoreGardens.BenchSpots.Count; bj++)
                        benchGap = Mathf.Min(benchGap, Vector3.Distance(ShoreGardens.BenchSpots[bi], ShoreGardens.BenchSpots[bj]));
                bool okS = Boat.Sups.Count == 3 && floating == 3 && ShoreGardens.Fences > 40 && ShoreGardens.Hedges > 20 && ShoreGardens.Benches > 4 && ShoreGardens.Houseboats == 3 && benchGap >= 15f;
                log.AppendLine($"shore: {Boat.Sups.Count} paddle boards ({floating} afloat), {ShoreGardens.Fences} fence panels, {ShoreGardens.Hedges} hedge pieces, {ShoreGardens.Benches} benches (closest two {benchGap:0} m apart), {ShoreGardens.Houseboats} houseboats -> {(okS ? "OK" : "FAIL")}");
            }
            // 3k) the secret parties: five venues with 10-15 people and a keeper each, five boats afloat, the cellars dry
            //     while the street is, and none of it on the map
            {
                var sbP = new System.Text.StringBuilder();
                int goodP = 0, afloatP = 0, dryP = 0, cellars = 0;
                bool streetDry = gm.Flood.Outer <= Site.GroundY;
                foreach (var v in SecretParties.Venues)
                {
                    int g = PartyCast.GuestCount(v.Key);
                    bool kp = PartyCast.Keepers.ContainsKey(v.Key);
                    if (g >= 10 && g <= 15 && kp) goodP++;
                    if (v.Basement)
                    {
                        // the club, and (BUNKER) the Keller corridor and the stairs: all dry while the street is
                        cellars++;
                        bool pDry = true;
                        foreach (var pr in v.Dry)
                        {
                            var pq = v.W(pr.center.x, v.FloorY + 0.5f, pr.center.y);
                            pDry &= SecretParties.InBasement(pq) && (!streetDry || gm.Flood.LevelAt(pq) < v.FloorY);
                        }
                        if (pDry && v.Dry.Count > 0) dryP++;
                    }
                    sbP.Append($"{v.Key} {(v.Basement ? "cellar" : "roof")} {g}{(kp ? "+keeper" : "")}; ");
                }
                foreach (var b in PartyCast.Vehicles) if (world.GroundAt(b.transform.position.x, b.transform.position.z) < gm.Flood.LevelAt(b.transform.position) - 0.3f) afloatP++;
                bool hiddenP = PartyCast.HiddenFromMap();
                int lockedP = 0, doorsP = 0;
                foreach (var b in PartyCast.Vehicles) if (!gm.Is(b.KeyFlag)) lockedP++;
                foreach (var pdoor in FindObjectsByType<Door>(FindObjectsSortMode.None)) if (pdoor.transform.parent != null && pdoor.transform.parent.name.StartsWith("Party door ")) doorsP++;
                bool okP = SecretParties.Venues.Count == 5 && goodP == 5 && PartyCast.Keepers.Count == 5 && PartyCast.Vehicles.Count == 5 && afloatP == 5 && cellars >= 2 && dryP == cellars && hiddenP && lockedP == 5 && doorsP == 4;
                log.AppendLine($"parties: {SecretParties.Venues.Count} venues ({sbP}), {PartyCast.Keepers.Count} keepers, {PartyCast.Vehicles.Count} boats ({afloatP} afloat, {lockedP} locked), {doorsP} street doors, cellars dry {dryP}/{cellars}, hidden from map {hiddenP} -> {(okP ? "OK" : "FAIL")}");
            }
            // 3l) the bigger EDEKA: take drinks from the fridges, pay at Kasse 1, drink one (beer sways the view);
            //     the police cordon past it turns you back; URBAyN sits on its real facade at Flaschenkai
            {
                var ed = Shops.Find("EDEKA");
                Interactable Spot(string n) => Shops.ShopSpots.Find(i => i && i.name == "Spot " + n);
                Groceries.Reset();
                var pils = Spot("Fridge Pils"); var mate = Spot("Fridge Mate"); var kasse = Spot("Kasse 1");
                bool spots = pils && mate && kasse && Spot("Chips") && Spot("Brezel");
                bool payHidden = kasse && !kasse.Available();
                if (spots) { pils.Use(); pils.Use(); mate.Use(); }
                bool inBasket = Groceries.BasketCount == 3 && Groceries.Consume() == false;
                bool canPay = kasse && kasse.Available();
                if (canPay) kasse.Use();
                bool paid = Groceries.BagCount == 3 && Groceries.BasketCount == 0;
                bool drank = Groceries.Consume();
                bool tipsy = Groceries.Tipsy > 0.1f && Groceries.BeersDrunk == 1 && Groceries.BagCount == 2;
                Groceries.Reset();
                bool big = ed != null && ed.width >= 26f && ed.depth >= 18f;
                bool okE = big && spots && payHidden && inBasket && canPay && paid && drank && tipsy && Shops.EdekaFridges == 7;
                log.AppendLine($"edeka shopping: room {(ed != null ? ed.width : 0):0.0} x {(ed != null ? ed.depth : 0):0.0} m, {Shops.EdekaFridges} fridges, spots {spots}, basket {inBasket}, paid {paid}, drank {drank}, tipsy {tipsy} -> {(okE ? "OK" : "FAIL")}");

                // the cordon: walk west at the Alt-Stralau checkpoint and get turned back
                bool okK = false; float past = 999f;
                if (Cordon.Walls.Count > 0)
                {
                    var start = pc.transform.position;
                    var cw = new Vector3(Cordon.West.x, 0, Cordon.West.y); var cd = new Vector3(Cordon.Along.x, 0, Cordon.Along.y);
                    var c0 = Cordon.OfficerSpot + cw * 1.6f + cd * 1.8f;
                    var from = c0 - cw * 6f;
                    from.y = world.GroundAt(from.x, from.z) + 0.1f;
                    var ccK = pc.GetComponent<CharacterController>();
                    pc.enabled = false; ccK.enabled = false; pc.transform.position = from; Physics.SyncTransforms();
                    pc.Face(Mathf.Atan2(cw.x, cw.z) * Mathf.Rad2Deg);
                    ccK.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.3f);
                    pc.TestInput = Vector3.forward;
                    for (float t = 0; t < 4f; t += Time.deltaTime) { past = Mathf.Max(past == 999f ? -999f : past, Cordon.Past(pc.transform.position)); yield return null; }
                    pc.TestInput = null;
                    float moved = Vector3.Distance(from, pc.transform.position);
                    okK = past < 0.5f && moved > 2f && Cordon.Panels > 20 && Cordon.Vans.Count >= 1;
                    pc.enabled = false; ccK.enabled = false; pc.transform.position = start; Physics.SyncTransforms(); ccK.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.2f);
                }
                log.AppendLine($"cordon: {Cordon.Walls.Count} walls, {Cordon.Panels} barrier panels, {Cordon.Vans.Count} police vans, furthest past the line {past:0.00} m -> {(okK ? "OK" : "FAIL")}");

                var ub = Shops.Find("URBAyN Berlin");
                float ud = ub != null ? Vector2.Distance(ub.c, new Vector2(-23.0f, 503.6f)) : 999f;
                float facing = ub != null ? Vector2.Dot(ub.n, new Vector2(0.47f, 0.88f)) : 0f;
                bool okU = ud < 12f && facing > 0.8f && !float.IsNaN(ub.floorY);
                log.AppendLine($"urbayn: {ud:0.0} m from the OSM point, facing Flaschenkai {facing:0.00} -> {(okU ? "OK" : "FAIL")}");
                float waterClear = IronBridge.DeckY - 0.75f - 0.4f;
                bool okPB = IronBridge.Panels > 40 && IronBridge.DeckY > IronBridge.EndA.y + 1.5f && waterClear > 2.5f &&
                            Mathf.Abs(IronBridge.EndA.y - world.GroundAt(IronBridge.EndA.x, IronBridge.EndA.z)) < 1f &&
                            Mathf.Abs(IronBridge.EndB.y - world.GroundAt(IronBridge.EndB.x, IronBridge.EndB.z)) < 1f;
                log.AppendLine($"parkwegbrücke: {IronBridge.Panels} lattice panels, ends {IronBridge.EndA.y:0.00}/{IronBridge.EndB.y:0.00}, crown {IronBridge.DeckY:0.00}, {waterClear:0.00} m over the water -> {(okPB ? "OK" : "FAIL")}");
            }
            // 3j) the secret Spreetunnel: the door opens, the lift goes down to Ewald and back up; it is not on the map
            {
                var start = pc.transform.position;
                bool hidden = !Spreetunnel.DoorOpen;
                Spreetunnel.Ride(true);
                yield return new WaitForSeconds(0.4f);
                var below = pc.transform.position;
                bool down = below.y < Spreetunnel.Floor + 1f && Spreetunnel.Inside(below) && gm.Flood.LevelAt(below) < below.y - 1f;
                float toEwald = Cast.TunnelMan != null ? Vector3.Distance(below, Cast.TunnelMan.transform.position) : 999f;
                Spreetunnel.Ride(false);
                yield return new WaitForSeconds(0.4f);
                bool up = pc.transform.position.y > Site.GroundY - 1f;
                { var ccT = pc.GetComponent<CharacterController>(); pc.enabled = false; ccT.enabled = false; pc.transform.position = start; Physics.SyncTransforms(); ccT.enabled = true; pc.enabled = true; }
                bool okT = hidden && down && up && toEwald < 30f;
                log.AppendLine($"spreetunnel: door shut at start {hidden}, lift down {down} (y {below.y:0.0}, dry), Ewald {toEwald:0.0} m away, back up {up}; street trees pruned {WorldBuilder.StreetTrees} -> {(okT && WorldBuilder.StreetTrees > 100 ? "OK" : "FAIL")}");
            }
            // 3k) street families: people and dogs on every street of the peninsula, nobody past the police line, everyone talkable
            {
                int nP = StreetFamilies.People.Count, nK = StreetFamilies.Children, nD = StreetFamilies.Dogs.Count, nS = StreetFamilies.StreetCount;
                int beyondSF = StreetFamilies.BeyondCordon(), muteSF = StreetFamilies.NotTalkable();
                bool okSF = nP >= 60 && nP <= 90 && nK >= 10 && nD >= 15 && nD <= 25 && nS >= 15 && beyondSF == 0 && muteSF == 0
                    && StreetFamilies.Keks != null && StreetFamilies.Paule != null && StreetFamilies.Lotte != null && StreetFamilies.Yilmaz != null;
                log.AppendLine($"street families: {nP} people ({nK} children), {nD} dogs, on {nS} streets, {(beyondSF == 0 ? "none" : beyondSF.ToString())} beyond the cordon, {(muteSF == 0 ? "all talkable" : muteSF + " not talkable")} -> {(okSF ? "OK" : "FAIL")}");
            }
            // 3m) the Dorfkirche: the west door opens, you walk in through the tower, the four people are inside, the puzzle
            //     chain is driven through the real props and the chest's keypad, and the church punt is locked before and
            //     ready after, afloat and clear; no map marker appears on the way
            {
                var startC = pc.transform.position;
                var ccC = pc.GetComponent<CharacterController>();
                var markerC = gm.Marker;
                bool builtC = ChurchInterior.Built && ChurchInterior.EntranceDoor != null;
                bool shutC = builtC && !ChurchInterior.EntranceDoor.IsOpen;
                if (builtC) ChurchInterior.EntranceDoor.Toggle();
                yield return new WaitForSeconds(0.6f);
                bool openC = builtC && ChurchInterior.EntranceDoor.IsOpen;
                bool insideC = false; float walkedC = 0f;
                if (builtC)
                {
                    var hingeC = ChurchInterior.Local(ChurchInterior.EntranceDoor.transform.parent.position);
                    var fromC = ChurchInterior.World(hingeC.x - 3.0f, ChurchInterior.G + 0.1f, 0.0f);
                    float yawC = ChurchInterior.YawOf(1f, 0f);
                    pc.enabled = false; ccC.enabled = false; pc.transform.position = fromC; Physics.SyncTransforms();
                    pc.Face(yawC); ccC.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.3f);
                    pc.TestInput = Vector3.forward;
                    for (float t = 0; t < 7f && !insideC; t += Time.deltaTime)
                    {
                        pc.Face(yawC);
                        insideC = ChurchInterior.InNave(pc.transform.position) && ChurchInterior.Local(pc.transform.position).x > -6.5f;
                        yield return null;
                    }
                    pc.TestInput = null;
                    walkedC = Vector3.Distance(fromC, pc.transform.position);
                    if (!insideC) log.AppendLine($"  church walk ended at local {ChurchInterior.Local(pc.transform.position)} y {pc.transform.position.y - ChurchInterior.G:0.00} above G, ground {world.GroundAt(pc.transform.position.x, pc.transform.position.z) - ChurchInterior.G:0.00}");
                    if (!insideC && Physics.SphereCast(pc.transform.position + Vector3.up * 0.9f, 0.3f, pc.transform.forward, out var blk, 1.5f, ~0, QueryTriggerInteraction.Ignore))
                        log.AppendLine($"  church walk blocked by {blk.collider.name} (parent {(blk.collider.transform.parent ? blk.collider.transform.parent.name : "-")}) at local {ChurchInterior.Local(blk.point)}");
                }
                // up the gallery stair to the organ: there must be room to stand under the ceiling
                bool galleryC = false; string galleryWhy = "";
                if (builtC)
                {
                    float yawUp = ChurchInterior.YawOf(-1f, 0f);
                    pc.enabled = false; ccC.enabled = false; pc.transform.position = ChurchInterior.World(-0.9f, ChurchInterior.F + 0.05f, 4.3f); Physics.SyncTransforms();
                    pc.Face(yawUp); ccC.enabled = true; pc.enabled = true;
                    yield return new WaitForSeconds(0.3f);
                    pc.TestInput = Vector3.forward;
                    for (float t = 0; t < 6f && ChurchInterior.Local(pc.transform.position).x > -5.4f; t += Time.deltaTime) { pc.Face(yawUp); yield return null; }
                    float yawOrgan = ChurchInterior.YawOf(0f, -1f);
                    for (float t = 0; t < 1.6f; t += Time.deltaTime) { pc.Face(yawOrgan); yield return null; }
                    pc.TestInput = null;
                    var lg = ChurchInterior.Local(pc.transform.position);
                    float upY = pc.transform.position.y - ChurchInterior.F;
                    bool room = !Physics.Raycast(pc.transform.position + Vector3.up * 0.5f, Vector3.up, 1.6f, ~0, QueryTriggerInteraction.Ignore);
                    galleryC = upY > 2.1f && lg.x < -4.7f && lg.y < 4.0f && room;
                    galleryWhy = $"ended at local ({lg.x:0.0}, {lg.y:0.0}), {upY:0.00} m above the nave floor, headroom {(room ? "ok" : "blocked")}, ceiling {ChurchInterior.C - ChurchInterior.F - 2.25f:0.00} m above the gallery";
                }
                log.AppendLine($"church gallery: walked up to the organ {galleryC} ({galleryWhy}) -> {(galleryC ? "OK" : "FAIL")}");
                int pplC = 0; foreach (var n in ChurchCast.People) if (n != null && ChurchInterior.InChurch(n.transform.position)) pplC++;
                Interactable SpotC(string k) => ChurchCast.Spots.TryGetValue(k, out var it) ? it : null;
                var punt = ChurchCast.Punt;
                var puntUse = punt != null ? punt.GetComponentInChildren<Interactable>() : null;
                bool lockedC = punt != null && !gm.Is(ChurchCast.BoatFlag) && puntUse != null && puntUse.Prompt() == punt.LockedPrompt;
                if (puntUse != null) puntUse.Use();
                lockedC &= punt != null && !punt.Driving;
                var sac = ChurchInterior.SacristyDoor;
                if (sac != null) sac.Toggle();
                bool sacLockedC = sac != null && !sac.IsOpen;
                if (ChurchCast.Sexton != null)
                {
                    gm.StartDialogue(ChurchCast.Sexton);
                    gm.ChooseOption("Is there any way");
                    gm.ChooseOption("Can I get into the sacristy");
                    gm.EndDialogue();
                }
                bool sacKeyC = gm.Has("church_sacristy");
                if (sac != null) sac.Toggle();
                bool sacOpenC = sac != null && sac.IsOpen;
                bool Read(string k, string want) { var it = SpotC(k); if (it == null) return false; it.Use(); bool ok = gm.NoteText != null && gm.NoteText.Contains(want); gm.CloseNote(); return ok; }
                bool regC = Read("Parish register", "St. Peter's window");
                bool plaqueC = Read("Plaque keys", "1 8 4 7") && Read("Plaque ship", "1853");
                bool hymnC = Read("Hymn board", "47");
                var chest = SpotC("Fischertruhe");
                bool wrongC = false, chestC = false;
                if (chest != null)
                {
                    chest.Use();
                    foreach (var d in "1853") gm.KeypadPress(d.ToString());
                    gm.KeypadPress("OK");
                    wrongC = !ChurchCast.ChestOpen && !gm.Has("church_key");
                    foreach (var d in ChurchCast.Code) gm.KeypadPress(d.ToString());
                    gm.KeypadPress("OK");
                    chestC = ChurchCast.ChestOpen && gm.Has("church_key") && !gm.KeypadOpen;
                    gm.CloseKeypad();
                }
                bool notYetC = !gm.Is(ChurchCast.BoatFlag);
                var oarsSpot = SpotC("Oars");
                bool oarsHiddenC = oarsSpot != null && !oarsSpot.Available();
                SpotC("Bell")?.Use();
                bool rungC = ChurchCast.BellRung;
                if (oarsSpot != null && oarsSpot.Available()) oarsSpot.Use();
                bool oarsC = gm.Has("church_oars");
                var gateC = ChurchInterior.GateDoor;
                if (gateC != null) gateC.Toggle();
                bool gateOpenC = gateC != null && gateC.IsOpen;
                bool readyC = punt != null && gm.Is(ChurchCast.BoatFlag) && puntUse != null && puntUse.Prompt() == punt.ReadyPrompt;
                float waterC = punt != null ? gm.Flood.LevelAt(punt.transform.position) : 0f;
                bool afloatC = punt != null && world.GroundAt(punt.transform.position.x, punt.transform.position.z) < Mathf.Min(-1.4f, waterC - 0.3f) && Mathf.Abs(punt.transform.position.y - waterC) < 0.5f;
                bool clearC = punt != null && !punt.WouldHit(punt.transform.position, waterC);
                bool noMarkerC = gm.Marker == markerC;
                yield return new WaitForSeconds(0.3f);
                pc.enabled = false; ccC.enabled = false; pc.transform.position = startC; Physics.SyncTransforms(); ccC.enabled = true; pc.enabled = true;
                bool okCh = shutC && openC && insideC && pplC == 4 && lockedC && sacLockedC && sacKeyC && sacOpenC && regC && plaqueC && hymnC && wrongC && chestC && notYetC
                            && oarsHiddenC && rungC && oarsC && gateOpenC && readyC && afloatC && clearC && noMarkerC;
                log.AppendLine($"church: door shut {shutC} -> open {openC}, walked in {insideC} ({walkedC:0.0} m), {pplC}/4 people inside, punt locked before {lockedC}, " +
                               $"sacristy locked {sacLockedC} -> key from the sexton {sacKeyC} -> open {sacOpenC}, register {regC}, plaques {plaqueC}, hymn board {hymnC}, wrong code refused {wrongC}, " +
                               $"chest {ChurchCast.Code} open {chestC}, oars out of reach {oarsHiddenC}, bell rung {rungC}, oars {oarsC}, Fischerpforte open {gateOpenC}, punt ready {readyC}, " +
                               $"afloat {afloatC} (water {waterC:0.00}), clear {clearC}, no marker {noMarkerC} -> {(okCh ? "OK" : "FAIL")}");
            }
            // 3e) the care home: 20 residents (each with a room), 2 nurses, the TV news about the north under water
            {
                int res = Cast.CareResidents.Count, nur = Cast.CareNurses.Count;
                var names = new HashSet<string>();
                foreach (var rm in Shops.CareRooms) names.Add(rm.name);
                bool tv = Shops.CareTv != null && System.String.Join(" ", World.TvNews.Lines).Contains("Finland") && World.TvNews.Lines[0].Contains("Denmark");
                int sitting = 0; foreach (var n in Cast.CareResidents) if (n.Body.Sitting) sitting++;
                bool pic = World.TvNews.I != null && World.TvNews.I.PictureUpdates();
                bool okC = res >= 20 && nur == 2 && names.Count >= 20 && tv && pic && sitting >= 20;
                log.AppendLine($"care home: {res} residents ({sitting} sitting), {names.Count} rooms with name plates, {nur} nurses, TV news {tv}, TV picture moving {pic} ({World.TvNews.I?.Frames ?? 0} frames) -> {(okC ? "OK" : "FAIL")}");
            }

            // 4) fall into the Spree off the shore path and swim back to land
            var shore = Site.ToWorld(30f, 0f, -26.9f);
            float zIn = -26.9f;
            for (float z = -30f; z > -60f; z -= 0.5f)   // first point out in deep water
            {
                var w = Site.ToWorld(30f, 0f, z);
                float gr = world.GroundAt(w.x, w.z);
                if (gm.Flood.LevelAt(new Vector3(w.x, gr, w.z)) - gr > 2.2f) { zIn = z - 3f; break; }
            }
            var water = Site.ToWorld(30f, 0f, zIn);
            float lvl = gm.Flood.LevelAt(water);
            pc.enabled = false; cc.enabled = false;
            pc.transform.position = new Vector3(water.x, lvl - 1.4f, water.z);
            Physics.SyncTransforms();
            cc.enabled = true; pc.enabled = true;
            float spreeYaw = Mathf.Atan2((shore - water).x, (shore - water).z) * Mathf.Rad2Deg;
            yield return new WaitForSeconds(0.6f);
            bool swam = pc.Swimming;
            int climbs0 = pc.Climbs;
            pc.TestInput = Vector3.forward;
            float tt = 0;
            while (tt < 25f && (pc.Swimming || pc.WaterDepth > 0.3f)) { pc.Face(spreeYaw); tt += Time.deltaTime; yield return null; }
            for (float t2 = 0; t2 < 1f; t2 += Time.deltaTime) { pc.Face(spreeYaw); yield return null; }
            pc.TestInput = null;
            yield return new WaitForSeconds(0.3f);
            var sp = Site.ToLocal2(pc.transform.position);
            ok = swam && !pc.Swimming && pc.WaterDepth < 0.3f && gm.Phase == Phase.Playing;
            for (float z = zIn; z < -22f; z += 1f)
            {
                var w = Site.ToWorld(30f, 0f, z);
                float topY = Physics.Raycast(new Vector3(w.x, 20f, w.z), Vector3.down, out var hh, 40f, ~0, QueryTriggerInteraction.Ignore) ? hh.point.y : float.NaN;
                log.AppendLine($"  profile z {z:0}: ground {world.GroundAt(w.x, w.z):0.00} collider {topY:0.00} ({(hh.collider ? hh.collider.name : "-")}) water {gm.Flood.LevelAt(w):0.00}");
            }
            log.AppendLine($"Spree at site z {zIn:0.0} (swimming {swam}) -> back on land after {tt:0.0}s at site ({sp.x:0.0}, {sp.y:0.0}), climbs {pc.Climbs - climbs0} (last miss: {pc.LastClimbFail}), water depth {pc.WaterDepth:0.00}, phase {gm.Phase} -> {(ok ? "OK" : "FAIL")}");
            cam.position = pc.transform.position + Vector3.up * 1.6f;
            pc.enabled = false;
            cam.rotation = Quaternion.LookRotation((water - shore).normalized + Vector3.down * 0.25f);
            yield return new WaitForSeconds(0.4f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "15b_back_on_the_shore_path.png"));
            yield return new WaitForSeconds(0.3f);
            // 6) get into the 347 at Glasbläserallee, drive it 5 s, get out again
            DrivableBus bus = null;
            foreach (var b in DrivableBus.All) if (b.Line == "347") bus = b;
            if (bus != null)
            {
                Place(h13.Root.InverseTransformPoint(bus.transform.position + bus.transform.right * 2.5f), 0f);
                yield return new WaitForSeconds(0.3f);
                Vector3 b0 = bus.transform.position;
                bus.GetIn();
                bool inBus = pc.InVehicle;
                bus.TestInput = new Vector2(0f, 1f);
                yield return new WaitForSeconds(3.5f);
                pc.enabled = true;
                yield return null;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "55c_driving_the_347.png"));
                yield return new WaitForSeconds(1.5f);
                float topSpeed = bus.Speed;
                bus.TestInput = null;
                float moved = Vector3.Distance(b0, bus.transform.position);
                float hover = bus.transform.position.y - world.GroundAt(bus.transform.position.x, bus.transform.position.z);
                bus.GetOut();
                yield return new WaitForSeconds(0.3f);
                ok = inBus && moved > 8f && !pc.InVehicle && Mathf.Abs(hover) < 1.0f;
                log.AppendLine($"bus 347: in {inBus}, moved {moved:0.0} m (speed {topSpeed:0.0} m/s), {hover:+0.00;-0.00} m above ground, out again {!pc.InVehicle} -> {(ok ? "OK" : "FAIL")}");
            }
            else log.AppendLine("bus 347: not found -> FAIL");

            // 7) a garden fence (same collider as the allotment and courtyard fences): walking into it stops you, a jump clears it
            if (bus != null)
            {
                Vector3 away = bus.transform.right; away.y = 0; away.Normalize();
                Vector3 p0 = pc.transform.position;
                float g0 = world.GroundAt(p0.x, p0.z);
                Vector3 fc = p0 + away * 2.5f;
                Vector3 side = Vector3.Cross(Vector3.up, away);
                var fcols = new FenceColliders();
                fcols.Add(new Vector2(fc.x - side.x * 2f, fc.z - side.z * 2f), new Vector2(fc.x + side.x * 2f, fc.z + side.z * 2f), g0);
                var holder = new GameObject("Test fence");
                fcols.Build("Test fence collider", holder.transform);
                Physics.SyncTransforms();
                float yawAway = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                pc.Face(yawAway); pc.TestInput = Vector3.forward;
                for (float t2 = 0; t2 < 1.5f; t2 += Time.deltaTime) { pc.Face(yawAway); yield return null; }
                float blockedAt = Vector3.Dot(pc.transform.position - p0, away);
                pc.TestJump = true;
                for (float t2 = 0; t2 < 1.4f; t2 += Time.deltaTime) { pc.Face(yawAway); yield return null; }
                pc.TestInput = null;
                float after = Vector3.Dot(pc.transform.position - p0, away);
                ok = blockedAt < 2.5f && after > 2.8f;
                log.AppendLine($"garden fence ({FenceColliders.Height:0.00} m): walking stops at {blockedAt:0.00} m (fence at 2.5), after a jump {after:0.00} m -> {(ok ? "OK" : "FAIL")}");
                Destroy(holder);
            }

            cc.enabled = false;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "move_test.txt"), log.ToString());
        }

        /// <summary>
        /// The secret parties: walks from the street through each street door (BUNKER down to the club, the three roofs up
        /// the stairwell onto the deck), then runs every party's puzzle chain through the real dialogue and interactables
        /// and checks that its boat is locked until the last step.
        /// </summary>
        IEnumerator PartyTest(string dir, GameManager gm)
        {
            var log = new System.Text.StringBuilder();
            SetElapsed(gm, 150f);
            var pc = gm.Player;
            var cc = pc.GetComponent<CharacterController>();
            gm.Companion.Wait();
            void Place(Vector3 p, float yaw)
            {
                pc.enabled = false; cc.enabled = false;
                pc.transform.position = p;
                Physics.SyncTransforms();
                pc.Face(yaw);
                cc.enabled = true; pc.enabled = true;
            }
            IEnumerator Go(Vector3 target, float max)
            {
                float t = 0;
                while (t < max)
                {
                    var d = target - pc.transform.position; d.y = 0;
                    if (d.magnitude < 0.3f) break;
                    pc.Face(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                    pc.TestInput = Vector3.forward;
                    t += Time.deltaTime;
                    yield return null;
                }
                pc.TestInput = null;
            }
            Door StreetDoor(string key)
            {
                foreach (var d in FindObjectsByType<Door>(FindObjectsSortMode.None))
                    if (d.transform.parent != null && d.transform.parent.name == "Party door " + key) return d;
                return null;
            }

            // 1) walking in from the street
            foreach (var v in SecretParties.Venues)
            {
                if (!v.HasDoor) continue;
                var door = StreetDoor(v.Key);
                bool shut = door != null && !door.IsOpen;
                Place(v.DW(0, v.G + 0.1f, 2.2f), v.Yaw(0, -1));
                yield return new WaitForSeconds(0.2f);
                // the door is shut: walking into it gets you nowhere
                yield return Go(v.DW(0, v.G, -1.0f), 1.2f);
                bool blocked = v.Door.Local(new Vector2(pc.transform.position.x, pc.transform.position.z)).y > -0.1f;
                if (door != null && !door.IsOpen) door.Toggle();
                yield return new WaitForSeconds(0.7f);
                var path = new List<Vector3>();
                if (v.Basement)
                {
                    path.Add(v.DW(0, 0, -1.2f)); path.Add(v.DW(0, 0, -2.6f));
                    path.Add(v.DW(0, 0, -7.6f)); path.Add(v.DW(-0.1f, 0, -17.0f)); path.Add(v.DW(-0.1f, 0, -18.8f));
                }
                else
                {
                    var sd = v.Door;
                    float cf = SecretParties.CoreFront, cb = sd.CoreBack, L = SecretParties.Landing;
                    path.Add(v.DW(0, 0, -1.2f)); path.Add(v.DW(0, 0, cf - 0.6f)); path.Add(v.DW(-0.72f, 0, cf - 0.6f));
                    for (int j = 0; j < sd.Flights; j++)
                    {
                        if (j % 2 == 0) { path.Add(v.DW(-0.72f, 0, cb + 0.6f)); if (j < sd.Flights - 1) path.Add(v.DW(0.72f, 0, cb + 0.6f)); }
                        else { path.Add(v.DW(0.72f, 0, cf - 0.6f)); path.Add(v.DW(-0.72f, 0, cf - 0.6f)); }
                    }
                    path.Add(v.DW(0, 0, cb + 0.5f)); path.Add(v.DW(0, 0, cb - 0.8f)); path.Add(v.DW(0, 0, cb - 2.4f));
                }
                int reached = 0;
                foreach (var wp in path)
                {
                    yield return Go(wp, 9f);
                    var dd = wp - pc.transform.position; dd.y = 0;
                    if (dd.magnitude < 0.5f) reached++; else break;
                }
                yield return new WaitForSeconds(0.3f);
                var pos = pc.transform.position;
                var l = v.Local(pos);
                bool there = v.Area.Contains(l) && Mathf.Abs(pos.y - v.FloorY) < 0.35f;
                if (v.Basement) there &= SecretParties.InBasement(pos) && gm.Flood.LevelAt(pos) < v.FloorY;
                bool okW = shut && blocked && reached == path.Count && there;
                log.AppendLine($"walk {v.Key}: street door shut {shut}, blocks {blocked}, {reached}/{path.Count} waypoints, end local ({l.x:0.0}, {l.y:0.0}) at {pos.y - v.FloorY:+0.00;-0.00} m from the {(v.Basement ? "club floor" : "deck")} -> {(okW ? "OK" : "FAIL")}");
            }
            cc.enabled = false;

            // 2) the puzzle chains
            Interactable Find(string objName)
            {
                foreach (var it in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                    for (var t = it.transform; t != null; t = t.parent)
                        if (t.name == objName) return it;
                return null;
            }
            void Use(string objName)
            {
                var it = Find(objName);
                if (it == null) { log.AppendLine($"  MISSING interactable '{objName}'"); return; }
                string prompt = it.Prompt();
                it.Use();
                string toast = gm.Toasts.Count > 0 ? gm.Toasts[gm.Toasts.Count - 1].text : "";
                string note = gm.NoteText != null ? " | note: " + gm.NoteText.Split('\n')[0] : "";
                gm.CloseNote();
                log.AppendLine($"  use '{objName}' [{prompt}] -> {toast}{note}");
            }
            void Talk(string key, string name, string option)
            {
                Npc npc = null;
                if (PartyCast.Guests.TryGetValue(key, out var list)) npc = list.Find(n => n.Name == name);
                if (npc == null) { log.AppendLine($"  MISSING {name}"); return; }
                gm.StartDialogue(npc);
                bool ok = gm.ChooseOption(option);
                log.AppendLine(ok ? $"  {name} > {option} -> \"{gm.DialogueText}\"" : $"  OPTION NOT AVAILABLE: {name} > {option}");
                gm.EndDialogue();
            }
            void Code(string code) { foreach (var c in code) gm.KeypadPress(c.ToString()); gm.KeypadPress("OK"); }
            var allOk = true;
            foreach (var key in new[] { "techno", "jazz", "disco", "samba", "gala" })
            {
                var boat = PartyCast.BoatOf(key);
                if (boat == null) { log.AppendLine($"puzzle {key}: NO BOAT -> FAIL"); allOk = false; continue; }
                var hullIt = boat.GetComponentInChildren<Interactable>();
                bool early = false;
                void Step() { early |= gm.Is(boat.KeyFlag); }
                log.AppendLine($"puzzle {key}: boat {boat.BoatName} prompt at start \"{hullIt.Prompt()}\"");
                switch (key)
                {
                    case "techno":
                        Use("Clue techno locker"); Code("1234");
                        log.AppendLine($"  wrong code -> keypad still open {gm.KeypadOpen}"); gm.CloseKeypad(); Step();
                        Talk("techno", "Nadja", "Is there any way off this island?"); Step();
                        Talk("techno", "Mehmet", "Nadja says you know her locker code."); Step();
                        Use("Clue techno setlist"); Step();
                        Use("Clue techno locker"); Code(PartyCast.TechnoCode); Step();
                        log.AppendLine($"  key {gm.Has("jetskikey")}, keypad open {gm.KeypadOpen}");
                        Talk("techno", "Petra", "Nadja says there's petrol behind your bar."); Step();
                        Use("Clue techno canister");
                        break;
                    case "jazz":
                        Talk("jazz", "Otto", "Is there any way off this island?"); Step();
                        Use("Clue jazz coats"); Step();
                        Talk("jazz", "Wilhelm", "Otto says you have his cloakroom ticket."); Step();
                        Use("Clue jazz coats");
                        break;
                    case "disco":
                        Talk("disco", "Dieter", "Is there any way off this island?"); Step();
                        Talk("disco", "Ronny", "Dieter says you're wearing his skates."); Step();
                        Use("Clue disco padlock"); Code("1979"); gm.CloseKeypad(); Step();
                        Use("Clue disco padlock"); Code(PartyCast.DiscoCode);
                        break;
                    case "samba":
                        Talk("samba", "Joana", "Is there any way off this island?"); Step();
                        Use("Clue samba trunk"); Step();
                        Use("Clue samba board"); Step();
                        Talk("samba", "Kwabena", "The board says you have the trunk key."); Step();
                        Use("Clue samba trunk");
                        break;
                    default:
                        Talk("gala", "Konstantin", "Is there any way off this island?"); Step();
                        Use("Clue gala piano"); Step();
                        Talk("gala", "Gustav", "A glass for Leopold, please."); Step();
                        Talk("gala", "Leopold", "This is from Gustav's tower."); Step();
                        Use("Clue gala piano");
                        break;
                }
                bool ready = gm.Is(boat.KeyFlag);
                bool okQ = !early && ready && hullIt.Prompt() == boat.ReadyPrompt;
                allOk &= okQ;
                log.AppendLine($"  boat locked until the last step {!early}, usable at the end {ready} (\"{hullIt.Prompt()}\") -> {(okQ ? "OK" : "FAIL")}");
            }
            log.AppendLine($"puzzles: {(allOk ? "OK" : "FAIL")}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "party_test.txt"), log.ToString());
            yield return null;
        }

        /// <summary>Walks the whole clue chain through the real interactables and dialogue, and logs the state after each step.</summary>
        IEnumerator StoryTest(string dir, GameManager gm)
        {
            var log = new System.Text.StringBuilder();
            SetElapsed(gm, 60f);
            Interactable Find(string objName)
            {
                foreach (var it in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
                    for (var t = it.transform; t != null; t = t.parent)
                        if (t.name == objName) return it;
                return null;
            }
            void Use(string objName)
            {
                var it = Find(objName);
                if (it == null) { log.AppendLine($"MISSING interactable '{objName}'"); return; }
                it.Use();
                string toast = gm.Toasts.Count > 0 ? gm.Toasts[gm.Toasts.Count - 1].text : "";
                gm.CloseNote();
                log.AppendLine($"used '{objName}' -> objective: {gm.Objective.Replace('\n', ' ')} | last toast: {toast}");
            }
            void Talk(Npc npc, params string[] options)
            {
                gm.StartDialogue(npc);
                log.AppendLine($"talk {npc.Name}: \"{gm.DialogueText.Replace('\n', ' ')}\"");
                foreach (var o in options)
                {
                    bool ok = gm.ChooseOption(o);
                    log.AppendLine(ok ? $"  > {o}... -> \"{gm.DialogueText.Replace('\n', ' ')}\"" : $"  OPTION NOT AVAILABLE: {o}");
                }
                gm.EndDialogue();
                log.AppendLine($"  objective: {gm.Objective.Replace('\n', ' ')}");
            }

            gm.Companion.Follow();
            Talk(gm.Companion, "What do we do now?");
            Use("Phone");
            Talk(cast.Schulz, "Do you know where Jonas", "Is anybody else", "Come with us");
            Use("Door H13 DG 128");                 // must stay locked without the key
            Talk(cast.Gordon, "Where does Jonas park", "Jonas Krüger wants us", "Come with us");
            Use("Door H13 DG 128");
            Use("Letter");
            Talk(cast.Emma, "Do you know where Jonas parks");
            Talk(cast.Mila, "Of course");
            Use("Door cage 128");                    // padlocked
            Use("Padlock");
            foreach (var k in new[] { "1", "2", "3", "4", "OK" }) gm.KeypadPress(k);
            log.AppendLine($"wrong code -> keypad open: {gm.KeypadOpen}");
            foreach (var k in Story.PadlockCode) gm.KeypadPress(k.ToString());
            gm.KeypadPress("OK");
            log.AppendLine($"right code -> keypad open: {gm.KeypadOpen}");
            Use("Boat box");
            Use("Boat MÖWE");
            log.AppendLine($"followers: {string.Join(", ", System.Linq.Enumerable.Select(gm.Followers, f => f.Name))}");
            // walk everyone to the jetty: put the player and the followers next to the SPREEPERLE
            var cc = gm.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            gm.Player.transform.position = gm.BoatPoint + new Vector3(0, 1.5f, 4f);
            foreach (var f in gm.Followers) f.transform.position = gm.BoatPoint + new Vector3(Random.Range(-3f, 3f), 1f, 6f);
            yield return null;
            Use("Boat SPREEPERLE");
            yield return new WaitForSeconds(0.5f);
            // drive the escape boat for a few seconds with everyone on board and look at it from the helm and from the side
            Boat spree = null;
            foreach (var bt in FindObjectsByType<Boat>(FindObjectsSortMode.None)) if (bt.IsEscapeBoat) spree = bt;
            if (spree != null && spree.Driving)
            {
                Vector3 s0 = spree.transform.position;
                float minY = float.MaxValue, maxY = float.MinValue;
                spree.TestThrottle = 1f; spree.TestSteer = 0.3f;
                for (float t = 0; t < 4f; t += Time.deltaTime) { minY = Mathf.Min(minY, spree.transform.position.y); maxY = Mathf.Max(maxY, spree.transform.position.y); yield return null; }
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "70_boat_escape_helm.png"));
                yield return null;
                for (float t = 0; t < 1.5f; t += Time.deltaTime) yield return null;
                var pcam = Camera.main;
                var player = gm.Player;
                player.enabled = false;
                pcam.transform.position = spree.transform.position + spree.transform.right * 9f + Vector3.up * 3f;
                pcam.transform.LookAt(spree.transform.position + Vector3.up * 0.8f);
                yield return null;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "70b_boat_escape_side.png"));
                yield return null;
                pcam.transform.position = spree.transform.position + spree.transform.forward * -4f + Vector3.up * 5.5f;
                pcam.transform.LookAt(spree.transform.position + spree.transform.forward * 1.5f);
                yield return null;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "70c_boat_escape_deck.png"));
                yield return null;
                player.enabled = true;
                spree.TestThrottle = 0f; spree.TestSteer = 0f;
                int onBoard = 0; foreach (var n in Npc.All) if (n.State == NpcState.Boarded) onBoard++;
                log.AppendLine($"boat drive: moved {Vector3.Distance(s0, spree.transform.position):0.0} m in 5.5 s, height {minY:0.00}..{maxY:0.00}, {onBoard} people on board, {Time.frameCount} frames");
            }
            log.AppendLine($"items: {string.Join(", ", gm.ItemNames)}");
            log.AppendLine($"player in boat: {gm.Player.InBoat}, partner saved: {gm.PartnerSaved}, neighbours saved: {gm.SavedNeighbours}/{gm.TotalNeighbours}, dogs: {gm.SavedDogs}, phase: {gm.Phase}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "story_test.txt"), log.ToString());
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "voice_missing.txt"), string.Join("\n", Audio.Voice.Missing));
        }
    }
}
