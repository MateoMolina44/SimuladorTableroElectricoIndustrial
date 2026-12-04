using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Instancia piezas a partir de su <see cref="ComponentDefinition"/>. Mientras no haya modelos 3D
    /// arma un placeholder con primitivas: cuerpo, franja de color, palanca y tornillos de borne.
    /// Asigna designaciones normalizadas (Q1, KM1, F1, X1...).
    /// </summary>
    public sealed class ComponentFactory : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Material _plasticMaterial;
        [SerializeField] private Material _metalMaterial;
        [SerializeField] private Transform _devicesRoot;
        [SerializeField] private List<ComponentDefinition> _catalog = new List<ComponentDefinition>();

        private readonly Dictionary<string, int> _designationCounters = new Dictionary<string, int>();

        public IReadOnlyList<ComponentDefinition> Catalog => _catalog;

        public DinMountable Create(ComponentDefinition def)
        {
            var root = new GameObject(NextDesignation(def.Kind));
            root.transform.SetParent(_devicesRoot, false);
            var mountable = root.AddComponent<DinMountable>();
            DeviceSettings.TryCreateFor(root, def);
            if (def.Kind == ComponentKind.FrequencyDrive) root.AddComponent<DriveDisplay>();

            if (def.Model != null)
            {
                BuildFromModel(mountable, root, def);
                mountable.Initialize(def);
                return mountable;
            }

            float w = def.WidthM, h = def.HeightM, d = def.DepthM;
            float frontZ = -d * 0.5f;

            // Cuerpo: base ancha atrás y frente más angosto (perfil típico de aparato modular).
            Part(root.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 0f, d * 0.15f),
                new Vector3(w - 0.0005f, h, d * 0.7f), _plasticMaterial, def.BodyColor);
            Part(root.transform, "Front", PrimitiveType.Cube, new Vector3(0f, 0f, frontZ + d * 0.15f),
                new Vector3(w - 0.0005f, h * 0.55f, d * 0.3f), _plasticMaterial, def.BodyColor);
            Part(root.transform, "Accent", PrimitiveType.Cube, new Vector3(0f, h * 0.2f, frontZ - 0.0005f),
                new Vector3(w * 0.85f, 0.008f, 0.001f), _plasticMaterial, def.AccentColor);

            if (HasLever(def.Kind))
            {
                Part(root.transform, "Lever", PrimitiveType.Cube, new Vector3(0f, 0.004f, frontZ - 0.006f),
                    new Vector3(Mathf.Min(w * 0.8f, 0.03f), 0.012f, 0.012f), _plasticMaterial, new Color(0.12f, 0.12f, 0.12f));
            }
            else if (def.Kind == ComponentKind.PilotLight || def.Kind == ComponentKind.PushButton
                     || def.Kind == ComponentKind.EmergencyStop)
            {
                float r = def.Kind == ComponentKind.EmergencyStop ? 0.03f : 0.014f;
                var knob = Part(root.transform, "Cap", PrimitiveType.Cylinder, new Vector3(0f, 0f, frontZ - 0.006f),
                    new Vector3(r, 0.006f, r), _plasticMaterial, def.AccentColor);
                knob.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }

            float screwY = h * 0.5f - 0.009f;
            BuildTerminals(mountable, root.transform, def.TopTerminals, w, screwY, frontZ, TerminalSide.Top, def);
            BuildTerminals(mountable, root.transform, def.BottomTerminals, w, -screwY, frontZ, TerminalSide.Bottom, def);

            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(w, h, d);

            mountable.Initialize(def);
            return mountable;
        }

        /// <summary>
        /// Instancia el FBX de Blender. Convenciones: "Terminal_T_x"/"Terminal_B_x" = bornes, "Accent" = franja
        /// que se tiñe con el color de la definición. El modelo mira a -Z local (frente), igual que el placeholder.
        /// </summary>
        private void BuildFromModel(DinMountable owner, GameObject root, ComponentDefinition def)
        {
            var model = Instantiate(def.Model, root.transform, false);
            model.name = "Model";
            model.transform.localRotation = ModelRotation * def.Model.transform.localRotation; // conserva la corrección de ejes del FBX

            var counters = new Dictionary<TerminalSide, int>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                int dot = t.name.IndexOf('.');
                if (dot > 0) t.name = t.name.Substring(0, dot); // Blender agrega ".001" a nombres repetidos
                if (t.name == "Accent" && t.TryGetComponent(out MeshRenderer accent))
                {
                    var block = new MaterialPropertyBlock();
                    block.SetColor(BaseColorId, def.AccentColor);
                    accent.SetPropertyBlock(block);
                }
                if (!t.name.StartsWith("Terminal_")) continue;

                var parts = t.name.Split('_');
                if (parts.Length < 3) continue;
                var side = parts[1] == "T" ? TerminalSide.Top : TerminalSide.Bottom;
                string label = string.Join("_", parts, 2, parts.Length - 2);
                counters.TryGetValue(side, out int index);
                counters[side] = index + 1;

                var pick = t.gameObject.AddComponent<SphereCollider>();
                pick.radius = 0.005f / Mathf.Max(0.0001f, t.lossyScale.x);
                t.gameObject.AddComponent<TintIgnore>();
                t.gameObject.AddComponent<Terminal>().Setup(owner, label, side, index);
            }

            var box = root.AddComponent<BoxCollider>();
            box.size = new Vector3(def.WidthM, def.HeightM, def.DepthM);
        }

        /// <summary>Corrección de ejes FBX (Blender: frente -Y, arriba Z) → pieza (frente -Z, arriba Y).</summary>
        public static Quaternion ModelRotation = Quaternion.Euler(0f, 180f, 0f);

        private void BuildTerminals(DinMountable owner, Transform parent, int count, float width, float y, float frontZ,
            TerminalSide side, ComponentDefinition def)
        {
            for (int i = 0; i < count; i++)
            {
                float x = -width * 0.5f + (i + 0.5f) * width / count;
                var screw = Part(parent, $"Terminal {(side == TerminalSide.Top ? def.TopLabel(i) : def.BottomLabel(i))}",
                    PrimitiveType.Cylinder, new Vector3(x, y, frontZ + 0.012f), new Vector3(0.0065f, 0.002f, 0.0065f),
                    _metalMaterial, new Color(0.8f, 0.8f, 0.78f));
                screw.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Object.DestroyImmediate(screw.GetComponent<Collider>());
                var pick = screw.AddComponent<SphereCollider>();
                pick.radius = 0.8f; // en espacio local escalado: ~5 mm
                screw.AddComponent<TintIgnore>();

                var terminal = screw.AddComponent<Terminal>();
                string label = side == TerminalSide.Top ? def.TopLabel(i) : def.BottomLabel(i);
                terminal.Setup(owner, label, side, i);
            }
        }

        private GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale,
            Material mat, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (type != PrimitiveType.Cylinder || !name.StartsWith("Terminal")) Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            r.SetPropertyBlock(block);
            return go;
        }

        private static bool HasLever(ComponentKind kind) =>
            kind == ComponentKind.CircuitBreaker || kind == ComponentKind.ResidualDevice || kind == ComponentKind.MotorProtector
            || kind == ComponentKind.Selector;

        private string NextDesignation(ComponentKind kind)
        {
            string prefix;
            switch (kind)
            {
                case ComponentKind.CircuitBreaker: prefix = "Q"; break;
                case ComponentKind.ResidualDevice: prefix = "RCD"; break;
                case ComponentKind.Contactor: prefix = "KM"; break;
                case ComponentKind.ThermalRelay: prefix = "F"; break;
                case ComponentKind.MotorProtector: prefix = "QM"; break;
                case ComponentKind.TerminalBlock: prefix = "X"; break;
                case ComponentKind.PilotLight: prefix = "H"; break;
                case ComponentKind.PushButton: prefix = "S"; break;
                case ComponentKind.Selector: prefix = "S"; break;
                case ComponentKind.FrequencyDrive: prefix = "U"; break;
                case ComponentKind.SupplyTerminals: prefix = "XS"; break;
                case ComponentKind.LoadOutput: prefix = "XM"; break;
                default: prefix = "SE"; break;
            }
            _designationCounters.TryGetValue(prefix, out int n);
            _designationCounters[prefix] = ++n;
            return prefix + n;
        }
    }
}
