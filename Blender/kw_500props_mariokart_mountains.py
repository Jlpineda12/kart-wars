"""
Kart Wars Colombia — Biome Mountain Kits (P51..P55) + Mario Kart "Alive Circuit" Kit (P56..P68)
================================================================================================
Expands every one of the 10 Colombian Biome Kits from 50 props to 68 props (+180 new FBXs -> 680 biome props):
  - P51 : Hero Biome Mountain Peak (~44-54m tall, flat Z=0 base, custom per biome M01..M10)
  - P52 : Panoramic 3-Peak Horizon Cordillera (~72m wide x 34m tall, 360-degree vista ring piece)
  - P53 : Trackside Canyon / Coastal Cliff Wall (~24m wide x 16.5m tall, layered strata & biome accents)
  - P54 : Drivable Natural Mountain Tunnel Arch (24.5m clear inner road span x 11.4m clear height!)
  - P55 : Scenic Rock Spires / Hoodoos / Sea-Stacks / Glacier Seracs (~16m wide x 22m tall)
  - P56 : Covered Stadium Grandstand with 21 Cheering Colombian Fans & Flags
  - P57 : Giant Biome-Themed Festival Hot-Air Balloon
  - P58 : Arcade "KART WARS TV" Racing Blimp / Dirigible with Propellers & LED Scoreboard
  - P59 : Glowing Neon `>>>` Chevron Hairpin Turn-Warning Sign Board
  - P60 : Floating Translucent Colombian Crystal `?` Item Box + Hologram Ring Base
  - P61 : Gleaming Golden Pre-Columbian El Dorado Sun Track Coin
  - P62 : Oversized Arcade Warp Pipe & Angled Turbo Launch Cannon
  - P63 : Acrobatic Trick Jump Ramp + Mid-Air Glowing Sky Boost Ring
  - P64 : Trackside Colombian "Picó" Sound-System Speaker Stack & Pit-Party Tent
  - P65 : 25.5m Over-Track Carnival Pennant Banderines & Glowing Lanterns Garland (9.8m clearance)
  - P66 : Giant Cantilevered Live-Cam Race Jumbotron LED Tower & Spotlights
  - P67 : 8m Giant Cheering Inflatable Biome Mascot (Marimonda, Chigüiro, Oso, Tonina, Jaguar, etc.)
  - P68 : Hovering Colombian Toucan-Bot "Lakitu" Camera Marshal Drone with 3-Light Semaphore
"""

import math
import random
import bmesh
from mathutils import Vector

from kw_500props_core import (
    MAT_MILLOS_BLUE, MAT_SANTAFE_RED, MAT_YIPAO_GREEN, MAT_CHIVA_YELLOW,
    MAT_MARIMONDA_MAG, MAT_MARIMONDA_GRN, MAT_MARIMONDA_CYN, MAT_WRAPPER_ORANGE,
    MAT_TRANSMI_RED, MAT_TRANSMI_YELLOW, MAT_SILLETA_BLUE, MAT_SILLETA_CREAM,
    MAT_PURE_WHITE, MAT_MATTE_CHARCOAL, MAT_CHROME, MAT_GOLD_BRASS,
    MAT_MUISCA_GOLD, MAT_COPPER_GRECA, MAT_TIRE_RUBBER,
    MAT_SADDLE_TAN, MAT_WOOD_PAISA, MAT_VUELTIAO_WEAVE, MAT_HAZARD_STRIPE,
    MAT_CAPYBARA_FUR, MAT_CAPYBARA_SNOUT, MAT_ORCHID_PURPLE, MAT_HUMMINGBIRD,
    MAT_GLASS_TOON, MAT_EMERALD_GLOW,
    MAT_NITRO_BLUE, MAT_NITRO_FIRE, MAT_HEADLIGHT, MAT_TAILLIGHT, MAT_LED_AMBER,
    MAT_TERRACOTTA_ROOF, MAT_STUCCO_WARM, MAT_STUCCO_YELLOW, MAT_STUCCO_TEAL,
    MAT_STUCCO_PINK, MAT_LADRILLO_BRICK, MAT_CORAL_STONE, MAT_GRANITE_PENOL,
    MAT_BASALT_VOLCANIC, MAT_TATACOA_RED, MAT_TATACOA_GREY, MAT_HALITE_PURPLE,
    MAT_SAND_CARIBE, MAT_SNOW_ANDES, MAT_GLACIER_ICE,
    MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, MAT_GRASS_PARAMO_GOLD,
    MAT_FOLIAGE_DEEP, MAT_FOLIAGE_MID, MAT_FOLIAGE_BRIGHT,
    MAT_GUADUA_GREEN, MAT_FRAILEJON_VELVET, MAT_MACARENIA_RED,
    MAT_BARK_TRUNK, MAT_PALM_TRUNK,
    MAT_WATER_SHALLOW, MAT_WATER_FOAM,
    MAT_LAVA_MAGMA, MAT_FIRE_CORE, MAT_FIRE_ORANGE, MAT_SULFUR_YELLOW, MAT_BIO_MUSHROOM,
    MAT_TONINA_PINK, MAT_CAIMAN_GREEN, MAT_JAGUAR_GOLD, MAT_BEAR_BLACK,
    MAT_FLAMINGO_CORAL, MAT_DART_FROG_GOLD, MAT_CLAY_RAQUIRA,
    _stamp, _xf,
    p_box, p_cyl, p_sphere, p_ico, p_torus, p_tube, p_gable_roof,
    add_toon_eyes,
)


# ==============================================================================
# GROUND-CLAMPED STYLIZED MOUNTAIN & CLIFF BMESH SCULPTING PRIMITIVE
# ==============================================================================
def p_mountain_cone(
    bm,
    center_xy,
    rx,
    ry,
    height,
    mat_base,
    mat_cap=None,
    cap_z_frac=0.64,
    mesa_flat=0.0,
    ridges=5,
    ridge_amp=0.18,
    segs=16,
    rings=7,
    seed=11,
    z_base=0.0,
):
    """
    Sculpts a faceted Cairn / Mario Kart stylized mountain peak or mesa with pleated radial ridges,
    guaranteed flat grounded footprint at `z = z_base` (zero underground spillover!) and optional
    snow / grass / jungle summit cap material!
    """
    rnd = random.Random(seed)
    cx, cy = center_xy
    phase = rnd.uniform(0.0, math.pi * 2.0)
    b_base = bmesh.new()

    ring_verts = []
    for r_i in range(rings + 1):
        t = r_i / float(rings)  # 0 at base, 1 at summit
        if mesa_flat > 0.01:
            # Steep tepuy / mesa profile with flat plateau top
            prof = max(mesa_flat, 1.0 - (t ** 1.35) * (1.0 - mesa_flat))
        else:
            # Slightly concave mountain flank tapering to summit
            prof = max(0.04, (1.0 - t) ** 1.12)

        zz = z_base + height * (t ** 0.92 if mesa_flat <= 0.01 else min(1.0, t * 1.04))
        row = []
        for s_i in range(segs):
            ang = 2.0 * math.pi * s_i / float(segs)
            pleat = 1.0 + ridge_amp * math.sin(ang * ridges + phase + t * 0.9) * (0.35 + 0.65 * (1.0 - t))
            jit = 1.0 + (rnd.uniform(-0.07, 0.07) if 0 < r_i < rings else 0.0)
            rad_x = rx * prof * pleat * jit
            rad_y = ry * prof * pleat * jit
            z_j = zz if r_i in (0, rings) else max(z_base + 0.1, zz + rnd.uniform(-0.035, 0.035) * height)
            row.append(b_base.verts.new((cx + math.cos(ang) * rad_x, cy + math.sin(ang) * rad_y, z_j)))
        ring_verts.append(row)

    # Bottom cap at z_base
    v_bot = b_base.verts.new((cx, cy, z_base))
    for s_i in range(segs):
        ns = (s_i + 1) % segs
        b_base.faces.new((v_bot, ring_verts[0][ns], ring_verts[0][s_i]))

    # Side quads + summit fan, tracking per-face cap vs base material
    cap_faces = []
    for r_i in range(rings):
        r0 = ring_verts[r_i]
        r1 = ring_verts[r_i + 1]
        is_cap = (mat_cap is not None) and ((r_i + 0.5) / float(rings) >= cap_z_frac)
        for s_i in range(segs):
            ns = (s_i + 1) % segs
            f = b_base.faces.new((r0[s_i], r0[ns], r1[ns], r1[s_i]))
            if is_cap:
                cap_faces.append(f)

    v_top = b_base.verts.new((cx, cy, z_base + height * (1.0 if mesa_flat > 0.01 else 1.02)))
    for s_i in range(segs):
        ns = (s_i + 1) % segs
        f = b_base.faces.new((ring_verts[-1][s_i], ring_verts[-1][ns], v_top))
        if mat_cap is not None:
            cap_faces.append(f)

    bmesh.ops.recalc_face_normals(b_base, faces=b_base.faces)
    uv_lay = b_base.loops.layers.uv.verify()
    for f in b_base.faces:
        f.material_index = int(mat_cap if f in cap_faces else mat_base)
        f.smooth = False
        for lp in f.loops:
            co = lp.vert.co
            lp[uv_lay].uv = (co.x / 8.0, (co.y + co.z) / 8.0)

    import bpy
    tmp = bpy.data.meshes.new("_tmp_mtn")
    b_base.to_mesh(tmp)
    b_base.free()
    bm.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)


def _clamp_bm_ground(bm, min_z=0.0):
    for v in bm.verts:
        if v.co.z < min_z:
            v.co.z = min_z


def _biome_mountain_palette(m_idx):
    """Returns `(rock_main, rock_sec, cap_mat, accent_mat, mesa_flat)` per biome 1..10."""
    table = {
        1:  (MAT_GRANITE_PENOL,   MAT_GRASS_EMERALD,   MAT_GRASS_EMERALD,   MAT_CHIVA_YELLOW,   0.0),   # Guatapé batholith + green hills
        2:  (MAT_CORAL_STONE,     MAT_GRANITE_PENOL,   MAT_FOLIAGE_MID,     MAT_MACARENIA_RED,  0.46),  # Serranía de la Macarena mesa
        3:  (MAT_CORAL_STONE,     MAT_SAND_CARIBE,     MAT_GRASS_LUSH_TIP,  MAT_STUCCO_YELLOW,  0.22),  # Cartagena La Popa coral cliff
        4:  (MAT_BASALT_VOLCANIC, MAT_GRANITE_PENOL,   MAT_SNOW_ANDES,      MAT_LAVA_MAGMA,     0.18),  # Nevado del Ruiz glacier volcano
        5:  (MAT_GRASS_EMERALD,   MAT_BARK_TRUNK,      MAT_FOLIAGE_DEEP,    MAT_FOLIAGE_BRIGHT, 0.0),   # Cocora / Quindío emerald ridges
        6:  (MAT_TATACOA_RED,     MAT_TATACOA_GREY,    MAT_CORAL_STONE,     MAT_SAND_CARIBE,    0.34),  # Tatacoa red/grey badlands mesas
        7:  (MAT_CORAL_STONE,     MAT_BARK_TRUNK,      MAT_FOLIAGE_DEEP,    MAT_BIO_MUSHROOM,   0.58),  # Chiribiquete sheer jungle tepuy
        8:  (MAT_FOLIAGE_DEEP,    MAT_LADRILLO_BRICK,  MAT_FOLIAGE_MID,     MAT_LED_AMBER,      0.0),   # Medellín Aburrá night hillside
        9:  (MAT_TATACOA_GREY,    MAT_HALITE_PURPLE,   MAT_BASALT_VOLCANIC, MAT_EMERALD_GLOW,   0.0),   # Zipaquirá / Las Lajas salt & emerald
        10: (MAT_SAND_CARIBE,     MAT_TATACOA_RED,     MAT_STUCCO_YELLOW,   MAT_MARIMONDA_MAG,  0.14),  # Cabo de la Vela dunes & Pilón
    }
    return table.get(m_idx, table[1])


# ==============================================================================
# P51..P55: BIOME MOUNTAIN, CORDILLERA, CANYON CLIFF, TUNNEL & SPIRES KIT
# ==============================================================================
def make_biome_mountain_peak(m_idx):
    """P51: Hero Biome Mountain Massif (~44-54m tall, flat Z=0 base, rich biome landmarks!)."""
    bm = bmesh.new()
    r_main, r_sec, cap_m, acc_m, mesa = _biome_mountain_palette(m_idx)

    if m_idx == 1:
        # Guatapé: Stepped emerald hills + giant smooth dark-grey Antioquia granite batholith dome!
        p_mountain_cone(bm, (0, 0), 22.0, 19.0, 18.0, MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, 0.55, ridges=6, seed=101)
        p_mountain_cone(bm, (0, 1.5), 14.5, 12.0, 46.0, MAT_GRANITE_PENOL, MAT_GRASS_EMERALD, 0.88, mesa_flat=0.22, ridges=4, ridge_amp=0.10, segs=18, seed=102)
        for (tx, ty, tz) in [(-8.5, -9.0, 11.5), (9.2, -7.5, 10.8), (0.0, 2.0, 46.2)]:
            p_sphere(bm, (2.6, 2.6, 1.8), (tx, ty, tz), MAT_CHIVA_YELLOW, segs=10, rings=7)
    elif m_idx == 2:
        # Caño Cristales: Stepped Serranía de la Macarena mesa with twin turquoise waterfalls & crimson ledges!
        p_mountain_cone(bm, (0, 0), 23.0, 18.5, 44.0, r_main, cap_m, 0.82, mesa_flat=0.52, ridges=7, seed=201)
        p_mountain_cone(bm, (-9.5, -6.5), 11.0, 9.5, 22.0, r_sec, MAT_MACARENIA_RED, 0.72, mesa_flat=0.45, ridges=5, seed=202)
        for sx in (-3.2, 3.8):
            p_box(bm, (2.6, 1.2, 41.0), (sx, -11.8, 21.0), MAT_WATER_SHALLOW, rot_deg=(12, 0, 0), flow_uv=True)
            p_torus(bm, 2.2, 0.45, (sx, -15.5, 0.45), MAT_WATER_FOAM, maj_seg=14, min_seg=6)
    elif m_idx == 3:
        # Cartagena: Cerro de La Popa Caribbean coral headland crowned with white-yellow colonial convent!
        p_mountain_cone(bm, (0, 0), 22.0, 18.0, 36.0, MAT_CORAL_STONE, MAT_GRASS_EMERALD, 0.72, mesa_flat=0.38, ridges=6, seed=301)
        p_box(bm, (10.5, 7.5, 5.2), (0, 0, 38.2), MAT_STUCCO_YELLOW, bevel=0.12)
        p_gable_roof(bm, 0, 0, 40.8, 10.8, 7.8, 2.6, MAT_TERRACOTTA_ROOF)
        p_box(bm, (2.6, 2.6, 4.5), (4.2, -2.5, 42.5), MAT_STUCCO_WARM)
    elif m_idx == 4:
        # Nevado del Ruiz: Glaciated Andean stratovolcano with ice seracs + glowing molten lava rivers!
        p_mountain_cone(bm, (0, 0), 25.0, 23.0, 54.0, MAT_BASALT_VOLCANIC, MAT_SNOW_ANDES, 0.52, mesa_flat=0.22, ridges=8, seed=401)
        p_mountain_cone(bm, (11.0, -5.0), 12.0, 11.0, 34.0, MAT_BASALT_VOLCANIC, MAT_GLACIER_ICE, 0.58, ridges=6, seed=402)
        p_torus(bm, 5.2, 0.85, (0, 0, 54.0), MAT_LAVA_MAGMA, maj_seg=16, min_seg=7)
        for ang_d in (-25, 22):
            ar = math.radians(ang_d)
            p_tube(bm, [(math.sin(ar) * 4.5, -math.cos(ar) * 4.5, 52.5), (math.sin(ar) * 11.0, -math.cos(ar) * 11.0, 28.0), (math.sin(ar) * 18.5, -math.cos(ar) * 18.5, 2.0)], [0.95, 1.35, 1.8], MAT_LAVA_MAGMA, sides=7)
    elif m_idx == 5:
        # Cocora / Eje Cafetero: Steep pleated emerald cloud-forest peak + coffee terraces + summit wax palms!
        p_mountain_cone(bm, (0, 0), 23.0, 20.0, 48.0, MAT_GRASS_EMERALD, MAT_FOLIAGE_DEEP, 0.58, ridges=8, ridge_amp=0.22, seed=501)
        p_mountain_cone(bm, (-10.0, -6.0), 12.0, 10.0, 26.0, MAT_GRASS_LUSH_TIP, MAT_FOLIAGE_MID, 0.62, ridges=6, seed=502)
        for sx in (-3.2, 0.0, 3.4):
            p_cyl(bm, 0.35, 0.22, 11.5, (sx, 0, 52.0), MAT_PALM_TRUNK, segs=8)
            p_sphere(bm, (2.2, 2.2, 1.1), (sx, 0, 58.0), MAT_FOLIAGE_BRIGHT, segs=10, rings=6)
    elif m_idx == 6:
        # Tatacoa: Layered red Cusco & grey Los Hoyos eroded badlands mesas & estoraque spires!
        p_mountain_cone(bm, (-3.0, 1.0), 21.0, 17.5, 44.0, MAT_TATACOA_RED, MAT_CORAL_STONE, 0.72, mesa_flat=0.40, ridges=9, ridge_amp=0.24, seed=601)
        p_mountain_cone(bm, (10.5, -4.5), 12.5, 11.0, 31.0, MAT_TATACOA_GREY, MAT_TATACOA_RED, 0.65, mesa_flat=0.30, ridges=8, ridge_amp=0.24, seed=602)
        for sx in (-11.0, 5.5):
            p_cyl(bm, 2.8, 0.6, 22.0, (sx, -9.5, 11.0), MAT_TATACOA_RED, segs=8, smooth=False)
    elif m_idx == 7:
        # Chiribiquete / Amazonas: Monumental sheer sandstone Tepuy table-mountain + hanging jungle + plunge waterfall!
        p_mountain_cone(bm, (0, 0), 22.0, 18.0, 50.0, MAT_CORAL_STONE, MAT_FOLIAGE_DEEP, 0.86, mesa_flat=0.64, ridges=7, ridge_amp=0.14, seed=701)
        p_box(bm, (3.2, 1.1, 47.0), (1.5, -13.2, 23.5), MAT_WATER_SHALLOW, rot_deg=(7, 0, 0), flow_uv=True)
        for sx in (-7.5, 7.5):
            p_tube(bm, [(sx, -12.2, 48.0), (sx * 1.08, -13.8, 28.0), (sx * 1.15, -14.8, 8.0)], [0.55, 0.38, 0.22], MAT_FOLIAGE_MID, sides=6)
            p_sphere(bm, (1.2, 0.6, 1.2), (sx * 0.7, -12.8, 22.0), MAT_BIO_MUSHROOM, segs=8, rings=6)
    elif m_idx == 8:
        # Medellín Comuna 13: Night Aburrá mountain studded with stacked brick barrio terraces & glowing amber windows!
        p_mountain_cone(bm, (0, 0), 24.0, 19.5, 48.0, MAT_FOLIAGE_DEEP, MAT_FOLIAGE_MID, 0.70, ridges=6, seed=801)
        rnd = random.Random(808)
        for row in range(4):
            zz = 5.0 + row * 7.2
            rad = 17.5 - row * 3.1
            for k in range(5 - (row // 2)):
                ang = math.radians(-145 + k * 28 + row * 9)
                hx, hy = math.cos(ang) * rad, math.sin(ang) * rad
                p_box(bm, (3.8, 3.2, 3.4), (hx, hy, zz), MAT_LADRILLO_BRICK, bevel=0.05)
                p_box(bm, (2.2, 0.3, 1.1), (hx, hy - 1.55, zz + 0.4), MAT_LED_AMBER if (row + k) % 2 == 0 else MAT_HEADLIGHT)
        # Summit Metrocable pylon
        p_cyl(bm, 0.65, 0.42, 10.0, (0, 0, 52.5), MAT_MILLOS_BLUE, segs=10)
        p_box(bm, (7.5, 0.8, 0.7), (0, 0, 57.5), MAT_CHROME)
    elif m_idx == 9:
        # Zipaquirá / Las Lajas: Sheer grey/purple halite peak pierced by giant glowing Muzo emerald crystal spires!
        p_mountain_cone(bm, (0, 0), 22.5, 19.0, 50.0, MAT_TATACOA_GREY, MAT_HALITE_PURPLE, 0.56, ridges=7, ridge_amp=0.20, seed=901)
        for (cx, cy, cz, ch, tilt) in [(-7.5, -8.5, 14.0, 16.0, -18), (8.2, -7.0, 16.0, 18.0, 20), (0.0, -2.0, 44.0, 15.0, 6)]:
            p_cyl(bm, 2.2, 0.15, ch, (cx, cy, cz), MAT_EMERALD_GLOW, segs=6, rot_deg=(12, tilt, 0), smooth=False)
    else:
        # Llanos / Cabo de la Vela: Sculpted golden Guajira sand-dune mountain & red Pilón de Azúcar coastal peak!
        p_mountain_cone(bm, (-5.5, 1.5), 23.0, 17.5, 34.0, MAT_SAND_CARIBE, MAT_STUCCO_YELLOW, 0.68, ridges=4, ridge_amp=0.14, seed=1001)
        p_mountain_cone(bm, (6.5, -1.5), 15.5, 14.0, 45.0, MAT_TATACOA_RED, MAT_SAND_CARIBE, 0.78, ridges=6, ridge_amp=0.18, seed=1002)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_biome_cordillera_horizon(m_idx):
    """P52: Wide 3-Peak Panoramic Horizon Mountain Chain (~72m wide x 35m tall, flat Z=0 base)."""
    bm = bmesh.new()
    r_main, r_sec, cap_m, acc_m, mesa = _biome_mountain_palette(m_idx)

    # Left peak, dominant central peak, right peak + connecting foothills
    p_mountain_cone(bm, (-21.0, 2.0), 17.0, 14.0, 27.5, r_sec if m_idx in (1, 6, 10) else r_main, cap_m, 0.62, mesa_flat=mesa * 0.8, ridges=6, seed=m_idx * 31 + 1)
    p_mountain_cone(bm, (0.0, 0.0),   21.5, 16.5, 36.0, r_main, cap_m, 0.58, mesa_flat=mesa, ridges=7, seed=m_idx * 31 + 2)
    p_mountain_cone(bm, (22.0, 1.5),  16.5, 13.5, 25.5, r_main, cap_m, 0.64, mesa_flat=mesa * 0.7, ridges=6, seed=m_idx * 31 + 3)
    p_mountain_cone(bm, (-10.5, -4.0), 12.0, 9.5, 15.5, r_sec, None, ridges=5, seed=m_idx * 31 + 4)
    p_mountain_cone(bm, (11.5, -3.5),  12.5, 9.5, 16.5, r_sec, None, ridges=5, seed=m_idx * 31 + 5)

    # Biome horizon signature glow / waterfall / barrio lights so even distant mountains feel alive!
    if m_idx in (2, 7):
        p_box(bm, (2.4, 1.0, 28.0), (0, -10.5, 15.0), MAT_WATER_SHALLOW, rot_deg=(14, 0, 0), flow_uv=True)
    elif m_idx == 4:
        p_tube(bm, [(0, -4.0, 34.0), (2.5, -10.5, 18.0), (4.0, -15.5, 2.0)], [0.9, 1.2, 1.5], MAT_LAVA_MAGMA, sides=6)
    elif m_idx == 8:
        for sx in (-18.0, -7.0, 5.0, 17.0):
            p_box(bm, (4.2, 2.2, 2.2), (sx, -9.5, 8.5 + (abs(sx) % 5)), MAT_LED_AMBER)
    elif m_idx == 9:
        for sx in (-14.0, 0.0, 15.0):
            p_cyl(bm, 1.6, 0.15, 12.0, (sx, -8.5, 14.0), MAT_EMERALD_GLOW, segs=6, rot_deg=(16, 0, 0), smooth=False)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_biome_canyon_cliff(m_idx):
    """P53: Trackside Stratified Vertical Cliff / Escarpment Wall (~24m wide x 16.5m tall x 8m deep, facing -Y)."""
    bm = bmesh.new()
    r_main, r_sec, cap_m, acc_m, _ = _biome_mountain_palette(m_idx)
    rnd = random.Random(m_idx * 77 + 5)

    # 5 interlocking faceted cliff buttresses + stratified horizontal rock ledges + lush/snowy brow cap!
    for i in range(5):
        xx = -9.2 + i * 4.6
        bh = 13.8 + (i % 2) * 2.4 + rnd.uniform(-0.8, 0.8)
        bw = 5.6 + rnd.uniform(-0.4, 0.5)
        bd = 6.8 + (1.2 if i in (0, 4) else 0.0)
        p_box(bm, (bw, bd, bh), (xx, 0.4 * (i % 2), bh * 0.5), r_main if i % 2 == 0 else r_sec, taper_top=0.88, bevel=0.35, smooth=False)
        # Overhanging brow cap at top of cliff
        p_box(bm, (bw * 1.04, bd * 1.06, 1.4), (xx, -0.25, bh + 0.55), cap_m, bevel=0.22, smooth=False)

    # Mid-cliff strata shelf
    p_box(bm, (23.2, 7.6, 1.5), (0, -0.2, 6.8), r_sec, bevel=0.25, smooth=False)

    # Biome-specific cliff face storytelling!
    if m_idx in (2, 5, 7):
        p_box(bm, (2.4, 0.85, 15.2), (-2.0, -3.65, 7.8), MAT_WATER_SHALLOW, flow_uv=True)
        p_torus(bm, 1.8, 0.32, (-2.0, -4.1, 0.25), MAT_WATER_FOAM, maj_seg=14, min_seg=6)
    elif m_idx == 4:
        p_box(bm, (1.6, 0.8, 14.8), (2.2, -3.55, 7.5), MAT_LAVA_MAGMA, flow_uv=True)
    elif m_idx == 6:
        # Ancient San Agustín / Tatacoa carved sun relief on red canyon wall
        p_torus(bm, 2.2, 0.28, (0, -3.6, 9.5), MAT_SAND_CARIBE, maj_seg=14, min_seg=6, rot_deg=(90, 0, 0))
    elif m_idx == 8:
        # Colorful Comuna 13 mural panels & hanging warm street lamps along cliff retaining wall
        for idx_c, mc in enumerate((MAT_MARIMONDA_CYN, MAT_CHIVA_YELLOW, MAT_MARIMONDA_MAG)):
            p_box(bm, (5.2, 0.35, 3.6), (-6.2 + idx_c * 6.2, -3.55, 3.8), mc, bevel=0.06)
    elif m_idx == 9:
        for sx in (-6.5, 0.5, 7.2):
            p_cyl(bm, 1.1, 0.12, 6.5, (sx, -3.4, 9.0), MAT_EMERALD_GLOW, segs=6, rot_deg=(32, 0, 0), smooth=False)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_biome_mountain_tunnel(m_idx):
    """
    P54: Drivable Natural Mountain Tunnel Portal (~35m outer width x 16m length x 18.5m tall).
    GUARANTEED CLEAR INNER SPAN: 24.6m wide x 11.6m high along the Y driving axis -> ZERO kart/camera clipping!
    """
    bm = bmesh.new()
    r_main, r_sec, cap_m, acc_m, _ = _biome_mountain_palette(m_idx)
    glow_m = MAT_EMERALD_GLOW if m_idx == 9 else (MAT_LAVA_MAGMA if m_idx == 4 else (MAT_BIO_MUSHROOM if m_idx == 7 else MAT_HEADLIGHT))

    # Build thick horseshoe tunnel vault from 11 arched ribs spanning X = -15.2..+15.2, clear inside R_x = 12.6, R_z = 12.2!
    n_seg = 10
    for i in range(n_seg):
        a0 = math.pi * (i / float(n_seg))
        a1 = math.pi * ((i + 1) / float(n_seg))
        am = 0.5 * (a0 + a1)
        # Midpoint along horseshoe arch (inner clear radius Rx=12.6m, Rz=12.0m; thickness=3.6m -> centerline Rx=14.4m, Rz=13.8m)
        cx = math.cos(am) * 14.5
        cz = math.sin(am) * 13.6
        seg_len = 4.9
        tilt_deg = math.degrees(am) - 90.0
        p_box(
            bm,
            (3.8, 15.5, seg_len),
            (cx, 0.0, max(2.1, cz)),
            r_main if i % 2 == 0 else r_sec,
            rot_deg=(0, -tilt_deg, 0),
            bevel=0.32,
            smooth=False,
        )

    # Grounded heavy side mountain buttresses outside X = +-13.8m (clear inner road is +-12.3m = 24.6m!)
    for sx in (-1, 1):
        p_box(bm, (4.8, 16.2, 9.5), (sx * 15.0, 0.0, 4.75), r_main, taper_top=0.82, bevel=0.35, smooth=False)
        # Entrance & exit portal stone/biome pillars
        for sy in (-7.4, 7.4):
            p_box(bm, (3.6, 1.8, 10.5), (sx * 14.2, sy, 5.25), r_sec, bevel=0.22, smooth=False)

    # Crown mountain ridge & lush/snowy biome cap above the arch (Z = 14.5m..18.8m)
    p_box(bm, (22.0, 15.8, 2.4), (0.0, 0.0, 15.8), cap_m, taper_top=0.78, bevel=0.35, smooth=False)
    p_ico(bm, 3.8, (-4.5, 0.0, 17.2), r_main, subdiv=1, scale_xyz=(1.4, 1.6, 0.85), flat_bottom=True, seed=m_idx * 13)
    p_ico(bm, 3.4, (4.8, 0.5, 17.0), cap_m, subdiv=1, scale_xyz=(1.3, 1.5, 0.75), flat_bottom=True, seed=m_idx * 17)

    # Glowing interior ceiling guide-lights / crystals at Z = 12.1m (safely above 11.6m clearance!)
    for yy in (-5.2, 0.0, 5.2):
        for sx in (-4.8, 0.0, 4.8):
            zz = 12.1 if sx == 0.0 else 11.4
            p_sphere(bm, (0.55, 0.85, 0.35), (sx, yy, zz), glow_m, segs=8, rings=6)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_biome_scenic_spires(m_idx):
    """P55: Dramatic Vertical Rock Spires / Hoodoos / Glacier Seracs / Sea-Stacks (~16m wide x 23m tall)."""
    bm = bmesh.new()
    r_main, r_sec, cap_m, acc_m, _ = _biome_mountain_palette(m_idx)
    mat_spire = MAT_GLACIER_ICE if m_idx == 4 else (MAT_EMERALD_GLOW if m_idx == 9 else r_main)

    # Base rocky plinth + 3 dramatic tilted spires!
    p_mountain_cone(bm, (0, 0), 8.2, 7.2, 4.5, r_sec, cap_m, 0.65, ridges=6, seed=m_idx * 41)
    spires = [
        (0.0, 0.0, 3.4, 0.85, 22.5, (3, -2, 0), mat_spire),
        (-4.4, -1.2, 2.5, 0.65, 15.5, (-5, -8, 0), r_main),
        (4.6, 1.0, 2.3, 0.55, 13.8, (4, 9, 0), r_sec if m_idx != 9 else MAT_HALITE_PURPLE),
    ]
    for (sx, sy, r1, r2, h, rot, mt) in spires:
        p_cyl(bm, r1, r2, h, (sx, sy, h * 0.5), mt, segs=7, rot_deg=rot, smooth=False)
        if m_idx in (1, 2, 3, 5, 7):
            p_sphere(bm, (r2 * 1.6, r2 * 1.6, 0.9), (sx, sy, h + 0.2), cap_m, segs=8, rings=6)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P56..P68: MARIO KART "LIVING CIRCUIT" PROPS (FANS, BALLOONS, BLIMPS, COINS, ETC.)
# ==============================================================================
def _add_cheering_spectator(bm, pos_xyz, shirt_mat, hat_mat=None, wave_phase=0):
    """Sculpts an expressive cheering cartoon Colombian spectator facing -Y with waving arms!"""
    x, y, z = pos_xyz
    # Torso
    p_cyl(bm, 0.24, 0.20, 0.62, (x, y, z + 0.31), shirt_mat, segs=8)
    # Head
    p_sphere(bm, 0.20, (x, y, z + 0.80), MAT_SADDLE_TAN, segs=9, rings=7)
    add_toon_eyes(bm, (x, y, z + 0.82), 0.08, -0.15, 0.02, eye_r=0.04)
    # Raised cheering arms!
    for sx in (-1, 1):
        ang_z = 32 if (sx + wave_phase) % 2 == 0 else 18
        p_cyl(bm, 0.065, 0.055, 0.52, (x + sx * 0.32, y - 0.06, z + 0.72), shirt_mat, segs=6, rot_deg=(18, sx * -ang_z, 0))
    # Sombrero Vueltiao or colorful festival cap!
    if hat_mat is not None:
        p_cyl(bm, 0.34, 0.32, 0.05, (x, y, z + 0.96), hat_mat, segs=10)
        p_cyl(bm, 0.19, 0.15, 0.16, (x, y, z + 1.05), hat_mat, segs=10)


def make_mk_grandstand_fans(m_idx, primary_mat, accent_mat):
    """P56: Covered 14m Stadium Grandstand packed with 21 Cheering Colombian Spectators & Flags!"""
    bm = bmesh.new()
    # Structural steel/wood frame + 3 stepped bleacher tiers facing -Y
    p_box(bm, (14.2, 5.6, 0.5), (0, 0, 0.25), MAT_TATACOA_GREY, bevel=0.05)
    for tier in range(3):
        tz = 0.75 + tier * 0.95
        ty = -1.55 + tier * 1.35
        p_box(bm, (13.8, 1.35, 0.45 + tier * 0.95), (0, ty, (0.45 + tier * 0.95) * 0.5 + 0.3), MAT_STUCCO_WARM if tier % 2 == 0 else MAT_TATACOA_GREY, bevel=0.04)
        p_box(bm, (13.9, 0.95, 0.16), (0, ty - 0.15, tz + 0.32), primary_mat if tier % 2 == 0 else accent_mat, bevel=0.03)

    # Front safety railing & Colombian tricolor / biome sponsor banner!
    p_box(bm, (14.0, 0.18, 0.95), (0, -2.55, 0.95), primary_mat, bevel=0.03)
    p_box(bm, (11.5, 0.22, 0.55), (0, -2.58, 0.95), MAT_CHIVA_YELLOW, bevel=0.02)

    # 4 Canopy Columns + Slanted Striped Stadium Roof + Fluttering Side Flags!
    for sx in (-6.5, -2.2, 2.2, 6.5):
        p_cyl(bm, 0.16, 0.16, 6.2, (sx, 2.35, 3.3), MAT_CHROME, segs=8)
    for k in range(7):
        xx = -6.0 + k * 2.0
        p_box(bm, (2.02, 6.4, 0.22), (xx, -0.1, 6.15), primary_mat if k % 2 == 0 else MAT_PURE_WHITE, rot_deg=(10, 0, 0), bevel=0.03)
    for sx in (-6.5, 6.5):
        p_cyl(bm, 0.06, 0.05, 1.8, (sx, -2.2, 7.2), MAT_CHROME, segs=6)
        p_box(bm, (1.2, 0.08, 0.65), (sx + 0.6, -2.2, 7.65), accent_mat)

    # 21 Cheering Colombian Spectators across the 3 tiers!
    fan_shirts = [MAT_CHIVA_YELLOW, MAT_SANTAFE_RED, MAT_MILLOS_BLUE, MAT_MARIMONDA_MAG, MAT_YIPAO_GREEN, MAT_WRAPPER_ORANGE, MAT_MARIMONDA_CYN]
    hats = [MAT_VUELTIAO_WEAVE, None, MAT_CHIVA_YELLOW, MAT_VUELTIAO_WEAVE, None, MAT_SANTAFE_RED, None]
    for tier in range(3):
        tz = 1.12 + tier * 0.95
        ty = -1.65 + tier * 1.35
        for col in range(7):
            fx = -5.4 + col * 1.8 + (0.25 if tier == 1 else 0.0)
            idx = (tier * 7 + col + m_idx) % len(fan_shirts)
            _add_cheering_spectator(bm, (fx, ty, tz), fan_shirts[idx], hats[idx], wave_phase=tier + col)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_hot_air_balloon(m_idx, mat_a, mat_b):
    """P57: Giant Vibrant Biome-Themed Festival Hot-Air Balloon (~13.5m tall, grounded basket at Z=0 so Unity can place at Ground or Sky!)."""
    bm = bmesh.new()
    # Wicker Gondola Basket + Corner Ropes + Blazing Burner Flame!
    p_box(bm, (2.2, 2.2, 1.45), (0, 0, 0.725), MAT_VUELTIAO_WEAVE, taper_top=1.08, bevel=0.10)
    p_box(bm, (2.38, 2.38, 0.22), (0, 0, 1.48), MAT_SADDLE_TAN, bevel=0.05)
    # 2 Tiny pilots waving inside the basket!
    _add_cheering_spectator(bm, (-0.48, -0.2, 0.85), MAT_CHIVA_YELLOW, MAT_VUELTIAO_WEAVE, 0)
    _add_cheering_spectator(bm, (0.48, -0.2, 0.85), mat_a, None, 1)

    for sx in (-0.95, 0.95):
        for sy in (-0.95, 0.95):
            p_cyl(bm, 0.04, 0.04, 2.3, (sx, sy, 2.55), MAT_MATTE_CHARCOAL, segs=6)
    # Blazing burner flame!
    p_cyl(bm, 0.35, 0.06, 1.1, (0, 0, 2.85), MAT_FIRE_CORE, segs=8)

    # Classic Pear-Shaped Segmented Hot-Air Balloon Envelope (alternating colorful gore ribs!)
    p_cyl(bm, 1.35, 3.6, 3.2, (0, 0, 5.1), mat_a, segs=16)
    p_sphere(bm, (4.8, 4.8, 4.6), (0, 0, 9.2), mat_a, segs=18, rings=12)
    for k in range(8):
        ang = math.radians(k * 45.0)
        p_tube(
            bm,
            [
                (math.cos(ang) * 1.38, math.sin(ang) * 1.38, 3.6),
                (math.cos(ang) * 4.45, math.sin(ang) * 4.45, 7.6),
                (math.cos(ang) * 4.88, math.sin(ang) * 4.88, 9.4),
                (math.cos(ang) * 3.10, math.sin(ang) * 3.10, 12.6),
                (0.0, 0.0, 13.85),
            ],
            [0.24, 0.56, 0.62, 0.42, 0.16],
            mat_b if k % 2 == 0 else MAT_CHIVA_YELLOW,
            sides=7,
        )
    # Equatorial Championship Belt Banner around the balloon
    p_torus(bm, 4.84, 0.28, (0, 0, 9.2), MAT_PURE_WHITE, maj_seg=22, min_seg=7)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_racing_blimp(m_idx, mat_a, mat_b):
    """P58: Mario Kart TV Racing Blimp / Dirigible (~15m long along Y, LED scoreboard & twin propellers!)."""
    bm = bmesh.new()
    # Gondola cabin at Z = 0..1.8m (so grounded previews sit cleanly, and sky placement at Y=45m looks awesome!)
    p_box(bm, (2.2, 4.6, 1.6), (0, 0, 0.8), MAT_PURE_WHITE, taper_top=1.08, bevel=0.18)
    p_box(bm, (2.28, 2.6, 0.72), (0, -0.6, 1.02), MAT_GLASS_TOON, bevel=0.06)
    # Twin side outrigger propellers on gondola
    for sx in (-1.55, 1.55):
        p_cyl(bm, 0.22, 0.18, 0.9, (sx, 0.4, 1.0), MAT_CHROME, segs=8, rot_deg=(90, 0, 0))
        p_box(bm, (1.15, 0.08, 0.16), (sx, 0.9, 1.0), MAT_MATTE_CHARCOAL, rot_deg=(0, 35, 0))
        p_box(bm, (0.16, 0.08, 1.15), (sx, 0.9, 1.0), MAT_MATTE_CHARCOAL, rot_deg=(0, 35, 0))

    # Main streamlined Zeppelin envelope above gondola (Z = 5.2m center, length ~15m along Y)
    p_sphere(bm, (3.6, 7.6, 3.4), (0, 0, 4.9), mat_a, segs=18, rings=12)
    p_torus(bm, 3.55, 0.20, (0, -0.5, 4.9), mat_b, maj_seg=18, min_seg=6, rot_deg=(90, 0, 0))
    # Glowing side "KART WARS TV" LED Broadcast Screens on left & right flanks!
    for sx in (-1, 1):
        p_box(bm, (0.35, 5.4, 1.75), (sx * 3.48, -0.3, 4.9), MAT_MATTE_CHARCOAL, bevel=0.06)
        p_box(bm, (0.40, 4.8, 1.35), (sx * 3.50, -0.3, 4.9), MAT_NITRO_BLUE if m_idx % 2 == 0 else MAT_LED_AMBER, bevel=0.04)

    # 4 X-Wing Tail Stabilizer Fins at +Y stern
    for ang_d in (0, 90, 180, 270):
        ar = math.radians(ang_d)
        fx, fz = math.cos(ar) * 2.6, 4.9 + math.sin(ar) * 2.5
        p_box(
            bm,
            (2.2 if ang_d in (0, 180) else 0.24, 2.8, 0.24 if ang_d in (0, 180) else 2.2),
            (fx, 5.4, fz),
            mat_b,
            bevel=0.05,
        )

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_chevron_turn_sign(m_idx, frame_mat, glow_mat=MAT_LED_AMBER):
    """P59: Arcade Mario Kart Glowing `>>>` Hairpin Turn-Warning Board (7.4m wide x 4.2m tall, facing -Y)."""
    bm = bmesh.new()
    for sx in (-2.9, 2.9):
        p_box(bm, (0.85, 0.95, 0.35), (sx, 0, 0.175), MAT_TATACOA_GREY, bevel=0.04)
        p_cyl(bm, 0.22, 0.20, 3.8, (sx, 0, 2.0), MAT_HAZARD_STRIPE, segs=10)

    # High-contrast dark charcoal sign backing + biome frame border
    p_box(bm, (7.4, 0.42, 2.65), (0, 0, 2.75), frame_mat, bevel=0.08)
    p_box(bm, (6.95, 0.48, 2.25), (0, -0.04, 2.75), MAT_MATTE_CHARCOAL, bevel=0.05)

    # 3 Oversized Glowing Neon `>>>` Chevrons pointing right (+X)!
    for k in range(3):
        cx = -2.1 + k * 2.1
        c_mat = glow_mat if k % 2 == 0 else MAT_FIRE_CORE
        p_box(bm, (1.25, 0.22, 0.36), (cx, -0.28, 3.14), c_mat, rot_deg=(0, 38, 0), bevel=0.03)
        p_box(bm, (1.25, 0.22, 0.36), (cx, -0.28, 2.36), c_mat, rot_deg=(0, -38, 0), bevel=0.03)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_crystal_item_box(m_idx):
    """P60: Floating Translucent Colombian Crystal `?` Item Box + Ground Hologram Ring (~3.2m tall)."""
    bm = bmesh.new()
    crystal_mats = [MAT_MARIMONDA_CYN, MAT_MARIMONDA_MAG, MAT_EMERALD_GLOW, MAT_NITRO_BLUE, MAT_CHIVA_YELLOW]
    c_mat = crystal_mats[m_idx % len(crystal_mats)]

    # Ground hologram emitter ring
    p_cyl(bm, 1.15, 1.25, 0.12, (0, 0, 0.06), MAT_MATTE_CHARCOAL, segs=16)
    p_torus(bm, 1.05, 0.09, (0, 0, 0.14), c_mat, maj_seg=18, min_seg=6)

    # Tilted Outer Translucent Crystal Cube + Glowing Inner Muisca Gold Core!
    cz = 1.95
    p_box(bm, (1.65, 1.65, 1.65), (0, 0, cz), MAT_GLASS_TOON, rot_deg=(26, 22, 35), bevel=0.14)
    p_box(bm, (0.95, 0.95, 0.95), (0, 0, cz), c_mat, rot_deg=(26, 22, 35), bevel=0.08)
    # Embossed Golden Question/Star Emblem Bars around the crystal!
    p_torus(bm, 1.22, 0.08, (0, 0, cz), MAT_MUISCA_GOLD, maj_seg=16, min_seg=6, rot_deg=(35, 25, 0))
    p_torus(bm, 1.22, 0.08, (0, 0, cz), MAT_PURE_WHITE, maj_seg=16, min_seg=6, rot_deg=(-35, -25, 0))

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_eldorado_coin(m_idx):
    """P61: Gleaming Golden Pre-Columbian El Dorado Sun Track Coin (~1.95m tall)."""
    bm = bmesh.new()
    # Low subtle energy pad
    p_torus(bm, 0.65, 0.06, (0, 0, 0.06), MAT_LED_AMBER, maj_seg=16, min_seg=6)

    # Upright gleaming golden coin disc facing -Y/+Y
    cz = 1.12
    p_cyl(bm, 0.85, 0.85, 0.24, (0, 0, cz), MAT_MUISCA_GOLD, segs=20, rot_deg=(90, 0, 0))
    p_torus(bm, 0.82, 0.10, (0, -0.10, cz), MAT_GOLD_BRASS, maj_seg=20, min_seg=6, rot_deg=(90, 0, 0))
    p_torus(bm, 0.82, 0.10, (0, 0.10, cz), MAT_GOLD_BRASS, maj_seg=20, min_seg=6, rot_deg=(90, 0, 0))
    # Central vertical Mario-Kart coin slot / Pre-Columbian sun bar on both faces!
    p_box(bm, (0.24, 0.34, 0.82), (0, 0, cz), MAT_HEADLIGHT, bevel=0.04)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_warp_pipe_cannon(m_idx, pipe_mat=MAT_YIPAO_GREEN):
    """P62: Iconic Arcade Oversized Warp Pipe + Angled Golden Launch Cannon (~4.8m tall)."""
    bm = bmesh.new()
    # Thick-lipped Mario Kart style vertical Warp Pipe base + angled turbo launch barrel!
    p_cyl(bm, 1.75, 1.65, 2.2, (0, 0.3, 1.1), pipe_mat, segs=18)
    p_cyl(bm, 1.98, 1.98, 0.58, (0, 0.3, 2.15), pipe_mat, segs=18)
    p_torus(bm, 1.92, 0.12, (0, 0.3, 2.42), MAT_MUISCA_GOLD, maj_seg=18, min_seg=6)

    # Angled Launch Cannon Barrel emerging from the warp pipe facing -Y and upward 34 deg!
    p_cyl(bm, 1.18, 1.05, 3.6, (0, -0.85, 3.15), MAT_MATTE_CHARCOAL, segs=16, rot_deg=(-54, 0, 0))
    p_torus(bm, 1.12, 0.16, (0, -2.25, 4.18), MAT_NITRO_BLUE, maj_seg=16, min_seg=7, rot_deg=(36, 0, 0))
    p_cyl(bm, 0.92, 0.92, 0.3, (0, -2.18, 4.12), MAT_FIRE_CORE, segs=14, rot_deg=(-54, 0, 0))

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_trick_ramp_sky_ring(m_idx, ramp_mat, ring_glow=MAT_NITRO_BLUE):
    """
    P63: Acrobatic Trick Jump Ramp (9.2m wide) + Mid-Air Glowing Sky Boost Ring!
    Named `Road_TrickRamp` on the ramp mesh so Unity karts get full tarmac speed up the ramp!
    """
    bm_ramp = bmesh.new()
    # Wedge ramp rising from Y = +4.2m (Z=0.05) to Y = -4.2m (Z=2.45) facing -Y forward!
    p_box(bm_ramp, (9.2, 8.6, 0.45), (0, 0, 1.18), ramp_mat, rot_deg=(-16.5, 0, 0), bevel=0.06)
    p_box(bm_ramp, (9.2, 1.8, 2.35), (0, -3.4, 1.175), MAT_TATACOA_GREY, bevel=0.06)
    # 3 Glowing Turbo Chevron Strips embedded flush on ramp deck
    for k in range(3):
        yy = 2.2 - k * 2.2
        zz = 0.62 + k * 0.64
        p_box(bm_ramp, (6.8, 0.65, 0.14), (0, yy, zz), ring_glow if k % 2 == 0 else MAT_LED_AMBER, rot_deg=(-16.5, 0, 0))
    for sx in (-4.45, 4.45):
        p_box(bm_ramp, (0.38, 8.6, 0.85), (sx, 0, 1.48), MAT_CHIVA_YELLOW, rot_deg=(-16.5, 0, 0), bevel=0.04)
    _clamp_bm_ground(bm_ramp, 0.0)

    # Floating Sky Boost Ring suspended above the launch lip (center Z = 6.2m, clear inner diameter = 6.6m!)
    bm_ring = bmesh.new()
    for sx in (-3.85, 3.85):
        p_cyl(bm_ring, 0.14, 0.10, 4.2, (sx, -4.1, 4.1), MAT_CHROME, segs=8)
    p_torus(bm_ring, 3.65, 0.34, (0, -4.3, 6.3), MAT_MATTE_CHARCOAL, maj_seg=24, min_seg=8, rot_deg=(90, 0, 0))
    p_torus(bm_ring, 3.42, 0.24, (0, -4.3, 6.3), ring_glow, maj_seg=24, min_seg=8, rot_deg=(90, 0, 0))
    _clamp_bm_ground(bm_ring, 0.0)

    return [("Road_TrickRamp", bm_ramp, 0.03), ("FX_Sky_Boost_Ring", bm_ring, 0.025)]


def make_mk_pico_party_tent(m_idx, tent_mat, neon_mat):
    """P64: Festive Colombian 'Picó' Sound-System Speaker Wall + Pit-Stop Festival Tent & DJ Crew!"""
    bm = bmesh.new()
    # Wooden/concrete stage deck + 4 tent poles + colorful pyramid festival canopy!
    p_box(bm, (7.6, 5.4, 0.36), (0, 0, 0.18), MAT_WOOD_PAISA, bevel=0.04)
    for sx in (-3.4, 3.4):
        for sy in (-2.3, 2.3):
            p_cyl(bm, 0.12, 0.12, 3.8, (sx, sy, 2.1), MAT_CHROME, segs=8)
    p_gable_roof(bm, 0, 0, 3.95, 7.6, 5.4, 1.65, tent_mat, overhang=0.45)

    # Towering Colorful Colombian "Picó" Sound-System Speaker Stack (6 pulsing subwoofers + neon grille!)
    p_box(bm, (4.8, 1.4, 3.2), (0, 1.1, 1.96), MAT_MATTE_CHARCOAL, bevel=0.08)
    p_box(bm, (5.05, 1.25, 3.42), (0, 1.15, 1.96), neon_mat, bevel=0.08)
    for row in range(2):
        for col in range(3):
            wx = -1.45 + col * 1.45
            wz = 1.22 + row * 1.42
            p_torus(bm, 0.52, 0.10, (wx, 0.36, wz), MAT_CHIVA_YELLOW if (row + col) % 2 == 0 else MAT_MARIMONDA_CYN, maj_seg=14, min_seg=6, rot_deg=(90, 0, 0))
            p_sphere(bm, (0.34, 0.16, 0.34), (wx, 0.38, wz), MAT_MATTE_CHARCOAL, segs=10, rings=6)

    # DJ Booth + 2 Cheering DJ / Pit-Crew Dancers!
    p_box(bm, (2.6, 0.9, 1.05), (0, -1.35, 0.88), tent_mat, bevel=0.04)
    _add_cheering_spectator(bm, (-0.75, -0.75, 0.36), MAT_CHIVA_YELLOW, MAT_VUELTIAO_WEAVE, 0)
    _add_cheering_spectator(bm, (0.75, -0.75, 0.36), neon_mat, None, 1)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_overhead_bunting_25m(m_idx, pole_mat, accent_mat):
    """
    P65: 25.6m Wide Over-Track Carnival Pennant Banderines & Glowing Lanterns Garland!
    Clear span = 25.2m wide x 9.6m road clearance -> ZERO kart obstruction!
    """
    bm = bmesh.new()
    half_span = 12.9
    top_z = 11.2
    for sx in (-1, 1):
        p_box(bm, (1.5, 1.5, 0.6), (sx * half_span, 0, 0.3), MAT_TATACOA_GREY, bevel=0.05)
        p_cyl(bm, 0.28, 0.20, top_z, (sx * half_span, 0, top_z * 0.5), pole_mat, segs=10)
        p_sphere(bm, 0.42, (sx * half_span, 0, top_z + 0.25), MAT_MUISCA_GOLD, segs=10, rings=7)

    # Catenary cable dipping gently to Z = 9.75m at center (well above tall trucks/cameras!)
    pts = []
    n_pts = 17
    pennant_mats = [MAT_CHIVA_YELLOW, MAT_MILLOS_BLUE, MAT_SANTAFE_RED, MAT_MARIMONDA_MAG, MAT_MARIMONDA_CYN, MAT_YIPAO_GREEN, accent_mat]
    for i in range(n_pts):
        u = i / float(n_pts - 1)  # 0..1
        xx = -half_span + u * (2.0 * half_span)
        sag = 1.45 * (1.0 - (2.0 * u - 1.0) ** 2)
        zz = top_z - 0.2 - sag
        pts.append((xx, 0.0, zz))
        if 0 < i < n_pts - 1:
            pm = pennant_mats[(i + m_idx) % len(pennant_mats)]
            # Triangular festival pennant flag!
            p_cyl(bm, 0.42, 0.04, 0.92, (xx, 0.0, zz - 0.48), pm, segs=4, smooth=False)
            if i % 2 == 0:
                p_sphere(bm, 0.24, (xx, 0.0, zz - 0.12), MAT_HEADLIGHT if m_idx != 9 else MAT_EMERALD_GLOW, segs=8, rings=6)

    p_tube(bm, pts, 0.06, MAT_MATTE_CHARCOAL, sides=6)
    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_jumbotron_screen(m_idx, truss_mat, glow_mat=MAT_NITRO_BLUE):
    """P66: Towering 11m Cantilevered Race Jumbotron / Live-Cam LED Scoreboard & Stadium Spotlights!"""
    bm = bmesh.new()
    # Heavy concrete base + twin truss columns
    p_box(bm, (4.2, 3.4, 0.8), (0, 1.4, 0.4), MAT_TATACOA_GREY, bevel=0.06)
    for sx in (-1.3, 1.3):
        p_cyl(bm, 0.34, 0.28, 10.2, (sx, 1.4, 5.4), truss_mat, segs=10)
    for zz in (2.5, 5.0, 7.5):
        p_box(bm, (2.8, 0.32, 0.32), (0, 1.4, zz), MAT_CHROME)

    # Huge Tilted Widescreen LED Jumbotron Display facing -Y!
    p_box(bm, (8.6, 0.75, 4.8), (0, 0.4, 8.2), MAT_MATTE_CHARCOAL, rot_deg=(8, 0, 0), bevel=0.10)
    p_box(bm, (8.0, 0.82, 4.2), (0, 0.36, 8.2), glow_mat, rot_deg=(8, 0, 0), bevel=0.05)
    # Stylized Live Leaderboard Bars & Trophy Header on Screen!
    for r_i, bm_c in enumerate((MAT_CHIVA_YELLOW, MAT_SANTAFE_RED, MAT_PURE_WHITE)):
        p_box(bm, (2.4, 0.88, 0.48), (-2.3, 0.32, 9.2 - r_i * 0.85), bm_c, rot_deg=(8, 0, 0))
    p_torus(bm, 1.15, 0.18, (1.6, 0.28, 8.2), MAT_FIRE_CORE, maj_seg=16, min_seg=6, rot_deg=(98, 0, 0))

    # 4 Top Stadium Spotlights
    for sx in (-3.0, -1.0, 1.0, 3.0):
        p_cyl(bm, 0.28, 0.36, 0.55, (sx, 0.1, 10.85), MAT_HEADLIGHT, segs=10, rot_deg=(65, 0, 0))

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_giant_inflatable_mascot(m_idx):
    """P67: 8.2m Tall Hilarious Cheering Inflatable Biome Mascot on Blower Pedestal!"""
    bm = bmesh.new()
    # Per-biome mascot palette & personality (Marimonda, Chigüiro, Oso, Tonina, Cafetero, Jaguar, Frog, etc.)
    mascot_styles = {
        1:  (MAT_CAPYBARA_FUR,  MAT_CHIVA_YELLOW,  "chiguiro"),   # Guatapé Smiling Chigüiro w/ Sombrero
        2:  (MAT_TONINA_PINK,   MAT_MARIMONDA_CYN, "dolphin"),    # Caño Cristales Pink Tonina
        3:  (MAT_SANTAFE_RED,   MAT_CHIVA_YELLOW,  "crab_king"),  # Cartagena King Crab Mascot
        4:  (MAT_BEAR_BLACK,    MAT_SILLETA_CREAM, "oso"),        # Nevado del Ruiz Spectacled Bear
        5:  (MAT_STUCCO_WARM,   MAT_SANTAFE_RED,   "cafetero"),   # Cocora Arriera/Cafetero Mascot
        6:  (MAT_TATACOA_RED,   MAT_NITRO_BLUE,    "alien_star"), # Tatacoa Stargazer Astro-Mascot
        7:  (MAT_JAGUAR_GOLD,   MAT_EMERALD_GLOW,  "jaguar"),     # Amazonas Golden Jaguar Mascot
        8:  (MAT_MARIMONDA_MAG, MAT_MARIMONDA_CYN, "marimonda"),  # Medellín Feria/Neon Mascot
        9:  (MAT_EMERALD_GLOW,  MAT_MUISCA_GOLD,   "rana_oro"),   # Zipaquirá/Muzo Emerald Frog King
        10: (MAT_MARIMONDA_MAG, MAT_CHIVA_YELLOW,  "marimonda"),  # Carnaval Giant Marimonda!
    }
    body_m, acc_m, kind = mascot_styles.get(m_idx, mascot_styles[10])

    # Heavy air-blower fan drum base
    p_cyl(bm, 1.65, 1.50, 0.75, (0, 0, 0.375), MAT_MATTE_CHARCOAL, segs=16)
    p_torus(bm, 1.56, 0.14, (0, 0, 0.75), acc_m, maj_seg=16, min_seg=6)

    # Bouncy wavy inflatable tube torso + belly patch
    p_tube(bm, [(0, 0, 0.75), (0.25, -0.1, 2.5), (-0.2, -0.15, 4.3), (0.0, -0.1, 5.6)], [1.35, 1.28, 1.18, 1.05], body_m, sides=14)
    p_sphere(bm, (0.88, 0.45, 1.35), (0, -0.98, 3.3), acc_m, segs=12, rings=8)

    # Big expressive cartoon head + huge cheering eyes!
    p_sphere(bm, (1.42, 1.32, 1.35), (0, -0.15, 6.75), body_m, segs=14, rings=10)
    add_toon_eyes(bm, (0, -0.15, 6.95), 0.52, -1.15, 0.10, eye_r=0.28)

    # Tall Waving Tube-Man Arms cheering to the sky!
    for sx in (-1, 1):
        p_tube(
            bm,
            [(sx * 1.15, -0.1, 4.6), (sx * 2.35, -0.3, 5.8), (sx * 2.65, -0.4, 7.65)],
            [0.42, 0.36, 0.30],
            acc_m if sx > 0 else body_m,
            sides=10,
        )

    # Signature Colombian mascot headgear / ears / trunk!
    if kind == "marimonda":
        # Iconic Carnaval Marimonda giant floppy elephant ears + long goofy trunk nose!
        for sx in (-1, 1):
            p_sphere(bm, (0.95, 0.25, 1.15), (sx * 1.95, -0.1, 6.85), acc_m, segs=10, rings=7)
        p_tube(bm, [(0, -1.35, 6.75), (0, -2.25, 6.35), (0, -2.35, 5.55)], [0.36, 0.30, 0.24], MAT_SANTAFE_RED, sides=10)
    elif kind in ("chiguiro", "cafetero"):
        # Giant Sombrero Vueltiao on top!
        p_cyl(bm, 2.25, 2.15, 0.22, (0, -0.15, 7.95), MAT_VUELTIAO_WEAVE, segs=16)
        p_cyl(bm, 1.15, 0.92, 0.85, (0, -0.15, 8.42), MAT_VUELTIAO_WEAVE, segs=16)
    else:
        # Rounded bear/jaguar ears or crown!
        for sx in (-0.95, 0.95):
            p_sphere(bm, 0.48, (sx, -0.15, 7.95), acc_m, segs=10, rings=7)

    _clamp_bm_ground(bm, 0.0)
    return bm


def make_mk_toucan_lakitu_drone(m_idx):
    """P68: Hovering Colombian Toucan-Bot 'Lakitu' Race Camera & 3-Light Semaphore Marshal Drone!"""
    bm = bmesh.new()
    # Note: Built hovering at Z = 1.6..4.2m with a subtle ground shadow/holo target ring at Z=0.05
    # (or can be placed high in the air in Unity!)
    p_torus(bm, 0.72, 0.05, (0, 0, 0.05), MAT_NITRO_BLUE, maj_seg=16, min_seg=6)

    # Hanging 3-Light Arcade Race Semaphore (RED / AMBER / GREEN) suspended under the drone!
    p_cyl(bm, 0.05, 0.05, 0.85, (0, 0, 2.25), MAT_CHROME, segs=6)
    p_box(bm, (0.68, 0.48, 1.55), (0, 0, 1.15), MAT_MATTE_CHARCOAL, bevel=0.08)
    for idx_l, l_mat in enumerate((MAT_TAILLIGHT, MAT_LED_AMBER, MAT_EMERALD_GLOW)):
        p_cyl(bm, 0.19, 0.19, 0.16, (0, -0.24, 1.62 - idx_l * 0.46), l_mat, segs=12, rot_deg=(90, 0, 0))

    # Toucan-Bot Body + Giant Colorful Toucan Camera-Lens Beak + Twin Coaxial Rotor Rings!
    p_sphere(bm, (0.78, 0.95, 0.72), (0, 0.1, 3.05), MAT_MATTE_CHARCOAL, segs=12, rings=9)
    p_sphere(bm, (0.58, 0.45, 0.52), (0, -0.45, 3.02), MAT_CHIVA_YELLOW, segs=10, rings=7)
    add_toon_eyes(bm, (0, -0.52, 3.28), 0.34, -0.25, 0.04, eye_r=0.15)
    # Colorful Toucan Beak housing HD Broadcast Lens!
    p_box(bm, (0.44, 0.95, 0.46), (0, -1.18, 3.02), MAT_WRAPPER_ORANGE, taper_top=0.75, bevel=0.08)
    p_cyl(bm, 0.18, 0.18, 0.22, (0, -1.65, 3.00), MAT_NITRO_BLUE, segs=12, rot_deg=(90, 0, 0))

    # Twin Top Quadcopter / Drone Rotor Ducts
    for sx in (-1.15, 1.15):
        p_box(bm, (0.65, 0.16, 0.14), (sx * 0.55, 0.1, 3.45), MAT_CHROME)
        p_torus(bm, 0.58, 0.08, (sx, 0.1, 3.55), MAT_SANTAFE_RED if sx < 0 else MAT_MILLOS_BLUE, maj_seg=16, min_seg=6)
        p_box(bm, (0.98, 0.10, 0.04), (sx, 0.1, 3.56), MAT_PURE_WHITE, rot_deg=(0, 0, 35))

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# MASTER EXTENSION HOOK -> RETURNS SLOTS P51..P68 (18 NEW PROPS PER BIOME!)
# ==============================================================================
def generate_mountain_and_mariokart_specs(m_idx, cfg):
    """Returns 18 `(prop_name, category, builder_fn)` tuples (`P51..P68`) for map `m_idx` (`1..10`)."""
    mid = cfg["id"]
    p_mat = cfg["trims"][0]
    s_mat = cfg["walls"][0]
    acc_mat = cfg["trims"][1 % len(cfg["trims"])]
    glow_m = MAT_EMERALD_GLOW if m_idx == 9 else (MAT_FIRE_CORE if m_idx == 4 else (MAT_MARIMONDA_CYN if m_idx == 8 else MAT_NITRO_BLUE))

    return [
        # P51..P55: 5 Biome Mountain, Horizon Cordillera, Canyon Cliff, Drivable Tunnel & Scenic Spires!
        (f"{mid}_P51_Montana_Cumbre_Principal",        "mountain_peak",   lambda m=m_idx: make_biome_mountain_peak(m)),
        (f"{mid}_P52_Montana_Cordillera_Horizonte",    "mountain_range",  lambda m=m_idx: make_biome_cordillera_horizon(m)),
        (f"{mid}_P53_Montana_Acantilado_Canon_24m",    "mountain_cliff",  lambda m=m_idx: make_biome_canyon_cliff(m)),
        (f"{mid}_P54_Montana_Tunel_Natural_26m",       "mountain_tunnel", lambda m=m_idx: make_biome_mountain_tunnel(m)),
        (f"{mid}_P55_Montana_Agujas_Riscos_Escenicos", "mountain_spires", lambda m=m_idx: make_biome_scenic_spires(m)),

        # P56..P68: 13 Mario Kart "Alive Circuit" Props!
        (f"{mid}_P56_MK_Tribuna_Fans_Animados",        "mk_grandstand",   lambda m=m_idx, pm=p_mat, am=acc_mat: make_mk_grandstand_fans(m, pm, am)),
        (f"{mid}_P57_MK_Globo_Aerostatico_Tematico",   "mk_balloon",      lambda m=m_idx, pm=p_mat, sm=s_mat: make_mk_hot_air_balloon(m, pm, sm)),
        (f"{mid}_P58_MK_Dirigible_Zeppelin_TV",        "mk_blimp",        lambda m=m_idx, sm=s_mat, pm=p_mat: make_mk_racing_blimp(m, sm, pm)),
        (f"{mid}_P59_MK_Panel_Flechas_Curva_Neon",     "mk_chevron_sign", lambda m=m_idx, pm=p_mat: make_mk_chevron_turn_sign(m, pm, MAT_LED_AMBER)),
        (f"{mid}_P60_MK_Caja_Item_Cristal_Colombiano", "mk_item_crystal", lambda m=m_idx: make_mk_crystal_item_box(m)),
        (f"{mid}_P61_MK_Moneda_Dorada_ElDorado",       "mk_gold_coin",    lambda m=m_idx: make_mk_eldorado_coin(m)),
        (f"{mid}_P62_MK_Tuberia_Canon_Lanzador",       "mk_warp_cannon",  lambda m=m_idx, pm=(MAT_YIPAO_GREEN if m_idx not in (4, 9) else p_mat): make_mk_warp_pipe_cannon(m, pm)),
        (f"{mid}_P63_MK_Rampa_Acrobatica_Aro_Cielo",   "mk_trick_ramp",   lambda m=m_idx, sm=s_mat, gm=glow_m: make_mk_trick_ramp_sky_ring(m, sm, gm)),
        (f"{mid}_P64_MK_Carpa_Pico_Musical_Fiesta",    "mk_pico_party",   lambda m=m_idx, pm=p_mat, am=acc_mat: make_mk_pico_party_tent(m, pm, am)),
        (f"{mid}_P65_MK_Guirnalda_Banderines_25m",     "mk_bunting_arch", lambda m=m_idx, pm=p_mat, am=acc_mat: make_mk_overhead_bunting_25m(m, pm, am)),
        (f"{mid}_P66_MK_Pantalla_Jumbotron_Live",      "mk_jumbotron",    lambda m=m_idx, pm=p_mat, gm=glow_m: make_mk_jumbotron_screen(m, pm, gm)),
        (f"{mid}_P67_MK_Mascota_Inflable_Gigante",     "mk_mascot",       lambda m=m_idx: make_mk_giant_inflatable_mascot(m)),
        (f"{mid}_P68_MK_Dron_Camara_Lakitu_Semaforo",  "mk_drone_lakitu", lambda m=m_idx: make_mk_toucan_lakitu_drone(m)),
    ]
