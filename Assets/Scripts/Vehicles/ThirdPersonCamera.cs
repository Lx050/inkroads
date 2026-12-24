using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 第三人称跟随镜头：步行/驾驶两套跟随参数，触控/鼠标观察，
    /// 射线遮挡拉回，切镜可吸附（snap）。跟随计算放在 LateUpdate，
    /// 不读写物理状态；暂停时保持当前机位。
    /// </summary>
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        private enum FollowMode
        {
            OnFoot = 0,
            Vehicle = 1
        }

        private InkInput _input;
        private Transform _target;
        private Camera _camera;
        private FollowMode _mode = FollowMode.OnFoot;
        private bool _paused;
        private bool _snapPending;

        private float _yaw;
        private float _pitch;
        private Vector3 _pivot;
        private bool _pivotInitialized;

        // ---- 两套机位参数 ----
        private const float FootDistance = 3.2f;
        private const float FootHeight = 1.5f;
        private const float FootPitchDeg = 12f;
        private const float FootFov = 55f;
        private const float FootFollowSharpness = 12f;

        private const float VehicleDistance = 5.2f;
        private const float VehicleHeight = 2.2f;
        private const float VehiclePitchDeg = 10f;
        private const float VehicleFov = 62f;
        private const float VehicleFollowSharpness = 8f;

        private const float LookSensitivity = 1.8f;
        private const float MinPitchDeg = -25f;
        private const float MaxPitchDeg = 65f;
        private const float OcclusionMargin = 0.25f;
        private const float MinCameraDistance = 0.8f;
        private const float GroundClampY = 0.25f;

        private static readonly Vector3 UpVector = Vector3.up;

        /// <summary>装配输入源；可重复调用。</summary>
        public void Configure(InkInput input)
        {
            _input = input;
            _camera = GetComponent<Camera>();
            if (_camera == null)
            {
                _camera = Camera.main;
            }
        }

        /// <summary>切到步行跟随；snap 为 true 时瞬间吸附到目标身后。</summary>
        public void FollowOnFoot(Transform target, bool snap = false)
        {
            _mode = FollowMode.OnFoot;
            SetTarget(target, snap);
        }

        /// <summary>切到驾驶跟随；snap 为 true 时瞬间吸附到载具身后。</summary>
        public void FollowVehicle(Transform target, bool snap = false)
        {
            _mode = FollowMode.Vehicle;
            SetTarget(target, snap);
        }

        /// <summary>暂停/恢复：暂停期间不消费观察输入，机位保持不变。</summary>
        public void SetPaused(bool value)
        {
            _paused = value;
        }

        private void SetTarget(Transform target, bool snap)
        {
            _target = target;
            if (target == null)
            {
                _pivotInitialized = false;
                return;
            }

            if (snap || !_pivotInitialized)
            {
                AlignBehindTarget(target);
                _pivot = target.position + UpVector * CurrentHeight();
                _pivotInitialized = true;
            }
            _snapPending = snap;
        }

        private void AlignBehindTarget(Transform target)
        {
            Vector3 forward = target.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();
            _yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            _pitch = CurrentPitchDeg();
        }

        private float CurrentDistance
        {
            get { return _mode == FollowMode.Vehicle ? VehicleDistance : FootDistance; }
        }

        private float CurrentHeight()
        {
            return _mode == FollowMode.Vehicle ? VehicleHeight : FootHeight;
        }

        private float CurrentPitchDeg()
        {
            return _mode == FollowMode.Vehicle ? VehiclePitchDeg : FootPitchDeg;
        }

        private float CurrentFov
        {
            get { return _mode == FollowMode.Vehicle ? VehicleFov : FootFov; }
        }

        private float CurrentSharpness
        {
            get { return _mode == FollowMode.Vehicle ? VehicleFollowSharpness : FootFollowSharpness; }
        }

        private void LateUpdate()
        {
            if (_target == null || IsPaused())
            {
                return;
            }

            float dt = Time.deltaTime;

            // 观察输入只在镜头消费，边沿事件不在这里处理。
            if (_input != null)
            {
                _yaw += _input.Look.x * LookSensitivity;
                _pitch += _input.Look.y * LookSensitivity;
            }
            _pitch = Mathf.Clamp(_pitch, MinPitchDeg, MaxPitchDeg);

            float height = CurrentHeight();
            Vector3 desiredPivot = _target.position + UpVector * height;

            if (_snapPending)
            {
                _pivot = desiredPivot;
                _snapPending = false;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-CurrentSharpness * dt);
                _pivot = Vector3.Lerp(_pivot, desiredPivot, blend);
            }

            Vector3 orbitOffset = ComputeOrbitOffset(CurrentDistance);
            Vector3 desiredPosition = _pivot + orbitOffset;

            desiredPosition = ResolveOcclusion(desiredPosition);
            if (desiredPosition.y < GroundClampY)
            {
                desiredPosition.y = GroundClampY;
            }

            transform.position = desiredPosition;
            transform.LookAt(_pivot);

            if (_camera != null)
            {
                float fovBlend = 1f - Mathf.Exp(-5f * dt);
                _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, CurrentFov, fovBlend);
            }
        }

        private Vector3 ComputeOrbitOffset(float distance)
        {
            float yawRad = _yaw * Mathf.Deg2Rad;
            float pitchRad = _pitch * Mathf.Deg2Rad;
            float cosPitch = Mathf.Cos(pitchRad);
            return new Vector3(
                -Mathf.Sin(yawRad) * cosPitch,
                Mathf.Sin(pitchRad),
                -Mathf.Cos(yawRad) * cosPitch
            ) * distance;
        }

        private Vector3 ResolveOcclusion(Vector3 desiredPosition)
        {
            Vector3 dir = desiredPosition - _pivot;
            float distance = dir.magnitude;
            if (distance <= MinCameraDistance)
            {
                return desiredPosition;
            }
            dir /= distance;

            RaycastHit hit;
            if (!Physics.Raycast(_pivot, dir, out hit, distance))
            {
                return desiredPosition;
            }

            // 目标自身层级的碰撞体不参与遮挡判定。
            if (_target != null && hit.transform.IsChildOf(_target))
            {
                return desiredPosition;
            }

            float safeDistance = Mathf.Max(MinCameraDistance, hit.distance - OcclusionMargin);
            return _pivot + dir * safeDistance;
        }

        private bool IsPaused()
        {
            return _paused || Time.timeScale <= 0f;
        }

        private void OnDestroy()
        {
            _input = null;
            _target = null;
            _camera = null;
        }
    }
}
