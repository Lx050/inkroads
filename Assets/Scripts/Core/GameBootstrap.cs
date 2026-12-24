using UnityEngine;

namespace InkRoads
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        public WorldReferences World { get; private set; }
        public OnFootController Player { get; private set; }
        public VehicleController Vehicle { get; private set; }
        public MissionManager Missions { get; private set; }
        public SandboxDirector Sandbox { get; private set; }
        public HudController Hud { get; private set; }
        public ThirdPersonCamera ChaseCamera { get; private set; }
        public bool IsPaused { get; private set; }

        private InkInput input;
        private AudioDirector audioDirector;
        private bool initialized;
        private bool resultShown;
        private float waypointTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureBootstrap()
        {
            if (Instance != null || Object.FindObjectOfType<GameBootstrap>() != null)
            {
                return;
            }

            GameObject host = new GameObject("InkRoads_GameBootstrap");
            host.AddComponent<GameBootstrap>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Input.multiTouchEnabled = true;
        }

        private void Start()
        {
            BuildSlice();
        }

        private void BuildSlice()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            CreateSunLight();
            World = WorldBuilder.Build();

            GameObject cameraObject = new GameObject("ThirdPersonCamera");
            Camera sceneCamera = cameraObject.AddComponent<Camera>();
            sceneCamera.tag = "MainCamera";
            sceneCamera.nearClipPlane = 0.12f;
            sceneCamera.farClipPlane = 850f;
            sceneCamera.fieldOfView = 55f;
            cameraObject.AddComponent<AudioListener>();
            ChaseCamera = cameraObject.AddComponent<ThirdPersonCamera>();
            InkArt.ConfigureCamera(sceneCamera);

            GameObject hudObject = new GameObject("GameHUD");
            Hud = hudObject.AddComponent<HudController>();
            input = Hud.Input;
            if (input == null)
            {
                input = hudObject.AddComponent<InkInput>();
            }
            ChaseCamera.Configure(input);

            GameObject audioObject = new GameObject("AudioDirector");
            audioDirector = audioObject.AddComponent<AudioDirector>();
            audioDirector.Configure();

            GameObject playerObject = new GameObject("Player_Traveler");
            Player = playerObject.AddComponent<OnFootController>();
            Player.Configure(input, ChaseCamera);
            Player.Teleport(World.PlayerSpawn, Quaternion.identity);
            Player.SetWorldBounds(World.BoundsMin, World.BoundsMax, World.PlayerSpawn, WorldHeightField.WaterLevel - 0.6f);
            Player.ControlEnabled = true;

            GameObject vehicleObject = new GameObject("Vehicle_InkRider");
            Vehicle = vehicleObject.AddComponent<VehicleController>();
            Vehicle.Configure(input, ChaseCamera);
            Vehicle.SetWorldBounds(World.BoundsMin, World.BoundsMax, WorldHeightField.WaterLevel);
            Vehicle.ResetVehicle(World.VehicleSpawn, World.VehicleRotation, true);

            GameObject missionObject = new GameObject("MissionManager");
            Missions = missionObject.AddComponent<MissionManager>();
            Missions.Configure(World);

            GameObject sandboxObject = new GameObject("SandboxDirector");
            Sandbox = sandboxObject.AddComponent<SandboxDirector>();
            Sandbox.Configure(World);

            Missions.Changed += RefreshMissionHud;
            Sandbox.Changed += RefreshSandboxHud;
            input.SetDriving(false);
            ChaseCamera.FollowOnFoot(Player.transform, true);

            RefreshMissionHud();
            RefreshSandboxHud();
            Hud.SetDriving(false, 0f, Vehicle.Health01);
            Hud.HideResult();
            Hud.Toast("欢迎来到墨行山河。靠近机关车按 E 或点“交互”上车。");
        }

        private void Update()
        {
            if (!initialized || input == null)
            {
                return;
            }

            if (input.PausePressed)
            {
                TogglePause();
            }

            if (IsPaused)
            {
                return;
            }

            if (input.ResetPressed)
            {
                RecoverVehicle();
            }

            if (input.InteractPressed)
            {
                ToggleVehicle();
            }

            if (Vehicle != null && audioDirector != null)
            {
                audioDirector.Tick(Mathf.Clamp01(Vehicle.SpeedKph / 80f), Vehicle.IsPlayerDriving);
            }

            if (Vehicle != null && Hud != null)
            {
                Hud.SetDriving(Vehicle.IsPlayerDriving, Vehicle.SpeedKph, Vehicle.Health01);
                if (Vehicle.IsPlayerDriving)
                {
                    Hud.SetPrompt("E / 交互：下车    R / 复位：救援");
                }
                else if (Player != null && Vehicle.CanEnter(Player.transform.position))
                {
                    Hud.SetPrompt("E / 交互：登上机关车");
                }
                else
                {
                    Hud.SetPrompt("前往发光任务印记 · 靠近探索点收录行旅图志");
                }
            }

            waypointTimer -= Time.deltaTime;
            if (waypointTimer <= 0f)
            {
                waypointTimer = 0.2f;
                UpdateWaypoint();
            }

            if (!resultShown && Missions != null && Missions.CompletedCount >= 3)
            {
                resultShown = true;
                Hud.ShowResult("山河已行", "三类行旅委托已完成。你仍可继续探索、寻找遗漏墨印，或在暂停页重开切片。");
                audioDirector.Play("complete");
            }
        }

        private void UpdateWaypoint()
        {
            if (Hud == null || Missions == null || !Missions.HasTarget || ChaseCamera == null)
            {
                if (Hud != null) Hud.SetWaypoint(string.Empty);
                return;
            }

            Vector3 origin = Vehicle.IsPlayerDriving ? Vehicle.transform.position : Player.transform.position;
            Vector3 toTarget = Missions.TargetPosition - origin;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance < 3f)
            {
                Hud.SetWaypoint("目标就在附近");
                return;
            }

            Vector3 cameraForward = ChaseCamera.transform.forward;
            cameraForward.y = 0f;
            float angle = Vector3.SignedAngle(cameraForward.normalized, toTarget.normalized, Vector3.up);
            string direction = Mathf.Abs(angle) < 20f ? "前方" : Mathf.Abs(angle) > 155f ? "后方" : angle < 0f ? "左侧" : "右侧";
            Hud.SetWaypoint("目标 " + Mathf.RoundToInt(distance) + " m · " + direction);
        }

        private void ToggleVehicle()
        {
            if (Vehicle == null || Player == null)
            {
                return;
            }

            if (Vehicle.IsPlayerDriving)
            {
                Vehicle.ExitVehicle();
                input.SetDriving(false);
                ChaseCamera.FollowOnFoot(Player.transform, false);
                audioDirector.Play("exit");
                Hud.Toast("已下车。步行可进入狭窄探索区域。");
                return;
            }

            if (Missions.RequiresOnFoot)
            {
                Hud.Toast("古卷需步行护送，送达前不能上车。");
                return;
            }

            if (!Vehicle.CanEnter(Player.transform.position))
            {
                Hud.Toast("请靠近机关车再交互。");
                return;
            }

            Vehicle.EnterVehicle();
            input.SetDriving(true);
            ChaseCamera.FollowVehicle(Vehicle.transform, false);
            audioDirector.Play("enter");
            Hud.Toast("驾驶已接管：油门、转向与制动均可触控。");
        }

        private void RecoverVehicle()
        {
            if (Vehicle == null)
            {
                return;
            }

            Vector3 position = Vehicle.IsPlayerDriving
                ? Vehicle.transform.position + Vector3.up * 2f
                : World.VehicleSpawn;
            Quaternion rotation = Vehicle.IsPlayerDriving ? Quaternion.Euler(0f, Vehicle.transform.eulerAngles.y, 0f) : World.VehicleRotation;
            Vehicle.ResetVehicle(position, rotation, false);
            audioDirector.Play("ui");
            Hud.Toast("机关车已扶正并移至安全位置，车况未修复。");
        }

        public void TogglePause()
        {
            if (!initialized)
            {
                return;
            }

            SetPaused(!IsPaused);
        }

        public void SetPaused(bool value)
        {
            if (IsPaused == value)
            {
                return;
            }

            IsPaused = value;
            if (value && Missions != null)
            {
                Missions.SaveNow();
            }
            Time.timeScale = value ? 0f : 1f;
            if (input != null)
            {
                input.SetPaused(value);
                input.ClearEdges();
            }
            if (Hud != null)
            {
                Hud.SetPaused(value);
            }
            if (Sandbox != null)
            {
                Sandbox.SetPaused(value);
            }
            if (audioDirector != null)
            {
                audioDirector.SetPaused(value);
            }
        }

        public void RestartSlice()
        {
            if (!initialized)
            {
                return;
            }

            SetPaused(false);
            if (Vehicle.IsPlayerDriving)
            {
                Vehicle.ExitVehicle();
            }
            Missions.ResetSlice();
            Sandbox.ResetSlice();
            Player.Teleport(World.PlayerSpawn, Quaternion.identity);
            Player.SetVisible(true);
            Player.ControlEnabled = true;
            Vehicle.ResetVehicle(World.VehicleSpawn, World.VehicleRotation, true);
            Vehicle.ApplyUpgrade(Missions.VehicleUpgradeLevel);
            input.SetDriving(false);
            ChaseCamera.FollowOnFoot(Player.transform, true);
            resultShown = false;
            Hud.HideResult();
            RefreshMissionHud();
            RefreshSandboxHud();
            Hud.Toast("切片已重开，存档与奖励已清空。");
        }

        private static void CreateSunLight()
        {
            if (Object.FindObjectOfType<Light>() != null)
            {
                return;
            }

            GameObject sunObject = new GameObject("InkSun");
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.82f, 1f);
            sun.intensity = 0.9f;
            sun.shadows = LightShadows.None;
            sunObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            RenderSettings.sun = sun;
        }

        private void RefreshMissionHud()
        {
            if (Hud == null || Missions == null)
            {
                return;
            }

            Hud.SetObjective(Missions.CurrentTitle, Missions.CurrentDetail, Missions.Progress01);
            Hud.SetResources(Missions.InkSeals, Sandbox != null ? Sandbox.DiscoveredCount : 0);
            Vehicle.ApplyUpgrade(Missions.VehicleUpgradeLevel);
        }

        private void RefreshSandboxHud()
        {
            if (Hud == null || Missions == null || Sandbox == null)
            {
                return;
            }

            Hud.SetResources(Missions.InkSeals, Sandbox.DiscoveredCount);
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && initialized)
            {
                SetPaused(true);
            }
        }

        private void OnApplicationQuit()
        {
            if (Missions != null)
            {
                Missions.SaveNow();
            }
        }

        private void OnDestroy()
        {
            if (Missions != null)
            {
                Missions.Changed -= RefreshMissionHud;
            }
            if (Sandbox != null)
            {
                Sandbox.Changed -= RefreshSandboxHud;
            }
            Time.timeScale = 1f;
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
