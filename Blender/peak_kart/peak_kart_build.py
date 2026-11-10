"""
Kart Wars - build + export the 10 PEAK pilots in kart suits.

Run (background; the source .blend is not modified):
  /Applications/Blender.app/Contents/MacOS/Blender -b \
      "Blender/PEAK_Personajes_Animaciones.blend" \
      --python "Blender/peak_kart/peak_kart_build.py"

Result:
  Blender/PEAK_Pilotos_Kart.blend            restyled pilots + Idle/Drive/Wave/Cheer
  Assets/Resources/Pilots/PEAK_Pilot_XX.fbx  rig + skinned mesh (+ ink outline shell)
                                             + props, 4 takes "Rig_PEAK_XX|Clip"
  Assets/Resources/Pilots/Textures/*.png     faces, flag, cap weave
  Assets/Resources/Pilots/pilot_materials.json  colour / texture per material
Unity side: Editor/PeakPilotKit.cs (menu Kart Wars/Pilots/Import PEAK pilots).
"""
import json
import os
import shutil
import sys

import bpy

HERE = "/Users/luiispineda/Kart Wars/Blender/peak_kart"
sys.path.insert(0, HERE)
import peak_kart_suits as SUITS  # noqa: E402
import peak_kart_anims as ANIMS  # noqa: E402

PROJECT = "/Users/luiispineda/Kart Wars"
OUT_BLEND = PROJECT + "/Blender/PEAK_Pilotos_Kart.blend"
OUT_DIR = PROJECT + "/Assets/Resources/Pilots"
TEX_DIR = OUT_DIR + "/Textures"
OUTLINE = 0.0065            # ink shell thickness (m)

os.makedirs(TEX_DIR, exist_ok=True)

# 1. suits + clips ------------------------------------------------------------
print("restyled", SUITS.restyle_all())
rigs = sorted([o for o in bpy.data.objects if o.type == 'ARMATURE' and o.name.startswith("Rig_PEAK_")],
              key=lambda o: o.name)
ANIMS.build(rigs[0])                     # shared: all rigs have the same rest pose
for k in [o for o in bpy.data.objects if o.name.startswith("Kart_")]:
    k.hide_set(True)
    k.hide_render = True
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND, compress=True)
print("SAVED", OUT_BLEND)


# 2. materials: colour + texture sidecar, textures copied ------------------------
def mat_info(m):
    col, tex = None, None
    for n in m.node_tree.nodes if m.node_tree else []:
        if n.type == 'TEX_IMAGE' and n.image:
            tex = n.image
        elif n.type == 'RGB':
            col = tuple(n.outputs[0].default_value)[:3]
        elif n.type in ('BSDF_PRINCIPLED', 'BSDF_DIFFUSE') and col is None:
            s = n.inputs['Base Color' if n.type == 'BSDF_PRINCIPLED' else 'Color']
            if not s.is_linked:
                col = tuple(s.default_value)[:3]
    if col is None:
        col = tuple(m.diffuse_color)[:3]
    out = {"color": [round(c, 4) for c in col]}
    if tex is not None:
        fn = bpy.path.basename(tex.filepath_raw or tex.filepath or (tex.name + ".png"))
        if not fn.lower().endswith(".png"):
            fn += ".png"
        dst = os.path.join(TEX_DIR, fn)
        src = bpy.path.abspath(tex.filepath_raw or tex.filepath)
        if src and os.path.exists(src):
            shutil.copyfile(src, dst)
        else:
            tex.save_render(dst)
        out["texture"] = os.path.splitext(fn)[0]
    return out


ink = bpy.data.materials.get("M_PEAK_Ink") or bpy.data.materials.new("M_PEAK_Ink")
ink.diffuse_color = (0.06, 0.05, 0.1, 1)

materials = {}
for o in bpy.data.objects:
    if o.type == 'MESH' and (o.name.startswith("PEAK_Pilot_") or o.name.startswith("Prop_")):
        for m in o.data.materials:
            if m and m.name not in materials:
                materials[m.name] = mat_info(m)
materials["M_PEAK_Ink"] = {"color": [0.06, 0.05, 0.1], "ink": True}
with open(os.path.join(OUT_DIR, "pilot_materials.json"), "w") as f:
    json.dump(materials, f, indent=1)


# 3. per pilot: ink shell, export -------------------------------------------------
def descendants(o, acc):
    for c in o.children:
        acc.append(c)
        descendants(c, acc)
    return acc


def add_outline(mesh_obj):
    """Inverted hull baked into the mesh (shape keys dropped: not used in game)."""
    if mesh_obj.data.shape_keys:
        mesh_obj.shape_key_clear()
    me = mesh_obj.data
    me.materials.append(ink)
    sol = mesh_obj.modifiers.new("Ink", 'SOLIDIFY')
    sol.thickness = OUTLINE
    sol.offset = 1.0
    sol.use_flip_normals = True
    sol.use_rim = False
    sol.material_offset = len(me.materials) - 1
    sol.use_quality_normals = True
    # solidify before the armature so the shell is skinned too
    mesh_obj.modifiers.move(mesh_obj.modifiers.find("Ink"), 0)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.modifier_apply(modifier="Ink")


acts = [a for a in bpy.data.actions if a.name in [c[0] for c in ANIMS.CLIPS]]
for rig in rigs:
    key = rig.name.replace("Rig_PEAK_", "")
    kids = descendants(rig, [])
    for o in kids:
        o.hide_set(False)
        o.hide_viewport = False
    body = next(o for o in kids if o.type == 'MESH' and o.name.startswith("PEAK_Pilot_"))
    add_outline(body)

    old_loc = rig.location.copy()
    rig.location = (0, 0, 0)
    rig.rotation_euler = (0, 0, 0)
    rig.animation_data_create()
    rig.animation_data.action = acts[0]
    if acts[0].slots:
        rig.animation_data.action_slot = acts[0].slots[0]
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    for o in kids:
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = os.path.join(OUT_DIR, f"PEAK_Pilot_{key}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True,
        object_types={'ARMATURE', 'MESH', 'EMPTY'},
        use_mesh_modifiers=True, mesh_smooth_type='FACE',
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y',
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
        path_mode='STRIP', embed_textures=False)
    rig.location = old_loc
    print("EXPORTED", path)
print("DONE")
