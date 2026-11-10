"""
Kart Wars - PEAK PIT CREW (Oct 30, 2026): the same PEAK characters in MECHANIC clothes, so the
crew never looks like the drivers: work shirt (white, the game tints it with the team colour),
dark work trousers, hi-vis reflective stripes + chest band, tool belt with pouches, radio
headset with a mic boom; hats / backpacks removed. Same rig and clips as the pilots
(CrewReady / CrewWork / CrewJack / Cheer ...).

Run (background; the source .blend is not modified):
  /Applications/Blender.app/Contents/MacOS/Blender -b \
      "Blender/PEAK_Personajes_Animaciones.blend" \
      --python "Blender/peak_kart/peak_kart_crew.py"

Result: Assets/Resources/Pilots/PEAK_Crew_XX.fbx (+ crew materials merged into
pilot_materials.json) and Blender/PEAK_PitCrew.blend.
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = "/Users/luiispineda/Kart Wars/Blender/peak_kart"
sys.path.insert(0, HERE)
import peak_kart_suits as SUITS  # noqa: E402
import peak_kart_anims as ANIMS  # noqa: E402

PROJECT = "/Users/luiispineda/Kart Wars"
OUT_DIR = PROJECT + "/Assets/Resources/Pilots"
OUTLINE = 0.0065

CREW = {   # material -> linear colour
    "M_PEAK_CrewTop": (0.92, 0.92, 0.94),
    "M_PEAK_CrewPants": (0.06, 0.065, 0.08),
    "M_PEAK_HiVis": (0.75, 1.0, 0.08),
    "M_PEAK_ToolBelt": (0.2, 0.09, 0.035),
    "M_PEAK_Headset": (0.02, 0.02, 0.025),
}


def crew_material(name, template):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = template.copy()
    m.name = name
    SUITS._set_rgb(m, CREW[name])
    return m


def crew_restyle(o):
    me = o.data
    names = [m.name for m in me.materials]
    slot = {n.split("_")[2].replace("CheckerWhite", "Checker"): i for i, n in enumerate(names)}       # Skin Suit Accent Dark Checker Flag Patch
    suit = me.materials[slot["Suit"]]
    mats = list(me.materials)
    for n in CREW:
        mats.append(crew_material(n, suit))
    I = {m.name: i for i, m in enumerate(mats)}

    bm = bmesh.new()
    bm.from_mesh(me)
    body_verts = [v for v in bm.verts]
    for f in bm.faces:
        c = f.calc_center_median()
        mi = f.material_index
        if mi == slot["Suit"]:
            f.material_index = I["M_PEAK_CrewTop"] if c.z >= 0.3 else I["M_PEAK_CrewPants"]
        elif mi == slot["Accent"]:
            f.material_index = I["M_PEAK_HiVis"]
        elif mi == slot["Checker"]:
            f.material_index = I["M_PEAK_ToolBelt"]

    B = SUITS.Builder(bm, body_verts)
    tree = BVHTree.FromBMesh(bm)

    def ring(z0, z1, mat, seg=28, cy=-0.007):
        grid = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            d = Vector((math.cos(a), math.sin(a), 0.0))
            col = []
            for z in (z0, z1):
                o_ = Vector((0.0, cy, z))
                hit = tree.ray_cast(o_, d, 0.4)
                r = (hit[0] - o_).length if hit[0] else 0.18
                col.append(B.vert(o_ + d * (r + 0.006)))
            grid.append(col)
        for i in range(seg):
            j = (i + 1) % seg
            B.quad([grid[i][0], grid[j][0], grid[j][1], grid[i][1]], [(0, 0), (1, 0), (1, 1), (0, 1)], mat)

    # hi-vis chest band
    ring(0.405, 0.43, I["M_PEAK_HiVis"])
    # tool pouches on the hips
    for sx in (-1, 1):
        o_ = Vector((0.0, 0.01, 0.27))
        hit = tree.ray_cast(o_, Vector((sx, 0.0, 0.0)), 0.4)
        p = hit[0] if hit[0] else Vector((sx * 0.16, 0.01, 0.27))
        B.plate(p, Vector((sx, 0, 0)), Vector((0, 0, 1)), 0.08, 0.07, 0.035, I["M_PEAK_ToolBelt"])
    # radio headset: ear cups, band over the head, mic boom
    head_c, rx = Vector((0.0, 0.0, 0.745)), 0.232
    for sx in (-1, 1):
        n = Vector((sx, 0, 0))
        B.plate(head_c + n * (rx - 0.004), n, Vector((0, 0, 1)), 0.11, 0.13, 0.045, I["M_PEAK_Headset"])
    steps = 14
    prev = None
    for k in range(steps + 1):
        a = math.pi * k / steps
        p = head_c + Vector((-math.cos(a) * (rx + 0.02), 0.0, math.sin(a) * (0.225 + 0.02)))
        if prev is not None:
            mid = (p + prev) * 0.5
            nrm = (mid - head_c).normalized()
            B.plate(mid, nrm, Vector((0, 1, 0)), (p - prev).length + 0.004, 0.035, 0.012, I["M_PEAK_Headset"])
        prev = p
    mic_start = head_c + Vector((rx + 0.02, -0.03, -0.03))
    for k in range(4):
        q = mic_start + Vector((-0.03 * k, -0.045 * k, -0.02 * k))
        B.plate(q, Vector((0.6, -0.8, 0.0)), Vector((0, 0, 1)), 0.03, 0.02, 0.02, I["M_PEAK_Headset"])

    me.materials.clear()
    for m in mats:
        me.materials.append(m)
    bm.to_mesh(me)
    bm.free()
    me.update()


# ---------------------------------------------------------------------------
SUITS.restyle_all()
rigs = sorted([o for o in bpy.data.objects if o.type == 'ARMATURE' and o.name.startswith("Rig_PEAK_")], key=lambda o: o.name)
ANIMS.build(rigs[0])
for k in [o for o in bpy.data.objects if o.name.startswith("Kart_")]:
    k.hide_set(True)
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o.name.startswith("PEAK_Pilot_"):
        crew_restyle(o)
bpy.ops.wm.save_as_mainfile(filepath=PROJECT + "/Blender/PEAK_PitCrew.blend", compress=True)

# materials sidecar: merge the crew colours into the pilots' file
js = os.path.join(OUT_DIR, "pilot_materials.json")
data = json.load(open(js)) if os.path.exists(js) else {}
for n, c in CREW.items():
    data[n] = {"color": [round(x, 4) for x in c]}
json.dump(data, open(js, "w"), indent=1)

ink = bpy.data.materials.get("M_PEAK_Ink") or bpy.data.materials.new("M_PEAK_Ink")


def descendants(o, acc):
    for c in o.children:
        acc.append(c)
        descendants(c, acc)
    return acc


acts = [a for a in bpy.data.actions if a.name in [c[0] for c in ANIMS.CLIPS]]
for rig in rigs:
    key = rig.name.replace("Rig_PEAK_", "")
    kids = descendants(rig, [])
    body = next(o for o in kids if o.type == 'MESH' and o.name.startswith("PEAK_Pilot_"))
    for o in kids:
        o.hide_set(False)
    if body.data.shape_keys:
        body.shape_key_clear()
    body.data.materials.append(ink)
    sol = body.modifiers.new("Ink", 'SOLIDIFY')
    sol.thickness = OUTLINE; sol.offset = 1.0; sol.use_flip_normals = True; sol.use_rim = False
    sol.material_offset = len(body.data.materials) - 1
    body.modifiers.move(body.modifiers.find("Ink"), 0)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.modifier_apply(modifier="Ink")
    old = rig.location.copy()
    rig.location = (0, 0, 0)
    rig.animation_data_create()
    rig.animation_data.action = acts[0]
    if acts[0].slots:
        rig.animation_data.action_slot = acts[0].slots[0]
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    body.select_set(True)           # no hats / backpacks / sockets on the crew
    bpy.context.view_layer.objects.active = rig
    path = os.path.join(OUT_DIR, f"PEAK_Crew_{key}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=True, mesh_smooth_type='FACE',
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
        path_mode='STRIP', embed_textures=False)
    rig.location = old
    print("EXPORTED", path)
print("DONE")
