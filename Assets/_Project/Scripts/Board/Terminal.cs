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

        private Vector3 _headLocal;
        private Vector3 _slotLocal = Vector3.right;

        /// <summary>Centro de la cabeza del tornillo (donde apoya la punta del destornillador).</summary>
        public Vector3 HeadPoint => transform.TransformPoint(_headLocal);
        /// <summary>Dirección actual de una de las ranuras de la cruz.</summary>
        public Vector3 SlotDirection => transform.TransformDirection(_slotLocal);

        private void Start() => BuildScrewHead();

        /// <summary>Cabeza del tornillo con ranura en cruz; es hija del borne, así gira al atornillar.</summary>
        private void BuildScrewHead()
        {
            if (Owner == null || !TryGetComponent(out Renderer screw)) return;
            Vector3 front = -Owner.transform.forward;
            Vector3 e = screw.bounds.extents;
            float depth = Mathf.Abs(front.x) * e.x + Mathf.Abs(front.y) * e.y + Mathf.Abs(front.z) * e.z;
            Vector3 face = screw.bounds.center + front * depth;
            var face0 = Quaternion.LookRotation(front, Owner.transform.up);
            Piece(PrimitiveType.Cylinder, face + front * 0.0004f, face0 * Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.0048f, 0.0005f, 0.0048f), new Color(0.55f, 0.57f, 0.6f));
            _headLocal = transform.InverseTransformPoint(face + front * 0.0012f);
            _slotLocal = transform.InverseTransformDirection(face0 * Vector3.right);
            var slot = new Color(0.06f, 0.06f, 0.07f);
            Piece(PrimitiveType.Cube, face + front * 0.00095f, face0, new Vector3(0.0038f, 0.0008f, 0.0003f), slot);
            Piece(PrimitiveType.Cube, face + front * 0.00095f, face0, new Vector3(0.0008f, 0.0038f, 0.0003f), slot);
        }

        private void Piece(PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = "Screw Head";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size;
            go.transform.SetParent(transform, true);
            go.AddComponent<TintIgnore>();
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = RuntimeMaterials.Lit;
            r.material.color = color;
        }

        public void SetTorque(float torqueNm)
        {
            TorqueNm = Mathf.Max(0f, torqueNm);
            TorqueChanged?.Invoke(this);
        }
    }
}
