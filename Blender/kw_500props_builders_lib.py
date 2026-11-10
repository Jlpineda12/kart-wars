"""
Kart Wars Colombia — Parametric Regional Builders Library for 10 Maps x 50 Props (500 Props)
============================================================================================
Provides rich, distinct, modular 3D BMesh builders for:
  - Over-track Racing Arches (24m clear span so 21m Unity race roads are 100% unobstructed!)
  - Monumental Colombian Landmarks (El Peñol, Las Lajas, Chiribiquete, Torre del Reloj, Cráter Ruiz, etc.)
  - 8 Regional Architectural Styles (Guatapé Zócalos, Palafitos, Colonial Cartagena, Hacienda Cafetera,
    Villa de Leyva Arches, Maloca Amazónica, Comuna 13 Brick/Graffiti, Wayuu Ranchería, Gothic Stone)
  - 12 Regional Tree/Flora Archetypes (Wax Palm, Ceiba, Guadua, Frailejón, Mangrove, Coconut Palm, Cactus,
    Guayacán, Moriche, Dividivi, Pine, Coffee/Plantain)
  - Interactive Water, Fire, Lava, Steam, Ice & Mario Kart Hazards (Thwomp, Pendulum, Sweeper, Cannon,
    Minecart, Carnivorous Plant, Rolling Boulder, Turbo Jump Ramp, Destructible Stacks)
  - Regional Colombian Vehicles, Market Carts, Lanterns & Guardrails
"""

import math
import random
import bmesh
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
    p_box, p_cyl, p_sphere, p_ico, p_torus, p_tube, p_gable_roof,
    add_grass_blade, build_stylized_grass_patch,
    add_toon_eyes, build_colombian_quadruped, build_colombian_bird,
    build_unity_shallow_water_tile, build_unity_deep_water_tile,
    build_fire_jet_ring_or_totem, build_lava_feature,
)


# ==============================================================================
# 1. WIDE OVER-TRACK RACING ARCHES (25m Span x 10m Height -> 100% Kart Clearance!)
# ==============================================================================
def make_overtrack_arch(style="festive", pill_mat=MAT_STUCCO_WARM, acc_mat=MAT_SANTAFE_RED, span=25.0, height=10.5):
    bm = bmesh.new()
    hx = span * 0.5
    if style == "dolphin":
        # Giant leaping Pink River Dolphin (Tonina) Arch!
        for sx in (-1, 1):
            p_ico(bm, 2.2, (sx * hx, 0, 1.1), MAT_GRANITE_PENOL, subdiv=1, scale_xyz=(1.2, 1.2, 0.6), flat_bottom=True)
            p_torus(bm, 2.2, 0.35, (sx * hx, 0, 0.35), MAT_WATER_FOAM, maj_seg=16, min_seg=6)
        pts = [(-hx, 0, 1.2), (-hx * 0.62, 0, height * 0.78), (0, 0, height + 1.4), (hx * 0.62, 0, height * 0.78), (hx, 0, 1.5)]
        rads = [0.65, 1.25, 1.45, 1.05, 0.42]
        p_tube(bm, pts, rads, MAT_TONINA_PINK, sides=12)
        p_cyl(bm, 0.45, 0.14, 1.5, (hx + 0.3, 0, 1.1), MAT_TONINA_PINK, segs=10, rot_deg=(0, 118, 0))
        add_toon_eyes(bm, (hx * 0.78, 0, height * 0.52), 0.0, -0.85, 0.15, eye_r=0.22)
        for sy in (-1, 1):
            p_box(bm, (1.6, 0.22, 0.9), (0, sy * 1.45, height + 0.7), MAT_TONINA_PINK, rot_deg=(sy * 28, 0, 0))
    elif style == "fossil":
        # Giant Kronosaurus Ribcage Tunnel Arch (Villa de Leyva / Tatacoa)
        for i in range(5):
            yy = -4.0 + i * 2.0
            for sx in (-1, 1):
                p_ico(bm, 1.2, (sx * hx, yy, 0.6), MAT_TATACOA_RED, subdiv=1, flat_bottom=True)
                pts = [(sx * hx, yy, 0.8), (sx * hx * 0.78, yy, height * 0.72), (sx * 1.2, yy, height + 0.4)]
                p_tube(bm, pts, [0.46, 0.38, 0.26], MAT_FOSSIL_IVORY, sides=8)
            p_sphere(bm, (0.85, 0.65, 0.55), (0, yy, height + 0.55), MAT_FOSSIL_IVORY, segs=9, rings=7)
    elif style == "ceiba_roots":
        # Colossal Amazonian Ceiba Buttress Roots Arch
        for sx in (-1, 1):
            pts = [(sx * (hx + 1.5), -1.8, 0.0), (sx * hx * 0.85, -0.6, height * 0.65), (sx * 2.0, 0, height + 0.8)]
            p_tube(bm, pts, [1.55, 1.05, 0.85], MAT_BARK_TRUNK, sides=10)
            pts2 = [(sx * (hx + 1.2), 1.8, 0.0), (sx * hx * 0.82, 0.6, height * 0.62), (sx * 2.0, 0, height + 0.8)]
            p_tube(bm, pts2, [1.35, 0.95, 0.75], MAT_BARK_TRUNK, sides=10)
        p_cyl(bm, 2.4, 2.1, 4.5, (0, 0, height + 2.6), MAT_BARK_TRUNK, segs=12)
        p_sphere(bm, (7.5, 5.5, 2.8), (0, 0, height + 5.2), MAT_FOLIAGE_MID, segs=12, rings=8)
    elif style == "carnaval":
        # Barranquilla / Carnaval Marimonda Giant Arch
        for sx in (-1, 1):
            p_cyl(bm, 1.35, 1.2, height, (sx * hx, 0, height * 0.5), MAT_CHIVA_FILETEADO, segs=12)
        p_box(bm, (span + 3.0, 2.2, 1.8), (0, 0, height + 0.8), MAT_MARIMONDA_MAG, bevel=0.12)
        # Giant Marimonda face emblem on top center!
        p_sphere(bm, (2.2, 1.2, 2.0), (0, -0.9, height + 2.2), MAT_MARIMONDA_MAG, segs=12, rings=9)
        for sx in (-1, 1):
            p_sphere(bm, (1.3, 0.35, 1.5), (sx * 2.4, -0.8, height + 2.6), MAT_CHIVA_YELLOW, segs=10, rings=7)
            p_torus(bm, 0.62, 0.16, (sx * 0.82, -1.85, height + 2.4), MAT_MARIMONDA_GRN, maj_seg=14, min_seg=6, rot_deg=(90, 0, 0))
        p_tube(bm, [(0, -1.8, height + 2.0), (0, -3.2, height + 1.3), (0, -3.5, height + 0.3)], [0.48, 0.38, 0.25], MAT_SANTAFE_RED, sides=10)
    else:
        # Classic / Colonial / Guadua / Metro / Salt / Basalt Portal Arch
        for sx in (-1, 1):
            p_box(bm, (2.6, 2.8, height), (sx * hx, 0, height * 0.5), pill_mat, bevel=0.10)
            p_box(bm, (3.2, 3.4, 0.8), (sx * hx, 0, 0.4), acc_mat, bevel=0.06)
        p_box(bm, (span + 3.4, 2.6, 1.6), (0, 0, height + 0.7), acc_mat, bevel=0.10)
        p_gable_roof(bm, 0, 0, height + 1.5, span + 3.6, 2.8, 1.8, MAT_TERRACOTTA_ROOF if style != "metro" else acc_mat)
        # Festive Colombian tricolor pennants under beam (above 9.2m clear height)
        cols = [MAT_CHIVA_YELLOW, MAT_MILLOS_BLUE, MAT_SANTAFE_RED, MAT_EMERALD_GLOW]
        for k in range(11):
            px = -span * 0.42 + k * (span * 0.84 / 10.0)
            p_cyl(bm, 0.45, 0.03, 0.95, (px, -1.25, height - 0.5), cols[k % len(cols)], segs=4, rot_deg=(180, 0, 0), smooth=False)
    return bm


# ==============================================================================
# 2. REGIONAL COLOMBIAN HOUSES & BUILDINGS (8 Distinct Architectural Archetypes)
# ==============================================================================
def make_regional_building(
    style="paisa",
    wall_mat=MAT_STUCCO_WARM,
    trim_mat=MAT_SANTAFE_RED,
    roof_mat=MAT_TERRACOTTA_ROOF,
    w=7.5,
    d=7.0,
    floors=2,
    balcony=True,
    stilts_h=0.0,
    seed=1,
):
    rnd = random.Random(seed)
    bm = bmesh.new()
    fh = 3.1
    H = fh * floors
    z0 = stilts_h

    if stilts_h > 0.1:
        # Ciénaga / Pacific Palafito wooden stilts + deck + ladder!
        p_box(bm, (w + 1.8, d + 2.2, 0.24), (0, -0.3, z0), MAT_WOOD_PAISA, bevel=0.03)
        for sx in (-1, 0, 1):
            for sy in (-1, 1):
                p_cyl(bm, 0.18, 0.16, z0 + 0.2, (sx * (w * 0.44), sy * (d * 0.45) - 0.2, z0 * 0.5), MAT_BARK_TRUNK, segs=8)
                p_cyl(bm, 0.21, 0.21, 0.35, (sx * (w * 0.44), sy * (d * 0.45) - 0.2, 0.18), MAT_GRASS_EMERALD, segs=8)
        # Front ladder
        for side_x in (-0.35, 0.35):
            p_cyl(bm, 0.05, 0.05, z0 + 0.5, (-w * 0.35 + side_x, -d * 0.5 - 1.5, z0 * 0.5), MAT_WOOD_PAISA, segs=6, rot_deg=(18, 0, 0))

    if style == "maloca":
        # Indigenous Amazonian Circular Maloca / Wayuu Bohío
        p_cyl(bm, w * 0.52, w * 0.50, 2.6, (0, 0, z0 + 1.3), MAT_WOOD_PAISA, segs=12, smooth=False)
        p_box(bm, (1.8, 0.6, 2.2), (0, -w * 0.50, z0 + 1.1), MAT_MATTE_CHARCOAL)
        p_cyl(bm, w * 0.64, 0.18, 4.2, (0, 0, z0 + 4.5), MAT_VUELTIAO_WEAVE, segs=12, smooth=False)
        return bm

    if style == "wayuu":
        # Open-air Guajira Wayuu Enramada with colorful woven Chinchorro hammock!
        p_box(bm, (w + 0.8, d + 0.8, 0.18), (0, 0, 0.09), MAT_SAND_CARIBE, bevel=0.04)
        for sx in (-1, 1):
            for sy in (-1, 1):
                p_cyl(bm, 0.14, 0.12, 2.9, (sx * w * 0.42, sy * d * 0.42, 1.45), MAT_BARK_TRUNK, segs=8)
        p_gable_roof(bm, 0, 0, 2.85, w, d, 1.1, MAT_GRASS_ARID_DRY, overhang=0.55)
        p_tube(bm, [(-w * 0.38, 0, 2.0), (0, 0, 1.05), (w * 0.38, 0, 2.0)], [0.10, 0.46, 0.10], trim_mat, sides=8)
        return bm

    # Core building block
    p_box(bm, (w, d, H), (0, 0, z0 + H * 0.5), wall_mat, bevel=0.05)
    fy = -d * 0.5

    # Paisa Zócalo lower relief band or Colonial stone plinth
    p_box(bm, (w + 0.12, 0.18, 1.15), (0, fy - 0.04, z0 + 0.58), trim_mat, bevel=0.02)
    cols = max(2, int(w // 2.5))
    for i in range(cols):
        px = -w * 0.5 + (i + 0.5) * (w / cols)
        p_box(bm, (w / cols - 0.65, 0.14, 0.68), (px, fy - 0.10, z0 + 0.60), MAT_CHIVA_YELLOW if style == "paisa" else MAT_STUCCO_WARM, bevel=0.02)

    # Door & Windows
    p_box(bm, (1.45, 0.18, 2.25), (0, fy - 0.06, z0 + 1.12), trim_mat, bevel=0.02)
    p_box(bm, (1.12, 0.16, 2.05), (0, fy - 0.10, z0 + 1.05), MAT_WOOD_PAISA, bevel=0.02)

    for fl in range(floors):
        wz = z0 + fl * fh + 1.75
        for i in range(cols):
            wx = -w * 0.5 + (i + 0.5) * (w / cols)
            if fl == 0 and abs(wx) < 1.25:
                continue
            p_box(bm, (1.22, 0.16, 1.38), (wx, fy - 0.06, wz), trim_mat, bevel=0.02)
            p_box(bm, (0.90, 0.14, 1.06), (wx, fy - 0.10, wz), MAT_GLASS_TOON, bevel=0.01)

    if balcony and floors >= 2:
        bz = z0 + fh + 0.12
        p_box(bm, (w * 0.82, 1.15, 0.18), (0, fy - 0.55, bz), MAT_WOOD_PAISA, bevel=0.02)
        p_box(bm, (w * 0.82, 0.12, 0.92), (0, fy - 1.08, bz + 0.50), trim_mat, bevel=0.02)
        if style in ("cartagena", "paisa", "cafetera"):
            # Cascading pink Bougainvillea / Geranium flower boxes!
            for sx in (-1, 0, 1):
                p_ico(bm, 0.48, (sx * w * 0.25, fy - 1.18, bz + 0.85), MAT_MARIMONDA_MAG if style == "cartagena" else MAT_ORCHID_PURPLE, subdiv=1, scale_xyz=(1.3, 0.8, 0.85), seed=seed + sx)

    if style == "comuna13":
        # Flat concrete roof + Blue Rotoplas water tank + Graffiti mural shapes!
        p_box(bm, (w + 0.4, d + 0.4, 0.22), (0, 0, z0 + H + 0.11), MAT_TATACOA_GREY, bevel=0.03)
        p_cyl(bm, 0.72, 0.72, 1.35, (w * 0.24, 0.4, z0 + H + 0.88), MAT_MILLOS_BLUE, segs=12)
        p_sphere(bm, (1.4, 0.10, 0.95), (-w * 0.16, fy - 0.09, z0 + fh + 1.5), MAT_MARIMONDA_CYN, segs=10, rings=7)
        p_sphere(bm, (0.95, 0.11, 0.65), (w * 0.14, fy - 0.10, z0 + fh + 1.4), MAT_MARIMONDA_MAG, segs=10, rings=7)
    else:
        p_gable_roof(bm, 0, 0, z0 + H + 0.05, w, d, 2.1, roof_mat, overhang=0.55)
        p_box(bm, (w + 1.15, 0.34, 0.24), (0, 0, z0 + H + 2.18), MAT_BARK_TRUNK, bevel=0.03)

    return bm


# ==============================================================================
# 3. REGIONAL COLOMBIAN TREES, PALMS, CACTI, FRAILEJONES & GUADUA
# ==============================================================================
def make_regional_tree(kind="guayacan", canopy_mat=MAT_CHIVA_YELLOW, trunk_mat=MAT_BARK_TRUNK, height=6.5, seed=10):
    rnd = random.Random(seed)
    bm = bmesh.new()

    if kind == "wax_palm":
        # Iconic 18-24m Quindío Wax Palm (Palma de Cera de Cocora)!
        pts = [(0, 0, 0), (rnd.uniform(-0.6, 0.6), rnd.uniform(-0.4, 0.4), height * 0.45), (rnd.uniform(-0.9, 0.9), 0, height)]
        p_tube(bm, pts, [0.42, 0.30, 0.22], MAT_PALM_TRUNK, sides=9)
        top = pts[-1]
        for k in range(11):
            a = 2 * math.pi * k / 11.0
            ca, sa = math.cos(a), math.sin(a)
            p_tube(bm, [(top[0], top[1], top[2]), (top[0] + ca * 1.8, top[1] + sa * 1.8, top[2] + 0.7), (top[0] + ca * 3.1, top[1] + sa * 3.1, top[2] - 0.6)], [0.16, 0.28, 0.05], canopy_mat, sides=6)
        return bm

    if kind == "coconut_palm":
        lean = rnd.uniform(0.9, 1.8)
        pts = [(0, 0, 0), (lean * 0.55, -0.3, height * 0.52), (lean, -0.5, height)]
        p_tube(bm, pts, [0.46, 0.32, 0.22], trunk_mat, sides=9)
        tx, ty, tz = pts[-1]
        for k in range(8):
            a = 2 * math.pi * k / 8.0
            ca, sa = math.cos(a), math.sin(a)
            p_box(bm, (0.65, 2.8, 0.10), (tx + ca * 1.45, ty + sa * 1.45, tz - 0.15), canopy_mat, rot_deg=(24, 0, math.degrees(a) - 90), taper_top=0.4)
        for c_i in range(3):
            ca = c_i * 2.1
            p_sphere(bm, 0.24, (tx + math.cos(ca) * 0.28, ty + math.sin(ca) * 0.28, tz - 0.22), MAT_CHOCO_GLAZE, segs=8, rings=6)
        return bm

    if kind == "mangrove":
        # Aquatic Mangrove with arched aerial stilt roots!
        p_cyl(bm, 0.48, 0.34, height * 0.55, (0, 0, height * 0.48), trunk_mat, segs=9)
        for k in range(6):
            a = 2 * math.pi * k / 6.0
            p_tube(bm, [(0, 0, height * 0.36), (math.cos(a) * 1.15, math.sin(a) * 1.15, height * 0.22), (math.cos(a) * 1.65, math.sin(a) * 1.65, 0.0)], [0.15, 0.12, 0.09], trunk_mat, sides=7)
        p_ico(bm, 2.4, (0, 0, height * 0.85), canopy_mat, subdiv=1, scale_xyz=(1.35, 1.25, 0.72), seed=seed)
        p_ico(bm, 1.6, (1.2, -0.6, height * 0.75), MAT_FOLIAGE_BRIGHT, subdiv=1, scale_xyz=(1.2, 1.1, 0.68), seed=seed + 3)
        return bm

    if kind == "guadua":
        # Cluster of 5 Colombian Guadua Bamboo culms with nodes & feathery canopy
        for k in range(5):
            a = 2 * math.pi * k / 5.0
            rx, ry = math.cos(a) * 0.55, math.sin(a) * 0.55
            ch = height * rnd.uniform(0.82, 1.12)
            p_tube(bm, [(rx, ry, 0), (rx * 1.4, ry * 1.4, ch * 0.55), (rx * 2.1, ry * 2.1, ch)], [0.18, 0.15, 0.10], MAT_GUADUA_GREEN, sides=8)
            p_ico(bm, 1.15, (rx * 2.2, ry * 2.2, ch + 0.3), MAT_FOLIAGE_BRIGHT if k % 2 else MAT_FOLIAGE_MID, subdiv=1, scale_xyz=(1.2, 1.2, 0.65), seed=seed + k)
        return bm

    if kind == "frailejon":
        # Andean Páramo Espeletia Frailejón rosette + golden flower crown
        p_ico(bm, 0.95, (0, 0, 0.35), MAT_GRANITE_PENOL, subdiv=1, scale_xyz=(1.2, 1.2, 0.45), flat_bottom=True, seed=seed)
        p_cyl(bm, 0.42, 0.36, height, (0, 0, height * 0.5 + 0.2), MAT_SADDLE_TAN, segs=10)
        top_z = height + 0.25
        for ring_i, (cnt, ang_p, bl_len) in enumerate([(12, 55, 0.95), (10, 25, 0.85), (7, -15, 0.68)]):
            for k in range(cnt):
                a = 2 * math.pi * k / cnt + ring_i * 0.3
                p_box(bm, (0.22, bl_len, 0.07), (math.cos(a) * bl_len * 0.48, math.sin(a) * bl_len * 0.48, top_z + ring_i * 0.14), MAT_FRAILEJON_VELVET, rot_deg=(ang_p, 0, math.degrees(a) - 90), taper_top=0.45)
        for k in range(5):
            a = 2 * math.pi * k / 5.0
            p_cyl(bm, 0.03, 0.025, 0.55, (math.cos(a) * 0.22, math.sin(a) * 0.22, top_z + 0.55), MAT_FRAILEJON_VELVET, segs=6)
            p_sphere(bm, 0.11, (math.cos(a) * 0.22, math.sin(a) * 0.22, top_z + 0.85), MAT_CHIVA_YELLOW, segs=8, rings=6)
        return bm

    if kind == "cactus":
        p_ico(bm, 0.85, (0, 0, 0.28), MAT_TATACOA_RED, subdiv=1, scale_xyz=(1.3, 1.2, 0.4), flat_bottom=True, seed=seed)
        p_cyl(bm, 0.36, 0.30, height, (0, 0, height * 0.5), MAT_FOLIAGE_MID, segs=10)
        p_sphere(bm, 0.30, (0, 0, height), MAT_FOLIAGE_MID, segs=10, rings=7)
        for sx, h_arm in [(-1, height * 0.45), (1, height * 0.58)]:
            p_tube(bm, [(sx * 0.25, 0, h_arm), (sx * 0.95, 0, h_arm + 0.15), (sx * 1.0, 0, h_arm + 1.35)], [0.24, 0.22, 0.20], MAT_FOLIAGE_MID, sides=9)
            p_sphere(bm, 0.14, (sx * 1.0, 0, h_arm + 1.48), MAT_SANTAFE_RED, segs=8, rings=6)
        return bm

    # Default Lush Broadleaf / Guayacán / Ceiba / Dividivi / Snowy Pine
    if kind == "pine_snow":
        p_cyl(bm, 0.42, 0.28, height * 0.35, (0, 0, height * 0.175), trunk_mat, segs=8)
        for tier in range(3):
            tz = height * (0.34 + tier * 0.22)
            r_b = (2.2 - tier * 0.52)
            p_cyl(bm, r_b, 0.18, height * 0.34, (0, 0, tz + height * 0.12), MAT_FOLIAGE_DEEP, segs=9, smooth=False)
            p_cyl(bm, r_b * 0.72, 0.15, height * 0.18, (0, 0, tz + height * 0.21), MAT_SNOW_ANDES, segs=9, smooth=False)
        return bm

    # Stylized rounded faceted tree (Ceiba / Guayacán / Dividivi / Sauce)
    wind_x = 1.6 if kind == "dividivi" else 0.0
    p_tube(bm, [(0, 0, 0), (wind_x * 0.4, 0, height * 0.35), (wind_x, 0, height * 0.65)], [0.58, 0.38, 0.26], trunk_mat, sides=9)
    p_ico(bm, 2.5, (wind_x * 1.2, 0, height * 0.85), canopy_mat, subdiv=1, scale_xyz=(1.35 + wind_x * 0.3, 1.2, 0.72), seed=seed)
    for k in range(3):
        a = 2 * math.pi * k / 3.0 + 0.4
        p_ico(bm, 1.55, (wind_x * 1.2 + math.cos(a) * 1.7, math.sin(a) * 1.5, height * 0.74 + (k % 2) * 0.4), canopy_mat, subdiv=1, scale_xyz=(1.2, 1.1, 0.68), seed=seed + k + 1)
    return bm


# ==============================================================================
# 4. MARIO KART HAZARDS, TURBO JUMP RAMPS, VEHICLES & CULTURAL PROPS
# ==============================================================================
def make_mario_kart_hazard(kind="thwomp", body_mat=MAT_GRANITE_PENOL, acc_mat=MAT_MUISCA_GOLD, scale=1.0):
    s = scale
    bm = bmesh.new()
    if kind == "thwomp":
        # San Agustín Megalithic Fanged Thwomp Crusher!
        p_box(bm, (2.4 * s, 1.6 * s, 3.0 * s), (0, 0, 1.5 * s), body_mat, bevel=0.10 * s)
        p_box(bm, (2.65 * s, 1.8 * s, 0.45 * s), (0, 0, 2.85 * s), acc_mat, bevel=0.05 * s)
        add_toon_eyes(bm, (0, -0.78 * s, 2.1 * s), 0.52 * s, -0.08 * s, 0.0, eye_r=0.22 * s, glow_mat=MAT_EMERALD_GLOW)
        # Jaguar fangs!
        for sx in (-0.48, 0.48):
            p_cyl(bm, 0.16 * s, 0.02 * s, 0.48 * s, (sx * s, -0.82 * s, 1.15 * s), MAT_PURE_WHITE, segs=6, rot_deg=(180, 0, 0))
    elif kind == "pendulum":
        # Swinging Golden Tumbaga Axe / Emerald Pendulum
        for sx in (-1, 1):
            p_cyl(bm, 0.48 * s, 0.38 * s, 6.2 * s, (sx * 3.6 * s, 0, 3.1 * s), body_mat, segs=10, smooth=False)
        p_cyl(bm, 0.30 * s, 0.30 * s, 8.0 * s, (0, 0, 6.0 * s), acc_mat, segs=10, rot_deg=(0, 90, 0))
        p_cyl(bm, 0.12 * s, 0.12 * s, 3.8 * s, (0, 0, 4.1 * s), MAT_MATTE_CHARCOAL, segs=8)
        p_cyl(bm, 1.6 * s, 1.6 * s, 0.36 * s, (0, 0, 2.0 * s), acc_mat, segs=16, rot_deg=(90, 0, 0))
        p_sphere(bm, 0.45 * s, (0, -0.22 * s, 2.0 * s), MAT_EMERALD_GLOW, segs=10, rings=8)
    elif kind == "sweeper":
        # Spinning 4-Arm Mill / Waterwheel / Guadua Sweeper
        p_cyl(bm, 0.85 * s, 0.72 * s, 2.2 * s, (0, 0, 1.1 * s), body_mat, segs=12)
        p_sphere(bm, 0.65 * s, (0, 0, 2.35 * s), acc_mat, segs=10, rings=8)
        for k in range(4):
            ang = k * 90.0
            rad_a = math.radians(ang)
            p_cyl(bm, 0.18 * s, 0.16 * s, 3.6 * s, (math.cos(rad_a) * 1.9 * s, math.sin(rad_a) * 1.9 * s, 1.15 * s), acc_mat, segs=8, rot_deg=(0, 90, ang))
            p_box(bm, (0.35 * s, 0.95 * s, 0.65 * s), (math.cos(rad_a) * 3.4 * s, math.sin(rad_a) * 3.4 * s, 1.15 * s), MAT_HAZARD_STRIPE, rot_deg=(0, 0, ang))
    elif kind == "cannon":
        # Colonial Pirate / Tejo Explosive Cannon with glowing fuse & muzzle flash!
        p_box(bm, (1.5 * s, 2.2 * s, 0.75 * s), (0, 0, 0.48 * s), MAT_WOOD_PAISA, bevel=0.05 * s)
        for sx in (-1, 1):
            for sy in (-0.65, 0.65):
                p_cyl(bm, 0.42 * s, 0.42 * s, 0.22 * s, (sx * 0.84 * s, sy * s, 0.42 * s), MAT_BARK_TRUNK, segs=12, rot_deg=(0, 90, 0))
        p_cyl(bm, 0.48 * s, 0.36 * s, 2.6 * s, (0, -0.35 * s, 1.25 * s), MAT_MATTE_CHARCOAL, segs=14, rot_deg=(72, 0, 0))
        p_sphere(bm, 0.35 * s, (0, -1.75 * s, 1.72 * s), MAT_FIRE_CORE, segs=10, rings=8)
    elif kind == "carnivorous_plant":
        # Giant Amazonian / Tropical Snapper Plant (Piraña Bromelia)!
        p_cyl(bm, 0.95 * s, 0.80 * s, 0.65 * s, (0, 0, 0.32 * s), MAT_BARK_TRUNK, segs=10)
        for k in range(6):
            a = 2 * math.pi * k / 6.0
            add_grass_blade(bm, (math.cos(a) * 0.4 * s, math.sin(a) * 0.4 * s, 0.5 * s), 1.1 * s, 0.45 * s, (math.cos(a) * 0.9 * s, math.sin(a) * 0.9 * s), MAT_FOLIAGE_MID)
        p_tube(bm, [(0, 0.3 * s, 0.6 * s), (0, 0.5 * s, 1.6 * s), (0, -0.1 * s, 2.35 * s)], [0.26 * s, 0.22 * s, 0.28 * s], MAT_FOLIAGE_DEEP, sides=9)
        p_sphere(bm, (0.85 * s, 0.95 * s, 0.72 * s), (0, -0.45 * s, 2.45 * s), MAT_MACARENIA_RED, segs=12, rings=9)
        for sx in (-0.45, -0.15, 0.15, 0.45):
            p_cyl(bm, 0.09 * s, 0.01 * s, 0.32 * s, (sx * s, -1.18 * s, 2.32 * s), MAT_PURE_WHITE, segs=6, rot_deg=(140, 0, 0))
    elif kind == "minecart":
        # Wario-style Muzo Emerald / Zipaquirá Salt Minecart on Rails!
        for sx in (-0.55, 0.55):
            p_box(bm, (0.14 * s, 4.2 * s, 0.14 * s), (sx * s, 0, 0.12 * s), MAT_CHROME)
        for k in range(6):
            p_box(bm, (1.6 * s, 0.24 * s, 0.08 * s), (0, (-1.75 + k * 0.7) * s, 0.04 * s), MAT_WOOD_PAISA)
        p_box(bm, (1.45 * s, 2.1 * s, 1.05 * s), (0, 0, 0.92 * s), MAT_MATTE_CHARCOAL, taper_top=1.18, bevel=0.05 * s)
        for sx in (-0.65, 0.65):
            for sy in (-0.62, 0.62):
                p_cyl(bm, 0.28 * s, 0.28 * s, 0.14 * s, (sx * s, sy * s, 0.32 * s), MAT_CHROME, segs=12, rot_deg=(0, 90, 0))
        for k in range(4):
            p_ico(bm, 0.38 * s, ((-0.3 + (k % 2) * 0.6) * s, (-0.4 + (k // 2) * 0.8) * s, 1.52 * s), acc_mat, subdiv=0)
    elif kind == "ramp":
        # Smooth Drivable Turbo Jump Ramp (4.8m wide x 5.6m long x 1.35m launch height, rises towards -Y forward!)
        b = bmesh.new()
        hw, hl, h_top = 2.4 * s, 2.8 * s, 1.35 * s
        v = [b.verts.new(p) for p in [
            (-hw, hl, 0.0), (hw, hl, 0.0),          # Entry flush on road (Z = 0.00m -> zero snag!)
            (hw, -hl, 0.0), (-hw, -hl, 0.0),        # Front base
            (-hw, -hl, h_top), (hw, -hl, h_top),    # Launch lip at -Y
        ]]
        for fi in [(0, 1, 5, 4), (3, 2, 5, 4), (0, 4, 3), (1, 2, 5), (0, 3, 2, 1)]:
            b.faces.new([v[i] for i in fi])
        from kw_500props_core import _stamp
        _stamp(bm, b, body_mat, smooth=False)
        # Glowing turbo chevrons on ramp deck
        pitch = math.degrees(math.atan2(h_top, 2.0 * hl))
        for k in range(3):
            t = 0.25 + k * 0.26
            yy = hl - t * (2.0 * hl)
            zz = t * h_top + 0.04 * s
            p_box(bm, (hw * 1.4, 0.45 * s, 0.06 * s), (0, yy, zz), acc_mat, rot_deg=(pitch, 0, 0))
    return bm


def make_regional_vehicle_or_cart(kind="yipao", main_mat=MAT_YIPAO_GREEN, acc_mat=MAT_CHIVA_YELLOW):
    bm = bmesh.new()
    if kind == "boat":
        p_box(bm, (2.1, 5.4, 0.72), (0, 0, 0.42), main_mat, taper_top=1.18, bevel=0.08)
        p_cyl(bm, 0.95, 0.12, 1.6, (0, -3.3, 0.52), main_mat, segs=8, rot_deg=(82, 0, 0), smooth=False)
        for sx in (-0.88, 0.88):
            for sy in (-1.5, 1.5):
                p_cyl(bm, 0.06, 0.06, 1.55, (sx, sy, 1.45), MAT_CHROME, segs=6)
        p_box(bm, (2.15, 3.6, 0.14), (0, 0, 2.25), acc_mat, bevel=0.03)
    elif kind == "cart":
        p_box(bm, (1.5, 2.2, 0.95), (0, 0, 0.75), main_mat, bevel=0.05)
        for sx in (-0.82, 0.82):
            p_cyl(bm, 0.42, 0.42, 0.14, (sx, 0, 0.42), MAT_WOOD_PAISA, segs=12, rot_deg=(0, 90, 0))
        p_cyl(bm, 0.06, 0.06, 2.2, (0, 0, 2.1), MAT_CHROME, segs=8)
        p_cyl(bm, 1.65, 0.12, 0.65, (0, 0, 3.15), acc_mat, segs=10, smooth=False)
        for k in range(5):
            p_sphere(bm, 0.22, (-0.4 + k * 0.2, -0.3 + (k % 2) * 0.5, 1.38), [MAT_SANTAFE_RED, MAT_CHIVA_YELLOW, MAT_PLANTAIN_GREEN][k % 3], segs=8, rings=6)
    else:
        # Parked Willys Yipao / Motochiva / TukTuk / Truck
        p_box(bm, (1.95, 3.8, 0.85), (0, 0, 0.75), main_mat, bevel=0.08)
        p_box(bm, (1.85, 2.0, 1.05), (0, 0.45, 1.65), acc_mat, bevel=0.08)
        p_box(bm, (1.65, 0.12, 0.68), (0, -0.58, 1.68), MAT_GLASS_TOON)
        for sx in (-0.98, 0.98):
            for sy in (-1.2, 1.2):
                p_cyl(bm, 0.42, 0.42, 0.28, (sx, sy, 0.42), MAT_TIRE_RUBBER, segs=12, rot_deg=(0, 90, 0))
            p_sphere(bm, 0.16, (sx * 0.65, -1.92, 0.85), MAT_HEADLIGHT, segs=8, rings=6)
        if kind == "yipao":
            # Stacked Café de Colombia sacks + plantains on roof!
            for k in range(3):
                p_sphere(bm, (0.65, 0.42, 0.32), (0, 0.45, 2.35 + k * 0.44), MAT_BURLAP_CAFE, segs=9, rings=7)
    return bm


def make_destructible_stack(mat_a=MAT_WOOD_PAISA, mat_b=MAT_BURLAP_CAFE, shape="crates"):
    bm = bmesh.new()
    coords = [(-0.55, 0, 0.42), (0.55, 0, 0.42), (0, 0.55, 0.42), (0, 0, 1.22)]
    for idx, (cx, cy, cz) in enumerate(coords):
        m = mat_a if idx % 2 == 0 else mat_b
        if shape == "pots":
            p_sphere(bm, (0.44, 0.44, 0.46), (cx, cy, cz), m, segs=10, rings=8)
            p_torus(bm, 0.24, 0.07, (cx, cy, cz + 0.42), MAT_CHIVA_YELLOW, maj_seg=10, min_seg=6)
        elif shape == "barrels":
            p_cyl(bm, 0.40, 0.42, 0.84, (cx, cy, cz), m, segs=10)
            p_torus(bm, 0.42, 0.04, (cx, cy, cz + 0.2), MAT_MATTE_CHARCOAL, maj_seg=10, min_seg=5)
        else:
            p_box(bm, (0.86, 0.86, 0.82), (cx, cy, cz), m, bevel=0.05)
    return bm


def make_lantern_or_barrier(kind="lantern", post_mat=MAT_MATTE_CHARCOAL, glow_mat=MAT_HEADLIGHT):
    bm = bmesh.new()
    if kind == "lantern":
        p_cyl(bm, 0.35, 0.25, 0.45, (0, 0, 0.225), post_mat, segs=10)
        p_cyl(bm, 0.10, 0.08, 3.8, (0, 0, 2.1), post_mat, segs=8)
        p_tube(bm, [(0, 0, 3.9), (0, -0.45, 4.25), (0, -0.85, 4.05)], [0.08, 0.07, 0.06], post_mat, sides=7)
        p_sphere(bm, (0.28, 0.28, 0.36), (0, -0.85, 3.72), glow_mat, segs=10, rings=8)
        p_cyl(bm, 0.38, 0.05, 0.25, (0, -0.85, 4.10), post_mat, segs=8)
    else:
        # 4.2m Modular Regional Guardrail Barrier
        for sx in (-1.75, 0.0, 1.75):
            p_box(bm, (0.36, 0.42, 1.15), (sx, 0, 0.575), post_mat, bevel=0.04)
        p_box(bm, (4.2, 0.24, 0.34), (0, 0, 0.85), glow_mat, bevel=0.04)
        p_box(bm, (4.2, 0.24, 0.28), (0, 0, 0.40), glow_mat, bevel=0.04)
    return bm
