using System;
using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.Characters
{
    public class DialogueOption
    {
        public string Text;
        public Func<bool> Show = () => true;
        public Action Do;
        public Func<string> Reply;
        public bool End;
        public bool Once;
        public bool Used;

        public DialogueOption(string text, Func<string> reply, Action doIt = null, Func<bool> show = null, bool once = false, bool end = false)
        {
            Text = text; Reply = reply; Do = doIt; Show = show ?? (() => true); Once = once; End = end;
        }
    }

    public enum NpcState { Idle, Follow, Wait, Boarded }

    /// <summary>The breadcrumb trail the player leaves; followers walk along it, so they take the stairs and doors you took.</summary>
    public static class Trail
    {
        static readonly List<Vector3> points = new List<Vector3>();
        const float Step = 0.4f;
        const int Max = 600;

        public static void Clear() => points.Clear();

        public static void Record(Vector3 p)
        {
            if (points.Count == 0 || (points[points.Count - 1] - p).sqrMagnitude > Step * Step)
            {
                points.Add(p);
                if (points.Count > Max) points.RemoveAt(0);
            }
        }

        /// <summary>Point 'back' metres behind 'head' along the trail.</summary>
        public static Vector3 Behind(Vector3 head, float back)
        {
            if (points.Count == 0) return head;
            Vector3 prev = head;
            float left = back;
            for (int i = points.Count - 1; i >= 0; i--)
            {
                float d = Vector3.Distance(prev, points[i]);
                if (d >= left) return Vector3.Lerp(prev, points[i], left / Mathf.Max(d, 1e-4f));
                left -= d;
                prev = points[i];
            }
            return prev;
        }
    }

    /// <summary>A neighbour (or the partner) you can talk to and take along.</summary>
    public class Npc : MonoBehaviour
    {
        public static readonly List<Npc> All = new List<Npc>();

        public string Name;
        string voice;
        /// <summary>Voice profile for the spoken lines (Tools/voices.py): "Frau Schulz" → "schulz", "Opa Günter" → "guenter".</summary>
        public string Voice
        {
            get
            {
                if (voice != null) return voice;
                string n = Name ?? "";
                foreach (var t in new[] { "Frau ", "Herr ", "Opa ", "Oma " }) if (n.StartsWith(t)) n = n.Substring(t.Length);
                return voice = n.ToLowerInvariant().Replace("ü", "ue").Replace("ö", "oe").Replace("ä", "ae").Replace(" ", "");
            }
            set => voice = value;
        }
        public string Title;                  // shown in the dialogue header
        public Humanoid Body;
        public Func<string> Greeting = () => "...";
        public readonly List<DialogueOption> Options = new List<DialogueOption>();
        public bool Rescuable = true;
        public bool Companion;
        public NpcState State = NpcState.Idle;
        public List<Npc> Group;               // family members join together
        public Animal Pet;
        public float Yaw;
        public bool Saved;
        float swimY;

        public bool WithPlayer => State == NpcState.Follow;

        public static Npc Create(string name, string title, Look look, Vector3 pos, float yaw, Transform parent)
        {
            var body = Humanoid.Create(name, look, parent);
            body.transform.position = pos;
            body.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var n = body.gameObject.AddComponent<Npc>();
            n.Name = name;
            n.Title = title;
            n.Body = body;
            n.Yaw = yaw;
            n.Attach();
            return n;
        }

        /// <summary>Adds the collider + talk prompt (also used when a protagonist figure becomes the companion).</summary>
        public void Attach()
        {
            if (Body == null) Body = GetComponent<Humanoid>();
            var col = gameObject.GetComponent<CapsuleCollider>() ?? gameObject.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.height = Body.Look.Height;
            col.radius = 0.35f;
            col.center = new Vector3(0, Body.Look.Height / 2, 0);
            var it = gameObject.GetComponent<Interactable>() ?? gameObject.AddComponent<Interactable>();
            it.Prompt = () => State == NpcState.Boarded ? "" : $"Talk to {Name}";
            it.OnUse = () => GameManager.I.StartDialogue(this);
            if (!All.Contains(this)) All.Add(this);
        }

        void OnDestroy() => All.Remove(this);

        public void Follow()
        {
            if (State == NpcState.Boarded) return;
            var gm = GameManager.I;
            foreach (var m in Group ?? new List<Npc> { this })
            {
                if (m.State == NpcState.Follow) continue;
                m.State = NpcState.Follow;
                gm.AddFollower(m);
            }
        }

        public void Wait()
        {
            foreach (var m in Group ?? new List<Npc> { this })
            {
                if (m.State != NpcState.Follow) continue;
                m.State = NpcState.Wait;
                GameManager.I.RemoveFollower(m);
            }
        }

        /// <summary>The bike this neighbour is riding, if any.</summary>
        public Gameplay.Bike Bike;

        public void Ride(Gameplay.Bike b) { Bike = b; b.Mount(transform); Body.Riding = true; }
        public void GetOff() { if (Bike == null) return; Bike.Park(); Bike = null; Body.Riding = false; }

        /// <summary>Riding in a bus you drive: sits on a seat and comes along, still following you.</summary>
        public Transform RidingIn { get; private set; }
        public void SitIn(Transform vehicle, Vector3 seat)
        {
            GetOff();
            RidingIn = vehicle;
            transform.SetParent(vehicle, true);
            transform.localPosition = seat;
            transform.localRotation = Quaternion.identity;
            Body.Sitting = true;
            Body.Talking = false;
        }
        public void GetOutAt(Vector3 at)
        {
            if (RidingIn == null) return;
            RidingIn = null;
            transform.SetParent(null, true);
            transform.position = at;
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            Body.Sitting = false;
        }

        public void Board(Transform boat, Vector3 seat)
        {
            GetOff();
            State = NpcState.Boarded;
            Saved = true;
            transform.SetParent(boat, true);
            transform.localPosition = seat;
            transform.localRotation = Quaternion.identity;      // everyone faces the bow, legs inside the hull
            Body.Sitting = true;
            Body.Swimming = false;
            Body.Talking = false;
            if (Pet != null) Pet.BoardNear(boat, seat + new Vector3(0, 0, 0.5f));
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || State == NpcState.Boarded || RidingIn != null) return;
            var player = gm.Player;
            if (player == null) return;
            Vector3 pp = player.transform.position;
            bool talking = gm.Talking == this;
            Body.Talking = talking && gm.NpcSpeaking;
            Body.LookTarget = (pp - transform.position).sqrMagnitude < 36f ? player.HeadTransform : null;

            if (State == NpcState.Follow && !talking && gm.Phase == Phase.Playing)
            {
                int idx = gm.FollowerIndex(this);
                float back = 1.6f + idx * 0.95f;
                Vector3 target = Trail.Behind(pp, back);
                Vector3 to = target - transform.position;
                float dist = to.magnitude;
                float speed = Mathf.Clamp(dist * 2.2f, 0f, Bike != null ? Mathf.Max(Bike.Speed, player.Bike != null ? player.Bike.Speed : 0f) * 1.08f : Body.Look.Child ? 6.5f : 6f);
                if ((transform.position - pp).sqrMagnitude < back * back * 0.7f && dist < 4f)
                {
                    // already close to you: just stand and look, don't crowd the camera
                }
                else if (dist > 25f)
                {
                    // fell far behind (e.g. you jumped down somewhere): catch up along the trail
                    transform.position = Trail.Behind(pp, back + 3f);
                }
                else if (Mathf.Abs(to.y) > 1.2f && new Vector2(to.x, to.z).magnitude < Mathf.Abs(to.y) * 0.8f)
                {
                    // the trail goes straight up or down (a lift shaft): wait here, never float after it
                }
                else if (dist > 0.05f)
                {
                    transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                    Vector3 flat = new Vector3(to.x, 0, to.z);
                    if (flat.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 8f * Time.deltaTime);
                }
            }
            else
            {
                // idle / waiting: turn towards the player when close
                Vector3 flat = pp - transform.position; flat.y = 0;
                if (flat.sqrMagnitude < 16f && flat.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 3f * Time.deltaTime);
            }

            // swimming pose in deep water
            float level = gm.Flood != null ? gm.Flood.LevelAt(transform.position) : -99f;
            Body.Swimming = level - transform.position.y > Body.Look.Height * 0.7f;
            _ = swimY;
        }
    }
}
