using System;
using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 探索点距离检测：按 <see cref="WorldReferences.DiscoveryPoints"/> 注册唯一 ID，
    /// 玩家（步行或载具）进入半径即触发一次回调，重复进入不再重复奖励。
    /// </summary>
    internal sealed class SandboxDiscovery : MonoBehaviour
    {
        private sealed class DiscoveryPoint
        {
            public Transform Transform;
            public string Id;
            public string Label;
            public bool Discovered;
            public Vector3 OriginalScale;
        }

        private readonly List<DiscoveryPoint> _points = new List<DiscoveryPoint>();
        private bool _paused;

        /// <summary>发现新探索点时回调（ID，展示名）。</summary>
        internal event Action<string, string> OnDiscovered;

        public void Configure(WorldReferences world)
        {
            _points.Clear();
            if (world == null || world.DiscoveryPoints == null)
            {
                return;
            }

            for (int i = 0; i < world.DiscoveryPoints.Count; i++)
            {
                Transform point = world.DiscoveryPoints[i];
                if (point == null)
                {
                    continue;
                }

                WorldDiscoveryAnchor anchor = point.GetComponent<WorldDiscoveryAnchor>();
                string id = anchor != null && !string.IsNullOrEmpty(anchor.Id)
                    ? anchor.Id
                    : "explore_" + (i + 1).ToString("00");
                string label = anchor != null && !string.IsNullOrEmpty(anchor.DisplayName)
                    ? anchor.DisplayName
                    : (string.IsNullOrEmpty(point.name) ? "探索点" : point.name);

                DiscoveryPoint entry = new DiscoveryPoint
                {
                    Transform = point,
                    Id = id,
                    Label = label,
                    Discovered = MissionManager.Instance != null && MissionManager.Instance.IsDiscovered(id),
                    OriginalScale = point.localScale
                };
                _points.Add(entry);
                ApplyVisual(entry);
            }
        }

        public void SetPaused(bool value)
        {
            _paused = value;
        }

        public int DiscoveredCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _points.Count; i++)
                {
                    if (_points[i].Discovered)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        private void Update()
        {
            if (_paused)
            {
                return;
            }

            Transform player = GetPlayerTransform();
            if (player == null)
            {
                return;
            }

            Vector3 playerPosition = player.position;
            for (int i = 0; i < _points.Count; i++)
            {
                DiscoveryPoint point = _points[i];
                if (point.Discovered || point.Transform == null)
                {
                    continue;
                }

                if (Vector3.Distance(playerPosition, point.Transform.position) <= SandboxConfig.DiscoveryRadius)
                {
                    point.Discovered = true;
                    ApplyVisual(point);
                    if (OnDiscovered != null)
                    {
                        OnDiscovered(point.Id, point.Label);
                    }
                }
            }
        }

        public void ResetDiscoveries()
        {
            for (int i = 0; i < _points.Count; i++)
            {
                _points[i].Discovered = false;
                ApplyVisual(_points[i]);
            }
        }

        private static void ApplyVisual(DiscoveryPoint point)
        {
            if (point.Transform == null)
            {
                return;
            }
            point.Transform.localScale = point.OriginalScale * (point.Discovered ? 1.25f : 1f);
            Renderer renderer = point.Transform.GetComponent<Renderer>();
            if (renderer != null)
            {
                InkPalette palette = InkArt.DefaultPalette();
                renderer.sharedMaterial = InkArt.CreateInkMaterial(point.Discovered ? palette.Jade : palette.Cinnabar);
            }
        }

        private Transform GetPlayerTransform()
        {
            if (VehicleController.Instance != null && VehicleController.Instance.IsPlayerDriving)
            {
                return VehicleController.Instance.transform;
            }

            if (OnFootController.Instance != null && OnFootController.Instance.Controller != null)
            {
                return OnFootController.Instance.Controller.transform;
            }

            if (VehicleController.Instance != null)
            {
                return VehicleController.Instance.transform;
            }

            return null;
        }
    }
}
