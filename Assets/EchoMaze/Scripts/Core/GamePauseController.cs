using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoMaze
{
    /// <summary>
    /// Manages pause state via Time.timeScale so echo and cooldown freeze cleanly when paused.
    /// </summary>
    public class GamePauseController : MonoBehaviour
    {
        public static GamePauseController Instance { get; private set; }
        public static bool IsPaused { get; private set; }

        public event Action<bool> OnPauseChanged;

        [SerializeField] private bool manageCursor = true;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
#if UNITY_WEBGL && !UNITY_EDITOR
            // Let the browser requestAnimationFrame loop drive frame pacing on WebGL.
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
#endif
            SetPaused(false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                IsPaused = false;
                Time.timeScale = 1f;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
            {
                TogglePause();
                return;
            }

            // On WebGL, browsers may release pointer lock on Escape without pausing or after tab switch;
            // clicking inside the canvas while unpaused re-locks the cursor smoothly.
            if (!IsPaused && manageCursor && Cursor.lockState != CursorLockMode.Locked)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        public void TogglePause()
        {
            SetPaused(!IsPaused);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;

            if (manageCursor)
            {
                Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = paused;
            }

            OnPauseChanged?.Invoke(paused);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
