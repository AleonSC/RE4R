"""
Brings models from the Model-Storage collection into the game's city.

    python bring.py                 whatever isn't in ./baked yet, then the texture sheets
    python bring.py "Sofa" "Bed"    these again, and the sheets
    python bring.py all             everything again

Needs Blender's Python module (pip install bpy numpy pillow) and a copy of the collection (see collection.py).

Each model is thinned out to what a street full of them can afford, stood on its origin facing z, dirtied to suit the
city, and baked onto one set of textures. Those are then laid out side by side on a few big sheets, so that a street of
different things still draws in one go. (Trees keep their own bark and leaves, which they share.) Out come
Assets/Resources/City/<name>.fbx, the sheets, and models.json, which tells the game what is where: see
Assets/Scripts/RE4CityModels.cs.
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(os.path.dirname(HERE), "Blender")]
REPO = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(REPO, "Assets", "Resources", "City")
TEX = os.path.join(OUT, "Textures")
BAKED = os.path.join(HERE, "baked")          # each model's own textures, kept so that the sheets can be made again

# The sheets, and from how far off what's on them is drawn (0: always)
SHEETS = {"Vehicles": 0, "Street": 0, "Small": 150, "Rooms": 80}

# game, model, and what to do differently:
#   to: its name in the game    tris: at most    tex: pixels    turn: degrees clockwise from above, to face +y    size: scale
#   on: floor, wall (its back at z = 0, its middle at the origin)
#   dirt: 0 – 1    faded: 0 – 1, how much quieter its colours get    light: how much brighter to paint it
#   glow: keep these materials lit    drop: leave out these materials    tint: new colours for materials
#   lined: it can be seen into, so its faces have backs too
#   keep: its own materials rather than baked ones    ready: it comes with one set of textures already
USUAL = {                 # (most of the collection faces -y in Blender)
    "RE4R": dict(turn=180, ready=True),
    "Forest Horror": dict(turn=180),
    "Hanging Woman": {},
    "Hotel Game": dict(turn=180, dirt=0.75, faded=1.0),
    "Space Game": dict(turn=180, dirt=0.75, faded=1.0),
    "Custom Story Maker": dict(turn=180, dirt=0.8, faded=1.15),
    "Horror Game": dict(turn=180),
}
# Growing things, how much brighter than they come: they were painted for a forest at night
LIGHTER = {"Birch leaves": 2.2, "Lichen": 2.2, "Gnarled": 1.7, "Bark": 1.7, "Dead wood": 1.6, "Laurel leaves": 3.6, "Bush leaves": 2.8, "Grass": 2.6, "Dry grass": 2.0}
INSIDE = ["Carpet", "Dials", "Seat fabric"]          # (nobody will see it: the glass comes out solid)
LISTS = {
    "Vehicles": [
        ("RE4R", "Abandoned bus", dict(tex=2048)), ("RE4R", "Delivery van", dict(tex=1024)), ("RE4R", "Works van", dict(tex=1024)), ("RE4R", "Ambulance", dict(tex=1024)),
        ("Hanging Woman", "Car A", dict(tex=1024, light=1.3)), ("Hanging Woman", "Car B", dict(tex=1024, light=1.3)), ("Hanging Woman", "Car C", dict(tex=1024)),
        ("Forest Horror", "Old estate car", dict(tex=1024, tris=4500, drop=INSIDE, light=1.3)),
        ("Forest Horror", "Old estate car", dict(to="Old estate car blue", tex=1024, tris=4500, drop=INSIDE, tint={"Car paint": [0.20, 0.29, 0.37]})),
        ("Forest Horror", "Old estate car", dict(to="Old estate car cream", tex=1024, tris=4500, drop=INSIDE, tint={"Car paint": [0.60, 0.55, 0.43]})),
        ("Forest Horror", "Crashed car", dict(tex=1024, tris=4500, drop=INSIDE, tint={"Car paint": [0.24, 0.31, 0.26]})),
    ],
    "Street": [
        ("RE4R", "Builder's skip", dict(tex=1024)), ("RE4R", "Concrete barrier", {}), ("RE4R", "Quarantine sign", {}),
        ("Hanging Woman", "Dumpster", dict(light=2.0, lined=True)), ("Hanging Woman", "Dumpster Blue", dict(light=2.0, lined=True)), ("Hanging Woman", "Gate", {}),
        ("Hanging Woman", "Wall Lamp", dict(tex=256, on="wall", glow=["BulbCold"])),
        ("Forest Horror", "Victorian street lamp", dict(tris=2600, glow=["Lamp glass"])), ("Forest Horror", "Stop sign", dict(tris=2400, tex=256, drop=["Phantom black"])),
        ("Forest Horror", "Wooden signpost", dict(tris=900, tex=256)), ("Forest Horror", "Hospital gurney", dict(tris=2600, dirt=0.7)),
        ("Forest Horror", "Fallen log 1", dict(tris=1500, tex=256)),
        ("Space Game", "Phone booth", {}), ("Space Game", "Motorbike", dict(tris=4500)), ("Space Game", "Vending machine", dict(tris=1600)),
        ("Custom Story Maker", "Park bench", dict(tris=900)), ("Custom Story Maker", "Market stall", dict(tris=2600, tex=1024)),
        ("Custom Story Maker", "Fruit stand", dict(tris=1800)), ("Custom Story Maker", "Picnic table", dict(tris=1400)),
        ("Custom Story Maker", "Traffic light", dict(tris=900, tex=256, glow=["Glow F2B93B"])), ("Custom Story Maker", "Notice board", {}),
        ("Custom Story Maker", "Well", {}), ("Custom Story Maker", "Cash machine", dict(tris=900)), ("Custom Story Maker", "Ticket machine", dict(tris=1200)),
        ("Custom Story Maker", "Swings", dict(tris=1500)), ("Custom Story Maker", "Slide", dict(tris=1500)), ("Custom Story Maker", "Seesaw", dict(tris=1200, tex=256)),
        ("Custom Story Maker", "Rowing boat", dict(tris=2000)), ("Custom Story Maker", "Cart", dict(tris=2000)), ("Custom Story Maker", "Gravestone", {}),
    ],
    "Small": [
        ("RE4R", "Bicycle", {}),
        ("Hanging Woman", "Trash Can", dict(light=2.0, tris=900, tex=256)), ("Hanging Woman", "Crate", dict(light=4.2)), ("Hanging Woman", "Carton", dict(light=9.0, dirt=0.25, tex=256, lined=True)),
        ("Hanging Woman", "Pallet", dict(light=4.2)), ("Hanging Woman", "Bag A", dict(light=1.6, tex=256, tris=140)), ("Hanging Woman", "Bag B", dict(light=1.6, tex=256, tris=140)),
        ("Hanging Woman", "Hydrant", dict(light=1.8, tex=256)), ("Hanging Woman", "Mailbox", dict(light=1.8)),
        ("Forest Horror", "Oil drum fire", dict(tris=1500)), 
        ("Custom Story Maker", "Shopping cart", dict(tris=1700)), ("Custom Story Maker", "Waiting seats", dict(tris=1500)),
        ("Hotel Game", "Luggage Cart", dict(tris=1700)), ("Hotel Game", "Suitcase Blue", dict(tris=800, tex=256)), ("Hotel Game", "Suitcase Red", dict(tris=800, tex=256)),
        ("Horror Game", "Old backpack", dict(tris=1800, tex=256)),
    ],
    "Rooms": [
        ("Hotel Game", "Sofa", dict(tris=2400)), ("Hotel Game", "Armchair Mustard", dict(tris=1500)), ("Hotel Game", "Armchair Teal", dict(tris=1500)),
        ("Hotel Game", "Cash Register", dict(tris=1100, tex=256)), ("Hotel Game", "Coffee Station", dict(tris=2400)),
        ("Hotel Game", "Computer", dict(tris=900, tex=256)), ("Hotel Game", "Floor Lamp", dict(tris=640, tex=256)),
        ("Hotel Game", "Painting 1", dict(on="wall", tris=400, tex=256)), ("Hotel Game", "Painting 2", dict(on="wall", tris=400, tex=256)),
        ("Hotel Game", "Painting 3", dict(on="wall", tris=400, tex=256)), ("Hotel Game", "Potted Palm", dict(tris=1900)), ("Hotel Game", "Potted Plant", dict(tris=1200)),
        ("Hotel Game", "Rug", dict(tris=300)), ("Hotel Game", "Side Counter", dict(tris=700)), ("Hotel Game", "Wall Clock", dict(on="wall", tris=300, tex=256)),
        ("Hotel Game", "Side Table", dict(tris=900, tex=256)),
        ("Space Game", "Jukebox", dict(tris=900)), ("Space Game", "Pool table", dict(tris=1500)), ("Space Game", "Grandfather clock", {}),
        ("Space Game", "Guitar", dict(tris=1400, tex=256)), ("Space Game", "Record player", dict(tris=900, tex=256)), ("Space Game", "Rocking chair", dict(tris=1200, tex=256)),
        ("Space Game", "Round table", dict(tris=500, tex=256)), ("Space Game", "Safe", dict(tris=700, tex=256)), ("Space Game", "Bookshelf", {}),
        ("Space Game", "Books", dict(tris=500, tex=256)), ("Space Game", "Wardrobe", {}), ("Space Game", "Nightstand", dict(tex=256)),
        ("Space Game", "Stove", dict(tris=1100)), ("Space Game", "Washing machine", dict(tex=256)), ("Space Game", "Water cooler", dict(tris=800, tex=256)),
        ("Space Game", "Drinks fridge", dict(tris=1600)), ("Space Game", "Office chair", dict(tris=800, tex=256)), ("Space Game", "Television", {}),
        ("Space Game", "Filing cabinet", dict(tex=256)), ("Space Game", "Whiteboard", dict(tex=256)), ("Space Game", "Bar stool", dict(tris=600, tex=256)),
        ("Space Game", "Copier", dict(tex=256)), ("Space Game", "Drawers", dict(tex=256)), ("Space Game", "Coat rack", dict(tris=700, tex=256)),
        ("Custom Story Maker", "Bed", dict(tris=1200)), ("Custom Story Maker", "Desk", dict(tris=900)), ("Custom Story Maker", "Table", {}),
        ("Custom Story Maker", "Store shelf", dict(tris=2600)), ("Custom Story Maker", "Coffee table", dict(to="Low table", tris=800)),
        ("Forest Horror", "Kitchen chair", dict(tris=700, tex=256, light=1.5)), ("Forest Horror", "Old television", dict(drop=["Phantom rubber"], tris=1300, tex=256, light=1.6)),
        ("Forest Horror", "Rotary telephone", dict(drop=["Phantom rubber"], tris=1500, tex=256, light=1.4)), ("Forest Horror", "Vintage radio", dict(tris=1100, tex=256, light=1.4)),
        ("Forest Horror", "Oil lantern", dict(tris=700, tex=256)),
    ],
    None: [               # growing things: their own materials
        ("Forest Horror", "Birch 1", {}), ("Forest Horror", "Birch 2", {}), ("Forest Horror", "Gnarled oak 1", dict(tris=5500)),
        ("Forest Horror", "Gnarled dead tree 1", dict(tris=4000)), ("Forest Horror", "Gnarled dead tree 2", dict(tris=4000)), ("Forest Horror", "Gnarled dead tree 3", dict(tris=4000)),
        ("Forest Horror", "Small dead tree", {}), ("Forest Horror", "Weeping willow 1", {}), ("Forest Horror", "Dead thicket 1", dict(tris=1600)),
        ("Forest Horror", "Laurel bush 1", dict(tris=2400)), ("Forest Horror", "Leafy bush (mound) dry", {}), ("Forest Horror", "Leafy bush (upright) green", {}),
        ("Forest Horror", "Cow parsley and weeds 1", dict(tris=900)), ("Forest Horror", "Grass clump 1", {}), ("Forest Horror", "Grass clump 2", {}),
    ],
}
LIST = [(g, m, {**USUAL[g], **o, **({"sheet": k} if k else {"keep": True})}) for k, l in LISTS.items() for g, m, o in l]


def name_of(game, model, o):
    return o.get("to", model)


# ---------------------------------------------------------------------------------------------- one model


def weather(m, dirt, faded, high, light=1.0):
    """Street dirt: patches of it, more towards the ground; and quieter colours."""
    import kit
    t = m.node_tree
    b = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    N = kit.Nodes(t)
    p = N.new("ShaderNodeNewGeometry").outputs["Position"]
    _, _, h = N.split(p)
    broad, fine = N.noise(p, 1.9 / max(0.4, min(high, 2.0)), 5, 0.6, seed=3.0), N.noise(p, 14.0, 4, 0.65, seed=8.0)
    patches = N.step(0.44, 0.72, N.add(N.mul(broad, 0.62), N.mul(fine, 0.38)))
    low = N.mul(N.step(max(0.12, high * 0.28), 0.0, h), N.step(0.3, 0.62, fine))
    f = N.math("ADD", N.mul(patches, 0.55 * dirt), N.mul(low, 0.6 * dirt), clamp=True)
    base = kit._feed(b.inputs["Base Color"])
    deep = N.new("ShaderNodeGamma")                                      # toy colours, deepened (red stays red, where fading makes it pink)
    N.put(deep.inputs[0], base)
    deep.inputs[1].default_value = 1.0 + 0.55 * faded
    hs = N.new("ShaderNodeHueSaturation")
    hs.inputs["Saturation"].default_value = 1.0 - 0.06 * faded
    hs.inputs["Value"].default_value = light * (1.0 - 0.12 * faded)
    N.put(hs.inputs["Color"], deep.outputs[0])
    col = N.mix(f, hs.outputs[0], (0.050, 0.043, 0.034))
    rough = N.lerp(N.mul(f, 0.8), kit._feed(b.inputs["Roughness"]), 0.92)
    metal = N.mul(kit._feed(b.inputs["Metallic"]), N.math("SUBTRACT", 1.0, f))
    for k, v in (("Base Color", col), ("Roughness", rough), ("Metallic", metal)):
        N.put(b.inputs[k], v)


def thin(o, most):
    """No more triangles than this, and no loose points or doubled ones."""
    import bmesh
    import bpy
    import kit
    me = o.data
    if me.has_custom_normals:
        bpy.context.view_layer.objects.active = o
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bmesh.ops.triangulate(bm, faces=bm.faces)
    n = len(bm.faces)
    bm.to_mesh(me)
    bm.free()
    if n > most:
        d = o.modifiers.new("thin", "DECIMATE")
        d.ratio = most / n
        d.use_collapse_triangulate = True
        kit._apply(o)


def two_sided(o, faces):
    """These faces can be seen from behind too: a second set, the other way round."""
    import bpy
    import numpy as np
    me = o.data
    n = len(me.polygons)
    if not faces.any():
        return
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v)
    t = np.empty(n * 3, np.int32); me.loops.foreach_get("vertex_index", t); t = t.reshape(-1, 3)
    c = np.empty(n * 9, np.float32); me.corner_normals.foreach_get("vector", c); c = c.reshape(-1, 3, 3)
    u = np.empty(n * 6, np.float32); me.uv_layers.active.data.foreach_get("uv", u); u = u.reshape(-1, 3, 2)
    back = [2, 1, 0]
    t, c, u = np.concatenate([t, t[faces][:, back]]), np.concatenate([c, -c[faces][:, back]]), np.concatenate([u, u[faces][:, back]])
    v = np.concatenate([v.reshape(-1, 3)] * 2)                          # (points of their own, or Blender drops the second face)
    t[n:] += len(me.vertices)
    new = bpy.data.meshes.new(me.name)
    new.vertices.add(len(v)); new.vertices.foreach_set("co", v.ravel())
    new.loops.add(t.size); new.loops.foreach_set("vertex_index", t.ravel())
    new.polygons.add(len(t)); new.polygons.foreach_set("loop_start", np.arange(0, t.size, 3, dtype=np.int32))
    new.polygons.foreach_set("use_smooth", np.ones(len(t), bool))
    new.uv_layers.new(name="UVMap").data.foreach_set("uv", u.ravel())
    new.update(calc_edges=True)
    new.normals_split_custom_set(c.reshape(-1, 3).tolist())
    for m in me.materials:
        new.materials.append(m)
    o.data = new
    import bmesh
    bm = bmesh.new(); bm.from_mesh(new)
    loose = [q for q in bm.verts if not q.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS"); bm.to_mesh(new); bm.free()


def bring(game, model, o):
    import bpy
    import numpy as np
    from mathutils import Matrix
    import collection
    import kit
    kit.fresh()
    bpy.context.scene.render.threads_mode = "FIXED"
    bpy.context.scene.render.threads = int(os.environ.get("THREADS", "2"))
    name = name_of(game, model, o)
    obs, what = collection.load(game, model, o.get("tint"))
    parts = []
    for ob in obs:
        if ob.type != "MESH" or not len(ob.data.polygons):
            continue
        ob.data = ob.data.copy()
        ob.data.transform(ob.matrix_world)
        if ob.matrix_world.determinant() < 0:
            ob.data.flip_normals()
        ob.parent = None
        ob.matrix_world = Matrix()
        ob.modifiers.clear()
        parts.append(ob)
    for ob in parts:                                                    # one map of texture coordinates each, called the same
        ls = ob.data.uv_layers
        if not ls:
            ls.new(name="UVMap")
        while len(ls) > 1:
            ls.remove(ls[-1])
        ls[0].name = collection.UV
    whole = kit.join(parts, name)
    for ob in list(bpy.data.objects):
        if ob is not whole:
            bpy.data.objects.remove(ob)
    me = whole.data
    drop = [i for i, m in enumerate(me.materials) if m and m.get("was") in o.get("drop", [])]
    if drop:
        import bmesh
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in drop], context="FACES"); bm.to_mesh(me); bm.free()
    # Unity's z is the kit's y (see kit.export), so a model faces y from here on
    me.transform(Matrix.Rotation(-np.radians(o.get("turn", 0)), 4, "Z") @ Matrix.Scale(o.get("size", 1), 4))
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    lo, hi = co.min(0), co.max(0)
    mid, on = (lo + hi) / 2, o.get("on", "floor")
    at = {"floor": (mid[0], mid[1], lo[2]), "wall": (mid[0], lo[1], mid[2]), "roof": (mid[0], mid[1], hi[2])}[on]
    if o.get("keep"):                                                   # (where the trunk goes into the ground)
        foot = co[co[:, 2] < lo[2] + 0.12 * min(1.0, hi[2] - lo[2])]
        at = (foot[:, 0].mean(), foot[:, 1].mean(), lo[2])
    me.transform(Matrix.Translation([-float(v) for v in at]))
    if not o.get("ready"):
        thin(whole, o.get("tris", 3000))
    me = whole.data
    line = {"name": name, "from": f"{game}/{model}", "parts": []}
    done = []
    os.makedirs(TEX, exist_ok=True)

    def bring_texture(path, big, light=1.0):
        """A texture of the collection's, no bigger than this, and this much brighter."""
        from PIL import Image
        file = os.path.splitext(os.path.basename(path))[0]
        im = Image.open(path)
        im.load()
        clear = im.mode in ("RGBA", "LA") and im.getchannel("A").getextrema()[0] < 250
        out = os.path.join(TEX, file + (".png" if clear else ".jpg"))
        if not os.path.exists(out):
            im = im.convert("RGBA" if clear else "RGB")
            if light != 1:
                im = im.point([round(255 * (1 - (1 - i / 255) ** light)) if c < 3 else i for c in range(len(im.getbands())) for i in range(256)])
            if max(im.size) > big:
                k = big / max(im.size)
                im = im.resize((int(im.width * k), int(im.height * k)), Image.LANCZOS)
            tmp = out + f".{os.getpid()}" + os.path.splitext(out)[1]
            im.save(tmp, **({"optimize": True} if clear else {"quality": 90}))
            os.replace(tmp, out)
        return file

    if o.get("keep"):
        kit.smooth(whole, 60)
        for i, m in enumerate(list(whole.data.materials)):
            sel = np.array([p.material_index == i for p in whole.data.polygons])
            if not sel.any():
                continue
            w = what[m["was"]]
            ob = kit.copy(whole)
            import bmesh
            bm = bmesh.new(); bm.from_mesh(ob.data)
            bm.faces.ensure_lookup_table()
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != i], context="FACES"); bm.to_mesh(ob.data); bm.free()
            ob.name = ob.data.name = f"{name}_{len(done)}"
            if w.get("_Cull", 2) == 0:
                two_sided(ob, np.ones(len(ob.data.polygons), bool))
            c = w.get("_BaseColor", [1, 1, 1, 1])
            plain = not isinstance(w.get("_BaseMap"), str)
            light = next((v for k, v in LIGHTER.items() if k in m["was"]), 1.0)
            c = [1 - (1 - v) ** light if plain else 1 - (1 - v) ** 2 for v in c[:3]] if light != 1 else c
            f = 0.9
            part = {"mesh": ob.name, "tint": [round(v * f, 3) for v in c[:3]], "gloss": round(min(0.3, w.get("_Smoothness", 0.2)), 3)}
            if isinstance(w.get("_BaseMap"), str):
                part["color"] = bring_texture(w["_BaseMap"], 1024, light)
                part["cutout"] = collection.is_cutout(w)
            if isinstance(w.get("_BumpMap"), str):
                part["normal"] = bring_texture(w["_BumpMap"], 1024)
            line["parts"].append(part)
            done.append(ob)
        bpy.data.objects.remove(whole)
    elif o.get("ready"):
        from PIL import Image
        w = what[next(m for m in me.materials if m)["was"]]
        os.makedirs(BAKED, exist_ok=True)
        for k, t in (("Color", "_BaseMap"), ("Normal", "_BumpMap"), ("Mask", "_MetallicGlossMap")):
            im = Image.open(w[t])
            n = o.get("tex", 512) // (2 if k == "Mask" else 1)
            im = Image.merge(im.mode, [c.resize((n, n), Image.BOX) for c in im.split()])
            im.save(os.path.join(BAKED, f"{name}_{k}." + ("png" if k == "Mask" else "jpg")), **({} if k == "Mask" else {"quality": 94, "subsampling": 0}))
        me.uv_layers[0].name = "UVMap"
        whole.name = me.name = f"{name}_0"
        done.append(whole)
        line["parts"].append({"mesh": whole.name, "sheet": o["sheet"]})
    else:
        bumpy = False
        high = float(hi[2] - lo[2])
        both = {i for i, m in enumerate(me.materials) if m and what.get(m.get("was"), {}).get("_Cull", 2) == 0}
        for i, m in enumerate(me.materials):
            if m is None:
                me.materials[i] = m = collection.node_material("plain", {"keywords": []})
            b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
            if m.get("was") not in o.get("glow", []):
                b.inputs["Emission Strength"].default_value = 0
            bumpy |= bool(m.get("bumpy"))
            m["ao"] = max(0.05, min(0.4, high * 0.16))
            weather(m, o.get("dirt", 0.5), o.get("faded", 0.0), high, o.get("light", 1.0))
        kit.smooth(whole)
        kit.unwrap([whole], 0.004, keep=(collection.UV,))
        flags = np.array([o.get("lined", False) or p.material_index in both for p in whole.data.polygons])
        maps = kit.bake_maps(name, [whole], o.get("tex", 512), 3, BAKED)
        if not bumpy:
            os.remove(maps.pop("Normal"))
        whole.data.uv_layers.remove(whole.data.uv_layers[collection.UV])
        two_sided(whole, flags)
        whole.name = whole.data.name = f"{name}_0"
        done.append(whole)
        line["parts"].append({"mesh": whole.name, "sheet": o["sheet"]})
    co = np.concatenate([np.array([v.co[:] for v in ob.data.vertices]) for ob in done])
    lo, hi = co.min(0), co.max(0)
    line["min"], line["max"] = [round(float(lo[i]), 3) for i in (0, 2, 1)], [round(float(hi[i]), 3) for i in (0, 2, 1)]
    line["tris"] = sum(len(ob.data.polygons) for ob in done)
    # The parts hang from an empty of the model's name: with one part only, Unity would call it after the file
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    for ob in done:
        ob.parent = root
    bpy.context.view_layer.update()
    kit.export(os.path.join(OUT, name + ".fbx"), [root] + done)
    with open(os.path.join(BAKED, name + ".json"), "w") as f:
        json.dump(line, f, ensure_ascii=False)


# ---------------------------------------------------------------------------------------------- all of them


def lay_out():
    """The sheets: every model's square of texture, biggest first, along a curve that packs squares with no gaps."""
    import numpy as np
    from PIL import Image, ImageFile
    CELL = 256
    lines = {}
    for e in LIST:
        with open(os.path.join(BAKED, name_of(*e) + ".json")) as f:
            lines[name_of(*e)] = json.load(f)
    sheets = []
    for sheet, metres in SHEETS.items():
        names = [name_of(*e) for e in LIST if e[2].get("sheet") == sheet]
        size = {n: Image.open(os.path.join(BAKED, n + "_Color.jpg")).width for n in names}
        names.sort(key=lambda n: (-size[n], n))
        cells = sum((size[n] // CELL) ** 2 for n in names)
        w = 1
        while w * w < cells:
            w *= 2
        h = w // 2 if cells * 2 <= w * w else w
        w, h = w * CELL, h * CELL
        if w > 4096:
            sys.exit(f"too much on sheet {sheet}")
        file = lambda n, k: os.path.join(BAKED, f"{n}_{k}." + ("jpg" if k in ("Color", "Normal") else "png"))
        kinds = {"Color": (1, "RGB", (90, 86, 80)), "Mask": (2 if metres == 0 else 4, "RGBA", (0, 255, 0, 40)),
                 "Normal": (2, "RGB", (128, 128, 255)), "Glow": (4, "RGB", (0, 0, 0))}
        kinds = {k: v for k, v in kinds.items() if any(os.path.exists(file(n, k)) for n in names)}
        pages = {k: Image.new(m, (w // d, h // d), c) for k, (d, m, c) in kinds.items()}
        at = 0
        for n in names:
            x = sum(((at >> (2 * b)) & 1) << b for b in range(8)) * CELL
            y = sum(((at >> (2 * b + 1)) & 1) << b for b in range(8)) * CELL
            at += (size[n] // CELL) ** 2
            for k, (d, m, _) in kinds.items():
                if os.path.exists(file(n, k)):
                    im = Image.open(file(n, k)).convert(m)
                    im = Image.merge(m, [c.resize((size[n] // d,) * 2, Image.BOX) for c in im.split()])
                    pages[k].paste(im, (x // d, (h - y - size[n]) // d))
            lines[n]["parts"][0]["at"] = [x / w, y / h, size[n] / w, size[n] / h]
        for k, im in pages.items():
            path = os.path.join(TEX, f"{sheet}_{k}.")
            if k in ("Color", "Normal"):
                ImageFile.MAXBLOCK = max(ImageFile.MAXBLOCK, im.width * im.height * 4)
                im.save(path + "jpg", quality=90, optimize=True)
            else:
                a = np.asarray(im)
                if k == "Mask":                                          # (32 steps are plenty, and take a third of the room)
                    a = np.clip((a.astype(np.int32) + 4) // 8 * 8, 0, 255).astype(np.uint8)
                Image.fromarray(a).save(path + "png", optimize=True)
        sheets.append({"name": sheet, "metres": metres, "normal": "Normal" in pages, "glow": "Glow" in pages})
        print(f"{sheet}: {len(names)} models, {w} x {h}, {cells * CELL * CELL * 100 // (w * h)}% full")
    with open(os.path.join(OUT, "models.json"), "w") as f:
        f.write('{"sheets": [\n' + ",\n".join(json.dumps(x) for x in sheets) + '\n],\n"models": [\n')
        f.write(",\n".join(json.dumps(lines[n], ensure_ascii=False) for n in sorted(lines)) + "\n]}\n")
    # Nothing left over from before
    keep = {f"{s_['name']}_{k}" for s_ in sheets for k in ("Color", "Mask", "Normal", "Glow")} | {p.get(k) for l in lines.values() for p in l["parts"] for k in ("color", "normal")}
    for f in os.listdir(TEX):
        if f.split(".")[0] not in keep:
            os.remove(os.path.join(TEX, f))
    for f in os.listdir(OUT):
        if f.endswith((".fbx", ".fbx.meta")) and f.split(".fbx")[0] not in lines:
            os.remove(os.path.join(OUT, f))
    print(f"{len(lines)} models, {sum(m['tris'] for m in lines.values()):,} triangles")


def main():
    if len(sys.argv) > 2 and sys.argv[1] == "--one":
        bad = 0
        for i in sys.argv[2:]:
            try:
                bring(*LIST[int(i)])
            except Exception as e:                                      # (the others can still be done)
                bad = 1
                print(f"FAILED {name_of(*LIST[int(i)])}: {e!r}", file=sys.stderr)
        sys.exit(bad)
    names = sys.argv[1:]
    known = [name_of(*e) for e in LIST]
    unknown = set(names) - set(known) - {"all"}
    if unknown:
        sys.exit(f"not in the list: {', '.join(sorted(unknown))}")
    for d in (OUT, TEX, BAKED):
        os.makedirs(d, exist_ok=True)
    have = lambda n: os.path.exists(os.path.join(BAKED, n + ".json")) and os.path.exists(os.path.join(OUT, n + ".fbx"))
    pick = [i for i, n in enumerate(known) if "all" in names or n in names or not have(n)]
    jobs = min(int(os.environ.get("JOBS", "3")), len(pick))
    running = [subprocess.Popen([sys.executable, os.path.abspath(__file__), "--one", *map(str, pick[j::jobs])]) for j in range(jobs)]
    if any([p.wait() for p in running]):
        sys.exit("some of them failed")
    lay_out()


if __name__ == "__main__":
    main()
