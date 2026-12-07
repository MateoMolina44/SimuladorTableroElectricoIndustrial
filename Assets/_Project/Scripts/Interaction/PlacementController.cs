using System;
using Tablero.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Herramienta mano: arrastrar piezas desde el catálogo o desde el riel y encastrarlas en un riel DIN.
    /// Clic izquierdo sobre una pieza montada la toma; al soltar sobre un riel con lugar se encastra,
    /// al soltar fuera se descarta. Supr elimina la pieza bajo el cursor.
    /// </summary>
    public sealed class PlacementController : MonoBehaviour
    {
        private static readonly Color ValidTint = new Color(0.2f, 0.9f, 0.3f);
        private static readonly Color InvalidTint = new Color(0.95f, 0.2f, 0.15f);

        [SerializeField] private ToolSelector _tools;
        [SerializeField] private ComponentFactory _factory;
        [SerializeField] private DinRail[] _rails;
        [SerializeField] private UIDocument _ui;
        [SerializeField] private float _railCaptureDistance = 0.06f;
        [SerializeField] private float _freeCarryDistance = 0.45f;

        [SerializeField] private BoardSimulation _board;

        private DinMountable _carried;
        private DinMountable _heldButton;
        private bool _carriedFromCatalog;
        private bool _pressStartedInScene;
        private DinRail _targetRail;
        private float _targetCenter;

        public DinMountable Carried => _carried;

        public event Action<DinMountable> Placed;
        public event Action<DinMountable> Removed;
        /// <summary>Se operó un aparato con el tablero energizado (palanca, pulsador, parada).</summary>
        public event Action<DinMountable> Operated;
        /// <summary>Clic corto (sin arrastrar) sobre una pieza: abre su configuración.</summary>
        public event Action<DinMountable> Clicked;

        /// <summary>Lugar sugerido por la guía para una pieza; cerca de él la pieza se encastra sola.</summary>
        public Func<ComponentDefinition, (DinRail rail, float center)?> Suggest;
        [SerializeField] private float _suggestSnapDistance = 0.07f;
        private const float DragThresholdPx = 8f;

        private DinMountable _pressed;
        private Vector2 _carryStart;
        private Vector2 _pressPos;

        /// <summary>Empieza a arrastrar una pieza nueva del catálogo.</summary>
        public void BeginCarry(ComponentDefinition definition)
        {
            if (_board != null && _board.Energized) return;
            if (_carried != null) Discard();
            _carried = _factory.Create(definition);
            _carriedFromCatalog = true;
            _carried.SetCollidersEnabled(false);
            _pressStartedInScene = false;
            _carryStart = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            if (!_tools.IsActive(ToolKind.Hand))
            {
                if (_carried != null) Discard();
                return;
            }

            Ray ray = _tools.CameraController.Camera.ScreenPointToRay(mouse.position.ReadValue());
            bool overUi = UiPointerGate.IsOverUi(_ui);

            if (_carried != null)
            {
                UpdateCarry(ray);
                if (mouse.leftButton.wasPressedThisFrame && !overUi) _pressStartedInScene = true;

                bool release = mouse.leftButton.wasReleasedThisFrame && !overUi;
                // Desde el almacén vale arrastrar y soltar, o clic en la pieza y otro clic en el riel.
                bool dragged = (mouse.position.ReadValue() - _carryStart).magnitude > 40f;
                if (release && (!_carriedFromCatalog || _pressStartedInScene || dragged)) Drop();
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Discard();
                return;
            }

            if (overUi)
            {
                ReleaseHeldButton();
                return;
            }

            if (_board != null && _board.Energized)
            {
                OperateEnergized(ray, mouse);
                return;
            }

            // Clic corto = configurar; apretar y arrastrar = mover la pieza.
            if (mouse.leftButton.wasPressedThisFrame && TryPick(ray, out DinMountable picked))
            {
                _pressed = picked;
                _pressPos = mouse.position.ReadValue();
            }
            else if (_pressed != null && mouse.leftButton.isPressed
                     && (mouse.position.ReadValue() - _pressPos).magnitude > DragThresholdPx)
            {
                var piece = _pressed;
                _pressed = null;
                if (!piece.IsFixed)
                {
                    piece.Unmount();
                    piece.SetCollidersEnabled(false);
                    _carried = piece;
                    _carriedFromCatalog = false;
                }
            }
            else if (_pressed != null && mouse.leftButton.wasReleasedThisFrame)
            {
                var piece = _pressed;
                _pressed = null;
                Clicked?.Invoke(piece);
            }
            else if (Keyboard.current != null && Keyboard.current.deleteKey.wasPressedThisFrame
                     && TryPick(ray, out DinMountable del) && !del.IsFixed)
            {
                del.Unmount();
                Removed?.Invoke(del);
                Destroy(del.gameObject);
            }
        }

        /// <summary>
        /// Con el tablero energizado no se mueven piezas: el clic opera los aparatos.
        /// Palancas: alterna ON/OFF. Pulsadores: presionado mientras se mantiene. Parada de emergencia: enclava/desenclava.
        /// </summary>
        private void OperateEnergized(Ray ray, Mouse mouse)
        {
            if (mouse.leftButton.wasReleasedThisFrame) ReleaseHeldButton();
            if (!mouse.leftButton.wasPressedThisFrame || !TryPick(ray, out DinMountable piece)) return;

            // Piezas con parámetros o botones propios (variador, térmico, guardamotor, diferencial): se abre su ventana.
            if (DeviceConfigPanel.IsConfigurable(piece))
            {
                Clicked?.Invoke(piece);
                return;
            }

            switch (piece.Definition.Kind)
            {
                case ComponentKind.PushButton:
                    piece.IsPressed = true;
                    _heldButton = piece;
                    break;
                case ComponentKind.EmergencyStop:
                    piece.IsPressed = !piece.IsPressed;
                    break;
                default:
                    if (piece.IsSwitch) piece.SetOn(!piece.IsOn);
                    break;
            }
            Operated?.Invoke(piece);
        }

        private void ReleaseHeldButton()
        {
            if (_heldButton == null) return;
            _heldButton.IsPressed = false;
            _heldButton = null;
        }

        private void UpdateCarry(Ray ray)
        {
            _targetRail = null;
            float bestDy = _railCaptureDistance;
            Vector3 fallback = ray.GetPoint(_freeCarryDistance);

            foreach (var rail in _rails)
            {
                if (!rail.RaycastPlane(ray, out Vector3 hit)) continue;
                float dy = Mathf.Abs(rail.VerticalOffset(hit));
                float along = rail.ToRail(hit);
                if (dy < bestDy && Mathf.Abs(along) < rail.LengthM * 0.5f + 0.05f
                    && rail.TryFindSlot(along, _carried.Definition.WidthM, _carried, out float center))
                {
                    bestDy = dy;
                    _targetRail = rail;
                    _targetCenter = center;
                }
                if (dy < 0.3f) fallback = hit + rail.Normal * 0.05f;
            }

            // Encastre a la sugerencia de la guía cuando la pieza está cerca de ese lugar.
            var suggestion = Suggest?.Invoke(_carried.Definition);
            if (suggestion is (DinRail sRail, float sCenter) && sRail.RaycastPlane(ray, out Vector3 sHit))
            {
                Vector3 slotPos = sRail.FrontCenter + sRail.Along * sCenter;
                if (Vector3.Distance(sHit, slotPos) < _suggestSnapDistance && sRail.IsFree(sCenter, _carried.Definition.WidthM, _carried))
                {
                    _targetRail = sRail;
                    _targetCenter = sCenter;
                }
            }

            if (_targetRail != null)
            {
                Pose pose = _targetRail.PoseFor(_targetCenter, _carried.Definition.DepthM);
                _carried.transform.SetPositionAndRotation(pose.position, pose.rotation);
                _carried.SetTint(ValidTint);
            }
            else
            {
                _carried.transform.position = fallback;
                if (_rails.Length > 0) _carried.transform.rotation = _rails[0].PoseFor(0f, 0f).rotation;
                _carried.SetTint(InvalidTint);
            }
        }

        private void Drop()
        {
            if (_targetRail != null)
            {
                var placed = _carried;
                placed.Mount(_targetRail, _targetCenter);
                _carried = null;
                Placed?.Invoke(placed);
            }
            else
            {
                Discard();
            }
        }

        private void Discard()
        {
            if (_carried == null) return;
            Removed?.Invoke(_carried);
            Destroy(_carried.gameObject);
            _carried = null;
        }

        private static bool TryPick(Ray ray, out DinMountable picked)
        {
            picked = null;
            if (Physics.Raycast(ray, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                picked = hit.collider.GetComponentInParent<DinMountable>();
            }
            return picked != null;
        }
    }
}
