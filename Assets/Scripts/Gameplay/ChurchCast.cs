using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// The people who stay in the Dorfkirche to the end, and the way out that the church keeps.
    ///
    /// Inside: Küster Matthes (the old sexton) in the front pew, Sophie and Tarek (married an hour ago) before the
    /// altar, and Frau Kühn at the organ on the west gallery. All of them stay.
    ///
    /// The puzzle: below the churchyard, behind the locked Fischerpforte in the fence, the church's old fishing punt
    /// BARTHOLOMÄUS lies chained at the Kirchsteg, with no oars. The sexton gives you the sacristy key and tells you
    /// that the keys are in the Fischertruhe and that Pfarrer Hahn hid the oars in the tower. The parish register on
    /// the lectern says the chest's four wheels are set to "the year our fishermen did not come home, under St.
    /// Peter's window with the keys and the fish"; that plaque says 1847 (the hymn board, 18 and 47, agrees). The chest
    /// holds the old iron key to the gate and the chain. The oars lie on the beam above the great bell: ringing it
    /// shakes them down. With the key and the oars the punt is yours. None of it is on the map.
    /// </summary>
    public static class ChurchCast
    {
        public const string Code = "1847";
        public const string BoatFlag = "church_boat";
        public static readonly List<Npc> People = new List<Npc>();
        public static Npc Sexton, Bride, Groom, Organist;
        public static Boat Punt;
        public static readonly Dictionary<string, Interactable> Spots = new Dictionary<string, Interactable>();
        public static bool ChestOpen, BellRung;
        static GameObject chain, oarsInBoat;

        static GameManager GM => GameManager.I;

        public static void Build(WorldBuilder world, Transform people)
        {
            People.Clear(); Spots.Clear();
            Sexton = Bride = Groom = Organist = null; Punt = null;
            ChestOpen = BellRung = false;
            if (!ChurchInterior.Built) return;
            Characters(people);
            Props();
            BoatAtTheJetty(world, people);
        }

        static float F => ChurchInterior.F;

        static Npc Person(string name, string title, string voice, Look look, float a, float y, float n, float da, float dn, Transform parent)
        {
            var npc = Npc.Create(name, title, look, ChurchInterior.World(a, y, n), ChurchInterior.YawOf(da, dn), parent);
            npc.Rescuable = false;
            npc.Voice = voice;
            People.Add(npc);
            return npc;
        }

        // ================================================================== the people
        static void Characters(Transform parent)
        {
            // ---- Küster Matthes, 78: front pew, south block, by the aisle
            var matthes = Sexton = Person("Küster Matthes", "Joachim Matthes, 78 · sexton of the Dorfkirche for 51 years", "matthes", new Look
            {
                Height = 1.7f, Build = 0.92f, Belly = 0.3f, Skin = new Color(0.88f, 0.75f, 0.66f), Hair = Hair.Short, HairColor = new Color(0.85f, 0.85f, 0.83f),
                Top = new Color(0.32f, 0.3f, 0.27f), Under = new Color(0.85f, 0.85f, 0.8f), Pants = new Color(0.2f, 0.2f, 0.22f), Shoes = new Color(0.12f, 0.1f, 0.08f), Glasses = true,
            }, 4.82f, F, 0.6f, 1f, 0f, parent);
            matthes.Body.Sitting = true;
            matthes.Greeting = () =>
                "Shh... no, never mind, there's no service. Only me and the candles, and the young couple up front. Joachim Matthes, Küster. Fifty-one years I've swept this floor.";
            matthes.Options.Add(new DialogueOption("Why aren't you leaving?", () =>
                "Where would I go at seventy-eight? Somebody has to blow out the candles at the end. Ha. The water will do it for me. No, I stay with the church. We're the same age, nearly.", null, null, true));
            matthes.Options.Add(new DialogueOption("Is there any way off the island from here?", () =>
                "Off the island... You know, there might be. Behind the churchyard, down at the Spree, there's the Kirchsteg, the old church jetty, behind the Fischerpforte, the little iron gate in the fence. " +
                "And at the jetty lies the BARTHOLOMÄUS, our old fishing punt. Every year on Bartholomew's Day we rowed her out for the blessing of the boats. " +
                "She's chained, and the gate is locked. The keys are in the Fischertruhe in the sacristy. And the oars... Pfarrer Hahn put them somewhere up in the tower, out of reach of the boys from Rummelsburg.",
                () => GM.Flag("church_tip")));
            matthes.Options.Add(new DialogueOption("Can I get into the sacristy?", () =>
                "Here. The sacristy key, don't lose it. The chest in there has a lock with four number wheels. Hahn set it in seventy-nine and never told me the numbers. " +
                "'It's written in the church, Joachim,' he said, 'and in the book.' The book is the Kirchenbuch, on the lectern.",
                () => GM.Give("church_sacristy", "Sacristy key"), () => GM.Is("church_tip") && !GM.Has("church_sacristy")));
            matthes.Options.Add(new DialogueOption("Where exactly are the oars?", () =>
                "Up on the bell frame, above the great bell, I think. I'm too old for those stairs. Hahn used to say the bell gives back what it keeps. Whatever that means. Mind your head up there.",
                null, () => GM.Is("church_tip"), true));
            matthes.Options.Add(new DialogueOption("Come with us. There may be room in the punt.", () =>
                "No, no. The BARTHOLOMÄUS takes three, and I take up the room of two. Take the young couple, if they'll go. They won't. Go on, before I change my mind about the key.", null, null, true));

            // ---- Sophie and Tarek, married an hour ago by Pfarrerin Lenz, before the chancel step
            var sophie = Bride = Person("Sophie", "Sophie Haddad, 31 · married at 12:15 today", "sophie", new Look
            {
                Height = 1.67f, Build = 0.9f, Skin = new Color(0.92f, 0.8f, 0.72f), Hair = Hair.Bun, HairColor = new Color(0.55f, 0.35f, 0.18f),
                Top = new Color(0.97f, 0.96f, 0.93f), Pants = new Color(0.97f, 0.96f, 0.93f), Skirt = true, Shoes = new Color(0.9f, 0.88f, 0.84f), Earrings = true,
            }, 7.35f, F, 1.1f, 0f, 1f, parent);
            var tarek = Groom = Person("Tarek", "Tarek Haddad, 33 · the husband, since 12:15", "tarek", new Look
            {
                Height = 1.8f, Skin = new Color(0.78f, 0.6f, 0.46f), Hair = Hair.Short, HairColor = new Color(0.08f, 0.06f, 0.05f), Beard = true, BeardColor = new Color(0.08f, 0.06f, 0.05f),
                Top = new Color(0.1f, 0.12f, 0.2f), Under = new Color(0.95f, 0.95f, 0.95f), Pants = new Color(0.1f, 0.12f, 0.2f), Shoes = new Color(0.05f, 0.05f, 0.05f),
            }, 7.35f, F, 2.1f, 0f, -1f, parent);
            sophie.Greeting = () => "We got married an hour ago! Pfarrerin Lenz did it in ten minutes, then she ran out to ring the bell. I'm Sophie. Mrs. Haddad, since a quarter past twelve.";
            sophie.Options.Add(new DialogueOption("Congratulations. But you have to leave.", () =>
                "Six years engaged. Always waiting for the right moment, the right money, the right venue. This morning the radio said thirty minutes. So: right moment.", null, null, true));
            sophie.Options.Add(new DialogueOption("Aren't you scared?", () =>
                "Terrified. But I'm terrified holding his hand, and that's better than any other way of being terrified.", null, null, true));
            sophie.Options.Add(new DialogueOption("Have you noticed anything odd in here?", () =>
                "Only the organ lady, playing the same two hymns over and over. Eighteen and forty-seven, it says on the board. She says it's tradition. And the sexton keeps looking at the sacristy door.", null, null, true));
            tarek.Greeting = () => "Tarek. The husband. Still getting used to the word. Did you come for the wedding? You're a bit late. And a bit early for the end.";
            tarek.Options.Add(new DialogueOption("Come with us. There might be a boat.", () =>
                "Thank you. Really. But we decided. Her parents are in Hamburg, mine are in Beirut, and none of them can get here. This church is where we said yes. We stay.", null, null, true));
            tarek.Options.Add(new DialogueOption("Why here, of all places?", () =>
                "Sophie was baptised here, in that stone font by the door. Her grandmother lies outside. When the sirens started she said: the Dorfkirche. Not the TV tower, not the airport. Here.", null, null, true));
            tarek.Options.Add(new DialogueOption("Have you heard the bells?", () =>
                "The little storm bell, yes, Lenz rings it from outside. The sexton says there's a great old one up in the tower that hasn't swung in forty years. Its clapper is tied up with a rope.", null, null, true));

            // ---- Frau Kühn, the organist, on the west gallery, playing until the water comes
            float gy = F + 2.25f;
            var kuehn = Organist = Person("Frau Kühn", "Hannelore Kühn, 72 · organist, 44 years on this organ", "kuehn", new Look
            {
                Height = 1.6f, Build = 0.9f, Skin = new Color(0.9f, 0.8f, 0.74f), Hair = Hair.Bun, HairColor = new Color(0.82f, 0.8f, 0.8f),
                Top = new Color(0.45f, 0.36f, 0.55f), Pants = new Color(0.25f, 0.22f, 0.3f), Skirt = true, Shoes = new Color(0.15f, 0.12f, 0.12f), Glasses = true,
            }, -5.72f, gy, 1.6f, -1f, 0f, parent);
            kuehn.Body.Sitting = true;
            kuehn.Greeting = () => "Oh! A visitor on my gallery. Mind the pedals. Hannelore Kühn, organist. Forty-four years on this little organ. I thought I'd play until the water comes.";
            kuehn.Options.Add(new DialogueOption("What are you playing?", () =>
                "Hymn eighteen, then forty-seven. Pfarrer Hahn's Fischzug hymns, for Bartholomew's Day. They've been on the hymn board downstairs since 1979; nobody ever dared take them down. Today it feels right.", null, null, true));
            kuehn.Options.Add(new DialogueOption("Who was Pfarrer Hahn?", () =>
                "Emil Hahn. Pastor here for almost forty years. Stubborn, kind, could fix a roof and a marriage. There's a plaque for him under the window with the star. He wrote everything in the Kirchenbuch. Everything.", null, null, true));
            kuehn.Options.Add(new DialogueOption("You should come with us.", () =>
                "My hands are seventy-two, and they only know two things: this organ, and my husband's face. He lies out in the churchyard now. No, I'll play. Go with God, as we say. And row fast.", null, null, true));
        }

        // ================================================================== the clues and the locks
        const string Register =
            "KIRCHENBUCH STRALAU\n\n" +
            "An old leather book lies open on the lectern. Between the baptisms and the burials, an entry in a firm, slanting hand:\n\n" +
            "\"24 August 1979, Bartholomäustag. Fischzug Sunday. Blessed the boats at the Kirchsteg; hymns 18 and 47, as every year.\n\n" +
            "For the Fischertruhe in the sacristy I have had a new lock made, four wheels. I chose the year our fishermen did not come home. " +
            "It stands on the plaque under St. Peter's window, the one with the keys and the fish. In the chest lies the old key to the Fischerpforte and to the chain of the BARTHOLOMÄUS.\n\n" +
            "The oars I have laid on the beam above the great bell, where no boy from Rummelsburg will find them. To bring them down there is only one way: ring the great bell. It shakes the whole frame.\n\n" +
            "In need, whoever reads this: take the boat. — E. Hahn, Pfr.\"";

        static readonly Dictionary<string, string> Plaques = new Dictionary<string, string>
        {
            ["Plaque ship"] =
                "A stone plaque under the window with the ship:\n\n" +
                "WILHELM AUGUST BÖTTCHER\nSchiffbaumeister zu Stralau\n1781 – 1853\n\n\"He built the boats. The river kept them.\"",
            ["Plaque keys"] =
                "A brass plaque under the window of St. Peter, with the crossed keys and the fish:\n\n" +
                "IN MEMORY OF THE FISHERMEN OF STRALAU\nwho did not come home from the ice of the Rummelsburger See\non Candlemas, 2 February\n\n1 8 4 7\n\n" +
                "Martin Lehmann · Gottlieb Schulze · Carl and Friedrich Wendt · Johann Peters\n\n\"Follow me, and I will make you fishers of men.\" (Matthew 4:19)",
            ["Plaque dove"] =
                "A dark iron plaque under the window with the dove:\n\n" +
                "TO THE PARISHIONERS OF STRALAU\nwho died in the wars\n1914 – 1918 · 1939 – 1945\n\n\"Peace be with them.\"",
            ["Plaque star"] =
                "A stone plaque under the window with the star:\n\n" +
                "PFARRER EMIL HAHN\nserved this parish 1952 – 1991\n\n\"He rang the bell, he mended the roof, and he christened half of Stralau.\"",
        };

        const string Hymns =
            "THE HYMN BOARD\n\n" +
            "Black wood, white tin numbers, a little crooked:\n\n      LIEDER\n        18\n        47\n\n" +
            "Underneath, in faded chalk: \"Bartholomäus, 24.8.\" The numbers have clearly not been changed in a very long time.";

        static Interactable Spot(string prop, System.Func<string> prompt, System.Action use)
        {
            if (!ChurchInterior.Props.TryGetValue(prop, out var go) || go == null) { Debug.LogWarning($"[church] no prop {prop}"); return null; }
            var it = go.GetComponent<Interactable>();
            if (it == null) it = go.AddComponent<Interactable>();
            it.Prompt = prompt;
            it.OnUse = use;
            Spots[prop] = it;
            return it;
        }

        static void Props()
        {
            Spot("Notice board", () => "Read the church's notice board", () => GM.ShowNote(Story.Dorfkirche));
            Spot("Parish register", () => "Read the parish register", () => { GM.ShowNote(Register); GM.Flag("church_register"); });
            Spot("Hymn board", () => "Look at the hymn board", () => GM.ShowNote(Hymns));
            foreach (var kv in Plaques) { string text = kv.Value; Spot(kv.Key, () => "Read the memorial plaque", () => GM.ShowNote(text)); }

            var sd = ChurchInterior.SacristyDoor;
            if (sd != null) { sd.KeyItem = "church_sacristy"; sd.LockedMessage = "Sakristei. Locked. The sexton will have the key."; }
            var gate = ChurchInterior.GateDoor;
            if (gate != null) { gate.KeyItem = "church_key"; gate.LockedMessage = "The Fischerpforte, an old iron gate to the water. Locked, with a big old-fashioned keyhole."; }

            Spot("Fischertruhe", () => ChestOpen ? "The Fischertruhe (open, empty)" : "Fischertruhe: four brass number wheels", () =>
            {
                if (ChestOpen) { GM.Toast("The chest is empty now. It smells of tar and old rope."); return; }
                GM.OpenKeypad(code =>
                {
                    if (code == Code) { GM.CloseKeypad(); OpenChest(); }
                    else { GM.Toast("The wheels click, but the lid won't move."); Audio.Sfx.Play(Audio.Sfx.Locked, ChurchInterior.ChestLid ? ChurchInterior.ChestLid.position : Vector3.zero); }
                });
            });

            var bell = Spot("Bell", () => BellRung ? "Ring the great bell again" : "Untie the clapper and ring the great bell", RingBell);
            var oars = Spot("Oars", () => GM.Has("church_oars") ? "" : "Take the oars", () =>
            {
                GM.Give("church_oars", "Oars of the BARTHOLOMÄUS");
                if (ChurchInterior.OarsOnBeam) ChurchInterior.OarsOnBeam.gameObject.SetActive(false);
                CheckReady();
            });
            if (oars != null) oars.Available = () => BellRung && !GM.Has("church_oars");
            _ = bell;
        }

        static void OpenChest()
        {
            ChestOpen = true;
            if (ChurchInterior.ChestLid) ChurchInterior.ChestLid.localRotation = Quaternion.Euler(-80f, 0, 0);
            Audio.Sfx.Play(Audio.Sfx.Creak, ChurchInterior.ChestLid ? ChurchInterior.ChestLid.position : Vector3.zero);
            GM.Toast("1-8-4-7. The wheels give, and the heavy lid swings up.");
            GM.Give("church_key", "Old iron key (Fischerpforte and the boat's chain)");
            CheckReady();
        }

        /// <summary>The great bell: untie the clapper, ring it; the frame shakes and the oars fall off the top beam.</summary>
        public static void RingBell()
        {
            var pivot = ChurchInterior.BellPivot;
            if (pivot == null) return;
            var swing = pivot.GetComponent<BellSwing>();
            if (swing == null) swing = pivot.gameObject.AddComponent<BellSwing>();
            swing.Ring();
            Audio.Sfx.Play(Audio.Sfx.Bell, pivot.position, 1f);
            if (!BellRung)
            {
                BellRung = true;
                GM.Toast("You slip the rope off the clapper and haul. The great bell booms. The whole frame shudders, and something clatters down from the top beam.", 6f);
                var oars = ChurchInterior.OarsOnBeam;
                if (oars != null) swing.Drop(oars, ChurchInterior.OarsFloor);
            }
            else GM.Toast("BONG. The tower hums for a long time.");
        }

        static void CheckReady()
        {
            bool key = GM.Has("church_key"), oars = GM.Has("church_oars");
            if (Punt != null)
                Punt.LockedText = key ? "You have the key to the chain, but there are no oars aboard. You can't row a punt with your hands."
                    : oars ? "The oars would fit, but the chain is locked. The key must be somewhere in the church."
                    : "The BARTHOLOMÄUS is chained to the jetty with a padlock as big as your fist, and there are no oars aboard.";
            if (!key || !oars || GM.Is(BoatFlag)) return;
            GM.Flag(BoatFlag);
            if (chain) chain.SetActive(false);
            if (oarsInBoat) oarsInBoat.SetActive(true);
            GM.Toast("You have the old key and the oars. The BARTHOLOMÄUS is waiting at the Kirchsteg, behind the Fischerpforte.", 6f);
        }

        // ================================================================== the punt at the Kirchsteg
        static void BoatAtTheJetty(WorldBuilder world, Transform parent)
        {
            if (!ChurchInterior.HasGate) { Debug.LogWarning("[church] no Fischerpforte: no punt"); return; }
            Vector2 g = ChurchInterior.GateCentre, o = ChurchInterior.GateOut, al = ChurchInterior.GateAlong;
            float Ground(Vector2 p) => world.GroundAt(p.x, p.y);
            Vector2 boat = Vector2.zero; float reach = 0f, side = 1f; bool found = false;
            var rot = Quaternion.LookRotation(new Vector3(o.x, 0, o.y));
            for (float r = 4f; r < 24f && !found; r += 0.5f)
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector2 c = g + o * r + al * (2.1f * s);
                    if (Ground(c) > -1.4f || Ground(c + o * 2.8f) > -1.0f || Ground(c - o * 2.6f) > -0.6f || Ground(c + o * 8f) > -1.0f) continue;
                    bool clear = true;
                    foreach (var col in Physics.OverlapBox(new Vector3(c.x, 0.5f, c.y), new Vector3(1.1f, 0.9f, 3.2f), rot, ~0, QueryTriggerInteraction.Ignore))
                        if (!(col is TerrainCollider)) { clear = false; break; }
                    foreach (var other in PartyCast.Vehicles) if (other && Vector2.Distance(new Vector2(other.transform.position.x, other.transform.position.z), c) < 12f) clear = false;
                    foreach (var sup in Boat.Sups) if (sup && Vector2.Distance(new Vector2(sup.transform.position.x, sup.transform.position.z), c) < 12f) clear = false;
                    if (!clear) continue;
                    boat = c; reach = r; side = s; found = true; break;
                }
            if (!found) { Debug.LogWarning("[church] no open water below the Fischerpforte"); return; }

            // the jetty: a short ramp down from the gate, then planks on posts out past the punt
            var host = new GameObject("Kirchsteg");
            host.transform.SetParent(parent, false);
            var mb = new MeshBuilder();
            float deckY = ChurchInterior.Deck; const float hw = 0.8f;
            float land = ChurchInterior.GateLand;
            Vector2 j0 = g - o * (land + 0.3f), j2 = g + o * (reach + 2.0f);
            mb.Wall(Mats.PierWood, j0, j2, deckY - 0.2f, deckY, hw * 2f, 0.5f);
            Vector2 sideN = new Vector2(-o.y, o.x) * (hw - 0.1f);
            for (float t = -land + 1f; t <= reach + 2.01f; t += 2f)
            {
                if (Ground(g + o * t) > deckY - 0.4f) continue;           // still on the bank: the planks lie on it
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector2 pp = g + o * t + sideN * s;
                    mb.Box(Mats.Trunk, new Vector3(pp.x - 0.1f, -3f, pp.y - 0.1f), new Vector3(pp.x + 0.1f, deckY + (t > reach - 1f ? 0.45f : 0.05f), pp.y + 0.1f));
                }
            }
            // a cast-iron bollard by the punt, and a little lantern post at the end
            Vector2 bollard = g + o * (reach + 0.6f) + al * (side * (hw - 0.2f));
            mb.Box(Mats.Black, new Vector3(bollard.x - 0.1f, deckY, bollard.y - 0.1f), new Vector3(bollard.x + 0.1f, deckY + 0.4f, bollard.y + 0.1f));
            var jetty = mb.Build("Planks", host.transform, true);
            jetty.isStatic = true;

            // the punt: tarred planks, a white and blue stripe, three thwarts, rowlocks; local +z is the bow
            var root = new GameObject("Church punt BARTHOLOMÄUS");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(boat.x, 0.05f, boat.y);
            root.transform.rotation = rot;
            var hb = new MeshBuilder();
            var tar = Mats.Colored(new Color(0.24f, 0.17f, 0.11f), 0.35f);
            var plank = Mats.Colored(new Color(0.55f, 0.42f, 0.28f), 0.2f);
            var stripe = Mats.Colored(new Color(0.15f, 0.32f, 0.6f), 0.4f);
            hb.Box(tar, new Vector3(-0.6f, -0.2f, -2.3f), new Vector3(0.6f, -0.12f, 2.0f));
            foreach (float sx in new[] { -1f, 1f })
            {
                hb.Box(tar, new Vector3(sx > 0 ? 0.58f : -0.65f, -0.2f, -2.3f), new Vector3(sx > 0 ? 0.65f : -0.58f, 0.3f, 2.0f));
                hb.Box(stripe, new Vector3(sx > 0 ? 0.645f : -0.655f, 0.18f, -2.3f), new Vector3(sx > 0 ? 0.655f : -0.645f, 0.26f, 2.0f));
                hb.Wall(tar, new Vector2(sx * 0.62f, 2.0f), new Vector2(0f, 2.75f), -0.12f, 0.34f, 0.07f);
                hb.Box(Mats.Metal, new Vector3(sx * 0.62f - 0.03f, 0.3f, -0.25f), new Vector3(sx * 0.62f + 0.03f, 0.4f, -0.15f));     // rowlocks
            }
            hb.Box(tar, new Vector3(-0.65f, -0.2f, -2.36f), new Vector3(0.65f, 0.3f, -2.3f));
            hb.Triangle(plank, new Vector3(-0.6f, 0.3f, 2.0f), new Vector3(0f, 0.32f, 2.7f), new Vector3(0.6f, 0.3f, 2.0f), Vector2.zero, Vector2.up, Vector2.right);
            hb.Box(plank, new Vector3(-0.58f, -0.12f, -2.25f), new Vector3(0.58f, -0.1f, 1.95f));                                  // floorboards
            foreach (float z in new[] { -1.9f, -0.35f, 1.15f }) hb.Box(plank, new Vector3(-0.58f, 0.06f, z - 0.15f), new Vector3(0.58f, 0.11f, z + 0.15f));
            var hull = hb.Build("Hull", root.transform, true);
            Boat.AddLabel(root.transform, "BARTHOLOMÄUS", new Vector3(0.66f, 0.05f, 0.9f), Quaternion.Euler(0, -90, 0), 0.03f, new Color(0.95f, 0.93f, 0.85f));
            Boat.AddLabel(root.transform, "BARTHOLOMÄUS", new Vector3(-0.66f, 0.05f, 0.9f), Quaternion.Euler(0, 90, 0), 0.03f, new Color(0.95f, 0.93f, 0.85f));
            var seat = new GameObject("Seat");
            seat.transform.SetParent(root.transform, false);
            seat.transform.localPosition = new Vector3(0, 0.08f, -0.35f);
            var b = Punt = Boat.Custom(root, hull, seat.transform, "BARTHOLOMÄUS", BoatFlag, 6.5f, true, world);
            b.Seats = new List<Vector3> { new Vector3(0, 0.08f, 1.15f), new Vector3(0, 0.08f, -1.9f) };
            b.LockedPrompt = "The church punt BARTHOLOMÄUS, chained to the jetty";
            b.ReadyPrompt = "Row the church punt BARTHOLOMÄUS";
            b.BoardText = "You unlock the old chain and let it slide into the water, fit the oars into the rowlocks and push off. The BARTHOLOMÄUS is heavy, but she floats as if she remembers how.";
            CheckReady();

            // the chain from the bow ring to the bollard (until you have the key and the oars), and the oars aboard after
            var cm = new MeshBuilder();
            Vector3 bowL = new Vector3(0, 0.3f, 2.6f);
            Vector3 bolL = root.transform.InverseTransformPoint(new Vector3(bollard.x, deckY + 0.3f, bollard.y));
            Vector3 mid = (bowL + bolL) * 0.5f + Vector3.down * 0.35f;
            ChainLinks(cm, bowL, mid); ChainLinks(cm, mid, bolL);
            cm.Box(Mats.Metallic(new Color(0.55f, 0.5f, 0.35f), 0.6f, 0.8f), bowL + new Vector3(-0.06f, -0.12f, 0.0f), bowL + new Vector3(0.06f, 0.02f, 0.06f));
            chain = cm.Build("Chain", root.transform, false); chain.isStatic = false;
            var om = new MeshBuilder();
            foreach (float sx in new[] { -0.3f, 0.3f })
            {
                om.Box(Mats.Wood, new Vector3(sx - 0.03f, 0.12f, -2.0f), new Vector3(sx + 0.03f, 0.17f, 0.8f));
                om.Box(Mats.Wood, new Vector3(sx - 0.08f, 0.12f, 0.8f), new Vector3(sx + 0.08f, 0.15f, 1.45f));
            }
            oarsInBoat = om.Build("Oars aboard", root.transform, false); oarsInBoat.isStatic = false;
            oarsInBoat.SetActive(GM != null && GM.Is(BoatFlag));
            if (GM != null && GM.Is(BoatFlag)) chain.SetActive(false);
        }

        static void ChainLinks(MeshBuilder mb, Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.09f));
            var iron = Mats.Colored(new Color(0.22f, 0.2f, 0.18f), 0.4f);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (i + 0.5f) / n);
                mb.Box(iron, p - Vector3.one * 0.025f, p + Vector3.one * 0.025f);
            }
        }
    }

    /// <summary>The great bell swinging after a pull, and the oars falling off the beam.</summary>
    public class BellSwing : MonoBehaviour
    {
        float t0 = -99f;
        Transform drop; Vector3 dropFrom, dropTo; float dropT0;

        public void Ring() { t0 = Time.time; }

        public void Drop(Transform what, Vector3 floorWorld)
        {
            drop = what; dropFrom = what.position; dropTo = floorWorld; dropT0 = Time.time + 0.6f;
        }

        void Update()
        {
            float t = Time.time - t0;
            transform.localRotation = Quaternion.Euler(t < 9f ? Mathf.Sin(t * 2.6f) * 32f * Mathf.Exp(-t * 0.35f) : 0f, 0, 0);
            if (drop != null && Time.time >= dropT0)
            {
                float k = Mathf.Clamp01((Time.time - dropT0) / 0.55f);
                drop.position = Vector3.Lerp(dropFrom, dropTo, k * k);
                if (k >= 1f) drop = null;
            }
        }
    }
}
