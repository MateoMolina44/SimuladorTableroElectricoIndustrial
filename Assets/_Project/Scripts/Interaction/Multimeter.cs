using Tablero.Board;
using Tablero.Board.Circuit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Multímetro (herramienta 4). Tensión: clic en un borne (punta roja) y en otro (punta negra); la lectura queda
    /// fija y se actualiza en vivo (se ve cómo cambia al operar el tablero). Pinza: clic en un cable para medir la
    /// corriente que lo atraviesa. Cada lectura viene con una explicación corta de qué significa.
    /// </summary>
    public sealed class Multimeter : MonoBehaviour
    {
        [SerializeField] private ToolSelector _tools;
        [SerializeField] private UIDocument _ui;
        [SerializeField] private BoardSimulation _board;

        private enum Mode { Voltage, Clamp }
        private Mode _mode = Mode.Voltage;
        private Terminal _red, _black;
        private Wire _clamped;
        private GameObject _redTip, _blackTip, _clampRing;

        private VisualElement _panel;
        private Label _lcd, _probes, _explain;
        private Button _voltButton, _clampButton;

        /// <summary>Lectura actual (para pruebas y para la guía).</summary>
        public string Reading => _lcd?.text;
        public Terminal Red => _red;
        public Terminal Black => _black;
        public Wire Clamped => _clamped;
        public bool ClampMode => _mode == Mode.Clamp;
        /// <summary>Última tensión medida (V); NaN si hay corto o faltan puntas.</summary>
        public float Volts { get; private set; } = float.NaN;
        /// <summary>Última corriente medida con la pinza (A).</summary>
        public float Amps { get; private set; }

        /// <summary>Pone las puntas (lo usan la guía y las pruebas automáticas).</summary>
        public void Probe(Terminal red, Terminal black)
        {
            SetMode(Mode.Voltage);
            _red = red;
            _black = black;
        }

        public void Clamp(Wire w)
        {
            SetMode(Mode.Clamp);
            _clamped = w;
        }

        private void Start()
        {
            if (_board == null) _board = FindFirstObjectByType<BoardSimulation>();
            BuildUi();
            _redTip = Tip("Probe Red", new Color(0.85f, 0.08f, 0.06f));
            _blackTip = Tip("Probe Black", new Color(0.05f, 0.05f, 0.05f));
            _clampRing = Tip("Clamp", new Color(0.95f, 0.75f, 0.1f));
            _clampRing.transform.localScale = new Vector3(0.016f, 0.004f, 0.016f);
        }

        private GameObject Tip(string name, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(0.006f, 0.012f, 0.006f);
            var r = go.GetComponent<Renderer>();
            r.material.color = c;
            go.SetActive(false);
            return go;
        }

        private void BuildUi()
        {
            var root = _ui.rootVisualElement;
            _panel = new VisualElement { name = "meter" };
            _panel.AddToClassList("tb-panel");
            var title = new Label("Multímetro") { name = "meter-title" };
            _panel.Add(title);
            _lcd = new Label("---") { name = "meter-lcd" };
            _panel.Add(_lcd);
            var modes = new VisualElement { name = "meter-modes" };
            _voltButton = new Button(() => SetMode(Mode.Voltage)) { text = "V~  Tensión" };
            _clampButton = new Button(() => SetMode(Mode.Clamp)) { text = "A  Pinza" };
            _voltButton.AddToClassList("meter-mode");
            _clampButton.AddToClassList("meter-mode");
            modes.Add(_voltButton);
            modes.Add(_clampButton);
            _panel.Add(modes);
            _probes = new Label { name = "meter-probes" };
            _explain = new Label { name = "meter-explain" };
            _panel.Add(_probes);
            _panel.Add(_explain);
            _panel.style.display = DisplayStyle.None;
            root.Add(_panel);
            SetMode(Mode.Voltage);
        }

        private void SetMode(Mode m)
        {
            _mode = m;
            _voltButton.EnableInClassList("meter-mode--active", m == Mode.Voltage);
            _clampButton.EnableInClassList("meter-mode--active", m == Mode.Clamp);
        }

        private void Update()
        {
            bool active = _tools != null && _tools.IsActive(ToolKind.Multimeter);
            if (_panel != null) _panel.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            if (!active)
            {
                ShowTips(false);
                return;
            }
            HandleInput();
            ShowTips(true);
            Refresh();
        }

        private void HandleInput()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || UiPointerGate.IsOverUi(_ui)) return;
            var cam = _tools.CameraController.Camera;
            Vector2 screen = mouse.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(screen);

            if (_mode == Mode.Clamp)
            {
                if (Physics.Raycast(ray, out RaycastHit hit, 5f) && hit.collider.TryGetComponent(out Wire w)) _clamped = w;
                return;
            }

            var t = TerminalPicker.Pick(ray) ?? TerminalPicker.PickNear(cam, screen, 16f);
            if (t == null) return;
            // Primer clic = punta roja; segundo = punta negra; un tercero vuelve a empezar.
            if (_red == null || (_red != null && _black != null)) { _red = t; _black = null; }
            else if (t != _red) _black = t;
        }

        private void ShowTips(bool on)
        {
            Place(_redTip, on && _mode == Mode.Voltage ? _red : null);
            Place(_blackTip, on && _mode == Mode.Voltage ? _black : null);
            bool clamp = on && _mode == Mode.Clamp && _clamped != null;
            _clampRing.SetActive(clamp);
            if (clamp)
            {
                var b = _clamped.GetComponent<Renderer>().bounds;
                _clampRing.transform.position = b.center + Vector3.up * 0.01f;
            }
        }

        private static void Place(GameObject tip, Terminal t)
        {
            tip.SetActive(t != null);
            if (t == null) return;
            tip.transform.position = t.transform.position + Vector3.up * 0.012f;
            tip.transform.rotation = Quaternion.identity;
        }

        private void Refresh()
        {
            if (_mode == Mode.Clamp) { RefreshClamp(); return; }
            _probes.text = _red == null ? "Tocá un borne con la punta roja."
                : _black == null ? $"Roja en {_red.Address}. Tocá otro borne con la punta negra."
                : $"Roja en {_red.Address} · Negra en {_black.Address}";
            if (_red == null || _black == null)
            {
                Volts = float.NaN;
                _lcd.text = "---";
                _explain.text = "Entre dos fases hay 380 V; entre una fase y neutro o tierra, 220 V. " +
                                "Si mide 0 V donde esperabas tensión, algo está abierto.";
                return;
            }
            _lcd.text = Measure(_red, _black, out string why);
            Volts = float.TryParse(_lcd.text.Replace(" V", ""), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : float.NaN;
            _explain.text = why;
        }

        private void RefreshClamp()
        {
            if (_clamped == null)
            {
                _lcd.text = "--- A";
                _probes.text = "Hacé clic en un cable para abrazarlo con la pinza.";
                _explain.text = "La pinza amperométrica mide la corriente sin cortar el cable: abraza un solo conductor.";
                return;
            }
            _probes.text = $"Pinza en el cable {_clamped.A.Address} → {_clamped.B.Address}";
            var a = _board.Analysis;
            bool energized = _board.Energized;
            bool power = false;
            foreach (var (term, _) in a.PowerTerminals)
                if (term == _clamped.A.Address || term == _clamped.B.Address) { power = true; break; }
            double amps = 0;
            if (energized && power) amps = _board.Result.CurrentA;
            else if (energized && Energized(_clamped.A) && a.CoilsOn.Count > 0) amps = 0.04 * a.CoilsOn.Count + 0.02 * a.LightsOn.Count;
            Amps = (float)amps;
            _lcd.text = $"{amps:0.00} A";
            _explain.text = power
                ? (amps > 0.05 ? $"Corriente del motor: {amps:0.0} A. Compará con la nominal y con el ajuste de la protección."
                               : "Circuito de potencia sin corriente: el motor está parado o no le llega tensión.")
                : "Cable de comando: lleva muy poca corriente (la bobina del contactor y las luces piloto).";
        }

        private bool Energized(Terminal t) =>
            _board.Analysis.TerminalSources.TryGetValue(t.Address, out var s) && (s & Source.Phases) != 0;

        private string Measure(Terminal r, Terminal b, out string why)
        {
            var a = _board.Analysis;
            if (!_board.Energized)
            {
                why = "El tablero está desenergizado: no hay tensión en ningún borne. (¡Así se trabaja seguro!)";
                return "0 V";
            }
            a.TerminalSources.TryGetValue(r.Address, out var sr);
            a.TerminalSources.TryGetValue(b.Address, out var sb);
            int pr = Phases(sr), pb = Phases(sb);
            if (pr > 1 || pb > 1)
            {
                why = "¡Cortocircuito! Hay dos fases unidas en el mismo punto.";
                return "Err";
            }
            float scale = Mathf.Min(DriveScale(r), DriveScale(b));
            bool rLive = pr == 1, bLive = pb == 1;
            bool rRef = (sr & (Source.N | Source.PE)) != 0, bRef = (sb & (Source.N | Source.PE)) != 0;
            if (rLive && bLive)
            {
                if ((sr & Source.Phases) == (sb & Source.Phases))
                {
                    why = "Los dos bornes están en la misma fase: no hay diferencia de potencial (0 V). " +
                          "Así se comprueba que un contacto cerrado o un cable conducen.";
                    return "0 V";
                }
                float v = 380f * scale;
                why = scale < 0.999f
                    ? $"Salida del variador: la tensión baja junto con la frecuencia (V/f). A {DriveHz(r, b):0} Hz son ~{v:0} V."
                    : "Entre dos fases distintas: tensión de línea, 380 V.";
                return $"{v:0} V";
            }
            if ((rLive && bRef) || (bLive && rRef))
            {
                why = "Entre una fase y el neutro (o la tierra): tensión de fase, 220 V. Con esto se alimentan los comandos.";
                return $"{220f * scale:0} V";
            }
            if (!rLive && !bLive)
            {
                why = "No llega tensión a ninguno de los dos bornes: hay algo abierto antes (un interruptor, un contacto, un cable que falta).";
                return "0 V";
            }
            why = "Uno de los bornes no tiene tensión (está «en el aire»): falta un cable o hay un contacto abierto entre medio.";
            return "0 V";
        }

        private static int Phases(Source s)
        {
            int n = 0;
            if ((s & Source.L1) != 0) n++;
            if ((s & Source.L2) != 0) n++;
            if ((s & Source.L3) != 0) n++;
            return n;
        }

        // Salida de un variador: la tensión es proporcional a la frecuencia.
        private float DriveScale(Terminal t)
        {
            var o = t.Owner;
            if (o == null || o.Definition == null || o.Definition.Kind != ComponentKind.FrequencyDrive) return 1f;
            if (t.Label != "U" && t.Label != "V" && t.Label != "W") return 1f;
            return Mathf.Clamp01(_board.Drive(o.name).Hz / 50f);
        }

        private float DriveHz(Terminal a, Terminal b)
        {
            foreach (var t in new[] { a, b })
            {
                var o = t.Owner;
                if (o != null && o.Definition != null && o.Definition.Kind == ComponentKind.FrequencyDrive) return _board.Drive(o.name).Hz;
            }
            return 50f;
        }
    }
}
