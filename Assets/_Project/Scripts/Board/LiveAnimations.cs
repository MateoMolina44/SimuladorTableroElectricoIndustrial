using System.Collections.Generic;
using Tablero.Board.Circuit;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Animaciones en vivo del tablero energizado: luces piloto que se encienden (con luz real), indicador del
    /// contactor que baja al cerrar, botones que se hunden al apretarlos y puntos de luz que recorren los cables por
    /// los que circula corriente (más rápido cuanto más corriente).
    /// </summary>
    public sealed class LiveAnimations : MonoBehaviour
    {
        [SerializeField] private BoardSimulation _board;

        private const int DotsPerWire = 3;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private sealed class PieceFx
        {
            public Transform Cap;
            public Vector3 CapRest;
            public Material Lens;
            public Color LensColor;
            public Light Glow;
        }

        private readonly Dictionary<DinMountable, PieceFx> _pieces = new Dictionary<DinMountable, PieceFx>();
        private readonly Dictionary<Wire, (Transform[] dots, float phase)> _flows = new Dictionary<Wire, (Transform[], float)>();
        private Material _dotMat;
        private Mesh _dotMesh;
        private readonly List<DinMountable> _seen = new List<DinMountable>();

        private void Awake()
        {
            if (_board == null) _board = FindFirstObjectByType<BoardSimulation>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _dotMat = new Material(shader);
            _dotMat.SetColor("_BaseColor", new Color(1f, 0.92f, 0.35f));
            _dotMat.color = new Color(1f, 0.92f, 0.35f);
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _dotMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }

        private void Update()
        {
            if (_board == null) return;
            bool on = _board.Energized;
            var a = _board.Analysis;
            float dt = Time.deltaTime;

            _seen.Clear();
            _seen.AddRange(FindObjectsByType<DinMountable>(FindObjectsSortMode.None));
            foreach (var p in _seen)
            {
                if (p == null || p.Definition == null) continue;
                var fx = Fx(p);
                switch (p.Definition.Kind)
                {
                    case ComponentKind.Contactor:
                        // El indicador del frente baja cuando la bobina cierra los contactos.
                        MoveCap(fx, p, on && a.CoilsOn.Contains(p.name) ? -p.transform.up * 0.004f : Vector3.zero, dt);
                        break;
                    case ComponentKind.PushButton:
                        MoveCap(fx, p, p.IsPressed ? p.transform.forward * 0.003f : Vector3.zero, dt);
                        break;
                    case ComponentKind.PilotLight:
                        Light(fx, p, on && a.LightsOn.Contains(p.name));
                        break;
                }
            }

            UpdateFlows(on, a, dt);
        }

        private PieceFx Fx(DinMountable p)
        {
            if (_pieces.TryGetValue(p, out var fx)) return fx;
            fx = new PieceFx();
            var cap = DinMountable.FindDeep(p.transform, "Cap");
            if (cap != null) { fx.Cap = cap; fx.CapRest = cap.localPosition; }
            var lens = DinMountable.FindDeep(p.transform, "Lens");
            if (lens != null && lens.TryGetComponent(out Renderer r))
            {
                fx.Lens = r.material;
                fx.Lens.EnableKeyword("_EMISSION");
                fx.LensColor = fx.Lens.HasProperty("_BaseColor") ? fx.Lens.GetColor("_BaseColor") : fx.Lens.color;
                var lg = new GameObject("Pilot Glow").AddComponent<Light>();
                lg.transform.SetParent(lens, false);
                lg.transform.position = lens.position - p.transform.forward * 0.02f;
                lg.type = LightType.Point;
                lg.range = 0.05f;
                lg.intensity = 0f;
                lg.color = fx.LensColor;
                fx.Glow = lg;
            }
            _pieces[p] = fx;
            return fx;
        }

        private static void MoveCap(PieceFx fx, DinMountable p, Vector3 worldOffset, float dt)
        {
            if (fx.Cap == null || fx.Cap.parent == null) return;
            Vector3 target = fx.CapRest + fx.Cap.parent.InverseTransformVector(worldOffset);
            fx.Cap.localPosition = Vector3.MoveTowards(fx.Cap.localPosition, target, dt * 0.25f);
        }

        private static void Light(PieceFx fx, DinMountable p, bool lit)
        {
            if (fx.Lens == null) return;
            var c = fx.LensColor;
            fx.Lens.SetColor(EmissionId, lit ? new Color(c.r, c.g, c.b) * 1.6f : Color.black);
            if (fx.Glow != null) fx.Glow.intensity = Mathf.MoveTowards(fx.Glow.intensity, lit ? 0.06f : 0f, Time.deltaTime * 2f);
        }

        // ---------- Corriente por los cables ----------

        private void UpdateFlows(bool on, CircuitAnalysis a, float dt)
        {
            foreach (var w in Wire.All)
            {
                if (w == null || w.Points == null || w.Points.Count < 2) continue;
                float amps = on ? Current(w, a) : 0f;
                if (!_flows.TryGetValue(w, out var f))
                {
                    if (amps <= 0f) continue;
                    f = (MakeDots(w), 0f);
                }
                bool show = amps > 0f;
                foreach (var d in f.dots) if (d != null) d.gameObject.SetActive(show);
                if (!show) { _flows[w] = f; continue; }

                float speed = 0.04f + 0.025f * Mathf.Sqrt(amps);          // m/s (visual)
                f.phase = Mathf.Repeat(f.phase + speed * dt / Mathf.Max(0.05f, w.LengthM), 1f);
                for (int k = 0; k < f.dots.Length; k++)
                {
                    float t = Mathf.Repeat(f.phase + k / (float)f.dots.Length, 1f);
                    f.dots[k].position = Along(w.Points, t) + Vector3.up * 0.002f;
                }
                _flows[w] = f;
            }
            // Cables borrados.
            var dead = new List<Wire>();
            foreach (var kv in _flows) if (kv.Key == null) dead.Add(kv.Key);
            foreach (var d in dead)
            {
                foreach (var t in _flows[d].dots) if (t != null) Destroy(t.gameObject);
                _flows.Remove(d);
            }
        }

        private Transform[] MakeDots(Wire w)
        {
            var dots = new Transform[DotsPerWire];
            float size = Mathf.Sqrt(w.SectionMm2 / Mathf.PI) * 0.002f + 0.0035f;
            for (int i = 0; i < dots.Length; i++)
            {
                var go = new GameObject("Current Dot");
                go.transform.SetParent(w.transform, false);
                go.transform.localScale = Vector3.one * size;
                go.AddComponent<MeshFilter>().sharedMesh = _dotMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _dotMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dots[i] = go.transform;
            }
            return dots;
        }

        /// <summary>Corriente aproximada del cable: los de potencia llevan la del motor; los de comando, la de bobinas y pilotos.</summary>
        private float Current(Wire w, CircuitAnalysis a)
        {
            bool liveA = Live(a, w.A), liveB = Live(a, w.B);
            if (!liveA || !liveB) return 0f;
            foreach (var (term, _) in a.PowerTerminals)
            {
                if (term == w.A.Address || term == w.B.Address)
                    return (float)_board.Result.CurrentA;
            }
            return a.CoilsOn.Count + a.LightsOn.Count > 0 ? 0.05f : 0f;
        }

        private static bool Live(CircuitAnalysis a, Terminal t) =>
            a.TerminalSources.TryGetValue(t.Address, out var s) && (s & Source.Phases) != 0;

        private static Vector3 Along(IReadOnlyList<Vector3> pts, float t)
        {
            float total = 0f;
            for (int i = 1; i < pts.Count; i++) total += Vector3.Distance(pts[i - 1], pts[i]);
            float d = t * total;
            for (int i = 1; i < pts.Count; i++)
            {
                float l = Vector3.Distance(pts[i - 1], pts[i]);
                if (d <= l) return Vector3.Lerp(pts[i - 1], pts[i], l > 1e-6f ? d / l : 0f);
                d -= l;
            }
            return pts[pts.Count - 1];
        }
    }
}
