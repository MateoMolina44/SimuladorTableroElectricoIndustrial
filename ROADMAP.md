# ROADMAP.md

Entrega: **miércoles 2026-12-09 (demo funcional, solo PC)**. Cada tarea terminada = 1 commit + push.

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
- [x] Panel UI Toolkit: 8 parámetros + lecturas en vivo
- [x] Color de cable por temperatura, animación de disparo, chispas/humo, sonidos
- [x] CsvLogger + summary.json
- [x] Menú principal: tablero libre + tareas por dificultad (reemplaza los 3 escenarios)
- [ ] Localización ES/EN

## Rediseño guiado (viernes 04, noche)
- [x] Mesa con tablero acostado y cámara cenital con zoom por zona
- [x] Tareas guiadas paso a paso con HUD, pistas, lista de pasos y resumen final
- [x] Resaltado: anillos en bornes, arco del cable a hacer, ghost del lugar y snapping
- [x] Catálogo con filtro (necesarias para la tarea / categorías)
- [x] Panel de configuración de piezas (relé térmico, guardamotor, diferencial, variador)
- [x] Variador de frecuencia (modelo Blender, parámetros P01–P20, rampas, fallas Er01/Er04/OC/OL) y selector
- [x] Relé térmico y guardamotor con integración de sobrecarga; motor que gira en la mesa
- [x] Cables por canaletas
- [x] 8 tareas verificadas con auto-solver; 23/23 tests EditMode

## Sábado 05 — Interactividad
- [x] Tablero de costado, cámara perpendicular, canaletas ranuradas (Blender) con tapa al terminar
- [x] Cables con física de cuerda que entran por las ranuras; zoom in/out en cada conexión
- [x] Bahía de máquinas en la placa: amoladora, bomba con tanque, ventilador, cinta con cajas
- [x] Multímetro (tensión con puntas, pinza amperométrica) con explicación de cada lectura
- [x] Animaciones en vivo: pilotos que encienden, indicador del contactor, botones que se hunden, corriente por los cables

## Miércoles 09 — Entrega
- [x] Herramientas 3D animadas y térmica general para energizar
- [x] Build Windows probado: las 8 actividades se completan solas dentro del ejecutable
- [ ] Recorrida a mano con el mouse (almacén, arrastrar cables, tutorial, menú de Escape)
- [ ] Video de respaldo
- [ ] Localización ES/EN

## Cómo seguir (sugerencias, en orden)

### 1. Que se pueda evaluar (1 a 2 semanas)
- Pruebas con 3 a 5 personas del rubro o alumnos: dónde se traban, cuánto tardan, qué texto no entienden.
- Puntaje por actividad (tiempo, pistas, correcciones, disparos) con una nota final; el CSV ya guarda los datos.
- Progreso guardado: qué actividades se completaron y con qué puntaje, visible en el selector.
- Modo examen: sin resaltados ni pistas.

### 2. Realismo del oficio (1 mes)
- Pelado, puntera y crimpado como pasos con herramienta propia.
- Verificar ausencia de tensión como paso obligatorio antes de tocar bornes, con bloqueo y etiquetado (LOTO).
- Diagnóstico: fallas al azar (cable cortado, bobina quemada, contacto pegado) que se encuentran midiendo.
- Multímetro con continuidad y resistencia.
- Esquema unifilar y de comando consultable mientras se arma.

### 3. Pulido (en paralelo)
- Sonidos grabados (térmica, destornillador, contactor) en lugar de los generados.
- Modelos de las herramientas hechos en Blender, con la mano que las sostiene.
- Opciones: volumen, sensibilidad, tamaño de texto, colores aptos para daltonismo.
- Localización ES/EN.

### 4. Ampliación (largo plazo)
- Taller con pedidos, presupuesto, tienda y puntaje (estilo PC Building Simulator).
- Componentes nuevos: PLC, HMI, fuente 24 V, arrancador suave, estrella-triángulo.
- Editor de actividades para docentes y reporte por alumno.
- Soporte VR.
