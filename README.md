# Simulador de Ensamblado de Tablero Eléctrico Industrial

Proyecto Final de Simuladores — UAI. Autor: Mateo Andrés Molina.

Simulador interactivo (Unity 6 / URP, PC) para **aprender a armar un tablero eléctrico
trifásico desde cero** (380 V, 50 Hz). El tablero está sobre una mesa y se ve desde arriba;
cada tarea plantea un problema real (proteger una carga, arrancar un motor, configurar un
variador…) y una guía en el HUD lo resuelve paso a paso con vos: elegir las piezas, colocarlas
en el riel, cablear por las canaletas, ajustar bornes, configurar los aparatos y energizar.
Al energizar se ven las consecuencias físicas: corriente, caída de tensión, calentamiento,
disparo de protecciones y el motor girando.

## Cómo se juega
- Menú: elegir una tarea (Básica / Intermedia / Avanzada) o el tablero libre. F1 vuelve al menú.
- Cámara: rueda = zoom hacia el cursor, clic derecho o medio + arrastrar = desplazar, WASD/flechas, 0 = vista general.
- Herramientas: 1 Mano (colocar y operar), 2 Destornillador (mantener clic aprieta, Shift afloja), 3 Cable (arrastrar de borne a borne).
- Clic en una pieza con el tablero energizado abre su panel de configuración.
- Guía: «Pista», «Mostrar» (lleva la cámara al lugar), «Pasos», «Problema».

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
