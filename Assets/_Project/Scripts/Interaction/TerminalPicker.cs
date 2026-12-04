using Tablero.Board;
using UnityEngine;

namespace Tablero.Interaction
{
    /// <summary>Raycast que prioriza bornes aunque el cuerpo de la pieza esté más cerca.</summary>
    public static class TerminalPicker
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        public static Terminal Pick(Ray ray, float maxDistance = 5f)
        {
            int n = Physics.RaycastNonAlloc(ray, Hits, maxDistance, ~0, QueryTriggerInteraction.Ignore);
            Terminal best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var t = Hits[i].collider.GetComponent<Terminal>();
                if (t != null && Hits[i].distance < bestDist)
                {
                    best = t;
                    bestDist = Hits[i].distance;
                }
            }
            return best;
        }

        /// <summary>Borne montado más cercano al cursor en pantalla, dentro de <paramref name="radiusPx"/> píxeles.</summary>
        public static Terminal PickNear(Camera cam, Vector2 screen, float radiusPx)
        {
            Terminal best = null;
            float bestD = radiusPx;
            foreach (var t in Object.FindObjectsByType<Terminal>(FindObjectsSortMode.None))
            {
                if (t.Owner == null || !t.Owner.IsMounted) continue;
                Vector3 sp = cam.WorldToScreenPoint(t.transform.position);
                if (sp.z <= 0f) continue;
                float d = Vector2.Distance(screen, sp);
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }
    }
}
