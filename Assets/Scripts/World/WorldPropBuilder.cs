using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 村落、山门、竹林、树木、岩石、茶亭与探索点锚点生成。
    /// 静态布景按材质合批为少量网格；锚点为独立 Transform 供任务/沙盒模块探测。
    /// 所有放置点先经高度场安全校验，落水/陡坡位置自动跳过。
    /// </summary>
    public sealed class WorldPropBuilder
    {
        public List<Transform> DiscoveryAnchors { get; private set; }
        public int PropTriangles { get; private set; }

        public GameObject Build(WorldHeightField hf, WorldMaterialFactory mats,
            WorldRoadBuilder roads, Transform parent)
        {
            GameObject root = new GameObject("World_Props");
            root.transform.SetParent(parent, false);
            DiscoveryAnchors = new List<Transform>();
            PropTriangles = 0;

            BuildVillage(hf, mats, root.transform);
            BuildGate(hf, mats, roads, root.transform);
            BuildBambooGrove(hf, mats, root.transform);
            BuildNatureScatter(hf, mats, root.transform);
            BuildPavilion(hf, mats, roads, root.transform);
            BuildDiscoveryAnchors(hf, mats, roads, root.transform);

            return root;
        }

        // ---- 村落 ----

        private void BuildVillage(WorldHeightField hf, WorldMaterialFactory mats, Transform parent)
        {
            WorldMeshBatch houseBatch = new WorldMeshBatch(WorldMatIds.Wood);
            WorldMeshBatch roofBatch = new WorldMeshBatch(WorldMatIds.Roof);
            WorldMeshBatch doorBatch = new WorldMeshBatch(WorldMatIds.Cinnabar);

            const int houses = 12;
            for (int i = 0; i < houses; i++)
            {
                float angle = (i / (float)houses) * Mathf.PI * 2f + (Hash01(i, 4) - 0.5f) * 0.3f;
                float radius = 44f + Hash01(i, 8) * 18f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                if (!hf.IsSafe(x, z, WorldHeightField.SafeSlopeDeg)) continue;

                Vector3 ground = hf.GroundPoint(x, z, 0f);
                float yaw = -angle + Mathf.PI * 0.5f;
                houseBatch.AddBox(ground + new Vector3(0f, 1.75f, 0f),
                    new Vector3(6f, 3.5f, 5f), yaw, WorldMaterialFactory.Wood);
                roofBatch.AddBox(ground + new Vector3(0f, 3.8f, 0f),
                    new Vector3(6.8f, 0.6f, 5.8f), yaw, WorldMaterialFactory.Roof);
                doorBatch.AddBox(ground + new Vector3(0f, 1f, 2.55f),
                    new Vector3(1.2f, 2f, 0.15f), yaw, WorldMaterialFactory.Cinnabar);
            }

            FinishBatch(houseBatch, mats.Get("wood", WorldMaterialFactory.Wood), parent, "Village_Houses", true);
            FinishBatch(roofBatch, mats.Get("roof", WorldMaterialFactory.Roof), parent, "Village_Roofs", false);
            FinishBatch(doorBatch, mats.Get("cinnabar", WorldMaterialFactory.Cinnabar), parent, "Village_Doors", false);
        }

        // ---- 山门 ----

        private void BuildGate(WorldHeightField hf, WorldMaterialFactory mats, WorldRoadBuilder roads, Transform parent)
        {
            Vector2 end = roads.GateRoadEnd;
            if (!hf.IsSafe(end.x, end.y, WorldHeightField.SafeSlopeDeg)) return;
            Vector3 ground = hf.GroundPoint(end.x, end.y, 0f);

            WorldMeshBatch pillarBatch = new WorldMeshBatch(WorldMatIds.Wood);
            WorldMeshBatch beamBatch = new WorldMeshBatch(WorldMatIds.Roof);

            pillarBatch.AddBox(ground + new Vector3(-4f, 3.5f, 0f),
                new Vector3(1.2f, 7f, 1.2f), 0f, WorldMaterialFactory.Wood);
            pillarBatch.AddBox(ground + new Vector3(4f, 3.5f, 0f),
                new Vector3(1.2f, 7f, 1.2f), 0f, WorldMaterialFactory.Wood);
            beamBatch.AddBox(ground + new Vector3(0f, 6.4f, 0f),
                new Vector3(10.4f, 1.4f, 1.4f), 0f, WorldMaterialFactory.Roof);
            beamBatch.AddBox(ground + new Vector3(0f, 7.4f, 0f),
                new Vector3(11f, 0.7f, 2.4f), 0f, WorldMaterialFactory.Roof);

            FinishBatch(pillarBatch, mats.Get("wood", WorldMaterialFactory.Wood), parent, "Gate_Pillars", true);
            FinishBatch(beamBatch, mats.Get("roof", WorldMaterialFactory.Roof), parent, "Gate_Beam", false);
        }

        // ---- 竹林 ----

        private void BuildBambooGrove(WorldHeightField hf, WorldMaterialFactory mats, Transform parent)
        {
            WorldMeshBatch bambooBatch = new WorldMeshBatch(WorldMatIds.Bamboo);
            const int stalks = 70;
            const float centerX = 225f;
            const float centerZ = 90f;

            for (int i = 0; i < stalks; i++)
            {
                float a = Hash01(i, 21) * Mathf.PI * 2f;
                float r = Mathf.Sqrt(Hash01(i, 22));
                float x = centerX + Mathf.Cos(a) * r * 24f;
                float z = centerZ + Mathf.Sin(a) * r * 18f;
                if (!hf.IsSafe(x, z, WorldHeightField.SafeSlopeDeg)) continue;
                Vector3 basePos = hf.GroundPoint(x, z, 0f);
                float height = 7f + Hash01(i, 23) * 3f;
                bambooBatch.AddCylinder(basePos, 0.12f, 0.1f, height, 5,
                    WorldMaterialFactory.Bamboo, true);
            }

            FinishBatch(bambooBatch, mats.Get("bamboo", WorldMaterialFactory.Bamboo), parent, "BambooGrove", false);
        }

        // ---- 散树与岩石 ----

        private void BuildNatureScatter(WorldHeightField hf, WorldMaterialFactory mats, Transform parent)
        {
            WorldMeshBatch trunkBatch = new WorldMeshBatch(WorldMatIds.Wood);
            WorldMeshBatch leafBatch = new WorldMeshBatch(WorldMatIds.Jade);
            WorldMeshBatch rockBatch = new WorldMeshBatch(WorldMatIds.Rock);

            const int trees = 28;
            for (int i = 0; i < trees; i++)
            {
                float angle = Hash01(i, 31) * Mathf.PI * 2f;
                float radius = 120f + Hash01(i, 32) * 150f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                if (!hf.IsSafe(x, z, WorldHeightField.SafeSlopeDeg)) continue;
                Vector3 basePos = hf.GroundPoint(x, z, 0f);
                trunkBatch.AddCylinder(basePos, 0.18f, 0.14f, 1.6f, 5,
                    WorldMaterialFactory.Wood, false);
                leafBatch.AddCone(basePos + new Vector3(0f, 1.6f, 0f), 1.6f, 3.2f, 6,
                    WorldMaterialFactory.Jade);
            }

            const int rocks = 18;
            for (int i = 0; i < rocks; i++)
            {
                float angle = Hash01(i, 41) * Mathf.PI * 2f;
                float radius = 90f + Hash01(i, 42) * 180f;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                if (!hf.IsSafe(x, z, WorldHeightField.SafeSlopeDeg)) continue;
                Vector3 basePos = hf.GroundPoint(x, z, 0.4f);
                float s = 0.8f + Hash01(i, 43) * 1.4f;
                rockBatch.AddBox(basePos, new Vector3(s, s * 0.7f, s),
                    Hash01(i, 44) * Mathf.PI, WorldMaterialFactory.Rock);
            }

            FinishBatch(trunkBatch, mats.Get("wood", WorldMaterialFactory.Wood), parent, "Scatter_Trunks", false);
            FinishBatch(leafBatch, mats.Get("jade", WorldMaterialFactory.Jade), parent, "Scatter_Leaves", false);
            FinishBatch(rockBatch, mats.Get("rock", WorldMaterialFactory.Rock), parent, "Scatter_Rocks", false);
        }

        // ---- 茶亭 ----

        private void BuildPavilion(WorldHeightField hf, WorldMaterialFactory mats, WorldRoadBuilder roads, Transform parent)
        {
            Vector2 end = roads.PavilionRoadEnd;
            if (!hf.IsSafe(end.x, end.y, WorldHeightField.SafeSlopeDeg)) return;
            Vector3 ground = hf.GroundPoint(end.x, end.y, 0f);

            WorldMeshBatch pillarBatch = new WorldMeshBatch(WorldMatIds.Wood);
            WorldMeshBatch roofBatch = new WorldMeshBatch(WorldMatIds.Roof);

            pillarBatch.AddBox(ground + new Vector3(-2.2f, 1.7f, -2.2f),
                new Vector3(0.3f, 3.4f, 0.3f), 0f, WorldMaterialFactory.Wood);
            pillarBatch.AddBox(ground + new Vector3(2.2f, 1.7f, -2.2f),
                new Vector3(0.3f, 3.4f, 0.3f), 0f, WorldMaterialFactory.Wood);
            pillarBatch.AddBox(ground + new Vector3(-2.2f, 1.7f, 2.2f),
                new Vector3(0.3f, 3.4f, 0.3f), 0f, WorldMaterialFactory.Wood);
            pillarBatch.AddBox(ground + new Vector3(2.2f, 1.7f, 2.2f),
                new Vector3(0.3f, 3.4f, 0.3f), 0f, WorldMaterialFactory.Wood);
            roofBatch.AddBox(ground + new Vector3(0f, 3.6f, 0f),
                new Vector3(6f, 0.6f, 6f), 0f, WorldMaterialFactory.Roof);

            FinishBatch(pillarBatch, mats.Get("wood", WorldMaterialFactory.Wood), parent, "Pavilion_Pillars", true);
            FinishBatch(roofBatch, mats.Get("roof", WorldMaterialFactory.Roof), parent, "Pavilion_Roof", false);
        }

        // ---- 探索点锚点 ----

        private void BuildDiscoveryAnchors(WorldHeightField hf, WorldMaterialFactory mats,
            WorldRoadBuilder roads, Transform parent)
        {
            Mesh anchorMesh = BuildAnchorMesh();

            AddAnchor(hf, mats, parent, anchorMesh, "village_plaza", "村落广场", new Vector3(0f, 0f, 0f));
            AddAnchor(hf, mats, parent, anchorMesh, "mountain_gate", "山门",
                new Vector3(roads.GateRoadEnd.x, 0f, roads.GateRoadEnd.y));
            AddAnchor(hf, mats, parent, anchorMesh, "bamboo_grove", "竹林深处", new Vector3(225f, 0f, 90f));
            AddAnchor(hf, mats, parent, anchorMesh, "lakefront", "水岸渡口",
                new Vector3(roads.LakefrontRoadEnd.x, 0f, roads.LakefrontRoadEnd.y));
            AddAnchor(hf, mats, parent, anchorMesh, "tea_pavilion", "西坡茶亭",
                new Vector3(roads.PavilionRoadEnd.x, 0f, roads.PavilionRoadEnd.y));
            AddAnchor(hf, mats, parent, anchorMesh, "pine_ridge", "西坡松岗", new Vector3(-250f, 0f, -170f));
            AddAnchor(hf, mats, parent, anchorMesh, "north_cliff", "北山崖", new Vector3(120f, 0f, -225f));
        }

        private void AddAnchor(WorldHeightField hf, WorldMaterialFactory mats, Transform parent,
            Mesh anchorMesh, string id, string displayName, Vector3 desired)
        {
            bool found;
            Vector3 pos = hf.ResolveSafe(desired, 40f, WorldHeightField.SafeSlopeDeg, out found);

            GameObject go = new GameObject("Discovery_" + id);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = anchorMesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mats.Get("cinnabar", WorldMaterialFactory.Cinnabar);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            WorldDiscoveryAnchor anchor = go.AddComponent<WorldDiscoveryAnchor>();
            anchor.Id = id;
            anchor.DisplayName = displayName;
            DiscoveryAnchors.Add(go.transform);
        }

        private Mesh BuildAnchorMesh()
        {
            WorldMeshBatch batch = new WorldMeshBatch(WorldMatIds.Cinnabar);
            batch.AddCylinder(Vector3.zero, 0.12f, 0.1f, 3f, 5, WorldMaterialFactory.Cinnabar, true);
            batch.AddBox(new Vector3(0f, 3.2f, 0f), new Vector3(0.9f, 0.5f, 0.9f), 0f,
                WorldMaterialFactory.Cinnabar);
            GameObject temp = batch.Build(null, null, "anchor", false);
            Mesh result = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            return result;
        }

        private void FinishBatch(WorldMeshBatch batch, Material material, Transform parent,
            string name, bool addCollider)
        {
            GameObject go = batch.Build(parent, material, name, addCollider);
            if (go != null) PropTriangles += batch.TriangleCount;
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
