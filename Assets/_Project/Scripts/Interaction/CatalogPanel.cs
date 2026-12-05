using System.Linq;
using Tablero.Board;
using Tablero.Interaction.Tasks;
using Tablero.Player;
using Tablero.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Panel lateral (UI Toolkit) con el catálogo de piezas y la barra de herramientas.
    /// Visible solo con la cámara enfocada en el tablero.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CatalogPanel : MonoBehaviour
    {
        [SerializeField] private ComponentFactory _factory;
        [SerializeField] private PlacementController _placement;
        [SerializeField] private ToolSelector _tools;
        [SerializeField] private ScrewdriverController _screwdriver;
        [SerializeField] private BoardSimulation _board;
        [SerializeField] private StyleSheet _styleSheet;
        [SerializeField] private TaskRunner _runner;

        private const string FilterNeeded = "Necesarias para la tarea";
        private const string FilterAll = "Todas las piezas";
        private static readonly (string name, ComponentKind[] kinds)[] Categories =
        {
            ("Protección", new[] { ComponentKind.CircuitBreaker, ComponentKind.ResidualDevice, ComponentKind.MotorProtector, ComponentKind.ThermalRelay }),
            ("Maniobra (contactores)", new[] { ComponentKind.Contactor }),
            ("Mando y señalización", new[] { ComponentKind.PushButton, ComponentKind.EmergencyStop, ComponentKind.PilotLight, ComponentKind.Selector }),
            ("Borneras", new[] { ComponentKind.TerminalBlock }),
            ("Variadores", new[] { ComponentKind.FrequencyDrive }),
        };
        private DropdownField _filter;
        private ScrollView _catalogList;
        private bool _paramsVisible;
        private Button _paramsButton;

        private UIDocument _document;
        private VisualElement _catalog;
        private VisualElement _toolbar;
        private Label _hint;
        private Label _focusPrompt;
        private Button _energize;
        private Label _status;
        private VisualElement _params;
        private Label _paramInfo;
        private string _lastTrip;
        private VisualElement _torqueTip;
        private Label _torqueLabel;
        private VisualElement _torqueFill;

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            TableCamera.InputBlocked = () => UiPointerGate.IsOverUi(_document);
            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (_styleSheet != null) root.styleSheets.Add(_styleSheet);
            root.AddToClassList("tb-root");

            _catalog = new VisualElement { name = "catalog" };
            _catalog.AddToClassList("tb-panel");
            _catalog.Add(new Label("Catálogo") { name = "catalog-title" });
            var choices = new System.Collections.Generic.List<string> { FilterNeeded, FilterAll };
            choices.AddRange(Categories.Select(c => c.name));
            _filter = new DropdownField(choices, 1) { name = "catalog-filter" };
            _filter.RegisterValueChangedCallback(_ => RebuildCatalog());
            _catalog.Add(_filter);
            _catalogList = new ScrollView();
            _catalog.Add(_catalogList);
            RebuildCatalog();
            root.Add(_catalog);

            _toolbar = new VisualElement { name = "toolbar" };
            _toolbar.AddToClassList("tb-panel");
            AddToolButton("1  Mano", ToolKind.Hand);
            AddToolButton("2  Destornillador", ToolKind.Screwdriver);
            AddToolButton("3  Cable", ToolKind.Wire);
            AddToolButton("4  Multímetro", ToolKind.Multimeter);
            _paramsButton = new Button(() => { _paramsVisible = !_paramsVisible; }) { text = "Parámetros" };
            _paramsButton.AddToClassList("tb-tool");
            _toolbar.Add(_paramsButton);
            _energize = new Button(() => _board.SetEnergized(!_board.Energized)) { name = "energize" };
            _energize.AddToClassList("tb-tool");
            _toolbar.Add(_energize);
            root.Add(_toolbar);

            _status = new Label { name = "status" };
            _status.AddToClassList("tb-panel");
            root.Add(_status);

            BuildParameterPanel(root);

            _hint = new Label { name = "hint" };
            _hint.AddToClassList("tb-hint");
            root.Add(_hint);

            _focusPrompt = new Label("E  Enfocar tablero") { name = "focus-prompt" };
            _focusPrompt.AddToClassList("tb-hint");
            root.Add(_focusPrompt);

            _torqueTip = new VisualElement { name = "torque-tip", pickingMode = PickingMode.Ignore };
            _torqueTip.AddToClassList("tb-panel");
            _torqueLabel = new Label { pickingMode = PickingMode.Ignore };
            var bar = new VisualElement { name = "torque-bar", pickingMode = PickingMode.Ignore };
            _torqueFill = new VisualElement { name = "torque-fill", pickingMode = PickingMode.Ignore };
            var goodMark = new VisualElement { name = "torque-good", pickingMode = PickingMode.Ignore };
            goodMark.style.left = Length.Percent(ScrewdriverController.GoodMinNm / ScrewdriverController.MaxTorqueNm * 100f);
            bar.Add(_torqueFill);
            bar.Add(goodMark);
            _torqueTip.Add(_torqueLabel);
            _torqueTip.Add(bar);
            root.Add(_torqueTip);

            _board.Tripped += OnTripped;
            _board.EnergizedChanged += OnEnergizedChanged;
            _tools.ToolChanged += OnToolChanged;
            OnToolChanged(_tools.Current);
        }

        /// <summary>Al empezar una tarea: el catálogo muestra solo lo necesario.</summary>
        public void ShowNeededParts()
        {
            if (_filter != null) _filter.index = _runner != null && _runner.Task != null && _runner.Task.Parts.Count > 0 ? 0 : 1;
            RebuildCatalog();
        }

        /// <summary>Sandbox: el panel de parámetros arranca abierto.</summary>
        public void SetParametersVisible(bool visible) => _paramsVisible = visible;

        private void RebuildCatalog()
        {
            if (_catalogList == null) return;
            _catalogList.Clear();
            string f = _filter.value;
            var task = _runner != null ? _runner.Task : null;
            foreach (var def in _factory.Catalog)
            {
                int needed = task != null ? _runner.RequiredCount(def.Id) : 0;
                if (f == FilterNeeded && needed == 0) continue;
                var cat = Categories.FirstOrDefault(c => c.name == f);
                if (cat.kinds != null && !cat.kinds.Contains(def.Kind)) continue;

                var item = new Button(() => _placement.BeginCarry(def)) { tooltip = def.Description };
                item.AddToClassList("tb-item");
                if (needed > 0) item.AddToClassList("tb-item--needed");
                var swatch = new VisualElement();
                swatch.AddToClassList("tb-swatch");
                swatch.style.backgroundColor = def.AccentColor;
                item.Add(swatch);
                var texts = new VisualElement();
                texts.Add(new Label(def.DisplayName) { name = "item-name" });
                texts.Add(new Label(needed > 0 ? $"Necesaria ×{needed} · {def.WidthM * 1000f:0.#} mm" : $"{def.WidthM * 1000f:0.#} mm · ${def.Price:0}") { name = "item-meta" });
                item.Add(texts);
                _catalogList.Add(item);
            }
            if (_catalogList.childCount == 0)
            {
                _catalogList.Add(new Label("Esta tarea no necesita piezas nuevas: el tablero ya está armado.") { name = "item-meta" });
            }
        }

        private void OnDisable()
        {
            if (_tools != null) _tools.ToolChanged -= OnToolChanged;
            if (_board != null) { _board.Tripped -= OnTripped; _board.EnergizedChanged -= OnEnergizedChanged; }
        }

        private void Update()
        {
            var cam = _tools.CameraController;
            bool board = _tools.InBoardView;
            Show(_toolbar, board);
            Show(_hint, board);
            Show(_focusPrompt, false);
            UpdateTorqueTip(board);
            UpdateStatus(board);
            UpdateParameterInfo(board);
        }

        private void UpdateStatus(bool board)
        {
            if (_board == null) return;
            bool on = _board.Energized;
            _energize.text = on ? "Desenergizar" : "Energizar";
            _energize.EnableInClassList("tb-energized", on);
            Show(_status, board && on);
            Show(_catalog, board && !on && _tools.Current == ToolKind.Hand);
            if (!on) return;

            var a = _board.Analysis;
            var r = _board.Result;
            string motor = a.Motor switch
            {
                Tablero.Board.Circuit.MotorState.Forward => "Motor: gira (sentido horario)",
                Tablero.Board.Circuit.MotorState.Reversed => "Motor: gira AL REVÉS (fases invertidas)",
                Tablero.Board.Circuit.MotorState.MissingPhase => "Motor: falta una fase, no arranca",
                _ => "Motor: detenido",
            };
            string prot = r.Protection switch
            {
                Tablero.Simulation.ProtectionState.ThermalTrip => "DISPARO TÉRMICO",
                Tablero.Simulation.ProtectionState.MagneticTrip => "DISPARO MAGNÉTICO",
                Tablero.Simulation.ProtectionState.ResidualTrip => "DISPARO DIFERENCIAL",
                _ => "OK",
            };
            string protection = a.Protection != null ? $"{a.Protection.Name} {a.Protection.Curve}{a.Protection.NominalA:0}" : "sin protección";
            var lines = new System.Collections.Generic.List<string>
            {
                motor,
                $"I = {r.CurrentA:0.0} A   ΔV = {r.VoltageDropPercent:0.0} %   T cable = {r.CableTempC:0} °C   T borne máx = {r.HottestTerminalTempC:0} °C",
                $"Protección: {protection} · carga térmica {r.BreakerThermalLoad * 100:0} % · Estado: {prot}",
            };
            if (a.CoilsOn.Count > 0) lines.Add("Bobinas energizadas: " + string.Join(", ", a.CoilsOn));
            if (a.LightsOn.Count > 0) lines.Add("Luces encendidas: " + string.Join(", ", a.LightsOn));
            if (_lastTrip != null) lines.Add(_lastTrip);
            foreach (var w in a.Warnings) lines.Add("⚠ " + w);
            _status.text = string.Join("\n", lines);
        }

        /// <summary>Panel con los 8 parámetros del PDF: 5 editables, interruptor y torque leídos del armado.</summary>
        private void BuildParameterPanel(VisualElement root)
        {
            _params = new VisualElement { name = "params" };
            _params.AddToClassList("tb-panel");
            _params.Add(new Label("Parámetros") { name = "params-title" });
            var p = _board.UserParameters;
            AddSlider("Potencia de la carga (kW)", (float)SimulationParameters.MinPowerKw, (float)SimulationParameters.MaxPowerKw,
                () => (float)p.PowerKw, v => p.PowerKw = v);
            AddSlider("Factor de potencia cos φ", (float)SimulationParameters.MinPowerFactor, (float)SimulationParameters.MaxPowerFactor,
                () => (float)p.PowerFactor, v => p.PowerFactor = v);
            AddSlider("Longitud del cable (m)", (float)SimulationParameters.MinLengthM, (float)SimulationParameters.MaxLengthM,
                () => (float)p.LengthM, v => p.LengthM = v);
            AddSlider("Temperatura ambiente (°C)", (float)SimulationParameters.MinAmbientC, (float)SimulationParameters.MaxAmbientC,
                () => (float)p.AmbientC, v => p.AmbientC = v);
            var sections = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(Wire.Sections, x => $"{x:0.#} mm²"));
            int idx = System.Array.IndexOf(Wire.Sections, _board.FeederSectionMm2);
            var section = new DropdownField("Sección del alimentador", sections, idx < 0 ? 1 : idx);
            section.RegisterValueChangedCallback(_ => _board.FeederSectionMm2 = Wire.Sections[section.index]);
            section.AddToClassList("tb-param");
            _params.Add(section);
            _sectionField = section;
            _paramInfo = new Label { name = "params-info" };
            _params.Add(_paramInfo);
            root.Add(_params);
        }

        private readonly System.Collections.Generic.List<(Slider slider, System.Func<float> get)> _sliders =
            new System.Collections.Generic.List<(Slider, System.Func<float>)>();
        private DropdownField _sectionField;

        private void AddSlider(string label, float min, float max, System.Func<float> get, System.Action<double> set)
        {
            var s = new Slider(label, min, max) { value = get(), showInputField = true };
            s.AddToClassList("tb-param");
            s.RegisterValueChangedCallback(e => set(System.Math.Round(e.newValue, 2)));
            _params.Add(s);
            _sliders.Add((s, get));
        }

        /// <summary>Refleja en los controles los valores que cambió una tarea.</summary>
        private void SyncParameterControls()
        {
            foreach (var (slider, get) in _sliders)
            {
                if (slider.focusController?.focusedElement is VisualElement f && (f == slider || slider.Contains(f))) continue;
                float v = get();
                if (Mathf.Abs(slider.value - v) > 0.001f) slider.SetValueWithoutNotify(v);
            }
            int idx = System.Array.IndexOf(Wire.Sections, _board.FeederSectionMm2);
            if (_sectionField != null && idx >= 0 && _sectionField.index != idx) _sectionField.SetValueWithoutNotify(_sectionField.choices[idx]);
        }

        private void UpdateParameterInfo(bool board)
        {
            Show(_params, board && _paramsVisible);
            _paramsButton?.EnableInClassList("tb-tool--active", _paramsVisible);
            if (!board || _paramInfo == null) return;
            SyncParameterControls();
            var a = _board.Analysis;
            var r = _board.Result;
            var p = _board.UserParameters;
            string breaker = a.Protection != null ? $"{a.Protection.Curve}{a.Protection.NominalA:0} A ({a.Protection.Name})" : (_board.Energized ? "sin protección en el recorrido" : "se lee al energizar");
            double minTorque = p.TerminalTorquesNm.Count > 0 ? System.Linq.Enumerable.Min(p.TerminalTorquesNm) : 0;
            string coord = !_board.Energized ? "—" : r.CoordinationOk ? "OK  (Ib ≤ In ≤ Iz)" : "NO CUMPLE  (Ib ≤ In ≤ Iz)";
            string torque = _board.Energized ? $"{minTorque:0.00} N·m" : "se lee al energizar";
            _paramInfo.text = string.Join("\n",
                $"Interruptor: {breaker}",
                $"Torque mínimo en bornes de potencia: {torque}",
                $"Ib = {r.DesignCurrentA:0.0} A   Iz = {r.CableCapacityA:0.0} A   Coordinación: {coord}");
        }

        private void OnEnergizedChanged(bool on) { if (on) _lastTrip = null; }

        private void OnTripped(ProtectionState state, string device)
        {
            string what = state switch
            {
                ProtectionState.ThermalTrip => "térmico (sobrecarga)",
                ProtectionState.MagneticTrip => "magnético (cortocircuito)",
                ProtectionState.ResidualTrip => "diferencial (fuga a tierra)",
                _ => state.ToString(),
            };
            _lastTrip = $"Último disparo: {device ?? "protección"} · {what} a los {_board.Result.TimeS:0.0} s. Subí la palanca para rearmar.";
        }

        private void UpdateTorqueTip(bool board)
        {
            var t = board && _screwdriver != null ? (_screwdriver.Active ?? _screwdriver.Hovered) : null;
            Show(_torqueTip, t != null);
            if (t == null) return;

            _torqueLabel.text = $"{t.Address}   {t.TorqueNm:0.00} N·m" + (t.TorqueNm <= 0f ? "  (suelto)" : "");
            _torqueFill.style.width = Length.Percent(t.TorqueNm / ScrewdriverController.MaxTorqueNm * 100f);
            _torqueFill.style.backgroundColor = ScrewdriverController.TorqueColor(t.TorqueNm);

            var panel = _document.rootVisualElement.panel;
            Vector2 mouse = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
            Vector2 p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(mouse.x, Screen.height - mouse.y));
            _torqueTip.style.left = p.x + 18f;
            _torqueTip.style.top = p.y + 18f;
        }

        private void AddToolButton(string text, ToolKind tool)
        {
            var b = new Button(() => _tools.Select(tool)) { text = text, userData = tool };
            b.AddToClassList("tb-tool");
            _toolbar.Add(b);
        }

        private void OnToolChanged(ToolKind tool)
        {
            foreach (var child in _toolbar.Children())
            {
                child.EnableInClassList("tb-tool--active", child.userData is ToolKind t && t == tool);
            }
            _hint.text = tool switch
            {
                ToolKind.Hand => "Clic en el catálogo y clic en un riel para encastrar · Arrastrá piezas montadas · Supr elimina · Energizado: clic opera palancas y pulsadores",
                ToolKind.Screwdriver => "Mantené clic sobre un tornillo para ajustar · Shift + clic afloja · Verde = bien ajustado",
                ToolKind.Multimeter => "Tensión: clic en un borne (punta roja) y en otro (punta negra) · Pinza: clic en un cable para medir su corriente",
                _ => "Clic en un borne y luego en otro para tender un cable",
            };
        }

        private static void Show(VisualElement e, bool visible) =>
            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
