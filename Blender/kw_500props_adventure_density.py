"""
Kart Wars Colombia — Mario Kart Adventure, Mountain-Pass, Topography & Clustering Kit (P69..P80)
================================================================================================
Expands all 10 Colombian Regional Biome Kits from 68 props to 80 props (+120 new FBXs -> 800 biome FBXs, 840 total):
  - P69 : Trackside Topographic Berm / Snowdrift / Ash & Rock Embankment / Sand Dune / Barrio Ledge (18m)
  - P70 : Under-Track Viaduct Structural Support Piers, Cross-Beams & Rock Buttresses (22m wide x 18m tall)
  - P71 : Colossal Over-Track Natural Stone / Glacier Ice / Tepuy / Aqueduct Bridge Arch (32m span, 24.8m clear)
  - P72 : Towering Split-Mountain Canyon Wall / Glacier Cliff / Barrio Hillside Hugging Curves (30m x 29m tall)
  - P73 : Colossal Central Infield Crater / Volcanic Caldera / Lagoon Island / Abyss Set-Piece (56m diameter)
  - P74 : Continuous Mario Kart Festival Sponsor Wall + Tire Stacks + Twin Stadium Floodlights (16m)
  - P75 : Pre-Clustered Dense Colombian Village / Mountain Refuge Basecamp with Chimneys & Fences (24m)
  - P76 : Dense Geothermal Fumarole & Geyser Field / Multi-Tier Waterfall Rock Grotto Cluster (20m)
  - P77 : Mega Mario Kart Over-Track Festival Light & Waving-Flags Truss Gantry (26.4m clear span)
  - P78 : Stylized Low-Poly Volumetric Cloud / Valley Mist Bank (26m)
  - P79 : Broken Bridge / Chasm Gap-Jump Abutments, Snapped Girders & Warning Beacons (25m clear road)
  - P80 : Rushing Cross-Track River Crossing (`Road_RiverBed` + `FX_Water_River` + Twin 11m Rock Cascades, 32m)
"""

import math
import random
import bmesh

from kw_500props_core import (
    MAT_MILLOS_BLUE, MAT_SANTAFE_RED, MAT_YIPAO_GREEN, MAT_CHIVA_YELLOW,
    MAT_MARIMONDA_MAG, MAT_MARIMONDA_GRN, MAT_MARIMONDA_CYN, MAT_WRAPPER_ORANGE,
    MAT_TRANSMI_RED, MAT_TRANSMI_YELLOW, MAT_SILLETA_BLUE, MAT_SILLETA_CREAM,
    MAT_PURE_WHITE, MAT_MATTE_CHARCOAL, MAT_CHROME, MAT_GOLD_BRASS,
    MAT_MUISCA_GOLD, MAT_COPPER_GRECA, MAT_TIRE_RUBBER,
    MAT_SADDLE_TAN, MAT_WOOD_PAISA, MAT_VUELTIAO_WEAVE, MAT_HAZARD_STRIPE,
    MAT_ORCHID_PURPLE, MAT_GLASS_TOON, MAT_EMERALD_GLOW,
    MAT_NITRO_BLUE, MAT_NITRO_FIRE, MAT_HEADLIGHT, MAT_TAILLIGHT, MAT_LED_AMBER,
    MAT_TERRACOTTA_ROOF, MAT_STUCCO_WARM, MAT_STUCCO_YELLOW, MAT_STUCCO_TEAL,
    MAT_STUCCO_PINK, MAT_LADRILLO_BRICK, MAT_CORAL_STONE, MAT_GRANITE_PENOL,
    MAT_BASALT_VOLCANIC, MAT_TATACOA_RED, MAT_TATACOA_GREY, MAT_HALITE_PURPLE,
    MAT_SAND_CARIBE, MAT_SNOW_ANDES, MAT_GLACIER_ICE,
    MAT_GRASS_EMERALD, MAT_GRASS_LUSH_TIP, MAT_GRASS_PARAMO_GOLD,
    MAT_FOLIAGE_DEEP, MAT_FOLIAGE_MID, MAT_FOLIAGE_BRIGHT,
    MAT_GUADUA_GREEN, MAT_FRAILEJON_VELVET, MAT_MACARENIA_RED,
    MAT_BARK_TRUNK, MAT_PALM_TRUNK,
    MAT_WATER_SHALLOW, MAT_WATER_FOAM, MAT_RIVERBED_5COLOR,
    MAT_LAVA_MAGMA, MAT_FIRE_CORE, MAT_FIRE_ORANGE, MAT_SULFUR_YELLOW,
    p_box, p_cyl, p_sphere, p_ico, p_torus, p_tube, p_gable_roof,
)
from kw_500props_mariokart_mountains import (
    p_mountain_cone,
    _clamp_bm_ground,
    _add_cheering_spectator,
)


def _biome_rock_and_cap(m_idx):
    """Returns `(rock_mat, cap_mat, accent_mat, glow_mat, timber_mat)` tailored to biome `1..10`."""
    if m_idx == 1:
        return MAT_GRANITE_PENOL, MAT_GRASS_EMERALD, MAT_CHIVA_YELLOW, MAT_HEADLIGHT, MAT_WOOD_PAISA
    if m_idx == 2:
        return MAT_CORAL_STONE, MAT_FOLIAGE_MID, MAT_MACARENIA_RED, MAT_WATER_FOAM, MAT_WOOD_PAISA
    if m_idx == 3:
        return MAT_CORAL_STONE, MAT_SAND_CARIBE, MAT_STUCCO_YELLOW, MAT_HEADLIGHT, MAT_WOOD_PAISA
    if m_idx == 4:
        return MAT_BASALT_VOLCANIC, MAT_SNOW_ANDES, MAT_GLACIER_ICE, MAT_LAVA_MAGMA, MAT_WOOD_PAISA
    if m_idx == 5:
        return MAT_GRANITE_PENOL, MAT_GRASS_EMERALD, MAT_GUADUA_GREEN, MAT_HEADLIGHT, MAT_GUADUA_GREEN
    if m_idx == 6:
        return MAT_TATACOA_RED, MAT_TATACOA_GREY, MAT_WRAPPER_ORANGE, MAT_FIRE_CORE, MAT_WOOD_PAISA
    if m_idx == 7:
        return MAT_CORAL_STONE, MAT_FOLIAGE_DEEP, MAT_MUISCA_GOLD, MAT_FIRE_ORANGE, MAT_WOOD_PAISA
    if m_idx == 8:
        return MAT_LADRILLO_BRICK, MAT_TATACOA_GREY, MAT_MARIMONDA_CYN, MAT_MARIMONDA_MAG, MAT_MATTE_CHARCOAL
    if m_idx == 9:
        return MAT_HALITE_PURPLE, MAT_TATACOA_GREY, MAT_EMERALD_GLOW, MAT_EMERALD_GLOW, MAT_TATACOA_GREY
    return MAT_SAND_CARIBE, MAT_TATACOA_RED, MAT_MARIMONDA_MAG, MAT_CHIVA_YELLOW, MAT_WOOD_PAISA


# ==============================================================================
# P69: TRACKSIDE TOPOGRAPHIC EMBANKMENT / SNOWDRIFT / ROCK BERM / DUNE (18m)
# ==============================================================================
def make_trackside_topographic_berm(m_idx):
    """
    P69: 18m-long sculpted trackside berm / snowdrift / ash-rock bank / sand dune / barrio terrace.
    Hugs the outer barrier (`+X` away from road, `-X` toward guardrail, `Y` along track = 18m)
    so the road sits inside a rich physical channel instead of floating on a flat plane!
    """
    bm = bmesh.new()
    rock_m, cap_m, acc_m, glow_m, _ = _biome_rock_and_cap(m_idx)

    # Continuous sculpted low-poly embankment base mound (18.5m along Y, 8.2m deep in X)
    for k, (yc, rx, ry, h, sd) in enumerate([
        (-6.2, 4.0, 4.4, 4.6, 691),
        (-1.8, 4.4, 4.8, 6.2, 692),
        (2.6,  4.2, 4.6, 5.5, 693),
        (6.4,  3.8, 4.2, 4.3, 694),
    ]):
        p_mountain_cone(
            bm, (1.2 + (k % 2) * 0.7, yc), rx, ry, h,
            rock_m, cap_m, cap_z_frac=0.48,
            mesa_flat=0.25 if m_idx in (6, 7, 8) else 0.0,
            ridges=5, ridge_amp=0.18, segs=12, rings=5, seed=sd + m_idx * 13,
        )

    # Front curb-hugging snowdrifts / boulders / retaining ledges along X = -2.2m (facing the track!)
    for s_i in range(5):
        yy = -6.8 + s_i * 3.4
        p_ico(
            bm, 1.85 + (s_i % 2) * 0.45,
            (-1.4, yy, 1.15),
            cap_m if m_idx in (1, 3, 4, 5, 10) else rock_m,
            subdiv=1, scale_xyz=(0.95, 1.35, 0.85), jitter=0.14, seed=700 + s_i, flat_bottom=True,
        )

    if m_idx == 4:
        # Glowing volcanic magma crack + glacier ice shards emerging from the snowbank!
        p_box(bm, (0.65, 9.5, 0.35), (-0.8, 0.2, 1.4), MAT_LAVA_MAGMA, rot_deg=(6, 12, 4), flow_uv=True)
        for yy in (-4.2, 3.6):
            p_cyl(bm, 0.75, 0.08, 3.8, (1.8, yy, 4.4), MAT_GLACIER_ICE, segs=6, smooth=False, rot_deg=(8, -12, 0))
    elif m_idx == 8:
        # Stacked Comuna 13 brick retaining terraces + colorful mural panels + warm glowing windows!
        for k, yy in enumerate((-4.5, 0.5, 5.0)):
            p_box(bm, (3.4, 3.8, 3.6 + k * 0.7), (1.4, yy, 2.2), MAT_LADRILLO_BRICK, bevel=0.06)
            p_gable_roof(bm, 1.4, yy, 4.0 + k * 0.7, 3.6, 4.0, 0.9, MAT_TERRACOTTA_ROOF)
            p_box(bm, (0.18, 2.4, 1.4), (-0.35, yy, 2.1), acc_m if k % 2 == 0 else glow_m)
    elif m_idx == 9:
        # Glowing Muzo emerald crystal spires jutting out of the purple halite ledge!
        for yy in (-4.8, 0.0, 4.8):
            p_cyl(bm, 0.85, 0.08, 4.2, (0.8, yy, 3.8), MAT_EMERALD_GLOW, segs=6, smooth=False, rot_deg=(10, -14, 0))
    else:
        # Lush colorful biome bushes / flowers / cacti crowning the embankment!
        for yy in (-5.0, -0.5, 4.4):
            p_sphere(bm, (1.35, 1.55, 1.15), (0.6, yy, 4.5), acc_m if yy == -0.5 else MAT_FOLIAGE_BRIGHT, segs=10, rings=7)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P70: UNDER-TRACK VIADUCT STRUCTURAL PIERS, CROSS-BEAMS & BUTTRESSES (22m x 18m)
# ==============================================================================
def make_undertrack_viaduct_supports(m_idx):
    """
    P70: Heavy structural viaduct trestle / stone arch / concrete piers (`22m` wide across `X`,
    `6.4m` along `Y`, `18.0m` tall from `Z = 0` foundation footings up to `Z = 18.0m` road deck saddle!).
    Placed underneath elevated climbs, ridges, and viaducts so guardrails and asphalt NEVER float!
    """
    bm = bmesh.new()
    rock_m, cap_m, acc_m, glow_m, timber_m = _biome_rock_and_cap(m_idx)
    pier_m = (
        MAT_CORAL_STONE if m_idx in (3, 7) else
        MAT_TATACOA_GREY if m_idx in (8, 9) else
        MAT_BASALT_VOLCANIC if m_idx == 4 else
        MAT_GRANITE_PENOL
    )
    beam_m = timber_m if m_idx in (2, 4, 5, 6, 7, 10) else pier_m

    # Top transverse deck-cradle beam at Z = 17.1..18.0m (supports full 22.4m road + kerbs + walls!)
    p_box(bm, (22.8, 3.2, 1.1), (0, 0, 17.45), beam_m, bevel=0.08)
    p_box(bm, (23.4, 1.8, 0.55), (0, 0, 16.75), acc_m, bevel=0.05)

    # 3 Heavy Vertical Tapered Columns / Masonry Piers + Grounded Rock Footings at X = -9.4, 0.0, +9.4
    for sx in (-9.4, 0.0, 9.4):
        p_ico(bm, 2.6, (sx, 0, 1.4), rock_m, subdiv=1, scale_xyz=(1.2, 1.1, 0.9), flat_bottom=True, seed=710 + int(sx))
        p_box(bm, (3.2, 3.4, 2.2), (sx, 0, 1.1), pier_m, taper_top=0.88, bevel=0.08)
        p_box(bm, (2.3, 2.5, 15.2), (sx, 0, 9.5), pier_m, taper_top=0.82, bevel=0.08)

    # Diagonal Structural Cross-Braces / Gothic or Colonial Arches between the 3 piers!
    for mid_x in (-4.7, 4.7):
        if m_idx in (1, 3, 8, 9):
            # Arched masonry / concrete viaduct vaults!
            p_torus(bm, 4.5, 0.72, (mid_x, 0, 12.6), pier_m, maj_seg=18, min_seg=8, rot_deg=(90, 0, 0))
            p_box(bm, (8.6, 1.8, 1.1), (mid_x, 0, 8.2), beam_m, bevel=0.05)
        else:
            # Heavy timber / steel mountain X-trestle cross-bracing!
            for ang_y in (-34, 34):
                p_box(bm, (9.8, 0.75, 0.75), (mid_x, 0, 12.2), beam_m, rot_deg=(0, ang_y, 0), bevel=0.04)
                p_box(bm, (9.8, 0.75, 0.75), (mid_x, 0, 6.2), beam_m, rot_deg=(0, -ang_y, 0), bevel=0.04)

    # Side Cantilever Brackets under the outer guardrails (X = -10.8 and +10.8)
    for sx in (-1, 1):
        p_box(bm, (3.2, 1.1, 0.85), (sx * 10.3, 0, 15.6), acc_m, rot_deg=(0, sx * -32, 0), bevel=0.04)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P71: COLOSSAL OVER-TRACK NATURAL STONE / GLACIER / VIADUCT ARCH (32m SPAN)
# ==============================================================================
def make_colossal_overtrack_natural_arch(m_idx):
    """
    P71: Massive 34m-wide x 20.5m-tall Natural Stone / Glacier Ice / Tepuy / Colonial Aqueduct Arch!
    Clear inner drivable opening = 24.8m wide (`X in [-12.4, +12.4]`) x 12.4m tall -> zero kart collision,
    dramatic overhead framing as karts blast underneath!
    """
    bm = bmesh.new()
    rock_m, cap_m, acc_m, glow_m, timber_m = _biome_rock_and_cap(m_idx)

    # Massive Left & Right Cliff / Bastion Abutments outside X = +-12.6..19.5m
    for sx in (-1, 1):
        p_mountain_cone(
            bm, (sx * 16.4, 0.0), 4.6, 6.2, 18.5,
            rock_m, cap_m, cap_z_frac=0.62,
            mesa_flat=0.35 if m_idx in (3, 7, 8, 9) else 0.12,
            ridges=5, ridge_amp=0.16, segs=12, rings=6, seed=720 + m_idx + (0 if sx < 0 else 5),
        )

    # Sweeping 9-Segment Sculpted Overhead Rock / Glacier / Masonry Bridge Span (`Z = 13.0..19.5m`)!
    span_segs = 9
    for s_i in range(span_segs):
        f0 = -1.0 + 2.0 * (s_i / float(span_segs))
        f1 = -1.0 + 2.0 * ((s_i + 1) / float(span_segs))
        fm = 0.5 * (f0 + f1)
        xm = fm * 14.8
        arch_z = 13.2 + (1.0 - fm * fm) * 4.4
        tilt_y = math.degrees(math.atan2((1.0 - f1 * f1) * 4.4 - (1.0 - f0 * f0) * 4.4, (f1 - f0) * 14.8))
        p_box(
            bm, (4.2, 6.8, 3.4), (xm, 0.0, arch_z),
            MAT_GLACIER_ICE if m_idx == 4 and s_i % 2 == 1 else rock_m,
            rot_deg=(0, -tilt_y, 0), bevel=0.25,
        )
        # Crown cap (snow / grass / battlements / rails) on top of the arch!
        p_box(
            bm, (4.0, 6.2, 1.1), (xm, 0.0, arch_z + 2.0),
            cap_m, rot_deg=(0, -tilt_y, 0), bevel=0.16,
        )

    if m_idx == 4:
        # Hanging crystalline glacier icicles along the high arch soffit (Z >= 12.2m, clear of karts!)
        for xm in (-8.5, -4.2, 0.0, 4.2, 8.5):
            p_cyl(bm, 0.55, 0.05, 2.4, (xm, -2.4, 13.6), MAT_GLACIER_ICE, segs=6, smooth=False, rot_deg=(180, 0, 0))
            p_cyl(bm, 0.50, 0.05, 2.2, (xm,  2.4, 13.6), MAT_GLACIER_ICE, segs=6, smooth=False, rot_deg=(180, 0, 0))
    elif m_idx == 8:
        # Suspended Medellín Metrocable Gondola Cabin crossing high atop the bridge!
        p_box(bm, (28.0, 0.35, 0.35), (0, 0, 21.2), MAT_CHROME)
        for xm in (-5.5, 5.5):
            p_cyl(bm, 0.08, 0.08, 2.2, (xm, 0, 20.1), MAT_MATTE_CHARCOAL, segs=6)
            p_box(bm, (2.4, 2.2, 2.2), (xm, 0, 18.6), MAT_TRANSMI_RED if xm < 0 else MAT_CHIVA_YELLOW, bevel=0.10)
    elif m_idx in (1, 2, 5, 7):
        # Twin side waterfalls pouring down the outer arch abutments (`X = +-14.2m`, off the road!)
        for sx in (-1, 1):
            p_box(bm, (1.4, 2.2, 13.5), (sx * 13.8, -3.2, 6.8), MAT_WATER_SHALLOW, flow_uv=True)
            p_torus(bm, 1.8, 0.38, (sx * 13.8, -3.4, 0.35), MAT_WATER_FOAM, maj_seg=14, min_seg=6)
    elif m_idx == 9:
        # Giant glowing emerald crystal chandelier cluster at the apex (`Z = 15.8m`)!
        for ox, ang in ((-1.2, -16), (0.0, 0), (1.2, 16)):
            p_cyl(bm, 0.65, 0.06, 3.2, (ox, 0, 15.0), MAT_EMERALD_GLOW, segs=6, smooth=False, rot_deg=(180, ang, 0))

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P72: TOWERING SPLIT-MOUNTAIN CANYON WALL HUGGING CURVES (30m x 30m TALL!)
# ==============================================================================
def make_split_mountain_canyon_wall(m_idx):
    """
    P72: 30m-long x 30m-tall towering canyon-pass mountain face (`Pasa entre montañas`!).
    Placed on BOTH left and right of curves & mountain passes just outside the barriers so the player
    drives through dramatic narrow mountain gorges, glacier walls, tepuys, or stacked barrio hillsides!
    Front cliff face sits near `X = -2.0m`, rising 30m high with dramatic upper overhangs at `Z = 19..28m`.
    """
    bm = bmesh.new()
    rock_m, cap_m, acc_m, glow_m, _ = _biome_rock_and_cap(m_idx)

    # 4 Interlocking Towering Cliff Buttresses + 32m Summit Crags along Y in [-13..+13m]
    specs = [
        (3.8, -10.5, 6.2, 6.5, 24.5, 731),
        (3.2,  -3.6, 6.8, 7.2, 30.5, 732),
        (3.4,   4.0, 6.6, 7.0, 28.5, 733),
        (4.0,  10.8, 6.0, 6.2, 23.5, 734),
    ]
    for xc, yc, rx, ry, h, sd in specs:
        p_mountain_cone(
            bm, (xc, yc), rx, ry, h,
            rock_m, cap_m, cap_z_frac=0.58,
            mesa_flat=0.38 if m_idx in (2, 6, 7) else 0.06,
            ridges=6, ridge_amp=0.20, segs=13, rings=6, seed=sd + m_idx * 17,
        )

    # Dramatic High Canyon Overhang Ledges jutting out toward the road at Z = 17..23m!
    for yc, zz in ((-5.5, 17.5), (2.5, 20.2)):
        p_box(bm, (6.5, 8.2, 2.8), (-0.4, yc, zz), rock_m, rot_deg=(0, -14, 0), bevel=0.30)
        p_box(bm, (5.8, 7.6, 1.0), (-0.4, yc, zz + 1.6), cap_m, rot_deg=(0, -14, 0), bevel=0.18)

    if m_idx == 4:
        # Blazing molten lava vein + blue glacier ice wall ribs!
        p_box(bm, (0.7, 3.2, 22.0), (-2.1, -1.0, 11.5), MAT_LAVA_MAGMA, flow_uv=True)
        for yc in (-7.5, 6.5):
            p_box(bm, (2.2, 3.4, 18.0), (-1.4, yc, 9.5), MAT_GLACIER_ICE, bevel=0.22)
    elif m_idx == 8:
        # Steep Stacked Comuna 13 Hillside Houses climbing 22m up the mountain face!
        house_mats = (MAT_LADRILLO_BRICK, MAT_STUCCO_YELLOW, MAT_STUCCO_TEAL, MAT_STUCCO_PINK, MAT_WRAPPER_ORANGE)
        for tier in range(3):
            for col in range(3):
                hx = -0.6 + tier * 2.2
                hy = -8.5 + col * 8.2 + (tier % 2) * 2.0
                hz = 2.5 + tier * 5.6
                hm = house_mats[(tier + col) % len(house_mats)]
                p_box(bm, (3.4, 4.2, 3.4), (hx, hy, hz), hm, bevel=0.06)
                p_gable_roof(bm, hx, hy, hz + 1.7, 3.6, 4.4, 0.95, MAT_TERRACOTTA_ROOF)
                p_box(bm, (0.15, 0.9, 0.9), (hx - 1.72, hy - 0.8, hz + 0.3), MAT_HEADLIGHT)
                p_box(bm, (0.15, 0.9, 0.9), (hx - 1.72, hy + 0.8, hz + 0.3), glow_m)
    elif m_idx in (1, 2, 5, 7):
        # Twin 22m Canyon Waterfalls plunging down the cliff face into foaming pools!
        for yc in (-3.8, 5.2):
            p_box(bm, (0.85, 2.6, 21.5), (-2.2, yc, 11.0), MAT_WATER_SHALLOW, flow_uv=True)
            p_torus(bm, 1.9, 0.38, (-2.3, yc, 0.36), MAT_WATER_FOAM, maj_seg=14, min_seg=6)
    elif m_idx == 9:
        # Giant glowing green Muzo emerald crystal veins piercing the salt cliff!
        for yc, zz in ((-7.0, 7.5), (0.5, 12.0), (7.5, 8.5)):
            p_cyl(bm, 1.1, 0.10, 6.2, (-1.8, yc, zz), MAT_EMERALD_GLOW, segs=6, smooth=False, rot_deg=(12, -26, 0))

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P73: COLOSSAL CENTRAL INFIELD CRATER / CALDERA / LAGOON ISLAND (56m DIAMETER)
# ==============================================================================
def make_central_infield_crater_caldera(m_idx):
    """
    P73: 56m-diameter sculpted central crater / volcanic caldera / sunken lagoon rim!
    Multi-part: `Crater_Rim_Terrain` (ring of 14 jagged rim cliffs enclosing a sunken basin)
    + `FX_Crater_Core_Pool` (bubbling molten lava lake in M04, glowing emerald abyss in M09,
    5-color Macarena lagoon in M02, or turquoise cove water in M01/M03/M07/M10, or glowing festival plaza!).
    """
    bm_rim = bmesh.new()
    rock_m, cap_m, acc_m, glow_m, _ = _biome_rock_and_cap(m_idx)

    ring_cnt = 14
    for k in range(ring_cnt):
        ang = 2.0 * math.pi * k / float(ring_cnt)
        rad = 22.0 + (k % 3) * 1.8
        cx = math.cos(ang) * rad
        cy = math.sin(ang) * rad
        h = 11.5 + (k % 4) * 2.6
        p_mountain_cone(
            bm_rim, (cx, cy), 6.8, 6.4, h,
            rock_m, cap_m, cap_z_frac=0.58,
            mesa_flat=0.28 if m_idx in (6, 7) else 0.05,
            ridges=5, ridge_amp=0.18, segs=11, rings=5, seed=740 + k + m_idx * 19,
        )

    # Inner stepped rocky island / crater fumarole vent spires!
    for k in range(5):
        ang = 2.0 * math.pi * k / 5.0 + 0.4
        p_ico(
            bm_rim, 3.2, (math.cos(ang) * 11.5, math.sin(ang) * 11.5, 2.2),
            rock_m, subdiv=1, scale_xyz=(1.1, 1.1, 1.4), jitter=0.14, seed=760 + k, flat_bottom=True,
        )
    _clamp_bm_ground(bm_rim, 0.0)

    bm_pool = bmesh.new()
    pool_mat = (
        MAT_LAVA_MAGMA if m_idx == 4 else
        MAT_EMERALD_GLOW if m_idx == 9 else
        MAT_RIVERBED_5COLOR if m_idx == 2 else
        MAT_FIRE_CORE if m_idx == 6 else
        MAT_WATER_SHALLOW
    )
    p_cyl(bm_pool, 20.5, 20.5, 1.2, (0, 0, 0.75), pool_mat, segs=24, flow_uv=True)
    # Concentric bubbling lava / water foam rings!
    ring_m = MAT_FIRE_CORE if m_idx in (4, 6) else (MAT_EMERALD_GLOW if m_idx == 9 else MAT_WATER_FOAM)
    for rr in (7.5, 14.5):
        p_torus(bm_pool, rr, 0.42, (0, 0, 1.38), ring_m, maj_seg=24, min_seg=6)
    _clamp_bm_ground(bm_pool, 0.0)

    return [("Crater_Rim_Terrain", bm_rim, 0.08), ("FX_Crater_Core_Pool", bm_pool, 0.0)]


# ==============================================================================
# P74: CONTINUOUS MARIO KART SPONSOR WALL + TIRES + FLOODLIGHTS (16m)
# ==============================================================================
def make_continuous_mk_sponsor_wall(m_idx, p_mat, acc_mat):
    """
    P74: 16m-long Continuous Mario Kart Race Sponsor Wall with Colorful Colombian GP Billboards,
    Pro-Kart Red/White Tire Chicane Stacks, Waving Pennants & Twin 9.8m Stadium Floodlight Masts!
    """
    bm = bmesh.new()
    # Continuous concrete jersey curb + 4 vibrant angled billboard panels facing `-X` (toward track!)
    p_box(bm, (1.2, 16.2, 0.75), (0, 0, 0.38), MAT_TATACOA_GREY, bevel=0.05)
    panel_mats = (p_mat, MAT_CHIVA_YELLOW, acc_mat, MAT_NITRO_BLUE)
    for k in range(4):
        yy = -6.0 + k * 4.0
        pm = panel_mats[k % 4]
        p_box(bm, (0.35, 3.88, 2.55), (-0.15, yy, 2.02), MAT_MATTE_CHARCOAL, bevel=0.04)
        p_box(bm, (0.18, 3.62, 2.22), (-0.32, yy, 2.02), pm, bevel=0.03)
        # Bold Mario Kart graphic stripe & glowing accent emblem on each billboard!
        p_box(bm, (0.08, 3.40, 0.52), (-0.42, yy, 2.38), MAT_PURE_WHITE)
        p_box(bm, (0.08, 1.65, 0.65), (-0.42, yy, 1.55), MAT_LED_AMBER if k % 2 == 0 else MAT_HEADLIGHT)
        # Rear A-frame steel brace
        p_box(bm, (1.6, 0.22, 0.22), (0.75, yy, 1.5), MAT_CHROME, rot_deg=(0, 38, 0))

    # Front Cushioning Kart Tire Stacks (alternating red/white/rubber stacks!)
    for k in range(5):
        yy = -6.4 + k * 3.2
        for tz, tm in ((0.26, MAT_SANTAFE_RED if k % 2 == 0 else MAT_PURE_WHITE), (0.68, MAT_TIRE_RUBBER)):
            p_torus(bm, 0.46, 0.20, (-0.85, yy, tz), tm, maj_seg=12, min_seg=6)

    # Twin 9.8m Tall Stadium Floodlight Towers + Waving Top Flags!
    for yy in (-7.2, 7.2):
        p_cyl(bm, 0.28, 0.18, 9.2, (0.55, yy, 4.6), MAT_CHROME, segs=10)
        p_box(bm, (0.85, 2.4, 1.1), (0.20, yy, 9.35), MAT_MATTE_CHARCOAL, rot_deg=(0, -18, 0), bevel=0.05)
        for ly in (-0.75, 0.0, 0.75):
            p_box(bm, (0.18, 0.58, 0.72), (-0.22, yy + ly, 9.30), MAT_HEADLIGHT, rot_deg=(0, -18, 0))
        # Waving vertical banner flag attached to mast!
        p_box(bm, (0.08, 1.35, 2.8), (0.55, yy + (0.75 if yy < 0 else -0.75), 6.8), p_mat if yy < 0 else acc_mat, bevel=0.02)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P75: DENSE PRE-CLUSTERED VILLAGE / MOUNTAIN BASECAMP DIORAMA (24m)
# ==============================================================================
def make_clustered_village_basecamp(m_idx, walls_list, trims_list, roof_mat):
    """
    P75: 24m x 15m Dense Pre-Clustered Colombian Micro-Village / Mountain Basecamp!
    Groups 3 staggered regional houses/cabins on a stone/wood plaza with tall smoking chimneys,
    continuous wooden/stone fences, warm street lanterns, stacked crates/barrels, canopy stall,
    and cheering townsfolk — eliminating lonely isolated houses!
    """
    bm = bmesh.new()
    rock_m, cap_m, acc_m, glow_m, timber_m = _biome_rock_and_cap(m_idx)

    # Shared raised stone & cobblestone village terrace platform
    p_box(bm, (13.6, 23.6, 0.75), (1.2, 0.0, 0.38), rock_m, bevel=0.08)

    # 3 Staggered Regional Houses / Mountain Refuges (`(-7.4m)`, `(0.2m)`, `(+7.6m)`) forming a cozy plaza!
    house_specs = [
        (2.4, -7.4, 5.2, 5.8, 4.6, 8.0, 0),
        (3.8,  0.2, 5.8, 6.6, 5.8, -6.0, 1),
        (2.2,  7.6, 5.0, 5.6, 4.4, -10.0, 2),
    ]
    for hx, hy, wx, wy, wz, yaw, idx in house_specs:
        w_mat = walls_list[idx % len(walls_list)]
        t_mat = trims_list[idx % len(trims_list)]
        # Colorful zócalo / stone plinth + main house body + overhanging roof
        p_box(bm, (wx + 0.25, wy + 0.25, 1.05), (hx, hy, 1.25), t_mat, rot_deg=(0, 0, yaw), bevel=0.05)
        p_box(bm, (wx, wy, wz), (hx, hy, 0.75 + wz * 0.5), w_mat, rot_deg=(0, 0, yaw), bevel=0.06)
        p_gable_roof(bm, hx, hy, 0.75 + wz, wx + 0.7, wy + 0.7, 1.75, roof_mat, overhang=0.45)

        # Tall Stone/Brick Chimney on roof (anchor for Unity Chimney Smoke ParticleSystems at Z ~ 8.5m!)
        p_box(bm, (0.95, 0.95, 2.4), (hx + 0.9, hy + 1.2, 0.75 + wz + 1.35), MAT_LADRILLO_BRICK if m_idx != 4 else MAT_BASALT_VOLCANIC, bevel=0.04)
        p_box(bm, (1.15, 1.15, 0.28), (hx + 0.9, hy + 1.2, 0.75 + wz + 2.55), MAT_MATTE_CHARCOAL)

        # Warm Glowing Windows + Wooden Balcony facing `-X` (toward the racetrack!)
        p_box(bm, (0.55, wy * 0.68, 0.24), (hx - wx * 0.52, hy, 3.15), timber_m, rot_deg=(0, 0, yaw))
        for wy_off in (-1.25, 1.25):
            p_box(bm, (0.18, 1.05, 1.25), (hx - wx * 0.51, hy + wy_off, 3.65), MAT_HEADLIGHT, rot_deg=(0, 0, yaw))
        p_box(bm, (0.18, 1.25, 2.05), (hx - wx * 0.51, hy, 1.78), timber_m, rot_deg=(0, 0, yaw))

    # Connecting Front Village Wooden/Stone Fence + 3 Warm Glowing Street Lanterns + Overhead Festoon Cable!
    for seg_y in (-10.2, -3.6, 3.8, 10.2):
        p_box(bm, (0.28, 3.4, 0.20), (-4.6, seg_y, 1.45), timber_m)
        p_box(bm, (0.28, 3.4, 0.20), (-4.6, seg_y, 1.02), timber_m)
        for py in (-1.5, 1.5):
            p_box(bm, (0.34, 0.34, 1.15), (-4.6, seg_y + py, 1.25), timber_m)

    for ly in (-5.2, 0.0, 5.2):
        p_cyl(bm, 0.14, 0.10, 3.6, (-4.4, ly, 2.55), MAT_MATTE_CHARCOAL, segs=8)
        p_sphere(bm, 0.42, (-4.4, ly, 4.45), glow_m if m_idx in (4, 8, 9) else MAT_HEADLIGHT, segs=10, rings=8)

    # Clustered Market Stall Canopy + Stacked Crates / Barrels + 3 Cheering Villagers in the courtyard!
    p_box(bm, (2.6, 3.4, 0.18), (-2.6, -3.6, 3.05), MAT_SANTAFE_RED, rot_deg=(0, -10, 0))
    for cy_off, cm in ((-4.2, timber_m), (-3.1, acc_m), (4.0, timber_m)):
        p_box(bm, (1.05, 1.05, 1.05), (-2.8, cy_off, 1.28), cm, bevel=0.05)
        p_box(bm, (0.88, 0.88, 0.88), (-2.8, cy_off + 0.15, 2.22), trims_list[0], rot_deg=(0, 0, 18), bevel=0.04)

    _add_cheering_spectator(bm, (-3.4, -1.2, 0.75), MAT_CHIVA_YELLOW, MAT_VUELTIAO_WEAVE, 0)
    _add_cheering_spectator(bm, (-3.2,  1.6, 0.75), trims_list[0], None, 1)
    _add_cheering_spectator(bm, (-3.5,  6.2, 0.75), MAT_SANTAFE_RED, MAT_VUELTIAO_WEAVE, 2)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P76: DENSE GEOTHERMAL FUMAROLE & GEYSER FIELD / WATERFALL GROTTO (20m)
# ==============================================================================
def make_geothermal_or_waterfall_cluster(m_idx):
    """
    P76: 20m x 13m Dense Elemental Cluster!
      - Volcanic / Desert / Subterranean (`M04, M06, M09`): 5 clustered smoking fumarole cones,
        glowing thermal magma/sulfur/emerald vents & erupting geysers!
      - Tropical / River / Coastal / Andean (`M01, M02, M03, M05, M07, M08, M10`): Multi-tier rocky
        waterfall grotto with 3 cascading streams, foaming splash pools & lush tropical boulders!
    """
    bm = bmesh.new()
    rock_m, cap_m, acc_m, glow_m, _ = _biome_rock_and_cap(m_idx)

    # Craggy rocky terrace bed
    p_ico(bm, 7.5, (1.0, 0.0, 0.8), rock_m, subdiv=2, scale_xyz=(0.75, 1.35, 0.22), jitter=0.12, seed=761, flat_bottom=True)

    if m_idx in (4, 6, 9):
        vent_glow = MAT_LAVA_MAGMA if m_idx == 4 else (MAT_EMERALD_GLOW if m_idx == 9 else MAT_FIRE_CORE)
        rim_acc = MAT_SULFUR_YELLOW if m_idx == 4 else acc_m
        # 5 Clustered Volcanic Fumarole Chimneys of varied heights (ready to emit tall Unity steam/smoke columns!)
        cones = [
            (-1.2, -6.2, 2.4, 1.0, 3.8),
            ( 1.8, -2.5, 3.2, 1.3, 5.6),
            (-0.8,  0.8, 2.8, 1.1, 4.6),
            ( 2.2,  4.2, 3.5, 1.4, 6.2),
            (-1.4,  6.8, 2.2, 0.9, 3.4),
        ]
        for cx, cy, rb, rt, ch in cones:
            p_cyl(bm, rb, rt, ch, (cx, cy, ch * 0.5), rock_m, segs=10, smooth=False)
            p_torus(bm, rt * 0.95, 0.26, (cx, cy, ch + 0.05), rim_acc, maj_seg=10, min_seg=6)
            p_cyl(bm, rt * 0.72, rt * 0.72, 0.35, (cx, cy, ch + 0.08), vent_glow, segs=10)

        # Glowing thermal pool + erupting geyser column in foreground!
        p_cyl(bm, 3.4, 3.6, 0.45, (-1.8, -1.8, 0.35), vent_glow, segs=16, flow_uv=True)
        p_cyl(bm, 0.75, 0.35, 5.2, (-1.8, -1.8, 2.8), vent_glow, segs=10, flow_uv=True)
    else:
        # Stepped 3-Cascade Waterfall Rock Grotto + Foaming Turquoise Basins!
        for k, (yc, h) in enumerate(((-5.4, 7.5), (0.0, 10.2), (5.4, 8.0))):
            p_mountain_cone(bm, (2.2, yc), 4.0, 4.2, h, rock_m, cap_m, cap_z_frac=0.55, ridges=5, segs=10, rings=5, seed=770 + k)
            p_box(bm, (1.1, 2.4, h - 0.6), (-0.8, yc, h * 0.48), MAT_WATER_SHALLOW, rot_deg=(0, -10, 0), flow_uv=True)
            p_torus(bm, 2.0, 0.36, (-1.6, yc, 0.42), MAT_WATER_FOAM, maj_seg=14, min_seg=6)
        p_cyl(bm, 4.6, 4.8, 0.40, (-1.6, 0.0, 0.25), MAT_WATER_SHALLOW, segs=18, flow_uv=True)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P77: MEGA MARIO KART FESTIVAL LIGHTS & WAVING FLAGS GANTRY (26.4m CLEAR SPAN)
# ==============================================================================
def make_mk_festival_lights_flags_gantry(m_idx, p_mat, acc_mat):
    """
    P77: 26.4m Clear-Span Mario Kart Festival Over-Track Truss Gantry (`X in [-13.2, +13.2]` clear,
    `10.2m` clear road height) loaded with 8 spotlights, glowing race LED header & 11 waving flags!
    """
    bm = bmesh.new()
    # Twin Left/Right Truss Towers at X = -13.8 and +13.8
    for sx in (-1, 1):
        p_box(bm, (2.2, 2.4, 1.2), (sx * 13.8, 0, 0.6), MAT_TATACOA_GREY, bevel=0.06)
        for oy in (-0.75, 0.75):
            p_cyl(bm, 0.28, 0.24, 12.2, (sx * 13.8, oy, 6.7), MAT_CHROME, segs=8)
        for zz in (3.0, 6.0, 9.0):
            p_box(bm, (0.35, 1.6, 0.28), (sx * 13.8, 0, zz), p_mat)

    # Overhead Festival Truss Bridge at Z = 10.6..12.8m
    p_box(bm, (29.2, 1.8, 1.9), (0, 0, 11.4), MAT_MATTE_CHARCOAL, bevel=0.08)
    p_box(bm, (24.0, 0.25, 1.45), (0, -0.98, 11.4), p_mat, bevel=0.04)
    p_box(bm, (24.0, 0.25, 1.45), (0,  0.98, 11.4), p_mat, bevel=0.04)
    # Glowing Center LED Race Ticker Strip
    p_box(bm, (16.5, 0.16, 0.72), (0, -1.10, 11.4), MAT_LED_AMBER)
    p_box(bm, (16.5, 0.16, 0.72), (0,  1.10, 11.4), MAT_NITRO_BLUE)

    # 8 Downward-Angled Race Track Spotlights under the gantry (`Z = 10.15m`, 10m clear!)
    for k in range(8):
        lx = -10.5 + k * 3.0
        p_box(bm, (0.68, 0.75, 0.58), (lx, -0.65, 10.22), MAT_MATTE_CHARCOAL, rot_deg=(24, 0, 0))
        p_box(bm, (0.54, 0.14, 0.44), (lx, -1.02, 10.12), MAT_HEADLIGHT, rot_deg=(24, 0, 0))

    # Crown of 11 Tall Waving Festival Flags atop the Gantry (`Z = 12.4..15.6m`)!
    flag_mats = (MAT_CHIVA_YELLOW, MAT_MILLOS_BLUE, MAT_SANTAFE_RED, acc_mat, MAT_MARIMONDA_MAG)
    for k in range(11):
        fx = -12.0 + k * 2.4
        p_cyl(bm, 0.08, 0.06, 3.2, (fx, 0, 13.9), MAT_PURE_WHITE, segs=6)
        p_box(bm, (1.35, 0.10, 1.95), (fx + 0.68, 0, 14.35), flag_mats[k % len(flag_mats)], rot_deg=(6, 0, 8), bevel=0.02)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P78: STYLIZED LOW-POLY VOLUMETRIC CLOUD / VALLEY MIST BANK (26m)
# ==============================================================================
def make_stylized_volumetric_cloud(m_idx):
    """
    P78: 26m-wide fluffy sculpted cel-shaded low-poly cloud / mountain fog bank!
    Floated around mountain summits, bridges, and valley craters with slow `DriftCloud` motion!
    """
    bm = bmesh.new()
    cloud_m = MAT_SNOW_ANDES if m_idx in (4, 8, 9) else MAT_PURE_WHITE
    puffs = [
        ( 0.0,  0.0, 3.4, (6.2, 4.2, 3.2)),
        (-5.8,  0.4, 2.8, (5.2, 3.6, 2.6)),
        ( 5.8, -0.3, 2.9, (5.4, 3.8, 2.7)),
        (-9.8, -0.2, 2.1, (3.8, 2.9, 2.0)),
        ( 9.9,  0.5, 2.2, (4.0, 3.0, 2.1)),
        (-2.8, -2.4, 2.5, (4.2, 3.0, 2.2)),
        ( 3.2,  2.3, 2.6, (4.4, 3.1, 2.3)),
    ]
    for px, py, pz, sc in puffs:
        p_ico(bm, 1.0, (px, py, pz), cloud_m, subdiv=2, scale_xyz=sc, jitter=0.06, seed=780 + int(abs(px) * 10), flat_bottom=True)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P79: BROKEN BRIDGE / CHASM GAP-JUMP FRAMING SET-PIECE (25m CLEAR ROAD)
# ==============================================================================
def make_broken_bridge_chasm_jump_frame(m_idx, p_mat, acc_mat):
    """
    P79: Dramatic Mario Kart Broken-Bridge / Chasm Launch Framing Set-Piece!
    Clear central road deck (`X in [-12.2, +12.2]`) while massive broken stone/timber/ice bridge
    towers, snapped cantilevered beams, blazing braziers/warning chevrons & banners flank the jump lip!
    """
    bm = bmesh.new()
    rock_m, cap_m, _, glow_m, timber_m = _biome_rock_and_cap(m_idx)

    for sx in (-1, 1):
        # Heavy Bridge Pier Tower + Snapped Upper Girder jutting toward `-Y` (forward over the chasm!)
        p_box(bm, (3.6, 4.6, 9.8), (sx * 13.8, 0.0, 4.9), rock_m, taper_top=0.86, bevel=0.10)
        p_box(bm, (4.0, 5.0, 1.1), (sx * 13.8, 0.0, 10.2), cap_m, bevel=0.08)
        # Snapped wooden/steel suspension girders pointing forward (`-Y`) & upward (`16 deg`) like a launch gate!
        p_box(bm, (1.1, 7.8, 0.95), (sx * 12.9, -3.4, 5.2), timber_m, rot_deg=(18, 0, 0), bevel=0.04)
        p_box(bm, (0.9, 6.2, 0.75), (sx * 12.9, -2.8, 8.2), p_mat, rot_deg=(22, 0, 0), bevel=0.04)

        # Glowing Warning Chevron Arrows (`^^^` / `>>>`) + Blazing Torch Bowl atop each tower!
        for zz in (2.6, 4.6, 6.6):
            p_box(bm, (0.35, 1.4, 0.95), (sx * 11.95, -0.8, zz), MAT_LED_AMBER if zz != 4.6 else MAT_NITRO_FIRE)
        p_cyl(bm, 1.15, 0.75, 0.85, (sx * 13.8, 0.0, 11.1), MAT_MATTE_CHARCOAL, segs=10)
        p_sphere(bm, (1.05, 1.05, 1.55), (sx * 13.8, 0.0, 12.1), glow_m if m_idx in (4, 8, 9) else MAT_FIRE_CORE, segs=10, rings=8)

        # Tall Waving Jump-Zone Banner Flag
        p_cyl(bm, 0.10, 0.08, 4.5, (sx * 14.6, 1.4, 12.8), MAT_CHROME, segs=8)
        p_box(bm, (1.8, 0.10, 3.2), (sx * 15.5, 1.4, 13.4), acc_mat, bevel=0.02)

    _clamp_bm_ground(bm, 0.0)
    return bm


# ==============================================================================
# P80: RUSHING CROSS-TRACK RIVER CROSSING + TWIN 11m WATERFALL CASCADES (32m)
# ==============================================================================
def make_rushing_river_crossing_setpiece(m_idx):
    """
    P80: 36m-wide x 18m-long Rushing Cross-Track River Crossing (`Atraviesa ríos`!)
    Multi-part:
      1. `Road_RiverBed` : Smooth drivable wet riverbed cobbles (`X in [-12.2, +12.2]`, `Z = 0..0.08m`) -> 100% kart speed!
      2. `FX_Water_River`: Translucent foaming rushing river current (`Z = 0.16m`, `flow_uv=True`) -> no collider, UV-scrolled!
      3. `River_Cascades_Banks`: Left (`X = -16.5m`) 12m waterfall cliff pouring INTO the river across the road
         + Right (`X = +16.5m`) rocky rapids gorge & waterfall outfall!
    """
    rock_m, cap_m, acc_m, _, _ = _biome_rock_and_cap(m_idx)
    bed_m = MAT_RIVERBED_5COLOR if m_idx == 2 else (MAT_BASALT_VOLCANIC if m_idx == 4 else MAT_SAND_CARIBE)
    water_m = MAT_WATER_SHALLOW

    # 1. Drivable Smooth Wet Riverbed (`Road_RiverBed`)
    bm_bed = bmesh.new()
    p_box(bm_bed, (24.6, 16.5, 0.10), (0.0, 0.0, 0.05), bed_m, bevel=0.03)
    _clamp_bm_ground(bm_bed, 0.0)

    # 2. Translucent Rushing River Sheet + Whitewater Rapids Foam Streaks (`FX_Water_River`)
    bm_water = bmesh.new()
    p_box(bm_water, (31.0, 15.6, 0.12), (0.0, 0.0, 0.14), water_m, flow_uv=True)
    for yy in (-5.5, -1.8, 1.8, 5.5):
        p_box(bm_water, (28.5, 0.75, 0.06), (0.0, yy, 0.21), MAT_WATER_FOAM, flow_uv=True)
    # Twin side waterfall curtains (`X = -14.2m` pouring down onto the track river, `X = +14.8m` spilling down!)
    p_box(bm_water, (2.2, 7.5, 11.5), (-14.4, 0.0, 5.8), water_m, rot_deg=(0, 14, 0), flow_uv=True)
    p_torus(bm_water, 3.2, 0.42, (-13.0, 0.0, 0.28), MAT_WATER_FOAM, maj_seg=18, min_seg=6)
    p_torus(bm_water, 2.8, 0.38, ( 13.2, 0.0, 0.26), MAT_WATER_FOAM, maj_seg=18, min_seg=6)
    _clamp_bm_ground(bm_water, 0.0)

    # 3. Flanking Waterfall Cliff (`X < -12.6m`) & Gorge Boulders (`X > +12.6m`) — 100% clear of road!
    bm_banks = bmesh.new()
    p_mountain_cone(bm_banks, (-17.5, 0.0), 5.2, 8.2, 13.5, rock_m, cap_m, cap_z_frac=0.58, ridges=5, segs=12, rings=5, seed=801 + m_idx)
    p_mountain_cone(bm_banks, ( 17.2, 0.0), 4.6, 7.6,  8.5, rock_m, cap_m, cap_z_frac=0.55, ridges=5, segs=12, rings=5, seed=802 + m_idx)
    for sx in (-1, 1):
        for yy in (-6.8, 6.8):
            p_ico(bm_banks, 2.1, (sx * 13.6, yy, 1.2), rock_m, subdiv=1, scale_xyz=(1.0, 1.2, 0.9), flat_bottom=True, seed=810 + int(yy))
            p_sphere(bm_banks, (1.2, 1.2, 0.95), (sx * 14.2, yy, 2.5), acc_m if yy > 0 else MAT_FOLIAGE_BRIGHT, segs=10, rings=7)
    _clamp_bm_ground(bm_banks, 0.0)

    return [
        ("Road_RiverBed", bm_bed, 0.0),
        ("FX_Water_River", bm_water, 0.0),
        ("River_Cascades_Banks", bm_banks, 0.045),
    ]


# ==============================================================================
# MASTER EXTENSION HOOK -> RETURNS SLOTS P69..P80 (12 NEW PROPS PER BIOME!)
# ==============================================================================
def generate_adventure_density_specs(m_idx, cfg):
    """Returns 12 `(prop_name, category, builder_fn)` tuples (`P69..P80`) for map `m_idx` (`1..10`)."""
    mid = cfg["id"]
    p_mat = cfg["trims"][0]
    acc_mat = cfg["trims"][1 % len(cfg["trims"])]
    walls_l = cfg["walls"]
    trims_l = cfg["trims"]
    roof_m = cfg["roof"]

    return [
        (f"{mid}_P69_Terreno_Talud_Borde_18m",           "terrain_berm",     lambda m=m_idx: make_trackside_topographic_berm(m)),
        (f"{mid}_P70_Soporte_Viaducto_Pilares_22m",      "viaduct_support",  lambda m=m_idx: make_undertrack_viaduct_supports(m)),
        (f"{mid}_P71_Arco_Puente_Natural_Gigante_32m",   "natural_arch",     lambda m=m_idx: make_colossal_overtrack_natural_arch(m)),
        (f"{mid}_P72_Muralla_Canon_Montanas_30m",        "canyon_wall_tall", lambda m=m_idx: make_split_mountain_canyon_wall(m)),
        (f"{mid}_P73_Crater_Caldera_Central_56m",        "central_crater",   lambda m=m_idx: make_central_infield_crater_caldera(m)),
        (f"{mid}_P74_Valla_Publicitaria_Continua_16m",   "mk_sponsor_wall",  lambda m=m_idx, pm=p_mat, am=acc_mat: make_continuous_mk_sponsor_wall(m, pm, am)),
        (f"{mid}_P75_Cluster_Pueblo_Campamento_24m",     "village_cluster",  lambda m=m_idx, wl=walls_l, tl=trims_l, rm=roof_m: make_clustered_village_basecamp(m, wl, tl, rm)),
        (f"{mid}_P76_Cluster_Geotermico_Cascadas_20m",   "geothermal_group", lambda m=m_idx: make_geothermal_or_waterfall_cluster(m)),
        (f"{mid}_P77_Portico_MarioKart_Banderas_Luces",  "mk_light_gantry",  lambda m=m_idx, pm=p_mat, am=acc_mat: make_mk_festival_lights_flags_gantry(m, pm, am)),
        (f"{mid}_P78_Nube_Volumetrica_Estilizada_26m",   "stylized_cloud",   lambda m=m_idx: make_stylized_volumetric_cloud(m)),
        (f"{mid}_P79_Puente_Roto_Salto_Abismo_24m",      "broken_bridge",    lambda m=m_idx, pm=p_mat, am=acc_mat: make_broken_bridge_chasm_jump_frame(m, pm, am)),
        (f"{mid}_P80_Cruce_Rio_Caudaloso_32m",           "river_crossing",   lambda m=m_idx: make_rushing_river_crossing_setpiece(m)),
    ]
