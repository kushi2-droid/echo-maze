using System;
using UnityEngine;

namespace EchoMaze
{
    public enum GamePhase
    {
        MainMenu,
        Playing,
        Capturing,
        Victory,
        GameOver
    }

    /// <summary>
    /// Orchestrates the complete ECHO MAZE run lifecycle:
    /// Main Menu -> Playing -> Checkpoints / Capturing (3 lives, capped bump per loss)
    /// -> Victory (cold-white escape fade) or Game Over (complete darkness + silence).
    /// </summary>
    public class GameSessionManager : MonoBehaviour
    {
        [SerializeField] private GameSessionConfig config;
        [SerializeField] private GamePauseController pauseController;
        [SerializeField] private PlayerController player;
        [SerializeField] private EchoController echoController;
        [SerializeField] private EntityAI entity;
        [SerializeField] private CorridorWatcherController watcher;
        [SerializeField] private EchoMimicSystem mimicSystem;
        [SerializeField] private AdaptiveBehaviourTracker adaptiveTracker;
        [SerializeField] private MazeGeneratorRuntime mazeGenerator;

        private static readonly int ScreenLightParamsId = Shader.PropertyToID("_ScreenLightParams");
        private const string ScreenLightPrefKey = "EchoMaze_ScreenLight";

        public GamePhase Phase { get; private set; } = GamePhase.MainMenu;
        public DifficultyMode SelectedDifficulty { get; private set; } = DifficultyMode.Hard;
        public float ScreenLightLevel { get; private set; } = 0.45f;
        public int LivesRemaining { get; private set; } = 3;
        public int MaxLives => config != null ? Mathf.Max(1, config.startingLives) : 3;
        public int CurrentSeed { get; private set; } = 4242;
        public float ElapsedTime { get; private set; }
        public int ClapsUsed { get; private set; }
        public Vector3 ActiveCheckpointPos { get; private set; }
        public float ActiveCheckpointYaw { get; private set; }
        public bool PuzzleCheckpointReached { get; private set; }
        public float ScreenFadeAlpha { get; private set; }
        public Color ScreenFadeColor { get; private set; } = Color.black;

        public event Action<GamePhase> OnPhaseChanged;
        public event Action<DifficultyMode> OnDifficultyChanged;
        public event Action<float> OnScreenLightChanged;
        public event Action<int> OnLivesChanged;
        public event Action<string> OnToastMessage;

        private float _phaseTimer;
        private int _captureStage; // 0 = fade out, 1 = hold dark, 2 = fade in
        private AudioSource _feedbackSource;
        private AudioClip _checkpointClip;
        private AudioClip _captureClip;
        private AudioClip _windClip;
        private AudioSource _windSource;
        private bool _eventsBound;

        public void Configure(
            GameSessionConfig sessionConfig,
            GamePauseController pause,
            PlayerController playerCtrl,
            EchoController echo,
            EntityAI entityAI,
            CorridorWatcherController watcherCtrl,
            EchoMimicSystem mimic,
            AdaptiveBehaviourTracker tracker,
            MazeGeneratorRuntime maze)
        {
            UnbindEvents();
            config = sessionConfig;
            pauseController = pause;
            player = playerCtrl;
            echoController = echo;
            entity = entityAI;
            watcher = watcherCtrl;
            mimicSystem = mimic;
            adaptiveTracker = tracker;
            mazeGenerator = maze;
            if (config != null)
            {
                CurrentSeed = config.defaultSeed;
                LivesRemaining = config.startingLives;
                SelectedDifficulty = config.defaultDifficulty;
                echoController?.SetCooldownDuration(config.GetCooldownForDifficulty(SelectedDifficulty));
            }
            ApplyScreenLight(PlayerPrefs.GetFloat(ScreenLightPrefKey, 0.45f), false);
            BindEvents();
        }

        private void Awake()
        {
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GameSessionConfig>();
            }
            CurrentSeed = config.defaultSeed;
            LivesRemaining = config.startingLives;
            SelectedDifficulty = config.defaultDifficulty;
            echoController?.SetCooldownDuration(config.GetCooldownForDifficulty(SelectedDifficulty));
            ApplyScreenLight(PlayerPrefs.GetFloat(ScreenLightPrefKey, 0.45f), false);

            _feedbackSource = gameObject.AddComponent<AudioSource>();
            _feedbackSource.spatialBlend = 0f;
            _feedbackSource.playOnAwake = false;
            _checkpointClip = CreateCheckpointChime();
            _captureClip = CreateCaptureSting();

            _windSource = gameObject.AddComponent<AudioSource>();
            _windSource.spatialBlend = 0f;
            _windSource.loop = true;
            _windSource.playOnAwake = false;
            _windSource.volume = 0f;
            _windClip = CreateOpenAirWind();
            _windSource.clip = _windClip;

            BindEvents();
        }

        private void Start()
        {
            // Boot into Main Menu with the seeded maze generated behind the dark veil
            EnterMainMenu();
        }

        private void OnDestroy()
        {
            UnbindEvents();
            if (_checkpointClip != null) Destroy(_checkpointClip);
            if (_captureClip != null) Destroy(_captureClip);
            if (_windClip != null) Destroy(_windClip);
            AudioListener.volume = 1f;
        }

        private void BindEvents()
        {
            if (_eventsBound) return;
            if (entity != null) entity.OnPlayerCaught += HandlePlayerCaught;
            if (echoController != null) echoController.OnClapTriggered += HandleClapCounted;
            _eventsBound = true;
        }

        private void UnbindEvents()
        {
            if (!_eventsBound) return;
            if (entity != null) entity.OnPlayerCaught -= HandlePlayerCaught;
            if (echoController != null) echoController.OnClapTriggered -= HandleClapCounted;
            _eventsBound = false;
        }

        public void EnterMainMenu()
        {
            SetPhase(GamePhase.MainMenu);
            AudioListener.volume = 1f;
            if (_windSource != null) _windSource.Stop();
            ScreenFadeColor = Color.black;
            ScreenFadeAlpha = 0f;

            pauseController?.SetGameplayActive(false);
            player?.SetControlEnabled(false);
            if (mazeGenerator != null && !mazeGenerator.HasBuilt)
            {
                mazeGenerator.GenerateMaze(CurrentSeed);
            }
        }

        public void SetScreenLight(float level)
        {
            ApplyScreenLight(level, true);
        }

        public void StepScreenLight(float delta)
        {
            ApplyScreenLight(ScreenLightLevel + delta, true);
        }

        private void ApplyScreenLight(float level, bool persist)
        {
            ScreenLightLevel = Mathf.Clamp01(Mathf.Round(level * 20f) / 20f);
            // Carefully tuned so 0% is abyssal black, 45% lifts phone screen crush while keeping horror,
            // and 100% stays moody steel-teal with dark far corridors & void-black creature silhouette.
            float ambientVis = Mathf.Lerp(0.0f, 0.088f, ScreenLightLevel);
            float brightnessBoost = Mathf.Lerp(0.95f, 1.95f, ScreenLightLevel);
            float shadowGamma = Mathf.Lerp(1.0f, 1.48f, ScreenLightLevel);
            Shader.SetGlobalVector(ScreenLightParamsId, new Vector4(ambientVis, brightnessBoost, shadowGamma, 1f));

            if (persist)
            {
                PlayerPrefs.SetFloat(ScreenLightPrefKey, ScreenLightLevel);
                PlayerPrefs.Save();
            }

            OnScreenLightChanged?.Invoke(ScreenLightLevel);
        }

        public void SetDifficulty(DifficultyMode mode)
        {
            SelectedDifficulty = mode;
            if (config != null)
            {
                echoController?.SetCooldownDuration(config.GetCooldownForDifficulty(mode));
            }
            OnDifficultyChanged?.Invoke(mode);
        }

        public void StartRun(int seed)
        {
            CurrentSeed = seed;
            LivesRemaining = MaxLives;
            ElapsedTime = 0f;
            ClapsUsed = 0;
            PuzzleCheckpointReached = false;
            if (config != null)
            {
                echoController?.SetCooldownDuration(config.GetCooldownForDifficulty(SelectedDifficulty));
            }
            ScreenFadeAlpha = 0f;
            ScreenFadeColor = Color.black;
            AudioListener.volume = 1f;
            if (_windSource != null)
            {
                _windSource.volume = 0f;
                _windSource.Stop();
            }

            if (mazeGenerator != null)
            {
                mazeGenerator.GenerateMaze(CurrentSeed);
                ActiveCheckpointPos = mazeGenerator.StartSpawnPosition;
                ActiveCheckpointYaw = mazeGenerator.StartSpawnYaw;
            }
            else if (player != null)
            {
                ActiveCheckpointPos = player.transform.position;
                ActiveCheckpointYaw = player.transform.eulerAngles.y;
            }

            player?.TeleportTo(ActiveCheckpointPos, ActiveCheckpointYaw);
            player?.SetControlEnabled(true);
            echoController?.ResetState();
            adaptiveTracker?.ResetStats();
            mimicSystem?.ClearHistory();
            watcher?.EndWatch();
            entity?.ResetToHome();

            pauseController?.SetGameplayActive(true);
            OnLivesChanged?.Invoke(LivesRemaining);
            SetPhase(GamePhase.Playing);
            bool touchOn = GamePauseController.SuppressPointerLock;
            OnToastMessage?.Invoke(touchOn ? "TAP FLASH TO SEE  |  FOLLOW THE EXIT HUM" : "SPACE TO CLAP  |  FOLLOW THE EXIT HUM");
        }

        public void RetrySameSeed()
        {
            StartRun(CurrentSeed);
        }

        public void StartNewSeed()
        {
            int nextSeed = new System.Random((int)(System.DateTime.UtcNow.Ticks & 0x7FFFFFFF) ^ CurrentSeed).Next(1000, 999999);
            if (nextSeed == CurrentSeed) nextSeed++;
            StartRun(nextSeed);
        }

        public void ActivateCheckpoint(Vector3 position, float yaw, string label, bool isPuzzle)
        {
            ActiveCheckpointPos = position;
            ActiveCheckpointYaw = yaw;
            if (isPuzzle) PuzzleCheckpointReached = true;

            if (_feedbackSource != null && _checkpointClip != null)
            {
                _feedbackSource.PlayOneShot(_checkpointClip, 0.35f);
            }

            OnToastMessage?.Invoke(string.IsNullOrEmpty(label) ? "CHECKPOINT REACHED" : $"{label} REACHED");
        }

        public void HandlePlayerCaught()
        {
            if (Phase != GamePhase.Playing)
            {
                return;
            }

            LivesRemaining = Mathf.Max(0, LivesRemaining - 1);
            OnLivesChanged?.Invoke(LivesRemaining);

            player?.SetControlEnabled(false);
            watcher?.EndWatch();
            adaptiveTracker?.NotifyLifeLost();

            if (_feedbackSource != null && _captureClip != null)
            {
                _feedbackSource.PlayOneShot(_captureClip, 0.6f);
            }

            if (LivesRemaining <= 0)
            {
                _phaseTimer = 0f;
                ScreenFadeColor = Color.black;
                ScreenFadeAlpha = 0f;
                pauseController?.SetGameplayActive(false);
                SetPhase(GamePhase.GameOver);
            }
            else
            {
                _captureStage = 0;
                _phaseTimer = 0f;
                ScreenFadeColor = Color.black;
                ScreenFadeAlpha = 0f;
                SetPhase(GamePhase.Capturing);
            }
        }

        public void TriggerVictory()
        {
            if (Phase != GamePhase.Playing)
            {
                return;
            }

            player?.SetControlEnabled(false);
            watcher?.EndWatch();
            pauseController?.SetGameplayActive(false);

            ScreenFadeColor = new Color(0.86f, 0.94f, 0.96f, 1f);
            ScreenFadeAlpha = 0f;
            _phaseTimer = 0f;

            if (_windSource != null && _windClip != null)
            {
                _windSource.volume = 0f;
                _windSource.Play();
            }

            SetPhase(GamePhase.Victory);
        }

        private void HandleClapCounted(Vector3 origin)
        {
            if (Phase == GamePhase.Playing)
            {
                ClapsUsed++;
            }
        }

        private void Update()
        {
            if (GamePauseController.IsPaused)
            {
                return;
            }

            Advance(Time.unscaledDeltaTime, Time.deltaTime);
        }

        public void Advance(float unscaledDt, float scaledDt)
        {
            switch (Phase)
            {
                case GamePhase.Playing:
                    ElapsedTime += scaledDt;
                    break;

                case GamePhase.Capturing:
                    TickCapturing(unscaledDt);
                    break;

                case GamePhase.GameOver:
                    _phaseTimer += unscaledDt;
                    float goT = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.1f, config.gameOverFadeSeconds));
                    ScreenFadeColor = Color.black;
                    ScreenFadeAlpha = goT;
                    AudioListener.volume = Mathf.Lerp(1f, 0f, goT);
                    break;

                case GamePhase.Victory:
                    _phaseTimer += unscaledDt;
                    float vicT = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.1f, config.victoryLightFadeSeconds));
                    ScreenFadeColor = new Color(0.88f, 0.95f, 0.97f, 1f);
                    ScreenFadeAlpha = vicT * vicT;
                    if (_windSource != null)
                    {
                        _windSource.volume = Mathf.Lerp(0f, 0.35f, vicT);
                    }
                    break;
            }
        }

        private void TickCapturing(float dt)
        {
            _phaseTimer += dt;
            if (_captureStage == 0)
            {
                float t = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.05f, config.captureFadeOutSeconds));
                ScreenFadeAlpha = t;
                if (t >= 1f)
                {
                    _captureStage = 1;
                    _phaseTimer = 0f;
                    // Respawn cleanly at latest checkpoint while screen is pitch black
                    player?.TeleportTo(ActiveCheckpointPos, ActiveCheckpointYaw);
                    echoController?.ResetState();
                    entity?.ResetToHome();
                }
            }
            else if (_captureStage == 1)
            {
                ScreenFadeAlpha = 1f;
                if (_phaseTimer >= config.captureHoldSeconds)
                {
                    _captureStage = 2;
                    _phaseTimer = 0f;
                }
            }
            else
            {
                float t = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.05f, config.captureFadeInSeconds));
                ScreenFadeAlpha = 1f - t;
                if (t >= 1f)
                {
                    ScreenFadeAlpha = 0f;
                    player?.SetControlEnabled(true);
                    SetPhase(GamePhase.Playing);
                    OnToastMessage?.Invoke($"{LivesRemaining} {(LivesRemaining == 1 ? "LIFE" : "LIVES")} REMAINING");
                }
            }
        }

        private void SetPhase(GamePhase next)
        {
            Phase = next;
            OnPhaseChanged?.Invoke(next);
        }

        private static AudioClip CreateCheckpointChime()
        {
            const int sr = 16000;
            int len = (int)(sr * 0.9f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 4.2f) * Mathf.Clamp01(t * 24f);
                float tone = Mathf.Sin(t * Mathf.PI * 2f * 392f) * 0.5f + Mathf.Sin(t * Mathf.PI * 2f * 587.3f) * 0.3f;
                data[i] = tone * env * 0.5f;
            }
            AudioClip clip = AudioClip.Create("CheckpointChime", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCaptureSting()
        {
            const int sr = 16000;
            int len = (int)(sr * 0.75f);
            float[] data = new float[len];
            var rng = new System.Random(612);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 3.8f);
                float sub = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(92f, 32f, t)) * 0.7f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.85f + n * 0.15f;
                data[i] = Mathf.Clamp((sub + lp * 0.8f) * env, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("CaptureSting", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateOpenAirWind()
        {
            const int sr = 16000;
            int len = sr * 3;
            float[] data = new float[len];
            var rng = new System.Random(719);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float swell = 0.65f + 0.35f * Mathf.Sin(t * Mathf.PI * 2f / 3f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.96f + n * 0.04f;
                data[i] = Mathf.Clamp(lp * 2.4f * swell, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("OpenAirWind", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
