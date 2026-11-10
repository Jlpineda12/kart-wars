"""
Kart Wars Colombia — Expansion Pack in Blender (Cel-Shading + Inverted-Hull Ink Outline):
1. `04_Podium_And_Medals_Cinematic`:
   - `Podium_Cinematic_Stage` (1st Gold, 2nd Silver, 3rd Bronze platforms + Colombian Tricolor Arch + Confetti Cannons)
   - `Medal_01_Gold`, `Medal_02_Silver`, `Medal_03_Bronze` (Colombian tricolor neck ribbon + Muisca Sun star relief + 1/2/3 emblem)
   - `Trophy_Copa_Colombia` (Golden Muisca Championship Cup with Muzo Emerald centerpiece)
2. `05_Karts_And_Motos_Colombia_Wave2` (Exact Kart Wars scale: Forward = -Y, Up = +Z, wheelbase Y = ±0.68):
   - `Kart_12_CocaCola_Tienda` ("Expreso Coca-Cola de Tienda" — Red soda delivery truck-kart, white wave stripe, bottle crates & twin fizzing glass cola bottle rockets)
   - `Moto_13_Mensajera_Urbana` ("La Mensajera Urbana RX/Boxer" — Colombian street delivery motorcycle at kart scale with rear insulated delivery box & twin exhausts)
   - `Moto_14_Torito_Mototaxi` ("El Torito Mototaxi Costeño" — 3-wheel coastal tuk-tuk mototaxi with yellow/blue/red canopy, roof fringes & Caribbean Picó speaker turbo)
   - `Kart_15_Carrito_Helados` ("Carrito de Helados BonIce/CremHelado" — Street ice-cream freezer kart with bell, parasol umbrella & cryo-popsicle boosters)
3. `06_Props_Mapas_Colombia_Kit` (8 Game-Ready Colombian Map Props + Tire-Repair Bubble Pickup):
   - `Prop_Map_01_Tienda_Esquina_CocaCola`
   - `Prop_Map_02_Canastas_Gaseosa_Stack`
   - `Prop_Map_03_Mesa_Sillas_Tienda`
   - `Prop_Map_04_Carrito_Empanadas_Callejero`
   - `Prop_Map_05_Arco_Pits_Escuderia`
   - `Prop_Map_06_Burbuja_Botiquin_Llantas`
   - `Prop_Map_07_Cancha_Tejo_Explosiva`
   - `Prop_Map_08_Palma_Cera_Cafetera`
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
    MAT_MUISCA_GOLD, MAT_COPPER_GRECA, MAT_TIRE_RUBBER, MAT_WHITEWALL,
    MAT_SEAT_DARK, MAT_SADDLE_TAN, MAT_WOOD_PAISA, MAT_BURLAP_CAFE,
    MAT_VUELTIAO_WEAVE, MAT_CHIVA_FILETEADO, MAT_MILLOS_CHECK, MAT_HAZARD_STRIPE,
    MAT_CHOCO_GLAZE, MAT_SPONGE_CAKE, MAT_EMPANADA_CRUST, MAT_ORCHID_PURPLE,
    MAT_PLANTAIN_GREEN, MAT_GLASS_TOON, MAT_PINK_SODA, MAT_EMERALD_GLOW,
    MAT_NITRO_BLUE, MAT_NITRO_FIRE, MAT_HEADLIGHT, MAT_TAILLIGHT, MAT_LED_AMBER,
    create_cel_node_material, build_kart_cel_material_library,
    set_cel_materials_export_pbr_mode,
)
from kart_mesh_primitives import (
    add_box, add_cyl, add_sphere, add_faceted_gem, add_torus,
    add_spline_loft, add_spline_tube, add_wheel_arch_fender,
    add_swept_wing, merge_part, finalize_toon_mesh, attach_toon_modifiers,
    get_or_create_collection,
)
from kart_cultural_models import add_pro_kart_chassis_and_cockpit

# Custom expansion material IDs
MAT_COCA_RED       = 301
MAT_COLA_DARK      = 302
MAT_SILVER_MEDAL   = 303
MAT_BRONZE_MEDAL   = 304
MAT_BUBBLE_CYAN    = 305
MAT_REPAIR_GREEN   = 306
MAT_ICE_CREAM_PINK = 307
MAT_CLAY_TEJO      = 308


def get_expansion_material_library():
    """Loads existing M_Cel_* materials and adds custom expansion Cel-Shading materials."""
    lib, mat_out = build_kart_cel_material_library()
    lib[MAT_COCA_RED] = create_cel_node_material(
        "M_Cel_CocaCola_Red", (0.91, 0.05, 0.09), "CAR_PAINT",
        spec_roughness=0.12, spec_threshold=0.62, spec_strength=0.48
    )
    lib[MAT_COLA_DARK] = create_cel_node_material(
        "M_Cel_Cola_LiquidDark", (0.14, 0.04, 0.02), "GLASS",
        spec_roughness=0.08, spec_threshold=0.52, spec_strength=0.65, roughness_export=0.10
    )
    lib[MAT_SILVER_MEDAL] = create_cel_node_material(
        "M_Cel_Medal_Silver", (0.83, 0.87, 0.93), "METAL_BRUSHED",
        spec_roughness=0.16, spec_threshold=0.46, spec_strength=0.50,
        metallic_export=0.95, roughness_export=0.16
    )
    lib[MAT_BRONZE_MEDAL] = create_cel_node_material(
        "M_Cel_Medal_Bronze", (0.82, 0.46, 0.22), "METAL_BRUSHED",
        spec_roughness=0.18, spec_threshold=0.48, spec_strength=0.45,
        spec_tint=(1.0, 0.85, 0.65), metallic_export=0.92, roughness_export=0.22
    )
    lib[MAT_BUBBLE_CYAN] = create_cel_node_material(
        "M_Cel_Bubble_Shield", (0.24, 0.88, 1.00), "GLASS",
        spec_roughness=0.06, spec_threshold=0.50, spec_strength=0.75,
        emission_strength=0.65, roughness_export=0.08
    )
    lib[MAT_REPAIR_GREEN] = create_cel_node_material(
        "M_Cel_Repair_NeonGreen", (0.12, 0.95, 0.38),
        emission_strength=1.6,
        plasma_colors=((0.85, 1.0, 0.88), (0.16, 0.96, 0.42), (0.04, 0.62, 0.22))
    )
    lib[MAT_ICE_CREAM_PINK] = create_cel_node_material(
        "M_Cel_IceCream_Strawberry", (0.98, 0.42, 0.66), "CAR_PAINT",
        spec_roughness=0.18, spec_threshold=0.66, spec_strength=0.36
    )
    lib[MAT_CLAY_TEJO] = create_cel_node_material(
        "M_Cel_Tejo_ClayMud", (0.48, 0.29, 0.18), "LEATHER",
        scale=4.0, spec_roughness=0.45, spec_threshold=0.74, spec_strength=0.12, roughness_export=0.80
    )
    return lib, mat_out


def _clear_collection(coll_name):
    col = bpy.data.collections.get(coll_name)
    if not col:
        return
    for obj in list(col.objects):
        mesh = obj.data if obj.type == 'MESH' else None
        bpy.data.objects.remove(obj, do_unlink=True)
        if mesh and mesh.users == 0:
            bpy.data.meshes.remove(mesh)


def _spawn_toon_obj(name, bm, mat_lib, mat_out, coll, loc=(0, 0, 0), rot_deg=(0, 0, 0), parent=None, outline=0.0085):
    mesh = finalize_toon_mesh(name + "_Mesh", bm, mat_lib, mat_out, outline_thickness=outline)
    obj = bpy.data.objects.new(name, mesh)
    coll.objects.link(obj)
    if parent:
        obj.parent = parent
    obj.location = loc
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    attach_toon_modifiers(obj, outline)
    return obj


def _add_podium_disc(name, loc, radius, mat_lib, mat_out, coll, rim_mat=MAT_NITRO_BLUE):
    bm = bmesh.new()
    add_cyl(bm, radius, radius * 1.03, 0.10, (0, 0, 0.05), MAT_MILLOS_BLUE, segs=36)
    add_torus(bm, radius * 0.99, 0.032, (0, 0, 0.09), rim_mat, maj_seg=36, min_seg=10)
    return _spawn_toon_obj(name, bm, mat_lib, mat_out, coll, loc=loc, outline=0.009)


def _add_cola_bottle(bm, center, scale=1.0, rot_deg=(0, 0, 0), fizz=False):
    """Builds a classic contoured glass Coca-Cola bottle with red label & gold/red crown cap."""
    cx, cy, cz = center
    s = scale
    # Contoured bottle body via spline loft along Z (rotated or local)
    bm_b = bmesh.new()
    add_spline_loft(bm_b, [
        (0.0, 0.0, 0.00 * s, 0.048 * s, 0.048 * s),
        (0.0, 0.0, 0.08 * s, 0.056 * s, 0.056 * s),
        (0.0, 0.0, 0.16 * s, 0.044 * s, 0.044 * s),
        (0.0, 0.0, 0.24 * s, 0.058 * s, 0.058 * s),
        (0.0, 0.0, 0.34 * s, 0.024 * s, 0.024 * s),
        (0.0, 0.0, 0.42 * s, 0.020 * s, 0.020 * s),
    ], MAT_COLA_DARK, samples_per_seg=3, ring_pts=16, rot_deg=(90, 0, 0))
    # Note: add_spline_loft lofts along Y; let's build bottle cleanly with cylinders/cones along Z!
    bm_b.free()

    # Clean Z-axis contoured bottle using stacked beveled cylinders
    part = bmesh.new()
    add_cyl(part, 0.050 * s, 0.056 * s, 0.14 * s, (0, 0, 0.07 * s), MAT_COLA_DARK, segs=18)
    # Red Coca-Cola label band with white wave stripe
    add_cyl(part, 0.057 * s, 0.055 * s, 0.09 * s, (0, 0, 0.17 * s), MAT_COCA_RED, segs=18)
    add_torus(part, 0.056 * s, 0.008 * s, (0, 0, 0.17 * s), MAT_PURE_WHITE, maj_seg=18, min_seg=8, rot_deg=(8, 0, 0))
    # Upper shoulder & glass neck
    add_cyl(part, 0.054 * s, 0.024 * s, 0.10 * s, (0, 0, 0.26 * s), MAT_COLA_DARK, segs=18)
    add_cyl(part, 0.022 * s, 0.020 * s, 0.08 * s, (0, 0, 0.35 * s), MAT_GLASS_TOON, segs=16)
    # Crimped crown cap (Tapa Corona)
    add_cyl(part, 0.025 * s, 0.023 * s, 0.022 * s, (0, 0, 0.40 * s), MAT_COCA_RED, segs=16)
    if fizz:
        add_cyl(part, 0.022 * s, 0.065 * s, 0.22 * s, (0, 0, 0.50 * s), MAT_NITRO_FIRE, segs=16)
        add_sphere(part, 0.055 * s, (0, 0, 0.62 * s), MAT_PURE_WHITE, segs=14, rings=10)
    from kart_mesh_primitives import _xform
    merge_part(bm, part, MAT_COLA_DARK, _xform(center, rot_deg), smooth=True)


# ==============================================================================
# 1. PODIO DE GANADORES, MEDALLAS Y TROFEO PARA CINEMÁTICA FINAL
# ==============================================================================
def build_podium_and_medals(mat_lib, mat_out):
    coll_name = "04_Podium_And_Medals_Cinematic"
    _clear_collection(coll_name)
    coll = get_or_create_collection(coll_name)

    base_loc = (0.0, 13.5, 0.0)
    root = bpy.data.objects.new("Cinematic_Victory_Podium_Root", None)
    root.empty_display_type = 'PLAIN_AXES'
    root.empty_display_size = 0.5
    root.location = base_loc
    coll.objects.link(root)

    # 1.1 Main 3-Tier Victory Podium Stage (sized so either Characters OR full Karts fit!)
    bm = bmesh.new()
    # Grand base platform with red carpet & golden border
    add_box(bm, (8.6, 3.8, 0.18), (0.0, 0.0, 0.09), MAT_MATTE_CHARCOAL, bevel=0.04)
    add_box(bm, (8.2, 3.4, 0.04), (0.0, 0.0, 0.19), MAT_SANTAFE_RED, bevel=0.015)

    # 1st Place Center Tier (Gold - Highest: Z up to 1.05m, width 2.6m, depth 2.6m)
    add_cyl(bm, 1.45, 1.38, 0.88, (0.0, 0.0, 0.62), MAT_PURE_WHITE, segs=32)
    add_cyl(bm, 1.48, 1.48, 0.10, (0.0, 0.0, 1.04), MAT_MUISCA_GOLD, segs=32)
    add_torus(bm, 1.44, 0.045, (0.0, 0.0, 0.62), MAT_MUISCA_GOLD, maj_seg=32, min_seg=10)
    # 3D Number "1" on front (-Y face)
    add_box(bm, (0.52, 0.08, 0.56), (0.0, -1.42, 0.62), MAT_MATTE_CHARCOAL, bevel=0.02)
    add_box(bm, (0.14, 0.10, 0.40), (0.0, -1.46, 0.62), MAT_MUISCA_GOLD, bevel=0.015)
    add_box(bm, (0.28, 0.10, 0.09), (0.0, -1.46, 0.44), MAT_MUISCA_GOLD, bevel=0.015)
    add_box(bm, (0.20, 0.10, 0.08), (-0.05, -1.46, 0.78), MAT_MUISCA_GOLD, rot_deg=(0, -22, 0), bevel=0.012)

    # 2nd Place Left Tier (-X = -2.75, Silver: Z up to 0.76m)
    add_cyl(bm, 1.32, 1.26, 0.60, (-2.75, 0.0, 0.48), MAT_PURE_WHITE, segs=32)
    add_cyl(bm, 1.35, 1.35, 0.09, (-2.75, 0.0, 0.78), MAT_SILVER_MEDAL, segs=32)
    add_torus(bm, 1.31, 0.038, (-2.75, 0.0, 0.48), MAT_SILVER_MEDAL, maj_seg=32, min_seg=10)
    # 3D Number "2" on front (-Y face)
    add_box(bm, (0.48, 0.08, 0.46), (-2.75, -1.29, 0.48), MAT_MATTE_CHARCOAL, bevel=0.02)
    add_box(bm, (0.26, 0.10, 0.075), (-2.75, -1.33, 0.63), MAT_SILVER_MEDAL, bevel=0.01)
    add_box(bm, (0.08, 0.10, 0.16), (-2.65, -1.33, 0.55), MAT_SILVER_MEDAL, bevel=0.01)
    add_box(bm, (0.26, 0.10, 0.075), (-2.75, -1.33, 0.48), MAT_SILVER_MEDAL, bevel=0.01)
    add_box(bm, (0.08, 0.10, 0.16), (-2.85, -1.33, 0.40), MAT_SILVER_MEDAL, bevel=0.01)
    add_box(bm, (0.26, 0.10, 0.075), (-2.75, -1.33, 0.33), MAT_SILVER_MEDAL, bevel=0.01)

    # 3rd Place Right Tier (+X = +2.75, Bronze: Z up to 0.58m)
    add_cyl(bm, 1.26, 1.20, 0.42, (2.75, 0.0, 0.39), MAT_PURE_WHITE, segs=32)
    add_cyl(bm, 1.29, 1.29, 0.08, (2.75, 0.0, 0.60), MAT_BRONZE_MEDAL, segs=32)
    add_torus(bm, 1.25, 0.035, (2.75, 0.0, 0.39), MAT_BRONZE_MEDAL, maj_seg=32, min_seg=10)
    # 3D Number "3" on front (-Y face)
    add_box(bm, (0.44, 0.08, 0.38), (2.75, -1.23, 0.39), MAT_MATTE_CHARCOAL, bevel=0.02)
    for dz in (0.50, 0.39, 0.28):
        add_box(bm, (0.24, 0.10, 0.065), (2.75, -1.27, dz), MAT_BRONZE_MEDAL, bevel=0.01)
    add_box(bm, (0.075, 0.10, 0.28), (2.84, -1.27, 0.39), MAT_BRONZE_MEDAL, bevel=0.01)

    # Colombian Tricolor Festive Arch behind the Podium (+Y = 1.45)
    for col_mat, r_offset in (
        (MAT_CHIVA_YELLOW, 0.00),
        (MAT_MILLOS_BLUE, -0.14),
        (MAT_SANTAFE_RED, -0.28),
    ):
        pts = []
        for i in range(15):
            ang = math.pi * i / 14.0
            rx = (3.85 + r_offset) * math.cos(ang)
            rz = 0.20 + (3.25 + r_offset) * math.sin(ang)
            pts.append((rx, 1.35, rz))
        add_spline_tube(bm, pts, 0.085, col_mat, samples_per_seg=3, sides=14)

    # Arch Base Pillars & Twin Confetti Nitro Cannons on both sides
    for sx in (-1, 1):
        add_cyl(bm, 0.28, 0.24, 1.10, (sx * 3.85, 1.35, 0.65), MAT_MUISCA_GOLD, segs=20)
        # Confetti Cannon Barrel
        add_cyl(bm, 0.16, 0.22, 0.75, (sx * 3.95, -0.95, 0.55), MAT_GOLD_BRASS, segs=18, rot_deg=(28, sx * -18, 0))
        add_sphere(bm, 0.18, (sx * 3.78, -0.78, 0.88), MAT_NITRO_FIRE, segs=14, rings=10)

    # Crown Star on top of the Arch
    add_faceted_gem(bm, (0.36, 0.14, 0.36), (0.0, 1.32, 3.65), MAT_MUISCA_GOLD, sides=8, rot_deg=(90, 0, 0))
    add_faceted_gem(bm, (0.20, 0.16, 0.20), (0.0, 1.30, 3.65), MAT_EMERALD_GLOW, sides=8, rot_deg=(90, 0, 0))

    podium_obj = _spawn_toon_obj("Podium_Cinematic_Stage", bm, mat_lib, mat_out, coll, parent=root, outline=0.012)

    # Placement Sockets on Podium for 1st, 2nd, 3rd winners
    for s_name, s_loc in (
        ("Socket_Winner_1st", (0.0, 0.0, 1.09)),
        ("Socket_Winner_2nd", (-2.75, 0.0, 0.83)),
        ("Socket_Winner_3rd", (2.75, 0.0, 0.64)),
    ):
        e = bpy.data.objects.new(s_name, None)
        e.empty_display_type = 'ARROWS'
        e.empty_display_size = 0.35
        e.parent = podium_obj
        e.location = s_loc
        coll.objects.link(e)

    # 1.2 Build the 3 Final Cinematic Medals (1st Gold, 2nd Silver, 3rd Bronze)
    medal_specs = [
        ("Medal_01_Gold",   MAT_MUISCA_GOLD,  MAT_EMERALD_GLOW, 1, ( 0.00, -1.85, 0.65)),
        ("Medal_02_Silver", MAT_SILVER_MEDAL, MAT_NITRO_BLUE,   2, (-2.75, -1.85, 0.55)),
        ("Medal_03_Bronze", MAT_BRONZE_MEDAL, MAT_SANTAFE_RED,  3, ( 2.75, -1.85, 0.48)),
    ]
    medals = []
    for m_name, metal_mat, gem_mat, rank_num, display_loc in medal_specs:
        bm_m = bmesh.new()
        # V-Shaped Colombian Tricolor Neck Ribbon (Yellow outer, Blue mid, Red inner)
        for sx in (-1, 1):
            for band_idx, b_mat, x_off in (
                (0, MAT_CHIVA_YELLOW, -0.028),
                (1, MAT_MILLOS_BLUE,   0.000),
                (2, MAT_SANTAFE_RED,   0.028),
            ):
                add_spline_tube(bm_m, [
                    (sx * (0.04 + x_off * 0.5), 0.0, 0.24),
                    (sx * (0.18 + x_off), -0.03, 0.52),
                    (sx * (0.24 + x_off),  0.08, 0.76),
                ], 0.018, b_mat, samples_per_seg=4, sides=8, scale_profile=(1.6, 0.45))
        # Back collar ribbon loop
        add_spline_tube(bm_m, [
            (-0.24, 0.08, 0.76), (0.0, 0.14, 0.80), (0.24, 0.08, 0.76)
        ], 0.024, MAT_CHIVA_YELLOW, samples_per_seg=4, sides=10)

        # Gold/Metal Clasp Bail Ring at top of medallion
        add_torus(bm_m, 0.045, 0.012, (0.0, 0.0, 0.22), metal_mat, maj_seg=20, min_seg=8, rot_deg=(90, 0, 0))

        # Medallion Main Disc (facing -Y)
        add_cyl(bm_m, 0.19, 0.19, 0.038, (0.0, 0.0, 0.0), metal_mat, segs=32, rot_deg=(90, 0, 0))
        add_torus(bm_m, 0.185, 0.020, (0.0, -0.015, 0.0), metal_mat, maj_seg=32, min_seg=10, rot_deg=(90, 0, 0))

        # 8-Point Muisca Sun Star Rays around the medallion rim
        for k in range(8):
            ang = k * 45.0
            rad = math.radians(ang)
            rx = math.cos(rad) * 0.195
            rz = math.sin(rad) * 0.195
            add_box(bm_m, (0.038, 0.026, 0.055), (rx, -0.005, rz), metal_mat, rot_deg=(0, ang, 0), taper_top=0.35, bevel=0.005)

        # Center Gem & Rank Bars on front (-Y) and back (+Y)
        add_faceted_gem(bm_m, (0.065, 0.025, 0.065), (0.0, -0.026, 0.04), gem_mat, sides=8, rot_deg=(90, 0, 0))
        # Roman/Bar rank indicator below gem (I, II, III)
        for r_i in range(rank_num):
            bx = (r_i - (rank_num - 1) * 0.5) * 0.042
            add_box(bm_m, (0.022, 0.018, 0.065), (bx, -0.025, -0.065), MAT_PURE_WHITE, bevel=0.004)

        m_obj = _spawn_toon_obj(m_name, bm_m, mat_lib, mat_out, coll, loc=display_loc, parent=root, outline=0.005)
        medals.append(m_obj)

    # 1.3 Build the Championship Trophy (`Trophy_Copa_Colombia`) perched on the 1st Place Podium
    bm_t = bmesh.new()
    # Stepped Obsidian & Muisca Gold Base
    add_cyl(bm_t, 0.24, 0.20, 0.12, (0.0, 0.0, 0.06), MAT_MATTE_CHARCOAL, segs=24)
    add_cyl(bm_t, 0.19, 0.16, 0.08, (0.0, 0.0, 0.16), MAT_MUISCA_GOLD, segs=24)
    # Sculpted Stem & Cup Chalice
    add_cyl(bm_t, 0.065, 0.048, 0.22, (0.0, 0.0, 0.30), MAT_MUISCA_GOLD, segs=20)
    add_torus(bm_t, 0.072, 0.018, (0.0, 0.0, 0.30), MAT_EMERALD_GLOW, maj_seg=20, min_seg=8)
    add_cyl(bm_t, 0.08, 0.24, 0.36, (0.0, 0.0, 0.58), MAT_MUISCA_GOLD, segs=28)
    add_torus(bm_t, 0.235, 0.022, (0.0, 0.0, 0.75), MAT_GOLD_BRASS, maj_seg=28, min_seg=10)
    # Twin Ornate Wing Handles
    for sx in (-1, 1):
        add_spline_tube(bm_t, [
            (sx * 0.12, 0.0, 0.44),
            (sx * 0.31, 0.0, 0.56),
            (sx * 0.34, 0.0, 0.72),
            (sx * 0.21, 0.0, 0.74),
        ], 0.022, MAT_GOLD_BRASS, samples_per_seg=4, sides=10)
    # Central Glowing Muzo Emerald Jewel & Crown Star
    add_faceted_gem(bm_t, (0.09, 0.04, 0.12), (0.0, -0.18, 0.60), MAT_EMERALD_GLOW, sides=8, rot_deg=(90, 0, 0))
    add_faceted_gem(bm_t, (0.11, 0.05, 0.11), (0.0, 0.0, 0.90), MAT_MUISCA_GOLD, sides=8, rot_deg=(90, 0, 0))

    trophy_obj = _spawn_toon_obj("Trophy_Copa_Colombia", bm_t, mat_lib, mat_out, coll, loc=(0.0, -0.85, 1.09), parent=root, outline=0.0065)
    return [podium_obj, trophy_obj] + medals


# ==============================================================================
# 2. NUEVOS KARTS Y MOTOS DE CULTURA COLOMBIANA (ESCALA OFICIAL DEL JUEGO)
# ==============================================================================
def _build_standard_wheel(name, rim_mat, spoke_mat, mat_lib, mat_out, r_out=0.25, width=0.22):
    bm = bmesh.new()
    add_cyl(bm, r_out, r_out, width, (0, 0, 0), MAT_TIRE_RUBBER, segs=28, rot_deg=(0, 90, 0))
    add_cyl(bm, r_out * 0.62, r_out * 0.62, width * 1.04, (0, 0, 0), rim_mat, segs=24, rot_deg=(0, 90, 0))
    for k in range(6):
        ang = k * 60.0
        rad = math.radians(ang)
        add_box(bm, (width * 1.06, 0.028, r_out * 0.54), (0, math.sin(rad) * r_out * 0.28, math.cos(rad) * r_out * 0.28),
                spoke_mat, rot_deg=(-ang, 0, 0), bevel=0.005)
    add_cyl(bm, 0.048, 0.042, width * 1.12, (0, 0, 0), MAT_CHROME, segs=16, rot_deg=(0, 90, 0))
    return finalize_toon_mesh(name, bm, mat_lib, mat_out, 0.006)


def _attach_standard_kart_hierarchy(root_name, kart_id, title, loc, rot_z_deg, body_mesh, wheel_mesh,
                                    front_mesh, turbo_mesh, topper_mesh, coll, wheel_layout="KART_4W"):
    root = bpy.data.objects.new(root_name, None)
    root.empty_display_type = 'PLAIN_AXES'
    root.empty_display_size = 0.35
    root.location = loc
    root.rotation_euler = (0.0, 0.0, math.radians(rot_z_deg))
    root["kart_id"] = kart_id
    root["kart_title"] = title
    coll.objects.link(root)

    body_obj = bpy.data.objects.new(f"{root_name}_Body", body_mesh)
    body_obj.parent = root
    attach_toon_modifiers(body_obj, 0.0085)
    coll.objects.link(body_obj)

    sock_drv = bpy.data.objects.new(f"{root_name}_Socket_Driver", None)
    sock_drv.empty_display_type = 'ARROWS'
    sock_drv.empty_display_size = 0.20
    sock_drv.parent = root
    sock_drv.location = (0.0, 0.10, 0.22)
    coll.objects.link(sock_drv)

    if wheel_layout == "MOTO_2W":
        # True 2-wheel motorcycle geometry centered on X=0, while keeping the 4 standard socket names for Unity!
        wheel_sockets = [
            ("Socket_Wheel_FL", (0.0, -0.72, 0.26), 0.0,     1.02),
            ("Socket_Wheel_FR", (0.0, -0.72, 0.26), math.pi, 0.01),  # hidden dummy pair for 4W scripts
            ("Socket_Wheel_RL", (0.0,  0.68, 0.28), 0.0,     1.10),
            ("Socket_Wheel_RR", (0.0,  0.68, 0.28), math.pi, 0.01),
        ]
    elif wheel_layout == "TRICYCLE_3W":
        # 1 Front steering wheel + 2 Rear drive wheels (Mototaxi Torito)
        wheel_sockets = [
            ("Socket_Wheel_FL", ( 0.00, -0.76, 0.25), 0.0,     1.00),
            ("Socket_Wheel_FR", ( 0.00, -0.76, 0.25), math.pi, 0.01),
            ("Socket_Wheel_RL", (-0.58,  0.68, 0.27), math.pi, 1.06),
            ("Socket_Wheel_RR", ( 0.58,  0.68, 0.27), 0.0,     1.06),
        ]
    else:
        wheel_sockets = [
            ("Socket_Wheel_FL", (-0.56, -0.68, 0.25), math.pi, 1.00),
            ("Socket_Wheel_FR", ( 0.56, -0.68, 0.25), 0.0,     1.00),
            ("Socket_Wheel_RL", (-0.60,  0.68, 0.27), math.pi, 1.08),
            ("Socket_Wheel_RR", ( 0.60,  0.68, 0.27), 0.0,     1.08),
        ]

    for s_name, s_loc, s_rz, s_sc in wheel_sockets:
        sock = bpy.data.objects.new(f"{root_name}_{s_name}", None)
        sock.empty_display_type = 'CIRCLE'
        sock.empty_display_size = 0.15
        sock.parent = root
        sock.location = s_loc
        coll.objects.link(sock)
        if s_sc > 0.05:
            w_obj = bpy.data.objects.new(f"{root_name}_{s_name}_Mesh", wheel_mesh)
            w_obj.parent = sock
            w_obj.rotation_euler = (0.0, 0.0, s_rz)
            w_obj.scale = (s_sc, s_sc, s_sc)
            attach_toon_modifiers(w_obj, 0.0065)
            coll.objects.link(w_obj)

    prop_sockets = [
        ("Socket_Front_Prop", (0.0,  -1.16, 0.23), front_mesh,  0.0065),
        ("Socket_Rear_Turbo", (0.0,   0.94, 0.52), turbo_mesh,  0.0065),
        ("Socket_Topper",     (-0.36, 0.50, 0.68), topper_mesh, 0.0055),
    ]
    for s_name, s_loc, p_mesh, o_th in prop_sockets:
        sock = bpy.data.objects.new(f"{root_name}_{s_name}", None)
        sock.empty_display_type = 'CUBE'
        sock.empty_display_size = 0.10
        sock.parent = root
        sock.location = s_loc
        coll.objects.link(sock)
        if p_mesh:
            p_obj = bpy.data.objects.new(f"{root_name}_{s_name}_Mesh", p_mesh)
            p_obj.parent = sock
            attach_toon_modifiers(p_obj, o_th)
            coll.objects.link(p_obj)

    return root


def build_colombian_karts_and_motos(mat_lib, mat_out):
    coll_name = "05_Karts_And_Motos_Colombia_Wave2"
    _clear_collection(coll_name)
    coll = get_or_create_collection(coll_name)

    created_roots = []

    # --------------------------------------------------------------------------
    # KART 12: COCA-COLA TIENDA DELIVERY KART ("Expreso Coca-Cola de Tienda")
    # --------------------------------------------------------------------------
    bm_body12 = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm_body12, seat_mat=MAT_PURE_WHITE, frame_mat=MAT_MATTE_CHARCOAL,
                                     spring_mat=MAT_COCA_RED, show_rear_engine=True)
    # Classic Rounded Retro Delivery Hood & Side Bays in Vibrant Coca-Cola Red
    add_spline_loft(bm_body12, [
        (0.0, -1.06, 0.26, 0.25, 0.09),
        (0.0, -0.82, 0.34, 0.34, 0.14),
        (0.0, -0.42, 0.40, 0.38, 0.16),
        (0.0, -0.14, 0.38, 0.36, 0.13),
    ], MAT_COCA_RED, samples_per_seg=5, ring_pts=24, power=0.68)
    # Chrome Classic Radiator Grille & Round Headlights
    add_box(bm_body12, (0.36, 0.06, 0.16), (0.0, -1.05, 0.28), MAT_CHROME, bevel=0.018)
    for sx in (-1, 1):
        add_cyl(bm_body12, 0.065, 0.065, 0.06, (sx * 0.24, -1.02, 0.32), MAT_HEADLIGHT, segs=16, rot_deg=(90, 0, 0))
        add_torus(bm_body12, 0.068, 0.012, (sx * 0.24, -1.04, 0.32), MAT_CHROME, maj_seg=16, min_seg=8, rot_deg=(90, 0, 0))
        # Side Soda Crate Sponsons + Iconic White Dynamic Ribbon Wave!
        add_box(bm_body12, (0.20, 0.88, 0.22), (sx * 0.39, 0.05, 0.28), MAT_COCA_RED, bevel=0.025)
        add_spline_tube(bm_body12, [
            (sx * 0.50, -0.45, 0.26),
            (sx * 0.51, -0.15, 0.33),
            (sx * 0.51,  0.15, 0.24),
            (sx * 0.50,  0.46, 0.32),
        ], 0.028, MAT_PURE_WHITE, samples_per_seg=4, sides=10, scale_profile=(0.45, 1.4))
        # 3 Glass Cola Bottles sitting inside each side rack
        for b_i, by in enumerate((-0.22, 0.04, 0.30)):
            _add_cola_bottle(bm_body12, (sx * 0.39, by, 0.36), scale=0.55)
        add_wheel_arch_fender(bm_body12, (sx * 0.56, -0.68, 0.25), 0.29, 0.23, 0.035, MAT_COCA_RED)
        add_wheel_arch_fender(bm_body12, (sx * 0.60,  0.68, 0.27), 0.31, 0.25, 0.035, MAT_COCA_RED)

    body12_mesh = finalize_toon_mesh("Body_12_CocaCola_Tienda", bm_body12, mat_lib, mat_out, 0.0085)
    wheel12_mesh = _build_standard_wheel("Wheel_12_CocaCola_TapaCorona", MAT_COCA_RED, MAT_PURE_WHITE, mat_lib, mat_out)

    # Front Prop 12: Red Soda Crate Bumper loaded with 4 Glass Bottles
    bm_f12 = bmesh.new()
    add_box(bm_f12, (0.74, 0.22, 0.14), (0.0, 0.0, 0.02), MAT_COCA_RED, bevel=0.02)
    add_box(bm_f12, (0.68, 0.04, 0.07), (0.0, -0.11, 0.02), MAT_PURE_WHITE, bevel=0.01)
    for bx in (-0.24, -0.08, 0.08, 0.24):
        _add_cola_bottle(bm_f12, (bx, 0.0, 0.06), scale=0.48)
    front12_mesh = finalize_toon_mesh("PropFront_12_CanastaCocaCola", bm_f12, mat_lib, mat_out, 0.0065)

    # Rear Turbo 12: Twin Giant Angled Fizzing Glass Coca-Cola Bottles shooting Foam/Nitro!
    bm_t12 = bmesh.new()
    add_box(bm_t12, (0.68, 0.24, 0.14), (0.0, 0.0, -0.04), MAT_COCA_RED, bevel=0.02)
    for sx in (-1, 1):
        _add_cola_bottle(bm_t12, (sx * 0.22, -0.04, 0.0), scale=1.25, rot_deg=(-58, 0, 0), fizz=True)
    turbo12_mesh = finalize_toon_mesh("PropTurbo_12_BotellasFizz", bm_t12, mat_lib, mat_out, 0.0065)

    # Topper 12: Giant Crimped Coca-Cola Crown Bottle Cap Flag
    bm_p12 = bmesh.new()
    add_cyl(bm_p12, 0.016, 0.014, 0.24, (0, 0, 0.12), MAT_CHROME, segs=10)
    add_cyl(bm_p12, 0.12, 0.11, 0.04, (0, 0, 0.28), MAT_COCA_RED, segs=20, rot_deg=(0, 90, 0))
    add_spline_tube(bm_p12, [(0.025, -0.08, 0.28), (0.028, 0.0, 0.30), (0.025, 0.08, 0.26)], 0.014, MAT_PURE_WHITE, sides=8)
    topper12_mesh = finalize_toon_mesh("PropTopper_12_TapaCorona", bm_p12, mat_lib, mat_out, 0.0055)

    _add_podium_disc("Podium_12_CocaCola_Tienda", (-7.6, 6.8, 0.0), 1.55, mat_lib, mat_out, coll, rim_mat=MAT_COCA_RED)
    created_roots.append(_attach_standard_kart_hierarchy(
        "Kart_12_CocaCola_Tienda", 12, "Expreso Coca-Cola de Tienda",
        (-7.6, 6.8, 0.08), -24.0, body12_mesh, wheel12_mesh, front12_mesh, turbo12_mesh, topper12_mesh, coll
    ))

    # --------------------------------------------------------------------------
    # MOTO 13: MOTO MENSAJERA URBANA COLOMBIANA ("La Mensajera RX/Boxer 150")
    # --------------------------------------------------------------------------
    bm_body13 = bmesh.new()
    # Tubular Steel Frame + Engine Block + Telescopic Front Fork + Sculpted Fuel Tank
    add_spline_loft(bm_body13, [
        (0.0, -0.52, 0.56, 0.16, 0.13),
        (0.0, -0.22, 0.62, 0.21, 0.16),
        (0.0,  0.08, 0.44, 0.17, 0.10),
        (0.0,  0.42, 0.48, 0.16, 0.09),
        (0.0,  0.74, 0.54, 0.14, 0.08),
    ], MAT_TRANSMI_RED, samples_per_seg=4, ring_pts=20, power=0.72)
    # Contoured Motorcycle Saddle (aligned with Socket_Driver)
    add_spline_loft(bm_body13, [
        (0.0, -0.10, 0.48, 0.15, 0.06),
        (0.0,  0.15, 0.46, 0.17, 0.07),
        (0.0,  0.45, 0.52, 0.16, 0.07),
    ], MAT_SEAT_DARK, samples_per_seg=3, ring_pts=16)
    # Engine Block & Chrome Cooling Fins
    add_box(bm_body13, (0.24, 0.34, 0.26), (0.0, -0.18, 0.30), MAT_MATTE_CHARCOAL, bevel=0.025)
    add_cyl(bm_body13, 0.09, 0.09, 0.28, (0.0, -0.22, 0.34), MAT_CHROME, segs=16, rot_deg=(0, 90, 0))
    # Front Telescopic Forks + Chrome Handlebars + Sport Fairing & Headlight
    for sx in (-1, 1):
        add_spline_tube(bm_body13, [
            (sx * 0.11, -0.72, 0.26),
            (sx * 0.11, -0.56, 0.52),
            (sx * 0.10, -0.44, 0.74),
        ], 0.024, MAT_CHROME, samples_per_seg=3, sides=12)
        # Rear Swingarm & Yellow Coilover Shocks
        add_spline_tube(bm_body13, [
            (sx * 0.12, 0.12, 0.28),
            (sx * 0.12, 0.68, 0.28),
        ], 0.024, MAT_MATTE_CHARCOAL, samples_per_seg=2, sides=10)
        add_spline_tube(bm_body13, [
            (sx * 0.13, 0.36, 0.50),
            (sx * 0.13, 0.62, 0.30),
        ], 0.022, MAT_CHIVA_YELLOW, samples_per_seg=2, sides=10)
        # Footpegs
        add_cyl(bm_body13, 0.018, 0.018, 0.14, (sx * 0.22, 0.05, 0.24), MAT_MATTE_CHARCOAL, segs=10, rot_deg=(0, 90, 0))

    # Handlebars + Grips + Handguards
    add_spline_tube(bm_body13, [
        (-0.38, -0.38, 0.82), (-0.16, -0.44, 0.78), (0.0, -0.45, 0.75),
        ( 0.16, -0.44, 0.78), ( 0.38, -0.38, 0.82)
    ], 0.018, MAT_CHROME, samples_per_seg=3, sides=10)
    # Front Sport Headlight Cowl & Fender
    add_box(bm_body13, (0.26, 0.18, 0.24), (0.0, -0.58, 0.66), MAT_TRANSMI_RED, taper_front=0.65, bevel=0.025)
    add_cyl(bm_body13, 0.085, 0.085, 0.06, (0.0, -0.68, 0.65), MAT_HEADLIGHT, segs=18, rot_deg=(90, 0, 0))
    add_wheel_arch_fender(bm_body13, (0.0, -0.72, 0.26), 0.28, 0.18, 0.032, MAT_TRANSMI_RED)

    body13_mesh = finalize_toon_mesh("Body_13_Moto_Mensajera", bm_body13, mat_lib, mat_out, 0.0085)
    wheel13_mesh = _build_standard_wheel("Wheel_13_Moto_Urbana", MAT_CHROME, MAT_MATTE_CHARCOAL, mat_lib, mat_out, r_out=0.26, width=0.16)

    # Front Prop 13: Urban Crash Bar ("Defensa Mataburros") with Auxiliary LED Fog Lights
    bm_f13 = bmesh.new()
    add_spline_tube(bm_f13, [
        (-0.32, 0.35, 0.18), (-0.36, 0.10, 0.10), (0.0, 0.0, 0.08),
        ( 0.36, 0.10, 0.10), ( 0.32, 0.35, 0.18)
    ], 0.022, MAT_MATTE_CHARCOAL, samples_per_seg=3, sides=10)
    for sx in (-1, 1):
        add_cyl(bm_f13, 0.045, 0.045, 0.06, (sx * 0.26, 0.04, 0.14), MAT_LED_AMBER, segs=14, rot_deg=(90, 0, 0))
    front13_mesh = finalize_toon_mesh("PropFront_13_DefensaMoto", bm_f13, mat_lib, mat_out, 0.0065)

    # Rear Turbo 13: Iconic Orange/Red Colombian Insulated Delivery Box ("Cajón Domiciliario") + Twin Exhausts
    bm_t13 = bmesh.new()
    add_box(bm_t13, (0.48, 0.44, 0.42), (0.0, -0.18, 0.22), MAT_WRAPPER_ORANGE, bevel=0.035)
    add_box(bm_t13, (0.50, 0.46, 0.06), (0.0, -0.18, 0.36), MAT_PURE_WHITE, bevel=0.015)
    add_box(bm_t13, (0.36, 0.03, 0.14), (0.0,  0.05, 0.22), MAT_CHIVA_YELLOW, bevel=0.008)
    for sx in (-1, 1):
        add_cyl(bm_t13, 0.055, 0.068, 0.36, (sx * 0.22, -0.05, -0.06), MAT_CHROME, segs=16, rot_deg=(-72, 0, 0))
        add_cyl(bm_t13, 0.048, 0.085, 0.22, (sx * 0.22,  0.16, -0.01), MAT_NITRO_FIRE, segs=14, rot_deg=(-72, 0, 0))
    turbo13_mesh = finalize_toon_mesh("PropTurbo_13_CajonDomicilios", bm_t13, mat_lib, mat_out, 0.0065)

    # Topper 13: Mini Messenger Helmet Antenna
    bm_p13 = bmesh.new()
    add_sphere(bm_p13, (0.11, 0.13, 0.10), (0.0, 0.0, 0.12), MAT_CHIVA_YELLOW, segs=16, rings=12)
    add_box(bm_p13, (0.16, 0.08, 0.06), (0.0, -0.08, 0.12), MAT_GLASS_TOON, bevel=0.015)
    topper13_mesh = finalize_toon_mesh("PropTopper_13_Casco Urbano", bm_p13, mat_lib, mat_out, 0.0055)

    _add_podium_disc("Podium_13_Moto_Mensajera", (-3.8, 6.8, 0.0), 1.55, mat_lib, mat_out, coll, rim_mat=MAT_WRAPPER_ORANGE)
    created_roots.append(_attach_standard_kart_hierarchy(
        "Moto_13_Mensajera_Urbana", 13, "La Mensajera Urbana RX/Boxer",
        (-3.8, 6.8, 0.08), -24.0, body13_mesh, wheel13_mesh, front13_mesh, turbo13_mesh, topper13_mesh, coll,
        wheel_layout="MOTO_2W"
    ))

    # --------------------------------------------------------------------------
    # MOTO 14: MOTOTAXI TORITO COSTEÑO ("El Torito Picó Champetero" — 3 Ruedas)
    # --------------------------------------------------------------------------
    bm_body14 = bmesh.new()
    # Lower Tuk-Tuk Body Tub in Coastal Yellow & Red
    add_spline_loft(bm_body14, [
        (0.0, -0.92, 0.30, 0.22, 0.14),
        (0.0, -0.48, 0.38, 0.42, 0.22),
        (0.0,  0.12, 0.34, 0.48, 0.18),
        (0.0,  0.76, 0.38, 0.50, 0.22),
    ], MAT_CHIVA_YELLOW, samples_per_seg=4, ring_pts=22, power=0.65)
    # Red lower skirt & Front Mudguard over single front wheel
    add_box(bm_body14, (0.94, 1.30, 0.12), (0.0, 0.08, 0.20), MAT_SANTAFE_RED, bevel=0.025)
    add_wheel_arch_fender(bm_body14, (0.0, -0.76, 0.25), 0.28, 0.22, 0.034, MAT_SANTAFE_RED)
    # Central Cyclops Chrome Headlight
    add_cyl(bm_body14, 0.095, 0.095, 0.07, (0.0, -0.94, 0.36), MAT_HEADLIGHT, segs=18, rot_deg=(90, 0, 0))
    add_torus(bm_body14, 0.10, 0.016, (0.0, -0.96, 0.36), MAT_CHROME, maj_seg=18, min_seg=8, rot_deg=(90, 0, 0))
    # Panoramic Tuk-Tuk Windshield + Canopy Pillars + Blue/Yellow/Red Roof
    add_box(bm_body14, (0.76, 0.06, 0.42), (0.0, -0.44, 0.68), MAT_GLASS_TOON, rot_deg=(-18, 0, 0), bevel=0.015)
    for sx in (-1, 1):
        add_spline_tube(bm_body14, [
            (sx * 0.38, -0.38, 0.46), (sx * 0.36, -0.26, 0.92),
            (sx * 0.42,  0.66, 0.92), (sx * 0.44,  0.72, 0.46)
        ], 0.022, MAT_MATTE_CHARCOAL, samples_per_seg=3, sides=10)
        add_wheel_arch_fender(bm_body14, (sx * 0.58, 0.68, 0.27), 0.30, 0.24, 0.035, MAT_MILLOS_BLUE)
    # Curved Tuk-Tuk Canopy Roof + Festive Fringe Trim
    add_box(bm_body14, (0.88, 1.12, 0.09), (0.0, 0.18, 0.94), MAT_MILLOS_BLUE, bevel=0.03)
    add_box(bm_body14, (0.90, 1.14, 0.04), (0.0, 0.18, 0.89), MAT_CHIVA_FILETEADO, bevel=0.01)
    # Seat & Handlebars inside
    add_box(bm_body14, (0.72, 0.38, 0.14), (0.0, 0.18, 0.32), MAT_SEAT_DARK, bevel=0.03)
    add_box(bm_body14, (0.72, 0.12, 0.32), (0.0, 0.36, 0.50), MAT_SEAT_DARK, bevel=0.03)

    body14_mesh = finalize_toon_mesh("Body_14_Torito_Mototaxi", bm_body14, mat_lib, mat_out, 0.0085)
    wheel14_mesh = _build_standard_wheel("Wheel_14_Torito_Costeno", MAT_CHIVA_YELLOW, MAT_SANTAFE_RED, mat_lib, mat_out)

    # Front Prop 14: Coastal Chrome Bull-Bar with Marimonda Horn Accents
    bm_f14 = bmesh.new()
    add_spline_tube(bm_f14, [
        (-0.38, 0.18, 0.04), (-0.24, -0.04, 0.04), (0.24, -0.04, 0.04), (0.38, 0.18, 0.04)
    ], 0.024, MAT_CHROME, samples_per_seg=3, sides=12)
    front14_mesh = finalize_toon_mesh("PropFront_14_DefensaTorito", bm_f14, mat_lib, mat_out, 0.0065)

    # Rear Turbo 14: Giant Caribbean "Picó Champetero" Sound System Speakers blasting Sonic Nitro!
    bm_t14 = bmesh.new()
    add_box(bm_t14, (0.82, 0.28, 0.44), (0.0, -0.08, 0.10), MAT_MARIMONDA_MAG, bevel=0.025)
    add_box(bm_t14, (0.76, 0.04, 0.38), (0.0,  0.06, 0.10), MAT_CHIVA_YELLOW, bevel=0.015)
    for sx in (-1, 1):
        add_cyl(bm_t14, 0.15, 0.12, 0.08, (sx * 0.21, 0.08, 0.10), MAT_MATTE_CHARCOAL, segs=20, rot_deg=(90, 0, 0))
        add_torus(bm_t14, 0.145, 0.022, (sx * 0.21, 0.10, 0.10), MAT_MARIMONDA_GRN, maj_seg=20, min_seg=8, rot_deg=(90, 0, 0))
        add_sphere(bm_t14, 0.075, (sx * 0.21, 0.14, 0.10), MAT_NITRO_BLUE, segs=14, rings=10)
    turbo14_mesh = finalize_toon_mesh("PropTurbo_14_PicoChampetero", bm_t14, mat_lib, mat_out, 0.0065)

    # Topper 14: Coastal Megaphone Siren ("Perifoneo Costeño")
    bm_p14 = bmesh.new()
    add_cyl(bm_p14, 0.04, 0.11, 0.24, (0.0, 0.0, 0.32), MAT_PURE_WHITE, segs=16, rot_deg=(90, 0, 0))
    add_torus(bm_p14, 0.108, 0.016, (0.0, -0.12, 0.32), MAT_SANTAFE_RED, maj_seg=16, min_seg=8, rot_deg=(90, 0, 0))
    topper14_mesh = finalize_toon_mesh("PropTopper_14_MegafonoPico", bm_p14, mat_lib, mat_out, 0.0055)

    _add_podium_disc("Podium_14_Torito_Mototaxi", (0.0, 6.8, 0.0), 1.55, mat_lib, mat_out, coll, rim_mat=MAT_CHIVA_YELLOW)
    created_roots.append(_attach_standard_kart_hierarchy(
        "Moto_14_Torito_Mototaxi", 14, "El Torito Mototaxi Costeño",
        (0.0, 6.8, 0.08), -24.0, body14_mesh, wheel14_mesh, front14_mesh, turbo14_mesh, topper14_mesh, coll,
        wheel_layout="TRICYCLE_3W"
    ))

    # --------------------------------------------------------------------------
    # KART 15: CARRITO DE HELADOS COLOMBIANO ("BonIce / CremHelado Express")
    # --------------------------------------------------------------------------
    bm_body15 = bmesh.new()
    add_pro_kart_chassis_and_cockpit(bm_body15, seat_mat=MAT_ICE_CREAM_PINK, frame_mat=MAT_SILLETA_BLUE,
                                     spring_mat=MAT_PURE_WHITE, show_rear_engine=False)
    # Freezer Cooler Box Nose & Side Pods in Snow White, Ice Blue & Strawberry Pink
    add_box(bm_body15, (0.68, 0.86, 0.28), (0.0, -0.58, 0.32), MAT_PURE_WHITE, taper_front=0.82, bevel=0.035)
    add_box(bm_body15, (0.70, 0.88, 0.07), (0.0, -0.58, 0.46), MAT_SILLETA_BLUE, taper_front=0.82, bevel=0.02)
    # Twin Freezer Flip-Lids with Chrome Handles on the hood
    for sx in (-1, 1):
        add_box(bm_body15, (0.26, 0.56, 0.04), (sx * 0.16, -0.56, 0.49), MAT_PURE_WHITE, bevel=0.012)
        add_box(bm_body15, (0.12, 0.04, 0.03), (sx * 0.16, -0.56, 0.52), MAT_CHROME, bevel=0.008)
        # Side Ice-Cooler Pods & Chrome Ice-Cream Bell
        add_box(bm_body15, (0.18, 0.82, 0.24), (sx * 0.40, 0.08, 0.29), MAT_SILLETA_BLUE, bevel=0.025)
        add_box(bm_body15, (0.20, 0.84, 0.06), (sx * 0.40, 0.08, 0.36), MAT_ICE_CREAM_PINK, bevel=0.015)
        add_wheel_arch_fender(bm_body15, (sx * 0.56, -0.68, 0.25), 0.29, 0.23, 0.035, MAT_PURE_WHITE)
        add_wheel_arch_fender(bm_body15, (sx * 0.60,  0.68, 0.27), 0.31, 0.25, 0.035, MAT_ICE_CREAM_PINK)
    # Classic Chrome Street Bell ("Campanita de Heladero") on right side
    add_sphere(bm_body15, (0.07, 0.07, 0.08), (0.44, -0.18, 0.54), MAT_GOLD_BRASS, segs=16, rings=12)

    body15_mesh = finalize_toon_mesh("Body_15_Carrito_Helados", bm_body15, mat_lib, mat_out, 0.0085)
    wheel15_mesh = _build_standard_wheel("Wheel_15_Helado_Galleta", MAT_ICE_CREAM_PINK, MAT_PURE_WHITE, mat_lib, mat_out)

    # Front Prop 15: Giant Waffle Ice-Cream Cone Bumper
    bm_f15 = bmesh.new()
    for sx, scoop_mat in ((-1, MAT_ICE_CREAM_PINK), (1, MAT_CHIVA_YELLOW)):
        add_cyl(bm_f15, 0.02, 0.11, 0.34, (sx * 0.20, 0.0, 0.04), MAT_SPONGE_CAKE, segs=16, rot_deg=(0, sx * -75, 0))
        add_sphere(bm_f15, 0.12, (sx * 0.36, -0.02, 0.06), scoop_mat, segs=16, rings=12)
    front15_mesh = finalize_toon_mesh("PropFront_15_ConoHelado", bm_f15, mat_lib, mat_out, 0.0065)

    # Rear Turbo 15: Twin Giant Popsicle / BonIce Cryo-Boosters
    bm_t15 = bmesh.new()
    for sx, pop_mat in ((-1, MAT_COCA_RED), (1, MAT_MARIMONDA_CYN)):
        add_box(bm_t15, (0.18, 0.38, 0.12), (sx * 0.24, -0.04, 0.08), pop_mat, rot_deg=(-25, 0, 0), bevel=0.035)
        add_box(bm_t15, (0.05, 0.16, 0.025), (sx * 0.24, 0.18, -0.02), MAT_WOOD_PAISA, rot_deg=(-25, 0, 0), bevel=0.008)
        add_cyl(bm_t15, 0.06, 0.10, 0.24, (sx * 0.24, 0.28, -0.06), MAT_NITRO_BLUE, segs=14, rot_deg=(-65, 0, 0))
    turbo15_mesh = finalize_toon_mesh("PropTurbo_15_PaletasCryo", bm_t15, mat_lib, mat_out, 0.0065)

    # Topper 15: Iconic Colorful Street Vendor Parasol Umbrella ("Sombrilla Heladera")
    bm_p15 = bmesh.new()
    add_cyl(bm_p15, 0.018, 0.018, 0.42, (0.0, 0.0, 0.20), MAT_PURE_WHITE, segs=12)
    add_cyl(bm_p15, 0.36, 0.03, 0.14, (0.0, 0.0, 0.42), MAT_COCA_RED, segs=16)
    add_torus(bm_p15, 0.35, 0.020, (0.0, 0.0, 0.36), MAT_CHIVA_YELLOW, maj_seg=16, min_seg=8)
    topper15_mesh = finalize_toon_mesh("PropTopper_15_SombrillaHelado", bm_p15, mat_lib, mat_out, 0.0055)

    _add_podium_disc("Podium_15_Carrito_Helados", (3.8, 6.8, 0.0), 1.55, mat_lib, mat_out, coll, rim_mat=MAT_NITRO_BLUE)
    created_roots.append(_attach_standard_kart_hierarchy(
        "Kart_15_Carrito_Helados", 15, "El Carrito de Helados BonIce",
        (3.8, 6.8, 0.08), -24.0, body15_mesh, wheel15_mesh, front15_mesh, turbo15_mesh, topper15_mesh, coll
    ))

    return created_roots


# ==============================================================================
# 3. KIT DE PROPS Y ASSETS DE CULTURA COLOMBIANA PARA MAPAS
# ==============================================================================
def build_colombian_map_props_kit(mat_lib, mat_out):
    coll_name = "06_Props_Mapas_Colombia_Kit"
    _clear_collection(coll_name)
    coll = get_or_create_collection(coll_name)

    props = []
    row_y = 19.2

    # 1. Prop_Map_01_Tienda_Esquina_CocaCola (Corner Store Facade with Red Coca-Cola Awning & Bakery Case)
    bm1 = bmesh.new()
    add_box(bm1, (3.6, 2.4, 2.8), (0, 0, 1.4), MAT_SILLETA_CREAM, bevel=0.04)
    add_box(bm1, (3.68, 2.48, 0.65), (0, 0, 0.33), MAT_SANTAFE_RED, bevel=0.03)  # Traditional red zócalo base
    # Sloped Red & White Coca-Cola Store Awning (Toldo)
    add_box(bm1, (3.8, 1.1, 0.14), (0, -1.55, 2.15), MAT_COCA_RED, rot_deg=(22, 0, 0), bevel=0.025)
    add_box(bm1, (3.82, 0.12, 0.16), (0, -2.02, 1.92), MAT_PURE_WHITE, bevel=0.015)
    # Rooftop Red Soda Signboard
    add_box(bm1, (2.8, 0.18, 0.65), (0, -1.05, 3.12), MAT_COCA_RED, bevel=0.025)
    add_box(bm1, (2.4, 0.22, 0.16), (0, -1.07, 3.12), MAT_PURE_WHITE, bevel=0.015)
    # Glass Bakery Display Counter ("Vitrina de Panadería") & Doorway
    add_box(bm1, (1.4, 0.55, 0.95), (-0.85, -1.35, 0.48), MAT_WOOD_PAISA, bevel=0.02)
    add_box(bm1, (1.32, 0.48, 0.45), (-0.85, -1.35, 1.15), MAT_GLASS_TOON, bevel=0.015)
    add_box(bm1, (1.1, 0.12, 1.95), (0.85, -1.20, 0.98), MAT_MATTE_CHARCOAL, bevel=0.02)
    props.append(_spawn_toon_obj("Prop_Map_01_Tienda_Esquina_CocaCola", bm1, mat_lib, mat_out, coll, loc=(-10.5, row_y, 0.0), outline=0.012))

    # 2. Prop_Map_02_Canastas_Gaseosa_Stack (Stacked Red Soda Bottle Crates)
    bm2 = bmesh.new()
    for stack_i, (cx, cy, cz, rz) in enumerate([
        (0.0, 0.0, 0.18, 0.0),
        (0.02, 0.0, 0.54, 8.0),
        (0.68, 0.08, 0.18, -14.0),
    ]):
        add_box(bm2, (0.62, 0.44, 0.34), (cx, cy, cz), MAT_COCA_RED, rot_deg=(0, 0, rz), bevel=0.02)
        add_box(bm2, (0.54, 0.46, 0.10), (cx, cy, cz), MAT_PURE_WHITE, rot_deg=(0, 0, rz), bevel=0.01)
        for bx in (-0.18, 0.0, 0.18):
            for by in (-0.10, 0.10):
                _add_cola_bottle(bm2, (cx + bx, cy + by, cz + 0.08), scale=0.52)
    props.append(_spawn_toon_obj("Prop_Map_02_Canastas_Gaseosa_Stack", bm2, mat_lib, mat_out, coll, loc=(-6.5, row_y, 0.0), outline=0.008))

    # 3. Prop_Map_03_Mesa_Sillas_Tienda (Classic Red Plastic Table + 4 White Plastic Chairs + Bottles)
    bm3 = bmesh.new()
    add_box(bm3, (0.95, 0.95, 0.07), (0, 0, 0.74), MAT_COCA_RED, bevel=0.02)
    add_box(bm3, (0.55, 0.55, 0.08), (0, 0, 0.745), MAT_PURE_WHITE, bevel=0.01)
    for lx in (-0.40, 0.40):
        for ly in (-0.40, 0.40):
            add_cyl(bm3, 0.03, 0.025, 0.74, (lx, ly, 0.37), MAT_COCA_RED, segs=10)
    _add_cola_bottle(bm3, (-0.15, -0.10, 0.77), scale=0.55)
    _add_cola_bottle(bm3, ( 0.18,  0.12, 0.77), scale=0.55)
    # 4 White Plastic Rimax-style Chairs around the table
    for ch_ang, ch_pos in ((0, (0, -0.82)), (180, (0, 0.82)), (90, (0.82, 0)), (-90, (-0.82, 0))):
        add_box(bm3, (0.46, 0.44, 0.05), (ch_pos[0], ch_pos[1], 0.44), MAT_PURE_WHITE, rot_deg=(0, 0, ch_ang), bevel=0.015)
        add_box(bm3, (0.46, 0.05, 0.44), (ch_pos[0] * 1.18, ch_pos[1] * 1.18, 0.66), MAT_PURE_WHITE, rot_deg=(0, 0, ch_ang), bevel=0.015)
        add_cyl(bm3, 0.20, 0.22, 0.44, (ch_pos[0], ch_pos[1], 0.22), MAT_PURE_WHITE, segs=12)
    props.append(_spawn_toon_obj("Prop_Map_03_Mesa_Sillas_Tienda", bm3, mat_lib, mat_out, coll, loc=(-3.5, row_y, 0.0), outline=0.008))

    # 4. Prop_Map_04_Carrito_Empanadas_Callejero (Street Empanada & Arepa Cart with Parasol)
    bm4 = bmesh.new()
    add_box(bm4, (1.35, 0.82, 0.86), (0, 0, 0.56), MAT_CHROME, bevel=0.025)
    add_box(bm4, (1.38, 0.85, 0.28), (0, 0, 0.36), MAT_CHIVA_YELLOW, bevel=0.02)
    # Glass Hot Box filled with Golden Crispy Empanadas
    add_box(bm4, (0.78, 0.68, 0.52), (-0.22, 0, 1.24), MAT_GLASS_TOON, bevel=0.015)
    for ex in (-0.42, -0.22, -0.02):
        for ey in (-0.16, 0.16):
            add_sphere(bm4, (0.09, 0.06, 0.05), (ex, ey, 1.06), MAT_EMPANADA_CRUST, segs=12, rings=8)
    # Wheels + Street Umbrella
    for sy in (-0.44, 0.44):
        add_cyl(bm4, 0.22, 0.22, 0.08, (0.0, sy, 0.22), MAT_TIRE_RUBBER, segs=18, rot_deg=(90, 0, 0))
    add_cyl(bm4, 0.03, 0.03, 1.45, (0.35, 0.0, 1.65), MAT_CHROME, segs=12)
    add_cyl(bm4, 1.15, 0.08, 0.38, (0.35, 0.0, 2.42), MAT_SANTAFE_RED, segs=16)
    add_torus(bm4, 1.12, 0.035, (0.35, 0.0, 2.25), MAT_CHIVA_YELLOW, maj_seg=16, min_seg=8)
    props.append(_spawn_toon_obj("Prop_Map_04_Carrito_Empanadas_Callejero", bm4, mat_lib, mat_out, coll, loc=(0.0, row_y, 0.0), outline=0.009))

    # 5. Prop_Map_05_Arco_Pits_Escuderia (Colombian Pit Stop / Finish Line Arch)
    bm5 = bmesh.new()
    for sx in (-1, 1):
        add_cyl(bm5, 0.24, 0.22, 3.6, (sx * 2.4, 0.0, 1.8), MAT_WOOD_PAISA, segs=16)
        add_box(bm5, (0.65, 0.65, 0.35), (sx * 2.4, 0.0, 0.18), MAT_SANTAFE_RED, bevel=0.025)
    # Crossbar Banner with Colombian Tricolor & Traffic Lights
    add_box(bm5, (5.4, 0.45, 0.72), (0.0, 0.0, 3.45), MAT_MATTE_CHARCOAL, bevel=0.03)
    add_box(bm5, (4.8, 0.50, 0.24), (0.0, 0.0, 3.62), MAT_CHIVA_YELLOW, bevel=0.015)
    add_box(bm5, (4.8, 0.50, 0.14), (0.0, 0.0, 3.42), MAT_MILLOS_BLUE, bevel=0.015)
    add_box(bm5, (4.8, 0.50, 0.14), (0.0, 0.0, 3.26), MAT_SANTAFE_RED, bevel=0.015)
    for lx, lmat in ((-0.8, MAT_TAILLIGHT), (0.0, MAT_LED_AMBER), (0.8, MAT_REPAIR_GREEN)):
        add_sphere(bm5, 0.14, (lx, -0.26, 2.98), lmat, segs=14, rings=10)
    props.append(_spawn_toon_obj("Prop_Map_05_Arco_Pits_Escuderia", bm5, mat_lib, mat_out, coll, loc=(4.2, row_y, 0.0), outline=0.012))

    # 6. Prop_Map_06_Burbuja_Botiquin_Llantas (Road Spawn Bubble Tire-Repair Pickup requested in ajustes.md!)
    bm6 = bmesh.new()
    # Floating Outer Translucent Energy Bubble Ring & Core
    add_sphere(bm6, 0.62, (0.0, 0.0, 0.75), MAT_BUBBLE_CYAN, segs=24, rings=18)
    add_torus(bm6, 0.66, 0.035, (0.0, 0.0, 0.75), MAT_REPAIR_GREEN, maj_seg=28, min_seg=10, rot_deg=(22, 15, 0))
    # Repair Tire + Glowing Green Health Cross inside the bubble
    add_torus(bm6, 0.26, 0.09, (0.0, 0.0, 0.75), MAT_TIRE_RUBBER, maj_seg=22, min_seg=10, rot_deg=(90, 0, 0))
    add_box(bm6, (0.34, 0.12, 0.11), (0.0, -0.22, 0.75), MAT_REPAIR_GREEN, bevel=0.015)
    add_box(bm6, (0.11, 0.12, 0.34), (0.0, -0.22, 0.75), MAT_REPAIR_GREEN, bevel=0.015)
    props.append(_spawn_toon_obj("Prop_Map_06_Burbuja_Botiquin_Llantas", bm6, mat_lib, mat_out, coll, loc=(8.2, row_y, 0.0), outline=0.008))

    # 7. Prop_Map_07_Cancha_Tejo_Explosiva (Traditional Colombian Clay Tejo Box with Gunpowder Mechas)
    bm7 = bmesh.new()
    add_box(bm7, (1.25, 1.55, 0.36), (0.0, 0.0, 0.32), MAT_WOOD_PAISA, rot_deg=(28, 0, 0), bevel=0.025)
    add_box(bm7, (1.08, 1.38, 0.18), (0.0, -0.04, 0.42), MAT_CLAY_TEJO, rot_deg=(28, 0, 0), bevel=0.02)
    add_torus(bm7, 0.18, 0.024, (0.0, -0.05, 0.52), MAT_CHROME, maj_seg=20, min_seg=8, rot_deg=(28, 0, 0))
    for k in range(4):
        ang = math.radians(k * 90.0 + 45.0)
        add_faceted_gem(bm7, (0.06, 0.06, 0.03), (math.cos(ang) * 0.18, -0.05 + math.sin(ang) * 0.16, 0.54),
                        MAT_SANTAFE_RED if k % 2 == 0 else MAT_PURE_WHITE, sides=4, rot_deg=(28, 0, 0))
    add_sphere(bm7, 0.09, (0.12, -0.14, 0.58), MAT_NITRO_FIRE, segs=12, rings=8)
    props.append(_spawn_toon_obj("Prop_Map_07_Cancha_Tejo_Explosiva", bm7, mat_lib, mat_out, coll, loc=(10.5, row_y, 0.0), outline=0.009))

    # 8. Prop_Map_08_Palma_Cera_Cafetera (Tall Quindío Wax Palm + Mossy Rocks & Coffee Sack)
    bm8 = bmesh.new()
    add_sphere(bm8, (0.85, 0.75, 0.45), (0.0, 0.0, 0.22), MAT_YIPAO_GREEN, segs=14, rings=10)
    add_sphere(bm8, (0.35, 0.28, 0.26), (0.55, -0.35, 0.24), MAT_BURLAP_CAFE, segs=12, rings=8)
    add_spline_tube(bm8, [
        (0.0, 0.0, 0.20), (0.12, -0.08, 1.80), (-0.08, 0.10, 3.60), (0.0, 0.0, 5.20)
    ], [0.22, 0.17, 0.14, 0.11], MAT_SILLETA_CREAM, samples_per_seg=4, sides=12)
    for k in range(7):
        ang = math.radians(k * (360.0 / 7.0))
        dx, dy = math.cos(ang), math.sin(ang)
        add_spline_tube(bm8, [
            (0.0, 0.0, 5.15),
            (dx * 0.85, dy * 0.85, 5.45),
            (dx * 1.55, dy * 1.55, 4.95),
        ], [0.08, 0.14, 0.03], MAT_PLANTAIN_GREEN, samples_per_seg=3, sides=8, scale_profile=(2.2, 0.35))
    props.append(_spawn_toon_obj("Prop_Map_08_Palma_Cera_Cafetera", bm8, mat_lib, mat_out, coll, loc=(13.2, row_y, 0.0), outline=0.010))

    return props


def export_expansion_assets(mat_lib):
    """Exports the new Podium/Medals, Karts/Motos, and Map Props to FBX for Unity."""
    project_dir = "/Users/luiispineda/Kart Wars"
    out_dirs = {
        "podium": f"{project_dir}/Assets/Resources/Podium_Cinematics",
        "vehicles": f"{project_dir}/Assets/Resources/Vehicles/Colombia_Wave2",
        "props": f"{project_dir}/Assets/Resources/Props_Colombia",
        "blender_exp": f"{project_dir}/Blender/Exports/Colombia_Expansion_Wave2",
    }
    for d in out_dirs.values():
        os.makedirs(d, exist_ok=True)

    set_cel_materials_export_pbr_mode(mat_lib, use_pbr=True)
    try:
        def _export_obj_tree(root_obj, filepath):
            orig_loc = root_obj.location.copy()
            orig_rot = root_obj.rotation_euler.copy()
            root_obj.location = (0, 0, 0)
            root_obj.rotation_euler = (0, 0, 0)
            bpy.context.view_layer.update()

            bpy.ops.object.select_all(action='DESELECT')
            def _sel(o):
                o.select_set(True)
                for c in o.children:
                    _sel(c)
            _sel(root_obj)
            bpy.context.view_layer.objects.active = root_obj
            bpy.ops.export_scene.fbx(
                filepath=filepath,
                use_selection=True,
                object_types={'EMPTY', 'MESH'},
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
            root_obj.location = orig_loc
            root_obj.rotation_euler = orig_rot
            bpy.context.view_layer.update()

        # Export Podium + Medals + Trophy
        podium_col = bpy.data.collections.get("04_Podium_And_Medals_Cinematic")
        if podium_col:
            for obj in podium_col.objects:
                if obj.type == 'MESH':
                    _export_obj_tree(obj, f"{out_dirs['podium']}/{obj.name}.fbx")
                    _export_obj_tree(obj, f"{out_dirs['blender_exp']}/{obj.name}.fbx")

        # Export New Karts & Motos
        wave2_col = bpy.data.collections.get("05_Karts_And_Motos_Colombia_Wave2")
        if wave2_col:
            for obj in wave2_col.objects:
                if obj.parent is None and obj.type == 'EMPTY':
                    _export_obj_tree(obj, f"{out_dirs['vehicles']}/{obj.name}.fbx")
                    _export_obj_tree(obj, f"{out_dirs['blender_exp']}/{obj.name}.fbx")

        # Export Map Props
        props_col = bpy.data.collections.get("06_Props_Mapas_Colombia_Kit")
        if props_col:
            for obj in props_col.objects:
                if obj.type == 'MESH':
                    _export_obj_tree(obj, f"{out_dirs['props']}/{obj.name}.fbx")
                    _export_obj_tree(obj, f"{out_dirs['blender_exp']}/{obj.name}.fbx")
    finally:
        set_cel_materials_export_pbr_mode(mat_lib, use_pbr=False)


def build_all(export_fbx=True):
    floor = bpy.data.objects.get("Garage_Showroom_Floor")
    if floor:
        floor.scale = (1.3, 1.5, 1.0)
        floor.location = (0.0, 5.0, 0.0)
    mat_lib, mat_out = get_expansion_material_library()
    podium_objs = build_podium_and_medals(mat_lib, mat_out)
    vehicle_objs = build_colombian_karts_and_motos(mat_lib, mat_out)
    prop_objs = build_colombian_map_props_kit(mat_lib, mat_out)
    if export_fbx:
        export_expansion_assets(mat_lib)
    bpy.ops.wm.save_mainfile()
    return {
        "podium_and_medals": [o.name for o in podium_objs],
        "vehicles_wave2": [o.name for o in vehicle_objs],
        "map_props": [o.name for o in prop_objs],
    }
