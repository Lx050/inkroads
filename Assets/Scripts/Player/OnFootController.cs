using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 步行角色控制器。严格遵循 Docs/INTEGRATION_CONTRACT.md 中的 OnFootController 接口：
    /// 静态 Instance、CharacterController、ControlEnabled、Configure、Teleport、SetVisible。
    /// 移动方向相对第三人称镜头；内置重力、坡面贴合、可选跳跃、疾行；角色视觉由
    /// <see cref="TravelerVisual"/> 程序化生成。上下车由交互协调器调用交接方法完成
    /// 隐藏 / 锁定与恢复；掉落或越界时自动 Teleport 回安全点。
    /// </summary>
    public sealed class OnFootController : MonoBehaviour
    {
        public static OnFootController Instance { get; private set; }

        /// <summary>步行碰撞体（契约属性）。</summary>
        public CharacterController Controller { get { return controller; } }

        /// <summary>是否允许接收步行输入与控制（契约属性）。上车后置 false，下车恢复 true。</summary>
        public bool ControlEnabled
        {
            get { return controlEnabled; }
            set
            {
                controlEnabled = value;
                if (!value)
                {
                    verticalVelocity = 0f;
                    jumpQueued = false;
                    sprintTouch = false;
                }
            }
        }

        /// <summary>当前是否接地（供任务 /  HUD 查询）。</summary>
        public bool IsGrounded { get { return controller != null && controller.isGrounded; } }

        /// <summary>首个被 Teleport 的位置作为默认安全点。</summary>
        public Vector3 SpawnPoint { get { return spawnPosition; } }

        /// <summary>是否允许跳跃（桌面 Space / 触控 RequestJump）。</summary>
        public bool CanJump { get; set; }

        private CharacterController controller;
        private InkInput input;
        private ThirdPersonCamera chaseCamera;

        private Transform visualRoot;
        private Renderer[] visualRenderers;
        private Transform lanternTransform;

        private bool controlEnabled = true;
        private bool visible = true;
        private bool hasSpawn;

        private bool jumpQueued;
        private bool sprintTouch;
        private float verticalVelocity;
        private float bobPhase;

        private Vector3 spawnPosition;
        private Quaternion spawnRotation = Quaternion.identity;
        private Vector3 safePoint;
        private Vector2 boundsMin;
        private Vector2 boundsMax;
        private float rescueFloorY = OnFootConfig.DefaultRescueFloorY;
        private bool boundsActive;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            CanJump = true;
            EnsureComponents();
        }

        private void EnsureComponents()
        {
            if (controller == null)
            {
                controller = GetComponent<CharacterController>();
                if (controller == null)
                {
                    controller = gameObject.AddComponent<CharacterController>();
                }

                controller.height = OnFootConfig.ControllerHeight;
                controller.radius = OnFootConfig.ControllerRadius;
                controller.slopeLimit = OnFootConfig.SlopeLimit;
                controller.stepOffset = OnFootConfig.StepOffset;
                controller.skinWidth = OnFootConfig.SkinWidth;
                controller.center = new Vector3(0f, OnFootConfig.ControllerHeight * 0.5f, 0f);
            }

            if (visualRoot == null)
            {
                visualRoot = TravelerVisual.Build(transform, out visualRenderers, out lanternTransform);
            }
        }

        /// <summary>
        /// 运行时由 Bootstrap 注入输入与镜头。可重复调用：只刷新引用并复位状态，
        /// 不会重建碰撞体或视觉。
        /// </summary>
        public void Configure(InkInput inkInput, ThirdPersonCamera camera)
        {
            EnsureComponents();
            input = inkInput;
            chaseCamera = camera;

            controlEnabled = true;
            visible = true;
            ApplyVisible();

            verticalVelocity = 0f;
            jumpQueued = false;
            sprintTouch = false;

            TryAttachWorldBounds();

            if (chaseCamera != null)
            {
                chaseCamera.FollowOnFoot(transform, true);
            }
        }

        /// <summary>
        /// 协调器未显式注入世界边界时，从 Bootstrap 共享的 WorldReferences 兜底读取；
        /// 任一环节缺失均安全跳过，不抛空引用。
        /// </summary>
        private void TryAttachWorldBounds()
        {
            if (boundsActive)
            {
                return;
            }

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null || bootstrap.World == null)
            {
                return;
            }

            WorldReferences world = bootstrap.World;
            SetWorldBounds(world.BoundsMin, world.BoundsMax, world.PlayerSpawn, OnFootConfig.DefaultRescueFloorY);
            if (!hasSpawn)
            {
                spawnPosition = world.PlayerSpawn;
                spawnRotation = Quaternion.identity;
                hasSpawn = true;
            }
        }

        /// <summary>传送角色到指定位置与朝向；复位竖向速度与待消费的跳跃边沿。</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (controller == null)
            {
                EnsureComponents();
            }

            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            controller.enabled = wasEnabled;

            verticalVelocity = 0f;
            jumpQueued = false;

            if (!hasSpawn)
            {
                spawnPosition = position;
                spawnRotation = rotation;
                safePoint = position;
                hasSpawn = true;
            }
        }

        /// <summary>显隐角色：只切换渲染器，不禁用整个 GameObject（避免影响其他协调器）。</summary>
        public void SetVisible(bool value)
        {
            visible = value;
            ApplyVisible();
        }

        /// <summary>配置世界平面边界与坠落救援高度；越界或低于高度时回到安全点。</summary>
        public void SetWorldBounds(Vector2 min, Vector2 max, Vector3 safePointPosition, float floorY)
        {
            boundsMin = min;
            boundsMax = max;
            safePoint = safePointPosition;
            rescueFloorY = floorY;
            boundsActive = max.x > min.x && max.y > min.y;
        }

        /// <summary>单独更新救援安全点（例如任务接送点）。</summary>
        public void SetSafePoint(Vector3 point)
        {
            safePoint = point;
            if (!hasSpawn)
            {
                spawnPosition = point;
                hasSpawn = true;
            }
        }

        /// <summary>触控跳跃边沿（每帧只消费一次）。</summary>
        public void RequestJump()
        {
            jumpQueued = true;
        }

        /// <summary>触控疾行按住状态。</summary>
        public void SetSprintHeld(bool held)
        {
            sprintTouch = held;
        }

        /// <summary>上车交接：隐藏并锁定步行控制（由载具模块 / 协调器调用）。</summary>
        public void EnterVehicleHandoff()
        {
            controlEnabled = false;
            visible = false;
            ApplyVisible();
            verticalVelocity = 0f;
            jumpQueued = false;
            sprintTouch = false;
        }

        /// <summary>下车交接：放到出口点并恢复可见与控制（由载具模块 / 协调器调用）。</summary>
        public void ExitVehicleHandoff(Transform exitPoint)
        {
            if (exitPoint != null)
            {
                Teleport(exitPoint.position, exitPoint.rotation);
            }

            controlEnabled = true;
            visible = true;
            ApplyVisible();

            if (chaseCamera != null)
            {
                chaseCamera.FollowOnFoot(transform, true);
            }
        }

        private void Update()
        {
            if (controller == null)
            {
                return;
            }

            if (!controlEnabled)
            {
                return;
            }

            float dt = Time.deltaTime;

            PollDesktopEdges();

            Vector3 wish = ResolveWish();
            bool sprint = sprintTouch
                || Input.GetKey(KeyCode.LeftShift)
                || Input.GetKey(KeyCode.RightShift);
            float speed = sprint ? OnFootConfig.SprintSpeed : OnFootConfig.WalkSpeed;
            Vector3 horizontal = wish * speed;

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = OnFootConfig.GroundStick;
            }

            if (jumpQueued && controller.isGrounded && CanJump)
            {
                verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(OnFootConfig.Gravity) * OnFootConfig.JumpHeight);
            }
            jumpQueued = false;

            verticalVelocity += OnFootConfig.Gravity * dt;
            controller.Move((horizontal + Vector3.up * verticalVelocity) * dt);

            FaceWish(wish, dt);
            AnimateVisual(wish.magnitude, sprint, dt);
            CheckRescue();
        }

        private void PollDesktopEdges()
        {
            if (CanJump && Input.GetKeyDown(KeyCode.Space))
            {
                jumpQueued = true;
            }
        }

        /// <summary>相对镜头前向 / 右向合成移动方向；输入或镜头缺失时回退到世界朝向。</summary>
        private Vector3 ResolveWish()
        {
            if (input == null)
            {
                return Vector3.zero;
            }

            Vector2 move = input.Move;
            if (move.sqrMagnitude < 0.0001f)
            {
                return Vector3.zero;
            }

            Vector3 forward = chaseCamera != null ? chaseCamera.transform.forward : transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 wish = forward * move.y + right * move.x;
            return wish.sqrMagnitude > 1f ? wish.normalized : wish;
        }

        private void FaceWish(Vector3 wish, float dt)
        {
            if (wish.sqrMagnitude < 0.01f)
            {
                return;
            }

            Quaternion target = Quaternion.LookRotation(wish, Vector3.up);
            float blend = 1f - Mathf.Exp(-OnFootConfig.RotationLerp * dt);
            transform.rotation = Quaternion.Lerp(transform.rotation, target, blend);
        }

        private void AnimateVisual(float move01, bool sprinting, float dt)
        {
            if (visualRoot == null)
            {
                return;
            }

            bool moving = controller.isGrounded && move01 > 0.05f;
            if (moving)
            {
                float frequency = sprinting
                    ? OnFootConfig.BobFrequencySprint
                    : OnFootConfig.BobFrequencyWalk;
                bobPhase += dt * frequency;
                float bob = Mathf.Abs(Mathf.Sin(bobPhase)) * OnFootConfig.BobAmplitude;
                visualRoot.localPosition = new Vector3(0f, bob, 0f);
            }
            else
            {
                bobPhase = 0f;
                visualRoot.localPosition = Vector3.Lerp(
                    visualRoot.localPosition, Vector3.zero, dt * 8f);
            }

            if (lanternTransform != null)
            {
                float swing = Mathf.Sin(Time.time * 2.2f) * 0.12f;
                lanternTransform.localRotation = Quaternion.Euler(swing * 10f, 0f, swing);
            }
        }

        private void CheckRescue()
        {
            if (!hasSpawn)
            {
                return;
            }

            Vector3 p = transform.position;
            bool fell = p.y < rescueFloorY;
            bool outOfBounds = boundsActive
                && (p.x < boundsMin.x - OnFootConfig.RescueMargin
                    || p.x > boundsMax.x + OnFootConfig.RescueMargin
                    || p.z < boundsMin.y - OnFootConfig.RescueMargin
                    || p.z > boundsMax.y + OnFootConfig.RescueMargin);

            if (fell || outOfBounds)
            {
                Teleport(safePoint, spawnRotation);
            }
        }

        private void ApplyVisible()
        {
            if (visualRenderers == null)
            {
                return;
            }

            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null)
                {
                    visualRenderers[i].enabled = visible;
                }
            }
        }

        private void OnDisable()
        {
            jumpQueued = false;
            sprintTouch = false;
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
