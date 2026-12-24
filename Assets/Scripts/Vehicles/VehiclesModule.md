# 《墨行山河》载具与第三人称镜头模块（Vehicles）

本目录只包含载具与镜头运行时代码，不依赖外部模型、贴图、Input System、URP、Cinemachine、TMPro、Addressables。

## 文件清单

| 文件 | 职责 |
| --- | --- |
| `VehicleTuning.cs` | 单档街机物理参数结构 + 三档预设（素车 / 轻墨 / 螭龙机关，等级 0..2） |
| `VehicleVisualBuilder.cs` | 程序化低多边形水墨机关车外观（墨色底盘、宣纸座舱、朱红饰条、青玉灯笼）与四轮动画引用 |
| `VehicleController.cs` | Rigidbody 街机载具：驾驶、随速转向、制动/手刹、碰撞损耗、翻倒/落水/出界复位、上下车交接、三档升级 |
| `ThirdPersonCamera.cs` | 步行/驾驶双模式平滑跟随、触控/鼠标观察、射线遮挡拉回、切镜吸附 |

## 契约 API 对照（与 Docs/INTEGRATION_CONTRACT.md 冻结签名一致）

### VehicleController
- `static VehicleController Instance`（OnDestroy 清理）
- `bool IsPlayerDriving` / `float SpeedKph` / `float Health01` / `Transform ExitPoint`
- `Configure(InkInput input, ThirdPersonCamera chaseCamera)`（可重复调用，重复调用只刷新引用）
- `bool CanEnter(Vector3 worldPosition)`
- `EnterVehicle()` / `ExitVehicle()`
- `ResetVehicle(Vector3 position, Quaternion rotation, bool restoreHealth = true)`
- `ApplyUpgrade(int level)`（等级越界自动夹紧到 0..2）

### ThirdPersonCamera
- `Configure(InkInput input)`
- `FollowOnFoot(Transform target, bool snap = false)`
- `FollowVehicle(Transform target, bool snap = false)`

补充方法（不破坏冻结接口）：`VehicleController.SetWorldBounds(min, max, waterY)`、`SetPaused(bool)`；`ThirdPersonCamera.SetPaused(bool)`。

## 实现要点

### 驾驶与稳定
- Rigidbody 街机模型：驱动沿车体前向加力，横向抓地消除侧滑；未驾驶时强抓地驻车防溜车。
- 转向随速递减：转向角在极速时收窄到约 35%；低重心质心 + 直立稳定力矩，硬撞击允许翻倒但不会持续翻滚。
- 制动沿车速方向减速；手刹降低横向抓地并附加阻力，允许短滑。
- 极速截断：达到档位极速后不再给油。

### 损耗与复位
- 碰撞按相对速度折算车况损耗，0.6s 碰撞冷却；损毁后回到最近安全点并补满车况，附带 2s 无敌。
- 翻倒（上方向量 < 0.30）、落水（Y < 水面高度）、出界（X/Z 越界）各持续 1.2s 后自动回到最近安全姿态，不补车况。
- 最近安全点：直立、在界内、低速时持续记录。

### 上下车
- 上车调用 `OnFootController.EnterVehicleHandoff()`；下车调用 `OnFootController.ExitVehicleHandoff(ExitPoint)`，可见性、控制与角色传送均由 Player 模块交接方法负责。
- 相机跟随切换由 Bootstrap 交互协调器统一调用，模块内部不抢切镜。

### 镜头
- 步行：距离 3.2m / 高 1.5m / FOV 55；驾驶：距离 5.2m / 高 2.2m / FOV 62，FOV 平滑过渡。
- 观察角由 `InkInput.Look` 驱动，俯仰夹紧 -25°..65°；目标层级碰撞体不参与遮挡判定。
- `snap: true` 时机位与枢轴瞬间对齐目标身后；`false` 时枢轴按跟随系数平滑插值。

## 边界与自查

- **FixedUpdate**：只做刚体受力、旋转与抓地；只读 Update 缓存的模拟轴，不直接访问输入边沿。
- **Update**：采样并缓存油门/转向/制动/手刹，更新车轮视觉、安全状态计时与安全点；不写刚体速度。
- **LateUpdate（镜头）**：只做机位/观察角/FOV 计算，不读写物理状态。
- **暂停/恢复**：`SetPaused` 标记 + `Time.timeScale <= 0` 双判定；暂停时物理步进、输入消费、镜头观察全部跳过，恢复后保持姿态。
- **移动端性能**：热循环无堆分配（值类型向量/四元数、无 LINQ、无 `RaycastAll`、无逐帧 `GetComponent`）；镜头每帧仅一条遮挡射线，载具零射线；车轮固定 4 个节点。
- **边界容错**：`Configure` 未调用时属性对空引用返回安全值；`Instance` 在 `OnDestroy` 置空；不禁用整个 GameObject。

## 已知假设

- 输入契约中油门为 0..1 前向，无反向档位；制动将车减速至停止。
- 世界边界与水面高度由协调器经 `SetWorldBounds` 下发；未下发时取 ±400m、水面 Y=-6m 保守缺省。
- 碰撞音效经 `AudioDirector.Instance.Play("impact")` 触发，空引用安全跳过。

## 静态验证（Linux 无 Unity 环境）

- 已核对：冻结 API 签名逐项存在、无禁用依赖命名空间、括号/花括号配平、`FixedUpdate` 仅用 `fixedDeltaTime`、热循环无 `new` 堆分配与逐帧查找。
- 待 Unity 端验收：Playwright/编辑器进入场景后确认 34 模型加载、上车/下车往返、R 复位、翻倒/越界回位、三档升级车速与车况变化、步行/驾驶镜头切换与遮挡拉回。
