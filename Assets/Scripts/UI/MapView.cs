using System.Collections.Generic;
using Stralau.Gameplay;
using Stralau.World;
using UnityEngine;

namespace Stralau.UI
{
    /// <summary>
    /// The map of the peninsula ([M], or MAP in the pause menu): water, every building, every street with its name,
    /// the shops, cafés, kitas and other places from OSM, your home, the boat and where you are. Drawn once into a
    /// texture from the world data; street names and places are labels on top. Scroll to zoom, drag to pan.
    /// </summary>
    public static class MapView
    {
        public static bool Open;

        // map area in world metres (x east, z north): Stralau with Rummelsburg, Treptow and Friedrichshain around it
        const float X0 = -340f, X1 = 1010f, Z0 = -560f, Z1 = 700f;
        const int Res = 1350;                       // texture width; 1 px = 1 m
        static Texture2D tex;
        static readonly List<(string name, Vector2 pos, float angle, int size)> streets = new List<(string, Vector2, float, int)>();
        static readonly List<(string name, Vector2 pos, Color c)> places = new List<(string, Vector2, Color)>();
        static float zoom = 1f;
        static Vector2 pan;                          // map-centre offset in world metres
        static GUIStyle streetStyle, placeStyle, titleStyle, keyStyle;

        static readonly Color Water = new Color(0.62f, 0.78f, 0.9f), Land = new Color(0.95f, 0.94f, 0.9f),
            Park = new Color(0.8f, 0.9f, 0.74f), Road = Color.white, RoadEdge = new Color(0.78f, 0.76f, 0.72f),
            Path = new Color(0.86f, 0.8f, 0.68f), Building = new Color(0.78f, 0.74f, 0.7f), Shop = new Color(0.93f, 0.55f, 0.35f),
            Rail = new Color(0.45f, 0.45f, 0.5f);

        public static void Toggle(GameManager gm)
        {
            Open = !Open;
            gm.Paused = Open;
        }

        static Vector2 ToTex(Vector2 w) => new Vector2((w.x - X0) / (X1 - X0) * Res, (w.y - Z0) / (Z1 - Z0) * TexH);
        static int TexH => Mathf.RoundToInt(Res * (Z1 - Z0) / (X1 - X0));

        static void Build()
        {
            var world = WorldBuilder.Current;
            if (world == null || world.Data == null) return;
            var d = world.Data;
            int W = Res, H = TexH;
            var px = new Color32[W * H];
            float landY = d.terrain.landY;
            // ground: water where the terrain lies well below street level
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float wx = X0 + (x + 0.5f) / W * (X1 - X0), wz = Z0 + (y + 0.5f) / H * (Z1 - Z0);
                    px[y * W + x] = world.GroundAt(wx, wz) < landY - 1.4f ? Water : Land;
                }
            // parks and greens from the POI outlines (cemetery, playgrounds, pitches)
            if (d.pois != null)
                foreach (var p in d.pois)
                    if (p.p != null && p.p.Length >= 6 && (p.kind == "cemetery" || p.kind == "playground" || p.kind == "pitch" || p.kind == "kita"))
                        FillPoly(px, W, H, WorldBuilder.Poly(p.p), Park);
            // piers
            if (d.piers != null)
                foreach (var p in d.piers)
                    for (int i = 0; i + 3 < p.p.Length; i += 2)
                        Line(px, W, H, new Vector2(p.p[i], p.p[i + 1]), new Vector2(p.p[i + 2], p.p[i + 3]), Mathf.Max(1.5f, p.w), new Color(0.6f, 0.5f, 0.4f));
            // streets: casing first, then the fill; paths thinner and sandy
            if (d.roads != null)
            {
                foreach (bool fill in new[] { false, true })
                    foreach (var r in d.roads)
                    {
                        if (r.area == 1 || r.p == null) continue;
                        bool path = r.hw == "footway" || r.hw == "path" || r.hw == "cycleway" || r.hw == "steps" || r.hw == "track" || r.hw == "pedestrian";
                        float w = path ? 2f : Mathf.Max(4f, r.w);
                        for (int i = 0; i + 3 < r.p.Length; i += 2)
                        {
                            var a = new Vector2(r.p[i], r.p[i + 1]); var b = new Vector2(r.p[i + 2], r.p[i + 3]);
                            if (!fill && !path) Line(px, W, H, a, b, w + 2.5f, RoadEdge);
                            if (fill) Line(px, W, H, a, b, w, path ? Path : Road);
                        }
                    }
            }
            // the Ringbahn
            if (d.rails != null)
                foreach (var r in d.rails)
                    for (int i = 0; i + 3 < r.p.Length; i += 2)
                        Line(px, W, H, new Vector2(r.p[i], r.p[i + 1]), new Vector2(r.p[i + 2], r.p[i + 3]), 2.5f, Rail);
            // buildings, with an outline; the shops you can walk into in orange
            var shopIds = new HashSet<long>();
            foreach (var s in Shops.All) shopIds.Add(s.building);
            foreach (var b in d.buildings)
            {
                var poly = WorldBuilder.Poly(b.p);
                if (poly.Count < 3) continue;
                Color c = shopIds.Contains(b.id) ? Shop : b.type == "church" ? new Color(0.7f, 0.6f, 0.55f) : Building;
                FillPoly(px, W, H, poly, c);
                for (int i = 0; i < poly.Count; i++) Line(px, W, H, poly[i], poly[(i + 1) % poly.Count], 0.9f, c * 0.75f);
            }
            // Alt-Stralau 13–15 (built from the floor plans, not in the OSM list)
            for (int i = 0; i < Site.Houses.Length; i++)
            {
                var hb = Site.Offset(Site.HouseBounds, Site.Houses[i].origin);
                var corners = new List<Vector2>();
                foreach (var l in new[] { new Vector2(hb.xMin, hb.yMin), new Vector2(hb.xMax, hb.yMin), new Vector2(hb.xMax, hb.yMax), new Vector2(hb.xMin, hb.yMax) })
                {
                    var w3 = Site.ToWorld(l.x, 0, l.y);
                    corners.Add(new Vector2(w3.x, w3.z));
                }
                FillPoly(px, W, H, corners, new Color(0.85f, 0.25f, 0.25f));
            }
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);

            // street names: one label per street, on its longest segment inside the map
            streets.Clear();
            var best = new Dictionary<string, (float len, Vector2 mid, float ang, float w)>();
            if (d.roads != null)
                foreach (var r in d.roads)
                {
                    if (string.IsNullOrEmpty(r.name) || r.p == null) continue;
                    for (int i = 0; i + 3 < r.p.Length; i += 2)
                    {
                        var a = new Vector2(r.p[i], r.p[i + 1]); var b = new Vector2(r.p[i + 2], r.p[i + 3]);
                        var m = (a + b) / 2;
                        if (m.x < X0 + 20 || m.x > X1 - 20 || m.y < Z0 + 20 || m.y > Z1 - 20) continue;
                        float len = (b - a).magnitude;
                        if (!best.TryGetValue(r.name, out var cur) || len > cur.len)
                        {
                            float ang = Mathf.Atan2(-(b.y - a.y), b.x - a.x) * Mathf.Rad2Deg;   // screen y points down
                            if (ang > 90f) ang -= 180f; else if (ang < -90f) ang += 180f;
                            best[r.name] = (len, m, ang, r.w);
                        }
                    }
                }
            foreach (var kv in best) streets.Add((kv.Key, kv.Value.mid, kv.Value.ang, kv.Value.w > 8f ? 13 : 11));

            // places: the walk-in shops, cafés, restaurants, kitas, the church, the Sportplatz, stops, landmarks
            places.Clear();
            foreach (var s in Shops.All) places.Add((s.name, s.c, new Color(0.75f, 0.25f, 0.05f)));
            if (d.pois != null)
                foreach (var p in d.pois)
                {
                    if (string.IsNullOrEmpty(p.name)) continue;
                    if (Shops.Find(p.name) != null) continue;
                    Color c = p.kind switch
                    {
                        "cafe" => new Color(0.55f, 0.3f, 0.1f),
                        "restaurant" => new Color(0.7f, 0.15f, 0.1f),
                        "kita" => new Color(0.85f, 0.45f, 0.05f),
                        "playground" => new Color(0.2f, 0.5f, 0.2f),
                        "pitch" => new Color(0.15f, 0.45f, 0.2f),
                        "cemetery" => new Color(0.3f, 0.35f, 0.3f),
                        "memorial" => new Color(0.4f, 0.3f, 0.45f),
                        _ => new Color(0.2f, 0.25f, 0.4f),
                    };
                    places.Add((p.name, new Vector2(p.x, p.z), c));
                }
            foreach (var b in d.buildings)
                if (!string.IsNullOrEmpty(b.name) && b.p.Length >= 6 && (b.type == "church" || b.type == "school" || b.type == "office" || b.name.Contains("Treptowers")))
                {
                    Vector2 c = Vector2.zero; int n = b.p.Length / 2;
                    for (int i = 0; i < b.p.Length; i += 2) c += new Vector2(b.p[i], b.p[i + 1]);
                    places.Add((b.name, c / n, new Color(0.25f, 0.2f, 0.2f)));
                }
            var home = Site.ToWorld(Site.Houses[0].origin.x, 0, Site.Houses[0].origin.y);
            places.Add(("HOME · Alt-Stralau 13", new Vector2(home.x, home.z), new Color(0.75f, 0.1f, 0.1f)));
            places.Add(("Hafen Treptow · kiosks", new Vector2(-330f, -79f), new Color(0.55f, 0.3f, 0.1f)));
        }

        // ------------------------------------------------------------------ raster helpers
        static void Set(Color32[] px, int W, int H, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            px[y * W + x] = c;
        }

        static void Line(Color32[] px, int W, int H, Vector2 a, Vector2 b, float widthM, Color c)
        {
            Vector2 ta = ToTex(a), tb = ToTex(b);
            float r = Mathf.Max(0.5f, widthM * Res / (X1 - X0) / 2f);
            int x0 = Mathf.FloorToInt(Mathf.Min(ta.x, tb.x) - r), x1 = Mathf.CeilToInt(Mathf.Max(ta.x, tb.x) + r);
            int y0 = Mathf.FloorToInt(Mathf.Min(ta.y, tb.y) - r), y1 = Mathf.CeilToInt(Mathf.Max(ta.y, tb.y) + r);
            if (x1 < 0 || y1 < 0 || x0 >= W || y0 >= H) return;
            Vector2 ab = tb - ta; float l2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(H - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(W - 1, x1); x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - ta, ab) / l2);
                    if ((ta + ab * t - p).sqrMagnitude <= r * r) px[y * W + x] = c;
                }
        }

        static void FillPoly(Color32[] px, int W, int H, List<Vector2> poly, Color c)
        {
            var t = new List<Vector2>(poly.Count);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var p in poly) { var q = ToTex(p); t.Add(q); x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); y0 = Mathf.Min(y0, q.y); y1 = Mathf.Max(y1, q.y); }
            if (x1 < 0 || y1 < 0 || x0 >= W || y0 >= H) return;
            for (int y = Mathf.Max(0, (int)y0); y <= Mathf.Min(H - 1, (int)y1 + 1); y++)
                for (int x = Mathf.Max(0, (int)x0); x <= Mathf.Min(W - 1, (int)x1 + 1); x++)
                    if (Triangulator.PointInPolygon(new Vector2(x + 0.5f, y + 0.5f), t)) px[y * W + x] = c;
        }

        // ------------------------------------------------------------------ drawing
        public static void Draw(GameManager gm, float W, float H)
        {
            if (tex == null) Build();
            if (tex == null) return;
            if (streetStyle == null)
            {
                streetStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
                streetStyle.normal.textColor = new Color(0.25f, 0.25f, 0.3f);
                placeStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
                titleStyle.normal.textColor = Color.white;
                keyStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                keyStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            }
            var e = Event.current;
            // the map panel, centred; world metres -> screen
            var panel = new Rect(60, 70, W - 120, H - 140);
            GUI.color = new Color(0, 0, 0, 0.85f); GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture); GUI.color = Color.white;
            GUI.Label(new Rect(60, 22, 900, 40), "STRALAU · MAP", titleStyle);
            GUI.Label(new Rect(W - 560, 30, 500, 30), "Scroll: zoom · drag: move · M or Esc: close", keyStyle);
            if (panel.Contains(e.mousePosition))
            {
                if (e.type == EventType.ScrollWheel) { zoom = Mathf.Clamp(zoom * (e.delta.y > 0 ? 0.88f : 1.14f), 1f, 6f); e.Use(); }
                if (e.type == EventType.MouseDrag) { pan -= new Vector2(e.delta.x, -e.delta.y) / Scale(panel); e.Use(); }
            }
            float sc = Scale(panel);
            Vector2 centre = new Vector2((X0 + X1) / 2, (Z0 + Z1) / 2) + pan;
            Vector2 S(Vector2 w) => new Vector2(panel.center.x + (w.x - centre.x) * sc, panel.center.y - (w.y - centre.y) * sc);
            GUI.BeginGroup(panel);
            var off = new Vector2(panel.x, panel.y);
            Vector2 tl = S(new Vector2(X0, Z1)) - off, br = S(new Vector2(X1, Z0)) - off;
            GUI.DrawTextureWithTexCoords(new Rect(tl.x, tl.y, br.x - tl.x, br.y - tl.y), tex, new Rect(0, 0, 1, 1));
            // street names (more of them as you zoom in)
            var m0 = GUI.matrix;
            foreach (var s in streets)
            {
                var p = S(s.pos) - off;
                if (p.x < 0 || p.y < 0 || p.x > panel.width || p.y > panel.height) continue;
                if (zoom < 1.6f && s.size < 13 && s.name.Length > 14) continue;
                streetStyle.fontSize = Mathf.RoundToInt(s.size * Mathf.Lerp(1f, 1.3f, (zoom - 1f) / 5f));
                GUIUtility.RotateAroundPivot(s.angle, p);
                GUI.Label(new Rect(p.x - 110, p.y - 9, 220, 18), s.name, streetStyle);
                GUI.matrix = m0;
            }
            // places: a dot and the name
            foreach (var pl in places)
            {
                var p = S(pl.pos) - off;
                if (p.x < 0 || p.y < 0 || p.x > panel.width || p.y > panel.height) continue;
                GUI.color = pl.c; GUI.DrawTexture(new Rect(p.x - 3, p.y - 3, 6, 6), Texture2D.whiteTexture); GUI.color = Color.white;
                if (zoom < 1.5f && !pl.name.StartsWith("HOME") && Shops.Find(pl.name) == null) continue;
                placeStyle.normal.textColor = pl.c;
                GUI.Label(new Rect(p.x + 5, p.y - 8, 220, 16), pl.name, placeStyle);
            }
            // the boat and the rescue ship, then you (an arrow pointing where you face)
            if (gm.BoatPoint != Vector3.zero) Marker(S(new Vector2(gm.BoatPoint.x, gm.BoatPoint.z)) - off, new Color(0.1f, 0.35f, 0.85f), "SPREEPERLE");
            if (gm.RescuePoint != Vector3.zero) Marker(S(new Vector2(gm.RescuePoint.x, gm.RescuePoint.z)) - off, new Color(0.95f, 0.6f, 0.05f), "Rescue ship");
            if (gm.Player != null)
            {
                var pp = gm.Player.transform.position;
                var p = S(new Vector2(pp.x, pp.z)) - off;
                float yaw = gm.Player.transform.eulerAngles.y;
                if (gm.Player.InVehicle && gm.Player.transform.parent != null) yaw = gm.Player.transform.parent.eulerAngles.y;
                GUIUtility.RotateAroundPivot(yaw, p);
                GUI.color = new Color(0.9f, 0.1f, 0.1f);
                GUI.DrawTexture(new Rect(p.x - 7, p.y - 7, 14, 14), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(p.x - 3, p.y - 17, 6, 12), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.matrix = m0;
                placeStyle.normal.textColor = new Color(0.9f, 0.1f, 0.1f);
                GUI.Label(new Rect(p.x + 10, p.y + 2, 120, 16), "YOU", placeStyle);
            }
            GUI.EndGroup();
            // legend
            float lx = 60, ly = H - 58;
            foreach (var (label, c) in new[] { ("Buildings", Building), ("Walk-in shops", Shop), ("Home 13–15", new Color(0.85f, 0.25f, 0.25f)), ("Streets", Road), ("Paths", Path), ("Parks, pitches", Park), ("Water", Water), ("Ringbahn", Rail) })
            {
                GUI.color = c; GUI.DrawTexture(new Rect(lx, ly + 4, 14, 14), Texture2D.whiteTexture); GUI.color = Color.white;
                GUI.Label(new Rect(lx + 20, ly, 140, 22), label, keyStyle);
                lx += 150;
            }
        }

        static float Scale(Rect panel) => Mathf.Min(panel.width / (X1 - X0), panel.height / (Z1 - Z0)) * zoom;

        static void Marker(Vector2 p, Color c, string label)
        {
            GUI.color = c; GUI.DrawTexture(new Rect(p.x - 6, p.y - 6, 12, 12), Texture2D.whiteTexture); GUI.color = Color.white;
            placeStyle.normal.textColor = c;
            GUI.Label(new Rect(p.x + 9, p.y - 8, 160, 16), label, placeStyle);
        }
    }
}
