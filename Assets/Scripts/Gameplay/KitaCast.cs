using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// Kita Seemöwe, Glasbläserallee 7 (World/Shops.cs draws the group room). The last six children are still there
    /// with their Erzieherin, Frau Jansen: their parents are stuck on the other side of the closed Markgrafendamm. She
    /// keeps them busy so nobody is scared, and she won't walk six little ones into a flood.
    ///
    /// Play with every one of them (hide-and-seek with Lotta, Ben's block tower, Aylin's soup, a horsey ride for Noah,
    /// Mila's seagull book, the water for Jonas' drawing) and they tell you their secret: the Kita has a real boat, the
    /// big red canoe SEEMÖWE they paddle on the Rummelsburger See in summer, tied up at Flaschenkai behind the DB house,
    /// and its key hangs from the beak of the wooden seagull on the shelf. Take the key, tell Frau Jansen, and the
    /// children lead the way to the water; all eight of you paddle out to the rescue ship. None of it is on the map.
    /// </summary>
    public static class KitaCast
    {
        public const string SecretFlag = "kita_secret", CanoeFlag = "kita_canoe";
        public static readonly List<Npc> Children = new List<Npc>();
        public static readonly HashSet<string> Played = new HashSet<string>();
        public static Npc Jansen;
        public static Boat Canoe;
        public static Interactable Seagull;
        public static bool Leaving;
        static Transform root;

        static GameManager GM => GameManager.I;

        public static bool AllPlayed => Children.Count > 0 && Played.Count >= Children.Count;

        // what everyone says (also read by the voice-line dump)
        const string JansenHello = "Hello? Are you somebody's mum or dad? ...No. These six are the last ones. Their parents are stuck on the other side, Markgrafendamm is closed. I'm keeping them busy so nobody gets scared. Would you play with them a little? They love visitors.";
        const string JansenStay = "I know. But six little ones, no car, the bridges closed: where would I take them? Here they are warm and calm. I will not walk them into a flood.";
        const string JansenSecret = "They told you about the SEEMÖWE? Of course they did, they tell everybody everything. ...You're right. Eight seats, the life jackets are under the benches. Kinder! Jackets on, we're going on a canoe trip! Two by two, hold hands. Lotta, you show the way.";
        const string JansenNeedKey = "The canoe? It's chained. The key is... oh, they'll know. They always know where everything is.";
        const string JansenComing = "We're right behind you. Lotta, not so fast!";
        const string SecretLotta = "You played with ALL of us! Now you get the secret. Shhh. Our Kita has a real boat! The big red canoe, the SEEMÖWE. In summer we paddle on the lake with Frau Jansen, everybody in a life jacket. It's at the water behind the big DB house, at Flaschenkai. And the key hangs in the seagull's beak, up on the shelf! Come, we show you!";
        const string LeadLine = "This way! Down Glasbläserallee to the water! Hold hands!";

        static readonly (string key, string name, string title, string voice, string hello, string ask, string play, string happy)[] Kids =
        {
            ("lotta", "Lotta", "Lotta, 5 · Kita Seemöwe", "kid_2",
                "Psst! I'm hiding! ...Oh. You found me already. Do you want to play hide-and-seek?",
                "Let's play hide-and-seek, Lotta. I'll count.",
                "Yes! Eins, zwei, drei... count to twenty! ...Found me! Under the Hochebene, I always hide here. Again, again!",
                "You're good at finding. Nobody finds me, only Frau Jansen."),
            ("ben", "Ben", "Ben, 4 · Kita Seemöwe", "kid_1",
                "Look my tower! It's the Fernsehturm! It's bigger than me!",
                "Can I help you with the tower, Ben?",
                "You put the red one on top. Carefully... carefully... CRASH! Hahaha! Again! We build it again!",
                "We built the biggest tower in the whole Kita. You and me."),
            ("aylin", "Aylin", "Aylin, 5 · Kita Seemöwe", "kid_3",
                "Do you want soup? It's seagull soup. No, it's tomato. Sit down, please.",
                "I'd love some soup, chef.",
                "Here. Blow, it's hot. ...Is it good? You have to say it's the best soup in Berlin. ...Yes! Nine euros, please. I'm joking, it's free.",
                "You ate all of it. Tomorrow I make pancakes."),
            ("noah", "Noah", "Noah, 3 · Kita Seemöwe", "finn",
                "Horsey! Horsey! You be the horsey!",
                "Come on, climb on: horsey ride!",
                "Hüa! Faster! Faster! Round the rug! To the boat! ...Again! Again!",
                "You're the best horsey. Better than Papa."),
            ("mila", "Mila", "Mila, 4 · Kita Seemöwe", "leonie",
                "Will you read me the book? The one with the seagull. I can't read yet. Only the pictures.",
                "Let's read your seagull book together, Mila.",
                "The little seagull flies over the big water, and she is not scared, because all her friends fly with her. ...The end. Like us!",
                "I'm not scared. I have friends. Like the seagull."),
            ("jonas", "Jonas", "Jonas, 5 · Kita Seemöwe", "kid_1",
                "I'm drawing a boat. But I can't do the water. Can you draw the water?",
                "I'll draw the water for your boat, Jonas.",
                "Blue, blue, more blue! Now it's the lake. And that's our canoe, it's red, and that's me in it. You can be in it too.",
                "I'm giving the drawing to Mama when she comes."),
        };

        public static void Build(WorldBuilder world, Transform parent)
        {
            Children.Clear(); Played.Clear(); Jansen = null; Canoe = null; Seagull = null; Leaving = false;
            if (Shops.KitaSpots.Count == 0) return;
            root = new GameObject("Kita Seemöwe people").transform;
            root.SetParent(parent, false);
            var light = new Color(0.93f, 0.8f, 0.7f); var tan = new Color(0.78f, 0.6f, 0.45f); var dark = new Color(0.45f, 0.32f, 0.22f);
            Look Kid(float h, Color skin, Hair hair, Color hairC, Color top, Color pants) => new Look
            {
                Height = h, Child = true, Build = 0.85f, Skin = skin, Hair = hair, HairColor = hairC, Top = top, Pants = pants,
                Shoes = new Color(0.95f, 0.4f, 0.3f), ChunkyShoes = true,
            };
            var looks = new Dictionary<string, Look>
            {
                ["lotta"] = Kid(1.1f, light, Hair.Ponytail, new Color(0.85f, 0.68f, 0.35f), new Color(0.95f, 0.45f, 0.6f), new Color(0.25f, 0.3f, 0.55f)),
                ["ben"] = Kid(1.02f, light, Hair.Short, new Color(0.45f, 0.28f, 0.15f), new Color(0.2f, 0.55f, 0.9f), new Color(0.3f, 0.3f, 0.32f)),
                ["aylin"] = Kid(1.1f, tan, Hair.Long, new Color(0.08f, 0.06f, 0.05f), new Color(0.98f, 0.8f, 0.2f), new Color(0.55f, 0.2f, 0.5f)),
                ["noah"] = Kid(0.95f, dark, Hair.Curly, new Color(0.05f, 0.04f, 0.04f), new Color(0.3f, 0.75f, 0.35f), new Color(0.2f, 0.25f, 0.45f)),
                ["mila"] = Kid(1.0f, light, Hair.BigCurls, new Color(0.6f, 0.3f, 0.12f), new Color(0.65f, 0.35f, 0.8f), new Color(0.9f, 0.9f, 0.88f)),
                ["jonas"] = Kid(1.12f, tan, Hair.Fringe, new Color(0.2f, 0.13f, 0.08f), new Color(0.95f, 0.5f, 0.15f), new Color(0.2f, 0.22f, 0.3f)),
            };
            foreach (var k in Kids)
            {
                if (!Shops.KitaSpots.TryGetValue(k.key, out var at)) continue;
                var n = Npc.Create(k.name, k.title, looks[k.key], at.pos, at.yaw, root);
                n.Rescuable = false;
                n.Voice = k.voice;
                string key = k.key, name = k.name, happy = k.happy, hello = k.hello;
                n.Greeting = () => Leaving ? (key == "lotta" ? LeadLine : "We're going in the canoe! With life jackets!")
                    : AllPlayed ? (key == "lotta" ? SecretLotta : "Lotta tells the secret! Lotta, tell!")
                    : Played.Contains(key) ? happy : hello;
                n.Options.Add(new DialogueOption(k.ask, () => k.play, () => Play(key, name), () => !Played.Contains(key) && !Leaving, false, true));
                if (k.key == "lotta")
                    n.Options.Add(new DialogueOption("What's the secret, Lotta?", () => SecretLotta, () => { if (!GM.Is(SecretFlag)) { GM.Flag(SecretFlag); GM.Toast("The key is in the wooden seagull's beak, on the shelf at the back.", 5f); } },
                        () => AllPlayed && !Leaving, false, true));
                Children.Add(n);
            }

            // Frau Jansen, the Erzieherin
            if (Shops.KitaSpots.TryGetValue("educator", out var ea))
            {
                Jansen = Npc.Create("Frau Jansen", "Sabine Jansen · Erzieherin, Kita Seemöwe · waiting for the parents", new Look
                {
                    Height = 1.67f, Build = 0.95f, Skin = new Color(0.9f, 0.76f, 0.66f), Hair = Hair.Bun, HairColor = new Color(0.55f, 0.4f, 0.25f),
                    Top = new Color(0.35f, 0.6f, 0.6f), Pants = new Color(0.22f, 0.24f, 0.32f), Glasses = true,
                }, ea.pos, ea.yaw, root);
                Jansen.Rescuable = false;
                Jansen.Voice = "jansen";
                Jansen.Greeting = () => Leaving ? JansenComing : JansenHello;
                Jansen.Options.Add(new DialogueOption("The water is coming. You have to get out of here.", () => JansenStay, null, () => !Leaving, true));
                Jansen.Options.Add(new DialogueOption("The children told me about the canoe. Let's go, all of you.", () => GM.Is(CanoeFlag) ? JansenSecret : JansenNeedKey,
                    () => { if (GM.Is(CanoeFlag)) Leave(); }, () => GM.Is(SecretFlag) && !Leaving, false, true));
            }

            // the key in the seagull's beak
            var spot = new GameObject("Kita seagull");
            spot.transform.SetParent(root, false);
            spot.transform.position = Shops.KitaSeagull;
            var bc = spot.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1.2f, 0.9f, 0.6f);
            Seagull = spot.AddComponent<Interactable>();
            Seagull.Prompt = () => GM.Is(CanoeFlag) ? "The Kita's wooden seagull" : GM.Is(SecretFlag) ? "Take the key from the seagull's beak" : "The Kita's wooden seagull";
            Seagull.OnUse = () =>
            {
                if (GM.Is(CanoeFlag)) { GM.Toast("The seagull looks out over the room. Its beak is empty now."); return; }
                if (!GM.Is(SecretFlag)) { GM.Toast("A big wooden seagull the children painted. Something small glints in its beak, up where little hands can't reach."); return; }
                GM.Flag(CanoeFlag);
                GM.Give("kitakey", "Kita canoe key");
                Audio.Sfx.Play(Audio.Sfx.Creak, spot.transform.position, 0.4f);
                GM.Toast("A little brass key on a red ribbon: \"SEEMÖWE\". Now tell Frau Jansen.", 5f);
            };

            Canoe = BuildCanoe(world, parent);
            root.gameObject.AddComponent<KitaRunner>();
            Debug.Log($"[kita] {Children.Count} children and {(Jansen != null ? "Frau Jansen" : "no educator")} in Kita Seemöwe, canoe at {(Canoe != null ? Canoe.transform.position.ToString() : "-")}");
        }

        static void Play(string key, string name)
        {
            if (!Played.Add(key)) return;
            GM.Toast(Played.Count < Children.Count ? $"You played with {name} ({Played.Count} of {Children.Count})" : $"You played with {name}. That's all six! The children are whispering...", 4f);
        }

        /// <summary>Everyone in the Kita comes with you; the children show you the way to the canoe.</summary>
        public static void Leave()
        {
            if (Leaving) return;
            Leaving = true;
            int joined = 0;
            foreach (var n in Children) { n.Rescuable = true; n.Follow(); joined++; }
            if (Jansen != null) { Jansen.Rescuable = true; Jansen.Follow(); joined++; }
            GM.TotalNeighbours += joined;
            if (Canoe != null) GM.SetObjective("The children lead you to the Kita's canoe SEEMÖWE at Flaschenkai, behind the DB house.", Canoe.transform.position, "SEEMÖWE");
            GM.Toast("Lotta: \"" + LeadLine + "\"", 5f);
        }

        /// <summary>
        /// A Großcanadier, the big open canoe kitas and schools paddle in: 7.4 m of red GRP, wooden gunwales, five thwart
        /// benches, a spare paddle under each, the name on the bow. It lies in the water at Flaschenkai, chained to a post.
        /// </summary>
        static Boat BuildCanoe(WorldBuilder world, Transform parent)
        {
            Vector2 near = new Vector2(-10f, 545f);
            Vector2 best = near; bool found = false;
            for (float r = 0; r < 120f && !found; r += 1.5f)
                for (int k = 0; k < 48 && !found; k++)
                {
                    float a = k * Mathf.PI * 2f / 48f;
                    var q = near + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (world.GroundAt(q.x, q.y) < -0.8f) { best = q; found = true; }
                }
            if (!found) return null;
            float gx = world.GroundAt(best.x + 2f, best.y) - world.GroundAt(best.x - 2f, best.y);
            float gz = world.GroundAt(best.x, best.y + 2f) - world.GroundAt(best.x, best.y - 2f);
            Vector2 downhill = new Vector2(-gx, -gz).normalized;
            if (downhill.sqrMagnitude < 0.5f) downhill = Vector2.right;
            best += downhill * 2.2f;
            Vector2 along = new Vector2(-downhill.y, downhill.x);

            var go = new GameObject("Kita canoe SEEMÖWE");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(best.x, 0.05f, best.y);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(along.x, 0, along.y));
            var mb = new MeshBuilder();
            var red = Mats.Colored(new Color(0.82f, 0.12f, 0.1f), 0.55f);
            var inside = Mats.Colored(new Color(0.9f, 0.88f, 0.82f), 0.3f);
            var wood = Mats.Colored(new Color(0.6f, 0.44f, 0.28f), 0.3f);
            const float L = 7.4f, B = 1.25f;
            // the hull: a flat bottom, sides flaring a little, pointed ends
            int seg = 14;
            for (int i = 0; i < seg; i++)
            {
                float z0 = -L / 2 + L * i / seg, z1 = -L / 2 + L * (i + 1) / seg;
                float w0 = B / 2 * Mathf.Sqrt(Mathf.Max(0.02f, 1f - Mathf.Pow(z0 / (L / 2), 2))), w1 = B / 2 * Mathf.Sqrt(Mathf.Max(0.02f, 1f - Mathf.Pow(z1 / (L / 2), 2)));
                float b0 = w0 * 0.75f, b1 = w1 * 0.75f;
                float t0 = 0.42f + Mathf.Pow(Mathf.Abs(z0) / (L / 2), 4) * 0.2f, t1 = 0.42f + Mathf.Pow(Mathf.Abs(z1) / (L / 2), 4) * 0.2f;
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 qa = new Vector3(sx * b0, -0.15f, z0), qb = new Vector3(sx * b1, -0.15f, z1), qc = new Vector3(sx * w1, t1, z1), qd = new Vector3(sx * w0, t0, z0);
                    if (sx > 0) { mb.Quad(red, qa, qd, qc, qb, 0.5f); mb.Quad(inside, qa + new Vector3(-0.03f, 0.03f, 0), qb + new Vector3(-0.03f, 0.03f, 0), qc + new Vector3(-0.03f, 0, 0), qd + new Vector3(-0.03f, 0, 0), 0.5f); }
                    else { mb.Quad(red, qa, qb, qc, qd, 0.5f); mb.Quad(inside, qa + new Vector3(0.03f, 0.03f, 0), qd + new Vector3(0.03f, 0, 0), qc + new Vector3(0.03f, 0, 0), qb + new Vector3(0.03f, 0.03f, 0), 0.5f); }
                    mb.Box(wood, new Vector3(Mathf.Min(sx * w0, sx * (w0 - 0.05f)), t0 - 0.02f, z0), new Vector3(Mathf.Max(sx * w0, sx * (w0 - 0.05f)), t0 + 0.03f, z1));
                }
                mb.Quad(red, new Vector3(-b0, -0.15f, z0), new Vector3(b0, -0.15f, z0), new Vector3(b1, -0.15f, z1), new Vector3(-b1, -0.15f, z1), 0.5f);
                mb.Quad(inside, new Vector3(-b0, -0.12f, z0), new Vector3(-b1, -0.12f, z1), new Vector3(b1, -0.12f, z1), new Vector3(b0, -0.12f, z0), 0.5f);
            }
            var seatZ = new[] { -2.6f, -1.3f, 0f, 1.3f, 2.5f };
            foreach (float z in seatZ)
            {
                float hw = B / 2 * Mathf.Sqrt(1f - Mathf.Pow(z / (L / 2), 2)) - 0.04f;
                mb.Box(wood, new Vector3(-hw, 0.18f, z - 0.12f), new Vector3(hw, 0.23f, z + 0.12f));
                mb.Box(Mats.Colored(new Color(0.95f, 0.55f, 0.1f), 0.4f), new Vector3(-0.2f, -0.12f, z + 0.18f), new Vector3(0.2f, 0.02f, z + 0.42f));   // a life jacket
            }
            var hull = mb.Build("Hull", go.transform, true);
            Boat.AddLabel(go.transform, "SEEMÖWE", new Vector3(B / 2 * 0.62f + 0.03f, 0.25f, 1.9f), Quaternion.Euler(0, -90, 0), 0.02f, Color.white);
            Boat.AddLabel(go.transform, "SEEMÖWE", new Vector3(-B / 2 * 0.62f - 0.03f, 0.25f, 1.9f), Quaternion.Euler(0, 90, 0), 0.02f, Color.white);

            // the post on the bank and the chain, until you have the key
            Vector2 post = best - downhill * 3.2f + along * 2.5f;
            float py = world.GroundAt(post.x, post.y);
            var pm = new MeshBuilder();
            pm.Box(wood, new Vector3(post.x - 0.1f, py - 0.5f, post.y - 0.1f), new Vector3(post.x + 0.1f, py + 0.9f, post.y + 0.1f));
            pm.Build("Kita canoe post", parent, true);
            var cm = new MeshBuilder();
            Vector3 bow = new Vector3(0, 0.55f, L / 2 - 0.2f);
            Vector3 toPost = go.transform.InverseTransformPoint(new Vector3(post.x, py + 0.6f, post.y));
            int links = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(bow, toPost) / 0.1f));
            for (int i = 0; i < links; i++)
            {
                Vector3 p = Vector3.Lerp(bow, toPost, (i + 0.5f) / links) + Vector3.down * Mathf.Sin((i + 0.5f) / links * Mathf.PI) * 0.35f;
                cm.Box(Mats.Metal, p - Vector3.one * 0.025f, p + Vector3.one * 0.025f);
            }
            var chain = cm.Build("Chain", go.transform, false);
            chain.isStatic = false;

            var seatGo = new GameObject("Seat");
            seatGo.transform.SetParent(go.transform, false);
            seatGo.transform.localPosition = new Vector3(0, 0.23f, -2.6f);
            var b = Boat.Custom(go, hull, seatGo.transform, "SEEMÖWE", CanoeFlag, 6.5f, true, world);
            var seats = new List<Vector3>();
            foreach (float z in new[] { -1.3f, 0f, 1.3f, 2.5f })
                foreach (float x in new[] { -0.28f, 0.28f }) seats.Add(new Vector3(x, 0.23f, z));
            seats.Add(new Vector3(0.3f, 0.23f, -2.6f));
            seats.Add(new Vector3(0f, -0.1f, 0.65f));
            b.Seats = seats;
            b.LockedPrompt = "A big red canoe, SEEMÖWE, chained to a post";
            b.LockedText = "A padlock on the chain, a little one, with a red ribbon tied to it. Whoever owns this canoe has the key.";
            b.ReadyPrompt = "Paddle the Kita canoe SEEMÖWE";
            b.BoardText = "The little brass key fits. The chain drops into the water, life jackets on, everybody sits down, and the SEEMÖWE glides out onto the Rummelsburger See. Eight paddles, all splashing at once.";
            go.AddComponent<KitaChain>().Init(chain);
            return b;
        }

        /// <summary>
        /// The Kita from the start: the way in through the fence gate and the glass door is clear, the secret and Frau Jansen's
        /// "let's go" are hidden until you have played with all six, the seagull gives the key only after the secret, and then
        /// all seven come with you and the canoe (afloat, at the bank) is unlocked.
        /// </summary>
        public static System.Collections.IEnumerator Test(string dir, GameManager gm)
        {
            var log = new System.Text.StringBuilder();
            var shop = Shops.Find("Kita Seemöwe");
            int ok = 0, total = 0;
            void Check(string what, bool pass) { total++; if (pass) ok++; log.AppendLine($"{what} -> {(pass ? "OK" : "FAIL")}"); }
            Check($"kita room: {(shop != null && !float.IsNaN(shop.floorY) ? $"{shop.width:0.0} x {shop.depth:0.0} m, floor {shop.floorY:0.00}" : "missing")}, {Children.Count} children, educator {(Jansen != null)}", shop != null && Children.Count == 6 && Jansen != null);
            if (shop == null || Children.Count == 0 || Jansen == null) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "kita_test.txt"), log.ToString()); yield break; }

            // the way in: from the street, through the gate, the door, 3 m into the room
            {
                Vector3 from = shop.P(0f, 0.35f, -10f), to = shop.P(0f, 0.35f, 3f);
                float len = Vector3.Distance(from, to);
                Vector3 dirIn = (to - from) / len;
                string blocker = "-";
                foreach (var h in Physics.CapsuleCastAll(from, from + Vector3.up * 1.2f, 0.3f, dirIn, len, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<Npc>() != null || h.collider.GetComponentInParent<Stralau.Player.PlayerController>() != null || h.collider.attachedRigidbody != null) continue;
                    if (h.point.y < Mathf.Min(from.y, to.y) - 0.05f) continue;
                    blocker = $"{h.collider.name} at {h.distance:0.0} m"; break;
                }
                Check($"walk in through the gate and the door: blocked by {blocker}", blocker == "-");
            }

            var lottaSecret = Children[0].Options.Find(o => o.Text.StartsWith("What's the secret"));
            var go = Jansen.Options.Find(o => o.Text.StartsWith("The children told me"));
            bool hidden = lottaSecret != null && !lottaSecret.Show() && go != null && !go.Show() && !gm.Is(SecretFlag);
            Seagull.OnUse();
            bool noEarlyKey = !gm.Is(CanoeFlag);
            Check($"before playing: secret hidden {hidden}, no key from the seagull {noEarlyKey}", hidden && noEarlyKey);

            int played = 0;
            foreach (var n in Children)
            {
                var o = n.Options.Find(x => x.End && x.Do != null && x.Show() && !x.Text.StartsWith("What's"));
                if (o == null) continue;
                o.Reply(); o.Do(); played++;
                yield return null;
            }
            string happy = Children[1].Greeting();
            Check($"played with {played} of {Children.Count} (Ben now says \"{happy.Substring(0, Mathf.Min(40, happy.Length))}...\")", played == 6 && AllPlayed);

            bool secretShown = lottaSecret != null && lottaSecret.Show();
            if (secretShown) lottaSecret.Do();
            Seagull.OnUse();
            Check($"the secret told {gm.Is(SecretFlag)}, the key from the seagull {gm.Is(CanoeFlag)}", secretShown && gm.Is(SecretFlag) && gm.Is(CanoeFlag) && gm.Has("kitakey"));

            int total0 = gm.TotalNeighbours, f0 = gm.FollowerCount;
            bool goShown = go != null && go.Show();
            if (goShown) go.Do();
            yield return new WaitForSeconds(0.3f);
            int following = 0; foreach (var n in Children) if (n.State == NpcState.Follow) following++;
            bool jansenF = Jansen.State == NpcState.Follow;
            Check($"Frau Jansen says go {goShown}: {following}/6 children and Frau Jansen {jansenF} follow, neighbours {total0} -> {gm.TotalNeighbours}, followers {f0} -> {gm.FollowerCount}", goShown && following == 6 && jansenF && gm.TotalNeighbours == total0 + 7);

            if (Canoe != null)
            {
                var cp = Canoe.transform.position;
                var wb = Object.FindFirstObjectByType<Terrain>();
                float ground = wb != null ? wb.SampleHeight(cp) + wb.transform.position.y : 0f;
                Check($"canoe SEEMÖWE at ({cp.x:0.0}, {cp.z:0.0}): water depth {-ground:0.0} m, unlocked {gm.Is(Canoe.KeyFlag)}, {Canoe.Seats.Count} seats", ground < -0.5f && gm.Is(Canoe.KeyFlag) && Canoe.Seats.Count >= 8);
            }
            else Check("canoe SEEMÖWE missing", false);

            log.AppendLine($"kita total: {ok}/{total}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "kita_test.txt"), log.ToString());
        }

        public static void WantVoiceLines()
        {
            if (Jansen != null) foreach (var t in new[] { JansenHello, JansenStay, JansenSecret, JansenNeedKey, JansenComing }) Audio.Voice.Want(Jansen.Voice, t);
            foreach (var k in Kids)
                foreach (var t in new[] { k.hello, k.play, k.happy, k.key == "lotta" ? SecretLotta : "Lotta tells the secret! Lotta, tell!", k.key == "lotta" ? LeadLine : "We're going in the canoe! With life jackets!" })
                    Audio.Voice.Want(k.voice, t);
        }
    }

    /// <summary>The children call out when they see their canoe.</summary>
    public class KitaRunner : MonoBehaviour
    {
        bool called;
        void Update()
        {
            var gm = GameManager.I;
            if (called || !KitaCast.Leaving || KitaCast.Canoe == null || gm == null || gm.Player == null) return;
            if (Vector3.Distance(gm.Player.transform.position, KitaCast.Canoe.transform.position) < 22f)
            {
                called = true;
                gm.Toast("The children: \"There! Our SEEMÖWE! The red one!\"", 4f);
            }
        }
    }

    /// <summary>The chain comes off once you have the key.</summary>
    public class KitaChain : MonoBehaviour
    {
        GameObject chain;
        public void Init(GameObject c) { chain = c; }
        void Update()
        {
            if (chain != null && chain.activeSelf && GameManager.I != null && GameManager.I.Is(KitaCast.CanoeFlag)) chain.SetActive(false);
        }
    }
}
