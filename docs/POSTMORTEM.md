# 《墨行山河》Android 真机跑通复盘（v0.1.0 → v0.1.4）

> 一句话结论：**编译通过、静态校验通过，都不等于能玩；唯一有效的验收是"真机启动到可操作画面 + 关键 logcat 计数为 0"。**
> 本项目从"打包成功但一装就崩"到"真机可玩"，代价是 5 个版本、约 2 次误判、1 次构建环境自残、若干次无效授权往返。

---

## 一、项目是什么

水墨国风 3D 开放世界 + 载具沙盒，Unity 2022.3.62f1 + IL2CPP + arm64 单 ABI，产出侧载 APK（非 AAB）。

- 包名 `com.maniforld.inkroads`，应用名「墨行山河」
- 场景：约 1 km² 程序化水墨山水、闭合路网、7 个探索点、AI 交通、并发路况事件（落石/路障/横风）
- 玩法：步行 + 机关车驾驶 + 上下车 + 碰撞损耗 + 翻倒/落水救援 + 三任务（送信限时、寻卷强制步行护送、巡山计时赛）
- 全程序化模型与音频，零外部素材

---

## 二、时间线与每一层的真实根因

| 版本 | 现象 | 真实根因 | 修法 |
|---|---|---|---|
| v0.1.0 / v0.1.1 | 启动弹 `Unable to initialize the Unity Engine` | 中国版引擎库（`2022.3.62f1c1`）配全球版数据 → `Invalid serialized file version. globalgamemanagers Expected 2022.3.62f1c1, Actual 2022.3.62f1` | 换全球版 `libunity.so` / `libmain.so` / `unity-classes.jar`（changeset `4af31df58517`） |
| v0.1.2 | 上述错误消失，改为 21 条 `Unable to find type [UnityEngine.AnimationModule.dll]` + `Fatal signal 11 (SIGSEGV)` in UnityMain | c1 时期生成的 **旧 IL2CPP 产物** 与全球版引擎模块表不一致 | **清缓存后全量重打**（IL2CPP 全量重生成）+ `stripEngineCode=false`，不能只 `assembleRelease` |
| v0.1.3 | 引擎正常初始化、世界校验 PASS、画面出现，但**主角不可见**、左上信息框空白 | ① `Shader.Find(...)` 在 Player 构建里返回 null → `ArgumentNullException: shader` → 角色渲染器与提灯整段没建出来；② UGUI 同一 GameObject 先挂 `Image` 再挂 `Text` → `Can't add 'Text' ... a 'Image' is already added` → `NullReferenceException` | ③ 统一 shader 降级链 + null 守卫；④ `MakeText` 改为在父节点下新建子节点挂 `Text` |
| v0.1.4 | 真机启动正常：人物出现、任务面板有字、目标距离/交互键/暂停键齐全 | 修复过程中又踩新坑：手写 `GraphicsSettings.m_AlwaysIncludedShaders` 塞了两个非法内置项，叠加自定义 shader 后内置资源打包器写 `unity_builtin_extra` 失败（连挂 7 次构建） | ① `GraphicsSettings.asset` 恢复原样，不再写 Always Included；② 自定义 shader 移到 `Assets/Resources/InkShaders/`（保留 .meta/GUID），`ShaderFallback` 增加 `Resources.Load<Shader>("InkShaders/<name>")` 二级兜底；③ 注销构建脚本里的 `EnsureAlwaysIncludedShaders` |

---

## 三、得（可复用的成功经验）

### 1. 真机 logcat 是唯一裁决者，且要按"错误指纹"计数
每次装机后固定 grep 四类指纹，直接给数字，不给感觉：

```bash
adb logcat -d | grep -c "Unable to find type"      # 期望 0
adb logcat -d | grep -c "signal 11"                # 期望 0
adb logcat -d | grep -c "ArgumentNullException"    # 期望 0
adb logcat -d | grep -E "World validation|Version"  # 期望 PASS / 与包一致
adb exec-out screencap -p > screen.png              # 留证，肉眼确认画面
```

这一条直接省掉了"改一版—猜一版"的三轮循环。

### 2. 引擎库与引擎数据必须"同源同 changeset"，用串核不用文件名核
文件名里的 `2022.3.62f1` 和 `2022.3.62f1c1` 差一个后缀就是两个世界。可靠做法是三方对串：

- 包内 `assets/bin/Data/globalgamemanagers` 头部的版本串
- `lib/arm64-v8a/libunity.so` 内的 `2022.3.62f1 (<changeset>)` 字符串
- `readelf -n` 取三个 `.so` 的 BuildId，确认是同一批次新产物（防止"只换了库、IL2CPP 还是旧的"）

另外：`download.unity3d.com` 在本机会被 302 到 `download.unitychina.cn`，拿全球版必须走未被重定向的源；用 `strings libunity.so | grep china_unity` 可判定是否为国内版。

### 3. 换引擎库 = 必须全量重打 IL2CPP
只替换 `libunity.so` 而不重新生成 `libil2cpp.so` 与 `global-metadata.dat`，问题只会从"版本不匹配"变成"类型找不到 + SIGSEGV"。判断是否真的重打：`global-metadata.dat` 与 `libil2cpp.so` 的 mtime 必须晚于换库时刻，BuildId 必须是新值。

### 4. 构建环境的三个隐形杀手
- **空的代理变量**：环境里存在空 `HTTP_PROXY/HTTPS_PROXY` 会让 Android `sdkmanager` 直接报 `MalformedURLException: no protocol:`。构建一律用
  `env -u HTTP_PROXY -u HTTPS_PROXY -u http_proxy -u https_proxy -u ALL_PROXY -u all_proxy -u NO_PROXY -u no_proxy <命令>`。
- **会话回收**：长构建必须 `setsid nohup`，否则终端会话一断进程就没。
- **许可证 ≠ 已登录**：`unity auth login` 成功只代表有身份，编辑器仍会 `Found 0 entitlement groups` / `Access token is unavailable`；必须补
  `unity license activate --personal --accept-eula`，`unity license status` 显示 `Unity Personal Version / Assigned` 才算过闸。

### 5. 交付链路自动化：出包 → 短链 → 安装 → 留证，全在助手侧闭环
用户只要能装的包。有效链路是：构建产物 → 上传取短链 → `adb install -r -d` → `am start` → 抓 logcat 计数 → 截图 → 才把包给用户。用户不需要知道路径、参数、ABI。

### 6. `adb install` 报 `INSTALL_FAILED_ABORTED: User rejected permissions` 多半只是锁屏
不是签名问题、不是包问题。`adb shell dumpsys window | grep isKeyguardShowing` 为 `true` 时安装必定失败（安装确认弹窗被锁屏挡住）。轮询等解锁再装即可：

```bash
for i in $(seq 1 20); do
  [ "$(adb shell dumpsys window | grep -c isKeyguardShowing=true)" = "0" ] && adb install -r -d app.apk && break
  sleep 5
done
```

---

## 四、失（代价与教训）

### 1. 把"编译成功 / 静态校验通过"当成完成
这是最大的失分点。v0.1.0、v0.1.1、v0.1.2 三次都是"报告写得很漂亮、装上就崩"。**验收标准必须写死为行为级**：能启动、能看到画面、能操作、关键错误计数为 0。

### 2. 半修最贵
换库不重打 IL2CPP、只改参数不查包内实际串，都会把一次排查变成两次。修根因，不做症状级补丁。

### 3. 为了"保险"去改引擎清单，结果把打包器弄挂
`GraphicsSettings` 的 Always Included Shaders 是引擎内部结构，手工写 `fileID` 极易写错；写错的表现是 `Failed to write file: .../unity_builtin_extra`（伴随 `m_LockCount == 0`），看起来像文件系统/缓存问题，实际是资源清单问题。**更稳的替代方案**：自定义 shader 放 `Resources/` 用 `Resources.Load`，代码侧写降级链兜底。

### 4. `Shader.Find` 在 Player 构建里会返回 null，且编辑器不报
所有运行时取 shader 的地方都必须有空守卫，并且**失败时不要抛异常**——一旦抛在构建 UI/角色的中途，后续对象整段不会生成，表现为"功能莫名消失"而不是"报错一下"。

### 5. UGUI 一个 GameObject 只能有一个 Graphic
`Image` + `Text` 同挂必然失败。文字一律做成子节点，并顺手关掉 `raycastTarget`，避免挡住触控。

### 6. 在"登录授权"上打转太久
CLI 登录通道有时效，浏览器点完 `Allow Login Request` 时如果 CLI 进程已超时退出，拿到的 code 就无人消费（表现为一个裸的 `{"status":404}`）。正确姿势：先起受控登录进程（`--insecure-storage --verbose --log-proxy`），把链接与有效期一次性说清，用户点完立刻验 `auth status`。

### 7. 网络问题先量再猜
Mac 侧浏览器全部 `ERR_CONNECTION_CLOSED`，一度被当成 Unity 站点问题。实际是系统代理（Clash `127.0.0.1:7897`）整体失效，且 Tailscale 服务上还留着代理设置。排查口径：`scutil --proxy` + `networksetup -getwebproxy <服务名>`（**每个网络服务都要看**，不止 Wi-Fi）。

### 8. 沟通失分：把中间态和决策抛给用户
用户明确表达"我只要 APK，你全权执行"。仍在过程中反复汇报细节、要求确认技术细节，属于把自己的工作成本转嫁给用户。正确做法：默认执行，只在**物理上必须用户本人做**的事（解锁手机、点一次授权）上开口，且一句话说清做哪个动作、做完不用回话。

### 9. 不必要的前提假设会烧时间
16 KB 页对齐、`.so` 压缩、手工 zip 重打包这几条都是假设驱动的摸索，实际设备页 4096、`extractNativeLibs=true`、`LOAD Align=0x4000` 已满足，`build-tools 34` 也没有 `zipalign -P 16`。**先测量设备与包内事实，再决定要不要改。**

---

## 五、定稿的发布检查清单

打包必须满足（已脚本化校验，14 项全 PASS）：

- `versionName` / `versionCode` 单调递增；包名不变
- 只有 `arm64-v8a` 一个 ABI；`stripEngineCode=false`
- `libunity.so` 版本串与 `globalgamemanagers` 版本串一致，且 `china_unity` 命中为 0
- `libil2cpp.so` / `global-metadata.dat` 为本次构建新产物（BuildId + mtime 双证据）
- `targetSdk 34`、横屏、debug 签名、zipalign 通过

真机验收必须满足：

- 启动无 `Unable to initialize the Unity Engine`
- `Unable to find type` = 0，`signal 11` = 0，`ArgumentNullException/shader` = 0
- 画面出得来，主角可见，HUD 文字有内容，交互键/暂停键可点
- 截图留证（一张启动画面、一张操作后画面）

---

## 六、当前状态与未完成项

- v0.1.4 已装进真机并成功启动：人物出现、任务面板文字正常、目标距离与交互/暂停控件齐备。
- 未完成：完整玩法回归（三任务全流程、上下车、翻倒/落水救援、结算与存档）尚未在真机逐项走完——远程点测过程中 USB 连接中断，需要重新连机后补测。
- 已知脆弱点：Unity Personal 许可证 token 不持久，长时间不开工后重新构建可能需要补一次 `license activate --personal --accept-eula`。
