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
                    int scorer = bl.x > 0 ? 0 : 1;   // team 0 (Blau) attacks the +Along goal
                    Score[scorer]++;
                    resetAt = Time.time + 3f;
                    var near = (gm.Player.transform.position - ball.position).sqrMagnitude < 900f;
                    if (near) gm.Toast($"TOOOR! {TeamName[0]} {Score[0]} : {Score[1]} {TeamName[1]}");
                    foreach (var k in kids) if (k.team == scorer) k.npc.Body.Talking = true;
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

        static Vector2 Pos2(Npc n) => new Vector2(n.transform.position.x, n.transform.position.z);
    }
}
