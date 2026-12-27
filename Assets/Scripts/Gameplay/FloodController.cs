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
            // absolute heights: garage floor -1.65, cellar floor -0.30, ground floor 2.20
            new Vector2(0, -2.2f), new Vector2(3, -1.6f), new Vector2(8, -1.3f), new Vector2(13, -0.95f),
            new Vector2(17, -0.55f), new Vector2(21, -0.05f), new Vector2(24, 0.6f), new Vector2(26, 1.05f),
            new Vector2(28, 1.6f), new Vector2(29.5f, 2.15f), new Vector2(31, 3.2f)
        };

        Transform outer, inner;
        Material outerMat, innerMat;

        // the breach at Markgrafendamm: the strip of land holds for the first quarter of an hour, then the Spree
        // tears through it into the Rummelsburger See and the water stands well above the old street level
        public const float BreachStart = 13.4f, BreachFull = 15.4f;   // minutes
        public float Breach { get; private set; } = -9f;               // water surface in the breach channel
        public bool BreachOpen => Breach > Site.GroundY + 0.2f;
        Transform breach;
        Material breachMat;
        Neck neck;
        AudioSource breachRoar;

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

        public void Build(WorldData data = null)
        {
            // hole/interior rectangle in the building frame
            Rect h = Site.UndergroundBounds;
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

            // the breach channel: a strip of rushing water along the neck, hidden below ground until it opens
            neck = data != null ? data.neck : null;
            if (neck != null)
            {
                var mbb = new MeshBuilder();
                breachMat = new Material(Mats.Water) { name = "Breach water" };
                breachMat.color = new Color(0.36f, 0.33f, 0.25f, breachMat.color.a);   // muddy, full of earth
                Vector3 a = new Vector3(neck.ax, 0, neck.az), b = new Vector3(neck.bx, 0, neck.bz);
                Vector3 dir = (b - a).normalized, side = new Vector3(dir.z, 0, -dir.x) * (neck.w + 2f);
                a -= dir * 30f; b += dir * 30f;
                AddUpQuad(mbb, breachMat, a - side, a + side, b + side, b - side, 1f / 40f);
                var bgo = mbb.Build("Water (breach)", transform, false);
                bgo.isStatic = false;
                breach = bgo.transform;
                var roarHost = new GameObject("Breach roar");
                roarHost.transform.SetParent(transform, false);
                roarHost.transform.position = (a + b) * 0.5f + Vector3.up * 2f;
                breachRoar = Audio.Sfx.Loop(roarHost, Audio.Sfx.WaveRoar, 0f, true);
                breachRoar.maxDistance = 420f;
            }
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
            float t = Time.time;
            if (outer) outer.position = new Vector3(0, Outer + bob, 0);
            if (inner) inner.position = new Vector3(0, Underground + bob * 0.5f, 0);
            float bk = Mathf.Clamp01((minute - BreachStart) / (BreachFull - BreachStart));
            Breach = bk <= 0f ? -9f : Mathf.Lerp(Site.GroundY - 0.6f, Site.GroundY + 1.25f, Mathf.SmoothStep(0, 1, bk));
            if (breach)
            {
                breach.gameObject.SetActive(bk > 0f);
                breach.position = new Vector3(0, Mathf.Max(Breach, Outer) + bob * 2f, 0);
                if (breachMat) breachMat.mainTextureOffset = new Vector2(t * 0.09f, -t * 0.12f);   // fast, towards the See
                if (breachRoar) breachRoar.volume = bk > 0f ? 0.9f : 0f;
            }
            if (outerMat) outerMat.mainTextureOffset = new Vector2(t * 0.004f, t * 0.0025f);
            if (innerMat) innerMat.mainTextureOffset = new Vector2(t * 0.01f, -t * 0.006f);
        }

        /// <summary>Water surface height at a world position (includes the wave once it has passed).</summary>
        public float LevelAt(Vector3 p)
        {
            // the old Spreetunnel deep under Tunnelstraße stays dry until the streets go under, then fills in a minute
            if (World.Spreetunnel.Inside(p))
                return Outer > Site.GroundY + 0.2f ? Mathf.Lerp(World.Spreetunnel.Floor - 2f, Outer, Mathf.Clamp01((Outer - Site.GroundY - 0.2f) / 0.6f)) : World.Spreetunnel.Floor - 2f;
            // the secret-party cellars stay dry until the streets go under (or the wave comes)
            if (Outer <= Site.GroundY && World.SecretParties.InBasement(p) && !(GameManager.I && GameManager.I.Wave != null && GameManager.I.Wave.Active)) return -9f;
            float level = Site.InUnderground(p) ? Underground : Outer;
            var wave = GameManager.I ? GameManager.I.Wave : null;
            if (wave != null && wave.Active && p.x < wave.FrontX) level = Mathf.Max(level, wave.Height);
            if (Breach > level && InBreach(p)) level = Breach;
            return level;
        }

        /// <summary>Distance from the centre line of the breach channel, and where along it (0 = Spree bank, 1 = See).</summary>
        public float BreachDistance(Vector3 p, out Vector2 along)
        {
            along = Vector2.zero;
            if (neck == null) return 9999f;
            Vector2 q = new Vector2(p.x, p.z), a = new Vector2(neck.ax, neck.az), b = new Vector2(neck.bx, neck.bz), ab = b - a;
            float tt = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
            along = ab.normalized;
            return Vector2.Distance(q, a + ab * tt);
        }

        public bool InBreach(Vector3 p) => neck != null && BreachDistance(p, out _) < neck.w;
        public Neck NeckData => neck;

        /// <summary>True when standing in the open river (not on the peninsula interior) — used for current.</summary>
        public bool InRiver(Vector3 p, float groundY) => !Site.InUnderground(p) && groundY < Site.GroundY - 1.5f;
    }
}
