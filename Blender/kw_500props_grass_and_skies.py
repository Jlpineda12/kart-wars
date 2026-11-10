"""
Kart Wars Colombia — Universal 16-Piece Procedural 3D Grass Kit + 6 Blender 360° Equirectangular Skies
======================================================================================================
1. Builds `Kit_00_Cesped_Procedural_Unity.blend` + 16 GPU-instancing-ready 3D stylized grass FBXs:
   - Grass_01_Tuft_Emerald_Small
   - Grass_02_Tuft_Emerald_Medium
   - Grass_03_Tuft_Emerald_Dense_Clump
   - Grass_04_Tuft_Wildflowers_YellowWhite
   - Grass_05_Tuft_Wildflowers_OrchidPink
   - Grass_06_Tuft_Clover_Lush_Carpet
   - Grass_07_Strip_Verge_Breeze_3m
   - Grass_08_Tile_Meadow_Seamless_3x3m
   - Grass_09_Tile_Meadow_Flowers_4x4m
   - Grass_10_Tropical_Fern_Cluster
   - Grass_11_Jungle_Monstera_Broadleaf
   - Grass_12_Aquatic_Reeds_Cattails
   - Grass_13_Paramo_Golden_Tussock
   - Grass_14_Savanna_Tall_Windbent
   - Grass_15_Coastal_Dune_Grass
   - Grass_16_Arid_Desert_Scrub_Agave
2. Renders 6 Stylized 360° Equirectangular Skybox Panoramas (2048x1024) in Blender Cycles:
   - Sky_01_Amanecer_Andino_Dorado.png
   - Sky_02_Mediodia_Tropical_Colombia.png
   - Sky_03_Atardecer_Llanero_Caribe.png
   - Sky_04_Crepusculo_Magico_Tatacoa.png
   - Sky_05_Noche_Estrellada_Neon.png
   - Sky_06_Tormenta_Volcanica_Magma.png
"""

import json
import math
import os
import random
import sys
import bpy
import bmesh
from mathutils import Vector

BLENDER_DIR = "/Users/luiispineda/Kart Wars/Blender"
PROJECT_DIR = "/Users/luiispineda/Kart Wars"
if BLENDER_DIR not in sys.path:
    sys.path.insert(0, BLENDER_DIR)

from kart_cel_materials import set_cel_materials_export_pbr_mode, MAT_CHIVA_YELLOW, MAT_PURE_WHITE, MAT_ORCHID_PURPLE, MAT_WRAPPER_ORANGE
from kw_500props_core import (
    MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, MAT_GRASS_DARK_ROOT,
    MAT_GRASS_PARAMO_GOLD, MAT_GRASS_ARID_DRY,
    MAT_FOLIAGE_DEEP, MAT_FOLIAGE_MID, MAT_FOLIAGE_BRIGHT,
    MAT_BARK_TRUNK, MAT_STUCCO_PINK, MAT_MACARENIA_RED,
    build_master_500_material_library,
    p_box, p_cyl, p_sphere, p_tube,
    add_grass_blade, build_stylized_grass_patch,
    finalize_prop_objects, export_prop_fbx,
)

EXP_GRASS = os.path.join(BLENDER_DIR, "Exports", "Kits_10_Mapas_50Props", "00_Cesped_Procedural")
RES_GRASS = os.path.join(PROJECT_DIR, "Assets", "Resources", "Kits_10_Mapas", "00_Cesped_Procedural")
EXP_SKIES = os.path.join(BLENDER_DIR, "Exports", "Skies_Colombia")
RES_SKIES = os.path.join(PROJECT_DIR, "Assets", "Resources", "Kits_10_Mapas", "Skies")
RENDERS_DIR = os.path.join(BLENDER_DIR, "Renders")

for d in (EXP_GRASS, RES_GRASS, EXP_SKIES, RES_SKIES, RENDERS_DIR):
    os.makedirs(d, exist_ok=True)


def clear_all():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)


def build_16_grass_specs():
    specs = []

    # 01: Small compact emerald tuft (ideal for high-density scatter)
    def g01():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.42, 0.42, blade_count=11, h_range=(0.28, 0.56), w_range=(0.08, 0.14), base_mound=False, seed=101)
        return bm
    specs.append(("Grass_01_Tuft_Emerald_Small", g01))

    # 02: Medium wind-swept emerald tuft
    def g02():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.78, 0.78, blade_count=20, h_range=(0.36, 0.78), w_range=(0.10, 0.17), base_mound=True, seed=102)
        return bm
    specs.append(("Grass_02_Tuft_Emerald_Medium", g02))

    # 03: Dense hero grass clump
    def g03():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 1.15, 1.15, blade_count=34, h_range=(0.42, 0.96), w_range=(0.11, 0.20), base_mound=True, seed=103)
        return bm
    specs.append(("Grass_03_Tuft_Emerald_Dense_Clump", g03))

    # 04: Andean wildflowers (daisies & buttercups)
    def g04():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.95, 0.95, blade_count=24, h_range=(0.36, 0.78), flower_mat=MAT_PURE_WHITE, flower_count=6, seed=104)
        return bm
    specs.append(("Grass_04_Tuft_Wildflowers_YellowWhite", g04))

    # 05: Cattleya OrchidPink wildflowers
    def g05():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.98, 0.98, blade_count=24, h_range=(0.38, 0.84), flower_mat=MAT_ORCHID_PURPLE, flower_count=6, seed=105)
        return bm
    specs.append(("Grass_05_Tuft_Wildflowers_OrchidPink", g05))

    # 06: Lush clover ground-hugging carpet
    def g06():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 1.25, 1.25, blade_count=18, h_range=(0.18, 0.38), w_range=(0.12, 0.20), seed=106)
        rnd = random.Random(606)
        for k in range(14):
            a = 2 * math.pi * k / 14.0
            r = rnd.uniform(0.15, 0.85)
            cx, cy = math.cos(a) * r, math.sin(a) * r
            for lf in range(3):
                la = a + lf * 2.09
                p_sphere(bm, (0.11, 0.09, 0.025), (cx + math.cos(la) * 0.09, cy + math.sin(la) * 0.09, 0.14 + (k % 3) * 0.04), MAT_GRASS_LUSH_TIP, segs=7, rings=5)
        return bm
    specs.append(("Grass_06_Tuft_Clover_Lush_Carpet", g06))

    # 07: Track-verge ribbon strip (3.2m long x 0.9m wide — lines track borders fast!)
    def g07():
        bm = bmesh.new()
        p_box(bm, (0.85, 3.2, 0.08), (0, 0, 0.04), MAT_GRASS_EMERALD, bevel=0.03)
        rnd = random.Random(107)
        for i in range(42):
            bx = rnd.uniform(-0.34, 0.34)
            by = -1.48 + (i / 41.0) * 2.96
            bh = rnd.uniform(0.32, 0.74)
            ang = rnd.uniform(0, 2 * math.pi)
            add_grass_blade(bm, (bx, by, 0.04), bh, rnd.uniform(0.10, 0.18), (math.cos(ang) * bh * 0.4, math.sin(ang) * bh * 0.4), MAT_GRASS_LUSH_TIP if i % 2 == 0 else MAT_GRASS_EMERALD)
        return bm
    specs.append(("Grass_07_Strip_Verge_Breeze_3m", g07))

    # 08: Seamless 3x3m Meadow Tile with 2K Grass Carpet + 3D Blades
    def g08():
        bm = bmesh.new()
        p_box(bm, (3.0, 3.0, 0.10), (0, 0, 0.05), MAT_GRASS_EMERALD, bevel=0.04)
        rnd = random.Random(108)
        for i in range(52):
            bx, by = rnd.uniform(-1.32, 1.32), rnd.uniform(-1.32, 1.32)
            bh = rnd.uniform(0.30, 0.72)
            ang = rnd.uniform(0, 2 * math.pi)
            add_grass_blade(bm, (bx, by, 0.06), bh, rnd.uniform(0.11, 0.19), (math.cos(ang) * bh * 0.38, math.sin(ang) * bh * 0.38), [MAT_GRASS_DARK_ROOT, MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP][i % 3])
        return bm
    specs.append(("Grass_08_Tile_Meadow_Seamless_3x3m", g08))

    # 09: 4x4m Flowering Meadow Tile
    def g09():
        bm = bmesh.new()
        p_box(bm, (4.0, 4.0, 0.10), (0, 0, 0.05), MAT_GRASS_EMERALD, bevel=0.04)
        build_stylized_grass_patch(bm, 2.3, 2.3, blade_count=56, h_range=(0.32, 0.78), flower_mat=MAT_CHIVA_YELLOW, flower_count=10, base_mound=False, seed=109)
        return bm
    specs.append(("Grass_09_Tile_Meadow_Flowers_4x4m", g09))

    # 10: Tropical Fern Cluster (Selva / Eje Cafetero / Las Lajas)
    def g10():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.65, 0.65, blade_count=12, h_range=(0.25, 0.48), seed=110)
        for k in range(9):
            a = 2 * math.pi * k / 9.0
            ca, sa = math.cos(a), math.sin(a)
            p_tube(bm, [(0, 0, 0.08), (ca * 0.48, sa * 0.48, 0.56), (ca * 0.98, sa * 0.98, 0.42)], [0.04, 0.03, 0.015], MAT_FOLIAGE_DEEP, sides=6)
            for lf in range(4):
                t = 0.30 + lf * 0.18
                p_box(bm, (0.28 - lf * 0.04, 0.10, 0.025), (ca * t, sa * t, 0.25 + math.sin(t * 2.6) * 0.28), MAT_FOLIAGE_BRIGHT if lf % 2 == 0 else MAT_FOLIAGE_MID, rot_deg=(0, 0, math.degrees(a) + 90), bevel=0.005)
        return bm
    specs.append(("Grass_10_Tropical_Fern_Cluster", g10))

    # 11: Jungle Broadleaf Monstera & Heliconia Ground Cover
    def g11():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.85, 0.85, blade_count=16, h_range=(0.30, 0.65), mat_mid=MAT_FOLIAGE_MID, mat_tip=MAT_FOLIAGE_BRIGHT, seed=111)
        for k in range(6):
            a = 2 * math.pi * k / 6.0
            ca, sa = math.cos(a), math.sin(a)
            p_cyl(bm, 0.03, 0.025, 0.55, (ca * 0.25, sa * 0.25, 0.28), MAT_FOLIAGE_DEEP, segs=6, rot_deg=(sa * 24, -ca * 24, 0))
            p_sphere(bm, (0.32, 0.24, 0.035), (ca * 0.52, sa * 0.52, 0.56), MAT_FOLIAGE_MID if k % 2 else MAT_FOLIAGE_BRIGHT, segs=9, rings=6, rot_deg=(sa * 18, -ca * 18, math.degrees(a)))
        p_cyl(bm, 0.06, 0.02, 0.52, (0, 0, 0.72), MAT_MACARENIA_RED, segs=7)
        return bm
    specs.append(("Grass_11_Jungle_Monstera_Broadleaf", g11))

    # 12: Aquatic Reeds, Cattails (Totoras) & Wet Grass (Caño Cristales / Guatapé / Esteros)
    def g12():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.85, 0.85, blade_count=20, h_range=(0.45, 1.05), w_range=(0.07, 0.13), seed=112)
        rnd = random.Random(112)
        for k in range(7):
            a = 2 * math.pi * k / 7.0 + rnd.uniform(-0.2, 0.2)
            r = rnd.uniform(0.12, 0.45)
            rx, ry = math.cos(a) * r, math.sin(a) * r
            rh = rnd.uniform(1.05, 1.55)
            p_cyl(bm, 0.024, 0.018, rh, (rx, ry, rh * 0.5), MAT_GRASS_EMERALD, segs=6)
            p_cyl(bm, 0.058, 0.055, 0.26, (rx, ry, rh - 0.22), MAT_BARK_TRUNK, segs=8)
        return bm
    specs.append(("Grass_12_Aquatic_Reeds_Cattails", g12))

    # 13: Páramo Golden-Olive Tussock Grass (Pajonal Andino — Nevado del Ruiz)
    def g13():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.95, 0.95, blade_count=28, h_range=(0.42, 0.95), w_range=(0.08, 0.14), mat_root=MAT_FOLIAGE_DEEP, mat_mid=MAT_GRASS_PARAMO_GOLD, mat_tip=MAT_CHIVA_YELLOW, seed=113)
        return bm
    specs.append(("Grass_13_Paramo_Golden_Tussock", g13))

    # 14: Tall Wind-Bent Llanos Savanna Grass
    def g14():
        bm = bmesh.new()
        p_cyl(bm, 0.75, 0.60, 0.07, (0, 0, 0.035), MAT_GRASS_PARAMO_GOLD, segs=10, smooth=False)
        rnd = random.Random(114)
        for i in range(28):
            bx, by = rnd.uniform(-0.62, 0.62), rnd.uniform(-0.62, 0.62)
            bh = rnd.uniform(0.55, 1.22)
            # Swept uniformly toward +X/-Y trade wind!
            add_grass_blade(bm, (bx, by, 0.04), bh, rnd.uniform(0.09, 0.15), (bh * 0.52, -bh * 0.18), MAT_GRASS_LUSH_TIP if i % 2 == 0 else MAT_GRASS_PARAMO_GOLD, curve=0.45)
        return bm
    specs.append(("Grass_14_Savanna_Tall_Windbent", g14))

    # 15: Coastal Caribbean Dune Grass & Cayena Flower
    def g15():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.92, 0.92, blade_count=22, h_range=(0.35, 0.82), mat_root=MAT_GRASS_EMERALD, mat_mid=MAT_GRASS_LUSH_TIP, mat_tip=MAT_GRASS_PARAMO_GOLD, flower_mat=MAT_STUCCO_PINK, flower_count=4, seed=115)
        return bm
    specs.append(("Grass_15_Coastal_Dune_Grass", g15))

    # 16: Arid Tatacoa / Guajira Scrub & Fique Agave Rosette
    def g16():
        bm = bmesh.new()
        build_stylized_grass_patch(bm, 0.85, 0.85, blade_count=14, h_range=(0.25, 0.52), mat_root=MAT_BARK_TRUNK, mat_mid=MAT_GRASS_ARID_DRY, mat_tip=MAT_GRASS_PARAMO_GOLD, seed=116)
        for k in range(10):
            a = 2 * math.pi * k / 10.0
            add_grass_blade(bm, (math.cos(a) * 0.08, math.sin(a) * 0.08, 0.05), 0.72, 0.22, (math.cos(a) * 0.55, math.sin(a) * 0.55), MAT_FOLIAGE_MID, curve=0.15)
        return bm
    specs.append(("Grass_16_Arid_Desert_Scrub_Agave", g16))

    return specs


def build_and_export_grass_kit():
    clear_all()
    mat_lib, mat_out = build_master_500_material_library()
    coll = bpy.data.collections.get("00_Cesped_Procedural") or bpy.data.collections.new("00_Cesped_Procedural")
    if coll.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(coll)

    specs = build_16_grass_specs()
    placed = []
    set_cel_materials_export_pbr_mode(mat_lib, use_pbr=True)

    for idx, (g_name, fn) in enumerate(specs):
        bm = fn()
        root, meshes = finalize_prop_objects(g_name, bm, mat_lib, mat_out, coll, default_outline=0.016)
        export_prop_fbx(
            root, meshes,
            [os.path.join(EXP_GRASS, f"{g_name}.fbx"), os.path.join(RES_GRASS, f"{g_name}.fbx")]
        )
        col_i = idx % 4
        row_i = idx // 4
        root.location = ((col_i - 1.5) * 4.2, (row_i - 1.5) * 4.2, 0.0)
        placed.append(g_name)

    set_cel_materials_export_pbr_mode(mat_lib, use_pbr=False)

    # Showroom floor, sunlit lighting & EEVEE render
    bm_fl = bmesh.new()
    p_box(bm_fl, (26.0, 26.0, 0.2), (0, 0, -0.11), MAT_BARK_TRUNK, bevel=0.02)
    finalize_prop_objects("Showroom_Soil_Base", bm_fl, mat_lib, None, coll, default_outline=0.0)

    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_EEVEE'
    scn.view_settings.view_transform = 'Standard'
    scn.render.resolution_x = 1920
    scn.render.resolution_y = 1080

    sun_d = bpy.data.lights.new("Sun_Grass", type='SUN')
    sun_d.energy = 3.2
    sun_o = bpy.data.objects.new("Sun_Grass", sun_d)
    scn.collection.objects.link(sun_o)
    sun_o.rotation_euler = (math.radians(48), math.radians(15), math.radians(32))

    w = bpy.data.worlds.new("GrassWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.34, 0.62, 0.90, 1.0)
        bg.inputs[1].default_value = 0.85
    scn.world = w

    cam_d = bpy.data.cameras.new("Cam_Grass")
    cam_d.lens = 36
    cam_o = bpy.data.objects.new("Cam_Grass", cam_d)
    scn.collection.objects.link(cam_o)
    cam_o.location = (0.0, -14.8, 9.2)
    direction = Vector((0.0, -0.4, 0.4)) - cam_o.location
    cam_o.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    scn.camera = cam_o

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLENDER_DIR, "Kit_00_Cesped_Procedural_Unity.blend"))
    scn.render.filepath = os.path.join(RENDERS_DIR, "Kit_00_Cesped_Procedural_Showcase.png")
    bpy.ops.render.render(write_still=True)
    print(f"[OK] Exported & rendered {len(placed)} Procedural Grass FBXs!")


# ==============================================================================
# 2. BLENDER 360° EQUIRECTANGULAR SKYBOX GENERATOR (6 Stylized Colombian Skies!)
# ==============================================================================
SKY_PRESETS = [
    {
        "name": "Sky_01_Amanecer_Andino_Dorado",
        "zenith": (0.14, 0.34, 0.76),
        "mid": (0.48, 0.64, 0.92),
        "horizon": (1.00, 0.68, 0.42),
        "ground": (0.28, 0.24, 0.30),
        "sun_dir": (0.72, 0.65, 0.22),
        "sun_col": (1.00, 0.88, 0.55),
        "sun_size": 0.055,
        "cloud_lit": (1.00, 0.86, 0.68),
        "cloud_shd": (0.64, 0.52, 0.72),
        "stars": 0.0,
    },
    {
        "name": "Sky_02_Mediodia_Tropical_Colombia",
        "zenith": (0.05, 0.36, 0.86),
        "mid": (0.20, 0.64, 0.96),
        "horizon": (0.66, 0.89, 1.00),
        "ground": (0.22, 0.38, 0.32),
        "sun_dir": (0.35, 0.48, 0.80),
        "sun_col": (1.00, 0.98, 0.86),
        "sun_size": 0.045,
        "cloud_lit": (1.00, 1.00, 0.99),
        "cloud_shd": (0.66, 0.78, 0.92),
        "stars": 0.0,
    },
    {
        "name": "Sky_03_Atardecer_Llanero_Caribe",
        "zenith": (0.12, 0.14, 0.46),
        "mid": (0.68, 0.24, 0.44),
        "horizon": (1.00, 0.46, 0.14),
        "ground": (0.24, 0.12, 0.16),
        "sun_dir": (-0.76, 0.62, 0.16),
        "sun_col": (1.00, 0.74, 0.26),
        "sun_size": 0.072,
        "cloud_lit": (1.00, 0.66, 0.28),
        "cloud_shd": (0.42, 0.18, 0.36),
        "stars": 0.15,
    },
    {
        "name": "Sky_04_Crepusculo_Magico_Tatacoa",
        "zenith": (0.04, 0.05, 0.22),
        "mid": (0.28, 0.12, 0.44),
        "horizon": (0.94, 0.34, 0.38),
        "ground": (0.14, 0.08, 0.14),
        "sun_dir": (-0.65, -0.72, 0.24),
        "sun_col": (1.00, 0.84, 0.62),
        "sun_size": 0.042,
        "cloud_lit": (0.92, 0.44, 0.56),
        "cloud_shd": (0.20, 0.12, 0.34),
        "stars": 0.65,
    },
    {
        "name": "Sky_05_Noche_Estrellada_Neon",
        "zenith": (0.015, 0.025, 0.09),
        "mid": (0.04, 0.09, 0.24),
        "horizon": (0.08, 0.24, 0.42),
        "ground": (0.03, 0.05, 0.10),
        "sun_dir": (0.48, -0.62, 0.62),
        "sun_col": (0.86, 0.94, 1.00),
        "sun_size": 0.048,
        "cloud_lit": (0.24, 0.44, 0.68),
        "cloud_shd": (0.05, 0.08, 0.18),
        "stars": 1.0,
    },
    {
        "name": "Sky_06_Tormenta_Volcanica_Magma",
        "zenith": (0.09, 0.06, 0.08),
        "mid": (0.26, 0.11, 0.10),
        "horizon": (0.96, 0.30, 0.06),
        "ground": (0.36, 0.10, 0.04),
        "sun_dir": (0.55, 0.72, 0.42),
        "sun_col": (1.00, 0.42, 0.10),
        "sun_size": 0.050,
        "cloud_lit": (1.00, 0.44, 0.12),
        "cloud_shd": (0.14, 0.09, 0.10),
        "stars": 0.25,
    },
]


def render_6_blender_equirectangular_skies():
    """Renders 6 stylized 360x180 equirectangular skybox panoramas natively in Blender Cycles!"""
    clear_all()
    scn = bpy.context.scene
    scn.render.engine = 'CYCLES'
    scn.cycles.samples = 16
    scn.cycles.use_denoising = False
    scn.render.resolution_x = 2048
    scn.render.resolution_y = 1024
    scn.view_settings.view_transform = 'Standard'

    # Panoramic Equirectangular Camera at origin
    cam_d = bpy.data.cameras.new("Cam_Equirect_Sky")
    cam_d.type = 'PANO'
    if hasattr(cam_d, "panorama_type"):
        cam_d.panorama_type = 'EQUIRECTANGULAR'
    elif hasattr(cam_d.cycles, "panorama_type"):
        cam_d.cycles.panorama_type = 'EQUIRECTANGULAR'
    cam_o = bpy.data.objects.new("Cam_Equirect_Sky", cam_d)
    scn.collection.objects.link(cam_o)
    cam_o.location = (0.0, 0.0, 0.0)
    cam_o.rotation_euler = (math.radians(90), 0.0, 0.0)
    scn.camera = cam_o

    # Build a rich procedural World Shader Graph with Stylized Horizon Gradient + Cel Clouds + Sun/Moon Disc + Stars!
    world = bpy.data.worlds.new("Colombia_Procedural_Sky_World")
    world.use_nodes = True
    scn.world = world
    nt = world.node_tree

    import shutil
    for preset in SKY_PRESETS:
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputWorld")
        out.location = (1100, 0)
        bg = nt.nodes.new("ShaderNodeBackground")
        bg.location = (880, 0)
        bg.inputs["Strength"].default_value = 1.0
        nt.links.new(bg.outputs["Background"], out.inputs["Surface"])

        tc = nt.nodes.new("ShaderNodeTexCoord")
        tc.location = (-1100, 0)
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        sep.location = (-880, 120)
        nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])

        # Z in [-1, 1] -> remap to [0, 1] for vertical sky gradient
        map_z = nt.nodes.new("ShaderNodeMapRange")
        map_z.location = (-680, 180)
        map_z.inputs["From Min"].default_value = -0.35
        map_z.inputs["From Max"].default_value = 0.85
        nt.links.new(sep.outputs["Z"], map_z.inputs["Value"])

        cr_sky = nt.nodes.new("ShaderNodeValToRGB")
        cr_sky.location = (-440, 220)
        cr_sky.color_ramp.interpolation = 'EASE'
        cr_sky.color_ramp.elements[0].position = 0.0
        cr_sky.color_ramp.elements[0].color = (*preset["ground"], 1.0)
        cr_sky.color_ramp.elements[1].position = 0.30
        cr_sky.color_ramp.elements[1].color = (*preset["horizon"], 1.0)
        e_mid = cr_sky.color_ramp.elements.new(0.58)
        e_mid.color = (*preset["mid"], 1.0)
        e_zen = cr_sky.color_ramp.elements.new(0.95)
        e_zen.color = (*preset["zenith"], 1.0)
        nt.links.new(map_z.outputs["Result"], cr_sky.inputs["Fac"])

        cur_col = cr_sky.outputs["Color"]

        # Fluffy Ghibli / Mario Kart Cumulus Clouds across upper hemisphere (Z in [0.04, 0.72])
        mp_cld = nt.nodes.new("ShaderNodeMapping")
        mp_cld.location = (-860, -180)
        mp_cld.inputs["Scale"].default_value = (2.2, 2.2, 4.2)
        nt.links.new(tc.outputs["Generated"], mp_cld.inputs["Vector"])

        ns_cld = nt.nodes.new("ShaderNodeTexNoise")
        ns_cld.location = (-660, -180)
        ns_cld.inputs["Scale"].default_value = 2.4
        ns_cld.inputs["Detail"].default_value = 4.0
        ns_cld.inputs["Roughness"].default_value = 0.52
        ns_cld.inputs["Distortion"].default_value = 0.35
        nt.links.new(mp_cld.outputs["Vector"], ns_cld.inputs["Vector"])

        # Cloud band mask spanning horizon up to high sky (zero clouds underground)
        cr_cband = nt.nodes.new("ShaderNodeValToRGB")
        cr_cband.location = (-660, -400)
        cr_cband.color_ramp.interpolation = 'EASE'
        cr_cband.color_ramp.elements[0].position = 0.30
        cr_cband.color_ramp.elements[0].color = (0, 0, 0, 1)
        cr_cband.color_ramp.elements[1].position = 0.44
        cr_cband.color_ramp.elements[1].color = (1, 1, 1, 1)
        e_cb2 = cr_cband.color_ramp.elements.new(0.86)
        e_cb2.color = (0.55, 0.55, 0.55, 1)
        e_cb3 = cr_cband.color_ramp.elements.new(0.98)
        e_cb3.color = (0.0, 0.0, 0.0, 1)
        nt.links.new(map_z.outputs["Result"], cr_cband.inputs["Fac"])

        mul_c = nt.nodes.new("ShaderNodeMath")
        mul_c.location = (-420, -240)
        mul_c.operation = 'MULTIPLY'
        nt.links.new(ns_cld.outputs["Factor"], mul_c.inputs[0])
        nt.links.new(cr_cband.outputs["Color"], mul_c.inputs[1])

        # Stepped CONSTANT 3-band toon cloud shading (shadow belly -> mid puff -> bright sunlit crown)
        cr_ctoon = nt.nodes.new("ShaderNodeValToRGB")
        cr_ctoon.location = (-200, -180)
        cr_ctoon.color_ramp.interpolation = 'CONSTANT'
        cr_ctoon.color_ramp.elements[0].position = 0.0
        cr_ctoon.color_ramp.elements[0].color = (0, 0, 0, 1)
        cr_ctoon.color_ramp.elements[1].position = 0.43
        cr_ctoon.color_ramp.elements[1].color = (*preset["cloud_shd"], 1.0)
        e_cmid = cr_ctoon.color_ramp.elements.new(0.50)
        mid_cld = tuple(0.45 * a + 0.55 * b for a, b in zip(preset["cloud_shd"], preset["cloud_lit"]))
        e_cmid.color = (*mid_cld, 1.0)
        e_clit = cr_ctoon.color_ramp.elements.new(0.57)
        e_clit.color = (*preset["cloud_lit"], 1.0)
        nt.links.new(mul_c.outputs["Value"], cr_ctoon.inputs["Fac"])

        gt_cmask = nt.nodes.new("ShaderNodeMath")
        gt_cmask.location = (-200, -380)
        gt_cmask.operation = 'GREATER_THAN'
        gt_cmask.inputs[1].default_value = 0.43
        nt.links.new(mul_c.outputs["Value"], gt_cmask.inputs[0])

        # Starfield / Volcanic Embers ONLY above horizon (Z > 0.03) and behind clouds!
        if preset["stars"] > 0.05:
            vor_st = nt.nodes.new("ShaderNodeTexVoronoi")
            vor_st.location = (-420, -560)
            vor_st.inputs["Scale"].default_value = 110.0
            nt.links.new(tc.outputs["Generated"], vor_st.inputs["Vector"])

            lt_st = nt.nodes.new("ShaderNodeMath")
            lt_st.location = (-200, -560)
            lt_st.operation = 'LESS_THAN'
            lt_st.inputs[1].default_value = 0.055 * preset["stars"]
            nt.links.new(vor_st.outputs["Distance"], lt_st.inputs[0])

            abv_h = nt.nodes.new("ShaderNodeMath")
            abv_h.location = (-200, -720)
            abv_h.operation = 'GREATER_THAN'
            abv_h.inputs[1].default_value = 0.04
            nt.links.new(sep.outputs["Z"], abv_h.inputs[0])

            st_ok = nt.nodes.new("ShaderNodeMath")
            st_ok.location = (-20, -620)
            st_ok.operation = 'MULTIPLY'
            nt.links.new(lt_st.outputs["Value"], st_ok.inputs[0])
            nt.links.new(abv_h.outputs["Value"], st_ok.inputs[1])

            mix_st = nt.nodes.new("ShaderNodeMix")
            mix_st.location = (-40, 120)
            mix_st.data_type = 'RGBA'
            mix_st.blend_type = 'ADD'
            nt.links.new(st_ok.outputs["Value"], mix_st.inputs[0])
            nt.links.new(cur_col, mix_st.inputs[6])
            mix_st.inputs[7].default_value = (*preset["sun_col"], 1.0)
            cur_col = mix_st.outputs[2]

        mix_cld = nt.nodes.new("ShaderNodeMix")
        mix_cld.location = (180, 120)
        mix_cld.data_type = 'RGBA'
        nt.links.new(gt_cmask.outputs["Value"], mix_cld.inputs[0])
        nt.links.new(cur_col, mix_cld.inputs[6])
        nt.links.new(cr_ctoon.outputs["Color"], mix_cld.inputs[7])
        cur_col = mix_cld.outputs[2]

        # Crisp Proportional Anime/Mario Kart Sun / Moon Disc (~5° core + ~16° soft atmospheric halo)
        svec = Vector(preset["sun_dir"]).normalized()
        dot_n = nt.nodes.new("ShaderNodeVectorMath")
        dot_n.location = (-420, 460)
        dot_n.operation = 'DOT_PRODUCT'
        nt.links.new(tc.outputs["Generated"], dot_n.inputs[0])
        dot_n.inputs[1].default_value = (svec.x, svec.y, svec.z)

        # Halo glow
        cr_halo = nt.nodes.new("ShaderNodeValToRGB")
        cr_halo.location = (-160, 420)
        cr_halo.color_ramp.interpolation = 'EASE'
        cr_halo.color_ramp.elements[0].position = 0.945
        cr_halo.color_ramp.elements[0].color = (0, 0, 0, 1)
        cr_halo.color_ramp.elements[1].position = 0.9985
        halo_c = tuple(c * 0.45 for c in preset["sun_col"])
        cr_halo.color_ramp.elements[1].color = (*halo_c, 1.0)
        nt.links.new(dot_n.outputs["Value"], cr_halo.inputs["Fac"])

        # Crisp Cel Sun/Moon Core Disc (cos(3.2 deg) = 0.9984)
        cr_sun = nt.nodes.new("ShaderNodeValToRGB")
        cr_sun.location = (-160, 640)
        cr_sun.color_ramp.interpolation = 'CONSTANT'
        cr_sun.color_ramp.elements[0].position = 0.0
        cr_sun.color_ramp.elements[0].color = (0, 0, 0, 1)
        cr_sun.color_ramp.elements[1].position = 0.9982 - preset["sun_size"] * 0.018
        cr_sun.color_ramp.elements[1].color = (*preset["sun_col"], 1.0)
        nt.links.new(dot_n.outputs["Value"], cr_sun.inputs["Fac"])

        mix_halo = nt.nodes.new("ShaderNodeMix")
        mix_halo.location = (440, 100)
        mix_halo.data_type = 'RGBA'
        mix_halo.blend_type = 'ADD'
        mix_halo.inputs[0].default_value = 1.0
        nt.links.new(cur_col, mix_halo.inputs[6])
        nt.links.new(cr_halo.outputs["Color"], mix_halo.inputs[7])

        mix_sun = nt.nodes.new("ShaderNodeMix")
        mix_sun.location = (660, 100)
        mix_sun.data_type = 'RGBA'
        mix_sun.blend_type = 'ADD'
        mix_sun.inputs[0].default_value = 1.0
        nt.links.new(mix_halo.outputs[2], mix_sun.inputs[6])
        nt.links.new(cr_sun.outputs["Color"], mix_sun.inputs[7])

        nt.links.new(mix_sun.outputs[2], bg.inputs["Color"])

        p_exp = os.path.join(EXP_SKIES, f"{preset['name']}.png")
        p_res = os.path.join(RES_SKIES, f"{preset['name']}.png")
        scn.render.filepath = p_exp
        bpy.ops.render.render(write_still=True)
        shutil.copy2(p_exp, p_res)
        print(f"  [OK] Rendered 360° Skybox: {preset['name']}.png")

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLENDER_DIR, "Skies_Colombia_360_Equirectangular.blend"))


if __name__ == "__main__":
    build_and_export_grass_kit()
    render_6_blender_equirectangular_skies()
    print("=== GRASS KIT (16 FBXs) + 6 BLENDER 360° SKYBOXES COMPLETED ===")
