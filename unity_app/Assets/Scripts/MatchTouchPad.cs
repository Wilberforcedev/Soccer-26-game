using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FC2026
{
    // The joystick and sprint pad receive independent pointer-up events from
    // the EventSystem. Dragging off the edge should keep the player moving.
    public sealed class MatchTouchPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler
    {
        private MobileInputController input;
        private RectTransform pad;
        private RectTransform thumb;
        private Image sprintButton;
        private Color releasedColor;
        private Color heldColor;

        public void BindStick(MobileInputController controls, RectTransform handle)
        {
            input = controls;
            pad = GetComponent<RectTransform>();
            thumb = handle;
        }

        public void BindSprint(MobileInputController controls, Color activeColor)
        {
            input = controls;
            sprintButton = GetComponent<Image>();
            releasedColor = sprintButton.color;
            heldColor = activeColor;
        }

        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left)
                return;

            if (thumb == null)
                input.BeginSprint(data.pointerId);
            else if (TryOffset(data, out var offset))
                input.BeginStick(data.pointerId, offset);
        }

        public void OnDrag(PointerEventData data)
        {
            if (thumb != null && TryOffset(data, out var offset))
                input.DragStick(data.pointerId, offset);
        }

        public void OnPointerUp(PointerEventData data) => input.ReleasePointer(data.pointerId);

        private float Travel => (pad.rect.width - thumb.rect.width) * 0.5f;

        private bool TryOffset(PointerEventData data, out Vector2 offset)
        {
            offset = Vector2.zero;
            // Travel is the space left for the thumb on either side. A thumb as wide
            // as its pad leaves no distance to turn into an input value.
            if (Travel <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                pad, data.position, data.pressEventCamera, out var local))
                return false;

            offset = (local - pad.rect.center) / Travel;
            return true;
        }

        private void LateUpdate()
        {
            if (thumb != null)
                thumb.anchoredPosition = input.Move * Travel;
            else if (sprintButton != null)
                sprintButton.color = input.SprintHeld ? heldColor : releasedColor;
        }
    }
}
