namespace Stralau.Gameplay
{
    /// <summary>All narrative text in one place. Apart from Marcus and Avgu, every character is fictional.</summary>
    public static class Story
    {
        public const string WaveEnd =
            "The water reached Stralau before you could get away.\n\n" +
            "The Spree took everything with it that afternoon: the cars from the kerbs, the benches, the bikes, " +
            "the fish, and everyone who was still on the peninsula.\n\n" +
            "Maybe next time there is still a way out.";

        public const string FloodEnd =
            "The Spree came up over the kerbs, then over the garden fences, and then it lifted you off your feet.\n\n" +
            "There was nothing left to stand on and nothing to hold on to. The current took you with the cars, " +
            "the benches and the bikes, out towards the city.\n\n" +
            "Maybe next time you find a boat, a bus, or a paddle board in time.";

        public const string Title = "STRALAU · 30 MINUTES";
        public const string PadlockCode = "7187";        // parking space 171 → "71", SPREEPERLE built 1987 → "87"

        public const string Intro =
            "Saturday afternoon, 26 December. Alt-Stralau 13, Berlin-Friedrichshain. 4th floor, flat 407.\n\n" +
            "A storm surge has pushed up the Elbe and the Havel. Since noon the Spree has been rising faster than any gauge can follow. " +
            "The water is already running over Markgrafendamm, the only strip of land that joins the Stralau peninsula to the rest of Berlin. " +
            "The fire brigade gives it a quarter of an hour before it breaks, and then Stralau is an island.\n\n" +
            "The radio says the real wave is still coming. It will reach Stralau in thirty minutes, and after that it will flood the whole city.\n\n" +
            "Marcus and Avgu are at home. The power is out. There are boats at the jetties along the shore, but a boat is no use without its key. " +
            "And the house is full of neighbours: families, kids, dogs, old people who won't leave on their own.";

        /// <summary>The emergency broadcast on the radio while you choose your character: (voice profile, text).</summary>
        public static readonly (string voice, string text)[] IntroBroadcast =
        {
            ("radio_de", "Achtung, Achtung! Hier spricht die Berliner Feuerwehr. Dies ist eine amtliche Gefahrenmeldung."),
            ("radio", "This is an official emergency warning for Berlin. A storm surge is moving up the Spree from Spandau. " +
                      "The land link to Stralau at Markgrafendamm is about to give way. It may hold for another quarter of an hour, but do not count on it. " +
                      "In about thirty minutes a flood wave will reach Friedrichshain, Treptow and the Stralau peninsula. " +
                      "Leave cellars and underground car parks now. " +
                      "If you have access to a boat, go to the water, and take your neighbours with you."),
            ("radio", "I repeat: in about thirty minutes, a flood wave will reach Stralau. This is not a drill."),
        };

        public static readonly (float time, string text)[] Radio =
        {
            (16f,  "RADIO: \"Markgrafendamm is under water up to the kerbs. The strip to Stralau will not hold for long. Do not get caught on it.\""),
            (30f,  "RADIO: \"THW rescue vessels are gathering on the Spree east of Insel der Jugend. Anyone with access to a boat should head there, and take your neighbours.\""),
            (300f, "RADIO: \"...water has entered the U-Bahn at Schlesisches Tor. Elsenbrücke is closed...\""),
            (600f, "RADIO: \"Twenty minutes. Underground car parks along the Spree are flooding. Stay out of basements.\""),
            (780f, "RADIO: \"Markgrafendamm is breaking up! Anyone on the strip by the EDEKA: get off it now, to either side!\""),
            (930f, "RADIO: \"The land link to Stralau is gone. The water is pouring through from the Spree into the Rummelsburger See. The current is deadly.\""),
            (960f, "RADIO: \"Fourteen minutes. The THW ship at the Spree bend is still taking people on board.\""),
            (1200f,"RADIO: \"Ten minutes. The wave has passed Charlottenburg. Water levels in Mitte are rising by the minute.\""),
            (1500f,"RADIO: \"Five minutes. If you can hear this and you are still on Stralau... get on the water now.\""),
            (1680f,"RADIO: \"Two minutes. The wave is visible from the Oberbaumbrücke. God help us.\""),
        };

        public const string Voicemail =
            "VOICEMAIL - Jonas Krüger (DG, flat 128), 12:58\n\n" +
            "\"Hey you two, it's Jonas from upstairs. I'm stuck in Hamburg, every train is cancelled. Are you watching the news?\n\n" +
            "If you're still in Stralau, take my boat, the SPREEPERLE. She's at the little jetty east of number 15.\n\n" +
            "Gordon has a spare key to my flat, you know, the caretaker. He's probably down in the Keller of number 13 with his pumps, he always is when the Spree is this high. I left a note in the flat telling you where the boat key is. " +
            "And take Frau Schulz with you, she won't go on her own. Hurry up.\"";

        public const string FridgeNote =
            "A note on your fridge, in Jonas' handwriting:\n\n" +
            "\"Thanks for watering the plants! Whenever you want to take the SPREEPERLE out on the Rummelsburger Bucht, just say. — J., DG 128\"";

        public const string CouplePhoto =
            "A framed photo of the two of you: Marcus in his yellow Brazil shirt on Copacabana, Avgu laughing next to him in an oversized Kanye tee, sunglasses pushed up into her hair. " +
            "Next to it, a second one from the beach in Tel Aviv.\n\nYou are taking these with you.";

        public const string KruegerLetter =
            "A note on Jonas Krüger's desk:\n\n" +
            "\"If you're reading this, Gordon gave you the spare key. Good.\n\n" +
            "I never leave the boat key in the flat. It's locked in the red metal box in my cellar cage, Nr. 128, in the Keller of no. 13 (-1).\n\n" +
            "Padlock code = the last two digits of my PARKING SPACE in the Tiefgarage (-2, I'm on the upper platform of one of those Doppelparker lifts), " +
            "then the last two digits of the year the SPREEPERLE was built.\n\n" +
            "Don't hang around in the garage. It's the first place to flood.\"";

        public const string BoatPhoto =
            "A framed photo of a white motorboat at the Stralau jetty. Engraved on the brass plate:\n\n" +
            "\"SPREEPERLE · built 1987 · Berlin\"";

        public const string ParkingSign =
            "A small enamel sign on the Doppelparker platform: \"Stellplatz 171 · J. Krüger\". His old blue estate car sits up there on the upper platform.";

        public const string BoatBox =
            "Inside the box: a floating key fob that says SPREEPERLE, a life jacket and a soggy tide table.\n\n" +
            "Now get everyone to the jetty east of no. 15.";

        public const string OwnCage =
            "Your own cage, 121. Bikes, the Christmas decorations, a box marked \"Avgu - books\" and a box marked \"Marcus - futebol\". None of it matters now.";

        public const string ElevatorSign = "\"NOTSTROMBETRIEB · emergency power\": the lift runs on the building's battery while the power is out. " +
            "Below it, in marker: \"NOT in case of flooding!!\" It won't go down into a flooded Keller.";

        public const string KarlMarx =
            "KARL-MARX-ERINNERUNGSSTÄTTE\n\n" +
            "In the summer of 1837 a nineteen-year-old law student came to the fishing village of Stralau to get over an illness. " +
            "Here, in a fisherman's house, Karl Marx read Hegel from beginning to end, and wrote to his father in Trier that he had \"come over\" to the philosophy he had laughed at.\n\n" +
            "The two steel slabs were put up in 1964 by the architect Hans Kies. The water is already lapping at the stones.";

        public const string Dorfkirche =
            "DORFKIRCHE STRALAU\n\n" +
            "Built 1459–1464 of fieldstone and brick, it is one of the oldest village churches in Berlin. It has seen the fishing village become a factory town, then a wall-side wasteland, then glass flats.\n\n" +
            "Inside, candles burn in front of the altar. Somebody is ringing the storm bell by hand, the way they did when the ice broke on the Spree.";

        /// <summary>What the S-Bahn's loudspeakers call out as the trains roll over Stralau without stopping.</summary>
        public static readonly string[] SBahn =
        {
            "Achtung, Achtung! Dies ist eine Durchsage der S-Bahn Berlin. Hochwasser! Verlassen Sie sofort die Ufer der Spree!",
            "Attention please! Flood warning! Leave Stralau and the banks of the Spree immediately. Go to higher ground. Do not wait!",
            "Letzte Züge in Richtung Ostkreuz. Bitte nicht mehr einsteigen am Treptower Park. Retten Sie sich!",
        };

        public const string ObjectiveStart = "Listen to the radio, then talk to {0} about what to do.";
        public const string ObjectiveSchulz = "Ask Frau Schulz in flat 401 (same floor, by the stairs) about Jonas Krüger and his boat.";
        public const string ObjectiveGordon = "Find Gordon the caretaker in the Keller of Alt-Stralau 13 (-1), at the far end of the corridor by the pumps. He has Jonas' spare key.";
        public const string ObjectiveFlat128 = "Search Jonas Krüger's flat 128 (Alt-Stralau 13, DG, top floor, end of the corridor).";
        public const string ObjectiveJetty = "Take the boat key to the SPREEPERLE at the jetty east of Alt-Stralau 15. Bring as many neighbours as you can: they board if they are close to you.";

        /// <summary>How you got away, when it wasn't the SPREEPERLE (set by Gameplay/HideoutCast.cs); null: the boat story.</summary>
        public static string EscapeText;

        public static string Win(int saved, int total, int dogs, bool partner, string partnerName) =>
            (EscapeText ?? "The SPREEPERLE pulls in alongside the THW ship. Hands reach down and haul everyone on board.\n\n" +
            "Behind you a grey wall of water fills the Spree from bank to bank. It rolls over Stralau and over the Treptowers, and the ship rises with it.\n\n") +
            (partner ? $"{partnerName} is next to you, soaked and shaking and alive. " : $"{partnerName} is not with you. You will look for that face on every rescue list for weeks. ") +
            $"Neighbours saved: {saved} of {total}" + (dogs > 0 ? $", plus {dogs} dog{(dogs > 1 ? "s" : "")}." : ".");
    }
}
