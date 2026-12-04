using System;
using System.Collections.Generic;

namespace Tablero.Simulation
{
    /// <summary>Fallas de armado que el tablero (BoardState) puede inyectar en la simulación.</summary>
    [Flags]
    public enum AssemblyFault
    {
        None = 0,
        ShortCircuit = 1 << 0,     // pelado de más, dos fases en contacto
        GroundFault = 1 << 1,      // fase en contacto con la chapa
        ReversedPhases = 1 << 2,   // motor gira al revés
        OpenPhase = 1 << 3,        // falta una fase / borne sin conectar
    }

    /// <summary>Los 8 parámetros ajustables del PDF + datos fijos del circuito. Modificables en vivo.</summary>
    [Serializable]
    public sealed class SimulationParameters
    {
        public const double MinPowerKw = 0.5, MaxPowerKw = 30;
        public const double MinPowerFactor = 0.6, MaxPowerFactor = 1.0;
        public const double MinLengthM = 1, MaxLengthM = 100;
        public const double MinTorqueNm = 0.2, MaxTorqueNm = 2.5;
        public const double MinAmbientC = 0, MaxAmbientC = 50;
        public static readonly double[] NominalCurrents = { 6, 10, 16, 20, 25, 32, 40, 50, 63 };

        public double PowerKw = 5.5;
        public double PowerFactor = 0.85;
        public double SectionMm2 = 2.5;
        public double LengthM = 10;
        public double BreakerNominalA = 16;
        public TripCurve Curve = TripCurve.C;
        public double AmbientC = 30;

        /// <summary>Torque de cada borne del recorrido (N·m). Todos llevan la corriente de línea.</summary>
        public List<double> TerminalTorquesNm = new List<double> { 1.2, 1.2 };

        public double Efficiency = 0.9;
        /// <summary>Fracción de la corriente nominal que toma la carga (1 = plena; un variador a 25 Hz ≈ 0,5).</summary>
        public double LoadFactor = 1.0;
        public double RcdSensitivityA = 0.03;
        public double GroundFaultLeakageA = 0.3;
        public AssemblyFault Faults = AssemblyFault.None;

        public SimulationParameters Clone()
        {
            var copy = (SimulationParameters)MemberwiseClone();
            copy.TerminalTorquesNm = new List<double>(TerminalTorquesNm);
            return copy;
        }

        /// <summary>Recorta los valores a los rangos del PDF.</summary>
        public void Clamp()
        {
            PowerKw = Math.Clamp(PowerKw, MinPowerKw, MaxPowerKw);
            PowerFactor = Math.Clamp(PowerFactor, MinPowerFactor, MaxPowerFactor);
            LengthM = Math.Clamp(LengthM, MinLengthM, MaxLengthM);
            AmbientC = Math.Clamp(AmbientC, MinAmbientC, MaxAmbientC);
            for (int i = 0; i < TerminalTorquesNm.Count; i++)
            {
                TerminalTorquesNm[i] = Math.Clamp(TerminalTorquesNm[i], MinTorqueNm, MaxTorqueNm);
            }
        }
    }
}
