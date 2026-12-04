using System;
using System.Collections.Generic;
using System.Linq;
using Tablero.Board.Circuit;
using Tablero.Simulation;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Une el tablero armado con la simulación física. En cada paso fijo: fotografía del tablero →
    /// análisis de topología → parámetros efectivos (I_n, curva, sección, torques, fallas) →
    /// <see cref="CircuitSimulator"/> → disparo de la protección real del tablero.
    /// </summary>
    public sealed partial class BoardSimulation : MonoBehaviour
    {
        [SerializeField] private ComponentFactory _factory;
        [SerializeField] private DinRail _terminalRail;
        [SerializeField] private ComponentDefinition _supplyDefinition;
        [SerializeField] private ComponentDefinition _outputDefinition;

        [Header("Parámetros del usuario (panel)")]
        [SerializeField] private SimulationParameters _parameters = new SimulationParameters();

        private CircuitSimulator _sim;
        private ProtectionState _lastProtection = ProtectionState.Ok;
        private readonly HashSet<string> _coils = new HashSet<string>();
        private readonly Dictionary<string, float> _terminalTemps = new Dictionary<string, float>();

        /// <summary>Parámetros que el usuario controla: P, cosφ, sección y largo del alimentador, T_amb.</summary>
        public SimulationParameters UserParameters => _parameters;
        public CircuitSimulator Simulator => _sim;
        public CircuitAnalysis Analysis { get; private set; } = new CircuitAnalysis();
        public SimulationResult Result => _sim.Last;
        public bool Energized { get; private set; }
        public DinMountable Supply { get; private set; }
        public DinMountable Output { get; private set; }
        public int Attempts { get; private set; }
        public float FeederSectionMm2 { get; set; } = 2.5f;

        public event Action<bool> EnergizedChanged;
        public event Action<ProtectionState, string> Tripped;

        private void Awake()
        {
            _sim = new CircuitSimulator(_parameters);
            FeederSectionMm2 = (float)_parameters.SectionMm2;
        }

        private void Start()
        {
            // Borneras fijas a la derecha del riel inferior: alimentación y salida a la carga.
            Output = MountFixed(_outputDefinition, _terminalRail.LengthM * 0.5f);
            Supply = MountFixed(_supplyDefinition, _terminalRail.LengthM * 0.5f);
        }

        public void SetEnergized(bool on)
        {
            if (on == Energized) return;
            Energized = on;
            if (on)
            {
                Attempts++;
                _lastProtection = ProtectionState.Ok;
                _sim.Energize();
            }
            else
            {
                _sim.Deenergize();
                _coils.Clear();
                Analysis = new CircuitAnalysis();
            }
            EnergizedChanged?.Invoke(on);
        }

        /// <summary>Temperatura simulada de un borne del circuito de potencia (°C), o T_amb.</summary>
        public float TerminalTemperature(Terminal t) =>
            _terminalTemps.TryGetValue(t.Address, out float v) ? v : (float)_parameters.AmbientC;

        private void FixedUpdate()
        {
            if (!Energized)
            {
                _sim.Step(Time.fixedDeltaTime); // enfría
                UpdateOverloadRelays(_sim.Last, Time.fixedDeltaTime);
                UpdateDrives(Time.fixedDeltaTime);
                return;
            }

            var snapshot = TakeSnapshot();
            Analysis = CircuitAnalyzer.Analyze(snapshot);
            _coils.Clear();
            _coils.UnionWith(Analysis.CoilsOn);
            ApplyToParameters(Analysis);

            // Cortocircuito sin ninguna protección del tablero en el camino: corta la protección de la red.
            if ((Analysis.Faults & AssemblyFault.ShortCircuit) != 0 && Analysis.Protection == null)
            {
                SetEnergized(false);
                Tripped?.Invoke(ProtectionState.MagneticTrip, "la red (aguas arriba del tablero)");
                return;
            }

            // Si el usuario volvió a subir la palanca después de un disparo, rearmar.
            if (!_sim.Breaker.IsClosed && ProtectionClosed()) _sim.Breaker.Reset();

            var result = _sim.Step(Time.fixedDeltaTime);
            UpdateOverloadRelays(result, Time.fixedDeltaTime);
            UpdateDrives(Time.fixedDeltaTime);

            _terminalTemps.Clear();
            var ordered = OrderedPowerTerminals(Analysis);
            for (int i = 0; i < ordered.Count && i < result.TerminalTempsC.Length; i++)
            {
                _terminalTemps[ordered[i].terminal] = (float)result.TerminalTempsC[i];
            }

            if (result.Protection != ProtectionState.Ok && _lastProtection == ProtectionState.Ok)
            {
                var device = result.Protection == ProtectionState.ResidualTrip && Analysis.ResidualDevice != null
                    ? Analysis.ResidualDevice
                    : Analysis.Protection;
                var piece = device != null ? FindPiece(device.Name) : null;
                if (piece != null) piece.SetOn(false);
                Tripped?.Invoke(result.Protection, device?.Name);
            }
            _lastProtection = result.Protection;
        }

        private void ApplyToParameters(CircuitAnalysis a)
        {
            var p = _parameters;
            p.BreakerNominalA = a.Protection != null ? a.Protection.NominalA : 1000.0;
            p.Curve = a.Protection != null ? a.Protection.Curve : TripCurve.D;

            float section = FeederSectionMm2;
            if (a.MinPowerSectionMm2 > 0f) section = Mathf.Min(section, a.MinPowerSectionMm2);
            p.SectionMm2 = section;

            var torques = OrderedPowerTerminals(a).Select(t => (double)Mathf.Max(t.torque, (float)SimulationParameters.MinTorqueNm)).ToList();
            if (torques.Count == 0) torques.Add(SimulationParameters.MaxTorqueNm);
            p.TerminalTorquesNm = torques;

            var faults = AssemblyFault.None;
            if ((a.Faults & AssemblyFault.ShortCircuit) != 0) faults |= AssemblyFault.ShortCircuit;
            if ((a.Faults & AssemblyFault.GroundFault) != 0)
            {
                // Sin diferencial, la falla a tierra circula por el PE como un cortocircuito.
                faults |= a.ResidualDevice != null ? AssemblyFault.GroundFault : AssemblyFault.ShortCircuit;
            }
            if (a.Motor == MotorState.Reversed) faults |= AssemblyFault.ReversedPhases;
            if (a.Motor == MotorState.Stopped || a.Motor == MotorState.MissingPhase) faults |= AssemblyFault.OpenPhase;
            p.Faults = faults;
            p.LoadFactor = DriveLoadFactor(a);
        }

        private static List<(string terminal, float torque)> OrderedPowerTerminals(CircuitAnalysis a) =>
            a.PowerTerminals.Distinct().OrderBy(t => t.terminal, StringComparer.Ordinal).ToList();

        private bool ProtectionClosed()
        {
            var d = Analysis.Protection;
            var r = Analysis.ResidualDevice;
            return (d == null || (FindPiece(d.Name)?.IsOn ?? true)) && (r == null || (FindPiece(r.Name)?.IsOn ?? true));
        }

        /// <summary>Convierte el tablero de la escena a datos puros para el analizador.</summary>
        public BoardSnapshot TakeSnapshot()
        {
            var snap = new BoardSnapshot();
            foreach (var m in MountedPieces())
            {
                var def = m.Definition;
                var top = Enumerable.Range(0, def.TopTerminals).Select(def.TopLabel).ToArray();
                var bottom = Enumerable.Range(0, def.BottomTerminals).Select(def.BottomLabel).ToArray();
                var d = snap.Add(m.name, def.Kind, top, bottom, def.NominalCurrentA, def.Curve);
                d.On = m.IsOn;
                d.Pressed = m.IsPressed;
                d.Tripped = m.IsTripped;
                if (def.Kind == ComponentKind.FrequencyDrive) FillDriveState(m, d);
                foreach (var t in m.Terminals) snap.Torques[t.Address] = t.TorqueNm;
            }
            foreach (var w in Wire.All)
            {
                if (w.A == null || w.B == null) continue;
                var ws = snap.Wire(w.A.Address, w.B.Address, w.SectionMm2, w.Strip);
                ws.LengthM = w.LengthM;
            }
            snap.CoilsOnBefore.UnionWith(_coils);
            return snap;
        }

        private IEnumerable<DinMountable> MountedPieces() =>
            FindObjectsByType<DinMountable>(FindObjectsSortMode.None).Where(m => m.IsMounted);

        public DinMountable FindPiece(string name) => MountedPieces().FirstOrDefault(m => m.name == name);

        private DinMountable MountFixed(ComponentDefinition def, float desired)
        {
            var piece = _factory.Create(def);
            piece.IsFixed = true;
            if (_terminalRail.TryFindSlot(desired, def.WidthM, piece, out float c)) piece.Mount(_terminalRail, c);
            return piece;
        }
    }
}
