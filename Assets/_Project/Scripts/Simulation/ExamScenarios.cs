using System.Collections.Generic;

namespace Tablero.Simulation
{
    /// <summary>Los tres escenarios de la mesa de examen (PDF, sección 2).</summary>
    public static class ExamScenarios
    {
        /// <summary>Cable de 1,5 mm² con 15 kW → disparo térmico.</summary>
        public static SimulationParameters ThermalTrip() => new SimulationParameters
        {
            PowerKw = 15, PowerFactor = 0.85, SectionMm2 = 1.5, LengthM = 15,
            BreakerNominalA = 16, Curve = TripCurve.C, AmbientC = 30,
            TerminalTorquesNm = new List<double> { 1.2, 1.2 },
        };

        /// <summary>Cortocircuito simulado → disparo magnético según la curva.</summary>
        public static SimulationParameters MagneticTrip() => new SimulationParameters
        {
            PowerKw = 7.5, PowerFactor = 0.85, SectionMm2 = 2.5, LengthM = 10,
            BreakerNominalA = 16, Curve = TripCurve.C, AmbientC = 30,
            TerminalTorquesNm = new List<double> { 1.2, 1.2 },
            Faults = AssemblyFault.ShortCircuit,
        };

        /// <summary>Tablero bien dimensionado con un borne flojo → punto caliente sin disparo.</summary>
        public static SimulationParameters HotSpot() => new SimulationParameters
        {
            PowerKw = 7.5, PowerFactor = 0.85, SectionMm2 = 4, LengthM = 15,
            BreakerNominalA = 20, Curve = TripCurve.C, AmbientC = 30,
            TerminalTorquesNm = new List<double> { 1.2, 0.3 },
        };
    }
}
