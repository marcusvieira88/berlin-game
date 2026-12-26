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
        public bool Swimming { get; private set; }
        public bool HeadUnderwater { get; private set; }
        public bool InBoat => boat != null;
        public bool Rescued { get; set; }
        public Interactable Focus { get; private set; }
        public float WaterDepth { get; private set; }
        public Transform HeadTransform { get; private set; }
        public Humanoid Model { get; private set; }
        public bool FirstPerson { get; private set; }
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
        public void Face(float yawDeg) { yaw = yawDeg; transform.rotation = Quaternion.Euler(0, yaw, 0); }

        public void Carry(Vector3 delta)
        {
            if (InBoat) return;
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
            if (InBoat) { UpdateBreath(gm, false); return; }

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
            // run: hold either Shift, or toggle with Tab
            if (canAct && Input.GetKeyDown(KeyCode.Tab)) RunToggle = !RunToggle;
            bool wantRun = RunToggle || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || TestRun;
            if (Stamina <= 1f) runTired = true; else if (Stamina > 25f) runTired = false;
            bool sprint = canAct && wantRun && !runTired && !Swimming && input.sqrMagnitude > 0.01f;
            Running = sprint;
            float speed = sprint ? 6.2f : 3.6f;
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
                    if (canAct && Input.GetKeyDown(KeyCode.Space) && WaterDepth < 0.7f) vy = 4.6f;
                }
                else vy += Physics.gravity.y * Time.deltaTime;
                move.y = vy;
                Stamina = sprint ? Mathf.Max(0, Stamina - Time.deltaTime * 9f) : Mathf.Min(100, Stamina + Time.deltaTime * 7f);
            }

            // river current: drags swimmers downstream; in the breach it is overwhelming
            float ground = world.GroundAt(transform.position.x, transform.position.z);
            if (WaterDepth > 0.8f && gm.Flood.InRiver(transform.position, ground))
            {
                Vector2 p = new Vector2(transform.position.x, transform.position.z);
                Vector2 a = new Vector2(neck.ax, neck.az), b = new Vector2(neck.bx, neck.bz);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                Vector2 closest = a + ab * t;
                float d = Vector2.Distance(p, closest);
                if (d < neck.w + 15f)
                {
                    // push back towards the peninsula (east side of the breach) and drain stamina
                    Vector2 away = new Vector2(ab.y, -ab.x).normalized;
                    move += new Vector3(away.x, 0, away.y) * 4.5f + new Vector3(-ab.x, 0, -ab.y).normalized * 2f;
                    Stamina = Mathf.Max(0, Stamina - Time.deltaTime * 6f);
                    if (Time.time - lastCurrentToast > 4f) { gm.Toast("The current in the breach is far too strong!"); lastCurrentToast = Time.time; }
                }
                else move += new Vector3(-0.8f, 0, 0.35f);   // the Spree flows west towards Mitte
            }

            cc.Move(move * Time.deltaTime);
            // climbing out of the water: swimming (or wading) into a bank, a quay or a pier pulls you up onto it
            if (WaterDepth > 0.9f && input.z > 0.1f) TryClimbOut(level);
            if (gm.Phase == Phase.Playing) Trail.Record(transform.position);
            UpdateBreath(gm, true);
            UpdateFocus(gm, canAct);
            if (transform.position.y < -40f) gm.Die("You fell into the dark.");
        }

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
            Vector3 p = transform.position;
            float top = Mathf.Max(level, p.y) + 2.0f;
            for (float d = 0.5f; d <= 2.3f; d += 0.2f)
            {
                Vector3 from = new Vector3(p.x + fwd.x * d, top, p.z + fwd.z * d);
                if (!Physics.Raycast(from, Vector3.down, out var hit, 4.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.6f) continue;
                if (hit.point.y < p.y + 0.45f || hit.point.y > level + 1.9f) continue;   // lower than that you can simply walk
                if (gm_LevelAt(hit.point) - hit.point.y > 1.0f) continue;   // still deep water there
                float r = cc.radius;
                Vector3 bottom = hit.point + Vector3.up * (r + 0.08f), topC = hit.point + Vector3.up * (cc.height - r + 0.05f);
                if (Physics.CheckCapsule(bottom, topC, r * 0.95f, ~0, QueryTriggerInteraction.Ignore)) continue;
                cc.enabled = false;
                transform.position = hit.point + Vector3.up * 0.05f;
                cc.enabled = true;
                vy = -1f; lastClimb = Time.time; Climbs++;
                Audio.Sfx.Play(Audio.Sfx.Splash, p, 0.4f);
                return true;
            }
            return false;
        }
        public int Climbs { get; private set; }
        float gm_LevelAt(Vector3 at) => GameManager.I.Flood.LevelAt(at);

        void Look()
        {
            yaw += Input.GetAxis("Mouse X") * MouseSensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * MouseSensitivity, -85f, 85f);
            if (!InBoat) transform.rotation = Quaternion.Euler(0, yaw, 0);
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
                gm.Die($"You drowned {where}.");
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
                Model.SetSpeed(InBoat ? 0 : speedSmoothed);
                Model.Swimming = Swimming;
                Model.Sitting = InBoat;
                Model.SetVisible(!FirstPerson || InBoat);
            }

            Quaternion view = Quaternion.Euler(pitch, InBoat ? yaw + transform.eulerAngles.y : yaw, 0);
            Vector3 pivot = HeadTransform.position;
            if (FirstPerson && !InBoat)
            {
                Cam.transform.position = pivot + Vector3.up * 0.04f;
                Cam.transform.rotation = view;
                return;
            }
            // third person: over the right shoulder, pulled in when a wall is in the way
            Vector3 offset = InBoat ? new Vector3(0, 1.2f, -6f) : new Vector3(0.45f, 0.2f, -2.6f);
            Vector3 desired = pivot + view * offset;
            Vector3 dir = desired - pivot;
            float want = dir.magnitude;
            float dist = want;
            if (Physics.SphereCast(pivot, 0.2f, dir / want, out var hit, want, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(transform) && !(InBoat && boat != null && hit.collider.transform.IsChildOf(boat.transform)))
                    dist = Mathf.Max(0.25f, hit.distance - 0.05f);
            camDist = dist < camDist ? dist : Mathf.MoveTowards(camDist, dist, 4f * Time.deltaTime);
            Cam.transform.position = pivot + dir / want * camDist;
            Cam.transform.rotation = view;
            // too close to the head: hide the body so it doesn't fill the screen
            if (Model != null && !InBoat && camDist < 0.6f) Model.SetVisible(false);
        }

        public void EnterBoat(Boat b)
        {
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
