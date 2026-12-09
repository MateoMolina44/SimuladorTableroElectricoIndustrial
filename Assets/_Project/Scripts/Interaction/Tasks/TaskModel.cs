using System;
using System.Collections.Generic;
using System.Linq;
using Tablero.Board;
using Tablero.Board.Circuit;
using UnityEngine;

namespace Tablero.Interaction.Tasks
{
    public enum Difficulty { Basico, Intermedio, Avanzado }

    /// <summary>Un problema a resolver, con los pasos que guían al jugador.</summary>
    public sealed class TaskDefinition
    {
        public string Id;
        public string Title;
        public Difficulty Difficulty;
        /// <summary>Una línea para el menú.</summary>
        public string Summary;
        /// <summary>Qué máquina se ve en la bahía de cargas del tablero.</summary>
        public Tablero.Board.LoadKind Load = Tablero.Board.LoadKind.Motor;
        /// <summary>El problema contado como un pedido real, con los datos necesarios.</summary>
        public string Problem;
        /// <summary>Conceptos que se aprenden: (término, explicación corta).</summary>
        public List<(string term, string meaning)> Concepts = new List<(string, string)>();
        /// <summary>Piezas del catálogo necesarias: (id, cantidad). Alimenta el filtro "Necesarias".</summary>
        public List<(string id, int count)> Parts = new List<(string, int)>();
        /// <summary>Carga los datos del problema y arma lo que viene hecho.</summary>
        public Action<TaskContext> Setup;
        public List<TaskStep> Steps = new List<TaskStep>();

        public static string DifficultyName(Difficulty d) => d switch
        {
            Difficulty.Basico => "Básico",
            Difficulty.Intermedio => "Intermedio",
            _ => "Avanzado",
        };
    }

    /// <summary>Qué señalar en la escena para el paso actual.</summary>
    public sealed class StepTarget
    {
        public readonly List<Terminal> Terminals = new List<Terminal>();
        public Terminal WireFrom, WireTo;
        public DinMountable Piece;
        /// <summary>Pieza del catálogo que hay que colocar y dónde.</summary>
        public string PlaceId;
        public DinRail PlaceRail;
        public float PlaceCenter;
        /// <summary>Punto al que conviene acercar la cámara.</summary>
        public Vector3? Focus;
        public float FocusSpan = 0.35f;
        /// <summary>Sección y función recomendadas para el cable señalado.</summary>
        public float WireSection;
        public ConductorRole WireRole;
    }

    public sealed class TaskStep
    {
        public string Title;
        /// <summary>Paso grande del seguimiento al que pertenece (los consecutivos con el mismo nombre van juntos).</summary>
        public string Phase;
        /// <summary>Avance parcial (hechos, total) cuando el mini-paso son varias cosas.</summary>
        public Func<TaskContext, (int done, int total)> Progress;
        /// <summary>Qué hacer y por qué, en lenguaje simple.</summary>
        public string Explain;
        /// <summary>Detalle extra que se revela con "Pista".</summary>
        public string Hint;
        public Func<TaskContext, bool> IsDone;
        /// <summary>Error a mostrar aunque el paso no esté completo (cable de color equivocado, etc.).</summary>
        public Func<TaskContext, string> Error;
        public Func<TaskContext, StepTarget> Target;
        /// <summary>Una vez cumplido queda cumplido (pasos de acción u observación).</summary>
        public bool Latch;
        /// <summary>Herramienta sugerida para este paso.</summary>
        public ToolKind? Tool;
        /// <summary>Resolución automática (pruebas y modo demostración).</summary>
        public Action<TaskContext> AutoSolve;

        public TaskStep In(string phase) { Phase = phase; return this; }
    }

    /// <summary>Acceso al tablero para tareas: alias de piezas, bornes, cables y lecturas.</summary>
    public sealed class TaskContext
    {
        public ComponentFactory Factory;
        public WireController Wires;
        public BoardSimulation Board;
        public DinRail[] Rails;
        public float Elapsed;

        private readonly Dictionary<string, string> _alias = new Dictionary<string, string>();
        private readonly Dictionary<string, float> _timers = new Dictionary<string, float>();

        // ---------- piezas ----------

        public DinMountable Piece(string alias)
        {
            string name = _alias.TryGetValue(alias, out var n) ? n : alias;
            return Board.FindPiece(name);
        }

        public void Bind(string alias, DinMountable piece) => _alias[alias] = piece.name;

        /// <summary>¿Está montada la pieza del alias? Si no está asignado, toma la primera pieza libre de ese tipo.</summary>
        public bool IsPlaced(string alias, string defId)
        {
            var p = Piece(alias);
            if (p != null && p.Definition.Id == defId) return true;
            var bound = new HashSet<string>(_alias.Values);
            var candidate = UnityEngine.Object.FindObjectsByType<DinMountable>(FindObjectsSortMode.InstanceID)
                .Where(m => m.IsMounted && m.Definition != null && m.Definition.Id == defId && !bound.Contains(m.name))
                .OrderBy(m => m.name, StringComparer.Ordinal)
                .FirstOrDefault();
            if (candidate == null) return false;
            Bind(alias, candidate);
            return true;
        }

        /// <summary>Coloca una pieza (para lo que viene armado) en el primer lugar libre del riel.</summary>
        public DinMountable Place(string alias, string defId, int rail)
        {
            var def = Factory.Catalog.FirstOrDefault(d => d.Id == defId);
            if (def == null) { Debug.LogWarning($"Tarea: no existe la pieza {defId}"); return null; }
            var m = Factory.Create(def);
            var r = Rails[rail];
            if (!r.TryFindSlot(-r.LengthM, def.WidthM, m, out float c))
            {
                UnityEngine.Object.Destroy(m.gameObject);
                return null;
            }
            m.Mount(r, c);
            Bind(alias, m);
            return m;
        }

        /// <summary>Primer lugar libre del riel para una pieza de ese ancho (para sugerir dónde colocar).</summary>
        public bool SuggestSlot(int rail, float widthM, out float center) =>
            Rails[rail].TryFindSlot(-Rails[rail].LengthM, widthM, null, out center);

        // ---------- bornes y cables ----------

        /// <summary>"Q1.3" → borne (resolviendo el alias Q1).</summary>
        public Terminal T(string address)
        {
            int dot = address.LastIndexOf('.');
            var piece = Piece(address.Substring(0, dot));
            return piece != null ? piece.FindTerminal(address.Substring(dot + 1)) : null;
        }

        public Wire WireBetween(string a, string b)
        {
            Terminal ta = T(a), tb = T(b);
            if (ta == null || tb == null) return null;
            return Wire.All.FirstOrDefault(w => w != null && ((w.A == ta && w.B == tb) || (w.A == tb && w.B == ta)));
        }

        public Wire Connect(string a, string b, float section, ConductorRole role, StripLength strip = StripLength.Correct,
            float torque = 1.6f)
        {
            Terminal ta = T(a), tb = T(b);
            if (ta == null || tb == null) { Debug.LogWarning($"Tarea: borne inexistente {a} o {b}"); return null; }
            if (torque > 0f)
            {
                ta.SetTorque(Mathf.Max(ta.TorqueNm, torque));
                tb.SetTorque(Mathf.Max(tb.TorqueNm, torque));
            }
            return Wires.Connect(ta, tb, section, role, strip);
        }

        public static bool TorqueOk(Terminal t) =>
            t != null && t.TorqueNm >= ScrewdriverController.GoodMinNm - 0.001f && t.TorqueNm <= ScrewdriverController.MaxTorqueNm + 0.001f;

        /// <summary>Bornes con cable de las piezas indicadas.</summary>
        public IEnumerable<Terminal> WiredTerminals(params string[] aliases)
        {
            foreach (var alias in aliases)
            {
                var p = Piece(alias);
                if (p == null) continue;
                foreach (var t in p.Terminals) if (Wire.CountAt(t) > 0) yield return t;
            }
        }

        // ---------- lecturas ----------

        public bool Energized => Board.Energized;
        public CircuitAnalysis Analysis => Board.Analysis;
        public bool MotorRunning => Board.Energized && (Analysis.Motor == MotorState.Forward || Analysis.Motor == MotorState.Reversed)
                                    && Board.Result.CurrentA > 0.05;
        public float Setting(string alias, string code) => Piece(alias)?.Settings?.Get(code) ?? float.NaN;

        /// <summary>Verdadero cuando la condición se mantuvo <paramref name="seconds"/> segundos seguidos.</summary>
        public bool HeldFor(string key, bool condition, float seconds)
        {
            if (!condition) { _timers[key] = 0f; return false; }
            _timers.TryGetValue(key, out float t);
            t += Time.deltaTime;
            _timers[key] = t;
            return t >= seconds;
        }

        public Vector3 PieceCenter(string alias)
        {
            var p = Piece(alias);
            return p != null ? p.transform.position : Board.transform.position;
        }
    }

    /// <summary>Fábrica de pasos típicos.</summary>
    public static class Steps
    {
        public const string PhasePlace = "Colocá las piezas";
        public const string PhasePower = "Cableá la potencia";
        public const string PhaseControl = "Cableá el comando";
        public const string PhaseTighten = "Ajustá los bornes";
        public const string PhaseConfigure = "Configurá los equipos";
        public const string PhaseTest = "Probá el funcionamiento";

        public static TaskStep Place(string alias, string defId, int rail, string title, string explain, string hint = null) =>
            new TaskStep
            {
                Title = title,
                Phase = PhasePlace,
                Explain = explain,
                Hint = hint ?? "Acercá el mouse abajo para abrir el almacén y arrastrá la pieza hasta el lugar marcado " +
                       "con la línea punteada: cerca del lugar se encastra sola.",
                Tool = ToolKind.Hand,
                IsDone = c => c.IsPlaced(alias, defId),
                AutoSolve = c => c.Place(alias, defId, rail),
                Target = c =>
                {
                    var t = new StepTarget { PlaceId = defId, PlaceRail = c.Rails[rail] };
                    var def = c.Factory.Catalog.FirstOrDefault(d => d.Id == defId);
                    if (def != null && c.SuggestSlot(rail, def.WidthM, out float center)) t.PlaceCenter = center;
                    t.Focus = c.Rails[rail].transform.position;
                    t.FocusSpan = 0.9f;   // el riel entero (queda vertical en pantalla)
                    return t;
                },
            };

        /// <summary>Un grupo de cables (a, b, sección mm², función). Se completa cuando están todos bien hechos.</summary>
        public static TaskStep Wires(string title, string explain, string hint, params (string a, string b, float section, ConductorRole role)[] wires) =>
            new TaskStep
            {
                Title = title,
                Phase = wires.All(w => w.section < 2f) ? PhaseControl : PhasePower,
                Progress = c => (wires.Count(w => WireOk(c, w.a, w.b, w.section, w.role)), wires.Length),
                Explain = explain,
                Hint = hint ?? "Con la herramienta Cable (tecla 3), apretá sobre el primer borne, arrastrá hasta el segundo " +
                       "y soltá. La sección y el color salen solos.",
                Tool = ToolKind.Wire,
                IsDone = c => wires.All(w => WireOk(c, w.a, w.b, w.section, w.role)),
                AutoSolve = c =>
                {
                    foreach (var w in wires)
                    {
                        if (WireOk(c, w.a, w.b, w.section, w.role)) continue;
                        var bad = c.WireBetween(w.a, w.b);
                        if (bad != null) UnityEngine.Object.DestroyImmediate(bad.gameObject);
                        c.Connect(w.a, w.b, w.section, w.role, StripLength.Correct, 0f);
                    }
                },
                Error = c =>
                {
                    foreach (var w in wires)
                    {
                        var wire = c.WireBetween(w.a, w.b);
                        if (wire == null) continue;
                        if (wire.SectionMm2 + 0.01f < w.section)
                            return $"El cable {w.a} → {w.b} es de {wire.SectionMm2:0.#} mm²: tiene que ser de {w.section:0.#} mm² o más. Borralo (Supr) y hacelo de nuevo.";
                        if (wire.Role != w.role)
                            return $"El cable {w.a} → {w.b} es {Wire.RoleName(wire.Role)}; corresponde {Wire.RoleName(w.role)}. Borralo (Supr) y hacelo de nuevo.";
                        if (wire.Strip != StripLength.Correct)
                            return $"El cable {w.a} → {w.b} tiene el pelado {(wire.Strip == StripLength.Long ? "largo: el cobre puede tocar el borne vecino" : "corto: el tornillo no aprieta bien el cobre")}. Rehacelo con pelado correcto.";
                    }
                    return null;
                },
                Target = c =>
                {
                    var t = new StepTarget();
                    foreach (var w in wires)
                    {
                        if (WireOk(c, w.a, w.b, w.section, w.role)) continue;
                        t.WireFrom = c.T(w.a);
                        t.WireTo = c.T(w.b);
                        t.WireSection = w.section;
                        t.WireRole = w.role;
                        if (t.WireFrom != null) t.Terminals.Add(t.WireFrom);
                        if (t.WireTo != null) t.Terminals.Add(t.WireTo);
                        if (t.WireFrom != null && t.WireTo != null)
                        {
                            t.Focus = (t.WireFrom.transform.position + t.WireTo.transform.position) * 0.5f;
                            t.FocusSpan = Mathf.Clamp(Vector3.Distance(t.WireFrom.transform.position, t.WireTo.transform.position) * 2.6f, 0.25f, 2.2f);
                        }
                        break;
                    }
                    return t;
                },
            };

        public static bool WireOk(TaskContext c, string a, string b, float section, ConductorRole role)
        {
            var w = c.WireBetween(a, b);
            return w != null && w.SectionMm2 + 0.01f >= section && w.Role == role && w.Strip == StripLength.Correct;
        }

        /// <summary>Ajustar con el destornillador todos los bornes con cable de las piezas indicadas.</summary>
        public static TaskStep Tighten(string title, string explain, params string[] aliases) =>
            new TaskStep
            {
                Title = title,
                Phase = PhaseTighten,
                Progress = c => (c.WiredTerminals(aliases).Count(TaskContext.TorqueOk), c.WiredTerminals(aliases).Count()),
                Explain = explain,
                Hint = "Destornillador (tecla 2): mantené apretado el clic sobre un tornillo. La barra tiene que quedar en verde " +
                       $"(entre {ScrewdriverController.GoodMinNm:0.0} y {ScrewdriverController.MaxTorqueNm:0.0} N·m). Shift + clic afloja.",
                Tool = ToolKind.Screwdriver,
                IsDone = c => c.WiredTerminals(aliases).All(TaskContext.TorqueOk) && c.WiredTerminals(aliases).Any(),
                AutoSolve = c => { foreach (var t in c.WiredTerminals(aliases).ToList()) t.SetTorque(1.6f); },
                Target = c =>
                {
                    var t = new StepTarget();
                    t.Terminals.AddRange(c.WiredTerminals(aliases).Where(x => !TaskContext.TorqueOk(x)));
                    if (t.Terminals.Count > 0)
                    {
                        // Zoom al próximo tornillo pendiente (de a uno, en orden de lectura); al ajustarlo pasa al siguiente.
                        var next = t.Terminals.OrderBy(x => Mathf.Round(x.transform.position.x * 20f))
                                              .ThenBy(x => x.transform.position.z).First();
                        t.Focus = next.transform.position;
                        t.FocusSpan = 0.3f;
                    }
                    return t;
                },
            };

        public static TaskStep Configure(string alias, string code, float value, float tolerance, string title, string explain, string hint = null) =>
            new TaskStep
            {
                Title = title,
                Phase = PhaseConfigure,
                Explain = explain,
                Hint = hint ?? "Con la Mano, hacé un clic corto (sin arrastrar) sobre la pieza para abrir su configuración.",
                Tool = ToolKind.Hand,
                IsDone = c => Mathf.Abs(c.Setting(alias, code) - value) <= tolerance,
                AutoSolve = c => c.Piece(alias)?.Settings?.Set(code, value),
                Target = c =>
                {
                    var p = c.Piece(alias);
                    return new StepTarget { Piece = p, Focus = p != null ? p.transform.position : (Vector3?)null, FocusSpan = 0.3f };
                },
            };

        public static TaskStep Energize(string title, string explain) =>
            new TaskStep
            {
                Title = title,
                Phase = PhaseTest,
                Explain = explain,
                Hint = "Hacé clic en la térmica general, al costado derecho del tablero. Con el tablero energizado no se pueden mover piezas ni cables: es como en la realidad.",
                Target = c => BreakerTarget(),
                IsDone = c => c.Energized,
                AutoSolve = c => c.Board.SetEnergized(true),
                Latch = true,
            };

        /// <summary>Acercar la cámara a la térmica general.</summary>
        public static StepTarget BreakerTarget() =>
            new StepTarget { Focus = MainBreaker.Instance != null ? MainBreaker.Instance.Bounds.center : (Vector3?)null, FocusSpan = 0.6f };

        public static TaskStep Do(string title, string explain, Func<TaskContext, bool> done, string hint = null,
            Func<TaskContext, StepTarget> target = null, bool latch = true, ToolKind? tool = null, Action<TaskContext> solve = null) =>
            new TaskStep { Title = title, Phase = PhaseTest, Explain = explain, Hint = hint, IsDone = done, Target = target, Latch = latch, Tool = tool, AutoSolve = solve };

        // ---------- Multímetro ----------

        private static Multimeter _meter;
        public static Multimeter Meter => _meter != null ? _meter : (_meter = UnityEngine.Object.FindFirstObjectByType<Multimeter>());

        /// <summary>
        /// Medir tensión entre dos bornes con el multímetro (herramienta 4). Se cumple cuando las puntas están en esos
        /// bornes (en cualquier orden) y la lectura da lo esperado (± tolerancia).
        /// </summary>
        public static TaskStep Measure(string a, string b, float volts, float tol, string title, string explain,
            string hint = null, Func<TaskContext, bool> also = null) =>
            new TaskStep
            {
                Title = title,
                Phase = PhaseTest,
                Explain = explain,
                Hint = hint ?? $"Elegí el multímetro (tecla 4), modo «V~ Tensión». Clic en {a} (punta roja) y en {b} (punta negra).",
                Tool = ToolKind.Multimeter,
                IsDone = c =>
                {
                    var m = Meter;
                    if (m == null || m.ClampMode || m.Red == null || m.Black == null) return false;
                    var ta = c.T(a); var tb = c.T(b);
                    bool on = (m.Red == ta && m.Black == tb) || (m.Red == tb && m.Black == ta);
                    return on && !float.IsNaN(m.Volts) && Mathf.Abs(m.Volts - volts) <= tol && (also == null || also(c));
                },
                Target = c =>
                {
                    var t = new StepTarget();
                    var ta = c.T(a); var tb = c.T(b);
                    if (ta != null) t.Terminals.Add(ta);
                    if (tb != null) t.Terminals.Add(tb);
                    if (ta != null && tb != null)
                    {
                        // De cerca el borne donde va la próxima punta: primero uno y, apoyada la roja, el otro
                        // (aunque esté lejos, como el neutro de la bornera de red).
                        var m = Meter;
                        Terminal next = ta;
                        if (m != null && m.Red != null && m.Black == null) next = m.Red == ta ? tb : m.Red == tb ? ta : tb;
                        t.Focus = next.transform.position;
                        t.FocusSpan = 0.3f;
                    }
                    return t;
                },
                Latch = true,
                AutoSolve = c => Meter?.Probe(c.T(a), c.T(b)),
            };

        /// <summary>Medir con la pinza la corriente de uno de los cables entre <paramref name="a"/> y <paramref name="b"/>.</summary>
        public static TaskStep ClampCurrent(string a, string b, float minAmps, string title, string explain, string hint = null) =>
            new TaskStep
            {
                Title = title,
                Phase = PhaseTest,
                Explain = explain,
                Hint = hint ?? $"Multímetro (tecla 4), modo «A Pinza», y clic sobre el cable {a} → {b}.",
                Tool = ToolKind.Multimeter,
                IsDone = c =>
                {
                    var m = Meter;
                    if (m == null || !m.ClampMode || m.Clamped == null) return false;
                    return m.Clamped == c.WireBetween(a, b) && m.Amps >= minAmps;
                },
                Target = c =>
                {
                    var t = new StepTarget();
                    var w = c.WireBetween(a, b);
                    if (w != null)
                    {
                        t.Terminals.Add(w.A);
                        t.Terminals.Add(w.B);
                        t.Focus = (w.A.transform.position + w.B.transform.position) * 0.5f;
                        t.FocusSpan = Mathf.Clamp(Vector3.Distance(w.A.transform.position, w.B.transform.position) * 2.2f, 0.3f, 2.2f);
                    }
                    return t;
                },
                Latch = true,
                AutoSolve = c => Meter?.Clamp(c.WireBetween(a, b)),
            };

        public static StepTarget PieceTarget(TaskContext c, string alias, float span = 0.3f)
        {
            var p = c.Piece(alias);
            return new StepTarget { Piece = p, Focus = p != null ? p.transform.position : (Vector3?)null, FocusSpan = span };
        }
    }
}
