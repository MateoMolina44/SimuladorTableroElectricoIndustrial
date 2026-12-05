using System;
using Tablero.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tablero.Interaction
{
    public enum ToolKind { Hand, Screwdriver, Wire, Multimeter }

    /// <summary>Herramienta activa sobre la mesa. Teclas 1 = mano, 2 = destornillador, 3 = cable.</summary>
    public sealed class ToolSelector : MonoBehaviour
    {
        [SerializeField] private TableCamera _camera;

        public ToolKind Current { get; private set; } = ToolKind.Hand;
        public TableCamera CameraController => _camera;
        public bool InBoardView => _camera != null && _camera.isActiveAndEnabled;

        public event Action<ToolKind> ToolChanged;

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !InBoardView) return;
            if (kb.digit1Key.wasPressedThisFrame) Select(ToolKind.Hand);
            else if (kb.digit2Key.wasPressedThisFrame) Select(ToolKind.Screwdriver);
            else if (kb.digit3Key.wasPressedThisFrame) Select(ToolKind.Wire);
            else if (kb.digit4Key.wasPressedThisFrame) Select(ToolKind.Multimeter);
        }

        public void Select(ToolKind tool)
        {
            if (tool == Current) return;
            Current = tool;
            ToolChanged?.Invoke(tool);
        }

        public bool IsActive(ToolKind tool) => InBoardView && Current == tool;
    }
}
