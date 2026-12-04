using System.Globalization;
using System.Linq;
using Tablero.Board;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Ventana de configuración de una pieza (clic corto con la Mano): parámetros con su sigla y explicación,
    /// y botones propios del aparato (TEST del diferencial, rearme del relé térmico, teclado del variador).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class DeviceConfigPanel : MonoBehaviour
    {
        [SerializeField] private PlacementController _placement;
        [SerializeField] private BoardSimulation _board;

        private VisualElement _panel;
        private Label _title, _display, _status;
        private VisualElement _rows, _actions;
        private DinMountable _piece;

        public bool IsOpen => _panel != null && _panel.style.display == DisplayStyle.Flex;

        private void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            _panel = new VisualElement { name = "config" };
            _panel.AddToClassList("tb-panel");
            var header = new VisualElement { name = "config-header" };
            _title = new Label { name = "config-title" };
            var close = new Button(Close) { text = "✕", name = "config-close" };
            header.Add(_title);
            header.Add(close);
            _panel.Add(header);
            _display = new Label { name = "config-display" };
            _panel.Add(_display);
            _status = new Label { name = "config-status" };
            _panel.Add(_status);
            _actions = new VisualElement { name = "config-actions" };
            _panel.Add(_actions);
            var scroll = new ScrollView { name = "config-scroll" };
            _rows = scroll.contentContainer;
            _panel.Add(scroll);
            _panel.style.display = DisplayStyle.None;
            root.Add(_panel);

            _placement.Clicked += Open;
        }

        private void OnDestroy()
        {
            if (_placement != null) _placement.Clicked -= Open;
        }

        public static bool IsConfigurable(DinMountable p) =>
            p != null && p.Definition != null && (p.Settings != null || p.Definition.Kind == ComponentKind.ResidualDevice);

        public void Open(DinMountable piece)
        {
            if (!IsConfigurable(piece)) return;
            _piece = piece;
            _title.text = $"{piece.name} · {piece.Definition.DisplayName}";
            _rows.Clear();
            _actions.Clear();

            if (piece.IsSwitch)
            {
                _actions.Add(Action("Subir / bajar palanca", () => _piece.SetOn(!_piece.IsOn),
                    "Conecta o corta el aparato. Después de un disparo, subirla es rearmarlo."));
            }

            switch (piece.Definition.Kind)
            {
                case ComponentKind.ResidualDevice:
                    _actions.Add(Action("TEST", () => _board.TestResidual(_piece),
                        "Simula una fuga a tierra: el diferencial tiene que disparar. Solo con el tablero energizado."));
                    break;
                case ComponentKind.ThermalRelay:
                    _actions.Add(Action("Rearmar (RESET)", () =>
                    {
                        if (!_board.TryResetThermalRelay(_piece)) _status.text = "Todavía está caliente: esperá unos segundos para rearmar.";
                    }, "Vuelve a cerrar el contacto 95–96 después de un disparo."));
                    break;
                case ComponentKind.FrequencyDrive:
                    _actions.Add(Action("RUN", () => { _piece.IsPressed = true; }, "Marcha desde el teclado (solo con P10 = 0)."));
                    _actions.Add(Action("STOP / RESET", () =>
                    {
                        _piece.IsPressed = false;
                        _board.ResetDriveFault(_piece.name);
                    }, "Detiene (teclado) y borra la falla."));
                    break;
            }

            var settings = piece.Settings;
            if (settings != null)
            {
                foreach (var s in settings.All) _rows.Add(Row(settings, s));
            }
            _panel.style.display = DisplayStyle.Flex;
        }

        public void Close()
        {
            _panel.style.display = DisplayStyle.None;
            _piece = null;
        }

        private VisualElement Row(DeviceSettings settings, DeviceSetting s)
        {
            var row = new VisualElement();
            row.AddToClassList("config-row");
            var top = new VisualElement();
            top.AddToClassList("config-row-top");
            top.Add(new Label(s.Code) { name = "config-code" });
            top.Add(new Label(s.Name) { name = "config-name" });

            if (s.Options != null)
            {
                var dd = new DropdownField(s.Options.ToList(), Mathf.RoundToInt(s.Value));
                dd.AddToClassList("config-input"); dd.AddToClassList("config-dropdown");
                dd.RegisterValueChangedCallback(_ => settings.Set(s.Code, dd.index));
                top.Add(dd);
            }
            else
            {
                var minus = new Button(() => Nudge(settings, s, -1)) { text = "−" };
                var plus = new Button(() => Nudge(settings, s, +1)) { text = "+" };
                minus.AddToClassList("config-step");
                plus.AddToClassList("config-step");
                var field = new FloatField { value = s.Value, isDelayed = true };
                field.AddToClassList("config-input");
                field.RegisterValueChangedCallback(e => { settings.Set(s.Code, e.newValue); field.SetValueWithoutNotify(s.Value); });
                settings.Changed += (_, changed) => { if (changed == s) field.SetValueWithoutNotify(s.Value); };
                top.Add(minus);
                top.Add(field);
                top.Add(plus);
                if (!string.IsNullOrEmpty(s.Unit)) top.Add(new Label(s.Unit) { name = "config-unit" });
            }
            row.Add(top);
            row.Add(new Label($"{s.Help}  (rango {s.Format(s.Min)} – {s.Format(s.Max)})") { name = "config-help" });
            return row;
        }

        private static void Nudge(DeviceSettings settings, DeviceSetting s, int dir)
        {
            float step = s.Step > 0f ? s.Step : 0.1f;
            settings.Set(s.Code, s.Value + dir * step);
        }

        private Button Action(string text, System.Action onClick, string tip)
        {
            var b = new Button(onClick) { text = text, tooltip = tip };
            b.AddToClassList("config-action");
            return b;
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_piece == null || !_piece.IsMounted) { Close(); return; }

            switch (_piece.Definition.Kind)
            {
                case ComponentKind.FrequencyDrive:
                {
                    var rt = _board.Drive(_piece.name);
                    var s = _piece.Settings;
                    string mode = Mathf.RoundToInt(s.Get("P10")) == 1 ? "BORNERAS" : "TECLADO";
                    _display.text = !_board.Energized ? "— apagado —"
                        : rt.FaultCode != null ? $"FALLA {rt.FaultCode}"
                        : $"{rt.Hz.ToString("0.0", CultureInfo.InvariantCulture)} Hz   {(rt.Hz > 0.05f ? "RUN" : "STOP")}   [{mode}]";
                    _display.style.display = DisplayStyle.Flex;
                    _status.text = rt.FaultText ?? "";
                    break;
                }
                case ComponentKind.ThermalRelay:
                case ComponentKind.MotorProtector:
                {
                    float load = _board.OverloadLoad(_piece.name);
                    bool tripped = _piece.Definition.Kind == ComponentKind.ThermalRelay ? _piece.IsTripped : !_piece.IsOn;
                    _display.text = $"Carga térmica {load * 100f:0} %   {(tripped ? "DISPARADO" : "OK")}";
                    _display.style.display = DisplayStyle.Flex;
                    if (!tripped && _status.text.StartsWith("Todavía")) _status.text = "";
                    break;
                }
                default:
                    _display.text = _piece.IsSwitch ? $"Palanca {(_piece.IsOn ? "ARRIBA (conectado)" : "ABAJO (cortado)")}" : "";
                    _display.style.display = _piece.IsSwitch ? DisplayStyle.Flex : DisplayStyle.None;
                    break;
            }
        }
    }
}
