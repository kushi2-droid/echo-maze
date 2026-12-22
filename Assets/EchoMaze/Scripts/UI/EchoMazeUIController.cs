using UnityEngine;
using UnityEngine.UI;

namespace EchoMaze
{
    /// <summary>
    /// Unified UI controller managing Main Menu, Gameplay HUD (echo ring, lives pips,
    /// airlock prompt, toast notifications), Pause overlay, Game Over, Victory, and screen fade veil.
    /// Zero fake or placeholder buttons — every control maps directly to live systems.
    /// </summary>
    public class EchoMazeUIController : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private GameSessionManager session;
        [SerializeField] private GamePauseController pauseController;
        [SerializeField] private MazeGeneratorRuntime mazeGenerator;

        [Header("Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject pauseQuitButton;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private Image fadeVeil;

        [Header("HUD Elements")]
        [SerializeField] private Image[] lifePips;
        [SerializeField] private Text promptText;
        [SerializeField] private Text toastText;

        [Header("Menu / End Screen Text")]
        [SerializeField] private Text menuSeedText;
        [SerializeField] private Text menuLightText;
        [SerializeField] private Text pauseLightText;
        [SerializeField] private Image easyDiffImage;
        [SerializeField] private Image mediumDiffImage;
        [SerializeField] private Image hardDiffImage;
        [SerializeField] private Text gameOverStatsText;
        [SerializeField] private Text victoryStatsText;

        [Header("Colors")]
        [SerializeField] private Color lifeActiveColor = new Color(0.55f, 0.80f, 0.84f, 0.95f);
        [SerializeField] private Color lifeLostColor = new Color(0.16f, 0.22f, 0.24f, 0.45f);
        [SerializeField] private Color diffSelectedColor = new Color(0.28f, 0.56f, 0.60f, 0.95f);
        [SerializeField] private Color diffUnselectedColor = new Color(0.09f, 0.14f, 0.16f, 0.90f);

        private float _toastTimer;

        public void Configure(
            GameSessionManager sessionMgr,
            GamePauseController pauseCtrl,
            MazeGeneratorRuntime maze,
            GameObject menuObj,
            GameObject hudObj,
            GameObject pauseObj,
            GameObject pauseQuitObj,
            GameObject goObj,
            GameObject vicObj,
            Image fade,
            Image[] pips,
            Text prompt,
            Text toast,
            Text menuSeed,
            Text menuLight,
            Text pauseLight,
            Image easyImg,
            Image mediumImg,
            Image hardImg,
            Text goStats,
            Text vicStats)
        {
            session = sessionMgr;
            pauseController = pauseCtrl;
            mazeGenerator = maze;
            mainMenuPanel = menuObj;
            hudRoot = hudObj;
            pausePanel = pauseObj;
            pauseQuitButton = pauseQuitObj;
            gameOverPanel = goObj;
            victoryPanel = vicObj;
            fadeVeil = fade;
            lifePips = pips;
            promptText = prompt;
            toastText = toast;
            menuSeedText = menuSeed;
            menuLightText = menuLight;
            pauseLightText = pauseLight;
            easyDiffImage = easyImg;
            mediumDiffImage = mediumImg;
            hardDiffImage = hardImg;
            gameOverStatsText = goStats;
            victoryStatsText = vicStats;
        }

        private void OnEnable()
        {
            if (session != null)
            {
                session.OnPhaseChanged += HandlePhaseChanged;
                session.OnDifficultyChanged += UpdateDifficultyVisuals;
                session.OnScreenLightChanged += UpdateScreenLightVisuals;
                session.OnLivesChanged += UpdateLivesPips;
                session.OnToastMessage += ShowToast;
            }
            if (pauseController != null)
            {
                pauseController.OnPauseChanged += HandlePauseChanged;
            }
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.OnPhaseChanged -= HandlePhaseChanged;
                session.OnDifficultyChanged -= UpdateDifficultyVisuals;
                session.OnScreenLightChanged -= UpdateScreenLightVisuals;
                session.OnLivesChanged -= UpdateLivesPips;
                session.OnToastMessage -= ShowToast;
            }
            if (pauseController != null)
            {
                pauseController.OnPauseChanged -= HandlePauseChanged;
            }
        }

        private void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (pauseQuitButton != null) pauseQuitButton.SetActive(false);
#endif
            if (session != null)
            {
                HandlePhaseChanged(session.Phase);
                UpdateDifficultyVisuals(session.SelectedDifficulty);
                UpdateScreenLightVisuals(session.ScreenLightLevel);
                UpdateLivesPips(session.LivesRemaining);
            }
        }

        private void Update()
        {
            if (session == null) return;

            if (fadeVeil != null)
            {
                Color c = session.ScreenFadeColor;
                c.a = session.ScreenFadeAlpha;
                fadeVeil.color = c;
                fadeVeil.gameObject.SetActive(c.a > 0.005f);
            }

            if (_toastTimer > 0f && toastText != null)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f)
                {
                    toastText.gameObject.SetActive(false);
                }
            }

            if (promptText != null)
            {
                var airlock = mazeGenerator != null ? mazeGenerator.ActiveAirlock : null;
                bool showPrompt = session.Phase == GamePhase.Playing && !GamePauseController.IsPaused && airlock != null && airlock.PlayerInInteractRange;
                promptText.gameObject.SetActive(showPrompt);
                if (showPrompt)
                {
                    promptText.text = "[E] OPEN AIRLOCK";
                }
            }
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            SetActive(mainMenuPanel, phase == GamePhase.MainMenu);
            SetActive(hudRoot, phase == GamePhase.Playing || phase == GamePhase.Capturing);
            SetActive(pausePanel, phase == GamePhase.Playing && GamePauseController.IsPaused);
            SetActive(gameOverPanel, phase == GamePhase.GameOver);
            SetActive(victoryPanel, phase == GamePhase.Victory);

            if (menuSeedText != null)
            {
                menuSeedText.text = $"SEED  {session.CurrentSeed}";
            }

            if (phase == GamePhase.GameOver && gameOverStatsText != null)
            {
                gameOverStatsText.text =
                    $"DIFFICULTY       {session.SelectedDifficulty.ToString().ToUpperInvariant()}\n" +
                    $"SURVIVAL TIME    {FormatTime(session.ElapsedTime)}\n" +
                    $"CLAPS USED       {session.ClapsUsed}\n" +
                    $"MAZE SEED        {session.CurrentSeed}";
            }

            if (phase == GamePhase.Victory && victoryStatsText != null)
            {
                victoryStatsText.text =
                    $"DIFFICULTY       {session.SelectedDifficulty.ToString().ToUpperInvariant()}\n" +
                    $"ESCAPE TIME      {FormatTime(session.ElapsedTime)}\n" +
                    $"CLAPS USED       {session.ClapsUsed}\n" +
                    $"LIVES REMAINING  {session.LivesRemaining} / {session.MaxLives}\n" +
                    $"MAZE SEED        {session.CurrentSeed}";
            }
        }

        private void HandlePauseChanged(bool paused)
        {
            if (session != null && session.Phase == GamePhase.Playing)
            {
                SetActive(pausePanel, paused);
            }
        }

        private void UpdateLivesPips(int lives)
        {
            if (lifePips == null) return;
            for (int i = 0; i < lifePips.Length; i++)
            {
                if (lifePips[i] != null)
                {
                    lifePips[i].color = i < lives ? lifeActiveColor : lifeLostColor;
                }
            }
        }

        private void ShowToast(string message)
        {
            if (toastText == null || string.IsNullOrEmpty(message)) return;
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            _toastTimer = 3.2f;
        }

        private void UpdateDifficultyVisuals(DifficultyMode mode)
        {
            if (easyDiffImage != null) easyDiffImage.color = mode == DifficultyMode.Easy ? diffSelectedColor : diffUnselectedColor;
            if (mediumDiffImage != null) mediumDiffImage.color = mode == DifficultyMode.Medium ? diffSelectedColor : diffUnselectedColor;
            if (hardDiffImage != null) hardDiffImage.color = mode == DifficultyMode.Hard ? diffSelectedColor : diffUnselectedColor;
        }

        private void UpdateScreenLightVisuals(float level)
        {
            string label = $"LIGHT  {Mathf.RoundToInt(level * 100f)}%";
            if (menuLightText != null) menuLightText.text = label;
            if (pauseLightText != null) pauseLightText.text = label;
        }

        // Button hooks (wired persistently by EchoMazeFinalBuilder)
        public void OnLightDownClicked() => session?.StepScreenLight(-0.15f);
        public void OnLightUpClicked() => session?.StepScreenLight(0.15f);
        public void OnEasyDifficultyClicked() => session?.SetDifficulty(DifficultyMode.Easy);
        public void OnMediumDifficultyClicked() => session?.SetDifficulty(DifficultyMode.Medium);
        public void OnHardDifficultyClicked() => session?.SetDifficulty(DifficultyMode.Hard);
        public void OnPlayClicked() => session?.StartRun(session.CurrentSeed);
        public void OnNewSeedClicked() => session?.StartNewSeed();
        public void OnRetryClicked() => session?.RetrySameSeed();
        public void OnMainMenuClicked() => session?.EnterMainMenu();
        public void OnResumeClicked() => pauseController?.SetPaused(false);
        public void OnQuitClicked() => pauseController?.QuitGame();

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null) go.SetActive(active);
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }
    }
}
