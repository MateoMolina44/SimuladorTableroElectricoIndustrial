# ROADMAP.md

Entrega: **lunes 2026-12-07 (demo funcional, solo PC)**. Cada tarea terminada = 1 commit + push.

## Viernes 04 — Base y simulación
- [x] Documentación base y decisiones (DECISIONS.md)
- [x] Estructura `_Project` + asmdefs
- [x] Núcleo `Tablero.Simulation` (C# puro): carga, ΔV con ρ(T), térmico, R_contacto(torque), termomagnético B/C/D, diferencial
- [x] Tests EditMode de los 3 escenarios de examen (15/15 OK)

## Sábado 05 — Armado 3D
- [x] Escena Workshop (primitivas, menú Tablero → Construir escena Workshop)
- [x] Cámara híbrida (WASD+mouse; E enfoca el tablero; clic der. orbita, medio desplaza, rueda zoom; Esc/Q sale)
- [x] Catálogo (18 piezas, menú Tablero → Generar catálogo) + arrastrar pieza y encastre al riel DIN sin superposición
- [x] Destornillador: mantener clic sube torque (0,9 N·m/s), Shift+clic afloja, color y lectura por borne
- [x] Cableado clic borne→borne, popup de sección/función-color/pelado; largo según recorrido; máx. 2 cables por borne
- [x] Grafo de circuito (CircuitAnalyzer): cortos, falla a tierra, fases invertidas, bobinas con auto-retenido, protección aguas arriba, sección mínima; energizar y operar palancas/pulsadores

## Domingo 06 — UI, feedback, datos
- [ ] Panel UI Toolkit: 8 parámetros + lecturas en vivo
- [x] Color de cable por temperatura, animación de disparo, chispas/humo, sonidos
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
