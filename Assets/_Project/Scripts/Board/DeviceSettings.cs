using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Un parámetro ajustable de una pieza (corriente de ajuste de un térmico, parámetro de un variador...).</summary>
    [Serializable]
    public sealed class DeviceSetting
    {
        public string Code;     // sigla que se ve en la pieza: "Ir", "P02"
        public string Name;     // nombre en lenguaje claro
        public string Unit;
        public float Min, Max, Step;
        public float Value;
        public float Default;
        /// <summary>Si no es null, el valor es un índice de opción (0, 1...).</summary>
        public string[] Options;
        /// <summary>Explicación para principiantes: qué es y de dónde sale el valor.</summary>
        public string Help;

        public string Format(float v)
        {
            if (Options != null)
            {
                int i = Mathf.Clamp(Mathf.RoundToInt(v), 0, Options.Length - 1);
                return Options[i];
            }
            string n = Step >= 1f ? v.ToString("0", CultureInfo.InvariantCulture) : v.ToString("0.0#", CultureInfo.InvariantCulture);
            return string.IsNullOrEmpty(Unit) ? n : $"{n} {Unit}";
        }
    }

    /// <summary>
    /// Parámetros configurables de una pieza. Lo agrega <see cref="ComponentFactory"/> a relés térmicos,
    /// guardamotores y variadores. La simulación los lee; la UI los edita.
    /// </summary>
    public sealed class DeviceSettings : MonoBehaviour
    {
        [SerializeField] private List<DeviceSetting> _settings = new List<DeviceSetting>();

        public IReadOnlyList<DeviceSetting> All => _settings;
        public event Action<DeviceSettings, DeviceSetting> Changed;

        public void Define(DeviceSetting s)
        {
            s.Value = s.Default;
            _settings.Add(s);
        }

        public DeviceSetting Find(string code) => _settings.Find(s => s.Code == code);

        public float Get(string code, float fallback = 0f)
        {
            var s = Find(code);
            return s != null ? s.Value : fallback;
        }

        public void Set(string code, float value)
        {
            var s = Find(code);
            if (s == null) return;
            value = Mathf.Clamp(value, s.Min, s.Max);
            if (s.Step > 0f) value = Mathf.Round(value / s.Step) * s.Step;
            if (Mathf.Approximately(s.Value, value)) return;
            s.Value = value;
            Changed?.Invoke(this, s);
        }

        // ---------- Esquemas por tipo de pieza ----------

        /// <summary>Crea los parámetros que corresponden a una pieza; false si no es configurable.</summary>
        public static bool TryCreateFor(GameObject go, ComponentDefinition def)
        {
            switch (def.Kind)
            {
                case ComponentKind.ThermalRelay:
                case ComponentKind.MotorProtector:
                {
                    var (min, max) = RangeFromId(def.Id, def.NominalCurrentA);
                    var s = go.AddComponent<DeviceSettings>();
                    s.Define(new DeviceSetting
                    {
                        Code = "Ir", Name = "Corriente de ajuste", Unit = "A", Min = min, Max = max, Step = 0.1f, Default = max,
                        Help = "Se ajusta a la corriente nominal del motor (la de su chapa). Si es mayor, no protege; " +
                               "si es menor, dispara con el motor funcionando normal.",
                    });
                    return true;
                }
                case ComponentKind.FrequencyDrive:
                {
                    var s = go.AddComponent<DeviceSettings>();
                    foreach (var p in DriveParameters()) s.Define(p);
                    return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>"f-7-10" → (7, 10). Si no se puede leer, usa ±30 % de la nominal.</summary>
        public static (float min, float max) RangeFromId(string id, float nominal)
        {
            var parts = id.Split('-');
            if (parts.Length >= 3
                && float.TryParse(parts[parts.Length - 2], NumberStyles.Float, CultureInfo.InvariantCulture, out float a)
                && float.TryParse(parts[parts.Length - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float b))
            {
                return (a, b);
            }
            return (nominal * 0.7f, nominal);
        }

        /// <summary>Parámetros genéricos de variador (no corresponden a ninguna marca).</summary>
        public static IEnumerable<DeviceSetting> DriveParameters()
        {
            yield return new DeviceSetting
            {
                Code = "P01", Name = "Tensión nominal del motor", Unit = "V", Min = 200, Max = 480, Step = 1, Default = 220,
                Help = "Tensión de la chapa del motor para la conexión usada (estrella 380 V en esta red trifásica).",
            };
            yield return new DeviceSetting
            {
                Code = "P02", Name = "Corriente nominal del motor", Unit = "A", Min = 0.5f, Max = 30, Step = 0.1f, Default = 1,
                Help = "Corriente de la chapa del motor. El variador la usa para su protección de sobrecarga (falla OL).",
            };
            yield return new DeviceSetting
            {
                Code = "P03", Name = "Potencia nominal del motor", Unit = "kW", Min = 0.2f, Max = 15, Step = 0.1f, Default = 0.4f,
                Help = "Potencia de la chapa del motor.",
            };
            yield return new DeviceSetting
            {
                Code = "P04", Name = "Frecuencia nominal del motor", Unit = "Hz", Min = 50, Max = 60, Step = 10, Default = 60,
                Help = "Frecuencia de la red para la que está hecho el motor: 50 Hz en Argentina.",
            };
            yield return new DeviceSetting
            {
                Code = "P10", Name = "Origen de la orden de marcha", Min = 0, Max = 1, Step = 1, Default = 0,
                Options = new[] { "0 · Teclado del variador", "1 · Borneras (DI1-COM)" },
                Help = "Desde dónde se arranca el motor: con la tecla RUN del variador o cerrando un contacto entre DI1 y COM.",
            };
            yield return new DeviceSetting
            {
                Code = "P11", Name = "Frecuencia de trabajo", Unit = "Hz", Min = 0, Max = 60, Step = 0.5f, Default = 0,
                Help = "Velocidad deseada: a 50 Hz el motor gira a su velocidad nominal; a 25 Hz, a la mitad.",
            };
            yield return new DeviceSetting
            {
                Code = "P12", Name = "Rampa de aceleración", Unit = "s", Min = 0.1f, Max = 60, Step = 0.1f, Default = 10,
                Help = "Tiempo para ir de 0 a la frecuencia nominal. Muy corta con carga pesada → falla OC (sobrecorriente).",
            };
            yield return new DeviceSetting
            {
                Code = "P13", Name = "Rampa de desaceleración", Unit = "s", Min = 0.1f, Max = 60, Step = 0.1f, Default = 10,
                Help = "Tiempo para frenar hasta 0 Hz al quitar la orden de marcha.",
            };
            yield return new DeviceSetting
            {
                Code = "P20", Name = "Sentido de giro", Min = 0, Max = 1, Step = 1, Default = 0,
                Options = new[] { "0 · Horario", "1 · Antihorario" },
                Help = "Invierte el giro sin cambiar cables (el variador permuta las fases de salida).",
            };
        }
    }
}
