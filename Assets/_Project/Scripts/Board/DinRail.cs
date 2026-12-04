using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Riel DIN de 35 mm. El eje X local es el largo; -Z local apunta hacia el frente (afuera del tablero).
    /// Lleva la ocupación en metros a lo largo del riel y resuelve el encastre sin superposición.
    /// </summary>
    public sealed class DinRail : MonoBehaviour
    {
        public const float SnapStepM = 0.0005f;
        public const float RailDepthM = 0.0075f;

        [SerializeField] private float _lengthM = 0.56f;

        private readonly List<DinMountable> _mounted = new List<DinMountable>();

        public float LengthM => _lengthM;
        public IReadOnlyList<DinMountable> Mounted => _mounted;
        public Vector3 Along => transform.right;
        public Vector3 Normal => -transform.forward;
        public Vector3 FrontCenter => transform.position + Normal * (RailDepthM * 0.5f);

        public void Configure(float lengthM) => _lengthM = lengthM;

        /// <summary>Coordenada a lo largo del riel (m, 0 = centro) de un punto del mundo.</summary>
        public float ToRail(Vector3 world) => Vector3.Dot(world - transform.position, Along);

        /// <summary>Distancia vertical (sobre la placa) entre un punto y el eje del riel.</summary>
        public float VerticalOffset(Vector3 world) => Vector3.Dot(world - transform.position, transform.up);

        /// <summary>Intersección de un rayo con el plano frontal del riel.</summary>
        public bool RaycastPlane(Ray ray, out Vector3 point)
        {
            var plane = new Plane(Normal, FrontCenter);
            if (plane.Raycast(ray, out float enter))
            {
                point = ray.GetPoint(enter);
                return true;
            }
            point = default;
            return false;
        }

        /// <summary>
        /// Busca la posición libre más cercana a <paramref name="desired"/> para una pieza de ancho dado.
        /// Devuelve false si no entra en ningún hueco.
        /// </summary>
        public bool TryFindSlot(float desired, float widthM, DinMountable ignore, out float center)
        {
            float half = widthM * 0.5f;
            float min = -_lengthM * 0.5f + half;
            float max = _lengthM * 0.5f - half;
            center = 0f;
            if (min > max) return false;

            // Candidatos: la posición deseada (con grilla) y los bordes de cada pieza montada.
            var candidates = new List<float> { Mathf.Round(desired / SnapStepM) * SnapStepM, min, max };
            foreach (var m in _mounted)
            {
                if (m == ignore) continue;
                candidates.Add(m.RailCenter - m.Definition.WidthM * 0.5f - half);
                candidates.Add(m.RailCenter + m.Definition.WidthM * 0.5f + half);
            }

            bool found = false;
            float best = float.MaxValue;
            foreach (float c in candidates)
            {
                float x = Mathf.Clamp(c, min, max);
                if (!IsFree(x, widthM, ignore)) continue;
                float d = Mathf.Abs(x - desired);
                if (d < best)
                {
                    best = d;
                    center = x;
                    found = true;
                }
            }
            return found;
        }

        public bool IsFree(float center, float widthM, DinMountable ignore)
        {
            const float eps = 0.0001f;
            float a0 = center - widthM * 0.5f, a1 = center + widthM * 0.5f;
            foreach (var m in _mounted)
            {
                if (m == ignore) continue;
                float b0 = m.RailCenter - m.Definition.WidthM * 0.5f;
                float b1 = m.RailCenter + m.Definition.WidthM * 0.5f;
                if (a0 < b1 - eps && b0 < a1 - eps) return false;
            }
            return true;
        }

        /// <summary>Pose en el mundo de una pieza centrada en <paramref name="center"/>.</summary>
        public Pose PoseFor(float center, float depthM)
        {
            Vector3 pos = FrontCenter + Along * center + Normal * (depthM * 0.5f);
            return new Pose(pos, Quaternion.LookRotation(-Normal, transform.up));
        }

        internal void Register(DinMountable m)
        {
            if (!_mounted.Contains(m)) _mounted.Add(m);
        }

        internal void Unregister(DinMountable m) => _mounted.Remove(m);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position - Along * _lengthM * 0.5f, transform.position + Along * _lengthM * 0.5f);
        }
    }
}
