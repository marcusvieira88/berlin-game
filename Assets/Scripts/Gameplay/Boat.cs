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
            b.paddleRestPos = paddle.transform.localPosition; b.paddleRestRot = paddle.transform.localRotation;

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

        Vector3 paddleRestPos; Quaternion paddleRestRot;

        /// <summary>
        /// Get off, like the bike's [B]: only slow, and only where there is dry ground or a jetty within a few metres
        /// of the hull. The boat stays where it is, bobbing; [E] on it gets you back in. Passengers climb out with you.
        /// </summary>
        public void Leave()
        {
            var gm = GameManager.I;
            if (!Driving || gm == null) return;
            if (Mathf.Abs(speed) > 3f) { gm.Toast("Slow down first (S), then [B].", 1.5f); return; }
            if (!LandingSpot(out var at, out float faceYaw))
            {
                gm.Toast("No shore or jetty close enough to step onto. Steer up to land, then [B].", 2.5f);
                return;
            }
            Driving = false;
            speed = 0; yawVel = 0;
            TestThrottle = null; TestSteer = null;
            if (engine) { Destroy(engine); engine = null; }
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            if (Paddle && paddleTf) { paddleTf.localPosition = paddleRestPos; paddleTf.localRotation = paddleRestRot; }
            gm.Player.ExitBoat(at, faceYaw);
            gm.UnboardFollowers(this, at, faceYaw);
            gm.Toast(Paddle ? "You step off the board and lay the paddle on it. [E] to paddle on." : $"You climb out of the {BoatName}. It stays here: [E] on it to get back in.", 3.5f);
        }

        static readonly Collider[] standHits = new Collider[16];
        static readonly RaycastHit[] downHits = new RaycastHit[12];
        public static string LastLandingWhy = "", LastBlocker = "";
        /// <summary>The nearest place beside the hull where you can stand: dry ground or a jetty deck, with head room.</summary>
        public bool LandingSpot(out Vector3 at, out float faceYaw)
        {
            var gm = GameManager.I;
            Vector3 c = transform.position;
            float water = gm && gm.Flood ? gm.Flood.LevelAt(c) : 0f;
            float best = float.MaxValue; at = c; faceYaw = transform.eulerAngles.y;
            int dry = 0, steep = 0, blocked = 0;
            for (float r = 2f; r <= 11.01f; r += 1f)
            {
                for (int i = 0; i < 24; i++)
                {
                    float a = i * 15f * Mathf.Deg2Rad;
                    var p = c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r;
                    // the highest surface under this point that isn't the boat (the hull may overhang it)
                    // (from just above a step's height: roofs and canopies higher up are no place to land, the head-room check sees them)
                    int nh = Physics.RaycastNonAlloc(new Vector3(p.x, water + 3.6f, p.z), Vector3.down, downHits, 5.6f, ~0, QueryTriggerInteraction.Ignore);
                    RaycastHit hit = default; bool got = false;
                    for (int h = 0; h < nh; h++)
                    {
                        var dh = downHits[h];
                        if (dh.collider.transform.IsChildOf(transform) || dh.collider.GetComponentInParent<Npc>() || dh.collider.GetComponentInParent<CharacterController>()) continue;
                        if (!got || dh.point.y > hit.point.y) { hit = dh; got = true; }
                    }
                    if (!got || hit.point.y < water + 0.05f) continue;
                    dry++;
                    if (hit.normal.y < 0.5f) { steep++; LastBlocker = $"slope {hit.normal.y:0.00} at +{hit.point.y - water:0.0} ({hit.collider.name})"; continue; }
                    if (hit.point.y > water + 3.5f) { steep++; LastBlocker = $"high +{hit.point.y - water:0.0} ({hit.collider.name})"; continue; }   // a quay wall top far above you: not a step
                    int n = Physics.OverlapCapsuleNonAlloc(hit.point + Vector3.up * 0.45f, hit.point + Vector3.up * 1.6f, 0.3f, standHits, ~0, QueryTriggerInteraction.Ignore);
                    bool free = true;
                    for (int k = 0; k < n && free; k++)
                    {
                        var col = standHits[k];
                        if (col is TerrainCollider || col.transform.IsChildOf(transform) || col.GetComponentInParent<Npc>() || col.GetComponentInParent<CharacterController>()) continue;
                        free = false; LastBlocker = col.name;
                    }
                    if (!free) { blocked++; continue; }
                    float d = (hit.point - c).sqrMagnitude;
                    if (d < best) { best = d; at = hit.point + Vector3.up * 0.08f; var dir = hit.point - c; faceYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; }
                }
                if (best < float.MaxValue) return true;
            }
            LastLandingWhy = $"{dry} dry points, {steep} too steep/high, {blocked} without room (last: {LastBlocker})";
            return false;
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

        /// <summary>
        /// The ship you need to reach: a 62 m rescue vessel of the fire brigade and THW, big, bright and impossible to
        /// miss. A red hull with a pointed bow and a black boot-top, railings round the deck, a three-tier white
        /// superstructure with window bands, the wheelhouse with its wrap-round windows, a funnel, a mast with a turning
        /// radar and blue and orange beacons, orange lifeboats in davits, life rafts and rings on the rails, searchlights
        /// sweeping the water, a boarding platform at the stern and the crew in orange vests waving you in.
        /// </summary>
        public static GameObject CreateRescueShip(Transform parent, Vector3 pos, float yaw)
        {
            var go = new GameObject("Rescue ship");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var mb = new MeshBuilder();
            var red = Mats.Colored(new Color(0.72f, 0.1f, 0.08f), 0.45f);
            var white = Mats.HullWhite;
            var grey = Mats.Colored(new Color(0.5f, 0.52f, 0.54f), 0.35f);
            var deck = Mats.Colored(new Color(0.36f, 0.42f, 0.36f), 0.2f);
            var orange = Mats.Colored(new Color(1f, 0.45f, 0.05f), 0.4f);
            var pane = Mats.Colored(new Color(0.09f, 0.13f, 0.17f), 0.9f);      // tinted window bands, opaque so they read from afar
            const float deckY = 3.2f;
            // hull outline (x, z), counter-clockwise from above: square stern, parallel sides, a tapering bow
            var hullPoly = new List<Vector2>
            {
                new Vector2(-5.6f, -31f), new Vector2(5.6f, -31f), new Vector2(5.6f, 14f), new Vector2(5.1f, 21f),
                new Vector2(3.8f, 26f), new Vector2(2f, 29.5f), new Vector2(0f, 31f), new Vector2(-2f, 29.5f),
                new Vector2(-3.8f, 26f), new Vector2(-5.1f, 21f), new Vector2(-5.6f, 14f),
            };
            WorldBuilder.AddWalls(mb, hullPoly, -2.5f, -0.1f, Mats.Black, false);       // the boot-top at the waterline
            WorldBuilder.AddWalls(mb, hullPoly, -0.1f, deckY - 0.6f, red, false);
            WorldBuilder.AddWalls(mb, hullPoly, deckY - 0.6f, deckY + 1.0f, white, false); // white sheer strake and bulwark
            mb.Polygon(deck, hullPoly, deckY, true);
            mb.Polygon(Mats.Black, hullPoly, -2.5f, false);
            // the bulwark's inside face and capping
            for (int i = 0; i < hullPoly.Count; i++)
                mb.Wall(white, hullPoly[i], hullPoly[(i + 1) % hullPoly.Count], deckY + 0.95f, deckY + 1.08f, 0.25f);
            mb.Box(Mats.PaintYellow, new Vector3(-5.66f, deckY - 0.75f, -31.05f), new Vector3(5.66f, deckY - 0.6f, 14f));   // a thin yellow line under the sheer

            // superstructure: three white tiers with dark window bands
            void Tier(float x, float z0, float z1, float y0, float y1, bool windows)
            {
                mb.Box(white, new Vector3(-x, y0, z0), new Vector3(x, y1, z1));
                if (!windows) return;
                float w0 = y0 + (y1 - y0) * 0.35f, w1 = y1 - 0.45f;
                mb.Box(pane, new Vector3(-x - 0.04f, w0, z0 + 0.8f), new Vector3(x + 0.04f, w1, z1 - 0.8f), 0.5f, false, false);
                mb.Box(pane, new Vector3(-x + 0.6f, w0, z1 - 0.04f), new Vector3(x - 0.6f, w1, z1 + 0.04f), 0.5f, false, false);
                mb.Box(white, new Vector3(-x - 0.25f, y1, z0 - 0.25f), new Vector3(x + 0.25f, y1 + 0.18f, z1 + 0.25f));   // deck edge
            }
            Tier(4.7f, -24f, 8f, deckY, deckY + 2.8f, true);
            Tier(4.1f, -18f, 3f, deckY + 2.98f, deckY + 5.6f, true);
            // the wheelhouse: wrap-round slanted windows, the roof overhanging, bridge wings
            float wy = deckY + 5.78f;
            mb.Box(white, new Vector3(-3.5f, wy, -6f), new Vector3(3.5f, wy + 1.1f, 1.2f));
            mb.Quad(pane, new Vector3(-3.5f, wy + 1.1f, 1.2f), new Vector3(-3.5f, wy + 2.9f, 0.6f), new Vector3(3.5f, wy + 2.9f, 0.6f), new Vector3(3.5f, wy + 1.1f, 1.2f));
            mb.Box(pane, new Vector3(-3.5f, wy + 1.1f, -6f), new Vector3(3.5f, wy + 2.9f, 0.6f), 0.5f, false, false);
            mb.Box(white, new Vector3(-3.9f, wy + 2.9f, -6.4f), new Vector3(3.9f, wy + 3.2f, 1.7f));
            mb.Box(white, new Vector3(-5.4f, wy - 0.05f, -2.6f), new Vector3(5.4f, wy + 0.12f, 0.6f));                  // bridge wings
            foreach (float sx in new[] { -1f, 1f })
                mb.Box(Mats.Metal, new Vector3(sx > 0 ? 5.3f : -5.4f, wy + 0.12f, -2.6f), new Vector3(sx > 0 ? 5.4f : -5.3f, wy + 1.1f, 0.6f));
            // the funnel, red with a black top
            mb.Box(white, new Vector3(-1.4f, deckY + 5.6f, -15.5f), new Vector3(1.4f, deckY + 9.5f, -12f));
            mb.Box(red, new Vector3(-1.45f, deckY + 8f, -15.55f), new Vector3(1.45f, deckY + 9.2f, -11.95f));
            mb.Box(Mats.Black, new Vector3(-1.45f, deckY + 9.2f, -15.55f), new Vector3(1.45f, deckY + 9.8f, -11.95f));
            // the mast on the wheelhouse roof, with a yard for the lights
            float my = wy + 3.2f;
            mb.Box(white, new Vector3(-0.22f, my, -3.4f), new Vector3(0.22f, my + 7.5f, -3f));
            mb.Box(white, new Vector3(-2.6f, my + 5f, -3.35f), new Vector3(2.6f, my + 5.25f, -3.05f));
            mb.Box(Mats.Black, new Vector3(-0.5f, my + 7.5f, -3.5f), new Vector3(0.5f, my + 7.9f, -2.9f));
            // searchlight housings on the roof
            foreach (float sx in new[] { -2.8f, 2.8f })
                mb.Box(Mats.Metal, new Vector3(sx - 0.35f, my, 0.3f), new Vector3(sx + 0.35f, my + 0.7f, 1.1f));
            // railings on the tiers' roofs and the foredeck
            void Rail(Vector2 a2, Vector2 b2, float y)
            {
                mb.Wall(Mats.Metal, a2, b2, y + 1.0f, y + 1.06f, 0.06f);
                mb.Wall(Mats.Metal, a2, b2, y + 0.5f, y + 0.54f, 0.04f);
                int n = Mathf.Max(1, Mathf.CeilToInt((b2 - a2).magnitude / 1.5f));
                for (int k = 0; k <= n; k++) { var q = Vector2.Lerp(a2, b2, k / (float)n); mb.Box(Mats.Metal, new Vector3(q.x - 0.03f, y, q.y - 0.03f), new Vector3(q.x + 0.03f, y + 1.06f, q.y + 0.03f)); }
            }
            float t1 = deckY + 2.98f, t2 = deckY + 5.78f;
            Rail(new Vector2(-4.9f, -24f), new Vector2(-4.9f, 8f), t1); Rail(new Vector2(4.9f, -24f), new Vector2(4.9f, 8f), t1);
            Rail(new Vector2(-4.9f, 8f), new Vector2(4.9f, 8f), t1);
            Rail(new Vector2(-4.3f, -18f), new Vector2(-4.3f, 3f), t2); Rail(new Vector2(4.3f, -18f), new Vector2(4.3f, 3f), t2);
            // orange lifeboats in davits on the upper deck, life raft canisters on the main deck, life rings
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float lz in new[] { -15f, -7f })
                {
                    float bx = sx * 5.9f, by = t1 + 1.4f;
                    mb.Box(orange, new Vector3(bx - 0.9f, by, lz - 2.6f), new Vector3(bx + 0.9f, by + 1.0f, lz + 2.6f));
                    mb.Box(orange, new Vector3(bx - 0.6f, by - 0.35f, lz - 2.1f), new Vector3(bx + 0.6f, by, lz + 2.1f));
                    mb.Box(white, new Vector3(bx - 0.8f, by + 1.0f, lz - 1.6f), new Vector3(bx + 0.8f, by + 1.5f, lz + 1.6f));
                    foreach (float dz in new[] { -2f, 2f })
                    {
                        mb.Box(Mats.Metal, new Vector3(sx * 4.6f - 0.1f, t1, lz + dz - 0.1f), new Vector3(sx * 4.6f + 0.1f, by + 2.4f, lz + dz + 0.1f));
                        mb.Box(Mats.Metal, new Vector3(Mathf.Min(sx * 4.6f, bx) - 0.1f, by + 2.3f, lz + dz - 0.1f), new Vector3(Mathf.Max(sx * 4.6f, bx) + 0.1f, by + 2.5f, lz + dz + 0.1f));
                    }
                }
                for (int k = 0; k < 4; k++)
                {
                    float rz = 10f + k * 1.4f;
                    mb.Box(white, new Vector3(sx * 4.6f - 0.4f, deckY, rz - 0.5f), new Vector3(sx * 4.6f + 0.4f, deckY + 0.8f, rz + 0.5f));
                }
                foreach (float rz in new[] { -27f, 12f, 20f })
                {
                    float rx = sx * (rz > 15f ? 5.2f : 5.62f);
                    mb.Box(orange, new Vector3(rx - 0.04f, deckY + 0.2f, rz - 0.38f), new Vector3(rx + 0.04f, deckY + 0.85f, rz + 0.38f));
                    mb.Box(white, new Vector3(rx - 0.05f, deckY + 0.45f, rz - 0.38f), new Vector3(rx + 0.05f, deckY + 0.6f, rz + 0.38f));
                }
            }
            // foredeck: anchor winch and bollards
            mb.Box(grey, new Vector3(-1.2f, deckY, 22f), new Vector3(1.2f, deckY + 0.9f, 23.5f));
            foreach (float sx in new[] { -3.2f, 3.2f }) mb.Box(Mats.Black, new Vector3(sx - 0.25f, deckY, 17f), new Vector3(sx + 0.25f, deckY + 0.6f, 17.5f));
            // the boarding platform at the stern, just above the water, with a ladder up to the deck
            mb.Box(grey, new Vector3(-4.5f, 0.3f, -34f), new Vector3(4.5f, 0.6f, -31f));
            mb.Box(Mats.PaintYellow, new Vector3(-4.5f, 0.6f, -34f), new Vector3(4.5f, 0.62f, -33.8f));
            for (float ly = 0.6f; ly < deckY + 1f; ly += 0.35f) mb.Box(Mats.Metal, new Vector3(-0.6f, ly, -31.15f), new Vector3(0.6f, ly + 0.05f, -31.05f));
            foreach (float sx in new[] { -0.65f, 0.65f }) mb.Box(Mats.Metal, new Vector3(sx - 0.04f, 0.6f, -31.2f), new Vector3(sx + 0.04f, deckY + 1.9f, -31.05f));
            // a flag at the stern
            mb.Box(Mats.Metal, new Vector3(-0.05f, deckY + 1f, -30.5f), new Vector3(0.05f, deckY + 5f, -30.4f));
            var hull = mb.Build("Hull", go.transform, true);
            hull.isStatic = false;
            var flag = new MeshBuilder();
            flag.Box(Mats.Black, new Vector3(0, deckY + 4.4f, -30.45f), new Vector3(0.02f, deckY + 4.9f, -32f));
            flag.Box(Mats.RedLight, new Vector3(0, deckY + 3.9f, -30.45f), new Vector3(0.02f, deckY + 4.4f, -32f));
            flag.Box(Mats.PaintYellow, new Vector3(0, deckY + 3.4f, -30.45f), new Vector3(0.02f, deckY + 3.9f, -32f));
            flag.Build("Flag", go.transform, false);

            AddLabel(go.transform, "RETTUNG · RESCUE", new Vector3(5.65f, 1.4f, -6f), Quaternion.Euler(0, -90, 0), 0.32f, Color.white);
            AddLabel(go.transform, "RETTUNG · RESCUE", new Vector3(-5.65f, 1.4f, -6f), Quaternion.Euler(0, 90, 0), 0.32f, Color.white);
            AddLabel(go.transform, "BERLIN", new Vector3(0, 1.6f, -31.05f), Quaternion.Euler(0, 0, 0), 0.22f, Color.white);
            AddLabel(go.transform, "SPREE · 112", new Vector3(5.65f, deckY - 0.1f, 22f), Quaternion.Euler(0, -90, 0), 0.12f, Color.white);
            AddLabel(go.transform, "SPREE · 112", new Vector3(-5.65f, deckY - 0.1f, 22f), Quaternion.Euler(0, 90, 0), 0.12f, Color.white);

            // turning radar on the mast
            var radar = new MeshBuilder();
            radar.Box(Mats.HullWhite, new Vector3(-1.8f, 0f, -0.12f), new Vector3(1.8f, 0.3f, 0.12f));
            var radarGo = radar.Build("Radar", go.transform, false);
            radarGo.isStatic = false;
            radarGo.transform.localPosition = new Vector3(0, my + 6f, -3.2f);
            radarGo.AddComponent<Spinner>().DegPerSec = 90f;

            // beacons: orange on the yard, blue on the wheelhouse corners; deck floodlights; two sweeping searchlights
            for (int i = 0; i < 2; i++)
            {
                var l = new GameObject("Beacon").AddComponent<Light>();
                l.transform.SetParent(go.transform, false);
                l.transform.localPosition = new Vector3(i == 0 ? -2.4f : 2.4f, my + 5.6f, -3.2f);
                l.type = LightType.Point; l.range = 60; l.color = new Color(1f, 0.55f, 0.1f);
                l.gameObject.AddComponent<Blinker>().Offset = i * 0.5f;
                var b = new GameObject("Blue").AddComponent<Light>();
                b.transform.SetParent(go.transform, false);
                b.transform.localPosition = new Vector3(i == 0 ? -3.6f : 3.6f, wy + 3.4f, 1.4f);
                b.type = LightType.Point; b.range = 40; b.color = new Color(0.15f, 0.35f, 1f);
                var bb = b.gameObject.AddComponent<Blinker>(); bb.Offset = 0.25f + i * 0.5f; bb.Period = 0.6f; bb.Intensity = 5f;
            }
            var lamp = new MeshBuilder();
            foreach (float sx in new[] { -3.6f, 3.6f }) lamp.Box(Mats.LampOn, new Vector3(sx - 0.15f, wy + 3.2f, 1.25f), new Vector3(sx + 0.15f, wy + 3.5f, 1.55f));
            lamp.Box(Mats.LampOn, new Vector3(-0.3f, my + 5.3f, -3.4f), new Vector3(0.3f, my + 5.5f, -3f));
            lamp.Build("Beacon lamps", go.transform, false);
            var flood = new GameObject("Deck light").AddComponent<Light>();
            flood.transform.SetParent(go.transform, false);
            flood.transform.localPosition = new Vector3(0, deckY + 7f, 14f);
            flood.type = LightType.Point; flood.range = 28f; flood.intensity = 1.6f; flood.color = new Color(1f, 0.92f, 0.8f);
            var stern = new GameObject("Stern light").AddComponent<Light>();
            stern.transform.SetParent(go.transform, false);
            stern.transform.localPosition = new Vector3(0, deckY + 3f, -32f);
            stern.type = LightType.Point; stern.range = 22f; stern.intensity = 1.8f; stern.color = new Color(1f, 0.92f, 0.8f);
            foreach (float sx in new[] { -2.8f, 2.8f })
            {
                var s = new GameObject("Searchlight").AddComponent<Light>();
                s.transform.SetParent(go.transform, false);
                s.transform.localPosition = new Vector3(sx, my + 0.4f, 1.2f);
                s.type = LightType.Spot; s.range = 160f; s.spotAngle = 14f; s.intensity = 7f; s.color = new Color(0.95f, 0.97f, 1f);
                var sw = s.gameObject.AddComponent<Sweeper>(); sw.Phase = sx > 0 ? 0f : 3.1f;
            }

            // the crew in orange vests: two on the stern platform waving you in, one on a bridge wing, one at the bow
            var vest = new Color(1f, 0.45f, 0.05f);
            var crew = new[] { (new Vector3(-2.2f, 0.6f, -33f), 180f, true), (new Vector3(2.4f, 0.6f, -32.6f), 180f, true),
                               (new Vector3(4.6f, wy + 0.12f, -1f), 90f, false), (new Vector3(-1.5f, deckY, 25f), 0f, true) };
            for (int i = 0; i < crew.Length; i++)
            {
                var (cp, cy, wave) = crew[i];
                var look = new Characters.Look
                {
                    Height = 1.72f + (i % 3) * 0.06f, Top = vest, Pants = new Color(0.12f, 0.14f, 0.22f), Cap = i % 2 == 0,
                    Skin = i == 1 ? new Color(0.55f, 0.38f, 0.27f) : new Color(0.86f, 0.7f, 0.6f), Hair = i == 3 ? Characters.Hair.Ponytail : Characters.Hair.Short,
                    Shoes = new Color(0.1f, 0.1f, 0.1f),
                };
                var h = Characters.Humanoid.Create("Crew " + (i + 1), look, go.transform);
                h.transform.localPosition = cp;
                h.transform.localRotation = Quaternion.Euler(0, cy, 0);
                if (wave) h.gameObject.AddComponent<Waver>().Phase = i * 0.7f;
            }
            go.AddComponent<Bobber>();
            return go;
        }
    }

    /// <summary>Turns a part (the ship's radar) at a steady rate.</summary>
    public class Spinner : MonoBehaviour
    {
        public float DegPerSec = 90f;
        void Update() => transform.Rotate(0, DegPerSec * Time.deltaTime, 0, Space.Self);
    }

    /// <summary>A searchlight sweeping slowly across the water ahead and to the side.</summary>
    public class Sweeper : MonoBehaviour
    {
        public float Phase;
        void Update() => transform.localRotation = Quaternion.Euler(9f + Mathf.Sin(Time.time * 0.31f + Phase) * 4f, Mathf.Sin(Time.time * 0.23f + Phase) * 70f, 0);
    }

    /// <summary>A crew member waving one arm over the head, big and slow, so you see them from far away.</summary>
    [DefaultExecutionOrder(600)]
    public class Waver : MonoBehaviour
    {
        public float Phase;
        Characters.Humanoid h;
        void Awake() => h = GetComponent<Characters.Humanoid>();
        void LateUpdate()
        {
            if (h == null || h.ArmR == null) return;
            float s = Mathf.Sin(Time.time * 3.2f + Phase);
            h.ArmR.localRotation = Quaternion.Euler(-160f, 0, 25f + s * 30f);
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
