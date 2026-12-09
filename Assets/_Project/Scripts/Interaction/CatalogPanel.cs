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
        private string _filter = FilterAll;
        private readonly System.Collections.Generic.List<Button> _chips = new System.Collections.Generic.List<Button>();
        private readonly System.Collections.Generic.List<(Button button, ToolKind tool)> _toolButtons =
            new System.Collections.Generic.List<(Button, ToolKind)>();
        private CatalogPreviews _previews;
        private Label _toolTip, _storeTab;
        private VisualElement _cursor;
        private IconElement _cursorIcon;
        private bool _storeOpen;
        /// <summary>El tutorial deja el almacén abierto mientras lo explica.</summary>
        public bool ForceStore { get => _forceStore; set { if (_forceStore && !value) _storeOpen = false; _forceStore = value; } }
        private bool _forceStore;
        private ScrollView _catalogList;
        private bool _paramsVisible;
        private Button _paramsButton;

        private UIDocument _document;
        private VisualElement _catalog;
        private VisualElement _toolbar;
        private Label _hint;
        private Label _focusPrompt;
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

            _previews = GetComponent<CatalogPreviews>() ?? gameObject.AddComponent<CatalogPreviews>();

            // Abajo: el almacén, que se abre al acercar el mouse (filtros, miniaturas 3D y barra de desplazamiento).
            _catalog = new VisualElement { name = "catalog" };
            _catalog.AddToClassList("tb-panel");
            var head = new VisualElement { name = "catalog-head" };
            head.Add(new Label("Almacén") { name = "catalog-title" });
            var choices = new System.Collections.Generic.List<string> { FilterNeeded, FilterAll };
            choices.AddRange(Categories.Select(c => c.name));
            _chips.Clear();
            foreach (var choice in choices)
            {
                string value = choice;
                string text = value == FilterNeeded ? "Necesarias" : value == FilterAll ? "Todas" : value.Split(' ')[0];
                var chip = new Button(() => { _filter = value; RebuildCatalog(); }) { text = text, userData = value };
                chip.AddToClassList("tb-chip");
                _chips.Add(chip);
                head.Add(chip);
            }
            _catalog.Add(head);
            _catalogList = new ScrollView(ScrollViewMode.Horizontal) { name = "catalog-list" };
            _catalogList.horizontalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
            _catalogList.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _catalogList.RegisterCallback<WheelEvent>(e =>
            {
                _catalogList.scrollOffset += new Vector2((e.delta.y + e.delta.x) * 60f, 0f);
                e.StopPropagation();
            });
            _catalog.Add(_catalogList);
            RebuildCatalog();
            root.Add(_catalog);

            // Derecha, al medio: herramientas compactas con iconos (como la barra de Blender).
            _toolbar = new VisualElement { name = "toolbar" };
            _toolTip = new Label { name = "tool-tip", pickingMode = PickingMode.Ignore };
            _toolTip.style.display = DisplayStyle.None;
            var column = new VisualElement { name = "tool-column" };
            column.AddToClassList("tb-panel");
            _toolButtons.Clear();
            AddToolButton(column, "Mano  (1)", HudIcon.Hand, ToolKind.Hand);
            AddToolButton(column, "Destornillador  (2)", HudIcon.Screwdriver, ToolKind.Screwdriver);
            AddToolButton(column, "Cable  (3)", HudIcon.Wire, ToolKind.Wire);
            AddToolButton(column, "Multímetro  (4)", HudIcon.Multimeter, ToolKind.Multimeter);
            _paramsButton = IconButton(column, () => "Parámetros", HudIcon.Params, () => _paramsVisible = !_paramsVisible);
            _paramsButton.AddToClassList("tb-icon--separated");
            _toolbar.Add(column);
            root.Add(_toolbar);
            root.Add(_toolTip);

            // Almacén cerrado: solo una pestaña.
            _storeTab = new Label("▲  Almacén") { name = "store-tab", pickingMode = PickingMode.Ignore };
            root.Add(_storeTab);

            // Icono chico junto al cursor cuando hay algo con lo que interactuar.
            _cursor = new VisualElement { name = "cursor-icon", pickingMode = PickingMode.Ignore };
            _cursorIcon = new IconElement(HudIcon.Hand);
            _cursor.Add(_cursorIcon);
            _cursor.style.display = DisplayStyle.None;
            root.Add(_cursor);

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

            // Térmica general al costado del tablero (da y corta la tensión) y herramientas en 3D.
            gameObject.AddComponent<MainBreaker>().Init(_board, _tools, _document);
            gameObject.AddComponent<ToolModels>().Init(_tools, _document);

            _board.Tripped += OnTripped;
            _board.EnergizedChanged += OnEnergizedChanged;
            _tools.ToolChanged += OnToolChanged;
            OnToolChanged(_tools.Current);
        }

        /// <summary>Al empezar una tarea: el catálogo muestra solo lo necesario.</summary>
        public void ShowNeededParts()
        {
            _filter = _runner != null && _runner.Task != null && _runner.Task.Parts.Count > 0 ? FilterNeeded : FilterAll;
            RebuildCatalog();
        }

        /// <summary>Sandbox: el panel de parámetros arranca abierto.</summary>
        public void SetParametersVisible(bool visible) => _paramsVisible = visible;

        private void RebuildCatalog()
        {
            if (_catalogList == null) return;
            _catalogList.Clear();
            _previews.Hover(null);
            string f = _filter;
            foreach (var chip in _chips) chip.EnableInClassList("tb-chip--active", (string)chip.userData == f);
            var task = _runner != null ? _runner.Task : null;
            foreach (var def in _factory.Catalog)
            {
                int needed = task != null ? _runner.RequiredCount(def.Id) : 0;
                if (f == FilterNeeded && needed == 0) continue;
                var cat = Categories.FirstOrDefault(c => c.name == f);
                if (cat.kinds != null && !cat.kinds.Contains(def.Kind)) continue;

                var item = new Button();
                // Al apretar ya se toma la pieza: se puede arrastrar y soltar sobre el riel.
                item.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    _placement.BeginCarry(def);
                    _storeOpen = false;
                }, TrickleDown.TrickleDown);
                item.AddToClassList("tb-card");
                if (needed > 0) item.AddToClassList("tb-card--needed");
                var picture = new VisualElement { name = "card-picture", pickingMode = PickingMode.Ignore };
                var texture = _previews.Get(def);
                if (texture != null) picture.style.backgroundImage = Background.FromRenderTexture(texture);
                else picture.style.backgroundColor = def.AccentColor;
                item.Add(picture);
                item.Add(new Label(def.DisplayName) { name = "item-name", pickingMode = PickingMode.Ignore });
                item.Add(new Label(needed > 0 ? $"Necesaria ×{needed}" : $"{def.WidthM * 1000f:0.#} mm · ${def.Price:0}") { name = "item-meta", pickingMode = PickingMode.Ignore });
                string id = def.Id;
                item.RegisterCallback<PointerEnterEvent>(_ => _previews.Hover(id));
                item.RegisterCallback<PointerLeaveEvent>(_ => _previews.Hover(null));
                item.RegisterCallback<PointerMoveEvent>(e =>
                {
                    var size = item.layout.size;
                    _previews.Look(new Vector2(e.localPosition.x / size.x, e.localPosition.y / size.y) * 2f - Vector2.one, e.deltaPosition);
                });
                _catalogList.Add(item);
            }
            if (_catalogList.contentContainer.childCount == 0)
            {
                _catalogList.Add(new Label("Esta tarea no necesita piezas nuevas: el tablero ya está armado.") { name = "item-meta" });
            }
        }

        private Button IconButton(VisualElement parent, System.Func<string> tip, HudIcon icon, System.Action onClick)
        {
            var b = new Button(onClick);
            b.AddToClassList("tb-icon");
            b.Add(new IconElement(icon));
            b.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _toolTip.text = tip();
                _toolTip.style.top = b.worldBound.y + 8f;
                _toolTip.style.display = DisplayStyle.Flex;
            });
            b.RegisterCallback<PointerLeaveEvent>(_ => _toolTip.style.display = DisplayStyle.None);
            parent.Add(b);
            return b;
        }

        /// <summary>El almacén se abre con el mouse abajo de todo y se cierra al alejarlo o al llevar una pieza.</summary>
        private void UpdateStore(bool available)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                float y = mouse.position.ReadValue().y / Mathf.Max(1f, Screen.height);
                if (!available || _placement.Carried != null || y > 0.29f) _storeOpen = false;
                else if (y < 0.07f) _storeOpen = true;
            }
            if (ForceStore) _storeOpen = available = true;
            _catalog.EnableInClassList("store--closed", !_storeOpen);
            _document.rootVisualElement.EnableInClassList("tb-with-catalog", _storeOpen);
            Show(_catalog, available);
            Show(_storeTab, available && !_storeOpen);
        }

        private void UpdateCursorIcon(bool board)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            HudIcon? icon = null;
            if (board && mouse != null && !UiPointerGate.IsOverUi(_document) && _placement.Carried == null)
            {
                var cam = _tools.CameraController.Camera;
                Vector2 screen = mouse.position.ReadValue();
                Ray ray = cam.ScreenPointToRay(screen);
                bool hit = Physics.Raycast(ray, out RaycastHit h, 5f);
                bool terminal = TerminalPicker.Pick(ray) != null;
                bool wire = hit && h.collider.GetComponent<Wire>() != null;
                if (MainBreaker.Instance != null && MainBreaker.Instance.Hovered) icon = HudIcon.Power;
                else switch (_tools.Current)
                {
                    case ToolKind.Wire: if (terminal) icon = HudIcon.Wire; break;
                    case ToolKind.Hand:
                        if (wire || (hit && h.collider.GetComponentInParent<DinMountable>() != null)) icon = HudIcon.Hand;
                        break;
                }
            }
            Show(_cursor, icon != null);
            if (icon == null) return;
            if (_cursorIcon.Icon != icon.Value) _cursorIcon.Icon = icon.Value;
            Vector2 m = mouse.position.ReadValue();
            Vector2 p = RuntimePanelUtils.ScreenToPanel(_document.rootVisualElement.panel, new Vector2(m.x, Screen.height - m.y));
            _cursor.style.left = p.x + 14f;
            _cursor.style.top = p.y - 38f;
            float scale = mouse.leftButton.isPressed ? 0.8f : 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f);
            _cursor.style.scale = new Scale(new Vector3(scale, scale, 1f));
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
            Show(_hint, false);   // las ayudas están en el tutorial
            Show(_focusPrompt, false);
            UpdateTorqueTip(board);
            UpdateStatus(board);
            UpdateParameterInfo(board);
            UpdateCursorIcon(board);
        }

        private void UpdateStatus(bool board)
        {
            if (_board == null) return;
            bool on = _board.Energized;
            Show(_status, false);   // sin cartel de estado del motor: se ve en la mesa
            UpdateStore(board && !on && _tools.Current == ToolKind.Hand);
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
            _paramsButton?.EnableInClassList("tb-icon--active", _paramsVisible);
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
            _torqueFill.style.backgroundColor = t.TorqueNm >= ScrewdriverController.GoodMinNm ? Color.white : new Color(0.5f, 0.5f, 0.5f);

            var panel = _document.rootVisualElement.panel;
            Vector2 mouse = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
            Vector2 p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(mouse.x, Screen.height - mouse.y));
            // A la izquierda del tornillo: no tapa ni la punta ni el mango del destornillador.
            _torqueTip.style.left = p.x - 290f;
            _torqueTip.style.top = p.y - 25f;
        }

        private void AddToolButton(VisualElement parent, string text, HudIcon icon, ToolKind tool)
        {
            var b = IconButton(parent, () => text, icon, () => _tools.Select(tool));
            _toolButtons.Add((b, tool));
        }

        private void OnToolChanged(ToolKind tool)
        {
            foreach (var (button, t) in _toolButtons) button.EnableInClassList("tb-icon--active", t == tool);
            _hint.text = tool switch
            {
                ToolKind.Hand => "Arrastrá una pieza del almacén hasta un riel · Arrastrá piezas montadas · Supr elimina · Energizado: clic opera palancas y pulsadores",
                ToolKind.Screwdriver => "Mantené clic sobre un tornillo para ajustar · Shift + clic afloja · Verde = bien ajustado",
                ToolKind.Multimeter => "Tensión: clic en un borne (punta roja) y en otro (punta negra) · Pinza: clic en un cable para medir su corriente",
                _ => "Clic en un borne y luego en otro para tender un cable",
            };
        }

        private static void Show(VisualElement e, bool visible) =>
            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
