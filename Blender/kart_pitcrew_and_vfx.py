"""
Kart Wars Colombia — Pit Stop Crew by Escudería Colors & 3D Cel-Shaded Repair/QTE VFX Kit:
1. `07_Pit_Crew_Escuderias`:
   - `PitCrew_01_Millonarios_Blue`     (Escudería Azul & Blanco — Pistola Neumática / Wheel Gunner)
   - `PitCrew_02_CocaCola_SantaFe_Red` (Escudería Roja & Blanco — Jefe de Box con Paleta QTE "PARE / GO!")
   - `PitCrew_03_Cafe_Yipao_Green`     (Escudería Verde Cafetero & Amarillo — Operador de Gato Hidráulico)
   - `PitCrew_04_Chiva_Tricolor`       (Escudería Tricolor Colombiana — Portador de Llanta de Repuesto)
   - `PitCrew_05_ElDorado_Gold`        (Escudería Oro Muisca & Esmeralda — Recargador de Tanques Nitro)
   - `PitCrew_06_Chocoramo_Orange`     (Escudería Naranja & Rosa — Mecánico de Doble Llave Inglesa)
   - `PitBox_Team_Station_Gantry`      (Pórtico Aéreo de Mangueras + Rack de Llantas de Escudería)
2. `08_Pit_Stop_Repair_VFX_Meshes`:
   - `VFX_Pit_01_Repair_Spiral_Aura`     (Doble hélice ascendente verde/cian + cruces 3D flotantes)
   - `VFX_Pit_02_Wrench_And_Cross_Popups`(Pop-ups 3D de llaves inglesas, tuercas, cruces y estrellas QTE)
   - `VFX_Pit_03_Wheel_Sparks_And_Cloud` (Nube de humo cartoon + chispas angulares de pistola de impacto)
   - `VFX_Pit_04_QTE_Floor_Target_Ring`  (Anillo holográfico de piso para el minijuego de Pits)
   - `VFX_Pit_05_Perfect_Exit_Shockwave` (Onda expansiva sónica azul/dorada al salir rápido del Pit Stop)
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

from kart_cel_materials import (
    MAT_MILLOS_BLUE, MAT_SANTAFE_RED, MAT_YIPAO_GREEN, MAT_CHIVA_YELLOW,
    MAT_MARIMONDA_MAG, MAT_MARIMONDA_GRN, MAT_MARIMONDA_CYN, MAT_WRAPPER_ORANGE,
    MAT_TRANSMI_RED, MAT_TRANSMI_YELLOW, MAT_SILLETA_BLUE, MAT_SILLETA_CREAM,
    MAT_PURE_WHITE, MAT_MATTE_CHARCOAL, MAT_CHROME, MAT_GOLD_BRASS,
    MAT_MUISCA_GOLD, MAT_COPPER_GRECA, MAT_TIRE_RUBBER, MAT_SEAT_DARK,
    MAT_CHOCO_GLAZE, MAT_GLASS_TOON, MAT_PINK_SODA, MAT_EMERALD_GLOW,
    MAT_NITRO_BLUE, MAT_NITRO_FIRE, MAT_HEADLIGHT, MAT_TAILLIGHT, MAT_LED_AMBER,
    set_cel_materials_export_pbr_mode,
)
from kart_mesh_primitives import (
    add_box, add_cyl, add_sphere, add_faceted_gem, add_torus,
    add_spline_loft, add_spline_tube, merge_part, finalize_toon_mesh,
    attach_toon_modifiers, get_or_create_collection, _xform,
)
from kart_podium_and_colombia_expansion import (
    get_expansion_material_library,
    MAT_COCA_RED, MAT_BUBBLE_CYAN, MAT_REPAIR_GREEN,
    _clear_collection, _spawn_toon_obj,
)


def _add_3d_cross(bm, center, arm_len=0.22, thick=0.065, mat_id=MAT_REPAIR_GREEN, rot_deg=(0, 0, 0)):
    part = bmesh.new()
    add_box(part, (arm_len, thick, thick), (0, 0, 0), mat_id, bevel=0.012)
    add_box(part, (thick, thick, arm_len), (0, 0, 0), mat_id, bevel=0.012)
    merge_part(bm, part, mat_id, _xform(center, rot_deg), smooth=True)


def _add_3d_wrench(bm, center, scale=1.0, mat_id=MAT_CHROME, grip_mat=MAT_SANTAFE_RED, rot_deg=(0, 0, 0)):
    """Builds a stylized chunky cartoon open-end wrench."""
    s = scale
    part = bmesh.new()
    # Shaft + Insulated Grip
    add_box(part, (0.06 * s, 0.03 * s, 0.36 * s), (0, 0, 0), mat_id, bevel=0.008 * s)
    add_box(part, (0.072 * s, 0.038 * s, 0.16 * s), (0, 0, -0.04 * s), grip_mat, bevel=0.01 * s)
    # Upper C-shaped jaw
    add_cyl(part, 0.085 * s, 0.085 * s, 0.036 * s, (0, 0, 0.20 * s), mat_id, segs=16, rot_deg=(90, 0, 0))
    for sx in (-1, 1):
        add_box(part, (0.032 * s, 0.038 * s, 0.08 * s), (sx * 0.048 * s, 0, 0.25 * s), mat_id, bevel=0.006 * s)
    # Lower box-end ring
    add_torus(part, 0.055 * s, 0.018 * s, (0, 0, -0.20 * s), mat_id, maj_seg=16, min_seg=8, rot_deg=(90, 0, 0))
    merge_part(bm, part, mat_id, _xform(center, rot_deg), smooth=True)


# ==============================================================================
# 1. MODELOS DEL EQUIPO DE PITS POR COLORES DE ESCUDERÍA (COLECCIÓN 07)
# ==============================================================================
def _build_pit_crew_mechanic(name, suit_mat, accent_mat, trim_mat, role, mat_lib, mat_out, coll, loc, rot_deg=(0, 0, 0)):
    """
    Builds a game-ready stylized Chibi Pit Crew Mechanic (~1.28 m tall) in team colors
    with full-face helmet, tinted visor, radio headset, racing overalls, and role tool!
    """
    bm = bmesh.new()

    # 1. Pedestal Base Ring in Team Colors
    add_cyl(bm, 0.48, 0.50, 0.06, (0, 0, 0.03), MAT_MATTE_CHARCOAL, segs=24)
    add_torus(bm, 0.48, 0.020, (0, 0, 0.06), suit_mat, maj_seg=24, min_seg=8)

    # 2. Boots & Legs (z = 0.06 .. 0.42)
    for sx in (-1, 1):
        lx = sx * 0.12
        # Chunky Racing Boot
        add_box(bm, (0.13, 0.20, 0.11), (lx, -0.03, 0.115), MAT_MATTE_CHARCOAL, bevel=0.025)
        add_box(bm, (0.135, 0.205, 0.03), (lx, -0.03, 0.075), accent_mat, bevel=0.008)
        # Fireproof Suit Leg + Knee Pad
        add_cyl(bm, 0.062, 0.068, 0.24, (lx, 0.0, 0.28), suit_mat, segs=16)
        add_box(bm, (0.09, 0.04, 0.08), (lx, -0.055, 0.26), trim_mat, bevel=0.012)

    # 3. Racing Overalls Torso + Belt + Team Stripes (z = 0.38 .. 0.80)
    add_spline_loft(bm, [
        (0.0, 0.0, 0.38, 0.18, 0.13),
        (0.0, 0.0, 0.54, 0.20, 0.14),
        (0.0, 0.0, 0.74, 0.19, 0.13),
    ], suit_mat, samples_per_seg=3, ring_pts=20, rot_deg=(90, 0, 0))
    # Clean Z-oriented torso using rounded box + chest plate + racing belt
    bm.free()
    bm = bmesh.new()
    add_cyl(bm, 0.48, 0.50, 0.06, (0, 0, 0.03), MAT_MATTE_CHARCOAL, segs=24)
    add_torus(bm, 0.48, 0.020, (0, 0, 0.06), suit_mat, maj_seg=24, min_seg=8)
    for sx in (-1, 1):
        lx = sx * 0.12
        add_box(bm, (0.13, 0.20, 0.11), (lx, -0.03, 0.115), MAT_MATTE_CHARCOAL, bevel=0.025)
        add_box(bm, (0.135, 0.205, 0.03), (lx, -0.03, 0.075), accent_mat, bevel=0.008)
        add_cyl(bm, 0.062, 0.068, 0.24, (lx, 0.0, 0.28), suit_mat, segs=16)
        add_box(bm, (0.09, 0.04, 0.08), (lx, -0.055, 0.26), trim_mat, bevel=0.012)

    # Torso Block with tapered waist, racing stripes & belt
    add_box(bm, (0.36, 0.24, 0.38), (0.0, 0.0, 0.57), suit_mat, taper_top=1.08, bevel=0.055)
    # Front Vertical Escudería Stripes & Chest Emblem
    for sx in (-1, 1):
        add_box(bm, (0.055, 0.25, 0.36), (sx * 0.085, 0.0, 0.58), accent_mat, bevel=0.01)
        # Shoulder Epaulets
        add_box(bm, (0.11, 0.14, 0.04), (sx * 0.16, 0.0, 0.76), trim_mat, bevel=0.012)
    # Racing Belt & Golden/Chrome Buckle
    add_box(bm, (0.37, 0.255, 0.055), (0.0, 0.0, 0.43), MAT_MATTE_CHARCOAL, bevel=0.012)
    add_box(bm, (0.09, 0.04, 0.065), (0.0, -0.12, 0.43), MAT_GOLD_BRASS, bevel=0.01)

    # 4. Full-Face Pit Crew Racing Helmet + Visor + Radio Headset (z = 0.80 .. 1.22)
    add_sphere(bm, (0.21, 0.23, 0.20), (0.0, 0.0, 0.98), suit_mat, segs=24, rings=18)
    # Helmet Center Racing Stripe
    add_box(bm, (0.065, 0.36, 0.16), (0.0, 0.0, 1.09), accent_mat, bevel=0.02)
    # Chin Guard Bar
    add_box(bm, (0.26, 0.18, 0.10), (0.0, -0.09, 0.87), trim_mat, bevel=0.03)
    # Wide Tinted Cel-Shading Visor (-Y front)
    add_box(bm, (0.32, 0.14, 0.12), (0.0, -0.13, 0.99), MAT_GLASS_TOON, bevel=0.035)
    # Radio Headset Ear-Cups + Boom Mic
    for sx in (-1, 1):
        add_cyl(bm, 0.068, 0.058, 0.05, (sx * 0.21, 0.01, 0.97), MAT_MATTE_CHARCOAL, segs=16, rot_deg=(0, 90, 0))
        add_torus(bm, 0.062, 0.012, (sx * 0.22, 0.01, 0.97), accent_mat, maj_seg=16, min_seg=8, rot_deg=(0, 90, 0))
    add_spline_tube(bm, [
        (-0.22, 0.00, 0.95), (-0.18, -0.16, 0.88), (-0.05, -0.22, 0.87)
    ], 0.012, MAT_MATTE_CHARCOAL, samples_per_seg=3, sides=8)
    add_sphere(bm, 0.022, (-0.04, -0.22, 0.87), MAT_LED_AMBER, segs=10, rings=8)

    # 5. Arms & Specialized Pit Stop Role Equipment
    if role == "WHEEL_GUNNER":
        # Both arms forward holding a Pneumatic Impact Wheel Gun + coiled air hose
        for sx in (-1, 1):
            add_spline_tube(bm, [
                (sx * 0.21, 0.0, 0.70), (sx * 0.22, -0.18, 0.56), (sx * 0.10, -0.32, 0.54)
            ], 0.048, suit_mat, samples_per_seg=3, sides=12)
            add_sphere(bm, 0.058, (sx * 0.09, -0.34, 0.54), accent_mat, segs=12, rings=10)
        # Pneumatic Impact Gun ("Pistola Neumática")
        add_cyl(bm, 0.055, 0.065, 0.28, (0.0, -0.40, 0.58), MAT_CHROME, segs=16, rot_deg=(90, 0, 0))
        add_cyl(bm, 0.032, 0.032, 0.16, (0.0, -0.58, 0.58), MAT_MATTE_CHARCOAL, segs=14, rot_deg=(90, 0, 0))
        add_box(bm, (0.05, 0.07, 0.16), (0.0, -0.35, 0.48), trim_mat, rot_deg=(15, 0, 0), bevel=0.01)
        # Glowing Spinning Lug-Nut Star at tip
        add_faceted_gem(bm, (0.08, 0.04, 0.08), (0.0, -0.68, 0.58), MAT_NITRO_FIRE, sides=6, rot_deg=(90, 0, 0))

    elif role == "LOLLIPOP_MAN":
        # Holding the iconic QTE Pit Stop Lollipop Sign ("PARE / GO!") high up!
        for sx in (-1, 1):
            add_spline_tube(bm, [
                (sx * 0.21, 0.0, 0.70), (sx * 0.26, -0.16, 0.64), (0.28 if sx > 0 else -0.16, -0.26, 0.72 if sx > 0 else 0.52)
            ], 0.048, suit_mat, samples_per_seg=3, sides=12)
        # Long Chrome Lollipop Pole + Octagonal/Round Sign Board
        add_cyl(bm, 0.022, 0.022, 1.55, (0.30, -0.28, 0.78), MAT_CHROME, segs=12)
        add_cyl(bm, 0.34, 0.34, 0.05, (0.30, -0.28, 1.62), MAT_MATTE_CHARCOAL, segs=24, rot_deg=(90, 0, 0))
        # Front face = Neon Green "GO!", Back face = Red "STOP"
        add_cyl(bm, 0.29, 0.29, 0.02, (0.30, -0.305, 1.62), MAT_REPAIR_GREEN, segs=24, rot_deg=(90, 0, 0))
        add_cyl(bm, 0.29, 0.29, 0.02, (0.30, -0.255, 1.62), MAT_TAILLIGHT, segs=24, rot_deg=(90, 0, 0))
        add_torus(bm, 0.33, 0.022, (0.30, -0.28, 1.62), MAT_CHIVA_YELLOW, maj_seg=24, min_seg=8, rot_deg=(90, 0, 0))

    elif role == "JACK_MAN":
        # Operating the Quick-Lift Front Racing Jack ("Gato Hidráulico Rápido")
        for sx in (-1, 1):
            add_spline_tube(bm, [
                (sx * 0.21, 0.0, 0.70), (sx * 0.20, -0.20, 0.58), (sx * 0.14, -0.32, 0.52)
            ], 0.048, suit_mat, samples_per_seg=3, sides=12)
        # Quick-Jack Handle & Low-Profile Wheeled Lifting Frame extending forward
        add_spline_tube(bm, [
            (-0.14, -0.32, 0.52), (0.14, -0.32, 0.52), (0.0, -0.32, 0.52),
            (0.0, -0.52, 0.28), (0.0, -0.88, 0.10)
        ], 0.024, trim_mat, samples_per_seg=3, sides=10)
        add_box(bm, (0.36, 0.52, 0.06), (0.0, -0.78, 0.09), suit_mat, bevel=0.015)
        add_cyl(bm, 0.07, 0.07, 0.42, (0.0, -0.62, 0.09), MAT_CHROME, segs=14, rot_deg=(0, 90, 0))

    elif role == "TIRE_CARRIER":
        # Carrying a fresh Soft-Compound Racing Wheel in front of chest
        for sx in (-1, 1):
            add_spline_tube(bm, [
                (sx * 0.21, 0.0, 0.70), (sx * 0.26, -0.18, 0.58), (sx * 0.18, -0.34, 0.56)
            ], 0.048, suit_mat, samples_per_seg=3, sides=12)
            add_sphere(bm, 0.058, (sx * 0.18, -0.35, 0.56), accent_mat, segs=12, rings=10)
        add_cyl(bm, 0.24, 0.24, 0.20, (0.0, -0.38, 0.56), MAT_TIRE_RUBBER, segs=24, rot_deg=(90, 0, 0))
        add_torus(bm, 0.17, 0.018, (0.0, -0.48, 0.56), MAT_SANTAFE_RED, maj_seg=24, min_seg=8, rot_deg=(90, 0, 0))
        add_cyl(bm, 0.14, 0.14, 0.21, (0.0, -0.38, 0.56), trim_mat, segs=20, rot_deg=(90, 0, 0))

    elif role == "NITRO_REFUELER":
        # Twin Dorsal Nitro Tanks + Pressurized Refuel Nozzle Hose
        for sx in (-1, 1):
            add_cyl(bm, 0.075, 0.075, 0.36, (sx * 0.10, 0.18, 0.60), trim_mat, segs=16)
            add_sphere(bm, 0.075, (sx * 0.10, 0.18, 0.78), MAT_NITRO_BLUE, segs=14, rings=10)
            add_spline_tube(bm, [
                (sx * 0.21, 0.0, 0.70), (sx * 0.22, -0.18, 0.58), (sx * 0.08, -0.34, 0.55)
            ], 0.048, suit_mat, samples_per_seg=3, sides=12)
        add_spline_tube(bm, [
            (0.10, 0.18, 0.44), (0.28, 0.0, 0.42), (0.12, -0.34, 0.55), (0.0, -0.54, 0.58)
        ], 0.028, MAT_NITRO_BLUE, samples_per_seg=4, sides=10)
        add_cyl(bm, 0.045, 0.032, 0.18, (0.0, -0.58, 0.58), MAT_MUISCA_GOLD, segs=14, rot_deg=(90, 0, 0))

    elif role == "WRENCH_MASTER":
        # Heroic raised arms holding Giant Crossed Chrome Wrenches!
        for sx in (-1, 1):
            add_spline_tube(bm, [
                (sx * 0.21, 0.0, 0.70), (sx * 0.30, -0.14, 0.80), (sx * 0.24, -0.24, 0.94)
            ], 0.048, suit_mat, samples_per_seg=3, sides=12)
            add_sphere(bm, 0.058, (sx * 0.24, -0.24, 0.94), accent_mat, segs=12, rings=10)
            _add_3d_wrench(bm, (sx * 0.24, -0.28, 1.06), scale=0.85, mat_id=MAT_CHROME, grip_mat=suit_mat, rot_deg=(0, sx * -28, 0))

    return _spawn_toon_obj(name, bm, mat_lib, mat_out, coll, loc=loc, rot_deg=rot_deg, outline=0.007)


def build_pit_crew_by_escuderias(mat_lib, mat_out):
    coll_name = "07_Pit_Crew_Escuderias"
    _clear_collection(coll_name)
    coll = get_or_create_collection(coll_name)

    crew_specs = [
        ("PitCrew_01_Escuderia_Millos_Blue",     MAT_MILLOS_BLUE,    MAT_PURE_WHITE,    MAT_GOLD_BRASS,   "WHEEL_GUNNER",   (-12.5, 13.0, 0.0)),
        ("PitCrew_02_Escuderia_CocaSantaFe_Red", MAT_COCA_RED,       MAT_PURE_WHITE,    MAT_CHIVA_YELLOW, "LOLLIPOP_MAN",   (-11.1, 13.0, 0.0)),
        ("PitCrew_03_Escuderia_Cafe_Green",      MAT_YIPAO_GREEN,    MAT_CHIVA_YELLOW,  MAT_SANTAFE_RED,  "JACK_MAN",       ( -9.7, 13.0, 0.0)),
        ("PitCrew_04_Escuderia_Chiva_Tricolor",  MAT_CHIVA_YELLOW,   MAT_MILLOS_BLUE,   MAT_SANTAFE_RED,  "TIRE_CARRIER",   ( -8.3, 13.0, 0.0)),
        ("PitCrew_05_Escuderia_ElDorado_Gold",   MAT_MUISCA_GOLD,    MAT_EMERALD_GLOW,  MAT_MATTE_CHARCOAL,"NITRO_REFUELER", ( -6.9, 13.0, 0.0)),
        ("PitCrew_06_Escuderia_Chocoramo_Orange",MAT_WRAPPER_ORANGE, MAT_PINK_SODA,     MAT_CHOCO_GLAZE,  "WRENCH_MASTER",  ( -5.5, 13.0, 0.0)),
    ]
    objs = []
    for c_name, suit_m, acc_m, trim_m, role, loc in crew_specs:
        objs.append(_build_pit_crew_mechanic(c_name, suit_m, acc_m, trim_m, role, mat_lib, mat_out, coll, loc))

    # Build the Pit Box Overhead Air-Hose Gantry + Team Tire Rack behind the mechanics (`Y = 15.0`)
    bm_g = bmesh.new()
    # Vertical Gantry Tower + Cantilever Overhead Boom Arm
    add_box(bm_g, (0.45, 0.45, 2.85), (-10.5, 0.0, 1.42), MAT_SANTAFE_RED, bevel=0.025)
    add_box(bm_g, (3.40, 0.32, 0.28), ( -9.0, 0.0, 2.75), MAT_CHIVA_YELLOW, bevel=0.02)
    for hx in (-8.2, -9.6):
        add_spline_tube(bm_g, [
            (hx, 0.0, 2.65), (hx + 0.15, -0.35, 1.95), (hx - 0.10, -0.55, 1.25)
        ], 0.024, MAT_NITRO_BLUE, samples_per_seg=4, sides=10)
    # Team Tire Rack with 4 Spare Racing Tires (Soft Red & Medium Yellow compounds)
    add_box(bm_g, (1.85, 0.55, 1.45), (-6.8, 0.0, 0.72), MAT_MATTE_CHARCOAL, bevel=0.02)
    for tx, t_mat in ((-7.35, MAT_SANTAFE_RED), (-6.80, MAT_SANTAFE_RED), (-6.25, MAT_CHIVA_YELLOW)):
        add_cyl(bm_g, 0.25, 0.25, 0.20, (tx, 0.0, 0.42), MAT_TIRE_RUBBER, segs=20, rot_deg=(0, 90, 0))
        add_torus(bm_g, 0.18, 0.018, (tx + 0.10, 0.0, 0.42), t_mat, maj_seg=20, min_seg=8, rot_deg=(0, 90, 0))
        add_cyl(bm_g, 0.25, 0.25, 0.20, (tx, 0.0, 1.06), MAT_TIRE_RUBBER, segs=20, rot_deg=(0, 90, 0))
        add_torus(bm_g, 0.18, 0.018, (tx + 0.10, 0.0, 1.06), t_mat, maj_seg=20, min_seg=8, rot_deg=(0, 90, 0))

    objs.append(_spawn_toon_obj("PitBox_Team_Station_Gantry", bm_g, mat_lib, mat_out, coll, loc=(0.0, 15.2, 0.0), outline=0.009))
    return objs


# ==============================================================================
# 2. MALLAS 3D DE VFX CEL-SHADING PARA EL ARREGLADO EN PITS (COLECCIÓN 08)
# ==============================================================================
def build_pit_stop_repair_vfx(mat_lib, mat_out):
    coll_name = "08_Pit_Stop_Repair_VFX_Meshes"
    _clear_collection(coll_name)
    coll = get_or_create_collection(coll_name)

    vfx_objs = []
    base_y = 13.2

    # --------------------------------------------------------------------------
    # VFX 01: AURA ESPIRAL DE REPARACIÓN (`VFX_Pit_01_Repair_Spiral_Aura`)
    # --------------------------------------------------------------------------
    bm1 = bmesh.new()
    # Twin intertwined rising energy helices (Neon Repair Green + Bubble Cyan)
    for strand, mat_s in ((0, MAT_REPAIR_GREEN), (1, MAT_BUBBLE_CYAN)):
        pts = []
        for i in range(18):
            t = i / 17.0
            ang = t * math.pi * 3.2 + strand * math.pi
            r = 1.12 - 0.12 * t
            pts.append((math.cos(ang) * r, math.sin(ang) * r, 0.12 + t * 1.45))
        add_spline_tube(bm1, pts, [0.048 * (1.0 - 0.4 * (i / 17.0)) for i in range(18)],
                        mat_s, samples_per_seg=4, sides=10, scale_profile=(1.6, 0.55))
    # Concentric Ground Scan Rings
    add_torus(bm1, 1.18, 0.032, (0, 0, 0.08), MAT_REPAIR_GREEN, maj_seg=32, min_seg=8)
    add_torus(bm1, 0.92, 0.022, (0, 0, 0.06), MAT_BUBBLE_CYAN, maj_seg=28, min_seg=8)
    # 4 Floating 3D Repair Health Crosses around the aura
    for k in range(4):
        ang = k * 90.0 + 45.0
        rad = math.radians(ang)
        _add_3d_cross(bm1, (math.cos(rad) * 1.18, math.sin(rad) * 1.18, 0.45 + (k % 2) * 0.42),
                      arm_len=0.28, thick=0.075, mat_id=MAT_REPAIR_GREEN, rot_deg=(0, 0, ang))
    vfx_objs.append(_spawn_toon_obj("VFX_Pit_01_Repair_Spiral_Aura", bm1, mat_lib, mat_out, coll, loc=(6.5, base_y, 0.0), outline=0.006))

    # --------------------------------------------------------------------------
    # VFX 02: POP-UPS 3D DE LLAVES INGLESAS, CRUCES Y TUERCAS (`VFX_Pit_02_Wrench_And_Cross_Popups`)
    # --------------------------------------------------------------------------
    bm2 = bmesh.new()
    # Giant Crossed Golden/Chrome Wrenches floating in an X-burst
    _add_3d_wrench(bm2, (-0.18, 0.0, 0.88), scale=1.35, mat_id=MAT_MUISCA_GOLD, grip_mat=MAT_COCA_RED, rot_deg=(0, -38, 0))
    _add_3d_wrench(bm2, ( 0.18, 0.0, 0.88), scale=1.35, mat_id=MAT_CHROME,      grip_mat=MAT_MILLOS_BLUE, rot_deg=(0,  38, 0))
    # Central Glowing Starburst + Floating Lug Nuts & Health Crosses
    add_faceted_gem(bm2, (0.28, 0.09, 0.28), (0.0, -0.08, 0.88), MAT_NITRO_FIRE, sides=8, rot_deg=(90, 0, 0))
    _add_3d_cross(bm2, (-0.52, -0.05, 1.22), arm_len=0.24, thick=0.068, mat_id=MAT_REPAIR_GREEN, rot_deg=(0, -15, 0))
    _add_3d_cross(bm2, ( 0.52, -0.05, 1.22), arm_len=0.24, thick=0.068, mat_id=MAT_REPAIR_GREEN, rot_deg=(0,  15, 0))
    for sx in (-1, 1):
        add_torus(bm2, 0.12, 0.038, (sx * 0.46, 0.0, 0.48), MAT_GOLD_BRASS, maj_seg=6, min_seg=8, rot_deg=(75, 0, sx * 25))
    vfx_objs.append(_spawn_toon_obj("VFX_Pit_02_Wrench_And_Cross_Popups", bm2, mat_lib, mat_out, coll, loc=(9.2, base_y, 0.0), outline=0.006))

    # --------------------------------------------------------------------------
    # VFX 03: NUBE DE HUMO CARTOON & CHISPAS DE TUERCA (`VFX_Pit_03_Wheel_Sparks_And_Cloud`)
    # --------------------------------------------------------------------------
    bm3 = bmesh.new()
    # Sculpted Cel-Shaded Cartoon Dust Puff Cloud cluster
    puff_Layout = [
        ( 0.00,  0.00, 0.36, 0.34),
        (-0.32, -0.10, 0.28, 0.26),
        ( 0.32, -0.08, 0.30, 0.27),
        (-0.18,  0.22, 0.44, 0.25),
        ( 0.20,  0.20, 0.46, 0.24),
        ( 0.00, -0.22, 0.24, 0.22),
    ]
    for px, py, pz, pr in puff_Layout:
        add_sphere(bm3, pr, (px, py, pz), MAT_PURE_WHITE, segs=16, rings=12)
    # Jagged Angular Impact Sparks shooting outward in Neon Yellow/Orange
    for k in range(8):
        ang = k * 45.0
        rad = math.radians(ang)
        dx, dy = math.cos(rad), math.sin(rad)
        spark_mat = MAT_NITRO_FIRE if k % 2 == 0 else MAT_LED_AMBER
        add_cyl(bm3, 0.055, 0.004, 0.48, (dx * 0.46, dy * 0.46, 0.38 + (k % 3) * 0.12),
                spark_mat, segs=6, rot_deg=(dy * 65.0, -dx * 65.0, 0))
    vfx_objs.append(_spawn_toon_obj("VFX_Pit_03_Wheel_Sparks_And_Cloud", bm3, mat_lib, mat_out, coll, loc=(11.6, base_y, 0.0), outline=0.007))

    # --------------------------------------------------------------------------
    # VFX 04: ANILLO HOLOGRÁFICO DE PISO QTE (`VFX_Pit_04_QTE_Floor_Target_Ring`)
    # --------------------------------------------------------------------------
    bm4 = bmesh.new()
    add_torus(bm4, 1.35, 0.045, (0, 0, 0.05), MAT_NITRO_BLUE, maj_seg=36, min_seg=10)
    add_torus(bm4, 1.05, 0.035, (0, 0, 0.06), MAT_REPAIR_GREEN, maj_seg=32, min_seg=8)
    add_torus(bm4, 0.72, 0.028, (0, 0, 0.07), MAT_MUISCA_GOLD, maj_seg=28, min_seg=8)
    # 3 Forward Chevron Boost Arrows inside the target zone
    for ay in (-0.35, 0.0, 0.35):
        for sx in (-1, 1):
            add_box(bm4, (0.34, 0.07, 0.04), (sx * 0.14, ay, 0.08), MAT_REPAIR_GREEN, rot_deg=(0, 0, sx * 32), bevel=0.01)
    vfx_objs.append(_spawn_toon_obj("VFX_Pit_04_QTE_Floor_Target_Ring", bm4, mat_lib, mat_out, coll, loc=(14.4, base_y, 0.0), outline=0.006))

    # --------------------------------------------------------------------------
    # VFX 05: ONDA EXPANSIVA DE SALIDA PERFECTA (`VFX_Pit_05_Perfect_Exit_Shockwave`)
    # --------------------------------------------------------------------------
    bm5 = bmesh.new()
    # Supersonic Mach Cone + Dual Expanding Golden/Cyan Plasma Rings
    add_cyl(bm5, 0.18, 0.92, 1.15, (0.0, 0.0, 0.65), MAT_NITRO_BLUE, segs=24, rot_deg=(90, 0, 0))
    add_torus(bm5, 0.95, 0.055, (0.0, 0.45, 0.65), MAT_MUISCA_GOLD, maj_seg=28, min_seg=10, rot_deg=(90, 0, 0))
    add_torus(bm5, 0.62, 0.042, (0.0, -0.15, 0.65), MAT_NITRO_FIRE, maj_seg=24, min_seg=10, rot_deg=(90, 0, 0))
    for k in range(6):
        ang = math.radians(k * 60.0)
        add_cyl(bm5, 0.07, 0.005, 0.85, (math.cos(ang) * 0.72, 0.25, 0.65 + math.sin(ang) * 0.72),
                MAT_NITRO_FIRE, segs=8, rot_deg=(-90, 0, 0))
    vfx_objs.append(_spawn_toon_obj("VFX_Pit_05_Perfect_Exit_Shockwave", bm5, mat_lib, mat_out, coll, loc=(17.2, base_y, 0.0), outline=0.0065))

    return vfx_objs


def export_pitcrew_and_vfx(mat_lib):
    project_dir = "/Users/luiispineda/Kart Wars"
    out_dirs = {
        "crew": f"{project_dir}/Assets/Resources/PitStop_Crew",
        "vfx": f"{project_dir}/Assets/Resources/VFX_Pits",
        "blender_exp": f"{project_dir}/Blender/Exports/PitStop_Crew_And_VFX",
    }
    for d in out_dirs.values():
        os.makedirs(d, exist_ok=True)

    set_cel_materials_export_pbr_mode(mat_lib, use_pbr=True)
    try:
        def _export_single(obj, filepath):
            orig_loc = obj.location.copy()
            orig_rot = obj.rotation_euler.copy()
            obj.location = (0, 0, 0)
            obj.rotation_euler = (0, 0, 0)
            bpy.context.view_layer.update()

            bpy.ops.object.select_all(action='DESELECT')
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.export_scene.fbx(
                filepath=filepath,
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
            )
            obj.location = orig_loc
            obj.rotation_euler = orig_rot
            bpy.context.view_layer.update()

        crew_col = bpy.data.collections.get("07_Pit_Crew_Escuderias")
        if crew_col:
            for obj in crew_col.objects:
                if obj.type == 'MESH':
                    _export_single(obj, f"{out_dirs['crew']}/{obj.name}.fbx")
                    _export_single(obj, f"{out_dirs['blender_exp']}/{obj.name}.fbx")

        vfx_col = bpy.data.collections.get("08_Pit_Stop_Repair_VFX_Meshes")
        if vfx_col:
            for obj in vfx_col.objects:
                if obj.type == 'MESH':
                    _export_single(obj, f"{out_dirs['vfx']}/{obj.name}.fbx")
                    _export_single(obj, f"{out_dirs['blender_exp']}/{obj.name}.fbx")
    finally:
        set_cel_materials_export_pbr_mode(mat_lib, use_pbr=False)


def build_all_pitcrew_and_vfx(export_fbx=True):
    mat_lib, mat_out = get_expansion_material_library()
    crew_objs = build_pit_crew_by_escuderias(mat_lib, mat_out)
    vfx_objs = build_pit_stop_repair_vfx(mat_lib, mat_out)
    if export_fbx:
        export_pitcrew_and_vfx(mat_lib)
    bpy.ops.wm.save_mainfile()
    return {
        "pit_crew_escuderias": [o.name for o in crew_objs],
        "pit_stop_vfx": [o.name for o in vfx_objs],
    }
