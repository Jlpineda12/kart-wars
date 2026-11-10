# Kart Wars — painted skies of the Colombian circuits (Nov 4, 2026), one per map, made entirely of
# World shader nodes (sky gradient, sun, fluffy cumulus from layered Noise + Voronoi lit towards the
# sun by comparing the density a step away) and rendered to equirectangular panoramas with Cycles.
# Output: Assets/Resources/Skies/KW_Sky_Mxx.png (Editor/WaterKit.cs makes the skybox materials).
# Sun directions match ProceduralTrack.Def (sunEuler): keep both in step.
# Run: /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python "Blender/kw_skies.py" [-- M03 M10]
import bpy, math, os, sys

OUT = "/Users/luiispineda/Kart Wars/Assets/Resources/Skies"
os.makedirs(OUT, exist_ok=True)
W, H = 3072, 1536

# zenith, mid, horizon, below; cloud light, cloud shadow; sun colour; coverage (0.3 = few .. 0.55 = many),
# puff scale, stars; sun (pitch, yaw) = Unity sunEuler
SKIES = {
    "M01": dict(z=(0.16, 0.42, 0.86), m=(0.34, 0.62, 0.95), h=(0.74, 0.88, 0.98), lit=(1, 0.99, 0.97), dark=(0.56, 0.68, 0.86), sun=(1, 0.96, 0.86), cov=0.47, scale=1.0, sunE=(44, 215)),
    "M02": dict(z=(0.2, 0.42, 0.78), m=(0.56, 0.68, 0.9), h=(0.98, 0.84, 0.66), lit=(1, 0.93, 0.82), dark=(0.7, 0.58, 0.68), sun=(1, 0.86, 0.6), cov=0.46, scale=1.2, sunE=(24, 195)),
    "M03": dict(z=(0.16, 0.42, 0.84), m=(0.22, 0.58, 0.94), h=(0.7, 0.92, 0.98), lit=(1, 1, 0.98), dark=(0.55, 0.7, 0.86), sun=(1, 0.97, 0.88), cov=0.44, scale=0.85, sunE=(50, 225)),
    "M04": dict(z=(0.1, 0.07, 0.14), m=(0.3, 0.13, 0.17), h=(0.82, 0.32, 0.14), lit=(0.62, 0.36, 0.3), dark=(0.13, 0.08, 0.11), sun=(1, 0.5, 0.2), cov=0.56, scale=1.6, sunE=(24, 165)),
    "M05": dict(z=(0.24, 0.48, 0.82), m=(0.5, 0.72, 0.9), h=(0.9, 0.93, 0.88), lit=(1, 0.98, 0.92), dark=(0.66, 0.74, 0.82), sun=(1, 0.93, 0.78), cov=0.5, scale=1.3, sunE=(30, 205)),
    "M06": dict(z=(0.14, 0.12, 0.42), m=(0.5, 0.26, 0.6), h=(0.98, 0.56, 0.42), lit=(1, 0.76, 0.6), dark=(0.5, 0.28, 0.5), sun=(1, 0.66, 0.36), cov=0.43, scale=1.1, sunE=(16, 250)),
    "M07": dict(z=(0.14, 0.4, 0.76), m=(0.42, 0.68, 0.86), h=(0.84, 0.94, 0.86), lit=(1, 1, 0.95), dark=(0.54, 0.66, 0.74), sun=(1, 0.95, 0.8), cov=0.52, scale=0.9, sunE=(40, 185)),
    "M08": dict(z=(0.02, 0.02, 0.09), m=(0.07, 0.05, 0.22), h=(0.4, 0.18, 0.46), lit=(0.34, 0.24, 0.5), dark=(0.05, 0.04, 0.13), sun=(0.8, 0.86, 1), cov=0.45, scale=1.3, stars=True, sunE=(26, 220)),
    "M09": dict(z=(0.03, 0.02, 0.12), m=(0.1, 0.06, 0.28), h=(0.3, 0.2, 0.56), lit=(0.3, 0.26, 0.56), dark=(0.05, 0.04, 0.15), sun=(0.84, 0.9, 1), cov=0.42, scale=1.5, stars=True, sunE=(26, 200)),
    "M10": dict(z=(0.1, 0.4, 0.84), m=(0.3, 0.64, 0.94), h=(0.96, 0.9, 0.76), lit=(1, 0.98, 0.92), dark=(0.66, 0.68, 0.8), sun=(1, 0.93, 0.76), cov=0.4, scale=0.8, sunE=(38, 240)),
}


def lin(c): return tuple(pow(v, 2.2) for v in c) + (1.0,)


def sun_dir(pitch, yaw):
    """Unity sunEuler -> direction to the sun, in the Blender frame of the panorama."""
    p, y = math.radians(pitch), math.radians(yaw)
    ux, uy, uz = -math.sin(y) * math.cos(p), math.sin(p), -math.cos(y) * math.cos(p)
    return (-uz, ux, uy)


def build_world(s):
    w = bpy.data.worlds.new("sky"); w.use_nodes = True
    nt = w.node_tree; nt.nodes.clear()
    N = nt.nodes.new; L = nt.links.new
    out = N("ShaderNodeOutputWorld"); bg = N("ShaderNodeBackground"); L(bg.outputs[0], out.inputs[0])
    tc = N("ShaderNodeTexCoord")
    norm = N("ShaderNodeVectorMath"); norm.operation = "NORMALIZE"; L(tc.outputs["Generated"], norm.inputs[0])
    D = norm.outputs[0]
    sep = N("ShaderNodeSeparateXYZ"); L(D, sep.inputs[0])
    dz = sep.outputs["Z"]

    def math1(op, a, b=None):
        m = N("ShaderNodeMath"); m.operation = op
        for i, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): m.inputs[i].default_value = v
            else: L(v, m.inputs[i])
        return m.outputs[0]

    def rng(v, a, b, c=0.0, d=1.0):
        m = N("ShaderNodeMapRange"); m.interpolation_type = "SMOOTHSTEP"
        m.inputs["From Min"].default_value = a; m.inputs["From Max"].default_value = b
        m.inputs["To Min"].default_value = c; m.inputs["To Max"].default_value = d
        L(v, m.inputs["Value"]); return m.outputs[0]

    def mix(fac, a, b):
        m = N("ShaderNodeMix"); m.data_type = "RGBA"
        L(fac, m.inputs["Factor"]) if not isinstance(fac, (int, float)) else None
        if isinstance(fac, (int, float)): m.inputs["Factor"].default_value = fac
        for i, v in ((6, a), (7, b)):
            if isinstance(v, tuple): m.inputs[i].default_value = v
            else: L(v, m.inputs[i])
        return m.outputs[2]

    # gradient
    grad = N("ShaderNodeValToRGB"); cr = grad.color_ramp
    cr.elements[0].position = 0.0; cr.elements[0].color = lin(s["h"])
    cr.elements[1].position = 0.62; cr.elements[1].color = lin(s["z"])
    e = cr.elements.new(0.16); e.color = lin(s["m"])
    e = cr.elements.new(0.05); e.color = tuple(0.55 * a + 0.45 * b for a, b in zip(lin(s["h"]), lin(s["m"])))
    L(math1("POWER", math1("MAXIMUM", dz, 0.0), 0.7), grad.inputs[0])
    sky = grad.outputs[0]

    # dome projection: a flat ceiling of clouds, so they shrink and bunch up at the horizon
    den = math1("ADD", math1("MAXIMUM", dz, 0.0), 0.13)
    def proj(offx=0.0, offy=0.0):
        div = N("ShaderNodeVectorMath"); div.operation = "SCALE"
        L(D, div.inputs[0]); L(math1("DIVIDE", 1.0, den), div.inputs["Scale"])
        add = N("ShaderNodeVectorMath"); add.operation = "ADD"; L(div.outputs[0], add.inputs[0]); add.inputs[1].default_value = (offx, offy, 0)
        return add.outputs[0]

    def density(vec):
        sc = s["scale"]
        low = N("ShaderNodeTexNoise"); low.inputs["Scale"].default_value = 0.55 * sc; low.inputs["Detail"].default_value = 2; L(vec, low.inputs["Vector"])
        mid = N("ShaderNodeTexNoise"); mid.inputs["Scale"].default_value = 1.7 * sc; mid.inputs["Detail"].default_value = 7; mid.inputs["Roughness"].default_value = 0.56; L(vec, mid.inputs["Vector"])
        v = N("ShaderNodeTexVoronoi"); v.feature = "SMOOTH_F1"; v.inputs["Scale"].default_value = 3.4 * sc; v.inputs["Smoothness"].default_value = 0.7; L(vec, v.inputs["Vector"])
        v2 = N("ShaderNodeTexVoronoi"); v2.feature = "SMOOTH_F1"; v2.inputs["Scale"].default_value = 9.0 * sc; v2.inputs["Smoothness"].default_value = 0.6; L(vec, v2.inputs["Vector"])
        puffs = math1("ADD", math1("MULTIPLY", math1("SUBTRACT", 1.0, v.outputs["Distance"]), 0.34), math1("MULTIPLY", math1("SUBTRACT", 1.0, v2.outputs["Distance"]), 0.12))
        return math1("ADD", math1("ADD", math1("MULTIPLY", low.outputs[0], 0.62), math1("MULTIPLY", mid.outputs[0], 0.3)), puffs)

    sd = sun_dir(*s["sunE"])
    step = 0.1
    sl = math.hypot(sd[0], sd[1]) or 1.0
    d0 = density(proj())
    d1 = density(proj(sd[0] / sl * step, sd[1] / sl * step))
    cov = s["cov"] + 0.3
    mask = rng(d0, cov, cov + 0.075)
    edge = rng(d0, cov + 0.02, cov + 0.3)
    # lit where the density falls towards the sun; the thick middle stays a touch shaded
    lit = rng(math1("SUBTRACT", d0, d1), -0.05, 0.075)
    cloud = mix(lit, lin(s["dark"]), lin(s["lit"]))
    cloud = mix(math1("MULTIPLY", edge, 0.22), cloud, lin(s["dark"]))
    # no clouds under the horizon, thin out into the haze
    fade = rng(dz, 0.012, 0.11)
    haze = mix(rng(dz, 0.0, 0.14), lin(s["h"]), cloud)
    col = mix(math1("MULTIPLY", mask, fade), sky, haze)

    # sun: disc + wide glow, behind the clouds
    dot = N("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; L(D, dot.inputs[0]); dot.inputs[1].default_value = sd
    d = dot.outputs["Value"]
    glow = math1("MULTIPLY", math1("POWER", math1("MAXIMUM", d, 0.0), 160.0), 0.5)
    glow2 = math1("MULTIPLY", math1("POWER", math1("MAXIMUM", d, 0.0), 14.0), 0.2)
    disc = rng(d, 0.99945, 0.9997)
    add = N("ShaderNodeMix"); add.data_type = "RGBA"; add.blend_type = "ADD"
    L(math1("MULTIPLY", math1("ADD", math1("ADD", glow, glow2), math1("MULTIPLY", disc, 1.6)), math1("SUBTRACT", 1.0, math1("MULTIPLY", mask, 0.8))), add.inputs["Factor"])
    L(col, add.inputs[6]); add.inputs[7].default_value = lin(s["sun"])
    col = add.outputs[2]

    if s.get("stars"):
        v = N("ShaderNodeTexVoronoi"); v.inputs["Scale"].default_value = 170; v.feature = "F1"; L(D, v.inputs["Vector"])
        star = rng(v.outputs["Distance"], 0.1, 0.03)
        sc = N("ShaderNodeSeparateColor"); L(v.outputs["Color"], sc.inputs[0])
        star = math1("MULTIPLY", star, rng(sc.outputs[0], 0.82, 0.88))
        star = math1("MULTIPLY", star, math1("MULTIPLY", rng(dz, 0.05, 0.3), math1("SUBTRACT", 1.0, mask)))
        a2 = N("ShaderNodeMix"); a2.data_type = "RGBA"; a2.blend_type = "ADD"; L(star, a2.inputs["Factor"]); L(col, a2.inputs[6]); a2.inputs[7].default_value = (1, 1, 1, 1)
        col = a2.outputs[2]
    L(col, bg.inputs["Color"]); bg.inputs["Strength"].default_value = 1.0
    return w


sc = bpy.context.scene
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
cam_d = bpy.data.cameras.new("pano"); cam_d.type = "PANO"
try: cam_d.panorama_type = "EQUIRECTANGULAR"
except AttributeError: cam_d.cycles.panorama_type = "EQUIRECTANGULAR"
cam = bpy.data.objects.new("pano", cam_d); sc.collection.objects.link(cam)
cam.rotation_euler = (math.pi / 2, 0, 0); sc.camera = cam
sc.render.engine = "CYCLES"; sc.cycles.samples = 8; sc.cycles.use_denoising = False
sc.render.resolution_x = W; sc.render.resolution_y = H
sc.view_settings.view_transform = "Standard"; sc.view_settings.look = "None"
sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGB"; sc.render.image_settings.color_depth = "8"
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(SKIES)
for code in argv:
    sc.world = build_world(SKIES[code])
    sc.render.filepath = f"{OUT}/KW_Sky_{code}.png"
    bpy.ops.render.render(write_still=True)
    print("sky", code, flush=True)
