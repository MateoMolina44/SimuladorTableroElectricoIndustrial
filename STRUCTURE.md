# STRUCTURE.md — Arquitectura y carpetas

> Desde 2026-12-04 el proyecto es **solo PC**: se omiten `Input/XR` y `Prefabs/Rigs/XRRig`; la UI
> usa **UI Toolkit** (`UI/` contiene `.uxml`/`.uss`). Ver `docs/DECISIONS.md`.

## Principios
- **Simulación desacoplada de Unity**: la física eléctrica vive en C# puro (`Simulation`), testeable
  con EditMode tests, sin `MonoBehaviour`.
- **Estado único del tablero** (`BoardState`) independiente del rig de entrada → permite cambiar
  PC ↔ VR sin perder nada.
- **Input abstraído**: interacciones definidas como interfaces (`IGrabbable`, `IScrewable`,
  `ICuttable`); cada rig (PC/VR) las dispara a su manera.
- **Datos en ScriptableObjects**: catálogo de piezas, pedidos, escenarios.
- Assembly Definitions por módulo para tiempos de compilación y dependencias claras.

## Carpetas
```
Assets/
└── _Project/
    ├── Art/            Modelos, Materiales, Texturas, Shaders (CableHeat.shadergraph)
    ├── Audio/
    ├── Data/
    │   ├── Components/ ComponentDefinition (.asset) — catálogo
    │   ├── Jobs/       JobDefinition — pedidos del taller
    │   └── Scenarios/  ScenarioDefinition — escenarios de examen
    ├── Prefabs/
    │   ├── Components/ Termomagnético, contactor, borne...
    │   ├── Rigs/       PCRig.prefab, XRRig.prefab
    │   └── UI/
    ├── Scenes/         Boot, MainMenu, Workshop, TestBench
    ├── Scripts/
    │   ├── Core/           Bootstrap, GameManager, ServiceLocator, Events  (Tablero.Core.asmdef)
    │   ├── Simulation/     Solver, modelos eléctricos/térmicos, protecciones (Tablero.Simulation.asmdef, sin UnityEngine salvo Mathf)
    │   ├── Board/          BoardState, Terminal, Wire, DinRail, conexiones (Tablero.Board.asmdef)
    │   ├── Interaction/    IGrabbable, IScrewable, herramientas (Tablero.Interaction.asmdef)
    │   ├── Input/
    │   │   ├── PC/         PCRigController, cursor, raycast
    │   │   └── XR/         XRRigController, adaptadores XRI
    │   ├── Workshop/       Pedidos, tienda, economía, puntaje
    │   ├── Logging/        CsvLogger, SessionSummary (JSON)
    │   ├── UI/             HUD, panel de lecturas, ajustes
    │   └── Settings/       SettingsService (modo de entrada, gráficos, audio)
    └── Tests/
        ├── EditMode/   Tests de Simulation (fórmulas, disparos)
        └── PlayMode/   Tests de integración
docs/                  PHYSICS.md, DATA_LOGGING.md, DECISIONS.md
```

## Flujo de datos
```
[Rig PC | Rig XR] ──acciones──▶ Interaction ──muta──▶ BoardState
                                                        │ (topología: qué conecta a qué, torque)
                                                        ▼
                      ParametersPanel ─────▶ SimulationRunner (FixedUpdate, dt fijo)
                                                        │ Circuito → I, ΔV, T, θ
                                                        ▼
                              SimulationResult ──▶ UI / Visuales (calor, disparo)
                                               └─▶ Logging (CSV/JSON)
```

## Escenas
| Escena | Rol |
|---|---|
| Boot | Carga servicios persistentes (Settings, Logger) y rig según ajuste |
| MainMenu | Carrera / Sandbox / Examen / Ajustes |
| Workshop | Taller + tablero + banco de prueba |
