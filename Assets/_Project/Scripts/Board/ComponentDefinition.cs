using Tablero.Simulation;
using UnityEngine;

namespace Tablero.Board
{
    public enum ComponentKind
    {
        CircuitBreaker,   // termomagnético
        ResidualDevice,   // diferencial
        Contactor,
        ThermalRelay,     // relé térmico
        MotorProtector,   // guardamotor
        TerminalBlock,    // borne de bornera
        PilotLight,       // luz piloto
        PushButton,       // pulsador
        EmergencyStop,    // parada de emergencia
        SupplyTerminals,  // bornera de alimentación (fija): L1 L2 L3 N PE
        LoadOutput,       // bornera de salida a la carga/motor (fija): U V W PE
        Selector,         // selector de 2 posiciones (contacto 13-14 cerrado en ON)
        FrequencyDrive,   // variador de frecuencia: L1 L2 L3 → U V W, comando DI1-COM
    }

    /// <summary>Datos de catálogo de una pieza montable en riel DIN (datos reales aproximados).</summary>
    [CreateAssetMenu(menuName = "Tablero/Component Definition", fileName = "NewComponent")]
    public sealed class ComponentDefinition : ScriptableObject
    {
        [SerializeField] private string _id = "mcb-3p-c16";
        [SerializeField] private string _displayName = "Termomagnético 3P C16";
        [SerializeField] private ComponentKind _kind;
        [SerializeField, TextArea] private string _description;
        [SerializeField] private float _price = 30f;

        [Header("Dimensiones (mm)")]
        [SerializeField] private float _widthMm = 54f;
        [SerializeField] private float _heightMm = 85f;
        [SerializeField] private float _depthMm = 70f;

        [Header("Eléctrico")]
        [SerializeField] private int _poles = 3;
        [SerializeField] private float _nominalCurrentA = 16f;
        [SerializeField] private TripCurve _curve = TripCurve.C;
        [SerializeField] private float _residualSensitivityA = 0.03f;

        [Header("Bornes")]
        [SerializeField] private int _topTerminals = 3;
        [SerializeField] private int _bottomTerminals = 3;
        [SerializeField] private string[] _topLabels = { "1", "3", "5" };
        [SerializeField] private string[] _bottomLabels = { "2", "4", "6" };

        [Header("Visual")]
        [Tooltip("Modelo FBX exportado de Blender (BlenderModels/). Si es null se usa un placeholder.")]
        [SerializeField] private GameObject _model;
        [SerializeField] private Color _bodyColor = new Color(0.93f, 0.93f, 0.92f);
        [SerializeField] private Color _accentColor = new Color(0.15f, 0.35f, 0.75f);

        public string Id => _id;
        public string DisplayName => _displayName;
        public ComponentKind Kind => _kind;
        public string Description => _description;
        public float Price => _price;
        public float WidthM => _widthMm * 0.001f;
        public float HeightM => _heightMm * 0.001f;
        public float DepthM => _depthMm * 0.001f;
        public int Poles => _poles;
        public float NominalCurrentA => _nominalCurrentA;
        public TripCurve Curve => _curve;
        public float ResidualSensitivityA => _residualSensitivityA;
        public int TopTerminals => _topTerminals;
        public int BottomTerminals => _bottomTerminals;
        public Color BodyColor => _bodyColor;
        public Color AccentColor => _accentColor;
        public GameObject Model => _model;

        public string TopLabel(int i) => i < _topLabels.Length ? _topLabels[i] : $"T{i + 1}";
        public string BottomLabel(int i) => i < _bottomLabels.Length ? _bottomLabels[i] : $"B{i + 1}";

#if UNITY_EDITOR
        /// <summary>Inicialización desde el generador del catálogo (solo editor).</summary>
        public void EditorSetup(string id, string name, ComponentKind kind, string description, float price,
            float widthMm, float heightMm, float depthMm, int poles, float nominalA, TripCurve curve,
            string[] top, string[] bottom, Color body, Color accent)
        {
            _id = id; _displayName = name; _kind = kind; _description = description; _price = price;
            _widthMm = widthMm; _heightMm = heightMm; _depthMm = depthMm;
            _poles = poles; _nominalCurrentA = nominalA; _curve = curve;
            _topLabels = top; _bottomLabels = bottom;
            _topTerminals = top.Length; _bottomTerminals = bottom.Length;
            _bodyColor = body; _accentColor = accent;
        }

        public void EditorSetModel(GameObject model) => _model = model;
#endif
    }
}
