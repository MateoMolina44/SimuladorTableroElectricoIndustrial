using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Cuerda simulada (Verlet) que representa un conductor. La usan el cable que se lleva en la mano (se va
    /// desenrollando hasta un largo máximo) y los cables ya conectados. Cae por gravedad sobre la placa (el tablero
    /// está acostado), se apoya sobre las piezas y, si cae dentro de una canaleta, queda adentro: solo sale por la
    /// boca si se la levanta.
    /// </summary>
    public sealed class CableRope
    {
        public const float Segment = 0.012f;
        private const int Iterations = 24;
        private static readonly Vector3 Gravity = new Vector3(0f, -9.81f, 0f);

        public readonly List<Vector3> P = new List<Vector3>();
        private readonly List<Vector3> _prev = new List<Vector3>();
        private readonly List<(bool on, Vector3 min, Vector3 max)> _inDuct = new List<(bool, Vector3, Vector3)>();
        private readonly List<(Vector3 min, Vector3 max)> _obstacles = new List<(Vector3, Vector3)>();

        public float Rest = Segment;
        public float Radius = 0.002f;
        public float MaxLength = float.MaxValue;
        public int Grabbed = -1;
        public Vector3 GrabTarget;

        public int Count => P.Count;
        /// <summary>Largo de conductor (lo que se "desenrolló").</summary>
        public float RestLength => Rest * Mathf.Max(0, P.Count - 1);
        public bool AtMax => RestLength + Rest > MaxLength;

        /// <summary>Punta del cable en un borne: entra de costado por el agujero del borne (debajo del tornillo).</summary>
        public static Vector3 TerminalEnd(Terminal t, out Vector3 lead)
        {
            var o = t.Owner.transform;
            Vector3 side = t.Side == TerminalSide.Top ? o.up : -o.up;
            Vector3 p = t.transform.position + o.forward * 0.0035f + side * 0.004f;
            lead = p + side * 0.012f;
            return p;
        }

        public void InitFromPath(IReadOnlyList<Vector3> path, float slack)
        {
            float len = 0f;
            for (int i = 1; i < path.Count; i++) len += Vector3.Distance(path[i - 1], path[i]);
            int n = Mathf.Max(4, Mathf.CeilToInt(len / Segment) + 1);
            P.Clear(); _prev.Clear(); _inDuct.Clear();
            int seg = 0;
            float acc = 0f;
            for (int i = 0; i < n; i++)
            {
                float d = len * i / (n - 1);
                while (seg < path.Count - 2 && acc + Vector3.Distance(path[seg], path[seg + 1]) < d)
                {
                    acc += Vector3.Distance(path[seg], path[seg + 1]);
                    seg++;
                }
                float l = Vector3.Distance(path[seg], path[seg + 1]);
                var p = Vector3.Lerp(path[seg], path[seg + 1], l > 1e-6f ? (d - acc) / l : 0f);
                P.Add(p); _prev.Add(p); _inDuct.Add(default);
            }
            Rest = len * slack / (n - 1);
            MarkDucts();
        }

        /// <summary>Cable recién tomado de un borne: unos centímetros que salen del agujero.</summary>
        public void InitAt(Vector3 a, Vector3 lead)
        {
            P.Clear(); _prev.Clear(); _inDuct.Clear();
            Rest = Segment;
            Vector3 dir = (lead - a).normalized;
            foreach (var p in new[] { a, lead, lead + dir * Segment, lead + dir * Segment * 2f })
            {
                P.Add(p); _prev.Add(p); _inDuct.Add(default);
            }
        }

        /// <summary>Copia el estado de otra cuerda (al conectar, el cable conserva el recorrido que le dio el usuario).</summary>
        public void CopyFrom(CableRope o)
        {
            P.Clear(); _prev.Clear(); _inDuct.Clear();
            P.AddRange(o.P); _prev.AddRange(o.P); _inDuct.AddRange(o._inDuct);
            Rest = o.Rest;
            Radius = o.Radius;
        }

        public float ActualLength()
        {
            float l = 0f;
            for (int i = 1; i < P.Count; i++) l += Vector3.Distance(P[i - 1], P[i]);
            return l;
        }

        /// <summary>Si se tira y la cuerda está tensa, se desenrolla un tramo más desde el borne (hasta el máximo).</summary>
        public bool PayOut()
        {
            if (P.Count < 3 || AtMax || ActualLength() < RestLength * 1.01f) return false;
            Vector3 p = Vector3.Lerp(P[1], P[2], 0.5f);
            P.Insert(2, p); _prev.Insert(2, p); _inDuct.Insert(2, default);
            if (Grabbed >= 2) Grabbed++;
            return true;
        }

        public int Nearest(Vector3 world)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 2; i < P.Count - 2; i++)
            {
                float d = (P[i] - world).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Un paso de simulación. <paramref name="pinEnd"/>: la otra punta está en un borne (si no, en la mano).</summary>
        public float Step(float h, Vector3 a, Vector3 la, Vector3 b, Vector3 lb, bool pinEndLead)
        {
            int n = P.Count;
            float moved = 0f;
            const float damping = 0.95f;
            for (int i = 0; i < n; i++)
            {
                Vector3 v = (P[i] - _prev[i]) * damping;
                _prev[i] = P[i];
                P[i] += v + Gravity * (h * h);
                moved += v.sqrMagnitude;
            }

            var ducts = CableDucts.Active;
            Transform space = ducts != null ? ducts.transform : null;
            for (int it = 0; it < Iterations; it++)
            {
                Pin(a, la, b, lb, pinEndLead);
                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 d = P[i + 1] - P[i];
                    float len = d.magnitude;
                    if (len < 1e-7f || len <= Rest) continue;   // cuerda: no se estira, sí se afloja
                    Vector3 corr = d * (0.5f * (len - Rest) / len);
                    bool fixA = i <= 1 || i == Grabbed;
                    bool fixB = i + 1 == n - 1 || (pinEndLead && i + 1 == n - 2) || i + 1 == Grabbed;
                    if (fixA && fixB) continue;
                    if (fixA) P[i + 1] -= corr * 2f;
                    else if (fixB) P[i] += corr * 2f;
                    else { P[i] += corr; P[i + 1] -= corr; }
                }
                if (space != null && it % 4 == 3) Collide(space, ducts);
            }
            if (space != null) Collide(space, ducts);
            Pin(a, la, b, lb, pinEndLead);
            return moved;
        }

        private void Pin(Vector3 a, Vector3 la, Vector3 b, Vector3 lb, bool pinEndLead)
        {
            int n = P.Count;
            P[0] = a; P[1] = la;
            P[n - 1] = b;
            if (pinEndLead) P[n - 2] = lb;
            if (Grabbed > 1 && Grabbed < n - 2) P[Grabbed] = GrabTarget;
        }

        // ---------- Colisiones (en coordenadas locales del gabinete) ----------

        private void MarkDucts()
        {
            var ducts = CableDucts.Active;
            if (ducts == null) return;
            for (int i = 2; i < P.Count - 2; i++)
            {
                Vector3 q = ducts.transform.InverseTransformPoint(P[i]);
                if (ducts.DuctBox(q, Radius, out Vector3 dmin, out Vector3 dmax) && q.z >= dmin.z + 0.004f)
                    _inDuct[i] = (true, dmin, dmax);
            }
        }

        private void Collide(Transform space, CableDucts ducts)
        {
            float plate = ducts.PlateZ - Radius;
            for (int i = 2; i < P.Count - 1; i++)
            {
                if (i == Grabbed) continue;
                Vector3 p = space.InverseTransformPoint(P[i]);
                Vector3 q = p;
                if (q.z > plate) q.z = plate;
                var box = _inDuct[i];
                if (box.on && q.z < box.min.z - 0.003f) box.on = false;       // lo sacaron por la boca
                if (!box.on && ducts.DuctBox(q, Radius, out Vector3 dmin, out Vector3 dmax) && q.z >= dmin.z + 0.004f)
                    box = (true, dmin, dmax);                                  // cayó dentro de una canaleta
                if (box.on)
                {
                    // Adentro de la canaleta: no atraviesa las paredes.
                    q.x = Mathf.Clamp(q.x, box.min.x, box.max.x);
                    q.y = Mathf.Clamp(q.y, box.min.y, box.max.y);
                    q.z = Mathf.Min(q.z, box.max.z);
                }
                else if (ducts.DuctBox(q, Radius, out Vector3 bmin, out Vector3 bmax))
                {
                    q.x = Mathf.Clamp(q.x, bmin.x, bmax.x);
                    q.y = Mathf.Clamp(q.y, bmin.y, bmax.y);
                }
                else
                {
                    // Por encima de las piezas: se apoya sobre ellas.
                    foreach (var (min, max) in _obstacles)
                    {
                        if (q.x > min.x - Radius && q.x < max.x + Radius && q.y > min.y - Radius && q.y < max.y + Radius
                            && q.z > min.z - Radius && q.z < max.z)
                            q.z = min.z - Radius;
                    }
                }
                _inDuct[i] = box;
                if (q != p) P[i] = space.TransformPoint(q);
            }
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
