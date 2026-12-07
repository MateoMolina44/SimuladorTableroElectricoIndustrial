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

        private VisualElement _overlay, _fade;
        private static bool _presented;
        private static bool _tutorialSeen;   // el tutorial aparece solo la primera vez que se juega

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (_styleSheet != null) root.styleSheets.Add(_styleSheet);
            root.AddToClassList("tb-root");

            // Fundido entre las vistas del fondo.
            _fade = new VisualElement { name = "menu-fade", pickingMode = PickingMode.Ignore };
            root.Add(_fade);

            _overlay = new VisualElement { name = "menu-overlay" };

            var home = new VisualElement { name = "menu-home" };
            home.Add(new Label("TABLERO") { name = "menu-brand" });
            home.Add(new Label("Simulador de tablero eléctrico industrial") { name = "menu-subtitle" });
            var card = new VisualElement { name = "menu-card" };
            home.Add(MenuButton("Jugar", () => { home.style.display = DisplayStyle.None; card.style.display = DisplayStyle.Flex; }));
            home.Add(MenuButton("Tablero libre", () => Choose(TaskLibrary.SandboxId)));
            home.Add(MenuButton("Salir", Application.Quit));
            _overlay.Add(home);

            card.AddToClassList("tb-panel");
            card.style.display = DisplayStyle.None;
            card.Add(new Label("Elegí un problema") { name = "menu-title" });
            card.Add(new Label("Cada tarea te guía paso a paso y explica el porqué. " +
                               "No hace falta saber de electricidad para empezar por las básicas.") { name = "menu-subtitle" });
            var scroll = new ScrollView { name = "menu-scroll" };
            foreach (var group in TaskLibrary.All.GroupBy(t => t.Difficulty))
            {
                scroll.Add(new Label(TaskDefinition.DifficultyName(group.Key)) { name = "menu-group" });
                foreach (var t in group) scroll.Add(Option(t.Title, t.Summary, () => Present(t, card)));
            }
            card.Add(scroll);
            var back = new Button(() => { card.style.display = DisplayStyle.None; home.style.display = DisplayStyle.Flex; }) { text = "Volver" };
            back.AddToClassList("menu-quit");
            card.Add(back);
            _overlay.Add(card);
            root.Add(_overlay);
        }

        /// <summary>Presentación de la tarea, sin salir del menú: por detrás sigue la cinemática de armado.</summary>
        private void Present(TaskDefinition task, VisualElement list)
        {
            list.style.display = DisplayStyle.None;
            var card = TaskCard.Build(task, _catalog.GetComponent<CatalogPreviews>());
            var buttons = new VisualElement { name = "card-buttons" };
            var back = new Button(() => { card.RemoveFromHierarchy(); list.style.display = DisplayStyle.Flex; }) { text = "Volver" };
            back.AddToClassList("card-button");
            var start = new Button(() => { _presented = true; Choose(task.Id); }) { text = "Empezar" };
            start.AddToClassList("card-button");
            start.AddToClassList("card-button--primary");
            buttons.Add(back);
            buttons.Add(start);
            card.Add(buttons);
            _overlay.Add(card);
        }

        private static Button MenuButton(string text, System.Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("menu-button");
            return b;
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
                if (_camera != null) gameObject.AddComponent<MenuShowcase>().Init(_camera, _runner, _fade);
                yield break;
            }
            _overlay.style.display = DisplayStyle.None;
            _fade.style.display = DisplayStyle.None;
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
                if (_presented) _guide.Begin();     // ya se presentó en el menú
                else _guide.ShowProblem(true);
                _presented = false;
            }
            else
            {
                _catalog.SetParametersVisible(true);
                _catalog.ShowNeededParts();
            }
            if (_camera != null) _camera.Overview(true);

            gameObject.AddComponent<PauseMenu>().Init(_catalog.GetComponent<UIDocument>(), _placement,
                () => Choose(id), () => Choose(null), ShowTutorial);

            if (_tutorialSeen) yield break;
            // Al empezar a jugar (después de la tarjeta del problema) se explica la interfaz.
            while (task != null && !_runner.Started) yield return null;
            ShowTutorial();
        }

        private void ShowTutorial()
        {
            _tutorialSeen = true;
            if (GetComponent<Tutorial>() == null)
                gameObject.AddComponent<Tutorial>().Init(_catalog.GetComponent<UIDocument>(), _catalog);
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
