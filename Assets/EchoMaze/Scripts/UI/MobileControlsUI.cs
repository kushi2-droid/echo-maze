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
        [SerializeField] private GameObject pauseCornerButton;
        [SerializeField] private GameObject desktopHintText;
        [SerializeField] private Text pauseToggleLabel;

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
            GameObject pauseBtn,
            GameObject desktopHint,
            Text pauseToggleTxt,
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
            pauseCornerButton = pauseBtn;
            desktopHintText = desktopHint;
            pauseToggleLabel = pauseToggleTxt;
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

            SetControlsEnabled(detectTouch);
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
