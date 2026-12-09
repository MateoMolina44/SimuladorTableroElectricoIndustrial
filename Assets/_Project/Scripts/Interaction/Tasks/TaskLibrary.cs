using System.Collections.Generic;
using System.Linq;
using Tablero.Board;
using UnityEngine;
using static Tablero.Interaction.Tasks.Steps;
using R = Tablero.Board.ConductorRole;

namespace Tablero.Interaction.Tasks
{
    /// <summary>
    /// Todas las tareas del simulador. Cada una cuenta un problema real con sus datos y lo resuelve en pasos
    /// cortos que explican el porqué. Bornes fijos: XS1 (red L1 L2 L3 N PE) y XM1 (salida al motor U V W PE).
    /// </summary>
    public static class TaskLibrary
    {
        public const string SandboxId = "sandbox";

        private static List<TaskDefinition> _all;
        public static IReadOnlyList<TaskDefinition> All => _all ??= Build();

        public static TaskDefinition Find(string id) => All.FirstOrDefault(t => t.Id == id);

        // ---------- Conceptos compartidos ----------

        private static readonly (string, string) CBreaker = ("Termomagnético (Q)",
            "Interruptor que corta solo ante sobrecarga (parte térmica, lenta) o cortocircuito (parte magnética, instantánea).");
        private static readonly (string, string) CCurrents = ("Ib ≤ In ≤ Iz",
            "Ib: corriente que toma la carga. In: corriente nominal del interruptor. Iz: corriente que aguanta el cable. " +
            "El interruptor tiene que ser mayor que la carga y menor que lo que soporta el cable.");
        private static readonly (string, string) CColors = ("Colores de los conductores",
            "L1 marrón, L2 negro, L3 gris, neutro azul, tierra verde-amarillo, comando rojo. Así cualquiera puede leer el tablero.");
        private static readonly (string, string) CTorque = ("Torque de ajuste",
            "Un borne flojo tiene más resistencia de contacto: calienta y puede quemarse. Se ajusta entre 1,2 y 2,5 N·m.");
        private static readonly (string, string) CContactor = ("Contactor (KM)",
            "Interruptor que se cierra con un electroimán (bobina A1–A2). Permite prender y apagar un motor con pulsadores.");
        private static readonly (string, string) CSelfHold = ("Autorretención",
            "El contacto auxiliar 13–14 del contactor queda en paralelo con el pulsador de marcha: al soltarlo, la bobina " +
            "sigue alimentada por su propio contacto hasta que se pulsa parada.");
        private static readonly (string, string) CThermal = ("Relé térmico (F)",
            "Protege al motor de sobrecargas: si la corriente supera la ajustada por un tiempo, abre su contacto 95–96 y " +
            "corta la bobina del contactor. Se ajusta a la corriente de la chapa del motor.");
        private static readonly (string, string) CMotorIn = ("Corriente nominal del motor",
            "In = P / (√3 · 380 V · cos φ · η). Para un motor de 4 kW, cos φ 0,85 y rendimiento 0,9 da ≈ 7,9 A.");

        private const string PowerHint = "Los cables de potencia llevan la corriente del motor: van de 2,5 mm². " +
                                         "Cada fase conserva su color en todo el recorrido.";
        private const string ControlHint = "El comando lleva muy poca corriente (la bobina): alcanza con 1,5 mm² y se usa color rojo.";

        private static void Load(TaskContext c, double kw, double cosPhi = 0.85, double lengthM = 10, float sectionMm2 = 2.5f)
        {
            var p = c.Board.UserParameters;
            p.PowerKw = kw;
            p.PowerFactor = cosPhi;
            p.LengthM = lengthM;
            p.AmbientC = 30;
            c.Board.FeederSectionMm2 = sectionMm2;
        }

        private static List<TaskDefinition> Build()
        {
            var list = BuildTasks();
            foreach (var step in list.SelectMany(t => t.Steps))
            {
                if (step.AutoSolve == null && Solvers.TryGetValue(step.Title, out var solve)) step.AutoSolve = solve;
            }
            return list;
        }

        private static void Press(TaskContext c, string alias, bool pressed) { var p = c.Piece(alias); if (p != null) p.IsPressed = pressed; }
        private static void Lever(TaskContext c, string alias, bool on) => c.Piece(alias)?.SetOn(on);

        /// <summary>Acciones que resuelven los pasos de acción (para pruebas automáticas y demostración).</summary>
        private static readonly Dictionary<string, System.Action<TaskContext>> Solvers = new Dictionary<string, System.Action<TaskContext>>
        {
            ["Verificá que la máquina funcione"] = c => Lever(c, "Q1", true),
            ["Probá el diferencial con el botón TEST"] = c => c.Board.TestResidual(c.Piece("RCD")),
            ["Rearmá el diferencial"] = c => Lever(c, "RCD", true),
            ["Apretá MARCHA (S1)"] = c => Press(c, "S1", true),
            ["Soltá MARCHA: el motor sigue"] = c => Press(c, "S1", false),
            ["Apretá PARADA (S2)"] = c => Press(c, "S2", true),
            ["Arrancá el motor con MARCHA"] = c => { Press(c, "S2", false); Press(c, "S1", true); },
            ["Arrancá el motor"] = c => { Press(c, "S2", false); Press(c, "S1", true); },
            ["Simulá una sobrecarga: subí la carga a 3,5 kW"] = c => c.Board.UserParameters.PowerKw = 4.5,
            ["Volvé la carga a 2,2 kW y rearmá el guardamotor"] = c =>
            {
                c.Board.UserParameters.PowerKw = 2.2;
                Lever(c, "QM1", true);
                Press(c, "S1", true);
            },
            ["Arrancá de nuevo y simulá una sobrecarga"] = c =>
            {
                Press(c, "S2", false);
                Press(c, "S1", true);
                c.Board.UserParameters.PowerKw = 8;
            },
            ["Bajá la carga, esperá y rearmá el relé"] = c =>
            {
                c.Board.UserParameters.PowerKw = 4;
                c.Board.TryResetThermalRelay(c.Piece("F1"));
                Press(c, "S1", true);
            },
            ["Desenergizá antes de tocar los bornes"] = c => { Press(c, "S1", false); c.Board.SetEnergized(false); },
            ["Desenergizá"] = c => c.Board.SetEnergized(false),
            ["Arrancá y comprobá que no calienta"] = c => Press(c, "S1", true),
            ["Encontrá el cable con pelado largo y rehacelo"] = c =>
            {
                var w = c.WireBetween("Q1.4", "KM1.3");
                if (w != null) Object.DestroyImmediate(w.gameObject);
                c.Connect("Q1.4", "KM1.3", 2.5f, R.L2, StripLength.Correct, 0f);
            },
            ["Rearmá Q1 y energizá"] = c => { c.Board.SetEnergized(true); Lever(c, "Q1", true); },
            ["Girá el selector a «1»"] = c => Lever(c, "S3", true),
            ["Girá el selector a «0» y mirá cómo frena"] = c => Lever(c, "S3", false),
        };

        private static List<TaskDefinition> BuildTasks() => new List<TaskDefinition>
        {
            ProtectLoad(),
            ResidualProtection(),
            DirectOnLine(),
            MotorProtector(),
            ThermalRelaySetting(),
            HotSpot(),
            ShortCircuit(),
            FrequencyDrive(),
        };

        // ======================= BÁSICO =======================

        private static TaskDefinition ProtectLoad() => new TaskDefinition
        {
            Id = "b1-proteger-carga",
            Load = LoadKind.Grinder,
            Title = "Proteger una máquina trifásica",
            Difficulty = Difficulty.Basico,
            Summary = "Elegir y conectar un termomagnético para una amoladora de 3 kW.",
            Problem = "Un taller instaló una amoladora de banco trifásica y necesita alimentarla desde el tablero.\n\n" +
                      "Datos de la máquina: 3 kW · 380 V · cos φ 0,85. Está a 10 m del tablero.\n\n" +
                      "Tu trabajo: colocar un interruptor termomagnético que la proteja, cablear la entrada desde la red (XS1) " +
                      "y la salida hacia la máquina (XM1), con su tierra, y probar que funcione.",
            Concepts = { CBreaker, CCurrents, CColors, CTorque },
            Parts = { ("mcb-3p-c10", 1) },
            Setup = c => Load(c, 3),
            Steps =
            {
                Place("Q1", "mcb-3p-c10", 0, "Colocá el termomagnético 3P C10",
                    "La máquina toma Ib ≈ 6 A. Elegimos un interruptor de In = 10 A: es mayor que 6 A (no corta en uso normal) " +
                    "y menor que los 21 A que aguanta un cable de 2,5 mm². Va en el riel superior, primero en el recorrido."),
                Wires("Conectá la red a la entrada de Q1",
                    "La energía entra por arriba del interruptor (bornes 1, 3 y 5) desde la bornera de red XS1.",
                    PowerHint,
                    ("XS1.L1", "Q1.1", 2.5f, R.L1), ("XS1.L2", "Q1.3", 2.5f, R.L2), ("XS1.L3", "Q1.5", 2.5f, R.L3)),
                Wires("Conectá la salida de Q1 a la máquina",
                    "Sale por abajo (2, 4 y 6) hacia la bornera de salida XM1 (U, V, W), donde se conecta el cable de la máquina.",
                    PowerHint,
                    ("Q1.2", "XM1.U", 2.5f, R.L1), ("Q1.4", "XM1.V", 2.5f, R.L2), ("Q1.6", "XM1.W", 2.5f, R.L3)),
                Wires("Conectá la tierra de protección",
                    "La tierra (PE) une la carcasa metálica de la máquina con la tierra de la instalación: si una fase toca " +
                    "la carcasa, la corriente se va por ahí y no por la persona.",
                    "El PE va directo de XS1.PE a XM1.PE, verde-amarillo, misma sección que las fases.",
                    ("XS1.PE", "XM1.PE", 2.5f, R.ProtectiveEarth)),
                Tighten("Ajustá todos los bornes",
                    "Cada tornillo tiene que quedar entre 1,2 y 2,5 N·m. Uno flojo calienta; uno pasado daña el borne.",
                    "Q1", "XS1", "XM1"),
                Energize("Energizá el tablero",
                    "Con todo conectado y ajustado, damos tensión. Si algo estuviera mal (dos fases juntas, por ejemplo) " +
                    "el termomagnético cortaría."),
                Do("Verificá que la máquina funcione",
                    "Mirá las lecturas: la corriente tiene que ser ≈ 6 A y la caída de tensión menor a 5 %. " +
                    "El motor de la mesa gira.",
                    c => c.HeldFor("run", c.MotorRunning, 3f),
                    "Si no gira, revisá que la palanca de Q1 esté arriba (clic sobre Q1 con el tablero energizado)."),
                Measure("Q1.2", "Q1.4", 380f, 10f, "Medí la tensión a la salida de Q1",
                    "Un electricista siempre comprueba con el multímetro. Entre dos fases (L1 y L2) tiene que haber 380 V: " +
                    "es la tensión de línea de la red trifásica."),
                Measure("Q1.2", "XS1.N", 220f, 10f, "Medí entre una fase y el neutro",
                    "Entre una fase y el neutro hay 220 V (tensión de fase). Es 380 / √3: con esto se alimentan los comandos " +
                    "y los tomacorrientes."),
            },
        };

        private static TaskDefinition ResidualProtection() => new TaskDefinition
        {
            Id = "b2-diferencial",
            Load = LoadKind.Grinder,
            Title = "Proteger a las personas con un diferencial",
            Difficulty = Difficulty.Basico,
            Summary = "Agregar un interruptor diferencial antes del termomagnético y probarlo.",
            Problem = "La misma amoladora se usa en un lugar húmedo. El termomagnético protege los cables, pero no a las " +
                      "personas: una fuga de 50 mA a través del cuerpo ya es peligrosa y no lo hace disparar.\n\n" +
                      "Tu trabajo: colocar un diferencial de 30 mA antes del termomagnético, cablearlo (con neutro) y " +
                      "comprobar que funciona con su botón de prueba.",
            Concepts =
            {
                ("Diferencial (RCD)", "Compara la corriente que entra con la que vuelve. Si falta más de 30 mA, se está " +
                                      "yendo a tierra (quizás por una persona) y corta en menos de 0,3 s."),
                ("Neutro en el diferencial", "El diferencial mide todos los conductores activos, incluido el neutro: por eso es de 4 polos."),
                CColors, CTorque,
            },
            Parts = { ("rcd-4p-40", 1), ("mcb-3p-c10", 1) },
            Setup = c => Load(c, 3),
            Steps =
            {
                Place("RCD", "rcd-4p-40", 0, "Colocá el diferencial 4P 30 mA",
                    "Va primero: así protege todo lo que está después. Es de 4 polos porque mide las 3 fases y el neutro."),
                Place("Q1", "mcb-3p-c10", 0, "Colocá el termomagnético 3P C10 a su derecha",
                    "El termomagnético protege el cable y la máquina contra sobrecarga y cortocircuito (In = 10 A para Ib ≈ 6 A)."),
                Wires("Conectá la red al diferencial",
                    "Entran las 3 fases y el neutro por arriba del diferencial.",
                    PowerHint,
                    ("XS1.L1", "RCD.1", 2.5f, R.L1), ("XS1.L2", "RCD.3", 2.5f, R.L2), ("XS1.L3", "RCD.5", 2.5f, R.L3),
                    ("XS1.N", "RCD.N", 2.5f, R.Neutral)),
                Wires("Conectá el diferencial al termomagnético",
                    "Las salidas del diferencial (2, 4, 6) alimentan las entradas del termomagnético (1, 3, 5).",
                    PowerHint,
                    ("RCD.2", "Q1.1", 2.5f, R.L1), ("RCD.4", "Q1.3", 2.5f, R.L2), ("RCD.6", "Q1.5", 2.5f, R.L3)),
                Wires("Conectá la salida a la máquina y la tierra",
                    "Igual que en la tarea anterior: Q1 hacia XM1 y la tierra directa de XS1 a XM1.",
                    PowerHint,
                    ("Q1.2", "XM1.U", 2.5f, R.L1), ("Q1.4", "XM1.V", 2.5f, R.L2), ("Q1.6", "XM1.W", 2.5f, R.L3),
                    ("XS1.PE", "XM1.PE", 2.5f, R.ProtectiveEarth)),
                Tighten("Ajustá todos los bornes", "Entre 1,2 y 2,5 N·m cada uno.", "RCD", "Q1", "XS1", "XM1"),
                Energize("Energizá el tablero", "Damos tensión: la máquina tiene que arrancar."),
                Do("Probá el diferencial con el botón TEST",
                    "El botón de prueba simula una fuga a tierra. Si el diferencial está bien, corta enseguida. " +
                    "Hay que probarlo una vez por mes.",
                    c => c.Piece("RCD") != null && !c.Piece("RCD").IsOn,
                    "Clic corto sobre el diferencial → botón «TEST».",
                    c => PieceTarget(c, "RCD")),
                Do("Rearmá el diferencial",
                    "Después de un disparo se vuelve a subir la palanca. En la realidad, antes hay que buscar la causa de la fuga.",
                    c => c.Piece("RCD") != null && c.Piece("RCD").IsOn && c.HeldFor("rearm", c.MotorRunning, 1f),
                    "Con el tablero energizado, hacé clic sobre la palanca del diferencial.",
                    c => PieceTarget(c, "RCD")),
            },
        };

        private static TaskDefinition DirectOnLine() => new TaskDefinition
        {
            Id = "b3-arranque-directo",
            Load = LoadKind.Pump,
            Title = "Arranque de motor con pulsadores",
            Difficulty = Difficulty.Basico,
            Summary = "Contactor con marcha, parada, autorretención y luz piloto.",
            Problem = "Una bomba de agua de 4 kW se tiene que poder prender y apagar desde el tablero con dos pulsadores, " +
                      "y una luz verde tiene que indicar que está funcionando.\n\n" +
                      "Datos del motor: 4 kW · 380 V · cos φ 0,85 · In ≈ 7,9 A.\n\n" +
                      "Tu trabajo: armar el circuito de potencia (termomagnético + contactor) y el de comando " +
                      "(termomagnético de comando, pulsadores, autorretención y piloto).",
            Concepts = { CContactor, CSelfHold, ("Potencia y comando",
                "Potencia: los cables gruesos que alimentan el motor. Comando: los finos que manejan la bobina del contactor. " +
                "Tienen su propia protección (Q2)."), CMotorIn, CColors },
            Parts = { ("mcb-3p-c16", 1), ("mcb-1p-c10", 1), ("km-9", 1), ("s-stop", 1), ("s-start", 1), ("h-green", 1) },
            Setup = c => Load(c, 4),
            Steps = DolSteps(withRelay: false),
        };

        private static List<TaskStep> DolSteps(bool withRelay)
        {
            var steps = new List<TaskStep>
            {
                Place("Q1", "mcb-3p-c16", 0, "Colocá el termomagnético de potencia 3P C16",
                    "Protege el circuito del motor. Con In ≈ 7,9 A elegimos 16 A: los motores toman mucha corriente al " +
                    "arrancar y un interruptor muy justo cortaría en cada arranque."),
                Place("Q2", "mcb-1p-c10", 0, "Colocá el termomagnético de comando 1P C10",
                    "El circuito de comando (bobina, pulsadores, piloto) tiene su propia protección más chica."),
                Place("KM1", "km-9", 1, "Colocá el contactor en el riel inferior",
                    "El contactor KM1 es el que realmente prende y apaga el motor. Uno de 9 A alcanza para 4 kW."),
            };
            if (withRelay)
            {
                steps.Add(Place("F1", "f-7-10", 1, "Colocá el relé térmico a la derecha del contactor",
                    "Se ubica justo debajo del contactor en el recorrido de potencia: mide la corriente del motor."));
            }
            steps.Add(Place("S2", "s-stop", 1, "Colocá el pulsador de parada (rojo, NC)",
                "Normal cerrado (11–12): deja pasar corriente hasta que lo apretás. Así, si se corta un cable, el motor se detiene: es lo seguro."));
            steps.Add(Place("S1", "s-start", 1, "Colocá el pulsador de marcha (verde, NA)",
                "Normal abierto (13–14): solo deja pasar corriente mientras lo apretás."));
            steps.Add(Place("H1", "h-green", 1, "Colocá la luz piloto verde", "Indica que el motor está en marcha."));

            steps.Add(Wires("Potencia: red → Q1", "Las tres fases de la red entran por arriba de Q1.", PowerHint,
                ("XS1.L1", "Q1.1", 2.5f, R.L1), ("XS1.L2", "Q1.3", 2.5f, R.L2), ("XS1.L3", "Q1.5", 2.5f, R.L3)));
            steps.Add(Wires("Potencia: Q1 → contactor", "De la salida de Q1 a la entrada de los contactos principales de KM1 (1, 3, 5).", PowerHint,
                ("Q1.2", "KM1.1", 2.5f, R.L1), ("Q1.4", "KM1.3", 2.5f, R.L2), ("Q1.6", "KM1.5", 2.5f, R.L3)));
            if (withRelay)
            {
                steps.Add(Wires("Potencia: contactor → relé térmico", "KM1 (2, 4, 6) alimenta al relé F1 (1, 3, 5).", PowerHint,
                    ("KM1.2", "F1.1", 2.5f, R.L1), ("KM1.4", "F1.3", 2.5f, R.L2), ("KM1.6", "F1.5", 2.5f, R.L3)));
                steps.Add(Wires("Potencia: relé térmico → motor", "F1 (2, 4, 6) va a la bornera del motor XM1.", PowerHint,
                    ("F1.2", "XM1.U", 2.5f, R.L1), ("F1.4", "XM1.V", 2.5f, R.L2), ("F1.6", "XM1.W", 2.5f, R.L3)));
            }
            else
            {
                steps.Add(Wires("Potencia: contactor → motor", "La salida de KM1 (2, 4, 6) va a la bornera del motor XM1.", PowerHint,
                    ("KM1.2", "XM1.U", 2.5f, R.L1), ("KM1.4", "XM1.V", 2.5f, R.L2), ("KM1.6", "XM1.W", 2.5f, R.L3)));
            }
            steps.Add(Wires("Tierra del motor", "Carcasa del motor a tierra.", null, ("XS1.PE", "XM1.PE", 2.5f, R.ProtectiveEarth)));

            steps.Add(Wires("Comando: alimentación desde Q1 a Q2",
                "El comando toma una fase (L1) después de Q1 y la protege con Q2.", ControlHint,
                ("Q1.2", "Q2.1", 1.5f, R.Control)));
            if (withRelay)
            {
                steps.Add(Wires("Comando: Q2 → contacto del relé → parada",
                    "El contacto 95–96 del relé térmico va en serie: si el motor se sobrecarga, se abre y corta la bobina.",
                    ControlHint, ("Q2.2", "F1.95", 1.5f, R.Control), ("F1.96", "S2.11", 1.5f, R.Control)));
            }
            else
            {
                steps.Add(Wires("Comando: Q2 → pulsador de parada",
                    "La fase de comando pasa primero por la parada: así siempre se puede cortar.", ControlHint,
                    ("Q2.2", "S2.11", 1.5f, R.Control)));
            }
            steps.Add(Wires("Comando: parada → marcha → bobina",
                "Al apretar marcha, la fase llega a la bobina A1 y el contactor cierra.", ControlHint,
                ("S2.12", "S1.13", 1.5f, R.Control), ("S1.14", "KM1.A1", 1.5f, R.Control)));
            steps.Add(Wires("Comando: autorretención 13–14",
                "El contacto auxiliar 13–14 del contactor va en paralelo con el pulsador de marcha. " +
                "Cuando KM1 cierra, este contacto también cierra y mantiene la bobina alimentada al soltar marcha.",
                ControlHint, ("S2.12", "KM1.13", 1.5f, R.Control), ("KM1.14", "KM1.A1", 1.5f, R.Control)));
            steps.Add(Wires("Comando: retorno por neutro y luz piloto",
                "La bobina cierra el circuito por el neutro (A2 → N). La luz piloto va en paralelo con la bobina: " +
                "prende cuando la bobina tiene tensión.",
                "El neutro es azul. La piloto toma desde KM1.14 (que tiene tensión con el contactor cerrado) y vuelve a A2.",
                ("KM1.A2", "XS1.N", 1.5f, R.Neutral), ("KM1.14", "H1.X1", 1.5f, R.Control), ("H1.X2", "KM1.A2", 1.5f, R.Neutral)));

            var all = withRelay ? new[] { "Q1", "Q2", "KM1", "F1", "S1", "S2", "H1", "XS1", "XM1" } : new[] { "Q1", "Q2", "KM1", "S1", "S2", "H1", "XS1", "XM1" };
            steps.Add(Tighten("Ajustá todos los bornes", "Potencia y comando: todos entre 1,2 y 2,5 N·m.", all));
            if (withRelay)
            {
                steps.Add(Configure("F1", "Ir", 7.9f, 0.3f, "Ajustá el relé térmico a 7,9 A",
                    "El relé tiene que actuar si el motor toma más de lo normal. Se ajusta a la corriente de la chapa: 7,9 A."));
            }
            steps.Add(Energize("Energizá el tablero", "El motor todavía no arranca: falta la orden de marcha."));
            steps.Add(Do("Apretá MARCHA (S1)",
                "Clic sostenido sobre el pulsador verde: la bobina se energiza, el contactor cierra y el motor arranca.",
                c => c.MotorRunning, "Con el tablero energizado, mantené el clic sobre el pulsador verde.",
                c => PieceTarget(c, "S1")));
            steps.Add(Do("Soltá MARCHA: el motor sigue",
                "Gracias a la autorretención el motor sigue en marcha sin apretar nada. La luz verde está prendida.",
                c => c.Piece("S1") != null && !c.Piece("S1").IsPressed && c.HeldFor("hold", c.MotorRunning, 2f)));
            steps.Add(ClampCurrent("Q1.2", "KM1.1", 3f, "Medí la corriente del motor con la pinza",
                "La pinza amperométrica abraza un cable y mide la corriente sin cortarlo. En una fase del motor tiene que " +
                "marcar cerca de la corriente nominal (≈ 7,9 A). Si marcara mucho más, el motor está sobrecargado."));
            steps.Add(Do("Apretá PARADA (S2)",
                "El pulsador rojo abre el circuito de la bobina: el contactor suelta y el motor se detiene.",
                c => !c.MotorRunning && c.Energized, "Clic sobre el pulsador rojo.", c => PieceTarget(c, "S2")));
            return steps;
        }

        // ======================= INTERMEDIO =======================

        private static TaskDefinition MotorProtector() => new TaskDefinition
        {
            Id = "i1-guardamotor",
            Title = "Proteger un motor con guardamotor",
            Difficulty = Difficulty.Intermedio,
            Summary = "Reemplazar termomagnético + relé por un guardamotor ajustado al motor.",
            Problem = "Un ventilador de 2,2 kW ya tiene armado su comando (contactor y pulsadores). Falta la potencia.\n\n" +
                      "Datos de la chapa: 2,2 kW · 380 V · cos φ 0,85 · In = 4,4 A.\n\n" +
                      "En vez de termomagnético + relé térmico vamos a usar un guardamotor: un solo aparato que protege " +
                      "contra cortocircuito y sobrecarga, con la corriente ajustable.",
            Concepts =
            {
                ("Guardamotor (QM)", "Combina la protección magnética (cortocircuito) con una térmica ajustable (sobrecarga). " +
                                     "Se ajusta a la In del motor."),
                ("Rango de ajuste", "El guardamotor se elige para que la In del motor quede dentro de su rango: 4,4 A entra en 4–6,3 A."),
                CMotorIn,
            },
            Parts = { ("qm-4-6.3", 1) },
            Setup = c =>
            {
                Load(c, 2.2);
                c.Place("Q2", "mcb-1p-c10", 0);
                c.Place("KM1", "km-9", 1);
                c.Place("S2", "s-stop", 1);
                c.Place("S1", "s-start", 1);
                c.Connect("Q2.2", "S2.11", 1.5f, R.Control);
                c.Connect("S2.12", "S1.13", 1.5f, R.Control);
                c.Connect("S1.14", "KM1.A1", 1.5f, R.Control);
                c.Connect("S2.12", "KM1.13", 1.5f, R.Control);
                c.Connect("KM1.14", "KM1.A1", 1.5f, R.Control);
                c.Connect("KM1.A2", "XS1.N", 1.5f, R.Neutral);
            },
            Steps =
            {
                Place("QM1", "qm-4-6.3", 0, "Colocá el guardamotor 4–6,3 A",
                    "El motor tiene In = 4,4 A: elegimos el guardamotor cuyo rango (4 a 6,3 A) la contiene."),
                Wires("Red → guardamotor", "Las tres fases entran por arriba del guardamotor.", PowerHint,
                    ("XS1.L1", "QM1.1", 2.5f, R.L1), ("XS1.L2", "QM1.3", 2.5f, R.L2), ("XS1.L3", "QM1.5", 2.5f, R.L3)),
                Wires("Guardamotor → contactor → motor", "QM1 alimenta a KM1, y KM1 al motor.", PowerHint,
                    ("QM1.2", "KM1.1", 2.5f, R.L1), ("QM1.4", "KM1.3", 2.5f, R.L2), ("QM1.6", "KM1.5", 2.5f, R.L3),
                    ("KM1.2", "XM1.U", 2.5f, R.L1), ("KM1.4", "XM1.V", 2.5f, R.L2), ("KM1.6", "XM1.W", 2.5f, R.L3),
                    ("XS1.PE", "XM1.PE", 2.5f, R.ProtectiveEarth)),
                Wires("Alimentá el comando desde el guardamotor",
                    "El comando ya está armado; solo falta darle fase: de la salida de QM1 a la entrada de Q2.",
                    ControlHint, ("QM1.2", "Q2.1", 1.5f, R.Control)),
                Tighten("Ajustá los bornes de potencia", "Entre 1,2 y 2,5 N·m.", "QM1", "KM1", "XS1", "XM1", "Q2"),
                Configure("QM1", "Ir", 4.4f, 0.2f, "Ajustá el guardamotor a 4,4 A",
                    "Viene ajustado al máximo (6,3 A): así un motor de 4,4 A podría sobrecargarse un 40 % sin que corte. " +
                    "Lo bajamos a la corriente de la chapa."),
                Energize("Energizá el tablero", "Damos tensión al tablero."),
                Do("Arrancá el motor con MARCHA", "Clic sostenido en el pulsador verde y soltá: queda en marcha por la autorretención.",
                    c => c.HeldFor("run", c.MotorRunning, 2f), null, c => PieceTarget(c, "S1")),
                Do("Simulá una sobrecarga: subí la carga a 3,5 kW",
                    "Imaginá que se traba el ventilador. En el panel de Parámetros subí «Potencia de la carga» a 3,5 kW y " +
                    "esperá: el guardamotor tiene que cortar solo en unos segundos.",
                    c => c.Piece("QM1") != null && !c.Piece("QM1").IsOn,
                    "El panel de Parámetros se abre con el botón «Parámetros» de la columna de la derecha. Para que pase más rápido, " +
                    "podés subir la carga todavía más."),
                Do("Volvé la carga a 2,2 kW y rearmá el guardamotor",
                    "Antes de rearmar siempre hay que resolver la causa. Bajá la potencia a 2,2 kW, subí la palanca de QM1 y " +
                    "volvé a arrancar.",
                    c => c.Board.UserParameters.PowerKw <= 2.3 && c.HeldFor("rerun", c.MotorRunning, 2f),
                    null, c => PieceTarget(c, "QM1")),
            },
        };

        private static TaskDefinition ThermalRelaySetting() => new TaskDefinition
        {
            Id = "i2-rele-termico",
            Load = LoadKind.Pump,
            Title = "Arranque con relé térmico",
            Difficulty = Difficulty.Intermedio,
            Summary = "Arranque directo completo con relé térmico ajustado y prueba de sobrecarga.",
            Problem = "La bomba de 4 kW de la tarea básica se quemó porque se trabó y nada la protegió: el termomagnético " +
                      "de 16 A no corta con 12 A.\n\n" +
                      "Datos del motor: 4 kW · 380 V · In = 7,9 A.\n\n" +
                      "Tu trabajo: armar el arranque directo completo con relé térmico, ajustarlo a la chapa del motor y " +
                      "comprobar que corta ante una sobrecarga.",
            Concepts = { CThermal, CContactor, CSelfHold, CMotorIn },
            Parts = { ("mcb-3p-c16", 1), ("mcb-1p-c10", 1), ("km-9", 1), ("f-7-10", 1), ("s-stop", 1), ("s-start", 1), ("h-green", 1) },
            Setup = c => Load(c, 4),
            Steps = DolSteps(withRelay: true).Concat(new[]
            {
                Do("Arrancá de nuevo y simulá una sobrecarga",
                    "Apretá marcha y después, en Parámetros, subí la carga a 6 kW (la bomba trabada). El relé térmico " +
                    "tiene que abrir 95–96, el contactor suelta y el motor para.",
                    c => c.Piece("F1") != null && c.Piece("F1").IsTripped,
                    "Mientras más alta la sobrecarga, más rápido corta el relé (curva de tiempo inverso)."),
                Do("Bajá la carga, esperá y rearmá el relé",
                    "El relé tiene que enfriarse antes de poder rearmarlo. Bajá la carga a 4 kW, hacé clic en F1 → «Rearmar» y " +
                    "volvé a arrancar.",
                    c => c.Piece("F1") != null && !c.Piece("F1").IsTripped && c.Board.UserParameters.PowerKw <= 4.1
                         && c.HeldFor("rerun", c.MotorRunning, 2f),
                    null, c => PieceTarget(c, "F1")),
            }).ToList(),
        };

        private static void PrebuiltDol(TaskContext c, bool loose = false, bool longStrip = false)
        {
            c.Place("Q1", "mcb-3p-c16", 0);
            c.Place("Q2", "mcb-1p-c10", 0);
            c.Place("KM1", "km-9", 1);
            c.Place("F1", "f-7-10", 1);
            c.Place("S2", "s-stop", 1);
            c.Place("S1", "s-start", 1);
            c.Place("H1", "h-green", 1);
            c.Connect("XS1.L1", "Q1.1", 2.5f, R.L1);
            c.Connect("XS1.L2", "Q1.3", 2.5f, R.L2);
            c.Connect("XS1.L3", "Q1.5", 2.5f, R.L3);
            c.Connect("Q1.2", "KM1.1", 2.5f, R.L1);
            c.Connect("Q1.4", "KM1.3", 2.5f, R.L2, longStrip ? StripLength.Long : StripLength.Correct);
            c.Connect("Q1.6", "KM1.5", 2.5f, R.L3);
            c.Connect("KM1.2", "F1.1", 2.5f, R.L1);
            c.Connect("KM1.4", "F1.3", 2.5f, R.L2);
            c.Connect("KM1.6", "F1.5", 2.5f, R.L3);
            c.Connect("F1.2", "XM1.U", 2.5f, R.L1);
            c.Connect("F1.4", "XM1.V", 2.5f, R.L2);
            c.Connect("F1.6", "XM1.W", 2.5f, R.L3);
            c.Connect("XS1.PE", "XM1.PE", 2.5f, R.ProtectiveEarth);
            c.Connect("Q1.2", "Q2.1", 1.5f, R.Control);
            c.Connect("Q2.2", "F1.95", 1.5f, R.Control);
            c.Connect("F1.96", "S2.11", 1.5f, R.Control);
            c.Connect("S2.12", "S1.13", 1.5f, R.Control);
            c.Connect("S1.14", "KM1.A1", 1.5f, R.Control);
            c.Connect("S2.12", "KM1.13", 1.5f, R.Control);
            c.Connect("KM1.14", "KM1.A1", 1.5f, R.Control);
            c.Connect("KM1.A2", "XS1.N", 1.5f, R.Neutral);
            c.Connect("KM1.14", "H1.X1", 1.5f, R.Control);
            c.Connect("H1.X2", "KM1.A2", 1.5f, R.Neutral);
            c.Piece("F1")?.Settings?.Set("Ir", 8f);
            if (loose) c.T("KM1.3")?.SetTorque(0.3f);
        }

        private static TaskDefinition HotSpot() => new TaskDefinition
        {
            Id = "i3-punto-caliente",
            Load = LoadKind.Pump,
            Title = "Encontrar un borne flojo",
            Difficulty = Difficulty.Intermedio,
            Summary = "Diagnosticar un punto caliente con las temperaturas y el destornillador.",
            Problem = "El tablero de la bomba anda, pero el operario siente olor a plástico caliente. No dispara ninguna protección.\n\n" +
                      "Sospecha: un borne quedó mal ajustado. Un mal contacto tiene resistencia: con 8 A circulando " +
                      "disipa calor justo en ese punto, aunque la corriente sea normal.\n\n" +
                      "Tu trabajo: encontrar el borne, ajustarlo y comprobar que la temperatura baja.",
            Concepts = { CTorque, ("Punto caliente", "P = I² · R: con la misma corriente, un contacto con más resistencia " +
                                                    "genera más calor. Las protecciones no lo detectan porque la corriente es normal.") },
            Setup = c => { Load(c, 4); PrebuiltDol(c, loose: true); },
            Steps =
            {
                Energize("Energizá el tablero", "Primero vemos el problema en funcionamiento.").In("Reproducí la falla"),
                Do("Arrancá el motor", "Marcha (S1). Dejalo funcionando.", c => c.MotorRunning, null, c => PieceTarget(c, "S1")).In("Reproducí la falla"),
                Do("Observá la temperatura de los bornes",
                    "En las lecturas, «T borne máx» empieza a subir mucho más que la del cable. Los cables que salen de un " +
                    "borne caliente cambian de color. Esperá a que pase los 65 °C.",
                    c => c.Board.Result.HottestTerminalTempC > 65,
                    "Podés seguir usando el tablero mientras tanto; tarda un poco, como en la realidad.").In("Reproducí la falla"),
                Do("Desenergizá antes de tocar los bornes",
                    "Nunca se ajusta un borne con tensión. Cortá bajando la térmica general, al costado del tablero.",
                    c => !c.Energized, null, c => BreakerTarget()).In("Trabajá sin tensión"),
                Measure("KM1.1", "KM1.3", 0f, 1f, "Comprobá que no haya tensión",
                    "Antes de tocar un borne se mide: entre L1 y L2 del contactor tiene que dar 0 V. Recién ahí es seguro " +
                    "trabajar. (Es la regla de oro: cortar, verificar ausencia de tensión y recién después tocar.)",
                    also: c => !c.Energized).In("Trabajá sin tensión"),
                Tighten("Encontrá y ajustá el borne flojo",
                    "Con el destornillador pasá por los bornes del contactor: el que está flojo aparece en naranja. " +
                    "Ajustalo hasta que quede verde.", "KM1").In("Repará la falla"),
                Energize("Volvé a energizar", "Probamos la reparación.").In("Comprobá la reparación"),
                Do("Arrancá y comprobá que no calienta",
                    "Con el borne bien ajustado, la temperatura de los bornes queda cerca de la del cable.",
                    c => c.HeldFor("cool", c.MotorRunning && c.Board.Result.HottestTerminalTempC < 60, 5f),
                    null, c => PieceTarget(c, "S1")).In("Comprobá la reparación"),
            },
        };

        private static TaskDefinition ShortCircuit() => new TaskDefinition
        {
            Id = "i4-cortocircuito",
            Load = LoadKind.Pump,
            Title = "Un cortocircuito al energizar",
            Difficulty = Difficulty.Intermedio,
            Summary = "Diagnosticar un disparo magnético y rehacer un cable mal pelado.",
            Problem = "Un compañero armó el tablero, pero cada vez que lo energiza el termomagnético salta al instante " +
                      "(sin dar tiempo a nada).\n\n" +
                      "Un disparo instantáneo es la parte magnética: hay un cortocircuito. Tu trabajo: provocarlo de " +
                      "forma segura, encontrar la causa y repararla.",
            Concepts =
            {
                ("Disparo magnético", "Ante una corriente muy grande (5 a 10 veces In en curva C) el electroimán del " +
                                      "interruptor abre en milisegundos. Es la protección contra cortocircuitos."),
                ("Pelado del cable", "Se pela lo justo para que todo el cobre quede dentro del borne (≈ 10 mm). Si sobra, " +
                                     "el cobre desnudo puede tocar el borne de al lado."),
            },
            Setup = c => { Load(c, 4); PrebuiltDol(c, longStrip: true); },
            Steps =
            {
                Energize("Energizá el tablero", "Vamos a ver el problema. Mirá el termomagnético Q1.").In("Reproducí la falla"),
                Do("Observá el disparo de Q1",
                    "Q1 cortó instantáneamente: disparo MAGNÉTICO. Eso significa cortocircuito: dos fases se tocan.",
                    c => c.Piece("Q1") != null && !c.Piece("Q1").IsOn).In("Reproducí la falla"),
                Do("Desenergizá", "Antes de revisar cables, siempre sin tensión: bajá la térmica general.", c => !c.Energized, null, c => BreakerTarget()).In("Repará la falla"),
                Do("Encontrá el cable con pelado largo y rehacelo",
                    "Revisá las salidas de Q1: un cable tiene demasiado cobre a la vista y toca la fase vecina. " +
                    "Con la herramienta Cable, apuntá al cable y apretá Supr para quitarlo; después hacelo de nuevo " +
                    "(al reconectarlo queda con el pelado correcto).",
                    c => WireOk(c, "Q1.4", "KM1.3", 2.5f, R.L2) && WireOk(c, "Q1.2", "KM1.1", 2.5f, R.L1)
                         && WireOk(c, "Q1.6", "KM1.5", 2.5f, R.L3),
                    "El cable problemático es el de L2 (negro) que sale de Q1.4 hacia el contactor.",
                    c => { var t = new StepTarget(); var x = c.T("Q1.4"); if (x != null) { t.Terminals.Add(x); t.Focus = x.transform.position; } return t; },
                    latch: false, tool: ToolKind.Wire).In("Repará la falla"),
                Tighten("Ajustá el borne del cable nuevo", "El cable nuevo queda sin ajustar.", "Q1", "KM1").In("Repará la falla"),
                Do("Rearmá Q1 y energizá",
                    "Subí la palanca de Q1 y energizá: esta vez no tiene que disparar.",
                    c => c.HeldFor("ok", c.Energized && c.Piece("Q1") != null && c.Piece("Q1").IsOn, 2f),
                    "Con el tablero desenergizado no se puede operar la palanca: energizá y después hacé clic en Q1.",
                    c => PieceTarget(c, "Q1")).In("Comprobá la reparación"),
            },
        };

        // ======================= AVANZADO =======================

        private static TaskDefinition FrequencyDrive() => new TaskDefinition
        {
            Id = "a1-variador",
            Load = LoadKind.Conveyor,
            Title = "Cinta transportadora con variador",
            Difficulty = Difficulty.Avanzado,
            Summary = "Cablear y parametrizar un variador de frecuencia para velocidad y rampas.",
            Problem = "Una cinta transportadora tiene que andar más despacio que la velocidad nominal del motor y arrancar " +
                      "suave para que no se caigan las cajas.\n\n" +
                      "Chapa del motor: 2,2 kW · 380 V (estrella) · 4,4 A · 50 Hz · 1430 rpm.\n\n" +
                      "Pedido: la cinta debe ir a 40 Hz, acelerar en 5 s y frenar en 5 s, y se prende con un selector del " +
                      "frente del tablero.\n\n" +
                      "Tu trabajo: cablear el variador, cargar sus parámetros con los datos de la chapa y del pedido, y ponerlo en marcha.",
            Concepts =
            {
                ("Variador de frecuencia (U)", "Convierte la red de 50 Hz en una tensión de frecuencia variable. La velocidad " +
                                               "del motor es proporcional a la frecuencia: 40 Hz = 80 % de la velocidad."),
                ("Parámetros", "El variador se configura con códigos (P01, P02…). Primero los datos del motor (de la chapa), " +
                               "después cómo se comanda y cómo tiene que andar."),
                ("Rampas", "Tiempo para acelerar y frenar. Rampas suaves cuidan la mecánica y evitan picos de corriente."),
                ("Comando por borneras", "Con P10 = 1, el variador arranca cuando se cierra un contacto entre DI1 y COM " +
                                         "(acá, un selector)."),
            },
            Parts = { ("mcb-3p-c10", 1), ("vfd-2k2", 1), ("s-sel", 1) },
            Setup = c => Load(c, 2.2),
            Steps =
            {
                Place("Q1", "mcb-3p-c10", 0, "Colocá el termomagnético 3P C10",
                    "Protege la entrada del variador. El variador toma ≈ 4 A de la red; C10 es lo que pide su manual."),
                Place("U1", "vfd-2k2", 0, "Colocá el variador de 2,2 kW",
                    "Se elige por la potencia y la corriente del motor: 2,2 kW y 5,5 A ≥ 4,4 A."),
                Place("S3", "s-sel", 1, "Colocá el selector 0-1 en el riel inferior",
                    "Va a dar la orden de marcha: en «1» cierra su contacto, que conectaremos entre DI1 y COM."),
                Wires("Red → Q1 → entrada del variador",
                    "La red entra a Q1 y de ahí a L1, L2, L3 del variador (arriba).", PowerHint,
                    ("XS1.L1", "Q1.1", 2.5f, R.L1), ("XS1.L2", "Q1.3", 2.5f, R.L2), ("XS1.L3", "Q1.5", 2.5f, R.L3),
                    ("Q1.2", "U1.L1", 2.5f, R.L1), ("Q1.4", "U1.L2", 2.5f, R.L2), ("Q1.6", "U1.L3", 2.5f, R.L3)),
                Wires("Salida del variador → motor",
                    "La salida U, V, W del variador (abajo) va directo al motor. ¡Nunca se conecta la red a U V W: rompe el variador!",
                    PowerHint,
                    ("U1.U", "XM1.U", 2.5f, R.L1), ("U1.V", "XM1.V", 2.5f, R.L2), ("U1.W", "XM1.W", 2.5f, R.L3),
                    ("XS1.PE", "XM1.PE", 2.5f, R.ProtectiveEarth)),
                Wires("Orden de marcha: selector entre DI1 y COM",
                    "DI1 es una entrada digital del variador. Si se une con COM a través del selector, el variador arranca.",
                    "Son señales de 24 V internas del variador: 1,5 mm², color de comando.",
                    ("U1.DI1", "S3.1", 1.5f, R.Control), ("S3.2", "U1.COM", 1.5f, R.Control)),
                Tighten("Ajustá todos los bornes", "Entre 1,2 y 2,5 N·m.", "Q1", "U1", "S3", "XS1", "XM1"),
                Configure("U1", "P01", 380, 0.5f, "P01 · Tensión del motor = 380 V",
                    "De la chapa: el motor está conectado en estrella para 380 V.",
                    "Clic corto sobre el variador para abrir su teclado de parámetros."),
                Configure("U1", "P02", 4.4f, 0.15f, "P02 · Corriente del motor = 4,4 A",
                    "De la chapa. El variador la usa para protegerlo: si el motor toma más, falla «OL»."),
                Configure("U1", "P03", 2.2f, 0.05f, "P03 · Potencia del motor = 2,2 kW", "De la chapa."),
                Configure("U1", "P04", 50, 0.5f, "P04 · Frecuencia nominal = 50 Hz",
                    "En Argentina la red y los motores son de 50 Hz. El variador viene de fábrica en 60 Hz: hay que cambiarlo."),
                Configure("U1", "P10", 1, 0.1f, "P10 · Orden por borneras = 1",
                    "Queremos arrancar con el selector (DI1-COM), no con el teclado."),
                Configure("U1", "P11", 40, 0.25f, "P11 · Frecuencia de trabajo = 40 Hz", "Lo que pide el pedido: 40 Hz."),
                Configure("U1", "P12", 5, 0.25f, "P12 · Aceleración = 5 s", "Arranque suave para que no se caigan las cajas."),
                Configure("U1", "P13", 5, 0.25f, "P13 · Desaceleración = 5 s", "Frenado suave."),
                Energize("Energizá el tablero", "El variador se prende (display) pero no arranca: falta la orden."),
                Do("Girá el selector a «1»",
                    "El contacto del selector une DI1 con COM: el variador arranca y acelera en 5 s hasta 40 Hz. " +
                    "Mirá el display del variador.",
                    c => c.Board.Drive(c.Piece("U1")?.name ?? "U1").Hz >= 39.5f,
                    "Con el tablero energizado, clic sobre el selector.",
                    c => PieceTarget(c, "S3")),
                Measure("U1.U", "U1.V", 304f, 20f, "Medí la salida del variador",
                    "A 40 Hz el variador no entrega 380 V: baja la tensión junto con la frecuencia para que el motor no se " +
                    "sature (relación V/f). 380 × 40 / 50 ≈ 304 V.",
                    also: c => c.Board.Drive(c.Piece("U1")?.name ?? "U1").Hz >= 39.5f),
                Do("Girá el selector a «0» y mirá cómo frena",
                    "Al quitar la orden, el variador baja la frecuencia en 5 s hasta detener el motor.",
                    c => c.Piece("S3") != null && !c.Piece("S3").IsOn && c.Board.Drive(c.Piece("U1")?.name ?? "U1").Hz <= 0.1f,
                    null, c => PieceTarget(c, "S3")),
            },
        };
    }
}
