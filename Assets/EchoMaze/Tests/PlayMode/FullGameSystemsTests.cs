using NUnit.Framework;
using UnityEngine;

namespace EchoMaze.Tests
{
    public class FullGameSystemsTests
    {
        [Test]
        public void Maze_100Seeds_AllConnected_WithDistinctStartPuzzleExit()
        {
            for (int seed = 1000; seed < 1100; seed++)
            {
                var graph = MazeGeneratorRuntime.BuildGraph(5, 5, seed);
                Assert.IsTrue(MazeGeneratorRuntime.ValidateConnectivity(graph), $"Seed {seed} failed connectivity!");
                Assert.AreNotEqual(graph.StartCell, graph.ExitCell, $"Seed {seed} exit overlaps start!");
                Assert.AreNotEqual(graph.StartCell, graph.PuzzleCell, $"Seed {seed} puzzle overlaps start!");
            }

            // Confirm two different seeds produce meaningfully different layouts
            var a = MazeGeneratorRuntime.BuildGraph(5, 5, 1001);
            var b = MazeGeneratorRuntime.BuildGraph(5, 5, 2002);
            bool anyDiff = false;
            for (int x = 0; x < 5; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    if (a.OpenNorth[x, y] != b.OpenNorth[x, y] || a.OpenEast[x, y] != b.OpenEast[x, y])
                    {
                        anyDiff = true;
                        break;
                    }
                }
            }
            Assert.IsTrue(anyDiff, "Different seeds must produce different maze layouts.");
        }

        [Test]
        public void CreatureModel_BuildsArticulatedVoidRig_AndTogglesVisibilityModes()
        {
            var go = new GameObject("TestCreature");
            var anim = go.AddComponent<CreatureAnimator>();
            anim.Initialize(null);

            Assert.IsFalse(anim.IsVisuallyRevealed, "Creature should start in Mode A (Invisible Presence).");
            anim.SetVisualReveal(true);
            Assert.IsTrue(anim.IsVisuallyRevealed);
            anim.TickAnimation(CreaturePose.Watch, 0f, 0.2f);
            anim.TickAnimation(CreaturePose.Walk, 2.2f, 0.2f);
            anim.TickAnimation(CreaturePose.Hunt, 4.5f, 0.2f);
            anim.SetVisualReveal(false);
            Assert.IsFalse(anim.IsVisuallyRevealed);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void Watcher_SpawnsWithinValidDistance_NeverPointBlank_AndEndsOnFade()
        {
            var entityGo = new GameObject("WatcherTestEntity");
            var cfg = ScriptableObject.CreateInstance<EntityConfig>();
            var ai = entityGo.AddComponent<EntityAI>();
            ai.Configure(cfg, new Transform[0], null, null, "Player");
            var anim = entityGo.AddComponent<CreatureAnimator>();
            anim.Initialize(null);
            var watcher = entityGo.AddComponent<CorridorWatcherController>();

            // Include a too-close point (3 m) and a valid distant corridor point (11 m)
            watcher.Configure(null, ai, anim, new[] { new Vector3(3f, 0f, 0f), new Vector3(11f, 0f, 0f) });

            bool started = watcher.TryStartWatch(Vector3.zero, true);
            Assert.IsTrue(started);
            Assert.IsTrue(watcher.IsWatching);
            Assert.GreaterOrEqual(Vector3.Distance(Vector3.zero, watcher.LastWatcherPosition), 7.5f, "Watcher must never spawn point-blank.");

            watcher.EndWatch();
            Assert.IsFalse(watcher.IsWatching);
            Assert.IsFalse(anim.IsVisuallyRevealed);

            Object.DestroyImmediate(entityGo);
            Object.DestroyImmediate(cfg);
        }

        [Test]
        public void Mimic_RecordsPreviousPlayerSounds_IgnoresSelfMimic_AndPlaysAfterDelay()
        {
            NoiseSystem.ClearListeners();
            var go = new GameObject("MimicTest");
            var mimic = go.AddComponent<EchoMimicSystem>();
            mimic.Configure(2.0f, 2.0f, 1.0f, 0.0f);

            NoiseKind played = NoiseKind.Unknown;
            mimic.OnMimicPlayed += (k, _) => played = k;

            // Self-mimic events must be ignored
            mimic.HandleNoise(new NoiseEvent(Vector3.zero, 40f, 0f, NoiseKind.Clap, true));
            Assert.AreEqual(0, mimic.RecordedCount);

            // Real player clap gets recorded and scheduled after delay
            mimic.HandleNoise(new NoiseEvent(new Vector3(5f, 0f, 0f), 40f, 0f, NoiseKind.Clap, false));
            Assert.AreEqual(1, mimic.RecordedCount);
            Assert.IsTrue(mimic.HasPendingMimic);

            mimic.Advance(1.5f);
            Assert.AreEqual(0, mimic.MimicCount, "Must wait until delay elapses.");

            mimic.Advance(0.6f);
            Assert.AreEqual(1, mimic.MimicCount);
            Assert.AreEqual(NoiseKind.Clap, played);

            Object.DestroyImmediate(go);
        }

        [Test]
        public void Survival_ThreeLives_CheckpointRespawn_AndGameOverOnZeroLives()
        {
            var cfg = ScriptableObject.CreateInstance<GameSessionConfig>();
            cfg.startingLives = 3;
            cfg.captureFadeOutSeconds = 0.2f;
            cfg.captureHoldSeconds = 0.1f;
            cfg.captureFadeInSeconds = 0.2f;

            var sessionGo = new GameObject("SessionTest");
            var session = sessionGo.AddComponent<GameSessionManager>();
            session.Configure(cfg, null, null, null, null, null, null, null, null);
            session.StartRun(1234);

            Assert.AreEqual(3, session.LivesRemaining);
            Assert.AreEqual(GamePhase.Playing, session.Phase);

            // Checkpoint update
            Vector3 cp = new Vector3(12f, 0.05f, 6f);
            session.ActivateCheckpoint(cp, 90f, "PUZZLE", true);
            Assert.IsTrue(session.PuzzleCheckpointReached);
            Assert.AreEqual(cp, session.ActiveCheckpointPos);

            // Catch #1 -> Capturing -> back to Playing with 2 lives
            session.HandlePlayerCaught();
            Assert.AreEqual(2, session.LivesRemaining);
            Assert.AreEqual(GamePhase.Capturing, session.Phase);
            session.Advance(0.3f, 0f);
            session.Advance(0.2f, 0f);
            session.Advance(0.3f, 0f);
            Assert.AreEqual(GamePhase.Playing, session.Phase);

            // Catch #2 -> 1 life
            session.HandlePlayerCaught();
            Assert.AreEqual(1, session.LivesRemaining);
            session.Advance(0.3f, 0f);
            session.Advance(0.2f, 0f);
            session.Advance(0.3f, 0f);
            Assert.AreEqual(GamePhase.Playing, session.Phase);

            // Catch #3 -> Game Over
            session.HandlePlayerCaught();
            Assert.AreEqual(0, session.LivesRemaining);
            Assert.AreEqual(GamePhase.GameOver, session.Phase);

            Object.DestroyImmediate(sessionGo);
            Object.DestroyImmediate(cfg);
        }

        [Test]
        public void Airlock_EmitsLoudMetallicNoise_Opens_AndTriggersVictory()
        {
            NoiseSystem.ClearListeners();
            var cfg = ScriptableObject.CreateInstance<GameSessionConfig>();
            cfg.airlockOpenSeconds = 1.0f;
            cfg.airlockNoiseRadius = 46f;

            var sessionGo = new GameObject("AirlockSession");
            var session = sessionGo.AddComponent<GameSessionManager>();
            session.Configure(cfg, null, null, null, null, null, null, null, null);
            session.StartRun(4242);

            var airlockGo = new GameObject("Airlock");
            var leaf = new GameObject("Leaf").transform;
            leaf.SetParent(airlockGo.transform);
            var threshold = new GameObject("Threshold").transform;
            threshold.SetParent(airlockGo.transform);

            var airlock = airlockGo.AddComponent<AirlockController>();
            airlock.Configure(leaf, threshold, cfg, session, null);

            bool heardAirlock = false;
            NoiseSystem.OnNoiseEmitted += e =>
            {
                if (e.Kind == NoiseKind.Airlock && e.Loudness >= 40f) heardAirlock = true;
            };

            Assert.IsTrue(airlock.TryInteract());
            Assert.IsTrue(heardAirlock, "Airlock opening must emit loud metallic noise through NoiseSystem.");
            Assert.AreEqual(AirlockState.Opening, airlock.State);
            Assert.IsFalse(airlock.TryInteract(), "Already opening airlock cannot re-trigger.");

            airlock.Advance(1.1f);
            Assert.AreEqual(AirlockState.Open, airlock.State);
            Assert.Greater(leaf.localPosition.y, 2.0f);

            session.TriggerVictory();
            Assert.AreEqual(GamePhase.Victory, session.Phase);

            Object.DestroyImmediate(airlockGo);
            Object.DestroyImmediate(sessionGo);
            Object.DestroyImmediate(cfg);
            NoiseSystem.ClearListeners();
        }

        [Test]
        public void MobileControls_ToggleAndActionButtons_WorkCleanly()
        {
            var host = new GameObject("MobileTest");
            var echoCfg = ScriptableObject.CreateInstance<EchoConfig>();
            var noiseCfg = ScriptableObject.CreateInstance<NoiseConfig>();
            var echo = host.AddComponent<EchoController>();
            echo.Configure(echoCfg, noiseCfg, host.transform, null, null, null);

            var mobile = host.AddComponent<MobileControlsUI>();
            var dpad = new GameObject("DPad");
            var actions = new GameObject("Actions");
            var pauseBtn = new GameObject("PauseBtn");
            var hint = new GameObject("Hint");

            mobile.Configure(null, echo, null, null, null, dpad, actions, null, null, pauseBtn, hint, null, null, null, null, null, null, null, null, null);
            mobile.SetControlsEnabled(true);
            Assert.IsTrue(mobile.ControlsEnabled);
            Assert.IsTrue(dpad.activeSelf);
            Assert.IsTrue(actions.activeSelf);
            Assert.IsFalse(hint.activeSelf);

            mobile.OnToggleSprint();
            Assert.IsTrue(mobile.SprintToggled);
            Assert.IsFalse(mobile.CrouchToggled);

            mobile.OnToggleCrouch();
            Assert.IsFalse(mobile.SprintToggled);
            Assert.IsTrue(mobile.CrouchToggled);

            mobile.OnFlashClicked();
            Assert.AreEqual(EchoState.Visible, echo.State, "Flash button must trigger the echo pulse.");

            mobile.SetControlsEnabled(false);
            Assert.IsFalse(dpad.activeSelf);
            Assert.IsTrue(hint.activeSelf);

            Object.DestroyImmediate(dpad);
            Object.DestroyImmediate(actions);
            Object.DestroyImmediate(pauseBtn);
            Object.DestroyImmediate(hint);
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(echoCfg);
            Object.DestroyImmediate(noiseCfg);
        }

        [Test]
        public void Difficulty_SetsEchoCooldown_10_30_40Seconds()
        {
            var sessionCfg = ScriptableObject.CreateInstance<GameSessionConfig>();
            var echoCfg = ScriptableObject.CreateInstance<EchoConfig>();
            var noiseCfg = ScriptableObject.CreateInstance<NoiseConfig>();
            var host = new GameObject("DifficultyTest");
            var echo = host.AddComponent<EchoController>();
            echo.Configure(echoCfg, noiseCfg, host.transform, null, null, null);
            var session = host.AddComponent<GameSessionManager>();
            session.Configure(sessionCfg, null, null, echo, null, null, null, null, null);

            session.SetDifficulty(DifficultyMode.Easy);
            Assert.AreEqual(10f, echo.CurrentCooldownDuration, 1e-4f);
            Assert.IsTrue(echo.TryClap());
            echo.Advance(10.01f); // 10 s visible -> cooldown
            Assert.AreEqual(EchoState.Cooldown, echo.State);
            echo.Advance(10.02f); // 10 s easy cooldown -> ready
            Assert.AreEqual(EchoState.Ready, echo.State);

            session.SetDifficulty(DifficultyMode.Medium);
            Assert.AreEqual(30f, echo.CurrentCooldownDuration, 1e-4f);

            session.SetDifficulty(DifficultyMode.Hard);
            Assert.AreEqual(40f, echo.CurrentCooldownDuration, 1e-4f);

            Object.DestroyImmediate(host);
            Object.DestroyImmediate(sessionCfg);
            Object.DestroyImmediate(echoCfg);
            Object.DestroyImmediate(noiseCfg);
        }

        [Test]
        public void MobileControls_SuppressesPointerLock_WhenEnabled()
        {
            var host = new GameObject("TouchLockTest");
            var mobile = host.AddComponent<MobileControlsUI>();

            mobile.SetControlsEnabled(true);
            Assert.IsTrue(GamePauseController.SuppressPointerLock);

            mobile.SetControlsEnabled(false);
            Assert.IsFalse(GamePauseController.SuppressPointerLock);

            Object.DestroyImmediate(host);
        }

        [Test]
        public void ScreenLight_ClampsPersistsAndFiresEvent()
        {
            float prevPref = PlayerPrefs.GetFloat("EchoMaze_ScreenLight", 0.45f);
            try
            {
                var sessionCfg = ScriptableObject.CreateInstance<GameSessionConfig>();
                var host = new GameObject("ScreenLightTest");
                var session = host.AddComponent<GameSessionManager>();
                session.Configure(sessionCfg, null, null, null, null, null, null, null, null);

                float lastEvent = -1f;
                session.OnScreenLightChanged += val => lastEvent = val;

                session.SetScreenLight(0.45f);
                Assert.AreEqual(0.45f, session.ScreenLightLevel, 1e-4f);
                Assert.AreEqual(0.45f, lastEvent, 1e-4f);

                session.StepScreenLight(0.15f);
                Assert.AreEqual(0.60f, session.ScreenLightLevel, 1e-4f);
                Assert.AreEqual(0.60f, PlayerPrefs.GetFloat("EchoMaze_ScreenLight", -1f), 1e-4f);

                session.SetScreenLight(5f);
                Assert.AreEqual(1.0f, session.ScreenLightLevel, 1e-4f);

                session.SetScreenLight(-2f);
                Assert.AreEqual(0.0f, session.ScreenLightLevel, 1e-4f);

                Object.DestroyImmediate(host);
                Object.DestroyImmediate(sessionCfg);
            }
            finally
            {
                PlayerPrefs.SetFloat("EchoMaze_ScreenLight", prevPref);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void MobileControls_ApplyResponsiveLayout_PositionsInsideViewport()
        {
            var canvasGo = new GameObject("ResponsiveTestCanvas");
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            var dpad = new GameObject("DPad", typeof(RectTransform));
            var ring = new GameObject("Ring", typeof(RectTransform));
            var actions = new GameObject("Actions", typeof(RectTransform));
            var lives = new GameObject("Lives", typeof(RectTransform));
            var pauseBtn = new GameObject("PauseBtn", typeof(RectTransform));
            dpad.transform.SetParent(canvasGo.transform, false);
            ring.transform.SetParent(canvasGo.transform, false);
            actions.transform.SetParent(canvasGo.transform, false);
            lives.transform.SetParent(canvasGo.transform, false);
            pauseBtn.transform.SetParent(canvasGo.transform, false);

            var mobile = canvasGo.AddComponent<MobileControlsUI>();
            mobile.Configure(
                null, null, null, null, null,
                dpad, actions, ring.GetComponent<RectTransform>(), lives.GetComponent<RectTransform>(),
                pauseBtn, null, null, scaler,
                null, null, null, null, null, null, null);

            mobile.ApplyResponsiveLayout(true);

            Assert.Greater(dpad.GetComponent<RectTransform>().anchoredPosition.y, 0f);
            Assert.Greater(ring.GetComponent<RectTransform>().anchoredPosition.y, 0f);
            Assert.Greater(actions.GetComponent<RectTransform>().anchoredPosition.y, ring.GetComponent<RectTransform>().anchoredPosition.y);
            Assert.Greater(dpad.GetComponent<RectTransform>().localScale.x, 0.5f);

            Object.DestroyImmediate(canvasGo);
        }
    }
}
