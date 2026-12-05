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

        /// <summary>Recorrido del cable entre dos bornes, en coordenadas de mundo.</summary>
        public List<Vector3> Route(Terminal a, Terminal b, int lane)
        {
            var t = transform;
            Vector3 la = t.InverseTransformPoint(a.transform.position);
            Vector3 lb = t.InverseTransformPoint(b.transform.position);
            float rowA = ExitRow(la.y, a.Side == TerminalSide.Top);
            float rowB = ExitRow(lb.y, b.Side == TerminalSide.Top);

            // Cada cable usa un "carril" levemente distinto dentro de la canaleta para no superponerse.
            float laneY = ((lane % 7) - 3) * 0.004f;
            float laneZ = (((lane / 7) % 5) - 2) * 0.005f;
            float z = _ductZ + laneZ;

            var pts = new List<Vector3>();
            float outA = la.z - 0.006f, outB = lb.z - 0.006f;
            pts.Add(new Vector3(la.x, la.y, la.z - 0.003f));
            pts.Add(new Vector3(la.x, Mathf.Lerp(la.y, rowA, 0.35f), outA));
            pts.Add(new Vector3(la.x, rowA + laneY, z));
            if (Mathf.Approximately(rowA, rowB))
            {
                pts.Add(new Vector3(lb.x, rowB + laneY, z));
            }
            else
            {
                float col = NearestColumn((la.x + lb.x) * 0.5f);
                pts.Add(new Vector3(col + laneY, rowA + laneY, z));
                pts.Add(new Vector3(col + laneY, rowB + laneY, z));
                pts.Add(new Vector3(lb.x, rowB + laneY, z));
            }
            pts.Add(new Vector3(lb.x, Mathf.Lerp(lb.y, rowB, 0.35f), outB));
            pts.Add(new Vector3(lb.x, lb.y, lb.z - 0.003f));

            var smooth = Fillet(pts, 0.012f);
            for (int i = 0; i < smooth.Count; i++) smooth[i] = t.TransformPoint(smooth[i]);
            return smooth;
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
