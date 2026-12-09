using Tablero.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Destornillador en 3D: acompaña al cursor, apoya la punta en la cabeza del tornillo y, al apretar, se pone
    /// perpendicular al tablero encastrado en la cruz y gira con ella.
    /// (El multímetro tiene su propio modelo, <see cref="MultimeterModel"/>.)
    /// </summary>
    public sealed class ToolModels : MonoBehaviour
    {
        private const float TipFitsScrew = 0.11f;

        private ToolSelector _tools;
        private UIDocument _ui;
        private ScrewdriverController _screwdriver;
        private Transform _root, _spin;
        private float _stand;
        private Vector3 _tip;
        private bool _wasShown;

        public void Init(ToolSelector tools, UIDocument ui)
        {
            _tools = tools;
            _ui = ui;
            _root = new GameObject("Tool In Hand").transform;
            BuildScrewdriver();
            _root.gameObject.SetActive(false);
        }

        // Unidades del modelo: la punta está en el origen y el cuerpo va hacia +Y (largo 1,2).
        private void BuildScrewdriver()
        {
            _spin = Model3D.Group("Screwdriver", _root);
            // «Simple Philips Screwdriver» de utgard225 (Sketchfab Standard): no va en el repositorio público.
            var prefab = Resources.Load<GameObject>("Licensed/Driver");
            if (prefab != null)
            {
                Instantiate(prefab, _spin, false);
                return;
            }
            // Sin el modelo (clon del repositorio) queda uno simple hecho con primitivas.
            for (int i = 0; i < 2; i++)
                Model3D.Part(_spin, PrimitiveType.Cube, new Vector3(0f, 0.035f, 0f), new Vector3(0.07f, 0.07f, 0.016f), Model3D.Steel, new Vector3(0f, i * 90f, 0f));
            Model3D.Part(_spin, PrimitiveType.Cylinder, new Vector3(0f, 0.31f, 0f), new Vector3(0.05f, 0.5f, 0.05f), Model3D.Steel);
            Model3D.Part(_spin, PrimitiveType.Capsule, new Vector3(0f, 0.87f, 0f), new Vector3(0.17f, 0.66f, 0.17f), Model3D.Dark);
            for (int i = 0; i < 4; i++)
                Model3D.Part(_spin, PrimitiveType.Cube, Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, 0.87f, 0.08f),
                    new Vector3(0.04f, 0.36f, 0.022f), Model3D.Yellow, new Vector3(0f, i * 90f, 0f));
        }

        private void LateUpdate()
        {
            var mouse = Mouse.current;
            bool show = _tools != null && mouse != null && _tools.InBoardView && _tools.Current == ToolKind.Screwdriver
                        && !UiPointerGate.IsOverUi(_ui) && (MainBreaker.Instance == null || !MainBreaker.Instance.Hovered);
            Vector2 screen = show ? mouse.position.ReadValue() : default;
            Vector3 target = default;
            show = show && _tools.CameraController.Camera.pixelRect.Contains(screen) && _tools.CameraController.BoardPoint(screen, out target);
            _root.gameObject.SetActive(show);
            if (!show) { _wasShown = false; return; }

            if (_screwdriver == null) _screwdriver = FindFirstObjectByType<ScrewdriverController>();
            Terminal active = _screwdriver != null ? _screwdriver.Active : null;
            Terminal term = active != null ? active : _screwdriver != null ? _screwdriver.Hovered : null;
            _stand = Mathf.MoveTowards(_stand, active != null ? 1f : 0f, Time.deltaTime * 6f);
            float stand = Mathf.SmoothStep(0f, 1f, _stand);
            // El grosor sale de la cabeza del tornillo (4,8 mm): la cruz de la punta (radio 0,02 del modelo) la llena.
            float size = Mathf.Clamp(_tools.CameraController.Span * 0.18f, TipFitsScrew, 0.2f);
            // El largo se acorta con mucho zoom para que el mango no se meta en la cámara.
            float length = Mathf.Max(size * 0.4f, Mathf.Min(size * Mathf.Lerp(0.9f, 0.65f, stand), _tools.CameraController.Span * 0.25f));

            // Sin apretar va inclinado hacia abajo a la derecha de la pantalla, así no tapa el tornillo.
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(0.65f, 0.5f, -0.6f).normalized);
            if (term != null && term.Owner != null)
            {
                // De punta: eje = frente del aparato, y la cruz de la punta alineada con la ranura.
                Vector3 normal = -term.Owner.transform.forward;
                var upright = Quaternion.LookRotation(Vector3.Cross(term.SlotDirection, normal), normal);
                rotation = Quaternion.Slerp(rotation, upright, stand);
                // La punta apoya en el centro de la cabeza; sin apretar queda apenas separada.
                target = term.HeadPoint + rotation * Vector3.up * (length * 0.012f * (1f - stand)) - normal * (0.0004f * stand);
            }
            else
            {
                // Va por delante de aparatos y cables, sin moverse del lugar del cursor en pantalla.
                var ray = _tools.CameraController.Camera.ScreenPointToRay(screen);
                float far = Physics.Raycast(ray, out RaycastHit hit, 10f) ? hit.distance : Vector3.Distance(ray.origin, target);
                target = ray.GetPoint(Mathf.Max(far - 0.05f, far * 0.7f));
            }
            _tip = _wasShown && active == null ? Vector3.Lerp(_tip, target, 1f - Mathf.Exp(-28f * Time.deltaTime)) : target;
            _wasShown = true;

            _root.position = _tip;
            _root.rotation = rotation;
            _root.localScale = new Vector3(size, length, size);

            // Al llegar al tope hace tope.
            float stop = active != null && active.TorqueNm >= ScrewdriverController.MaxTorqueNm - 0.001f ? Mathf.Sin(Time.time * 60f) * 3f : 0f;
            _spin.localRotation = Quaternion.Euler(0f, stop, 0f);
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }
    }
}
