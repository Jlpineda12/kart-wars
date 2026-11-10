"""
Kart Wars - export the garage "Taller Racing Colombia" (collection
09_Taller_Racing_Colombia_Showroom) for the GARAGE menu.

Run (background; the .blend on disk is not modified):
  /Applications/Blender.app/Contents/MacOS/Blender -b \
      "Blender/Karts_Colombia_Modular_Garage.blend" \
      --python "Blender/peak_kart/taller_export.py"

Everything is flattened into ONE mesh (modifiers applied, world space) with the
turntable centre at the origin, so the FBX needs no hierarchy fix-ups:
  Assets/Resources/Garage/Taller.fbx      (+Z forward like the karts, metres)
  Assets/Resources/Garage/Textures/*.png  murals, neon signs, flag, brick
  Assets/Resources/Garage/garage_materials.json  colour / texture / glow
  Assets/Resources/Garage/garage_camera.json     the showroom camera (Unity space)
Unity side: Editor/PeakPilotKit.cs (menu Kart Wars/Pilots/Import garage).
"""
import json
import math
import os
import shutil

import bmesh
import bpy
from mathutils import Matrix, Vector

PROJECT = "/Users/luiispineda/Kart Wars"
OUT_DIR = PROJECT + "/Assets/Resources/Garage"
TEX_DIR = OUT_DIR + "/Textures"
COLL = "09_Taller_Racing_Colombia_Showroom"
CENTRE = Vector((120.0, -0.25, 0.0))       # turntable centre
os.makedirs(TEX_DIR, exist_ok=True)

coll = bpy.data.collections[COLL]


def world(o):
    """matrix_world is not evaluated for hidden objects in background mode: rebuild it."""
    if o.parent is None:
        return o.matrix_basis.copy()
    if o.parent_type == 'BONE':
        b = o.parent.data.bones[o.parent_bone]
        return world(o.parent) @ b.matrix_local @ Matrix.Translation((0, b.length, 0)) @ o.matrix_parent_inverse @ o.matrix_basis
    return world(o.parent) @ o.matrix_parent_inverse @ o.matrix_basis

src_objs = [o for o in coll.all_objects if o.type == 'MESH']
cam = next((o for o in coll.all_objects if o.type == 'CAMERA'), None)


# --- brick texture ------------------------------------------------------------
def brick_png(path, w=256, h=256):
    img = bpy.data.images.new("T_TRC_Brick", w, h, alpha=False)
    px = [0.0] * (w * h * 4)
    rows, per = 8, 4
    mortar = (0.72, 0.63, 0.54)
    tones = [(0.58, 0.28, 0.17), (0.66, 0.34, 0.21), (0.52, 0.25, 0.16), (0.62, 0.31, 0.19)]
    for y in range(h):
        r = int(y / h * rows)
        fy = (y / h * rows) % 1.0
        for x in range(w):
            u = x / w * per + (0.5 if r % 2 else 0.0)
            fx = u % 1.0
            i = (y * w + x) * 4
            if fy < 0.09 or fx < 0.045:
                c = mortar
            else:
                c = tones[(int(u) * 7 + r * 3) % len(tones)]
                n = ((x * 73856093 ^ y * 19349663) % 100) / 100.0 * 0.05
                c = tuple(min(1.0, k + n - 0.025) for k in c)
            px[i:i + 4] = (*c, 1.0)
    img.pixels = px
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()


brick_png(os.path.join(TEX_DIR, "T_TRC_Brick.png"))


# --- materials sidecar --------------------------------------------------------
def info(m):
    out = {}
    col, tex, glow = None, None, 0.0
    nodes = m.node_tree.nodes if m.node_tree else []
    for n in nodes:
        if n.type == 'TEX_IMAGE' and n.image:
            tex = n.image
        elif n.type == 'BSDF_PRINCIPLED':
            s = n.inputs['Base Color']
            if not s.is_linked:
                col = tuple(s.default_value)[:3]
            es = n.inputs.get('Emission Strength')
            ec = n.inputs.get('Emission Color')
            if es and ec and es.default_value > 0 and sum(ec.default_value[:3]) > 0:
                glow = max(glow, es.default_value)
                if col is None:
                    col = tuple(ec.default_value)[:3]
        elif n.type == 'EMISSION':
            glow = max(glow, n.inputs['Strength'].default_value)
            if not n.inputs['Color'].is_linked:
                col = tuple(n.inputs['Color'].default_value)[:3]
        elif n.type == 'TEX_BRICK':
            out["brick"] = True
    if col is None:
        ramps = [n for n in nodes if n.type == 'VALTORGB']
        if ramps:
            col = tuple(ramps[-1].color_ramp.elements[-1].color)[:3]
        else:
            col = tuple(m.diffuse_color)[:3]
    out["color"] = [round(c, 4) for c in col]
    if glow > 0:
        out["glow"] = round(min(glow, 6.0), 2)
    if tex is not None:
        fn = bpy.path.basename(tex.filepath_raw or tex.filepath) or (tex.name + ".png")
        src = bpy.path.abspath(tex.filepath_raw or tex.filepath)
        dst = os.path.join(TEX_DIR, fn)
        if src and os.path.exists(src):
            shutil.copyfile(src, dst)
        else:
            tex.save_render(dst)
        out["texture"] = os.path.splitext(fn)[0]
    if "Outline" in m.name:
        out["ink"] = True
    if out.get("brick"):
        out["texture"] = "T_TRC_Brick"
    return out


mats = {}
for o in src_objs:
    for m in o.data.materials:
        if m and m.name not in mats:
            mats[m.name] = info(m)
with open(os.path.join(OUT_DIR, "garage_materials.json"), "w") as f:
    json.dump(mats, f, indent=1)

# --- flatten into one mesh ----------------------------------------------------
dg = bpy.context.evaluated_depsgraph_get()
bm_all = bmesh.new()
mat_index = {}
final_mats = []
uv_all = bm_all.loops.layers.uv.new("UVMap")
for o in src_objs:
    if o.hide_render:
        continue
    ev = o.evaluated_get(dg)
    me = ev.to_mesh()
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.transform(Matrix.Translation(-CENTRE) @ world(o))
    if world(o).determinant() < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    src_uv = bm.loops.layers.uv.active
    # slot -> global material index
    remap = []
    for m in me.materials:
        key = m.name if m else "None"
        if key not in mat_index:
            mat_index[key] = len(final_mats)
            final_mats.append(m)
        remap.append(mat_index[key])
    # copy into the shared bmesh
    vmap = {}
    for v in bm.verts:
        vmap[v] = bm_all.verts.new(v.co)
    for fa in bm.faces:
        try:
            nf = bm_all.faces.new([vmap[v] for v in fa.verts])
        except ValueError:
            continue
        nf.smooth = fa.smooth
        slot = remap[fa.material_index] if fa.material_index < len(remap) else 0
        nf.material_index = slot
        m = final_mats[slot]
        brick = m is not None and mats.get(m.name, {}).get("brick")
        for l_src, l_dst in zip(fa.loops, nf.loops):
            if brick or src_uv is None:
                # box mapping, 1.2 m per brick tile
                n = fa.normal
                p = l_src.vert.co
                ax = max(range(3), key=lambda k: abs(n[k]))
                a, b = [(1, 2), (0, 2), (0, 1)][ax]
                l_dst[uv_all].uv = (p[a] / 1.2, p[b] / 1.2)
            else:
                l_dst[uv_all].uv = l_src[src_uv].uv
    bm.free()
    ev.to_mesh_clear()

me_out = bpy.data.meshes.new("Taller")
bm_all.to_mesh(me_out)
bm_all.free()
for m in final_mats:
    me_out.materials.append(m)
ob = bpy.data.objects.new("Taller", me_out)
bpy.context.scene.collection.objects.link(ob)
print("FLAT", len(me_out.vertices), "verts", len(final_mats), "materials")

bpy.ops.object.select_all(action='DESELECT')
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
bpy.ops.export_scene.fbx(
    filepath=os.path.join(OUT_DIR, "Taller.fbx"), use_selection=True, object_types={'MESH'},
    use_mesh_modifiers=False, mesh_smooth_type='FACE', apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
    axis_forward='-Z', axis_up='Y', add_leaf_bones=False, path_mode='STRIP', embed_textures=False)

# --- showroom camera in Unity space ( Blender (x, y, z) -> Unity (-x, z, -y) ) ---
if cam is not None:
    p = world(cam).translation - CENTRE
    fwd = world(cam).to_3x3() @ Vector((0, 0, -1))
    data = {
        "position": [-p.x, p.z, -p.y],
        "forward": [-fwd.x, fwd.z, -fwd.y],
        "vfov": math.degrees(2 * math.atan(cam.data.sensor_width * 9 / 16 / (2 * cam.data.lens))),
    }
    with open(os.path.join(OUT_DIR, "garage_camera.json"), "w") as f:
        json.dump(data, f, indent=1)
    print("CAM", data)
print("DONE")
