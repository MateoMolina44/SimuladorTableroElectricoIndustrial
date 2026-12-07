using System;
using Tablero.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction.Tasks
{
    /// <summary>
    /// HUD de la guía (UI Toolkit): tarjeta del problema al empezar, paso actual con explicación, error y pista,
    /// lista de pasos y resumen al terminar.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GuidePanel : MonoBehaviour
    {
        [SerializeField] private TaskRunner _runner;
        [SerializeField] private TableCamera _camera;

        /// <summary>Volver al menú (lo asigna MainMenu).</summary>
        public Action BackToMenu;
        public Action Retry;

        private VisualElement _panel;
        private Label _chip, _title, _progressText, _stepTitle, _explain, _error, _hint;
        private VisualElement _progressFill;
        private Button _hintButton, _showButton;
        private ScrollView _list;
        private VisualElement _modal;
        private int _shownStep = -2;
        private bool _hintOpen;
        private Vector3? _lastFocus;
        private float _lastSpan;
        private WireController _wires;

        private void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;

            _panel = new VisualElement { name = "guide" };
            _panel.AddToClassList("tb-panel");
            var header = new VisualElement { name = "guide-header" };
            _chip = new Label { name = "guide-chip" };
            _title = new Label { name = "guide-title" };
            header.Add(_chip);
            header.Add(_title);
            _panel.Add(header);

            var bar = new VisualElement { name = "guide-bar" };
            _progressFill = new VisualElement { name = "guide-bar-fill" };
            bar.Add(_progressFill);
            _panel.Add(bar);
            _progressText = new Label { name = "guide-progress" };
            _panel.Add(_progressText);

            _stepTitle = new Label { name = "guide-step" };
            _explain = new Label { name = "guide-explain" };
            _error = new Label { name = "guide-error" };
            _hint = new Label { name = "guide-hint" };
            _panel.Add(_stepTitle);
            _explain.style.display = DisplayStyle.None;
            _panel.Add(_explain);
            _panel.Add(_error);
            _panel.Add(_hint);

            var buttons = new VisualElement { name = "guide-buttons" };
            _hintButton = GuideButton("Pista", ToggleHint);
            _showButton = GuideButton("Mostrar", FocusTarget);
            buttons.Add(GuideButton("¿Por qué?", () =>
                _explain.style.display = _explain.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None));
            buttons.Add(_hintButton);
            buttons.Add(_showButton);
            buttons.Add(GuideButton("Problema", () => ShowProblem(false)));
            _panel.Add(buttons);

            _list = new ScrollView { name = "guide-list" };
            _panel.Add(_list);

            _panel.style.display = DisplayStyle.None;
            root.Add(_panel);

            _modal = new VisualElement { name = "guide-modal" };
            _modal.style.display = DisplayStyle.None;
            root.Add(_modal);

            _runner.StepChanged += OnStepChanged;
            _runner.Finished += ShowSummary;
        }

        private void OnDestroy()
        {
            if (_runner == null) return;
            _runner.StepChanged -= OnStepChanged;
            _runner.Finished -= ShowSummary;
        }

        private static Button GuideButton(string text, Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("guide-button");
            return b;
        }

        /// <summary>Muestra la tarjeta del problema. Al empezar, el botón arranca los pasos.</summary>
        public void ShowProblem(bool first)
        {
            var task = _runner.Task;
            if (task == null) return;
            _modal.Clear();
            var card = new ScrollView(ScrollViewMode.Vertical) { name = "guide-card" };
            card.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            card.AddToClassList("tb-panel");
            card.Add(new Label($"{TaskDefinition.DifficultyName(task.Difficulty)}") { name = "card-chip" });
            card.Add(new Label(task.Title) { name = "card-title" });
            card.Add(new Label(task.Problem) { name = "card-text" });
            if (task.Concepts.Count > 0)
            {
                card.Add(new Label("Lo que vas a aprender") { name = "card-subtitle" });
                foreach (var (term, meaning) in task.Concepts)
                {
                    var row = new VisualElement();
                    row.AddToClassList("card-concept");
                    row.Add(new Label(term) { name = "concept-term" });
                    row.Add(new Label(meaning) { name = "concept-text" });
                    card.Add(row);
                }
            }
            var buttons = new VisualElement { name = "card-buttons" };
            if (first)
            {
                buttons.Add(CardButton("Volver al menú", () => BackToMenu?.Invoke(), false));
                buttons.Add(CardButton("Empezar", Begin, true));
            }
            else
            {
                buttons.Add(CardButton("Cerrar", () => _modal.style.display = DisplayStyle.None, true));
            }
            card.Add(buttons);
            _modal.Add(card);
            _modal.style.display = DisplayStyle.Flex;
        }

        /// <summary>Cierra la tarjeta del problema y arranca los pasos.</summary>
        public void Begin()
        {
            _modal.style.display = DisplayStyle.None;
            _panel.style.display = DisplayStyle.Flex;
            _runner.StartSteps();
        }

        private void ShowSummary()
        {
            // Tablero terminado: se tapan las canaletas.
            Tablero.Board.CableDucts.Active?.SetCovers(true);
            _modal.Clear();
            var card = new VisualElement { name = "guide-card" };
            card.AddToClassList("tb-panel");
            card.Add(new Label("¡Tarea completada!") { name = "card-title" });
            card.Add(new Label(_runner.Task.Title) { name = "card-subtitle" });
            int min = Mathf.FloorToInt(_runner.ElapsedS / 60f), sec = Mathf.FloorToInt(_runner.ElapsedS % 60f);
            card.Add(new Label(
                $"Tiempo: {min} min {sec:00} s\n" +
                $"Pistas usadas: {_runner.HintsUsed}\n" +
                $"Correcciones de cables: {_runner.Mistakes}\n" +
                $"Disparos de protecciones: {_runner.Trips}") { name = "card-text" });
            var buttons = new VisualElement { name = "card-buttons" };
            buttons.Add(CardButton("Seguir en el tablero", () => _modal.style.display = DisplayStyle.None, false));
            buttons.Add(CardButton("Repetir", () => Retry?.Invoke(), false));
            buttons.Add(CardButton("Menú de tareas", () => BackToMenu?.Invoke(), true));
            card.Add(buttons);
            _modal.Add(card);
            _modal.style.display = DisplayStyle.Flex;
            _panel.style.display = DisplayStyle.None;
        }

        private static Button CardButton(string text, Action onClick, bool primary)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("card-button");
            if (primary) b.AddToClassList("card-button--primary");
            return b;
        }

        private void OnStepChanged(int index)
        {
            _hintOpen = false;
            FocusTarget();
        }

        private void Update()
        {
            if (_panel == null || _runner.Task == null || !_runner.Started || _runner.Completed) return;
            var task = _runner.Task;
            int i = _runner.CurrentIndex;
            var step = _runner.Current;
            if (step == null) return;

            if (i != _shownStep)
            {
                _shownStep = i;
                _chip.text = TaskDefinition.DifficultyName(task.Difficulty);
                _title.text = task.Title;
                _progressText.text = $"Paso {i + 1} de {task.Steps.Count}";
                _progressFill.style.width = Length.Percent(100f * i / task.Steps.Count);
                _stepTitle.text = step.Title;
                _explain.text = step.Explain;
                _explain.style.display = DisplayStyle.None;
                _hint.text = step.Hint ?? "";
                _hintButton.SetEnabled(!string.IsNullOrEmpty(step.Hint));
                RebuildList();
            }
            _hint.style.display = _hintOpen && !string.IsNullOrEmpty(step.Hint) ? DisplayStyle.Flex : DisplayStyle.None;
            bool hasFocus = Desired(out Vector3 fp, out float fs);
            _showButton.SetEnabled(hasFocus || _runner.CurrentTarget?.Focus != null);
            // Mientras se lleva un cable (o recién conectado) manda el control de cables; al volver, re-enfocar.
            if (!hasFocus) _lastFocus = null;
            // Zoom automático: cuando el objetivo cambia (paso nuevo, siguiente cable, o se agarró la punta del cable).
            if (hasFocus && (_lastFocus == null || Vector3.Distance(fp, _lastFocus.Value) > 0.03f
                             || Mathf.Abs(fs - _lastSpan) > 0.05f))
                FocusTarget();
            string err = _runner.CurrentError;
            _error.text = err ?? "";
            _error.style.display = string.IsNullOrEmpty(err) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void ToggleHint()
        {
            if (!_hintOpen) _runner.HintsUsed++;
            _hintOpen = !_hintOpen;
        }

        /// <summary>Lista corta: el paso anterior, el actual y los próximos.</summary>
        private void RebuildList()
        {
            _list.Clear();
            var steps = _runner.Task.Steps;
            int current = _runner.CurrentIndex;
            for (int k = Mathf.Max(0, current - 1); k < Mathf.Min(steps.Count, current + 7); k++)
            {
                string mark = k < current ? "✓" : k == current ? "▶" : "·";
                var l = new Label($"{mark}  {steps[k].Title}");
                l.AddToClassList("guide-list-item");
                if (k < current) l.AddToClassList("guide-list-item--done");
                if (k == current) l.AddToClassList("guide-list-item--current");
                _list.Add(l);
            }
        }

        private void FocusTarget()
        {
            if (!Desired(out Vector3 p, out float span)) return;
            _lastFocus = p;
            _lastSpan = span;
            if (_camera != null) _camera.FocusOn(p, span);
        }

        /// <summary>
        /// Dónde mirar. En un cable: primero de cerca el borne de origen; cuando ya se lo tomó, más lejos para ver
        /// el borne de destino y el camino por la canaleta.
        /// </summary>
        private bool Desired(out Vector3 point, out float span)
        {
            point = default;
            span = 0f;
            var t = _runner.CurrentTarget;
            if (t == null) return false;
            if (t.WireFrom != null && t.WireTo != null)
            {
                if (_wires == null) _wires = FindFirstObjectByType<WireController>();
                Vector3 a = t.WireFrom.transform.position, b = t.WireTo.transform.position;
                // El cable lo maneja WireController (alejar al tomarlo, acercar al receptor, alejar al conectar).
                if (_wires != null && (_wires.First != null || Time.time - _wires.LastConnectedAt < 1.2f)) return false;
                point = a;          // acercar al emisor
                span = 0.3f;
                return true;
            }
            if (t.Focus == null) return false;
            point = t.Focus.Value;
            span = t.FocusSpan;
            return true;
        }
    }
}
