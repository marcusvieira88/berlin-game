using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Things you see from the water: the Fernsehturm on Alexanderplatz on the horizon (drawn without fog, tinted with
    /// the haze, so it shows through the storm like the real one does), the Molecule Man in the Spree below the
    /// Elsenbrücke, and the floating barrier the police have strung across the river just below the bridge: no boat
    /// gets downstream past it into the city.
    /// </summary>
    public static class Landmarks
    {
        // real positions relative to Alt-Stralau 13 (metres, x east, z north)
        static readonly Vector2 TvTower = new Vector2(-4069f, 2958f);
        static readonly Vector2 MoleculeMan = new Vector2(-544f, 278f);
        // the Elsenbrücke deck runs from (-477, 119) to (-377, 254); the barrier floats 30 m below it, on the city side
        static readonly Vector2 BridgeA = new Vector2(-477f, 119f), BridgeB = new Vector2(-377f, 254f);
        const float BarrierOffset = -30f;   // negative: downstream (north-west) of the three decks, clear of the Ringbahn bridge upstream

        public static int BarrierSegments { get; private set; }
        public static Vector3 BarrierMid { get; private set; }
        public static Vector3 BarrierDir { get; private set; }
        public static Vector3 BarrierNormal { get; private set; }
        public static Vector3 MoleculeManPos { get; private set; }

        public static void Build(WorldBuilder world, Transform root)
        {
            var parent = new GameObject("Landmarks").transform;
            parent.SetParent(root, false);
            BuildTvTower(world, parent);
            BuildMoleculeMan(world, parent);
            BuildBarrier(world, parent);
        }

        // ------------------------------------------------------------------ Fernsehturm
        static void BuildTvTower(WorldBuilder world, Transform parent)
        {
            float land = world.Data.terrain.landY - 0.3f;
            var go = new GameObject("Fernsehturm (Alexanderplatz)");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(TvTower.x, land, TvTower.y);
            // 5 km away the real tower is a few pixels wide: draw it half as big again so its sphere still reads on the horizon
            go.transform.localScale = Vector3.one * 1.5f;
            var shader = Resources.Load<Shader>("Shaders/TvUnlit");
            Material M(Color c) { var m = new Material(shader != null ? shader : Shader.Find("Unlit/Color")) { color = c }; return m; }
            var shaftM = M(new Color(0.62f, 0.63f, 0.66f));
            var ballM = M(new Color(0.7f, 0.72f, 0.76f));
            var bandM = M(new Color(0.42f, 0.44f, 0.48f));
            var antM = M(new Color(0.78f, 0.78f, 0.8f));
            var redM = M(new Color(0.85f, 0.2f, 0.18f));
            var mb = new MeshBuilder();
            // the shaft: 250 m, tapering from 32 m at the foot to 9 m under the sphere, the foot's pleated pavilion
            Tapered(mb, shaftM, Vector3.zero, 16f, 6f, 196f, 24);
            Tapered(mb, bandM, Vector3.zero, 26f, 24f, 12f, 24);
            // the sphere (32 m) with its window band, the shaft above it, the antenna with red and white bands
            Sphere(mb, ballM, new Vector3(0, 207f, 0), 16f, 18, 12);
            Tapered(mb, bandM, new Vector3(0, 204f, 0), 16.25f, 16.25f, 5f, 24);
            Tapered(mb, shaftM, new Vector3(0, 220f, 0), 4.5f, 3.6f, 30f, 12);
            Tapered(mb, antM, new Vector3(0, 250f, 0), 2.2f, 0.9f, 80f, 8);
            for (int k = 0; k < 5; k++) Tapered(mb, redM, new Vector3(0, 335f + k * 6f, 0), 0.9f, 0.85f, 3f, 8);
            Tapered(mb, antM, new Vector3(0, 330f, 0), 0.9f, 0.3f, 38f, 6);
            var shape = mb.Build("Tower", go.transform, false);
            shape.isStatic = false;
            foreach (var mr in shape.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lamp = new MeshBuilder();
            lamp.Box(redM, new Vector3(-2f, 366f, -2f), new Vector3(2f, 370f, 2f));
            var lampGo = lamp.Build("Aviation light", go.transform, false);
            var haze = go.AddComponent<HazeTint>();
            haze.Mats = new[] { shaftM, ballM, bandM, antM };
            haze.Base = new[] { shaftM.color, ballM.color, bandM.color, antM.color };
            haze.Light = lampGo;
        }

        static void Tapered(MeshBuilder mb, Material m, Vector3 b, float r0, float r1, float h, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2 / sides, a1 = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                mb.Quad(m, b + d0 * r0, b + d0 * r1 + Vector3.up * h, b + d1 * r1 + Vector3.up * h, b + d1 * r0, 0.05f);
            }
        }

        static void Sphere(MeshBuilder mb, Material m, Vector3 c, float r, int seg, int rings)
        {
            for (int j = 0; j < rings; j++)
            {
                float t0 = Mathf.PI * j / rings, t1 = Mathf.PI * (j + 1) / rings;
                for (int i = 0; i < seg; i++)
                {
                    float p0 = Mathf.PI * 2 * i / seg, p1 = Mathf.PI * 2 * (i + 1) / seg;
                    Vector3 P(float t, float p) => c + new Vector3(Mathf.Sin(t) * Mathf.Cos(p), Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(p)) * r;
                    mb.Quad(m, P(t1, p0), P(t0, p0), P(t0, p1), P(t1, p1), 0.05f);
                }
            }
        }

        // ------------------------------------------------------------------ Molecule Man
        /// <summary>
        /// Jonathan Borofsky's Molecule Man (1999): three 30 m aluminium figures standing in the Spree, leaning into each
        /// other, their bodies full of round holes. Here: flat silhouettes of riveted aluminium with dark perforations on
        /// both faces, the three heads and arms meeting in the middle.
        /// </summary>
        static void BuildMoleculeMan(WorldBuilder world, Transform parent)
        {
            float water = 0f;
            float bed = world.GroundAt(MoleculeMan.x, MoleculeMan.y);
            var go = new GameObject("Molecule Man");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(MoleculeMan.x, Mathf.Min(bed, water - 1f), MoleculeMan.y);
            go.transform.rotation = Quaternion.Euler(0, 20f, 0);
            MoleculeManPos = go.transform.position;
            var alu = Mats.Metallic(new Color(0.78f, 0.8f, 0.82f), 0.55f, 0.75f);
            var hole = Mats.Colored(new Color(0.08f, 0.09f, 0.1f), 0.3f);
            var mb = new MeshBuilder();
            float baseY = water - go.transform.position.y;              // the figures stand on a footing just under the water
            mb.Box(Mats.ConcreteDark, new Vector3(-9f, 0f, -9f), new Vector3(9f, baseY - 0.2f, 9f));
            for (int f = 0; f < 3; f++)
            {
                var saved = mb.Transform;
                // each figure stands 6.5 m from the centre, facing in, leaning 11 degrees (the heads almost touch) towards the others
                mb.Transform = saved * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0, f * 120f, 0), Vector3.one)
                                     * Matrix4x4.TRS(new Vector3(0, baseY - 0.2f, -6.5f), Quaternion.Euler(11f, 0, 0), Vector3.one);
                Figure(mb, alu, hole, f);
                mb.Transform = saved;
            }
            var built = mb.Build("Figures", go.transform, true);
            built.isStatic = true;
        }

        /// <summary>One figure, 30 m tall, 0.6 m thick: legs apart, a broad torso, the head, both arms reaching forward and up.</summary>
        static void Figure(MeshBuilder mb, Material alu, Material hole, int seed)
        {
            const float T = 0.3f;
            void Slab(float x0, float x1, float y0, float y1, float zf = 0f)
            {
                mb.Box(alu, new Vector3(x0, y0, zf - T), new Vector3(x1, y1, zf + T));
                // perforations on both faces: a loose grid of dark round-ish holes
                var rng = new System.Random(seed * 131 + (int)(x0 * 10) + (int)(y0 * 7));
                for (float y = y0 + 1.3f; y < y1 - 1.1f; y += 2.5f)
                    for (float x = x0 + 1.2f; x < x1 - 1.1f; x += 2.4f)
                    {
                        if (rng.NextDouble() < 0.25) continue;
                        float r = 0.6f + (float)rng.NextDouble() * 0.45f, ox = (float)rng.NextDouble() * 0.4f - 0.2f, oy = (float)rng.NextDouble() * 0.4f - 0.2f;
                        foreach (float s in new[] { -1f, 1f })
                        {
                            float z = zf + s * (T + 0.01f);
                            var c = new Vector3(x + ox, y + oy, z);
                            for (int k = 0; k < 6; k++)
                            {
                                float a0 = k * Mathf.PI / 3f, a1 = (k + 1) * Mathf.PI / 3f;
                                var p0 = c + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0) * r;
                                var p1 = c + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0) * r;
                                if (s < 0) mb.Triangle(hole, c, p0, p1, Vector2.zero, Vector2.right, Vector2.up);
                                else mb.Triangle(hole, c, p1, p0, Vector2.zero, Vector2.right, Vector2.up);
                            }
                        }
                    }
            }
            Slab(-4.2f, -0.5f, 0f, 12.5f);      // broad legs, a narrow gap between them
            Slab(0.5f, 4.2f, 0f, 12.5f);
            Slab(-4.6f, 4.6f, 12f, 23.5f);      // torso
            Slab(-1.8f, 1.8f, 23.5f, 24.3f);    // neck
            Slab(-3.1f, 3.1f, 24.3f, 30.5f);    // a big square head
            // arms: hanging from the shoulders, bent forward towards the middle where the three figures meet
            var saved = mb.Transform;
            foreach (float sx in new[] { -1f, 1f })
            {
                mb.Transform = saved * Matrix4x4.TRS(new Vector3(sx * 5.6f, 22.8f, 0), Quaternion.Euler(150f, sx * -18f, 0), Vector3.one);
                Slab(-1.3f, 1.3f, -0.8f, 10.5f);
                mb.Transform = saved;
            }
        }

        // ------------------------------------------------------------------ the river barrier below the Elsenbrücke
        /// <summary>
        /// A chain of orange floats with a steel boom between them and two police signs, bank to bank across the Spree,
        /// with a solid wall under it: boats bump off it, swimmers can't get through. Only over water: the banks stay free.
        /// </summary>
        static void BuildBarrier(WorldBuilder world, Transform parent)
        {
            var go = new GameObject("River barrier (Elsenbrücke)");
            go.transform.SetParent(parent, false);
            Vector2 d = (BridgeB - BridgeA).normalized;
            Vector2 n = new Vector2(d.y, -d.x);                                 // towards the south-east: Stralau's side
            Vector2 a = BridgeA - d * 120f + n * BarrierOffset, b = BridgeB + d * 120f + n * BarrierOffset;
            float land = world.Data.terrain.landY;
            BarrierDir = new Vector3(d.x, 0, d.y); BarrierNormal = new Vector3(n.x, 0, n.y);
            var orange = Mats.Colored(new Color(1f, 0.42f, 0.05f), 0.45f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.4f);
            var mb = new MeshBuilder();
            float len = (b - a).magnitude;
            const float step = 3f;
            Vector2? runStart = null; Vector2 last = a;
            int segs = 0; Vector3 midSum = Vector3.zero;
            for (float s = 0; s <= len; s += step)
            {
                var p = a + d * s;
                bool wet = world.GroundAt(p.x, p.y) < land - 0.5f;   // anywhere a boat could float
                if (wet)
                {
                    if (runStart == null) runStart = p;
                    // a float every 3 m, a white band round it
                    mb.Box(orange, new Vector3(p.x - 0.55f, -0.35f, p.y - 0.55f), new Vector3(p.x + 0.55f, 0.55f, p.y + 0.55f));
                    mb.Box(white, new Vector3(p.x - 0.56f, 0.15f, p.y - 0.56f), new Vector3(p.x + 0.56f, 0.3f, p.y + 0.56f));
                    midSum += new Vector3(p.x, 0, p.y); segs++;
                    last = p;
                }
                if ((!wet || s + step > len) && runStart != null)
                {
                    var q0 = runStart.Value; var q1 = last;
                    // the boom between the floats, and the wall below and above the water (up to 6 m: no climbing over)
                    mb.Wall(Mats.Metal, q0, q1, 0.25f, 0.45f, 0.25f);
                    var wall = new GameObject("Barrier wall");
                    wall.transform.SetParent(go.transform, false);
                    var mid = (q0 + q1) * 0.5f; var dir = q1 - q0;
                    wall.transform.position = new Vector3(mid.x, 0f, mid.y);
                    wall.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y).normalized);
                    var bc = wall.AddComponent<BoxCollider>();
                    bc.size = new Vector3(1.2f, 30f, dir.magnitude + 1.2f);
                    bc.center = Vector3.zero;
                    runStart = null;
                }
            }
            var built = mb.Build("Floats", go.transform, false);
            built.isStatic = false;
            built.AddComponent<RideFlood>();
            BarrierSegments = segs;
            BarrierMid = segs > 0 ? midSum / segs : Vector3.zero;
            if (segs > 0)
            {
                // two police signs on floats, facing upstream (towards Stralau, through the bridge)
                foreach (float t in new[] { 0.3f, 0.7f })
                {
                    var p = Vector3.Lerp(new Vector3(a.x, 0, a.y), new Vector3(b.x, 0, b.y), t);
                    var sp = new Vector2(p.x, p.z);
                    // snap to the nearest float on the water
                    if (world.GroundAt(sp.x, sp.y) >= land - 0.5f) continue;
                    var sign = new GameObject("Barrier sign");
                    sign.transform.SetParent(go.transform, false);
                    sign.transform.position = new Vector3(sp.x, 0, sp.y);
                    sign.AddComponent<RideFlood>();
                    sign.transform.rotation = Quaternion.LookRotation(new Vector3(-n.x, 0, -n.y));
                    var sm = new MeshBuilder();
                    sm.Box(Mats.Metal, new Vector3(-0.06f, 0.5f, -0.06f), new Vector3(0.06f, 3.2f, 0.06f));
                    sm.Box(white, new Vector3(-1.6f, 2.0f, -0.08f), new Vector3(1.6f, 3.3f, -0.03f));
                    sm.Box(Mats.Colored(new Color(0.1f, 0.25f, 0.6f), 0.4f), new Vector3(-1.6f, 3.1f, -0.085f), new Vector3(1.6f, 3.3f, -0.08f));
                    sm.Build("Sign", sign.transform, false);
                    Gameplay.Boat.AddLabel(sign.transform, "POLIZEI\nSPERRUNG · NO PASSAGE", new Vector3(0, 2.6f, 0.1f), Quaternion.Euler(0, 180f, 0), 0.05f, new Color(0.1f, 0.15f, 0.4f));
                }
            }
        }
    }

    /// <summary>The barrier floats ride the flood: lift the object (built at water level 0) to the river's current level.</summary>
    public class RideFlood : MonoBehaviour
    {
        float baseY; Vector3 probe;
        void Start() { baseY = transform.position.y; var r = GetComponent<Renderer>(); probe = r ? r.bounds.center : transform.position; }
        void Update()
        {
            if (Time.frameCount % 8 != 0) return;
            var gm = Gameplay.GameManager.I;
            if (gm == null || gm.Flood == null) return;
            var p = transform.position; p.y = baseY + Mathf.Max(0f, gm.Flood.LevelAt(probe));
            transform.position = p;
        }
    }

    /// <summary>The far tower is unlit and fog-free: tint it with the current fog colour so it sits in the haze, and blink its light.</summary>
    public class HazeTint : MonoBehaviour
    {
        public Material[] Mats; public Color[] Base; public GameObject Light;
        void Update()
        {
            var fog = RenderSettings.fogColor;
            for (int i = 0; i < Mats.Length; i++) Mats[i].color = Color.Lerp(Base[i] * 0.55f, fog, 0.22f);
            if (Light) Light.SetActive(Mathf.Repeat(Time.time, 1.5f) < 0.6f);
        }
    }
}
