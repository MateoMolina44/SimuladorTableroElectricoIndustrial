using System;

namespace Tablero.Simulation
{
    public enum TripCurve { B, C, D }

    public enum ProtectionState { Ok, ThermalTrip, MagneticTrip, ResidualTrip }

    /// <summary>
    /// Interruptor termomagnético.
    /// Térmico: dθ/dt = (I/I_n)² − 1 si I &gt; I_n (si no, θ se enfría exponencialmente); dispara si θ ≥ θ_max.
    /// Magnético: dispara al instante si I ≥ k_m · I_n (k_m = 5 / 10 / 20 para B / C / D, IEC 60898).
    /// </summary>
    public sealed class CircuitBreakerModel
    {
        public const double DefaultThetaMax = 60.0;
        public const double CoolingTimeConstant = 120.0; // s

        public double NominalCurrent { get; set; }
        public TripCurve Curve { get; set; }
        public double ThetaMax { get; set; } = DefaultThetaMax;

        public double Theta { get; private set; }
        public bool IsClosed { get; private set; } = true;
        public ProtectionState LastTrip { get; private set; } = ProtectionState.Ok;

        /// <summary>Carga térmica normalizada 0..1 para la UI.</summary>
        public double ThermalLoad => Math.Min(1.0, Theta / ThetaMax);

        public double MagneticThreshold => MagneticMultiplier(Curve) * NominalCurrent;

        public CircuitBreakerModel(double nominalCurrent, TripCurve curve)
        {
            NominalCurrent = nominalCurrent;
            Curve = curve;
        }

        public static double MagneticMultiplier(TripCurve curve)
        {
            switch (curve)
            {
                case TripCurve.B: return 5.0;
                case TripCurve.C: return 10.0;
                case TripCurve.D: return 20.0;
                default: throw new ArgumentOutOfRangeException(nameof(curve));
            }
        }

        /// <summary>Avanza el modelo. Devuelve el estado de protección tras el paso.</summary>
        public ProtectionState Step(double current, double dt)
        {
            if (!IsClosed)
            {
                return LastTrip;
            }

            if (current >= MagneticThreshold)
            {
                return Trip(ProtectionState.MagneticTrip);
            }

            double ratio = current / NominalCurrent;
            if (ratio > 1.0)
            {
                Theta += (ratio * ratio - 1.0) * dt;
            }
            else
            {
                Theta -= Theta * dt / CoolingTimeConstant;
            }

            if (Theta >= ThetaMax)
            {
                return Trip(ProtectionState.ThermalTrip);
            }
            return ProtectionState.Ok;
        }

        /// <summary>Tiempo teórico de disparo térmico desde frío a corriente constante (s); ∞ si no dispara.</summary>
        public double ThermalTripTime(double current)
        {
            double ratio = current / NominalCurrent;
            return ratio <= 1.0 ? double.PositiveInfinity : ThetaMax / (ratio * ratio - 1.0);
        }

        public ProtectionState ForceTrip(ProtectionState reason) => Trip(reason);

        public void Reset()
        {
            Theta = 0.0;
            IsClosed = true;
            LastTrip = ProtectionState.Ok;
        }

        private ProtectionState Trip(ProtectionState reason)
        {
            IsClosed = false;
            LastTrip = reason;
            return reason;
        }
    }
}
