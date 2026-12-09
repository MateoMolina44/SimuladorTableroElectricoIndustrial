using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Pieza física del tablero. Puede estar montada en un riel DIN o suelta (en mano).</summary>
    public sealed class DinMountable : MonoBehaviour
    {
        [SerializeField] private ComponentDefinition _definition;

        private readonly List<Terminal> _terminals = new List<Terminal>();
        private Collider[] _colliders;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _block;
        private Color[] _baseColors;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public ComponentDefinition Definition => _definition;
        public DinRail Rail { get; private set; }
        public float RailCenter { get; private set; }
        public bool IsMounted => Rail != null;
        public IReadOnlyList<Terminal> Terminals => _terminals;

        /// <summary>Pieza fija del tablero (alimentación/salida): no se puede mover ni borrar.</summary>
        public bool IsFixed { get; set; }
        /// <summary>Palanca de interruptores (termomagnético, diferencial, guardamotor). Empiezan en ON.</summary>
        public bool IsOn { get; private set; } = true;
        /// <summary>Relé térmico disparado (abre 95-96 hasta rearmarlo).</summary>
        public bool IsTripped { get; private set; }
        public void SetTripped(bool tripped)
        {
            if (IsTripped == tripped) return;
            IsTripped = tripped;
            StateChanged?.Invoke(this);
        }

        public DeviceSettings Settings => GetComponent<DeviceSettings>();

        /// <summary>Pulsador presionado / parada de emergencia enclavada.</summary>
        public bool IsPressed { get; set; }

        public event Action<DinMountable> StateChanged;

        public bool IsSwitch => _definition != null && (_definition.Kind == ComponentKind.CircuitBreaker
            || _definition.Kind == ComponentKind.ResidualDevice || _definition.Kind == ComponentKind.MotorProtector
            || _definition.Kind == ComponentKind.Selector);

        public void SetOn(bool on)
        {
            if (IsOn == on) return;
            IsOn = on;
            var lever = FindDeep(transform, "Lever");
            if (lever != null && _definition != null && _definition.Kind == ComponentKind.Selector)
            {
                // Selector rotativo: 0 = manija a -45°, 1 = +45°, girando sobre el eje del frente.
                if (!_leverBaseSet) { _leverBase = lever.localRotation; _leverBaseSet = true; }
                // Gira sobre el eje del frente de la pieza (no sobre el de la malla, que viene girada desde Blender).
                Vector3 axis = lever.parent.InverseTransformDirection(transform.forward);
                lever.localRotation = Quaternion.AngleAxis(on ? -45f : 45f, axis) * _leverBase;
            }
            else if (lever != null)
            {
                var p = lever.localPosition;
                p.y = Mathf.Abs(p.y) * (on ? 1f : -1f);
                lever.localPosition = p;
            }
            StateChanged?.Invoke(this);
        }

        public static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        public Terminal FindTerminal(string label)
        {
            foreach (var t in _terminals) if (t.Label == label) return t;
            return null;
        }

        /// <summary>Se dispara al montar (rail) o desmontar (null).</summary>
        public static event Action<DinMountable> MountChanged;

        private Quaternion _leverBase;
        private bool _leverBaseSet;

        public void Initialize(ComponentDefinition definition)
        {
            _definition = definition;
            if (definition.Kind == ComponentKind.Selector) { IsOn = true; SetOn(false); }
            _colliders = GetComponentsInChildren<Collider>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
            _block ??= new MaterialPropertyBlock();
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].GetPropertyBlock(_block);
                Color c = _block.GetColor(BaseColorId);
                _baseColors[i] = c.a > 0f ? c : _renderers[i].sharedMaterial.GetColor(BaseColorId);
            }
            _terminals.Clear();
            _terminals.AddRange(GetComponentsInChildren<Terminal>(true));
        }

        public void Mount(DinRail rail, float center)
        {
            if (Rail != null) Rail.Unregister(this);
            Rail = rail;
            RailCenter = center;
            rail.Register(this);
            Pose pose = rail.PoseFor(center, _definition.DepthM);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            SetCollidersEnabled(true);
            SetTint(null);
            MountChanged?.Invoke(this);
        }

        public void Unmount()
        {
            if (Rail == null) return;
            Rail.Unregister(this);
            Rail = null;
            MountChanged?.Invoke(this);
        }

        public void SetCollidersEnabled(bool enabled)
        {
            foreach (var c in _colliders) c.enabled = enabled;
        }

        /// <summary>Tinte de previsualización (verde/rojo) o null para el color normal.</summary>
        public void SetTint(Color? tint)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                var materials = r.sharedMaterials;
                if (materials.Length > 1)
                {
                    // Modelos con varios materiales: cada uno se tiñe desde su propio color y, sin tinte, queda como vino.
                    for (int m = 0; m < materials.Length; m++)
                    {
                        _block.Clear();
                        if (tint.HasValue && materials[m] != null && materials[m].HasProperty(BaseColorId))
                            _block.SetColor(BaseColorId, Color.Lerp(materials[m].GetColor(BaseColorId), tint.Value, 0.55f));
                        r.SetPropertyBlock(_block.isEmpty ? null : _block, m);
                    }
                    continue;
                }
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, tint.HasValue ? Color.Lerp(_baseColors[i], tint.Value, 0.55f) : _baseColors[i]);
                r.SetPropertyBlock(_block);
            }
        }

        private void OnDestroy()
        {
            if (Rail != null) Rail.Unregister(this);
        }
    }
}
