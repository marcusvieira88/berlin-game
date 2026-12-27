using Stralau.Player;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// Playground equipment you can use (press E): swing (hold W to swing higher), slide, seesaw, spring rocker and
    /// climbing frame. While you are on it the toy moves you; E, Space or B gets you off again.
    /// Swings, seesaw and rocker have their own moving parts, built here.
    /// </summary>
    public class PlayThing : MonoBehaviour
    {
        public enum Kind { Swing, Slide, Seesaw, Spring, Climb }
        public Kind kind;
        Transform moving;          // the part that moves (swing seat, seesaw plank, rocker body)
        Vector3 a, b, c, exit;     // slide: ladder top, chute start, chute end; exit: where you stand afterwards
        float yaw, t, amp, phase;
        PlayerController rider;
        public static int Uses;    // for the automated check

        static readonly string[] Prompts = { "Sit on the swing", "Go down the slide", "Sit on the seesaw", "Ride the spring rocker", "Climb the frame" };

        static PlayThing Make(Transform parent, string name, Kind k, Vector3 at, Vector3 trigger, float yawDeg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            var t = go.AddComponent<PlayThing>();
            t.kind = k; t.yaw = yawDeg;
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true; col.size = trigger; col.center = new Vector3(0, trigger.y / 2 - (k == Kind.Swing ? 1.9f : 0f), 0);
            Interactable.Add(go, Prompts[(int)k], () => t.Use());
            return t;
        }

        static GameObject Part(Transform parent, Material m, Vector3 centre, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        /// <summary>A swing seat hanging from `pivot` (the top bar) on two chains; it swings along the local z axis.</summary>
        public static void Swing(Transform parent, Vector3 pivot, float yawDeg)
        {
            var t = Make(parent, "Swing", Kind.Swing, pivot, new Vector3(0.9f, 2.4f, 1.2f), yawDeg);
            var arm = new GameObject("Swing arm").transform;
            arm.SetParent(t.transform, false);
            t.moving = arm;
            const float r = 1.85f;
            Part(arm, Mats.Metal, new Vector3(-0.22f, -r / 2, 0), new Vector3(0.02f, r, 0.02f));
            Part(arm, Mats.Metal, new Vector3(0.22f, -r / 2, 0), new Vector3(0.02f, r, 0.02f));
            Part(arm, Mats.Black, new Vector3(0, -r, 0), new Vector3(0.5f, 0.05f, 0.2f));
            t.exit = pivot + Quaternion.Euler(0, yawDeg, 0) * new Vector3(0, -2.3f, -1.1f);
        }

        public static void Slide(Transform parent, Vector3 ladderFoot, Vector3 top, Vector3 chuteStart, Vector3 chuteEnd, Vector3 exitAt, float yawDeg)
        {
            var t = Make(parent, "Slide", Kind.Slide, ladderFoot, new Vector3(1.0f, 2.0f, 1.0f), yawDeg);
            t.a = top; t.b = chuteStart; t.c = chuteEnd; t.exit = exitAt;
        }

        /// <summary>A seesaw plank on a pivot; you sit on the -x end (local), it rocks by itself.</summary>
        public static void Seesaw(Transform parent, Vector3 pivot, float yawDeg, Material plank)
        {
            var t = Make(parent, "Seesaw", Kind.Seesaw, pivot, new Vector3(3.8f, 1.2f, 0.8f), yawDeg);
            var arm = new GameObject("Seesaw plank").transform;
            arm.SetParent(t.transform, false);
            t.moving = arm;
            Part(arm, plank, Vector3.zero, new Vector3(3.6f, 0.06f, 0.3f));
            foreach (float x in new[] { -1.5f, 1.5f }) Part(arm, Mats.Metal, new Vector3(x, 0.2f, 0), new Vector3(0.03f, 0.3f, 0.4f));
            arm.localRotation = Quaternion.Euler(0, 0, -10f);
            t.exit = pivot + Quaternion.Euler(0, yawDeg, 0) * new Vector3(-1.6f, -0.5f, -0.9f);
        }

        public static void Spring(Transform parent, Vector3 basePos, float yawDeg, Material body)
        {
            var t = Make(parent, "Spring rocker", Kind.Spring, basePos, new Vector3(1.2f, 1.2f, 0.8f), yawDeg);
            var arm = new GameObject("Rocker").transform;
            arm.SetParent(t.transform, false);
            t.moving = arm;
            Part(arm, body, new Vector3(0, 0.62f, 0), new Vector3(0.9f, 0.4f, 0.3f));
            Part(arm, body, new Vector3(0.4f, 0.95f, 0), new Vector3(0.18f, 0.35f, 0.25f));   // the head of the horse
            Part(arm, Mats.Metal, new Vector3(0, 0.22f, 0), new Vector3(0.12f, 0.45f, 0.12f));
            t.exit = basePos + Quaternion.Euler(0, yawDeg, 0) * new Vector3(0, 0, -1.0f);
        }

        public static void Climb(Transform parent, Vector3 basePos, Vector3 size)
        {
            var t = Make(parent, "Climbing frame", Kind.Climb, basePos, size + new Vector3(0.8f, 0.2f, 0.8f), 0f);
            t.a = basePos + Vector3.up * (size.y + 0.02f);
        }

        public static readonly System.Collections.Generic.List<PlayThing> All = new System.Collections.Generic.List<PlayThing>();
        void Awake() => All.Add(this);
        void OnDestroy() => All.Remove(this);
        public void Interact() => Use();

        void Use()
        {
            var pc = GameManager.I.Player;
            if (pc.Playing != null) return;
            rider = pc;
            pc.BeginPlay(this);
            t = 0; amp = kind == Kind.Swing ? 12f : 0f; phase = 0;
            pc.PlaySeated = kind != Kind.Climb;
            Uses++;
            if (kind == Kind.Swing) GameManager.I.Toast("Hold W to swing higher. E to get off.");
        }

        public void Drive(PlayerController pc, bool push)
        {
            t += Time.deltaTime;
            var q = Quaternion.Euler(0, yaw, 0);
            switch (kind)
            {
                case Kind.Swing:
                {
                    amp = push ? Mathf.Min(amp + 9f * Time.deltaTime, 62f) : Mathf.Max(amp - 2f * Time.deltaTime, 4f);
                    phase += Time.deltaTime * 2f * Mathf.PI / 2.75f;
                    float ang = Mathf.Sin(phase) * amp;
                    moving.localRotation = Quaternion.Euler(ang, 0, 0);
                    Vector3 seat = transform.position + q * (Quaternion.Euler(ang, 0, 0) * new Vector3(0, -1.85f, 0));
                    pc.transform.position = seat + Vector3.down * 0.42f;
                    pc.SetYaw(yaw);
                    if (Mathf.Abs(Mathf.Cos(phase)) > 0.995f && amp > 30f) Audio.Sfx.Play(Audio.Sfx.Creak, transform.position, 0.25f);
                    break;
                }
                case Kind.Slide:
                {
                    // up the ladder (1 s), then down the chute, faster and faster
                    Vector3 to = c - b; to.y = 0;
                    float fy = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    pc.SetYaw(fy);
                    if (t < 1f) { pc.PlaySeated = false; pc.transform.position = Vector3.Lerp(transform.position, a, t); }
                    else if (t < 1.25f) { pc.PlaySeated = true; pc.transform.position = Vector3.Lerp(a, b, (t - 1f) / 0.25f) + Vector3.down * 0.4f; }
                    else
                    {
                        float s = Mathf.Clamp01((t - 1.25f) * (t - 1.25f) * 1.3f + (t - 1.25f) * 0.5f);
                        pc.transform.position = Vector3.Lerp(b, c, s) + Vector3.down * 0.4f;
                        if (s >= 1f) Leave(pc);
                    }
                    break;
                }
                case Kind.Seesaw:
                {
                    float ang = Mathf.Sin(t * 2f * Mathf.PI / 2.4f) * 14f;
                    moving.localRotation = Quaternion.Euler(0, 0, ang);
                    Vector3 seat = transform.position + q * (Quaternion.Euler(0, 0, ang) * new Vector3(-1.5f, 0.05f, 0));
                    pc.transform.position = seat + Vector3.down * 0.42f;
                    pc.SetYaw(yaw + 90f);
                    break;
                }
                case Kind.Spring:
                {
                    float k = push ? 1f : 0.45f;
                    float ang = Mathf.Sin(t * 7f) * 14f * k;
                    moving.localRotation = Quaternion.Euler(0, 0, ang);
                    Vector3 seat = transform.position + q * (Quaternion.Euler(0, 0, ang) * new Vector3(-0.1f, 0.84f, 0));
                    pc.transform.position = seat + Vector3.down * 0.42f;
                    pc.SetYaw(yaw + 90f);
                    break;
                }
                case Kind.Climb:
                {
                    // hand over hand up the bars, then you stand on top and can walk off
                    Vector3 from = transform.position;
                    pc.transform.position = Vector3.Lerp(from, a, Mathf.SmoothStep(0, 1, t / 1.6f));
                    if (t >= 1.6f) { pc.EndPlay(a); rider = null; }
                    break;
                }
            }
        }

        public void Leave(PlayerController pc)
        {
            if (kind == Kind.Swing) amp = 0;
            Vector3 at = exit;
            if (kind == Kind.Slide) at = exit;
            pc.EndPlay(at + Vector3.up * 0.05f);
            rider = null;
        }

        void Update()
        {
            // an empty swing comes to rest, an empty seesaw settles on one end
            if (rider != null || moving == null) return;
            if (kind == Kind.Swing) { amp = Mathf.Max(0, amp - 6f * Time.deltaTime); phase += Time.deltaTime * 2f * Mathf.PI / 2.75f; moving.localRotation = Quaternion.Euler(Mathf.Sin(phase) * amp, 0, 0); }
            else if (kind == Kind.Seesaw) moving.localRotation = Quaternion.Slerp(moving.localRotation, Quaternion.Euler(0, 0, -10f), 2f * Time.deltaTime);
            else if (kind == Kind.Spring) moving.localRotation = Quaternion.Slerp(moving.localRotation, Quaternion.identity, 4f * Time.deltaTime);
        }
    }
}
