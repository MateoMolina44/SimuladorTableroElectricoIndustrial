# DATA_LOGGING.md — Registro de cambios

Archivos en `Application.persistentDataPath/sessions/<session_id>/`.

## CSV de eventos (`events.csv`)
Separador `,`, decimales con `.` (CultureInfo.InvariantCulture).
```
session_id,t_sim,tipo,parametro,valor_anterior,valor_nuevo,corriente_A,caida_tension_pct,temp_cable_C,estado_proteccion,modo_entrada,intento,trabajo_id
```
- `tipo`: `PARAMETRO` | `ARMADO` | `ENERGIZACION`.
- Para `PARAMETRO`, las lecturas se toman a **+1 s** de simulación (fila escrita en diferido).
- `estado_proteccion`: `OK` | `DISPARO_TERMICO` | `DISPARO_MAGNETICO` | `DISPARO_DIFERENCIAL`.
- `modo_entrada`: `PC` | `VR`.

## JSON resumen (`summary.json`)
```json
{
  "session_id": "2026-12-03_10-15",
  "trabajo_id": "JOB-003",
  "parametros_iniciales": {},
  "parametros_finales": {},
  "disparos": 2,
  "temp_max_C": 88.4,
  "intentos": 4,
  "presupuesto_gastado": 0,
  "puntaje": 0
}
```
