using UnityEngine;
using UnityEngine.InputSystem;

namespace Tablero.Player
{
    /// <summary>
    /// Acciones de entrada del jugador (Input System). Definidas en código para no depender
    /// de un asset .inputactions mientras el esquema se estabiliza.
    /// </summary>
    public sealed class PlayerInput : MonoBehaviour
    {
        public InputAction Move { get; private set; }
        public InputAction Look { get; private set; }
        public InputAction Focus { get; private set; }
        public InputAction Exit { get; private set; }
        public InputAction Orbit { get; private set; }
        public InputAction Pan { get; private set; }
        public InputAction Zoom { get; private set; }
        public InputAction Sprint { get; private set; }

        private void Awake()
        {
            Move = new InputAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");

            Look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            Focus = new InputAction("Focus", InputActionType.Button, "<Keyboard>/e");
            Exit = new InputAction("Exit", InputActionType.Button, "<Keyboard>/escape");
            Exit.AddBinding("<Keyboard>/q");
            Orbit = new InputAction("Orbit", InputActionType.Button, "<Mouse>/rightButton");
            Pan = new InputAction("Pan", InputActionType.Button, "<Mouse>/middleButton");
            Zoom = new InputAction("Zoom", InputActionType.Value, "<Mouse>/scroll/y");
            Sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
        }

        private void OnEnable()
        {
            foreach (var action in All()) action.Enable();
        }

        private void OnDisable()
        {
            foreach (var action in All()) action.Disable();
        }

        private void OnDestroy()
        {
            foreach (var action in All()) action.Dispose();
        }

        private InputAction[] All() => new[] { Move, Look, Focus, Exit, Orbit, Pan, Zoom, Sprint };
    }
}
