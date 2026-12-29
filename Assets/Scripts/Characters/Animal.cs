using System.Collections.Generic;
using Stralau.Gameplay;
using Stralau.World;
using UnityEngine;

namespace Stralau.Characters
{
    public enum Species { Dachshund, Retriever, Fox, Beaver, Duck, Swan, Gull }

    /// <summary>Dogs, foxes, beavers, ducks, swans and gulls built from primitives, each with a tiny behaviour.</summary>
    public class Animal : MonoBehaviour
    {
        public static WorldBuilder World;
        public static readonly List<Animal> All = new List<Animal>();

        public Species Kind;
        public string Name;
        public Npc Owner;
        public Vector3 Home;
        public bool Boarded;
        Transform tail, legs, wingL, wingR, head;
        readonly List<Transform> legList = new List<Transform>();
        Vector3 target, lastPos;
        float timer, phase, diveUntil, radius, height, angle;
        bool fleeing;

        static Transform P(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Vector3? euler = null, float gloss = 0.15f)
        {
            var go = new GameObject("part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.AddComponent<MeshFilter>().sharedMesh = PrimitiveMesh(t);
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats.Colored(c, gloss);
            return go.transform;
        }

        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
        static Mesh PrimitiveMesh(PrimitiveType t)
        {
            if (meshes.TryGetValue(t, out var m) && m != null) return m;
            var go = GameObject.CreatePrimitive(t);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(go);
            return meshes[t] = m;
        }

        static Transform Pivot(Transform parent, Vector3 pos)
        {
            var t = new GameObject("pivot").transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        public static Animal Create(Species kind, Vector3 pos, Transform parent, string name = null)
        {
            var go = new GameObject(name ?? kind.ToString());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var a = go.AddComponent<Animal>();
            a.Kind = kind;
            a.Name = name ?? kind.ToString();
            a.Home = pos;
            a.target = pos;
            a.lastPos = pos;
            a.Build();
            All.Add(a);
            if (kind == Species.Dachshund || kind == Species.Retriever)
            {
                var col = go.AddComponent<CapsuleCollider>();
                col.isTrigger = true; col.radius = 0.35f; col.height = 0.8f; col.center = new Vector3(0, 0.35f, 0);
                var it = go.AddComponent<Interactable>();
                it.Prompt = () => a.Boarded ? "" : $"Pet {a.Name}";
                it.OnUse = () =>
                {
                    var gm = GameManager.I;
                    gm.Toast(kind == Species.Dachshund ? $"{a.Name} wags his whole back end." : $"{a.Name} leans against your legs, tail going like a propeller.");
                };
            }
            return a;
        }

        void OnDestroy() => All.Remove(this);

        void Build()
        {
            var t = transform;
            switch (Kind)
            {
                case Species.Dachshund:
                case Species.Retriever:
                {
                    bool dachs = Kind == Species.Dachshund;
                    Color fur = dachs ? new Color(0.12f, 0.08f, 0.06f) : new Color(0.86f, 0.64f, 0.34f);
                    Color tan = dachs ? new Color(0.6f, 0.35f, 0.15f) : fur * 1.05f;
                    float len = dachs ? 0.62f : 0.75f, legH = dachs ? 0.12f : 0.38f, w = dachs ? 0.2f : 0.28f;
                    float by = legH + w * 0.5f;
                    P(t, PrimitiveType.Capsule, new Vector3(0, by, 0), new Vector3(w, len * 0.5f, w * 1.1f), fur, new Vector3(90, 0, 0));
                    head = Pivot(t, new Vector3(0, by + w * 0.5f, len * 0.5f));
                    P(head, PrimitiveType.Sphere, new Vector3(0, 0.05f, 0.05f), new Vector3(w * 0.9f, w * 0.9f, w), fur);
                    P(head, PrimitiveType.Cube, new Vector3(0, 0.0f, 0.17f), new Vector3(w * 0.5f, w * 0.45f, 0.18f), tan);
                    P(head, PrimitiveType.Sphere, new Vector3(0, 0.02f, 0.26f), new Vector3(0.05f, 0.04f, 0.04f), Color.black);
                    P(head, PrimitiveType.Cube, new Vector3(-w * 0.5f, 0.0f, 0.03f), new Vector3(0.04f, 0.14f, 0.09f), fur * 0.85f);
                    P(head, PrimitiveType.Cube, new Vector3(w * 0.5f, 0.0f, 0.03f), new Vector3(0.04f, 0.14f, 0.09f), fur * 0.85f);
                    P(head, PrimitiveType.Sphere, new Vector3(-0.045f, 0.09f, 0.13f), Vector3.one * 0.03f, Color.black);
                    P(head, PrimitiveType.Sphere, new Vector3(0.045f, 0.09f, 0.13f), Vector3.one * 0.03f, Color.black);
                    foreach (var lp in new[] { new Vector3(-w * 0.3f, legH, len * 0.35f), new Vector3(w * 0.3f, legH, len * 0.35f), new Vector3(-w * 0.3f, legH, -len * 0.35f), new Vector3(w * 0.3f, legH, -len * 0.35f) })
                    {
                        var leg = Pivot(t, lp);
                        P(leg, PrimitiveType.Cube, new Vector3(0, -legH * 0.5f, 0), new Vector3(0.06f, legH, 0.07f), dachs ? tan : fur);
                        legList.Add(leg);
                    }
                    tail = Pivot(t, new Vector3(0, by + 0.05f, -len * 0.5f));
                    P(tail, PrimitiveType.Capsule, new Vector3(0, 0.08f, -0.08f), new Vector3(0.05f, 0.12f, 0.05f), fur, new Vector3(-50, 0, 0));
                    break;
                }
                case Species.Fox:
                {
                    Color fur = new Color(0.85f, 0.4f, 0.12f), white = new Color(0.95f, 0.93f, 0.9f);
                    P(t, PrimitiveType.Capsule, new Vector3(0, 0.36f, 0), new Vector3(0.2f, 0.32f, 0.22f), fur, new Vector3(90, 0, 0));
                    head = Pivot(t, new Vector3(0, 0.46f, 0.32f));
                    P(head, PrimitiveType.Sphere, new Vector3(0, 0, 0), new Vector3(0.17f, 0.16f, 0.17f), fur);
                    P(head, PrimitiveType.Cube, new Vector3(0, -0.03f, 0.12f), new Vector3(0.07f, 0.06f, 0.14f), white);
                    P(head, PrimitiveType.Sphere, new Vector3(0, -0.02f, 0.2f), Vector3.one * 0.035f, Color.black);
                    P(head, PrimitiveType.Cube, new Vector3(-0.055f, 0.1f, -0.01f), new Vector3(0.05f, 0.09f, 0.02f), fur, new Vector3(0, 0, 15));
                    P(head, PrimitiveType.Cube, new Vector3(0.055f, 0.1f, -0.01f), new Vector3(0.05f, 0.09f, 0.02f), fur, new Vector3(0, 0, -15));
                    foreach (var lp in new[] { new Vector3(-0.06f, 0.3f, 0.18f), new Vector3(0.06f, 0.3f, 0.18f), new Vector3(-0.06f, 0.3f, -0.18f), new Vector3(0.06f, 0.3f, -0.18f) })
                    {
                        var leg = Pivot(t, lp);
                        P(leg, PrimitiveType.Cube, new Vector3(0, -0.15f, 0), new Vector3(0.045f, 0.3f, 0.05f), new Color(0.15f, 0.1f, 0.08f));
                        legList.Add(leg);
                    }
                    tail = Pivot(t, new Vector3(0, 0.38f, -0.3f));
                    P(tail, PrimitiveType.Capsule, new Vector3(0, -0.02f, -0.18f), new Vector3(0.1f, 0.2f, 0.1f), fur, new Vector3(-75, 0, 0));
                    P(tail, PrimitiveType.Sphere, new Vector3(0, -0.06f, -0.37f), Vector3.one * 0.08f, white);
                    break;
                }
                case Species.Beaver:
                {
                    Color fur = new Color(0.32f, 0.2f, 0.12f);
                    P(t, PrimitiveType.Sphere, new Vector3(0, 0.1f, 0), new Vector3(0.32f, 0.26f, 0.55f), fur);
                    head = Pivot(t, new Vector3(0, 0.15f, 0.28f));
                    P(head, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.18f, 0.16f, 0.2f), fur);
                    P(head, PrimitiveType.Cube, new Vector3(0, -0.04f, 0.1f), new Vector3(0.05f, 0.04f, 0.02f), new Color(0.9f, 0.6f, 0.2f));
                    tail = Pivot(t, new Vector3(0, 0.05f, -0.28f));
                    P(tail, PrimitiveType.Cube, new Vector3(0, 0, -0.14f), new Vector3(0.16f, 0.03f, 0.28f), new Color(0.15f, 0.13f, 0.12f), null, 0.5f);
                    break;
                }
                case Species.Duck:
                case Species.Swan:
                {
                    bool swan = Kind == Species.Swan;
                    float s = swan ? 1.9f : 1f;
                    Color body = swan ? new Color(0.96f, 0.96f, 0.94f) : new Color(0.45f, 0.36f, 0.26f);
                    P(t, PrimitiveType.Sphere, new Vector3(0, 0.06f * s, 0), new Vector3(0.18f, 0.14f, 0.3f) * s, body);
                    head = Pivot(t, new Vector3(0, 0.1f * s, 0.12f * s));
                    if (swan)
                    {
                        P(head, PrimitiveType.Capsule, new Vector3(0, 0.22f, 0.04f), new Vector3(0.07f, 0.2f, 0.07f), body, new Vector3(-10, 0, 0));
                        P(head, PrimitiveType.Sphere, new Vector3(0, 0.42f, 0.08f), new Vector3(0.1f, 0.09f, 0.14f), body);
                        P(head, PrimitiveType.Cube, new Vector3(0, 0.41f, 0.18f), new Vector3(0.05f, 0.04f, 0.1f), new Color(0.95f, 0.45f, 0.1f));
                    }
                    else
                    {
                        P(head, PrimitiveType.Sphere, new Vector3(0, 0.08f, 0.04f), new Vector3(0.1f, 0.1f, 0.12f), new Color(0.1f, 0.4f, 0.2f), null, 0.6f);
                        P(head, PrimitiveType.Cube, new Vector3(0, 0.07f, 0.12f), new Vector3(0.05f, 0.025f, 0.07f), new Color(0.95f, 0.8f, 0.15f));
                    }
                    break;
                }
                case Species.Gull:
                {
                    Color white = new Color(0.96f, 0.96f, 0.96f), grey = new Color(0.6f, 0.63f, 0.66f);
                    P(t, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.12f, 0.2f, 0.12f), white, new Vector3(90, 0, 0));
                    P(t, PrimitiveType.Cube, new Vector3(0, 0.02f, 0.25f), new Vector3(0.03f, 0.03f, 0.08f), new Color(0.95f, 0.8f, 0.2f));
                    wingL = Pivot(t, new Vector3(-0.05f, 0.03f, 0));
                    wingR = Pivot(t, new Vector3(0.05f, 0.03f, 0));
                    P(wingL, PrimitiveType.Cube, new Vector3(-0.3f, 0, 0), new Vector3(0.6f, 0.02f, 0.18f), grey);
                    P(wingR, PrimitiveType.Cube, new Vector3(0.3f, 0, 0), new Vector3(0.6f, 0.02f, 0.18f), grey);
                    break;
                }
            }
            foreach (var mr in GetComponentsInChildren<MeshRenderer>())
                mr.shadowCastingMode = Kind == Species.Gull ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            phase = Random.value * 10f;
            radius = Random.Range(18f, 40f);
            height = Random.Range(12f, 26f);
            angle = Random.value * 360f;
        }

        public void BoardNear(Transform boat, Vector3 local)
        {
            Boarded = true;
            transform.SetParent(boat, true);
            transform.localPosition = local;
            transform.localRotation = Quaternion.identity;
        }

        void Update()
        {
            if (Boarded) { Wag(8f); return; }
            var gm = GameManager.I;
            float dt = Time.deltaTime;
            phase += dt;
            Vector3 p = transform.position;
            Vector3 pp = gm != null && gm.Player != null ? gm.Player.transform.position : new Vector3(9999, 0, 9999);
            float water = gm != null && gm.Flood != null ? gm.Flood.LevelAt(p) : 0f;

            switch (Kind)
            {
                case Species.Dachshund:
                case Species.Retriever:
                {
                    if (Owner == null) break;
                    Transform o = Owner.transform;
                    Vector3 want = o.position + o.right * 0.7f - o.forward * 0.4f;
                    Vector3 to = want - p;
                    float d = to.magnitude;
                    if (d > 12f) { transform.position = want; break; }
                    float spd = Mathf.Clamp(d * 3f, 0, 7f);
                    if (d > 0.15f) transform.position = Vector3.MoveTowards(p, want, spd * dt);
                    Vector3 flat = new Vector3(to.x, 0, to.z);
                    Vector3 face = flat.sqrMagnitude > 0.04f ? flat : new Vector3(pp.x - p.x, 0, pp.z - p.z);
                    if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), 6f * dt);
                    // dog paddles in deep water
                    if (water > transform.position.y + 0.25f) transform.position = new Vector3(transform.position.x, water - 0.25f, transform.position.z);
                    Walk(spd);
                    Wag((pp - p).sqrMagnitude < 9f ? 14f : 6f);
                    break;
                }
                case Species.Fox:
                {
                    float dp = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(pp.x, pp.z));
                    if (dp < 9f && Mathf.Abs(pp.y - p.y) < 4f)
                    {
                        Vector3 away = p - pp; away.y = 0;
                        target = p + away.normalized * 12f;
                        fleeing = true;
                    }
                    else if ((new Vector3(target.x, p.y, target.z) - p).sqrMagnitude < 0.3f || timer < 0)
                    {
                        Vector2 r = Random.insideUnitCircle * 14f;
                        target = Home + new Vector3(r.x, 0, r.y);
                        timer = Random.Range(4f, 9f);
                        fleeing = false;
                    }
                    timer -= dt;
                    float spd = fleeing ? 7.5f : 1.2f;
                    Vector3 next = Vector3.MoveTowards(new Vector3(p.x, 0, p.z), new Vector3(target.x, 0, target.z), spd * dt);
                    float g = World != null ? World.GroundAt(next.x, next.z) + Stralau.World.Sidewalks.Lift(new Vector2(next.x, next.z)) : p.y;
                    if (g < Site.GroundY - 0.6f || g < water) { target = Home; next = new Vector3(p.x, 0, p.z); g = p.y; }
                    transform.position = new Vector3(next.x, g, next.z);
                    Vector3 dir = target - p; dir.y = 0;
                    if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8f * dt);
                    Walk(spd);
                    if (tail) tail.localRotation = Quaternion.Euler(Mathf.Sin(phase * 3f) * 5f, 0, 0);
                    break;
                }
                case Species.Beaver:
                {
                    float dp = Vector3.Distance(p, pp);
                    if (dp < 7f && diveUntil < Time.time) { diveUntil = Time.time + 6f; if (gm) Audio.Sfx.Play(Audio.Sfx.Splash, p, 0.5f); }
                    else if (Random.value < dt / 18f && diveUntil < Time.time) diveUntil = Time.time + 4f;
                    angle += dt * 8f;
                    Vector3 pos = Home + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * 6f, 0, Mathf.Sin(angle * 2f * Mathf.Deg2Rad) * 1.5f);
                    bool diving = Time.time < diveUntil;
                    pos.y = Mathf.Lerp(p.y, diving ? water - 1.2f : water - 0.12f, 3f * dt);
                    Vector3 dir = pos - p; dir.y = 0;
                    transform.position = pos;
                    if (dir.sqrMagnitude > 1e-5f) transform.rotation = Quaternion.LookRotation(dir);
                    if (tail) tail.localRotation = Quaternion.Euler(Mathf.Sin(phase * 4f) * 10f, 0, 0);
                    break;
                }
                case Species.Duck:
                case Species.Swan:
                {
                    float r = Kind == Species.Swan ? 5f : 3f;
                    float sp = Kind == Species.Swan ? 3f : 6f;
                    angle += dt * sp;
                    if (Vector3.Distance(p, pp) < 5f) angle += dt * sp * 3f;
                    var pos = Home + new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad) * r, 0, Mathf.Sin(angle * Mathf.Deg2Rad) * r);
                    pos.y = water + Mathf.Sin(phase * 1.7f) * 0.02f;
                    Vector3 dir = pos - p; dir.y = 0;
                    transform.position = pos;
                    if (dir.sqrMagnitude > 1e-5f) transform.rotation = Quaternion.LookRotation(dir);
                    if (head) head.localRotation = Quaternion.Euler(Mathf.Max(0, Mathf.Sin(phase * 0.7f) * 50f - 30f), 0, 0);
                    break;
                }
                case Species.Gull:
                {
                    angle += dt * (360f / (radius * 0.6f));
                    float a = angle * Mathf.Deg2Rad;
                    var pos = Home + new Vector3(Mathf.Cos(a) * radius, height + Mathf.Sin(phase * 0.5f) * 2f, Mathf.Sin(a) * radius);
                    Vector3 dir = pos - p;
                    transform.position = pos;
                    if (dir.sqrMagnitude > 1e-5f) transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, 18f);
                    float flap = Mathf.Sin(phase * 7f) * 30f * (Mathf.Sin(phase * 0.6f) > 0 ? 1 : 0.15f);
                    wingL.localRotation = Quaternion.Euler(0, 0, -flap);
                    wingR.localRotation = Quaternion.Euler(0, 0, flap);
                    break;
                }
            }
            lastPos = p;
        }

        void Walk(float speed)
        {
            float a = speed > 0.1f ? Mathf.Sin(phase * (6f + speed * 2f)) * Mathf.Clamp(speed * 15f, 0, 40f) : 0f;
            for (int i = 0; i < legList.Count; i++)
                legList[i].localRotation = Quaternion.Euler((i == 0 || i == 3) ? a : -a, 0, 0);
        }

        void Wag(float rate)
        {
            if (tail) tail.localRotation = Quaternion.Euler(0, Mathf.Sin(phase * rate) * 35f, 0);
            phase += Time.deltaTime;
        }
    }
}
