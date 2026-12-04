# DESIGN.md — Documento de diseño

> Estado: v0.2. Las decisiones vigentes están en `docs/DECISIONS.md` y **prevalecen** sobre este
> documento. Resumen: **solo PC** (VR y taller con pedidos quedan como trabajo futuro), cámara
> híbrida, dos circuitos (arranque de motor / protección + carga kW), piezas al riel DIN por
> arrastre, cableado click borne→borne, torque manteniendo click, UI Toolkit, ES/EN.

## 1. Visión
Un simulador de taller donde aprender a armar tableros eléctricos industriales **por prueba y
error**, con física real. Sin instrucciones paso a paso: el tablero "responde" al energizarlo.
Referencia de estructura: *PC Building Simulator* (pedidos de clientes, catálogo con datos
reales, banco de prueba que puntúa).

## 2. Pilares
1. **Consecuencia física visible**: cada decisión de armado modifica la simulación (torque →
   R_contacto → punto caliente; sección → I_z; fases invertidas → motor al revés).
2. **Manos en la masa**: atornillar, cortar, pelar, insertar. Interacción táctil en VR y
   equivalente con mouse/teclado.
3. **Paridad PC ↔ VR**: mismo contenido, mismo estado; se cambia en Ajustes en cualquier momento.
4. **Medible**: todo cambio y evento queda registrado (CSV + JSON) para la evaluación.

## 3. Loop principal
```
Taller → elegir pedido → comprar piezas (presupuesto) → armar → energizar en banco de prueba
   ↑                                                                    │
   └──────────── puntaje / dinero / feedback ← lecturas y disparos ←────┘
```

## 4. Modos de juego
| Modo | Descripción |
|---|---|
| Carrera (taller) | Pedidos de clientes con presupuesto y requisitos [ABIERTO: cantidad] |
| Sandbox | Todas las piezas, sin presupuesto, parámetros libres |
| Escenarios de examen | 3 escenarios precargados: (1) cable 1,5 mm² + 15 kW → disparo térmico; (2) cortocircuito → disparo magnético según curva; (3) borne con torque bajo → punto caliente |

## 5. Controles
### PC (mouse + teclado) [ABIERTO: esquema exacto]
- Movimiento WASD + mouse look (o cámara orbital sobre el tablero).
- Click izq.: tomar/soltar pieza. Rueda: rotar / ajustar torque con destornillador.
- Teclas numéricas: selección de herramienta (mano, destornillador, alicate, pelacables, multímetro).
### VR
- Grab físico con XR Interaction Toolkit, snapping a riel DIN y bornes (sockets).
- Destornillador: torque por rotación de muñeca.
- Menú de muñeca para herramientas/ajustes.

### Cambio de modo
Ajustes → "Modo de entrada: PC / VR". El `BoardState` es independiente del rig; al cambiar
se destruye el rig activo y se instancia el otro en la misma posición.

## 6. Componentes
**Núcleo**: gabinete, placa de montaje, riel DIN, canaletas, termomagnéticos (B/C/D, 6–63 A),
diferencial, contactor, relé térmico, guardamotor, borneras, barras colectoras y de tierra,
luces piloto, pulsadores, parada de emergencia.
**Ampliación**: PLC, variador, HMI, fuente 24 V, temporizadores, fusibles, supresor de transientes.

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
- [ABIERTO] Humo/chispas en cortocircuito, cámara térmica.

## 10. Puntaje del banco de prueba [ABIERTO: pesos]
Funciona / no funciona, cumplimiento I_b ≤ I_n ≤ I_z, ΔV% ≤ límite, T máx, prolijidad
(canaletas), costo vs presupuesto, cantidad de intentos.
