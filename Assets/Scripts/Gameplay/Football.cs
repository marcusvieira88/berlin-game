using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// The kids' match on the Sportplatz Alt-Stralau. A real (physics) ball; the kids of each team run for it when
    /// they are the closest, the others keep their positions, and whoever reaches it kicks it towards the other goal.
    /// You play by running into the ball (dribbling) or pressing E next to it (a proper shot). Goals are counted and
    /// cheered; a ball over the line comes back to the centre.
    /// </summary>
    public class Football : MonoBehaviour
    {
        public static Football I;
        class Kid { public Npc npc; public int team; public Vector2 home; public float nextKick; }
        readonly List<Kid> kids = new List<Kid>();
        Rigidbody ball;
        public readonly int[] Score = new int[2];
        public int PlayerKicks { get; private set; }
        float resetAt = -1f;
        Vector3 lastPlayerPos;
        public static readonly string[] TeamName = { "Blau", "Rot" };

        // ---- the challenge: you alone against all six kids, first to 3. You attack the +Along goal (where Ole keeps
        // goal), they attack yours. Win and the kids (and their parents) come with you; lose and they stay.
        public const int FirstTo = 3;
        public bool Challenge { get; private set; }
        public bool ChallengeDone { get; private set; }
        public bool PlayerWon { get; private set; }
        public readonly List<Npc> Parents = new List<Npc>();
        /// <summary>Greetings that only appear after the challenge, for the voice export (who says it, what).</summary>
        public readonly List<(Npc npc, string text)> AfterMatchLines = new List<(Npc, string)>();
        public System.Action<bool> OnChallengeOver;
        public bool TestKeeperAsleep;                   // capture test: the keeper stays put
        Kid keeper;
        public int KidCount => kids.Count;
        public IEnumerable<Npc> Kids { get { foreach (var k in kids) yield return k.npc; } }

        public void StartChallenge()
        {
            if (Challenge || ChallengeDone) return;
            Challenge = true;
            Score[0] = Score[1] = 0;
            keeper = kids.Count > 2 ? kids[2] : null;   // Ole, the smallest, in goal
            resetAt = -1f;
            ResetBall();
            var gm = GameManager.I;
            if (gm != null)
            {
                if (gm.Player != null && gm.Player.Riding) gm.Player.DismountBike();
                gm.Toast($"Kick-off! You against all six. First to {FirstTo}. You shoot at Ole's goal.", 4f);
                gm.Toast("Run into the ball to dribble, [E] next to it to shoot where you look.", 5f);
            }
        }

        void EndChallenge(bool won)
        {
            Challenge = false; ChallengeDone = true; PlayerWon = won;
            var gm = GameManager.I;
            foreach (var k in kids) k.npc.Body.Talking = false;
            if (won)
            {
                gm.Toast($"YOU WIN {Score[0]} : {Score[1]}! The kids mob you. Finn: \"Okay, okay, you're good. We come with you!\"", 5f);
                int joined = 0;
                foreach (var k in kids) { k.npc.Rescuable = true; k.npc.Follow(); joined++; }
                foreach (var p in Parents) { p.Rescuable = true; p.Body.Sitting = false; p.Follow(); joined++; }
                gm.TotalNeighbours += joined;
            }
            else
            {
                gm.Toast($"The kids win {Score[1]} : {Score[0]}. Leonie: \"You're rubbish! We don't like you. We stay here.\"", 5f);
                Score[0] = Score[1] = 0;            // back to their own Blau against Rot
            }
            OnChallengeOver?.Invoke(won);
            ResetBall();
        }

        /// <summary>Capture test: count a goal for you (0) or the kids (1) as if the ball had crossed the line.</summary>
        public void TestGoal(int side) => CountGoal(side, GameManager.I);

        /// <summary>Capture test: lose the challenge state so a second match can be played.</summary>
        public void TestResetChallenge() { Challenge = false; ChallengeDone = false; PlayerWon = false; Score[0] = Score[1] = 0; }

        void CountGoal(int scorer, GameManager gm)
        {
            Score[scorer]++;
            resetAt = Time.time + 3f;
            if (Challenge)
            {
                gm.Toast(scorer == 0 ? $"TOOOR! You {Score[0]} : {Score[1]} Kids" : $"Goal for the kids. You {Score[0]} : {Score[1]} Kids", 2.5f);
                foreach (var k in kids) k.npc.Body.Talking = scorer == 1;
                if (Score[scorer] >= FirstTo) { resetAt = -1f; EndChallenge(scorer == 0); }
                return;
            }
            var near = (gm.Player.transform.position - ball.position).sqrMagnitude < 900f;
            if (near) gm.Toast($"TOOOR! {TeamName[0]} {Score[0]} : {Score[1]} {TeamName[1]}");
            foreach (var k in kids) if (k.team == scorer) k.npc.Body.Talking = true;
        }

        public static Football Create(Transform parent)
        {
            if (!Sportplatz.Built) return null;
            var go = new GameObject("Football match");
            go.transform.SetParent(parent, false);
            I = go.AddComponent<Football>();
            I.MakeBall();
            return I;
        }

        void MakeBall()
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            b.name = "Football";
            b.transform.SetParent(transform, false);
            b.transform.localScale = Vector3.one * 0.22f;
            b.GetComponent<Renderer>().sharedMaterial = BallMaterial();
            var mat = new PhysicsMaterial("ball") { bounciness = 0.55f, dynamicFriction = 0.5f, staticFriction = 0.5f, bounceCombine = PhysicsMaterialCombine.Maximum };
            b.GetComponent<SphereCollider>().sharedMaterial = mat;
            ball = b.AddComponent<Rigidbody>();
            ball.mass = 0.43f;
            ball.linearDamping = 0.35f;
            ball.angularDamping = 0.8f;
            ball.interpolation = RigidbodyInterpolation.Interpolate;
            ball.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ResetBall();
            Interactable.Add(b, "Kick the ball", Shoot);
        }

        static Material BallMaterial()
        {
            // white ball with black pentagon-ish patches
            var tex = new Texture2D(128, 64) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 128; x++)
                {
                    float cx = (x % 32) - 16f, cy = (y % 32) - 16f;
                    bool odd = ((x / 32) + (y / 32)) % 2 == 0;
                    bool patch = odd && cx * cx + cy * cy < 60f;
                    tex.SetPixel(x, y, patch ? new Color(0.08f, 0.08f, 0.08f) : new Color(0.96f, 0.96f, 0.94f));
                }
            tex.Apply();
            var m = Mats.Opaque(Color.white, 0.5f);
            m.mainTexture = tex;
            return m;
        }

        public void AddKid(Npc n, int team, Vector2 home) => kids.Add(new Kid { npc = n, team = team, home = home, nextKick = Time.time + Random.value });

        void ResetBall()
        {
            ball.linearVelocity = Vector3.zero; ball.angularVelocity = Vector3.zero;
            ball.position = Sportplatz.ToWorld(0, 0) + Vector3.up * 0.5f;
            ball.transform.position = ball.position;
        }

        public Vector3 BallPosition => ball.position;
        public void TestPlaceBall(Vector3 p) { ball.linearVelocity = Vector3.zero; ball.angularVelocity = Vector3.zero; ball.position = p; ball.transform.position = p; resetAt = -1f; }

        public void TestShoot() => Shoot();

        /// <summary>E next to the ball: a hard shot in the direction you are looking.</summary>
        void Shoot()
        {
            var pc = GameManager.I.Player;
            if (pc.Riding) pc.DismountBike();   // play on foot; the bike waits at the pitch
            Vector3 f = pc.Cam.transform.forward; f.y = 0; f.Normalize();
            ball.linearVelocity = f * 15f + Vector3.up * 3.2f;
            PlayerKicks++;
            Audio.Sfx.Play(Audio.Sfx.Kick, ball.position, 0.8f);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || ball == null) return;
            if (gm.Flood != null && gm.Flood.LevelAt(ball.position) > ball.position.y + 0.3f) return;   // under water: game over for the ball too

            Vector2 bl = Sportplatz.ToLocal(ball.position);
            float hl = Sportplatz.HalfLength, hw = Sportplatz.HalfWidth;

            // goals and balls out of play
            if (resetAt < 0)
            {
                if (Mathf.Abs(bl.x) > hl + 0.11f && Mathf.Abs(bl.y) < Sportplatz.GoalHalfWidth && ball.position.y < Sportplatz.Y + Sportplatz.GoalHeight)
                {
                    int scorer = bl.x > 0 ? 0 : 1;   // team 0 (Blau, or you in the challenge) attacks the +Along goal
                    CountGoal(scorer, gm);
                }
                else if (Mathf.Abs(bl.x) > hl + 3f || Mathf.Abs(bl.y) > hw + 2.5f || ball.position.y < Sportplatz.Y - 3f)
                    resetAt = Time.time + 1.5f;
            }
            else if (Time.time > resetAt)
            {
                resetAt = -1f;
                foreach (var k in kids) k.npc.Body.Talking = false;
                ResetBall();
            }

            // you: running into the ball dribbles it forward
            var pc = gm.Player;
            Vector3 pp = pc.transform.position;
            Vector3 pv = (pp - lastPlayerPos) / Mathf.Max(Time.deltaTime, 1e-4f);
            lastPlayerPos = pp;
            Vector3 toBall = ball.position - pp; toBall.y = 0;
            if (toBall.magnitude < 0.62f && pv.magnitude > 1f && gm.Phase == Phase.Playing)
            {
                Vector3 push = pv; push.y = 0;
                ball.linearVelocity = push.normalized * Mathf.Max(push.magnitude * 1.35f, 3f) + Vector3.up * 0.6f;
            }

            if (gm.Phase != Phase.Playing) return;
            if (Challenge) { ChallengeAI(gm, bl, hl, hw); return; }
            // the kids: the nearest of each team chases the ball, the others drift with the play
            for (int team = 0; team < 2; team++)
            {
                Kid chaser = null; float best = float.MaxValue;
                foreach (var k in kids)
                {
                    if (k.team != team || k.npc.State != NpcState.Idle || gm.Talking == k.npc) continue;
                    float d = (Pos2(k.npc) - new Vector2(ball.position.x, ball.position.z)).sqrMagnitude;
                    if (d < best) { best = d; chaser = k; }
                }
                foreach (var k in kids)
                {
                    if (k.team != team || k.npc.State != NpcState.Idle || gm.Talking == k.npc) continue;
                    Vector3 target;
                    float speed;
                    if (k == chaser && resetAt < 0)
                    {
                        // run to the side of the ball away from the goal you attack, then kick
                        int attack = team == 0 ? 1 : -1;
                        Vector3 goal = Sportplatz.GoalCentre(attack);
                        Vector3 behind = ball.position - (goal - ball.position).normalized * 0.45f;
                        target = behind;
                        speed = 5.2f;
                        if ((Pos2(k.npc) - new Vector2(ball.position.x, ball.position.z)).magnitude < 0.75f && Time.time > k.nextKick)
                        {
                            Vector3 aim = goal + Sportplatz.ToWorld(0, Random.Range(-3f, 3f)) - Sportplatz.ToWorld(0, 0) - ball.position;
                            aim.y = 0;
                            float dist = aim.magnitude;
                            float power = dist < 22f ? Random.Range(10f, 14f) : Random.Range(6f, 9f);   // shoot when close, pass/dribble when far
                            ball.linearVelocity = aim.normalized * power + Vector3.up * (dist < 22f ? Random.Range(0.5f, 2.5f) : 0.8f);
                            k.nextKick = Time.time + Random.Range(0.8f, 1.6f);
                            Audio.Sfx.Play(Audio.Sfx.Kick, ball.position, 0.5f);
                        }
                    }
                    else
                    {
                        Vector2 h = k.home + new Vector2(bl.x * 0.45f, bl.y * 0.25f);
                        target = Sportplatz.ToWorld(Mathf.Clamp(h.x, -hl + 2, hl - 2), Mathf.Clamp(h.y, -hw + 1, hw - 1));
                        speed = 2.6f;
                    }
                    Vector3 pos = k.npc.transform.position;
                    Vector3 to = target - pos; to.y = 0;
                    if (to.magnitude > 0.15f)
                    {
                        Vector3 step = Vector3.MoveTowards(pos, new Vector3(target.x, pos.y, target.z), speed * Time.deltaTime);
                        step.y = Sportplatz.Y;
                        k.npc.transform.position = step;
                        k.npc.transform.rotation = Quaternion.Slerp(k.npc.transform.rotation, Quaternion.LookRotation(to), 10f * Time.deltaTime);
                    }
                    else
                    {
                        Vector3 look = ball.position - pos; look.y = 0;
                        if (look.sqrMagnitude > 0.01f) k.npc.transform.rotation = Quaternion.Slerp(k.npc.transform.rotation, Quaternion.LookRotation(look), 4f * Time.deltaTime);
                    }
                }
            }
        }

        /// <summary>
        /// All six against you: Ole keeps goal on the +Along line and slides along it after the ball (slowly enough that
        /// a shot into a corner goes in), clearing it when it comes close. Of the other five the nearest two go for the
        /// ball (the second a little slower), dribble towards your goal and shoot from about 18 m, not always on
        /// target. The rest keep their places, shifted with the play.
        /// </summary>
        void ChallengeAI(GameManager gm, Vector2 bl, float hl, float hw)
        {
            Vector3 myGoal = Sportplatz.GoalCentre(-1);
            Vector2 b2 = new Vector2(ball.position.x, ball.position.z);
            Kid first = null, second = null; float d1 = float.MaxValue, d2 = float.MaxValue;
            foreach (var k in kids)
            {
                if (k == keeper || k.npc.State != NpcState.Idle || gm.Talking == k.npc) continue;
                float d = (Pos2(k.npc) - b2).sqrMagnitude;
                if (d < d1) { second = first; d2 = d1; first = k; d1 = d; }
                else if (d < d2) { second = k; d2 = d; }
            }
            foreach (var k in kids)
            {
                if (k.npc.State != NpcState.Idle || gm.Talking == k.npc) continue;
                Vector3 target; float speed;
                if (k == keeper)
                {
                    float y = Mathf.Clamp(bl.y * 0.8f, -GoalHalfWidthSafe, GoalHalfWidthSafe);
                    target = Sportplatz.ToWorld(hl - 0.7f, TestKeeperAsleep ? 0f : y);
                    speed = TestKeeperAsleep ? 0f : 2.4f;
                    float dk = (Pos2(k.npc) - b2).magnitude;
                    if (!TestKeeperAsleep && dk < 1.1f && resetAt < 0 && Time.time > k.nextKick)
                    {
                        // the save: a big clearance back up the pitch
                        Vector3 aim = Sportplatz.ToWorld(-10f, Random.Range(-12f, 12f)) - ball.position; aim.y = 0;
                        ball.linearVelocity = aim.normalized * Random.Range(9f, 12f) + Vector3.up * 3f;
                        k.nextKick = Time.time + 1.2f;
                        Audio.Sfx.Play(Audio.Sfx.Kick, ball.position, 0.6f);
                    }
                }
                else if ((k == first || k == second) && resetAt < 0)
                {
                    Vector3 behind = ball.position - (myGoal - ball.position).normalized * 0.45f;
                    target = behind;
                    speed = k == first ? 4.1f : 3.3f;
                    if ((Pos2(k.npc) - b2).magnitude < 0.75f && Time.time > k.nextKick)
                    {
                        Vector3 aim = myGoal - ball.position; aim.y = 0;
                        float dist = aim.magnitude;
                        if (dist < 18f)
                        {
                            // a shot, aimed somewhere across the goal mouth and sometimes past the post
                            var spot = myGoal + (Sportplatz.ToWorld(0, Random.Range(-Sportplatz.GoalHalfWidth - 2f, Sportplatz.GoalHalfWidth + 2f)) - Sportplatz.ToWorld(0, 0));
                            aim = spot - ball.position; aim.y = 0;
                            ball.linearVelocity = aim.normalized * Random.Range(8.5f, 12.5f) + Vector3.up * Random.Range(0.3f, 1.8f);
                        }
                        else ball.linearVelocity = aim.normalized * Random.Range(5.5f, 7.5f) + Vector3.up * 0.5f;   // dribble on
                        k.nextKick = Time.time + Random.Range(1.0f, 1.8f);
                        Audio.Sfx.Play(Audio.Sfx.Kick, ball.position, 0.5f);
                    }
                }
                else
                {
                    // everybody else: spread over the pitch, following the ball a little
                    Vector2 h = new Vector2(k.home.x * 0.5f + bl.x * 0.5f, k.home.y + bl.y * 0.3f);
                    target = Sportplatz.ToWorld(Mathf.Clamp(h.x, -hl + 4, hl - 4), Mathf.Clamp(h.y, -hw + 1, hw - 1));
                    speed = 2.4f;
                }
                MoveKid(k, target, speed);
            }
        }

        const float GoalHalfWidthSafe = Sportplatz.GoalHalfWidth - 0.6f;

        void MoveKid(Kid k, Vector3 target, float speed)
        {
            Vector3 pos = k.npc.transform.position;
            Vector3 to = target - pos; to.y = 0;
            if (to.magnitude > 0.15f && speed > 0f)
            {
                Vector3 step = Vector3.MoveTowards(pos, new Vector3(target.x, pos.y, target.z), speed * Time.deltaTime);
                step.y = Sportplatz.Y;
                k.npc.transform.position = step;
                k.npc.transform.rotation = Quaternion.Slerp(k.npc.transform.rotation, Quaternion.LookRotation(to), 10f * Time.deltaTime);
            }
            else
            {
                Vector3 look = ball.position - pos; look.y = 0;
                if (look.sqrMagnitude > 0.01f) k.npc.transform.rotation = Quaternion.Slerp(k.npc.transform.rotation, Quaternion.LookRotation(look), 4f * Time.deltaTime);
            }
        }

        static Vector2 Pos2(Npc n) => new Vector2(n.transform.position.x, n.transform.position.z);
    }
}
