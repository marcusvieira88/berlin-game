namespace Stralau.Gameplay
{
    /// <summary>All narrative text in one place. Characters and events are fictional.</summary>
    public static class Story
    {
        public const string Title = "STRALAU · 30 MINUTES";

        public const string Intro =
            "Saturday afternoon, 26 December. Alt-Stralau 13, Berlin-Friedrichshain.\n\n" +
            "A storm surge has pushed up the Elbe and the Havel. Since noon the Spree has been rising faster than any gauge can follow. " +
            "Twenty minutes ago the water broke through at Markgrafendamm: the only strip of land that joins the Stralau peninsula to the rest of Berlin is gone.\n\n" +
            "The radio says the real wave is still coming. It will reach Stralau in thirty minutes, and after that it will flood the whole city.\n\n" +
            "You are on the third floor. The power is out. There are boats at the jetties along the shore, but a boat is no use without its key.";

        public static readonly (float time, string text)[] Radio =
        {
            (3f,   "RADIO: \"...Emergency broadcast for Berlin. A tidal surge is moving up the Spree from Spandau. Expected arrival in Friedrichshain-Kreuzberg and Treptow: in about thirty minutes.\""),
            (16f,  "RADIO: \"The land link to Stralau at Markgrafendamm has been washed away. Residents of Stralau: do NOT try to cross. The current is deadly.\""),
            (30f,  "RADIO: \"THW rescue vessels are gathering on the Spree east of Insel der Jugend. Anyone with access to a boat should head there.\""),
            (300f, "RADIO: \"...water has entered the U-Bahn at Schlesisches Tor. Elsenbrücke is closed...\""),
            (600f, "RADIO: \"Twenty minutes. Underground car parks along the Spree are flooding. Stay out of basements.\""),
            (900f, "RADIO: \"Fifteen minutes. The THW ship at the Spree bend is still taking people on board.\""),
            (1200f,"RADIO: \"Ten minutes. The wave has passed Charlottenburg. Water levels in Mitte are rising by the minute.\""),
            (1500f,"RADIO: \"Five minutes. If you can hear this and you are still on Stralau... get on the water now.\""),
            (1680f,"RADIO: \"Two minutes. The wave is visible from the Oberbaumbrücke. God help us.\""),
        };

        public const string Voicemail =
            "VOICEMAIL - Jonas Krüger (flat 5.1), 12:58\n\n" +
            "\"Hey, it's Jonas from upstairs. I'm stuck in Hamburg and every train is cancelled. Are you watching the news?\n\n" +
            "If you're still in Stralau, take my boat, the SPREEPERLE. She's moored at the little jetty behind our building, towards the Spree.\n\n" +
            "The caretaker keeps a spare key to my flat in the key box on the ground floor. I left a note on my desk telling you where everything is. Hurry up, mate.\"";

        public const string FridgeNote =
            "A note on your fridge, in Jonas' handwriting:\n\n" +
            "\"Thanks for watering the plants! Whenever you want to take the SPREEPERLE out on the Rummelsburger Bucht, just say. — J., 5.1\"";

        public const string KruegerLetter =
            "A note on Jonas Krüger's desk:\n\n" +
            "\"If you're reading this, you've got the spare key. Good.\n\n" +
            "I never leave the boat key in the flat. It's locked in the metal box in my cellar compartment, Nr. 9, on level -1.\n\n" +
            "Padlock code = my PARKING SPACE number in the garage (level -2), then the last two digits of the year the SPREEPERLE was built.\n\n" +
            "Don't hang around down in the garage. It's the first place to flood.\"";

        public const string BoatPhoto =
            "A framed photo of a white motorboat at the Stralau jetty. Engraved on the brass plate:\n\n" +
            "\"SPREEPERLE · built 1987 · Berlin\"";

        public const string ParkingSign = "A sign on the wall: \"Stellplatz 14 · J. Krüger\". His old blue estate car is parked under it.";

        public const string Mailboxes =
            "Mailboxes: 1.1 Weber · 1.2 Nowak · 2.1 Demir · 2.2 Schulz · 3.1 Hoffmann · 3.2 YOU · 4.1 Kaya · 4.2 Richter · 5.1 J. Krüger · 5.2 Lehmann";

        public const string ElevatorSign = "\"Aufzug außer Betrieb\": the lift is out of order. With the power gone the doors won't even move.";

        public const string NeighbourNote4 = "A note taped to the door of flat 4.1: \"We've gone to my sister's in Marzahn. Good luck. — Kaya\"";
        public const string NeighbourNote2 = "Someone has written on the door of 2.2 in marker: \"ROOF?? → no helicopters. Go to the water.\"";

        public const string Win =
            "The SPREEPERLE pulls in alongside the THW ship. Hands grab your jacket and haul you on board.\n\n" +
            "Behind you a grey wall of water fills the Spree from bank to bank. It rolls over Stralau and over the Treptowers, and the ship rises with it.\n\n" +
            "You made it.";
    }
}
