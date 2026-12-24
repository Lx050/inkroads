using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 探索点锚点：挂在世界生成的探索点 Transform 上，携带稳定 ID 与展示名。
    /// Sandbox 探测到玩家进入半径后，取 Id 调用 MissionManager.NotifyDiscovery(id)。
    /// </summary>
    public sealed class WorldDiscoveryAnchor : MonoBehaviour
    {
        public string Id;
        public string DisplayName;
    }
}
