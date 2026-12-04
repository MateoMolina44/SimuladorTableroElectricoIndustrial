namespace Tablero.Simulation
{
    /// <summary>
    /// Nodo térmico de primer orden: C_th · dT/dt = P − (T − T_amb) / R_th.
    /// </summary>
    public sealed class ThermalNode
    {
        public double HeatCapacity { get; set; }       // J/K
        public double ThermalResistance { get; set; }  // K/W
        public double TemperatureC { get; private set; }
        public double MaxTemperatureC { get; private set; }

        public double TimeConstant => HeatCapacity * ThermalResistance;

        public ThermalNode(double heatCapacity, double thermalResistance, double initialTempC)
        {
            HeatCapacity = heatCapacity;
            ThermalResistance = thermalResistance;
            Reset(initialTempC);
        }

        public void Reset(double tempC)
        {
            TemperatureC = tempC;
            MaxTemperatureC = tempC;
        }

        public void Step(double powerW, double ambientC, double dt)
        {
            double dTdt = (powerW - (TemperatureC - ambientC) / ThermalResistance) / HeatCapacity;
            TemperatureC += dTdt * dt;
            if (TemperatureC > MaxTemperatureC)
            {
                MaxTemperatureC = TemperatureC;
            }
        }

        /// <summary>Temperatura de régimen para una potencia constante.</summary>
        public double SteadyState(double powerW, double ambientC) => ambientC + powerW * ThermalResistance;
    }
}
