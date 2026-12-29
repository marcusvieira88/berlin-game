using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stralau.World
{
    [Serializable] public class AddressEntry { public float x, z; public string no, street; public long bid; }
    [Serializable] public class AddressData { public AddressEntry[] a; }

    /// <summary>
    /// The house numbers, as Street View shows them: a blue enamel plate with a white rim and white number beside the
    /// front door (or, without a door there, on the street side of the house at the first-floor line), at every
    /// OpenStreetMap address (Tools/osm_addresses.py → Resources/World/addresses.json).
    /// </summary>
    public static class HouseNumbers
    {
        public static int Plates { get; private set; }
        public static readonly List<(Vector3 at, Vector3 outward, string no)> Spots = new List<(Vector3, Vector3, string)>();

        const float Cell = 24f;

        public static void Build(WorldBuilder w, Transform root)
        {
            Plates = 0; Spots.Clear();
            var ta = Resources.Load<TextAsset>("World/addresses");
            var data = ta != null ? JsonUtility.FromJson<AddressData>(ta.text) : null;
            if (data?.a == null) return;

            // buildings, indexed
            var byId = new Dictionary<long, List<Vector2>>();
            var grid = new Dictionary<Vector2Int, List<(long id, List<Vector2> poly)>>();
            foreach (var b in w.Data.buildings)
            {
                var poly = WorldBuilder.Poly(b.p);
                if (poly.Count < 3 || b.type == "garage" || b.type == "garages" || b.type == "carport" || b.type == "shed") continue;
                byId[b.id] = poly;
                Vector2 lo = poly[0], hi = poly[0];
                foreach (var p in poly) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
                for (int x = Mathf.FloorToInt((lo.x - 8f) / Cell); x <= Mathf.FloorToInt((hi.x + 8f) / Cell); x++)
                    for (int z = Mathf.FloorToInt((lo.y - 8f) / Cell); z <= Mathf.FloorToInt((hi.y + 8f) / Cell); z++)
                    {
                        var k = new Vector2Int(x, z);
                        if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<(long, List<Vector2>)>();
                        l.Add((b.id, poly));
                    }
            }
            // streets by name (and all drivable ones, for addresses without a street)
            var streets = new Dictionary<string, List<(Vector2 a, Vector2 b)>>();
            var anyStreet = new List<(Vector2 a, Vector2 b)>();
            foreach (var r in w.Data.roads)
            {
                if (r.area == 1 || r.p == null) continue;
                bool drive = Sidewalks.Gets(r.hw) || r.hw == "living_street" || r.hw == "service" || r.hw == "pedestrian" || r.hw == "footway";
                if (!drive) continue;
                var pts = WorldBuilder.Poly(r.p);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    if (!string.IsNullOrEmpty(r.name))
                    {
                        if (!streets.TryGetValue(r.name, out var l)) streets[r.name] = l = new List<(Vector2, Vector2)>();
                        l.Add((pts[i], pts[i + 1]));
                    }
                    if (r.hw != "footway") anyStreet.Add((pts[i], pts[i + 1]));
                }
            }

            var parent = new GameObject("House numbers").transform;
            parent.SetParent(root, false);
            var mb = new MeshBuilder();
            var blue = Mats.Colored(new Color(0.08f, 0.2f, 0.5f), 0.55f);
            var white = Mats.Colored(new Color(0.95f, 0.95f, 0.93f), 0.5f);
            var textMat = Resources.Load<Material>("Materials/Text");
            Material shared = null;
            var done = new List<(long id, string no, Vector2 p)>();

            foreach (var ad in data.a)
            {
                if (string.IsNullOrEmpty(ad.no) || ad.no.Length > 9) continue;
                var p = new Vector2(ad.x, ad.z);
                if (Site.HouseAt(new Vector3(p.x, 0, p.y), 3f) >= 0) continue;     // 13-15 carry their own numbers
                // the building: its own outline, the one around the point, or the nearest wall within 8 m
                long id = 0; List<Vector2> poly = null;
                if (ad.bid != 0 && byId.TryGetValue(ad.bid, out var own)) { id = ad.bid; poly = own; }
                var key = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));
                grid.TryGetValue(key, out var near);
                if (poly == null && near != null)
                    foreach (var (bid, bp) in near) if (Triangulator.PointInPolygon(p, bp)) { id = bid; poly = bp; break; }
                if (poly == null && near != null)
                {
                    float best = 8f;
                    foreach (var (bid, bp) in near)
                        for (int k = 0; k < bp.Count; k++)
                        {
                            float d = SegDist(p, bp[k], bp[(k + 1) % bp.Count], out _);
                            if (d < best) { best = d; id = bid; poly = bp; }
                        }
                }
                if (poly == null) continue;

                // the wall: the one the address point lies on, else the one facing its street
                bool ccw = Triangulator.SignedArea(poly) > 0;
                int n = poly.Count, edge = -1;
                float bestD = 2.5f;
                for (int k = 0; k < n; k++)
                {
                    Vector2 a = poly[k], b = poly[(k + 1) % n];
                    if ((b - a).magnitude < 2.2f) continue;
                    float d = SegDist(p, a, b, out _);
                    if (d < bestD) { bestD = d; edge = k; }
                }
                var segs = !string.IsNullOrEmpty(ad.street) && streets.TryGetValue(ad.street, out var sl) ? sl : anyStreet;
                Vector2 streetPt = Vector2.zero;
                if (edge < 0)
                {
                    float best = 60f;
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 a = poly[k], b = poly[(k + 1) % n];
                        float L = (b - a).magnitude;
                        if (L < 2.5f) continue;
                        Vector2 dir = (b - a) / L, o = Out(dir, ccw), mid = (a + b) * 0.5f;
                        float d = Nearest(mid, segs, out var sp);
                        if (d > best || Vector2.Dot(sp - mid, o) < 0.3f * d) continue;
                        best = d; edge = k; streetPt = sp;
                    }
                }
                if (edge < 0) continue;
                Vector2 A = poly[edge], B = poly[(edge + 1) % n];
                float len = (B - A).magnitude;
                Vector2 u = (B - A) / len, nrm = Out(u, ccw);
                // where along the wall: under the address point, or opposite the nearest bit of street
                Vector2 target = bestD < 2.5f ? p : (streetPt != Vector2.zero ? streetPt : (A + B) * 0.5f);
                float t = Mathf.Clamp(Vector2.Dot(target - A, u), Mathf.Min(0.7f, len * 0.5f), Mathf.Max(len - 0.7f, len * 0.5f));
                Vector2 at = A + u * t;
                float y = w.GroundAt(at.x, at.y) + 2.45f;
                // beside the front door, when there is one on this wall
                float doorBest = 4.5f;
                foreach (var (dp, dout) in Entrances.DoorSpots)
                {
                    var d2 = new Vector2(dp.x, dp.z);
                    if (Vector2.Dot(new Vector2(dout.x, dout.z), nrm) < 0.8f || SegDist(d2, A, B, out _) > 0.5f) continue;
                    float dd = (d2 - at).magnitude;
                    if (dd >= doorBest) continue;
                    doorBest = dd;
                    float side = Vector2.Dot(d2 - A, u) + 1.3f <= len - 0.3f ? 1.3f : -1.3f;
                    at = d2 + u * side; y = dp.y + 2.2f;
                }
                if (done.Exists(q => (q.id == id && q.no == ad.no && (q.p - at).sqrMagnitude < 36f) || (q.p - at).sqrMagnitude < 0.8f)) continue;
                done.Add((id, ad.no, at));

                // the plate: white rim, blue enamel, white number
                float hw = Mathf.Max(0.14f, 0.06f + 0.04f * ad.no.Length);
                mb.Wall(white, at - u * (hw + 0.015f) + nrm * 0.02f, at + u * (hw + 0.015f) + nrm * 0.02f, y - 0.115f, y + 0.115f, 0.012f);
                mb.Wall(blue, at - u * hw + nrm * 0.028f, at + u * hw + nrm * 0.028f, y - 0.1f, y + 0.1f, 0.01f);
                var go = new GameObject("No. " + ad.no);
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(at.x + nrm.x * 0.036f, y, at.y + nrm.y * 0.036f);
                go.transform.rotation = Quaternion.LookRotation(-new Vector3(nrm.x, 0, nrm.y));
                var tm = go.AddComponent<TextMesh>();
                tm.text = ad.no; tm.fontSize = 64; tm.characterSize = 0.021f;
                tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                tm.color = new Color(0.97f, 0.97f, 0.95f); tm.fontStyle = FontStyle.Bold;
                if (textMat != null)
                {
                    if (shared == null) shared = new Material(textMat) { mainTexture = tm.font.material.mainTexture };
                    go.GetComponent<MeshRenderer>().sharedMaterial = shared;
                }
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.005f, new Renderer[] { go.GetComponent<MeshRenderer>() }) });
                Spots.Add((new Vector3(at.x, y, at.y), new Vector3(nrm.x, 0, nrm.y), ad.no));
                Plates++;
            }
            mb.Build("Number plates", parent, false);
            Debug.Log($"[numbers] {Plates} house-number plates from {data.a.Length} OSM addresses");
        }

        static Vector2 Out(Vector2 dir, bool ccw) => ccw ? new Vector2(dir.y, -dir.x) : new Vector2(-dir.y, dir.x);

        static float SegDist(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a; float L2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / L2);
            return (p - (a + ab * t)).magnitude;
        }

        static float Nearest(Vector2 p, List<(Vector2 a, Vector2 b)> segs, out Vector2 at)
        {
            float best = float.MaxValue; at = p;
            foreach (var (a, b) in segs)
            {
                if (Mathf.Abs(a.x - p.x) > 120f && Mathf.Abs(b.x - p.x) > 120f) continue;
                float d = SegDist(p, a, b, out float t);
                if (d < best) { best = d; at = Vector2.Lerp(a, b, t); }
            }
            return best;
        }
    }
}
