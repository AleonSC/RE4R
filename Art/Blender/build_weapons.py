"""
Builds the weapons: models them, bakes their textures, exports each as an FBX into Assets/Resources/Models and keeps
them all, editable, in Weapons.blend.

    python build_weapons.py                 all of them
    python build_weapons.py Pistol Knife    just these
    options: --draft (no textures, quick), --shot DIR (preview pictures), --tex N, --parts DIR (keep each model's own .blend)
    python build_weapons.py --pack DIR      gathers those into Weapons.blend
"""
import sys
import time

from kit import *
import kit
import weapons_ammo as ammo
import weapons_long as long
import weapons_small as small

MODELS = {
    "Pistol": small.pistol, "Magnum": small.magnum, "TMP": small.tmp, "Knife": small.knife,
    "Shotgun": long.shotgun, "Sniper": long.sniper, "Rifle": long.rifle, "BoltThrower": long.boltthrower, "RocketLauncher": long.launcher,
    "Grenade": ammo.grenade, "FlashGrenade": ammo.flash, "FireGrenade": ammo.fire,
    "Bolt": ammo.bolt, "BoltMine": ammo.mine_bolt, "Rocket": ammo.rocket, "ShotgunShell": ammo.shell, "SpeedLoader": ammo.loader,
}

HERE = os.path.dirname(os.path.abspath(__file__))


def keep(path):
    """Saves what's open as a .blend whose textures are found relative to it."""
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
    for i in bpy.data.images:
        if i.filepath:
            i.filepath = bpy.path.relpath(bpy.path.abspath(i.filepath))
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)


def pack(folder, path):
    """All the models in one file, a collection each, side by side."""
    fresh()
    x = 0.0
    for n in MODELS:
        c = bpy.data.collections.new(n)
        bpy.context.scene.collection.children.link(c)
        with bpy.data.libraries.load(os.path.join(folder, n + ".blend")) as (src, dst):
            dst.objects = src.objects
        got = [o for o in dst.objects if o]
        for o in got:
            c.objects.link(o)
        root = next(o for o in got if o.name == n)
        bpy.context.view_layer.update()
        w = [(o.matrix_world @ v.co).x for o in got if o.type == "MESH" for v in o.data.vertices]
        root.location.x = x - min(w)
        x += max(w) - min(w) + 0.12
    keep(path)


if __name__ == "__main__":
    args = sys.argv[1:]
    draft = "--draft" in args
    shots = args[args.index("--shot") + 1] if "--shot" in args else None
    tex = int(args[args.index("--tex") + 1]) if "--tex" in args else None
    one = args[args.index("--view") + 1].split(",") if "--view" in args else None      # x,y,z,size,vx,vy,vz: a closer look
    names = [a for a in args if a in MODELS] or list(MODELS)
    parts = args[args.index("--parts") + 1] if "--parts" in args else None
    if "--pack" in args:
        pack(args[args.index("--pack") + 1], os.path.join(HERE, "Weapons.blend"))
        sys.exit()
    if draft:
        kit.AO_RAYS = 3
    sizes = {"Rocket": 1024, "Grenade": 1024, "FlashGrenade": 1024, "FireGrenade": 1024, "Bolt": 512, "BoltMine": 512, "ShotgunShell": 512, "SpeedLoader": 512}
    for n in names:
        t = time.time()
        fresh()
        m = MODELS[n]()
        m.finish(tex or sizes.get(n, 2048), bake=not draft)
        if not draft:
            export(os.path.join(OUT, n + ".fbx"), [m.root, *m.objects, *m.empties])
            if parts:
                os.makedirs(parts, exist_ok=True)
                keep(os.path.join(parts, n + ".blend"))
        lo = [min((o.matrix_world @ v.co)[k] for o in m.objects for v in o.data.vertices) for k in range(3)]
        hi = [max((o.matrix_world @ v.co)[k] for o in m.objects for v in o.data.vertices) for k in range(3)]
        print(f"{n}: {m.tris} triangles, {len(m.objects)} parts, {time.time() - t:.0f} s; x {lo[0]:.3f}..{hi[0]:.3f} y {lo[2]:.3f}..{hi[2]:.3f} z {lo[1]:.3f}..{hi[1]:.3f}", flush=True)
        if shots:
            os.makedirs(shots, exist_ok=True)
            mid = ((lo[0] + hi[0]) / 2, (lo[2] + hi[2]) / 2, (lo[1] + hi[1]) / 2)
            size = (max((hi[1] - lo[1]) * 1.02, (hi[0] - lo[0]) * 1.1), hi[2] - lo[2] + 0.25 * (hi[0] - lo[0]))
            if one:
                a = [float(q) for q in one]
                studio(a[:3], a[3], a[4:7], path=os.path.join(shots, f"{n}_close.png"), samples=24, res=(1000, 700))
                continue
            for k, view in (("left", (-0.85, 0.35, 0.18)), ("right", (0.85, 0.40, -0.35))):
                studio(mid, size, view, path=os.path.join(shots, f"{n}_{k}{'_draft' if draft else ''}.png"), samples=24, res=(1200, 680))
