using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

namespace EchoMaze
{
    /// <summary>
    /// Comfortable mobile/tablet controls overlay:
    ///   - Bottom-left D-Pad (multi-touch Up/Down/Left/Right with diagonal support)
    ///   - Bottom-right tappable Flash/Echo countdown ring button (triggers EchoController.TryClap)
    ///   - Compact Run / Crouch toggles + contextual Airlock Open button
    ///   - Top-right Pause button (II)
    /// Auto-enables on touch/mobile devices and can be toggled from the Pause Menu at any time.
    /// </summary>
    public class MobileControlsUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private EchoController echoController;
        [SerializeField] private GamePauseController pauseController;
        [SerializeField] private MazeGeneratorRuntime mazeGenerator;
        [SerializeField] private GameSessionManager session;

        [Header("Containers")]
        [SerializeField] private GameObject dpadGroup;
        [SerializeField] private GameObject touchActionGroup;
        [SerializeField] private RectTransform echoRingRect;
        [SerializeField] private RectTransform livesRect;
        [SerializeField] private GameObject pauseCornerButton;
        [SerializeField] private GameObject desktopHintText;
        [SerializeField] private Text pauseToggleLabel;
        [SerializeField] private CanvasScaler canvasScaler;

        [Header("D-Pad Buttons")]
        [SerializeField] private TouchHoldButton upBtn;
        [SerializeField] private TouchHoldButton downBtn;
        [SerializeField] private TouchHoldButton leftBtn;
        [SerializeField] private TouchHoldButton rightBtn;

        [Header("Action Visuals")]
        [SerializeField] private Image sprintBtnImage;
        [SerializeField] private Image crouchBtnImage;
        [SerializeField] private GameObject openAirlockBtn;

        [SerializeField] private Color idleBtnColor = new Color(0.10f, 0.16f, 0.18f, 0.62f);
        [SerializeField] private Color activeBtnColor = new Color(0.32f, 0.62f, 0.66f, 0.85f);

        public bool ControlsEnabled { get; private set; }
        public bool SprintToggled { get; private set; }
        public bool CrouchToggled { get; private set; }

        private int _lastW = -1;
        private int _lastH = -1;
        private Rect _lastSafe;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int EchoMaze_IsTouchDevice();
#endif

        public void Configure(
            PlayerController pCtrl,
            EchoController echo,
            GamePauseController pause,
            MazeGeneratorRuntime maze,
            GameSessionManager sessionMgr,
            GameObject dpad,
            GameObject actionGrp,
            RectTransform ringRect,
            RectTransform livesContainer,
            GameObject pauseBtn,
            GameObject desktopHint,
            Text pauseToggleTxt,
            CanvasScaler scaler,
            TouchHoldButton up,
            TouchHoldButton down,
            TouchHoldButton left,
            TouchHoldButton right,
            Image sprintImg,
            Image crouchImg,
            GameObject openBtn)
        {
            player = pCtrl;
            echoController = echo;
            pauseController = pause;
            mazeGenerator = maze;
            session = sessionMgr;
            dpadGroup = dpad;
            touchActionGroup = actionGrp;
            echoRingRect = ringRect;
            livesRect = livesContainer;
            pauseCornerButton = pauseBtn;
            desktopHintText = desktopHint;
            pauseToggleLabel = pauseToggleTxt;
            canvasScaler = scaler;
            upBtn = up;
            downBtn = down;
            leftBtn = left;
            rightBtn = right;
            sprintBtnImage = sprintImg;
            crouchBtnImage = crouchImg;
            openAirlockBtn = openBtn;
        }

        private void Start()
        {
            bool detectTouch = Application.isMobilePlatform || Input.touchSupported;

#if UNITY_WEBGL && !UNITY_EDITOR
            detectTouch = detectTouch || (EchoMaze_IsTouchDevice() != 0);
#endif
            // Also show comfortably on narrow portrait/phone-sized windows
            if (Screen.width < 920 || Screen.height > Screen.width)
            {
                detectTouch = true;
            }

            ApplyResponsiveLayout(true);
            SetControlsEnabled(detectTouch);
        }

        public void ApplyResponsiveLayout(bool force = false)
        {
            int w = Mathf.Max(1, Screen.width);
            int h = Mathf.Max(1, Screen.height);
            Rect safe = Screen.safeArea;
            if (!force && w == _lastW && h == _lastH && safe == _lastSafe)
            {
                return;
            }
            _lastW = w;
            _lastH = h;
            _lastSafe = safe;

            bool portrait = h > w;
            if (canvasScaler != null)
            {
                canvasScaler.referenceResolution = portrait ? new Vector2(720f, 1280f) : new Vector2(1280f, 720f);
                canvasScaler.matchWidthOrHeight = portrait ? 0f : 0.65f;
            }

            // Convert safe-area pixel margins into canvas units
            float scaleFactor = 1f;
            if (canvasScaler != null)
            {
                float rw = canvasScaler.referenceResolution.x;
                float rh = canvasScaler.referenceResolution.y;
                float m = canvasScaler.matchWidthOrHeight;
                scaleFactor = Mathf.Pow(w / rw, 1f - m) * Mathf.Pow(h / rh, m);
            }
            if (scaleFactor < 0.001f) scaleFactor = 1f;

            float safeLeft = Mathf.Max(0f, safe.xMin) / scaleFactor;
            float safeRight = Mathf.Max(0f, w - safe.xMax) / scaleFactor;
            float safeBottom = Mathf.Max(0f, safe.yMin) / scaleFactor;
            float safeTop = Mathf.Max(0f, h - safe.yMax) / scaleFactor;

            float padX = portrait ? 24f : 32f;
            float padBottom = (portrait ? 48f : 32f) + safeBottom;
            float padTop = (portrait ? 34f : 26f) + safeTop;

            float logicalW = w / scaleFactor;
            // Ensure D-Pad + Flash ring + comfortable gap never clip or overlap on narrow phones
            float clusterScale = portrait
                ? Mathf.Clamp((logicalW - padX * 2f - 64f) / 480f, 0.72f, 1.0f)
                : Mathf.Clamp((logicalW - padX * 2f - 120f) / 640f, 0.80f, 1.0f);

            if (dpadGroup != null)
            {
                RectTransform rt = dpadGroup.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0f, 0f);
                    rt.anchorMax = new Vector2(0f, 0f);
                    rt.pivot = new Vector2(0f, 0f);
                    rt.localScale = Vector3.one * clusterScale;
                    rt.anchoredPosition = new Vector2(padX + safeLeft, padBottom);
                }
            }

            if (echoRingRect != null)
            {
                echoRingRect.anchorMin = new Vector2(1f, 0f);
                echoRingRect.anchorMax = new Vector2(1f, 0f);
                echoRingRect.pivot = new Vector2(1f, 0f);
                echoRingRect.localScale = Vector3.one * clusterScale;
                echoRingRect.anchoredPosition = new Vector2(-(padX + safeRight), padBottom);
            }

            if (touchActionGroup != null)
            {
                RectTransform rt = touchActionGroup.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(1f, 0f);
                    rt.anchorMax = new Vector2(1f, 0f);
                    rt.pivot = new Vector2(1f, 0f);
                    rt.localScale = Vector3.one * clusterScale;
                    rt.anchoredPosition = new Vector2(-(padX + safeRight), padBottom + 168f * clusterScale);
                }
            }

            if (pauseCornerButton != null)
            {
                RectTransform rt = pauseCornerButton.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchoredPosition = new Vector2(-(padX + safeRight), -padTop);
                }
            }

            if (livesRect != null)
            {
                livesRect.anchoredPosition = new Vector2(padX + safeLeft, -padTop - 8f);
            }
        }

        public void SetControlsEnabled(bool enabled)
        {
            ControlsEnabled = enabled;
            // Prevent pointer lock while touch HUD is active so first taps always hit D-Pad / Flash / Pause.
            GamePauseController.SuppressPointerLock = enabled;
            if (enabled)
            {
                pauseController?.ReleaseCursor();
            }

            if (dpadGroup != null) dpadGroup.SetActive(enabled);
            if (touchActionGroup != null) touchActionGroup.SetActive(enabled);
            if (pauseCornerButton != null) pauseCornerButton.SetActive(enabled);
            if (desktopHintText != null) desktopHintText.SetActive(!enabled);
            if (pauseToggleLabel != null)
            {
                pauseToggleLabel.text = enabled ? "TOUCH UI: ON" : "TOUCH UI: OFF";
            }

            if (echoController != null && dpadGroup != null)
            {
                // Keep hint label aligned with input method
                EchoCooldownHUD hud = GetComponent<EchoCooldownHUD>();
                if (hud != null) hud.SetTouchMode(enabled);
            }

            if (!enabled)
            {
                SprintToggled = false;
                CrouchToggled = false;
                player?.SetVirtualMove(Vector2.zero);
                player?.SetVirtualSprint(false);
                player?.SetVirtualCrouch(false);
            }
        }

        public void ToggleControlsEnabled()
        {
            SetControlsEnabled(!ControlsEnabled);
        }

        private void Update()
        {
            ApplyResponsiveLayout(false);

            if (player == null) return;

            if (ControlsEnabled && !GamePauseController.IsPaused && (session == null || session.Phase == GamePhase.Playing))
            {
                float x = 0f;
                float y = 0f;
                if (rightBtn != null && rightBtn.IsHeld) x += 1f;
                if (leftBtn != null && leftBtn.IsHeld) x -= 1f;
                if (upBtn != null && upBtn.IsHeld) y += 1f;
                if (downBtn != null && downBtn.IsHeld) y -= 1f;
                player.SetVirtualMove(new Vector2(x, y));
                player.SetVirtualSprint(SprintToggled);
                player.SetVirtualCrouch(CrouchToggled);
            }
            else if (ControlsEnabled)
            {
                player.SetVirtualMove(Vector2.zero);
            }

            if (sprintBtnImage != null) sprintBtnImage.color = SprintToggled ? activeBtnColor : idleBtnColor;
            if (crouchBtnImage != null) crouchBtnImage.color = CrouchToggled ? activeBtnColor : idleBtnColor;

            if (openAirlockBtn != null)
            {
                var airlock = mazeGenerator != null ? mazeGenerator.ActiveAirlock : null;
                bool showOpen = ControlsEnabled && airlock != null && airlock.PlayerInInteractRange && !GamePauseController.IsPaused && (session == null || session.Phase == GamePhase.Playing);
                openAirlockBtn.SetActive(showOpen);
            }
        }

        public void OnFlashClicked()
        {
            echoController?.TryClap();
        }

        public void OnToggleSprint()
        {
            SprintToggled = !SprintToggled;
            if (SprintToggled) CrouchToggled = false;
        }

        public void OnToggleCrouch()
        {
            CrouchToggled = !CrouchToggled;
            if (CrouchToggled) SprintToggled = false;
        }

        public void OnOpenAirlockClicked()
        {
            var airlock = mazeGenerator != null ? mazeGenerator.ActiveAirlock : null;
            airlock?.TryInteract();
        }

        public void OnPauseClicked()
        {
            pauseController?.TogglePause();
        }
    }
}
