"""
Fluid Automotive & Organic BMesh Sculpting Engine for Kart Wars Colombia.
Provides Catmull-Rom spline lofts, parallel-transport curved 3D tubes, cambered V-swept
racing wings, arched wheel fenders, revolved rounded-shoulder tires, multi-slot Cel-Shader
material packing, and the 10 Colombian Cultural Wheel builders.
"""
import math
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

from kart_cel_materials import (
    MAT_MILLOS_BLUE, MAT_SANTAFE_RED, MAT_SANTAFE_MANE, MAT_YIPAO_GREEN,
    MAT_CHIVA_YELLOW, MAT_MARIMONDA_MAG, MAT_MARIMONDA_GRN, MAT_MARIMONDA_CYN,
    MAT_WRAPPER_ORANGE, MAT_TRANSMI_RED, MAT_TRANSMI_YELLOW,
    MAT_SILLETA_BLUE, MAT_SILLETA_CREAM, MAT_PURE_WHITE, MAT_MATTE_CHARCOAL,
    MAT_CHROME, MAT_GOLD_BRASS, MAT_MUISCA_GOLD, MAT_COPPER_GRECA,
    MAT_TIRE_RUBBER, MAT_WHITEWALL, MAT_SEAT_DARK, MAT_SADDLE_TAN,
    MAT_WOOD_PAISA, MAT_BURLAP_CAFE, MAT_VUELTIAO_WEAVE, MAT_CHIVA_FILETEADO,
    MAT_MILLOS_CHECK, MAT_HAZARD_STRIPE, MAT_CHOCO_GLAZE, MAT_SPONGE_CAKE,
    MAT_EMPANADA_CRUST, MAT_CAPYBARA_FUR, MAT_CAPYBARA_SNOUT,
    MAT_ORCHID_PURPLE, MAT_HUMMINGBIRD, MAT_PLANTAIN_GREEN,
    MAT_GLASS_TOON, MAT_PINK_SODA, MAT_EMERALD_GLOW,
    MAT_NITRO_BLUE, MAT_NITRO_FIRE, MAT_HEADLIGHT, MAT_TAILLIGHT, MAT_LED_AMBER,
    build_kart_cel_material_library,
)


def get_or_create_collection(name, parent=None):
    col = bpy.data.collections.get(name)
    if not col:
        col = bpy.data.collections.new(name)
        (parent or bpy.context.scene.collection).children.link(col)
    return col


def _catmull_rom_1d(p0, p1, p2, p3, t):
    t2 = t * t
    t3 = t2 * t
    return 0.5 * (
        (2.0 * p1)
        + (-p0 + p2) * t
        + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
        + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
    )


def sample_catmull_rom_tuples(ctrl_list, samples_per_seg=5, closed=False):
    """Interpolates a list of N-tuples smoothly using Catmull-Rom splines."""
    n = len(ctrl_list)
    if n < 2:
        return list(ctrl_list)
    dim = len(ctrl_list[0])
    out = []
    seg_count = n if closed else n - 1
    for i in range(seg_count):
        if closed:
            p0 = ctrl_list[(i - 1) % n]
            p1 = ctrl_list[i % n]
            p2 = ctrl_list[(i + 1) % n]
            p3 = ctrl_list[(i + 2) % n]
        else:
            p0 = ctrl_list[0] if i == 0 else ctrl_list[i - 1]
            p1 = ctrl_list[i]
            p2 = ctrl_list[i + 1]
            p3 = ctrl_list[-1] if i + 2 >= n else ctrl_list[i + 2]
        steps = samples_per_seg
        for s in range(steps):
            t = s / float(steps)
            out.append(tuple(_catmull_rom_1d(p0[d], p1[d], p2[d], p3[d], t) for d in range(dim)))
    if not closed:
        out.append(tuple(float(v) for v in ctrl_list[-1]))
    return out


def merge_part(bm_dst, bm_part, mat_id, matrix=None, smooth=True):
    if matrix is not None:
        bmesh.ops.transform(bm_part, matrix=matrix, verts=bm_part.verts)
    bmesh.ops.recalc_face_normals(bm_part, faces=bm_part.faces)
    uv_layer = bm_part.loops.layers.uv.verify()
    for f in bm_part.faces:
        f.material_index = int(mat_id)
        f.smooth = smooth
        n = f.normal
        anx, any_, anz = abs(n.x), abs(n.y), abs(n.z)
        for lp in f.loops:
            co = lp.vert.co
            if anz >= anx and anz >= any_:
                lp[uv_layer].uv = (co.x, co.y)
            elif anx >= any_:
                lp[uv_layer].uv = (co.y, co.z)
            else:
                lp[uv_layer].uv = (co.x, co.z)
    tmp = bpy.data.meshes.new("_tmp_kart_part")
    bm_part.to_mesh(tmp)
    bm_part.free()
    bm_dst.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)


def _xform(center, rot_deg=(0, 0, 0)):
    return Matrix.Translation(Vector(center)) @ Euler(tuple(math.radians(a) for a in rot_deg)).to_matrix().to_4x4()


def add_box(bm_dst, size, center, mat_id, rot_deg=(0, 0, 0), taper_top=1.0, taper_front=1.0, bevel=0.022, segs=2, smooth=True):
    """Rounded automotive box with multi-segment beveled edges so Cel-Shading & Outlines stay crisp."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    for v in bm.verts:
        x, y, z = v.co.x * sx, v.co.y * sy, v.co.z * sz
        if z > 0 and taper_top != 1.0:
            x *= taper_top
            y *= (0.5 + 0.5 * taper_top)
        if y < 0 and taper_front != 1.0:
            x *= taper_front
        v.co = Vector((x, y, z))
    eff_bev = bevel if bevel > 0.0 else min(sx, sy, sz) * 0.14
    eff_bev = min(eff_bev, min(sx, sy, sz) * 0.34)
    if eff_bev > 1e-4:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=eff_bev, segments=max(2, segs), affect='EDGES')
    merge_part(bm_dst, bm, mat_id, _xform(center, rot_deg), smooth=smooth)


def add_cyl(bm_dst, radius1, radius2, depth, center, mat_id, segs=22, rot_deg=(0, 0, 0), bevel_cap=None, smooth=True):
    """Beveled-cap cylinder/cone preventing 90-degree flat-cap normal artifacts under Cel-Shading."""
    bm = bmesh.new()
    segs = max(12, segs)
    bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=segs,
        radius1=max(0.001, radius1), radius2=max(0.001, radius2), depth=depth
    )
    b_off = bevel_cap if bevel_cap is not None else min(min(radius1, radius2), depth) * 0.14
    b_off = min(b_off, min(max(0.002, min(radius1, radius2)), depth) * 0.32)
    if b_off > 1e-4:
        cap_edges = [e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4]
        if cap_edges:
            bmesh.ops.bevel(bm, geom=cap_edges, offset=b_off, segments=2, affect='EDGES')
    merge_part(bm_dst, bm, mat_id, _xform(center, rot_deg), smooth=smooth)


def add_sphere(bm_dst, radius_xyz, center, mat_id, segs=20, rings=14, rot_deg=(0, 0, 0), smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=max(8, segs), v_segments=max(6, rings), radius=1.0)
    rx, ry, rz = radius_xyz if isinstance(radius_xyz, (tuple, list)) else (radius_xyz, radius_xyz, radius_xyz)
    for v in bm.verts:
        v.co = Vector((v.co.x * rx, v.co.y * ry, v.co.z * rz))
    merge_part(bm_dst, bm, mat_id, _xform(center, rot_deg), smooth=smooth)


def add_faceted_gem(bm_dst, radius_xyz, center, mat_id, sides=8, rot_deg=(0, 0, 0)):
    """Crisp flat-faceted octagon Muzo Emerald crystal so Cel-Shading flashes distinct jewel facets!"""
    bm = bmesh.new()
    rx, ry, rz = radius_xyz if isinstance(radius_xyz, (tuple, list)) else (radius_xyz, radius_xyz, radius_xyz)
    stations = [
        (-0.85 * rz, 0.25),
        (-0.20 * rz, 1.00),
        ( 0.35 * rz, 0.92),
        ( 0.95 * rz, 0.48),
    ]
    rings = []
    for zc, sc in stations:
        ring = []
        for k in range(sides):
            a = 2.0 * math.pi * (k + 0.5) / sides
            ring.append(bm.verts.new((math.cos(a) * rx * sc, math.sin(a) * ry * sc, zc)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(sides):
            nk = (k + 1) % sides
            bm.faces.new((rings[i][k], rings[i][nk], rings[i + 1][nk], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    merge_part(bm_dst, bm, mat_id, _xform(center, rot_deg), smooth=False)


def add_torus(bm_dst, major_r, minor_r, center, mat_id, maj_seg=28, min_seg=12, rot_deg=(0, 0, 0), scale_xyz=(1, 1, 1)):
    bm = bmesh.new()
    for i in range(maj_seg):
        a = 2.0 * math.pi * i / maj_seg
        ca, sa = math.cos(a), math.sin(a)
        for j in range(min_seg):
            b = 2.0 * math.pi * j / min_seg
            r = major_r + minor_r * math.cos(b)
            z = minor_r * math.sin(b)
            bm.verts.new(((r * ca) * scale_xyz[0], (r * sa) * scale_xyz[1], z * scale_xyz[2]))
    bm.verts.ensure_lookup_table()
    for i in range(maj_seg):
        ni = (i + 1) % maj_seg
        for j in range(min_seg):
            nj = (j + 1) % min_seg
            bm.faces.new((
                bm.verts[i * min_seg + j],
                bm.verts[ni * min_seg + j],
                bm.verts[ni * min_seg + nj],
                bm.verts[i * min_seg + nj],
            ))
    merge_part(bm_dst, bm, mat_id, _xform(center, rot_deg), smooth=True)


def add_spline_loft(
    bm_dst,
    ctrl_sections,
    mat_id,
    samples_per_seg=5,
    ring_pts=24,
    power=0.80,
    flat_bottom=0.35,
    cap_ends=True,
    rot_deg=(0, 0, 0),
    center=(0, 0, 0),
):
    """
    Catmull-Rom smooth multi-station automotive hull loft!
    ctrl_sections: list of (cx, cy, cz, rx, rz) control stations.
    Automatically adds smooth rounded nose & tail bevel caps!
    """
    norm_ctrl = [tuple(float(x) for x in s[:5]) for s in ctrl_sections]
    sampled = sample_catmull_rom_tuples(norm_ctrl, samples_per_seg=samples_per_seg, closed=False)

    # Prepend & append smooth rounded dome tip rings if capped
    if cap_ends and len(sampled) >= 2:
        c0 = sampled[0]
        c1 = sampled[1]
        dy0 = c0[1] - c1[1]
        dz0 = c0[2] - c1[2]
        cn = sampled[-1]
        cp = sampled[-2]
        dyn = cn[1] - cp[1]
        dzn = cn[2] - cp[2]
        front_caps = [
            (c0[0], c0[1] + dy0 * 0.45, c0[2] + dz0 * 0.45, max(0.004, c0[3] * 0.25), max(0.004, c0[4] * 0.25)),
            (c0[0], c0[1] + dy0 * 0.22, c0[2] + dz0 * 0.22, max(0.006, c0[3] * 0.68), max(0.006, c0[4] * 0.68)),
        ]
        back_caps = [
            (cn[0], cn[1] + dyn * 0.22, cn[2] + dzn * 0.22, max(0.006, cn[3] * 0.68), max(0.006, cn[4] * 0.68)),
            (cn[0], cn[1] + dyn * 0.45, cn[2] + dzn * 0.45, max(0.004, cn[3] * 0.25), max(0.004, cn[4] * 0.25)),
        ]
        sampled = front_caps + sampled + back_caps

    bm = bmesh.new()
    rings = []
    for (cx, cy, cz, rx, rz) in sampled:
        rx = max(0.003, rx)
        rz = max(0.003, rz)
        ring = []
        for k in range(ring_pts):
            ang = 2.0 * math.pi * k / ring_pts
            ca, sa = math.cos(ang), math.sin(ang)
            px = cx + math.copysign(abs(ca) ** power, ca) * rx
            sz_val = math.copysign(abs(sa) ** power, sa)
            if sz_val < 0.0 and flat_bottom > 0.0:
                sz_val *= (1.0 - flat_bottom * 0.45)
            pz = cz + sz_val * rz
            ring.append(bm.verts.new((px, cy, pz)))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r1, r2 = rings[i], rings[i + 1]
        for k in range(ring_pts):
            nk = (k + 1) % ring_pts
            bm.faces.new((r1[k], r1[nk], r2[nk], r2[k]))

    if cap_ends and len(rings) >= 2:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])

    merge_part(bm_dst, bm, mat_id, _xform(center, rot_deg), smooth=True)


def add_spline_tube(
    bm_dst,
    ctrl_pts,
    radii,
    mat_id,
    samples_per_seg=5,
    sides=14,
    closed=False,
    cap_ends=True,
    scale_profile=(1.0, 1.0),
):
    """
    Smooth 3D Catmull-Rom curved tubular pipe/horn/trunk/rollcage/exhaust builder
    using twist-free parallel-transport frames!
    """
    if isinstance(radii, (int, float)):
        r_list = [float(radii)] * len(ctrl_pts)
    else:
        r_list = [float(r) for r in radii]
    packed = [(p[0], p[1], p[2], r_list[i]) for i, p in enumerate(ctrl_pts)]
    sampled = sample_catmull_rom_tuples(packed, samples_per_seg=samples_per_seg, closed=closed)
    n = len(sampled)
    if n < 2:
        return

    pts = [Vector((s[0], s[1], s[2])) for s in sampled]
    rads = [max(0.002, s[3]) for s in sampled]

    # Compute tangents
    tangents = []
    for i in range(n):
        if closed:
            t = pts[(i + 1) % n] - pts[(i - 1) % n]
        elif i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        if t.length < 1e-6:
            t = Vector((0, 1, 0))
        tangents.append(t.normalized())

    # Parallel transport frame initialization
    t0 = tangents[0]
    ref = Vector((0, 0, 1)) if abs(t0.z) < 0.9 else Vector((1, 0, 0))
    nrm = (ref - t0 * ref.dot(t0)).normalized()

    bm = bmesh.new()
    rings = []
    sx, sy = scale_profile
    for i in range(n):
        ti = tangents[i]
        if i > 0:
            prev_t = tangents[i - 1]
            axis = prev_t.cross(ti)
            if axis.length > 1e-6:
                ang = math.acos(max(-1.0, min(1.0, prev_t.dot(ti))))
                rot_m = Matrix.Rotation(ang, 3, axis.normalized())
                nrm = (rot_m @ nrm).normalized()
        nrm = (nrm - ti * nrm.dot(ti)).normalized()
        binrm = ti.cross(nrm).normalized()

        ring = []
        r = rads[i]
        for k in range(sides):
            a = 2.0 * math.pi * k / sides
            offset = nrm * (math.cos(a) * r * sx) + binrm * (math.sin(a) * r * sy)
            ring.append(bm.verts.new(pts[i] + offset))
        rings.append(ring)

    seg_cnt = n if closed else n - 1
    for i in range(seg_cnt):
        r1 = rings[i]
        r2 = rings[(i + 1) % n]
        for k in range(sides):
            nk = (k + 1) % sides
            bm.faces.new((r1[k], r1[nk], r2[nk], r2[k]))

    if not closed and cap_ends:
        # Smooth rounded end-domes
        p_start = pts[0] - tangents[0] * (rads[0] * 0.35)
        v_s = bm.verts.new(p_start)
        for k in range(sides):
            nk = (k + 1) % sides
            bm.faces.new((v_s, rings[0][nk], rings[0][k]))

        p_end = pts[-1] + tangents[-1] * (rads[-1] * 0.35)
        v_e = bm.verts.new(p_end)
        for k in range(sides):
            nk = (k + 1) % sides
            bm.faces.new((rings[-1][k], rings[-1][nk], v_e))

    merge_part(bm_dst, bm, mat_id, smooth=True)


def add_wheel_arch_fender(
    bm_dst,
    center,
    arch_radius,
    width_x,
    thickness,
    mat_id,
    ang_start_deg=-15.0,
    ang_end_deg=195.0,
    steps=18,
    flare_lip=0.022,
):
    """
    Smooth partial-arc (180-210 deg) rounded wheel-arch fender with rolled outer lip!
    Follows the top & sides of the wheel without cutting below the floorpan.
    """
    bm = bmesh.new()
    cx, cy, cz = center
    hx = width_x * 0.5
    # 6-point rounded arch cross-section in (X, radial) plane
    prof = [
        (-hx, -flare_lip),
        (-hx - 0.01, thickness * 0.5),
        (-hx * 0.65, thickness),
        ( hx * 0.65, thickness),
        ( hx + 0.01, thickness * 0.5),
        ( hx, -flare_lip),
        ( hx * 0.65, 0.0),
        (-hx * 0.65, 0.0),
    ]
    np = len(prof)
    rings = []
    for s in range(steps + 1):
        t = s / float(steps)
        ang = math.radians(ang_start_deg + (ang_end_deg - ang_start_deg) * t)
        ca, sa = math.cos(ang), math.sin(ang)
        ring = []
        for (px, pr) in prof:
            rr = arch_radius + pr
            ring.append(bm.verts.new((cx + px, cy - ca * rr, cz + sa * rr)))
        rings.append(ring)

    for i in range(steps):
        r1, r2 = rings[i], rings[i + 1]
        for k in range(np):
            nk = (k + 1) % np
            bm.faces.new((r1[k], r1[nk], r2[nk], r2[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    merge_part(bm_dst, bm, mat_id, smooth=True)


def add_swept_wing(
    bm_dst,
    span,
    chord_root,
    chord_tip,
    sweep_y,
    dihedral_z,
    thickness,
    center,
    mat_id,
    pitch_deg=8.0,
    span_steps=14,
):
    """
    Cambered V-swept aerodynamic front splitter or rear spoiler wing with smooth airfoil profile!
    """
    bm = bmesh.new()
    cx, cy, cz = center
    pitch = math.radians(pitch_deg)
    cp, sp = math.cos(pitch), math.sin(pitch)

    # Smooth 10-point airfoil section in normalized (-0.5..+0.5 chord, thickness)
    airfoil = [
        (-0.50,  0.00),
        (-0.42,  0.48),
        (-0.15,  0.62),
        ( 0.22,  0.42),
        ( 0.50,  0.08),
        ( 0.50, -0.08),
        ( 0.20, -0.24),
        (-0.15, -0.34),
        (-0.42, -0.28),
    ]
    na = len(airfoil)
    rings = []
    for i in range(span_steps + 1):
        u = -1.0 + 2.0 * i / float(span_steps)  # -1 (left tip) .. 0 (center) .. +1 (right tip)
        au = abs(u) ** 1.15
        x = u * (span * 0.5)
        chord = chord_root * (1.0 - au) + chord_tip * au
        y_off = sweep_y * au
        z_off = dihedral_z * au
        th = thickness * (1.0 - 0.22 * au)
        ring = []
        for (ac, at) in airfoil:
            ly = ac * chord
            lz = at * th
            ry = ly * cp - lz * sp
            rz = ly * sp + lz * cp
            ring.append(bm.verts.new((cx + x, cy + y_off + ry, cz + z_off + rz)))
        rings.append(ring)

    for i in range(span_steps):
        r1, r2 = rings[i], rings[i + 1]
        for k in range(na):
            nk = (k + 1) % na
            bm.faces.new((r1[k], r1[nk], r2[nk], r2[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    merge_part(bm_dst, bm, mat_id, smooth=True)


def add_revolved_profile_x(bm_dst, profile_xr, mat_id, segs=32, center=(0, 0, 0)):
    """
    Revolves a 2D closed profile [(x0, r0), (x1, r1), ...] around the X-axis.
    Ideal for silky-smooth rounded-shoulder racing tires & concave alloy rims!
    """
    bm = bmesh.new()
    cx, cy, cz = center
    np = len(profile_xr)
    rings = []
    for i in range(segs):
        a = 2.0 * math.pi * i / segs
        ca, sa = math.cos(a), math.sin(a)
        ring = []
        for (px, pr) in profile_xr:
            ring.append(bm.verts.new((cx + px, cy + ca * pr, cz + sa * pr)))
        rings.append(ring)

    for i in range(segs):
        r1 = rings[i]
        r2 = rings[(i + 1) % segs]
        for k in range(np):
            nk = (k + 1) % np
            bm.faces.new((r1[k], r2[k], r2[nk], r1[nk]))
    merge_part(bm_dst, bm, mat_id, smooth=True)


def finalize_toon_mesh(name, bm, mat_lib, mat_outline, outline_thickness=0.0085):
    """
    Packs ONLY the Cel-Shaded material slots actually used by `bm` plus M_Kart_Toon_Outline
    at the final slot, storing `toon_outline_offset` on the mesh so SOLIDIFY outlines every face!
    """
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    used_ids = sorted({f.material_index for f in bm.faces})
    if not used_ids:
        used_ids = [MAT_MATTE_CHARCOAL]
    remap = {mid: slot for slot, mid in enumerate(used_ids)}
    for f in bm.faces:
        f.material_index = remap[f.material_index]

    mesh = bpy.data.meshes.get(name) or bpy.data.meshes.new(name)
    # IMPORTANT: assign material slots BEFORE writing geometry, because
    # mesh.materials.clear() resets every polygon's material_index to 0.
    mesh.materials.clear()
    for mid in used_ids:
        mesh.materials.append(mat_lib[mid])
    mesh.materials.append(mat_outline)
    bm.to_mesh(mesh)
    bm.free()

    mesh["toon_outline_offset"] = len(used_ids)
    mesh["default_outline_thickness"] = outline_thickness
    return mesh


def attach_toon_modifiers(obj, outline_thickness=None):
    solid = obj.modifiers.get("ToonInkBorder") or obj.modifiers.new("ToonInkBorder", 'SOLIDIFY')
    th = outline_thickness if outline_thickness is not None else obj.data.get("default_outline_thickness", 0.008)
    solid.thickness = th
    solid.offset = 1.0
    solid.use_flip_normals = True
    solid.use_even_offset = False
    solid.use_rim = False
    solid.use_quality_normals = True
    solid.material_offset = int(obj.data.get("toon_outline_offset", max(1, len(obj.data.materials) - 1)))


def setup_garage_scene_and_cel_materials():
    bpy.ops.wm.read_homefile(use_empty=True)
    scene = bpy.context.scene

    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            pass
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    scene.view_settings.exposure = 0.0
    scene.render.use_freestyle = False
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 1080

    # Enable crisp EEVEE Raytracing / Ambient Occlusion if available
    if hasattr(scene, "eevee"):
        if hasattr(scene.eevee, "taa_render_samples"):
            scene.eevee.taa_render_samples = 64

    # World: Crisp Blueprint-Showroom Cobalt Ambient
    world = bpy.data.worlds.new("KartGarageWorld")
    scene.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.06, 0.22, 0.42, 1.0)
    bg.inputs[1].default_value = 0.30

    col_stage = get_or_create_collection("00_Customization_Garage_Stage")

    # Key Sun + Rim Sun tuned specifically to drive 3-band Cel-Shading & Cartoon Specular!
    sun_data = bpy.data.lights.new("Cel_Garage_Sun", 'SUN')
    sun_data.energy = 2.85
    sun_data.angle = math.radians(0.5)
    sun_obj = bpy.data.objects.new("Cel_Garage_Sun", sun_data)
    sun_obj.location = (5.5, -7.5, 9.5)
    sun_obj.rotation_euler = (math.radians(44.0), math.radians(16.0), math.radians(26.0))
    col_stage.objects.link(sun_obj)

    fill_data = bpy.data.lights.new("Cel_Garage_Fill", 'SUN')
    fill_data.energy = 0.48
    fill_data.color = (0.75, 0.88, 1.0)
    fill_obj = bpy.data.objects.new("Cel_Garage_Fill", fill_data)
    fill_obj.location = (-5.0, 6.0, 5.0)
    fill_obj.rotation_euler = (math.radians(58.0), 0.0, math.radians(-142.0))
    col_stage.objects.link(fill_obj)

    mat_lib, mat_out = build_kart_cel_material_library()

    # Stylized Blueprint Grid Garage Floor (Procedural Blender Grid Shader!)
    mat_floor = bpy.data.materials.new("M_Garage_Blueprint_GridFloor")
    mat_floor.use_nodes = True
    ntf = mat_floor.node_tree
    ntf.nodes.clear()
    fo = ntf.nodes.new("ShaderNodeOutputMaterial")
    fb = ntf.nodes.new("ShaderNodeBsdfPrincipled")
    fb.inputs["Roughness"].default_value = 0.32
    tc = ntf.nodes.new("ShaderNodeTexCoord")
    w1 = ntf.nodes.new("ShaderNodeTexWave")
    w1.bands_direction = 'X'
    w1.inputs["Scale"].default_value = 0.55
    w2 = ntf.nodes.new("ShaderNodeTexWave")
    w2.bands_direction = 'Y'
    w2.inputs["Scale"].default_value = 0.55
    mx = ntf.nodes.new("ShaderNodeMath")
    mx.operation = 'MAXIMUM'
    cr = ntf.nodes.new("ShaderNodeValToRGB")
    cr.color_ramp.interpolation = 'CONSTANT'
    cr.color_ramp.elements[0].position = 0.0
    cr.color_ramp.elements[0].color = (0.045, 0.17, 0.33, 1.0)
    cr.color_ramp.elements[1].position = 0.985
    cr.color_ramp.elements[1].color = (0.09, 0.32, 0.56, 1.0)
    ntf.links.new(tc.outputs["Object"], w1.inputs["Vector"])
    ntf.links.new(tc.outputs["Object"], w2.inputs["Vector"])
    ntf.links.new(w1.outputs["Factor"], mx.inputs[0])
    ntf.links.new(w2.outputs["Factor"], mx.inputs[1])
    ntf.links.new(mx.outputs["Value"], cr.inputs["Fac"])
    ntf.links.new(cr.outputs["Color"], fb.inputs["Base Color"])
    ntf.links.new(fb.outputs["BSDF"], fo.inputs["Surface"])

    bm_fl = bmesh.new()
    bmesh.ops.create_grid(bm_fl, x_segments=16, y_segments=10, size=22.0)
    for v in bm_fl.verts:
        v.co.x *= 1.35
        v.co.z = -0.01
    fl_mesh = bpy.data.meshes.new("Garage_Showroom_Floor_Mesh")
    bm_fl.to_mesh(fl_mesh)
    bm_fl.free()
    fl_mesh.materials.append(mat_floor)
    fl_obj = bpy.data.objects.new("Garage_Showroom_Floor", fl_mesh)
    col_stage.objects.link(fl_obj)

    return mat_lib, mat_out


def build_all_10_wheel_meshes(mat_lib, mat_out):
    """
    Builds 10 fluid, rounded-shoulder, multi-material Cel-Shaded Colombian Wheel Meshes.
    Standardized socket coordinate frame:
      - Origin at (0, 0, 0), spin axis = X, decorative rim face on +X
      - Outer radius = 0.25m, width = 0.22m
    """
    wheels = {}

    def add_sculpted_tire_and_barrel(
        bm,
        rim_lip_mat=MAT_CHROME,
        dish_mat=MAT_MATTE_CHARCOAL,
        sidewall_ring_mat=None,
        r_out=0.25,
        width=0.22,
        chevron_lugs=0,
    ):
        hw = width * 0.5
        # Smooth 12-point crowned tire cross-section revolved 32 segments around X!
        tire_prof = [
            (-hw * 0.72, r_out * 0.63),
            (-hw * 0.94, r_out * 0.70),
            (-hw * 1.02, r_out * 0.83),
            (-hw * 0.96, r_out * 0.95),
            (-hw * 0.74, r_out * 0.995),
            ( 0.00,      r_out * 1.005),
            ( hw * 0.74, r_out * 0.995),
            ( hw * 0.96, r_out * 0.95),
            ( hw * 1.02, r_out * 0.83),
            ( hw * 0.94, r_out * 0.70),
            ( hw * 0.72, r_out * 0.63),
            ( 0.00,      r_out * 0.62),
        ]
        add_revolved_profile_x(bm, tire_prof, MAT_TIRE_RUBBER, segs=32)

        # Optional Whitewall or Pinstripe Sidewall Ring on +X outer tire cheek
        if sidewall_ring_mat is not None:
            sw_prof = [
                (hw * 0.94, r_out * 0.66),
                (hw * 1.03, r_out * 0.73),
                (hw * 1.03, r_out * 0.85),
                (hw * 0.95, r_out * 0.88),
            ]
            add_revolved_profile_x(bm, sw_prof, sidewall_ring_mat, segs=32)

        # Deep Concave Alloy Rim Barrel + Outer Lip Flange
        rim_prof = [
            (-hw * 0.72, r_out * 0.62),
            ( hw * 0.65, r_out * 0.62),
            ( hw * 0.92, r_out * 0.66),
            ( hw * 0.96, r_out * 0.63),
            ( hw * 0.70, r_out * 0.56),
            ( hw * 0.32, r_out * 0.54),
            ( hw * 0.30, r_out * 0.22),
            (-hw * 0.65, r_out * 0.22),
        ]
        add_revolved_profile_x(bm, rim_prof, rim_lip_mat, segs=32)
        # Inner Brake Disc / Dark Hub Dish
        add_cyl(bm, r_out * 0.50, r_out * 0.50, 0.025, (0.042, 0, 0), dish_mat, segs=24, rot_deg=(0, 90, 0))

        # Sculpted Off-Road Chevron Shoulder Lugs (when chevron_lugs > 0)
        if chevron_lugs > 0:
            for k in range(chevron_lugs):
                a = 2.0 * math.pi * k / chevron_lugs
                deg = -math.degrees(a)
                ca, sa = math.cos(a), math.sin(a)
                side = 1 if (k % 2 == 0) else -1
                add_box(
                    bm,
                    (width * 0.44, 0.042, 0.022),
                    (side * width * 0.20, ca * (r_out - 0.004), sa * (r_out - 0.004)),
                    MAT_TIRE_RUBBER,
                    rot_deg=(deg, side * 16.0, 0),
                    bevel=0.006,
                )

    # 01 Millonarios: Stadium Hex Tire + Chrome Lip + Royal Blue/White 5-Star Racing Rim
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_CHROME, dish_mat=MAT_MILLOS_BLUE)
    for k in range(5):
        ang = k * 72.0
        rad = math.radians(ang)
        add_box(bm, (0.028, 0.036, 0.135), (0.078, math.sin(rad) * 0.072, math.cos(rad) * 0.072), MAT_PURE_WHITE, rot_deg=(-ang, 6, 0), taper_top=0.48, bevel=0.006)
    add_cyl(bm, 0.048, 0.038, 0.036, (0.088, 0, 0), MAT_MILLOS_BLUE, segs=18, rot_deg=(0, 90, 0))
    add_cyl(bm, 0.024, 0.018, 0.042, (0.094, 0, 0), MAT_GOLD_BRASS, segs=12, rot_deg=(0, 90, 0))
    wheels[1] = finalize_toon_mesh("Wheel_01_Millonarios_Estadio", bm, mat_lib, mat_out, 0.006)

    # 02 Santa Fe: Cardinal Red Sidewall Pinstripe + 5 Curved Golden Lion-Claw Spokes
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_GOLD_BRASS, dish_mat=MAT_MATTE_CHARCOAL, sidewall_ring_mat=MAT_SANTAFE_RED)
    for k in range(5):
        ang = k * 72.0
        for sub in (-9.0, 9.0):
            rad = math.radians(ang + sub)
            add_box(bm, (0.026, 0.024, 0.132), (0.078, math.sin(rad) * 0.074, math.cos(rad) * 0.074), MAT_GOLD_BRASS, rot_deg=(-(ang + sub * 1.7), 7, 0), taper_top=0.35, bevel=0.005)
    add_cyl(bm, 0.048, 0.040, 0.038, (0.088, 0, 0), MAT_SANTAFE_RED, segs=18, rot_deg=(0, 90, 0))
    add_sphere(bm, (0.018, 0.026, 0.026), (0.104, 0, 0), MAT_GOLD_BRASS, segs=14, rings=10)
    wheels[2] = finalize_toon_mesh("Wheel_02_SantaFe_Garra", bm, mat_lib, mat_out, 0.006)

    # 03 Café Yipao: Rugged Off-Road Chevron Tire + Stamped Red/Yellow Willys Steel Dish Rim
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_CHIVA_YELLOW, dish_mat=MAT_SANTAFE_RED, chevron_lugs=16)
    add_torus(bm, 0.115, 0.020, (0.075, 0, 0), MAT_SANTAFE_RED, maj_seg=24, min_seg=10, rot_deg=(0, 90, 0))
    add_cyl(bm, 0.056, 0.046, 0.042, (0.084, 0, 0), MAT_YIPAO_GREEN, segs=18, rot_deg=(0, 90, 0))
    for k in range(6):
        a = 2.0 * math.pi * k / 6
        add_cyl(bm, 0.011, 0.011, 0.025, (0.088, math.cos(a) * 0.082, math.sin(a) * 0.082), MAT_GOLD_BRASS, segs=10, rot_deg=(0, 90, 0))
    wheels[3] = finalize_toon_mesh("Wheel_03_Yipao_GranoCafe", bm, mat_lib, mat_out, 0.006)

    # 04 Chiva Rumbera: Classic Whitewall + Chrome Ring + Folkloric 8-Point Starburst Hubcap
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_CHROME, dish_mat=MAT_MILLOS_BLUE, sidewall_ring_mat=MAT_WHITEWALL)
    add_sphere(bm, (0.036, 0.138, 0.138), (0.074, 0, 0), MAT_CHIVA_FILETEADO, segs=24, rings=14)
    for k in range(8):
        add_box(bm, (0.020, 0.028, 0.122), (0.094, 0, 0), MAT_CHIVA_YELLOW, rot_deg=(k * 45.0, 0, 0), taper_top=0.30, bevel=0.004)
    add_sphere(bm, (0.024, 0.042, 0.042), (0.104, 0, 0), MAT_SANTAFE_RED, segs=14, rings=10)
    wheels[4] = finalize_toon_mesh("Wheel_04_Chiva_Fileteada", bm, mat_lib, mat_out, 0.006)

    # 05 Carnaval Marimonda: Sombrero Vueltiao Braided Rim + 6 Tropical Sun Spokes
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_VUELTIAO_WEAVE, dish_mat=MAT_MATTE_CHARCOAL)
    add_torus(bm, 0.148, 0.022, (0.086, 0, 0), MAT_VUELTIAO_WEAVE, maj_seg=28, min_seg=10, rot_deg=(0, 90, 0))
    for k in range(6):
        ang = k * 60.0
        rad = math.radians(ang)
        add_box(bm, (0.024, 0.030, 0.128), (0.078, math.sin(rad) * 0.066, math.cos(rad) * 0.066), MAT_WRAPPER_ORANGE, rot_deg=(-ang, 5, 0), taper_top=0.55, bevel=0.005)
    add_cyl(bm, 0.046, 0.036, 0.040, (0.090, 0, 0), MAT_MARIMONDA_MAG, segs=16, rot_deg=(0, 90, 0))
    wheels[5] = finalize_toon_mesh("Wheel_05_Carnaval_Vueltiao", bm, mat_lib, mat_out, 0.006)

    # 06 El Dorado Muisca: Gold-Studded Tire + Engraved Muisca Sun-Disc + Faceted Muzo Emerald
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_MUISCA_GOLD, dish_mat=MAT_MUISCA_GOLD)
    for k in range(12):
        a = 2.0 * math.pi * k / 12
        for sx_st in (-0.045, 0.045):
            add_sphere(bm, 0.015, (sx_st, math.cos(a) * 0.250, math.sin(a) * 0.250), MAT_GOLD_BRASS, segs=10, rings=8)
    add_cyl(bm, 0.142, 0.132, 0.026, (0.078, 0, 0), MAT_MUISCA_GOLD, segs=24, rot_deg=(0, 90, 0))
    for k in range(8):
        ang = k * 45.0
        rad = math.radians(ang)
        add_box(bm, (0.022, 0.034, 0.055), (0.088, math.sin(rad) * 0.095, math.cos(rad) * 0.095), MAT_GOLD_BRASS, rot_deg=(-ang, 0, 0), taper_top=0.65, bevel=0.004)
    add_faceted_gem(bm, (0.052, 0.052, 0.026), (0.098, 0, 0), MAT_EMERALD_GLOW, sides=8, rot_deg=(0, 90, 0))
    wheels[6] = finalize_toon_mesh("Wheel_06_ElDorado_SolMuisca", bm, mat_lib, mat_out, 0.006)

    # 07 Tienda Chocoramo: Chocolate Sidewall + 16-Flute Crimped Tapa Corona Bottle-Cap Rim!
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_WRAPPER_ORANGE, dish_mat=MAT_CHOCO_GLAZE, sidewall_ring_mat=MAT_CHOCO_GLAZE, chevron_lugs=12)
    add_cyl(bm, 0.135, 0.125, 0.034, (0.084, 0, 0), MAT_PINK_SODA, segs=24, rot_deg=(0, 90, 0))
    for k in range(16):
        a = 2.0 * math.pi * k / 16
        add_cyl(bm, 0.018, 0.012, 0.034, (0.082, math.cos(a) * 0.138, math.sin(a) * 0.138), MAT_WRAPPER_ORANGE, segs=10, rot_deg=(0, 90, 0))
    add_box(bm, (0.016, 0.19, 0.05), (0.098, 0, 0), MAT_WRAPPER_ORANGE, rot_deg=(28, 0, 0), bevel=0.005)
    wheels[7] = finalize_toon_mesh("Wheel_07_Tienda_TapaCorona", bm, mat_lib, mat_out, 0.006)

    # 08 TransMilenio B99: Urban Radial Slick + Yellow Rim Flange + 10-Blade Chrome Turbine
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_TRANSMI_YELLOW, dish_mat=MAT_MATTE_CHARCOAL)
    for k in range(10):
        ang = k * 36.0
        rad = math.radians(ang)
        add_box(bm, (0.022, 0.022, 0.132), (0.078, math.sin(rad) * 0.068, math.cos(rad) * 0.068), MAT_CHROME, rot_deg=(-(ang - 18.0), 6, 0), bevel=0.004)
    add_cyl(bm, 0.048, 0.042, 0.038, (0.088, 0, 0), MAT_TRANSMI_YELLOW, segs=18, rot_deg=(0, 90, 0))
    wheels[8] = finalize_toon_mesh("Wheel_08_TransMi_Turbina", bm, mat_lib, mat_out, 0.006)

    # 09 Silletero Medellín: Vintage Whitewall + Chrome Rim + 5 Sculpted 3D Purple Orchid Petals
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_CHROME, dish_mat=MAT_SILLETA_CREAM, sidewall_ring_mat=MAT_WHITEWALL)
    for k in range(5):
        a = 2.0 * math.pi * k / 5
        add_sphere(bm, (0.020, 0.044, 0.078), (0.084, math.sin(a) * 0.072, math.cos(a) * 0.072), MAT_ORCHID_PURPLE, segs=16, rings=12, rot_deg=(-math.degrees(a), 8, 0))
    add_sphere(bm, (0.024, 0.036, 0.036), (0.098, 0, 0), MAT_GOLD_BRASS, segs=14, rings=10)
    wheels[9] = finalize_toon_mesh("Wheel_09_Silletero_Orquidea", bm, mat_lib, mat_out, 0.006)

    # 10 Chigüiro Llanero: Deep Swamp-Paddle Chevron Tire + Turned Artisanal Wooden Corral Rim
    bm = bmesh.new()
    add_sculpted_tire_and_barrel(bm, rim_lip_mat=MAT_WOOD_PAISA, dish_mat=MAT_MATTE_CHARCOAL, chevron_lugs=18)
    add_torus(bm, 0.140, 0.020, (0.082, 0, 0), MAT_WOOD_PAISA, maj_seg=24, min_seg=10, rot_deg=(0, 90, 0))
    for k in range(6):
        ang = k * 60.0
        rad = math.radians(ang)
        add_cyl(bm, 0.017, 0.013, 0.125, (0.078, math.sin(rad) * 0.068, math.cos(rad) * 0.068), MAT_WOOD_PAISA, segs=12, rot_deg=(ang, 0, 0))
    add_cyl(bm, 0.050, 0.042, 0.042, (0.090, 0, 0), MAT_GOLD_BRASS, segs=16, rot_deg=(0, 90, 0))
    wheels[10] = finalize_toon_mesh("Wheel_10_Chiguiro_Pantanera", bm, mat_lib, mat_out, 0.006)

    return wheels
