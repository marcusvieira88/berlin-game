using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// The lift in each stair tower, Keller (-1) to DG, running on the building's emergency battery.
    /// Call buttons and sliding landing doors on every floor; floor buttons inside the cabin.
    /// It refuses to go down into a flooded Keller. Carries the player and any followers standing in it.
    /// Coordinates are house-local (the component sits on the house root).
    /// </summary>
    public class Elevator : MonoBehaviour
    {
        public const int Bottom = -1, Top = 5;
        public static readonly Rect Cabin = Rect.MinMaxRect(1.62f, 8.7f, 3.78f, 10.72f);
        const float DoorX0 = 2.0f, DoorX1 = 3.3f, DoorZ = 10.8f, DoorH = 2.1f;
        const float Speed = 1.3f;

        public string HouseName;
        Transform cabin;
        readonly Dictionary<int, (Transform l, Transform r)> doors = new Dictionary<int, (Transform, Transform)>();
        int current = 0, target = 0;
        float cabinY, doorOpen, holdUntil;
        enum State { Open, Closing, Moving, Opening }
        State state = State.Open;
        AudioSource hum;

        public int CurrentLevel => current;
        public bool Moving => state == State.Moving;

        public static Elevator Build(Transform houseRoot, string houseName)
        {
            var e = houseRoot.gameObject.AddComponent<Elevator>();
            e.HouseName = houseName;
            e.Create();
            return e;
        }

        void Create()
        {
            // cabin
            var go = new GameObject("Lift cabin");
            go.transform.SetParent(transform, false);
            cabin = go.transform;
            var mb = new MeshBuilder();
            var c = Cabin;
            var wall = Mats.Metal;
            mb.Box(Mats.Colored(new Color(0.3f, 0.3f, 0.32f), 0.2f), new Vector3(c.xMin, -0.2f, c.yMin), new Vector3(c.xMax, 0f, c.yMax));
            mb.Box(wall, new Vector3(c.xMin, 0, c.yMin), new Vector3(c.xMax, 2.3f, c.yMin + 0.05f));
            mb.Box(wall, new Vector3(c.xMin, 0, c.yMin), new Vector3(c.xMin + 0.05f, 2.3f, c.yMax));
            mb.Box(wall, new Vector3(c.xMax - 0.05f, 0, c.yMin), new Vector3(c.xMax, 2.3f, c.yMax));
            mb.Box(wall, new Vector3(c.xMin, 2.3f, c.yMin), new Vector3(c.xMax, 2.4f, c.yMax));
            mb.Box(wall, new Vector3(c.xMin, DoorH + 0.05f, c.yMax - 0.05f), new Vector3(c.xMax, 2.3f, c.yMax));
            mb.Box(wall, new Vector3(c.xMin, 0, c.yMax - 0.05f), new Vector3(DoorX0 + 0.02f, 2.3f, c.yMax));
            mb.Box(wall, new Vector3(DoorX1 - 0.02f, 0, c.yMax - 0.05f), new Vector3(c.xMax, 2.3f, c.yMax));
            mb.Box(Mats.Glass, new Vector3(c.xMin + 0.06f, 0.9f, c.yMin + 0.06f), new Vector3(c.xMax - 0.06f, 2.0f, c.yMin + 0.07f));   // mirror
            mb.Box(Mats.Metal, new Vector3(c.xMin + 0.06f, 0.9f, c.yMin + 0.06f), new Vector3(c.xMax - 0.06f, 0.95f, c.yMin + 0.15f)); // handrail
            mb.Box(Mats.LampOn, new Vector3(2.3f, 2.28f, 9.2f), new Vector3(3.0f, 2.3f, 10.2f));
            var built = mb.Build("Cabin mesh", cabin, true);
            built.isStatic = false;
            var l = new GameObject("Cabin light").AddComponent<Light>();
            l.transform.SetParent(cabin, false);
            l.transform.localPosition = new Vector3(2.65f, 2.1f, 9.85f);
            l.type = LightType.Point; l.range = 4f; l.intensity = 0.6f; l.color = new Color(1f, 0.93f, 0.8f);

            // floor buttons on the right-hand wall inside the cabin
            for (int lv = Bottom; lv <= Top; lv++)
            {
                int level = lv;
                float by = 0.95f + (lv - Bottom) * 0.13f;
                var b = new MeshBuilder();
                b.Box(Mats.PaintYellow, new Vector3(c.xMax - 0.09f, by, 10.25f), new Vector3(c.xMax - 0.05f, by + 0.09f, 10.36f));
                var bgo = b.Build($"Lift button {HouseName} {Short(level)}", cabin, true);
                bgo.isStatic = false;
                var it = bgo.AddComponent<Interactable>();
                it.Prompt = () => level == current && state == State.Open ? $"Lift: you are on {Site.FloorName(level)}" : $"Lift: go to {Site.FloorName(level)}";
                it.OnUse = () => Request(level, true);
                var label = new GameObject("label");
                label.transform.SetParent(cabin, false);
                label.transform.localPosition = new Vector3(c.xMax - 0.1f, by + 0.045f, 10.15f);
                label.transform.localRotation = Quaternion.Euler(0, 90, 0);
                Boat.AddLabel(label.transform, Short(level), Vector3.zero, Quaternion.identity, 0.012f, new Color(0.1f, 0.1f, 0.1f));
            }

            // landing doors and call buttons
            for (int lv = Bottom; lv <= Top; lv++)
            {
                float y = Site.LevelY(lv);
                var left = Panel($"Lift door L {lv}", new Vector3(DoorX0, y, DoorZ - 0.03f), (DoorX1 - DoorX0) / 2);
                var right = Panel($"Lift door R {lv}", new Vector3((DoorX0 + DoorX1) / 2, y, DoorZ - 0.03f), (DoorX1 - DoorX0) / 2);
                doors[lv] = (left, right);
                int level = lv;
                var b = new MeshBuilder();
                b.Box(Mats.Black, new Vector3(3.45f, y + 1.0f, 10.88f), new Vector3(3.62f, y + 1.3f, 10.93f));
                b.Box(Mats.LampOn, new Vector3(3.5f, y + 1.1f, 10.93f), new Vector3(3.57f, y + 1.2f, 10.945f));
                var cgo = b.Build($"Lift call {HouseName} {lv}", transform, true);
                cgo.isStatic = false;
                var it = cgo.AddComponent<Interactable>();
                it.Prompt = () => current == level && state == State.Open ? "" : "Call the lift";
                it.OnUse = () => Request(level, false);
                // floor indicator above the doors
                var ind = new GameObject($"Lift indicator {lv}");
                ind.transform.SetParent(transform, false);
                ind.transform.localPosition = new Vector3((DoorX0 + DoorX1) / 2, y + 2.3f, 10.95f);
                Boat.AddLabel(ind.transform, "LIFT", Vector3.zero, Quaternion.identity, 0.02f, new Color(0.1f, 0.9f, 0.3f));
            }
            cabinY = Site.LevelY(current);
            cabin.localPosition = new Vector3(0, cabinY, 0);
            doorOpen = 1f;
            ApplyDoors();
        }

        static string Short(int level) => level switch { -1 => "K", 0 => "E", 5 => "DG", _ => level.ToString() };

        Transform Panel(string name, Vector3 pos, float width)
        {
            var mb = new MeshBuilder();
            mb.Box(Mats.Metal, new Vector3(0, 0, -0.025f), new Vector3(width, DoorH, 0.025f));
            var go = mb.Build(name, transform, true);
            go.isStatic = false;
            go.transform.localPosition = pos;
            return go.transform;
        }

        void Request(int level, bool fromInside)
        {
            var gm = GameManager.I;
            if (level == Bottom && gm.Flood != null && gm.Flood.Underground > Site.LevelY(Bottom) + 0.35f)
            {
                gm.Toast("The lift won't go down: there is water in the shaft.");
                Audio.Sfx.Play(Audio.Sfx.Locked, transform.position);
                return;
            }
            Audio.Sfx.Play(Audio.Sfx.Beep, transform.position + Vector3.up * Site.LevelY(level), 0.4f);
            if (state == State.Moving) { gm.Toast("The lift is on its way."); return; }
            if (level == current)
            {
                if (state != State.Open) state = State.Opening;
                holdUntil = Time.time + 3f;
                return;
            }
            target = level;
            state = State.Closing;
            if (fromInside) gm.Toast($"Lift going to {Site.FloorName(level)}");
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (state)
            {
                case State.Closing:
                    doorOpen = Mathf.MoveTowards(doorOpen, 0, dt * 1.4f);
                    if (doorOpen <= 0) { GatherGroup(); state = State.Moving; hum = hum ?? Audio.Sfx.Loop(cabin.gameObject, Audio.Sfx.Engine, 0f, true); }
                    break;
                case State.Moving:
                {
                    float goal = Site.LevelY(target);
                    float next = Mathf.MoveTowards(cabinY, goal, Speed * dt);
                    float delta = next - cabinY;
                    var riders = Riders();
                    cabinY = next;
                    cabin.localPosition = new Vector3(0, cabinY, 0);
                    Carry(riders, delta);
                    if (hum) { hum.volume = 0.12f; hum.pitch = 0.45f; }
                    // the indicator follows the cabin
                    current = Site.LevelAt(cabinY + 0.7f);
                    if (Mathf.Approximately(next, goal))
                    {
                        current = target;
                        state = State.Opening;
                        holdUntil = Time.time + 6f;
                        if (hum) hum.volume = 0f;
                        Audio.Sfx.Play(Audio.Sfx.Beep, cabin.position, 0.5f);
                    }
                    break;
                }
                case State.Opening:
                    doorOpen = Mathf.MoveTowards(doorOpen, 1, dt * 1.4f);
                    if (doorOpen >= 1) state = State.Open;
                    break;
            }
            ApplyDoors();
        }

        void ApplyDoors()
        {
            float w = (DoorX1 - DoorX0) / 2;
            foreach (var kv in doors)
            {
                float o = kv.Key == current && state != State.Moving ? doorOpen : 0f;
                var (l, r) = kv.Value;
                l.localPosition = new Vector3(DoorX0 - o * (w - 0.05f), Site.LevelY(kv.Key), DoorZ - 0.03f);
                r.localPosition = new Vector3(DoorX0 + w + o * (w - 0.05f), Site.LevelY(kv.Key), DoorZ - 0.03f);
            }
        }

        bool InCabin(Vector3 world, float margin = 0.05f)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            return p.x > Cabin.xMin - margin && p.x < Cabin.xMax + margin && p.z > Cabin.yMin - margin && p.z < Cabin.yMax + 0.1f &&
                   p.y > cabinY - 0.6f && p.y < cabinY + 2.0f;
        }

        /// <summary>
        /// When you ride with followers waiting by the lift on the same floor, they squeeze in with you
        /// instead of being left behind (and trying to follow you up the empty shaft).
        /// </summary>
        void GatherGroup()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Player == null || !InCabin(gm.Player.transform.position)) return;
            Vector3 centre = transform.TransformPoint(new Vector3(Cabin.center.x, cabinY, Cabin.center.y));
            int k = 0;
            Vector3 Spot()
            {
                // a 3 x 3 grid in the cabin, the player's own place left free
                float fx = Mathf.Lerp(Cabin.xMin + 0.4f, Cabin.xMax - 0.4f, (k % 3) / 2f);
                float fz = Mathf.Lerp(Cabin.yMin + 0.4f, Cabin.yMax - 0.5f, (k / 3 % 3) / 2f);
                k++;
                return transform.TransformPoint(new Vector3(fx, cabinY + 0.02f, fz));
            }
            foreach (var n in gm.Followers)
            {
                if (InCabin(n.transform.position)) continue;
                Vector3 d = n.transform.position - centre;
                if (Mathf.Abs(d.y) > 1.6f || new Vector2(d.x, d.z).magnitude > 12f) continue;
                n.transform.position = Spot();
                if (n.Pet != null && !n.Pet.Boarded) n.Pet.transform.position = Spot();
            }
            Physics.SyncTransforms();
        }

        readonly List<Transform> riders = new List<Transform>();

        /// <summary>Who stands in the cabin right now (checked before the cabin moves).</summary>
        List<Transform> Riders()
        {
            riders.Clear();
            var gm = GameManager.I;
            if (gm.Player != null && InCabin(gm.Player.transform.position)) riders.Add(gm.Player.transform);
            foreach (var n in gm.Followers) if (InCabin(n.transform.position)) riders.Add(n.transform);
            foreach (var a in Animal.All) if (!a.Boarded && InCabin(a.transform.position)) riders.Add(a.transform);
            return riders;
        }

        /// <summary>Moves whoever stands in the cabin together with it.</summary>
        void Carry(List<Transform> who, float dy)
        {
            if (Mathf.Approximately(dy, 0)) return;
            var gm = GameManager.I;
            var up = transform.up * dy;
            foreach (var t in who)
            {
                if (gm.Player != null && t == gm.Player.transform) gm.Player.Carry(up);
                else t.position += up;
            }
            Physics.SyncTransforms();
        }
    }
}
