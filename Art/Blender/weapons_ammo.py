"""What the weapons fire and what the hands load. Origins and sizes follow RE4Bolt, RE4Rocket, RE4Grenade and RE4Gun.Loading."""
from kit import *
from kit import _object


def shell():
    m = Model("ShotgunShell")
    red = surface("hull", (0.42, 0.028, 0.018), 0.0, 0.40, grain="brush", grain_depth=0.00005, edge=(0.6, 0.12, 0.08), wear=0.2, marks=[Mark("12", 0.0040, 0.0, 0.0050, -1, (0.75, 0.70, 0.60)), Mark("12", 0.0040, 0.0, 0.0050, 1, (0.75, 0.70, 0.60))])
    gold = brass()
    m.add(lathe([(-0.0300, 0.0096), (0.0260, 0.0095), (0.0290, 0.0080), (0.0292, 0.0050), (0.0275, 0.0035), (0.0272, 0)], 0, 0, 32), red, 0)
    for k in range(6):
        a = k * math.pi / 3
        m.add(box(math.cos(a) * 0.0052, math.sin(a) * 0.0052, 0.0285, 0.0070, 0.0009, 0.0014, roll=math.degrees(a)), red, 0.0003, 1)
    m.add(lathe([(-0.0310, 0), (-0.0310, 0.0018), (-0.0314, 0.0020), (-0.0314, 0.0100), (-0.0302, 0.0108), (-0.0290, 0.0106), (-0.0286, 0.0098), (-0.0145, 0.0098), (-0.0143, 0.0094)], 0, 0, 32), gold, 0)
    return m


def loader():
    m = Model("SpeedLoader")
    dark = gunmetal("disc", (0.045, 0.045, 0.048), 0.45, wear=0.8)
    gold = brass()
    cu = bare_steel("copper", (0.62, 0.30, 0.15), 0.32)
    m.add(lathe([(-0.0050, 0), (-0.0050, 0.0170), (-0.0040, 0.0182), (0.0040, 0.0182), (0.0050, 0.0172), (0.0050, 0)], 0, 0, 40), dark, 0)
    kn = lathe([(-0.0190, 0), (-0.0190, 0.0070), (-0.0180, 0.0082), (-0.0070, 0.0082), (-0.0050, 0.0066), (-0.0040, 0)], 0, 0, 28)
    m.add(cut(kn, *[rod(math.cos(a) * 0.0088, math.sin(a) * 0.0088, -0.03, -0.0070, 0.0014, 10) for a in [k * math.pi / 6 for k in range(12)]]), dark, 0.0003, 1)
    for k in range(6):
        a = k * math.pi / 3
        x, y = math.cos(a) * 0.0125, math.sin(a) * 0.0125
        m.add(lathe([(0.0020, 0), (0.0020, 0.0062), (0.0062, 0.0062), (0.0066, 0.0054), (0.0290, 0.0053), (0.0290, 0)], x, y, 22), gold, 0)
        m.add(lathe([(0.0285, 0.0050), (0.0340, 0.0046), (0.0385, 0.0030), (0.0395, 0.0014), (0.0380, 0)], x, y, 20), cu, 0)
    return m


def _bolt(name, mine):
    """Points along z, the tip at 0."""
    m = Model(name)
    shaft = surface("shaft", (0.030, 0.030, 0.033), 0.0, 0.38, grain="brush", grain_depth=0.00005, edge=(0.12, 0.12, 0.13), wear=0.2)
    steel = bare_steel()
    fl = surface("fletch", (0.40, 0.045, 0.022), 0.0, 0.62, scratches=0.0)
    fw = surface("fletch2", (0.72, 0.70, 0.62), 0.0, 0.62, scratches=0.0)
    thread = surface("thread", (0.10, 0.018, 0.014), 0.0, 0.8, grain="knurl", grain_size=0.0008, grain_depth=0.0002, scratches=0)
    m.add(lathe([(-0.3920, 0), (-0.3920, 0.0052), (-0.3880, 0.0060), (-0.0300, 0.0060), (-0.0280, 0.0052), (-0.0280, 0)], 0, 0, 24), shaft, 0)
    nk = lathe([(-0.4020, 0), (-0.4020, 0.0050), (-0.3900, 0.0063), (-0.3780, 0.0063), (-0.3760, 0.0060)], 0, 0, 24)
    m.add(cut(nk, box(0, 0, -0.4040, 0.0034, 0.05, 0.0140)), fl, 0.0005)
    for z0, z1 in ((-0.3740, -0.3660), (-0.3060, -0.3000)):
        m.add(tube(0, 0, z0, z1, 0.0066, 0.0055, 24), thread, 0.0003, 1)
    for k, r in enumerate((0, 120, 240)):
        v = side([(-0.3700, 0.0050), (-0.3640, 0.0190, 0.003), (-0.3500, 0.0190, 0.02), (-0.3050, 0.0060), (-0.3050, 0.0040), (-0.3700, 0.0040)], 0.0010)
        m.add(move(v, roll=r), fw if k == 0 else fl, 0)
    if mine:
        olive = painted("mine", (0.070, 0.078, 0.040), 0.52, wear=0.6, marks=[Mark("MINE", -0.0300, 0.0, 0.0085, -1, (0.62, 0.52, 0.12)), Mark("MINE", -0.0300, 0.0, 0.0085, 1, (0.62, 0.52, 0.12))])
        amber = painted("minering", (0.50, 0.33, 0.03), 0.5, wear=0.12)
        dark = gunmetal("dark", wear=0.8)
        m.add(lathe([(-0.0600, 0), (-0.0600, 0.0080), (-0.0560, 0.0170), (-0.0530, 0.0200), (-0.0080, 0.0200), (-0.0050, 0.0170), (-0.0040, 0)], 0, 0, 40), olive, 0)
        for z in (-0.0500, -0.0110):
            m.add(tube(0, 0, z - 0.0016, z + 0.0016, 0.0208, 0.0195, 40), amber, 0.0004, 1)
        for k in range(4):                                                   # spikes that bite into a wall
            a = math.radians(45 + 90 * k)
            m.add(lathe([(-0.0100, 0.0030), (0.0020, 0.0022), (0.0080, 0)], math.cos(a) * 0.0130, math.sin(a) * 0.0130, 12), steel, 0)
        m.add(lathe([(0.0180, 0), (0.0180, 0.0066), (0.0210, 0.0066), (0.0216, 0.0058), (0.0216, 0)], 0, -0.0300, 20, "y"), dark, 0)
        m.group("Light", (0, 0.0210, -0.0300))
        m.add(ball(0, 0.0212, -0.0300, 0.0046, 18), lamp("light", (1.0, 0.06, 0.03), 2.5), 0)
    else:
        # broadhead: a ferrule and four ground blades
        m.add(lathe([(-0.0380, 0), (-0.0380, 0.0066), (-0.0300, 0.0066), (-0.0120, 0.0040), (-0.0010, 0.0010), (0.0000, 0)], 0, 0, 20), steel, 0)
        for r in (0, 90, 180, 270):
            b = side([(-0.0340, 0.0040), (-0.0360, 0.0120, 0.0006), (-0.0030, 0.0008), (-0.0060, 0.0)], 0.0011)
            m.add(move(b, roll=r + 45), steel, 0.0004, 1)
    return m


def bolt():
    return _bolt("Bolt", False)


def mine_bolt():
    return _bolt("BoltMine", True)


def rocket():
    m = Model("Rocket")
    olive = painted("warhead", (0.105, 0.120, 0.062), 0.48, wear=0.6, marks=[Mark("HE 84", -0.1770, 0.0, 0.0120, -1, (0.62, 0.55, 0.16)), Mark("HE 84", -0.1770, 0.0, 0.0120, 1, (0.62, 0.55, 0.16))])
    amber = painted("band", (0.50, 0.33, 0.03), 0.5, wear=0.12)
    metal = gunmetal("motor", (0.055, 0.055, 0.058), 0.45, wear=0.7)
    steel = bare_steel()
    burnt = gunmetal("nozzle", (0.030, 0.027, 0.025), 0.6, wear=0.6)
    m.add(lathe([(-0.2850, 0.0225), (-0.2700, 0.0300), (-0.2500, 0.0410), (-0.2400, 0.0425), (-0.1300, 0.0425), (-0.1000, 0.0400), (-0.0600, 0.0310), (-0.0300, 0.0200), (-0.0220, 0.0150)], 0, 0, 48), olive, 0)
    m.add(tube(0, 0, -0.2280, -0.2160, 0.0430, 0.0420, 48), amber, 0.0004, 1)
    m.add(tube(0, 0, -0.1380, -0.1340, 0.0432, 0.0420, 48), metal, 0.0005, 1)
    m.add(lathe([(-0.0240, 0), (-0.0240, 0.0155), (-0.0200, 0.0155), (-0.0180, 0.0130), (-0.0060, 0.0090), (-0.0010, 0.0050), (0.0, 0)], 0, 0, 32), steel, 0)
    m.add(lathe([(-0.5700, 0.0190), (-0.5700, 0.0215), (-0.5600, 0.0225), (-0.2800, 0.0225), (-0.2800, 0)], 0, 0, 36), metal, 0)
    m.add(lathe([(-0.5820, 0.0200), (-0.5820, 0.0170), (-0.5600, 0.0100), (-0.5500, 0), (-0.5500, 0.0190), (-0.5700, 0.0200)], 0, 0, 36, closed=False), burnt, 0)
    for z in (-0.5150, -0.3100):
        m.add(tube(0, 0, z - 0.0050, z + 0.0050, 0.0240, 0.0220, 36), steel, 0.0006)
    for r in (0, 90, 180, 270):
        f = side([(-0.5800, 0.0200), (-0.5850, 0.0680, 0.004), (-0.5600, 0.0700, 0.004), (-0.5150, 0.0200)], 0.0034)
        m.add(move(f, roll=r), metal, 0.0010)
        m.add(move(side([(-0.5650, 0.0200), (-0.5650, 0.0270, 0.002), (-0.5250, 0.0250, 0.002), (-0.5250, 0.0200)], 0.0090), roll=r), steel, 0.0010)
    m.socket("Flame", (0, 0, -0.5850), 0, 180)
    return m


def _fuze(m, metal, steel, y=0.0, x=0.0, spoon_len=0.066, r=0.0300):
    """Fuze head, lever and pin on top of a grenade whose body ends at `y`."""
    m.add(lathe([(y - 0.0060, 0), (y - 0.0060, 0.0130), (y + 0.0010, 0.0140), (y + 0.0030, 0.0128), (y + 0.0100, 0.0120), (y + 0.0110, 0.0095), (y + 0.0200, 0.0090), (y + 0.0210, 0.0080), (y + 0.0210, 0)], 0, 0, 28, "y"), metal, 0.0004, 1, 50)
    m.add(box(0.0020, y + 0.0195, 0, 0.0240, 0.0070, 0.0130), metal, 0.0012)
    # the lever, bent down along the body
    top_y = y + 0.0245
    pts = [(-0.0060, top_y), (0.0140, top_y), (0.0230, top_y - 0.0050), (r + 0.0040, y - 0.0080), (r + 0.0055, y - 0.0300), (r + 0.0030, y - spoon_len)]
    pts = spline(pts, 5)
    bm = bmesh.new()
    rings = []
    for i, (a, b) in enumerate(pts):
        p, q = pts[max(i - 1, 0)], pts[min(i + 1, len(pts) - 1)]
        d = Vector((q[0] - p[0], q[1] - p[1])).normalized()
        n = Vector((-d.y, d.x))
        w = 0.0062 - 0.0014 * max(0, i / len(pts) - 0.6)
        rings.append([bm.verts.new(V(a + n.x * u, b + n.y * u, v * w)) for u, v in ((0, -1), (0.0012, -1), (0.0012, 1), (0, 1))])
    for a, b in zip(rings, rings[1:]):
        for i in range(4):
            bm.faces.new((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    m.group("Lever", (0, top_y, 0))
    m.add(_object(bm), steel, 0.0004, 1)
    m.group("Pin", (-0.0100, y + 0.0165, 0))
    m.add(rod(0, y + 0.0165, -0.0120, 0.0110, 0.0013, 10), steel, 0)
    ring = [(-0.0020 + -0.0120 + math.cos(a) * 0.0115, y + 0.0110 + math.sin(a) * 0.0115, -0.0125 - 0.0035 * math.cos(a)) for a in [k * math.pi / 9 for k in range(18)]]
    m.add(wire(ring, 0.0010, 8, 2, True), steel, 0)
    m.group("Body")


def grenade():
    m = Model("Grenade")
    olive = painted("body", (0.066, 0.076, 0.036), 0.58, wear=0.62, dirt=0.7, wear_size=0.0016)
    amber = painted("band", (0.50, 0.33, 0.03), 0.5, wear=0.12)
    metal = gunmetal("fuze", (0.070, 0.072, 0.066), 0.45, wear=0.7)
    steel = bare_steel("lever", (0.36, 0.36, 0.34), 0.38, dirt=0.6)
    prof = [(-0.0375, 0), (-0.0375, 0.0100), (-0.0350, 0.0150)] + [(-0.0330 + 0.0660 * i / 14, 0.0300 * (1 - abs((i / 14 * 2 - 1) * 0.93) ** 2.7) ** 0.5) for i in range(1, 14)] + [(0.0360, 0.0130), (0.0400, 0.0125), (0.0400, 0)]
    b = lathe(prof, 0, 0, 48, "y")
    tools = [lathe([(y - 0.0014, 0.0600), (y - 0.0014, r - 0.0006), (y, r - 0.0026), (y + 0.0014, r - 0.0006), (y + 0.0014, 0.0600)], 0, 0, 48, "y", closed=True) for y, r in ((-0.0215, 0.0245), (-0.0072, 0.0297), (0.0072, 0.0297), (0.0215, 0.0245))]
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        c = cut(box(math.cos(a) * 0.0300, 0, math.sin(a) * 0.0300, 0.0300, 0.0580, 0.0030, yaw=-math.degrees(a)), move(ball(0, 0, 0, 1.0, 32), scale=(0.0275, 0.0350, 0.0275)))
        tools.append(c)
    m.add(slices(cut(b, *tools), "y", [-0.0143, 0.0, 0.0143]), olive, 0.0009, 2, 25)
    m.add(tube(0, 0, 0.0335, 0.0360, 0.0165, 0.0120, 36, axis="y"), amber, 0.0004, 1)
    _fuze(m, metal, steel, 0.0390)
    m.socket("RightHand", (0, -0.0100, 0), 8)
    return m


def _canister(name, h, paint, band, words, holes):
    m = Model(name)
    metal = gunmetal("fuze", (0.070, 0.072, 0.066), 0.45, wear=0.7)
    steel = bare_steel("lever", (0.36, 0.36, 0.34), 0.38, dirt=0.6)
    dark = gunmetal("dark", (0.035, 0.035, 0.038), 0.55, wear=0.7)
    if holes:
        b = tube(0, 0, -h + 0.006, h - 0.006, 0.0240, 0.0205, 48, axis="y")
        t = []
        for row, y in enumerate((-0.0210, -0.0070, 0.0240)):
            for k in range(8):
                a = math.radians(45 * k + 22.5 * (row % 2))
                t.append(move(rod(0, 0, 0.0100, 0.0400, 0.0042, 18), (0, y, 0), 0, math.degrees(a)))
        m.add(cut(b, *t), paint, 0.0006)
        m.add(rod(0, 0, -h + 0.004, h - 0.004, 0.0165, 32, "y"), dark, 0)
    else:
        m.add(rod(0, 0, -h + 0.006, h - 0.006, 0.0240, 48, "y"), paint, 0)
        for y in (-h * 0.55, h * 0.62):
            m.add(tube(0, 0, y - 0.0012, y + 0.0012, 0.0250, 0.0235, 48, axis="y"), paint, 0.0007)
    n = 6 if holes else 48
    for s in (-1, 1):
        c = lathe([(-0.0010, 0), (-0.0010, 0.0252), (0.0060, 0.0258), (0.0075, 0.0245), (0.0075, 0)], 0, 0, n, "y")
        move(c, scale=(1, s, 1))
        m.add(move(c, (0, s * (h - 0.0075), 0)), dark if holes else metal, 0.0008)
    m.add(tube(0, 0, 0.0040, 0.0180, 0.0246, 0.0235, 48, axis="y") if not holes else tube(0, 0, 0.0040, 0.0150, 0.0246, 0.0235, 48, axis="y"), band, 0.0003, 1)
    _fuze(m, metal, steel, h, spoon_len=0.070, r=0.0258)
    m.socket("RightHand", (0, -0.0100, 0), 8)
    return m


def flash():
    return _canister("FlashGrenade", 0.0400, painted("can", (0.205, 0.215, 0.225), 0.42, wear=0.6), painted("band", (0.035, 0.150, 0.420), 0.45, wear=0.12), None, True)


def fire():
    words = [Mark(["INCENDIARY", "TH-3"], 0.0, -0.0130, 0.0042, f, (0.72, 0.70, 0.62)) for f in (-1, 1)]
    return _canister("FireGrenade", 0.0500, painted("can", (0.120, 0.118, 0.110), 0.50, wear=0.6, marks=words), painted("band", (0.55, 0.045, 0.018), 0.45, wear=0.12), None, False)
