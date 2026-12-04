# DESIGN.md — Documento de diseño

> Estado: v0.3. Las decisiones vigentes están en `docs/DECISIONS.md` y **prevalecen** sobre este
> documento. Resumen: **solo PC**, tablero acostado sobre una mesa con vista cenital, tareas
> guiadas por un problema con pasos en el HUD, configuración de aparatos (incluido variador).

## 1. Visión
Que alguien **sin experiencia** aprenda a resolver problemas reales de tableros industriales.
Cada tarea plantea un problema («la cinta transportadora tiene que andar a 40 Hz con rampa
suave») y una guía lo descompone en pasos: qué pieza hace falta y por qué, dónde va, cómo se
cablea, cómo se configura. El tablero tiene física real: si algo está mal, se nota al energizar.

## 2. Pilares
1. **Consecuencia física visible**: cada decisión de armado modifica la simulación (torque →
   R_contacto → punto caliente; sección → I_z; fases invertidas → motor al revés).
2. **Manos en la masa**: atornillar, cortar, pelar, insertar. Interacción táctil en VR y
   equivalente con mouse/teclado.
3. **Paridad PC ↔ VR**: mismo contenido, mismo estado; se cambia en Ajustes en cualquier momento.
4. **Medible**: todo cambio y evento queda registrado (CSV + JSON) para la evaluación.

## 3. Loop principal
```
Menú de tareas → tarjeta del problema (conceptos) → pasos guiados:
  elegir pieza (catálogo filtrado) → colocar (línea punteada + snapping) → cablear (arco guía,
  sección/color/pelado recomendados) → ajustar bornes → configurar → energizar y probar
→ resumen (tiempo, pistas, correcciones, disparos) → siguiente tarea
```
Cada paso se valida contra el estado real del tablero; si algo está mal se muestra el error
concreto («el cable es de 1,5 mm², este circuito pide 2,5 mm²»).

## 4. Tareas
| Dificultad | Tarea | Aprende |
|---|---|---|
| Básica | Proteger una carga | Termomagnético, I_b ≤ I_n ≤ I_z |
| Básica | Diferencial | Protección de personas, botón TEST |
| Básica | Arranque directo | Contactor, marcha/parada, auto-retención, piloto |
| Intermedia | Guardamotor | Ajuste Ir, disparo por sobrecarga |
| Intermedia | Relé térmico | Contacto 95–96, sobrecarga y rearme |
| Intermedia | Punto caliente | Torque de bornes y calentamiento |
| Intermedia | Cortocircuito | Pelado excesivo, disparo magnético |
| Avanzada | Variador de frecuencia | Parámetros de chapa, origen de marcha, rampas, fallas |

Además está el **tablero libre** (sandbox) con todas las piezas y el panel de parámetros.

## 5. Controles
- Cámara cenital: rueda = zoom hacia el cursor; clic der./medio + arrastrar o WASD = desplazar; 0 = vista general.
- 1 Mano: arrastrar piezas del catálogo al riel; clic opera palancas/pulsadores; clic con energía abre la configuración.
- 2 Destornillador: mantener clic sube el torque, Shift+clic afloja.
- 3 Cable: arrastrar de borne a borne; popup con sección, función/color y pelado.
- F1: menú de tareas.

## 6. Componentes
**Núcleo**: gabinete, placa de montaje, riel DIN, canaletas, termomagnéticos (B/C/D, 6–63 A),
diferencial, contactor, relé térmico, guardamotor, borneras, barras colectoras y de tierra,
luces piloto, pulsadores, parada de emergencia.
**Incluidos además**: variador de frecuencia (P01–P20), selector 0–1.
**Ampliación futura**: PLC, HMI, fuente 24 V, temporizadores, fusibles, supresor de transientes.

Cada pieza es un `ScriptableObject` (`ComponentDefinition`) con datos reales: marca genérica,
precio, dimensiones (módulos DIN), I_n, curva, poder de corte, etc.

## 7. Parámetros ajustables (en vivo)
| Parámetro | Rango | Control |
|---|---|---|
| Potencia P (kW) | 0,5 – 30 | Slider |
| cosφ | 0,60 – 1,00 | Slider |
| Sección S (mm²) | 1,5/2,5/4/6/10/16 | Selector |
| Longitud L (m) | 1 – 100 | Slider |
| I_n (A) | 6 – 63 | Selector |
| Curva | B/C/D | Selector |
| Torque (N·m) | 0,2 – 2,5 | Destornillador por borne |
| T_amb (°C) | 0 – 50 | Slider |

## 8. Errores de armado simulados
- Fases invertidas → motor gira al revés.
- Fase a chapa → dispara diferencial.
- Pelado excesivo → cortocircuito.
- Cable corto / sección chica → sobrecalentamiento.
- Borne flojo → punto caliente.

## 9. Feedback visual
- Panel de lecturas: I, ΔV%, T de cada cable/borne, carga térmica θ del interruptor.
- Color de cable gris → rojo según temperatura (shader URP con propiedad `_Heat`).
- Interruptor salta a OFF al disparar (animación + sonido).
- Humo y chispas en cortocircuito, sonidos de disparo; display del variador con Hz o código de falla.

## 10. Puntaje del banco de prueba [ABIERTO: pesos]
Funciona / no funciona, cumplimiento I_b ≤ I_n ≤ I_z, ΔV% ≤ límite, T máx, prolijidad
(canaletas), costo vs presupuesto, cantidad de intentos.
