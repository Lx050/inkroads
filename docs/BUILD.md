# 构建说明（Android / Linux 构建机）

## 环境

- Unity `2022.3.62f1`（**全球版**，`Editor/Unity`，changeset `4af31df58517`）+ Android Build Support（SDK/NDK/OpenJDK 11）
- Gradle 7.5.1 / AGP 7.4.2
- 构建机为 Linux 无桌面环境（`-batchmode -nographics`）

## 关键参数

```
bundleVersion       0.1.4
bundleVersionCode   5
targetSdkVersion    34          minSdk 26
architecture        ARM64 only
scriptingBackend    IL2CPP
graphicsAPIs        GLES3
orientation         LandscapeLeft
stripEngineCode     false       ← 必须，否则换引擎库后会类型缺失
buildAppBundle      false       ← 产 APK，不产 AAB
```

构建入口：`Assets/Scripts/Editor/AndroidBuildAndValidation.cs` 的 `InkRoads.AndroidBuildAndValidation.BuildAndroid`。

## 命令

```bash
env -u HTTP_PROXY -u HTTPS_PROXY -u http_proxy -u https_proxy \
    -u ALL_PROXY -u all_proxy -u NO_PROXY -u no_proxy \
  setsid nohup /home/user/Unity/2022.3.62f1/Editor/Unity \
    -batchmode -nographics -quit \
    -projectPath <PROJECT> \
    -executeMethod InkRoads.AndroidBuildAndValidation.BuildAndroid \
    -logFile <PROJECT>/Logs/build.log &
```

三个必须注意的点：

1. **空的代理变量必须清掉**。环境里存在空的 `HTTP_PROXY/HTTPS_PROXY` 时，Android `sdkmanager` 会直接 `MalformedURLException: no protocol:` 而构建在"Detecting Android SDK"处中断。`-u` 清空全部代理变量。
2. **必须 `setsid nohup`**，否则会话回收会带走构建进程，日志看起来像"莫名中断"。
3. **换引擎库之后必须清缓存全量重打**（IL2CPP 全量重生成）。只跑 Gradle `assembleRelease` 会保留旧的 `libil2cpp.so` / `global-metadata.dat`，装上去就是 `Unable to find type` + `SIGSEGV`。

## 许可证

```bash
unity auth login --insecure-storage     # 浏览器/受控链接点 Allow
unity license activate --personal --accept-eula
unity license status                    # 期望：Unity Personal Version / Assigned
```

`auth login` 成功 ≠ 有权限。若编辑器日志出现 `Access token is unavailable` / `Found 0 entitlement groups`，是缺 `license activate` 这一步。
登录通道有时效：浏览器点 `Allow` 时 CLI 进程必须还活着，否则拿到的 code 无人消费。

## 换引擎库时的核对口径

```bash
# 包内数据版本串
unzip -p app.apk assets/bin/Data/globalgamemanagers | strings | grep -m1 2022.3
# 引擎库版本串 + 是否国内版
unzip -p app.apk lib/arm64-v8a/libunity.so > libunity.so
strings libunity.so | grep -E "2022.3.62f1|china_unity"
# 三个 .so 的 BuildId 必须是同一批次新值
readelf -n lib/arm64-v8a/libil2cpp.so | grep -i build
```

判定标准：`globalgamemanagers` 与 `libunity.so` 的版本串一致、`china_unity` 命中 0、`libil2cpp.so` 与 `global-metadata.dat` 的 mtime 晚于换库时刻。

## 真机验收

```bash
adb install -r -d Build/Android/InkRoads-vX.Y.Z.apk
adb shell am start -n com.maniforld.inkroads/com.unity3d.player.UnityPlayerActivity
adb logcat -d | grep -c "Unable to find type"     # 0
adb logcat -d | grep -c "signal 11"               # 0
adb exec-out screencap -p > screen.png
```

`INSTALL_FAILED_ABORTED: User rejected permissions` = 手机锁屏，解锁后重试即可（不是包的问题）。
