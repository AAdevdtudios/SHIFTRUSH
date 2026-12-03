using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShiftRush.UI
{
    /// <summary>Draws a paper-button focus rule and lets the menu own submit across input devices.</summary>
    public class PrintMenuButton : Button
    {
        Outline border;
        Color resting, focus;

        public void RefreshInk(Color ink, Color accent)
        {
            if (border == null) border = gameObject.AddComponent<Outline>();
            resting = ink;
            focus = accent;
            RefreshBorder(EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject);
            var tint = colors;
            tint.highlightedColor = new Color(.9f, .84f, .79f);
            tint.selectedColor = Color.white;
            tint.pressedColor = new Color(.76f, .68f, .64f);
            colors = tint;
        }

        void RefreshBorder(bool selected)
        {
            if (border == null) return;
            border.effectColor = selected ? focus : resting;
            border.effectDistance = Vector2.one * (selected ? 4f : 2f);
            border.useGraphicAlpha = false;
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            RefreshBorder(true);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            base.OnDeselect(eventData);
            RefreshBorder(false);
        }

        public override void OnSubmit(BaseEventData eventData) { }
    }
}
