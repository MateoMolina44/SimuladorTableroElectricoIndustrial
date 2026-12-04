using System;
using UnityEngine;

namespace Tablero.Player
{
    public enum CameraMode { FirstPerson, Transition, Orbit }

    /// <summary>
    /// Cámara híbrida: primera persona para recorrer el taller y orbital al hacer foco en un
    /// <see cref="FocusTarget"/> (tecla E mirando el tablero; Esc/Q para salir).
    /// En modo orbital el cursor queda libre para interactuar con el clic izquierdo;
    /// clic derecho orbita, clic medio desplaza y la rueda hace zoom.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(PlayerInput))]
    public sealed class HybridCameraController : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private Camera _camera;

        [Header("Primera persona")]
        [SerializeField] private float _walkSpeed = 2.5f;
        [SerializeField] private float _sprintSpeed = 4.5f;
        [SerializeField] private float _lookSensitivity = 0.12f;
        [SerializeField] private float _eyeHeight = 1.65f;
        [SerializeField] private float _focusRange = 3f;

        [Header("Orbital")]
        [SerializeField] private float _orbitSensitivity = 0.25f;
        [SerializeField] private float _panSensitivity = 0.0015f;
        [SerializeField] private float _zoomSensitivity = 0.001f;
        [SerializeField] private float _maxPanOffset = 0.6f;
        [SerializeField] private float _transitionDuration = 0.6f;

        private CharacterController _controller;
        private PlayerInput _input;
        private float _fpYaw;
        private float _fpPitch;
        private float _verticalVelocity;

        private FocusTarget _target;
        private float _orbitYaw;
        private float _orbitPitch;
        private float _orbitDistance;
        private Vector3 _panOffset;

        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private float _transitionT;
        private CameraMode _transitionTo;

        public CameraMode Mode { get; private set; } = CameraMode.FirstPerson;
        public FocusTarget Target => _target;
        /// <summary>FocusTarget que se está mirando en primera persona (para mostrar "E: enfocar").</summary>
        public FocusTarget Hovered { get; private set; }
        public Camera Camera => _camera;

        public event Action<CameraMode> ModeChanged;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInput>();
            if (_camera == null) _camera = GetComponentInChildren<Camera>();
            _fpYaw = transform.eulerAngles.y;
        }

        private void Start() => SetCursorLocked(true);

        private void Update()
        {
            switch (Mode)
            {
                case CameraMode.FirstPerson: UpdateFirstPerson(); break;
                case CameraMode.Orbit: UpdateOrbit(); break;
                case CameraMode.Transition: UpdateTransition(); break;
            }
        }

        public void EnterFocus(FocusTarget target)
        {
            if (target == null || Mode != CameraMode.FirstPerson) return;
            _target = target;
            _orbitYaw = 0f;
            _orbitPitch = 10f;
            _orbitDistance = target.StartDistance;
            _panOffset = Vector3.zero;
            BeginTransition(CameraMode.Orbit);
            SetCursorLocked(false);
        }

        public void ExitFocus()
        {
            if (Mode != CameraMode.Orbit) return;
            BeginTransition(CameraMode.FirstPerson);
            SetCursorLocked(true);
        }

        private void UpdateFirstPerson()
        {
            Vector2 look = _input.Look.ReadValue<Vector2>() * _lookSensitivity;
            _fpYaw += look.x;
            _fpPitch = Mathf.Clamp(_fpPitch - look.y, -85f, 85f);
            transform.rotation = Quaternion.Euler(0f, _fpYaw, 0f);
            _camera.transform.SetPositionAndRotation(FirstPersonEyePosition(), FirstPersonEyeRotation());

            Vector2 move = _input.Move.ReadValue<Vector2>();
            float speed = _input.Sprint.IsPressed() ? _sprintSpeed : _walkSpeed;
            Vector3 velocity = (transform.right * move.x + transform.forward * move.y) * speed;
            _verticalVelocity = _controller.isGrounded ? -1f : _verticalVelocity + Physics.gravity.y * Time.deltaTime;
            velocity.y = _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);

            Hovered = null;
            var ray = new Ray(_camera.transform.position, _camera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, _focusRange, ~0, QueryTriggerInteraction.Collide))
            {
                Hovered = hit.collider.GetComponentInParent<FocusTarget>();
            }

            if (Hovered != null && _input.Focus.WasPressedThisFrame())
            {
                EnterFocus(Hovered);
            }
        }

        private void UpdateOrbit()
        {
            if (_input.Exit.WasPressedThisFrame() || _input.Focus.WasPressedThisFrame())
            {
                ExitFocus();
                return;
            }

            Vector2 delta = _input.Look.ReadValue<Vector2>();
            if (_input.Orbit.IsPressed())
            {
                _orbitYaw = Mathf.Clamp(_orbitYaw + delta.x * _orbitSensitivity, -_target.MaxYaw, _target.MaxYaw);
                _orbitPitch = Mathf.Clamp(_orbitPitch - delta.y * _orbitSensitivity, _target.MinPitch, _target.MaxPitch);
            }
            else if (_input.Pan.IsPressed())
            {
                Transform pivot = _target.Pivot;
                _panOffset -= (pivot.right * delta.x + pivot.up * delta.y) * _panSensitivity * _orbitDistance;
                _panOffset = Vector3.ClampMagnitude(_panOffset, _maxPanOffset);
            }

            float scroll = _input.Zoom.ReadValue<float>();
            _orbitDistance = Mathf.Clamp(_orbitDistance - scroll * _zoomSensitivity * _orbitDistance,
                _target.MinDistance, _target.MaxDistance);

            OrbitPose(out Vector3 pos, out Quaternion rot);
            _camera.transform.SetPositionAndRotation(pos, rot);
        }

        private void UpdateTransition()
        {
            _transitionT += Time.deltaTime / _transitionDuration;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_transitionT));

            Vector3 toPos;
            Quaternion toRot;
            if (_transitionTo == CameraMode.Orbit)
            {
                OrbitPose(out toPos, out toRot);
            }
            else
            {
                toPos = FirstPersonEyePosition();
                toRot = FirstPersonEyeRotation();
            }

            _camera.transform.SetPositionAndRotation(Vector3.Lerp(_fromPos, toPos, t), Quaternion.Slerp(_fromRot, toRot, t));

            if (_transitionT >= 1f)
            {
                if (_transitionTo == CameraMode.FirstPerson) _target = null;
                SetMode(_transitionTo);
            }
        }

        private void BeginTransition(CameraMode to)
        {
            _fromPos = _camera.transform.position;
            _fromRot = _camera.transform.rotation;
            _transitionT = 0f;
            _transitionTo = to;
            Hovered = null;
            SetMode(CameraMode.Transition);
        }

        private void OrbitPose(out Vector3 position, out Quaternion rotation)
        {
            Transform pivot = _target.Pivot;
            Vector3 center = pivot.position + _panOffset;
            // El pivote mira hacia afuera del tablero (forward = normal frontal).
            rotation = pivot.rotation * Quaternion.Euler(_orbitPitch, 180f + _orbitYaw, 0f);
            position = center - rotation * Vector3.forward * _orbitDistance;
        }

        private Vector3 FirstPersonEyePosition() => transform.position + Vector3.up * (_eyeHeight - _controller.height * 0.5f);

        private Quaternion FirstPersonEyeRotation() => Quaternion.Euler(_fpPitch, _fpYaw, 0f);

        private void SetMode(CameraMode mode)
        {
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
