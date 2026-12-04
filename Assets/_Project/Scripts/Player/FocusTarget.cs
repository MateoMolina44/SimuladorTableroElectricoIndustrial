using UnityEngine;

namespace Tablero.Player
{
    /// <summary>
    /// Objeto sobre el que se puede hacer foco (ej. el tablero). Define el pivote y los límites
    /// de la cámara orbital. Requiere un Collider para que el raycast de primera persona lo detecte.
    /// </summary>
    public sealed class FocusTarget : MonoBehaviour
    {
        [SerializeField] private Transform _pivot;
        [SerializeField] private float _startDistance = 0.9f;
        [SerializeField] private float _minDistance = 0.25f;
        [SerializeField] private float _maxDistance = 2.5f;
        [SerializeField] private float _maxYaw = 70f;
        [SerializeField] private float _minPitch = -40f;
        [SerializeField] private float _maxPitch = 60f;
        [SerializeField] private string _displayName = "Tablero";

        public Transform Pivot => _pivot != null ? _pivot : transform;
        public float StartDistance => _startDistance;
        public float MinDistance => _minDistance;
        public float MaxDistance => _maxDistance;
        public float MaxYaw => _maxYaw;
        public float MinPitch => _minPitch;
        public float MaxPitch => _maxPitch;
        public string DisplayName => _displayName;
    }
}
