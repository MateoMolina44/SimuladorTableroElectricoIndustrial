using Tablero.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Herramientas de mano en 3D. Destornillador: sigue al cursor, encastra la punta en la cabeza del tornillo y gira
    /// con él mientras se aprieta. Alicate: acompaña al cable y cierra las mordazas al tomarlo.
    /// (El multímetro tiene su propio modelo, <see cref="MultimeterModel"/>.)
    /// </summary>
    public sealed class ToolModels : MonoBehaviour
    {
        private const float DegreesPerNm = 540f;

        private ToolSelector _tools;
        private UIDocument _ui;
        private ScrewdriverController _screwdriver;
        private WireController _wires;
        private Transform _root, _driver, _spin, _pliers, _jawL, _jawR;
        private float _grip, _lastTorque, _angle, _engage;
        private Terminal _lastTerminal;
        private Vector3 _tip;
        private bool _wasShown;

        public void Init(ToolSelector tools, UIDocument ui)
        {
            _tools = tools;
            _ui = ui;
            _root = new GameObject("Tool In Hand").transform;
            BuildScrewdriver();
            BuildPliers();
            _root.gameObject.SetActive(false);
        }

        // Unidades del modelo: la punta de trabajo está en el origen y el cuerpo va hacia +Y (largo total ≈ 1,2).
        private void BuildScrewdriver()
        {
            _driver = Model3D.Group("Screwdriver", _root);
            _spin = Model3D.Group("Spin", _driver);
            // Punta en cruz que entra en la ranura.
            for (int i = 0; i < 2; i++)
                Model3D.Part(_spin, PrimitiveType.Cube, new Vector3(0f, 0.035f, 0f), new Vector3(0.075f, 0.07f, 0.016f), Model3D.Steel, new Vector3(0f, i * 90f, 0f));
            Model3D.Part(_spin, PrimitiveType.Cylinder, new Vector3(0f, 0.31f, 0f), new Vector3(0.05f, 0.5f, 0.05f), Model3D.Steel);
            Model3D.Part(_spin, PrimitiveType.Cylinder, new Vector3(0f, 0.58f, 0f), new Vector3(0.12f, 0.07f, 0.12f), Model3D.Dark);
            Model3D.Part(_spin, PrimitiveType.Capsule, new Vector3(0f, 0.86f, 0f), new Vector3(0.19f, 0.52f, 0.19f), Model3D.Orange);
            Model3D.Part(_spin, PrimitiveType.Cylinder, new Vector3(0f, 1.12f, 0f), new Vector3(0.13f, 0.04f, 0.13f), Model3D.Dark);
            // Agarres a lo largo del mango: hacen que el giro se vea.
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, i * 90f, 0f);
                Model3D.Part(_spin, PrimitiveType.Cube, q * new Vector3(0f, 0.86f, 0.09f), new Vector3(0.04f, 0.34f, 0.022f),
                    Model3D.Dark, new Vector3(0f, i * 90f, 0f));
            }
        }

        private void BuildPliers()
        {
            _pliers = Model3D.Group("Pliers", _root);
            _jawL = Model3D.Group("Jaw L", _pliers, new Vector3(0f, 0.34f, 0f));
            _jawR = Model3D.Group("Jaw R", _pliers, new Vector3(0f, 0.34f, 0f));
            foreach (var (jaw, side) in new[] { (_jawL, -1f), (_jawR, 1f) })
            {
                Model3D.Part(jaw, PrimitiveType.Cube, new Vector3(side * 0.03f, -0.19f, 0f), new Vector3(0.05f, 0.32f, 0.055f), Model3D.Steel);
                Model3D.Part(jaw, PrimitiveType.Cube, new Vector3(side * 0.02f, -0.34f, 0f), new Vector3(0.032f, 0.08f, 0.04f), Model3D.Dark);
                Model3D.Part(jaw, PrimitiveType.Capsule, new Vector3(-side * 0.085f, 0.34f, 0f), new Vector3(0.085f, 0.66f, 0.085f), Model3D.Red,
                    new Vector3(0f, 0f, side * 14f));
            }
            Model3D.Part(_pliers, PrimitiveType.Cylinder, new Vector3(0f, 0.34f, 0f), new Vector3(0.11f, 0.09f, 0.11f), Model3D.Dark, new Vector3(90f, 0f, 0f));
        }

        private void LateUpdate()
        {
            var mouse = Mouse.current;
            var kind = _tools != null ? _tools.Current : ToolKind.Hand;
            bool show = _tools != null && mouse != null && _tools.InBoardView
                        && (kind == ToolKind.Screwdriver || kind == ToolKind.Wire) && !UiPointerGate.IsOverUi(_ui)
                        && (MainBreaker.Instance == null || !MainBreaker.Instance.Hovered);
            Vector2 screen = show ? mouse.position.ReadValue() : default;
            Vector3 target = default;
            show = show && _tools.CameraController.Camera.pixelRect.Contains(screen) && _tools.CameraController.BoardPoint(screen, out target);
            _root.gameObject.SetActive(show);
            if (!show) { _wasShown = false; return; }

            if (_screwdriver == null) _screwdriver = FindFirstObjectByType<ScrewdriverController>();
            if (_wires == null) _wires = FindFirstObjectByType<WireController>();
            _driver.gameObject.SetActive(kind == ToolKind.Screwdriver);
            _pliers.gameObject.SetActive(kind == ToolKind.Wire);

            bool pressed = mouse.leftButton.isPressed;
            Terminal term = kind == ToolKind.Screwdriver && _screwdriver != null ? _screwdriver.Active ?? _screwdriver.Hovered : null;
            bool holding = kind == ToolKind.Wire && (pressed || (_wires != null && _wires.First != null));
            _grip = Mathf.MoveTowards(_grip, (kind == ToolKind.Wire ? holding : pressed) ? 1f : 0f, Time.deltaTime * 8f);
            _engage = Mathf.MoveTowards(_engage, term != null ? 1f : 0f, Time.deltaTime * 6f);

            // El cuerpo se inclina hacia abajo a la derecha de la pantalla, así no tapa la punta.
            Vector3 axis = new Vector3(0.65f, 0.5f, -0.6f).normalized;
            float size = Mathf.Clamp(_tools.CameraController.Span * 0.18f, 0.022f, 0.2f);
            // Encastre: sobre un tornillo la punta viaja a su cabeza; al apretar termina de hundirse en la ranura.
            if (term != null)
                target = term.transform.position + Vector3.up * 0.004f + axis * (size * 0.025f * (1f - _grip));
            else
            {
                // Va por delante de aparatos y cables, sin moverse del lugar del cursor en pantalla.
                var ray = _tools.CameraController.Camera.ScreenPointToRay(screen);
                float far = Physics.Raycast(ray, out RaycastHit hit, 10f) ? hit.distance : Vector3.Distance(ray.origin, target);
                target = ray.GetPoint(Mathf.Max(far - 0.05f, far * 0.7f));
            }
            _tip = _wasShown ? Vector3.Lerp(_tip, target, 1f - Mathf.Exp(-28f * Time.deltaTime)) : target;
            _wasShown = true;

            _root.position = _tip;
            _root.rotation = Quaternion.FromToRotation(Vector3.up, axis);
            _root.localScale = Vector3.one * size;

            if (kind == ToolKind.Screwdriver) Spin(term);
            else
            {
                float open = Mathf.Lerp(11f, 1f, _grip);
                _jawL.localRotation = Quaternion.Euler(0f, 0f, -open);
                _jawR.localRotation = Quaternion.Euler(0f, 0f, open);
            }
        }

        /// <summary>Gira sobre su eje lo mismo que el tornillo (según el torque que va tomando). Al tope, hace tope.</summary>
        private void Spin(Terminal term)
        {
            if (term != null && term == _lastTerminal) _angle += (term.TorqueNm - _lastTorque) * DegreesPerNm;
            _lastTerminal = term;
            if (term != null) _lastTorque = term.TorqueNm;
            float stop = 0f;
            if (term != null && _screwdriver.Active == term && term.TorqueNm >= ScrewdriverController.MaxTorqueNm - 0.001f)
                stop = Mathf.Sin(Time.time * 60f) * 3f;
            _spin.localRotation = Quaternion.Euler(0f, _angle + stop, 0f);
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }
    }
}
