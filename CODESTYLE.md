# CODESTYLE.md — Convenciones de código

## Idioma
- Código (clases, métodos, variables): **inglés**.
- Comentarios, docs, commits y UI: **español**.
- Términos del dominio con equivalente claro: `CircuitBreaker` (termomagnético), `RcdDevice`
  (diferencial), `Contactor`, `ThermalOverloadRelay`, `MotorProtector` (guardamotor), `Terminal` (borne).

## Nombres
| Elemento | Estilo | Ejemplo |
|---|---|---|
| Clases, structs, enums, métodos, propiedades | PascalCase | `ThermalModel.Step()` |
| Interfaces | `I` + PascalCase | `IScrewable` |
| Campos privados | `_camelCase` | `_contactResistance` |
| Campos serializados | `[SerializeField] private` + `_camelCase` | |
| Constantes | PascalCase | `NominalVoltage` |
| Locales / parámetros | camelCase | `crossSection` |
| Namespaces | `Tablero.<Módulo>` | `Tablero.Simulation` |

## Unidades
- SI siempre en Simulation: A, V, Ω, m, mm² (excepción documentada), °C, s, W.
- Sufijo de unidad cuando no sea obvio: `lengthM`, `sectionMm2`, `torqueNm`, `tempC`.

## Reglas Unity
- Sin `public` fields: usar `[SerializeField] private` + propiedad de solo lectura.
- No `Find`/`GetComponent` en `Update`; cachear en `Awake`.
- Física eléctrica en `FixedUpdate` vía `SimulationRunner`, con dt fijo y sub-steps.
- Eventos: C# `event Action<T>` o canales ScriptableObject; nada de `SendMessage`.
- Input solo vía **Input System** (acciones en `.inputactions`), nunca `Input.GetKey`.
- Un `MonoBehaviour` por archivo, nombre de archivo = nombre de clase.
- `Simulation` no referencia `UnityEngine` salvo `Mathf`/`Debug` (testeable).

## Formato
- 4 espacios, llaves en nueva línea (Allman), `var` solo si el tipo es evidente.
- Máximo ~120 columnas. `.editorconfig` en la raíz aplica estas reglas.
- Orden dentro de la clase: constantes → campos serializados → campos privados → propiedades →
  eventos → métodos Unity (`Awake`, `OnEnable`, `Start`, `Update`...) → públicos → privados.

## Tests
- Cada fórmula de `docs/PHYSICS.md` tiene un test EditMode con un caso calculado a mano.
- Nombre: `Metodo_Condicion_Resultado` → `Trip_CurrentAboveMagneticThreshold_TripsInstantly`.
