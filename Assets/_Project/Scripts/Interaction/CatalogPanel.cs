using Tablero.Board;
using Tablero.Player;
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

        private UIDocument _document;
        private VisualElement _catalog;
        private VisualElement _toolbar;
        private Label _hint;
        private Label _focusPrompt;
        private Button _energize;
        private Label _status;
        private VisualElement _torqueTip;
        private Label _torqueLabel;
        private VisualElement _torqueFill;

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (_styleSheet != null) root.styleSheets.Add(_styleSheet);
            root.AddToClassList("tb-root");

            _catalog = new VisualElement { name = "catalog" };
            _catalog.AddToClassList("tb-panel");
            _catalog.Add(new Label("Catálogo") { name = "catalog-title" });
            var list = new ScrollView();
            foreach (var def in _factory.Catalog)
            {
                var item = new Button(() => _placement.BeginCarry(def)) { tooltip = def.Description };
                item.AddToClassList("tb-item");
                var swatch = new VisualElement();
                swatch.AddToClassList("tb-swatch");
                swatch.style.backgroundColor = def.AccentColor;
                item.Add(swatch);
                var texts = new VisualElement();
                texts.Add(new Label(def.DisplayName) { name = "item-name" });
                texts.Add(new Label($"{def.WidthM * 1000f:0.#} mm · ${def.Price:0}") { name = "item-meta" });
                item.Add(texts);
                list.Add(item);
            }
            _catalog.Add(list);
            root.Add(_catalog);

            _toolbar = new VisualElement { name = "toolbar" };
            _toolbar.AddToClassList("tb-panel");
            AddToolButton("1  Mano", ToolKind.Hand);
            AddToolButton("2  Destornillador", ToolKind.Screwdriver);
            AddToolButton("3  Cable", ToolKind.Wire);
            _energize = new Button(() => _board.SetEnergized(!_board.Energized)) { name = "energize" };
            _energize.AddToClassList("tb-tool");
            _toolbar.Add(_energize);
            root.Add(_toolbar);

            _status = new Label { name = "status" };
            _status.AddToClassList("tb-panel");
            root.Add(_status);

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

            _tools.ToolChanged += OnToolChanged;
            OnToolChanged(_tools.Current);
        }

        private void OnDisable()
        {
            if (_tools != null) _tools.ToolChanged -= OnToolChanged;
        }

        private void Update()
        {
            var cam = _tools.CameraController;
            bool board = _tools.InBoardView;
            Show(_toolbar, board);
            Show(_hint, board);
            Show(_focusPrompt, cam.Mode == CameraMode.FirstPerson && cam.Hovered != null);
            UpdateTorqueTip(board);
            UpdateStatus(board);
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
            foreach (var w in a.Warnings) lines.Add("⚠ " + w);
            _status.text = string.Join("\n", lines);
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
                _ => "Clic en un borne y luego en otro para tender un cable",
            };
        }

        private static void Show(VisualElement e, bool visible) =>
            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
