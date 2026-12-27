using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>A moored motorboat. Only the SPREEPERLE has a key you can find.</summary>
    public class Boat : MonoBehaviour
    {
        public string BoatName;
        public bool IsEscapeBoat;
        public bool Paddle;                              // a stand-up paddle board: no key, one person, slow, standing
        Transform paddleTf;
        public static readonly List<Boat> Sups = new List<Boat>();
        public Transform Seat;
        // secret-party boats (Gameplay/PartyCast.cs): usable once someone has told you about them (a GameManager flag)
        public string KeyFlag;                           // null: an ordinary boat
        public string LockedPrompt, ReadyPrompt, LockedText, BoardText;
        public float TopSpeed;                           // 0: the default for the kind
        public bool Silent;                              // rowed, pedalled or sailed: no engine
        public List<Vector3> Seats;                      // passenger places (boat-local); null: the SPREEPERLE's
        public bool Driving { get; private set; }
        float speed, yawVel;
        public float? TestThrottle, TestSteer;          // capture tests drive the boat without a keyboard
        AudioSource engine;
        WorldBuilder world;
        Vector3 rescue;

        public static Boat Create(Transform parent, string name, Vector3 pos, float yaw, Material hullColor, bool escape, WorldBuilder world)
        {
            var go = new GameObject("Boat " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var b = go.AddComponent<Boat>();
            // it moves every frame: a kinematic body, so PhysX doesn't rebuild a 'static' mesh collider each frame (stutter)
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            b.BoatName = name;
            b.IsEscapeBoat = escape;
            b.world = world;

            var mb = new MeshBuilder();
            float L = escape ? 7.6f : 6f + (name.Length % 3), B = escape ? 2.7f : 2.3f;
            BuildHull(mb, L, B, hullColor);
            // cabin with windscreen
            mb.Box(Mats.HullWhite, new Vector3(-B * 0.35f, 0.9f, -0.6f), new Vector3(B * 0.35f, 1.7f, 1.4f));
            mb.Box(Mats.Glass, new Vector3(-B * 0.33f, 1.7f, 0.4f), new Vector3(B * 0.33f, 2.2f, 1.35f));
            mb.Box(Mats.HullWhite, new Vector3(-B * 0.36f, 2.2f, -0.6f), new Vector3(B * 0.36f, 2.3f, 1.45f));
            // seats & console
            mb.Box(Mats.Fabric(new Color(0.2f, 0.25f, 0.3f)), new Vector3(-0.5f, 0.6f, -1.6f), new Vector3(0.5f, 1.0f, -0.9f));
            // teak deck a few cm above the hull top (sharing the hull's top plane made the two flicker), white gunwales
            // along both sides and the stern, a steel rail round the bow
            mb.Box(Mats.Wood, new Vector3(-B * 0.42f, 0.6f, -L * 0.45f), new Vector3(B * 0.42f, 0.64f, L * 0.15f));
            float hb = B * 0.5f, bowZ = L * 0.15f;
            mb.Box(Mats.HullWhite, new Vector3(-hb, 0.6f, -L * 0.5f), new Vector3(-hb + 0.09f, 0.95f, bowZ));
            mb.Box(Mats.HullWhite, new Vector3(hb - 0.09f, 0.6f, -L * 0.5f), new Vector3(hb, 0.95f, bowZ));
            mb.Box(Mats.HullWhite, new Vector3(-hb, 0.6f, -L * 0.5f), new Vector3(hb, 0.95f, -L * 0.5f + 0.09f));
            mb.Box(Mats.HullWhite, new Vector3(-hb, 0.95f, -L * 0.5f), new Vector3(-hb + 0.14f, 0.98f, bowZ));       // capping
            mb.Box(Mats.HullWhite, new Vector3(hb - 0.14f, 0.98f - 0.03f, -L * 0.5f), new Vector3(hb, 0.98f, bowZ));
            foreach (float sx in new[] { -1f, 1f })
            {
                mb.Wall(Mats.Metal, new Vector2(sx * (hb - 0.05f), bowZ), new Vector2(0, L * 0.5f - 0.15f), 1.05f, 1.09f, 0.04f);
                for (int k = 0; k <= 3; k++)
                {
                    var q = Vector2.Lerp(new Vector2(sx * (hb - 0.05f), bowZ), new Vector2(0, L * 0.5f - 0.15f), k / 3f);
                    float y0 = Mathf.Lerp(0.6f, 0.75f, k / 3f);
                    mb.Box(Mats.Metal, new Vector3(q.x - 0.02f, y0, q.y - 0.02f), new Vector3(q.x + 0.02f, 1.08f, q.y + 0.02f));
                }
            }
            if (escape)
            {
                // cushioned benches for the passengers (tops at 0.98 m): a row behind the helm, beside the helm,
                // ledges along the cabin and a pad on the bow
                var cushion = Mats.Fabric(new Color(0.85f, 0.83f, 0.78f));
                mb.Box(cushion, new Vector3(-1.15f, 0.64f, -2.75f), new Vector3(1.15f, 0.98f, -2.3f));
                foreach (float sx in new[] { -1f, 1f })
                {
                    mb.Box(cushion, new Vector3(sx > 0 ? 0.7f : -1.2f, 0.64f, -1.5f), new Vector3(sx > 0 ? 1.2f : -0.7f, 0.98f, -1.1f));
                    mb.Box(cushion, new Vector3(sx > 0 ? 0.97f : -1.26f, 0.64f, -0.5f), new Vector3(sx > 0 ? 1.26f : -0.97f, 0.98f, 1.0f));
                }
                mb.Box(cushion, new Vector3(-0.32f, 0.64f, 1.5f), new Vector3(0.32f, 0.98f, 2.65f));
            }
            // stern bench across the back
            mb.Box(Mats.Fabric(new Color(0.2f, 0.25f, 0.3f)), new Vector3(-hb + 0.1f, 0.64f, -L * 0.5f + 0.1f), new Vector3(hb - 0.1f, 1.0f, -L * 0.5f + 0.55f));
            // outboard motor
            mb.Box(Mats.Black, new Vector3(-0.3f, 0.3f, -L * 0.5f - 0.6f), new Vector3(0.3f, 1.3f, -L * 0.5f));
            var hull = mb.Build("Hull", go.transform, true);
            hull.isStatic = false;

            AddLabel(go.transform, name, new Vector3(B * 0.5f + 0.02f, 0.55f, L * 0.18f), Quaternion.Euler(0, -90, 0));
            AddLabel(go.transform, name, new Vector3(-B * 0.5f - 0.02f, 0.55f, L * 0.18f), Quaternion.Euler(0, 90, 0));

            var seat = new GameObject("Seat");
            seat.transform.SetParent(go.transform, false);
            seat.transform.localPosition = new Vector3(0, 1.0f, -1.25f);
            b.Seat = seat.transform;

            var inter = hull.AddComponent<Interactable>();
            inter.Prompt = () => b.Driving ? "" : b.IsEscapeBoat ? (GameManager.I.Has("boatkey") ? "Start the SPREEPERLE" : $"{name}: ignition locked") : $"{name}: no key";
            inter.OnUse = b.TryBoard;
            return b;
        }

        /// <summary>
        /// A stand-up paddle board (SUP) left at the water: 3.4 m inflatable board with a deck pad and a fin, the paddle
        /// lying on it. Anyone can take it, it carries one person standing, and it is slow, but it floats.
        /// </summary>
        public static Boat CreateSup(Transform parent, string name, Vector3 pos, float yaw, Color colour, WorldBuilder world)
        {
            var go = new GameObject("SUP " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var b = go.AddComponent<Boat>();
            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            b.BoatName = name; b.Paddle = true; b.world = world;

            var mb = new MeshBuilder();
            var skin = Mats.Colored(colour, 0.55f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.5f);
            float hw = 0.42f, hz = 1.45f, t = 0.15f;
            mb.Box(skin, new Vector3(-hw, 0, -hz), new Vector3(hw, t, hz));
            // rounded nose and tail: narrowing boxes
            for (int k = 1; k <= 4; k++)
            {
                float w2 = hw * (1f - k * 0.2f), z0 = hz + (k - 1) * 0.1f, z1 = hz + k * 0.1f;
                mb.Box(skin, new Vector3(-w2, 0.01f * k, z0), new Vector3(w2, t + 0.01f * k, z1));
                float w3 = hw * (1f - k * 0.12f);
                mb.Box(skin, new Vector3(-w3, 0, -hz - k * 0.06f), new Vector3(w3, t, -hz - (k - 1) * 0.06f));
            }
            mb.Box(white, new Vector3(-hw - 0.005f, 0.05f, -hz), new Vector3(hw + 0.005f, 0.08f, hz));          // rail stripe
            mb.Box(Mats.Fabric(new Color(0.15f, 0.15f, 0.16f)), new Vector3(-0.32f, t, -0.9f), new Vector3(0.32f, t + 0.012f, 0.6f));   // deck pad
            mb.Box(Mats.Black, new Vector3(-0.01f, -0.18f, -hz + 0.1f), new Vector3(0.01f, 0f, -hz + 0.35f));  // fin
            var hull = mb.Build("Board", go.transform, true);
            hull.isStatic = false;

            // the paddle: lying on the board until you take it
            var pm = new MeshBuilder();
            pm.Box(Mats.Black, new Vector3(-0.015f, -0.015f, -0.9f), new Vector3(0.015f, 0.015f, 0.95f));
            pm.Box(Mats.Black, new Vector3(-0.06f, -0.015f, 0.92f), new Vector3(0.06f, 0.015f, 0.98f));    // T-grip
            pm.Box(Mats.Colored(colour * 0.8f, 0.5f), new Vector3(-0.1f, -0.01f, -1.35f), new Vector3(0.1f, 0.01f, -0.9f));   // blade
            var paddle = pm.Build("Paddle", go.transform, false);
            paddle.transform.localPosition = new Vector3(0.12f, t + 0.03f, 0.1f);
            b.paddleTf = paddle.transform;

            var seat = new GameObject("Stand");
            seat.transform.SetParent(go.transform, false);
            seat.transform.localPosition = new Vector3(0, t + 0.01f, -0.15f);
            b.Seat = seat.transform;

            var inter = hull.AddComponent<Interactable>();
            inter.Prompt = () => b.Driving ? "" : $"Take the paddle board ({name})";
            inter.OnUse = b.TryBoard;
            Sups.Add(b);
            return b;
        }

        /// <summary>
        /// Turns a hand-built vessel into a boat you can take once its <paramref name="keyFlag"/> is set: the root
        /// gets a kinematic body, <paramref name="hull"/> (with its collider) the prompt.
        /// </summary>
        public static Boat Custom(GameObject root, GameObject hull, Transform seat, string name, string keyFlag, float topSpeed, bool silent, WorldBuilder world)
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
            var b = root.AddComponent<Boat>();
            b.BoatName = name; b.KeyFlag = keyFlag; b.TopSpeed = topSpeed; b.Silent = silent; b.world = world; b.Seat = seat;
            hull.isStatic = false;
            var inter = hull.AddComponent<Interactable>();
            inter.Prompt = () => b.Driving ? "" : GameManager.I != null && GameManager.I.Is(b.KeyFlag) ? b.ReadyPrompt : b.LockedPrompt;
            inter.OnUse = b.TryBoard;
            return b;
        }

        static void BuildHull(MeshBuilder mb, float L, float B, Material side)
        {
            // simple planing hull: box aft section + wedge bow, deck at y=0.6, keel at -0.5
            float bowStart = L * 0.15f, half = L * 0.5f, y0 = -0.5f, y1 = 0.6f, hb = B * 0.5f;
            mb.Box(side, new Vector3(-hb, y0 + 0.25f, -half), new Vector3(hb, y1, bowStart));
            mb.Box(Mats.HullWhite, new Vector3(-hb + 0.25f, y0, -half), new Vector3(hb - 0.25f, y0 + 0.25f, bowStart));
            Vector3 tip = new Vector3(0, y1 + 0.15f, half), tipLow = new Vector3(0, y0 + 0.4f, half - 0.4f);
            Vector3 l1 = new Vector3(-hb, y1, bowStart), r1 = new Vector3(hb, y1, bowStart);
            Vector3 l0 = new Vector3(-hb, y0 + 0.25f, bowStart), r0 = new Vector3(hb, y0 + 0.25f, bowStart);
            mb.Triangle(side, r0, r1, tip, Vector2.zero, Vector2.up, Vector2.right);
            mb.Triangle(side, r0, tip, tipLow, Vector2.zero, Vector2.up, Vector2.right);
            mb.Triangle(side, l1, l0, tip, Vector2.zero, Vector2.up, Vector2.right);
            mb.Triangle(side, tip, l0, tipLow, Vector2.zero, Vector2.up, Vector2.right);
            mb.Triangle(Mats.HullWhite, l1, tip, r1, Vector2.zero, Vector2.up, Vector2.right);
            mb.Triangle(side, l0, r0, tipLow, Vector2.zero, Vector2.up, Vector2.right);
        }

        public static void AddLabel(Transform parent, string text, Vector3 localPos, Quaternion rot, float size = 0.06f, Color? color = null)
        {
            var go = new GameObject("Label " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial(tm.font);
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = color ?? new Color(0.1f, 0.15f, 0.35f);
        }

        static Material textMat;
        /// <summary>Depth-tested material for 3D labels (falls back to the font's own material).</summary>
        static Material TextMaterial(Font font)
        {
            if (textMat != null) return textMat;
            var t = Resources.Load<Material>("Materials/Text");
            if (t == null) return font.material;
            textMat = new Material(t) { mainTexture = font.material.mainTexture };
            return textMat;
        }

        /// <summary>
        /// Places on deck for passengers (boat-local), all inside the hull and facing forward: the stern bench, a row
        /// on the deck behind the helm, beside the helm, along the cabin and two on the bow's centre line.
        /// </summary>
        public List<Vector3> PassengerSeats()
        {
            if (Seats != null) return new List<Vector3>(Seats);
            var seats = new List<Vector3>();
            float sternZ = -3.8f + 0.35f;                                   // escape boat: L 7.6
            foreach (var x in new[] { -0.85f, -0.28f, 0.28f, 0.85f }) seats.Add(new Vector3(x, 0.5f, sternZ));   // on the stern bench (hips 0.5 m above the root)
            foreach (var x in new[] { -0.85f, -0.28f, 0.28f, 0.85f }) seats.Add(new Vector3(x, 0.48f, -2.5f));
            foreach (var x in new[] { -0.95f, 0.95f }) seats.Add(new Vector3(x, 0.48f, -1.3f));
            foreach (var z in new[] { -0.25f, 0.75f })
                foreach (var x in new[] { -1.12f, 1.12f }) seats.Add(new Vector3(x, 0.48f, z));
            seats.Add(new Vector3(0f, 0.48f, 1.75f));
            seats.Add(new Vector3(0f, 0.48f, 2.4f));
            return seats;
        }

        void TryBoard()
        {
            var gm = GameManager.I;
            if (Driving) return;
            if (KeyFlag != null)
            {
                if (!gm.Is(KeyFlag))
                {
                    gm.Toast(LockedText);
                    Audio.Sfx.Play(Audio.Sfx.Locked, transform.position);
                    return;
                }
                Driving = true;
                rescue = gm.RescuePoint;
                if (!Silent) engine = Audio.Sfx.Loop(gameObject, Audio.Sfx.Engine, 0.4f, true);
                gm.Player.EnterBoat(this);
                if (Seats != null && Seats.Count > 0) gm.BoardFollowers(this, 15f);
                gm.SetObjective("Get to the rescue ship on the Spree, east of Insel der Jugend.\nW/S forward/back · A/D steer", rescue, "Rescue ship");
                gm.Toast(BoardText, 5f);
                return;
            }
            if (Paddle)
            {
                Driving = true;
                rescue = gm.RescuePoint;
                gm.Player.EnterBoat(this);
                gm.SetObjective("Paddle to the rescue ship on the Spree, east of Insel der Jugend.\nW/S paddle · A/D steer. Slow, so keep going!", rescue, "Rescue ship");
                gm.Toast("You stand up on the board. Wobbly, slow, but it floats.");
                gm.Toast(gm.PartnerSaved || gm.SavedNeighbours > 0 ? "The board carries only you. The others have to find another way." : "Just you and the paddle.", 5f);
                return;
            }
            if (!IsEscapeBoat)
            {
                gm.Toast($"The {BoatName} is locked. No key, no chance.");
                Audio.Sfx.Play(Audio.Sfx.Locked, transform.position);
                return;
            }
            if (!gm.Has("boatkey"))
            {
                gm.Toast("The ignition needs a key. Jonas said the key is somewhere he explained in his flat.");
                Audio.Sfx.Play(Audio.Sfx.Locked, transform.position);
                return;
            }
            Driving = true;
            rescue = gm.RescuePoint;
            engine = Audio.Sfx.Loop(gameObject, Audio.Sfx.Engine, 0.5f, true);
            gm.Player.EnterBoat(this);
            gm.BoardFollowers(this);
            int n = gm.SavedNeighbours;
            gm.SetObjective("Get to the rescue ship on the Spree, east of Insel der Jugend.\nW/S throttle · A/D steer", rescue, "Rescue ship");
            gm.Toast("The engine coughs, then roars.");
            gm.Toast(n > 0 ? $"{n} neighbour{(n > 1 ? "s" : "")} on board" + (gm.PartnerSaved ? $", and {gm.CompanionName}." : ".") : (gm.PartnerSaved ? $"{gm.CompanionName} jumps in next to you." : "You are alone on the boat."), 5f);
        }

        float lastBump;
        static readonly Collider[] hits = new Collider[24];
        Vector3 hullHalf;

        /// <summary>Would the hull, moved to <paramref name="next"/>, run into anything solid above or just below the waterline?</summary>
        bool Blocked(Vector3 next, float water)
        {
            if (hullHalf == Vector3.zero)
            {
                // the hull's size from its own meshes, measured in the boat's frame
                var b = new Bounds(Vector3.zero, Vector3.zero);
                foreach (var mf in GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    var mb = mf.sharedMesh.bounds;
                    var m = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    for (int i = 0; i < 8; i++)
                        b.Encapsulate(m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                }
                hullHalf = new Vector3(Mathf.Clamp(b.extents.x * 0.85f, 0.8f, 3f), 0.7f, Mathf.Clamp(b.extents.z * 0.9f, 2f, 9f));
            }
            var centre = new Vector3(next.x, water + 0.25f, next.z);
            int n = Physics.OverlapBoxNonAlloc(centre, hullHalf, hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i];
                if (c is TerrainCollider || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<CharacterController>() || c.GetComponentInParent<Npc>()) continue;
                return true;
            }
            return false;
        }

        /// <summary>Test hook: would this hull hit something with its centre at <paramref name="at"/> (water level given)?</summary>
        public bool WouldHit(Vector3 at, float water) => Blocked(at, water);

        void Update()
        {
            var gm = GameManager.I;
            float water = gm && gm.Flood ? gm.Flood.LevelAt(transform.position) : 0f;
            if (!Driving)
            {
                // moored: bob gently on the water (jetty lines are slack enough)
                var p = transform.position;
                p.y = water + 0.05f + Mathf.Sin(Time.time * 1.3f + p.x) * 0.06f;
                transform.position = p;
                return;
            }
            if (gm.Phase != Phase.Playing) { speed = Mathf.MoveTowards(speed, 0, 5 * Time.deltaTime); }
            else
            {
                float throttle = TestThrottle ?? (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 0.5f : 0f);
                float steer = TestSteer ?? (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                float top = TopSpeed > 0f ? TopSpeed : Paddle ? 4.2f : 21f;
                speed = Mathf.MoveTowards(speed, throttle * top, (throttle != 0 ? (Paddle ? 1.6f : 6f) : (Paddle ? 0.8f : 3f)) * Time.deltaTime);
                float turn = Paddle ? 38f : Mathf.Lerp(25f, 55f, Mathf.Abs(speed) / 21f);
                yawVel = Mathf.Lerp(yawVel, steer * turn * (Paddle ? 1f : Mathf.Sign(speed + 0.01f)), 4f * Time.deltaTime);
            }
            transform.Rotate(0, yawVel * Time.deltaTime, 0, Space.World);
            Vector3 fwd = transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 next = transform.position + fwd * speed * Time.deltaTime;
            // run aground: check ground just ahead of the bow
            Vector3 probe = next + fwd * Mathf.Sign(speed) * (Paddle ? 2f : 4.5f);
            float ground = world != null ? world.GroundAt(probe.x, probe.z) : -10f;
            if (ground > gm.Flood.LevelAt(probe) - (Paddle ? 0.2f : 0.5f))
            {
                speed *= -0.25f;
                next = transform.position;
                gm.Toast("Too shallow!", 1f);
            }
            else if (Mathf.Abs(speed) > 0.05f && Blocked(next, water) && !Blocked(transform.position, water))   // already touching (casting off): let it pull away
            {
                // piers, jetties, bridge piers, moored boats, quay walls: the hull bumps off them
                if (Mathf.Abs(speed) > 4f) Audio.Sfx.Play(Audio.Sfx.Splash, transform.position, 0.5f);
                speed *= -0.3f;
                next = transform.position;
                if (Time.time - lastBump > 1.5f) { gm.Toast("Bump! You can't get through there.", 1.2f); lastBump = Time.time; }
            }
            next.y = water + 0.1f + Mathf.Sin(Time.time * 2f) * 0.05f;
            transform.position = next;
            transform.rotation = Quaternion.Euler(-Mathf.Abs(speed) * 0.35f, transform.eulerAngles.y, Mathf.Sin(Time.time * 1.7f) * 1.5f - yawVel * 0.05f);
            if (engine) engine.pitch = 0.8f + Mathf.Abs(speed) / 21f * 0.9f;
            if (Paddle)
            {
                // the paddle in your hands: dip on one side, pull back, swing over to the other
                transform.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.9f) * 2.5f, transform.eulerAngles.y, Mathf.Sin(Time.time * 1.3f) * 3f);
                if (paddleTf)
                {
                    float ph = Time.time * (Mathf.Abs(speed) > 0.3f || yawVel * yawVel > 4f ? 2.4f : 0.6f);
                    float side = Mathf.Sign(Mathf.Sin(ph * 0.5f));
                    paddleTf.localPosition = new Vector3(side * 0.42f, 1.05f, -0.05f + Mathf.Sin(ph) * 0.35f);
                    paddleTf.localRotation = Quaternion.Euler(-70f + Mathf.Cos(ph) * 18f, 0, side * -12f);
                }
            }

            if (gm.Phase == Phase.Playing && Vector3.Distance(new Vector3(next.x, 0, next.z), new Vector3(rescue.x, 0, rescue.z)) < 40f)
            {
                gm.Player.Rescued = true;
                gm.Win();
            }
        }

        /// <summary>The ship you need to reach. Big, bright and impossible to miss.</summary>
        public static GameObject CreateRescueShip(Transform parent, Vector3 pos, float yaw)
        {
            var go = new GameObject("Rescue ship");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var mb = new MeshBuilder();
            var blue = Mats.Colored(new Color(0.08f, 0.2f, 0.55f), 0.5f);
            mb.Box(blue, new Vector3(-6, -2, -30), new Vector3(6, 3, 26));
            mb.Box(blue, new Vector3(-4, -2, 26), new Vector3(4, 3, 31));
            mb.Box(Mats.HullWhite, new Vector3(-5, 3, -22), new Vector3(5, 9, 0));
            mb.Box(Mats.HullWhite, new Vector3(-4, 9, -18), new Vector3(4, 12, -6));
            mb.Box(Mats.Glass, new Vector3(-4.05f, 10, -6.5f), new Vector3(4.05f, 11.5f, -5.9f));
            mb.Box(Mats.PaintYellow, new Vector3(-6.2f, 2.6f, -30.2f), new Vector3(6.2f, 3.2f, 31.2f));
            mb.Box(Mats.Metal, new Vector3(-0.3f, 12, -13), new Vector3(0.3f, 20, -12.4f));
            var hull = mb.Build("Hull", go.transform, true);
            hull.isStatic = false;
            AddLabel(go.transform, "RETTUNG · RESCUE", new Vector3(6.05f, 1.2f, 4), Quaternion.Euler(0, -90, 0), 0.25f, Color.white);
            AddLabel(go.transform, "RETTUNG · RESCUE", new Vector3(-6.05f, 1.2f, 4), Quaternion.Euler(0, 90, 0), 0.25f, Color.white);
            // flashing beacons
            for (int i = 0; i < 2; i++)
            {
                var l = new GameObject("Beacon").AddComponent<Light>();
                l.transform.SetParent(go.transform, false);
                l.transform.localPosition = new Vector3(i == 0 ? -3 : 3, 13, -12);
                l.type = LightType.Point;
                l.range = 60;
                l.color = new Color(1f, 0.55f, 0.1f);
                l.gameObject.AddComponent<Blinker>().Offset = i * 0.5f;
            }
            go.AddComponent<Bobber>();
            return go;
        }
    }

    public class Blinker : MonoBehaviour
    {
        public float Offset, Period = 1f, Intensity = 6f;
        Light l;
        void Awake() => l = GetComponent<Light>();
        void Update() { if (l) l.intensity = ((Time.time / Period + Offset) % 1f) < 0.5f ? Intensity : 0f; }
    }

    public class Bobber : MonoBehaviour
    {
        float baseY = float.NaN;
        void Update()
        {
            var gm = GameManager.I;
            float water = gm && gm.Flood ? gm.Flood.LevelAt(transform.position) : 0f;
            if (float.IsNaN(baseY)) baseY = 0;
            var p = transform.position;
            p.y = water + Mathf.Sin(Time.time * 0.6f) * 0.2f;
            transform.position = p;
        }
    }
}
