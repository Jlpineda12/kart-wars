# Kart Wars — the rest of the item models (Oct 30, 2026), same cel style as kw_items.py
# (faceted, flat shading, painted brush texture, inverted-hull outline): TURBO (nitro bottle),
# TRIPLE TURBO, SHIELD, STAR, EMP DRONE, BULLET, LIGHTNING, OIL CAN. Used by the HUD item slot
# (3D item turning inside the box). Run:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python "Blender/kw_items_more.py"
import bpy, bmesh, math
from mathutils import Vector, Matrix
exec(open("/Users/luiispineda/Kart Wars/Blender/kw_items.py").read(), globals())

PALETTE.update({
    "GT_TurboRed": (0.92, 0.18, 0.16), "GT_TurboBlue": (0.18, 0.46, 0.98), "GT_Flame": (1.00, 0.55, 0.10),
    "GT_ShieldBlue": (0.20, 0.55, 1.00), "GT_ShieldLight": (0.60, 0.85, 1.00),
    "GT_StarGold": (1.00, 0.80, 0.12), "GT_StarLight": (1.00, 0.95, 0.55),
    "GT_DroneDark": (0.16, 0.18, 0.24), "GT_DroneRed": (1.00, 0.18, 0.22),
    "GT_BulletBody": (0.14, 0.14, 0.18), "GT_Steel": (0.72, 0.76, 0.84),
    "GT_Bolt": (1.00, 0.88, 0.20), "GT_BoltEdge": (1.00, 0.50, 0.08),
    "GT_OilCan": (0.12, 0.30, 0.62), "GT_OilBlack": (0.06, 0.05, 0.09),
})


def faces_of(verts):
    return {f for v in verts for f in v.link_faces}


def cyl(bm, center, r, h, mi, segs=12, r2=None, axis='Z'):
    ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r if r2 is None else r2, depth=h)
    rot = Matrix.Identity(4) if axis == 'Z' else (Matrix.Rotation(math.pi / 2, 4, 'X') if axis == 'Y' else Matrix.Rotation(math.pi / 2, 4, 'Y'))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot, verts=ret["verts"])
    for f in faces_of(ret["verts"]): f.material_index = mi
    return ret["verts"]


def prism(bm, pts, z0, z1, mi, y_axis=False):
    """Extruded polygon (pts in the XZ plane facing -Y when y_axis, else XY plane)."""
    if y_axis:
        bot = [bm.verts.new((x, z0, z)) for x, z in pts]
        top = [bm.verts.new((x, z1, z)) for x, z in pts]
    else:
        bot = [bm.verts.new((x, y, z0)) for x, y in pts]
        top = [bm.verts.new((x, y, z1)) for x, y in pts]
    n = len(pts)
    fs = [bm.faces.new(list(reversed(bot))), bm.faces.new(top)]
    for i in range(n):
        j = (i + 1) % n
        fs.append(bm.faces.new((bot[i], bot[j], top[j], top[i])))
    for f in fs: f.material_index = mi
    return bot + top


def bottle(bm, x, y, scale, body_mi):
    s = scale
    cyl(bm, (x, y, 0.45 * s), 0.3 * s, 0.9 * s, body_mi)
    cyl(bm, (x, y, 0.58 * s), 0.315 * s, 0.16 * s, 2)                      # white band
    cyl(bm, (x, y, 0.97 * s), 0.3 * s, 0.14 * s, 1, r2=0.16 * s)             # shoulder
    cyl(bm, (x, y, 1.1 * s), 0.11 * s, 0.14 * s, 1)                          # valve
    add_box(bm, (x + 0.12 * s, y, 1.14 * s), (0.2 * s, 0.07 * s, 0.07 * s), 1)
    # flame decal on the front
    fl = [(-0.13, 0.12), (0.0, 0.42), (0.04, 0.22), (0.13, 0.36), (0.12, 0.12)]
    prism(bm, [(x + px * s, 0.2 * s + pz * s) for px, pz in fl], y - 0.3 * s - 0.02 * s, y - 0.3 * s + 0.03 * s, 3, y_axis=True)


def turbo():
    bm = bmesh.new()
    bottle(bm, 0, 0, 1.0, 0)
    ob = new_obj("Turbo", bm)
    finish(ob, ["GT_TurboRed", "GT_Metal", "GT_Cream", "GT_Flame"], outline=0.03, uv_scale=0.6)
    return ob


def turbo_triple():
    bm = bmesh.new()
    for i, (x, y) in enumerate(((-0.42, 0.1), (0.42, 0.1), (0.0, -0.22))):
        bottle(bm, x, y, 0.78, 0)
    ob = new_obj("TurboTriple", bm)
    finish(ob, ["GT_TurboRed", "GT_Metal", "GT_Cream", "GT_Flame"], outline=0.03, uv_scale=0.6)
    return ob


def shield():
    bm = bmesh.new()
    outer = [(-0.62, 1.25), (0.62, 1.25), (0.62, 0.6), (0.4, 0.22), (0.0, 0.0), (-0.4, 0.22), (-0.62, 0.6)]
    inner = [(x * 0.78, 0.62 + (z - 0.62) * 0.78) for x, z in outer]
    prism(bm, outer, -0.09, 0.09, 1, y_axis=True)
    prism(bm, inner, -0.13, 0.13, 0, y_axis=True)
    # star emblem
    st = []
    for k in range(10):
        a = math.pi / 2 + k * math.pi / 5
        r = 0.22 if k % 2 == 0 else 0.09
        st.append((math.cos(a) * r, 0.68 + math.sin(a) * r))
    prism(bm, st, -0.17, -0.12, 2, y_axis=True)
    ob = new_obj("Shield", bm)
    finish(ob, ["GT_ShieldBlue", "GT_Gold", "GT_Cream"], outline=0.03, uv_scale=0.6)
    return ob


def star():
    bm = bmesh.new()
    def pts(R, r):
        out = []
        for k in range(10):
            a = math.pi / 2 + k * math.pi / 5
            rr = R if k % 2 == 0 else r
            out.append((math.cos(a) * rr, 0.7 + math.sin(a) * rr))
        return out
    prism(bm, pts(0.72, 0.3), -0.14, 0.14, 0, y_axis=True)
    prism(bm, pts(0.42, 0.18), -0.2, -0.1, 1, y_axis=True)
    ob = new_obj("Star", bm)
    finish(ob, ["GT_StarGold", "GT_StarLight"], outline=0.035, uv_scale=0.6)
    return ob


def emp_drone():
    bm = bmesh.new()
    cyl(bm, (0, 0, 0.6), 0.36, 0.22, 0, segs=10)
    cyl(bm, (0, 0, 0.75), 0.24, 0.12, 0, segs=10, r2=0.14)
    lens = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.12)
    bmesh.ops.translate(bm, vec=(0, -0.33, 0.6), verts=lens["verts"])
    for f in faces_of(lens["verts"]): f.material_index = 1
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        d = Vector((math.cos(a), math.sin(a), 0))
        add_box(bm, tuple(d * 0.5 + Vector((0, 0, 0.64))), (0.46, 0.08, 0.06), 0, rot_z=a)
        cyl(bm, tuple(d * 0.78 + Vector((0, 0, 0.72))), 0.08, 0.14, 0, segs=8)
        add_box(bm, tuple(d * 0.78 + Vector((0, 0, 0.8))), (0.5, 0.06, 0.02), 2, rot_z=a + 0.6)
    cyl(bm, (0, 0, 0.3), 0.04, 0.4, 2, segs=6)                              # antenna-ish stand
    ob = new_obj("EmpDrone", bm)
    finish(ob, ["GT_DroneDark", "GT_DroneRed", "GT_Steel"], outline=0.03, uv_scale=0.6)
    for v in ob.data.vertices: v.co.z -= 0.1
    return ob


def bullet():
    bm = bmesh.new()
    cyl(bm, (0, 0, 0.55), 0.34, 0.9, 0, segs=12, axis='Y')
    nose = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.34, radius2=0.04, depth=0.5)
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0, -0.7, 0.55)) @ Matrix.Rotation(math.pi / 2, 4, 'X'), verts=nose["verts"])
    for f in faces_of(nose["verts"]): f.material_index = 1
    cyl(bm, (0, 0.45, 0.55), 0.36, 0.08, 1, segs=12, axis='Y')               # tail ring
    for k in range(4):
        a = k * math.pi / 2
        add_box(bm, (math.cos(a) * 0.38, 0.38, 0.55 + math.sin(a) * 0.38), (0.06 if k % 2 == 0 else 0.26, 0.3, 0.26 if k % 2 == 0 else 0.06), 2)
    ob = new_obj("Bullet", bm)
    finish(ob, ["GT_BulletBody", "GT_Steel", "GT_DroneRed"], outline=0.03, uv_scale=0.6)
    return ob


def lightning():
    bm = bmesh.new()
    bolt = [(-0.1, 1.45), (0.42, 1.45), (0.12, 0.9), (0.42, 0.9), (-0.26, 0.0), (-0.02, 0.66), (-0.32, 0.66)]
    prism(bm, bolt, -0.12, 0.12, 1, y_axis=True)
    inner = [(x * 0.7 + 0.02, 0.75 + (z - 0.75) * 0.75) for x, z in bolt]
    prism(bm, inner, -0.16, -0.1, 0, y_axis=True)
    ob = new_obj("Lightning", bm)
    finish(ob, ["GT_Bolt", "GT_BoltEdge"], outline=0.035, uv_scale=0.6)
    return ob


def oil_can():
    bm = bmesh.new()
    cyl(bm, (0, 0, 0.55), 0.42, 1.0, 0, segs=14)
    for z in (0.25, 0.85):
        cyl(bm, (0, 0, z), 0.445, 0.07, 1, segs=14)
    cyl(bm, (0.2, 0, 1.08), 0.08, 0.08, 1, segs=8)                           # cap
    # oil drop emblem on the front
    drop = []
    for k in range(12):
        a = -math.pi / 2 + k * 2 * math.pi / 12
        r = 0.17
        x, z = math.cos(a) * r, math.sin(a) * r * 0.9
        if math.sin(a) > 0.55: x *= 0.35
        drop.append((x, 0.55 + z + (0.12 if math.sin(a) > 0.55 else 0)))
    prism(bm, drop, -0.47, -0.4, 2, y_axis=True)
    # little spill at the base
    sp = []
    for k in range(10):
        a = k * 2 * math.pi / 10
        r = 0.62 + 0.08 * math.sin(a * 3)
        sp.append((math.cos(a) * r + 0.12, math.sin(a) * r - 0.1))
    prism(bm, sp, 0.0, 0.03, 2)
    ob = new_obj("OilCan", bm)
    finish(ob, ["GT_OilCan", "GT_Metal", "GT_OilBlack"], outline=0.03, uv_scale=0.6)
    return ob


def export_more():
    global OUT
    write_palette()
    keep = OUT; OUT = ITEMS_OUT
    done = []
    try:
        for name, fn in [("Turbo", turbo), ("TurboTriple", turbo_triple), ("Shield", shield), ("Star", star),
                         ("EmpDrone", emp_drone), ("Bullet", bullet), ("Lightning", lightning), ("OilCan", oil_can)]:
            clear_scene()
            ob = fn(); bpy.context.view_layer.update()
            export([ob], name)
            done.append((name, len(ob.data.polygons)))
    finally:
        OUT = keep
    return done


print("ITEMS", export_more())
