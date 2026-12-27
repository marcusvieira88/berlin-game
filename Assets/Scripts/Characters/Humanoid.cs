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
        // street / football clothes
        public Color? Collar, SleeveTrim;  // contrasting collar and sleeve cuffs (football shirt)
        public bool Oversized;             // wide, long T-shirt
        public bool Baggy;                 // wide trousers
        public bool ChunkyShoes;           // big sneakers with a light sole
        public Color? Chain;               // neck chain with a pendant
        public bool Earrings;
        public string FrontText, BackText, BackName;   // prints on the shirt
        public float FrontTextSize = 0.008f, BackTextSize = 0.024f;
        public Color PrintColor = Color.white;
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
        public bool Talking, Sitting, Swimming, Riding;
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
                if (!L.Skirt) Part(leg, PrimitiveType.Capsule, new Vector3(0, -0.44f, 0), L.Baggy ? new Vector3(0.19f, 0.45f, 0.19f) : new Vector3(0.15f, 0.45f, 0.15f), pants, "leg");
                else
                {
                    Part(leg, PrimitiveType.Capsule, new Vector3(0, -0.6f, 0), new Vector3(0.1f, 0.3f, 0.1f), skin, "leg");
                }
                if (L.ChunkyShoes)
                {
                    Part(leg, PrimitiveType.Cube, new Vector3(0, -0.86f, 0.05f), new Vector3(0.15f, 0.1f, 0.3f), shoes, "shoe");
                    Part(leg, PrimitiveType.Cube, new Vector3(0, -0.905f, 0.05f), new Vector3(0.16f, 0.035f, 0.31f), Mats.Colored(new Color(0.86f, 0.84f, 0.78f), 0.2f), "sole");
                }
                else Part(leg, PrimitiveType.Cube, new Vector3(0, -0.88f, 0.05f), new Vector3(0.12f, 0.08f, 0.27f), shoes, "shoe");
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
            else
            {
                var chest = L.Oversized ? new Vector3(0.43f, 0.34f, 0.28f) : new Vector3(0.38f, 0.32f, 0.24f);
                Part(Body, PrimitiveType.Capsule, new Vector3(0, 0.3f, 0), chest, top, "chest");
                if (L.Oversized) Part(Body, PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(0.41f, 0.09f, 0.28f), top, "hem");
                float fz = chest.z * 0.5f + 0.006f;
                if (!string.IsNullOrEmpty(L.FrontText))
                    Gameplay.Boat.AddLabel(Body, L.FrontText, new Vector3(0, L.Oversized ? 0.33f : 0.4f, fz), Quaternion.Euler(0, 180, 0), L.FrontTextSize, L.PrintColor);
                if (!string.IsNullOrEmpty(L.BackName))
                    Gameplay.Boat.AddLabel(Body, L.BackName, new Vector3(0, 0.45f, -fz), Quaternion.identity, L.BackTextSize * 0.3f, L.PrintColor);
                if (!string.IsNullOrEmpty(L.BackText))
                    Gameplay.Boat.AddLabel(Body, L.BackText, new Vector3(0, string.IsNullOrEmpty(L.BackName) ? 0.36f : 0.3f, -fz), Quaternion.identity, L.BackTextSize, L.PrintColor);
            }
            if (L.Collar.HasValue)
                Part(Body, PrimitiveType.Cylinder, new Vector3(0, 0.6f, 0), new Vector3(0.17f, 0.02f, 0.15f), Mats.Colored(L.Collar.Value, 0.15f), "collar");
            if (L.Chain.HasValue)
            {
                var gold = Mats.Colored(L.Chain.Value, 0.75f);
                Part(Body, PrimitiveType.Cylinder, new Vector3(0, 0.575f, 0.015f), new Vector3(0.2f, 0.006f, 0.19f), gold, "chain", new Vector3(18f, 0, 0));
                Part(Body, PrimitiveType.Cube, new Vector3(0, 0.49f, L.Oversized ? 0.145f : 0.125f), new Vector3(0.035f, 0.045f, 0.012f), gold, "pendant");
            }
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
                    // long and straight: a smooth cap with a centre parting, a curtain down the back past the
                    // shoulder blades and two strands that frame the face and fall over the shoulders
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.175f, -0.012f), new Vector3(0.232f, 0.215f, 0.248f), hair, "hair");
                    Part(hp, PrimitiveType.Cube, new Vector3(0, -0.06f, -0.095f), new Vector3(0.225f, 0.46f, 0.07f), hair, "long");
                    Part(hp, PrimitiveType.Cube, new Vector3(0, -0.29f, -0.11f), new Vector3(0.2f, 0.06f, 0.05f), hair, "ends");
                    foreach (var sx in new[] { -1f, 1f })
                        Part(hp, PrimitiveType.Cube, new Vector3(sx * 0.108f, 0.0f, 0.005f), new Vector3(0.035f, 0.36f, 0.13f), hair, "strand", new Vector3(0, 0, sx * 3f));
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
            if (L.Earrings && L.Chain.HasValue)
                foreach (float ex in new[] { -0.105f, 0.105f })
                    Part(hp, PrimitiveType.Sphere, new Vector3(ex, 0.07f, 0.0f), new Vector3(0.012f, 0.035f, 0.035f), Mats.Colored(L.Chain.Value, 0.75f), "earring");
            if (L.Beard) Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.04f, 0.06f), new Vector3(0.19f, 0.13f, 0.15f), Mats.Colored(L.BeardColor, 0.1f), "beard");

            // arms
            float sh = 0.21f * Mathf.Lerp(1f, 1.15f, L.Belly);
            ArmL = Pivot(Body, new Vector3(-sh, 0.56f, 0), "ArmL");
            ArmR = Pivot(Body, new Vector3(sh, 0.56f, 0), "ArmR");
            foreach (var arm in new[] { ArmL, ArmR })
            {
                float side = arm == ArmL ? -1 : 1;
                float sleeve = L.Oversized ? 0.135f : 0.11f;
                Part(arm, PrimitiveType.Capsule, new Vector3(side * 0.02f, -0.15f, 0), new Vector3(sleeve, 0.16f, sleeve), top, "upper");
                if (L.SleeveTrim.HasValue)
                    Part(arm, PrimitiveType.Cylinder, new Vector3(side * 0.02f, -0.27f, 0), new Vector3(0.118f, 0.02f, 0.118f), Mats.Colored(L.SleeveTrim.Value, 0.15f), "cuff");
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

            if (Riding)
            {
                // on a bike: hips on the saddle, leaning to the handlebar, pedalling with the speed
                float ped = Mathf.Sin(phase * 0.7f);
                Body.localPosition = new Vector3(0, 1.0f, -0.12f);
                Body.localRotation = Quaternion.Euler(16f, 0, 0);
                LegL.localRotation = Quaternion.Euler(-48f + ped * 32f, 0, 0);
                LegR.localRotation = Quaternion.Euler(-48f - ped * 32f, 0, 0);
                ArmL.localRotation = ArmR.localRotation = Quaternion.Euler(-62f, 0, 0);
            }
            else if (Sitting)
            {
                Body.localRotation = Quaternion.identity;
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
            // the yellow shirt of the Brazilian national team: green collar and cuffs, number 9 on the back
            Top = new Color(0.99f, 0.84f, 0.08f), ShortSleeves = true,
            Collar = new Color(0.0f, 0.52f, 0.24f), SleeveTrim = new Color(0.0f, 0.52f, 0.24f),
            FrontText = "BRASIL", BackName = "MARCUS", BackText = "9", PrintColor = new Color(0.0f, 0.45f, 0.22f),
            Pants = new Color(0.12f, 0.12f, 0.14f),
            Shoes = new Color(0.94f, 0.94f, 0.92f),
        };

        public static Look Avgu => new Look
        {
            Height = 1.80f, Build = 0.92f,              // as tall as Marcus
            Skin = new Color(0.94f, 0.8f, 0.7f),
            Hair = Hair.Long, HairColor = new Color(0.4f, 0.25f, 0.13f),   // long, straight, brown
            SunglassesOnHead = true,
            // hip-hop: oversized black Kanye West tee, baggy olive cargos, chunky white sneakers, gold chain
            Top = new Color(0.07f, 0.07f, 0.08f), ShortSleeves = true, Oversized = true,
            FrontText = "YE", FrontTextSize = 0.02f, BackText = "KANYE\nWEST", BackTextSize = 0.014f, PrintColor = new Color(0.93f, 0.93f, 0.9f),
            Pants = new Color(0.33f, 0.35f, 0.24f), Baggy = true,
            Shoes = new Color(0.96f, 0.96f, 0.95f), ChunkyShoes = true,
            Chain = new Color(0.93f, 0.75f, 0.3f), Earrings = true,
            Bag = new Color(0.1f, 0.1f, 0.11f),
        };
    }
}
