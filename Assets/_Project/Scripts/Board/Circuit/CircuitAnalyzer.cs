using System;
using System.Collections.Generic;
using System.Linq;
using Tablero.Simulation;

namespace Tablero.Board.Circuit
{
    [Flags]
    public enum Source { None = 0, L1 = 1, L2 = 2, L3 = 4, N = 8, PE = 16, Phases = L1 | L2 | L3 }

    public enum MotorState { Stopped, Forward, Reversed, MissingPhase }

    /// <summary>Resultado del análisis de topología.</summary>
    public sealed class CircuitAnalysis
    {
        public AssemblyFault Faults;
        public MotorState Motor = MotorState.Stopped;
        public readonly HashSet<string> CoilsOn = new HashSet<string>();
        public readonly HashSet<string> LightsOn = new HashSet<string>();
        /// <summary>Protección (termomagnético o guardamotor) aguas arriba de la salida; null = sin protección.</summary>
        public DeviceState Protection;
        public DeviceState ResidualDevice;
        /// <summary>Menor sección de los conductores del circuito de potencia (mm²); 0 si no hay cables.</summary>
        public float MinPowerSectionMm2;
        /// <summary>Torques efectivos de los bornes del circuito de potencia (con penalización por pelado corto).</summary>
        public readonly List<(string terminal, float torque)> PowerTerminals = new List<(string, float)>();
        public readonly List<string> Warnings = new List<string>();
        public bool OutputHasEarth;
        /// <summary>Variadores con orden de marcha y alimentación trifásica completa.</summary>
        public readonly HashSet<string> DrivesRunning = new HashSet<string>();
        /// <summary>Variadores con orden de marcha pero sin las 3 fases de entrada.</summary>
        public readonly HashSet<string> DrivesUnpowered = new HashSet<string>();
        /// <summary>Qué llega a cada borne ("Q1.1" → L1, N, …): lo que mide el multímetro.</summary>
        public readonly Dictionary<string, Source> TerminalSources = new Dictionary<string, Source>();
    }

    /// <summary>
    /// Arma el grafo eléctrico del tablero (bornes = nodos; cables y contactos cerrados = uniones) y
    /// deduce: cortocircuitos, fallas a tierra, bobinas y luces energizadas, sentido de giro del motor,
    /// protección aguas arriba, sección mínima y bornes del circuito de potencia.
    /// </summary>
    public static class CircuitAnalyzer
    {
        public const float ShortStripTorqueFactor = 0.25f;
        private static readonly string[] SupplyLabels = { "L1", "L2", "L3", "N", "PE" };
        private static readonly string[] OutputLabels = { "U", "V", "W" };

        public static CircuitAnalysis Analyze(BoardSnapshot snap)
        {
            var result = new CircuitAnalysis();
            var supply = snap.Devices.FirstOrDefault(d => d.Kind == ComponentKind.SupplyTerminals);
            var output = snap.Devices.FirstOrDefault(d => d.Kind == ComponentKind.LoadOutput);
            if (supply == null) return result;

            // Bobinas: iterar hasta estabilizar (el auto-retenido depende del estado previo).
            var coils = new HashSet<string>(snap.CoilsOnBefore);
            Graph g = null;
            for (int iter = 0; iter < 8; iter++)
            {
                g = Build(snap, coils, null, supply);
                var next = new HashSet<string>();
                foreach (var d in snap.Devices.Where(d => d.Kind == ComponentKind.Contactor))
                {
                    if (IsLoadEnergized(g, d.T("A1"), d.T("A2"))) next.Add(d.Name);
                }
                if (next.SetEquals(coils)) break;
                coils = next;
            }
            result.CoilsOn.UnionWith(coils);
            foreach (var d in snap.Devices)
            {
                foreach (var l in d.Top) result.TerminalSources[d.T(l)] = g.SourcesOf(d.T(l));
                foreach (var l in d.Bottom) result.TerminalSources[d.T(l)] = g.SourcesOf(d.T(l));
            }
            foreach (var d in snap.Devices.Where(d => d.Kind == ComponentKind.FrequencyDrive))
            {
                var st = DriveStatus(g, d);
                if (st == DriveState.Running) result.DrivesRunning.Add(d.Name);
                else if (st == DriveState.NoInput) result.DrivesUnpowered.Add(d.Name);
            }

            foreach (var d in snap.Devices.Where(d => d.Kind == ComponentKind.PilotLight))
            {
                if (IsLoadEnergized(g, d.T("X1"), d.T("X2"))) result.LightsOn.Add(d.Name);
            }

            // Fallas: un nodo con dos fases distintas, o fase + neutro sin carga → cortocircuito; fase + PE → falla a tierra.
            foreach (var src in g.ComponentSources())
            {
                int phases = CountPhases(src);
                if (phases >= 2 || (phases == 1 && (src & Source.N) != 0)) result.Faults |= AssemblyFault.ShortCircuit;
                if (phases >= 1 && (src & Source.PE) != 0) result.Faults |= AssemblyFault.GroundFault;
            }

            // Protección que despeja un cortocircuito/falla aunque no esté en el camino a la salida
            // (por ejemplo, un corto entre Q1 y el contactor abierto): la más chica cuya apertura elimina la falla.
            if ((result.Faults & (AssemblyFault.ShortCircuit | AssemblyFault.GroundFault)) != 0)
            {
                foreach (var d in snap.Devices.Where(d => d.On && (d.Kind == ComponentKind.CircuitBreaker
                             || d.Kind == ComponentKind.MotorProtector || d.Kind == ComponentKind.ResidualDevice)))
                {
                    var cut = Build(snap, coils, d.Name, supply);
                    if (HasFault(cut, result.Faults)) continue;
                    if (d.Kind == ComponentKind.ResidualDevice) result.ResidualDevice ??= d;
                    else if (result.Protection == null || d.NominalA < result.Protection.NominalA) result.Protection = d;
                }
            }

            if (output == null) return result;
            result.OutputHasEarth = (g.SourcesOf(output.T("PE")) & Source.PE) != 0;
            if (!result.OutputHasEarth) result.Warnings.Add("La salida al motor no tiene tierra (PE) conectada");

            // Motor / carga: fases presentes en U, V, W.
            var uvw = OutputLabels.Select(l => SinglePhase(g.SourcesOf(output.T(l)))).ToArray();
            int present = uvw.Count(p => p != Source.None);
            if (present == 3 && uvw.Distinct().Count() == 3)
            {
                result.Motor = IsEvenPermutation(uvw) ? MotorState.Forward : MotorState.Reversed;
            }
            else if (present > 0)
            {
                result.Motor = MotorState.MissingPhase;
            }

            // Protección aguas arriba: el dispositivo que, abierto, deja la salida sin fases.
            bool faultProtected = result.Protection != null;
            foreach (var d in snap.Devices.Where(d => !faultProtected && (d.On && (d.Kind == ComponentKind.CircuitBreaker
                         || d.Kind == ComponentKind.MotorProtector || d.Kind == ComponentKind.ResidualDevice))))
            {
                var cut = Build(snap, coils, d.Name, supply);
                bool before = OutputLabels.Any(l => (g.SourcesOf(output.T(l)) & Source.Phases) != 0);
                bool after = OutputLabels.Any(l => (cut.SourcesOf(output.T(l)) & Source.Phases) != 0);
                if (!before || after) continue;
                if (d.Kind == ComponentKind.ResidualDevice) result.ResidualDevice ??= d;
                else if (result.Protection == null || d.NominalA < result.Protection.NominalA) result.Protection = d;
            }
            if (result.Motor != MotorState.Stopped && result.Protection == null)
            {
                result.Warnings.Add("El circuito de potencia no tiene protección termomagnética");
            }

            // Circuito de potencia: cables que, si se quitan, le sacan una fase a U, V o W.
            // (Así un cable de comando que sale de un borne de potencia no cuenta como potencia.)
            var powerRoots = new HashSet<int>(OutputLabels.Select(l => g.Root(output.T(l))));
            Source[] outputBefore = OutputLabels.Select(l => g.SourcesOf(output.T(l)) & Source.Phases).ToArray();
            float minSection = float.MaxValue;
            foreach (var w in snap.Wires)
            {
                if (!powerRoots.Contains(g.Root(w.A))) continue;
                var without = Build(snap, coils, null, supply, w);
                bool carriesLoad = false;
                for (int i = 0; i < OutputLabels.Length; i++)
                {
                    if ((without.SourcesOf(output.T(OutputLabels[i])) & Source.Phases) != outputBefore[i]) carriesLoad = true;
                }
                if (!carriesLoad) continue;
                minSection = Math.Min(minSection, w.SectionMm2);
                foreach (var end in new[] { w.A, w.B })
                {
                    snap.Torques.TryGetValue(end, out float tq);
                    if (w.Strip == StripLength.Short) tq *= ShortStripTorqueFactor;
                    result.PowerTerminals.Add((end, tq));
                }
            }
            result.MinPowerSectionMm2 = minSection == float.MaxValue ? 0f : minSection;
            if (result.PowerTerminals.Any(t => t.torque <= 0f))
            {
                result.Warnings.Add("Hay bornes de potencia sin ajustar");
            }
            return result;
        }

        // ---------- grafo ----------

        private static Graph Build(BoardSnapshot snap, HashSet<string> coilsOn, string openDevice, DeviceState supply,
            WireState skipWire = null)
        {
            var g = new Graph();
            foreach (var d in snap.Devices)
            {
                foreach (var l in d.Top) g.Node(d.T(l));
                foreach (var l in d.Bottom) g.Node(d.T(l));
                if (d.Name == openDevice) continue;
                foreach (var (a, b) in InternalLinks(d, coilsOn.Contains(d.Name))) g.Union(d.T(a), d.T(b));
            }
            foreach (var w in snap.Wires)
            {
                if (w != skipWire) g.Union(w.A, w.B);
            }

            // Pelado largo: el cobre expuesto toca el borne vecino de la misma pieza.
            foreach (var w in snap.Wires.Where(w => w.Strip == StripLength.Long && w != skipWire))
            {
                foreach (var end in new[] { w.A, w.B })
                {
                    foreach (var neighbor in Neighbors(snap, end)) g.Union(end, neighbor);
                }
            }

            foreach (var l in SupplyLabels)
            {
                if (supply.Top.Contains(l)) g.AddSource(supply.T(l), (Source)Enum.Parse(typeof(Source), l));
            }

            // Variadores: no unen entrada y salida (es electrónica), sino que generan fases nuevas en U V W
            // cuando tienen las 3 fases de entrada y orden de marcha.
            foreach (var d in snap.Devices.Where(d => d.Kind == ComponentKind.FrequencyDrive && d.Name != openDevice))
            {
                if (DriveStatus(g, d) != DriveState.Running) continue;
                g.AddSource(d.T("U"), Source.L1);
                g.AddSource(d.T("V"), d.DriveReverse ? Source.L3 : Source.L2);
                g.AddSource(d.T("W"), d.DriveReverse ? Source.L2 : Source.L3);
            }
            return g;
        }

        private static bool HasFault(Graph g, AssemblyFault faults)
        {
            foreach (var src in g.ComponentSources())
            {
                int phases = CountPhases(src);
                if ((faults & AssemblyFault.ShortCircuit) != 0 && (phases >= 2 || (phases == 1 && (src & Source.N) != 0))) return true;
                if ((faults & AssemblyFault.GroundFault) != 0 && phases >= 1 && (src & Source.PE) != 0) return true;
            }
            return false;
        }

        private enum DriveState { Off, NoInput, Running }

        private static DriveState DriveStatus(Graph g, DeviceState d)
        {
            if (d.DriveFault) return DriveState.Off;
            bool command = d.DriveUsesTerminals ? g.Root(d.T("DI1")) == g.Root(d.T("COM")) : d.DriveKeypadRun;
            if (!command) return DriveState.Off;
            Source input = Source.None;
            foreach (var l in new[] { "L1", "L2", "L3" }) input |= SinglePhase(g.SourcesOf(d.T(l)));
            return input == Source.Phases ? DriveState.Running : DriveState.NoInput;
        }

        private static IEnumerable<(string, string)> InternalLinks(DeviceState d, bool coilOn)
        {
            switch (d.Kind)
            {
                case ComponentKind.CircuitBreaker:
                case ComponentKind.ResidualDevice:
                case ComponentKind.MotorProtector:
                    if (d.On) foreach (var p in Pairs(d)) yield return p;
                    break;
                case ComponentKind.Contactor:
                    if (coilOn) foreach (var p in Pairs(d).Where(p => p.Item1 != "A1")) yield return p;
                    break;
                case ComponentKind.ThermalRelay:
                    foreach (var p in Pairs(d))
                    {
                        if (p.Item1 == "95" && d.Tripped) continue; // contacto NC abierto por disparo
                        yield return p;
                    }
                    break;
                case ComponentKind.TerminalBlock:
                    foreach (var p in Pairs(d)) yield return p;
                    break;
                case ComponentKind.Selector:
                    if (d.On) foreach (var p in Pairs(d)) yield return p;
                    break;
                case ComponentKind.PushButton:
                    bool normallyOpen = d.Top.Length > 0 && d.Top[0] == "13";
                    if (normallyOpen == d.Pressed) foreach (var p in Pairs(d)) yield return p;
                    break;
                case ComponentKind.EmergencyStop:
                    if (!d.Pressed) foreach (var p in Pairs(d)) yield return p;
                    break;
            }
        }

        private static IEnumerable<(string, string)> Pairs(DeviceState d)
        {
            for (int i = 0; i < Math.Min(d.Top.Length, d.Bottom.Length); i++) yield return (d.Top[i], d.Bottom[i]);
        }

        private static IEnumerable<string> Neighbors(BoardSnapshot snap, string terminal)
        {
            int dot = terminal.LastIndexOf('.');
            string name = terminal.Substring(0, dot), label = terminal.Substring(dot + 1);
            var d = snap.Devices.FirstOrDefault(x => x.Name == name);
            if (d == null) yield break;
            foreach (var side in new[] { d.Top, d.Bottom })
            {
                int i = Array.IndexOf(side, label);
                if (i < 0) continue;
                if (i > 0) yield return d.T(side[i - 1]);
                if (i < side.Length - 1) yield return d.T(side[i + 1]);
            }
        }

        private static bool IsLoadEnergized(Graph g, string a, string b)
        {
            Source sa = g.SourcesOf(a), sb = g.SourcesOf(b);
            Source pa = sa & Source.Phases, pb = sb & Source.Phases;
            if (pa == Source.None && pb == Source.None) return false;
            if (g.Root(a) == g.Root(b)) return false; // carga puenteada
            return (pa != Source.None && ((sb & Source.N) != 0 || (pb != Source.None && pb != pa)))
                || (pb != Source.None && (sa & Source.N) != 0);
        }

        private static int CountPhases(Source s) =>
            ((s & Source.L1) != 0 ? 1 : 0) + ((s & Source.L2) != 0 ? 1 : 0) + ((s & Source.L3) != 0 ? 1 : 0);

        private static Source SinglePhase(Source s)
        {
            s &= Source.Phases;
            return CountPhases(s) == 1 ? s : Source.None;
        }

        /// <summary>(L1,L2,L3) y sus rotaciones = sentido horario; una inversión de dos fases lo invierte.</summary>
        private static bool IsEvenPermutation(Source[] p)
        {
            int Index(Source s) => s == Source.L1 ? 0 : s == Source.L2 ? 1 : 2;
            int a = Index(p[0]), b = Index(p[1]), c = Index(p[2]);
            return (b - a + 3) % 3 == 1 && (c - b + 3) % 3 == 1;
        }

        /// <summary>Union-find de nodos con fuentes asociadas a cada componente.</summary>
        private sealed class Graph
        {
            private readonly Dictionary<string, int> _ids = new Dictionary<string, int>();
            private readonly List<int> _parent = new List<int>();
            private readonly Dictionary<string, Source> _sources = new Dictionary<string, Source>();

            public int Node(string name)
            {
                if (_ids.TryGetValue(name, out int id)) return id;
                id = _parent.Count;
                _ids[name] = id;
                _parent.Add(id);
                return id;
            }

            public int Root(string name) => Find(Node(name));

            public void Union(string a, string b)
            {
                int ra = Find(Node(a)), rb = Find(Node(b));
                if (ra != rb) _parent[ra] = rb;
            }

            public void AddSource(string node, Source s) =>
                _sources[node] = (_sources.TryGetValue(node, out var cur) ? cur : Source.None) | s;

            public Source SourcesOf(string node)
            {
                int root = Root(node);
                Source s = Source.None;
                foreach (var kv in _sources) if (Root(kv.Key) == root) s |= kv.Value;
                return s;
            }

            public IEnumerable<Source> ComponentSources()
            {
                var byRoot = new Dictionary<int, Source>();
                foreach (var kv in _sources)
                {
                    int r = Root(kv.Key);
                    byRoot[r] = (byRoot.TryGetValue(r, out var cur) ? cur : Source.None) | kv.Value;
                }
                return byRoot.Values;
            }

            private int Find(int x)
            {
                while (_parent[x] != x)
                {
                    _parent[x] = _parent[_parent[x]];
                    x = _parent[x];
                }
                return x;
            }
        }
    }
}
