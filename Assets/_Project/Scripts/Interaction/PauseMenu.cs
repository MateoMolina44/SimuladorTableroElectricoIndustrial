using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Menú de opciones (Escape). Pausa la simulación. Si hay un cable o una pieza en la mano, Escape primero los suelta.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        private UIDocument _ui;
        private VisualElement _overlay;
        private Button _screen, _quality;
        private WireController _wires;
        private PlacementController _placement;
        private bool _busy;

        public bool IsOpen => _overlay != null && _overlay.style.display == DisplayStyle.Flex;

        public void Init(UIDocument ui, PlacementController placement, Action restart, Action mainMenu, Action tutorial,
            Action problem = null)
        {
            _ui = ui;
            _placement = placement;
            _wires = FindFirstObjectByType<WireController>();

            _overlay = new VisualElement { name = "pause-overlay" };
            var card = new VisualElement { name = "pause-card" };
            card.Add(new Label("Opciones") { name = "tutorial-title" });
            card.Add(Item("Continuar", () => Show(false)));
            if (problem != null) card.Add(Item("Ver el problema", () => { Show(false); problem(); }));
            card.Add(Item("Ver tutorial", () => { Show(false); tutorial(); }));
            _screen = Item("", () => { Screen.fullScreen = !Screen.fullScreen; Labels(!Screen.fullScreen); });
            card.Add(_screen);
            _quality = Item("", () =>
            {
                QualitySettings.SetQualityLevel((QualitySettings.GetQualityLevel() + 1) % QualitySettings.names.Length, true);
                Labels(Screen.fullScreen);
            });
            card.Add(_quality);
            card.Add(Item("Reiniciar tarea", () => { Show(false); restart(); }));
            card.Add(Item("Menú principal", () => { Show(false); mainMenu(); }));
            card.Add(Item("Salir del juego", Application.Quit));
            _overlay.Add(card);
            _overlay.style.display = DisplayStyle.None;
            _ui.rootVisualElement.Add(_overlay);
        }

        private static Button Item(string text, Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("menu-button");
            return b;
        }

        private void Labels(bool fullScreen)
        {
            _screen.text = "Pantalla completa: " + (fullScreen ? "Sí" : "No");
            _quality.text = "Calidad gráfica: " + QualitySettings.names[QualitySettings.GetQualityLevel()];
        }

        public void Show(bool open)
        {
            _overlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            Time.timeScale = open ? 0f : 1f;
            if (!open) return;
            Labels(Screen.fullScreen);
            _overlay.BringToFront();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (_overlay == null || kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (IsOpen) Show(false);
            else if (!_busy) Show(true);
        }

        private void LateUpdate() =>
            _busy = (_wires != null && _wires.First != null) || (_placement != null && _placement.Carried != null);

        private void OnDestroy() => Time.timeScale = 1f;
    }
}
