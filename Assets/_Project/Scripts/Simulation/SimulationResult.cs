namespace Tablero.Simulation
{
    /// <summary>Lecturas instantáneas de la simulación para UI, visuales y registro.</summary>
    public struct SimulationResult
    {
        public double TimeS;
        public bool Energized;
        public double DesignCurrentA;     // I_b según la carga
        public double CurrentA;           // corriente real (0 si el interruptor abrió)
        public double VoltageDropPercent;
        public double CableTempC;
        public double[] TerminalTempsC;
        public double HottestTerminalTempC;
        public double BreakerThermalLoad; // 0..1
        public double CableCapacityA;     // I_z corregida
        public bool CoordinationOk;       // I_b ≤ I_n ≤ I_z
        public bool MotorReversed;
        public ProtectionState Protection;
    }
}
