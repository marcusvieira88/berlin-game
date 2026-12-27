using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// People running off the peninsula along Alt-Stralau towards Markgrafendamm and the S-Bahn. They don't
    /// stop for anyone; when you get close they shout something and keep running. At the west end they are
    /// gone, and after a while somebody else comes running from further east.
    /// </summary>
    public class Passerby : MonoBehaviour
    {
        public List<Vector3> Route;
        public float Speed = 5.5f;
        public string Voice, DisplayName;
        public string[] Shouts;
        public System.Func<float, float, float> Ground;
        int next;
        float wait;
        bool shouted;
        int shoutIndex;
        readonly System.Random rng = new System.Random();

        public static readonly string[] RunnerLinesM =
        {
            "No time, no time! Ostkreuz, the trains are still running!",
            "Lauf! Run! Don't stand there!",
            "Get off the peninsula! Weg hier!",
        };
        public static readonly string[] RunnerLinesF =
        {
            "Sorry, I can't stop! My kids are at the Kita in Friedrichshain!",
            "Schnell, schnell! The bridge is gone, go over the Ringbahn!",
            "Move! The water is coming up the street!",
        };

        public void Begin(int startIndex, float delay)
        {
            next = Mathf.Clamp(startIndex, 0, Route.Count - 1);
            transform.position = Route[next];
            wait = delay;
            gameObject.SetActive(true);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || Route == null || Route.Count < 2) return;
            if (gm.Phase != Phase.Playing && gm.Phase != Phase.Intro) return;
            float dt = Time.deltaTime;
            if (wait > 0)
            {
                wait -= dt;
                transform.position = Route[0] + Vector3.down * 50f;        // waiting off stage
                if (wait <= 0) { next = 1; transform.position = Route[0]; shouted = false; }
                return;
            }
            Vector3 target = Route[next];
            Vector3 p = transform.position;
            Vector3 to = target - p; to.y = 0;
            float step = Speed * dt;
            if (to.magnitude <= step)
            {
                p = new Vector3(target.x, p.y, target.z);
                next++;
                if (next >= Route.Count) { wait = 15f + (float)rng.NextDouble() * 25f; return; }
            }
            else p += to.normalized * step;
            if (Ground != null) p.y = Ground(p.x, p.z);
            transform.position = p;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 10f * dt);

            var player = gm.Player;
            if (!shouted && player != null && (player.transform.position - p).sqrMagnitude < 36f && !gm.Modal)
            {
                shouted = true;
                string line = Shouts[shoutIndex++ % Shouts.Length];
                Audio.Voice.Say(Voice, line, transform);
                gm.Toast($"{DisplayName}: \"{line}\"");
            }
        }

        /// <summary>Alt-Stralau as one line from its east end to the west end at Markgrafendamm, on the pavement.</summary>
        public static List<Vector3> StreetRoute(WorldData d, string street, float side, System.Func<float, float, float> ground)
        {
            var lines = new List<List<Vector2>>();
            float width = 7f;
            foreach (var r in d.roads)
            {
                if (r.name != street || r.area != 0) continue;
                var l = new List<Vector2>();
                for (int i = 0; i + 1 < r.p.Length; i += 2) l.Add(new Vector2(r.p[i], r.p[i + 1]));
                if (l.Count > 1) { lines.Add(l); width = r.w; }
            }
            if (lines.Count == 0) return new List<Vector3>();
            // start at the easternmost end and keep attaching the piece that continues the line
            List<Vector2> start = null; bool flip = false; float bestX = float.MinValue;
            foreach (var l in lines)
            {
                if (l[0].x > bestX) { bestX = l[0].x; start = l; flip = false; }
                if (l[l.Count - 1].x > bestX) { bestX = l[l.Count - 1].x; start = l; flip = true; }
            }
            var used = new HashSet<List<Vector2>> { start };
            var chain = new List<Vector2>(start);
            if (flip) chain.Reverse();
            for (bool grown = true; grown;)
            {
                grown = false;
                foreach (var l in lines)
                {
                    if (used.Contains(l)) continue;
                    Vector2 end = chain[chain.Count - 1];
                    if ((l[0] - end).sqrMagnitude < 1f) { chain.AddRange(l.GetRange(1, l.Count - 1)); used.Add(l); grown = true; }
                    else if ((l[l.Count - 1] - end).sqrMagnitude < 1f) { var rev = new List<Vector2>(l); rev.Reverse(); chain.AddRange(rev.GetRange(1, rev.Count - 1)); used.Add(l); grown = true; }
                }
            }
            var route = new List<Vector3>();
            for (int i = 0; i < chain.Count; i++)
            {
                Vector2 a = chain[Mathf.Max(0, i - 1)], b = chain[Mathf.Min(chain.Count - 1, i + 1)];
                Vector2 dir = (b - a).normalized, n = new Vector2(-dir.y, dir.x);
                Vector2 p = chain[i] + n * (width / 2 + 1.6f) * side;
                route.Add(new Vector3(p.x, ground(p.x, p.y), p.y));
            }
            return route;
        }
    }

    /// <summary>A flag on a pole, carried in the right hand.</summary>
    public static class Flags
    {
        public static void Palestine(Transform hand)
        {
            var mb = new MeshBuilder();
            var pole = Mats.Colored(new Color(0.55f, 0.42f, 0.28f), 0.3f);
            mb.Box(pole, new Vector3(-0.015f, -0.1f, -0.015f), new Vector3(0.015f, 1.75f, 0.015f));
            float x0 = 0.02f, x1 = 0.92f, top = 1.72f, h = 0.6f;
            Color[] stripes = { new Color(0.05f, 0.05f, 0.05f), new Color(0.96f, 0.96f, 0.95f), new Color(0.0f, 0.48f, 0.24f) };
            for (int i = 0; i < 3; i++)
            {
                var m = Mats.Colored(stripes[i], 0.1f);
                float y1 = top - i * h / 3, y0 = y1 - h / 3;
                Quad2(mb, m, new Vector3(x0, y0, 0), new Vector3(x0, y1, 0), new Vector3(x1, y1, 0), new Vector3(x1, y0, 0));
            }
            var red = Mats.Colored(new Color(0.82f, 0.07f, 0.1f), 0.1f);
            Vector3 t0 = new Vector3(x0, top, 0.002f), t1 = new Vector3(x0, top - h, 0.002f), t2 = new Vector3(x0 + 0.32f, top - h / 2, 0.002f);
            mb.Triangle(red, t0, t2, t1, Vector2.zero, Vector2.zero, Vector2.zero);
            Vector3 b0 = t0 - new Vector3(0, 0, 0.004f), b1 = t1 - new Vector3(0, 0, 0.004f), b2 = t2 - new Vector3(0, 0, 0.004f);
            mb.Triangle(red, b0, b1, b2, Vector2.zero, Vector2.zero, Vector2.zero);
            var go = mb.Build("Flag", hand, false);
            go.transform.localPosition = new Vector3(0, -0.62f, 0.06f);
            go.transform.localRotation = Quaternion.Euler(0, 90f, 0);
        }

        static void Quad2(MeshBuilder mb, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            mb.Quad(m, a, b, c, d);
            Vector3 o = new Vector3(0, 0, -0.002f);
            mb.Quad(m, d + o, c + o, b + o, a + o);
        }
    }
}
