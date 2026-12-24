# 墨行山河 · Ink Roads

水墨国风 3D 开放世界 + 载具沙盒（Unity / Android 侧载 APK）。

- 约 1 km² 程序化水墨山水、闭合路网、7 个探索点、AI 交通、并发路况事件（落石 / 路障 / 横风）
- 步行 + 机关车驾驶、上下车、碰撞损耗、翻倒与落水救援
- 三条任务：送信（限时）、寻卷（强制步行护送）、巡山（计时赛，约 978.62 m / 150 s）
- 三档车辆调校、Android 双区触控 + 方向距离 HUD、暂停与结算、本地存档
- 全程序化模型与音频，零外部素材

## 现状

v0.1.4 已在真机（vivo V2338A / Android 16 / arm64）启动成功：画面正常、主角可见、HUD 与任务面板可用。
完整玩法回归尚未逐项走完，见 `docs/POSTMORTEM.md` 第六节。

## 安装

下载 Release 中的 `InkRoads-v0.1.4.apk`，在 Android 手机（arm64、Android 8.0+）上直接安装。
debug 签名，安装时需允许"未知来源"。

## 文档

- [`docs/POSTMORTEM.md`](docs/POSTMORTEM.md) —— 从"装了就崩"到"真机可玩"的完整复盘：每一层根因、6 条可复用经验、9 条踩坑教训、发布检查清单
- [`docs/BUILD.md`](docs/BUILD.md) —— 构建环境、关键参数与命令，含环境陷阱处理
- [`logs/`](logs/) —— 真机 logcat 关键片段（崩溃指纹与修复后对照）

## 构建参数速览

| 项 | 值 |
|---|---|
| Unity | 2022.3.62f1（全球版，changeset `4af31df58517`） |
| 后端 | IL2CPP，`arm64-v8a` 单 ABI |
| min / target SDK | 26 / 34 |
| 图形 | GLES3 |
| 包类型 | APK（`buildAppBundle=false`）、横屏、debug 签名 |
| 其他 | `stripEngineCode=false`，`extractNativeLibs=true` |
