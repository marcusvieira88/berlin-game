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
            "Schnell, schnell! Markgrafendamm is breaking, go over the Ringbahn!",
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
            // the police cordon past the EDEKA: the runners squeeze through the checkpoint there and are gone
            route.RemoveAll(q => World.Cordon.Past(q) > -4f);
            return route;
        }
    }
}
