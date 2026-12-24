墨行山河 — Unity Android 开放世界载具沙盒垂直切片
====================================================

打开方式
1. 安装 Unity 2022.3.62f1，以及 Android Build Support / SDK & NDK / OpenJDK。
2. 用 Unity 打开本目录，加载 Assets/Scenes/Main.unity。
3. 执行 Ink Roads/Validate Slice，再点击 Play。
4. 构建 APK：Ink Roads/Build Android。

内容
- 约 1 km² 程序化水墨山水世界与闭合路网。
- 第三人称步行、机关车驾驶、上下车、碰撞损耗与救援。
- 送信、寻卷、巡山三类完整任务，墨印与三档调校。
- 7 个探索点、AI 交通、落石/路障/横风事件。
- Android 触控 HUD、目标方向/距离、暂停、结算、重开与本地存档。
- 程序化模型、材质和音频，无外部素材依赖。

验证
在工程根目录运行：python Tools/validate_project.py

文档
- Docs/BUILD.md：运行、验证和 Android 构建步骤。
- Docs/QA.md：验收用例及当前证据边界。
- Docs/VALIDATION.md：已执行的 320 项检查、编译证据与未执行边界。
- Docs/GDD.md：当前玩法规格与数值复算。

当前状态
全部 C# 已完成 Unity 引用编译检查（0 警告、0 错误）。当前环境没有 Unity/Android SDK，因此未生成 APK，未执行 Unity Play 或真机验收。
