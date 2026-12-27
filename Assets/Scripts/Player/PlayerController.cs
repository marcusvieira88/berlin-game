using Stralau.Characters;
using Stralau.Gameplay;
using Stralau.World;
using UnityEngine;

namespace Stralau.Player
{
    /// <summary>First-person controller with wading, swimming, breath and stamina, plus a phone flashlight.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public Light Flashlight { get; private set; }
        public float Health { get; private set; } = 100f;
        public float Oxygen { get; private set; } = 100f;
        public float Stamina { get; private set; } = 100f;
        public void RefillStamina() { Stamina = 100f; runTired = false; }
        public void AddStamina(float v) { Stamina = Mathf.Min(100f, Stamina + v); if (Stamina > 25f) runTired = false; }
        Vector3 lastSafe; bool lastSafeSet;
        public bool Swimming { get; private set; }
        public bool HeadUnderwater { get; private set; }
        public bool InBoat => boat != null;
        /// <summary>Behind the wheel of a bus.</summary>
        public DrivableBus DrivingBus { get; private set; }
        /// <summary>Seated in a vehicle (boat or bus): the vehicle moves you.</summary>
        public bool InVehicle => boat != null || DrivingBus != null;
        public Bike Bike { get; private set; }
        public bool Riding => Bike != null;
        float rideSpeed;
        public bool Rescued { get; set; }
        public Interactable Focus { get; private set; }
        public float WaterDepth { get; private set; }
        public Transform HeadTransform { get; private set; }
        public Humanoid Model { get; private set; }
        public bool Dancing;
        public bool TestDance;                       // capture tests press [N]
        public bool CanDance => danceVenue != null && !Dancing;
        SecretParties.Venue danceVenue;
        bool dancedOnce;
        public bool FirstPerson { get; private set; }
        /// <summary>The playground toy you are on (swing, slide, seesaw, spring rocker, climbing frame), or null.</summary>
        public Gameplay.PlayThing Playing { get; private set; }
        public bool PlaySeated;
        public void BeginPlay(Gameplay.PlayThing t)
        {
            if (Riding) DismountBike();
            Playing = t; vy = 0;
            cc.enabled = false;
        }
        public void EndPlay(Vector3 standAt)
        {
            Playing = null; PlaySeated = false;
            transform.position = standAt;
            Physics.SyncTransforms();
            cc.enabled = true; vy = -1f;
        }
        public void SetYaw(float y) { transform.rotation = Quaternion.Euler(0, y, 0); }
        /// <summary>0..1 while the wave closes in on the player (set by the Wave): turns the view towards it.</summary>
        public float WaveDread { get; set; }
        public Vector3? IntroCamPos, IntroCamLook;
        float camDist = 2.6f;
        Vector3 lastPos;
        float speedSmoothed;

        public float MouseSensitivity = 2.2f;
        CharacterController cc;
        float pitch, yaw, vy;
        Boat boat;
        bool wasInWater;
        float lastCurrentToast;
        WorldBuilder world;
        Neck neck;

        public static PlayerController Spawn(Vector3 pos, float yawDeg, WorldBuilder world)
        {
            var go = new GameObject("Player");
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.32f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.42f; cc.slopeLimit = 50f; cc.skinWidth = 0.04f;
            var p = go.AddComponent<PlayerController>();
            p.world = world;
            p.neck = world.Data.neck;
            p.yaw = yawDeg;

            var head = new GameObject("Head");
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0, 1.62f, 0);
            p.HeadTransform = head.transform;
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0, 1.66f, 0);
            camGo.tag = "MainCamera";
            p.Cam = camGo.AddComponent<Camera>();
            p.Cam.nearClipPlane = 0.05f;
            p.Cam.farClipPlane = 9000f;
            p.Cam.fieldOfView = 70f;
            camGo.AddComponent<AudioListener>();

            var fl = new GameObject("Phone flashlight").AddComponent<Light>();
            fl.transform.SetParent(camGo.transform, false);
            fl.transform.localPosition = new Vector3(0.2f, -0.15f, 0.1f);
            fl.cullingMask = ~0;
            fl.type = LightType.Spot;
            fl.spotAngle = 62f; fl.innerSpotAngle = 25f;
            fl.range = 20f; fl.intensity = 0.85f;
            fl.color = new Color(1f, 0.96f, 0.88f);
            fl.shadows = LightShadows.Soft;
            fl.enabled = true;
            p.Flashlight = fl;
            return p;
        }

        void Awake() => cc = GetComponent<CharacterController>();

        /// <summary>Moved by a lift cabin the player is standing in.</summary>
        /// <summary>Automated tests: walk as if these keys were held (x = strafe, z = forward).</summary>
        public Vector3? TestInput;
        public bool TestJump;                // capture tests: jump once on the next grounded frame
        public void Face(float yawDeg) { yaw = yawDeg; transform.rotation = Quaternion.Euler(0, yaw, 0); }

        public void Carry(Vector3 delta)
        {
            if (InVehicle) return;
            bool was = cc.enabled;
            cc.enabled = false;
            transform.position += delta;
            cc.enabled = was;
        }

        /// <summary>The chosen protagonist's body; shown in third person.</summary>
        public void AttachModel(Humanoid h, float yawDeg)
        {
            Model = h;
            transform.position = h.transform.position + Vector3.up * 0.05f;
            yaw = yawDeg;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            h.transform.SetParent(transform, false);
            h.transform.localPosition = Vector3.zero;
            h.transform.localRotation = Quaternion.identity;
            cc.height = Mathf.Min(1.8f, h.Look.Height + 0.05f);
            cc.center = new Vector3(0, cc.height / 2, 0);
            HeadTransform.localPosition = new Vector3(0, h.Look.Height - 0.13f, 0);
            Trail.Clear();
            lastPos = transform.position;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            bool canAct = gm.Phase == Phase.Playing && !gm.Modal;

            if (canAct) Look();
            Gameplay.Groceries.Tick(Time.deltaTime);
            if (canAct && Input.GetKeyDown(KeyCode.G)) Gameplay.Groceries.Consume();
            if (canAct && Input.GetKeyDown(KeyCode.X)) Gameplay.Groceries.Next();
            // in a boat (the SPREEPERLE, the swan, a party boat, the paddle board): [B] gets off at a shore or jetty
            if (InBoat && canAct && Input.GetKeyDown(KeyCode.B)) boat.Leave();
            if (InVehicle) { UpdateBreath(gm, false); lastSafeSet = false; return; }
            // on a swing, slide, seesaw...: the toy moves you; E, Space or B gets you off
            if (Playing != null)
            {
                Playing.Drive(this, canAct && (Input.GetKey(KeyCode.W) || TestInput.HasValue));
                if (canAct && Playing != null && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.B))) Playing.Leave(this);
                UpdateBreath(gm, false);
                return;
            }

            float level = gm.Flood.LevelAt(transform.position);
            WaterDepth = level - transform.position.y;
            Swimming = WaterDepth > 1.3f;
            HeadUnderwater = Cam.transform.position.y < level - 0.05f;
            if (WaterDepth > 0.3f && !wasInWater) Audio.Sfx.Play(Audio.Sfx.Splash, transform.position, 0.6f);
            wasInWater = WaterDepth > 0.3f;

            Vector3 input = Vector3.zero;
            if (canAct)
            {
                input = new Vector3((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0), 0,
                                    (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
                if (TestInput.HasValue) input = TestInput.Value;
                input = Vector3.ClampMagnitude(input, 1f);
                if (Input.GetKeyDown(KeyCode.F)) Flashlight.enabled = !Flashlight.enabled;
                if (Input.GetKeyDown(KeyCode.V)) FirstPerson = !FirstPerson;
            }
            // at a secret party: [N] to dance (and your partner joins in); walking off stops it
            danceVenue = canAct && !Riding && !Swimming ? SecretParties.PartyAt(transform.position) : null;
            if (danceVenue == null) Dancing = false;
            else if (canAct && (Input.GetKeyDown(KeyCode.N) || TestDance))
            {
                TestDance = false;
                Dancing = !Dancing;
                if (Dancing && !dancedOnce) { dancedOnce = true; gm.Toast("You dance. For one song the water is very far away.", 3f); }
            }
            if (Dancing && input.sqrMagnitude > 0.01f) Dancing = false;
            // run: hold either Shift, or toggle with Tab
            if (canAct && Input.GetKeyDown(KeyCode.Tab)) RunToggle = !RunToggle;
            bool wantRun = RunToggle || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || TestRun;
            if (Stamina <= 1f) runTired = true; else if (Stamina > 25f) runTired = false;
            // on a bike: [B] gets off; W/S pedal and brake, A/D steer; too deep water and you have to get off
            if (Riding)
            {
                if (canAct && Input.GetKeyDown(KeyCode.B)) DismountBike();
                else if (WaterDepth > 0.6f || Swimming) { DismountBike(); gm.Toast("Too deep to ride. You leave the bike."); }
            }
            if (Riding)
            {
                yaw += input.x * 110f * Time.deltaTime;
                transform.rotation = Quaternion.Euler(0, yaw, 0);
                float target = Mathf.Max(0, input.z) * Bike.Speed - Mathf.Max(0, -input.z) * 2f;
                rideSpeed = Mathf.MoveTowards(rideSpeed, target, (target > rideSpeed ? 5f : 12f) * Time.deltaTime);
                input = new Vector3(0, 0, rideSpeed >= 0 ? 1 : -1);
            }
            bool sprint = canAct && wantRun && !runTired && !Swimming && !Riding && input.sqrMagnitude > 0.01f;
            Running = sprint;
            float speed = Riding ? Mathf.Abs(rideSpeed) : sprint ? 6.2f : 3.6f;
            if (!Swimming && WaterDepth > 0.05f) speed *= 1f - Mathf.Clamp01(WaterDepth / 1.3f) * 0.55f;

            Vector3 move;
            if (Swimming)
            {
                // move where the camera looks; float at the surface unless exhausted or diving
                Vector3 fwd = Cam.transform.forward, right = Cam.transform.right;
                move = (fwd * input.z + right * input.x) * 2.4f;
                float up = canAct && Input.GetKey(KeyCode.Space) ? 2.2f : 0f;
                float dive = canAct && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C)) ? -2.2f : 0f;
                float buoy = Stamina > 0 ? Mathf.Clamp((level - 1.45f - transform.position.y) * 2.5f, -2f, 2f) : -0.9f;
                vy = Mathf.Lerp(vy, buoy + up + dive, 4f * Time.deltaTime);
                move.y += vy;
                // treading water costs little, real swimming more
                Stamina = Mathf.Max(0, Stamina - Time.deltaTime * (input.sqrMagnitude > 0.01f ? 1.2f : 0.4f));
            }
            else
            {
                move = transform.TransformDirection(input) * speed;
                if (cc.isGrounded)
                {
                    vy = -1f;
                    if (canAct && (Input.GetKeyDown(KeyCode.Space) || TestJump) && WaterDepth < 0.7f) { vy = 5.1f; TestJump = false; }   // ~1.3 m: clears garden fences
                }
                else vy += Physics.gravity.y * Time.deltaTime;
                move.y = vy;
                Stamina = sprint ? Mathf.Max(0, Stamina - Time.deltaTime * 9f) : Mathf.Min(100, Stamina + Time.deltaTime * 7f);
            }

            // river current: drags swimmers downstream; in the breach it is overwhelming
            float ground = world.GroundAt(transform.position.x, transform.position.z);
            bool inBreach = gm.Flood.BreachOpen && gm.Flood.InBreach(transform.position);
            if (WaterDepth > 0.8f && (inBreach || gm.Flood.InRiver(transform.position, ground)))
            {
                float d = gm.Flood.BreachDistance(transform.position, out Vector2 along);
                if (gm.Flood.BreachOpen && d < neck.w + 15f)
                {
                    // the breach: the Spree pours through towards the Rummelsburger See and throws you back to the peninsula
                    Vector2 away = new Vector2(along.y, -along.x);
                    move += new Vector3(away.x, 0, away.y) * 4.5f + new Vector3(along.x, 0, along.y) * 3f;
                    Stamina = Mathf.Max(0, Stamina - Time.deltaTime * 6f);
                    if (Time.time - lastCurrentToast > 4f) { gm.Toast("The current in the breach is far too strong!"); lastCurrentToast = Time.time; }
                }
                else if (!inBreach) move += new Vector3(-0.8f, 0, 0.35f);   // the Spree flows west towards Mitte
            }

            cc.Move(move * Time.deltaTime);
            // the police cordon past the EDEKA: on foot, by bike or swimming you can't get off the peninsula
            if (lastSafeSet && (transform.position - lastSafe).sqrMagnitude < 9f && World.Cordon.Beyond(transform.position) && !World.Cordon.Beyond(lastSafe))
            {
                cc.enabled = false; transform.position = lastSafe; cc.enabled = true;
                World.Cordon.Turned(gm);
            }
            else { lastSafe = transform.position; lastSafeSet = true; }
            // climbing out of the water: swimming (or wading) into a bank, a quay or a pier pulls you up onto it
            if (Swimming && WaterDepth > 0.9f && input.z > 0.1f) TryClimbOut(level);
            if (gm.Phase == Phase.Playing) Trail.Record(transform.position);
            UpdateBreath(gm, true);
            UpdateFocus(gm, canAct);
            if (transform.position.y < -40f) gm.Die("You fell into the dark.");
            // the streets flood in the last minutes: once you are swept off your feet outside, it is over
            bool streetFlood = gm.Phase == Phase.Playing && Swimming && gm.Elapsed > 26.5f * 60f &&
                               !Site.InUnderground(transform.position) && !gm.Flood.InRiver(transform.position, ground) &&
                               gm.Flood.Outer > Site.GroundY + 0.15f;
            floodSwept = streetFlood ? floodSwept + Time.deltaTime : 0f;
            if (floodSwept > 3f) gm.Die(Story.FloodEnd, true);
        }
        float floodSwept;

        public bool Running { get; private set; }
        public bool RunToggle;
        public bool TestRun;
        bool runTired;
        float lastClimb = -10f;

        /// <summary>Finds a ledge in front (up to ~1.9 m above the water) with room to stand and lifts the player onto it.</summary>
        bool TryClimbOut(float level)
        {
            if (Time.time - lastClimb < 0.6f) return false;
            Vector3 fwd = transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 side = new Vector3(fwd.z, 0, -fwd.x);
            Vector3 p = transform.position;
            float top = Mathf.Max(level, p.y) + 2.0f;
            string why = "no ground";
            foreach (float lat in new[] { 0f, 0.5f, -0.5f, 1f, -1f })
            for (float d = 0.5f; d <= 2.3f; d += 0.2f)
            {
                Vector3 from = new Vector3(p.x + fwd.x * d + side.x * lat, top, p.z + fwd.z * d + side.z * lat);
                if (!Physics.Raycast(from, Vector3.down, out var hit, 4.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.6f) { why = $"steep {hit.collider.name}"; continue; }
                if (hit.point.y < p.y + 0.45f || hit.point.y > level + 1.9f) { why = $"height {hit.point.y - p.y:0.00}"; continue; }   // lower than that you can simply walk
                if (gm_LevelAt(hit.point) - hit.point.y > 1.0f) { why = "deep"; continue; }   // still deep water there
                float r = cc.radius;
                Vector3 bottom = hit.point + Vector3.up * (r + 0.08f), topC = hit.point + Vector3.up * (cc.height - r + 0.05f);
                var block = Physics.OverlapCapsule(bottom, topC, r * 0.95f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                foreach (var c in block) if (c != cc && !c.transform.IsChildOf(transform)) { blocked = true; why = $"blocked by {c.name}"; break; }
                if (blocked) continue;
                cc.enabled = false;
                transform.position = hit.point + Vector3.up * 0.05f;
                cc.enabled = true;
                vy = -1f; lastClimb = Time.time; Climbs++;
                Audio.Sfx.Play(Audio.Sfx.Splash, p, 0.4f);
                return true;
            }
            LastClimbFail = why;
            return false;
        }
        public string LastClimbFail { get; private set; } = "";
        public int Climbs { get; private set; }
        float gm_LevelAt(Vector3 at) => GameManager.I.Flood.LevelAt(at);

        void Look()
        {
            yaw += Input.GetAxis("Mouse X") * MouseSensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * MouseSensitivity, -85f, 85f);
            if (!InVehicle) transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        void UpdateBreath(GameManager gm, bool canDrown)
        {
            if (gm.Phase != Phase.Playing) return;
            if (canDrown && HeadUnderwater)
            {
                Oxygen = Mathf.Max(0, Oxygen - Time.deltaTime * 100f / 25f);
                if (Oxygen <= 0) Health -= Time.deltaTime * 14f;
            }
            else
            {
                Oxygen = Mathf.Min(100, Oxygen + Time.deltaTime * 30f);
                if (Oxygen > 50) Health = Mathf.Min(100, Health + Time.deltaTime * 2f);
            }
            if (Health <= 0)
            {
                string where = Site.InUnderground(transform.position)
                    ? (transform.position.y < Site.LevelY(-1) ? "in the flooded Tiefgarage under Alt-Stralau 13–15" : "in the flooded Keller")
                    : "in the Spree";
                gm.Die($"You ran out of air {where}.\n\nThe water was too cold and too dark to find the way back up.", true);
            }
        }

        void UpdateFocus(GameManager gm, bool canAct)
        {
            Focus = null;
            if (!canAct) return;
            var ray = new Ray(Cam.transform.position, Cam.transform.forward);
            float reach = Vector3.Distance(Cam.transform.position, HeadTransform.position) + 2.8f;
            var hits = Physics.RaycastAll(ray, reach, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.collider.isTrigger && hit.collider.GetComponentInParent<Interactable>() == null) continue;
                if (Vector3.Distance(hit.point, HeadTransform.position) > 3.0f) break;
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it != null && it.enabled && it.Available() && !string.IsNullOrEmpty(it.Prompt()))
                {
                    Focus = it;
                    if (Input.GetKeyDown(KeyCode.E)) it.Use();
                }
                break;
            }
        }

        void LateUpdate()
        {
            var gm = GameManager.I;
            if (gm == null || !enabled) return;
            if (gm.Phase == Phase.Intro && IntroCamPos.HasValue)
            {
                Cam.transform.position = IntroCamPos.Value;
                Cam.transform.rotation = Quaternion.LookRotation(IntroCamLook.Value - IntroCamPos.Value);
                return;
            }
            // walk animation from the actual horizontal speed
            Vector3 d = transform.position - lastPos; d.y = 0;
            lastPos = transform.position;
            speedSmoothed = Mathf.Lerp(speedSmoothed, d.magnitude / Mathf.Max(Time.deltaTime, 1e-4f), 12f * Time.deltaTime);
            if (Model != null)
            {
                Model.SetSpeed(InVehicle || Playing != null ? 0 : speedSmoothed);
                Model.Swimming = Swimming;
                Model.Sitting = (InVehicle && !(InBoat && boat.Paddle)) || (Playing != null && PlaySeated);
                Model.Riding = Riding && !InVehicle;
                Model.SetVisible(!FirstPerson || InVehicle);
                Model.DanceStyle = Dancing && !InVehicle ? danceVenue?.Key : null;
            }
            // your partner dances with you when standing close by
            var comp = gm.Companion;
            if (comp != null && comp.Body != null)
                comp.Body.DanceStyle = Dancing && comp.State == NpcState.Follow && (comp.transform.position - transform.position).sqrMagnitude < 64f ? danceVenue?.Key : null;

            // the wave is about to hit: the view turns to face it and looks up at the crest, and the ground shakes
            float shake = 0f;
            if (WaveDread > 0f && !InVehicle)
            {
                float k = Mathf.Clamp01(WaveDread * 1.6f);
                yaw = Mathf.LerpAngle(yaw, 270f, Time.deltaTime * (0.6f + 2.5f * k));
                pitch = Mathf.Lerp(pitch, -28f * k, Time.deltaTime * 2f);
                shake = WaveDread * WaveDread * 1.4f;
            }
            // a few beers: the view sways slowly
            float tip = Gameplay.Groceries.Tipsy, tt = Time.time;
            float swayP = tip * (Mathf.Sin(tt * 0.9f) * 2.2f + Mathf.Sin(tt * 0.37f) * 1.5f);
            float swayY = tip * Mathf.Sin(tt * 0.53f + 0.7f) * 3.5f, swayR = tip * Mathf.Sin(tt * 0.71f) * 5f;
            Quaternion view = Quaternion.Euler(pitch + Mathf.Sin(Time.time * 37f) * shake + swayP, (InVehicle ? yaw + transform.eulerAngles.y : yaw) + Mathf.Sin(Time.time * 29f + 1f) * shake + swayY, swayR);
            Vector3 pivot = HeadTransform.position;
            if (FirstPerson && !InVehicle)
            {
                Cam.transform.position = pivot + Vector3.up * 0.04f;
                Cam.transform.rotation = view;
                return;
            }
            // third person: over the right shoulder, pulled in when a wall is in the way
            Vector3 offset = DrivingBus != null ? new Vector3(0, 2.6f, -12f) : InBoat ? new Vector3(0, 1.2f, -6f) : new Vector3(0.45f, 0.2f, -2.6f);
            Vector3 desired = pivot + view * offset;
            Vector3 dir = desired - pivot;
            float want = dir.magnitude;
            float dist = want;
            if (Physics.SphereCast(pivot, 0.2f, dir / want, out var hit, want, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(transform) && !(InBoat && boat != null && hit.collider.transform.IsChildOf(boat.transform)) &&
                    !(DrivingBus != null && hit.collider.transform.IsChildOf(DrivingBus.transform)))
                    dist = Mathf.Max(0.25f, hit.distance - 0.05f);
            camDist = dist < camDist ? dist : Mathf.MoveTowards(camDist, dist, 4f * Time.deltaTime);
            Cam.transform.position = pivot + dir / want * camDist;
            Cam.transform.rotation = view;
            // too close to the head: hide the body so it doesn't fill the screen
            if (Model != null && !InVehicle && camDist < 0.6f) Model.SetVisible(false);
        }

        public void MountBike(Bike b)
        {
            var gm = GameManager.I;
            if (InVehicle || Swimming || WaterDepth > 0.5f) { gm.Toast("Not here."); return; }
            if (Riding) DismountBike();
            b.Mount(transform);
            Bike = b;
            rideSpeed = 0;
            gm.Toast(b.Speed > Bike.RideSpeed * 1.5f ? $"The {b.Model}! Twice as fast as a normal bike. Hold on. A/D steer, [B] to get off."
                : $"On the {b.Model}: twice as fast as running. A/D steer, [B] to get off.");
            // your partner takes the other bike if it is right there
            var c = gm.Companion;
            if (c != null && c.Bike == null && c.State == NpcState.Follow && (c.transform.position - transform.position).sqrMagnitude < 400f)
                foreach (var other in FindObjectsByType<Bike>(FindObjectsSortMode.None))
                    if (other != b && other.Rider == null && (other.Owner == "Marcus" || other.Owner == "Avgu" || other.Owner == "Radladen") && (other.transform.position - c.transform.position).sqrMagnitude < 400f)
                    {
                        c.Ride(other);
                        gm.Toast(other.Owner == "Radladen" ? $"{gm.CompanionName} takes the {other.Model}." : $"{gm.CompanionName} takes the other bike.");
                        break;
                    }
        }

        public void DismountBike()
        {
            if (Bike == null) return;
            Bike.Park(true);
            var gmd = GameManager.I;
            if (gmd != null && gmd.Phase == Phase.Playing) gmd.Toast("You leave the bike here. It waits for you: [E] on it to ride again (it's on the map, M).", 3.5f);
            Bike = null;
            rideSpeed = 0;
            var c = GameManager.I != null ? GameManager.I.Companion : null;
            if (c != null && c.Bike != null && (c.transform.position - transform.position).sqrMagnitude < 900f) c.GetOff();
        }

        public void EnterBus(DrivableBus b, Transform seat)
        {
            DismountBike();
            DrivingBus = b;
            cc.enabled = false;
            transform.SetParent(seat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            yaw = 0; pitch = 10;
            Swimming = false; HeadUnderwater = false;
        }

        public void ExitBus(Vector3 at, float faceYaw)
        {
            if (DrivingBus == null) return;
            DrivingBus = null;
            transform.SetParent(null, true);
            transform.position = at;
            yaw = faceYaw; pitch = 0;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            cc.enabled = true;
            Trail.Clear();
            lastPos = transform.position;
        }

        public void ExitBoat(Vector3 at, float faceYaw)
        {
            if (boat == null) return;
            boat = null;
            transform.SetParent(null, true);
            transform.position = at;
            yaw = faceYaw; pitch = 0;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            cc.enabled = true;
            Trail.Clear();
            lastPos = transform.position;
        }

        public Boat Boat => boat;

        public void EnterBoat(Boat b)
        {
            DismountBike();
            boat = b;
            cc.enabled = false;
            transform.SetParent(b.Seat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            yaw = 0; pitch = 12;
            Swimming = false; HeadUnderwater = false;
        }
    }
}
