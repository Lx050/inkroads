#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InkRoads
{
    public static class EditorSceneFactory
    {
        public const string MainScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Ink Roads/Create Play Scene")]
        public static void CreatePlayScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject bootstrap = new GameObject("InkRoads_GameBootstrap");
            bootstrap.AddComponent<GameBootstrap>();
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, MainScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Ink Roads: playable scene created at " + MainScenePath + ". Press Play to generate the full slice.");
        }
    }
}
#endif
