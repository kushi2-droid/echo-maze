using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EchoMaze.Editor
{
    /// <summary>
    /// Builds Assets/EchoMaze/Scenes/Milestone3_Adaptive.unity by extending Milestone 2
    /// with AdaptiveConfig and AdaptiveBehaviourTracker wired to EntityAI.
    /// </summary>
    public static class EchoMazeMilestone3Builder
    {
        private const string Milestone2ScenePath = "Assets/EchoMaze/Scenes/Milestone2_EntityTest.unity";
        private const string TargetScenePath = "Assets/EchoMaze/Scenes/Milestone3_Adaptive.unity";
        private const string ConfigDir = "Assets/EchoMaze/Config";

        [MenuItem("Echo Maze/Build Milestone 3 Scene")]
        public static void BuildMenu()
        {
            Build();
        }

        public static void BuildBatch()
        {
            Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EchoMaze] Milestone 3 scene built successfully.");
            EditorApplication.Exit(0);
        }

        public static void Build()
        {
            EchoMazeMilestone2Builder.Build();

            AdaptiveConfig adaptiveConfig = CreateOrLoadAsset<AdaptiveConfig>(ConfigDir + "/AdaptiveConfig.asset");

            Scene scene = EditorSceneManager.OpenScene(Milestone2ScenePath, OpenSceneMode.Single);
            EntityAI entity = Object.FindFirstObjectByType<EntityAI>();
            if (entity == null)
            {
                Debug.LogError("[EchoMaze] EntityAI not found in Milestone2_EntityTest!");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            GameObject systems = GameObject.Find("Systems");
            if (systems == null)
            {
                systems = new GameObject("Systems");
            }

            AdaptiveBehaviourTracker tracker = systems.GetComponent<AdaptiveBehaviourTracker>();
            if (tracker == null)
            {
                tracker = systems.AddComponent<AdaptiveBehaviourTracker>();
            }
            tracker.Configure(adaptiveConfig, entity);

            EditorSceneManager.SaveScene(scene, TargetScenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TargetScenePath, true),
                new EditorBuildSettingsScene(Milestone2ScenePath, false)
            };

            AssetDatabase.SaveAssets();
        }

        private static T CreateOrLoadAsset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }
    }
}
