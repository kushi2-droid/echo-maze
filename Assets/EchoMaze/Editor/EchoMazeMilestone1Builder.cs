using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EchoMaze.Editor
{
    public static class EchoMazeMilestone1Builder
    {
        private const string RootDir = "Assets/EchoMaze";
        private const string ConfigDir = RootDir + "/Config";
        private const string MaterialsDir = RootDir + "/Materials";
        private const string ScenesDir = RootDir + "/Scenes";
        private const string UIDir = RootDir + "/UI";
        private const string ScenePath = ScenesDir + "/Milestone1_TestMaze.unity";
        private const string RingSpritePath = UIDir + "/EchoRing.png";

        [MenuItem("Echo Maze/Build Milestone 1 Scene")]
        public static void BuildMenu()
        {
            Build();
        }

        public static void BuildBatch()
        {
            Build();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EchoMaze] Milestone 1 scene built successfully.");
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

            Shader echoShader = Shader.Find("EchoMaze/EchoSurface");
            if (echoShader == null)
            {
                Debug.LogError("[EchoMaze] Shader 'EchoMaze/EchoSurface' not found!");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            Material wallMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoWall.mat", echoShader,
                new Color(0.55f, 0.58f, 0.62f, 1f),
                new Color(0.82f, 0.94f, 1.0f, 1f),
                new Color(0.10f, 0.14f, 0.18f, 1f),
                new Color(0.52f, 0.62f, 0.70f, 1f),
                0.20f, 1.0f);

            Material floorMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoFloor.mat", echoShader,
                new Color(0.42f, 0.44f, 0.46f, 1f),
                new Color(0.75f, 0.88f, 0.96f, 1f),
                new Color(0.08f, 0.11f, 0.14f, 1f),
                new Color(0.46f, 0.54f, 0.62f, 1f),
                0.22f, 0.75f);

            Material ceilingMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoCeiling.mat", echoShader,
                new Color(0.32f, 0.34f, 0.37f, 1f),
                new Color(0.70f, 0.82f, 0.90f, 1f),
                new Color(0.06f, 0.08f, 0.11f, 1f),
                new Color(0.40f, 0.48f, 0.56f, 1f),
                0.15f, 0.75f);

            Material trimMat = CreateOrUpdateEchoMaterial(
                MaterialsDir + "/EchoTrim.mat", echoShader,
                new Color(0.72f, 0.48f, 0.30f, 1f), // subtle industrial rust accent
                new Color(1.0f, 0.85f, 0.70f, 1f),
                new Color(0.14f, 0.09f, 0.07f, 1f),
                new Color(0.62f, 0.46f, 0.34f, 1f),
                0.16f, 1.5f);

            Sprite ringSprite = CreateOrLoadRingSprite();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Pitch-black darkness with subtle distance fog
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogDensity = 0.055f;

            BuildTestMaze(wallMat, floorMat, ceilingMat, trimMat);

            GameObject systemsGo = new GameObject("Systems");
            GamePauseController pauseController = systemsGo.AddComponent<GamePauseController>();

            GameObject eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<InputSystemUIInputModule>();

            EchoController echoController = BuildPlayerRig(playerConfig, echoConfig, noiseConfig);
            BuildHUD(echoController, pauseController, ringSprite);

            EditorSceneManager.SaveScene(scene, ScenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
        }

        private static void BuildTestMaze(Material wallMat, Material floorMat, Material ceilingMat, Material trimMat)
        {
            GameObject mazeRoot = new GameObject("TestMaze");
            const float wallHeight = 3.6f;
            const float wallThick = 0.4f;
            const float floorY = -0.25f;
            const float floorThick = 0.5f;
            const float ceilingY = wallHeight + 0.25f;

            // Footprint: X in [-12, 12] (24 m), Z in [-4, 24] (28 m)
            CreateBox("Floor", mazeRoot.transform, new Vector3(0f, floorY, 10f), new Vector3(24f, floorThick, 28f), floorMat);
            CreateBox("Ceiling", mazeRoot.transform, new Vector3(0f, ceilingY, 10f), new Vector3(24f, floorThick, 28f), ceilingMat);

            // Outer boundary walls
            CreateWall("Outer_South", mazeRoot.transform, new Vector3(0f, 0f, -4f), 24f, wallThick, wallHeight, wallMat);
            CreateWall("Outer_North", mazeRoot.transform, new Vector3(0f, 0f, 24f), 24f, wallThick, wallHeight, wallMat);
            CreateWall("Outer_West", mazeRoot.transform, new Vector3(-12f, 0f, 10f), wallThick, 28f, wallHeight, wallMat);
            CreateWall("Outer_East", mazeRoot.transform, new Vector3(12f, 0f, 10f), wallThick, 28f, wallHeight, wallMat);

            // Room 1 (Start Room): X in [-6, 6], Z in [-4, 4] — doorway North-Center (width 3 m)
            CreateWall("Start_W", mazeRoot.transform, new Vector3(-6f, 0f, 0f), wallThick, 8f, wallHeight, wallMat);
            CreateWall("Start_E", mazeRoot.transform, new Vector3(6f, 0f, 0f), wallThick, 8f, wallHeight, wallMat);
            CreateWall("Start_N_Left", mazeRoot.transform, new Vector3(-3.75f, 0f, 4f), 4.5f, wallThick, wallHeight, wallMat);
            CreateWall("Start_N_Right", mazeRoot.transform, new Vector3(3.75f, 0f, 4f), 4.5f, wallThick, wallHeight, wallMat);
            // Frame trim on doorway so first clap teaches landmark readability
            CreateWall("StartDoor_Trim_L", mazeRoot.transform, new Vector3(-1.45f, 0f, 4f), 0.18f, 0.56f, 2.8f, trimMat);
            CreateWall("StartDoor_Trim_R", mazeRoot.transform, new Vector3(1.45f, 0f, 4f), 0.18f, 0.56f, 2.8f, trimMat);

            // Central occluder baffle (Z = 8) directly north of doorway to clearly prove
            // geometry behind walls does NOT light up on a clap!
            CreateWall("Central_Occluder", mazeRoot.transform, new Vector3(0f, 0f, 8f), 7f, wallThick, wallHeight, wallMat);

            // East & West flanking pillars and L-corridor walls
            CreateWall("Pillar_W1", mazeRoot.transform, new Vector3(-6f, 0f, 11f), 1.0f, 1.0f, wallHeight, trimMat);
            CreateWall("Pillar_E1", mazeRoot.transform, new Vector3(6f, 0f, 11f), 1.0f, 1.0f, wallHeight, trimMat);

            CreateWall("Corridor_W_Div", mazeRoot.transform, new Vector3(-6f, 0f, 17f), 6f, wallThick, wallHeight, wallMat);
            CreateWall("Corridor_E_Div", mazeRoot.transform, new Vector3(6f, 0f, 17f), 6f, wallThick, wallHeight, wallMat);

            // Mid-corridor partition walls creating side rooms / blind corners
            CreateWall("Side_W_Wall", mazeRoot.transform, new Vector3(-9f, 0f, 12f), wallThick, 10f, wallHeight, wallMat);
            CreateWall("Side_E_Wall", mazeRoot.transform, new Vector3(9f, 0f, 12f), wallThick, 10f, wallHeight, wallMat);

            // Rear Exit Room landmark (placeholder industrial door frame)
            CreateWall("Exit_Frame_L", mazeRoot.transform, new Vector3(-1.2f, 0f, 23.6f), 0.35f, 0.35f, 2.8f, trimMat);
            CreateWall("Exit_Frame_R", mazeRoot.transform, new Vector3(1.2f, 0f, 23.6f), 0.35f, 0.35f, 2.8f, trimMat);
            CreateWall("Exit_Frame_Top", mazeRoot.transform, new Vector3(0f, 2.5f, 23.6f), 2.75f, 0.35f, 0.35f, trimMat);
        }

        private static void CreateWall(string name, Transform parent, Vector3 baseCenter, float sizeX, float sizeZ, float height, Material mat)
        {
            CreateBox(name, parent, new Vector3(baseCenter.x, baseCenter.y + height * 0.5f, baseCenter.z), new Vector3(sizeX, height, sizeZ), mat);
        }

        private static void CreateBox(string name, Transform parent, Vector3 center, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.isStatic = true;

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        private static EchoController BuildPlayerRig(PlayerConfig playerConfig, EchoConfig echoConfig, NoiseConfig noiseConfig)
        {
            GameObject player = new GameObject("Player");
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

            // Faint 1.5 m touch glow attached to the player camera so the 40 s cooldown stays playable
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

            // Dedicated world-space echo light parked at each clap origin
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

            PlayerController playerController = player.AddComponent<PlayerController>();
            playerController.Configure(playerConfig, noiseConfig, camGo.transform);

            EchoController echoController = player.AddComponent<EchoController>();
            echoController.Configure(echoConfig, noiseConfig, camGo.transform, echoLight, touchLight, audioSource);

            return echoController;
        }

        private static void BuildHUD(EchoController echoController, GamePauseController pauseController, Sprite ringSprite)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasGo = new GameObject("HUDCanvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            // Subtle center dot
            GameObject dotGo = new GameObject("CenterDot");
            dotGo.transform.SetParent(canvasGo.transform, false);
            Image dotImg = dotGo.AddComponent<Image>();
            dotImg.color = new Color(0.8f, 0.9f, 1f, 0.28f);
            dotImg.raycastTarget = false;
            RectTransform dotRect = dotImg.rectTransform;
            dotRect.sizeDelta = new Vector2(5f, 5f);

            // Echo / Cooldown Ring container (bottom-right)
            GameObject ringRoot = new GameObject("EchoRingContainer");
            ringRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform ringRootRect = ringRoot.AddComponent<RectTransform>();
            ringRootRect.anchorMin = new Vector2(1f, 0f);
            ringRootRect.anchorMax = new Vector2(1f, 0f);
            ringRootRect.pivot = new Vector2(1f, 0f);
            ringRootRect.anchoredPosition = new Vector2(-48f, 48f);
            ringRootRect.sizeDelta = new Vector2(132f, 132f);

            GameObject bgGo = new GameObject("RingBackground");
            bgGo.transform.SetParent(ringRoot.transform, false);
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = ringSprite;
            bgImg.color = new Color(0.18f, 0.22f, 0.26f, 0.55f);
            bgImg.raycastTarget = false;
            StretchFull(bgImg.rectTransform);

            GameObject fillGo = new GameObject("RingFill");
            fillGo.transform.SetParent(ringRoot.transform, false);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = ringSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Radial360;
            fillImg.fillOrigin = (int)Image.Origin360.Top;
            fillImg.fillClockwise = true;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;
            StretchFull(fillImg.rectTransform);

            Text stateLabel = CreateLabel("StateLabel", ringRoot.transform, font, 16, new Vector2(0f, 12f), new Vector2(100f, 24f), "READY");
            Text timerLabel = CreateLabel("TimerLabel", ringRoot.transform, font, 20, new Vector2(0f, -12f), new Vector2(100f, 28f), "SPACE");

            EchoCooldownHUD hud = canvasGo.AddComponent<EchoCooldownHUD>();
            hud.Configure(echoController, fillImg, stateLabel, timerLabel);

            // Minimal controls hint (bottom-left)
            GameObject hintGo = new GameObject("ControlsHint");
            hintGo.transform.SetParent(canvasGo.transform, false);
            Text hintText = hintGo.AddComponent<Text>();
            hintText.font = font;
            hintText.fontSize = 16;
            hintText.color = new Color(0.75f, 0.82f, 0.88f, 0.55f);
            hintText.text = "WASD Move  |  Shift Sprint  |  Ctrl Crouch  |  Space Clap  |  Esc Pause";
            hintText.raycastTarget = false;
            RectTransform hintRect = hintText.rectTransform;
            hintRect.anchorMin = new Vector2(0f, 0f);
            hintRect.anchorMax = new Vector2(0f, 0f);
            hintRect.pivot = new Vector2(0f, 0f);
            hintRect.anchoredPosition = new Vector2(36f, 36f);
            hintRect.sizeDelta = new Vector2(700f, 28f);

            // Pause Overlay Panel
            GameObject pausePanel = new GameObject("PausePanel");
            pausePanel.transform.SetParent(canvasGo.transform, false);
            Image panelImg = pausePanel.AddComponent<Image>();
            panelImg.color = new Color(0f, 0f, 0f, 0.78f);
            StretchFull(panelImg.rectTransform);

            CreateLabel("PauseTitle", pausePanel.transform, font, 42, new Vector2(0f, 90f), new Vector2(320f, 60f), "PAUSED");

            PauseMenuUI pauseUI = canvasGo.AddComponent<PauseMenuUI>();

            Button resumeBtn = CreateButton("ResumeButton", pausePanel.transform, font, new Vector2(0f, 10f), "RESUME");
            UnityEventTools.AddPersistentListener(resumeBtn.onClick, pauseUI.OnResumeClicked);

            Button quitBtn = CreateButton("QuitButton", pausePanel.transform, font, new Vector2(0f, -64f), "QUIT");
            UnityEventTools.AddPersistentListener(quitBtn.onClick, pauseUI.OnQuitClicked);

            pauseUI.Configure(pausePanel, pauseController, quitBtn.gameObject);
            pausePanel.SetActive(false);
        }

        private static Text CreateLabel(string name, Transform parent, Font font, int size, Vector2 pos, Vector2 dims, string initialText)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.88f, 0.94f, 1f, 0.92f);
            txt.text = initialText;
            txt.raycastTarget = false;
            RectTransform rt = txt.rectTransform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = dims;
            return txt;
        }

        private static Button CreateButton(string name, Transform parent, Font font, Vector2 pos, string label)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = new Color(0.16f, 0.20f, 0.24f, 0.95f);
            RectTransform rt = img.rectTransform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(220f, 52f);

            Button btn = go.AddComponent<Button>();
            CreateLabel("Label", go.transform, font, 22, Vector2.zero, new Vector2(220f, 52f), label);
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Sprite CreateOrLoadRingSprite()
        {
            string diskPath = Path.Combine(Application.dataPath, "EchoMaze/UI/EchoRing.png");
            if (!File.Exists(diskPath))
            {
                const int size = 256;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float center = (size - 1) * 0.5f;
                float outerR = size * 0.48f;
                float innerR = size * 0.37f;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                        float outerAlpha = Mathf.Clamp01((outerR - d) * 0.9f);
                        float innerAlpha = Mathf.Clamp01((d - innerR) * 0.9f);
                        float alpha = outerAlpha * innerAlpha;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }

                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(diskPath));
                File.WriteAllBytes(diskPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(RingSpritePath, ImportAssetOptions.ForceUpdate);

                TextureImporter importer = AssetImporter.GetAtPath(RingSpritePath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(RingSpritePath);
        }

        private static Material CreateOrUpdateEchoMaterial(
            string path,
            Shader shader,
            Color baseColor,
            Color edgeColor,
            Color ambientTint,
            Color touchTint,
            float grain,
            float scale)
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
            mat.SetColor("_EdgeColor", edgeColor);
            mat.SetColor("_AmbientTint", ambientTint);
            mat.SetColor("_TouchTint", touchTint);
            mat.SetFloat("_SurfaceGrain", grain);
            mat.SetFloat("_PatternScale", scale);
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
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
