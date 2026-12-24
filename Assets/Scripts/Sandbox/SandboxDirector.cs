using System;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 沙盒总控：组合 AI 交通、随机路况事件与探索点检测，对外暴露契约 API。
    /// 不自行禁用整GameObject；暂停时仅冻结自身子系统，重开切片时由 ResetDynamicEvents 清理动态事件。
    /// </summary>
    public sealed class SandboxDirector : MonoBehaviour
    {
        public static SandboxDirector Instance { get; private set; }

        public int DiscoveredCount
        {
            get { return _discovery != null ? _discovery.DiscoveredCount : 0; }
        }

        /// <summary>探索点数量变化时触发，供 HUD 刷新。</summary>
        public event Action Changed;

        private SandboxTraffic _traffic;
        private SandboxRoadEvents _events;
        private SandboxDiscovery _discovery;

        public void Configure(WorldReferences world)
        {
            if (Instance == null)
            {
                Instance = this;
            }

            TeardownChildren();

            _traffic = CreateChild<SandboxTraffic>("SandboxTraffic");
            _events = CreateChild<SandboxRoadEvents>("SandboxRoadEvents");
            _discovery = CreateChild<SandboxDiscovery>("SandboxDiscovery");

            _traffic.Configure(world);
            _events.Configure(world);
            _discovery.Configure(world);
            _discovery.OnDiscovered += HandleDiscovered;
        }

        public void SetPaused(bool value)
        {
            if (_traffic != null)
            {
                _traffic.SetPaused(value);
            }
            if (_events != null)
            {
                _events.SetPaused(value);
            }
            if (_discovery != null)
            {
                _discovery.SetPaused(value);
            }
        }

        /// <summary>清空全部动态路况事件与冷却，不影响已发现探索点和 AI 交通。</summary>
        public void ResetDynamicEvents()
        {
            if (_events != null)
            {
                _events.ResetDynamicEvents();
            }
        }

        public void ResetSlice()
        {
            ResetDynamicEvents();
            if (_discovery != null)
            {
                _discovery.ResetDiscoveries();
            }
            if (Changed != null)
            {
                Changed();
            }
        }

        private void HandleDiscovered(string id, string label)
        {
            // 新发现只在此处反馈；读档恢复不会再次触发提示或声音。
            if (MissionManager.Instance != null)
            {
                MissionManager.Instance.NotifyDiscovery(id);
            }
            if (HudController.Instance != null)
            {
                HudController.Instance.Toast("发现·" + label + "，已收录行旅图志。");
            }
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.Play("discover");
            }

            if (Changed != null)
            {
                Changed();
            }
        }

        private T CreateChild<T>(string name) where T : Component
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }

        private void TeardownChildren()
        {
            if (_discovery != null)
            {
                _discovery.OnDiscovered -= HandleDiscovered;
            }

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child != null)
                {
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }

            _traffic = null;
            _events = null;
            _discovery = null;
        }

        private void OnDestroy()
        {
            TeardownChildren();
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
