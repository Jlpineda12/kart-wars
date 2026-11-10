# Kart Wars — SALTARINAS (bounce pads, Circuitos.md §4), Nov 2, 2026. Same GT cel style as kw_items.py
# (faceted, flat shading, brush texture, inverted-hull outline). The game bounces a kart that lands on the
# top (BouncePad.cs): horizontal speed kept, clean vertical kick.
#  • Saltarina_Hongo  : giant spotted mushroom (Amazonas, Caño Cristales, Cocora)
#  • Saltarina_Tambor : llanero drum with rope zig-zag (Llanos, Carnaval, Cartagena)
#  • Saltarina_Geiser : solidified geyser: basalt cone + glowing crystal cap (Nevado del Ruiz, Zipaquirá, Tatacoa)
#  • Saltarina_Toldo  : striped market-stall trampoline (Guatapé, Medellín)
# Pivot on the ground, top of the bounce surface at TOP (1.2 m), radius ~2.6 m.
# Run:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python "Blender/kw_saltarinas.py"
import bpy, bmesh, math
from mathutils import Vector, Matrix
exec(open("/Users/luiispineda/Kart Wars/Blender/kw_items_more.py").read().split('print("ITEMS"')[0], globals())

PALETTE.update({
    "GT_MushRed": (0.94, 0.20, 0.30), "GT_MushCream": (1.00, 0.93, 0.78), "GT_MushStem": (0.96, 0.86, 0.70),
    "GT_DrumRed": (0.90, 0.16, 0.18), "GT_DrumYellow": (1.00, 0.80, 0.12), "GT_DrumBlue": (0.12, 0.34, 0.86),
    "GT_DrumSkin": (0.98, 0.90, 0.72), "GT_Rope": (0.40, 0.24, 0.12),
    "GT_GeyserRock": (0.26, 0.22, 0.30), "GT_Crystal": (0.40, 0.95, 1.00), "GT_CrystalDeep": (0.20, 0.55, 0.95),
    "GT_ToldoA": (1.00, 0.36, 0.52), "GT_ToldoB": (1.00, 0.95, 0.85), "GT_ToldoFrame": (0.20, 0.62, 0.48),
})
TOP = 1.2


def lathe(bm, profile, mi, segs=24):
    rings = []
    for r, z in profile:
        rings.append([bm.verts.new((math.cos(2 * math.pi * k / segs) * r, math.sin(2 * math.pi * k / segs) * r, z)) for k in range(segs)])
    for a, b in zip(rings, rings[1:]):
        for k in range(segs):
            k2 = (k + 1) % segs
            f = bm.faces.new((a[k], a[k2], b[k2], b[k])); f.material_index = mi
    return rings


def cap(bm, ring, mi, up=True):
    f = bm.faces.new(ring if up else list(reversed(ring))); f.material_index = mi


def hongo():
    bm = bmesh.new()
    st = lathe(bm, [(0.9, 0.0), (0.75, 0.3), (0.62, 0.7), (0.7, 0.95)], 1, segs=14)
    cap(bm, st[0], 1, up=False)
    c = lathe(bm, [(0.6, 0.9), (2.2, 0.7), (2.7, 0.85), (2.75, 1.0), (2.4, 1.12), (1.4, TOP), (0.0, TOP + 0.04)], 0, segs=22)
    cap(bm, c[0], 0, up=False)
    for k in range(9):                                     # cream spots on the cap
        a = 2 * math.pi * k / 9 + 0.3; r = 1.55 if k % 2 else 2.25
        z = TOP - 0.02 if r < 2 else 1.05
        add_box(bm, (math.cos(a) * r, math.sin(a) * r, z), (0.5, 0.5, 0.12), 2, rot_z=a)
    ob = new_obj("Saltarina_Hongo", bm)
    finish(ob, ["GT_MushRed", "GT_MushStem", "GT_MushCream"], outline=0.03, uv_scale=1.0)
    return ob


def tambor():
    bm = bmesh.new()
    # three Colombian bands (yellow / blue / red) on the shell
    cyl(bm, (0, 0, 0.25), 2.45, 0.5, 1, segs=20)
    cyl(bm, (0, 0, 0.6), 2.5, 0.2, 2, segs=20)
    cyl(bm, (0, 0, 0.85), 2.45, 0.3, 0, segs=20)
    cyl(bm, (0, 0, TOP - 0.1), 2.6, 0.2, 4, segs=20)        # rope rim
    cyl(bm, (0, 0, TOP - 0.01), 2.5, 0.04, 3, segs=20)       # skin
    for k in range(10):                                     # rope zig-zag
        a = 2 * math.pi * k / 10
        add_box(bm, (math.cos(a) * 2.5, math.sin(a) * 2.5, 0.6), (0.12, 0.12, 0.95), 4, rot_z=a)
    ob = new_obj("Saltarina_Tambor", bm)
    finish(ob, ["GT_DrumRed", "GT_DrumYellow", "GT_DrumBlue", "GT_DrumSkin", "GT_Rope"], outline=0.03, uv_scale=1.0)
    return ob


def geiser():
    bm = bmesh.new()
    r = lathe(bm, [(3.0, 0.0), (2.7, 0.45), (2.35, 0.85), (2.2, 1.0)], 0, segs=9)   # rough basalt cone
    cap(bm, r[0], 0, up=False)
    c = lathe(bm, [(2.2, 1.0), (2.05, TOP - 0.05), (1.2, TOP), (0.0, TOP + 0.03)], 1, segs=9)
    for k in range(7):                                       # crystal spikes around the rim
        a = 2 * math.pi * k / 7 + 0.2
        cyl(bm, (math.cos(a) * 2.5, math.sin(a) * 2.5, 0.9), 0.32, 1.1, 2, segs=5, r2=0.02)
    ob = new_obj("Saltarina_Geiser", bm)
    finish(ob, ["GT_GeyserRock", "GT_Crystal", "GT_CrystalDeep"], outline=0.03, uv_scale=1.0)
    return ob


def toldo():
    bm = bmesh.new()
    segs = 16
    for k in range(segs):                                    # striped skirt
        a0 = 2 * math.pi * k / segs; a1 = 2 * math.pi * (k + 1) / segs
        vs = [bm.verts.new((math.cos(a) * r, math.sin(a) * r, z)) for a, r, z in
              ((a0, 2.6, 0.15), (a1, 2.6, 0.15), (a1, 2.55, TOP - 0.08), (a0, 2.55, TOP - 0.08))]
        f = bm.faces.new(vs); f.material_index = k % 2
    cyl(bm, (0, 0, TOP - 0.06), 2.62, 0.12, 2, segs=segs)     # frame ring
    cyl(bm, (0, 0, TOP - 0.01), 2.5, 0.03, 0, segs=segs)      # mat
    for k in range(6):                                       # legs
        a = 2 * math.pi * k / 6
        cyl(bm, (math.cos(a) * 2.45, math.sin(a) * 2.45, 0.35), 0.1, 0.7, 2, segs=6)
    ob = new_obj("Saltarina_Toldo", bm)
    finish(ob, ["GT_ToldoA", "GT_ToldoB", "GT_ToldoFrame"], outline=0.03, uv_scale=1.0)
    return ob


def export_all():
    global OUT
    write_palette()
    keep = OUT; OUT = ITEMS_OUT
    done = []
    try:
        for name, fn in [("Saltarina_Hongo", hongo), ("Saltarina_Tambor", tambor), ("Saltarina_Geiser", geiser), ("Saltarina_Toldo", toldo)]:
            clear_scene()
            ob = fn(); bpy.context.view_layer.update()
            export([ob], name)
            done.append((name, len(ob.data.polygons), tuple(round(x, 2) for x in ob.dimensions)))
    finally:
        OUT = keep
    return done


print("SALTARINAS", export_all())
