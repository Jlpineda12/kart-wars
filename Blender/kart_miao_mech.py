"""
Kart 11 - "Miao Mech-Kart" (walker pod + chibi pilot Miao) for the Kart Wars garage.

Reference: @crazyjnart "WIP of Miao" (olive walker pod, front robot arms with fists,
short rear legs with mauve boots, ONE big rear turbine, chibi blonde pilot with buns
and pink glasses). No wheels.

SAFE / ADDITIVE ONLY:
  - Builds everything inside its own collection `03_Kart_11_Miao_Mech`.
  - Creates NEW materials named `M_Cel_Miao_*` (never rebuilds the existing M_Cel_* ones).
  - Re-running only removes objects/meshes that live inside `03_Kart_11_Miao_Mech`.

Conventions copied from the existing karts (Kart_01..10):
  - Forward = -Y, Up = +Z, root Empty at podium height (z = 0.08), rot Z = -0.419 rad.
  - Socket_* empties as children of the root, Toon SOLIDIFY outline via attach_toon_modifiers.

Run inside Blender:
    import sys; sys.path.insert(0, "/Users/luiispineda/Kart Wars/Blender")
    import kart_miao_mech, importlib; importlib.reload(kart_miao_mech); kart_miao_mech.build()
"""
import math
import bpy
import bmesh
from mathutils import Vector

from kart_cel_materials import create_cel_node_material
from kart_mesh_primitives import (
    add_box, add_cyl, add_sphere, add_torus, add_spline_tube,
    merge_part, finalize_toon_mesh, attach_toon_modifiers, _xform,
)

COLL_NAME = "03_Kart_11_Miao_Mech"
ROOT_NAME = "Kart_11_Miao_Mech"
ROOT_LOC = (11.4, 0.2, 0.08)      # new podium slot, right of the 10 existing ones
ROOT_ROT_Z = -0.419               # same showroom angle as Kart_01..10

# ----------------------------------------------------------------------------------
# Material ids (local to this script)
# ----------------------------------------------------------------------------------
M_OLIVE, M_OLIVE_DARK, M_ORANGE, M_ROSE, M_ROSE_LIGHT, M_BOOT, M_CUSHION = 100, 101, 102, 103, 104, 105, 106
M_SKIN, M_HAIR, M_OUTFIT, M_GLASSES, M_EYE, M_MOUTH = 110, 111, 112, 113, 114, 115
# Existing (reused read-only, looked up by name)
M_CHARCOAL, M_COPPER, M_HEADLIGHT, M_SEAT, M_CREAM, M_CHROME, M_AMBER, M_GLASS, M_WHITE = (
    200, 201, 202, 203, 204, 205, 206, 207, 208)

EXISTING = {
    M_CHARCOAL: "M_Cel_Chassis_Charcoal",
    M_COPPER: "M_Cel_Metal_CopperGreca",
    M_HEADLIGHT: "M_Cel_Lamp_Headlight",
    M_SEAT: "M_Cel_Leather_SeatDark",
    M_CREAM: "M_Cel_Paint_SilletaCream",
    M_CHROME: "M_Cel_Metal_Chrome",
    M_AMBER: "M_Cel_LED_AmberB99",
    M_GLASS: "M_Cel_Windshield_Glass",
    M_WHITE: "M_Cel_Paint_PureWhite",
}


def build_materials():
    lib = {}
    new = [
        (M_OLIVE,      "M_Cel_Miao_Olive",       (0.33, 0.42, 0.19), dict(spec_strength=0.22, spec_threshold=0.70, roughness_export=0.55)),
        (M_OLIVE_DARK, "M_Cel_Miao_OliveDark",   (0.19, 0.25, 0.13), dict(spec_strength=0.18, spec_threshold=0.72, roughness_export=0.60)),
        (M_ORANGE,     "M_Cel_Miao_BandOrange",  (0.92, 0.42, 0.13), dict(spec_strength=0.30)),
        (M_ROSE,       "M_Cel_Miao_TurbineRose", (0.78, 0.34, 0.48), dict(spec_strength=0.40, spec_threshold=0.60, metallic_export=0.6, roughness_export=0.3)),
        (M_ROSE_LIGHT, "M_Cel_Miao_TurbineRoseLight", (0.93, 0.62, 0.70), dict(spec_strength=0.35)),
        (M_BOOT,       "M_Cel_Miao_BootMauve",   (0.33, 0.24, 0.30), dict(spec_strength=0.20, roughness_export=0.6)),
    ]
    # Upholstery (cojineria): quilted caramel leather with procedural leather grain
    lib[M_CUSHION] = create_cel_node_material("M_Cel_Miao_SeatCushion", (0.66, 0.37, 0.19), "LEATHER", scale=5.0,
                                              spec_roughness=0.32, spec_threshold=0.66, spec_strength=0.24,
                                              roughness_export=0.5)
    new += [
        (M_SKIN,       "M_Cel_Miao_Skin",        (1.00, 0.80, 0.69), dict(spec_strength=0.08, spec_threshold=0.80, rim_strength=0.18)),
        (M_HAIR,       "M_Cel_Miao_HairBlonde",  (0.98, 0.80, 0.40), dict(spec_strength=0.32, spec_threshold=0.62, spec_tint=(1.0, 0.97, 0.80))),
        (M_OUTFIT,     "M_Cel_Miao_OutfitLilac", (0.80, 0.55, 0.86), dict(spec_strength=0.14, spec_threshold=0.74)),
        (M_GLASSES,    "M_Cel_Miao_GlassesPink", (0.95, 0.26, 0.50), dict(spec_strength=0.40)),
        (M_EYE,        "M_Cel_Miao_EyeViolet",   (0.20, 0.10, 0.32), dict(spec_strength=0.0, rim_strength=0.0)),
        (M_MOUTH,      "M_Cel_Miao_Mouth",       (0.78, 0.28, 0.32), dict(spec_strength=0.0, rim_strength=0.0)),
    ]
    for mid, name, rgb, kw in new:
        lib[mid] = create_cel_node_material(name, rgb, "CAR_PAINT", **kw)
    for mid, name in EXISTING.items():
        mat = bpy.data.materials.get(name)
        if mat is None:  # fallback so the script never fails in a fresh file
            mat = create_cel_node_material("M_Cel_Miao_Fallback_" + name, (0.5, 0.5, 0.5), "CAR_PAINT")
        lib[mid] = mat
    mat_out = bpy.data.materials.get("M_Kart_Toon_Outline")
    if mat_out is None:
        mat_out = bpy.data.materials.new("M_Kart_Toon_Outline")
        mat_out.use_backface_culling = True
    return lib, mat_out


# ----------------------------------------------------------------------------------
# Helpers
# ----------------------------------------------------------------------------------
def add_clamped_ellipsoid(bm_dst, r, center, mat_id, z_top=None, z_bot=None, segs=40, rings=28, open_top=False):
    """Ellipsoid with optional flat top/bottom (cockpit opening / flat belly).
    open_top=True deletes the flat top cap so the cockpit is a real hole."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    rx, ry, rz = r
    cx, cy, cz = center
    for v in bm.verts:
        x, y, z = v.co.x * rx + cx, v.co.y * ry + cy, v.co.z * rz + cz
        if z_top is not None and z > z_top:
            z = z_top
        if z_bot is not None and z < z_bot:
            z = z_bot
        v.co = Vector((x, y, z))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    if open_top and z_top is not None:
        cap = [f for f in bm.faces if all(v.co.z >= z_top - 1e-5 for v in f.verts)]
        bmesh.ops.delete(bm, geom=cap, context='FACES')
    merge_part(bm_dst, bm, mat_id, None, smooth=True)


def ellipse_ring(bm_dst, rx, ry, minor, center, mat_id, rot_deg=(0, 0, 0), segs=40):
    add_torus(bm_dst, 1.0, minor, center, mat_id, maj_seg=segs, min_seg=10, rot_deg=rot_deg,
              scale_xyz=(rx, ry, 1.0))


def ellipsoid_surface_y(r, center, x, z, front=True):
    """Y coordinate on an ellipsoid surface for given x,z (front = -Y side)."""
    rx, ry, rz = r
    cx, cy, cz = center
    k = 1.0 - ((x - cx) / rx) ** 2 - ((z - cz) / rz) ** 2
    k = max(0.0, k)
    return cy + (-1.0 if front else 1.0) * ry * math.sqrt(k)


def surface_rot(r, center, x, y, z, extra_x=0.0):
    """Euler (deg) that turns a part whose thin/axis direction is -Y so it faces the
    ellipsoid surface normal at (x, y, z). Use extra_x=90 for cylinders (axis Z)."""
    rx, ry, rz = r
    cx, cy, cz = center
    n = Vector(((x - cx) / rx ** 2, (y - cy) / ry ** 2, (z - cz) / rz ** 2)).normalized()
    horiz = math.hypot(n.x, n.y)
    pitch = -math.degrees(math.atan2(n.z, horiz))
    yaw = math.degrees(math.atan2(n.x, -n.y))
    return (extra_x + pitch, 0.0, yaw)


def make_object(name, bm, lib, mat_out, coll, parent=None, pivot=(0, 0, 0), outline=0.0085):
    if pivot != (0, 0, 0):
        bmesh.ops.translate(bm, vec=-Vector(pivot), verts=bm.verts)
    mesh = finalize_toon_mesh(name + "_Mesh", bm, lib, mat_out, outline_thickness=outline)
    obj = bpy.data.objects.new(name, mesh)
    coll.objects.link(obj)
    obj.parent = parent
    obj.location = pivot
    attach_toon_modifiers(obj)
    return obj


def make_empty(name, coll, parent, loc, size=0.12, kind='PLAIN_AXES'):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = kind
    e.empty_display_size = size
    coll.objects.link(e)
    e.parent = parent
    e.location = loc
    return e


# ----------------------------------------------------------------------------------
# Pod body + turbine + cockpit (one mesh)
# ----------------------------------------------------------------------------------
POD_R = (0.60, 0.74, 0.44)
POD_C = (0.0, 0.0, 0.60)
POD_TOP = 0.90


def build_body(bm):
    # Main egg pod, OPEN on top (real cockpit hole) and with a flattened belly
    add_clamped_ellipsoid(bm, POD_R, POD_C, M_OLIVE, z_top=POD_TOP, z_bot=0.24, open_top=True)
    # Darker belly skid
    add_clamped_ellipsoid(bm, (0.50, 0.62, 0.16), (0.0, 0.02, 0.27), M_OLIVE_DARK, z_bot=0.15, segs=28, rings=14)

    # Orange waist band (reference: horizontal copper/orange trim)
    ellipse_ring(bm, 0.605, 0.745, 0.030, (0, 0, 0.60), M_ORANGE)

    build_cockpit(bm)

    # Roll bar (dark) arching behind the seat, feet planted on the hull behind the rim
    add_spline_tube(bm, [(-0.30, 0.47, POD_TOP - 0.04), (-0.28, 0.52, POD_TOP + 0.24),
                         (0.0, 0.55, POD_TOP + 0.34), (0.28, 0.52, POD_TOP + 0.24),
                         (0.30, 0.47, POD_TOP - 0.04)], 0.034, M_CHARCOAL, sides=12)
    for s in (-1, 1):
        add_cyl(bm, 0.05, 0.055, 0.04, (s * 0.30, 0.47, POD_TOP - 0.03), M_COPPER, segs=14)

    # Radio antenna with amber tip (left-rear)
    add_cyl(bm, 0.035, 0.03, 0.06, (-0.36, 0.40, POD_TOP - 0.03), M_CHARCOAL, segs=12)
    add_spline_tube(bm, [(-0.36, 0.40, POD_TOP), (-0.39, 0.48, POD_TOP + 0.32),
                         (-0.42, 0.56, POD_TOP + 0.60)], [0.012, 0.009, 0.007], M_CHARCOAL, sides=8)
    add_sphere(bm, 0.028, (-0.42, 0.56, POD_TOP + 0.62), M_AMBER, segs=12, rings=8)

    # Front: twin round amber headlights with copper bezels (above the orange waist band)
    for s in (-1, 1):
        x, z = s * 0.22, 0.73
        y = ellipsoid_surface_y(POD_R, POD_C, x, z)
        rot = surface_rot(POD_R, POD_C, x, y, z, extra_x=90.0)
        n = Vector(((x) / POD_R[0] ** 2, y / POD_R[1] ** 2, (z - POD_C[2]) / POD_R[2] ** 2)).normalized()
        add_cyl(bm, 0.095, 0.095, 0.05, tuple(Vector((x, y, z)) + n * 0.005), M_HEADLIGHT, segs=24, rot_deg=rot)
        add_torus(bm, 0.10, 0.020, tuple(Vector((x, y, z)) + n * 0.03), M_COPPER, maj_seg=24, min_seg=8, rot_deg=rot)

    # Front nose grille (dark arch slot with copper bars) below the band
    gz = 0.44
    gy = ellipsoid_surface_y(POD_R, POD_C, 0.0, gz)
    grot = surface_rot(POD_R, POD_C, 0.0, gy, gz)
    add_box(bm, (0.26, 0.06, 0.09), (0, gy + 0.005, gz), M_CHARCOAL, rot_deg=grot, bevel=0.025)
    for bx in (-0.08, -0.027, 0.027, 0.08):
        add_box(bm, (0.018, 0.03, 0.085), (bx, gy - 0.02, gz), M_COPPER, rot_deg=grot, bevel=0.006)

    # Cream decal plate on front-right (reference "2504" plate), flush with the hull
    px, pz = 0.30, 0.86
    py = ellipsoid_surface_y(POD_R, POD_C, px, pz)
    add_box(bm, (0.15, 0.03, 0.08), (px, py + 0.005, pz), M_CREAM,
            rot_deg=surface_rot(POD_R, POD_C, px, py, pz), bevel=0.01)

    # Side portholes (cream disc + copper ring), one per side
    for s in (-1, 1):
        y, z = 0.12, 0.66
        x = s * POD_R[0] * math.sqrt(max(0.0, 1 - (y / POD_R[1]) ** 2 - ((z - POD_C[2]) / POD_R[2]) ** 2)) + s * 0.005
        add_cyl(bm, 0.10, 0.10, 0.04, (x, y, z), M_CREAM, segs=24, rot_deg=(0, 90, 0))
        add_torus(bm, 0.105, 0.02, (x + s * 0.01, y, z), M_COPPER, maj_seg=24, min_seg=8, rot_deg=(0, 90, 0))
        # Perforated vent grid behind the porthole (3x4 dark dots)
        for iy in range(4):
            for iz in range(3):
                vy, vz = 0.30 + iy * 0.055, 0.70 + iz * 0.05
                vk = 1 - (vy / POD_R[1]) ** 2 - ((vz - POD_C[2]) / POD_R[2]) ** 2
                if vk <= 0.05:
                    continue
                vx = s * POD_R[0] * math.sqrt(vk)
                add_sphere(bm, (0.012, 0.016, 0.016), (vx, vy, vz), M_CHARCOAL, segs=8, rings=6)

    # ONE big rear turbine (horizontal cylinder, mauve-pink lip, dark fan)
    tz, ty0, ty1, tr = 0.60, 0.40, 1.00, 0.30
    add_cyl(bm, tr, tr + 0.02, ty1 - ty0, (0, (ty0 + ty1) / 2, tz), M_OLIVE, segs=36, rot_deg=(-90, 0, 0))
    add_torus(bm, tr + 0.02, 0.022, (0, 0.62, tz), M_COPPER, maj_seg=36, min_seg=8, rot_deg=(90, 0, 0))
    add_torus(bm, tr + 0.03, 0.024, (0, 0.80, tz), M_ORANGE, maj_seg=36, min_seg=8, rot_deg=(90, 0, 0))
    add_torus(bm, tr - 0.01, 0.065, (0, ty1 + 0.01, tz), M_ROSE, maj_seg=40, min_seg=14, rot_deg=(90, 0, 0))
    add_torus(bm, tr - 0.09, 0.022, (0, ty1 - 0.01, tz), M_ROSE_LIGHT, maj_seg=36, min_seg=8, rot_deg=(90, 0, 0))
    add_cyl(bm, tr - 0.05, tr - 0.05, 0.04, (0, ty1 - 0.06, tz), M_CHARCOAL, segs=36, rot_deg=(90, 0, 0))
    for i in range(10):  # fan blades
        a = 360.0 * i / 10
        bx = math.cos(math.radians(a)) * 0.13
        bz = math.sin(math.radians(a)) * 0.13
        add_box(bm, (0.17, 0.015, 0.05), (bx, ty1 - 0.08, tz + bz), M_CHROME, rot_deg=(0, -a, 0), bevel=0.006)
    add_sphere(bm, (0.07, 0.09, 0.07), (0, ty1 - 0.07, tz), M_CHARCOAL, segs=16, rings=10)

    # Shoulder sockets (dark discs where the arms plug in)
    for s in (-1, 1):
        add_sphere(bm, 0.14, (s * 0.52, -0.30, 0.56), M_CHARCOAL, segs=20, rings=14)
    # Hip sockets for rear legs
    for s in (-1, 1):
        add_sphere(bm, 0.11, (s * 0.34, 0.38, 0.30), M_CHARCOAL, segs=18, rings=12)


# ----------------------------------------------------------------------------------
# Arms (separate objects, origin at shoulder for animation)
# ----------------------------------------------------------------------------------
def shoulder_pos(s):
    return (s * 0.60, -0.30, 0.56)


def build_arm(bm, s):
    sh = Vector(shoulder_pos(s))
    elbow = Vector((s * 0.80, -0.56, 0.44))
    wrist = Vector((s * 0.84, -0.84, 0.28))
    fist_c = Vector((s * 0.85, -0.96, 0.17))

    # Shoulder ball + armored shoulder pad (olive) with orange band
    add_sphere(bm, 0.12, tuple(sh), M_CHARCOAL, segs=18, rings=12)
    add_sphere(bm, (0.17, 0.19, 0.16), (sh.x + s * 0.05, sh.y - 0.02, sh.z + 0.04), M_OLIVE, segs=24, rings=16)
    ellipse_ring(bm, 0.155, 0.175, 0.025, (sh.x + s * 0.05, sh.y - 0.02, sh.z - 0.01), M_ORANGE, segs=28)

    # Upper arm (piston) and elbow
    add_spline_tube(bm, [tuple(sh), tuple((sh + elbow) / 2), tuple(elbow)], [0.07, 0.065, 0.06], M_CHARCOAL, sides=12)
    add_sphere(bm, 0.085, tuple(elbow), M_CHARCOAL, segs=16, rings=10)

    # Forearm armour shell (olive) + orange cuff
    fa_dir = (wrist - elbow)
    fa_mid = (elbow + wrist) / 2
    pitch = math.degrees(math.atan2(-fa_dir.z, -fa_dir.y))
    add_box(bm, (0.20, 0.34, 0.20), tuple(fa_mid), M_OLIVE, rot_deg=(-pitch, 0, 0), bevel=0.06, segs=3)
    add_box(bm, (0.23, 0.07, 0.23), tuple(wrist + Vector((0, 0.03, 0.02))), M_ORANGE, rot_deg=(-pitch, 0, 0), bevel=0.03)

    # Heavy fist (dark olive) resting on the ground
    add_box(bm, (0.32, 0.30, 0.28), tuple(fist_c), M_OLIVE_DARK, bevel=0.07, segs=3)
    # Orange segmented fingers curled forward/down (4 fingers)
    for i in range(4):
        fx = fist_c.x + (i - 1.5) * 0.072
        add_box(bm, (0.064, 0.11, 0.12), (fx, fist_c.y - 0.15, fist_c.z + 0.02), M_ORANGE, bevel=0.022)
        add_box(bm, (0.060, 0.09, 0.08), (fx, fist_c.y - 0.13, fist_c.z - 0.10), M_ORANGE, bevel=0.02)
        add_sphere(bm, 0.024, (fx, fist_c.y - 0.21, fist_c.z + 0.05), M_COPPER, segs=10, rings=6)  # knuckle rivet
    # Thumb on the inner side
    add_box(bm, (0.08, 0.13, 0.09), (fist_c.x - s * 0.17, fist_c.y - 0.08, fist_c.z + 0.02), M_ORANGE,
            rot_deg=(0, 0, s * 20), bevel=0.025)
    # Copper back-plate on top of the fist
    add_box(bm, (0.22, 0.18, 0.03), (fist_c.x, fist_c.y + 0.01, fist_c.z + 0.145), M_COPPER, bevel=0.012)


# ----------------------------------------------------------------------------------
# Rear legs (separate objects, origin at hip)
# ----------------------------------------------------------------------------------
def hip_pos(s):
    return (s * 0.38, 0.38, 0.30)


def build_leg(bm, s):
    hip = Vector(hip_pos(s))
    ankle = Vector((s * 0.44, 0.44, 0.14))
    add_sphere(bm, 0.09, tuple(hip), M_CHARCOAL, segs=16, rings=10)
    add_cyl(bm, 0.11, 0.12, 0.16, tuple((hip + ankle) / 2 + Vector((0, 0, 0.02))), M_OLIVE, segs=20, rot_deg=(0, s * -18, 0))
    add_torus(bm, 0.12, 0.022, tuple((hip + ankle) / 2 - Vector((0, 0, 0.04))), M_ORANGE, maj_seg=22, min_seg=8,
              rot_deg=(0, s * -18, 0))
    # Mauve boot foot
    add_box(bm, (0.24, 0.36, 0.16), (ankle.x, ankle.y - 0.04, 0.09), M_BOOT, bevel=0.06, segs=3)
    add_box(bm, (0.25, 0.37, 0.04), (ankle.x, ankle.y - 0.04, 0.02), M_CHARCOAL, bevel=0.015)  # sole


# ----------------------------------------------------------------------------------
# Pilot Miao (chibi). Built in kart space, then re-centered on Socket_Driver.
# ----------------------------------------------------------------------------------
DRIVER_SOCKET = (0.0, 0.05, 0.84)


def build_pilot(bm):
    # Torso (lilac crop top) + skin midriff hint + neck
    add_sphere(bm, (0.16, 0.12, 0.15), (0, 0.06, 1.03), M_OUTFIT, segs=24, rings=16)
    add_cyl(bm, 0.13, 0.14, 0.12, (0, 0.07, 0.90), M_SKIN, segs=20)
    add_cyl(bm, 0.045, 0.05, 0.08, (0, 0.07, 1.18), M_SKIN, segs=14)
    # Lilac shoulder straps / sleeves
    for s in (-1, 1):
        add_sphere(bm, 0.06, (s * 0.15, 0.06, 1.10), M_OUTFIT, segs=14, rings=10)

    # Arms reaching to the steering wheel
    for s in (-1, 1):
        sh = (s * 0.16, 0.06, 1.09)
        el = (s * 0.19, -0.04, 0.99)
        hd = (s * 0.075, -0.17, 1.03)
        add_spline_tube(bm, [sh, el, hd], [0.04, 0.034, 0.03], M_SKIN, sides=12)
        add_sphere(bm, 0.038, hd, M_SKIN, segs=12, rings=8)

    # Head (big chibi head)
    hc = Vector((0.0, 0.04, 1.36))
    hr = 0.19
    add_sphere(bm, (hr, hr * 0.96, hr * 0.98), tuple(hc), M_SKIN, segs=28, rings=20)

    # Hair cap with a face window cut out at the front-lower part
    hb = bmesh.new()
    bmesh.ops.create_uvsphere(hb, u_segments=30, v_segments=20, radius=1.0)
    face_cut = [f for f in hb.faces
                if f.calc_center_median().y < -0.25 and f.calc_center_median().z < 0.42
                and abs(f.calc_center_median().x) < 0.82]
    bmesh.ops.delete(hb, geom=face_cut, context='FACES')
    for v in hb.verts:
        v.co = Vector((v.co.x * (hr + 0.018), v.co.y * (hr + 0.012) + 0.01, v.co.z * (hr + 0.02) + 0.012))
    # Solidify the cap slightly so the cut edge does not look paper-thin
    bmesh.ops.solidify(hb, geom=hb.faces[:], thickness=0.012)
    merge_part(bm, hb, M_HAIR, _xform(tuple(hc)), smooth=True)

    # Bangs: chunky locks over the forehead
    for i, bx in enumerate((-0.12, -0.06, 0.0, 0.06, 0.12)):
        drop = 0.035 if i in (1, 3) else 0.055
        add_sphere(bm, (0.05, 0.035, 0.07), (bx, hc.y - 0.165 + abs(bx) * 0.35, hc.z + 0.10 - drop * 0.5),
                   M_HAIR, segs=12, rings=8, rot_deg=(15, 0, -bx * 120))
    # Side locks framing the face
    for s in (-1, 1):
        add_spline_tube(bm, [(s * 0.17, hc.y - 0.08, hc.z + 0.05), (s * 0.18, hc.y - 0.10, hc.z - 0.07),
                             (s * 0.16, hc.y - 0.09, hc.z - 0.16)], [0.04, 0.032, 0.012], M_HAIR, sides=10)

    # Two high buns + pink hair ties + short pigtails
    for s in (-1, 1):
        bc = (s * 0.135, hc.y + 0.03, hc.z + 0.16)
        add_sphere(bm, 0.085, bc, M_HAIR, segs=18, rings=12)
        add_torus(bm, 0.07, 0.016, (bc[0] - s * 0.02, bc[1], bc[2] - 0.05), M_GLASSES, maj_seg=20, min_seg=8,
                  rot_deg=(0, s * 25, 0))
        add_spline_tube(bm, [(s * 0.19, bc[1] + 0.02, bc[2] - 0.02), (s * 0.25, bc[1] + 0.05, bc[2] - 0.12),
                             (s * 0.25, bc[1] + 0.07, bc[2] - 0.24)], [0.045, 0.035, 0.012], M_HAIR, sides=10)

    # Face: eyes, highlights, mouth
    for s in (-1, 1):
        ex, ez = s * 0.068, hc.z - 0.02
        ey = ellipsoid_surface_y((hr, hr * 0.96, hr * 0.98), tuple(hc), ex, ez) + 0.004
        add_sphere(bm, (0.026, 0.010, 0.036), (ex, ey, ez), M_EYE, segs=12, rings=8)
        add_sphere(bm, (0.008, 0.004, 0.008), (ex - 0.008, ey - 0.008, ez + 0.012), M_WHITE, segs=8, rings=6)
    my = ellipsoid_surface_y((hr, hr * 0.96, hr * 0.98), tuple(hc), 0.0, hc.z - 0.10) + 0.002
    add_sphere(bm, (0.018, 0.006, 0.008), (0, my, hc.z - 0.10), M_MOUTH, segs=10, rings=6)

    # Big round pink glasses (frames + light lenses + bridge + temples)
    gy = hc.y - hr * 0.96 - 0.025
    for s in (-1, 1):
        gc = (s * 0.068, gy, hc.z - 0.015)
        add_torus(bm, 0.052, 0.012, gc, M_GLASSES, maj_seg=24, min_seg=8, rot_deg=(90, 0, 0))
        add_cyl(bm, 0.048, 0.048, 0.004, gc, M_GLASS, segs=20, rot_deg=(90, 0, 0))
        add_spline_tube(bm, [(s * 0.118, gy + 0.01, hc.z - 0.01), (s * 0.18, hc.y - 0.06, hc.z),
                             (s * 0.19, hc.y + 0.02, hc.z)], 0.008, M_GLASSES, sides=6)
    add_cyl(bm, 0.008, 0.008, 0.04, (0, gy, hc.z - 0.005), M_GLASSES, segs=8, rot_deg=(0, 90, 0))


# ----------------------------------------------------------------------------------
# Podium (new, copied from Podium_10 mesh data -> recolored copy)
# ----------------------------------------------------------------------------------
def build_podium(coll, lib):
    src = bpy.data.objects.get("Podium_10_Chiguiro_Llanero")
    name = "Podium_11_Miao_Mech"
    if src is not None:
        mesh = src.data.copy()
        mesh.name = name + "_Mesh"
        swap = {"M_Cel_Paint_MillosBlue": lib[M_OLIVE], "M_Cel_Plasma_NitroBlue": bpy.data.materials.get(
            "M_Cel_Plasma_NitroFire") or lib[M_AMBER]}
        for i, m in enumerate(mesh.materials):
            if m and m.name in swap:
                mesh.materials[i] = swap[m.name]
        obj = bpy.data.objects.new(name, mesh)
        for mod in src.modifiers:
            if mod.type == 'SOLIDIFY':
                attach_toon_modifiers(obj, mod.thickness)
                obj.modifiers["ToonInkBorder"].material_offset = mod.material_offset
    else:
        bm = bmesh.new()
        add_cyl(bm, 1.55, 1.55, 0.12, (0, 0, 0.06), M_OLIVE, segs=48)
        obj = make_object(name, bm, lib, bpy.data.materials["M_Kart_Toon_Outline"], coll)
        return obj
    coll.objects.link(obj)
    obj.location = (ROOT_LOC[0], ROOT_LOC[1], 0.0)
    obj.rotation_euler = (0, 0, ROOT_ROT_Z)
    return obj


# ----------------------------------------------------------------------------------
def clear_own_collection():
    coll = bpy.data.collections.get(COLL_NAME)
    if coll is None:
        coll = bpy.data.collections.new(COLL_NAME)
        bpy.context.scene.collection.children.link(coll)
        return coll
    for obj in list(coll.objects):
        data = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if data is not None and data.users == 0 and isinstance(data, bpy.types.Mesh):
            bpy.data.meshes.remove(data)
    return coll


def build():
    coll = clear_own_collection()
    lib, mat_out = build_materials()

    root = make_empty(ROOT_NAME, coll, None, ROOT_LOC, size=0.5)
    root.rotation_euler = (0, 0, ROOT_ROT_Z)

    bm = bmesh.new()
    build_body(bm)
    body = make_object(ROOT_NAME + "_Body", bm, lib, mat_out, coll, parent=root)

    for s, side in ((-1, "L"), (1, "R")):
        bm = bmesh.new()
        build_arm(bm, s)
        make_object(ROOT_NAME + "_Arm_" + side, bm, lib, mat_out, coll, parent=root, pivot=shoulder_pos(s))
        bm = bmesh.new()
        build_leg(bm, s)
        make_object(ROOT_NAME + "_Leg_" + side, bm, lib, mat_out, coll, parent=root, pivot=hip_pos(s))

    sock_driver = make_empty(ROOT_NAME + "_Socket_Driver", coll, root, DRIVER_SOCKET)
    bm = bmesh.new()
    build_pilot(bm)
    make_object("Miao_Pilot", bm, lib, mat_out, coll, parent=sock_driver, pivot=DRIVER_SOCKET, outline=0.006)
    # make_object sets location = pivot; pilot is parented to the socket, so its local offset is 0
    bpy.data.objects["Miao_Pilot"].location = (0, 0, 0)

    make_empty(ROOT_NAME + "_Socket_Rear_Turbo", coll, root, (0.0, 1.04, 0.60))
    make_empty(ROOT_NAME + "_Socket_Front_Prop", coll, root, (0.0, -0.80, 0.40))
    make_empty(ROOT_NAME + "_Socket_Topper", coll, root, (0.0, 0.45, 1.22))
    make_empty(ROOT_NAME + "_Socket_Fist_L", coll, root, (-0.85, -0.96, 0.03))
    make_empty(ROOT_NAME + "_Socket_Fist_R", coll, root, (0.85, -0.96, 0.03))
    make_empty(ROOT_NAME + "_Socket_Foot_L", coll, root, (-0.44, 0.40, 0.0))
    make_empty(ROOT_NAME + "_Socket_Foot_R", coll, root, (0.44, 0.40, 0.0))

    build_podium(coll, lib)

    tris = 0
    for o in coll.objects:
        if o.type == 'MESH':
            tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print("Miao Mech-Kart built:", len(coll.objects), "objects, ~%d tris (before outline)" % tris)
    return root
