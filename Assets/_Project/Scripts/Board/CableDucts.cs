using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Canaletas del tablero (en coordenadas locales del gabinete: X a lo largo, Y hacia arriba, Z hacia el fondo).
    /// Los cables se tienden como en un tablero real: del borne a la canaleta más cercana, por dentro de las
    /// canaletas y de vuelta al otro borne.
    /// </summary>
    public sealed class CableDucts : MonoBehaviour
    {
        public static CableDucts Active { get; private set; }

        [SerializeField] private float[] _rows = { 0.36f, 0.06f, -0.24f };   // canaletas horizontales (Y)
        [SerializeField] private float[] _columns = { -0.32f, 0.32f };      // canaletas verticales (X)
        [SerializeField] private float _ductZ = 0.08f;                       // centro de la canaleta (Z local)
        [SerializeField] private float _halfSize = 0.02f;

        private readonly List<GameObject> _covers = new List<GameObject>();

        private void Awake()
        {
            Active = this;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Cover")) _covers.Add(t.gameObject);
            // Mientras se cablea las canaletas van destapadas.
            SetCovers(false);
        }

        /// <summary>Pone o saca las tapas de todas las canaletas.</summary>
        public void SetCovers(bool on)
        {
            foreach (var c in _covers) if (c != null) c.SetActive(on);
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
        }

#if UNITY_EDITOR
        public void EditorSetup(float[] rows, float[] columns, float ductZ, float halfSize)
        {
            _rows = rows;
            _columns = columns;
            _ductZ = ductZ;
            _halfSize = halfSize;
        }
#endif

        /// <summary>Cara de la placa de montaje (Z local): los cables no pueden pasar más allá.</summary>
        public float PlateZ => _ductZ + _halfSize;

        /// <summary>
        /// Si el punto (local) está dentro de una canaleta, devuelve la caja interior (local) en la que tiene que
        /// quedarse un conductor de radio <paramref name="r"/>.
        /// </summary>
        public bool DuctBox(Vector3 p, float r, out Vector3 min, out Vector3 max)
        {
            float h = _halfSize - r;
            float left = _columns[0] - _halfSize, right = _columns[_columns.Length - 1] + _halfSize;
            float top = Mathf.Max(_rows), bottom = Mathf.Min(_rows);
            min = max = default;
            if (Mathf.Abs(p.z - _ductZ) > _halfSize + 0.004f) return false;
            foreach (var row in _rows)
            {
                if (Mathf.Abs(p.y - row) <= _halfSize && p.x >= left && p.x <= right)
                {
                    min = new Vector3(left + r, row - h, _ductZ - h - 0.004f);
                    max = new Vector3(right - r, row + h, _ductZ + h);
                    return true;
                }
            }
            foreach (var col in _columns)
            {
                if (Mathf.Abs(p.x - col) <= _halfSize && p.y >= bottom && p.y <= top)
                {
                    min = new Vector3(col - h, bottom - _halfSize + r, _ductZ - h - 0.004f);
                    max = new Vector3(col + h, top + _halfSize - r, _ductZ + h);
                    return true;
                }
            }
            return false;
        }

        // Las ranuras de la canaleta están cada 10 mm (centradas en múltiplos de 10 mm) y van desde la boca hasta
        // 12 mm sobre la placa: el cable entra por una ranura a media altura, como en un tablero real.
        private const float SlotPitch = 0.01f;
        private const float SlotHeight = 0.02f;   // altura sobre la placa a la que el cable cruza la pared

        /// <summary>Recorrido del cable entre dos bornes, en coordenadas de mundo.</summary>
        public List<Vector3> Route(Terminal a, Terminal b, int lane)
        {
            var t = transform;
            Vector3 la = t.InverseTransformPoint(a.transform.position);
            Vector3 lb = t.InverseTransformPoint(b.transform.position);
            float rowA = ExitRow(la.y, a.Side == TerminalSide.Top);
            float rowB = ExitRow(lb.y, b.Side == TerminalSide.Top);
            var pts = new List<Vector3>();
            Entry(pts, la, rowA, a.Side == TerminalSide.Top, lane, out float z, out float laneY);
            Middle(pts, la.x, rowA, lb.x, rowB, z, laneY);
            var tail = new List<Vector3>();
            Entry(tail, lb, rowB, b.Side == TerminalSide.Top, lane, out _, out _);
            tail.Reverse();
            pts.AddRange(tail);
            return ToWorld(pts);
        }

        /// <summary>Recorrido del borne hasta un punto libre (el cursor mientras se lleva el cable).</summary>
        public List<Vector3> RouteToPoint(Terminal a, Vector3 world, int lane)
        {
            var t = transform;
            Vector3 la = t.InverseTransformPoint(a.transform.position);
            Vector3 lp = t.InverseTransformPoint(world);
            float rowA = ExitRow(la.y, a.Side == TerminalSide.Top);
            float rowP = NearestRow(lp.y);
            var pts = new List<Vector3>();
            Entry(pts, la, rowA, a.Side == TerminalSide.Top, lane, out float z, out float laneY);
            Middle(pts, la.x, rowA, lp.x, rowP, z, laneY);
            // Sale por la boca de la canaleta hacia el cursor, siempre por encima de la placa.
            float front = _ductZ - _halfSize - 0.01f;
            lp.z = Mathf.Min(lp.z, front);
            pts.Add(new Vector3(lp.x, rowP, front));
            pts.Add(lp);
            return ToWorld(pts);
        }

        /// <summary>Del borne a la canaleta: sale del aparato, baja hasta la altura de la ranura y entra por ella.</summary>
        private void Entry(List<Vector3> pts, Vector3 l, float row, bool up, int lane, out float z, out float laneY)
        {
            laneY = ((lane % 7) - 3) * 0.004f;
            float laneZ = (((lane / 7) % 5) - 2) * 0.005f;
            z = _ductZ + laneZ;
            float dir = row > l.y ? 1f : -1f;                 // hacia dónde queda la canaleta (en Y local)
            float wall = row - dir * _halfSize;              // pared por la que entra
            float slotZ = PlateZ - SlotHeight;
            float sx = Mathf.Round(l.x / SlotPitch) * SlotPitch;

            // Entra de costado al borne (por el agujero, debajo del tornillo), como en un aparato real.
            float s = up ? 1f : -1f;
            pts.Add(new Vector3(l.x, l.y + s * 0.004f, l.z + 0.0035f));
            pts.Add(new Vector3(l.x, l.y + s * 0.016f, l.z + 0.0035f));
            pts.Add(new Vector3(l.x, l.y + s * 0.016f + dir * 0.006f, l.z - 0.004f));
            pts.Add(new Vector3(sx, wall - dir * 0.012f, Mathf.Lerp(l.z, slotZ, 0.6f)));
            pts.Add(new Vector3(sx, wall - dir * 0.004f, slotZ));                  // frente a la ranura
            pts.Add(new Vector3(sx, wall + dir * 0.006f, slotZ));                  // adentro
            pts.Add(new Vector3(sx, row + laneY, z));
        }

        private void Middle(List<Vector3> pts, float xa, float rowA, float xb, float rowB, float z, float laneY)
        {
            if (Mathf.Approximately(rowA, rowB)) return;
            float col = NearestColumn((xa + xb) * 0.5f);
            pts.Add(new Vector3(col + laneY, rowA + laneY, z));
            pts.Add(new Vector3(col + laneY, rowB + laneY, z));
        }

        private List<Vector3> ToWorld(List<Vector3> pts)
        {
            var smooth = Fillet(pts, 0.008f);
            for (int i = 0; i < smooth.Count; i++) smooth[i] = transform.TransformPoint(smooth[i]);
            return smooth;
        }

        private float NearestRow(float y)
        {
            float best = _rows[0];
            foreach (var r in _rows) if (Mathf.Abs(r - y) < Mathf.Abs(best - y)) best = r;
            return best;
        }

        private float ExitRow(float y, bool up)
        {
            float best = float.NaN;
            foreach (var r in _rows)
            {
                bool ok = up ? r > y : r < y;
                if (!ok) continue;
                if (float.IsNaN(best) || Mathf.Abs(r - y) < Mathf.Abs(best - y)) best = r;
            }
            if (!float.IsNaN(best)) return best;
            // Sin canaleta en esa dirección: la más cercana.
            best = _rows[0];
            foreach (var r in _rows) if (Mathf.Abs(r - y) < Mathf.Abs(best - y)) best = r;
            return best;
        }

        private float NearestColumn(float x)
        {
            float best = _columns[0];
            foreach (var c in _columns) if (Mathf.Abs(c - x) < Mathf.Abs(best - x)) best = c;
            return best;
        }

        /// <summary>Redondea las esquinas de la poligonal con curvas cuadráticas.</summary>
        private static List<Vector3> Fillet(List<Vector3> p, float radius)
        {
            var o = new List<Vector3> { p[0] };
            for (int i = 1; i < p.Count - 1; i++)
            {
                Vector3 a = p[i - 1], b = p[i], c = p[i + 1];
                float r = Mathf.Min(radius, Vector3.Distance(a, b) * 0.45f, Vector3.Distance(b, c) * 0.45f);
                Vector3 s = b + (a - b).normalized * r;
                Vector3 e = b + (c - b).normalized * r;
                const int n = 4;
                for (int k = 0; k <= n; k++)
                {
                    float t = k / (float)n, u = 1f - t;
                    o.Add(u * u * s + 2f * u * t * b + t * t * e);
                }
            }
            o.Add(p[p.Count - 1]);
            return o;
        }
    }
}
