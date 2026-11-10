"""
Kart Wars - PEAK characters: build the dedicated animation file.

Run (background, the garage .blend on disk is NOT modified):
  /Applications/Blender.app/Contents/MacOS/Blender -b \
      "Blender/Karts_Colombia_Modular_Garage.blend" \
      --python "Blender/peak_anim/peak_anim_build.py"

Result: Blender/PEAK_Personajes_Animaciones.blend with
  - the 10 PEAK pilots (Rig_PEAK_XX + PEAK_Pilot_XX + props + sockets)
  - sockets re-parented to bones (Hat/Glasses/Mouth -> Head, Back -> Chest)
    so hats / backpacks follow the animation
  - reference karts (driver socket) to author the seated poses
"""
import bpy

OUT = "/Users/luiispineda/Kart Wars/Blender/PEAK_Personajes_Animaciones.blend"
KEEP_COLL = "10_Personajes_PEAK_Racing_Y_Props"
REF_KARTS = ["Kart_01_Millonarios", "Kart_03_Cafe_Yipao", "Kart_08_TransMilenio_B99"]


def tree(o, acc):
    acc.add(o)
    for c in o.children:
        tree(c, acc)
    return acc


keep = set()
for o in bpy.data.collections[KEEP_COLL].all_objects:
    if o.name.startswith("Head3D_"):
        continue  # floating face sheets of the showcase, not needed here
    if o.name.endswith(("_10_Personajes_PEAK_Racing_Y_Props",)):
        continue  # showcase camera / lights
    if o.name == "PEAK_Showcase_Stage":
        continue
    tree(o, keep)
for k in REF_KARTS:
    if k in bpy.data.objects:
        tree(bpy.data.objects[k], keep)

for o in list(bpy.data.objects):
    if o not in keep:
        bpy.data.objects.remove(o, do_unlink=True)

# fresh collections
scene = bpy.context.scene
for c in list(bpy.data.collections):
    bpy.data.collections.remove(c)
c_chars = bpy.data.collections.new("PEAK_10_Pilotos")
c_karts = bpy.data.collections.new("Ref_Karts_Asiento")
scene.collection.children.link(c_chars)
scene.collection.children.link(c_karts)
for o in keep:
    for uc in list(o.users_collection):
        uc.objects.unlink(o)
    is_kart = any(o.name.startswith(k) for k in REF_KARTS)
    (c_karts if is_kart else c_chars).objects.link(o)
    o.hide_viewport = False
    o.hide_render = False
    o.hide_set(False)

# --- sockets follow bones --------------------------------------------------
def rig_of(mesh):
    for m in mesh.modifiers:
        if m.type == 'ARMATURE' and m.object:
            return m.object


# NOTE: in background mode matrix_world of hidden objects is not evaluated,
# so every world matrix is rebuilt by hand from the parent chain.
from mathutils import Matrix


def world(o):
    if o.parent is None:
        return o.matrix_basis.copy()
    if o.parent_type == 'BONE':
        b = o.parent.data.bones[o.parent_bone]
        tail = Matrix.Translation((0, b.length, 0))
        return world(o.parent) @ b.matrix_local @ tail @ o.matrix_parent_inverse @ o.matrix_basis
    return world(o.parent) @ o.matrix_parent_inverse @ o.matrix_basis


for o in list(bpy.data.objects):
    if not (o.type == 'EMPTY' and o.name.startswith("Socket_")) or not o.parent:
        continue
    rig = rig_of(o.parent) if o.parent.type == 'MESH' else None
    if not rig:
        continue
    bone = "Chest" if o.name.startswith("Socket_Back") else "Head"
    mw = world(o)
    b = rig.data.bones[bone]
    m_tail = world(rig) @ b.matrix_local @ Matrix.Translation((0, b.length, 0))
    o.parent = rig
    o.parent_type = 'BONE'
    o.parent_bone = bone
    o.matrix_parent_inverse = m_tail.inverted()
    o.matrix_basis = mw

# meshes become children of their rig (needed to move the pilot / for FBX)
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o.name.startswith("PEAK_Pilot_"):
        rig = rig_of(o)
        if rig and o.parent != rig:
            mw = world(o)
            o.parent = rig
            o.parent_type = 'OBJECT'
            o.matrix_parent_inverse = world(rig).inverted()
            o.matrix_basis = mw

# reference karts: straight (no showroom yaw), in a row behind the pilots
for i, k in enumerate(REF_KARTS):
    if k in bpy.data.objects:
        ko = bpy.data.objects[k]
        ko.location = (-3.0 + 3.0 * i, 3.5, 0.0)
        ko.rotation_euler = (0, 0, 0)

# clear any old actions from rigs (kept in file as reference, fake user)
for o in bpy.data.objects:
    if o.type == 'ARMATURE' and o.animation_data:
        o.animation_data.action = None
        o.pose.bones.foreach_get  # noqa
        for pb in o.pose.bones:
            pb.location = (0, 0, 0)
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = (1, 0, 0, 0)
            pb.scale = (1, 1, 1)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)

bpy.ops.outliner.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)

scene.render.fps = 30
scene.frame_start = 1
scene.frame_end = 60
print("KEPT", len(bpy.data.objects), "objects")
print(sorted(o.name for o in bpy.data.objects if o.type in {'ARMATURE', 'MESH'})[:80])
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
print("SAVED", OUT)
