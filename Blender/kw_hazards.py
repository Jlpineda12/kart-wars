# Kart Wars — circuit "enemies" for the 10 Colombian circuits (Nov 2, 2026, second pass).
# Same GT cel style as kw_items.py (faceted, flat shading, brush texture, inverted-hull outline).
# Every map gets its own dangers (TrackHazard.cs kinds Crossing / Crusher / Roller / Bombard / Geyser):
#   Crossing (vehicles across the road at a level crossing):
#     Hazard_Chiva (Guatapé), Hazard_Willys (Cocora), Hazard_MetroCar (Comuna 13),
#     Hazard_MineLoco + Hazard_MineCart (Zipaquirá), Hazard_CoalLoco + Hazard_CoalCar (Cabo de la Vela)
#   Crusher (slams down from above): Hazard_StoneHead (San Agustín, Tatacoa), Hazard_SaltBlock (Zipaquirá),
#     Hazard_Cabin (metrocable cabin, Comuna 13), Hazard_TepuyBlock (Chiribiquete, Amazonas)
#   Roller (rolls across the road, pivot at the centre): Hazard_BoulderGranite (Guatapé), Hazard_BoulderRed (Tatacoa),
#     Hazard_Snowball (Ruiz), Hazard_Log (Caño Cristales / Cocora, axis X), Hazard_Barrel (Cartagena, axis X),
#     Hazard_Tumbleweed (Cabo de la Vela)
#   Bombard (falls on a warning ring): Hazard_Cannon + Hazard_Cannonball (Cartagena), Hazard_LavaBomb (Ruiz),
#     Hazard_Coconut (Amazonas)
#   Geyser: Hazard_GeyserVent (Caño Cristales, flush with the road)
# Vehicles: length along +Y (Blender), pivot on the ground. Crushers: pivot at the bottom (impact face).
# Run:
#   /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python "Blender/kw_hazards.py"
import bpy, bmesh, math, random
from mathutils import Vector, Matrix
exec(open("/Users/luiispineda/Kart Wars/Blender/kw_saltarinas.py").read().split('print("SALTARINAS"')[0], globals())

PALETTE.update({
    "GT_ChivaYellow": (1.00, 0.80, 0.10), "GT_ChivaBlue": (0.10, 0.34, 0.86), "GT_ChivaRed": (0.90, 0.14, 0.18),
    "GT_ChivaGreen": (0.16, 0.66, 0.30), "GT_Window": (0.10, 0.14, 0.22), "GT_Tyre": (0.08, 0.08, 0.10),
    "GT_Chrome": (0.82, 0.84, 0.88), "GT_Cream": (0.98, 0.92, 0.78), "GT_Olive": (0.34, 0.42, 0.20),
    "GT_Sack": (0.72, 0.58, 0.38), "GT_MetroWhite": (0.92, 0.94, 0.96), "GT_MetroGreen": (0.10, 0.60, 0.42),
    "GT_MetroGrey": (0.42, 0.46, 0.52), "GT_Iron": (0.24, 0.24, 0.28), "GT_Salt": (0.96, 0.90, 0.94),
    "GT_SaltPink": (0.94, 0.70, 0.80), "GT_LocoYellow": (1.00, 0.72, 0.08), "GT_CoalOrange": (0.96, 0.44, 0.10),
    "GT_Coal": (0.07, 0.07, 0.08), "GT_Stone": (0.56, 0.54, 0.50), "GT_StoneDark": (0.30, 0.28, 0.27),
    "GT_Moss": (0.30, 0.56, 0.22), "GT_Ochre": (0.74, 0.30, 0.14), "GT_Granite": (0.64, 0.62, 0.60),
    "GT_RedRock": (0.76, 0.36, 0.22), "GT_Snow": (0.94, 0.97, 1.00), "GT_Bark": (0.40, 0.28, 0.18),
    "GT_WoodLight": (0.82, 0.66, 0.44), "GT_Hoop": (0.30, 0.30, 0.34), "GT_Weed": (0.70, 0.56, 0.34),
    "GT_CannonBlack": (0.12, 0.12, 0.14), "GT_CarriageWood": (0.50, 0.30, 0.16), "GT_LavaRock": (0.18, 0.12, 0.12),
    "GT_LavaGlow": (1.00, 0.46, 0.06), "GT_Coconut": (0.46, 0.30, 0.16), "GT_CabinOrange": (1.00, 0.52, 0.12),
    "GT_VentRock": (0.32, 0.30, 0.34), "GT_VentWater": (0.36, 0.86, 1.00),
    "GT_FlagYellow": (1.0, 0.82, 0.08), "GT_FlagBlue": (0.08, 0.28, 0.80), "GT_FlagRed": (0.86, 0.10, 0.16), "GT_Line": (0.15, 0.15, 0.18),
})


def wheels(bm, xs, ys, r, w, mi_tyre, mi_hub):
    for x in xs:
        for y in ys:
            cyl(bm, (x, y, r), r, w, mi_tyre, segs=10, axis='X')
            cyl(bm, (x + (0.03 if x > 0 else -0.03), y, r), r * 0.5, w + 0.02, mi_hub, segs=8, axis='X')


def rock_blob(bm, radius, mi, seed, squash=1.0, noise=0.18, subdiv=2):
    rnd = random.Random(seed)
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius)
    for v in ret["verts"]:
        k = 1.0 + rnd.uniform(-noise, noise)
        v.co = Vector((v.co.x * k, v.co.y * k, v.co.z * k * squash))
    for f in faces_of(ret["verts"]): f.material_index = mi
    return ret["verts"]


# ── CROSSING vehicles ─────────────────────────────────────────
def chiva():
    bm = bmesh.new()
    add_box(bm, (0, 0, 0.85), (2.4, 8.6, 0.4), 5)                       # chassis
    for k, mi in enumerate([0, 1, 2]):                                   # yellow / blue / red bands
        add_box(bm, (0, -0.4, 1.2 + k * 0.32), (2.6, 7.6, 0.32), mi)
    add_box(bm, (0, -0.4, 2.42), (2.55, 7.5, 0.9), 6)                   # window band (cream)
    for k in range(7):                                                   # windows both sides
        y = -3.6 + k * 1.05
        for x in (-1.29, 1.29):
            add_box(bm, (x, y, 2.45), (0.04, 0.8, 0.62), 4)
    add_box(bm, (0, -0.4, 2.98), (2.75, 7.8, 0.2), 2)                   # roof
    for x in (-1.3, 1.3): add_box(bm, (x, -0.4, 3.25), (0.08, 7.4, 0.08), 8)   # roof rack rails
    rnd = random.Random(4)
    for k in range(8):                                                   # luggage / sacks / bananas
        add_box(bm, (rnd.uniform(-0.8, 0.8), -3.4 + k * 0.85, 3.3), (rnd.uniform(0.6, 1.0), 0.7, rnd.uniform(0.4, 0.7)), 7 if k % 2 else 3, rot_z=rnd.uniform(-0.3, 0.3))
    add_box(bm, (0, 3.9, 1.45), (2.2, 1.6, 1.1), 3)                     # truck nose (green)
    add_box(bm, (0, 4.72, 1.25), (1.6, 0.06, 0.7), 8)                    # grille
    for x in (-0.75, 0.75): cyl(bm, (x, 4.74, 1.75), 0.18, 0.1, 6, segs=8, axis='Y')   # headlights
    add_box(bm, (0, 3.2, 2.35), (2.4, 0.08, 0.8), 4)                    # windscreen
    wheels(bm, (-1.15, 1.15), (3.4, -2.6), 0.55, 0.42, 5, 8)
    ob = new_obj("Hazard_Chiva", bm)
    finish(ob, ["GT_ChivaYellow", "GT_ChivaBlue", "GT_ChivaRed", "GT_ChivaGreen", "GT_Window", "GT_Tyre", "GT_Cream", "GT_Sack", "GT_Chrome"], outline=0.035, uv_scale=1.0)
    return ob


def willys():
    bm = bmesh.new()
    add_box(bm, (0, 0, 0.95), (1.7, 3.5, 0.62), 0)                      # body
    add_box(bm, (0, 1.25, 1.32), (1.5, 1.0, 0.16), 0)                   # hood
    add_box(bm, (0, 1.78, 1.0), (1.3, 0.06, 0.55), 4)                    # grille
    for x in (-0.48, 0.48): cyl(bm, (x, 1.8, 1.15), 0.13, 0.08, 6, segs=8, axis='Y')
    add_box(bm, (0, 0.62, 1.7), (1.6, 0.06, 0.7), 2)                     # windscreen frame
    for x in (-0.84, 0.84): add_box(bm, (x, 0, 0.62), (0.18, 3.1, 0.12), 0)   # wings / steps
    for x in (-0.42, 0.42): add_box(bm, (x, 0.0, 1.45), (0.6, 0.6, 0.5), 3)    # seats
    rnd = random.Random(9)
    for k in range(6):                                                   # coffee sacks in the back
        add_box(bm, (rnd.uniform(-0.45, 0.45), -1.0 + rnd.uniform(-0.3, 0.3), 1.45 + (k // 3) * 0.38), (0.6, 0.5, 0.38), 1, rot_z=rnd.uniform(-0.5, 0.5))
    cyl(bm, (0, -1.85, 1.15), 0.42, 0.25, 5, segs=10, axis='Y')          # spare wheel
    wheels(bm, (-0.82, 0.82), (1.15, -1.15), 0.45, 0.32, 5, 6)
    ob = new_obj("Hazard_Willys", bm)
    finish(ob, ["GT_Olive", "GT_Sack", "GT_Window", "GT_ChivaRed", "GT_Chrome", "GT_Tyre", "GT_Cream"], outline=0.03, uv_scale=1.0)
    return ob


def metro_car():
    bm = bmesh.new()
    add_box(bm, (0, 0, 2.0), (3.0, 13.2, 2.9), 0)                       # body
    add_box(bm, (0, 0, 1.25), (3.04, 13.0, 0.35), 1)                     # green stripe
    add_box(bm, (0, 0, 0.98), (3.04, 13.0, 0.12), 2)                     # grey stripe
    add_box(bm, (0, 0, 2.45), (3.04, 12.4, 0.95), 3)                     # window band
    for y in (-3.2, 3.2):                                                # doors
        for x in (-1.52, 1.52): add_box(bm, (x, y, 1.9), (0.04, 1.3, 2.3), 2)
    for s in (-1, 1):                                                    # sloped cab ends
        add_box(bm, (0, s * 6.75, 1.9), (2.8, 0.5, 2.5), 0)
        add_box(bm, (0, s * 7.0, 2.4), (2.4, 0.06, 1.0), 3)
        for x in (-0.9, 0.9): cyl(bm, (x, s * 7.02, 1.2), 0.16, 0.08, 4, segs=8, axis='Y')
    add_box(bm, (0, 0, 3.55), (2.6, 12.6, 0.2), 2)                       # roof
    add_box(bm, (0, 2.0, 3.95), (1.4, 0.1, 0.7), 2, rot_z=0.0)          # pantograph
    add_box(bm, (0, 2.0, 4.3), (1.8, 0.4, 0.06), 2)
    for y in (-4.6, 4.6): add_box(bm, (0, y, 0.45), (2.4, 2.6, 0.5), 5)  # bogies
    wheels(bm, (-1.05, 1.05), (-5.3, -3.9, 3.9, 5.3), 0.38, 0.18, 5, 2)
    ob = new_obj("Hazard_MetroCar", bm)
    finish(ob, ["GT_MetroWhite", "GT_MetroGreen", "GT_MetroGrey", "GT_Window", "GT_ChivaYellow", "GT_Iron"], outline=0.035, uv_scale=1.0)
    return ob


def mine_loco():
    bm = bmesh.new()
    add_box(bm, (0, 0, 0.75), (1.7, 4.0, 0.6), 1)                       # frame
    add_box(bm, (0, 0.6, 1.45), (1.5, 2.6, 0.9), 0)                      # engine hood
    add_box(bm, (0, -1.3, 1.75), (1.6, 1.4, 1.5), 0)                     # cab
    add_box(bm, (0, -1.3, 2.58), (1.9, 1.8, 0.14), 1)                    # cab roof
    add_box(bm, (0, -0.58, 1.95), (1.3, 0.06, 0.6), 3)                   # cab window
    cyl(bm, (0, 2.04, 1.55), 0.24, 0.12, 4, segs=10, axis='Y')           # lamp
    add_box(bm, (0, 2.05, 0.6), (1.5, 0.15, 0.25), 2)                    # buffer
    wheels(bm, (-0.75, 0.75), (1.2, -1.2), 0.38, 0.16, 1, 2)
    ob = new_obj("Hazard_MineLoco", bm)
    finish(ob, ["GT_LocoYellow", "GT_Iron", "GT_ChivaRed", "GT_Window", "GT_Cream"], outline=0.03, uv_scale=1.0)
    return ob


def mine_cart():
    bm = bmesh.new()
    add_box(bm, (0, 0, 0.62), (1.4, 2.6, 0.3), 0)
    v = [bm.verts.new(p) for p in [(-0.75, -1.35, 0.75), (0.75, -1.35, 0.75), (0.75, 1.35, 0.75), (-0.75, 1.35, 0.75),
                                   (-0.95, -1.55, 1.75), (0.95, -1.55, 1.75), (0.95, 1.55, 1.75), (-0.95, 1.55, 1.75)]]
    for fi in [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (3, 2, 1, 0)]:
        f = bm.faces.new([v[i] for i in fi]); f.material_index = 1
    for y in (-1.0, 0.0, 1.0): add_box(bm, (0, y, 1.25), (2.0, 0.1, 1.05), 0)   # iron bands
    rnd = random.Random(21)
    for k in range(10):                                                  # salt crystals heaped on top
        add_box(bm, (rnd.uniform(-0.6, 0.6), rnd.uniform(-1.1, 1.1), 1.75 + rnd.uniform(0, 0.35)), (rnd.uniform(0.35, 0.6),) * 2 + (rnd.uniform(0.4, 0.7),), 2 + k % 2, rot_z=rnd.uniform(0, 3))
    wheels(bm, (-0.65, 0.65), (0.85, -0.85), 0.32, 0.14, 0, 0)
    ob = new_obj("Hazard_MineCart", bm)
    finish(ob, ["GT_Iron", "GT_CarriageWood", "GT_Salt", "GT_SaltPink"], outline=0.03, uv_scale=1.0)
    return ob


def coal_loco():
    bm = bmesh.new()
    add_box(bm, (0, 0, 0.95), (3.0, 12.0, 0.5), 2)                      # frame
    add_box(bm, (0, -0.6, 2.4), (2.6, 9.4, 2.4), 0)                      # long hood
    add_box(bm, (0, 5.0, 2.7), (3.0, 2.0, 3.0), 0)                       # cab
    add_box(bm, (0, 6.02, 3.25), (2.4, 0.06, 0.9), 3)                    # windscreen
    add_box(bm, (0, -0.6, 2.4), (2.64, 9.0, 0.35), 1)                    # black stripe
    for k in range(5): add_box(bm, (0, -4.6 + k * 2.0, 3.65), (1.6, 0.9, 0.12), 2)   # roof fans
    add_box(bm, (0, 6.05, 1.35), (2.6, 0.12, 0.35), 4)                   # yellow / black buffer beam
    for x in (-0.9, 0.9): cyl(bm, (x, 6.06, 2.0), 0.18, 0.1, 4, segs=8, axis='Y')
    for y in (-3.8, 3.8): add_box(bm, (0, y, 0.55), (2.4, 3.0, 0.5), 2)  # bogies
    wheels(bm, (-1.05, 1.05), (-4.6, -3.0, 3.0, 4.6), 0.45, 0.2, 2, 2)
    ob = new_obj("Hazard_CoalLoco", bm)
    finish(ob, ["GT_CoalOrange", "GT_Coal", "GT_Iron", "GT_Window", "GT_ChivaYellow"], outline=0.035, uv_scale=1.0)
    return ob


def coal_car():
    bm = bmesh.new()
    add_box(bm, (0, 0, 0.95), (2.9, 9.0, 0.4), 2)
    v = [bm.verts.new(p) for p in [(-1.0, -4.0, 1.1), (1.0, -4.0, 1.1), (1.0, 4.0, 1.1), (-1.0, 4.0, 1.1),
                                   (-1.5, -4.4, 3.4), (1.5, -4.4, 3.4), (1.5, 4.4, 3.4), (-1.5, 4.4, 3.4)]]
    for fi in [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (3, 2, 1, 0)]:
        f = bm.faces.new([v[i] for i in fi]); f.material_index = 0
    for y in (-2.6, 0.0, 2.6): add_box(bm, (0, y, 2.25), (3.15, 0.14, 2.2), 2)   # ribs
    for k in range(4):                                                   # coal heaps
        rock_blob(bm, 1.1, 1, 30 + k, squash=0.45, subdiv=1)
        for vv in bm.verts:
            pass
    rnd = random.Random(33)
    for f in list(bm.faces):
        pass
    ob_heaps = []
    for y in (-3.0, -1.0, 1.0, 3.0):
        r = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.25)
        for vv in r["verts"]:
            vv.co = Vector((vv.co.x * 1.1, vv.co.y * 0.95 + y, max(vv.co.z, -0.2) * 0.5 + 3.35 + rnd.uniform(-0.06, 0.06)))
        for f in faces_of(r["verts"]): f.material_index = 1
    for y in (-3.0, 3.0): add_box(bm, (0, y, 0.55), (2.4, 2.4, 0.5), 2)
    wheels(bm, (-1.05, 1.05), (-3.6, -2.3, 2.3, 3.6), 0.42, 0.2, 2, 2)
    ob = new_obj("Hazard_CoalCar", bm)
    finish(ob, ["GT_CoalOrange", "GT_Coal", "GT_Iron"], outline=0.035, uv_scale=1.0)
    return ob


# ── CRUSHERS (pivot at the bottom face) ───────────────────────
def stone_head():
    bm = bmesh.new()
    add_box(bm, (0, 0, 2.1), (3.6, 3.2, 4.2), 0)                         # block
    add_box(bm, (0, 0, 4.35), (3.9, 3.5, 0.35), 1)                       # headdress
    add_box(bm, (0, 0, 4.7), (2.8, 2.6, 0.4), 1)
    for x in (-0.85, 0.85):                                              # big round eyes
        cyl(bm, (x, -1.62, 3.0), 0.48, 0.12, 1, segs=10, axis='Y')
        cyl(bm, (x, -1.68, 3.0), 0.22, 0.1, 2, segs=8, axis='Y')
    add_box(bm, (0, -1.68, 2.3), (0.6, 0.3, 0.8), 1)                     # nose
    add_box(bm, (0, -1.66, 1.35), (2.4, 0.12, 0.7), 2)                   # mouth
    for x in (-0.9, -0.3, 0.3, 0.9):                                     # jaguar fangs
        add_box(bm, (x, -1.72, 1.2 if abs(x) > 0.5 else 1.45), (0.22, 0.1, 0.55), 3)
    for x in (-1.85, 1.85): add_box(bm, (x, 0, 2.6), (0.2, 1.2, 1.6), 1)   # ears
    ob = new_obj("Hazard_StoneHead", bm)
    finish(ob, ["GT_Stone", "GT_StoneDark", "GT_Coal", "GT_Cream"], outline=0.04, uv_scale=1.0)
    return ob


def salt_block():
    bm = bmesh.new()
    add_box(bm, (0, 0, 1.5), (4.4, 4.4, 3.0), 0)
    for k in range(12):                                                  # crystal facets
        a = k / 12 * math.tau; rr = 1.6
        add_box(bm, (math.cos(a) * rr, math.sin(a) * rr, 3.1), (0.8, 0.8, 0.6), 1, rot_z=a)
    add_box(bm, (0, 0, 0.12), (4.6, 4.6, 0.24), 2)                       # steel shoe
    add_box(bm, (0, 0, 3.3), (2.0, 2.0, 0.4), 2)                         # piston head
    cyl(bm, (0, 0, 7.5), 0.45, 8.0, 3, segs=10)                          # piston rod
    ob = new_obj("Hazard_SaltBlock", bm)
    finish(ob, ["GT_Salt", "GT_SaltPink", "GT_Iron", "GT_Chrome"], outline=0.04, uv_scale=1.0)
    return ob


def cabin():
    bm = bmesh.new()
    add_box(bm, (0, 0, 1.4), (2.8, 2.8, 2.6), 0)
    add_box(bm, (0, 0, 1.75), (2.84, 2.84, 1.0), 1)                      # windows all round
    add_box(bm, (0, 0, 0.12), (3.0, 3.0, 0.24), 2)
    add_box(bm, (0, 0, 2.82), (3.0, 3.0, 0.2), 2)
    add_box(bm, (0, 0, 4.0), (0.3, 0.3, 2.2), 3)                         # hanger
    add_box(bm, (0, 0, 5.2), (0.6, 1.8, 0.5), 3)                         # grip
    ob = new_obj("Hazard_Cabin", bm)
    finish(ob, ["GT_CabinOrange", "GT_Window", "GT_MetroWhite", "GT_Iron"], outline=0.04, uv_scale=1.0)
    return ob


def tepuy_block():
    bm = bmesh.new()
    add_box(bm, (0, 0, 1.8), (4.0, 4.0, 3.6), 0)
    add_box(bm, (0, 0, 3.75), (4.2, 4.2, 0.4), 1)                        # moss
    rnd = random.Random(5)
    for k in range(8): add_box(bm, (rnd.uniform(-1.8, 1.8), rnd.uniform(-1.8, 1.8), 4.05), (0.8, 0.8, 0.4), 1, rot_z=rnd.uniform(0, 3))
    for side in (-1, 1):                                                 # red ochre petroglyphs
        for k in range(4):
            add_box(bm, (rnd.uniform(-1.3, 1.3), side * 2.02, rnd.uniform(0.8, 3.0)), (rnd.uniform(0.3, 0.9), 0.06, rnd.uniform(0.15, 0.6)), 2)
    ob = new_obj("Hazard_TepuyBlock", bm)
    finish(ob, ["GT_Stone", "GT_Moss", "GT_Ochre"], outline=0.04, uv_scale=1.0)
    return ob


# ── ROLLERS (pivot at the centre) ─────────────────────────────
def boulder(name, mi_name, dark, seed):
    bm = bmesh.new()
    rock_blob(bm, 1.7, 0, seed, noise=0.16)
    rnd = random.Random(seed)
    for k in range(6):
        a = rnd.uniform(0, math.tau); b = rnd.uniform(-1, 1)
        p = Vector((math.cos(a) * math.sqrt(1 - b * b), math.sin(a) * math.sqrt(1 - b * b), b)) * 1.6
        add_box(bm, tuple(p), (0.5, 0.5, 0.5), 1, rot_z=a)
    ob = new_obj(name, bm)
    finish(ob, [mi_name, dark], outline=0.04, uv_scale=1.0)
    return ob


def snowball():
    bm = bmesh.new()
    rock_blob(bm, 1.8, 0, 77, noise=0.08)
    rnd = random.Random(7)
    for k in range(7):                                                   # rocks / ice caught in the snow
        a = rnd.uniform(0, math.tau); b = rnd.uniform(-0.9, 0.9)
        p = Vector((math.cos(a) * math.sqrt(1 - b * b), math.sin(a) * math.sqrt(1 - b * b), b)) * 1.72
        add_box(bm, tuple(p), (0.45, 0.45, 0.4), 1 if k % 2 else 2, rot_z=a)
    ob = new_obj("Hazard_Snowball", bm)
    finish(ob, ["GT_Snow", "GT_StoneDark", "GT_Crystal"], outline=0.04, uv_scale=1.0)
    return ob


def log():
    bm = bmesh.new()
    cyl(bm, (0, 0, 0), 0.78, 7.0, 0, segs=10, axis='X')
    for x in (-3.52, 3.52): cyl(bm, (x, 0, 0), 0.66, 0.06, 1, segs=10, axis='X')   # cut ends
    for k in range(5): cyl(bm, (-2.6 + k * 1.3, 0, 0), 0.82, 0.18, 2, segs=10, axis='X')   # bark rings
    ob = new_obj("Hazard_Log", bm)
    finish(ob, ["GT_Bark", "GT_WoodLight", "GT_StoneDark"], outline=0.035, uv_scale=1.0)
    return ob


def barrel():
    bm = bmesh.new()
    segs = 14
    prof = [(0.78, -0.95), (0.92, -0.5), (0.98, 0.0), (0.92, 0.5), (0.78, 0.95)]
    rings = []
    for r, x in prof:
        rings.append([bm.verts.new((x, math.cos(math.tau * k / segs) * r, math.sin(math.tau * k / segs) * r)) for k in range(segs)])
    for a, b in zip(rings, rings[1:]):
        for k in range(segs):
            f = bm.faces.new((a[k], b[k], b[(k + 1) % segs], a[(k + 1) % segs])); f.material_index = 0
    for ring in (rings[0], rings[-1]):
        f = bm.faces.new(ring); f.material_index = 1
    for x in (-0.7, -0.25, 0.25, 0.7): cyl(bm, (x, 0, 0), 0.97 - abs(x) * 0.18, 0.1, 2, segs=segs, axis='X')
    ob = new_obj("Hazard_Barrel", bm)
    finish(ob, ["GT_CarriageWood", "GT_WoodLight", "GT_Hoop"], outline=0.035, uv_scale=1.0)
    return ob


def tumbleweed():
    bm = bmesh.new()
    rnd = random.Random(11)
    for k in range(26):                                                  # twigs criss-crossing a ball
        a = rnd.uniform(0, math.tau); b = rnd.uniform(0, math.pi)
        v = add_box(bm, (0, 0, 0), (0.12, 2.6, 0.12), 0)
        m = Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(b, 4, 'X')
        bmesh.ops.transform(bm, matrix=m, verts=v)
    for k in range(10):
        a = rnd.uniform(0, math.tau); b = rnd.uniform(0, math.pi)
        v = add_box(bm, (0, 0, 0), (0.1, 2.2, 0.1), 1)
        bmesh.ops.transform(bm, matrix=Matrix.Rotation(a, 4, 'Y') @ Matrix.Rotation(b, 4, 'Z'), verts=v)
    ob = new_obj("Hazard_Tumbleweed", bm)
    finish(ob, ["GT_Weed", "GT_Bark"], outline=0.02, uv_scale=1.0)
    return ob


# ── BOMBARD ───────────────────────────────────────────────────
def cannon():
    bm = bmesh.new()
    add_box(bm, (0, 0, 0.45), (1.4, 2.4, 0.5), 1)                        # carriage
    for x in (-0.55, 0.55): add_box(bm, (x, 0.1, 0.9), (0.2, 1.8, 0.6), 1)
    wheels(bm, (-0.78, 0.78), (0.7, -0.7), 0.5, 0.16, 1, 2)
    ret = bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=0.42, radius2=0.3, depth=3.0)
    m = Matrix.Translation(Vector((0, 0.5, 1.45))) @ Matrix.Rotation(math.radians(-70), 4, 'X')
    bmesh.ops.transform(bm, matrix=m, verts=ret["verts"])
    for f in faces_of(ret["verts"]): f.material_index = 0
    ob = new_obj("Hazard_Cannon", bm)
    finish(ob, ["GT_CannonBlack", "GT_CarriageWood", "GT_Iron"], outline=0.035, uv_scale=1.0)
    return ob


def ball(name, r, mats, seed, noise=0.0, glow=False):
    bm = bmesh.new()
    rock_blob(bm, r, 0, seed, noise=noise, subdiv=2)
    if glow:
        rnd = random.Random(seed)
        for k in range(8):
            a = rnd.uniform(0, math.tau); b = rnd.uniform(-1, 1)
            p = Vector((math.cos(a) * math.sqrt(1 - b * b), math.sin(a) * math.sqrt(1 - b * b), b)) * r * 0.98
            add_box(bm, tuple(p), (r * 0.5, r * 0.12, r * 0.12), 1, rot_z=a)
    ob = new_obj(name, bm)
    finish(ob, mats, outline=0.03, uv_scale=1.0)
    return ob


def coconut():
    bm = bmesh.new()
    rock_blob(bm, 0.55, 0, 3, noise=0.05, squash=1.15, subdiv=2)
    for k in range(3): add_box(bm, (math.cos(k * 2.1) * 0.18, math.sin(k * 2.1) * 0.18, 0.6), (0.1, 0.1, 0.06), 1)
    ob = new_obj("Hazard_Coconut", bm)
    finish(ob, ["GT_Coconut", "GT_Coal"], outline=0.03, uv_scale=1.0)
    return ob


def geyser_vent():
    bm = bmesh.new()
    r = lathe(bm, [(2.6, 0.0), (2.4, 0.07), (1.7, 0.08), (1.4, 0.03)], 0, segs=12)
    c = lathe(bm, [(1.4, 0.03), (0.0, 0.02)], 1, segs=12)
    ob = new_obj("Hazard_GeyserVent", bm)
    finish(ob, ["GT_VentRock", "GT_VentWater"], outline=0.0, uv_scale=1.0)
    return ob


ALL = [("Hazard_Chiva", chiva), ("Hazard_Willys", willys), ("Hazard_MetroCar", metro_car), ("Hazard_MineLoco", mine_loco),
       ("Hazard_MineCart", mine_cart), ("Hazard_CoalLoco", coal_loco), ("Hazard_CoalCar", coal_car),
       ("Hazard_StoneHead", stone_head), ("Hazard_SaltBlock", salt_block), ("Hazard_Cabin", cabin), ("Hazard_TepuyBlock", tepuy_block),
       ("Hazard_BoulderGranite", lambda: boulder("Hazard_BoulderGranite", "GT_Granite", "GT_StoneDark", 41)),
       ("Hazard_BoulderRed", lambda: boulder("Hazard_BoulderRed", "GT_RedRock", "GT_Ochre", 43)),
       ("Hazard_Snowball", snowball), ("Hazard_Log", log), ("Hazard_Barrel", barrel), ("Hazard_Tumbleweed", tumbleweed),
       ("Hazard_Cannon", cannon), ("Hazard_Cannonball", lambda: ball("Hazard_Cannonball", 0.6, ["GT_CannonBlack"], 1)),
       ("Hazard_LavaBomb", lambda: ball("Hazard_LavaBomb", 0.85, ["GT_LavaRock", "GT_LavaGlow"], 5, noise=0.2, glow=True)),
       ("Hazard_Coconut", coconut), ("Hazard_GeyserVent", geyser_vent)]


def export_hazards():
    global OUT
    write_palette()
    keep = OUT; OUT = ITEMS_OUT
    done = []
    try:
        for name, fn in ALL:
            clear_scene()
            ob = fn(); bpy.context.view_layer.update()
            export([ob], name)
            done.append((name, len(ob.data.polygons), tuple(round(x, 2) for x in ob.dimensions)))
    finally:
        OUT = keep
    return done


def preview(path):
    """Contact sheet of every hazard (Workbench render) for a visual check."""
    clear_scene()
    x = 0.0
    for name, fn in ALL:
        ob = fn(); bpy.context.view_layer.update()
        w = max(ob.dimensions.x, 2.0)
        ob.location.x = x + w / 2; x += w + 2.5
        if name in ("Hazard_BoulderGranite", "Hazard_BoulderRed", "Hazard_Snowball", "Hazard_Log", "Hazard_Barrel", "Hazard_Tumbleweed", "Hazard_Cannonball", "Hazard_LavaBomb", "Hazard_Coconut"):
            ob.location.z = ob.dimensions.z / 2
    sc = bpy.context.scene
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam)
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = x * 0.52
    cam.location = (x / 2, -60, 22); cam.rotation_euler = (math.radians(72), 0, 0)
    sc.camera = cam
    try: sc.render.engine = 'BLENDER_WORKBENCH'
    except TypeError: pass
    sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'
    sc.render.resolution_x = 2400; sc.render.resolution_y = 700
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


print("HAZARDS", export_hazards())
# preview("/Users/luiispineda/Kart Wars/Blender/Renders/hazards_preview.png")
