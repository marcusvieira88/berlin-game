using System.Collections.Generic;
using Stralau.World;
using UnityEngine;

namespace Stralau.Characters
{
    public enum Hair { None, Short, Afro, Ponytail, Bun, Fringe, Curly, Long }

    /// <summary>Appearance of a procedural person.</summary>
    public class Look
    {
        public float Height = 1.75f;
        public float Build = 1f;           // shoulder/hip width factor
        public float Belly = 0f;           // 0 = none, 1 = big belly
        public bool Child;
        public Color Skin = new Color(0.85f, 0.7f, 0.58f);
        public Hair Hair = Hair.Short;
        public Color HairColor = new Color(0.25f, 0.18f, 0.12f);
        public Color Top = new Color(0.3f, 0.4f, 0.55f);
        public Color? Plaid;               // second plaid colour: top becomes an open flannel shirt over 'Under'
        public Color Under = new Color(0.85f, 0.78f, 0.62f);
        public bool ShortSleeves;
        public Color Pants = new Color(0.2f, 0.22f, 0.3f);
        public bool Skirt;
        public Color Shoes = new Color(0.15f, 0.12f, 0.1f);
        public bool SunglassesOnHead, Glasses, Beard, Apron, Cane, Cap;
        public Color? Bag;
        public Color BeardColor = new Color(0.3f, 0.25f, 0.2f);
        public Color ApronColor = new Color(0.25f, 0.2f, 0.15f);
    }

    /// <summary>
    /// Builds a simple low-poly person from Unity's primitive meshes (no colliders), with pivots for a
    /// procedural walk cycle. Feet at local y = 0, facing +z.
    /// </summary>
    public class Humanoid : MonoBehaviour
    {
        public Transform Body, Head, ArmL, ArmR, LegL, LegR;
        public Look Look;
        public float Speed;                 // set by the owner (m/s), drives the walk cycle
        public bool Talking, Sitting, Swimming;
        public Transform LookTarget;
        float phase, nod;
        Vector3 lastPos;
        bool autoSpeed = true;

        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();

        static Mesh MeshOf(PrimitiveType t)
        {
            if (meshes.TryGetValue(t, out var m) && m != null) return m;
            var go = GameObject.CreatePrimitive(t);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            meshes[t] = m;
            return m;
        }

        static Transform Part(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Material mat, string name = "part", Vector3? euler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.AddComponent<MeshFilter>().sharedMesh = MeshOf(t);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go.transform;
        }

        static Transform Pivot(Transform parent, Vector3 pos, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }

        public static Humanoid Create(string name, Look look, Transform parent = null)
        {
            var root = new GameObject(name);
            if (parent) root.transform.SetParent(parent, false);
            var h = root.AddComponent<Humanoid>();
            h.Look = look;
            h.BuildModel();
            return h;
        }

        void BuildModel()
        {
            var L = Look;
            var skin = Mats.Skin(L.Skin);
            var top = L.Plaid.HasValue ? Mats.Plaid(L.Top, L.Plaid.Value) : Mats.Colored(L.Top, 0.1f);
            var under = Mats.Colored(L.Under, 0.1f);
            var pants = Mats.Colored(L.Pants, 0.15f);
            var shoes = Mats.Colored(L.Shoes, 0.3f);
            var hair = Mats.Colored(L.HairColor, 0.15f);
            var black = Mats.Black;

            // everything is modelled for a 1.75 m adult, then scaled; children get a bigger head
            var scaleRoot = Pivot(transform, Vector3.zero, "Model");
            float s = L.Height / 1.75f;
            scaleRoot.localScale = new Vector3(s * L.Build, s, s * Mathf.Lerp(1f, L.Build, 0.5f));
            Body = Pivot(scaleRoot, new Vector3(0, 0.92f, 0), "Body");
            float headScale = L.Child ? 1.25f : 1f;

            // legs
            LegL = Pivot(Body, new Vector3(-0.1f, 0, 0), "LegL");
            LegR = Pivot(Body, new Vector3(0.1f, 0, 0), "LegR");
            foreach (var leg in new[] { LegL, LegR })
            {
                if (!L.Skirt) Part(leg, PrimitiveType.Capsule, new Vector3(0, -0.44f, 0), new Vector3(0.15f, 0.45f, 0.15f), pants, "leg");
                else
                {
                    Part(leg, PrimitiveType.Capsule, new Vector3(0, -0.6f, 0), new Vector3(0.1f, 0.3f, 0.1f), skin, "leg");
                }
                Part(leg, PrimitiveType.Cube, new Vector3(0, -0.88f, 0.05f), new Vector3(0.12f, 0.08f, 0.27f), shoes, "shoe");
            }
            if (L.Skirt) Part(Body, PrimitiveType.Cylinder, new Vector3(0, -0.2f, 0), new Vector3(0.42f, 0.22f, 0.3f), pants, "skirt");

            // torso
            Part(Body, PrimitiveType.Cube, new Vector3(0, 0.03f, 0), new Vector3(0.34f, 0.18f, 0.2f), pants, "pelvis");
            if (L.Plaid.HasValue)
            {
                Part(Body, PrimitiveType.Capsule, new Vector3(0, 0.3f, 0), new Vector3(0.37f, 0.31f, 0.23f), under, "chest");
                // open flannel: two front panels and the back
                Part(Body, PrimitiveType.Cube, new Vector3(-0.12f, 0.3f, 0.06f), new Vector3(0.13f, 0.52f, 0.14f), top, "shirtL");
                Part(Body, PrimitiveType.Cube, new Vector3(0.12f, 0.3f, 0.06f), new Vector3(0.13f, 0.52f, 0.14f), top, "shirtR");
                Part(Body, PrimitiveType.Cube, new Vector3(0, 0.3f, -0.05f), new Vector3(0.38f, 0.54f, 0.15f), top, "shirtB");
            }
            else Part(Body, PrimitiveType.Capsule, new Vector3(0, 0.3f, 0), new Vector3(0.38f, 0.32f, 0.24f), top, "chest");
            if (L.Belly > 0)
                Part(Body, PrimitiveType.Sphere, new Vector3(0, 0.17f, 0.05f + 0.04f * L.Belly), new Vector3(0.38f + 0.12f * L.Belly, 0.36f + 0.06f * L.Belly, 0.3f + 0.14f * L.Belly), L.Plaid.HasValue ? under : top, "belly");
            if (L.Apron) Part(Body, PrimitiveType.Cube, new Vector3(0, 0.08f, 0.13f + 0.06f * L.Belly), new Vector3(0.32f, 0.55f, 0.02f), Mats.Colored(L.ApronColor, 0.1f), "apron");
            if (L.Bag.HasValue)
            {
                var bag = Mats.Colored(L.Bag.Value, 0.2f);
                Part(Body, PrimitiveType.Cube, new Vector3(0.21f, 0.02f, 0.06f), new Vector3(0.07f, 0.15f, 0.2f), bag, "bag");
                Part(Body, PrimitiveType.Cube, new Vector3(0, 0.33f, 0.125f), new Vector3(0.03f, 0.62f, 0.01f), bag, "strap", new Vector3(0, 0, -38f));
            }
            Part(Body, PrimitiveType.Cylinder, new Vector3(0, 0.63f, 0), new Vector3(0.09f, 0.05f, 0.09f), skin, "neck");

            // head
            Head = Pivot(Body, new Vector3(0, 0.66f, 0), "Head");
            var hp = Pivot(Head, Vector3.zero, "HeadScale");
            hp.localScale = Vector3.one * headScale;
            Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.12f, 0), new Vector3(0.21f, 0.25f, 0.23f), skin, "skull");
            Part(hp, PrimitiveType.Sphere, new Vector3(-0.045f, 0.14f, 0.103f), new Vector3(0.03f, 0.03f, 0.02f), black, "eye");
            Part(hp, PrimitiveType.Sphere, new Vector3(0.045f, 0.14f, 0.103f), new Vector3(0.03f, 0.03f, 0.02f), black, "eye");
            Part(hp, PrimitiveType.Cube, new Vector3(0, 0.1f, 0.115f), new Vector3(0.03f, 0.05f, 0.04f), skin, "nose");
            Part(hp, PrimitiveType.Cube, new Vector3(0, 0.045f, 0.105f), new Vector3(0.06f, 0.012f, 0.02f), Mats.Colored(L.Skin * 0.6f, 0.2f), "mouth");
            switch (L.Hair)
            {
                case Hair.Short:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.17f, -0.01f), new Vector3(0.225f, 0.2f, 0.24f), hair, "hair");
                    break;
                case Hair.Curly:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.18f, -0.01f), new Vector3(0.245f, 0.22f, 0.25f), hair, "hair");
                    break;
                case Hair.Afro:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.2f, -0.02f), new Vector3(0.31f, 0.27f, 0.31f), hair, "afro");
                    break;
                case Hair.Ponytail:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.17f, -0.012f), new Vector3(0.228f, 0.21f, 0.245f), hair, "hair");
                    Part(hp, PrimitiveType.Capsule, new Vector3(0, 0.08f, -0.15f), new Vector3(0.07f, 0.16f, 0.07f), hair, "ponytail", new Vector3(-20f, 0, 0));
                    break;
                case Hair.Long:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.17f, -0.012f), new Vector3(0.23f, 0.21f, 0.245f), hair, "hair");
                    Part(hp, PrimitiveType.Cube, new Vector3(0, 0.02f, -0.08f), new Vector3(0.22f, 0.3f, 0.1f), hair, "long");
                    break;
                case Hair.Bun:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.17f, -0.012f), new Vector3(0.224f, 0.2f, 0.24f), hair, "hair");
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.25f, -0.1f), new Vector3(0.1f, 0.1f, 0.1f), hair, "bun");
                    break;
                case Hair.Fringe:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.12f, -0.03f), new Vector3(0.222f, 0.14f, 0.22f), hair, "fringe");
                    break;
            }
            if (L.Cap) Part(hp, PrimitiveType.Cube, new Vector3(0, 0.22f, 0.07f), new Vector3(0.2f, 0.03f, 0.22f), Mats.Colored(L.Top * 0.7f, 0.2f), "cap");
            if (L.SunglassesOnHead)
            {
                Part(hp, PrimitiveType.Cube, new Vector3(-0.05f, 0.27f, 0.07f), new Vector3(0.07f, 0.035f, 0.05f), black, "shades", new Vector3(-35, 0, 0));
                Part(hp, PrimitiveType.Cube, new Vector3(0.05f, 0.27f, 0.07f), new Vector3(0.07f, 0.035f, 0.05f), black, "shades", new Vector3(-35, 0, 0));
            }
            if (L.Glasses)
            {
                Part(hp, PrimitiveType.Cube, new Vector3(0, 0.14f, 0.115f), new Vector3(0.16f, 0.035f, 0.01f), black, "glasses");
            }
            if (L.Beard) Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.04f, 0.06f), new Vector3(0.19f, 0.13f, 0.15f), Mats.Colored(L.BeardColor, 0.1f), "beard");

            // arms
            float sh = 0.21f * Mathf.Lerp(1f, 1.15f, L.Belly);
            ArmL = Pivot(Body, new Vector3(-sh, 0.56f, 0), "ArmL");
            ArmR = Pivot(Body, new Vector3(sh, 0.56f, 0), "ArmR");
            foreach (var arm in new[] { ArmL, ArmR })
            {
                float side = arm == ArmL ? -1 : 1;
                Part(arm, PrimitiveType.Capsule, new Vector3(side * 0.02f, -0.15f, 0), new Vector3(0.11f, 0.16f, 0.11f), top, "upper");
                Part(arm, PrimitiveType.Capsule, new Vector3(side * 0.03f, -0.43f, 0), new Vector3(0.09f, 0.16f, 0.09f), L.ShortSleeves ? skin : top, "lower");
                Part(arm, PrimitiveType.Sphere, new Vector3(side * 0.03f, -0.62f, 0), new Vector3(0.085f, 0.1f, 0.06f), skin, "hand");
            }
            if (L.Cane) Part(ArmR, PrimitiveType.Cylinder, new Vector3(0.05f, -0.98f, 0.08f), new Vector3(0.025f, 0.36f, 0.025f), Mats.Wood, "cane");

            foreach (var mr in GetComponentsInChildren<MeshRenderer>())
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            lastPos = transform.position;
        }

        /// <summary>Owner supplies the speed explicitly (e.g. the player controller).</summary>
        public void SetSpeed(float v) { autoSpeed = false; Speed = v; }

        public void SetVisible(bool v)
        {
            foreach (var mr in GetComponentsInChildren<MeshRenderer>()) mr.enabled = v;
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (autoSpeed)
            {
                Vector3 d = transform.position - lastPos; d.y = 0;
                Speed = Mathf.Lerp(Speed, d.magnitude / dt, 10f * dt);
            }
            lastPos = transform.position;
            float stride = Look.Child ? 9f : 6.5f;
            phase += Speed * stride * dt;
            float swing = Mathf.Clamp(Speed * 14f, 0f, 38f);
            float s = Mathf.Sin(phase);

            if (Sitting)
            {
                Body.localPosition = new Vector3(0, 0.5f, 0);
                LegL.localRotation = LegR.localRotation = Quaternion.Euler(-85f, 0, 0);
                ArmL.localRotation = ArmR.localRotation = Quaternion.Euler(-25f, 0, 0);
            }
            else if (Swimming)
            {
                Body.localPosition = new Vector3(0, 0.92f, 0);
                Body.localRotation = Quaternion.Euler(70f, 0, 0);
                LegL.localRotation = Quaternion.Euler(s * 20f, 0, 0);
                LegR.localRotation = Quaternion.Euler(-s * 20f, 0, 0);
                ArmL.localRotation = Quaternion.Euler(-150f + s * 40f, 0, 0);
                ArmR.localRotation = Quaternion.Euler(-150f - s * 40f, 0, 0);
            }
            else
            {
                Body.localRotation = Quaternion.identity;
                float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.03f * Mathf.Clamp01(Speed / 2f);
                float breathe = Mathf.Sin(Time.time * 1.6f + GetInstanceID()) * 0.004f;
                Body.localPosition = new Vector3(0, 0.92f + bob + breathe, 0);
                LegL.localRotation = Quaternion.Euler(s * swing, 0, 0);
                LegR.localRotation = Quaternion.Euler(-s * swing, 0, 0);
                float armOut = Look.Belly > 0 ? 8f : 4f;
                ArmL.localRotation = Quaternion.Euler(-s * swing * 0.8f, 0, -armOut);
                ArmR.localRotation = Quaternion.Euler(s * swing * 0.8f, 0, armOut);
            }

            // head: nod while talking, otherwise look towards the target
            nod = Talking ? Mathf.Sin(Time.time * 7f) * 4f : Mathf.MoveTowards(nod, 0, 30f * dt);
            Quaternion headRot = Quaternion.Euler(nod, 0, 0);
            if (LookTarget != null && !Swimming)
            {
                Vector3 to = LookTarget.position - Head.position;
                Vector3 local = transform.InverseTransformDirection(to);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -60f, 60f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -25f, 25f);
                headRot = Quaternion.Euler(pitch + nod, yaw, 0);
            }
            Head.localRotation = Quaternion.Slerp(Head.localRotation, headRot, 6f * dt);
        }

        // ------------------------------------------------------------------ the two protagonists
        public static Look Marcus => new Look
        {
            Height = 1.80f, Build = 1.05f,
            Skin = new Color(0.47f, 0.31f, 0.21f),
            Hair = Hair.Afro, HairColor = new Color(0.07f, 0.05f, 0.04f),
            Top = new Color(0.72f, 0.08f, 0.1f), ShortSleeves = true,       // plain red jersey
            Pants = new Color(0.12f, 0.12f, 0.14f),
            Shoes = new Color(0.86f, 0.72f, 0.32f),
        };

        public static Look Avgu => new Look
        {
            Height = 1.68f, Build = 0.92f,
            Skin = new Color(0.94f, 0.8f, 0.7f),
            Hair = Hair.Ponytail, HairColor = new Color(0.36f, 0.22f, 0.12f),
            SunglassesOnHead = true,
            Top = new Color(0.45f, 0.3f, 0.6f), Plaid = new Color(0.95f, 0.93f, 0.97f),
            Under = new Color(0.86f, 0.78f, 0.64f),
            Pants = new Color(0.26f, 0.37f, 0.58f),
            Shoes = new Color(0.95f, 0.95f, 0.94f),
            Bag = new Color(0.76f, 0.66f, 0.86f),
        };
    }
}
