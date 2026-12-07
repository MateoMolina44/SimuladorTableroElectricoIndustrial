using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Función del conductor, que define su color normalizado (IEC 60445).</summary>
    public enum ConductorRole { L1, L2, L3, Neutral, ProtectiveEarth, Control }

    /// <summary>Largo de pelado de la punta del cable.</summary>
    public enum StripLength
    {
        Short,   // 3 mm: el tornillo agarra aislación → contacto malo
        Correct, // 10 mm
        Long,    // 18 mm: cobre expuesto → riesgo de cortocircuito con el borne vecino
    }

    /// <summary>Cable entre dos bornes. Su geometría se genera como un tubo con curva de caída.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Wire : MonoBehaviour
    {
        public const int MaxWiresPerTerminal = 2;
        public static readonly float[] Sections = { 1.5f, 2.5f, 4f, 6f, 10f, 16f };

        private static readonly List<Wire> AllWires = new List<Wire>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public Terminal A { get; private set; }
        public Terminal B { get; private set; }
        public float SectionMm2 { get; private set; }
        public ConductorRole Role { get; private set; }
        public StripLength Strip { get; private set; }
        public float LengthM { get; private set; }

        public static IReadOnlyList<Wire> All => AllWires;
        public static event Action<Wire> Created;
        public static event Action<Wire> Removed;

        public static Color RoleColor(ConductorRole role)
        {
            switch (role)
            {
                case ConductorRole.L1: return new Color(0.4f, 0.22f, 0.1f);    // marrón
                case ConductorRole.L2: return new Color(0.06f, 0.06f, 0.06f);  // negro
                case ConductorRole.L3: return new Color(0.5f, 0.5f, 0.52f);    // gris
                case ConductorRole.Neutral: return new Color(0.1f, 0.35f, 0.85f);
                case ConductorRole.ProtectiveEarth: return new Color(0.3f, 0.7f, 0.2f);
                default: return new Color(0.8f, 0.1f, 0.1f);                     // comando: rojo
            }
        }

        public static string RoleName(ConductorRole role) => role switch
        {
            ConductorRole.L1 => "L1 (marrón)",
            ConductorRole.L2 => "L2 (negro)",
            ConductorRole.L3 => "L3 (gris)",
            ConductorRole.Neutral => "N (azul)",
            ConductorRole.ProtectiveEarth => "PE (verde-amarillo)",
            _ => "Comando (rojo)",
        };

        public static int CountAt(Terminal t)
        {
            int n = 0;
            foreach (var w in AllWires) if (w.A == t || w.B == t) n++;
            return n;
        }

        public static bool Exists(Terminal a, Terminal b)
        {
            foreach (var w in AllWires)
            {
                if ((w.A == a && w.B == b) || (w.A == b && w.B == a)) return true;
            }
            return false;
        }

        public void Setup(Terminal a, Terminal b, float sectionMm2, ConductorRole role, StripLength strip, Material material)
        {
            A = a;
            B = b;
            SectionMm2 = sectionMm2;
            Role = role;
            Strip = strip;
            name = $"W {a.Address}-{b.Address}";

            var r = GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, RoleColor(role));
            r.SetPropertyBlock(block);

            Rebuild();
            AllWires.Add(this);
            Created?.Invoke(this);
        }

        /// <summary>Tiñe la aislación según temperatura: color del rol hasta 60 °C, naranja a 90 °C, rojo/negro quemado a 140 °C.</summary>
        public void SetHeat(float tempC)
        {
            var c = RoleColor(Role);
            if (tempC > 60f) c = Color.Lerp(c, new Color(1f, 0.45f, 0.05f), Mathf.InverseLerp(60f, 90f, tempC));
            if (tempC > 90f) c = Color.Lerp(c, new Color(0.25f, 0.05f, 0.02f), Mathf.InverseLerp(90f, 140f, tempC));
            var r = GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(block);
        }

        public bool Touches(Terminal t) => A == t || B == t;

        public Terminal Other(Terminal t) => t == A ? B : A;

        // ---------- Cuerda (Verlet) ----------
        // El cable es una cadena de partículas con largo fijo: arranca tendido por las canaletas y después cae por
        // gravedad (hacia la placa, el tablero está acostado), se apoya sobre la placa y las piezas, queda dentro
        // de las canaletas por las que pasa y se puede agarrar y tironear con la mano.
        private const float Segment = 0.012f;    // m entre partículas
        private const float Slack = 1.05f;       // 12 % más largo que el recorrido: comba visible, cable flojo
        private const int Iterations = 24;
        private static readonly Vector3 Gravity = new Vector3(0f, -9.81f, 0f);

        private Vector3[] _pos, _prev;
        // Caja (local) de la canaleta a la que pertenece cada partícula; los tramos tendidos por canaleta no se salen.
        private (bool on, Vector3 min, Vector3 max)[] _duct;
        private float _rest;
        private float _radius;
        private int _grabbed = -1;
        private Vector3 _grabTarget;
        private int _calm;
        private bool _asleep;
        private readonly List<(Vector3 min, Vector3 max)> _obstacles = new List<(Vector3, Vector3)>();

        public bool Asleep => _asleep;
        /// <summary>Puntos actuales de la cuerda (mundo), para animar la corriente.</summary>
        public IReadOnlyList<Vector3> Points => _pos;

        /// <summary>Regenera el cable desde el recorrido por canaletas (al crearlo o si se movió una pieza).</summary>
        public void Rebuild()
        {
            _radius = Mathf.Sqrt(SectionMm2 / Mathf.PI) * 0.001f + 0.0008f; // cobre + aislación
            InitFrom(BuildPath(A, B), Slack);
        }

        /// <summary>El cable conserva el recorrido que le dio el usuario al llevarlo (cuerda en la mano).</summary>
        public void AdoptPath(IReadOnlyList<Vector3> path)
        {
            if (path == null || path.Count < 4) return;
            var pts = new List<Vector3>(path);
            pts[0] = EndA(out Vector3 la); pts[1] = la;
            pts[pts.Count - 1] = EndB(out Vector3 lb); pts[pts.Count - 2] = lb;
            InitFrom(pts, 1.01f);
        }

        private void InitFrom(IReadOnlyList<Vector3> path, float slack)
        {
            LengthM = 0f;
            for (int i = 1; i < path.Count; i++) LengthM += Vector3.Distance(path[i - 1], path[i]);

            // Remuestreo uniforme del recorrido.
            int n = Mathf.Max(4, Mathf.CeilToInt(LengthM / Segment) + 1);
            _pos = new Vector3[n];
            _prev = new Vector3[n];
            int seg = 0;
            float acc = 0f;
            for (int i = 0; i < n; i++)
            {
                float d = LengthM * i / (n - 1);
                while (seg < path.Count - 2 && acc + Vector3.Distance(path[seg], path[seg + 1]) < d)
                {
                    acc += Vector3.Distance(path[seg], path[seg + 1]);
                    seg++;
                }
                float l = Vector3.Distance(path[seg], path[seg + 1]);
                _pos[i] = _prev[i] = Vector3.Lerp(path[seg], path[seg + 1], l > 1e-6f ? (d - acc) / l : 0f);
            }
            _rest = LengthM * slack / (n - 1);
            _duct = new (bool, Vector3, Vector3)[n];
            var ducts = CableDucts.Active;
            if (ducts != null)
            {
                for (int i = 2; i < n - 2; i++)
                {
                    Vector3 lp = ducts.transform.InverseTransformPoint(_pos[i]);
                    if (ducts.DuctBox(lp, _radius, out Vector3 dmin, out Vector3 dmax) && lp.z >= dmin.z + 0.004f)
                        _duct[i] = (true, dmin + new Vector3(0f, 0f, 0.004f), dmax);
                }
            }
            WakeUp();
            BuildMesh(true);
        }

        /// <summary>Vuelve a simular (por ejemplo, se movió una pieza o se agarró el cable).</summary>
        public void WakeUp()
        {
            _asleep = false;
            _calm = 0;
            CollectObstacles();
        }

        /// <summary>Partícula más cercana a un punto (para agarrar el cable).</summary>
        public int NearestPoint(Vector3 world)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 2; i < _pos.Length - 2; i++)
            {
                float d = (_pos[i] - world).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        public void Grab(int index, Vector3 target)
        {
            _grabbed = index;
            _grabTarget = target;
            if (_asleep) WakeUp();
        }

        public void Release() => _grabbed = -1;

        private void LateUpdate()
        {
            if (_pos == null || A == null || B == null) return;
            if (_asleep && !Moved()) return;
            if (_asleep) WakeUp();

            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            int sub = 2;
            float h = dt / sub;
            float moved = 0f;
            for (int k = 0; k < sub; k++) moved += Simulate(h);

            BuildMesh(false);
            if (_grabbed < 0 && moved < 1e-5f) _calm++; else _calm = 0;
            if (_calm > 20)
            {
                _asleep = true;
                BuildMesh(true);
            }
        }

        private bool Moved()
        {
            return (EndA(out _) - _pos[0]).sqrMagnitude > 1e-8f || (EndB(out _) - _pos[_pos.Length - 1]).sqrMagnitude > 1e-8f;
        }

        // Cada punta entra de costado al borne: la primera partícula sobre el tornillo y la segunda
        // un poco hacia afuera, ambas fijas.
        private Vector3 EndA(out Vector3 lead) => End(A, out lead);
        private Vector3 EndB(out Vector3 lead) => End(B, out lead);

        private static Vector3 End(Terminal t, out Vector3 lead) => CableRope.TerminalEnd(t, out lead);

        private float Simulate(float h)
        {
            int n = _pos.Length;
            float moved = 0f;
            const float damping = 0.96f;
            for (int i = 0; i < n; i++)
            {
                Vector3 v = (_pos[i] - _prev[i]) * damping;
                _prev[i] = _pos[i];
                _pos[i] += v + Gravity * (h * h);
                moved += v.sqrMagnitude;
            }

            // Rigidez del conductor: suaviza los quiebres (un cable no hace zigzag).
            for (int i = 2; i < n - 2; i++)
                if (i != _grabbed) _pos[i] = Vector3.Lerp(_pos[i], (_pos[i - 1] + _pos[i + 1]) * 0.5f, 0.2f);

            Vector3 a = EndA(out Vector3 la), b = EndB(out Vector3 lb);
            var ducts = CableDucts.Active;
            Transform space = ducts != null ? ducts.transform : null;
            for (int it = 0; it < Iterations; it++)
            {
                _pos[0] = a; _pos[1] = la;
                _pos[n - 1] = b; _pos[n - 2] = lb;
                if (_grabbed > 1 && _grabbed < n - 2) _pos[_grabbed] = _grabTarget;

                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 d = _pos[i + 1] - _pos[i];
                    float len = d.magnitude;
                    if (len < 1e-7f) continue;
                    // Cuerda: no se estira, pero sí puede quedar floja.
                    if (len <= _rest) continue;
                    Vector3 corr = d * (0.5f * (len - _rest) / len);
                    bool fixA = i <= 1 || i == _grabbed, fixB = i + 1 >= n - 2 || i + 1 == _grabbed;
                    if (fixA && fixB) continue;
                    if (fixA) _pos[i + 1] -= corr * 2f;
                    else if (fixB) _pos[i] += corr * 2f;
                    else { _pos[i] += corr; _pos[i + 1] -= corr; }
                }

                if (space != null && it % 4 == 3) Collide(space, ducts);
            }
            if (space != null) Collide(space, ducts);
            _pos[0] = a; _pos[1] = la;
            _pos[n - 1] = b; _pos[n - 2] = lb;
            return moved;
        }

        /// <summary>Placa, canaletas y piezas, en coordenadas locales del gabinete.</summary>
        private void Collide(Transform space, CableDucts ducts)
        {
            float plate = ducts.PlateZ - _radius;
            for (int i = 2; i < _pos.Length - 2; i++)
            {
                if (i == _grabbed) continue;
                Vector3 p = space.InverseTransformPoint(_pos[i]);
                Vector3 q = p;
                if (q.z > plate) q.z = plate;
                if (_duct[i].on)
                {
                    // Tramo dentro de la canaleta: queda adentro (como con la tapa puesta).
                    q = Vector3.Max(_duct[i].min, Vector3.Min(_duct[i].max, q));
                }
                else if (ducts.DuctBox(q, _radius, out Vector3 dmin, out Vector3 dmax))
                {
                    q.x = Mathf.Clamp(q.x, dmin.x, dmax.x);
                    q.y = Mathf.Clamp(q.y, dmin.y, dmax.y);
                    q.z = Mathf.Min(q.z, dmax.z);
                }
                else
                {
                    // Por encima de las piezas: se empuja hacia el frente (hacia la cámara).
                    foreach (var (min, max) in _obstacles)
                    {
                        if (q.x > min.x - _radius && q.x < max.x + _radius && q.y > min.y - _radius && q.y < max.y + _radius
                            && q.z > min.z - _radius && q.z < max.z)
                            q.z = min.z - _radius;
                    }
                }
                if (q != p) _pos[i] = space.TransformPoint(q);
            }
        }

        private void CollectObstacles()
        {
            _obstacles.Clear();
            var ducts = CableDucts.Active;
            if (ducts == null) return;
            var space = ducts.transform;
            foreach (var piece in FindObjectsByType<DinMountable>(FindObjectsSortMode.None))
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

        private void BuildMesh(bool withCollider)
        {
            var mesh = WireMeshBuilder.Tube(_pos, _radius, 8, transform);
            var filter = GetComponent<MeshFilter>();
            var col = GetComponent<MeshCollider>();
            var old = filter.sharedMesh;
            filter.sharedMesh = mesh;
            // La malla del collider se actualiza solo cuando el cable queda quieto (es cara de recalcular).
            if (withCollider)
            {
                if (col == null) col = gameObject.AddComponent<MeshCollider>();
                var oldCol = col.sharedMesh;
                col.sharedMesh = mesh;
                if (oldCol != null && oldCol != old) Destroy(oldCol);
            }
            if (old != null && (col == null || col.sharedMesh != old)) Destroy(old);
        }

        /// <summary>
        /// Ruta: sale perpendicular al frente desde cada borne, sube/baja hacia la canaleta más cercana
        /// en vertical y se une con una curva de Bézier.
        /// </summary>
        private List<Vector3> BuildPath(Terminal a, Terminal b)
        {
            if (CableDucts.Active != null) return CableDucts.Active.Route(a, b, Mathf.Abs(GetInstanceID()) % 35);

            Vector3 pa = a.transform.position, pb = b.transform.position;
            Vector3 outA = -a.Owner.transform.forward, outB = -b.Owner.transform.forward;
            Vector3 dirA = a.Side == TerminalSide.Top ? a.Owner.transform.up : -a.Owner.transform.up;
            Vector3 dirB = b.Side == TerminalSide.Top ? b.Owner.transform.up : -b.Owner.transform.up;

            float span = Vector3.Distance(pa, pb);
            float lead = Mathf.Clamp(span * 0.35f, 0.03f, 0.12f);
            Vector3 c1 = pa + outA * 0.015f + dirA * lead;
            Vector3 c2 = pb + outB * 0.015f + dirB * lead;

            var pts = new List<Vector3> { pa + outA * 0.004f };
            const int steps = 24;
            Vector3 p0 = pa + outA * 0.012f, p3 = pb + outB * 0.012f;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1f - t;
                pts.Add(u * u * u * p0 + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * p3);
            }
            pts.Add(pb + outB * 0.004f);
            return pts;
        }

        private void OnDestroy()
        {
            var filter = GetComponent<MeshFilter>();
            var col = GetComponent<MeshCollider>();
            if (col != null && col.sharedMesh != null && (filter == null || col.sharedMesh != filter.sharedMesh)) Destroy(col.sharedMesh);
            if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
            if (AllWires.Remove(this)) Removed?.Invoke(this);
        }
    }
}
