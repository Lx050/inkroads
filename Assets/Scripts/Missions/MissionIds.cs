namespace InkRoads
{
    /// <summary>
    /// 任务标识与运行状态机（集成契约冻结）。
    /// 状态闭环：Idle -> Active -> Succeeded；Active -> Failed -> Retry(回到 Active)。
    /// </summary>
    internal static class MissionIds
    {
        public const string Courier = "courier";
        public const string Scroll = "scroll";
        public const string Race = "race";
    }

    internal enum MissionStatus
    {
        Idle = 0,
        Active = 1,
        Succeeded = 2,
        Failed = 3
    }

    public static class MissionDefinitions
    {
        /// 步行/载具均可抵达的触发半径（米，X/Z 平面距离）。
        public const float ProbeRadius = 3.5f;
        public const float RaceCheckpointRadius = 5.0f;
        public const float RaceFinishRadius = 4.5f;

        /// 送信与寻卷的送达时限（秒）。
        public const float CourierTimeLimit = 180.0f;
        public const float RecoveryTimeLimit = 240.0f;

        /// 巡山计时赛时限（秒）。
        public const float RaceTimeLimit = 150.0f;

        /// 单任务完成发放的墨印数量。
        public const int SealReward = 1;

        /// 调校等级 n（0 起）所需墨印数：1 级需 1 印，2 级需 2 印（对应 VehicleTuningPresets.MaxLevel）。
        public static readonly int[] UpgradeSealThreshold = new int[] { 1, 2 };

        public static string Title(string id)
        {
            switch (id)
            {
                case MissionIds.Courier: return "送信";
                case MissionIds.Scroll: return "寻卷";
                case MissionIds.Race: return "巡山计时赛";
                default: return "行旅委托";
            }
        }

        public static string EntryHint(string id)
        {
            switch (id)
            {
                case MissionIds.Courier: return "村落信阁：交互接取，180 秒内送往西坡茶亭。";
                case MissionIds.Scroll: return "竹林残卷：交互接取，取卷后须下车步行，240 秒内送回书斋。";
                case MissionIds.Race: return "山门赛道：交互发车，150 秒内按序过标亭并返回村落。";
                default: return "靠近发光印记，按 E 或点交互接取。";
            }
        }
    }
}
