using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Tablero.Player
{
    /// <summary>Zona del tablero a la que la cámara puede acercarse (riel, bornera, vista general).</summary>
    [Serializable]
    public sealed class CameraZone
    {
        public string Name;
        public Transform Center;
        /// <summary>Ancho de tablero (m) que debe entrar en pantalla.</summary>
        public float Span = 0.5f;
    }

    /// <summary>
    /// Cámara cenital sobre el tablero apoyado en la mesa. Rueda = zoom hacia el cursor,
    /// botón derecho o medio = desplazar, WASD/flechas = desplazar, 0 o Inicio = vista general.
    /// La guía puede pedir acercarse a un punto con <see cref="FocusOn"/>.
    /// </summary>
    public sealed class TableCamera : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private Transform _board;          // centro del tablero; su +Y local es "arriba" en pantalla
        [SerializeField] private Vector2 _boardHalfSize = new Vector2(0.4f, 0.5f);
        [SerializeField] private List<CameraZone> _zones = new List<CameraZone>();
        [SerializeField, Range(0f, 30f)] private float _tiltDeg = 0f;
        [SerializeField] private float _minSpan = 0.08f;
        [SerializeField] private float _maxSpan = 2.2f;
        [SerializeField] private float _smoothing = 10f;

        /// <summary>Si devuelve true, la cámara ignora rueda y arrastres (el puntero está sobre la UI).</summary>
        public static Func<bool> InputBlocked;

        /// <summary>Ancho mínimo de la vista general, para que entre lo que está al costado del tablero.</summary>
        public static float MinOverviewSpan;

        public Camera Camera => _camera;
        public IReadOnlyList<CameraZone> Zones => _zones;
        public float Span => _span;

        private Vector3 _target;      // punto del tablero en el centro de la pantalla
        private float _span;          // ancho visible (m)
        private Vector3 _goalTarget;
        private float _goalSpan;
        private Vector3 _lastMouse;

        // Vista cenital pura: la normal es el "arriba" del mundo y la parte de arriba de la pantalla es +Z del mundo
        // (lejos del jugador). El tablero puede estar girado sobre la mesa; la cámara no gira con él.
        private static Vector3 Normal => Vector3.up;
        private static Vector3 Up => Vector3.forward;

        private void Start()
        {
            Overview(true);
        }

        private Vector3 _leanPivot;
        private float _lean, _leanGoal;

        /// <summary>
        /// Inclina la vista alrededor de <paramref name="pivot"/>, que queda en el mismo lugar de la pantalla
        /// (para ver de costado una herramienta apoyada de punta). Con 0 grados vuelve a la vista cenital.
        /// </summary>
        public void Lean(Vector3 pivot, float degrees)
        {
            if (degrees > 0f) _leanPivot = pivot;
            _leanGoal = degrees;
        }

        /// <summary>Todo el tablero en pantalla (ancho necesario para que entre también el alto).</summary>
        public void Overview(bool instant = false)
        {
            float aspect = _camera != null ? _camera.aspect : 16f / 9f;
            // Extensión del tablero en los ejes de la pantalla (X del mundo = ancho, Z del mundo = alto).
            Vector3 ex = _board != null ? _board.right * _boardHalfSize.x : Vector3.right * _boardHalfSize.x;
            Vector3 ey = _board != null ? _board.up * _boardHalfSize.y : Vector3.forward * _boardHalfSize.y;
            float w = 2f * (Mathf.Abs(ex.x) + Mathf.Abs(ey.x));
            float h = 2f * (Mathf.Abs(ex.z) + Mathf.Abs(ey.z));
            float span = Mathf.Max(Mathf.Max(w, h * aspect) * 1.08f, MinOverviewSpan);
            FocusOn(_board != null ? _board.position : Vector3.zero, span, instant);
        }

        public void FocusZone(int index)
        {
            if (index < 0 || index >= _zones.Count || _zones[index].Center == null) return;
            FocusOn(_zones[index].Center.position, _zones[index].Span);
        }

        /// <summary>Lleva la cámara a mostrar <paramref name="span"/> metros de tablero centrados en <paramref name="point"/>.</summary>
        public void FocusOn(Vector3 point, float span, bool instant = false)
        {
            _goalTarget = ClampToBoard(point);
            _goalSpan = Mathf.Clamp(span, _minSpan, _maxSpan);
            if (instant)
            {
                _target = _goalTarget;
                _span = _goalSpan;
                Apply();
            }
        }

        /// <summary>
        /// Zoom a <paramref name="span"/> manteniendo <paramref name="point"/> en el mismo lugar de la pantalla
        /// (si está bajo el cursor, sigue bajo el cursor).
        /// </summary>
        public void ZoomAt(Vector3 point, float span)
        {
            float s = Mathf.Clamp(span, _minSpan, _maxSpan);
            _goalTarget = ClampToBoard(point + (_goalTarget - point) * (s / Mathf.Max(_goalSpan, 1e-4f)));
            _goalSpan = s;
        }

        private void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            bool blocked = InputBlocked != null && InputBlocked();

            if (mouse != null && !blocked)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    // Zoom hacia el cursor: el punto bajo el mouse queda fijo.
                    float factor = Mathf.Pow(0.88f, Mathf.Sign(scroll));
                    float newSpan = Mathf.Clamp(_goalSpan * factor, _minSpan, _maxSpan);
                    if (BoardPoint(mouse.position.ReadValue(), out Vector3 p))
                    {
                        _goalTarget = ClampToBoard(p + (_goalTarget - p) * (newSpan / _goalSpan));
                    }
                    _goalSpan = newSpan;
                }
            }

            if (mouse != null)
            {
                Vector3 m = mouse.position.ReadValue();
                bool dragging = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
                bool started = mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
                if (dragging && !started && !blocked)
                {
                    if (BoardPoint(_lastMouse, out Vector3 a) && BoardPoint(m, out Vector3 b))
                    {
                        _goalTarget = ClampToBoard(_goalTarget + (a - b));
                        _target = ClampToBoard(_target + (a - b));
                    }
                }
                _lastMouse = m;
            }

            if (kb != null)
            {
                Vector3 right = Vector3.Cross(Up, Normal).normalized * -1f;
                Vector3 move = Vector3.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move += Up;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move -= Up;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move += right;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move -= right;
                if (move != Vector3.zero) _goalTarget = ClampToBoard(_goalTarget + move * (_goalSpan * Time.deltaTime));
                if (kb.digit0Key.wasPressedThisFrame || kb.homeKey.wasPressedThisFrame) Overview();
            }

            float k = 1f - Mathf.Exp(-_smoothing * Time.deltaTime);
            _target = Vector3.Lerp(_target, _goalTarget, k);
            _span = Mathf.Lerp(_span, _goalSpan, k);
            Apply();
        }

        private void Apply()
        {
            if (_camera == null) return;
            float halfFov = _camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float hFov = Mathf.Atan(Mathf.Tan(halfFov) * _camera.aspect);
            float dist = _span * 0.5f / Mathf.Tan(hFov);
            // Inclinación leve hacia el jugador (abajo en pantalla) para leer el volumen de las piezas.
            Vector3 dir = Quaternion.AngleAxis(-_tiltDeg, Vector3.Cross(Up, Normal)) * Normal;
            var t = _camera.transform;
            t.position = _target + dir * dist;
            t.rotation = Quaternion.LookRotation(-dir, Up);
            _lean = Mathf.Lerp(_lean, _leanGoal, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
            if (_lean > 0.05f) t.RotateAround(_leanPivot, Vector3.right, -_lean);
        }

        private Vector3 ClampToBoard(Vector3 p)
        {
            if (_board == null) return p;
            Vector3 local = _board.InverseTransformPoint(p);
            local.x = Mathf.Clamp(local.x, -_boardHalfSize.x, _boardHalfSize.x);
            local.y = Mathf.Clamp(local.y, -_boardHalfSize.y, _boardHalfSize.y);
            local.z = 0f;
            return _board.TransformPoint(local);
        }

        /// <summary>Punto del plano del tablero bajo una posición de pantalla.</summary>
        public bool BoardPoint(Vector3 screen, out Vector3 point)
        {
            point = default;
            if (_camera == null) return false;
            var plane = new Plane(Normal, _board != null ? _board.position : Vector3.zero);
            var ray = _camera.ScreenPointToRay(screen);
            if (!plane.Raycast(ray, out float d)) return false;
            point = ray.GetPoint(d);
            return true;
        }
    }
}
