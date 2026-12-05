using System;
using System.Collections.Generic;
using System.Linq;
using Tablero.Board;
using Tablero.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Herramienta cable: clic en un borne, clic en otro y se abre un popup para elegir sección,
    /// función/color y pelado. Supr sobre un cable lo quita. Esc cancela.
    /// Si una pieza se desmonta, sus cables se desconectan.
    /// </summary>
    public sealed class WireController : MonoBehaviour
    {
        private enum State { Idle, PickingSecond, Popup }

        [SerializeField] private ToolSelector _tools;
        [SerializeField] private UIDocument _ui;
        [SerializeField] private Material _wireMaterial;
        [SerializeField] private Transform _wiresRoot;
        [SerializeField] private BoardSimulation _board;

        private State _state;
        private Terminal _first;
        private Terminal _second;
        private LineRenderer _preview;
        private bool _armedSecond;

        private VisualElement _popup;
        private Label _popupTitle;
        private DropdownField _section;
        private DropdownField _role;
        private DropdownField _strip;

        private float _lastSection = 2.5f;
        private StripLength _lastStrip = StripLength.Correct;

        /// <summary>La guía recomienda sección y función para un par de bornes (preselección del popup).</summary>
        public delegate bool RecommendFn(Terminal a, Terminal b, out float section, out ConductorRole role);
        public RecommendFn Recommend;
        private Label _popupAdvice;
        private bool _dragging;

        public Terminal Hovered { get; private set; }
        public Terminal First => _first;
        public bool PopupOpen => _state == State.Popup;

        /// <summary>Borne al que debería ir el cable que se tomó en <c>first</c> (lo da la guía); null si no se sabe.</summary>
        public Func<Terminal, Terminal> ExpectedReceiver;
        /// <summary>Momento del último cable conectado (la guía espera antes de ir al siguiente).</summary>
        public float LastConnectedAt { get; private set; } = -10f;

        // Zoom automático de cada conexión: acercar al emisor (lo hace la guía) → alejar al tomar el cable →
        // acercar al receptor cuando el cursor llega → alejar para ver el cable terminado.
        private const float NearSpan = 0.3f;
        private const float ReceiverPx = 110f;
        private bool _receiverZoomed;

        private TableCamera Cam => _tools.CameraController;

        private void ZoomOutForWire()
        {
            _receiverZoomed = false;
            var to = ExpectedReceiver?.Invoke(_first);
            if (to != null)
            {
                Frame(_first.transform.position, to.transform.position);
                return;
            }
            Cam.ZoomAt(_first.transform.position, Mathf.Max(Cam.Span * 1.8f, 0.7f));
        }

        private void ZoomToReceiver(Vector2 mouse)
        {
            if (_receiverZoomed || _first == null) return;
            var to = ExpectedReceiver?.Invoke(_first);
            Terminal target = null;
            if (to != null)
            {
                Vector3 sp = Cam.Camera.WorldToScreenPoint(to.transform.position);
                if (sp.z > 0f && Vector2.Distance(mouse, sp) < ReceiverPx) target = to;
            }
            else if (Hovered != null && Hovered != _first) target = Hovered;
            if (target == null || Cam.Span <= NearSpan * 1.1f) return;
            _receiverZoomed = true;
            Cam.ZoomAt(target.transform.position, NearSpan);
        }

        private void Frame(Vector3 a, Vector3 b)
        {
            float span = Mathf.Clamp(Vector3.Distance(a, b) * 1.9f + 0.15f, 0.4f, 2.2f);
            Cam.FocusOn((a + b) * 0.5f, span);
        }

        private void Awake()
        {
            var go = new GameObject("Wire Preview");
            go.transform.SetParent(transform, false);
            _preview = go.AddComponent<LineRenderer>();
            _preview.sharedMaterial = _wireMaterial;
            _preview.widthMultiplier = 0.0035f;
            _preview.numCornerVertices = 3;
            _preview.positionCount = PreviewPoints;
            _preview.enabled = false;
        }

        private const int PreviewPoints = 24;

        /// <summary>
        /// Cable "en la mano": sale del borne por la ranura de la canaleta, va por adentro y sale hacia el cursor
        /// (o hasta el borne apuntado), siempre por encima de la placa.
        /// </summary>
        private void SetPreview(Terminal to, Vector3 cursor)
        {
            var ducts = CableDucts.Active;
            if (ducts != null && _first != null)
            {
                var path = to != null ? ducts.Route(_first, to, 0) : ducts.RouteToPoint(_first, cursor, 0);
                _preview.positionCount = path.Count;
                _preview.SetPositions(path.ToArray());
                return;
            }
            _preview.positionCount = PreviewPoints;
            SetSag(_first.transform.position, to != null ? to.transform.position : cursor);
        }

        private void SetSag(Vector3 a, Vector3 b)
        {
            float d = Vector3.Distance(a, b);
            float sag = Mathf.Min(d * 0.3f, 0.06f);
            for (int i = 0; i < PreviewPoints; i++)
            {
                float t = i / (float)(PreviewPoints - 1);
                Vector3 p = Vector3.Lerp(a, b, t);
                p += Vector3.down * (sag * 4f * t * (1f - t));
                _preview.SetPosition(i, p);
            }
        }

        private void OnEnable() => DinMountable.MountChanged += OnMountChanged;

        // En Start: CatalogPanel limpia la raíz del HUD en su OnEnable.
        private void Start() => BuildPopup();

        private void OnDisable() => DinMountable.MountChanged -= OnMountChanged;

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (!_tools.IsActive(ToolKind.Wire) || (_board != null && _board.Energized))
            {
                if (_state != State.Idle) Cancel();
                Hovered = null;
                return;
            }
            if (_state == State.Popup) return;

            bool overUi = UiPointerGate.IsOverUi(_ui);
            Ray ray = _tools.CameraController.Camera.ScreenPointToRay(mouse.position.ReadValue());
            Hovered = overUi ? null : TerminalPicker.Pick(ray)
                ?? TerminalPicker.PickNear(_tools.CameraController.Camera, mouse.position.ReadValue(), 16f);
            if (Hovered != null && (Hovered.Owner == null || !Hovered.Owner.IsMounted)) Hovered = null;

            if (Keyboard.current.escapeKey.wasPressedThisFrame) Cancel();

            if (_state == State.PickingSecond)
            {
                Vector3 cursor = _tools.CameraController.BoardPoint(mouse.position.ReadValue(), out Vector3 bp)
                    ? bp + Vector3.up * 0.03f
                    : ray.GetPoint(Vector3.Distance(ray.origin, _first.transform.position));
                SetPreview(Hovered, cursor);
                ZoomToReceiver(mouse.position.ReadValue());
            }

            if (!overUi && Keyboard.current.deleteKey.wasPressedThisFrame
                && Physics.Raycast(ray, out RaycastHit hit, 5f) && hit.collider.TryGetComponent(out Wire wire))
            {
                Destroy(wire.gameObject);
            }

            if (overUi) return;

            // Arrastrar de un borne a otro (o clic en uno y clic en el otro). El segundo borne se confirma al SOLTAR:
            // si el popup apareciera con el botón apretado, UI Toolkit tomaría la liberación como clic sobre sus botones.
            if (_state == State.PickingSecond && mouse.leftButton.wasReleasedThisFrame && _armedSecond)
            {
                _armedSecond = false;
                bool wasDrag = _dragging;
                _dragging = false;
                if (Hovered == _first) return; // clic simple: queda esperando el segundo borne
                if (Hovered == null) { if (wasDrag) Cancel(); return; }
                if (Wire.Exists(_first, Hovered) || Wire.CountAt(Hovered) >= Wire.MaxWiresPerTerminal) return;
                _second = Hovered;
                OpenPopup();
                return;
            }

            if (!mouse.leftButton.wasPressedThisFrame) return;

            if (_state == State.Idle && Hovered != null && Wire.CountAt(Hovered) < Wire.MaxWiresPerTerminal)
            {
                _first = Hovered;
                _state = State.PickingSecond;
                _armedSecond = true;
                _dragging = true;
                _preview.enabled = true;
                _preview.startColor = _preview.endColor = Wire.RoleColor(GuessRole(_first));
                ZoomOutForWire();
            }
            else if (_state == State.PickingSecond)
            {
                _armedSecond = true;
            }
        }

        /// <summary>Crea un cable directamente (usado por el popup y por escenarios/tests).</summary>
        public Wire Connect(Terminal a, Terminal b, float sectionMm2, ConductorRole role, StripLength strip)
        {
            var go = new GameObject("Wire", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_wiresRoot, false);
            var wire = go.AddComponent<Wire>();
            wire.Setup(a, b, sectionMm2, role, strip, _wireMaterial);
            return wire;
        }

        /// <summary>Función sugerida según la marca del borne (1/2 → L1, 3/4 → L2, 5/6 → L3...).</summary>
        public static ConductorRole GuessRole(Terminal t)
        {
            switch (t.Label)
            {
                case "1": case "2": return ConductorRole.L1;
                case "3": case "4": return ConductorRole.L2;
                case "5": case "6": return ConductorRole.L3;
                case "N": return ConductorRole.Neutral;
                case "PE": return ConductorRole.ProtectiveEarth;
                default: return ConductorRole.Control;
            }
        }

        private void OnMountChanged(DinMountable piece)
        {
            if (piece.IsMounted) return;
            foreach (var w in Wire.All.Where(w => piece.Terminals.Any(w.Touches)).ToList())
            {
                Destroy(w.gameObject);
            }
        }

        private void Cancel()
        {
            _state = State.Idle;
            _first = _second = null;
            _armedSecond = false;
            _dragging = false;
            _preview.enabled = false;
            if (_popup != null) _popup.style.display = DisplayStyle.None;
        }

        // ---------- Popup (UI Toolkit) ----------

        private void BuildPopup()
        {
            var root = _ui.rootVisualElement;
            _popup = new VisualElement { name = "wire-popup" };
            _popup.AddToClassList("tb-panel");
            _popupTitle = new Label { name = "wire-popup-title" };
            _popup.Add(_popupTitle);

            _section = new DropdownField("Sección", Wire.Sections.Select(s => $"{s:0.#} mm²").ToList(), 1);
            _role = new DropdownField("Función", System.Enum.GetValues(typeof(ConductorRole)).Cast<ConductorRole>()
                .Select(Wire.RoleName).ToList(), 0);
            _strip = new DropdownField("Pelado", new List<string> { "Corto (3 mm)", "Correcto (10 mm)", "Largo (18 mm)" }, 1);
            _popupAdvice = new Label { name = "wire-popup-advice" };
            _popup.Add(_popupAdvice);
            _popup.Add(_section);
            _popup.Add(_role);
            _popup.Add(_strip);

            var buttons = new VisualElement { name = "wire-popup-buttons" };
            var ok = new Button(Confirm) { text = "Conectar" };
            ok.AddToClassList("tb-tool--active");
            ok.AddToClassList("tb-tool");
            var cancel = new Button(Cancel) { text = "Cancelar" };
            cancel.AddToClassList("tb-tool");
            buttons.Add(cancel);
            buttons.Add(ok);
            _popup.Add(buttons);

            _popup.style.display = DisplayStyle.None;
            root.Add(_popup);
        }

        private void OpenPopup()
        {
            _state = State.Popup;
            SetPreview(_second, _second.transform.position);
            float est = Vector3.Distance(_first.transform.position, _second.transform.position) * 1.4f + 0.06f;
            _popupTitle.text = $"Cable {_first.Address} → {_second.Address}  (~{est * 100f:0} cm)";
            _section.index = System.Array.IndexOf(Wire.Sections, _lastSection);
            _role.index = (int)GuessRole(_first);
            _strip.index = (int)StripLength.Correct;
            if (Recommend != null && Recommend(_first, _second, out float sec, out ConductorRole role))
            {
                _section.index = Mathf.Max(0, System.Array.IndexOf(Wire.Sections, sec));
                _role.index = (int)role;
                _popupAdvice.text = $"La guía recomienda: {sec:0.#} mm² · {Wire.RoleName(role)} · pelado correcto (10 mm).";
                _popupAdvice.style.display = DisplayStyle.Flex;
            }
            else
            {
                _popupAdvice.text = "Sección: potencia 2,5 mm², comando 1,5 mm². Color según la fase. Pelado: el cobre justo dentro del borne.";
                _popupAdvice.style.display = DisplayStyle.Flex;
            }
            _popup.style.display = DisplayStyle.Flex;
        }

        private void Confirm()
        {
            _lastSection = Wire.Sections[Mathf.Max(0, _section.index)];
            _lastStrip = (StripLength)_strip.index;
            Connect(_first, _second, _lastSection, (ConductorRole)_role.index, _lastStrip);
            // Alejar para ver el cable terminado; la guía después acerca al próximo borne.
            Frame(_first.transform.position, _second.transform.position);
            LastConnectedAt = Time.time;
            Cancel();
        }
    }
}
