# Simulador de Ensamblado de Tablero Eléctrico Industrial

Proyecto Final de Simuladores — UAI. Autor: Mateo Andrés Molina.

Simulador interactivo (Unity 6 / URP, PC) para **aprender a armar un tablero eléctrico
trifásico desde cero** (380 V, 50 Hz). El tablero está sobre una mesa y se ve desde arriba;
cada tarea plantea un problema real (proteger una carga, arrancar un motor, configurar un
variador…) y una guía en el HUD lo resuelve paso a paso con vos: elegir las piezas, colocarlas
en el riel, cablear por las canaletas, ajustar bornes, configurar los aparatos y energizar.
Al energizar se ven las consecuencias físicas: corriente, caída de tensión, calentamiento,
disparo de protecciones y el motor girando.

## Video

[Ver el video del simulador en YouTube](https://youtu.be/29zQxMnD3Mw)

## Capturas

| | |
|---|---|
| ![Menú principal](docs/img/menu.jpg) | ![Selección de actividad](docs/img/actividades.jpg) |
| Menú principal | Selección de actividad |
| ![Problema de la actividad](docs/img/problema.jpg) | ![Tablero armado con variador](docs/img/tablero.jpg) |
| El problema a resolver, con el almacén abajo | Tablero armado; la térmica general está a la izquierda |
| ![Ajuste de bornes](docs/img/destornillador.jpg) | ![Medición con multímetro](docs/img/multimetro.jpg) |
| Ajuste de bornes con el destornillador | Medición de tensión con el multímetro |

## Cómo se juega
- Menú: elegir una actividad (Básica, Intermedia o Avanzada) o el tablero libre. El ícono de información muestra de qué se trata antes de entrar.
- Cámara: rueda = zoom hacia el cursor, clic derecho o medio + arrastrar = desplazar, WASD/flechas, 0 = vista general.
- Almacén: acercar el mouse al borde inferior y arrastrar una pieza hasta un riel.
- Herramientas (columna derecha): 1 Mano (colocar y operar), 2 Destornillador (mantener clic aprieta, Shift afloja), 3 Cable (arrastrar de borne a borne), 4 Multímetro y parámetros. El destornillador y el multímetro se ven en 3D sobre el tablero.
- Energizar: clic en la térmica general, la caja que está al costado izquierdo del tablero (otro clic la baja).
- Seguimiento (arriba a la izquierda): paso actual con sus mini-pasos; la lamparita da una pista y acerca la cámara.
- Multímetro: la punta roja y la negra se apoyan en dos bornes y la lectura aparece en la pantalla del equipo; la perilla gira al pasar de tensión (V~) a pinza (A).
- Escape: opciones, releer el problema, tutorial. F1 vuelve al menú.

## Cómo abrir el proyecto
Los modelos y las imágenes van con Git LFS, así que hay que tenerlo instalado antes de clonar.

```sh
git lfs install
git clone https://github.com/MateoMolina44/SimuladorTableroElectricoIndustrial.git
```

Abrir la carpeta con Unity Hub y cargar la escena de `Assets/_Project/Scenes`.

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

## Créditos

Modelos 3D de terceros y sus licencias: [CREDITS.md](CREDITS.md).
