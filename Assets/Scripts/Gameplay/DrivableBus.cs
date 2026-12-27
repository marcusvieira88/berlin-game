using System.Collections.Generic;
using Stralau.Characters;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// A BVG bus left at its stop with the doors open. [E] gets you behind the wheel; your followers get on
    /// with you and sit in the back. W/S throttle and brake, A/D steer, Space handbrake, [E] or [B] to get out.
    /// It follows the ground, stops at walls, buildings and trees, and the engine dies in deep water.
    /// </summary>
    public class DrivableBus : MonoBehaviour
    {
        public static readonly List<DrivableBus> All = new List<DrivableBus>();
        /// <summary>The bus you drove last: it stays where you got out (shown on the map).</summary>
        public static DrivableBus LastDriven;
        public string Line;
        public bool Driving { get; private set; }
        public float Speed => speed;
        float L, W, speed, steer, bumpCooldown;
        int enteredFrame;
        Transform seat;
        AudioSource engine;
        readonly List<Npc> passengers = new List<Npc>();
        const float MaxSpeed = 13f, Reverse = 4f, Accel = 3.2f, Brake = 7f;

        /// <summary>Automated test: drive as if these keys were held (x = steer, z = throttle).</summary>
        public Vector2? TestInput;

        public static DrivableBus Attach(GameObject go, string line, float length, float width)
        {
            var b = go.AddComponent<DrivableBus>();
            var rb = go.AddComponent<Rigidbody>();      // moved when driven: kinematic, not a static collider
            rb.isKinematic = true;
            b.Line = line; b.L = length; b.W = width;
            var s = new GameObject("Driver seat");
            s.transform.SetParent(go.transform, false);
            s.transform.localPosition = new Vector3(-width / 2 + 0.65f, 0.95f, length / 2 - 1.75f);
            b.seat = s.transform;
            var it = go.AddComponent<Interactable>();
            it.Prompt = () => b.Driving ? "" : $"Drive the {line} bus";
            it.OnUse = b.GetIn;
            All.Add(b);
            return b;
        }

        void OnDestroy() => All.Remove(this);

        public void GetIn()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Player == null || Driving) return;
            if (Flooded()) { gm.Toast("The engine is under water. This bus is going nowhere."); return; }
            Driving = true;
            LastDriven = this;
            enteredFrame = Time.frameCount;
            gm.Player.EnterBus(this, seat);
            engine = engine ?? Audio.Sfx.Loop(gameObject, Audio.Sfx.Engine, 0f, true);
            // the group gets on and sits down
            int k = 0;
            foreach (var n in new List<Npc>(gm.Followers))
            {
                if (Vector3.Distance(n.transform.position, transform.position) > 25f) continue;
                float x = (k % 2 == 0 ? -0.65f : 0.65f), z = L / 2 - 3.6f - (k / 2) * 1.1f;
                n.SitIn(transform, new Vector3(x, 0.55f, z));
                passengers.Add(n);
                k++;
            }
            gm.Toast($"You start the {Line}. W/S drive · A/D steer · Space brake · E get out", 5f);
            if (k > 0) gm.Toast(k == 1 ? $"{passengers[0].Name} gets on." : $"{k} people get on.", 3f);
        }

        public void GetOut()
        {
            var gm = GameManager.I;
            if (!Driving) return;
            Driving = false;
            speed = 0; steer = 0;
            if (engine) engine.volume = 0f;
            // out through the front door on the right
            Vector3 door = transform.TransformPoint(new Vector3(W / 2 + 0.9f, 0, L / 2 - 2.3f));
            door.y = GroundAt(door) + 0.05f;
            gm.Player.ExitBus(door, transform.eulerAngles.y + 90f);
            int k = 0;
            foreach (var n in passengers)
            {
                if (n == null) continue;
                Vector3 at = transform.TransformPoint(new Vector3(W / 2 + 1.6f + (k % 3) * 0.7f, 0, L / 2 - 3.2f - (k / 3) * 0.8f));
                at.y = GroundAt(at) + 0.02f;
                n.GetOutAt(at);
                k++;
            }
            passengers.Clear();
            gm.Toast($"You leave the {Line} here, engine off. [E] at the driver's door to drive on.", 3.5f);
        }

        bool Flooded()
        {
            var gm = GameManager.I;
            return gm != null && gm.Flood != null && gm.Flood.LevelAt(transform.position) > transform.position.y + 0.9f;
        }

        void Update()
        {
            if (!Driving) return;
            var gm = GameManager.I;
            if (gm == null) return;
            float dt = Time.deltaTime;
            bool canAct = gm.Phase == Phase.Playing && !gm.Modal;
            if (canAct && Time.frameCount != enteredFrame && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.B))) { GetOut(); return; }
            if (gm.Phase != Phase.Playing) { speed = 0; return; }

            float throttle = 0f, turn = 0f; bool hand = false;
            if (TestInput.HasValue) { turn = TestInput.Value.x; throttle = TestInput.Value.y; }
            else if (canAct)
            {
                throttle = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                turn = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                hand = Input.GetKey(KeyCode.Space);
            }
            if (Flooded())
            {
                if (speed != 0) gm.Toast("Water floods the engine. The bus dies.", 3f);
                throttle = 0; speed = Mathf.MoveTowards(speed, 0, Brake * 2f * dt);
            }

            // throttle, brake, reverse, rolling resistance
            if (hand) speed = Mathf.MoveTowards(speed, 0, Brake * 1.6f * dt);
            else if (throttle > 0) speed = speed < 0 ? Mathf.MoveTowards(speed, 0, Brake * dt) : Mathf.MoveTowards(speed, MaxSpeed, Accel * dt);
            else if (throttle < 0) speed = speed > 0 ? Mathf.MoveTowards(speed, 0, Brake * dt) : Mathf.MoveTowards(speed, -Reverse, Accel * 0.6f * dt);
            else speed = Mathf.MoveTowards(speed, 0, 1.2f * dt);

            // steering: a long bus turns slowly, and only while it rolls
            steer = Mathf.MoveTowards(steer, turn, 2.5f * dt);
            float yawRate = steer * 34f * Mathf.Clamp01(Mathf.Abs(speed) / 3f) * Mathf.Sign(speed);
            float yaw = transform.eulerAngles.y + yawRate * dt;

            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float step = speed * dt;
            if (Mathf.Abs(step) > 1e-4f && Blocked(fwd * Mathf.Sign(step), Mathf.Abs(step) + 0.15f, yaw))
            {
                if (Mathf.Abs(speed) > 2.5f && bumpCooldown <= 0f) { Audio.Sfx.Play(Audio.Sfx.Locked, transform.position, 0.8f); bumpCooldown = 1f; }
                speed = 0; step = 0;
            }
            bumpCooldown -= dt;
            Vector3 pos = transform.position + fwd * step;

            // follow the ground: front and rear axle heights give the height and the pitch
            Vector3 front = pos + fwd * (L / 2 - 2.6f), rear = pos - fwd * (L / 2 - 2.4f);
            float hf = GroundAt(front), hr = GroundAt(rear);
            float h = (hf + hr) * 0.5f;
            pos.y = Mathf.Lerp(transform.position.y, h, Mathf.Clamp01(12f * dt));
            float pitch = -Mathf.Atan2(hf - hr, Vector3.Distance(front, rear)) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, 0));

            if (engine)
            {
                engine.volume = 0.25f + 0.25f * Mathf.Abs(speed) / MaxSpeed;
                engine.pitch = 0.45f + 0.5f * Mathf.Abs(speed) / MaxSpeed;
            }
        }

        /// <summary>Anything solid in front of (or behind) the bus within distance d?</summary>
        bool Blocked(Vector3 dir, float d, float yaw)
        {
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            Vector3 face = transform.position + Vector3.up * 1.6f + dir * (L / 2 - 0.3f);
            var hits = Physics.BoxCastAll(face, new Vector3(W / 2 - 0.1f, 1.1f, 0.3f), dir, rot, d, ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance <= 0f && hit.point == Vector3.zero) continue;   // started inside (e.g. the kerb collider): ignore
                return true;
            }
            return false;
        }

        float GroundAt(Vector3 p)
        {
            float best = float.NegativeInfinity;
            var hits = Physics.RaycastAll(new Vector3(p.x, transform.position.y + 3f, p.z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                var gm = GameManager.I;
                if (gm != null && gm.Player != null && hit.collider.transform.IsChildOf(gm.Player.transform)) continue;
                if (hit.point.y > best) best = hit.point.y;
            }
            return float.IsNegativeInfinity(best) ? transform.position.y : best;
        }
    }
}
