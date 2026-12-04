using System.IO;
using Tablero.Board;
using Tablero.Interaction;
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
        private static readonly Vector3 CabinetCenter = new Vector3(0f, 1.35f, 3.85f);

        [MenuItem("Tablero/Construir escena Workshop")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();
            BuildRoom();
            BuildWorkbench();
            var rails = BuildCabinet(out Transform devicesRoot);
            var controller = BuildPlayer();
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
                lamp.transform.position = new Vector3(i == 0 ? -1.5f : 1.5f, 2.8f, 2f);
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

        private static void BuildWorkbench()
        {
            var bench = new GameObject("Workbench").transform;
            bench.position = new Vector3(-2.2f, 0f, 3.9f);
            var top = Mat("Wood", new Color(0.55f, 0.38f, 0.22f), 0.2f);
            var steel = Mat("Steel Dark", new Color(0.2f, 0.21f, 0.23f), 0.6f);

            Box("Top", bench, new Vector3(0f, 0.9f, 0f), new Vector3(1.8f, 0.05f, 0.7f), top);
            foreach (var x in new[] { -0.85f, 0.85f })
            foreach (var z in new[] { -0.3f, 0.3f })
            {
                Box("Leg", bench, new Vector3(x, 0.44f, z), new Vector3(0.05f, 0.88f, 0.05f), steel);
            }
        }

        private static DinRail[] BuildCabinet(out Transform devicesRoot)
        {
            var cabinetMat = Mat("Cabinet RAL7035", new Color(0.82f, 0.83f, 0.82f), 0.3f);
            var plateMat = Mat("Mounting Plate", new Color(0.9f, 0.45f, 0.12f), 0.3f);
            var railMat = Mat("DIN Rail", new Color(0.75f, 0.76f, 0.78f), 0.9f);
            var ductMat = Mat("Cable Duct", new Color(0.45f, 0.46f, 0.47f), 0.1f);

            var root = new GameObject("Cabinet").transform;
            root.position = CabinetCenter;
            // El frente del gabinete mira a -Z (hacia el jugador). El pivote mira hacia afuera.
            root.rotation = Quaternion.identity;

            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            float hd = CabD * 0.5f;
            Box("Back", body, new Vector3(0f, 0f, hd - Wall * 0.5f), new Vector3(CabW, CabH, Wall), cabinetMat);
            Box("Left", body, new Vector3(-CabW * 0.5f + Wall * 0.5f, 0f, 0f), new Vector3(Wall, CabH, CabD), cabinetMat);
            Box("Right", body, new Vector3(CabW * 0.5f - Wall * 0.5f, 0f, 0f), new Vector3(Wall, CabH, CabD), cabinetMat);
            Box("Top", body, new Vector3(0f, CabH * 0.5f - Wall * 0.5f, 0f), new Vector3(CabW, Wall, CabD), cabinetMat);
            Box("Bottom", body, new Vector3(0f, -CabH * 0.5f + Wall * 0.5f, 0f), new Vector3(CabW, Wall, CabD), cabinetMat);

            // Puerta abierta ~110°, bisagra a la izquierda.
            var hinge = new GameObject("Door Hinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(-CabW * 0.5f, 0f, -hd);
            hinge.localRotation = Quaternion.Euler(0f, 110f, 0f);
            Box("Door", hinge, new Vector3(CabW * 0.5f, 0f, -Wall * 0.5f), new Vector3(CabW, CabH, Wall), cabinetMat);

            // Placa de montaje
            float plateZ = hd - Wall - 0.012f;
            var plate = Box("Mounting Plate", root, new Vector3(0f, 0f, plateZ), new Vector3(CabW - 0.08f, CabH - 0.08f, 0.004f), plateMat);
            float front = plateZ - 0.002f;

            // Canaletas: superior, media e inferior (40x40 mm) + laterales
            float ductW = CabW - 0.12f;
            foreach (var y in new[] { 0.36f, 0.06f, -0.24f })
            {
                Box("Cable Duct H", plate.transform.parent, new Vector3(0f, y, front - 0.02f), new Vector3(ductW, 0.04f, 0.04f), ductMat);
            }
            foreach (var x in new[] { -ductW * 0.5f + 0.02f, ductW * 0.5f - 0.02f })
            {
                Box("Cable Duct V", root, new Vector3(x, -0.06f, front - 0.02f), new Vector3(0.04f, 0.6f, 0.04f), ductMat);
            }

            // Rieles DIN (35 x 7,5 mm) entre canaletas
            var rails = new GameObject("DIN Rails").transform;
            rails.SetParent(root, false);
            float railLen = ductW - 0.1f;
            var din = new[]
            {
                Rail("DIN Rail 1", rails, new Vector3(0f, 0.21f, front - 0.00375f), railLen, railMat),
                Rail("DIN Rail 2", rails, new Vector3(0f, -0.09f, front - 0.00375f), railLen, railMat),
                // Bornera debajo de la última canaleta
                Rail("Terminal Rail", rails, new Vector3(0f, -0.36f, front - 0.00375f), railLen, railMat),
            };

            devicesRoot = new GameObject("Devices").transform;
            devicesRoot.SetParent(root, false);

            // Foco de cámara: pivote al centro de la placa mirando hacia afuera (-Z).
            var pivot = new GameObject("Focus Pivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0f, 0f, front);
            pivot.localRotation = Quaternion.LookRotation(Vector3.back);

            var focusVolume = new GameObject("Focus Volume");
            focusVolume.transform.SetParent(root, false);
            var trigger = focusVolume.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(CabW, CabH, CabD);
            var focus = root.gameObject.AddComponent<FocusTarget>();
            SetField(focus, "_pivot", pivot);
            return din;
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

        private static void BuildSystems(HybridCameraController controller, DinRail[] rails, Transform devicesRoot)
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

            var menuGo = new GameObject("Main Menu");
            menuGo.transform.SetParent(uiGo.transform.parent, false);
            var menuDoc = menuGo.AddComponent<UIDocument>();
            menuDoc.panelSettings = PanelSettingsAsset();
            menuDoc.sortingOrder = 10;
            var menu = menuGo.AddComponent<MainMenu>();
            SetField(menu, "_factory", factory);
            SetField(menu, "_wires", wires);
            SetField(menu, "_board", board);
            SetField(menu, "_styleSheet", AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Tablero.uss"));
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

        private static HybridCameraController BuildPlayer()
        {
            var player = new GameObject("Player");
            player.transform.position = new Vector3(0f, 0.9f, 0.5f);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            player.AddComponent<Tablero.Player.PlayerInput>();
            var controller = player.AddComponent<HybridCameraController>();

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.02f;
            cam.fieldOfView = 65f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            SetField(controller, "_camera", cam);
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
