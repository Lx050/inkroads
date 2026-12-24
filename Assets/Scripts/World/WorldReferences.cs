using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 世界模块对外输出的共享数据（集成契约基线，字段名/类型冻结）。
    /// 所有坐标由 WorldBuilder.Build() 在确定性高度场上解析后给出，
    /// 保证落在安全地面或道路上，避开水面与陡坡。
    /// </summary>
    public sealed class WorldReferences
    {
        public Vector3 PlayerSpawn;
        public Vector3 VehicleSpawn;
        public Quaternion VehicleRotation;

        public Vector3 CourierPickup;
        public Vector3 CourierDrop;
        public Vector3 RecoveryPickup;
        public Vector3 RecoveryDrop;

        public Vector3 RaceStart;
        public Vector3 RaceFinish;
        public List<Vector3> RaceCheckpoints;
        public List<Vector3> TrafficLoop;
        public List<Transform> DiscoveryPoints;

        public Vector2 BoundsMin;
        public Vector2 BoundsMax;

        public WorldReferences()
        {
            RaceCheckpoints = new List<Vector3>();
            TrafficLoop = new List<Vector3>();
            DiscoveryPoints = new List<Transform>();
        }
    }
}
