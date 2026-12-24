using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 机关车载具：Rigidbody 街机驾驶，负责移动/转向/制动/手刹、碰撞损耗、
    /// 翻倒/落水/出界自动复位、上下车状态与三档调校升级。
    /// 物理步进步进在 FixedUpdate；输入采样与视觉动画在 Update，边界互不越界。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleController : MonoBehaviour
    {
        public static VehicleController Instance { get; private set; }

        /// <summary>玩家当前是否正在驾驶。</summary>
        public bool IsPlayerDriving { get { return _isDriving; } }
        /// <summary>当前车速（千米/小时）。</summary>
        public float SpeedKph { get { return _rb != null ? _rb.velocity.magnitude * 3.6f : 0f; } }
        /// <summary>车况归一值 0..1。</summary>
        public float Health01 { get { return _tuning.healthMax > 0f ? Mathf.Clamp01(_health / _tuning.healthMax) : 0f; } }
        /// <summary>下车落脚点（车体右侧）。</summary>
        public Transform ExitPoint { get { return _exitPoint; } }

        // ---- 可调常量（移动端保守取值） ----
        private const float EnterRadius = 2.2f;
        private const float ResetHoldSeconds = 1.2f;
        private const float DamageCooldown = 0.6f;
        private const float WreckInvulnerableSeconds = 2f;
        private const float ImpactDamageThreshold = 4f;
        private const float ImpactDamageScale = 12f;
        private const float MaxImpactDamage01 = 0.22f;
        private const float SafeSpeedMps = 2.5f;

        private InkInput _input;
        private ThirdPersonCamera _chaseCamera;
        private Rigidbody _rb;
        private VehicleWheelSet _wheels;
        private Transform _exitPoint;

        private VehicleTuning _tuning;
        private float _health;
        private int _upgradeLevel;
        private bool _isDriving;
        private bool _paused;
        private bool _configured;

        // Update 缓存的模拟轴（FixedUpdate 只读缓存，不直接碰输入）。
        private float _cachedThrottle;
        private float _cachedSteer;
        private bool _cachedBrake;
        private bool _cachedHandbrake;

        // 安全状态追踪。
        private Vector3 _lastSafePosition;
        private Quaternion _lastSafeRotation = Quaternion.identity;
        private float _flipTimer;
        private float _waterTimer;
        private float _outTimer;
        private float _damageCooldown;
        private float _wreckInvuln;

        private Vector2 _boundsMin = new Vector2(-400f, -400f);
        private Vector2 _boundsMax = new Vector2(400f, 400f);
        private float _waterLevelY = -6f;

        private static readonly Vector3 UpVector = Vector3.up;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        /// <summary>由 Bootstrap 运行时装配；可重复调用，重复调用只刷新引用。</summary>
        public void Configure(InkInput input, ThirdPersonCamera chaseCamera)
        {
            _input = input;
            _chaseCamera = chaseCamera;

            _rb = GetComponent<Rigidbody>();
            if (_rb == null)
            {
                _rb = gameObject.AddComponent<Rigidbody>();
            }

            if (!_configured)
            {
                _configured = true;
                _tuning = VehicleTuningPresets.Get(0);
                _upgradeLevel = 0;
                _health = _tuning.healthMax;
                VehicleVisualBuilder.Build(gameObject, out _wheels);
                BuildExitPoint();
                ApplyRigidbodyProfile();
                _lastSafePosition = transform.position;
                _lastSafeRotation = transform.rotation;
            }

            ApplyRigidbodyProfile();
        }

        /// <summary>设置世界边界与水面高度（World 模块下发；缺省取大范围保守值）。</summary>
        public void SetWorldBounds(Vector2 min, Vector2 max, float waterLevelY)
        {
            _boundsMin = min;
            _boundsMax = max;
            _waterLevelY = waterLevelY;
        }

        /// <summary>暂停/恢复：暂停时跳过物理步进与输入消费，恢复时保持当前姿态。</summary>
        public void SetPaused(bool value)
        {
            _paused = value;
        }

        /// <summary>玩家是否可在世界坐标处上车。</summary>
        public bool CanEnter(Vector3 worldPosition)
        {
            if (_isDriving || _rb == null || Health01 <= 0f)
            {
                return false;
            }
            Vector3 delta = worldPosition - transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= EnterRadius * EnterRadius;
        }

        /// <summary>进入驾驶：隐藏并锁定步行角色。相机切换由协调器统一调用。</summary>
        public void EnterVehicle()
        {
            if (_isDriving)
            {
                return;
            }
            _isDriving = true;
            if (_input != null)
            {
                _input.SetDriving(true);
            }

            OnFootController foot = OnFootController.Instance;
            if (foot != null)
            {
                foot.EnterVehicleHandoff();
            }
        }

        /// <summary>下车：把步行角色放回 ExitPoint 并恢复控制。</summary>
        public void ExitVehicle()
        {
            if (!_isDriving)
            {
                return;
            }
            _isDriving = false;
            if (_input != null)
            {
                _input.SetDriving(false);
            }

            OnFootController foot = OnFootController.Instance;
            if (foot != null)
            {
                foot.ExitVehicleHandoff(_exitPoint);
            }
        }

        /// <summary>复位到指定位姿；restoreHealth 为 true 时同时补满车况。</summary>
        public void ResetVehicle(Vector3 position, Quaternion rotation, bool restoreHealth = true)
        {
            if (_rb == null)
            {
                transform.position = position;
                transform.rotation = rotation;
            }
            else
            {
                _rb.velocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.MovePosition(position);
                _rb.MoveRotation(rotation);
            }

            if (restoreHealth)
            {
                _health = _tuning.healthMax;
            }

            _lastSafePosition = position;
            _lastSafeRotation = rotation;
            _flipTimer = 0f;
            _waterTimer = 0f;
            _outTimer = 0f;
            _wreckInvuln = 0f;
            _damageCooldown = 0f;
            _cachedSteer = 0f;
            AlignWheelVisuals(0f);
        }

        /// <summary>应用三档调校（0..2）；升级按新上限补满车况。</summary>
        public void ApplyUpgrade(int level)
        {
            int clampedLevel = Mathf.Clamp(level, 0, VehicleTuningPresets.MaxLevel);
            if (_configured && clampedLevel == _upgradeLevel && _tuning.healthMax > 0f)
            {
                return;
            }

            _upgradeLevel = clampedLevel;
            _tuning = VehicleTuningPresets.Get(_upgradeLevel);
            _health = _tuning.healthMax;
            ApplyRigidbodyProfile();
        }

        private void ApplyRigidbodyProfile()
        {
            if (_rb == null)
            {
                return;
            }
            _rb.mass = _tuning.bodyMass;
            _rb.drag = _tuning.drag;
            _rb.angularDrag = 4f;
            _rb.centerOfMass = new Vector3(0f, _tuning.centerOfMassY, 0f);
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private void BuildExitPoint()
        {
            GameObject point = new GameObject("VehicleExitPoint");
            _exitPoint = point.transform;
            _exitPoint.SetParent(transform, false);
            _exitPoint.localPosition = new Vector3(1.6f, 0.1f, 0f);
            _exitPoint.localRotation = Quaternion.identity;
        }

        // ---------------- 物理步进（FixedUpdate） ----------------

        private void FixedUpdate()
        {
            if (_rb == null || IsPaused())
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 velocity = _rb.velocity;
            Vector3 forward = _rb.rotation * Vector3.forward;
            float forwardSpeed = Vector3.Dot(velocity, forward);
            float speedRatio = Mathf.Clamp01(velocity.magnitude / _tuning.TopSpeedMps);

            float steer = _isDriving ? _cachedSteer : 0f;
            float throttle = _isDriving ? _cachedThrottle : 0f;
            bool brake = _isDriving && _cachedBrake;
            bool handbrake = _isDriving && _cachedHandbrake;

            // 随速转向：高速时转向角收窄，保证稳定可控。
            float steerFactor = Mathf.Lerp(1f, 0.35f, speedRatio);
            float yawAngle = steer * _tuning.steerAngleMaxDeg * steerFactor;
            // 倒车时转向方向自然反转。
            float steerSign = forwardSpeed < -0.5f ? -1f : 1f;
            Quaternion yaw = Quaternion.Euler(0f, yawAngle * steerSign * dt, 0f);
            Quaternion rotation = _rb.rotation * yaw;
            rotation = StabilizeUpright(rotation, dt);
            _rb.MoveRotation(rotation);

            forward = rotation * Vector3.forward;

            // 驱动：达到极速后不再给油。
            if (throttle > 0f && forwardSpeed < _tuning.TopSpeedMps)
            {
                float drive = throttle * _tuning.acceleration * _rb.mass;
                _rb.AddForce(forward * drive);
            }

            // 制动：沿车速方向减速。
            if (brake)
            {
                float applyBrake = _tuning.brakeForce * _rb.mass;
                if (forwardSpeed > 0.5f)
                {
                    _rb.AddForce(-forward * applyBrake);
                }
                else
                {
                    _rb.AddForce(-velocity.normalized * applyBrake * 0.5f);
                }
            }

            // 手刹：降低横向抓地并附加阻力，允许短滑。
            float grip = _tuning.lateralGrip * (handbrake ? 0.45f : 1f);
            Vector3 lateral = velocity - forward * forwardSpeed;
            _rb.AddForce(-lateral * grip * _rb.mass);

            if (handbrake)
            {
                _rb.AddForce(-velocity.normalized * _tuning.handbrakeDrag * _rb.mass);
            }

            // 未驾驶时强抓地驻车，避免溜车。
            if (!_isDriving)
            {
                _rb.AddForce(-velocity * _tuning.lateralGrip * 1.5f * _rb.mass);
            }
        }

        private Quaternion StabilizeUpright(Quaternion rotation, float dt)
        {
            Vector3 up = rotation * UpVector;
            if (up.y <= 0.25f)
            {
                return rotation;
            }
            Quaternion upright = Quaternion.FromToRotation(up, UpVector);
            float blend = Mathf.Min(1f, 8f * dt);
            return Quaternion.Slerp(rotation, upright * rotation, blend);
        }

        // ---------------- 输入采样与视觉（Update） ----------------

        private void Update()
        {
            if (_rb == null || IsPaused())
            {
                return;
            }

            // 模拟轴在 Update 采样并缓存，供 FixedUpdate 使用；边沿事件由协调器消费。
            if (_input != null)
            {
                _cachedThrottle = _input.Throttle;
                _cachedSteer = _input.Steer;
                _cachedBrake = _input.Brake;
                _cachedHandbrake = _input.Handbrake;
            }
            else
            {
                _cachedThrottle = 0f;
                _cachedSteer = 0f;
                _cachedBrake = false;
                _cachedHandbrake = false;
            }

            if (_damageCooldown > 0f) _damageCooldown -= Time.deltaTime;
            if (_wreckInvuln > 0f) _wreckInvuln -= Time.deltaTime;

            UpdateWheelVisuals();
            TrackSafetyState(Time.deltaTime);
            TrackSafePose();
        }

        private void UpdateWheelVisuals()
        {
            if (_wheels.spinNodes == null)
            {
                return;
            }
            float speedMps = _rb.velocity.magnitude;
            float steerVisual = _isDriving ? _cachedSteer * _tuning.steerAngleMaxDeg : 0f;
            AlignWheelVisuals(steerVisual);

            float spinDelta = speedMps / Mathf.Max(0.1f, _wheels.tireRadius) * Time.deltaTime * Mathf.Rad2Deg;
            for (int i = 0; i < _wheels.spinNodes.Length; i++)
            {
                if (_wheels.spinNodes[i] != null)
                {
                    _wheels.spinNodes[i].Rotate(spinDelta, 0f, 0f, Space.Self);
                }
            }
        }

        private void AlignWheelVisuals(float steerDeg)
        {
            if (_wheels.steerPivots != null)
            {
                for (int i = 0; i < _wheels.steerPivots.Length; i++)
                {
                    if (_wheels.steerPivots[i] != null)
                    {
                        _wheels.steerPivots[i].localRotation = Quaternion.Euler(0f, steerDeg, 0f);
                    }
                }
            }
        }

        private void TrackSafetyState(float dt)
        {
            Vector3 pos = transform.position;
            Vector3 up = transform.up;

            bool flipped = up.y < 0.30f;
            bool inWater = pos.y < _waterLevelY;
            bool outOfBounds = pos.x < _boundsMin.x || pos.x > _boundsMax.x ||
                               pos.z < _boundsMin.y || pos.z > _boundsMax.y;

            _flipTimer = flipped ? _flipTimer + dt : 0f;
            _waterTimer = inWater ? _waterTimer + dt : 0f;
            _outTimer = outOfBounds ? _outTimer + dt : 0f;

            if (_flipTimer >= ResetHoldSeconds || _waterTimer >= ResetHoldSeconds || _outTimer >= ResetHoldSeconds)
            {
                ResetVehicle(_lastSafePosition, _lastSafeRotation, false);
                if (AudioDirector.Instance != null)
                {
                    AudioDirector.Instance.Play("impact");
                }
            }
        }

        private void TrackSafePose()
        {
            Vector3 pos = transform.position;
            bool upright = transform.up.y > 0.6f;
            bool inside = pos.x >= _boundsMin.x && pos.x <= _boundsMax.x &&
                          pos.z >= _boundsMin.y && pos.z <= _boundsMax.y;
            bool slow = _rb.velocity.magnitude <= SafeSpeedMps;

            if (upright && inside && slow)
            {
                _lastSafePosition = pos;
                _lastSafeRotation = transform.rotation;
            }
        }

        // ---------------- 碰撞损耗 ----------------

        private void OnCollisionEnter(Collision collision)
        {
            if (_rb == null || IsPaused() || _wreckInvuln > 0f || _damageCooldown > 0f)
            {
                return;
            }

            float impact = collision.relativeVelocity.magnitude;
            if (impact <= ImpactDamageThreshold)
            {
                return;
            }

            float damage01 = Mathf.Clamp01((impact - ImpactDamageThreshold) / ImpactDamageScale) * MaxImpactDamage01;
            _health -= damage01 * _tuning.healthMax;
            _damageCooldown = DamageCooldown;

            if (AudioDirector.Instance != null)
            {
                AudioDirector.Instance.Play("impact");
            }

            if (_health <= 0f)
            {
                // 损毁：回到最近安全点并补满车况，附带短暂无敌。
                ResetVehicle(_lastSafePosition, _lastSafeRotation, true);
                _wreckInvuln = WreckInvulnerableSeconds;
            }
        }

        private bool IsPaused()
        {
            return _paused || Time.timeScale <= 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            _input = null;
            _chaseCamera = null;
            _rb = null;
        }
    }
}
