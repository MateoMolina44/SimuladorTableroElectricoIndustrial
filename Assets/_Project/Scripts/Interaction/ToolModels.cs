using Tablero.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Modelo 3D de la herramienta en uso: sigue al cursor sobre el tablero y reacciona a las acciones
    /// (la mano se cierra, el destornillador gira sobre el tornillo, la pinza de cable aprieta, la punta pincha).
    /// </summary>
    public sealed class ToolModels : MonoBehaviour
    {
        private const float DegreesPerNm = 540f;

        private ToolSelector _tools;
        private ScrewdriverController _screwdriver;
        private UIDocument _ui;
        private Transform _root, _spin;
        private readonly Transform[] _models = new Transform[4];
        private readonly Transform[] _fingers = new Transform[4];
        private Transform _jawL, _jawR, _thumb;
        private Renderer[] _probeColor;
        private float _grip, _lastTorque, _angle;
        private Terminal _lastTerminal;

        public void Init(ToolSelector tools, ScrewdriverController screwdriver, UIDocument ui)
        {
            _tools = tools;
            _screwdriver = screwdriver;
            _ui = ui;
            _root = new GameObject("Tool In Hand").transform;
            _root.SetParent(transform, false);
            BuildHand();
            BuildScrewdriver();
            BuildPliers();
            BuildProbe();
        }

        private Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>Pieza primitiva. Unidades del modelo: la punta de trabajo está en el origen y el cuerpo va hacia +Y.</summary>
        private static Renderer Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Color color, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            // Cilindro y cápsula de Unity miden 2 de alto.
            if (type == PrimitiveType.Cylinder || type == PrimitiveType.Capsule) size.y *= 0.5f;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.material.color = color;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        private static readonly Color Steel = new Color(0.72f, 0.74f, 0.78f);
        private static readonly Color Orange = new Color(0.95f, 0.5f, 0.1f);
        private static readonly Color Dark = new Color(0.1f, 0.1f, 0.12f);
        private static readonly Color Glove = new Color(0.85f, 0.62f, 0.25f);

        private void BuildHand()
        {
            var m = _models[(int)ToolKind.Hand] = Group("Hand", _root);
            Part(m, PrimitiveType.Cube, new Vector3(0f, 0.52f, 0f), new Vector3(0.34f, 0.3f, 0.12f), Glove);
            Part(m, PrimitiveType.Cylinder, new Vector3(0f, 0.8f, 0f), new Vector3(0.28f, 0.28f, 0.14f), Dark);
            for (int i = 0; i < 4; i++)
            {
                var pivot = _fingers[i] = Group("Finger", m);
                pivot.localPosition = new Vector3(-0.127f + i * 0.085f, 0.4f, 0f);
                float len = i == 0 ? 0.4f : i == 3 ? 0.28f : 0.34f;
                Part(pivot, PrimitiveType.Capsule, new Vector3(0f, -len * 0.5f, 0f), new Vector3(0.075f, len, 0.075f), Glove);
            }
            _thumb = Group("Thumb", m);
            _thumb.localPosition = new Vector3(-0.17f, 0.58f, 0f);
            Part(_thumb, PrimitiveType.Capsule, new Vector3(-0.07f, -0.11f, 0f), new Vector3(0.09f, 0.28f, 0.09f), Glove, new Vector3(0f, 0f, -35f));
        }

        private void BuildScrewdriver()
        {
            var m = _models[(int)ToolKind.Screwdriver] = Group("Screwdriver", _root);
            _spin = Group("Spin", m);
            Part(_spin, PrimitiveType.Cube, new Vector3(0f, 0.04f, 0f), new Vector3(0.07f, 0.08f, 0.018f), Steel);
            Part(_spin, PrimitiveType.Cylinder, new Vector3(0f, 0.32f, 0f), new Vector3(0.055f, 0.5f, 0.055f), Steel);
            Part(_spin, PrimitiveType.Cylinder, new Vector3(0f, 0.6f, 0f), new Vector3(0.14f, 0.08f, 0.14f), Dark);
            Part(_spin, PrimitiveType.Capsule, new Vector3(0f, 0.86f, 0f), new Vector3(0.18f, 0.5f, 0.18f), Orange);
            // Franjas para que se note el giro.
            for (int i = 0; i < 3; i++)
            {
                var q = Quaternion.Euler(0f, i * 120f, 0f);
                Part(_spin, PrimitiveType.Cube, q * new Vector3(0f, 0.86f, 0.088f), new Vector3(0.045f, 0.3f, 0.02f), Dark,
                    new Vector3(0f, i * 120f, 0f));
            }
        }

        private void BuildPliers()
        {
            var m = _models[(int)ToolKind.Wire] = Group("Pliers", _root);
            _jawL = Group("Jaw L", m);
            _jawR = Group("Jaw R", m);
            foreach (var (jaw, side) in new[] { (_jawL, -1f), (_jawR, 1f) })
            {
                jaw.localPosition = new Vector3(0f, 0.35f, 0f);
                Part(jaw, PrimitiveType.Cube, new Vector3(side * 0.035f, -0.18f, 0f), new Vector3(0.055f, 0.36f, 0.06f), Steel);
                Part(jaw, PrimitiveType.Capsule, new Vector3(-side * 0.09f, 0.34f, 0f), new Vector3(0.09f, 0.66f, 0.09f), Orange,
                    new Vector3(0f, 0f, side * 14f));
            }
            Part(m, PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(0.11f, 0.09f, 0.11f), Dark, new Vector3(90f, 0f, 0f));
        }

        private void BuildProbe()
        {
            var m = _models[(int)ToolKind.Multimeter] = Group("Probe", _root);
            var red = new Color(0.85f, 0.08f, 0.06f);
            Part(m, PrimitiveType.Cylinder, new Vector3(0f, 0.14f, 0f), new Vector3(0.03f, 0.28f, 0.03f), Steel);
            _probeColor = new[]
            {
                Part(m, PrimitiveType.Cylinder, new Vector3(0f, 0.3f, 0f), new Vector3(0.16f, 0.05f, 0.16f), red),
                Part(m, PrimitiveType.Capsule, new Vector3(0f, 0.62f, 0f), new Vector3(0.11f, 0.66f, 0.11f), red),
            };
            Part(m, PrimitiveType.Cylinder, new Vector3(0f, 1.05f, 0f), new Vector3(0.035f, 0.24f, 0.035f), Dark);
        }

        private void LateUpdate()
        {
            var mouse = Mouse.current;
            bool show = _tools != null && mouse != null && _tools.InBoardView && !UiPointerGate.IsOverUi(_ui);
            Vector2 screen = show ? mouse.position.ReadValue() : default;
            var cam = show ? _tools.CameraController.Camera : null;
            show = show && cam.pixelRect.Contains(screen);
            Vector3 tip = default;
            show = show && _tools.CameraController.BoardPoint(screen, out tip);
            _root.gameObject.SetActive(show);
            if (!show) return;

            var kind = _tools.Current;
            for (int i = 0; i < _models.Length; i++) _models[i].gameObject.SetActive(i == (int)kind);
            bool pressed = mouse.leftButton.isPressed;
            _grip = Mathf.MoveTowards(_grip, pressed ? 1f : 0f, Time.deltaTime * 8f);

            // Sobre un tornillo la punta se apoya en él (también mientras se gira).
            Terminal term = _screwdriver != null ? _screwdriver.Active ?? _screwdriver.Hovered : null;
            if (kind == ToolKind.Screwdriver && term != null) tip = term.transform.position;

            float span = _tools.CameraController.Span;
            float size = Mathf.Clamp(span * 0.2f, 0.045f, 0.22f);
            // El cuerpo se inclina hacia abajo a la derecha de la pantalla, así no tapa la punta.
            Vector3 axis = new Vector3(0.55f, 0.65f, -0.5f).normalized;
            float hover = kind == ToolKind.Screwdriver && term != null ? 0.03f : 0.16f;
            tip += Vector3.up * (size * hover * (1f - _grip));
            _root.position = tip;
            _root.rotation = Quaternion.FromToRotation(Vector3.up, axis);
            _root.localScale = Vector3.one * size;

            if (kind == ToolKind.Screwdriver) Spin(term);
            if (kind == ToolKind.Hand)
            {
                for (int i = 0; i < _fingers.Length; i++) _fingers[i].localRotation = Quaternion.Euler(_grip * 75f, 0f, 0f);
                _thumb.localRotation = Quaternion.Euler(0f, 0f, _grip * 35f);
            }
            if (kind == ToolKind.Wire)
            {
                float open = Mathf.Lerp(9f, 0f, _grip);
                _jawL.localRotation = Quaternion.Euler(0f, 0f, -open);
                _jawR.localRotation = Quaternion.Euler(0f, 0f, open);
            }
        }

        /// <summary>El destornillador gira sobre su eje lo mismo que el tornillo (según el torque que va tomando).</summary>
        private void Spin(Terminal term)
        {
            if (term != null && term == _lastTerminal) _angle += (term.TorqueNm - _lastTorque) * DegreesPerNm;
            _lastTerminal = term;
            if (term != null) _lastTorque = term.TorqueNm;
            _spin.localRotation = Quaternion.Euler(0f, _angle, 0f);
        }

        /// <summary>Color de la punta del multímetro: la que toca poner ahora.</summary>
        public void SetProbe(bool black)
        {
            foreach (var r in _probeColor) r.material.color = black ? Dark : new Color(0.85f, 0.08f, 0.06f);
        }
    }
}
