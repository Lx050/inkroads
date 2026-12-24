# 《墨行山河》运行与 Android 构建

## 1. 环境

- Unity **2022.3.62f1**，Built-in Render Pipeline。
- 安装 Unity 模块：**Android Build Support**、**Android SDK & NDK Tools**、**OpenJDK**。
- 工程不依赖 URP、Input System、Cinemachine、TextMeshPro、Addressables、外部模型或付费素材。
- 静态 Python 验证只需要 Python 3；可选 C# 引用编译另需 .NET 8 SDK 和 Unity 引用程序集，程序集不随工程重复分发。

## 2. 打开与试玩

1. 用 Unity Hub 添加本目录 `InkRoads`，以 2022.3.62f1 打开。
2. 等待 uGUI 包和内置模块导入，打开 `Assets/Scenes/Main.unity`。
3. 若场景丢失，执行菜单 **Ink Roads → Create Play Scene** 重新创建入口。
4. 点击 Play。`GameBootstrap` 会生成地形、路网、角色、车辆、任务、交通、UI 和程序化音频，无需手工拖引用。
5. 桌面使用 WASD/方向键、鼠标、E、R、Space、Esc；手机界面使用摇杆、观察区、踏板和按钮。

首次导入后先执行 **Ink Roads → Validate Slice**。通过后会写入 `Docs/unity-validation.txt`；此检查不替代 Play 或真机试玩。

## 3. 构建 APK

在 Unity 菜单执行 **Ink Roads → Build Android**。菜单会自动：

- 执行坐标、任务参数、交通上限、主场景 GUID 和 Shader 导入检查；
- 设置包名 `com.maniforld.inkroads`、横屏、最低 API 26、ARM64、IL2CPP、OpenGL ES 3；
- 关闭 App Bundle，输出 APK 到 `Build/Android/InkRoads-v0.1.0.apk`。

也可在已安装 Unity/Android 模块的机器上使用命令行：

```bash
Unity -batchmode -projectPath "/path/to/InkRoads" \
  -executeMethod InkRoads.AndroidBuildAndValidation.BuildAndroid \
  -quit -logFile "/path/to/InkRoads/Build/Android/build.log"
```

请把 `Unity` 替换为本机 Unity 编辑器可执行文件完整路径。只有 BuildPlayer 返回成功且 APK 文件实际存在，才能标记构建通过。

## 4. 可重复源码验证

在工程根目录运行：

```bash
python Tools/validate_project.py
```

脚本检查文件/接口结构、禁用依赖、Android 设置、场景 GUID、EventSystem、网格代表性绕序、赛程数值、事件碰撞和设计契约，并写入 `Docs/static-validation.txt`。

如本机另有 .NET 8 和 Unity 引用 DLL，可追加：

```bash
python Tools/validate_project.py \
  --dotnet "/path/to/dotnet" \
  --unity-refs "/path/to/unityrefs" \
  --editor-ref "/path/to/unityrefs/UnityEditor.dll"
```

引用编译用于发现 C# 类型/API 错误，不等于 Unity 编辑器导入成功，也不等于 Shader、IL2CPP 或 Android 构建通过。

## 5. 真机安装

```bash
adb install -r "Build/Android/InkRoads-v0.1.0.apk"
```

建议使用横屏，测试刘海/打孔屏 Safe Area、双指同时转向和油门、后台切换、静音/音量、中文显示和 10 分钟持续驾驶。低端设备可将 `Application.targetFrameRate` 从 60 调为 30。

## 6. 当前验证边界

- 已完成：设计契约 strict/draft PASS；全部运行时和编辑器 C# 引用编译 0 警告、0 错误；源码与数值静态验证。
- 未在当前环境执行：Unity 编辑器导入、Play 模式、Shader 实编译、IL2CPP、APK 构建、Android 安装和真人试玩。
- 因此本交付是**可导入的完整源码垂直切片**，不是已经验收完成的 APK 发布包。
