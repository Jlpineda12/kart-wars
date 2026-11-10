"""
Kart Wars Colombia — Modular Procedural Map Props & Mario Kart Obstacles Kit
============================================================================
Builds 27 game-ready Cel-Shaded + Inverted-Hull Ink Outlined 3D props across 4 collections,
inspired directly by the 20 ConceptArt_ColombianMaps bocetos:

  1. 01_Arboles_Flora_Colombia (7 regional trees & plants):
     - Prop_Tree_01_Ceiba_Amazona
     - Prop_Tree_02_Guadua_Bambu_Cluster
     - Prop_Tree_03_Frailejon_Paramo
     - Prop_Tree_04_Guayacan_Amarillo
     - Prop_Tree_05_Palma_Caribe_Cocotero
     - Prop_Tree_06_Cactus_Tatacoa
     - Prop_Flora_07_Victoria_Regia_Pad

  2. 02_Casas_Arquitectura_Colombia (6 modular regional houses/buildings):
     - Prop_House_01_Casa_Paisa_Zocalos
     - Prop_House_02_Hacienda_Cafetera
     - Prop_House_03_Casa_Colonial_Cartagena
     - Prop_House_04_Casa_Comuna13_Graffiti
     - Prop_House_05_Arcos_VillaDeLeyva
     - Prop_House_06_Kiosco_Playa_Wayuu

  3. 03_Cajas_Bultos_Cultura (6 crates, sacks, containers & street culture):
     - Prop_Crate_01_Bultos_Cafe_Colombia
     - Prop_Crate_02_Huacal_Frutas_Tropicales
     - Prop_Crate_03_Cajas_Chocoramo_Tienda
     - Prop_Crate_04_Contenedor_Puerto_Cali
     - Prop_Culture_05_Cabina_Metrocable
     - Prop_Culture_06_Pico_Champetero_Tower

  4. 04_Obstaculos_MarioKart_Colombia (8 Mario Kart-style toon track hazards & landmark arch):
     - Prop_Hazard_01_Estatua_SanAgustin        (TrackHazard Pillars / Trail)
     - Prop_Hazard_02_Canon_Pirata_Cartagena    (TrackHazard Pillars / Fortress)
     - Prop_Hazard_03_Chiva_Barrera_Movil       (TrackHazard Gate 6.0x1.2x1.75m)
     - Prop_Hazard_04A_Molino_Tumbaga_Poste     (TrackHazard Sweeper Hub Post)
     - Prop_Hazard_04B_Molino_Tumbaga_Brazo     (TrackHazard Sweeper Rotating Arm)
     - Prop_Hazard_05_Cristal_Sal_Hielo         (TrackHazard Pillars / Cave & Snow)
     - Prop_Hazard_06_Geiser_Volcanico_Ruiz     (TrackHazard Pillars / Volcano & Desert)
     - Prop_Hazard_07_Coloso_Paramo_Arco        (Over-track Landmark Arch Hazard)

Conventions for Unity ProceduralTrack + PropLib + ColombiaKartKit:
  - Single flattened Mesh per prop (zero nested child transform bugs on FBX bake_space_transform)
  - Grounded at Z = 0.0 (except 04B_Brazo centered vertically around its spin hub at origin)
  - Front facade faces -Y in Blender (+Z forward in Unity)

Run headless:
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python "/Users/luiispineda/Kart Wars/Blender/kw_colombia_map_props_kit.py"
"""

import json
import math
import os
import shutil
import sys
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

BLENDER_DIR = "/Users/luiispineda/Kart Wars/Blender"
PROJECT_DIR = "/Users/luiispineda/Kart Wars"
if BLENDER_DIR not in sys.path:
    sys.path.insert(0, BLENDER_DIR)

from kart_cel_materials import (
    MAT_MILLOS_BLUE, MAT_SANTAFE_RED, MAT_YIPAO_GREEN, MAT_CHIVA_YELLOW,
    MAT_MARIMONDA_MAG, MAT_MARIMONDA_GRN, MAT_MARIMONDA_CYN, MAT_WRAPPER_ORANGE,
    MAT_TRANSMI_RED, MAT_TRANSMI_YELLOW, MAT_SILLETA_BLUE, MAT_SILLETA_CREAM,
    MAT_PURE_WHITE, MAT_MATTE_CHARCOAL, MAT_CHROME, MAT_GOLD_BRASS,
    MAT_MUISCA_GOLD, MAT_COPPER_GRECA, MAT_TIRE_RUBBER,
    MAT_SEAT_DARK, MAT_SADDLE_TAN, MAT_WOOD_PAISA, MAT_BURLAP_CAFE,
    MAT_VUELTIAO_WEAVE, MAT_CHIVA_FILETEADO, MAT_HAZARD_STRIPE,
    MAT_CHOCO_GLAZE, MAT_SPONGE_CAKE, MAT_EMPANADA_CRUST, MAT_CAPYBARA_FUR,
    MAT_ORCHID_PURPLE, MAT_PLANTAIN_GREEN, MAT_GLASS_TOON, MAT_EMERALD_GLOW,
    MAT_NITRO_BLUE, MAT_NITRO_FIRE, MAT_HEADLIGHT, MAT_TAILLIGHT, MAT_LED_AMBER,
    create_cel_node_material, set_cel_materials_export_pbr_mode,
)
from kart_mesh_primitives import (
    add_box, add_cyl, add_sphere, add_faceted_gem, add_torus,
    add_spline_loft, add_spline_tube, finalize_toon_mesh, attach_toon_modifiers,
    get_or_create_collection, setup_garage_scene_and_cel_materials, _xform, merge_part,
)

# ==============================================================================
# CUSTOM REGIONAL COLOMBIAN BIOME CEL-SHADING MATERIALS (400+ IDs)
# ==============================================================================
MAT_TERRACOTTA_ROOF  = 401
MAT_LADRILLO_BRICK   = 402
MAT_CORAL_CARTAGENA  = 403
MAT_FRAILEJON_LEAF   = 404
MAT_GUADUA_BAMBOO    = 405
MAT_GUAYACAN_GOLD    = 406
MAT_BUGANVILLA_PINK  = 407
MAT_STONE_MEGALITH   = 408
MAT_TATACOA_SAND     = 409
MAT_BASALT_DARK      = 410
MAT_HALITE_VIOLET    = 411
MAT_GLACIER_ICE      = 412
MAT_CRIMSON_LILY     = 413
MAT_MOSS_ANDES       = 414
MAT_BARK_CEIBA       = 415
MAT_TIN_ROOF         = 416
MAT_WATER_TANK_BLUE  = 417
MAT_TONINA_PINK      = 418
MAT_CAIMAN_OLIVE     = 419
MAT_FOSSIL_BONE      = 420


def build_map_props_material_library():
    """Initializes showroom scene + base cel library and registers regional map materials."""
    mat_lib, mat_out = setup_garage_scene_and_cel_materials()

    mat_lib[MAT_TERRACOTTA_ROOF] = create_cel_node_material(
        "M_Cel_Roof_Terracotta", (0.78, 0.30, 0.15), "WOOD",
        sec_rgb=(0.60, 0.21, 0.10), scale=3.6, spec_roughness=0.36, spec_threshold=0.70, spec_strength=0.18, roughness_export=0.65
    )
    mat_lib[MAT_LADRILLO_BRICK] = create_cel_node_material(
        "M_Cel_Brick_Comuna13", (0.70, 0.24, 0.14), "BURLAP",
        sec_rgb=(0.52, 0.17, 0.10), scale=4.2, spec_strength=0.08, rim_strength=0.14, roughness_export=0.80
    )
    mat_lib[MAT_CORAL_CARTAGENA] = create_cel_node_material(
        "M_Cel_Wall_CoralCartagena", (0.96, 0.65, 0.26), "LEATHER",
        scale=3.5, spec_roughness=0.35, spec_threshold=0.72, spec_strength=0.16, roughness_export=0.65
    )
    mat_lib[MAT_FRAILEJON_LEAF] = create_cel_node_material(
        "M_Cel_Flora_FrailejonVelvet", (0.72, 0.75, 0.36), "FUR",
        scale=5.0, spec_strength=0.10, spec_threshold=0.72, rim_strength=0.28, roughness_export=0.78
    )
    mat_lib[MAT_GUADUA_BAMBOO] = create_cel_node_material(
        "M_Cel_Flora_GuaduaGreen", (0.32, 0.64, 0.20), "WOOD",
        sec_rgb=(0.48, 0.74, 0.26), scale=2.2, spec_roughness=0.20, spec_threshold=0.64, spec_strength=0.30, roughness_export=0.38
    )
    mat_lib[MAT_GUAYACAN_GOLD] = create_cel_node_material(
        "M_Cel_Flora_GuayacanYellow", (1.00, 0.78, 0.07), "CAKE_CRUMB",
        sec_rgb=(0.94, 0.58, 0.04), scale=4.5, spec_strength=0.14, rim_strength=0.28, roughness_export=0.70
    )
    mat_lib[MAT_BUGANVILLA_PINK] = create_cel_node_material(
        "M_Cel_Flora_BuganvillaMag", (0.90, 0.11, 0.52), "CAKE_CRUMB",
        sec_rgb=(0.68, 0.06, 0.38), scale=5.0, spec_strength=0.16, rim_strength=0.26, roughness_export=0.68
    )
    mat_lib[MAT_STONE_MEGALITH] = create_cel_node_material(
        "M_Cel_Stone_SanAgustin", (0.48, 0.47, 0.43), "EMPANADA",
        sec_rgb=(0.35, 0.35, 0.32), scale=3.8, spec_roughness=0.44, spec_threshold=0.74, spec_strength=0.12, roughness_export=0.82
    )
    mat_lib[MAT_TATACOA_SAND] = create_cel_node_material(
        "M_Cel_Rock_TatacoaRed", (0.80, 0.31, 0.16), "EMPANADA",
        sec_rgb=(0.60, 0.20, 0.10), scale=3.4, spec_roughness=0.42, spec_threshold=0.74, spec_strength=0.12, roughness_export=0.80
    )
    mat_lib[MAT_BASALT_DARK] = create_cel_node_material(
        "M_Cel_Rock_VolcanicBasalt", (0.20, 0.20, 0.24), "EMPANADA",
        sec_rgb=(0.12, 0.12, 0.15), scale=4.2, spec_roughness=0.38, spec_threshold=0.70, spec_strength=0.18, roughness_export=0.75
    )
    mat_lib[MAT_HALITE_VIOLET] = create_cel_node_material(
        "M_Cel_Gem_HaliteZipaquira", (0.58, 0.26, 0.94), "GLASS",
        spec_roughness=0.08, spec_threshold=0.52, spec_strength=0.68, emission_strength=0.65, roughness_export=0.10
    )
    mat_lib[MAT_GLACIER_ICE] = create_cel_node_material(
        "M_Cel_Gem_MacondoIce", (0.38, 0.85, 1.00), "GLASS",
        spec_roughness=0.07, spec_threshold=0.50, spec_strength=0.72, emission_strength=0.42, roughness_export=0.08
    )
    mat_lib[MAT_CRIMSON_LILY] = create_cel_node_material(
        "M_Cel_Flora_CrimsonVictoria", (0.84, 0.14, 0.34), "CAR_PAINT",
        spec_roughness=0.24, spec_threshold=0.66, spec_strength=0.28, roughness_export=0.45
    )
    mat_lib[MAT_MOSS_ANDES] = create_cel_node_material(
        "M_Cel_Flora_AndesMoss", (0.18, 0.56, 0.24), "CAKE_CRUMB",
        sec_rgb=(0.11, 0.40, 0.16), scale=4.8, spec_strength=0.08, rim_strength=0.20, roughness_export=0.82
    )
    mat_lib[MAT_BARK_CEIBA] = create_cel_node_material(
        "M_Cel_Wood_CeibaBark", (0.44, 0.33, 0.23), "WOOD",
        sec_rgb=(0.31, 0.22, 0.15), scale=2.8, spec_roughness=0.42, spec_threshold=0.72, spec_strength=0.14, roughness_export=0.76
    )
    mat_lib[MAT_TIN_ROOF] = create_cel_node_material(
        "M_Cel_Metal_CorrugatedTin", (0.58, 0.62, 0.67), "METAL_BRUSHED",
        spec_roughness=0.26, spec_threshold=0.54, spec_strength=0.38, metallic_export=0.80, roughness_export=0.32
    )
    mat_lib[MAT_WATER_TANK_BLUE] = create_cel_node_material(
        "M_Cel_Plastic_WaterTankBlue", (0.08, 0.36, 0.82), "CAR_PAINT",
        spec_roughness=0.20, spec_threshold=0.64, spec_strength=0.34, roughness_export=0.35
    )
    mat_lib[MAT_TONINA_PINK] = create_cel_node_material(
        "M_Cel_Skin_ToninaPink", (0.97, 0.44, 0.63), "CAR_PAINT",
        spec_roughness=0.18, spec_threshold=0.58, spec_strength=0.42, rim_strength=0.30, roughness_export=0.28
    )
    mat_lib[MAT_CAIMAN_OLIVE] = create_cel_node_material(
        "M_Cel_Skin_CaimanOlive", (0.25, 0.46, 0.19), "LEATHER",
        scale=4.5, spec_roughness=0.26, spec_threshold=0.64, spec_strength=0.26, roughness_export=0.50
    )
    mat_lib[MAT_FOSSIL_BONE] = create_cel_node_material(
        "M_Cel_Bone_FosilLeyva", (0.90, 0.85, 0.72), "EMPANADA",
        sec_rgb=(0.74, 0.67, 0.52), scale=3.6, spec_roughness=0.40, spec_threshold=0.72, spec_strength=0.14, roughness_export=0.72
    )

    return mat_lib, mat_out


# ==============================================================================
# GEOMETRY & SPAWN HELPERS
# ==============================================================================
def ground_bmesh(bm, ground_z=True):
    """Shifts all vertices in Z so min_z == 0.0 (exact road/ground contact for PropLib)."""
    if not ground_z or not bm.verts:
        return
    min_z = min(v.co.z for v in bm.verts)
    if abs(min_z) > 1e-5:
        bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0.0, 0.0, -min_z)))


def spawn_prop(name, bm, mat_lib, mat_out, coll, loc=(0, 0, 0), rot_deg=(0, 0, 0),
               outline=0.011, ground_z=True, meta=None):
    ground_bmesh(bm, ground_z=ground_z)
    mesh = finalize_toon_mesh(name + "_Mesh", bm, mat_lib, mat_out, outline_thickness=outline)
    obj = bpy.data.objects.new(name, mesh)
    coll.objects.link(obj)
    obj.location = loc
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    attach_toon_modifiers(obj, outline)
    if meta:
        for k, v in meta.items():
            obj[k] = v
    return obj


def add_pitched_clay_roof(bm, width_x, depth_y, base_z, ridge_h, mat_roof, mat_trim=None, barrel_ribs=7):
    """Builds a stylized pitched Colombian colonial terracotta roof with rounded barrel tile ribs."""
    half_y = depth_y * 0.5
    slope_len = math.hypot(half_y, ridge_h)
    slope_ang = math.degrees(math.atan2(ridge_h, half_y))

    for sy in (-1, 1):
        cy = sy * (half_y * 0.5)
        cz = base_z + ridge_h * 0.5
        rot = (-sy * slope_ang, 0.0, 0.0)
        add_box(bm, (width_x, slope_len + 0.14, 0.14), (0.0, cy, cz), mat_roof, rot_deg=rot, bevel=0.03)
        if barrel_ribs > 0:
            for r_i in range(barrel_ribs):
                tx = -width_x * 0.45 + (width_x * 0.90) * (r_i / float(max(1, barrel_ribs - 1)))
                add_cyl(bm, 0.075, 0.075, slope_len + 0.16, (tx, cy, cz + 0.07),
                        mat_roof, segs=12, rot_deg=(90.0 - sy * slope_ang, 0.0, 0.0))

    # Gable triangular fill blocks via tapered boxes + ridge cap cylinder
    add_box(bm, (width_x * 0.94, depth_y * 0.88, ridge_h * 0.88),
            (0.0, 0.0, base_z + ridge_h * 0.44), mat_trim or MAT_PURE_WHITE, taper_top=0.12, bevel=0.03)
    add_cyl(bm, 0.11, 0.11, width_x + 0.12, (0.0, 0.0, base_z + ridge_h + 0.05),
            mat_roof, segs=14, rot_deg=(0.0, 90.0, 0.0))


def add_colonial_arch_opening(bm, center_xyz, arch_w, pillar_h, arch_r, depth_y, mat_wall, mat_dark=MAT_MATTE_CHARCOAL):
    """Adds a recessed dark arch doorway/arcade bay framed by crisp colonial stone trim."""
    cx, cy, cz = center_xyz
    # Dark interior recess
    add_box(bm, (arch_w, depth_y, pillar_h), (cx, cy, cz + pillar_h * 0.5), mat_dark, bevel=0.02)
    add_cyl(bm, arch_r, arch_r, depth_y, (cx, cy, cz + pillar_h), mat_dark, segs=18, rot_deg=(90, 0, 0))
    # Raised outer stone/plaster arch frame
    pts = []
    for k in range(11):
        ang = math.pi * k / 10.0
        pts.append((cx + math.cos(ang) * (arch_r + 0.08), cy - depth_y * 0.52, cz + pillar_h + math.sin(ang) * (arch_r + 0.08)))
    add_spline_tube(bm, pts, 0.09, mat_wall, samples_per_seg=2, sides=10)


# ==============================================================================
# COLLECTION 1: 01_Arboles_Flora_Colombia (7 Regional Trees & Giant Plants)
# ==============================================================================
def build_trees_and_flora(mat_lib, mat_out):
    coll = get_or_create_collection("01_Arboles_Flora_Colombia")
    props = []
    row_y = -14.0

    # 1. Prop_Tree_01_Ceiba_Amazona (Giant Amazonian / Ciudad Perdida Buttress-Root Ceiba)
    bm = bmesh.new()
    # Mossy jungle mound
    add_sphere(bm, (1.85, 1.75, 0.42), (0, 0, 0.20), MAT_MOSS_ANDES, segs=18, rings=10)
    # Central colossal trunk
    add_spline_tube(bm, [
        (0.0, 0.0, 0.15), (0.08, -0.06, 1.8), (-0.06, 0.05, 3.8), (0.0, 0.0, 5.6)
    ], [0.78, 0.56, 0.48, 0.40], MAT_BARK_CEIBA, samples_per_seg=4, sides=16)
    # 5 Sweeping Buttress Roots ("Raíces Tabulares de Ceiba")
    for k in range(5):
        ang = math.radians(k * 72.0 + 18.0)
        dx, dy = math.cos(ang), math.sin(ang)
        add_spline_tube(bm, [
            (dx * 0.30, dy * 0.30, 2.35),
            (dx * 0.95, dy * 0.95, 1.05),
            (dx * 1.75, dy * 1.75, 0.18),
        ], [0.16, 0.24, 0.12], MAT_BARK_CEIBA, samples_per_seg=4, sides=10, scale_profile=(0.55, 1.65))
    # 4 Spreading Upper Limbs + Cloud-like Toon Canopy Clusters + Hanging Lianas
    branch_specs = [
        ( 22.0, 2.2, 6.8, 1.85, MAT_PLANTAIN_GREEN),
        (112.0, 2.0, 6.5, 1.70, MAT_YIPAO_GREEN),
        (202.0, 2.1, 6.7, 1.80, MAT_PLANTAIN_GREEN),
        (292.0, 1.9, 6.4, 1.65, MAT_MOSS_ANDES),
    ]
    for ang_deg, rad_out, z_top, c_rad, leaf_mat in branch_specs:
        a = math.radians(ang_deg)
        bx, by = math.cos(a) * rad_out, math.sin(a) * rad_out
        add_spline_tube(bm, [
            (0.0, 0.0, 4.9), (bx * 0.55, by * 0.55, 5.8), (bx, by, z_top)
        ], [0.28, 0.20, 0.12], MAT_BARK_CEIBA, samples_per_seg=3, sides=10)
        add_sphere(bm, (c_rad * 1.25, c_rad * 1.15, c_rad * 0.72), (bx, by, z_top + 0.35), leaf_mat, segs=18, rings=12)
        # Hanging bioluminescent jungle vine (Ciudad Perdida / Amazonas vibe)
        add_spline_tube(bm, [
            (bx * 0.88, by * 0.88, z_top - 0.2),
            (bx * 0.92, by * 0.92, z_top - 1.5),
            (bx * 0.86, by * 0.86, z_top - 2.6),
        ], [0.05, 0.04, 0.03], MAT_MARIMONDA_GRN, samples_per_seg=3, sides=8)
        add_sphere(bm, 0.09, (bx * 0.86, by * 0.86, z_top - 2.65), MAT_EMERALD_GLOW, segs=10, rings=8)
    # Grand Crown Canopy Dome
    add_sphere(bm, (2.65, 2.55, 1.35), (0.0, 0.0, 7.35), MAT_PLANTAIN_GREEN, segs=20, rings=14)
    add_sphere(bm, (1.75, 1.65, 0.95), (0.2, -0.2, 8.15), MAT_MARIMONDA_GRN, segs=16, rings=12)
    props.append(spawn_prop("Prop_Tree_01_Ceiba_Amazona", bm, mat_lib, mat_out, coll,
                            loc=(-18.0, row_y, 0.0), outline=0.015,
                            meta={"category": "tree", "biomes": "Jungle,Amazonas,CiudadPerdida"}))

    # 2. Prop_Tree_02_Guadua_Bambu_Cluster (Colombian Guadua Bamboo Clump — Eje Cafetero)
    bm = bmesh.new()
    add_sphere(bm, (1.15, 1.05, 0.35), (0, 0, 0.16), MAT_MOSS_ANDES, segs=16, rings=10)
    add_sphere(bm, (0.48, 0.38, 0.28), (0.55, -0.45, 0.20), MAT_STONE_MEGALITH, segs=12, rings=8)
    culms = [
        (( 0.00,  0.00), ( 0.15, -0.18), 6.4, 0.13),
        ((-0.42, -0.22), (-0.95, -0.55), 5.8, 0.115),
        (( 0.44, -0.18), ( 0.98, -0.48), 5.5, 0.11),
        ((-0.28,  0.38), (-0.72,  0.88), 6.0, 0.115),
        (( 0.34,  0.34), ( 0.82,  0.82), 5.1, 0.105),
    ]
    for (x0, y0), (xt, yt), h_top, r_base in culms:
        pts = [
            (x0, y0, 0.12),
            (x0 + (xt - x0) * 0.28, y0 + (yt - y0) * 0.28, h_top * 0.36),
            (x0 + (xt - x0) * 0.65, y0 + (yt - y0) * 0.65, h_top * 0.70),
            (xt, yt, h_top),
        ]
        add_spline_tube(bm, pts, [r_base, r_base * 0.90, r_base * 0.76, r_base * 0.55],
                        MAT_GUADUA_BAMBOO, samples_per_seg=4, sides=12)
        # Signature white/cream Guadua internode rings
        for ring_t in (0.20, 0.38, 0.56, 0.74):
            rx = x0 + (xt - x0) * (ring_t ** 1.15)
            ry = y0 + (yt - y0) * (ring_t ** 1.15)
            rz = h_top * ring_t
            add_torus(bm, r_base * (1.0 - 0.32 * ring_t), 0.018, (rx, ry, rz), MAT_SILLETA_CREAM, maj_seg=14, min_seg=6)
        # Lush bamboo foliage puffs near top
        add_sphere(bm, (0.85, 0.75, 0.42), (xt, yt, h_top - 0.15), MAT_PLANTAIN_GREEN, segs=14, rings=10)
        add_sphere(bm, (0.65, 0.60, 0.35), (xt * 0.85, yt * 0.85, h_top - 0.85), MAT_MARIMONDA_GRN, segs=12, rings=8)
    props.append(spawn_prop("Prop_Tree_02_Guadua_Bambu_Cluster", bm, mat_lib, mat_out, coll,
                            loc=(-12.0, row_y, 0.0), outline=0.012,
                            meta={"category": "tree", "biomes": "Jungle,Cocora,Guatape"}))

    # 3. Prop_Tree_03_Frailejon_Paramo (Iconic Andean Páramo Espeletia — Sumapaz Boceto 15)
    bm = bmesh.new()
    # Rocky mossy Páramo base
    add_sphere(bm, (0.95, 0.88, 0.34), (0, 0, 0.16), MAT_STONE_MEGALITH, segs=14, rings=10)
    add_sphere(bm, (0.72, 0.68, 0.28), (-0.15, -0.12, 0.22), MAT_MOSS_ANDES, segs=12, rings=8)
    # Thick woolly marcescent trunk covered in dry golden-brown leaves
    add_spline_tube(bm, [
        (0.0, 0.0, 0.18), (0.04, -0.03, 1.05), (-0.02, 0.02, 2.05)
    ], [0.34, 0.38, 0.32], MAT_CAPYBARA_FUR, samples_per_seg=4, sides=14)
    for z_skirt in (0.65, 1.15, 1.62):
        add_torus(bm, 0.34, 0.07, (0.0, 0.0, z_skirt), MAT_BURLAP_CAFE, maj_seg=16, min_seg=8)
    # Velvety Rosette Crown (2 tiers of radiating Frailejón leaves)
    for tier_z, count, l_len, z_arc, ang_off in (
        (2.02, 12, 0.92, -0.10, 0.0),
        (2.18, 12, 0.78,  0.24, 15.0),
        (2.32,  8, 0.54,  0.46, 7.5),
    ):
        for k in range(count):
            a = math.radians(k * (360.0 / count) + ang_off)
            dx, dy = math.cos(a), math.sin(a)
            add_spline_tube(bm, [
                (dx * 0.14, dy * 0.14, tier_z),
                (dx * (l_len * 0.58), dy * (l_len * 0.58), tier_z + 0.24 + z_arc * 0.4),
                (dx * l_len, dy * l_len, tier_z + z_arc),
            ], [0.07, 0.11, 0.03], MAT_FRAILEJON_LEAF, samples_per_seg=3, sides=8, scale_profile=(2.1, 0.38))
    # Central golden Frailejón flower stalks ("Inflorescencias")
    for sx_f, sy_f, h_f in ((0.0, 0.0, 3.25), (-0.18, -0.12, 3.05), (0.18, 0.10, 3.00)):
        add_spline_tube(bm, [(0.0, 0.0, 2.30), (sx_f, sy_f, h_f)], [0.045, 0.03], MAT_FRAILEJON_LEAF, samples_per_seg=2, sides=8)
        add_sphere(bm, (0.13, 0.13, 0.10), (sx_f, sy_f, h_f + 0.04), MAT_GUAYACAN_GOLD, segs=12, rings=8)
    props.append(spawn_prop("Prop_Tree_03_Frailejon_Paramo", bm, mat_lib, mat_out, coll,
                            loc=(-6.8, row_y, 0.0), outline=0.011,
                            meta={"category": "tree", "biomes": "Snow,ParamoSumapaz,NevadoRuiz"}))

    # 4. Prop_Tree_04_Guayacan_Amarillo (Vibrant Flowering Colombian Guayacán Tree)
    bm = bmesh.new()
    # Fallen golden petal ring & grass mound at base
    add_cyl(bm, 1.35, 1.25, 0.08, (0, 0, 0.04), MAT_GUAYACAN_GOLD, segs=18)
    add_sphere(bm, (0.75, 0.70, 0.28), (0, 0, 0.14), MAT_MOSS_ANDES, segs=14, rings=8)
    # Sculpted curved trunk splitting into 3 graceful branches
    add_spline_tube(bm, [
        (0.0, 0.0, 0.12), (-0.10, -0.06, 1.55), (0.05, 0.02, 3.05)
    ], [0.38, 0.28, 0.22], MAT_WOOD_PAISA, samples_per_seg=4, sides=14)
    canopy_pods = [
        ((-1.15, -0.55, 4.45), (1.35, 1.20, 0.85)),
        (( 1.18, -0.45, 4.55), (1.30, 1.15, 0.82)),
        (( 0.05,  1.05, 4.65), (1.40, 1.25, 0.85)),
        (( 0.00, -0.10, 5.35), (1.65, 1.55, 0.98)),
    ]
    for (px, py, pz), rads in canopy_pods:
        add_spline_tube(bm, [(0.05, 0.02, 2.90), (px * 0.6, py * 0.6, 3.75), (px, py, pz - 0.2)],
                        [0.16, 0.12, 0.08], MAT_WOOD_PAISA, samples_per_seg=3, sides=10)
        add_sphere(bm, rads, (px, py, pz), MAT_GUAYACAN_GOLD, segs=18, rings=12)
    props.append(spawn_prop("Prop_Tree_04_Guayacan_Amarillo", bm, mat_lib, mat_out, coll,
                            loc=(-1.5, row_y, 0.0), outline=0.013,
                            meta={"category": "tree", "biomes": "Guatape,Cali,Beach,Cocora"}))

    # 5. Prop_Tree_05_Palma_Caribe_Cocotero (Curved Coastal Coconut Palm — Cartagena / Guajira)
    bm = bmesh.new()
    add_sphere(bm, (1.05, 0.95, 0.30), (0, 0, 0.14), MAT_VUELTIAO_WEAVE, segs=16, rings=10)
    add_sphere(bm, (0.42, 0.34, 0.26), (-0.52, -0.32, 0.18), MAT_CORAL_CARTAGENA, segs=12, rings=8)
    palm_pts = [
        (0.0, 0.0, 0.12),
        (0.28, -0.22, 1.85),
        (0.62, -0.48, 3.65),
        (0.75, -0.58, 5.45),
    ]
    add_spline_tube(bm, palm_pts, [0.30, 0.23, 0.18, 0.14], MAT_SADDLE_TAN, samples_per_seg=5, sides=14)
    # Coconut cluster under crown
    cx_top, cy_top, cz_top = 0.75, -0.58, 5.45
    for ca_deg in (0, 90, 180, 270):
        ca = math.radians(ca_deg + 25)
        add_sphere(bm, (0.17, 0.15, 0.19), (cx_top + math.cos(ca) * 0.20, cy_top + math.sin(ca) * 0.20, cz_top - 0.14),
                   MAT_CHOCO_GLAZE if ca_deg % 180 == 0 else MAT_YIPAO_GREEN, segs=12, rings=10)
    # 8 Sweeping Curved Caribbean Palm Fronds
    for k in range(8):
        ang = math.radians(k * 45.0 + 12.0)
        dx, dy = math.cos(ang), math.sin(ang)
        z_drop = 0.75 if k % 2 == 0 else 0.45
        add_spline_tube(bm, [
            (cx_top, cy_top, cz_top + 0.05),
            (cx_top + dx * 1.15, cy_top + dy * 1.15, cz_top + 0.55),
            (cx_top + dx * 2.25, cy_top + dy * 2.25, cz_top - z_drop),
        ], [0.09, 0.18, 0.03], MAT_PLANTAIN_GREEN if k % 2 == 0 else MAT_MARIMONDA_GRN,
            samples_per_seg=4, sides=8, scale_profile=(2.5, 0.30))
    props.append(spawn_prop("Prop_Tree_05_Palma_Caribe_Cocotero", bm, mat_lib, mat_out, coll,
                            loc=(4.2, row_y, 0.0), outline=0.013,
                            meta={"category": "tree", "biomes": "Beach,Cartagena,CaboDeLaVela"}))

    # 6. Prop_Tree_06_Cactus_Tatacoa (Candelabra Cardón Cactus + Red Sandstone Base — Tatacoa / Guajira)
    bm = bmesh.new()
    add_box(bm, (1.55, 1.35, 0.38), (0, 0, 0.19), MAT_TATACOA_SAND, taper_top=0.78, bevel=0.08)
    add_box(bm, (0.72, 0.62, 0.46), (0.52, -0.34, 0.23), MAT_TATACOA_SAND, rot_deg=(0, 0, 24), taper_top=0.65, bevel=0.06)
    # Main central cardón trunk
    add_spline_tube(bm, [(0, 0, 0.25), (0, 0, 2.0), (0, 0, 3.85)], [0.30, 0.33, 0.25], MAT_YIPAO_GREEN, samples_per_seg=3, sides=12)
    # 3 Asymmetric Candelabra Cactus Arms + Desert Flowers on Crown Tips
    arms = [
        ((-0.26, 0.0, 1.45), (-0.92, -0.08, 1.72), (-0.95, -0.08, 3.15), 0.22),
        (( 0.26, 0.05, 1.85), ( 0.88,  0.12, 2.10), ( 0.90,  0.12, 3.40), 0.21),
        (( 0.04, -0.25, 1.20), ( 0.08, -0.78, 1.45), ( 0.08, -0.80, 2.55), 0.18),
    ]
    for p0, p1, p2, r_arm in arms:
        add_spline_tube(bm, [p0, p1, p2], [r_arm * 0.9, r_arm, r_arm * 0.82], MAT_YIPAO_GREEN, samples_per_seg=4, sides=12)
        add_sphere(bm, (0.14, 0.14, 0.11), (p2[0], p2[1], p2[2] + 0.10), MAT_WRAPPER_ORANGE, segs=12, rings=8)
    add_sphere(bm, (0.16, 0.16, 0.12), (0, 0, 3.98), MAT_SANTAFE_RED, segs=12, rings=8)
    props.append(spawn_prop("Prop_Tree_06_Cactus_Tatacoa", bm, mat_lib, mat_out, coll,
                            loc=(9.5, row_y, 0.0), outline=0.011,
                            meta={"category": "tree", "biomes": "Canyon,Tatacoa,CaboDeLaVela"}))

    # 7. Prop_Flora_07_Victoria_Regia_Pad (Giant Amazonian Lily Pad Platform + Lotus Flower)
    bm = bmesh.new()
    # Flat buoyant disc + crimson upturned outer lip wall + radial ribs + lotus bloom
    add_cyl(bm, 1.78, 1.74, 0.14, (0, 0, 0.07), MAT_PLANTAIN_GREEN, segs=28)
    add_torus(bm, 1.74, 0.16, (0, 0, 0.20), MAT_CRIMSON_LILY, maj_seg=28, min_seg=10)
    add_cyl(bm, 1.66, 1.66, 0.05, (0, 0, 0.15), MAT_MARIMONDA_GRN, segs=28)
    for k in range(8):
        ang = k * 45.0
        rad = math.radians(ang)
        add_box(bm, (0.07, 1.48, 0.05), (math.sin(rad) * 0.76, math.cos(rad) * 0.76, 0.17),
                MAT_YIPAO_GREEN, rot_deg=(0, 0, -ang), bevel=0.015)
    # Sculpted Amazonian Lotus Flower on the front-right pad edge
    fx, fy = 0.85, -0.65
    for tier_r, tier_z, p_cnt, p_mat in ((0.34, 0.24, 8, MAT_BUGANVILLA_PINK), (0.22, 0.34, 6, MAT_PURE_WHITE)):
        for k in range(p_cnt):
            a = math.radians(k * (360.0 / p_cnt) + tier_z * 40.0)
            add_sphere(bm, (0.12, 0.22, 0.09), (fx + math.cos(a) * tier_r, fy + math.sin(a) * tier_r, tier_z),
                       p_mat, segs=12, rings=8, rot_deg=(18, 0, math.degrees(a) + 90))
    add_sphere(bm, (0.14, 0.14, 0.11), (fx, fy, 0.38), MAT_CHIVA_YELLOW, segs=12, rings=8)
    props.append(spawn_prop("Prop_Flora_07_Victoria_Regia_Pad", bm, mat_lib, mat_out, coll,
                            loc=(14.8, row_y, 0.0), outline=0.011,
                            meta={"category": "flora_platform", "biomes": "Jungle,Amazonas,CanoCristales"}))

    return props


# ==============================================================================
# COLLECTION 2: 02_Casas_Arquitectura_Colombia (6 Modular Regional Buildings)
# ==============================================================================
def build_regional_houses(mat_lib, mat_out):
    coll = get_or_create_collection("02_Casas_Arquitectura_Colombia")
    props = []
    row_y = -4.5

    # 1. Prop_House_01_Casa_Paisa_Zocalos (Guatapé 2-Story House with Sculpted Zócalos & Flower Balcony)
    bm = bmesh.new()
    # Stone plinth + 1st floor (Vibrant Cyan) + 2nd floor (Warm Chiva Yellow)
    add_box(bm, (5.4, 4.0, 0.24), (0, 0, 0.12), MAT_STONE_MEGALITH, bevel=0.03)
    add_box(bm, (5.2, 3.8, 2.45), (0, 0, 1.45), MAT_MARIMONDA_CYN, bevel=0.04)
    add_box(bm, (5.3, 3.9, 2.35), (0, 0, 3.82), MAT_CHIVA_YELLOW, bevel=0.04)
    # Iconic Guatapé Zócalo Band around the lower wall + 3 Relief Panels on front (-Y)
    add_box(bm, (5.32, 3.92, 0.92), (0, 0, 0.70), MAT_SANTAFE_RED, bevel=0.03)
    for zx in (-1.65, 1.65):
        add_box(bm, (1.25, 0.10, 0.64), (zx, -1.96, 0.70), MAT_PURE_WHITE, bevel=0.02)
        # Sun / Geometric Zócalo Emblem inside each panel
        add_cyl(bm, 0.20, 0.20, 0.12, (zx, -1.99, 0.70), MAT_CHIVA_YELLOW, segs=14, rot_deg=(90, 0, 0))
        add_torus(bm, 0.24, 0.03, (zx, -2.01, 0.70), MAT_MARIMONDA_MAG, maj_seg=14, min_seg=6, rot_deg=(90, 0, 0))
    # Central Ground-Floor Wooden Door & Side Windows
    add_box(bm, (1.15, 0.16, 1.95), (0, -1.90, 1.22), MAT_WOOD_PAISA, bevel=0.025)
    add_box(bm, (0.92, 0.18, 1.78), (0, -1.92, 1.18), MAT_SANTAFE_RED, bevel=0.02)
    for wx in (-1.65, 1.65):
        add_box(bm, (1.05, 0.16, 1.05), (wx, -1.90, 1.82), MAT_WOOD_PAISA, bevel=0.02)
        add_box(bm, (0.85, 0.18, 0.85), (wx, -1.92, 1.82), MAT_GLASS_TOON, bevel=0.015)
    # Cantilevered Wooden Paisa Balcony ("Balcón con Chambrana y Materas") on 2nd floor
    add_box(bm, (4.6, 1.05, 0.16), (0, -2.32, 2.72), MAT_WOOD_PAISA, bevel=0.025)
    add_box(bm, (4.6, 0.12, 0.78), (0, -2.78, 3.16), MAT_SANTAFE_RED, bevel=0.02)
    add_box(bm, (4.68, 0.16, 0.10), (0, -2.78, 3.56), MAT_WOOD_PAISA, bevel=0.02)
    for bx in (-2.15, -0.72, 0.72, 2.15):
        add_cyl(bm, 0.07, 0.07, 1.95, (bx, -2.74, 3.72), MAT_WOOD_PAISA, segs=10)
    # Cascading Magenta & Yellow Flower Boxes on the Balcony Rail
    for fx, fmat in ((-1.45, MAT_BUGANVILLA_PINK), (0.0, MAT_ORCHID_PURPLE), (1.45, MAT_BUGANVILLA_PINK)):
        add_box(bm, (0.95, 0.28, 0.24), (fx, -2.86, 3.52), MAT_PLANTAIN_GREEN, bevel=0.02)
        add_sphere(bm, (0.48, 0.24, 0.22), (fx, -2.92, 3.68), fmat, segs=12, rings=8)
    # 2nd Floor Balcony Doors
    for dx in (-1.35, 1.35):
        add_box(bm, (1.05, 0.16, 1.68), (dx, -1.95, 3.64), MAT_WOOD_PAISA, bevel=0.02)
        add_box(bm, (0.85, 0.18, 1.48), (dx, -1.97, 3.64), MAT_MARIMONDA_GRN, bevel=0.015)
    # Pitched Terracotta Barrel-Tile Roof
    add_pitched_clay_roof(bm, 5.75, 4.75, 4.96, 1.18, MAT_TERRACOTTA_ROOF, mat_trim=MAT_CHIVA_YELLOW, barrel_ribs=8)
    props.append(spawn_prop("Prop_House_01_Casa_Paisa_Zocalos", bm, mat_lib, mat_out, coll,
                            loc=(-16.5, row_y, 0.0), outline=0.015,
                            meta={"category": "house", "biomes": "Guatape,Cocora,Andes"}))

    # 2. Prop_House_02_Hacienda_Cafetera (Traditional Eje Cafetero Coffee Finca with Porch Corridor)
    bm = bmesh.new()
    add_box(bm, (6.4, 4.6, 0.24), (0, 0, 0.12), MAT_STONE_MEGALITH, bevel=0.03)
    # Main white bahareque body set back slightly to leave a 1.1m front covered porch!
    add_box(bm, (6.0, 3.2, 3.15), (0, 0.55, 1.80), MAT_PURE_WHITE, bevel=0.04)
    add_box(bm, (6.08, 3.28, 0.88), (0, 0.55, 0.68), MAT_SANTAFE_RED, bevel=0.03)
    # Front Porch Chambrana Railings & 4 Green Turned Wooden Columns (leaving central entrance open)
    for px in (-2.75, -0.95, 0.95, 2.75):
        add_cyl(bm, 0.09, 0.08, 2.95, (px, -2.05, 1.70), MAT_YIPAO_GREEN, segs=12)
        add_box(bm, (0.28, 0.28, 0.24), (px, -2.05, 0.34), MAT_SANTAFE_RED, bevel=0.02)
    for rx in (-1.85, 1.85):
        add_box(bm, (1.72, 0.10, 0.72), (rx, -2.05, 0.62), MAT_SANTAFE_RED, bevel=0.02)
        add_box(bm, (1.76, 0.14, 0.09), (rx, -2.05, 1.00), MAT_YIPAO_GREEN, bevel=0.015)
    # Central Green Hacienda Door & Flanking Shuttered Windows
    add_box(bm, (1.20, 0.16, 2.15), (0, -1.05, 1.32), MAT_YIPAO_GREEN, bevel=0.025)
    for wx in (-1.85, 1.85):
        add_box(bm, (1.15, 0.16, 1.15), (wx, -1.05, 1.85), MAT_YIPAO_GREEN, bevel=0.02)
        add_box(bm, (0.92, 0.18, 0.92), (wx, -1.07, 1.85), MAT_CHIVA_YELLOW, bevel=0.015)
    # Coffee Sack resting on the Finca Porch
    add_sphere(bm, (0.36, 0.28, 0.32), (-1.45, -1.55, 0.52), MAT_BURLAP_CAFE, segs=12, rings=8)
    # Broad Overhanging Terracotta Clay Roof covering both house and front corridor
    add_pitched_clay_roof(bm, 6.65, 4.95, 3.25, 1.32, MAT_TERRACOTTA_ROOF, mat_trim=MAT_PURE_WHITE, barrel_ribs=9)
    props.append(spawn_prop("Prop_House_02_Hacienda_Cafetera", bm, mat_lib, mat_out, coll,
                            loc=(-9.5, row_y, 0.0), outline=0.015,
                            meta={"category": "house", "biomes": "Jungle,Cocora,Guatape"}))

    # 3. Prop_House_03_Casa_Colonial_Cartagena (Coral/Ochre Facade + Colonial Balcony + Buganvillas)
    bm = bmesh.new()
    add_box(bm, (5.4, 3.8, 0.26), (0, 0, 0.13), MAT_STONE_MEGALITH, bevel=0.03)
    add_box(bm, (5.2, 3.6, 5.40), (0, 0, 2.95), MAT_CORAL_CARTAGENA, bevel=0.04)
    # White Colonial Corner Pilasters & Moulding Cornices
    for px in (-2.52, 2.52):
        add_box(bm, (0.34, 3.70, 5.45), (px, 0, 2.96), MAT_PURE_WHITE, bevel=0.025)
    add_box(bm, (5.38, 3.76, 0.22), (0, 0, 3.05), MAT_PURE_WHITE, bevel=0.025)
    add_box(bm, (5.50, 3.88, 0.28), (0, 0, 5.68), MAT_PURE_WHITE, bevel=0.03)
    # Grand Arched Colonial Carriage Portal ("Zaguán Cartagenero") +Tall Shutter Window
    add_colonial_arch_opening(bm, (-0.95, -1.76, 0.26), 1.55, 1.65, 0.78, 0.24, MAT_PURE_WHITE, mat_dark=MAT_WOOD_PAISA)
    add_box(bm, (1.15, 0.18, 1.55), (1.35, -1.80, 1.65), MAT_PURE_WHITE, bevel=0.02)
    add_box(bm, (0.92, 0.20, 1.35), (1.35, -1.82, 1.65), MAT_YIPAO_GREEN, bevel=0.015)
    # Dark-Wood Cantilevered Cartagena Balcony + Roof Eave + Cascading Magenta Buganvillas!
    add_box(bm, (3.85, 1.05, 0.18), (0, -2.22, 3.20), MAT_WOOD_PAISA, bevel=0.025)
    add_box(bm, (3.85, 0.12, 0.82), (0, -2.68, 3.68), MAT_WOOD_PAISA, bevel=0.02)
    for bx in (-1.80, 0.0, 1.80):
        add_cyl(bm, 0.065, 0.065, 1.95, (bx, -2.64, 4.22), MAT_WOOD_PAISA, segs=10)
    add_box(bm, (4.10, 1.25, 0.14), (0, -2.30, 5.22), MAT_TERRACOTTA_ROOF, rot_deg=(12, 0, 0), bevel=0.025)
    # Lush Cascading Buganvilla Blossoms spilling off the balcony
    for b_pos, b_rad in (
        ((-1.55, -2.76, 3.95), (0.68, 0.35, 0.42)),
        ((-1.25, -2.82, 3.45), (0.52, 0.30, 0.48)),
        (( 1.45, -2.76, 3.90), (0.72, 0.35, 0.45)),
        (( 1.75, -2.70, 4.45), (0.48, 0.30, 0.38)),
    ):
        add_sphere(bm, b_rad, b_pos, MAT_BUGANVILLA_PINK, segs=14, rings=10)
    add_sphere(bm, (0.55, 0.28, 0.30), (-1.40, -2.74, 4.18), MAT_PLANTAIN_GREEN, segs=12, rings=8)
    # Upper Terracotta Parapet Roof Cap
    add_pitched_clay_roof(bm, 5.55, 4.05, 5.80, 0.78, MAT_TERRACOTTA_ROOF, mat_trim=MAT_PURE_WHITE, barrel_ribs=7)
    props.append(spawn_prop("Prop_House_03_Casa_Colonial_Cartagena", bm, mat_lib, mat_out, coll,
                            loc=(-2.8, row_y, 0.0), outline=0.015,
                            meta={"category": "house", "biomes": "Beach,Cartagena"}))

    # 4. Prop_House_04_Casa_Comuna13_Graffiti (Stacked Medellín Brick House + Graffiti Mural + Water Tank)
    bm = bmesh.new()
    # Concrete base + 1st story brick + slightly offset cantilevered 2nd story brick
    add_box(bm, (4.4, 3.8, 0.28), (0, 0, 0.14), MAT_STONE_MEGALITH, bevel=0.03)
    add_box(bm, (4.1, 3.5, 2.55), (-0.15, 0, 1.52), MAT_LADRILLO_BRICK, bevel=0.035)
    # Concrete floor slab & exposed columns
    add_box(bm, (4.55, 3.95, 0.18), (0.05, -0.10, 2.84), MAT_STONE_MEGALITH, bevel=0.025)
    add_box(bm, (4.35, 3.65, 2.45), (0.10, -0.10, 4.14), MAT_LADRILLO_BRICK, bevel=0.035)
    # Vibrant Comuna 13 Street-Art Graffiti Mural Wall on 2nd floor front (-Y) + Neon Escalator-style Trim!
    add_box(bm, (2.55, 0.08, 1.75), (-0.65, -1.94, 4.18), MAT_MARIMONDA_CYN, bevel=0.02)
    add_sphere(bm, (0.72, 0.08, 0.55), (-0.85, -1.97, 4.22), MAT_MARIMONDA_MAG, segs=14, rings=10)
    add_box(bm, (1.15, 0.10, 0.34), (-0.35, -1.99, 4.48), MAT_CHIVA_YELLOW, rot_deg=(0, 18, 0), bevel=0.015)
    add_box(bm, (2.65, 0.10, 0.10), (-0.65, -1.96, 5.10), MAT_NITRO_BLUE, bevel=0.015)
    # 1st Floor Metal Rolling Shutter ("Reja de Tienda / Taller") & Side Exterior Concrete Stairs
    add_box(bm, (1.85, 0.14, 1.95), (-0.55, -1.76, 1.24), MAT_TIN_ROOF, bevel=0.02)
    add_box(bm, (1.88, 0.18, 0.22), (-0.55, -1.78, 2.26), MAT_WRAPPER_ORANGE, bevel=0.015)
    for st_i in range(6):
        add_box(bm, (0.72, 0.42, 0.24), (2.25, -1.25 + st_i * 0.36, 0.40 + st_i * 0.42), MAT_STONE_MEGALITH, bevel=0.02)
    # Sloped Corrugated Tin Roof + Classic Blue Rooftop Water Tank ("Tanque Eternit/Rotoplas")
    add_box(bm, (4.85, 4.25, 0.12), (0.10, -0.10, 5.48), MAT_TIN_ROOF, rot_deg=(7, -4, 0), bevel=0.02)
    add_cyl(bm, 0.56, 0.52, 1.05, (1.15, 0.35, 6.02), MAT_WATER_TANK_BLUE, segs=18)
    add_cyl(bm, 0.58, 0.20, 0.22, (1.15, 0.35, 6.62), MAT_MATTE_CHARCOAL, segs=18)
    props.append(spawn_prop("Prop_House_04_Casa_Comuna13_Graffiti", bm, mat_lib, mat_out, coll,
                            loc=(3.8, row_y, 0.0), outline=0.014,
                            meta={"category": "house", "biomes": "NeonCity,Comuna13,Bogota,Cali"}))

    # 5. Prop_House_05_Arcos_VillaDeLeyva (Whitewashed Boyacá Colonial 3-Arch Arcade Building)
    bm = bmesh.new()
    add_box(bm, (6.6, 3.8, 0.26), (0, 0, 0.13), MAT_STONE_MEGALITH, bevel=0.03)
    add_box(bm, (6.4, 3.5, 4.10), (0, 0, 2.30), MAT_PURE_WHITE, bevel=0.04)
    # 3 Classic Semicircular Stone/Whitewash Arches along the Front Facade (-Y)
    for ax in (-2.05, 0.0, 2.05):
        add_colonial_arch_opening(bm, (ax, -1.68, 0.26), 1.32, 1.55, 0.66, 0.32, MAT_STONE_MEGALITH, mat_dark=MAT_MATTE_CHARCOAL)
    # Upper Row of 3 Green Colonial Windows + Warm Amber Wall Lanterns
    for wx in (-2.05, 0.0, 2.05):
        add_box(bm, (0.92, 0.16, 0.96), (wx, -1.76, 3.38), MAT_YIPAO_GREEN, bevel=0.02)
        add_box(bm, (0.72, 0.18, 0.76), (wx, -1.78, 3.38), MAT_GLASS_TOON, bevel=0.015)
    for lx in (-1.02, 1.02):
        add_sphere(bm, 0.13, (lx, -1.86, 2.45), MAT_LED_AMBER, segs=12, rings=8)
    add_pitched_clay_roof(bm, 6.80, 4.05, 4.32, 1.08, MAT_TERRACOTTA_ROOF, mat_trim=MAT_PURE_WHITE, barrel_ribs=9)
    props.append(spawn_prop("Prop_House_05_Arcos_VillaDeLeyva", bm, mat_lib, mat_out, coll,
                            loc=(10.5, row_y, 0.0), outline=0.015,
                            meta={"category": "house", "biomes": "Canyon,VillaDeLeyva,LasLajas,Bogota"}))

    # 6. Prop_House_06_Kiosco_Playa_Wayuu (Cabo de la Vela / Coastal Thatched Kiosk + Woven Banners)
    bm = bmesh.new()
    # Sandy stone circular deck
    add_cyl(bm, 2.35, 2.25, 0.22, (0, 0, 0.11), MAT_VUELTIAO_WEAVE, segs=24)
    # 4 Rustic Wooden Posts + Colorful Wayuu Geometric Tapestry Valances
    post_xy = [(-1.45, -1.45), (1.45, -1.45), (1.45, 1.45), (-1.45, 1.45)]
    for px, py in post_xy:
        add_cyl(bm, 0.12, 0.10, 2.65, (px, py, 1.42), MAT_WOOD_PAISA, segs=12)
    # Woven Wayuu colorful banners hanging between side/back posts + front welcome valence
    add_box(bm, (2.85, 0.08, 0.46), (0, -1.45, 2.42), MAT_CHIVA_FILETEADO, bevel=0.015)
    add_box(bm, (0.08, 2.85, 0.52), (-1.45, 0, 2.38), MAT_MARIMONDA_MAG, bevel=0.015)
    add_box(bm, (0.08, 2.85, 0.52), ( 1.45, 0, 2.38), MAT_MARIMONDA_CYN, bevel=0.015)
    # Curved Wayuu Hammock ("Chinchorro Wayuu") slung inside!
    add_spline_tube(bm, [
        (-1.38, 0.65, 1.85), (-0.55, 0.72, 1.05), (0.55, 0.72, 1.05), (1.38, 0.65, 1.85)
    ], [0.06, 0.26, 0.26, 0.06], MAT_WRAPPER_ORANGE, samples_per_seg=4, sides=10, scale_profile=(1.7, 0.55))
    # Layered Conical Palm-Thatch Roof ("Techo de Palma Amarga")
    add_cyl(bm, 2.75, 1.35, 0.85, (0, 0, 3.05), MAT_BURLAP_CAFE, segs=22)
    add_cyl(bm, 1.65, 0.12, 0.95, (0, 0, 3.82), MAT_VUELTIAO_WEAVE, segs=20)
    add_cyl(bm, 0.20, 0.08, 0.35, (0, 0, 4.35), MAT_WOOD_PAISA, segs=12)
    props.append(spawn_prop("Prop_House_06_Kiosco_Playa_Wayuu", bm, mat_lib, mat_out, coll,
                            loc=(17.2, row_y, 0.0), outline=0.014,
                            meta={"category": "house", "biomes": "Beach,Canyon,CaboDeLaVela"}))

    return props


# ==============================================================================
# COLLECTION 3: 03_Cajas_Bultos_Cultura (6 Crates, Sacks, Container & Street Culture)
# ==============================================================================
def build_crates_and_culture(mat_lib, mat_out):
    coll = get_or_create_collection("03_Cajas_Bultos_Cultura")
    props = []
    row_y = 4.2

    # 1. Prop_Crate_01_Bultos_Cafe_Colombia (Wooden Pallet + Plump Tied Burlap Coffee Sacks + Beans)
    bm = bmesh.new()
    # Slatted Wooden Pallet
    for py in (-0.58, 0.0, 0.58):
        add_box(bm, (1.95, 0.20, 0.12), (0, py, 0.06), MAT_WOOD_PAISA, bevel=0.015)
    for px in (-0.75, -0.38, 0.0, 0.38, 0.75):
        add_box(bm, (0.28, 1.45, 0.06), (px, 0, 0.15), MAT_WOOD_PAISA, bevel=0.012)
    # Bottom & Top Plump Burlap Coffee Sacks with Red/Green Colombian Stripe & Tied Ears
    sacks = [
        ((-0.44, -0.18, 0.44), (0.46, 0.36, 0.28),  8.0),
        (( 0.44, -0.16, 0.44), (0.46, 0.36, 0.28), -10.0),
        (( 0.00,  0.28, 0.44), (0.48, 0.36, 0.28),  4.0),
        ((-0.06, -0.02, 0.90), (0.46, 0.35, 0.27), 16.0),
    ]
    for (sx, sy, sz), srad, srot in sacks:
        add_sphere(bm, srad, (sx, sy, sz), MAT_BURLAP_CAFE, segs=16, rings=12, rot_deg=(0, 0, srot))
        add_box(bm, (srad[0] * 1.65, srad[1] * 1.88, 0.09), (sx, sy, sz + 0.02), MAT_SANTAFE_RED, rot_deg=(0, 0, srot), bevel=0.015)
    # Upright Open Coffee Sack in Front overflowing with Roasted Dark Coffee Beans!
    add_cyl(bm, 0.36, 0.40, 0.74, (0.56, -0.42, 0.54), MAT_BURLAP_CAFE, segs=16)
    add_torus(bm, 0.39, 0.055, (0.56, -0.42, 0.88), MAT_BURLAP_CAFE, maj_seg=16, min_seg=8)
    add_sphere(bm, (0.35, 0.35, 0.18), (0.56, -0.42, 0.92), MAT_CHOCO_GLAZE, segs=14, rings=10)
    props.append(spawn_prop("Prop_Crate_01_Bultos_Cafe_Colombia", bm, mat_lib, mat_out, coll,
                            loc=(-15.5, row_y, 0.0), outline=0.010,
                            meta={"category": "crate", "biomes": "All,Cocora,Guatape"}))

    # 2. Prop_Crate_02_Huacal_Frutas_Tropicales (Stacked Market Slatted Crates with Tropical Fruits)
    bm = bmesh.new()
    huacales = [
        ((-0.48,  0.00, 0.00),  6.0, MAT_PLANTAIN_GREEN),
        (( 0.50, -0.06, 0.00), -9.0, MAT_WRAPPER_ORANGE),
        ((-0.05,  0.06, 0.58), 12.0, MAT_CHIVA_YELLOW),
    ]
    for (hx, hy, hz), hrot, fruit_mat in huacales:
        part = bmesh.new()
        add_box(part, (0.86, 0.62, 0.06), (0, 0, 0.03), MAT_WOOD_PAISA, bevel=0.01)
        for cx in (-0.39, 0.39):
            for cy in (-0.27, 0.27):
                add_box(part, (0.07, 0.07, 0.56), (cx, cy, 0.28), MAT_WOOD_PAISA, bevel=0.01)
        for z_slat in (0.16, 0.34, 0.50):
            for sy in (-0.29, 0.29):
                add_box(part, (0.88, 0.04, 0.08), (0, sy, z_slat), MAT_WOOD_PAISA, bevel=0.008)
            for sx in (-0.41, 0.41):
                add_box(part, (0.04, 0.60, 0.08), (sx, 0, z_slat), MAT_WOOD_PAISA, bevel=0.008)
        # Mound of plump tropical fruits (mangoes, papayas, plantains) inside each huacal
        for fx in (-0.22, 0.0, 0.22):
            for fy in (-0.12, 0.12):
                add_sphere(part, (0.16, 0.14, 0.14), (fx, fy, 0.52),
                           fruit_mat if (fx + fy) >= 0 else MAT_CHIVA_YELLOW, segs=12, rings=8)
        merge_part(bm, part, MAT_WOOD_PAISA, _xform((hx, hy, hz), (0, 0, hrot)), smooth=True)
    props.append(spawn_prop("Prop_Crate_02_Huacal_Frutas_Tropicales", bm, mat_lib, mat_out, coll,
                            loc=(-10.2, row_y, 0.0), outline=0.010,
                            meta={"category": "crate", "biomes": "All,Beach,Cartagena,Guatape"}))

    # 3. Prop_Crate_03_Cajas_Chocoramo_Tienda (Bright Arcade Tienda Delivery Boxes + Tricolor Barrel)
    bm = bmesh.new()
    boxes = [
        ((-0.42,  0.05, 0.42), (0.84, 0.84, 0.84),   5.0, MAT_WRAPPER_ORANGE, MAT_CHOCO_GLAZE),
        (( 0.46,  0.12, 0.36), (0.72, 0.72, 0.72), -14.0, MAT_SANTAFE_RED,    MAT_CHIVA_YELLOW),
        ((-0.24,  0.08, 1.16), (0.66, 0.66, 0.66),  18.0, MAT_WRAPPER_ORANGE, MAT_PURE_WHITE),
    ]
    for (bx, by, bz), bsz, brot, m_main, m_band in boxes:
        add_box(bm, bsz, (bx, by, bz), m_main, rot_deg=(0, 0, brot), bevel=0.035)
        add_box(bm, (bsz[0] * 1.03, bsz[1] * 1.03, bsz[2] * 0.24), (bx, by, bz + bsz[2] * 0.18),
                m_band, rot_deg=(0, 0, brot), bevel=0.02)
    # Blue Street Drum Barrel in front-right
    add_cyl(bm, 0.34, 0.34, 0.96, (0.52, -0.52, 0.48), MAT_MILLOS_BLUE, segs=18)
    for rz in (0.24, 0.72):
        add_torus(bm, 0.345, 0.026, (0.52, -0.52, rz), MAT_CHIVA_YELLOW, maj_seg=18, min_seg=8)
    props.append(spawn_prop("Prop_Crate_03_Cajas_Chocoramo_Tienda", bm, mat_lib, mat_out, coll,
                            loc=(-5.0, row_y, 0.0), outline=0.010,
                            meta={"category": "crate", "biomes": "All,NeonCity,Comuna13,Bogota"}))

    # 4. Prop_Crate_04_Contenedor_Puerto_Cali (Stylized Cali/Buenaventura Salsa Port Container)
    bm = bmesh.new()
    # 2.5m wide x 5.6m long x 2.55m tall corrugated cargo container
    add_box(bm, (2.48, 5.56, 2.52), (0, 0, 1.28), MAT_MARIMONDA_GRN, bevel=0.04)
    # Corner frame posts & rails in bold yellow/charcoal
    for sx in (-1.22, 1.22):
        for sy in (-2.74, 2.74):
            add_box(bm, (0.18, 0.18, 2.56), (sx, sy, 1.28), MAT_CHIVA_YELLOW, bevel=0.02)
    # Side Corrugation Ribs + Bold Diagonal Colombian Carnival Stripe Panel
    for ry in [(-2.2 + i * 0.55) for i in range(9)]:
        for sx in (-1.25, 1.25):
            add_box(bm, (0.08, 0.24, 2.15), (sx, ry, 1.28), MAT_YIPAO_GREEN, bevel=0.015)
    for sx in (-1.27, 1.27):
        add_box(bm, (0.09, 2.20, 0.78), (sx, 0.0, 1.32), MAT_CHIVA_YELLOW, bevel=0.02)
        add_box(bm, (0.10, 2.20, 0.22), (sx, 0.0, 1.02), MAT_SANTAFE_RED, bevel=0.015)
    # Front (-Y) & Back (+Y) Cargo Doors with Vertical Chrome Locking Bars
    for sy in (-2.78, 2.78):
        for lx in (-0.45, -0.15, 0.15, 0.45):
            add_cyl(bm, 0.028, 0.028, 2.28, (lx, sy, 1.28), MAT_CHROME, segs=10)
    props.append(spawn_prop("Prop_Crate_04_Contenedor_Puerto_Cali", bm, mat_lib, mat_out, coll,
                            loc=(0.8, row_y, 0.0), outline=0.014,
                            meta={"category": "container", "biomes": "NeonCity,Beach,CaliPort"}))

    # 5. Prop_Culture_05_Cabina_Metrocable (Medellín Comuna 13 / Monserrate Cable-Car Gondola)
    bm = bmesh.new()
    # Bottom bumper base + sculpted gondola cabin + wraparound toon glass + overhead hanger arm
    add_box(bm, (1.85, 1.85, 0.18), (0, 0, 0.09), MAT_MATTE_CHARCOAL, bevel=0.03)
    add_box(bm, (2.05, 2.05, 0.92), (0, 0, 0.62), MAT_TRANSMI_RED, taper_top=1.06, bevel=0.05)
    add_box(bm, (2.10, 2.10, 0.20), (0, 0, 1.06), MAT_CHIVA_YELLOW, bevel=0.025)
    # Panoramic Glass Cabin Middle + Corner Pillars + Blue Roof Cap
    add_box(bm, (1.92, 1.92, 1.02), (0, 0, 1.62), MAT_GLASS_TOON, bevel=0.03)
    for sx in (-0.96, 0.96):
        for sy in (-0.96, 0.96):
            add_box(bm, (0.14, 0.14, 1.08), (sx, sy, 1.62), MAT_MATTE_CHARCOAL, bevel=0.02)
    add_box(bm, (2.06, 2.06, 0.24), (0, 0, 2.22), MAT_MILLOS_BLUE, taper_top=0.86, bevel=0.04)
    # Overhead J-Hanger Suspension Arm & Cable Pulley Wheel
    add_spline_tube(bm, [
        (0.0, 0.0, 2.32), (0.0, 0.35, 2.75), (0.0, 0.0, 3.22)
    ], 0.075, MAT_CHROME, samples_per_seg=4, sides=12)
    add_box(bm, (0.24, 0.95, 0.16), (0, 0, 3.28), MAT_MATTE_CHARCOAL, bevel=0.025)
    for wy in (-0.32, 0.32):
        add_cyl(bm, 0.16, 0.16, 0.08, (0, wy, 3.36), MAT_CHIVA_YELLOW, segs=16, rot_deg=(0, 90, 0))
    props.append(spawn_prop("Prop_Culture_05_Cabina_Metrocable", bm, mat_lib, mat_out, coll,
                            loc=(6.8, row_y, 0.0), outline=0.012,
                            meta={"category": "culture_landmark", "biomes": "NeonCity,Comuna13,Monserrate"}))

    # 6. Prop_Culture_06_Pico_Champetero_Tower (Giant Neon Caribbean "Picó" Sound System Stack)
    bm = bmesh.new()
    # Heavy stage base + psychedelic neon speaker cabinet + crown marquee
    add_box(bm, (2.95, 1.65, 0.22), (0, 0, 0.11), MAT_MATTE_CHARCOAL, bevel=0.03)
    add_box(bm, (2.75, 1.40, 2.95), (0, 0, 1.68), MAT_MARIMONDA_MAG, bevel=0.04)
    add_box(bm, (2.52, 0.12, 2.72), (0, -0.70, 1.68), MAT_CHIVA_YELLOW, bevel=0.025)
    # 4 Giant Bass Subwoofers + 2 Upper Horn Tweeters on front (-Y)
    for row_z, ring_mat, cone_r in ((0.95, MAT_MARIMONDA_GRN, 0.46), (2.05, MAT_MARIMONDA_CYN, 0.42)):
        for sx in (-0.62, 0.62):
            add_cyl(bm, cone_r, cone_r * 0.72, 0.18, (sx, -0.74, row_z), MAT_MATTE_CHARCOAL, segs=22, rot_deg=(90, 0, 0))
            add_torus(bm, cone_r, 0.055, (sx, -0.78, row_z), ring_mat, maj_seg=22, min_seg=10, rot_deg=(90, 0, 0))
            add_sphere(bm, cone_r * 0.36, (sx, -0.78, row_z), MAT_NITRO_BLUE, segs=14, rings=10)
    # Crown "EL REY PICÓ" Neon Marquee Crest
    add_box(bm, (2.90, 0.35, 0.56), (0, -0.52, 3.38), MAT_MILLOS_BLUE, taper_top=0.82, bevel=0.03)
    add_box(bm, (2.45, 0.40, 0.26), (0, -0.54, 3.38), MAT_NITRO_FIRE, bevel=0.02)
    props.append(spawn_prop("Prop_Culture_06_Pico_Champetero_Tower", bm, mat_lib, mat_out, coll,
                            loc=(12.2, row_y, 0.0), outline=0.013,
                            meta={"category": "culture_landmark", "biomes": "Beach,NeonCity,Cartagena,Cali"}))

    return props


# ==============================================================================
# COLLECTION 4: 04_Obstaculos_MarioKart_Colombia (8 Mario Kart Toon Track Hazards)
# ==============================================================================
def build_mariokart_obstacles(mat_lib, mat_out):
    coll = get_or_create_collection("04_Obstaculos_MarioKart_Colombia")
    props = []
    row_y = 14.5

    # 1. Prop_Hazard_01_Estatua_SanAgustin (Mario Kart Thwomp-style Megalithic Guardian Pillar)
    # Footprint ~1.9m x 1.7m, Height ~3.15m -> Direct drop-in for TrackHazard Pillars & Jungle Trail!
    bm = bmesh.new()
    # Mossy stepped stone pedestal
    add_box(bm, (1.92, 1.72, 0.32), (0, 0, 0.16), MAT_MOSS_ANDES, bevel=0.04)
    add_box(bm, (1.72, 1.54, 0.26), (0, 0, 0.44), MAT_STONE_MEGALITH, bevel=0.03)
    # Chunky Carved Torso & Crossed Arms holding Tumbaga Ceremonial Staff
    add_box(bm, (1.52, 1.32, 1.05), (0, 0, 1.08), MAT_STONE_MEGALITH, bevel=0.05)
    for sx in (-1, 1):
        add_box(bm, (0.58, 0.28, 0.36), (sx * 0.42, -0.68, 1.05), MAT_STONE_MEGALITH, rot_deg=(0, sx * -14, 0), bevel=0.04)
    add_cyl(bm, 0.07, 0.07, 0.95, (0, -0.82, 1.06), MAT_MUISCA_GOLD, segs=12)
    # Oversized Blocky San Agustín Jaguar-Warrior Head + Headdress + Fangs + Glowing Cyan Eyes!
    add_box(bm, (1.68, 1.44, 1.12), (0, 0, 2.12), MAT_STONE_MEGALITH, bevel=0.06)
    # Carved Headdress Crown with Moss & Gold Sun Crest
    add_box(bm, (1.84, 1.56, 0.42), (0, 0, 2.86), MAT_STONE_MEGALITH, taper_top=0.88, bevel=0.04)
    add_box(bm, (1.62, 1.36, 0.16), (0, 0.04, 3.12), MAT_MOSS_ANDES, bevel=0.03)
    add_faceted_gem(bm, (0.24, 0.10, 0.24), (0, -0.80, 2.86), MAT_MUISCA_GOLD, sides=8, rot_deg=(90, 0, 0))
    # Fierce Brow, Glowing Eyes, Broad Nose & Iconic Protruding San Agustín Jaguar Fangs (-Y face)
    add_box(bm, (1.42, 0.20, 0.18), (0, -0.74, 2.44), MAT_STONE_MEGALITH, bevel=0.03)
    for sx in (-1, 1):
        add_sphere(bm, (0.18, 0.10, 0.14), (sx * 0.38, -0.74, 2.26), MAT_NITRO_BLUE, segs=14, rings=10)
        # Jaguar Canine Fangs!
        add_cyl(bm, 0.08, 0.015, 0.24, (sx * 0.30, -0.78, 1.76), MAT_PURE_WHITE, segs=10, rot_deg=(180, 0, 0))
    add_box(bm, (0.36, 0.22, 0.28), (0, -0.78, 2.12), MAT_STONE_MEGALITH, bevel=0.04)
    add_box(bm, (0.96, 0.16, 0.24), (0, -0.73, 1.82), MAT_MATTE_CHARCOAL, bevel=0.02)
    props.append(spawn_prop("Prop_Hazard_01_Estatua_SanAgustin", bm, mat_lib, mat_out, coll,
                            loc=(-18.5, row_y, 0.0), outline=0.014,
                            meta={"category": "hazard_pillar", "hazard_kind": "Pillars", "biomes": "Jungle,SanAgustin,CiudadPerdida"}))

    # 2. Prop_Hazard_02_Canon_Pirata_Cartagena (Chunky Toon Colonial Fortress Cannon Obstacle)
    bm = bmesh.new()
    # Stepped Wooden Naval Carriage + 4 Brass-Rimmed Wheels
    add_box(bm, (1.18, 1.85, 0.24), (0, 0.10, 0.38), MAT_WOOD_PAISA, bevel=0.03)
    for sx in (-0.50, 0.50):
        add_box(bm, (0.20, 1.55, 0.44), (sx, 0.15, 0.68), MAT_WOOD_PAISA, bevel=0.03)
        add_box(bm, (0.20, 0.95, 0.28), (sx, 0.32, 0.98), MAT_WOOD_PAISA, bevel=0.025)
        for wy in (-0.48, 0.68):
            add_cyl(bm, 0.34, 0.34, 0.16, (sx * 1.24, wy, 0.34), MAT_WOOD_PAISA, segs=18, rot_deg=(0, 90, 0))
            add_torus(bm, 0.33, 0.035, (sx * 1.24, wy, 0.34), MAT_GOLD_BRASS, maj_seg=18, min_seg=8, rot_deg=(0, 90, 0))
    # Chunky Flared Toon Cannon Barrel aimed slightly upward toward -Y!
    add_cyl(bm, 0.16, 0.16, 1.42, (0, 0.15, 1.08), MAT_GOLD_BRASS, segs=14, rot_deg=(0, 90, 0))  # Trunnion axle
    add_cyl(bm, 0.34, 0.44, 2.15, (0, -0.15, 1.22), MAT_MATTE_CHARCOAL, segs=22, rot_deg=(-82, 0, 0))
    # Flared Muzzle Ring + Dark Bore + Glowing Fuse Spark at Cascabel
    add_torus(bm, 0.38, 0.085, (0, -1.18, 1.37), MAT_GOLD_BRASS, maj_seg=22, min_seg=10, rot_deg=(98, 0, 0))
    add_sphere(bm, 0.24, (0, 0.96, 1.07), MAT_MATTE_CHARCOAL, segs=16, rings=12)
    add_spline_tube(bm, [(0, 0.85, 1.38), (0.08, 0.98, 1.62), (0.16, 1.05, 1.72)], 0.03, MAT_BURLAP_CAFE, samples_per_seg=3, sides=8)
    add_sphere(bm, 0.13, (0.17, 1.06, 1.75), MAT_NITRO_FIRE, segs=12, rings=10)
    # Pyramid of Iron Cannonballs beside the carriage
    for ball_pos in ((-0.72, -0.72, 0.20), (-0.34, -0.78, 0.20), (-0.54, -0.42, 0.20), (-0.53, -0.64, 0.50)):
        add_sphere(bm, 0.20, ball_pos, MAT_MATTE_CHARCOAL, segs=14, rings=10)
    props.append(spawn_prop("Prop_Hazard_02_Canon_Pirata_Cartagena", bm, mat_lib, mat_out, coll,
                            loc=(-13.5, row_y, 0.0), outline=0.013,
                            meta={"category": "hazard_pillar", "hazard_kind": "Pillars", "biomes": "Beach,Cartagena"}))

    # 3. Prop_Hazard_03_Chiva_Barrera_Movil (6.0m x 1.2m x 1.75m Sliding Mario Kart Roadblock Gate!)
    # Matches ProceduralTrack HazardKind.Gate gsize = (6.0, 1.7, 1.2) 1-to-1!
    bm = bmesh.new()
    # Heavy Rubber Bumper Skirt with Rolling Skates
    add_box(bm, (5.96, 1.18, 0.28), (0, 0, 0.18), MAT_TIRE_RUBBER, bevel=0.04)
    for wx in (-2.35, -0.80, 0.80, 2.35):
        for sy in (-0.50, 0.50):
            add_cyl(bm, 0.16, 0.16, 0.14, (wx, sy, 0.16), MAT_MATTE_CHARCOAL, segs=14, rot_deg=(90, 0, 0))
    # Main Folkloric Chiva / TransMilenio Barrier Hull (Yellow/Blue/Red + Hazard Stripes!)
    add_box(bm, (5.84, 1.08, 0.44), (0, 0, 0.54), MAT_HAZARD_STRIPE, bevel=0.035)
    add_box(bm, (5.76, 1.04, 0.56), (0, 0, 1.02), MAT_SANTAFE_RED, bevel=0.04)
    add_box(bm, (5.80, 1.08, 0.22), (0, 0, 1.22), MAT_CHIVA_FILETEADO, bevel=0.025)
    # Stylized Arcade Chiva Windows along both -Y and +Y faces + Twin End Headlights!
    for sy in (-0.54, 0.54):
        for wx in (-1.95, -0.65, 0.65, 1.95):
            add_box(bm, (0.92, 0.06, 0.28), (wx, sy, 1.00), MAT_MILLOS_BLUE, bevel=0.015)
    for sx in (-2.92, 2.92):
        add_cyl(bm, 0.15, 0.15, 0.10, (sx, 0, 0.88), MAT_LED_AMBER, segs=16, rot_deg=(0, 90, 0))
        add_torus(bm, 0.16, 0.025, (sx, 0, 0.88), MAT_CHROME, maj_seg=16, min_seg=8, rot_deg=(0, 90, 0))
    # Wooden Chiva Roof Rack ("Parrilla de Chiva") loaded with Coffee Sacks & Milk Cans up to Z=1.74m
    add_box(bm, (5.40, 0.96, 0.10), (0, 0, 1.38), MAT_WOOD_PAISA, bevel=0.02)
    for rx in (-2.2, 0.0, 2.2):
        add_sphere(bm, (0.48, 0.34, 0.22), (rx, 0, 1.56), MAT_BURLAP_CAFE, segs=12, rings=8)
    for mx in (-1.1, 1.1):
        add_cyl(bm, 0.16, 0.13, 0.34, (mx, 0, 1.58), MAT_CHROME, segs=14)
    props.append(spawn_prop("Prop_Hazard_03_Chiva_Barrera_Movil", bm, mat_lib, mat_out, coll,
                            loc=(-6.8, row_y, 0.0), outline=0.013,
                            meta={"category": "hazard_gate", "hazard_kind": "Gate", "biomes": "All"}))

    # 4A & 4B. Prop_Hazard_04A_Molino_Tumbaga_Poste + Prop_Hazard_04B_Molino_Tumbaga_Brazo (Sweeper!)
    # 04A: Hub Post (1.45m diameter, 2.9m tall, grounded at Z=0)
    bm_post = bmesh.new()
    add_cyl(bm_post, 0.78, 0.70, 0.36, (0, 0, 0.18), MAT_STONE_MEGALITH, segs=22)
    add_cyl(bm_post, 0.56, 0.52, 2.05, (0, 0, 1.38), MAT_MUISCA_GOLD, segs=22)
    add_torus(bm_post, 0.60, 0.09, (0, 0, 1.05), MAT_HAZARD_STRIPE, maj_seg=22, min_seg=10)
    add_torus(bm_post, 0.58, 0.07, (0, 0, 2.25), MAT_COPPER_GRECA, maj_seg=22, min_seg=10)
    # Crowned with Glowing Muzo Emerald Beacon Crystal
    add_faceted_gem(bm_post, (0.38, 0.38, 0.48), (0, 0, 2.68), MAT_EMERALD_GLOW, sides=8)
    sweeper_loc = (0.5, row_y, 0.0)
    props.append(spawn_prop("Prop_Hazard_04A_Molino_Tumbaga_Poste", bm_post, mat_lib, mat_out, coll,
                            loc=sweeper_loc, outline=0.013,
                            meta={"category": "hazard_sweeper_post", "hazard_kind": "SweeperPost", "biomes": "All"}))

    # 04B: Rotating Sweeper Arm! Pivot at (0,0,0), extends along +X to +8.4m, centered at Z=0
    # (Placed at Z=1.05 in showroom so it visually mounts onto 04A_Poste; exports around local (0,0,0)!)
    bm_arm = bmesh.new()
    # Rotating collar ring around (0,0,0)
    add_cyl(bm_arm, 0.66, 0.66, 0.56, (0, 0, 0), MAT_COPPER_GRECA, segs=22)
    # 8.4m Sweeping Hazard Boom Arm along +X with Padded Red/Orange Bumper Drums
    add_cyl(bm_arm, 0.24, 0.20, 8.10, (4.20, 0, 0), MAT_HAZARD_STRIPE, segs=18, rot_deg=(0, 90, 0))
    for rx, drum_mat in ((1.9, MAT_SANTAFE_RED), (3.9, MAT_WRAPPER_ORANGE), (5.9, MAT_SANTAFE_RED), (7.9, MAT_MUISCA_GOLD)):
        add_cyl(bm_arm, 0.34, 0.34, 0.85, (rx, 0, 0), drum_mat, segs=18, rot_deg=(0, 90, 0))
    add_sphere(bm_arm, (0.38, 0.36, 0.36), (8.38, 0, 0), MAT_NITRO_FIRE, segs=14, rings=10)
    props.append(spawn_prop("Prop_Hazard_04B_Molino_Tumbaga_Brazo", bm_arm, mat_lib, mat_out, coll,
                            loc=(sweeper_loc[0], sweeper_loc[1], 1.05), outline=0.013, ground_z=False,
                            meta={"category": "hazard_sweeper_arm", "hazard_kind": "SweeperArm", "biomes": "All"}))

    # 5. Prop_Hazard_05_Cristal_Sal_Hielo (Zipaquirá Violet Halite & Macondo/Nevado Cyan Ice Cluster)
    bm = bmesh.new()
    add_sphere(bm, (1.05, 0.98, 0.36), (0, 0, 0.16), MAT_BASALT_DARK, segs=16, rings=10)
    shards = [
        (( 0.00,  0.00, 1.45), (0.46, 0.42, 1.42), (  4,  -3,   0), MAT_GLACIER_ICE),
        ((-0.48, -0.22, 1.02), (0.34, 0.32, 0.98), ( 12, -18,  20), MAT_HALITE_VIOLET),
        (( 0.50, -0.18, 1.08), (0.36, 0.32, 1.05), ( 10,  20, -15), MAT_GLACIER_ICE),
        ((-0.24,  0.44, 0.92), (0.32, 0.30, 0.86), (-16, -10,  35), MAT_HALITE_VIOLET),
        (( 0.32,  0.38, 0.85), (0.30, 0.28, 0.78), (-14,  16, -28), MAT_GLACIER_ICE),
    ]
    for c_pos, c_rad, c_rot, c_mat in shards:
        add_faceted_gem(bm, c_rad, c_pos, c_mat, sides=6, rot_deg=c_rot)
    props.append(spawn_prop("Prop_Hazard_05_Cristal_Sal_Hielo", bm, mat_lib, mat_out, coll,
                            loc=(10.5, row_y, 0.0), outline=0.013,
                            meta={"category": "hazard_pillar", "hazard_kind": "Pillars", "biomes": "Snow,Zipaquira,Macondo,NevadoRuiz"}))

    # 6. Prop_Hazard_06_Geiser_Volcanico_Ruiz (Nevado del Ruiz / Tatacoa Erupting Volcanic Vent Hazard)
    bm = bmesh.new()
    # Cragged dark basalt volcanic cone + glowing magma rim + toon fire plume
    add_cyl(bm, 1.18, 0.68, 1.25, (0, 0, 0.62), MAT_BASALT_DARK, segs=16)
    for k in range(6):
        a = math.radians(k * 60.0 + 15.0)
        add_box(bm, (0.48, 0.38, 0.75), (math.cos(a) * 0.88, math.sin(a) * 0.88, 0.38),
                MAT_BASALT_DARK, rot_deg=(0, 18, math.degrees(a)), taper_top=0.55, bevel=0.05)
    add_torus(bm, 0.62, 0.14, (0, 0, 1.22), MAT_NITRO_FIRE, maj_seg=18, min_seg=8)
    # Erupting Toon Magma & Steam Geyser Column
    add_cyl(bm, 0.44, 0.68, 1.15, (0, 0, 1.75), MAT_NITRO_FIRE, segs=16)
    add_sphere(bm, (0.64, 0.64, 0.44), (0, 0, 2.38), MAT_LED_AMBER, segs=16, rings=12)
    props.append(spawn_prop("Prop_Hazard_06_Geiser_Volcanico_Ruiz", bm, mat_lib, mat_out, coll,
                            loc=(14.5, row_y, 0.0), outline=0.013,
                            meta={"category": "hazard_pillar", "hazard_kind": "Pillars", "biomes": "Snow,Canyon,NevadoRuiz,Tatacoa"}))

    # 7. Prop_Hazard_07_Coloso_Paramo_Arco (Colossal Sumapaz Andean Stone Golem Arch from Boceto 15!)
    # Clear road span = 9.4m between inner pillars, clear height = 4.6m, total height = 7.4m!
    bm = bmesh.new()
    for sx in (-1, 1):
        # Massive Golem Forearm / Pillar planted on either side of the track (X = ±5.6m)
        add_box(bm, (2.25, 2.45, 0.65), (sx * 5.6, 0, 0.32), MAT_MOSS_ANDES, bevel=0.08)
        add_box(bm, (1.95, 2.05, 4.45), (sx * 5.5, 0, 2.75), MAT_STONE_MEGALITH, taper_top=1.08, bevel=0.10)
        # Glowing Cyan Rune Bands carved into the Golem Arms
        add_box(bm, (2.05, 2.15, 0.22), (sx * 5.5, 0, 2.15), MAT_NITRO_BLUE, bevel=0.03)
        # Broad Mossy Golem Shoulders curving inward over the track
        add_box(bm, (3.65, 2.25, 1.45), (sx * 4.2, 0, 5.25), MAT_STONE_MEGALITH, rot_deg=(0, sx * -16, 0), bevel=0.10)
        add_sphere(bm, (1.75, 1.15, 0.55), (sx * 4.3, 0, 6.02), MAT_MOSS_ANDES, segs=14, rings=10)
    # Spanning Stone Chest Bridge Beam across the Track (Clearance Z = 4.55m)
    add_box(bm, (8.60, 1.95, 1.25), (0, 0, 5.18), MAT_STONE_MEGALITH, bevel=0.09)
    add_faceted_gem(bm, (0.62, 0.25, 0.62), (0, -1.05, 5.18), MAT_NITRO_BLUE, sides=8, rot_deg=(90, 0, 0))
    # Colossal Horned Páramo Golem Head perched atop the Arch facing oncoming racers (-Y)!
    add_box(bm, (2.85, 2.20, 1.85), (0, -0.15, 6.55), MAT_STONE_MEGALITH, taper_top=0.90, bevel=0.10)
    add_sphere(bm, (1.45, 1.15, 0.45), (0, -0.10, 7.52), MAT_MOSS_ANDES, segs=16, rings=10)
    for sx in (-1, 1):
        #Glowing Cyan Golem Eyes + Curved Stone Frailejón Horns
        add_sphere(bm, (0.30, 0.16, 0.20), (sx * 0.65, -1.26, 6.68), MAT_NITRO_BLUE, segs=14, rings=10)
        add_spline_tube(bm, [
            (sx * 1.25, -0.15, 6.95),
            (sx * 2.15, -0.30, 7.45),
            (sx * 2.35, -0.40, 8.15),
        ], [0.28, 0.20, 0.08], MAT_STONE_MEGALITH, samples_per_seg=3, sides=10)
    props.append(spawn_prop("Prop_Hazard_07_Coloso_Paramo_Arco", bm, mat_lib, mat_out, coll,
                            loc=(0.0, 23.5, 0.0), outline=0.018,
                            meta={"category": "hazard_arch_landmark", "hazard_kind": "LandmarkArch", "biomes": "Snow,ParamoSumapaz,Jungle"}))

    return props


# ==============================================================================
# COLLECTION 5: 05_Mapa_Acuatico_Colombia (8 Aquatic Props: Caño Cristales & Amazonas)
# ==============================================================================
def build_aquatic_map_props(mat_lib, mat_out):
    coll = get_or_create_collection("05_Mapa_Acuatico_Colombia")
    props = []
    row_y = 30.0

    # 1. Prop_Aqua_01_Casa_Palafito_Cienaga (Colorful Colombian Stilt House over Water)
    bm = bmesh.new()
    # 6 Tall submerged/waterline timber stilt pilings + cross-bracing
    for px in (-2.0, 0.0, 2.0):
        for py in (-1.65, 1.55):
            add_cyl(bm, 0.14, 0.13, 2.25, (px, py, 1.12), MAT_BARK_CEIBA, segs=12)
            # Wet mossy waterline band around stilts
            add_cyl(bm, 0.16, 0.15, 0.45, (px, py, 0.35), MAT_MOSS_ANDES, segs=12)
    add_box(bm, (4.3, 0.14, 0.14), (0.0, -1.65, 1.35), MAT_WOOD_PAISA, rot_deg=(0, 12, 0), bevel=0.02)
    add_box(bm, (4.3, 0.14, 0.14), (0.0, 1.55, 1.35), MAT_WOOD_PAISA, rot_deg=(0, -12, 0), bevel=0.02)
    # Elevated wooden deck platform + front boat veranda
    add_box(bm, (4.85, 4.10, 0.22), (0.0, -0.10, 2.20), MAT_WOOD_PAISA, bevel=0.03)
    # Ladder descending from front veranda into the river
    for lx in (-0.30, 0.30):
        add_box(bm, (0.08, 0.10, 2.25), (-1.55 + lx, -2.20, 1.12), MAT_WOOD_PAISA, rot_deg=(12, 0, 0), bevel=0.015)
    for step_i in range(6):
        sz = 0.35 + step_i * 0.33
        sy = -2.42 + step_i * 0.07
        add_box(bm, (0.56, 0.10, 0.06), (-1.55, sy, sz), MAT_SADDLE_TAN, bevel=0.01)
    # Bright Ciénaga / Amazonas painted wooden clapboard cabin (Cyan + Yellow + Magenta trim)
    add_box(bm, (3.85, 2.75, 2.35), (0.0, 0.30, 3.45), MAT_MARIMONDA_CYN, bevel=0.04)
    add_box(bm, (3.92, 2.82, 0.55), (0.0, 0.30, 2.55), MAT_CHIVA_YELLOW, bevel=0.03)
    # Front door & shuttered windows
    add_box(bm, (0.85, 0.14, 1.72), (0.0, -1.08, 3.16), MAT_WOOD_PAISA, bevel=0.02)
    add_box(bm, (0.70, 0.14, 1.56), (0.0, -1.10, 3.16), MAT_MARIMONDA_MAG, bevel=0.02)
    for wx in (-1.25, 1.25):
        add_box(bm, (0.78, 0.14, 0.85), (wx, -1.08, 3.55), MAT_PURE_WHITE, bevel=0.02)
        add_box(bm, (0.62, 0.14, 0.68), (wx, -1.11, 3.55), MAT_SANTAFE_RED, bevel=0.02)
    # Veranda wooden posts & railing + life preserver ring & water drum
    for vx in (-2.22, -0.95, 0.45, 2.22):
        add_box(bm, (0.12, 0.12, 2.25), (vx, -2.02, 3.42), MAT_PURE_WHITE, bevel=0.02)
    add_box(bm, (2.75, 0.10, 0.10), (0.85, -2.02, 3.05), MAT_CHIVA_YELLOW, bevel=0.02)
    add_torus(bm, 0.34, 0.10, (1.35, -2.12, 2.95), MAT_SANTAFE_RED, maj_seg=18, min_seg=10, rot_deg=(90, 0, 0))
    add_cyl(bm, 0.28, 0.28, 0.76, (1.85, -1.62, 2.68), MAT_WATER_TANK_BLUE, segs=14)
    # Sloped corrugated tin & terracotta tropical roof
    add_box(bm, (4.55, 4.45, 0.14), (0.0, -0.05, 4.82), MAT_TIN_ROOF, rot_deg=(8, 0, 0), bevel=0.03)
    add_box(bm, (4.60, 0.22, 0.18), (0.0, -2.22, 4.52), MAT_TERRACOTTA_ROOF, bevel=0.02)
    props.append(spawn_prop(
        "Prop_Aqua_01_Casa_Palafito_Cienaga", bm, mat_lib, mat_out, coll,
        loc=(-15.5, row_y, 0.0), outline=0.013,
        meta={"category": "house", "biomes": "Aquatic,Beach,Jungle"}
    ))

    # 2. Prop_Aqua_02_Chalupa_Lancha_Colombiana (Painted River Boat / Chalupa with Canopy)
    bm = bmesh.new()
    # Lofted wooden boat hull (pointed bow at -Y, flat stern transom at +Y)
    hull_profiles = [
        (0.0, -2.45, 0.58, 0.14, 0.28),
        (0.0, -1.65, 0.42, 0.88, 0.52),
        (0.0, -0.40, 0.36, 1.38, 0.58),
        (0.0,  1.05, 0.36, 1.34, 0.58),
        (0.0,  2.15, 0.40, 1.16, 0.56),
    ]
    for i in range(len(hull_profiles) - 1):
        _, y0, z0, w0, h0 = hull_profiles[i]
        _, y1, z1, w1, h1 = hull_profiles[i + 1]
        ym = 0.5 * (y0 + y1)
        zm = 0.5 * (z0 + z1)
        wm = 0.5 * (w0 + w1)
        hm = 0.5 * (h0 + h1)
        dy = abs(y1 - y0) + 0.08
        add_box(bm, (wm, dy, hm), (0.0, ym, zm), MAT_MILLOS_BLUE, bevel=0.05)
        # Colombian tricolor gunwale stripe along upper hull
        add_box(bm, (wm + 0.06, dy, 0.12), (0.0, ym, zm + hm * 0.40), MAT_CHIVA_YELLOW, bevel=0.02)
        add_box(bm, (wm + 0.05, dy, 0.08), (0.0, ym, zm + hm * 0.20), MAT_SANTAFE_RED, bevel=0.015)
    # Recessed dark deck floor + 3 wooden passenger benches
    add_box(bm, (1.06, 3.10, 0.14), (0.0, 0.15, 0.34), MAT_WOOD_PAISA, bevel=0.02)
    for by in (-1.05, -0.10, 0.85):
        add_box(bm, (1.18, 0.34, 0.09), (0.0, by, 0.56), MAT_SADDLE_TAN, bevel=0.02)
    # Sun canopy frame + colorful striped tarp awning
    for px in (-0.56, 0.56):
        for py in (-1.10, 1.05):
            add_cyl(bm, 0.035, 0.035, 1.22, (px, py, 1.18), MAT_CHROME, segs=10)
    add_box(bm, (1.36, 2.55, 0.10), (0.0, -0.02, 1.80), MAT_CHIVA_YELLOW, bevel=0.03)
    add_box(bm, (0.46, 2.58, 0.11), (0.0, -0.02, 1.81), MAT_SANTAFE_RED, bevel=0.02)
    # Outboard motor at stern (+Y)
    add_box(bm, (0.42, 0.48, 0.44), (0.0, 2.34, 0.82), MAT_MATTE_CHARCOAL, bevel=0.04)
    add_box(bm, (0.38, 0.44, 0.16), (0.0, 2.34, 0.98), MAT_WRAPPER_ORANGE, bevel=0.03)
    add_cyl(bm, 0.06, 0.05, 0.65, (0.0, 2.40, 0.36), MAT_MATTE_CHARCOAL, segs=10)
    props.append(spawn_prop(
        "Prop_Aqua_02_Chalupa_Lancha_Colombiana", bm, mat_lib, mat_out, coll,
        loc=(-10.8, row_y, 0.0), outline=0.011,
        meta={"category": "vehicle_decor", "biomes": "Aquatic,Beach,Jungle"}
    ))

    # 3. Prop_Aqua_03_Muelle_Madera_Flotante (Floating Wooden Pier / Pontoon Dock)
    bm = bmesh.new()
    # Blue plastic pontoon flotation drums underneath
    for dx in (-1.55, 1.55):
        add_cyl(bm, 0.34, 0.34, 4.60, (dx, 0.0, 0.34), MAT_WATER_TANK_BLUE, segs=16, rot_deg=(90, 0, 0))
    # Longitudinal timber stringers
    for sx in (-1.65, 0.0, 1.65):
        add_box(bm, (0.20, 4.90, 0.18), (sx, 0.0, 0.72), MAT_BARK_CEIBA, bevel=0.02)
    # 12 Individual bevelled wooden planks across dock surface
    for p_i in range(12):
        py = -2.25 + p_i * 0.41
        mat_p = MAT_WOOD_PAISA if (p_i % 3 != 0) else MAT_SADDLE_TAN
        add_box(bm, (3.85, 0.36, 0.12), (0.0, py, 0.86), mat_p, bevel=0.02)
    # 4 Corner mooring bollards with rope wraps + rubber tire fenders along sides
    for bx in (-1.72, 1.72):
        for by in (-2.05, 2.05):
            add_cyl(bm, 0.15, 0.13, 0.75, (bx, by, 1.25), MAT_BARK_CEIBA, segs=12)
            add_cyl(bm, 0.18, 0.18, 0.10, (bx, by, 1.58), MAT_GOLD_BRASS, segs=12)
            add_torus(bm, 0.17, 0.045, (bx, by, 1.22), MAT_VUELTIAO_WEAVE, maj_seg=14, min_seg=8)
    for ty in (-1.15, 1.15):
        for sx in (-1, 1):
            add_torus(bm, 0.30, 0.11, (sx * 1.98, ty, 0.68), MAT_TIRE_RUBBER, maj_seg=16, min_seg=10, rot_deg=(0, 90, 0))
    props.append(spawn_prop(
        "Prop_Aqua_03_Muelle_Madera_Flotante", bm, mat_lib, mat_out, coll,
        loc=(-6.2, row_y, 0.0), outline=0.011,
        meta={"category": "architecture", "biomes": "Aquatic,Beach"}
    ))

    # 4. Prop_Aqua_04_Roca_Macarenia_Cristales (Caño Cristales Rainbow River-Coral Rock Cluster)
    bm = bmesh.new()
    # Sculpted river-carved dark quartzite / sandstone stepped ledges
    add_sphere(bm, (2.15, 1.85, 0.52), (0.0, 0.0, 0.34), MAT_STONE_MEGALITH, segs=18, rings=10)
    add_sphere(bm, (1.25, 1.15, 0.82), (-0.55, 0.25, 0.62), MAT_BASALT_DARK, segs=16, rings=10)
    add_sphere(bm, (1.05, 0.98, 0.64), (0.75, -0.25, 0.48), MAT_STONE_MEGALITH, segs=16, rings=10)
    # Lush flowing ribbons & cushions of Macarenia clavigera perched prominently ON TOP of the rock terraces!
    mac_mats = [MAT_CRIMSON_LILY, MAT_BUGANVILLA_PINK, MAT_GUAYACAN_GOLD, MAT_YIPAO_GREEN, MAT_MARIMONDA_MAG]
    for m_i in range(16):
        ang = math.radians(m_i * 22.5)
        rad = 0.30 + (m_i % 3) * 0.52
        mx = math.cos(ang) * rad * 1.15
        my = math.sin(ang) * rad * 0.95
        mz = 0.72 + (1.45 - rad) * 0.42 + (0.28 if mx < -0.15 else 0.0)
        mm = mac_mats[m_i % len(mac_mats)]
        add_sphere(bm, (0.58, 0.44, 0.32), (mx, my, mz), mm, segs=14, rings=8)
        # Flowing cascade frond plumes draping over the rock edges
        add_spline_tube(bm, [
            (mx, my, mz + 0.14),
            (mx * 1.22, my - 0.36, mz - 0.05),
            (mx * 1.38, my - 0.78, max(0.18, mz - 0.36)),
        ], [0.20, 0.15, 0.06], mm, samples_per_seg=3, sides=8)
    props.append(spawn_prop(
        "Prop_Aqua_04_Roca_Macarenia_Cristales", bm, mat_lib, mat_out, coll,
        loc=(-1.5, row_y, 0.0), outline=0.011,
        meta={"category": "flora_rock", "biomes": "Aquatic,Jungle"}
    ))

    # 5. Prop_Aqua_05_Arco_Delfin_Rosado (Colossal Amazonian Pink River Dolphin Jumping Arch)
    bm = bmesh.new()
    # Two splashing turquoise water-wave pedestals straddling the 11m road (clear span ~11.6m)
    for sx in (-1, 1):
        bx = sx * 6.40
        add_cyl(bm, 1.45, 1.15, 1.10, (bx, 0.0, 0.55), MAT_NITRO_BLUE, segs=18)
        for sp_i in range(6):
            sa = math.radians(sp_i * 60.0)
            add_sphere(bm, (0.58, 0.45, 0.75),
                       (bx + math.cos(sa) * 1.05, math.sin(sa) * 1.05, 0.95),
                       MAT_PURE_WHITE, segs=12, rings=8)
    # Graceful parabolic leaping Pink River Dolphin (Tonina) body from -X (tail) to +X (rostrum/head)
    arch_pts = []
    arch_radii = []
    for k in range(15):
        t = k / 14.0
        ax = -6.30 + t * 12.60
        az = 0.95 + math.sin(t * math.pi) * 6.20
        # Dolphin profile: slender tail stock -> plump torso -> melon forehead -> long Amazonian beak
        if t < 0.25:
            r = 0.28 + (t / 0.25) * 0.62
        elif t < 0.72:
            r = 0.90 + math.sin(((t - 0.25) / 0.47) * math.pi) * 0.34
        elif t < 0.88:
            r = 0.92 * (1.0 - (t - 0.72) * 2.2)
        else:
            r = 0.26
        arch_pts.append((ax, 0.0, az))
        arch_radii.append(max(0.20, r))
    add_spline_tube(bm, arch_pts, arch_radii, MAT_TONINA_PINK, samples_per_seg=3, sides=16)
    # Characteristic low Amazonian dorsal ridge at apex + wide pectoral flippers + tail flukes
    add_box(bm, (1.85, 0.24, 0.68), (0.0, 0.0, 7.55), MAT_MARIMONDA_MAG, taper_top=0.35, bevel=0.06)
    for sy in (-1, 1):
        # Pectoral flippers near front quarter (+X)
        add_box(bm, (1.15, 1.35, 0.18), (3.45, sy * 1.15, 4.45), MAT_TONINA_PINK,
                rot_deg=(sy * 28, 22, sy * -18), bevel=0.05)
        # Horizontal tail flukes at -X base
        add_box(bm, (0.95, 1.30, 0.16), (-6.15, sy * 0.78, 1.55), MAT_MARIMONDA_MAG,
                rot_deg=(0, -35, sy * 22), bevel=0.04)
        # Cute expressive toon eyes near melon head (+X)
        add_sphere(bm, (0.16, 0.10, 0.16), (4.95, sy * 0.62, 3.25), MAT_PURE_WHITE, segs=12, rings=8)
        add_sphere(bm, (0.09, 0.08, 0.09), (5.02, sy * 0.67, 3.25), MAT_MATTE_CHARCOAL, segs=10, rings=8)
    props.append(spawn_prop(
        "Prop_Aqua_05_Arco_Delfin_Rosado", bm, mat_lib, mat_out, coll,
        loc=(4.5, row_y + 1.5, 0.0), outline=0.015,
        meta={"category": "landmark_arch", "hazard_kind": "Arch", "biomes": "Aquatic"}
    ))

    # 6. Prop_Aqua_06_Boya_Barril_Acuatico (Mario Kart Bobbing River Slalom Buoy Hazard)
    bm = bmesh.new()
    # Wide floating white/orange foam ring collar at waterline
    add_torus(bm, 0.82, 0.26, (0.0, 0.0, 0.28), MAT_WRAPPER_ORANGE, maj_seg=20, min_seg=12)
    add_cyl(bm, 0.72, 0.80, 0.48, (0.0, 0.0, 0.34), MAT_PURE_WHITE, segs=18)
    # Chunky cartoon iron/plastic navigation buoy core + bumper spikes
    add_sphere(bm, (0.72, 0.72, 0.68), (0.0, 0.0, 0.86), MAT_CHIVA_YELLOW, segs=18, rings=12)
    add_cyl(bm, 0.74, 0.74, 0.24, (0.0, 0.0, 0.86), MAT_MILLOS_BLUE, segs=18)
    for sp_k in range(6):
        sa = math.radians(sp_k * 60.0)
        add_cyl(bm, 0.13, 0.02, 0.34,
                (math.cos(sa) * 0.82, math.sin(sa) * 0.82, 0.86),
                MAT_SANTAFE_RED, segs=10, rot_deg=(0, 90, math.degrees(sa)))
    # Tall lattice beacon tower + glowing amber warning dome on top
    for lx in (-0.22, 0.22):
        for ly in (-0.22, 0.22):
            add_cyl(bm, 0.035, 0.025, 1.15, (lx * 0.8, ly * 0.8, 1.85), MAT_MATTE_CHARCOAL, segs=8)
    add_cyl(bm, 0.28, 0.24, 0.16, (0.0, 0.0, 2.42), MAT_MATTE_CHARCOAL, segs=14)
    add_sphere(bm, (0.22, 0.22, 0.28), (0.0, 0.0, 2.64), MAT_LED_AMBER, segs=14, rings=10)
    props.append(spawn_prop(
        "Prop_Aqua_06_Boya_Barril_Acuatico", bm, mat_lib, mat_out, coll,
        loc=(11.5, row_y, 0.0), outline=0.011,
        meta={"category": "hazard", "hazard_kind": "Pillars", "biomes": "Aquatic,Beach"}
    ))

    # 7. Prop_Aqua_07_Tronco_Caiman_Obstaculo (Cartoon Mossy Log / Sleepy Amazonian Caiman Hazard)
    bm = bmesh.new()
    # Chunky segmented olive-green caiman torso & broad snout facing -Y (+Z in Unity)
    add_box(bm, (1.15, 2.35, 0.62), (0.0, 0.15, 0.36), MAT_CAIMAN_OLIVE, bevel=0.14)
    add_box(bm, (0.92, 1.35, 0.42), (0.0, -1.55, 0.28), MAT_CAIMAN_OLIVE, bevel=0.12)
    # Pale cream underbelly + toothy cartoon grin
    add_box(bm, (0.84, 1.25, 0.14), (0.0, -1.52, 0.12), MAT_SILLETA_CREAM, bevel=0.04)
    for tx in (-0.34, -0.18, 0.18, 0.34):
        for ty in (-1.95, -1.55, -1.15):
            add_cyl(bm, 0.055, 0.01, 0.14, (tx, ty, 0.16), MAT_PURE_WHITE, segs=8)
    # Raised frog-like cartoon eye turrets with glowing golden reptile eyes
    for sx in (-1, 1):
        add_sphere(bm, (0.24, 0.26, 0.24), (sx * 0.34, -0.82, 0.72), MAT_CAIMAN_OLIVE, segs=14, rings=10)
        add_sphere(bm, (0.15, 0.15, 0.16), (sx * 0.38, -0.92, 0.75), MAT_GUAYACAN_GOLD, segs=12, rings=8)
        add_box(bm, (0.04, 0.08, 0.18), (sx * 0.42, -1.02, 0.75), MAT_MATTE_CHARCOAL, bevel=0.01)
    # Curving armored tail + dorsal osteoderm scute spikes
    add_spline_tube(bm, [
        (0.0, 1.25, 0.34), (0.22, 2.15, 0.28), (-0.15, 3.05, 0.20)
    ], [0.46, 0.30, 0.10], MAT_CAIMAN_OLIVE, samples_per_seg=3, sides=12)
    for sc_i in range(7):
        sy = -0.55 + sc_i * 0.46
        add_box(bm, (0.26, 0.28, 0.24), (0.0, sy, 0.72 - sc_i * 0.04), MAT_YIPAO_GREEN, taper_top=0.25, bevel=0.03)
    # splayed stubby webbed feet
    for sx in (-1, 1):
        for fy in (-0.55, 0.85):
            add_box(bm, (0.38, 0.42, 0.18), (sx * 0.70, fy, 0.14), MAT_CAIMAN_OLIVE, rot_deg=(0, 0, sx * -20), bevel=0.04)
    props.append(spawn_prop(
        "Prop_Aqua_07_Tronco_Caiman_Obstaculo", bm, mat_lib, mat_out, coll,
        loc=(15.0, row_y, 0.0), outline=0.011,
        meta={"category": "hazard", "hazard_kind": "Pillars", "biomes": "Aquatic,Jungle"}
    ))

    # 8. Prop_Aqua_08_Manglar_Raices_Agua (Colombian Mangrove Tree on Arching Aerial Prop-Roots)
    bm = bmesh.new()
    # 7 Arching stilt prop-roots lifting the trunk 1.8m clear of the river/lagoon surface
    for r_i in range(7):
        ang = math.radians(r_i * (360.0 / 7.0) + 12.0)
        ca, sa = math.cos(ang), math.sin(ang)
        add_spline_tube(bm, [
            (ca * 0.22, sa * 0.22, 2.05),
            (ca * 1.15, sa * 1.15, 1.45),
            (ca * 1.85, sa * 1.85, 0.06),
        ], [0.18, 0.14, 0.10], MAT_BARK_CEIBA, samples_per_seg=4, sides=10)
    # Central gnarled trunk + 3 spreading canopy branches
    add_spline_tube(bm, [
        (0.0, 0.0, 1.75), (0.10, -0.08, 3.15), (-0.08, 0.06, 4.45)
    ], [0.42, 0.34, 0.24], MAT_BARK_CEIBA, samples_per_seg=3, sides=12)
    foliage_blobs = [
        (0.0, 0.0, 4.95, (2.25, 2.05, 1.15), MAT_YIPAO_GREEN),
        (-1.35, -0.65, 4.35, (1.55, 1.45, 0.92), MAT_PLANTAIN_GREEN),
        (1.40, 0.55, 4.45, (1.60, 1.45, 0.95), MAT_MOSS_ANDES),
        (0.20, -1.25, 4.55, (1.35, 1.25, 0.85), MAT_YIPAO_GREEN),
    ]
    for fx, fy, fz, fsc, fmat in foliage_blobs:
        add_spline_tube(bm, [(0.0, 0.0, 3.65), (fx * 0.85, fy * 0.85, fz - 0.20)],
                        [0.20, 0.11], MAT_BARK_CEIBA, samples_per_seg=2, sides=8)
        add_sphere(bm, fsc, (fx, fy, fz), fmat, segs=16, rings=10)
    props.append(spawn_prop(
        "Prop_Aqua_08_Manglar_Raices_Agua", bm, mat_lib, mat_out, coll,
        loc=(19.2, row_y, 0.0), outline=0.012,
        meta={"category": "tree", "biomes": "Aquatic,Beach,Jungle"}
    ))

    return props


# ==============================================================================
# COLLECTION 6: 06_Monumentos_Y_Biomas_Extra (8 Regional Colombian Landmarks)
# ==============================================================================
def build_extra_biome_landmarks(mat_lib, mat_out):
    coll = get_or_create_collection("06_Monumentos_Y_Biomas_Extra")
    props = []
    row_y = 43.0

    # 1. Prop_Canyon_01_Observatorio_Tatacoa (Tatacoa Desert Astronomical Dome & Radio Dish)
    bm = bmesh.new()
    add_cyl(bm, 2.35, 2.15, 0.45, (0.0, 0.0, 0.22), MAT_TATACOA_SAND, segs=20)
    add_cyl(bm, 1.85, 1.85, 2.55, (0.0, 0.0, 1.70), MAT_PURE_WHITE, segs=20)
    add_cyl(bm, 1.92, 1.92, 0.35, (0.0, 0.0, 2.85), MAT_TERRACOTTA_ROOF, segs=20)
    # Hemispherical observatory dome + telescope slit shutter & glowing cyan lens
    add_sphere(bm, (1.82, 1.82, 1.75), (0.0, 0.0, 3.05), MAT_PURE_WHITE, segs=20, rings=12)
    add_box(bm, (0.58, 1.65, 1.55), (0.0, -0.55, 3.65), MAT_MATTE_CHARCOAL, rot_deg=(18, 0, 0), bevel=0.04)
    add_cyl(bm, 0.26, 0.28, 0.85, (0.0, -1.05, 3.85), MAT_CHROME, segs=14, rot_deg=(55, 0, 0))
    add_sphere(bm, (0.23, 0.12, 0.23), (0.0, -1.38, 4.08), MAT_NITRO_BLUE, segs=12, rings=8)
    # Entry airlock + side red-white telemetry antenna mast
    add_box(bm, (1.15, 0.85, 1.75), (0.0, -1.95, 1.30), MAT_TERRACOTTA_ROOF, bevel=0.04)
    add_box(bm, (0.78, 0.15, 1.42), (0.0, -2.35, 1.15), MAT_MATTE_CHARCOAL, bevel=0.02)
    for seg_i in range(5):
        m_ant = MAT_SANTAFE_RED if (seg_i % 2 == 0) else MAT_PURE_WHITE
        add_cyl(bm, 0.08, 0.07, 0.85, (2.05, 0.45, 0.85 + seg_i * 0.82), m_ant, segs=10)
    add_sphere(bm, (0.55, 0.20, 0.55), (2.05, 0.25, 4.35), MAT_CHROME, segs=14, rings=8)
    props.append(spawn_prop(
        "Prop_Canyon_01_Observatorio_Tatacoa", bm, mat_lib, mat_out, coll,
        loc=(-15.5, row_y, 0.0), outline=0.013,
        meta={"category": "landmark", "biomes": "Canyon"}
    ))

    # 2. Prop_Canyon_02_Fosil_Costillas_Leyva (Villa de Leyva Giant Kronosaurus Fossil Rib Monument)
    bm = bmesh.new()
    # Excavated desert limestone crater slab
    add_box(bm, (4.80, 5.40, 0.36), (0.0, 0.0, 0.18), MAT_TATACOA_SAND, bevel=0.08)
    # Central fossilized spine vertebrae ridge
    for v_i in range(7):
        vy = -2.10 + v_i * 0.70
        vz = 0.42 + math.sin((v_i / 6.0) * math.pi) * 0.25
        add_cyl(bm, 0.26, 0.24, 0.52, (0.0, vy, vz), MAT_FOSSIL_BONE, segs=12, rot_deg=(90, 0, 0))
        add_box(bm, (0.16, 0.34, 0.48), (0.0, vy, vz + 0.32), MAT_FOSSIL_BONE, taper_top=0.35, bevel=0.03)
    # 5 Pairs of towering curved prehistoric rib bones
    for r_i in range(5):
        ry = -1.35 + r_i * 0.72
        rh = 2.05 + math.sin((r_i / 4.0) * math.pi) * 0.75
        rw = 1.65 + math.sin((r_i / 4.0) * math.pi) * 0.45
        for sx in (-1, 1):
            add_spline_tube(bm, [
                (sx * 0.20, ry, 0.52),
                (sx * rw, ry, rh * 0.58),
                (sx * (rw * 0.62), ry, rh),
            ], [0.18, 0.15, 0.07], MAT_FOSSIL_BONE, samples_per_seg=4, sides=10)
    # Elongated marine reptile Kronosaurus skull jaws at front (-Y)
    add_box(bm, (1.15, 1.85, 0.55), (0.0, -2.75, 0.85), MAT_FOSSIL_BONE, taper_top=0.55, rot_deg=(12, 0, 0), bevel=0.06)
    for tx in (-0.38, 0.38):
        for ty in (-3.45, -3.05, -2.65):
            add_cyl(bm, 0.07, 0.01, 0.26, (tx, ty, 0.56), MAT_PURE_WHITE, segs=8)
    props.append(spawn_prop(
        "Prop_Canyon_02_Fosil_Costillas_Leyva", bm, mat_lib, mat_out, coll,
        loc=(-10.2, row_y, 0.0), outline=0.012,
        meta={"category": "landmark", "biomes": "Canyon"}
    ))

    # 3. Prop_Beach_01_Garita_Muralla_Cartagena (Cartagena Fortress Wall Bastion & Watchtower Garita)
    bm = bmesh.new()
    # Battered coral-stone colonial fortress wall bastion + crenellated parapet merlons
    add_box(bm, (4.40, 2.85, 3.60), (0.0, 0.0, 1.80), MAT_STONE_MEGALITH, taper_top=0.86, bevel=0.06)
    add_box(bm, (4.05, 2.55, 0.28), (0.0, 0.0, 3.68), MAT_CORAL_CARTAGENA, bevel=0.03)
    for mx in (-1.55, -0.52, 0.52, 1.55):
        add_box(bm, (0.62, 0.45, 0.65), (mx, -1.05, 4.10), MAT_STONE_MEGALITH, bevel=0.03)
    # Cantilevered cylindrical colonial sentry box ("Garita de las Murallas") on front corner
    gx, gy = -1.85, -1.25
    add_cyl(bm, 0.22, 0.78, 0.95, (gx, gy, 3.15), MAT_CORAL_CARTAGENA, segs=16)
    add_cyl(bm, 0.78, 0.78, 1.65, (gx, gy, 4.42), MAT_PURE_WHITE, segs=16)
    for slit_ang in (-45, 0, 45):
        rad_a = math.radians(slit_ang - 90)
        add_box(bm, (0.18, 0.22, 0.68), (gx + math.cos(rad_a) * 0.74, gy + math.sin(rad_a) * 0.74, 4.48),
                MAT_MATTE_CHARCOAL, rot_deg=(0, 0, slit_ang), bevel=0.01)
    add_sphere(bm, (0.82, 0.82, 0.72), (gx, gy, 5.28), MAT_TERRACOTTA_ROOF, segs=16, rings=10)
    add_sphere(bm, (0.16, 0.16, 0.24), (gx, gy, 6.02), MAT_GOLD_BRASS, segs=10, rings=8)
    props.append(spawn_prop(
        "Prop_Beach_01_Garita_Muralla_Cartagena", bm, mat_lib, mat_out, coll,
        loc=(-4.8, row_y, 0.0), outline=0.013,
        meta={"category": "architecture", "biomes": "Beach"}
    ))

    # 4. Prop_Beach_02_Faro_CaboDeLaVela (La Guajira Striped Coastal Lighthouse Beacon)
    bm = bmesh.new()
    # Octagonal rocky sandstone pedestal
    add_cyl(bm, 1.95, 1.65, 1.10, (0.0, 0.0, 0.55), MAT_TATACOA_SAND, segs=12)
    # 5 Alternating Red & White tapered lighthouse drums
    for band_i in range(5):
        r0 = 1.32 - band_i * 0.11
        r1 = 1.21 - band_i * 0.11
        bz = 1.10 + band_i * 1.15 + 0.575
        bmat = MAT_SANTAFE_RED if (band_i % 2 == 0) else MAT_PURE_WHITE
        add_cyl(bm, r0, r1, 1.16, (0.0, 0.0, bz), bmat, segs=18)
    # Gallery observation balcony + glowing golden lantern house + red dome roof
    add_cyl(bm, 1.18, 1.18, 0.22, (0.0, 0.0, 6.92), MAT_MATTE_CHARCOAL, segs=18)
    add_cyl(bm, 0.74, 0.74, 1.10, (0.0, 0.0, 7.55), MAT_HEADLIGHT, segs=16)
    for bar_i in range(6):
        ba = math.radians(bar_i * 60.0)
        add_cyl(bm, 0.045, 0.045, 1.12, (math.cos(ba) * 0.75, math.sin(ba) * 0.75, 7.55), MAT_MATTE_CHARCOAL, segs=8)
    add_cyl(bm, 0.92, 0.08, 0.85, (0.0, 0.0, 8.50), MAT_SANTAFE_RED, segs=16)
    props.append(spawn_prop(
        "Prop_Beach_02_Faro_CaboDeLaVela", bm, mat_lib, mat_out, coll,
        loc=(0.5, row_y, 0.0), outline=0.013,
        meta={"category": "landmark", "biomes": "Beach,Canyon"}
    ))

    # 5. Prop_City_01_Torre_Metrocable_Pilon (Medellín / Bogotá Cable-Car Steel Support Pylon)
    bm = bmesh.new()
    # Reinforced concrete base block with hazard stripes
    add_box(bm, (2.25, 2.25, 0.85), (0.0, 0.0, 0.42), MAT_STONE_MEGALITH, taper_top=0.85, bevel=0.04)
    add_box(bm, (2.30, 2.30, 0.22), (0.0, 0.0, 0.22), MAT_HAZARD_STRIPE, bevel=0.02)
    # Tapered tubular steel pylon mast + maintenance ladder
    add_cyl(bm, 0.56, 0.34, 6.80, (0.0, 0.0, 4.20), MAT_MILLOS_BLUE, segs=16)
    add_cyl(bm, 0.48, 0.46, 0.35, (0.0, 0.0, 3.80), MAT_CHIVA_YELLOW, segs=16)
    # Wide T-crosshead beam with 4 yellow cable-sheave wheel assemblies
    add_box(bm, (5.20, 0.48, 0.44), (0.0, 0.0, 7.55), MAT_TIN_ROOF, bevel=0.04)
    for sx in (-1, 1):
        add_box(bm, (0.18, 0.32, 1.45), (sx * 1.45, 0.0, 6.85), MAT_MILLOS_BLUE, rot_deg=(0, sx * -42, 0), bevel=0.02)
        for wx in (-0.42, 0.42):
            add_cyl(bm, 0.34, 0.34, 0.14, (sx * 2.25 + wx, 0.0, 7.55), MAT_CHIVA_YELLOW, segs=14, rot_deg=(0, 90, 0))
    add_sphere(bm, (0.20, 0.20, 0.24), (0.0, 0.0, 7.95), MAT_TAILLIGHT, segs=12, rings=8)
    props.append(spawn_prop(
        "Prop_City_01_Torre_Metrocable_Pilon", bm, mat_lib, mat_out, coll,
        loc=(5.5, row_y, 0.0), outline=0.012,
        meta={"category": "architecture", "biomes": "NeonCity,Jungle"}
    ))

    # 6. Prop_City_02_Cruz_Sal_Zipaquira (Zipaquirá Salt Cathedral Glowing Violet Halite Cross Pillar)
    bm = bmesh.new()
    # Dark carved halite rock pedestal with crystal clusters
    add_cyl(bm, 1.75, 1.35, 0.95, (0.0, 0.0, 0.47), MAT_BASALT_DARK, segs=10)
    for cr_i in range(6):
        ca = math.radians(cr_i * 60.0 + 15.0)
        add_faceted_gem(bm, (0.36, 0.36, 0.72), (math.cos(ca) * 1.15, math.sin(ca) * 1.15, 0.95),
                        MAT_HALITE_VIOLET, sides=6, rot_deg=(18 * math.sin(ca), -18 * math.cos(ca), 0))
    # Monumental backlit violet/cyan crystalline Latin cross
    add_box(bm, (0.92, 0.78, 5.80), (0.0, 0.0, 3.65), MAT_HALITE_VIOLET, bevel=0.08)
    add_box(bm, (3.45, 0.74, 0.88), (0.0, 0.0, 4.85), MAT_HALITE_VIOLET, bevel=0.08)
    # Inner glowing cyan salt-vein core
    add_box(bm, (0.34, 0.84, 5.10), (0.0, 0.0, 3.65), MAT_GLACIER_ICE, bevel=0.04)
    add_box(bm, (2.85, 0.80, 0.32), (0.0, 0.0, 4.85), MAT_GLACIER_ICE, bevel=0.04)
    props.append(spawn_prop(
        "Prop_City_02_Cruz_Sal_Zipaquira", bm, mat_lib, mat_out, coll,
        loc=(10.2, row_y, 0.0), outline=0.012,
        meta={"category": "landmark", "biomes": "NeonCity,Snow,Canyon"}
    ))

    # 7. Prop_Snow_01_Torre_Santuario_Lajas (Las Lajas Neo-Gothic Spire Buttress Turret)
    bm = bmesh.new()
    # Grey-and-white ashlar Gothic stone tower + pointed arch niches + golden rose window
    add_box(bm, (2.65, 2.65, 1.25), (0.0, 0.0, 0.62), MAT_STONE_MEGALITH, bevel=0.04)
    add_box(bm, (2.20, 2.20, 4.10), (0.0, 0.0, 3.25), MAT_PURE_WHITE, bevel=0.05)
    # 4 Corner Gothic buttress piers + pinnacles
    for bx in (-1.08, 1.08):
        for by in (-1.08, 1.08):
            add_box(bm, (0.42, 0.42, 4.65), (bx, by, 3.45), MAT_STONE_MEGALITH, bevel=0.03)
            add_cyl(bm, 0.24, 0.02, 1.25, (bx, by, 6.38), MAT_PURE_WHITE, segs=6)
    # Pointed Gothic portal & glowing stained-glass rose window
    add_colonial_arch_opening(bm, (0.0, -1.04, 1.25), 0.96, 1.45, 0.48, 0.22, MAT_STONE_MEGALITH)
    add_cyl(bm, 0.56, 0.56, 0.18, (0.0, -1.08, 4.15), MAT_GOLD_BRASS, segs=16, rot_deg=(90, 0, 0))
    add_cyl(bm, 0.42, 0.42, 0.22, (0.0, -1.10, 4.15), MAT_EMERALD_GLOW, segs=16, rot_deg=(90, 0, 0))
    # Soaring central octagonal Neo-Gothic spire + golden finial cross
    add_cyl(bm, 1.25, 0.06, 3.15, (0.0, 0.0, 6.85), MAT_STONE_MEGALITH, segs=8)
    add_box(bm, (0.12, 0.12, 0.72), (0.0, 0.0, 8.65), MAT_GOLD_BRASS, bevel=0.02)
    add_box(bm, (0.46, 0.12, 0.12), (0.0, 0.0, 8.78), MAT_GOLD_BRASS, bevel=0.02)
    props.append(spawn_prop(
        "Prop_Snow_01_Torre_Santuario_Lajas", bm, mat_lib, mat_out, coll,
        loc=(15.0, row_y, 0.0), outline=0.013,
        meta={"category": "landmark", "biomes": "Snow,Jungle"}
    ))

    # 8. Prop_Snow_02_Roca_Nevada_Volcan (Nevado del Ruiz Cel-Shaded Snow-Capped Basalt Boulder)
    bm = bmesh.new()
    # Angular dark volcanic basalt crags
    add_faceted_gem(bm, (1.85, 1.75, 1.25), (0.0, 0.0, 1.15), MAT_BASALT_DARK, sides=7)
    add_faceted_gem(bm, (1.25, 1.15, 0.90), (-1.15, -0.45, 0.82), MAT_BASALT_DARK, sides=6, rot_deg=(8, -14, 20))
    add_faceted_gem(bm, (1.05, 0.95, 0.75), (1.10, 0.35, 0.68), MAT_STONE_MEGALITH, sides=6, rot_deg=(-10, 12, -15))
    # Thick pillowy cel-shaded Andean snowdrift caps + glacier ice crystal accent
    add_sphere(bm, (1.65, 1.55, 0.72), (0.0, 0.0, 2.05), MAT_PURE_WHITE, segs=16, rings=10)
    add_sphere(bm, (1.08, 0.98, 0.48), (-1.10, -0.45, 1.48), MAT_PURE_WHITE, segs=14, rings=8)
    add_faceted_gem(bm, (0.38, 0.38, 0.65), (0.85, -0.55, 1.35), MAT_GLACIER_ICE, sides=6, rot_deg=(16, 18, 0))
    props.append(spawn_prop(
        "Prop_Snow_02_Roca_Nevada_Volcan", bm, mat_lib, mat_out, coll,
        loc=(19.8, row_y, 0.0), outline=0.012,
        meta={"category": "rock", "biomes": "Snow"}
    ))

    return props


# ==============================================================================
# EXPORT TO UNITY RESOURCES + BLENDER EXPORTS ARCHIVE + MANIFEST
# ==============================================================================
def export_all_props_fbx(all_props, mat_lib):
    unity_props_dir = f"{PROJECT_DIR}/Assets/Resources/Vehicles/Colombia/Props"
    blender_exp_dir = f"{BLENDER_DIR}/Exports/Props_Mapas_Colombia_Procedural_Kit"
    os.makedirs(unity_props_dir, exist_ok=True)
    os.makedirs(blender_exp_dir, exist_ok=True)

    manifest = {
        "kit_name": "Props_Mapas_Colombia_Procedural_Kit",
        "unity_resources_prefix": "Vehicles/Colombia/Props/",
        "visual_style": "3-Band Stepped Cel-Shading + ToonInkBorder Inverted-Hull Solidify Outline",
        "coordinate_convention": "Single-mesh, grounded at Y=0 in Unity (Z=0 in Blender), front=+Z in Unity (-Y in Blender)",
        "props": [],
    }

    set_cel_materials_export_pbr_mode(mat_lib, use_pbr=True)
    try:
        for obj in all_props:
            orig_loc = obj.location.copy()
            orig_rot = obj.rotation_euler.copy()
            obj.location = (0.0, 0.0, 0.0)
            obj.rotation_euler = (0.0, 0.0, 0.0)
            bpy.context.view_layer.update()

            bpy.ops.object.select_all(action='DESELECT')
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj

            out_bexp = f"{blender_exp_dir}/{obj.name}.fbx"
            out_unity = f"{unity_props_dir}/{obj.name}.fbx"

            bpy.ops.export_scene.fbx(
                filepath=out_bexp,
                use_selection=True,
                object_types={'MESH'},
                use_mesh_modifiers=True,
                mesh_smooth_type='FACE',
                apply_unit_scale=True,
                apply_scale_options='FBX_SCALE_ALL',
                bake_space_transform=True,
                axis_forward='-Z',
                axis_up='Y',
                add_leaf_bones=False,
                path_mode='STRIP',
                embed_textures=False,
                use_custom_props=True,
            )
            shutil.copyfile(out_bexp, out_unity)

            dims = tuple(round(float(d), 3) for d in obj.dimensions)
            poly_cnt = len(obj.data.polygons)
            manifest["props"].append({
                "name": obj.name,
                "resources_path": f"Vehicles/Colombia/Props/{obj.name}",
                "category": obj.get("category", "prop"),
                "hazard_kind": obj.get("hazard_kind", ""),
                "biomes": obj.get("biomes", "All"),
                "dimensions_blender_xyz_m": dims,
                "base_polygons": poly_cnt,
            })

            obj.location = orig_loc
            obj.rotation_euler = orig_rot
            bpy.context.view_layer.update()
            print(f"  [FBX] {obj.name:38s} | dims={dims} | polys={poly_cnt}")
    finally:
        set_cel_materials_export_pbr_mode(mat_lib, use_pbr=False)

    manifest_path = f"{blender_exp_dir}/props_colombia_procedural_manifest.json"
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
    print(f">>> Saved manifest: {manifest_path}")


# ==============================================================================
# EEVEE CEL-SHADING SHOWCASE CAMERAS & RENDERS
# ==============================================================================
def _look_at_camera(name, cam_loc, target_loc, lens=35.0, coll=None):
    cam_data = bpy.data.cameras.new(name)
    cam_data.lens = lens
    cam_data.clip_end = 250.0
    cam_obj = bpy.data.objects.new(name, cam_data)
    (coll or bpy.context.scene.collection).objects.link(cam_obj)
    cam_obj.location = Vector(cam_loc)
    direction = Vector(target_loc) - Vector(cam_loc)
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    return cam_obj


def render_showcase_sheets():
    render_dir = f"{BLENDER_DIR}/Renders"
    os.makedirs(render_dir, exist_ok=True)
    scene = bpy.context.scene
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 1080
    scene.render.image_settings.file_format = 'PNG'

    # Expand showroom blueprint floor to comfortably frame all 6 rows
    floor = bpy.data.objects.get("Garage_Showroom_Floor")
    if floor:
        floor.scale = (2.6, 4.2, 1.0)
        floor.location = (1.5, 14.0, 0.0)

    stage_col = get_or_create_collection("00_Customization_Garage_Stage")
    shots = [
        ("Cam_00_Master_Showroom",    ( 1.5, -42.0, 26.5), ( 1.5, 13.5, 2.5), 24.0, "Render_Props_Colombia_00_Master_Showroom.png"),
        ("Cam_01_Arboles_Flora",      (-0.5, -33.5,  7.6), (-0.5, -14.0, 3.1), 26.0, "Render_Props_Colombia_01_Arboles_Flora.png"),
        ("Cam_02_Casas_Arquitectura", ( 0.5, -24.5,  7.5), ( 0.4,  -4.5, 2.8), 25.0, "Render_Props_Colombia_02_Casas_Arquitectura.png"),
        ("Cam_03_Cajas_Cultura",      (-1.5, -10.5,  5.2), (-1.5,   4.2, 1.4), 26.0, "Render_Props_Colombia_03_Cajas_Bultos_Cultura.png"),
        ("Cam_04_Obstaculos_MK",      (-0.5,  -7.5,  8.2), (-0.5,  16.5, 2.6), 24.0, "Render_Props_Colombia_04_Obstaculos_MarioKart.png"),
        ("Cam_05_Mapa_Acuatico",      ( 1.8,   3.0,  9.2), ( 1.8,  30.5, 2.6), 23.0, "Render_Props_Colombia_05_Mapa_Acuatico.png"),
        ("Cam_06_Monumentos_Biomas",  ( 2.2,  15.5,  9.5), ( 2.2,  43.0, 3.3), 23.0, "Render_Props_Colombia_06_Monumentos_Biomas.png"),
    ]

    # Hide other rows selectively on close-up shots so front rows never occlude behind rows!
    row_colls = {
        "Cam_01_Arboles_Flora":      ["01_Arboles_Flora_Colombia"],
        "Cam_02_Casas_Arquitectura": ["02_Casas_Arquitectura_Colombia"],
        "Cam_03_Cajas_Cultura":      ["03_Cajas_Bultos_Cultura"],
        "Cam_04_Obstaculos_MK":      ["04_Obstaculos_MarioKart_Colombia"],
        "Cam_05_Mapa_Acuatico":      ["05_Mapa_Acuatico_Colombia"],
        "Cam_06_Monumentos_Biomas":  ["06_Monumentos_Y_Biomas_Extra"],
    }
    all_prop_colls = [
        "01_Arboles_Flora_Colombia",
        "02_Casas_Arquitectura_Colombia",
        "03_Cajas_Bultos_Cultura",
        "04_Obstaculos_MarioKart_Colombia",
        "05_Mapa_Acuatico_Colombia",
        "06_Monumentos_Y_Biomas_Extra",
    ]

    first_cam = None
    for cam_name, c_loc, t_loc, lens, out_png in shots:
        cam = _look_at_camera(cam_name, c_loc, t_loc, lens=lens, coll=stage_col)
        if first_cam is None:
            first_cam = cam
        visible_set = row_colls.get(cam_name, all_prop_colls)
        for cname in all_prop_colls:
            c = bpy.data.collections.get(cname)
            if c:
                c.hide_render = (cname not in visible_set)

        scene.camera = cam
        out_path = f"{render_dir}/{out_png}"
        scene.render.filepath = out_path
        print(f">>> Rendering {out_png}...")
        bpy.ops.render.render(write_still=True)

    # Restore all collections visible for the saved .blend file!
    for cname in all_prop_colls:
        c = bpy.data.collections.get(cname)
        if c:
            c.hide_render = False
    if first_cam:
        scene.camera = first_cam


def main():
    print(">>> Building Colombian Procedural Map Props & Mario Kart Obstacles Kit...")
    mat_lib, mat_out = build_map_props_material_library()

    trees = build_trees_and_flora(mat_lib, mat_out)
    houses = build_regional_houses(mat_lib, mat_out)
    crates = build_crates_and_culture(mat_lib, mat_out)
    hazards = build_mariokart_obstacles(mat_lib, mat_out)
    aquatic = build_aquatic_map_props(mat_lib, mat_out)
    landmarks = build_extra_biome_landmarks(mat_lib, mat_out)

    all_props = trees + houses + crates + hazards + aquatic + landmarks
    print(f">>> Built {len(all_props)} Cel-Shaded Colombian Props across 6 collections.")

    print(">>> Exporting Game-Ready FBX files to Unity Resources & Blender/Exports...")
    export_all_props_fbx(all_props, mat_lib)

    blend_path = f"{BLENDER_DIR}/Props_Mapas_Colombia_Procedural_Kit.blend"
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f">>> Saved Master Blender File: {blend_path}")

    print(">>> Rendering EEVEE Cel-Shading Showcase Sheets...")
    render_showcase_sheets()

    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(">>> ALL DONE!")


if __name__ == "__main__":
    main()
