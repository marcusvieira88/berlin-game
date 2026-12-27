using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// A bicycle from the Fahrradraum in the Tiefgarage. Parked, it can be taken with [E]; ridden, it hangs
    /// under its rider (the player or a neighbour) and moves at twice running speed.
    /// </summary>
    public class Bike : MonoBehaviour
    {
        public const float RideSpeed = 12.4f;          // twice the running speed (6.2 m/s)
        public string Owner;
        public Transform Rider { get; private set; }
        Interactable use;
        BoxCollider box;
        Transform parkParent;

        public static Bike Create(Transform parent, Vector3 pos, float yaw, Color frame, string owner, string label)
        {
            var go = new GameObject("Bike " + owner);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var mb = new MeshBuilder();
            BuildMesh(mb, frame);
            var model = mb.Build("model", go.transform, false);
            model.transform.localPosition = Vector3.zero;
            var b = go.AddComponent<Bike>();
            b.Owner = owner;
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

        public void Park()
        {
            Vector3 p = transform.position;
            Quaternion r = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            Rider = null;
            transform.SetParent(parkParent, true);
            transform.position = p + transform.right * 0.45f;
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
        public static void BuildMesh(MeshBuilder mb, Color frameColour)
        {
            var frame = Mats.Metallic(frameColour, 0.7f, 0.4f);
            var tyre = Mats.Black;
            var steel = Mats.Metal;
            float r = 0.34f;
            Vector3 rear = new Vector3(0, r, -0.52f), front = new Vector3(0, r, 0.55f);
            Ring(mb, tyre, rear, r, 0.05f); Ring(mb, tyre, front, r, 0.05f);
            Ring(mb, steel, rear, r - 0.05f, 0.02f); Ring(mb, steel, front, r - 0.05f, 0.02f);
            Vector3 crank = new Vector3(0, 0.3f, -0.05f), seat = new Vector3(0, 0.88f, -0.2f), head = new Vector3(0, 0.88f, 0.38f);
            Tube(mb, frame, rear, crank, 0.018f);
            Tube(mb, frame, rear, seat, 0.016f);
            Tube(mb, frame, crank, seat, 0.022f);
            Tube(mb, frame, crank, head, 0.024f);
            Tube(mb, frame, seat, head, 0.02f);
            Tube(mb, frame, head, front, 0.02f);
            Tube(mb, steel, seat, seat + new Vector3(0, 0.1f, -0.02f), 0.012f);
            mb.Box(Mats.Colored(new Color(0.1f, 0.08f, 0.07f), 0.2f), seat + new Vector3(-0.08f, 0.1f, -0.14f), seat + new Vector3(0.08f, 0.15f, 0.1f));
            Tube(mb, steel, head, head + new Vector3(0, 0.15f, -0.05f), 0.014f);
            mb.Box(Mats.Black, head + new Vector3(-0.3f, 0.14f, -0.08f), head + new Vector3(0.3f, 0.18f, -0.04f));
            mb.Box(Mats.Black, crank + new Vector3(-0.12f, -0.02f, -0.02f), crank + new Vector3(0.12f, 0.02f, 0.02f));
            mb.Box(steel, front + new Vector3(-0.04f, 0.2f, 0.12f), front + new Vector3(0.04f, 0.28f, 0.2f));      // lamp
            mb.Box(Mats.Black, rear + new Vector3(-0.12f, 0.3f, -0.2f), rear + new Vector3(0.12f, 0.33f, 0.15f));  // rack
        }
    }
}
