using UnityEngine;

namespace Stralau.World
{
    /// <summary>
    /// Geometry constants of Alt-Stralau 13 and its underground levels.
    /// Local frame: origin at the building centroid, rotated 30° so that the street
    /// (Alt-Stralau) runs along local +x on the local +z side, the Spree on the local -z side.
    /// </summary>
    public static class Site
    {
        public const float Yaw = 30f;
        public static float GroundY = 2.2f;
        public const float FloorH = 3.0f;
        public const int UpperFloors = 5;     // EG + 5 upper floors = 6 levels (OSM building:levels=6)

        // Underground (levels -1 cellar and -2 garage) share this rectangle
        public static readonly Rect Basement = Rect.MinMaxRect(-17f, -17f, 15f, 17f);
        // Garage ramp trench: ramp runs from z=27 (street level) down to z=1 (garage level)
        public static readonly Rect Trench = Rect.MinMaxRect(-22f, -12f, -17f, 27f);
        public const float RampTopZ = 27f, RampBottomZ = 1f;
        // Paved forecourt slab that hides the terrain pit
        public static readonly Rect Slab = Rect.MinMaxRect(-26f, -21f, 19f, 31f);
        // Interior core rectangle used for the hallway + apartments layout
        public static readonly Rect Hall = Rect.MinMaxRect(-5f, -5f, 5f, 5f);

        public static float LevelY(int level) => GroundY + level * FloorH;

        public static Quaternion Rotation => Quaternion.Euler(0, Yaw, 0);

        public static Vector3 ToWorld(Vector3 local) => Rotation * local;
        public static Vector3 ToWorld(float x, float y, float z) => Rotation * new Vector3(x, y, z);

        public static Vector2 ToLocal2(Vector3 world)
        {
            var l = Quaternion.Inverse(Rotation) * world;
            return new Vector2(l.x, l.z);
        }

        public static bool InRect(Vector3 world, Rect r, float margin = 0f)
        {
            var l = ToLocal2(world);
            return l.x > r.xMin - margin && l.x < r.xMax + margin && l.y > r.yMin - margin && l.y < r.yMax + margin;
        }

        /// <summary>Inside the underground part (where the interior water applies).</summary>
        public static bool InUnderground(Vector3 world) => InRect(world, Basement, 0.3f) || InRect(world, Trench, 0.3f);

        /// <summary>Terrain is lowered here so the basement fits beneath it.</summary>
        public static bool InPit(Vector3 world) => InRect(world, Basement, 0.6f) || InRect(world, Rect.MinMaxRect(Trench.xMin, Trench.yMin, Trench.xMax, RampTopZ - 2f), 0.6f);

        public static bool InSlab(Vector3 world) => InRect(world, Slab);
        public static bool InRampOpening(Vector3 world) => InRect(world, Rect.MinMaxRect(Trench.xMin, RampBottomZ, Trench.xMax, RampTopZ), 0.2f);
    }
}
