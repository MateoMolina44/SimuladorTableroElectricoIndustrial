using System;

namespace Tablero.Simulation
{
    /// <summary>
    /// Capacidad de corriente I_z de cables de cobre aislados en PVC, 3 conductores cargados,
    /// en canaleta (aprox. IEC 60364-5-52, método B2) a 30 °C.
    /// </summary>
    public static class CableTable
    {
        public const double ReferenceAmbientC = 30.0;
        public const double MaxConductorTempC = 70.0;

        public static readonly double[] Sections = { 1.5, 2.5, 4, 6, 10, 16 };
        private static readonly double[] Capacities = { 15.5, 21, 28, 36, 50, 68 };

        public static double BaseCapacity(double sectionMm2)
        {
            for (int i = 0; i < Sections.Length; i++)
            {
                if (Math.Abs(Sections[i] - sectionMm2) < 1e-6)
                {
                    return Capacities[i];
                }
            }
            throw new ArgumentOutOfRangeException(nameof(sectionMm2), sectionMm2, "Sección no normalizada");
        }

        /// <summary>I_z corregida por temperatura ambiente: k = √((70 − T_amb) / (70 − 30)).</summary>
        public static double Capacity(double sectionMm2, double ambientC)
        {
            double k = Math.Sqrt(Math.Max(0.0, MaxConductorTempC - ambientC) / (MaxConductorTempC - ReferenceAmbientC));
            return BaseCapacity(sectionMm2) * k;
        }
    }
}
