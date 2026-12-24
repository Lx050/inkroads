# 墨行山河 · Ink Roads

水墨国风 3D 开放世界 + 载具沙盒（Unity / Android 侧载 APK）。

- 约 1 km² 程序化水墨山水、闭合路网、7 个探索点、AI 交通、并发路况事件（落石 / 路障 / 横风）
- 步行 + 机关车驾驶、上下车、碰撞损耗、翻倒与落水救援
- 三条任务：送信（限时）、寻卷（强制步行护送）、巡山（计时赛，约 978.62 m / 150 s）
- 三档车辆调校、Android 双区触控 + 方向距离 HUD、暂停与结算、本地存档
- 全程序化模型、材质与音频，零外部素材依赖

## 现状

v0.1.4 已在真机（vivo V2338A / Android 16 / arm64）启动成功：画面正常、主角可见、HUD 与任务面板可用。
完整玩法回归尚未逐项走完，见 [`docs/POSTMORTEM.md`](docs/POSTMORTEM.md) 第六节。

## 装到手机上

下载 [Release v0.1.4](https://github.com/Lx050/inkroads/releases/tag/v0.1.4) 里的 `InkRoads-v0.1.4.apk`，arm64 + Android 8.0+ 手机直接侧载（debug 签名，需允许"未知来源"）。

## 打开工程

1. 安装 Unity **2022.3.62f1** 与 Android Build Support（SDK / NDK / OpenJDK 11）
2. 用 Unity 打开本仓库根目录，加载 `Assets/Scenes/Main.unity`
3. 菜单 `Ink Roads/Validate Slice` 先校验，再 Play
4. 出 APK：菜单 `Ink Roads/Build Android`，或见 [`docs/BUILD.md`](docs/BUILD.md)

命令行自检：`python Tools/validate_project.py`

> `Library/`、`Build/`、`Logs/` 不入库（见 `.gitignore`），首次打开由 Unity 自行生成。

## 文档

- [`docs/POSTMORTEM.md`](docs/POSTMORTEM.md) —— 从"装了就崩"到"真机可玩"的完整复盘：每一层根因、6 条可复用经验、9 条踩坑教训、发布检查清单
- [`docs/BUILD-ENV-TRAPS.md`](docs/BUILD-ENV-TRAPS.md) —— 构建环境的三个隐形杀手（空代理变量 / 会话回收 / 许可证未 activate）与命令
- [`docs/BUILD.md`](docs/BUILD.md) —— 工程内的运行与 Android 构建说明
- [`docs/GDD.md`](docs/GDD.md) / [`docs/VALIDATION.md`](docs/VALIDATION.md) / [`docs/QA.md`](docs/QA.md) —— 设计契约、校验口径与 QA
- [`logs/`](logs/) —— 真机 logcat 原始日志与错误指纹对照

## 构建参数速览

| 项 | 值 |
|---|---|
| Unity | 2022.3.62f1（全球版，changeset `4af31df58517`） |
| 后端 | IL2CPP，`arm64-v8a` 单 ABI |
| min / target SDK | 26 / 34 |
| 图形 | GLES3，Built-in RP |
| 包类型 | APK（`buildAppBundle=false`）、横屏、debug 签名 |
| 其他 | `stripEngineCode=false`，`extractNativeLibs=true` |

## 许可

MIT，见 [`LICENSE`](LICENSE)。
