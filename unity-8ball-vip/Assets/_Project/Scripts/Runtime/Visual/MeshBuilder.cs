using System.Collections.Generic;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Small helper for building procedural meshes. Every triangle is given the normal it should face, and the
    /// winding is fixed automatically, so shapes are always visible from the outside.
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _t = new List<int>();

        public int VertexCount => _v.Count;
        public Vector3 GetVertex(int i) => _v[i];

        public int AddVertex(Vector3 p, Vector3 n, Vector2 uv)
        {
            _v.Add(p);
            _n.Add(n);
            _uv.Add(uv);
            return _v.Count - 1;
        }

        /// <summary>Adds a triangle, flipping the winding if it would face away from facing.</summary>
        public void AddTriangle(int a, int b, int c, Vector3 facing)
        {
            Vector3 cross = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
            if (Vector3.Dot(cross, facing) < 0) { int tmp = b; b = c; c = tmp; }
            _t.Add(a); _t.Add(b); _t.Add(c);
        }

        /// <summary>Flat shaded quad a-b-c-d (in order around the edge).</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uvScale)
        {
            normal = normal.normalized;
            float w = Vector3.Distance(a, b) * uvScale.x;
            float h = Vector3.Distance(a, d) * uvScale.y;
            int i0 = AddVertex(a, normal, new Vector2(0, 0));
            int i1 = AddVertex(b, normal, new Vector2(w, 0));
            int i2 = AddVertex(c, normal, new Vector2(w, h));
            int i3 = AddVertex(d, normal, new Vector2(0, h));
            AddTriangle(i0, i1, i2, normal);
            AddTriangle(i0, i2, i3, normal);
        }

        /// <summary>Axis aligned box given its centre and size.</summary>
        public void AddBox(Vector3 center, Vector3 size, float uvScale = 1f)
        {
            Vector3 h = size * 0.5f;
            Vector3[] c =
            {
                center + new Vector3(-h.x, -h.y, -h.z), center + new Vector3(h.x, -h.y, -h.z),
                center + new Vector3(h.x, h.y, -h.z), center + new Vector3(-h.x, h.y, -h.z),
                center + new Vector3(-h.x, -h.y, h.z), center + new Vector3(h.x, -h.y, h.z),
                center + new Vector3(h.x, h.y, h.z), center + new Vector3(-h.x, h.y, h.z)
            };
            var s = new Vector2(uvScale, uvScale);
            AddQuad(c[0], c[1], c[2], c[3], Vector3.back, s);
            AddQuad(c[5], c[4], c[7], c[6], Vector3.forward, s);
            AddQuad(c[4], c[0], c[3], c[7], Vector3.left, s);
            AddQuad(c[1], c[5], c[6], c[2], Vector3.right, s);
            AddQuad(c[3], c[2], c[6], c[7], Vector3.up, s);
            AddQuad(c[4], c[5], c[1], c[0], Vector3.down, s);
        }

        /// <summary>Extrudes a 2D cross section (x = across, y = up) along the path from start to end.</summary>
        public void AddPrism(Vector3 start, Vector3 end, Vector3 across, IList<Vector2> section, bool capEnds, float uvScale = 1f)
        {
            Vector3 along = (end - start).normalized;
            across = across.normalized;
            Vector3 up = Vector3.up;
            int n = section.Count;
            Vector3 centroid = Vector3.zero;
            foreach (var s in section) centroid += across * s.x + up * s.y;
            centroid /= n;
            Vector3 mid = (start + end) * 0.5f + centroid;

            for (int i = 0; i < n; i++)
            {
                Vector2 s0 = section[i];
                Vector2 s1 = section[(i + 1) % n];
                Vector3 o0 = across * s0.x + up * s0.y;
                Vector3 o1 = across * s1.x + up * s1.y;
                Vector3 a = start + o0, b = start + o1, c = end + o1, d = end + o0;
                Vector3 normal = Vector3.Cross(b - a, along);
                if (Vector3.Dot(normal, (a + b + c + d) * 0.25f - mid) < 0) normal = -normal;
                AddQuad(a, b, c, d, normal, new Vector2(uvScale, uvScale));
            }

            if (!capEnds) return;
            for (int e = 0; e < 2; e++)
            {
                Vector3 basePoint = e == 0 ? start : end;
                Vector3 normal = e == 0 ? -along : along;
                int first = -1;
                var idx = new int[n];
                for (int i = 0; i < n; i++)
                {
                    Vector2 s = section[i];
                    idx[i] = AddVertex(basePoint + across * s.x + up * s.y, normal, new Vector2(s.x, s.y) * uvScale);
                    if (first < 0) first = idx[i];
                }
                for (int i = 1; i < n - 1; i++) AddTriangle(idx[0], idx[i], idx[i + 1], normal);
            }
        }

        /// <summary>Smooth UV sphere with equirectangular mapping (u = longitude, v = latitude).</summary>
        public void AddSphere(float radius, int segments, int rings)
        {
            int start = _v.Count;
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float lat = Mathf.Lerp(-Mathf.PI / 2, Mathf.PI / 2, v);
                for (int s = 0; s <= segments; s++)
                {
                    float u = (float)s / segments;
                    float lon = u * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    AddVertex(dir * radius, dir, new Vector2(u, v));
                }
            }
            int row = segments + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = start + r * row + s;
                    int b = a + 1;
                    int c = a + row + 1;
                    int d = a + row;
                    Vector3 facing = (_v[a] + _v[c]).normalized;
                    if (r != 0) AddTriangle(a, b, c, facing);
                    if (r != rings - 1) AddTriangle(a, c, d, facing);
                }
            }
        }

        /// <summary>Smooth cylinder or cone along local +Z from z0 to z1.</summary>
        public void AddCylinder(float z0, float z1, float r0, float r1, int segments, bool capStart, bool capEnd)
        {
            int start = _v.Count;
            float slope = (r0 - r1) / Mathf.Max(0.0001f, z1 - z0);
            for (int ring = 0; ring < 2; ring++)
            {
                float z = ring == 0 ? z0 : z1;
                float r = ring == 0 ? r0 : r1;
                for (int s = 0; s <= segments; s++)
                {
                    float a = (float)s / segments * Mathf.PI * 2f;
                    var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    var normal = (radial + new Vector3(0, 0, slope)).normalized;
                    AddVertex(radial * r + new Vector3(0, 0, z), normal, new Vector2((float)s / segments, ring));
                }
            }
            int row = segments + 1;
            for (int s = 0; s < segments; s++)
            {
                int a = start + s, b = a + 1, c = a + row + 1, d = a + row;
                Vector3 facing = (_n[a] + _n[b]).normalized;
                AddTriangle(a, b, c, facing);
                AddTriangle(a, c, d, facing);
            }
            if (capStart) AddDisc(z0, r0, segments, Vector3.back);
            if (capEnd) AddDisc(z1, r1, segments, Vector3.forward);
        }

        private void AddDisc(float z, float r, int segments, Vector3 normal)
        {
            int center = AddVertex(new Vector3(0, 0, z), normal, new Vector2(0.5f, 0.5f));
            int first = _v.Count;
            for (int s = 0; s <= segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                AddVertex(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z), normal,
                    new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int s = 0; s < segments; s++) AddTriangle(center, first + s, first + s + 1, normal);
        }

        /// <summary>Vertical tube (ring) around a point: inner and outer walls plus a top face.</summary>
        public void AddRing(Vector3 center, float innerRadius, float outerRadius, float bottom, float top, int segments, bool innerWall = true,
            System.Func<Vector3, bool> include = null)
        {
            for (int s = 0; s < segments; s++)
            {
                float a0 = (float)s / segments * Mathf.PI * 2f;
                float a1 = (float)(s + 1) / segments * Mathf.PI * 2f;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 mid = (d0 + d1).normalized;
                if (include != null && !include(mid)) continue;
                // Outer wall
                AddQuadSmooth(center + d0 * outerRadius + Vector3.up * bottom, center + d1 * outerRadius + Vector3.up * bottom,
                    center + d1 * outerRadius + Vector3.up * top, center + d0 * outerRadius + Vector3.up * top, d0, d1, mid);
                // Inner wall (faces the hole)
                if (innerWall)
                    AddQuadSmooth(center + d0 * innerRadius + Vector3.up * bottom, center + d1 * innerRadius + Vector3.up * bottom,
                        center + d1 * innerRadius + Vector3.up * top, center + d0 * innerRadius + Vector3.up * top, -d0, -d1, -mid);
                // Top
                AddQuad(center + d0 * innerRadius + Vector3.up * top, center + d1 * innerRadius + Vector3.up * top,
                    center + d1 * outerRadius + Vector3.up * top, center + d0 * outerRadius + Vector3.up * top, Vector3.up, Vector2.one * 4f);
            }
        }

        private void AddQuadSmooth(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 facing)
        {
            int i0 = AddVertex(a, na, new Vector2(0, 0));
            int i1 = AddVertex(b, nb, new Vector2(1, 0));
            int i2 = AddVertex(c, nb, new Vector2(1, 1));
            int i3 = AddVertex(d, na, new Vector2(0, 1));
            AddTriangle(i0, i1, i2, facing);
            AddTriangle(i0, i2, i3, facing);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        public static GameObject CreateObject(string name, Mesh mesh, Material material, Transform parent, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }
    }
}
