using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>Indica si el puntero está sobre un elemento de UI Toolkit, para no interactuar con la escena a través de la UI.</summary>
    public static class UiPointerGate
    {
        public static bool IsOverUi(UIDocument document)
        {
            if (document == null || document.rootVisualElement?.panel == null || Mouse.current == null) return false;
            Vector2 screen = Mouse.current.position.ReadValue();
            var panel = document.rootVisualElement.panel;
            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            var picked = panel.Pick(panelPos);
            return picked != null && picked != document.rootVisualElement;
        }
    }
}
