"""
The city's own street models, for what the Model-Storage collection didn't have: made here, and added to it.

    python make.py                        all of them
    python make.py "Delivery van" …       just these
    DRAFT=1 python make.py …              small textures and a picture in DRAFT_TO, nothing saved to the collection

Each goes into the collection the way everything else there is kept: Assets/Models/RE4R/<name>/ with its FBX, material,
textures, catalogue card and Blender file. bring.py then takes it into the game like any other.
"""
import hashlib
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "Blender")]

WHITE, RED, BLACK = (232, 230, 222, 255), (168, 30, 26, 255), (18, 18, 20, 255)
GAP = (14, 13, 13, 255)

# ---------------------------------------------------------------------------------------------- vans


def van_body(t, body_paint, low_paint):
    """Panel van, 4.9 × 1.95 m and 2.2 m tall, facing z. What it's solid as is RE4StreetProps.Van."""
    from street import box, cut, grown, inflate, lathe, move, paint, panel_front, panel_side, rod, shaped, wheel  # noqa: F401
    dark = paint("trim", (0.022, 0.022, 0.024), 0.62, dirt=0.6, wear=0.25, chip=(0.1, 0.1, 0.1), high=2.2, streaks=0.2)
    glass = paint("glass", (0.012, 0.016, 0.019), 0.12, dirt=0.35, wear=0, high=2.2, streaks=0.5, dust=0.5, fade=0)
    steel = paint("steel", (0.30, 0.30, 0.29), 0.38, 0.9, rust=0.4, dirt=0.5, high=0.8)
    tyre = paint("tyre", (0.018, 0.018, 0.019), 0.85, dirt=0.7, wear=0, high=0.7, streaks=0)
    lamp = paint("lamp", (0.42, 0.44, 0.44), 0.14, 0.3, dirt=0.3, wear=0, high=1.2, streaks=0.2, fade=0)
    red = paint("rear", (0.30, 0.012, 0.010), 0.2, dirt=0.35, wear=0, high=1.4, fade=0)
    amber = paint("amber", (0.50, 0.17, 0.012), 0.2, dirt=0.35, wear=0, high=1.4, fade=0)

    def narrow(y, z):
        k = 1.0 - 0.055 * max(0.0, (y - 1.15) / 1.05) ** 1.4 - 0.05 * max(0.0, (0.75 - y) / 0.4) ** 2
        k -= 0.10 * max(0.0, (z - 1.5) / 0.95) ** 2 + 0.02 * max(0.0, (-1.9 - z) / 0.5) ** 2
        return k

    side_view = [(-2.40, 0.34, 0.04), (-2.42, 1.0, 0.0), (-2.34, 2.17, 0.10), (0.75, 2.20, 0.5), (1.24, 2.11, 0.14), (1.90, 1.24, 0.05), (2.36, 1.05, 0.12), (2.44, 0.84, 0.05), (2.44, 0.34, 0.05)]
    ys = (0.45, 0.6, 0.78, 1.0, 1.15, 1.45, 1.75, 1.95)
    body = shaped(side_view, 1.92, narrow, ys, (-2.2, -1.9, 1.5, 1.75, 2.0, 2.2), 0.055, 2)
    arches = [(1.56, 0.37), (-1.50, 0.37)]
    cut(body, *[rod(0.35, z, s * 0.62, s * 1.2, r + 0.045, 22, "x") for z, r in arches for s in (-1, 1)])
    in_arch = lambda x, y, z: abs(x) < 0.90 and any((y - 0.35) ** 2 + (z - az) ** 2 < (r + 0.055) ** 2 for az, r in arches)
    under = lambda x, y, z: y < 0.36 and abs(x) < 0.9
    # Glass, with its rubber
    screen = [(-0.70, 1.33, 0.09), (0.70, 1.33, 0.09), (0.63, 2.03, 0.10), (-0.63, 2.03, 0.10)]
    t.put(panel_front(body, grown(screen, 0.035), 0.004, 1.15, 2.1), dark)
    t.put(panel_front(body, screen, 0.009, 1.15, 2.1), glass)
    door = [(0.62, 1.27, 0.05), (1.70, 1.27, 0.05), (1.30, 1.90, 0.07), (0.62, 1.94, 0.07)]
    for s in (-1, 1):
        t.put(panel_side(body, grown(door, 0.028), 0.004, s), dark)
        t.put(panel_side(body, door, 0.009, s), glass)
        t.put(panel_side(body, [(-2.05, 0.60, 0.02), (0.42, 0.60, 0.02), (0.42, 0.68, 0.02), (-2.05, 0.68, 0.02)], 0.022, s), dark)       # rubbing strips
        t.put(panel_side(body, [(0.55, 0.60, 0.02), (1.08, 0.60, 0.02), (1.08, 0.68, 0.02), (0.55, 0.68, 0.02)], 0.022, s), dark)
        t.put(box(s * 0.965, 1.055, 0.72, 0.030, 0.035, 0.15), dark)                                                      # handles
        t.put(box(s * 0.965, 1.055, -0.92, 0.030, 0.035, 0.15), dark)
        t.put(box(s * 0.945, 1.44, -0.95, 0.03, 0.035, 2.15), dark)                                                       # the sliding door's rail
        t.put(move(box(0, 0, 0, 0.11, 0.27, 0.13), (s * 1.045, 1.42, 1.50), yaw=s * 12), dark)
        t.put(box(s * 0.965, 1.33, 1.50, 0.10, 0.035, 0.05), dark)
    backs = [[(-0.72, 1.30, 0.06), (-0.07, 1.30, 0.06), (-0.07, 1.90, 0.06), (-0.70, 1.90, 0.06)]]
    backs.append([(-a, b, r) for a, b, r in backs[0]])
    for w in backs:
        t.put(panel_front(body, grown(w, 0.03), 0.004, -2.7, -2.1), dark)
        t.put(panel_front(body, w, 0.009, -2.7, -2.1), glass)
    # Nose
    t.put(box(0, 0.47, 2.44, 1.72, 0.21, 0.13), dark)
    t.put(box(0, 0.80, 2.425, 0.80, 0.13, 0.05), dark)
    for k in range(4):
        t.put(box(0, 0.755 + k * 0.030, 2.455, 0.78, 0.009, 0.012), steel)
    for s in (-1, 1):
        t.put(lathe([(0, 0.112), (0.045, 0.104), (0.045, 0.086)], s * 0.60, 0.81, 18, "z", 2.40), dark)
        t.put(lathe([(0, 0.0), (0, 0.088), (0.030, 0.082), (0.044, 0.05), (0.048, 0)], s * 0.60, 0.81, 18, "z", 2.40), lamp)
        t.put(box(s * 0.80, 0.80, 2.38, 0.11, 0.12, 0.07), amber)
        t.put(box(s * 0.80, 1.02, -2.43, 0.13, 0.46, 0.05), red)
        t.put(box(s * 0.80, 1.17, -2.436, 0.128, 0.10, 0.05), amber)
        t.put(move(box(0, 0, 0, 0.012, 0.50, 0.020), (s * 0.30 - 0.12, 1.33 + 0.02, 1.845), pitch=0, roll=-78), dark)
        t.put(box(s * 0.045, 1.10, -2.435, 0.025, 0.20, 0.03), dark)
    t.put(box(0, 0.46, -2.44, 1.74, 0.18, 0.13), dark)
    t.put(box(0, 0.33, -2.43, 1.2, 0.05, 0.16), steel)
    for z, r in arches:
        for s in (-1, 1):
            ty, hub = wheel(s * 0.83, 0.34, z, 0.34, 0.21, s)
            t.put(ty, tyre)
            t.put(hub, steel)
        t.put(rod(0.34, z, -0.8, 0.8, 0.05, 8, "x"), dark)
    t.put(box(0, 0.30, 0, 1.3, 0.12, 4.3), dark)
    t.put(body, body_paint, (low_paint, lambda x, y, z: in_arch(x, y, z) or under(x, y, z)))
    return dark, steel, glass


def van_lines(s, back=False):
    """The gaps round a van's doors, and its fuel flap."""
    if back:
        s.line([(0, 0.42), (0, 2.10)], 0.012, GAP)
        for k in (-1, 1):
            s.line([(k * 0.86, 0.50), (k * 0.86, 1.30), (k * 0.80, 2.04), (0, 2.09)], 0.010, GAP)
            s.line([(0, 0.55), (k * 0.86, 0.55)], 0.010, GAP)
        return
    s.line([(0.53, 0.45), (0.53, 1.99), (1.28, 1.95), (1.83, 1.23), (1.83, 0.86), (1.60, 0.80), (1.18, 0.70), (1.08, 0.45), (0.53, 0.45)], 0.012, GAP)
    if s.face == "left":
        s.line([(0.47, 0.45), (0.47, 2.0), (-0.98, 2.02), (-0.98, 0.45), (0.47, 0.45)], 0.012, GAP)
    else:
        s.line([(0.47, 0.45), (0.47, 2.0)], 0.008, GAP)
        s.line([(-1.62, 0.95), (-1.42, 0.95), (-1.42, 1.14), (-1.62, 1.14), (-1.62, 0.95)], 0.008, GAP)
    s.line([(1.95, 1.20), (2.36, 1.02)], 0.008, GAP)


def delivery_van():
    from street import Sheet, Thing, font, paint
    t = Thing("Delivery van")
    sheets = []
    green, gold = (26, 58, 44, 255), (196, 160, 84, 255)
    for f in ("left", "right"):
        s = Sheet(f, -2.45, 2.46, 0.34, 2.22)
        s.rect(-2.45, 0.34, 2.46, 0.72, green)
        s.line([(-2.45, 0.755), (2.46, 0.755)], 0.022, gold)
        s.text("TALLOW & SONS", -0.98, 1.62, 0.25, green, narrow=True)
        s.text("FAMILY BAKERS", -0.98, 1.22, 0.115, green)
        s.text("FRESH TO YOUR DOOR SINCE 1931", -0.98, 1.03, 0.062, gold)
        s.line([(-2.05, 1.32), (0.10, 1.32)], 0.010, gold)
        van_lines(s)
        sheets.append(s)
    b = Sheet("back", -0.98, 0.98, 0.34, 2.22)
    b.rect(-0.98, 0.34, 0.98, 0.72, green)
    b.text("TALLOW", -0.43, 1.12, 0.12, green, narrow=True)
    b.text("& SONS", 0.43, 1.12, 0.12, green, narrow=True)
    b.text("HOW IS MY DRIVING?", 0.0, 0.64, 0.055, gold)
    b.text("WASH ME", -0.42, 0.86, 0.13, (225, 220, 205, 150), tilt=7, face=font(46, False))
    van_lines(b, True)
    n = Sheet("front", -0.98, 0.98, 0.34, 2.22)
    n.text("TALLOW & SONS", 0, 0.965, 0.085, green, narrow=True)
    sheets += [b, n]
    cream = paint("body", (0.50, 0.44, 0.32), 0.38, rust=0.55, dirt=0.75, wear=0.45, sheets=sheets, high=2.2, low=0.3, fade=0.15)
    low = paint("under", (0.03, 0.028, 0.026), 0.9, rust=0.5, dirt=0.8, wear=0, high=2.2)
    van_body(t, cream, low)
    return t, dict(tex=2048, category="Vehicles", tags=["van", "street"], high=2.2)


def works_van():
    from street import Sheet, Thing, font, paint
    t = Thing("Works van")
    sheets = []
    pale = (206, 202, 186, 255)
    for f in ("left", "right"):
        s = Sheet(f, -2.45, 2.46, 0.34, 2.22)
        s.text("R. MASON", -1.02, 1.68, 0.15, pale, narrow=True)
        s.text("ROOFING · DRAINS · GENERAL REPAIRS", -1.02, 1.25, 0.066, pale, narrow=True)
        van_lines(s)
        sheets.append(s)
    b = Sheet("back", -0.98, 0.98, 0.34, 2.22)
    b.text("NO TOOLS ARE LEFT IN THIS", 0.0, 1.17, 0.048, pale)
    b.text("VEHICLE OVERNIGHT", 0.0, 1.08, 0.048, pale)
    b.text("ALSO AVAILABLE IN BLUE", -0.42, 0.86, 0.075, (200, 196, 182, 150), tilt=5, face=font(26, False))
    van_lines(b, True)
    sheets.append(b)
    blue = paint("body", (0.045, 0.075, 0.115), 0.40, rust=0.75, dirt=0.8, wear=0.6, sheets=sheets, high=2.2, low=0.3, fade=0.3)
    low = paint("under", (0.03, 0.028, 0.026), 0.9, rust=0.5, dirt=0.8, wear=0, high=2.2)
    van_body(t, blue, low)
    return t, dict(tex=2048, category="Vehicles", tags=["van", "street"], high=2.2)


def ambulance():
    from street import Sheet, Thing, box, lathe, paint  # noqa: F401
    t = Thing("Ambulance")
    sheets = []
    orange, blue = (196, 62, 18, 255), (24, 52, 110, 255)
    for f in ("left", "right"):
        s = Sheet(f, -2.45, 2.46, 0.34, 2.22)
        s.rect(-2.45, 0.80, 2.46, 1.10, orange)
        s.line([(-2.45, 1.135), (2.46, 1.135)], 0.020, blue)
        s.line([(-2.45, 0.765), (2.46, 0.765)], 0.020, blue)
        s.text("AMBULANCE", -0.98, 1.68, 0.21, blue, narrow=True)
        s.text("COUNTY EMERGENCY SERVICE", -0.98, 1.25, 0.078, blue)
        s.text("UNIT 9", 0.95, 0.95, 0.13, WHITE, narrow=True)
        s.text("DO NOT OPEN", -0.98, 0.95, 0.24, (16, 15, 14, 235), tilt=4 if f == "left" else -5)
        van_lines(s)
        sheets.append(s)
    b = Sheet("back", -0.98, 0.98, 0.34, 2.22)
    for k in range(-6, 8):                                              # chevrons
        a = k * 0.30
        for e in (-1, 1):
            b.shape([(e * a, 0.50), (e * (a + 0.15), 0.50), (e * (a + 0.15 - 0.42), 0.92), (e * (a - 0.42), 0.92)], orange if e * a > 0 or k > 0 else (0, 0, 0, 0))
    b.text("AMBULANCE", 0, 1.12, 0.15, blue, narrow=True)
    van_lines(b, True)
    n = Sheet("front", -0.98, 0.98, 0.34, 2.22)
    n.text("AMBULANCE", 0, 0.965, 0.10, orange, narrow=True, mirror_=True)
    sheets += [b, n]
    white = paint("body", (0.56, 0.56, 0.53), 0.36, rust=0.35, dirt=0.75, wear=0.4, sheets=sheets, high=2.2, low=0.3, fade=0.1)
    low = paint("under", (0.03, 0.028, 0.026), 0.9, rust=0.5, dirt=0.8, wear=0, high=2.2)
    dark, steel, _ = van_body(t, white, low)
    blue_glass = paint("beacon", (0.012, 0.05, 0.30), 0.12, dirt=0.3, wear=0, high=2.4, fade=0, dust=0.2)
    t.put(box(0, 2.215, 0.85, 1.30, 0.035, 0.24), dark)
    for x in (-0.50, 0.50):
        t.put(lathe([(0, 0), (0, 0.085), (0.10, 0.080), (0.135, 0.055), (0.145, 0)], x, 0.85, 16, "y", 2.23), blue_glass)
    t.put(box(0, 2.275, 0.85, 0.72, 0.085, 0.20), white)
    t.put(box(0, 2.20, -2.20, 0.30, 0.07, 0.16), dark)
    t.put(lathe([(0, 0), (0, 0.075), (0.09, 0.070), (0.115, 0.045), (0.12, 0)], 0, -2.20, 14, "y", 2.23), blue_glass)
    return t, dict(tex=2048, category="Vehicles", tags=["van", "street", "emergency"], high=2.35)


# ---------------------------------------------------------------------------------------------- bus


def abandoned_bus():
    """City bus, 10.6 × 2.5 m and 3 m tall, facing z. What it's solid as is RE4StreetProps.Bus."""
    from street import Sheet, Thing, box, cut, grown, lathe, move, paint, panel_front, panel_side, rod, shaped, wheel
    t = Thing("Abandoned bus")
    red, cream = (132, 26, 22, 255), (206, 194, 160, 255)
    doors = [(3.55, 4.62), (-0.55, 0.62)]
    sheets = []
    for f in ("left", "right"):
        s = Sheet(f, -5.36, 5.40, 0.30, 3.05, 190)
        s.rect(-5.36, 1.16, 5.40, 1.30, cream)
        s.rect(-5.36, 2.42, 5.40, 2.74, cream)
        s.line([(-5.36, 1.335), (5.40, 1.335)], 0.012, cream)
        s.text("CITY TRANSPORT", -1.6 if f == "left" else -2.5, 0.98, 0.15, cream, narrow=True)
        s.text("63", 4.95, 0.98, 0.17, cream)
        for z in range(-5, 6):
            s.line([(z + 0.02, 0.36), (z + 0.02, 1.15)], 0.007, GAP)
        for z0, z1 in ((-4.7, -3.6), (-3.55, -2.6)):                    # engine and locker flaps
            s.line([(z0, 0.45), (z1, 0.45), (z1, 1.05), (z0, 1.05), (z0, 0.45)], 0.010, GAP)
        s.text("GOD HELP US", 2.3 if f == "left" else -3.6, 1.90, 0.52, (214, 208, 190, 225), tilt=5 if f == "left" else -4, narrow=True)
        sheets.append(s)
    n = Sheet("front", -1.28, 1.28, 0.30, 3.05, 190)
    n.rect(-1.28, 1.16, 1.28, 1.30, cream)
    n.text("63", -0.85, 1.02, 0.15, cream)
    b = Sheet("back", -1.28, 1.28, 0.30, 3.05, 190)
    b.rect(-1.28, 1.16, 1.28, 1.30, cream)
    b.line([(-0.85, 0.50), (0.85, 0.50), (0.85, 1.12), (-0.85, 1.12), (-0.85, 0.50)], 0.012, GAP)
    for k in range(9):
        b.line([(-0.6, 0.60 + k * 0.05), (0.6, 0.60 + k * 0.05)], 0.016, GAP)
    sheets += [n, b]
    body_paint = paint("body", (0.235, 0.022, 0.018), 0.40, rust=0.62, dirt=0.8, wear=0.5, sheets=sheets, high=3.0, low=0.25, fade=0.2)
    dark = paint("trim", (0.022, 0.022, 0.024), 0.6, dirt=0.6, wear=0.25, chip=(0.1, 0.1, 0.1), high=3.0, streaks=0.2)
    glass = paint("glass", (0.013, 0.017, 0.019), 0.10, dirt=0.4, wear=0, high=3.0, streaks=0.75, dust=0.5, fade=0)
    steel = paint("steel", (0.30, 0.30, 0.29), 0.4, 0.9, rust=0.5, dirt=0.5, high=1.0)
    tyre = paint("tyre", (0.018, 0.018, 0.019), 0.85, dirt=0.7, wear=0, high=0.9, streaks=0)
    lamp = paint("lamp", (0.42, 0.44, 0.44), 0.14, 0.3, dirt=0.3, wear=0, high=1.2, streaks=0.2, fade=0)
    rear = paint("rear", (0.30, 0.012, 0.010), 0.2, dirt=0.35, wear=0, high=1.4, fade=0)
    amber = paint("amber", (0.50, 0.17, 0.012), 0.2, dirt=0.35, wear=0, high=1.4, fade=0)
    under = paint("under", (0.03, 0.028, 0.026), 0.9, rust=0.4, dirt=0.8, wear=0, high=3.0)
    blind_sheet = Sheet("front", -0.80, 0.80, 2.50, 2.82, 420)
    blind_sheet.text("63  NOT IN SERVICE", 0, 2.66, 0.135, (214, 176, 70, 255), narrow=True)
    blind = paint("blind", (0.012, 0.012, 0.012), 0.35, dirt=0.3, wear=0, sheets=[blind_sheet], high=3.0, fade=0, streaks=0.2)

    def narrow(y, z):
        k = 1.0 - 0.10 * max(0.0, (y - 1.4) / 1.6) ** 2.2 - 0.03 * max(0.0, (0.6 - y) / 0.3)
        return k - 0.07 * max(0.0, (abs(z) - 4.75) / 0.6) ** 2

    body = shaped([(-5.34, 0.36, 0.05), (-5.36, 1.4), (-5.24, 2.99, 0.22), (5.16, 3.01, 0.24), (5.40, 1.35, 0.1), (5.38, 0.36, 0.08)], 2.50, narrow, (0.6, 1.0, 1.4, 1.9, 2.3, 2.65), (-5.1, -4.75, 4.75, 5.0, 5.2), 0.09, 3)
    arches = [(3.05, 0.48), (-2.05, 0.48)]
    cut(body, *[rod(0.47, z, s * 0.80, s * 1.5, r + 0.05, 24, "x") for z, r in arches for s in (-1, 1)])
    in_arch = lambda x, y, z: y < 0.37 or abs(x) < 1.18 and any((y - 0.47) ** 2 + (z - az) ** 2 < (r + 0.06) ** 2 for az, r in arches)
    # Windows; doors on the kerb side
    bays = [(-5.02, -3.94), (-3.84, -2.76), (-2.66, -1.58), (-1.48, -0.66), (0.74, 1.82), (1.92, 2.70), (2.78, 3.46)]
    for s in (-1, 1):
        row = list(bays) if s > 0 else [(-5.02, -3.94), (-3.84, -2.76), (-2.66, -1.58), (-1.48, -0.40), (-0.30, 0.78), (0.88, 1.96), (2.06, 3.14), (3.24, 3.98), (4.06, 4.80)]
        for a, b_ in row:
            w = [(a, 1.44, 0.07), (b_, 1.44, 0.07), (b_, 2.38, 0.07), (a, 2.38, 0.07)]
            t.put(panel_side(body, grown(w, 0.03), 0.004, s, reach=1.8), dark)
            t.put(panel_side(body, w, 0.009, s, reach=1.8), glass)
            t.put(box(s * 1.232, 2.10, (a + b_) / 2, 0.02, 0.022, b_ - a - 0.03), dark)
        t.put(box(s * 1.262, 0.72, 0.5, 0.02, 0.05, 3.9), steel)
        t.put(box(s * 1.262, 0.72, -3.95, 0.02, 0.05, 2.3), steel)
    for a, b_ in doors:
        m = (a + b_) / 2
        t.put(panel_side(body, [(a - 0.05, 0.40, 0.03), (b_ + 0.05, 0.40, 0.03), (b_ + 0.05, 2.46, 0.06), (a - 0.05, 2.46, 0.06)], 0.006, 1, reach=1.8), dark)
        for c, d in ((a, m - 0.02), (m + 0.02, b_)):
            t.put(panel_side(body, [(c + 0.05, 0.62, 0.05), (d - 0.05, 0.62, 0.05), (d - 0.05, 2.36, 0.05), (c + 0.05, 2.36, 0.05)], 0.013, 1, reach=1.8), glass)
            t.put(box(1.262, 1.42, (c + d) / 2, 0.02, 0.05, d - c - 0.09), steel)
    # Ends
    ws = [(-1.08, 1.34, 0.12), (1.08, 1.34, 0.12), (1.02, 2.40, 0.12), (-1.02, 2.40, 0.12)]
    t.put(panel_front(body, grown(ws, 0.035), 0.005, 4.6, 5.7), dark)
    t.put(panel_front(body, ws, 0.010, 4.6, 5.7), glass)
    t.put(box(0, 1.87, 5.352, 0.05, 1.06, 0.03, pitch=-7), dark)
    t.put(panel_front(body, [(-0.84, 2.48, 0.03), (0.84, 2.48, 0.03), (0.84, 2.84, 0.03), (-0.84, 2.84, 0.03)], 0.012, 4.6, 5.7), blind)
    rw = [(-0.85, 1.50, 0.10), (0.85, 1.50, 0.10), (0.80, 2.34, 0.10), (-0.80, 2.34, 0.10)]
    t.put(panel_front(body, grown(rw, 0.035), 0.005, -5.7, -4.8), dark)
    t.put(panel_front(body, rw, 0.010, -5.7, -4.8), glass)
    for z, d in ((5.42, 1), (-5.39, -1)):
        t.put(box(0, 0.50, z - d * 0.02, 2.36, 0.22, 0.12), dark)
    for s in (-1, 1):
        t.put(lathe([(0, 0.0), (0, 0.105), (0.030, 0.098), (0.045, 0.06), (0.050, 0)], s * 0.86, 0.83, 18, "z", 5.375), lamp)
        t.put(lathe([(0, 0.0), (0, 0.075), (0.030, 0.070), (0.042, 0)], s * 0.62, 0.83, 14, "z", 5.375), lamp)
        t.put(box(s * 1.08, 0.83, 5.33, 0.10, 0.13, 0.08), amber)
        t.put(box(s * 1.05, 0.90, -5.35, 0.13, 0.40, 0.05), rear)
        t.put(move(box(0, 0, 0, 0.10, 0.36, 0.20), (s * 1.36, 2.15, 5.30)), dark)
        t.put(box(s * 1.26, 2.30, 5.26, 0.22, 0.03, 0.03), dark)
        t.put(move(box(0, 0, 0, 0.018, 0.75, 0.03), (s * 0.42, 1.50, 5.415), roll=-s * 62), dark)
    t.put(box(0.0, 3.03, -3.7, 1.5, 0.14, 1.9), body_paint)
    for z in (-0.6, 2.4):
        t.put(box(0, 3.025, z, 0.75, 0.06, 0.65), dark)
    for z, r in arches:
        for s in (-1, 1):
            ty, hub = wheel(s * 1.06, 0.47, z, 0.47, 0.28, s, 24)
            t.put(ty, tyre)
            t.put(hub, steel)
        t.put(rod(0.47, z, -1.0, 1.0, 0.08, 8, "x"), dark)
    t.put(box(0, 0.36, 0.3, 1.7, 0.14, 9.6), under)
    t.put(body, body_paint, (under, in_arch))
    return t, dict(tex=2048, category="Vehicles", tags=["bus", "street"], high=3.0)


# ---------------------------------------------------------------------------------------------- street works


def builders_skip():
    """A skip of rubble, 3.6 × 1.75 m and 1.2 m tall (the rubble a little more), its long side along z."""
    import random
    from street import Sheet, Thing, box, cut, front, lathe, move, paint, side
    t = Thing("Builder's skip")
    sheets = []
    for f in ("left", "right"):
        s = Sheet(f, -1.9, 1.9, 0, 1.3)
        s.text("HOBB & CO", 0, 0.92, 0.088, (30, 28, 24, 255), narrow=True)          # (between the ribs)
        s.text("SKIP HIRE", 0, 0.79, 0.088, (30, 28, 24, 255), narrow=True)
        s.text("NO HOT ASHES", 0, 0.66, 0.050, (30, 28, 24, 255), narrow=True)
        sheets.append(s)
    yellow = paint("skip", (0.46, 0.24, 0.025), 0.5, rust=0.9, dirt=0.6, wear=0.8, chip=(0.13, 0.06, 0.03), sheets=sheets, high=1.2, streaks=0.9)
    rub = paint("rubble", (0.26, 0.24, 0.215), 0.95, dirt=0.2, wear=0, high=1.4, streaks=0, bumps=0.05, bump_size=9, vary=0.3)
    brick = paint("brick", (0.24, 0.075, 0.042), 0.92, dirt=0.3, wear=0, high=1.4, streaks=0, bumps=0.006, vary=0.25)
    wood = paint("wood", (0.20, 0.13, 0.075), 0.85, dirt=0.4, wear=0, high=1.4, streaks=0, bumps=0.004, vary=0.25)
    hull = side([(-1.78, 1.16), (1.78, 1.16), (1.18, 0.10), (-1.18, 0.10)], 1.66)
    for v in hull.data.vertices:
        v.co.x *= 1.0 if v.co.z > 0.6 else 0.93
    hole = side([(-1.76, 1.30), (1.76, 1.30), (1.14, 0.18), (-1.14, 0.18)], 1.58)
    for v in hole.data.vertices:
        v.co.x *= 1.0 if v.co.z > 0.6 else 0.91
    t.put(cut(hull, hole), yellow)
    for s in (-1, 1):
        t.put(box(s * 0.85, 1.16, 0, 0.09, 0.08, 3.60), yellow)
        t.put(box(0, 1.16, s * 1.80, 1.78, 0.08, 0.08), yellow)
        for z in (-0.95, -0.32, 0.32, 0.95):
            t.put(move(box(0, 0, 0, 0.055, 0.98, 0.08), (s * 0.825, 0.63, z), roll=-s * 3.4), yellow)
        for z in (-0.72, 0.72):                                         # lifting lugs
            t.put(lathe([(0, 0.055), (0.10, 0.055), (0.105, 0.075), (0.125, 0.075), (0.125, 0)], 0.80, z, 12, "x", s * 0.84 if s > 0 else -0.965) if s > 0 else
                  move(lathe([(0, 0.055), (0.10, 0.055), (0.105, 0.075), (0.125, 0.075), (0.125, 0)], 0.80, z, 12, "x", 0.84), scale=(-1, 1, 1)), yellow)
        t.put(box(s * 0.55, 0.05, 0, 0.14, 0.10, 2.3), yellow)
    # Rubble: a heap, and what's sticking out of it
    from street import loose_heap
    r = random.Random(4)
    t.put(loose_heap(1.56, 3.30, 0.92, 0.40, 14, 26, 3), rub)
    for k in range(46):
        z, x = r.uniform(-1.45, 1.45), r.uniform(-0.62, 0.62)
        h = 0.98 + 0.33 * max(0.0, 1 - (z / 1.6) ** 2) * max(0.0, 1 - (x / 0.8) ** 2)
        b = box(0, 0, 0, 0.215, 0.065, 0.1025) if k % 3 else box(0, 0, 0, r.uniform(0.12, 0.34), r.uniform(0.05, 0.14), r.uniform(0.12, 0.28))
        t.put(move(b, (x, h, z), pitch=r.uniform(-50, 50), yaw=r.uniform(0, 180), roll=r.uniform(-40, 40)), brick if k % 3 else rub)
    for at, ln, p, y, w in (((0.25, 1.36, 0.3), 2.5, -13, 22, 0.14), ((-0.30, 1.33, -0.5), 2.0, 10, -30, 0.10), ((0.1, 1.30, -0.9), 1.6, -20, 75, 0.18)):
        t.put(move(box(0, 0, 0, w, 0.028, ln), at, pitch=p, yaw=y), wood)
    return t, dict(tex=1024, category="Props", tags=["street", "building site"], high=1.5)


def concrete_barrier():
    """A length of road barrier: 2 m along x, 0.6 m deep, 0.82 m tall. They hook together at the ends."""
    from street import Sheet, Thing, box, cut, kit, move, paint, side
    t = Thing("Concrete barrier")
    sheets = []
    for f in ("front", "back"):
        s = Sheet(f, -1.0, 1.0, 0, 0.85)
        for k in range(-5, 6):
            s.shape([(k * 0.4, 0.40), (k * 0.4 + 0.2, 0.40), (k * 0.4 + 0.38, 0.62), (k * 0.4 + 0.18, 0.62)], (168, 118, 18, 225))
        if f == "front":
            s.text("CLOSED", 0.20, 0.38, 0.27, (120, 14, 10, 220), tilt=5, narrow=True)
        sheets.append(s)
    gray = paint("concrete", (0.30, 0.285, 0.26), 0.9, dirt=0.65, wear=0, sheets=sheets, high=0.82, streaks=0.9, bumps=0.004, bump_size=55, vary=0.22)
    steel = paint("steel", (0.12, 0.08, 0.05), 0.7, 0.6, rust=1.0, high=0.8)
    # The section stands across z, so make it along x and turn it
    b = side([(-0.30, 0), (-0.30, 0.09, 0.02), (-0.155, 0.31, 0.05), (-0.085, 0.80, 0.03), (0.085, 0.80, 0.03), (0.155, 0.31, 0.05), (0.30, 0.09, 0.02), (0.30, 0)], 1.96)
    cut(b, *[box(x, 0, 0, 0.30, 0.14, 1) for x in (-0.52, 0.52)])
    kit._bevel(b, 0.018, 2, 30)
    # Knocks: lumps out of the edges
    knocks = [((-0.95, 0.78, 0.10), 0.13, 20), ((0.42, 0.81, -0.09), 0.10, 50), ((0.96, 0.16, 0.27), 0.13, 35)]
    cut(b, *[move(box(0, 0, 0, w, w, w), at, pitch=a, yaw=a * 1.7, roll=a * 0.6) for at, w, a in knocks])
    t.put(b, gray)
    for x in (-0.5, 0.5):
        t.put(kit.wire([(x - 0.09, 0.79, 0), (x - 0.085, 0.86, 0), (x + 0.085, 0.86, 0), (x + 0.09, 0.79, 0)], 0.010, 8, 3), steel)
    for y in (0.25, 0.60):
        for e in (-1, 1):
            t.put(kit.wire([(e * 0.96, y, -0.04), (e * 1.015, y, -0.03), (e * 1.015, y, 0.03), (e * 0.96, y, 0.04)], 0.009, 6, 2), steel)
    return t, dict(tex=1024, category="Props", tags=["street", "road works"], high=0.86)


def quarantine_board():
    """A notice on a stand: 1.2 m wide, 1.9 m tall, facing z."""
    from street import Sheet, Thing, box, move, paint
    t = Thing("Quarantine sign")
    s = Sheet("front", -0.60, 0.60, 0.80, 1.90, 700)
    s.rect(-0.60, 0.80, 0.60, 1.90, (222, 214, 190, 255))
    s.rect(-0.60, 1.58, 0.60, 1.90, (150, 24, 18, 255))
    s.text("QUARANTINE", 0, 1.74, 0.155, (238, 232, 214, 255), narrow=True)
    s.text("NO ENTRY", 0, 1.43, 0.17, BLACK, narrow=True)
    s.text("BEYOND THIS POINT", 0, 1.27, 0.068, BLACK)
    s.line([(-0.52, 1.19), (0.52, 1.19)], 0.010, BLACK)
    for i, w in enumerate(("RESIDENTS MUST STAY INDOORS.", "BOIL ALL WATER. DO NOT APPROACH", "THE SICK. PATROLS WILL FIRE", "WITHOUT WARNING.")):
        s.text(w, 0, 1.12 - i * 0.068, 0.040, BLACK)
    s.line([(-0.585, 0.815), (0.585, 0.815), (0.585, 1.885), (-0.585, 1.885), (-0.585, 0.815)], 0.012, BLACK)
    board = paint("board", (0.42, 0.40, 0.34), 0.6, rust=0.35, dirt=0.45, wear=0.4, sheets=[s], high=1.9, low=0.7, streaks=0.8, fade=0)
    steel = paint("steel", (0.10, 0.10, 0.10), 0.55, 0.5, rust=0.8, dirt=0.5, high=1.9)
    bag = paint("sandbag", (0.25, 0.20, 0.125), 0.95, dirt=0.7, wear=0, high=0.3, streaks=0, bumps=0.006, bump_size=90)
    from street import kit
    t.put(box(0, 1.35, 0.02, 1.20, 1.10, 0.012), board)
    for x in (-0.50, 0.50):
        t.put(box(x, 0.96, -0.005, 0.04, 1.90, 0.035), steel)
        t.put(box(x, 0.03, 0, 0.05, 0.05, 0.90), steel)
        t.put(move(box(0, 0, 0, 0.03, 0.82, 0.03), (x, 0.36, -0.20), pitch=30), steel)
        for k, z in enumerate((-0.27, 0.27)):
            t.put(kit.loft([dict(at=(x - 0.24, 0.10, z), hw=0.03, hh=0.02), dict(at=(x - 0.20, 0.11, z), hw=0.11, hh=0.055), dict(at=(x, 0.115, z), hw=0.135, hh=0.068), dict(at=(x + 0.20, 0.11, z), hw=0.11, hh=0.055), dict(at=(x + 0.24, 0.10, z), hw=0.03, hh=0.02)], 10, 1) if False else
                  move(kit.loft([dict(at=(0, 0, -0.25), hw=0.05, hh=0.02), dict(at=(0, 0, -0.21), hw=0.12, hh=0.055), dict(at=(0, 0, 0), hw=0.14, hh=0.070), dict(at=(0, 0, 0.21), hw=0.12, hh=0.055), dict(at=(0, 0, 0.25), hw=0.05, hh=0.02)], 12, 2), (x, 0.115, z), yaw=86 + k * 9), bag)
    t.put(box(0, 0.72, -0.005, 1.0, 0.035, 0.03), steel)
    return t, dict(tex=1024, category="Props", tags=["street", "sign"], high=1.9)


def bicycle():
    """An old roadster, 1.75 m long, facing z, upright on its stand."""
    import math
    from street import Thing, V, box, copy, join, kit, lathe, mirror, move, paint, rod  # noqa: F401
    t = Thing("Bicycle")
    green = paint("frame", (0.022, 0.060, 0.045), 0.4, rust=0.5, dirt=0.5, wear=0.5, high=1.0, streaks=0)
    steel = paint("steel", (0.34, 0.33, 0.31), 0.35, 0.9, rust=0.7, dirt=0.4, high=1.0, streaks=0)
    rubber = paint("tyre", (0.018, 0.018, 0.018), 0.85, dirt=0.6, wear=0, high=0.7, streaks=0)
    tan = paint("saddle", (0.10, 0.045, 0.022), 0.6, dirt=0.3, wear=0.4, chip=(0.2, 0.12, 0.07), high=1.1, low=0.8, streaks=0)
    wicker = paint("basket", (0.24, 0.145, 0.065), 0.8, dirt=0.3, wear=0, high=1.1, low=0.6, streaks=0, bumps=0.004, bump_size=60)
    r, back, fore = 0.335, -0.53, 0.55
    for z in (back, fore):
        ring = [(0, r + (r - 0.018) * math.cos(a), z + (r - 0.018) * math.sin(a)) for a in [k * math.tau / 26 for k in range(26)]]
        t.put(kit.wire(ring, 0.018, 6, 1, True), rubber)
        t.put(kit.wire([(0, r + (y - r) * 0.935, z + (q - z) * 0.935) for _, y, q in ring], 0.011, 5, 1, True), steel)
        t.put(rod(r, z, -0.05, 0.05, 0.016, 8, "x"), steel)
        for k in range(14):
            a, d = k * math.tau / 14, 0.13 * (1 if k % 2 else -1)
            s = -0.03 if k % 4 < 2 else 0.03
            t.put(kit.wire([(s, r + 0.015 * math.cos(a + d * 4), z + 0.015 * math.sin(a + d * 4)), (0, r + 0.295 * math.cos(a), z + 0.295 * math.sin(a))], 0.0018, 3, 1), steel)
        fend = [(0, r + 0.362 * math.cos(a), z + 0.362 * math.sin(a)) for a in ([k * math.radians(150) / 9 - math.radians(100 if z < 0 else 45) for k in range(10)])]
        t.put(kit.wire(fend, 0.024, 6, 1, flat=0.35), green)
    crank, seat, head0, head1 = (0, 0.29, -0.06), (0, 0.80, -0.22), (0, 0.66, 0.37), (0, 0.88, 0.315)
    pipe = lambda a, b, w, m=green: t.put(kit.wire([a, b], w, 8, 1), m)
    pipe(crank, seat, 0.015); pipe(crank, (0, 0.68, 0.365), 0.017); pipe((0, 0.76, -0.207), (0, 0.80, 0.335), 0.014)
    pipe(head0, head1, 0.019)
    for s in (-1, 1):
        pipe((s * 0.055, r, back), (s * 0.03, 0.29, -0.09), 0.010)
        pipe((s * 0.055, r, back), (s * 0.018, 0.75, -0.215), 0.008)
        t.put(kit.wire([(s * 0.055, r, fore), (s * 0.05, 0.50, 0.455), (s * 0.035, 0.68, 0.368)], 0.011, 7, 3), green)
        t.put(kit.wire([(s * 0.02, 0.97, 0.29), (s * 0.20, 1.02, 0.31), (s * 0.28, 1.02, 0.22), (s * 0.29, 0.995, 0.06)], 0.011, 7, 4), steel)
        t.put(kit.wire([(s * 0.288, 1.003, 0.14), (s * 0.29, 0.994, 0.045)], 0.016, 7, 1), rubber)
    pipe((0, 0.88, 0.315), (0, 0.98, 0.29), 0.012, steel)
    pipe(seat, (0, 0.88, -0.245), 0.012, steel)
    t.put(kit.loft([dict(at=(0, 0.925, -0.38), hw=0.085, hh=0.028), dict(at=(0, 0.93, -0.28), hw=0.10, hh=0.032), dict(at=(0, 0.925, -0.18), hw=0.045, hh=0.026), dict(at=(0, 0.915, -0.08), hw=0.020, hh=0.016)], 12, 3), tan)
    t.put(lathe([(0.035, 0), (0.035, 0.095), (0.040, 0.095), (0.040, 0)], 0.29, -0.06, 20, "x"), steel)
    for s, a in ((1, 0.5), (-1, 0.5 + math.pi)):
        e = (s * 0.075, 0.29 + 0.165 * math.sin(a), -0.06 + 0.165 * math.cos(a))
        pipe((s * 0.06, 0.29, -0.06), e, 0.009, steel)
        t.put(box(e[0] + s * 0.055, e[1], e[2], 0.10, 0.022, 0.07), rubber)
    pipe((0.045, 0.375, -0.07), (0.045, 0.36, back), 0.005, steel)
    pipe((0.045, 0.200, -0.07), (0.045, 0.30, back), 0.005, steel)
    pipe((0, 0.27, -0.10), (-0.16, 0.01, -0.13), 0.009, steel)                               # stand
    for k in range(4):                                                                       # carrier and basket
        pipe((-0.06 + k * 0.04, 0.73, -0.78), (-0.06 + k * 0.04, 0.73, -0.30), 0.004, steel)
    for s in (-1, 1):
        pipe((s * 0.06, r, back), (s * 0.06, 0.73, -0.72), 0.004, steel)
    rim = lambda k, y: [(x * k, y, 0.52 + z * k) for x, z in ((-0.17, -0.09), (-0.14, -0.12), (0.14, -0.12), (0.17, -0.09), (0.17, 0.09), (0.14, 0.12), (-0.14, 0.12), (-0.17, 0.09))]
    for i in range(5):
        t.put(kit.wire(rim(0.84 + i * 0.04, 0.755 + i * 0.052), 0.009 if i == 4 else 0.0045, 5, 1, True), wicker)
    for p, q in zip(rim(0.84, 0.755), rim(1.0, 0.963)):
        t.put(kit.wire([p, q], 0.0045, 4, 1), wicker)
    for x in (-0.09, -0.03, 0.03, 0.09):
        for z in (-0.12, 0.12):
            t.put(kit.wire([(x * 0.84, 0.755, 0.52 + z * 0.84), (x, 0.963, 0.52 + z)], 0.004, 4, 1), wicker)
        t.put(kit.wire([(x, 0.757, 0.42), (x, 0.757, 0.62)], 0.004, 4, 1), wicker)
    t.put(kit.lathe([(0, 0), (0, 0.028), (0.045, 0.036), (0.05, 0.032), (0.05, 0)], 0, 0.71, 12, "z", 0.40), steel)
    return t, dict(tex=1024, category="Vehicles", tags=["street", "bicycle"], high=1.05)


MODELS = {"Delivery van": delivery_van, "Works van": works_van, "Ambulance": ambulance, "Abandoned bus": abandoned_bus, "Builder's skip": builders_skip,
          "Concrete barrier": concrete_barrier, "Quarantine sign": quarantine_board, "Bicycle": bicycle}

# ---------------------------------------------------------------------------------------------- into the collection


def guid(*what):
    """The same id for the same thing every time, so that making a model again doesn't break what uses it."""
    return hashlib.md5("/".join(("re4r city", *what)).encode()).hexdigest()


def template(kind, **k):
    with open(os.path.join(HERE, "unity", kind)) as f:
        t = f.read()
    for a, b in k.items():
        t = t.replace("{{" + a + "}}", str(b))
    return t


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", newline="\n") as f:
        f.write(text)


def build(name):
    import bpy
    import math
    from mathutils import Matrix
    import collection
    import kit
    kit.fresh()
    bpy.context.scene.render.threads_mode = "FIXED"
    bpy.context.scene.render.threads = int(os.environ.get("THREADS", "2"))
    draft = os.environ.get("DRAFT")
    t, o = MODELS[name]()
    folder = collection.folder("RE4R", name)
    textures = os.path.join(os.environ["DRAFT_TO"], "tex") if draft else os.path.join(folder, "Textures")
    t.finish(o["tex"] // 2 if draft else o["tex"], textures, 1 if draft else 3)
    ob = t.object
    co = [v.co for v in ob.data.vertices]
    size = [max(c[i] for c in co) - min(c[i] for c in co) for i in range(3)]
    print(f"MADE {name}: {t.tris} triangles, {size[0]:.2f} x {size[1]:.2f} x {size[2]:.2f} m", flush=True)
    if draft:
        big = max(size[0], size[1], size[2])
        for k, view in enumerate(((0.75, 0.35, 0.9), (-0.8, 0.45, -0.7))):
            kit.studio((0, o["high"] / 2, 0), big * 1.02, view, 60, False, (900, 620), 14, os.path.join(os.environ["DRAFT_TO"], f"{name} {k}.png"))
        return
    # Facing the way the collection's other cars and vans do: front towards +y in Blender
    ob.data.transform(Matrix.Rotation(math.pi, 4, "Z"))
    ob.data.materials[0].name = ob.name = ob.data.name = name
    root = os.path.join(folder, name)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=root + ".fbx", use_selection=True, object_types={"MESH"}, mesh_smooth_type="OFF", add_leaf_bones=False,
                             apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, bake_anim=False, path_mode="RELATIVE")
    mat, fbx = guid(name, "material"), guid(name, "fbx")
    write(root + ".fbx.meta", template("fbx.meta", GUID=fbx, NAME=name, MATERIAL=mat))
    ids = {}
    for k, p in t.maps.items():
        ids[k] = guid(name, k)
        write(p + ".meta", template("texture.meta", GUID=ids[k], SRGB=int(k in ("Color", "Glow")), KIND=int(k == "Normal")))
    m = os.path.join(folder, "Materials", name + ".mat")
    write(m, template("material.mat", NAME=name, COLOR=ids["Color"], NORMAL=ids["Normal"], MASK=ids["Mask"]))
    write(m + ".meta", template("native.meta", GUID=mat, ID=2100000))
    tags = "".join(f"\n  - {g}" for g in o["tags"])
    write(root + ".asset", template("card.asset", NAME=name, CATEGORY=o["category"], TAGS=tags, MODEL=fbx))
    write(root + ".asset.meta", template("native.meta", GUID=guid(name, "card"), ID=11400000))
    for d in (folder, os.path.join(folder, "Materials"), os.path.join(folder, "Textures")):
        write(d + ".meta", template("folder.meta", GUID=guid(name, os.path.basename(d), "folder")))
    # The Blender file, with its textures inside
    for i in list(bpy.data.images):
        if i.name.startswith(name + "_"):
            i.pack()
        elif i.users == 0:
            bpy.data.images.remove(i)
    for x in list(bpy.data.materials):
        if x.users == 0:
            bpy.data.materials.remove(x)
    os.makedirs(os.path.join(folder, "Source~"), exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(folder, "Source~", name + ".blend"), compress=True)


def main():
    names = sys.argv[1:] or list(MODELS)
    for n in names:
        if n not in MODELS:
            sys.exit(f"don't know how to make a {n!r}")
    if len(names) == 1:
        return build(names[0])
    # One process each, a few at a time
    jobs, left, bad = int(os.environ.get("JOBS", "2")), list(names), []
    running = []
    while left or running:
        while left and len(running) < jobs:
            n = left.pop(0)
            running.append((n, subprocess.Popen([sys.executable, os.path.abspath(__file__), n])))
        n, p = running.pop(0)
        if p.wait():
            bad.append(n)
    if bad:
        sys.exit("failed: " + ", ".join(bad))


if __name__ == "__main__":
    main()
