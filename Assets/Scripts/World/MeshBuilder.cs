using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stralau.World
{
    /// <summary>
    /// Accumulates geometry into one mesh with one sub-mesh per material slot.
    /// Everything procedural in the game (buildings, interiors, roads) goes through this,
    /// so the scene stays at a few hundred draw calls.
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<List<int>> tris = new List<List<int>>();
        readonly List<Material> mats = new List<Material>();

        public Matrix4x4 Transform = Matrix4x4.identity;
        public int VertexCount => verts.Count;

        int Slot(Material m)
        {
            int i = mats.IndexOf(m);
            if (i >= 0) return i;
            mats.Add(m);
            tris.Add(new List<int>());
            return mats.Count - 1;
        }

        int V(Vector3 p, Vector3 n, Vector2 uv)
        {
            verts.Add(Transform.MultiplyPoint3x4(p));
            normals.Add(Transform.MultiplyVector(n).normalized);
            uvs.Add(uv);
            return verts.Count - 1;
        }

        /// <summary>Quad a-b-c-d (clockwise seen from the front, Unity convention).</summary>
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                         Vector2 uva, Vector2 uvb, Vector2 uvc, Vector2 uvd)
        {
            var t = tris[Slot(m)];
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i0 = V(a, n, uva), i1 = V(b, n, uvb), i2 = V(c, n, uvc), i3 = V(d, n, uvd);
            t.Add(i0); t.Add(i1); t.Add(i2);
            t.Add(i0); t.Add(i2); t.Add(i3);
        }

        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uvScale = 1f)
        {
            // planar UVs from the quad's own edges (world-metre scale)
            float w = (b - a).magnitude * uvScale, h = (d - a).magnitude * uvScale;
            Quad(m, a, b, c, d, new Vector2(0, 0), new Vector2(0, h), new Vector2(w, h), new Vector2(w, 0));
        }

        public void Triangle(Material m, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            var t = tris[Slot(m)];
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            t.Add(V(a, n, ua)); t.Add(V(b, n, ub)); t.Add(V(c, n, uc));
        }

        /// <summary>Axis aligned box (in builder space) from min/max corners.</summary>
        public void Box(Material m, Vector3 min, Vector3 max, float uvScale = 0.5f, bool top = true, bool bottom = true)
        {
            Vector3 p000 = new Vector3(min.x, min.y, min.z), p100 = new Vector3(max.x, min.y, min.z);
            Vector3 p010 = new Vector3(min.x, max.y, min.z), p110 = new Vector3(max.x, max.y, min.z);
            Vector3 p001 = new Vector3(min.x, min.y, max.z), p101 = new Vector3(max.x, min.y, max.z);
            Vector3 p011 = new Vector3(min.x, max.y, max.z), p111 = new Vector3(max.x, max.y, max.z);
            float sx = max.x - min.x, sy = max.y - min.y, sz = max.z - min.z;
            float s = uvScale;
            // -z face
            Quad(m, p000, p010, p110, p100, new Vector2(min.x * s, min.y * s), new Vector2(min.x * s, max.y * s), new Vector2(max.x * s, max.y * s), new Vector2(max.x * s, min.y * s));
            // +z face
            Quad(m, p101, p111, p011, p001, new Vector2(-max.x * s, min.y * s), new Vector2(-max.x * s, max.y * s), new Vector2(-min.x * s, max.y * s), new Vector2(-min.x * s, min.y * s));
            // -x face
            Quad(m, p001, p011, p010, p000, new Vector2(-max.z * s, min.y * s), new Vector2(-max.z * s, max.y * s), new Vector2(-min.z * s, max.y * s), new Vector2(-min.z * s, min.y * s));
            // +x face
            Quad(m, p100, p110, p111, p101, new Vector2(min.z * s, min.y * s), new Vector2(min.z * s, max.y * s), new Vector2(max.z * s, max.y * s), new Vector2(max.z * s, min.y * s));
            if (top) Quad(m, p010, p011, p111, p110, new Vector2(min.x * s, min.z * s), new Vector2(min.x * s, max.z * s), new Vector2(max.x * s, max.z * s), new Vector2(max.x * s, min.z * s));
            if (bottom) Quad(m, p000, p100, p101, p001, new Vector2(min.x * s, min.z * s), new Vector2(max.x * s, min.z * s), new Vector2(max.x * s, max.z * s), new Vector2(min.x * s, max.z * s));
            _ = sx; _ = sy; _ = sz;
        }

        /// <summary>Closed cylinder along the builder's x axis (x0..x1) around (y, z) = (cy, cz): wheels, drums.</summary>
        public void CylinderX(Material m, float x0, float x1, float cy, float cz, float r, int sides = 20, bool caps = true)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 r0 = new Vector3(0, Mathf.Sin(a0), Mathf.Cos(a0)), r1 = new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1));
                Vector3 c0 = new Vector3(x0, cy, cz), c1 = new Vector3(x1, cy, cz);
                Vector3 p00 = c0 + r0 * r, p01 = c0 + r1 * r, p10 = c1 + r0 * r, p11 = c1 + r1 * r;
                Outward(m, p00, p01, p11, p10, (r0 + r1) * 0.5f);
                if (!caps) continue;
                OutwardTri(m, c0, p00, p01, Vector3.left);
                OutwardTri(m, c1, p10, p11, Vector3.right);
            }
        }

        /// <summary>A wheel on the x axis: round tyre, a silver rim disc and hub on the outer side (outer = sign of side).</summary>
        public void Wheel(Material tyre, Material rim, float side, float xIn, float xOut, float cy, float cz, float r)
        {
            float a = Mathf.Min(xIn, xOut), b = Mathf.Max(xIn, xOut);
            CylinderX(tyre, a, b, cy, cz, r, 20);
            float face = side > 0 ? b : a, s = Mathf.Sign(side);
            // the rim starts a few mm out from the tyre's side face: sharing that plane made them flicker (z-fighting)
            CylinderX(rim, face + s * 0.004f, face + s * 0.016f, cy, cz, r * 0.62f, 16);
            CylinderX(rim, face + s * 0.016f, face + s * 0.034f, cy, cz, r * 0.16f, 10);
        }

        void Outward(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 hint)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0) Quad(m, a, d, c, b, 1f);
            else Quad(m, a, b, c, d, 1f);
        }

        void OutwardTri(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 hint)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), hint) < 0) (b, c) = (c, b);
            Triangle(m, a, b, c, Vector2.zero, Vector2.zero, Vector2.zero);
        }

        /// <summary>Box spanning the segment a→b on the ground plane (thickness across, height up).</summary>
        public void Wall(Material m, Vector2 a, Vector2 b, float y0, float y1, float thickness, float uvScale = 0.5f)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Matrix4x4 saved = Transform;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Transform = saved * Matrix4x4.TRS(new Vector3(a.x, 0, a.y), Quaternion.Euler(0, -ang, 0), Vector3.one);
            Box(m, new Vector3(0, y0, -thickness / 2), new Vector3(len, y1, thickness / 2), uvScale);
            Transform = saved;
        }

        /// <summary>Sloped slab from (a at y0) to (b at y1), width across.</summary>
        public void Ramp(Material m, Vector3 a, Vector3 b, float width, float thickness)
        {
            Vector3 dir = b - a;
            Vector3 flat = new Vector3(dir.x, 0, dir.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, flat) * (width / 2);
            Vector3 down = Vector3.down * thickness;
            Vector3 a0 = a - side, a1 = a + side, b0 = b - side, b1 = b + side;
            Quad(m, a0, b0, b1, a1, 0.5f);                                  // top
            Quad(m, a1 + down, b1 + down, b0 + down, a0 + down, 0.5f);      // bottom
            Quad(m, a0 + down, b0 + down, b0, a0, 0.5f);                    // left side
            Quad(m, a1, b1, b1 + down, a1 + down, 0.5f);                    // right side
            Quad(m, b0 + down, b1 + down, b1, b0, 0.5f);                    // far end
            Quad(m, a0, a1, a1 + down, a0 + down, 0.5f);                    // near end
        }

        /// <summary>Flat polygon (counter-clockwise in x/z) facing up or down, triangulated by ear clipping.</summary>
        public void Polygon(Material m, IList<Vector2> poly, float y, bool faceUp, float uvScale = 0.25f)
        {
            var idx = Triangulator.Triangulate(poly);
            var t = tris[Slot(m)];
            Vector3 n = faceUp ? Vector3.up : Vector3.down;
            int start = verts.Count;
            for (int i = 0; i < poly.Count; i++)
                V(new Vector3(poly[i].x, y, poly[i].y), n, poly[i] * uvScale);
            for (int i = 0; i < idx.Count; i += 3)
            {
                // Triangulator returns CCW in x/z which is clockwise seen from above in Unity's left-handed y-up view
                if (faceUp) { t.Add(start + idx[i]); t.Add(start + idx[i + 2]); t.Add(start + idx[i + 1]); }
                else { t.Add(start + idx[i]); t.Add(start + idx[i + 1]); t.Add(start + idx[i + 2]); }
            }
        }

        public bool IsEmpty => verts.Count == 0;

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        public GameObject Build(string name, Transform parent, bool collider, int layer = 0)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            if (IsEmpty) return go;
            var mesh = ToMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats.ToArray();
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
            return go;
        }
    }
}
