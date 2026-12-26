using System.Collections;
using System.Collections.Generic;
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
            var building = new MainBuilding(worldRoot, world.Data);
            building.Build();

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

            var spawn = building.Root.TransformPoint(building.PlayerSpawnLocal) + Vector3.up * 0.05f;
            gm.Player = PlayerController.Spawn(spawn, building.PlayerSpawnYaw, world);

            gameObject.AddComponent<Hud>();

            string capture = CaptureDir();
            if (capture != null)
            {
                Application.runInBackground = true;
                StartCoroutine(Capture(capture, gm, building));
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
        static string CaptureDir()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-capture") return args[i + 1];
            return null;
        }

        IEnumerator Capture(string dir, GameManager gm, MainBuilding building)
        {
            System.IO.Directory.CreateDirectory(dir);
            yield return null;
            yield return new WaitForSeconds(1f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "00_intro.png"));
            yield return new WaitForSeconds(0.5f);
            gm.StartGame();
            var player = gm.Player;
            player.enabled = false;
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            var cam = player.Cam.transform;

            IEnumerator Shot(string name, Vector3 pos, Vector3 lookAt, float elapsed = 5f)
            {
                SetElapsed(gm, elapsed);
                player.transform.position = pos;
                player.transform.rotation = Quaternion.identity;
                cam.position = pos;
                cam.rotation = Quaternion.LookRotation(lookAt - pos);
                yield return new WaitForSeconds(0.6f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForSeconds(0.4f);
            }
            Vector3 L(float x, float y, float z) => building.Root.TransformPoint(new Vector3(x, y, z));
            float G = Site.GroundY;

            yield return Shot("01_aerial_peninsula", new Vector3(-250, 260, 250), new Vector3(400, 0, -250));
            yield return Shot("02_building_street_side", L(6, G + 1.7f, 40), L(0, G + 8, 0));
            yield return Shot("03_building_spree_side", L(-10, G + 2f, -40), L(0, G + 8, 0));
            yield return Shot("04_building_aerial", L(40, G + 45, 50), L(0, G, 0));
            yield return Shot("05_flat_3_2", L(3.6f, Site.LevelY(3) + 1.66f, 7.6f), L(0.3f, Site.LevelY(3) + 1f, 9f));
            yield return Shot("06_stairwell", L(-2.3f, Site.LevelY(2) + 1.66f, -2.5f), L(-2.0f, Site.LevelY(2) + 2.2f, 1.5f));
            yield return Shot("07_lobby", L(1f, G + 1.66f, 13f), L(0f, G + 1.2f, 0f));
            yield return Shot("08_cellar", L(-2f, Site.LevelY(-1) + 1.66f, 6f), L(9f, Site.LevelY(-1) + 1f, 12f), 300f);
            yield return Shot("09_garage", L(-8f, Site.LevelY(-2) + 1.66f, -5f), L(-12f, Site.LevelY(-2) + 1f, -16f), 700f);
            yield return Shot("10_ramp", L(-19.5f, G + 1.7f, 33f), L(-19.5f, G - 3f, 5f), 700f);
            yield return Shot("11_jetty_boat", gm.BoatPoint + new Vector3(-12, 4, 10), gm.BoatPoint);
            yield return Shot("12_breach", new Vector3(-60, 30, 320), new Vector3(-150, 0, 300));
            yield return Shot("13_rescue_ship", RescueShipPos + new Vector3(-120, 25, 60), RescueShipPos, 1500f);
            yield return Shot("14_wave", L(0, Site.LevelY(6) + 2f, 0), new Vector3(-300, 12, -60), GameManager.Duration - 9f);
            yield return Shot("15_flooded_street", L(6, G + 1.7f, 40), L(0, G + 5, 0), GameManager.Duration - 60f);
            yield return StoryTest(dir, gm);
            Application.Quit();
        }

        static void SetElapsed(GameManager gm, float t) => gm.DebugSetElapsed(t);

        /// <summary>Walks the whole clue chain through the real interactables and logs the state after each step.</summary>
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
                gm.CloseNote();
                log.AppendLine($"used '{objName}' -> objective: {gm.Objective.Replace('\n', ' ')}");
            }
            Use("Phone");
            Use("Door flat 5.1");                  // must stay locked without the key
            Use("Key box");
            Use("Door flat 5.1");
            Use("Letter");
            Use("Photo");
            Use("Parking sign 14");
            Use("Door compartment 9");             // padlocked
            Use("Padlock");
            foreach (var k in new[] { "1", "2", "3", "4", "OK" }) gm.KeypadPress(k);
            log.AppendLine($"wrong code -> keypad open: {gm.KeypadOpen}");
            foreach (var k in new[] { "1", "4", "8", "7", "OK" }) gm.KeypadPress(k);
            log.AppendLine($"right code -> keypad open: {gm.KeypadOpen}");
            Use("Boat box");
            Use("Boat MÖWE");
            yield return null;
            Use("Boat SPREEPERLE");
            yield return new WaitForSeconds(0.5f);
            log.AppendLine($"items: {string.Join(", ", gm.ItemNames)}");
            log.AppendLine($"player in boat: {gm.Player.InBoat}, phase: {gm.Phase}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "story_test.txt"), log.ToString());
        }
    }
}
