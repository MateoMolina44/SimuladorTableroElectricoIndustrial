using Tablero.Board;
using Tablero.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Térmica general: una caja con un interruptor de tres polos al costado izquierdo del tablero. Un clic sube la
    /// palanca y energiza; otro la baja. El rótulo queda rojo con tensión y verde sin tensión.
    /// </summary>
    public sealed class MainBreaker : MonoBehaviour
    {
        private static readonly Vector3 Position = new Vector3(-0.568f, 0.9f, 0.02f);  // sobre la mesa, a la izquierda (a la derecha va el multímetro)
        private const float Width = 0.105f, Height = 0.05f, Depth = 0.2f;
        private const float BreakerHeight = 0.12f, LeverThrow = 48f;

        public static MainBreaker Instance { get; private set; }

        public bool Hovered { get; private set; }
        public Bounds Bounds => _collider != null ? _collider.bounds : new Bounds(Position, Vector3.zero);

        private BoardSimulation _board;
        private ToolSelector _tools;
        private UIDocument _ui;
        private BoxCollider _collider;
        private Transform _root, _lever;
        private Renderer _frame;
        private Quaternion _leverRest;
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
            _collider.center = new Vector3(0f, (Height + BreakerHeight) * 0.5f, 0f);
            _collider.size = new Vector3(Width, Height + BreakerHeight, Depth);

            // Caja, tapa y caño hacia el gabinete.
            Model3D.Part(_root, PrimitiveType.Cube, new Vector3(0f, Height * 0.5f, 0f), new Vector3(Width, Height, Depth), Model3D.Grey, shadows: true);
            _frame = Model3D.Part(_root, PrimitiveType.Cube, new Vector3(0f, Height + 0.002f, 0f), new Vector3(Width - 0.01f, 0.004f, Depth - 0.01f), Model3D.Dark);
            Model3D.Part(_root, PrimitiveType.Cylinder, new Vector3(Width * 0.5f + 0.018f, Height * 0.6f, -0.03f), new Vector3(0.022f, 0.045f, 0.022f),
                Model3D.Dark, new Vector3(0f, 0f, 90f));

            // Térmica tripolar «YCB7-63N» de cncelectric (CC BY 4.0), con la palanca como pieza aparte.
            var prefab = Resources.Load<GameObject>("Models3D/Breaker");
            if (prefab != null)
            {
                var model = Instantiate(prefab, _root, false);
                model.transform.localPosition = new Vector3(0f, Height + 0.004f, 0f);
                _lever = model.transform.Find("Lever");
                if (_lever != null) _leverRest = _lever.localRotation;
            }

            Model3D.Text(_root, new Vector3(0f, Height + 0.006f, 0.09f), 0.013f, Color.white).text = "GENERAL";
            _state = Model3D.Text(_root, new Vector3(0f, Height + 0.006f, -0.088f), 0.013f, Color.white);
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
            if (_lever != null) _lever.localRotation = Quaternion.Euler(LeverThrow * k, 0f, 0f) * _leverRest;
            _frame.material.color = Hovered ? Model3D.Yellow : Model3D.Dark;
            _state.text = energized ? "ON" : "OFF";
            _state.color = energized ? new Color(1f, 0.35f, 0.3f) : new Color(0.4f, 0.95f, 0.45f);
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
            if (Instance == this) Instance = null;
        }
    }
}
