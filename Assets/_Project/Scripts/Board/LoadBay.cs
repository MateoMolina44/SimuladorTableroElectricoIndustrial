using System.Collections.Generic;
using Tablero.Board.Circuit;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Qué máquina se ve en la bahía de cargas.</summary>
    public enum LoadKind { Motor, Conveyor, Heater, Grinder, Pump }

    /// <summary>
    /// Bahía de cargas montada en la placa, al lado de la bornera: la máquina que alimenta el tablero, visible a
    /// cualquier zoom. Motor con ventilador, cinta transportadora que lleva cajas, o calefactor que se pone al rojo.
    /// Todo responde a la simulación: velocidad y sentido del motor, frecuencia del variador, corriente de la carga.
    /// </summary>
    public sealed class LoadBay : MonoBehaviour
    {
        [SerializeField] private BoardSimulation _board;
        [SerializeField] private GameObject _motor;
        [SerializeField] private Transform _rotor;
        [SerializeField] private GameObject _fan;
        [SerializeField] private GameObject _conveyor;
        [SerializeField] private GameObject _heater;
        [SerializeField] private GameObject _grinder;
        [SerializeField] private GameObject _pump;
        [SerializeField] private GameObject _boxPrefab;
        [SerializeField] private float _scale = 1f;           // escala a la que se instanció la cinta
        [SerializeField] private TextMesh _label;

        private const float RotorDegPerS = 1440f;              // ~4 vueltas/s a velocidad nominal (visual)
        private const float BeltSpeed = 0.06f;                 // m/s a velocidad nominal
        private const float BeltLen = 0.160f, CleatSpan = 0.140f;

        private LoadKind _mode = LoadKind.Motor;
        private float _speed;   // -1..1 con inercia
        private float _heat;    // 0..1
        private float _belt;    // desplazamiento acumulado de la cinta (m)
        private float _spawnIn;
        private int _delivered;

        private Transform _beltT;
        private Vector3 _along, _up, _side;
        private readonly List<(Transform t, float d0, Vector3 rest)> _cleats = new List<(Transform, float, Vector3)>();
        private readonly List<Transform> _rollers = new List<Transform>();
        private readonly List<Transform> _boxes = new List<Transform>();
        private readonly List<Material> _elements = new List<Material>();
        private Transform _water;
        private Vector3 _waterCenter, _waterDir, _waterScale;
        private int _waterAxis;
        private float _waterLen, _level = 0.1f, _shownLevel = -1f;

        public int Delivered => _delivered;

#if UNITY_EDITOR
        public void EditorSetup(BoardSimulation board, GameObject motor, Transform rotor, GameObject fan, GameObject conveyor,
            GameObject heater, GameObject grinder, GameObject pump, GameObject box, float scale, TextMesh label)
        {
            _board = board; _motor = motor; _rotor = rotor; _fan = fan; _conveyor = conveyor;
            _heater = heater; _grinder = grinder; _pump = pump; _boxPrefab = box; _scale = scale; _label = label;
        }
#endif

        private void Awake()
        {
            if (_board == null) _board = FindFirstObjectByType<BoardSimulation>();
            if (_conveyor != null)
            {
                _beltT = DinMountable.FindDeep(_conveyor.transform, "Belt");
                var c0 = DinMountable.FindDeep(_conveyor.transform, "Cleat0");
                var c7 = DinMountable.FindDeep(_conveyor.transform, "Cleat7");
                if (_beltT != null && c0 != null && c7 != null)
                {
                    _along = (c7.position - c0.position).normalized;
                    _up = Vector3.up;                       // hacia la cámara (el tablero está acostado)
                    _side = Vector3.Cross(_along, _up).normalized;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = DinMountable.FindDeep(_conveyor.transform, $"Cleat{i}");
                        if (c == null) continue;
                        float d = Vector3.Dot(c.position - _beltT.position, _along);
                        _cleats.Add((c, d, c.position - _along * d));
                    }
                }
                for (int i = 0; i < 7; i++)
                {
                    var r = DinMountable.FindDeep(_conveyor.transform, $"Roller{i}");
                    if (r != null) _rollers.Add(r);
                }
                var pulley = DinMountable.FindDeep(_conveyor.transform, "Drive Pulley");
                if (pulley != null) _rollers.Add(pulley);
            }
            if (_heater != null)
            {
                foreach (var r in _heater.GetComponentsInChildren<Renderer>())
                {
                    if (!r.name.StartsWith("Element")) continue;
                    var m = r.material;               // instancia propia para el brillo
                    m.EnableKeyword("_EMISSION");
                    _elements.Add(m);
                }
            }
            if (_pump != null)
            {
                _water = DinMountable.FindDeep(_pump.transform, "Water");
                var a = DinMountable.FindDeep(_pump.transform, "Tank Side 77");
                var b = DinMountable.FindDeep(_pump.transform, "Tank Side 153");
                if (_water != null && a != null && b != null)
                {
                    _waterDir = (b.position - a.position).normalized;
                    _waterCenter = _water.position;
                    _waterScale = _water.localScale;
                    _waterLen = 0.070f * _scale;
                    // Eje local del agua que apunta a lo largo del tanque.
                    float best = -1f;
                    for (int i = 0; i < 3; i++)
                    {
                        var ax = Vector3.zero; ax[i] = 1f;
                        float d = Mathf.Abs(Vector3.Dot(_water.TransformDirection(ax).normalized, _waterDir));
                        if (d > best) { best = d; _waterAxis = i; }
                    }
                }
            }
            SetMode(LoadKind.Motor);
        }

        public void SetMode(LoadKind mode)
        {
            _mode = mode;
            if (_motor != null) _motor.SetActive(mode != LoadKind.Heater);
            if (_fan != null) _fan.SetActive(mode == LoadKind.Motor);
            if (_conveyor != null) _conveyor.SetActive(mode == LoadKind.Conveyor);
            if (_heater != null) _heater.SetActive(mode == LoadKind.Heater);
            if (_grinder != null) _grinder.SetActive(mode == LoadKind.Grinder);
            if (_pump != null) _pump.SetActive(mode == LoadKind.Pump);
            _level = 0.1f;
            _shownLevel = -1f;
            foreach (var b in _boxes) if (b != null) Destroy(b.gameObject);
            _boxes.Clear();
            _delivered = 0;
            UpdateLabel();
        }

        private void Update()
        {
            if (_board == null) return;
            float dt = Time.deltaTime;
            bool energized = _board.Energized;
            var motor = _board.Analysis.Motor;
            float target = energized ? _board.MotorSpeedFraction * (motor == MotorState.Reversed ? -1f : 1f) : 0f;
            // Inercia: arranca en ~1 s y frena por inercia en ~2 s (más rápido si el variador frena con rampa).
            _speed = Mathf.MoveTowards(_speed, target, dt * (Mathf.Abs(target) > Mathf.Abs(_speed) ? 1.2f : 0.6f));

            if (_rotor != null && _mode != LoadKind.Heater)
                _rotor.Rotate(Vector3.up, _speed * RotorDegPerS * dt, Space.Self);

            if (_mode == LoadKind.Conveyor) UpdateConveyor(dt);
            if (_mode == LoadKind.Heater) UpdateHeater(dt, energized);
            if (_mode == LoadKind.Pump) UpdatePump(dt);
        }

        private void UpdateConveyor(float dt)
        {
            if (_beltT == null) return;
            float v = _speed * BeltSpeed;
            _belt += v * dt;
            float span = CleatSpan * _scale;
            foreach (var (t, d0, rest) in _cleats)
            {
                float d = Mathf.Repeat(d0 + _belt + span * 0.5f, span) - span * 0.5f;
                t.position = rest + _along * d;
            }
            float rollerR = 0.005f * _scale;
            foreach (var r in _rollers) r.Rotate(_side, -v / rollerR * Mathf.Rad2Deg * dt, Space.World);

            // Cajas: aparecen en un extremo mientras la cinta anda y se cuentan al llegar al otro.
            float half = BeltLen * _scale * 0.5f;
            if (Mathf.Abs(v) > 0.004f)
            {
                _spawnIn -= dt;
                if (_spawnIn <= 0f && _boxPrefab != null)
                {
                    _spawnIn = 0.045f * _scale * 2.2f / Mathf.Abs(v) + 0.2f;
                    var b = Instantiate(_boxPrefab, transform);
                    b.transform.localScale = Vector3.one * _scale;
                    b.transform.rotation = _beltT.rotation * Quaternion.Inverse(_beltT.localRotation) * _boxPrefab.transform.localRotation;
                    float startD = -Mathf.Sign(v) * (half - 0.018f * _scale);
                    b.transform.position = _beltT.position + _along * startD + _up * (0.0128f * _scale);
                    _boxes.Add(b.transform);
                }
            }
            for (int i = _boxes.Count - 1; i >= 0; i--)
            {
                var b = _boxes[i];
                if (b == null) { _boxes.RemoveAt(i); continue; }
                b.position += _along * (v * dt);
                float d = Vector3.Dot(b.position - _beltT.position, _along);
                if (Mathf.Abs(d) > half - 0.012f * _scale && Mathf.Sign(d) == Mathf.Sign(v) && Mathf.Abs(v) > 0f)
                {
                    Destroy(b.gameObject);
                    _boxes.RemoveAt(i);
                    _delivered++;
                    UpdateLabel();
                }
            }
        }

        private void UpdateHeater(float dt, bool energized)
        {
            float target = energized && _board.Result.CurrentA > 0.2 ? 1f : 0f;
            _heat = Mathf.MoveTowards(_heat, target, dt / (target > _heat ? 4f : 6f));   // tarda en calentar y enfriar
            var hot = new Color(1f, 0.32f, 0.05f);
            foreach (var m in _elements)
            {
                m.SetColor("_BaseColor", Color.Lerp(new Color(0.35f, 0.33f, 0.31f), new Color(0.9f, 0.3f, 0.1f), _heat));
                m.SetColor("_EmissionColor", hot * (_heat * _heat * 3f));
            }
        }

        /// <summary>El tanque se llena con la bomba en marcha (más rápido cuanto más rápido gira) y se vacía solo.</summary>
        private void UpdatePump(float dt)
        {
            _level = Mathf.Clamp(_level + (Mathf.Max(0f, _speed) * 0.05f - 0.015f) * dt, 0.05f, 1f);   // ~25 s para llenarse
            if (_water != null)
            {
                var sc = _waterScale;
                sc[_waterAxis] = _waterScale[_waterAxis] * _level;
                _water.localScale = sc;
                _water.position = _waterCenter - _waterDir * (_waterLen * 0.5f) + _waterDir * (_waterLen * _level * 0.5f);
            }
            if (Mathf.Abs(_level - _shownLevel) >= 0.01f) UpdateLabel();
        }

        private void UpdateLabel()
        {
            if (_label == null) return;
            _label.text = _mode switch
            {
                LoadKind.Conveyor => $"CINTA  ·  cajas: {_delivered}",
                LoadKind.Heater => "CALEFACTOR",
                LoadKind.Grinder => "AMOLADORA",
                LoadKind.Pump => $"BOMBA  ·  tanque {Mathf.RoundToInt((_shownLevel = _level) * 100f)} %",
                _ => "MOTOR",
            };
        }
    }
}
