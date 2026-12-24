# 真机日志留证

真机：vivo V2338A（`PD2338`）/ Android 16（SDK 36）/ 页大小 4096 / arm64-v8a / adb 序列号 `10CE6D0CJK001UL`。

## 文件

- `inkroads-logcat-v0.1.2.txt` —— v0.1.2 完整 logcat（217 KB）。这是最典型的一份"引擎修好了、运行时还是崩"的样本。
- `fingerprint-v0.1.2.txt` —— 从上面整份日志里抽出的关键行：`Unable to find type` / `Fatal signal 11` / 栈上落在 `libil2cpp.so` 与 `libunity.so` 的帧。

## v0.1.2 的错误形状（21 条 type 缺失 + SIGSEGV）

```
E Unity: Unable to find type [UnityEngine.AnimationModule.dll] ...   （共 21 条，各种内置模块）
F Fatal signal 11 (SIGSEGV), code 1 (SEGV_MAPERR), fault addr 0xc8 ... in tid ... (UnityMain)
  #00 pc ...  /data/app/.../lib/arm64-v8a/libil2cpp.so
  #01 pc ...  /data/app/.../lib/arm64-v8a/libil2cpp.so
  #02 pc ...  /data/app/.../lib/arm64-v8a/libunity.so
  #03 pc ...  /data/app/.../lib/arm64-v8a/libunity.so
```

读法：**"类型找不到"和"崩在 IL2CPP ↔ 引擎交界"同时出现，基本可以判定引擎库和 IL2CPP 产物不是同一批。**
本项目就是 c1（中国版）时期的 IL2CPP 产物，配上了全球版引擎库。

## 修复后的对照（v0.1.3 / v0.1.4 真机计数）

| 指纹 | v0.1.1 | v0.1.2 | v0.1.3 | v0.1.4 |
|---|---|---|---|---|
| `Unable to initialize the Unity Engine` | 有 | 无 | 无 | 无 |
| `Unable to find type` | — | 21 | 0 | 0 |
| `signal 11 (SIGSEGV)` | — | 有 | 0 | 0 |
| `ArgumentNullException: ... shader` | — | — | 2 | 0 |
| `Can't add 'Text' ... Image already added` | — | — | 1 | 0 |
| `World validation` | — | — | PASS | PASS |
| 画面 | 引擎初始化失败 | 闪退 | 场景正常、主角不可见 | 场景 + 主角 + HUD 正常 |

v0.1.3 / v0.1.4 的计数由装机后 `adb logcat -d | grep -c <指纹>` 得到；v0.1.4 另以 `adb exec-out screencap` 截图确认画面。
