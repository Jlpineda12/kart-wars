# Kart Wars — item models (shells, bomb, banana). Same style as kw_guatape.py (faceted,
# flat shading, painted brush texture, inverted-hull outline). Exports to Assets/Resources/Items.
import bpy, bmesh, math, random, os
from mathutils import Vector, Matrix
exec(open("/Users/luiispineda/Kart Wars/Blender/kw_guatape.py").read(), globals())
ITEMS_OUT = PROJECT + "/Assets/Resources/Items"

def shell(name, main, light, rim):
    bm = bmesh.new()
    ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.72)
    # cut the lower half: flatten everything below z=0, squash the dome
    for v in ret["verts"]:
        if v.co.z < 0: v.co.z = 0.0
        v.co.z *= 1.05
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.001)
    plates = [Vector((0, 0, 1))] + [Vector((math.cos(a) * 0.75, math.sin(a) * 0.75, 0.55)).normalized() for a in [i * 2 * math.pi / 6 for i in range(6)]]
    for f in bm.faces:
        c = f.calc_center_median()
        if c.z < 0.02: f.material_index = 2; continue          # flat underside
        d = c.normalized()
        f.material_index = 1 if max(d.dot(p) for p in plates) > 0.95 else 0
    # rim band
    ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=18, radius1=0.78, radius2=0.76, depth=0.16)
    bmesh.ops.translate(bm, vec=(0, 0, 0.06), verts=ret["verts"])
    for f in {f for v in ret["verts"] for f in v.link_faces}: f.material_index = 2
    ob = new_obj(name, bm)
    finish(ob, [main, light, rim], outline=0.035, uv_scale=0.6)
    return ob

def bomb():
    bm = bmesh.new()
    ret = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.62)
    bmesh.ops.translate(bm, vec=(0, 0, 0.72), verts=ret["verts"])
    for f in {f for v in ret["verts"] for f in v.link_faces}: f.material_index = 0
    # eyes (front = -Y)
    for sx in (-1, 1):
        r = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.14)
        bmesh.ops.transform(bm, matrix=Matrix.Translation((sx * 0.17, -0.54, 0.86)) @ Matrix.Diagonal((0.8, 0.45, 1.25, 1)), verts=r["verts"])
        for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = 1
        r = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.06)
        bmesh.ops.transform(bm, matrix=Matrix.Translation((sx * 0.17, -0.6, 0.85)) @ Matrix.Diagonal((0.8, 0.5, 1.4, 1)), verts=r["verts"])
        for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = 2
        # feet
        r = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.2)
        bmesh.ops.transform(bm, matrix=Matrix.Translation((sx * 0.26, -0.12, 0.1)) @ Matrix.Diagonal((0.9, 1.4, 0.55, 1)), verts=r["verts"])
        for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = 3
    # fuse + spark
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.12, radius2=0.12, depth=0.12)
    bmesh.ops.translate(bm, vec=(0, 0, 1.36), verts=r["verts"])
    for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = 5
    r = bmesh.ops.create_cone(bm, cap_ends=True, segments=5, radius1=0.035, radius2=0.03, depth=0.3)
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0.03, 0, 1.55)) @ Matrix.Rotation(0.25, 4, 'Y'), verts=r["verts"])
    for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = 6
    r = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.09)
    bmesh.ops.translate(bm, vec=(0.07, 0, 1.72), verts=r["verts"])
    for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = 4
    # wind-up key at the back (+Y)
    add_box(bm, (0, 0.72, 0.75), (0.08, 0.3, 0.08), 5)
    add_box(bm, (0, 0.9, 0.75), (0.5, 0.06, 0.18), 5)
    add_box(bm, (0, 0.9, 0.75), (0.18, 0.06, 0.5), 5)
    ob = new_obj("Bomb", bm)
    finish(ob, ["GT_BombBlack", "GT_Eye", "GT_Pupil", "GT_FootOrange", "GT_Spark", "GT_Gold", "GT_WoodDark"], outline=0.03, uv_scale=0.6)
    return ob

def banana():
    bm = bmesh.new()
    segs, sides = 9, 6
    rings = []
    for i in range(segs + 1):
        t = i / segs
        a = math.radians(-70 + 140 * t)                 # arc
        cx, cz = math.sin(a) * 0.75, 0.25 + (1 - math.cos(a)) * -0.0 + math.cos(a) * 0.35
        r = 0.16 * math.sin(math.pi * min(1, 0.12 + t * 0.88)) + 0.03
        tangent = Vector((math.cos(a), 0, -math.sin(a)))
        normal = Vector((0, 1, 0))
        binorm = tangent.cross(normal)
        ring = []
        for k in range(sides):
            th = 2 * math.pi * k / sides
            off = normal * math.cos(th) * r + binorm * math.sin(th) * r
            ring.append(bm.verts.new((cx + off.x, off.y, cz + off.z)))
        rings.append(ring)
    for i in range(segs):
        for k in range(sides):
            f = bm.faces.new((rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]))
            f.material_index = 1 if i in (0, segs - 1) else 0
    for ring, rev in ((rings[0], True), (rings[-1], False)):
        f = bm.faces.new(list(reversed(ring)) if rev else ring); f.material_index = 1
    # peel petals drooping from the top end
    top = Vector((math.sin(math.radians(-70)) * 0.75, 0, 0.25 + math.cos(math.radians(-70)) * 0.35))
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.4
        d = Vector((math.cos(a), math.sin(a), 0))
        p0 = top + Vector((0, 0, 0.05))
        p1 = top + d * 0.35 + Vector((0, 0, -0.05))
        p2 = top + d * 0.45 + Vector((0, 0, -0.3))
        side = Vector((-d.y, d.x, 0)) * 0.1
        vs = [bm.verts.new(p0 - side), bm.verts.new(p0 + side), bm.verts.new(p1 + side * 1.2), bm.verts.new(p2), bm.verts.new(p1 - side * 1.2)]
        f = bm.faces.new(vs); f.material_index = 2
    ob = new_obj("Banana", bm)
    finish(ob, ["GT_Banana", "GT_BananaTip", "GT_BananaInner"], outline=0.03, uv_scale=0.5)
    # sit it on the ground
    zmin = min((ob.matrix_world @ v.co).z for v in ob.data.vertices)
    for v in ob.data.vertices: v.co.z -= zmin
    return ob

def item_kit():
    return [("Shell_Green", lambda: [shell("Shell_Green", "GT_ShellGreen", "GT_ShellGreenLight", "GT_Cream")]),
            ("Shell_Red", lambda: [shell("Shell_Red", "GT_ShellRed", "GT_ShellRedLight", "GT_Gold")]),
            ("Bomb", lambda: [bomb()]),
            ("Banana", lambda: [banana()])]

def export_items():
    global OUT
    write_palette()
    keep = OUT; OUT = ITEMS_OUT
    done = []
    try:
        for name, fn in item_kit():
            clear_scene()
            objs = fn(); bpy.context.view_layer.update()
            export(objs, name)
            done.append((name, sum(len(o.data.polygons) for o in objs)))
    finally:
        OUT = keep
    return done
