using Tablero.Board;
using Tablero.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Térmica general: una caja con un interruptor de tres polos al costado derecho del tablero. Un clic sube la
    /// palanca y energiza; otro la baja. La mirilla queda roja con tensión y verde sin tensión.
    /// </summary>
    public sealed class MainBreaker : MonoBehaviour
    {
        private static readonly Vector3 Position = new Vector3(0.568f, 0.9f, 0.02f);   // sobre la mesa, a la derecha
        private const float Width = 0.105f, Height = 0.15f, Depth = 0.17f;

        public static MainBreaker Instance { get; private set; }

        public bool Hovered { get; private set; }
        public Bounds Bounds => _collider != null ? _collider.bounds : new Bounds(Position, Vector3.zero);

        private BoardSimulation _board;
        private ToolSelector _tools;
        private UIDocument _ui;
        private BoxCollider _collider;
        private Transform _root, _lever;
        private Renderer _window, _frame;
        private TextMesh _state;
        private float _on;

        public void Init(BoardSimulation board, ToolSelector tools, UIDocument ui)
        {
            _board = board;
            _tools = tools;
            _ui = ui;
            Instance = this;
            TableCamera.MinOverviewSpan = 1.56f;
            FindFirstObjectByType<TableCamera>()?.Overview(true);
            Build();
        }

        private void Build()
        {
            _root = new GameObject("Main Breaker").transform;
            _root.position = Position;
            _collider = _root.gameObject.AddComponent<BoxCollider>();
            _collider.center = new Vector3(0f, Height * 0.5f + 0.015f, 0f);
            _collider.size = new Vector3(Width, Height + 0.03f, Depth);

            // Caja, tapa y caño hacia el gabinete.
            Model3D.Part(_root, PrimitiveType.Cube, new Vector3(0f, Height * 0.5f, 0f), new Vector3(Width, Height, Depth), Model3D.Grey, shadows: true);
            _frame = Model3D.Part(_root, PrimitiveType.Cube, new Vector3(0f, Height + 0.002f, 0f), new Vector3(Width - 0.012f, 0.004f, Depth - 0.012f), Model3D.Dark);
            Model3D.Part(_root, PrimitiveType.Cylinder, new Vector3(-Width * 0.5f - 0.018f, Height * 0.7f, -0.03f), new Vector3(0.022f, 0.045f, 0.022f),
                Model3D.Dark, new Vector3(0f, 0f, 90f));

            // Cuerpo de la térmica: tres polos con sus tornillos.
            float top = Height + 0.016f;
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.027f;
                Model3D.Part(_root, PrimitiveType.Cube, new Vector3(x, top - 0.004f, 0f), new Vector3(0.0255f, 0.024f, 0.1f), Model3D.White, shadows: true);
                foreach (float z in new[] { -0.041f, 0.041f })
                    Model3D.Part(_root, PrimitiveType.Cylinder, new Vector3(x, top + 0.009f, z), new Vector3(0.009f, 0.002f, 0.009f), Model3D.Steel);
            }
            _window = Model3D.Part(_root, PrimitiveType.Cube, new Vector3(0f, top + 0.0085f, -0.028f), new Vector3(0.06f, 0.002f, 0.007f), Color.green);

            // Palanca: se desliza y se inclina al accionarla.
            _lever = Model3D.Group("Lever", _root, new Vector3(0f, top + 0.006f, 0.004f));
            Model3D.Part(_lever, PrimitiveType.Cube, new Vector3(0f, 0.011f, 0f), new Vector3(0.07f, 0.022f, 0.014f), Model3D.Dark, shadows: true);
            Model3D.Part(_lever, PrimitiveType.Cylinder, new Vector3(0f, 0.023f, 0f), new Vector3(0.014f, 0.074f, 0.014f), Model3D.Red, new Vector3(0f, 0f, 90f));

            Model3D.Text(_root, new Vector3(0f, Height + 0.006f, 0.066f), 0.017f, Color.white).text = "GENERAL";
            _state = Model3D.Text(_root, new Vector3(0f, Height + 0.006f, -0.066f), 0.017f, Color.white);
        }

        private void Update()
        {
            if (_root == null) return;
            var mouse = Mouse.current;
            var cam = _tools != null && _tools.CameraController != null ? _tools.CameraController.Camera : null;
            Hovered = mouse != null && cam != null && _tools.InBoardView && !UiPointerGate.IsOverUi(_ui)
                      && _collider.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()), out _, 20f);
            if (Hovered && mouse.leftButton.wasPressedThisFrame) _board.SetEnergized(!_board.Energized);

            bool energized = _board.Energized;
            _on = Mathf.MoveTowards(_on, energized ? 1f : 0f, Time.unscaledDeltaTime * 7f);
            float k = Mathf.SmoothStep(0f, 1f, _on);
            var p = _lever.localPosition;
            p.z = Mathf.Lerp(-0.012f, 0.022f, k);
            _lever.localPosition = p;
            _lever.localRotation = Quaternion.Euler(Mathf.Lerp(-28f, 28f, k), 0f, 0f);
            _window.material.color = energized ? Model3D.Red : new Color(0.15f, 0.75f, 0.25f);
            _frame.material.color = Hovered ? Model3D.Yellow : Model3D.Dark;
            _state.text = energized ? "I  ON" : "O  OFF";
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
            if (Instance == this) Instance = null;
        }
    }
}
