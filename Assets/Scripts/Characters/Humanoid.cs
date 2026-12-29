using System.Collections.Generic;
using Stralau.World;
using UnityEngine;

namespace Stralau.Characters
{
    public enum Hair { None, Short, Afro, Ponytail, Bun, Fringe, Curly, Long, BigCurls }

    /// <summary>Appearance of a procedural person.</summary>
    public class Look
    {
        public float Height = 1.75f;
        public float Build = 1f;           // shoulder/hip width factor
        public float Belly = 0f;           // 0 = none, 1 = big belly
        public bool Child;
        public bool? Woman;                // null: guessed from hair and skirt
        public bool IsWoman => Woman ?? (Skirt || Hair == Hair.Long || Hair == Hair.Bun || Hair == Hair.Ponytail);
        public Color EyeColor = new Color(0.25f, 0.15f, 0.08f);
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
        public Transform Body, Head, ArmL, ArmR, LegL, LegR, KneeL, KneeR, ElbowL, ElbowR;
        public Look Look;
        public float Speed;                 // set by the owner (m/s), drives the walk cycle
        public bool Talking, Sitting, Swimming, Riding;
        public bool Reading;
        public string DanceStyle;           // set while dancing at a party (techno, jazz, disco, samba, gala); null otherwise                // seated, holding a newspaper open in front of the chest with both hands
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
            bool woman = L.IsWoman;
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
            float hipW = woman ? 1.08f : 1f, shW = woman ? 0.9f : 1.06f;

            // legs: thigh, knee joint, calf, ankle and a shaped shoe
            LegL = Pivot(Body, new Vector3(-0.1f * hipW, 0, 0), "LegL");
            LegR = Pivot(Body, new Vector3(0.1f * hipW, 0, 0), "LegR");
            foreach (var leg in new[] { LegL, LegR })
            {
                var knee = Pivot(leg, new Vector3(0, -0.46f, 0), "Knee");
                if (leg == LegL) KneeL = knee; else KneeR = knee;
                float bag = L.Baggy ? 1.25f : 1f;
                if (!L.Skirt)
                {
                    Part(leg, PrimitiveType.Capsule, new Vector3(0, -0.23f, 0), new Vector3(0.165f * bag, 0.25f, 0.17f * bag), pants, "thigh");
                    Part(knee, PrimitiveType.Sphere, new Vector3(0, 0, 0.005f), new Vector3(0.125f * bag, 0.12f, 0.13f * bag), pants, "knee");
                    Part(knee, PrimitiveType.Capsule, new Vector3(0, -0.2f, -0.005f), new Vector3(0.12f * bag, 0.22f, 0.125f * bag), pants, "calf");
                }
                else
                {
                    Part(leg, PrimitiveType.Capsule, new Vector3(0, -0.25f, 0), new Vector3(0.12f, 0.24f, 0.12f), skin, "thigh");
                    Part(knee, PrimitiveType.Capsule, new Vector3(0, -0.2f, -0.01f), new Vector3(0.085f, 0.22f, 0.095f), skin, "calf");
                }
                Foot(knee, shoes, L.ChunkyShoes ? Mats.Colored(new Color(0.86f, 0.84f, 0.78f), 0.2f) : Mats.Colored(L.Shoes * 0.55f, 0.2f), L.ChunkyShoes, L.Skirt ? skin : pants);
            }
            if (L.Skirt) Part(Body, PrimitiveType.Cylinder, new Vector3(0, -0.2f, 0), new Vector3(0.42f, 0.22f, 0.3f), pants, "skirt");

            // torso: hips, waist, rib cage and rounded shoulders
            Part(Body, PrimitiveType.Sphere, new Vector3(0, 0.02f, 0), new Vector3(0.35f * hipW, 0.24f, 0.23f), pants, "pelvis");
            Vector3 chest;
            if (L.Plaid.HasValue)
            {
                chest = new Vector3(0.37f, 0.31f, 0.23f);
                Part(Body, PrimitiveType.Capsule, new Vector3(0, 0.3f, 0), chest, under, "chest");
                // open flannel: two front panels and the back
                Part(Body, PrimitiveType.Cube, new Vector3(-0.12f, 0.3f, 0.06f), new Vector3(0.13f, 0.52f, 0.14f), top, "shirtL");
                Part(Body, PrimitiveType.Cube, new Vector3(0.12f, 0.3f, 0.06f), new Vector3(0.13f, 0.52f, 0.14f), top, "shirtR");
                Part(Body, PrimitiveType.Cube, new Vector3(0, 0.3f, -0.05f), new Vector3(0.38f, 0.54f, 0.15f), top, "shirtB");
            }
            else if (L.Oversized)
            {
                chest = new Vector3(0.43f, 0.34f, 0.28f);
                Part(Body, PrimitiveType.Capsule, new Vector3(0, 0.3f, 0), chest, top, "chest");
                Part(Body, PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(0.41f, 0.09f, 0.28f), top, "hem");
            }
            else
            {
                chest = new Vector3(0.38f * shW, 0.3f, 0.24f);
                Part(Body, PrimitiveType.Capsule, new Vector3(0, 0.17f, 0), new Vector3((woman ? 0.29f : 0.33f), 0.17f, 0.21f), top, "waist");
                Part(Body, PrimitiveType.Capsule, new Vector3(0, 0.45f, 0), new Vector3(0.2f, chest.x * 0.52f, chest.z * 0.95f), top, "ribs", new Vector3(0, 0, 90));   // shoulder line
                Part(Body, PrimitiveType.Capsule, new Vector3(0, 0.31f, 0), new Vector3(chest.x * 0.92f, 0.22f, chest.z), top, "chest");
                if (woman && !L.Child) Part(Body, PrimitiveType.Sphere, new Vector3(0, 0.37f, 0.06f), new Vector3(0.3f, 0.15f, 0.17f), top, "bust");
            }
            if (!L.Plaid.HasValue)
                foreach (var sx in new[] { -1f, 1f })
                    Part(Body, PrimitiveType.Sphere, new Vector3(sx * 0.17f * shW, 0.5f, 0), new Vector3(0.115f, 0.1f, 0.13f) * (L.Oversized ? 1.15f : 1f), top, "shoulder");
            {
                float fz = chest.z * 0.5f + 0.006f;
                if (!string.IsNullOrEmpty(L.FrontText))
                    Gameplay.Boat.AddLabel(Body, L.FrontText, new Vector3(0, L.Oversized ? 0.33f : 0.4f, fz), Quaternion.Euler(0, 180, 0), L.FrontTextSize, L.PrintColor);
                if (!string.IsNullOrEmpty(L.BackName))
                    Gameplay.Boat.AddLabel(Body, L.BackName, new Vector3(0, 0.45f, -fz), Quaternion.identity, L.BackTextSize * 0.3f, L.PrintColor);
                if (!string.IsNullOrEmpty(L.BackText))
                    Gameplay.Boat.AddLabel(Body, L.BackText, new Vector3(0, string.IsNullOrEmpty(L.BackName) ? 0.36f : 0.3f, -fz), Quaternion.identity, L.BackTextSize, L.PrintColor);
            }
            // trapezius: the shirt rises from the shoulders into the base of the neck, so the neck doesn't stand on a flat top
            Part(Body, PrimitiveType.Sphere, new Vector3(0, 0.545f, -0.005f), new Vector3(chest.x * (L.Oversized ? 0.78f : 0.7f), 0.11f, chest.z * 0.82f), L.Plaid.HasValue ? top : top, "trapezius");
            if (L.Collar.HasValue)
                Part(Body, PrimitiveType.Cylinder, new Vector3(0, 0.583f, 0.004f), new Vector3(woman ? 0.135f : 0.15f, 0.014f, woman ? 0.125f : 0.14f), Mats.Colored(L.Collar.Value, 0.15f), "collar");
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
            // neck: short and solid, slightly forward, tapering into the jaw
            Part(Body, PrimitiveType.Cylinder, new Vector3(0, 0.6f, 0.008f), new Vector3(woman ? 0.098f : 0.118f, 0.05f, woman ? 0.1f : 0.115f), skin, "neck");
            Part(Body, PrimitiveType.Sphere, new Vector3(0, 0.638f, 0.012f), new Vector3(woman ? 0.1f : 0.12f, 0.05f, woman ? 0.1f : 0.115f), skin, "neckTop");

            // head: skull, jaw and chin, ears, eyes with white, iris and pupil, brows, nose, lips
            Head = Pivot(Body, new Vector3(0, 0.645f, 0), "Head");
            var hp = Pivot(Head, Vector3.zero, "HeadScale");
            hp.localScale = Vector3.one * headScale;
            Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.135f, -0.005f), new Vector3(0.2f, 0.24f, 0.225f), skin, "skull");
            Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.055f, 0.022f), new Vector3(woman ? 0.15f : 0.165f, 0.13f, 0.165f), skin, "jaw");
            Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.03f, 0.075f), new Vector3(0.06f, 0.05f, 0.05f), skin, "chin");
            foreach (var sx in new[] { -1f, 1f })
            {
                Part(hp, PrimitiveType.Sphere, new Vector3(sx * 0.099f, 0.125f, 0f), new Vector3(0.026f, 0.06f, 0.042f), skin, "ear");
                Part(hp, PrimitiveType.Sphere, new Vector3(sx * 0.042f, 0.148f, 0.098f), new Vector3(0.036f, 0.022f, 0.02f), Mats.Colored(new Color(0.93f, 0.91f, 0.87f), 0.5f), "eyewhite");
                Part(hp, PrimitiveType.Sphere, new Vector3(sx * 0.042f, 0.148f, 0.106f), new Vector3(0.017f, 0.017f, 0.008f), Mats.Colored(L.EyeColor, 0.6f), "iris");
                Part(hp, PrimitiveType.Sphere, new Vector3(sx * 0.042f, 0.148f, 0.1095f), new Vector3(0.008f, 0.008f, 0.004f), black, "pupil");
                Part(hp, PrimitiveType.Cube, new Vector3(sx * 0.044f, 0.175f, 0.104f), new Vector3(0.048f, woman ? 0.007f : 0.011f, 0.012f), Mats.Colored(L.Hair == Hair.None ? L.Skin * 0.5f : L.HairColor * 0.9f, 0.1f), "brow", new Vector3(0, 0, sx * -8f));
            }
            Part(hp, PrimitiveType.Cube, new Vector3(0, 0.122f, 0.11f), new Vector3(0.024f, 0.05f, 0.03f), skin, "nose", new Vector3(-14f, 0, 0));
            Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.098f, 0.118f), new Vector3(0.036f, 0.026f, 0.03f), skin, "nosetip");
            var lip = Mats.Skin(Color.Lerp(L.Skin * 0.85f, new Color(0.62f, 0.28f, 0.28f), woman ? 0.4f : 0.22f));
            Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.067f, 0.1f), new Vector3(0.05f, 0.013f, 0.02f), lip, "lipU");
            Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.055f, 0.098f), new Vector3(0.046f, 0.016f, 0.022f), lip, "lipL");
            switch (L.Hair)
            {
                case Hair.Short:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.18f, -0.012f), new Vector3(0.215f, 0.2f, 0.24f), hair, "hair");
                    break;
                case Hair.Curly:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.185f, -0.012f), new Vector3(0.235f, 0.22f, 0.25f), hair, "hair");
                    Curls(hp, L, new Vector3(0, 0.19f, -0.012f), new Vector3(0.118f, 0.11f, 0.125f), 18, 0.035f);
                    break;
                case Hair.Afro:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.2f, -0.02f), new Vector3(0.31f, 0.27f, 0.31f), hair, "afro");
                    break;
                case Hair.BigCurls:
                    // big volume of tight curls: a dark core with many small ringlets on its surface
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.225f, -0.045f), new Vector3(0.28f, 0.24f, 0.28f), hair, "curls");
                    Curls(hp, L, new Vector3(0, 0.225f, -0.045f), new Vector3(0.145f, 0.125f, 0.145f), 70, 0.05f);
                    break;
                case Hair.Ponytail:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.18f, -0.014f), new Vector3(0.218f, 0.21f, 0.245f), hair, "hair");
                    Part(hp, PrimitiveType.Capsule, new Vector3(0, 0.08f, -0.15f), new Vector3(0.07f, 0.16f, 0.07f), hair, "ponytail", new Vector3(-20f, 0, 0));
                    break;
                case Hair.Long:
                    // long and straight: a smooth cap with a centre parting, a curtain down the back past the
                    // shoulder blades and two strands that frame the face and fall over the shoulders
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.183f, -0.014f), new Vector3(0.222f, 0.215f, 0.248f), hair, "hair");
                    Part(hp, PrimitiveType.Capsule, new Vector3(0, -0.06f, -0.095f), new Vector3(0.22f, 0.25f, 0.07f), hair, "long");
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, -0.29f, -0.11f), new Vector3(0.2f, 0.06f, 0.05f), hair, "ends");
                    foreach (var sx in new[] { -1f, 1f })
                        Part(hp, PrimitiveType.Capsule, new Vector3(sx * 0.103f, 0.0f, 0.005f), new Vector3(0.035f, 0.19f, 0.12f), hair, "strand", new Vector3(0, 0, sx * 3f));
                    break;
                case Hair.Bun:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.18f, -0.014f), new Vector3(0.214f, 0.2f, 0.24f), hair, "hair");
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.26f, -0.1f), new Vector3(0.1f, 0.1f, 0.1f), hair, "bun");
                    break;
                case Hair.Fringe:
                    Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.13f, -0.035f), new Vector3(0.212f, 0.14f, 0.22f), hair, "fringe");
                    break;
            }
            if (L.Cap) Part(hp, PrimitiveType.Cube, new Vector3(0, 0.23f, 0.07f), new Vector3(0.2f, 0.03f, 0.22f), Mats.Colored(L.Top * 0.7f, 0.2f), "cap");
            if (L.SunglassesOnHead)
            {
                // pushed up onto the hair: thin lenses lying back on the crown, a bridge, the arms running back over the ears
                var lens = Mats.Colored(new Color(0.05f, 0.05f, 0.06f), 0.85f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Part(hp, PrimitiveType.Cube, new Vector3(sx * 0.047f, 0.265f, 0.079f), new Vector3(0.072f, 0.01f, 0.05f), lens, "shades", new Vector3(-22f, 0, sx * -6f));
                    Part(hp, PrimitiveType.Cube, new Vector3(sx * 0.103f, 0.245f, -0.005f), new Vector3(0.008f, 0.008f, 0.13f), black, "shadesArm", new Vector3(-12f, 0, 0));
                }
                Part(hp, PrimitiveType.Cube, new Vector3(0, 0.27f, 0.09f), new Vector3(0.025f, 0.008f, 0.01f), black, "shadesBridge", new Vector3(-22f, 0, 0));
            }
            if (L.Glasses)
            {
                foreach (var sx in new[] { -1f, 1f })
                    Part(hp, PrimitiveType.Cylinder, new Vector3(sx * 0.043f, 0.148f, 0.118f), new Vector3(0.042f, 0.002f, 0.034f), black, "lens", new Vector3(90, 0, 0));
                Part(hp, PrimitiveType.Cube, new Vector3(0, 0.152f, 0.118f), new Vector3(0.02f, 0.005f, 0.005f), black, "bridge");
            }
            if (L.Earrings && L.Chain.HasValue)
                foreach (float ex in new[] { -0.1f, 0.1f })
                    Part(hp, PrimitiveType.Sphere, new Vector3(ex, 0.085f, 0.0f), new Vector3(0.012f, 0.035f, 0.035f), Mats.Colored(L.Chain.Value, 0.75f), "earring");
            if (L.Beard)
            {
                var beard = Mats.Colored(L.BeardColor, 0.1f);
                Part(hp, PrimitiveType.Sphere, new Vector3(0, 0.045f, 0.045f), new Vector3(0.18f, 0.12f, 0.15f), beard, "beard");
                Part(hp, PrimitiveType.Cube, new Vector3(0, 0.077f, 0.105f), new Vector3(0.06f, 0.012f, 0.012f), beard, "moustache");
            }

            // arms: rounded upper arm, forearm, hand with a thumb
            float sh = 0.21f * shW * Mathf.Lerp(1f, 1.15f, L.Belly);
            ArmL = Pivot(Body, new Vector3(-sh, 0.54f, 0), "ArmL");
            ArmR = Pivot(Body, new Vector3(sh, 0.54f, 0), "ArmR");
            foreach (var arm in new[] { ArmL, ArmR })
            {
                float side = arm == ArmL ? -1 : 1;
                float sleeve = L.Oversized ? 0.135f : woman ? 0.095f : 0.11f;
                Part(arm, PrimitiveType.Capsule, new Vector3(side * 0.02f, -0.15f, 0), new Vector3(sleeve, 0.16f, sleeve), top, "upper");
                if (L.SleeveTrim.HasValue)
                    Part(arm, PrimitiveType.Cylinder, new Vector3(side * 0.02f, -0.27f, 0), new Vector3(0.118f, 0.02f, 0.118f), Mats.Colored(L.SleeveTrim.Value, 0.15f), "cuff");
                float fore = woman ? 0.075f : 0.085f;
                // the elbow: forearm, hand and thumb turn on their own pivot (drinking, holding a cup)
                var elbow = Pivot(arm, new Vector3(side * 0.025f, -0.29f, 0), "Elbow");
                if (arm == ArmL) ElbowL = elbow; else ElbowR = elbow;
                Part(elbow, PrimitiveType.Sphere, new Vector3(side * 0.003f, 0f, 0.003f), new Vector3(fore * 1.05f, fore * 1.05f, fore * 1.05f), L.ShortSleeves ? skin : top, "elbow");
                Part(elbow, PrimitiveType.Capsule, new Vector3(side * 0.005f, -0.14f, 0.01f), new Vector3(fore, 0.165f, fore), L.ShortSleeves ? skin : top, "lower", new Vector3(-4f, 0, 0));
                Part(elbow, PrimitiveType.Capsule, new Vector3(side * 0.005f, -0.34f, 0.012f), new Vector3(0.07f, 0.07f, 0.035f), skin, "hand");
                Part(elbow, PrimitiveType.Capsule, new Vector3(side * 0.005f, -0.31f, 0.035f), new Vector3(0.022f, 0.035f, 0.022f), skin, "thumb", new Vector3(-30f, 0, 0));
            }
            if (L.Cane) Part(ElbowR, PrimitiveType.Cylinder, new Vector3(0.025f, -0.69f, 0.08f), new Vector3(0.025f, 0.36f, 0.025f), Mats.Wood, "cane");

            // one mesh per moving part instead of dozens of primitives: far fewer draw calls
            foreach (var pivot in new[] { Body, hp, ArmL, ArmR, ElbowL, ElbowR, LegL, LegR, KneeL, KneeR }) Merge(pivot);

            foreach (var mr in GetComponentsInChildren<MeshRenderer>())
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            lastPos = transform.position;
        }

        static void Curls(Transform hp, Look L, Vector3 c, Vector3 radius, int count, float size)
        {
            var dark = Mats.Colored(L.HairColor * 0.75f, 0.2f);
            var light = Mats.Colored(Color.Lerp(L.HairColor, new Color(0.35f, 0.25f, 0.18f), 0.35f), 0.25f);
            var rng = new System.Random(count * 7 + 3);
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < count * 2 && count > 0; i++)
            {
                // points spread evenly over the sphere (Fibonacci), keeping the face free
                float y = 1f - (i + 0.5f) / count;
                if (y < -1f) break;
                float r = Mathf.Sqrt(1f - y * y), a = i * golden;
                Vector3 d = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                if (d.z > 0.3f && d.y < 0.45f) continue;          // the face and forehead
                if (d.y < -0.45f && d.z > -0.5f) continue;         // below the ears at the sides and front
                float k = size * (0.8f + 0.4f * (float)rng.NextDouble());
                var p = c + Vector3.Scale(d, radius);
                Part(hp, PrimitiveType.Sphere, p, new Vector3(k, k * 1.15f, k), (i % 3 == 0) ? light : dark, "curl",
                     new Vector3(rng.Next(360), rng.Next(360), 0));
            }
        }

        /// <summary>Combines the primitive parts directly under a pivot into one mesh (one sub-mesh per material).</summary>
        static void Merge(Transform pivot)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var parts = new List<GameObject>();
            Matrix4x4 toLocal = pivot.worldToLocalMatrix;
            for (int i = 0; i < pivot.childCount; i++)
            {
                var c = pivot.GetChild(i);
                var mf = c.GetComponent<MeshFilter>();
                var mr = c.GetComponent<MeshRenderer>();
                if (mf == null || mr == null || c.childCount > 0) continue;
                if (!groups.TryGetValue(mr.sharedMaterial, out var list)) groups[mr.sharedMaterial] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = toLocal * c.localToWorldMatrix });
                parts.Add(c.gameObject);
            }
            if (parts.Count < 2) return;
            var subs = new List<CombineInstance>();
            var mats = new List<Material>();
            int verts = 0;
            foreach (var kv in groups)
            {
                var sub = new Mesh();
                foreach (var ci in kv.Value) verts += ci.mesh.vertexCount;
                sub.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                sub.CombineMeshes(kv.Value.ToArray(), true, true);
                subs.Add(new CombineInstance { mesh = sub, transform = Matrix4x4.identity });
                mats.Add(kv.Key);
            }
            var mesh = new Mesh { name = pivot.name + " merged" };
            if (verts > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.CombineMeshes(subs.ToArray(), false, false);
            foreach (var ci in subs) Object.Destroy(ci.mesh);
            var go = new GameObject("merged");
            go.transform.SetParent(pivot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            foreach (var p in parts) { p.SetActive(false); Object.Destroy(p); }
        }

        /// <summary>Owner supplies the speed explicitly (e.g. the player controller).</summary>
        public void SetSpeed(float v) { autoSpeed = false; Speed = v; }

        public void SetVisible(bool v)
        {
            foreach (var mr in GetComponentsInChildren<MeshRenderer>()) mr.enabled = v;
        }

        // ---- sitting down onto whatever is under the hips: a bench, chair, stool, pew or boat thwart
        float seatLocalY = 0.5f, seatLocalZ = 0f, seatCheckTime = -10f;
        Vector3 seatCheckPos = new Vector3(1e9f, 0, 0);
        static readonly RaycastHit[] seatHits = new RaycastHit[16];

        /// <summary>Looks for a seat surface 28-72 cm above the feet, from just in front of the body to 60 cm behind it, and
        /// puts the hips on it (about 8 cm above the surface, a little in from the front edge). Without one, the default pose.</summary>
        void FindSeat()
        {
            Vector3 pos = transform.position;
            if ((pos - seatCheckPos).sqrMagnitude < 0.04f || Time.time - seatCheckTime < 1f) return;
            seatCheckPos = pos; seatCheckTime = Time.time;
            float sc = Mathf.Max(0.3f, Look != null ? Look.Height / 1.75f : 1f);
            Vector3 f = transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) return;
            f.Normalize();
            float front = float.NaN, rear = float.NaN, yFront = 0f;
            for (float back = -0.1f; back <= 0.61f; back += 0.05f)
            {
                Vector3 o = pos + Vector3.up * 1.3f - f * back;
                int n = Physics.RaycastNonAlloc(o, Vector3.down, seatHits, 1.6f, ~0, QueryTriggerInteraction.Ignore);
                float top = float.NegativeInfinity;
                for (int i = 0; i < n; i++)
                {
                    var c = seatHits[i].collider;
                    if (c == null || c.transform.IsChildOf(transform) || c is CharacterController) continue;
                    if (seatHits[i].point.y > top) top = seatHits[i].point.y;
                }
                float h = top - pos.y;
                bool seat = h > 0.28f && h < 0.72f;
                if (seat && float.IsNaN(front)) { front = back; yFront = h; }
                if (!seat && !float.IsNaN(front)) { rear = back; break; }
                if (seat) rear = back + 0.05f;
            }
            if (float.IsNaN(front)) { seatLocalY = 0.5f; seatLocalZ = 0f; return; }
            float depth = rear - front;
            float into = front + Mathf.Min(0.18f, depth * 0.5f);
            seatLocalY = yFront / sc + 0.08f;
            seatLocalZ = -into / sc;
        }

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            // nobody sees the arms and legs of people far away: skip their animation
            float far = Gameplay.Performance.AnimDistance;
            if (!Gameplay.GameManager.Unattended && (transform.position - Gameplay.Performance.Eye).sqrMagnitude > far * far)
            {
                lastPos = transform.position;
                return;
            }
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

            // a relaxed elbow by default; sitting rests the forearms on the lap, riding reaches for the bars
            float elbowBend = Riding ? -25f : Sitting ? -40f : Swimming ? -5f : -8f - Mathf.Clamp01(Speed / 3f) * 12f;
            if (ElbowL) ElbowL.localRotation = ElbowR.localRotation = Quaternion.Euler(elbowBend, 0, 0);
            if (Riding)
            {
                // on a bike: hips on the saddle, leaning to the handlebar, pedalling with the speed
                float ped = Mathf.Sin(phase * 0.7f);
                Body.localPosition = new Vector3(0, 1.0f, -0.12f);
                Body.localRotation = Quaternion.Euler(16f, 0, 0);
                LegL.localRotation = Quaternion.Euler(-48f + ped * 32f, 0, 0);
                LegR.localRotation = Quaternion.Euler(-48f - ped * 32f, 0, 0);
                SetKnees(70f - ped * 25f, 70f + ped * 25f);
                ArmL.localRotation = ArmR.localRotation = Quaternion.Euler(-62f, 0, 0);
            }
            else if (Sitting)
            {
                Body.localRotation = Quaternion.identity;
                FindSeat();
                Body.localPosition = new Vector3(0, seatLocalY, seatLocalZ);
                LegL.localRotation = LegR.localRotation = Quaternion.Euler(-85f, 0, 0);
                SetKnees(85f, 85f);
                if (Reading)
                {
                    // both arms forward and a little inward: the hands hold the paper's sides at chest height
                    ArmL.localRotation = Quaternion.Euler(-72f, 0, 9f);
                    ArmR.localRotation = Quaternion.Euler(-72f, 0, -9f);
                }
                else ArmL.localRotation = ArmR.localRotation = Quaternion.Euler(-25f, 0, 0);
            }
            else if (Swimming)
            {
                Body.localPosition = new Vector3(0, 0.92f, 0);
                Body.localRotation = Quaternion.Euler(70f, 0, 0);
                LegL.localRotation = Quaternion.Euler(s * 20f, 0, 0);
                LegR.localRotation = Quaternion.Euler(-s * 20f, 0, 0);
                SetKnees(10f + s * 10f, 10f - s * 10f);
                ArmL.localRotation = Quaternion.Euler(-150f + s * 40f, 0, 0);
                ArmR.localRotation = Quaternion.Euler(-150f - s * 40f, 0, 0);
            }
            else if (DanceStyle != null && Speed < 0.4f) Dance(DanceStyle);
            else
            {
                Body.localRotation = Quaternion.identity;
                float bob = Mathf.Abs(Mathf.Cos(phase)) * 0.03f * Mathf.Clamp01(Speed / 2f);
                float breathe = Mathf.Sin(Time.time * 1.6f + GetInstanceID()) * 0.004f;
                Body.localPosition = new Vector3(0, 0.92f + bob + breathe, 0);
                LegL.localRotation = Quaternion.Euler(s * swing, 0, 0);
                LegR.localRotation = Quaternion.Euler(-s * swing, 0, 0);
                // the knee bends while the leg swings forward, nearly straight when it carries the weight
                float c = Mathf.Cos(phase);
                SetKnees(Mathf.Max(0f, -c) * swing * 1.3f + 3f, Mathf.Max(0f, c) * swing * 1.3f + 3f);
                float armOut = Look.Belly > 0 ? 8f : 4f;
                ArmL.localRotation = Quaternion.Euler(-s * swing * 0.8f, 0, -armOut);
                ArmR.localRotation = Quaternion.Euler(s * swing * 0.8f, 0, armOut);
            }

            float headTilt = DrinkPose();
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
            if (headTilt != 0f) headRot = Quaternion.Euler(headTilt, 0, 0);
            Head.localRotation = Quaternion.Slerp(Head.localRotation, headRot, 6f * dt);
        }

        // ------------------------------------------------------------------ drinking and eating
        public enum Prop { Bottle, Cup, TeaGlass, WineGlass, Food }
        GameObject prop;
        Prop propKind;
        float sipStart = -99f, sipDur = 2.6f, sipEvery, nextSip;
        bool keepProp;
        public bool HoldingSomething => prop != null;

        /// <summary>
        /// Drink (or eat) once: the bottle, cup or snack appears in the right hand, goes up to the mouth (the head tips
        /// back for a bottle or a glass), comes down again and is gone.
        /// </summary>
        public void Drink(Prop kind, Color colour, float seconds = 2.6f)
        {
            SetProp(kind, colour);
            keepProp = false; sipEvery = 0f;
            sipDur = seconds; sipStart = Time.time;
        }

        /// <summary>Keep a drink in hand (at the café table, at a party) and take a sip every few seconds.</summary>
        public void Hold(Prop kind, Color colour, float everySeconds = 9f)
        {
            SetProp(kind, colour);
            keepProp = true; sipEvery = everySeconds; sipDur = 2.2f;
            nextSip = Time.time + Random.Range(1f, everySeconds);
        }

        public void PutDown() { if (prop) Destroy(prop); prop = null; keepProp = false; }

        void SetProp(Prop kind, Color colour)
        {
            if (prop) Destroy(prop);
            propKind = kind;
            var mb = new World.MeshBuilder();
            var c = World.Mats.Colored(colour, 0.8f);
            var white = World.Mats.Colored(new Color(0.95f, 0.94f, 0.9f), 0.4f);
            // modelled along +z (the neck or the open top points away from the palm): upright when the forearm is level
            switch (kind)
            {
                case Prop.Bottle:
                    mb.Box(c, new Vector3(-0.033f, -0.033f, -0.07f), new Vector3(0.033f, 0.033f, 0.11f));
                    mb.Box(c, new Vector3(-0.022f, -0.022f, 0.11f), new Vector3(0.022f, 0.022f, 0.15f));
                    mb.Box(c, new Vector3(-0.014f, -0.014f, 0.15f), new Vector3(0.014f, 0.014f, 0.2f));
                    mb.Box(World.Mats.Colored(new Color(0.9f, 0.85f, 0.7f), 0.3f), new Vector3(-0.034f, -0.034f, -0.02f), new Vector3(0.034f, 0.034f, 0.05f));   // label
                    break;
                case Prop.Cup:        // a to-go cup with a lid
                    mb.Box(white, new Vector3(-0.04f, -0.04f, -0.05f), new Vector3(0.04f, 0.04f, 0.08f));
                    mb.Box(c, new Vector3(-0.041f, -0.041f, -0.01f), new Vector3(0.041f, 0.041f, 0.03f));               // sleeve
                    mb.Box(World.Mats.Colored(new Color(0.15f, 0.15f, 0.15f), 0.3f), new Vector3(-0.044f, -0.044f, 0.08f), new Vector3(0.044f, 0.044f, 0.095f));
                    break;
                case Prop.TeaGlass:   // a tulip glass of çay
                    mb.Box(c, new Vector3(-0.025f, -0.025f, -0.03f), new Vector3(0.025f, 0.025f, 0.05f));
                    mb.Box(World.Mats.Glass, new Vector3(-0.03f, -0.03f, 0.05f), new Vector3(0.03f, 0.03f, 0.07f));
                    break;
                case Prop.WineGlass:
                    mb.Box(World.Mats.Glass, new Vector3(-0.006f, -0.006f, -0.06f), new Vector3(0.006f, 0.006f, 0.03f));
                    mb.Box(c, new Vector3(-0.035f, -0.035f, 0.03f), new Vector3(0.035f, 0.035f, 0.08f));
                    mb.Box(World.Mats.Glass, new Vector3(-0.036f, -0.036f, 0.08f), new Vector3(0.036f, 0.036f, 0.11f));
                    break;
                default:              // a pretzel, a bag of chips, a piece of cake: held flat
                    mb.Box(c, new Vector3(-0.06f, -0.02f, -0.02f), new Vector3(0.06f, 0.02f, 0.09f));
                    break;
            }
            prop = mb.Build("In hand", ElbowR != null ? ElbowR : ArmR, false);
            prop.isStatic = false;
            prop.transform.localPosition = ElbowR != null ? new Vector3(0.005f, -0.36f, 0.035f) : new Vector3(0.03f, -0.65f, 0.035f);
            foreach (var mr in prop.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Applies the hold or sip pose to the right arm after the body pose; returns a head tilt (0 = none).</summary>
        float DrinkPose()
        {
            if (prop == null || ArmR == null || ElbowR == null) return 0f;
            float now = Time.time;
            if (keepProp && sipEvery > 0f && now >= nextSip && now - sipStart > sipDur) { sipStart = now; nextSip = now + sipEvery * Random.Range(0.7f, 1.3f); }
            float u = (now - sipStart) / sipDur;
            if (!keepProp && u >= 1f) { PutDown(); return 0f; }
            // 0 at rest (holding it in front of the chest), 1 at the mouth: up in the first quarter, down in the last fifth
            float up = u < 0f || u >= 1f ? 0f : u < 0.25f ? Mathf.SmoothStep(0, 1, u / 0.25f) : u < 0.8f ? 1f : Mathf.SmoothStep(1, 0, (u - 0.8f) / 0.2f);
            if (!keepProp && u < 0.25f) up = Mathf.SmoothStep(0, 1, u / 0.25f);
            var restArm = Sitting ? Quaternion.Euler(-30f, 0, -6f) : Quaternion.Euler(-18f, 0, -4f);
            var restElbow = Quaternion.Euler(-78f, 0, 0);
            var mouthArm = Quaternion.Euler(-32f, 0, -24f);
            var mouthElbow = Quaternion.Euler(-138f, 0, 0);
            ArmR.localRotation = Quaternion.Slerp(restArm, mouthArm, up);
            ElbowR.localRotation = Quaternion.Slerp(restElbow, mouthElbow, up);
            bool tips = propKind == Prop.Bottle || propKind == Prop.WineGlass || propKind == Prop.TeaGlass || propKind == Prop.Cup;
            return tips ? -16f * up : -4f * up;
        }

        /// <summary>
        /// Dancing on the spot to the party's tempo: the weight goes from one foot to the other on the beat (that knee
        /// bends, the hips sway over the other), the body twists, and the arms do what the music asks for.
        /// </summary>
        void Dance(string style)
        {
            float bpm = style switch { "techno" => 132f, "jazz" => 96f, "disco" => 118f, "samba" => 100f, _ => 104f };
            float beat = Time.time * bpm / 60f + (GetInstanceID() % 7) * 0.13f;
            float ph = beat * Mathf.PI * 2f;
            float side = Mathf.Sin(ph * 0.5f);                    // -1..1: one step per beat
            float pulse = Mathf.Abs(Mathf.Sin(ph * 0.5f));         // 0 on the beat change, 1 in between
            float bendL = Mathf.Max(0f, side), bendR = Mathf.Max(0f, -side);
            float sway = 0.05f, depth = 0.05f, twist = 12f, knee = 28f;
            Quaternion armL, armR;
            switch (style)
            {
                case "techno":   // stomping, one fist pumping on every beat, the other arm bent
                {
                    float pump = Mathf.Pow(Mathf.Abs(Mathf.Sin(ph)), 3f);
                    armR = Quaternion.Euler(-120f - pump * 50f, 0, 10f);
                    armL = Quaternion.Euler(-70f + pulse * 15f, 0, -20f);
                    depth = 0.08f; twist = 8f; knee = 34f; break;
                }
                case "disco":    // point up to the ceiling, then down across the body, swapping sides every bar
                {
                    bool up = Mathf.FloorToInt(beat) % 2 == 0, swap = Mathf.FloorToInt(beat / 4f) % 2 == 0;
                    var hi = Quaternion.Euler(-165f, 0, swap ? -15f : 15f);
                    var lo = Quaternion.Euler(-35f, 0, swap ? 35f : -35f);
                    armR = swap ? (up ? hi : lo) : Quaternion.Euler(-30f, 0, 20f);
                    armL = swap ? Quaternion.Euler(-30f, 0, -20f) : (up ? hi : lo);
                    twist = 20f; break;
                }
                case "jazz":     // easy sway, finger snaps at hip height
                    armL = Quaternion.Euler(-55f + pulse * 10f, 0, -18f - side * 12f);
                    armR = Quaternion.Euler(-55f + (1f - pulse) * 10f, 0, 18f - side * 12f);
                    sway = 0.035f; depth = 0.025f; twist = 8f; knee = 18f; break;
                case "samba":    // quick hip shimmy, arms out and rolling
                    armL = Quaternion.Euler(-80f + Mathf.Sin(ph) * 25f, 0, -45f);
                    armR = Quaternion.Euler(-80f - Mathf.Sin(ph) * 25f, 0, 45f);
                    sway = 0.07f; twist = 18f; break;
                default:         // the twenties gala: a Charleston, arms swinging forward and back against the legs
                    armL = Quaternion.Euler(side * 55f - 20f, 0, -15f);
                    armR = Quaternion.Euler(-side * 55f - 20f, 0, 15f);
                    depth = 0.06f; knee = 36f; break;
            }
            float drop = Mathf.Max(bendL, bendR) * depth;
            Body.localPosition = new Vector3(side * sway, 0.92f - drop * 0.6f, 0);
            Body.localRotation = Quaternion.Euler(0, Mathf.Sin(ph * 0.25f) * twist, -side * 4f);
            // the bent leg's thigh comes forward by half the knee angle, so its foot stays under the body
            LegL.localRotation = Quaternion.Euler(-bendL * knee * 0.55f, 0, -side * 3f);
            LegR.localRotation = Quaternion.Euler(-bendR * knee * 0.55f, 0, -side * 3f);
            SetKnees(4f + bendL * knee, 4f + bendR * knee);
            ArmL.localRotation = Quaternion.Slerp(ArmL.localRotation, armL, 14f * Time.deltaTime);
            ArmR.localRotation = Quaternion.Slerp(ArmR.localRotation, armR, 14f * Time.deltaTime);
        }

        /// <summary>
        /// A shoe shaped like a foot: the ankle collar round the end of the calf, a rounded heel, the instep sloping
        /// down to a lower toe box, a sole a little wider than the upper with a heel lift, about 27 cm long for a
        /// 1.75 m adult. Chunky sneakers are wider and sit on a thick light sole.
        /// </summary>
        static void Foot(Transform knee, Material upper, Material sole, bool chunky, Material ankle)
        {
            float w = chunky ? 1.3f : 1f, t = chunky ? 0.025f : 0f;      // width factor, extra sole thickness
            // the ankle: the calf's end disappears into the collar
            Part(knee, PrimitiveType.Cylinder, new Vector3(0, -0.392f + t, -0.012f), new Vector3(0.088f * w, 0.028f, 0.094f), upper, "collar");
            Part(knee, PrimitiveType.Sphere, new Vector3(0, -0.41f + t, -0.028f), new Vector3(0.092f * w, 0.075f, 0.105f), upper, "heel");
            // the upper: one long smooth ellipsoid from heel to toe, tipped a little down at the front, and the instep
            // rising towards the ankle
            Part(knee, PrimitiveType.Sphere, new Vector3(0, -0.424f + t, 0.058f), new Vector3(0.094f * w, 0.07f, 0.27f), upper, "upper", new Vector3(3f, 0, 0));
            Part(knee, PrimitiveType.Sphere, new Vector3(0, -0.402f + t, 0.012f), new Vector3(0.088f * w, 0.07f, 0.14f), upper, "instep", new Vector3(-12f, 0, 0));
            // the sole follows the foot: rounded under the toes and the heel, straight under the arch
            float sy = -0.449f + t * 0.5f, sh = 0.012f + t * 0.5f;
            Part(knee, PrimitiveType.Cylinder, new Vector3(0, sy, 0.118f), new Vector3(0.1f * w, sh, 0.15f), sole, "sole toe");
            Part(knee, PrimitiveType.Cylinder, new Vector3(0, sy, -0.035f), new Vector3(0.094f * w, sh, 0.1f), sole, "sole heel");
            Part(knee, PrimitiveType.Cube, new Vector3(0, sy, 0.04f), new Vector3(0.096f * w, sh * 2f, 0.15f), sole, "sole arch");
            if (chunky) Part(knee, PrimitiveType.Cube, new Vector3(0, -0.405f + t, 0.04f), new Vector3(0.03f, 0.012f, 0.1f), sole, "laces", new Vector3(18f, 0, 0));
        }

        void SetKnees(float l, float r)
        {
            if (KneeL) KneeL.localRotation = Quaternion.Euler(l, 0, 0);
            if (KneeR) KneeR.localRotation = Quaternion.Euler(r, 0, 0);
        }

        // ------------------------------------------------------------------ the two protagonists
        public static Look Marcus => new Look
        {
            Height = 1.80f, Build = 1.05f,
            Skin = new Color(0.6f, 0.42f, 0.3f),
            Hair = Hair.BigCurls, HairColor = new Color(0.08f, 0.06f, 0.045f),     // big and curly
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
            Woman = true, EyeColor = new Color(0.32f, 0.22f, 0.1f),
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
