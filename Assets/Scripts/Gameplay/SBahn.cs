using System.Collections.Generic;
using Stralau.Audio;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// S-Bahn trains on the Ringbahn viaduct over Stralau: every three minutes in each direction (one every
    /// ninety seconds overall), red and ochre like the real Berlin S-Bahn. They don't stop; their loudspeakers
    /// tell everybody to leave the banks of the Spree.
    /// </summary>
    public class SBahn : MonoBehaviour
    {
        const float CarLength = 18.4f, Gap = 0.6f, Speed = 16f, Interval = 90f;
        const int Cars = 6;

        class Line { public List<Vector3> pts = new List<Vector3>(); public List<float> dist = new List<float>(); public float total; }
        class Train { public Line line; public float s; public Transform[] cars; public AudioSource voice, rumble; public bool announced; }

        readonly List<Line> lines = new List<Line>();
        readonly List<Train> trains = new List<Train>();
        float next = 25f;
        int nextLine, announcement;

        public static SBahn I { get; private set; }

        /// <summary>Capture mode: puts a train on the first line with its head just past the given point.</summary>
        public void Preview(Vector3 near, float ahead = 50f)
        {
            if (lines.Count == 0) return;
            var l = lines[0];
            float best = float.MaxValue, at = 0;
            for (int i = 0; i < l.pts.Count; i++)
            {
                float d = (new Vector2(l.pts[i].x, l.pts[i].z) - new Vector2(near.x, near.z)).sqrMagnitude;
                if (d < best) { best = d; at = l.dist[i]; }
            }
            Spawn(l);
            trains[trains.Count - 1].s = at + ahead;
            trains[trains.Count - 1].announced = true;
        }

        public static SBahn Create(WorldData d, Transform root)
        {
            if (d.sbahn == null || d.sbahn.Length == 0) return null;
            var go = new GameObject("S-Bahn");
            go.transform.SetParent(root, false);
            var sb = I = go.AddComponent<SBahn>();
            float y = StreetLife.DeckY(d) + 0.16f;
            foreach (var l in d.sbahn)
            {
                var line = new Line();
                for (int i = 0; i + 1 < l.p.Length; i += 2) line.pts.Add(new Vector3(l.p[i], y, l.p[i + 1]));
                line.dist.Add(0);
                for (int i = 1; i < line.pts.Count; i++) line.dist.Add(line.dist[i - 1] + Vector3.Distance(line.pts[i - 1], line.pts[i]));
                line.total = line.dist[line.dist.Count - 1];
                sb.lines.Add(line);
            }
            return sb;
        }

        void Update()
        {
            var gm = GameManager.I;
            bool running = gm == null || gm.Phase == Phase.Playing || gm.Phase == Phase.Intro;
            next -= Time.deltaTime;
            if (running && next <= 0 && lines.Count > 0)
            {
                next = Interval;
                Spawn(lines[nextLine]);
                nextLine = (nextLine + 1) % lines.Count;
            }
            Vector3 listener = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            for (int t = trains.Count - 1; t >= 0; t--)
            {
                var tr = trains[t];
                tr.s += Speed * Time.deltaTime;
                for (int c = 0; c < tr.cars.Length; c++)
                {
                    float sc = tr.s - c * (CarLength + Gap) - CarLength / 2;
                    bool on = sc > 0 && sc < tr.line.total;
                    tr.cars[c].gameObject.SetActive(on);
                    if (!on) continue;
                    Vector3 front = At(tr.line, sc + CarLength / 2), back = At(tr.line, sc - CarLength / 2);
                    tr.cars[c].position = (front + back) * 0.5f;
                    Vector3 fwd = front - back; fwd.y = 0;
                    if (fwd.sqrMagnitude > 0.01f) tr.cars[c].rotation = Quaternion.LookRotation(fwd);
                }
                var mid = tr.cars[Cars / 2];
                if (!tr.announced && mid.gameObject.activeSelf && Vector3.Distance(mid.position, listener) < 260f)
                {
                    tr.announced = true;
                    var clips = Audio.Voice.ClipsOf("sbahn", Story.SBahn[announcement++ % Story.SBahn.Length]);
                    if (clips.Count > 0) StartCoroutine(PlayAll(tr.voice, clips));
                }
                if (tr.s - Cars * (CarLength + Gap) > tr.line.total)
                {
                    foreach (var c in tr.cars) Destroy(c.gameObject);
                    trains.RemoveAt(t);
                }
            }
        }

        System.Collections.IEnumerator PlayAll(AudioSource src, List<AudioClip> clips)
        {
            foreach (var c in clips)
            {
                if (src == null) yield break;
                src.clip = c;
                src.Play();
                yield return new WaitForSeconds(c.length + 0.15f);
            }
        }

        static Vector3 At(Line l, float s)
        {
            s = Mathf.Clamp(s, 0, l.total);
            int lo = 0, hi = l.dist.Count - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (l.dist[m] <= s) lo = m; else hi = m; }
            float seg = l.dist[hi] - l.dist[lo];
            return Vector3.Lerp(l.pts[lo], l.pts[hi], seg > 0 ? (s - l.dist[lo]) / seg : 0);
        }

        void Spawn(Line line)
        {
            var tr = new Train { line = line, s = 0, cars = new Transform[Cars] };
            for (int c = 0; c < Cars; c++)
            {
                var mb = new MeshBuilder();
                CarMesh(mb, c == 0, c == Cars - 1);
                var go = mb.Build("S-Bahn car " + c, transform, false);
                go.SetActive(false);
                tr.cars[c] = go.transform;
            }
            var mid = tr.cars[Cars / 2].gameObject;
            tr.rumble = Sfx.Loop(mid, Sfx.Train, 1f, true);
            tr.rumble.minDistance = 15f; tr.rumble.maxDistance = 350f;
            tr.voice = mid.AddComponent<AudioSource>();
            tr.voice.spatialBlend = 1f; tr.voice.rolloffMode = AudioRolloffMode.Linear;
            tr.voice.minDistance = 40f; tr.voice.maxDistance = 420f; tr.voice.volume = 1f;
            trains.Add(tr);
        }

        static readonly Color Red = new Color(0.62f, 0.09f, 0.1f), Ochre = new Color(0.9f, 0.66f, 0.2f);

        /// <summary>One car of a class 481 S-Bahn: red below, ochre around the windows, grey roof, black bogies.</summary>
        static void CarMesh(MeshBuilder mb, bool head, bool tail)
        {
            float hl = CarLength / 2, hw = 1.5f;
            var red = Mats.Metallic(Red, 0.55f, 0.1f);
            var ochre = Mats.Metallic(Ochre, 0.5f, 0.1f);
            var roof = Mats.Colored(new Color(0.55f, 0.56f, 0.57f), 0.3f);
            var win = Mats.Colored(new Color(0.08f, 0.1f, 0.12f), 0.9f);
            mb.Box(red, new Vector3(-hw, 0.9f, -hl), new Vector3(hw, 2.0f, hl));
            mb.Box(ochre, new Vector3(-hw, 2.0f, -hl), new Vector3(hw, 3.25f, hl));
            mb.Box(roof, new Vector3(-hw + 0.15f, 3.25f, -hl), new Vector3(hw - 0.15f, 3.55f, hl));
            // window band and doors on both sides
            foreach (var sx in new[] { -1f, 1f })
            {
                float x = sx * (hw + 0.01f);
                for (float z = -hl + 1.2f; z < hl - 1.4f; z += 2.2f)
                {
                    bool door = Mathf.Abs(Mathf.Repeat(z + hl, 6.2f) - 1.2f) < 0.6f;
                    if (door) mb.Box(win, new Vector3(x - 0.01f, 1.0f, z), new Vector3(x + 0.01f, 2.95f, z + 1.3f));
                    else mb.Box(win, new Vector3(x - 0.01f, 2.15f, z), new Vector3(x + 0.01f, 3.0f, z + 1.6f));
                }
            }
            // ends: the driving cab with its big windscreen and lights, otherwise the gangway
            if (head) { mb.Box(win, new Vector3(-hw + 0.2f, 2.2f, hl), new Vector3(hw - 0.2f, 3.05f, hl + 0.02f)); mb.Box(Mats.LampOn, new Vector3(-1.2f, 1.2f, hl), new Vector3(-0.8f, 1.45f, hl + 0.03f)); mb.Box(Mats.LampOn, new Vector3(0.8f, 1.2f, hl), new Vector3(1.2f, 1.45f, hl + 0.03f)); }
            if (tail) { mb.Box(Mats.RedLight, new Vector3(-1.2f, 1.2f, -hl - 0.03f), new Vector3(-0.8f, 1.45f, -hl)); mb.Box(Mats.RedLight, new Vector3(0.8f, 1.2f, -hl - 0.03f), new Vector3(1.2f, 1.45f, -hl)); }
            foreach (var z in new[] { -hl + 2.5f, hl - 2.5f })
                mb.Box(Mats.Black, new Vector3(-1.1f, 0.05f, z - 1.3f), new Vector3(1.1f, 0.9f, z + 1.3f));
        }
    }
}
