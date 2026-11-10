# Kart Wars — living fauna and reefs of the Colombian circuits (Nov 4, 2026). Same GT cel style as the
# other kits (faceted, flat shading, brush texture, ink shell), but rigged: armature + baked actions
# exported to Resources/Fauna/*.fbx (Editor/FaunaKit.cs imports them as Legacy animation).
#   Fauna_Dolphin  (bufeo, pink river dolphin, Amazonas)     clip Swim
#   Fauna_Condor   (Andean condor, Ruiz / Cocora / Guatapé)  clips Soar, Flap
#   Fauna_Macaw    (guacamaya, Caño Cristales / Amazonas)    clip Flap
#   Fauna_Flamingo (La Guajira)                              clip Idle
#   Fauna_Fish     (reef fish, schools)                      clip Swim
#   Fauna_Manta    (Rosario, La Guajira)                     clip Swim
# Reefs are geometry nodes (scattered instances on a mound, realised at export):
#   Reef_Coral (branches + domes), Reef_Fan (sea fans), Reef_Macarenia (the red plant of Caño Cristales)
# Forward = +Y (Blender), pivot at the body centre (birds, fish) or on the ground (flamingo, reefs).
# Run:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python "Blender/kw_fauna.py"
import bpy, bmesh, math, os, random
from mathutils import Vector
exec(open("/Users/luiispineda/Kart Wars/Blender/kw_hazards.py").read().split('if __name__')[0].split('print("HAZARDS"')[0], globals())

FAUNA_OUT = PROJECT + "/Assets/Resources/Fauna"
PALETTE.update({
    "GT_DolphinPink": (0.96, 0.60, 0.68), "GT_DolphinBelly": (1.00, 0.84, 0.84), "GT_Eye": (0.06, 0.05, 0.08),
    "GT_CondorBlack": (0.13, 0.13, 0.17), "GT_CondorWhite": (0.94, 0.94, 0.92), "GT_CondorHead": (0.84, 0.46, 0.40),
    "GT_MacawRed": (0.92, 0.12, 0.14), "GT_MacawYellow": (1.00, 0.80, 0.10), "GT_MacawBlue": (0.10, 0.34, 0.90), "GT_Beak": (0.92, 0.88, 0.76),
    "GT_FlamingoPink": (1.00, 0.46, 0.56), "GT_FlamingoPale": (1.00, 0.72, 0.74), "GT_BeakDark": (0.12, 0.10, 0.12),
    "GT_FishOrange": (1.00, 0.50, 0.10), "GT_FishWhite": (0.98, 0.96, 0.92), "GT_FishBlue": (0.12, 0.42, 0.95),
    "GT_MantaDark": (0.14, 0.17, 0.26), "GT_MantaBelly": (0.90, 0.92, 0.94),
    "GT_CoralPink": (1.00, 0.42, 0.52), "GT_CoralOrange": (1.00, 0.56, 0.20), "GT_CoralViolet": (0.66, 0.34, 0.90), "GT_CoralYellow": (0.98, 0.84, 0.30),
    "GT_ReefRock": (0.46, 0.42, 0.40), "GT_Macarenia": (0.92, 0.10, 0.26), "GT_MacareniaDark": (0.56, 0.06, 0.22),
})


def loft(bm, rings, mi, segs=10):
    """rings = [(y, z, half width, half height)]: a body along Y, closed at both ends."""
    made = []
    for y, z, rx, rz in rings:
        made.append([bm.verts.new((math.cos(math.tau * k / segs) * rx, y, z + math.sin(math.tau * k / segs) * rz)) for k in range(segs)])
    for a, b in zip(made, made[1:]):
        for k in range(segs):
            f = bm.faces.new((a[k], a[(k + 1) % segs], b[(k + 1) % segs], b[k])); f.material_index = mi
    bm.faces.new(made[0][::-1]).material_index = mi
    bm.faces.new(made[-1]).material_index = mi
    return made


def plate(bm, pts, thick, mi):
    """A thin polygon (feather, fin): pts in order, extruded down by thick."""
    top = [bm.verts.new(p) for p in pts]
    bot = [bm.verts.new((p[0], p[1], p[2] - thick)) for p in pts]
    bm.faces.new(top).material_index = mi
    bm.faces.new(bot[::-1]).material_index = mi
    n = len(pts)
    for k in range(n):
        bm.faces.new((top[k], bot[k], bot[(k + 1) % n], top[(k + 1) % n])).material_index = mi


def ink_shell(ob, thickness, ink_index):
    """Inverted hull baked into the mesh (keeps the vertex groups, so it follows the skeleton)."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
    ret = bmesh.ops.duplicate(bm, geom=geom)
    nv = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMVert)]
    nf = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMFace)]
    bm.normal_update()
    normals = {v: v.normal.copy() for v in nv}
    for v in nv: v.co += normals[v] * thickness
    bmesh.ops.reverse_faces(bm, faces=nf)
    for f in nf: f.material_index = ink_index
    bm.to_mesh(ob.data); bm.free()


def rigged(name, bm, mats, bones, weight, ink=0.02):
    """bones = [(name, parent, head, tail)]; weight(co) -> {bone: w}."""
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])      # concave fins: Unity drops those n-gons
    ob = new_obj(name, bm)
    finish(ob, mats, outline=0.0, uv_scale=1.2)
    for b in bones: ob.vertex_groups.new(name=b[0])
    for v in ob.data.vertices:
        for bn, w in weight(v.co).items():
            ob.vertex_groups[bn].add([v.index], w, 'REPLACE')
    ob.data.materials.append(mat("GT_Outline"))
    ink_shell(ob, ink, len(mats))
    arm = bpy.data.armatures.new(name + "_Rig")
    rig = bpy.data.objects.new(name + "_Rig", arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    for bn, parent, head, tail in bones:
        eb = arm.edit_bones.new(bn); eb.head = head; eb.tail = tail
        if parent: eb.parent = arm.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    ob.parent = rig
    md = ob.modifiers.new("Rig", 'ARMATURE'); md.object = rig
    return rig, ob


def action(rig, name, frames, keys):
    """keys(bone name, t 0..1) -> Euler degrees or None; loops over `frames` frames at 30 fps."""
    act = bpy.data.actions.new(name); act.use_fake_user = True
    rig.animation_data_create(); rig.animation_data.action = act
    bpy.context.view_layer.objects.active = rig
    for f in range(0, frames + 1, 2):
        t = f / frames
        for pb in rig.pose.bones:
            e = keys(pb.name, t)
            pb.rotation_mode = 'XYZ'
            pb.rotation_euler = tuple(math.radians(a) for a in (e if e else (0, 0, 0)))
            pb.keyframe_insert("rotation_euler", frame=f + 1)
    # one NLA strip per action: the FBX exporter writes every strip as a take
    tr = rig.animation_data.nla_tracks.new(); tr.name = name
    st = tr.strips.new(name, 1, act)
    rig.animation_data.action = None
    return act


def export_rig(name, rig, ob):
    os.makedirs(FAUNA_OUT, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True); ob.select_set(True); bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=f"{FAUNA_OUT}/{name}.fbx", use_selection=True, object_types={'MESH', 'ARMATURE'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=False,
                             axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='FACE',
                             add_leaf_bones=False, path_mode='STRIP', use_armature_deform_only=False,
                             bake_anim=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
                             bake_anim_use_all_bones=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0)


def smooth(x, a, b):
    t = max(0.0, min(1.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)


# ── DOLPHIN ────────────────────────────────────────────────────
def dolphin():
    bm = bmesh.new()
    loft(bm, [(-1.28, 0.10, 0.03, 0.03), (-1.0, 0.07, 0.08, 0.09), (-0.6, 0.04, 0.2, 0.2), (-0.1, 0.0, 0.33, 0.32), (0.35, 0.0, 0.34, 0.33),
              (0.72, 0.02, 0.26, 0.25), (0.95, 0.06, 0.18, 0.17), (1.12, 0.03, 0.08, 0.07), (1.5, -0.01, 0.055, 0.045), (1.58, -0.01, 0.02, 0.02)], 0, segs=12)
    # dorsal ridge (low on the bufeo), pectorals (big), flukes
    for s in (-1, 1):
        plate(bm, [(s * 0.3, 0.42, -0.14), (s * 0.3, 0.08, -0.16), (s * 0.82, -0.12, -0.36), (s * 0.78, 0.12, -0.34)], 0.04, 0)
        plate(bm, [(s * 0.02, -1.22, 0.11), (s * 0.02, -1.34, 0.11), (s * 0.5, -1.62, 0.1), (s * 0.56, -1.44, 0.1)], 0.03, 0)
    plate(bm, [(-0.05, 0.16, 0.34), (0.05, 0.16, 0.34), (0.05, -0.42, 0.28), (0.0, -0.46, 0.44), (-0.05, -0.42, 0.28)], 0.08, 0)
    bones = [("Root", None, (0, 0, 0), (0, 0.6, 0)), ("Back", "Root", (0, 0, 0), (0, -0.6, 0.02)), ("Tail", "Back", (0, -0.6, 0.02), (0, -1.3, 0.1)),
             ("Head", "Root", (0, 0.6, 0), (0, 1.5, 0))]
    def w(co):
        y = co.y
        tail = smooth(-y, 0.5, 0.95); back = smooth(-y, -0.1, 0.4) * (1 - tail); head = smooth(y, 0.55, 0.85); root = max(0.0, 1 - tail - back - head)
        return {"Root": root, "Back": back, "Tail": tail, "Head": head}
    # paint the belly: faces below the axis
    rig, ob = rigged("Fauna_Dolphin", bm, ["GT_DolphinPink", "GT_DolphinBelly", "GT_Eye"], bones, w, ink=0.018)
    for p in ob.data.polygons:
        if p.material_index == 0 and p.center.z < -0.1 and p.center.y > -1.0: p.material_index = 1
    def swim(b, t):
        s = math.sin(t * math.tau)
        if b == "Back": return (9 * s, 0, 0)
        if b == "Tail": return (17 * math.sin(t * math.tau - 0.9), 0, 0)
        if b == "Head": return (-4 * s, 0, 0)
    action(rig, "Swim", 28, swim)
    return "Fauna_Dolphin", rig, ob


# ── BIRDS ──────────────────────────────────────────────────────
def bird(name, length, span, body_c, wing_cols, head_c, beak_c, tail_len, flap):
    """Body + head + two-part wings of feather plates. Wing plates take wing_cols in rows."""
    bm = bmesh.new()
    L = length
    loft(bm, [(-L * 0.46, 0.02, 0.03 * L, 0.03 * L), (-L * 0.3, 0.0, 0.11 * L, 0.11 * L), (0.0, 0.0, 0.17 * L, 0.17 * L), (L * 0.26, 0.03 * L, 0.13 * L, 0.13 * L),
              (L * 0.38, 0.08 * L, 0.075 * L, 0.08 * L), (L * 0.48, 0.11 * L, 0.09 * L, 0.09 * L), (L * 0.56, 0.1 * L, 0.05 * L, 0.05 * L)], 0, segs=8)
    # beak, hooked
    loft(bm, [(L * 0.55, 0.1 * L, 0.04 * L, 0.04 * L), (L * 0.63, 0.08 * L, 0.02 * L, 0.025 * L), (L * 0.66, 0.05 * L, 0.004, 0.004)], 3, segs=6)
    # tail fan
    n = 5
    for k in range(n):
        a = (k - (n - 1) / 2) * 0.16
        x0, x1 = math.sin(a) * 0.05 * L, math.sin(a) * tail_len
        y1 = -L * 0.4 - math.cos(a) * tail_len
        plate(bm, [(x0 - 0.03 * L, -L * 0.36, 0.02), (x0 + 0.03 * L, -L * 0.36, 0.02), (x1 + 0.05 * L, y1, -0.01), (x1 - 0.05 * L, y1, -0.01)], 0.01, 1)
    half = span * 0.5
    chord = span * 0.17
    for s in (-1, 1):
        for row, depth in ((1, 1.0), (2, 0.62)):
            segs = 7
            for k in range(segs):
                x0 = 0.09 * L + (half - 0.09 * L) * k / segs
                x1 = 0.09 * L + (half - 0.09 * L) * (k + 0.92) / segs
                tip = 1 - (k / segs) ** 2 * 0.55
                front = chord * 0.34 * tip if row == 2 else chord * 0.06 * tip
                back = -chord * 0.66 * tip * (1.0 if row == 1 else 0.55)
                # primaries splay at the tip
                splay = (k / segs) ** 3 * chord * 0.4
                plate(bm, [(s * x0, front + L * 0.1, 0.06 * L), (s * x1, front + L * 0.1, 0.06 * L),
                           (s * (x1 + splay * 0.4), back + L * 0.1 - splay, 0.06 * L - row * 0.004), (s * x0, back + L * 0.1, 0.06 * L - row * 0.004)], 0.012, row)
    hx = half * 0.45
    bones = [("Root", None, (0, -0.1 * L, 0), (0, 0.2 * L, 0)), ("Head", "Root", (0, 0.3 * L, 0.05 * L), (0, 0.6 * L, 0.1 * L)), ("Tail", "Root", (0, -0.3 * L, 0), (0, -0.46 * L - tail_len, 0))]
    for sd, s in (("L", -1), ("R", 1)):
        bones.append(("Wing1." + sd, "Root", (s * 0.1 * L, 0.1 * L, 0.06 * L), (s * hx, 0.1 * L, 0.06 * L)))
        bones.append(("Wing2." + sd, "Wing1." + sd, (s * hx, 0.1 * L, 0.06 * L), (s * half, 0.1 * L, 0.06 * L)))
    def w(co):
        x = abs(co.x); sd = "L" if co.x < 0 else "R"
        out = {}
        if co.z > 0.02 * L and x > 0.09 * L or x > 0.2 * L:
            k = smooth(x, hx * 0.85, hx * 1.15)
            out["Wing1." + sd] = 1 - k; out["Wing2." + sd] = k
            return out
        if co.y > 0.3 * L: return {"Head": 1.0}
        if co.y < -0.35 * L: return {"Tail": 1.0}
        return {"Root": 1.0}
    rig, ob = rigged(name, bm, [body_c, wing_cols[0], wing_cols[1], beak_c, head_c], bones, w, ink=0.012 * max(1.0, L))
    # the head takes its own colour
    for p in ob.data.polygons:
        if p.material_index == 0 and p.center.y > 0.4 * L: p.material_index = 4
    return rig, ob


def wings_keys(amp, inner, outer, freq=1):
    def k(b, t):
        s = math.sin(t * math.tau * freq); c = math.cos(t * math.tau * freq)
        if b.startswith("Wing1"):
            return (0, amp * s + inner, 0) if b.endswith("R") else (0, -amp * s - inner, 0)
        if b.startswith("Wing2"):
            a = outer * math.sin(t * math.tau * freq - 0.9)
            return (0, a, 0) if b.endswith("R") else (0, -a, 0)
        if b == "Tail": return (amp * 0.12 * c, 0, 0)
        if b == "Head": return (-amp * 0.1 * s, 0, 0)
    return k


def condor():
    rig, ob = bird("Fauna_Condor", 1.25, 3.2, "GT_CondorBlack", ("GT_CondorBlack", "GT_CondorWhite"), "GT_CondorHead", "GT_Beak", 0.34, 1)
    action(rig, "Soar", 60, wings_keys(3.5, -5, 4))
    action(rig, "Flap", 26, wings_keys(30, -6, 26))
    return "Fauna_Condor", rig, ob


def macaw():
    rig, ob = bird("Fauna_Macaw", 0.62, 1.2, "GT_MacawRed", ("GT_MacawBlue", "GT_MacawYellow"), "GT_MacawRed", "GT_Beak", 0.5, 1)
    action(rig, "Flap", 12, wings_keys(36, 0, 28))
    return "Fauna_Macaw", rig, ob


# ── FLAMINGO ───────────────────────────────────────────────────
def flamingo():
    bm = bmesh.new()
    hip = 1.0
    loft(bm, [(-0.46, hip + 0.02, 0.05, 0.04), (-0.3, hip, 0.17, 0.15), (0.0, hip, 0.21, 0.2), (0.22, hip + 0.04, 0.13, 0.13), (0.3, hip + 0.1, 0.05, 0.06)], 0, segs=8)
    # S neck: rings climbing forward
    neck = [(0.3, hip + 0.1), (0.42, hip + 0.28), (0.34, hip + 0.5), (0.26, hip + 0.7), (0.34, hip + 0.9), (0.44, hip + 0.98)]
    made = []
    for y, z in neck:
        made.append([bm.verts.new((math.cos(math.tau * k / 6) * 0.045, y + math.sin(math.tau * k / 6) * 0.045, z)) for k in range(6)])
    for a, b in zip(made, made[1:]):
        for k in range(6): bm.faces.new((a[k], a[(k + 1) % 6], b[(k + 1) % 6], b[k])).material_index = 0
    loft(bm, [(0.42, hip + 0.98, 0.05, 0.06), (0.52, hip + 0.98, 0.065, 0.07), (0.6, hip + 0.96, 0.05, 0.05)], 0, segs=6)
    loft(bm, [(0.6, hip + 0.96, 0.04, 0.04), (0.7, hip + 0.9, 0.028, 0.03), (0.74, hip + 0.82, 0.008, 0.01)], 3, segs=6)
    for s in (-1, 1):
        for x, y0, z0, y1, z1 in ((0.08, 0.02, hip - 0.1, 0.0, 0.52), (0.08, 0.0, 0.52, -0.02, 0.0)):
            xs = s * x
            add_box(bm, (xs, (y0 + y1) / 2, (z0 + z1) / 2), (0.03, 0.03, abs(z0 - z1)), 1)
        plate(bm, [(s * 0.2, 0.2, hip + 0.1), (s * 0.2, -0.3, hip + 0.1), (s * 0.24, -0.5, hip - 0.02), (s * 0.27, 0.0, hip - 0.1)], 0.03, 2)
    bones = [("Root", None, (0, 0, 0), (0, 0, 0.8)), ("Body", "Root", (0, 0, hip), (0, 0.2, hip)), ("Neck1", "Body", (0, 0.3, hip + 0.1), (0, 0.3, hip + 0.5)),
             ("Neck2", "Neck1", (0, 0.3, hip + 0.5), (0, 0.34, hip + 0.9)), ("Head", "Neck2", (0, 0.34, hip + 0.9), (0, 0.7, hip + 0.9))]
    def w(co):
        if co.z < hip - 0.2: return {"Root": 1.0}
        if co.y > 0.27 and co.z > hip + 0.05:
            if co.z > hip + 0.86: return {"Head": 1.0}
            k = smooth(co.z, hip + 0.42, hip + 0.6)
            return {"Neck1": 1 - k, "Neck2": k}
        return {"Body": 1.0}
    rig, ob = rigged("Fauna_Flamingo", bm, ["GT_FlamingoPink", "GT_FlamingoPale", "GT_MacawRed", "GT_BeakDark"], bones, w, ink=0.012)
    def idle(b, t):
        # dips the head to feed, comes back up, looks around
        dip = smooth(t, 0.15, 0.3) * (1 - smooth(t, 0.55, 0.72))
        look = math.sin(t * math.tau * 2) * (1 - dip) * 8
        if b == "Neck1": return (-62 * dip, 0, look)
        if b == "Neck2": return (-64 * dip, 0, 0)
        if b == "Head": return (-30 * dip, 0, look)
        if b == "Body": return (-10 * dip, 0, 0)
    action(rig, "Idle", 150, idle)
    return "Fauna_Flamingo", rig, ob


# ── FISH / MANTA ───────────────────────────────────────────────
def fish():
    bm = bmesh.new()
    loft(bm, [(-0.26, 0, 0.012, 0.04), (-0.12, 0, 0.05, 0.11), (0.06, 0, 0.075, 0.16), (0.2, 0, 0.06, 0.11), (0.3, -0.01, 0.022, 0.04)], 0, segs=8)
    t = 0.012
    for pts, mi in (([(-t, -0.24, 0.03), (t, -0.24, 0.03), (t, -0.44, 0.15), (-t, -0.44, 0.15)], 1), ([(-t, -0.24, -0.03), (t, -0.24, -0.03), (t, -0.44, -0.15), (-t, -0.44, -0.15)], 1),
                    ([(-t, 0.14, 0.14), (t, 0.14, 0.14), (t, -0.12, 0.09), (t, -0.14, 0.2), (-t, -0.14, 0.2)], 1)):
        v = [bm.verts.new(p) for p in pts]; bm.faces.new(v).material_index = mi
    bones = [("Root", None, (0, 0, 0), (0, 0.2, 0)), ("Tail", "Root", (0, -0.04, 0), (0, -0.4, 0))]
    def w(co):
        k = smooth(-co.y, 0.0, 0.2)
        return {"Root": 1 - k, "Tail": k}
    rig, ob = rigged("Fauna_Fish", bm, ["GT_FishOrange", "GT_FishWhite"], bones, w, ink=0.008)
    # white bands
    for p in ob.data.polygons:
        if p.material_index == 0 and (0.0 < p.center.y < 0.06 or -0.16 < p.center.y < -0.1): p.material_index = 1
    action(rig, "Swim", 12, lambda b, t: (0, 0, 26 * math.sin(t * math.tau)) if b == "Tail" else (0, 0, -7 * math.sin(t * math.tau)) if b == "Root" else None)
    return "Fauna_Fish", rig, ob


def manta():
    bm = bmesh.new()
    rows = 7; cols = 8
    grid = []
    for r in range(rows):
        y = 0.9 - 2.0 * r / (rows - 1)
        half = 2.0 * (1 - abs((y - 0.1) / 1.1) ** 1.6) + 0.12
        row = []
        for c in range(cols + 1):
            x = -half + 2 * half * c / cols
            z = 0.2 * (1 - (x / 2.1) ** 2) * (1 - abs(y) * 0.6)
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for a, b in zip(grid, grid[1:]):
        for c in range(cols): bm.faces.new((a[c], a[c + 1], b[c + 1], b[c])).material_index = 0
    under = [[bm.verts.new((v.co.x, v.co.y, v.co.z - 0.12 * (1 - abs(v.co.x) / 2.2))) for v in row] for row in grid]
    for a, b in zip(under, under[1:]):
        for c in range(cols): bm.faces.new((b[c], b[c + 1], a[c + 1], a[c])).material_index = 1
    for row_a, row_b in ((grid[0], under[0]), (under[-1], grid[-1])):
        for c in range(cols): bm.faces.new((row_b[c], row_b[c + 1], row_a[c + 1], row_a[c])).material_index = 0
    for ra, rb in zip(zip(grid, grid[1:]), zip(under, under[1:])):
        bm.faces.new((ra[0][0], ra[1][0], rb[1][0], rb[0][0])).material_index = 0
        bm.faces.new((rb[0][-1], rb[1][-1], ra[1][-1], ra[0][-1])).material_index = 0
    # head lobes + tail
    for s in (-1, 1):
        loft_y = [(0.86, 0.06, 0.05, 0.04), (1.22, 0.04, 0.03, 0.02)]
        v = loft(bm, [(y, z, a, b) for y, z, a, b in loft_y], 0, segs=6)
        for ring in v:
            for q in ring: q.co.x += s * 0.34
    loft(bm, [(-1.0, 0.04, 0.05, 0.04), (-1.8, 0.04, 0.02, 0.02), (-2.5, 0.05, 0.006, 0.006)], 0, segs=6)
    bones = [("Root", None, (0, 0, 0), (0, 0.6, 0)), ("Wing.L", "Root", (-0.45, 0, 0), (-1.2, 0, 0)), ("Tip.L", "Wing.L", (-1.2, 0, 0), (-2.1, 0, 0)),
             ("Wing.R", "Root", (0.45, 0, 0), (1.2, 0, 0)), ("Tip.R", "Wing.R", (1.2, 0, 0), (2.1, 0, 0)), ("Tail", "Root", (0, -1.0, 0), (0, -2.5, 0))]
    def w(co):
        if co.y < -1.02: return {"Tail": 1.0}
        x = abs(co.x); sd = "L" if co.x < 0 else "R"
        tip = smooth(x, 1.0, 1.45); wing = smooth(x, 0.3, 0.7) * (1 - tip)
        return {"Root": 1 - wing - tip, "Wing." + sd: wing, "Tip." + sd: tip}
    rig, ob = rigged("Fauna_Manta", bm, ["GT_MantaDark", "GT_MantaBelly"], bones, w, ink=0.02)
    def swim(b, t):
        s = math.sin(t * math.tau); o = math.sin(t * math.tau - 0.9)
        if b == "Wing.R": return (0, 20 * s, 0)
        if b == "Wing.L": return (0, -20 * s, 0)
        if b == "Tip.R": return (0, 30 * o, 0)
        if b == "Tip.L": return (0, -30 * o, 0)
        if b == "Tail": return (6 * s, 0, 0)
    action(rig, "Swim", 70, swim)
    return "Fauna_Manta", rig, ob


# ── REEFS (geometry nodes) ─────────────────────────────────────
def gn_scatter(ob, instances, density, seed, scale=(0.7, 1.3), upright=True):
    """Distribute Points on Faces -> Instance on Points (random pick, rotation, scale) -> Realize."""
    ng = bpy.data.node_groups.new("Scatter_" + ob.name, "GeometryNodeTree")
    ng.interface.new_socket("Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    ng.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    N = ng.nodes; L = ng.links
    gi = N.new("NodeGroupInput"); go = N.new("NodeGroupOutput")
    dist = N.new("GeometryNodeDistributePointsOnFaces")
    dist.inputs["Density"].default_value = density
    dist.inputs["Seed"].default_value = seed
    inst = N.new("GeometryNodeInstanceOnPoints")
    inst.inputs["Pick Instance"].default_value = True
    coll = N.new("GeometryNodeCollectionInfo")
    coll.inputs["Collection"].default_value = instances
    coll.inputs["Separate Children"].default_value = True
    coll.inputs["Reset Children"].default_value = True
    def rnd_node(kind, lo, hi, sd):
        n = N.new("FunctionNodeRandomValue"); n.data_type = kind
        sock = {'FLOAT': 'VALUE', 'INT': 'INT', 'FLOAT_VECTOR': 'VECTOR'}[kind]
        a, b = [i for i in n.inputs if i.type == sock and i.enabled and i.name in ("Min", "Max")]
        a.default_value = lo; b.default_value = hi
        n.inputs["Seed"].default_value = sd
        return n
    rs = rnd_node('FLOAT', scale[0], scale[1], seed + 1)
    ri = rnd_node('INT', 0, 1000, seed + 2)
    rr = rnd_node('FLOAT_VECTOR', (-0.2, -0.2, 0), (0.2, 0.2, math.tau), seed + 3)
    real = N.new("GeometryNodeRealizeInstances")
    join = N.new("GeometryNodeJoinGeometry")
    L.new(gi.outputs[0], dist.inputs["Mesh"])
    L.new(dist.outputs["Points"], inst.inputs["Points"])
    L.new(coll.outputs[0], inst.inputs["Instance"])
    L.new([o for o in ri.outputs if o.type == 'INT' and o.enabled][0], inst.inputs["Instance Index"])
    L.new([o for o in rs.outputs if o.type == 'VALUE' and o.enabled][0], inst.inputs["Scale"])
    L.new([o for o in rr.outputs if o.type == 'VECTOR' and o.enabled][0], inst.inputs["Rotation"])
    L.new(inst.outputs[0], real.inputs[0])
    L.new(gi.outputs[0], join.inputs[0]); L.new(real.outputs[0], join.inputs[0])
    L.new(join.outputs[0], go.inputs[0])
    md = ob.modifiers.new("Scatter", 'NODES'); md.node_group = ng
    return md


def branch(name, mi, seed, h, r, kids):
    bm = bmesh.new(); rnd = random.Random(seed)
    def limb(p, d, length, rad, depth):
        q = p + d * length
        ax = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=5, radius1=rad, radius2=rad * 0.68, depth=length, matrix=Matrix.Translation(p + d * length * 0.5) @ ax)
        for v in ret["verts"]:
            for f in v.link_faces: f.material_index = mi
        if depth > 0:
            for _ in range(kids):
                nd = (d + Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.1, 0.6))) * 0.8).normalized()
                limb(q, nd, length * 0.68, rad * 0.68, depth - 1)
    limb(Vector((0, 0, -0.1)), Vector((0, 0, 1)), h * 0.45, r, 3)
    return new_obj(name, bm)


def dome(name, mi, seed, r):
    bm = bmesh.new()
    rock_blob(bm, r, mi, seed, squash=0.62, noise=0.07, subdiv=2)
    return new_obj(name, bm)


def fan(name, mi, seed, h):
    bm = bmesh.new(); rnd = random.Random(seed)
    for k in range(9):
        a = (k - 4) * 0.28
        p = [(math.sin(a) * h * 0.1, 0, 0), (math.sin(a) * h * 0.52 + rnd.uniform(-.05, .05) * h, 0, math.cos(a) * h * 0.92),
             (math.sin(a + 0.16) * h * 0.52, 0, math.cos(a) * h), (math.sin(a) * h * 0.1 + 0.03, 0, 0)]
        q = [bm.verts.new(c) for c in p]
        bm.faces.new(q).material_index = mi
    return new_obj(name, bm)


def frond(name, mi, seed, h):
    """Macarenia clavigera: a soft red frond with leaflets."""
    bm = bmesh.new(); rnd = random.Random(seed)
    bend = rnd.uniform(0.2, 0.5)
    for k in range(9):
        t = k / 8
        y = bend * h * t * t
        z = h * t
        for s in (-1, 1):
            w = 0.1 * h * (1 - t * 0.7)
            q = [bm.verts.new(c) for c in ((0, y, z), (s * w * 0.4, y + 0.02, z + 0.03 * h), (s * w, y + 0.02, z + 0.09 * h), (s * w * 0.5, y, z - 0.01 * h))]
            bm.faces.new(q).material_index = mi
    return new_obj(name, bm)


def reef(name, parts, base_r, density, base_mi, seed, mats, height=0.5):
    """A rock mound dressed by the Scatter node group; parts = [mesh objects] in their own collection."""
    coll = bpy.data.collections.new(name + "_parts")
    bpy.context.scene.collection.children.link(coll)
    for p in parts:
        bpy.context.scene.collection.objects.unlink(p)
        coll.objects.link(p)
        p.data.materials.clear()
        for m in mats: p.data.materials.append(mat(m))
    coll.hide_viewport = False
    bm = bmesh.new()
    rnd = random.Random(seed)
    ret = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=base_r)
    for v in ret["verts"]:
        k = 1 + rnd.uniform(-0.07, 0.07)
        v.co = Vector((v.co.x * k, v.co.y * k, max(-0.2, v.co.z * height * k)))
    for f in bm.faces: f.material_index = base_mi
    ob = new_obj(name, bm)
    for m in mats: ob.data.materials.append(mat(m))
    gn_scatter(ob, coll, density, seed)
    return ob, coll


def export_reef(ob, coll, name):
    """Applies the nodes, shades flat, adds the ink shell and writes the static FBX."""
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier="Scatter")
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        f.smooth = False
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            p = l.vert.co
            a, b = ((p.y, p.z) if ax == 0 else (p.x, p.z) if ax == 1 else (p.x, p.y))
            l[uv].uv = (a / 2.0, b / 2.0)
    bm.to_mesh(ob.data); bm.free()
    bpy.data.collections.remove(coll)
    global OUT
    keep = OUT; OUT = FAUNA_OUT
    try: export([ob], name)
    finally: OUT = keep
    return len(ob.data.polygons), tuple(round(d, 2) for d in ob.dimensions)


def build_reefs():
    report = []
    for name, build in (
        ("Reef_Coral", lambda: reef("Reef_Coral", [branch("c1", 0, 3, 1.7, 0.1, 2), branch("c2", 1, 7, 1.3, 0.09, 2), dome("c3", 2, 4, 0.7), dome("c4", 3, 5, 0.5), branch("c5", 2, 9, 1.0, 0.08, 3)],
                                    3.2, 1.1, 4, 11, ["GT_CoralPink", "GT_CoralOrange", "GT_CoralViolet", "GT_CoralYellow", "GT_ReefRock"])),
        ("Reef_Fan", lambda: reef("Reef_Fan", [fan("f1", 2, 1, 2.0), fan("f2", 0, 2, 1.6), fan("f3", 3, 3, 1.3), dome("f4", 1, 6, 0.5)],
                                  2.6, 0.9, 4, 21, ["GT_CoralPink", "GT_CoralOrange", "GT_CoralViolet", "GT_CoralYellow", "GT_ReefRock"])),
        ("Reef_Macarenia", lambda: reef("Reef_Macarenia", [frond("m1", 0, 1, 1.1), frond("m2", 0, 2, 0.9), frond("m3", 1, 3, 0.8), frond("m4", 0, 4, 1.3)],
                                        3.4, 7.0, 2, 31, ["GT_Macarenia", "GT_MacareniaDark", "GT_ReefRock"], height=0.16)),
    ):
        clear_scene()
        for c in list(bpy.data.collections): bpy.data.collections.remove(c)
        ob, coll = build()
        bpy.context.view_layer.update()
        report.append((name,) + export_reef(ob, coll, name))
    return report


def export_fauna():
    write_palette()
    done = []
    for fn in (dolphin, condor, macaw, flamingo, fish, manta):
        clear_scene()
        for a in list(bpy.data.actions): bpy.data.actions.remove(a)
        name, rig, ob = fn()
        bpy.context.view_layer.update()
        export_rig(name, rig, ob)
        done.append((name, len(ob.data.polygons), tuple(round(x, 2) for x in ob.dimensions)))
    return done


print("FAUNA", export_fauna(), flush=True)
print("REEFS", build_reefs(), flush=True)


# ── WATERFALL ──────────────────────────────────────────────────
# Cascada = a faceted rock face (bmesh + noise) + a sheet of water with its own UVs (v runs down the
# fall); the game gives the sheet the scrolling KartWars/Waterfall shader. Front faces -Y (Blender).
PALETTE.update({"GT_CliffRock": (0.50, 0.44, 0.42), "GT_CliffDark": (0.32, 0.29, 0.31), "GT_CliffMoss": (0.34, 0.58, 0.26)})

def build_waterfall():
    from mathutils import noise as mnoise
    clear_scene()
    W, H, NX, NZ = 54.0, 28.0, 26, 15
    def surf(x, z):
        """The rock: a shallow bowl around the fall, ledges from stepped noise."""
        bowl = (x / (W * 0.5)) ** 2 * 11.0
        ledge = round(mnoise.noise(Vector((x * 0.09, 3.1, z * 0.16))) * 3.0) * 1.1
        rough = mnoise.noise(Vector((x * 0.25, z * 0.25, 7.3))) * 1.4
        return -bowl + ledge + rough
    bm = bmesh.new()
    grid = []
    for k in range(NZ + 1):
        z = H * k / NZ
        row = []
        for i in range(NX + 1):
            x = -W * 0.5 + W * i / NX
            top = 1.0 - abs(x / (W * 0.5)) ** 2 * 0.42
            row.append(bm.verts.new((x, -surf(x, z) + 14.0 * (k == NZ), z * top + (mnoise.noise(Vector((x * 0.1, 9.0, 0.0))) * 2.5 if k == NZ else 0.0))))
        grid.append(row)
    for a, b in zip(grid, grid[1:]):
        for i in range(NX):
            bm.faces.new((a[i], a[i + 1], b[i + 1], b[i])).material_index = 0
    bm.normal_update()
    for f in bm.faces:
        h = f.calc_center_median().z
        f.material_index = 2 if h > H * 0.8 else (1 if (hash((round(h / 4), round(f.calc_center_median().x / 8))) % 5 == 0) else 0)
    rock = new_obj("Cascada", bm)
    finish(rock, ["GT_CliffRock", "GT_CliffDark", "GT_CliffMoss"], outline=0.08, uv_scale=6.0)
    # water sheets: lip -> fall -> foot, a little proud of the rock
    me = bpy.data.meshes.new("Cascada_Water")
    verts, faces, uvs = [], [], []
    sheets = ((0.0, 8.5), (-13.0, 3.2), (11.5, 2.4))
    for cx, half in sheets:
        base = len(verts)
        NU, NV = 8, 18
        for v in range(NV + 1):
            t = v / NV
            z = H * (0.94 - t * 1.0)
            for u in range(NU + 1):
                s = u / NU
                x = cx + (s - 0.5) * 2 * half * (1.0 + t * 0.3)
                verts.append((x, -surf(x, max(z, 0.0)) - 0.5 - t * 1.6, z))
                uvs.append((s, t))
        for v in range(NV):
            for u in range(NU):
                a = base + v * (NU + 1) + u
                faces.append((a, a + 1, a + NU + 2, a + NU + 1))
    me.from_pydata(verts, [], faces)
    uvl = me.uv_layers.new(name="UVMap")
    for lp in me.loops: uvl.data[lp.index].uv = uvs[lp.vertex_index]
    me.materials.append(mat("GT_VentWater"))
    wob = bpy.data.objects.new("Cascada_Water", me)
    bpy.context.scene.collection.objects.link(wob)
    bpy.context.view_layer.update()
    global OUT
    keep = OUT; OUT = FAUNA_OUT
    try: export([rock, wob], "Scene_Cascada")
    finally: OUT = keep
    return tuple(round(d, 1) for d in rock.dimensions)

print("CASCADA", build_waterfall(), flush=True)
write_palette()
