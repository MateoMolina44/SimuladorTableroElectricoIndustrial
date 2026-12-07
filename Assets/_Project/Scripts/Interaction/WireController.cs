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
    /// Herramienta cable: arrastrar (o clic y clic) de un borne a otro; sección y color salen solos. Supr sobre un cable lo quita. Esc cancela.
    /// Si una pieza se desmonta, sus cables se desconectan.
    /// </summary>
    public sealed class WireController : MonoBehaviour
    {
        private enum State { Idle, PickingSecond }

        [SerializeField] private ToolSelector _tools;
        [SerializeField] private UIDocument _ui;
        [SerializeField] private Material _wireMaterial;
        [SerializeField] private Transform _wiresRoot;
        [SerializeField] private BoardSimulation _board;

        private State _state;
        private Terminal _first;
        private MeshFilter _preview;
        private MeshRenderer _previewRenderer;
        private readonly CableRope _rope = new CableRope { MaxLength = MaxCable };
        /// <summary>Largo máximo de conductor que se puede desenrollar desde el borne (m).</summary>
        public const float MaxCable = 1.2f;
        private Vector3 _hand;
        public bool AtMaxLength => _state != State.Idle && _rope.AtMax;
        private bool _armedSecond;

        private float _lastSection = 2.5f;

        /// <summary>La guía recomienda sección y función para un par de bornes (preselección del popup).</summary>
        public delegate bool RecommendFn(Terminal a, Terminal b, out float section, out ConductorRole role);
        public RecommendFn Recommend;
        private bool _dragging;

        public Terminal Hovered { get; private set; }
        public Terminal First => _first;

        /// <summary>Borne al que debería ir el cable que se tomó en <c>first</c> (lo da la guía); null si no se sabe.</summary>
        public Func<Terminal, Terminal> ExpectedReceiver;
        /// <summary>Momento del último cable conectado (la guía espera antes de ir al siguiente).</summary>
        public float LastConnectedAt { get; private set; } = -10f;

        // Zoom automático de cada conexión: acercar al emisor (lo hace la guía) → alejar al tomar el cable →
        // acercar al receptor cuando el cursor llega → alejar para ver el cable terminado.
        private const float NearSpan = 0.4f;
        private const float ReceiverPx = 45f;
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
            _preview = go.AddComponent<MeshFilter>();
            _previewRenderer = go.AddComponent<MeshRenderer>();
            _previewRenderer.sharedMaterial = _wireMaterial;
            _previewRenderer.enabled = false;
        }

        /// <summary>Dibuja el cable en la mano con el mismo aspecto que los ya conectados.</summary>
        private void SetPreview(Terminal to, Vector3 cursor)
        {
            if (_first == null || CableDucts.Active == null) return;
            _rope.Follow(cursor, to, Time.deltaTime);
            var old = _preview.sharedMesh;
            _preview.sharedMesh = WireMeshBuilder.Tube(_rope.P.ToArray(), _rope.Radius, 8, _preview.transform);
            if (old != null) Destroy(old);
            var c = Wire.RoleColor(GuessRole(_first));
            if (_rope.AtMax && to == null) c = Color.Lerp(c, new Color(1f, 0.2f, 0.1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 10f));
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", c);
            _previewRenderer.SetPropertyBlock(block);
        }

        private void OnEnable() => DinMountable.MountChanged += OnMountChanged;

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

            bool overUi = UiPointerGate.IsOverUi(_ui);
            Ray ray = _tools.CameraController.Camera.ScreenPointToRay(mouse.position.ReadValue());
            Hovered = overUi ? null : TerminalPicker.Pick(ray)
                ?? TerminalPicker.PickNear(_tools.CameraController.Camera, mouse.position.ReadValue(), 8f);
            if (Hovered != null && (Hovered.Owner == null || !Hovered.Owner.IsMounted)) Hovered = null;

            if (Keyboard.current.escapeKey.wasPressedThisFrame) Cancel();

            if (_state == State.PickingSecond)
            {
                Vector3 cursor = _tools.CameraController.BoardPoint(mouse.position.ReadValue(), out Vector3 bp)
                    ? bp + Vector3.up * 0.02f
                    : ray.GetPoint(Vector3.Distance(ray.origin, _first.transform.position));
                _hand = cursor;
                // El cable sigue maleable mientras se lo lleva; queda fijo recién al soltar sobre el borne.
                SetPreview(null, cursor);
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
                ConnectTo(Hovered);
                return;
            }

            if (!mouse.leftButton.wasPressedThisFrame) return;

            if (_state == State.Idle && Hovered != null && Wire.CountAt(Hovered) < Wire.MaxWiresPerTerminal)
            {
                _first = Hovered;
                _state = State.PickingSecond;
                _armedSecond = true;
                _dragging = true;
                _rope.Radius = 0.0018f;
                _rope.Begin(_first);
                _previewRenderer.enabled = true;
                SetPreview(null, _first.transform.position);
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
            _first = null;
            _armedSecond = false;
            _dragging = false;
            _previewRenderer.enabled = false;
        }

        /// <summary>Conecta con la sección y el color que corresponden (los que indica la guía) y el pelado correcto.</summary>
        private void ConnectTo(Terminal second)
        {
            float section = _lastSection;
            var role = GuessRole(_first);
            if (Recommend != null && Recommend(_first, second, out float sec, out ConductorRole r)) { section = sec; role = r; }
            else if (role == ConductorRole.Control) section = 1.5f;
            _rope.Follow(_hand, second, 1f);
            var wire = Connect(_first, second, section, role, StripLength.Correct);
            if (_rope.Count >= 4) wire.AdoptPath(_rope.P);   // queda como lo acomodó el usuario
            // Alejar para ver el cable terminado; la guía después acerca al próximo borne.
            Frame(_first.transform.position, second.transform.position);
            LastConnectedAt = Time.time;
            Cancel();
        }
    }
}
