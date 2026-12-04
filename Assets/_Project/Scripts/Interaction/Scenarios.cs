using System.Collections.Generic;
using System.Linq;
using Tablero.Board;
using Tablero.Simulation;
using UnityEngine;

namespace Tablero.Interaction
{
    /// <summary>Un modo de juego: el sandbox vacío o uno de los 3 escenarios de la mesa de examen.</summary>
    public sealed class Scenario
    {
        public string Id;
        public string Title;
        public string Description;
        public string Goal;
        /// <summary>Arma el tablero y fija los parámetros. Null = tablero vacío.</summary>
        public System.Action<ScenarioContext> Build;
    }

    public sealed class ScenarioContext
    {
        public ComponentFactory Factory;
        public WireController Wires;
        public BoardSimulation Board;
        public DinRail[] Rails; // ordenados por nombre: DIN Rail 1, DIN Rail 2, Terminal Rail

        private readonly Dictionary<string, DinMountable> _pieces = new Dictionary<string, DinMountable>();

        public DinMountable Place(int rail, string id)
        {
            var def = Factory.Catalog.First(d => d.Id == id);
            var m = Factory.Create(def);
            var r = Rails[rail];
            if (!r.TryFindSlot(-r.LengthM, def.WidthM, m, out float c))
            {
                Object.Destroy(m.gameObject);
                return null;
            }
            m.Mount(r, c);
            _pieces[m.name] = m;
            return m;
        }

        private DinMountable Piece(string name)
        {
            if (_pieces.TryGetValue(name, out var m)) return m;
            return Board.FindPiece(name);
        }

        public Wire Connect(string a, string b, float section, ConductorRole role,
                            StripLength strip = StripLength.Correct, float torqueA = 1.5f, float torqueB = 1.5f)
        {
            var pa = a.Split('.');
            var pb = b.Split('.');
            var ta = Piece(pa[0])?.FindTerminal(pa[1]);
            var tb = Piece(pb[0])?.FindTerminal(pb[1]);
            if (ta == null || tb == null)
            {
                Debug.LogWarning($"Escenario: borne inexistente {a} o {b}");
                return null;
            }
            ta.SetTorque(Mathf.Max(ta.TorqueNm, torqueA));
            tb.SetTorque(Mathf.Max(tb.TorqueNm, torqueB));
            return Wires.Connect(ta, tb, section, role, strip);
        }

        public void SetTorque(string address, float nm)
        {
            var p = address.Split('.');
            Piece(p[0])?.FindTerminal(p[1])?.SetTorque(nm);
        }
    }

    /// <summary>Catálogo de escenarios y el armado de arranque directo que comparten los de examen.</summary>
    public static class Scenarios
    {
        public static readonly Scenario[] All =
        {
            new Scenario
            {
                Id = "sandbox",
                Title = "Sandbox",
                Description = "Tablero vacío. Elegí piezas del catálogo, encastralas en el riel, ajustá bornes y cableá.",
                Goal = "Armá un arranque directo de motor o una protección de carga y energizalo.",
            },
            new Scenario
            {
                Id = "exam-thermal",
                Title = "Examen 1 · Disparo térmico",
                Description = "Arranque directo ya armado con conductor de 1,5 mm² alimentando un motor de 15 kW.",
                Goal = "Energizá, poné en marcha y observá cómo el térmico de Q1 dispara. Luego corregí la sección o la carga.",
                Build = c => DirectOnLine(c, "mcb-3p-c16", 1.5f, 15, null),
            },
            new Scenario
            {
                Id = "exam-magnetic",
                Title = "Examen 2 · Cortocircuito",
                Description = "Arranque directo con un conductor pelado de más en la entrada de Q1 que toca la fase vecina.",
                Goal = "Energizá y observá el disparo magnético. Encontrá el cable mal pelado y rehacelo.",
                Build = c => DirectOnLine(c, "mcb-3p-c16", 2.5f, 5.5, ctx => ctx.LongStripOn = "XS1.L2"),
            },
            new Scenario
            {
                Id = "exam-hotspot",
                Title = "Examen 3 · Punto caliente",
                Description = "Tablero bien dimensionado (4 mm², C20, 7,5 kW) con un borne del contactor sin ajustar.",
                Goal = "Energizá, dejá el motor en marcha y buscá el borne que levanta temperatura sin disparar. Ajustalo.",
                Build = c => DirectOnLine(c, "mcb-3p-c20", 4f, 7.5, ctx => ctx.LooseTerminal = "KM1.3"),
            },
        };

        public static Scenario Find(string id) => All.FirstOrDefault(s => s.Id == id) ?? All[0];

        private sealed class Tweaks
        {
            public string LongStripOn;
            public string LooseTerminal;
        }

        /// <summary>XS → Q1 → KM1 → F1 → XM con comando marcha/parada auto-retenido y piloto.</summary>
        private static void DirectOnLine(ScenarioContext c, string breakerId, float section, double kw, System.Action<Tweaks> tweak)
        {
            var t = new Tweaks();
            tweak?.Invoke(t);

            c.Place(0, breakerId);   // Q1
            c.Place(0, "mcb-1p-c10"); // Q2 comando
            c.Place(1, "km-9");       // KM1
            c.Place(1, "f-7-10");     // F1
            c.Place(1, "h-green");    // H1
            c.Place(1, "s-start");    // S1
            c.Place(1, "s-stop");     // S2

            StripLength Strip(string from) => from == t.LongStripOn ? StripLength.Long : StripLength.Correct;
            c.Connect("XS1.L1", "Q1.1", section, ConductorRole.L1, Strip("XS1.L1"));
            c.Connect("XS1.L2", "Q1.3", section, ConductorRole.L2, Strip("XS1.L2"));
            c.Connect("XS1.L3", "Q1.5", section, ConductorRole.L3, Strip("XS1.L3"));
            c.Connect("Q1.2", "KM1.1", section, ConductorRole.L1);
            c.Connect("Q1.4", "KM1.3", section, ConductorRole.L2);
            c.Connect("Q1.6", "KM1.5", section, ConductorRole.L3);
            c.Connect("KM1.2", "F1.1", section, ConductorRole.L1);
            c.Connect("KM1.4", "F1.3", section, ConductorRole.L2);
            c.Connect("KM1.6", "F1.5", section, ConductorRole.L3);
            c.Connect("F1.2", "XM1.U", section, ConductorRole.L1);
            c.Connect("F1.4", "XM1.V", section, ConductorRole.L2);
            c.Connect("F1.6", "XM1.W", section, ConductorRole.L3);
            c.Connect("XS1.PE", "XM1.PE", section, ConductorRole.ProtectiveEarth);

            const float ctl = 1.5f;
            c.Connect("Q1.2", "Q2.1", ctl, ConductorRole.Control);
            c.Connect("Q2.2", "F1.95", ctl, ConductorRole.Control);
            c.Connect("F1.96", "S2.11", ctl, ConductorRole.Control);
            c.Connect("S2.12", "S1.13", ctl, ConductorRole.Control);
            c.Connect("S1.14", "KM1.A1", ctl, ConductorRole.Control);
            c.Connect("S2.12", "KM1.13", ctl, ConductorRole.Control);
            c.Connect("KM1.14", "KM1.A1", ctl, ConductorRole.Control);
            c.Connect("KM1.14", "H1.X1", ctl, ConductorRole.Control);
            c.Connect("KM1.A2", "XS1.N", ctl, ConductorRole.Neutral);
            c.Connect("H1.X2", "KM1.A2", ctl, ConductorRole.Neutral);

            if (t.LooseTerminal != null) c.SetTorque(t.LooseTerminal, 0.3f);

            c.Board.FeederSectionMm2 = section;
            var p = c.Board.UserParameters;
            p.PowerKw = kw;
            p.PowerFactor = 0.85;
            p.LengthM = 15;
            p.AmbientC = 30;
        }
    }
}
