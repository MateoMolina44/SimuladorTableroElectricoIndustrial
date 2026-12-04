# ROADMAP.md

Entrega: **lunes 2026-12-07 (demo funcional, solo PC)**. Cada tarea terminada = 1 commit + push.

## Viernes 04 — Base y simulación
- [x] Documentación base y decisiones (DECISIONS.md)
- [ ] Estructura `_Project` + asmdefs, limpiar TutorialInfo
- [x] Núcleo `Tablero.Simulation` (C# puro): carga, ΔV con ρ(T), térmico, R_contacto(torque), termomagnético B/C/D, diferencial
- [x] Tests EditMode de los 3 escenarios de examen (15/15 OK)

## Sábado 05 — Armado 3D
- [ ] Escena Workshop: taller, mesa, gabinete con placa y riel DIN
- [ ] Cámara híbrida (FPS ↔ orbital al tablero)
- [ ] Catálogo + arrastrar pieza y snapping al riel DIN
- [ ] Destornillador: mantener click sube torque por borne
- [ ] Cableado click borne→borne, popup de sección/largo/pelado
- [ ] `BoardState` → grafo de circuito → validación (fases, tierra, cortos)

## Domingo 06 — UI, feedback, datos
- [ ] Panel UI Toolkit: 8 parámetros + lecturas en vivo
- [ ] Color de cable por temperatura, animación de disparo, chispas/humo, sonidos
- [ ] CsvLogger + summary.json
- [ ] Menú principal: Sandbox (circuito a/b) + 3 escenarios de examen
- [ ] Localización ES/EN

## Lunes 07 — Entrega
- [ ] Build Windows, prueba completa de los 3 escenarios, video de respaldo

## Trabajo futuro
- Taller con pedidos, presupuesto, tienda y puntaje (estilo PC Building Simulator)
- Componentes de ampliación (PLC, variador, HMI, fuente 24 V…)
- Corte/pelado físico con herramientas
- Soporte VR
