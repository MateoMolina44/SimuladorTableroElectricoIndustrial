using System.Collections.Generic;
using System.IO;
using Tablero.Board;
using Tablero.Simulation;
using UnityEditor;
using UnityEngine;

namespace Tablero.EditorTools
{
    /// <summary>
    /// Genera/actualiza los ComponentDefinition del catálogo base (Assets/_Project/Data/Components).
    /// Dimensiones y bornes aproximados a aparatos modulares reales (módulo DIN = 18 mm).
    /// </summary>
    public static class CatalogAssetBuilder
    {
        public const string Folder = "Assets/_Project/Data/Components";

        private static readonly Color White = new Color(0.93f, 0.93f, 0.92f);
        private static readonly Color Grey = new Color(0.55f, 0.57f, 0.6f);

        [MenuItem("Tablero/Generar catálogo de piezas")]
        public static List<ComponentDefinition> BuildAll()
        {
            Directory.CreateDirectory(Folder);
            var list = new List<ComponentDefinition>();
            string[] p3Top = { "1", "3", "5" }, p3Bot = { "2", "4", "6" };

            list.Add(Def("mcb-1p-c10", "Termomagnético 1P C10", ComponentKind.CircuitBreaker,
                "Protección del circuito de comando. Curva C: disparo magnético a 5–10 I_n.", 12,
                18, 85, 70, 1, 10, TripCurve.C, new[] { "1" }, new[] { "2" }, White, new Color(0.15f, 0.35f, 0.75f)));
            foreach (var (curve, inA, price) in new[] { (TripCurve.C, 10f, 35f), (TripCurve.C, 16f, 36f), (TripCurve.C, 20f, 38f),
                         (TripCurve.C, 32f, 48f), (TripCurve.B, 16f, 36f), (TripCurve.D, 16f, 52f) })
            {
                list.Add(Def($"mcb-3p-{curve.ToString().ToLower()}{inA}", $"Termomagnético 3P {curve}{inA}", ComponentKind.CircuitBreaker,
                    $"Interruptor termomagnético tripolar, I_n = {inA} A, curva {curve}.", price,
                    54, 85, 70, 3, inA, curve, p3Top, p3Bot, White, new Color(0.15f, 0.35f, 0.75f)));
            }
            list.Add(Def("rcd-4p-40", "Diferencial 4P 40A 30mA", ComponentKind.ResidualDevice,
                "Interruptor diferencial: dispara si la corriente de fuga a tierra supera 30 mA.", 85,
                72, 85, 70, 4, 40, TripCurve.C, new[] { "1", "3", "5", "N" }, new[] { "2", "4", "6", "N" }, White, new Color(0.95f, 0.75f, 0.1f)));
            list.Add(Def("km-9", "Contactor 9A bobina 220V", ComponentKind.Contactor,
                "Contactor tripolar AC-3 9 A (4 kW a 380 V). Bobina A1–A2, auxiliar NA 13–14.", 40,
                45, 74, 80, 3, 9, TripCurve.C, new[] { "A1", "1", "3", "5", "13" }, new[] { "A2", "2", "4", "6", "14" }, Grey, new Color(0.2f, 0.65f, 0.3f)));
            list.Add(Def("km-18", "Contactor 18A bobina 220V", ComponentKind.Contactor,
                "Contactor tripolar AC-3 18 A (7,5 kW a 380 V). Bobina A1–A2, auxiliar NA 13–14.", 55,
                45, 80, 85, 3, 18, TripCurve.C, new[] { "A1", "1", "3", "5", "13" }, new[] { "A2", "2", "4", "6", "14" }, Grey, new Color(0.2f, 0.65f, 0.3f)));
            list.Add(Def("f-7-10", "Relé térmico 7–10 A", ComponentKind.ThermalRelay,
                "Protección de sobrecarga del motor. Contacto auxiliar NC 95–96.", 38,
                45, 70, 75, 3, 10, TripCurve.C, new[] { "1", "3", "5", "95" }, new[] { "2", "4", "6", "96" }, Grey, new Color(0.8f, 0.35f, 0.1f)));
            list.Add(Def("f-4-6", "Relé térmico 4–6 A", ComponentKind.ThermalRelay,
                "Protección de sobrecarga para motores chicos (≈ 2,2 kW). Contacto auxiliar NC 95–96.", 36,
                45, 70, 75, 3, 6, TripCurve.C, new[] { "1", "3", "5", "95" }, new[] { "2", "4", "6", "96" }, Grey, new Color(0.8f, 0.35f, 0.1f)));
            list.Add(Def("qm-4-6.3", "Guardamotor 4–6,3 A", ComponentKind.MotorProtector,
                "Protección magnetotérmica del motor con ajuste 4–6,3 A.", 65,
                45, 90, 80, 3, 6.3f, TripCurve.D, p3Top, p3Bot, Grey, new Color(0.1f, 0.1f, 0.1f)));
            list.Add(Def("qm-6-10", "Guardamotor 6–10 A", ComponentKind.MotorProtector,
                "Protección magnetotérmica del motor con ajuste 6–10 A.", 70,
                45, 90, 80, 3, 10, TripCurve.D, p3Top, p3Bot, Grey, new Color(0.1f, 0.1f, 0.1f)));
            list.Add(Def("x-4", "Borne 4 mm²", ComponentKind.TerminalBlock,
                "Borne de paso a tornillo para conductores hasta 4 mm².", 2,
                6.2f, 45, 45, 1, 32, TripCurve.C, new[] { "1" }, new[] { "2" }, Grey, Grey));
            list.Add(Def("x-pe-4", "Borne tierra 4 mm²", ComponentKind.TerminalBlock,
                "Borne de protección (PE) verde-amarillo, conectado al riel.", 4,
                6.2f, 45, 45, 1, 32, TripCurve.C, new[] { "PE" }, new[] { "PE" }, new Color(0.3f, 0.65f, 0.2f), new Color(0.95f, 0.85f, 0.1f)));
            list.Add(Def("h-green", "Luz piloto verde", ComponentKind.PilotLight,
                "Señalización de marcha, 220 V.", 9,
                30, 50, 55, 1, 0, TripCurve.C, new[] { "X1" }, new[] { "X2" }, White, new Color(0.2f, 0.85f, 0.3f)));
            list.Add(Def("h-red", "Luz piloto roja", ComponentKind.PilotLight,
                "Señalización de falla/disparo, 220 V.", 9,
                30, 50, 55, 1, 0, TripCurve.C, new[] { "X1" }, new[] { "X2" }, White, new Color(0.9f, 0.15f, 0.1f)));
            list.Add(Def("s-start", "Pulsador marcha (NA)", ComponentKind.PushButton,
                "Pulsador verde normal abierto 13–14.", 8,
                30, 50, 60, 1, 0, TripCurve.C, new[] { "13" }, new[] { "14" }, White, new Color(0.2f, 0.75f, 0.3f)));
            list.Add(Def("s-stop", "Pulsador parada (NC)", ComponentKind.PushButton,
                "Pulsador rojo normal cerrado 11–12.", 8,
                30, 50, 60, 1, 0, TripCurve.C, new[] { "11" }, new[] { "12" }, White, new Color(0.85f, 0.15f, 0.1f)));
            list.Add(Def("se-estop", "Parada de emergencia", ComponentKind.EmergencyStop,
                "Hongo rojo con retención, contacto NC 11–12.", 25,
                40, 50, 70, 1, 0, TripCurve.C, new[] { "11" }, new[] { "12" }, new Color(0.95f, 0.8f, 0.1f), new Color(0.85f, 0.1f, 0.1f)));

            list.Add(Def("s-sel", "Selector 2 posiciones (0-1)", ComponentKind.Selector,
                "Selector rotativo con retención: en 1 cierra los contactos 1–2 y 3–4. Sirve como orden de marcha permanente.", 14,
                45, 60, 70, 1, 0, TripCurve.C, new[] { "1", "3" }, new[] { "2", "4" }, Grey, new Color(0.85f, 0.15f, 0.1f)));
            list.Add(Def("vfd-2k2", "Variador de frecuencia 2,2 kW", ComponentKind.FrequencyDrive,
                "Variador trifásico 380 V, 2,2 kW / 5,5 A. Red en L1 L2 L3, motor en U V W, orden de marcha DI1–COM. " +
                "Se configura con parámetros P01…P20.", 220,
                72, 140, 120, 3, 5.5f, TripCurve.C, new[] { "L1", "L2", "L3" }, new[] { "U", "V", "W", "DI1", "COM" }, Grey,
                new Color(0.3f, 0.55f, 0.9f)));

            AssetDatabase.SaveAssets();
            return list;
        }

        /// <summary>Borneras fijas del tablero (no aparecen en el catálogo).</summary>
        public static (ComponentDefinition supply, ComponentDefinition output) BuildFixed()
        {
            Directory.CreateDirectory(Folder);
            var supply = Def("xs-supply", "Bornera de alimentación 3×380 V + N + PE", ComponentKind.SupplyTerminals,
                "Entrada de la red trifásica 380 V / 50 Hz.", 0, 40, 50, 45, 5, 63, TripCurve.C,
                new[] { "L1", "L2", "L3", "N", "PE" }, new string[0], new Color(0.2f, 0.2f, 0.22f), new Color(0.9f, 0.15f, 0.1f));
            var output = Def("xm-output", "Bornera de salida a la carga", ComponentKind.LoadOutput,
                "Salida hacia el motor / carga a través del alimentador (largo L).", 0, 32, 50, 45, 4, 63, TripCurve.C,
                new[] { "U", "V", "W", "PE" }, new string[0], new Color(0.2f, 0.2f, 0.22f), new Color(0.2f, 0.5f, 0.9f));
            AssetDatabase.SaveAssets();
            return (supply, output);
        }

        private const string ModelsFolder = "Assets/_Project/Art/Models";

        /// <summary>Modelo FBX (BlenderModels/) que corresponde a cada id del catálogo.</summary>
        private static string ModelFor(string id)
        {
            if (id.StartsWith("mcb-1p")) return "MCB_1P";
            if (id.StartsWith("mcb-3p")) return "MCB_3P";
            if (id.StartsWith("rcd")) return "RCD_4P";
            if (id.StartsWith("km-")) return "Contactor";
            if (id.StartsWith("f-")) return "ThermalRelay";
            if (id.StartsWith("qm-")) return "MotorProtector";
            switch (id)
            {
                case "x-4": return "TerminalBlock";
                case "x-pe-4": return "TerminalBlock_PE";
                case "h-green": return "PilotLight_Green";
                case "h-red": return "PilotLight_Red";
                case "s-start": return "PushButton_Start";
                case "s-stop": return "PushButton_Stop";
                case "se-estop": return "EmergencyStop";
                case "s-sel": return "Selector";
                case "vfd-2k2": return "VFD";
                case "xs-supply": return "SupplyStrip";
                case "xm-output": return "OutputStrip";
                default: return null;
            }
        }

        private static ComponentDefinition Def(string id, string name, ComponentKind kind, string description, float price,
            float w, float h, float d, int poles, float nominalA, TripCurve curve, string[] top, string[] bottom, Color body, Color accent)
        {
            string path = $"{Folder}/{id}.asset";
            var def = AssetDatabase.LoadAssetAtPath<ComponentDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ComponentDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            def.EditorSetup(id, name, kind, description, price, w, h, d, poles, nominalA, curve, top, bottom, body, accent);
            string model = ModelFor(id);
            def.EditorSetModel(model != null ? AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/{model}.fbx") : null);
            EditorUtility.SetDirty(def);
            return def;
        }
    }
}
