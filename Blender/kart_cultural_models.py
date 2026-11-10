"""
Builds all 10 Fluid, Professional Colombian Cultural Kart Bodies + 30 Modular Props
(10 Front Bumpers, 10 Rear Turbos/Spoilers, 10 Toppers) using Catmull-Rom spline lofts,
curved 3D tubes, swept airfoil wings, arched fenders, and multi-slot Blender Cel-Shading
Node Materials.
"""
import math
import bpy
import bmesh
from mathutils import Vector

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
)
from kart_mesh_primitives import (
    add_box, add_cyl, add_sphere, add_faceted_gem, add_torus,
    add_spline_loft, add_spline_tube, add_wheel_arch_fender,
    add_swept_wing, add_revolved_profile_x, merge_part,
    finalize_toon_mesh, attach_toon_modifiers,
)

KART_SPECS = [
    (1,  "Millonarios",        "El Embajador Azul"),
    (2,  "SantaFe",            "El Leon Cardenal"),
    (3,  "Cafe_Yipao",         "Yipao Cafetero Willys"),
    (4,  "Chiva_Rumbera",      "La Chiva Rumbera"),
    (5,  "Carnaval_Marimonda", "Marimonda Turbo"),
    (6,  "ElDorado_Muisca",    "El Dorado Muisca"),
    (7,  "Tienda_Chocoramo",   "Tienda Retro Turbo"),
    (8,  "TransMilenio_B99",   "Expreso Capitalino B99"),
    (9,  "Silletero_Flores",   "Silletero de las Flores"),
    (10, "Chiguiro_Llanero",   "Chiguiro de los Llanos"),
]


def add_wavy_glaze_cap(bm_dst, center, size_xyz, mat_id=MAT_CHOCO_GLAZE, waves_y=4, waves_x=2, amp=0.028):
    """
    Builds a smooth rounded chocolate glaze cap whose lower drip skirt undulates
    sinusoidally around the perimeter (for authentic Chocoramo dripping chocolate!).
    """
    bm = bmesh.new()
    cx, cy, cz = center
    hx, hy, hz = size_xyz[0] * 0.5, size_xyz[1] * 0.5, size_xyz[2] * 0.5
    n_ring = 36
    # 4 vertical levels from undulating drip hem up to domed chocolate top
    levels = [
        (0.0, 1.02, True),
        (0.45, 1.03, False),
        (0.82, 0.96, False),
        (1.00, 0.72, False),
    ]
    rings = []
    for (zf, scale_r, do_wave) in levels:
        ring = []
        for k in range(n_ring):
            ang = 2.0 * math.pi * k / n_ring
            ca, sa = math.cos(ang), math.sin(ang)
            px = math.copysign(abs(ca) ** 0.72, ca) * hx * scale_r
            py = math.copysign(abs(sa) ** 0.72, sa) * hy * scale_r
            wave = math.sin(ang * (waves_y * 2)) * amp if do_wave else 0.0
            pz = -hz + zf * (2.0 * hz) + wave
            ring.append(bm.verts.new((cx + px, cy + py, cz + pz)))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r1, r2 = rings[i], rings[i + 1]
        for k in range(n_ring):
            nk = (k + 1) % n_ring
            bm.faces.new((r1[k], r1[nk], r2[nk], r2[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    merge_part(bm_dst, bm, mat_id, smooth=True)


def add_pro_kart_chassis_and_cockpit(
    bm,
    seat_mat=MAT_SEAT_DARK,
    frame_mat=MAT_MATTE_CHARCOAL,
    spring_mat=MAT_SANTAFE_RED,
    show_rear_engine=True,
):
    """
    Fluid molded undertray, double-wishbone suspension + coilover shocks,
    ergonomic spline-lofted racing bucket seat, steering pod & 3-spoke wheel.
    """
    # 1. Aerodynamic Molded Undertray Bellypan
    add_spline_loft(bm, [
        (0.0, -1.06, 0.165, 0.20, 0.032),
        (0.0, -0.68, 0.165, 0.30, 0.036),
        (0.0,  0.00, 0.160, 0.38, 0.038),
        (0.0,  0.68, 0.170, 0.34, 0.038),
        (0.0,  0.94, 0.185, 0.26, 0.032),
    ], frame_mat, samples_per_seg=4, ring_pts=20, power=0.68)

    # 2. Double-Wishbone Suspension Arms + Steering Knuckles + Coilover Shocks
    for sx in (-1, 1):
        # Front upper & lower curved A-arms reaching wheel hub (±0.50, -0.68, 0.25)
        add_spline_tube(bm, [
            (sx * 0.20, -0.54, 0.21),
            (sx * 0.36, -0.62, 0.22),
            (sx * 0.48, -0.68, 0.23),
        ], 0.017, frame_mat, samples_per_seg=3, sides=10)
        add_spline_tube(bm, [
            (sx * 0.20, -0.80, 0.21),
            (sx * 0.36, -0.74, 0.22),
            (sx * 0.48, -0.68, 0.23),
        ], 0.017, frame_mat, samples_per_seg=3, sides=10)
        add_spline_tube(bm, [
            (sx * 0.22, -0.66, 0.30),
            (sx * 0.37, -0.67, 0.28),
            (sx * 0.47, -0.68, 0.27),
        ], 0.014, MAT_CHROME, samples_per_seg=3, sides=10)
        # Angled Front Coilover Shock Absorber
        add_spline_tube(bm, [
            (sx * 0.21, -0.68, 0.38),
            (sx * 0.41, -0.68, 0.25),
        ], 0.022, spring_mat, samples_per_seg=2, sides=10)
        add_cyl(bm, 0.036, 0.036, 0.09, (sx * 0.48, -0.68, 0.25), frame_mat, segs=16, rot_deg=(0, 90, 0))

        # Rear Axle Drive Housing & Suspension Struts reaching (±0.52, +0.68, 0.27)
        add_spline_tube(bm, [
            (sx * 0.22, 0.56, 0.24),
            (sx * 0.39, 0.63, 0.26),
            (sx * 0.52, 0.68, 0.27),
        ], 0.024, frame_mat, samples_per_seg=3, sides=12)
        add_spline_tube(bm, [
            (sx * 0.24, 0.68, 0.41),
            (sx * 0.44, 0.68, 0.28),
        ], 0.024, spring_mat, samples_per_seg=2, sides=10)
    add_cyl(bm, 0.034, 0.034, 1.06, (0.0, 0.68, 0.27), MAT_CHROME, segs=16, rot_deg=(0, 90, 0))

    # 3. Ergonomic Contoured Racing Bucket Seat (aligned with Socket_Driver = 0, 0.10, 0.22)
    add_spline_loft(bm, [
        (0.0, -0.08, 0.23, 0.22, 0.045),
        (0.0,  0.12, 0.22, 0.23, 0.048),
        (0.0,  0.29, 0.25, 0.22, 0.055),
        (0.0,  0.36, 0.40, 0.21, 0.055),
        (0.0,  0.41, 0.58, 0.18, 0.050),
        (0.0,  0.44, 0.72, 0.13, 0.042),
    ], seat_mat, samples_per_seg=4, ring_pts=20, power=0.72)
    # Sculpted Side Thigh & Rib Bolsters
    for sx in (-1, 1):
        add_spline_tube(bm, [
            (sx * 0.22, -0.05, 0.26),
            (sx * 0.23,  0.16, 0.28),
            (sx * 0.22,  0.33, 0.38),
            (sx * 0.19,  0.40, 0.56),
        ], [0.034, 0.042, 0.042, 0.030], seat_mat, samples_per_seg=4, sides=12)

    # 4. Steering Column, Digital Gauge Pod & Contoured 3-Spoke Steering Wheel
    add_spline_tube(bm, [
        (0.0, -0.56, 0.30),
        (0.0, -0.41, 0.44),
        (0.0, -0.26, 0.57),
    ], 0.024, MAT_CHROME, samples_per_seg=3, sides=12)
    add_torus(bm, 0.132, 0.022, (0.0, -0.26, 0.57), frame_mat, maj_seg=24, min_seg=10, rot_deg=(48, 0, 0))
    add_cyl(bm, 0.042, 0.038, 0.032, (0.0, -0.26, 0.57), MAT_CHROME, segs=16, rot_deg=(48, 0, 0))
    for sp_ang in (-90, 30, 150):
        ra = math.radians(sp_ang)
        add_box(bm, (0.024, 0.016, 0.11), (math.cos(ra) * 0.065, -0.26 - math.sin(ra) * 0.045, 0.57 + math.sin(ra) * 0.045), MAT_CHROME, rot_deg=(48, 0, sp_ang), bevel=0.004)

    # Gas & Brake Pedals
    for px, pmat in ((-0.12, MAT_TAILLIGHT), (0.12, MAT_CHROME)):
        add_box(bm, (0.075, 0.032, 0.12), (px, -0.78, 0.25), pmat, rot_deg=(28, 0, 0), bevel=0.006)

    # 5. Exposed Mechanical Twin-Cam Rear Kart Engine Detail (visible behind seat!)
    if show_rear_engine:
        add_box(bm, (0.34, 0.28, 0.18), (0.0, 0.66, 0.34), MAT_MATTE_CHARCOAL, bevel=0.025)
        for sx in (-1, 1):
            add_box(bm, (0.12, 0.24, 0.10), (sx * 0.12, 0.66, 0.44), MAT_CHROME, rot_deg=(0, sx * 18, 0), bevel=0.015)
            for cy_off in (-0.06, 0.06):
                add_cyl(bm, 0.024, 0.032, 0.07, (sx * 0.14, 0.66 + cy_off, 0.51), MAT_GOLD_BRASS, segs=12, rot_deg=(0, sx * 18, 0))


def add_aero_kart_monocoque(
    bm,
    primary_mat,
    sidepod_mat=None,
    trim_mat=MAT_PURE_WHITE,
    skirt_mat=MAT_MATTE_CHARCOAL,
    nose_tip_z=0.23,
    cowling_z=0.48,
):
    """
    Builds ONE seamless, liquid-smooth aerodynamic racing-kart body:
      - Tapered aerodynamic nosecone -> high steering cowling
      - Continuous curved cockpit coaming rails wrapping smoothly around the seat
      - Flared sculpted sidepods with air-intake scoops & ground-effect skirts
      - Sculpted rear engine deck cowling behind the headrest
    """
    sp_mat = sidepod_mat if sidepod_mat is not None else primary_mat

    # 1. Flowing Nosecone -> Front Cowling
    add_spline_loft(bm, [
        (0.0, -1.16, nose_tip_z, 0.14, 0.065),
        (0.0, -0.94, nose_tip_z + 0.07, 0.24, 0.115),
        (0.0, -0.66, cowling_z - 0.07, 0.31, 0.155),
        (0.0, -0.40, cowling_z, 0.33, 0.175),
        (0.0, -0.26, cowling_z - 0.03, 0.31, 0.140),
    ], primary_mat, samples_per_seg=5, ring_pts=24, power=0.80)

    # 2. Seamless Left & Right Cockpit Coaming -> Flared Aero Sidepods -> Rear Haunches!
    for sx in (-1, 1):
        add_spline_loft(bm, [
            (sx * 0.24, -0.52, 0.36, 0.095, 0.115),
            (sx * 0.34, -0.26, 0.34, 0.135, 0.130),
            (sx * 0.40,  0.06, 0.32, 0.155, 0.135),
            (sx * 0.41,  0.36, 0.33, 0.150, 0.140),
            (sx * 0.34,  0.60, 0.37, 0.140, 0.145),
            (sx * 0.25,  0.84, 0.40, 0.125, 0.130),
        ], sp_mat, samples_per_seg=5, ring_pts=22, power=0.78)

        # Upper Sidepod Aero Trim Winglet & Radiator Air-Intake Scoop
        add_spline_loft(bm, [
            (sx * 0.37, -0.26, 0.41, 0.085, 0.035),
            (sx * 0.43,  0.06, 0.41, 0.115, 0.042),
            (sx * 0.43,  0.36, 0.42, 0.110, 0.042),
        ], trim_mat, samples_per_seg=4, ring_pts=18, power=0.75)
        add_box(bm, (0.11, 0.06, 0.11), (sx * 0.42, -0.26, 0.31), MAT_MATTE_CHARCOAL, rot_deg=(0, 0, sx * -14), bevel=0.015)

        # Ground-Effect Lower Side-Skirt Splitter Blade
        add_spline_loft(bm, [
            (sx * 0.36, -0.34, 0.185, 0.09, 0.022),
            (sx * 0.45,  0.08, 0.185, 0.13, 0.024),
            (sx * 0.44,  0.44, 0.190, 0.12, 0.024),
        ], skirt_mat, samples_per_seg=3, ring_pts=16, power=0.65)

    # 3. Sculpted Rear Engine Deck & Airbox Roll-Hoop Cowling
    add_spline_loft(bm, [
        (0.0, 0.44, 0.46, 0.23, 0.15),
        (0.0, 0.62, 0.49, 0.27, 0.16),
        (0.0, 0.84, 0.44, 0.28, 0.14),
        (0.0, 0.96, 0.40, 0.24, 0.11),
    ], primary_mat, samples_per_seg=4, ring_pts=22, power=0.78)


def build_all_10_bodies(mat_lib, mat_out):
    bodies = {}

    # =========================================================================
    # 01. MILLONARIOS ("El Embajador Azul") — Sleek Royal-Blue F1-Kart Monocoque
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, spring_mat=MAT_MILLOS_BLUE)
    add_aero_kart_monocoque(bm, MAT_MILLOS_BLUE, sidepod_mat=MAT_MILLOS_BLUE, trim_mat=MAT_PURE_WHITE, skirt_mat=MAT_GOLD_BRASS)
    # Raised White & Gold Championship Hood Shield Spear (Blueprint 01)
    add_spline_loft(bm, [
        (0.0, -1.12, 0.26, 0.05, 0.025),
        (0.0, -0.84, 0.37, 0.16, 0.045),
        (0.0, -0.50, 0.50, 0.21, 0.052),
        (0.0, -0.34, 0.52, 0.17, 0.040),
    ], MAT_PURE_WHITE, samples_per_seg=4, ring_pts=20, power=0.75)
    # Embossed Royal-Blue & Gold Crest Emblem on Hood + Side Racing Roundels (#16)
    add_spline_loft(bm, [
        (0.0, -0.82, 0.41, 0.04, 0.022),
        (0.0, -0.68, 0.47, 0.11, 0.026),
        (0.0, -0.55, 0.52, 0.10, 0.024),
    ], MAT_MILLOS_BLUE, samples_per_seg=3, ring_pts=16)
    add_spline_tube(bm, [
        (0.0, -1.11, 0.27), (0.0, -0.85, 0.39), (0.0, -0.52, 0.53)
    ], 0.012, MAT_GOLD_BRASS, samples_per_seg=4, sides=10)
    for sx in (-1, 1):
        add_cyl(bm, 0.095, 0.095, 0.025, (sx * 0.555, 0.12, 0.32), MAT_PURE_WHITE, segs=22, rot_deg=(0, 90, 0))
        add_torus(bm, 0.095, 0.010, (sx * 0.562, 0.12, 0.32), MAT_GOLD_BRASS, maj_seg=22, min_seg=8, rot_deg=(0, 90, 0))
    bodies[1] = finalize_toon_mesh("Body_01_Millonarios", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 02. SANTA FE ("El León Cardenal") — Muscular Red Monocoque + Fluid 3D Lion Head & Flowing Mane
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, spring_mat=MAT_GOLD_BRASS)
    add_aero_kart_monocoque(bm, MAT_SANTAFE_RED, sidepod_mat=MAT_SANTAFE_RED, trim_mat=MAT_PURE_WHITE, skirt_mat=MAT_GOLD_BRASS)
    # Fluidly Sculpted 3D Roaring Lion Cranium & Muzzle integrated seamlessly onto Nosecone!
    add_spline_loft(bm, [
        (0.0, -1.13, 0.28, 0.11, 0.075),
        (0.0, -0.96, 0.36, 0.17, 0.115),
        (0.0, -0.74, 0.45, 0.23, 0.145),
        (0.0, -0.50, 0.51, 0.24, 0.130),
    ], MAT_SANTAFE_RED, samples_per_seg=4, ring_pts=22, power=0.84)
    # Sculpted Lion Nose Tip, Open Lower Jaw & Curved Fangs
    add_sphere(bm, (0.065, 0.055, 0.042), (0.0, -1.13, 0.33), MAT_MATTE_CHARCOAL, segs=16, rings=12)
    add_spline_loft(bm, [
        (0.0, -1.11, 0.22, 0.085, 0.035),
        (0.0, -0.95, 0.25, 0.130, 0.048),
    ], MAT_SANTAFE_MANE, samples_per_seg=3, ring_pts=16)
    # Center Dorsal Mane Crest
    add_spline_tube(bm, [
        (0.0, -0.82, 0.53), (0.0, -0.60, 0.58), (0.0, -0.38, 0.55)
    ], [0.045, 0.068, 0.032], MAT_SANTAFE_MANE, samples_per_seg=4, sides=14, scale_profile=(1.2, 0.7))

    for sx in (-1, 1):
        # Fierce Brow Ridge + Glowing Golden Lion Eyes + Curved Ivory Fangs
        add_spline_tube(bm, [
            (sx * 0.04, -0.95, 0.44), (sx * 0.12, -0.88, 0.47), (sx * 0.19, -0.78, 0.46)
        ], [0.024, 0.032, 0.022], MAT_SANTAFE_RED, samples_per_seg=3, sides=10)
        add_sphere(bm, (0.038, 0.052, 0.028), (sx * 0.11, -0.89, 0.44), MAT_GOLD_BRASS, segs=14, rings=10, rot_deg=(12, sx * -18, sx * 15))
        add_spline_tube(bm, [
            (sx * 0.075, -1.07, 0.29), (sx * 0.082, -1.10, 0.24), (sx * 0.072, -1.11, 0.20)
        ], [0.020, 0.013, 0.003], MAT_PURE_WHITE, samples_per_seg=3, sides=10)

        # 3 Pairs of Flowing Curved Mane Locks Sweeping Back Over Cowling (Blueprint 02!)
        add_spline_tube(bm, [
            (sx * 0.11, -0.82, 0.50), (sx * 0.20, -0.60, 0.53), (sx * 0.25, -0.36, 0.49)
        ], [0.040, 0.058, 0.024], MAT_SANTAFE_MANE, samples_per_seg=4, sides=12, scale_profile=(1.3, 0.65))
        add_spline_tube(bm, [
            (sx * 0.17, -0.80, 0.43), (sx * 0.28, -0.56, 0.45), (sx * 0.34, -0.32, 0.42)
        ], [0.038, 0.052, 0.022], MAT_SANTAFE_MANE, samples_per_seg=4, sides=12, scale_profile=(1.2, 0.65))
        add_spline_tube(bm, [
            (sx * 0.15, -0.86, 0.35), (sx * 0.27, -0.64, 0.36), (sx * 0.36, -0.40, 0.35)
        ], [0.030, 0.042, 0.018], MAT_GOLD_BRASS, samples_per_seg=4, sides=12, scale_profile=(1.1, 0.6))

        # Golden Winged Claw Strakes & White Racing Number Roundel on Sidepods
        for st_i in range(2):
            add_spline_tube(bm, [
                (sx * 0.54, -0.18 + st_i * 0.12, 0.26 + st_i * 0.05),
                (sx * 0.56,  0.02 + st_i * 0.10, 0.30 + st_i * 0.05),
            ], [0.012, 0.024], MAT_GOLD_BRASS, samples_per_seg=3, sides=10)
        add_cyl(bm, 0.092, 0.092, 0.025, (sx * 0.555, 0.22, 0.32), MAT_PURE_WHITE, segs=22, rot_deg=(0, 90, 0))
    bodies[2] = finalize_toon_mesh("Body_02_SantaFe", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 03. CAFÉ YIPAO ("Yipao Cafetero Willys") — Classic Curved-Edge Jeep Willys CJ-2A
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, seat_mat=MAT_SEAT_DARK, spring_mat=MAT_CHIVA_YELLOW, show_rear_engine=False)
    # Rounded Tapered Willys Bonnet with Center Seam Spear & Paisa Hood Stripes
    add_spline_loft(bm, [
        (0.0, -1.11, 0.43, 0.31, 0.12),
        (0.0, -0.86, 0.45, 0.33, 0.13),
        (0.0, -0.42, 0.47, 0.35, 0.14),
    ], MAT_YIPAO_GREEN, samples_per_seg=4, ring_pts=24, power=0.62, flat_bottom=0.6)
    add_spline_tube(bm, [(0.0, -1.10, 0.56), (0.0, -0.42, 0.61)], 0.014, MAT_YIPAO_GREEN, samples_per_seg=3, sides=10)
    # Recessed Willys 7-Slot Vertical Grille Plate + Chrome Bezel Round Headlamps
    add_box(bm, (0.62, 0.07, 0.29), (0.0, -1.09, 0.39), MAT_YIPAO_GREEN, bevel=0.025)
    for g in range(-3, 4):
        add_box(bm, (0.030, 0.035, 0.175), (g * 0.056, -1.12, 0.39), MAT_MATTE_CHARCOAL, bevel=0.006)
    for sx in (-1, 1):
        # Chrome-ringed glowing Willys Headlights + Amber Turn Indicators
        add_torus(bm, 0.062, 0.012, (sx * 0.24, -1.12, 0.44), MAT_CHROME, maj_seg=20, min_seg=8, rot_deg=(90, 0, 0))
        add_sphere(bm, (0.056, 0.026, 0.056), (sx * 0.24, -1.12, 0.44), MAT_HEADLIGHT, segs=16, rings=12)
        add_sphere(bm, (0.024, 0.016, 0.024), (sx * 0.24, -1.12, 0.32), MAT_LED_AMBER, segs=12, rings=8)
        # Decorative Red/Yellow Hood Stripes
        add_spline_tube(bm, [(sx * 0.20, -1.08, 0.555), (sx * 0.25, -0.44, 0.60)], 0.013, MAT_SANTAFE_RED, samples_per_seg=3, sides=8)

        # Authentic 180-deg Arched Red Willys Front & Rear Fenders + Running Boards + Chrome Side Exhaust!
        add_wheel_arch_fender(bm, (sx * 0.46, -0.68, 0.25), 0.285, 0.21, 0.038, MAT_YIPAO_GREEN, ang_start_deg=5, ang_end_deg=175)
        add_wheel_arch_fender(bm, (sx * 0.48,  0.68, 0.27), 0.305, 0.22, 0.042, MAT_SANTAFE_RED, ang_start_deg=-10, ang_end_deg=190)
        # Lower Tub Doorway Cutout + Paisa Folkloric Trim Panel + Chrome Side Exhaust Pipe
        add_box(bm, (0.12, 0.84, 0.16), (sx * 0.36, 0.04, 0.29), MAT_YIPAO_GREEN, bevel=0.02)
        add_box(bm, (0.03, 0.76, 0.075), (sx * 0.42, 0.04, 0.29), MAT_CHIVA_FILETEADO, bevel=0.008)
        add_spline_tube(bm, [
            (sx * 0.41, -0.32, 0.20), (sx * 0.43, 0.05, 0.20), (sx * 0.43, 0.36, 0.20)
        ], 0.024, MAT_CHROME, samples_per_seg=3, sides=12)
        # Round Black Willys Side Mirror
        add_spline_tube(bm, [(sx * 0.37, -0.36, 0.53), (sx * 0.47, -0.34, 0.58)], 0.010, MAT_MATTE_CHARCOAL, samples_per_seg=2, sides=8)
        add_cyl(bm, 0.042, 0.042, 0.018, (sx * 0.48, -0.34, 0.59), MAT_MATTE_CHARCOAL, segs=16, rot_deg=(80, 0, sx * -15))

    # Slanted Willys Fold-Down Windshield Frame + Cartoon Tinted Glass
    add_spline_tube(bm, [
        (-0.33, -0.40, 0.52), (-0.31, -0.33, 0.80), (0.31, -0.33, 0.80), (0.33, -0.40, 0.52)
    ], 0.022, MAT_YIPAO_GREEN, samples_per_seg=3, sides=12)
    add_box(bm, (0.58, 0.022, 0.25), (0.0, -0.365, 0.66), MAT_GLASS_TOON, rot_deg=(-14, 0, 0), bevel=0.006)
    # Rear Willys Cargo Tub + Smooth Bent-Tube Steel Rollbar Hoop
    add_box(bm, (0.72, 0.52, 0.28), (0.0, 0.70, 0.37), MAT_YIPAO_GREEN, bevel=0.025)
    add_spline_tube(bm, [
        (-0.32, 0.46, 0.50), (-0.30, 0.50, 0.84), (0.0, 0.51, 0.86), (0.30, 0.50, 0.84), (0.32, 0.46, 0.50)
    ], 0.024, MAT_CHROME, samples_per_seg=4, sides=14)
    bodies[3] = finalize_toon_mesh("Body_03_Cafe_Yipao", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 04. CHIVA RUMBERA ("Bus Escalera") — Curved Folkloric Hood, Arches & Wooden Roof Rack
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, seat_mat=MAT_SEAT_DARK, spring_mat=MAT_MILLOS_BLUE, show_rear_engine=False)
    # Rounded Vintage Ford-Style Chiva Engine Bonnet (Yellow + Royal-Blue Inset Crest)
    add_spline_loft(bm, [
        (0.0, -1.11, 0.41, 0.31, 0.14),
        (0.0, -0.84, 0.44, 0.34, 0.155),
        (0.0, -0.42, 0.47, 0.37, 0.17),
    ], MAT_CHIVA_YELLOW, samples_per_seg=4, ring_pts=24, power=0.66, flat_bottom=0.55)
    add_spline_loft(bm, [
        (0.0, -1.05, 0.53, 0.19, 0.028),
        (0.0, -0.74, 0.57, 0.24, 0.032),
        (0.0, -0.44, 0.61, 0.27, 0.032),
    ], MAT_MILLOS_BLUE, samples_per_seg=3, ring_pts=18)
    # Classic Chrome 2-Column Louvered Chiva Radiator Grille
    add_box(bm, (0.34, 0.06, 0.26), (0.0, -1.10, 0.39), MAT_CHROME, bevel=0.022)
    for col_x in (-0.075, 0.075):
        add_box(bm, (0.10, 0.03, 0.20), (col_x, -1.125, 0.39), MAT_MATTE_CHARCOAL, bevel=0.008)

    for sx in (-1, 1):
        add_torus(bm, 0.060, 0.012, (sx * 0.25, -1.11, 0.41), MAT_CHROME, maj_seg=18, min_seg=8, rot_deg=(90, 0, 0))
        add_sphere(bm, (0.054, 0.025, 0.054), (sx * 0.25, -1.11, 0.41), MAT_HEADLIGHT, segs=16, rings=10)
        # Royal-Blue 185-deg Chiva Wheel Arches!
        add_wheel_arch_fender(bm, (sx * 0.47, -0.68, 0.25), 0.285, 0.21, 0.040, MAT_MILLOS_BLUE, ang_start_deg=-5, ang_end_deg=185)
        add_wheel_arch_fender(bm, (sx * 0.49,  0.68, 0.27), 0.305, 0.22, 0.044, MAT_MILLOS_BLUE, ang_start_deg=-10, ang_end_deg=190)
        # Hand-Painted Folkloric Fileteado Side Coach Panels
        add_box(bm, (0.12, 1.24, 0.24), (sx * 0.38, 0.14, 0.36), MAT_CHIVA_FILETEADO, bevel=0.02)
        # Turned Wooden Canopy Pillars
        add_spline_tube(bm, [(sx * 0.35, -0.40, 0.50), (sx * 0.33, -0.32, 0.98)], 0.022, MAT_WOOD_PAISA, samples_per_seg=2, sides=10)
        add_spline_tube(bm, [(sx * 0.35,  0.54, 0.48), (sx * 0.34,  0.52, 0.98)], 0.024, MAT_WOOD_PAISA, samples_per_seg=2, sides=10)

    # Slanted Chiva Windshield + Rounded Wooden Roof Rack ("Capacete") + Perimeter Rail + Fiesta Lights!
    add_box(bm, (0.64, 0.022, 0.24), (0.0, -0.36, 0.72), MAT_GLASS_TOON, rot_deg=(-12, 0, 0), bevel=0.008)
    add_spline_loft(bm, [
        (0.0, -0.42, 0.99, 0.35, 0.038),
        (0.0,  0.10, 1.00, 0.37, 0.042),
        (0.0,  0.58, 0.99, 0.36, 0.038),
    ], MAT_WOOD_PAISA, samples_per_seg=3, ring_pts=20, power=0.65)
    add_spline_tube(bm, [
        (-0.34, -0.38, 1.05), (0.34, -0.38, 1.05), (0.34, 0.55, 1.05), (-0.34, 0.55, 1.05)
    ], 0.015, MAT_WOOD_PAISA, samples_per_seg=3, sides=10, closed=True)
    for k, bmat in enumerate((MAT_TAILLIGHT, MAT_HEADLIGHT, MAT_EMERALD_GLOW, MAT_NITRO_BLUE, MAT_TAILLIGHT)):
        add_sphere(bm, 0.028, (-0.26 + k * 0.13, -0.43, 1.00), bmat, segs=12, rings=8)

    # Right-Side Miniature Wooden "Escalera" Ladder + Wooden Rear Cargo Bed
    for rz in (0.34, 0.50, 0.66, 0.82):
        add_cyl(bm, 0.012, 0.012, 0.18, (0.46, 0.36, rz), MAT_WOOD_PAISA, segs=10, rot_deg=(90, 0, 0))
    for ly in (0.27, 0.45):
        add_spline_tube(bm, [(0.45, ly, 0.26), (0.46, ly, 0.96)], 0.015, MAT_WOOD_PAISA, samples_per_seg=2, sides=10)
    add_box(bm, (0.72, 0.44, 0.24), (0.0, 0.72, 0.36), MAT_WOOD_PAISA, bevel=0.022)
    bodies[4] = finalize_toon_mesh("Body_04_Chiva_Rumbera", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 05. CARNAVAL MARIMONDA ("Marimonda Turbo") — Curved Trunk, Ears & Vueltiao Fenders!
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, spring_mat=MAT_CHIVA_YELLOW)
    add_aero_kart_monocoque(bm, MAT_MARIMONDA_MAG, sidepod_mat=MAT_MARIMONDA_GRN, trim_mat=MAT_CHIVA_YELLOW, skirt_mat=MAT_MARIMONDA_CYN)
    # Seamless S-Curved Upturned Marimonda Elephant-Monkey Trunk!
    add_spline_tube(bm, [
        (0.0, -0.78, 0.43),
        (0.0, -0.98, 0.37),
        (0.0, -1.16, 0.40),
        (0.0, -1.27, 0.52),
    ], [0.115, 0.085, 0.075, 0.088], MAT_MARIMONDA_MAG, samples_per_seg=5, sides=18)
    add_torus(bm, 0.072, 0.018, (0.0, -1.28, 0.53), MAT_MARIMONDA_MAG, maj_seg=18, min_seg=8, rot_deg=(48, 0, 0))
    # Cheerful Carnival Smile Ridge beneath Trunk
    add_spline_tube(bm, [
        (-0.12, -0.94, 0.33), (0.0, -1.01, 0.29), (0.12, -0.94, 0.33)
    ], 0.024, MAT_CHIVA_YELLOW, samples_per_seg=4, sides=12)

    for sx in (-1, 1):
        # Big Expressive Carnival Goggles (Yellow Rim + Glossy Cyan Lens)
        add_torus(bm, 0.088, 0.022, (sx * 0.115, -0.72, 0.53), MAT_CHIVA_YELLOW, maj_seg=22, min_seg=10, rot_deg=(68, 0, sx * -10))
        add_sphere(bm, (0.072, 0.032, 0.072), (sx * 0.115, -0.72, 0.53), MAT_MARIMONDA_CYN, segs=16, rings=12, rot_deg=(-22, 0, sx * -10))
        # Smooth Spline-Lofted Floppy Curved Marimonda Ears!
        add_spline_loft(bm, [
            (sx * 0.21, -0.62, 0.54, 0.035, 0.045),
            (sx * 0.31, -0.60, 0.64, 0.075, 0.055),
            (sx * 0.42, -0.58, 0.60, 0.085, 0.042),
            (sx * 0.46, -0.57, 0.51, 0.045, 0.025),
        ], MAT_MARIMONDA_MAG, samples_per_seg=4, ring_pts=18)
        # 190-deg Braided Sombrero Vueltiao Rear Wheel-Arch Fenders (clean clearance!)
        add_wheel_arch_fender(bm, (sx * 0.49, 0.68, 0.27), 0.305, 0.17, 0.038, MAT_VUELTIAO_WEAVE, ang_start_deg=-8, ang_end_deg=188)

    # Cyan Rear Deck Cap
    add_spline_loft(bm, [
        (0.0, 0.50, 0.48, 0.22, 0.12),
        (0.0, 0.84, 0.45, 0.25, 0.11),
    ], MAT_MARIMONDA_CYN, samples_per_seg=3, ring_pts=18)
    bodies[5] = finalize_toon_mesh("Body_05_Carnaval_Marimonda", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 06. EL DORADO MUISCA ("Balsa Muisca") — Filigree Gold Monocoque + Faceted Muzo Emeralds
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, spring_mat=MAT_EMERALD_GLOW)
    add_aero_kart_monocoque(bm, MAT_MUISCA_GOLD, sidepod_mat=MAT_MUISCA_GOLD, trim_mat=MAT_GOLD_BRASS, skirt_mat=MAT_GOLD_BRASS)
    # Sculpted Golden Jaguar Nose Tip + Stepped Ceremonial Bezel + Giant Faceted Muzo Emerald!
    add_spline_loft(bm, [
        (0.0, -1.18, 0.24, 0.07, 0.045),
        (0.0, -1.00, 0.33, 0.16, 0.085),
        (0.0, -0.72, 0.45, 0.24, 0.105),
        (0.0, -0.44, 0.51, 0.25, 0.095),
    ], MAT_GOLD_BRASS, samples_per_seg=4, ring_pts=20)
    add_faceted_gem(bm, (0.115, 0.19, 0.055), (0.0, -0.66, 0.51), MAT_EMERALD_GLOW, sides=8, rot_deg=(16, 0, 0))
    for sx in (-1, 1):
        # Golden Jaguar Nose Eyes & Braided Filigree Side Rails + Faceted Sidepod Emeralds
        add_faceted_gem(bm, (0.028, 0.042, 0.018), (sx * 0.085, -1.03, 0.37), MAT_EMERALD_GLOW, sides=6, rot_deg=(18, sx * -20, 0))
        add_faceted_gem(bm, (0.032, 0.15, 0.068), (sx * 0.555, 0.10, 0.32), MAT_EMERALD_GLOW, sides=8, rot_deg=(0, 90, 0))
        add_faceted_gem(bm, (0.085, 0.12, 0.028), (sx * 0.43, 0.26, 0.44), MAT_EMERALD_GLOW, sides=8)
    add_faceted_gem(bm, (0.095, 0.13, 0.045), (0.0, 0.72, 0.55), MAT_EMERALD_GLOW, sides=8)
    bodies[6] = finalize_toon_mesh("Body_06_ElDorado_Muisca", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 07. TIENDA CHOCORAMO ("Tienda Retro Turbo") — Orange Tub + Dripping Chocolate Sponge Cake!
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, spring_mat=MAT_PINK_SODA, show_rear_engine=False)
    # Retro Wrapper-Orange Flowing Kart Tub + Glossy Pink-Soda Lower Skirt
    add_aero_kart_monocoque(bm, MAT_WRAPPER_ORANGE, sidepod_mat=MAT_WRAPPER_ORANGE, trim_mat=MAT_WRAPPER_ORANGE, skirt_mat=MAT_PINK_SODA, nose_tip_z=0.22, cowling_z=0.38)
    # Iconic Golden Porous Sponge-Cake Bonnet + Wavy Dripping Dark-Chocolate Glaze Cap!
    add_box(bm, (0.54, 0.66, 0.17), (0.0, -0.76, 0.36), MAT_SPONGE_CAKE, rot_deg=(7, 0, 0), bevel=0.028)
    add_wavy_glaze_cap(bm, (0.0, -0.76, 0.44), (0.56, 0.68, 0.11), mat_id=MAT_CHOCO_GLAZE, waves_y=4, amp=0.026)
    # Dripping Chocolate Glaze over both Sidepods + Bubbly Pink Soda Rear Engine Cowling!
    for sx in (-1, 1):
        add_box(bm, (0.24, 0.68, 0.13), (sx * 0.42, 0.08, 0.33), MAT_WRAPPER_ORANGE, bevel=0.025)
        add_wavy_glaze_cap(bm, (sx * 0.42, 0.08, 0.41), (0.26, 0.70, 0.09), mat_id=MAT_CHOCO_GLAZE, waves_y=3, amp=0.022)
    add_spline_loft(bm, [
        (0.0, 0.44, 0.44, 0.24, 0.15),
        (0.0, 0.70, 0.48, 0.28, 0.16),
        (0.0, 0.94, 0.41, 0.26, 0.12),
    ], MAT_PINK_SODA, samples_per_seg=4, ring_pts=22)
    bodies[7] = finalize_toon_mesh("Body_07_Tienda_Chocoramo", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 08. TRANSMILENIO B99 ("Expreso Capitalino") — Rounded Articulated Chibi Red/Yellow Bus Kart!
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, spring_mat=MAT_TRANSMI_YELLOW, show_rear_engine=False)
    # Rounded Front Bus Cabin Module with Panoramic Windshield & Glowing "B99 TURBO" LED Brow!
    add_spline_loft(bm, [
        (0.0, -1.12, 0.42, 0.36, 0.21),
        (0.0, -0.92, 0.47, 0.38, 0.26),
        (0.0, -0.52, 0.49, 0.38, 0.27),
    ], MAT_TRANSMI_RED, samples_per_seg=4, ring_pts=24, power=0.58, flat_bottom=0.55)
    # Bogotá Yellow Lower Front & Side Transit Band
    add_box(bm, (0.77, 0.60, 0.11), (0.0, -0.82, 0.27), MAT_TRANSMI_YELLOW, bevel=0.018)
    # Panoramic Curved Cartoon Windshield + Twin Wipers + Glowing Amber "B99 TURBO" LED Header
    add_box(bm, (0.64, 0.04, 0.24), (0.0, -1.09, 0.47), MAT_GLASS_TOON, rot_deg=(-11, 0, 0), bevel=0.012)
    add_box(bm, (0.52, 0.045, 0.085), (0.0, -1.06, 0.64), MAT_MATTE_CHARCOAL, rot_deg=(-11, 0, 0), bevel=0.01)
    add_box(bm, (0.46, 0.048, 0.058), (0.0, -1.062, 0.64), MAT_LED_AMBER, rot_deg=(-11, 0, 0), bevel=0.006)
    for sx in (-1, 1):
        add_box(bm, (0.014, 0.02, 0.17), (sx * 0.12, -1.11, 0.44), MAT_MATTE_CHARCOAL, rot_deg=(-11, sx * 14, 0), bevel=0.003)
        add_sphere(bm, (0.062, 0.028, 0.038), (sx * 0.27, -1.12, 0.28), MAT_HEADLIGHT, segs=14, rings=10, rot_deg=(0, sx * -12, 0))
        add_box(bm, (0.03, 0.32, 0.18), (sx * 0.385, -0.72, 0.48), MAT_GLASS_TOON, bevel=0.008)
        # Black Rounded Transit Wheel Arches
        add_wheel_arch_fender(bm, (sx * 0.46, -0.68, 0.25), 0.285, 0.19, 0.035, MAT_MATTE_CHARCOAL, ang_start_deg=0, ang_end_deg=180)
        add_wheel_arch_fender(bm, (sx * 0.49,  0.68, 0.27), 0.305, 0.20, 0.038, MAT_MATTE_CHARCOAL, ang_start_deg=-5, ang_end_deg=185)

    # Smooth Rounded Corrugated Black Rubber Accordion Drift-Bellows ("Fuelle") around Open Cockpit!
    for rib in range(6):
        ry = -0.40 + rib * 0.15
        for sx in (-1, 1):
            add_spline_tube(bm, [
                (sx * 0.38, ry, 0.21), (sx * 0.42, ry, 0.38), (sx * 0.37, ry, 0.56)
            ], 0.048, MAT_MATTE_CHARCOAL, samples_per_seg=3, sides=14)
        add_box(bm, (0.78, 0.085, 0.045), (0.0, ry, 0.19), MAT_MATTE_CHARCOAL, bevel=0.01)

    # Rear Articulated Bus Cabin Module with Side Windows, Yellow Stripe, Roof Vent & Taillights
    add_spline_loft(bm, [
        (0.0, 0.46, 0.46, 0.37, 0.24),
        (0.0, 0.72, 0.47, 0.37, 0.25),
        (0.0, 0.96, 0.45, 0.35, 0.22),
    ], MAT_TRANSMI_RED, samples_per_seg=3, ring_pts=24, power=0.58, flat_bottom=0.55)
    add_box(bm, (0.76, 0.50, 0.11), (0.0, 0.72, 0.29), MAT_TRANSMI_YELLOW, bevel=0.015)
    add_box(bm, (0.28, 0.22, 0.045), (0.0, 0.68, 0.72), MAT_TRANSMI_RED, bevel=0.012)
    for sx in (-1, 1):
        for wy in (0.58, 0.80):
            add_box(bm, (0.03, 0.16, 0.15), (sx * 0.375, wy, 0.50), MAT_GLASS_TOON, bevel=0.006)
        add_sphere(bm, (0.055, 0.025, 0.035), (sx * 0.26, 0.98, 0.36), MAT_TAILLIGHT, segs=12, rings=8)
    bodies[8] = finalize_toon_mesh("Body_08_TransMilenio_B99", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 09. SILLETERO MEDELLÍN ("Feria de las Flores") — 1930s Sweeping-Fender Woodie Roadster!
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, seat_mat=MAT_SADDLE_TAN, spring_mat=MAT_CHROME, show_rear_engine=False)
    # Tapered 1930s Sky-Blue & Cream Vintage Bonnet + Chrome Waterfall Radiator Grille!
    add_spline_loft(bm, [
        (0.0, -1.11, 0.39, 0.17, 0.18),
        (0.0, -0.82, 0.44, 0.25, 0.20),
        (0.0, -0.40, 0.48, 0.32, 0.22),
    ], MAT_SILLETA_BLUE, samples_per_seg=5, ring_pts=24, power=0.78, flat_bottom=0.45)
    # Cream Upper Bonnet Two-Tone Panels + Golden Orchid Hood Ornament
    add_spline_loft(bm, [
        (0.0, -1.04, 0.53, 0.11, 0.035),
        (0.0, -0.72, 0.59, 0.19, 0.040),
        (0.0, -0.42, 0.64, 0.24, 0.042),
    ], MAT_SILLETA_CREAM, samples_per_seg=4, ring_pts=20)
    add_spline_tube(bm, [(0.0, -1.07, 0.56), (0.0, -0.41, 0.68)], 0.011, MAT_CHROME, samples_per_seg=3, sides=10)
    for k in range(5):
        a = 2.0 * math.pi * k / 5
        add_sphere(bm, (0.018, 0.032, 0.042), (math.sin(a) * 0.025, -1.06, 0.59 + math.cos(a) * 0.025), MAT_GOLD_BRASS, segs=12, rings=8)

    # Rounded Chrome Waterfall Grille
    add_spline_loft(bm, [
        (0.0, -1.13, 0.37, 0.14, 0.17),
        (0.0, -1.08, 0.37, 0.15, 0.175),
    ], MAT_CHROME, samples_per_seg=2, ring_pts=20)
    for g in range(-2, 3):
        add_box(bm, (0.014, 0.02, 0.24), (g * 0.042, -1.145, 0.37), MAT_MATTE_CHARCOAL, bevel=0.003)

    for sx in (-1, 1):
        # Continuous Flowing 1930s S-Curve Teardrop Fenders + Running Board!
        add_wheel_arch_fender(bm, (sx * 0.45, -0.68, 0.25), 0.285, 0.22, 0.045, MAT_SILLETA_BLUE, ang_start_deg=-12, ang_end_deg=178)
        add_spline_tube(bm, [
            (sx * 0.45, -0.41, 0.33),
            (sx * 0.44, -0.20, 0.22),
            (sx * 0.44,  0.15, 0.20),
            (sx * 0.46,  0.40, 0.24),
        ], [0.085, 0.065, 0.060, 0.075], MAT_SILLETA_BLUE, samples_per_seg=5, sides=16, scale_profile=(1.35, 0.42))
        add_wheel_arch_fender(bm, (sx * 0.48,  0.68, 0.27), 0.305, 0.23, 0.048, MAT_SILLETA_BLUE, ang_start_deg=-8, ang_end_deg=192)

        # Vintage Bullet Chrome Headlamps
        add_spline_loft(bm, [
            (sx * 0.26, -1.10, 0.45, 0.058, 0.058),
            (sx * 0.26, -0.99, 0.45, 0.032, 0.032),
        ], MAT_CHROME, samples_per_seg=3, ring_pts=18)
        add_sphere(bm, (0.052, 0.022, 0.052), (sx * 0.26, -1.11, 0.45), MAT_HEADLIGHT, segs=16, rings=10)

        # Artisanal Woodie Roadster Doors with Cream Cove Insert Panel!
        add_spline_loft(bm, [
            (sx * 0.34, -0.36, 0.41, 0.055, 0.14),
            (sx * 0.35,  0.05, 0.39, 0.058, 0.135),
            (sx * 0.35,  0.44, 0.42, 0.058, 0.145),
        ], MAT_WOOD_PAISA, samples_per_seg=4, ring_pts=18)
        add_spline_loft(bm, [
            (sx * 0.37, -0.24, 0.37, 0.036, 0.075),
            (sx * 0.38,  0.08, 0.35, 0.038, 0.070),
            (sx * 0.37,  0.32, 0.36, 0.034, 0.055),
        ], MAT_SILLETA_CREAM, samples_per_seg=3, ring_pts=16)

    # Slanted Chrome Roadster Windshield + Rounded Sky-Blue Boat-Tail Deck
    add_spline_tube(bm, [
        (-0.31, -0.38, 0.56), (-0.29, -0.31, 0.80), (0.29, -0.31, 0.80), (0.31, -0.38, 0.56)
    ], 0.018, MAT_CHROME, samples_per_seg=3, sides=12)
    add_box(bm, (0.55, 0.02, 0.21), (0.0, -0.345, 0.68), MAT_GLASS_TOON, rot_deg=(-16, 0, 0), bevel=0.005)
    add_spline_loft(bm, [
        (0.0, 0.42, 0.44, 0.33, 0.16),
        (0.0, 0.70, 0.45, 0.32, 0.16),
        (0.0, 0.96, 0.38, 0.25, 0.12),
    ], MAT_SILLETA_BLUE, samples_per_seg=4, ring_pts=22)
    bodies[9] = finalize_toon_mesh("Body_09_Silletero_Flores", bm, mat_lib, mat_out, 0.008)

    # =========================================================================
    # 10. CHIGÜIRO LLANERO ("Capibara del Orinoco") — Seamless Organic Capybara Safari Buggy!
    # =========================================================================
    bm = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm, seat_mat=MAT_SADDLE_TAN, spring_mat=MAT_SANTAFE_RED, show_rear_engine=True)
    # ONE Continuous Organic Spline-Lofted Capybara Snout -> Forehead -> Buggy Tub -> Rear Haunches!
    add_spline_loft(bm, [
        (0.0, -1.16, 0.37, 0.19, 0.145),
        (0.0, -0.96, 0.43, 0.27, 0.195),
        (0.0, -0.68, 0.48, 0.32, 0.215),
        (0.0, -0.40, 0.49, 0.34, 0.205),
    ], MAT_CAPYBARA_FUR, samples_per_seg=5, ring_pts=26, power=0.88, flat_bottom=0.35)
    # Darker Cocoa-Brown Blunt Capybara Nose Pad + Philtrum Cleft
    add_spline_loft(bm, [
        (0.0, -1.21, 0.38, 0.13, 0.115),
        (0.0, -1.07, 0.41, 0.18, 0.140),
    ], MAT_CAPYBARA_SNOUT, samples_per_seg=4, ring_pts=22, power=0.88)
    add_spline_tube(bm, [(0.0, -1.23, 0.41), (0.0, -1.22, 0.29)], 0.012, MAT_MATTE_CHARCOAL, samples_per_seg=2, sides=8)

    for sx in (-1, 1):
        # Cute Curved Capybara Nostrils, Chill Half-Lidded Eyes & Rounded Folded Ears!
        add_sphere(bm, (0.026, 0.020, 0.036), (sx * 0.068, -1.21, 0.41), MAT_MATTE_CHARCOAL, segs=12, rings=8, rot_deg=(0, sx * -20, 0))
        # Eye Sclera + Pupil + Relaxed Heavy Upper Eyelid
        add_sphere(bm, (0.042, 0.056, 0.040), (sx * 0.25, -0.68, 0.53), MAT_PURE_WHITE, segs=16, rings=12)
        add_sphere(bm, (0.022, 0.030, 0.024), (sx * 0.28, -0.69, 0.52), MAT_MATTE_CHARCOAL, segs=12, rings=8)
        add_spline_loft(bm, [
            (sx * 0.24, -0.74, 0.55, 0.038, 0.018),
            (sx * 0.25, -0.68, 0.555, 0.048, 0.020),
            (sx * 0.24, -0.62, 0.55, 0.038, 0.018),
        ], MAT_CAPYBARA_SNOUT, samples_per_seg=3, ring_pts=14)
        # Cute Rounded Capybara Ears
        add_spline_loft(bm, [
            (sx * 0.23, -0.47, 0.58, 0.032, 0.028),
            (sx * 0.26, -0.46, 0.65, 0.048, 0.034),
            (sx * 0.27, -0.45, 0.70, 0.032, 0.020),
        ], MAT_CAPYBARA_SNOUT, samples_per_seg=3, ring_pts=16)

        # Flowing Cinnamon Buggy Side Flanks + Llanero Saddlebag Flap + Side Step Rock-Sliders!
        add_spline_loft(bm, [
            (sx * 0.34, -0.42, 0.37, 0.075, 0.13),
            (sx * 0.37,  0.04, 0.32, 0.080, 0.10),
            (sx * 0.38,  0.46, 0.38, 0.085, 0.14),
            (sx * 0.34,  0.80, 0.42, 0.080, 0.13),
        ], MAT_CAPYBARA_FUR, samples_per_seg=4, ring_pts=18)
        add_spline_tube(bm, [
            (sx * 0.37, -0.28, 0.21), (sx * 0.45, -0.20, 0.20),
            (sx * 0.45,  0.24, 0.20), (sx * 0.38,  0.34, 0.22),
        ], 0.018, MAT_CAPYBARA_FUR, samples_per_seg=3, sides=10)

        # Smoothly Bent Continuous Safari Buggy Rollcage Side Arch!
        add_spline_tube(bm, [
            (sx * 0.32, -0.38, 0.55),
            (sx * 0.30, -0.26, 0.88),
            (sx * 0.30,  0.42, 0.90),
            (sx * 0.33,  0.84, 0.48),
        ], 0.022, MAT_CAPYBARA_FUR, samples_per_seg=5, sides=12)
        add_spline_tube(bm, [(sx * 0.31, 0.42, 0.89), (sx * 0.32, 0.45, 0.48)], 0.020, MAT_CAPYBARA_FUR, samples_per_seg=2, sides=10)

    # Safari Rollcage Crossbars
    for cy_bar, cz_bar in ((-0.26, 0.88), (0.42, 0.90)):
        add_spline_tube(bm, [(-0.30, cy_bar, cz_bar), (0.0, cy_bar, cz_bar + 0.02), (0.30, cy_bar, cz_bar)], 0.020, MAT_CAPYBARA_FUR, samples_per_seg=3, sides=12)
    bodies[10] = finalize_toon_mesh("Body_10_Chiguiro_Llanero", bm, mat_lib, mat_out, 0.008)

    return bodies


def build_all_30_modular_props(mat_lib, mat_out):
    """
    Builds all 30 fluid, sculpted, multi-material Cel-Shaded Modular Props:
      - PropFront_01..10 at Socket_Front_Prop = (0.0, -1.16, 0.23)
      - PropTurbo_01..10 at Socket_Rear_Turbo = (0.0, +0.94, 0.52)
      - PropTopper_01..10 at Socket_Topper    = (-0.36, +0.50, 0.68)
    """
    fronts, turbos, toppers = {}, {}, {}

    def add_s_header_and_thruster(bm, sx, horn_mat, flame_mat):
        """Fluid S-curved chrome exhaust header feeding a flared stadium-horn thruster + multi-band nitro jet!"""
        add_spline_tube(bm, [
            (sx * 0.14, -0.18, -0.06),
            (sx * 0.24, -0.08, -0.02),
            (sx * 0.20,  0.04,  0.03),
        ], 0.026, MAT_CHROME, samples_per_seg=4, sides=12)
        # Flared Stadium-Horn Thruster Cone + Inner Dark Nozzle + Layered Cartoon Nitro Flame!
        add_spline_loft(bm, [
            (sx * 0.19, 0.00, 0.03, 0.048, 0.048),
            (sx * 0.19, 0.15, 0.04, 0.068, 0.068),
            (sx * 0.19, 0.27, 0.06, 0.092, 0.092),
        ], horn_mat, samples_per_seg=4, ring_pts=20)
        add_spline_loft(bm, [
            (sx * 0.19, 0.25, 0.06, 0.072, 0.072),
            (sx * 0.19, 0.42, 0.08, 0.045, 0.045),
            (sx * 0.19, 0.56, 0.10, 0.006, 0.006),
        ], flame_mat, samples_per_seg=4, ring_pts=16)

    # =========================================================================
    # 01. MILLONARIOS PROPS
    # =========================================================================
    bm = bmesh.new()
    add_swept_wing(bm, 1.02, 0.22, 0.15, 0.12, 0.03, 0.055, (0.0, -0.04, -0.02), MAT_MILLOS_BLUE, pitch_deg=8)
    add_swept_wing(bm, 0.88, 0.13, 0.09, 0.10, 0.04, 0.040, (0.0, -0.01,  0.03), MAT_PURE_WHITE, pitch_deg=12)
    # 3D Sculpted Royal-Blue, White & Gold Shield Crest Centerpiece
    add_spline_loft(bm, [
        (0.0, -0.13, -0.05, 0.03, 0.02),
        (0.0, -0.14,  0.05, 0.12, 0.04),
        (0.0, -0.11,  0.16, 0.13, 0.035),
    ], MAT_GOLD_BRASS, samples_per_seg=3, ring_pts=16)
    add_spline_loft(bm, [
        (0.0, -0.145, -0.03, 0.025, 0.018),
        (0.0, -0.155,  0.05, 0.100, 0.032),
        (0.0, -0.125,  0.14, 0.105, 0.028),
    ], MAT_MILLOS_BLUE, samples_per_seg=3, ring_pts=16)
    for sx in (-1, 1):
        add_box(bm, (0.032, 0.24, 0.15), (sx * 0.51, 0.05, 0.03), MAT_MILLOS_BLUE, rot_deg=(0, 0, sx * -6), taper_front=0.65, bevel=0.008)
    fronts[1] = finalize_toon_mesh("PropFront_01_Millonarios_Escudo", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_swept_wing(bm, 0.96, 0.24, 0.18, 0.06, 0.02, 0.052, (0.0, 0.06, 0.25), MAT_MILLOS_BLUE, pitch_deg=11)
    for sx in (-1, 1):
        add_spline_tube(bm, [(sx * 0.20, -0.05, 0.00), (sx * 0.22, 0.04, 0.24)], 0.026, MAT_CHROME, samples_per_seg=3, sides=10)
        add_box(bm, (0.032, 0.28, 0.17), (sx * 0.48, 0.08, 0.26), MAT_PURE_WHITE, bevel=0.008)
        add_s_header_and_thruster(bm, sx, MAT_CHROME, MAT_NITRO_BLUE)
    turbos[1] = finalize_toon_mesh("PropTurbo_01_Millonarios_Hinchada", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_spline_tube(bm, [(0.0, 0.0, -0.05), (0.0, 0.02, 0.20), (0.0, 0.06, 0.44)], [0.016, 0.013, 0.010], MAT_CHROME, samples_per_seg=4, sides=10)
    # Waving S-Curved Checkered Stadium Flag!
    for seg_i in range(6):
        fy = 0.07 + seg_i * 0.042
        fx = math.sin(seg_i * 0.9) * 0.022
        add_box(bm, (0.018, 0.050, 0.17 - seg_i * 0.008), (fx, fy, 0.33), MAT_MILLOS_CHECK, rot_deg=(0, 0, math.cos(seg_i * 0.9) * 18), bevel=0.004)
    add_sphere(bm, 0.026, (0.0, 0.06, 0.45), MAT_GOLD_BRASS, segs=12, rings=10)
    toppers[1] = finalize_toon_mesh("PropTopper_01_Millonarios_Banderin", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 02. SANTA FE PROPS
    # =========================================================================
    bm = bmesh.new()
    add_swept_wing(bm, 1.02, 0.22, 0.15, 0.12, 0.03, 0.055, (0.0, -0.04, -0.02), MAT_SANTAFE_RED, pitch_deg=8)
    add_swept_wing(bm, 0.86, 0.13, 0.08, 0.10, 0.04, 0.040, (0.0, -0.01,  0.03), MAT_GOLD_BRASS, pitch_deg=12)
    # Sculpted Golden Lion Emblem & Mane Crown on Bumper Center
    add_sphere(bm, (0.11, 0.09, 0.11), (0.0, -0.12, 0.06), MAT_GOLD_BRASS, segs=18, rings=12)
    add_torus(bm, 0.105, 0.036, (0.0, -0.10, 0.06), MAT_SANTAFE_MANE, maj_seg=16, min_seg=10, rot_deg=(85, 0, 0))
    for sx in (-1, 1):
        add_box(bm, (0.032, 0.24, 0.15), (sx * 0.51, 0.05, 0.03), MAT_SANTAFE_RED, rot_deg=(0, 0, sx * -6), taper_front=0.65, bevel=0.008)
    fronts[2] = finalize_toon_mesh("PropFront_02_SantaFe_Melena", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_swept_wing(bm, 0.96, 0.24, 0.18, 0.06, 0.02, 0.052, (0.0, 0.06, 0.25), MAT_SANTAFE_RED, pitch_deg=11)
    # 5-Point 3D Golden Championship Crown on Spoiler Center
    add_cyl(bm, 0.075, 0.090, 0.055, (0.0, 0.06, 0.30), MAT_GOLD_BRASS, segs=16)
    for k in range(5):
        a = 2.0 * math.pi * k / 5
        add_cyl(bm, 0.018, 0.004, 0.05, (math.cos(a) * 0.075, 0.06 + math.sin(a) * 0.075, 0.345), MAT_GOLD_BRASS, segs=10)
    for sx in (-1, 1):
        add_spline_tube(bm, [(sx * 0.20, -0.05, 0.00), (sx * 0.22, 0.04, 0.24)], 0.026, MAT_SANTAFE_RED, samples_per_seg=3, sides=10)
        add_box(bm, (0.032, 0.28, 0.17), (sx * 0.48, 0.08, 0.26), MAT_GOLD_BRASS, bevel=0.008)
        add_s_header_and_thruster(bm, sx, MAT_CHROME, MAT_NITRO_FIRE)
    turbos[2] = finalize_toon_mesh("PropTurbo_02_SantaFe_Corona", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.052, 0.038, 0.10, (0.0, 0.0, 0.0), MAT_GOLD_BRASS, segs=16)
    # Sculpted Golden Lion Bust Topper with Layered Mane
    add_spline_loft(bm, [
        (0.0, -0.09, 0.14, 0.055, 0.050),
        (0.0, -0.02, 0.17, 0.088, 0.095),
        (0.0,  0.06, 0.16, 0.105, 0.115),
    ], MAT_GOLD_BRASS, samples_per_seg=4, ring_pts=18)
    for k in range(8):
        a = 2.0 * math.pi * k / 8
        add_sphere(bm, (0.035, 0.055, 0.035), (math.cos(a) * 0.095, 0.04, 0.17 + math.sin(a) * 0.095), MAT_GOLD_BRASS, segs=12, rings=8)
    toppers[2] = finalize_toon_mesh("PropTopper_02_SantaFe_InsigniaLeon", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 03. CAFÉ YIPAO PROPS
    # =========================================================================
    bm = bmesh.new()
    add_box(bm, (0.96, 0.13, 0.10), (0.0, -0.04, 0.0), MAT_CHROME, taper_front=0.92, bevel=0.022)
    add_spline_tube(bm, [
        (-0.22, -0.04, 0.04), (-0.19, -0.06, 0.16), (0.19, -0.06, 0.16), (0.22, -0.04, 0.04)
    ], 0.020, MAT_CHROME, samples_per_seg=3, sides=12)
    for k in range(7):
        add_torus(bm, 0.062, 0.016, (-0.09 + k * 0.030, -0.05, 0.01), MAT_BURLAP_CAFE, maj_seg=16, min_seg=8, rot_deg=(0, 90, 0))
    for sx in (-1, 1):
        add_torus(bm, 0.032, 0.010, (sx * 0.28, -0.11, -0.01), MAT_MATTE_CHARCOAL, maj_seg=14, min_seg=8, rot_deg=(0, 90, 0))
    fronts[3] = finalize_toon_mesh("PropFront_03_Yipao_Wincher", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    # Plump Tied-Corner Burlap Coffee Sacks + Polished Copper Colombian Espresso Greca Boiler!
    for ox, oy, oz, rz in ((-0.19, -0.03, 0.06, 7), (-0.17, -0.02, 0.19, -5), (0.18, -0.04, 0.06, -6)):
        add_spline_loft(bm, [
            (ox, oy - 0.13, oz, 0.14, 0.055),
            (ox, oy,        oz, 0.17, 0.078),
            (ox, oy + 0.13, oz, 0.14, 0.055),
        ], MAT_BURLAP_CAFE, samples_per_seg=3, ring_pts=18, rot_deg=(0, 0, rz))
    # Copper Greca Cafetera Boiler + Brass Dome + Pressure Gauge + Steam Pipe & Puff Clouds
    add_cyl(bm, 0.115, 0.115, 0.28, (0.15, 0.08, 0.18), MAT_COPPER_GRECA, segs=22)
    add_sphere(bm, (0.118, 0.118, 0.085), (0.15, 0.08, 0.32), MAT_GOLD_BRASS, segs=20, rings=12)
    add_cyl(bm, 0.024, 0.018, 0.05, (0.15, 0.08, 0.41), MAT_GOLD_BRASS, segs=12)
    add_cyl(bm, 0.028, 0.028, 0.02, (0.15, 0.20, 0.22), MAT_PURE_WHITE, segs=14, rot_deg=(90, 0, 0))
    add_spline_tube(bm, [(0.15, 0.18, 0.28), (0.15, 0.28, 0.32), (0.15, 0.33, 0.40)], [0.022, 0.026, 0.036], MAT_CHROME, samples_per_seg=4, sides=12)
    for sc_i, (sy, sz, sr) in enumerate(((0.38, 0.45, 0.055), (0.45, 0.51, 0.075), (0.53, 0.57, 0.050))):
        add_sphere(bm, sr, (0.15, sy, sz), MAT_PURE_WHITE, segs=14, rings=10)
    turbos[3] = finalize_toon_mesh("PropTurbo_03_Yipao_GrecaCafe", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.022, 0.022, 0.10, (0.0, 0.0, -0.02), MAT_CHROME, segs=12)
    add_spline_loft(bm, [
        (0.0, 0.0, 0.03, 0.095, 0.095),
        (0.0, 0.0, 0.14, 0.125, 0.125),
        (0.0, 0.0, 0.24, 0.145, 0.145),
    ], MAT_BURLAP_CAFE, samples_per_seg=3, ring_pts=20, rot_deg=(90, 0, 0))
    add_torus(bm, 0.142, 0.018, (0.0, 0.0, 0.24), MAT_SADDLE_TAN, maj_seg=22, min_seg=8)
    for k in range(12):
        a = 2.0 * math.pi * k / 10 if k < 10 else 0.0
        rr = 0.082 if k < 7 else (0.042 if k < 11 else 0.0)
        add_sphere(bm, 0.032, (math.cos(a) * rr, math.sin(a) * rr, 0.255 + (0.02 if k >= 7 else 0.0)), MAT_SANTAFE_RED, segs=12, rings=8)
    for sx in (-1, 1):
        add_sphere(bm, (0.055, 0.026, 0.010), (sx * 0.08, -0.06, 0.27), MAT_PLANTAIN_GREEN, segs=12, rings=8, rot_deg=(15, sx * -25, sx * 30))
    toppers[3] = finalize_toon_mesh("PropTopper_03_Yipao_Canasto", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 04. CHIVA RUMBERA PROPS
    # =========================================================================
    bm = bmesh.new()
    add_box(bm, (0.98, 0.13, 0.10), (0.0, -0.04, 0.0), MAT_CHROME, bevel=0.026)
    add_spline_tube(bm, [
        (-0.20, -0.04, 0.04), (-0.18, -0.05, 0.15), (0.18, -0.05, 0.15), (0.20, -0.04, 0.04)
    ], 0.018, MAT_CHROME, samples_per_seg=3, sides=12)
    for sx in (-1, 1):
        add_sphere(bm, (0.042, 0.022, 0.042), (sx * 0.34, -0.08, 0.07), MAT_HEADLIGHT, segs=14, rings=10)
    for k in range(-3, 4):
        t_mat = (MAT_SANTAFE_RED, MAT_CHIVA_YELLOW, MAT_MILLOS_BLUE)[k % 3]
        add_cyl(bm, 0.010, 0.024, 0.085, (k * 0.12, -0.06, -0.09), t_mat, segs=10)
    fronts[4] = finalize_toon_mesh("PropFront_04_Chiva_Cromada", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_box(bm, (0.82, 0.34, 0.045), (0.0, 0.03, 0.01), MAT_WOOD_PAISA, bevel=0.012)
    add_spline_tube(bm, [
        (-0.38, -0.11, 0.06), (0.38, -0.11, 0.06), (0.38, 0.17, 0.06), (-0.38, 0.17, 0.06)
    ], 0.014, MAT_WOOD_PAISA, samples_per_seg=3, sides=10, closed=True)
    # Curved Green Plantains + Twin Angled Folkloric Tambora Drums Shooting Fire!
    for p in range(-2, 3):
        add_spline_tube(bm, [
            (p * 0.045, -0.11, 0.06), (p * 0.048, -0.03, 0.09), (p * 0.042, 0.06, 0.06)
        ], [0.014, 0.024, 0.012], MAT_PLANTAIN_GREEN, samples_per_seg=3, sides=10)
    for sx in (-1, 1):
        add_cyl(bm, 0.108, 0.108, 0.25, (sx * 0.21, 0.10, 0.16), MAT_CHIVA_FILETEADO, segs=20, rot_deg=(-56, 0, 0))
        add_torus(bm, 0.108, 0.014, (sx * 0.21, 0.20, 0.23), MAT_SADDLE_TAN, maj_seg=20, min_seg=8, rot_deg=(-56, 0, 0))
        add_spline_loft(bm, [
            (sx * 0.21, 0.21, 0.24, 0.082, 0.082),
            (sx * 0.21, 0.38, 0.35, 0.010, 0.010),
        ], MAT_NITRO_FIRE, samples_per_seg=3, ring_pts=14)
    turbos[4] = finalize_toon_mesh("PropTurbo_04_Chiva_Tambora", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.026, 0.022, 0.12, (0.0, 0.0, 0.0), MAT_MATTE_CHARCOAL, segs=12)
    for ox, oz, ln in ((-0.075, 0.09, 0.24), (0.0, 0.15, 0.30), (0.075, 0.10, 0.22)):
        add_spline_loft(bm, [
            (ox,  0.08, oz, 0.018, 0.018),
            (ox, -0.06, oz, 0.028, 0.028),
            (ox, -ln + 0.06, oz, 0.065, 0.065),
        ], MAT_GOLD_BRASS, samples_per_seg=4, ring_pts=18)
    toppers[4] = finalize_toon_mesh("PropTopper_04_Chiva_Corneta", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 05. CARNAVAL MARIMONDA PROPS
    # =========================================================================
    bm = bmesh.new()
    add_swept_wing(bm, 0.96, 0.20, 0.16, 0.10, 0.02, 0.055, (0.0, -0.04, -0.04), MAT_MARIMONDA_GRN, pitch_deg=5)
    add_swept_wing(bm, 0.90, 0.17, 0.13, 0.09, 0.03, 0.050, (0.0, -0.02,  0.02), MAT_MARIMONDA_MAG, pitch_deg=8)
    # 3D Curved Carnival Striped Tie Draping Smoothly Over Bumper!
    add_sphere(bm, (0.042, 0.035, 0.035), (0.0, -0.11, 0.06), MAT_CHIVA_FILETEADO, segs=12, rings=8)
    add_spline_loft(bm, [
        (0.0, -0.12,  0.04, 0.032, 0.014),
        (0.0, -0.16, -0.04, 0.058, 0.014),
        (0.0, -0.18, -0.13, 0.015, 0.010),
    ], MAT_CHIVA_FILETEADO, samples_per_seg=3, ring_pts=14)
    fronts[5] = finalize_toon_mesh("PropFront_05_Carnaval_Corbata", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_swept_wing(bm, 0.96, 0.25, 0.20, 0.05, 0.03, 0.055, (0.0, 0.06, 0.25), MAT_VUELTIAO_WEAVE, pitch_deg=10)
    for sx in (-1, 1):
        add_spline_tube(bm, [(sx * 0.20, -0.04, 0.00), (sx * 0.22, 0.04, 0.24)], 0.024, MAT_MATTE_CHARCOAL, samples_per_seg=3, sides=10)
        add_box(bm, (0.030, 0.26, 0.16), (sx * 0.48, 0.07, 0.26), MAT_VUELTIAO_WEAVE, bevel=0.008)
        # Sculpted Polychrome Caribbean Maraca Thrusters!
        add_spline_loft(bm, [
            (sx * 0.19, -0.02, 0.04, 0.038, 0.038),
            (sx * 0.19,  0.12, 0.06, 0.098, 0.098),
            (sx * 0.19,  0.26, 0.09, 0.068, 0.068),
        ], MAT_CHIVA_FILETEADO, samples_per_seg=4, ring_pts=20)
        add_spline_loft(bm, [
            (sx * 0.19, 0.26, 0.09, 0.055, 0.055),
            (sx * 0.19, 0.44, 0.12, 0.008, 0.008),
        ], MAT_NITRO_FIRE, samples_per_seg=3, ring_pts=14)
    turbos[5] = finalize_toon_mesh("PropTurbo_05_Carnaval_Maracas", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.018, 0.018, 0.16, (0.0, 0.0, 0.02), MAT_CHROME, segs=10)
    # Sculpted Polychrome Carnaval Torito Bull Mask + Smooth Curved Horns!
    add_spline_loft(bm, [
        (0.0, -0.02, 0.12, 0.055, 0.045),
        (0.0, -0.01, 0.22, 0.085, 0.065),
        (0.0,  0.00, 0.31, 0.095, 0.055),
    ], MAT_CHIVA_FILETEADO, samples_per_seg=3, ring_pts=16, rot_deg=(90, 0, 0))
    for sx in (-1, 1):
        add_sphere(bm, 0.022, (sx * 0.045, -0.06, 0.25), MAT_CHIVA_YELLOW, segs=12, rings=8)
        add_spline_tube(bm, [
            (sx * 0.07, 0.0, 0.30), (sx * 0.13, -0.01, 0.36), (sx * 0.11, -0.02, 0.43)
        ], [0.024, 0.015, 0.004], MAT_PURE_WHITE, samples_per_seg=4, sides=10)
    toppers[5] = finalize_toon_mesh("PropTopper_05_Carnaval_Torito", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 06. EL DORADO MUISCA PROPS
    # =========================================================================
    bm = bmesh.new()
    add_swept_wing(bm, 0.96, 0.18, 0.14, 0.10, 0.03, 0.060, (0.0, -0.03, -0.01), MAT_MUISCA_GOLD, pitch_deg=6)
    # Sculpted 3D Golden Pre-Columbian Jaguar Mask + Faceted Emerald Eyes + Curved Fangs!
    add_spline_loft(bm, [
        (0.0, -0.21, 0.03, 0.10, 0.065),
        (0.0, -0.11, 0.07, 0.18, 0.125),
        (0.0, -0.02, 0.08, 0.15, 0.105),
    ], MAT_MUISCA_GOLD, samples_per_seg=4, ring_pts=20)
    for sx in (-1, 1):
        add_sphere(bm, (0.048, 0.026, 0.052), (sx * 0.15, -0.08, 0.17), MAT_GOLD_BRASS, segs=14, rings=10)
        add_faceted_gem(bm, (0.036, 0.022, 0.024), (sx * 0.085, -0.19, 0.09), MAT_EMERALD_GLOW, sides=6, rot_deg=(0, 0, sx * 16))
        add_spline_tube(bm, [
            (sx * 0.072, -0.18, 0.01), (sx * 0.076, -0.19, -0.06)
        ], [0.020, 0.004], MAT_GOLD_BRASS, samples_per_seg=3, sides=10)
    fronts[6] = finalize_toon_mesh("PropFront_06_ElDorado_Jaguar", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    # Swept Avión Quimbaya Golden Wing + Feather Ridges + Central Faceted Muzo Emerald
    add_swept_wing(bm, 1.00, 0.25, 0.17, 0.08, 0.04, 0.055, (0.0, 0.06, 0.25), MAT_MUISCA_GOLD, pitch_deg=10)
    add_faceted_gem(bm, (0.068, 0.085, 0.032), (0.0, 0.06, 0.29), MAT_EMERALD_GLOW, sides=8)
    for sx in (-1, 1):
        add_box(bm, (0.036, 0.28, 0.16), (sx * 0.49, 0.09, 0.27), MAT_GOLD_BRASS, rot_deg=(12, 0, sx * -8), bevel=0.01)
        add_spline_tube(bm, [(sx * 0.19, -0.04, 0.00), (sx * 0.21, 0.04, 0.24)], 0.028, MAT_MUISCA_GOLD, samples_per_seg=3, sides=10)
        add_s_header_and_thruster(bm, sx, MAT_MUISCA_GOLD, MAT_EMERALD_GLOW)
    turbos[6] = finalize_toon_mesh("PropTurbo_06_ElDorado_Quimbaya", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.022, 0.018, 0.26, (0.0, 0.0, 0.07), MAT_GOLD_BRASS, segs=14)
    add_cyl(bm, 0.088, 0.088, 0.032, (0.0, 0.0, 0.28), MAT_MUISCA_GOLD, segs=22, rot_deg=(90, 0, 0))
    for k in range(12):
        a = 2.0 * math.pi * k / 12
        add_box(bm, (0.024, 0.022, 0.058), (math.cos(a) * 0.11, 0.0, 0.28 + math.sin(a) * 0.11), MAT_GOLD_BRASS, rot_deg=(0, math.degrees(a), 0), taper_top=1.35, bevel=0.004)
    add_faceted_gem(bm, (0.036, 0.022, 0.036), (0.0, -0.02, 0.28), MAT_EMERALD_GLOW, sides=8, rot_deg=(90, 0, 0))
    toppers[6] = finalize_toon_mesh("PropTopper_06_ElDorado_CetroSol", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 07. TIENDA CHOCORAMO PROPS
    # =========================================================================
    bm = bmesh.new()
    add_box(bm, (0.94, 0.22, 0.12), (0.0, -0.05, -0.02), MAT_SPONGE_CAKE, bevel=0.025)
    add_wavy_glaze_cap(bm, (0.0, -0.05, 0.045), (0.96, 0.24, 0.085), mat_id=MAT_CHOCO_GLAZE, waves_y=6, amp=0.024)
    fronts[7] = finalize_toon_mesh("PropFront_07_Tienda_Ponque", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_swept_wing(bm, 0.94, 0.23, 0.19, 0.04, 0.02, 0.052, (0.0, 0.05, 0.25), MAT_WRAPPER_ORANGE, pitch_deg=10)
    for sx in (-1, 1):
        add_spline_tube(bm, [(sx * 0.24, -0.04, 0.00), (sx * 0.24, 0.04, 0.24)], 0.024, MAT_WRAPPER_ORANGE, samples_per_seg=3, sides=10)
        add_box(bm, (0.030, 0.25, 0.15), (sx * 0.47, 0.06, 0.26), MAT_WRAPPER_ORANGE, bevel=0.008)
        # Contoured Glass Manzana Postobón Pink Soda Bottle + Bubbly Foam Jet!
        add_spline_loft(bm, [
            (sx * 0.18, -0.04, 0.04, 0.068, 0.068),
            (sx * 0.18,  0.14, 0.09, 0.068, 0.068),
            (sx * 0.18,  0.24, 0.12, 0.036, 0.036),
            (sx * 0.18,  0.32, 0.15, 0.024, 0.024),
        ], MAT_PINK_SODA, samples_per_seg=4, ring_pts=20)
        add_torus(bm, 0.026, 0.008, (sx * 0.18, 0.32, 0.15), MAT_WRAPPER_ORANGE, maj_seg=16, min_seg=8, rot_deg=(-72, 0, 0))
        for fb_i, (fy, fz, fr) in enumerate(((0.38, 0.17, 0.042), (0.45, 0.20, 0.058), (0.53, 0.23, 0.038))):
            add_sphere(bm, fr, (sx * 0.18, fy, fz), MAT_PINK_SODA, segs=14, rings=10)
    turbos[7] = finalize_toon_mesh("PropTurbo_07_Tienda_GaseosaRosa", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.016, 0.014, 0.20, (0.0, 0.0, 0.04), MAT_CHROME, segs=12)
    # Golden Crispy Half-Moon Colombian Empanada with Braided "Repulgue" Crust!
    add_sphere(bm, (0.115, 0.044, 0.078), (0.0, 0.0, 0.23), MAT_EMPANADA_CRUST, segs=20, rings=14)
    for k in range(11):
        a = math.pi * k / 10.0
        add_sphere(bm, (0.022, 0.018, 0.022), (math.cos(a) * 0.115, 0.0, 0.22 + math.sin(a) * 0.082), MAT_EMPANADA_CRUST, segs=10, rings=8)
    toppers[7] = finalize_toon_mesh("PropTopper_07_Tienda_Empanada", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 08. TRANSMILENIO B99 PROPS
    # =========================================================================
    bm = bmesh.new()
    # Curved Tubular Yellow/Black Hazard Turnstile Barrier + 2 Striped Traffic Cones!
    add_spline_tube(bm, [
        (-0.44, 0.02, -0.04), (-0.44, -0.07, -0.04), (-0.44, -0.07, 0.11),
        ( 0.44, -0.07, 0.11), ( 0.44, -0.07, -0.04), ( 0.44,  0.02, -0.04),
    ], 0.024, MAT_HAZARD_STRIPE, samples_per_seg=3, sides=12)
    add_spline_tube(bm, [(-0.44, -0.07, -0.03), (0.44, -0.07, -0.03)], 0.022, MAT_HAZARD_STRIPE, samples_per_seg=2, sides=12)
    for k in range(-3, 4):
        add_cyl(bm, 0.015, 0.015, 0.14, (k * 0.115, -0.07, 0.04), MAT_HAZARD_STRIPE, segs=10)
    for sx in (-1, 1):
        add_box(bm, (0.13, 0.13, 0.022), (sx * 0.49, -0.09, -0.05), MAT_WRAPPER_ORANGE, bevel=0.005)
        add_cyl(bm, 0.052, 0.016, 0.17, (sx * 0.49, -0.09, 0.04), MAT_WRAPPER_ORANGE, segs=16)
        add_cyl(bm, 0.036, 0.028, 0.04, (sx * 0.49, -0.09, 0.06), MAT_PURE_WHITE, segs=16)
    fronts[8] = finalize_toon_mesh("PropFront_08_TransMi_Registradora", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_swept_wing(bm, 0.88, 0.23, 0.18, 0.05, 0.02, 0.050, (0.0, 0.04, 0.23), MAT_TRANSMI_RED, pitch_deg=12)
    for sx in (-1, 1):
        add_box(bm, (0.04, 0.18, 0.22), (sx * 0.34, 0.02, 0.12), MAT_TRANSMI_RED, bevel=0.01)
        add_s_header_and_thruster(bm, sx, MAT_CHROME, MAT_NITRO_BLUE)
    turbos[8] = finalize_toon_mesh("PropTurbo_08_TransMi_Articulado", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.020, 0.018, 0.24, (0.0, 0.0, 0.06), MAT_CHROME, segs=12)
    add_box(bm, (0.095, 0.095, 0.25), (0.0, 0.0, 0.28), MAT_MATTE_CHARCOAL, bevel=0.022)
    for oz, lmat in ((0.355, MAT_TAILLIGHT), (0.280, MAT_LED_AMBER), (0.205, MAT_EMERALD_GLOW)):
        add_sphere(bm, 0.030, (0.0, -0.042, oz), lmat, segs=14, rings=10)
        # Black sun-visor hood over each signal lamp
        add_cyl(bm, 0.040, 0.040, 0.012, (0.0, -0.050, oz + 0.032), MAT_MATTE_CHARCOAL, segs=14, rot_deg=(-20, 0, 0))
    toppers[8] = finalize_toon_mesh("PropTopper_08_TransMi_Semaforo", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 09. SILLETERO MEDELLÍN PROPS
    # =========================================================================
    bm = bmesh.new()
    # Vintage Curved Dual-Rail Chrome Scroll Bumper + Sculpted 3D Emerald Hummingbird!
    for bz in (-0.03, 0.03):
        add_spline_tube(bm, [
            (-0.46, 0.05, bz), (-0.32, -0.07, bz), (0.0, -0.10, bz), (0.32, -0.07, bz), (0.46, 0.05, bz)
        ], 0.018, MAT_CHROME, samples_per_seg=4, sides=12)
    for k in range(-3, 4):
        if k != 0:
            add_cyl(bm, 0.010, 0.010, 0.07, (k * 0.11, -0.08 + abs(k) * 0.012, 0.0), MAT_CHROME, segs=10)
    # Graceful 3D Sculpted Iridescent Emerald Hummingbird ("Colibrí")
    add_spline_loft(bm, [
        (0.0, -0.04, 0.03, 0.018, 0.010),
        (0.0, -0.10, 0.07, 0.042, 0.042),
        (0.0, -0.15, 0.12, 0.034, 0.034),
    ], MAT_HUMMINGBIRD, samples_per_seg=4, ring_pts=16)
    add_spline_tube(bm, [(0.0, -0.16, 0.13), (0.0, -0.26, 0.16)], [0.010, 0.002], MAT_GOLD_BRASS, samples_per_seg=3, sides=8)
    add_swept_wing(bm, 0.36, 0.075, 0.025, 0.06, 0.11, 0.020, (0.0, -0.11, 0.11), MAT_HUMMINGBIRD, pitch_deg=24)
    fronts[9] = finalize_toon_mesh("PropFront_09_Silletero_Colibri", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    # Tilted Circular Wooden Silleta Monumental Packed with Layered 3D Flowers + Twin Bamboo Exhausts!
    add_cyl(bm, 0.36, 0.35, 0.055, (0.0, 0.06, 0.25), MAT_WOOD_PAISA, segs=28, rot_deg=(-48, 0, 0))
    add_torus(bm, 0.33, 0.038, (0.0, 0.04, 0.27), MAT_PLANTAIN_GREEN, maj_seg=26, min_seg=10, rot_deg=(-48, 0, 0))
    flower_palette = (MAT_CHIVA_YELLOW, MAT_ORCHID_PURPLE, MAT_PINK_SODA, MAT_PURE_WHITE, MAT_SANTAFE_RED, MAT_WRAPPER_ORANGE)
    for ring_r, cnt in ((0.22, 10), (0.11, 6), (0.0, 1)):
        for k in range(cnt):
            a = 2.0 * math.pi * k / cnt
            fx = math.cos(a) * ring_r
            sa = math.sin(a) * ring_r
            fy = 0.03 + sa * 0.66
            fz = 0.28 + sa * 0.74
            fmat = flower_palette[(k + int(ring_r * 10)) % len(flower_palette)]
            # 5-petal blossom cluster + dark/golden stamen center!
            for p_i in range(5):
                pa = 2.0 * math.pi * p_i / 5
                add_sphere(bm, (0.028, 0.020, 0.028), (fx + math.cos(pa) * 0.026, fy + math.sin(pa) * 0.018, fz + math.sin(pa) * 0.020), fmat, segs=10, rings=8)
            add_sphere(bm, 0.020, (fx, fy - 0.012, fz + 0.012), MAT_CHOCO_GLAZE if fmat == MAT_CHIVA_YELLOW else MAT_GOLD_BRASS, segs=10, rings=8)
    for sx in (-1, 1):
        add_cyl(bm, 0.040, 0.044, 0.32, (sx * 0.16, 0.15, 0.03), MAT_BURLAP_CAFE, segs=16, rot_deg=(-72, 0, sx * -6))
        add_torus(bm, 0.043, 0.007, (sx * 0.16, 0.22, 0.05), MAT_WOOD_PAISA, maj_seg=16, min_seg=6, rot_deg=(-72, 0, sx * -6))
    turbos[9] = finalize_toon_mesh("PropTurbo_09_Silletero_Silleta", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.018, 0.016, 0.15, (0.0, 0.0, 0.01), MAT_MATTE_CHARCOAL, segs=10)
    # Colonial Antioqueño Hexagonal Wrought-Iron Lantern ("Farolito Paisa") + Warm Glow!
    add_cyl(bm, 0.055, 0.072, 0.15, (0.0, 0.0, 0.17), MAT_HEADLIGHT, segs=12)
    for k in range(6):
        a = 2.0 * math.pi * k / 6
        add_spline_tube(bm, [
            (math.cos(a) * 0.056, math.sin(a) * 0.056, 0.10),
            (math.cos(a) * 0.074, math.sin(a) * 0.074, 0.24),
        ], 0.007, MAT_MATTE_CHARCOAL, samples_per_seg=2, sides=6)
    add_cyl(bm, 0.088, 0.012, 0.08, (0.0, 0.0, 0.28), MAT_MATTE_CHARCOAL, segs=12)
    add_torus(bm, 0.018, 0.005, (0.0, 0.0, 0.33), MAT_MATTE_CHARCOAL, maj_seg=12, min_seg=6, rot_deg=(90, 0, 0))
    toppers[9] = finalize_toon_mesh("PropTopper_09_Silletero_Farolito", bm, mat_lib, mat_out, 0.0055)

    # =========================================================================
    # 10. CHIGÜIRO LLANERO PROPS
    # =========================================================================
    bm = bmesh.new()
    # Curved Tubular Off-Road Bullbar + Steel Winch + Draping Lasso Rope + Curved Ivory Cattle Horns!
    add_spline_tube(bm, [
        (-0.36, 0.02, -0.03), (-0.32, -0.06, -0.03), (0.32, -0.06, -0.03), (0.36, 0.02, -0.03),
        ( 0.32, -0.06,  0.06), (-0.32, -0.06,  0.06),
    ], 0.024, MAT_SADDLE_TAN, samples_per_seg=3, sides=12, closed=True)
    add_cyl(bm, 0.048, 0.048, 0.22, (0.0, -0.05, 0.015), MAT_CHROME, segs=16, rot_deg=(0, 90, 0))
    for k in range(4):
        add_torus(bm, 0.095, 0.014, (-0.03 + k * 0.02, -0.08, -0.03), MAT_BURLAP_CAFE, maj_seg=18, min_seg=8, rot_deg=(78, k * 6, 0))
    for sx in (-1, 1):
        add_spline_tube(bm, [
            (sx * 0.30, -0.05, 0.03),
            (sx * 0.44, -0.09, 0.06),
            (sx * 0.54, -0.10, 0.14),
            (sx * 0.57, -0.08, 0.24),
        ], [0.044, 0.034, 0.020, 0.004], MAT_PURE_WHITE, samples_per_seg=5, sides=14)
    fronts[10] = finalize_toon_mesh("PropFront_10_Chiguiro_LazoCuernos", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    # Twin Sculpted Wooden & Gold Arpas Llaneras (S-Curved Harmonic Neck + Soundbox + Strings) + Bamboo Exhausts!
    for sx in (-1, 1):
        # Tapered Wooden Harp Soundbox + Forepillar + S-Curved Harmonic Neck!
        add_spline_loft(bm, [
            (sx * 0.27, -0.05, 0.01, 0.036, 0.045),
            (sx * 0.29,  0.12, 0.16, 0.030, 0.038),
            (sx * 0.31,  0.26, 0.32, 0.022, 0.026),
        ], MAT_WOOD_PAISA, samples_per_seg=3, ring_pts=14)
        add_spline_tube(bm, [
            (sx * 0.27, -0.06, 0.02), (sx * 0.28, -0.05, 0.35)
        ], 0.022, MAT_GOLD_BRASS, samples_per_seg=3, sides=10)
        add_spline_tube(bm, [
            (sx * 0.28, -0.05, 0.35),
            (sx * 0.29,  0.06, 0.31),
            (sx * 0.30,  0.17, 0.34),
            (sx * 0.31,  0.26, 0.33),
        ], 0.020, MAT_GOLD_BRASS, samples_per_seg=4, sides=10)
        for st in range(6):
            t = (st + 1) / 7.0
            sy = -0.03 + t * 0.25
            sz_bot = 0.04 + t * 0.24
            sz_top = 0.33
            add_cyl(bm, 0.004, 0.004, max(0.04, sz_top - sz_bot), (sx * 0.29, sy, (sz_top + sz_bot) * 0.5), MAT_PURE_WHITE, segs=8)
        add_cyl(bm, 0.042, 0.046, 0.30, (sx * 0.16, 0.14, 0.02), MAT_BURLAP_CAFE, segs=16, rot_deg=(-78, 0, 0))
    turbos[10] = finalize_toon_mesh("PropTurbo_10_Chiguiro_ArpaLlanera", bm, mat_lib, mat_out, 0.0065)

    bm = bmesh.new()
    add_cyl(bm, 0.018, 0.016, 0.12, (0.0, 0.0, 0.0), MAT_WOOD_PAISA, segs=10)
    # Sculpted Upturned-Brim Sombrero Llanero ("Pelo e' Guama") + Cute Yellow Songbird!
    bm_brim = bmesh.new()
    n_b = 28
    r_in, r_mid, r_out_b = 0.085, 0.145, 0.185
    rings_b = []
    for rad_b, z_b, curl in ((r_in, 0.08, 0.0), (r_mid, 0.075, 0.012), (r_out_b, 0.095, 0.038)):
        ring = []
        for k in range(n_b):
            a = 2.0 * math.pi * k / n_b
            ca, sa = math.cos(a), math.sin(a)
            lift = (ca * ca) * curl  # Upturned side brim!
            ring.append(bm_brim.verts.new((ca * rad_b, sa * rad_b * 1.08, z_b + lift)))
        rings_b.append(ring)
    for i in range(len(rings_b) - 1):
        for k in range(n_b):
            nk = (k + 1) % n_b
            bm_brim.faces.new((rings_b[i][k], rings_b[i][nk], rings_b[i + 1][nk], rings_b[i + 1][k]))
    bmesh.ops.solidify(bm_brim, geom=list(bm_brim.faces), thickness=0.016)
    merge_part(bm, bm_brim, MAT_SADDLE_TAN, smooth=True)

    add_spline_loft(bm, [
        (0.0, 0.0, 0.08, 0.092, 0.102),
        (0.0, 0.0, 0.14, 0.082, 0.092),
        (0.0, 0.0, 0.18, 0.068, 0.078),
    ], MAT_CAPYBARA_FUR, samples_per_seg=3, ring_pts=20, rot_deg=(90, 0, 0))
    add_torus(bm, 0.090, 0.010, (0.0, 0.0, 0.092), MAT_CHOCO_GLAZE, maj_seg=22, min_seg=8)
    # Cute Sculpted Yellow Llanero Songbird Perched on Crown
    add_spline_loft(bm, [
        (0.0,  0.04, 0.20, 0.010, 0.008),
        (0.0,  0.00, 0.21, 0.028, 0.028),
        (0.0, -0.04, 0.24, 0.022, 0.022),
    ], MAT_CHIVA_YELLOW, samples_per_seg=3, ring_pts=14)
    add_cyl(bm, 0.008, 0.001, 0.022, (0.0, -0.065, 0.24), MAT_WRAPPER_ORANGE, segs=8, rot_deg=(85, 0, 0))
    toppers[10] = finalize_toon_mesh("PropTopper_10_Chiguiro_Sombrero", bm, mat_lib, mat_out, 0.0055)

    return fronts, turbos, toppers


def assemble_modular_kart_instance(
    kart_idx, slug, title, location, rot_z_deg,
    bodies, wheels, fronts, turbos, toppers,
    collection,
    wheel_override=None, front_override=None, turbo_override=None, topper_override=None,
    prefix="Kart"
):
    """
    Assembles a 100% modular socket-based Kart hierarchy ready for In-Game Kart Customization!
    """
    w_id = wheel_override or kart_idx
    f_id = front_override or kart_idx
    t_id = turbo_override or kart_idx
    p_id = topper_override or kart_idx

    root_name = f"{prefix}_{kart_idx:02d}_{slug}"
    root = bpy.data.objects.new(root_name, None)
    root.empty_display_type = 'PLAIN_AXES'
    root.empty_display_size = 0.35
    root.location = location
    root.rotation_euler = (0.0, 0.0, math.radians(rot_z_deg))
    root["kart_id"] = kart_idx
    root["kart_title"] = title
    root["equipped_body_id"] = kart_idx
    root["equipped_wheel_id"] = w_id
    root["equipped_front_prop_id"] = f_id
    root["equipped_turbo_prop_id"] = t_id
    root["equipped_topper_prop_id"] = p_id
    collection.objects.link(root)

    # 1. Chassis Body at local (0,0,0)
    body_obj = bpy.data.objects.new(f"{root_name}_Body", bodies[kart_idx])
    body_obj.parent = root
    attach_toon_modifiers(body_obj, 0.0085)
    collection.objects.link(body_obj)

    # 2. Driver Seat Anchor Socket
    sock_drv = bpy.data.objects.new(f"{root_name}_Socket_Driver", None)
    sock_drv.empty_display_type = 'ARROWS'
    sock_drv.empty_display_size = 0.20
    sock_drv.parent = root
    sock_drv.location = (0.0, 0.10, 0.22)
    collection.objects.link(sock_drv)

    # 3. Four Standardized Wheel Sockets (positive scale, Left rotated 180 deg around Z!)
    wheel_sockets = [
        ("Socket_Wheel_FL", (-0.56, -0.68, 0.25), math.pi, 1.0),
        ("Socket_Wheel_FR", ( 0.56, -0.68, 0.25), 0.0,     1.0),
        ("Socket_Wheel_RL", (-0.60,  0.68, 0.27), math.pi, 1.08),
        ("Socket_Wheel_RR", ( 0.60,  0.68, 0.27), 0.0,     1.08),
    ]
    for s_name, s_loc, s_rz, s_sc in wheel_sockets:
        sock = bpy.data.objects.new(f"{root_name}_{s_name}", None)
        sock.empty_display_type = 'CIRCLE'
        sock.empty_display_size = 0.15
        sock.parent = root
        sock.location = s_loc
        collection.objects.link(sock)

        w_obj = bpy.data.objects.new(f"{root_name}_{s_name}_Mesh", wheels[w_id])
        w_obj.parent = sock
        w_obj.rotation_euler = (0.0, 0.0, s_rz)
        w_obj.scale = (s_sc, s_sc, s_sc)
        attach_toon_modifiers(w_obj, 0.0065)
        collection.objects.link(w_obj)

    # 4. Three Modular Cultural Prop Sockets (Front Bumper, Rear Turbo/Spoiler, Topper)
    prop_sockets = [
        ("Socket_Front_Prop", (0.0,  -1.16, 0.23), fronts[f_id],  0.0065),
        ("Socket_Rear_Turbo", (0.0,   0.94, 0.52), turbos[t_id],  0.0065),
        ("Socket_Topper",     (-0.36, 0.50, 0.68), toppers[p_id], 0.0055),
    ]
    for s_name, s_loc, p_mesh, o_th in prop_sockets:
        sock = bpy.data.objects.new(f"{root_name}_{s_name}", None)
        sock.empty_display_type = 'CUBE'
        sock.empty_display_size = 0.10
        sock.parent = root
        sock.location = s_loc
        collection.objects.link(sock)

        p_obj = bpy.data.objects.new(f"{root_name}_{s_name}_Mesh", p_mesh)
        p_obj.parent = sock
        attach_toon_modifiers(p_obj, o_th)
        collection.objects.link(p_obj)

    return root, sock_drv
