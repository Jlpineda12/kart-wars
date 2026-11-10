"""
Kart Wars Colombia — Modular Race Road Props Kit (`00_Carreteras_Biomas`)
=========================================================================
Builds 24 modular drivable Race Road Props across 8 distinct surface biomes
(Cemento/Asfalto, Tierra Cafetera, Arena Costera/Desierto, Nieve y Hielo Glaciar,
Adoquín Colonial, Madera/Muelle Flotante, Basalto Volcánico, Halita Salina):
  - Exports 24 `.fbx` road props to:
      * `Blender/Exports/Kits_10_Mapas_50Props/00_Carreteras_Biomas/`
      * `Assets/Resources/Kits_10_Mapas/00_Carreteras_Biomas/`
  - Saves `Blender/Kit_00_Carreteras_Biomas_Colombia.blend`
  - Renders `Blender/Renders/Kit_00_Carreteras_Biomas_Showcase.png`

Unity Physics Compatibility Guarantee:
  - All drivable roadbed child meshes are named `Road_CEMENTO`, `Road_TIERRA`,
    `Road_ARENA`, `Road_NIEVE`, `Road_ADOQUIN`, `Road_MADERA`, `Road_BASALTO`,
    `Road_HALITA`, or `Road_RiverBed` (ZERO English `offroadKeywords` like DIRT/SAND/GRASS,
    and ZERO `KartRescue` prefixes like Water/Wall_, so karts race at 100% top speed!).
  - Full 21.0m clear drivable width (`X in [-10.5m, +10.5m]`), flush top surface at `Z = 0.0`,
    and clean planar/ribbon UV mapping hooked to the 2K seamless road textures!
"""

import json
import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector

BLENDER_DIR = "/Users/luiispineda/Kart Wars/Blender"
PROJECT_DIR = "/Users/luiispineda/Kart Wars"
TEX_DIR = os.path.join(BLENDER_DIR, "textures_2k")
if BLENDER_DIR not in sys.path:
    sys.path.insert(0, BLENDER_DIR)

from kart_cel_materials import create_cel_node_material, set_cel_materials_export_pbr_mode
from kw_500props_core import (
    MAT_PURE_WHITE, MAT_MATTE_CHARCOAL, MAT_CHIVA_YELLOW, MAT_SANTAFE_RED,
    MAT_MILLOS_BLUE, MAT_WOOD_PAISA, MAT_GUADUA_GREEN, MAT_CORAL_STONE,
    MAT_GRANITE_PENOL, MAT_BASALT_VOLCANIC, MAT_GLACIER_ICE, MAT_SNOW_ANDES,
    MAT_SAND_CARIBE, MAT_HALITE_PURPLE, MAT_LAVA_MAGMA, MAT_WATER_SHALLOW,
    MAT_NITRO_BLUE, MAT_TIRE_RUBBER, MAT_GOLD_BRASS,
    _hook_2k_texture_to_export_pbr, build_master_500_material_library,
    p_box, p_cyl, p_ico, p_tube, finalize_prop_objects, export_prop_fbx,
)

EXP_DIR = os.path.join(BLENDER_DIR, "Exports", "Kits_10_Mapas_50Props", "00_Carreteras_Biomas")
RES_DIR = os.path.join(PROJECT_DIR, "Assets", "Resources", "Kits_10_Mapas", "00_Carreteras_Biomas")
RENDERS_DIR = os.path.join(BLENDER_DIR, "Renders")
os.makedirs(EXP_DIR, exist_ok=True)
os.makedirs(RES_DIR, exist_ok=True)
os.makedirs(RENDERS_DIR, exist_ok=True)

# Dedicated Road Surface Material IDs
MAT_ROAD_CEMENTO = 601
MAT_ROAD_TIERRA  = 602
MAT_ROAD_ARENA   = 603
MAT_ROAD_NIEVE   = 604
MAT_ROAD_ADOQUIN = 605
MAT_ROAD_MADERA  = 606
MAT_ROAD_BASALTO = 607
MAT_ROAD_HALITA  = 608


def _hook_2k_to_cel_and_pbr(mat, tex_prefix):
    """Hooks the 2K albedo texture into BOTH Export_Principled_BSDF (for Unity)
    and the Cel-Shaded ColorRamp/Multiply chain in Blender EEVEE!"""
    _hook_2k_texture_to_export_pbr(mat, tex_prefix)
    if not mat or not mat.use_nodes:
        return
    alb_path = os.path.join(TEX_DIR, f"{tex_prefix}_albedo.png")
    if not os.path.exists(alb_path):
        return
    nt = mat.node_tree
    im_a = bpy.data.images.get(f"{tex_prefix}_albedo") or bpy.data.images.load(alb_path)
    t_cel = nt.nodes.new("ShaderNodeTexImage")
    t_cel.location = (-650, 320)
    t_cel.image = im_a
    # Find Multiply or MixRGB node feeding Material Output in Cel mode, or ShaderNodeBsdfDiffuse
    # Linking into any Multiply / Mix node where base color enters, or directly multiplying ShaderToRGB!
    for node in nt.nodes:
        if node.type == 'MIX' and node.data_type == 'RGBA' and node.blend_type == 'MULTIPLY':
            nt.links.new(t_cel.outputs["Color"], node.inputs[7])
            return
        if node.type == 'MIX_RGB' and node.blend_type == 'MULTIPLY':
            nt.links.new(t_cel.outputs["Color"], node.inputs[2])
            return


def build_road_material_library():
    lib, mat_out = build_master_500_material_library()

    road_defs = [
        (MAT_ROAD_CEMENTO, "M_Road_Cemento_Carrera",   (0.24, 0.26, 0.30), "road_asfalto_colombia_2k", 0.76, 0.0),
        (MAT_ROAD_TIERRA,  "M_Road_Tierra_Cafetera",   (0.62, 0.38, 0.24), "road_tierra_2k",           0.86, 0.0),
        (MAT_ROAD_ARENA,   "M_Road_Arena_Costera",     (0.91, 0.78, 0.54), "road_arena_2k",            0.82, 0.0),
        (MAT_ROAD_NIEVE,   "M_Road_Nieve_Glaciar",     (0.84, 0.94, 0.99), "road_nieve_hielo_2k",      0.42, 0.0),
        (MAT_ROAD_ADOQUIN, "M_Road_Adoquin_Colonial",  (0.56, 0.50, 0.44), "cobblestone_2k",           0.78, 0.0),
        (MAT_ROAD_MADERA,  "M_Road_Madera_Muelle",     (0.54, 0.34, 0.19), "wood_planks_2k",           0.72, 0.0),
        (MAT_ROAD_BASALTO, "M_Road_Basalto_Volcanico", (0.24, 0.23, 0.27), "road_basalto_2k",          0.74, 0.25),
        (MAT_ROAD_HALITA,  "M_Road_Halita_Salina",     (0.42, 0.32, 0.60), "road_halita_sal_2k",       0.46, 0.30),
    ]
    for mid, mname, col, tex_pref, rgh, em in road_defs:
        m = create_cel_node_material(
            mname, col, "CAR_PAINT",
            spec_strength=0.0, rim_strength=0.05,
            roughness_export=rgh, emission_strength=em
        )
        _hook_2k_to_cel_and_pbr(m, tex_pref)
        lib[mid] = m

    return lib, mat_out


def build_ribbon_road_bmesh(half_w, length, mat_id, thickness=0.45, segs_l=8, segs_w=6,
                            curve_deg=0.0, curve_radius=36.0, bank_deg=0.0, v_tiles=1.5):
    """Builds a UV-mapped drivable road deck (straight or banked curve) with top flush at Z=0.0 (or banked)."""
    bm = bmesh.new()
    uv_lay = bm.loops.layers.uv.verify()

    rows_top = []
    rows_bot = []
    for i in range(segs_l + 1):
        t = i / segs_l
        row_t = []
        row_b = []
        # Taper bank smoothly near ends if desired, or keep constant modular camber
        bank_rad = math.radians(bank_deg)
        for j in range(segs_w + 1):
            u = j / segs_w
            local_x = (u - 0.5) * 2.0 * half_w
            local_z = max(0.0, (u - 0.5) * 2.0 * half_w * math.sin(bank_rad)) if bank_deg != 0 else 0.0

            if abs(curve_deg) < 1e-4:
                px = local_x
                py = (t - 0.5) * length
            else:
                ang0 = math.radians(-curve_deg * 0.5)
                ang = ang0 + math.radians(curve_deg) * t
                r = curve_radius + local_x
                px = (r - curve_radius) * math.cos(ang) + curve_radius * (math.cos(ang) - 1.0) + local_x * 0.0
                # Clean polar arc centered at (-curve_radius, 0) so t=0.5 passes near origin!
                cx = -curve_radius
                px = cx + (curve_radius + local_x) * math.cos(ang)
                py = (curve_radius + local_x) * math.sin(ang)

            vt = bm.verts.new((px, py, local_z))
            vb = bm.verts.new((px, py, local_z - thickness))
            row_t.append((vt, u, t * v_tiles))
            row_b.append((vb, u, t * v_tiles))
        rows_top.append(row_t)
        rows_bot.append(row_b)

    def add_quad(v0, v1, v2, v3, uv0, uv1, uv2, uv3):
        try:
            f = bm.faces.new((v0, v1, v2, v3))
            f.material_index = mat_id
            f.smooth = True
            for loop, uv in zip(f.loops, (uv0, uv1, uv2, uv3)):
                loop[uv_lay].uv = uv
        except ValueError:
            pass

    # Top drivable surface + bottom + 4 closed sides
    for i in range(segs_l):
        for j in range(segs_w):
            v00, u00, t00 = rows_top[i][j]
            v10, u10, t10 = rows_top[i][j + 1]
            v11, u11, t11 = rows_top[i + 1][j + 1]
            v01, u01, t01 = rows_top[i + 1][j]
            add_quad(v00, v10, v11, v01, (u00, t00), (u10, t10), (u11, t11), (u01, t01))

            b00, _, _ = rows_bot[i][j]
            b10, _, _ = rows_bot[i][j + 1]
            b11, _, _ = rows_bot[i + 1][j + 1]
            b01, _, _ = rows_bot[i + 1][j]
            add_quad(b01, b11, b10, b00, (u01, t01), (u11, t11), (u10, t10), (u00, t00))

        # Left & right side walls of slab
        tl0, _, tl_v0 = rows_top[i][0]
        tl1, _, tl_v1 = rows_top[i + 1][0]
        bl0, _, _ = rows_bot[i][0]
        bl1, _, _ = rows_bot[i + 1][0]
        add_quad(bl0, bl1, tl1, tl0, (0, tl_v0), (0, tl_v1), (0.08, tl_v1), (0.08, tl_v0))

        tr0, _, tr_v0 = rows_top[i][-1]
        tr1, _, tr_v1 = rows_top[i + 1][-1]
        br0, _, _ = rows_bot[i][-1]
        br1, _, _ = rows_bot[i + 1][-1]
        add_quad(tr0, tr1, br1, br0, (0.92, tr_v0), (0.92, tr_v1), (1.0, tr_v1), (1.0, tr_v0))

    # Front & back end caps
    for j in range(segs_w):
        t0, u0, _ = rows_top[0][j]
        t1, u1, _ = rows_top[0][j + 1]
        b0, _, _ = rows_bot[0][j]
        b1, _, _ = rows_bot[0][j + 1]
        add_quad(b0, t0, t1, b1, (u0, 0), (u0, 0.05), (u1, 0.05), (u1, 0))

        te0, ue0, _ = rows_top[-1][j]
        te1, ue1, _ = rows_top[-1][j + 1]
        be0, _, _ = rows_bot[-1][j]
        be1, _, _ = rows_bot[-1][j + 1]
        add_quad(te0, be0, be1, te1, (ue0, 1), (ue0, 0.95), (ue1, 0.95), (ue1, 1))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def _arc_pos(curve_deg, curve_radius, t, offset_x, bank_deg=0.0, half_w=10.5):
    z_bank = max(0.0, (offset_x + half_w) / (2.0 * half_w) * 2.0 * half_w * math.sin(math.radians(bank_deg))) if (bank_deg != 0 and offset_x > 0) else 0.0
    if abs(curve_deg) < 1e-4:
        return (offset_x, (t - 0.5) * 16.0, z_bank), 0.0
    ang0 = math.radians(-curve_deg * 0.5)
    ang = ang0 + math.radians(curve_deg) * t
    cx = -curve_radius
    px = cx + (curve_radius + offset_x) * math.cos(ang)
    py = (curve_radius + offset_x) * math.sin(ang)
    return (px, py, z_bank), math.degrees(ang)


def add_biome_kerbs(bm_trim, biome_style, curve_deg=0.0, curve_radius=36.0, bank_deg=0.0):
    """Adds themed outer kerbs/shoulders strictly outside the 21m drivable roadbed (|X| >= 10.65m)."""
    half_w = 10.5
    n_blocks = 8
    for side in (-1, 1):
        ox = side * (half_w + 0.65)
        for k in range(n_blocks):
            t = (k + 0.5) / n_blocks
            pos, yaw = _arc_pos(curve_deg, curve_radius, t, ox, bank_deg=bank_deg, half_w=half_w)
            seg_len = 1.95 if abs(curve_deg) < 1e-4 else (2.0 * math.pi * (curve_radius + ox) * (abs(curve_deg) / 360.0) / n_blocks * 0.96)

            if biome_style == "cemento":
                # Colombian racing kerb (Red / White / Yellow alternating)
                m_k = (MAT_SANTAFE_RED, MAT_PURE_WHITE, MAT_CHIVA_YELLOW, MAT_MILLOS_BLUE)[k % 4]
                p_box(bm_trim, (1.25, seg_len, 0.22), (pos[0], pos[1], pos[2] + 0.02), m_k, rot_deg=(0, 0, yaw), bevel=0.04)
            elif biome_style == "tierra":
                # Guadua bamboo border logs + mossy field stones
                p_cyl(bm_trim, 0.22, 0.20, seg_len, (pos[0], pos[1], pos[2] + 0.08), MAT_GUADUA_GREEN, segs=8, rot_deg=(90, 0, yaw))
                if k % 2 == 0:
                    p_ico(bm_trim, 0.42, (pos[0] + side * 0.45, pos[1], pos[2] + 0.05), MAT_GRANITE_PENOL, subdiv=1, scale_xyz=(1.1, 0.9, 0.6))
            elif biome_style == "arena":
                # Sculpted soft golden sand berm + occasional bleached driftwood / coral
                p_ico(bm_trim, 0.72, (pos[0] + side * 0.25, pos[1], pos[2] + 0.04), MAT_SAND_CARIBE, subdiv=1, scale_xyz=(1.2, 1.4, 0.35))
                if k % 3 == 1:
                    p_cyl(bm_trim, 0.14, 0.11, seg_len * 0.8, (pos[0] + side * 0.35, pos[1], pos[2] + 0.14), MAT_WOOD_PAISA, segs=7, rot_deg=(88, 0, yaw + 8))
            elif biome_style == "nieve":
                # Sculpted Andean snowbank + glowing cyan glacier ice crystals
                p_ico(bm_trim, 0.78, (pos[0] + side * 0.28, pos[1], pos[2] + 0.10), MAT_SNOW_ANDES, subdiv=1, scale_xyz=(1.15, 1.35, 0.48))
                if k % 2 == 1:
                    p_cyl(bm_trim, 0.24, 0.04, 0.85, (pos[0] + side * 0.55, pos[1], pos[2] + 0.35), MAT_GLACIER_ICE, segs=6, rot_deg=(side * 12, 0, yaw))
            elif biome_style == "adoquin":
                # Colonial coral-stone / granite raised curb
                m_c = MAT_CORAL_STONE if k % 2 == 0 else MAT_GRANITE_PENOL
                p_box(bm_trim, (1.30, seg_len, 0.28), (pos[0], pos[1], pos[2] + 0.05), m_c, rot_deg=(0, 0, yaw), bevel=0.04)
            elif biome_style == "madera":
                # Heavy cedar edge beam + nautical rope bollards every 2 segments
                p_box(bm_trim, (0.55, seg_len, 0.26), (pos[0] - side * 0.25, pos[1], pos[2] + 0.06), MAT_WOOD_PAISA, rot_deg=(0, 0, yaw), bevel=0.03)
                if k % 2 == 0:
                    p_cyl(bm_trim, 0.18, 0.16, 0.75, (pos[0] + side * 0.15, pos[1], pos[2] + 0.32), MAT_WOOD_PAISA, segs=8)
                    p_cyl(bm_trim, 0.21, 0.21, 0.10, (pos[0] + side * 0.15, pos[1], pos[2] + 0.68), MAT_GOLD_BRASS, segs=8)
            elif biome_style == "basalto":
                # Jagged volcanic basalt curb + glowing magma gutter strip
                p_box(bm_trim, (0.35, seg_len, 0.14), (pos[0] - side * 0.32, pos[1], pos[2] + 0.01), MAT_LAVA_MAGMA, rot_deg=(0, 0, yaw))
                p_box(bm_trim, (0.95, seg_len, 0.34), (pos[0] + side * 0.28, pos[1], pos[2] + 0.08), MAT_BASALT_VOLCANIC, rot_deg=(0, 0, yaw), bevel=0.04)
            elif biome_style == "halita":
                # Carved purple salt curb + glowing cyan halite crystal beacons
                p_box(bm_trim, (1.15, seg_len, 0.28), (pos[0], pos[1], pos[2] + 0.05), MAT_HALITE_PURPLE, rot_deg=(0, 0, yaw), bevel=0.04)
                if k % 2 == 0:
                    p_cyl(bm_trim, 0.20, 0.03, 0.72, (pos[0] + side * 0.32, pos[1], pos[2] + 0.36), MAT_NITRO_BLUE, segs=6, rot_deg=(-side * 10, 0, yaw))


def make_road_prop_parts(road_mesh_name, mat_road, biome_style, variant):
    """Returns multi-part list `[(child_name, bm, outline_w), ...]` so the drivable collider mesh
    keeps its exact physics-safe `Road_<SURFACE>` name!"""
    half_w = 10.5
    length = 16.0

    if variant == "recta":
        bm_road = build_ribbon_road_bmesh(half_w, length, mat_road, thickness=0.45, segs_l=6, segs_w=6, v_tiles=1.0)
        bm_trim = bmesh.new()
        add_biome_kerbs(bm_trim, biome_style)
        return [(road_mesh_name, bm_road, 0.02), ("Trim_Kerbs", bm_trim, 0.025)]

    elif variant == "curva":
        bm_road = build_ribbon_road_bmesh(
            half_w, length, mat_road, thickness=0.45, segs_l=12, segs_w=6,
            curve_deg=30.0, curve_radius=36.0, bank_deg=7.0, v_tiles=1.2
        )
        bm_trim = bmesh.new()
        add_biome_kerbs(bm_trim, biome_style, curve_deg=30.0, curve_radius=36.0, bank_deg=7.0)
        return [(road_mesh_name, bm_road, 0.02), ("Trim_Kerbs", bm_trim, 0.025)]

    else:
        # Biome-specific signature third piece (Start Grid / Bridge / Viaduct / Causeway / Shallow Ford)
        bm_road = build_ribbon_road_bmesh(half_w, length, mat_road, thickness=0.45, segs_l=6, segs_w=6, v_tiles=1.0)
        bm_trim = bmesh.new()
        add_biome_kerbs(bm_trim, biome_style)

        if biome_style == "cemento":
            # Start/Finish Checkered Line + 8 Kart Grid Boxes flush with Z=0.008!
            for ix in range(14):
                for iy in range(2):
                    mc = MAT_PURE_WHITE if (ix + iy) % 2 == 0 else MAT_MATTE_CHARCOAL
                    cx = -9.75 + ix * 1.5
                    cy = -0.45 + iy * 0.90
                    p_box(bm_road, (1.48, 0.88, 0.02), (cx, cy, 0.005), mc)
            for g in range(4):
                for sx in (-4.2, 4.2):
                    gy = 2.8 + g * 2.8
                    if gy < 7.2:
                        p_box(bm_road, (2.4, 0.18, 0.02), (sx, gy - 1.1, 0.005), MAT_CHIVA_YELLOW)
                        p_box(bm_road, (0.18, 1.6, 0.02), (sx - 1.1, gy - 0.3, 0.005), MAT_CHIVA_YELLOW)
                        p_box(bm_road, (0.18, 1.6, 0.02), (sx + 1.1, gy - 0.3, 0.005), MAT_CHIVA_YELLOW)

        elif biome_style == "tierra":
            # Rural log culvert bridge supports + outer guadua bridge railings (strictly at |X| = 11.4m!)
            for sx in (-1, 1):
                for py in (-6.0, -2.0, 2.0, 6.0):
                    p_cyl(bm_trim, 0.38, 0.42, 2.4, (sx * 9.5, py, -1.45), MAT_WOOD_PAISA, segs=8)
                    p_cyl(bm_trim, 0.16, 0.16, 1.15, (sx * 11.35, py, 0.55), MAT_GUADUA_GREEN, segs=8)
                p_cyl(bm_trim, 0.13, 0.13, 15.6, (sx * 11.35, 0.0, 0.95), MAT_GUADUA_GREEN, segs=8, rot_deg=(90, 0, 0))

        elif biome_style == "arena":
            # Beach boardwalk/sand causeway inlaid timber sleepers flush with sand road
            for py in range(-7, 8, 2):
                p_box(bm_road, (19.6, 0.55, 0.03), (0.0, float(py), 0.004), MAT_WOOD_PAISA, bevel=0.01)

        elif biome_style == "nieve":
            # Crystalline Glacier Ice Bridge with under-arch & outer crystal spires
            for sx in (-1, 1):
                p_box(bm_trim, (0.95, 15.8, 0.85), (sx * 11.35, 0.0, 0.38), MAT_GLACIER_ICE, bevel=0.06)
                for py in (-5.5, 0.0, 5.5):
                    p_cyl(bm_trim, 0.45, 0.06, 1.85, (sx * 11.55, py, 1.15), MAT_GLACIER_ICE, segs=6)

        elif biome_style == "adoquin":
            # Colonial Stone Arch Viaduct (pillars & arches underneath Z < 0 + stone balustrades at |X| = 11.35m)
            for sx in (-1, 1):
                p_box(bm_trim, (0.85, 15.9, 0.92), (sx * 11.35, 0.0, 0.42), MAT_CORAL_STONE, bevel=0.05)
                for py in (-5.5, 0.0, 5.5):
                    p_box(bm_trim, (1.8, 2.0, 3.2), (sx * 9.6, py, -2.0), MAT_CORAL_STONE, bevel=0.06)

        elif biome_style == "madera":
            # Palafito / Suspension Bridge (stilts below + suspension posts & cables at |X| = 11.45m!)
            for sx in (-1, 1):
                for py in (-6.5, 0.0, 6.5):
                    p_cyl(bm_trim, 0.32, 0.36, 3.0, (sx * 9.2, py, -1.8), MAT_WOOD_PAISA, segs=8)
                for py in (-7.2, 7.2):
                    p_box(bm_trim, (0.55, 0.55, 3.4), (sx * 11.45, py, 1.65), MAT_WOOD_PAISA, bevel=0.04)
                p_tube(
                    bm_trim,
                    [(sx * 11.45, -7.2, 3.1), (sx * 11.45, 0.0, 1.45), (sx * 11.45, 7.2, 3.1)],
                    [0.09, 0.09, 0.09],
                    MAT_TIRE_RUBBER,
                    sides=6,
                )

        elif biome_style == "basalto":
            # Volcanic Basalt Bridge spanning molten lava side trenches
            for sx in (-1, 1):
                p_box(bm_trim, (2.2, 15.9, 0.25), (sx * 12.2, 0.0, -0.35), MAT_LAVA_MAGMA)
                p_box(bm_trim, (0.95, 15.9, 0.78), (sx * 11.35, 0.0, 0.34), MAT_BASALT_VOLCANIC, bevel=0.05)

        elif biome_style == "halita":
            # Subterranean Brine Mirror Shallow Water Ford (`Road_RiverBed` + `FX_Water_Surface`!)
            bm_water = build_ribbon_road_bmesh(half_w, length, MAT_WATER_SHALLOW, thickness=0.06, segs_l=4, segs_w=4, v_tiles=1.0)
            bmesh.ops.translate(bm_water, verts=bm_water.verts, vec=(0.0, 0.0, 0.16))
            return [("Road_RiverBed", bm_road, 0.0), ("FX_Water_Surface", bm_water, 0.0), ("Trim_Kerbs", bm_trim, 0.025)]

        return [(road_mesh_name, bm_road, 0.02), ("Trim_Kerbs", bm_trim, 0.025)]


ROAD_KIT_SPECS = [
    # 1. Cemento / Asfalto de Carrera
    ("Road_01_Cemento_Recta_21m",         "Road_CEMENTO", MAT_ROAD_CEMENTO, "cemento", "recta"),
    ("Road_02_Cemento_Curva_Peralte",     "Road_CEMENTO", MAT_ROAD_CEMENTO, "cemento", "curva"),
    ("Road_03_Cemento_Parrilla_Meta",     "Road_CEMENTO", MAT_ROAD_CEMENTO, "cemento", "especial"),
    # 2. Tierra / Trocha Cafetera y Llanera
    ("Road_04_Tierra_Recta_21m",          "Road_TIERRA",  MAT_ROAD_TIERRA,  "tierra",  "recta"),
    ("Road_05_Tierra_Curva_Peralte",      "Road_TIERRA",  MAT_ROAD_TIERRA,  "tierra",  "curva"),
    ("Road_06_Tierra_Puente_Troncos",     "Road_TIERRA",  MAT_ROAD_TIERRA,  "tierra",  "especial"),
    # 3. Arena Costera y Desierto (Caribe / Guajira / Tatacoa)
    ("Road_07_Arena_Recta_21m",           "Road_ARENA",   MAT_ROAD_ARENA,   "arena",   "recta"),
    ("Road_08_Arena_Curva_Duna",          "Road_ARENA",   MAT_ROAD_ARENA,   "arena",   "curva"),
    ("Road_09_Arena_Pasarela_Playa",      "Road_ARENA",   MAT_ROAD_ARENA,   "arena",   "especial"),
    # 4. Nieve y Hielo Glaciar (Nevado del Ruiz)
    ("Road_10_Nieve_Recta_21m",           "Road_NIEVE",   MAT_ROAD_NIEVE,   "nieve",   "recta"),
    ("Road_11_Nieve_Curva_Glaciar",       "Road_NIEVE",   MAT_ROAD_NIEVE,   "nieve",   "curva"),
    ("Road_12_Nieve_Puente_Hielo",        "Road_NIEVE",   MAT_ROAD_NIEVE,   "nieve",   "especial"),
    # 5. Adoquín Colonial (Guatapé / Cartagena / Villa de Leyva)
    ("Road_13_Adoquin_Recta_21m",         "Road_ADOQUIN", MAT_ROAD_ADOQUIN, "adoquin", "recta"),
    ("Road_14_Adoquin_Curva_Plaza",       "Road_ADOQUIN", MAT_ROAD_ADOQUIN, "adoquin", "curva"),
    ("Road_15_Adoquin_Viaducto_Arcos",    "Road_ADOQUIN", MAT_ROAD_ADOQUIN, "adoquin", "especial"),
    # 6. Madera / Muelle Flotante y Palafitos (Acuático / Amazonas)
    ("Road_16_Madera_Recta_Muelle",       "Road_MADERA",  MAT_ROAD_MADERA,  "madera",  "recta"),
    ("Road_17_Madera_Curva_Palafito",     "Road_MADERA",  MAT_ROAD_MADERA,  "madera",  "curva"),
    ("Road_18_Madera_Puente_Colgante",    "Road_MADERA",  MAT_ROAD_MADERA,  "madera",  "especial"),
    # 7. Basalto Volcánico y Magma
    ("Road_19_Basalto_Recta_21m",         "Road_BASALTO", MAT_ROAD_BASALTO, "basalto", "recta"),
    ("Road_20_Basalto_Curva_Volcan",      "Road_BASALTO", MAT_ROAD_BASALTO, "basalto", "curva"),
    ("Road_21_Basalto_Puente_Lava",       "Road_BASALTO", MAT_ROAD_BASALTO, "basalto", "especial"),
    # 8. Halita Salina Subterránea (Catedral de Sal de Zipaquirá)
    ("Road_22_Halita_Recta_21m",          "Road_HALITA",  MAT_ROAD_HALITA,  "halita",  "recta"),
    ("Road_23_Halita_Curva_Mina",         "Road_HALITA",  MAT_ROAD_HALITA,  "halita",  "curva"),
    ("Road_24_Halita_Vado_Salmuera",      "Road_RiverBed", MAT_ROAD_HALITA, "halita",  "especial"),
]


def build_all_road_props():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)

    mat_lib, mat_out = build_road_material_library()
    coll = bpy.data.collections.new("00_Carreteras_Biomas")
    bpy.context.scene.collection.children.link(coll)

    set_cel_materials_export_pbr_mode(mat_lib, use_pbr=True)
    manifest = []

    for idx, (p_name, child_road_name, mat_id, style, variant) in enumerate(ROAD_KIT_SPECS):
        parts = make_road_prop_parts(child_road_name, mat_id, style, variant)
        root, meshes = finalize_prop_objects(p_name, parts, mat_lib, mat_out, coll, default_outline=0.022)

        export_prop_fbx(
            root, meshes,
            [os.path.join(EXP_DIR, f"{p_name}.fbx"), os.path.join(RES_DIR, f"{p_name}.fbx")]
        )

        # Arrange in an 8 columns (biomes) x 3 rows (recta, curva, especial) showcase grid!
        col_i = idx // 3
        row_i = idx % 3
        root.location = ((col_i - 3.5) * 28.5, (row_i - 1.0) * 26.0, 0.0)

        manifest.append({
            "index": idx + 1,
            "name": p_name,
            "physics_collider_name": child_road_name,
            "biome_style": style,
            "variant": variant,
            "resource_path": f"Kits_10_Mapas/00_Carreteras_Biomas/{p_name}",
        })

    set_cel_materials_export_pbr_mode(mat_lib, use_pbr=False)

    # Showroom ground floor & EEVEE render
    bm_fl = bmesh.new()
    p_box(bm_fl, (255.0, 96.0, 0.5), (0.0, 0.0, -3.6), MAT_GRANITE_PENOL, bevel=0.06)
    finalize_prop_objects("Road_Showroom_Floor", bm_fl, mat_lib, None, coll, default_outline=0.0)

    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_EEVEE'
    scn.view_settings.view_transform = 'Standard'
    scn.render.resolution_x = 1920
    scn.render.resolution_y = 1080

    sun_d = bpy.data.lights.new("Sun_Roads", type='SUN')
    sun_d.energy = 3.2
    sun_o = bpy.data.objects.new("Sun_Roads", sun_d)
    scn.collection.objects.link(sun_o)
    sun_o.rotation_euler = (math.radians(48), math.radians(14), math.radians(24))

    w = bpy.data.worlds.new("World_Roads")
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.32, 0.62, 0.90, 1.0)
        bg.inputs[1].default_value = 0.95
    scn.world = w

    cam_d = bpy.data.cameras.new("Cam_Roads")
    cam_d.lens = 28
    cam_o = bpy.data.objects.new("Cam_Roads", cam_d)
    scn.collection.objects.link(cam_o)
    cam_o.location = (0.0, -108.0, 74.0)
    cam_o.rotation_euler = (Vector((0.0, -2.0, 0.0)) - cam_o.location).to_track_quat('-Z', 'Y').to_euler()
    scn.camera = cam_o

    blend_path = os.path.join(BLENDER_DIR, "Kit_00_Carreteras_Biomas_Colombia.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)

    rnd_path = os.path.join(RENDERS_DIR, "Kit_00_Carreteras_Biomas_Showcase.png")
    scn.render.filepath = rnd_path
    bpy.ops.render.render(write_still=True)

    with open(os.path.join(RES_DIR, "manifest_carreteras_biomas.json"), "w") as f:
        json.dump({"count": len(manifest), "roads": manifest}, f, indent=2)

    print(f"=== [OK] EXPORTED 24 MODULAR RACE ROAD PROPS + SAVED {blend_path} + RENDERED {rnd_path} ===")


if __name__ == "__main__":
    build_all_road_props()
