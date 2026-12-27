using System.Collections;
using System.Collections.Generic;
using System.Text;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// The people in the five secret places (World/Hideouts.cs), their puzzles and their ways off the peninsula.
    ///
    ///   radio   Rüdiger Lamprecht (71), radio amateur DL3RL, with his portable station on the roof of Alt-Stralau 37-39.
    ///           Climb his antenna mast and screw the torn-off cable back on; the emergency relay's memory slot is on the QSL card with the fire engine
    ///           (0742, not the fire boat's 0471). The police helicopter lands on the Sportplatz and takes everyone.
    ///   glider  Jule Krämer (29), tandem paraglider pilot, on the roof of Alt-Stralau 52-53. Her passenger harness is in
    ///           the key safe of her van in the street; the code is her licence number, taped inside her helmet (2918).
    ///           Tandem: only you fly with her.
    ///   zip     Kemal Aydın (41), industrial climber, on the roof of Alt-Stralau 25. The trolleys are in his tool chest;
    ///           its code is the roof anchor's last inspection date on the tag at the foot of the fire ladder (14.09. →
    ///           1409, not the next one, 14.03.). Everyone follows you down the rope to the Treptow bank.
    ///   amphi   Wilfried Dittmar (72) and his 1963 amphibious car LIBELLE in the garage block in the yard on Tunnelstraße.
    ///           He gives you the key; the jerrycan is in the steel cabinet, its lock set to her first registration
    ///           (1963, from the old plate, not the 1961 build year on the dashboard). Then out, down the bank, and drive.
    ///   rescue  Paula Neumann (24), lifeguard with a twisted ankle, on the jetty at Kap Stralau. Her flare pistol, the
    ///           cartridges in the signal box at the jetty's end (the highest flood mark on the gauge board: 1947), a flare
    ///           over the river, and the fire brigade boat comes alongside for everyone.
    /// </summary>
    public static class HideoutCast
    {
        public const string RadioCode = "0742", VanCode = "2918", ContainerCode = "1409", ShedCode = "1963", BoxCode = "1947";
        public static readonly Dictionary<string, Npc> Keepers = new Dictionary<string, Npc>();
        public static readonly Dictionary<string, Interactable> Spots = new Dictionary<string, Interactable>();
        public static bool Testing;
        public static string LastRide;
        public static Vector3 RideEnd;
        public static Boat CarBoat;
        static HideoutRunner run;
        static GameObject heli, fireBoat;
        static Transform heliRotor, heliTail;
        static Boat heliSeat, boatSeat;
        static bool heliLanded, boatArrived, heliBoarded, boatBoarded, carRolled, riding;
        static WorldBuilder world;

        static GameManager GM => GameManager.I;

        public static void Build(WorldBuilder w, Transform root)
        {
            world = w;
            Keepers.Clear(); Spots.Clear();
            heli = fireBoat = null; heliSeat = boatSeat = null; CarBoat = null;
            heliLanded = boatArrived = heliBoarded = boatBoarded = carRolled = riding = false;
            LastRide = null; Testing = false;
            Story.EscapeText = null;
            Hideouts.Build(w, root);
            run = new GameObject("Hideout runner").AddComponent<HideoutRunner>();
            run.transform.SetParent(root, false);
            var people = new GameObject("Hideout people").transform;
            people.SetParent(root, false);
            Try("radio", () => RadioCast(people));
            Try("glider", () => GliderCast(people));
            Try("zip", () => ZipCast(people));
            Try("amphi", () => AmphiCast(people));
            Try("rescue", () => RescueCast(people));
            Debug.Log($"[hideouts] {Hideouts.All.Count} places, {Keepers.Count} keepers");
        }

        static void Try(string key, System.Action f)
        {
            try { f(); }
            catch (System.Exception e) { Debug.LogError($"[hideouts] the {key} cast failed: {e}"); }
        }

        // ================================================================== helpers
        static Interactable Use(Hideouts.Place p, string prop, System.Func<string> prompt, System.Action use, System.Func<bool> available = null)
        {
            if (p == null || !p.Props.TryGetValue(prop, out var go) || go == null) { Debug.LogWarning($"[hideouts] no prop {prop}"); return null; }
            var it = go.AddComponent<Interactable>();
            it.Prompt = prompt; it.OnUse = use;
            if (available != null) it.Available = available;
            Spots[p.Key + "/" + prop] = it;
            return it;
        }

        static Npc Person(string key, string name, string title, string voice, Look look, (Vector3 pos, float yaw) at, Transform parent)
        {
            var n = Npc.Create(name, title, look, at.pos, at.yaw, parent);
            n.Rescuable = false;
            n.Voice = voice;
            Keepers[key] = n;
            return n;
        }

        /// <summary>Climbing a ladder: you (and whoever follows you) arrive at the other end.</summary>
        static void MoveTo((Vector3 pos, float yaw) s, string toast)
        {
            var pc = GM.Player;
            if (pc == null || pc.InVehicle) return;
            var cc = pc.GetComponent<CharacterController>();
            pc.enabled = false; if (cc) cc.enabled = false;
            pc.transform.position = s.pos; Physics.SyncTransforms();
            pc.Face(s.yaw);
            if (cc) cc.enabled = true; pc.enabled = true;
            int k = 0;
            foreach (var f in GM.Followers)
            {
                if (f == null || f.RidingIn != null) continue;
                f.transform.position = s.pos + Quaternion.Euler(0, s.yaw, 0) * new Vector3(k % 2 == 0 ? -0.7f : 0.7f, 0, -0.9f - (k / 2) * 0.8f);
                k++;
            }
            Trail.Clear();
            Audio.Sfx.Play(Audio.Sfx.Creak, s.pos, 0.6f);
            if (toast != null) GM.Toast(toast, 3.5f);
        }

        static void Keypad(string code, System.Action ok, string wrong, Vector3 where)
        {
            GM.OpenKeypad(c =>
            {
                if (c == code) { GM.CloseKeypad(); ok(); }
                else { GM.Toast(wrong); Audio.Sfx.Play(Audio.Sfx.Locked, where); }
            });
        }

        /// <summary>A seat for the player in a cutscene vehicle: a disabled Boat, so the player controller treats it as one.</summary>
        static Boat Vehicle(GameObject root, string name, Vector3 seat, List<Vector3> seats)
        {
            var s = new GameObject("Seat").transform;
            s.SetParent(root.transform, false);
            s.localPosition = seat;
            var b = root.AddComponent<Boat>();
            b.BoatName = name; b.Seat = s; b.Seats = seats; b.Silent = true;
            b.enabled = false;
            return b;
        }

        static void Board(Boat v, bool followers)
        {
            var pc = GM.Player;
            pc.EnterBoat(v);
            pc.Rescued = true;
            if (followers && v.Seats != null && v.Seats.Count > 0) GM.BoardFollowers(v, 30f);
        }

        /// <summary>Everyone following you comes along the same way (the zip line, one by one).</summary>
        static void SaveFollowers(float radius)
        {
            var pp = GM.Player.transform.position;
            foreach (var n in new List<Npc>(GM.Followers))
            {
                if (n == null || Vector3.Distance(n.transform.position, pp) > radius) continue;
                GM.RemoveFollower(n);
                n.Saved = true;
                if (n.Companion) GM.PartnerSaved = true; else GM.SavedNeighbours++;
                if (n.Pet != null) { GM.SavedDogs++; n.Pet.gameObject.SetActive(false); }
                n.gameObject.SetActive(false);
            }
        }

        static void Finish(string key, string text)
        {
            LastRide = key;
            RideEnd = GM.Player.transform.position;
            riding = false;
            if (Testing) return;
            Story.EscapeText = text;
            GM.Player.Rescued = true;
            GM.Win();
        }

        static float Smooth(float u) => u * u * (3f - 2f * u);

        // ================================================================== 1. the radio and the helicopter
        const string Qsl =
            "THE QSL CARDS\n\n" +
            "A cork board full of postcards from radio contacts all over the world. Some have a pencilled note in Rüdiger's tiny hand: " +
            "the memory slot where he stored that station's frequency.\n\n" +
            "• DB0SP, relay Spandau. A photo of the Citadel. Pencil: \"Sp. 0315\"\n" +
            "• JA1YXP, Tokyo, 1983. A cherry tree in blossom. No note.\n" +
            "• DL0FWB, Fire Brigade Radio Club Berlin. A red fire engine with its turntable ladder up. Pencil: \"Notfunk-Relais, Sp. 0742\"\n" +
            "• DB0TVB, relay on the TV tower. Pencil: \"Sp. 0389\"\n" +
            "• DL0WSP, Water Police club. A red fireboat spraying two fountains. Pencil: \"Sp. 0471\"\n" +
            "• VP8PJ, an Antarctic base. Penguins. Pencil: \"never again, 4 a.m.!\"";

        static void RadioCast(Transform people)
        {
            var p = Hideouts.Radio;
            if (p == null) return;
            var n = Person("radio", "Rüdiger", "Rüdiger Lamprecht, 71 · radio amateur, call sign DL3RL", "ruediger", new Look
            {
                Height = 1.72f, Build = 0.95f, Belly = 0.5f, Skin = new Color(0.9f, 0.76f, 0.66f), Hair = Hair.Short, HairColor = new Color(0.78f, 0.78f, 0.76f),
                Top = new Color(0.4f, 0.42f, 0.3f), Under = new Color(0.8f, 0.78f, 0.7f), Pants = new Color(0.25f, 0.24f, 0.22f), Shoes = new Color(0.2f, 0.15f, 0.1f),
                Glasses = true, Beard = true, BeardColor = new Color(0.8f, 0.8f, 0.78f),
            }, p.Spots["ham"], people);
            n.Body.Sitting = true;
            n.Greeting = () => "Ah, a visitor! Mind the cables. Rüdiger Lamprecht, call sign D L 3 R L. I live on the top floor, and this roof has been my radio shack for forty-eight years. Today the whole city is talking on my frequencies, and I can't answer one of them.";
            n.Options.Add(new DialogueOption("Can your radio call for help?", () =>
                "It could. The police helicopter squadron listens on the emergency relay. I've talked to them in two floods already. But the storm tore the antenna cable off the mast. " +
                "The plug is dangling off the mast, up by the little platform, and my hip hasn't climbed anything since 2009.", () => GM.Flag("ham_tip")));
            n.Options.Add(new DialogueOption("Which frequency do I need?", () =>
                "I stored the emergency relay in a memory slot, four digits. It's pencilled on one of the QSL cards on the board by the crate. The one with the fire engine. " +
                "Don't ask me which; I have two hundred cards and my eyes are seventy-one years old.", null, () => GM.Is("ham_tip"), true));
            n.Options.Add(new DialogueOption("What's a QSL card?", () =>
                "A postcard you send after a radio contact. Proof you really talked. Every ham keeps them. Mine go back to 1977: Japan, Antarctica, a lighthouse in Chile.", null, null, true));
            n.Options.Add(new DialogueOption("Will you come with us?", () =>
                "If a helicopter lands on the Sportplatz because of my radio, I'll be on it, don't worry. I'm old, not stupid.", null, null, true));

            Use(p, "LadderBottom", () => "Climb the fire ladder to the roof (5 storeys)", () =>
                MoveTo(p.Spots["roof"], "Rung after rung past five floors of windows. At the top the wind tears at your jacket."));
            Use(p, "LadderTop", () => "Climb back down the fire ladder", () => MoveTo(p.Spots["foot"], null));
            Use(p, "MastBase", () => "Climb the antenna mast (step bolts up to the platform)", () =>
                MoveTo(p.Spots["mastTop"], "You climb the step bolts. The guy wires hum, the mast sways, the whole Spree is below you."));
            Use(p, "MastDown", () => "Climb back down the mast", () => MoveTo(p.Spots["mastFoot"], null));
            Use(p, "Connector", () => GM.Is("ham_cable") ? "The antenna plug (screwed tight)" : "Catch the torn-off cable and screw the plug back on", FixCable);
            Use(p, "QSL", () => "Look at the QSL cards on the board", () => GM.ShowNote(Qsl));
            Use(p, "Radio", () => GM.Is("ham_called") ? "The transceiver (the helicopter is on its way)" : "Use the transceiver", UseRadio);
        }

        static void FixCable()
        {
            var p = Hideouts.Radio;
            if (GM.Is("ham_cable")) { GM.Toast("The plug sits tight. Rüdiger would be proud."); return; }
            GM.Flag("ham_cable");
            if (p.Parts.TryGetValue("cableLoose", out var l)) l.SetActive(false);
            if (p.Parts.TryGetValue("cableFixed", out var f)) f.SetActive(true);
            Audio.Sfx.Play(Audio.Sfx.Pickup, GM.Player.transform.position, 0.6f);
            GM.Toast("You haul the dangling cable up and screw the plug onto the socket until it bites. From the table below, Rüdiger: \"I've got signal! I'VE GOT SIGNAL!\"", 5f);
        }

        static void UseRadio()
        {
            var p = Hideouts.Radio;
            if (GM.Is("ham_called")) { GM.Toast("The speaker crackles: \"...Spree 3, two minutes out, Sportplatz Alt-Stralau...\""); return; }
            if (!GM.Is("ham_cable")) { GM.Toast("Only hiss and crackle. The signal meter doesn't move: there is no antenna."); Audio.Sfx.Play(Audio.Sfx.Locked, p.O); return; }
            Keypad(RadioCode, CallHelicopter, "A relay answers in Polish, then a trucker in Brandenburg. Wrong memory slot.", p.O);
        }

        static void CallHelicopter()
        {
            GM.Flag("ham_called");
            Audio.Sfx.Play(Audio.Sfx.Beep, GM.Player.transform.position, 0.8f);
            GM.Toast("Memory 0742. A clear voice: \"Notfunk-Relais Berlin.\" Rüdiger grabs the microphone: \"Mayday relay, Stralau peninsula, people trapped!\"", 6f);
            GM.Toast("\"Copy, Stralau. Police helicopter Spree 3 is on its way. Landing on the Sportplatz Alt-Stralau.\"", 6f);
            GM.SetObjective("The police helicopter is coming to the Sportplatz Alt-Stralau.\nBe there, with everyone who is coming with you.", Hideouts.HeliPad, "Helicopter");
            run.StartCoroutine(HeliArrive(Testing ? 1f : 12f));
        }

        static void MakeHeli()
        {
            if (heli != null) return;
            heli = Hideouts.BuildHelicopter(run.transform, out heliRotor, out heliTail);
            var pilot = Humanoid.Create("Pilot", new Look { Height = 1.8f, Top = new Color(0.12f, 0.16f, 0.3f), Pants = new Color(0.12f, 0.16f, 0.3f), Hair = Hair.Short, Skin = new Color(0.85f, 0.7f, 0.6f) }, heli.transform);
            pilot.transform.localPosition = new Vector3(0.45f, 0.75f, 1.6f);
            pilot.Sitting = true;
            heliSeat = Vehicle(heli, "Spree 3", new Vector3(-0.45f, 0.75f, 1.6f), new List<Vector3>
            {
                new Vector3(-0.45f, 0.75f, 0.5f), new Vector3(0.45f, 0.75f, 0.5f), new Vector3(-0.45f, 0.75f, -0.4f), new Vector3(0.45f, 0.75f, -0.4f),
                new Vector3(0f, 0.8f, -1.2f), new Vector3(-0.45f, 0.8f, -1.2f), new Vector3(0.45f, 0.8f, -1.2f),
            });
            var it = heli.AddComponent<Interactable>();
            it.Prompt = () => heliLanded && !heliBoarded ? "Board the police helicopter" : "";
            it.OnUse = BoardHeli;
            heli.SetActive(false);
        }

        static IEnumerator HeliArrive(float delay)
        {
            yield return new WaitForSeconds(delay);
            MakeHeli();
            Vector3 pad = Hideouts.HeliPad, from = pad + new Vector3(-320f, 110f, -420f);
            Vector3 mid = pad + Vector3.up * 45f + (from - pad).normalized * 70f;
            heli.SetActive(true);
            var sound = Audio.Sfx.Loop(heli, Audio.Sfx.Engine, 0.6f, true);
            if (sound) sound.pitch = 1.9f;
            const float T = 16f;
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float u = Smooth(Mathf.Clamp01(t / T));
                Vector3 a = Vector3.Lerp(from, mid, u), b = Vector3.Lerp(mid, pad, u), q = Vector3.Lerp(a, b, u);
                Vector3 ahead = Vector3.Lerp(Vector3.Lerp(from, mid, Mathf.Min(1f, u + 0.02f)), Vector3.Lerp(mid, pad, Mathf.Min(1f, u + 0.02f)), Mathf.Min(1f, u + 0.02f)) - q;
                heli.transform.position = q;
                ahead.y = 0;
                if (ahead.sqrMagnitude > 1e-4f && u < 0.9f) heli.transform.rotation = Quaternion.Slerp(heli.transform.rotation, Quaternion.LookRotation(ahead) * Quaternion.Euler(8f * (1f - u), 0, 0), 3f * Time.deltaTime);
                yield return null;
            }
            heli.transform.position = pad;
            heli.transform.rotation = Quaternion.Euler(0, heli.transform.eulerAngles.y, 0);
            heliLanded = true;
            // Rüdiger comes down from his roof and waits by the door
            if (Keepers.TryGetValue("radio", out var r) && r != null && r.State != NpcState.Boarded)
            {
                r.Body.Sitting = false;
                r.transform.position = heli.transform.TransformPoint(new Vector3(-2.4f, 0f, 0.6f));
            }
            GM.Toast("The helicopter settles on the centre circle, rotor screaming, grass flattened. The pilot waves you over.", 5f);
        }

        static void BoardHeli()
        {
            if (!heliLanded || heliBoarded) return;
            heliBoarded = true;
            riding = true;
            if (Keepers.TryGetValue("radio", out var r) && r != null) r.Board(heli.transform, new Vector3(0.45f, 0.8f, -1.2f));
            Board(heliSeat, true);
            GM.Toast("Hands pull you in. The door slides shut. Rüdiger is already talking to the pilot about frequencies.", 4f);
            run.StartCoroutine(HeliLeave());
        }

        static IEnumerator HeliLeave()
        {
            yield return new WaitForSeconds(1.5f);
            Vector3 start = heli.transform.position, up = start + Vector3.up * 35f;
            Vector3 ship = GM.RescuePoint + Vector3.up * 40f;
            for (float t = 0f; t < 4f; t += Time.deltaTime) { heli.transform.position = Vector3.Lerp(start, up, Smooth(t / 4f)); yield return null; }
            Vector3 dir = ship - up; dir.y = 0;
            float T = Testing ? 4f : 9f;
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                heli.transform.position = Vector3.Lerp(up, Vector3.Lerp(up, ship, 0.4f), t / T);
                heli.transform.rotation = Quaternion.Slerp(heli.transform.rotation, Quaternion.LookRotation(dir) * Quaternion.Euler(10f, 0, 0), 2f * Time.deltaTime);
                yield return null;
            }
            Finish("radio",
                "The police helicopter lifts off over the Sportplatz. Rüdiger has a headset on and is telling the pilot about the floods of '81 and 2013. " +
                "Beneath you the Spree is one grey sheet from bank to bank, and then the wave comes, and Stralau is gone under it. The helicopter sets you down on the deck of the THW ship.\n\n");
        }

        /// <summary>For the capture: the helicopter standing on the pad.</summary>
        public static GameObject PreviewHeli()
        {
            MakeHeli();
            heli.SetActive(true);
            heli.transform.position = Hideouts.HeliPad;
            heli.transform.rotation = Quaternion.Euler(0, 40f, 0);
            return heli;
        }
        public static void HidePreviews()
        {
            if (heli != null && !heliLanded) heli.SetActive(false);
            if (fireBoat != null && !boatArrived) fireBoat.SetActive(false);
        }

        // ================================================================== 2. the paraglider
        const string HelmetNote =
            "JULE'S HELMET\n\n" +
            "A white flying helmet covered in stickers: a cow on a paraglider, \"Flying is not a crime\", a map of the Alps. Inside, on a strip of tape:\n\n" +
            "JULE KRÄMER\nGleitschirm · Tandem-Lizenz Nr. 2918\nBlutgruppe A+\nIm Notfall: Mama anrufen";

        static void GliderCast(Transform people)
        {
            var p = Hideouts.Glider;
            if (p == null) return;
            var n = Person("glider", "Jule", "Jule Krämer, 29 · tandem paraglider pilot", "jule", new Look
            {
                Height = 1.68f, Build = 0.9f, Skin = new Color(0.93f, 0.8f, 0.7f), Hair = Hair.Ponytail, HairColor = new Color(0.75f, 0.55f, 0.3f), Woman = true,
                Top = new Color(0.95f, 0.45f, 0.1f), Pants = new Color(0.2f, 0.22f, 0.26f), Shoes = new Color(0.3f, 0.25f, 0.2f), SunglassesOnHead = true,
            }, p.Spots["pilot"], people);
            n.Greeting = () => "Careful, don't step on the lines! I'm Jule. Paraglider pilot, tandem licence. And yes, I'm going to fly off this roof. The storm hits this wall straight off the river. Best take-off in Berlin, if you're crazy.";
            n.Options.Add(new DialogueOption("Can you take me with you?", () =>
                "Tandem? Sure, that's my Sunday job. But the passenger harness is down in my van, the blue one in the street. " +
                "The key safe on the back door wants four digits I always forget. It's my licence number. It's written in my helmet, where else would a pilot put it.", () => GM.Flag("glider_tip")));
            n.Options.Add(new DialogueOption("Where will we land?", () =>
                "Over the Spree and down on the big lawn in Treptower Park. A few hundred metres of water, thirty-five metres of height, and this wind under us. It's enough. The police are picking people up there.", null, null, true));
            n.Options.Add(new DialogueOption("Can the others come too?", () =>
                "The wing carries two. You and me. Whoever's with you has to find another way. I'm sorry, I really am.", null, null, true));
            n.Options.Add(new DialogueOption("Is this even legal?", () =>
                "Taking off from a roof in the middle of the city? Absolutely not. Neither is a flood wave in the Spree. Today we make exceptions.", null, null, true));

            Use(p, "LadderBottom", () => "Climb the fire ladder to the roof (11 storeys)", () =>
                MoveTo(p.Spots["roof"], "Thirty-five metres of rungs. Your arms burn, your hands are numb. Then the parapet, and the wind hits you."));
            Use(p, "LadderTop", () => "Climb back down the fire ladder", () => MoveTo(p.Spots["foot"], null));
            Use(p, "Helmet", () => "Look at the helmet on Jule's bag", () => GM.ShowNote(HelmetNote));
            Use(p, "VanSafe", () => GM.Has("glider_harness") ? "The van's key safe (open, empty)" : "Key safe on the van's back door: four digits", () =>
            {
                if (GM.Has("glider_harness")) { GM.Toast("Nothing else in the van but a crate of energy bars and a spare reserve chute."); return; }
                Keypad(VanCode, () =>
                {
                    Audio.Sfx.Play(Audio.Sfx.Door, GM.Player.transform.position, 0.7f);
                    GM.Toast("2-9-1-8. The key safe pops open. You unlock the back door: harnesses, helmets, a spare wing.");
                    GM.Give("glider_harness", "Tandem passenger harness");
                }, "The key safe beeps three times and stays shut.", p.O);
            });
            Use(p, "Launch", () => riding ? "" : GM.Has("glider_harness") ? "Clip in and fly tandem with Jule" : "Jule's harness and the laid-out wing", () =>
            {
                if (riding) return;
                if (!GM.Has("glider_harness")) { GM.Toast("Jule: \"Not without the passenger harness. It's in my van, the blue one down in the street.\""); return; }
                run.StartCoroutine(GliderFly());
            });
        }

        static IEnumerator GliderFly()
        {
            riding = true;
            var p = Hideouts.Glider;
            var root = new GameObject("Tandem");
            root.transform.SetParent(run.transform, false);
            Vector3 from = Hideouts.GliderLaunch, to = Hideouts.GliderLanding;
            Vector3 dir = to - from; dir.y = 0; dir.Normalize();
            root.transform.position = from - Vector3.up * 0.9f;
            root.transform.rotation = Quaternion.LookRotation(dir);
            var wing = Hideouts.BuildWing(root.transform);
            wing.transform.localPosition = Vector3.zero;
            var v = Vehicle(root, "Tandem", new Vector3(0f, 0.25f, 0.3f), null);
            if (Keepers.TryGetValue("glider", out var jule) && jule != null) jule.Board(root.transform, new Vector3(0f, 0.3f, -0.35f));
            Board(v, false);
            if (GM.FollowerCount > 0) GM.Toast("The others stay on the roof. \"Find another way!\" you shout. The wind takes the words.", 4f);
            GM.Toast("Jule: \"Run! Run! Don't sit down! Keep running!\"", 3f);
            // a run along the roof, off the edge, then a long glide with the storm lifting you at first
            float dist = Vector3.Distance(new Vector3(from.x, 0, from.z), new Vector3(to.x, 0, to.z));
            float T = Mathf.Clamp(dist / 11f, 14f, 60f) / (Testing ? 3f : 1f);
            Vector3 start = root.transform.position;
            float endY = to.y + 0.05f;
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / T);
                Vector3 flat = Vector3.Lerp(start, new Vector3(to.x, start.y, to.z), u);
                float y = Mathf.Lerp(start.y, endY, u * u) + Mathf.Sin(Mathf.PI * Mathf.Min(1f, u * 1.6f)) * 9f * (1f - u);
                root.transform.position = new Vector3(flat.x, y, flat.z);
                root.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, Mathf.Sin(t * 0.5f) * 14f, Mathf.Sin(t * 0.5f + 0.6f) * 8f);
                yield return null;
            }
            root.transform.position = new Vector3(to.x, endY, to.z);
            root.transform.rotation = Quaternion.LookRotation(dir);
            GM.Toast("Feet down, flare, a few running steps on wet grass. You're across.", 3f);
            yield return new WaitForSeconds(Testing ? 0.2f : 2.5f);
            _ = p;
            Finish("glider",
                "Jule runs, the wing snaps open above you, and the roof falls away. The storm carries you out over the Spree, higher than the tower for a moment, " +
                "then down in long swinging curves onto the lawn of Treptower Park. A police helicopter is loading people there. You are on board when the wave comes through the park.\n\n");
        }

        // ================================================================== 3. the zip line
        const string TagNote =
            "THE INSPECTION TAG\n\n" +
            "A yellow plastic tag, wired to the bottom of the fire ladder:\n\n" +
            "ANSCHLAGPUNKTE DACH · Seilsicherung\nGEPRÜFT: 14.09.\nNächste Prüfung: 14.03.\nPrüfer: Schmidt (signature)\n\n" +
            "\"Geprüft\" means inspected.";

        static void ZipCast(Transform people)
        {
            var p = Hideouts.Zip;
            if (p == null) return;
            var n = Person("zip", "Kemal", "Kemal Aydın, 41 · industrial climber", "kemal", new Look
            {
                Height = 1.82f, Build = 1.05f, Skin = new Color(0.78f, 0.62f, 0.48f), Hair = Hair.Short, HairColor = new Color(0.1f, 0.08f, 0.06f), Beard = true, BeardColor = new Color(0.12f, 0.1f, 0.08f),
                Top = new Color(0.95f, 0.55f, 0.1f), Pants = new Color(0.22f, 0.24f, 0.2f), Shoes = new Color(0.35f, 0.25f, 0.15f), ChunkyShoes = true, Cap = true,
            }, p.Spots["kemal"], people);
            n.Greeting = () => "Hey! What are you doing up on the roof? Ah, forget it, nobody's checking today. Kemal. Industrial climber. I hang off bridges and chimneys for a living, and this week I was re-sealing this roof.";
            n.Options.Add(new DialogueOption("Is there a way across from here?", () =>
                "See the rope from that gantry down to the other bank? I rigged it this morning to haul our gear across. Steel rope, good tension, anchored in the ground on the Treptow side. " +
                "But the trolleys and harnesses are locked in my tool chest, and the foreman set the code and took it with him to Mallorca.", () => GM.Flag("zip_tip")));
            n.Options.Add(new DialogueOption("Do you know the chest's code?", () =>
                "The foreman always sets it to the date of the last inspection of the roof anchors. Day and month. The inspection tag hangs on the fire ladder, down at the bottom. Lazy, but safe, that's him.", null, () => GM.Is("zip_tip"), true));
            n.Options.Add(new DialogueOption("Aren't you coming?", () =>
                "Right after you. Someone has to check everyone's carabiner, and someone has to go last. That's the climbers' rule.", null, null, true));
            n.Options.Add(new DialogueOption("Is the rope safe?", () =>
                "Twelve millimetre steel, tested to four tonnes. Don't look down, look at the far bank. And when you're on the rope, don't brake with your hands.", null, null, true));

            Use(p, "LadderBottom", () => "Climb the fire ladder to the roof (5 storeys and the penthouse)", () =>
                MoveTo(p.Spots["roof"], "Five storeys of rungs, then a short ladder up the penthouse wall. Up here the wind comes straight off the river."));
            Use(p, "LadderTop", () => "Climb back down the fire ladder", () => MoveTo(p.Spots["foot"], null));
            Use(p, "Tag", () => "Read the inspection tag on the ladder", () => GM.ShowNote(TagNote));
            Use(p, "Chest", () => GM.Has("zip_trolley") ? "Kemal's tool chest (open)" : "Kemal's tool chest: padlock with four number wheels", () =>
            {
                if (GM.Has("zip_trolley")) { GM.Toast("Helmets, ropes, a thermos of tea. You already have what you need."); return; }
                Keypad(ContainerCode, () =>
                {
                    Audio.Sfx.Play(Audio.Sfx.Door, GM.Player.transform.position, 0.7f);
                    GM.Toast("1-4-0-9. The padlock opens. Inside: harnesses, helmets, and a bag of red zip trolleys.");
                    GM.Give("zip_trolley", "Climbing harness and zip trolley");
                }, "The wheels don't give. Wrong date?", p.O);
            });
            Use(p, "ZipStart", () => riding ? "" : GM.Has("zip_trolley") ? "Clip the trolley onto the rope and ride across the Spree" : "The zip line rope (you need a harness and a trolley)", () =>
            {
                if (riding) return;
                if (!GM.Has("zip_trolley")) { GM.Toast("Off a roof, without a harness? No."); return; }
                run.StartCoroutine(ZipRide());
            });
        }

        static IEnumerator ZipRide()
        {
            riding = true;
            var root = new GameObject("Zip rider");
            root.transform.SetParent(run.transform, false);
            Vector3 a = Hideouts.ZipStart, b = Hideouts.ZipEnd;
            Vector3 dir = b - a; dir.y = 0; dir.Normalize();
            Vector3 P(float u) => Vector3.Lerp(a, b, u) + Vector3.down * (Hideouts.ZipSag * 4f * u * (1f - u)) + Vector3.down * Hideouts.ZipHang;
            root.transform.position = P(0f);
            root.transform.rotation = Quaternion.LookRotation(dir);
            Hideouts.BuildTrolley(root.transform);
            var v = Vehicle(root, "Zip line", new Vector3(0f, 0.25f, 0f), null);
            Board(v, false);
            var sound = Audio.Sfx.Loop(root, Audio.Sfx.Creak, 0.5f, true);
            if (sound) sound.pitch = 2.5f;
            GM.Toast("You clip in, Kemal checks the carabiner twice, slaps your helmet. \"Go!\"", 3f);
            float len = Vector3.Distance(a, b), u = 0f, speed = 0f;
            while (u < 1f)
            {
                float target = u < 0.75f ? 19f : 5f;
                speed = Mathf.MoveTowards(speed, target, (u < 0.75f ? 5f : 14f) * Time.deltaTime);
                u = Mathf.Min(1f, u + speed * Time.deltaTime * (Testing ? 3f : 1f) / len);
                root.transform.position = P(u);
                root.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(Mathf.Sin(Time.time * 3f) * 3f, 0, Mathf.Sin(Time.time * 2.1f) * 4f);
                if (sound) sound.pitch = 1.5f + speed / 10f;
                yield return null;
            }
            if (sound) Object.Destroy(sound);
            // unclip and drop onto the mat
            Vector3 hang = root.transform.position, feet = new Vector3(hang.x, world.GroundAt(hang.x, hang.z) + 0.36f, hang.z);
            for (float t = 0f; t < 0.4f; t += Time.deltaTime) { root.transform.position = Vector3.Lerp(hang, feet, t / 0.4f); yield return null; }
            root.transform.position = feet;
            int n = GM.FollowerCount;
            SaveFollowers(60f);
            if (Keepers.TryGetValue("zip", out var k) && k != null) k.gameObject.SetActive(false);
            GM.Toast(n > 0 ? "Your feet hit the landing mat. One by one the others come whizzing down after you. Kemal last." : "Your feet hit the landing mat. A minute later Kemal comes whizzing down after you.", 4f);
            yield return new WaitForSeconds(Testing ? 0.2f : 2.5f);
            Finish("zip",
                "You step off the roof. The trolley howls on the steel rope, the Spree flashes past below your feet, and the far bank comes up fast. " +
                "Kemal sends everyone after you, one at a time, and comes last, as he promised. A fire brigade truck takes you all up to the high ground in Treptow, and from there you watch the wave swallow Stralau.\n\n");
        }

        // ================================================================== 4. the amphibious car
        const string PlateNote =
            "THE OLD NUMBER PLATE\n\n" +
            "A black enamel number plate hangs above the workbench, white letters, rust at the screw holes:\n\n" +
            "B · LV 63\n\n" +
            "Riveted beside it, a little stamped tag: \"Erstzulassung 14.05.1963 · Schwimmfähiges Kraftfahrzeug\". (First registered 14 May 1963, amphibious motor vehicle.)";
        const string DashNote =
            "THE DASHBOARD\n\n" +
            "Chrome, cream paint, a speedometer for the road and a second one in knots. A small brass plate: \"Fahrgestell 10.861 · Baujahr 1961\". (Chassis number, built 1961.)\n\n" +
            "The fuel gauge needle lies flat on E.";
        const string AmphiText =
            "The LIBELLE chugs out of the Rummelsburger Bucht and round Kap Stralau, her two little screws churning, Herr Dittmar in the passenger seat saluting every boat. " +
            "The THW crew can't stop laughing as they winch a 1963 convertible on board. Then the wave arrives, and nobody laughs any more.\n\n";

        static void AmphiCast(Transform people)
        {
            var p = Hideouts.Amphi;
            if (p == null || Hideouts.Car == null) return;
            var n = Person("amphi", "Herr Dittmar", "Wilfried Dittmar, 72 · retired car mechanic, owner of the LIBELLE", "dittmar", new Look
            {
                Height = 1.7f, Build = 1.0f, Belly = 0.6f, Skin = new Color(0.9f, 0.75f, 0.65f), Hair = Hair.Short, HairColor = new Color(0.85f, 0.85f, 0.85f),
                Top = new Color(0.2f, 0.3f, 0.5f), Under = new Color(0.9f, 0.9f, 0.9f), Pants = new Color(0.2f, 0.3f, 0.5f), Shoes = new Color(0.15f, 0.12f, 0.1f), Cap = true, Apron = false,
            }, p.Spots["dittmar"], people);
            n.Greeting = () => "Shut the gate behind you, the neighbours don't need to know. Wilfried Dittmar. And this is my LIBELLE. Built in sixty-one, swims like a duck and drives like a sofa.";
            n.Options.Add(new DialogueOption("Does that car really float?", () =>
                "Every summer I drive her out of here, down the bank and into the Rummelsburger See, and the people on the shore drop their ice cream. Six knots on the water. " +
                "Today she could make it all the way round Kap Stralau to that rescue ship.", () => GM.Flag("amphi_tip")));
            n.Options.Add(new DialogueOption("Then why are you still here?", () =>
                "No petrol. I drained the tank for the winter, like every December. The jerrycan is in the steel cabinet over there, and the padlock... " +
                "I set it to her birthday. The year she first went on the road, it's on the old number plate over the workbench. Not the year she was built! My memory is worse than her brakes.", null, () => GM.Is("amphi_tip"), true));
            n.Options.Add(new DialogueOption("Can I have the key?", () =>
                "Here. If you fill her up, you drive. My eyes are no good on the water any more. But I sit in the passenger seat. That's not negotiable.",
                () => GM.Give("amphi_key", "Key of the LIBELLE"), () => GM.Is("amphi_tip") && !GM.Has("amphi_key")));
            n.Options.Add(new DialogueOption("How many fit in?", () =>
                "Four, if nobody breathes in. Me in front, two in the back, and the driver.", null, null, true));

            Use(p, "Plate", () => "Look at the old number plate", () => GM.ShowNote(PlateNote));
            Use(p, "Dashboard", () => "Look at the LIBELLE's dashboard", () => GM.ShowNote(DashNote), () => !carRolled);
            Use(p, "Cabinet", () => GM.Has("amphi_fuel") ? "The steel cabinet (open)" : "Steel cabinet: brass padlock with four wheels", () =>
            {
                if (GM.Has("amphi_fuel")) { GM.Toast("Spark plugs, a grease gun, a crate of empty beer bottles."); return; }
                Keypad(ShedCode, () =>
                {
                    Audio.Sfx.Play(Audio.Sfx.Creak, GM.Player.transform.position, 0.7f);
                    GM.Toast("1-9-6-3. The padlock opens. On the bottom shelf: a full green jerrycan.");
                    GM.Give("amphi_fuel", "Jerrycan of petrol");
                }, "The padlock won't open. Built and registered aren't the same thing.", p.O);
            });

            var b = CarBoat = Boat.Custom(Hideouts.Car.gameObject, Hideouts.CarHull, Hideouts.CarSeat, "LIBELLE", "amphi_ready", 8.5f, false, world);
            b.enabled = false;
            b.Seats = new List<Vector3> { new Vector3(-0.36f, 0.03f, -1.1f), new Vector3(0.36f, 0.03f, -1.1f) };
            b.LockedPrompt = "The LIBELLE";
            b.ReadyPrompt = "Drive the LIBELLE";
            b.LockedText = "No key, no petrol.";
            b.BoardText = "The LIBELLE wobbles, settles, and floats. You flip the lever from wheels to screws. Herr Dittmar: \"Full ahead!\"";
            var it = Hideouts.CarHull.GetComponent<Interactable>();
            var board = it.OnUse;
            it.Prompt = () => b.Driving ? "" : carRolled ? "Drive the LIBELLE" : !GM.Has("amphi_key") ? "The LIBELLE: no key in the ignition"
                : !GM.Has("amphi_fuel") ? "Start the LIBELLE (the tank is empty)" : "Fill her up and drive the LIBELLE into the water";
            it.OnUse = () =>
            {
                if (b.Driving) return;
                if (carRolled) { board(); return; }
                if (!GM.Has("amphi_key")) { GM.Toast("The ignition is empty. Herr Dittmar has the key in his pocket."); Audio.Sfx.Play(Audio.Sfx.Locked, b.transform.position); return; }
                if (!GM.Has("amphi_fuel")) { GM.Toast("You turn the key. The starter whirs, the engine coughs, the fuel needle doesn't even twitch. Empty."); return; }
                run.StartCoroutine(RollIn(b, board));
            };
        }

        static IEnumerator RollIn(Boat b, System.Action board)
        {
            carRolled = true;
            GM.Flag("amphi_ready");
            GM.Toast("You pour the jerrycan into the tank. The engine catches with a puff of blue smoke. Herr Dittmar climbs in beside you, beaming.", 4f);
            if (Keepers.TryGetValue("amphi", out var dm) && dm != null) dm.Board(b.transform, new Vector3(0.33f, 0.0f, -0.18f));
            var pc = GM.Player;
            // out through the door, across the yard, down the bank, into the water
            var path = new List<Vector3>(Hideouts.CarPath);
            if (path.Count < 2) path = new List<Vector3> { b.transform.position, Hideouts.CarWater };
            path[0] = b.transform.position;
            float total = 0f;
            for (int i = 0; i + 1 < path.Count; i++) total += Vector3.Distance(new Vector3(path[i].x, 0, path[i].z), new Vector3(path[i + 1].x, 0, path[i + 1].z));
            var engine = Audio.Sfx.Loop(b.gameObject, Audio.Sfx.Engine, 0.4f, true);
            float T = Mathf.Clamp(total / 5f, 5f, 16f) / (Testing ? 3f : 1f);
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float d = Smooth(Mathf.Clamp01(t / T)) * total;
                int seg = 0;
                while (seg + 2 < path.Count)
                {
                    float l = Vector3.Distance(new Vector3(path[seg].x, 0, path[seg].z), new Vector3(path[seg + 1].x, 0, path[seg + 1].z));
                    if (d <= l) break;
                    d -= l; seg++;
                }
                Vector3 a = path[seg], c = path[seg + 1];
                float sl = Mathf.Max(0.01f, Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(c.x, 0, c.z)));
                var q = Vector3.Lerp(a, c, Mathf.Clamp01(d / sl));
                bool inside = Hideouts.GaragePoly != null && Triangulator.PointInPolygon(new Vector2(q.x, q.z), Hideouts.GaragePoly);
                float ground = (inside ? Mathf.Max(Hideouts.GarageFloor, world.GroundAt(q.x, q.z)) : world.GroundAt(q.x, q.z)) + 0.3f;
                float water = GM.Flood != null ? GM.Flood.LevelAt(q) + 0.05f : 0f;
                q.y = Mathf.Max(ground, water);
                b.transform.position = Vector3.Lerp(b.transform.position, q, Mathf.Min(1f, 12f * Time.deltaTime));
                Vector3 fwd = c - a; fwd.y = 0;
                if (fwd.sqrMagnitude > 1e-4f) b.transform.rotation = Quaternion.Slerp(b.transform.rotation, Quaternion.LookRotation(fwd), 3f * Time.deltaTime);
                yield return null;
            }
            if (engine) Object.Destroy(engine);
            Audio.Sfx.Play(Audio.Sfx.Splash, b.transform.position, 0.8f);
            b.enabled = true;
            if (pc != null && !pc.InVehicle) board();
        }

        // ================================================================== 5. the flare and the fire brigade boat
        const string GaugeNote =
            "PEGEL KAP STRALAU\n\n" +
            "A tall white gauge board on an iron post, the centimetres painted in black. Red lines mark the old floods:\n\n" +
            "   HW 2013 ▸ 431 cm\n   HW 1981 ▸ 412 cm\n   HW 1947 ▸ 468 cm\n   MW (normal water) ▸ 187 cm\n\n" +
            "The water is already licking at the top of the board.";

        static void RescueCast(Transform people)
        {
            var p = Hideouts.Rescue;
            if (p == null) return;
            var n = Person("rescue", "Paula", "Paula Neumann, 24 · volunteer lifeguard, Wasserrettung Stralau", "paula", new Look
            {
                Height = 1.7f, Build = 0.95f, Skin = new Color(0.95f, 0.82f, 0.72f), Hair = Hair.Bun, HairColor = new Color(0.3f, 0.2f, 0.12f), Woman = true,
                Top = new Color(0.85f, 0.12f, 0.1f), Pants = new Color(0.95f, 0.75f, 0.1f), Shoes = new Color(0.9f, 0.9f, 0.9f), ChunkyShoes = true,
            }, p.Spots["paula"], people);
            n.Body.Sitting = true;
            n.Greeting = () => "Hey! Are you okay? Sorry I can't get up, I twisted my ankle on the stones. Paula, from the Wasserrettung. I was supposed to fire a flare from the end of the jetty so the fire brigade boat knows we're here.";
            n.Options.Add(new DialogueOption("Can I do it for you?", () =>
                "Yes! Please. Take the flare pistol. The cartridges are in the signal box at the end of the jetty. It has a code lock, so kids don't play with it. Fire out over the river, never at the houses!",
                () => { GM.Flag("rescue_tip"); GM.Give("rescue_pistol", "Flare pistol"); }, () => !GM.Has("rescue_pistol")));
            n.Options.Add(new DialogueOption("What's the code for the signal box?", () =>
                "Every new lifeguard learns it in the first week: the year of the highest flood on the gauge board out on the jetty. The highest mark, not the newest one. It's painted right there.", null, () => GM.Is("rescue_tip"), true));
            n.Options.Add(new DialogueOption("Will the boat really come?", () =>
                "The fire brigade boat is patrolling the Spree right now, and they're watching for red flares. When they see one, they come to the nearest jetty. That's the deal.", null, null, true));
            n.Options.Add(new DialogueOption("Come with us.", () =>
                "With this ankle I'm not going anywhere on my own. When the boat comes, the crew carries me aboard. You'll see.", null, null, true));

            Use(p, "Gauge", () => "Read the gauge board", () => GM.ShowNote(GaugeNote));
            Use(p, "SignalBox", () => GM.Has("rescue_flares") ? "The signal box (empty)" : "Signal box: four-digit code lock", () =>
            {
                if (GM.Has("rescue_flares")) { GM.Toast("Only a first-aid kit and a whistle left in there."); return; }
                Keypad(BoxCode, () =>
                {
                    Audio.Sfx.Play(Audio.Sfx.Door, GM.Player.transform.position, 0.6f);
                    GM.Toast("1-9-4-7. The lid springs up. Six fat red cartridges in a row.");
                    GM.Give("rescue_flares", "Red signal flares");
                }, "The lock blinks red. The highest mark, Paula said.", p.O);
            });
            Use(p, "Fire", () => GM.Is("rescue_fired") ? "" : GM.Has("rescue_pistol") && GM.Has("rescue_flares") ? "Fire a red flare out over the river" : "Look out over the river", () =>
            {
                if (GM.Is("rescue_fired")) return;
                if (!GM.Has("rescue_pistol")) { GM.Toast("Grey water as far as you can see. You would need a flare pistol. Paula has one."); return; }
                if (!GM.Has("rescue_flares")) { GM.Toast("The pistol is empty. The cartridges are in the signal box."); return; }
                FireFlare();
            });
        }

        static void FireFlare()
        {
            GM.Flag("rescue_fired");
            var p = Hideouts.Rescue;
            Audio.Sfx.Play(Audio.Sfx.Kick, GM.Player.transform.position, 1f);
            GM.Toast("POP. A red star climbs into the storm and hangs over the Spree, fizzing.", 4f);
            run.StartCoroutine(Flare(Hideouts.FlareFrom, p.R * Vector3.forward));
            run.StartCoroutine(BoatComes(Testing ? 0.5f : 7f));
            GM.SetObjective("The fire brigade boat is coming alongside the jetty at Kap Stralau.", Hideouts.BoatBerth, "Fire boat");
        }

        static IEnumerator Flare(Vector3 from, Vector3 fwd)
        {
            var star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(star.GetComponent<Collider>());
            star.transform.SetParent(run.transform, false);
            star.transform.localScale = Vector3.one * 0.5f;
            star.GetComponent<Renderer>().sharedMaterial = Mats.Emissive(new Color(1f, 0.15f, 0.08f), 6f);
            var l = star.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.2f, 0.1f); l.range = 120f; l.intensity = 5f;
            Vector3 top = from + Vector3.up * 75f + fwd * 40f;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) { star.transform.position = Vector3.Lerp(from, top, Mathf.Sqrt(t / 2.5f)); yield return null; }
            for (float t = 0f; t < 10f; t += Time.deltaTime)
            {
                star.transform.position = top + Vector3.down * (t * 4f) + fwd * t * 1.5f;
                l.intensity = 5f * (0.8f + 0.2f * Mathf.PerlinNoise(t * 8f, 0f));
                yield return null;
            }
            Object.Destroy(star);
        }

        static void MakeFireBoat()
        {
            if (fireBoat != null) return;
            fireBoat = Hideouts.BuildFireBoat(run.transform);
            foreach (var (x, z, yaw) in new[] { (1.0f, -3.5f, 200f), (-0.4f, 2.6f, 0f) })
            {
                var crew = Humanoid.Create("Fire fighter", new Look { Height = 1.82f, Top = new Color(0.12f, 0.14f, 0.2f), Pants = new Color(0.12f, 0.14f, 0.2f), Hair = Hair.Short, Cap = true, Skin = new Color(0.86f, 0.72f, 0.62f) }, fireBoat.transform);
                crew.transform.localPosition = new Vector3(x, 0.95f, z);
                if (z < 0f) crew.gameObject.AddComponent<Waver>().Phase = x;
                crew.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            }
            boatSeat = Vehicle(fireBoat, "Fire brigade boat", new Vector3(-0.9f, 0.95f, -2.2f), new List<Vector3>
            {
                new Vector3(0.9f, 0.95f, -2.2f), new Vector3(-0.9f, 0.95f, -3.0f), new Vector3(0.9f, 0.95f, -3.0f), new Vector3(-0.9f, 0.95f, -3.8f),
                new Vector3(0.9f, 0.95f, -3.8f), new Vector3(0f, 0.95f, -3.8f), new Vector3(-0.6f, 0.95f, 2.2f), new Vector3(0.6f, 0.95f, 2.2f),
            });
            var it = fireBoat.AddComponent<Interactable>();
            it.Prompt = () => boatArrived && !boatBoarded ? "Climb aboard the fire brigade boat" : "";
            it.OnUse = BoardFireBoat;
            fireBoat.SetActive(false);
        }

        static float WaterY(Vector3 p) => GM != null && GM.Flood != null ? GM.Flood.LevelAt(p) : 0f;

        static IEnumerator BoatComes(float delay)
        {
            yield return new WaitForSeconds(delay);
            MakeFireBoat();
            fireBoat.SetActive(true);
            var horn = Audio.Sfx.Loop(fireBoat, Audio.Sfx.Siren, 0.5f, true);
            Vector3 from = Hideouts.BoatFrom, to = Hideouts.BoatBerth;
            float T = Testing ? 3f : 18f;
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float u = Smooth(Mathf.Clamp01(t / T));
                var q = Vector3.Lerp(from, to, u);
                q.y = WaterY(q) + 0.05f + Mathf.Sin(Time.time * 1.6f) * 0.05f;
                fireBoat.transform.position = q;
                Vector3 d = to - from; d.y = 0;
                fireBoat.transform.rotation = Quaternion.Slerp(Quaternion.LookRotation(d), Quaternion.Euler(0, Hideouts.BoatYaw, 0), Mathf.Clamp01((u - 0.7f) / 0.3f));
                yield return null;
            }
            if (horn) Object.Destroy(horn);
            boatArrived = true;
            GM.Toast("The fire brigade boat comes alongside the jetty, fenders squeaking on the posts. \"Everybody aboard! Quick!\"", 5f);
            while (fireBoat != null && !boatBoarded)
            {
                var q = fireBoat.transform.position; q.y = WaterY(q) + 0.05f + Mathf.Sin(Time.time * 1.6f) * 0.05f;
                fireBoat.transform.position = q;
                yield return null;
            }
        }

        static void BoardFireBoat()
        {
            if (!boatArrived || boatBoarded) return;
            boatBoarded = true;
            riding = true;
            if (Keepers.TryGetValue("rescue", out var paula) && paula != null) paula.Board(fireBoat.transform, new Vector3(-0.6f, 0.95f, 2.2f));
            Board(boatSeat, true);
            GM.Toast("A fire fighter grabs your arm and hauls you over the rail. Two others carry Paula aboard.", 4f);
            run.StartCoroutine(BoatLeaves());
        }

        static IEnumerator BoatLeaves()
        {
            yield return new WaitForSeconds(1f);
            Vector3 start = fireBoat.transform.position, ship = GM.RescuePoint;
            Vector3 end = Vector3.Lerp(start, ship, 0.5f);
            var engine = Audio.Sfx.Loop(fireBoat, Audio.Sfx.Engine, 0.5f, true);
            float T = Testing ? 3f : 12f;
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float u = Smooth(Mathf.Clamp01(t / T));
                var q = Vector3.Lerp(start, end, u);
                q.y = WaterY(q) + 0.1f;
                fireBoat.transform.position = q;
                Vector3 d = end - start; d.y = 0;
                fireBoat.transform.rotation = Quaternion.Slerp(fireBoat.transform.rotation, Quaternion.LookRotation(d) * Quaternion.Euler(-3f, 0, 0), 1.5f * Time.deltaTime);
                yield return null;
            }
            if (engine) Object.Destroy(engine);
            Finish("rescue",
                "The red star hangs over the Spree for a long time. Then a blue light, a horn, and the fire brigade boat comes alongside the jetty. " +
                "The crew lifts Paula aboard first, then all of you. Ten minutes later you climb onto the THW ship, and behind you the wave rolls over Kap Stralau.\n\n");
        }

        /// <summary>For the capture: the fire boat waiting at its berth.</summary>
        public static GameObject PreviewFireBoat()
        {
            MakeFireBoat();
            fireBoat.SetActive(true);
            var q = Hideouts.BoatBerth; q.y = WaterY(q) + 0.05f;
            fireBoat.transform.position = q;
            fireBoat.transform.rotation = Quaternion.Euler(0, Hideouts.BoatYaw, 0);
            return fireBoat;
        }

        // ================================================================== the runner (rotors, the car's ending)
        public static void Tick()
        {
            if (heli != null && heli.activeSelf)
            {
                if (heliRotor) heliRotor.Rotate(0, 1100f * Time.deltaTime, 0, Space.Self);
                if (heliTail) heliTail.Rotate(1500f * Time.deltaTime, 0, 0, Space.Self);
            }
            var pc = GM != null ? GM.Player : null;
            if (CarBoat != null && pc != null)
            {
                if (pc.Boat == CarBoat) Story.EscapeText = AmphiText;
                else if (Story.EscapeText == AmphiText) Story.EscapeText = null;
            }
        }

        // ================================================================== capture: views and the test
        public static IEnumerator Shots(System.Func<string, Vector3, Vector3, float, IEnumerator> shot)
        {
            var r = Hideouts.Radio;
            if (r != null)
            {
                var ham = r.Spots["ham"].pos;
                var mastTop = r.Spots["mastTop"].pos;
                yield return shot("93a_hideout_radio_building", r.W(-7f, 1.7f, -24f), r.W(4f, mastTop.y - r.O.y - 3f, 5f), 5f);
                yield return shot("93b_hideout_radio_roof_station", ham + r.R * new Vector3(-2.4f, 1.7f, -2.0f), ham + r.R * new Vector3(0.3f, 0.7f, 0.9f), 5f);
                yield return shot("93c_hideout_radio_mast_top", mastTop + Vector3.up * 1.6f, Hideouts.HeliPad, 5f);
                PreviewHeli();
                yield return shot("93d_hideout_radio_helicopter", Hideouts.HeliPad + new Vector3(7.5f, 2.4f, -6.5f), Hideouts.HeliPad + Vector3.up * 1.6f, 5f);
                yield return shot("93p_hideout_radio_helicopter_side", Hideouts.HeliPad + Quaternion.Euler(0, 40f, 0) * new Vector3(-9f, 1.6f, -1.5f), Hideouts.HeliPad + Quaternion.Euler(0, 40f, 0) * new Vector3(0f, 1.8f, -1.8f), 5f);
                HidePreviews();
            }
            var g = Hideouts.Glider;
            if (g != null)
            {
                yield return shot("93e_hideout_glider_fire_ladder", g.W(-4f, 1.7f, -10f), g.W(0f, 9f, 0f), 5f);
                var pilot = g.Spots["pilot"].pos;
                yield return shot("93f_hideout_glider_roof", g.W(-3.2f, 0f, 0.6f) + Vector3.up * (pilot.y - g.O.y + 1.8f), pilot + Vector3.up * 1.0f, 5f);
                if (g.Props.TryGetValue("VanSafe", out var vs) && vs != null)
                    yield return shot("93g_hideout_glider_van", vs.transform.position + vs.transform.forward * -5f + vs.transform.right * 2.5f + Vector3.up * 0.6f, vs.transform.position, 5f);
                var w = PreviewWing(g);
                yield return shot("93q_hideout_glider_wing", w.transform.position + w.transform.rotation * new Vector3(9f, 2.5f, 11f), w.transform.position + Vector3.up * 3.5f, 5f);
                Object.Destroy(w);
            }
            var z = Hideouts.Zip;
            if (z != null)
            {
                var top = z.Spots["top"].pos;
                yield return shot("93h_hideout_zip_building", z.W(5f, 4.5f, -22f), z.W(0f, top.y - z.O.y - 6f, 4f), 5f);
                var k = z.Spots["kemal"].pos;
                Vector3 back = (top - Hideouts.ZipStart); back.y = 0; back.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, back);
                yield return shot("93i_hideout_zip_kemal", top + back * 3.2f + side * 2.4f + Vector3.up * 1.9f, k + Vector3.up * 1.2f, 5f);
                yield return shot("93j_hideout_zip_line", top + back * 1.6f - side * 1.1f + Vector3.up * 1.8f, Hideouts.ZipEnd, 5f);
                var tr = PreviewTrolley();
                yield return shot("93r_hideout_zip_trolley", tr.transform.position + tr.transform.rotation * new Vector3(1.9f, 1.4f, 1.6f), tr.transform.position + Vector3.up * 1.2f, 5f);
                Object.Destroy(tr);
            }
            var a = Hideouts.Amphi;
            if (a != null)
            {
                var door = Hideouts.CarPath.Count > 1 ? Hideouts.CarPath[1] : a.W(0f, 0f, 6f);
                Vector3 outDir = a.R * Vector3.forward;
                yield return shot("93k_hideout_amphi_garage", door + outDir * 7f + a.R * Vector3.right * 2.5f + Vector3.up * 1.8f, a.W(0f, 0.9f, -1.0f), 5f);
                yield return shot("93l_hideout_amphi_inside", a.Spots["inside"].pos + a.R * new Vector3(0.5f, 1.7f, 1.0f), Hideouts.Car.position + a.R * new Vector3(-0.3f, 0.5f, -1.6f), 5f);
                yield return shot("93s_hideout_amphi_way_out", door + Vector3.up * 1.7f - outDir * 1.0f, Hideouts.CarWater, 5f);
                var car = PreviewCar();
                yield return shot("93t_hideout_amphi_libelle", car.transform.position + car.transform.rotation * new Vector3(3.2f, 1.4f, 3.6f), car.transform.position + Vector3.up * 0.5f, 5f);
                RestoreCar();
            }
            var s = Hideouts.Rescue;
            if (s != null)
            {
                yield return shot("93m_hideout_rescue_jetty", s.W(-4.5f, 2.6f, 1.0f), s.Spots["paula"].pos + s.R * new Vector3(0f, 0.8f, 3f), 5f);
                yield return shot("93n_hideout_rescue_gauge", s.Spots["gauge"].pos + Vector3.up * 1.6f - s.R * Vector3.forward * 0.8f, Hideouts.Gauge + Vector3.up * 0.1f, 5f);
                PreviewFireBoat();
                yield return shot("93o_hideout_rescue_fire_boat", s.Spots["end"].pos + Vector3.up * 1.7f - s.R * Vector3.forward * 4f, Hideouts.BoatBerth + Vector3.up * 1.2f, 5f);
                var fb = fireBoat.transform;
                yield return shot("93u_hideout_rescue_fire_boat_bow", fb.position + fb.rotation * new Vector3(7f, 2.6f, 11f), fb.position + Vector3.up * 1.4f, 5f);
                HidePreviews();
            }
        }

        /// <summary>For the capture: the tandem wing in the air off the tower's roof.</summary>
        static GameObject PreviewWing(Hideouts.Place g)
        {
            var root = new GameObject("Wing preview");
            root.transform.SetParent(run.transform, false);
            Vector3 dir = Hideouts.GliderLanding - Hideouts.GliderLaunch; dir.y = 0; dir.Normalize();
            root.transform.position = Hideouts.GliderLaunch + dir * 40f + Vector3.up * 4f;
            root.transform.rotation = Quaternion.LookRotation(dir);
            Hideouts.BuildWing(root.transform);
            var lk = new Look { Height = 1.7f, Top = new Color(0.95f, 0.45f, 0.1f), Pants = new Color(0.2f, 0.22f, 0.26f), Woman = true, Hair = Hair.Ponytail };
            var a = Humanoid.Create("Pilot", lk, root.transform); a.transform.localPosition = new Vector3(0f, 0.3f, -0.35f); a.Sitting = true;
            var b = Humanoid.Create("Passenger", new Look { Height = 1.78f, Top = new Color(0.2f, 0.35f, 0.6f), Pants = new Color(0.2f, 0.2f, 0.22f) }, root.transform);
            b.transform.localPosition = new Vector3(0f, 0.25f, 0.3f); b.Sitting = true;
            _ = g;
            return root;
        }

        /// <summary>For the capture: a rider on the zip line a third of the way across.</summary>
        static GameObject PreviewTrolley()
        {
            var root = new GameObject("Trolley preview");
            root.transform.SetParent(run.transform, false);
            Vector3 a = Hideouts.ZipStart, b = Hideouts.ZipEnd;
            Vector3 dir = b - a; dir.y = 0; dir.Normalize();
            float u = 0.08f;
            root.transform.position = Vector3.Lerp(a, b, u) + Vector3.down * (Hideouts.ZipSag * 4f * u * (1f - u)) + Vector3.down * Hideouts.ZipHang;
            root.transform.rotation = Quaternion.LookRotation(dir);
            Hideouts.BuildTrolley(root.transform);
            var h = Humanoid.Create("Rider", new Look { Height = 1.78f, Top = new Color(0.2f, 0.35f, 0.6f), Pants = new Color(0.2f, 0.2f, 0.22f) }, root.transform);
            h.transform.localPosition = new Vector3(0f, 0.25f, 0f); h.Sitting = true;
            return root;
        }

        static Vector3 carHome; static Quaternion carHomeRot;
        /// <summary>For the capture: the LIBELLE rolled out onto the yard in front of the garage.</summary>
        static GameObject PreviewCar()
        {
            var c = Hideouts.Car;
            carHome = c.position; carHomeRot = c.rotation;
            var at = Hideouts.CarPath.Count > 2 ? Hideouts.CarPath[2] : c.position;
            c.position = new Vector3(at.x, world.GroundAt(at.x, at.z) + 0.3f, at.z);
            return c.gameObject;
        }
        static void RestoreCar() { if (Hideouts.Car != null) { Hideouts.Car.position = carHome; Hideouts.Car.rotation = carHomeRot; } }

        static bool Press(GameManager gm, string code)
        {
            if (!gm.KeypadOpen) return false;
            foreach (char c in code) gm.KeypadPress(c.ToString());
            gm.KeypadPress("OK");
            return true;
        }

        static void UseSpot(string k) { if (Spots.TryGetValue(k, out var it) && it != null) it.Use(); }

        static bool Near(Vector3 a, (Vector3 pos, float yaw) b, float d = 1.5f) => Vector3.Distance(a, b.pos) < d;

        /// <summary>Solves each place's puzzle through its props and rides each escape to the end (without winning).</summary>
        public static IEnumerator Test(string dir, GameManager gm)
        {
            var log = new StringBuilder();
            var pc = gm.Player;
            var cc = pc.GetComponent<CharacterController>();
            Testing = true;
            float oldScale = Time.timeScale;
            int ok = 0;
            log.AppendLine($"hideouts: {Hideouts.All.Count} places, {Keepers.Count} keepers");
            foreach (var pl in Hideouts.All) log.AppendLine($"  {pl.Key}: {pl.Name} at {pl.O.x:0.0},{pl.O.z:0.0} (y {pl.O.y:0.00})");

            IEnumerator Reset((Vector3 pos, float yaw) at)
            {
                if (pc.InBoat) pc.ExitBoat(at.pos, at.yaw);
                pc.Rescued = false;
                riding = false;
                if (gm.KeypadOpen) gm.CloseKeypad();
                gm.CloseNote();
                yield return null;
            }
            IEnumerator WaitRide(string key, float max)
            {
                for (float t = 0f; t < max && LastRide != key; t += Time.unscaledDeltaTime) yield return null;
            }

            // ---- radio
            var r = Hideouts.Radio;
            if (r != null)
            {
                gm.DebugSetElapsed(60f);
                yield return Reset(r.Spots["foot"]);
                MoveTo(r.Spots["foot"], null);
                UseSpot("radio/LadderBottom"); yield return null;
                bool roof = Near(pc.transform.position, r.Spots["roof"], 2f);
                bool grounded = Physics.Raycast(pc.transform.position + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                UseSpot("radio/Radio");
                bool deadBefore = !gm.KeypadOpen;
                UseSpot("radio/MastBase"); yield return null;
                bool top = Near(pc.transform.position, r.Spots["mastTop"]);
                bool onPlatform = Physics.Raycast(pc.transform.position + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                UseSpot("radio/Connector");
                bool fixedC = gm.Is("ham_cable") && r.Parts["cableFixed"].activeSelf && !r.Parts["cableLoose"].activeSelf;
                UseSpot("radio/MastDown");
                UseSpot("radio/Radio");
                bool wrongOpen = Press(gm, "0471") && !gm.Is("ham_called");
                Press(gm, RadioCode);
                bool called = gm.Is("ham_called");
                if (gm.KeypadOpen) gm.CloseKeypad();
                Time.timeScale = 4f;
                for (float t = 0f; t < 20f && !heliLanded; t += Time.unscaledDeltaTime) yield return null;
                bool landed = heliLanded && heli != null && Vector3.Distance(heli.transform.position, Hideouts.HeliPad) < 1f;
                BoardHeli();
                yield return WaitRide("radio", 15f);
                Time.timeScale = oldScale;
                bool flew = LastRide == "radio" && RideEnd.y > Hideouts.HeliPad.y + 20f;
                bool good = roof && grounded && deadBefore && top && onPlatform && fixedC && wrongOpen && called && landed && flew;
                if (good) ok++;
                log.AppendLine($"radio: roof {roof} (standing {grounded}), dead before the cable {deadBefore}, mast platform {top} (standing {onPlatform}), cable fixed {fixedC}, wrong slot refused {wrongOpen}, called {called}, helicopter landed {landed}, flew off {flew} -> {(good ? "OK" : "FAIL")}");
                yield return Reset(r.Spots["foot"]);
            }

            // ---- glider
            var g = Hideouts.Glider;
            if (g != null)
            {
                gm.DebugSetElapsed(60f);
                MoveTo(g.Spots["foot"], null);
                UseSpot("glider/LadderBottom"); yield return null;
                bool roof = Near(pc.transform.position, g.Spots["roof"], 2f);
                bool grounded = Physics.Raycast(pc.transform.position + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                UseSpot("glider/Launch");
                bool refused = !riding;
                UseSpot("glider/LadderTop");
                UseSpot("glider/VanSafe");
                bool safeOpen = Press(gm, VanCode) && gm.Has("glider_harness");
                MoveTo(g.Spots["roof"], null);
                Time.timeScale = 4f;
                UseSpot("glider/Launch");
                yield return WaitRide("glider", 30f);
                Time.timeScale = oldScale;
                bool landed = LastRide == "glider" && Vector3.Distance(new Vector3(RideEnd.x, 0, RideEnd.z), new Vector3(Hideouts.GliderLanding.x, 0, Hideouts.GliderLanding.z)) < 3f;
                bool across = landed && Hideouts.GliderLanding.y > world.Data.terrain.landY - 1.5f;
                bool good = roof && grounded && refused && safeOpen && landed && across;
                if (good) ok++;
                log.AppendLine($"glider: roof {roof} (standing on it {grounded}), refused without harness {refused}, van safe {safeOpen}, landed {landed} on dry ground across the Spree {across} ({Hideouts.GliderLanding.x:0},{Hideouts.GliderLanding.z:0}) -> {(good ? "OK" : "FAIL")}");
                yield return Reset(g.Spots["foot"]);
            }

            // ---- zip
            var z = Hideouts.Zip;
            if (z != null)
            {
                gm.DebugSetElapsed(60f);
                MoveTo(z.Spots["foot"], null);
                UseSpot("zip/LadderBottom"); yield return null;
                bool roof = Near(pc.transform.position, z.Spots["roof"], 2f);
                bool grounded = Physics.Raycast(pc.transform.position + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                UseSpot("zip/ZipStart");
                bool refused = !riding;
                UseSpot("zip/Chest");
                bool wrong = Press(gm, "1403") && !gm.Has("zip_trolley");
                Press(gm, ContainerCode);
                bool opened = gm.Has("zip_trolley");
                if (gm.KeypadOpen) gm.CloseKeypad();
                MoveTo(z.Spots["top"], null);
                bool atRope = Physics.Raycast(pc.transform.position + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                Time.timeScale = 4f;
                UseSpot("zip/ZipStart");
                yield return WaitRide("zip", 30f);
                Time.timeScale = oldScale;
                float endGround = world.GroundAt(RideEnd.x, RideEnd.z);
                bool across = LastRide == "zip" && Vector3.Distance(new Vector3(RideEnd.x, 0, RideEnd.z), new Vector3(Hideouts.ZipEnd.x, 0, Hideouts.ZipEnd.z)) < 4f && endGround > world.Data.terrain.landY - 1.5f;
                float span = Vector3.Distance(Hideouts.ZipStart, Hideouts.ZipEnd);
                bool good = roof && grounded && refused && wrong && opened && atRope && across;
                if (good) ok++;
                log.AppendLine($"zip: roof {roof} (standing {grounded}), refused without trolley {refused}, next-inspection date refused {wrong}, chest {opened}, at the gantry {atRope}, rode {span:0} m to the far bank {across} -> {(good ? "OK" : "FAIL")}");
                yield return Reset(z.Spots["foot"]);
            }

            // ---- amphi
            var a = Hideouts.Amphi;
            if (a != null && CarBoat != null)
            {
                gm.DebugSetElapsed(60f);
                MoveTo(a.Spots["inside"], null);
                bool floor = Physics.Raycast(pc.transform.position + Vector3.up * 0.5f, Vector3.down, out var fh, 1.2f, ~0, QueryTriggerInteraction.Ignore) && fh.collider.transform.IsChildOf(a.Root);
                var carIt = Hideouts.CarHull.GetComponent<Interactable>();
                carIt.Use();
                bool noKey = !carRolled;
                if (Keepers.TryGetValue("amphi", out var dit)) { gm.Flag("amphi_tip"); gm.Give("amphi_key", "Key of the LIBELLE"); }
                MoveTo(a.Spots["cabinet"], null);
                UseSpot("amphi/Cabinet");
                bool wrong = Press(gm, "1961") && !gm.Has("amphi_fuel");
                Press(gm, ShedCode);
                bool fuel = gm.Has("amphi_fuel");
                if (gm.KeypadOpen) gm.CloseKeypad();
                MoveTo(a.Spots["inside"], null);
                Time.timeScale = 3f;
                carIt.Use();
                for (float t = 0f; t < 14f && !CarBoat.Driving; t += Time.unscaledDeltaTime) yield return null;
                Time.timeScale = oldScale;
                var cp = CarBoat.transform.position;
                bool afloat = CarBoat.Driving && pc.InBoat && world.GroundAt(cp.x, cp.z) < WaterY(cp) - 0.8f;
                CarBoat.TestThrottle = 1f; CarBoat.TestSteer = 0f;
                yield return new WaitForSeconds(2f);
                bool moves = Vector3.Distance(CarBoat.transform.position, cp) > 2f;
                CarBoat.TestThrottle = 0f;
                bool ending = Story.EscapeText != null && Story.EscapeText.Contains("LIBELLE");
                bool good = floor && noKey && wrong && fuel && afloat && moves && ending;
                if (good) ok++;
                log.AppendLine($"amphi: garage floor {floor}, no key refused {noKey}, build year refused {wrong}, fuel {fuel}, out of the door and afloat {afloat} ({cp.x:0},{cp.z:0}), drives {moves}, own ending {ending} -> {(good ? "OK" : "FAIL")}");
                yield return Reset(a.Spots["inside"]);
                Story.EscapeText = null;
                _ = dit;
            }

            // ---- rescue
            var s = Hideouts.Rescue;
            if (s != null)
            {
                gm.DebugSetElapsed(60f);
                MoveTo(s.Spots["end"], null);
                bool onJetty = Physics.Raycast(pc.transform.position + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                UseSpot("rescue/Fire");
                bool refused = !gm.Is("rescue_fired");
                gm.Flag("rescue_tip"); gm.Give("rescue_pistol", "Flare pistol");
                UseSpot("rescue/SignalBox");
                bool wrong = Press(gm, "2013") && !gm.Has("rescue_flares");
                Press(gm, BoxCode);
                bool flares = gm.Has("rescue_flares");
                if (gm.KeypadOpen) gm.CloseKeypad();
                Time.timeScale = 4f;
                UseSpot("rescue/Fire");
                for (float t = 0f; t < 15f && !boatArrived; t += Time.unscaledDeltaTime) yield return null;
                bool arrived = boatArrived;
                float reach = fireBoat != null ? Vector3.Distance(new Vector3(fireBoat.transform.position.x, 0, fireBoat.transform.position.z), new Vector3(Hideouts.Gauge.x, 0, Hideouts.Gauge.z)) : 999f;
                bool clear = fireBoat != null && Physics.OverlapBox(fireBoat.transform.position + Vector3.up * 0.4f, new Vector3(1.6f, 0.3f, 5.5f), fireBoat.transform.rotation, ~0, QueryTriggerInteraction.Ignore).Length == 0;
                BoardFireBoat();
                yield return WaitRide("rescue", 15f);
                Time.timeScale = oldScale;
                bool sailed = LastRide == "rescue";
                bool good = onJetty && refused && wrong && flares && arrived && reach < 14f && sailed;
                if (good) ok++;
                log.AppendLine($"rescue: on the jetty {onJetty}, refused without pistol {refused}, newest mark refused {wrong}, flares {flares}, boat came alongside {arrived} ({reach:0.0} m from the gauge, hull clear of the jetty {clear}), sailed off {sailed} -> {(good ? "OK" : "FAIL")}");
                yield return Reset(s.Spots["foot"]);
            }

            Time.timeScale = oldScale;
            Testing = false;
            log.AppendLine($"hideouts total: {ok}/5 -> {(ok == 5 && Hideouts.All.Count == 5 && Keepers.Count == 5 ? "OK" : "FAIL")}");
            pc.enabled = false; if (cc) cc.enabled = false;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "hideout_test.txt"), log.ToString());
            Debug.Log("[hideouts test]\n" + log);
        }
    }

    public class HideoutRunner : MonoBehaviour
    {
        void Update() => HideoutCast.Tick();
    }
}
