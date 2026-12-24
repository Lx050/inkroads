namespace InkRoads
{
    /// <summary>
    /// Sandbox 模块全部数值上限与生命周期常量。集中配置，便于移动端调参。
    /// </summary>
    public static class SandboxConfig
    {
        // ---- AI 交通 ----
        /// <summary>路上同时存在的 AI 车/商队上限。</summary>
        public const int MaxTrafficUnits = 5;
        /// <summary>其中商队（重载车）上限。</summary>
        public const int MaxCaravans = 1;
        /// <summary>AI 单位最低速度（米/秒）。</summary>
        public const float TrafficSpeedMin = 7f;
        /// <summary>AI 单位最高速度（米/秒）。</summary>
        public const float TrafficSpeedMax = 11f;
        /// <summary>AI 出生点与玩家步行/载具出生点的最小避让距离（米）。</summary>
        public const float TrafficSpawnAvoidDistance = 25f;
        /// <summary>跟随路点时判定到达的阈值距离（米）。</summary>
        public const float TrafficReachDistance = 0.8f;

        // ---- 随机路况事件 ----
        /// <summary>同时处于“预告+生效”状态的事件上限，禁止无限堆叠。</summary>
        public const int MaxConcurrentEvents = 2;
        /// <summary>两次事件生成之间的全局冷却（秒）。</summary>
        public const float EventGlobalCooldown = 18f;
        /// <summary>预告阶段时长（秒）：先提示，不立即生效。</summary>
        public const float EventAnnounceDuration = 2.5f;
        /// <summary>事件落点与玩家出生点的最小距离（米）。</summary>
        public const float EventLocationAvoidSpawn = 30f;
        /// <summary>事件落点之间的最小间距（米）。</summary>
        public const float EventLocationSeparation = 40f;
        /// <summary>恢复消退阶段时长（秒）。</summary>
        public const float EventRecoverDuration = 1.2f;
        /// <summary>事件落点在路点侧向的偏移范围（米）。</summary>
        public const float EventSideOffsetMin = 3f;
        public const float EventSideOffsetMax = 7f;
        /// <summary>候选落点尝试次数，超出则本轮不再生成。</summary>
        public const int EventLocationAttempts = 8;

        // ---- 探索点 ----
        /// <summary>探索点触发距离（米）。</summary>
        public const float DiscoveryRadius = 18f;

        /// <summary>三类事件的生效时长（秒）：落石、横风、路障。</summary>
        public static readonly float[] EventActiveDurations = { 8f, 6f, 10f };

        /// <summary>三类事件自身的冷却（秒）：同一类型结束后多久才可再次出现。</summary>
        public static readonly float[] EventTypeCooldowns = { 25f, 22f, 28f };

        /// <summary>三类事件的预告文案。</summary>
        public static readonly string[] EventAnnounceTexts =
        {
            "前方落石路段，留意碎石、谨慎绕行。",
            "横风袭来，握紧方向、稳住车速。",
            "前方路障挡道，减速后绕行通过。"
        };

        /// <summary>三类事件的简短标识，用于日志与调试。</summary>
        public static readonly string[] EventTypeLabels = { "rockfall", "crosswind", "roadblock" };
    }
}
