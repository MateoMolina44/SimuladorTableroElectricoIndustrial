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
            var select = new VisualElement { name = "menu-select", pickingMode = PickingMode.Ignore };
            home.Add(MenuButton("Jugar", () => { home.style.display = DisplayStyle.None; select.style.display = DisplayStyle.Flex; }));
            home.Add(MenuButton("Tablero libre", () => Choose(TaskLibrary.SandboxId)));
            home.Add(MenuButton("Salir", Application.Quit));
            // Atribución de los modelos 3D de terceros (ver CREDITS.md).
            home.Add(new Label("Modelos 3D: Mathieu Godard y cncelectric (CC BY 4.0), utgard225 (Sketchfab)") { name = "menu-credits" });
            _overlay.Add(home);

            BuildSelection(select, () => { select.style.display = DisplayStyle.None; home.style.display = DisplayStyle.Flex; });
            select.style.display = DisplayStyle.None;
            _overlay.Add(select);
            root.Add(_overlay);
        }

        private const float ListWidth = 704f, CardHeight = 260f;
        private VisualElement _aside;
        private string _asideTask;

        /// <summary>
        /// Selector: una fila por dificultad, siempre desplegadas, con las actividades una al lado de la otra. Sin
        /// barra: se baja con la rueda. El adelanto de una actividad aparece a la derecha, fuera del panel.
        /// </summary>
        private void BuildSelection(VisualElement select, System.Action back)
        {
            var panel = new VisualElement { name = "menu-card" };
            panel.AddToClassList("tb-panel");

            var head = new VisualElement { name = "menu-head" };
            head.Add(new Label("Elegí una actividad") { name = "menu-title" });
            var arrow = new Button(() => { HideAside(); back(); }) { tooltip = "Volver" };
            arrow.AddToClassList("back-arrow");
            arrow.Add(new IconElement(HudIcon.Back));
            head.Add(arrow);
            panel.Add(head);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "menu-scroll" };
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.mouseWheelScrollSize = 600f;
            foreach (var group in TaskLibrary.All.GroupBy(t => t.Difficulty))
            {
                var tasks = group.ToList();
                var heading = new Label(TaskDefinition.DifficultyName(group.Key));
                heading.AddToClassList("menu-difficulty");
                scroll.Add(heading);
                var row = new Accordion(ListWidth, CardHeight, tasks.Select(ActivityCard).ToList(), i => ShowBrief(tasks[i]));
                row.Opened += _ => HideAside();
                scroll.Add(row);
            }
            panel.Add(scroll);
            select.Add(panel);

            _aside = new VisualElement { name = "menu-aside" };
            _aside.AddToClassList("tb-panel");
            select.Add(_aside);
            HideAside();
        }

        /// <summary>Tarjeta: foto del tablero armado, título arriba, explicación abajo e ícono del adelanto.</summary>
        private Accordion.Item ActivityCard(TaskDefinition task)
        {
            var photo = new VisualElement();
            photo.AddToClassList("activity-photo");
            var tex = Resources.Load<Texture2D>("TaskThumbs/" + task.Id);
            if (tex != null) photo.style.backgroundImage = tex;
            // Degradado sin bordes para que el texto se lea sobre las zonas claras de la foto.
            var background = new VisualElement();
            background.AddToClassList("activity-background");
            var shade = new VisualElement { pickingMode = PickingMode.Ignore };
            shade.AddToClassList("activity-shade");
            shade.style.backgroundImage = Shade();
            background.Add(photo);
            background.Add(shade);

            var content = new VisualElement();
            var title = new Label(task.Title) { pickingMode = PickingMode.Ignore };
            title.AddToClassList("activity-title");
            var summary = new Label(task.Summary) { pickingMode = PickingMode.Ignore };
            summary.AddToClassList("activity-summary");
            content.Add(title);
            content.Add(summary);

            var info = new Button(() => ToggleAside(task)) { tooltip = "De qué se trata" };
            info.AddToClassList("activity-info");
            info.Add(new IconElement(HudIcon.Info));
            return new Accordion.Item { Title = task.Title, Background = background, Content = content, Action = info };
        }

        private static Texture2D _shade;

        /// <summary>Oscurece arriba y abajo, donde van el título y la explicación.</summary>
        private static Texture2D Shade()
        {
            if (_shade != null) return _shade;
            const int h = 128;
            _shade = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f);   // 0 abajo, 1 arriba
                float alpha = Mathf.Max(Mathf.SmoothStep(0.85f, 0f, t / 0.5f), Mathf.SmoothStep(0f, 0.55f, (t - 0.6f) / 0.4f));
                _shade.SetPixel(0, y, new Color(0f, 0f, 0f, alpha));
            }
            _shade.Apply();
            return _shade;
        }

        private void HideAside()
        {
            _asideTask = null;
            if (_aside != null) _aside.style.visibility = Visibility.Hidden;
        }

        /// <summary>Adelanto: la situación y los pasos por los que se va a pasar.</summary>
        private void ToggleAside(TaskDefinition task)
        {
            if (_asideTask == task.Id) { HideAside(); return; }
            _asideTask = task.Id;
            _aside.Clear();
            _aside.Add(new Label(task.Title) { name = "aside-title" });
            string situation = task.Problem.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries)[0];
            _aside.Add(new Label(situation) { name = "aside-text" });
            var phases = task.Steps.Select(s => s.Phase).Where((p, i) => i == 0 || task.Steps[i - 1].Phase != p).ToList();
            for (int i = 0; i < phases.Count; i++)
            {
                var line = new VisualElement();
                line.AddToClassList("aside-step");
                var number = new Label((i + 1).ToString());
                number.AddToClassList("aside-number");
                var name = new Label(phases[i]);
                name.AddToClassList("aside-name");
                line.Add(number);
                line.Add(name);
                _aside.Add(line);
            }
            _aside.style.visibility = Visibility.Visible;
        }

        /// <summary>Brief de la actividad sobre la cinemática del menú; Empezar recarga la escena y arranca los pasos.</summary>
        private void ShowBrief(TaskDefinition task)
        {
            var select = _overlay.Q("menu-select");
            HideAside();
            select.style.display = DisplayStyle.None;
            VisualElement brief = null;
            brief = TaskBrief.Build(task,
                () => { brief.RemoveFromHierarchy(); select.style.display = DisplayStyle.Flex; },
                () => { _presented = true; Choose(task.Id); });
            _overlay.Add(brief);
        }

        private static Button MenuButton(string text, System.Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("menu-button");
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
