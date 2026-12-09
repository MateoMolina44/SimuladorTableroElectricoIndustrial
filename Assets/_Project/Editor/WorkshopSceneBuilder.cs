using System.IO;
using Tablero.Board;
using Tablero.Interaction;
using Tablero.Interaction.Tasks;
using Tablero.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Tablero.EditorTools
{
    /// <summary>
    /// Genera la escena Workshop con primitivas (placeholder hasta tener modelos de Blender/assets).
    /// Menú: Tablero → Construir escena Workshop. Es idempotente: reescribe la escena completa.
    /// </summary>
    public static class WorkshopSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Workshop.unity";
        private const string MaterialsDir = "Assets/_Project/Art/Materials";

        // Medidas del gabinete (m)
        private const float CabW = 0.8f, CabH = 1.0f, CabD = 0.25f, Wall = 0.015f;
        private const float TableTopY = 0.9f;
        // Gabinete acostado sobre la mesa con el frente hacia arriba (la mitad de la profundidad sobre la tabla).
        private static readonly Vector3 CabinetCenter = new Vector3(0f, TableTopY + CabD * 0.5f, 0f);

        [MenuItem("Tablero/Construir escena Workshop")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();
            BuildRoom();
            BuildTable();
            var rails = BuildCabinet(out Transform devicesRoot, out Transform boardCenter);
            var controller = BuildCamera(boardCenter, rails);
            BuildSystems(controller, rails, devicesRoot);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log($"[Tablero] Escena generada en {ScenePath}");
        }

        private static void BuildLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.38f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.17f, 0.16f);

            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.6f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            for (int i = 0; i < 2; i++)
            {
                var lamp = new GameObject($"Ceiling Light {i + 1}").AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 8f;
                lamp.intensity = 2.5f;
                lamp.color = new Color(1f, 0.96f, 0.88f);
                lamp.shadows = LightShadows.Soft;
                lamp.transform.position = new Vector3(i == 0 ? -0.8f : 0.8f, 2.4f, -0.3f);
            }
        }

        private static void BuildRoom()
        {
            var room = new GameObject("Room").transform;
            var floor = Mat("Floor", new Color(0.32f, 0.33f, 0.35f), 0.1f);
            var wall = Mat("Wall", new Color(0.78f, 0.77f, 0.72f), 0f);

            Box("Floor", room, new Vector3(0f, -0.05f, 1f), new Vector3(10f, 0.1f, 8f), floor);
            Box("Ceiling", room, new Vector3(0f, 3.05f, 1f), new Vector3(10f, 0.1f, 8f), wall);
            Box("Wall North", room, new Vector3(0f, 1.5f, 5.05f), new Vector3(10f, 3f, 0.1f), wall);
            Box("Wall South", room, new Vector3(0f, 1.5f, -3.05f), new Vector3(10f, 3f, 0.1f), wall);
            Box("Wall East", room, new Vector3(5.05f, 1.5f, 1f), new Vector3(0.1f, 3f, 8f), wall);
            Box("Wall West", room, new Vector3(-5.05f, 1.5f, 1f), new Vector3(0.1f, 3f, 8f), wall);
        }

        private static void BuildTable()
        {
            var table = new GameObject("Table").transform;
            var top = Mat("Wood", new Color(0.55f, 0.38f, 0.22f), 0.2f);
            var steel = Mat("Steel Dark", new Color(0.2f, 0.21f, 0.23f), 0.6f);

            Box("Top", table, new Vector3(0f, TableTopY - 0.025f, 0f), new Vector3(1.8f, 0.05f, 1.4f), top);
            foreach (var x in new[] { -0.85f, 0.85f })
            foreach (var z in new[] { -0.65f, 0.65f })
            {
                Box("Leg", table, new Vector3(x, (TableTopY - 0.05f) * 0.5f, z), new Vector3(0.05f, TableTopY - 0.05f, 0.05f), steel);
            }
        }

        private static DinRail[] BuildCabinet(out Transform devicesRoot, out Transform boardCenter)
        {
            var cabinetMat = Mat("Cabinet RAL7035", new Color(0.82f, 0.83f, 0.82f), 0.3f);
            var plateMat = Mat("Mounting Plate", new Color(0.9f, 0.45f, 0.12f), 0.3f);
            var railMat = Mat("DIN Rail", new Color(0.75f, 0.76f, 0.78f), 0.9f);
            var ductMat = Mat("Cable Duct", new Color(0.45f, 0.46f, 0.47f), 0.1f);

            var root = new GameObject("Cabinet").transform;
            root.position = CabinetCenter;
            // Acostado sobre la mesa y de costado (como una camilla): el frente (-Z local) mira hacia arriba y la
            // parte superior del tablero (+Y local) apunta a la izquierda del jugador (-X), así el lado largo
            // queda a lo ancho de la pantalla.
            root.rotation = Quaternion.Euler(90f, -90f, 0f);

            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            float hd = CabD * 0.5f;
            Box("Back", body, new Vector3(0f, 0f, hd - Wall * 0.5f), new Vector3(CabW, CabH, Wall), cabinetMat);
            const float sideD = CabD * 0.5f;          // paredes bajas: se ve mejor el interior
            float sideZ = hd - sideD * 0.5f;
            Box("Left", body, new Vector3(-CabW * 0.5f + Wall * 0.5f, 0f, sideZ), new Vector3(Wall, CabH, sideD), cabinetMat);
            Box("Right", body, new Vector3(CabW * 0.5f - Wall * 0.5f, 0f, sideZ), new Vector3(Wall, CabH, sideD), cabinetMat);
            Box("Top", body, new Vector3(0f, CabH * 0.5f - Wall * 0.5f, sideZ), new Vector3(CabW, Wall, sideD), cabinetMat);
            Box("Bottom", body, new Vector3(0f, -CabH * 0.5f + Wall * 0.5f, sideZ), new Vector3(CabW, Wall, sideD), cabinetMat);


            // Placa de montaje
            float plateZ = hd - Wall - 0.012f;
            var plate = Box("Mounting Plate", root, new Vector3(0f, 0f, plateZ), new Vector3(CabW - 0.08f, CabH - 0.08f, 0.004f), plateMat);
            float front = plateZ - 0.002f;

            // Canaletas: superior, media e inferior (40x40 mm) + laterales
            float ductW = CabW - 0.12f;
            foreach (var y in new[] { 0.36f, 0.06f, -0.24f })
            {
                // La del medio termina contra las verticales (unión en T); las de arriba y abajo van de lado a lado.
                float length = Mathf.Approximately(y, 0.06f) ? ductW - 0.08f : ductW;
                Duct("CableDuct_H", root, new Vector3(0f, y, front - 0.02f), false, new Vector3(length, 0.04f, 0.04f), ductMat, length / ductW);
            }
            foreach (var x in new[] { -ductW * 0.5f + 0.02f, ductW * 0.5f - 0.02f })
            {
                // Entre las canaletas horizontales de arriba y de abajo (0,56 m), sin pisarlas.
                Duct("CableDuct_V", root, new Vector3(x, 0.06f, front - 0.02f), true, new Vector3(0.04f, 0.56f, 0.04f), ductMat);
            }
            var ducts = root.gameObject.AddComponent<CableDucts>();
            ducts.EditorSetup(new[] { 0.36f, 0.06f, -0.24f }, new[] { -ductW * 0.5f + 0.02f, ductW * 0.5f - 0.02f }, front - 0.02f, 0.02f);

            // Rieles DIN (35 x 7,5 mm) entre canaletas
            var rails = new GameObject("DIN Rails").transform;
            rails.SetParent(root, false);
            float railLen = ductW - 0.1f;
            var din = new[]
            {
                Rail("DIN Rail 1", rails, new Vector3(0f, 0.21f, front - 0.00375f), railLen, railMat),
                Rail("DIN Rail 2", rails, new Vector3(0f, -0.09f, front - 0.00375f), railLen, railMat),
                // Bornera debajo de la última canaleta: medio riel (las piezas se encastran desde el extremo -X);
                // la otra mitad es la bahía de cargas con la máquina.
                Rail("Terminal Rail", rails, new Vector3(-railLen * 0.25f, -0.36f, front - 0.00375f), railLen * 0.5f, railMat),
            };

            devicesRoot = new GameObject("Devices").transform;
            devicesRoot.SetParent(root, false);

            // Centro del tablero para la cámara: +Y local = arriba en pantalla, -forward = normal del frente.
            boardCenter = new GameObject("Board Center").transform;
            boardCenter.SetParent(root, false);
            boardCenter.localPosition = new Vector3(0f, 0f, front);
            return din;
        }

        /// <summary>Canaleta ranurada modelada en Blender (con tapa aparte); si falta el modelo, una caja.</summary>
        private static void Duct(string model, Transform parent, Vector3 localPos, bool vertical, Vector3 fallbackSize, Material fallback,
            float stretch = 1f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Models/{model}.fbx");
            if (prefab == null)
            {
                Box(model, parent, localPos, fallbackSize, fallback);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = model;
            go.transform.localPosition = localPos;
            // Igual que las piezas: el frente del modelo (-Y de Blender) queda hacia -Z local del gabinete.
            var rot = Quaternion.Euler(0f, 180f, 0f) * prefab.transform.localRotation;
            if (vertical) rot = Quaternion.Euler(0f, 0f, 90f) * rot;
            go.transform.localRotation = rot;
            // El modelo tiene el largo sobre su X local.
            if (!Mathf.Approximately(stretch, 1f)) go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(stretch, 1f, 1f));
        }

        private static DinRail Rail(string name, Transform parent, Vector3 localPos, float length, Material mat)
        {
            // El GameObject del riel no se escala (las piezas no heredan escala): el visual va como hijo.
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Box("Visual", go.transform, Vector3.zero, new Vector3(length, 0.035f, 0.0075f), mat);
            var rail = go.AddComponent<DinRail>();
            rail.Configure(length);
            return rail;
        }

        private static void BuildSystems(TableCamera controller, DinRail[] rails, Transform devicesRoot)
        {
            var catalog = CatalogAssetBuilder.BuildAll();
            var systems = new GameObject("Systems");

            var factory = systems.AddComponent<ComponentFactory>();
            SetField(factory, "_plasticMaterial", Mat("Device Plastic", Color.white, 0.35f));
            SetField(factory, "_metalMaterial", Mat("Screw Metal", new Color(0.8f, 0.8f, 0.78f), 0.8f));
            SetField(factory, "_devicesRoot", devicesRoot);
            var so = new SerializedObject(factory);
            var list = so.FindProperty("_catalog");
            list.arraySize = catalog.Count;
            for (int i = 0; i < catalog.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = catalog[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            var tools = systems.AddComponent<ToolSelector>();
            SetField(tools, "_camera", controller);

            var uiGo = new GameObject("HUD");
            var doc = uiGo.AddComponent<UIDocument>();
            doc.panelSettings = PanelSettingsAsset();
            systems.AddComponent<LiveAnimations>();
            var meter = systems.AddComponent<Multimeter>();
            SetField(meter, "_tools", tools);
            SetField(meter, "_ui", doc);
            var grabber = systems.AddComponent<RopeGrabber>();
            SetField(grabber, "_tools", tools);
            SetField(grabber, "_ui", doc);

            var placement = systems.AddComponent<PlacementController>();
            SetField(placement, "_tools", tools);
            SetField(placement, "_factory", factory);
            SetField(placement, "_ui", doc);
            var pso = new SerializedObject(placement);
            var railsProp = pso.FindProperty("_rails");
            railsProp.arraySize = rails.Length;
            for (int i = 0; i < rails.Length; i++) railsProp.GetArrayElementAtIndex(i).objectReferenceValue = rails[i];
            pso.ApplyModifiedPropertiesWithoutUndo();

            var screwdriver = systems.AddComponent<ScrewdriverController>();
            SetField(screwdriver, "_tools", tools);
            SetField(screwdriver, "_ui", doc);

            var wiresRoot = new GameObject("Wires").transform;
            wiresRoot.SetParent(devicesRoot.parent, false);
            var wires = systems.AddComponent<WireController>();
            SetField(wires, "_tools", tools);
            SetField(wires, "_ui", doc);
            SetField(wires, "_wireMaterial", Mat("Wire Insulation", Color.white, 0.45f));
            SetField(wires, "_wiresRoot", wiresRoot);

            var (supplyDef, outputDef) = CatalogAssetBuilder.BuildFixed();
            var board = systems.AddComponent<BoardSimulation>();
            systems.AddComponent<BoardEffects>();
            SetField(board, "_factory", factory);
            SetField(board, "_terminalRail", rails[2]);
            SetField(board, "_supplyDefinition", supplyDef);
            SetField(board, "_outputDefinition", outputDef);
            SetField(placement, "_board", board);
            SetField(wires, "_board", board);

            var panel = uiGo.AddComponent<CatalogPanel>();
            SetField(panel, "_board", board);
            SetField(panel, "_screwdriver", screwdriver);
            SetField(panel, "_factory", factory);
            SetField(panel, "_placement", placement);
            SetField(panel, "_tools", tools);
            SetField(panel, "_styleSheet", AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Tablero.uss"));

            systems.AddComponent<SessionLogger>();

            // Tareas guiadas
            var runner = systems.AddComponent<TaskRunner>();
            SetField(runner, "_factory", factory);
            SetField(runner, "_wires", wires);
            SetField(runner, "_board", board);
            SetField(runner, "_tools", tools);
            var highlighter = systems.AddComponent<GuideHighlighter>();
            SetField(highlighter, "_runner", runner);
            SetField(highlighter, "_placement", placement);
            SetField(panel, "_runner", runner);

            var guide = uiGo.AddComponent<GuidePanel>();
            SetField(guide, "_runner", runner);
            SetField(guide, "_camera", controller);
            var config = uiGo.AddComponent<DeviceConfigPanel>();
            SetField(config, "_placement", placement);
            SetField(config, "_board", board);

            var menuGo = new GameObject("Main Menu");
            var menuDoc = menuGo.AddComponent<UIDocument>();
            menuDoc.panelSettings = PanelSettingsAsset();
            menuDoc.sortingOrder = 10;
            var menu = menuGo.AddComponent<MainMenu>();
            SetField(menu, "_runner", runner);
            SetField(menu, "_guide", guide);
            SetField(menu, "_catalog", panel);
            SetField(menu, "_placement", placement);
            SetField(menu, "_camera", controller);
            SetField(menu, "_styleSheet", AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Tablero.uss"));

            BuildLoadBay(board, rails[rails.Length - 1].transform.parent.parent);
        }

        /// <summary>
        /// Bahía de cargas en la placa, al lado de la bornera: motor chico con ventilador, cinta transportadora y
        /// calefactor (según la tarea se muestra uno u otro), con un cartel.
        /// </summary>
        private static void BuildLoadBay(BoardSimulation board, Transform cabinet)
        {
            var center = cabinet.Find("Board Center");
            float front = center != null ? center.localPosition.z : 0f;
            const float bx = 0.19f, by = -0.36f;

            var bay = new GameObject("Load Bay").transform;
            bay.SetParent(cabinet, false);
            bay.localPosition = new Vector3(bx, by, front);
            const float bayScale = 1.4f;   // máquina bien visible
            var panelMat = Mat("Load Bay Panel", new Color(0.22f, 0.23f, 0.25f), 0.3f);
            Box("Panel", bay, new Vector3(0f, 0f, -0.0015f), new Vector3(0.24f, 0.17f, 0.003f), panelMat);
            var stripe = Mat("Load Bay Stripe", new Color(0.95f, 0.75f, 0.1f), 0.3f);
            Box("Stripe Top", bay, new Vector3(0f, 0.083f, -0.0032f), new Vector3(0.24f, 0.004f, 0.0006f), stripe);
            Box("Stripe Bottom", bay, new Vector3(0f, -0.083f, -0.0032f), new Vector3(0.24f, 0.004f, 0.0006f), stripe);

            GameObject Place(string model, Vector3 pos, Quaternion extra, float scale)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Models/{model}.fbx");
                if (prefab == null) return null;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, bay);
                go.transform.localPosition = pos;
                go.transform.localRotation = extra * Quaternion.Euler(0f, 180f, 0f) * prefab.transform.localRotation;
                go.transform.localScale = Vector3.one * scale;
                return go;
            }

            // Motor acostado sobre la placa: patas contra la placa, eje hacia +X (hacia la cinta).
            var lying = Quaternion.LookRotation(Vector3.left, Vector3.back);
            var motor = Place("Motor", new Vector3(-0.055f, 0.005f, -0.042f), lying, 0.46f);
            Transform rotor = motor != null ? DinMountable.FindDeep(motor.transform, "Rotor") : null;
            GameObject OnShaft(string model, float scale)
            {
                if (rotor == null) return null;
                var go = Place(model, Vector3.zero, lying, scale);
                if (go == null) return null;
                go.transform.position = rotor.position;
                go.transform.SetParent(rotor, true);
                return go;
            }
            var fan = OnShaft("Fan", 0.5f);
            var disc = OnShaft("GrinderDisc", 0.5f);
            var pump = Place("PumpTank", new Vector3(-0.006f, 0.01f, -0.02f), Quaternion.identity, 0.8f);
            var conveyor = Place("Conveyor", new Vector3(0.05f, 0.01f, -0.019f), Quaternion.identity, 0.8f);
            var heater = Place("Heater", new Vector3(0f, 0.01f, -0.014f), Quaternion.identity, 0.9f);
            var box = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/CargoBox.fbx");

            bay.localScale = Vector3.one * bayScale;
            var loadBay = bay.gameObject.AddComponent<LoadBay>();
            loadBay.EditorSetup(board, motor, rotor, fan, conveyor, heater, disc, pump, box, 0.8f * bayScale, null);
        }

        /// <summary>Motor de la carga apoyado en la mesa, a la derecha del tablero, con su cable de alimentación.</summary>
        private static void BuildMotor(BoardSimulation board)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/Motor.fbx");
            if (prefab == null) return;
            var motor = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            motor.name = "Motor";
            // El eje del modelo mira a -Z (frente de Blender): lo giramos para que apunte hacia la derecha.
            // A la derecha del tablero (que ocupa X ±0,5 y Z ±0,4), con el eje hacia el fondo de la mesa.
            motor.transform.SetPositionAndRotation(new Vector3(0.67f, TableTopY + 0.084f, -0.12f),
                Quaternion.Euler(0f, 180f, 0f) * prefab.transform.rotation);
            var visual = motor.AddComponent<MotorVisual>();
            SetField(visual, "_board", board);

            var cable = new GameObject("Motor Cable").AddComponent<LineRenderer>();
            cable.sharedMaterial = Mat("Cable Jacket", new Color(0.12f, 0.12f, 0.13f), 0.3f);
            cable.widthMultiplier = 0.012f;
            cable.positionCount = 4;
            cable.SetPositions(new[]
            {
                // Sale por la parte de abajo del tablero (lado derecho de la mesa) y baja al motor.
                new Vector3(CabH * 0.5f - 0.04f, TableTopY + CabD, -0.3f),
                new Vector3(CabH * 0.5f + 0.03f, TableTopY + 0.01f, -0.32f),
                new Vector3(0.64f, TableTopY + 0.01f, -0.3f),
                new Vector3(0.67f, TableTopY + 0.15f, -0.16f),
            });
        }

        private static PanelSettings PanelSettingsAsset()
        {
            const string path = "Assets/_Project/UI/HUD PanelSettings.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(ps, path);
            }
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/_Project/UI/TableroTheme.tss");
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.match = 0.5f;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        private static TableCamera BuildCamera(Transform boardCenter, DinRail[] rails)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.fieldOfView = 40f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var controller = camGo.AddComponent<TableCamera>();
            SetField(controller, "_camera", cam);
            SetField(controller, "_board", boardCenter);

            var so = new SerializedObject(controller);
            // Se encuadra la placa de montaje (no las paredes del gabinete) para que la vista general quede cerca.
            so.FindProperty("_boardHalfSize").vector2Value = new Vector2(CabW * 0.5f - 0.04f, CabH * 0.5f - 0.04f);
            var zones = so.FindProperty("_zones");
            zones.arraySize = rails.Length;
            string[] names = { "Riel superior", "Riel inferior", "Bornera" };
            for (int i = 0; i < rails.Length; i++)
            {
                var z = zones.GetArrayElementAtIndex(i);
                z.FindPropertyRelative("Name").stringValue = names[i];
                z.FindPropertyRelative("Center").objectReferenceValue = rails[i].transform;
                z.FindPropertyRelative("Span").floatValue = 0.42f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        // ---------- helpers ----------

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Material Mat(string name, Color color, float smoothness)
        {
            Directory.CreateDirectory(MaterialsDir);
            string path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", smoothness > 0.5f ? 1f : 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetField(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path || s.path == "Assets/Scenes/SampleScene.unity");
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
