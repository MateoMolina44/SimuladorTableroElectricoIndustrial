using Tablero.Board.Circuit;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Motor sobre la mesa: gira el eje según la simulación (sentido y velocidad) para ver el resultado.</summary>
    public sealed class MotorVisual : MonoBehaviour
    {
        [SerializeField] private BoardSimulation _board;
        [SerializeField] private float _fullSpeedDegPerS = 1440f; // ~4 vueltas/s a velocidad nominal (visual)

        private Transform _rotor;
        private float _speed;

        private void Awake()
        {
            if (_board == null) _board = FindFirstObjectByType<BoardSimulation>();
            _rotor = DinMountable.FindDeep(transform, "Rotor") ?? DinMountable.FindDeep(transform, "Shaft");
        }

        private void Update()
        {
            if (_board == null || _rotor == null) return;
            float target = _board.MotorSpeedFraction * (_board.Analysis.Motor == MotorState.Reversed ? -1f : 1f);
            _speed = Mathf.MoveTowards(_speed, target, Time.deltaTime * 0.8f); // inercia
            _rotor.Rotate(Vector3.up, _speed * _fullSpeedDegPerS * Time.deltaTime, Space.Self);
        }
    }
}
