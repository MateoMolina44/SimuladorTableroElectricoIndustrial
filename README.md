# Simulador de Ensamblado de Tablero Eléctrico Industrial

Proyecto Final de Simuladores — UAI. Autor: Mateo Andrés Molina.

Simulador interactivo (Unity 6 / URP) donde el usuario arma un tablero eléctrico trifásico
(380 V, 50 Hz) con sus manos —destornillador, cortar, pelar e insertar cables— y al energizar
ve las consecuencias físicas: corriente, caída de tensión, calentamiento Joule y disparo de
protecciones termomagnéticas. Se juega con **mouse y teclado** o en **VR**, alternando desde
Ajustes sin perder el estado del tablero.

## Documentación

| Archivo | Contenido |
|---|---|
| [DESIGN.md](DESIGN.md) | Diseño del juego: loop, modos, taller, pedidos, puntaje |
| [PHYSICS.md](docs/PHYSICS.md) | Modelo matemático y submodelos acoplados |
| [DATA_LOGGING.md](docs/DATA_LOGGING.md) | Formato CSV/JSON de registro |
| [STRUCTURE.md](STRUCTURE.md) | Arquitectura y estructura de carpetas |
| [CODESTYLE.md](CODESTYLE.md) | Convenciones de código C# y Unity |
| [ROADMAP.md](ROADMAP.md) | Hitos y tareas |
| [CONTRIBUTING.md](CONTRIBUTING.md) | Flujo de Git, ramas y commits |
| [DECISIONS.md](docs/DECISIONS.md) | Registro de decisiones (preguntas abiertas y respuestas) |

## Requisitos

- Unity **6000.3.14f1** (URP 17.3)
- Input System 1.19
- (VR) OpenXR + XR Interaction Toolkit 3.x — ver ROADMAP
