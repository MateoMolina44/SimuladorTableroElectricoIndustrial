using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Tablero.Simulation;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Registro de la sesión según docs/DATA_LOGGING.md: events.csv (parámetros, armado, energización)
    /// y summary.json al salir. Los cambios de parámetro se escriben con las lecturas a +1 s de simulación.
    /// </summary>
    public sealed class SessionLogger : MonoBehaviour
    {
        public const string Header =
            "session_id,t_sim,tipo,parametro,valor_anterior,valor_nuevo,corriente_A,caida_tension_pct,temp_cable_C,estado_proteccion,modo_entrada,intento,trabajo_id";
        private const float ParameterDelayS = 1f;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [SerializeField] private BoardSimulation _board;

        public static string JobId { get; set; } = "SANDBOX";
        public string SessionId { get; private set; }
        public string Directory { get; private set; }

        private StreamWriter _csv;
        private float _simTime;
        private readonly Dictionary<string, double> _last = new Dictionary<string, double>();
        private readonly List<(float due, string param, double before, double after)> _pending = new List<(float, string, double, double)>();
        private Dictionary<string, double> _initial;
        private int _trips;
        private double _maxTemp;
        private bool _summaryWritten;

        private void Awake()
        {
            if (_board == null) _board = FindFirstObjectByType<BoardSimulation>();
            SessionId = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", Inv);
            Directory = Path.Combine(Application.persistentDataPath, "sessions", SessionId);
            System.IO.Directory.CreateDirectory(Directory);
            _csv = new StreamWriter(Path.Combine(Directory, "events.csv"), false, new UTF8Encoding(false)) { AutoFlush = true };
            _csv.WriteLine(Header);
        }

        private void OnEnable()
        {
            Wire.Created += OnWireCreated;
            Wire.Removed += OnWireRemoved;
            DinMountable.MountChanged += OnMountChanged;
            if (_board == null) return;
            _board.EnergizedChanged += OnEnergizedChanged;
            _board.Tripped += OnTripped;
        }

        private void OnDisable()
        {
            Wire.Created -= OnWireCreated;
            Wire.Removed -= OnWireRemoved;
            DinMountable.MountChanged -= OnMountChanged;
            if (_board == null) return;
            _board.EnergizedChanged -= OnEnergizedChanged;
            _board.Tripped -= OnTripped;
        }

        private void Start()
        {
            _initial = ReadParameters();
            foreach (var kv in _initial) _last[kv.Key] = kv.Value;
        }

        private void FixedUpdate()
        {
            if (_board == null) return;
            _simTime += Time.fixedDeltaTime;
            var r = _board.Result;
            if (r.CableTempC > _maxTemp) _maxTemp = r.CableTempC;
            if (r.HottestTerminalTempC > _maxTemp) _maxTemp = r.HottestTerminalTempC;

            foreach (var kv in ReadParameters())
            {
                if (_last.TryGetValue(kv.Key, out double before) && Math.Abs(before - kv.Value) > 1e-6)
                {
                    _pending.Add((_simTime + ParameterDelayS, kv.Key, before, kv.Value));
                }
                _last[kv.Key] = kv.Value;
            }
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var p = _pending[i];
                if (_simTime < p.due) continue;
                Row("PARAMETRO", p.param, Num(p.before), Num(p.after));
                _pending.RemoveAt(i);
            }
        }

        private Dictionary<string, double> ReadParameters()
        {
            var p = _board.UserParameters;
            return new Dictionary<string, double>
            {
                ["potencia_kW"] = p.PowerKw,
                ["cos_phi"] = p.PowerFactor,
                ["longitud_m"] = p.LengthM,
                ["temp_ambiente_C"] = p.AmbientC,
                ["seccion_mm2"] = _board.FeederSectionMm2,
            };
        }

        private void OnWireCreated(Wire w) =>
            Row("ARMADO", "cable_agregado", "", $"{w.A?.Address}-{w.B?.Address} {Num(w.SectionMm2)}mm2 {w.Role} {w.Strip}");

        private void OnWireRemoved(Wire w) =>
            Row("ARMADO", "cable_quitado", $"{w.A?.Address}-{w.B?.Address}", "");

        private void OnMountChanged(DinMountable m) =>
            Row("ARMADO", m.IsMounted ? "pieza_montada" : "pieza_desmontada", "", m.Definition != null ? $"{m.name} {m.Definition.Id}" : m.name);

        private void OnEnergizedChanged(bool on) =>
            Row("ENERGIZACION", "energizado", on ? "0" : "1", on ? "1" : "0");

        private void OnTripped(ProtectionState state, string device)
        {
            _trips++;
            Row("ENERGIZACION", "disparo", "", device ?? "", state);
        }

        private void Row(string type, string param, string before, string after, ProtectionState? stateOverride = null)
        {
            if (_csv == null) return;
            var r = _board != null ? _board.Result : default;
            var state = stateOverride ?? r.Protection;
            _csv.WriteLine(string.Join(",",
                SessionId, Num(_simTime), type, param, Csv(before), Csv(after),
                Num(r.CurrentA), Num(r.VoltageDropPercent), Num(r.CableTempC), ProtectionCode(state),
                "PC", (_board != null ? _board.Attempts : 0).ToString(Inv), JobId));
        }

        public static string ProtectionCode(ProtectionState s) => s switch
        {
            ProtectionState.ThermalTrip => "DISPARO_TERMICO",
            ProtectionState.MagneticTrip => "DISPARO_MAGNETICO",
            ProtectionState.ResidualTrip => "DISPARO_DIFERENCIAL",
            _ => "OK",
        };

        private static string Num(double v) => v.ToString("0.###", Inv);

        private static string Csv(string s) =>
            s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

        /// <summary>Escribe summary.json (idempotente). Se llama al salir de la escena o de la aplicación.</summary>
        public void WriteSummary()
        {
            if (_summaryWritten || _board == null) return;
            _summaryWritten = true;
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"session_id\": \"{SessionId}\",");
            sb.AppendLine($"  \"trabajo_id\": \"{JobId}\",");
            sb.AppendLine($"  \"parametros_iniciales\": {Json(_initial)},");
            sb.AppendLine($"  \"parametros_finales\": {Json(ReadParameters())},");
            sb.AppendLine($"  \"disparos\": {_trips},");
            sb.AppendLine($"  \"temp_max_C\": {Num(_maxTemp)},");
            sb.AppendLine($"  \"intentos\": {_board.Attempts},");
            sb.AppendLine("  \"presupuesto_gastado\": 0,");
            sb.AppendLine("  \"puntaje\": 0");
            sb.AppendLine("}");
            File.WriteAllText(Path.Combine(Directory, "summary.json"), sb.ToString(), new UTF8Encoding(false));
        }

        private static string Json(Dictionary<string, double> d)
        {
            if (d == null) return "{}";
            var parts = new List<string>();
            foreach (var kv in d) parts.Add($"\"{kv.Key}\": {Num(kv.Value)}");
            return "{ " + string.Join(", ", parts) + " }";
        }

        private void OnApplicationQuit() => WriteSummary();

        private void OnDestroy()
        {
            WriteSummary();
            _csv?.Dispose();
            _csv = null;
        }
    }
}
