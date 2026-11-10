"""
Kart Wars - cel-shaded ITEM BOX (Oct 30, 2026).

Run (background, empty scene):
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup \
      --python "Blender/itembox/kw_itembox.py"

Builds Blender/itembox/ItemBox_CelShading.blend and exports the flat FBX
Assets/Resources/Items/ItemBox.fbx (objects Panels / Frame / Question, +Z forward,
1 unit = 1 m, centred on the origin) plus its textures in Resources/Items/Textures:
  T_ItemBox_Panel.png     translucent glass panel, toon bands baked in (light band,
                          shadow band, two shine streaks, bright rim, sparkles),
                          white so the game tints it with the rainbow
  T_ItemBox_Frame.png     painted gold frame (flat cel bands + brush grain)
  T_ItemBox_Question.png  gold "?" with a hard shadow band
Painted grain = two CC0 Poly Haven maps (polyhaven_cc0/: painted_plaster_wall,
painted_metal_shutter roughness). Unity: Editor/PeakPilotKit.cs (Import item box).
"""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Vector

HERE = "/Users/luiispineda/Kart Wars/Blender/itembox"
PROJECT = "/Users/luiispineda/Kart Wars"
TEX_OUT = PROJECT + "/Assets/Resources/Items/Textures"
FBX_OUT = PROJECT + "/Assets/Resources/Items/ItemBox.fbx"
SIZE = 1.2              # box edge (m)
os.makedirs(TEX_OUT, exist_ok=True)

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)


# --------------------------------------------------------------------------
# textures (numpy, RGBA float, origin bottom-left)
# --------------------------------------------------------------------------
def grain(name, n):
    """CC0 roughness map resampled to n x n, 0..1, mean 0.5."""
    img = bpy.data.images.load(os.path.join(HERE, "polyhaven_cc0", name))
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, img.channels)[:, :, 0]
    ys = (np.arange(n) * h // n)
    xs = (np.arange(n) * w // n)
    a = a[np.ix_(ys, xs)]
    a = (a - a.mean()) / (a.std() + 1e-5)
    return np.clip(0.5 + a * 0.18, 0, 1)


def save(name, px):
    n = px.shape[0]
    img = bpy.data.images.new(name, n, n, alpha=True)
    img.pixels = px.ravel().tolist()
    img.filepath_raw = os.path.join(TEX_OUT, name + ".png")
    img.file_format = 'PNG'
    img.save()
    return img


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def panel_tex(n=512):
    u, v = np.meshgrid((np.arange(n) + 0.5) / n, (np.arange(n) + 0.5) / n)
    plaster = grain("painted_plaster_wall_rough_1k.png", n)
    val = np.full((n, n), 0.92, np.float32)
    alpha = np.full((n, n), 0.22, np.float32)
    d = u - v                                   # diagonal coordinate (top-left = negative)
    # toon light band (top-left) and shadow band (bottom-right): hard cel steps
    light = (u + (1 - v)) < 0.62
    shadow = (u + (1 - v)) > 1.45
    val = np.where(light, 1.0, val)
    alpha = np.where(light, 0.42, alpha)
    val = np.where(shadow, 0.68, val)
    alpha = np.where(shadow, 0.4, alpha)
    # two shine streaks
    for c, w in ((-0.18, 0.055), (-0.02, 0.022)):
        s = np.abs(d - c) < w
        val = np.where(s, 1.0, val)
        alpha = np.where(s, 0.9, alpha)
    # bright rim (inner border)
    edge = np.minimum(np.minimum(u, 1 - u), np.minimum(v, 1 - v))
    rim = edge < 0.07
    val = np.where(rim, 1.0, val)
    alpha = np.where(rim, 0.92, alpha)
    alpha = np.where((edge >= 0.07) & (edge < 0.085), 0.15, alpha)   # dark-ish gap = ink line feel
    # sparkles (4-point stars)
    for sx, sy, r in ((0.78, 0.8, 0.07), (0.24, 0.3, 0.045), (0.7, 0.22, 0.035)):
        dx, dy = np.abs(u - sx), np.abs(v - sy)
        star = (dx * dy < r * 0.0045) & (dx + dy < r)
        val = np.where(star, 1.0, val)
        alpha = np.where(star, 0.95, alpha)
    # painted grain (CC0 plaster) on value and alpha
    val = np.clip(val * (0.86 + 0.28 * plaster), 0, 1)
    alpha = np.clip(alpha * (0.85 + 0.3 * plaster), 0, 1)
    px = np.stack([val, val, val, alpha], axis=-1)
    return save("T_ItemBox_Panel", px)


def cel_tex(name, base, shade, light, n=256, scratches=False):
    """Painted flat colour with a hard shadow band and a highlight band (vertical = UV v)."""
    u, v = np.meshgrid((np.arange(n) + 0.5) / n, (np.arange(n) + 0.5) / n)
    g = grain("painted_plaster_wall_rough_1k.png", n)
    col = np.empty((n, n, 3), np.float32)
    col[:] = base
    col[v < 0.32] = shade
    col[v > 0.78] = light
    k = 0.88 + 0.24 * g
    if scratches:
        sc = grain("painted_metal_shutter_rough_1k.png", n)
        k = k * np.where(sc > 0.82, 1.12, 1.0)
    col = np.clip(col * k[..., None], 0, 1)
    px = np.concatenate([col, np.ones((n, n, 1), np.float32)], axis=-1)
    return save(name, px)


t_panel = panel_tex()
t_frame = cel_tex("T_ItemBox_Frame", (1.0, 0.78, 0.22), (0.86, 0.45, 0.08), (1.0, 0.95, 0.65), scratches=True)
t_q = cel_tex("T_ItemBox_Question", (1.0, 0.86, 0.2), (0.9, 0.5, 0.06), (1.0, 0.98, 0.75))


# --------------------------------------------------------------------------
# materials (Blender preview: toon ramp; Unity rebuilds them by name)
# --------------------------------------------------------------------------
def material(name, img=None, alpha=False, color=(1, 1, 1)):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = 0.6
    if img is not None:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        if alpha:
            nt.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
            m.surface_render_method = 'BLENDED'
    return m


m_panel = material("M_ItemBox_Panel", t_panel, alpha=True)
m_frame = material("M_ItemBox_Frame", t_frame)
m_q = material("M_ItemBox_Question", t_q)
m_ink = material("M_ItemBox_Ink", color=(0.05, 0.04, 0.08))
for _m in (m_ink, m_frame, m_q):
    _m.use_backface_culling = True          # inverted hull: only the far side of the shell shows


def obj(name, me, mats):
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    for m in mats:
        o.data.materials.append(m)
    return o


def ink_shell(o, thickness):
    """Inverted hull outline baked into the mesh (second material slot)."""
    o.data.materials.append(m_ink)
    sol = o.modifiers.new("Ink", 'SOLIDIFY')
    sol.thickness = thickness
    sol.offset = 1.0
    sol.use_flip_normals = True
    sol.use_rim = False
    sol.material_offset = len(o.data.materials) - 1
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier="Ink")


# --------------------------------------------------------------------------
# panels: 6 quads, each with full 0..1 UVs, slightly inside the frame
# --------------------------------------------------------------------------
h = SIZE * 0.5 * 0.97
bm = bmesh.new()
uv = bm.loops.layers.uv.new("UVMap")
for axis in range(3):
    for sign in (-1, 1):
        n = Vector((0, 0, 0)); n[axis] = sign
        a = Vector((0, 0, 0)); a[(axis + 1) % 3] = 1
        b = n.cross(a)
        c = n * h
        vs = [bm.verts.new(c + (a * x + b * y) * h) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        f = bm.faces.new(vs)
        for l, (x, y) in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
            l[uv].uv = (x, y)
me = bpy.data.meshes.new("Panels")
bm.normal_update()
bm.to_mesh(me)
bm.free()
panels = obj("Panels", me, [m_panel])

# --------------------------------------------------------------------------
# frame: the 12 cube edges as rounded bars (wireframe + bevel), box-mapped UVs
# --------------------------------------------------------------------------
bpy.ops.mesh.primitive_cube_add(size=SIZE)
frame = bpy.context.active_object
frame.name = "Frame"
wf = frame.modifiers.new("Wire", 'WIREFRAME')
wf.thickness = 0.11
wf.use_even_offset = True
wf.use_relative_offset = False
bv = frame.modifiers.new("Bevel", 'BEVEL')
bv.width = 0.022
bv.segments = 2
bv.limit_method = 'ANGLE'
bpy.ops.object.modifier_apply(modifier="Wire")
bpy.ops.object.modifier_apply(modifier="Bevel")
frame.data.materials.clear()
frame.data.materials.append(m_frame)
# UV v = height of the vertex in its bar section (gives the cel bands a vertical read)
bm = bmesh.new()
bm.from_mesh(frame.data)
uvl = bm.loops.layers.uv.verify()
for f in bm.faces:
    for l in f.loops:
        p = l.vert.co
        l[uvl].uv = ((p.x + p.y) * 0.8 + 0.5, (p.z / SIZE) + 0.5)
bm.to_mesh(frame.data)
bm.free()
for p in frame.data.polygons:
    p.use_smooth = False
ink_shell(frame, 0.018)

# --------------------------------------------------------------------------
# the floating "?" (extruded text, gold, inked)
# --------------------------------------------------------------------------
cu = bpy.data.curves.new("Q", 'FONT')
cu.body = "?"
cu.size = 1.0
cu.extrude = 0.09
cu.bevel_depth = 0.018
cu.bevel_resolution = 2
cu.align_x = 'CENTER'
cu.align_y = 'CENTER'
qo = bpy.data.objects.new("QText", cu)
bpy.context.scene.collection.objects.link(qo)
qo.rotation_euler = (math.radians(90), 0, 0)       # stands up, faces -Y (= kart forward / camera)
bpy.context.view_layer.objects.active = qo
qo.select_set(True)
bpy.ops.object.convert(target='MESH')
q = bpy.context.active_object
q.name = "Question"
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
# centre it in the box
bb = [q.matrix_world @ Vector(c) for c in q.bound_box]
centre = sum(bb, Vector()) / 8
for v in q.data.vertices:
    v.co -= centre
q.data.materials.clear()
q.data.materials.append(m_q)
bm = bmesh.new()
bm.from_mesh(q.data)
uvl = bm.loops.layers.uv.verify()
zmin = min(v.co.z for v in bm.verts); zmax = max(v.co.z for v in bm.verts)
for f in bm.faces:
    for l in f.loops:
        p = l.vert.co
        # front faces darker at the bottom = baked cel shadow; sides (normal ±X/Z) shaded band
        l[uvl].uv = (0.5, (p.z - zmin) / max(1e-4, zmax - zmin) * (0.7 if abs(f.normal.y) < 0.5 else 1.0))
bm.to_mesh(q.data)
bm.free()
ink_shell(q, 0.022)

# --------------------------------------------------------------------------
# save + export
# --------------------------------------------------------------------------
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "ItemBox_CelShading.blend"))
bpy.ops.object.select_all(action='DESELECT')
for o in (panels, frame, q):
    o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=FBX_OUT, use_selection=True, object_types={'MESH'},
    mesh_smooth_type='FACE', apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    bake_space_transform=True, axis_forward='-Z', axis_up='Y', path_mode='STRIP', embed_textures=False)
print("QBOUNDS", [tuple(round(x, 3) for x in q.dimensions)])
print("EXPORTED", FBX_OUT, [(o.name, len(o.data.vertices)) for o in (panels, frame, q)])
