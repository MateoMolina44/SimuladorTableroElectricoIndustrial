using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Cable que se lleva en la mano: sigue el camino que traza el cursor (por las canaletas si se lo pasa por ahí),
    /// pasa por encima de las piezas, se recoge si se vuelve sobre los pasos y tiene un largo máximo.
    /// </summary>
    public sealed class CableRope
    {
        private const float Segment = 0.012f;
        private const float Rewind = 0.016f;

        /// <summary>Puntos del cable en mundo, listos para dibujar.</summary>
        public readonly List<Vector3> P = new List<Vector3>();
        private readonly List<Vector2> _trail = new List<Vector2>();   // camino sobre la placa (local)
        private readonly List<(Vector3 min, Vector3 max)> _obstacles = new List<(Vector3, Vector3)>();
        private Vector3 _start, _lead;
        private Vector2 _tip;

        public float Radius = 0.002f;
        public float MaxLength = 1.2f;
        public int Count => P.Count;
        public bool AtMax => Segment * _trail.Count >= MaxLength;

        public static Vector3 TerminalEnd(Terminal t, out Vector3 lead)
        {
            var o = t.Owner.transform;
            Vector3 side = t.Side == TerminalSide.Top ? o.up : -o.up;
            Vector3 p = t.transform.position + o.forward * 0.0035f + side * 0.004f;
            lead = p + side * 0.012f;
            return p;
        }

        public void Begin(Terminal t)
        {
            _start = TerminalEnd(t, out _lead);
            var space = CableDucts.Active.transform;
            _tip = space.InverseTransformPoint(_lead);
            _trail.Clear();
            _trail.Add(_tip);
            CollectObstacles();
            Build(null);
        }

        /// <summary>Lleva la punta hacia el cursor (con una leve inercia); con <paramref name="to"/> se engancha a ese borne.</summary>
        public void Follow(Vector3 cursor, Terminal to, float dt)
        {
            var space = CableDucts.Active.transform;
            Vector2 goal = space.InverseTransformPoint(to != null ? to.transform.position : cursor);
            _tip = Vector2.Lerp(_tip, goal, 1f - Mathf.Exp(-22f * dt));

            // Al conectar se corta el sobrante: el recorrido termina la primera vez que pasa junto al borne.
            if (to != null)
            {
                _tip = goal;
                int near = _trail.FindIndex(q => (q - goal).sqrMagnitude < 0.04f * 0.04f);
                if (near >= 0) _trail.RemoveRange(near, _trail.Count - near);
                if (_trail.Count == 0) _trail.Add(space.InverseTransformPoint(_lead));
            }

            // Si se vuelve sobre el recorrido, el cable se recoge.
            for (int i = 0; i < _trail.Count - 3; i++)
            {
                if ((_trail[i] - _tip).sqrMagnitude > Rewind * Rewind) continue;
                _trail.RemoveRange(i + 1, _trail.Count - i - 1);
                break;
            }
            Vector2 last = _trail[_trail.Count - 1];
            while (!AtMax && Vector2.Distance(last, _tip) > Segment)
            {
                last = Vector2.MoveTowards(last, _tip, Segment);
                _trail.Add(last);
            }
            Build(to);
        }

        private void Build(Terminal to)
        {
            var ducts = CableDucts.Active;
            var space = ducts.transform;
            var pts = new List<Vector2>(_trail);
            if (!AtMax) pts.Add(_tip);
            for (int pass = 0; pass < 4; pass++)
                for (int i = 1; i < pts.Count - 1; i++) pts[i] = (pts[i - 1] + pts[i] * 2f + pts[i + 1]) * 0.25f;

            // Altura: apoyado sobre la placa (también dentro de las canaletas) y por encima de las piezas.
            float rest = ducts.PlateZ - 0.012f;
            var z = new float[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                z[i] = rest;
                foreach (var (min, max) in _obstacles)
                    if (pts[i].x > min.x - 0.006f && pts[i].x < max.x + 0.006f && pts[i].y > min.y - 0.006f && pts[i].y < max.y + 0.006f)
                        z[i] = Mathf.Min(z[i], min.z - Radius - 0.002f);
            }
            for (int pass = 0; pass < 6; pass++)
                for (int i = 1; i < z.Length - 1; i++) z[i] = Mathf.Min(z[i], (z[i - 1] + z[i + 1]) * 0.5f);

            P.Clear();
            P.Add(_start);
            P.Add(_lead);
            for (int i = 1; i < pts.Count; i++) P.Add(space.TransformPoint(new Vector3(pts[i].x, pts[i].y, z[i])));
            if (to != null)
            {
                Vector3 end = TerminalEnd(to, out Vector3 endLead);
                // Sin pliegues en la llegada: se descarta lo que pasó de largo junto al borne.
                while (P.Count > 3 && Vector3.Distance(P[P.Count - 1], endLead) < 0.025f) P.RemoveAt(P.Count - 1);
                P.Add(endLead);
                P.Add(end);
            }
            if (P.Count < 3) P.Add(_lead + (_lead - _start) * 0.5f);
        }

        public void CollectObstacles()
        {
            _obstacles.Clear();
            var ducts = CableDucts.Active;
            if (ducts == null) return;
            var space = ducts.transform;
            foreach (var piece in Object.FindObjectsByType<DinMountable>(FindObjectsSortMode.None))
            {
                if (!piece.IsMounted) continue;
                var rs = piece.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds wb = rs[0].bounds;
                foreach (var r in rs) wb.Encapsulate(r.bounds);
                Vector3 c0 = space.InverseTransformPoint(wb.min), c1 = space.InverseTransformPoint(wb.max);
                _obstacles.Add((Vector3.Min(c0, c1), Vector3.Max(c0, c1)));
            }
        }
    }
}
