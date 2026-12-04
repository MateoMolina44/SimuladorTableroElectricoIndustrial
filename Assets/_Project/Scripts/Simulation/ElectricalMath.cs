using System;

namespace Tablero.Simulation
{
    /// <summary>Fórmulas estáticas del modelo (ver docs/PHYSICS.md). Todo en SI salvo sección en mm².</summary>
    public static class ElectricalMath
    {
        public const double LineVoltage = 380.0;
        public const double PhaseVoltage = LineVoltage / Sqrt3;
        public const double Sqrt3 = 1.7320508075688772;
        public const double CopperResistivity20 = 0.0178; // Ω·mm²/m
        public const double CopperAlpha = 0.00393;        // 1/°C

        /// <summary>I = P / (√3 · V · cosφ · η)</summary>
        public static double LoadCurrent(double powerKw, double powerFactor, double efficiency, double voltage = LineVoltage)
        {
            return powerKw * 1000.0 / (Sqrt3 * voltage * powerFactor * efficiency);
        }

        /// <summary>ρ(T) = ρ₂₀ · [1 + α · (T − 20)]</summary>
        public static double Resistivity(double tempC)
        {
            return CopperResistivity20 * (1.0 + CopperAlpha * (tempC - 20.0));
        }

        /// <summary>Resistencia de un conductor (Ω).</summary>
        public static double ConductorResistance(double lengthM, double sectionMm2, double tempC)
        {
            return Resistivity(tempC) * lengthM / sectionMm2;
        }

        /// <summary>ΔV% = (√3 · I · L · ρ(T) · cosφ) / (S · V) · 100</summary>
        public static double VoltageDropPercent(double current, double lengthM, double sectionMm2, double powerFactor,
            double tempC, double voltage = LineVoltage)
        {
            return Sqrt3 * current * lengthM * Resistivity(tempC) * powerFactor / (sectionMm2 * voltage) * 100.0;
        }

        /// <summary>
        /// Resistencia de contacto de un borne según torque:
        /// R(τ) = R_min + (R_max − R_min) · e^(−k·(τ − τ_min)).
        /// </summary>
        public static double ContactResistance(double torqueNm)
        {
            const double rMin = 0.0002, rMax = 0.05, k = 3.0, tauMin = 0.2;
            double t = Math.Max(torqueNm, tauMin);
            return rMin + (rMax - rMin) * Math.Exp(-k * (t - tauMin));
        }

        /// <summary>
        /// Corriente de cortocircuito fase-fase al final del cable (A):
        /// I_cc = V / (2 · (Z_fuente + R_cable)).
        /// </summary>
        public static double ShortCircuitCurrent(double lengthM, double sectionMm2, double tempC,
            double sourceImpedance = 0.05)
        {
            return LineVoltage / (2.0 * (sourceImpedance + ConductorResistance(lengthM, sectionMm2, tempC)));
        }
    }
}
