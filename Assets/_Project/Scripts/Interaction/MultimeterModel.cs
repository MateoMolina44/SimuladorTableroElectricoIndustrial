using System.Globalization;
using Tablero.Board;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Multímetro en 3D: el equipo con su pantalla de dígitos y perilla, dos puntas que se apoyan en los bornes
    /// (o una pinza que abraza el cable) y los cables que las unen al equipo.
    /// </summary>
    public sealed class MultimeterModel : MonoBehaviour
    {
        private Multimeter _meter;
        private ToolSelector _tools;
        private UIDocument _ui;
        private Transform _root, _body, _red, _black, _clamp, _jawL, _jawR, _redJack, _blackJack;
        private LineRenderer _redLead, _blackLead;
        private TextMesh _value, _unit, _mode;
        private float _shown, _target, _closed, _knobAngle;
        private Transform _knob;
        private Vector3 _redPos, _blackPos, _clampPos;
        private bool _wasShown;

        public void Init(Multimeter meter, ToolSelector tools, UIDocument ui)
        {
            _meter = meter;
            _tools = tools;
            _ui = ui;
            _root = new GameObject("Multimeter Model").transform;
            BuildBody();
            _red = BuildProbe("Probe Red", Model3D.Red);
            _black = BuildProbe("Probe Black", Model3D.Dark);
            BuildClamp();
            _redLead = Lead("Lead Red", Model3D.Red);
            _blackLead = Lead("Lead Black", Model3D.Dark);
            _root.gameObject.SetActive(false);
        }

        // Modelo «MultiMeter - FREE» de Mathieu Godard (CC BY 4.0): ancho 1,06, acostado, pantalla hacia +Z.
        private void BuildBody()
        {
            _body = Model3D.Group("Body", _root);
            var prefab = Resources.Load<GameObject>("Models3D/Meter");
            if (prefab != null)
            {
                var model = Instantiate(prefab, _body, false);
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                _knob = SplitKnob(model.GetComponentInChildren<MeshFilter>());
            }
            // Los números van sobre la pantalla del propio modelo (a la textura se le borró el valor impreso).
            var ink = new Color(0.05f, 0.09f, 0.05f);
            _value = Model3D.Text(_body, new Vector3(0.19f, 0.18f, 0.65f), 0.2f, ink, TextAnchor.MiddleRight);
            _unit = Model3D.Text(_body, new Vector3(0.27f, 0.18f, 0.62f), 0.11f, ink);
            _mode = Model3D.Text(_body, new Vector3(-0.25f, 0.18f, 0.765f), 0.065f, ink);
            _redJack = Model3D.Group("Jack Red", _body, new Vector3(0.297f, 0.17f, -0.77f));
            _blackJack = Model3D.Group("Jack Black", _body, new Vector3(0.045f, 0.17f, -0.77f));
            // Fichas enchufadas: los cables salen de ellas y no del aire.
            Plug(ref _redJack, Model3D.Red);
            Plug(ref _blackJack, Model3D.Dark);
        }

        // Perilla del modelo (en coordenadas de su malla): centro y radio, alto de la placa.
        private static readonly Vector2 KnobCenter = new Vector2(-0.009f, 0.087f);
        private const float KnobRadius = 0.3f, PanelHeight = 0.175f;

        /// <summary>Separa la perilla del resto de la malla para poder girarla según el modo.</summary>
        private static Transform SplitKnob(MeshFilter filter)
        {
            if (filter == null) return null;
            var src = filter.sharedMesh;
            var v = src.vertices;
            bool In(int i) => new Vector2(v[i].x - KnobCenter.x, v[i].z - KnobCenter.y).magnitude < KnobRadius;
            var rest = new System.Collections.Generic.List<int>[src.subMeshCount];
            var knob = new System.Collections.Generic.List<int>();
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                rest[sm] = new System.Collections.Generic.List<int>();
                var tris = src.GetTriangles(sm);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    bool k = In(a) && In(b) && In(c) && Mathf.Max(v[a].y, v[b].y, v[c].y) > PanelHeight;
                    (k ? knob : rest[sm]).Add(a); (k ? knob : rest[sm]).Add(b); (k ? knob : rest[sm]).Add(c);
                }
            }
            var body = Object.Instantiate(src);
            for (int sm = 0; sm < src.subMeshCount; sm++) body.SetTriangles(rest[sm], sm);
            filter.sharedMesh = body;

            var pivot = new Vector3(KnobCenter.x, 0f, KnobCenter.y);
            var kv = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) kv[i] = v[i] - pivot;
            var mesh = new Mesh { vertices = kv, normals = src.normals, uv = src.uv, tangents = src.tangents };
            mesh.SetTriangles(knob, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("Knob");
            go.transform.SetParent(filter.transform, false);
            go.transform.localPosition = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = filter.GetComponent<MeshRenderer>().sharedMaterial;
            return go.transform;
        }

        /// <summary>Ficha banana en el borne del equipo; deja en <paramref name="jack"/> la salida del cable.</summary>
        private static void Plug(ref Transform jack, Color color)
        {
            Model3D.Part(jack, PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(0.14f, 0.04f, 0.14f), color);
            Model3D.Part(jack, PrimitiveType.Capsule, new Vector3(0f, 0.12f, 0f), new Vector3(0.1f, 0.09f, 0.1f), color);
            jack = Model3D.Group("Cable End", jack, new Vector3(0f, 0.18f, 0f));
        }

        // Punta: la parte metálica toca en el origen y el mango va hacia +Y.
        private Transform BuildProbe(string name, Color color)
        {
            var probe = Model3D.Group(name, _root);
            Model3D.Part(probe, PrimitiveType.Cylinder, new Vector3(0f, 0.13f, 0f), new Vector3(0.03f, 0.26f, 0.03f), Model3D.Steel);
            Model3D.Part(probe, PrimitiveType.Cylinder, new Vector3(0f, 0.29f, 0f), new Vector3(0.17f, 0.05f, 0.17f), color);
            Model3D.Part(probe, PrimitiveType.Capsule, new Vector3(0f, 0.62f, 0f), new Vector3(0.12f, 0.66f, 0.12f), color);
            return probe;
        }

        // Pinza amperométrica: dos medias lunas que abrazan el cable.
        private void BuildClamp()
        {
            _clamp = Model3D.Group("Clamp", _root);
            _jawL = Model3D.Group("Jaw L", _clamp, new Vector3(0f, 0f, -0.28f));
            _jawR = Model3D.Group("Jaw R", _clamp, new Vector3(0f, 0f, -0.28f));
            foreach (var (jaw, side) in new[] { (_jawL, -1f), (_jawR, 1f) })
                for (int i = 0; i < 7; i++)
                {
                    float a = Mathf.Deg2Rad * (12f + i * 26f);
                    var pos = new Vector3(side * Mathf.Sin(a) * 0.28f, 0f, 0.28f - Mathf.Cos(a) * 0.28f);
                    Model3D.Part(jaw, PrimitiveType.Cube, pos, new Vector3(0.14f, 0.11f, 0.1f), Model3D.Yellow,
                        new Vector3(0f, -side * Mathf.Rad2Deg * a, 0f));
                }
            Model3D.Part(_clamp, PrimitiveType.Cube, new Vector3(0f, 0f, -0.42f), new Vector3(0.26f, 0.14f, 0.28f), Model3D.Dark);
        }

        private LineRenderer Lead(string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            var line = go.AddComponent<LineRenderer>();
            // Material propio a partir de una primitiva: sirve igual en el ejecutable.
            var sample = Model3D.Part(go.transform, PrimitiveType.Cube, Vector3.zero, Vector3.zero, color);
            line.sharedMaterial = sample.material;
            Destroy(sample.gameObject);
            line.positionCount = 24;
            line.numCapVertices = 4;
            line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        private void LateUpdate()
        {
            bool show = _tools != null && _tools.IsActive(ToolKind.Multimeter) && _tools.InBoardView;
            _root.gameObject.SetActive(show);
            if (!show) { _wasShown = false; return; }

            var cam = _tools.CameraController.Camera;
            float span = _tools.CameraController.Span;
            // El equipo queda siempre en el mismo lugar de la pantalla (abajo a la derecha, grande y de frente, como parte del HUD).
            var board = new Plane(Vector3.up, new Vector3(0f, 1.02f, 0f));
            var center = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            float distance = board.Raycast(center, out float d) ? d * 0.55f : 0.5f;
            Vector3 anchor = cam.ViewportToWorldPoint(new Vector3(0.845f, 0.345f, distance));
            float screenWidth = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            _body.position = anchor;
            _body.rotation = cam.transform.rotation * Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(-4f, 0f, 0f);
            _body.localScale = Vector3.one * (screenWidth * 0.164f);

            float size = Mathf.Clamp(span * 0.16f, 0.022f, 0.19f);
            Probes(cam, size, distance);
            Display();
            _wasShown = true;
        }

        private void Probes(Camera cam, float size, float distance)
        {
            var mouse = Mouse.current;
            Vector3 cursor = _redPos;
            bool pointing = mouse != null && !UiPointerGate.IsOverUi(_ui)
                            && _tools.CameraController.BoardPoint(mouse.position.ReadValue(), out cursor);
            if (pointing)
            {
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                float far = Physics.Raycast(ray, out RaycastHit hit, 10f) ? hit.distance : Vector3.Distance(ray.origin, cursor);
                cursor = ray.GetPoint(Mathf.Max(far - 0.05f, far * 0.7f));
            }
            float k = _wasShown ? 1f - Mathf.Exp(-18f * Time.deltaTime) : 1f;
            bool clamp = _meter.ClampMode;
            _red.gameObject.SetActive(!clamp);
            _black.gameObject.SetActive(!clamp);
            _clamp.gameObject.SetActive(clamp);
            _blackLead.enabled = !clamp;

            float width = size * 0.035f;
            if (clamp)
            {
                var wire = _meter.Clamped;
                Vector3 goal = wire != null ? wire.GetComponent<Renderer>().bounds.center + Vector3.up * 0.012f
                    : pointing ? cursor : _redJack.position;
                _clampPos = Vector3.Lerp(_clampPos, goal, k);
                _closed = Mathf.MoveTowards(_closed, wire != null ? 1f : 0f, Time.deltaTime * 4f);
                _clamp.position = _clampPos;
                _clamp.localScale = Vector3.one * size * 0.7f;
                _jawL.localRotation = Quaternion.Euler(0f, -Mathf.Lerp(30f, 0f, _closed), 0f);
                _jawR.localRotation = Quaternion.Euler(0f, Mathf.Lerp(30f, 0f, _closed), 0f);
                Cable(_redLead, _redJack.position, _clamp.TransformPoint(new Vector3(0f, 0f, -0.55f)), width);
                return;
            }

            var red = _meter.Red;
            var black = _meter.Black;
            Vector3 redAxis = new Vector3(-0.5f, 0.7f, -0.45f).normalized, blackAxis = new Vector3(0.5f, 0.7f, -0.45f).normalized;
            // La punta que falta apoyar sigue al cursor; las que sobran esperan junto al equipo.
            Vector3 restRed = cam.ViewportToWorldPoint(new Vector3(0.715f, 0.09f, distance));
            Vector3 restBlack = cam.ViewportToWorldPoint(new Vector3(0.655f, 0.17f, distance));
            Vector3 redGoal = red != null ? red.transform.position + Vector3.up * 0.004f : pointing ? cursor : restRed;
            Vector3 blackGoal = black != null ? black.transform.position + Vector3.up * 0.004f
                : red != null && pointing ? cursor : restBlack;
            _redPos = Vector3.Lerp(_redPos, redGoal, k);
            _blackPos = Vector3.Lerp(_blackPos, blackGoal, k);
            PlaceProbe(_red, _redPos, redAxis, size);
            PlaceProbe(_black, _blackPos, blackAxis, size);
            Cable(_redLead, _redJack.position, _redPos + redAxis * (size * 0.92f), width);
            Cable(_blackLead, _blackJack.position, _blackPos + blackAxis * (size * 0.92f), width);
        }

        private static void PlaceProbe(Transform probe, Vector3 tip, Vector3 axis, float size)
        {
            probe.position = tip;
            probe.rotation = Quaternion.FromToRotation(Vector3.up, axis);
            probe.localScale = Vector3.one * size;
        }

        /// <summary>Cable con panza entre el equipo y la punta.</summary>
        private void Cable(LineRenderer line, Vector3 from, Vector3 to, float width)
        {
            float sag = Vector3.Distance(from, to) * 0.35f;
            Vector3 a = from + Vector3.back * sag, b = to + Vector3.back * sag;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f), u = 1f - t;
                line.SetPosition(i, u * u * u * from + 3f * u * u * t * a + 3f * u * t * t * b + t * t * t * to);
            }
            line.widthCurve = AnimationCurve.Linear(0f, _body.localScale.x * 0.07f, 1f, width);
        }

        /// <summary>Pantalla tipo calculadora: los dígitos cuentan hasta el valor medido.</summary>
        private void Display()
        {
            bool clamp = _meter.ClampMode;
            string reading = _meter.Reading ?? "---";
            string[] parts = reading.Split(' ');
            string unit = clamp ? "A" : "V";
            string text = parts[0];
            if (float.TryParse(parts[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
            {
                _target = v;
                _shown = Mathf.Lerp(_shown, _target, 1f - Mathf.Exp(-12f * Time.deltaTime));
                if (Mathf.Abs(_shown - _target) < (clamp ? 0.005f : 0.5f)) _shown = _target;
                text = _shown.ToString(clamp ? "0.00" : "0", CultureInfo.CurrentCulture);
            }
            else _shown = 0f;
            _value.text = text;
            _unit.text = unit;
            _mode.text = clamp ? "PINZA" : "V CA";
            // La perilla gira hacia la escala de corriente (A) o de tensión alterna (V~).
            _knobAngle = Mathf.MoveTowards(_knobAngle, clamp ? -95f : 0f, Time.deltaTime * 400f);
            if (_knob != null) _knob.localRotation = Quaternion.Euler(0f, _knobAngle, 0f);
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }
    }
}
