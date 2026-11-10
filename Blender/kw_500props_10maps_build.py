"""
Kart Wars Colombia — Master Generator for 10 Map Kits x 50 Props = 500 Props!
=============================================================================
Builds 10 complete 50-prop regional Colombian kits (500 game-ready Cel-Toon + Outlined FBXs),
saves 10 organized `.blend` kit files, exports all 500 `.fbx` files to both
`Blender/Exports/Kits_10_Mapas_50Props/<MapFolder>/` and
`Assets/Resources/Kits_10_Mapas/<MapFolder>/`, writes `manifest_500_props_10_mapas.json`,
and renders 10 high-res 1920x1080 EEVEE showcase contact sheets!

Standardized 50-Slot Schema per Map (Slots P01..P50) for Procedural Track Assembly in Unity:
  - P01      : Hero Monumental Landmark (Infield / Vista Anchor)
  - P02..P03 : 2 Over-Track Racing Arches (25m wide clear span x 10.5m high -> 0 kart obstruction!)
  - P04..P11 : 8 Regional Buildings, Houses, Temples, Stilt Palafitos & Market Kiosks
  - P12..P18 : 7 Regional Trees, Palms, Cacti, Guadua, Mangroves & Giant Flora
  - P19..P25 : 7 Biome-Tailored 3D Procedural Grass Tufts, Wildflowers, Verge Strips & Meadow Tiles
  - P26..P32 : 7 Iconic Colombian Wildlife & Animal Track Obstacles
  - P33..P40 : 8 Interactive Elemental Props (Drivable Shallow Water, Deep Water, Waterfalls, Geysers,
               Fire Rings, Flamethrower Totems, Braziers, Molten Lava Rivers, Magma Geysers/Bridges)
  - P41..P46 : 6 Dynamic Mario Kart Obstacles & Turbo Jump Ramps (Thwomp, Pendulum, Sweeper, Cannon,
               Boulder/Minecart/Carnivorous Plant, Themed Turbo Jump Ramp)
  - P47..P50 : 4 Cultural Props (Regional Vehicle/Boat, Destructible Stack, Glowing Lantern, Track Barrier)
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

from kart_cel_materials import set_cel_materials_export_pbr_mode
from kw_500props_core import (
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
    MAT_TERRACOTTA_ROOF, MAT_STUCCO_WARM, MAT_STUCCO_YELLOW, MAT_STUCCO_TEAL,
    MAT_STUCCO_PINK, MAT_LADRILLO_BRICK, MAT_CORAL_STONE, MAT_GRANITE_PENOL,
    MAT_BASALT_VOLCANIC, MAT_TATACOA_RED, MAT_TATACOA_GREY, MAT_HALITE_PURPLE,
    MAT_SAND_CARIBE, MAT_SNOW_ANDES, MAT_GLACIER_ICE,
    MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, MAT_GRASS_DARK_ROOT,
    MAT_GRASS_PARAMO_GOLD, MAT_GRASS_ARID_DRY,
    MAT_FOLIAGE_DEEP, MAT_FOLIAGE_MID, MAT_FOLIAGE_BRIGHT,
    MAT_GUADUA_GREEN, MAT_FRAILEJON_VELVET, MAT_MACARENIA_RED,
    MAT_BARK_TRUNK, MAT_PALM_TRUNK,
    MAT_WATER_SHALLOW, MAT_WATER_DEEP, MAT_WATER_FOAM, MAT_RIVERBED_5COLOR,
    MAT_LAVA_MAGMA, MAT_FIRE_CORE, MAT_FIRE_ORANGE, MAT_SULFUR_YELLOW, MAT_BIO_MUSHROOM,
    MAT_TONINA_PINK, MAT_CAIMAN_GREEN, MAT_JAGUAR_GOLD, MAT_BEAR_BLACK,
    MAT_FLAMINGO_CORAL, MAT_DART_FROG_GOLD, MAT_FOSSIL_IVORY, MAT_CLAY_RAQUIRA,
    build_master_500_material_library,
    p_box, p_cyl, p_sphere, p_ico, p_torus, p_tube, p_gable_roof,
    add_grass_blade, build_stylized_grass_patch,
    add_toon_eyes, build_colombian_quadruped, build_colombian_bird,
    build_unity_shallow_water_tile, build_unity_deep_water_tile,
    build_fire_jet_ring_or_totem, build_lava_feature,
    finalize_prop_objects, export_prop_fbx,
)
from kw_500props_builders_lib import (
    make_overtrack_arch, make_regional_building, make_regional_tree,
    make_mario_kart_hazard, make_regional_vehicle_or_cart,
    make_destructible_stack, make_lantern_or_barrier,
)
from kw_500props_mariokart_mountains import generate_mountain_and_mariokart_specs
from kw_500props_adventure_density import generate_adventure_density_specs

EXP_ROOT = os.path.join(BLENDER_DIR, "Exports", "Kits_10_Mapas_50Props")
RES_ROOT = os.path.join(PROJECT_DIR, "Assets", "Resources", "Kits_10_Mapas")
RENDERS_DIR = os.path.join(BLENDER_DIR, "Renders")
os.makedirs(EXP_ROOT, exist_ok=True)
os.makedirs(RES_ROOT, exist_ok=True)
os.makedirs(RENDERS_DIR, exist_ok=True)


# ==============================================================================
# SPECIALTY REPTILE, AMPHIBIAN, AQUATIC, ARTHROPOD & MONUMENT SCULPTORS
# ==============================================================================
def make_special_animal(kind, mat1, mat2, scale=1.0):
    s = scale
    bm = bmesh.new()
    if kind == "caiman":
        p_sphere(bm, (0.48 * s, 1.45 * s, 0.28 * s), (0, 0.2 * s, 0.28 * s), mat1, segs=12, rings=8)
        p_tube(bm, [(0, 1.4 * s, 0.24 * s), (0.25 * s, 2.3 * s, 0.18 * s), (-0.15 * s, 3.1 * s, 0.12 * s)], [0.26 * s, 0.16 * s, 0.05 * s], mat1, sides=8)
        # Open snapping jaws facing -Y!
        p_box(bm, (0.58 * s, 1.05 * s, 0.14 * s), (0, -1.55 * s, 0.18 * s), mat2, bevel=0.03 * s)
        p_box(bm, (0.60 * s, 1.05 * s, 0.18 * s), (0, -1.48 * s, 0.52 * s), mat1, rot_deg=(-22, 0, 0), bevel=0.03 * s)
        for sx in (-0.22, 0.22):
            for k in range(3):
                p_cyl(bm, 0.045 * s, 0.008 * s, 0.16 * s, (sx * s, (-1.15 - k * 0.28) * s, 0.28 * s), MAT_PURE_WHITE, segs=6)
        add_toon_eyes(bm, (0, -0.95 * s, 0.56 * s), 0.22 * s, -0.05 * s, 0.04 * s, eye_r=0.09 * s, glow_mat=MAT_CHIVA_YELLOW)
    elif kind == "turtle":
        # Giant Charapa / Sea Turtle (bouncy shell ramp!)
        p_sphere(bm, (1.15 * s, 1.35 * s, 0.62 * s), (0, 0, 0.42 * s), mat1, segs=14, rings=9)
        p_torus(bm, 1.12 * s, 0.11 * s, (0, 0, 0.24 * s), mat2, maj_seg=16, min_seg=6)
        p_sphere(bm, (0.26 * s, 0.34 * s, 0.24 * s), (0, -1.48 * s, 0.36 * s), mat2, segs=10, rings=7)
        add_toon_eyes(bm, (0, -1.48 * s, 0.38 * s), 0.18 * s, -0.14 * s, 0.04 * s, eye_r=0.06 * s)
        for sx in (-1, 1):
            for sy in (-0.85, 0.85):
                p_box(bm, (0.55 * s, 0.28 * s, 0.10 * s), (sx * 1.22 * s, sy * s, 0.15 * s), mat2, rot_deg=(0, 0, sx * sy * 22))
    elif kind == "frog":
        # Golden Poison Dart Frog / Muzo Emerald Frog
        p_cyl(bm, 0.95 * s, 0.85 * s, 0.12 * s, (0, 0, 0.06 * s), MAT_PLANTAIN_GREEN, segs=12)
        p_sphere(bm, (0.52 * s, 0.62 * s, 0.44 * s), (0, 0.05 * s, 0.48 * s), mat1, segs=12, rings=9, rot_deg=(-16, 0, 0))
        p_sphere(bm, (0.46 * s, 0.42 * s, 0.34 * s), (0, -0.42 * s, 0.68 * s), mat1, segs=11, rings=8)
        add_toon_eyes(bm, (0, -0.45 * s, 0.86 * s), 0.28 * s, -0.10 * s, 0.04 * s, eye_r=0.12 * s)
        for sx in (-1, 1):
            p_sphere(bm, (0.22 * s, 0.38 * s, 0.25 * s), (sx * 0.56 * s, 0.22 * s, 0.30 * s), mat2, segs=9, rings=7)
    elif kind == "snake":
        # Coiled Anaconda / Rattlesnake
        pts = []
        for i in range(18):
            t = i / 17.0
            a = t * 4.5 * math.pi
            r = (1.15 - 0.55 * t) * s
            pts.append((math.cos(a) * r, math.sin(a) * r, (0.16 + t * 0.85) * s))
        pts.append((0, -0.85 * s, 1.45 * s))
        rads = [0.22 * s * (1.0 - 0.4 * (i / 18.0)) for i in range(19)]
        p_tube(bm, pts, rads, mat1, sides=9)
        p_sphere(bm, (0.26 * s, 0.34 * s, 0.20 * s), (0, -0.95 * s, 1.45 * s), mat2, segs=10, rings=7)
        add_toon_eyes(bm, (0, -0.98 * s, 1.50 * s), 0.16 * s, -0.14 * s, 0.04 * s, eye_r=0.06 * s, glow_mat=MAT_CHIVA_YELLOW)
    elif kind in ("crab", "scorpion"):
        # Giant Caribbean Crab or Tatacoa Scorpion Obstacle!
        p_sphere(bm, (0.85 * s, 0.68 * s, 0.38 * s), (0, 0, 0.52 * s), mat1, segs=12, rings=8)
        add_toon_eyes(bm, (0, -0.55 * s, 0.82 * s), 0.28 * s, -0.10 * s, 0.06 * s, eye_r=0.09 * s)
        for sx in (-1, 1):
            for k in range(3):
                p_tube(bm, [(sx * 0.65 * s, (-0.3 + k * 0.3) * s, 0.48 * s), (sx * 1.25 * s, (-0.35 + k * 0.32) * s, 0.38 * s), (sx * 1.45 * s, (-0.35 + k * 0.32) * s, 0.04 * s)], [0.09 * s, 0.07 * s, 0.04 * s], mat2, sides=6)
            # Giant Pincers!
            p_tube(bm, [(sx * 0.55 * s, -0.45 * s, 0.55 * s), (sx * 1.05 * s, -1.05 * s, 0.68 * s)], [0.14 * s, 0.18 * s], mat1, sides=8)
            p_sphere(bm, (0.26 * s, 0.42 * s, 0.20 * s), (sx * 1.05 * s, -1.35 * s, 0.70 * s), mat2, segs=9, rings=7)
        if kind == "scorpion":
            p_tube(bm, [(0, 0.55 * s, 0.55 * s), (0, 1.05 * s, 1.35 * s), (0, 0.35 * s, 2.05 * s), (0, -0.25 * s, 1.92 * s)], [0.18 * s, 0.15 * s, 0.12 * s, 0.06 * s], mat1, sides=8)
            p_sphere(bm, 0.18 * s, (0, -0.32 * s, 1.88 * s), MAT_EMERALD_GLOW, segs=8, rings=6)
    elif kind == "fish_dolphin":
        # Leaping Tonina / Pirarucú / Shark / Trout over splash base!
        p_torus(bm, 0.85 * s, 0.18 * s, (0, 0, 0.16 * s), MAT_WATER_FOAM, maj_seg=16, min_seg=6)
        pts = [(0, 0.85 * s, 0.2 * s), (0, 0.25 * s, 1.35 * s), (0, -0.65 * s, 1.55 * s), (0, -1.25 * s, 0.95 * s)]
        p_tube(bm, pts, [0.16 * s, 0.42 * s, 0.38 * s, 0.14 * s], mat1, sides=10)
        p_box(bm, (0.10 * s, 0.55 * s, 0.65 * s), (0, 0.15 * s, 1.82 * s), mat2, rot_deg=(-20, 0, 0))
        add_toon_eyes(bm, (0, -0.92 * s, 1.25 * s), 0.24 * s, -0.06 * s, 0.04 * s, eye_r=0.07 * s)
    elif kind == "butterfly_bat":
        # Giant Morpho Butterfly or Cave Bat on rock/crystal perch
        p_cyl(bm, 0.32 * s, 0.22 * s, 1.4 * s, (0, 0, 0.7 * s), MAT_GRANITE_PENOL, segs=8, smooth=False)
        p_sphere(bm, (0.16 * s, 0.45 * s, 0.18 * s), (0, 0, 1.55 * s), MAT_MATTE_CHARCOAL, segs=9, rings=7)
        for sx in (-1, 1):
            p_sphere(bm, (0.85 * s, 0.62 * s, 0.06 * s), (sx * 0.82 * s, -0.1 * s, 1.72 * s), mat1, segs=10, rings=6, rot_deg=(0, sx * -24, sx * 12))
            p_sphere(bm, (0.58 * s, 0.48 * s, 0.05 * s), (sx * 0.62 * s, 0.42 * s, 1.56 * s), mat2, segs=9, rings=6, rot_deg=(0, sx * -18, sx * -14))
        add_toon_eyes(bm, (0, -0.38 * s, 1.62 * s), 0.10 * s, -0.06 * s, 0.04 * s, eye_r=0.06 * s, glow_mat=MAT_FIRE_CORE if mat1 == MAT_MATTE_CHARCOAL else None)
    return bm


def make_hero_landmark(map_idx):
    """Builds the signature P01 Hero Monument for each of the 10 Colombian Maps!"""
    bm = bmesh.new()
    if map_idx == 1:
        # Piedra del Peñol Monolith (scaled 24m hero landmark + zigzag stairs + mirador!)
        p_ico(bm, 11.5, (0, 0, 10.5), MAT_GRANITE_PENOL, subdiv=2, scale_xyz=(0.95, 0.85, 1.25), jitter=0.08, seed=11, flat_bottom=True)
        for k in range(9):
            zz = 1.6 + k * 2.1
            sx = -0.8 if k % 2 == 0 else 0.8
            p_box(bm, (4.2, 0.9, 0.65), (sx, -9.2 + k * 0.12, zz), MAT_STUCCO_WARM, rot_deg=(0, 18 if k % 2 == 0 else -18, 0))
        p_box(bm, (3.6, 3.6, 2.8), (0, 0, 23.6), MAT_STUCCO_WARM)
        p_gable_roof(bm, 0, 0, 25.0, 3.8, 3.8, 1.4, MAT_TERRACOTTA_ROOF)
    elif map_idx == 2:
        # Caño Cristales Cascade Temple & Twin Leaping Pink Dolphins Monument
        p_ico(bm, 6.5, (0, 2.0, 4.2), MAT_GRANITE_PENOL, subdiv=2, scale_xyz=(1.4, 0.9, 1.1), flat_bottom=True, seed=21)
        p_box(bm, (5.5, 1.2, 7.8), (0, -1.8, 4.0), MAT_WATER_SHALLOW, flow_uv=True)
        p_cyl(bm, 6.8, 7.2, 0.35, (0, -3.5, 0.18), MAT_RIVERBED_5COLOR, segs=16)
        p_torus(bm, 3.4, 0.45, (0, -2.5, 0.38), MAT_WATER_FOAM, maj_seg=18, min_seg=7)
        for sx in (-1, 1):
            p_tube(bm, [(sx * 5.2, -3.5, 0.4), (sx * 3.0, -3.5, 6.2), (sx * 0.6, -3.5, 7.8)], [0.35, 0.72, 0.25], MAT_TONINA_PINK, sides=10)
    elif map_idx == 3:
        # Torre del Reloj Público de Cartagena Monumental Yellow Colonial Clocktower
        p_box(bm, (13.0, 4.8, 6.5), (0, 0, 3.25), MAT_STUCCO_YELLOW, bevel=0.08)
        for sx in (-4.0, 0.0, 4.0):
            p_box(bm, (2.2, 5.2, 4.4), (sx, 0, 2.2), MAT_MATTE_CHARCOAL)
        p_box(bm, (5.2, 4.4, 8.5), (0, 0, 10.5), MAT_STUCCO_YELLOW, bevel=0.08)
        p_cyl(bm, 1.35, 1.35, 4.6, (0, 0, 12.2), MAT_PURE_WHITE, segs=14, rot_deg=(90, 0, 0))
        p_cyl(bm, 3.2, 0.2, 4.8, (0, 0, 17.0), MAT_CORAL_STONE, segs=8, smooth=False)
    elif map_idx == 4:
        # Smoking Magma Crater Cone of Volcán Nevado del Ruiz (Snow + Basalt + Blazing Lava!)
        p_cyl(bm, 14.5, 6.2, 14.0, (0, 0, 7.0), MAT_BASALT_VOLCANIC, segs=14, smooth=False)
        p_cyl(bm, 9.8, 6.4, 5.5, (0, 0, 11.4), MAT_SNOW_ANDES, segs=14, smooth=False)
        p_cyl(bm, 5.4, 5.4, 0.8, (0, 0, 14.1), MAT_LAVA_MAGMA, segs=14)
        p_box(bm, (2.8, 11.0, 0.6), (0, -8.5, 6.8), MAT_LAVA_MAGMA, rot_deg=(46, 0, 0), flow_uv=True)
    elif map_idx == 5:
        # Mirador Mano del Gigante / Valle de Cocora Wooden Deck & Triple Wax Palms
        p_cyl(bm, 5.5, 4.2, 1.8, (0, 0, 0.9), MAT_WOOD_PAISA, segs=12)
        p_sphere(bm, (3.2, 2.8, 0.65), (0, -0.5, 2.2), MAT_SADDLE_TAN, segs=12, rings=8, rot_deg=(-22, 0, 0))
        for k in range(5):
            ang = -44 + k * 22
            rad = math.radians(ang)
            p_tube(bm, [(math.sin(rad) * 2.2, -1.8, 2.4), (math.sin(rad) * 3.2, -2.6, 4.8)], [0.42, 0.26], MAT_SADDLE_TAN, sides=8)
    elif map_idx == 6:
        # Observatorio Astronómico de la Tatacoa Dome on Red Cusco Badlands Mesa
        p_cyl(bm, 7.2, 5.8, 2.4, (0, 0, 1.2), MAT_TATACOA_RED, segs=12, smooth=False)
        p_cyl(bm, 4.4, 4.4, 5.2, (0, 0, 5.0), MAT_PURE_WHITE, segs=16)
        p_torus(bm, 4.45, 0.25, (0, 0, 7.5), MAT_WRAPPER_ORANGE, maj_seg=16, min_seg=6)
        p_sphere(bm, (4.4, 4.4, 4.2), (0, 0, 7.6), MAT_PURE_WHITE, segs=16, rings=10)
        p_cyl(bm, 0.45, 0.35, 3.2, (0, -3.5, 9.6), MAT_MATTE_CHARCOAL, segs=10, rot_deg=(48, 0, 0))
    elif map_idx == 7:
        # Sacred Chiribiquete Tepuy Mesa Wall with Ancient Red Jaguar Pictograms & Waterfall!
        p_box(bm, (16.0, 7.5, 16.0), (0, 0, 8.0), MAT_CORAL_STONE, taper_top=0.92, bevel=0.35)
        p_box(bm, (15.2, 7.0, 1.2), (0, 0, 16.4), MAT_FOLIAGE_MID, bevel=0.2)
        # Ancient red rock-art sun & jaguar motifs on cliff face
        p_torus(bm, 2.2, 0.22, (-3.5, -3.8, 8.5), MAT_TATACOA_RED, maj_seg=14, min_seg=6, rot_deg=(90, 0, 0))
        p_box(bm, (3.2, 0.2, 1.4), (3.2, -3.8, 7.5), MAT_TATACOA_RED)
        p_box(bm, (2.4, 0.6, 15.5), (0, -3.9, 7.8), MAT_WATER_SHALLOW, flow_uv=True)
    elif map_idx == 8:
        # Comuna 13 Metrocable Station Tower + Twin Suspended Gondola Cabins
        p_box(bm, (3.6, 3.6, 1.2), (0, 0, 0.6), MAT_TATACOA_GREY)
        p_cyl(bm, 0.95, 0.62, 15.5, (0, 0, 8.8), MAT_MILLOS_BLUE, segs=12)
        p_box(bm, (11.5, 1.1, 0.85), (0, 0, 16.4), MAT_CHROME)
        for sx in (-4.8, 4.8):
            p_cyl(bm, 0.08, 0.08, 3.2, (sx, 0, 14.6), MAT_MATTE_CHARCOAL, segs=6)
            p_box(bm, (2.1, 2.2, 2.1), (sx, 0, 12.1), MAT_TRANSMI_RED if sx < 0 else MAT_CHIVA_YELLOW, bevel=0.10)
            p_box(bm, (2.16, 1.5, 0.9), (sx, 0, 12.3), MAT_GLASS_TOON)
    elif map_idx == 9:
        # Santuario de Las Lajas Neo-Gothic Twin-Spire Cathedral & Viaduct Arches!
        for sx in (-4.8, 4.8):
            p_box(bm, (2.6, 5.2, 7.0), (sx, 0, 3.5), MAT_TATACOA_GREY, bevel=0.08)
        p_box(bm, (13.2, 5.4, 2.2), (0, 0, 7.8), MAT_STUCCO_WARM, bevel=0.08)
        p_box(bm, (9.5, 6.2, 8.5), (0, 0.4, 13.0), MAT_STUCCO_WARM, bevel=0.08)
        for sx in (-3.6, 0.0, 3.6):
            h_sp = 6.5 if sx == 0 else 5.2
            p_cyl(bm, 1.15, 0.08, h_sp, (sx, -2.2, 17.2 + h_sp * 0.5), MAT_PURE_WHITE, segs=8, smooth=False)
        p_torus(bm, 1.35, 0.18, (0, -2.75, 13.5), MAT_HALITE_PURPLE, maj_seg=14, min_seg=6, rot_deg=(90, 0, 0))
    else:
        # Cabo de la Vela Pilón de Azúcar Red Cliff + Striped Lighthouse & Giant Llanero Harp
        p_ico(bm, 6.8, (0, 0, 4.8), MAT_TATACOA_RED, subdiv=2, scale_xyz=(1.2, 1.1, 1.0), flat_bottom=True, seed=101)
        for t_i in range(5):
            p_cyl(bm, 1.45 - t_i * 0.12, 1.33 - t_i * 0.12, 2.2, (0, 0, 9.8 + t_i * 2.2), MAT_SANTAFE_RED if t_i % 2 == 0 else MAT_PURE_WHITE, segs=14)
        p_cyl(bm, 1.0, 1.0, 1.4, (0, 0, 20.5), MAT_HEADLIGHT, segs=12)
        p_cyl(bm, 1.4, 0.1, 1.5, (0, 0, 21.9), MAT_SANTAFE_RED, segs=12)
    return bm


# ==============================================================================
# 10 COLOMBIAN BIOME DEFINITIONS -> GENERATES EXACTLY 50 DISTINCT PROPS PER MAP!
# ==============================================================================
MAPS_CONFIG = [
    {
        "id": "M01", "folder": "M01_Guatape_Penol", "title": "Guatapé & Piedra del Peñol",
        "sky": "Sky_02_Mediodia_Tropical_Colombia",
        "arch1": ("festive", MAT_STUCCO_WARM, MAT_SANTAFE_RED), "arch2": ("festive", MAT_STUCCO_TEAL, MAT_CHIVA_YELLOW),
        "b_style": "paisa", "walls": [MAT_STUCCO_WARM, MAT_STUCCO_YELLOW, MAT_STUCCO_TEAL, MAT_STUCCO_PINK, MAT_SILLETA_BLUE, MAT_WRAPPER_ORANGE, MAT_STUCCO_WARM, MAT_STUCCO_YELLOW],
        "trims": [MAT_SANTAFE_RED, MAT_MILLOS_BLUE, MAT_YIPAO_GREEN, MAT_ORCHID_PURPLE], "roof": MAT_TERRACOTTA_ROOF,
        "trees": [("guayacan", MAT_CHIVA_YELLOW), ("broad", MAT_FOLIAGE_MID), ("broad", MAT_FOLIAGE_BRIGHT), ("guadua", MAT_FOLIAGE_MID), ("coconut_palm", MAT_FOLIAGE_MID), ("guayacan", MAT_STUCCO_PINK), ("broad", MAT_FOLIAGE_DEEP)],
        "grass_mats": (MAT_GRASS_DARK_ROOT, MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, MAT_CHIVA_YELLOW, MAT_PURE_WHITE),
        "water_bed": MAT_SAND_CARIBE, "has_lava": False,
        "animals": [
            ("Ave_Barranquero_Momotus", lambda: _wrap_bird(MAT_HUMMINGBIRD, MAT_SILLETA_BLUE, pendulum_tail=True)),
            ("Mula_Arriera_Cafetera", lambda: _wrap_quad(MAT_CAPYBARA_SNOUT, MAT_SADDLE_TAN, pack_sacks=True)),
            ("Garza_Blanca_Embalse", lambda: _wrap_bird(MAT_PURE_WHITE, MAT_PURE_WHITE, long_legs=True)),
            ("Chiguiro_Costero_Embalse", lambda: _wrap_quad(MAT_CAPYBARA_FUR, MAT_CAPYBARA_SNOUT, leg_h=0.38)),
            ("Trucha_Arcoiris_Salto_Hazard", lambda: make_special_animal("fish_dolphin", MAT_STUCCO_PINK, MAT_EMERALD_GLOW, 0.9)),
            ("Perro_Paisa_Pañoleta", lambda: _wrap_quad(MAT_EMPANADA_CRUST, MAT_SANTAFE_RED, scale=0.72)),
            ("Armadillo_Gurre_Bola_Hazard", lambda: _wrap_quad(MAT_SADDLE_TAN, MAT_BARK_TRUNK, rolled_ball=True)),
        ],
    },
    {
        "id": "M02", "folder": "M02_CanoCristales_Acuatico", "title": "Caño Cristales & Ciénaga Acuática",
        "sky": "Sky_01_Amanecer_Andino_Dorado",
        "arch1": ("dolphin", MAT_TONINA_PINK, MAT_WATER_FOAM), "arch2": ("festive", MAT_WOOD_PAISA, MAT_MACARENIA_RED),
        "b_style": "paisa", "stilts": 1.65,
        "walls": [MAT_STUCCO_TEAL, MAT_STUCCO_YELLOW, MAT_SILLETA_BLUE, MAT_STUCCO_PINK, MAT_WRAPPER_ORANGE, MAT_STUCCO_WARM, MAT_MARIMONDA_GRN, MAT_CHIVA_YELLOW],
        "trims": [MAT_SANTAFE_RED, MAT_CHIVA_YELLOW, MAT_PURE_WHITE, MAT_MARIMONDA_MAG], "roof": MAT_CHROME,
        "trees": [("mangrove", MAT_FOLIAGE_MID), ("mangrove", MAT_FOLIAGE_BRIGHT), ("coconut_palm", MAT_FOLIAGE_BRIGHT), ("guadua", MAT_FOLIAGE_MID), ("broad", MAT_MACARENIA_RED), ("mangrove", MAT_FOLIAGE_DEEP), ("broad", MAT_FOLIAGE_MID)],
        "grass_mats": (MAT_FOLIAGE_DEEP, MAT_GRASS_EMERALD, MAT_MACARENIA_RED, MAT_STUCCO_PINK, MAT_CHIVA_YELLOW),
        "water_bed": MAT_RIVERBED_5COLOR, "has_lava": False,
        "animals": [
            ("Tonina_Delfin_Rosado_Salto", lambda: make_special_animal("fish_dolphin", MAT_TONINA_PINK, MAT_PURE_WHITE, 1.45)),
            ("Caiman_Aguja_Fauces_Hazard", lambda: make_special_animal("caiman", MAT_CAIMAN_GREEN, MAT_GRASS_PARAMO_GOLD, 1.35)),
            ("Tortuga_Charapa_Rampa_Hazard", lambda: make_special_animal("turtle", MAT_FOLIAGE_DEEP, MAT_EMPANADA_CRUST, 1.35)),
            ("Anaconda_Gigante_Rio_Hazard", lambda: make_special_animal("snake", MAT_CAIMAN_GREEN, MAT_CHIVA_YELLOW, 1.35)),
            ("Rana_Dardo_Dorada_Gigante", lambda: make_special_animal("frog", MAT_DART_FROG_GOLD, MAT_MATTE_CHARCOAL, 1.15)),
            ("Chiguiro_Familia_Agua", lambda: _wrap_quad(MAT_CAPYBARA_FUR, MAT_CAPYBARA_SNOUT, scale=1.1, leg_h=0.36)),
            ("Tucunare_Pez_Tropical_Salto", lambda: make_special_animal("fish_dolphin", MAT_CHIVA_YELLOW, MAT_SANTAFE_RED, 1.0)),
        ],
    },
    {
        "id": "M03", "folder": "M03_Cartagena_Murallas_Caribe", "title": "Cartagena Amurallada & Islas del Rosario",
        "sky": "Sky_03_Atardecer_Llanero_Caribe",
        "arch1": ("festive", MAT_CORAL_STONE, MAT_STUCCO_YELLOW), "arch2": ("dolphin", MAT_SILLETA_BLUE, MAT_WATER_FOAM),
        "b_style": "cartagena",
        "walls": [MAT_STUCCO_YELLOW, MAT_WRAPPER_ORANGE, MAT_STUCCO_WARM, MAT_STUCCO_PINK, MAT_SILLETA_BLUE, MAT_CORAL_STONE, MAT_STUCCO_TEAL, MAT_STUCCO_YELLOW],
        "trims": [MAT_PURE_WHITE, MAT_WOOD_PAISA, MAT_SANTAFE_RED, MAT_MILLOS_BLUE], "roof": MAT_TERRACOTTA_ROOF,
        "trees": [("coconut_palm", MAT_FOLIAGE_BRIGHT), ("coconut_palm", MAT_FOLIAGE_MID), ("broad", MAT_MARIMONDA_MAG), ("mangrove", MAT_FOLIAGE_MID), ("coconut_palm", MAT_GRASS_LUSH_TIP), ("dividivi", MAT_FOLIAGE_MID), ("broad", MAT_CHIVA_YELLOW)],
        "grass_mats": (MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, MAT_SAND_CARIBE, MAT_MARIMONDA_MAG, MAT_WRAPPER_ORANGE),
        "water_bed": MAT_SAND_CARIBE, "has_lava": False,
        "animals": [
            ("Pelicano_Costeño_Muelle", lambda: _wrap_bird(MAT_STUCCO_WARM, MAT_TATACOA_GREY, big_toucan_beak=True)),
            ("Cangrejo_Azul_Gigante_Hazard", lambda: make_special_animal("crab", MAT_SANTAFE_RED, MAT_WRAPPER_ORANGE, 1.3)),
            ("Iguana_Verde_Muralla", lambda: make_special_animal("caiman", MAT_GRASS_LUSH_TIP, MAT_EMERALD_GLOW, 0.95)),
            ("Tiburon_Arrecife_Salto_Hazard", lambda: make_special_animal("fish_dolphin", MAT_TATACOA_GREY, MAT_PURE_WHITE, 1.4)),
            ("Tortuga_Carey_Caribe", lambda: make_special_animal("turtle", MAT_SADDLE_TAN, MAT_CHIVA_YELLOW, 1.2)),
            ("Garza_Corocora_Escarlata", lambda: _wrap_bird(MAT_SANTAFE_RED, MAT_WRAPPER_ORANGE, long_legs=True)),
            ("Loro_Costeño_Real", lambda: _wrap_bird(MAT_GRASS_EMERALD, MAT_CHIVA_YELLOW)),
        ],
    },
    {
        "id": "M04", "folder": "M04_Volcan_Nevado_Ruiz_Lava", "title": "Volcán Nevado del Ruiz & Termales de Lava",
        "sky": "Sky_06_Tormenta_Volcanica_Magma",
        "arch1": ("festive", MAT_BASALT_VOLCANIC, MAT_LAVA_MAGMA), "arch2": ("festive", MAT_SNOW_ANDES, MAT_GLACIER_ICE),
        "b_style": "paisa",
        "walls": [MAT_BASALT_VOLCANIC, MAT_GRANITE_PENOL, MAT_WOOD_PAISA, MAT_STUCCO_WARM, MAT_BASALT_VOLCANIC, MAT_WOOD_PAISA, MAT_GRANITE_PENOL, MAT_STUCCO_WARM],
        "trims": [MAT_SNOW_ANDES, MAT_FIRE_ORANGE, MAT_WOOD_PAISA, MAT_SULFUR_YELLOW], "roof": MAT_SNOW_ANDES,
        "trees": [("frailejon", MAT_FRAILEJON_VELVET), ("frailejon", MAT_CHIVA_YELLOW), ("pine_snow", MAT_SNOW_ANDES), ("pine_snow", MAT_FOLIAGE_DEEP), ("frailejon", MAT_FRAILEJON_VELVET), ("broad", MAT_SNOW_ANDES), ("pine_snow", MAT_SNOW_ANDES)],
        "grass_mats": (MAT_FOLIAGE_DEEP, MAT_GRASS_PARAMO_GOLD, MAT_SNOW_ANDES, MAT_CHIVA_YELLOW, MAT_SULFUR_YELLOW),
        "water_bed": MAT_BASALT_VOLCANIC, "has_lava": True,
        "animals": [
            ("Condor_De_Los_Andes_Vuelo", lambda: _wrap_bird(MAT_MATTE_CHARCOAL, MAT_PURE_WHITE, wingspan=3.4, flying=True)),
            ("Oso_De_Anteojos_Erguido_Hazard", lambda: _wrap_quad(MAT_BEAR_BLACK, MAT_SILLETA_CREAM, spectacles=True, rearing=True)),
            ("Danta_De_Paramo_Andina", lambda: _wrap_quad(MAT_CAPYBARA_SNOUT, MAT_MATTE_CHARCOAL, long_snout=True, scale=1.15)),
            ("Puma_Andino_Risco_Hazard", lambda: _wrap_quad(MAT_SADDLE_TAN, MAT_SILLETA_CREAM, scale=1.05)),
            ("Venado_Paramo_Cuernos", lambda: _wrap_quad(MAT_CAPYBARA_FUR, MAT_PURE_WHITE, horns=True, leg_h=0.72)),
            ("Colibri_Chivito_Paramo", lambda: _wrap_bird(MAT_HUMMINGBIRD, MAT_ORCHID_PURPLE, wingspan=1.6, flying=True)),
            ("Sapo_Volcanico_Magma_Hazard", lambda: make_special_animal("frog", MAT_BASALT_VOLCANIC, MAT_FIRE_CORE, 1.2)),
        ],
    },
    {
        "id": "M05", "folder": "M05_EjeCafetero_Cocora", "title": "Valle de Cocora, Salento & Hacienda Cafetera",
        "sky": "Sky_01_Amanecer_Andino_Dorado",
        "arch1": ("festive", MAT_GUADUA_GREEN, MAT_SANTAFE_RED), "arch2": ("festive", MAT_STUCCO_WARM, MAT_YIPAO_GREEN),
        "b_style": "cafetera",
        "walls": [MAT_STUCCO_WARM, MAT_STUCCO_YELLOW, MAT_STUCCO_WARM, MAT_SILLETA_CREAM, MAT_STUCCO_PINK, MAT_STUCCO_TEAL, MAT_STUCCO_WARM, MAT_STUCCO_YELLOW],
        "trims": [MAT_SANTAFE_RED, MAT_YIPAO_GREEN, MAT_CHIVA_YELLOW, MAT_MILLOS_BLUE], "roof": MAT_TERRACOTTA_ROOF,
        "trees": [("wax_palm", MAT_FOLIAGE_MID), ("wax_palm", MAT_FOLIAGE_BRIGHT), ("guadua", MAT_FOLIAGE_BRIGHT), ("guayacan", MAT_CHIVA_YELLOW), ("broad", MAT_SANTAFE_RED), ("wax_palm", MAT_FOLIAGE_DEEP), ("guadua", MAT_FOLIAGE_MID)],
        "grass_mats": (MAT_GRASS_DARK_ROOT, MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, MAT_ORCHID_PURPLE, MAT_PURE_WHITE),
        "water_bed": MAT_GRANITE_PENOL, "has_lava": False,
        "animals": [
            ("Loro_Orejigualdo_Cocora", lambda: _wrap_bird(MAT_GRASS_EMERALD, MAT_CHIVA_YELLOW, crest_mat=MAT_CHIVA_YELLOW)),
            ("Colibri_Esmeralda_Orquidea", lambda: _wrap_bird(MAT_HUMMINGBIRD, MAT_ORCHID_PURPLE, wingspan=1.8, flying=True)),
            ("Armadillo_Cafetero_Bola_Hazard", lambda: _wrap_quad(MAT_SADDLE_TAN, MAT_BARK_TRUNK, rolled_ball=True, scale=1.15)),
            ("Tucan_Andino_Pechigris", lambda: _wrap_bird(MAT_MATTE_CHARCOAL, MAT_SILLETA_BLUE, beak_mat=MAT_CHIVA_YELLOW, big_toucan_beak=True)),
            ("Mula_Cafetera_JuanValdez_Hazard", lambda: _wrap_quad(MAT_CAPYBARA_SNOUT, MAT_SANTAFE_RED, pack_sacks=True, scale=1.1)),
            ("Mariposa_Morpho_Azul", lambda: make_special_animal("butterfly_bat", MAT_NITRO_BLUE, MAT_MILLOS_BLUE, 1.15)),
            ("Barranquero_Real_Cafetal", lambda: _wrap_bird(MAT_EMERALD_GLOW, MAT_WRAPPER_ORANGE, pendulum_tail=True)),
        ],
    },
    {
        "id": "M06", "folder": "M06_Desierto_Tatacoa_SanAgustin", "title": "Desierto de la Tatacoa, Villa de Leyva & San Agustín",
        "sky": "Sky_04_Crepusculo_Magico_Tatacoa",
        "arch1": ("fossil", MAT_FOSSIL_IVORY, MAT_TATACOA_RED), "arch2": ("festive", MAT_STUCCO_WARM, MAT_TERRACOTTA_ROOF),
        "b_style": "paisa",
        "walls": [MAT_STUCCO_WARM, MAT_TATACOA_RED, MAT_CORAL_STONE, MAT_STUCCO_WARM, MAT_TATACOA_GREY, MAT_STUCCO_WARM, MAT_CLAY_RAQUIRA, MAT_CORAL_STONE],
        "trims": [MAT_WOOD_PAISA, MAT_TERRACOTTA_ROOF, MAT_MUISCA_GOLD, MAT_GRANITE_PENOL], "roof": MAT_TERRACOTTA_ROOF,
        "trees": [("cactus", MAT_FOLIAGE_MID), ("cactus", MAT_FOLIAGE_DEEP), ("dividivi", MAT_GRASS_ARID_DRY), ("cactus", MAT_GRASS_EMERALD), ("cactus", MAT_FOLIAGE_MID), ("broad", MAT_GRASS_ARID_DRY), ("cactus", MAT_FOLIAGE_BRIGHT)],
        "grass_mats": (MAT_BARK_TRUNK, MAT_GRASS_ARID_DRY, MAT_GRASS_PARAMO_GOLD, MAT_WRAPPER_ORANGE, MAT_SANTAFE_RED),
        "water_bed": MAT_TATACOA_RED, "has_lava": True,
        "animals": [
            ("Alacran_Gigante_Tatacoa_Hazard", lambda: make_special_animal("scorpion", MAT_CLAY_RAQUIRA, MAT_MATTE_CHARCOAL, 1.35)),
            ("Serpiente_Cascabel_Canyon_Hazard", lambda: make_special_animal("snake", MAT_SADDLE_TAN, MAT_CHIVA_YELLOW, 1.25)),
            ("Cabra_Chivo_Desierto", lambda: _wrap_quad(MAT_STUCCO_WARM, MAT_BARK_TRUNK, horns=True, scale=0.95)),
            ("Aguila_Cuaresmera_Risco", lambda: _wrap_bird(MAT_BARK_TRUNK, MAT_SILLETA_CREAM, wingspan=2.6, flying=True)),
            ("Armadillo_Tatacoa_Hazard", lambda: _wrap_quad(MAT_CLAY_RAQUIRA, MAT_SAND_CARIBE, rolled_ball=True)),
            ("Lagarto_Azul_Desierto", lambda: make_special_animal("caiman", MAT_SILLETA_BLUE, MAT_EMERALD_GLOW, 0.85)),
            ("Buho_Astronomico_Tatacoa", lambda: _wrap_bird(MAT_SADDLE_TAN, MAT_STUCCO_WARM, wingspan=1.4)),
        ],
    },
    {
        "id": "M07", "folder": "M07_Selva_Amazonas_Chiribiquete", "title": "Selva Amazónica, Leticia & Chiribiquete",
        "sky": "Sky_01_Amanecer_Andino_Dorado",
        "arch1": ("ceiba_roots", MAT_BARK_TRUNK, MAT_FOLIAGE_MID), "arch2": ("dolphin", MAT_TONINA_PINK, MAT_BIO_MUSHROOM),
        "b_style": "maloca",
        "walls": [MAT_WOOD_PAISA, MAT_VUELTIAO_WEAVE, MAT_BARK_TRUNK, MAT_GUADUA_GREEN, MAT_WOOD_PAISA, MAT_STUCCO_TEAL, MAT_VUELTIAO_WEAVE, MAT_WOOD_PAISA],
        "trims": [MAT_MACARENIA_RED, MAT_CHIVA_YELLOW, MAT_BIO_MUSHROOM, MAT_EMERALD_GLOW], "roof": MAT_VUELTIAO_WEAVE,
        "trees": [("broad", MAT_FOLIAGE_DEEP), ("broad", MAT_FOLIAGE_MID), ("mangrove", MAT_FOLIAGE_DEEP), ("coconut_palm", MAT_FOLIAGE_MID), ("guadua", MAT_FOLIAGE_BRIGHT), ("broad", MAT_FOLIAGE_BRIGHT), ("mangrove", MAT_FOLIAGE_MID)],
        "grass_mats": (MAT_FOLIAGE_DEEP, MAT_FOLIAGE_MID, MAT_FOLIAGE_BRIGHT, MAT_MACARENIA_RED, MAT_BIO_MUSHROOM),
        "water_bed": MAT_FOLIAGE_DEEP, "has_lava": False,
        "animals": [
            ("Jaguar_Amazonico_Salto_Hazard", lambda: _wrap_quad(MAT_JAGUAR_GOLD, MAT_MATTE_CHARCOAL, scale=1.2)),
            ("Guacamaya_Bandera_Tricolor", lambda: _wrap_bird(MAT_SANTAFE_RED, MAT_MILLOS_BLUE, crest_mat=MAT_CHIVA_YELLOW, wingspan=2.5, flying=True)),
            ("Tucan_Real_Amazonas", lambda: _wrap_bird(MAT_MATTE_CHARCOAL, MAT_CHIVA_YELLOW, beak_mat=MAT_WRAPPER_ORANGE, big_toucan_beak=True)),
            ("Mono_Titi_Selva_Hazard", lambda: _wrap_quad(MAT_SADDLE_TAN, MAT_PURE_WHITE, rearing=True, scale=0.72)),
            ("Pirarucu_Gigante_Rio_Hazard", lambda: make_special_animal("fish_dolphin", MAT_FOLIAGE_DEEP, MAT_SANTAFE_RED, 1.5)),
            ("Rana_Amazonica_Ojos_Rojos", lambda: make_special_animal("frog", MAT_GRASS_LUSH_TIP, MAT_WRAPPER_ORANGE, 1.1)),
            ("Mariposa_Bioluminiscente", lambda: make_special_animal("butterfly_bat", MAT_BIO_MUSHROOM, MAT_ORCHID_PURPLE, 1.2)),
        ],
    },
    {
        "id": "M08", "folder": "M08_Medellin_Comuna13_Urbano", "title": "Medellín Comuna 13, Metrocable & Feria de las Flores",
        "sky": "Sky_05_Noche_Estrellada_Neon",
        "arch1": ("metro", MAT_PURE_WHITE, MAT_YIPAO_GREEN), "arch2": ("carnaval", MAT_MARIMONDA_CYN, MAT_MARIMONDA_MAG),
        "b_style": "comuna13",
        "walls": [MAT_LADRILLO_BRICK, MAT_STUCCO_WARM, MAT_LADRILLO_BRICK, MAT_MARIMONDA_CYN, MAT_STUCCO_YELLOW, MAT_LADRILLO_BRICK, MAT_STUCCO_PINK, MAT_LADRILLO_BRICK],
        "trims": [MAT_WRAPPER_ORANGE, MAT_MARIMONDA_MAG, MAT_CHIVA_YELLOW, MAT_NITRO_BLUE], "roof": MAT_CHROME,
        "trees": [("guayacan", MAT_STUCCO_PINK), ("guayacan", MAT_CHIVA_YELLOW), ("broad", MAT_FOLIAGE_BRIGHT), ("coconut_palm", MAT_FOLIAGE_MID), ("guadua", MAT_FOLIAGE_MID), ("guayacan", MAT_ORCHID_PURPLE), ("broad", MAT_FOLIAGE_MID)],
        "grass_mats": (MAT_GRASS_DARK_ROOT, MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, MAT_MARIMONDA_MAG, MAT_CHIVA_YELLOW),
        "water_bed": MAT_TATACOA_GREY, "has_lava": False,
        "animals": [
            ("Guacamaya_Urbana_Medellin", lambda: _wrap_bird(MAT_MILLOS_BLUE, MAT_CHIVA_YELLOW, wingspan=2.2, flying=True)),
            ("Perro_Criollo_Tienda_Barrio", lambda: _wrap_quad(MAT_SADDLE_TAN, MAT_MILLOS_BLUE, scale=0.78)),
            ("Gato_Tejado_Graffiti", lambda: _wrap_quad(MAT_MATTE_CHARCOAL, MAT_MARIMONDA_CYN, scale=0.62)),
            ("Colibri_Silleta_Flores", lambda: _wrap_bird(MAT_HUMMINGBIRD, MAT_MARIMONDA_MAG, wingspan=1.7, flying=True)),
            ("Caballo_Paso_Fino_Feria_Hazard", lambda: _wrap_quad(MAT_CHOCO_GLAZE, MAT_PURE_WHITE, neck_h=0.52, leg_h=0.75, scale=1.15)),
            ("Escultura_Gato_Gordito_Botero", lambda: _wrap_quad(MAT_COPPER_GRECA, MAT_MATTE_CHARCOAL, body_w=1.05, body_h=0.95, scale=1.15)),
            ("Barranquero_Parque_Arvi", lambda: _wrap_bird(MAT_EMERALD_GLOW, MAT_SILLETA_BLUE, pendulum_tail=True)),
        ],
    },
    {
        "id": "M09", "folder": "M09_Zipaquira_LasLajas_Subterraneo", "title": "Catedral de Sal de Zipaquirá, Muzo & Las Lajas",
        "sky": "Sky_05_Noche_Estrellada_Neon",
        "arch1": ("festive", MAT_HALITE_PURPLE, MAT_EMERALD_GLOW), "arch2": ("festive", MAT_STUCCO_WARM, MAT_TATACOA_GREY),
        "b_style": "paisa",
        "walls": [MAT_STUCCO_WARM, MAT_TATACOA_GREY, MAT_HALITE_PURPLE, MAT_BASALT_VOLCANIC, MAT_STUCCO_WARM, MAT_HALITE_PURPLE, MAT_TATACOA_GREY, MAT_BASALT_VOLCANIC],
        "trims": [MAT_EMERALD_GLOW, MAT_MUISCA_GOLD, MAT_NITRO_BLUE, MAT_PURE_WHITE], "roof": MAT_TATACOA_GREY,
        "trees": [("pine_snow", MAT_FOLIAGE_DEEP), ("frailejon", MAT_FRAILEJON_VELVET), ("broad", MAT_BIO_MUSHROOM), ("guadua", MAT_EMERALD_GLOW), ("pine_snow", MAT_HALITE_PURPLE), ("broad", MAT_FOLIAGE_DEEP), ("frailejon", MAT_EMERALD_GLOW)],
        "grass_mats": (MAT_FOLIAGE_DEEP, MAT_GRASS_EMERALD, MAT_BIO_MUSHROOM, MAT_EMERALD_GLOW, MAT_ORCHID_PURPLE),
        "water_bed": MAT_HALITE_PURPLE, "has_lava": True,
        "animals": [
            ("Murcielago_Caverna_Sal_Hazard", lambda: make_special_animal("butterfly_bat", MAT_MATTE_CHARCOAL, MAT_HALITE_PURPLE, 1.3)),
            ("Llama_Andina_Nariño_Lajas", lambda: _wrap_quad(MAT_STUCCO_WARM, MAT_SANTAFE_RED, neck_h=0.68, leg_h=0.74, pack_sacks=True)),
            ("Oso_Guardian_Muisca_Oro", lambda: _wrap_quad(MAT_MUISCA_GOLD, MAT_EMERALD_GLOW, rearing=True)),
            ("Rana_Esmeralda_Muzo_Hazard", lambda: make_special_animal("frog", MAT_EMERALD_GLOW, MAT_MUISCA_GOLD, 1.2)),
            ("Cuy_Nariñense_Gigante", lambda: _wrap_quad(MAT_SADDLE_TAN, MAT_PURE_WHITE, leg_h=0.25, snout_len=0.22, scale=0.85)),
            ("Condor_Gotico_Piedra_Lajas", lambda: _wrap_bird(MAT_STUCCO_WARM, MAT_TATACOA_GREY, wingspan=2.8, flying=True)),
            ("Mariposa_Esmeralda_Muzo", lambda: make_special_animal("butterfly_bat", MAT_EMERALD_GLOW, MAT_NITRO_BLUE, 1.25)),
        ],
    },
    {
        "id": "M10", "folder": "M10_Llanos_Carnaval_CaboVela", "title": "Llanos Orientales, Cabo de la Vela & Carnaval",
        "sky": "Sky_03_Atardecer_Llanero_Caribe",
        "arch1": ("carnaval", MAT_MARIMONDA_MAG, MAT_CHIVA_YELLOW), "arch2": ("festive", MAT_WOOD_PAISA, MAT_WRAPPER_ORANGE),
        "b_style": "wayuu",
        "walls": [MAT_SAND_CARIBE, MAT_STUCCO_YELLOW, MAT_WRAPPER_ORANGE, MAT_STUCCO_PINK, MAT_STUCCO_WARM, MAT_MARIMONDA_CYN, MAT_CLAY_RAQUIRA, MAT_STUCCO_YELLOW],
        "trims": [MAT_MARIMONDA_MAG, MAT_CHIVA_YELLOW, MAT_SANTAFE_RED, MAT_MARIMONDA_GRN], "roof": MAT_TERRACOTTA_ROOF,
        "trees": [("coconut_palm", MAT_FOLIAGE_MID), ("dividivi", MAT_FOLIAGE_MID), ("cactus", MAT_FOLIAGE_MID), ("coconut_palm", MAT_FOLIAGE_BRIGHT), ("dividivi", MAT_GRASS_PARAMO_GOLD), ("broad", MAT_CHIVA_YELLOW), ("cactus", MAT_GRASS_EMERALD)],
        "grass_mats": (MAT_BARK_TRUNK, MAT_GRASS_PARAMO_GOLD, MAT_GRASS_LUSH_TIP, MAT_WRAPPER_ORANGE, MAT_MARIMONDA_MAG),
        "water_bed": MAT_SAND_CARIBE, "has_lava": False,
        "animals": [
            ("Flamenco_Rosado_Guajira", lambda: _wrap_bird(MAT_FLAMINGO_CORAL, MAT_TONINA_PINK, long_legs=True, scale=1.15)),
            ("Toro_Cebu_Coleo_Llanero_Hazard", lambda: _wrap_quad(MAT_TATACOA_GREY, MAT_MATTE_CHARCOAL, horns=True, body_w=0.88, body_h=0.82, scale=1.25)),
            ("Caballo_Llanero_Galope", lambda: _wrap_quad(MAT_SADDLE_TAN, MAT_CHOCO_GLAZE, neck_h=0.52, leg_h=0.76, scale=1.15)),
            ("Oso_Hormiguero_Palmero_Hazard", lambda: _wrap_quad(MAT_BARK_TRUNK, MAT_MATTE_CHARCOAL, long_snout=True, scale=1.15)),
            ("Chiguiros_Estero_Llanero", lambda: _wrap_quad(MAT_CAPYBARA_FUR, MAT_CAPYBARA_SNOUT, leg_h=0.38, scale=1.1)),
            ("Caiman_Llanero_Orinoco_Hazard", lambda: make_special_animal("caiman", MAT_SADDLE_TAN, MAT_CAIMAN_GREEN, 1.3)),
            ("Burrito_Sabana_Sombrero", lambda: _wrap_quad(MAT_TATACOA_GREY, MAT_VUELTIAO_WEAVE, ear_size=0.26, pack_sacks=True)),
        ],
    },
]


def _wrap_quad(*args, **kwargs):
    bm = bmesh.new()
    build_colombian_quadruped(bm, *args, **kwargs)
    return bm


def _wrap_bird(*args, **kwargs):
    bm = bmesh.new()
    build_colombian_bird(bm, *args, **kwargs)
    return bm


def generate_50_prop_specs_for_map(m_idx, cfg):
    """Generates the exact 50 distinct `(prop_name, category, builder_fn)` tuples for a Map Kit!"""
    mid = cfg["id"]
    specs = []

    # P01: Hero Landmark
    specs.append((f"{mid}_P01_Landmark_Principal", "landmark", lambda m_idx=m_idx: make_hero_landmark(m_idx)))

    # P02..P03: 2 Wide Over-Track Racing Arches (25m clear span!)
    a1_st, a1_m1, a1_m2 = cfg["arch1"]
    a2_st, a2_m1, a2_m2 = cfg["arch2"]
    specs.append((f"{mid}_P02_Arco_Pista_Principal", "arch", lambda s=a1_st, m1=a1_m1, m2=a1_m2: make_overtrack_arch(s, m1, m2, span=25.0, height=10.5)))
    specs.append((f"{mid}_P03_Arco_Portal_Secundario", "arch", lambda s=a2_st, m1=a2_m1, m2=a2_m2: make_overtrack_arch(s, m1, m2, span=25.0, height=10.2)))

    # P04..P11: 8 Distinct Regional Buildings & Architecture
    stilts = cfg.get("stilts", 0.0)
    b_configs = [
        ("Casa_Tradicional_A", cfg["b_style"], 7.2, 6.8, 2, True, stilts),
        ("Casa_Tradicional_B", cfg["b_style"], 8.6, 7.4, 2, True, stilts),
        ("Casona_Esquinera_3Pisos", "paisa" if cfg["b_style"] in ("maloca", "wayuu") else cfg["b_style"], 9.2, 8.0, 3, True, stilts),
        ("Tienda_Fonda_Regional", "paisa" if cfg["b_style"] == "maloca" else cfg["b_style"], 6.6, 6.2, 1, False, stilts),
        ("Kiosco_Bohio_Mirador", "wayuu" if m_idx % 2 == 0 else "maloca", 5.8, 5.8, 1, False, 0.0),
        ("Capilla_Templo_Regional", "paisa", 8.0, 10.5, 2, False, 0.0),
        ("Casa_Balcon_Florido", cfg["b_style"], 7.8, 7.0, 2, True, stilts),
        ("Torre_Vigia_Bastion", "paisa", 5.2, 5.2, 3, False, 0.0),
    ]
    for i, (b_suf, bst, bw, bd, bfl, bbal, bstl) in enumerate(b_configs):
        wm = cfg["walls"][i % len(cfg["walls"])]
        tm = cfg["trims"][i % len(cfg["trims"])]
        rm = cfg["roof"]
        slot = 4 + i
        specs.append((
            f"{mid}_P{slot:02d}_Edificio_{b_suf}",
            "building",
            lambda bst=bst, wm=wm, tm=tm, rm=rm, bw=bw, bd=bd, bfl=bfl, bbal=bbal, bstl=bstl, sd=m_idx * 100 + slot:
                make_regional_building(bst, wm, tm, rm, bw, bd, bfl, bbal, bstl, seed=sd)
        ))

    # P12..P18: 7 Distinct Regional Trees & Tall Flora
    for i, (t_kind, t_mat) in enumerate(cfg["trees"]):
        slot = 12 + i
        th = 16.5 if t_kind == "wax_palm" else (3.6 if t_kind == "frailejon" else 6.2 + (i % 3) * 1.4)
        specs.append((
            f"{mid}_P{slot:02d}_Flora_{t_kind.capitalize()}_{i+1:02d}",
            "tree",
            lambda tk=t_kind, tm=t_mat, th=th, sd=m_idx * 200 + slot: make_regional_tree(tk, tm, MAT_BARK_TRUNK, height=th, seed=sd)
        ))

    # P19..P25: 7 Biome-Tailored 3D Procedural Grass & Ground-Cover Meshes
    gr_root, gr_mid, gr_tip, fl_a, fl_b = cfg["grass_mats"]
    grass_defs = [
        ("Cesped_Mechon_Compacto", 0.50, 0.50, 13, (0.28, 0.58), None, 0, False),
        ("Cesped_Mechon_Frondoso", 0.95, 0.95, 24, (0.36, 0.84), None, 0, True),
        ("Cesped_Flores_Silvestres_A", 1.05, 1.05, 24, (0.36, 0.82), fl_a, 6, True),
        ("Cesped_Flores_Silvestres_B", 1.10, 1.10, 26, (0.38, 0.88), fl_b, 6, True),
        ("Cesped_Borde_Pista_4m", 0.70, 2.00, 34, (0.32, 0.75), fl_a, 4, True),
        ("Cesped_Pradera_Tile_3x3m", 1.65, 1.65, 42, (0.34, 0.80), None, 0, True),
        ("Cesped_Pradera_Real_4x4m", 2.15, 2.15, 50, (0.36, 0.88), fl_b, 8, True),
    ]
    for i, (g_suf, rx, ry, bcnt, hr, fmat, fcnt, mound) in enumerate(grass_defs):
        slot = 19 + i
        specs.append((
            f"{mid}_P{slot:02d}_{g_suf}",
            "grass",
            lambda rx=rx, ry=ry, bcnt=bcnt, hr=hr, gr_root=gr_root, gr_mid=gr_mid, gr_tip=gr_tip, fmat=fmat, fcnt=fcnt, mound=mound, sd=m_idx * 300 + slot:
                _build_grass_bm(rx, ry, bcnt, hr, gr_root, gr_mid, gr_tip, fmat, fcnt, mound, sd)
        ))

    # P26..P32: 7 Iconic Colombian Wildlife & Animal Obstacles
    for i, (ani_name, ani_fn) in enumerate(cfg["animals"]):
        slot = 26 + i
        cat = "animal_hazard" if "Hazard" in ani_name else "animal_static"
        specs.append((f"{mid}_P{slot:02d}_Animal_{ani_name}", cat, ani_fn))

    # P33..P40: 8 Interactive Elemental Props (Water Physics, Waterfalls, Geysers, Fire, Lava!)
    bed_m = cfg["water_bed"]
    has_lava = cfg["has_lava"]
    specs.append((f"{mid}_P33_Agua_Vadeable_Carros_8x8m", "water_shallow", lambda bm_m=bed_m, sd=m_idx * 17: build_unity_shallow_water_tile(8.0, 8.0, bm_m, True, sd)))
    specs.append((f"{mid}_P34_Agua_Profunda_Laguna_10x10m", "water_deep", lambda: build_unity_deep_water_tile(10.0, 10.0)))
    specs.append((f"{mid}_P35_Interactivo_Cascada_Cortina_Agua", "water_fx", lambda: _make_waterfall_prop(bed_m)))
    specs.append((f"{mid}_P36_Interactivo_Geiser_Chorro_Agua", "water_fx", lambda: _make_water_geyser_or_whirlpool("geyser")))
    specs.append((f"{mid}_P37_Interactivo_Anillo_Fuego_Salto", "fire_fx", lambda: _wrap_fire("ring")))
    specs.append((f"{mid}_P38_Interactivo_Totem_Lanzallamas", "fire_fx", lambda: _wrap_fire("totem")))
    if has_lava:
        specs.append((f"{mid}_P39_Interactivo_Rio_Lava_Magma_8x8m", "lava_fx", lambda: _wrap_lava("river")))
        specs.append((f"{mid}_P40_Interactivo_Geiser_Erupcion_Lava", "lava_fx", lambda: _wrap_lava("geyser")))
    else:
        specs.append((f"{mid}_P39_Interactivo_Fogata_Brasero_Fuego", "fire_fx", lambda: _wrap_fire("brazier")))
        specs.append((f"{mid}_P40_Interactivo_Fuente_Lava_Volcanica", "lava_fx", lambda: _wrap_lava("geyser", 0.85)))

    # P41..P46: 6 Dynamic Mario Kart Obstacles & Turbo Jump Ramps
    acc_h = cfg["trims"][0]
    wall_h = cfg["walls"][0]
    specs.append((f"{mid}_P41_Obstaculo_Estatua_Thwomp", "hazard_dynamic", lambda wm=wall_h, am=acc_h: make_mario_kart_hazard("thwomp", MAT_GRANITE_PENOL, am)))
    specs.append((f"{mid}_P42_Obstaculo_Pendulo_Tumbaga", "hazard_dynamic", lambda am=acc_h: make_mario_kart_hazard("pendulum", MAT_GRANITE_PENOL, MAT_MUISCA_GOLD)))
    specs.append((f"{mid}_P43_Obstaculo_Molino_Giratorio", "hazard_dynamic", lambda wm=wall_h, am=acc_h: make_mario_kart_hazard("sweeper", MAT_WOOD_PAISA, am)))
    specs.append((f"{mid}_P44_Obstaculo_Canon_Explosivo", "hazard_dynamic", lambda: make_mario_kart_hazard("cannon")))
    spec45_kind = "minecart" if m_idx in (4, 6, 9) else ("carnivorous_plant" if m_idx in (2, 5, 7) else "boulder")
    specs.append((
        f"{mid}_P45_Obstaculo_Especial_{spec45_kind.capitalize()}",
        "hazard_dynamic",
        (lambda: _wrap_lava("boulder")) if spec45_kind == "boulder" else (lambda k=spec45_kind, am=acc_h: make_mario_kart_hazard(k, MAT_BASALT_VOLCANIC, am))
    ))
    specs.append((f"{mid}_P46_Interactivo_Rampa_Turbo_Salto", "jump_ramp", lambda wm=wall_h: make_mario_kart_hazard("ramp", MAT_WOOD_PAISA if m_idx in (2, 5, 7) else wm, MAT_NITRO_BLUE)))

    # P47..P50: 4 Cultural Vehicles, Destructible Stacks, Glowing Lanterns & Modular Guardrails
    veh_kind = "boat" if m_idx in (1, 2, 3, 7) else ("cart" if m_idx in (6, 8, 10) else "yipao")
    specs.append((f"{mid}_P47_Vehiculo_Regional_{veh_kind.capitalize()}", "vehicle_prop", lambda vk=veh_kind, m1=cfg["trims"][0], m2=cfg["walls"][1]: make_regional_vehicle_or_cart(vk, m1, m2)))
    st_shape = "pots" if m_idx in (6, 7, 10) else ("barrels" if m_idx in (2, 3, 4, 9) else "crates")
    specs.append((f"{mid}_P48_Interactivo_Pila_Rompible_{st_shape.capitalize()}", "destructible", lambda sh=st_shape, m1=cfg["trims"][1]: make_destructible_stack(MAT_WOOD_PAISA, m1, sh)))
    glow_m = MAT_EMERALD_GLOW if m_idx == 9 else (MAT_FIRE_CORE if m_idx in (4, 6, 7) else MAT_HEADLIGHT)
    specs.append((f"{mid}_P49_Farol_Antorcha_Luminosa", "lantern", lambda gm=glow_m: make_lantern_or_barrier("lantern", MAT_MATTE_CHARCOAL, gm)))
    specs.append((f"{mid}_P50_Barrera_Valla_Modular_4m", "barrier", lambda m1=cfg["walls"][0], m2=cfg["trims"][0]: make_lantern_or_barrier("barrier", m1, m2)))

    # P51..P55 (5 Biome Mountains/Cliffs/Tunnels) + P56..P68 (13 Mario Kart Alive Race Props!)
    specs.extend(generate_mountain_and_mariokart_specs(m_idx, cfg))

    # P69..P80 (12 Mario Kart Adventure, Mountain-Pass, Viaduct, Crater, River-Crossing & Clustering Props!)
    specs.extend(generate_adventure_density_specs(m_idx, cfg))

    assert len(specs) == 80, f"Expected 80 props for {mid}, got {len(specs)}"
    return specs


def _build_grass_bm(rx, ry, bcnt, hr, gr_root, gr_mid, gr_tip, fmat, fcnt, mound, sd):
    bm = bmesh.new()
    build_stylized_grass_patch(bm, rx, ry, blade_count=bcnt, h_range=hr, mat_root=gr_root, mat_mid=gr_mid, mat_tip=gr_tip, flower_mat=fmat, flower_count=fcnt, base_mound=mound, seed=sd)
    return bm


def _make_waterfall_prop(rock_mat):
    bm = bmesh.new()
    for sx in (-2.4, 2.4):
        p_ico(bm, 1.8, (sx, 0, 2.6), rock_mat, subdiv=1, scale_xyz=(0.9, 1.0, 1.8), flat_bottom=True)
    p_box(bm, (3.8, 0.55, 5.6), (0, 0, 2.8), MAT_WATER_SHALLOW, flow_uv=True)
    p_torus(bm, 2.1, 0.36, (0, -0.4, 0.28), MAT_WATER_FOAM, maj_seg=18, min_seg=6)
    return bm


def _make_water_geyser_or_whirlpool(kind="geyser"):
    bm = bmesh.new()
    p_torus(bm, 1.35, 0.25, (0, 0, 0.22), MAT_WATER_FOAM, maj_seg=16, min_seg=6)
    p_cyl(bm, 0.72, 0.35, 4.2, (0, 0, 2.1), MAT_WATER_SHALLOW, segs=12, flow_uv=True)
    p_sphere(bm, (1.1, 1.1, 0.65), (0, 0, 4.25), MAT_WATER_FOAM, segs=12, rings=8)
    return bm


def _wrap_fire(kind):
    bm = bmesh.new()
    build_fire_jet_ring_or_totem(bm, kind=kind)
    return bm


def _wrap_lava(kind, scale=1.0):
    bm = bmesh.new()
    build_lava_feature(bm, kind=kind, scale=scale)
    return bm


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)


def build_all_10_maps_500_props():
    # Filter optional CLI subset `-- maps 1 5` or default all 1..10
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    m_start = int(argv[0]) if len(argv) >= 2 else 1
    m_end = int(argv[1]) if len(argv) >= 2 else 10

    manifest_entries = []
    manifest_path = os.path.join(RES_ROOT, "manifest_500_props_10_mapas.json")
    if os.path.exists(manifest_path) and m_start > 1:
        with open(manifest_path, "r") as f:
            manifest_entries = json.load(f).get("props", [])

    for idx_0, cfg in enumerate(MAPS_CONFIG):
        m_idx = idx_0 + 1
        if not (m_start <= m_idx <= m_end):
            continue

        clear_scene()
        mat_lib, mat_out = build_master_500_material_library()
        folder = cfg["folder"]
        coll = bpy.data.collections.new(folder)
        bpy.context.scene.collection.children.link(coll)

        exp_dir = os.path.join(EXP_ROOT, folder)
        res_dir = os.path.join(RES_ROOT, folder)
        os.makedirs(exp_dir, exist_ok=True)
        os.makedirs(res_dir, exist_ok=True)

        specs = generate_50_prop_specs_for_map(m_idx, cfg)
        set_cel_materials_export_pbr_mode(mat_lib, use_pbr=True)

        mtn_x_positions = [-115.0, -72.0, -32.0, 2.0, 34.0, 68.0, 102.0, 138.0]
        fg_idx = 0

        for p_i, (p_name, p_cat, p_fn) in enumerate(specs):
            part_or_bm = p_fn()
            if p_cat in ("mountain_peak", "mountain_range", "central_crater"):
                out_w = 0.11
            elif p_cat in ("mountain_cliff", "mountain_tunnel", "mountain_spires", "canyon_wall_tall", "natural_arch", "viaduct_support"):
                out_w = 0.06
            elif p_cat in ("stylized_cloud", "terrain_berm"):
                out_w = 0.045
            elif p_cat == "grass":
                out_w = 0.015
            elif p_cat in ("water_shallow", "water_deep"):
                out_w = 0.0
            else:
                out_w = 0.032

            root, meshes = finalize_prop_objects(p_name, part_or_bm, mat_lib, mat_out, coll, default_outline=out_w)

            export_prop_fbx(
                root, meshes,
                [os.path.join(exp_dir, f"{p_name}.fbx"), os.path.join(res_dir, f"{p_name}.fbx")]
            )

            # Compute approximate bounding dimensions across child meshes
            max_x = max((m.dimensions.x for m in meshes), default=1.0)
            max_y = max((m.dimensions.y for m in meshes), default=1.0)
            max_z = max((m.dimensions.z for m in meshes), default=1.0)

            # Place mega mountains/craters/arches along the back horizon row, and remaining 72 props in a 12x6 foreground grid!
            if p_i in (50, 51, 52, 53, 54, 70, 71, 72):
                m_slot = (50, 51, 52, 53, 54, 70, 71, 72).index(p_i)
                gx = mtn_x_positions[m_slot]
                gy = 78.0
            else:
                gx = (fg_idx % 12 - 5.5) * 18.0
                gy = (fg_idx // 12 - 2.5) * 17.5
                fg_idx += 1
            root.location = (gx, gy, 0.0)

            manifest_entries.append({
                "map_index": m_idx,
                "map_id": cfg["id"],
                "map_folder": folder,
                "map_title": cfg["title"],
                "sky_preset": cfg["sky"],
                "slot": p_i + 1,
                "name": p_name,
                "category": p_cat,
                "resource_path": f"Kits_10_Mapas/{folder}/{p_name}",
                "size_xyz": [round(max_x, 2), round(max_y, 2), round(max_z, 2)],
            })

        set_cel_materials_export_pbr_mode(mat_lib, use_pbr=False)

        # Showroom Ground, Sun & EEVEE 1920x1080 Contact Sheet Render!
        bm_fl = bmesh.new()
        p_box(bm_fl, (320.0, 215.0, 0.4), (0, 22.0, -0.22), MAT_TATACOA_GREY if m_idx in (4, 8, 9) else MAT_SAND_CARIBE, bevel=0.05)
        finalize_prop_objects("Kit_Showroom_Floor", bm_fl, mat_lib, None, coll, default_outline=0.0)

        scn = bpy.context.scene
        scn.render.engine = 'BLENDER_EEVEE'
        scn.view_settings.view_transform = 'Standard'
        scn.render.resolution_x = 1920
        scn.render.resolution_y = 1080

        sun_d = bpy.data.lights.new("Sun_Kit", type='SUN')
        sun_d.energy = 3.1
        sun_o = bpy.data.objects.new("Sun_Kit", sun_d)
        scn.collection.objects.link(sun_o)
        sun_o.rotation_euler = (math.radians(46), math.radians(16), math.radians(28))

        w = bpy.data.worlds.new(f"World_{folder}")
        w.use_nodes = True
        bg = w.node_tree.nodes.get("Background")
        if bg:
            bg.inputs[0].default_value = (0.16, 0.22, 0.34, 1.0) if m_idx in (4, 6, 8, 9) else (0.34, 0.64, 0.92, 1.0)
            bg.inputs[1].default_value = 0.90
        scn.world = w

        cam_d = bpy.data.cameras.new("Cam_Kit")
        cam_d.lens = 22
        cam_o = bpy.data.objects.new("Cam_Kit", cam_d)
        scn.collection.objects.link(cam_o)
        cam_o.location = (0.0, -148.0, 86.0)
        cam_o.rotation_euler = (Vector((0.0, 14.0, 9.0)) - cam_o.location).to_track_quat('-Z', 'Y').to_euler()
        scn.camera = cam_o

        blend_path = os.path.join(BLENDER_DIR, f"Kit_{folder}_80Props.blend")
        bpy.ops.wm.save_as_mainfile(filepath=blend_path)

        rnd_path = os.path.join(RENDERS_DIR, f"Kit_{folder}_80Props_Showcase.png")
        scn.render.filepath = rnd_path
        bpy.ops.render.render(write_still=True)
        print(f"=== [OK] {folder}: Exported 80 FBXs + Saved .blend + Rendered {os.path.basename(rnd_path)} ===")

    manifest_payload = {
        "total_maps": 10,
        "props_per_map": 80,
        "total_props": len(manifest_entries),
        "roads_universal_kit_count": 24,
        "grass_universal_kit_count": 16,
        "skies_count": 6,
        "props": manifest_entries,
    }
    with open(manifest_path, "w") as f:
        json.dump(manifest_payload, f, indent=2)
    manifest_800_path = os.path.join(RES_ROOT, "manifest_800_props_10_mapas.json")
    with open(manifest_800_path, "w") as f:
        json.dump(manifest_payload, f, indent=2)
    print(f"=== SAVED MASTER MANIFEST ({len(manifest_entries)} PROPS) -> {manifest_800_path} ===")


if __name__ == "__main__":
    build_all_10_maps_500_props()
