using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>布景材质槽位索引（与 WorldMaterialFactory 配色对应）。</summary>
    public static class WorldMatIds
    {
        public const int Paper = 0;
        public const int Ink = 1;
        public const int Jade = 2;
        public const int Cinnabar = 3;
        public const int Mist = 4;
        public const int Earth = 5;
        public const int Wood = 6;
        public const int Bamboo = 7;
        public const int Rock = 8;
        public const int Water = 9;
        public const int Road = 10;
        public const int Roof = 11;
        public const int Count = 12;
    }

    /// <summary>
    /// 合批网格累加器：把大量低多边形基础体（箱/柱/锥/面）合并进同一网格、同一材质，
    /// 一次性生成 GameObject + MeshRenderer + 可选 MeshCollider，降低 Draw Call 与碰撞体数量。
    /// </summary>
    public sealed class WorldMeshBatch
    {
        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _tris = new List<int>();

        public int MaterialId { get; private set; }
        public int TriangleCount { get; private set; }
        public int VertexCount { get { return _verts.Count; } }

        public WorldMeshBatch(int materialId)
        {
            MaterialId = materialId;
        }

        /// <summary>轴向对齐的箱体（中心、尺寸、绕 Y 偏航、颜色）。</summary>
        public void AddBox(Vector3 center, Vector3 size, float yaw, Color color)
        {
            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;

            Vector3 c0 = RotY(new Vector3(-hx, -hy, -hz), yaw) + center;
            Vector3 c1 = RotY(new Vector3(hx, -hy, -hz), yaw) + center;
            Vector3 c2 = RotY(new Vector3(hx, -hy, hz), yaw) + center;
            Vector3 c3 = RotY(new Vector3(-hx, -hy, hz), yaw) + center;
            Vector3 c4 = RotY(new Vector3(-hx, hy, -hz), yaw) + center;
            Vector3 c5 = RotY(new Vector3(hx, hy, -hz), yaw) + center;
            Vector3 c6 = RotY(new Vector3(hx, hy, hz), yaw) + center;
            Vector3 c7 = RotY(new Vector3(-hx, hy, hz), yaw) + center;

            // 底面、顶面、前、后、右、左（顶点绕序朝外）。
            AddQuad(c0, c1, c2, c3, color);
            AddQuad(c4, c7, c6, c5, color);
            AddQuad(c3, c2, c6, c7, color);
            AddQuad(c0, c4, c5, c1, color);
            AddQuad(c1, c5, c6, c2, color);
            AddQuad(c0, c3, c7, c4, color);
        }

        /// <summary>六段左右的圆柱（底部中心、底/顶半径、高度、颜色）。</summary>
        public void AddCylinder(Vector3 basePos, float rBottom, float rTop, float height,
            int segments, Color color, bool capTop)
        {
            int start = _verts.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float x = Mathf.Cos(a);
                float z = Mathf.Sin(a);
                _verts.Add(basePos + new Vector3(x * rBottom, 0f, z * rBottom));
                _colors.Add(color);
                _verts.Add(basePos + new Vector3(x * rTop, height, z * rTop));
                _colors.Add(color);
            }
            for (int i = 0; i < segments; i++)
            {
                int b0 = start + i * 2;
                int t0 = b0 + 1;
                int b1 = b0 + 2;
                int t1 = b0 + 3;
                AddTri(b0, t1, b1);
                AddTri(b0, t0, t1);
            }
            if (capTop)
            {
                int apex = _verts.Count;
                _verts.Add(basePos + new Vector3(0f, height, 0f));
                _colors.Add(color);
                for (int i = 0; i < segments; i++)
                {
                    int t0 = start + i * 2 + 1;
                    int t1 = start + (i + 1) * 2 + 1;
                    AddTri(apex, t1, t0);
                }
            }
        }

        /// <summary>低多边形圆锥（底部中心、半径、高度、颜色）。</summary>
        public void AddCone(Vector3 basePos, float radius, float height, int segments, Color color)
        {
            AddCylinder(basePos, radius, 0.05f, height, segments, color, false);
        }

        /// <summary>任意四边形。</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int start = _verts.Count;
            _verts.Add(a); _colors.Add(color);
            _verts.Add(b); _colors.Add(color);
            _verts.Add(c); _colors.Add(color);
            _verts.Add(d); _colors.Add(color);
            AddTri(start, start + 1, start + 2);
            AddTri(start, start + 2, start + 3);
        }

        /// <summary>合并生成网格物体挂到 parent 下。</summary>
        public GameObject Build(Transform parent, Material material, string name, bool addCollider)
        {
            if (_verts.Count == 0) return null;

            Mesh mesh = new Mesh();
            mesh.name = name + "_Mesh";
            if (_verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_verts);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            if (addCollider)
            {
                MeshCollider collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.convex = false;
            }
            return go;
        }

        private void AddTri(int a, int b, int c)
        {
            _tris.Add(a);
            _tris.Add(b);
            _tris.Add(c);
            TriangleCount += 1;
        }

        private static Vector3 RotY(Vector3 p, float yaw)
        {
            float c = Mathf.Cos(yaw);
            float s = Mathf.Sin(yaw);
            return new Vector3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c);
        }
    }
}
