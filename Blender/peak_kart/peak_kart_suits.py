"""
Kart Wars - PEAK pilots in KART RACING SUITS (Oct 30, 2026).

Same PEAK look (round heads, faces, hats, backpacks), but the scout outfit
(shirt, scarf, sash, buttons, shorts, socks) becomes a one-piece karting
overall: long sleeves and legs in the team colour, side stripes, shoulder
panels, padded collar, chequered belt, zip, Colombia + team patches, gloves
and racing boots. Works on any file that holds the PEAK_Pilot_XX meshes (they
all share the same body), shape keys (visemes) and skin weights are kept.

    import peak_kart_suits; peak_kart_suits.restyle_all()
"""
import math
import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

# main suit, accent (stripes / collar / boot trim), dark (gloves, boots, zip)
PALETTE = {
    "01_Azulito":   ((0.94, 0.96, 1.00), (0.16, 0.48, 0.96), (0.10, 0.16, 0.34)),
    "02_Limon":     ((0.78, 0.95, 0.18), (0.16, 0.18, 0.22), (0.12, 0.13, 0.16)),
    "03_Mandarina": ((0.15, 0.15, 0.19), (1.00, 0.52, 0.12), (0.10, 0.10, 0.13)),
    "04_Morita":    ((0.56, 0.27, 0.86), (1.00, 0.80, 0.22), (0.16, 0.12, 0.26)),
    "05_Dorado":    ((1.00, 0.80, 0.16), (0.16, 0.16, 0.20), (0.12, 0.12, 0.15)),
    "06_Coral":     ((0.90, 0.20, 0.22), (0.96, 0.96, 0.98), (0.14, 0.12, 0.15)),
    "07_Menta":     ((0.16, 0.76, 0.66), (0.14, 0.18, 0.22), (0.10, 0.13, 0.16)),
    "08_Rosa":      ((1.00, 0.46, 0.72), (0.98, 0.98, 1.00), (0.24, 0.14, 0.26)),
    "09_Nieve":     ((0.95, 0.96, 0.98), (0.16, 0.16, 0.22), (0.12, 0.12, 0.16)),
    "10_Cacao":     ((0.17, 0.17, 0.38), (0.96, 0.88, 0.68), (0.10, 0.10, 0.18)),
}

SLOTS = ["Skin", "Suit", "Accent", "Dark", "Checker", "Flag", "Patch"]
OUT_DIR = bpy.path.abspath("//") if bpy.data.filepath else "/tmp/"


# ---------------------------------------------------------------------------
# textures (generated once, saved next to the .blend in peak_kart/)
# ---------------------------------------------------------------------------
def _image(name, w, h, fill):
    img = bpy.data.images.get(name)
    if img:
        return img
    img = bpy.data.images.new(name, w, h, alpha=False)
    px = [0.0] * (w * h * 4)
    for y in range(h):
        for x in range(w):
            r, g, b = fill(x / w, y / h)
            i = (y * w + x) * 4
            px[i:i + 4] = (r, g, b, 1.0)
    img.pixels = px
    path = "/Users/luiispineda/Kart Wars/Blender/peak_kart/" + name + ".png"
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return img


def checker_img():
    def f(u, v):
        if v < 0.12 or v > 0.88:
            return (0.08, 0.08, 0.1)
        on = (int(u * 8) + int((v - 0.12) / 0.38)) % 2 == 0
        return (0.96, 0.96, 0.97) if on else (0.08, 0.08, 0.1)
    return _image("T_PEAK_Checker", 256, 32, f)


def flag_img():
    def f(u, v):
        if u < 0.06 or u > 0.94 or v < 0.08 or v > 0.92:
            return (0.08, 0.08, 0.1)
        if v > 0.5:
            return (1.0, 0.82, 0.05)
        return (0.05, 0.2, 0.62) if v > 0.25 else (0.85, 0.08, 0.15)
    return _image("T_PEAK_FlagCO", 64, 48, f)


# ---------------------------------------------------------------------------
# materials: copies of the pilot's own cel materials (same toon ramp)
# ---------------------------------------------------------------------------
def _cel_copy(src, name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = src.copy()
    m.name = name
    return m


def _set_rgb(m, col):
    for n in m.node_tree.nodes:
        if n.type == 'RGB':
            n.outputs[0].default_value = (*col, 1.0)
        elif n.type in ('BSDF_PRINCIPLED', 'BSDF_DIFFUSE'):
            sock = n.inputs['Base Color' if n.type == 'BSDF_PRINCIPLED' else 'Color']
            if not sock.is_linked:
                sock.default_value = (*col, 1.0)
    m.diffuse_color = (*col, 1.0)


def _set_img(m, img):
    for n in m.node_tree.nodes:
        if n.type == 'TEX_IMAGE':
            n.image = img


def suit_materials(o, key):
    mats = {m.name.split("_")[2]: m for m in o.data.materials if m}
    main, acc, dark = PALETTE[key]
    if "Suit" in mats:              # already restyled
        return [mats[s] for s in SLOTS]
    shirt, skin = mats["Shirt"], mats["Skin"]
    out = [skin]
    for slot, col in (("Suit", main), ("Accent", acc), ("Dark", dark)):
        m = _cel_copy(shirt, f"M_PEAK_{slot}_{key}")
        _set_rgb(m, col)
        out.append(m)
    chk = _cel_copy(shirt, "M_PEAK_CheckerWhite")
    _set_rgb(chk, (0.96, 0.96, 0.97))
    flag = _cel_copy(skin, "M_PEAK_FlagCO")
    _set_img(flag, flag_img())
    patch = _cel_copy(shirt, f"M_PEAK_Patch_{key}")
    _set_rgb(patch, (0.97, 0.97, 0.98) if sum(main) < 2.4 else acc)
    out += [chk, flag, patch]
    return out


# ---------------------------------------------------------------------------
# geometry helpers
# ---------------------------------------------------------------------------
def components(bm):
    seen, comps = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        stack, comp = [v], []
        seen.add(v)
        while stack:
            x = stack.pop()
            comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y not in seen:
                    seen.add(y)
                    stack.append(y)
        comps.append(comp)
    return comps


class Builder:
    """Adds skinned, UV'd, shape-key-safe geometry to a bmesh."""

    def __init__(self, bm, body_verts):
        self.bm = bm
        self.deform = bm.verts.layers.deform.verify()
        self.uv = bm.loops.layers.uv.verify()
        self.shapes = list(bm.verts.layers.shape.values())
        self.kd = KDTree(len(body_verts))
        for i, v in enumerate(body_verts):
            self.kd.insert(v.co, i)
        self.kd.balance()
        self.body = body_verts

    def vert(self, co):
        v = self.bm.verts.new(co)
        for sh in self.shapes:
            v[sh] = co
        _co, idx, _d = self.kd.find(co)
        src = self.body[idx][self.deform]
        dst = v[self.deform]
        for g, w in src.items():
            dst[g] = w
        return v

    def quad(self, vs, uvs, mat):
        try:
            f = self.bm.faces.new(vs)
        except ValueError:
            return None
        f.material_index = mat
        for loop, uv in zip(f.loops, uvs):
            loop[self.uv].uv = uv
        f.smooth = True
        return f

    def ring_tube(self, centre, rx, ry, minor, mat, seg=28, sides=8, rot_y=0.0):
        """Padded torus (collar)."""
        grid = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            d = Vector((math.cos(a), math.sin(a), 0))
            c = centre + Vector((d.x * rx, d.y * ry, 0))
            row = []
            for j in range(sides):
                b = 2 * math.pi * j / sides
                p = c + d * (math.cos(b) * minor) + Vector((0, 0, math.sin(b) * minor * 1.25))
                row.append(self.vert(p))
            grid.append(row)
        for i in range(seg):
            for j in range(sides):
                a, b = grid[i][j], grid[(i + 1) % seg][j]
                c, d = grid[(i + 1) % seg][(j + 1) % sides], grid[i][(j + 1) % sides]
                self.quad([a, b, c, d], [(i / seg, j / sides), ((i + 1) / seg, j / sides),
                                         ((i + 1) / seg, (j + 1) / sides), (i / seg, (j + 1) / sides)], mat)

    def band(self, centre, rx, ry, z0, z1, mat, seg=40, repeat=4.0, puff=0.006):
        """Open cylinder band with an outward bulge (belt)."""
        rows = []
        zs = (z0, (z0 + z1) * 0.5, z1)
        for i in range(seg):
            a = 2 * math.pi * i / seg
            d = Vector((math.cos(a), math.sin(a), 0))
            row = []
            for k, z in enumerate(zs):
                bulge = puff if k == 1 else 0.0
                row.append(self.vert(Vector((centre.x + d.x * (rx + bulge), centre.y + d.y * (ry + bulge), z))))
            rows.append(row)
        for i in range(seg):
            n = (i + 1) % seg
            u0, u1 = repeat * i / seg, repeat * (i + 1) / seg
            for k in range(2):
                v0, v1 = k * 0.5, (k + 1) * 0.5
                self.quad([rows[i][k], rows[n][k], rows[n][k + 1], rows[i][k + 1]],
                          [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], mat)

    def plate(self, centre, normal, up, w, h, depth, mat):
        """Thin box glued on a surface (patches, zip)."""
        n = normal.normalized()
        r = up.cross(n).normalized()
        u = n.cross(r).normalized()
        corners = []
        for dz in (0.0, depth):
            for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                corners.append(self.vert(centre + r * (sx * w / 2) + u * (sy * h / 2) + n * dz))
        b, t = corners[:4], corners[4:]
        uvq = [(0, 0), (1, 0), (1, 1), (0, 1)]
        self.quad([t[0], t[1], t[2], t[3]], uvq, mat)
        for i in range(4):
            j = (i + 1) % 4
            self.quad([b[i], b[j], t[j], t[i]], [(0.5, 0.5)] * 4, mat)


def restyle(o):
    key = o.name.replace("PEAK_Pilot_", "")
    if key not in PALETTE:
        return False
    me = o.data
    old = [m.name.split("_")[2] if m else "" for m in me.materials]
    if "Suit" in old:
        print("already restyled", o.name)
        return False
    new_mats = suit_materials(o, key)
    I = {s: i for i, s in enumerate(SLOTS)}

    bm = bmesh.new()
    bm.from_mesh(me)
    deform = bm.verts.layers.deform.verify()
    groups = {g.name: g.index for g in o.vertex_groups}

    comps = components(bm)
    body = max(comps, key=lambda c: len(c) if min(v.co.z for v in c) < 0.05 else 0)
    head = max(comps, key=lambda c: len(c) if min(v.co.z for v in c) > 0.45 else 0)
    keep = set(body) | set(head)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v not in keep], context='VERTS')
    bm.verts.ensure_lookup_table()
    head_set = set(head)

    def weight(v, names):
        d = v[deform]
        return sum(d.get(groups[n], 0.0) for n in names if n in groups)

    HANDS = ("Hand.L", "Hand.R")
    ARMS = ("UpperArm.L", "UpperArm.R", "Shoulder.L", "Shoulder.R", "Forearm.L", "Forearm.R")
    for f in bm.faces:
        if f.verts[0] in head_set:
            f.material_index = I["Skin"]
            continue
        m = old[f.material_index]
        c = f.calc_center_median()
        n = f.normal
        hand = sum(weight(v, HANDS) for v in f.verts) / len(f.verts)
        arm = sum(weight(v, ARMS) for v in f.verts) / len(f.verts)
        if hand > 0.45:
            slot = "Dark"                                   # gloves
        elif m == "Boots" or c.z < 0.075:
            slot = "Dark"                                   # racing boots
        elif c.z < 0.11:
            slot = "Accent"                                 # boot trim
        else:
            slot = "Suit"
            if arm < 0.3 and c.z < 0.3 and n.x * c.x > 0 and abs(n.x) > 0.93:
                slot = "Accent"                             # stripe down the outside of each leg
            elif arm < 0.3 and c.z >= 0.3 and c.z < 0.49 and abs(n.x) > 0.9:
                slot = "Accent"                             # side panels of the torso
            elif arm > 0.5 and hand > 0.12:
                slot = "Accent"                             # cuffs
        f.material_index = I[slot]

    B = Builder(bm, [v for v in body if v.is_valid])

    tree = BVHTree.FromBMesh(bm)

    def front(x, z):
        hit = tree.ray_cast(Vector((x, -0.6, z)), Vector((0, 1, 0)))
        return (hit[0], hit[1]) if hit[0] else (Vector((x, -0.14, z)), Vector((0, -1, 0)))

    # padded collar
    B.ring_tube(Vector((0.0, 0.0, 0.512)), 0.128, 0.112, 0.024, I["Accent"])
    # chequered belt hugging the waist: 2 rows x 28 squares, one quad each
    seg, zs = 28, (0.284, 0.304, 0.324)
    grid = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        d = Vector((math.cos(a), math.sin(a), 0.0))
        col = []
        for z in zs:
            o_ = Vector((0.0, -0.007, z))
            hit = tree.ray_cast(o_, d, 0.4)
            r = (hit[0] - o_).length if hit[0] else 0.16
            col.append(B.vert(o_ + d * (r + 0.006)))
        grid.append(col)
    for i in range(seg):
        j = (i + 1) % seg
        for k in range(2):
            B.quad([grid[i][k], grid[j][k], grid[j][k + 1], grid[i][k + 1]],
                   [(0, 0), (1, 0), (1, 1), (0, 1)], I["Checker"] if (i + k) % 2 == 0 else I["Dark"])
    # belt buckle
    p, nrm = front(0.0, 0.304)
    B.plate(p + nrm * 0.002, nrm, Vector((0, 0, 1)), 0.05, 0.036, 0.008, I["Accent"])
    # zip
    for k in range(6):
        z = 0.335 + k * 0.028
        p, nrm = front(0.0, z)
        B.plate(p + nrm * 0.001, nrm, Vector((0, 0, 1)), 0.012, 0.03, 0.004, I["Dark"])
    # Colombia flag (pilot's left chest) + team patch (right chest)
    p, nrm = front(0.085, 0.445)
    B.plate(p + nrm * 0.001, nrm, Vector((0, 0, 1)), 0.07, 0.048, 0.006, I["Flag"])
    p, nrm = front(-0.085, 0.445)
    B.plate(p + nrm * 0.001, nrm, Vector((0, 0, 1)), 0.06, 0.05, 0.006, I["Patch"])

    me.materials.clear()
    for m in new_mats:
        me.materials.append(m)
    bm.to_mesh(me)
    bm.free()
    me.update()
    print("restyled", o.name, len(me.vertices), "verts")
    return True


def retire_scout_caps():
    """Scout caps -> racing caps: same mesh, team colours."""
    for o in bpy.data.objects:
        if o.name.startswith("Prop_ScoutCap") and o.parent:
            key = o.parent.name.replace("Socket_Hat_", "")
            if key in PALETTE and o.data.materials:
                base = o.data.materials[0]
                m = _cel_copy(base, f"M_PEAK_Cap_{key}")
                _set_rgb(m, PALETTE[key][1] if sum(PALETTE[key][0]) > 2.4 else PALETTE[key][0])
                o.data = o.data.copy()
                o.data.materials[0] = m


def restyle_all():
    done = 0
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and o.name.startswith("PEAK_Pilot_"):
            done += restyle(o)
    retire_scout_caps()
    return done
