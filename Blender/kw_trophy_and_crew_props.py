# Kart Wars — championship trophy + pit crew props (Oct 30, 2026), same GT cel style as kw_items.py
# (faceted, flat shading, brush texture, inverted-hull outline).
#  • Trophy_Championship: the COPA COLOMBIA of the blueprint (11_blueprint_podio_y_medallas_cinematica):
#    gold cup with winged handles, Muzo emerald on the front, Muisca sun ring, black marble base with
#    a gold plaque. Pivot on the ground, front = Blender -Y (Unity +Z), ~1 m high.
#  • CrewProp_WheelGun: yellow impact wrench (nozzle towards Blender -Y), grip at the origin.
#  • CrewProp_Jack: low red trolley jack (lifting saddle towards -Y), on the ground.
#  • CrewProp_JackLever: handle 1 m long from the origin along -Y (the game stretches / aims it).
# Run:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python "Blender/kw_trophy_and_crew_props.py"
import bpy, bmesh, math
from mathutils import Vector, Matrix
exec(open("/Users/luiispineda/Kart Wars/Blender/kw_items_more.py").read().split('print("ITEMS"')[0], globals())

PALETTE.update({
    "GT_TrophyGold": (1.00, 0.76, 0.16), "GT_TrophyGoldLight": (1.00, 0.92, 0.50), "GT_TrophyGoldDark": (0.78, 0.48, 0.08),
    "GT_Marble": (0.10, 0.10, 0.13), "GT_MarbleVein": (0.30, 0.30, 0.36), "GT_Emerald": (0.10, 0.85, 0.42),
    "GT_GunYellow": (1.00, 0.78, 0.10), "GT_GunDark": (0.12, 0.12, 0.15), "GT_JackRed": (0.90, 0.16, 0.14),
})


def lathe(bm, profile, mi, segs=24, z_off=0.0):
    """Revolve a (r, z) profile around Z."""
    rings = []
    for r, z in profile:
        ring = [bm.verts.new((math.cos(2 * math.pi * k / segs) * r, math.sin(2 * math.pi * k / segs) * r, z + z_off)) for k in range(segs)]
        rings.append(ring)
    fs = []
    for a, b in zip(rings, rings[1:]):
        for k in range(segs):
            k2 = (k + 1) % segs
            fs.append(bm.faces.new((a[k], a[k2], b[k2], b[k])))
    for f in fs: f.material_index = mi
    return rings


def cap(bm, ring, mi, up=True):
    f = bm.faces.new(ring if up else list(reversed(ring)))
    f.material_index = mi


def trophy():
    bm = bmesh.new()
    G, GL, GD, MB, MV, EM = 0, 1, 2, 3, 4, 5
    # black marble base: two stepped blocks + gold trim
    add_box(bm, (0, 0, 0.09), (0.56, 0.56, 0.18), MB)
    add_box(bm, (0, 0, 0.215), (0.46, 0.46, 0.07), MV)
    add_box(bm, (0, 0, 0.268), (0.42, 0.42, 0.036), GD)
    # gold plaque on the front
    add_box(bm, (0, -0.283, 0.095), (0.3, 0.012, 0.09), G)
    add_box(bm, (0, -0.29, 0.095), (0.24, 0.006, 0.05), GL)
    # stem with knots
    r = lathe(bm, [(0.13, 0.286), (0.1, 0.33), (0.05, 0.36), (0.042, 0.42), (0.075, 0.44), (0.075, 0.47),
                   (0.04, 0.49), (0.04, 0.55), (0.065, 0.57)], G, segs=20)
    cap(bm, r[0], G, up=False)
    # cup bowl (outer) + rim + inner
    prof = [(0.065, 0.57), (0.13, 0.6), (0.2, 0.66), (0.245, 0.74), (0.265, 0.83), (0.275, 0.93), (0.3, 0.97)]
    outer = lathe(bm, prof, G, segs=28)
    inner = lathe(bm, [(0.27, 0.97), (0.245, 0.9), (0.2, 0.8), (0.0, 0.76)], GD, segs=28)
    for k in range(28):
        k2 = (k + 1) % 28
        f = bm.faces.new((outer[-1][k], inner[0][k], inner[0][k2], outer[-1][k2])); f.material_index = GL
    # Muisca sun band around the bowl
    add_torus_ring(bm, 0.255, 0.018, 0.78, GL)
    for k in range(12):
        a = 2 * math.pi * k / 12
        add_box(bm, (math.cos(a) * 0.268, math.sin(a) * 0.268, 0.82), (0.04, 0.02, 0.07), GL, rot_z=a + math.pi / 2)
    # winged handles: one scalloped wing per side sweeping up and out, a lighter inner layer in front
    wing = [(0.24, 0.72), (0.25, 0.9), (0.31, 0.99), (0.4, 1.06), (0.5, 1.1), (0.47, 1.01), (0.53, 0.98),
            (0.46, 0.91), (0.5, 0.86), (0.42, 0.81), (0.44, 0.76), (0.34, 0.74)]
    inner_w = [(0.27, 0.78), (0.28, 0.9), (0.33, 0.97), (0.41, 1.02), (0.44, 0.96), (0.4, 0.9), (0.42, 0.85), (0.34, 0.8)]
    for sx in (-1, 1):
        prism(bm, [(sx * x, z) for x, z in wing], -0.025, 0.025, G, y_axis=True)
        prism(bm, [(sx * x, z) for x, z in inner_w], -0.04, -0.02, GL, y_axis=True)
    # Muzo emerald on the front (faceted) in a gold bezel
    gem = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.075)
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0, -0.275, 0.85)) @ Matrix.Diagonal((1.0, 0.55, 1.3, 1)), verts=gem["verts"])
    for f in faces_of(gem["verts"]): f.material_index = EM
    bez = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.1)
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0, -0.255, 0.85)) @ Matrix.Diagonal((1.0, 0.3, 1.25, 1)), verts=bez["verts"])
    for f in faces_of(bez["verts"]): f.material_index = GD
    ob = new_obj("Trophy_Championship", bm)
    finish(ob, ["GT_TrophyGold", "GT_TrophyGoldLight", "GT_TrophyGoldDark", "GT_Marble", "GT_MarbleVein", "GT_Emerald"],
           outline=0.012, uv_scale=0.5)
    return ob


def add_torus_ring(bm, R, r, z, mi, seg=28, mseg=6):
    ret = bmesh.ops.create_cone(bm, cap_ends=False, segments=seg, radius1=R + r, radius2=R + r, depth=r * 2)
    bmesh.ops.translate(bm, vec=(0, 0, z), verts=ret["verts"])
    for f in faces_of(ret["verts"]): f.material_index = mi


def wheel_gun():
    bm = bmesh.new()
    # body along -Y (Unity +Z), the grip under it at the origin
    cyl(bm, (0, -0.07, 0.06), 0.045, 0.16, 0, segs=10, axis='Y')
    cyl(bm, (0, -0.165, 0.06), 0.03, 0.05, 2, segs=8, axis='Y')          # anvil
    cyl(bm, (0, -0.215, 0.06), 0.034, 0.06, 2, segs=8, axis='Y')         # socket
    cyl(bm, (0, 0.025, 0.06), 0.05, 0.03, 1, segs=10, axis='Y')          # back cap
    add_box(bm, (0, -0.005, 0.0), (0.04, 0.05, 0.11), 1)                 # grip
    add_box(bm, (0, -0.035, 0.025), (0.02, 0.02, 0.03), 2)               # trigger
    cyl(bm, (0, 0.0, -0.075), 0.016, 0.06, 1, segs=6)                    # air hose stub
    ob = new_obj("CrewProp_WheelGun", bm)
    finish(ob, ["GT_GunYellow", "GT_GunDark", "GT_Steel"], outline=0.006, uv_scale=0.3)
    return ob


def jack():
    bm = bmesh.new()
    add_box(bm, (0, 0, 0.06), (0.22, 0.5, 0.06), 0)                       # chassis
    add_box(bm, (0, -0.26, 0.1), (0.16, 0.08, 0.05), 0)                   # lifting arm
    add_box(bm, (0, -0.3, 0.14), (0.2, 0.06, 0.03), 1)                    # saddle
    for sx in (-1, 1):
        for y in (-0.18, 0.2):
            cyl(bm, (sx * 0.13, y, 0.04), 0.04, 0.035, 1, segs=8, axis='X')
    cyl(bm, (0, 0.24, 0.1), 0.035, 0.08, 2, segs=8, axis='X')             # lever pivot
    ob = new_obj("CrewProp_Jack", bm)
    finish(ob, ["GT_JackRed", "GT_GunDark", "GT_Steel"], outline=0.008, uv_scale=0.4)
    return ob


def jack_lever():
    bm = bmesh.new()
    cyl(bm, (0, -0.5, 0), 0.016, 1.0, 0, segs=8, axis='Y')
    cyl(bm, (0, -0.95, 0), 0.026, 0.1, 1, segs=8, axis='Y')               # rubber grip at the end
    add_box(bm, (0, -0.98, 0), (0.16, 0.03, 0.03), 1)                     # T bar
    ob = new_obj("CrewProp_JackLever", bm)
    finish(ob, ["GT_Steel", "GT_GunDark"], outline=0.005, uv_scale=0.4)
    return ob


def export_all():
    global OUT
    write_palette()
    keep = OUT; OUT = ITEMS_OUT
    done = []
    try:
        for name, fn in [("Trophy_Championship", trophy), ("CrewProp_WheelGun", wheel_gun),
                         ("CrewProp_Jack", jack), ("CrewProp_JackLever", jack_lever)]:
            clear_scene()
            ob = fn(); bpy.context.view_layer.update()
            export([ob], name)
            done.append((name, len(ob.data.polygons), tuple(round(x, 2) for x in ob.dimensions)))
    finally:
        OUT = keep
    return done


print("PROPS", export_all())
