using Tablero.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Con la mano: clic sobre un cable y arrastrar para tironearlo (el cable es una cuerda simulada).
    /// Al soltar, cae y se acomoda solo.
    /// </summary>
    public sealed class RopeGrabber : MonoBehaviour
    {
        [SerializeField] private ToolSelector _tools;
        [SerializeField] private UIDocument _ui;

        private Wire _wire;
        private int _index;
        private float _lift;

        public bool Holding => _wire != null;

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || _tools == null) return;
            if (!_tools.IsActive(ToolKind.Hand))
            {
                Drop();
                return;
            }

            var cam = _tools.CameraController.Camera;
            Vector3 screen = mouse.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(screen);

            if (_wire == null)
            {
                if (!mouse.leftButton.wasPressedThisFrame || (_ui != null && UiPointerGate.IsOverUi(_ui))) return;
                if (!Physics.Raycast(ray, out RaycastHit hit, 5f) || !hit.collider.TryGetComponent(out Wire wire)) return;
                _wire = wire;
                _index = wire.NearestPoint(hit.point);
                _lift = hit.point.y + 0.025f;
            }

            if (_wire == null) return;
            if (!mouse.leftButton.isPressed)
            {
                Drop();
                return;
            }
            // El punto agarrado sigue al cursor en un plano un poco por encima de donde se tomó.
            var plane = new Plane(Vector3.up, new Vector3(0f, _lift, 0f));
            if (plane.Raycast(ray, out float d)) _wire.Grab(_index, ray.GetPoint(d));
        }

        private void Drop()
        {
            if (_wire != null) _wire.Release();
            _wire = null;
        }
    }
}
