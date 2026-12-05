# Piezas del tablero. Cada función recibe la colección y devuelve el Empty raíz.
# Medidas en mm; origen = centro de la caja envolvente; frente hacia -Y.


def modular_breaker(col, name, poles, lever_mat_key="dark", width_per_pole=18, rcd=False, top=None, bottom=None):
    """Interruptor modular (termomagnético o diferencial) con perfil escalonado típico."""
    W, H, D = poles * width_per_pole, 85, 70
    m = Model(name, col)
    body = M["white"] if rcd else M["grey_light"]
    # Cuerpo trasero (alto completo) y hombros de bornes
    m.box("Body", W - 0.4, 45, H, 0, 12.5, 0, body, bevel=1.0)
    m.box("Shoulder Top", W - 0.4, 15, 20, 0, -17.5, 32.5, body, bevel=1.0)
    m.box("Shoulder Bottom", W - 0.4, 15, 20, 0, -17.5, -32.5, body, bevel=1.0)
    # Frente elevado
    m.box("Front", W - 0.4, 25, 45, 0, -22.5, 0, body, bevel=1.5)
    # Separaciones entre polos
    for i in range(1, poles):
        x = -W / 2 + i * width_per_pole
        m.box(f"Groove{i}", 0.5, 26, 44, x, -22.6, 0, M["grey"], bevel=0)
    # Entradas de cable (arriba/abajo) y tornillos
    top = top or [str(1 + 2 * i) for i in range(poles)]
    bottom = bottom or [str(2 + 2 * i) for i in range(poles)]
    for i in range(poles):
        x = -W / 2 + (i + 0.5) * width_per_pole
        m.box(f"Entry Top {i}", 10, 8, 2, x, -14, 42.6, M["hole"], bevel=0.3)
        m.box(f"Entry Bottom {i}", 10, 8, 2, x, -14, -42.6, M["hole"], bevel=0.3)
        m.screw("T", top[i], x, -25.2, 32.5)
        m.screw("B", bottom[i], x, -25.2, -32.5)
    # Ventana de rating (Accent: Unity la tiñe según curva / sensibilidad)
    m.box("Accent", W * 0.55, 0.6, 5, -W * 0.12, -35.1, 15, M["accent"], bevel=0)
    m.box("Label", W * 0.55, 0.4, 8, -W * 0.12, -35.05, 7, M["label"], bevel=0)
    # Palanca: un pivote por polo + barra de unión. Raíz "Lever" desplazada arriba = ON.
    lever = m.empty("Lever", 0, -35, 4)
    lm = M[lever_mat_key]
    if rcd:
        m.box("Toggle", 16, 12, 16, -W / 2 + 18, -5, -10, lm, bevel=2, parent=lever)
        m.box("Test Button", 9, 4, 7, -W / 2 + 18, -1, 12, M["orange"], bevel=1, parent=lever)
    else:
        for i in range(poles):
            x = -W / 2 + (i + 0.5) * width_per_pole
            m.box(f"Toggle{i}", width_per_pole - 6, 10, 14, x, -5, -12, lm, bevel=1.5, parent=lever)
        m.box("Tie Bar", W - 4, 5, 4, 0, -10, -17, lm, bevel=1.2, parent=lever)
    # Lugar del lever en reposo (hueco)
    m.box("Lever Slot", W - 6, 1, 18, 0, -35.2, -10, M["grey"], bevel=0.5)
    return m.root


def build_mcb_3p(col):
    return modular_breaker(col, "MCB_3P", 3)


def build_mcb_1p(col):
    return modular_breaker(col, "MCB_1P", 1)


def build_rcd_4p(col):
    return modular_breaker(col, "RCD_4P", 4, lever_mat_key="blue", rcd=True,
                           top=["1", "3", "5", "N"], bottom=["2", "4", "6", "N"])


def build_contactor(col, name="Contactor"):
    """Contactor tripolar con auxiliar 13-14 y bobina A1-A2 (45 × 74 × 80 mm)."""
    W, H, D = 45, 74, 80
    m = Model(name, col)
    m.box("Body", W, 50, H - 6, 0, 15, 0, M["black"], bevel=1.2)
    m.box("Mount Ears", W + 6, 6, 20, 0, 37, 0, M["black"], bevel=1)
    m.box("Front", W - 2, 30, 30, 0, -24, 0, M["dark"], bevel=1.5)
    labels_t, labels_b = ["1", "3", "5", "13"], ["2", "4", "6", "14"]
    for side, z, labels in (("T", 27, labels_t), ("B", -27, labels_b)):
        m.box(f"Terminal Block {side}", W - 1, 26, 18, 0, -20, z, M["grey_teal"], bevel=1.2)
        for i, lbl in enumerate(labels):
            x = -W / 2 + 5.6 + i * 11.2
            m.cyl(f"Hole_{side}_{lbl}", 4.2, 2, x, -33.2, z, M["hole"], verts=20)
            m.screw(side, lbl, x, -31.2, z, r=2.9, recess=False)
        for i in range(1, 4):
            m.box(f"Rib_{side}{i}", 1.2, 6, 18, -W / 2 + i * 11.2, -36, z, M["grey_teal"], bevel=0.3)
    # Bobina: bornes A1 / A2 retrasados arriba y abajo
    m.box("Coil Top", 12, 10, 8, -W / 2 + 8, 0, 37 + 1, M["dark"], bevel=1)
    m.screw("T", "A1", -W / 2 + 8, -5.2, 37 + 1, r=2.6, recess=False)
    m.box("Coil Bottom", 12, 10, 8, W / 2 - 8, 0, -38, M["dark"], bevel=1)
    m.screw("B", "A2", W / 2 - 8, -5.2, -38, r=2.6, recess=False)
    # Ventana del portacontactos (indicador azul que baja al cerrar) y etiqueta
    m.box("Window", 18, 1, 14, 6, -39.2, 0, M["black"], bevel=0.4)
    m.box("Cap", 12, 3, 8, 6, -40, 2, M["blue"], bevel=0.8)
    m.box("Accent", 14, 0.6, 3, -13, -39.3, 8, M["accent"], bevel=0)
    m.box("Label", 14, 0.4, 10, -13, -39.2, -2, M["label"], bevel=0)
    return m.root


def build_thermal_relay(col):
    """Relé térmico: pernos de cobre arriba (1,3,5), 95-96 al frente, 2-4-6 abajo (45 × 70 × 75 mm)."""
    W, H, D = 45, 70, 75
    m = Model("ThermalRelay", col)
    m.box("Body", W, 45, H, 0, 15, -2, M["black"], bevel=1.2)
    m.box("Front", W - 1, 25, H - 14, 0, -20, -6, M["blue_grey"], bevel=1.5)
    m.box("Bottom Block", W - 1, 30, 14, 0, -17, -30, M["blue_grey"], bevel=1.2)
    for i, lbl in enumerate(["1", "3", "5"]):
        x = -14 + i * 14
        m.cyl(f"Pin Sleeve {lbl}", 3, 12, x, -10, 36, M["black"], axis="Z")
        m.cyl(f"Pin {lbl}", 1.4, 14, x, -10, 48, M["copper"], axis="Z")
        m.screw("T", lbl, x, -11.5, 56, r=2.2, recess=False)
    for i, lbl in enumerate(["2", "4", "6"]):
        m.screw("B", lbl, -14 + i * 14, -32.4, -30, r=3)
    m.screw("T", "95", -14, -32.8, -14, r=2.7)
    m.screw("B", "96", -3, -32.8, -14, r=2.7)
    m.cyl("Stop Button", 3.5, 4, -14, -33.5, 8, M["red"])
    m.cyl("Reset Knob", 4.5, 5, 2, -34, 8, M["blue"])
    m.cyl("Dial", 6, 2, 13, -33, 14, M["grey"])
    m.box("Accent", 22, 0.6, 3, -2, -32.6, 22, M["accent"], bevel=0)
    return m.root


def build_motor_protector(col):
    """Guardamotor (45 × 90 × 80 mm): bornes arriba/abajo, frente claro con OFF rojo y START negro."""
    W, H, D = 45, 90, 80
    m = Model("MotorProtector", col)
    m.box("Body", W, 50, H, 0, 15, 0, M["dark"], bevel=1.5)
    for side, z, labels in (("T", 34, ["1", "3", "5"]), ("B", -34, ["2", "4", "6"])):
        m.box(f"Terminal Block {side}", W - 1, 28, 20, 0, -18, z, M["dark"], bevel=1.2)
        for i, lbl in enumerate(labels):
            m.screw(side, lbl, -14 + i * 14, -32.4, z, r=3)
    m.box("Front Plate", W - 3, 26, 46, 0, -20, 0, M["white"], bevel=1.5)
    m.cyl("Dial", 6.5, 2, -13, -33.6, 10, M["grey_light"])
    m.box("Dial Mark", 1, 0.6, 5, -13, -34.7, 12, M["black"], bevel=0)
    m.box("Stop Button", 11, 6, 16, 1, -35, 4, M["red"], bevel=1.5)
    lever = m.empty("Lever", 14, -34, 4)
    m.box("Start Rocker", 10, 7, 16, 0, -1.5, 0, M["black"], bevel=1.5, parent=lever)
    m.box("Accent", 38, 0.6, 2, 0, -33.1, -16, M["accent"], bevel=0)
    return m.root


def control_block(m, w, h, d):
    """Bloque de contactos negro de un operador de 22 mm (montado en riel)."""
    m.box("Contact Block", w, d - 18, h, 0, 9, 0, M["black"], bevel=1.2)
    m.box("Collar", w - 2, 8, w - 2, 0, -14, 0, M["black"], bevel=1.5)


def build_push_button(col, name, cap_key, normally_open):
    W, H, D = 30, 50, 60
    m = Model(name, col)
    control_block(m, W, H, D)
    t, b = ("13", "14") if normally_open else ("11", "12")
    m.screw("T", t, 0, -18.8, 19, r=2.8)
    m.screw("B", b, 0, -18.8, -19, r=2.8)
    m.cyl("Bezel", 14.5, 6, 0, -20, 0, M["chrome"], verts=32, bevel=0.6)
    cap = m.cyl("Cap", 12.5, 5, 0, -24, 0, M[cap_key], verts=32, bevel=1.0)
    return m.root


def build_emergency_stop(col):
    W, H, D = 40, 50, 70
    m = Model("EmergencyStop", col)
    control_block(m, 30, H, D)
    m.screw("T", "11", 0, -18.8, 19, r=2.8)
    m.screw("B", "12", 0, -18.8, -19, r=2.8)
    m.box("Yellow Plate", 40, 2, 44, 0, -19, 0, M["yellow"], bevel=1)
    m.cyl("Stem", 9, 8, 0, -24, 0, M["black"], verts=24)
    cap = m.empty("Cap", 0, -30, 0)
    m.cyl("Mushroom", 19.5, 8, 0, -1, 0, M["red"], verts=40, parent=cap, r2=17, bevel=2.5)
    return m.root


def build_pilot_light(col, name, lens_key):
    W, H, D = 30, 50, 55
    m = Model(name, col)
    control_block(m, W, H, D)
    m.screw("T", "X1", 0, -18.8, 19, r=2.8)
    m.screw("B", "X2", 0, -18.8, -19, r=2.8)
    m.cyl("Ring", 13.5, 5, 0, -20.5, 0, M["black"], verts=32, bevel=0.8)
    m.cyl("Lens", 11.5, 5, 0, -24.5, 0, M[lens_key], verts=32, bevel=1.5)
    return m.root


def build_selector(col):
    """Selector rotativo de 2 posiciones (0-1), 45 × 60 × 70 mm, manija roja."""
    W, H, D = 45, 60, 70
    m = Model("Selector", col)
    m.box("Body", W, 50, H, 0, 10, 0, M["grey"], bevel=1.5)
    for side, z, labels in (("T", 24, ["1", "3"]), ("B", -24, ["2", "4"])):
        for i, lbl in enumerate(labels):
            m.screw(side, lbl, -10 + i * 20, -15.2, z, r=3)
    m.box("Front Plate", 34, 4, 34, 0, -17, 0, M["black"], bevel=1.5)
    lever = m.empty("Lever", 0, -21, 0)
    m.cyl("Knob", 9, 6, 0, -1, 0, M["red"], verts=28, parent=lever, bevel=1)
    m.box("Handle", 8, 7, 28, 0, -3, 6, M["red"], bevel=2, parent=lever)
    return m.root


def build_vfd(col):
    """Variador de frecuencia compacto para riel DIN (72 × 140 × 120 mm), genérico.
    Arriba L1 L2 L3 (red); abajo U V W (motor) y DI1 COM (orden de marcha)."""
    W, H, D = 72, 140, 120
    m = Model("VFD", col)
    m.box("Body", W, D, H, 0, D / 2 - 20, 0, M["grey_teal"], bevel=2)
    m.box("Front Panel", W - 8, 4, H - 54, 0, -21, 10, M["dark"], bevel=1.5)
    m.box("Accent", W - 8, 1, 4, 0, -23.2, 40, M["accent"], bevel=0)
    m.box("Display Bezel", 50, 2, 20, 0, -23.5, 26, M["black"], bevel=1)
    disp = m.box("Display", 44, 1, 14, 0, -24.6, 26, M["lens_green"], bevel=0.3)
    # Teclado: RUN, STOP/RESET, flechas y PRG
    m.cyl("Key RUN", 5, 3, -16, -24, 4, M["green"], verts=20, bevel=0.6)
    m.cyl("Key STOP", 5, 3, 16, -24, 4, M["red"], verts=20, bevel=0.6)
    for i, (x, z) in enumerate(((0, 10), (0, -2))):
        m.box(f"Key Arrow{i}", 9, 3, 6, x, -24, z, M["grey_light"], bevel=1)
    m.box("Key PRG", 10, 3, 6, 0, -24, -14, M["grey_light"], bevel=1)
    m.cyl("Pot", 6, 4, 0, -24, -28, M["black"], verts=24, bevel=0.6)
    # Rejillas de ventilación en el frente inferior
    for i in range(4):
        m.box(f"Vent{i}", 46, 2, 1.6, 0, -23, -38 - i * 3.2, M["hole"], bevel=0)
    for i, lbl in enumerate(["L1", "L2", "L3"]):
        m.screw("T", lbl, -20 + i * 20, -20.2, 60, r=3)
    for i, lbl in enumerate(["U", "V", "W", "DI1", "COM"]):
        m.screw("B", lbl, -28 + i * 14, -20.2, -60, r=2.8)
    return m.root


def build_duct(col, name, L):
    """Canaleta ranurada de 40 × 40 mm y largo L mm (eje X), genérica.
    Base contra la placa (+Y), paredes laterales con dedos separados por ranuras para sacar los cables,
    y tapa ("Cover") aparte que se coloca al terminar el cableado. El centro de la sección es el origen."""
    m = Model(name, col)
    g = M["grey"]
    m.box("Base", L, 2, 40, 0, 19, 0, g, bevel=0.3)
    pitch, finger = 10.0, 6.0
    n = int(L // pitch)
    x0 = -L / 2 + (L - n * pitch) / 2 + pitch / 2
    for side, z in (("L", 19), ("R", -19)):
        # Franja maciza inferior y dedos hacia el frente (-Y), con la punta levemente ensanchada.
        m.box(f"Wall_{side}", L, 12, 2, 0, 12, z, g, bevel=0.2)
        for i in range(n):
            x = x0 + i * pitch
            m.box(f"Finger_{side}{i}", finger, 28, 2, x, -6, z, g, bevel=0.2)
            m.box(f"Tip_{side}{i}", finger, 2.5, 3.2, x, -19, z - (0.6 if z > 0 else -0.6), g, bevel=0.3)
    cover = m.box("Cover", L, 2, 43, 0, -21.5, 0, g, bevel=0.4)
    return m.root


def build_conveyor(col):
    """Cinta transportadora chica (160 × 56 mm) para la bahía de cargas del tablero, genérica.
    La cinta corre a lo largo de X y mira a -Y (hacia la cámara). Rodillos "Roller{i}" (eje Z), tacos "Cleat{i}"
    que se animan en Unity, y la polea motriz "Drive Pulley" en el extremo -X."""
    m = Model("Conveyor", col)
    L, W = 160, 56
    for side, z in (("L", W / 2 + 3), ("R", -W / 2 - 3)):
        m.box(f"Side Rail {side}", L + 10, 22, 5, 0, 2, z, M["grey"], bevel=0.8)
        for x in (-L / 2 + 10, L / 2 - 10):
            m.box(f"Leg {side}{int(x)}", 8, 14, 6, x, 16, z, M["dark"], bevel=0.6)
    for i in range(7):
        x = -L / 2 + 6 + i * (L - 12) / 6
        m.cyl(f"Roller{i}", 5, W, x, -2, 0, M["chrome"], axis="Z", verts=16, bevel=0.3)
    m.box("Belt", L, 1.5, W - 2, 0, -7.5, 0, M["black"], bevel=0.3)
    for i in range(8):
        m.box(f"Cleat{i}", 3, 2.5, W - 6, -L / 2 + 10 + i * 20, -9.2, 0, M["grey_light"], bevel=0.4)
    m.cyl("Drive Pulley", 9, W + 8, -L / 2 - 2, -2, 0, M["accent"], axis="Z", verts=24, bevel=0.5)
    return m.root


def build_cargo_box(col):
    """Caja de cartón chica que viaja sobre la cinta (30 × 30 × 24 mm)."""
    m = Model("CargoBox", col)
    m.box("Box", 30, 24, 30, 0, 0, 0, M["cardboard"], bevel=1.0)
    m.box("Tape", 6, 0.6, 30.4, 0, -12.2, 0, M["tape"], bevel=0)
    return m.root


def build_heater(col):
    """Calefactor resistivo de la bahía de cargas (120 × 60 mm): tres resistencias "Element{i}" que en Unity se
    ponen al rojo según la corriente, con rejilla protectora."""
    m = Model("Heater", col)
    m.box("Base", 124, 10, 64, 0, 8, 0, M["grey"], bevel=1.0)
    for i, z in enumerate((-18, 0, 18)):
        m.cyl(f"Element{i}", 4.5, 104, 0, -2, z, M["element"], axis="X", verts=16, bevel=0.3)
        for x in (-56, 56):
            m.box(f"Clamp{i}{x}", 8, 8, 12, x, 0, z, M["chrome"], bevel=0.6)
    for i in range(9):
        m.box(f"Guard{i}", 1.6, 1.6, 64, -48 + i * 12, -10, 0, M["chrome"], bevel=0)
    return m.root


def build_fan(col):
    """Ventilador de 4 palas que va en el eje del motor de la bahía (diámetro 70 mm, eje Y)."""
    m = Model("Fan", col)
    hub = m.cyl("Hub", 8, 10, 0, 0, 0, M["dark"], verts=24, bevel=1.0)
    for i in range(4):
        b = m.box(f"Blade{i}", 30, 2, 12, 0, 0, 0, M["accent"], bevel=1.0)
        a = math.radians(i * 90)
        b.location = (math.cos(a) * 0.020, 0, math.sin(a) * 0.020)
        b.rotation_euler = (math.radians(20), -a, 0)
    return m.root


def build_grinder_disc(col):
    """Disco de amoladora con guarda, para el eje del motor de la bahía (diámetro 80 mm, eje Y)."""
    m = Model("GrinderDisc", col)
    m.cyl("Disc", 40, 6, 0, 0, 0, M["abrasive"], verts=40, bevel=0.6)
    m.cyl("Flange", 12, 9, 0, 0, 0, M["chrome"], verts=24, bevel=0.6)
    m.box("Disc Mark", 30, 7, 4, 18, 0, 0, M["grey_light"], bevel=0)
    return m.root


def build_pump_tank(col):
    """Bomba centrífuga chica + tanque transparente (eje de la bomba sobre X, mirando a -X).
    "Water" es una caja que en Unity se escala en X para mostrar el nivel; "Pipe" lleva el agua al tanque."""
    m = Model("PumpTank", col)
    m.cyl("Pump Volute", 22, 26, 0, 0, 0, M["red"], axis="X", verts=32, bevel=1.5)
    m.cyl("Pump Inlet", 8, 20, 0, 0, 26, M["chrome"], verts=16, bevel=0.5)
    m.box("Pipe", 70, 10, 10, 45, 0, -18, M["chrome"], bevel=1.0)
    m.box("Tank Back", 76, 4, 76, 115, 14, 0, M["grey_light"], bevel=1.0)
    for z in (-38, 38):
        m.box(f"Tank Wall {z}", 76, 30, 3, 115, 0, z, M["grey_light"], bevel=0.6)
    for x in (77, 153):
        m.box(f"Tank Side {x}", 3, 30, 76, x, 0, 0, M["grey_light"], bevel=0.6)
    water = m.box("Water", 70, 26, 70, 115, 0, 0, M["water"], bevel=0)
    for i in range(4):
        m.box(f"Tick{i}", 4, 1, 1.4, 79, -15.5, -28 + i * 19, M["black"], bevel=0)
    return m.root


def build_fuse_holder(col):
    """Portafusible seccionable DIN (18 × 85 × 60 mm) con cartucho de vidrio visible."""
    W, H, D = 18, 85, 60
    m = Model("FuseHolder", col)
    m.box("Body", W - 0.4, 40, H, 0, 10, 0, M["white"], bevel=1)
    m.box("Shoulder Top", W - 0.4, 12, 18, 0, -16, 33, M["white"], bevel=1)
    m.box("Shoulder Bottom", W - 0.4, 12, 18, 0, -16, -33, M["white"], bevel=1)
    m.screw("T", "1", 0, -22.2, 33)
    m.screw("B", "2", 0, -22.2, -33)
    carrier = m.empty("Lever", 0, -22, 0)
    m.box("Carrier", W - 2, 16, 46, 0, 0, 0, M["grey_light"], bevel=1.5, parent=carrier)
    m.box("Fuse Window", W - 6, 1, 30, 0, -8.2, 0, M["hole"], bevel=0.3, parent=carrier)
    m.cyl("Fuse Glass", 3, 22, 0, -9, 0, M["glass"], axis="Z", parent=carrier)
    for dz in (-12.5, 12.5):
        m.cyl(f"Fuse Cap {dz}", 3.2, 4, 0, -9, dz, M["chrome"], axis="Z", parent=carrier)
    m.cyl("Fuse Wire", 0.25, 22, 0, -9, 0, M["chrome"], axis="Z", verts=8, parent=carrier)
    m.box("Accent", 10, 0.6, 3, 0, -24.2, 18, M["red"], bevel=0)
    return m.root


def build_terminal_block(col, name, pe=False):
    W, H, D = 6.2, 45, 45
    m = Model(name, col)
    mat_body = M["green"] if pe else M["grey"]
    m.box("Body", W - 0.2, 30, H - 6, 0, 7, 0, mat_body, bevel=0.5)
    m.box("Top", W - 0.2, 18, 10, 0, -12, 15, mat_body, bevel=0.6)
    m.box("Bottom", W - 0.2, 18, 10, 0, -12, -15, mat_body, bevel=0.6)
    m.box("Bridge", W - 0.2, 10, 16, 0, -14, 0, mat_body, bevel=0.6)
    if pe:
        m.box("Accent", W - 0.1, 10.4, 5, 0, -14, 0, M["yellow"], bevel=0)
    else:
        m.box("Accent", W - 0.1, 0.6, 5, 0, -19.2, 0, M["label"], bevel=0)
    lt, lb = ("PE", "PE") if pe else ("1", "2")
    m.screw("T", lt, 0, -21.2, 15, r=2.2, recess=False)
    m.screw("B", lb, 0, -21.2, -15, r=2.2, recess=False)
    return m.root


def build_terminal_strip(col, name, labels):
    """Bornera fija (alimentación o salida): bornes de 8 mm, PE verde-amarillo."""
    w = 8
    W = w * len(labels)
    m = Model(name, col)
    for i, lbl in enumerate(labels):
        x = -W / 2 + (i + 0.5) * w
        pe = lbl == "PE"
        body = M["green"] if pe else (M["blue"] if lbl == "N" else M["grey"])
        m.box(f"Block {lbl}", w - 0.3, 40, 44, x, 2, 0, body, bevel=0.6)
        m.box(f"Cap {lbl}", w - 0.3, 6, 18, x, -20, 6, body, bevel=0.6)
        if pe:
            m.box(f"Stripe {lbl}", w - 0.2, 6.2, 4, x, -20, 6, M["yellow"], bevel=0)
        m.screw("T", lbl, x, -23.2, 10, r=2.6, recess=False)
    m.box("Accent", W - 2, 0.6, 4, 0, -23.2, -8, M["label"], bevel=0)
    return m.root


def build_motor(col):
    """Motor trifásico IEC (~ tamaño 90): carcasa con aletas, caja de bornes, eje y patas. Eje hacia -Y."""
    m = Model("Motor", col)
    L, R = 210, 72
    m.cyl("Frame", R, L, 0, 0, 0, M["motor_blue"], verts=40, bevel=2)
    for i in range(32):
        a = math.radians(i * 360 / 32)
        if math.cos(a - math.radians(90)) > 0.8 or math.cos(a - math.radians(270)) > 0.8:
            continue  # sin aletas bajo la caja de bornes ni entre las patas
        x, z = math.cos(a) * (R + 3.5), math.sin(a) * (R + 3.5)
        m.box(f"Fin{i}", 2.5, L - 30, 8, x, 5, z, M["motor_blue"], bevel=0.6, rot=(0, 90 - math.degrees(a), 0))
    m.cyl("Front Shield", R + 2, 14, 0, -L / 2 - 4, 0, M["motor_blue"], verts=40, bevel=2)
    m.cyl("Fan Cover", R - 2, 50, 0, L / 2 + 22, 0, M["motor_blue"], verts=40, r2=R - 8, bevel=3)
    m.cyl("Shaft", 12, 50, 0, -L / 2 - 33, 0, M["steel"], verts=24)
    m.box("Key", 4, 30, 3, 0, -L / 2 - 40, 12, M["steel"], bevel=0.3)
    m.box("Terminal Box", 90, 90, 40, 0, 0, R + 22, M["motor_blue"], bevel=4)
    m.box("Terminal Lid", 94, 94, 8, 0, 0, R + 46, M["motor_blue"], bevel=3)
    for i, dy in enumerate((-20, 20)):
        m.cyl(f"Gland{i}", 9, 14, 50, dy, R + 22, M["steel"], axis="X", verts=20)
    for x in (-58, 58):
        m.box(f"Foot{x}", 30, 150, 12, x, 0, -R - 10, M["motor_blue"], bevel=2)
        m.box(f"Foot Leg{x}", 16, 120, 20, x * 0.75, 0, -R + 2, M["motor_blue"], bevel=2)
    rotor = m.empty("Rotor", 0, -L / 2 - 33, 0)
    m.box("Shaft Mark", 2, 1, 10, 0, -25.5, 6, M["red"], bevel=0, parent=rotor)
    return m.root


BUILDERS = {
    "MCB_1P": build_mcb_1p,
    "MCB_3P": build_mcb_3p,
    "RCD_4P": build_rcd_4p,
    "Contactor": build_contactor,
    "ThermalRelay": build_thermal_relay,
    "MotorProtector": build_motor_protector,
    "PushButton_Start": lambda c: build_push_button(c, "PushButton_Start", "green", True),
    "PushButton_Stop": lambda c: build_push_button(c, "PushButton_Stop", "red", False),
    "EmergencyStop": build_emergency_stop,
    "PilotLight_Green": lambda c: build_pilot_light(c, "PilotLight_Green", "lens_green"),
    "PilotLight_Red": lambda c: build_pilot_light(c, "PilotLight_Red", "lens_red"),
    "Selector": build_selector,
    "FuseHolder": build_fuse_holder,
    "TerminalBlock": lambda c: build_terminal_block(c, "TerminalBlock"),
    "TerminalBlock_PE": lambda c: build_terminal_block(c, "TerminalBlock_PE", pe=True),
    "SupplyStrip": lambda c: build_terminal_strip(c, "SupplyStrip", ["L1", "L2", "L3", "N", "PE"]),
    "OutputStrip": lambda c: build_terminal_strip(c, "OutputStrip", ["U", "V", "W", "PE"]),
    "Motor": build_motor,
    "VFD": build_vfd,
    "Conveyor": build_conveyor,
    "CargoBox": build_cargo_box,
    "Heater": build_heater,
    "Fan": build_fan,
    "GrinderDisc": build_grinder_disc,
    "PumpTank": build_pump_tank,
    "CableDuct_H": lambda c: build_duct(c, "CableDuct_H", 680),
    "CableDuct_V": lambda c: build_duct(c, "CableDuct_V", 560),
}


def build_all(spacing=0.1):
    """Construye todas las piezas en colecciones separadas, en fila para la vista general."""
    roots = {}
    x = 0.0
    for name, fn in BUILDERS.items():
        col = clear_collection(name)
        root = fn(col)
        root.location.x = 0
        roots[name] = root
    return roots
