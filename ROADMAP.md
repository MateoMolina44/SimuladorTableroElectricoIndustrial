# ROADMAP.md

Cada tarea terminada = 1 commit + push. Las fechas se fijan tras `docs/DECISIONS.md`.

## M0 — Setup del repositorio ✅/🔄
- [x] Documentación base (README, DESIGN, STRUCTURE, CODESTYLE, ROADMAP, CONTRIBUTING)
- [ ] Definir decisiones abiertas (DECISIONS.md)
- [ ] Git LFS para binarios (.fbx, .png, .wav)
- [ ] Estructura de carpetas `_Project` + asmdefs
- [ ] Limpiar TutorialInfo/SampleScene
- [ ] Instalar OpenXR + XR Interaction Toolkit + XR Plug-in Management

## M1 — Núcleo de simulación (sin gráficos)
- [ ] `LoadModel`: I = P / (√3·V·cosφ·η)
- [ ] `VoltageDropModel` con ρ(T)
- [ ] `ThermalModel` (cable + borne, integración explícita)
- [ ] `ContactResistanceModel` (torque → R_contacto)
- [ ] `CircuitBreakerModel` (térmico θ, magnético k_m por curva B/C/D)
- [ ] `RcdModel` (diferencial, fuga a tierra)
- [ ] `SimulationRunner` + tests EditMode de los 3 escenarios de examen

## M2 — Tablero y topología
- [ ] `BoardState` serializable (piezas, posiciones, cables, torques)
- [ ] Riel DIN con snapping por módulo
- [ ] Bornes y conexiones; grafo de circuito → validación (fases, tierra, cortos)

## M3 — Interacción PC
- [ ] Rig PC (cámara, cursor, raycast)
- [ ] Herramientas: mano, destornillador (torque con rueda), alicate, pelacables
- [ ] Flujo de cable: cortar largo → pelar → insertar

## M4 — Interacción VR
- [ ] Rig XR (XRI), sockets para DIN y bornes
- [ ] Destornillador por rotación de muñeca
- [ ] Cambio PC ↔ VR en caliente desde Ajustes

## M5 — UI y feedback
- [ ] Panel de lecturas + panel de parámetros (sliders/selectores)
- [ ] Shader de calor de cables, animación de disparo, sonidos
- [ ] Menú de ajustes (modo de entrada, gráficos, audio)

## M6 — Registro de datos
- [ ] CsvLogger (cambios de parámetros + eventos de armado, lectura a +1 s)
- [ ] SessionSummary JSON al cerrar

## M7 — Taller (estructura tipo PC Building Simulator)
- [ ] Catálogo de piezas (ScriptableObjects con datos reales)
- [ ] Pedidos de clientes, presupuesto, tienda
- [ ] Banco de prueba y puntaje

## M8 — Pulido y entrega
- [ ] Escenarios de examen accesibles desde menú
- [ ] Build PC + build VR, video demo, informe
