using System.Collections.Generic;
using System.Linq;
using Tablero.Board.Circuit;
using Tablero.Simulation;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Estado en marcha de un variador: frecuencia actual (con rampa) y falla.</summary>
    public sealed class DriveRuntime
    {
        public float Hz;
        public string FaultCode;     // null = sin falla
        public string FaultText;
        public float OverloadTheta;  // 0..1, a 1 dispara OL
        public bool Accelerating;
    }

    /// <summary>Relés térmicos, guardamotores y variadores (lógica que depende de sus parámetros).</summary>
    public sealed partial class BoardSimulation
    {
        public const float NetworkVoltage = 380f;
        public const float NetworkHz = 50f;
        private const float OverloadTau = 40f;    // acelerado para el simulador: 1,5·Ir ≈ 30 s, 7,2·Ir < 1 s
        private const float OverloadCool = 120f;

        private readonly Dictionary<string, float> _overload = new Dictionary<string, float>();
        private readonly Dictionary<string, DriveRuntime> _drives = new Dictionary<string, DriveRuntime>();

        /// <summary>Corriente nominal del motor según la carga configurada (la de su chapa).</summary>
        public float MotorNominalA =>
            (float)ElectricalMath.LoadCurrent(_parameters.PowerKw, _parameters.PowerFactor, _parameters.Efficiency);

        /// <summary>0..1 de velocidad del motor (para animarlo): 1 a plena red, Hz/50 con variador.</summary>
        public float MotorSpeedFraction
        {
            get
            {
                if (!Energized) return 0f;
                if (Analysis.Motor != MotorState.Forward && Analysis.Motor != MotorState.Reversed) return 0f;
                if (Result.CurrentA <= 0.01) return 0f;
                var drive = DriveFeedingMotor();
                return drive != null ? Drive(drive).Hz / NetworkHz : 1f;
            }
        }

        /// <summary>Carga térmica 0..1 de un relé térmico o guardamotor (1 = dispara).</summary>
        public float OverloadLoad(string device) => _overload.TryGetValue(device, out float v) ? v : 0f;

        public DriveRuntime Drive(string name)
        {
            if (!_drives.TryGetValue(name, out var rt)) _drives[name] = rt = new DriveRuntime();
            return rt;
        }

        /// <summary>Rearme manual del relé térmico (botón azul). Solo si ya se enfrió lo suficiente.</summary>
        public bool TryResetThermalRelay(DinMountable relay)
        {
            if (relay == null || !relay.IsTripped) return false;
            if (OverloadLoad(relay.name) > 0.6f) return false;
            relay.SetTripped(false);
            return true;
        }

        /// <summary>Botón TEST del diferencial: simula una fuga y lo hace disparar (solo energizado).</summary>
        public bool TestResidual(DinMountable rcd)
        {
            if (!Energized || rcd == null || !rcd.IsOn) return false;
            rcd.SetOn(false);
            RaiseTripped(ProtectionState.ResidualTrip, rcd.name);
            return true;
        }

        public void ResetDriveFault(string name)
        {
            var rt = Drive(name);
            rt.FaultCode = rt.FaultText = null;
            rt.OverloadTheta = 0f;
        }

        private string DriveFeedingMotor() =>
            Analysis.DrivesRunning.Count > 0 ? Analysis.DrivesRunning.First() : null;

        private void FillDriveState(DinMountable m, DeviceState d)
        {
            var s = m.Settings;
            var rt = Drive(m.name);
            d.DriveUsesTerminals = s != null && Mathf.RoundToInt(s.Get("P10")) == 1;
            d.DriveKeypadRun = m.IsPressed;
            d.DriveReverse = s != null && Mathf.RoundToInt(s.Get("P20")) == 1;
            d.DriveFault = rt.FaultCode != null;
        }

        private float DriveLoadFactor(CircuitAnalysis a)
        {
            var name = a.DrivesRunning.FirstOrDefault();
            if (name == null) return 1f;
            // Carga de par constante: la potencia (y la corriente de entrada) crece con la velocidad.
            // El variador corrige el factor de potencia de red a ≈ 0,95.
            float hz = Drive(name).Hz;
            return Mathf.Max(0.05f, hz / NetworkHz) * (float)(_parameters.PowerFactor / 0.95);
        }

        private void UpdateOverloadRelays(SimulationResult result, float dt)
        {
            foreach (var m in MountedPieces())
            {
                var kind = m.Definition.Kind;
                if (kind != ComponentKind.ThermalRelay && kind != ComponentKind.MotorProtector) continue;
                float ir = m.Settings != null ? m.Settings.Get("Ir", m.Definition.NominalCurrentA) : m.Definition.NominalCurrentA;
                bool inPath = Energized && Analysis.PowerTerminals.Any(t => t.terminal.StartsWith(m.name + "."));
                float i = inPath ? MotorCurrentThrough(m, result) : 0f;

                _overload.TryGetValue(m.name, out float theta);
                if (i > 1.05f * ir) theta += dt * ((i / ir) * (i / ir) - 1f) / OverloadTau;
                else theta -= dt * theta / OverloadCool;
                theta = Mathf.Clamp(theta, 0f, 1.2f);
                _overload[m.name] = theta;

                if (theta < 1f) continue;
                if (kind == ComponentKind.ThermalRelay && !m.IsTripped)
                {
                    m.SetTripped(true);
                    RaiseTripped(ProtectionState.ThermalTrip, m.name);
                }
                else if (kind == ComponentKind.MotorProtector && m.IsOn)
                {
                    m.SetOn(false);
                    RaiseTripped(ProtectionState.ThermalTrip, m.name);
                }
            }
        }

        /// <summary>Corriente por la pieza: a la salida de un variador es la del motor, no la de red.</summary>
        private float MotorCurrentThrough(DinMountable m, SimulationResult result)
        {
            var drive = DriveFeedingMotor();
            if (drive == null) return (float)result.CurrentA;
            // ¿La pieza está entre el variador y el motor? Entonces ve la corriente del motor.
            bool afterDrive = Analysis.PowerTerminals.Any(t => t.terminal.StartsWith(m.name + "."))
                              && Wire.All.Any(w => w.A != null && w.B != null
                                  && ((w.A.Owner != null && w.A.Owner.name == drive && w.B.Owner == m)
                                   || (w.B.Owner != null && w.B.Owner.name == drive && w.A.Owner == m)));
            return afterDrive ? MotorNominalA * Mathf.Max(0.35f, Drive(drive).Hz / NetworkHz) : (float)result.CurrentA;
        }

        private void UpdateDrives(float dt)
        {
            foreach (var m in MountedPieces().Where(p => p.Definition.Kind == ComponentKind.FrequencyDrive))
            {
                var rt = Drive(m.name);
                var s = m.Settings;
                if (s == null) continue;
                bool running = Energized && Analysis.DrivesRunning.Contains(m.name);
                float nominalHz = s.Get("P04", NetworkHz);
                float target = running ? s.Get("P11") : 0f;
                float up = nominalHz / Mathf.Max(0.1f, s.Get("P12", 10f));
                float down = nominalHz / Mathf.Max(0.1f, s.Get("P13", 10f));
                rt.Accelerating = target > rt.Hz + 0.01f;
                rt.Hz = Mathf.MoveTowards(rt.Hz, target, (rt.Accelerating ? up : down) * dt);
                if (!running && !Energized) rt.Hz = 0f;
                if (!running || rt.FaultCode != null) continue;

                // Fallas didácticas: cada una apunta a un parámetro mal cargado.
                float motorIn = MotorNominalA;
                float p01 = s.Get("P01"), p02 = s.Get("P02");
                if (Mathf.Abs(p01 - NetworkVoltage) > 20f)
                {
                    Fault(m, rt, "Er01", $"P01 = {p01:0} V no coincide con el motor conectado en estrella a {NetworkVoltage:0} V.");
                }
                else if (Mathf.Abs(nominalHz - NetworkHz) > 1f)
                {
                    Fault(m, rt, "Er04", $"P04 = {nominalHz:0} Hz: el motor es de {NetworkHz:0} Hz. Con 60 Hz queda subalimentado.");
                }
                else if (rt.Accelerating && s.Get("P12") < 2f && _parameters.PowerKw > 1.0)
                {
                    Fault(m, rt, "OC", "Sobrecorriente al acelerar: la rampa P12 es demasiado corta para esta carga.");
                }
                else
                {
                    float iMotor = motorIn * Mathf.Max(0.35f, rt.Hz / NetworkHz);
                    if (iMotor > p02 * 1.1f) rt.OverloadTheta += dt / 8f;
                    else rt.OverloadTheta = Mathf.Max(0f, rt.OverloadTheta - dt / 20f);
                    if (rt.OverloadTheta >= 1f)
                    {
                        Fault(m, rt, "OL", $"Sobrecarga: el motor toma {iMotor:0.0} A y P02 está en {p02:0.0} A.");
                    }
                }
            }
        }

        private void Fault(DinMountable m, DriveRuntime rt, string code, string text)
        {
            rt.FaultCode = code;
            rt.FaultText = text;
            m.IsPressed = false; // se cae la orden de teclado
            DriveFaulted?.Invoke(m.name, code, text);
        }

        public event System.Action<string, string, string> DriveFaulted;

        private void RaiseTripped(ProtectionState state, string device) => Tripped?.Invoke(state, device);
    }
}
