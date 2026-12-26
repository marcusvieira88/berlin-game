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
            h13.CustomFlats.Add(House.Key(4, "303"));
            h13.CustomFlats.Add(House.Key(Site.TopFloor, "128"));
            h13.Furnished = true;
            h14.Cafe = true;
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
            Open(h13, 4, "303", swingOpen: true);
            Open(h13, 4, "301");
            Open(h13, 1, "302");
            Open(h13, 2, "306");
            Open(h13, 3, "305", swingOpen: true);
            Open(h13, 0, "302", swingOpen: true);
            var d128 = h13.Doors[House.Key(Site.TopFloor, "128")];
            d128.Jammed = false;
            d128.KeyItem = "key128";
            d128.LockedMessage = "Flat 128, J. Krüger. Locked. Gordon the caretaker has the spare keys.";
            Note(h13, 4, "302", "A note on 302: \"Gone to my sister in Marzahn. Good luck everyone. — Kaya\"");
            Note(h13, 4, "304", "Flat 304. Locked. You hear a radio inside, but nobody answers.");
            Note(h13, 3, "301", "Someone has written on 301 in marker: \"ROOF?? → no helicopters. Go to the water.\"");
            Note(h13, 2, "307", "Flat 307. A child's drawing of a rainbow on the door. Nobody home.");

            StoryProps();
            Neighbours();
            Animals();
            Protagonists();
        }

        // ===================================================================================== flats
        /// <summary>Furniture of the story flats and the café: must run before the houses are built (it goes into their meshes).</summary>
        public void Furnish()
        {
            Flat303();
            Flat128();
            Cafe();
        }

        void Flat303()
        {
            var h = h13; float y = Y(4);
            h.FurnSolid(Mats.PaintWhite, new Vector3(2.4f, y, -8.35f), new Vector3(5.0f, y + 0.9f, -7.7f));        // kitchen run
            h.FurnSolid(Mats.Anthracite, new Vector3(2.38f, y + 0.9f, -8.37f), new Vector3(5.02f, y + 0.94f, -7.68f));
            h.FurnSolid(Mats.Wood, new Vector3(2.9f, y, -5.75f), new Vector3(4.3f, y + 0.75f, -4.85f));            // dining table
            h.FurnSolid(Mats.Fabric(new Color(0.25f, 0.3f, 0.36f)), new Vector3(8.0f, y, -5.2f), new Vector3(8.9f, y + 0.8f, -3.0f));   // sofa
            h.FurnSolid(Mats.Wood, new Vector3(6.6f, y, -4.6f), new Vector3(7.2f, y + 0.42f, -3.6f));
            h.FurnSolid(Mats.Wood, new Vector3(5.6f, y, -5.0f), new Vector3(6.0f, y + 0.5f, -3.4f));
            h.FurnSolid(Mats.Black, new Vector3(5.75f, y + 0.5f, -4.8f), new Vector3(5.85f, y + 1.2f, -3.6f));
            h.FurnSolid(Mats.Fabric(new Color(0.8f, 0.78f, 0.72f)), new Vector3(6.0f, y, -3.4f), new Vector3(8.0f, y + 0.5f, -1.8f));   // bed
            h.FurnSolid(Mats.Colored(new Color(0.1f, 0.55f, 0.25f)), new Vector3(2.0f, y, -3.0f), new Vector3(2.3f, y + 0.6f, -2.4f));  // a Brazil-green box of football boots
            h.FurnDeco(Mats.Leaves(1), new Vector3(9.4f, y, -6.2f), new Vector3(9.9f, y + 1.3f, -5.7f));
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

        void Cafe()
        {
            var h = h14; float y = Y(0);
            h.FurnSolid(Mats.Wood, new Vector3(-4.0f, y, 0.6f), new Vector3(-3.2f, y + 1.05f, 5.6f));         // counter
            h.FurnSolid(Mats.Anthracite, new Vector3(-4.05f, y + 1.05f, 0.55f), new Vector3(-3.15f, y + 1.1f, 5.65f));
            h.FurnDeco(Mats.Metal, new Vector3(-3.9f, y + 1.1f, 1.0f), new Vector3(-3.4f, y + 1.55f, 1.6f));   // espresso machine
            h.FurnDeco(Mats.Glass, new Vector3(-3.9f, y + 1.1f, 3.0f), new Vector3(-3.3f, y + 1.45f, 4.6f));   // cake display
            h.FurnSolid(Mats.Wood, new Vector3(-2.0f, y, 0.4f), new Vector3(-1.6f, y + 2.0f, 5.8f));          // back shelf
            foreach (var t in new[] { new Vector2(-5.5f, 1.5f), new Vector2(-5.5f, 5.0f), new Vector2(-8.2f, 3.0f), new Vector2(-7.5f, 8.5f) })
            {
                h.FurnSolid(Mats.Wood, new Vector3(t.x - 0.45f, y + 0.72f, t.y - 0.45f), new Vector3(t.x + 0.45f, y + 0.76f, t.y + 0.45f));
                h.FurnSolid(Mats.Metal, new Vector3(t.x - 0.05f, y, t.y - 0.05f), new Vector3(t.x + 0.05f, y + 0.72f, t.y + 0.05f));
                foreach (var c in new[] { new Vector2(0, 0.8f), new Vector2(0, -0.8f) })
                    h.FurnSolid(Mats.Colored(new Color(0.2f, 0.35f, 0.3f)), new Vector3(t.x + c.x - 0.2f, y, t.y + c.y - 0.2f), new Vector3(t.x + c.x + 0.2f, y + 0.45f, t.y + c.y + 0.2f));
            }
            h.FurnDeco(Mats.PaintWhite, new Vector3(-5.65f, y + 0.76f, 4.65f), new Vector3(-5.35f, y + 0.78f, 4.95f));   // Gordon's plate
            h.FurnDeco(Mats.Colored(new Color(0.45f, 0.25f, 0.15f)), new Vector3(-5.6f, y + 0.78f, 4.7f), new Vector3(-5.42f, y + 0.85f, 4.88f));   // cake
            h.FurnDeco(Mats.Black, new Vector3(-8.4f, y + 0.76f, 2.75f), new Vector3(-8.0f, y + 0.78f, 3.05f));          // Sofia's laptop
            var l = new GameObject("Café light").AddComponent<Light>();
            l.transform.SetParent(h.Root, false);
            l.transform.localPosition = new Vector3(-6f, y + 2.4f, 4f);
            l.type = LightType.Point; l.range = 10; l.intensity = 0.7f; l.color = new Color(1f, 0.8f, 0.55f);
            foreach (var c in new[] { new Vector3(-5.5f, y + 0.8f, 1.5f), new Vector3(-8.2f, y + 0.8f, 3.4f), new Vector3(-7.5f, y + 0.8f, 8.5f) })
                h.FurnDeco(Mats.LampOn, c, c + new Vector3(0.05f, 0.08f, 0.05f));   // candles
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
            Prop(h13, "Phone", new Vector3(3.2f, y4 + 0.75f, -5.4f), new Vector3(3.4f, y4 + 0.78f, -5.1f), Mats.Black, "Check the phone (1 voicemail)", () =>
            {
                GM.ShowNote(Story.Voicemail);
                if (!GM.Is("voicemail"))
                {
                    GM.Flag("voicemail");
                    GM.Flag("plan");
                    if (!GM.Is("gordon")) { GM.Flag("gordon"); GM.SetObjective(Story.ObjectiveGordon); }
                }
            });
            Prop(h13, "Radio", new Vector3(3.8f, y4 + 0.75f, -5.6f), new Vector3(4.2f, y4 + 0.95f, -5.4f), Mats.Colored(new Color(0.5f, 0.3f, 0.15f)), "Listen to the radio", () =>
            {
                string last = "RADIO: static...";
                foreach (var r in Story.Radio) if (GM.Elapsed >= r.time) last = r.text;
                GM.Say(last, 9f);
                if (!Audio.Voice.RadioBusy) Audio.Voice.Radio(last);
            });
            Prop(h13, "Fridge", new Vector3(5.1f, y4, -8.35f), new Vector3(5.8f, y4 + 1.9f, -7.7f), Mats.PaintWhite, "Read the note on the fridge", () => GM.ShowNote(Story.FridgeNote));
            Prop(h13, "Couple photo", new Vector3(5.7f, y4 + 1.25f, -4.6f), new Vector3(5.74f, y4 + 1.55f, -4.0f), Mats.Colored(new Color(0.85f, 0.7f, 0.4f)), "Look at the photos", () =>
            {
                GM.ShowNote(Story.CouplePhoto);
                GM.Give("photos", "Your photos");
            });
            var l = new GameObject("Window light 303").AddComponent<Light>();
            l.transform.SetParent(h13.Root, false);
            l.transform.localPosition = new Vector3(5.5f, y4 + 2.3f, -5f);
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
            if (h == null) pos.y = Mathf.Max(world.GroundAt(pos.x, pos.z), Site.InSlab(pos) ? Site.GroundY : -99f);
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

            // ---- Frau Helga Schulz, 82, 4.OG flat 301, with her dachshund Bruno
            var schulz = Schulz = Person("Frau Schulz", "Helga Schulz, 82 · flat 301", Old(true, new Color(0.62f, 0.5f, 0.72f), grey, 1.58f), h13, 6.3f, 4, 9.9f, -90f);
            schulz.Greeting = () => schulz.State == NpcState.Follow ? "Ja, ja, I am here. Langsam, bitte, my knees are eighty-two years old." :
                "Ach, Kinder! You are still here? Der Strom ist weg, and the radio says... the water, ja? Mein Gott. My Bruno is shaking like a leaf.";
            schulz.Options.Add(new DialogueOption("Do you know where Jonas Krüger keeps his boat key?", () =>
                "Der Jonas? Ja, ja, the Spreeperle, his little white boat. He is in Hamburg, nicht? The key... nein, I don't know. " +
                "But Gordon, der Hausmeister, he has the Ersatzschlüssel, the spare key for every flat. He sits in the Café Spreeblick, Nummer 14, always eating Kuchen. Ha!",
                () => { GM.Flag("plan"); if (!GM.Is("gordon")) { GM.Flag("gordon"); if (!GM.Has("key128")) GM.SetObjective(Story.ObjectiveGordon); } }, null, true));
            schulz.Options.Add(new DialogueOption("Is anybody else still in the house?", () =>
                "Herr Becker, erster Stock, 302. Ein Sturkopf, stubborn like a donkey. He will not listen to you. To me... vielleicht. " +
                "And the Okafors with the two little ones, zweiter Stock, 306. Bitte, take the children first.",
                () => GM.Flag("becker_tip"), null, true));
            schulz.Options.Add(new DialogueOption("Come with us, Frau Schulz. We'll get you on a boat.", () =>
                "Ich? With my knees? ...Ach. Bruno will not go without me, and I will not go without Bruno. Gut. Wir kommen mit. Bruno, komm!",
                () => schulz.Follow(), () => schulz.State == NpcState.Idle && GM.Is("plan")));
            FollowOptions(schulz, "Gut, I sit here with Bruno. But come back, ja?", "Ja, ja, ich komme.");

            // ---- Herr Wolfgang Becker, 75, 1.OG flat 302
            var becker = Person("Herr Becker", "Wolfgang Becker, 75 · flat 302", new Look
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

            // ---- the Okafors, 2.OG flat 306
            var chidi = Person("Chidi", "Chidi Okafor · flat 306", new Look
            {
                Height = 1.84f, Build = 1.05f, Skin = new Color(0.3f, 0.2f, 0.14f), Hair = Hair.Short, HairColor = new Color(0.05f, 0.04f, 0.04f), Beard = true,
                BeardColor = new Color(0.05f, 0.04f, 0.04f), Top = new Color(0.2f, 0.42f, 0.32f), Pants = new Color(0.55f, 0.5f, 0.42f)
            }, h13, -3.0f, 2, -4.4f, 90f);
            var lena = Person("Lena", "Lena Okafor · flat 306", new Look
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

            // ---- Café Spreeblick (Alt-Stralau 14, EG): Gordon the caretaker, Yusuf the barista, Sofia the student
            var gordon = Gordon = Person("Gordon", "Gordon, caretaker of nos. 13–15, 50", new Look
            {
                Height = 1.78f, Build = 1.15f, Belly = 1f, Skin = new Color(0.93f, 0.74f, 0.64f), Hair = Hair.Fringe, HairColor = new Color(0.45f, 0.3f, 0.2f),
                Beard = true, BeardColor = new Color(0.5f, 0.33f, 0.22f), Top = new Color(0.15f, 0.22f, 0.4f), Pants = new Color(0.2f, 0.2f, 0.22f), Shoes = new Color(0.1f, 0.08f, 0.06f)
            }, h14, -5.5f, 0, 5.85f, 180f);
            gordon.Body.Sitting = true;
            gordon.Greeting = () => gordon.State == NpcState.Follow ? "Right behind you. Well. Somewhere behind you." :
                GM.Has("key128") ? "You got the key, now go on! I'm not getting any thinner sitting here." :
                "Na? You two still here? Thought everyone legged it ages ago. Sit down, have some cake, the end of the world goes better with cake.";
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
                "Thought you'd never ask. Let me finish this... *the last piece of cake disappears* ...right. I'm with you.",
                () => { gordon.Body.Sitting = false; gordon.Follow(); }, () => gordon.State == NpcState.Idle && GM.Has("key128")));
            FollowOptions(gordon, "I'll sit down then. I'm good at that.", "Coming, coming.");

            var yusuf = Person("Yusuf", "Yusuf, barista", new Look
            {
                Height = 1.78f, Skin = new Color(0.75f, 0.58f, 0.45f), Hair = Hair.Short, HairColor = new Color(0.06f, 0.05f, 0.04f), Beard = true,
                BeardColor = new Color(0.06f, 0.05f, 0.04f), Top = new Color(0.92f, 0.92f, 0.9f), Apron = true, Pants = new Color(0.15f, 0.15f, 0.17f)
            }, h14, -2.6f, 0, 3.0f, -90f);
            yusuf.Greeting = () => yusuf.State == NpcState.Follow ? "Still here. Lead the way." : "Coffee's on the house today. The machine's dead, though, so: no coffee. What's going on out there?";
            yusuf.Options.Add(new DialogueOption("A wave is coming. We're getting a boat out. Come with us.", () =>
                "A boat? Then I'm coming. Let me just lock the... no. Forget the till. Let's go.", () => yusuf.Follow(), () => yusuf.State == NpcState.Idle));
            yusuf.Options.Add(new DialogueOption("Have you seen anyone else around?", () =>
                "Kim and her daughter were out with the dog in front of number fifteen, ten minutes ago. " +
                "And Günter and Ilse, the old couple, they feed the swans down at the water every day. Storm or no storm.", null, null, true));
            FollowOptions(yusuf);

            var sofia = Person("Sofia", "Sofia, student", new Look
            {
                Height = 1.66f, Build = 0.9f, Skin = new Color(0.88f, 0.72f, 0.6f), Hair = Hair.Long, HairColor = new Color(0.15f, 0.1f, 0.07f),
                Top = new Color(0.95f, 0.75f, 0.2f), Pants = new Color(0.2f, 0.2f, 0.25f), Glasses = true
            }, h14, -8.2f, 0, 3.85f, 180f);
            sofia.Body.Sitting = true;
            sofia.Greeting = () => sofia.State == NpcState.Follow ? "I'm here. I saved the thesis to the cloud. Priorities." :
                "Sorry, I'm trying to finish my thesis before the battery... wait. Is that the radio? Is it really that bad?";
            sofia.Options.Add(new DialogueOption("Yes. Close the laptop and come with us.", () => "Okay. Okay okay okay. Coming.", () => { sofia.Body.Sitting = false; sofia.Follow(); }, () => sofia.State == NpcState.Idle));
            sofia.Options.Add(new DialogueOption("What's your thesis about?", () => "Flood protection on the Spree. I know. I KNOW.", null, null, true));
            FollowOptions(sofia);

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
            kim.Greeting = () => kim.State == NpcState.Follow ? "We're right here. Luna, heel!" : "Luna won't stop barking, she knows something's wrong. Is the bridge really gone?";
            kim.Options.Add(new DialogueOption("It's gone. We're getting a boat. Come with us.", () => "A boat. Okay. Mila, hold Luna's lead and stay next to me.", () => kim.Follow(), () => kim.State == NpcState.Idle));
            kim.Options.Add(new DialogueOption("Do you know Jonas Krüger?", () => "Jonas from thirteen? Mila's best friend, apparently. They talk about that boat of his for hours.", null, null, true));
            FollowOptions(kim);
            mila.Greeting = () => "Hi! Is Luna allowed on a boat? She's a very good swimmer. Better than me.";
            mila.Options.Add(new DialogueOption("Of course. Do you know how old Jonas' boat is?", () =>
                "The Spreeperle? She was built in 1987! Nineteen eighty-seven! Jonas says she's older than my mum. That's not true, Mum is older.",
                () => GM.Learn("year")));
            mila.Options.Add(new DialogueOption("Is Luna scared?", () => "No. Luna isn't scared of anything except the vacuum cleaner.", null, null, true));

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
            MarcusFig.transform.position = h13.World(4.4f, y, -3.5f);
            AvguFig.transform.position = h13.World(5.5f, y, -3.4f);
            MarcusFig.transform.rotation = Quaternion.Euler(0, Yaw(195f), 0);
            AvguFig.transform.rotation = Quaternion.Euler(0, Yaw(165f), 0);
            SpawnPos = h13.World(4.9f, y, -4.3f);
            SpawnYaw = Yaw(180f);
            IntroCamPos = h13.World(4.95f, y + 1.55f, -6.6f);
            IntroCamLook = h13.World(4.95f, y + 1.15f, -3.4f);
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
                ? "Frau Schulz next door with Bruno, the Okafors on the second floor with the kids, and old Becker on the first. He won't come easily. And Gordon is always in the café."
                : "Frau Schulz and Bruno next door. The Okafors in 306, with Emma and Noah. Becker in 302, the grumpy one. Gordon is probably in the café, as always.", null, null, true));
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
                    ? "Okay, think. We need a boat. Jonas from the DG has the SPREEPERLE, but he's stuck in Hamburg. Frau Schulz in 301 waters his plants, she knows everything about him. Oh, and your phone was buzzing on the table."
                    : "Listen. We need a boat, and Jonas from the DG has one, the SPREEPERLE. He's in Hamburg. Frau Schulz in 301 waters his plants, she'll know something. And check the phone, it was buzzing.";
            }
            if (!gm.Is("gordon")) return "Frau Schulz first. Flat 301, right by the stairs.";
            if (!gm.Has("key128")) return "Gordon has the spare keys. Café Spreeblick, ground floor of number 14. Out the front door, then west along the courtyard, past the terrace.";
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
