using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    public enum BikeStyle { City, Road, Mtb, Ebike, Cargo, Fat, Bmx, Folding, Dutch, Gravel, Kids, SuperE }

    /// <summary>
    /// A bicycle from the Fahrradraum in the Tiefgarage. Parked, it can be taken with [E]; ridden, it hangs
    /// under its rider (the player or a neighbour) and moves at twice running speed.
    /// </summary>
    public class Bike : MonoBehaviour
    {
        public const float RideSpeed = 12.4f;          // twice the running speed (6.2 m/s)
        public string Owner;
        public string Model = "City bike";
        public float Speed = RideSpeed;                 // top speed when ridden (the Radladen's best e-bike: twice RideSpeed)
        public Transform Rider { get; private set; }
        Interactable use;
        BoxCollider box;
        Transform parkParent;

        public static Bike Create(Transform parent, Vector3 pos, float yaw, Color frame, string owner, string label)
            => Create(parent, pos, yaw, frame, owner, label, BikeStyle.City, RideSpeed, "City bike");

        public static Bike Create(Transform parent, Vector3 pos, float yaw, Color frame, string owner, string label, BikeStyle style, float speed, string model)
        {
            var go = new GameObject("Bike " + owner);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var mb = new MeshBuilder();
            BuildMesh(mb, frame, style);
            var mesh = mb.Build("model", go.transform, false);
            mesh.transform.localPosition = Vector3.zero;
            var b = go.AddComponent<Bike>();
            b.Owner = owner;
            b.Speed = speed;
            b.Model = model;
            b.parkParent = parent;
            b.box = go.AddComponent<BoxCollider>();
            b.box.isTrigger = true;
            b.box.center = new Vector3(0, 0.6f, 0);
            b.box.size = new Vector3(0.6f, 1.2f, 1.8f);
            b.use = Interactable.Add(go, label, b.TakeByPlayer);
            return b;
        }

        void TakeByPlayer()
        {
            var gm = GameManager.I;
            if (gm == null || gm.Player == null) return;
            gm.Player.MountBike(this);
        }

        public void Mount(Transform rider)
        {
            Rider = rider;
            transform.SetParent(rider, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            use.enabled = false;
            box.enabled = false;
        }

        /// <summary>The bike the player last got off: it stays where you left it (shown on the map).</summary>
        public static Bike LastParked;

        public void Park(bool byPlayer = false)
        {
            Vector3 p = transform.position;
            Quaternion r = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            Rider = null;
            transform.SetParent(parkParent, true);
            p += transform.right * 0.45f;
            // stand it on whatever is below (street, lawn, garage floor), not in the air or in the ground
            var hits = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                var gm = GameManager.I;
                if (gm != null && gm.Player != null && h.collider.transform.IsChildOf(gm.Player.transform)) continue;
                if (h.point.y > best) best = h.point.y;
            }
            if (!float.IsNegativeInfinity(best)) p.y = best;
            transform.position = p;
            if (byPlayer) LastParked = this;
            transform.rotation = r * Quaternion.Euler(0, 0, 0);
            use.enabled = true;
            box.enabled = true;
        }

        void LateUpdate()
        {
            // spin nothing, but tilt a little into the turn while ridden
            if (Rider == null) return;
            transform.localPosition = Vector3.zero;
        }

        // ------------------------------------------------------------------ model
        static void Ring(MeshBuilder mb, Material m, Vector3 c, float r, float t, int seg = 14)
        {
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                Vector3 p0 = c + new Vector3(0, Mathf.Sin(a0), Mathf.Cos(a0)) * r, p1 = c + new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1)) * r;
                Vector3 q0 = c + new Vector3(0, Mathf.Sin(a0), Mathf.Cos(a0)) * (r - t), q1 = c + new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1)) * (r - t);
                Vector3 w = new Vector3(t * 0.5f, 0, 0);
                mb.Quad(m, p0 - w, p0 + w, p1 + w, p1 - w); mb.Quad(m, p1 - w, p1 + w, p0 + w, p0 - w);
                mb.Quad(m, p0 + w, q0 + w, q1 + w, p1 + w); mb.Quad(m, p1 - w, q1 - w, q0 - w, p0 - w);
            }
        }

        static void Tube(MeshBuilder mb, Material m, Vector3 a, Vector3 b, float r)
        {
            Vector3 d = b - a;
            Vector3 side = Vector3.Cross(d.normalized, Vector3.right);
            if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(d.normalized, Vector3.up);
            side = side.normalized * r;
            Vector3 x = new Vector3(r, 0, 0);
            mb.Quad(m, a - x, b - x, b + x, a + x); mb.Quad(m, a + x, b + x, b - x, a - x);
            mb.Quad(m, a - side, b - side, b + side, a + side); mb.Quad(m, a + side, b + side, b - side, a - side);
        }

        /// <summary>A city bike: two wheels, diamond frame in the given colour, saddle, handlebar.</summary>
        public static void BuildMesh(MeshBuilder mb, Color frameColour) => BuildMesh(mb, frameColour, BikeStyle.City);

        /// <summary>
        /// A bicycle of the given style: wheel size and tyre width, frame geometry, handlebar (flat, drop, upright,
        /// BMX), and extras: battery and motor (e-bikes), front cargo box, fat tyres, mudguards, basket, lights.
        /// </summary>
        public static void BuildMesh(MeshBuilder mb, Color frameColour, BikeStyle style)
        {
            bool super = style == BikeStyle.SuperE;
            var frame = Mats.Metallic(frameColour, super ? 0.9f : 0.7f, super ? 0.6f : 0.4f);
            var tyre = Mats.Black;
            var steel = Mats.Metal;
            var dark = Mats.Colored(new Color(0.1f, 0.1f, 0.11f), 0.5f);
            float r = style switch { BikeStyle.Folding => 0.21f, BikeStyle.Bmx => 0.25f, BikeStyle.Kids => 0.22f, BikeStyle.Fat => 0.37f, BikeStyle.Mtb => 0.36f, BikeStyle.SuperE => 0.36f, _ => 0.34f };
            float tyreW = style switch { BikeStyle.Fat => 0.12f, BikeStyle.Mtb => 0.07f, BikeStyle.SuperE => 0.08f, BikeStyle.Road => 0.035f, BikeStyle.Bmx => 0.06f, _ => 0.05f };
            float wb = style switch { BikeStyle.Cargo => 0.9f, BikeStyle.Folding => 0.42f, BikeStyle.Bmx => 0.48f, BikeStyle.Kids => 0.4f, BikeStyle.SuperE => 0.62f, _ => 0.54f };
            float frontZ = style == BikeStyle.Cargo ? 1.25f : wb;
            Vector3 rear = new Vector3(0, r, -wb), front = new Vector3(0, r, frontZ);
            Ring(mb, tyre, rear, r, tyreW); Ring(mb, tyre, front, r, tyreW);
            var rim = style == BikeStyle.SuperE ? Mats.Colored(new Color(0.1f, 0.95f, 0.85f), 0.7f) : steel;
            Ring(mb, rim, rear, r - tyreW, 0.02f); Ring(mb, rim, front, r - tyreW, 0.02f);
            if (super)
            {
                // closed carbon disc wheels with a glowing rim stripe
                Disc(mb, dark, rear, r - tyreW - 0.01f); Disc(mb, dark, front, r - tyreW - 0.01f);
            }

            float seatH = style switch { BikeStyle.Bmx => 0.62f, BikeStyle.Kids => 0.6f, BikeStyle.Folding => 0.8f, BikeStyle.Road => 0.92f, _ => 0.88f };
            float headH = style switch { BikeStyle.Bmx => 0.62f, BikeStyle.Kids => 0.62f, BikeStyle.Road => 0.86f, BikeStyle.Dutch => 0.95f, _ => 0.88f };
            Vector3 crank = new Vector3(0, 0.3f, -0.05f), seat = new Vector3(0, seatH, -0.2f), head = new Vector3(0, headH, Mathf.Min(frontZ, 0.62f) - 0.17f);
            if (style == BikeStyle.Cargo) head = new Vector3(0, 0.9f, 0.4f);
            float t = super ? 0.04f : style == BikeStyle.Fat || style == BikeStyle.Mtb || style == BikeStyle.Ebike ? 0.03f : 0.02f;
            Tube(mb, frame, rear, crank, t * 0.8f);
            Tube(mb, frame, rear, seat, t * 0.75f);
            Tube(mb, frame, crank, seat, t);
            bool stepThrough = style == BikeStyle.Dutch || style == BikeStyle.Ebike || style == BikeStyle.Folding;
            if (stepThrough) Tube(mb, frame, crank + new Vector3(0, 0.05f, 0.05f), head + new Vector3(0, -0.2f, 0), t * 1.1f);
            else
            {
                Tube(mb, frame, crank, head, t * 1.1f);
                Tube(mb, frame, seat, head, t * 0.9f);
            }
            if (style == BikeStyle.Cargo)
            {
                // long low frame to the front wheel and a wooden box between the bars and the front wheel
                Tube(mb, frame, crank, new Vector3(0, 0.3f, 1.25f), t);
                var box = Mats.Wood;
                mb.Box(box, new Vector3(-0.32f, 0.35f, 0.5f), new Vector3(0.32f, 0.38f, 1.05f));
                mb.Box(box, new Vector3(-0.32f, 0.38f, 0.5f), new Vector3(-0.3f, 0.75f, 1.05f));
                mb.Box(box, new Vector3(0.3f, 0.38f, 0.5f), new Vector3(0.32f, 0.75f, 1.05f));
                mb.Box(box, new Vector3(-0.32f, 0.38f, 1.03f), new Vector3(0.32f, 0.75f, 1.05f));
                mb.Box(box, new Vector3(-0.32f, 0.38f, 0.5f), new Vector3(0.32f, 0.75f, 0.52f));
                Tube(mb, steel, head, new Vector3(0, 0.45f, 1.25f), 0.012f);      // steering rod
            }
            else Tube(mb, frame, head, front, style == BikeStyle.Mtb || style == BikeStyle.Fat || super ? 0.03f : 0.02f);   // fork (suspension: thicker)

            // saddle and seat post
            Tube(mb, steel, seat, seat + new Vector3(0, 0.1f, -0.02f), 0.012f);
            Color saddleC = style == BikeStyle.Dutch ? new Color(0.45f, 0.28f, 0.15f) : new Color(0.1f, 0.08f, 0.07f);
            float sw = style == BikeStyle.Dutch ? 0.11f : style == BikeStyle.Road ? 0.06f : 0.08f;
            mb.Box(Mats.Colored(saddleC, 0.2f), seat + new Vector3(-sw, 0.1f, -0.14f), seat + new Vector3(sw, 0.15f, 0.1f));

            // handlebar
            Vector3 stem = head + new Vector3(0, 0.15f, -0.05f);
            Tube(mb, steel, head, stem, 0.014f);
            switch (style)
            {
                case BikeStyle.Road:
                    mb.Box(Mats.Black, stem + new Vector3(-0.21f, -0.01f, -0.02f), stem + new Vector3(0.21f, 0.02f, 0.02f));
                    foreach (float sx in new[] { -0.2f, 0.2f })
                    {
                        Tube(mb, Mats.Black, stem + new Vector3(sx, 0, 0), stem + new Vector3(sx, -0.08f, 0.1f), 0.012f);
                        Tube(mb, Mats.Black, stem + new Vector3(sx, -0.08f, 0.1f), stem + new Vector3(sx, -0.15f, 0.0f), 0.012f);
                    }
                    break;
                case BikeStyle.Dutch:
                    foreach (float sx in new[] { -1f, 1f })
                        Tube(mb, steel, stem, stem + new Vector3(sx * 0.27f, 0.06f, -0.22f), 0.012f);
                    break;
                case BikeStyle.Bmx:
                    Tube(mb, steel, stem, stem + new Vector3(0, 0.16f, 0), 0.012f);
                    mb.Box(steel, stem + new Vector3(-0.3f, 0.15f, -0.015f), stem + new Vector3(0.3f, 0.18f, 0.015f));
                    mb.Box(steel, stem + new Vector3(-0.15f, 0.06f, -0.012f), stem + new Vector3(0.15f, 0.08f, 0.012f));
                    break;
                default:
                    float hw = style == BikeStyle.Mtb || style == BikeStyle.Fat || super ? 0.38f : 0.3f;
                    mb.Box(Mats.Black, stem + new Vector3(-hw, -0.01f, -0.03f), stem + new Vector3(hw, 0.03f, 0.01f));
                    break;
            }
            mb.Box(Mats.Black, crank + new Vector3(-0.12f, -0.02f, -0.02f), crank + new Vector3(0.12f, 0.02f, 0.02f));

            // extras
            if (style == BikeStyle.Ebike || style == BikeStyle.Cargo || super)
            {
                // battery on the down tube and a motor at the cranks
                Vector3 bat = Vector3.Lerp(crank, head, 0.45f);
                float bw = super ? 0.07f : 0.05f;
                mb.Box(dark, bat + new Vector3(-bw, -0.06f, -0.16f), bat + new Vector3(bw, 0.06f, 0.16f));
                mb.Box(dark, crank + new Vector3(-0.08f, -0.08f, -0.08f), crank + new Vector3(0.08f, 0.08f, 0.1f));
                mb.Box(Mats.LampOn, stem + new Vector3(-0.04f, 0.03f, -0.02f), stem + new Vector3(0.04f, 0.04f, 0.04f));   // display
            }
            if (super)
            {
                // the flagship: glowing cyan strips along the frame, twin headlights, a red tail light
                var glow = Mats.Colored(new Color(0.1f, 1f, 0.9f), 0.9f);
                Tube(mb, glow, crank + new Vector3(0, 0.03f, 0.03f), head + new Vector3(0, 0.03f, 0), 0.008f);
                Tube(mb, glow, rear + new Vector3(0, 0.03f, 0), seat + new Vector3(0, 0.02f, 0), 0.007f);
                mb.Box(Mats.LampOn, head + new Vector3(-0.07f, -0.02f, 0.06f), head + new Vector3(0.07f, 0.03f, 0.1f));
                mb.Box(Mats.Colored(new Color(0.9f, 0.05f, 0.05f), 0.9f), seat + new Vector3(-0.05f, 0.02f, -0.3f), seat + new Vector3(0.05f, 0.05f, -0.26f));
            }
            else if (style != BikeStyle.Bmx && style != BikeStyle.Road && style != BikeStyle.Kids)
                mb.Box(steel, front + new Vector3(-0.04f, 0.2f, 0.12f), front + new Vector3(0.04f, 0.28f, 0.2f));      // lamp
            if (style == BikeStyle.City || style == BikeStyle.Dutch || style == BikeStyle.Ebike)
            {
                mb.Box(Mats.Black, rear + new Vector3(-0.12f, 0.3f, -0.2f), rear + new Vector3(0.12f, 0.33f, 0.15f));  // rack
                // mudguards
                mb.Box(frame, rear + new Vector3(-0.05f, r + 0.02f, -0.25f), rear + new Vector3(0.05f, r + 0.04f, 0.2f));
                mb.Box(frame, front + new Vector3(-0.05f, r + 0.02f, -0.2f), front + new Vector3(0.05f, r + 0.04f, 0.2f));
            }
            if (style == BikeStyle.Dutch)
            {
                // wicker basket on the front
                var wicker = Mats.Colored(new Color(0.62f, 0.45f, 0.25f), 0.1f);
                mb.Box(wicker, stem + new Vector3(-0.18f, -0.32f, 0.08f), stem + new Vector3(0.18f, -0.08f, 0.38f));
            }
            if (style == BikeStyle.Kids)
                foreach (float sx in new[] { -0.2f, 0.2f })   // stabilisers
                    Ring(mb, tyre, rear + new Vector3(sx, -r + 0.08f, -0.05f), 0.08f, 0.03f, 8);
        }

        static void Disc(MeshBuilder mb, Material m, Vector3 c, float r, int seg = 14)
        {
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                Vector3 p0 = c + new Vector3(0, Mathf.Sin(a0), Mathf.Cos(a0)) * r, p1 = c + new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1)) * r;
                foreach (float sx in new[] { -0.012f, 0.012f })
                {
                    var o = new Vector3(sx, 0, 0);
                    mb.Triangle(m, c + o, p0 + o, p1 + o, Vector2.zero, Vector2.zero, Vector2.zero);
                    mb.Triangle(m, c + o, p1 + o, p0 + o, Vector2.zero, Vector2.zero, Vector2.zero);
                }
            }
        }
    }
}
