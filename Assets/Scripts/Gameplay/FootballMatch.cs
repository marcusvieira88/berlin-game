using System.Collections;
using System.Text;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>Capture views and the automated check of the football challenge (the match itself is in Football.cs).</summary>
    public static class FootballMatch
    {
        public static IEnumerator Shots(System.Func<string, Vector3, Vector3, float, IEnumerator> shot)
        {
            var fb = Football.I;
            if (fb == null) yield break;
            fb.TestResetChallenge();
            fb.StartChallenge();
            yield return new WaitForSeconds(2.5f);
            float hl = Sportplatz.HalfLength, hw = Sportplatz.HalfWidth;
            yield return shot("92a_football_match", Sportplatz.ToWorld(-hl * 0.35f, -hw - 6f) + Vector3.up * 7f, Sportplatz.ToWorld(hl * 0.25f, 0f) + Vector3.up * 1f, 300f);
            // the ball in the back of the net, seen from the corner of the box
            fb.TestKeeperAsleep = true;
            fb.TestPlaceBall(Sportplatz.ToWorld(hl + 1.2f, 2.2f) + Vector3.up * 0.15f);
            yield return null;
            yield return shot("92b_football_goal", Sportplatz.ToWorld(hl - 6f, -Sportplatz.GoalHalfWidth - 5f) + Vector3.up * 1.7f, Sportplatz.ToWorld(hl + 0.6f, 0.5f) + Vector3.up * 0.9f, 300f);
            fb.TestKeeperAsleep = false;
            fb.TestResetChallenge();
            fb.TestPlaceBall(Sportplatz.ToWorld(0, 0) + Vector3.up * 0.5f);
        }

        /// <summary>
        /// Plays the challenge twice: first the kids score three (they stay and won't talk to you nicely), then you score
        /// three with real shots past Ole (the kids and their parents follow you and count as neighbours).
        /// </summary>
        public static IEnumerator Test(string dir, GameManager gm)
        {
            var log = new StringBuilder();
            var fb = Football.I;
            if (fb == null) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "football_test.txt"), "no Sportplatz -> FAIL\n"); yield break; }
            var pc = gm.Player;
            var cc = pc.GetComponent<CharacterController>();
            if (pc.InBoat) pc.ExitBoat(Sportplatz.ToWorld(0, -Sportplatz.HalfWidth - 3f), 0f);
            pc.Rescued = false;
            Npc finn = null; foreach (var k in fb.Kids) { finn = k; break; }
            // the match is offered by the parents on the bench, not by the kids
            Npc mum = fb.Parents.Count > 0 ? fb.Parents[0] : null, dad = fb.Parents.Count > 1 ? fb.Parents[1] : null;
            var offer = mum != null ? mum.Options.Find(o => o.Text.StartsWith("Can I play a match")) : null;
            var offer2 = dad != null ? dad.Options.Find(o => o.Text.StartsWith("Can I play a match")) : null;
            bool kidsOffer = finn != null && finn.Options.Exists(o => o.Text.StartsWith("A match"));
            int okCount = 0;

            // 1) a lost match
            fb.TestResetChallenge();
            bool offered = offer != null && offer.Show() && offer2 != null && offer2.Show() && !kidsOffer;
            if (offered) offer.Do(); else fb.StartChallenge();
            bool running = fb.Challenge && offer != null && !offer.Show();
            for (int i = 0; i < Football.FirstTo; i++) { fb.TestGoal(1); yield return null; }
            yield return new WaitForSeconds(0.3f);
            int followingLost = 0; foreach (var k in fb.Kids) if (k.State == NpcState.Follow) followingLost++;
            string grumpy = finn != null ? finn.Greeting() : "";
            bool okLost = offered && running && fb.ChallengeDone && !fb.PlayerWon && followingLost == 0 && grumpy.Contains("don't like") && offer != null && !offer.Show();
            log.AppendLine($"asked the parents: {mum?.Name} offers {offer != null}, {dad?.Name} offers {offer2 != null}, kids no longer offer {!kidsOffer}");
            log.AppendLine($"lost match: offered {offered}, running {running}, kids won {fb.ChallengeDone && !fb.PlayerWon}, kids following {followingLost}, Finn: \"{grumpy}\", no rematch {offer != null && !offer.Show()} -> {(okLost ? "OK" : "FAIL")}");
            if (okLost) okCount++;

            // 2) a won match: three real shots past the keeper into the far corner
            fb.TestResetChallenge();
            int total0 = gm.TotalNeighbours, followers0 = gm.FollowerCount;
            fb.StartChallenge();
            yield return new WaitForSeconds(0.5f);
            float hl = Sportplatz.HalfLength;
            int shots = 0;
            for (int g = 0; g < 8 && !fb.ChallengeDone; g++)
            {
                float side = g % 2 == 0 ? 1f : -1f;
                var ballAt = Sportplatz.ToWorld(hl - 9f, side * 2.5f) + Vector3.up * 0.12f;
                var target = Sportplatz.ToWorld(hl + 0.5f, -side * (Sportplatz.GoalHalfWidth - 0.9f));
                var dir2 = target - ballAt; dir2.y = 0; dir2.Normalize();
                pc.enabled = false; cc.enabled = false;
                var stand = ballAt - dir2 * 0.9f; stand.y = Sportplatz.Y + 0.05f;
                pc.transform.position = stand; Physics.SyncTransforms();
                cc.enabled = true; pc.enabled = true;
                pc.Face(Mathf.Atan2(dir2.x, dir2.z) * Mathf.Rad2Deg);
                yield return null; yield return null;
                int before = fb.Score[0];
                fb.TestPlaceBall(ballAt);
                fb.TestShoot();
                shots++;
                for (float t = 0; t < 2.5f && fb.Score[0] == before && !fb.ChallengeDone; t += Time.deltaTime) yield return null;
                yield return new WaitForSeconds(0.2f);
            }
            yield return new WaitForSeconds(1.0f);
            int following = 0, parents = 0;
            foreach (var k in fb.Kids) if (k.State == NpcState.Follow) following++;
            foreach (var p in fb.Parents) if (p.State == NpcState.Follow) parents++;
            bool okWon = fb.ChallengeDone && fb.PlayerWon && following == fb.KidCount && parents == fb.Parents.Count && gm.TotalNeighbours == total0 + fb.KidCount + fb.Parents.Count;
            log.AppendLine($"won match: {fb.Score[0]}:{fb.Score[1]} after {shots} shots, you won {fb.PlayerWon}, kids following {following}/{fb.KidCount}, parents {parents}/{fb.Parents.Count}, neighbours to save {total0} -> {gm.TotalNeighbours}, followers {followers0} -> {gm.FollowerCount} -> {(okWon ? "OK" : "FAIL")}");
            if (okWon) okCount++;
            // the gate: a person walks from the path outside through the gate onto the pitch without hitting anything
            {
                Vector3 from = Sportplatz.Gate - Sportplatz.GateIn * 4f + Vector3.up * 0.2f;
                from.y = Mathf.Max(from.y, Sportplatz.Y) + 0.15f;
                Vector3 p0 = from + Vector3.up * 0.35f, p1 = from + Vector3.up * 1.45f;
                RaycastHit hit = default; bool blocked = false;
                foreach (var h in Physics.CapsuleCastAll(p0, p1, 0.35f, Sportplatz.GateIn, 5.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<Npc>() != null || h.collider.GetComponentInParent<Stralau.Player.PlayerController>() != null || h.collider.attachedRigidbody != null) continue;
                    if (!blocked || h.distance < hit.distance) { hit = h; blocked = true; }
                }
                bool okGate = !blocked;
                log.AppendLine($"gate: walk in from the path through the {Sportplatz.GateHalfWidth * 2f:0.0} m gate -> {(okGate ? "clear" : "blocked by " + hit.collider.name + " at " + hit.distance.ToString("0.0") + " m")} -> {(okGate ? "OK" : "FAIL")}");
                if (okGate) okCount++;
            }
            log.AppendLine($"total: {okCount}/3");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "football_test.txt"), log.ToString());
        }
    }
}
