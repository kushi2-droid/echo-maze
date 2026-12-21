using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EchoMaze
{
    /// <summary>
    /// Simple press/hold/release pointer bridge for mobile D-Pad and touch buttons.
    /// Supports simultaneous multi-touch (e.g. walk with left thumb, look with right thumb)
    /// and crisp visual highlight feedback on press.
    /// </summary>
    public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private Image targetImage;
        [SerializeField] private Color idleColor = new Color(0.12f, 0.20f, 0.23f, 0.78f);
        [SerializeField] private Color pressedColor = new Color(0.32f, 0.64f, 0.68f, 0.94f);

        public bool IsHeld { get; private set; }
        public event Action<bool> OnHeldChanged;

        private void Awake()
        {
            if (targetImage == null) targetImage = GetComponent<Image>();
            ApplyColor(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsHeld)
            {
                IsHeld = true;
                ApplyColor(true);
                OnHeldChanged?.Invoke(true);
            }
        }

        public void OnPointerUp(PointerEventData eventData) => Release();
        public void OnPointerExit(PointerEventData eventData) => Release();

        private void OnDisable() => Release();

        private void Release()
        {
            if (IsHeld)
            {
                IsHeld = false;
                ApplyColor(false);
                OnHeldChanged?.Invoke(false);
            }
        }

        private void ApplyColor(bool held)
        {
            if (targetImage != null)
            {
                targetImage.color = held ? pressedColor : idleColor;
            }
        }
    }
}
