"""
Reads a model of the Model-Storage collection into Blender: its FBX, and what its Unity materials (.mat, URP Lit) say.

Where the collection is: the MODEL_STORAGE environment variable, or a folder of that name next to this repository.
"""
import glob
import os
import re

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
WHERE = os.environ.get("MODEL_STORAGE") or os.path.join(os.path.dirname(REPO), "Model-Storage")
MODELS = os.path.join(WHERE, "Assets", "Models")

UV = "as made"          # what the models' own texture coordinates are called, once loaded

_guids = {}


def folder(game, name):
    return os.path.join(MODELS, game, name)


def guids(game):
    """Unity's ids of a game's materials and textures, and their files."""
    if game not in _guids:
        found = {}
        for p in glob.glob(os.path.join(glob.escape(os.path.join(MODELS, game)), "**", "*.meta"), recursive=True):
            if p.lower().endswith((".png.meta", ".jpg.meta", ".jpeg.meta", ".tga.meta", ".mat.meta")):
                with open(p) as f:
                    found[re.search(r"guid: (\w+)", f.read(300)).group(1)] = p[:-5]
        _guids[game] = found
    return _guids[game]


def read_mat(path, ids):
    with open(path) as f:
        t = f.read()
    o = {}
    for k, v in re.findall(r"- (_\w+): (-?[\d.eE+-]+)$", t, re.M):
        o[k] = float(v)
    for k, *c in re.findall(r"- (_\w+): \{r: ([^,]+), g: ([^,]+), b: ([^,]+), a: ([^}]+)\}", t):
        o[k] = [float(v) for v in c]
    pat = r"- (_\w+):\s+m_Texture: \{fileID: \d+(?:, guid: (\w+), type: \d+)?\}\s+m_Scale: \{x: ([^,]+), y: ([^}]+)\}\s+m_Offset: \{x: ([^,]+), y: ([^}]+)\}"
    for k, g, *st in re.findall(pat, t):
        if g in ids:
            o[k] = ids[g]
            o[k + "_ST"] = [float(v) for v in st]
    words = re.search(r"m_ValidKeywords:((?:\n  - \w+)*)", t)
    o["keywords"] = re.findall(r"- (\w+)", words.group(1)) if words else []
    return o


def materials(game, name):
    """The model's FBX, and for each material name in it what the material is."""
    ids = guids(game)
    fbx = glob.glob(os.path.join(glob.escape(folder(game, name)), "*.fbx"))[0]
    with open(fbx + ".meta") as f:
        t = f.read()
    out = {}
    for n, g in re.findall(r"name: (.*)\n    second: \{fileID: 2100000, guid: (\w+)", t):
        if g in ids:
            out[n.strip().strip("\"'")] = read_mat(ids[g], ids)
    return fbx, out


def linear(c):
    return [((v + 0.055) / 1.055) ** 2.4 if v > 0.04045 else v / 12.92 for v in c[:3]]


def is_cutout(o):
    return bool(o.get("_AlphaClip")) and isinstance(o.get("_BaseMap"), str)


def node_material(name, o, tint=None):
    """The same thing for Blender."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    b = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")

    def tex(k, data=False):
        n = t.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(o[k], check_existing=True)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        u = t.nodes.new("ShaderNodeUVMap")
        u.uv_map = UV
        t.links.new(u.outputs["UV"], n.inputs["Vector"])
        s = o.get(k + "_ST", [1, 1, 0, 0])
        if s != [1, 1, 0, 0]:
            mp = t.nodes.new("ShaderNodeMapping")
            mp.inputs["Scale"].default_value = (s[0], s[1], 1)
            mp.inputs["Location"].default_value = (s[2], s[3], 0)
            t.links.new(u.outputs["UV"], mp.inputs["Vector"])
            t.links.new(mp.outputs["Vector"], n.inputs["Vector"])
        return n

    has = lambda k: isinstance(o.get(k), str) and os.path.exists(o[k])
    c = tint or o.get("_BaseColor", o.get("_Color", [0.8, 0.8, 0.8, 1]))
    c = linear([v * 0.35 for v in c[:3]] if len(c) > 3 and c[3] < 0.7 else c)           # (see-through glass comes out as dark glass)
    b.inputs["Base Color"].default_value = (*c, 1)
    b.inputs["Metallic"].default_value = o.get("_Metallic", 0)
    b.inputs["Roughness"].default_value = 1 - min(0.88, o.get("_Smoothness", 0.5))
    base = "_BaseMap" if has("_BaseMap") else "_MainTex"
    if has(base):
        i = tex(base)
        mx = t.nodes.new("ShaderNodeMix")
        mx.data_type = "RGBA"
        mx.blend_type = "MULTIPLY"
        mx.inputs[0].default_value = 1
        mx.inputs[7].default_value = (*c, 1)
        t.links.new(i.outputs["Color"], mx.inputs[6])
        t.links.new(mx.outputs[2], b.inputs["Base Color"])
    if has("_BumpMap"):
        i = tex("_BumpMap", True)
        nm = t.nodes.new("ShaderNodeNormalMap")
        nm.inputs[0].default_value = o.get("_BumpScale", 1)
        t.links.new(i.outputs["Color"], nm.inputs["Color"])
        t.links.new(nm.outputs[0], b.inputs["Normal"])
        m["bumpy"] = 1
    if has("_MetallicGlossMap"):
        i = tex("_MetallicGlossMap", True)
        t.links.new(i.outputs["Color"], b.inputs["Metallic"])
        inv = t.nodes.new("ShaderNodeMath")
        inv.operation = "MULTIPLY_ADD"
        inv.inputs[1].default_value = -o.get("_Smoothness", 1)
        inv.inputs[2].default_value = 1
        t.links.new(i.outputs["Alpha"], inv.inputs[0])
        t.links.new(inv.outputs[0], b.inputs["Roughness"])
    glow = o.get("_EmissionColor", [0, 0, 0, 1])
    if "_EMISSION" in o["keywords"] and max(glow[:3]) > 0:
        top = max(1.0, max(glow[:3]))
        b.inputs["Emission Color"].default_value = (*[v / top for v in glow[:3]], 1)
        b.inputs["Emission Strength"].default_value = 1
        if has("_EmissionMap"):
            t.links.new(tex("_EmissionMap").outputs["Color"], b.inputs["Emission Color"])
    return m


def load(game, name, tints=None):
    """The model's meshes, with Blender materials. Also what each of those materials was."""
    fbx, what = materials(game, name)
    had = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx)
    bpy.context.view_layer.update()
    new = [o for o in bpy.data.objects if o not in had]
    made = {}
    for o in new:
        if o.type != "MESH":
            continue
        for s in o.material_slots:
            if s.material is None or s.material in made.values():
                continue
            n = s.material.name if s.material.name in what else re.sub(r"\.\d{3}$", "", s.material.name)
            if n in what:
                if n not in made:
                    made[n] = node_material(n, what[n], (tints or {}).get(n))
                    made[n]["was"] = n
                s.material = made[n]
    return new, what
