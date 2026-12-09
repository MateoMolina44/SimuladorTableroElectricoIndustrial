using System;
using Tablero.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Herramienta destornillador: mantener clic izquierdo sobre un tornillo sube el torque;
    /// Shift + clic lo afloja. El tornillo gira visualmente y cambia de color según el ajuste.
    /// </summary>
    public sealed class ScrewdriverController : MonoBehaviour
    {
        public const float MaxTorqueNm = 2.5f;
        /// <summary>Rango considerado "bien ajustado" para la ayuda visual.</summary>
        public const float GoodMinNm = 1.2f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private ToolSelector _tools;
        [SerializeField] private UIDocument _ui;
        [SerializeField] private float _tightenRateNmPerS = 0.9f;
        [SerializeField] private float _loosenRateNmPerS = 1.5f;
        [SerializeField] private float _degreesPerNm = 540f;

        private MaterialPropertyBlock _block;
        private Vector2 _pressedAt;

        public Terminal Hovered { get; private set; }
        public Terminal Active { get; private set; }

        public event Action<Terminal> Tightened;

        private void OnEnable() => _tools.ToolChanged += OnToolChanged;

        private void OnDisable() => _tools.ToolChanged -= OnToolChanged;

        /// <summary>Con el destornillador en mano todos los tornillos muestran su estado de ajuste.</summary>
        private void OnToolChanged(ToolKind tool)
        {
            bool show = tool == ToolKind.Screwdriver;
            foreach (var t in FindObjectsByType<Terminal>(FindObjectsSortMode.None))
            {
                if (t.Owner == null || !t.Owner.IsMounted) continue;
                if (show) ApplyColor(t);
                else ResetColor(t);
            }
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || !_tools.IsActive(ToolKind.Screwdriver))
            {
                Hovered = null;
                Release();
                return;
            }

            Hovered = UiPointerGate.IsOverUi(_ui)
                ? null
                : TerminalPicker.Pick(_tools.CameraController.Camera.ScreenPointToRay(mouse.position.ReadValue()));

            if (mouse.leftButton.wasPressedThisFrame)
            {
                Active = Hovered;
                _pressedAt = mouse.position.ReadValue();
            }
            // Sin mover el mouse se sigue apretando, aunque la cámara se esté acomodando.
            bool moved = Active != Hovered && Vector2.Distance(mouse.position.ReadValue(), _pressedAt) > 40f;
            if (!mouse.leftButton.isPressed || moved)
            {
                if (Active != null && mouse.leftButton.wasReleasedThisFrame) Tightened?.Invoke(Active);
                Release();
                return;
            }
            if (Active == null || !Active.Owner.IsMounted) return;
            _tools.CameraController.Lean(Active.HeadPoint, LeanDegrees);

            bool loosen = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            float before = Active.TorqueNm;
            float delta = (loosen ? -_loosenRateNmPerS : _tightenRateNmPerS) * Time.deltaTime;
            float after = Mathf.Clamp(before + delta, 0f, MaxTorqueNm);
            if (Mathf.Approximately(before, after)) return;

            Active.SetTorque(after);
            // El tornillo gira sobre su propio eje: la normal del frente del aparato (sentido horario visto de frente al apretar).
            Active.transform.Rotate(Active.Owner.transform.forward, (after - before) * _degreesPerNm, Space.World);
            ApplyColor(Active);
        }

        private const float LeanDegrees = 34f;

        private void Release()
        {
            if (Active != null) _tools.CameraController.Lean(default, 0f);
            Active = null;
        }

        public static Color TorqueColor(float torqueNm)
        {
            if (torqueNm <= 0f) return new Color(0.85f, 0.2f, 0.15f);
            if (torqueNm < GoodMinNm) return Color.Lerp(new Color(0.9f, 0.45f, 0.1f), new Color(0.95f, 0.85f, 0.2f), torqueNm / GoodMinNm);
            return new Color(0.35f, 0.85f, 0.4f);
        }

        private void ResetColor(Terminal t)
        {
            _block ??= new MaterialPropertyBlock();
            var r = t.GetComponent<Renderer>();
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, new Color(0.8f, 0.8f, 0.78f));
            r.SetPropertyBlock(_block);
        }

        private void ApplyColor(Terminal t)
        {
            _block ??= new MaterialPropertyBlock();
            var r = t.GetComponent<Renderer>();
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, Color.Lerp(new Color(0.8f, 0.8f, 0.78f), TorqueColor(t.TorqueNm), 0.6f));
            r.SetPropertyBlock(_block);
        }
    }
}
