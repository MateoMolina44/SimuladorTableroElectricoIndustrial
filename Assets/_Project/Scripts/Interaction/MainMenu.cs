using System.Collections;
using System.Linq;
using Tablero.Board;
using Tablero.Interaction.Tasks;
using Tablero.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Menú principal (UI Toolkit): tareas agrupadas por dificultad + tablero libre.
    /// Elegir una recarga la escena, carga el problema y muestra su tarjeta. F1 vuelve al menú.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        /// <summary>Tarea a cargar después de recargar. Null = mostrar el menú.</summary>
        public static string Pending;

        [SerializeField] private TaskRunner _runner;
        [SerializeField] private GuidePanel _guide;
        [SerializeField] private CatalogPanel _catalog;
        [SerializeField] private PlacementController _placement;
        [SerializeField] private TableCamera _camera;
        [SerializeField] private StyleSheet _styleSheet;

        private VisualElement _overlay;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (_styleSheet != null) root.styleSheets.Add(_styleSheet);
            root.AddToClassList("tb-root");

            _overlay = new VisualElement { name = "menu-overlay" };
            var card = new VisualElement { name = "menu-card" };
            card.AddToClassList("tb-panel");
            card.Add(new Label("Simulador de tablero eléctrico industrial") { name = "menu-title" });
            card.Add(new Label("Elegí un problema para resolver. Cada tarea te guía paso a paso y explica el porqué. " +
                               "No hace falta saber de electricidad para empezar por las básicas.") { name = "menu-subtitle" });
            var scroll = new ScrollView { name = "menu-scroll" };
            foreach (var group in TaskLibrary.All.GroupBy(t => t.Difficulty))
            {
                scroll.Add(new Label(TaskDefinition.DifficultyName(group.Key)) { name = "menu-group" });
                foreach (var t in group) scroll.Add(Option(t.Title, t.Summary, () => Choose(t.Id)));
            }
            scroll.Add(new Label("Libre") { name = "menu-group" });
            scroll.Add(Option("Tablero libre", "Sin guía: armá lo que quieras con todo el catálogo y ajustá los parámetros.",
                () => Choose(TaskLibrary.SandboxId)));
            card.Add(scroll);
            var quit = new Button(Application.Quit) { text = "Salir" };
            quit.AddToClassList("menu-quit");
            card.Add(quit);
            _overlay.Add(card);
            root.Add(_overlay);
        }

        private static Button Option(string title, string desc, System.Action onClick)
        {
            var b = new Button(onClick);
            b.AddToClassList("menu-option");
            b.Add(new Label(title) { name = "option-title" });
            b.Add(new Label(desc) { name = "option-desc" });
            return b;
        }

        private IEnumerator Start()
        {
            if (_guide != null)
            {
                _guide.BackToMenu = () => Choose(null);
                _guide.Retry = () => Choose(_runner.Task?.Id);
            }
            if (Pending == null)
            {
                _overlay.style.display = DisplayStyle.Flex;
                yield break;
            }
            _overlay.style.display = DisplayStyle.None;
            string id = Pending;
            Pending = null;
            SessionLogger.JobId = id.ToUpperInvariant();
            yield return null; // BoardSimulation.Start monta las borneras fijas; los paneles terminan de armarse

            var rails = FindObjectsByType<DinRail>(FindObjectsSortMode.None).OrderBy(r => r.name).ToArray();
            var task = TaskLibrary.Find(id);
            if (task != null)
            {
                _runner.Load(task, rails);
                FindFirstObjectByType<LoadBay>()?.SetMode(task.Load);
                if (_placement != null)
                {
                    _placement.Suggest = def =>
                    {
                        var t = _runner.CurrentTarget;
                        if (t == null || t.PlaceRail == null || t.PlaceId != def.Id) return null;
                        return (t.PlaceRail, t.PlaceCenter);
                    };
                }
                var wires = FindFirstObjectByType<WireController>();
                if (wires != null) wires.Recommend = _runner.Recommend; if (wires != null) wires.ExpectedReceiver = f => { var t = _runner.CurrentTarget; if (t == null || t.WireFrom == null || t.WireTo == null) return null; return f == t.WireFrom ? t.WireTo : f == t.WireTo ? t.WireFrom : null; };
                _catalog.ShowNeededParts();
                _guide.ShowProblem(true);
            }
            else
            {
                _catalog.SetParametersVisible(true);
                _catalog.ShowNeededParts();
            }
            if (_camera != null) _camera.Overview(true);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame && _overlay.style.display != DisplayStyle.Flex) Choose(null);
        }

        public void Choose(string id)
        {
            Pending = id;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
