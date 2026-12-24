using System.Collections.Generic;
using UnityEngine;

namespace InkRoads
{
    internal enum SandboxEventType
    {
        Rockfall = 0,
        Crosswind = 1,
        Roadblock = 2
    }

    internal enum SandboxEventState
    {
        Warning,
        Active,
        Recovering,
        Cooldown
    }

    /// <summary>
    /// 随机路况事件调度：落石 / 横风 / 路障。
    /// 生命周期：预告 → 生效 → 恢复消退 → 类型冷却 → 移除。
    /// 并发上限、全局冷却、类型冷却三重节流；事件不产出任何墨印/奖励，防止刷取。
    /// </summary>
    internal sealed class SandboxRoadEvents : MonoBehaviour
    {
        private sealed class ActiveEvent
        {
            public SandboxEventType Type;
            public SandboxEventState State;
            public Vector3 Location;
            public Vector3 Lateral;
            public float Timer;
            public float Cooldown;
            public GameObject Visual;
        }

        private readonly List<ActiveEvent> _events = new List<ActiveEvent>();
        private WorldReferences _world;
        private float _globalCooldown;
        private bool _paused;

        private Material _rockMat;
        private Material _barrierMat;
        private Material _windMat;

        public void Configure(WorldReferences world)
        {
            ResetDynamicEvents();
            _world = world;

            _rockMat = SandboxProcedural.CreateMaterial(new Color(0.28f, 0.26f, 0.24f));
            _barrierMat = SandboxProcedural.CreateMaterial(new Color(0.45f, 0.20f, 0.16f));
            _windMat = SandboxProcedural.CreateMaterial(new Color(0.62f, 0.66f, 0.68f));
        }

        public void SetPaused(bool value)
        {
            _paused = value;
        }

        /// <summary>清空全部事件（含预告/生效/消退/冷却槽位），重置全局冷却；不影响交通与探索点。</summary>
        public void ResetDynamicEvents()
        {
            for (int i = 0; i < _events.Count; i++)
            {
                DestroyVisual(_events[i]);
            }
            _events.Clear();
            _globalCooldown = 0f;
        }

        private void Update()
        {
            if (_paused)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_globalCooldown > 0f)
            {
                _globalCooldown -= dt;
            }

            TickEvents(dt);

            if (_globalCooldown <= 0f && CountInPlay() < SandboxConfig.MaxConcurrentEvents)
            {
                TrySpawn();
            }
        }

        private void TickEvents(float dt)
        {
            for (int i = _events.Count - 1; i >= 0; i--)
            {
                ActiveEvent e = _events[i];
                e.Timer -= dt;

                switch (e.State)
                {
                    case SandboxEventState.Warning:
                        if (e.Timer <= 0f)
                        {
                            BuildEffect(e);
                            e.State = SandboxEventState.Active;
                            e.Timer = SandboxConfig.EventActiveDurations[(int)e.Type];
                            PlayActiveSound(e.Type);
                        }
                        break;

                    case SandboxEventState.Active:
                        ApplyCrosswindPush(e);
                        if (e.Timer <= 0f)
                        {
                            e.State = SandboxEventState.Recovering;
                            e.Timer = SandboxConfig.EventRecoverDuration;
                        }
                        break;

                    case SandboxEventState.Recovering:
                        ShrinkVisual(e, dt / SandboxConfig.EventRecoverDuration);
                        if (e.Timer <= 0f)
                        {
                            DestroyVisual(e);
                            e.State = SandboxEventState.Cooldown;
                            e.Cooldown = SandboxConfig.EventTypeCooldowns[(int)e.Type];
                        }
                        break;

                    case SandboxEventState.Cooldown:
                        e.Cooldown -= dt;
                        if (e.Cooldown <= 0f)
                        {
                            _events.RemoveAt(i);
                            continue;
                        }
                        break;
                }

                _events[i] = e;
            }
        }

        private int CountInPlay()
        {
            int count = 0;
            for (int i = 0; i < _events.Count; i++)
            {
                if (_events[i].State == SandboxEventState.Warning ||
                    _events[i].State == SandboxEventState.Active)
                {
                    count++;
                }
            }
            return count;
        }

        private bool TypeBusy(SandboxEventType type)
        {
            for (int i = 0; i < _events.Count; i++)
            {
                if (_events[i].Type == type)
                {
                    return true;
                }
            }
            return false;
        }

        private void TrySpawn()
        {
            // 收集当前未占用、未冷却的事件类型。
            List<SandboxEventType> eligible = new List<SandboxEventType>(3);
            for (int t = 0; t < 3; t++)
            {
                if (!TypeBusy((SandboxEventType)t))
                {
                    eligible.Add((SandboxEventType)t);
                }
            }
            if (eligible.Count == 0)
            {
                _globalCooldown = SandboxConfig.EventGlobalCooldown * 0.5f;
                return;
            }

            SandboxEventType type = eligible[Random.Range(0, eligible.Count)];
            Vector3 location;
            Vector3 lateral;
            if (!TryPickLocation(out location, out lateral))
            {
                // 找不到安全落点：短冷却后重试，本轮不生成。
                _globalCooldown = 4f;
                return;
            }

            ActiveEvent e = new ActiveEvent
            {
                Type = type,
                State = SandboxEventState.Warning,
                Location = location,
                Lateral = lateral,
                Timer = SandboxConfig.EventAnnounceDuration,
                Cooldown = 0f,
                Visual = null
            };
            _events.Add(e);

            NotifyAnnounce(type);
            _globalCooldown = SandboxConfig.EventGlobalCooldown;
        }

        private bool TryPickLocation(out Vector3 location, out Vector3 lateral)
        {
            location = Vector3.zero;
            lateral = Vector3.right;

            List<Vector3> loop = _world != null ? _world.TrafficLoop : null;
            bool hasLoop = loop != null && loop.Count >= 2;

            for (int attempt = 0; attempt < SandboxConfig.EventLocationAttempts; attempt++)
            {
                Vector3 candidate;
                Vector3 side;

                if (hasLoop)
                {
                    int index = Random.Range(0, loop.Count);
                    Vector3 waypoint = loop[index];
                    Vector3 prev = loop[(index - 1 + loop.Count) % loop.Count];
                    Vector3 next = loop[(index + 1) % loop.Count];
                    Vector3 tangent = next - prev;
                    tangent.y = 0f;
                    if (tangent.sqrMagnitude < 0.001f)
                    {
                        tangent = Vector3.forward;
                    }
                    tangent.Normalize();
                    side = new Vector3(-tangent.z, 0f, tangent.x);

                    float offset = Random.Range(SandboxConfig.EventSideOffsetMin, SandboxConfig.EventSideOffsetMax);
                    if (Random.value < 0.5f)
                    {
                        offset = -offset;
                    }
                    candidate = waypoint + side * offset;
                    candidate.y = waypoint.y;
                }
                else
                {
                    Vector2 min = _world != null ? _world.BoundsMin : Vector2.zero;
                    Vector2 max = _world != null ? _world.BoundsMax : Vector2.one * 100f;
                    candidate = new Vector3(
                        Random.Range(min.x, max.x), 0f, Random.Range(min.y, max.y));
                    side = Vector3.right;
                }

                if (!LocationClear(candidate))
                {
                    continue;
                }

                location = candidate;
                lateral = side;
                return true;
            }
            return false;
        }

        private bool LocationClear(Vector3 candidate)
        {
            if (_world != null)
            {
                if (Vector3.Distance(candidate, _world.PlayerSpawn) < SandboxConfig.EventLocationAvoidSpawn)
                {
                    return false;
                }
                if (Vector3.Distance(candidate, _world.VehicleSpawn) < SandboxConfig.EventLocationAvoidSpawn)
                {
                    return false;
                }
            }

            Transform player = null;
            if (VehicleController.Instance != null && VehicleController.Instance.IsPlayerDriving)
            {
                player = VehicleController.Instance.transform;
            }
            else if (OnFootController.Instance != null)
            {
                player = OnFootController.Instance.transform;
            }
            if (player != null)
            {
                Vector3 delta = candidate - player.position;
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance < 25f || distance > 160f)
                {
                    return false;
                }
            }

            for (int i = 0; i < _events.Count; i++)
            {
                ActiveEvent other = _events[i];
                if (other.State == SandboxEventState.Warning || other.State == SandboxEventState.Active)
                {
                    if (Vector3.Distance(candidate, other.Location) < SandboxConfig.EventLocationSeparation)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private void BuildEffect(ActiveEvent e)
        {
            GameObject root = new GameObject("SandboxEvent_" + SandboxConfig.EventTypeLabels[(int)e.Type]);
            root.transform.SetParent(transform, false);
            root.transform.position = e.Location;

            switch (e.Type)
            {
                case SandboxEventType.Rockfall:
                    BuildRockfall(root.transform);
                    break;
                case SandboxEventType.Roadblock:
                    BuildRoadblock(root.transform);
                    break;
                case SandboxEventType.Crosswind:
                    BuildCrosswind(root.transform, e.Lateral);
                    break;
            }

            e.Visual = root;
        }

        private void BuildRockfall(Transform root)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = new Vector3(
                    Random.Range(-1.6f, 1.6f),
                    Random.Range(0.2f, 0.8f),
                    Random.Range(-1.8f, 1.8f));
                GameObject rock = SandboxProcedural.CreateBox(
                    new Vector3(Random.Range(0.5f, 1.1f), Random.Range(0.4f, 0.9f), Random.Range(0.5f, 1.1f)),
                    _rockMat, root, true);
                rock.transform.localPosition = offset;
                rock.transform.localRotation = Random.rotation;
            }
        }

        private void BuildRoadblock(Transform root)
        {
            GameObject postA = SandboxProcedural.CreateBox(new Vector3(0.35f, 1.4f, 0.35f), _barrierMat, root, true);
            postA.transform.localPosition = new Vector3(-1.4f, 0.7f, 0f);

            GameObject postB = SandboxProcedural.CreateBox(new Vector3(0.35f, 1.4f, 0.35f), _barrierMat, root, true);
            postB.transform.localPosition = new Vector3(1.4f, 0.7f, 0f);

            GameObject bar = SandboxProcedural.CreateBox(new Vector3(3.2f, 0.3f, 0.3f), _barrierMat, root, true);
            bar.transform.localPosition = new Vector3(0f, 1.25f, 0f);
        }

        private void BuildCrosswind(Transform root, Vector3 lateral)
        {
            for (int i = 0; i < 3; i++)
            {
                GameObject streak = SandboxProcedural.CreateBox(
                    new Vector3(0.15f, 0.15f, Random.Range(1.6f, 2.6f)), _windMat, root);
                streak.transform.localPosition = lateral * (i - 1) * 1.2f + Vector3.up * (0.6f + i * 0.3f);
                streak.transform.localRotation = Quaternion.Euler(0f, 90f, 18f);
            }
        }

        private void ApplyCrosswindPush(ActiveEvent e)
        {
            if (e.Type != SandboxEventType.Crosswind)
            {
                return;
            }

            VehicleController vehicle = VehicleController.Instance;
            if (vehicle == null || !vehicle.IsPlayerDriving)
            {
                return;
            }

            Vector3 offset = vehicle.transform.position - e.Location;
            offset.y = 0f;
            if (offset.sqrMagnitude > 35f * 35f)
            {
                return;
            }

            Rigidbody body = vehicle.GetComponent<Rigidbody>();
            if (body == null)
            {
                return;
            }

            Vector3 lateral = e.Lateral;
            float strength = Mathf.Lerp(3f, 0.5f, offset.magnitude / 35f);
            // Update 中按时间累计冲量，避免不同刷新率下风力强弱不一致。
            body.AddForce(lateral * strength * body.mass * Time.deltaTime, ForceMode.Impulse);
        }

        private void ShrinkVisual(ActiveEvent e, float normalized01)
        {
            if (e.Visual == null)
            {
                return;
            }
            float scale = Mathf.Max(0.01f, 1f - normalized01);
            e.Visual.transform.localScale = Vector3.one * scale;
        }

        private void DestroyVisual(ActiveEvent e)
        {
            if (e.Visual != null)
            {
                Object.Destroy(e.Visual);
                e.Visual = null;
            }
        }

        private void NotifyAnnounce(SandboxEventType type)
        {
            if (HudController.Instance != null)
            {
                HudController.Instance.Toast(SandboxConfig.EventAnnounceTexts[(int)type]);
            }
            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.Play("ui");
            }
        }

        private void PlayActiveSound(SandboxEventType type)
        {
            if (AudioDirector.Instance == null)
            {
                return;
            }
            AudioDirector.Instance.Play(type == SandboxEventType.Rockfall ? "impact" : "ui");
        }

        private void OnDestroy()
        {
            ResetDynamicEvents();
        }
    }
}
