using System.Collections.Generic;
using Tablero.Simulation;

namespace Tablero.Board.Circuit
{
    /// <summary>Estado de una pieza para el análisis (datos puros, sin GameObjects).</summary>
    public sealed class DeviceState
    {
        public string Name;
        public ComponentKind Kind;
        public string[] Top = new string[0];
        public string[] Bottom = new string[0];
        public bool On = true;
        public bool Pressed;
        public float NominalA;
        public TripCurve Curve = TripCurve.C;
        /// <summary>Relé térmico disparado: 95-96 abierto.</summary>
        public bool Tripped;
        /// <summary>Variador: la orden de marcha viene de borneras (DI1-COM) en vez del teclado.</summary>
        public bool DriveUsesTerminals;
        /// <summary>Variador: tecla RUN del teclado activa.</summary>
        public bool DriveKeypadRun;
        public bool DriveReverse;
        /// <summary>Variador en falla (no entrega tensión).</summary>
        public bool DriveFault;

        public string T(string label) => $"{Name}.{label}";
    }

    public sealed class WireState
    {
        public string A, B;
        public float SectionMm2 = 2.5f;
        public StripLength Strip = StripLength.Correct;
        public float LengthM = 0.3f;
    }

    /// <summary>Fotografía del tablero: piezas, cables, torques y estado de bobinas del paso anterior.</summary>
    public sealed class BoardSnapshot
    {
        public readonly List<DeviceState> Devices = new List<DeviceState>();
        public readonly List<WireState> Wires = new List<WireState>();
        /// <summary>Torque por borne ("Q1.1" → N·m). Ausente = 0 (sin ajustar).</summary>
        public readonly Dictionary<string, float> Torques = new Dictionary<string, float>();
        /// <summary>Contactores con la bobina energizada en el paso anterior (para el auto-retenido 13-14).</summary>
        public readonly HashSet<string> CoilsOnBefore = new HashSet<string>();

        public DeviceState Add(string name, ComponentKind kind, string[] top, string[] bottom, float nominalA = 0f,
            TripCurve curve = TripCurve.C)
        {
            var d = new DeviceState { Name = name, Kind = kind, Top = top, Bottom = bottom, NominalA = nominalA, Curve = curve };
            Devices.Add(d);
            return d;
        }

        public WireState Wire(string a, string b, float section = 2.5f, StripLength strip = StripLength.Correct)
        {
            var w = new WireState { A = a, B = b, SectionMm2 = section, Strip = strip };
            Wires.Add(w);
            return w;
        }
    }
}
