using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 世界模块入口：程序化生成约 1 km² 可玩山水地图，并输出契约要求的 WorldReferences。
    /// 由 Bootstrap 运行时调用（不依赖场景手动拖引用）。所有任务/出生/交通坐标
    /// 均经高度场安全解析与复核，避开水面、陡坡与边界。
    /// </summary>
    public static class WorldBuilder
    {
        public static WorldValidationReport LastReport { get; private set; }

        /// <summary>生成世界并返回稳定引用坐标。</summary>
        public static WorldReferences Build()
        {
            WorldValidationReport report = new WorldValidationReport();
            WorldHeightField hf = new WorldHeightField();
            WorldMaterialFactory mats = new WorldMaterialFactory();

            GameObject root = new GameObject("InkRoads_World");
            root.transform.position = Vector3.zero;

            WorldTerrainBuilder terrainBuilder = new WorldTerrainBuilder();
            terrainBuilder.Build(hf, mats, root.transform);

            WorldRoadBuilder roads = new WorldRoadBuilder();
            roads.Build(hf, mats, root.transform);

            WorldPropBuilder props = new WorldPropBuilder();
            props.Build(hf, mats, roads, root.transform);

            WorldReferences refs = AssembleReferences(hf, report, roads, props);

            mats.ApplyInkArt(root);

            report.TerrainTriangles = terrainBuilder.TerrainTriangles;
            report.RoadTriangles = roads.RoadTriangles;
            report.PropTriangles = props.PropTriangles;
            report.MountainTriangles = terrainBuilder.MountainTriangles;
            report.MaterialCount = mats.MaterialCount;
            report.DiscoveryCount = refs.DiscoveryPoints.Count;
            report.TrafficWaypointCount = refs.TrafficLoop.Count;

            LastReport = report;
            Debug.Log(report.Summary());
            return refs;
        }

        private static WorldReferences AssembleReferences(WorldHeightField hf, WorldValidationReport report,
            WorldRoadBuilder roads, WorldPropBuilder props)
        {
            WorldReferences refs = new WorldReferences();

            refs.PlayerSpawn = Resolve(hf, report, "PlayerSpawn", new Vector3(8f, 0f, 6f));
            refs.VehicleSpawn = Resolve(hf, report, "VehicleSpawn", new Vector3(16f, 0f, 10f));
            refs.VehicleRotation = Quaternion.Euler(0f, 45f, 0f);

            refs.CourierPickup = Resolve(hf, report, "CourierPickup", new Vector3(8f, 0f, 2f));
            refs.CourierDrop = Resolve(hf, report, "CourierDrop",
                new Vector3(roads.PavilionRoadEnd.x, 0f, roads.PavilionRoadEnd.y));

            refs.RecoveryPickup = Resolve(hf, report, "RecoveryPickup", new Vector3(215f, 0f, 85f));
            refs.RecoveryDrop = Resolve(hf, report, "RecoveryDrop", new Vector3(-8f, 0f, 4f));

            refs.RaceStart = Resolve(hf, report, "RaceStart",
                new Vector3(roads.GateRoadEnd.x, 0f, roads.GateRoadEnd.y));
            refs.RaceFinish = Resolve(hf, report, "RaceFinish", new Vector3(10f, 0f, -4f));

            // 沿比赛动线：山门出发 → 北环 → 东环 → 南环 → 西环 → 村落终点。
            refs.RaceCheckpoints.Add(Resolve(hf, report, "RaceCheckpoint_North", new Vector3(0f, 0f, -140f)));
            refs.RaceCheckpoints.Add(Resolve(hf, report, "RaceCheckpoint_East", new Vector3(190f, 0f, 20f)));
            refs.RaceCheckpoints.Add(Resolve(hf, report, "RaceCheckpoint_South", new Vector3(0f, 0f, 180f)));
            refs.RaceCheckpoints.Add(Resolve(hf, report, "RaceCheckpoint_West", new Vector3(-190f, 0f, 20f)));

            refs.TrafficLoop = roads.SampleLoop(hf, 14);
            foreach (Vector3 wp in refs.TrafficLoop)
            {
                if (!hf.IsSafe(wp.x, wp.z, WorldHeightField.SafeSlopeDeg))
                {
                    report.UnsafePoints.Add("TrafficLoop@" + wp.ToString());
                }
            }

            refs.DiscoveryPoints = props.DiscoveryAnchors;
            foreach (Transform anchor in refs.DiscoveryPoints)
            {
                WorldDiscoveryAnchor component = anchor.GetComponent<WorldDiscoveryAnchor>();
                string id = component != null ? component.Id : anchor.name;
                if (!hf.IsSafe(anchor.position.x, anchor.position.z, WorldHeightField.SafeSlopeDeg))
                {
                    report.UnsafePoints.Add("Discovery_" + id);
                }
            }

            refs.BoundsMin = new Vector2(-WorldHeightField.Half, -WorldHeightField.Half);
            refs.BoundsMax = new Vector2(WorldHeightField.Half, WorldHeightField.Half);
            return refs;
        }

        private static Vector3 Resolve(WorldHeightField hf, WorldValidationReport report,
            string label, Vector3 desired)
        {
            bool found;
            Vector3 point = hf.ResolveSafe(desired, 40f, WorldHeightField.SafeSlopeDeg, out found);
            if (!found || !hf.IsSafe(point.x, point.z, WorldHeightField.SafeSlopeDeg))
            {
                report.UnsafePoints.Add(label + "@" + point.ToString());
            }
            return point;
        }
    }
}
