using System.Linq;
using NUnit.Framework;
using Tablero.Board;
using Tablero.Board.Circuit;
using Tablero.Simulation;

namespace Tablero.Simulation.Tests
{
    /// <summary>Arranque directo de motor: XS → Q1 → KM1 → F1 → XM, comando con marcha/parada y auto-retenido.</summary>
    public class CircuitAnalyzerTests
    {
        private BoardSnapshot _s;
        private DeviceState _start, _stop, _q1;

        [SetUp]
        public void BuildDirectOnLineStarter()
        {
            _s = new BoardSnapshot();
            _s.Add("XS1", ComponentKind.SupplyTerminals, new[] { "L1", "L2", "L3", "N", "PE" }, new string[0]);
            _s.Add("XM1", ComponentKind.LoadOutput, new[] { "U", "V", "W", "PE" }, new string[0]);
            _q1 = _s.Add("Q1", ComponentKind.CircuitBreaker, new[] { "1", "3", "5" }, new[] { "2", "4", "6" }, 16, TripCurve.C);
            _s.Add("Q2", ComponentKind.CircuitBreaker, new[] { "1" }, new[] { "2" }, 10, TripCurve.C);
            _s.Add("KM1", ComponentKind.Contactor, new[] { "A1", "1", "3", "5", "13" }, new[] { "A2", "2", "4", "6", "14" }, 9);
            _s.Add("F1", ComponentKind.ThermalRelay, new[] { "1", "3", "5", "95" }, new[] { "2", "4", "6", "96" }, 10);
            _stop = _s.Add("S2", ComponentKind.PushButton, new[] { "11" }, new[] { "12" });
            _start = _s.Add("S1", ComponentKind.PushButton, new[] { "13" }, new[] { "14" });

            // Potencia
            _s.Wire("XS1.L1", "Q1.1", 4); _s.Wire("XS1.L2", "Q1.3", 4); _s.Wire("XS1.L3", "Q1.5", 4);
            _s.Wire("Q1.2", "KM1.1"); _s.Wire("Q1.4", "KM1.3"); _s.Wire("Q1.6", "KM1.5");
            _s.Wire("KM1.2", "F1.1"); _s.Wire("KM1.4", "F1.3"); _s.Wire("KM1.6", "F1.5");
            _s.Wire("F1.2", "XM1.U"); _s.Wire("F1.4", "XM1.V"); _s.Wire("F1.6", "XM1.W");
            _s.Wire("XS1.PE", "XM1.PE");
            // Comando: L1 → Q2 → F1 95-96 → S2 (NC) → S1 (NA) ∥ KM1 13-14 → A1; A2 → N
            _s.Wire("Q1.2", "Q2.1", 1.5f);
            _s.Wire("Q2.2", "F1.95", 1.5f);
            _s.Wire("F1.96", "S2.11", 1.5f);
            _s.Wire("S2.12", "S1.13", 1.5f);
            _s.Wire("S1.14", "KM1.A1", 1.5f);
            _s.Wire("S2.12", "KM1.13", 1.5f);
            _s.Wire("KM1.14", "KM1.A1", 1.5f);
            _s.Wire("KM1.A2", "XS1.N", 1.5f);
        }

        private CircuitAnalysis Step()
        {
            var a = CircuitAnalyzer.Analyze(_s);
            _s.CoilsOnBefore.Clear();
            _s.CoilsOnBefore.UnionWith(a.CoilsOn);
            return a;
        }

        [Test]
        public void Idle_NoStartPressed_MotorStopped()
        {
            var a = Step();
            Assert.AreEqual(MotorState.Stopped, a.Motor);
            Assert.AreEqual(AssemblyFault.None, a.Faults);
        }

        [Test]
        public void StartPressed_ThenReleased_SelfHoldKeepsMotorRunning()
        {
            _start.Pressed = true;
            Assert.AreEqual(MotorState.Forward, Step().Motor);
            _start.Pressed = false;
            Assert.AreEqual(MotorState.Forward, Step().Motor, "auto-retenido 13-14");
            _stop.Pressed = true;
            Assert.AreEqual(MotorState.Stopped, Step().Motor);
        }

        [Test]
        public void Running_ProtectionIsQ1AndMinSectionIsPowerWiring()
        {
            _start.Pressed = true;
            var a = Step();
            Assert.AreEqual("Q1", a.Protection.Name);
            Assert.AreEqual(2.5f, a.MinPowerSectionMm2);
            Assert.IsTrue(a.OutputHasEarth);
        }

        [Test]
        public void SwappedPhases_MotorReversed()
        {
            _s.Wires.RemoveAll(w => w.B == "XM1.U" || w.B == "XM1.V");
            _s.Wire("F1.2", "XM1.V"); _s.Wire("F1.4", "XM1.U");
            _start.Pressed = true;
            Assert.AreEqual(MotorState.Reversed, Step().Motor);
        }

        [Test]
        public void PhaseWiredToEarth_GroundFault()
        {
            _s.Wire("Q1.2", "XS1.PE");
            Assert.IsTrue((Step().Faults & AssemblyFault.GroundFault) != 0);
        }

        [Test]
        public void LongStripNextToOtherPhase_ShortCircuit()
        {
            _s.Wires.First(w => w.B == "Q1.3").Strip = StripLength.Long;
            Assert.IsTrue((Step().Faults & AssemblyFault.ShortCircuit) != 0);
        }

        [Test]
        public void BreakerOff_MotorCannotRun()
        {
            _q1.On = false;
            _start.Pressed = true;
            Assert.AreEqual(MotorState.Stopped, Step().Motor);
        }

        [Test]
        public void ShortStrip_ReducesEffectiveTorque()
        {
            _s.Torques["Q1.1"] = 2f;
            _s.Wires.First(w => w.B == "Q1.1").Strip = StripLength.Short;
            _start.Pressed = true;
            var t = Step().PowerTerminals.First(p => p.terminal == "Q1.1");
            Assert.AreEqual(2f * CircuitAnalyzer.ShortStripTorqueFactor, t.torque, 1e-5);
        }
    }
}
