using System;
using UnityEngine;

namespace Tablero.Board
{
    public enum TerminalSide { Top, Bottom }

    /// <summary>
    /// Borne con tornillo. Guarda el torque aplicado (0 = sin ajustar) que define la resistencia
    /// de contacto en la simulación.
    /// </summary>
    public sealed class Terminal : MonoBehaviour
    {
        [SerializeField] private string _label = "1";
        [SerializeField] private TerminalSide _side;
        [SerializeField] private int _index;

        public DinMountable Owner { get; private set; }
        public string Label => _label;
        public TerminalSide Side => _side;
        public int Index => _index;
        public float TorqueNm { get; private set; }
        public bool IsTightened => TorqueNm > 0f;

        /// <summary>Identificador único dentro del tablero, ej. "Q1.3".</summary>
        public string Address => Owner != null ? $"{Owner.name}.{_label}" : _label;

        public event Action<Terminal> TorqueChanged;

        public void Setup(DinMountable owner, string label, TerminalSide side, int index)
        {
            Owner = owner;
            _label = label;
            _side = side;
            _index = index;
        }

        public void SetTorque(float torqueNm)
        {
            TorqueNm = Mathf.Max(0f, torqueNm);
            TorqueChanged?.Invoke(this);
        }
    }
}
