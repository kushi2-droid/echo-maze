using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EchoMaze.Editor
{
    /// <summary>
    /// Builds the complete ECHO MAZE game scene (Assets/EchoMaze/Scenes/EchoMaze_Main.unity):
    ///   - Seeded hybrid procedural industrial maze + Start/Puzzle checkpoints + Exit Airlock
    ///   - Runtime NavMeshSurface
    ///   - Void-black gaunt humanoid creature + Corridor Watcher + Stalker + Delayed Echo Mimicry
    ///   - AdaptiveBehaviourTracker + GameSessionManager (3 lives, capture/respawn, victory/game over)
    ///   - Complete UI: Main Menu, HUD (echo ring, 3 lives pips, prompt, toast), Pause, Game Over, Victory
    /// </summary>
    public static class EchoMazeFinalBuilder
    {
        private const string RootDir = "Assets/EchoMaze";
        private const string ConfigDir = RootDir + "/Config";
        private const string MaterialsDir = RootDir + "/Materials";
        private const string ScenesDir = RootDir + "/Scenes";
        private const string UIDir = RootDir + "/UI";
        private const string ScenePath = ScenesDir + "/EchoMaze_Main.unity";
        private const string RingSpritePath = UIDir + "/EchoRing.png";

        [MenuItem("Echo Maze/Build Final Game Scene")]
        public static void BuildMenu()
        {
            Build();
        }

        public static void BuildBatch()
        {
            Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EchoMaze] Final game scene (EchoMaze_Main.unity) built successfully.");
            EditorApplication.Exit(0);
        }

        public static void Build()
        {
            EnsureFolder(ConfigDir);
            EnsureFolder(MaterialsDir);
            EnsureFolder(ScenesDir);
            EnsureFolder(UIDir);

            PlayerConfig playerConfig = CreateOrLoadAsset<PlayerConfig>(ConfigDir + "/PlayerConfig.asset");
            EchoConfig echoConfig = CreateOrLoadAsset<EchoConfig>(ConfigDir + "/EchoConfig.asset");
            NoiseConfig noiseConfig = CreateOrLoadAsset<NoiseConfig>(ConfigDir + "/NoiseConfig.asset");
            EntityConfig entityConfig = CreateOrLoadAsset<EntityConfig>(ConfigDir + "/EntityConfig.asset");
            AdaptiveConfig adaptiveConfig = CreateOrLoadAsset<AdaptiveConfig>(ConfigDir + "/AdaptiveConfig.asset");
            GameSessionConfig sessionConfig = CreateOrLoadAsset<GameSessionConfig>(ConfigDir + "/GameSessionConfig.asset");

            // Enforce spec fixed values + slightly improved 1.5 m touch glow
            echoConfig.visibleDuration = 10f;
            echoConfig.cooldownDuration = 40f;
            echoConfig.maxRange = 15f;
            echoConfig.touchGlowRange = 1.5f;
            echoConfig.touchGlowIntensity = 1.15f;
            echoConfig.ringWidth = 0.85f;
            echoConfig.ringIntensity = 1.85f;
            echoConfig.trailIntensity = 1.45f;
            echoConfig.echoColor = new Color(0.44f, 0.68f, 0.71f, 1f);
            echoConfig.touchGlowColor = new Color(0.40f, 0.56f, 0.60f, 1f);
            EditorUtility.SetDirty(echoConfig);

            Shader echoShader = Shader.Find("EchoMaze/EchoSurface");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");

            Material wallMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoWall.mat", echoShader,
                new Color(0.30f, 0.39f, 0.41f, 1f),
                new Color(0.08f, 0.12f, 0.13f, 1f),
                new Color(0.66f, 0.85f, 0.87f, 1f),
                new Color(0.05f, 0.09f, 0.10f, 1f),
                new Color(0.42f, 0.56f, 0.60f, 1f),
                0.48f, 1.0f, 0.34f, 0f);

            Material floorMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoFloor.mat", echoShader,
                new Color(0.28f, 0.36f, 0.38f, 1f),
                new Color(0.06f, 0.09f, 0.10f, 1f),
                new Color(0.60f, 0.78f, 0.80f, 1f),
                new Color(0.04f, 0.07f, 0.08f, 1f),
                new Color(0.38f, 0.52f, 0.56f, 1f),
                0.52f, 1.0f, 0.42f, 1f);

            Material ceilingMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoCeiling.mat", echoShader,
                new Color(0.11f, 0.15f, 0.16f, 1f),
                new Color(0.03f, 0.05f, 0.06f, 1f),
                new Color(0.45f, 0.62f, 0.65f, 1f),
                new Color(0.02f, 0.04f, 0.05f, 1f),
                new Color(0.28f, 0.38f, 0.42f, 1f),
                0.35f, 1.0f, 0.22f, 2f);

            Material trimMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoTrim.mat", echoShader,
                new Color(0.14f, 0.19f, 0.20f, 1f),
                new Color(0.06f, 0.09f, 0.10f, 1f),
                new Color(0.58f, 0.76f, 0.78f, 1f),
                new Color(0.04f, 0.07f, 0.08f, 1f),
                new Color(0.34f, 0.46f, 0.50f, 1f),
                0.36f, 1.0f, 0.40f, 3f);

            // Pure void-black silhouette material for the final gaunt humanoid creature
            Material entityMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoEntity.mat", echoShader,
                new Color(0.008f, 0.008f, 0.010f, 1f),
                new Color(0.003f, 0.003f, 0.004f, 1f),
                new Color(0.22f, 0.30f, 0.32f, 1f),
                Color.black,
                new Color(0.06f, 0.08f, 0.09f, 1f),
                0.08f, 2.0f, 0.12f, 3f);

            // Pale cold-white unlit glow visible behind the heavy airlock once opened
            Material airlockGlowMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/AirlockEscapeGlow.mat");
            if (airlockGlowMat == null)
            {
                airlockGlowMat = new Material(unlitShader);
                AssetDatabase.CreateAsset(airlockGlowMat, MaterialsDir + "/AirlockEscapeGlow.mat");
            }
            else
            {
                airlockGlowMat.shader = unlitShader;
            }
            airlockGlowMat.SetColor("_BaseColor", new Color(0.82f, 0.93f, 0.96f, 1f));
            EditorUtility.SetDirty(airlockGlowMat);

            Sprite ringSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RingSpritePath);
            if (ringSprite == null)
            {
                EchoMazeMilestone1Builder.Build();
                ringSprite = AssetDatabase.LoadAssetAtPath<Sprite>(RingSpritePath);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Abyssal teal-black darkness
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.008f, 0.020f, 0.024f, 1f);
            RenderSettings.fogDensity = 0.062f;

            // EventSystem
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // Systems root
            GameObject systemsGo = new GameObject("Systems");
            GamePauseController pauseController = systemsGo.AddComponent<GamePauseController>();
            AdaptiveBehaviourTracker adaptiveTracker = systemsGo.AddComponent<AdaptiveBehaviourTracker>();
            GameSessionManager sessionManager = systemsGo.AddComponent<GameSessionManager>();

            // Player rig
            var (playerCtrl, echoCtrl) = BuildPlayerRig(playerConfig, echoConfig, noiseConfig);

            // Final Entity (Blender EchoCreature.fbx gaunt void-black humanoid + Watcher + Stalker + Mimicry)
            GameObject creatureFbx = ConfigureAndLoadCreatureFbx("Assets/EchoMaze/Models/EchoCreature.fbx");
            var (entityAI, watcherCtrl, mimicSys) = BuildEntity(entityConfig, entityMat, echoCtrl, creatureFbx);

            // Hybrid Procedural Maze + Runtime NavMeshSurface
            GameObject mazeGo = new GameObject("MazeSystem");
            NavMeshSurface navSurface = mazeGo.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Children;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            MazeGeneratorRuntime mazeGen = mazeGo.AddComponent<MazeGeneratorRuntime>();
            mazeGen.Configure(
                wallMat, floorMat, ceilingMat, trimMat, airlockGlowMat,
                navSurface, sessionConfig, sessionManager,
                playerCtrl.transform, entityAI, watcherCtrl);

            // Wire adaptive tracker & session manager
            entityAI.BindEchoEvents(echoCtrl);
            adaptiveTracker.Configure(adaptiveConfig, entityAI, mimicSys);
            sessionManager.Configure(
                sessionConfig, pauseController, playerCtrl, echoCtrl,
                entityAI, watcherCtrl, mimicSys, adaptiveTracker, mazeGen);

            // Complete UI (Main Menu, HUD + Mobile D-Pad/Flash, Pause, Game Over, Victory, Fade Veil)
            BuildUI(sessionManager, pauseController, playerCtrl, echoCtrl, mazeGen, ringSprite);

            EditorSceneManager.SaveScene(scene, ScenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
        }

        private static (PlayerController, EchoController) BuildPlayerRig(
            PlayerConfig playerConfig,
            EchoConfig echoConfig,
            NoiseConfig noiseConfig)
        {
            GameObject player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 0.05f, 0f);

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.radius = playerConfig.capsuleRadius;
            cc.height = playerConfig.standingHeight;
            cc.center = new Vector3(0f, playerConfig.standingHeight * 0.5f, 0f);
            cc.skinWidth = 0.04f;
            cc.stepOffset = 0.3f;

            GameObject camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, playerConfig.standingHeight * playerConfig.eyeHeightRatio, 0f);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 45f;
            cam.fieldOfView = 72f;
            camGo.AddComponent<AudioListener>();

            // Slightly brighter 1.5 m touch glow (still strictly confined to immediate vicinity)
            GameObject touchLightGo = new GameObject("TouchGlowLight");
            touchLightGo.transform.SetParent(camGo.transform, false);
            touchLightGo.transform.localPosition = Vector3.zero;
            Light touchLight = touchLightGo.AddComponent<Light>();
            touchLight.type = LightType.Point;
            touchLight.range = echoConfig.touchGlowRange;
            touchLight.color = echoConfig.touchGlowColor;
            touchLight.intensity = echoConfig.touchGlowIntensity;
            touchLight.shadows = LightShadows.Hard;
            touchLight.shadowBias = 0.02f;
            touchLight.shadowNormalBias = 0.08f;
            touchLight.shadowNearPlane = 0.1f;

            GameObject echoLightGo = new GameObject("EchoLight");
            echoLightGo.transform.position = player.transform.position + Vector3.up * 1.4f;
            Light echoLight = echoLightGo.AddComponent<Light>();
            echoLight.type = LightType.Point;
            echoLight.range = echoConfig.maxRange + 1f;
            echoLight.color = echoConfig.echoColor;
            echoLight.intensity = 1f;
            echoLight.shadows = LightShadows.Hard;
            echoLight.shadowBias = 0.02f;
            echoLight.shadowNormalBias = 0.08f;
            echoLight.shadowNearPlane = 0.1f;
            echoLight.enabled = false;

            AudioSource audioSource = player.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.volume = 0.7f;

            PlayerController pCtrl = player.AddComponent<PlayerController>();
            pCtrl.Configure(playerConfig, noiseConfig, camGo.transform);

            EchoController eCtrl = player.AddComponent<EchoController>();
            eCtrl.Configure(echoConfig, noiseConfig, camGo.transform, echoLight, touchLight, audioSource);

            return (pCtrl, eCtrl);
        }

        private static GameObject ConfigureAndLoadCreatureFbx(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[EchoMaze] Blender creature FBX not found at {assetPath}; using procedural fallback.");
                return null;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer != null)
            {
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.optimizeGameObjects = false;
                importer.importAnimation = true;
                importer.SaveAndReimport();
            }

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Debug.Log($"[EchoMaze] Loaded Blender creature FBX: {(fbx != null ? fbx.name : "NULL")}");
            return fbx;
        }

        private static (EntityAI, CorridorWatcherController, EchoMimicSystem) BuildEntity(
            EntityConfig config,
            Material voidMat,
            EchoController echoCtrl,
            GameObject creatureFbx)
        {
            GameObject entity = new GameObject("Entity");
            entity.transform.position = new Vector3(24f, 0f, 24f);

            NavMeshAgent agent = entity.AddComponent<NavMeshAgent>();
            agent.speed = config.patrolSpeed;
            agent.angularSpeed = 360f;
            agent.acceleration = 12f;
            agent.stoppingDistance = 0.5f;
            agent.radius = 0.42f;
            agent.height = 2.4f;
            agent.autoBraking = true;

            CreatureAnimator animator = entity.AddComponent<CreatureAnimator>();
            animator.Initialize(voidMat, creatureFbx);

            EntityProceduralAudio audioDriver = entity.AddComponent<EntityProceduralAudio>();
            EchoMimicSystem mimic = entity.AddComponent<EchoMimicSystem>();
            EntityAI ai = entity.AddComponent<EntityAI>();
            ai.Configure(config, new Transform[0], agent, audioDriver, "Player");

            CorridorWatcherController watcher = entity.AddComponent<CorridorWatcherController>();
            watcher.Configure(echoCtrl, ai, animator, null);

            return (ai, watcher, mimic);
        }

        private static void BuildUI(
            GameSessionManager session,
            GamePauseController pauseController,
            PlayerController playerCtrl,
            EchoController echoCtrl,
            MazeGeneratorRuntime mazeGen,
            Sprite ringSprite)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasGo = new GameObject("HUDCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.65f;
            canvasGo.AddComponent<GraphicRaycaster>();

            EchoMazeUIController ui = canvasGo.AddComponent<EchoMazeUIController>();

            // 1. Gameplay HUD Root
            GameObject hudRoot = new GameObject("HUDRoot");
            hudRoot.transform.SetParent(canvasGo.transform, false);
            StretchFull(hudRoot.AddComponent<RectTransform>());

            // Subtle center dot
            Image dotImg = CreatePanel("CenterDot", hudRoot.transform, new Color(0.8f, 0.9f, 1f, 0.28f));
            dotImg.raycastTarget = false;
            dotImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            dotImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            dotImg.rectTransform.sizeDelta = new Vector2(5f, 5f);

            // Top-left 3 Lives pips
            GameObject livesRoot = new GameObject("LivesContainer");
            livesRoot.transform.SetParent(hudRoot.transform, false);
            RectTransform livesRt = livesRoot.AddComponent<RectTransform>();
            livesRt.anchorMin = new Vector2(0f, 1f);
            livesRt.anchorMax = new Vector2(0f, 1f);
            livesRt.pivot = new Vector2(0f, 1f);
            livesRt.anchoredPosition = new Vector2(40f, -36f);
            livesRt.sizeDelta = new Vector2(220f, 36f);

            CreateAnchoredText("LivesLabel", livesRoot.transform, font, 16, new Vector2(0f, 0f), new Vector2(72f, 30f), "LIVES", TextAnchor.MiddleLeft, new Color(0.68f, 0.80f, 0.82f, 0.72f));
            Image[] pips = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                Image pip = CreatePanel($"LifePip_{i}", livesRoot.transform, new Color(0.55f, 0.80f, 0.84f, 0.95f));
                pip.raycastTarget = false;
                RectTransform prt = pip.rectTransform;
                prt.anchorMin = new Vector2(0f, 0.5f);
                prt.anchorMax = new Vector2(0f, 0.5f);
                prt.pivot = new Vector2(0f, 0.5f);
                prt.anchoredPosition = new Vector2(76f + i * 30f, 0f);
                prt.sizeDelta = new Vector2(18f, 18f);
                pips[i] = pip;
            }

            // Bottom-right tappable Flash / Echo Time Countdown Ring button
            GameObject ringRoot = new GameObject("EchoRingContainer");
            ringRoot.transform.SetParent(hudRoot.transform, false);
            RectTransform ringRt = ringRoot.AddComponent<RectTransform>();
            ringRt.anchorMin = new Vector2(1f, 0f);
            ringRt.anchorMax = new Vector2(1f, 0f);
            ringRt.pivot = new Vector2(1f, 0f);
            ringRt.anchoredPosition = new Vector2(-38f, 38f);
            ringRt.sizeDelta = new Vector2(156f, 156f);

            // Invisible hit-target so tapping anywhere on the ring fires the Flash/Echo
            Image ringHit = ringRoot.AddComponent<Image>();
            ringHit.color = new Color(0.05f, 0.10f, 0.12f, 0.35f);
            ringHit.sprite = ringSprite;
            Button flashBtn = ringRoot.AddComponent<Button>();
            ColorBlock flashColors = flashBtn.colors;
            flashColors.highlightedColor = new Color(1f, 1f, 1f, 0.9f);
            flashColors.pressedColor = new Color(0.65f, 0.92f, 0.96f, 1f);
            flashBtn.colors = flashColors;

            Image bgImg = CreatePanel("RingBackground", ringRoot.transform, new Color(0.14f, 0.20f, 0.22f, 0.60f));
            bgImg.sprite = ringSprite;
            bgImg.raycastTarget = false;
            StretchFull(bgImg.rectTransform);

            Image fillImg = CreatePanel("RingFill", ringRoot.transform, new Color(0.58f, 0.82f, 0.86f, 0.95f));
            fillImg.sprite = ringSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Radial360;
            fillImg.fillOrigin = (int)Image.Origin360.Top;
            fillImg.fillClockwise = true;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;
            StretchFull(fillImg.rectTransform);

            Text stateLabel = CreateText("StateLabel", ringRoot.transform, font, 17, new Vector2(0f, 14f), new Vector2(118f, 26f), "FLASH");
            Text timerLabel = CreateText("TimerLabel", ringRoot.transform, font, 22, new Vector2(0f, -14f), new Vector2(118f, 30f), "SPACE");

            EchoCooldownHUD cooldownHud = hudRoot.AddComponent<EchoCooldownHUD>();
            cooldownHud.Configure(echoCtrl, fillImg, stateLabel, timerLabel);

            // Mobile Controls UI (auto-shows on touch/mobile/narrow viewports; toggleable in Pause)
            MobileControlsUI mobileUI = hudRoot.AddComponent<MobileControlsUI>();
            UnityEventTools.AddPersistentListener(flashBtn.onClick, mobileUI.OnFlashClicked);

            // Mobile D-Pad (bottom-left)
            GameObject dpadRoot = new GameObject("MobileDPad");
            dpadRoot.transform.SetParent(hudRoot.transform, false);
            RectTransform dpadRt = dpadRoot.AddComponent<RectTransform>();
            dpadRt.anchorMin = new Vector2(0f, 0f);
            dpadRt.anchorMax = new Vector2(0f, 0f);
            dpadRt.pivot = new Vector2(0f, 0f);
            dpadRt.anchoredPosition = new Vector2(36f, 36f);
            dpadRt.sizeDelta = new Vector2(264f, 264f);

            Sprite arrowSprite = CreateOrLoadArrowSprite();

            TouchHoldButton upBtn = CreateDPadButton("DPad_Up", dpadRoot.transform, arrowSprite, new Vector2(0f, 88f), 0f);
            TouchHoldButton downBtn = CreateDPadButton("DPad_Down", dpadRoot.transform, arrowSprite, new Vector2(0f, -88f), 180f);
            TouchHoldButton leftBtn = CreateDPadButton("DPad_Left", dpadRoot.transform, arrowSprite, new Vector2(-88f, 0f), 90f);
            TouchHoldButton rightBtn = CreateDPadButton("DPad_Right", dpadRoot.transform, arrowSprite, new Vector2(88f, 0f), -90f);

            // Mobile Action Thumb Cluster (Run, Crouch, contextual Airlock Open) above Flash ring
            GameObject actionRoot = new GameObject("MobileActions");
            actionRoot.transform.SetParent(hudRoot.transform, false);
            RectTransform actRt = actionRoot.AddComponent<RectTransform>();
            actRt.anchorMin = new Vector2(1f, 0f);
            actRt.anchorMax = new Vector2(1f, 0f);
            actRt.pivot = new Vector2(1f, 0f);
            actRt.anchoredPosition = new Vector2(-38f, 212f);
            actRt.sizeDelta = new Vector2(220f, 150f);

            Button runBtn = CreateTouchActionButton("RunButton", actionRoot.transform, font, new Vector2(-56f, -44f), new Vector2(96f, 52f), "RUN");
            UnityEventTools.AddPersistentListener(runBtn.onClick, mobileUI.OnToggleSprint);

            Button crouchBtn = CreateTouchActionButton("CrouchButton", actionRoot.transform, font, new Vector2(54f, -44f), new Vector2(106f, 52f), "CROUCH");
            UnityEventTools.AddPersistentListener(crouchBtn.onClick, mobileUI.OnToggleCrouch);

            Button openBtn = CreateTouchActionButton("OpenAirlockButton", actionRoot.transform, font, new Vector2(0f, 24f), new Vector2(210f, 58f), "OPEN AIRLOCK");
            openBtn.GetComponent<Image>().color = new Color(0.24f, 0.50f, 0.54f, 0.88f);
            UnityEventTools.AddPersistentListener(openBtn.onClick, mobileUI.OnOpenAirlockClicked);
            openBtn.gameObject.SetActive(false);

            // Top-right mobile Pause button (II)
            GameObject pauseCornerGo = new GameObject("MobilePauseButton");
            pauseCornerGo.transform.SetParent(hudRoot.transform, false);
            Image pcImg = pauseCornerGo.AddComponent<Image>();
            pcImg.color = new Color(0.10f, 0.16f, 0.18f, 0.65f);
            RectTransform pcRt = pcImg.rectTransform;
            pcRt.anchorMin = new Vector2(1f, 1f);
            pcRt.anchorMax = new Vector2(1f, 1f);
            pcRt.pivot = new Vector2(1f, 1f);
            pcRt.anchoredPosition = new Vector2(-32f, -32f);
            pcRt.sizeDelta = new Vector2(64f, 64f);
            Button pauseCornerBtn = pauseCornerGo.AddComponent<Button>();
            CreateText("Label", pauseCornerGo.transform, font, 24, Vector2.zero, new Vector2(64f, 64f), "II");
            UnityEventTools.AddPersistentListener(pauseCornerBtn.onClick, mobileUI.OnPauseClicked);

            // Center prompt & toast
            Text promptText = CreateText("InteractPrompt", hudRoot.transform, font, 24, new Vector2(0f, -90f), new Vector2(460f, 40f), "[E] OPEN AIRLOCK");
            promptText.color = new Color(0.82f, 0.95f, 0.97f, 0.95f);
            promptText.gameObject.SetActive(false);

            Text toastText = CreateText("ToastLabel", hudRoot.transform, font, 19, new Vector2(0f, 160f), new Vector2(640f, 54f), "");
            toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            toastText.color = new Color(0.70f, 0.88f, 0.90f, 0.90f);
            toastText.gameObject.SetActive(false);

            // Bottom-left compact controls hint
            GameObject hintGo = new GameObject("ControlsHint");
            hintGo.transform.SetParent(hudRoot.transform, false);
            Text hintText = hintGo.AddComponent<Text>();
            hintText.font = font;
            hintText.fontSize = 15;
            hintText.horizontalOverflow = HorizontalWrapMode.Wrap;
            hintText.color = new Color(0.68f, 0.78f, 0.80f, 0.55f);
            hintText.text = "WASD Move  |  Shift Sprint  |  Ctrl Crouch  |  Space Clap  |  E Airlock  |  Esc Pause";
            hintText.raycastTarget = false;
            RectTransform hintRt = hintText.rectTransform;
            hintRt.anchorMin = new Vector2(0f, 0f);
            hintRt.anchorMax = new Vector2(0f, 0f);
            hintRt.pivot = new Vector2(0f, 0f);
            hintRt.anchoredPosition = new Vector2(36f, 34f);
            hintRt.sizeDelta = new Vector2(640f, 40f);

            // 2. Main Menu Panel
            GameObject menuPanel = CreateFullOverlay("MainMenuPanel", canvasGo.transform, new Color(0.01f, 0.025f, 0.03f, 0.84f));
            CreateText("Title", menuPanel.transform, font, 62, new Vector2(0f, 224f), new Vector2(640f, 82f), "ECHO MAZE", new Color(0.82f, 0.93f, 0.95f, 1f));
            Text taglineText = CreateText("Tagline", menuPanel.transform, font, 20, new Vector2(0f, 162f), new Vector2(640f, 48f), "You need sound to see.  It needs sound to find you.", new Color(0.50f, 0.68f, 0.72f, 0.92f));
            taglineText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Text menuSeedText = CreateText("SeedLabel", menuPanel.transform, font, 17, new Vector2(0f, 114f), new Vector2(400f, 28f), "SEED  4242", new Color(0.45f, 0.60f, 0.63f, 0.85f));

            // Difficulty Mode Selector (Easy 10s / Medium 30s / Hard 40s echo cooldown)
            CreateText("DiffHeader", menuPanel.transform, font, 14, new Vector2(0f, 74f), new Vector2(480f, 22f), "ECHO COOLDOWN DIFFICULTY", new Color(0.56f, 0.72f, 0.75f, 0.82f));
            Button easyBtn = CreateSmallButton("DiffEasyButton", menuPanel.transform, font, new Vector2(-168f, 34f), new Vector2(156f, 46f), "EASY  10s");
            Button medBtn = CreateSmallButton("DiffMediumButton", menuPanel.transform, font, new Vector2(0f, 34f), new Vector2(156f, 46f), "MEDIUM  30s");
            Button hardBtn = CreateSmallButton("DiffHardButton", menuPanel.transform, font, new Vector2(168f, 34f), new Vector2(156f, 46f), "HARD  40s");
            UnityEventTools.AddPersistentListener(easyBtn.onClick, ui.OnEasyDifficultyClicked);
            UnityEventTools.AddPersistentListener(medBtn.onClick, ui.OnMediumDifficultyClicked);
            UnityEventTools.AddPersistentListener(hardBtn.onClick, ui.OnHardDifficultyClicked);

            // Screen Light adjustment row (keeps horror intact while lifting crushed phone blacks)
            Text menuLightText = CreateScreenLightRow("Menu", menuPanel.transform, font, -30f, ui);

            Button playBtn = CreateButton("PlayButton", menuPanel.transform, font, new Vector2(0f, -98f), "PLAY");
            UnityEventTools.AddPersistentListener(playBtn.onClick, ui.OnPlayClicked);

            Button menuNewSeedBtn = CreateButton("MenuNewSeedButton", menuPanel.transform, font, new Vector2(0f, -162f), "NEW SEED");
            UnityEventTools.AddPersistentListener(menuNewSeedBtn.onClick, ui.OnNewSeedClicked);

            Text menuHintText = CreateText("MenuHint", menuPanel.transform, font, 14, new Vector2(0f, -222f), new Vector2(640f, 42f), "WASD / D-Pad Move  |  Drag Look  |  Space / Flash  |  E Airlock", new Color(0.48f, 0.60f, 0.62f, 0.68f));
            menuHintText.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 3. Pause Panel (lower alpha so adjusting Screen Light visibly previews the corridor behind)
            GameObject pausePanel = CreateFullOverlay("PausePanel", canvasGo.transform, new Color(0f, 0f, 0f, 0.60f));
            CreateText("PauseTitle", pausePanel.transform, font, 44, new Vector2(0f, 192f), new Vector2(400f, 58f), "PAUSED");

            Text pauseLightText = CreateScreenLightRow("Pause", pausePanel.transform, font, 118f, ui);

            Button resumeBtn = CreateButton("ResumeButton", pausePanel.transform, font, new Vector2(0f, 48f), "RESUME");
            UnityEventTools.AddPersistentListener(resumeBtn.onClick, ui.OnResumeClicked);

            Button touchToggleBtn = CreateButton("TouchUIToggleButton", pausePanel.transform, font, new Vector2(0f, -18f), "TOUCH UI: AUTO");
            Text touchToggleLabel = touchToggleBtn.GetComponentInChildren<Text>();
            UnityEventTools.AddPersistentListener(touchToggleBtn.onClick, mobileUI.ToggleControlsEnabled);

            Button pauseMenuBtn = CreateButton("PauseMainMenuButton", pausePanel.transform, font, new Vector2(0f, -84f), "MAIN MENU");
            UnityEventTools.AddPersistentListener(pauseMenuBtn.onClick, ui.OnMainMenuClicked);

            Button quitBtn = CreateButton("QuitButton", pausePanel.transform, font, new Vector2(0f, -150f), "QUIT");
            UnityEventTools.AddPersistentListener(quitBtn.onClick, ui.OnQuitClicked);
            pausePanel.SetActive(false);

            mobileUI.Configure(
                playerCtrl, echoCtrl, pauseController, mazeGen, session,
                dpadRoot, actionRoot, ringRt, livesRt, pauseCornerGo, hintGo, touchToggleLabel, scaler,
                upBtn, downBtn, leftBtn, rightBtn,
                runBtn.GetComponent<Image>(), crouchBtn.GetComponent<Image>(), openBtn.gameObject);

            // 4. Game Over Panel
            GameObject goPanel = CreateFullOverlay("GameOverPanel", canvasGo.transform, new Color(0.01f, 0.01f, 0.015f, 0.94f));
            CreateText("GameOverTitle", goPanel.transform, font, 54, new Vector2(0f, 150f), new Vector2(600f, 70f), "LOST IN THE DARK", new Color(0.86f, 0.34f, 0.30f, 1f));
            Text goStats = CreateText("GameOverStats", goPanel.transform, font, 22, new Vector2(0f, 45f), new Vector2(560f, 110f), "", new Color(0.76f, 0.84f, 0.86f, 0.92f));

            Button retryBtn = CreateButton("RetryButton", goPanel.transform, font, new Vector2(0f, -68f), "RETRY");
            UnityEventTools.AddPersistentListener(retryBtn.onClick, ui.OnRetryClicked);

            Button goMenuBtn = CreateButton("GameOverMenuButton", goPanel.transform, font, new Vector2(0f, -138f), "MAIN MENU");
            UnityEventTools.AddPersistentListener(goMenuBtn.onClick, ui.OnMainMenuClicked);
            goPanel.SetActive(false);

            // 5. Victory Panel
            GameObject vicPanel = CreateFullOverlay("VictoryPanel", canvasGo.transform, new Color(0.88f, 0.95f, 0.97f, 0.92f));
            CreateText("VictoryTitle", vicPanel.transform, font, 58, new Vector2(0f, 165f), new Vector2(600f, 74f), "ESCAPED", new Color(0.06f, 0.14f, 0.16f, 1f));
            Text vicStats = CreateText("VictoryStats", vicPanel.transform, font, 22, new Vector2(0f, 55f), new Vector2(560f, 130f), "", new Color(0.10f, 0.22f, 0.24f, 0.92f));

            Button playAgainBtn = CreateButton("PlayAgainButton", vicPanel.transform, font, new Vector2(0f, -58f), "PLAY AGAIN", new Color(0.08f, 0.16f, 0.18f, 0.95f), new Color(0.88f, 0.95f, 0.97f, 1f));
            UnityEventTools.AddPersistentListener(playAgainBtn.onClick, ui.OnRetryClicked);

            Button vicNewSeedBtn = CreateButton("VictoryNewSeedButton", vicPanel.transform, font, new Vector2(0f, -128f), "NEW SEED", new Color(0.08f, 0.16f, 0.18f, 0.95f), new Color(0.88f, 0.95f, 0.97f, 1f));
            UnityEventTools.AddPersistentListener(vicNewSeedBtn.onClick, ui.OnNewSeedClicked);

            Button vicMenuBtn = CreateButton("VictoryMenuButton", vicPanel.transform, font, new Vector2(0f, -198f), "MAIN MENU", new Color(0.08f, 0.16f, 0.18f, 0.95f), new Color(0.88f, 0.95f, 0.97f, 1f));
            UnityEventTools.AddPersistentListener(vicMenuBtn.onClick, ui.OnMainMenuClicked);
            vicPanel.SetActive(false);

            // 6. Full-screen Fade Veil (renders behind GameOver/Victory panels so text stays crisp)
            Image fadeVeil = CreatePanel("FadeVeil", canvasGo.transform, new Color(0f, 0f, 0f, 0f));
            fadeVeil.raycastTarget = false;
            StretchFull(fadeVeil.rectTransform);
            fadeVeil.transform.SetSiblingIndex(hudRoot.transform.GetSiblingIndex() + 1);
            fadeVeil.gameObject.SetActive(false);

            ui.Configure(
                session, pauseController, mazeGen,
                menuPanel, hudRoot, pausePanel, quitBtn.gameObject, goPanel, vicPanel,
                fadeVeil, pips, promptText, toastText, menuSeedText,
                menuLightText, pauseLightText,
                easyBtn.GetComponent<Image>(), medBtn.GetComponent<Image>(), hardBtn.GetComponent<Image>(),
                goStats, vicStats);
        }

        private static Text CreateScreenLightRow(string prefix, Transform parent, Font font, float y, EchoMazeUIController ui)
        {
            Image bg = CreatePanel($"{prefix}LightBar", parent, new Color(0.06f, 0.11f, 0.13f, 0.85f));
            bg.rectTransform.anchoredPosition = new Vector2(0f, y);
            bg.rectTransform.sizeDelta = new Vector2(328f, 46f);
            bg.raycastTarget = false;

            Button downBtn = CreateSmallButton($"{prefix}LightDownButton", parent, font, new Vector2(-132f, y), new Vector2(60f, 46f), "-");
            Button upBtn = CreateSmallButton($"{prefix}LightUpButton", parent, font, new Vector2(132f, y), new Vector2(60f, 46f), "+");
            downBtn.GetComponentInChildren<Text>().fontSize = 24;
            upBtn.GetComponentInChildren<Text>().fontSize = 24;
            UnityEventTools.AddPersistentListener(downBtn.onClick, ui.OnLightDownClicked);
            UnityEventTools.AddPersistentListener(upBtn.onClick, ui.OnLightUpClicked);

            return CreateText($"{prefix}LightLabel", parent, font, 17, new Vector2(0f, y), new Vector2(196f, 42f), "LIGHT  45%", new Color(0.76f, 0.90f, 0.92f, 0.95f));
        }

        private static GameObject CreateFullOverlay(string name, Transform parent, Color bg)
        {
            Image img = CreatePanel(name, parent, bg);
            StretchFull(img.rectTransform);
            return img.gameObject;
        }

        private static Image CreatePanel(string name, Transform parent, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = col;
            return img;
        }

        private static Text CreateText(string name, Transform parent, Font font, int size, Vector2 pos, Vector2 dims, string initialText, Color? color = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color ?? new Color(0.86f, 0.93f, 0.95f, 0.95f);
            txt.text = initialText;
            txt.raycastTarget = false;
            RectTransform rt = txt.rectTransform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            return txt;
        }

        private static Text CreateAnchoredText(string name, Transform parent, Font font, int size, Vector2 pos, Vector2 dims, string text, TextAnchor align, Color color)
        {
            Text txt = CreateText(name, parent, font, size, pos, dims, text, color);
            txt.alignment = align;
            txt.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            txt.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            txt.rectTransform.pivot = new Vector2(0f, 0.5f);
            txt.rectTransform.anchoredPosition = pos;
            return txt;
        }

        private static TouchHoldButton CreateDPadButton(string name, Transform parent, Sprite arrowSprite, Vector2 pos, float zRotation)
        {
            Image img = CreatePanel(name, parent, new Color(0.12f, 0.20f, 0.23f, 0.78f));
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(82f, 82f);

            GameObject arrowGo = new GameObject("Arrow");
            arrowGo.transform.SetParent(img.transform, false);
            Image arrowImg = arrowGo.AddComponent<Image>();
            arrowImg.sprite = arrowSprite;
            arrowImg.color = new Color(0.82f, 0.94f, 0.96f, 0.95f);
            arrowImg.raycastTarget = false;
            arrowImg.rectTransform.sizeDelta = new Vector2(36f, 36f);
            arrowImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, zRotation);

            return img.gameObject.AddComponent<TouchHoldButton>();
        }

        private static Sprite CreateOrLoadArrowSprite()
        {
            const string assetPath = UIDir + "/DPadArrow.png";
            string diskPath = Path.Combine(Application.dataPath, "EchoMaze/UI/DPadArrow.png");
            if (!File.Exists(diskPath))
            {
                const int size = 128;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    float ny = y / (float)(size - 1); // 0 bottom -> 1 top
                    for (int x = 0; x < size; x++)
                    {
                        float nx = Mathf.Abs((x / (float)(size - 1)) - 0.5f) * 2f; // 0 center -> 1 edge
                        // Crisp upward pointing triangle
                        bool inBottom = ny >= 0.16f && ny <= 0.84f;
                        float maxHalfWidth = (0.84f - ny) / (0.84f - 0.16f) * 0.82f;
                        float alpha = inBottom ? Mathf.Clamp01((maxHalfWidth - nx) * 20f) : 0f;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(diskPath));
                File.WriteAllBytes(diskPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Button CreateSmallButton(string name, Transform parent, Font font, Vector2 pos, Vector2 size, string label)
        {
            Image img = CreatePanel(name, parent, new Color(0.09f, 0.14f, 0.16f, 0.90f));
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = size;
            Button btn = img.gameObject.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(0.20f, 0.36f, 0.39f, 1f);
            cb.pressedColor = new Color(0.30f, 0.58f, 0.62f, 1f);
            btn.colors = cb;
            CreateText("Label", img.transform, font, 16, Vector2.zero, size, label, new Color(0.88f, 0.95f, 0.97f, 1f));
            return btn;
        }

        private static Button CreateTouchActionButton(string name, Transform parent, Font font, Vector2 pos, Vector2 size, string label)
        {
            Image img = CreatePanel(name, parent, new Color(0.10f, 0.16f, 0.18f, 0.62f));
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = size;
            Button btn = img.gameObject.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(0.20f, 0.34f, 0.37f, 0.85f);
            cb.pressedColor = new Color(0.32f, 0.62f, 0.66f, 0.95f);
            btn.colors = cb;
            CreateText("Label", img.transform, font, 16, Vector2.zero, size, label, new Color(0.84f, 0.94f, 0.96f, 0.95f));
            return btn;
        }

        private static Button CreateButton(string name, Transform parent, Font font, Vector2 pos, string label, Color? bg = null, Color? fg = null)
        {
            Image img = CreatePanel(name, parent, bg ?? new Color(0.11f, 0.17f, 0.19f, 0.95f));
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(260f, 54f);

            Button btn = img.gameObject.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(0.18f, 0.30f, 0.33f, 1f);
            cb.pressedColor = new Color(0.24f, 0.40f, 0.43f, 1f);
            btn.colors = cb;

            CreateText("Label", img.transform, font, 21, Vector2.zero, new Vector2(260f, 54f), label, fg ?? new Color(0.86f, 0.94f, 0.96f, 1f));
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Material CreateOrUpdateEchoMaterial(
            string path,
            Shader shader,
            Color baseColor,
            Color bandColor,
            Color edgeColor,
            Color ambientTint,
            Color touchTint,
            float grain,
            float scale,
            float smoothness,
            float surfaceMode)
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

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_BandColor", bandColor);
            mat.SetColor("_EdgeColor", edgeColor);
            mat.SetColor("_AmbientTint", ambientTint);
            mat.SetColor("_TouchTint", touchTint);
            mat.SetFloat("_SurfaceGrain", grain);
            mat.SetFloat("_PatternScale", scale);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_SurfaceMode", surfaceMode);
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

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
