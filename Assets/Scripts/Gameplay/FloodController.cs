using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// Two water bodies: the river outside (rises slowly, floods the streets in the last minutes)
    /// and the water that pours down the garage ramp into levels -2 and -1 much earlier.
    /// </summary>
    public class FloodController : MonoBehaviour
    {
        // (minute, level) – y is metres above the normal Spree level
        static readonly Vector2[] OuterKeys =
        {
            new Vector2(0, 0.0f), new Vector2(10, 0.5f), new Vector2(20, 1.1f), new Vector2(25, 1.6f),
            new Vector2(27, 2.1f), new Vector2(28.5f, 2.6f), new Vector2(30, 3.2f)
        };
        static readonly Vector2[] UndergroundKeys =
        {
            new Vector2(0, -6.6f), new Vector2(3, -3.85f), new Vector2(8, -3.55f), new Vector2(13, -3.1f),
            new Vector2(17, -2.6f), new Vector2(21, -2.0f), new Vector2(24, -1.0f), new Vector2(26, -0.4f),
            new Vector2(28, 0.8f), new Vector2(29.5f, 2.0f), new Vector2(31, 3.2f)
        };

        Transform outer, inner;
        Material outerMat, innerMat;

        public float Outer { get; private set; }
        public float Underground { get; private set; }

        static float Eval(Vector2[] keys, float minute)
        {
            if (minute <= keys[0].x) return keys[0].y;
            for (int i = 1; i < keys.Length; i++)
                if (minute < keys[i].x)
                    return Mathf.Lerp(keys[i - 1].y, keys[i].y, Mathf.SmoothStep(0, 1, (minute - keys[i - 1].x) / (keys[i].x - keys[i - 1].x)));
            return keys[keys.Length - 1].y;
        }

        public void Build()
        {
            // hole/interior rectangle in the building frame
            Rect h = Rect.MinMaxRect(Site.Trench.xMin - 0.3f, Site.Basement.yMin - 0.3f, Site.Basement.xMax + 0.3f, Site.Trench.yMax + 0.3f);
            Vector3[] r =
            {
                Site.ToWorld(h.xMin, 0, h.yMin), Site.ToWorld(h.xMin, 0, h.yMax),
                Site.ToWorld(h.xMax, 0, h.yMax), Site.ToWorld(h.xMax, 0, h.yMin)
            };

            // outer water: big square with the rectangle cut out (4 quads bridging inner→outer corners)
            const float R = 9000f;
            var mb = new MeshBuilder();
            var m = Mats.Water;
            var o = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                // push each inner corner outward along its diagonal to the big square
                Vector3 d = r[i].normalized;
                float s = R / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z));
                o[i] = d * s;
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                // corners r[] go clockwise when seen from above; quad (o_i, o_j, r_j, r_i) faces up
                AddUpQuad(mb, m, o[i], o[j], r[j], r[i], 1f / 120f);
            }
            var outerGo = mb.Build("Water (Spree)", transform, false);
            outerGo.isStatic = false;
            outer = outerGo.transform;
            outerMat = m;

            var mi = new MeshBuilder();
            AddUpQuad(mi, Mats.InteriorWater, r[0], r[1], r[2], r[3], 0.25f);
            var innerGo = mi.Build("Water (underground)", transform, false);
            innerGo.isStatic = false;
            inner = innerGo.transform;
            innerMat = Mats.InteriorWater;

            foreach (var mr in GetComponentsInChildren<MeshRenderer>())
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Update();
        }

        static void AddUpQuad(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uv)
        {
            // make sure the quad faces upward regardless of the corner order
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.y < 0) { var t = b; b = d; d = t; }
            mb.Quad(m, a, b, c, d, new Vector2(a.x, a.z) * uv, new Vector2(b.x, b.z) * uv, new Vector2(c.x, c.z) * uv, new Vector2(d.x, d.z) * uv);
        }

        void Update()
        {
            var gm = GameManager.I;
            float minute = gm != null ? gm.Elapsed / 60f : 0f;
            Outer = Eval(OuterKeys, minute);
            // the underground is sealed: it only fills through the ramp, and once the street floods it equals the river
            float u = Eval(UndergroundKeys, minute);
            Underground = Outer > Site.GroundY - 0.05f ? Mathf.Max(u, Outer) : u;
            float bob = Mathf.Sin(Time.time * 0.9f) * 0.03f;
            if (outer) outer.position = new Vector3(0, Outer + bob, 0);
            if (inner) inner.position = new Vector3(0, Underground + bob * 0.5f, 0);
            float t = Time.time;
            if (outerMat) outerMat.mainTextureOffset = new Vector2(t * 0.004f, t * 0.0025f);
            if (innerMat) innerMat.mainTextureOffset = new Vector2(t * 0.01f, -t * 0.006f);
        }

        /// <summary>Water surface height at a world position (includes the wave once it has passed).</summary>
        public float LevelAt(Vector3 p)
        {
            float level = Site.InUnderground(p) ? Underground : Outer;
            var wave = GameManager.I ? GameManager.I.Wave : null;
            if (wave != null && wave.Active && p.x < wave.FrontX) level = Mathf.Max(level, wave.Height);
            return level;
        }

        /// <summary>True when standing in the open river (not on the peninsula interior) — used for current.</summary>
        public bool InRiver(Vector3 p, float groundY) => !Site.InUnderground(p) && groundY < Site.GroundY - 1.5f;
    }
}
