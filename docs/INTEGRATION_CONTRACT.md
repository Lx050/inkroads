# 《墨行山河》集成契约（唯一接口基线）

## 产品与技术冻结项
- 平台：Android 手机，Unity 2022.3 LTS，Built-in Render Pipeline，横屏，60/30 fps 自适应。
- 类型：单机第三人称开放世界载具沙盒；完整 10–15 分钟垂直切片，不是联网或商业化版本。
- 美术：程序化低多边形山水、纸张底色、墨色描边与轻量雾；无外部模型/付费素材依赖。
- 操作：手机双区触控；桌面 WASD/方向键、鼠标、E、R、Esc 便于调试验收。
- 核心闭环：出生引导 → 步行 → 上车 → 驾驶探索 → 接取/完成三类任务 → 获得墨印 → 解锁调校 → 结算 → 继续沙盒/重开。
- 内容：1 辆可驾驶机关车、1 张约 1 km² 地图、3 个任务、7 个探索点、轻量 AI 交通与随机路况事件。
- 非目标：战斗、多人、真实车辆模拟、无限地图、内购、账号系统。

## 代码与目录
- 根目录：`/home/user/Doubao/chats/38461889946211842/InkRoads`
- 所有运行时代码使用 `namespace InkRoads`，Unity 2022.3 可用的 C# 语法；避免 C# 10+ 语法。
- 各模块只写自己分配的目录/文件，不改其他模块；MonoBehaviour 不依赖场景里手动拖引用，由 Bootstrap 运行时 Configure。
- 不引入 Input System、URP、Addressables、Cinemachine、TextMeshPro 等外部依赖；使用 UnityEngine.UI、CharacterController、Rigidbody、内置 ShaderLab。
- 每次运行由 `GameBootstrap` 创建唯一场景内容；物体名和公开 API 必须稳定。
- 单位：米、秒、千米/小时；Y 向上。世界中心 (0,0,0)，X/Z 为平面。

## 共享数据：WorldReferences（由 World 模块定义）
```csharp
public sealed class WorldReferences {
    public Vector3 PlayerSpawn;
    public Vector3 VehicleSpawn;
    public Quaternion VehicleRotation;
    public Vector3 CourierPickup;
    public Vector3 CourierDrop;
    public Vector3 RecoveryPickup;
    public Vector3 RecoveryDrop;
    public Vector3 RaceStart;
    public Vector3 RaceFinish;
    public List<Vector3> RaceCheckpoints;
    public List<Vector3> TrafficLoop;
    public List<Transform> DiscoveryPoints;
    public Vector2 BoundsMin;
    public Vector2 BoundsMax;
}
```
`WorldBuilder.Build()` 返回 `WorldReferences`，创建地形、道路、村落、山门、竹林、水岸、地标、碰撞、探索点。可用 `InkArt` 的材质 API，但不能要求手动配置。

## 输入：InkInput（由 UI 模块定义）
```csharp
public sealed class InkInput : MonoBehaviour {
    public Vector2 Move { get; }
    public Vector2 Look { get; }
    public float Throttle { get; }
    public float Steer { get; }
    public bool Brake { get; }
    public bool Handbrake { get; }
    public bool InteractPressed { get; }
    public bool ResetPressed { get; }
    public bool PausePressed { get; }
    public void SetDriving(bool value);
    public void SetPaused(bool value);
    public void ClearEdges();
}
```
桌面输入必须即使未生成触控 UI 也可用；每帧边沿输入只消费一次。

## 步行与镜头（Player / Vehicles）
```csharp
public sealed class OnFootController : MonoBehaviour {
    public static OnFootController Instance { get; }
    public CharacterController Controller { get; }
    public bool ControlEnabled { get; set; }
    public void Configure(InkInput input, ThirdPersonCamera chaseCamera);
    public void Teleport(Vector3 position, Quaternion rotation);
    public void SetVisible(bool value);
}
public sealed class ThirdPersonCamera : MonoBehaviour {
    public void Configure(InkInput input);
    public void FollowOnFoot(Transform target, bool snap = false);
    public void FollowVehicle(Transform target, bool snap = false);
}
public sealed class VehicleController : MonoBehaviour {
    public static VehicleController Instance { get; }
    public bool IsPlayerDriving { get; }
    public float SpeedKph { get; }
    public float Health01 { get; }
    public Transform ExitPoint { get; }
    public void Configure(InkInput input, ThirdPersonCamera chaseCamera);
    public bool CanEnter(Vector3 worldPosition);
    public void EnterVehicle();
    public void ExitVehicle();
    public void ResetVehicle(Vector3 position, Quaternion rotation, bool restoreHealth = true);
    public void ApplyUpgrade(int level);
}
```
上/下车由 Bootstrap 的交互协调器调用；EnterVehicle 隐藏并锁定步行角色，ExitVehicle 把角色放在 ExitPoint 并恢复控制。

## HUD（UI）
```csharp
public sealed class HudController : MonoBehaviour {
    public static HudController Instance { get; }
    public InkInput Input { get; }
    public void SetObjective(string title, string detail, float progress01);
    public void SetPrompt(string text);
    public void SetDriving(bool driving, float speedKph, float health01);
    public void SetResources(int seals, int discoveries);
    public void Toast(string message);
    public void ShowResult(string title, string detail);
    public void HideResult();
    public void SetPaused(bool value);
}
```

## 任务（Missions）
```csharp
public sealed class MissionManager : MonoBehaviour {
    public static MissionManager Instance { get; }
    public string CurrentTitle { get; }
    public string CurrentDetail { get; }
    public float Progress01 { get; }
    public int InkSeals { get; }
    public int CompletedCount { get; }
    public int VehicleUpgradeLevel { get; }
    public event Action Changed;
    public void Configure(WorldReferences world);
    public void NotifyDiscovery(string id);
    public void ResetSlice();
}
```
任务自行用触发器/距离检测和 `OnFootController.Instance`、`VehicleController.Instance` 推进；只在 `Changed` 中请求刷新 HUD。奖励只结算一次，PlayerPrefs 存档带版本并可损坏回退。送信限 180 秒；寻卷限 240 秒且取卷后强制步行护送；巡山限 150 秒并依次通过 4 个标亭返回村落。完成后出现结算但允许继续沙盒。

## 沙盒（Sandbox）
```csharp
public sealed class SandboxDirector : MonoBehaviour {
    public int DiscoveredCount { get; }
    public event Action Changed;
    public void Configure(WorldReferences world);
    public void SetPaused(bool value);
    public void ResetDynamicEvents();
}
```
AI 交通、随机落石/横风/商队路况和探索点必须轻量、对象数量有上限；发现点调用 `MissionManager.Instance.NotifyDiscovery(id)`。

## 水墨表现（Art）
```csharp
public sealed class InkPalette {
    public Color Paper, Ink, Jade, Cinnabar, Mist;
}
public static class InkArt {
    public static InkPalette DefaultPalette();
    public static Material CreateInkMaterial(Color color);
    public static Material CreateTerrainMaterial();
    public static void Apply(GameObject root);
    public static void ConfigureCamera(Camera camera);
}
```
Shader 必须在 Built-in 管线可编译，支持 Android/OpenGL ES 3；不使用屏幕后处理包。场景可用顶点色/纹理/雾与简化轮廓实现。

## 音频（Audio）
```csharp
public sealed class AudioDirector : MonoBehaviour {
    public static AudioDirector Instance { get; }
    public void Configure();
    public void Tick(float speed01, bool driving);
    public void Play(string id); // ui, enter, exit, complete, discover, impact
    public void SetPaused(bool value);
}
```
用代码生成 PCM AudioClip，形成引擎、风声、提示音；无音频文件依赖，控制总音量与并发。

## 工程与验收（Build/QA）
- Agent 10 独占 `ProjectSettings/`、`Packages/`、`Assets/Scripts/Editor/`、`Assets/Scripts/Tests/`、`Tools/`、`Docs/BUILD.md`、`Docs/QA.md`。
- 提供菜单 `Ink Roads/Build Android` 与 `Ink Roads/Validate Slice`；Android 包名 `com.maniforld.inkroads`，竖屏禁用，横屏，最低 API 26，IL2CPP/ARM64。
- 当前 Linux 环境未安装 Unity/Android SDK；已提供本地 .NET 引用编译与可重复静态验证，但不得声称已生成 APK 或已在 Unity/真机运行。

## 集成原则
- 主整合者独占 `Assets/Scripts/Core/GameBootstrap.cs`、交互协调、场景/说明整合，不改模块内部实现，发现接口偏差先适配。
- 所有模块应处理 `Configure` 未调用、空引用、重复初始化、暂停/重开等边界；静态 Instance 在 OnDestroy 清理。
- 任何模块不得自行禁止整个 GameObject（会导致其他协调失效），优先禁用自身组件/渲染。
- 完成标准：源码闭合、可由 Bootstrap 创建全部对象、键盘与触控均可操作、任务和沙盒闭环、构建入口和测试说明齐全。
