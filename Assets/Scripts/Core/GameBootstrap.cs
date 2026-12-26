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

        void Awake()
        {
            Application.targetFrameRate = 120;
            QualitySettings.shadowDistance = 140f;
            QualitySettings.pixelLightCount = 6;
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.gameObject.SetActive(false);
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.gameObject.SetActive(false);

            var gm = gameObject.AddComponent<GameManager>();
            var worldRoot = new GameObject("World").transform;

            var world = new WorldBuilder(worldRoot);
            world.Build();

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
            flood.Build();
            gm.Flood = flood;

            new GameObject("Atmosphere").AddComponent<Atmosphere>().Build();

            var wave = new GameObject("Wave").AddComponent<Wave>();
            wave.Build();
            gm.Wave = wave;

            PlaceBoats(world, worldRoot, gm);
            Boat.CreateRescueShip(worldRoot, RescueShipPos, 125f);
            gm.RescuePoint = RescueShipPos;

            cast.Build();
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
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "01_third_person_flat_303.png"));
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

            IEnumerator Shot(string name, Vector3 pos, Vector3 lookAt, float elapsed = 5f)
            {
                SetElapsed(gm, elapsed);
                player.transform.position = pos;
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
            yield return Shot("06_frau_schulz_301", h13.World(2.6f, Y4 + 1.6f, 7.4f), h13.World(6.3f, Y4 + 1.1f, 9.9f));
            yield return Shot("07_stairwell", h13.World(-1.8f, Y2 + 1.65f, 11.6f), h13.World(1.8f, Y2 + 2.4f, 14.5f));
            yield return Shot("08_corridor_4OG", h13.World(0, Y4 + 1.65f, 10.4f), h13.World(0, Y4 + 1.3f, -9f));
            yield return Shot("09_okafor_family_306", h13.World(-1.9f, Y2 + 1.6f, -2.3f), h13.World(-5.5f, Y2 + 0.9f, -5.4f));
            yield return Shot("10_cafe_spreeblick", h14.World(-9.0f, Y0 + 1.7f, 9.0f), h14.World(-4.5f, Y0 + 0.9f, 3.0f));
            yield return Shot("11_flat_128", h13.World(0.3f, Y5 + 1.65f, -2.2f), h13.World(-5.5f, Y5 + 0.9f, -6.4f));
            yield return Shot("12_keller_cages", h13.World(0, YK + 1.65f, 9.8f), h13.World(0, YK + 1.0f, -2f), 300f);
            yield return Shot("13_tiefgarage_doppelparker", L(62, YG + 1.8f, 28.5f), L(71.5f, YG + 2.0f, 22f), 420f);
            yield return Shot("14_ramp_einfahrt", L(20, G + 2f, 31.5f), L(-13, G - 3f, 31.5f), 420f);
            yield return Shot("15_shore_swans", L(44.6f, G + 1.7f, -23.5f), L(44.6f, G - 0.8f, -36f));
            yield return Shot("16_kim_mila_luna", L(93f, G + 1.6f, 11.5f), L(89.5f, G + 0.9f, 15.5f));
            yield return Shot("17_jetty_boat", gm.BoatPoint + new Vector3(-12, 4, 10), gm.BoatPoint);
            yield return Shot("18_breach", new Vector3(-60, 30, 320), new Vector3(-150, 0, 300));
            yield return Shot("19_rescue_ship", RescueShipPos + new Vector3(-120, 25, 60), RescueShipPos, 1500f);
            yield return Shot("20_wave_over_the_roofs", h13.World(-10f, YR + 30f, 25f), new Vector3(-260, 10, -40), GameManager.Duration - 9f);
            yield return Shot("21_flooded_street", L(20, G + 1.7f, 50), L(40, G + 5, 0), GameManager.Duration - 60f);
            yield return LiftTest(dir, gm);
            yield return StoryTest(dir, gm);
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
                yield return WaitFor(to);
                float ly = Local().y - Site.LevelY(to);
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
            cc.enabled = false;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "lift_test.txt"), log.ToString());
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
            log.AppendLine($"items: {string.Join(", ", gm.ItemNames)}");
            log.AppendLine($"player in boat: {gm.Player.InBoat}, partner saved: {gm.PartnerSaved}, neighbours saved: {gm.SavedNeighbours}/{gm.TotalNeighbours}, dogs: {gm.SavedDogs}, phase: {gm.Phase}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "story_test.txt"), log.ToString());
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "voice_missing.txt"), string.Join("\n", Audio.Voice.Missing));
        }
    }
}
