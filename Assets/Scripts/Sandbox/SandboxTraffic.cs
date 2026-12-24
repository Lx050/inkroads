using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 轻量 AI 交通：少量程序化车/商队沿 <see cref="WorldReferences.TrafficLoop"/> 环线行驶。
    /// 数量有上限，出生点避开玩家步行与载具出生点；暂停时冻结，不做物理模拟。
    /// </summary>
    internal sealed class SandboxTraffic : MonoBehaviour
    {
        private struct TrafficUnit
        {
            public GameObject Root;
            public Vector3[] Loop;
            public int NextIndex;
            public float Speed;
        }

        private readonly List<TrafficUnit> _units = new List<TrafficUnit>();
        private WorldReferences _world;
        private Material _bodyMat;
        private Material _loadMat;
        private bool _paused;

        public void Configure(WorldReferences world)
        {
            Clear();
            _world = world;

            if (world == null || world.TrafficLoop == null || world.TrafficLoop.Count < 2)
            {
                return;
            }

            _bodyMat = SandboxProcedural.CreateMaterial(new Color(0.32f, 0.30f, 0.28f));
            _loadMat = SandboxProcedural.CreateMaterial(new Color(0.55f, 0.49f, 0.38f));

            SpawnUnits();
        }

        private void SpawnUnits()
        {
            Vector3[] loop = _world.TrafficLoop.ToArray();
            int loopCount = loop.Length;
            int desired = Mathf.Min(SandboxConfig.MaxTrafficUnits, loopCount);
            int caravanBudget = SandboxConfig.MaxCaravans;

            for (int i = 0; i < desired; i++)
            {
                int startIndex = FindSafeStartIndex(loop, i, desired);
                if (startIndex < 0)
                {
                    continue;
                }

                bool isCaravan = caravanBudget > 0 && i == desired - 1;
                if (isCaravan)
                {
                    caravanBudget--;
                }

                GameObject root = SandboxProcedural.CreateVehicleBody(isCaravan, _bodyMat, _loadMat);
                root.transform.position = loop[startIndex];
                root.transform.rotation = Quaternion.identity;

                TrafficUnit unit = new TrafficUnit
                {
                    Root = root,
                    Loop = loop,
                    NextIndex = (startIndex + 1) % loopCount,
                    Speed = Random.Range(SandboxConfig.TrafficSpeedMin, SandboxConfig.TrafficSpeedMax)
                };
                _units.Add(unit);
            }
        }

        /// <summary>按均分位序找一个不贴近玩家出生点的起点；全部不安全则返回 -1。</summary>
        private int FindSafeStartIndex(Vector3[] loop, int slotIndex, int slotCount)
        {
            int loopCount = loop.Length;
            int baseIndex = Mathf.FloorToInt((float)slotIndex * loopCount / slotCount);
            Vector3 playerSpawn = _world.PlayerSpawn;
            Vector3 vehicleSpawn = _world.VehicleSpawn;

            for (int step = 0; step < loopCount; step++)
            {
                int index = (baseIndex + step) % loopCount;
                Vector3 candidate = loop[index];
                if (Vector3.Distance(candidate, playerSpawn) < SandboxConfig.TrafficSpawnAvoidDistance)
                {
                    continue;
                }
                if (Vector3.Distance(candidate, vehicleSpawn) < SandboxConfig.TrafficSpawnAvoidDistance)
                {
                    continue;
                }
                return index;
            }
            return -1;
        }

        public void SetPaused(bool value)
        {
            _paused = value;
        }

        private void Update()
        {
            if (_paused || _units.Count == 0)
            {
                return;
            }

            float dt = Time.deltaTime;
            for (int i = 0; i < _units.Count; i++)
            {
                TrafficUnit unit = _units[i];
                Transform t = unit.Root.transform;
                Vector3 position = t.position;

                Vector3 target = unit.Loop[unit.NextIndex];
                Vector3 toTarget = target - position;
                toTarget.y = 0f;
                float distance = toTarget.magnitude;

                if (distance < SandboxConfig.TrafficReachDistance)
                {
                    unit.NextIndex = (unit.NextIndex + 1) % unit.Loop.Length;
                    target = unit.Loop[unit.NextIndex];
                    toTarget = target - position;
                    toTarget.y = 0f;
                    distance = toTarget.magnitude;
                }

                Vector3 direction = distance > 0.001f ? toTarget / distance : t.forward;
                Vector3 nextPosition = position + direction * unit.Speed * dt;
                nextPosition.y = Mathf.Lerp(position.y, target.y, Mathf.Clamp01(dt * 4f));
                t.position = nextPosition;

                Quaternion wanted = Quaternion.LookRotation(direction, Vector3.up);
                t.rotation = Quaternion.Slerp(t.rotation, wanted, dt * 4f);

                _units[i] = unit;
            }
        }

        private void Clear()
        {
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].Root != null)
                {
                    Object.Destroy(_units[i].Root);
                }
            }
            _units.Clear();
        }

        private void OnDestroy()
        {
            Clear();
        }
    }
}
