using System;
using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 任务、成长与存档模块（集成契约冻结 API）。
    /// 三类委托：送信、寻卷、巡山计时赛；奖励幂等，墨印解锁载具调校，
    /// 探索点按 id 去重；版本化 PlayerPrefs JSON 存档，损坏/缺字段回退。
    /// </summary>
    public sealed class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        public string CurrentTitle { get; private set; }
        public string CurrentDetail { get; private set; }
        public float Progress01 { get; private set; }
        public int InkSeals { get; private set; }
        public int CompletedCount { get; private set; }
        public int VehicleUpgradeLevel { get; private set; }
        public bool HasTarget { get; private set; }
        public Vector3 TargetPosition { get; private set; }

        public event Action Changed;

        private const string IdleTitle = "行旅委托";
        private const string DoneTitle = "山河已行";

        private readonly List<MissionRuntime> missions = new List<MissionRuntime>();
        private readonly HashSet<string> completed = new HashSet<string>();
        private readonly HashSet<string> discovered = new HashSet<string>();

        private WorldReferences world;
        private bool configured;
        private int lastRaceSecond = -1;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public void Configure(WorldReferences worldReferences)
        {
            world = worldReferences;

            if (!configured)
            {
                configured = true;
                LoadPersisted();
                missions.Add(new MissionRuntime(MissionIds.Courier));
                missions.Add(new MissionRuntime(MissionIds.Scroll));
                missions.Add(new MissionRuntime(MissionIds.Race));

                foreach (MissionRuntime mission in missions)
                {
                    if (completed.Contains(mission.Id))
                    {
                        mission.Status = MissionStatus.Succeeded;
                        mission.Rewarded = true;
                    }
                }

                ApplySavedUpgrade();
            }
            else
            {
                ReArmRuntime();
            }

            RefreshObjective();
            FireChanged();
        }

        public void NotifyDiscovery(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }
            if (discovered.Contains(id))
            {
                return;
            }

            discovered.Add(id);
            Persist();
            FireChanged();
        }

        public bool IsDiscovered(string id)
        {
            return !string.IsNullOrEmpty(id) && discovered.Contains(id);
        }

        public bool RequiresOnFoot
        {
            get
            {
                for (int i = 0; i < missions.Count; i++)
                {
                    MissionRuntime mission = missions[i];
                    if (mission.Id == MissionIds.Scroll && mission.Status == MissionStatus.Active && mission.Stage >= 1)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public void SaveNow()
        {
            if (configured)
            {
                Persist();
            }
        }

        public void ResetSlice()
        {
            completed.Clear();
            discovered.Clear();
            InkSeals = 0;
            CompletedCount = 0;
            VehicleUpgradeLevel = 0;
            lastRaceSecond = -1;

            foreach (MissionRuntime mission in missions)
            {
                mission.ResetRuntime();
            }

            MissionSaveStore.Clear();
            ApplyVehicleUpgrade(0);
            PlayAudio("ui");
            RefreshObjective();
            FireChanged();
        }

        private void Update()
        {
            if (!configured || world == null)
            {
                return;
            }

            bool interact = ReadInteractPressed();
            Vector3 position = CurrentPosition();

            MissionRuntime active = FindActive();

            foreach (MissionRuntime mission in missions)
            {
                switch (mission.Status)
                {
                    case MissionStatus.Idle:
                        if (active == null && interact && Near(position, StartPoint(mission.Id), MissionDefinitions.ProbeRadius))
                        {
                            EnterMission(mission);
                            active = mission;
                            break;
                        }
                        break;
                    case MissionStatus.Failed:
                        if (active == null && interact && Near(position, StartPoint(mission.Id), MissionDefinitions.ProbeRadius))
                        {
                            RetryMission(mission);
                            active = mission;
                            break;
                        }
                        break;
                    case MissionStatus.Active:
                        TickActive(mission, position);
                        break;
                    case MissionStatus.Succeeded:
                        break;
                }
            }

            RefreshObjective();
        }

        // ---- 任务流转 ----

        private void EnterMission(MissionRuntime mission)
        {
            mission.ArmForRetry();
            lastRaceSecond = -1;
            if (mission.Id == MissionIds.Race)
            {
                mission.TimeLeft = MissionDefinitions.RaceTimeLimit;
            }
            else if (mission.Id == MissionIds.Courier)
            {
                mission.TimeLeft = MissionDefinitions.CourierTimeLimit;
            }
            else
            {
                mission.TimeLeft = MissionDefinitions.RecoveryTimeLimit;
            }
            PlayAudio("enter");
            Toast(MissionDefinitions.EntryHint(mission.Id));
            RefreshObjective();
            FireChanged();
        }

        private void RetryMission(MissionRuntime mission)
        {
            mission.ArmForRetry();
            lastRaceSecond = -1;
            if (mission.Id == MissionIds.Race)
            {
                mission.TimeLeft = MissionDefinitions.RaceTimeLimit;
            }
            else if (mission.Id == MissionIds.Courier)
            {
                mission.TimeLeft = MissionDefinitions.CourierTimeLimit;
            }
            else
            {
                mission.TimeLeft = MissionDefinitions.RecoveryTimeLimit;
            }
            PlayAudio("ui");
            Toast("委托已重开，再试一次。");
            RefreshObjective();
            FireChanged();
        }

        private void TickActive(MissionRuntime mission, Vector3 position)
        {
            if (mission.Id == MissionIds.Race)
            {
                mission.TimeLeft -= Time.deltaTime;
                if (mission.TimeLeft <= 0f)
                {
                    mission.TimeLeft = 0f;
                    FailMission(mission);
                    return;
                }

                int raceSecond = Mathf.CeilToInt(mission.TimeLeft);
                if (raceSecond != lastRaceSecond)
                {
                    lastRaceSecond = raceSecond;
                    RefreshObjective();
                    FireChanged();
                }

                Vector3 target;
                float radius;
                if (RaceTarget(mission, out target))
                {
                    radius = mission.Stage < CheckpointCount()
                        ? MissionDefinitions.RaceCheckpointRadius
                        : MissionDefinitions.RaceFinishRadius;
                    if (Near(position, target, radius))
                    {
                        AdvanceRace(mission);
                    }
                }
                return;
            }

            mission.TimeLeft -= Time.deltaTime;
            if (mission.TimeLeft <= 0f)
            {
                mission.TimeLeft = 0f;
                FailMission(mission);
                return;
            }

            int deliverySecond = Mathf.CeilToInt(mission.TimeLeft);
            if (deliverySecond != lastRaceSecond)
            {
                lastRaceSecond = deliverySecond;
                RefreshObjective();
                FireChanged();
            }

            bool driving = VehicleController.Instance != null && VehicleController.Instance.IsPlayerDriving;
            if (mission.Id == MissionIds.Scroll && mission.Stage >= 1 && driving)
            {
                return;
            }

            Vector3 stageTarget = DeliveryTarget(mission);
            if (Near(position, stageTarget, MissionDefinitions.ProbeRadius))
            {
                AdvanceDelivery(mission);
            }
        }

        private void AdvanceDelivery(MissionRuntime mission)
        {
            if (mission.Stage == 0)
            {
                mission.Stage = 1;
                if (mission.Id == MissionIds.Scroll && VehicleController.Instance != null && VehicleController.Instance.IsPlayerDriving)
                {
                    VehicleController.Instance.ExitVehicle();
                }
                PlayAudio("ui");
                Toast(mission.Id == MissionIds.Courier ? "书信已取，前往投递点。" : "残卷已寻回，送回书斋。");
                RefreshObjective();
                FireChanged();
                return;
            }

            SucceedMission(mission);
        }

        private void AdvanceRace(MissionRuntime mission)
        {
            int checkpoints = CheckpointCount();
            if (mission.Stage < checkpoints)
            {
                mission.Stage += 1;
                PlayAudio("ui");
                Toast("标亭已过，继续前进。");
                RefreshObjective();
                FireChanged();
            }
            else
            {
                SucceedMission(mission);
            }
        }

        private void FailMission(MissionRuntime mission)
        {
            mission.Status = MissionStatus.Failed;
            mission.TimeLeft = 0f;
            PlayAudio("impact");
            Toast("时限已尽，回到起点可重试。");
            RefreshObjective();
            FireChanged();
        }

        private void SucceedMission(MissionRuntime mission)
        {
            mission.Status = MissionStatus.Succeeded;
            mission.TimeLeft = 0f;

            // 幂等奖励：已结算过的任务不重复发墨印。
            if (!completed.Contains(mission.Id))
            {
                completed.Add(mission.Id);
                mission.Rewarded = true;
                InkSeals += MissionDefinitions.SealReward;
                CompletedCount = completed.Count;
                UpgradeVehicle();
                PlayAudio("complete");
                Toast("委托完成，墨印 +" + MissionDefinitions.SealReward + "。");
            }

            Persist();
            RefreshObjective();
            FireChanged();
        }

        // ---- 成长：墨印解锁调校 ----

        private void UpgradeVehicle()
        {
            int level = 0;
            for (int i = 0; i < MissionDefinitions.UpgradeSealThreshold.Length; i++)
            {
                if (InkSeals >= MissionDefinitions.UpgradeSealThreshold[i])
                {
                    level = i + 1;
                }
            }

            if (level > VehicleUpgradeLevel)
            {
                VehicleUpgradeLevel = level;
                ApplyVehicleUpgrade(level);
                Toast("墨印凝炼，机关车调校已提升至 " + level + " 级。");
            }
        }

        private void ApplySavedUpgrade()
        {
            if (VehicleUpgradeLevel > 0)
            {
                ApplyVehicleUpgrade(VehicleUpgradeLevel);
            }
        }

        private void ApplyVehicleUpgrade(int level)
        {
            if (VehicleController.Instance != null)
            {
                VehicleController.Instance.ApplyUpgrade(level);
            }
        }

        // ---- 坐标与判定 ----

        private Vector3 StartPoint(string id)
        {
            switch (id)
            {
                case MissionIds.Courier: return world.CourierPickup;
                case MissionIds.Scroll: return world.RecoveryPickup;
                default: return world.RaceStart;
            }
        }

        private Vector3 DeliveryTarget(MissionRuntime mission)
        {
            bool pickup = mission.Stage == 0;
            switch (mission.Id)
            {
                case MissionIds.Courier:
                    return pickup ? world.CourierPickup : world.CourierDrop;
                default:
                    return pickup ? world.RecoveryPickup : world.RecoveryDrop;
            }
        }

        private bool RaceTarget(MissionRuntime mission, out Vector3 target)
        {
            int checkpoints = CheckpointCount();
            if (world.RaceCheckpoints != null && mission.Stage < checkpoints)
            {
                target = world.RaceCheckpoints[mission.Stage];
                return true;
            }
            target = world.RaceFinish;
            return true;
        }

        private int CheckpointCount()
        {
            return world.RaceCheckpoints == null ? 0 : world.RaceCheckpoints.Count;
        }

        private static Vector3 CurrentPosition()
        {
            if (VehicleController.Instance != null && VehicleController.Instance.IsPlayerDriving)
            {
                return VehicleController.Instance.transform.position;
            }
            if (OnFootController.Instance != null && OnFootController.Instance.Controller != null)
            {
                return OnFootController.Instance.Controller.transform.position;
            }
            return Vector3.zero;
        }

        private static bool Near(Vector3 a, Vector3 b, float radius)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        // ---- 目标面板 ----

        private MissionRuntime FindActive()
        {
            foreach (MissionRuntime mission in missions)
            {
                if (mission.Status == MissionStatus.Active)
                {
                    return mission;
                }
            }
            return null;
        }

        private void RefreshObjective()
        {
            HasTarget = false;
            MissionRuntime active = FindActive();
            if (active != null)
            {
                if (active.Id == MissionIds.Race)
                {
                    Vector3 raceTarget;
                    RaceTarget(active, out raceTarget);
                    TargetPosition = raceTarget;
                }
                else
                {
                    TargetPosition = DeliveryTarget(active);
                }
                HasTarget = true;
                CurrentTitle = MissionDefinitions.Title(active.Id);
                CurrentDetail = ActiveDetail(active);
                Progress01 = ActiveProgress(active);
                return;
            }

            bool hasPending = false;
            foreach (MissionRuntime mission in missions)
            {
                if (mission.Status == MissionStatus.Idle || mission.Status == MissionStatus.Failed)
                {
                    hasPending = true;
                    TargetPosition = StartPoint(mission.Id);
                    HasTarget = true;
                    CurrentDetail = MissionDefinitions.EntryHint(mission.Id);
                    break;
                }
            }

            if (hasPending)
            {
                CurrentTitle = IdleTitle;
                Progress01 = 0f;
            }
            else
            {
                CurrentTitle = DoneTitle;
                CurrentDetail = "三类委托皆已完成，可继续自由探索。";
                Progress01 = 1f;
            }
        }

        private string ActiveDetail(MissionRuntime mission)
        {
            if (mission.Id == MissionIds.Race)
            {
                int seconds = Mathf.CeilToInt(mission.TimeLeft);
                int checkpoints = CheckpointCount();
                if (mission.Stage < checkpoints)
                {
                    return "通过标亭 " + (mission.Stage + 1) + "/" + (checkpoints + 1) + " · 剩余 " + seconds + " 秒";
                }
                return "返回村落终点 · 剩余 " + seconds + " 秒";
            }

            int deliverySeconds = Mathf.CeilToInt(mission.TimeLeft);
            if (mission.Stage == 0)
            {
                return (mission.Id == MissionIds.Courier ? "前往信阁取回书信" : "寻访残卷藏匿处")
                    + " · 剩余 " + deliverySeconds + " 秒";
            }
            if (mission.Id == MissionIds.Scroll)
            {
                bool driving = VehicleController.Instance != null && VehicleController.Instance.IsPlayerDriving;
                return (driving ? "古卷不可装车，请下车步行护送" : "步行将残卷送回书斋")
                    + " · 剩余 " + deliverySeconds + " 秒";
            }
            return "携信前往山外投递点 · 剩余 " + deliverySeconds + " 秒";
        }

        private float ActiveProgress(MissionRuntime mission)
        {
            if (mission.Id == MissionIds.Race)
            {
                int total = CheckpointCount() + 1;
                if (total <= 1)
                {
                    return mission.Stage >= 1 ? 1f : 0f;
                }
                return Mathf.Clamp01(mission.Stage / (float)total);
            }
            return mission.Stage == 0 ? 0.33f : 0.66f;
        }

        // ---- 存档 ----

        private void LoadPersisted()
        {
            MissionSaveData data = MissionSaveStore.Load();
            InkSeals = data.inkSeals;
            VehicleUpgradeLevel = data.vehicleUpgradeLevel;

            completed.Clear();
            foreach (string id in data.completedMissions)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    completed.Add(id);
                }
            }

            discovered.Clear();
            foreach (string id in data.discoveredIds)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    discovered.Add(id);
                }
            }

            CompletedCount = completed.Count;
        }

        private void Persist()
        {
            MissionSaveData data = new MissionSaveData();
            data.inkSeals = InkSeals;
            data.vehicleUpgradeLevel = VehicleUpgradeLevel;
            data.completedMissions = new List<string>(completed);
            data.discoveredIds = new List<string>(discovered);
            MissionSaveStore.Save(data);
        }

        private void ReArmRuntime()
        {
            foreach (MissionRuntime mission in missions)
            {
                if (!completed.Contains(mission.Id))
                {
                    mission.ResetRuntime();
                }
            }
        }

        // ---- 边界与辅助 ----

        private static bool ReadInteractPressed()
        {
            HudController hud = HudController.Instance;
            if (hud == null || hud.Input == null)
            {
                return false;
            }
            return hud.Input.InteractPressed;
        }

        private static void PlayAudio(string id)
        {
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.Play(id);
            }
        }

        private static void Toast(string message)
        {
            if (HudController.Instance != null)
            {
                HudController.Instance.Toast(message);
            }
        }

        private void FireChanged()
        {
            if (Changed != null)
            {
                Changed();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
