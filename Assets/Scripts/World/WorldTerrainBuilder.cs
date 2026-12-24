using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 地形/水面/远山/边界墙生成。
    /// 地形为单张低多边形高度网格（带 MeshCollider），远山为无碰撞远景锥体，
    /// 边界用不可见碰撞墙封边，防止载具驶出可玩区。
    /// </summary>
    public sealed class WorldTerrainBuilder
    {
        private const int GridSegments = 100;

        public int TerrainTriangles { get; private set; }
        public int MountainTriangles { get; private set; }

        public GameObject Build(WorldHeightField hf, WorldMaterialFactory mats, Transform parent)
        {
            GameObject root = new GameObject("World_Terrain");
            root.transform.SetParent(parent, false);

            BuildTerrain(hf, mats, root.transform);
            BuildWater(mats, root.transform);
            BuildMountains(hf, mats, root.transform);
            BuildBoundaryWalls(root.transform);

            return root;
        }

        private void BuildTerrain(WorldHeightField hf, WorldMaterialFactory mats, Transform parent)
        {
            int n = GridSegments + 1;
            List<Vector3> verts = new List<Vector3>(n * n);
            List<Color> colors = new List<Color>(n * n);
            List<int> tris = new List<int>();

            float step = WorldHeightField.WorldSize / GridSegments;

            for (int iz = 0; iz < n; iz++)
            {
                float z = -WorldHeightField.Half + iz * step;
                for (int ix = 0; ix < n; ix++)
                {
                    float x = -WorldHeightField.Half + ix * step;
                    float y = hf.SampleHeight(x, z);
                    verts.Add(new Vector3(x, y, z));
                    colors.Add(VertexColor(hf, x, z, y));
                }
            }

            for (int iz = 0; iz < GridSegments; iz++)
            {
                for (int ix = 0; ix < GridSegments; ix++)
                {
                    int a = iz * n + ix;
                    int b = a + 1;
                    int c = a + n;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(d);
                    tris.Add(a); tris.Add(d); tris.Add(b);
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "Terrain_Mesh";
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            TerrainTriangles = tris.Count / 3;

            GameObject go = new GameObject("TerrainMesh");
            go.transform.SetParent(parent, false);
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mats.TerrainMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            MeshCollider collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = false;
        }

        private void BuildWater(WorldMaterialFactory mats, Transform parent)
        {
            WorldMeshBatch waterBatch = new WorldMeshBatch(WorldMatIds.Water);
            waterBatch.AddQuad(
                new Vector3(-WorldHeightField.Half, WorldHeightField.WaterLevel + 0.05f, -WorldHeightField.Half),
                new Vector3(-WorldHeightField.Half, WorldHeightField.WaterLevel + 0.05f, WorldHeightField.Half),
                new Vector3(WorldHeightField.Half, WorldHeightField.WaterLevel + 0.05f, WorldHeightField.Half),
                new Vector3(WorldHeightField.Half, WorldHeightField.WaterLevel + 0.05f, -WorldHeightField.Half),
                WorldMaterialFactory.Water);
            waterBatch.Build(parent, mats.Get("water", WorldMaterialFactory.Water), "WaterPlane", false);
        }

        private void BuildMountains(WorldHeightField hf, WorldMaterialFactory mats, Transform parent)
        {
            WorldMeshBatch rockBatch = new WorldMeshBatch(WorldMatIds.Rock);
            WorldMeshBatch mistBatch = new WorldMeshBatch(WorldMatIds.Mist);
            MountainTriangles = 0;

            const int peaks = 26;
            for (int i = 0; i < peaks; i++)
            {
                float angle = (i / (float)peaks) * Mathf.PI * 2f;
                float radius = 560f + Hash01(i, 3) * 100f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float height = 60f + Hash01(i, 9) * 60f;
                float baseRadius = 55f + Hash01(i, 17) * 45f;
                Vector3 basePos = new Vector3(x, hf.SampleHeight(Mathf.Clamp(x, -470f, 470f),
                    Mathf.Clamp(z, -470f, 470f)) - 4f, z);
                bool farMist = i % 2 == 0;
                WorldMeshBatch target = farMist ? mistBatch : rockBatch;
                target.AddCone(basePos, baseRadius, height, 6,
                    farMist ? WorldMaterialFactory.Mist : WorldMaterialFactory.Rock);
            }

            GameObject rockGo = rockBatch.Build(parent, mats.Get("rock", WorldMaterialFactory.Rock), "Mountains_Rock", false);
            GameObject mistGo = mistBatch.Build(parent, mats.Get("mist", WorldMaterialFactory.Mist), "Mountains_Mist", false);
            MountainTriangles += rockBatch.TriangleCount + mistBatch.TriangleCount;
        }

        private void BuildBoundaryWalls(Transform parent)
        {
            const float wall = 480f;
            const float thickness = 4f;
            const float height = 30f;

            AddWall(parent, "Wall_N", new Vector3(0, height * 0.5f, -wall),
                new Vector3(WorldHeightField.WorldSize, height, thickness));
            AddWall(parent, "Wall_S", new Vector3(0, height * 0.5f, wall),
                new Vector3(WorldHeightField.WorldSize, height, thickness));
            AddWall(parent, "Wall_W", new Vector3(-wall, height * 0.5f, 0),
                new Vector3(thickness, height, WorldHeightField.WorldSize));
            AddWall(parent, "Wall_E", new Vector3(wall, height * 0.5f, 0),
                new Vector3(thickness, height, WorldHeightField.WorldSize));
        }

        private static void AddWall(Transform parent, string name, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            BoxCollider collider = go.AddComponent<BoxCollider>();
            collider.size = size;
        }

        private static Color VertexColor(WorldHeightField hf, float x, float z, float y)
        {
            float slope = hf.SampleSlopeDeg(x, z);
            if (y < 1f) return WorldMaterialFactory.Earth;
            if (slope > 28f) return WorldMaterialFactory.Rock;
            if (y > 25f) return WorldMaterialFactory.Mist;
            float v = Mathf.PerlinNoise(x * 0.05f, z * 0.05f);
            return Color.Lerp(WorldMaterialFactory.Jade, WorldMaterialFactory.Earth, v * 0.5f);
        }

        private static float Hash01(int i, int seed)
        {
            uint h = (uint)(i * 374761393 + seed * 1442695040);
            h = (h ^ (h >> 13)) * 1274126177;
            h = h ^ (h >> 16);
            return (h & 1023u) / 1023f;
        }
    }
}
