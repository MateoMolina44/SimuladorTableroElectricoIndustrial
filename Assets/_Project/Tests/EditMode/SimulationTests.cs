using NUnit.Framework;

namespace Tablero.Simulation.Tests
{
    public class ElectricalMathTests
    {
        [Test]
        public void LoadCurrent_15kW_Returns29_8A()
        {
            // 15000 / (√3 · 380 · 0,85 · 0,9) = 29,8 A
            Assert.That(ElectricalMath.LoadCurrent(15, 0.85, 0.9), Is.EqualTo(29.80).Within(0.05));
        }

        [Test]
        public void LoadCurrent_LowerPowerFactor_IncreasesCurrent()
        {
            Assert.Greater(ElectricalMath.LoadCurrent(10, 0.6, 0.9), ElectricalMath.LoadCurrent(10, 1.0, 0.9));
        }

        [Test]
        public void Resistivity_At70C_MatchesFormula()
        {
            // 0,0178 · (1 + 0,00393 · 50) = 0,02130
            Assert.That(ElectricalMath.Resistivity(70), Is.EqualTo(0.02130).Within(1e-5));
        }

        [Test]
        public void VoltageDrop_HandCase_Matches()
        {
            // √3 · 20 · 50 · 0,0178 · 0,85 / (2,5 · 380) · 100 = 2,76 %
            Assert.That(ElectricalMath.VoltageDropPercent(20, 50, 2.5, 0.85, 20), Is.EqualTo(2.758).Within(0.01));
        }

        [Test]
        public void ContactResistance_LooseTerminal_IsMuchHigherThanTight()
        {
            Assert.Greater(ElectricalMath.ContactResistance(0.3), 50 * ElectricalMath.ContactResistance(2.5));
        }

        [Test]
        public void CableCapacity_HotAmbient_IsDerated()
        {
            Assert.Less(CableTable.Capacity(2.5, 50), CableTable.Capacity(2.5, 30));
            Assert.That(CableTable.Capacity(2.5, 30), Is.EqualTo(21).Within(1e-9));
        }
    }

    public class CircuitBreakerTests
    {
        [Test]
        public void Trip_CurrentAboveMagneticThreshold_TripsInstantly()
        {
            var b = new CircuitBreakerModel(16, TripCurve.C);
            Assert.AreEqual(ProtectionState.MagneticTrip, b.Step(161, 0.01));
        }

        [Test]
        public void Trip_SameCurrent_CurveDDoesNotTripMagnetically()
        {
            var b = new CircuitBreakerModel(16, TripCurve.D);
            Assert.AreEqual(ProtectionState.Ok, b.Step(161, 0.01));
        }

        [Test]
        public void Trip_NominalCurrent_NeverTrips()
        {
            var b = new CircuitBreakerModel(16, TripCurve.C);
            for (int i = 0; i < 36000; i++) Assert.AreEqual(ProtectionState.Ok, b.Step(16, 0.1));
        }

        [Test]
        public void Trip_DoubleCurrent_TripsAtThetaMaxOver3()
        {
            var b = new CircuitBreakerModel(16, TripCurve.C);
            double t = 0;
            while (b.Step(32, 0.01) == ProtectionState.Ok) t += 0.01;
            Assert.That(t, Is.EqualTo(b.ThermalTripTime(32)).Within(0.05));
        }
    }

    public class ExamScenarioTests
    {
        private static CircuitSimulator Run(SimulationParameters p, double seconds)
        {
            var sim = new CircuitSimulator(p);
            sim.Energize();
            for (double t = 0; t < seconds; t += 0.02) sim.Step(0.02);
            return sim;
        }

        [Test]
        public void Scenario1_ThinCable15kW_ThermalTrip()
        {
            var sim = Run(ExamScenarios.ThermalTrip(), 120);
            Assert.AreEqual(ProtectionState.ThermalTrip, sim.Last.Protection);
            Assert.IsFalse(sim.Last.CoordinationOk);
            Assert.Greater(sim.MaxCableTempC, 40);
        }

        [Test]
        public void Scenario2_ShortCircuit_MagneticTrip()
        {
            var sim = Run(ExamScenarios.MagneticTrip(), 1);
            Assert.AreEqual(ProtectionState.MagneticTrip, sim.Last.Protection);
            Assert.Less(sim.MaxCableTempC, 35, "el magnético corta antes de calentar el cable");
        }

        [Test]
        public void Scenario3_LooseTerminal_HotSpotWithoutTrip()
        {
            var sim = Run(ExamScenarios.HotSpot(), 600);
            Assert.AreEqual(ProtectionState.Ok, sim.Last.Protection);
            Assert.IsTrue(sim.Last.CoordinationOk);
            Assert.Greater(sim.Last.TerminalTempsC[1], 90, "borne flojo");
            Assert.Less(sim.Last.TerminalTempsC[0], 40, "borne bien ajustado");
            Assert.Less(sim.Last.CableTempC, 70);
        }

        [Test]
        public void GroundFault_TripsResidualDevice()
        {
            var p = ExamScenarios.HotSpot();
            p.Faults = AssemblyFault.GroundFault;
            Assert.AreEqual(ProtectionState.ResidualTrip, Run(p, 0.1).Last.Protection);
        }

        [Test]
        public void ParameterChange_AppliesNextStepWithoutReset()
        {
            var p = ExamScenarios.HotSpot();
            var sim = Run(p, 10);
            double before = sim.Last.CurrentA;
            double tempBefore = sim.CableTempC;
            p.PowerKw = 11;
            sim.Step(0.02);
            Assert.Greater(sim.Last.CurrentA, before);
            Assert.GreaterOrEqual(sim.CableTempC, tempBefore);
        }
    }
}
