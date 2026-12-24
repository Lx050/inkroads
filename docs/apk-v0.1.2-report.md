# InkRoads v0.1.2 — 全球版引擎库重打包报告

**结论**：v0.1.0 / v0.1.1 的 “Unable to initialize the Unity Engine.” 根因是**引擎原生库来自中国版分支 `origin/2022.3/china_unity/release`（2022.3.62f1c1）**，而 Player 数据由全球版编辑器 2022.3.62f1 产出，`globalgamemanagers` 序列化版本校验不通过。v0.1.2 已把 `libunity.so` / `libmain.so` / `unity-classes.jar` 全部替换为**全球版 `origin/2022.3/release`（2022.3.62f1 / 4af31df58517）**，其余打包参数沿用 v0.1.1，静态校验 14/14 通过。

## 1. 产物

| 项 | 值 |
|---|---|
| 文件 | `Build/Android/InkRoads-v0.1.2.apk` |
| 大小 | 18,258,523 B（比 v0.1.1 大 4.2 MB：全球版 `libunity.so` 未做 Unity 导出期的额外裁剪，包内为完整 25.1 MB） |
| SHA-256 | `ad65f74609388702709841fa89f754aadb86cc892302491a6bb556391525daab` |
| versionCode / versionName | 3 / 0.1.2 |
| package | com.maniforld.inkroads |
| minSdk / targetSdk | 26 / **34** |
| ABI | **arm64-v8a（唯一）** |
| 签名 | debug keystore（v2，与 v0.1.0/v0.1.1 同一签名，可覆盖安装） |
| 包型 | APK（非 AAB），横屏（screenOrientation=0，landscape） |
| 打包方式 | **AGP `./gradlew assembleRelease`（Gradle 7.4.2 via Unity 内置 Gradle 7.5.1 启动器），无任何手工 zip 重打包** |

对照件保留：`InkRoads-v0.1.0.apk`(14,055,455 B / `43b01d34…`)、`InkRoads-v0.1.1.apk`(14,055,451 B / `f79573ce…`)。

## 2. 根因与修复动作

| 阶段 | 证据 |
|---|---|
| 真机 logcat | `E/Unity: Invalid serialized file version. File: ".../assets/bin/Data/globalgamemanagers". Expected version: 2022.3.62f1c1. Actual version: 2022.3.62f1.` + `I/Unity: Built from 'origin/2022.3/china_unity/release' branch, Version '2022.3.62f1c1 (b0109b07edb8)'` |
| 旧库（中国版） | `Variations/il2cpp/Release/Libs/arm64-v8a/libunity.so` 25,197,056 B，版本串 `2022.3.62f1c1 (b0109b07edb8)`，分支 `china_unity` |
| 新库（全球版） | 官方 2022.3.62f1 全球 AndroidPlayer 包（changeset `4af31df58517`）解出 `libunity.so` 25,175,544 B，版本串 `2022.3.62f1 (4af31df58517)` / `2022.3.62f1_4af31df58517`，`china_unity` 命中 **0** |
| 覆盖位置 | ① `Editor/Data/PlaybackEngines/AndroidPlayer/Variations/il2cpp/Release/Libs/arm64-v8a/{libunity.so,libmain.so}`（源，供后续导出）② `Gradle/unityLibrary/src/main/jniLibs/arm64-v8a/{libunity.so,libmain.so}`（本次实际打包输入）③ `Gradle/unityLibrary/libs/unity-classes.jar` ← 全球版 `classes.jar`（160,365 B, sha256 `cf2894fd…`） |
| 数据侧 | `assets/bin/Data/globalgamemanagers` 头部版本串 = `2022.3.62f1`（`level0`、`sharedassets0.assets` 同）→ 与引擎串现在**完全一致** |
| 中国版库备份 | `/tmp/libunity_cn_backup.so`、`/tmp/libmain_cn_backup.so`（仅在容器 /tmp，仅作对照，不参与交付） |

> 获取渠道说明：本机 `download.unity3d.com` 被网络层 **302 重定向到 `download.unitychina.cn`**（同名路径发布的是 c1 构建，677,831,833 B），这就是上一轮误判 f1c1 为“官方常态”的原因。全球版真包（677,423,115 B）经海外主机（US Akamai 边缘）取得，`libunity.so` 完整校验后才落盘。

## 3. 交付前全量校验（实测）

### 3.1 verify_apk.py：14/14 PASS
`Docs/apk-verification-v0.1.2.txt`（JSON）：APK exists / ZIP CRC 完整 / 无重复条目 / DEX 魔数 / Unity ARM64 原生库 / ARM64 唯一 ABI / Unity 序列化数据 / resources / 签名校验 / aapt badging / 包名版本 / SDK 级别 / native-code / UnityPlayerActivity+横屏 —— 全部 `passed: true`。

### 3.2 逐 .so 的 LOAD `Align`（`readelf -lW`，包内解出实测）

| 库 | 大小(B) | LOAD Align |
|---|---|---|
| `lib/arm64-v8a/libunity.so` | 25,175,544 | **0x4000** |
| `lib/arm64-v8a/libmain.so` | 6,728 | **0x4000** |
| `lib/arm64-v8a/libil2cpp.so` | 22,199,496 | **0x4000** |

### 3.3 整包 16 KB 页对齐
`build-tools/35.0.0/zipalign -c -P 16 -v 4 InkRoads-v0.1.2.apk` → **exit 0 / Verification succesful**（27 条 OK，全部条目含 `.so` 通过）。
（注：BT 34.0.0 的 zipalign 不支持 `-P`，已装 BT 35.0.0 完成此项检查。）

### 3.4 `extractNativeLibs` 实际值
`aapt2 dump xmltree --file AndroidManifest.xml` → `android:extractNativeLibs(0x010104ea)=true`；Gradle 侧 `launcher` 与 `unityLibrary` 均 `packagingOptions.jniLibs.useLegacyPackaging true`；`android:installLocation=0(auto)`。

### 3.5 包内 .so 的压缩方法（`unzip -v`）
| 条目 | 长度 | 方法 | 打包大小 |
|---|---|---|---|
| `lib/arm64-v8a/libunity.so` | 25,175,544 | **Defl:N** | 10,454,834 |
| `lib/arm64-v8a/libmain.so` | 6,728 | **Defl:N** | 2,550 |
| `lib/arm64-v8a/libil2cpp.so` | 22,199,496 | **Defl:N** | 6,176,853 |

即 .so 是 **Deflate 压缩**存放（AGP 默认行为）。因为 `extractNativeLibs=true` 走 legacy 路径，`lib/ arm64-v8a/*.so` 会在**安装期一并解压到 `/data/app/.../lib/arm64/`**，运行时加载的是解压后的文件，包内是否 4 KB/16 KB 对齐不参与加载（这与 logcat 里 `D/nativeloader: Load .../lib/arm64/libmain.so ... ok` 的路径一致）。

### 3.6 dex 中 UnityPlayerActivity
`unzip -o classes.dex` → `strings classes.dex | grep -c 'com/unity3d/player/UnityPlayerActivity'` = **1**；`aapt dump badging` 的 `launchable-activity: name='com.unity3d.player.UnityPlayerActivity'`。release 构建 `minifyEnabled false`（launcher release/debug 两个 buildType 均是）。

### 3.7 引擎库身份自查（包内）
- `strings lib/arm64-v8a/libunity.so | grep -m1 '2022\.3\.62f1'` → `2022.3.62f1 (4af31df58517)`
- `strings lib/arm64-v8a/libunity.so | grep -c china_unity` → **0**
- 包内 `libunity.so` sha256 前缀 `ad10f8d05ab6542b0409…`，与主机侧全球版原文件一致（字节级同源，未经二次加工）
- `libmain.so` → `2022.3.62f1_4af31df58517`

### 3.8 ABI 兼容性（换库安全性实测）
- 全球版 `libunity.so` 导出符号 **237** 个，中国版（c1）导出 **237** 个，**双向差集为空**（`llvm-nm -D --defined-only` + `comm`）。
- `libil2cpp.so`（由 f1c1 编辑器编译）的 262 个未定义符号中，Unity 侧（`il2cpp*/Unity*/scripting*`）符号**缺失数 = 0**。
→ 两版库的对外接口完全一致，差异只在版本串/构建标识，换库不会造成符号解析失败。

## 4. 真机验收（请按此抓，不要盲抓）

```bash
# macOS 一次装好 adb
brew install --cask android-platform-tools

# 手机：设置 → 关于手机 → 连点“版本号”7 次开开发者选项 → 开发者选项 → USB 调试 开
# 连线后手机弹窗点“允许 USB 调试”，终端确认设备在线：
adb devices        # 应看到设备号 + device

# 清缓冲并只盯关键 tag
adb logcat -c && adb logcat -s Unity ActivityManager libc DEBUG > inkroads-v012.log
```
然后**手动点开 InkRoads 图标**复现，让 App 跑 10 秒，Ctrl-C 停 logcat，把 `inkroads-v012.log` 前 50 行发回。

**判据（三条同时满足即成功）**
1. `I/Unity: Built from 'origin/2022.3/release' branch, Version '2022.3.62f1 (4af31df58517)'` ← **不能再出现 `china_unity` 与 `c1`**
2. **不再出现** `Invalid serialized file version` / `Unknown error occurred while loading 'globalgamemanagers'` / `Unable to initialize the Unity Engine`
3. `ActivityManager: Displayed com.maniforld.inkroads/com.unity3d.player.UnityPlayerActivity: +xxxms`

**若仍失败，最有用的三行（原样发回即可）**
- 任何 `E/Unity:` 行（尤其 `Invalid serialized file version` 的 Expected/Actual 两个串）
- 任何 `F/libc` / `F/DEBUG` 的 `signal 11 (SIGSEGV)` + `backtrace:` 前 10 帧
- `D/nativeloader: Load .../lib/arm64/{libunity,libil2cpp}.so` 是否 `ok`

## 5. 已知边界（未做，且不建议现在做）

- **armeabi-v7a 未补编**：需重新跑一次 Unity IL2CPP（要编辑器许可证，CLI 令牌约 20 分钟过期，需你点一次 “Allow Login Request”）。当前故障与 ABI 无关，v0.1.2 仍是 arm64 单 ABI。
- **libil2cpp.so 仍由 f1c1 编辑器编译产出**（同一 Unity 2022.3.62 的 IL2CPP，ABI/符号一致，仅版本串不同；序列化版本校验发生在引擎读 Data 阶段，与该库无关）。若 v0.1.2 的真机 log 出现 `libil2cpp` 相关符号缺失/崩溃，则下一步才是“用全球版编辑器重跑 IL2CPP 编译”。
- 静态与包结构层面的成因（缺件、压缩方式、对齐、minify、targetSdk 35 运行时策略）在 v0.1.1 已逐项排除，v0.1.2 的差异**只有引擎库身份**这一项。
