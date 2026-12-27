using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Geometry of Alt-Stralau 13–15 (the three identical houses from the architect's plans) and the
    /// shared underground car park.
    /// Local frame: origin at the centroid of Alt-Stralau 13, rotated 30° so that the street
    /// (Alt-Stralau) runs along local +x on the +z side and the Spree lies on the -z side.
    /// Houses 13, 14, 15 stand in a row along +x ("Haus 3", "Haus 2", "Haus 1" in the plans).
    /// </summary>
    public static class Site
    {
        public const float Yaw = 30f;
        public static float GroundY = 2.2f;

        // storey levels from the section drawing (metres relative to ground floor ±0.00)
        //  -2 garage -3.85 · -1 cellar -2.50 · EG 0 · 1.OG 2.75 · 2.OG 5.50 · 3.OG 8.25 · 4.OG 11.00 · DG 14.05 · roof 16.80
        static readonly float[] Levels = { -3.85f, -2.50f, 0f, 2.75f, 5.50f, 8.25f, 11.00f, 14.05f, 16.80f };
        public const int TopFloor = 5;            // DG (Dachgeschoss)
        public const int Roof = 6;
        public static float LevelY(int level) => GroundY + Levels[Mathf.Clamp(level, -2, Roof) + 2];
        public static float StoreyH(int level) => LevelY(level + 1) - LevelY(level);

        public static string FloorName(int level) => level switch
        {
            -2 => "Tiefgarage (-2)", -1 => "Keller (-1)", 0 => "EG", 5 => "DG", _ => $"{level}.OG"
        };

        // the three houses: number, house index in the plans, local origin (centroid of the OSM footprint)
        public static readonly (int number, int planHouse, Vector2 origin)[] Houses =
        {
            (13, 3, new Vector2(0f, 0f)),
            (14, 2, new Vector2(41.22f, -1.89f)),
            (15, 1, new Vector2(81.75f, -2.87f)),
        };
        public static readonly Rect HouseBounds = Rect.MinMaxRect(-13.8f, -15.8f, 14.3f, 16.1f);   // relative to a house origin

        // underground parts (local frame of house 13)
        // Every house has its own stair tower down to -1 and a "Schleuse" (fire lock) into the shared car park.
        // Cars drive in down the ramp next to Alt-Stralau 13 and leave up the ramp next to Alt-Stralau 15.
        public static readonly Rect Cellar = Rect.MinMaxRect(-14.3f, -16.3f, 14.8f, 16.6f);         // full cellar under house 13
        public static Rect TowerCellar(int house) => Offset(Rect.MinMaxRect(-2.9f, 8.4f, 4.7f, 16.6f), Houses[house].origin);
        public static Rect Schleuse(int house)
        {
            var o = Houses[house].origin;
            return Rect.MinMaxRect(o.x - 2.85f, o.y + 15.6f, o.x - 0.45f, Garage.yMin);   // 2.4 m wide
        }
        public static readonly Rect Garage = Rect.MinMaxRect(-22f, 19.5f, 95f, 29.5f);
        /// <summary>The Fahrradraum behind the north wall of the garage, between the two ramps.</summary>
        public static readonly Rect BikeRoom = Rect.MinMaxRect(24f, 29.5f, 34f, 33.4f);
        // ramps: lane open to the sky (descending from topX to bottomX) + covered turn block at garage level
        public static readonly (string name, Rect lane, float topX, float bottomX, Rect turn)[] Ramps =
        {
            ("EINFAHRT", Rect.MinMaxRect(-13f, 29.5f, 12f, 33.5f), 12f, -13f, Rect.MinMaxRect(-22f, 29.5f, -13f, 33.5f)),
            ("AUSFAHRT", Rect.MinMaxRect(61f, 29.5f, 86f, 33.5f), 61f, 86f, Rect.MinMaxRect(86f, 29.5f, 95f, 33.5f)),
        };
        public static readonly Rect UndergroundBounds = Rect.MinMaxRect(-22.3f, -16.6f, 95.3f, 33.8f);
        // paved courtyard / forecourt slab around everything (hides the terrain pit)
        public static readonly Rect Slab = Rect.MinMaxRect(-25.6f, -20f, 99f, 37f);
        // stair tower of a house (relative to its origin) and the opening the stairs need in every slab
        public static readonly Rect Tower = Rect.MinMaxRect(-2.5f, 10.8f, 4.3f, 16f);
        public static readonly Rect StairHole = Rect.MinMaxRect(-1.0f, 12.4f, 3.95f, 15.5f);

        public static Rect Offset(Rect r, Vector2 o) => Rect.MinMaxRect(r.xMin + o.x, r.yMin + o.y, r.xMax + o.x, r.yMax + o.y);

        static bool InUndergroundLocal(Vector2 l, float m, bool pit)
        {
            if (InRect(l, Cellar, m) || InRect(l, Garage, m) || InRect(l, BikeRoom, m)) return true;
            for (int i = 0; i < Houses.Length; i++)
                if (InRect(l, Schleuse(i), m) || InRect(l, TowerCellar(i), m)) return true;
            foreach (var r in Ramps)
            {
                // the terrain mesh is coarse: give the open ramp lanes a wider pit so no terrain triangle pokes
                // through the ramp walls (still well inside the courtyard slab)
                float rm = pit ? m + 1.9f : m;
                if (InRect(l, r.turn, rm)) return true;
                if (InRect(l, r.lane, rm)) return true;
            }
            return false;
        }

        public static Quaternion Rotation => Quaternion.Euler(0, Yaw, 0);
        public static Vector3 ToWorld(Vector3 local) => Rotation * local;
        public static Vector3 ToWorld(float x, float y, float z) => Rotation * new Vector3(x, y, z);

        public static Vector2 ToLocal2(Vector3 world)
        {
            var l = Quaternion.Inverse(Rotation) * world;
            return new Vector2(l.x, l.z);
        }

        public static bool InRect(Vector2 l, Rect r, float margin = 0f) =>
            l.x > r.xMin - margin && l.x < r.xMax + margin && l.y > r.yMin - margin && l.y < r.yMax + margin;
        public static bool InRect(Vector3 world, Rect r, float margin = 0f) => InRect(ToLocal2(world), r, margin);

        /// <summary>Inside the underground part (where the interior water applies).</summary>
        public static bool InUnderground(Vector3 world) => InUndergroundLocal(ToLocal2(world), 0.3f, false);

        /// <summary>Terrain is lowered here so the cellars and the car park fit beneath it.</summary>
        public static bool InPit(Vector3 world) => InUndergroundLocal(ToLocal2(world), 0.6f, true);

        public static bool InSlab(Vector3 world) => InRect(world, Slab);
        public static bool InRampOpening(Vector3 world)
        {
            var l = ToLocal2(world);
            foreach (var r in Ramps) if (InRect(l, r.lane, 0.2f)) return true;
            return false;
        }

        /// <summary>Which house (0..2) a point is inside (footprint bounds), or -1.</summary>
        public static int HouseAt(Vector3 world, float margin = 0f)
        {
            var l = ToLocal2(world);
            for (int i = 0; i < Houses.Length; i++)
                if (InRect(l - Houses[i].origin, HouseBounds, margin)) return i;
            return -1;
        }

        /// <summary>Storey index at a height (for HUD and logic). -2..6.</summary>
        public static int LevelAt(float y)
        {
            for (int l = Roof; l >= -2; l--) if (y > LevelY(l) - 0.6f) return l;
            return -2;
        }
    }
}
