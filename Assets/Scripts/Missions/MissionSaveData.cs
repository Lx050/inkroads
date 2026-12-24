using System;
using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 版本化存档 DTO。JsonUtility 反序列化缺字段时保留默认值，
    /// 损坏 JSON / 版本不符 / 字段越界均回退到空存档。
    /// </summary>
    [Serializable]
    internal sealed class MissionSaveData
    {
        public int version = MissionSaveStore.SaveVersion;
        public int inkSeals;
        public int vehicleUpgradeLevel;
        public List<string> completedMissions = new List<string>();
        public List<string> discoveredIds = new List<string>();
    }

    internal static class MissionSaveStore
    {
        public const int SaveVersion = 1;
        private const string SaveKey = "inkroads.slice.save.v1";

        public static MissionSaveData Load()
        {
            MissionSaveData fresh = new MissionSaveData();

            string raw = string.Empty;
            try
            {
                raw = PlayerPrefs.GetString(SaveKey, string.Empty);
            }
            catch
            {
                raw = string.Empty;
            }

            if (string.IsNullOrEmpty(raw))
            {
                return fresh;
            }

            MissionSaveData data;
            try
            {
                data = JsonUtility.FromJson<MissionSaveData>(raw);
            }
            catch
            {
                return fresh;
            }

            if (data == null)
            {
                return fresh;
            }

            // 未来版本不向前兼容：整体回退，避免按旧字段误解新结构。
            if (data.version != SaveVersion)
            {
                return fresh;
            }

            data.inkSeals = Mathf.Max(0, data.inkSeals);
            data.vehicleUpgradeLevel = Mathf.Max(0, data.vehicleUpgradeLevel);
            if (data.completedMissions == null)
            {
                data.completedMissions = new List<string>();
            }
            if (data.discoveredIds == null)
            {
                data.discoveredIds = new List<string>();
            }

            data.completedMissions = DedupeMissionIds(data.completedMissions);
            data.discoveredIds = Dedupe(data.discoveredIds);
            data.inkSeals = Mathf.Clamp(data.inkSeals, data.completedMissions.Count, 3);
            data.vehicleUpgradeLevel = Mathf.Clamp(data.vehicleUpgradeLevel, 0, VehicleTuningPresets.MaxLevel);
            return data;
        }

        public static void Save(MissionSaveData data)
        {
            if (data == null)
            {
                return;
            }

            data.version = SaveVersion;
            try
            {
                string json = JsonUtility.ToJson(data);
                PlayerPrefs.SetString(SaveKey, json);
                PlayerPrefs.Save();
            }
            catch
            {
                // 写入失败不影响当次运行；下次变更会再次尝试落盘。
            }
        }

        public static void Clear()
        {
            try
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
            }
            catch
            {
                // 忽略清理异常。
            }
        }

        private static List<string> DedupeMissionIds(List<string> input)
        {
            HashSet<string> seen = new HashSet<string>();
            List<string> output = new List<string>();
            foreach (string id in input)
            {
                if ((id == MissionIds.Courier || id == MissionIds.Scroll || id == MissionIds.Race) && seen.Add(id))
                {
                    output.Add(id);
                }
            }
            return output;
        }

        private static List<string> Dedupe(List<string> input)
        {
            HashSet<string> seen = new HashSet<string>();
            List<string> output = new List<string>();
            foreach (string id in input)
            {
                if (string.IsNullOrEmpty(id))
                {
                    continue;
                }
                if (seen.Add(id))
                {
                    output.Add(id);
                }
            }
            return output;
        }
    }
}
