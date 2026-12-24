# 墨行山河 v0.1.0 Android APK 构建与校验报告

生成时间：2026-12-24 18:45 (CST)

## 产物

| 项目 | 值 |
| --- | --- |
| 文件 | `Build/Android/InkRoads-v0.1.0.apk` |
| 大小 | 14,055,455 bytes (13.4 MiB) |
| SHA-256 | `43b01d349a8ef9b9ab36c84e3e3d9d8812518348ecfdc0e7cedce60dcb9ca5a9` |
| 包名 | `com.maniforld.inkroads` |
| versionName / versionCode | `0.1.0` / `1` |
| minSdk / targetSdk | 26 / 35 |
| 应用名 | 墨行山河 |
| 屏幕方向 | `screenOrientation=0`（landscape），启动 Activity `com.unity3d.player.UnityPlayerActivity` |
| 打包 ABI | 仅 `arm64-v8a`（libil2cpp.so / libmain.so / libunity.so，均为 ELF64 AArch64） |
| 脚本后端 | IL2CPP（`assets/bin/Data/Managed/Metadata/global-metadata.dat`，3,256,704 bytes） |
| 签名 | apksigner verify 通过（APK Signature Scheme v2），证书 `CN=Android Debug`（`launcher/build.gradle` 的 release 复用了 debug signingConfig，Unity 默认行为） |
| 类型 | APK（非 AAB，`buildAppBundle=false`） |

## 构建链路

1. Unity 2022.3.62f1（全球版）`InkRoads.AndroidBuildAndValidation.BuildAndroid` 完成 Player 打包：
   `*** Tundra build success (197.80 seconds), 366 items updated, 702 evaluated`，产出 ARM64 `libil2cpp.so`、
   strip 后拷贝至 `Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/src/main/jniLibs/arm64-v8a/`，
   Unity 数据（boot.config / globalgamemanagers / level0 等）写入 `assets/bin/Data`。
   证据日志：`/home/user/Unity/logs/build-android-9.log`
2. Unity 内置 Gradle 调用因 Host 侧 PKIX 失败无法解析 AGP 7.4.2：
   JDK 默认 cacerts 不含出网链路 CA，`SSLHandshakeException: PKIX path building failed`。
   处理：以系统 CA 生成 PKCS12 信任库 `/home/user/Unity/certs/system-ca.p12`，通过
   `JAVA_TOOL_OPTIONS=-Djavax.net.ssl.trustStore=...` 注入；验证同一 JDK 直连返回 `code=200`。
3. 直接对 Unity 生成的 Gradle 工程执行 `assembleRelease`（Gradle 7.5.1 + AGP 7.4.2，OpenJDK 11）：
   `BUILD SUCCESSFUL in 4m 39s`，产物 `launcher/build/outputs/apk/release/launcher-release.apk`，
   已复制为 `Build/Android/InkRoads-v0.1.0.apk`。
   证据日志：`/home/user/Unity/logs/gradle-assemble-1.log`（下载缓存 `~/.gradle` 约 370 MB，可断点续跑）

## 校验

`Tools/verify_apk.py --apk ... --build-tools .../build-tools/34.0.0` → **14/14 通过**，
报告：`Docs/apk-verification.txt`。覆盖：ZIP 全条目 CRC、无重复条目、SHA-256、classes.dex 魔数、
ARM64 原生库与 ELF 头、ABI 唯一性、Unity 序列化数据、resources.arsc + Manifest、apksigner 签名与证书、
aapt badging、包名/版本、SDK 级别（26/35）、native-code=arm64-v8a、Activity 与横屏。

## 已知边界

- 本容器无 `/dev/kvm`、无 ADB 设备，**未做真机安装与运行验收**；APK 的可安装性来自签名/Manifest/ABI/资源/DEX 的静态证据。
- 签名为 debug 证书；上架或分发前需替换为正式 keystore 并重新签名。
- Unity CLI 许可证为 Personal 席位，令牌约 20 分钟过期，`UnityEntitlementLicense.xml` 依赖令牌，**不存在可离线生效的 `Unity_lic.ulf`**；因此正式流程改为「Unity 生成 Gradle 工程 → Gradle 独立出包」，构建不再受许可证 TTL 约束。
