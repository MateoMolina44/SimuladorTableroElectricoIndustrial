# CONTRIBUTING.md — Flujo de trabajo

## Ramas
- `main`: siempre abre y compila.
- `feat/<hito>-<tarea>` (ej. `feat/m1-thermal-model`), `fix/...`, `docs/...`.
- Proyecto individual: se permite commit directo a `main` para tareas chicas; features grandes por rama + PR.

## Commits (Conventional Commits, en español)
```
<tipo>(<ámbito>): <resumen en imperativo>
```
Tipos: `feat`, `fix`, `docs`, `refactor`, `test`, `chore`, `art`.
Ejemplo: `feat(simulation): agrega modelo térmico de cables`.
Un commit por tarea terminada del ROADMAP, con push inmediato.

## Unity + Git
- Force Text serialization y Visible Meta Files (ya por defecto en Unity 6).
- Siempre commitear los `.meta` junto a su asset.
- Binarios grandes por Git LFS (ver `.gitattributes`).
- Evitar editar la misma escena en paralelo; preferir prefabs.
