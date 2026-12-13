using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Subtle, responsive tactile feedback for uGUI Buttons:
    /// - Hover: gentle 1.02x lift, subtle surface brightening, optional chevron slide & rim highlight.
    /// - Press: crisp 0.95x tap compression and highlight.
    /// - Disabled: dims cleanly to 40% alpha.
    /// Uses unscaled time so menu and modal animations stay silky-smooth while paused.
    /// </summary>
    public class UiButtonFeedback : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Graphic targetGraphic;
        [SerializeField] private float hoverScale = 1.02f;
        [SerializeField] private float pressedScale = 0.95f;

        private Color _baseColor = Color.white;
        private Color _lastAppliedColor = Color.white;
        private bool _colorCached;
        private bool _isHovered;
        private bool _isPressed;

        private RectTransform _slideTarget;
        private Vector2 _slideBaseAnchoredPos;
        private float _slideHoverOffsetX;
        private Graphic _rimGraphic;
        private Color _rimBaseColor;
        private Color _rimHoverColor;
        private bool _hasRimFeedback;

        public void Configure(Button btn, Graphic graphic)
        {
            button = btn;
            targetGraphic = graphic;
            if (targetGraphic != null)
            {
                _baseColor = targetGraphic.color;
                _lastAppliedColor = _baseColor;
                _colorCached = true;
            }
        }

        public void SetBaseColor(Color c)
        {
            _baseColor = c;
            _lastAppliedColor = c;
            _colorCached = true;
            if (targetGraphic != null) targetGraphic.color = c;
        }

        public void SetHoverScale(float hover, float pressed = 0.96f)
        {
            hoverScale = hover;
            pressedScale = pressed;
        }

        public void ConfigureHoverAccent(
            RectTransform slideTarget,
            float slidePx = 4f,
            Graphic rimGraphic = null,
            Color? rimHoverColor = null)
        {
            _slideTarget = slideTarget;
            if (_slideTarget != null)
            {
                _slideBaseAnchoredPos = _slideTarget.anchoredPosition;
            }
            _slideHoverOffsetX = slidePx;

            _rimGraphic = rimGraphic;
            if (_rimGraphic != null && rimHoverColor.HasValue)
            {
                _rimBaseColor = _rimGraphic.color;
                _rimHoverColor = rimHoverColor.Value;
                _hasRimFeedback = true;
            }
            else
            {
                _hasRimFeedback = false;
            }
        }

        public void UpdateRimBaseColor(Color newBaseColor)
        {
            if (_rimGraphic != null)
            {
                _rimBaseColor = newBaseColor;
            }
        }

        private void Awake()
        {
            if (button == null) button = GetComponent<Button>();
            if (targetGraphic == null) targetGraphic = GetComponent<Graphic>();
            if (targetGraphic != null && !_colorCached)
            {
                _baseColor = targetGraphic.color;
                _lastAppliedColor = _baseColor;
                _colorCached = true;
            }
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isPressed = false;
            transform.localScale = Vector3.one;
            if (_slideTarget != null)
            {
                _slideTarget.anchoredPosition = _slideBaseAnchoredPos;
            }
            if (_hasRimFeedback && _rimGraphic != null)
            {
                _rimGraphic.color = _rimBaseColor;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (button != null && !button.interactable) return;
            _isHovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (button != null && !button.interactable) return;
            _isPressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            bool interactable = button == null || button.interactable;
            if (!interactable)
            {
                _isHovered = false;
                _isPressed = false;
            }

            float blend = 1f - Mathf.Exp(-18f * dt);

            float targetS = _isPressed ? pressedScale : (_isHovered ? hoverScale : 1f);
            float nextS = Mathf.Lerp(transform.localScale.x, targetS, blend);
            transform.localScale = new Vector3(nextS, nextS, 1f);

            if (targetGraphic != null && _colorCached)
            {
                // If an external UI script (such as a tab switcher) updated targetGraphic.color,
                // adopt that new color as the button's base color instead of overwriting it back!
                Color cur = targetGraphic.color;
                if (Mathf.Abs(cur.r - _lastAppliedColor.r) > 0.005f ||
                    Mathf.Abs(cur.g - _lastAppliedColor.g) > 0.005f ||
                    Mathf.Abs(cur.b - _lastAppliedColor.b) > 0.005f ||
                    Mathf.Abs(cur.a - _lastAppliedColor.a) > 0.005f)
                {
                    _baseColor = cur;
                    _lastAppliedColor = cur;
                }

                Color desired = _baseColor;
                if (!interactable)
                {
                    desired.a = _baseColor.a * 0.40f;
                }
                else if (_isPressed)
                {
                    desired = Color.Lerp(_baseColor, Color.white, 0.15f);
                    desired.a = Mathf.Min(1f, _baseColor.a + 0.10f);
                }
                else if (_isHovered)
                {
                    desired = Color.Lerp(_baseColor, Color.white, 0.075f);
                    desired.a = Mathf.Min(1f, _baseColor.a + 0.06f);
                }

                Color nextCol = Color.Lerp(targetGraphic.color, desired, blend);
                targetGraphic.color = nextCol;
                _lastAppliedColor = nextCol;
            }

            if (_slideTarget != null)
            {
                float targetX = (_isHovered && !_isPressed) ? (_slideBaseAnchoredPos.x + _slideHoverOffsetX) : _slideBaseAnchoredPos.x;
                Vector2 cur = _slideTarget.anchoredPosition;
                cur.x = Mathf.Lerp(cur.x, targetX, blend);
                _slideTarget.anchoredPosition = cur;
            }

            if (_hasRimFeedback && _rimGraphic != null)
            {
                Color desiredRim = (_isHovered || _isPressed) ? _rimHoverColor : _rimBaseColor;
                _rimGraphic.color = Color.Lerp(_rimGraphic.color, desiredRim, blend);
            }
        }
    }
}
