#!/usr/bin/env python3
import argparse
import json
import math
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[1]
FAILURES = []
PASSES = []


def require(condition, label):
    if condition:
        PASSES.append(label)
    else:
        FAILURES.append(label)


def read(relative):
    return (ROOT / relative).read_text(encoding="utf-8")


def sub(a, b):
    return tuple(a[i] - b[i] for i in range(3))


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def dot(a, b):
    return sum(a[i] * b[i] for i in range(3))


def normal(a, b, c):
    return cross(sub(b, a), sub(c, a))


def check_static():
    required = [
        "Assets/Scenes/Main.unity",
        "Assets/Scripts/Core/GameBootstrap.cs",
        "Assets/Scripts/Editor/AndroidBuildAndValidation.cs",
        "Assets/Scripts/Player/OnFootController.cs",
        "Assets/Scripts/Vehicles/VehicleController.cs",
        "Assets/Scripts/World/WorldBuilder.cs",
        "Assets/Scripts/Missions/MissionManager.cs",
        "Assets/Scripts/Sandbox/SandboxDirector.cs",
        "Assets/Scripts/UI/HudController.cs",
        "Assets/Scripts/Art/InkArt.cs",
        "Assets/Scripts/Audio/AudioDirector.cs",
        "Assets/Shaders/InkLambert.shader",
        "Assets/Shaders/InkWashTerrain.shader",
        "Packages/manifest.json",
        "ProjectSettings/ProjectSettings.asset",
        "ProjectSettings/ProjectVersion.txt",
        "Docs/GDD.md",
        "Docs/design-contract.json",
        "Docs/BUILD.md",
        "Docs/QA.md",
    ]
    for relative in required:
        require((ROOT / relative).is_file(), "存在 " + relative)

    scripts = list((ROOT / "Assets/Scripts").rglob("*.cs"))
    require(len(scripts) >= 35, "C# 模块文件数量 >= 35")
    banned = ["UnityEngine.InputSystem", "Unity.RenderPipelines", "Cinemachine", "Addressables", "TMPro"]
    for path in scripts:
        text = path.read_text(encoding="utf-8")
        require("namespace InkRoads" in text, "命名空间 " + path.name)
        for token in banned:
            require(token not in text, "无禁用依赖 " + token + " / " + path.name)
        require(text.count("{") == text.count("}"), "花括号配平 " + path.name)

    manifest = json.loads(read("Packages/manifest.json"))
    for package in ["com.unity.ugui", "com.unity.modules.audio", "com.unity.modules.physics", "com.unity.modules.ui"]:
        require(package in manifest["dependencies"], "包依赖 " + package)

    settings = read("ProjectSettings/ProjectSettings.asset")
    require("AndroidMinSdkVersion: 26" in settings, "最低 Android API 26")
    require(re.search(r"targetArchitectures:\s*\n\s*Android: 2", settings) is not None, "Android ARM64")
    require(re.search(r"scriptingBackend:\s*\n\s*Android: 1", settings) is not None, "Android IL2CPP")
    require("com.maniforld.inkroads" in settings, "Android 包名")

    bootstrap_guid = re.search(r"guid: ([0-9a-f]{32})", read("Assets/Scripts/Core/GameBootstrap.cs.meta")).group(1)
    scene_guid = re.search(r"guid: ([0-9a-f]{32})", read("Assets/Scenes/Main.unity.meta")).group(1)
    require(bootstrap_guid in read("Assets/Scenes/Main.unity"), "主场景引用正确 Bootstrap GUID")
    require(scene_guid in read("ProjectSettings/EditorBuildSettings.asset"), "Build Settings 引用主场景 GUID")
    require("typeof(EventSystem)" in read("Assets/Scripts/UI/HudController.cs"), "运行时创建 EventSystem")
    require("ConfigureLoop" in read("Assets/Scripts/World/WorldRoadBuilder.cs"), "世界数学验证入口")

    batch = read("Assets/Scripts/World/WorldMeshBatch.cs")
    require("AddQuad(c0, c1, c2, c3" in batch, "箱体朝外绕序")
    require("AddTri(b0, t1, b1)" in batch and "AddTri(apex, t1, t0)" in batch, "圆柱/圆锥朝外绕序")

    events = read("Assets/Scripts/Sandbox/SandboxRoadEvents.cs")
    require("root, true" in events, "落石/路障保留碰撞")
    require("offset.sqrMagnitude > 35f * 35f" in events, "横风限制在 35 m 内")
    require("Time.deltaTime, ForceMode.Impulse" in events, "横风冲量与帧率无关")


def check_geometry():
    c = [(-1,-1,-1),(1,-1,-1),(1,-1,1),(-1,-1,1),(-1,1,-1),(1,1,-1),(1,1,1),(-1,1,1)]
    faces = [(0,1,2,3),(4,7,6,5),(3,2,6,7),(0,4,5,1),(1,5,6,2),(0,3,7,4)]
    for face in faces:
        a, b, d, e = [c[i] for i in face]
        n = normal(a, b, d)
        center = tuple(sum(p[i] for p in (a,b,d,e)) / 4 for i in range(3))
        require(dot(n, center) > 0, "箱体面朝外 " + str(face))

    b0 = (1,0,0)
    b1 = (math.cos(.2),0,math.sin(.2))
    t0 = (.5,2,0)
    t1 = (.5*math.cos(.2),2,.5*math.sin(.2))
    n = normal(b0,t1,b1)
    require(dot(n,(1,0,0)) > 0, "圆柱侧面朝外")
    require(normal((0,2,0),t1,t0)[1] > 0, "圆锥顶面朝上")
    require(normal((-1,0,-1),(-1,0,1),(1,0,1))[1] > 0, "水面朝上")
    require(normal((1,0,0),(-1,0,0),(-1,0,1))[1] > 0, "道路朝上")


def check_numbers():
    points = [(0,-172),(0,-140),(190,20),(0,180),(-190,20),(10,-4)]
    distance = sum(math.dist(points[i], points[i+1]) for i in range(len(points)-1))
    require(abs(distance - 978.619393895) < .001, "赛程距离复算 978.6194 m")
    require(abs(distance/(62/3.6) - 56.8231) < .001, "初始极速理论时间 56.8231 s")
    require(abs(distance/(45/3.6) - 78.2896) < .001, "45 km/h 时间 78.2896 s")
    require(distance/(62/3.6) < 150 and distance/(45/3.6) < 150, "巡山时间低于 150 s")
    contract = read("Docs/design-contract.json")
    gdd = read("Docs/GDD.md")
    require("978.6194" in contract and "978.6194" in gdd, "契约与 GDD 使用同一赛程距离")
    mission = read("Assets/Scripts/Missions/MissionIds.cs")
    for value in [180.0,240.0,150.0]:
        require(str(value) in mission, "任务时限 " + str(value))


def check_contract():
    command = [sys.executable, str(ROOT/"Tools/validate_design_contract.py"), str(ROOT/"Docs/design-contract.json"),
               "--strict", "--draft", str(ROOT/"Docs/GDD.md")]
    result = subprocess.run(command, text=True, capture_output=True)
    require(result.returncode == 0, "设计契约 strict + draft 校验")
    if result.returncode != 0:
        print(result.stdout)
        print(result.stderr)


def check_compile(dotnet, refs, editor_ref):
    require(dotnet is not None and pathlib.Path(dotnet).is_file(), "提供 dotnet 可执行文件")
    require(refs is not None and pathlib.Path(refs).is_dir(), "提供 Unity 引用目录")
    if FAILURES:
        return
    refs = pathlib.Path(refs).resolve()
    with tempfile.TemporaryDirectory(prefix="inkroads-compile-") as tmp:
        tmp = pathlib.Path(tmp)
        items = []
        for path in sorted(refs.glob("*.dll")):
            if editor_ref is None and path.name == "UnityEditor.dll":
                continue
            items.append('<Reference Include="'+path.stem+'"><HintPath>'+str(path)+'</HintPath><Private>false</Private></Reference>')
        excludes = "**/Tests/**" if editor_ref else "**/Editor/**;**/Tests/**;**/Core/EditorSceneFactory.cs"
        defines = "<DefineConstants>UNITY_EDITOR</DefineConstants>" if editor_ref else ""
        csproj = '''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>netstandard2.1</TargetFramework>
<LangVersion>9.0</LangVersion><Nullable>disable</Nullable><EnableDefaultCompileItems>false</EnableDefaultCompileItems>
<NoWarn>CS0067;CS0414;CS0649</NoWarn>'''+defines+'''</PropertyGroup><ItemGroup>
<Compile Include="'''+str(ROOT/"Assets/Scripts")+'''/**/*.cs" Exclude="'''+str(ROOT/"Assets/Scripts")+'''/Editor/**;'''+str(ROOT/"Assets/Scripts")+'''/Tests/**;'''+str(ROOT/"Assets/Scripts")+'''/Core/EditorSceneFactory.cs" />
</ItemGroup><ItemGroup>'''+''.join(items)+'''</ItemGroup></Project>'''
        if editor_ref:
            csproj = csproj.replace('Exclude="'+str(ROOT/"Assets/Scripts")+'/Editor/**;'+str(ROOT/"Assets/Scripts")+'/Tests/**;'+str(ROOT/"Assets/Scripts")+'/Core/EditorSceneFactory.cs"',
                                    'Exclude="'+str(ROOT/"Assets/Scripts")+'/Tests/**"')
        project = tmp/"check.csproj"
        project.write_text(csproj, encoding="utf-8")
        result = subprocess.run([str(dotnet),"build",str(project),"--nologo"],text=True,capture_output=True)
        require(result.returncode == 0, "全部 C# 引用编译")
        if result.returncode != 0:
            print(result.stdout)
            print(result.stderr)
        else:
            require("0 Warning(s)" in result.stdout and "0 Error(s)" in result.stdout, "编译 0 警告 0 错误")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--dotnet")
    parser.add_argument("--unity-refs")
    parser.add_argument("--editor-ref")
    args = parser.parse_args()
    check_static()
    check_geometry()
    check_numbers()
    check_contract()
    if args.dotnet or args.unity_refs:
        check_compile(args.dotnet, args.unity_refs, args.editor_ref)
    lines = ["《墨行山河》源码验证", ""]
    lines.extend("PASS " + item for item in PASSES)
    lines.extend("FAIL " + item for item in FAILURES)
    lines.append("")
    lines.append("结果：" + ("PASS" if not FAILURES else "FAIL"))
    lines.append("说明：本脚本不替代 Unity Play、Shader 实编译、APK 构建或真机试玩。")
    report = "\n".join(lines) + "\n"
    (ROOT/"Docs/static-validation.txt").write_text(report, encoding="utf-8")
    print("\n".join(lines[-4:]))
    print("通过项：" + str(len(PASSES)) + "；失败项：" + str(len(FAILURES)))
    return 1 if FAILURES else 0


if __name__ == "__main__":
    sys.exit(main())
