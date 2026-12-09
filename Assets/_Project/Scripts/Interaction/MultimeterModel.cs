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
        private Transform _root, _body, _knob, _red, _black, _clamp, _jawL, _jawR, _redJack, _blackJack;
        private LineRenderer _redLead, _blackLead;
        private TextMesh _value, _unit, _mode;
        private float _shown, _target, _knobAngle, _closed;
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

        // Equipo: ancho 1, alto 1,6 (acostado, mirando a la cámara).
        private void BuildBody()
        {
            _body = Model3D.Group("Body", _root);
            Model3D.Part(_body, PrimitiveType.Cube, Vector3.zero, new Vector3(1.06f, 0.16f, 1.66f), Model3D.Yellow);
            Model3D.Part(_body, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0f), new Vector3(0.9f, 0.08f, 1.5f), Model3D.Dark);
            Model3D.Part(_body, PrimitiveType.Cube, new Vector3(0f, 0.105f, 0.46f), new Vector3(0.8f, 0.02f, 0.46f), new Color(0.66f, 0.74f, 0.6f));
            var ink = new Color(0.05f, 0.09f, 0.05f);
            _value = Model3D.Text(_body, new Vector3(0.2f, 0.13f, 0.45f), 0.27f, ink, TextAnchor.MiddleRight);
            _unit = Model3D.Text(_body, new Vector3(0.3f, 0.13f, 0.4f), 0.15f, ink);
            _mode = Model3D.Text(_body, new Vector3(-0.3f, 0.13f, 0.62f), 0.09f, ink);

            _knob = Model3D.Group("Knob", _body, new Vector3(0f, 0.14f, -0.12f));
            Model3D.Part(_knob, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.38f, 0.1f, 0.38f), Model3D.Grey);
            Model3D.Part(_knob, PrimitiveType.Cube, new Vector3(0f, 0.06f, 0.09f), new Vector3(0.06f, 0.03f, 0.18f), Model3D.White);
            Model3D.Text(_body, new Vector3(-0.3f, 0.11f, 0.07f), 0.13f, Color.white).text = "V";
            Model3D.Text(_body, new Vector3(0.3f, 0.11f, 0.07f), 0.13f, Color.white).text = "A";

            _blackJack = Jack(-0.22f, Model3D.Grey);
            _redJack = Jack(0.22f, Model3D.Red);
        }

        private Transform Jack(float x, Color color)
        {
            var jack = Model3D.Group("Jack", _body, new Vector3(x, 0.11f, -0.58f));
            Model3D.Part(jack, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.17f, 0.04f, 0.17f), color);
            Model3D.Part(jack, PrimitiveType.Cylinder, new Vector3(0f, 0.025f, 0f), new Vector3(0.08f, 0.02f, 0.08f), Model3D.Dark);
            return jack;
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
            // El equipo queda siempre en el mismo lugar de la pantalla (abajo a la derecha), a media altura de la cámara.
            var board = new Plane(Vector3.up, new Vector3(0f, 1.02f, 0f));
            var center = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            float distance = board.Raycast(center, out float d) ? d * 0.55f : 0.5f;
            Vector3 anchor = cam.ViewportToWorldPoint(new Vector3(0.82f, 0.46f, distance));
            float screenWidth = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            _body.position = anchor;
            _body.rotation = cam.transform.rotation * Quaternion.Euler(-90f, 0f, 0f) * Quaternion.Euler(-8f, 0f, -5f);
            _body.localScale = Vector3.one * (screenWidth * 0.095f);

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
            Vector3 restRed = cam.ViewportToWorldPoint(new Vector3(0.85f, 0.25f, distance));
            Vector3 restBlack = cam.ViewportToWorldPoint(new Vector3(0.72f, 0.28f, distance));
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
        private static void Cable(LineRenderer line, Vector3 from, Vector3 to, float width)
        {
            float sag = Vector3.Distance(from, to) * 0.35f;
            Vector3 a = from + Vector3.back * sag, b = to + Vector3.back * sag;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f), u = 1f - t;
                line.SetPosition(i, u * u * u * from + 3f * u * u * t * a + 3f * u * t * t * b + t * t * t * to);
            }
            line.widthMultiplier = width;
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
            _knobAngle = Mathf.MoveTowards(_knobAngle, clamp ? 55f : -55f, Time.deltaTime * 400f);
            _knob.localRotation = Quaternion.Euler(0f, _knobAngle, 0f);
        }

        private void OnDestroy()
        {
            if (_root != null) Destroy(_root.gameObject);
        }
    }
}
