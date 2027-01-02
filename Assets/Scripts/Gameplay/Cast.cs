using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// Story setup: which doors open, the furnished story flats, the props with clues, every neighbour with
    /// their dialogue, the animals, and the two protagonists Marcus and Avgu.
    /// Everyone except Marcus and Avgu is fictional.
    /// </summary>
    public class Cast
    {
        readonly House h13, h14, h15;
        readonly Transform people;
        readonly WorldBuilder world;
        public Humanoid MarcusFig, AvguFig;
        public Vector3 SpawnPos;
        public float SpawnYaw;
        public Vector3 IntroCamPos, IntroCamLook;
        public int TotalRescuable;
        public Npc Schulz, Gordon, Emma, Mila;

        static GameManager GM => GameManager.I;

        public Cast(House[] houses, WorldBuilder world, Transform parent)
        {
            h13 = houses[0]; h14 = houses[1]; h15 = houses[2];
            this.world = world;
            people = new GameObject("People & animals").transform;
            people.SetParent(parent, false);
        }

        static float Y(int level) => Site.LevelY(level);
        static float Yaw(float local) => Site.Yaw + local;
        static Vector3 L(float x, float y, float z) => Site.ToWorld(x, y, z);   // site-local → world

        // ===================================================================================== doors
        /// <summary>Called before the houses are built so the custom flats are not auto-furnished.</summary>
        public static void MarkCustomFlats(House h13, House h14)
        {
            h13.CustomFlats.Add(House.Key(4, House.HomeUnit));
            h13.CustomFlats.Add(House.Key(Site.TopFloor, "128"));
            h13.Furnished = true;
            h13.HomeLevel = 4;
        }

        void Open(House h, int level, string unit, string label = null, bool swingOpen = false)
        {
            if (!h.Doors.TryGetValue(House.Key(level, unit), out var d)) { Debug.LogWarning($"no door {level}:{unit}"); return; }
            d.Jammed = false;
            if (swingOpen) d.Toggle();
        }

        void Note(House h, int level, string unit, string msg)
        {
            if (h.Doors.TryGetValue(House.Key(level, unit), out var d)) d.LockedMessage = msg;
        }

        public void Build()
        {
            // ---- doors of no. 13
            Open(h13, 4, House.HomeUnit, swingOpen: true);
            Open(h13, 4, "401");
            Open(h13, 1, "102");
            Open(h13, 2, "206");
            Open(h13, 3, "305", swingOpen: true);
            Open(h13, 0, "002", swingOpen: true);
            var d128 = h13.Doors[House.Key(Site.TopFloor, "128")];
            d128.Jammed = false;
            d128.KeyItem = "key128";
            d128.LockedMessage = "Flat 128, J. Krüger. Locked. Gordon the caretaker has the spare keys.";
            Note(h13, 4, "402", "A note on 402: \"Gone to my sister in Marzahn. Good luck everyone. — Kaya\"");
            Note(h13, 4, "404", "Flat 404. Locked. You hear a radio inside, but nobody answers.");
            Note(h13, 3, "301", "Someone has written on 301 in marker: \"ROOF?? → no helicopters. Go to the water.\"");
            Note(h13, 2, "207", "Flat 207. A child's drawing of a rainbow on the door. Nobody home.");

            StoryProps();
            Neighbours();
            StreetPeople();
            ShopPeople();
            FactoryPeople();
            PartyCast.Build(world, people);
            ChurchCast.Build(world, people);
            TunnelPeople();
            Footballers();
            Gardener();
            Animals();
            StreetFamilies.Build(world, people);
            Protagonists();
        }

        // ===================================================================================== flats
        /// <summary>Furniture of the story flats: must run before the houses are built (it goes into their meshes).</summary>
        public void Furnish()
        {
            Flat407();
            Flat128();
            GordonsCorner();
        }

        /// <summary>Marcus and Avgu's flat 407: living room with open kitchen and the glass front, bedroom, hall.</summary>
        void Flat407()
        {
            var h = h13; float y = Y(4);
            var white = Mats.PaintWhite;
            // open kitchen along the north wall, island, fridge
            h.FurnSolid(white, new Vector3(-6.0f, y, 5.7f), new Vector3(-2.75f, y + 0.9f, 6.3f));
            h.FurnSolid(Mats.Anthracite, new Vector3(-6.02f, y + 0.9f, 5.68f), new Vector3(-2.73f, y + 0.94f, 6.32f));
            h.FurnDeco(white, new Vector3(-5.6f, y + 1.5f, 5.95f), new Vector3(-3.0f, y + 2.2f, 6.3f));                 // wall cupboards
            h.FurnSolid(Mats.Wood, new Vector3(-5.0f, y, 4.55f), new Vector3(-3.2f, y + 0.92f, 5.15f));                 // island
            // dining table by the glass front
            h.FurnSolid(Mats.Wood, new Vector3(-11.7f, y + 0.72f, 3.7f), new Vector3(-10.4f, y + 0.76f, 4.6f));
            h.FurnSolid(Mats.Metal, new Vector3(-11.1f, y, 4.1f), new Vector3(-11.0f, y + 0.72f, 4.2f));
            foreach (var c in new[] { new Vector2(-10.6f, 3.35f), new Vector2(-11.5f, 3.35f), new Vector2(-10.6f, 4.95f), new Vector2(-11.5f, 4.95f) })
                h.FurnSolid(Mats.Fabric(new Color(0.25f, 0.25f, 0.27f)), new Vector3(c.x - 0.2f, y, c.y - 0.2f), new Vector3(c.x + 0.2f, y + 0.46f, c.y + 0.2f));
            // sofa against the bedroom wall, coffee table, armchair by the balcony, bookshelf
            h.FurnSolid(Mats.Fabric(new Color(0.32f, 0.36f, 0.4f)), new Vector3(-8.6f, y, 1.12f), new Vector3(-6.2f, y + 0.82f, 2.0f));
            h.FurnSolid(Mats.Wood, new Vector3(-8.0f, y, 2.4f), new Vector3(-6.8f, y + 0.42f, 3.0f));
            h.FurnSolid(Mats.Fabric(new Color(0.75f, 0.62f, 0.4f)), new Vector3(-10.8f, y, 1.4f), new Vector3(-10.0f, y + 0.8f, 2.2f));
            h.FurnSolid(Mats.Wood, new Vector3(-4.45f, y, 3.25f), new Vector3(-4.05f, y + 1.9f, 4.15f));
            h.FurnDeco(Mats.Fabric(new Color(0.8f, 0.78f, 0.72f)), new Vector3(-9.2f, y, 2.2f), new Vector3(-6.0f, y + 0.01f, 3.6f));   // rug
            h.FurnDeco(Mats.Leaves(1), new Vector3(-12.4f, y, 2.7f), new Vector3(-11.9f, y + 1.4f, 3.2f));
            h.FurnDeco(Mats.Leaves(2), new Vector3(-10.7f, y, 5.4f), new Vector3(-10.2f, y + 1.1f, 5.9f));
            // bedroom: bed, wardrobe, nightstands
            h.FurnSolid(Mats.Fabric(new Color(0.85f, 0.83f, 0.78f)), new Vector3(-8.1f, y, -1.35f), new Vector3(-6.5f, y + 0.5f, 0.65f));
            h.FurnSolid(Mats.Wood, new Vector3(-8.1f, y + 0.5f, -1.35f), new Vector3(-6.5f, y + 1.0f, -1.25f));
            h.FurnSolid(Mats.Wood, new Vector3(-5.6f, y, -1.35f), new Vector3(-4.15f, y + 2.0f, -0.75f));
            h.FurnSolid(Mats.Wood, new Vector3(-8.6f, y, -1.35f), new Vector3(-8.15f, y + 0.5f, -0.9f));
            h.FurnSolid(Mats.Wood, new Vector3(-6.45f, y, -1.35f), new Vector3(-6.0f, y + 0.5f, -0.9f));
            // hall: shoe rack, coats, a Brazil-green box of football boots
            h.FurnSolid(Mats.Wood, new Vector3(-1.85f, y, 1.4f), new Vector3(-1.5f, y + 0.5f, 2.6f));
            h.FurnDeco(Mats.Fabric(new Color(0.3f, 0.25f, 0.4f)), new Vector3(-1.75f, y + 1.2f, 2.8f), new Vector3(-1.5f, y + 1.7f, 3.4f));
            h.FurnSolid(Mats.Colored(new Color(0.1f, 0.55f, 0.25f)), new Vector3(-3.9f, y, 3.5f), new Vector3(-3.4f, y + 0.35f, 4.05f));
        }

        /// <summary>Gordon's spot in the Keller of no. 13: the sump pump at the house connection.</summary>
        void GordonsCorner()
        {
            var h = h13; float y = Y(-1);
            h.FurnSolid(Mats.Colored(new Color(0.15f, 0.35f, 0.65f), 0.4f), new Vector3(-0.9f, y, -12.4f), new Vector3(-0.3f, y + 0.6f, -11.9f));
            h.FurnDeco(Mats.Black, new Vector3(-0.65f, y + 0.6f, -12.3f), new Vector3(-0.55f, y + 2.0f, -12.2f));
            h.FurnDeco(Mats.Metal, new Vector3(0.6f, y, -12.4f), new Vector3(1.2f, y + 0.9f, -12.0f));     // toolbox
            h.FurnDeco(Mats.InteriorWater, new Vector3(-1.3f, y + 0.005f, -12.5f), new Vector3(1.3f, y + 0.02f, -10.8f));   // puddle
        }

        void Flat128()
        {
            var h = h13; float y = Y(Site.TopFloor);
            // big flat at the Spree end: living room, desk by the window, sailing stuff everywhere
            h.FurnSolid(Mats.Wood, new Vector3(-6.4f, y, -6.8f), new Vector3(-4.8f, y + 0.75f, -5.9f));      // desk
            h.FurnSolid(Mats.Fabric(new Color(0.2f, 0.3f, 0.5f)), new Vector3(2.5f, y, -9.5f), new Vector3(4.7f, y + 0.8f, -8.6f));  // sofa
            h.FurnSolid(Mats.Wood, new Vector3(3.0f, y, -7.6f), new Vector3(4.2f, y + 0.42f, -7.0f));
            h.FurnSolid(Mats.Wood, new Vector3(5.5f, y, -5.0f), new Vector3(7.0f, y + 0.9f, -4.5f));          // sideboard
            h.FurnSolid(Mats.Fabric(new Color(0.8f, 0.78f, 0.72f)), new Vector3(-7.0f, y, -12.5f), new Vector3(-5.0f, y + 0.5f, -10.9f));
            h.FurnSolid(Mats.PaintWhite, new Vector3(-4.0f, y, -3.0f), new Vector3(-1.8f, y + 0.9f, -2.3f));  // kitchen
            h.FurnDeco(Mats.Colored(new Color(0.9f, 0.4f, 0.05f)), new Vector3(1.6f, y, -6.0f), new Vector3(2.2f, y + 1.0f, -5.5f));   // life ring
            h.FurnDeco(Mats.PaintWhite, new Vector3(-1.0f, y, -12.0f), new Vector3(0.3f, y + 0.4f, -11.3f));                           // fenders
            h.FurnDeco(Mats.Colored(new Color(0.1f, 0.2f, 0.45f)), new Vector3(7.5f, y, -10.0f), new Vector3(8.0f, y + 1.8f, -9.4f));   // sails bag
            var l = new GameObject("Daylight 128").AddComponent<Light>();
            l.transform.SetParent(h.Root, false);
            l.transform.localPosition = new Vector3(0, y + 2.3f, -7f);
            l.type = LightType.Point; l.range = 11; l.intensity = 0.5f; l.color = new Color(0.85f, 0.9f, 1f);
        }

        /// <summary>A park bench on the Spree path (world position, yaw).</summary>
        /// <summary>Somebody standing at a world position; not counted as rescuable when they won't be saved.</summary>
        Npc PersonW(string name, string title, Look look, Vector3 world, float worldYaw, bool rescuable)
        {
            Vector2 l = Site.ToLocal2(world);
            var n = Person(name, title, look, null, l.x, 0, l.y, worldYaw - Site.Yaw);
            if (!rescuable) TotalRescuable--;
            return n;
        }

        void SitOnBench(Npc n)
        {
            n.Body.Sitting = true;
            Vector3 back = -n.transform.forward * 0.2f;
            Bench(n.transform.position + back, n.transform.eulerAngles.y);
        }

        float GroundW(float x, float z) => Site.InSlab(new Vector3(x, 0, z)) ? Site.GroundY : world.GroundAt(x, z) + Sidewalks.Lift(new Vector2(x, z));

        // ------------------------------------------------------------------ the kids' match on the Sportplatz
        void Footballers()
        {
            var match = Football.Create(people);
            if (match == null) return;
            var blue = new Color(0.12f, 0.32f, 0.78f); var red = new Color(0.8f, 0.14f, 0.12f);
            Look Kid(float h, Color skin, Hair hair, Color hairC, Color bib) => new Look
            {
                Height = h, Child = true, Build = 0.9f, Skin = skin, Hair = hair, HairColor = hairC,
                Top = bib, ShortSleeves = true, Pants = new Color(0.1f, 0.1f, 0.12f), Shoes = new Color(0.9f, 0.9f, 0.9f), ChunkyShoes = true,
            };
            var light = new Color(0.93f, 0.8f, 0.7f); var tan = new Color(0.78f, 0.6f, 0.45f); var dark = new Color(0.45f, 0.32f, 0.22f);
            var kids = new (string name, string title, Look look, int team, Vector2 home)[]
            {
                ("Finn", "Finn, 10 · Blau", Kid(1.42f, light, Hair.Short, new Color(0.75f, 0.6f, 0.3f), blue), 0, new Vector2(-8f, 0f)),
                ("Emir", "Emir, 9 · Blau", Kid(1.36f, tan, Hair.Curly, new Color(0.1f, 0.07f, 0.05f), blue), 0, new Vector2(-22f, -8f)),
                ("Ole", "Ole, 8 · Blau", Kid(1.3f, light, Hair.Short, new Color(0.9f, 0.8f, 0.55f), blue), 0, new Vector2(-34f, 0f)),
                ("Leonie", "Leonie, 10 · Rot", Kid(1.44f, light, Hair.Ponytail, new Color(0.45f, 0.25f, 0.12f), red), 1, new Vector2(8f, 0f)),
                ("Kofi", "Kofi, 9 · Rot", Kid(1.38f, dark, Hair.Short, new Color(0.06f, 0.05f, 0.05f), red), 1, new Vector2(22f, 8f)),
                ("Mia", "Mia, 8 · Rot", Kid(1.28f, tan, Hair.Ponytail, new Color(0.15f, 0.1f, 0.07f), red), 1, new Vector2(34f, 0f)),
            };
            var all = new List<Npc>();
            foreach (var k in kids)
            {
                var pos = Sportplatz.ToWorld(k.home.x, k.home.y);
                var n = PersonW(k.name, k.title, k.look, pos, 0f, false);
                n.transform.position = pos;
                n.Rescuable = false;
                n.Voice = k.team == 0 ? "finn" : "leonie";
                match.AddKid(n, k.team, k.home);
                all.Add(n);
            }
            string score() => $"{Football.TeamName[0]} {match.Score[0]} : {match.Score[1]} {Football.TeamName[1]}";
            const string finnLost = "Go away! You lost. We don't like you. We stay here with Mama and Papa.";
            const string leonieLost = "Loser, loser! We don't like you. Go away.";
            const string brandtWon = "You beat all six of them? ...Then they chose. We go where the children go. Lead the way.";
            all[0].Greeting = () => match.ChallengeDone && !match.PlayerWon ? finnLost
                : match.Challenge ? "Haha, you're slow! Come on, get the ball!"
                : "Hey! You want to play with us? Ask my Mama on the bench, she decides.";
            all[0].Options.Add(new DialogueOption("Shouldn't you get away from the water?", () =>
                "Mama says the water won't come up to the Sportplatz. And the game isn't finished! Next goal wins.", null, null, true));
            all[0].Options.Add(new DialogueOption("What's the score?", () => "It's " + score() + ". But Leonie cheats.", null, null, false));
            all[3].Greeting = () => match.ChallengeDone && !match.PlayerWon ? leonieLost : "You're on Blau? Then you lose! Haha. Rot is the best!";
            all[3].Options.Add(new DialogueOption("Your parents should take you somewhere safe.", () =>
                "They said we stay together, all of us, and that it's okay. Papa is sitting over there. Can we play now?", null, null, true));
            for (int i = 0; i < all.Count; i++)
            {
                if (i == 0 || i == 3) continue;
                var n = all[i];
                n.Greeting = i < 3 ? (System.Func<string>)(() => "Pass! Pass! I'm free!") : () => "Hier! Hier! To me!";
            }

            // the parents on a bench inside the fence, beside the gate, watching: they have decided to stay with the children
            Vector3 bench = Sportplatz.ToWorld(-(Sportplatz.GateHalfWidth + 4.5f), -Sportplatz.HalfWidth - 1.9f);
            bench.y = GroundW(bench.x, bench.z);
            float faceYaw = Mathf.Atan2(Sportplatz.Across.x, Sportplatz.Across.y) * Mathf.Rad2Deg;
            var brandt = PersonW("Frau Brandt", "Katrin Brandt · Leonie's and Ole's mother · staying", new Look
            {
                Height = 1.69f, Build = 0.92f, Skin = new Color(0.92f, 0.79f, 0.7f), Hair = Hair.Bun, HairColor = new Color(0.5f, 0.35f, 0.2f),
                Top = new Color(0.55f, 0.62f, 0.5f), Pants = new Color(0.2f, 0.22f, 0.3f),
            }, bench, faceYaw, false);
            var demir = PersonW("Herr Demir", "Murat Demir · Emir's father · staying", new Look
            {
                Height = 1.8f, Build = 1.1f, Skin = new Color(0.78f, 0.6f, 0.45f), Hair = Hair.Short, HairColor = new Color(0.1f, 0.08f, 0.06f), Beard = true,
                BeardColor = new Color(0.1f, 0.08f, 0.06f), Top = new Color(0.15f, 0.16f, 0.2f), Pants = new Color(0.25f, 0.27f, 0.3f),
            }, bench + new Vector3(Sportplatz.Along.x, 0, Sportplatz.Along.y) * 1.2f, faceYaw, false);
            brandt.Rescuable = demir.Rescuable = false;
            match.Parents.Add(brandt); match.Parents.Add(demir);
            SitOnBench(brandt); SitOnBench(demir);
            match.AfterMatchLines.Add((all[0], finnLost)); match.AfterMatchLines.Add((all[3], leonieLost)); match.AfterMatchLines.Add((brandt, brandtWon));
            brandt.Greeting = () => match.ChallengeDone && match.PlayerWon ? brandtWon
                : match.ChallengeDone ? "You lost. A deal is a deal: we stay. Go, please, and good luck."
                : match.Challenge ? "Go on, then! Show them!"
                : "Look at them. They haven't been this happy in weeks. You want to play with them?";
            // the match is the parents' call: ask them on the bench, and if you beat all six, the families come with you
            const string ask = "Can I play a match against the children? If I win, you all come with me to the boat.";
            const string kickOff = "Against all six of them? ...Alright. If you beat them, we come with you, all of us. If you lose, you let us stay. Kinder! A match against all of you, first to three! Ole, in goal!";
            System.Func<bool> canAsk = () => !match.Challenge && !match.ChallengeDone;
            brandt.Options.Insert(0, new DialogueOption(ask, () => kickOff, () => match.StartChallenge(), canAsk, false, true));
            demir.Options.Insert(0, new DialogueOption(ask, () => "Haha! You against our champions? Okay, deal. You win, we follow you. You lose, you leave us here. Emir! Finn! A match, first to three!",
                () => match.StartChallenge(), canAsk, false, true));
            brandt.Options.Add(new DialogueOption("There's a boat. The children could come with us.", () =>
                "No. We talked about it this morning, all the parents. We stay together. I won't have them terrified in a little boat in that storm. Let them finish their game.", null, null, true));
            brandt.Options.Add(new DialogueOption("The wave will reach the Sportplatz too.", () =>
                "I know. They don't. That's how I want it. Go, please. And thank you for asking.", null, null, true));
            demir.Options.Add(new DialogueOption("They beat... no, I beat them. They want to come with me.", () =>
                "Then we come too. A promise to a child is a promise. Murat Demir doesn't break promises. Katrin, get up, we're going.", null, () => match.ChallengeDone && match.PlayerWon && demir.State != NpcState.Follow, true));
            demir.Greeting = () => "Emir! Pass the ball, Finn is free! ... Ah, hello. Sit, if you want. The best seat on Stralau.";
            demir.Options.Add(new DialogueOption("Please, Herr Demir, take Emir and come with us.", () =>
                "My father came to Berlin in 1971 with one suitcase. Stralau is our home. We stay, together. Whatever happens.", null, null, true));
        }

        // ------------------------------------------------------------------ the Kleingartenanlage "Alfred Kowalke"
        void Gardener()
        {
            if (!Allotments.Built) return;
            Vector3 p = Allotments.GardenerSpot;
            var k = PersonW("Herr Kowalski", "Bernd Kowalski, 76 · Laube 17 · staying", Old(false, new Color(0.35f, 0.42f, 0.3f), new Color(0.85f, 0.85f, 0.82f), 1.72f), p, Allotments.GardenerYaw, false);
            k.Rescuable = false;
            k.Greeting = () => "Na? You want tomatoes? Take, take. Nobody else will eat them now.";
            k.Options.Add(new DialogueOption("Herr Kowalski, the water is coming. You have to go.", () =>
                "Forty years I have this Laube. Since before the Wall came down. The Spree, she takes what she wants. She can take me with my tomatoes.", null, null, true));
            k.Options.Add(new DialogueOption("Who was Alfred Kowalke?", () =>
                "A communist, a resistance fighter against the Nazis. They executed him in 1944. The gardens carry his name, and there is a stone for him by the gate.", null, null, true));
        }

        // ------------------------------------------------------------------ people in the streets
        void StreetPeople()
        {
            var grey = new Color(0.8f, 0.8f, 0.78f);

            // ---- Herr Wolff, 84, on a bench by the Spree with a bottle of red: he is staying
            var wolff = PersonW("Herr Wolff", "Horst Wolff, 84 · staying", Old(false, new Color(0.35f, 0.3f, 0.25f), grey, 1.7f), L(76f, 0, -27.3f), Site.Yaw + 180f, false);
            SitOnBench(wolff);
            wolff.Greeting = () => "Setz dich ruhig. Sit. Look at the river. Sixty years I look at this river, and today it comes to visit me, ja?";
            wolff.Options.Add(new DialogueOption("Herr Wolff, the water is coming. Please come with us.", () =>
                "Nein, nein. My Gerda lies on the Friedhof by the Dorfkirche. I stay with her. Go, go! You are young, you have things to do.", null, null, true));
            wolff.Options.Add(new DialogueOption("Aren't you afraid?", () =>
                "Afraid? I was afraid in 1945, when I was a boy. Today I have my wine and my view. Not bad, for an ending.", null, null, true));

            // ---- Ingrid and Klaus, at the tables outside Kap Frida with their wine
            var frida = Shops.Find("Kap Frida");
            Vector3 fp = frida != null && !float.IsNaN(frida.floorY) ? frida.P(1.3f, 0, -2.0f) : L(-150f, 0, 120f);
            float fyaw = frida != null ? Mathf.Atan2(-frida.n.x, -frida.n.y) * Mathf.Rad2Deg : 0f;
            var klaus = PersonW("Klaus", "Klaus, 67 · staying", Old(false, new Color(0.2f, 0.3f, 0.45f), grey, 1.78f), fp, fyaw + 90f, false);
            var ingrid = PersonW("Ingrid", "Ingrid, 66 · staying", Old(true, new Color(0.75f, 0.55f, 0.3f), new Color(0.85f, 0.8f, 0.7f), 1.64f),
                fp + (frida != null ? new Vector3(frida.u.x, 0, frida.u.y) * -2.6f : Vector3.right * 2.6f), fyaw - 90f, false);
            klaus.Body.Sitting = ingrid.Body.Sitting = true;
            klaus.Body.Hold(Humanoid.Prop.WineGlass, new Color(0.95f, 0.88f, 0.5f), 11f);
            ingrid.Body.Hold(Humanoid.Prop.WineGlass, new Color(0.95f, 0.88f, 0.5f), 13f);
            klaus.Group = ingrid.Group = new List<Npc> { klaus, ingrid };
            klaus.Greeting = () => "Prost! The waiter has gone, so it is self-service now. Want a glass? It's a good Riesling.";
            klaus.Options.Add(new DialogueOption("You have to leave, right now. The wave is coming.", () =>
                "We know. We heard the radio at seven. We talked about it, and we decided. Forty-one years married, thirty of them on Stralau. We stay together, right here.", null, null, true));
            klaus.Options.Add(new DialogueOption("There's a boat. There's room.", () =>
                "Then fill it with the young ones and the children. Really. We are fine.", null, null, true));
            ingrid.Greeting = () => "Don't look so sad, Liebes. Go and save the ones who want to be saved.";
            ingrid.Options.Add(new DialogueOption("Are you sure?", () => "Klaus snores. I won't miss that. Everything else... yes. I'm sure.", null, null, true));

            // ---- an angler on the Caroline-Tübbecke-Ufer, and a woman doing yoga on the meadow
            var petzold = PersonW("Herr Petzold", "Uwe Petzold, angler · staying", new Look
            {
                Height = 1.76f, Build = 1.1f, Belly = 0.6f, Skin = new Color(0.9f, 0.72f, 0.6f), Hair = Hair.Short, HairColor = grey,
                Top = new Color(0.3f, 0.35f, 0.22f), Pants = new Color(0.25f, 0.27f, 0.2f), Cap = true, Beard = true, BeardColor = grey,
            }, L(112f, 0, -29.6f), Site.Yaw + 180f, false);
            var rod = new MeshBuilder();
            rod.Box(Mats.Black, new Vector3(-0.012f, -0.65f, -0.012f), new Vector3(0.012f, -0.6f + 2.6f, 0.012f));
            var rodGo = rod.Build("Fishing rod", petzold.Body.ArmR, false);
            rodGo.transform.localRotation = Quaternion.Euler(50f, 0, 0);
            petzold.Greeting = () => "Pssst! You scare the fish. They bite before a storm, always. Look at that, the float is dancing!";
            petzold.Options.Add(new DialogueOption("The flood is coming! Come with us!", () =>
                "So are the fish, kid. Thirty years I fish this spot. I'm not leaving it to the water.", null, null, true));

            var maja = PersonW("Maja", "Maja, 35 · staying", new Look
            {
                Height = 1.68f, Build = 0.88f, Skin = new Color(0.93f, 0.8f, 0.7f), Hair = Hair.Bun, HairColor = new Color(0.55f, 0.35f, 0.2f),
                Top = new Color(0.55f, 0.75f, 0.7f), ShortSleeves = true, Pants = new Color(0.2f, 0.2f, 0.25f), Shoes = new Color(0.9f, 0.78f, 0.7f),
            }, L(-46f, 0, -6f), Site.Yaw + 200f, false);
            maja.Greeting = () => "Breathe in... and out. Whatever comes, comes.";
            maja.Options.Add(new DialogueOption("You'll drown if you stay here!", () =>
                "Then I will go calmly. I've been running my whole life. Not today. Namaste, and good luck.", null, null, true));

            // ---- Lina and Jamal: left home last night for Berghain, queued, danced till morning, and took the S-Bahn
            // out to Stralau to watch the sunrise. Now the land link is about to break and they are stuck on the peninsula.
            var meet = Shops.Find("EDEKA");
            Vector3 rp = meet != null && !float.IsNaN(meet.floorY) ? meet.P(-8f, 0, -7f) : L(-220f, 0, 230f);
            var lina = PersonW("Lina", "Lina, 27 · on her way back from Berghain", new Look
            {
                Height = 1.7f, Build = 0.88f, Skin = new Color(0.93f, 0.8f, 0.72f), Hair = Hair.Long, HairColor = new Color(0.08f, 0.07f, 0.07f),
                Top = new Color(0.06f, 0.06f, 0.07f), Pants = new Color(0.05f, 0.05f, 0.06f), Shoes = new Color(0.05f, 0.05f, 0.05f), ChunkyShoes = true,
                SunglassesOnHead = true, Chain = new Color(0.8f, 0.8f, 0.82f), Earrings = true, Bag = new Color(0.1f, 0.1f, 0.1f),
            }, rp, Site.Yaw, true);
            var jamal = PersonW("Jamal", "Jamal, 31 · on his way back from Berghain", new Look
            {
                Height = 1.8f, Build = 1.0f, Skin = new Color(0.72f, 0.55f, 0.42f), Hair = Hair.Curly, HairColor = new Color(0.07f, 0.06f, 0.05f), Beard = true,
                BeardColor = new Color(0.07f, 0.06f, 0.05f),
                Top = new Color(0.05f, 0.05f, 0.06f), ShortSleeves = true, Oversized = true,
                Pants = new Color(0.08f, 0.08f, 0.09f), Baggy = true, Shoes = new Color(0.95f, 0.95f, 0.93f), ChunkyShoes = true, Chain = new Color(0.8f, 0.8f, 0.82f),
            }, rp + new Vector3(1.1f, 0, 0.4f), Site.Yaw + 20f, true);
            lina.Group = jamal.Group = new List<Npc> { lina, jamal };
            lina.Greeting = () => lina.State == NpcState.Follow ? "Right behind you. Don't lose us." :
                "We left home at eleven last night for Berghain. Two hours in the queue, ten hours inside, and then we came out here to see the sunrise over the water. Now they say Markgrafendamm is about to break? How do we get home?";
            lina.Options.Add(new DialogueOption("The land strip won't hold. Come with us to the boat.", () =>
                "A boat. Okay. Okay! Jamal, wake up, we're leaving.", () => lina.Follow(), () => lina.State == NpcState.Idle));
            FollowOptions(lina);
            jamal.Greeting = () => jamal.State == NpcState.Follow ? "We're with you." :
                "I've been awake for twenty-six hours and my ears are still ringing. Someone said the peninsula is cut off. Is it true about the water?";
            jamal.Options.Add(new DialogueOption("How did you end up here?", () =>
                "After the club we took the Ringbahn to Ostkreuz and walked out here for the river. Best idea of the night, I said. Lina will never let me forget it.", null, null, true));
            jamal.Options.Add(new DialogueOption("Come with us, there is a boat.", () =>
                "Then let's go. Lina, yalla!", () => jamal.Follow(), () => jamal.State == NpcState.Idle));
            FollowOptions(jamal);

            // ---- people running west along Alt-Stralau, towards the Ringbahn and Ostkreuz
            var route = Passerby.StreetRoute(world.Data, "Alt-Stralau", 1f, GroundW);
            if (route.Count > 4)
            {
                Look[] looks =
                {
                    new Look { Height = 1.82f, Skin = new Color(0.85f, 0.68f, 0.55f), Hair = Hair.Short, Top = new Color(0.6f, 0.15f, 0.15f), Pants = new Color(0.2f, 0.2f, 0.3f), Bag = new Color(0.2f, 0.3f, 0.2f) },
                    new Look { Height = 1.66f, Build = 0.9f, Skin = new Color(0.55f, 0.38f, 0.27f), Hair = Hair.Ponytail, HairColor = new Color(0.1f, 0.07f, 0.05f), Top = new Color(0.9f, 0.9f, 0.88f), Pants = new Color(0.25f, 0.3f, 0.5f) },
                    new Look { Height = 1.75f, Skin = new Color(0.93f, 0.8f, 0.7f), Hair = Hair.Fringe, HairColor = new Color(0.75f, 0.6f, 0.35f), Top = new Color(0.15f, 0.35f, 0.6f), Pants = new Color(0.15f, 0.15f, 0.18f), Cap = true },
                    new Look { Height = 1.7f, Build = 0.92f, Skin = new Color(0.9f, 0.76f, 0.64f), Hair = Hair.Bun, HairColor = new Color(0.3f, 0.2f, 0.12f), Top = new Color(0.85f, 0.6f, 0.2f), Pants = new Color(0.2f, 0.2f, 0.22f), Bag = new Color(0.5f, 0.3f, 0.2f) },
                    new Look { Height = 1.88f, Build = 1.05f, Skin = new Color(0.4f, 0.28f, 0.2f), Hair = Hair.Short, HairColor = new Color(0.05f, 0.05f, 0.05f), Top = new Color(0.25f, 0.25f, 0.28f), Pants = new Color(0.35f, 0.32f, 0.25f), Beard = true },
                };
                string[] names = { "A man with a backpack", "A woman in a hurry", "A runner", "A woman with a suitcase", "A tall man" };
                for (int i = 0; i < looks.Length; i++)
                {
                    var h = Humanoid.Create("Passerby " + i, looks[i], people);
                    var pb = h.gameObject.AddComponent<Passerby>();
                    pb.Route = route;
                    pb.Ground = GroundW;
                    pb.Speed = 4.8f + i * 0.35f;
                    pb.DisplayName = names[i];
                    bool woman = i == 1 || i == 3;
                    pb.Voice = woman ? "runner_f" : "runner_m";
                    pb.Shouts = woman ? Passerby.RunnerLinesF : Passerby.RunnerLinesM;
                    pb.Begin(Mathf.Clamp(i * route.Count / (looks.Length + 1), 0, route.Count - 2), i == 0 ? 0f : 4f + i * 9f);
                }
            }
        }

        void Bench(Vector3 pos, float yaw)
        {
            var mb = new MeshBuilder();
            mb.Box(Mats.Wood, new Vector3(-0.9f, 0.42f, -0.22f), new Vector3(0.9f, 0.47f, 0.22f));
            mb.Box(Mats.Wood, new Vector3(-0.9f, 0.47f, -0.25f), new Vector3(0.9f, 0.9f, -0.2f));   // the backrest behind the sitter
            foreach (var x in new[] { -0.8f, 0.8f }) mb.Box(Mats.Anthracite, new Vector3(x - 0.04f, 0, -0.2f), new Vector3(x + 0.04f, 0.42f, 0.2f));
            var go = mb.Build("Bench", people, true);
            go.isStatic = false;
            go.transform.position = new Vector3(pos.x, world.GroundAt(pos.x, pos.z), pos.z);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        GameObject Prop(House h, string name, Vector3 min, Vector3 max, Material m, string prompt, System.Action onUse)
        {
            var go = new GameObject(name);
            go.transform.SetParent(h.Root, false);
            var mb = new MeshBuilder();
            mb.Box(m, min, max);
            var built = mb.Build("Mesh", go.transform, true);
            built.isStatic = false;
            if (onUse != null)
            {
                var it = built.AddComponent<Interactable>();
                it.Prompt = () => prompt;
                it.OnUse = onUse;
            }
            return go;
        }

        void StoryProps()
        {
            float y4 = Y(4);
            Prop(h13, "Phone", new Vector3(-11.1f, y4 + 0.76f, 3.95f), new Vector3(-10.9f, y4 + 0.79f, 4.2f), Mats.Black, "Check the phone (1 voicemail)", () =>
            {
                GM.ShowNote(Story.Voicemail);
                if (!GM.Is("voicemail"))
                {
                    GM.Flag("voicemail");
                    GM.Flag("plan");
                    if (!GM.Is("gordon")) { GM.Flag("gordon"); GM.SetObjective(Story.ObjectiveGordon); }
                }
            });
            Prop(h13, "Radio", new Vector3(-4.8f, y4 + 0.94f, 5.85f), new Vector3(-4.4f, y4 + 1.14f, 6.05f), Mats.Colored(new Color(0.5f, 0.3f, 0.15f)), "Listen to the radio", () =>
            {
                string last = "RADIO: static...";
                foreach (var r in Story.Radio) if (GM.Elapsed >= r.time) last = r.text;
                GM.Say(last, 9f);
                if (!Audio.Voice.RadioBusy) Audio.Voice.Radio(last);
            });
            Prop(h13, "Fridge", new Vector3(-6.7f, y4, 5.65f), new Vector3(-6.02f, y4 + 1.95f, 6.3f), Mats.PaintWhite, "Read the note on the fridge", () => GM.ShowNote(Story.FridgeNote));
            Prop(h13, "Couple photo", new Vector3(-7.7f, y4 + 1.3f, 1.06f), new Vector3(-7.1f, y4 + 1.62f, 1.1f), Mats.Colored(new Color(0.85f, 0.7f, 0.4f)), "Look at the photos", () =>
            {
                GM.ShowNote(Story.CouplePhoto);
                GM.Give("photos", "Your photos");
            });
            var l = new GameObject("Window light 407").AddComponent<Light>();
            l.transform.SetParent(h13.Root, false);
            l.transform.localPosition = new Vector3(-8f, y4 + 2.3f, 3.6f);
            l.type = LightType.Point; l.range = 9; l.intensity = 0.55f; l.color = new Color(1f, 0.85f, 0.7f);

            // Krüger's flat 128
            float y5 = Y(Site.TopFloor);
            Prop(h13, "Letter", new Vector3(-5.9f, y5 + 0.75f, -6.5f), new Vector3(-5.5f, y5 + 0.77f, -6.2f), Mats.Paper, "Read the note on the desk", () =>
            {
                GM.ShowNote(Story.KruegerLetter);
                if (!GM.Is("letter")) { GM.Flag("letter"); GM.UpdateCodeObjective(); }
            });
            Prop(h13, "Photo", new Vector3(6.0f, y5 + 0.9f, -4.85f), new Vector3(6.5f, y5 + 1.3f, -4.75f), Mats.Colored(new Color(0.3f, 0.45f, 0.6f)), "Look at the framed photo", () =>
            {
                GM.ShowNote(Story.BoatPhoto);
                GM.Learn("year");
            });
            Prop(h13, "Lift sign", new Vector3(1.45f, Y(0) + 1.2f, 10.92f), new Vector3(1.88f, Y(0) + 1.55f, 10.96f), Mats.Paper, "Read the sign on the lift", () => GM.ShowNote(Story.ElevatorSign));
        }

        // ------------------------------------------------------------------ the people who keep the shops open
        /// <summary>Somebody who stays inside a shop, at an exact shop-local spot (x along the facade, z into the room).</summary>
        Npc ShopNpc(Shops.Shop s, string name, string title, Look look, float x, float z, bool facingDoor, bool seat)
        {
            Vector3 pos = s.P(x, 0f, z);
            Vector2 dir = facingDoor ? s.n : -s.n;
            var n = Npc.Create(name, title, look, pos, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, people);
            n.Rescuable = false;
            if (seat)
            {
                n.Body.Sitting = true;
                // a simple stool under the seat
                var mb = new MeshBuilder();
                mb.Box(Mats.Colored(new Color(0.25f, 0.25f, 0.27f), 0.3f), new Vector3(-0.2f, 0, -0.25f), new Vector3(0.2f, 0.45f, 0.15f));
                var st = mb.Build("Stool", people, true);
                st.transform.position = pos; st.transform.rotation = n.transform.rotation;
            }
            return n;
        }

        void ShopPeople()
        {
            var grey = new Color(0.82f, 0.82f, 0.8f);

            // ---- Kap Frida: Nele at the espresso machine, still serving, and a regular waiting for his cup
            var frida = Shops.Find("Kap Frida");
            if (frida != null && !float.IsNaN(frida.floorY))
            {
                float fw = frida.width / 2, FD = frida.depth;
                var intoRoom = -frida.u;
                var nele = Npc.Create("Nele", "Nele, 27 · barista at Kap Frida · staying", new Look
                {
                    Height = 1.66f, Build = 0.9f, Woman = true, Skin = new Color(0.94f, 0.82f, 0.72f), Hair = Hair.Bun, HairColor = new Color(0.75f, 0.45f, 0.25f),
                    Top = new Color(0.15f, 0.15f, 0.16f), ShortSleeves = true, Pants = new Color(0.22f, 0.22f, 0.25f), Apron = true, ApronColor = new Color(0.16f, 0.3f, 0.28f),
                    Earrings = true, Shoes = new Color(0.9f, 0.9f, 0.88f),
                }, frida.P(fw - 1.12f, 0f, FD * 0.5f - 0.3f), Mathf.Atan2(intoRoom.x, intoRoom.y) * Mathf.Rad2Deg, people);
                nele.Rescuable = false;
                nele.gameObject.AddComponent<Barista>().Init(Mathf.Atan2(frida.u.x, frida.u.y) * Mathf.Rad2Deg);
                nele.Greeting = () => "Hi! Yes, we're open. The boss went home, but the machine is warm and somebody has to make the coffee. What can I get you?";
                nele.Options.Add(new DialogueOption("A Flat White, please. (3,90 €)", () => "One Flat White. Oat or normal? Doesn't matter today. There you go, careful, it's hot.", () => Groceries.Buy("flatwhite")));
                nele.Options.Add(new DialogueOption("A Cappuccino. (3,60 €)", () => "Cappuccino with a heart on top. Because why not, on a day like this.", () => Groceries.Buy("cappuccino")));
                nele.Options.Add(new DialogueOption("A slice of cake. (4,20 €)", () => "Take the chocolate one. Frida baked it this morning. It shouldn't go to the fish.", () => Groceries.Buy("kuchen")));
                nele.Options.Add(new DialogueOption("Why are you still working?", () =>
                    "Because people keep coming in. Everybody wants one last normal thing. A coffee is a normal thing. When the water's at the door, I'll go up on the roof.", null, null, true));
                var gerd = Npc.Create("Gerd", "Gerd, 58 · a regular at Kap Frida · staying", new Look
                {
                    Height = 1.8f, Build = 1.05f, Belly = 0.4f, Skin = new Color(0.88f, 0.72f, 0.62f), Hair = Hair.Short, HairColor = grey, Glasses = true,
                    Top = new Color(0.35f, 0.38f, 0.45f), Pants = new Color(0.2f, 0.2f, 0.22f),
                }, frida.P(fw - 2.85f, 0f, FD * 0.5f), Mathf.Atan2(frida.u.x, frida.u.y) * Mathf.Rad2Deg, people);
                gerd.Rescuable = false;
                gerd.Body.Hold(Humanoid.Prop.Cup, new Color(0.16f, 0.3f, 0.28f), 7f);
                gerd.Greeting = () => "Morning. Every day at this counter since 2009, a Flat White, extra hot. Not stopping now.";
                gerd.Options.Add(new DialogueOption("The flood is coming. Come with us.", () =>
                    "After this cup. ...And maybe after the next one. Nele makes them too good. Go, go, I'll find my way.", null, null, true));
            }

            // ---- Insel Cafe: the old Turkish couple who have run it for decades, and their oldest regular
            var cafe = Shops.Find("Insel Cafe");
            if (cafe != null && !float.IsNaN(cafe.floorY))
            {
                float D = cafe.depth, w = cafe.width / 2;
                var huseyin = ShopNpc(cafe, "Hüseyin", "Hüseyin, 74 · runs the Insel Cafe · staying", new Look
                {
                    Height = 1.7f, Build = 1.05f, Belly = 0.5f, Skin = new Color(0.8f, 0.62f, 0.48f), Hair = Hair.Short, HairColor = grey,
                    Beard = false, Top = new Color(0.92f, 0.92f, 0.9f), Pants = new Color(0.25f, 0.24f, 0.22f), Apron = true, ApronColor = new Color(0.9f, 0.88f, 0.82f), Glasses = true,
                }, 0.9f, D - 1.3f, true, false);
                var ayse = ShopNpc(cafe, "Ayşe", "Ayşe, 71 · runs the Insel Cafe · staying", new Look
                {
                    Height = 1.58f, Build = 1.0f, Belly = 0.3f, Woman = true, Skin = new Color(0.82f, 0.64f, 0.5f), Hair = Hair.Bun, HairColor = new Color(0.55f, 0.5f, 0.48f),
                    Top = new Color(0.45f, 0.18f, 0.22f), Skirt = true, Pants = new Color(0.3f, 0.25f, 0.28f), Apron = true, ApronColor = new Color(0.85f, 0.55f, 0.35f),
                }, -1.2f, D - 1.3f, true, false);
                huseyin.Group = ayse.Group = new List<Npc> { huseyin, ayse };
                huseyin.Greeting = () => "Hoş geldin! Come in, come in. Çay? The Schrippen are fresh, we baked at four o'clock like every day.";
                huseyin.Options.Add(new DialogueOption("The wave is coming. You have to close and leave, now!", () =>
                    "Thirty-eight years I open this door at six. Ayşe says: we close when the island closes. Maybe today the island closes. Then we are here, inside, together.", null, null, true));
                huseyin.Options.Add(new DialogueOption("Why won't you come to the boat?", () =>
                    "Look at him, Herr Albrecht, by the window. Ninety years. Every morning one Kaffee, one Schrippe, the newspaper. Who sits with him if we go?", null, null, true));
                ayse.Greeting = () => "Otur, evladım, sit. Eat something. Nobody saves anybody on an empty stomach.";
                huseyin.Options.Add(new DialogueOption("A Kaffee, please. (2,20 €)", () => "Filterkaffee, fresh pot. Two euro twenty. Put your money away, today it's on the house. No? Okay, okay.", () => Groceries.Buy("kaffee")));
                ayse.Options.Add(new DialogueOption("A çay, please. (1,20 €)", () => "Çay, in a proper glass, two sugar. Drink while it's hot, canım.", () => Groceries.Buy("cay")));
                ayse.Options.Add(new DialogueOption("A Pfannkuchen. (1,60 €)", () => "With plum jam, the last tray. Take it. Sugar is good for running.", () => Groceries.Buy("pfannkuchen")));
                ayse.Options.Add(new DialogueOption("Please, come with us. There's still time.", () =>
                    "Our children are in Antalya, safe, thank God. We are old, canım. Take a Pfannkuchen for the road, and go. Go! Allah korusun.", null, null, true));

                // the 90-year-old painter and writer, at the table by the window with his newspaper
                var albrecht = ShopNpc(cafe, "Herr Albrecht", "Konrad Albrecht, 90 · painter and writer · staying", new Look
                {
                    Height = 1.68f, Build = 0.85f, Skin = new Color(0.92f, 0.8f, 0.72f), Hair = Hair.Fringe, HairColor = new Color(0.95f, 0.95f, 0.93f),
                    Beard = true, BeardColor = new Color(0.93f, 0.93f, 0.9f), Glasses = true, Cane = true,
                    Top = new Color(0.32f, 0.28f, 0.22f), Plaid = new Color(0.45f, 0.38f, 0.3f), Under = new Color(0.9f, 0.88f, 0.82f), Pants = new Color(0.28f, 0.26f, 0.24f),
                }, -w + 1.6f, D * 0.45f - 0.62f, false, true);
                // the newspaper, held open in front of him
                // the newspaper, held open with both hands in front of his chest (parented to the torso, so it stays in his hands)
                albrecht.Body.Reading = true;
                var paper = new MeshBuilder();
                var sheet = Mats.Colored(new Color(0.9f, 0.88f, 0.82f), 0.05f);
                var ink = Mats.Colored(new Color(0.25f, 0.25f, 0.25f), 0.05f);
                // two open pages with a slight fold in the middle, headline band and text columns
                paper.Box(sheet, new Vector3(-0.27f, -0.17f, -0.004f), new Vector3(0f, 0.17f, 0.004f));
                paper.Box(sheet, new Vector3(0f, -0.17f, -0.004f), new Vector3(0.27f, 0.17f, 0.004f));
                var print = Mats.Colored(new Color(0.55f, 0.55f, 0.53f), 0.05f);
                foreach (float f in new[] { -1f, 1f })   // print on both sides: front page outward, inner pages to him
                {
                    paper.Box(ink, new Vector3(-0.25f, 0.1f, f * 0.0055f - 0.0015f), new Vector3(0.25f, 0.14f, f * 0.0055f + 0.0015f));
                    for (int c = 0; c < 4; c++)
                        paper.Box(print, new Vector3(-0.24f + c * 0.125f, -0.14f, f * 0.005f - 0.001f), new Vector3(-0.14f + c * 0.125f, 0.07f, f * 0.005f + 0.001f));
                }
                var pg = paper.Build("Newspaper", albrecht.Body.Body, false);
                // body space: hands end up about 0.38 m above the hip pivot and 0.6 m forward
                pg.transform.localPosition = new Vector3(0f, 0.4f, 0.6f);
                pg.transform.localRotation = Quaternion.Euler(-20f, 0, 0);   // top tilted towards him
                albrecht.Greeting = () => "Hm? ...Ah. Sit, sit, but quietly. The Morgenpost says the water is coming. The Morgenpost has said many things in ninety years.";
                albrecht.Options.Add(new DialogueOption("Herr Albrecht, please, come with us. The flood will reach the café.", () =>
                    "I painted this river for seventy years. Every grey, every green it has. Today it brings me a colour I have never seen. I would like to stay and look. Go on, young man.", null, null, true));
                albrecht.Options.Add(new DialogueOption("What are you reading?", () =>
                    "A review of my last book, from 1974. Terrible review. The critic was right, the book was too long. Like this morning.", null, null, true));
                albrecht.Options.Add(new DialogueOption("You're a writer?", () =>
                    "Painter first, writer when the hands began to shake. Four novels, two hundred pictures, one wife, God rest her. Hüseyin has a drawing of mine behind the till. Ask him for it, after.", null, null, true));
            }

            // ---- EDEKA: two cashiers who keep the tills open, wave or no wave
            var edeka = Shops.Find("EDEKA");
            if (edeka != null && !float.IsNaN(edeka.floorY))
            {
                var krause = ShopNpc(edeka, "Frau Krause", "Gisela Krause, 68 · Kasse 1 · staying", new Look
                {
                    Height = 1.62f, Build = 1.05f, Belly = 0.4f, Woman = true, Skin = new Color(0.93f, 0.8f, 0.72f), Hair = Hair.Bun, HairColor = new Color(0.75f, 0.6f, 0.5f),
                    Glasses = true, Top = new Color(0.95f, 0.85f, 0.2f), Collar = new Color(0.12f, 0.25f, 0.55f), Pants = new Color(0.15f, 0.2f, 0.4f), Earrings = true,
                }, 2.4f + 0.75f, 1.75f, false, true);
                var hoffmann = ShopNpc(edeka, "Frau Hoffmann", "Brigitte Hoffmann, 71 · Kasse 2 · staying", new Look
                {
                    Height = 1.6f, Build = 0.95f, Woman = true, Skin = new Color(0.92f, 0.78f, 0.7f), Hair = Hair.Fringe, HairColor = grey,
                    Glasses = true, Top = new Color(0.95f, 0.85f, 0.2f), Collar = new Color(0.12f, 0.25f, 0.55f), Pants = new Color(0.15f, 0.2f, 0.4f),
                }, 4.8f + 0.75f, 1.75f, false, true);
                // facing the belt (along the facade), not the back wall
                foreach (var c in new[] { krause, hoffmann })
                {
                    Vector2 d = -edeka.u;
                    c.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 0);
                    c.Yaw = c.transform.eulerAngles.y;
                }
                krause.Group = hoffmann.Group = new List<Npc> { krause, hoffmann };
                krause.Greeting = () => "Kasse eins ist offen, junger Mann. Haben Sie eine Payback-Karte? ...No? Also.";
                krause.Options.Add(new DialogueOption("Frau Krause, the wave is coming! You have to get out!", () =>
                    "Forty-two years I sit at this Kasse. I sat here when the Wall came down, I sat here through Corona. For a bit of Spree I don't get up. Tüte? Zehn Cent.", null, null, true));
                krause.Options.Add(new DialogueOption("Aren't you scared?", () =>
                    "Scared? Kindchen, I worked the Saturday before Christmas in 1990. Nothing scares me anymore.", null, null, true));
                hoffmann.Greeting = () => "Don't distract her, she's counting the till. We close at ten. Not one minute before.";
                hoffmann.Options.Add(new DialogueOption("Please, there's a boat. Come with us.", () =>
                    "A boat? I get seasick on the Spreedampfer. Nee, we stay. Somebody has to keep order here, or they all walk out without paying.", null, null, true));
            }

            // ---- the police cordon past the EDEKA: one officer turns everybody back
            if (World.Cordon.Walls.Count > 0)
            {
                var cop = Npc.Create("Polizist", "Polizeikommissar Yilmaz · holds the cordon", new Look
                {
                    Height = 1.86f, Build = 1.1f, Skin = new Color(0.78f, 0.6f, 0.47f), Hair = Hair.Short, HairColor = new Color(0.1f, 0.08f, 0.06f),
                    Beard = true, BeardColor = new Color(0.12f, 0.1f, 0.08f), Top = new Color(0.1f, 0.14f, 0.28f), Collar = new Color(0.9f, 0.9f, 0.85f),
                    Pants = new Color(0.08f, 0.1f, 0.2f), Shoes = new Color(0.05f, 0.05f, 0.05f), Cap = true,
                }, World.Cordon.OfficerSpot, World.Cordon.OfficerYaw, people);
                cop.Rescuable = false;
                cop.Voice = "polizist";
                cop.Greeting = () => "Stop. Here it ends. Nobody goes past this barrier, on foot, by bike, by bus. Turn around, please.";
                cop.Options.Add(new DialogueOption("Why can't we go through? The runners did.", () =>
                    "Those were the last ones. Markgrafendamm is breaking, the Ringbahn bridge is closed. Ten minutes from now the street behind me is a river. I'm not sending anyone into that.", null, null, true));
                cop.Options.Add(new DialogueOption("Then how do we get off Stralau?", () =>
                    "By water. The THW ship waits at the Spree bend, east, past the end of the peninsula. Find a boat. People here have boats. Go!", null, null, true));
                cop.Options.Add(new DialogueOption("Are you staying here?", () =>
                    "Until they call me back. Then I go over the barrier last. Go now, and close the gate behind you. That was a joke. Go.", null, null, true));
            }

            // ---- Radladen.: the owner gives every bike away, there is no tomorrow to sell them
            var rad = Shops.Find("Radladen.");
            if (rad != null && !float.IsNaN(rad.floorY))
            {
                float w = rad.width / 2, D = rad.depth;
                var joerg = ShopNpc(rad, "Jörg", "Jörg Lindemann, 61 · owns the bike shop · staying", new Look
                {
                    Height = 1.84f, Build = 1.05f, Skin = new Color(0.9f, 0.74f, 0.64f), Hair = Hair.Short, HairColor = new Color(0.62f, 0.6f, 0.56f),
                    Beard = true, BeardColor = new Color(0.6f, 0.58f, 0.55f), Glasses = true,
                    Top = new Color(0.2f, 0.22f, 0.25f), Apron = true, ApronColor = new Color(0.12f, 0.12f, 0.13f), Pants = new Color(0.2f, 0.25f, 0.35f),
                    Shoes = new Color(0.25f, 0.2f, 0.15f),
                }, -w + 2.8f, D - 0.75f, true, false);
                joerg.Greeting = () => "Moin! Na, looking for a bike? Take one. Any one. Free. Who is going to pay for them tomorrow, the Spree?";
                joerg.Options.Add(new DialogueOption("Really? For free?", () =>
                    "Look out the window. In half an hour this shop is an aquarium. I'd rather watch my bikes ride away than rust under the water. Take one for your friend too. And a helmet, ja?", null, null, true));
                joerg.Options.Add(new DialogueOption("Which one is the fastest?", () =>
                    $"The {Shops.FlagshipModel}, there on the podium. Carbon, two batteries, motor unlocked: twice as fast as any normal bike. Not street legal, not even close. Today nobody is checking.", null, null, true));
                joerg.Options.Add(new DialogueOption("Come with us, there's a boat.", () =>
                    "Thirty years I fix bikes on this island. Every chain, every puncture on Stralau went through these hands. I stay with my shop. Somebody has to switch off the lights. Now ride, ride!", null, null, true));
            }

            // ---- Haus an der Spree: 20 residents and the two nurses who stay with them
            var care = Shops.Find("Haus an der Spree");
            if (care != null && !float.IsNaN(care.floorY) && Shops.CareRooms.Count >= 20) CareHome(care);

            // ---- URBAyN Berlin: the bar was set up for a first-birthday party. The guests never came.
            var bar = Shops.Find("URBAyN Berlin");
            if (bar != null && !float.IsNaN(bar.floorY))
            {
                float w = bar.width / 2, D = bar.depth;
                var deniz = ShopNpc(bar, "Deniz", "Deniz Aydın, 29 · runs the bar at URBAyN · staying", new Look
                {
                    Height = 1.7f, Build = 0.95f, Skin = new Color(0.82f, 0.64f, 0.5f), Hair = Hair.Ponytail, HairColor = new Color(0.12f, 0.08f, 0.06f),
                    Woman = true, Top = new Color(0.06f, 0.36f, 0.4f), Apron = true, ApronColor = new Color(0.1f, 0.1f, 0.11f), Pants = new Color(0.12f, 0.12f, 0.14f),
                    Earrings = true, Shoes = new Color(0.9f, 0.9f, 0.88f), ChunkyShoes = true,
                }, w - 0.95f, D * 0.5f, false, false);
                // behind the counter, facing the room
                deniz.transform.rotation = Quaternion.LookRotation(new Vector3(-bar.u.x, 0, -bar.u.y));
                deniz.Greeting = () => "Hey, welcome to URBAyN! Sorry about the mess. Thirty kids and their parents booked us for a first birthday at four. Then the sirens started. The cake is still here.";
                deniz.Options.Add(new DialogueOption("Can I get something to drink?", () =>
                    "On the house, everything is on the house today. Here, a cold Club-Mate. Drink, you look like you have a long run ahead of you.",
                    () => { var pc = GameManager.I.Player; if (pc != null) pc.RefillStamina(); GameManager.I.Toast("Club-Mate: stamina full again.", 2.5f); }, null, true));
                deniz.Options.Add(new DialogueOption("Why are you still here?", () =>
                    "My bar, my first own thing, opened two years ago. I put up every flag on that ceiling myself this morning. If the water wants it, it has to come in and get it. I'll be on the roof with the bottle of good gin.", null, null, true));
                deniz.Options.Add(new DialogueOption("What's around here?", () =>
                    "Radladen next door gives away bikes, Jörg has gone completely crazy. The water side is Flaschenkai, you can walk along it to the Spree. And the boats are on the other side of the island, at Alt-Stralau.", null, null, true));

                // two of the parents who came anyway, sitting at the party table with the cake
                var dad = ShopNpc(bar, "Tobias", "Tobias, 38 · came for the party anyway", new Look
                {
                    Height = 1.86f, Skin = new Color(0.93f, 0.8f, 0.72f), Hair = Hair.Short, HairColor = new Color(0.55f, 0.4f, 0.25f), Beard = true,
                    BeardColor = new Color(0.5f, 0.36f, 0.22f), Top = new Color(0.85f, 0.85f, 0.8f), Pants = new Color(0.25f, 0.3f, 0.4f),
                }, -w + 1.6f - 0.72f, 1.6f + 0.4f + 0.62f * 2, true, false);
                dad.Body.Sitting = true;
                dad.transform.rotation = Quaternion.LookRotation(new Vector3(bar.u.x, 0, bar.u.y));
                dad.Greeting = () => "Our little Emil turns one today. He's asleep in the stroller, he doesn't know anything. We just wanted ten minutes with the cake, then we run. Promise.";
                dad.Options.Add(new DialogueOption("Run now. The boats are at Alt-Stralau.", () => "Ja, ja. Ten minutes. Happy birthday, Emil.", null, null, true));
            }
        }

        // ===================================================================================== the factory lofts
        public static readonly List<Npc> FactoryResidents = new List<Npc>();

        /// <summary>People still at home in the loft factory and the Palmkernölspeicher, each with a tip for getting away.</summary>
        void FactoryPeople()
        {
            FactoryResidents.Clear();
            Npc At(string key, string name, string title, Look look, string voice, bool sit)
            {
                if (!World.Factories.OpenFlats.TryGetValue(key, out var flat)) return null;
                var pos = sit ? flat.sofa : Vector3.Lerp(flat.centre, flat.door, 0.45f);
                var n = Npc.Create(name, title, look, pos, sit ? flat.sofaYaw : flat.yaw, people);
                n.Rescuable = false;
                n.Voice = voice;
                if (sit) n.Body.Sitting = true;
                FactoryResidents.Add(n);
                return n;
            }

            // ---- loft factory, 2nd floor, courtyard side: the SUP instructor
            var mira = At("loft-2-1-3", "Mira", "Mira Sandoval, 34 · teaches stand-up paddling · waiting for her girlfriend", new Look
            {
                Height = 1.72f, Skin = new Color(0.78f, 0.6f, 0.46f), Hair = Hair.Bun, HairColor = new Color(0.15f, 0.1f, 0.07f), Woman = true,
                Top = new Color(0.1f, 0.55f, 0.62f), ShortSleeves = true, Pants = new Color(0.12f, 0.12f, 0.14f), Shoes = new Color(0.9f, 0.9f, 0.88f), SunglassesOnHead = true,
            }, "mira", false);
            if (mira != null)
            {
                mira.Greeting = () => "Oh! The door was open, sorry, I'm packing. Dry bag, phone, whistle. Are you from the house? You look like you're looking for a way off this island.";
                mira.Options.Add(new DialogueOption("Is there any way off without a key?", () =>
                    "My paddle boards! Two of them, Nixe and Welle, at the quay in front of the Palmkernölspeicher, the big brick warehouse on Nixenkai. Nobody needs a key for a SUP. Take one. I marked them on your map.",
                    () => { GM.Flag("sup"); GM.Toast("The paddle boards are marked on your map (M).", 3f); }, null, true));
                mira.Options.Add(new DialogueOption("How do I paddle one of those?", () =>
                    "Stand in the middle, feet apart, knees soft. Paddle three strokes on one side, three on the other, and don't look down. It's slow, five kilometres an hour, so start now. Hug the bank, and keep away from the bridge piers. In this current they'll eat you.",
                    null, null, true));
                mira.Options.Add(new DialogueOption("Where is the rescue ship?", () =>
                    "On the Spree, east of the Insel der Jugend. You can see the orange lights from the roof terrace. Go round the tip of Stralau, past the Speicher, and keep going. Don't even think about the breach at Markgrafendamm.",
                    null, null, true));
                mira.Options.Add(new DialogueOption("Come with us!", () =>
                    "Jule is on the S-Bahn from Erkner, she's twenty minutes away. If she's not here in ten, I'll take the last board myself. Go. Really, go.", null, null, true));
            }

            // ---- loft factory, 1st floor, west side: the old glassblower
            var bernd = At("loft-1-0-5", "Bernd", "Bernd Kowalczyk, 71 · blew glass in this hall for 30 years", new Look
            {
                Height = 1.74f, Belly = 0.5f, Skin = new Color(0.9f, 0.76f, 0.66f), Hair = Hair.Short, HairColor = new Color(0.82f, 0.82f, 0.8f), Beard = true,
                BeardColor = new Color(0.85f, 0.85f, 0.83f), Top = new Color(0.25f, 0.3f, 0.38f), Plaid = new Color(0.55f, 0.15f, 0.12f), Pants = new Color(0.3f, 0.27f, 0.22f), Glasses = true,
            }, "bernd", true);
            if (bernd != null)
            {
                bernd.Greeting = () => "Come in, come in. I worked in this hall when it still made glass. Bottles, jars, thousands a day. Now I live in it. Funny, no? And now the Spree wants it back.";
                bernd.Options.Add(new DialogueOption("You have to get out, the wave is coming.", () =>
                    "I know, I know. My knees don't do stairs fast any more. The stair tower is the rusty one outside, the corten. Go up it to the roof terrace and look east: you'll see where the boats are going.",
                    null, null, true));
                bernd.Options.Add(new DialogueOption("Any idea how to get across the water?", () =>
                    "The young woman upstairs, Mira, second floor, she has those surfboards you stand on. Ask her. And the Speicher people keep boats at the quay. Everything that floats is gold today.",
                    null, null, true));
                bernd.Options.Add(new DialogueOption("Why did the glassworks close?", () =>
                    "The East went, the market went, the furnace went cold. They kept the walls and put in these windows. Good windows. I'll watch the water come from here. I've seen worse.", null, null, true));
            }

            // ---- Palmkernölspeicher, 3rd floor, water side: the architect who converted it
            var ruth = At("speicher-3-1-2", "Ruth", "Ruth Albers, 52 · architect · converted the Speicher into lofts", new Look
            {
                Height = 1.68f, Skin = new Color(0.92f, 0.8f, 0.72f), Hair = Hair.Fringe, HairColor = new Color(0.55f, 0.55f, 0.55f), Woman = true,
                Top = new Color(0.08f, 0.08f, 0.09f), Pants = new Color(0.1f, 0.1f, 0.11f), Glasses = true, Earrings = true,
            }, "ruth", false);
            if (ruth != null)
            {
                ruth.Greeting = () => "This building stored palm kernel oil for a hundred years and never once flooded inside. The walls are almost a metre thick. But the ground floor will go under today, I'm sure of it.";
                ruth.Options.Add(new DialogueOption("Is it safe to stay up here?", () =>
                    "From the river, maybe. From the wave, no. Six floors of brick is not a mountain. The only safe place today is on the water, on something that floats, with an engine or a paddle.",
                    null, null, true));
                ruth.Options.Add(new DialogueOption("Do you have a boat?", () =>
                    "Mine is in Brandenburg, of course. But Mira from the old glass factory leaves her paddle boards at our quay, right below this window. No key, no engine, no problem. Hold on to the paddle if you fall in.",
                    () => { if (!GM.Is("sup")) { GM.Flag("sup"); GM.Toast("The paddle boards are marked on your map (M).", 3f); } }, null, true));
                ruth.Options.Add(new DialogueOption("Which way to the rescue ship?", () =>
                    "Downstream is death today. Go east, along the Stralau shore, past the tip, the ship is east of the Insel der Jugend. The Elsenbrücke is the wrong way, and its piers are like knives in this current.", null, null, true));
            }

            // ---- Palmkernölspeicher, top floor: the student filming the flood
            var kofi = At("speicher-5-1-4", "Kofi", "Kofi Mensah-Weber, 23 · student · filming everything", new Look
            {
                Height = 1.83f, Skin = new Color(0.36f, 0.24f, 0.17f), Hair = Hair.Curly, HairColor = new Color(0.06f, 0.05f, 0.05f),
                Top = new Color(0.9f, 0.88f, 0.82f), Oversized = true, Pants = new Color(0.25f, 0.27f, 0.2f), Baggy = true, ChunkyShoes = true, Shoes = Color.white, Cap = true,
            }, "kofi", false);
            if (kofi != null)
            {
                kofi.Greeting = () => "Bro, look at this! Forty thousand people watching the stream. The whole Rummelsburger Bucht is one lake. Wait, are you in danger? Like, real danger?";
                kofi.Options.Add(new DialogueOption("Put the phone down, we have to go.", () =>
                    "Two more minutes. From up here you can see everything. The rescue ship is over there, east, orange lights. And the breach at Markgrafendamm, look, it's a waterfall. Nobody's crossing that.",
                    null, null, true));
                kofi.Options.Add(new DialogueOption("How would you get to the ship?", () =>
                    "Honestly? Paddle board. There are two downstairs at the quay. My followers say lie flat on it if the waves get big, and use your hands. Engines need keys, paddles don't.",
                    () => { if (!GM.Is("sup")) { GM.Flag("sup"); GM.Toast("The paddle boards are marked on your map (M).", 3f); } }, null, true));
            }
        }

        // ===================================================================================== the secret Spreetunnel
        public static Npc TunnelMan;

        /// <summary>Ewald, 94, who sheltered in the tunnel as a boy in the war and now lives down there.</summary>
        void TunnelPeople()
        {
            var ewald = Npc.Create("Ewald", "Ewald Stankowiak, 94 · lives in the old Spreetunnel", new Look
            {
                Height = 1.66f, Build = 0.85f, Skin = new Color(0.86f, 0.74f, 0.66f), Hair = Hair.Short, HairColor = new Color(0.88f, 0.88f, 0.86f),
                Beard = true, BeardColor = new Color(0.82f, 0.82f, 0.8f), Top = new Color(0.27f, 0.25f, 0.2f), Plaid = new Color(0.35f, 0.3f, 0.22f),
                Under = new Color(0.5f, 0.48f, 0.42f), Pants = new Color(0.22f, 0.2f, 0.18f), Shoes = new Color(0.2f, 0.15f, 0.1f), Cap = true, Cane = true,
            }, World.Spreetunnel.OldManSpot, World.Spreetunnel.OldManYaw, people);
            ewald.Rescuable = false;
            ewald.Voice = "ewald";
            ewald.Body.Sitting = true;
            TunnelMan = ewald;
            ewald.Greeting = () => "Careful, the floor is wet. Well, well. Nobody has found my door in years. Sit, sit. I'm Ewald. Ninety-four. Down here nobody asks for rent.";
            ewald.Options.Add(new DialogueOption("What is this place?", () =>
                "The Spreetunnel, Stralau to Treptow, under the river. Finished in 1899, the first tunnel in Germany dug with a shield. Little blue trams, one track. " +
                "Only the driver who held the wooden staff, the Knüppel, was allowed in. So no two trams met in the dark. They closed it in 1932. Cracks, and nobody wanted to pay.", null, null, true));
            ewald.Options.Add(new DialogueOption("Were you down here in the war?", () =>
                "Nineteen forty-three. I was eleven. When the sirens went, my mother pulled us down the ramp. They had made this end a shelter, with a concrete wall across under the river. " +
                "Benches, a first-aid box, one bulb. A hundred and fifty people breathing. We sang so we wouldn't hear the bombs. My little sister slept on that bench.", null, null, true));
            ewald.Options.Add(new DialogueOption("What happened to the tunnel after?", () =>
                "After the war the water came in. Some say a bomb had cracked it, some say they flooded it on purpose in forty-eight, so it wouldn't collapse. " +
                "In sixty-eight they tore down the Treptow ramp and filled in ours. Only the street names stayed. But the service lift, they forgot. I didn't.", null, null, true));
            ewald.Options.Add(new DialogueOption("Can we get through to Treptow?", () =>
                "No, child. Eighty metres on there is the wall, and behind it is the Spree. This tunnel doesn't save anybody any more. " +
                "Go up and find a boat. Or anything that floats. People are leaving from the jetties at Alt-Stralau.", null, null, true));
            ewald.Options.Add(new DialogueOption("Come up with us, the wave is coming.", () =>
                "Once in my life I hid from the water and the fire down here, and I came out again. This time I'll stay and keep the tunnel company. " +
                "Take a candle if you like. And go, quickly. Don't look back.", null, null, true));
        }

        // ===================================================================================== care home
        public static readonly List<Npc> CareResidents = new List<Npc>();
        public static readonly List<Npc> CareNurses = new List<Npc>();

        static readonly HashSet<string> CareWomen = new HashSet<string> { "Gertrud", "Ilse", "Hildegard", "Ursula", "Margot", "Elfriede", "Waltraud", "Renate", "Brigitte", "Edith" };

        static readonly string[] Waiting =
        {
            "Sit down for a moment, young man. Everybody is in such a hurry today. I have waited ninety-one years, I can wait half an hour more.",
            "My daughter lives in Munich. She called. She cried. I told her: Mama has had a good life, now let me watch my programme.",
            "I was born in Friedrichshain in 1938. I survived the bombs, the Wall and two husbands. A little water? Pfft.",
            "They say the sea is coming. I always wanted to live by the sea.",
            "Is it lunch already? No? Then I'll just sit here. Sitting is what I do best now.",
            "I put on my good dress this morning. I had a feeling.",
            "Don't look so worried. When you are as old as I am, every day is a gift. Today is just the last one in the box.",
            "My Hans died in this room, two years ago. I would like to stay with him. Close the door a little on your way out, ja?",
            "The nurses are good people. They stayed. You should go, you are young. Go on.",
            "I can't walk to any boat. My legs gave up in 2019. My head is still fine, though. I know exactly what's coming.",
        };
        static readonly string[] Watching =
        {
            "Finland, Norway, Denmark. Gone. And now they show Berlin on the map. Turn it up, Anja!",
            "I went to Copenhagen once, on my honeymoon, 1961. Such a beautiful city. Now only the church towers.",
            "Psst! I want to hear what they say. They always say Berlin is next. Berlin was always next for everything.",
            "Sixty years I watched the news in this country. This is the first time I believe every word.",
            "At least we have a good seat. The best seat in the house, ha.",
            "The weatherman looks like he hasn't slept. Poor boy.",
        };
        static readonly string[] Chess =
        {
            "Shh. Rudolf is thinking. He has been thinking since 1987.",
            "Check! ... Ach, no. Not check. My eyes. Never mind.",
            "If the water comes before he moves, I win. That's the rule now.",
            "We play every day at two. Why should today be different?",
        };

        void CareHome(Shops.Shop care)
        {
            CareResidents.Clear(); CareNurses.Clear();
            float D = care.depth;
            Look Senior(string full, int i)
            {
                string first = full.Split(' ')[0];
                bool woman = CareWomen.Contains(first);
                Color[] tops = { new Color(0.55f, 0.6f, 0.75f), new Color(0.7f, 0.45f, 0.5f), new Color(0.45f, 0.5f, 0.38f), new Color(0.8f, 0.78f, 0.7f), new Color(0.35f, 0.38f, 0.5f), new Color(0.65f, 0.55f, 0.42f) };
                Color[] hair = { new Color(0.9f, 0.9f, 0.9f), new Color(0.78f, 0.77f, 0.75f), new Color(0.65f, 0.63f, 0.6f), new Color(0.95f, 0.94f, 0.92f) };
                var look = Old(woman, tops[i % tops.Length], hair[(i * 3) % hair.Length], woman ? 1.55f + (i % 3) * 0.04f : 1.68f + (i % 4) * 0.03f);
                look.Glasses = i % 3 != 2;
                look.Cane = !woman && i % 4 == 1;
                look.Belly = i % 5 == 0 ? 0.5f : 0f;
                if (!woman && i % 3 == 0) { look.Hair = Hair.None; }
                look.Shoes = new Color(0.3f, 0.25f, 0.22f);
                return look;
            }
            Npc Resident(int roomIdx, float x, float z, float yawWorld, string greeting, bool talkative)
            {
                var room = Shops.CareRooms[roomIdx];
                string name = room.name;
                bool woman = CareWomen.Contains(name.Split(' ')[0]);
                int age = 79 + (roomIdx * 7) % 18;
                var n = ShopNpc(care, name, $"{name}, {age} · Haus an der Spree, room {(room.x < 0 ? 1 : 2)}{(Mathf.Abs(roomIdx % 10) + 1):00}", Senior(name, roomIdx), x, z, true, false);
                n.transform.rotation = Quaternion.Euler(0, yawWorld, 0);
                n.Body.Sitting = true;
                n.Voice = (woman ? "senior_f" : "senior_m") + (roomIdx % 3 + 1);
                n.Greeting = () => greeting;
                n.Options.Add(new DialogueOption("There is a boat. Come with us!", () => woman
                    ? "Ach, Kind. Look at me. I need twenty minutes to get to the toilet. You go. And take the cake from the kitchen, it would be a shame."
                    : "With these legs? I would sink the boat. No, no. I stay here with the others. Go, before the nurses make you stay for lunch.", null, null, true));
                CareResidents.Add(n);
                return n;
            }
            float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            Vector2 inward = -care.n, outward = care.n, along = care.u;

            // living room: the left wing's residents (rooms 0-9)
            int r = 0;
            // chess: two tables by the window, two players each
            foreach (var cx in new[] { -3.4f, 3.4f })
            {
                Resident(r, cx, 2.6f - 0.75f, Yaw(inward), Chess[r % Chess.Length], true); r++;
                Resident(r, cx, 2.6f + 0.75f, Yaw(outward), Chess[r % Chess.Length], true); r++;
            }
            // watching TV: three on the long sofa, two on the left sofa, one on the right
            foreach (var x in new[] { -0.75f, 0f, 0.75f }) { Resident(r, x, D - 4.4f + 0.05f, Yaw(inward), Watching[r % Watching.Length], true); r++; }
            foreach (var z in new[] { D - 3.6f, D - 2.8f }) { Resident(r, -3.2f + 0.05f, z, Yaw(along), Watching[r % Watching.Length], true); r++; }
            Resident(r, 3.2f - 0.05f, D - 3.2f, Yaw(-along), Watching[r % Watching.Length], true); r++;
            // in their rooms, in the armchair facing the door: the right wing's residents (rooms 10-19)
            for (int k = 10; k < 20; k++)
            {
                var room = Shops.CareRooms[k];
                Resident(k, room.x, room.z, Yaw(room.front ? inward : outward), Waiting[k % Waiting.Length], false);
            }

            // the two nurses
            var anja = ShopNpc(care, "Anja", "Anja Wolter, 44 · nurse · staying with the residents", new Look
            {
                Height = 1.68f, Skin = new Color(0.9f, 0.76f, 0.66f), Hair = Hair.Ponytail, HairColor = new Color(0.5f, 0.35f, 0.2f), Woman = true,
                Top = new Color(0.55f, 0.78f, 0.85f), ShortSleeves = true, Pants = new Color(0.55f, 0.78f, 0.85f), Shoes = new Color(0.95f, 0.95f, 0.95f), ChunkyShoes = true,
            }, 5f - 1.0f, D - 2.7f, true, false);
            anja.transform.rotation = Quaternion.Euler(0, Yaw(-along), 0);
            anja.Voice = "nurse_anja";
            anja.Greeting = () => "Hello, can I help you? Please keep your voice down, Frau Marquardt is asleep on the sofa. ... We know. We saw it on the TV like everybody.";
            anja.Options.Add(new DialogueOption("Why don't you leave?", () =>
                "Twenty residents. Eleven can't walk, four don't know what year it is. No bus is coming for them, I called everyone. So I stay. Somebody has to hold their hands.", null, null, true));
            anja.Options.Add(new DialogueOption("Is there anything I can do?", () =>
                "You already did: you came in and said hello. Most of them haven't had a visitor in months. Now go, please. Run. And don't look back at the windows.", null, null, true));
            CareNurses.Add(anja);

            var kwame = ShopNpc(care, "Kwame", "Kwame Mensah, 31 · nurse · staying", new Look
            {
                Height = 1.84f, Build = 1.05f, Skin = new Color(0.36f, 0.24f, 0.17f), Hair = Hair.Short, HairColor = new Color(0.08f, 0.06f, 0.05f), Woman = false,
                Top = new Color(0.25f, 0.45f, 0.7f), ShortSleeves = true, Pants = new Color(0.25f, 0.45f, 0.7f), Shoes = new Color(0.95f, 0.95f, 0.95f), ChunkyShoes = true,
            }, care.width / 2 - 4f, D / 2, true, false);
            kwame.transform.rotation = Quaternion.Euler(0, Yaw(-along), 0);
            kwame.Voice = "nurse_kwame";
            kwame.Greeting = () => "Hey. Visiting someone? Frau Kühn is in 201, Herr Ramdohr in 202. The ones in this wing are all in their rooms, ready. Washed, dressed in their best. I did their hair myself.";
            kwame.Options.Add(new DialogueOption("You could still get out.", () =>
                "My mother is in a home like this one, in Kumasi. I hope somebody stays with her when her day comes. So: I stay with them. Simple.", null, null, true));
            kwame.Options.Add(new DialogueOption("What will you do?", () =>
                "Make tea. Put on music, Frau Fink wants Hildegard Knef. Open the windows so they can smell the Spree one last time.", null, null, true));
            CareNurses.Add(kwame);
            Debug.Log($"[cast] Haus an der Spree: {CareResidents.Count} residents, {CareNurses.Count} nurses");
        }

        // ===================================================================================== people
        static Look Old(bool woman, Color top, Color hair, float height = 1.62f) => new Look
        {
            Height = height, Build = woman ? 0.95f : 1f, Skin = new Color(0.92f, 0.78f, 0.7f),
            Hair = woman ? Hair.Bun : Hair.Fringe, HairColor = hair, Top = top, Glasses = true,
            Pants = woman ? new Color(0.35f, 0.3f, 0.35f) : new Color(0.35f, 0.32f, 0.28f), Skirt = woman,
            Shoes = new Color(0.2f, 0.15f, 0.12f)
        };

        Npc Person(string name, string title, Look look, House h, float x, int level, float z, float localYaw)
        {
            Vector3 pos = h != null ? h.World(x, Y(level), z) : L(x, 0, z);
            if (h == null) pos.y = Mathf.Max(world.GroundAt(pos.x, pos.z) + Sidewalks.Lift(new Vector2(pos.x, pos.z)), Site.InSlab(pos) ? Site.GroundY : -99f);
            var n = Npc.Create(name, title, look, pos, Yaw(localYaw), people);
            TotalRescuable++;
            return n;
        }

        static void FollowOptions(Npc n, string waitReply = "Okay. But don't forget us here.", string followReply = "Right behind you.")
        {
            n.Options.Add(new DialogueOption("Wait here for a moment.", () => waitReply, () => n.Wait(), () => n.State == NpcState.Follow));
            n.Options.Add(new DialogueOption("Come on, follow me.", () => followReply, () => n.Follow(), () => n.State == NpcState.Wait));
        }

        void Neighbours()
        {
            var grey = new Color(0.82f, 0.82f, 0.8f);

            // ---- Frau Helga Schulz, 82, 4.OG flat 401, with her dachshund Bruno
            var schulz = Schulz = Person("Frau Schulz", "Helga Schulz, 82 · flat 401", Old(true, new Color(0.62f, 0.5f, 0.72f), grey, 1.58f), h13, 6.3f, 4, 9.9f, -90f);
            schulz.Greeting = () => schulz.State == NpcState.Follow ? "Ja, ja, I am here. Langsam, bitte, my knees are eighty-two years old." :
                "Ach, Kinder! You are still here? Der Strom ist weg, and the radio says... the water, ja? Mein Gott. My Bruno is shaking like a leaf.";
            schulz.Options.Add(new DialogueOption("Do you know where Jonas Krüger keeps his boat key?", () =>
                "Der Jonas? Ja, ja, the Spreeperle, his little white boat. He is in Hamburg, nicht? The key... nein, I don't know. " +
                "But Gordon, der Hausmeister, he has the Ersatzschlüssel, the spare key for every flat. He is down in the Keller with his Pumpen since this morning, unten, ganz hinten. Mit dem Wasser kämpft er. Ha!",
                () => { GM.Flag("plan"); if (!GM.Is("gordon")) { GM.Flag("gordon"); if (!GM.Has("key128")) GM.SetObjective(Story.ObjectiveGordon); } }, null, true));
            schulz.Options.Add(new DialogueOption("Is anybody else still in the house?", () =>
                "Herr Becker, erster Stock, 102. Ein Sturkopf, stubborn like a donkey. He will not listen to you. To me... vielleicht. " +
                "And the Okafors with the two little ones, zweiter Stock, 206. Bitte, take the children first.",
                () => GM.Flag("becker_tip"), null, true));
            schulz.Options.Add(new DialogueOption("Come with us, Frau Schulz. We'll get you on a boat.", () =>
                "Ich? With my knees? ...Ach. Bruno will not go without me, and I will not go without Bruno. Gut. Wir kommen mit. Bruno, komm!",
                () => schulz.Follow(), () => schulz.State == NpcState.Idle && GM.Is("plan")));
            FollowOptions(schulz, "Gut, I sit here with Bruno. But come back, ja?", "Ja, ja, ich komme.");

            // ---- Herr Wolfgang Becker, 75, 1.OG flat 102
            var becker = Person("Herr Becker", "Wolfgang Becker, 75 · flat 102", new Look
            {
                Height = 1.74f, Skin = new Color(0.9f, 0.76f, 0.66f), Hair = Hair.Fringe, HairColor = grey, Beard = true, BeardColor = grey,
                Top = new Color(0.45f, 0.32f, 0.2f), Pants = new Color(0.3f, 0.3f, 0.32f), Glasses = true, Cap = true
            }, h13, 4.2f, 1, 3.4f, -90f);
            becker.Greeting = () => becker.State == NpcState.Follow ? "Ja, ja. I am coming. Don't push." :
                "Was wollen Sie? I stay here. I was born in this Kiez, 1950. In 2013 the water came also, und? Nothing happened.";
            becker.Options.Add(new DialogueOption("Herr Becker, this wave will flood the whole city. Please come with us.", () =>
                "Nein. Nein! I stay. This is my home. Gehen Sie, go and save somebody who wants it.", null, () => becker.State == NpcState.Idle));
            becker.Options.Add(new DialogueOption("Frau Schulz is coming with us. She's asking for you.", () =>
            {
                if (schulz.State == NpcState.Follow || schulz.State == NpcState.Boarded)
                    return "Helga? Helga is going? ...Ach, verdammt noch mal. If Helga goes, I go. Somebody must carry her Kuchen. Moment, mein Mantel.";
                return "Helga sent you? Then why is she not here herself, hm? Bring her, then we talk.";
            }, () => { if (schulz.State == NpcState.Follow || schulz.State == NpcState.Boarded) becker.Follow(); }, () => becker.State == NpcState.Idle && GM.Is("becker_tip")));
            FollowOptions(becker, "Typisch. First you drag me out, then you leave me standing.", "Ja, ja.");

            // ---- the Okafors, 2.OG flat 206
            var chidi = Person("Chidi", "Chidi Okafor · flat 206", new Look
            {
                Height = 1.84f, Build = 1.05f, Skin = new Color(0.3f, 0.2f, 0.14f), Hair = Hair.Short, HairColor = new Color(0.05f, 0.04f, 0.04f), Beard = true,
                BeardColor = new Color(0.05f, 0.04f, 0.04f), Top = new Color(0.2f, 0.42f, 0.32f), Pants = new Color(0.55f, 0.5f, 0.42f)
            }, h13, -3.0f, 2, -4.4f, 90f);
            var lena = Person("Lena", "Lena Okafor · flat 206", new Look
            {
                Height = 1.7f, Build = 0.92f, Skin = new Color(0.95f, 0.82f, 0.73f), Hair = Hair.Long, HairColor = new Color(0.85f, 0.72f, 0.45f),
                Top = new Color(0.85f, 0.85f, 0.88f), Pants = new Color(0.2f, 0.25f, 0.4f)
            }, h13, -4.6f, 2, -4.4f, 90f);
            var emma = Emma = Person("Emma", "Emma Okafor, 7", new Look
            {
                Height = 1.22f, Child = true, Build = 0.9f, Skin = new Color(0.62f, 0.45f, 0.32f), Hair = Hair.Ponytail, HairColor = new Color(0.12f, 0.08f, 0.05f),
                Top = new Color(0.95f, 0.45f, 0.65f), Pants = new Color(0.3f, 0.3f, 0.5f), Shoes = new Color(0.9f, 0.9f, 0.9f)
            }, h13, -6.3f, 2, -5.6f, 90f);
            var noah = Person("Noah", "Noah Okafor, 4", new Look
            {
                Height = 1.02f, Child = true, Build = 0.95f, Skin = new Color(0.6f, 0.43f, 0.3f), Hair = Hair.Curly, HairColor = new Color(0.12f, 0.08f, 0.05f),
                Top = new Color(0.3f, 0.6f, 0.9f), Pants = new Color(0.25f, 0.25f, 0.28f)
            }, h13, -6.9f, 2, -6.3f, 60f);
            var okafors = new List<Npc> { chidi, lena, emma, noah };
            foreach (var m in okafors) m.Group = okafors;
            chidi.Greeting = () => chidi.State == NpcState.Follow ? "We're with you. Kids, hold hands." :
                "Thank God, someone else. We've been trying to get a taxi for an hour, the phones are dead. The kids are scared.";
            chidi.Options.Add(new DialogueOption("Leave everything. Come with us, we're getting a boat.", () =>
                "Okay. Okay. Emma, Noah, shoes on, we're going with them. Lena, the passports... no. Leave them. Let's go.", () => chidi.Follow(), () => chidi.State == NpcState.Idle));
            chidi.Options.Add(new DialogueOption("Do you know Jonas Krüger from the DG?", () =>
                "Jonas? Sure. Emma adores him, he lets her sit in his car down in the garage. Ask her, she knows everything about that man.", null, null, true));
            FollowOptions(chidi, "We'll wait right here. Be quick.", "Come on, kids.");
            lena.Greeting = () => "Is it true? The whole city? ...Okay. Okay. Tell Chidi what to do, he's better at panicking productively.";
            lena.Options.Add(new DialogueOption("Stay together. We'll get you out.", () => "We will. Thank you.", () => lena.Follow(), () => lena.State == NpcState.Idle));
            FollowOptions(lena);
            emma.Greeting = () => "Are we going on a boat? Mister Jonas has a boat! It's called the Spreeperle. Spree-PERLE. Because it's a pearl.";
            emma.Options.Add(new DialogueOption("Do you know where Jonas parks his car?", () =>
                "Yes! Space one-seven-one! 171! Like my birthday, the seventeenth of January! His car is on the TOP of the lift thing. It goes up and DOWN.",
                () => GM.Learn("space")));
            emma.Options.Add(new DialogueOption("Will you hold your brother's hand?", () => "Only if he stops licking his hand first.", null, null, true));
            noah.Greeting = () => "I have a dinosaur.";
            noah.Options.Add(new DialogueOption("Can I see it?", () => "No.", null, null, true));
            noah.Options.Add(new DialogueOption("Does your dinosaur like boats?", () => "He's a SWIMMING dinosaur.", null, null, true));

            // ---- Gordon the caretaker, at the sump pump in the Keller of no. 13
            var gordon = Gordon = Person("Gordon", "Gordon, caretaker of nos. 13–15, 50", new Look
            {
                Height = 1.78f, Build = 1.15f, Belly = 1f, Skin = new Color(0.93f, 0.74f, 0.64f), Hair = Hair.Fringe, HairColor = new Color(0.45f, 0.3f, 0.2f),
                Beard = true, BeardColor = new Color(0.5f, 0.33f, 0.22f), Top = new Color(0.15f, 0.22f, 0.4f), Pants = new Color(0.2f, 0.2f, 0.22f), Shoes = new Color(0.1f, 0.08f, 0.06f)
            }, h13, 0.3f, -1, -11.3f, 0f);
            gordon.Greeting = () => gordon.State == NpcState.Follow ? "Right behind you. Well. Somewhere behind you." :
                GM.Has("key128") ? "You got the key, now go on! I'm not getting any thinner sitting here." :
                "Na? You two still here? Thought everyone legged it ages ago. This pump won't hold the Spree much longer, I'll tell you that.";
            gordon.Options.Add(new DialogueOption("Jonas Krüger wants us to take his boat. Do you have the spare key to his flat?", () =>
                "Krüger? Course I've got it. Got everybody's, haven't I?\n*He fishes a ring the size of a dinner plate out of his jacket.*\n" +
                "Here. Flat 128, top floor of number thirteen. And if you're taking that boat of his... room for a big fella?",
                () => { if (!GM.Has("key128")) { GM.Give("key128", "Spare key flat 128 (Krüger)"); GM.SetObjective(Story.ObjectiveFlat128); } },
                () => !GM.Has("key128")));
            gordon.Options.Add(new DialogueOption("Where does Jonas park his car?", () =>
                "On one of the Doppelparker lifts, upper platform, I know that much. The number? Mate, there's forty-odd spaces down there. " +
                "Little Emma Okafor knows, she knows every car in that garage. Or go and look, but the garage is flooding.",
                null, () => GM.Is("letter") && !GM.Is("space")));
            gordon.Options.Add(new DialogueOption("Is the garage connected to all three houses?", () =>
                "Yep. One big Tiefgarage under the courtyard. Every house has its Schleuse, the fire door, from the Keller down to it. " +
                "Cars come in down the ramp next to thirteen and go out up the ramp next to fifteen. Right now it's filling up like a bathtub.", null, null, true));
            gordon.Options.Add(new DialogueOption("Come with us, Gordon.", () =>
                "Thought you'd never ask. Let me just... *he gives the pump a last kick* ...right. I'm with you.",
                () => gordon.Follow(), () => gordon.State == NpcState.Idle && GM.Has("key128")));
            FollowOptions(gordon, "I'll sit down then. I'm good at that.", "Coming, coming.");

            // ---- Yusuf from no. 14, out for his run on the path along the Spree; Hanna on a bench with her laptop
            var yusuf = Person("Yusuf", "Yusuf, from no. 14 · out for a run", new Look
            {
                Height = 1.78f, Skin = new Color(0.75f, 0.58f, 0.45f), Hair = Hair.Short, HairColor = new Color(0.06f, 0.05f, 0.04f), Beard = true,
                BeardColor = new Color(0.06f, 0.05f, 0.04f), Top = new Color(0.85f, 0.15f, 0.2f), ShortSleeves = true, Pants = new Color(0.1f, 0.1f, 0.12f),
                Shoes = new Color(0.95f, 0.95f, 0.95f), ChunkyShoes = true
            }, null, 8.0f, 0, -27.4f, 90f);
            yusuf.Greeting = () => yusuf.State == NpcState.Follow ? "Still here. Lead the way." :
                "Hey! I was out for my run along the Spree when the sirens started. Further west the path is already under water. What is going on?";
            yusuf.Options.Add(new DialogueOption("A wave is coming. We're getting a boat out. Come with us.", () =>
                "A boat? Then I'm coming. Good thing I'm already warmed up.", () => yusuf.Follow(), () => yusuf.State == NpcState.Idle));
            yusuf.Options.Add(new DialogueOption("Have you seen anyone else around?", () =>
                "Kim and her daughter were out with the dog in front of number fifteen, ten minutes ago. " +
                "And Günter and Ilse, the old couple, they feed the swans down at the water every day. Storm or no storm.", null, null, true));
            yusuf.Options.Add(new DialogueOption("What's that bell?", () =>
                "The Dorfkirche, at the east end, past the cemetery. Pfarrerin Lenz is ringing the storm bell. She married half the old people here, they'd follow her anywhere.", null, null, true));
            FollowOptions(yusuf);

            var hanna = Person("Hanna", "Hanna, student, from no. 15", new Look
            {
                Height = 1.66f, Build = 0.9f, Skin = new Color(0.88f, 0.72f, 0.6f), Hair = Hair.Long, HairColor = new Color(0.15f, 0.1f, 0.07f),
                Top = new Color(0.95f, 0.75f, 0.2f), Pants = new Color(0.2f, 0.2f, 0.25f), Glasses = true
            }, null, 27.0f, 0, -26.45f, 180f);
            hanna.Body.Sitting = true;
            Bench(L(27.0f, 0, -26.25f), Yaw(180f));
            hanna.Greeting = () => hanna.State == NpcState.Follow ? "I'm here. I saved the thesis to the cloud. Priorities." :
                "Sorry, I came out here to finish my thesis in peace, before the battery... wait. Is that a siren? Is it really that bad?";
            hanna.Options.Add(new DialogueOption("Yes. Close the laptop and come with us.", () => "Okay. Okay okay okay. Coming.", () => { hanna.Body.Sitting = false; hanna.Follow(); }, () => hanna.State == NpcState.Idle));
            hanna.Options.Add(new DialogueOption("What's your thesis about?", () => "Flood protection on the Spree. I know. I KNOW.", null, null, true));
            FollowOptions(hanna);

            // ---- Kim and Mila with Luna the golden retriever, outside no. 15
            var kim = Person("Kim", "Kim, from no. 15", new Look
            {
                Height = 1.64f, Build = 0.93f, Skin = new Color(0.9f, 0.76f, 0.62f), Hair = Hair.Short, HairColor = new Color(0.08f, 0.07f, 0.07f),
                Top = new Color(0.2f, 0.45f, 0.55f), Pants = new Color(0.15f, 0.15f, 0.18f)
            }, null, 89.0f, 0, 15.3f, 0f);
            var mila = Mila = Person("Mila", "Mila, 9", new Look
            {
                Height = 1.34f, Child = true, Build = 0.9f, Skin = new Color(0.9f, 0.76f, 0.62f), Hair = Hair.Ponytail, HairColor = new Color(0.08f, 0.07f, 0.07f),
                Top = new Color(0.95f, 0.3f, 0.25f), Pants = new Color(0.25f, 0.35f, 0.6f), Shoes = new Color(0.95f, 0.95f, 0.95f)
            }, null, 90.0f, 0, 15.7f, -30f);
            var kimGroup = new List<Npc> { kim, mila };
            kim.Group = mila.Group = kimGroup;
            kim.Greeting = () => kim.State == NpcState.Follow ? "We're right here. Luna, heel!" : "Luna won't stop barking, she knows something's wrong. Is the land strip really going to break?";
            kim.Options.Add(new DialogueOption("It's gone. We're getting a boat. Come with us.", () => "A boat. Okay. Mila, hold Luna's lead and stay next to me.", () => kim.Follow(), () => kim.State == NpcState.Idle));
            kim.Options.Add(new DialogueOption("Do you know Jonas Krüger?", () => "Jonas from thirteen? Mila's best friend, apparently. They talk about that boat of his for hours.", null, null, true));
            FollowOptions(kim);
            mila.Greeting = () => "Hi! Is Luna allowed on a boat? She's a very good swimmer. Better than me.";
            mila.Options.Add(new DialogueOption("Of course. Do you know how old Jonas' boat is?", () =>
                "The Spreeperle? She was built in 1987! Nineteen eighty-seven! Jonas says she's older than my mum. That's not true, Mum is older.",
                () => GM.Learn("year")));
            mila.Options.Add(new DialogueOption("Is Luna scared?", () => "No. Luna isn't scared of anything except the vacuum cleaner.", null, null, true));

            // ---- Pfarrerin Lenz at the gate of the Dorfkirche, ringing the storm bell for anyone still on the peninsula
            Npc lenz = null;
            if (Facades.HasChurch)
            {
                Vector2 tw = Facades.TowerWest;
                Vector2 gate = Facades.TowerCentre + tw * (Facades.TowerSize / 2 + 2.2f);
                Vector2 lg = Site.ToLocal2(new Vector3(gate.x, 0, gate.y));
                float worldYaw = Mathf.Atan2(tw.x, tw.y) * Mathf.Rad2Deg;
                lenz = Person("Pfarrerin Lenz", "Dorothea Lenz, pastor of the Dorfkirche", new Look
                {
                    Height = 1.68f, Build = 0.95f, Skin = new Color(0.9f, 0.78f, 0.68f), Hair = Hair.Short, HairColor = new Color(0.7f, 0.68f, 0.66f),
                    Top = new Color(0.08f, 0.08f, 0.1f), Pants = new Color(0.1f, 0.1f, 0.12f), Glasses = true
                }, null, lg.x, 0, lg.y, worldYaw - Site.Yaw);
                lenz.Voice = "lenz";
                var pastor = lenz;
                pastor.Greeting = () => pastor.State == NpcState.Follow ? "I'm with you. God will forgive me for leaving the bell." :
                    "Ah, you heard the bell! Good. That's what it is for. Since 1464 this church rings when the water comes.";
                pastor.Options.Add(new DialogueOption("Why are you still here?", () =>
                    "Somebody had to ring. The old people don't have phones that get the warnings, but they all know what the bell means. " +
                    "This church has stood here since 1459. Fishermen, factories, the Wall... it will stand after the water too. I just shouldn't be inside it.", null, null, true));
                pastor.Options.Add(new DialogueOption("About the graves...", () =>
                    "The dead of Stralau won't mind the water, they were fishermen and boatmen. It's the living I worry about.", null, null, true));
                pastor.Options.Add(new DialogueOption("Günter and Ilse at the shore won't leave.", () =>
                    "Günter and Ilse Behrendt? I married them, in 1969, right in there. Stubborn then, stubborn now. Take me to them. Ilse listens to me, and Günter listens to Ilse.",
                    () => GM.Flag("pastor"), () => !GM.Is("pastor") && GM.Is("swans")));
                pastor.Options.Add(new DialogueOption("We have a boat. Come with us.", () =>
                    "A boat. Thank God. Let me ring one more time... there. Lead the way.", () => pastor.Follow(), () => pastor.State == NpcState.Idle));
                FollowOptions(pastor);
            }

            // ---- Opa Günter and Oma Ilse, feeding the swans at the shore
            var gLook = Old(false, new Color(0.3f, 0.35f, 0.3f), grey, 1.72f);
            gLook.Cane = true;
            var guenter = Person("Opa Günter", "Günter, 80", gLook, null, 44.0f, 0, -28.6f, 180f);
            var ilse = Person("Oma Ilse", "Ilse, 79", Old(true, new Color(0.75f, 0.25f, 0.3f), new Color(0.9f, 0.9f, 0.9f), 1.6f), null, 45.2f, 0, -28.6f, 180f);
            var old = new List<Npc> { guenter, ilse };
            guenter.Group = ilse.Group = old;
            guenter.Greeting = () => guenter.State == NpcState.Follow ? "Ja, ja, we come. Ilse, nimm meinen Arm." :
                "Guten Tag! Look, die Schwäne... the swans, they are nervous today. Like us, ja?";
            guenter.Options.Add(new DialogueOption("A huge wave is coming. You have to leave the peninsula.", () =>
                "Ach... we are old. Fifty-five years we live on Stralau. Where shall we go? Nein, nein. We stay with the swans.",
                () => GM.Flag("swans"), () => guenter.State == NpcState.Idle));
            guenter.Options.Add(new DialogueOption("The swans can fly away. You can't. Please, come with us.", () =>
                "...Ilse? Hast du gehört? The swans can fly, we cannot. Na gut. Na gut. Okay, junge Leute. We come with you.",
                () => guenter.Follow(), () => guenter.State == NpcState.Idle && GM.Is("swans")));
            FollowOptions(guenter, "Gut, we wait. We are good at waiting. Fifty-five years of practice.", "Ja, ja.");
            guenter.Options.Add(new DialogueOption("Pfarrerin Lenz is here. She came for you.", () =>
                "Dorothea? Die Pfarrerin, here in this weather? ...She married us, you know. Fifty-seven years ago. If she says go, Ilse will go, and where Ilse goes... Na gut. We come.",
                () => guenter.Follow(), () => guenter.State == NpcState.Idle && lenz != null && lenz.State == NpcState.Follow &&
                    Vector3.Distance(lenz.transform.position, guenter.transform.position) < 12f));
            ilse.Greeting = () => "Günter, wer ist das? Ah! The nice young people from Nummer 13! Do you want some bread for the swans?";
            ilse.Options.Add(new DialogueOption("Frau Ilse, please, come with us to the boat.", () =>
                GM.Is("swans") ? "If Günter says ja, I say ja. Günter? GÜNTER!" : "Ach, ask Günter. He decides. He thinks so, anyway.",
                null, () => ilse.State == NpcState.Idle));
            FollowOptions(ilse);
        }

        // ===================================================================================== animals
        void Animals()
        {
            Animal.World = world;
            var bruno = Animal.Create(Species.Dachshund, Schulz.transform.position + Schulz.transform.right * 0.7f, people, "Bruno");
            bruno.Owner = Schulz; Schulz.Pet = bruno;
            var mila = Mila;
            var luna = Animal.Create(Species.Retriever, mila.transform.position + mila.transform.right * 0.8f, people, "Luna");
            luna.Owner = mila; mila.Pet = luna;

            // water birds and beavers along the shore south of the houses; foxes in the green; gulls overhead
            var rng = new System.Random(7);
            Vector3 Water(float x, float zStart)
            {
                for (float z = zStart; z > zStart - 80f; z -= 1f)
                {
                    var w = L(x, 0, z);
                    if (world.GroundAt(w.x, w.z) < -0.8f) return new Vector3(w.x, 0, w.z);
                }
                return L(x, 0, zStart - 40f);
            }
            Animal.Create(Species.Swan, Water(44f, -30f) + Site.ToWorld(0, 0, -4f), people, "Swan");
            Animal.Create(Species.Swan, Water(48f, -30f) + Site.ToWorld(0, 0, -6f), people, "Swan");
            Animal.Create(Species.Swan, Water(-40f, -24f) + Site.ToWorld(0, 0, -5f), people, "Swan");
            for (int i = 0; i < 9; i++)
                Animal.Create(Species.Duck, Water(-60f + i * 22f, -22f) + Site.ToWorld((float)rng.NextDouble() * 4f, 0, -2f - (float)rng.NextDouble() * 6f), people, "Duck");
            Animal.Create(Species.Beaver, Water(108f, -24f) + Site.ToWorld(0, 0, -2f), people, "Beaver");
            Animal.Create(Species.Beaver, Water(-25f, -24f) + Site.ToWorld(0, 0, -2f), people, "Beaver");
            foreach (var fp in new[] { new Vector2(-55f, 5f), new Vector2(150f, 10f), new Vector2(60f, 55f) })
            {
                var w = L(fp.x, 0, fp.y);
                Animal.Create(Species.Fox, new Vector3(w.x, world.GroundAt(w.x, w.z), w.z), people, "Fox");
            }
            for (int i = 0; i < 7; i++)
            {
                var c = L(-80f + i * 40f, 0, -45f);
                Animal.Create(Species.Gull, c, people, "Gull");
            }
        }

        // ===================================================================================== Marcus & Avgu
        void Protagonists()
        {
            float y = Y(4);
            MarcusFig = Humanoid.Create("Marcus", Humanoid.Marcus, people);
            AvguFig = Humanoid.Create("Avgu", Humanoid.Avgu, people);
            // in the living room of 407, the glass front and the Spree behind them
            MarcusFig.transform.position = h13.World(-7.2f, y, 3.75f);
            AvguFig.transform.position = h13.World(-8.3f, y, 3.55f);
            MarcusFig.transform.rotation = Quaternion.Euler(0, Yaw(140f), 0);
            AvguFig.transform.rotation = Quaternion.Euler(0, Yaw(120f), 0);
            SpawnPos = h13.World(-6.4f, y, 3.0f);
            SpawnYaw = Yaw(130f);
            IntroCamPos = h13.World(-5.0f, y + 1.55f, 1.65f);
            IntroCamLook = h13.World(-7.75f, y + 1.2f, 3.65f);
        }

        /// <summary>The figure the player did not pick becomes the companion with hints and banter.</summary>
        public Npc MakeCompanion(Humanoid fig, bool isMarcus, string playerName)
        {
            var n = fig.gameObject.AddComponent<Npc>();
            n.Name = isMarcus ? "Marcus" : "Avgu";
            n.Title = isMarcus ? "Marcus, 38 · Brazilian · your partner" : "Avgu, 34 · Israeli · your partner";
            n.Body = fig;
            n.Companion = true;
            n.Rescuable = false;
            n.Yaw = fig.transform.eulerAngles.y;
            n.Attach();
            n.Greeting = () => CompanionHint(isMarcus);
            n.Options.Add(new DialogueOption("What do we do now?", () => CompanionHint(isMarcus)));
            n.Options.Add(new DialogueOption("Wait here.", () => isMarcus ? "Tá bom. I'll be right here. Don't do anything stupid without me." : "Fine. Five minutes. Then I come looking for you.",
                () => n.Wait(), () => n.State == NpcState.Follow));
            n.Options.Add(new DialogueOption("Come with me.", () => isMarcus ? "Vamos!" : "Yalla, let's go.", () => n.Follow(), () => n.State != NpcState.Follow));
            n.Options.Add(new DialogueOption("Are you scared?", () => isMarcus
                ? "Scared? Amor, I grew up with the summer storms in Rio. ...Okay. Yes. A little. Mostly about you. Let's just get everyone out."
                : "No time to be scared now. I'll be scared tonight, on dry land, with a glass of wine. You're buying.", null, null, true));
            n.Options.Add(new DialogueOption("Who else is in the house?", () => isMarcus
                ? "Frau Schulz next door with Bruno, the Okafors on the second floor with the kids, and old Becker on the first. He won't come easily. And Gordon is down in the Keller with his pumps."
                : "Frau Schulz and Bruno, by the stairs. The Okafors in 206, with Emma and Noah. Becker in 102, the grumpy one. Gordon is in the Keller, fighting with his pumps.", null, null, true));
            return n;
        }

        string CompanionHint(bool isMarcus)
        {
            var gm = GM;
            if (!gm.Is("plan"))
            {
                gm.Flag("plan");
                gm.SetObjective(Story.ObjectiveSchulz);
                return isMarcus
                    ? "Okay, think. We need a boat. Jonas from the DG has the SPREEPERLE, but he's stuck in Hamburg. Frau Schulz in 401 waters his plants, she knows everything about him. Oh, and your phone was buzzing on the table."
                    : "Listen. We need a boat, and Jonas from the DG has one, the SPREEPERLE. He's in Hamburg. Frau Schulz in 401 waters his plants, she'll know something. And check the phone, it was buzzing.";
            }
            if (!gm.Is("gordon")) return "Frau Schulz first. Flat 401, right by the stairs.";
            if (!gm.Has("key128")) return "Gordon has the spare keys. He's down in our Keller, at the far end of the corridor by the pumps. Take the stairs or the lift down to K.";
            if (!gm.Is("letter")) return "We have Jonas' key. Flat 128, top floor, at the end of the corridor.";
            if (!gm.Is("space") || !gm.Is("year"))
            {
                string a = gm.Is("space") ? "" : "His parking space: it's on a Doppelparker in the garage, but the garage is flooding. Emma Okafor knows everybody's car. ";
                string b = gm.Is("year") ? "" : "The year the boat was built: there was a photo in his flat, or ask little Mila from 15, she's obsessed with that boat.";
                return a + b;
            }
            if (!gm.Has("boatkey")) return "Seven, one, eight, seven. Cage 128, down in the Keller of our house. Take the stairs all the way down.";
            return $"We have the key! The SPREEPERLE is at the jetty east of number 15. {PeopleWithUs(gm.FollowerCount - 1)} Who else can we get on that boat?";
        }

        static string PeopleWithUs(int f) => f <= 0 ? "Nobody else is with us yet." : f == 1 ? "One more person is with us." : $"{f} more people are with us.";

        // ===================================================================================== voice lines
        /// <summary>
        /// Collects every line anyone can say, for Tools/voices.py (-voicelines mode; the game quits afterwards,
        /// because this changes flags, items and states).
        /// </summary>
        public void CollectVoiceLines()
        {
            foreach (var (voice, text) in Story.IntroBroadcast) Audio.Voice.Want(voice, text);
            foreach (var r in Story.Radio) Audio.Voice.Want("radio", r.text);
            foreach (var t in Story.SBahn) Audio.Voice.Want("sbahn", t);
            foreach (var t in World.TvNews.Lines) Audio.Voice.Want("tv_news", t);
            foreach (var t in Passerby.RunnerLinesM) Audio.Voice.Want("runner_m", t);
            foreach (var t in Passerby.RunnerLinesF) Audio.Voice.Want("runner_f", t);
            StreetFamilies.WantVoiceLines();
            KitaCast.WantVoiceLines();
            if (Football.I != null) foreach (var (fn, ft) in Football.I.AfterMatchLines) Audio.Voice.Want(fn.Voice, ft);

            void Everyone()
            {
                foreach (var schulzState in new[] { NpcState.Idle, NpcState.Follow })
                    foreach (var n in Npc.All)
                    {
                        if (n.Companion) continue;
                        var keep = n.State;
                        foreach (var st in new[] { NpcState.Idle, NpcState.Follow, NpcState.Wait })
                        {
                            Schulz.State = schulzState;
                            n.State = st;
                            Audio.Voice.Want(n.Voice, n.Greeting());
                            foreach (var o in n.Options) Audio.Voice.Want(n.Voice, o.Reply?.Invoke());
                        }
                        n.State = keep;
                    }
                Schulz.State = NpcState.Idle;
            }
            Everyone();
            GM.Flag("becker_tip"); GM.Flag("swans");
            Everyone();

            // the partner: fixed answers, then the hints in the order the story unlocks them
            var cm = MakeCompanion(MarcusFig, true, "Avgu");
            var ca = MakeCompanion(AvguFig, false, "Marcus");
            foreach (var c in new[] { cm, ca })
                foreach (var st in new[] { NpcState.Idle, NpcState.Follow })
                {
                    c.State = st;
                    foreach (var o in c.Options) if (o.Text != "What do we do now?") Audio.Voice.Want(c.Voice, o.Reply?.Invoke());
                }
            void Hints() { Audio.Voice.Want("marcus", CompanionHint(true), true); Audio.Voice.Want("avgu", CompanionHint(false), true); }
            Audio.Voice.Want("marcus", CompanionHint(true), true);   // the plan (sets "plan")
            GM.Unflag("plan");
            Audio.Voice.Want("avgu", CompanionHint(false), true);
            Hints();                                   // Frau Schulz first
            GM.Flag("gordon"); Hints();
            GM.Give("key128", "key"); Hints();
            GM.Flag("letter"); Hints();
            GM.Learn("space"); GM.Learn("year"); Hints();
            GM.Give("boatkey", "key"); Hints();
            for (int f = 0; f < 16; f++) { Audio.Voice.Want("marcus", PeopleWithUs(f)); Audio.Voice.Want("avgu", PeopleWithUs(f)); }

            // everyone again, now that keys and clues are known (Gordon's greeting changes)
            Everyone();
        }
    }
}
