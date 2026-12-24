# 《墨行山河》验证摘要

验证日期：2026-12-24（Asia/Shanghai）。

## 已实际执行

### 1. 设计契约

命令：

```bash
python Tools/validate_design_contract.py Docs/design-contract.json --strict --draft Docs/GDD.md
```

结果：**PASS，0 BLOCK / 0 WARN**。范围锁、规则引用、资源账本、数值断言、状态机和正文对账均由脚本重新计算。

### 2. 源码与 C# 编译

完整验证命令：

```bash
python Tools/validate_project.py \
  --dotnet "/path/to/dotnet" \
  --unity-refs "/path/to/unityrefs" \
  --editor-ref "/path/to/unityrefs/UnityEditor.dll"
```

最终结果：**320 项通过，0 失败**；全部运行时与编辑器 C# **0 警告、0 错误**。报告：`Docs/static-validation.txt`。

- 编译器：.NET SDK 8.0.428，目标 `netstandard2.1`，C# 9。
- UnityEngine 引用：2022.3.62.3。包来源：<https://api.nuget.org/v3-flatcontainer/rocketmodfix.unityengine.redist/2022.3.62.3/rocketmodfix.unityengine.redist.2022.3.62.3.nupkg>。
- 编辑器脚本语法/API 检查另使用 UnityEditor 2020.2.2.1 引用。包来源：<https://api.nuget.org/v3-flatcontainer/unitytechnologies.unityeditor/2020.2.2.1/unitytechnologies.unityeditor.2020.2.2.1.nupkg>。Android 构建仍必须在目标 Unity 2022.3.62f1 编辑器中执行。
- 检查覆盖必需文件、命名空间、禁用依赖、Android 设置、场景 GUID、EventSystem、任务数值、代表性网格绕序、事件碰撞和设计契约。

不带 Unity 引用的默认命令 `python Tools/validate_project.py` 也已执行：**316 项通过，0 失败**。

### 3. 关键复算

- 巡山坐标链：978.6194 m。
- 62 km/h 理论下限：56.8231 s。
- 45 km/h 坐标链估算：78.2896 s。
- 两者均低于 150 秒；该结果只是数学验证，不是真人可达性证据。
- 初始编译暴露的 Unity API/类型错误，以及后续存档清洗错误均已修复并重新编译；最终报告只记录修复后的当前版本。

## 未执行，不得标为通过

- Unity 2022.3.62f1 编辑器实际导入和 `Ink Roads/Validate Slice`。
- Play 模式中的步行、驾驶、三任务、交通、事件和存档全流程。
- Shader 在目标设备上的实际编译与画面检查。
- IL2CPP、Android SDK/NDK 构建和 APK 文件生成。
- Android 真机安装、中文/触控/Safe Area/音频检查、性能与温升测试。

因此当前结论为：**源码垂直切片及编译级验证完成；Unity/Play/APK/真机验收待执行**。详细用例见 `Docs/QA.md`，构建步骤见 `Docs/BUILD.md`。
