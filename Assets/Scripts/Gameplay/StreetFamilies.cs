using System;
using System.Collections.Generic;
using Stralau.Characters;
using Stralau.World;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// A small group on the pavement walking slowly back and forth along a short stretch of its street. The
    /// first member leads along <see cref="Route"/>; the others keep their place beside or behind the leader.
    /// Everybody stops while you stand close or talk to one of them (the Npc then turns to you).
    /// </summary>
    public class StreetWalker : MonoBehaviour
    {
        public Npc Me;
        public List<Npc> Group;
        public StreetWalker Leader;
        public Vector3 Offset;                 // follower: place relative to the leader's walking direction
        public List<Vector3> Route;            // leader: pavement points, walked to the end and back
        public float Speed = 1f;
        public Transform Pram;
        public Quaternion Heading;
        int next = 1, dir = 1;
        float pause;

        public static bool Hold(List<Npc> group, Vector3 player, float radius)
        {
            var gm = GameManager.I;
            foreach (var n in group)
            {
                if (gm.Talking == n) return true;
                if ((n.transform.position - player).sqrMagnitude < radius * radius) return true;
            }
            return false;
        }

        void Start()
        {
            Heading = transform.rotation;
            pause = UnityEngine.Random.Range(0f, 4f);
            if (Route != null && Route.Count > 1)
            {
                // start somewhere along the route, not everybody at its first point
                int i = UnityEngine.Random.Range(0, Route.Count - 1);
                transform.position = Route[i];
                next = i + 1;
                Vector3 flat = Route[next] - Route[i]; flat.y = 0;
                if (flat.sqrMagnitude > 1e-4f) Heading = transform.rotation = Quaternion.LookRotation(flat);
                foreach (var m in Group)
                {
                    var w = m != null ? m.GetComponent<StreetWalker>() : null;
                    if (w == null || w == this) continue;
                    w.transform.position = transform.position + Heading * w.Offset;
                    w.transform.rotation = Heading;
                    if (w.Pram != null) w.Pram.SetPositionAndRotation(w.transform.position + Heading * Vector3.forward * 0.78f, Heading);
                }
                if (Pram != null) Pram.SetPositionAndRotation(transform.position + Heading * Vector3.forward * 0.78f, Heading);
            }
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || Me == null || Me.State != NpcState.Idle) return;
            if (gm.Phase != Phase.Playing && gm.Phase != Phase.Intro) return;
            float dt = Time.deltaTime;
            Vector3 pp = gm.Player != null ? gm.Player.transform.position : new Vector3(9999, 0, 9999);
            if (Hold(Group, pp, 4.5f)) return;
            Vector3 p = transform.position;
            Vector3 np = p;

            if (Leader == null)
            {
                if (Route == null || Route.Count < 2) return;
                if (pause > 0) { pause -= dt; return; }
                Vector3 target = Route[next];
                np = Vector3.MoveTowards(p, target, Speed * dt);
                if ((np - target).sqrMagnitude < 0.0004f)
                {
                    if (next == Route.Count - 1) { dir = -1; pause = UnityEngine.Random.Range(2f, 7f); }
                    else if (next == 0) { dir = 1; pause = UnityEngine.Random.Range(2f, 7f); }
                    else if (UnityEngine.Random.value < 0.04f) pause = UnityEngine.Random.Range(1.5f, 4f);   // a look into a shop window
                    next = Mathf.Clamp(next + dir, 0, Route.Count - 1);
                }
                Vector3 flat = target - p; flat.y = 0;
                if (flat.sqrMagnitude > 0.0025f) Heading = Quaternion.LookRotation(flat);
                transform.rotation = Quaternion.Slerp(transform.rotation, Heading, 6f * dt);
            }
            else
            {
                Vector3 target = Leader.transform.position + Leader.Heading * Offset;
                Vector3 to = target - p; to.y = 0;
                float d = to.magnitude;
                if (d > 0.06f)
                {
                    float spd = Mathf.Min(Leader.Speed * 1.7f + 0.4f, d * 3f);
                    np = p + to / d * Mathf.Min(d, spd * dt);
                }
                np.y = Mathf.Lerp(p.y, Leader.transform.position.y, Mathf.Clamp01(8f * dt));
                Heading = d > 0.25f ? Quaternion.LookRotation(to) : Leader.Heading;
                transform.rotation = Quaternion.Slerp(transform.rotation, Heading, 5f * dt);
            }
            transform.position = np;
            if (Pram != null && (np - p).sqrMagnitude > 1e-7f)
            {
                Pram.position = np + transform.forward * 0.78f;
                Pram.rotation = transform.rotation;
            }
        }
    }

    /// <summary>Children playing tag on a front-yard patch: running round in a loose circle, stopping when you come over.</summary>
    public class KidsGame : MonoBehaviour
    {
        public List<Npc> Kids;
        public Vector3 Center;
        public float Radius = 1.8f;
        float angle;

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null || Kids == null) return;
            if (gm.Phase != Phase.Playing && gm.Phase != Phase.Intro) return;
            Vector3 pp = gm.Player != null ? gm.Player.transform.position : new Vector3(9999, 0, 9999);
            Vector3 dc = pp - Center; dc.y = 0;
            if (dc.sqrMagnitude < 30f || StreetWalker.Hold(Kids, pp, 3.5f)) return;
            float dt = Time.deltaTime, t = Time.time;
            angle += 2.3f / Radius * dt;
            for (int i = 0; i < Kids.Count; i++)
            {
                var k = Kids[i];
                if (k.State != NpcState.Idle) continue;
                float a = angle + i * Mathf.PI * 2f / Kids.Count * 0.75f + Mathf.Sin(t * 0.7f + i * 2f) * 0.35f;
                float r = Radius * (0.85f + 0.2f * Mathf.Sin(t * 1.3f + i));
                var pos = Center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                k.transform.position = pos;
                var tangent = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
                k.transform.rotation = Quaternion.Slerp(k.transform.rotation, Quaternion.LookRotation(tangent), 8f * dt);
            }
        }
    }

    /// <summary>
    /// Brings the streets of the peninsula to life: families with children and prams, dog walkers, elderly couples,
    /// teenagers, neighbours at their doors, children playing, a neighbour packing his car, and two runaway dogs
    /// (Keks, who belongs to little Lotte on Fischzug; Paule, Frau Yilmaz's beagle from Palmkernzeile). Everybody
    /// stands or walks on the pavement (never on the carriageway, never inside a house, never past the police
    /// cordon) and has a few short lines about the wave, sometimes with a hint at the ways off Stralau.
    /// </summary>
    public static class StreetFamilies
    {
        public const int MaxPeople = 88, MaxDogs = 25;
        public static readonly List<Npc> People = new List<Npc>();
        public static readonly List<Dog> Dogs = new List<Dog>();
        public static int Children;
        public static readonly SortedDictionary<string, (int people, int dogs, int groups)> PerStreet = new SortedDictionary<string, (int, int, int)>();
        public static int StreetCount { get { int n = 0; foreach (var v in PerStreet.Values) if (v.people + v.dogs > 0) n++; return n; } }
        public static readonly List<(string name, Func<Vector3> pos, Func<Vector3> look)> Shots = new List<(string, Func<Vector3>, Func<Vector3>)>();
        public static Npc Lotte, Yilmaz;
        public static Dog Keks, Paule;
        public static readonly HashSet<string> VoiceKeys = new HashSet<string>
        {
            "street_m1", "street_m2", "street_m3", "street_f1", "street_f2", "street_f3",
            "kid_1", "kid_2", "kid_3", "teen_m", "teen_f",
            "senior_m1", "senior_m2", "senior_m3", "senior_f1", "senior_f2", "senior_f3",
        };

        static readonly List<(string voice, string text)> lines = new List<(string, string)>();
        static readonly List<List<Vector3>> routes = new List<List<Vector3>>();
        static WorldBuilder world;
        static Transform root;
        static System.Random rng;
        static readonly List<(List<Vector2> poly, Rect box)> buildings = new List<(List<Vector2>, Rect)>();
        static readonly List<(Vector2 a, Vector2 b, float half)> carriageways = new List<(Vector2, Vector2, float)>();
        static readonly List<Vector2> anchors = new List<Vector2>();
        static readonly List<Vector2> others = new List<Vector2>();
        static GameManager GM => GameManager.I;

        enum G { Family, FamilyDog, FamilyPram, DogWalker, TwoDogs, Elderly, ElderlyDog, Couple, CoupleDog, Teens, Neighbours, Kids, PackingCar, Lone, LostDog, PramQuest, Paule }

        // what happens in which street (Markgrafendamm and Medaillonplatz are past the police line or not mapped)
        static readonly (string street, (G kind, Breed dog)[] groups)[] Plan =
        {
            ("Alt-Stralau", new[] { (G.FamilyPram, Breed.Pug), (G.DogWalker, Breed.Labrador), (G.ElderlyDog, Breed.Dachshund), (G.PackingCar, Breed.Pug), (G.Teens, Breed.Pug) }),
            ("Tunnelstraße", new[] { (G.Family, Breed.Pug), (G.TwoDogs, Breed.Husky), (G.Neighbours, Breed.Pug) }),
            ("Caroline-Tübbecke-Ufer", new[] { (G.DogWalker, Breed.Retriever), (G.CoupleDog, Breed.Beagle), (G.Family, Breed.Pug) }),
            ("Fischzug", new[] { (G.FamilyDog, Breed.Retriever), (G.LostDog, Breed.Terrier), (G.Kids, Breed.Pug) }),
            ("Bahrfeldtstraße", new[] { (G.Kids, Breed.Pug), (G.DogWalker, Breed.Poodle) }),
            ("Krachtstraße", new[] { (G.Neighbours, Breed.Pug), (G.Elderly, Breed.Pug) }),
            ("Glasbläserallee", new[] { (G.Teens, Breed.Pug), (G.DogWalker, Breed.Shepherd) }),
            ("Friedrich-Junge-Straße", new[] { (G.FamilyPram, Breed.Pug), (G.Lone, Breed.Pug) }),
            ("Bootsbauerstraße", new[] { (G.PackingCar, Breed.Pug), (G.DogWalker, Breed.Pug) }),
            ("Dora-Benjamin-Park", new[] { (G.Couple, Breed.Pug), (G.DogWalker, Breed.Bulldog) }),
            ("Palmkernzeile", new[] { (G.PramQuest, Breed.Beagle), (G.Kids, Breed.Pug) }),
            ("Am Speicher", new[] { (G.Paule, Breed.Beagle), (G.Couple, Breed.Pug) }),
            ("Jollenseglerstraße", new[] { (G.DogWalker, Breed.Dalmatian), (G.Teens, Breed.Pug) }),
            ("Hansa-Ufer", new[] { (G.Elderly, Breed.Pug), (G.CoupleDog, Breed.Labrador) }),
            ("Flaschenkai", new[] { (G.CoupleDog, Breed.Spitz), (G.DogWalker, Breed.Terrier) }),
            ("Paul-und-Paula-Ufer", new[] { (G.Family, Breed.Pug), (G.Lone, Breed.Pug) }),
            ("Nixenkai", new[] { (G.DogWalker, Breed.Retriever), (G.Neighbours, Breed.Pug) }),
            ("Engelwiese", new[] { (G.Kids, Breed.Pug), (G.ElderlyDog, Breed.Dachshund) }),
            ("Bartholomäusufer", new[] { (G.Couple, Breed.Pug), (G.DogWalker, Breed.Labrador) }),
            ("Regattaufer", new[] { (G.DogWalker, Breed.Husky), (G.Lone, Breed.Pug) }),
            ("Ankerplatz", new[] { (G.Neighbours, Breed.Pug) }),
            ("Markgrafendamm", new[] { (G.DogWalker, Breed.Husky) }),
            ("Medaillonplatz", new[] { (G.Neighbours, Breed.Pug) }),
        };

        // ================================================================================================ build
        public static void Build(WorldBuilder w, Transform parent)
        {
            world = w;
            People.Clear(); Dogs.Clear(); PerStreet.Clear(); Shots.Clear(); lines.Clear(); routes.Clear();
            anchors.Clear(); others.Clear(); buildings.Clear(); carriageways.Clear();
            Children = 0; Lotte = Yilmaz = null; Keks = Paule = null; talkIdx = teenGroups = kidGroups = 0;
            rng = new System.Random(1312);
            root = new GameObject("Street families").transform;
            root.SetParent(parent, false);
            Physics.SyncTransforms();
            foreach (var n in Npc.All) others.Add(new Vector2(n.transform.position.x, n.transform.position.z));

            var box = Rect.MinMaxRect(-420f, -720f, 1000f, 800f);
            foreach (var b in w.Data.buildings)
            {
                var poly = WorldBuilder.Poly(b.p);
                if (poly.Count < 3) continue;
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                foreach (var p in poly) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.y); z1 = Mathf.Max(z1, p.y); }
                var r = Rect.MinMaxRect(x0, z0, x1, z1);
                if (r.Overlaps(box)) buildings.Add((poly, r));
            }
            foreach (var r in w.Data.roads)
            {
                if (r.area != 0 || !Drivable(r.hw)) continue;
                for (int i = 0; i + 3 < r.p.Length; i += 2)
                {
                    var a = new Vector2(r.p[i], r.p[i + 1]); var b = new Vector2(r.p[i + 2], r.p[i + 3]);
                    if (!box.Contains(a) && !box.Contains(b)) continue;
                    carriageways.Add((a, b, r.w * 0.5f));
                }
            }

            foreach (var (street, groups) in Plan)
            {
                PerStreet[street] = (0, 0, 0);
                var geom = Geometry(street);
                for (int k = 0; k < groups.Length; k++)
                {
                    if (geom == null) break;
                    float frac = (k + 0.5f) / groups.Length + ((float)rng.NextDouble() - 0.5f) * 0.12f;
                    int side = k % 2 == 0 ? 1 : -1;
                    int p0 = People.Count, d0 = Dogs.Count;
                    if (MakeGroup(street, geom, groups[k].kind, groups[k].dog, frac, side))
                    {
                        var v = PerStreet[street];
                        PerStreet[street] = (v.people + People.Count - p0, v.dogs + Dogs.Count - d0, v.groups + 1);
                    }
                }
            }
            KeksRunaway();
            LinkPaule();

            var sb = new System.Text.StringBuilder();
            foreach (var kv in PerStreet) sb.Append($"{kv.Key} {kv.Value.people}p/{kv.Value.dogs}d, ");
            Debug.Log($"[street families] {People.Count} people ({Children} children), {Dogs.Count} dogs, {StreetCount} streets: {sb}");
        }

        static bool Drivable(string hw) => hw == "primary" || hw == "primary_link" || hw == "secondary" || hw == "tertiary" || hw == "residential"
            || hw == "living_street" || hw == "service" || hw == "unclassified";

        // ------------------------------------------------------------------------------------------- geometry
        class Geom { public List<(List<Vector2> pts, float len, float w, bool foot)> pieces = new List<(List<Vector2>, float, float, bool)>(); public float total; public bool area; public Vector2 centroid; }

        static Geom Geometry(string street)
        {
            var g = new Geom();
            foreach (var r in world.Data.roads)
            {
                if (r.name != street || r.p == null || r.p.Length < 4) continue;
                var pts = new List<Vector2>();
                for (int i = 0; i + 1 < r.p.Length; i += 2) pts.Add(new Vector2(r.p[i], r.p[i + 1]));
                if (r.area != 0)
                {
                    // a square (Ankerplatz): people stand near its middle
                    Vector2 c = Vector2.zero; foreach (var q in pts) c += q; c /= pts.Count;
                    g.area = true; g.centroid = c;
                    continue;
                }
                float len = 0; for (int i = 0; i + 1 < pts.Count; i++) len += (pts[i + 1] - pts[i]).magnitude;
                if (len < 3f) continue;
                bool foot = !Drivable(r.hw) || r.w < 3.5f;
                g.pieces.Add((pts, len, r.w, foot));
                g.total += len;
            }
            if (g.pieces.Count == 0 && !g.area) return null;
            return g;
        }

        static Vector2 At(List<Vector2> pts, float s, out Vector2 dir)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                float l = (pts[i + 1] - pts[i]).magnitude;
                if (s <= l || i + 2 == pts.Count)
                {
                    dir = l > 1e-4f ? (pts[i + 1] - pts[i]) / l : Vector2.up;
                    return pts[i] + dir * Mathf.Clamp(s, 0, l);
                }
                s -= l;
            }
            dir = Vector2.up;
            return pts[0];
        }

        static float Ground(Vector2 p) => Site.InSlab(new Vector3(p.x, 0, p.y)) ? Site.GroundY : world.GroundAt(p.x, p.y) + Sidewalks.Lift(p);
        static Vector3 V(Vector2 p) => new Vector3(p.x, Ground(p), p.y);

        static bool InBuilding(Vector2 p, float margin)
        {
            foreach (var (poly, r) in buildings)
            {
                if (p.x < r.xMin - margin || p.x > r.xMax + margin || p.y < r.yMin - margin || p.y > r.yMax + margin) continue;
                if (Triangulator.PointInPolygon(p, poly)) return true;
                if (margin > 0)
                    foreach (var d in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                        if (Triangulator.PointInPolygon(p + d * margin, poly)) return true;
            }
            return false;
        }

        static bool OnCarriageway(Vector2 p, float margin)
        {
            foreach (var (a, b, half) in carriageways)
            {
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                if ((a + ab * t - p).sqrMagnitude < (half + margin) * (half + margin)) return true;
            }
            return false;
        }

        /// <summary>Somewhere a person can stand: on land, outside every house, off the road, on this side of the cordon.</summary>
        static bool Free(Vector2 p, float margin = 0.5f)
        {
            var v = new Vector3(p.x, 0, p.y);
            if (Cordon.Past(v) > -8f) return false;
            if (Site.InSlab(v)) return false;
            if (Ground(p) < -0.3f) return false;
            if (Spreetunnel.DoorOutside != Vector3.zero && (new Vector2(Spreetunnel.DoorOutside.x, Spreetunnel.DoorOutside.z) - p).sqrMagnitude < 30f * 30f) return false;
            if (InBuilding(p, margin)) return false;
            if (OnCarriageway(p, 0.5f)) return false;
            if (Ankerplatz.Built && (new Vector2(Ankerplatz.Anchor.x, Ankerplatz.Anchor.z) - p).sqrMagnitude < 5f * 5f) return false;   // nobody stands on the old anchor
            return true;
        }

        static bool Crowded(Vector2 p)
        {
            foreach (var a in anchors) if ((a - p).sqrMagnitude < 12f * 12f) return true;
            foreach (var o in others) if ((o - p).sqrMagnitude < 6f * 6f) return true;
            return false;
        }

        class Spot { public Vector2 p, dir, toRoad; public List<Vector3> route; public float w; public bool foot; public List<Vector2> piece; public float s; }

        /// <summary>A free spot on the pavement of the street, near the given fraction of its length, with a walkable stretch around it.</summary>
        static Spot FindSpot(Geom g, float frac, int side, float half, float extraOut = 0f)
        {
            if (g.pieces.Count == 0)
            {
                if (!g.area) return null;
                for (int ring = 0; ring < 6; ring++)
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4f;
                        var p = g.centroid + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring * 2.5f;
                        if (Free(p, 0.8f) && !Crowded(p)) return new Spot { p = p, dir = Vector2.right, toRoad = Vector2.up, route = new List<Vector3> { V(p) }, foot = true };
                    }
                return null;
            }
            float[] shifts = { 0, 8, -8, 16, -16, 24, -24, 34, -34, 46, -46 };
            foreach (var sh in shifts)
                foreach (var sd in new[] { side, -side })
                {
                    float s = Mathf.Repeat(frac * g.total + sh, g.total);
                    // which piece
                    int pi = 0;
                    while (pi < g.pieces.Count - 1 && s > g.pieces[pi].len) { s -= g.pieces[pi].len; pi++; }
                    var pc = g.pieces[pi];
                    Vector2 c = At(pc.pts, s, out var d);
                    Vector2 n = new Vector2(-d.y, d.x) * sd;
                    float off = pc.foot ? 0f : pc.w * 0.5f + 1.6f + extraOut;
                    Vector2 p = c + n * off;
                    if (!Free(p) || Crowded(p)) continue;
                    if (!pc.foot && (InBuilding(p + n * 0.8f, 0.2f) || InBuilding(p - n * 0.8f, 0.2f))) continue;
                    // walkable stretch both ways along the piece
                    var fwd = new List<Vector3>(); var back = new List<Vector3>();
                    for (int dirSign = 1; dirSign >= -1; dirSign -= 2)
                        for (float o = 1.5f; o <= half; o += 1.5f)
                        {
                            float ss = s + o * dirSign;
                            if (ss < 0 || ss > pc.len) break;
                            Vector2 cc = At(pc.pts, ss, out var dd);
                            Vector2 nn = new Vector2(-dd.y, dd.x) * sd;
                            Vector2 q = cc + nn * off;
                            if (!Free(q) || (!pc.foot && (InBuilding(q + nn * 0.8f, 0.2f) || InBuilding(q - nn * 0.8f, 0.2f)))) break;
                            (dirSign > 0 ? fwd : back).Add(V(q));
                        }
                    back.Reverse();
                    var route = new List<Vector3>(back) { V(p) };
                    route.AddRange(fwd);
                    return new Spot { p = p, dir = d, toRoad = pc.foot ? new Vector2(-d.y, d.x) * sd : -n, route = route, w = pc.w, foot = pc.foot, piece = pc.pts, s = s };
                }
            return null;
        }

        // ------------------------------------------------------------------------------------------- looks
        static readonly Color[] Skins =
        {
            new Color(0.95f, 0.82f, 0.72f), new Color(0.9f, 0.75f, 0.63f), new Color(0.82f, 0.64f, 0.5f), new Color(0.72f, 0.54f, 0.4f),
            new Color(0.55f, 0.38f, 0.27f), new Color(0.38f, 0.26f, 0.18f), new Color(0.93f, 0.79f, 0.68f),
        };
        static readonly Color[] HairC =
        {
            new Color(0.08f, 0.06f, 0.05f), new Color(0.25f, 0.17f, 0.1f), new Color(0.45f, 0.3f, 0.16f), new Color(0.8f, 0.66f, 0.4f),
            new Color(0.55f, 0.25f, 0.12f), new Color(0.15f, 0.1f, 0.07f), new Color(0.65f, 0.5f, 0.3f),
        };
        static readonly Color[] Tops =
        {
            new Color(0.2f, 0.3f, 0.5f), new Color(0.6f, 0.15f, 0.15f), new Color(0.25f, 0.45f, 0.3f), new Color(0.85f, 0.65f, 0.2f), new Color(0.9f, 0.9f, 0.88f),
            new Color(0.15f, 0.15f, 0.17f), new Color(0.55f, 0.4f, 0.6f), new Color(0.3f, 0.55f, 0.65f), new Color(0.7f, 0.45f, 0.3f), new Color(0.45f, 0.48f, 0.5f),
            new Color(0.95f, 0.55f, 0.6f), new Color(0.12f, 0.25f, 0.2f),
        };
        static readonly Color[] Pants =
        {
            new Color(0.2f, 0.22f, 0.3f), new Color(0.15f, 0.15f, 0.17f), new Color(0.35f, 0.32f, 0.25f), new Color(0.25f, 0.3f, 0.45f), new Color(0.4f, 0.38f, 0.33f),
        };
        static Color Pick(Color[] a) => a[rng.Next(a.Length)];
        static T Pick<T>(T[] a) => a[rng.Next(a.Length)];

        static Look Adult(bool woman, Color skin)
        {
            var hairs = woman ? new[] { Hair.Long, Hair.Bun, Hair.Ponytail, Hair.Curly, Hair.Short } : new[] { Hair.Short, Hair.Short, Hair.Fringe, Hair.Curly, Hair.None, Hair.Afro };
            var l = new Look
            {
                Height = woman ? 1.6f + (float)rng.NextDouble() * 0.14f : 1.72f + (float)rng.NextDouble() * 0.16f,
                Build = woman ? 0.88f + (float)rng.NextDouble() * 0.08f : 0.98f + (float)rng.NextDouble() * 0.12f,
                Belly = !woman && rng.NextDouble() < 0.2 ? 0.4f : 0f,
                Woman = woman, Skin = skin, Hair = Pick(hairs), HairColor = Pick(HairC),
                Top = Pick(Tops), Pants = Pick(Pants), Shoes = Pick(Pants) * 0.7f,
                ShortSleeves = rng.NextDouble() < 0.25, Skirt = woman && rng.NextDouble() < 0.2,
                Glasses = rng.NextDouble() < 0.2, Cap = !woman && rng.NextDouble() < 0.15, Beard = !woman && rng.NextDouble() < 0.3,
            };
            l.BeardColor = l.HairColor;
            if (rng.NextDouble() < 0.4) l.Bag = Pick(Tops) * 0.7f;
            return l;
        }

        static Look Kid(bool girl, int age, Color skin)
        {
            float h = age <= 2 ? 0.88f : age <= 4 ? 1.02f : age <= 6 ? 1.15f : age <= 8 ? 1.27f : age <= 10 ? 1.38f : 1.48f;
            return new Look
            {
                Height = h, Child = true, Build = 0.9f, Woman = girl, Skin = skin,
                Hair = girl ? Pick(new[] { Hair.Ponytail, Hair.Long, Hair.Curly, Hair.Bun }) : Pick(new[] { Hair.Short, Hair.Curly, Hair.Fringe }),
                HairColor = Pick(HairC), Top = Pick(Tops), Pants = Pick(Pants), Shoes = new Color(0.9f, 0.9f, 0.9f),
                ShortSleeves = rng.NextDouble() < 0.3, Cap = !girl && rng.NextDouble() < 0.2,
                Bag = rng.NextDouble() < 0.4 ? Pick(Tops) : (Color?)null,
            };
        }

        static Look Teen(bool girl)
        {
            return new Look
            {
                Height = girl ? 1.6f + (float)rng.NextDouble() * 0.08f : 1.66f + (float)rng.NextDouble() * 0.12f, Build = 0.86f, Woman = girl,
                Skin = Pick(Skins), Hair = girl ? Pick(new[] { Hair.Long, Hair.Ponytail, Hair.Bun }) : Pick(new[] { Hair.Short, Hair.Fringe, Hair.Curly }),
                HairColor = Pick(HairC), Top = Pick(Tops), Oversized = rng.NextDouble() < 0.5, Pants = Pick(Pants), Baggy = rng.NextDouble() < 0.5,
                Shoes = new Color(0.95f, 0.95f, 0.93f), ChunkyShoes = true, Cap = !girl && rng.NextDouble() < 0.4, Earrings = girl,
                Bag = new Color(0.1f, 0.1f, 0.12f),
            };
        }

        static Look Senior(bool woman)
        {
            var grey = new Color(0.82f, 0.82f, 0.8f) * (0.9f + (float)rng.NextDouble() * 0.15f);
            return new Look
            {
                Height = woman ? 1.58f + (float)rng.NextDouble() * 0.06f : 1.68f + (float)rng.NextDouble() * 0.08f, Build = woman ? 0.95f : 1f,
                Skin = new Color(0.92f, 0.78f, 0.7f), Hair = woman ? Hair.Bun : Hair.Fringe, HairColor = grey, Woman = woman,
                Top = Pick(new[] { new Color(0.45f, 0.4f, 0.5f), new Color(0.35f, 0.3f, 0.25f), new Color(0.6f, 0.55f, 0.45f), new Color(0.3f, 0.35f, 0.4f) }),
                Glasses = true, Pants = woman ? new Color(0.35f, 0.3f, 0.35f) : new Color(0.35f, 0.32f, 0.28f), Skirt = woman && rng.NextDouble() < 0.6,
                Shoes = new Color(0.2f, 0.15f, 0.12f), Cane = !woman && rng.NextDouble() < 0.5, Cap = !woman && rng.NextDouble() < 0.5,
            };
        }

        static readonly string[] MenN = { "Stefan", "Ali", "Jan", "Mehmet", "Lukas", "Daniel", "Paweł", "Marco", "Felix", "Sven", "Hakan", "Jens", "Florian", "Nico", "Arne", "Kwasi", "Matthias", "Ivan", "Robert", "Can" };
        static readonly string[] WomenN = { "Sabine", "Julia", "Anna", "Fatma", "Katja", "Nina", "Sophie", "Aylin", "Marta", "Claudia", "Ines", "Elena", "Svenja", "Amira", "Petra", "Nora", "Bea", "Tanja", "Miriam", "Olga" };
        static readonly string[] BoysN = { "Paul", "Ben", "Luis", "Max", "Elias", "Henry", "Karim", "Anton", "Jakob", "Milan", "Theo", "Leo", "Samu", "Malik" };
        static readonly string[] GirlsN = { "Ida", "Clara", "Frieda", "Ella", "Zoe", "Nele", "Lia", "Amelie", "Rosa", "Yara", "Greta", "Marie", "Aya", "Juna" };
        static readonly string[] TeenMN = { "Mats", "Can", "Leon", "Jonte", "Bilal", "Moritz" };
        static readonly string[] TeenFN = { "Merle", "Selin", "Jule", "Alva", "Dilara", "Paula" };
        static readonly string[] SenMN = { "Herr Baumann", "Herr Richter", "Herr Lehmann", "Herr Franke", "Herr Peters", "Herr Wendt" };
        static readonly string[] SenFN = { "Frau Wagner", "Frau Vogel", "Frau Hartmann", "Frau Seidel", "Frau Busch", "Frau Lange" };
        static readonly string[] DogN = { "Bello", "Balu", "Nala", "Rocky", "Pepper", "Charly", "Lucky", "Kalle", "Hugo", "Momo", "Lilly", "Oskar", "Smilla", "Fritz", "Mika", "Toni", "Wilma", "Socke", "Ronja", "Bobby", "Jacky", "Cookie" };
        static int menI, womenI, boysI, girlsI, teenMI, teenFI, senMI, senFI, dogI;
        static string Next(string[] a, ref int i) => a[(i++) % a.Length];

        // ------------------------------------------------------------------------------------------- lines
        static string L(string voice, string text) { lines.Add((voice, text)); return text; }

        static readonly string[] AdultHello =
        {
            "Have you heard the radio? Thirty minutes, they said. Less now.",
            "The phones are dead. Nobody knows anything. Do you know anything?",
            "Hallo. Strange morning, nicht? Even the birds have gone quiet.",
            "Look at the sky over the Spree. I've never seen it that colour.",
            "We're nearly ready. Just waiting for... I don't even know what we're waiting for.",
            "Ach, hallo. I think I've seen you at the bakery. Crazy day, ja?",
            "Is it true they closed the road past the EDEKA? The police turned my neighbour back.",
            "I keep looking at the water. It looks so calm. That's the scary part.",
            "Hey. Stay calm, okay? That's what I keep telling myself.",
            "Sorry, I'm a bit... everyone's a bit lost today. Can I help you?",
            "Can you believe this? Yesterday we were grilling on the Spree meadow.",
            "You're not from the radio, are you? No? Okay. Just checking.",
            "Morgen. Or whatever this is. It doesn't feel like a morning.",
            "Hi. If you're looking for a taxi: forget it. I tried for an hour.",
            "Everybody is walking somewhere, and nobody knows where. Funny, nicht?",
            "Hallo! Sorry, I thought you were my brother. He's late. He's always late.",
            "The sirens stopped ten minutes ago. I liked them better on.",
            "Do you smell that? Like mud and rain. The river is getting closer.",
        };
        static readonly string[] AdultWhere =
        {
            "The THW ship at the Spree bend. East, past the tip of the peninsula. They say it's still taking people on board.",
            "To the jetties on Alt-Stralau. Somebody said there are still boats tied up there.",
            "My sister has a motorboat at a jetty on the Spree side. If it's still there.",
            "Nowhere yet. The police won't let anyone past the EDEKA, so it's the water or nothing.",
            "First to the Radladen on Glasbläserallee. Jörg is giving his bikes away, and a bike is faster than my legs.",
            "East, to the Kap. The THW is supposed to pick people up near the end of the peninsula.",
            "We walk along the Spree and see who has a boat. Somebody always has a boat on Stralau.",
            "Home first, for the passports. Then the water. My wife says forget the passports.",
            "To my mother on Krachtstraße. She won't leave without her cat. Then we'll see.",
            "Up, I thought. The top floor. But the man on the radio said the roofs are no good.",
            "To the boats at the jetties. If there's no room, we'll wait for the THW.",
            "Wherever there's a boat. I've stopped being picky.",
            "My colleague has a little sailing boat at the Rummelsburger Bucht. I'll try him first.",
            "Back to Ostkreuz, I wanted. But the police are not letting anybody through the land strip.",
            "I'm looking for my neighbour's kids. Then the THW ship, all of us together.",
            "To the Spree. There's supposed to be a ship with an orange stripe. Big. You can't miss it.",
        };
        static readonly string[] AdultWorry =
        {
            "My parents in Marzahn. No phone, no Internet. I don't even know if they've heard.",
            "The kids. I'm trying to look calm for them. Do I look calm?",
            "Everything we own is in that flat. Photos. My grandfather's watch. Stupid, I know.",
            "That we wait too long. Everybody here is waiting for somebody else to decide.",
            "The water is already over the lowest step of the jetty. It wasn't this morning.",
            "My husband went to get the car from the garage an hour ago. He's not back.",
            "Honestly? The dog. He hates water. He hates baths, even.",
            "I can't swim. Never learned. Twenty years in Berlin and I never learned.",
            "The old people in the houses. Who is getting them out?",
            "That it's all real. It still feels like a drill.",
            "My plants. Ha. No. My mother. She lives in Hamburg. Hamburg, you know?",
            "The ones who decided to stay. I talked to three of them this morning. Three!",
            "That the boats are full by the time we get there.",
            "I left the stove on. I think. Does it matter now?",
            "My cat ran under the bed and won't come out. I had to leave her. I had to.",
            "That I'll never see the Spree from my balcony again. Sentimental, ja?",
        };
        static readonly string[] AdultHint =
        {
            "Forget the roads. The police have closed the neck past the EDEKA. Go by water. The THW ship at the Spree bend is still loading.",
            "The jetties along Alt-Stralau. Some people left their boats tied up when they ran for the trains.",
            "Jörg at the Radladen is giving away every bike in the shop. With a bike you're along the shore in no time.",
            "In the new houses on Alt-Stralau there's an old lady, Frau Schulz, with a dachshund. She knows everybody. She told me Jonas Krüger in her house has a boat.",
            "Look for boats, not roads. Every road off Stralau goes through the police line now.",
            "The THW ship waits at the Spree bend, past the end of the peninsula. You need a boat to get to it. Find somebody with a key.",
            "The boat people at the jetties by the Kap, near the Hafencafé. Ask them, maybe they have room.",
            "If you need wheels: the Radladen on Glasbläserallee. Jörg doesn't even want money any more.",
        };
        static readonly string[] AdultNoHint =
        {
            "No idea. If you find out, come back and tell me, ja?",
            "Not a clue. I've been walking up and down this street for ten minutes.",
        };
        static readonly string[] KidHello =
        {
            "Are you from the THW? Mama says the THW is coming with a big ship.",
            "I'm not scared. Okay. A little bit scared.",
            "Do you know if fish can come into houses? Jonas in my class says they can.",
            "Papa says we're going on an adventure. I don't like adventures.",
            "I brought my dinosaur. He can swim. Can you swim?",
            "Why is everybody walking so fast?",
            "I have biscuits in my backpack! You can have one if you're hungry.",
            "My teacher says the Spree is very old. Older than Oma.",
            "Hallo. My shoes are new. I'm not allowed to get them wet.",
            "Did you see the swans? They're not scared at all.",
        };
        static readonly string[] KidOk =
        {
            "Mama is holding my hand really tight. It hurts a little.",
            "I'm hungry. And I need the toilet. But we can't go home.",
            "I want to go home, but Papa says home is getting wet.",
            "I'm okay. I'm brave. My brother cried, but I didn't.",
            "Yes. Will there be a ship? I've never been on a ship.",
            "My tummy feels funny. Like before the dentist.",
        };
        static readonly string[] KidWhere =
        {
            "On a ship! A big one, with an orange stripe!",
            "To the boats. I want the red one.",
            "I don't know. Papa knows. I think.",
            "Mama says to the water, but not IN the water.",
            "To the Spree bend. That's where the big ship is. I can count to a hundred while we walk.",
        };
        static readonly string[] KidsPlayHello =
        {
            "We're playing tag! You're it!",
            "Shh, I'm hiding. Don't tell Ida.",
            "Mama said we can play until Papa comes with the car. He's taking forever.",
            "You can't catch me! Nobody can!",
        };
        static readonly string[] TeenHello =
        {
            "Bro, the whole group chat is dead. No network since seven.",
            "My mum thinks I'm at my friend's. Well. I am at my friend's.",
            "Is this like a real evacuation? Like in the movies?",
            "We're filming it. Somebody has to film it.",
            "Don't look at me like that. We're leaving. Soon. Probably.",
        };
        static readonly string[] TeenGo =
        {
            "Yeah, yeah, in a minute. We're waiting for Mehmet, he has his brother's boat key. Allegedly.",
            "We know! The THW ship, at the Spree bend. That's like fifteen minutes. Chill.",
            "My dad has a canoe in the cellar. A canoe. For four people. Great plan, Papa.",
            "We were gonna take bikes from the Radladen. Jörg is giving them away, did you know? Free bikes!",
        };
        static readonly string[] TeenParents =
        {
            "At work, in Mitte. They said meet at the THW ship. So we're meeting at the THW ship.",
            "Mum's on the boat already. With my little sister. I said I'd catch up. I will. I will!",
            "Papa is packing the car. The car! As if you can drive anywhere today.",
        };
        static readonly string[] SeniorHello =
        {
            "Ach, junge Leute. We walk slowly, but we walk.",
            "Fifty years on Stralau. We saw the Wall come and go. Now the water.",
            "My husband wanted to stay. I said: then you stay alone. So, he walks.",
            "Na? You look like you're in a hurry. Everybody is in a hurry today.",
            "In '45 my mother carried me over the ice of the Rummelsburger See. Now we go over the water again.",
        };
        static readonly string[] SeniorHelp =
        {
            "You are kind. No, no, go and help the families. We have time... a little time.",
            "Help? With his knee? Only if you have a wheelbarrow. Haha. No. We manage.",
            "A young man from the THW said they would wait at the Spree bend. We believe him. What else.",
        };
        static readonly string[] SeniorWhere =
        {
            "To the jetties. Our neighbour's son has a boat. He promised. He's a good boy.",
            "To the THW ship at the Spree bend. Slowly. They will wait, ja?",
            "Our friend Frau Schulz in the new houses on Alt-Stralau said Jonas Krüger from her house has a boat. Maybe there is room. Ask her.",
        };
        static readonly string[] NeighbourHello =
        {
            "We're just deciding. Him: boat. Me: roof. Neither of us has a boat or a roof key.",
            "Twenty years we live next door and we never talked. Today we talk.",
            "We knocked on every door in the building. Most are already gone.",
            "Have you seen the Hoffmanns from number seven? Their door is open and nobody's home.",
            "We're waiting for the others from our staircase. Then we all go to the water together.",
        };
        static readonly string[] LoneHello =
        {
            "Have you seen a woman in a green coat? My wife. She went to the EDEKA for water. An hour ago.",
            "I was going to work. On a Saturday. Can you imagine? And now this.",
            "I just moved here. Three weeks ago. Three weeks!",
            "Everybody's leaving and I'm standing here with a bag of bread rolls. Want one?",
        };

        static void AdultTalk(Npc n, bool hint, int idx, string greeting = null)
        {
            string v = n.Voice;
            string hello = L(v, greeting ?? AdultHello[idx % AdultHello.Length]);
            n.Greeting = () => hello;
            string where = L(v, AdultWhere[(idx * 7 + 3) % AdultWhere.Length]);
            string worry = L(v, AdultWorry[(idx * 5 + 1) % AdultWorry.Length]);
            n.Options.Add(new DialogueOption("Where are you heading?", () => where, null, null, true));
            n.Options.Add(new DialogueOption("What worries you most?", () => worry, null, null, true));
            string way = hint ? L(v, AdultHint[idx % AdultHint.Length]) : L(v, AdultNoHint[idx % AdultNoHint.Length]);
            n.Options.Add(new DialogueOption("Do you know a way off Stralau?", () => way, null, null, true));
        }

        static void KidTalk(Npc n, int idx, bool playing, string greeting = null)
        {
            string v = n.Voice;
            string hello = L(v, greeting ?? (playing ? KidsPlayHello[idx % KidsPlayHello.Length] : KidHello[idx % KidHello.Length]));
            n.Greeting = () => hello;
            string ok = L(v, KidOk[(idx * 3 + 1) % KidOk.Length]);
            string where = L(v, KidWhere[(idx * 2) % KidWhere.Length]);
            n.Options.Add(new DialogueOption("Are you okay?", () => ok, null, null, true));
            n.Options.Add(new DialogueOption("Where are you going?", () => where, null, null, true));
        }

        static void TeenTalk(Npc n, int idx)
        {
            string v = n.Voice;
            string hello = L(v, TeenHello[idx % TeenHello.Length]);
            n.Greeting = () => hello;
            string go = L(v, TeenGo[idx % TeenGo.Length]);
            string par = L(v, TeenParents[idx % TeenParents.Length]);
            n.Options.Add(new DialogueOption("You should get to the water. Now.", () => go, null, null, true));
            n.Options.Add(new DialogueOption("Where are your parents?", () => par, null, null, true));
        }

        static void SeniorTalk(Npc n, int idx)
        {
            string v = n.Voice;
            string hello = L(v, SeniorHello[idx % SeniorHello.Length]);
            n.Greeting = () => hello;
            string help = L(v, SeniorHelp[idx % SeniorHelp.Length]);
            string where = L(v, SeniorWhere[(idx + 1) % SeniorWhere.Length]);
            n.Options.Add(new DialogueOption("Do you need help?", () => help, null, null, true));
            n.Options.Add(new DialogueOption("Where are you going?", () => where, null, null, true));
        }

        static string BreedBlurb(Breed b) => b switch
        {
            Breed.Dachshund => "A dachshund. Short legs, big opinions.",
            Breed.Labrador => "Labrador. He would jump into the Spree right now if I let him.",
            Breed.Retriever => "Golden retriever. Loves everybody. Useless as a guard dog.",
            Breed.Poodle => "A poodle, yes. Don't laugh, she's smarter than me.",
            Breed.Husky => "A husky. He's been howling since the sirens started.",
            Breed.Pug => "A pug. He snores. Even when he's awake.",
            Breed.Shepherd => "Shepherd. She keeps counting the kids on the street. Herding, you know.",
            Breed.Terrier => "Jack Russell. Pure energy, in a very small dog.",
            Breed.Beagle => "Beagle. All nose. If there's a sausage anywhere on Stralau, he finds it.",
            Breed.Dalmatian => "Dalmatian. Yes, like the film. Yes, I've heard every joke.",
            Breed.Spitz => "A Pomeranian. Small, but she thinks she's a wolf.",
            _ => "French bulldog. He sounds like a little pig when he's happy.",
        };

        static string DogPet(Dog d) => d.Breed switch
        {
            Breed.Dachshund => $"{d.Name} rolls onto his back on the pavement, short legs in the air.",
            Breed.Labrador => $"{d.Name} leans his whole weight against your legs, tail thumping.",
            Breed.Retriever => $"{d.Name} brings you a stick from somewhere and drops it at your feet.",
            Breed.Poodle => $"{d.Name} sniffs your hand very politely, then allows a scratch behind the ears.",
            Breed.Husky => $"{d.Name} howls a long, sad note at the sky, then licks your wrist.",
            Breed.Pug => $"{d.Name} snorts happily and tries to climb your shoe.",
            Breed.Shepherd => $"{d.Name} sits, very straight, and lets you stroke her head. Her ears never stop listening.",
            Breed.Terrier => $"{d.Name} jumps straight up, twice as high as he is, to lick your face.",
            Breed.Beagle => $"{d.Name} ignores you completely and sniffs your pockets for food.",
            Breed.Dalmatian => $"{d.Name} wags so hard the whole back half of her wags too.",
            Breed.Spitz => $"{d.Name} yaps once, then melts into your hand like warm fluff.",
            _ => $"{d.Name} grunts like a little pig and leans into your hand.",
        };

        // ------------------------------------------------------------------------------------------- people
        static int talkIdx, teenGroups, kidGroups;

        static Npc Person(string name, string title, Look look, Vector3 pos, float yaw, string voice)
        {
            var n = Npc.Create(name, title, look, pos, yaw, root);
            n.Rescuable = false;
            n.Voice = voice;
            People.Add(n);
            if (look.Child) Children++;
            return n;
        }

        static string MaleVoice() => "street_m" + (1 + rng.Next(3));
        static string FemaleVoice() => "street_f" + (1 + rng.Next(3));

        static Npc AdultP(string street, bool woman, Color skin, Vector3 pos, float yaw, bool hint, string role = null, string hello = null, bool talk = true, string voice = null)
        {
            string name = woman ? Next(WomenN, ref womenI) : Next(MenN, ref menI);
            int age = 28 + rng.Next(25);
            var n = Person(name, $"{name}, {age} · {role ?? street}", Adult(woman, skin), pos, yaw, voice ?? (woman ? FemaleVoice() : MaleVoice()));
            if (talk) AdultTalk(n, hint, talkIdx++, hello);
            return n;
        }

        static Npc KidP(string street, bool girl, int age, Color skin, Vector3 pos, float yaw, bool playing = false, string hello = null, bool talk = true, string voice = null)
        {
            string name = girl ? Next(GirlsN, ref girlsI) : Next(BoysN, ref boysI);
            var n = Person(name, $"{name}, {age} · {street}", Kid(girl, age, skin), pos, yaw, voice ?? (age <= 4 ? "kid_3" : girl ? "kid_2" : "kid_1"));
            if (talk) KidTalk(n, talkIdx++, playing, hello);
            return n;
        }

        static Npc TeenP(string street, bool girl, Vector3 pos, float yaw)
        {
            string name = girl ? Next(TeenFN, ref teenFI) : Next(TeenMN, ref teenMI);
            var n = Person(name, $"{name}, {14 + rng.Next(4)} · {street}", Teen(girl), pos, yaw, girl ? "teen_f" : "teen_m");
            TeenTalk(n, talkIdx++);
            return n;
        }

        static Npc SeniorP(string street, bool woman, Vector3 pos, float yaw)
        {
            string name = woman ? Next(SenFN, ref senFI) : Next(SenMN, ref senMI);
            var n = Person(name, $"{name}, {72 + rng.Next(16)} · {street}", Senior(woman), pos, yaw, (woman ? "senior_f" : "senior_m") + (1 + rng.Next(3)));
            SeniorTalk(n, talkIdx++);
            return n;
        }

        static Dog DogFor(Npc owner, Breed breed, Color? coat = null)
        {
            if (Dogs.Count >= MaxDogs) return null;
            string name = Next(DogN, ref dogI);
            var d = Dog.Create(breed, name, owner.transform.position + owner.transform.right * 0.6f + owner.transform.forward * 0.4f, root, coat,
                Pick(new[] { new Color(0.8f, 0.12f, 0.1f), new Color(0.1f, 0.3f, 0.75f), new Color(0.1f, 0.55f, 0.25f), new Color(0.95f, 0.6f, 0.1f), new Color(0.5f, 0.1f, 0.5f) }));
            d.Owner = owner.Body;
            d.OwnerNpc = owner;
            d.PetLine = () => DogPet(d);
            Dogs.Add(d);
            string blurb = L(owner.Voice, $"{d.Name}. {BreedBlurb(breed)}");
            owner.Options.Insert(0, new DialogueOption("What a lovely dog. What's the name?", () => blurb, null, null, true));
            return d;
        }

        static float YawOf(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        static List<Npc> Walkers(List<Npc> group, Spot s, float speed, Vector3[] offsets, Transform pram = null, int pramIdx = -1)
        {
            if (s.route.Count < 4)
                return group;   // no room to walk here: they just stand and talk
            var lead = group[0].gameObject.AddComponent<StreetWalker>();
            lead.Me = group[0]; lead.Group = group; lead.Route = s.route; lead.Speed = speed;
            routes.Add(s.route);
            for (int i = 1; i < group.Count; i++)
            {
                var w = group[i].gameObject.AddComponent<StreetWalker>();
                w.Me = group[i]; w.Group = group; w.Leader = lead; w.Offset = offsets[Mathf.Min(i, offsets.Length - 1)];
            }
            if (pram != null && pramIdx >= 0) group[pramIdx].GetComponent<StreetWalker>().Pram = pram;
            return group;
        }

        /// <summary>Stand in a small circle around the spot, facing its middle.</summary>
        static Vector3[] Circle(Vector2 c, int count, float r, Vector2 dir)
        {
            var res = new Vector3[count];
            float a0 = Mathf.Atan2(dir.y, dir.x);
            for (int i = 0; i < count; i++)
            {
                float a = a0 + i * Mathf.PI * 2f / count + 0.4f;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!Free(p, 0.2f)) p = c + (p - c) * 0.35f;
                res[i] = V(p);
            }
            return res;
        }

        static float Face(Vector3 from, Vector2 c) => YawOf(new Vector2(c.x - from.x, c.y - from.z));

        static Transform MakePram(Vector3 pos, float yaw)
        {
            var mb = new MeshBuilder();
            var body = Mats.Colored(Pick(new[] { new Color(0.15f, 0.25f, 0.45f), new Color(0.2f, 0.2f, 0.22f), new Color(0.55f, 0.6f, 0.55f), new Color(0.6f, 0.3f, 0.35f) }), 0.2f);
            var frame = Mats.Anthracite;
            var tyre = Mats.Black;
            mb.Box(body, new Vector3(-0.27f, 0.42f, -0.4f), new Vector3(0.27f, 0.72f, 0.38f));        // basket
            mb.Box(body, new Vector3(-0.28f, 0.72f, -0.4f), new Vector3(0.28f, 0.98f, -0.05f));       // hood
            mb.Box(Mats.Colored(new Color(0.95f, 0.93f, 0.88f), 0.1f), new Vector3(-0.22f, 0.72f, -0.03f), new Vector3(0.22f, 0.76f, 0.3f));   // blanket
            mb.Box(frame, new Vector3(-0.25f, 0.2f, -0.45f), new Vector3(-0.22f, 0.45f, 0.42f));
            mb.Box(frame, new Vector3(0.22f, 0.2f, -0.45f), new Vector3(0.25f, 0.45f, 0.42f));
            mb.Box(frame, new Vector3(-0.24f, 0.72f, -0.62f), new Vector3(-0.21f, 1.0f, -0.4f));     // handle posts
            mb.Box(frame, new Vector3(0.21f, 0.72f, -0.62f), new Vector3(0.24f, 1.0f, -0.4f));
            mb.Box(frame, new Vector3(-0.26f, 0.98f, -0.66f), new Vector3(0.26f, 1.03f, -0.6f));     // handle bar
            foreach (var x in new[] { -0.3f, 0.26f })
                foreach (var z in new[] { -0.4f, 0.36f })
                    mb.Box(tyre, new Vector3(x, 0f, z - 0.1f), new Vector3(x + 0.04f, 0.2f, z + 0.1f));
            var go = mb.Build("Pram", root, false);
            go.isStatic = false;
            // the pram is modelled with its handle at -z: turn it so the handle faces the person pushing
            var holder = new GameObject("Pram holder").transform;
            holder.SetParent(root, false);
            go.transform.SetParent(holder, false);
            go.transform.localPosition = new Vector3(0, 0, 0.2f);
            holder.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return holder;
        }

        // ------------------------------------------------------------------------------------------- groups
        static bool MakeGroup(string street, Geom g, G kind, Breed breed, float frac, int side)
        {
            int budget = MaxPeople - People.Count;
            int size = kind switch
            {
                G.Family => 3, G.FamilyDog => 4, G.FamilyPram => 3, G.Teens => 3, G.Kids => 3, G.Elderly => 2, G.ElderlyDog => 2,
                G.Couple => 2, G.CoupleDog => 2, G.Neighbours => 2, G.PackingCar => 2, G.LostDog => 2, G.PramQuest => 2, G.Paule => 0, _ => 1,
            };
            if (size > budget) { kind = budget >= 1 ? G.Lone : kind; if (budget < 1) return false; }
            bool walking = kind == G.Family || kind == G.FamilyDog || kind == G.FamilyPram || kind == G.DogWalker || kind == G.TwoDogs
                || kind == G.Elderly || kind == G.ElderlyDog || kind == G.Couple || kind == G.CoupleDog;
            float extra = kind == G.Neighbours || kind == G.LostDog || kind == G.Teens ? 1.0f : 0f;
            var s = FindSpot(g, frac, side, walking ? (kind == G.DogWalker || kind == G.TwoDogs ? 13f : 9f) : 0f, extra);
            if (s == null && extra > 0) s = FindSpot(g, frac, side, 0f);
            if (s == null) { Debug.Log($"[street families] no free spot on {street} for {kind}"); return false; }
            anchors.Add(s.p);
            Vector3 at = V(s.p);
            float yaw = YawOf(s.dir);
            Color skinA = Pick(Skins), skinB = rng.NextDouble() < 0.6 ? skinA : Pick(Skins);
            var fam = new List<Npc>();
            Vector3 R(float x, float z) => at + Quaternion.Euler(0, yaw, 0) * new Vector3(x, 0, z);
            Vector3[] famOffsets = { Vector3.zero, new Vector3(0.75f, 0, 0), new Vector3(0.35f, 0, -1.0f), new Vector3(-0.1f, 0, 1.0f) };

            switch (kind)
            {
                case G.Family:
                case G.FamilyDog:
                case G.FamilyPram:
                {
                    bool momFirst = rng.NextDouble() < 0.5;
                    var a = AdultP(street, momFirst, skinA, at, yaw, talkIdx % 2 == 0, street + (kind == G.FamilyPram ? " · with the baby" : ""),
                        kind == G.FamilyPram ? "Shh, she's finally asleep. Ten minutes of peace. Please don't wake her." : null);
                    var b = AdultP(street, !momFirst, skinB, R(0.75f, 0), yaw, talkIdx % 3 == 0);
                    fam.Add(a); fam.Add(b);
                    int kids = kind == G.FamilyPram ? 1 : kind == G.FamilyDog ? 2 : 1 + (rng.NextDouble() < 0.25 && People.Count + 4 <= MaxPeople - 12 ? 1 : 0);
                    for (int i = 0; i < kids; i++)
                        fam.Add(KidP(street, rng.NextDouble() < 0.5, 3 + rng.Next(9), rng.NextDouble() < 0.5 ? skinA : skinB, R(0.35f, i == 0 ? -1f : 1f), yaw));
                    foreach (var m in fam) m.Title = m.Title + (m.Body.Look.Child ? "" : " · family");
                    Transform pram = null;
                    if (kind == G.FamilyPram)
                    {
                        pram = MakePram(at + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 0.78f), yaw);
                    }
                    if (kind == G.FamilyDog) DogFor(a, breed);
                    Walkers(fam, s, kind == G.FamilyPram ? 0.8f : 0.95f, famOffsets, pram, 0);
                    if (street == "Fischzug" && kind == G.FamilyDog)
                    {
                        var lead = a;
                        Vector2 road = s.toRoad, along = s.dir;
                        Shots.Add(("90_street_family_fischzug",
                            () => lead.transform.position + new Vector3(road.x, 0, road.y) * 5.5f + new Vector3(along.x, 0, along.y) * 2.5f + Vector3.up * 1.9f,
                            () => lead.transform.position + Vector3.up * 0.9f));
                    }
                    break;
                }
                case G.DogWalker:
                case G.TwoDogs:
                {
                    bool woman = rng.NextDouble() < 0.5;
                    var a = AdultP(street, woman, skinA, at, yaw, talkIdx % 2 == 0, street + " · walking the dog" + (kind == G.TwoDogs ? "s" : ""));
                    fam.Add(a);
                    DogFor(a, breed);
                    if (kind == G.TwoDogs) DogFor(a, Breed.Spitz);
                    Walkers(fam, s, 1.05f, famOffsets);
                    if (Shots.FindIndex(x => x.name == "90b_dog_walker") < 0)
                    {
                        var dog = Dogs[Dogs.Count - 1];
                        Vector2 road = s.toRoad, along = s.dir;
                        Shots.Add(("90b_dog_walker",
                            () => (a.transform.position + dog.transform.position) * 0.5f + new Vector3(road.x, 0, road.y) * 0.9f + new Vector3(along.x, 0, along.y) * 4.2f + Vector3.up * 1.6f,
                            () => (a.transform.position + dog.transform.position) * 0.5f + Vector3.up * 0.55f));
                    }
                    break;
                }
                case G.Elderly:
                case G.ElderlyDog:
                {
                    var a = SeniorP(street, true, at, yaw);
                    var b = SeniorP(street, false, R(0.7f, 0), yaw);
                    fam.Add(a); fam.Add(b);
                    if (kind == G.ElderlyDog) DogFor(b, breed);
                    Walkers(fam, s, 0.55f, new[] { Vector3.zero, new Vector3(0.7f, 0, 0) });
                    break;
                }
                case G.Couple:
                case G.CoupleDog:
                {
                    var a = AdultP(street, true, skinA, at, yaw, talkIdx % 2 == 0);
                    var b = AdultP(street, false, skinB, R(0.7f, 0), yaw, talkIdx % 2 == 0);
                    fam.Add(a); fam.Add(b);
                    if (kind == G.CoupleDog) DogFor(b, breed);
                    Walkers(fam, s, 0.9f, new[] { Vector3.zero, new Vector3(0.7f, 0, 0) });
                    break;
                }
                case G.Teens:
                {
                    int nt = teenGroups++ % 3 == 0 ? 3 : 2;
                    var pos = Circle(s.p, nt, 0.8f, s.dir);
                    for (int i = 0; i < nt && People.Count < MaxPeople; i++)
                        fam.Add(TeenP(street, i == 1, pos[i], Face(pos[i], s.p)));
                    break;
                }
                case G.Neighbours:
                {
                    var pos = Circle(s.p, 2, 0.6f, s.dir);
                    for (int i = 0; i < 2; i++)
                    {
                        string hello = street == "Ankerplatz" && i == 0
                            ? "The jetties here are full of boats, but most of them are locked. The owners took the keys with them to Ostkreuz. Ask at the Hafencafé, somebody might still be around."
                            : NeighbourHello[(talkIdx + i) % NeighbourHello.Length];
                        fam.Add(AdultP(street, i == 0, Pick(Skins), pos[i], Face(pos[i], s.p), i == 0, street + " · neighbour", hello));
                    }
                    break;
                }
                case G.Lone:
                {
                    bool woman = rng.NextDouble() < 0.5;
                    fam.Add(AdultP(street, woman, skinA, at, yaw, true, null, LoneHello[talkIdx % LoneHello.Length]));
                    break;
                }
                case G.Kids:
                {
                    // children playing tag on the pavement in front of their door
                    Vector2 c = s.p - s.toRoad * 0.6f;
                    float r = 0f;
                    foreach (var tr in new[] { 1.9f, 1.4f })
                    {
                        bool ok = true;
                        for (int k = 0; k < 10 && ok; k++)
                        {
                            float a = k * Mathf.PI / 5f;
                            if (!Free(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (tr + 0.35f), 0.15f)) ok = false;
                        }
                        if (ok) { r = tr; break; }
                    }
                    if (r == 0f) c = s.p;
                    int nk = kidGroups++ % 2 == 0 ? 3 : 2;
                    var pos = Circle(c, nk, Mathf.Max(r, 0.8f), s.dir);
                    for (int i = 0; i < nk && People.Count < MaxPeople; i++)
                        fam.Add(KidP(street, i != 1, 5 + rng.Next(6), Pick(Skins), pos[i], Face(pos[i], c), r > 0));
                    if (r > 0)
                    {
                        var game = fam[0].gameObject.AddComponent<KidsGame>();
                        game.Kids = new List<Npc>(fam);
                        game.Center = V(c);
                        game.Radius = r;
                        var circ = new List<Vector3>();
                        for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f; circ.Add(V(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 1.05f)); }
                        routes.Add(circ);
                        if (Shots.FindIndex(x => x.name == "90c_kids_playing") < 0)
                        {
                            Vector3 cc = V(c); Vector2 road = s.toRoad, along = s.dir;
                            Shots.Add(("90c_kids_playing", () => cc + new Vector3(road.x, 0, road.y) * 6.5f + new Vector3(along.x, 0, along.y) * 1.5f + Vector3.up * 1.7f, () => cc + Vector3.up * 0.7f));
                        }
                    }
                    break;
                }
                case G.PackingCar:
                    PackingCar(street, s, fam);
                    break;
                case G.LostDog:
                    LostDog(street, s, fam);
                    break;
                case G.PramQuest:
                    PramQuest(street, s, fam);
                    break;
                case G.Paule:
                {
                    var roam = RoamAround(s.p, 7f);
                    if (roam.Count < 3) return false;
                    Paule = Runaway(Breed.Beagle, "Paule", roam, new Color(0.62f, 0.4f, 0.2f));
                    break;
                }
            }
            return true;
        }

        // ------------------------------------------------------------------------------------------- the neighbour packing his car
        static void PackingCar(string street, Spot s, List<Npc> fam)
        {
            Vector2 n = -s.toRoad;    // from the road towards the houses
            bool placed = false;
            Vector2 carC = Vector2.zero;
            if (!s.foot)
                foreach (var sh in new[] { 0f, 5f, -5f, 10f, -10f })
                {
                    Vector2 c = s.p + s.dir * (sh + 2.4f) - n * (1.6f + 1.05f);   // the kerb lane, where cars park
                    var c3 = new Vector3(c.x, Ground(c) + 0.8f, c.y);
                    if (Physics.CheckBox(c3, new Vector3(1.0f, 0.65f, 2.3f), Quaternion.Euler(0, YawOf(s.dir), 0), ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (InBuilding(c, 1.0f)) continue;
                    carC = c; placed = true; break;
                }
            var colour = Pick(new[] { new Color(0.75f, 0.1f, 0.1f), new Color(0.85f, 0.85f, 0.85f), new Color(0.15f, 0.25f, 0.45f), new Color(0.3f, 0.32f, 0.33f), new Color(0.2f, 0.4f, 0.3f) });
            if (placed)
            {
                var mb = new MeshBuilder();
                var paint = Mats.Colored(colour, 0.6f);
                var glass = Mats.Colored(new Color(0.12f, 0.15f, 0.18f), 0.85f);
                mb.Box(paint, new Vector3(-0.9f, 0.3f, -2.15f), new Vector3(0.9f, 0.95f, 2.15f));
                mb.Box(glass, new Vector3(-0.84f, 0.95f, -1.35f), new Vector3(0.84f, 1.4f, 0.65f));
                mb.Box(paint, new Vector3(-0.85f, 1.4f, -1.4f), new Vector3(0.85f, 1.47f, 0.65f));
                mb.Box(paint, new Vector3(-0.8f, 1.55f, -2.35f), new Vector3(0.8f, 1.6f, -1.45f));   // the open tailgate
                mb.Box(Mats.Colored(new Color(0.9f, 0.85f, 0.7f), 0.3f), new Vector3(-0.7f, 0.75f, 2.12f), new Vector3(-0.4f, 0.88f, 2.17f));
                mb.Box(Mats.Colored(new Color(0.9f, 0.85f, 0.7f), 0.3f), new Vector3(0.4f, 0.75f, 2.12f), new Vector3(0.7f, 0.88f, 2.17f));
                mb.Box(Mats.Colored(new Color(0.15f, 0.15f, 0.17f), 0.2f), new Vector3(-0.55f, 0.95f, -2.05f), new Vector3(0.05f, 1.3f, -1.5f));   // suitcase in the boot
                mb.Box(Mats.Colored(new Color(0.65f, 0.48f, 0.3f), 0.05f), new Vector3(0.1f, 0.95f, -2.0f), new Vector3(0.6f, 1.25f, -1.55f));      // a moving box
                foreach (var x in new[] { -0.95f, 0.8f })
                    foreach (var z in new[] { -1.4f, 1.3f })
                        mb.Box(Mats.Black, new Vector3(x, 0f, z - 0.32f), new Vector3(x + 0.15f, 0.62f, z + 0.32f));
                var car = mb.Build("Packing car", root, true);
                car.isStatic = false;
                car.transform.SetPositionAndRotation(new Vector3(carC.x, Ground(carC), carC.y), Quaternion.Euler(0, YawOf(s.dir), 0));
            }
            // suitcases on the pavement
            var bags = new MeshBuilder();
            bags.Box(Mats.Colored(new Color(0.55f, 0.1f, 0.12f), 0.3f), new Vector3(-0.2f, 0f, -0.12f), new Vector3(0.2f, 0.62f, 0.12f));
            bags.Box(Mats.Colored(new Color(0.2f, 0.3f, 0.45f), 0.3f), new Vector3(0.3f, 0f, -0.15f), new Vector3(0.75f, 0.5f, 0.12f));
            bags.Box(Mats.Colored(new Color(0.65f, 0.48f, 0.3f), 0.05f), new Vector3(-0.75f, 0f, -0.25f), new Vector3(-0.3f, 0.4f, 0.25f));
            bags.Box(Mats.Colored(new Color(0.65f, 0.48f, 0.3f), 0.05f), new Vector3(-0.7f, 0.4f, -0.2f), new Vector3(-0.35f, 0.7f, 0.2f));
            var bg = bags.Build("Suitcases", root, false);
            bg.isStatic = false;
            Vector2 bp = s.p - s.dir * 0.2f - n * 0.4f;
            bg.transform.SetPositionAndRotation(new Vector3(bp.x, Ground(bp), bp.y), Quaternion.Euler(0, YawOf(s.dir), 0));

            Vector3 at = V(s.p + s.dir * 0.9f);
            var m = AdultP(street, false, Pick(Skins), at, YawOf(placed ? (carC - s.p) : s.dir), false, street + " · packing the car", null, false, "street_m3");
            string hello = L(m.Voice, placed ? "Can you hold this? No? Then tell me: will a car even get off Stralau today?" : "My brother is bringing his car. Any minute. He said any minute an hour ago.");
            m.Greeting = () => hello;
            string police = L(m.Voice, "Closed? Past the EDEKA? Then what am I packing for?! ...Twenty years of stuff in this car. Maybe the suitcase fits in a boat, ja?");
            string leave = L(m.Voice, "You're right. You're right. One more box. Then I go to the jetties. Okay. Two more boxes.");
            string why = L(m.Voice, "The photo albums. My mother's sewing machine. And the coffee machine, don't judge me.");
            m.Options.Add(new DialogueOption("The police have closed the road past the EDEKA.", () => police, null, null, true));
            m.Options.Add(new DialogueOption("What are you taking?", () => why, null, null, true));
            m.Options.Add(new DialogueOption("Leave it all. Get to the water.", () => leave, null, null, true));
            fam.Add(m);
            if (People.Count < MaxPeople)
            {
                var kid = KidP(street, true, 9, m.Body.Look.Skin, V(s.p - s.dir * 0.9f - n * 0.3f), YawOf(s.dir), false,
                    "Papa has been packing the car for an hour. I packed my bag in two minutes. It's only got my rabbit in it.");
                fam.Add(kid);
            }
        }

        // ------------------------------------------------------------------------------------------- side quests: runaway dogs
        static List<Vector3> RoamAround(Vector2 c, float r)
        {
            var pts = new List<Vector3>();
            if (Free(c, 0.4f)) pts.Add(V(c));
            for (int k = 0; k < 16 && pts.Count < 7; k++)
            {
                float a = k * Mathf.PI / 8f * 2.7f, rr = r * (0.4f + 0.6f * ((k * 37) % 10) / 10f);
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                if (Free(p, 0.4f)) pts.Add(V(p));
            }
            return pts;
        }

        static Dog Runaway(Breed breed, string name, List<Vector3> roam, Color? coat)
        {
            var d = Dog.Create(breed, name, roam[0], root, coat, new Color(0.85f, 0.1f, 0.12f));
            d.Roam = roam;
            d.PetLine = () => DogPet(d);
            Dogs.Add(d);
            return d;
        }

        static void LostDog(string street, Spot s, List<Npc> fam)
        {
            Vector3 at = V(s.p);
            var dad = AdultP(street, false, Pick(Skins), V(s.p + s.dir * 0.8f), YawOf(-s.dir), false, null, null, false, "street_m2");
            dad.Name = "Herr Nowak"; dad.Title = "Piotr Nowak, 41 · Fischzug · Lotte's father";
            var lotte = Lotte = KidP(street, true, 8, dad.Body.Look.Skin, at, YawOf(s.dir), false, null, false, "kid_2");
            lotte.Name = "Lotte"; lotte.Title = "Lotte Nowak, 8 · Fischzug · lost her dog";
            fam.Add(lotte); fam.Add(dad);

            string lHello = L("kid_2", "Have you seen Keks? He's small and white with brown ears and a red collar. He ran away when the sirens started!");
            string lHome = L("kid_2", "Keks is back! He's all wet and he smells like the Spree. I'm never letting go of his lead again. Never ever.");
            string lWhere = L("kid_2", "He always runs to the water playground by the Spree, where the ducks are. But Papa says we can't go back there.");
            string lPromise = L("kid_2", "Really? Pinky promise? He comes when you say his name. And he likes it when you scratch his ears.");
            string dHello = L("street_m2", "We can't go without the dog. She won't move. And honestly... neither will I. Keks is family.");
            string dHome = L("street_m2", "You found him. Thank you. Really. Listen: the THW ship at the Spree bend is still taking people. That's where we're going now. Go there too.");
            string dPlan = L("street_m2", "The THW ship, at the Spree bend. As soon as that silly dog is back. Ten minutes, I told Lotte. Then we go, dog or no dog. I don't know if I can do that to her.");
            lotte.Greeting = () => GM != null && GM.Is("keks_home") ? lHome : lHello;
            dad.Greeting = () => GM != null && GM.Is("keks_home") ? dHome : dHello;
            lotte.Options.Add(new DialogueOption("Where could he have gone?", () => lWhere, null, () => !GM.Is("keks_home"), true));
            lotte.Options.Add(new DialogueOption("I'll look for him.", () => lPromise, () => { GM.Flag("keks_search"); GM.Toast("Find Keks: small, white, brown ears, red collar. Lotte thinks he ran to the water playground by the Spree."); }, () => !GM.Is("keks_home") && !GM.Is("keks_search"), true));
            dad.Options.Add(new DialogueOption("Where will you go?", () => dPlan, null, () => !GM.Is("keks_home"), true));

            Vector2 road = s.toRoad, along = s.dir;
            Shots.Add(("90d_lost_dog_quest", () => lotte.transform.position + new Vector3(road.x, 0, road.y) * 3.2f - new Vector3(along.x, 0, along.y) * 1.2f + Vector3.up * 1.45f,
                () => lotte.transform.position + Vector3.up * 0.95f));
        }

        static void KeksRunaway()
        {
            if (Lotte == null) return;
            // Keks sniffs around the water playground by the Spree (Linden-Spielplatz / Wasserspielplatz)
            Vector2 target = new Vector2(-50f, 28f);
            List<Vector3> roam = null;
            for (int ring = 0; ring < 10 && (roam == null || roam.Count < 3); ring++)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    var c = target + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring * 3f;
                    if (!Free(c, 0.4f)) continue;
                    roam = RoamAround(c, 6f);
                    if (roam.Count >= 3) break;
                }
            if (roam == null || roam.Count < 3) { Debug.LogWarning("[street families] no place for Keks"); return; }
            Keks = Runaway(Breed.Terrier, "Keks", roam, null);
            Keks.ReturnTo = Lotte;
            Keks.RunawayPrompt = "Take Keks's collar";
            Keks.OnGrab = () => GM.Toast("Keks sniffs your hand and trots after you. The tag on his collar says: KEKS · Fischzug · Nowak.", 4.5f);
            Keks.OnReturned = () =>
            {
                GM.Flag("keks_home");
                GM.Toast("Lotte: \"KEKS!\" She hugs him so hard he squeaks. Her father mouths a silent thank you.", 4.5f);
                if (GM.Talking == Lotte) GM.EndDialogue();
            };
            PerStreet.TryGetValue("Caroline-Tübbecke-Ufer", out var v);
            PerStreet["Caroline-Tübbecke-Ufer"] = (v.people, v.dogs + 1, v.groups);
        }

        static void PramQuest(string street, Spot s, List<Npc> fam)
        {
            Vector3 at = V(s.p);
            var mum = Yilmaz = AdultP(street, true, Skins[3], at, YawOf(s.dir), false, null, null, false, "street_f2");
            mum.Name = "Frau Yilmaz"; mum.Title = "Derya Yilmaz, 34 · Palmkernzeile · her beagle ran off";
            MakePram(at + Quaternion.Euler(0, YawOf(s.dir), 0) * new Vector3(0, 0, 0.78f), YawOf(s.dir));
            var elif = KidP(street, true, 3, Skins[3], V(s.p - s.toRoad * 0.7f + s.dir * 0.3f), YawOf(s.dir) + 60f, false, null, false, "kid_3");
            elif.Name = "Elif"; elif.Title = "Elif Yilmaz, 3";
            fam.Add(mum); fam.Add(elif);

            string hello = L("street_f2", "Paule! PAULE! ...Sorry. Our beagle slipped his lead when the sirens went off. I can't run after him with the pram and this one.");
            string home = L("street_f2", "Paule, you bad, bad dog. Come here. ...Thank you. Here, a tip for you: old Frau Schulz in the new houses on Alt-Stralau, with the dachshund. She told me Jonas Krüger from her house has a boat. Ask her.");
            string where = L("street_f2", "Somewhere by the old Speicher, I think. He loves the smell over there. Beagles, they follow their nose and forget everything else.");
            string go = L("street_f2", "To the jetties, as soon as I have that dog. My husband is waiting for us there with his cousin's boat. I hope.");
            string eHello = L("kid_3", "Paule runned away. Paule is naughty.");
            string eHome = L("kid_3", "Paule is back! Paule, sit! ...He doesn't sit.");
            mum.Greeting = () => GM != null && GM.Is("paule_home") ? home : hello;
            elif.Greeting = () => GM != null && GM.Is("paule_home") ? eHome : eHello;
            mum.Options.Add(new DialogueOption("Where did he run to?", () => where, null, () => !GM.Is("paule_home"), true));
            string bring = L("street_f2", "Would you? He's brown and white, with long ears. He comes for anything that smells like food.");
            string little = L("kid_3", "I'm three. Paule is four. He's older but I'm bigger.");
            mum.Options.Add(new DialogueOption("I'll bring him back.", () => bring,
                () => { GM.Flag("paule_search"); GM.Toast("Find Paule: a beagle, brown and white, somewhere around Am Speicher."); }, () => !GM.Is("paule_home") && !GM.Is("paule_search"), true));
            mum.Options.Add(new DialogueOption("Where will you go?", () => go, null, null, true));
            elif.Options.Add(new DialogueOption("Hello, Elif.", () => little, null, null, true));
        }

        /// <summary>Called once everybody exists: Paule belongs to Frau Yilmaz.</summary>
        static void LinkPaule()
        {
            if (Paule == null || Yilmaz == null) return;
            Paule.ReturnTo = Yilmaz;
            Paule.RunawayPrompt = "Take Paule's collar";
            Paule.OnGrab = () => GM.Toast("Paule stops sniffing for a second, decides you smell of sausage, and follows you.", 4f);
            Paule.OnReturned = () =>
            {
                GM.Flag("paule_home");
                GM.Toast("Paule jumps up at the pram. Elif squeals. Frau Yilmaz ties his lead to the handle, twice.", 4.5f);
                if (GM.Talking == Yilmaz) GM.EndDialogue();
            };
        }

        // ================================================================================================ checks and voice lines
        /// <summary>People, dogs and walking routes past the police cordon (should be none).</summary>
        public static int BeyondCordon()
        {
            int n = 0;
            foreach (var p in People) if (p != null && Cordon.Beyond(p.transform.position)) n++;
            foreach (var d in Dogs) if (d != null && Cordon.Beyond(d.transform.position)) n++;
            foreach (var r in routes) foreach (var q in r) if (Cordon.Beyond(q)) { n++; break; }
            return n;
        }

        /// <summary>People without a greeting, options, a known voice or the talk prompt, and dogs you can't pet.</summary>
        public static int NotTalkable()
        {
            int n = 0;
            foreach (var p in People)
            {
                if (p == null) { n++; continue; }
                bool ok = p.GetComponent<Interactable>() != null && !string.IsNullOrEmpty(p.Greeting?.Invoke()) && p.Options.Count > 0 && VoiceKeys.Contains(p.Voice);
                if (!ok) n++;
            }
            foreach (var d in Dogs) if (d == null || d.GetComponent<Interactable>() == null) n++;
            return n;
        }

        public static void WantVoiceLines()
        {
            foreach (var (v, t) in lines) Audio.Voice.Want(v, t);
        }
    }
}
