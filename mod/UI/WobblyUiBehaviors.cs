using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WobblyLifeDecrypted.UI
{
    /// <summary>
    /// Adds Wobbly Life's native hover halo, playful cartoon press bounce,
    /// and FMOD hover/click audio to a uGUI Button.
    /// </summary>
    internal sealed class WobblyButtonFx : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerClickHandler
    {
        private Image _image;
        private Sprite _normalSprite;
        private Sprite _hoverSprite;
        private Button _button;
        private bool _isHovered;
        private bool _isForcedActive;

        public void Configure(Image image, Sprite normalSprite, Sprite hoverSprite)
        {
            _image = image;
            _normalSprite = normalSprite;
            _hoverSprite = hoverSprite;
            _button = GetComponent<Button>();
            ApplyVisual();
        }

        public void SetForcedActive(bool active)
        {
            _isForcedActive = active;
            ApplyVisual();
        }

        public void SetSprites(Sprite normalSprite, Sprite hoverSprite)
        {
            _normalSprite = normalSprite;
            _hoverSprite = hoverSprite;
            ApplyVisual();
        }

        private void OnDisable()
        {
            _isHovered = false;
            transform.localScale = Vector3.one;
            ApplyVisual();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable) return;
            _isHovered = true;
            ApplyVisual();
            WobblyTheme.PlayHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            transform.localScale = Vector3.one;
            ApplyVisual();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable) return;
            transform.localScale = new Vector3(0.97f, 0.95f, 1f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            transform.localScale = Vector3.one;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_button != null && !_button.interactable) return;
            WobblyTheme.PlayClick();
        }

        public void ApplyVisual()
        {
            if (_image == null) return;
            bool interactable = _button == null || _button.interactable;
            _image.sprite = (_isForcedActive || (_isHovered && interactable)) ? _hoverSprite : _normalSprite;
            _image.color = interactable ? Color.white : new Color(0.72f, 0.72f, 0.72f, 0.78f);
        }
    }

    /// <summary>
    /// Allows dragging the main Archipelago window by its header bar, clamped inside the canvas.
    /// </summary>
    internal sealed class WobblyWindowDragger : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        private RectTransform _targetWindow;
        private RectTransform _canvasRect;
        private Vector2 _pointerOffset;

        public void Configure(RectTransform targetWindow, RectTransform canvasRect)
        {
            _targetWindow = targetWindow;
            _canvasRect = canvasRect;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_targetWindow == null || _canvasRect == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect, eventData.position, eventData.pressEventCamera, out var localPointer))
            {
                _pointerOffset = _targetWindow.anchoredPosition - localPointer;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_targetWindow == null || _canvasRect == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _canvasRect, eventData.position, eventData.pressEventCamera, out var localPointer))
            {
                Vector2 next = localPointer + _pointerOffset;
                Vector2 canvasSize = _canvasRect.rect.size;
                Vector2 winSize = _targetWindow.rect.size;
                float halfW = Mathf.Max(0f, (canvasSize.x - winSize.x) * 0.5f);
                float halfH = Mathf.Max(0f, (canvasSize.y - winSize.y) * 0.5f);
                next.x = Mathf.Clamp(next.x, -halfW, halfW);
                next.y = Mathf.Clamp(next.y, -halfH, halfH);
                _targetWindow.anchoredPosition = next;
            }
        }
    }
}
