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
            card.Add(new Label("Elegí una actividad") { name = "menu-title" });
            // Sin barra visible: se baja con la rueda para llegar a la última dificultad.
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "menu-scroll" };
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            var groups = new System.Collections.Generic.List<(VisualElement body, Button head)>();
            foreach (var group in TaskLibrary.All.GroupBy(t => t.Difficulty))
            {
                var head = new Button { name = "menu-group" };
                var body = new VisualElement { name = "menu-group-body" };
                string title = TaskDefinition.DifficultyName(group.Key);
                groups.Add((body, head));
                foreach (var t in group) body.Add(ActivityCard(t));
                head.clicked += () =>
                {
                    bool open = body.style.display == DisplayStyle.None;
                    foreach (var (b2, h2) in groups) { b2.style.display = DisplayStyle.None; h2.text = "▸  " + (string)h2.userData; }
                    if (open) { body.style.display = DisplayStyle.Flex; head.text = "▾  " + title; }
                };
                head.userData = title;
                head.text = "▸  " + title;
                body.style.display = DisplayStyle.None;
                scroll.Add(head);
                scroll.Add(body);
            }
            card.Add(scroll);
            var back = new Button(() => { card.style.display = DisplayStyle.None; home.style.display = DisplayStyle.Flex; }) { text = "Volver" };
            back.AddToClassList("menu-quit");
            card.Add(back);
            _overlay.Add(card);
            root.Add(_overlay);
        }

        /// <summary>Brief de la actividad sobre la cinemática del menú; Empezar recarga la escena y arranca los pasos.</summary>
        private void ShowBrief(TaskDefinition task)
        {
            var list = _overlay.Q("menu-card");
            list.style.display = DisplayStyle.None;
            VisualElement brief = null;
            brief = TaskBrief.Build(task, _catalog.GetComponent<CatalogPreviews>(),
                () => { brief.RemoveFromHierarchy(); list.style.display = DisplayStyle.Flex; },
                () => { _presented = true; Choose(task.Id); });
            _overlay.Add(brief);
        }

        /// <summary>Tarjeta de una actividad: foto del tablero armado, título, explicación e ícono con el adelanto del problema.</summary>
        private VisualElement ActivityCard(TaskDefinition task)
        {
            var card = new Button(() => ShowBrief(task));
            card.AddToClassList("activity");
            var photo = new VisualElement { pickingMode = PickingMode.Ignore };
            photo.AddToClassList("activity-photo");
            var tex = Resources.Load<Texture2D>("TaskThumbs/" + task.Id);
            if (tex != null) photo.style.backgroundImage = tex;
            card.Add(photo);
            card.Add(new Label(task.Title) { name = "activity-title", pickingMode = PickingMode.Ignore });
            card.Add(new Label(task.Summary) { name = "activity-summary", pickingMode = PickingMode.Ignore });

            var preview = Preview(task);
            preview.style.display = DisplayStyle.None;
            var info = new Button { name = "activity-info" };
            info.clicked += () => preview.style.display = preview.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
            info.Add(new IconElement(HudIcon.Info));
            card.Add(preview);
            card.Add(info);
            return card;
        }

        /// <summary>Adelanto resumido: la situación, qué se va a armar y qué se aprende.</summary>
        private static VisualElement Preview(TaskDefinition task)
        {
            var box = new VisualElement { name = "activity-preview", pickingMode = PickingMode.Ignore };
            box.Add(new Label("ADELANTO") { name = "preview-heading" });
            string first = task.Problem.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries)[0];
            box.Add(new Label(first) { name = "preview-text" });
            int parts = task.Parts.Sum(p => p.count);
            var stats = new VisualElement { name = "preview-stats" };
            foreach (var stat in new[] { $"{task.Steps.Count} pasos", $"{parts} piezas" })
                stats.Add(new Label(stat) { name = "preview-chip" });
            box.Add(stats);
            return box;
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
                () => Choose(id), () => Choose(null), ShowTutorial,
                task != null ? () => _guide.ShowProblem(false) : (System.Action)null);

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
