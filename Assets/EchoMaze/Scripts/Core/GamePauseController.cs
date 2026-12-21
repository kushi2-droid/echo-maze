using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoMaze
{
    /// <summary>
    /// Manages pause state via Time.timeScale so echo, cooldown, and AI freeze cleanly when paused.
    /// Also handles WebGL pointer-lock safety (skips locking if blocked so WrongDocumentError never spams).
    /// </summary>
    public class GamePauseController : MonoBehaviour
    {
        public static GamePauseController Instance { get; private set; }
        public static bool IsPaused { get; private set; }
        public static bool IsGameplayActive { get; private set; } = true;
        public static bool SuppressPointerLock { get; set; }

        public event Action<bool> OnPauseChanged;

        [SerializeField] private bool manageCursor = true;
        [SerializeField] private bool startInGameplay = true;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int EchoMaze_IsPointerLockBlocked();
#endif

        public static bool IsPointerLockBlocked()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return EchoMaze_IsPointerLockBlocked() != 0;
#else
            return false;
#endif
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
#endif
            IsGameplayActive = startInGameplay;
            SetPaused(false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                IsPaused = false;
                IsGameplayActive = true;
                Time.timeScale = 1f;
            }
        }

        private void Update()
        {
            if (!IsGameplayActive)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
            {
                TogglePause();
                return;
            }

            // On WebGL, browsers may release pointer lock after Esc or tab switch.
            // Clicking the canvas while unpaused re-locks only if pointer lock is supported/allowed
            // and NOT suppressed by active mobile/touch controls.
            if (!IsPaused && manageCursor && !SuppressPointerLock && !IsPointerLockBlocked() && Cursor.lockState != CursorLockMode.Locked)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    TryLockCursor();
                }
            }
        }

        public void SetGameplayActive(bool active)
        {
            IsGameplayActive = active;
            if (!active)
            {
                Time.timeScale = 1f;
                IsPaused = false;
                ReleaseCursor();
            }
            else
            {
                SetPaused(false);
            }
        }

        public void TogglePause()
        {
            if (!IsGameplayActive)
            {
                return;
            }
            SetPaused(!IsPaused);
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;

            if (manageCursor)
            {
                if (paused || !IsGameplayActive)
                {
                    ReleaseCursor();
                }
                else
                {
                    TryLockCursor();
                }
            }

            OnPauseChanged?.Invoke(paused);
        }

        public void TryLockCursor()
        {
            if (SuppressPointerLock || IsPointerLockBlocked())
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#elif !UNITY_WEBGL
            Application.Quit();
#endif
        }
    }
}
