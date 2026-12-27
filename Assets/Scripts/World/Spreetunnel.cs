using System.Collections.Generic;
using Stralau.Gameplay;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// The secret way into the old Spreetunnel Stralau–Treptow (1895–1899, the first tunnel in Germany driven with a
    /// tunnelling shield). Single-track tram tunnel under the Spree, 454 m long, cast-iron rings, about 3.8 m clear.
    /// The little blue trams of the "Knüppelbahn" ran through it until 1932: only the driver holding the signal staff
    /// (the "Knüppel") could enter. In the Second World War the Stralau end became an air-raid shelter, closed off
    /// under the river by a concrete wall; after the war the tunnel flooded, and in 1968 the ramps were filled in.
    /// (Sources: de.wikipedia "Spreetunnel Stralau–Treptow", Berliner Unterwelten, berliner-verkehrsseiten.de.)
    ///
    /// In the game: in the green median of Tunnelstraße, where the ramp once went down, an overgrown little brick
    /// hut with a rusty door hides an old service lift. Below is the Stralau end of the tube: the shelter with its
    /// benches, the single track with the overhead wire and coloured lanterns, and about 80 m in the concrete wall.
    /// An old man lives down there. The tunnel is not on the map.
    /// </summary>
    public static class Spreetunnel
    {
        // surface: the median of Tunnelstraße between the two carriageways
        static readonly Vector2 Kiosk = new Vector2(722.5f, -369.5f);
        static readonly Vector2 MedianDir = new Vector2(0.615f, -0.791f);
        // below: the tube heads south-west under the river towards Treptower Park
        static readonly Vector2 TubeDir = new Vector2(-0.35f, -0.937f).normalized;
        public const float Floor = -12f, Radius = 2.0f, Length = 112f, WallAt = 96f;

        public static Vector3 TopLift, BottomLift, OldManSpot, ShelterView, TrackView, WallView, DoorOutside;
        public static float OldManYaw, TubeYaw, TopYaw;
        public static bool DoorOpen;
        static Transform door;

        static Vector3 T(float along, float y, float side)
        {
            Vector2 left = new Vector2(-TubeDir.y, TubeDir.x);
            Vector2 p = Kiosk + TubeDir * along + left * side;
            return new Vector3(p.x, y, p.y);
        }

        /// <summary>Inside the tube (for the water level).</summary>
        public static bool Inside(Vector3 p)
        {
            if (p.y > Floor + 5f) return false;
            Vector2 d = new Vector2(p.x, p.z) - Kiosk;
            float along = Vector2.Dot(d, TubeDir), side = Vector2.Dot(d, new Vector2(-TubeDir.y, TubeDir.x));
            return along > -4f && along < Length + 2f && Mathf.Abs(side) < Radius + 1.5f;
        }

        public static void Build(Transform root, System.Func<float, float, float> ground)
        {
            DoorOpen = false;
            var parent = new GameObject("Spreetunnel (secret)").transform;
            parent.SetParent(root, false);
            BuildKiosk(parent, ground);
            BuildTube(parent);
        }

        // ------------------------------------------------------------------ the hut in the median
        static void BuildKiosk(Transform parent, System.Func<float, float, float> ground)
        {
            float g = ground(Kiosk.x, Kiosk.y);
            Vector2 u = MedianDir.normalized, v = new Vector2(-u.y, u.x);
            TopYaw = Mathf.Atan2(u.x, u.y) * Mathf.Rad2Deg;
            var go = new GameObject("Spreetunnel hut");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(Kiosk.x, g, Kiosk.y);
            go.transform.rotation = Quaternion.Euler(0, TopYaw, 0);   // local z along the median, x across
            var mb = new MeshBuilder();
            var brick = Mats.BrickTinted(new Color(0.62f, 0.55f, 0.5f));
            var ivy = Mats.Colored(new Color(0.16f, 0.3f, 0.13f), 0.05f);
            const float hw = 1.3f, hl = 1.7f, h = 2.7f, t = 0.25f;
            // walls with the door opening at the north-west end (local -z)
            mb.Box(brick, new Vector3(-hw, 0, -hl), new Vector3(-hw + t, h, hl), 0.8f);
            mb.Box(brick, new Vector3(hw - t, 0, -hl), new Vector3(hw, h, hl), 0.8f);
            mb.Box(brick, new Vector3(-hw, 0, hl - t), new Vector3(hw, h, hl), 0.8f);
            mb.Box(brick, new Vector3(-hw, 0, -hl), new Vector3(-0.5f, h, -hl + t), 0.8f);
            mb.Box(brick, new Vector3(0.5f, 0, -hl), new Vector3(hw, h, -hl + t), 0.8f);
            mb.Box(brick, new Vector3(-0.5f, 2.1f, -hl), new Vector3(0.5f, h, -hl + t), 0.8f);
            // a low pitched roof of tar paper, a cracked concrete floor
            var tar = Mats.Colored(new Color(0.14f, 0.14f, 0.15f), 0.1f);
            mb.Box(tar, new Vector3(-hw - 0.15f, h, -hl - 0.15f), new Vector3(hw + 0.15f, h + 0.18f, hl + 0.15f));
            mb.Box(Mats.ConcreteDark, new Vector3(-hw + t, -0.2f, -hl + t), new Vector3(hw - t, 0.05f, hl - t));
            // ivy and bushes all round, so nobody looks twice
            var rng = new System.Random(1899);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f, r = 2.1f + (float)rng.NextDouble() * 0.6f;
                float x = Mathf.Cos(a) * r * 0.9f, z = Mathf.Sin(a) * r * 1.1f;
                if (z < -1.4f && Mathf.Abs(x) < 1.0f) continue;               // keep the door free
                float s = 0.5f + (float)rng.NextDouble() * 0.5f;
                mb.Box(ivy, new Vector3(x - s, 0, z - s), new Vector3(x + s, s * 1.8f, z + s), 0.6f);
            }
            mb.Box(ivy, new Vector3(-hw - 0.05f, 0.6f, -0.6f), new Vector3(-hw + 0.02f, 2.4f, 1.4f));
            mb.Box(ivy, new Vector3(hw - 0.02f, 0.3f, -1.2f), new Vector3(hw + 0.05f, 2.0f, 0.8f));
            // the old service lift inside: a steel cage with a lever
            var steel = Mats.Metallic(new Color(0.3f, 0.28f, 0.25f), 0.3f, 0.6f);
            foreach (var x in new[] { -0.8f, 0.8f }) foreach (var z in new[] { -0.6f, 1.2f })
                mb.Box(steel, new Vector3(x - 0.03f, 0, z - 0.03f), new Vector3(x + 0.03f, 2.3f, z + 0.03f));
            mb.Box(steel, new Vector3(-0.85f, 2.3f, -0.65f), new Vector3(0.85f, 2.36f, 1.25f));
            var hut = mb.Build("Hut", go.transform, true);
            var meshQ = new MeshBuilder();
            meshQ.Quad(Mats.Mesh, new Vector3(-0.8f, 0, 1.2f), new Vector3(-0.8f, 2.3f, 1.2f), new Vector3(0.8f, 2.3f, 1.2f), new Vector3(0.8f, 0, 1.2f), 1f);
            meshQ.Build("Lift mesh", go.transform, false);

            // the rusty door, hinged on the left, shut until you push it
            var dm = new MeshBuilder();
            dm.Box(Mats.Colored(new Color(0.42f, 0.22f, 0.12f), 0.15f), new Vector3(0, 0, -0.03f), new Vector3(1.0f, 2.08f, 0.03f));
            dm.Box(Mats.Colored(new Color(0.55f, 0.3f, 0.15f), 0.15f), new Vector3(0.8f, 0.95f, -0.08f), new Vector3(0.9f, 1.05f, 0.08f));
            var dgo = dm.Build("Rusty door", go.transform, true);
            dgo.transform.localPosition = new Vector3(-0.5f, 0, -hl + 0.12f);
            door = dgo.transform;
            Interactable.Add(dgo, "", OpenDoor).Prompt = () => DoorOpen ? "" : "A rusty door, half hidden by the ivy. Push it";
            Label(go.transform, "SPREETUNNEL 1899", go.transform.TransformPoint(new Vector3(0, 2.38f, -hl - 0.02f)), go.transform.rotation, 0.02f, new Color(0.75f, 0.72f, 0.62f, 0.7f));
            Label(go.transform, "Betreten verboten", go.transform.TransformPoint(new Vector3(0.9f, 1.6f, -hl - 0.02f)), go.transform.rotation, 0.012f, new Color(0.9f, 0.9f, 0.85f));

            // the lever
            var lm = new MeshBuilder();
            lm.Box(steel, new Vector3(-0.05f, 0, -0.05f), new Vector3(0.05f, 1.0f, 0.05f));
            lm.Box(Mats.Colored(new Color(0.75f, 0.1f, 0.08f), 0.4f), new Vector3(-0.06f, 1.0f, -0.25f), new Vector3(0.06f, 1.08f, 0.05f));
            var lever = lm.Build("Lift lever", go.transform, true);
            lever.transform.localPosition = new Vector3(0.65f, 0, 0.9f);
            Interactable.Add(lever, "Pull the lever: the old lift goes down", () => Ride(true));

            TopLift = go.transform.TransformPoint(new Vector3(0, 0.05f, 0.3f));
            DoorOutside = go.transform.TransformPoint(new Vector3(0, 0.1f, -hl - 2.5f));
        }

        static void OpenDoor()
        {
            if (DoorOpen || door == null) return;
            DoorOpen = true;
            door.localRotation = Quaternion.Euler(0, -100f, 0);
            Audio.Sfx.Play(Audio.Sfx.Locked, door.position, 0.6f);
            GameManager.I.Toast("The door scrapes open. Behind it: an old service lift, going down.", 3.5f);
        }

        /// <summary>The lift: a rattle, and you (and whoever follows you) are at the other end.</summary>
        public static void Ride(bool down)
        {
            var gm = GameManager.I;
            var pc = gm.Player;
            if (pc == null) return;
            Vector3 to = down ? BottomLift : TopLift;
            float yaw = down ? TubeYaw : TopYaw + 180f;
            var cc = pc.GetComponent<CharacterController>();
            pc.enabled = false; if (cc) cc.enabled = false;
            pc.transform.position = to; Physics.SyncTransforms();
            pc.Face(yaw);
            if (cc) cc.enabled = true; pc.enabled = true;
            int k = 0;
            foreach (var f in gm.Followers)
            {
                if (f == null) continue;
                f.transform.position = to + Quaternion.Euler(0, yaw, 0) * new Vector3((k % 2 == 0 ? -0.8f : 0.8f), 0, -1.0f - (k / 2) * 0.9f);
                k++;
            }
            Characters.Trail.Clear();
            Audio.Sfx.Play(Audio.Sfx.Locked, to, 0.8f);
            gm.Toast(down ? "The cage shudders and sinks for a long time. Cold air. The smell of rust and river." : "The lift groans back up into the daylight.", 3.5f);
        }

        // ------------------------------------------------------------------ the tube
        static void BuildTube(Transform parent)
        {
            var mb = new MeshBuilder();
            var iron = Mats.Metallic(new Color(0.28f, 0.27f, 0.26f), 0.25f, 0.5f);
            var lining = Mats.Colored(new Color(0.5f, 0.48f, 0.44f), 0.08f);
            var wet = Mats.Colored(new Color(0.3f, 0.32f, 0.3f), 0.6f);
            float cy = Floor + 1.2f;                        // the floor is a chord 1.2 m below the centre
            TubeYaw = Mathf.Atan2(TubeDir.x, TubeDir.y) * Mathf.Rad2Deg;
            var saved = mb.Transform;
            mb.Transform = Matrix4x4.TRS(T(0, 0, 0), Quaternion.Euler(0, TubeYaw, 0), Vector3.one);   // local z along the tube, x across
            const int N = 18;
            for (float z = -3f; z < WallAt; z += 1f)
            {
                for (int i = 0; i < N; i++)
                {
                    float a0 = Mathf.PI * 2f * i / N, a1 = Mathf.PI * 2f * (i + 1) / N;
                    var p0 = new Vector3(Mathf.Cos(a0) * Radius, cy + Mathf.Sin(a0) * Radius, z);
                    var p1 = new Vector3(Mathf.Cos(a1) * Radius, cy + Mathf.Sin(a1) * Radius, z);
                    if (p0.y < Floor - 0.01f && p1.y < Floor - 0.01f) continue;
                    var m = (int)z % 7 == 3 && i > N / 2 ? wet : lining;
                    // inward-facing ring segment
                    mb.Quad(m, p0, p0 + Vector3.forward, p1 + Vector3.forward, p1, 0.5f);
                }
                // a cast-iron ring rib every metre
                for (int i = 0; i < N; i++)
                {
                    float a = Mathf.PI * 2f * (i + 0.5f) / N;
                    var c = new Vector3(Mathf.Cos(a) * (Radius - 0.06f), cy + Mathf.Sin(a) * (Radius - 0.06f), z);
                    if (c.y < Floor) continue;
                    float w = Radius * Mathf.PI * 2f / N * 0.55f;
                    Vector3 tan = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0) * w, nrm = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.06f;
                    mb.Quad(iron, c - tan - nrm + new Vector3(0, 0, 0.05f), c + tan - nrm + new Vector3(0, 0, 0.05f), c + tan - nrm + new Vector3(0, 0, -0.05f), c - tan - nrm + new Vector3(0, 0, -0.05f), 0.5f);
                }
            }
            // floor, the end wall at the lift, the concrete wall across the tube under the river
            mb.Box(Mats.ConcreteDark, new Vector3(-1.75f, Floor - 0.4f, -3f), new Vector3(1.75f, Floor, WallAt), 0.5f);
            mb.Box(Mats.Concrete, new Vector3(-2.2f, Floor - 0.5f, -3.4f), new Vector3(2.2f, Floor + 4.4f, -3f));
            mb.Box(Mats.Concrete, new Vector3(-2.2f, Floor - 0.5f, WallAt), new Vector3(2.2f, Floor + 4.4f, WallAt + 0.8f));
            for (int k = 0; k < 6; k++)    // water seeping down the wall
                mb.Box(wet, new Vector3(-1.4f + k * 0.5f, Floor, WallAt - 0.02f), new Vector3(-1.2f + k * 0.5f, Floor + 1.5f + (k % 3) * 0.6f, WallAt));
            mb.Box(wet, new Vector3(-1.6f, Floor + 0.001f, WallAt - 3f), new Vector3(1.6f, Floor + 0.01f, WallAt));   // a puddle
            // invisible-ish side walls so nobody slips between floor and tube
            mb.Box(lining, new Vector3(-1.8f, Floor, -3f), new Vector3(-1.75f, Floor + 2.4f, WallAt));
            mb.Box(lining, new Vector3(1.75f, Floor, -3f), new Vector3(1.8f, Floor + 2.4f, WallAt));

            // the single track from 20 m on (the shelter end has a floor over it), sleepers, the overhead wire
            var rail = Mats.Metallic(new Color(0.45f, 0.38f, 0.32f), 0.4f, 0.7f);
            for (float z = 20f; z < WallAt - 0.5f; z += 0.8f)
                mb.Box(Mats.PierWood, new Vector3(-1.1f, Floor, z), new Vector3(1.1f, Floor + 0.08f, z + 0.2f));
            foreach (var x in new[] { -0.72f, 0.72f })
                mb.Box(rail, new Vector3(x - 0.035f, Floor + 0.08f, 20f), new Vector3(x + 0.035f, Floor + 0.2f, WallAt - 0.3f));
            mb.Box(Mats.Metal, new Vector3(-0.01f, Floor + 3.0f, -2f), new Vector3(0.01f, Floor + 3.02f, WallAt));
            var porcelain = Mats.Colored(new Color(0.85f, 0.82f, 0.75f), 0.6f);
            for (float z = 0f; z < WallAt; z += 6f)
            {
                mb.Box(iron, new Vector3(-0.6f, Floor + 3.15f, z - 0.03f), new Vector3(0.6f, Floor + 3.2f, z + 0.03f));
                mb.Box(porcelain, new Vector3(-0.05f, Floor + 3.02f, z - 0.05f), new Vector3(0.05f, Floor + 3.15f, z + 0.05f));
            }

            // the shelter: benches along both walls, bunks, a first-aid box, a table with candles
            var bench = Mats.Wood;
            for (float z = 1f; z < 17f; z += 2.4f)
                foreach (var x in new[] { -1.35f, 1.35f })
                {
                    mb.Box(bench, new Vector3(x - 0.22f, Floor + 0.42f, z), new Vector3(x + 0.22f, Floor + 0.47f, z + 2.0f));
                    mb.Box(bench, new Vector3(x - 0.05f, Floor, z + 0.2f), new Vector3(x + 0.05f, Floor + 0.42f, z + 0.3f));
                    mb.Box(bench, new Vector3(x - 0.05f, Floor, z + 1.7f), new Vector3(x + 0.05f, Floor + 0.42f, z + 1.8f));
                }
            mb.Box(Mats.Colored(new Color(0.92f, 0.92f, 0.88f), 0.3f), new Vector3(1.5f, Floor + 1.4f, 4.0f), new Vector3(1.62f, Floor + 1.85f, 4.5f));
            mb.Box(Mats.Colored(new Color(0.8f, 0.1f, 0.1f), 0.3f), new Vector3(1.49f, Floor + 1.58f, 4.2f), new Vector3(1.5f, Floor + 1.67f, 4.3f));
            mb.Box(Mats.Colored(new Color(0.8f, 0.1f, 0.1f), 0.3f), new Vector3(1.49f, Floor + 1.53f, 4.235f), new Vector3(1.5f, Floor + 1.72f, 4.265f));
            // the old man's corner: a mattress, blankets, a crate table, a camping stove, bottles
            mb.Box(Mats.Fabric(new Color(0.4f, 0.36f, 0.3f)), new Vector3(-1.5f, Floor, 17.5f), new Vector3(-0.5f, Floor + 0.18f, 19.6f));
            mb.Box(Mats.Fabric(new Color(0.45f, 0.18f, 0.15f)), new Vector3(-1.45f, Floor + 0.18f, 18.2f), new Vector3(-0.55f, Floor + 0.24f, 19.5f));
            mb.Box(Mats.PierWood, new Vector3(0.3f, Floor, 18.0f), new Vector3(1.0f, Floor + 0.5f, 18.6f));
            mb.Box(Mats.Black, new Vector3(0.45f, Floor + 0.5f, 18.1f), new Vector3(0.75f, Floor + 0.6f, 18.35f));
            for (int k = 0; k < 4; k++)
                mb.Box(Mats.Colored(new Color(0.2f, 0.4f, 0.2f), 0.7f), new Vector3(0.82f + k * 0.04f, Floor + 0.5f, 18.4f), new Vector3(0.86f + k * 0.04f, Floor + 0.8f, 18.45f));
            // the bottom of the service lift at the start
            var steel = Mats.Metallic(new Color(0.3f, 0.28f, 0.25f), 0.3f, 0.6f);
            foreach (var x in new[] { -0.8f, 0.8f }) foreach (var z in new[] { -2.8f, -1.2f })
                mb.Box(steel, new Vector3(x - 0.03f, Floor, z - 0.03f), new Vector3(x + 0.03f, Floor + 2.3f, z + 0.03f));
            mb.Transform = saved;
            mb.Build("Spreetunnel tube", parent, true);

            // signs, lanterns, lights
            var trs = Matrix4x4.TRS(T(0, 0, 0), Quaternion.Euler(0, TubeYaw, 0), Vector3.one);
            Vector3 L(float x, float y, float z) => trs.MultiplyPoint3x4(new Vector3(x, y, z));
            Quaternion R(float yaw) => Quaternion.Euler(0, TubeYaw + yaw, 0);
            Label(parent, "LUFTSCHUTZRAUM", L(-1.62f, Floor + 2.1f, 6f), R(-90f), 0.03f, new Color(0.95f, 0.95f, 0.9f));
            Label(parent, "150 Personen · Rauchen verboten", L(-1.62f, Floor + 1.75f, 6f), R(-90f), 0.014f, new Color(0.95f, 0.95f, 0.9f));
            Label(parent, "→ Treptow", L(1.6f, Floor + 2.3f, 21f), R(90f), 0.025f, new Color(0.9f, 0.85f, 0.4f));
            Label(parent, "Achtung! Nur mit Befehlsstab einfahren", L(1.6f, Floor + 1.9f, 24f), R(90f), 0.012f, new Color(0.95f, 0.95f, 0.9f));
            Label(parent, "ENDE", L(0f, Floor + 2.2f, WallAt - 0.05f), R(0f), 0.05f, new Color(0.9f, 0.2f, 0.15f));

            var lantern = new MeshBuilder();
            var colours = new[] { new Color(1f, 0.25f, 0.15f), new Color(0.3f, 1f, 0.4f), new Color(1f, 0.85f, 0.55f) };
            int li = 0;
            for (float z = 2f; z < WallAt; z += 14f, li++)
            {
                var c = colours[li % 3];
                var pos = L(1.45f, Floor + 2.4f, z);
                lantern.Box(Mats.Emissive(c, 1.2f), pos - Vector3.one * 0.09f, pos + Vector3.one * 0.09f);
                var l = new GameObject("Tunnel lantern").AddComponent<Light>();
                l.transform.SetParent(parent, false);
                l.transform.position = pos + Vector3.down * 0.3f;
                l.type = LightType.Point; l.range = z < 20f ? 11f : 9f; l.intensity = z < 20f ? 1.1f : 0.7f;
                l.color = Color.Lerp(c, new Color(1f, 0.8f, 0.6f), 0.5f); l.shadows = LightShadows.None;
            }
            // candles on the crate by the old man
            var candle = L(0.6f, Floor + 0.5f, 18.5f);
            lantern.Box(Mats.Emissive(new Color(1f, 0.7f, 0.3f), 2f), candle - new Vector3(0.02f, 0, 0.02f), candle + new Vector3(0.02f, 0.14f, 0.02f));
            var cl = new GameObject("Candle light").AddComponent<Light>();
            cl.transform.SetParent(parent, false); cl.transform.position = candle + Vector3.up * 0.4f;
            cl.type = LightType.Point; cl.range = 6f; cl.intensity = 1.3f; cl.color = new Color(1f, 0.65f, 0.3f); cl.shadows = LightShadows.None;
            lantern.Build("Tunnel lanterns", parent, false);

            // the lever at the bottom of the lift
            var lm = new MeshBuilder();
            lm.Box(steel, new Vector3(-0.05f, 0, -0.05f), new Vector3(0.05f, 1.0f, 0.05f));
            lm.Box(Mats.Colored(new Color(0.75f, 0.1f, 0.08f), 0.4f), new Vector3(-0.06f, 1.0f, -0.25f), new Vector3(0.06f, 1.08f, 0.05f));
            var lever = lm.Build("Lift lever (bottom)", parent, true);
            lever.transform.position = L(0.65f, Floor, -1.6f);
            lever.transform.rotation = R(0);
            Interactable.Add(lever, "Pull the lever: back up to Tunnelstraße", () => Ride(false));

            BottomLift = L(0f, Floor + 0.05f, -1.8f);
            OldManSpot = L(-0.95f, Floor + 0.05f, 18.4f);
            OldManYaw = TubeYaw + 160f;
            ShelterView = L(0.6f, Floor + 1.65f, -0.5f);
            TrackView = L(-0.5f, Floor + 1.65f, 24f);
            WallView = L(0.4f, Floor + 1.65f, WallAt - 9f);
        }

        public static Vector3 Along(float z, float y) => T(z, y, 0);

        static void Label(Transform parent, string text, Vector3 pos, Quaternion rot, float size, Color c)
        {
            var go = new GameObject("Sign " + text);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var t = Resources.Load<Material>("Materials/Text");
            tm.GetComponent<MeshRenderer>().sharedMaterial = t != null ? new Material(t) { mainTexture = tm.font.material.mainTexture } : tm.font.material;
            tm.fontSize = 64; tm.characterSize = size; tm.anchor = TextAnchor.MiddleCenter; tm.color = c;
        }
    }
}
