#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace InkRoads
{
    public static class AndroidBuildAndValidation
    {
        public const string PackageName = "com.maniforld.inkroads";
        public const string OutputPath = "Build/Android/InkRoads-v0.1.4.apk";

        [MenuItem("Ink Roads/Validate Slice")]
        public static void ValidateSliceMenu()
        {
            string report = ValidateSlice();
            Debug.Log(report);
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Ink Roads 验证", report, "确定");
            }
        }

        [MenuItem("Ink Roads/Build Android")]
        public static void BuildAndroid()
        {
            string validation = ValidateSlice();
            Debug.Log(validation);

            ConfigureAndroid();
            // 着色器已移到 Assets/Resources/InkShaders 下，由 Resources 保证进包，
            // 不再改写 GraphicsSettings 的 Always Included Shaders（改写会触发变体爆炸与写入失败）。
            // EnsureAlwaysIncludedShaders(false);
            Directory.CreateDirectory("Build/Android");
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(EditorSceneFactory.MainScenePath, true)
            };
            AssetDatabase.SaveAssets();

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { EditorSceneFactory.MainScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException("Ink Roads Android 构建失败：" + report.summary.result);
            }

            string message = "APK 已生成：" + Path.GetFullPath(OutputPath) + "\n大小：" + report.summary.totalSize + " bytes";
            Debug.Log(message);
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Ink Roads 构建完成", message, "确定");
            }
        }

        private static void ConfigureAndroid()
        {
            PlayerSettings.companyName = "Maniforld";
            PlayerSettings.productName = "墨行山河";
            PlayerSettings.bundleVersion = "0.1.4";
            PlayerSettings.Android.bundleVersionCode = 5;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageName);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.stripEngineCode = false;
            EditorUserBuildSettings.buildAppBundle = false;
        }


        /// <summary>
        /// 把程序化材质实际用到的着色器写入 ProjectSettings/GraphicsSettings.asset 的
        /// Always Included Shaders，避免 Player 构建里 Shader.Find 返回 null。
        /// </summary>
        private static void EnsureAlwaysIncludedShaders(bool saveAsset)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("GraphicsSettings.asset 未找到，跳过着色器常驻配置。");
                return;
            }

            SerializedObject settings = new SerializedObject(assets[0]);
            SerializedProperty list = settings.FindProperty("m_AlwaysIncludedShaders");
            if (list == null)
            {
                Debug.LogWarning("m_AlwaysIncludedShaders 属性未找到，跳过着色器常驻配置。");
                return;
            }

            string[] wanted = ShaderFallback.AlwaysIncluded;
            for (int i = 0; i < wanted.Length; i++)
            {
                Shader shader = Shader.Find(wanted[i]);
                if (shader == null)
                {
                    Debug.LogWarning("着色器不存在，跳过常驻配置：" + wanted[i]);
                    continue;
                }

                bool present = false;
                for (int k = 0; k < list.arraySize; k++)
                {
                    SerializedProperty element = list.GetArrayElementAtIndex(k);
                    if (element.objectReferenceValue == shader)
                    {
                        present = true;
                        break;
                    }
                }

                if (!present)
                {
                    list.InsertArrayElementAtIndex(list.arraySize);
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                    Debug.Log("常驻着色器已加入：" + wanted[i]);
                }
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            if (saveAsset)
            {
                AssetDatabase.SaveAssets();
            }
        }

        private static string ValidateSlice()
        {
            List<string> failures = new List<string>();
            List<string> warnings = new List<string>();
            StringBuilder report = new StringBuilder();
            report.AppendLine("《墨行山河》Unity 编辑器验证");
            report.AppendLine("Unity " + Application.unityVersion);

            Require(File.Exists(EditorSceneFactory.MainScenePath), "主场景 Assets/Scenes/Main.unity", failures);
            Require(typeof(GameBootstrap) != null, "GameBootstrap 类型", failures);
            Require(typeof(OnFootController) != null, "步行控制器", failures);
            Require(typeof(VehicleController) != null, "载具控制器", failures);
            Require(typeof(MissionManager) != null, "任务管理器", failures);
            Require(typeof(SandboxDirector) != null, "沙盒管理器", failures);
            Require(typeof(HudController) != null, "触控 HUD", failures);
            Require(typeof(AudioDirector) != null, "程序化音频", failures);

            ValidateWorld(failures);

            Require(VehicleTuningPresets.Get(0).topSpeedKph > 0f, "素车极速配置", failures);
            Require(VehicleTuningPresets.Get(0).healthMax > 0f, "素车车况配置", failures);
            for (int i = 1; i <= VehicleTuningPresets.MaxLevel; i++)
            {
                Require(VehicleTuningPresets.Get(i).topSpeedKph > VehicleTuningPresets.Get(i - 1).topSpeedKph,
                    "极速档位递增 " + i, failures);
            }
            Require(Mathf.Approximately(MissionDefinitions.RaceTimeLimit, 150f), "巡山时限 150 秒", failures);
            Require(MissionDefinitions.SealReward == 1, "任务奖励为 1 墨印", failures);
            Require(SandboxConfig.MaxTrafficUnits <= 5, "AI 交通不超过 5", failures);
            Require(SandboxConfig.MaxConcurrentEvents <= 2, "并发事件不超过 2", failures);

            string[] shaders = { "InkRoads/InkLambert", "InkRoads/InkWashTerrain", "InkRoads/InkParticle" };
            for (int i = 0; i < shaders.Length; i++)
            {
                Shader shader = Shader.Find(shaders[i]);
                Require(shader != null, "Shader 可导入：" + shaders[i], failures);
                if (shader != null && !shader.isSupported)
                {
                    warnings.Add("当前编辑器平台不支持 Shader（需以 Android GLES3 构建为准）：" + shaders[i]);
                }
            }

            string scene = File.ReadAllText(EditorSceneFactory.MainScenePath);
            Require(scene.Contains("4f2c7cb6d4f24b9e9df8db4f61a1c001"), "场景 Bootstrap GUID", failures);

            report.AppendLine("世界坐标、任务参数、交通上限、场景引用与 Shader 导入检查完成。");
            for (int i = 0; i < warnings.Count; i++)
            {
                report.AppendLine("WARN " + warnings[i]);
            }
            for (int i = 0; i < failures.Count; i++)
            {
                report.AppendLine("FAIL " + failures[i]);
            }

            string result = failures.Count == 0 ? "PASS" : "FAIL";
            report.AppendLine("结果：" + result + "（本检查不替代 Play 模式、APK 构建和真机试玩）");
            Directory.CreateDirectory("Docs");
            File.WriteAllText("Docs/unity-validation.txt", report.ToString());

            if (failures.Count > 0)
            {
                throw new InvalidOperationException(report.ToString());
            }
            return report.ToString();
        }

        private static void ValidateWorld(List<string> failures)
        {
            WorldHeightField hf = new WorldHeightField();
            List<KeyValuePair<string, Vector3>> points = new List<KeyValuePair<string, Vector3>>
            {
                Point("PlayerSpawn", new Vector3(8f, 0f, 6f)),
                Point("VehicleSpawn", new Vector3(16f, 0f, 10f)),
                Point("CourierPickup", new Vector3(8f, 0f, 2f)),
                Point("CourierDrop", new Vector3(-278f, 0f, 40f)),
                Point("RecoveryPickup", new Vector3(215f, 0f, 85f)),
                Point("RecoveryDrop", new Vector3(-8f, 0f, 4f)),
                Point("RaceStart", new Vector3(0f, 0f, -172f)),
                Point("RaceFinish", new Vector3(10f, 0f, -4f)),
                Point("CheckpointNorth", new Vector3(0f, 0f, -140f)),
                Point("CheckpointEast", new Vector3(190f, 0f, 20f)),
                Point("CheckpointSouth", new Vector3(0f, 0f, 180f)),
                Point("CheckpointWest", new Vector3(-190f, 0f, 20f)),
                Point("DiscoveryVillage", Vector3.zero),
                Point("DiscoveryGate", new Vector3(0f, 0f, -172f)),
                Point("DiscoveryBamboo", new Vector3(225f, 0f, 90f)),
                Point("DiscoveryLakefront", new Vector3(0f, 0f, 200f)),
                Point("DiscoveryPavilion", new Vector3(-278f, 0f, 40f)),
                Point("DiscoveryPine", new Vector3(-250f, 0f, -170f)),
                Point("DiscoveryNorth", new Vector3(120f, 0f, -225f))
            };

            for (int i = 0; i < points.Count; i++)
            {
                Vector3 point = points[i].Value;
                Require(hf.IsSafe(point.x, point.z, WorldHeightField.SafeSlopeDeg), "安全坐标：" + points[i].Key
                    + " height=" + hf.SampleHeight(point.x, point.z).ToString("0.00")
                    + " slope=" + hf.SampleSlopeDeg(point.x, point.z).ToString("0.0"), failures);
            }

            WorldRoadBuilder roads = new WorldRoadBuilder();
            roads.ConfigureLoop();
            List<Vector3> loop = roads.SampleLoop(hf, 14);
            Require(loop.Count >= 8, "AI 闭环路点数量", failures);
            for (int i = 0; i < loop.Count; i++)
            {
                Require(hf.IsSafe(loop[i].x, loop[i].z, WorldHeightField.SafeSlopeDeg), "安全交通路点 " + i, failures);
                Vector3 delta = loop[i] - loop[(i + 1) % loop.Count];
                Require(delta.magnitude > 1f, "交通路点不重合 " + i, failures);
            }
        }

        private static KeyValuePair<string, Vector3> Point(string name, Vector3 point)
        {
            return new KeyValuePair<string, Vector3>(name, point);
        }

        private static void Require(bool condition, string label, List<string> failures)
        {
            if (!condition)
            {
                failures.Add(label);
            }
        }
    }
}
#endif
