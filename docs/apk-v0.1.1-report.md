# 墨行山河 v0.1.1 兼容版 APK — 构建与实测证据

生成时间：2026-12-24 18:50 (CST) ｜ 目标机：Xiaomi 18（Android 16 / HyperOS 3）

## 1. 产物

| 项 | v0.1.0（对照，装机报错） | v0.1.1（兼容版） |
| --- | --- | --- |
| 文件 | `Build/Android/InkRoads-v0.1.0.apk` | `Build/Android/InkRoads-v0.1.1.apk` |
| 大小 | 14,055,455 B | 14,055,451 B |
| SHA-256 | `43b01d34…9ca5a9` | `f79573ce6a644cac2aed2061c9e29dd8ba7c3dda8feb692c34edaa75bb0e7f71` |
| versionCode / versionName | 1 / 0.1.0 | **2 / 0.1.1** |
| targetSdk | 35 | **34** |
| installLocation | preferExternal(2) | **auto(0)** |
| extractNativeLibs | true | **true（显式）** |
| useLegacyPackaging | 未显式设置 | **true（launcher + unityLibrary 均显式）** |
| minifyEnabled | false | **false** |
| ABI | arm64-v8a | arm64-v8a |
| 签名 | Android Debug（v2 方案） | 同 |

## 2. 用户要求逐项实测

| 检查项 | 实测结果 | 判定 |
| --- | --- | --- |
| `libil2cpp.so` LOAD Align | `0x4000` | 满足 16 KB 页 |
| `libmain.so` LOAD Align | `0x4000` | 满足 16 KB 页 |
| `libunity.so` LOAD Align | `0x4000` | 满足 16 KB 页 |
| `zipalign -c -P 16 4` | build-tools **34.0.0 不支持 `-P`**（`invalid option -- 'P'`，`-P` 为 BT 35+ 引入）；改用 `zipalign -c -p -v 4` → **ALIGN_OK** | 说明见下 |
| APK 内 .so 压缩方式 | 三个 .so 均 **Deflate**；Stored 仅 `resources.arsc` | 配合 `extractNativeLibs=true` 安装期解压，APK 内偏移不影响加载 |
| `extractNativeLibs` 实际值 | `android:extractNativeLibs=true`（xmltree 实测） | 符合要求 |
| dex 中 UnityPlayerActivity | `classes.dex | strings | grep com/unity3d/player/UnityPlayerActivity` → **命中 1 次** | 未被裁掉 |
| verify_apk.py | 13/14 通过；唯一 FAIL 是脚本硬编码期望 `0.1.0` 的 Package identity | 见 `Docs/apk-verification-v0.1.1.txt` |

> 关于 `-P 16`：本机只装了 build-tools 34.0.0，`-P` 选项不存在，无法执行该命令。但因为本包采用 legacy 打包（.so 压缩 + `extractNativeLibs=true`），安装时系统会把 .so 解压到 `lib/arm64` 目录，**APK 内 zip 偏移的对齐要求不适用**；真正决定 16 KB 页能否加载的是 ELF 的 `p_align`，实测三库均为 0x4000，已满足。

## 3. 已排除的三个假设（都有实测证据）

1. **16 KB 页对齐不足** —— 三库 LOAD Align 全为 `0x4000`，不是成因。
2. **.so 被压缩 / zipalign 丢失** —— .so 确实 Deflate，但 `extractNativeLibs=true` 属 legacy 路径，安装期解压，不依赖包内对齐。
3. **APK 被非 AGP 工具重打包** —— 没有。`Build/Android/InkRoads-v0.1.0.apk` 是 `launcher/build/outputs/apk/release/launcher-release.apk` 的**字节级拷贝**（14,055,455 B 一致），全程 `gradlew assembleRelease`，未用 python zipfile 或任何手工改包。

## 4. 对先前一处判断的更正

先前把「`libunity.so` 内含 `2022.3.62f1c1` 构建串」当成中国版污染，**这个结论是错的**。已从官方 CDN 取 `changeset 4af31df58517` 的 `UnitySetup-Android-Support-for-Editor-2022.3.62f1.pkg`（677,831,833 B）并解包验证：**官方全球版 Android 支持包里的 `libunity.so`（25,197,056 B）同样带 `2022.3.62f1c1_b0109b07edb8` 串**。也就是说 f1 编辑器 + 该 AndroidPlayer 的配对是 Unity 官方常态，不是本次失败的原因。

## 5. 仍然存疑、需真机日志定位的部分

静态侧证据已排除打包错误、ABI 缺失、数据缺失（`assets/bin/Data` 下 boot.config / globalgamemanagers / level0 / sharedassets0.assets / `unity default resources` / Resources/unity_builtin_extra / Managed/Metadata/global-metadata.dat / ScriptingAssemblies.json / RuntimeInitializeOnLoads.json 均在）、Manifest 结构（UnityPlayerActivity、横屏、meta-data 齐全）、签名与 CRC。剩余高概率方向：IL2CPP 与 Player 数据的运行时配对、设备侧加载器策略（HyperOS 3 / Android 16）、或 GPU 初始化（GLES3）失败。这三点只有 `logcat` 能区分。

## 6. 真机日志抓取（MacBook）

```bash
# 1) 装 adb
brew install --cask android-platform-tools

# 2) 手机：设置 → 我的设备 → 全部参数与信息 → 连续点「OS 版本」7 次开启开发者选项
#    设置 → 更多设置 → 开发者选项 → 打开「USB 调试」与「USB 安装」

# 3) 连线后确认授权
adb devices          # 手机弹「允许 USB 调试」→ 勾选「一律允许」→ 允许

# 4) 清日志并过滤，复现崩溃
adb logcat -c
adb logcat -s Unity ActivityManager libc AndroidRuntime DEBUG > ~/inkroads.log
#    另开一个终端：启动 App（或 adb shell am start -n com.maniforld.inkroads/com.unity3d.player.UnityPlayerActivity）
#    Ctrl-C 结束抓取

# 5) 把前 50 行 + 关键行发回
head -50 ~/inkroads.log
grep -nE 'Unable to initialize|FATAL|libunity|libil2cpp|il2cpp|global-metadata|dlopen|GLES|EGL' ~/inkroads.log
```

安装/重装命令（保留旧版对照时先卸 v0.1.0 再装 v0.1.1，避免 versionCode 冲突不需要卸载，直接 `-r` 覆盖即可）：

```bash
adb install -r InkRoads-v0.1.1.apk
```
