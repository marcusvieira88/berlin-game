using System;
using UnityEngine;

namespace Stralau.World
{
    /// <summary>Mirror of Assets/Resources/World/world.json (written by Tools/osm_to_unity.py).</summary>
    [Serializable]
    public class WorldData
    {
        public Origin origin;
        public Bounds2 bounds;
        public TerrainInfo terrain;
        public Neck neck;
        public MainInfo main;
        public BuildingData[] buildings;
        public RoadData[] roads;
        public PierData[] piers;
        public float[] trees;
        public PlaceData[] pois;
        public StopData[] stops;
        public RailData[] rails;
        public LineData[] sbahn;

        public static WorldData Load()
        {
            var ta = Resources.Load<TextAsset>("World/world");
            return JsonUtility.FromJson<WorldData>(ta.text);
        }
    }

    [Serializable] public class Origin { public double lat, lon; }
    [Serializable] public class Bounds2 { public float xMin, xMax, zMin, zMax; }
    [Serializable] public class TerrainInfo { public int res; public float minY, height, landY; }
    [Serializable] public class Neck { public float ax, az, bx, bz, w; }
    [Serializable] public class MainInfo { public string addr; public int levels; public float[] p; }

    [Serializable]
    public class BuildingData
    {
        public long id;
        public string type, name, addr, roof, col, rcol;
        public float h;
        public int lv, rlv;
        public float[] p;
    }

    [Serializable]
    public class RoadData
    {
        public long id;
        public string hw, name, surf;
        public float w;
        public int bridge, layer, area;
        // pavement and bike path per side (OSM left/right of the way's direction): yes/no/separate, track/lane/separate/no
        public string swl, swr, cwl, cwr, fw;
        public float cwlw, cwrw;
        public float[] p;
    }

    [Serializable]
    public class PierData
    {
        public long id;
        public int closed;
        public float w;
        public float[] p;
    }

    /// <summary>A café, kita, playground, pitch, memorial... on the peninsula (OpenStreetMap).</summary>
    [Serializable]
    public class PlaceData
    {
        public long id;
        public string kind, name, sport;
        public float x, z;
        public float[] p;
    }

    [Serializable] public class StopData { public string name, shelter; public float x, z; }
    [Serializable] public class RailData { public string kind; public bool bridge; public float[] p; }
    [Serializable] public class LineData { public float[] p; }
}
