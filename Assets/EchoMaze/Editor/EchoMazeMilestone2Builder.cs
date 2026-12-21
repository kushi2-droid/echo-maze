using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EchoMaze.Editor
{
    /// <summary>
    /// Builds Assets/EchoMaze/Scenes/Milestone2_EntityTest.unity from Milestone1_TestMaze.unity
    /// by adding: Player tag, baked NavMeshSurface (excluding Ceiling), tall Entity silhouette
    /// with EntityAI + 3D spatial procedural audio, patrol waypoints, ExitHumAudio, and CaughtBannerUI.
    /// </summary>
    public static class EchoMazeMilestone2Builder
    {
        private const string SourceScenePath = "Assets/EchoMaze/Scenes/Milestone1_TestMaze.unity";
        private const string TargetScenePath = "Assets/EchoMaze/Scenes/Milestone2_EntityTest.unity";
        private const string ConfigDir = "Assets/EchoMaze/Config";
        private const string MaterialsDir = "Assets/EchoMaze/Materials";

        [MenuItem("Echo Maze/Build Milestone 2 Scene")]
        public static void BuildMenu()
        {
            Build();
        }

        public static void BuildBatch()
        {
            Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EchoMaze] Milestone 2 scene built successfully.");
            EditorApplication.Exit(0);
        }

        public static void Build()
        {
            // Always refresh Milestone 1 base scene so visual/wall upgrades carry cleanly into Milestone 2
            EchoMazeMilestone1Builder.Build();

            EntityConfig entityConfig = CreateOrLoadAsset<EntityConfig>(ConfigDir + "/EntityConfig.asset");

            // Load Milestone 1 scene and save a copy for Milestone 2
            Scene scene = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Single);

            GameObject player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("[EchoMaze] Player GameObject not found in Milestone1_TestMaze!");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            player.tag = "Player";

            // Ensure EchoController wires correctly and Quit button stays hidden on WebGL
            GameObject mazeRoot = GameObject.Find("TestMaze");
            if (mazeRoot == null)
            {
                Debug.LogError("[EchoMaze] TestMaze GameObject not found!");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            // Exclude Ceiling from NavMesh bake so the entity cannot spawn or path on top of the roof
            Transform ceiling = mazeRoot.transform.Find("Ceiling");
            if (ceiling != null && ceiling.GetComponent<NavMeshModifier>() == null)
            {
                NavMeshModifier ceilingMod = ceiling.gameObject.AddComponent<NavMeshModifier>();
                ceilingMod.ignoreFromBuild = true;
            }

            // Remove old NavMeshSurface if rebuilding
            NavMeshSurface surface = mazeRoot.GetComponent<NavMeshSurface>();
            if (surface == null)
            {
                surface = mazeRoot.AddComponent<NavMeshSurface>();
            }
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            if (surface.navMeshData == null)
            {
                Debug.LogError("[EchoMaze] NavMeshSurface bake produced null navMeshData!");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            // Patrol waypoints kept behind the central occluder so the start room is safe for teaching
            GameObject wpRoot = new GameObject("EntityPatrolWaypoints");
            Transform[] waypoints =
            {
                CreateWaypoint("WP_MidBehindOccluder", wpRoot.transform, new Vector3(0f, 0f, 14f)),
                CreateWaypoint("WP_WestCorridor", wpRoot.transform, new Vector3(-7.5f, 0f, 20.5f)),
                CreateWaypoint("WP_ExitApproach", wpRoot.transform, new Vector3(0f, 0f, 20.5f)),
                CreateWaypoint("WP_EastCorridor", wpRoot.transform, new Vector3(7.5f, 0f, 20.5f))
            };

            // Entity material (uses EchoSurface so it stays invisible in pitch black & occluded behind walls)
            Shader echoShader = Shader.Find("EchoMaze/EchoSurface");
            Material entityMat = CreateOrUpdateEntityMaterial(MaterialsDir + "/EchoEntity.mat", echoShader);

            EntityAI entityAI = BuildEntity(entityConfig, waypoints, entityMat, new Vector3(0f, 0f, 20.5f));

            // Validate NavMesh path from entity spawn to player start room
            NavMeshPath path = new NavMeshPath();
            bool pathOk = NavMesh.CalculatePath(entityAI.transform.position, player.transform.position, NavMesh.AllAreas, path);
            Debug.Log($"[EchoMaze] NavMesh validation: data={(surface.navMeshData != null)}, pathOk={pathOk}, status={path.status}");

            // Quiet directional exit hum at the placeholder exit frame
            GameObject exitHumGo = new GameObject("ExitHum");
            exitHumGo.transform.position = new Vector3(0f, 1.5f, 23.2f);
            exitHumGo.AddComponent<AudioSource>();
            exitHumGo.AddComponent<ExitHumAudio>();

            // Minimal Milestone 2 caught notice banner
            AddCaughtBanner(entityAI, player.transform);

            EditorSceneManager.SaveScene(scene, TargetScenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(TargetScenePath, true),
                new EditorBuildSettingsScene(SourceScenePath, false)
            };

            AssetDatabase.SaveAssets();
        }

        private static EntityAI BuildEntity(EntityConfig config, Transform[] waypoints, Material mat, Vector3 spawnPos)
        {
            GameObject entity = new GameObject("Entity");
            entity.transform.position = spawnPos;

            NavMeshAgent agent = entity.AddComponent<NavMeshAgent>();
            agent.speed = config.patrolSpeed;
            agent.angularSpeed = 360f;
            agent.acceleration = 12f;
            agent.stoppingDistance = 0.5f;
            agent.radius = 0.42f;
            agent.height = 2.4f;
            agent.autoBraking = true;

            // Tall, gaunt silhouette built from primitive shapes (no colliders so NavMesh steering stays clean)
            GameObject visuals = new GameObject("Silhouette");
            visuals.transform.SetParent(entity.transform, false);

            CreatePart("Torso", visuals.transform, PrimitiveType.Capsule, new Vector3(0f, 1.38f, 0f), new Vector3(0.42f, 0.72f, 0.30f), mat);
            CreatePart("Head", visuals.transform, PrimitiveType.Sphere, new Vector3(0f, 2.28f, 0.04f), new Vector3(0.28f, 0.36f, 0.28f), mat);
            CreatePart("LeftArm", visuals.transform, PrimitiveType.Capsule, new Vector3(-0.30f, 1.15f, 0.03f), new Vector3(0.11f, 0.62f, 0.11f), mat);
            CreatePart("RightArm", visuals.transform, PrimitiveType.Capsule, new Vector3(0.30f, 1.15f, 0.03f), new Vector3(0.11f, 0.62f, 0.11f), mat);
            CreatePart("LeftLeg", visuals.transform, PrimitiveType.Capsule, new Vector3(-0.14f, 0.52f, 0f), new Vector3(0.14f, 0.55f, 0.14f), mat);
            CreatePart("RightLeg", visuals.transform, PrimitiveType.Capsule, new Vector3(0.14f, 0.52f, 0f), new Vector3(0.14f, 0.55f, 0.14f), mat);

            EntityProceduralAudio audioDriver = entity.AddComponent<EntityProceduralAudio>();
            EntityAI ai = entity.AddComponent<EntityAI>();
            ai.Configure(config, waypoints, agent, audioDriver, "Player");

            return ai;
        }

        private static void CreatePart(string name, Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;

            MeshRenderer mr = part.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        private static void AddCaughtBanner(EntityAI entity, Transform player)
        {
            GameObject canvasGo = GameObject.Find("HUDCanvas");
            if (canvasGo == null)
            {
                return;
            }

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject bannerGo = new GameObject("CaughtBanner");
            bannerGo.transform.SetParent(canvasGo.transform, false);
            Text txt = bannerGo.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = 36;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.95f, 0.32f, 0.28f, 0.95f);
            txt.text = "CAUGHT — RESETTING";
            txt.raycastTarget = false;
            RectTransform rt = txt.rectTransform;
            rt.anchoredPosition = new Vector2(0f, 120f);
            rt.sizeDelta = new Vector2(600f, 60f);

            CaughtBannerUI banner = canvasGo.AddComponent<CaughtBannerUI>();
            banner.Configure(entity, player, txt);
        }

        private static Transform CreateWaypoint(string name, Transform parent, Vector3 pos)
        {
            GameObject wp = new GameObject(name);
            wp.transform.SetParent(parent, false);
            wp.transform.position = pos;
            return wp.transform;
        }

        private static Material CreateOrUpdateEntityMaterial(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            // Very dark silhouette with subtle cold-crimson edge highlight when caught in an echo pulse
            mat.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.06f, 1f));
            mat.SetColor("_BandColor", new Color(0.02f, 0.02f, 0.03f, 1f));
            mat.SetColor("_EdgeColor", new Color(0.95f, 0.36f, 0.32f, 1f));
            mat.SetColor("_AmbientTint", new Color(0.02f, 0.02f, 0.02f, 1f));
            mat.SetColor("_TouchTint", new Color(0.24f, 0.14f, 0.14f, 1f));
            mat.SetFloat("_SurfaceGrain", 0.10f);
            mat.SetFloat("_PatternScale", 2.0f);
            mat.SetFloat("_Smoothness", 0.25f);
            mat.SetFloat("_SurfaceMode", 3f);
            EditorUtility.SetDirty(mat);
            return mat;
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
