using System.Collections;
using System.Linq;
using Tablero.Board;
using Tablero.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Menú principal (UI Toolkit) superpuesto a la escena: sandbox + 3 escenarios de examen.
    /// Elegir un modo recarga la escena y lo arma; F1 vuelve al menú.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        /// <summary>Escenario a armar después de recargar. Null = mostrar el menú.</summary>
        public static string Pending;
        public static Scenario Current { get; private set; }

        [SerializeField] private ComponentFactory _factory;
        [SerializeField] private WireController _wires;
        [SerializeField] private BoardSimulation _board;
        [SerializeField] private HybridCameraController _camera;
        [SerializeField] private StyleSheet _styleSheet;

        private VisualElement _overlay;
        private Label _banner;

        private void OnEnable()
        {
            if (_camera == null) _camera = FindFirstObjectByType<HybridCameraController>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (_styleSheet != null) root.styleSheets.Add(_styleSheet);
            root.AddToClassList("tb-root");

            _banner = new Label { name = "scenario-banner", pickingMode = PickingMode.Ignore };
            _banner.AddToClassList("tb-panel");
            root.Add(_banner);

            _overlay = new VisualElement { name = "menu-overlay" };
            var card = new VisualElement { name = "menu-card" };
            card.AddToClassList("tb-panel");
            card.Add(new Label("Simulador de tablero eléctrico industrial") { name = "menu-title" });
            card.Add(new Label("Elegí un modo. F1 vuelve a este menú en cualquier momento.") { name = "menu-subtitle" });
            foreach (var s in Scenarios.All)
            {
                var b = new Button(() => Choose(s.Id));
                b.AddToClassList("menu-option");
                b.Add(new Label(s.Title) { name = "option-title" });
                b.Add(new Label(s.Description) { name = "option-desc" });
                card.Add(b);
            }
            var quit = new Button(Application.Quit) { text = "Salir" };
            quit.AddToClassList("menu-quit");
            card.Add(quit);
            _overlay.Add(card);
            root.Add(_overlay);
        }

        private IEnumerator Start()
        {
            if (Pending == null)
            {
                ShowMenu(true);
                yield break;
            }
            ShowMenu(false);
            Current = Scenarios.Find(Pending);
            Pending = null;
            SessionLogger.JobId = Current.Id.ToUpperInvariant();
            yield return null; // BoardSimulation.Start monta las borneras fijas

            if (Current.Build != null)
            {
                var ctx = new ScenarioContext
                {
                    Factory = _factory,
                    Wires = _wires,
                    Board = _board,
                    Rails = FindObjectsByType<DinRail>(FindObjectsSortMode.None).OrderBy(r => r.name).ToArray(),
                };
                Current.Build(ctx);
            }
            _banner.text = $"{Current.Title}\n{Current.Goal}";
            _banner.style.display = DisplayStyle.Flex;
            var focus = FindFirstObjectByType<FocusTarget>();
            if (_camera != null && focus != null) _camera.EnterFocus(focus);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame && _overlay.style.display != DisplayStyle.Flex)
            {
                Pending = null;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        public void Choose(string id)
        {
            Pending = id;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void ShowMenu(bool show)
        {
            _overlay.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _banner.style.display = DisplayStyle.None;
            if (_camera != null) _camera.enabled = !show;
            if (show)
            {
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
            }
        }
    }
}
