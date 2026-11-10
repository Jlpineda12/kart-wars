# Kart Wars — Guatapé scenery kit (Blender 5.x, run inside Blender or through the MCP).
# Style: Cairn / hand-painted — faceted low-poly, flat shading, painted brush texture
# (Assets/Resources/Guatape/KW_Brush.png) multiplied by a flat palette colour, and an
# inverted-hull outline (Solidify, flipped normals, GT_Outline material).
# Every asset is built at the world origin, pivot on the ground, facade facing -Y,
# and exported as FBX to Assets/Resources/Guatape/<name>.fbx (1 unit = 1 m).
import bpy, bmesh, math, random, os, json
from mathutils import Vector, Matrix, noise

PROJECT = "/Users/luiispineda/Kart Wars"
OUT = PROJECT + "/Assets/Resources/Guatape"
BRUSH = OUT + "/KW_Brush.png"

# sRGB palette (Unity reads the same values from palette.json)
PALETTE = {
    "GT_Rock":       (0.30, 0.31, 0.36), "GT_RockLight": (0.50, 0.50, 0.54), "GT_RockWarm": (0.62, 0.52, 0.44),
    "GT_Moss":       (0.38, 0.58, 0.22), "GT_MossDark": (0.22, 0.40, 0.16),
    "GT_Wood":       (0.62, 0.40, 0.22), "GT_WoodDark": (0.36, 0.22, 0.13),
    "GT_Roof":       (0.80, 0.34, 0.18), "GT_RoofDark": (0.58, 0.22, 0.13),
    "GT_WallWhite":  (0.96, 0.94, 0.88), "GT_WallYellow": (0.99, 0.80, 0.32), "GT_WallGreen": (0.50, 0.80, 0.52),
    "GT_WallBlue":   (0.42, 0.64, 0.92), "GT_WallOrange": (0.99, 0.58, 0.32), "GT_WallPink": (0.96, 0.55, 0.65),
    "GT_WallTeal":   (0.30, 0.76, 0.74),
    "GT_ZRed":       (0.86, 0.20, 0.22), "GT_ZBlue": (0.16, 0.36, 0.86), "GT_ZYellow": (1.00, 0.84, 0.20),
    "GT_ZGreen":     (0.16, 0.60, 0.32), "GT_ZPurple": (0.56, 0.30, 0.82),
    "GT_Window":     (0.13, 0.17, 0.27), "GT_Stone": (0.78, 0.75, 0.68),
    "GT_Leaf":       (0.24, 0.52, 0.20), "GT_LeafLight": (0.46, 0.70, 0.26), "GT_LeafDark": (0.15, 0.36, 0.17),
    "GT_Trunk":      (0.42, 0.28, 0.18), "GT_Sand": (0.86, 0.76, 0.56), "GT_Grass": (0.44, 0.66, 0.28),
    "GT_Metal":      (0.55, 0.57, 0.62),
    # items
    "GT_ShellGreen": (0.16, 0.74, 0.28), "GT_ShellGreenLight": (0.56, 0.95, 0.46),
    "GT_ShellRed":   (0.90, 0.14, 0.14), "GT_ShellRedLight": (1.00, 0.52, 0.40),
    "GT_Cream":      (1.00, 0.95, 0.80), "GT_Gold": (1.00, 0.76, 0.18),
    "GT_BombBlack":  (0.13, 0.13, 0.20), "GT_Eye": (1.00, 1.00, 1.00), "GT_Pupil": (0.05, 0.05, 0.07),
    "GT_FootOrange": (1.00, 0.55, 0.12), "GT_Spark": (1.00, 0.92, 0.35),
    "GT_Banana":     (1.00, 0.86, 0.18), "GT_BananaTip": (0.42, 0.27, 0.12), "GT_BananaInner": (1.00, 0.97, 0.75),
    "GT_Outline":    (0.10, 0.07, 0.11),
}

def lin(c): return tuple(pow(v, 2.2) for v in c)

# ── Materials ─────────────────────────────────────────────────
def brush_image():
    im = bpy.data.images.get("KW_Brush")
    if im is None: im = bpy.data.images.load(BRUSH)
    return im

def mat(name):
    m = bpy.data.materials.get(name)
    if m is not None: return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    col = lin(PALETTE[name]) + (1.0,)
    bsdf.inputs["Roughness"].default_value = 0.92
    m.diffuse_color = col
    if name == "GT_Outline":
        bsdf.inputs["Base Color"].default_value = col
        m.use_backface_culling = True
        return m
    tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = brush_image()
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
    mix.inputs["Factor"].default_value = 1.0
    mix.inputs[7].default_value = col                       # B (colour)
    nt.links.new(tex.outputs["Color"], mix.inputs[6])       # A (brush)
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    return m

# ── Mesh helpers ──────────────────────────────────────────────
def new_obj(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob

def add_box(bm, center, size, mi, rot_z=0.0):
    """Axis box (size x, y, z) at center (bottom-centre if size given as such), material index mi."""
    ret = bmesh.ops.create_cube(bm, size=1.0)
    verts = ret["verts"]
    m = Matrix.Translation(Vector(center)) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Diagonal(Vector(size + (1,)))
    bmesh.ops.transform(bm, matrix=m, verts=verts)
    for f in {f for v in verts for f in v.link_faces}: f.material_index = mi
    return verts

def add_prism_roof(bm, cx, cy, z0, w, d, h, mi, overhang=0.5):
    """Gable roof along X (ridge parallel to X)."""
    hw, hd = w/2 + overhang, d/2 + overhang
    v = [bm.verts.new(p) for p in [(cx-hw, cy-hd, z0), (cx+hw, cy-hd, z0), (cx+hw, cy+hd, z0), (cx-hw, cy+hd, z0),
                                     (cx-hw, cy, z0+h), (cx+hw, cy, z0+h)]]
    faces = [(0, 1, 5, 4), (2, 3, 4, 5), (0, 4, 3), (1, 2, 5), (0, 3, 2, 1)]
    for fi in faces:
        f = bm.faces.new([v[i] for i in fi]); f.material_index = mi
    return v

def finish(ob, materials, outline=0.0, uv_scale=3.0):
    """Assign materials, flat shading, world box-mapped UVs, optional inverted-hull outline."""
    for m in materials: ob.data.materials.append(mat(m))
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        f.smooth = False
        n = f.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            p = l.vert.co
            a, b = ((p.y, p.z) if ax == 0 else (p.x, p.z) if ax == 1 else (p.x, p.y))
            l[uv].uv = (a / uv_scale, b / uv_scale)
    bm.to_mesh(ob.data); bm.free()
    if outline > 0:
        ob.data.materials.append(mat("GT_Outline"))
        mod = ob.modifiers.new("Outline", 'SOLIDIFY')
        mod.thickness = outline; mod.offset = 1.0
        mod.use_flip_normals = True; mod.use_rim = False
        mod.material_offset = len(materials)
        mod.use_quality_normals = True
    return ob

def export(objs, name):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=f"{OUT}/{name}.fbx", use_selection=True, object_types={'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='FACE',
                             add_leaf_bones=False, path_mode='STRIP', use_custom_props=False)

def write_palette():
    with open(OUT + "/palette.json", "w") as f:
        json.dump({k: list(v) for k, v in PALETTE.items()}, f, indent=1)

def collection(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name); bpy.context.scene.collection.children.link(c)
    return c

def move_to(ob, coll):
    for c in list(ob.users_collection): c.objects.unlink(ob)
    coll.objects.link(ob)

# ══════════════════════════════════════════════════════════════
#  EL PEÑOL — granite monolith with the zig-zag stair in its crack
# ══════════════════════════════════════════════════════════════
def build_penol(H=95.0, R=40.0, seg=36, rings=14, seed=3):
    rnd = random.Random(seed)
    stair_ang = math.radians(-100)          # the big crack that holds the stair (faces -Y, a bit -X)
    cracks = [(rnd.uniform(0, 2*math.pi), rnd.uniform(0.04, 0.09), rnd.uniform(0.04, 0.07)) for _ in range(6)]
    cracks.append((stair_ang, 0.15, 0.10))
    lean = Vector((rnd.uniform(-0.06, 0.06), rnd.uniform(-0.06, 0.06)))
    def profile(t):                          # egg: steep sides, rounded dome on top
        return R * max(0.0, 1.0 - t ** 2.3) ** 0.5 * (1.0 + 0.14 * (1 - t))
    def radius(theta, t):
        r = profile(t)
        for (a, depth, width) in cracks:
            d = math.atan2(math.sin(theta - a), math.cos(theta - a))
            r *= 1.0 - depth * math.exp(-(d / width) ** 2) * min(1.0, (1 - t) * 3.0)
        # vertical ridges: noise mostly around the rock, barely with height
        r *= 1.0 + 0.055 * noise.noise(Vector((math.cos(theta) * 3.5, math.sin(theta) * 3.5, t * 0.8)))
        return r
    def ring_t(k): return 1.0 - (1.0 - k / rings) ** 1.35       # denser rings near the dome
    bm = bmesh.new()
    grid = []
    for k in range(rings):
        t = ring_t(k); z = H * t
        row = []
        for s in range(seg):
            th = 2 * math.pi * s / seg
            r = radius(th, t)
            off = lean * z
            row.append(bm.verts.new((math.cos(th) * r + off.x, math.sin(th) * r + off.y, z + (rnd.uniform(-0.4, 0.4) if k else -2.0))))
        grid.append(row)
    top = bm.verts.new((lean.x * H, lean.y * H, H))
    for k in range(rings - 1):
        a, b = grid[k], grid[k + 1]
        for s in range(seg):
            s1 = (s + 1) % seg
            bm.faces.new((a[s], a[s1], b[s1])); bm.faces.new((a[s], b[s1], b[s]))
    for s in range(seg):
        bm.faces.new((grid[-1][s], grid[-1][(s + 1) % seg], top))
    bm.faces.new(list(reversed(grid[0])))
    bm.normal_update()
    streaks = {s for s in range(seg) if rnd.random() < 0.22}
    for f in bm.faces:
        c = f.calc_center_median(); t = c.z / H
        th = math.atan2(c.y, c.x); s = int(((th % (2 * math.pi)) / (2 * math.pi)) * seg) % seg
        if f.normal.z > 0.62: f.material_index = 2
        elif t > 0.75 and rnd.random() < 0.25: f.material_index = 2
        elif t < 0.12 and rnd.random() < 0.35: f.material_index = 3
        elif s in streaks: f.material_index = 1
        else: f.material_index = 0
    rock = new_obj("Penol", bm)
    finish(rock, ["GT_Rock", "GT_RockLight", "GT_Moss", "GT_MossDark"], outline=0.45, uv_scale=7.0)

    # The staircase: zig-zag flights on white masonry, inside the crack
    bm = bmesh.new()
    z = 1.0; side = 1
    rise, L = 7.0, 13.0
    pitch = math.atan2(rise, L)
    while z < H * 0.93 - rise:
        t = (z + rise / 2) / H
        th = stair_ang
        r = radius(th, t) + 1.4
        off = lean * (z + rise / 2)
        cx, cy = math.cos(th) * r + off.x, math.sin(th) * r + off.y
        tangent = Vector((-math.sin(th), math.cos(th), 0)) * side
        out = Vector((math.cos(th), math.sin(th), 0))
        ang_z = math.atan2(tangent.y, tangent.x)
        centre = Vector((cx, cy, z + rise / 2))
        for (dz, size, mi, push) in ((0.0, (L, 3.0, 0.45), 0, 0.0), (-2.2, (L, 2.4, 4.0), 1, -0.5), (0.9, (L, 0.25, 1.4), 1, 1.4)):
            c = centre + Vector((0, 0, dz)) + out * push
            verts = add_box(bm, c, size, mi, ang_z)
            for v in verts:
                along = (v.co - c).dot(tangent)
                v.co.z += along * math.tan(pitch)
        land = centre + tangent * (L / 2 + 1.5)
        add_box(bm, (land.x, land.y, land.z + rise / 2 - 2.5), (3.4, 3.4, 5.4), 1, ang_z)
        z += rise; side = -side
    stair = new_obj("Penol_Stairs", bm)
    finish(stair, ["GT_Wood", "GT_WallWhite"], outline=0.08, uv_scale=2.0)

    # Mirador on the summit
    bm = bmesh.new()
    tx, ty = lean.x * H, lean.y * H
    add_box(bm, (tx, ty, H + 2.0), (7, 7, 6), 0)
    add_box(bm, (tx, ty, H + 6.0), (5, 5, 3), 0)
    v = add_prism_roof(bm, 0, 0, 0, 5, 5, 2.4, 1, overhang=0.6)
    bmesh.ops.translate(bm, vec=(tx, ty, H + 7.5), verts=v)
    add_box(bm, (tx, ty - 3.55, H + 2.5), (2.4, 0.2, 1.4), 2)
    add_box(bm, (tx, ty - 2.55, H + 6.2), (3.0, 0.2, 1.2), 2)
    top = new_obj("Penol_Mirador", bm)
    finish(top, ["GT_WallWhite", "GT_Roof", "GT_Window"], outline=0.08, uv_scale=2.0)
    return [rock, stair, top]

# ══════════════════════════════════════════════════════════════
#  Colonial houses with zócalos (Guatapé)
# ══════════════════════════════════════════════════════════════
WALLS = ["GT_WallWhite", "GT_WallYellow", "GT_WallGreen", "GT_WallBlue", "GT_WallOrange", "GT_WallPink", "GT_WallTeal"]
ZOC = ["GT_ZRed", "GT_ZBlue", "GT_ZYellow", "GT_ZGreen", "GT_ZPurple"]

def build_house(name, wall, zoc, frame, w=8.0, d=8.0, floors=2, seed=0, balcony=True):
    rnd = random.Random(seed)
    mats = [wall, zoc, frame, "GT_Window", "GT_Roof", "GT_Wood", "GT_RoofDark"]
    W, Z, F, WIN, ROOF, WOOD, ROOFD = range(7)
    fh = 3.2; H = fh * floors
    bm = bmesh.new()
    add_box(bm, (0, 0, H / 2), (w, d, H), W)
    fy = -d / 2                                 # facade plane (faces -Y)
    # Zócalo band with three raised panels
    add_box(bm, (0, fy - 0.05, 0.6), (w, 0.1, 1.2), Z)
    n = max(2, int(w // 2.6))
    for i in range(n):
        x = -w / 2 + (i + 0.5) * w / n
        add_box(bm, (x, fy - 0.12, 0.62), (w / n - 0.7, 0.08, 0.7), F)
    # Door
    dx = rnd.choice([-w / 4, 0.0, w / 4])
    add_box(bm, (dx, fy - 0.08, 1.15), (1.5, 0.12, 2.3), F)
    add_box(bm, (dx, fy - 0.13, 1.1), (1.1, 0.08, 2.1), WOOD)
    # Windows: ground floor beside the door, upper floor row
    for floor in range(floors):
        zc = floor * fh + (1.8 if floor == 0 else 1.7)
        cols = n if floor > 0 else n
        for i in range(cols):
            x = -w / 2 + (i + 0.5) * w / cols
            if floor == 0 and abs(x - dx) < 1.3: continue
            add_box(bm, (x, fy - 0.07, zc), (1.3, 0.1, 1.5), F)
            add_box(bm, (x, fy - 0.11, zc), (0.9, 0.06, 1.1), WIN)
            add_box(bm, (x - 0.75, fy - 0.12, zc), (0.3, 0.06, 1.2), Z)   # shutters
            add_box(bm, (x + 0.75, fy - 0.12, zc), (0.3, 0.06, 1.2), Z)
    if balcony and floors > 1:
        zb = fh + 0.15
        add_box(bm, (0, fy - 0.6, zb), (w * 0.8, 1.1, 0.18), WOOD)
        for i in range(int(w * 0.8 / 0.6) + 1):
            x = -w * 0.4 + i * 0.6
            add_box(bm, (x, fy - 1.1, zb + 0.5), (0.08, 0.08, 1.0), WOOD)
        add_box(bm, (0, fy - 1.1, zb + 1.0), (w * 0.8, 0.1, 0.1), WOOD)
    # Floor line + eave board
    add_box(bm, (0, fy - 0.06, fh), (w + 0.1, 0.12, 0.18), F)
    add_box(bm, (0, 0, H + 0.1), (w + 0.4, d + 0.4, 0.2), WOOD)
    add_prism_roof(bm, 0, 0, H + 0.2, w, d, 2.4, ROOF, overhang=0.55)
    # ridge tiles
    add_box(bm, (0, 0, H + 2.65), (w + 1.2, 0.35, 0.25), ROOFD)
    ob = new_obj(name, bm)
    finish(ob, mats, outline=0.05, uv_scale=2.5)
    return ob

def build_church():
    mats = ["GT_WallWhite", "GT_RoofDark", "GT_Window", "GT_Roof", "GT_Wood", "GT_ZBlue", "GT_Stone"]
    WH, TRIM, WIN, ROOF, WOOD, BLUE, ST = range(7)
    bm = bmesh.new()
    add_box(bm, (0, 6, 5.5), (14, 22, 11), WH)                     # nave
    # nave roof along Y: build manually rotated
    v = add_prism_roof(bm, 0, 0, 0, 22, 14, 4.5, ROOF, overhang=0.6)
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0, 6, 11)) @ Matrix.Rotation(math.pi / 2, 4, 'Z'), verts=v)
    # facade + tower
    add_box(bm, (0, -5.2, 7), (15, 1.2, 14), WH)
    for x in (-7.2, -2.6, 2.6, 7.2):
        add_box(bm, (x, -5.9, 7), (0.9, 0.3, 14), TRIM)              # pilasters
    add_box(bm, (0, -5.9, 2.4), (3.2, 0.3, 4.8), TRIM)
    add_box(bm, (0, -6.05, 2.2), (2.4, 0.2, 4.4), WOOD)
    add_box(bm, (0, -5.95, 9.5), (2.2, 0.2, 2.2), WIN)               # rose window
    add_box(bm, (0, -4.6, 18), (5, 5, 8), WH)                         # tower
    for sx in (-1, 1):
        add_box(bm, (sx * 2.55, -4.6, 18.6), (0.2, 2.2, 3.0), WIN)
        add_box(bm, (0, -4.6 + sx * 2.55, 18.6), (2.2, 0.2, 3.0), WIN)
    add_box(bm, (0, -4.6, 22.4), (5.6, 5.6, 0.8), TRIM)
    # pyramid spire
    base = [bm.verts.new(p) for p in [(-2.6, -7.2, 22.8), (2.6, -7.2, 22.8), (2.6, -2.0, 22.8), (-2.6, -2.0, 22.8)]]
    tip = bm.verts.new((0, -4.6, 28.5))
    for i in range(4):
        f = bm.faces.new((base[i], base[(i + 1) % 4], tip)); f.material_index = ROOF
    add_box(bm, (0, -4.6, 29.3), (0.25, 0.25, 1.6), TRIM)
    add_box(bm, (0, -4.6, 29.6), (1.0, 0.25, 0.25), TRIM)
    add_box(bm, (0, -7.3, 16.2), (1.6, 0.15, 1.6), BLUE)              # clock
    add_box(bm, (0, -9, 0.15), (18, 7, 0.3), ST)                       # atrium steps
    ob = new_obj("Church", bm)
    finish(ob, mats, outline=0.08, uv_scale=3.0)
    return ob

# ══════════════════════════════════════════════════════════════
#  Lake: docks, boats, islands, trees, rocks, hills
# ══════════════════════════════════════════════════════════════
def build_dock(length=24.0, width=3.0):
    bm = bmesh.new()
    for i in range(int(length / 0.6)):
        y = -i * 0.6
        add_box(bm, (random.uniform(-0.05, 0.05), y, 0.0), (width, 0.52, 0.16), 0)
    for i in range(0, int(length / 3) + 1):
        for sx in (-1, 1):
            add_box(bm, (sx * (width / 2 - 0.1), -i * 3.0, -1.6), (0.3, 0.3, 3.6), 1)
    for sx in (-1, 1):
        add_box(bm, (sx * (width / 2 - 0.1), -length / 2, 0.6), (0.12, length, 0.12), 1)
    ob = new_obj("Dock", bm)
    finish(ob, ["GT_Wood", "GT_WoodDark"], outline=0.04, uv_scale=2.0)
    return ob

def build_boat(name, color, canopy):
    bm = bmesh.new()
    L, B, Hh = 6.5, 2.2, 0.9
    pts = [(-B/2, -L/2, 0.15), (B/2, -L/2, 0.15), (B/2, L*0.25, 0.15), (0, L/2, 0.35), (-B/2, L*0.25, 0.15)]
    bot = [bm.verts.new((x * 0.7, y * 0.96, -0.35)) for (x, y, z) in pts]
    top = [bm.verts.new((x, y, Hh + z)) for (x, y, z) in pts]
    n = len(pts)
    for i in range(n):
        f = bm.faces.new((bot[i], bot[(i + 1) % n], top[(i + 1) % n], top[i])); f.material_index = 0
    f = bm.faces.new(list(reversed(bot))); f.material_index = 0
    f = bm.faces.new(top); f.material_index = 1
    add_box(bm, (0, -L/2 + 0.1, Hh * 0.6), (B * 0.98, 0.25, 0.35), 2)    # stripe
    if canopy:
        for sx in (-1, 1):
            for sy in (-1, 1):
                add_box(bm, (sx * 0.85, sy * 1.3, Hh + 0.9), (0.08, 0.08, 1.8), 3)
        add_box(bm, (0, 0, Hh + 1.85), (2.2, 3.4, 0.12), 2)
    ob = new_obj(name, bm)
    finish(ob, ["GT_WallWhite", "GT_Wood", color, "GT_Metal"], outline=0.04, uv_scale=2.0)
    return ob

def crown(bm, c, r, mi, rnd, subdiv=1):
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=r)
    for v in ret["verts"]:
        v.co = Vector(c) + Vector((v.co.x * rnd.uniform(0.85, 1.15), v.co.y * rnd.uniform(0.85, 1.15), v.co.z * rnd.uniform(0.7, 0.95)))
    for f in {f for v in ret["verts"] for f in v.link_faces}: f.material_index = mi

def build_tree(name, kind, seed):
    rnd = random.Random(seed)
    bm = bmesh.new()
    h = rnd.uniform(4.5, 6.5)
    ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.45, radius2=0.25, depth=h)
    bmesh.ops.translate(bm, vec=(0, 0, h / 2), verts=ret["verts"])
    for f in {f for v in ret["verts"] for f in v.link_faces}: f.material_index = 0
    if kind == "round":
        crown(bm, (0, 0, h + 1.6), 3.0, 1, rnd)
        for i in range(3):
            a = rnd.uniform(0, 2 * math.pi)
            crown(bm, (math.cos(a) * 2.0, math.sin(a) * 2.0, h + rnd.uniform(0.2, 1.4)), rnd.uniform(1.6, 2.2), rnd.choice([1, 2]), rnd)
    elif kind == "cypress":
        for i in range(4):
            crown(bm, (0, 0, h * 0.6 + i * 2.0), 2.2 - i * 0.45, 3 if i % 2 else 1, rnd)
    else:  # palm-ish tall tree with drooping fronds
        for i in range(7):
            a = 2 * math.pi * i / 7
            v0 = bm.verts.new((0, 0, h + 0.2)); v1 = bm.verts.new((math.cos(a) * 3.2, math.sin(a) * 3.2, h - 0.8))
            v2 = bm.verts.new((math.cos(a + 0.25) * 1.6, math.sin(a + 0.25) * 1.6, h + 0.6))
            f = bm.faces.new((v0, v1, v2)); f.material_index = 2
    ob = new_obj(name, bm)
    finish(ob, ["GT_Trunk", "GT_Leaf", "GT_LeafLight", "GT_LeafDark"], outline=0.06, uv_scale=2.0)
    return ob

def build_rock(name, seed, size=4.0):
    rnd = random.Random(seed)
    bm = bmesh.new()
    ret = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=size)
    for v in ret["verts"]:
        v.co.x *= rnd.uniform(0.8, 1.3); v.co.y *= rnd.uniform(0.8, 1.2); v.co.z *= rnd.uniform(0.55, 0.9)
        v.co += Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3))) * size * 0.3
    bmesh.ops.translate(bm, vec=(0, 0, size * 0.35), verts=ret["verts"])
    for f in bm.faces:
        f.material_index = 2 if f.normal.z > 0.75 else (1 if rnd.random() < 0.25 else 0)
    ob = new_obj(name, bm)
    finish(ob, ["GT_Rock", "GT_RockLight", "GT_Moss"], outline=0.06 * size / 4, uv_scale=3.0)
    return ob

def build_mound(name, seed, radius=40.0, height=7.0, segs=18, mats=("GT_Grass", "GT_RockWarm", "GT_Sand"), trees=6):
    rnd = random.Random(seed)
    bm = bmesh.new()
    rings = [(1.0, 0.0), (0.85, 0.35), (0.6, 0.75), (0.3, 0.95)]
    grid = []
    for (rr, hh) in rings:
        row = []
        for s in range(segs):
            a = 2 * math.pi * s / segs
            r = radius * rr * rnd.uniform(0.85, 1.12)
            row.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r, height * hh * rnd.uniform(0.85, 1.1) - (1.5 if hh == 0 else 0))))
        grid.append(row)
    top = bm.verts.new((0, 0, height * 1.05))
    for k in range(len(grid) - 1):
        a, b = grid[k], grid[k + 1]
        for s in range(segs):
            f = bm.faces.new((a[s], a[(s + 1) % segs], b[(s + 1) % segs], b[s])); f.material_index = 1 if k == 0 else 0
    for s in range(segs):
        f = bm.faces.new((grid[-1][s], grid[-1][(s + 1) % segs], top)); f.material_index = 0
    ob = new_obj(name, bm)
    finish(ob, list(mats), outline=0.0, uv_scale=6.0)
    parts = [ob]
    for i in range(trees):
        a = rnd.uniform(0, 2 * math.pi); r = rnd.uniform(0, radius * 0.5)
        t = build_tree(f"{name}_t{i}", rnd.choice(["round", "round", "cypress", "palm"]), seed * 10 + i)
        s = radius / 40.0 * rnd.uniform(1.4, 2.0)
        t.scale = (s, s, s); t.location = (math.cos(a) * r, math.sin(a) * r, height * (1 - (r / radius) ** 2) * 0.85)
        t.rotation_euler.z = rnd.uniform(0, 6.28)
        parts.append(t)
    return parts

def build_fountain():
    bm = bmesh.new()
    ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=3.2, radius2=3.2, depth=0.7)
    bmesh.ops.translate(bm, vec=(0, 0, 0.35), verts=ret["verts"])
    for f in {f for v in ret["verts"] for f in v.link_faces}: f.material_index = 0
    ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=0.5, radius2=0.35, depth=2.4)
    bmesh.ops.translate(bm, vec=(0, 0, 1.6), verts=ret["verts"])
    for f in {f for v in ret["verts"] for f in v.link_faces}: f.material_index = 0
    ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=1.4, radius2=0.6, depth=0.5)
    bmesh.ops.translate(bm, vec=(0, 0, 2.9), verts=ret["verts"])
    for f in {f for v in ret["verts"] for f in v.link_faces}: f.material_index = 1
    ob = new_obj("Fountain", bm)
    finish(ob, ["GT_Stone", "GT_ZBlue"], outline=0.05, uv_scale=2.0)
    return ob

def house_variant(i, seed=100):
    """Procedural colonial house i: wall / zócalo / frame colours, width, floors and balcony from the seed."""
    rnd = random.Random(seed * 31 + i)
    wall = WALLS[i % len(WALLS)] if i < len(WALLS) else rnd.choice(WALLS)
    zoc = rnd.choice([z for z in ZOC])
    frame = rnd.choice(["GT_WallWhite", "GT_ZYellow", "GT_ZBlue", "GT_ZRed", "GT_ZGreen"])
    if frame == wall or frame == zoc: frame = "GT_WallWhite" if wall != "GT_WallWhite" else "GT_ZBlue"
    w = rnd.choice([6.5, 7.5, 8.5, 9.5]); floors = rnd.choice([1, 2, 2, 2, 3])
    return build_house(f"House_{i:02d}", wall, zoc, frame, w=w, d=rnd.uniform(7.5, 9.0), floors=floors, seed=seed + i, balcony=rnd.random() < 0.7)

def build_hill(name, seed, width=320.0, depth=160.0, height=70.0):
    rnd = random.Random(seed)
    bm = bmesh.new()
    nx, ny = 14, 8
    grid = []
    for j in range(ny + 1):
        row = []
        for i in range(nx + 1):
            u, v = i / nx, j / ny
            x, y = (u - 0.5) * width, (v - 0.5) * depth
            e = max(0.0, 1.0 - ((u - 0.5) * 2) ** 2) * max(0.0, 1.0 - ((v - 0.5) * 2) ** 2)
            h = height * e ** 0.8 * (0.75 + 0.5 * noise.noise(Vector((u * 3 + seed, v * 3, 0.5)))) - 3.0
            row.append(bm.verts.new((x + rnd.uniform(-4, 4), y + rnd.uniform(-4, 4), h)))
        grid.append(row)
    for j in range(ny):
        for i in range(nx):
            a, b, c, d = grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]
            for tri in ((a, b, c), (a, c, d)):
                f = bm.faces.new(tri)
    bm.normal_update()
    for f in bm.faces:
        f.material_index = 1 if f.normal.z < 0.55 else (2 if rnd.random() < 0.3 else 0)
    ob = new_obj(name, bm)
    finish(ob, ["GT_Grass", "GT_MossDark", "GT_Leaf"], outline=0.0, uv_scale=12.0)
    return ob

def kit():
    """Every asset of the Guatapé kit: (fbx name, builder)."""
    k = [("Penol", lambda: build_penol()), ("Church", lambda: [build_church()]), ("Dock", lambda: [build_dock()]),
         ("Fountain", lambda: [build_fountain()])]
    for i in range(8): k.append((f"House_{i:02d}", (lambda i=i: [house_variant(i)])))
    for i, c in enumerate(["GT_ZRed", "GT_ZBlue", "GT_ZYellow", "GT_ZGreen"]):
        k.append((f"Boat_{i}", (lambda i=i, c=c: [build_boat(f"Boat_{i}", c, i % 2 == 0)])))
    for i, kind in enumerate(["round", "round", "cypress", "palm", "round", "cypress"]):
        k.append((f"Tree_{i}", (lambda i=i, kind=kind: [build_tree(f"Tree_{i}", kind, 50 + i)])))
    for i in range(3): k.append((f"Rock_{i}", (lambda i=i: [build_rock(f"Rock_{i}", 70 + i, 4.0)])))
    for i in range(3): k.append((f"Island_{i}", (lambda i=i: build_mound(f"Island_{i}", 90 + i, radius=34 + i * 12, height=7 + i * 3, trees=5 + i * 2))))
    for i in range(3): k.append((f"Hill_{i}", (lambda i=i: [build_hill(f"Hill_{i}", 120 + i, width=300 + i * 60, height=60 + i * 18)])))
    return k

def clear_scene():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)

def build_and_export_all():
    write_palette()
    done = []
    for name, fn in kit():
        clear_scene()
        objs = fn()
        bpy.context.view_layer.update()
        export(objs, name)
        done.append((name, sum(len(o.data.polygons) for o in objs)))
    return done

def preview_layout():
    clear_scene()
    x = 0.0
    for name, fn in kit():
        objs = fn()
        bpy.context.view_layer.update()
        w = max(o.dimensions.x for o in objs)
        if name.startswith("Hill"): continue_x = w
        for o in objs:
            if o.parent is None: o.location.x += x + w / 2
        x += w + 6
    return x
