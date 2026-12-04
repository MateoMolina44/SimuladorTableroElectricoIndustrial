# DECISIONS.md — Registro de decisiones

| # | Fecha | Tema | Decisión |
|---|---|---|---|
| 1 | 2026-12-04 | Motor | Unity 6000.3.14f1 + URP |
| 2 | 2026-12-04 | Plataforma | **Solo PC (mouse + teclado)**. VR descartado por ahora (sin visor para probar); no se prepara arquitectura para VR |
| 3 | 2026-12-04 | Plazo | Entrega **lunes 2026-12-07**: demo funcional |
| 4 | 2026-12-04 | Alcance obligatorio | Simulación + panel de parámetros, 3 escenarios de examen, armado manual 3D |
| 5 | 2026-12-04 | Fuera de alcance (demo) | Taller con pedidos/presupuesto/puntaje → trabajo futuro |
| 6 | 2026-12-04 | Cámara | Híbrida: primera persona en el taller + orbital al hacer foco en el tablero |
| 7 | 2026-12-04 | Circuitos | Dos seleccionables: (a) arranque directo de motor; (b) protección + carga genérica en kW |
| 8 | 2026-12-04 | Montaje | Arrastrar piezas desde catálogo y encajar en riel DIN |
| 9 | 2026-12-04 | Cableado | Click borne → borne; largo y pelado en popup |
| 10 | 2026-12-04 | Torque | Mantener click con destornillador: el torque sube mientras se mantiene |
| 11 | 2026-12-04 | UI | UI Toolkit (UXML/USS) |
| 12 | 2026-12-04 | Idioma | Español + inglés (Unity Localization) |
| 13 | 2026-12-04 | Efectos | Color de cable por temperatura, chispas/humo, sonidos |
| 14 | 2026-12-04 | Arte | Assets gratuitos + modelos propios en Blender |
| 15 | 2026-12-04 | Cámara (reemplaza #6) | Vista cenital sobre la mesa: rueda = zoom hacia el cursor, arrastre der./medio = desplazar, 0 = vista general. El tablero está acostado sobre la mesa |
| 16 | 2026-12-04 | Flujo (reemplaza #7 y escenarios) | Tareas guiadas por un problema: tarjeta del problema + pasos en el HUD con resaltado (anillos en bornes, arco punteado del cable, línea punteada y snapping al riel) |
| 17 | 2026-12-04 | Tareas | 8 tareas en 3 dificultades: Básicas (proteger una carga, diferencial, arranque directo), Intermedias (guardamotor, relé térmico, punto caliente, cortocircuito), Avanzada (variador de frecuencia) |
| 18 | 2026-12-04 | Configuración | Clic en una pieza energizable abre su panel: Ir de relé térmico/guardamotor, parámetros P01–P20 del variador, TEST del diferencial, rearme |
| 19 | 2026-12-04 | Cableado | Los cables se tienden por las canaletas (recorrido calculado), no en línea recta |
