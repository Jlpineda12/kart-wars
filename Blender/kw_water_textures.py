# Kart Wars — tiling masks for the stylised water / lava shaders (Nov 4, 2026), baked from Blender
# shader nodes. Run in background (factory startup):
#   Blender -b --factory-startup -P Blender/kw_water_textures.py
# Every texture wraps perfectly: UV is mapped onto a torus in 4D (cos u, sin u, cos v, sin v) and fed
# to the 4D Noise / Voronoi nodes, so nothing needs blending at the seams.
# Outputs (Blender/Renders/water_masks/*.png), packed by kw_water_pack.py into Assets/Resources/Water:
#   caustics (distance-to-edge Voronoi, thin bright lines), foam (fBm, wobbly edges), glint (sparse
#   Voronoi cells), height (ripples, also rendered as a normal map through the Bump node),
#   lava_cracks (cells with glowing seams), lava_flow (stretched fBm).
import bpy, math, os

HERE = os.path.dirname(os.path.abspath(bpy.context.space_data.text.filepath)) if False else os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "Renders", "water_masks")
os.makedirs(OUT, exist_ok=True)
RES = 1024


def torus_nodes(nt, freq):
    """Texture Coordinate -> (x, y, z, w) on a torus; returns (vector socket, w socket)."""
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["UV"], sep.inputs[0])
    def wave(src, fn):
        a = nt.nodes.new("ShaderNodeMath"); a.operation = "MULTIPLY"; a.inputs[1].default_value = math.tau
        nt.links.new(src, a.inputs[0])
        b = nt.nodes.new("ShaderNodeMath"); b.operation = fn
        nt.links.new(a.outputs[0], b.inputs[0])
        c = nt.nodes.new("ShaderNodeMath"); c.operation = "MULTIPLY"; c.inputs[1].default_value = freq / math.tau
        nt.links.new(b.outputs[0], c.inputs[0])
        return c.outputs[0]
    com = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(wave(sep.outputs[0], "COSINE"), com.inputs[0])
    nt.links.new(wave(sep.outputs[0], "SINE"), com.inputs[1])
    nt.links.new(wave(sep.outputs[1], "COSINE"), com.inputs[2])
    return com.outputs[0], wave(sep.outputs[1], "SINE")


def noise(nt, freq, detail=4.0, rough=0.55, dist=0.0):
    v, w = torus_nodes(nt, freq)
    n = nt.nodes.new("ShaderNodeTexNoise")
    n.noise_dimensions = "4D"
    n.inputs["Scale"].default_value = 1.0
    n.inputs["Detail"].default_value = detail
    n.inputs["Roughness"].default_value = rough
    n.inputs["Distortion"].default_value = dist
    nt.links.new(v, n.inputs["Vector"]); nt.links.new(w, n.inputs["W"])
    return n.outputs[0]


def voronoi(nt, freq, feature="F1", rand=1.0, warp=None, warp_amt=0.0):
    v, w = torus_nodes(nt, freq)
    if warp is not None:
        mix = nt.nodes.new("ShaderNodeVectorMath"); mix.operation = "ADD"
        sc = nt.nodes.new("ShaderNodeVectorMath"); sc.operation = "SCALE"
        sc.inputs["Scale"].default_value = warp_amt
        nt.links.new(warp, sc.inputs[0])
        nt.links.new(v, mix.inputs[0]); nt.links.new(sc.outputs[0], mix.inputs[1])
        v = mix.outputs[0]
    n = nt.nodes.new("ShaderNodeTexVoronoi")
    n.voronoi_dimensions = "4D"
    n.feature = feature
    n.inputs["Scale"].default_value = 1.0
    n.inputs["Randomness"].default_value = rand
    nt.links.new(v, n.inputs["Vector"]); nt.links.new(w, n.inputs["W"])
    return n


def maprange(nt, src, a, b, c=0.0, d=1.0, smooth=False):
    m = nt.nodes.new("ShaderNodeMapRange")
    if smooth: m.interpolation_type = "SMOOTHSTEP"
    m.inputs["From Min"].default_value = a; m.inputs["From Max"].default_value = b
    m.inputs["To Min"].default_value = c; m.inputs["To Max"].default_value = d
    nt.links.new(src, m.inputs["Value"])
    return m.outputs[0]


def math2(nt, op, a, b):
    m = nt.nodes.new("ShaderNodeMath"); m.operation = op
    for i, s in enumerate((a, b)):
        if isinstance(s, (int, float)): m.inputs[i].default_value = s
        else: nt.links.new(s, m.inputs[i])
    return m.outputs[0]


# ── scene: one UV quad filling an orthographic camera, emission only ─────────
scene = bpy.context.scene
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
bpy.ops.mesh.primitive_plane_add(size=2.0)
plane = bpy.context.active_object
cam_d = bpy.data.cameras.new("cam"); cam_d.type = "ORTHO"; cam_d.ortho_scale = 2.0
cam = bpy.data.objects.new("cam", cam_d); scene.collection.objects.link(cam)
cam.location = (0, 0, 3); scene.camera = cam
scene.render.engine = "CYCLES"
scene.cycles.samples = 16
scene.cycles.use_denoising = False
scene.render.resolution_x = scene.render.resolution_y = RES
scene.render.film_transparent = False
scene.render.filter_size = 0.75
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"
scene.display_settings.display_device = "sRGB"
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGB"
scene.render.image_settings.color_depth = "16"
scene.world = None


def bake(name, build):
    mat = bpy.data.materials.new(name); mat.use_nodes = True
    nt = mat.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    src = build(nt)
    nt.links.new(src, em.inputs["Color"])
    plane.data.materials.clear(); plane.data.materials.append(mat)
    scene.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("baked", name, flush=True)


def caustics(nt):
    # two warped layers of cell edges multiplied: thin, sharp, web-like lines
    warp = noise(nt, 3.0, 2.0)
    wv = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(warp, wv.inputs[0]); nt.links.new(warp, wv.inputs[1]); nt.links.new(warp, wv.inputs[2])
    a = voronoi(nt, 5.0, "DISTANCE_TO_EDGE", 1.0, wv.outputs[0], 0.5)
    b = voronoi(nt, 8.0, "DISTANCE_TO_EDGE", 1.0, wv.outputs[0], 0.8)
    la = maprange(nt, a.outputs["Distance"], 0.0, 0.11, 1.0, 0.0, True)
    lb = maprange(nt, b.outputs["Distance"], 0.0, 0.09, 1.0, 0.0, True)
    return math2(nt, "MAXIMUM", la, math2(nt, "MULTIPLY", lb, 0.6))


def foam(nt):
    a = noise(nt, 7.0, 5.0, 0.6)
    return maprange(nt, a, 0.28, 0.72)


def glint(nt):
    v = voronoi(nt, 46.0, "F1", 0.9)
    d = maprange(nt, v.outputs["Distance"], 0.0, 0.22, 1.0, 0.0, True)
    # only a third of the cells light up
    c = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(v.outputs["Color"], c.inputs[0])
    keep = maprange(nt, c.outputs[0], 0.62, 0.66)
    return math2(nt, "MULTIPLY", d, keep)


def height(nt):
    a = noise(nt, 6.0, 3.0, 0.5, 0.6)
    b = noise(nt, 17.0, 3.0, 0.5)
    return math2(nt, "ADD", math2(nt, "MULTIPLY", a, 0.75), math2(nt, "MULTIPLY", b, 0.25))


def normal(nt):
    h = height(nt)
    bmp = nt.nodes.new("ShaderNodeBump"); bmp.inputs["Strength"].default_value = 1.0; bmp.inputs["Distance"].default_value = 0.09
    nt.links.new(h, bmp.inputs["Height"])
    add = nt.nodes.new("ShaderNodeVectorMath"); add.operation = "ADD"; add.inputs[1].default_value = (1, 1, 1)
    nt.links.new(bmp.outputs[0], add.inputs[0])
    sc = nt.nodes.new("ShaderNodeVectorMath"); sc.operation = "SCALE"; sc.inputs["Scale"].default_value = 0.5
    nt.links.new(add.outputs[0], sc.inputs[0])
    return sc.outputs[0]


def lava_cracks(nt):
    warp = noise(nt, 4.0, 3.0)
    wv = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(warp, wv.inputs[0]); nt.links.new(warp, wv.inputs[2])
    a = voronoi(nt, 7.0, "DISTANCE_TO_EDGE", 1.0, wv.outputs[0], 0.9)
    return maprange(nt, a.outputs["Distance"], 0.0, 0.17, 1.0, 0.0, True)


def lava_flow(nt):
    a = noise(nt, 5.0, 6.0, 0.6, 1.2)
    return maprange(nt, a, 0.3, 0.7)


for name, fn in [("caustics", caustics), ("foam", foam), ("glint", glint), ("height", height), ("normal", normal),
                 ("lava_cracks", lava_cracks), ("lava_flow", lava_flow)]:
    bake(name, fn)
print("done", flush=True)
