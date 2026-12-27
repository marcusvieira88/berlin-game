using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// The people at the five secret parties (World/SecretParties.cs): eleven guests and one keeper each. The guests
    /// stay; they came to spend the last day dancing. The keeper knows a secret way off the island and, if you ask,
    /// tells you where their boat is (a flag, "party_&lt;key&gt;") and what is still missing. Then a small puzzle chain:
    /// another guest, a note, a keypad or an item, different at every party (see <see cref="Puzzles"/>). The boat only
    /// works at the end of it (the flag "escape_&lt;key&gt;"). Nothing here goes on the map. All characters are fictional.
    /// </summary>
    public static class PartyCast
    {
        public static readonly Dictionary<string, List<Npc>> Guests = new Dictionary<string, List<Npc>>();   // keeper included
        public static readonly Dictionary<string, Npc> Keepers = new Dictionary<string, Npc>();
        public static readonly List<Boat> Vehicles = new List<Boat>();
        /// <summary>One view of a clue per party, for the capture.</summary>
        public static readonly List<(string name, Vector3 pos, Vector3 look)> ClueShots = new List<(string, Vector3, Vector3)>();
        public static Boat BoatOf(string key) => Vehicles.Find(b => b.KeyFlag == "escape_" + key);

        static GameManager GM => GameManager.I;

        public static int GuestCount(string key) => Guests.TryGetValue(key, out var l) ? l.Count : 0;

        /// <summary>The map shows shops, the SPREEPERLE, the paddle boards and the rescue ship: none of the parties.</summary>
        public static bool HiddenFromMap()
        {
            foreach (var b in Vehicles) if (Boat.Sups.Contains(b) || (GM != null && (GM.BoatPoint - b.transform.position).sqrMagnitude < 1f)) return false;
            foreach (var s in Shops.All) if (SecretParties.IsPartyBuilding(s.building)) return false;
            return true;
        }

        public static void Build(WorldBuilder world, Transform people)
        {
            Guests.Clear(); Keepers.Clear(); Vehicles.Clear(); ClueShots.Clear();
            Physics.SyncTransforms();
            foreach (var v in SecretParties.Venues)
                try { Party(v, world, people); }
                catch (System.Exception e) { Debug.LogError($"[parties] the {v.Key} guests failed: {e}"); }
        }

        static void Party(SecretParties.Venue v, WorldBuilder world, Transform people)
        {
            {
                var list = new List<Npc>();
                Guests[v.Key] = list;
                var (guests, keeper) = Script(v.Key);
                float bpm = v.Key switch { "techno" => 132f, "jazz" => 96f, "disco" => 118f, "samba" => 100f, _ => 100f };
                for (int i = 0; i < guests.Length && i < v.Spots.Count; i++)
                {
                    var g = guests[i];
                    int idx = i;
                    var (pos, yaw, sit) = v.Spots[i];
                    var n = Npc.Create(g.name, g.title, Outfit(v.Key, i, g.woman, g.old), pos, yaw, people);
                    n.Rescuable = false;
                    n.Voice = Voice(i, g.woman, g.old);
                    n.Greeting = () => g.greeting;
                    n.Options.Add(new DialogueOption(g.q, () => g.a, null, null, true));
                    if (g.q2 != null) n.Options.Add(new DialogueOption(g.q2, () => g.a2, null, null, true));
                    n.Options.Add(new DialogueOption("Come with me, there's still time.", () => Stay(v.Key, idx), null, null, true));
                    if (sit)
                    {
                        // the ones sitting it out have a drink: Sekt at the gala and the disco, wine in the jazz cellar, beer elsewhere
                        n.Body.Sitting = true;
                        if (v.Key == "gala" || v.Key == "disco") n.Body.Hold(Humanoid.Prop.WineGlass, new Color(0.98f, 0.9f, 0.55f), 8f + i);
                        else if (v.Key == "jazz") n.Body.Hold(Humanoid.Prop.WineGlass, new Color(0.45f, 0.05f, 0.1f), 8f + i);
                        else n.Body.Hold(Humanoid.Prop.Bottle, i % 2 == 0 ? new Color(0.12f, 0.45f, 0.18f) : new Color(0.55f, 0.35f, 0.12f), 7f + i);
                    }
                    else n.gameObject.AddComponent<Dancer>().Init(bpm, v.Key, i);
                    list.Add(n);
                }
                var kn = Npc.Create(keeper.name, keeper.title, Outfit(v.Key, 99, keeper.woman, keeper.old), v.KeeperPos, v.KeeperYaw, people);
                kn.Rescuable = false;
                kn.Voice = keeper.voice;
                kn.Greeting = () => keeper.greeting;
                string flag = "party_" + v.Key, key = v.Key;
                kn.Options.Add(new DialogueOption("Is there any way off this island?", () => keeper.reveal, () =>
                {
                    GM.Flag(flag);
                    GM.Toast(keeper.toast, 6f);
                }, null, true));
                kn.Options.Add(new DialogueOption(keeper.q2, () => keeper.a2, null, () => GM.Is(flag), true));
                kn.Options.Add(new DialogueOption(keeper.q3, () => keeper.a3, null, null, true));
                if (v.KeeperSits) kn.Body.Sitting = true;
                else kn.gameObject.AddComponent<Dancer>().Init(bpm, v.Key, 7, 0.5f);
                list.Add(kn);
                Keepers[v.Key] = kn;

                var boat = Vehicle(v, world, people.parent != null ? people.parent : people);
                if (boat != null) Vehicles.Add(boat);
                try { Puzzles(v, list, boat); }
                catch (System.Exception e) { Debug.LogError($"[parties] the {v.Key} puzzle failed: {e}"); }
            }
        }

        static string Stay(string key, int i)
        {
            string[] lines =
            {
                "No. I'm exactly where I want to be. Go, and don't look back.",
                "That's sweet. But I've already said all my goodbyes. This is the good part.",
                "Thanks. Really. But I'm staying with these people. You go and live a long time for me.",
                "If I leave now I'll miss the last song. I've waited my whole life for the last song.",
            };
            return lines[(i + key.Length) % lines.Length];
        }

        static string Voice(int i, bool woman, bool old) =>
            old ? (woman ? "senior_f" + (i % 3 + 1) : "senior_m" + (i % 3 + 1)) : (woman ? "party_f" : "party_m") + (i % 3 + 1);

        // ================================================================== outfits
        static readonly Color[] Skins =
        {
            new Color(0.95f, 0.8f, 0.7f), new Color(0.86f, 0.68f, 0.55f), new Color(0.7f, 0.5f, 0.36f), new Color(0.47f, 0.32f, 0.22f),
            new Color(0.32f, 0.21f, 0.15f), new Color(0.9f, 0.74f, 0.6f), new Color(0.78f, 0.6f, 0.46f),
        };
        static readonly Color[] HairCols = { new Color(0.06f, 0.05f, 0.05f), new Color(0.25f, 0.17f, 0.1f), new Color(0.75f, 0.6f, 0.35f), new Color(0.5f, 0.25f, 0.1f), new Color(0.15f, 0.1f, 0.07f) };

        static Look Outfit(string key, int i, bool woman, bool old)
        {
            var l = new Look
            {
                Woman = woman,
                Height = (woman ? 1.62f : 1.74f) + ((i * 37) % 11) * 0.012f,
                Skin = Skins[(i * 3 + key.Length) % Skins.Length],
                HairColor = old ? new Color(0.82f, 0.82f, 0.8f) : HairCols[(i * 2 + key.Length) % HairCols.Length],
                Hair = woman ? (i % 3 == 0 ? Hair.Long : i % 3 == 1 ? Hair.Bun : Hair.Ponytail) : (i % 4 == 0 ? Hair.None : i % 4 == 1 ? Hair.Curly : Hair.Short),
                Belly = old && i % 2 == 0 ? 0.4f : 0f,
                Skirt = false,
            };
            switch (key)
            {
                case "techno":
                    {
                        Color[] tops = { new Color(0.05f, 0.05f, 0.06f), new Color(0.12f, 0.12f, 0.13f), new Color(0.05f, 0.05f, 0.06f), new Color(0.3f, 0.3f, 0.32f) };
                        l.Top = tops[i % tops.Length]; l.Pants = new Color(0.04f, 0.04f, 0.05f); l.Shoes = new Color(0.05f, 0.05f, 0.05f);
                        l.ShortSleeves = i % 2 == 0; l.Baggy = i % 3 == 0; l.ChunkyShoes = true; l.Oversized = i % 4 == 1;
                        if (i % 3 == 1) l.Chain = new Color(0.8f, 0.8f, 0.82f);
                        l.SunglassesOnHead = i % 5 == 2; l.Earrings = i % 2 == 1;
                        if (i % 4 == 3) l.HairColor = new Color(0.92f, 0.88f, 0.75f);
                        if (i % 6 == 4) l.HairColor = new Color(1f, 0.35f, 0.65f);
                        if (!woman && i % 3 == 2) l.Hair = Hair.Fringe;
                        if (i == 99) { l.Hair = Hair.Fringe; l.HairColor = new Color(0.95f, 0.95f, 0.95f); l.Top = new Color(0.02f, 0.02f, 0.02f); l.Chain = new Color(0.85f, 0.1f, 0.1f); l.FrontText = "NULL"; l.PrintColor = new Color(1f, 0.1f, 0.1f); }
                        break;
                    }
                case "jazz":
                    {
                        Color[] tops = { new Color(0.35f, 0.25f, 0.18f), new Color(0.42f, 0.1f, 0.12f), new Color(0.2f, 0.22f, 0.28f), new Color(0.12f, 0.12f, 0.13f), new Color(0.48f, 0.4f, 0.28f) };
                        l.Top = tops[i % tops.Length]; l.Pants = woman ? tops[(i + 2) % tops.Length] * 0.7f : new Color(0.18f, 0.16f, 0.14f);
                        l.Skirt = woman && i % 2 == 0; l.Glasses = i % 3 == 0; l.Cap = !woman && i % 4 == 2;
                        if (i % 5 == 3) { l.Plaid = new Color(0.3f, 0.2f, 0.12f); l.Under = new Color(0.9f, 0.86f, 0.78f); }
                        l.Shoes = new Color(0.2f, 0.12f, 0.08f);
                        if (i == 99) { l.Cap = true; l.Top = new Color(0.15f, 0.15f, 0.2f); l.Beard = true; l.BeardColor = new Color(0.85f, 0.85f, 0.83f); l.Glasses = false; }
                        break;
                    }
                case "disco":
                    {
                        Color[] tops = { new Color(0.95f, 0.78f, 0.3f), new Color(0.9f, 0.15f, 0.6f), new Color(0.1f, 0.75f, 0.8f), new Color(0.86f, 0.87f, 0.92f), new Color(1f, 0.45f, 0.1f), new Color(0.55f, 0.2f, 0.85f) };
                        l.Top = tops[i % tops.Length]; l.Pants = i % 2 == 0 ? new Color(0.96f, 0.95f, 0.92f) : tops[(i + 3) % tops.Length];
                        l.Skirt = woman && i % 3 == 1; l.Baggy = !l.Skirt; l.ChunkyShoes = true; l.Shoes = i % 2 == 0 ? new Color(0.95f, 0.8f, 0.35f) : Color.white;
                        l.Hair = i % 2 == 0 ? Hair.Afro : Hair.BigCurls; l.Chain = new Color(0.95f, 0.78f, 0.3f); l.ShortSleeves = i % 3 == 2;
                        if (i == 99) { l.Top = Color.white; l.Pants = Color.white; l.Hair = Hair.Short; l.HairColor = new Color(0.8f, 0.8f, 0.78f); l.Glasses = true; l.Beard = true; l.BeardColor = new Color(0.7f, 0.68f, 0.65f); }
                        break;
                    }
                case "samba":
                    {
                        Color[] tops = { new Color(1f, 0.85f, 0.05f), new Color(0.05f, 0.6f, 0.25f), new Color(0.1f, 0.35f, 0.85f), new Color(1f, 0.4f, 0.65f), new Color(1f, 0.55f, 0.1f), new Color(0.95f, 0.95f, 0.92f) };
                        l.Top = tops[i % tops.Length]; l.ShortSleeves = true; l.Pants = woman ? tops[(i + 1) % tops.Length] : new Color(0.95f, 0.95f, 0.92f);
                        l.Skirt = woman && i % 2 == 1; l.Earrings = woman; l.Chain = i % 3 == 0 ? new Color(0.95f, 0.8f, 0.3f) : (Color?)null;
                        l.Hair = woman ? (i % 2 == 0 ? Hair.BigCurls : Hair.Long) : (i % 2 == 0 ? Hair.Curly : Hair.Afro);
                        if (i % 4 == 1) { l.Oversized = true; l.Top = Color.white; l.FrontText = "BLOCO"; l.PrintColor = new Color(0.05f, 0.6f, 0.25f); }
                        l.Shoes = new Color(0.95f, 0.95f, 0.92f);
                        if (i == 99) { l.Top = new Color(0.05f, 0.6f, 0.25f); l.Pants = Color.white; l.Hair = Hair.Ponytail; l.HairColor = new Color(0.08f, 0.06f, 0.05f); l.Chain = new Color(0.9f, 0.9f, 0.9f); }
                        break;
                    }
                default:     // gala
                    {
                        if (woman)
                        {
                            Color[] dress = { new Color(0.95f, 0.78f, 0.35f), new Color(0.05f, 0.05f, 0.06f), new Color(0.85f, 0.86f, 0.9f), new Color(0.92f, 0.85f, 0.7f), new Color(0.45f, 0.05f, 0.1f) };
                            l.Top = l.Pants = dress[i % dress.Length]; l.Skirt = true; l.Hair = i % 2 == 0 ? Hair.Bun : Hair.Fringe;
                            l.Chain = new Color(0.96f, 0.95f, 0.9f); l.Earrings = true; l.Shoes = new Color(0.1f, 0.08f, 0.06f);
                        }
                        else
                        {
                            l.Top = new Color(0.05f, 0.05f, 0.06f); l.Pants = new Color(0.05f, 0.05f, 0.06f); l.Shoes = new Color(0.03f, 0.03f, 0.03f);
                            l.Hair = Hair.Short; l.Collar = Color.white;
                        }
                        if (i == 99) { l.Top = new Color(0.97f, 0.97f, 0.95f); l.Pants = new Color(0.05f, 0.05f, 0.06f); l.Collar = new Color(0.05f, 0.05f, 0.06f); l.HairColor = new Color(0.55f, 0.55f, 0.53f); l.Beard = true; l.BeardColor = new Color(0.55f, 0.55f, 0.53f); }
                        break;
                    }
            }
            return l;
        }

        // ================================================================== the people
        struct G
        {
            public string name, title, greeting, q, a, q2, a2; public bool woman, old;
            public G(string name, string title, bool woman, bool old, string greeting, string q, string a, string q2 = null, string a2 = null)
            { this.name = name; this.title = title; this.woman = woman; this.old = old; this.greeting = greeting; this.q = q; this.a = a; this.q2 = q2; this.a2 = a2; }
        }
        struct K
        {
            public string name, title, voice, greeting, reveal, toast, q2, a2, q3, a3; public bool woman, old;
        }

        static (G[], K) Script(string key)
        {
            switch (key)
            {
                case "techno":
                    return (new[]
                    {
                        new G("Sven", "Sven, 41 · awake since Thursday", false, false,
                            "Since Thursday. I was going to sleep today anyway. Now I don't have to.",
                            "Aren't you scared?", "Of the water? No. Of the music stopping? Very."),
                        new G("Lotte", "Lotte, 27 · came for one song", true, false,
                            "I came down for one song. That was four hours ago. Best four hours of my life. Also the last, so it works out.",
                            "Who's playing?", "Nadja. She plays like the world is ending. Which, to be fair, it is. If anybody knows a way out of here, it's her. She knows every hole in this city."),
                        new G("Mehmet", "Mehmet, 35 · door, nobody gets in without a reason", false, false,
                            "You found the stairs, so you're in. Today's door policy: you're alive. Welcome.",
                            "Why a cellar?", "Because nobody looks down. Everybody's on the roofs waiting for helicopters."),
                        new G("Kira", "Kira, 23 · glitter on everything", true, false,
                            "Want some glitter? It's biodegradable. Ha. Doesn't matter now, does it.",
                            "How did you find this place?", "Followed the bass. You can feel it in the pavement up there, if you stand still."),
                        new G("Bodo", "Bodo, 58 · retired tax inspector, first time in a club", false, true,
                            "Forty years I checked other people's receipts. This morning I thought: Bodo, dance. So I dance. Badly. But I dance.",
                            "Do you like it?", "My knees hate it. The rest of me wonders why I waited so long."),
                        new G("Yuki", "Yuki, 30 · sound engineer, guarding the subwoofers", true, false,
                            "Don't touch the cables. If the water gets in before the last track, I want it to be the water's fault. Not yours.",
                            "Will the sound system survive?", "Nothing survives. But it'll go out at a hundred and thirty-two beats per minute."),
                        new G("Fritzi", "Fritzi, 33 · dancing alone, on purpose", true, false,
                            "I'm not alone. I'm with everybody. That's the trick down here.",
                            "Do you have anyone out there?", "A sister in Leipzig. We said goodbye on the phone. She's at a party too. Family tradition now."),
                        new G("Anton", "Anton, 25 · lost his shirt around two", false, false,
                            "Have you seen a black T-shirt? ... Never mind. Everybody's wearing a black T-shirt.",
                            "What time is it?", "Down here there's no time. Up there, about a quarter of an hour. I prefer down here."),
                        new G("Malte", "Malte, 29 · holds his lighter up at every track", false, false,
                            "This one! This is the one! ... They're all the one today.",
                            "Weren't you afraid?", "I was. At eleven. Then I came downstairs."),
                        new G("Rosa", "Rosa, 38 · came straight from the night shift", true, false,
                            "Twelve hours of night shift on the ward, then they said go home, it's over. So I went down instead.",
                            "Do you need help?", "Nobody needs anything today. Dance one track with me. Then go and save yourself."),
                        new G("Petra", "Petra, 46 · Club-Mate and beer, no money accepted", true, false,
                            "Club-Mate's free. Beer's free. Money is paper now. Have one.",
                            "Thanks. Why are you still pouring drinks?", "I'm not working. I'm leaning on a bar, giving things away. Different thing. I like the view."),
                    }, new K
                    {
                        name = "Nadja", title = "Nadja Null, 36 · DJ · has played this cellar every Saturday for eight years", voice = "nadja", woman = true,
                        greeting = "Hey. Don't stand in front of the booth, stand in the music. ... You're not here to dance, are you. You've got that look. Someone who still has plans.",
                        reveal = "Okay. I'll say it once. My jet ski. It's tied up at the water right by this building, under the willows. The key's in my locker, at the foot of the stairs, and I've forgotten the code. Third night awake. Mehmet on the door knows how I pick my codes. And the tank's dry: there's a petrol can behind Petra's bar. It takes one more person behind you if they hold on tight. I'm not coming. I have three more records.",
                        toast = "Nadja's jet ski: the key is in her locker at the foot of the Keller stairs. Ask Mehmet about the code. Petrol: behind the bar.",
                        q2 = "Why aren't you leaving?", a2 = "Because somebody has to play the last record. I'd rather it was me than the emergency radio.",
                        q3 = "What's this track?", a3 = "Something I made this morning. It doesn't have a name. Call it Thirty Minutes.",
                    });

                case "jazz":
                    return (new[]
                    {
                        new G("Benno", "Benno, 62 · double bass, plays slower when he's sad", false, true,
                            "We're playing Autumn Leaves. Fitting, no? Everything's falling.",
                            "You're good.", "I'm alright. Otto is good. Listen to him while you can."),
                        new G("Clara", "Clara, 29 · piano, studied in Weimar", true, false,
                            "I practised eight hours a day for twenty years for one perfect evening. Turns out it's this one.",
                            "Do you play requests?", "Only sad ones today. The happy ones feel like lying."),
                        new G("Ferdinand", "Ferdinand, 55 · drums, brushes only", false, false,
                            "Brushes. Sticks are for people with a future.",
                            "Why brushes?", "So we can still hear the water coming. It's only polite."),
                        new G("Greta", "Greta, 74 · has danced here every Thursday since 1981", true, true,
                            "Thursday is jazz night. Today is Saturday. We made an exception.",
                            "Why are you staying?", "Where would I go, darling? Everyone I ever danced with is in this room or already gone."),
                        new G("Marlene", "Marlene, 41 · candles, wine, a notebook", true, false,
                            "I'm writing down everything people say tonight. Someone should keep the minutes of the end of the world.",
                            "What have you written?", "'Greta: we made an exception.' 'Benno: everything's falling.' Now you. Say something nice."),
                        new G("Karl-Heinz", "Karl-Heinz, 83 · came by taxi, the driver stayed too", false, true,
                            "The taxi driver brought me and then asked if he could come in. Of course, I said. Good man. He's never heard jazz.",
                            "How did you hear about tonight?", "Otto rang everyone in his address book. Most of them are dead. The rest are here."),
                        new G("Ahmed", "Ahmed, 47 · the taxi driver", false, false,
                            "I don't even like jazz. But the old man said, young man, you'll like it today. He was right.",
                            "What about your family?", "Hamburg. It went first. I already said everything to them. Now I listen."),
                        new G("Vera", "Vera, 36 · sommelier, opening the good bottles", true, false,
                            "This is a 1990 Riesling. I was saving it for my wedding. Cheers.",
                            "No wedding?", "He's in Munich. Munich is dry today. I'm happy for him. Mostly."),
                        new G("Paul", "Paul, 68 · retired teacher, sings along off-key", false, true,
                            "Shh. Wait for Otto's solo. He always hits one wrong note on purpose, to prove he's human.",
                            "Have you known Otto long?", "Forty years. He taught my son the trumpet. My son plays in Vienna now. Vienna's higher up. Good."),
                        new G("Juna", "Juna, 24 · first time in a jazz cellar", true, false,
                            "My grandmother made me promise I'd come here one day. She meant a normal day, but okay, Oma, I'm here.",
                            "Do you like it?", "It's like the music says goodbye for me. I didn't know how."),
                        new G("Wilhelm", "Wilhelm, 71 · barman, polishing the same glass", false, true,
                            "What can I get you? Everything's on the house. The house is going under anyway.",
                            "Any advice?", "Ask Otto about his boat. He's had too much wine to keep secrets tonight."),
                    }, new K
                    {
                        name = "Otto", title = "Otto Lindqvist, 79 · trumpet · has played this cellar since 1972", voice = "otto", old = true,
                        greeting = "Ah, a new face. Sit, sit. Fifty years I've played this cellar, and I'm not stopping for a little water. You, though. You still look like you want to live. Good. That's correct.",
                        reveal = "Mm. I have a rowing boat. Old, wooden, called LOTTE, after my first wife, may she forgive me. She's under a green tarp at the water, a short walk from here, chained to a ring. The key is in my coat pocket, on the rail by the door. Which coat? Ha. Wilhelm has my ticket, he keeps everybody's. The oars are inside. Room for you and two more. Row steady and don't fight the current.",
                        toast = "Otto's rowing boat LOTTE is chained up at the water. The key is in his coat in the cloakroom; Wilhelm has the ticket.",
                        q2 = "Why don't you take it yourself?", a2 = "At seventy-nine? I'd row in circles. And who would play the last chorus? Take her. Bring her back if you can, ha.",
                        q3 = "Play something for me.", a3 = "Everything I play tonight is for somebody. The next one is yours. Go before it ends.",
                    });

                case "disco":
                    return (new[]
                    {
                        new G("Bianca", "Bianca, 52 · silver catsuit, kept since 1979", true, false,
                            "I wore this catsuit to my first disco in 1979. It still fits. Mostly. Don't look at the zip.",
                            "What's the occasion?", "Darling, it's the end of the world. If not now, when?"),
                        new G("Ronny", "Ronny, 44 · roller skates, falls with style", false, false,
                            "I've fallen eleven times today. Every time somebody helped me up. That's disco.",
                            "Are you okay?", "Never better. Bruised. Free."),
                        new G("Shirin", "Shirin, 31 · requests the same song every ten minutes", true, false,
                            "One more time! Dieter, one more time!",
                            "Which song?", "The one about dancing. They're all about dancing. That's why they're perfect."),
                        new G("Uwe", "Uwe, 60 · built the dance floor from old traffic lights", false, true,
                            "You like the floor? Old traffic lights from Frankfurter Allee. Red, amber, green, and I painted some purple.",
                            "How did you get them?", "Thirty years an electrician. I knew where everything in this city was. Knew."),
                        new G("Jessica", "Jessica, 26 · glitter, platform boots, crying a bit", true, false,
                            "I'm not sad, it's the glitter. It's in my eyes. ... Okay, a little sad. But dancing sad, which is better.",
                            "Can I help?", "Dance one song with me. Then go. Promise you'll go."),
                        new G("Horst", "Horst, 70 · Lichtenberg dance-off champion, 1977", false, true,
                            "Lichtenberg dance-off champion, 1977. Undefeated. Mostly because they stopped holding it.",
                            "Show me a move.", "Point up, point down. Up: hope. Down: the water. Very modern."),
                        new G("Leyla", "Leyla, 38 · cocktails with paper umbrellas", true, false,
                            "Tequila sunrise? It's appropriate. We won't see the next one.",
                            "That's dark.", "Darling, it's disco. We put sequins on everything. Even that."),
                        new G("Mo", "Mo, 33 · hula hoop, no off switch", false, false,
                            "I can hoop for ninety minutes. We've only got thirty. So, discount.",
                            "Aren't you tired?", "Tired is a tomorrow thing."),
                        new G("Kevin", "Kevin, 29 · wearing a mirror-ball helmet", false, false,
                            "I made the helmet from a bike helmet and two hundred little mirrors. When the sun hits it, I'm the disco.",
                            "Can you see anything?", "No. Don't need to. I can feel where the bass is."),
                        new G("Gisela", "Gisela, 66 · Dieter's receptionist for 31 years", true, true,
                            "I booked Dieter's appointments for thirty-one years. Today I cancelled all of them. Best day at work ever.",
                            "Is Dieter nice?", "He's a dentist who roller-skates. The nicest strange man in Berlin. Ask him about his swan."),
                        new G("Simone", "Simone, 48 · a tall afro wig, very serious about it", true, false,
                            "The wig is not a joke. It's a statement. The statement is: fabulous until the end.",
                            "Where did you get it?", "A theatre in Friedrichshain closed in 2019. I rescued it. Now it rescues me."),
                    }, new K
                    {
                        name = "Dieter", title = "Dieter Wollny, 64 · dentist · roller skater · owns a swan", voice = "dieter", old = true,
                        greeting = "Welcome to the Disco Inferno! Well. Disco Flood, today. Ha! Open wide. No, I'm joking, I'm off duty. Forever, actually.",
                        reveal = "Psst. Closer. I have a swan. A pedal boat, a big white swan. I borrowed it from a boat rental in 1998 after a very good evening and never quite gave it back. It's at the water below this house. The padlock is shaped like a tooth. Four digits: the year on my skates. Which year? Three Sekt, darling, I'm a dentist, not a historian. Ronny's wearing them, it's engraved on the heel. Pedal like you're on the dance floor. One more fits on the bench.",
                        toast = "Dieter's swan is at the water below the Disco Inferno. The lock code is the year engraved on his skates. Ronny is wearing them.",
                        q2 = "Why not take it yourself?", a2 = "Me? I'm the host, the DJ and the floor's only electrician since Uwe had his third Sekt. The captain goes down with the disco.",
                        q3 = "Nice suit.", a3 = "All white, so the black light makes me glow. Forty years of fluorescent teeth taught me that.",
                    });

                case "samba":
                    return (new[]
                    {
                        new G("Rieke", "Rieke, 28 · seven hundred feathers", true, false,
                            "Seven hundred feathers. Every one glued by hand. Took me a whole winter. Worth it.",
                            "Aren't they heavy?", "Everything's light today."),
                        new G("Ana", "Ana, 31 · green and yellow sequins", true, false,
                            "Did you hear the bloco from the street? Good. That's the point. Whoever hears us is invited.",
                            "Invited to what?", "The end of the world, party edition. Dress code: whatever you had on when you heard us."),
                        new G("Uschi", "Uschi, 67 · started samba at sixty", true, true,
                            "I started samba at sixty. My husband said I was too old. He's in Spandau now, sulking. I'm on a roof, dancing.",
                            "And your husband?", "We said goodbye this morning. Forty years. He said have fun. First time he ever said that."),
                        new G("Gunnar", "Gunnar, 50 · agogô bells, ex-banker", false, false,
                            "Twenty years in investment banking. Now I hit a bell with a stick. Much better returns.",
                            "Any regrets?", "Only that I didn't do it at thirty."),
                        new G("Mariele", "Mariele, 26 · makes flower crowns for everyone", true, false,
                            "Here, a crown for you. Plastic flowers. They'll outlive us all. Isn't that funny?",
                            "Thank you.", "Wear it on the water. They float."),
                        new G("Kwabena", "Kwabena, 40 · plays the cuíca, makes it laugh", false, false,
                            "Hear that? Like a monkey laughing? That's the cuíca. It laughs at everything. Even this.",
                            "Isn't that sad?", "Very. That's why it laughs."),
                        new G("Doro", "Doro, 58 · drives the bloco's old van", true, false,
                            "The van's downstairs. It won't swim. I gave the keys to a man walking his dog. He said thank you, very politely.",
                            "Is there another way out?", "Ask Joana. Joana always has an escape route. She got us through carnival in Rio, she'll get somebody through this."),
                        new G("Sophie", "Sophie, 35 · dancing as if it's raining", true, false,
                            "A roof is as close as we get to the sky. It felt right.",
                            "Are you afraid?", "Of the water, yes. Of the end, a bit. Of this moment? No. This moment is perfect."),
                        new G("Paulo", "Paulo, 45 · surdo, plays it like a heartbeat", false, false,
                            "Boom ... boom. That's the surdo. It's the heart. As long as it plays, we're alive.",
                            "Where are you from?", "Salvador, then Neukölln, then here. Every place I lived was next to water. I should have seen this coming."),
                        new G("Felipe", "Felipe, 22 · tamborim, plays too fast", false, false,
                            "Am I rushing? Joana says I'm rushing. I'm not rushing. Time is rushing.",
                            "What's that drum?", "Tamborim. Small, loud, annoying. Like me. Ha!"),
                        new G("Thiago", "Thiago, 34 · caipirinhas, out of limes", false, false,
                            "We're out of limes. So now it's cachaça and sugar and love.",
                            "Why samba, today of all days?", "Sad music would be too easy. Today is a funeral and a carnival. In Brazil we know how to do both at once."),
                    }, new K
                    {
                        name = "Joana", title = "Joana Ferreira, 39 · mestre of the bateria · whistle always ready", voice = "joana", woman = true,
                        greeting = "Hey! You! Dance or play, there's no standing still in a bloco. ... Ah. You're looking for something. Not the party. The exit.",
                        reveal = "Okay. For you, the secret. Our kayak. Long, yellow, two seats, called COLIBRI. We paddle it on Sundays. It's in the water below this house, wedged between the stones and lashed to a ring. The lashing opens if you pull it towards you, never away. But the paddle is locked in our instrument trunk, so nobody takes her for a joke. Who has the trunk key this week? It's on the board by the drums, I can't keep track. Paddle left, right, left, right, like the surdo. One friend can sit in front.",
                        toast = "Joana's kayak COLIBRI is below the Bloco do Fim. The paddle is in the locked instrument trunk; the board by the drums says who has the key.",
                        q2 = "Come with me!", a2 = "And leave my bateria without a mestre? Never. A bloco ends together. Go, and when you're on the water, listen. You'll still hear us.",
                        q3 = "What does Bloco do Fim mean?", a3 = "The Block of the End. We founded it this morning. Best bloco in Berlin. Also the only one left.",
                    });

                default:
                    return (new[]
                    {
                        new G("Ottilie", "Ottilie, 81 · learned the Charleston at six", true, true,
                            "My mother taught me the Charleston in a kitchen in Pankow in 1949. I've waited all my life for a proper occasion.",
                            "Is this a proper occasion?", "Champagne, a band and the end of everything. It doesn't get more proper."),
                        new G("Max", "Max, 34 · rented the tuxedo, won't return it", false, false,
                            "The rental shop closes at six. I won't make it back. Pity. Nice people.",
                            "Nice suit.", "Thank you. I've never looked better and never had less reason to. Life is funny."),
                        new G("Isabella", "Isabella, 29 · pearls, cigarette holder, no cigarette", true, false,
                            "Don't worry, I don't smoke. It's a prop. The whole evening is a prop. A beautiful one.",
                            "Why the twenties?", "Konstantin says the twenties were the last time Berlin danced like it knew. He's right, you know."),
                        new G("Friedrich", "Friedrich, 72 · gramophone and shellac records", false, true,
                            "Seventy-eight revolutions per minute. Old records. If they break, they break. Like us.",
                            "Do you collect them?", "Four thousand. All in my flat. They'll make a lovely reef."),
                        new G("Mathilda", "Mathilda, 44 · a gold dress, borrowed from a museum", true, false,
                            "Technically it's on loan from a museum. The museum won't mind. The museum is going underwater.",
                            "Which museum?", "I'll never tell. Let's say the dress is finally being worn. Clothes want to dance."),
                        new G("Gustav", "Gustav, 52 · pours the champagne tower, very carefully", false, false,
                            "The trick with a champagne tower is patience. You pour into the top glass and wait. Everything flows down eventually.",
                            "Even today?", "Especially today. Take a glass from the bottom row. Those are the full ones."),
                        new G("Henriette", "Henriette, 63 · white feather boa, laughs very loudly", true, true,
                            "Ha! You look so serious! It's a gala, darling. Serious is for Mondays, and there won't be another Monday!",
                            "Don't you mind?", "I minded all morning. Then I put on the boa. Boas cure everything."),
                        new G("Theo", "Theo, 27 · fake moustache, falling off", false, false,
                            "The moustache is glued on with honey. Bad idea. Very sticky. Very authentic.",
                            "Why a moustache?", "Everyone had one in 1925. I think. Don't quote me."),
                        new G("Charlotte", "Charlotte, 31 · dances with whoever asks", true, false,
                            "Would you like to dance? No? Shame. You have somewhere to be. I can tell. Everyone with somewhere to be keeps looking at the stairs.",
                            "Where should I go?", "Ask Konstantin. After two glasses he talks about his little sailing boat. He's had four."),
                        new G("Agnes", "Agnes, 47 · turns the pianist's pages", true, false,
                            "I've turned the pages for my brother for twenty years. Nobody ever looks at the page-turner. Today he said thank you. First time.",
                            "That's sweet.", "It is. Took the end of the world, but it is."),
                        new G("Leopold", "Leopold, 38 · pianist, only plays in tails", false, false,
                            "Request something. Anything from before 1930. After that, music got complicated.",
                            "Play something happy.", "Everything from 1925 sounds happy. That's the trick. They were frightened too."),
                    }, new K
                    {
                        name = "Konstantin", title = "Konstantin von Hasenkamp, 57 · host · white tie · a sailor, once", voice = "konstantin", old = true,
                        greeting = "Welcome, welcome to the Last Gala! Black tie, white tie, no tie, nobody minds any more. Have a glass. ... You're not staying, are you. You have the look of a guest who leaves before dessert.",
                        reveal = "Ah. Well. Between us: my sailing dinghy, the CHARLESTON. White, with a red sail. She's moored at the water just below this house. Without her tiller she only sails in circles, and I hid the tiller in the grand piano, so nobody would sail off with her during the party. But Leopold won't stop playing, and one doesn't open a piano on a pianist. Bribe him. He'd do anything for a glass from the bottom of Gustav's tower. Room for two friends, if they're slim.",
                        toast = "Konstantin's tiller is hidden in the grand piano. Leopold won't stop playing: bring him a glass from Gustav's champagne tower.",
                        q2 = "Why don't you sail away?", a2 = "A host never leaves his own party. And I've had six glasses. A drunk captain is a dead captain, and a sober host would be a sad one.",
                        q3 = "Why a gala?", a3 = "Because if the world ends, it should end with good manners and better music.",
                    });
            }
        }

        // ================================================================== the puzzles
        // techno  Nadja -> Mehmet (how she picks codes) -> the setlist on the booth (last track 0138 BPM) -> the locker
        //         keypad at the foot of the Keller stairs (0138): the key; and the petrol can behind the bar
        // jazz    Otto -> Wilhelm (the cloakroom ticket, item) -> coat 27 on the rail: the padlock key and a note from Lotte
        // disco   Dieter -> Ronny (wears the skates: 1981 on the heel) -> the tooth-shaped padlock on the swan (keypad 1981)
        // samba   Joana -> the who-has-what board by the drums -> Kwabena (the key in the cuíca) -> the trunk: the paddle
        // gala    Konstantin -> Gustav (a glass from the bottom row) -> Leopold takes a break -> inside the piano: the tiller
        public const string TechnoCode = "0138", DiscoCode = "1981";

        public const string SetlistNote =
            "SETLIST: NADJA NULL @ BUNKER\n(taped to the front of the booth, BPM in her four digits)\n\n" +
            "01  Kellerlicht ................ 0128\n" +
            "02  Pegel steigt ............... 0130\n" +
            "03  Sirene (edit) .............. 0132\n" +
            "04  Spree rückwärts ............ 0134\n" +
            "05  Sandsack ................... 0136\n\n" +
            "LAST:  Thirty Minutes (made this morning) ..... 0138\n\n" +
            "'last one is for whoever is still here'";
        public const string LotteLetter =
            "In the pocket of coat no. 27: a small brass key on a string, and a note folded so often it is soft as cloth.\n\n" +
            "'Otto,\nif you ever take her out without me: the padlock sticks, so jiggle the key. Pull the short end of the knot twice. " +
            "Row with your back, not your arms. And bring her home before dark.\n- L.'";
        public const string SambaBoard =
            "BLOCO DO FIM: QUEM TEM O QUÊ? (who has what)\n\n" +
            "Surdo skins ............ Paulo\n" +
            "Whistles ............... Joana (always)\n" +
            "Limes .................. Thiago (OUT!!)\n" +
            "Van keys ............... Doro (gave them to a man with a dog??)\n" +
            "Trunk key (paddle!) .... KWABENA, in the cuíca as always\n" +
            "Sunday kayak ........... Joana + Felipe, if Felipe stops rushing\n\n" +
            "Ensaio domingo 11:00 (cancelled, end of the world)";
        public const string TillerCard =
            "Lying across the strings: a varnished wooden tiller, and a card tied to it with a red ribbon.\n\n" +
            "'Dear thief, or dear friend:\nSlot her in at the stern. The mooring knot is a sailor's joke: pull the tail, not the loop. " +
            "Sit low, keep the wind behind you. She is quicker than she looks.\n- K. v. H.'";

        static GameObject ClueBox(SecretParties.Venue v, string name, Material m, System.Func<string> prompt, System.Action use)
        {
            var (min, max) = v.Clue[name];
            var mb = new MeshBuilder { Transform = v.Frame };
            mb.Box(m, min, max);
            var go = mb.Build($"Clue {v.Key} {name}", v.Root, true);
            go.isStatic = false;
            // the cloakroom rail and its coats are modelled in SecretParties: the clue is only a touch zone
            if (name == "coats" && go.TryGetComponent<MeshRenderer>(out var mr)) mr.enabled = false;
            var it = go.AddComponent<Interactable>();
            it.Prompt = prompt; it.OnUse = use;
            return go;
        }
        static Vector3 ClueCentre(SecretParties.Venue v, string name) { var (a, b) = v.Clue[name]; var c = (a + b) * 0.5f; return v.W(c.x, c.y, c.z); }
        static Vector3 Dir(SecretParties.Venue v, float x, float z) => new Vector3(v.X.x * x + v.Z.x * z, 0, v.X.y * x + v.Z.y * z);
        static Npc Named(List<Npc> list, string name) => list.Find(n => n.Name == name);

        static void Hint(Npc n, string q, System.Func<bool> show, string a, System.Action act)
        {
            if (n == null) { Debug.LogWarning($"[parties] no guest for '{q}'"); return; }
            n.Options.Insert(0, new DialogueOption(q, () => a, act, show, true));
        }

        static void Keypad(string code, string ok, string wrong, Vector3 at, System.Action onOk)
        {
            GM.OpenKeypad(entry =>
            {
                if (entry == code) { GM.CloseKeypad(); GM.Toast(ok, 5f); Audio.Sfx.Play(Audio.Sfx.Pickup, at); onOk(); }
                else { GM.Toast(wrong); Audio.Sfx.Play(Audio.Sfx.Locked, at); }
            });
        }

        /// <summary>Sets the escape flag of every party whose last piece is in hand, and says so once.</summary>
        public static void Check()
        {
            void Ready(string key, bool ok, string text) { if (ok && !GM.Is("escape_" + key)) { GM.Flag("escape_" + key); GM.Toast(text, 5f); } }
            Ready("techno", GM.Has("jetskikey") && GM.Has("fuel"), "Key and petrol: Nadja's jet ski is ready.");
            Ready("jazz", GM.Has("lottekey"), "With Otto's key you can take LOTTE.");
            Ready("samba", GM.Has("paddle"), "With the paddle, COLIBRI can go.");
            Ready("gala", GM.Has("tiller"), "With the tiller, CHARLESTON can sail.");
        }

        static void Puzzles(SecretParties.Venue v, List<Npc> people, Boat boat)
        {
            switch (v.Key)
            {
                case "techno":
                    {
                        Hint(Named(people, "Mehmet"), "Nadja says you know her locker code.", () => GM.Is("party_techno"),
                            "Know it? No. Know how she picks it? Yes. Always the BPM of her last track. Four digits, a zero in front, she's a pedant about it. Her setlist is taped to the front of the booth.",
                            () => GM.Flag("techno_code"));
                        Hint(Named(people, "Petra"), "Nadja says there's petrol behind your bar.", () => GM.Is("party_techno") && !GM.Has("fuel"),
                            "The red can by the fridge? Take it. I was going to throw it at the water when it comes. This is better.", null);
                        ClueBox(v, "setlist", Mats.Paper, () => "Read the setlist taped to the booth", () => { GM.ShowNote(SetlistNote); GM.Flag("techno_setlist"); });
                        var lk = ClueBox(v, "locker", Mats.Colored(new Color(0.55f, 0.58f, 0.6f), 0.5f),
                            () => GM.Has("jetskikey") ? "Nadja's locker (open)" : "Steel locker \"N.N.\": enter the 4-digit code", () =>
                            {
                                if (GM.Has("jetskikey")) { GM.Toast("Empty, apart from earplugs and a banana."); return; }
                                Keypad(TechnoCode, "The locker clicks open. Inside, on a neon float: the key to the jet ski SCHALL.", "Wrong code. The locker stays shut.", ClueCentre(v, "locker"), () =>
                                {
                                    GM.Give("jetskikey", "Nadja's jet ski key");
                                    Check();
                                });
                            });
                        var (lmin, lmax) = v.Clue["locker"];
                        float lz = (lmin.z + lmax.z) * 0.5f, ly = lmin.y;
                        var pad = new MeshBuilder { Transform = v.Frame };
                        pad.Box(Mats.Black, new Vector3(lmin.x - 0.02f, ly + 1.15f, lz - 0.07f), new Vector3(lmin.x, ly + 1.35f, lz + 0.07f));
                        pad.Box(Mats.Emissive(new Color(0.2f, 1f, 0.3f), 1.2f), new Vector3(lmin.x - 0.025f, ly + 1.3f, lz - 0.05f), new Vector3(lmin.x - 0.02f, ly + 1.33f, lz + 0.05f));
                        pad.Box(Mats.Paper, new Vector3(lmin.x - 0.015f, ly + 1.55f, lz - 0.12f), new Vector3(lmin.x, ly + 1.65f, lz + 0.12f));
                        pad.Build("Locker keypad", lk.transform, false);
                        GameObject can = null;
                        can = ClueBox(v, "canister", Mats.Colored(new Color(0.8f, 0.1f, 0.08f), 0.5f), () => "Take the petrol can", () =>
                        {
                            GM.Give("fuel", "Petrol can (5 l)");
                            Check();
                            if (can != null) can.SetActive(false);
                        });
                        var c = ClueCentre(v, "setlist");
                        ClueShots.Add(("clue_techno_setlist", c + Dir(v, 0.3f, 1.4f) + Vector3.up * 0.7f, c));
                        break;
                    }
                case "jazz":
                    {
                        Hint(Named(people, "Wilhelm"), "Otto says you have his cloakroom ticket.", () => GM.Is("party_jazz") && !GM.Has("jazzticket"),
                            "Number twenty-seven. Fifty years he's hung his coat on the same hook, and every night he loses the ticket. So I keep it. Here. Don't touch the harmonica in the other pocket, it hasn't been cleaned since Willy Brandt.",
                            () => GM.Give("jazzticket", "Cloakroom ticket no. 27"));
                        ClueBox(v, "coats", Mats.Metal,
                            () => GM.Has("lottekey") ? "The cloakroom rail" : GM.Has("jazzticket") ? "Find coat no. 27 on the rail" : "The cloakroom rail: old coats and hats", () =>
                            {
                                if (GM.Has("lottekey")) { GM.Toast("Coat 27 hangs there, a little lighter now."); return; }
                                if (!GM.Has("jazzticket")) { GM.Toast("Twenty old coats, all dark, all damp. Without a ticket you'd be going through strangers' pockets."); return; }
                                GM.Give("lottekey", "Otto's padlock key");
                                GM.ShowNote(LotteLetter);
                                Check();
                            });
                        var c = ClueCentre(v, "coats");
                        ClueShots.Add(("clue_jazz_cloakroom", c + Dir(v, -0.6f, -2.3f) + Vector3.up * 0.0f, c + Vector3.down * 0.5f));
                        break;
                    }
                case "disco":
                    {
                        Hint(Named(people, "Ronny"), "Dieter says you're wearing his skates.", () => GM.Is("party_disco"),
                            "Guilty! He lent them to me at noon, said he's retired from falling. Here, look at the heel. One, nine, eight, one. Nineteen eighty-one, the year the wheels came out. I fall like a baby on them, so it fits.",
                            () => GM.Flag("disco_code"));
                        if (boat == null) break;
                        // the tooth-shaped padlock on the swan's chain, at the bow
                        var mb = new MeshBuilder();
                        var tooth = Mats.Colored(new Color(0.97f, 0.96f, 0.92f), 0.7f);
                        mb.Box(tooth, new Vector3(0.62f, 0.18f, 1.04f), new Vector3(0.8f, 0.38f, 1.18f));
                        mb.Box(tooth, new Vector3(0.63f, 0.08f, 1.05f), new Vector3(0.69f, 0.18f, 1.1f));
                        mb.Box(tooth, new Vector3(0.73f, 0.08f, 1.12f), new Vector3(0.79f, 0.18f, 1.17f));
                        mb.Box(Mats.Metal, new Vector3(0.66f, 0.38f, 1.08f), new Vector3(0.76f, 0.46f, 1.14f));
                        for (int k = 0; k < 6; k++) mb.Box(Mats.Metal, new Vector3(0.69f, 0.08f - k * 0.08f, 1.09f), new Vector3(0.73f, 0.13f - k * 0.08f, 1.13f));
                        var lockGo = mb.Build("Clue disco padlock", boat.transform, true);
                        lockGo.isStatic = false;
                        var it = lockGo.AddComponent<Interactable>();
                        it.Prompt = () => GM.Is("escape_disco") ? "" : "Tooth-shaped padlock: enter the 4-digit code";
                        it.OnUse = () => Keypad(DiscoCode, "1-9-8-1. The tooth clicks open and the chain slides into the water.", "Wrong code. The tooth stays shut.", lockGo.transform.position, () =>
                        {
                            GM.Flag("escape_disco");
                            lockGo.SetActive(false);
                        });
                        var lp = boat.transform.TransformPoint(0.71f, 0.28f, 1.11f);
                        ClueShots.Add(("clue_disco_padlock", boat.transform.TransformPoint(2.2f, 1.1f, 2.0f), lp));
                        break;
                    }
                case "samba":
                    {
                        ClueBox(v, "board", Mats.Colored(new Color(0.96f, 0.96f, 0.94f), 0.6f), () => "Read the board by the drums", () => { GM.ShowNote(SambaBoard); GM.Flag("samba_board"); });
                        Hint(Named(people, "Kwabena"), "The board says you have the trunk key.", () => (GM.Is("samba_board") || GM.Is("party_samba")) && !GM.Has("trunkkey"),
                            "The key? In the cuíca. Always. It rattles when I play, that's half the sound. Wait ... there. Take it. Now the cuíca laughs in a higher voice, listen.",
                            () => GM.Give("trunkkey", "Bloco trunk key"));
                        ClueBox(v, "trunk", Mats.Colored(new Color(0.12f, 0.12f, 0.13f), 0.5f),
                            () => GM.Has("paddle") ? "The instrument trunk (open)" : GM.Has("trunkkey") ? "Open the instrument trunk" : "Instrument trunk (padlocked)", () =>
                            {
                                if (GM.Has("paddle")) { GM.Toast("Spare whistles, feathers, a broken tamborim."); return; }
                                if (!GM.Has("trunkkey")) { GM.Toast("A battered flight case, BLOCO DO FIM stencilled on the lid. Padlocked."); Audio.Sfx.Play(Audio.Sfx.Locked, ClueCentre(v, "trunk")); return; }
                                GM.Give("paddle", "Kayak paddle");
                                GM.Toast("Under spare whistles and a tangle of feathers: a two-bladed paddle, yellow like the kayak.", 5f);
                                Check();
                            });
                        var c = ClueCentre(v, "board");
                        ClueShots.Add(("clue_samba_board", c + Dir(v, 0.2f, 1.8f) + Vector3.up * 0.1f, c));
                        break;
                    }
                default:
                    {
                        Hint(Named(people, "Gustav"), "A glass for Leopold, please. From the bottom row.", () => GM.Is("party_gala") && !GM.Has("champagne"),
                            "For the pianist? Then the fullest one. Hold it by the stem, not the bowl, we're not barbarians. Mind the stairs.",
                            () => GM.Give("champagne", "Glass of champagne, bottom row"));
                        Hint(Named(people, "Leopold"), "This is from Gustav's tower. Take a break?", () => GM.Has("champagne") && !GM.Is("gala_lid"),
                            "From the bottom row! You understand musicians. Very well, eight bars' rest. ... There, the lid is up. Whatever Konstantin hid in there, take it before the next number.",
                            () => GM.Flag("gala_lid"));
                        ClueBox(v, "piano", Mats.Black,
                            () => GM.Has("tiller") ? "The grand piano" : GM.Is("gala_lid") ? "Look inside the grand piano" : "The grand piano (Leopold is playing)", () =>
                            {
                                if (GM.Has("tiller")) { GM.Toast("Only strings and hammers now."); return; }
                                if (!GM.Is("gala_lid")) { GM.Toast("Leopold is playing. One doesn't open a piano on a pianist."); return; }
                                GM.Give("tiller", "Konstantin's tiller");
                                GM.ShowNote(TillerCard);
                                Check();
                            });
                        var c = ClueCentre(v, "piano");
                        ClueShots.Add(("clue_gala_piano", c + Dir(v, 1.2f, 1.4f) + Vector3.up * 1.0f, c));
                        break;
                    }
            }
        }

        // ================================================================== the boats
        static Boat Vehicle(SecretParties.Venue v, WorldBuilder world, Transform parent)
        {
            var (pos, yaw) = Mooring(world, v);
            var root = new GameObject("Party boat " + v.Key);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, 0.05f, pos.z);
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var mb = new MeshBuilder();
            var seatGo = new GameObject("Seat");
            seatGo.transform.SetParent(root.transform, false);
            var passengers = new List<Vector3>();
            string name; float top; bool silent;
            switch (v.Key)
            {
                case "techno": name = "SCHALL"; top = 19f; silent = false; JetSki(mb); seatGo.transform.localPosition = new Vector3(0, 0.28f, -0.25f); passengers.Add(new Vector3(0, 0.3f, -0.85f)); break;
                case "jazz": name = "LOTTE"; top = 6f; silent = true; RowingBoat(mb); seatGo.transform.localPosition = new Vector3(0, -0.02f, 0f); passengers.Add(new Vector3(0, -0.02f, 0.95f)); passengers.Add(new Vector3(0, -0.02f, -1.3f)); break;
                case "disco": name = "SCHWANETTE"; top = 5f; silent = true; Swan(mb); seatGo.transform.localPosition = new Vector3(-0.35f, 0.13f, -0.35f); passengers.Add(new Vector3(0.35f, 0.13f, -0.35f)); break;
                case "samba": name = "COLIBRI"; top = 7.5f; silent = true; Kayak(mb); seatGo.transform.localPosition = new Vector3(0, -0.32f, -0.5f); passengers.Add(new Vector3(0, -0.32f, 0.75f)); break;
                default: name = "CHARLESTON"; top = 10f; silent = true; Dinghy(mb); seatGo.transform.localPosition = new Vector3(0, 0.03f, -1.15f); passengers.Add(new Vector3(0.45f, 0.03f, -0.2f)); passengers.Add(new Vector3(-0.45f, 0.03f, -0.2f)); break;
            }
            var hull = mb.Build("Hull", root.transform, true);
            var b = Boat.Custom(root, hull, seatGo.transform, name, "escape_" + v.Key, top, silent, world);
            b.Seats = passengers;
            switch (v.Key)
            {
                case "techno":
                    b.LockedPrompt = "A jet ski, tied to a willow"; b.ReadyPrompt = "Start Nadja's jet ski";
                    b.LockedText = "No key in the ignition. Somebody around here must have it.";
                    b.BoardText = "You pour in the petrol and turn the key. The jet ski screams awake. Hold on tight.";
                    root.AddComponent<PartyBoatHint>().Init(b, () => !GM.Has("jetskikey") ? "No key in the ignition. Somebody around here must have it."
                        : "The key turns. The engine coughs once and dies: the tank is bone dry.");
                    break;
                case "jazz":
                    b.LockedPrompt = "Something under a green tarp"; b.ReadyPrompt = "Take Otto's rowing boat LOTTE";
                    b.LockedText = "A boat-shaped lump under a tarp, tied with a knot you can't undo. Whose is it?";
                    b.BoardText = "The brass key turns, the chain drops. You pull the short end twice and the knot falls open. LOTTE creaks, then glides.";
                    string tarpText = b.LockedText;
                    root.AddComponent<PartyBoatHint>().Init(b, () => GM.Is("party_jazz") ? "LOTTE is chained to an iron ring with an old padlock. The key must be somewhere." : tarpText);
                    var tarp = new MeshBuilder();
                    var canvas = Mats.Fabric(new Color(0.16f, 0.27f, 0.16f));
                    tarp.Box(canvas, new Vector3(-0.82f, 0.45f, -2.15f), new Vector3(0.82f, 0.62f, 2.25f));
                    tarp.Box(canvas, new Vector3(-0.86f, 0.0f, -2.1f), new Vector3(-0.8f, 0.6f, 2.2f));
                    tarp.Box(canvas, new Vector3(0.8f, 0.0f, -2.1f), new Vector3(0.86f, 0.6f, 2.2f));
                    tarp.Box(Mats.Colored(new Color(0.75f, 0.7f, 0.55f), 0.2f), new Vector3(-0.87f, 0.3f, 0.6f), new Vector3(0.87f, 0.64f, 0.66f));   // the rope
                    var tg = tarp.Build("Tarp", root.transform, false);
                    tg.isStatic = false;
                    root.AddComponent<TarpReveal>().Init(tg, "party_jazz");
                    break;
                case "disco":
                    b.LockedPrompt = "A plastic swan, chained to a post"; b.ReadyPrompt = "Pedal Dieter's swan";
                    b.LockedText = "The swan is chained up with a padlock shaped like a tooth. Four digits. Odd.";
                    b.BoardText = "You climb onto the bench and pedal; the swan glides, slow and majestic.";
                    break;
                case "samba":
                    b.LockedPrompt = "A yellow kayak, wedged between the stones"; b.ReadyPrompt = "Take Joana's kayak COLIBRI";
                    b.LockedText = "It's wedged in tight and lashed to an iron ring. And there's no paddle in it.";
                    b.BoardText = "You pull the lashing towards you and it opens. Left, right, left, right. Like the surdo.";
                    break;
                default:
                    b.LockedPrompt = "A small sailing boat, sail furled"; b.ReadyPrompt = "Sail Konstantin's CHARLESTON";
                    b.LockedText = "The mooring knot is a sailor's joke, and there's no tiller on the rudder. She'd only sail in circles.";
                    b.BoardText = "You slot in the tiller. Pull the tail, not the loop. CHARLESTON swings free and the red sail fills.";
                    break;
            }
            return b;
        }

        /// <summary>Deep, open water near the venue, clear of jetties and boats, lying along the bank.</summary>
        static (Vector3, float) Mooring(WorldBuilder world, SecretParties.Venue v)
        {
            Vector2 from = v.BuildingCentre;
            Vector2 best = from; bool found = false;
            var rot = Quaternion.identity;
            for (float r = 6f; r < 260f && !found; r += 2f)
                for (int k = 0; k < 72 && !found; k++)
                {
                    float a = k * Mathf.PI * 2f / 72f;
                    var q = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (world.GroundAt(q.x, q.y) > -1.4f) continue;
                    bool deep = true;
                    for (int j = 0; j < 8 && deep; j++)
                    {
                        float b = j * Mathf.PI / 4f;
                        if (world.GroundAt(q.x + Mathf.Cos(b) * 4.5f, q.y + Mathf.Sin(b) * 4.5f) > -0.9f) deep = false;
                    }
                    if (!deep) continue;
                    bool clear = true;
                    foreach (var c in Physics.OverlapBox(new Vector3(q.x, 0.4f, q.y), new Vector3(3.5f, 1.2f, 3.5f), rot, ~0, QueryTriggerInteraction.Ignore))
                        if (!(c is TerrainCollider)) { clear = false; break; }
                    if (!clear) continue;
                    foreach (var other in Vehicles) if (Vector2.Distance(new Vector2(other.transform.position.x, other.transform.position.z), q) < 25f) clear = false;
                    foreach (var sup in Boat.Sups) if (sup != null && Vector2.Distance(new Vector2(sup.transform.position.x, sup.transform.position.z), q) < 25f) clear = false;
                    if (!clear) continue;
                    best = q; found = true;
                }
            if (!found) Debug.LogWarning($"[parties] no open water near {v.Key}");
            // lie along the bank
            float gx = world.GroundAt(best.x + 3f, best.y) - world.GroundAt(best.x - 3f, best.y);
            float gz = world.GroundAt(best.x, best.y + 3f) - world.GroundAt(best.x, best.y - 3f);
            Vector2 down = new Vector2(-gx, -gz);
            float yaw = down.sqrMagnitude > 1e-4f ? Mathf.Atan2(-down.y, down.x) * Mathf.Rad2Deg : 0f;
            return (new Vector3(best.x, 0.05f, best.y), yaw);
        }

        // ---------------------------------------------------------------- hulls (local: +z forward, waterline y = 0)
        /// <summary>
        /// A smooth hull: the plan outline is sampled along the length (a fine pointed bow, a transom or a pointed
        /// stern), the sides flare out from a narrower bottom, and it is either decked over or open with a floor, inner
        /// faces and a gunwale. Returns the top outline (for trim).
        /// </summary>
        static List<Vector2> SmoothHull(MeshBuilder mb, Material side, Material deck, float L, float B, float y0, float y1,
                                       bool pointedStern, bool open, Material inner = null, float bowFull = 0.35f)
        {
            const int N = 14;
            var right = new List<Vector2>();
            for (int i = 0; i <= N; i++)
            {
                float t = -1f + 2f * i / N;                       // -1 stern .. +1 bow
                float w;
                if (t >= 0f) { float u = Mathf.Clamp01((t - bowFull) / (1f - bowFull)); w = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u * (2f - u))); }
                else { float u = -t; w = pointedStern ? Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Clamp01((u - 0.3f) / 0.7f), 2f))) : 1f - 0.18f * Mathf.Pow(u, 4f); }
                right.Add(new Vector2(B * 0.5f * w, t * L * 0.5f));
            }
            var top = new List<Vector2>();
            foreach (var p in right) top.Add(p);
            for (int i = right.Count - 1; i >= 0; i--) { var p = right[i]; if (p.x > 0.001f) top.Add(new Vector2(-p.x, p.y)); }
            // remove duplicate tips
            var clean = new List<Vector2>();
            foreach (var p in top) if (clean.Count == 0 || (clean[clean.Count - 1] - p).sqrMagnitude > 1e-6f) clean.Add(p);
            if ((clean[0] - clean[clean.Count - 1]).sqrMagnitude < 1e-6f) clean.RemoveAt(clean.Count - 1);
            top = clean;
            var bottom = new List<Vector2>();
            foreach (var p in top) bottom.Add(new Vector2(p.x * 0.66f, p.y * 0.94f));
            Vector2 cen = Vector2.zero; foreach (var p in top) cen += p; cen /= top.Count;
            int n = top.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 t0 = new Vector3(top[i].x, y1, top[i].y), t1 = new Vector3(top[j].x, y1, top[j].y);
                Vector3 b0 = new Vector3(bottom[i].x, y0, bottom[i].y), b1 = new Vector3(bottom[j].x, y0, bottom[j].y);
                Vector2 mid = (top[i] + top[j]) * 0.5f - cen;
                var outward = new Vector3(mid.x, 0, mid.y);
                if (Vector3.Dot(Vector3.Cross(t0 - b0, t1 - b0), outward) > 0) { mb.Quad(side, b0, t0, t1, b1, 0.5f); if (open) mb.Quad(inner ?? side, b1, t1, t0, b0, 0.5f); }
                else { mb.Quad(side, b1, t1, t0, b0, 0.5f); if (open) mb.Quad(inner ?? side, b0, t0, t1, b1, 0.5f); }
            }
            mb.Polygon(side, bottom, y0, false);
            if (!open) mb.Polygon(deck, top, y1, true);
            else
            {
                var floor = new List<Vector2>();
                foreach (var p in bottom) floor.Add(p * 0.98f);
                mb.Polygon(deck, floor, y0 + 0.06f, true);
                for (int i = 0; i < n; i++) mb.Wall(inner ?? side, top[i], top[(i + 1) % n], y1 - 0.02f, y1 + 0.05f, 0.07f);
            }
            return top;
        }

        static void Band(MeshBuilder mb, Material m, List<Vector2> outline, float y0, float y1, float grow = 0.015f)
        {
            Vector2 cen = Vector2.zero; foreach (var p in outline) cen += p; cen /= outline.Count;
            int n = outline.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % n];
                Vector2 ga = a + (a - cen).normalized * grow, gb = b + (b - cen).normalized * grow;
                Vector3 a0 = new Vector3(ga.x, y0, ga.y), a1 = new Vector3(ga.x, y1, ga.y), b1 = new Vector3(gb.x, y1, gb.y), b0 = new Vector3(gb.x, y0, gb.y);
                var outward = new Vector3((a + b).x * 0.5f - cen.x, 0, (a + b).y * 0.5f - cen.y);
                if (Vector3.Dot(Vector3.Cross(a1 - a0, b1 - a0), outward) > 0) mb.Quad(m, a0, a1, b1, b0, 0.5f); else mb.Quad(m, b0, b1, a1, a0, 0.5f);
            }
        }

        static void JetSki(MeshBuilder mb)
        {
            var neon = Mats.Colored(new Color(0.55f, 1f, 0.1f), 0.7f);
            var blk = Mats.Colored(new Color(0.05f, 0.05f, 0.06f), 0.6f);
            var outline = SmoothHull(mb, blk, neon, 3.1f, 1.18f, -0.28f, 0.1f, false, false, null, 0.1f);
            // the neon upper body: a second, smaller hull on top, a black rubbing strip between
            Band(mb, Mats.Colored(new Color(0.15f, 0.15f, 0.16f), 0.4f), outline, 0.04f, 0.12f, 0.02f);
            var mbTop = SmoothHull(mb, neon, neon, 2.7f, 1.0f, 0.1f, 0.36f, false, false, null, 0.05f);
            mb.Box(blk, new Vector3(-0.22f, 0.36f, -1.1f), new Vector3(0.22f, 0.66f, 0.25f));             // saddle
            mb.Box(Mats.Colored(new Color(0.3f, 0.3f, 0.32f), 0.4f), new Vector3(-0.24f, 0.36f, -1.12f), new Vector3(0.24f, 0.4f, 0.27f));
            mb.Box(neon, new Vector3(-0.28f, 0.36f, 0.3f), new Vector3(0.28f, 0.8f, 0.75f));              // console
            mb.Box(blk, new Vector3(-0.42f, 0.84f, 0.48f), new Vector3(0.42f, 0.88f, 0.54f));             // handlebar
            foreach (float sx in new[] { -1f, 1f }) mb.Box(blk, new Vector3(sx * 0.42f - 0.04f, 0.8f, 0.46f), new Vector3(sx * 0.42f + 0.04f, 0.9f, 0.56f));
            mb.Box(Mats.Colored(new Color(0.1f, 0.12f, 0.15f), 0.9f), new Vector3(-0.25f, 0.8f, 0.62f), new Vector3(0.25f, 0.98f, 0.7f));
            mb.Box(Mats.Metal, new Vector3(-0.12f, -0.05f, -1.6f), new Vector3(0.12f, 0.08f, -1.5f));      // jet nozzle
        }

        static void RowingBoat(MeshBuilder mb)
        {
            var plank = Mats.Wood; var dark = Mats.Colored(new Color(0.3f, 0.2f, 0.13f), 0.35f);
            var blue = Mats.Colored(new Color(0.2f, 0.35f, 0.55f), 0.4f);
            var outline = SmoothHull(mb, plank, dark, 4.3f, 1.45f, -0.25f, 0.5f, false, true, plank, 0.25f);
            // clinker strakes: darker lines along the planks, a blue sheer strake under the gunwale
            Band(mb, dark, outline, 0.08f, 0.11f, 0.01f);
            Band(mb, dark, outline, -0.08f, -0.05f, -0.02f);
            Band(mb, blue, outline, 0.36f, 0.46f, 0.012f);
            foreach (float z in new[] { -1.3f, 0f, 0.95f }) mb.Box(plank, new Vector3(-0.62f, 0.32f, z - 0.12f), new Vector3(0.62f, 0.38f, z + 0.12f));   // thwarts
            mb.Box(dark, new Vector3(-0.04f, -0.2f, -2.1f), new Vector3(0.04f, 0.55f, -2.05f));
            // the oars lying in the boat, and the rowlocks
            foreach (float sx in new[] { -1f, 1f })
            {
                mb.Box(plank, new Vector3(sx * 0.3f - 0.03f, 0.4f, -1.6f), new Vector3(sx * 0.3f + 0.03f, 0.44f, 1.4f));
                mb.Box(plank, new Vector3(sx * 0.3f - 0.08f, 0.4f, 1.4f), new Vector3(sx * 0.3f + 0.08f, 0.43f, 1.85f));
                mb.Box(Mats.Metal, new Vector3(sx * 0.7f - 0.03f, 0.5f, -0.05f), new Vector3(sx * 0.7f + 0.03f, 0.62f, 0.05f));
            }
        }

        static void Swan(MeshBuilder mb)
        {
            var white = Mats.Colored(new Color(0.96f, 0.96f, 0.95f), 0.6f);
            var feather = Mats.Colored(new Color(0.92f, 0.92f, 0.9f), 0.5f);
            var orange = Mats.Colored(new Color(1f, 0.5f, 0.1f), 0.5f);
            var blue = Mats.Fabric(new Color(0.15f, 0.3f, 0.6f));
            // the pedal-boat tub: round at both ends, open cockpit
            var outline = SmoothHull(mb, white, Mats.Colored(new Color(0.75f, 0.78f, 0.8f), 0.4f), 2.7f, 1.65f, -0.25f, 0.42f, true, true, white, 0.15f);
            // the swan body round it: folded wings rising at the back, a full breast at the front
            foreach (float sx in new[] { -1f, 1f })
            {
                WorldBuilder.Blob(mb, feather, new Vector3(sx * 0.8f, 0.55f, -0.35f), new Vector3(0.2f, 0.36f, 1.05f));
                WorldBuilder.Blob(mb, feather, new Vector3(sx * 0.66f, 0.85f, -1.0f), new Vector3(0.2f, 0.36f, 0.45f));
            }
            WorldBuilder.Blob(mb, white, new Vector3(0, 0.5f, 1.05f), new Vector3(0.62f, 0.42f, 0.42f));
            WorldBuilder.Blob(mb, feather, new Vector3(0, 0.85f, -1.3f), new Vector3(0.5f, 0.42f, 0.25f));        // the tail
            // the neck: an S-curve of overlapping blobs, the head with an orange beak and black knob, black eyes
            for (int k = 0; k < 12; k++)
            {
                float t = k / 11f;
                float z = 1.2f + Mathf.Sin(t * Mathf.PI * 0.9f) * 0.28f - t * 0.1f, y = 0.75f + t * 1.15f;
                float r = Mathf.Lerp(0.2f, 0.12f, t);
                WorldBuilder.Blob(mb, white, new Vector3(0, y, z), new Vector3(r, 0.16f, r));
            }
            WorldBuilder.Blob(mb, white, new Vector3(0, 1.95f, 1.2f), new Vector3(0.16f, 0.15f, 0.25f));
            mb.Box(orange, new Vector3(-0.05f, 1.88f, 1.32f), new Vector3(0.05f, 1.96f, 1.56f));
            mb.Box(Mats.Black, new Vector3(-0.06f, 1.93f, 1.3f), new Vector3(0.06f, 2.01f, 1.38f));
            foreach (float sx in new[] { -1f, 1f }) mb.Box(Mats.Black, new Vector3(sx * 0.11f - 0.015f, 1.99f, 1.2f), new Vector3(sx * 0.11f + 0.015f, 2.03f, 1.25f));
            // bench, back rest, pedals and the steering lever
            mb.Box(blue, new Vector3(-0.62f, 0.15f, -0.62f), new Vector3(0.62f, 0.3f, -0.15f));
            mb.Box(blue, new Vector3(-0.62f, 0.3f, -0.72f), new Vector3(0.62f, 0.75f, -0.6f));
            mb.Box(Mats.Metal, new Vector3(-0.45f, -0.05f, 0.25f), new Vector3(0.45f, 0.1f, 0.45f));
            mb.Box(Mats.Black, new Vector3(-0.03f, 0.2f, -0.05f), new Vector3(0.03f, 0.55f, 0.02f));
        }

        static void Kayak(MeshBuilder mb)
        {
            var yellow = Mats.Colored(new Color(1f, 0.82f, 0.05f), 0.7f);
            var outline = SmoothHull(mb, yellow, yellow, 4.6f, 0.7f, -0.2f, 0.14f, true, false, null, 0.05f);
            Band(mb, Mats.Colored(new Color(0.2f, 0.2f, 0.22f), 0.4f), outline, 0.0f, 0.03f, 0.01f);
            // two cockpits with black coamings, deck lines
            foreach (float z in new[] { -0.5f, 0.75f })
            {
                mb.Box(Mats.Black, new Vector3(-0.27f, 0.14f, z - 0.42f), new Vector3(0.27f, 0.2f, z + 0.42f));
                mb.Box(Mats.Colored(new Color(0.1f, 0.1f, 0.1f), 0.2f), new Vector3(-0.22f, 0.12f, z - 0.36f), new Vector3(0.22f, 0.205f, z + 0.36f));
            }
            mb.Box(Mats.Black, new Vector3(-0.005f, 0.14f, 1.3f), new Vector3(0.005f, 0.17f, 2.1f));
            mb.Box(Mats.Black, new Vector3(-1.1f, 0.21f, 0.12f), new Vector3(1.1f, 0.24f, 0.16f));       // the paddle across
            foreach (float sx in new[] { -1f, 1f })
                mb.Box(Mats.Colored(new Color(0.9f, 0.2f, 0.2f), 0.5f), new Vector3(sx * 1.1f - 0.1f, 0.21f, 0.03f), new Vector3(sx * 1.1f + 0.1f, 0.24f, 0.25f));
        }

        static void Dinghy(MeshBuilder mb)
        {
            var white = Mats.HullWhite; var red = Mats.Colored(new Color(0.8f, 0.1f, 0.1f), 0.3f);
            var grey = Mats.Colored(new Color(0.78f, 0.8f, 0.82f), 0.4f);
            var outline = SmoothHull(mb, white, grey, 3.6f, 1.55f, -0.3f, 0.38f, false, true, white, 0.3f);
            Band(mb, red, outline, 0.2f, 0.28f, 0.012f);
            mb.Box(Mats.Wood, new Vector3(-0.7f, 0.25f, -0.35f), new Vector3(0.7f, 0.33f, -0.05f));        // thwart
            mb.Box(Mats.Wood, new Vector3(-0.65f, 0.2f, -1.45f), new Vector3(0.65f, 0.28f, -0.9f));        // stern seat
            mb.Box(Mats.Wood, new Vector3(-0.06f, -0.2f, 0.05f), new Vector3(0.06f, 0.32f, 0.6f));         // centreboard case
            mb.Box(Mats.Metal, new Vector3(-0.04f, 0.35f, 0.76f), new Vector3(0.04f, 5.4f, 0.84f));        // mast
            mb.Box(Mats.Metal, new Vector3(-0.03f, 1.2f, -1.5f), new Vector3(0.03f, 1.26f, 0.8f));         // boom
            mb.Box(Mats.Metal, new Vector3(-0.005f, 0.38f, 1.7f), new Vector3(0.005f, 5.3f, 1.72f));       // forestay
            Vector3 topP = new Vector3(0, 5.3f, 0.78f), low = new Vector3(0, 1.28f, 0.78f), aft = new Vector3(0, 1.28f, -1.45f);
            mb.Triangle(red, low, topP, aft, Vector2.zero, Vector2.up, Vector2.right);
            mb.Triangle(red, low, aft, topP, Vector2.zero, Vector2.right, Vector2.up);
            Vector3 jTop = new Vector3(0, 4.4f, 1.6f), jLow = new Vector3(0, 0.6f, 1.62f), jAft = new Vector3(0, 0.75f, 0.9f);
            mb.Triangle(white, jLow, jTop, jAft, Vector2.zero, Vector2.up, Vector2.right);
            mb.Triangle(white, jLow, jAft, jTop, Vector2.zero, Vector2.right, Vector2.up);
            mb.Box(Mats.Black, new Vector3(-0.02f, -0.6f, -1.85f), new Vector3(0.02f, 0.3f, -1.75f));      // rudder
            mb.Box(Mats.Wood, new Vector3(-0.02f, 0.3f, -1.85f), new Vector3(0.02f, 0.36f, -1.1f));        // tiller
        }
    }

    /// <summary>Keeps a party boat's locked message in step with how far the puzzle has got.</summary>
    public class PartyBoatHint : MonoBehaviour
    {
        Boat boat; System.Func<string> text;
        public void Init(Boat b, System.Func<string> t) { boat = b; text = t; }
        void Update() { if (boat != null && text != null && GameManager.I != null) boat.LockedText = text(); }
    }

    /// <summary>The tarp comes off the rowing boat once Otto has told you about it.</summary>
    public class TarpReveal : MonoBehaviour
    {
        GameObject tarp; string flag;
        public void Init(GameObject t, string f) { tarp = t; flag = f; }
        void Update()
        {
            if (tarp == null || !tarp.activeSelf) return;
            var gm = GameManager.I;
            if (gm != null && gm.Is(flag)) tarp.SetActive(false);
        }
    }

    /// <summary>A guest dancing to their party's tempo: a bounce on the beat, arms up and swinging, a slow turn.</summary>
    [DefaultExecutionOrder(500)]
    public class Dancer : MonoBehaviour
    {
        float bpm, energy, seed, baseY; string style; Npc npc;
        public void Init(float tempo, string theme, int i, float e = 1f)
        {
            bpm = tempo; style = theme; seed = i * 0.37f; energy = e;
            npc = GetComponent<Npc>();
            baseY = transform.position.y;
        }

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (npc == null || npc.Body == null) return;
            if (gm != null && (gm.Talking == npc || npc.State != NpcState.Idle))
            {
                var p0 = transform.position; p0.y = baseY; transform.position = p0;
                return;
            }
            if (gm != null && gm.Player != null && (gm.Player.transform.position - transform.position).sqrMagnitude > 70f * 70f) return;
            float beat = Time.time * bpm / 60f + seed;
            float ph = beat * Mathf.PI * 2f;
            float bounce, up, swing;
            switch (style)
            {
                case "techno": bounce = Mathf.Abs(Mathf.Sin(ph * 0.5f)) * 0.07f; up = 150f; swing = 25f; break;
                case "jazz": bounce = Mathf.Abs(Mathf.Sin(ph * 0.5f)) * 0.025f; up = 30f; swing = 15f; break;
                case "disco": bounce = Mathf.Abs(Mathf.Sin(ph * 0.5f)) * 0.06f; up = (Mathf.Floor(beat) % 2 == 0) ? 160f : 40f; swing = 30f; break;
                case "samba": bounce = Mathf.Abs(Mathf.Sin(ph)) * 0.05f; up = 70f; swing = 50f; break;
                default: bounce = Mathf.Abs(Mathf.Sin(ph * 0.5f)) * 0.03f; up = 50f; swing = 35f; break;
            }
            var p = transform.position; p.y = baseY + bounce * energy; transform.position = p;
            var b = npc.Body;
            float s = Mathf.Sin(ph * 0.5f);
            if (b.ArmL) b.ArmL.localRotation = Quaternion.Euler(-up * energy - s * swing, 0, -12f - s * 8f);
            if (b.ArmR) b.ArmR.localRotation = Quaternion.Euler(-up * energy + s * swing, 0, 12f - s * 8f);
            if (b.Body) b.Body.localRotation = Quaternion.Euler(0, Mathf.Sin(ph * 0.25f) * 12f * energy, Mathf.Sin(ph * 0.5f) * 4f * energy);
        }
    }
}
