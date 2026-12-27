using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stralau.World
{
    /// <summary>
    /// Invisible collision for low fences drawn as flat (cut-out) quads: one merged mesh collider per area, both
    /// windings so it stops you from either side. Keep fences under ~1 m: the player can jump them (Space).
    /// </summary>
    public class FenceColliders
    {
        public const float Height = 0.95f;
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<int> t = new List<int>();
        public int Count { get; private set; }

        public void Add(Vector2 a, Vector2 b, float g, float h = Height, float thick = 0.08f)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 0.01f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * (thick / 2);
            Vector2[] c = { a - n, b - n, b + n, a + n };
            int i0 = v.Count;
            foreach (var p in c) v.Add(new Vector3(p.x, g, p.y));
            foreach (var p in c) v.Add(new Vector3(p.x, g + h, p.y));
            void Q(int p0, int p1, int p2, int p3)
            {
                t.AddRange(new[] { i0 + p0, i0 + p1, i0 + p2, i0 + p0, i0 + p2, i0 + p3 });
                t.AddRange(new[] { i0 + p0, i0 + p2, i0 + p1, i0 + p0, i0 + p3, i0 + p2 });
            }
            for (int k = 0; k < 4; k++) { int k1 = (k + 1) % 4; Q(k, k1, k1 + 4, k + 4); }
            Q(4, 5, 6, 7);
            Count++;
        }

        public void Build(string name, Transform parent)
        {
            if (v.Count == 0) return;
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
