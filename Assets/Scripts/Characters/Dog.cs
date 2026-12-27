using System;
using System.Collections.Generic;
using Stralau.Gameplay;
using Stralau.World;
using UnityEngine;

namespace Stralau.Characters
{
    public enum Breed { Dachshund, Labrador, Retriever, Poodle, Husky, Pug, Shepherd, Terrier, Beagle, Dalmatian, Spitz, Bulldog }

    /// <summary>
    /// A low-poly street dog built from primitives: body, chest, head with muzzle and ears, four legs, a tail and
    /// a collar, in several breeds, sizes and coats. It walks on a leash beside its owner (a thin strap from the
    /// owner's hand to the collar), sniffs around while the owner stands, barks now and then, and can be petted.
    /// A runaway dog roams around a few points until you take its collar; then it follows you until it sees its
    /// owner again (<see cref="ReturnTo"/>, <see cref="OnReturned"/>).
    /// </summary>
    public class Dog : MonoBehaviour
    {
        public static readonly List<Dog> All = new List<Dog>();

        public string Name;
        public Breed Breed;
        public bool Small;
        /// <summary>The person holding the leash (null: no leash).</summary>
        public Humanoid Owner;
        public Npc OwnerNpc;
        /// <summary>Followed without a leash (the player bringing a runaway home).</summary>
        public Transform Follow;
        /// <summary>Runaway: wanders between these points until somebody takes its collar.</summary>
        public List<Vector3> Roam;
        /// <summary>Brought within a few metres of this person, the runaway is home again.</summary>
        public Npc ReturnTo;
        public Action OnReturned;
        public Func<string> PetLine;
        public string RunawayPrompt;
        public Action OnGrab;
        public bool Home => Roam == null;

        Transform head, tail, leash;
        readonly List<Transform> legs = new List<Transform>();
        float phase, wagRate = 6f, barkTimer, barkJerk, sniffTimer, side = 1f, collarH, len, speed;
        Vector3 sniff, roamTarget;
        int roamIndex;

        // -------------------------------------------------------------------------------------------- model
        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
        static Mesh MeshOf(PrimitiveType t)
        {
            if (meshes.TryGetValue(t, out var m) && m != null) return m;
            var go = GameObject.CreatePrimitive(t);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(go);
            return meshes[t] = m;
        }

        static Transform P(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Vector3? euler = null, bool shadow = false, float gloss = 0.12f)
        {
            var go = new GameObject("part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.AddComponent<MeshFilter>().sharedMesh = MeshOf(t);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Colored(c, gloss);
            mr.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        static Transform Pivot(Transform parent, Vector3 pos)
        {
            var t = new GameObject("pivot").transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>Breed proportions: body length, leg height, body width, muzzle length; ears 0 floppy / 1 pointed / 2 small folded; tail 0 straight / 1 curled / 2 stub.</summary>
        struct Spec { public float L, H, W, M; public int ears, tail; public Color coat, second; public bool spots, patches; }

        static Spec SpecOf(Breed b, Color? coat)
        {
            Spec s = b switch
            {
                Breed.Dachshund => new Spec { L = 0.56f, H = 0.11f, W = 0.17f, M = 0.13f, ears = 0, tail = 0, coat = new Color(0.12f, 0.08f, 0.06f), second = new Color(0.6f, 0.35f, 0.15f) },
                Breed.Labrador => new Spec { L = 0.72f, H = 0.36f, W = 0.26f, M = 0.13f, ears = 0, tail = 0, coat = new Color(0.9f, 0.75f, 0.5f), second = new Color(0.85f, 0.7f, 0.46f) },
                Breed.Retriever => new Spec { L = 0.74f, H = 0.38f, W = 0.27f, M = 0.13f, ears = 0, tail = 0, coat = new Color(0.82f, 0.56f, 0.26f), second = new Color(0.9f, 0.66f, 0.34f) },
                Breed.Poodle => new Spec { L = 0.42f, H = 0.3f, W = 0.2f, M = 0.1f, ears = 0, tail = 2, coat = new Color(0.93f, 0.9f, 0.84f), second = new Color(0.93f, 0.9f, 0.84f) },
                Breed.Husky => new Spec { L = 0.68f, H = 0.38f, W = 0.25f, M = 0.12f, ears = 1, tail = 1, coat = new Color(0.45f, 0.46f, 0.5f), second = new Color(0.95f, 0.95f, 0.95f) },
                Breed.Pug => new Spec { L = 0.32f, H = 0.14f, W = 0.21f, M = 0.035f, ears = 2, tail = 1, coat = new Color(0.86f, 0.74f, 0.55f), second = new Color(0.12f, 0.1f, 0.09f) },
                Breed.Shepherd => new Spec { L = 0.76f, H = 0.42f, W = 0.26f, M = 0.15f, ears = 1, tail = 0, coat = new Color(0.68f, 0.45f, 0.22f), second = new Color(0.1f, 0.08f, 0.07f), patches = true },
                Breed.Terrier => new Spec { L = 0.38f, H = 0.18f, W = 0.15f, M = 0.09f, ears = 2, tail = 2, coat = new Color(0.95f, 0.94f, 0.9f), second = new Color(0.55f, 0.33f, 0.15f), patches = true },
                Breed.Beagle => new Spec { L = 0.48f, H = 0.25f, W = 0.19f, M = 0.11f, ears = 0, tail = 0, coat = new Color(0.62f, 0.4f, 0.2f), second = new Color(0.96f, 0.95f, 0.92f), patches = true },
                Breed.Dalmatian => new Spec { L = 0.68f, H = 0.42f, W = 0.22f, M = 0.13f, ears = 0, tail = 0, coat = new Color(0.96f, 0.96f, 0.94f), second = new Color(0.07f, 0.07f, 0.07f), spots = true },
                Breed.Spitz => new Spec { L = 0.26f, H = 0.11f, W = 0.21f, M = 0.05f, ears = 1, tail = 1, coat = new Color(0.9f, 0.55f, 0.2f), second = new Color(0.95f, 0.75f, 0.45f) },
                _ => new Spec { L = 0.32f, H = 0.15f, W = 0.22f, M = 0.04f, ears = 1, tail = 2, coat = new Color(0.25f, 0.22f, 0.2f), second = new Color(0.9f, 0.88f, 0.84f) },   // French bulldog
            };
            if (coat.HasValue) s.coat = coat.Value;
            return s;
        }

        public static Dog Create(Breed breed, string name, Vector3 pos, Transform parent, Color? coat = null, Color? collar = null)
        {
            var go = new GameObject("Dog " + name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var d = go.AddComponent<Dog>();
            d.Name = name;
            d.Breed = breed;
            var s = SpecOf(breed, coat);
            d.Small = s.H < 0.2f;
            d.Build(s, collar ?? new Color(0.8f, 0.12f, 0.1f));
            d.phase = UnityEngine.Random.value * 10f;
            d.barkTimer = UnityEngine.Random.Range(4f, 20f);
            d.side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            All.Add(d);

            var col = go.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.direction = 2;
            col.radius = Mathf.Max(0.22f, s.H * 0.5f + s.W * 0.5f);
            col.height = s.L + s.M + 0.4f;
            col.center = new Vector3(0, s.H + s.W * 0.5f, 0.05f);
            var it = go.AddComponent<Interactable>();
            it.Prompt = () => d.Follow != null ? "" : !d.Home ? (d.RunawayPrompt ?? $"Take {d.Name}'s collar") : $"Pet {d.Name}";
            it.OnUse = d.Use;
            return d;
        }

        void Build(Spec s, Color collarC)
        {
            var t = transform;
            len = s.L;
            float by = s.H + s.W * 0.5f;            // body centre height
            collarH = by + s.W * 0.35f;
            bool fluffy = Breed == Breed.Poodle || Breed == Breed.Spitz || Breed == Breed.Husky;
            float fw = fluffy ? 1.18f : 1f;
            // body and chest
            P(t, PrimitiveType.Capsule, new Vector3(0, by, 0), new Vector3(s.W * fw, s.L * 0.5f, s.W * 1.05f * fw), s.coat, new Vector3(90, 0, 0), true);
            P(t, PrimitiveType.Sphere, new Vector3(0, by + 0.01f, s.L * 0.3f), new Vector3(s.W * 1.08f * fw, s.W * 1.15f * fw, s.W * 1.0f), Breed == Breed.Husky || Breed == Breed.Beagle || Breed == Breed.Terrier ? s.second : s.coat);
            if (Breed == Breed.Shepherd)   // black saddle
                P(t, PrimitiveType.Capsule, new Vector3(0, by + s.W * 0.18f, -0.04f), new Vector3(s.W * 0.92f, s.L * 0.32f, s.W * 0.85f), s.second, new Vector3(90, 0, 0));
            if (s.patches && Breed != Breed.Shepherd)
            {
                P(t, PrimitiveType.Sphere, new Vector3(s.W * 0.18f, by + s.W * 0.22f, -s.L * 0.12f), new Vector3(s.W * 0.75f, s.W * 0.7f, s.L * 0.42f), Breed == Breed.Beagle ? new Color(0.1f, 0.08f, 0.07f) : s.second);
                if (Breed == Breed.Terrier) P(t, PrimitiveType.Sphere, new Vector3(-s.W * 0.2f, by + s.W * 0.1f, s.L * 0.12f), new Vector3(s.W * 0.6f, s.W * 0.6f, s.L * 0.3f), s.second);
            }
            if (s.spots)
            {
                var rng = new System.Random(Name.GetHashCode());
                for (int i = 0; i < 9; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, z = ((float)rng.NextDouble() - 0.5f) * s.L * 0.8f;
                    var p = new Vector3(Mathf.Cos(a) * s.W * 0.48f, by + Mathf.Abs(Mathf.Sin(a)) * s.W * 0.48f, z);
                    P(t, PrimitiveType.Sphere, p, Vector3.one * 0.055f, s.second);
                }
            }

            // head with muzzle, nose, eyes and ears
            float hs = Mathf.Max(s.W * 0.92f, 0.13f);
            if (Breed == Breed.Pug || Breed == Breed.Bulldog) hs = s.W * 1.02f;
            head = Pivot(t, new Vector3(0, by + s.W * 0.5f, s.L * 0.5f + 0.02f));
            P(head, PrimitiveType.Sphere, new Vector3(0, 0.03f, 0.04f), new Vector3(hs, hs * 0.95f, hs), s.coat, null, true);
            Color muzzleC = Breed == Breed.Pug ? s.second : Breed == Breed.Husky || Breed == Breed.Beagle || Breed == Breed.Terrier || Breed == Breed.Bulldog ? s.second : Breed == Breed.Dachshund ? s.second : s.coat * 0.97f;
            float mz = 0.04f + hs * 0.45f + s.M * 0.5f;
            P(head, PrimitiveType.Cube, new Vector3(0, -0.01f, mz), new Vector3(hs * 0.5f, hs * 0.45f, s.M + 0.03f), muzzleC);
            P(head, PrimitiveType.Sphere, new Vector3(0, 0.01f, mz + s.M * 0.5f + 0.015f), new Vector3(0.045f, 0.035f, 0.035f), Color.black, null, false, 0.6f);
            foreach (var sx in new[] { -1f, 1f })
                P(head, PrimitiveType.Sphere, new Vector3(sx * hs * 0.24f, hs * 0.2f, 0.04f + hs * 0.4f), Vector3.one * 0.028f, new Color(0.05f, 0.04f, 0.03f), null, false, 0.7f);
            foreach (var sx in new[] { -1f, 1f })
            {
                if (s.ears == 0)
                {
                    float el = Breed == Breed.Beagle || Breed == Breed.Dachshund ? 0.17f : Breed == Breed.Poodle ? 0.15f : 0.13f;
                    P(head, PrimitiveType.Cube, new Vector3(sx * hs * 0.5f, -el * 0.25f + 0.04f, 0.02f), new Vector3(0.035f, el, el * 0.6f), Breed == Breed.Dalmatian || Breed == Breed.Beagle ? new Color(0.45f, 0.28f, 0.14f) * (Breed == Breed.Dalmatian ? 0.25f : 1f) : s.coat * 0.85f, new Vector3(0, 0, sx * 8f));
                }
                else if (s.ears == 1)
                {
                    float el = Breed == Breed.Bulldog ? 0.1f : Breed == Breed.Spitz ? 0.07f : 0.12f;
                    P(head, PrimitiveType.Cube, new Vector3(sx * hs * 0.27f, hs * 0.48f + el * 0.4f, 0.0f), new Vector3(el * 0.6f, el, 0.03f), s.coat * 0.9f, new Vector3(0, 0, -sx * 14f));
                }
                else
                    P(head, PrimitiveType.Cube, new Vector3(sx * hs * 0.38f, hs * 0.38f, 0.04f), new Vector3(0.06f, 0.035f, 0.06f), Breed == Breed.Pug ? s.second : s.second, new Vector3(0, 0, sx * 30f));
            }
            if (Breed == Breed.Poodle) P(head, PrimitiveType.Sphere, new Vector3(0, hs * 0.55f, 0.02f), new Vector3(hs * 0.8f, hs * 0.5f, hs * 0.8f), s.coat);
            // collar
            P(t, PrimitiveType.Cylinder, new Vector3(0, collarH - 0.02f, s.L * 0.5f - 0.02f), new Vector3(hs * 0.85f, 0.015f, hs * 0.85f), collarC, new Vector3(-60, 0, 0), false, 0.4f);

            // legs
            Color legC = Breed == Breed.Dachshund ? s.second : Breed == Breed.Husky || Breed == Breed.Beagle ? s.second : s.coat;
            float lw = Mathf.Clamp(s.W * 0.28f, 0.045f, 0.075f) * (fluffy ? 1.2f : 1f);
            foreach (var lp in new[] { new Vector3(-s.W * 0.3f, s.H, s.L * 0.33f), new Vector3(s.W * 0.3f, s.H, s.L * 0.33f), new Vector3(-s.W * 0.3f, s.H, -s.L * 0.33f), new Vector3(s.W * 0.3f, s.H, -s.L * 0.33f) })
            {
                var leg = Pivot(t, lp + new Vector3(0, 0.03f, 0));
                P(leg, PrimitiveType.Cube, new Vector3(0, -(s.H + 0.03f) * 0.5f, 0), new Vector3(lw, s.H + 0.03f, lw * 1.15f), legC);
                legs.Add(leg);
            }

            // tail
            tail = Pivot(t, new Vector3(0, by + s.W * 0.3f, -s.L * 0.5f));
            if (s.tail == 0)
            {
                float tl = Breed == Breed.Dachshund || Breed == Breed.Beagle ? 0.13f : 0.18f;
                P(tail, PrimitiveType.Capsule, new Vector3(0, tl * 0.45f, -tl * 0.5f), new Vector3(0.045f, tl, 0.045f) * (Breed == Breed.Retriever || Breed == Breed.Shepherd ? 1.4f : 1f), s.coat, new Vector3(-45, 0, 0));
                if (Breed == Breed.Beagle) P(tail, PrimitiveType.Sphere, new Vector3(0, tl * 0.9f, -tl * 0.95f), Vector3.one * 0.05f, s.second);
            }
            else if (s.tail == 1)
                P(tail, PrimitiveType.Sphere, new Vector3(0, 0.07f, -0.02f), new Vector3(0.09f, 0.11f, 0.09f) * (Breed == Breed.Husky ? 1.3f : 1f), Breed == Breed.Husky ? s.second : s.coat);
            else
                P(tail, PrimitiveType.Sphere, new Vector3(0, 0.04f, -0.02f), Breed == Breed.Poodle ? Vector3.one * 0.08f : new Vector3(0.04f, 0.07f, 0.04f), s.coat);
        }

        // -------------------------------------------------------------------------------------------- leash
        void MakeLeash()
        {
            if (leash != null) return;
            var go = new GameObject("Leash " + Name);
            go.transform.SetParent(transform.parent, false);
            var part = P(go.transform, PrimitiveType.Cube, new Vector3(0, 0, 0.5f), new Vector3(1f, 1f, 1f), new Color(0.75f, 0.1f, 0.12f));
            part.name = "strap";
            leash = go.transform;
        }

        Vector3 Collar => transform.position + Vector3.up * collarH + transform.forward * (len * 0.45f);
        Vector3 Hand => Owner.ArmR != null ? Owner.ArmR.TransformPoint(new Vector3(0.03f, -0.66f, 0.01f)) : Owner.transform.position + Vector3.up * 0.8f;

        void UpdateLeash(bool near)
        {
            bool show = Owner != null && Follow == null && Home;
            if (show) MakeLeash();
            if (leash == null) return;
            if (leash.gameObject.activeSelf != show) leash.gameObject.SetActive(show);
            if (!show || !near) return;
            Vector3 a = Hand, b = Collar;
            Vector3 d = b - a;
            float l = d.magnitude;
            if (l < 0.01f) return;
            leash.position = a;
            leash.rotation = Quaternion.LookRotation(d);
            leash.localScale = new Vector3(0.018f, 0.018f, l);
        }

        // -------------------------------------------------------------------------------------------- interaction
        void Use()
        {
            var gm = GameManager.I;
            if (gm == null || Follow != null) return;
            if (!Home)
            {
                if (gm.Player == null) return;
                Follow = gm.Player.transform;
                Audio.Sfx.Play(Small ? Audio.Sfx.Yap : Audio.Sfx.Bark, transform.position, 0.6f);
                OnGrab?.Invoke();
                return;
            }
            wagRate = 18f;
            barkJerk = 0.4f;
            if (UnityEngine.Random.value < 0.5f) Audio.Sfx.Play(Small ? Audio.Sfx.Yap : Audio.Sfx.Bark, transform.position, 0.5f);
            gm.Toast(PetLine != null ? PetLine() : $"{Name} pushes a wet nose into your hand.");
        }

        /// <summary>Brings a runaway straight home (tests and the reunion itself).</summary>
        public void ComeHome()
        {
            if (ReturnTo == null) return;
            Follow = null;
            Roam = null;
            Owner = ReturnTo.Body;
            OwnerNpc = ReturnTo;
            transform.position = Owner.transform.position + Owner.transform.right * 0.6f + Owner.transform.forward * 0.4f;
            wagRate = 20f;
            var cb = OnReturned;
            ReturnTo = null;
            OnReturned = null;
            cb?.Invoke();
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (leash != null) Destroy(leash.gameObject);
        }

        // -------------------------------------------------------------------------------------------- behaviour
        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            float dt = Time.deltaTime;
            Vector3 p = transform.position;
            float far = Performance.AnimDistance;
            bool near = GameManager.Unattended || (p - Performance.Eye).sqrMagnitude < far * far;
            Vector3 pp = gm.Player != null ? gm.Player.transform.position : new Vector3(9999, 0, 9999);
            Vector3 want = p;
            float maxSpeed = 2.6f;
            Vector3 face = Vector3.zero;

            if (Follow != null)
            {
                // trotting at your heel
                want = Follow.position - Follow.forward * 1.1f + Follow.right * 0.5f * side;
                if ((want - p).sqrMagnitude > 625f) { p = want; transform.position = p; }
                maxSpeed = 7f;
                if (ReturnTo != null && (ReturnTo.transform.position - p).sqrMagnitude < 12f) { ComeHome(); return; }
            }
            else if (!Home)
            {
                // runaway: sniffing from one spot to the next
                if (Roam.Count > 0)
                {
                    if ((new Vector3(roamTarget.x, 0, roamTarget.z) - new Vector3(p.x, 0, p.z)).sqrMagnitude < 0.09f || roamTarget == Vector3.zero)
                    {
                        sniffTimer -= dt;
                        if (sniffTimer <= 0)
                        {
                            roamIndex = (roamIndex + 1 + UnityEngine.Random.Range(0, Mathf.Max(1, Roam.Count - 1))) % Roam.Count;
                            roamTarget = Roam[roamIndex];
                            sniffTimer = UnityEngine.Random.Range(1.5f, 5f);
                        }
                    }
                    want = roamTarget == Vector3.zero ? p : roamTarget;
                    maxSpeed = 1.6f;
                    // shy: when you come running it hops away a little, but never far
                    face = (pp - p).sqrMagnitude < 16f ? pp - p : Vector3.zero;
                }
            }
            else if (Owner != null)
            {
                Transform o = Owner.transform;
                float ownerSpeed = Owner.Speed;
                if (ownerSpeed > 0.25f)
                {
                    want = o.position + o.right * 0.55f * side + o.forward * 0.55f;
                    maxSpeed = Mathf.Max(2.2f, ownerSpeed * 1.6f);
                }
                else
                {
                    sniffTimer -= dt;
                    if (sniffTimer <= 0 || sniff == Vector3.zero)
                    {
                        var r = UnityEngine.Random.insideUnitCircle * 0.9f;
                        sniff = new Vector3(r.x + 0.6f * side, 0, r.y + 0.4f);
                        sniffTimer = UnityEngine.Random.Range(2f, 6f);
                    }
                    want = o.TransformPoint(sniff);
                    want.y = o.position.y;
                    maxSpeed = 1.2f;
                    if ((pp - p).sqrMagnitude < 9f) face = pp - p;
                }
                // the leash: never more than 1.9 m from the hand
                Vector3 off = p - o.position; off.y = 0;
                if (off.magnitude > 1.9f) p = o.position + off.normalized * 1.9f;
                if ((o.position - p).sqrMagnitude > 100f) p = want;
            }

            Vector3 to = want - p; to.y = 0;
            float dist = to.magnitude;
            float spd = Mathf.Min(maxSpeed, dist * 3f);
            Vector3 np = dist > 0.05f ? p + to / dist * Mathf.Min(dist, spd * dt) : p;
            float y = Follow != null ? Follow.position.y : Owner != null && Home ? Owner.transform.position.y : want.y;
            np.y = Mathf.Lerp(p.y, y, Mathf.Clamp01(8f * dt));
            float water = gm.Flood != null ? gm.Flood.LevelAt(np) : -99f;
            if (water > np.y + 0.25f) np.y = water - 0.25f;      // paddling
            transform.position = np;
            speed = Mathf.Lerp(speed, dist > 0.05f ? spd : 0f, 8f * dt);

            if (face == Vector3.zero && dist > 0.12f) face = to;
            face.y = 0;
            if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), 6f * dt);

            // barking: only when you're around to hear it
            barkTimer -= dt;
            if (barkTimer <= 0)
            {
                barkTimer = UnityEngine.Random.Range(7f, 22f);
                if ((pp - np).sqrMagnitude < 900f && !gm.Modal)
                {
                    Audio.Sfx.Play(Small ? Audio.Sfx.Yap : Audio.Sfx.Bark, np, Small ? 0.35f : 0.45f);
                    barkJerk = 0.35f;
                }
            }

            UpdateLeash(near);
            if (!near) return;
            phase += dt;
            float a = speed > 0.1f ? Mathf.Sin(phase * (7f + speed * 3f)) * Mathf.Clamp(speed * 18f, 0, 38f) : 0f;
            for (int i = 0; i < legs.Count; i++) legs[i].localRotation = Quaternion.Euler((i == 0 || i == 3) ? a : -a, 0, 0);
            wagRate = Mathf.MoveTowards(wagRate, (pp - np).sqrMagnitude < 9f ? 13f : 6f, 4f * dt);
            if (tail) tail.localRotation = Quaternion.Euler(0, Mathf.Sin(phase * wagRate) * 35f, 0);
            barkJerk = Mathf.Max(0, barkJerk - dt);
            float sniffDown = speed < 0.1f && Owner != null && Home && (pp - np).sqrMagnitude > 9f ? 18f : 0f;
            if (head) head.localRotation = Quaternion.Euler(sniffDown - Mathf.Sin(barkJerk * 40f) * 12f * (barkJerk > 0 ? 1 : 0), 0, 0);
        }
    }
}
