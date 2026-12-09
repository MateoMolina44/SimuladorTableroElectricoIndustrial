using System;
using Tablero.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction.Tasks
{
    /// <summary>
    /// HUD de la actividad (UI Toolkit): seguimiento arriba a la izquierda (paso numerado con sus mini-pasos y la
    /// pista), el brief del problema y el resumen al terminar.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GuidePanel : MonoBehaviour
    {
        [SerializeField] private TaskRunner _runner;
        [SerializeField] private TableCamera _camera;

        /// <summary>Volver al menú (lo asigna MainMenu).</summary>
        public Action BackToMenu;
        public Action Retry;

        private VisualElement _panel, _minis, _help, _next;
        private Label _number, _stepTitle, _error, _explain, _tip, _nextNumber, _nextTitle, _currentMini;
        private Button _hintButton;
        private VisualElement _modal;
        private int _shownStep = -2;
        private int _shownPhase = -1;
        private float _swapAt;
        private string _currentText;
        private bool _hintOpen;
        private Vector3? _lastFocus;
        private float _lastSpan;
        private WireController _wires;

        private void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;

            _panel = new VisualElement { name = "track" };

            var block = Block(out _number, out var body);
            var head = new VisualElement();
            head.AddToClassList("track-head");
            _stepTitle = new Label { name = "track-title" };
            _hintButton = new Button(ToggleHint) { name = "track-hint", tooltip = "Pista" };
            _hintButton.Add(new IconElement(HudIcon.Bulb));
            head.Add(_stepTitle);
            head.Add(_hintButton);
            body.Add(head);
            _minis = new VisualElement { name = "track-minis" };
            body.Add(_minis);
            _error = new Label { name = "track-error" };
            body.Add(_error);
            _help = new VisualElement { name = "track-help" };
            _explain = new Label { name = "track-explain" };
            _tip = new Label { name = "track-tip" };
            _help.Add(_explain);
            _help.Add(_tip);
            body.Add(_help);
            _panel.Add(block);

            _next = Block(out _nextNumber, out var nextBody);
            _next.AddToClassList("track-block--next");
            _nextTitle = new Label { name = "track-next" };
            nextBody.Add(_nextTitle);
            _panel.Add(_next);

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

        private static VisualElement Block(out Label number, out VisualElement body)
        {
            var block = new VisualElement();
            block.AddToClassList("track-block");
            number = new Label();
            number.AddToClassList("track-number");
            body = new VisualElement();
            body.AddToClassList("track-body");
            block.Add(number);
            block.Add(body);
            return block;
        }

        /// <summary>Muestra la tarjeta del problema. Al empezar, el botón arranca los pasos.</summary>
        public void ShowProblem(bool first)
        {
            var task = _runner.Task;
            if (task == null) return;
            _modal.Clear();
            var previews = FindFirstObjectByType<CatalogPanel>()?.GetComponent<CatalogPreviews>();
            var card = first
                ? TaskBrief.Build(task, previews, () => BackToMenu?.Invoke(), Begin)
                : TaskBrief.Build(task, previews, () => _modal.style.display = DisplayStyle.None, null);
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
            SetHelp(false);
            FocusTarget();
        }

        private void Update()
        {
            if (_panel == null || _runner.Task == null || !_runner.Started || _runner.Completed) return;
            int i = _runner.CurrentIndex;
            var step = _runner.Current;
            if (step == null) return;

            if (i != _shownStep) Refresh(i);
            else if (_swapAt > 0f && Time.unscaledTime >= _swapAt) Render(i);

            if (_currentMini != null && step.Progress != null && _swapAt <= 0f)
            {
                var (done, total) = step.Progress(_runner.Context);
                _currentMini.text = total > 1 ? $"{_currentText}  ({done}/{total})" : _currentText;
            }

            bool hasFocus = Desired(out Vector3 fp, out float fs);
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

        /// <summary>Cambió el mini-paso. Si además se completó el paso grande, se lo muestra tildado un momento.</summary>
        private void Refresh(int index)
        {
            _shownStep = index;
            var steps = _runner.Task.Steps;
            Phase(index, out int number, out _, out _, out _);
            if (_shownPhase > 0 && number == _shownPhase + 1)
            {
                foreach (var mini in _minis.Children()) Mark(mini, true);
                _currentMini = null;
                _swapAt = Time.unscaledTime + 1.1f;
                return;
            }
            Render(index);
        }

        private void Render(int index)
        {
            _swapAt = 0f;
            var steps = _runner.Task.Steps;
            Phase(index, out int number, out int first, out int end, out int total);
            _shownPhase = number;
            _number.text = number.ToString();
            _stepTitle.text = steps[first].Phase;
            _explain.text = steps[index].Explain;
            _tip.text = steps[index].Hint ?? "";
            _tip.style.display = string.IsNullOrEmpty(steps[index].Hint) ? DisplayStyle.None : DisplayStyle.Flex;

            _minis.Clear();
            _currentMini = null;
            for (int k = first; k < end; k++)
            {
                var row = new VisualElement();
                row.AddToClassList("mini");
                var box = new VisualElement();
                box.AddToClassList("mini-box");
                var label = new Label(Short(steps[k]));
                label.AddToClassList("mini-text");
                row.Add(box);
                row.Add(label);
                if (k < index) Mark(row, true);
                if (k == index)
                {
                    row.AddToClassList("mini--current");
                    _currentMini = label;
                    _currentText = label.text;
                }
                _minis.Add(row);
            }

            _next.style.display = number < total ? DisplayStyle.Flex : DisplayStyle.None;
            if (number < total)
            {
                _nextNumber.text = (number + 1).ToString();
                _nextTitle.text = steps[end].Phase;
            }
        }

        /// <summary>Tilda y tacha un mini-paso.</summary>
        private static void Mark(VisualElement row, bool done)
        {
            if (!done || row.ClassListContains("mini--done")) return;
            row.RemoveFromClassList("mini--current");
            row.AddToClassList("mini--done");
            row.Q(className: "mini-box").Add(new IconElement(HudIcon.Check));
            var label = row.Q<Label>(className: "mini-text");
            label.text = $"<s>{label.text}</s>";
        }

        /// <summary>Paso grande al que pertenece un mini-paso: su número (desde 1), su rango y cuántos hay.</summary>
        private void Phase(int index, out int number, out int first, out int end, out int total)
        {
            var steps = _runner.Task.Steps;
            number = 0; first = 0; end = steps.Count; total = 0;
            for (int k = 0; k < steps.Count; k++)
            {
                if (k > 0 && steps[k].Phase == steps[k - 1].Phase) continue;
                total++;
                if (k <= index) { number = total; first = k; }
                else if (end == steps.Count) end = k;
            }
        }

        private static string Short(TaskStep step)
        {
            // El nombre del paso grande ya dice si es potencia o comando.
            string t = step.Title.Replace("Potencia: ", "").Replace("Comando: ", "");
            return char.ToUpper(t[0]) + t.Substring(1);
        }

        private void ToggleHint()
        {
            bool open = _help.style.display == DisplayStyle.None;
            SetHelp(open);
            if (!open) return;
            _runner.HintsUsed++;
            FocusTarget();
        }

        private void SetHelp(bool open)
        {
            _help.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            _hintButton.EnableInClassList("track-hint--open", open);
        }

        /// <summary>El tutorial mantiene la vista general mientras explica.</summary>
        public bool HoldFocus { get; set; }

        private void FocusTarget()
        {
            if (HoldFocus) { _lastFocus = null; return; }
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
