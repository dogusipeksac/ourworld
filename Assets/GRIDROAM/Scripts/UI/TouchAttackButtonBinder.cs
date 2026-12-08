using OurWorld.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Binds the On-Foot / Sports primary action touch button ("Vur" / "Şut" / "Smaç")
    /// to InputHub with full multi-touch press-and-hold support (instant tap + hold-to-charge release).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class TouchAttackButtonBinder : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float ReferenceDpi = 326f;
        private int _activePointerId = int.MinValue;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_activePointerId != int.MinValue) return;
            _activePointerId = eventData.pointerId;
            if (InputHub.Instance != null)
            {
                InputHub.Instance.SetTouchAttackHeld(true);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            if (InputHub.Instance != null)
            {
                float dpi = Screen.dpi > 10f ? Screen.dpi : ReferenceDpi;
                float dpiScale = Mathf.Clamp(ReferenceDpi / dpi, 0.55f, 1.45f);
                InputHub.Instance.AddTouchLookDelta(eventData.delta * dpiScale);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _activePointerId) return;
            Release();
        }

        private void OnDisable()
        {
            Release();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) Release();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) Release();
        }

        private void Release()
        {
            if (_activePointerId == int.MinValue) return;
            _activePointerId = int.MinValue;
            if (InputHub.Instance != null)
            {
                InputHub.Instance.SetTouchAttackHeld(false);
            }
        }
    }
}
