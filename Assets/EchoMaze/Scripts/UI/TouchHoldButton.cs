using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace EchoMaze
{
    /// <summary>
    /// Simple press/hold/release pointer bridge for mobile D-Pad and touch buttons.
    /// Supports simultaneous multi-touch (e.g. walk with left thumb, look with right thumb).
    /// </summary>
    public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsHeld { get; private set; }
        public event Action<bool> OnHeldChanged;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsHeld)
            {
                IsHeld = true;
                OnHeldChanged?.Invoke(true);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Release();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Release();
        }

        private void OnDisable()
        {
            Release();
        }

        private void Release()
        {
            if (IsHeld)
            {
                IsHeld = false;
                OnHeldChanged?.Invoke(false);
            }
        }
    }
}
