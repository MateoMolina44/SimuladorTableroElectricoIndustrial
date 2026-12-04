using System;
using System.Collections.Generic;

namespace Tablero.Simulation
{
    /// <summary>
    /// Integra los cuatro submodelos acoplados (carga, caída de tensión, térmico, protección)
    /// para un circuito trifásico: interruptor → cable → bornes → carga.
    /// C# puro, sin UnityEngine: se avanza desde un MonoBehaviour con dt fijo.
    /// </summary>
    public sealed class CircuitSimulator
    {
        public const double MaxSubStep = 0.05; // s

        // Calibración térmica: con I = I_z a 30 °C el cable llega a 70 °C en régimen.
        private const double CopperDensity = 8960;      // kg/m³
        private const double CopperSpecificHeat = 385;  // J/(kg·K)
        private const double InsulationHeatFactor = 2.0;
        // Borne: masa chica y mala disipación (plástico alrededor). τ ≈ 25 s; un borne flojo (0,3 N·m) con 8 A
        // llega a ≈ 85 °C, uno bien ajustado sube 1–2 °C.
        private const double TerminalHeatCapacity = 1.0;       // J/K
        private const double TerminalThermalResistance = 25.0; // K/W

        private readonly ThermalNode _cable;
        private readonly List<ThermalNode> _terminals = new List<ThermalNode>();

        public SimulationParameters Parameters { get; }
        public CircuitBreakerModel Breaker { get; }
        public double TimeS { get; private set; }
        public bool Energized { get; private set; }
        public int TripCount { get; private set; }
        public SimulationResult Last { get; private set; }

        public event Action<ProtectionState> Tripped;

        public CircuitSimulator(SimulationParameters parameters)
        {
            Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
            Parameters.Clamp();
            Breaker = new CircuitBreakerModel(parameters.BreakerNominalA, parameters.Curve);
            _cable = new ThermalNode(1, 1, parameters.AmbientC);
            SyncModels();
            Last = Evaluate(0.0);
        }

        public double CableTempC => _cable.TemperatureC;
        public double MaxCableTempC => _cable.MaxTemperatureC;

        public double MaxTerminalTempC
        {
            get
            {
                double max = Parameters.AmbientC;
                foreach (var t in _terminals) max = Math.Max(max, t.MaxTemperatureC);
                return max;
            }
        }

        public void Energize()
        {
            Breaker.Reset();
            Energized = true;
        }

        public void Deenergize() => Energized = false;

        /// <summary>Reinicia tiempo, temperaturas y protección.</summary>
        public void Reset()
        {
            TimeS = 0;
            TripCount = 0;
            Energized = false;
            Breaker.Reset();
            SyncModels();
            _cable.Reset(Parameters.AmbientC);
            foreach (var t in _terminals) t.Reset(Parameters.AmbientC);
            Last = Evaluate(0.0);
        }

        /// <summary>Avanza dt segundos, subdividiendo para estabilidad. Aplica cambios de parámetros sin reiniciar.</summary>
        public SimulationResult Step(double dt)
        {
            SyncModels();
            int steps = Math.Max(1, (int)Math.Ceiling(dt / MaxSubStep));
            double h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                SubStep(h);
            }
            Last = Evaluate(Last.CurrentA);
            return Last;
        }

        private void SubStep(double h)
        {
            var p = Parameters;
            double current = ComputeLineCurrent();

            if (Energized && Breaker.IsClosed)
            {
                ProtectionState state;
                if ((p.Faults & AssemblyFault.GroundFault) != 0 && p.GroundFaultLeakageA >= p.RcdSensitivityA)
                {
                    state = Breaker.ForceTrip(ProtectionState.ResidualTrip);
                }
                else
                {
                    state = Breaker.Step(current, h);
                }

                if (state != ProtectionState.Ok)
                {
                    TripCount++;
                    Tripped?.Invoke(state);
                }
            }

            double flowing = Energized && Breaker.IsClosed ? current : 0.0;
            double rCable = ElectricalMath.ConductorResistance(p.LengthM, p.SectionMm2, _cable.TemperatureC);
            _cable.Step(flowing * flowing * rCable, p.AmbientC, h);

            for (int i = 0; i < _terminals.Count; i++)
            {
                double rContact = ElectricalMath.ContactResistance(p.TerminalTorquesNm[i]);
                _terminals[i].Step(flowing * flowing * rContact, p.AmbientC, h);
            }

            TimeS += h;
            Last = Evaluate(flowing);
        }

        /// <summary>Corriente que circularía si el circuito está cerrado (carga o cortocircuito).</summary>
        private double ComputeLineCurrent()
        {
            var p = Parameters;
            if ((p.Faults & AssemblyFault.ShortCircuit) != 0)
            {
                return ElectricalMath.ShortCircuitCurrent(p.LengthM, p.SectionMm2, _cable.TemperatureC);
            }
            if ((p.Faults & AssemblyFault.OpenPhase) != 0)
            {
                return 0.0;
            }
            return ElectricalMath.LoadCurrent(p.PowerKw, p.PowerFactor, p.Efficiency) * p.LoadFactor;
        }

        private SimulationResult Evaluate(double flowing)
        {
            var p = Parameters;
            double ib = ElectricalMath.LoadCurrent(p.PowerKw, p.PowerFactor, p.Efficiency);
            double iz = CableTable.Capacity(p.SectionMm2, p.AmbientC);
            var temps = new double[_terminals.Count];
            double hottest = p.AmbientC;
            for (int i = 0; i < temps.Length; i++)
            {
                temps[i] = _terminals[i].TemperatureC;
                hottest = Math.Max(hottest, temps[i]);
            }

            return new SimulationResult
            {
                TimeS = TimeS,
                Energized = Energized,
                DesignCurrentA = ib,
                CurrentA = flowing,
                VoltageDropPercent = ElectricalMath.VoltageDropPercent(flowing, p.LengthM, p.SectionMm2,
                    p.PowerFactor, _cable.TemperatureC),
                CableTempC = _cable.TemperatureC,
                TerminalTempsC = temps,
                HottestTerminalTempC = hottest,
                BreakerThermalLoad = Breaker.ThermalLoad,
                CableCapacityA = iz,
                CoordinationOk = ib <= p.BreakerNominalA && p.BreakerNominalA <= iz,
                MotorReversed = (p.Faults & AssemblyFault.ReversedPhases) != 0,
                Protection = Breaker.IsClosed ? ProtectionState.Ok : Breaker.LastTrip,
            };
        }

        /// <summary>Recalcula coeficientes si cambiaron sección, largo, I_n, curva o cantidad de bornes.</summary>
        private void SyncModels()
        {
            var p = Parameters;
            Breaker.NominalCurrent = p.BreakerNominalA;
            Breaker.Curve = p.Curve;

            double area = p.SectionMm2 * 1e-6;
            double heatCapPerM = CopperDensity * CopperSpecificHeat * area * InsulationHeatFactor;
            double rPerMHot = ElectricalMath.Resistivity(CableTable.MaxConductorTempC) / p.SectionMm2;
            double iz = CableTable.BaseCapacity(p.SectionMm2);
            double rThPerM = (CableTable.MaxConductorTempC - CableTable.ReferenceAmbientC) / (iz * iz * rPerMHot);
            _cable.HeatCapacity = heatCapPerM * p.LengthM;
            _cable.ThermalResistance = rThPerM / p.LengthM;

            while (_terminals.Count < p.TerminalTorquesNm.Count)
            {
                _terminals.Add(new ThermalNode(TerminalHeatCapacity, TerminalThermalResistance, p.AmbientC));
            }
            while (_terminals.Count > p.TerminalTorquesNm.Count)
            {
                _terminals.RemoveAt(_terminals.Count - 1);
            }
        }
    }
}
