"""
Blender Node-Based Procedural Cel-Shading Material Library for Kart Wars Colombia.
Builds ~42 organized Blender Shader-Node Cel Materials (Stepped Diffuse + Cartoon Specular
+ Fresnel Rim + Procedural Surface Patterns & Bump + Principled BSDF Export Fallback)
plus M_Kart_Toon_Outline for inverted-hull black ink borders.
"""
import bpy

# Named Material IDs used across all 10 Karts, 10 Wheel Sets & 30 Modular Props
MAT_MILLOS_BLUE     = 0
MAT_SANTAFE_RED     = 1
MAT_YIPAO_GREEN     = 2
MAT_CHIVA_YELLOW    = 3
MAT_MARIMONDA_MAG   = 4
MAT_MARIMONDA_GRN   = 5
MAT_MARIMONDA_CYN   = 6
MAT_WRAPPER_ORANGE  = 7
MAT_TRANSMI_RED     = 8
MAT_TRANSMI_YELLOW  = 9
MAT_SILLETA_BLUE    = 10
MAT_SILLETA_CREAM   = 11
MAT_PURE_WHITE      = 12
MAT_MATTE_CHARCOAL  = 13

MAT_CHROME          = 14
MAT_GOLD_BRASS      = 15
MAT_MUISCA_GOLD     = 16
MAT_COPPER_GRECA    = 17

MAT_TIRE_RUBBER     = 18
MAT_WHITEWALL       = 19
MAT_SEAT_DARK       = 20
MAT_SADDLE_TAN      = 21
MAT_WOOD_PAISA      = 22
MAT_BURLAP_CAFE     = 23
MAT_VUELTIAO_WEAVE  = 24
MAT_CHIVA_FILETEADO = 25
MAT_MILLOS_CHECK    = 26
MAT_HAZARD_STRIPE   = 27
MAT_CHOCO_GLAZE     = 28
MAT_SPONGE_CAKE     = 29
MAT_EMPANADA_CRUST  = 30
MAT_CAPYBARA_FUR    = 31
MAT_CAPYBARA_SNOUT  = 32
MAT_ORCHID_PURPLE   = 33
MAT_HUMMINGBIRD     = 34
MAT_PLANTAIN_GREEN  = 35

MAT_GLASS_TOON      = 36
MAT_PINK_SODA       = 37
MAT_EMERALD_GLOW    = 38
MAT_NITRO_BLUE      = 39
MAT_NITRO_FIRE      = 40
MAT_HEADLIGHT       = 41
MAT_TAILLIGHT       = 42
MAT_LED_AMBER       = 43
MAT_SANTAFE_MANE    = 44


def _rgba(r, g, b, a=1.0):
    return (r, g, b, a)


def _shadow_tint(rgb, factor=0.52, cool_shift=0.06):
    """Stylized anime/cel-shading shadow color: rich saturation + slight cool hue shift."""
    r, g, b = rgb
    return (
        max(0.0, r * factor * 0.94),
        max(0.0, g * factor * 0.96),
        min(1.0, b * factor + cool_shift * 0.45),
        1.0,
    )


def _lit_tint(rgb, boost=1.08):
    r, g, b = rgb
    return (min(1.15, r * boost), min(1.15, g * boost), min(1.12, b * (boost * 0.98)), 1.0)


def _mix_rgb_node(nt, loc, blend_type='MIX', factor=1.0):
    n = nt.nodes.new("ShaderNodeMix")
    n.location = loc
    n.data_type = 'RGBA'
    n.blend_type = blend_type
    n.clamp_result = False
    n.inputs[0].default_value = factor
    return n


def _build_procedural_pattern(nt, pattern, base_rgb, sec_rgb=None, scale=12.0, bump_strength=0.18):
    """
    Creates left-hand procedural texture & bump nodes in Blender's Shader Editor.
    Returns (color_socket, normal_socket_or_None).
    """
    tc = nt.nodes.new("ShaderNodeTexCoord")
    tc.location = (-1320, 120)
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.location = (-1120, 120)
    mp.inputs["Scale"].default_value = (scale, scale, scale)
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])

    col_out = None
    height_out = None

    if pattern == "CAR_PAINT":
        # Pure crisp automotive color without high-frequency bump noise so cel specular stays razor-clean
        rgb = nt.nodes.new("ShaderNodeRGB")
        rgb.location = (-880, 180)
        rgb.outputs[0].default_value = _rgba(*base_rgb)
        col_out = rgb.outputs[0]
        height_out = None
        bump_strength = 0.0

    elif pattern == "METAL_BRUSHED":
        wv = nt.nodes.new("ShaderNodeTexWave")
        wv.location = (-880, -60)
        wv.wave_type = 'BANDS'
        wv.bands_direction = 'Y'
        wv.inputs["Scale"].default_value = 18.0
        wv.inputs["Distortion"].default_value = 1.5
        nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])
        rgb = nt.nodes.new("ShaderNodeRGB")
        rgb.location = (-880, 180)
        rgb.outputs[0].default_value = _rgba(*base_rgb)
        col_out = rgb.outputs[0]
        height_out = wv.outputs["Factor"]
        bump_strength = 0.05

    elif pattern == "MUISCA_GOLD":
        # Pre-Columbian hammered gold filigree scroll relief (Voronoi F1 + Wave spirals)
        vor = nt.nodes.new("ShaderNodeTexVoronoi")
        vor.location = (-900, 160)
        vor.feature = 'DISTANCE_TO_EDGE'
        vor.inputs["Scale"].default_value = 2.2
        nt.links.new(mp.outputs["Vector"], vor.inputs["Vector"])

        wv = nt.nodes.new("ShaderNodeTexWave")
        wv.location = (-900, -100)
        wv.wave_type = 'RINGS'
        wv.inputs["Scale"].default_value = 1.6
        wv.inputs["Distortion"].default_value = 0.9
        nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])

        mx_h = nt.nodes.new("ShaderNodeMath")
        mx_h.location = (-690, 40)
        mx_h.operation = 'MULTIPLY_ADD'
        mx_h.inputs[1].default_value = 0.35
        nt.links.new(vor.outputs["Distance"], mx_h.inputs[0])
        nt.links.new(wv.outputs["Factor"], mx_h.inputs[2])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-680, 260)
        cr.color_ramp.interpolation = 'CONSTANT'
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*(c * 0.78 for c in base_rgb))
        cr.color_ramp.elements[1].position = 0.10
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        e2 = cr.color_ramp.elements.new(0.82)
        e2.color = _rgba(*(min(1.0, c * 1.10) for c in base_rgb))
        nt.links.new(mx_h.outputs["Value"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = mx_h.outputs["Value"]
        bump_strength = 0.16

    elif pattern == "TIRE_RUBBER":
        # Procedural hexagonal/block tire tread + matte rubber grain
        vor = nt.nodes.new("ShaderNodeTexVoronoi")
        vor.location = (-880, 120)
        vor.feature = 'DISTANCE_TO_EDGE'
        vor.inputs["Scale"].default_value = 7.5
        vor.inputs["Randomness"].default_value = 0.25
        nt.links.new(mp.outputs["Vector"], vor.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 220)
        cr.color_ramp.interpolation = 'CONSTANT'
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*(c * 0.65 for c in base_rgb))
        cr.color_ramp.elements[1].position = 0.14
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        nt.links.new(vor.outputs["Distance"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = vor.outputs["Distance"]
        bump_strength = 0.22

    elif pattern == "WOOD":
        wv = nt.nodes.new("ShaderNodeTexWave")
        wv.location = (-880, 120)
        wv.wave_type = 'BANDS'
        wv.bands_direction = 'Y'
        wv.inputs["Scale"].default_value = 4.2
        wv.inputs["Distortion"].default_value = 4.8
        wv.inputs["Detail"].default_value = 3.0
        nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 220)
        cr.color_ramp.interpolation = 'CONSTANT'
        s_rgb = sec_rgb or tuple(c * 0.72 for c in base_rgb)
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*s_rgb)
        cr.color_ramp.elements[1].position = 0.36
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        nt.links.new(wv.outputs["Factor"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = wv.outputs["Factor"]
        bump_strength = 0.16

    elif pattern == "BURLAP":
        w1 = nt.nodes.new("ShaderNodeTexWave")
        w1.location = (-900, 180)
        w1.bands_direction = 'X'
        w1.inputs["Scale"].default_value = 16.0
        w1.inputs["Distortion"].default_value = 1.2
        nt.links.new(mp.outputs["Vector"], w1.inputs["Vector"])

        w2 = nt.nodes.new("ShaderNodeTexWave")
        w2.location = (-900, -60)
        w2.bands_direction = 'Y'
        w2.inputs["Scale"].default_value = 16.0
        w2.inputs["Distortion"].default_value = 1.2
        nt.links.new(mp.outputs["Vector"], w2.inputs["Vector"])

        add_m = nt.nodes.new("ShaderNodeMath")
        add_m.location = (-700, 60)
        add_m.operation = 'MAXIMUM'
        nt.links.new(w1.outputs["Factor"], add_m.inputs[0])
        nt.links.new(w2.outputs["Factor"], add_m.inputs[1])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 250)
        cr.color_ramp.interpolation = 'CONSTANT'
        s_rgb = sec_rgb or tuple(c * 0.76 for c in base_rgb)
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*s_rgb)
        cr.color_ramp.elements[1].position = 0.45
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        nt.links.new(add_m.outputs["Value"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = add_m.outputs["Value"]
        bump_strength = 0.24

    elif pattern == "VUELTIAO":
        # Authentic braided black & cream Sombrero Vueltiao chevron weave
        wv = nt.nodes.new("ShaderNodeTexWave")
        wv.location = (-880, 140)
        wv.bands_direction = 'DIAGONAL'
        wv.wave_profile = 'SAW'
        wv.inputs["Scale"].default_value = 9.5
        wv.inputs["Distortion"].default_value = 0.8
        nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 230)
        cr.color_ramp.interpolation = 'CONSTANT'
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(0.08, 0.07, 0.07)
        cr.color_ramp.elements[1].position = 0.48
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        nt.links.new(wv.outputs["Factor"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = wv.outputs["Factor"]
        bump_strength = 0.20

    elif pattern == "CHIVA_ART":
        # Folkloric Colombian tricolor & emerald geometric horizontal/chevron bands
        wv = nt.nodes.new("ShaderNodeTexWave")
        wv.location = (-880, 140)
        wv.bands_direction = 'Z'
        wv.inputs["Scale"].default_value = 3.2
        wv.inputs["Distortion"].default_value = 0.9
        nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 230)
        cr.color_ramp.interpolation = 'CONSTANT'
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(0.84, 0.12, 0.14)   # Red
        cr.color_ramp.elements[1].position = 0.26
        cr.color_ramp.elements[1].color = _rgba(0.96, 0.74, 0.08)   # Yellow
        e2 = cr.color_ramp.elements.new(0.54)
        e2.color = _rgba(0.06, 0.30, 0.78)                          # Blue
        e3 = cr.color_ramp.elements.new(0.78)
        e3.color = _rgba(0.08, 0.68, 0.36)                          # Emerald
        nt.links.new(wv.outputs["Factor"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = wv.outputs["Factor"]
        bump_strength = 0.10

    elif pattern == "CHECKER":
        chk = nt.nodes.new("ShaderNodeTexChecker")
        chk.location = (-860, 160)
        chk.inputs["Color1"].default_value = _rgba(*base_rgb)
        chk.inputs["Color2"].default_value = _rgba(*(sec_rgb or (0.95, 0.96, 0.99)))
        chk.inputs["Scale"].default_value = 3.2
        nt.links.new(mp.outputs["Vector"], chk.inputs["Vector"])
        col_out = chk.outputs["Color"]
        height_out = chk.outputs["Factor"]
        bump_strength = 0.06

    elif pattern == "HAZARD":
        wv = nt.nodes.new("ShaderNodeTexWave")
        wv.location = (-880, 140)
        wv.bands_direction = 'DIAGONAL'
        wv.inputs["Scale"].default_value = 4.5
        nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 230)
        cr.color_ramp.interpolation = 'CONSTANT'
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(0.08, 0.08, 0.09)
        cr.color_ramp.elements[1].position = 0.50
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        nt.links.new(wv.outputs["Factor"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = wv.outputs["Factor"]
        bump_strength = 0.06

    elif pattern in ("CAKE_CRUMB", "EMPANADA", "SODA_FIZZ"):
        vor = nt.nodes.new("ShaderNodeTexVoronoi")
        vor.location = (-880, 140)
        vor.inputs["Scale"].default_value = 14.0 if pattern != "EMPANADA" else 9.0
        nt.links.new(mp.outputs["Vector"], vor.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 230)
        cr.color_ramp.interpolation = 'CONSTANT'
        s_rgb = sec_rgb or tuple(min(1.0, c * (1.22 if pattern == "SODA_FIZZ" else 0.80)) for c in base_rgb)
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*s_rgb)
        cr.color_ramp.elements[1].position = 0.28
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        nt.links.new(vor.outputs["Distance"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = vor.outputs["Distance"]
        bump_strength = 0.22 if pattern != "SODA_FIZZ" else 0.08

    elif pattern in ("FUR", "LEATHER"):
        if pattern == "FUR":
            mp.inputs["Scale"].default_value = (scale * 0.6, scale * 2.4, scale * 1.2)
        ns = nt.nodes.new("ShaderNodeTexNoise")
        ns.location = (-880, 140)
        ns.inputs["Scale"].default_value = 7.5
        ns.inputs["Detail"].default_value = 2.5
        nt.links.new(mp.outputs["Vector"], ns.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 230)
        cr.color_ramp.interpolation = 'CONSTANT'
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*(c * 0.88 for c in base_rgb))
        cr.color_ramp.elements[1].position = 0.44
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        nt.links.new(ns.outputs["Factor"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = ns.outputs["Factor"]
        bump_strength = 0.08 if pattern == "FUR" else 0.05

    elif pattern == "GRASS_PAINTERLY":
        # Bold hand-painted Ghibli/Cairn lush grass clusters (deep emerald + mid clover + sunlit lime)
        ns = nt.nodes.new("ShaderNodeTexNoise")
        ns.location = (-900, 180)
        ns.inputs["Scale"].default_value = 3.4
        ns.inputs["Detail"].default_value = 2.2
        ns.inputs["Distortion"].default_value = 0.6
        nt.links.new(mp.outputs["Vector"], ns.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 220)
        cr.color_ramp.interpolation = 'CONSTANT'
        dark_g = tuple(max(0.0, c * 0.72) for c in base_rgb)
        hi_g = sec_rgb or (min(1.0, base_rgb[0] * 1.26 + 0.06), min(1.0, base_rgb[1] * 1.18 + 0.04), max(0.0, base_rgb[2] * 0.85))
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*dark_g)
        cr.color_ramp.elements[1].position = 0.36
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        e2 = cr.color_ramp.elements.new(0.68)
        e2.color = _rgba(*hi_g)
        nt.links.new(ns.outputs["Factor"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = None
        bump_strength = 0.0

    elif pattern == "WATER_TOON":
        # Stylized tropical turquoise water with crisp stepped Voronoi caustics & foam highlights
        vor = nt.nodes.new("ShaderNodeTexVoronoi")
        vor.location = (-900, 180)
        vor.feature = 'DISTANCE_TO_EDGE'
        vor.inputs["Scale"].default_value = 2.6
        vor.inputs["Randomness"].default_value = 0.85
        nt.links.new(mp.outputs["Vector"], vor.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 230)
        cr.color_ramp.interpolation = 'CONSTANT'
        caustic_rgb = sec_rgb or (0.72, 0.97, 1.0)
        deep_rgb = tuple(c * 0.78 for c in base_rgb)
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*caustic_rgb)
        cr.color_ramp.elements[1].position = 0.09
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        e2 = cr.color_ramp.elements.new(0.55)
        e2.color = _rgba(*deep_rgb)
        nt.links.new(vor.outputs["Distance"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = None
        bump_strength = 0.0

    elif pattern == "LAVA_TOON":
        # Incandescent volcanic magma veins under cracked dark basalt plates
        vor = nt.nodes.new("ShaderNodeTexVoronoi")
        vor.location = (-900, 180)
        vor.feature = 'DISTANCE_TO_EDGE'
        vor.inputs["Scale"].default_value = 2.2
        vor.inputs["Randomness"].default_value = 0.90
        nt.links.new(mp.outputs["Vector"], vor.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 230)
        cr.color_ramp.interpolation = 'CONSTANT'
        crust_rgb = sec_rgb or (0.13, 0.09, 0.09)
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(1.0, 0.93, 0.35)      # Blazing yellow-white magma core
        cr.color_ramp.elements[1].position = 0.11
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)            # Molten orange-red magma
        e2 = cr.color_ramp.elements.new(0.28)
        e2.color = _rgba(0.68, 0.12, 0.04)                            # Cooling ruby rim
        e3 = cr.color_ramp.elements.new(0.38)
        e3.color = _rgba(*crust_rgb)                                  # Dark volcanic basalt crust
        nt.links.new(vor.outputs["Distance"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = vor.outputs["Distance"]
        bump_strength = 0.14

    elif pattern == "GRANITE_SLAB":
        # Bold stylized Cairn granite strata without high-frequency static
        wv = nt.nodes.new("ShaderNodeTexWave")
        wv.location = (-900, 180)
        wv.wave_type = 'BANDS'
        wv.bands_direction = 'Z'
        wv.inputs["Scale"].default_value = 1.6
        wv.inputs["Distortion"].default_value = 3.2
        wv.inputs["Detail"].default_value = 1.5
        nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])

        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (-660, 230)
        cr.color_ramp.interpolation = 'CONSTANT'
        s_rgb = sec_rgb or tuple(min(1.0, c * 1.24) for c in base_rgb)
        d_rgb = tuple(c * 0.78 for c in base_rgb)
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*d_rgb)
        cr.color_ramp.elements[1].position = 0.34
        cr.color_ramp.elements[1].color = _rgba(*base_rgb)
        e2 = cr.color_ramp.elements.new(0.74)
        e2.color = _rgba(*s_rgb)
        nt.links.new(wv.outputs["Factor"], cr.inputs["Fac"])
        col_out = cr.outputs["Color"]
        height_out = None
        bump_strength = 0.0

    else:
        rgb = nt.nodes.new("ShaderNodeRGB")
        rgb.location = (-880, 180)
        rgb.outputs[0].default_value = _rgba(*base_rgb)
        col_out = rgb.outputs[0]

    nrm_out = None
    if height_out is not None and bump_strength > 0.0:
        bmp = nt.nodes.new("ShaderNodeBump")
        bmp.location = (-460, -140)
        bmp.inputs["Strength"].default_value = bump_strength
        bmp.inputs["Distance"].default_value = 0.02
        nt.links.new(height_out, bmp.inputs["Height"])
        nrm_out = bmp.outputs["Normal"]

    return col_out, nrm_out


def create_cel_node_material(
    name,
    base_rgb,
    pattern="CAR_PAINT",
    sec_rgb=None,
    scale=6.0,
    spec_roughness=0.14,
    spec_threshold=0.72,
    spec_strength=0.34,
    spec_tint=(1.0, 1.0, 1.0),
    rim_strength=0.18,
    metallic_export=0.0,
    roughness_export=0.35,
    emission_strength=0.0,
    plasma_colors=None,
    alpha_export=1.0,
):
    """
    Builds a complete, cleanly organized Blender Cel-Shading Material Node Graph:
      - 3-Band CONSTANT Stepped Cel Diffuse (Diffuse BSDF -> ShaderToRGB -> ColorRamp)
      - Crisp CONSTANT Cartoon Specular Band (Smooth Normal -> ShaderToRGB -> ColorRamp)
      - Stylized Sunlit Fresnel Rim Pop (LayerWeight Facing -> CONSTANT ColorRamp)
      - Optional Translucent Water/Ice Alpha Blending in EEVEE + Unity FBX Alpha
      - Parallel Principled BSDF node ready for clean .glb/.fbx export toggling!
    """
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    if alpha_export < 0.99 and hasattr(mat, "surface_render_method"):
        mat.surface_render_method = 'BLENDED'
    nt = mat.node_tree
    nt.nodes.clear()

    n_out = nt.nodes.new("ShaderNodeOutputMaterial")
    n_out.name = "Cel_Material_Output"
    n_out.location = (920, 140)

    # Parallel Principled BSDF for 1-click GLB/FBX Game Engine Export compatibility
    n_pbr = nt.nodes.new("ShaderNodeBsdfPrincipled")
    n_pbr.name = "Export_Principled_BSDF"
    n_pbr.location = (480, -320)
    n_pbr.inputs["Base Color"].default_value = _rgba(*base_rgb)
    n_pbr.inputs["Metallic"].default_value = metallic_export
    n_pbr.inputs["Roughness"].default_value = roughness_export
    if "Alpha" in n_pbr.inputs:
        n_pbr.inputs["Alpha"].default_value = alpha_export
    if emission_strength > 0.0:
        n_pbr.inputs["Emission Color"].default_value = _rgba(*base_rgb)
        n_pbr.inputs["Emission Strength"].default_value = emission_strength

    # Special Case: Pure Multi-Band Cartoon Plasma / Nitro Flame / Glowing Gem Core
    if plasma_colors is not None:
        lw = nt.nodes.new("ShaderNodeLayerWeight")
        lw.location = (-220, 180)
        lw.inputs["Blend"].default_value = 0.42
        cr = nt.nodes.new("ShaderNodeValToRGB")
        cr.location = (40, 180)
        cr.color_ramp.interpolation = 'CONSTANT'
        c_core, c_mid, c_edge = plasma_colors
        cr.color_ramp.elements[0].position = 0.0
        cr.color_ramp.elements[0].color = _rgba(*c_core)
        cr.color_ramp.elements[1].position = 0.34
        cr.color_ramp.elements[1].color = _rgba(*c_mid)
        e2 = cr.color_ramp.elements.new(0.68)
        e2.color = _rgba(*c_edge)
        nt.links.new(lw.outputs["Facing"], cr.inputs["Fac"])

        em = nt.nodes.new("ShaderNodeEmission")
        em.name = "Cel_Final_Shader"
        em.location = (520, 160)
        em.inputs["Strength"].default_value = max(1.8, emission_strength)
        nt.links.new(cr.outputs["Color"], em.inputs["Color"])
        nt.links.new(em.outputs["Emission"], n_out.inputs["Surface"])
        return mat

    # 1. Procedural Texture & Bump
    col_sock, nrm_sock = _build_procedural_pattern(nt, pattern, base_rgb, sec_rgb=sec_rgb, scale=scale)
    nt.links.new(col_sock, n_pbr.inputs["Base Color"])
    if nrm_sock is not None:
        nt.links.new(nrm_sock, n_pbr.inputs["Normal"])

    # 2. Stepped 3-Band Cel Diffuse (Diffuse BSDF -> ShaderToRGB -> RGBToBW -> CONSTANT ColorRamp)
    n_diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    n_diff.location = (-250, 80)
    n_diff.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    if nrm_sock is not None:
        nt.links.new(nrm_sock, n_diff.inputs["Normal"])

    s2r_d = nt.nodes.new("ShaderNodeShaderToRGB")
    s2r_d.location = (-70, 80)
    nt.links.new(n_diff.outputs["BSDF"], s2r_d.inputs["Shader"])

    bw_d = nt.nodes.new("ShaderNodeRGBToBW")
    bw_d.location = (90, 80)
    nt.links.new(s2r_d.outputs["Color"], bw_d.inputs["Color"])

    # 3-Step CONSTANT Cel Light Ramp (Deep Cool Shadow | Core Midtone | Sunlit Band)
    cr_cel = nt.nodes.new("ShaderNodeValToRGB")
    cr_cel.location = (-60, 340)
    cr_cel.color_ramp.interpolation = 'CONSTANT'
    cr_cel.color_ramp.elements[0].position = 0.0
    cr_cel.color_ramp.elements[0].color = _shadow_tint((1.0, 1.0, 1.0), factor=0.54, cool_shift=0.14)
    cr_cel.color_ramp.elements[1].position = 0.25
    cr_cel.color_ramp.elements[1].color = (0.94, 0.94, 0.96, 1.0)
    e_hi = cr_cel.color_ramp.elements.new(0.58)
    e_hi.color = (1.07, 1.06, 1.04, 1.0)
    nt.links.new(bw_d.outputs["Val"], cr_cel.inputs["Fac"])

    mix_cel = _mix_rgb_node(nt, (210, 280), blend_type='MULTIPLY', factor=1.0)
    nt.links.new(col_sock, mix_cel.inputs[6])
    nt.links.new(cr_cel.outputs["Color"], mix_cel.inputs[7])
    cur_col = mix_cel.outputs[2]

    # 3. Crisp Cartoon Specular Highlight Band (Clean smooth geometry normal -> zero blotchy noise!)
    if spec_strength > 0.01:
        n_gls = nt.nodes.new("ShaderNodeBsdfPrincipled")
        n_gls.location = (-250, -140)
        n_gls.inputs["Base Color"].default_value = (1.0, 1.0, 1.0, 1.0)
        n_gls.inputs["Metallic"].default_value = 1.0
        n_gls.inputs["Roughness"].default_value = min(0.24, spec_roughness)
        if "Anisotropic" in n_gls.inputs:
            n_gls.inputs["Anisotropic"].default_value = 0.0

        s2r_g = nt.nodes.new("ShaderNodeShaderToRGB")
        s2r_g.location = (-70, -140)
        nt.links.new(n_gls.outputs["BSDF"], s2r_g.inputs["Shader"])

        bw_g = nt.nodes.new("ShaderNodeRGBToBW")
        bw_g.location = (90, -140)
        nt.links.new(s2r_g.outputs["Color"], bw_g.inputs["Color"])

        cr_sp = nt.nodes.new("ShaderNodeValToRGB")
        cr_sp.location = (220, -140)
        cr_sp.color_ramp.interpolation = 'CONSTANT'
        cr_sp.color_ramp.elements[0].position = 0.0
        cr_sp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
        cr_sp.color_ramp.elements[1].position = max(0.56, spec_threshold)
        cr_sp.color_ramp.elements[1].color = _rgba(*(c * spec_strength for c in spec_tint))
        if metallic_export > 0.5 or pattern in ("MUISCA_GOLD", "GLASS", "WATER_TOON"):
            e_hot = cr_sp.color_ramp.elements.new(min(0.93, max(0.56, spec_threshold) + 0.18))
            e_hot.color = _rgba(*(min(1.0, c * (spec_strength * 1.55)) for c in spec_tint))
        nt.links.new(bw_g.outputs["Val"], cr_sp.inputs["Fac"])

        mix_sp = _mix_rgb_node(nt, (420, 220), blend_type='ADD', factor=1.0)
        mix_sp.clamp_result = True
        nt.links.new(cur_col, mix_sp.inputs[6])
        nt.links.new(cr_sp.outputs["Color"], mix_sp.inputs[7])
        cur_col = mix_sp.outputs[2]

    # 4. Sunlit Cartoon Rim-Light Silhouette Pop (LayerWeight Facing masked by Lit Diffuse)
    if rim_strength > 0.01:
        lw = nt.nodes.new("ShaderNodeLayerWeight")
        lw.location = (-60, -340)
        lw.inputs["Blend"].default_value = 0.22

        cr_rm = nt.nodes.new("ShaderNodeValToRGB")
        cr_rm.location = (120, -340)
        cr_rm.color_ramp.interpolation = 'CONSTANT'
        cr_rm.color_ramp.elements[0].position = 0.0
        cr_rm.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
        cr_rm.color_ramp.elements[1].position = 0.79
        cr_rm.color_ramp.elements[1].color = _rgba(*_lit_tint(base_rgb, boost=rim_strength * 1.8))
        nt.links.new(lw.outputs["Facing"], cr_rm.inputs["Fac"])

        # Mask rim by diffuse illumination so shadows stay deep and clean
        rim_mask = _mix_rgb_node(nt, (360, -100), blend_type='MULTIPLY', factor=1.0)
        nt.links.new(cr_rm.outputs["Color"], rim_mask.inputs[6])
        nt.links.new(s2r_d.outputs["Color"], rim_mask.inputs[7])

        mix_rm = _mix_rgb_node(nt, (540, 200), blend_type='ADD', factor=0.45)
        mix_rm.clamp_result = True
        nt.links.new(cur_col, mix_rm.inputs[6])
        nt.links.new(rim_mask.outputs[2], mix_rm.inputs[7])
        cur_col = mix_rm.outputs[2]

    n_em = nt.nodes.new("ShaderNodeEmission")
    n_em.location = (680, 180)
    n_em.inputs["Strength"].default_value = 1.0 + emission_strength
    nt.links.new(cur_col, n_em.inputs["Color"])

    if alpha_export < 0.99:
        n_tr = nt.nodes.new("ShaderNodeBsdfTransparent")
        n_tr.location = (680, 40)
        n_ms = nt.nodes.new("ShaderNodeMixShader")
        n_ms.name = "Cel_Final_Shader"
        n_ms.location = (800, 140)
        n_ms.inputs["Fac"].default_value = alpha_export
        nt.links.new(n_tr.outputs["BSDF"], n_ms.inputs[1])
        nt.links.new(n_em.outputs["Emission"], n_ms.inputs[2])
        nt.links.new(n_ms.outputs["Shader"], n_out.inputs["Surface"])
    else:
        n_em.name = "Cel_Final_Shader"
        nt.links.new(n_em.outputs["Emission"], n_out.inputs["Surface"])

    return mat


def build_kart_cel_material_library():
    """Creates all Cel-Shaded procedural materials + Toon Ink Outline material."""
    lib = {}

    # 1. Automotive Glossy Cel Paints
    lib[MAT_MILLOS_BLUE]    = create_cel_node_material("M_Cel_Paint_MillosBlue",    (0.05, 0.25, 0.74), "CAR_PAINT", spec_roughness=0.14, spec_threshold=0.64, spec_strength=0.42)
    lib[MAT_SANTAFE_RED]    = create_cel_node_material("M_Cel_Paint_SantaFeRed",    (0.84, 0.10, 0.13), "CAR_PAINT", spec_roughness=0.14, spec_threshold=0.64, spec_strength=0.42)
    lib[MAT_SANTAFE_MANE]   = create_cel_node_material("M_Cel_Paint_SantaFeMane",   (0.68, 0.11, 0.10), "CAR_PAINT", spec_roughness=0.22, spec_threshold=0.66, spec_strength=0.35, spec_tint=(1.0, 0.85, 0.35))
    lib[MAT_YIPAO_GREEN]    = create_cel_node_material("M_Cel_Paint_YipaoGreen",    (0.09, 0.48, 0.22), "CAR_PAINT", spec_roughness=0.16, spec_threshold=0.65, spec_strength=0.38)
    lib[MAT_CHIVA_YELLOW]   = create_cel_node_material("M_Cel_Paint_ChivaYellow",   (0.97, 0.73, 0.08), "CAR_PAINT", spec_roughness=0.15, spec_threshold=0.66, spec_strength=0.36)
    lib[MAT_MARIMONDA_MAG]  = create_cel_node_material("M_Cel_Paint_MarimondaMag",  (0.82, 0.13, 0.50), "CAR_PAINT", spec_roughness=0.15, spec_threshold=0.65, spec_strength=0.40)
    lib[MAT_MARIMONDA_GRN]  = create_cel_node_material("M_Cel_Paint_MarimondaGrn",  (0.08, 0.68, 0.36), "CAR_PAINT", spec_roughness=0.16, spec_threshold=0.66, spec_strength=0.36)
    lib[MAT_MARIMONDA_CYN]  = create_cel_node_material("M_Cel_Paint_MarimondaCyn",  (0.10, 0.72, 0.88), "CAR_PAINT", spec_roughness=0.15, spec_threshold=0.65, spec_strength=0.38)
    lib[MAT_WRAPPER_ORANGE] = create_cel_node_material("M_Cel_Paint_WrapperOrange", (0.95, 0.43, 0.08), "CAR_PAINT", spec_roughness=0.15, spec_threshold=0.65, spec_strength=0.40)
    lib[MAT_TRANSMI_RED]    = create_cel_node_material("M_Cel_Paint_TransMiRed",    (0.86, 0.11, 0.14), "CAR_PAINT", spec_roughness=0.14, spec_threshold=0.64, spec_strength=0.42)
    lib[MAT_TRANSMI_YELLOW] = create_cel_node_material("M_Cel_Paint_TransMiYellow", (0.98, 0.76, 0.08), "CAR_PAINT", spec_roughness=0.15, spec_threshold=0.66, spec_strength=0.36)
    lib[MAT_SILLETA_BLUE]   = create_cel_node_material("M_Cel_Paint_SilletaBlue",   (0.42, 0.75, 0.94), "CAR_PAINT", spec_roughness=0.14, spec_threshold=0.64, spec_strength=0.44)
    lib[MAT_SILLETA_CREAM]  = create_cel_node_material("M_Cel_Paint_SilletaCream",  (0.97, 0.91, 0.76), "CAR_PAINT", spec_roughness=0.16, spec_threshold=0.68, spec_strength=0.32)
    lib[MAT_PURE_WHITE]     = create_cel_node_material("M_Cel_Paint_PureWhite",     (0.95, 0.96, 0.98), "CAR_PAINT", spec_roughness=0.18, spec_threshold=0.72, spec_strength=0.25, rim_strength=0.10)
    lib[MAT_MATTE_CHARCOAL] = create_cel_node_material("M_Cel_Chassis_Charcoal",    (0.15, 0.17, 0.21), "LEATHER",   spec_roughness=0.42, spec_threshold=0.72, spec_strength=0.16, roughness_export=0.7)

    # 2. Comic / Anime Stepped Metals & Pre-Columbian Filigree Gold
    lib[MAT_CHROME]         = create_cel_node_material("M_Cel_Metal_Chrome",        (0.76, 0.80, 0.86), "METAL_BRUSHED", spec_roughness=0.20, spec_threshold=0.48, spec_strength=0.45, metallic_export=0.95, roughness_export=0.18)
    lib[MAT_GOLD_BRASS]     = create_cel_node_material("M_Cel_Metal_GoldBrass",     (0.94, 0.72, 0.18), "METAL_BRUSHED", spec_roughness=0.20, spec_threshold=0.48, spec_strength=0.44, spec_tint=(1.0, 0.95, 0.68), metallic_export=0.92, roughness_export=0.22)
    lib[MAT_MUISCA_GOLD]    = create_cel_node_material("M_Cel_Gold_MuiscaFiligree", (0.93, 0.71, 0.19), "MUISCA_GOLD",   scale=1.6, spec_roughness=0.22, spec_threshold=0.50, spec_strength=0.46, spec_tint=(1.0, 0.95, 0.65), metallic_export=0.95, roughness_export=0.25)
    lib[MAT_COPPER_GRECA]   = create_cel_node_material("M_Cel_Metal_CopperGreca",   (0.84, 0.44, 0.22), "METAL_BRUSHED", spec_roughness=0.20, spec_threshold=0.50, spec_strength=0.44, spec_tint=(1.0, 0.84, 0.68), metallic_export=0.92, roughness_export=0.22)

    # 3. Procedural Cultural Materials (Rubber, Wood, Burlap, Vueltiao, Fileteado, Chocoramo, Fur)
    lib[MAT_TIRE_RUBBER]     = create_cel_node_material("M_Cel_Tire_HexRubber",     (0.16, 0.17, 0.20), "TIRE_RUBBER", scale=3.2, spec_roughness=0.48, spec_threshold=0.72, spec_strength=0.14, rim_strength=0.18, roughness_export=0.82)
    lib[MAT_WHITEWALL]       = create_cel_node_material("M_Cel_Tire_Whitewall",     (0.94, 0.92, 0.86), "LEATHER",     scale=4.0, spec_roughness=0.40, spec_threshold=0.75, spec_strength=0.14, rim_strength=0.08, roughness_export=0.65)
    lib[MAT_SEAT_DARK]       = create_cel_node_material("M_Cel_Leather_SeatDark",   (0.20, 0.21, 0.25), "LEATHER",     scale=5.0, spec_roughness=0.35, spec_threshold=0.68, spec_strength=0.20, roughness_export=0.55)
    lib[MAT_SADDLE_TAN]      = create_cel_node_material("M_Cel_Leather_SaddleTan",  (0.68, 0.41, 0.19), "LEATHER",     scale=5.0, spec_roughness=0.32, spec_threshold=0.66, spec_strength=0.24, roughness_export=0.50)
    lib[MAT_WOOD_PAISA]      = create_cel_node_material("M_Cel_Wood_Artisanal",     (0.56, 0.31, 0.14), "WOOD",        sec_rgb=(0.40, 0.20, 0.08), scale=2.5, spec_roughness=0.32, spec_threshold=0.68, spec_strength=0.20, roughness_export=0.55)
    lib[MAT_BURLAP_CAFE]     = create_cel_node_material("M_Cel_Burlap_FiqueCafe",   (0.76, 0.61, 0.40), "BURLAP",      sec_rgb=(0.58, 0.44, 0.26), scale=4.5, spec_strength=0.0, rim_strength=0.12, roughness_export=0.90)
    lib[MAT_VUELTIAO_WEAVE]  = create_cel_node_material("M_Cel_Weave_Vueltiao",     (0.93, 0.85, 0.66), "VUELTIAO",    scale=3.8, spec_strength=0.08, spec_threshold=0.74, rim_strength=0.12, roughness_export=0.75)
    lib[MAT_CHIVA_FILETEADO] = create_cel_node_material("M_Cel_Chiva_Fileteado",    (0.96, 0.74, 0.08), "CHIVA_ART",   scale=2.4, spec_roughness=0.18, spec_threshold=0.66, spec_strength=0.30, roughness_export=0.35)
    lib[MAT_MILLOS_CHECK]    = create_cel_node_material("M_Cel_Flag_MillosCheck",   (0.05, 0.27, 0.78), "CHECKER",     sec_rgb=(0.95, 0.96, 0.99), scale=3.6, spec_strength=0.10, roughness_export=0.65)
    lib[MAT_HAZARD_STRIPE]   = create_cel_node_material("M_Cel_Hazard_YellowBlack", (0.97, 0.74, 0.07), "HAZARD",      scale=3.0, spec_roughness=0.22, spec_threshold=0.68, spec_strength=0.26)
    lib[MAT_CHOCO_GLAZE]     = create_cel_node_material("M_Cel_Choco_DarkGlaze",    (0.23, 0.11, 0.06), "CAR_PAINT",   spec_roughness=0.11, spec_threshold=0.60, spec_strength=0.52, roughness_export=0.18)
    lib[MAT_SPONGE_CAKE]     = create_cel_node_material("M_Cel_Cake_GoldenCrumb",   (0.95, 0.77, 0.36), "CAKE_CRUMB",  sec_rgb=(0.80, 0.58, 0.21), scale=4.5, spec_strength=0.0, rim_strength=0.10, roughness_export=0.88)
    lib[MAT_EMPANADA_CRUST]  = create_cel_node_material("M_Cel_Empanada_Crispy",    (0.93, 0.64, 0.14), "EMPANADA",    sec_rgb=(0.76, 0.45, 0.08), scale=5.0, spec_roughness=0.28, spec_threshold=0.68, spec_strength=0.22, roughness_export=0.55)
    lib[MAT_CAPYBARA_FUR]    = create_cel_node_material("M_Cel_Fur_Capybara",       (0.68, 0.41, 0.22), "FUR",         scale=4.0, spec_strength=0.06, spec_threshold=0.75, rim_strength=0.18, roughness_export=0.82)
    lib[MAT_CAPYBARA_SNOUT]  = create_cel_node_material("M_Cel_Fur_CapybaraSnout",  (0.42, 0.24, 0.14), "FUR",         scale=4.5, spec_roughness=0.35, spec_threshold=0.70, spec_strength=0.16, roughness_export=0.70)
    lib[MAT_ORCHID_PURPLE]   = create_cel_node_material("M_Cel_Flower_OrchidPurp",  (0.72, 0.24, 0.78), "CAR_PAINT",   spec_roughness=0.26, spec_threshold=0.68, spec_strength=0.26, rim_strength=0.26)
    lib[MAT_HUMMINGBIRD]     = create_cel_node_material("M_Cel_Hummingbird_Irid",   (0.06, 0.72, 0.46), "CAR_PAINT",   spec_roughness=0.14, spec_threshold=0.56, spec_strength=0.50, spec_tint=(0.45, 1.0, 0.85), metallic_export=0.55)
    lib[MAT_PLANTAIN_GREEN]  = create_cel_node_material("M_Cel_Plantain_Green",     (0.24, 0.66, 0.18), "CAR_PAINT",   spec_roughness=0.25, spec_threshold=0.68, spec_strength=0.24)

    # 4. Cartoon Glass, Bubbly Pink Soda, Muzo Emerald Crystal & Multi-Band Nitro Plasma
    lib[MAT_GLASS_TOON]      = create_cel_node_material("M_Cel_Windshield_Glass",   (0.18, 0.36, 0.54), "GLASS",       spec_roughness=0.08, spec_threshold=0.54, spec_strength=0.65, roughness_export=0.08)
    lib[MAT_PINK_SODA]       = create_cel_node_material("M_Cel_Soda_ManzanaRosa",   (0.96, 0.32, 0.62), "SODA_FIZZ",   scale=5.5, spec_roughness=0.10, spec_threshold=0.58, spec_strength=0.58, emission_strength=0.25, roughness_export=0.12)
    lib[MAT_EMERALD_GLOW]    = create_cel_node_material("M_Cel_Gem_MuzoEmerald",    (0.06, 0.88, 0.54), "GLASS",       spec_roughness=0.09, spec_threshold=0.55, spec_strength=0.65, emission_strength=0.55, roughness_export=0.10)
    lib[MAT_NITRO_BLUE]      = create_cel_node_material("M_Cel_Plasma_NitroBlue",   (0.15, 0.78, 1.00), emission_strength=2.2, plasma_colors=((0.92, 0.99, 1.0), (0.22, 0.82, 1.0), (0.04, 0.44, 0.96)))
    lib[MAT_NITRO_FIRE]      = create_cel_node_material("M_Cel_Plasma_NitroFire",   (1.00, 0.45, 0.06), emission_strength=2.2, plasma_colors=((1.0, 0.96, 0.55), (1.0, 0.52, 0.06), (0.92, 0.14, 0.04)))
    lib[MAT_HEADLIGHT]       = create_cel_node_material("M_Cel_Lamp_Headlight",     (1.00, 0.95, 0.72), emission_strength=1.9, plasma_colors=((1.0, 1.0, 0.92), (1.0, 0.93, 0.62), (0.95, 0.78, 0.32)))
    lib[MAT_TAILLIGHT]       = create_cel_node_material("M_Cel_Lamp_Taillight",     (0.98, 0.14, 0.16), emission_strength=1.8, plasma_colors=((1.0, 0.65, 0.55), (0.98, 0.16, 0.16), (0.72, 0.04, 0.08)))
    lib[MAT_LED_AMBER]       = create_cel_node_material("M_Cel_LED_AmberB99",       (1.00, 0.62, 0.08), emission_strength=2.0, plasma_colors=((1.0, 0.92, 0.45), (1.0, 0.62, 0.08), (0.88, 0.36, 0.02)))

    # 5. Backface-Culled Bold Black Toon Ink Outline Material
    mat_out = bpy.data.materials.get("M_Kart_Toon_Outline") or bpy.data.materials.new("M_Kart_Toon_Outline")
    mat_out.use_nodes = True
    mat_out.use_backface_culling = True
    if hasattr(mat_out, "use_backface_culling_shadow"):
        mat_out.use_backface_culling_shadow = True
    nto = mat_out.node_tree
    nto.nodes.clear()
    oo = nto.nodes.new("ShaderNodeOutputMaterial")
    oo.location = (240, 0)
    oe = nto.nodes.new("ShaderNodeEmission")
    oe.location = (0, 0)
    oe.inputs[0].default_value = (0.015, 0.015, 0.022, 1.0)
    oe.inputs[1].default_value = 1.0
    nto.links.new(oe.outputs[0], oo.inputs[0])

    return lib, mat_out


def set_cel_materials_export_pbr_mode(mat_lib, use_pbr=False):
    """
    Temporarily switches M_Cel_* Material Outputs to Export_Principled_BSDF during .glb/.fbx
    export so game engines receive full multi-slot BaseColor/Metallic/Roughness/Emission,
    then switches right back to Cel_Final_Shader for Blender EEVEE Cel-Shading!
    """
    for mat in mat_lib.values():
        if not mat.use_nodes:
            continue
        nt = mat.node_tree
        n_out = nt.nodes.get("Cel_Material_Output")
        n_pbr = nt.nodes.get("Export_Principled_BSDF")
        n_cel = nt.nodes.get("Cel_Final_Shader")
        if n_out and n_pbr and n_cel:
            src = n_pbr.outputs["BSDF"] if use_pbr else n_cel.outputs[0]
            nt.links.new(src, n_out.inputs["Surface"])
