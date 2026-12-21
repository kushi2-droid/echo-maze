using UnityEngine;

namespace EchoMaze
{
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private GamePauseController pauseController;
        [SerializeField] private GameObject quitButton;

        public void Configure(GameObject targetPanel, GamePauseController controller, GameObject quitBtn = null)
        {
            panel = targetPanel;
            pauseController = controller;
            quitButton = quitBtn;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (quitButton != null)
            {
                quitButton.SetActive(false);
            }
#endif
            if (panel != null)
            {
                panel.SetActive(GamePauseController.IsPaused);
            }
        }

        private void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (quitButton != null)
            {
                quitButton.SetActive(false);
            }
#endif
        }

        private void OnEnable()
        {
            if (pauseController != null)
            {
                pauseController.OnPauseChanged += HandlePauseChanged;
            }
            if (panel != null)
            {
                panel.SetActive(GamePauseController.IsPaused);
            }
        }

        private void OnDisable()
        {
            if (pauseController != null)
            {
                pauseController.OnPauseChanged -= HandlePauseChanged;
            }
        }

        private void HandlePauseChanged(bool paused)
        {
            if (panel != null)
            {
                panel.SetActive(paused);
            }
        }

        public void OnResumeClicked()
        {
            pauseController?.SetPaused(false);
        }

        public void OnQuitClicked()
        {
            pauseController?.QuitGame();
        }
    }
}
