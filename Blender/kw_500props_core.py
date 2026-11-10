"""
Kart Wars Colombia — Core Procedural BMesh Engine for 10 Maps x 50 Props (500 Props)
+ Dedicated 16-Piece Procedural Grass Scatter Pack + Unity Water/Fire/Lava Physics
====================================================================================
Maintains 100% unified aesthetic:
  - Stepped 3-band Cel-Shading (kart_cel_materials.py) with zero flat-roof white blotches
  - Backface-culled inverted-hull black ink outline (M_Kart_Toon_Outline)
  - Parallel Export_Principled_BSDF + 2K Seamless Textures for 1-click Unity FBX import
  - World-grounded pivots (Z = 0.0), front facing -Y in Blender (+Z forward in Unity), 1u = 1m
  - Unity-ready Water naming convention:
      * Drivable shallow water exports `Road_RiverBed` (drivable collider) + `FX_Water_Surface`
      * Deep rescue water exports `Water_Deep_Surface` (starts with "Water" for KartRescue)
"""

import json
import math
import os
import random
import sys
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

BLENDER_DIR = "/Users/luiispineda/Kart Wars/Blender"
PROJECT_DIR = "/Users/luiispineda/Kart Wars"
TEX_DIR = os.path.join(BLENDER_DIR, "textures_2k")
if BLENDER_DIR not in sys.path:
    sys.path.insert(0, BLENDER_DIR)

from kart_cel_materials import (
    MAT_MILLOS_BLUE, MAT_SANTAFE_RED, MAT_YIPAO_GREEN, MAT_CHIVA_YELLOW,
    MAT_MARIMONDA_MAG, MAT_MARIMONDA_GRN, MAT_MARIMONDA_CYN, MAT_WRAPPER_ORANGE,
    MAT_TRANSMI_RED, MAT_TRANSMI_YELLOW, MAT_SILLETA_BLUE, MAT_SILLETA_CREAM,
    MAT_PURE_WHITE, MAT_MATTE_CHARCOAL, MAT_CHROME, MAT_GOLD_BRASS,
    MAT_MUISCA_GOLD, MAT_COPPER_GRECA, MAT_TIRE_RUBBER, MAT_WHITEWALL,
    MAT_SEAT_DARK, MAT_SADDLE_TAN, MAT_WOOD_PAISA, MAT_BURLAP_CAFE,
    MAT_VUELTIAO_WEAVE, MAT_CHIVA_FILETEADO, MAT_HAZARD_STRIPE,
    MAT_CHOCO_GLAZE, MAT_SPONGE_CAKE, MAT_EMPANADA_CRUST, MAT_CAPYBARA_FUR,
    MAT_CAPYBARA_SNOUT, MAT_ORCHID_PURPLE, MAT_HUMMINGBIRD, MAT_PLANTAIN_GREEN,
    MAT_GLASS_TOON, MAT_PINK_SODA, MAT_EMERALD_GLOW,
    MAT_NITRO_BLUE, MAT_NITRO_FIRE, MAT_HEADLIGHT, MAT_TAILLIGHT, MAT_LED_AMBER,
    create_cel_node_material, build_kart_cel_material_library,
    set_cel_materials_export_pbr_mode,
)

# ==============================================================================
# EXTENDED REGIONAL BIOME, GRASS, WATER, FIRE, LAVA & WILDLIFE MATERIAL IDS
# ==============================================================================
MAT_TERRACOTTA_ROOF   = 501
MAT_STUCCO_WARM       = 502
MAT_STUCCO_YELLOW     = 503
MAT_STUCCO_TEAL       = 504
MAT_STUCCO_PINK       = 505
MAT_LADRILLO_BRICK    = 506
MAT_CORAL_STONE       = 507
MAT_GRANITE_PENOL     = 508
MAT_BASALT_VOLCANIC   = 509
MAT_TATACOA_RED       = 510
MAT_TATACOA_GREY      = 511
MAT_HALITE_PURPLE     = 512
MAT_SAND_CARIBE       = 513
MAT_SNOW_ANDES        = 514
MAT_GLACIER_ICE       = 515

MAT_GRASS_EMERALD     = 516
MAT_GRASS_LUSH_TIP    = 517
MAT_GRASS_DARK_ROOT   = 518
MAT_GRASS_PARAMO_GOLD = 519
MAT_GRASS_ARID_DRY    = 520
MAT_FOLIAGE_DEEP      = 521
MAT_FOLIAGE_MID       = 522
MAT_FOLIAGE_BRIGHT    = 523
MAT_GUADUA_GREEN      = 524
MAT_FRAILEJON_VELVET  = 525
MAT_MACARENIA_RED     = 526
MAT_BARK_TRUNK        = 527
MAT_PALM_TRUNK        = 528

MAT_WATER_SHALLOW     = 530
MAT_WATER_DEEP        = 531
MAT_WATER_FOAM        = 532
MAT_RIVERBED_5COLOR   = 533
MAT_LAVA_MAGMA        = 534
MAT_FIRE_CORE         = 535
MAT_FIRE_ORANGE       = 536
MAT_SULFUR_YELLOW     = 537
MAT_BIO_MUSHROOM      = 538

MAT_TONINA_PINK       = 540
MAT_CAIMAN_GREEN      = 541
MAT_JAGUAR_GOLD       = 542
MAT_BEAR_BLACK        = 543
MAT_FLAMINGO_CORAL    = 544
MAT_DART_FROG_GOLD    = 545
MAT_FOSSIL_IVORY      = 546
MAT_CLAY_RAQUIRA      = 547


def _hook_2k_texture_to_export_pbr(mat, tex_prefix, alpha_mode=False):
    """Links baked 2K seamless PNG maps into Export_Principled_BSDF so Unity FBX embeds/references them."""
    if not mat or not mat.use_nodes:
        return
    nt = mat.node_tree
    n_pbr = nt.nodes.get("Export_Principled_BSDF")
    if not n_pbr:
        return
    alb_path = os.path.join(TEX_DIR, f"{tex_prefix}_albedo.png")
    nrm_path = os.path.join(TEX_DIR, f"{tex_prefix}_normal.png")
    rgh_path = os.path.join(TEX_DIR, f"{tex_prefix}_rough.png")
    emt_path = os.path.join(TEX_DIR, f"{tex_prefix}_emit.png")

    if os.path.exists(alb_path):
        im_a = bpy.data.images.get(f"{tex_prefix}_albedo") or bpy.data.images.load(alb_path)
        im_a.name = f"{tex_prefix}_albedo"
        t_a = nt.nodes.new("ShaderNodeTexImage")
        t_a.location = (120, -260)
        t_a.image = im_a
        nt.links.new(t_a.outputs["Color"], n_pbr.inputs["Base Color"])
        if alpha_mode and "Alpha" in n_pbr.inputs:
            nt.links.new(t_a.outputs["Alpha"], n_pbr.inputs["Alpha"])

    if os.path.exists(rgh_path):
        im_r = bpy.data.images.get(f"{tex_prefix}_rough") or bpy.data.images.load(rgh_path)
        im_r.name = f"{tex_prefix}_rough"
        im_r.colorspace_settings.name = 'Non-Color'
        t_r = nt.nodes.new("ShaderNodeTexImage")
        t_r.location = (120, -520)
        t_r.image = im_r
        nt.links.new(t_r.outputs["Color"], n_pbr.inputs["Roughness"])

    if os.path.exists(nrm_path):
        im_n = bpy.data.images.get(f"{tex_prefix}_normal") or bpy.data.images.load(nrm_path)
        im_n.name = f"{tex_prefix}_normal"
        im_n.colorspace_settings.name = 'Non-Color'
        t_n = nt.nodes.new("ShaderNodeTexImage")
        t_n.location = (-120, -680)
        t_n.image = im_n
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.location = (160, -680)
        nt.links.new(t_n.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], n_pbr.inputs["Normal"])

    if os.path.exists(emt_path) and "Emission Color" in n_pbr.inputs:
        im_e = bpy.data.images.get(f"{tex_prefix}_emit") or bpy.data.images.load(emt_path)
        im_e.name = f"{tex_prefix}_emit"
        t_e = nt.nodes.new("ShaderNodeTexImage")
        t_e.location = (120, -860)
        t_e.image = im_e
        nt.links.new(t_e.outputs["Color"], n_pbr.inputs["Emission Color"])


def build_master_500_material_library():
    """Builds all base + regional + elemental Cel-Shaded materials with zero flat-roof white blotches!"""
    lib, mat_out = build_kart_cel_material_library()

    # Matte Architecture & Terrain (spec_strength=0.0 -> crisp cel bands, zero white roof blobs!)
    lib[MAT_TERRACOTTA_ROOF] = create_cel_node_material("M_Cel_Terracotta_Roof", (0.80, 0.32, 0.16), "WOOD", sec_rgb=(0.60, 0.21, 0.11), scale=3.5, spec_strength=0.0, rim_strength=0.10, roughness_export=0.72)
    _hook_2k_texture_to_export_pbr(lib[MAT_TERRACOTTA_ROOF], "clay_roof_2k")

    lib[MAT_STUCCO_WARM]     = create_cel_node_material("M_Cel_Stucco_WarmWhite", (0.95, 0.92, 0.85), "LEATHER", scale=3.0, spec_strength=0.0, rim_strength=0.06, roughness_export=0.80)
    _hook_2k_texture_to_export_pbr(lib[MAT_STUCCO_WARM], "stucco_wall_2k")

    lib[MAT_STUCCO_YELLOW]   = create_cel_node_material("M_Cel_Stucco_ColonialYellow", (0.98, 0.77, 0.26), "LEATHER", scale=3.0, spec_strength=0.0, rim_strength=0.08, roughness_export=0.78)
    lib[MAT_STUCCO_TEAL]     = create_cel_node_material("M_Cel_Stucco_GuatapeTeal", (0.20, 0.72, 0.70), "LEATHER", scale=3.0, spec_strength=0.0, rim_strength=0.08, roughness_export=0.78)
    lib[MAT_STUCCO_PINK]     = create_cel_node_material("M_Cel_Stucco_GuatapePink", (0.94, 0.44, 0.58), "LEATHER", scale=3.0, spec_strength=0.0, rim_strength=0.08, roughness_export=0.78)
    lib[MAT_LADRILLO_BRICK]  = create_cel_node_material("M_Cel_Brick_Comuna13", (0.72, 0.26, 0.15), "BURLAP", sec_rgb=(0.54, 0.18, 0.10), scale=4.2, spec_strength=0.0, rim_strength=0.10, roughness_export=0.82)
    lib[MAT_CORAL_STONE]     = create_cel_node_material("M_Cel_Stone_CoralCartagena", (0.86, 0.74, 0.54), "GRANITE_SLAB", sec_rgb=(0.94, 0.84, 0.66), scale=2.5, spec_strength=0.0, rim_strength=0.08, roughness_export=0.82)

    lib[MAT_GRANITE_PENOL]   = create_cel_node_material("M_Cel_Granite_Penol", (0.34, 0.36, 0.42), "GRANITE_SLAB", sec_rgb=(0.56, 0.52, 0.46), scale=1.8, spec_strength=0.0, rim_strength=0.10, roughness_export=0.78)
    _hook_2k_texture_to_export_pbr(lib[MAT_GRANITE_PENOL], "granite_penol_2k")

    lib[MAT_BASALT_VOLCANIC] = create_cel_node_material("M_Cel_Basalt_Volcanic", (0.17, 0.16, 0.19), "GRANITE_SLAB", sec_rgb=(0.28, 0.26, 0.30), scale=2.4, spec_strength=0.08, spec_threshold=0.78, rim_strength=0.12, roughness_export=0.76)
    lib[MAT_TATACOA_RED]     = create_cel_node_material("M_Cel_Earth_TatacoaRed", (0.80, 0.30, 0.15), "GRANITE_SLAB", sec_rgb=(0.94, 0.48, 0.22), scale=2.0, spec_strength=0.0, rim_strength=0.12, roughness_export=0.85)
    lib[MAT_TATACOA_GREY]    = create_cel_node_material("M_Cel_Earth_LosHoyosGrey", (0.64, 0.65, 0.62), "GRANITE_SLAB", sec_rgb=(0.80, 0.80, 0.76), scale=2.2, spec_strength=0.0, rim_strength=0.08, roughness_export=0.85)
    lib[MAT_HALITE_PURPLE]   = create_cel_node_material("M_Cel_Salt_ZipaquiraPurple", (0.36, 0.18, 0.62), "GLASS", spec_roughness=0.16, spec_threshold=0.72, spec_strength=0.35, emission_strength=0.35, roughness_export=0.28)
    lib[MAT_SAND_CARIBE]     = create_cel_node_material("M_Cel_Sand_CaribeGold", (0.93, 0.82, 0.58), "GRASS_PAINTERLY", sec_rgb=(0.98, 0.90, 0.70), scale=3.0, spec_strength=0.0, rim_strength=0.06, roughness_export=0.86)
    lib[MAT_SNOW_ANDES]      = create_cel_node_material("M_Cel_Snow_NevadoRuiz", (0.92, 0.96, 1.00), "CAR_PAINT", spec_strength=0.12, spec_threshold=0.80, rim_strength=0.10, roughness_export=0.65)
    lib[MAT_GLACIER_ICE]     = create_cel_node_material("M_Cel_Ice_GlacierBlue", (0.44, 0.84, 0.98), "GLASS", spec_roughness=0.08, spec_threshold=0.66, spec_strength=0.52, emission_strength=0.20, roughness_export=0.10, alpha_export=0.84)

    # Painterly Lush Grass & Foliage (2K tropical_grass_2k hooked!)
    lib[MAT_GRASS_EMERALD]     = create_cel_node_material("M_Cel_Grass_LushEmerald", (0.24, 0.66, 0.22), "GRASS_PAINTERLY", sec_rgb=(0.50, 0.84, 0.26), scale=2.6, spec_strength=0.0, rim_strength=0.14, roughness_export=0.74)
    _hook_2k_texture_to_export_pbr(lib[MAT_GRASS_EMERALD], "tropical_grass_2k")

    lib[MAT_GRASS_LUSH_TIP]    = create_cel_node_material("M_Cel_Grass_SunlitTip", (0.48, 0.82, 0.24), "CAR_PAINT", spec_strength=0.0, rim_strength=0.16, roughness_export=0.68)
    lib[MAT_GRASS_DARK_ROOT]   = create_cel_node_material("M_Cel_Grass_DeepRoot", (0.13, 0.42, 0.16), "CAR_PAINT", spec_strength=0.0, rim_strength=0.06, roughness_export=0.82)
    lib[MAT_GRASS_PARAMO_GOLD] = create_cel_node_material("M_Cel_Grass_ParamoTussock", (0.68, 0.64, 0.26), "GRASS_PAINTERLY", sec_rgb=(0.84, 0.76, 0.34), scale=3.0, spec_strength=0.0, rim_strength=0.14, roughness_export=0.80)
    lib[MAT_GRASS_ARID_DRY]    = create_cel_node_material("M_Cel_Grass_TatacoaScrub", (0.74, 0.60, 0.30), "GRASS_PAINTERLY", sec_rgb=(0.86, 0.72, 0.40), scale=3.2, spec_strength=0.0, rim_strength=0.10, roughness_export=0.85)

    lib[MAT_FOLIAGE_DEEP]      = create_cel_node_material("M_Cel_Foliage_DeepJungle", (0.12, 0.46, 0.19), "GRASS_PAINTERLY", sec_rgb=(0.22, 0.60, 0.24), scale=2.4, spec_strength=0.0, rim_strength=0.12, roughness_export=0.76)
    lib[MAT_FOLIAGE_MID]       = create_cel_node_material("M_Cel_Foliage_TropicalMid", (0.24, 0.66, 0.23), "GRASS_PAINTERLY", sec_rgb=(0.42, 0.80, 0.28), scale=2.4, spec_strength=0.0, rim_strength=0.14, roughness_export=0.74)
    lib[MAT_FOLIAGE_BRIGHT]    = create_cel_node_material("M_Cel_Foliage_SunlitCanopy", (0.48, 0.82, 0.25), "GRASS_PAINTERLY", sec_rgb=(0.64, 0.90, 0.32), scale=2.4, spec_strength=0.0, rim_strength=0.16, roughness_export=0.72)
    lib[MAT_GUADUA_GREEN]      = create_cel_node_material("M_Cel_Guadua_Bamboo", (0.34, 0.68, 0.22), "WOOD", sec_rgb=(0.52, 0.78, 0.28), scale=2.2, spec_strength=0.16, spec_threshold=0.76, roughness_export=0.42)
    lib[MAT_FRAILEJON_VELVET]  = create_cel_node_material("M_Cel_Frailejon_Rosette", (0.68, 0.74, 0.42), "FUR", scale=4.0, spec_strength=0.0, rim_strength=0.22, roughness_export=0.82)
    lib[MAT_MACARENIA_RED]     = create_cel_node_material("M_Cel_Macarenia_Crimson", (0.90, 0.16, 0.44), "GRASS_PAINTERLY", sec_rgb=(0.98, 0.38, 0.62), scale=3.2, spec_strength=0.12, spec_threshold=0.76, roughness_export=0.55)
    lib[MAT_BARK_TRUNK]        = create_cel_node_material("M_Cel_Bark_TropicalTrunk", (0.42, 0.26, 0.15), "WOOD", sec_rgb=(0.30, 0.18, 0.10), scale=2.8, spec_strength=0.0, rim_strength=0.08, roughness_export=0.84)
    lib[MAT_PALM_TRUNK]        = create_cel_node_material("M_Cel_Bark_WaxPalm", (0.68, 0.64, 0.56), "WOOD", sec_rgb=(0.50, 0.46, 0.38), scale=3.6, spec_strength=0.0, rim_strength=0.10, roughness_export=0.78)

    # Interactive Water, Caño Cristales Bed, Lava & Fire (with 2K Textures hooked for Unity!)
    lib[MAT_WATER_SHALLOW] = create_cel_node_material(
        "M_Cel_Water_ShallowCrystal", (0.14, 0.78, 0.90), "WATER_TOON",
        sec_rgb=(0.82, 0.98, 1.00), scale=1.6, spec_roughness=0.08, spec_threshold=0.68,
        spec_strength=0.55, rim_strength=0.22, roughness_export=0.08, emission_strength=0.12, alpha_export=0.74
    )
    _hook_2k_texture_to_export_pbr(lib[MAT_WATER_SHALLOW], "water_stylized_2k", alpha_mode=True)

    lib[MAT_WATER_DEEP] = create_cel_node_material(
        "M_Cel_Water_DeepOcean", (0.06, 0.46, 0.76), "WATER_TOON",
        sec_rgb=(0.38, 0.86, 0.98), scale=1.4, spec_roughness=0.09, spec_threshold=0.68,
        spec_strength=0.50, rim_strength=0.20, roughness_export=0.10, emission_strength=0.08
    )
    _hook_2k_texture_to_export_pbr(lib[MAT_WATER_DEEP], "water_stylized_2k", alpha_mode=False)

    lib[MAT_WATER_FOAM] = create_cel_node_material(
        "M_Cel_Water_FoamCrest", (0.90, 0.98, 1.00),
        emission_strength=1.35, plasma_colors=((1.0, 1.0, 1.0), (0.85, 0.97, 1.0), (0.52, 0.88, 0.98))
    )

    lib[MAT_RIVERBED_5COLOR] = create_cel_node_material(
        "M_Cel_Riverbed_CanoCristales", (0.86, 0.24, 0.44), "GRASS_PAINTERLY",
        sec_rgb=(0.94, 0.78, 0.34), scale=2.2, spec_strength=0.0, rim_strength=0.08, roughness_export=0.58
    )
    _hook_2k_texture_to_export_pbr(lib[MAT_RIVERBED_5COLOR], "cano_cristales_bed_2k")

    lib[MAT_LAVA_MAGMA] = create_cel_node_material(
        "M_Cel_Lava_VolcanicMagma", (1.00, 0.38, 0.05), "LAVA_TOON",
        sec_rgb=(0.14, 0.11, 0.12), scale=1.8, spec_strength=0.0, rim_strength=0.20,
        roughness_export=0.45, emission_strength=1.45
    )
    _hook_2k_texture_to_export_pbr(lib[MAT_LAVA_MAGMA], "lava_volcanic_2k")

    lib[MAT_FIRE_CORE] = create_cel_node_material(
        "M_Cel_Fire_ToonFlame", (1.00, 0.52, 0.06),
        emission_strength=2.1, plasma_colors=((1.0, 0.97, 0.55), (1.0, 0.50, 0.06), (0.90, 0.14, 0.05))
    )
    _hook_2k_texture_to_export_pbr(lib[MAT_FIRE_CORE], "fire_toon_2k")

    lib[MAT_FIRE_ORANGE]  = create_cel_node_material("M_Cel_Ember_Glow", (1.00, 0.32, 0.04), emission_strength=1.8, plasma_colors=((1.0, 0.82, 0.28), (0.98, 0.32, 0.04), (0.64, 0.08, 0.04)))
    lib[MAT_SULFUR_YELLOW]= create_cel_node_material("M_Cel_Sulfur_Crystal", (0.96, 0.88, 0.14), "GLASS", spec_roughness=0.14, spec_threshold=0.70, spec_strength=0.42, emission_strength=0.25, roughness_export=0.25)
    lib[MAT_BIO_MUSHROOM] = create_cel_node_material("M_Cel_Bio_NeonCyan", (0.12, 0.96, 0.78), emission_strength=1.7, plasma_colors=((0.82, 1.0, 0.96), (0.14, 0.95, 0.78), (0.34, 0.24, 0.92)))

    # Colombian Wildlife Materials
    lib[MAT_TONINA_PINK]    = create_cel_node_material("M_Cel_Animal_ToninaPink", (0.97, 0.52, 0.68), "CAR_PAINT", spec_roughness=0.12, spec_threshold=0.72, spec_strength=0.42, roughness_export=0.20)
    lib[MAT_CAIMAN_GREEN]   = create_cel_node_material("M_Cel_Animal_CaimanScale", (0.24, 0.48, 0.20), "TIRE_RUBBER", scale=4.5, spec_strength=0.14, spec_threshold=0.76, roughness_export=0.55)
    lib[MAT_JAGUAR_GOLD]    = create_cel_node_material("M_Cel_Animal_JaguarGold", (0.94, 0.66, 0.16), "CAKE_CRUMB", sec_rgb=(0.18, 0.12, 0.08), scale=5.5, spec_strength=0.0, rim_strength=0.16, roughness_export=0.75)
    lib[MAT_BEAR_BLACK]     = create_cel_node_material("M_Cel_Animal_SpectacledBear", (0.14, 0.13, 0.15), "FUR", scale=4.5, spec_strength=0.0, rim_strength=0.16, roughness_export=0.82)
    lib[MAT_FLAMINGO_CORAL] = create_cel_node_material("M_Cel_Animal_FlamingoCoral", (0.98, 0.36, 0.44), "CAR_PAINT", spec_strength=0.10, spec_threshold=0.78, rim_strength=0.18, roughness_export=0.65)
    lib[MAT_DART_FROG_GOLD] = create_cel_node_material("M_Cel_Animal_GoldenDartFrog", (1.00, 0.80, 0.06), "CAR_PAINT", spec_roughness=0.09, spec_threshold=0.68, spec_strength=0.52, roughness_export=0.14)
    lib[MAT_FOSSIL_IVORY]   = create_cel_node_material("M_Cel_Fossil_BoneIvory", (0.90, 0.86, 0.74), "LEATHER", scale=3.5, spec_strength=0.0, rim_strength=0.10, roughness_export=0.76)
    lib[MAT_CLAY_RAQUIRA]   = create_cel_node_material("M_Cel_Clay_RaquiraPottery", (0.82, 0.38, 0.18), "CAR_PAINT", spec_strength=0.16, spec_threshold=0.76, roughness_export=0.52)

    return lib, mat_out


# ==============================================================================
# ULTRA-FAST LOW/MID-POLY STYLIZED BMESH PRIMITIVES (Optimized for 500 Props!)
# ==============================================================================
def _xf(center=(0, 0, 0), rot_deg=(0, 0, 0), scale=(1, 1, 1)):
    m_t = Matrix.Translation(Vector(center))
    m_r = Euler(tuple(math.radians(a) for a in rot_deg)).to_matrix().to_4x4()
    m_s = Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    return m_t @ m_r @ m_s


def _stamp(bm_dst, bm_src, mat_id, xform=None, smooth=False, uv_scale=2.5, flow_uv=False):
    if xform is not None:
        bmesh.ops.transform(bm_src, matrix=xform, verts=bm_src.verts)
    bmesh.ops.recalc_face_normals(bm_src, faces=bm_src.faces)
    uv_lay = bm_src.loops.layers.uv.verify()
    for f in bm_src.faces:
        f.material_index = int(mat_id)
        f.smooth = smooth
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for lp in f.loops:
            co = lp.vert.co
            if flow_uv:
                # Flow along Y (-Y forward track tangent) so Unity UV-scroll animates water/lava/fire!
                lp[uv_lay].uv = (co.x / uv_scale, co.y / uv_scale)
            elif az >= ax and az >= ay:
                lp[uv_lay].uv = (co.x / uv_scale, co.y / uv_scale)
            elif ax >= ay:
                lp[uv_lay].uv = (co.y / uv_scale, co.z / uv_scale)
            else:
                lp[uv_lay].uv = (co.x / uv_scale, co.z / uv_scale)
    tmp = bpy.data.meshes.new("_tmp_p500")
    bm_src.to_mesh(tmp)
    bm_src.free()
    bm_dst.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)


def p_box(bm, size, center, mat_id, rot_deg=(0, 0, 0), taper_top=1.0, bevel=0.03, smooth=False, flow_uv=False):
    b = bmesh.new()
    bmesh.ops.create_cube(b, size=1.0)
    sx, sy, sz = size
    for v in b.verts:
        x, y, z = v.co.x * sx, v.co.y * sy, v.co.z * sz
        if z > 0 and taper_top != 1.0:
            x *= taper_top
            y *= taper_top
        v.co = Vector((x, y, z))
    if bevel > 1e-4:
        eff = min(bevel, min(sx, sy, sz) * 0.28)
        if eff > 1e-4:
            bmesh.ops.bevel(b, geom=list(b.edges), offset=eff, segments=1, affect='EDGES')
    _stamp(bm, b, mat_id, _xf(center, rot_deg), smooth=smooth, flow_uv=flow_uv)


def p_cyl(bm, r1, r2, depth, center, mat_id, segs=12, rot_deg=(0, 0, 0), smooth=True, flow_uv=False):
    b = bmesh.new()
    bmesh.ops.create_cone(b, cap_ends=True, cap_tris=False, segments=max(6, segs), radius1=max(0.002, r1), radius2=max(0.002, r2), depth=depth)
    _stamp(bm, b, mat_id, _xf(center, rot_deg), smooth=smooth, flow_uv=flow_uv)


def p_sphere(bm, rad, center, mat_id, segs=12, rings=8, rot_deg=(0, 0, 0), smooth=True, jitter=0.0, seed=1):
    b = bmesh.new()
    bmesh.ops.create_uvsphere(b, u_segments=max(6, segs), v_segments=max(5, rings), radius=1.0)
    rx, ry, rz = rad if isinstance(rad, (tuple, list)) else (rad, rad, rad)
    rnd = random.Random(seed)
    for v in b.verts:
        j = 1.0 + (rnd.uniform(-jitter, jitter) if jitter > 0 else 0.0)
        v.co = Vector((v.co.x * rx * j, v.co.y * ry * j, v.co.z * rz * j))
    _stamp(bm, b, mat_id, _xf(center, rot_deg), smooth=smooth)


def p_ico(bm, rad, center, mat_id, subdiv=1, scale_xyz=(1, 1, 1), jitter=0.14, seed=1, smooth=False, flat_bottom=False):
    """Stylized Cairn / Mario Kart faceted organic rock / crown / boulder primitive."""
    b = bmesh.new()
    bmesh.ops.create_icosphere(b, subdivisions=subdiv, radius=rad)
    rnd = random.Random(seed)
    sx, sy, sz = scale_xyz
    for v in b.verts:
        jx = 1.0 + rnd.uniform(-jitter, jitter)
        jy = 1.0 + rnd.uniform(-jitter, jitter)
        jz = 1.0 + rnd.uniform(-jitter, jitter)
        z_val = v.co.z * sz * jz
        if flat_bottom and z_val < -rad * sz * 0.35:
            z_val = -rad * sz * 0.35
        v.co = Vector((v.co.x * sx * jx, v.co.y * sy * jy, z_val))
    _stamp(bm, b, mat_id, _xf(center), smooth=smooth)


def p_torus(bm, maj_r, min_r, center, mat_id, maj_seg=18, min_seg=8, rot_deg=(0, 0, 0), arc_deg=360.0, smooth=True):
    b = bmesh.new()
    closed = abs(arc_deg - 360.0) < 1e-3
    steps = maj_seg if closed else maj_seg + 1
    rings = []
    for i in range(steps):
        t = i / float(maj_seg)
        a = math.radians(arc_deg * t)
        ca, sa = math.cos(a), math.sin(a)
        ring = []
        for j in range(min_seg):
            ba = 2.0 * math.pi * j / min_seg
            r = maj_r + min_r * math.cos(ba)
            z = min_r * math.sin(ba)
            ring.append(b.verts.new((r * ca, r * sa, z)))
        rings.append(ring)
    cnt = maj_seg
    for i in range(cnt):
        r1 = rings[i]
        r2 = rings[(i + 1) % len(rings)]
        for j in range(min_seg):
            nj = (j + 1) % min_seg
            b.faces.new((r1[j], r2[j], r2[nj], r1[nj]))
    if not closed and len(rings) >= 2:
        b.faces.new(list(reversed(rings[0])))
        b.faces.new(rings[-1])
    _stamp(bm, b, mat_id, _xf(center, rot_deg), smooth=smooth)


def p_tube(bm, pts, radii, mat_id, sides=10, smooth=True):
    """Fast parallel-frame curved 3D tube for trunks, necks, tails, horns, arches, vines & flames."""
    n = len(pts)
    if n < 2:
        return
    r_list = [float(radii)] * n if isinstance(radii, (int, float)) else [float(r) for r in radii]
    vecs = [Vector(p) for p in pts]
    tans = []
    for i in range(n):
        if i == 0:
            t = vecs[1] - vecs[0]
        elif i == n - 1:
            t = vecs[-1] - vecs[-2]
        else:
            t = vecs[i + 1] - vecs[i - 1]
        tans.append(t.normalized() if t.length > 1e-6 else Vector((0, 0, 1)))

    b = bmesh.new()
    ref = Vector((0, 1, 0)) if abs(tans[0].y) < 0.85 else Vector((1, 0, 0))
    nrm = (ref - tans[0] * ref.dot(tans[0])).normalized()
    rings = []
    for i in range(n):
        ti = tans[i]
        if i > 0:
            ax = tans[i - 1].cross(ti)
            if ax.length > 1e-6:
                ang = math.acos(max(-1.0, min(1.0, tans[i - 1].dot(ti))))
                nrm = (Matrix.Rotation(ang, 3, ax.normalized()) @ nrm).normalized()
        nrm = (nrm - ti * nrm.dot(ti)).normalized()
        bn = ti.cross(nrm).normalized()
        ring = []
        rr = max(0.003, r_list[i])
        for k in range(sides):
            a = 2.0 * math.pi * k / sides
            ring.append(b.verts.new(vecs[i] + nrm * (math.cos(a) * rr) + bn * (math.sin(a) * rr)))
        rings.append(ring)

    for i in range(n - 1):
        for k in range(sides):
            nk = (k + 1) % sides
            b.faces.new((rings[i][k], rings[i][nk], rings[i + 1][nk], rings[i + 1][k]))
    vs = b.verts.new(vecs[0] - tans[0] * (r_list[0] * 0.3))
    ve = b.verts.new(vecs[-1] + tans[-1] * (r_list[-1] * 0.3))
    for k in range(sides):
        nk = (k + 1) % sides
        b.faces.new((vs, rings[0][nk], rings[0][k]))
        b.faces.new((rings[-1][k], rings[-1][nk], ve))
    _stamp(bm, b, mat_id, smooth=smooth)


def p_gable_roof(bm, cx, cy, z0, w, d, h, mat_id, overhang=0.45):
    b = bmesh.new()
    hw, hd = w * 0.5 + overhang, d * 0.5 + overhang
    v = [b.verts.new(p) for p in [
        (cx - hw, cy - hd, z0), (cx + hw, cy - hd, z0),
        (cx + hw, cy + hd, z0), (cx - hw, cy + hd, z0),
        (cx - hw, cy, z0 + h),  (cx + hw, cy, z0 + h),
    ]]
    for fi in [(0, 1, 5, 4), (2, 3, 4, 5), (0, 4, 3), (1, 2, 5), (0, 3, 2, 1)]:
        b.faces.new([v[i] for i in fi])
    _stamp(bm, b, mat_id, smooth=False)


# ==============================================================================
# DEDICATED 3D STYLIZED PROCEDURAL GRASS & FOLIAGE SCULPTORS (GPU-Instance Ready!)
# ==============================================================================
def add_grass_blade(bm, base_xyz, height, width, lean_xy, mat_id, curve=0.35):
    """Sculpts a crisp 3D curved stylized grass blade (7 verts, 5 tris — zero flat alpha-card glitches!)."""
    b = bmesh.new()
    bx, by, bz = base_xyz
    lx, ly = lean_xy
    # Perpendicular direction in XY so blade faces outward cleanly with volume camber
    plen = math.hypot(lx, ly)
    if plen < 1e-4:
        px, py = 1.0, 0.0
    else:
        px, py = -ly / plen, lx / plen
    hw = width * 0.5
    # Root left/right/ridge, mid left/right, sharp curved tip
    v0 = b.verts.new((bx - px * hw, by - py * hw, bz))
    v1 = b.verts.new((bx + px * hw, by + py * hw, bz))
    v2 = b.verts.new((bx + lx * 0.35 - px * hw * 0.65, by + ly * 0.35 - py * hw * 0.65, bz + height * 0.52))
    v3 = b.verts.new((bx + lx * 0.35 + px * hw * 0.65, by + ly * 0.35 + py * hw * 0.65, bz + height * 0.52))
    v_tip = b.verts.new((bx + lx * (1.0 + curve), by + ly * (1.0 + curve), bz + height))
    # Double-sided cambered blade prism so normals & outlines read from all angles!
    v_back = b.verts.new((bx + lx * 0.25 - lx * 0.08, by + ly * 0.25 - ly * 0.08, bz + height * 0.35))
    b.faces.new((v0, v1, v3, v2))
    b.faces.new((v2, v3, v_tip))
    b.faces.new((v1, v0, v_back))
    b.faces.new((v0, v2, v_tip, v_back))
    b.faces.new((v3, v1, v_back, v_tip))
    _stamp(bm, b, mat_id, smooth=False)


def build_stylized_grass_patch(
    bm,
    radius_x=0.9,
    radius_y=0.9,
    blade_count=22,
    h_range=(0.35, 0.85),
    w_range=(0.10, 0.19),
    mat_root=MAT_GRASS_DARK_ROOT,
    mat_mid=MAT_GRASS_EMERALD,
    mat_tip=MAT_GRASS_LUSH_TIP,
    flower_mat=None,
    flower_count=0,
    base_mound=True,
    seed=42,
):
    """Builds a lush, wind-swept Ghibli/Mario Kart 3D grass cluster for Unity procedural scattering."""
    rnd = random.Random(seed)
    if base_mound:
        p_cyl(bm, max(radius_x, radius_y) * 0.82, max(radius_x, radius_y) * 0.65, 0.08, (0, 0, 0.04), mat_mid, segs=10, smooth=False)
    mats = [mat_root, mat_mid, mat_mid, mat_tip, mat_tip]
    for i in range(blade_count):
        ang = 2.0 * math.pi * (i / max(1, blade_count)) + rnd.uniform(-0.25, 0.25)
        dist = math.sqrt(rnd.uniform(0.04, 0.92))
        bx = math.cos(ang) * radius_x * 0.72 * dist
        by = math.sin(ang) * radius_y * 0.72 * dist
        bh = rnd.uniform(*h_range) * (1.12 - 0.35 * dist)
        bw = rnd.uniform(*w_range)
        lean_mag = bh * rnd.uniform(0.28, 0.62)
        b_ang = ang + rnd.uniform(-0.35, 0.35)
        m_pick = mats[i % len(mats)] if dist > 0.28 else mat_tip
        add_grass_blade(bm, (bx, by, 0.03), bh, bw, (math.cos(b_ang) * lean_mag, math.sin(b_ang) * lean_mag), m_pick)

    if flower_mat is not None and flower_count > 0:
        for k in range(flower_count):
            fa = 2.0 * math.pi * k / flower_count + rnd.uniform(-0.3, 0.3)
            fr = rnd.uniform(0.18, 0.68)
            fx, fy = math.cos(fa) * radius_x * fr, math.sin(fa) * radius_y * fr
            fh = rnd.uniform(h_range[0] * 0.9, h_range[1] * 1.05)
            p_cyl(bm, 0.025, 0.02, fh, (fx, fy, fh * 0.5), mat_root, segs=6)
            for p_i in range(5):
                pa = 2.0 * math.pi * p_i / 5.0
                p_sphere(bm, (0.075, 0.055, 0.035), (fx + math.cos(pa) * 0.07, fy + math.sin(pa) * 0.07, fh + 0.02), flower_mat, segs=7, rings=5, rot_deg=(0, 0, math.degrees(pa)))
            p_sphere(bm, 0.048, (fx, fy, fh + 0.035), MAT_CHIVA_YELLOW, segs=7, rings=5)


# ==============================================================================
# EXPRESSIVE STYLIZED COLOMBIAN WILDLIFE BUILDERS (30+ Native Species!)
# ==============================================================================
def add_toon_eyes(bm, head_pos, side_x, fwd_y, up_z, eye_r=0.065, glow_mat=None):
    hx, hy, hz = head_pos
    for sx in (-1, 1):
        p_sphere(bm, eye_r, (hx + sx * side_x, hy + fwd_y, hz + up_z), glow_mat or MAT_PURE_WHITE, segs=8, rings=6)
        if glow_mat is None:
            p_sphere(bm, eye_r * 0.52, (hx + sx * (side_x + eye_r * 0.25), hy + fwd_y - eye_r * 0.55, hz + up_z), MAT_MATTE_CHARCOAL, segs=7, rings=5)


def build_colombian_quadruped(
    bm,
    body_mat,
    accent_mat,
    scale=1.0,
    body_len=1.4,
    body_w=0.68,
    body_h=0.62,
    leg_h=0.58,
    neck_h=0.35,
    snout_len=0.36,
    ear_size=0.14,
    horns=False,
    pack_sacks=False,
    spectacles=False,
    long_snout=False,
    rolled_ball=False,
    rearing=False,
):
    """Builds unmistakable stylized Colombian mammals: Chigüiro, Oso de Anteojos, Jaguar, Mula, Toro, Danta, Llama, Oso Hormiguero, Armadillo, Perro!"""
    s = scale
    if rolled_ball:
        # Armadillo / Gurre rolled into bouncy Mario Kart hazard ball!
        p_sphere(bm, (0.62 * s, 0.62 * s, 0.58 * s), (0, 0, 0.58 * s), body_mat, segs=14, rings=10)
        for i in range(5):
            ang = -50 + i * 25
            p_torus(bm, 0.60 * s, 0.055 * s, (0, 0, 0.58 * s), accent_mat, maj_seg=16, min_seg=6, rot_deg=(ang, 90, 0))
        add_toon_eyes(bm, (0, -0.52 * s, 0.55 * s), 0.16 * s, -0.06 * s, 0.04 * s, eye_r=0.06 * s)
        return

    if rearing:
        # Standing Spectacled Bear (Oso de Anteojos)
        p_sphere(bm, (0.55 * s, 0.48 * s, 0.78 * s), (0, 0, 1.05 * s), body_mat, segs=12, rings=9)
        p_sphere(bm, (0.38 * s, 0.22 * s, 0.45 * s), (0, -0.32 * s, 1.12 * s), accent_mat, segs=10, rings=7)
        for sx in (-1, 1):
            p_cyl(bm, 0.18 * s, 0.16 * s, 0.55 * s, (sx * 0.28 * s, 0, 0.27 * s), body_mat, segs=10)
            p_cyl(bm, 0.14 * s, 0.12 * s, 0.58 * s, (sx * 0.52 * s, -0.22 * s, 1.42 * s), body_mat, segs=10, rot_deg=(28, sx * -26, 0))
            p_sphere(bm, 0.13 * s, (sx * 0.30 * s, 0, 1.98 * s), body_mat, segs=8, rings=6)
        p_sphere(bm, (0.38 * s, 0.36 * s, 0.35 * s), (0, -0.10 * s, 1.82 * s), body_mat, segs=12, rings=9)
        p_sphere(bm, (0.20 * s, 0.22 * s, 0.16 * s), (0, -0.40 * s, 1.74 * s), accent_mat, segs=10, rings=7)
        if spectacles:
            for sx in (-1, 1):
                p_torus(bm, 0.11 * s, 0.032 * s, (sx * 0.15 * s, -0.38 * s, 1.86 * s), MAT_SILLETA_CREAM, maj_seg=12, min_seg=6, rot_deg=(90, 0, 0))
        add_toon_eyes(bm, (0, -0.38 * s, 1.86 * s), 0.15 * s, -0.04 * s, 0.0, eye_r=0.055 * s)
        return

    bz = (leg_h + body_h * 0.42) * s
    # Torso
    p_sphere(bm, (body_w * 0.5 * s, body_len * 0.52 * s, body_h * 0.5 * s), (0, 0, bz), body_mat, segs=12, rings=9)
    # 4 sturdy legs + hooves/paws
    lx_off = body_w * 0.32 * s
    ly_off = body_len * 0.34 * s
    for sx in (-1, 1):
        for sy in (-1, 1):
            p_cyl(bm, 0.11 * s, 0.085 * s, leg_h * s, (sx * lx_off, sy * ly_off, leg_h * 0.5 * s), body_mat, segs=9)
            p_cyl(bm, 0.095 * s, 0.10 * s, 0.10 * s, (sx * lx_off, sy * ly_off, 0.05 * s), MAT_MATTE_CHARCOAL, segs=9)

    # Neck & Head facing -Y
    hy = -(body_len * 0.48 + 0.14) * s
    hz = bz + (body_h * 0.28 + neck_h) * s
    if neck_h > 0.15:
        p_cyl(bm, 0.18 * s, 0.14 * s, (neck_h + 0.3) * s, (0, hy * 0.82, bz + neck_h * 0.55 * s), body_mat, segs=10, rot_deg=(-24, 0, 0))
    p_sphere(bm, (0.26 * s, 0.28 * s, 0.25 * s), (0, hy, hz), body_mat, segs=11, rings=8)

    if long_snout:
        # Oso Hormiguero / Danta tapered curved snout
        p_tube(bm, [(0, hy - 0.15 * s, hz), (0, hy - 0.55 * s, hz - 0.08 * s), (0, hy - 0.92 * s, hz - 0.24 * s)], [0.16 * s, 0.10 * s, 0.05 * s], accent_mat, sides=9)
    else:
        p_box(bm, (0.30 * s, snout_len * s, 0.24 * s), (0, hy - (0.20 + snout_len * 0.35) * s, hz - 0.04 * s), accent_mat, bevel=0.05 * s, smooth=True)

    add_toon_eyes(bm, (0, hy, hz), 0.19 * s, -0.14 * s, 0.06 * s, eye_r=0.055 * s)
    for sx in (-1, 1):
        p_sphere(bm, (ear_size * 0.55 * s, ear_size * 0.4 * s, ear_size * s), (sx * 0.21 * s, hy + 0.06 * s, hz + 0.22 * s), body_mat, segs=8, rings=6, rot_deg=(0, sx * 22, 0))
        if horns:
            p_tube(bm, [(sx * 0.18 * s, hy, hz + 0.18 * s), (sx * 0.48 * s, hy - 0.12 * s, hz + 0.32 * s), (sx * 0.56 * s, hy - 0.34 * s, hz + 0.52 * s)], [0.07 * s, 0.05 * s, 0.018 * s], MAT_FOSSIL_IVORY, sides=8)

    # Tail
    p_tube(bm, [(0, body_len * 0.48 * s, bz + 0.08 * s), (0, (body_len * 0.48 + 0.32) * s, bz - 0.06 * s), (0, (body_len * 0.48 + 0.52) * s, bz - 0.24 * s)], [0.09 * s, 0.07 * s, 0.04 * s], accent_mat, sides=8)

    if pack_sacks:
        # Mula Arriera Cafetera saddlebags & Café de Colombia sacks!
        p_box(bm, (body_w * 1.15 * s, 0.72 * s, 0.36 * s), (0, 0, bz + body_h * 0.32 * s), MAT_SADDLE_TAN, bevel=0.04 * s)
        for sx in (-1, 1):
            p_sphere(bm, (0.24 * s, 0.36 * s, 0.28 * s), (sx * (body_w * 0.56) * s, 0, bz + 0.14 * s), MAT_BURLAP_CAFE, segs=10, rings=7)
        p_cyl(bm, 0.22 * s, 0.22 * s, 0.68 * s, (0, 0, bz + (body_h * 0.52 + 0.14) * s), MAT_BURLAP_CAFE, segs=10, rot_deg=(0, 90, 0))


def build_colombian_bird(
    bm,
    body_mat,
    wing_mat,
    beak_mat=MAT_CHIVA_YELLOW,
    crest_mat=None,
    scale=1.0,
    wingspan=2.2,
    long_legs=False,
    big_toucan_beak=False,
    pendulum_tail=False,
    perch_height=0.9,
    flying=False,
):
    """Sculpts Cóndor de los Andes, Guacamaya Tricolor, Tucán, Barranquero, Colibrí, Loro, Pelícano, Flamenco, Águila!"""
    s = scale
    z0 = perch_height * s
    if not flying and not long_legs:
        # Stone/wood perch pedestal
        p_cyl(bm, 0.42 * s, 0.34 * s, z0, (0, 0, z0 * 0.5), MAT_BARK_TRUNK, segs=10, smooth=False)
    elif long_legs:
        # Flamingo / wading bird in shallow water ring
        p_cyl(bm, 0.55 * s, 0.62 * s, 0.08 * s, (0, 0, 0.04 * s), MAT_WATER_SHALLOW, segs=12)
        for sx in (-1, 1):
            p_cyl(bm, 0.035 * s, 0.03 * s, z0, (sx * 0.14 * s, 0, z0 * 0.5), MAT_FLAMINGO_CORAL, segs=7)

    # Bird torso & head
    p_sphere(bm, (0.30 * s, 0.44 * s, 0.32 * s), (0, 0, z0 + 0.28 * s), body_mat, segs=11, rings=8, rot_deg=(-18, 0, 0))
    hz = z0 + (0.92 if long_legs else 0.62) * s
    if long_legs:
        p_tube(bm, [(0, -0.22 * s, z0 + 0.38 * s), (0, -0.42 * s, z0 + 0.65 * s), (0, -0.26 * s, hz)], [0.08 * s, 0.065 * s, 0.07 * s], body_mat, sides=8)
    p_sphere(bm, 0.21 * s, (0, -0.28 * s, hz), crest_mat or body_mat, segs=10, rings=8)
    add_toon_eyes(bm, (0, -0.28 * s, hz), 0.15 * s, -0.10 * s, 0.04 * s, eye_r=0.048 * s)

    # Beak
    b_len = (0.62 if big_toucan_beak else 0.30) * s
    b_rad = (0.14 if big_toucan_beak else 0.08) * s
    p_cyl(bm, b_rad, 0.015 * s, b_len, (0, -0.28 * s - b_len * 0.5 - 0.12 * s, hz - 0.02 * s), beak_mat, segs=9, rot_deg=(82, 0, 0))

    # Wings (dramatic outstretched wingspan if flying/condor/macaw, or folded!)
    for sx in (-1, 1):
        if flying or wingspan > 1.8:
            hw = wingspan * 0.5 * s
            p_box(bm, (hw * 0.58, 0.38 * s, 0.08 * s), (sx * (0.25 * s + hw * 0.28), 0.02 * s, z0 + 0.36 * s), wing_mat, rot_deg=(0, sx * -14, sx * 8), bevel=0.02 * s)
            p_box(bm, (hw * 0.52, 0.28 * s, 0.06 * s), (sx * (0.25 * s + hw * 0.72), 0.10 * s, z0 + 0.48 * s), crest_mat or body_mat, rot_deg=(0, sx * 10, sx * 18), bevel=0.02 * s)
        else:
            p_sphere(bm, (0.11 * s, 0.38 * s, 0.22 * s), (sx * 0.27 * s, 0.04 * s, z0 + 0.28 * s), wing_mat, segs=9, rings=7)

    # Tail (Barranquero racket-pendulum tail or fanned macaw/condor tail!)
    if pendulum_tail:
        p_cyl(bm, 0.025 * s, 0.02 * s, 0.85 * s, (0, 0.65 * s, z0 - 0.08 * s), MAT_SILLETA_BLUE, segs=6, rot_deg=(-52, 0, 0))
        p_sphere(bm, (0.14 * s, 0.20 * s, 0.04 * s), (0, 0.98 * s, z0 - 0.34 * s), MAT_EMERALD_GLOW, segs=9, rings=6, rot_deg=(-38, 0, 0))
    else:
        p_box(bm, (0.28 * s, 0.52 * s, 0.06 * s), (0, 0.52 * s, z0 + 0.14 * s), wing_mat, rot_deg=(-22, 0, 0), taper_top=1.3)


# ==============================================================================
# INTERACTIVE WATER, FIRE, LAVA & MARIO KART TRACK OBSTACLE BUILDERS
# ==============================================================================
def build_unity_shallow_water_tile(width=8.0, length=8.0, bed_mat=MAT_RIVERBED_5COLOR, shoreline_rocks=True, seed=7):
    """
    Returns a 2-object list `[road_bed_obj, fx_water_obj]` ready for FBX export:
      1. `Road_RiverBed` (smooth drivable collider surface at Z=0 so Unity karts race smoothly through water!)
      2. `FX_Water_Surface` (translucent UV-flow-mapped water surface at Z=0.22m + cartoon shoreline foam!)
    """
    bm_bed = bmesh.new()
    p_box(bm_bed, (width, length, 0.16), (0, 0, -0.08), bed_mat, bevel=0.02, flow_uv=True)
    if shoreline_rocks:
        rnd = random.Random(seed)
        for sx in (-1, 1):
            for k in range(4):
                yy = -length * 0.38 + k * (length * 0.25)
                p_ico(bm_bed, rnd.uniform(0.45, 0.72), (sx * (width * 0.46), yy, 0.18), MAT_GRANITE_PENOL, subdiv=1, scale_xyz=(1.2, 1.3, 0.65), seed=seed + k * 5 + sx, flat_bottom=True)

    bm_wat = bmesh.new()
    p_box(bm_wat, (width * 0.96, length, 0.06), (0, 0, 0.19), MAT_WATER_SHALLOW, bevel=0.005, flow_uv=True)
    # Shoreline scrolling foam ribbons along left/right edges
    for sx in (-1, 1):
        p_box(bm_wat, (0.42, length, 0.07), (sx * (width * 0.44), 0, 0.205), MAT_WATER_FOAM, bevel=0.01, flow_uv=True)
    return [("Road_RiverBed", bm_bed, 0.0), ("FX_Water_Surface", bm_wat, 0.0)]


def build_unity_deep_water_tile(width=10.0, length=10.0):
    """Named `Water_Deep_Surface` so falling onto it in Unity automatically triggers KartRescue!"""
    bm = bmesh.new()
    p_box(bm, (width, length, 0.30), (0, 0, -0.15), MAT_WATER_DEEP, bevel=0.01, flow_uv=True)
    for r in (1.8, 3.6):
        p_torus(bm, r, 0.07, (0, 0, 0.02), MAT_WATER_FOAM, maj_seg=20, min_seg=6)
    return [("Water_Deep_Surface", bm, 0.0)]


def build_fire_jet_ring_or_totem(bm, kind="ring", scale=1.0):
    """Builds vibrant 3-band Cel-Toon interactive Fire Hazards (Ring of Fire, Spinning Flamethrower Totem, Brazier, Geyser)."""
    s = scale
    if kind == "ring":
        # Giant jump-through Ring of Fire with volcanic stone pedestal & stepped flame spikes!
        p_box(bm, (5.8 * s, 1.2 * s, 0.45 * s), (0, 0, 0.225 * s), MAT_BASALT_VOLCANIC, bevel=0.06 * s)
        R = 2.6 * s
        cz = 3.05 * s
        p_torus(bm, R, 0.22 * s, (0, 0, cz), MAT_BASALT_VOLCANIC, maj_seg=24, min_seg=8, rot_deg=(90, 0, 0))
        p_torus(bm, R, 0.30 * s, (0, 0, cz), MAT_FIRE_CORE, maj_seg=24, min_seg=8, rot_deg=(90, 0, 0))
        for k in range(16):
            ang = 2.0 * math.pi * k / 16.0
            fx, fz = math.cos(ang) * (R + 0.32 * s), cz + math.sin(ang) * (R + 0.32 * s)
            p_cyl(bm, 0.22 * s, 0.02 * s, 0.72 * s, (fx, 0, fz), MAT_FIRE_CORE if k % 2 == 0 else MAT_FIRE_ORANGE, segs=7, rot_deg=(0, math.degrees(ang) + 90, 0))
    elif kind == "totem":
        # Pre-Columbian Spinning Flamethrower Totem!
        p_cyl(bm, 0.85 * s, 0.72 * s, 0.55 * s, (0, 0, 0.275 * s), MAT_BASALT_VOLCANIC, segs=10, smooth=False)
        p_cyl(bm, 0.58 * s, 0.54 * s, 2.6 * s, (0, 0, 1.85 * s), MAT_STONE_COL if False else MAT_GRANITE_PENOL, segs=10, smooth=False)
        p_torus(bm, 0.62 * s, 0.08 * s, (0, 0, 2.2 * s), MAT_MUISCA_GOLD, maj_seg=14, min_seg=6)
        add_toon_eyes(bm, (0, -0.48 * s, 2.55 * s), 0.22 * s, -0.08 * s, 0.0, eye_r=0.11 * s, glow_mat=MAT_FIRE_CORE)
        # Twin horizontal flame jets shooting left/right + crown fire!
        for sx in (-1, 1):
            p_cyl(bm, 0.18 * s, 0.22 * s, 0.35 * s, (sx * 0.65 * s, 0, 1.45 * s), MAT_MUISCA_GOLD, segs=8, rot_deg=(0, sx * 90, 0))
            p_cyl(bm, 0.26 * s, 0.04 * s, 2.2 * s, (sx * 1.85 * s, 0, 1.45 * s), MAT_FIRE_CORE, segs=9, rot_deg=(0, sx * 90, 0), flow_uv=True)
        p_cyl(bm, 0.45 * s, 0.05 * s, 1.15 * s, (0, 0, 3.65 * s), MAT_FIRE_CORE, segs=9, flow_uv=True)
    else:
        # Blazing Colonial / Llanero Brazier or Campfire
        p_cyl(bm, 0.85 * s, 0.65 * s, 0.55 * s, (0, 0, 0.275 * s), MAT_BASALT_VOLCANIC, segs=10, smooth=False)
        for k in range(5):
            a = 2.0 * math.pi * k / 5.0
            p_cyl(bm, 0.28 * s, 0.03 * s, 1.35 * s, (math.cos(a) * 0.22 * s, math.sin(a) * 0.22 * s, 1.05 * s), MAT_FIRE_CORE if k % 2 == 0 else MAT_FIRE_ORANGE, segs=8, rot_deg=(math.sin(a) * 14, -math.cos(a) * 14, 0), flow_uv=True)


def build_lava_feature(bm, kind="river", scale=1.0):
    """Builds Volcanic Lava Interactive Modules: molten river tile, erupting lava geyser, rolling magma meteor, cracked basalt bridge!"""
    s = scale
    if kind == "river":
        p_box(bm, (8.0 * s, 8.0 * s, 0.24 * s), (0, 0, 0.12 * s), MAT_LAVA_MAGMA, bevel=0.02, flow_uv=True)
        for sx in (-1, 1):
            p_box(bm, (0.85 * s, 8.0 * s, 0.48 * s), (sx * 3.65 * s, 0, 0.24 * s), MAT_BASALT_VOLCANIC, bevel=0.08, smooth=False)
        # Stepping basalt crust islands
        for (ix, iy, ir) in [(-1.4, -1.8, 0.85), (1.3, 0.4, 0.95), (-0.6, 2.2, 0.75)]:
            p_cyl(bm, ir * s, ir * 0.88 * s, 0.34 * s, (ix * s, iy * s, 0.19 * s), MAT_BASALT_VOLCANIC, segs=8, smooth=False)
    elif kind == "geyser":
        p_cyl(bm, 1.65 * s, 0.95 * s, 0.85 * s, (0, 0, 0.425 * s), MAT_BASALT_VOLCANIC, segs=10, smooth=False)
        p_torus(bm, 0.82 * s, 0.18 * s, (0, 0, 0.86 * s), MAT_LAVA_MAGMA, maj_seg=14, min_seg=6)
        p_cyl(bm, 0.62 * s, 0.22 * s, 3.8 * s, (0, 0, 2.65 * s), MAT_FIRE_CORE, segs=10, flow_uv=True)
        for k in range(6):
            a = 2.0 * math.pi * k / 6.0
            p_sphere(bm, 0.22 * s, (math.cos(a) * 0.88 * s, math.sin(a) * 0.88 * s, (1.8 + (k % 3) * 0.85) * s), MAT_FIRE_ORANGE, segs=8, rings=6)
    elif kind == "boulder":
        # Rolling Magma Meteor Boulder (centered grounded Z=0, radius ~1.1m)
        p_ico(bm, 1.15 * s, (0, 0, 1.12 * s), MAT_BASALT_VOLCANIC, subdiv=2, jitter=0.10, seed=99, smooth=False)
        p_ico(bm, 1.07 * s, (0, 0, 1.12 * s), MAT_FIRE_CORE, subdiv=1, jitter=0.18, seed=31, smooth=False)
    elif kind == "bridge":
        # Cracked Basalt Bridge over Molten Magma
        p_box(bm, (5.2 * s, 8.0 * s, 0.18 * s), (0, 0, 0.09 * s), MAT_LAVA_MAGMA, flow_uv=True)
        for sx in (-1, 1):
            p_box(bm, (0.65 * s, 8.0 * s, 1.05 * s), (sx * 2.4 * s, 0, 0.525 * s), MAT_BASALT_VOLCANIC, bevel=0.06, smooth=False)
        for i in range(5):
            yy = -3.1 * s + i * 1.55 * s
            p_box(bm, (4.1 * s, 1.28 * s, 0.32 * s), (0, yy, 0.42 * s), MAT_BASALT_VOLCANIC, rot_deg=(0, 0, (-2.5 if i % 2 else 2.0)), bevel=0.05, smooth=False)


# ==============================================================================
# OBJECT SPAWNING, TOON OUTLINE MODIFIER & UNITY FBX EXPORTER
# ==============================================================================
def finalize_prop_objects(prop_name, part_specs, mat_lib, mat_out, coll, default_outline=0.028):
    """
    Converts list of `(sub_name, bmesh, outline_thickness)` or a single `bmesh`
    into clean multi-slot Cel-Shaded + Outlined Blender Mesh Object(s).
    """
    if isinstance(part_specs, bmesh.types.BMesh):
        part_specs = [(prop_name, part_specs, default_outline)]

    created = []
    for sub_name, bm, out_thick in part_specs:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        used_ids = sorted({f.material_index for f in bm.faces})
        if not used_ids:
            used_ids = [MAT_PURE_WHITE]
        remap = {mid: idx for idx, mid in enumerate(used_ids)}
        for f in bm.faces:
            f.material_index = remap[f.material_index]

        me = bpy.data.meshes.new(sub_name + "_Mesh")
        bm.to_mesh(me)
        bm.free()

        for mid in used_ids:
            me.materials.append(mat_lib.get(mid) or mat_lib[MAT_PURE_WHITE])

        ob = bpy.data.objects.new(sub_name, me)
        coll.objects.link(ob)

        if out_thick > 1e-4 and mat_out is not None:
            me.materials.append(mat_out)
            mod = ob.modifiers.new("Toon_Ink_Outline", 'SOLIDIFY')
            mod.thickness = out_thick
            mod.offset = 1.0
            mod.use_flip_normals = True
            mod.use_rim = False
            mod.use_quality_normals = True
            mod.material_offset = len(used_ids)

        created.append(ob)

    # If multi-part (e.g., Road_RiverBed + FX_Water_Surface), parent under a root Empty at (0,0,0)
    if len(created) > 1:
        root = bpy.data.objects.new(prop_name, None)
        root.empty_display_type = 'PLAIN_AXES'
        root.empty_display_size = 0.5
        coll.objects.link(root)
        for c in created:
            c.parent = root
        return root, created
    return created[0], created


def export_prop_fbx(root_or_obj, mesh_objs, out_paths):
    """Exports prop at world origin (0,0,0) in PBR/Unity mode to one or more target FBX filepaths."""
    saved_loc = Vector(root_or_obj.location)
    root_or_obj.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action='DESELECT')
    if root_or_obj.type == 'EMPTY':
        root_or_obj.select_set(True)
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]

    first_path = out_paths[0]
    os.makedirs(os.path.dirname(first_path), exist_ok=True)
    obj_types = {'EMPTY', 'MESH'} if root_or_obj.type == 'EMPTY' else {'MESH'}
    bpy.ops.export_scene.fbx(
        filepath=first_path,
        use_selection=True,
        object_types=obj_types,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='AUTO',
    )
    import shutil
    for extra_p in out_paths[1:]:
        os.makedirs(os.path.dirname(extra_p), exist_ok=True)
        shutil.copy2(first_path, extra_p)

    root_or_obj.location = saved_loc
    bpy.context.view_layer.update()
